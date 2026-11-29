#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchSpells(MatchPlayers participants, IReadOnlyList<LocalPlayer> _playerDefinitions,
    MatchRules _rules, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyDictionary<string, MatchDeck> _decks, MatchDice _dice, MatchRandom _random, MatchDrawChoice _drawChoice, MatchEvents? events = null)
{
    private IReadOnlyList<PlayerState> _players => participants.States;
    private readonly List<DrawnCard>[] _hands = _playerDefinitions.Select(_ => new List<DrawnCard>()).ToArray();
    private CastSpellEffect? _pendingSpell;
    private int _reactionPlayer;
    private bool _triedSpellDefense;

    public SpellState Capture() => new(_hands.Select(hand => hand.ToArray()).ToArray(),
        _pendingSpell, _reactionPlayer, HasAcceptedReaction, _triedSpellDefense, _spellDeck?.Id);

    public void Restore(SpellState state)
    {
        if (state.Hands.Length != _hands.Length || state.ReactionPlayer < 0 || state.ReactionPlayer >= _hands.Length ||
            state.Deck != _spellDeck?.Id || state.AcceptedReaction && state.Pending is null ||
            state.Hands.Any(hand => hand.Any(card => card.Deck is not { IsPrivate: true })))
            throw new ArgumentException("The saved spell state is invalid.");

        for (var player = 0; player < _hands.Length; player++)
        {
            _hands[player].Clear();
            _hands[player].AddRange(state.Hands[player]);
        }
        _pendingSpell = state.Pending;
        _reactionPlayer = state.ReactionPlayer;
        HasAcceptedReaction = state.AcceptedReaction;
        _triedSpellDefense = state.TriedDefense;
    }

    public int ReactionPlayer => _reactionPlayer;
    public bool HasValidPendingReaction(int caster) =>
        _reactionPlayer != caster && _pendingSpell?.Spell.Deck is { IsPrivate: true };
    public bool UsesPlayer(int player) => _pendingSpell?.Target == player || _reactionPlayer == player;
    public bool UsesField(string field) => _pendingSpell?.Outcome is FieldCardSpellEffect effect &&
        (effect.Source == field || effect.Destination == field);
    public bool HasAcceptedReaction { get; private set; }
    public bool MayCounter => HasAcceptedReaction && !participants.Restricted(_reactionPlayer, "use_spells") &&
        _hands[_reactionPlayer].Any(card => card.Card.HandTiming == HandTiming.CounterSpell);
    public bool MayResist => HasAcceptedReaction && !_triedSpellDefense && _pendingSpell?.Target == _reactionPlayer &&
        _playerDefinitions[_reactionPlayer].SpellDefense is not null;
    public bool MustResist => MayResist && !_playerDefinitions[_reactionPlayer].OptionalSpellDefense;
    public int? SpellDefenseRoll => _triedSpellDefense ? _dice.LastTableRoll : null;
    public void Give(int player, DrawnCard card)
    {
        _hands[player].Add(card);
        ReportDraw(player, [card]);
    }

    public bool Remove(int player, long instance)
    {
        var card = _hands[player].FirstOrDefault(item => item.Instance == instance);
        if (card is null)
            return false;
        _hands[player].Remove(card);
        card.Deck?.Discard(card.Card);
        events?.Add(new(MatchEventKind.Lost, player, Cards: [MatchCardFace.Front(card.Card)], PrivateTo: player));
        return true;
    }

    public int IndexOf(int player, DrawnCard card) => _hands[player].IndexOf(card);
    public int Count(int player) => _hands[player].Count;
    public bool HasSpace(int player) => Space(player) > 0;
    private int NextPlayer(int player) => (player + 1) % _players.Count;
    private int Space(int player) => Math.Max(0, (_rules.HandCapacity(_players[player].Stats) ?? int.MaxValue) - Count(player));

    public IReadOnlyList<HandCardView> View(int player, Func<CardSetup, bool> canPlay) =>
        _hands[player].Select(drawn => new HandCardView(drawn.Card.Id, drawn.Card.Name, drawn.Card.Description, canPlay(drawn.Card))).ToArray();

    public IReadOnlyList<MatchCardFace> Faces(int player, bool reveal) =>
        _hands[player].Select(drawn => reveal ? MatchCardFace.Front(drawn.Card) with { Instance = drawn.Instance } :
            MatchCardFace.Back(drawn.Card.BackImage ?? drawn.Deck?.BackImage, drawn.Deck?.Category)).ToArray();

    public void AcceptReaction() => HasAcceptedReaction = true;

    public MatchEffect? PrepareCast(DrawnCard spell, FieldEncounters encounters,
        Func<string, IEnumerable<BoardSpace>> eventDestinations,
        Func<IEnumerable<BoardSpace>> relocationDestinations, bool afterMovement)
    {
        switch (spell.Card.HandTiming)
        {
            case HandTiming.MoveEvent or HandTiming.RemoveEvent:
                var trigger = afterMovement ? "after_movement" : "turn_start";
                return encounters.CreateFieldSpellChoice(spell, eventDestinations,
                    spell.Card.RequiredSpellTargetTriggers?.Contains(trigger) != true && spell.Card.MayDeclineSpellTarget);
            case HandTiming.OpeningSpell:
                return new CastSpellEffect(spell, new SpellEffects(spell.Card.Effects!));
            case HandTiming.RestorePlayer:
                return new ChooseEffect(
                    Enumerable.Range(0, _players.Count).Select(index =>
                        EffectSequence.Option(new CastSpellEffect(spell, new HealPlayerEffect(index), index),
                            target: new DecisionTarget(Player: index))).ToArray(),
                    Optional: spell.Card.MayDeclineSpellTarget, Kind: DecisionKind.SpellPlayer, Source: spell.Card.Id);
            case HandTiming.ReplaceMovement:
                var targets = relocationDestinations().Select(space => EffectSequence.Option(
                    new CastSpellEffect(spell, new RelocateToEffect(space.Id, ExploreOnArrival: true)),
                    space.Id, new DecisionTarget(Field: space.Id))).ToArray();
                return new ChooseEffect(targets, Optional: spell.Card.MayDeclineSpellTarget,
                    Kind: DecisionKind.SpellRelocation, Source: spell.Card.Id);
            default:
                return null;
        }
    }

    public void BeginReaction(int active, CastSpellEffect spell)
    {
        _hands[active].Remove(spell.Spell);
        _pendingSpell = spell;
        events?.Add(new(MatchEventKind.Played, active, Cards: [MatchCardFace.Front(spell.Spell.Card)]));
        _triedSpellDefense = false;
        _reactionPlayer = NextPlayer(active);
    }

    public int StealCount(int active, int other) =>
        Math.Min(_playerDefinitions[active].SpellTheftCount, Math.Min(_hands[other].Count, Space(active)));

    public IReadOnlyList<CardDrawOption> StealOptions(int other) => _hands[other].Select((card, index) =>
        new CardDrawOption(index, MatchCardFace.Front(card.Card) with { Instance = card.Instance }, false)).ToArray();

    public void Steal(int active, int other, int[]? selected)
    {
        using var transaction = events?.BeginTransaction();
        var otherHand = _hands[other];
        var chosen = selected?.Select(index => otherHand[index]).ToArray();
        var amount = StealCount(active, other);
        for (var index = 0; index < amount; index++)
        {
            var stolen = chosen is null ? otherHand[_random.Next(otherHand.Count)] : chosen[index];
            _hands[active].Add(stolen);
            events?.Add(new(MatchEventKind.Collected, active, Cards: [MatchCardFace.Front(stolen.Card)], PrivateTo: active));
            otherHand.Remove(stolen);
        }
    }

    public static CardDrawRequest? DescribeDraw(EffectFrame frame, int player) => frame.Effect switch
    {
        DrawToHandEffect draw => MatchDrawChoice.DescribeDeckDraw(draw.Deck, draw.Count, player, frame.Target.Card?.Id),
        DrawSpellChoiceEffect choice => MatchDrawChoice.DescribeDeckDraw(choice.Deck, choice.Count, player, frame.Target.Card?.Id),
        _ => null
    };

    public EffectStep Execute(EffectFrame frame, EffectSequence effects, int active)
    {
        var target = frame.Target;
        switch (frame.Effect)
        {
            case DrawHandEffect draw:
                var capacity = _rules.HandCapacity(_players[active].Stats);
                var count = capacity is int limit ? Math.Min(draw.Count, limit - Count(active)) : draw.Count;
                DrawSpells(effects, target, active, _decks[draw.Deck], count);
                break;
            case OfferSpellEffect offer:
                if ((offer.Alignment == "any" || _players[active].Alignment == offer.Alignment) && HasSpace(active))
                    DrawSpells(effects, target, active, _decks[offer.Deck], Math.Min(offer.Count, Space(active)));
                break;
            case RefillSpellReserveEffect refill:
                if (_spellDeck is { } reserve)
                    effects.Push(new DrawToHandEffect(reserve, MissingReserve(refill.Player)),
                        target with { Player = refill.Player });
                break;
            case DrawToHandEffect draw:
                if (!_drawChoice.TrySelect(DescribeDraw(frame, active)!, effects, frame, out var handCards))
                    return EffectStep.Suspend;
                DrawToHand(active, draw.Deck, draw.Count, handCards);
                break;
            case DrawSpellChoiceEffect candidates:
                if (!_drawChoice.TrySelect(DescribeDraw(frame, active)!, effects, frame, out var choices))
                    return EffectStep.Suspend;
                DrawSpellCandidates(effects, target, active, candidates.Deck, candidates.Count, choices);
                break;
            case KeepSpellEffect keep:
                _hands[active].Add(keep.Chosen);
                foreach (var unchosen in keep.Unchosen.Reverse())
                    unchosen.Deck!.ReturnToTop(unchosen.Card);
                return EffectStep.Continue;
        }
        return effects.Choice is null ? EffectStep.Continue : EffectStep.Suspend;
    }

    public DrawnCard GetCard(int player, int index)
    {
        if (index < 0 || index >= _hands[player].Count)
            throw new ArgumentOutOfRangeException(nameof(index));

        return _hands[player][index];
    }

    public void Discard(int player, int index, DrawnCard drawn)
    {
        _hands[player].RemoveAt(index);
        drawn.Deck!.Discard(drawn.Card);
    }

    public bool ResolveReaction(int active, bool counter, int? defenseRoll, out MatchEffect? outcome, out int? counterPlayer, DrawnCard? selectedCounter = null)
    {
        outcome = null;
        counterPlayer = null;
        if (!HasAcceptedReaction || _pendingSpell is not { } spell || counter && !MayCounter || defenseRoll is not null && !MayResist)
            throw new InvalidOperationException("The spell reaction is unavailable.");
        var resisted = false;
        if (defenseRoll is { } roll)
        {
            _triedSpellDefense = true;
            resisted = _dice.Succeeds(_playerDefinitions[_reactionPlayer].SpellDefense!, roll);
            if (!resisted)
                return false;
        }
        if (counter)
        {
            counterPlayer = _reactionPlayer;
            var hand = _hands[_reactionPlayer];
            var reaction = selectedCounter ?? hand.First(card => card.Card.HandTiming == HandTiming.CounterSpell);
            reaction.Deck!.Discard(reaction.Card);
            hand.Remove(reaction);
            events?.Add(new(MatchEventKind.Played, _reactionPlayer, Cards: [MatchCardFace.Front(reaction.Card)]));
        }
        else if (!resisted)
        {
            events?.Add(new(MatchEventKind.SpellPassed, _reactionPlayer));
            var next = NextPlayer(_reactionPlayer);
            if (next != active)
            {
                _reactionPlayer = next;
                HasAcceptedReaction = false;
                return false;
            }
        }

        _pendingSpell = null;
        HasAcceptedReaction = false;
        spell.Spell.Deck!.Discard(spell.Spell.Card);
        if (counterPlayer is null && !resisted)
            outcome = spell.Outcome;
        return true;
    }

    private MatchDeck? _spellDeck;

    public void PrepareStartingDeck(string? spellDeck)
    {
        if (spellDeck is not null && (!_decks.TryGetValue(spellDeck, out _spellDeck) || !_spellDeck.IsPrivate))
            throw new ArgumentException("Starting spell and reserve rules require a private spell deck.");

        if (_spellDeck is { } initialSpells && _playerDefinitions.Select((player, index) =>
                (long)Math.Min(Math.Max(player.StartingSpells, player.SpellReserve),
                    _rules.HandCapacity(_players[index].Stats) ?? int.MaxValue)).Sum() > initialSpells.Status.Remaining)
            throw new ArgumentException("Talia zaklęć nie wystarcza na zapas początkowy wybranych postaci.");
    }

    public DrawToHandEffect? StartingSpellDraw(int player) => _spellDeck is { } deck
        ? new(deck, Math.Min(_playerDefinitions[player].StartingSpells,
            _rules.HandCapacity(_players[player].Stats) ?? int.MaxValue))
        : null;

    public void DrawStartingSpells(int player)
    {
        if (StartingSpellDraw(player) is { } draw)
            DrawToHand(player, draw.Deck, draw.Count);
    }

    public void RefillSpellReserve(int player)
    {
        if (_spellDeck is not { } deck)
            return;
        DrawToHand(player, deck, MissingReserve(player));
    }

    public int MissingReserve(int player)
    {
        if (_spellDeck is null)
            return 0;
        var capacity = _rules.HandCapacity(_players[player].Stats) ?? int.MaxValue;
        return Math.Max(0, Math.Min(_playerDefinitions[player].SpellReserve, capacity) - _hands[player].Count);
    }

    private void DrawSpells(EffectSequence effects, EffectTarget target, int active, MatchDeck deck, int count)
    {
        var selection = _players[active].Inventory.Select(card => _cards[card.Id])
            .Where(card => card.SpellChoiceCount > 1)
            .OrderByDescending(card => card.SpellChoiceCount)
            .FirstOrDefault();
        if (count != 1 || selection is null)
        {
            effects.Push(new DrawToHandEffect(deck, count), target);
            return;
        }

        if (selection.OptionalSpellSelection)
        {
            effects.Offer(new ChooseEffect(new[]
            {
                EffectSequence.Option(new DrawSpellChoiceEffect(deck, 1), "draw", value: 1),
                EffectSequence.Option(new DrawSpellChoiceEffect(deck, selection.SpellChoiceCount), "choose", value: selection.SpellChoiceCount)
            }, Kind: DecisionKind.SpellDraw, Source: selection.Id, Player: active), target);
        }
        else
            effects.Push(new DrawSpellChoiceEffect(deck, selection.SpellChoiceCount), target);
    }

    private void DrawToHand(int player, MatchDeck deck, int count, int[]? selected = null)
    {
        var previous = _hands[player].Count;
        deck.DrawInto(_hands[player], count, selected: selected);
        ReportDraw(player, _hands[player].Skip(previous).ToArray());
    }

    private void ReportDraw(int player, IReadOnlyList<DrawnCard> cards)
    {
        if (cards.Count > 0)
            events?.Add(new(MatchEventKind.DrewCards, player,
                Cards: cards.Select(card => MatchCardFace.Front(card.Card)).ToArray(), PrivateTo: player));
    }

    private void DrawSpellCandidates(EffectSequence effects, EffectTarget target, int active, MatchDeck deck, int count, int[]? selected)
    {
        var candidates = new List<DrawnCard>();
        deck.DrawInto(candidates, count, selected: selected);
        ReportDraw(active, candidates);
        if (candidates.Count > 1)
        {
            effects.Offer(new ChooseEffect(candidates.Select(card =>
                EffectSequence.Option(new KeepSpellEffect(card, candidates.Where(other => other != card).ToArray()),
                    target: new DecisionTarget(Card: card.Card.Id))).ToArray(), Kind: DecisionKind.SpellKeep, Player: active), target);
        }
        else
            _hands[active].AddRange(candidates);
    }
}
