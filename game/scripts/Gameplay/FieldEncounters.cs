#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class FieldEncounters(IEnumerable<string> spaces, IReadOnlyDictionary<string, CardSetup> _cards,
    IReadOnlyDictionary<string, MatchDeck> _decks, MatchPlayers _participants, OpponentGroups _opponents, MatchEvents? events = null, Func<int>? actor = null)
{
    private readonly Dictionary<string, List<DrawnCard>> _fieldCards =
        spaces.ToDictionary(space => space, _ => new List<DrawnCard>(), StringComparer.Ordinal);
    private readonly Queue<DrawnCard> _encounter = new();
    private readonly HashSet<DrawnCard> _drawnThisEncounter = new();

    public FieldEncounterState Capture() => new(_fieldCards.Where(entry => entry.Value.Count > 0)
        .ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()), _encounter.ToArray(),
        _drawnThisEncounter.OrderBy(card => card.Instance).ToArray());

    public void Restore(FieldEncounterState state, string? currentField)
    {
        if (state.Encounter.Distinct().Count() != state.Encounter.Length ||
            currentField is not null && state.Encounter.Except(state.Fields.GetValueOrDefault(currentField) ?? []).Any() ||
            state.NewlyDrawn.Distinct().Count() != state.NewlyDrawn.Length)
            throw new ArgumentException("The saved encounter references invalid field instances.");

        foreach (var cards in _fieldCards.Values)
            cards.Clear();
        foreach (var (field, cards) in state.Fields)
            _fieldCards[field].AddRange(cards);
        _encounter.Clear();
        foreach (var card in state.Encounter)
            _encounter.Enqueue(card);
        _drawnThisEncounter.Clear();
        _drawnThisEncounter.UnionWith(state.NewlyDrawn);
    }

    public int Count => _encounter.Count;
    public DrawnCard Next => _encounter.Peek();
    public IEnumerable<CardView> OtherCards => _encounter.Skip(1).Select(drawn => MatchPlayers.ToCardView(drawn.Card));
    public IReadOnlyDictionary<string, IReadOnlyList<MatchCardFace>> VisibleStacks(bool reveal) =>
        _fieldCards.Where(entry => entry.Value.Count > 0).ToDictionary(entry => entry.Key,
            entry => (IReadOnlyList<MatchCardFace>)entry.Value.Select(card => MatchCardFace.Face(card, reveal)).ToArray());
    public bool HasCards(string space) => _fieldCards[space].Count > 0;
    public bool CanRestoreSpellTarget(FieldCardSpellEffect effect) =>
        _fieldCards.TryGetValue(effect.Source, out var source) && source.Contains(effect.Event) &&
        (effect.Destination is null || _fieldCards.ContainsKey(effect.Destination));

    public IEnumerable<EncounterAbility> AbilitiesFor(DrawnCard drawn, LocalPlayer player) =>
        (player.EncounterAbilities ?? Array.Empty<EncounterAbility>()).Where(rule =>
            (!rule.NewlyDrawn || _drawnThisEncounter.Contains(drawn)) &&
            _opponents.MatchesCard(rule.Subject, drawn.Card) &&
            (rule.Opponent is null || drawn.Card.RemainUnlessWon && _opponents.MatchesCard(rule.Opponent, drawn.Card)) &&
            (rule.VictoryRoll?.Success is not { Count: > 0 } ranges || ranges.Any(range => MatchesTrialRange(drawn, range))))
        .DistinctBy(rule => (rule.Optional, rule.VictoryRoll));

    public bool MatchesTrialRange(DrawnCard drawn, DiceRange range) => _opponents.MatchesCard(range.Opponent, drawn.Card);
    public void Clear() => _encounter.Clear();
    public void Drop(string space, DrawnCard card) => _fieldCards[space].Add(card);

    public DrawnCard? Remove(string space, long instance)
    {
        var cards = _fieldCards[space];
        var card = cards.FirstOrDefault(item => item.Instance == instance);
        if (card is null || _encounter.Contains(card))
            return null;
        cards.Remove(card);
        _drawnThisEncounter.Remove(card);
        card.Deck?.Discard(card.Card);
        return card;
    }

    public void TakeStock(int player, TakeStockEffect effect)
    {
        if (!_encounter.TryPeek(out var source) || source.Stock <= 0)
            return;
        var stat = source.Card.StockStat;
        var before = _participants.States[player].Stats[stat];
        var available = Math.Min(effect.Amount, source.Stock);
        if (effect.LimitToInitial)
            available = Math.Min(available, Math.Max(0, _participants.InitialStats(player)[stat] - before));
        _participants.ChangeStat(player, stat, available);
        source.Stock -= _participants.States[player].Stats[stat] - before;
    }

    public void Recruit(int player, RecruitSourceEffect effect)
    {
        if (CanRecruit(player, effect))
        {
            _participants.SetStats(player, _participants.PaidStats(player, _participants.States[player].Stats,
                "health", effect.HealthCost)!);
            _encounter.Peek().Recruited = true;
        }
    }

    public bool CanRecruit(int player, RecruitSourceEffect effect) =>
        _encounter.TryPeek(out var source) && !source.Recruited &&
        !_participants.Restricted(player, "own_companions") &&
        _participants.PaidStats(player, _participants.States[player].Stats, "health", effect.HealthCost) is not null;

    public bool HasSpellTargets(HandTiming timing, Func<string, IEnumerable<BoardSpace>> destinationsFor) =>
        _fieldCards.Any(entry => entry.Value.Any(IsEventCard) &&
            (timing == HandTiming.RemoveEvent || destinationsFor(entry.Key).Any()));

    public void ApplySpell(FieldCardSpellEffect spell)
    {
        _fieldCards[spell.Source].Remove(spell.Event);
        if (spell.Destination is { } destination)
            _fieldCards[destination].Add(spell.Event);
        else
            spell.Event.Deck?.Discard(spell.Event.Card);
    }

    private static bool IsEventCard(DrawnCard card) => card.Revealed && card.Card.ResolutionOrder > 0;

    public int MissingFieldCards(BoardSpace space) =>
        space.Draw is { } draw ? Math.Max(0, draw.Slots - _fieldCards[space.Id].Count) : 0;

    public void FillFieldSlots(BoardSpace space, bool revealed = true, int[]? selected = null)
    {
        _drawnThisEncounter.Clear();
        if (space.Draw is not { } draw)
            return;

        var cards = _fieldCards[space.Id];
        var previousCount = cards.Count;
        _decks[draw.Deck].DrawInto(cards, draw.Slots - previousCount, revealed, selected);
        var drawn = cards.Skip(previousCount).ToArray();
        _drawnThisEncounter.UnionWith(drawn);
        if (drawn.Length > 0 && actor is not null)
            events?.Add(new(MatchEventKind.DrewCards, actor(), space.Id, Cards: drawn.Select(card => MatchCardFace.Face(card)).ToArray()));
    }

    public bool Open(BoardSpace space, int[]? selected = null)
    {
        _encounter.Clear();
        var fieldCards = _fieldCards[space.Id];
        FillFieldSlots(space, selected: selected);
        if (fieldCards.Count > 0)
        {
            foreach (var drawn in fieldCards.OrderBy(drawn => drawn.Card.ResolutionOrder))
            {
                drawn.Revealed = true;
                _encounter.Enqueue(drawn);
            }
            return true;
        }

        return false;
    }

    public (IReadOnlyList<MatchEffect> Effects, IReadOnlyList<DrawnCard> Cards) OrdinaryEncounter()
    {
        var drawn = _encounter.Peek();
        var effects = drawn.Card.Effects!;
        var group = new[] { drawn };
        if (drawn.Card.RemainUnlessWon && effects is [ChallengeEffect first])
        {
            first = first with { VictoryChoiceResolved = true };
            effects = new[] { first };
            group = _encounter.TakeWhile(card => card.Card.ResolutionOrder == drawn.Card.ResolutionOrder &&
                card.Card.RemainUnlessWon && card.Card.Effects is [ChallengeEffect next] && next.Stat == first.Stat)
                .ToArray();
            if (group.Length > 1)
            {
                var others = group.Skip(1).Select(card => (ChallengeEffect)card.Card.Effects![0]).ToArray();
                effects = new[] { first with
                {
                    CombinedTarget = first.Target + others.Sum(challenge => (long)challenge.Target),
                    AdditionalOpponents = others.Select(challenge => challenge.Opponent!).ToArray()
                }};
            }
        }
        return (effects, group);
    }

    public bool FinishCard(IReadOnlyList<DrawnCard> group, int player, string space,
        ChallengeResult? challenge, bool bypassCombat, bool ignored)
    {
        var drawn = group[0];
        foreach (var _ in group)
            _encounter.Dequeue();
        if (!bypassCombat && drawn.Card.RemainUnlessWon && challenge?.Outcome != ChallengeOutcome.Success)
            return false;
        if (!(drawn.Card.IsCompanion && _participants.Restricted(player, "own_companions")) &&
            ((!drawn.Card.RemainOnField || drawn.Recruited ||
            (drawn.Card.Stock > 0 && drawn.Stock == 0)) && !(ignored && drawn.Card.RemainUnlessWon)))
        {
            foreach (var resolved in group)
                _fieldCards[space].Remove(resolved);
            if (drawn.Card.Collect || drawn.Recruited)
            {
                _participants.Collect(player, drawn);
            }
            else
            {
                foreach (var resolved in group)
                    resolved.Deck?.Discard(resolved.Card);
            }
        }
        return true;
    }

    public bool ResolveAutomaticVictories(PlayerState active, string space)
    {
        var opponents = active.Inventory.SelectMany(item =>
            _cards[item.Id].AutomaticVictories ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        if (opponents.Count == 0)
            return false;

        var defeated = CurrentEnemies().Where(drawn => opponents.Any(selector => _opponents.MatchesCard(selector, drawn.Card))).ToArray();
        if (defeated.Length == 0)
            return false;

        RemoveDefeated(defeated, space);
        return true;
    }

    public IReadOnlyList<EffectOption> OptionalVictoryOptions(PlayerState active)
    {
        var equipment = active.Inventory.Select(item => _cards[item.Id])
            .Where(item => item.OptionalVictories is { Count: > 0 }).ToArray();
        return CurrentEnemies().SelectMany((opponent, index) => equipment
            .Where(item => item.OptionalVictories!.Any(selector => _opponents.MatchesCard(selector, opponent.Card)))
            .Select(item => item.Id).Distinct(StringComparer.Ordinal)
            .Select(id => EffectSequence.Option(new ResolveFieldVictoryEffect(opponent, id), $"{id}/{index}",
                new DecisionTarget(Card: opponent.Card.Id)))).ToArray();
    }

    private IEnumerable<DrawnCard> CurrentEnemies()
    {
        var order = _encounter.Peek().Card.ResolutionOrder;
        return _encounter.TakeWhile(drawn => drawn.Card.ResolutionOrder == order).Where(drawn => drawn.Card.RemainUnlessWon);
    }

    public void RemoveDefeated(IReadOnlyList<DrawnCard> defeated, string space)
    {
        var remaining = _encounter.Where(drawn => !defeated.Contains(drawn)).ToArray();
        _encounter.Clear();
        foreach (var drawn in remaining)
            _encounter.Enqueue(drawn);
        foreach (var drawn in defeated)
        {
            _fieldCards[space].Remove(drawn);
            drawn.Deck?.Discard(drawn.Card);
        }
    }

    public ChooseEffect CreateFieldSpellChoice(DrawnCard spell,
        Func<string, IEnumerable<BoardSpace>> destinationsFor, bool mayDecline)
    {
        var choices = new List<EffectOption>();
        foreach (var (source, events) in _fieldCards)
        {
            var destinations = destinationsFor(source).ToArray();
            foreach (var card in events.Where(IsEventCard))
            {
                var target = new DecisionTarget(Card: card.Card.Id, Field: source);
                if (spell.Card.HandTiming == HandTiming.RemoveEvent)
                    choices.Add(EffectSequence.Option(new CastSpellEffect(spell, new FieldCardSpellEffect(card, source)), target: target));
                else if (destinations.Length > 0)
                {
                    var targets = destinations.Select(destination => EffectSequence.Option(
                        new CastSpellEffect(spell, new FieldCardSpellEffect(card, source, destination.Id)),
                        destination.Id, target with { Field = destination.Id })).ToArray();
                    choices.Add(EffectSequence.Option(new ChooseEffect(targets, Optional: mayDecline,
                        Kind: DecisionKind.SpellEventDestination, Source: spell.Card.Id), target: target));
                }
            }
        }
        return new ChooseEffect(choices, Optional: mayDecline,
            Kind: DecisionKind.SpellEvent, Source: spell.Card.Id);
    }
}
