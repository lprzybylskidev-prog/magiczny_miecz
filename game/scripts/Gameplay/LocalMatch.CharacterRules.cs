#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed record RetryTableEffect(RollTableEffect Table, int Remaining) : MatchEffect;
internal sealed record SacrificeCompanionEffect(int Index, int Amount) : MatchEffect;

public sealed partial class LocalMatch
{
    private MatchDeck? _spellDeck;
    private readonly HashSet<DrawnCard> _drawnThisEncounter = new();

    private void InitializeCharacterRules(string? spellDeck)
    {
        if (spellDeck is not null && (!_decks.TryGetValue(spellDeck, out _spellDeck) || !_spellDeck.IsPrivate))
            throw new ArgumentException("Starting spell and reserve rules require a private spell deck.");

        if (_spellDeck is { } initialSpells && _playerDefinitions.Select((player, index) =>
                (long)Math.Min(Math.Max(player.StartingSpells, player.SpellReserve),
                    _rules.HandCapacity(_players[index].Stats) ?? int.MaxValue)).Sum() > initialSpells.Status.Remaining)
            throw new ArgumentException("Talia zaklęć nie wystarcza na zapas początkowy wybranych postaci.");

        for (var index = 0; index < _playerDefinitions.Length; index++)
        {
            var player = _playerDefinitions[index];
            if (player.StartingSpells < 0 || player.SpellReserve < 0 || player.CompanionLife < 0 ||
                (_spellDeck is null && (player.StartingSpells > 0 || player.SpellReserve > 0)) ||
                player.FieldRollRetry is { Attempts: < 1 or > 10 } ||
                player.CombatLifeReward is { Stat: not ("power" or "magic") } or { Amount: < 1 } ||
                !ValidTrial(player.SpellDefense, requiresRanges: true) ||
                !ValidTrial(player.DisplaceDefeated, requiresRanges: false) ||
                player.EncounterAbilities?.Any(ability => string.IsNullOrWhiteSpace(ability.Subject) ||
                    !ValidTrial(ability.VictoryRoll, requiresRanges: true)) == true ||
                player.EquipmentRecovery?.Any(recovery => !_spaces.ContainsKey(recovery.Field) ||
                    !_cards.TryGetValue(recovery.Card, out var card) || !card.Collect ||
                    SourceDeck(card) is not { IsEquipmentStock: true }) == true)
                throw new ArgumentException($"Invalid character rules for '{player.Name}'.");

            foreach (var card in player.InitialCards!)
            {
                if (SourceDeck(_cards[card]) is { IsEquipmentStock: true } stock && !stock.Take(card))
                    throw new ArgumentException($"The initial equipment '{card}' is unavailable.");
            }
            var capacity = _rules.HandCapacity(_players[index].Stats) ?? int.MaxValue;
            _spellDeck?.DrawInto(_hands[index], Math.Min(player.StartingSpells, capacity));
        }

        for (var index = 0; index < _players.Length; index++)
            RefillSpellReserve(index);
    }

    private static bool ValidTrial(DiceTrial? trial, bool requiresRanges) => trial is null ||
        (trial.Count is > 0 and <= 100 && trial.Sides is >= 2 and <= 1000 &&
            (!requiresRanges || trial.Success is { Count: > 0 } && trial.Success.All(range =>
                range.Minimum >= trial.Count && range.Minimum <= range.Maximum && range.Maximum <= trial.Count * trial.Sides)));

    private void RefillSpellReserve(int player)
    {
        if (_spellDeck is not { } deck)
            return;
        var capacity = _rules.HandCapacity(_players[player].Stats) ?? int.MaxValue;
        var reserve = Math.Min(_playerDefinitions[player].SpellReserve, capacity);
        deck.DrawInto(_hands[player], reserve - _hands[player].Count);
    }

    public bool CanSkipFieldFaceDown => Phase == TurnPhase.Resolve && _choice is null && !MustDiscard &&
        _playerDefinitions[ActivePlayerIndex].SkipFieldFaceDown;

    public void SkipFieldFaceDown()
    {
        RequirePhase(TurnPhase.Resolve);
        if (!CanSkipFieldFaceDown)
            throw new InvalidOperationException("This player must explore the field normally.");
        FillFieldSlots(CurrentSpace, revealed: false);
        CompleteEncounter();
    }

    private void FillFieldSlots(BoardSpace space, bool revealed = true)
    {
        _drawnThisEncounter.Clear();
        if (space.Draw is not { } draw)
            return;

        var cards = _fieldCards[space.Id];
        var previousCount = cards.Count;
        _decks[draw.Deck].DrawInto(cards, draw.Slots - previousCount, revealed);
        _drawnThisEncounter.UnionWith(cards.Skip(previousCount));
    }

    private bool ResolveAutomaticVictories()
    {
        var opponents = ActivePlayer.Inventory.SelectMany(item =>
            _cards[item.Id].AutomaticVictories ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);
        if (opponents.Count == 0)
            return false;

        var order = _encounter.Peek().Card.ResolutionOrder;
        var defeated = _encounter.TakeWhile(drawn => drawn.Card.ResolutionOrder == order)
            .Where(drawn => drawn.Card.RemainUnlessWon && (opponents.Contains(drawn.Card.Id) ||
                drawn.Card.EncounterKind is { } kind && opponents.Contains(kind))).ToArray();
        if (defeated.Length == 0)
            return false;

        var remaining = _encounter.Where(drawn => !defeated.Contains(drawn)).ToArray();
        _encounter.Clear();
        foreach (var drawn in remaining)
            _encounter.Enqueue(drawn);
        foreach (var drawn in defeated)
        {
            _fieldCards[CurrentSpace.Id].Remove(drawn);
            drawn.Deck?.Discard(drawn.Card);
        }
        if (_encounter.Count == 0)
            CompleteEncounter();
        return true;
    }

    private bool OfferEncounterAbility(DrawnCard drawn)
    {
        var card = drawn.Card;
        var ability = _playerDefinitions[ActivePlayerIndex].EncounterAbilities?.FirstOrDefault(rule =>
            (!rule.NewlyDrawn || _drawnThisEncounter.Contains(drawn)) &&
            (rule.Subject == card.Id || rule.Subject == card.EncounterKind));
        if (ability is null)
            return false;

        if (!ability.Optional)
            UseEncounterAbility(drawn, ability);
        else
        {
            _encounterAbility = (drawn, ability);
            _choice = new ChooseEffect($"Zdolność postaci · {card.Name}", new[]
            {
                EffectOptionFor(ability.VictoryRoll is null ? "Pomiń kartę" : "Spróbuj pokonać rzutem",
                    new ResolveEncounterAbilityEffect(true)),
                EffectOptionFor("Rozpatrz normalnie", new ResolveEncounterAbilityEffect(false))
            });
        }
        return true;
    }

    private (DrawnCard Drawn, EncounterAbility Ability)? _encounterAbility;

    private void ResolveEncounterAbility(bool use)
    {
        var (drawn, ability) = _encounterAbility!.Value;
        _encounterAbility = null;
        if (use)
            UseEncounterAbility(drawn, ability);
        else
            ResolveOrdinaryEncounter();
    }

    private void UseEncounterAbility(DrawnCard drawn, EncounterAbility ability)
    {
        if (ability.VictoryRoll is not { } trial)
            FinishCard(new[] { drawn }, won: false, bypassCombat: true, ignored: true);
        else if (Succeeds(trial))
            FinishCard(new[] { drawn }, won: false, bypassCombat: true);
        else
            ResolveOrdinaryEncounter();
    }

    private int SumDice(int count, int sides) => Enumerable.Range(0, count).Sum(_ => RollDie(sides));

    private bool Succeeds(DiceTrial trial)
    {
        var result = SumDice(trial.Count, trial.Sides);
        LastTableRoll = result;
        return trial.Success!.Any(range => result >= range.Minimum && result <= range.Maximum);
    }

    private bool OfferTableRetry(RollTableEffect table, int roll, int? remaining = null)
    {
        if (table.Context is null || _playerDefinitions[ActivePlayerIndex].FieldRollRetry is not { } retry ||
            retry.Context != table.Context)
            return false;
        _choice = new ChooseEffect($"Rzut {roll} · powtórzyć?", new[]
        {
            EffectOptionFor($"Zachowaj {roll}", new ApplyRollResultEffect(table, roll)),
            EffectOptionFor("Powtórz rzut", new RetryTableEffect(table, (remaining ?? retry.Attempts) - 1))
        });
        return true;
    }

    public IEnumerable<ChoiceOption> CompanionLifeOptions =>
        Phase is TurnPhase.Roll or TurnPhase.Resolve or TurnPhase.End && _choice is null && !MustDiscard &&
        _playerDefinitions[ActivePlayerIndex].CompanionLife > 0
            ? ActivePlayer.Inventory.Select((card, index) => (card, index))
                .Where(entry => _cards[entry.card.Id].IsCompanion)
                .Select(entry => new ChoiceOption(entry.index, entry.card.Name))
            : Enumerable.Empty<ChoiceOption>();

    public void ExchangeCompanionForLife(int index)
    {
        if (!CompanionLifeOptions.Any(option => option.Index == index))
            throw new InvalidOperationException("The companion cannot be exchanged.");
        BeginEffects(new[] { new SacrificeCompanionEffect(index, _playerDefinitions[ActivePlayerIndex].CompanionLife) });
    }

    private void TakePlayerHealth(TakePlayerHealthEffect effect)
    {
        var initial = _players[effect.Loser].Stats["health"];
        ChangeStat(effect.Loser, "health", -effect.Amount);
        if (effect.Transfer)
            ChangeStat(effect.Winner, "health", initial - _players[effect.Loser].Stats["health"]);
    }

    public IEnumerable<ChoiceOption> EquipmentRecoveryOptions =>
        Phase == TurnPhase.Resolve && _choice is null && !MustDiscard &&
        _playerDefinitions[ActivePlayerIndex].EquipmentRecovery is { } rules
            ? rules.Select((rule, index) => (rule, index)).Where(entry => entry.rule.Field == CurrentSpace.Id &&
                ActivePlayer.Inventory.All(item => item.Id != entry.rule.Card) &&
                SourceDeck(_cards[entry.rule.Card])!.HasAvailable(entry.rule.Card))
                .Select(entry => new ChoiceOption(entry.index, _cards[entry.rule.Card].Name))
            : Enumerable.Empty<ChoiceOption>();

    public void RecoverEquipment(int index)
    {
        if (!EquipmentRecoveryOptions.Any(option => option.Index == index))
            throw new InvalidOperationException("The equipment cannot be recovered here.");
        var card = _cards[_playerDefinitions[ActivePlayerIndex].EquipmentRecovery![index].Card];
        SourceDeck(card)!.Take(card.Id);
        CollectEquipment(card);
    }

    private void CollectEquipment(CardSetup card) =>
        _players[ActivePlayerIndex] = ActivePlayer with
        {
            Inventory = Array.AsReadOnly(ActivePlayer.Inventory.Append(ToCardView(card)).ToArray())
        };

    private bool OfferDisplacement(DisplacePlayerEffect effect)
    {
        var roll = SumDice(effect.Trial.Count, effect.Trial.Sides);
        LastTableRoll = roll;
        var options = FindDestinations(effect.Player, roll)
            .Where(id => id != _players[effect.Player].SpaceId)
            .OrderBy(SpaceName, StringComparer.CurrentCulture)
            .Select(id => EffectOptionFor(SpaceName(id), new RelocatePlayerEffect(effect.Player, id)))
            .ToArray();
        if (options.Length == 0)
            return false;
        _choice = new ChooseEffect($"Wybierz, dokąd przepędzić postać · rzut {roll}", options);
        return true;
    }

    private IEnumerable<BoardSpace> RelocationDestinations(string destination) => _spaces.Values
        .Where(space => space.Id != CurrentSpace.Id && !_relocationTrail.Contains(space.Id) &&
            (destination == "same_ring" ? space.Board == CurrentSpace.Board && space.Area == CurrentSpace.Area : space.Id == destination));

    private bool CanUseFieldSpell(CardSetup card) =>
        (Phase == TurnPhase.Roll && !HasMoved && card.SpellTriggers?.Contains("turn_start") == true ||
            Phase == TurnPhase.Resolve && card.SpellTriggers?.Contains("after_movement") == true) &&
        _fieldCards.Any(entry => entry.Value.Any(IsEventCard) &&
            (card.HandTiming == HandTiming.RemoveEvent || EventDestinations(entry.Key).Any()));

    private bool OfferSpellTargets(DrawnCard spell)
    {
        switch (spell.Card.HandTiming)
        {
            case HandTiming.MoveEvent or HandTiming.RemoveEvent:
                OfferFieldSpell(spell);
                return true;
            case HandTiming.OpeningSpell:
                BeginEffects(new[] { new CastSpellEffect(spell, new SpellEffects(spell.Card.Effects!)) });
                return true;
            case HandTiming.RestorePlayer:
                BeginEffects(new[] { new ChooseEffect("Komu przywrócić początkowe Życie?",
                    _players.Select((player, index) => EffectOptionFor(player.Name,
                        new CastSpellEffect(spell, new HealPlayerEffect(index), index))).ToArray(), Optional: true) });
                return true;
            case HandTiming.ReplaceMovement:
                var targets = RelocationDestinations("same_ring").Select(space => EffectOptionFor(space.Name,
                    new CastSpellEffect(spell, new RelocateToEffect(space.Id, ExploreOnArrival: true)))).ToArray();
                BeginEffects(new[] { new ChooseEffect("Na które pole się przenieść?", targets, Optional: true) });
                return true;
            default:
                return false;
        }
    }

    private void OfferFieldSpell(DrawnCard spell)
    {
        var choices = new List<EffectOption>();
        foreach (var (source, events) in _fieldCards)
        {
            var destinations = EventDestinations(source).ToArray();
            foreach (var card in events.Where(IsEventCard))
            {
                var label = $"{SpaceName(source)} · {card.Card.Name}";
                if (spell.Card.HandTiming == HandTiming.RemoveEvent)
                    choices.Add(EffectOptionFor(label, new CastSpellEffect(spell, new FieldCardSpellEffect(card, source))));
                else if (destinations.Length > 0)
                {
                    var targets = destinations.Select(destination => EffectOptionFor(destination.Name,
                        new CastSpellEffect(spell, new FieldCardSpellEffect(card, source, destination.Id)))).ToArray();
                    choices.Add(EffectOptionFor(label, new ChooseEffect("Na które pole przenieść kartę?", targets, Optional: true)));
                }
            }
        }
        BeginEffects(new[] { new ChooseEffect("Wybierz odkrytą kartę Zdarzeń", choices, Optional: true) });
    }
}

internal sealed record ResolveEncounterAbilityEffect(bool Use) : MatchEffect;
