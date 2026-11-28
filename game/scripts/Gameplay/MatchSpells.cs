#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class MatchSpells(MatchPlayers participants, IReadOnlyList<LocalPlayer> _playerDefinitions,
    MatchRules _rules, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyDictionary<string, MatchDeck> _decks, MatchDice _dice, Random _random, MatchEvents? events = null)
{
    private IReadOnlyList<PlayerState> _players => participants.States;
    private readonly List<DrawnCard>[] _hands = _playerDefinitions.Select(_ => new List<DrawnCard>()).ToArray();
    private CastSpellEffect? _pendingSpell;
    private int _reactionPlayer;
    private bool _triedSpellDefense;

    public int ReactionPlayer => _reactionPlayer;
    public bool HasAcceptedReaction { get; private set; }
    public bool MayCounter => HasAcceptedReaction && !participants.Restricted(_reactionPlayer, "use_spells") &&
        _hands[_reactionPlayer].Any(card => card.Card.HandTiming == HandTiming.CounterSpell);
    public bool MayResist => HasAcceptedReaction && !_triedSpellDefense && _pendingSpell?.Target == _reactionPlayer &&
        _playerDefinitions[_reactionPlayer].SpellDefense is not null;
    public bool MustResist => MayResist && !_playerDefinitions[_reactionPlayer].OptionalSpellDefense;
    public int? SpellDefenseRoll => _triedSpellDefense ? _dice.LastTableRoll : null;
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
                    Enumerable.Range(0, _players.Count).Where(index => !participants.Restricted(index, "targeted_spell")).Select(index =>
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

    public void Steal(int active, int other)
    {
        var otherHand = _hands[other];
        var amount = _playerDefinitions[active].SpellTheftCount;
        while (amount-- > 0 && otherHand.Count > 0 && HasSpace(active))
        {
            var cardIndex = _random.Next(otherHand.Count);
            var stolen = otherHand[cardIndex];
            _hands[active].Add(stolen);
            events?.Add(new(MatchEventKind.Collected, active, Cards: [MatchCardFace.Front(stolen.Card)], PrivateTo: active));
            otherHand.RemoveAt(cardIndex);
        }
        RefillSpellReserve(other);
    }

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
            case DrawSpellChoiceEffect candidates:
                DrawSpellCandidates(effects, target, active, candidates.Deck, candidates.Count);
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

    public void DiscardAndRefill(int player, int index, DrawnCard drawn)
    {
        _hands[player].RemoveAt(index);
        drawn.Deck!.Discard(drawn.Card);
        RefillSpellReserve(player);
    }

    public bool ResolveReaction(int active, bool counter, bool resist, out MatchEffect? outcome, DrawnCard? selectedCounter = null)
    {
        outcome = null;
        if (!HasAcceptedReaction || _pendingSpell is not { } spell || counter && !MayCounter || resist && !MayResist)
            throw new InvalidOperationException("The spell reaction is unavailable.");
        var resisted = false;
        if (resist)
        {
            _triedSpellDefense = true;
            resisted = _dice.Succeeds(_playerDefinitions[_reactionPlayer].SpellDefense!);
            if (!resisted)
                return false;
        }
        int? counterPlayer = null;
        if (counter)
        {
            counterPlayer = _reactionPlayer;
            var hand = _hands[_reactionPlayer];
            var reaction = selectedCounter ?? hand.First(card => card.Card.HandTiming == HandTiming.CounterSpell);
            reaction.Deck!.Discard(reaction.Card);
            hand.Remove(reaction);
            events?.Add(new(MatchEventKind.Played, _reactionPlayer, Cards: [MatchCardFace.Front(reaction.Card)]));
        }
        else if (!resisted && NextPlayer(_reactionPlayer) != active)
        {
            _reactionPlayer = NextPlayer(_reactionPlayer);
            HasAcceptedReaction = false;
            return false;
        }

        _pendingSpell = null;
        HasAcceptedReaction = false;
        spell.Spell.Deck!.Discard(spell.Spell.Card);
        RefillSpellReserve(active);
        if (counterPlayer is int player)
            RefillSpellReserve(player);
        else if (!resisted)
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

    public void DrawStartingSpells(int player)
    {
        var capacity = _rules.HandCapacity(_players[player].Stats) ?? int.MaxValue;
        if (_spellDeck is { } deck)
            DrawToHand(player, deck, Math.Min(_playerDefinitions[player].StartingSpells, capacity));
    }

    public void RefillSpellReserve(int player)
    {
        if (_spellDeck is not { } deck)
            return;
        var capacity = _rules.HandCapacity(_players[player].Stats) ?? int.MaxValue;
        var reserve = Math.Min(_playerDefinitions[player].SpellReserve, capacity);
        DrawToHand(player, deck, reserve - _hands[player].Count);
    }

    private void DrawSpells(EffectSequence effects, EffectTarget target, int active, MatchDeck deck, int count)
    {
        var selection = _players[active].Inventory.Select(card => _cards[card.Id])
            .Where(card => card.SpellChoiceCount > 1)
            .OrderByDescending(card => card.SpellChoiceCount)
            .FirstOrDefault();
        if (count != 1 || selection is null)
        {
            DrawToHand(active, deck, count);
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
            DrawSpellCandidates(effects, target, active, deck, selection.SpellChoiceCount);
    }

    private void DrawToHand(int player, MatchDeck deck, int count)
    {
        var previous = _hands[player].Count;
        deck.DrawInto(_hands[player], count);
        ReportDraw(player, _hands[player].Skip(previous).ToArray());
    }

    private void ReportDraw(int player, IReadOnlyList<DrawnCard> cards)
    {
        if (cards.Count > 0)
            events?.Add(new(MatchEventKind.DrewCards, player,
                Cards: cards.Select(card => MatchCardFace.Front(card.Card)).ToArray(), PrivateTo: player));
    }

    private void DrawSpellCandidates(EffectSequence effects, EffectTarget target, int active, MatchDeck deck, int count)
    {
        var candidates = new List<DrawnCard>();
        deck.DrawInto(candidates, count);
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
