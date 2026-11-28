#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed record MatchInitialization(
    MatchRules Rules, Dictionary<string, BoardSpace> Spaces, Dictionary<string, CardSetup> Cards,
    Dictionary<string, MatchDeck> Decks, LocalPlayer[] Players, IReadOnlyDictionary<string, int>[] InitialStats,
    PlayerContestSetup? PlayerContest, CardSetup? AlignmentMarker, OpponentGroups Opponents)
{
    public static MatchInitialization Prepare(MatchSetup setup, Random random)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.Players is not { Count: >= MatchSetup.MinimumPlayers and <= MatchSetup.MaximumPlayers } || setup.Spaces is not { Count: > 0 } ||
            setup.FirstPlayer < 0 || setup.FirstPlayer >= setup.Players.Count || setup.ProgressGoal < 1)
            throw new ArgumentException("Expected two to six players, a valid first player and a positive goal.", nameof(setup));

        var rules = new MatchRules(setup);
        var opponents = new OpponentGroups(setup.OpponentGroups, setup.Cards);
        var effects = new EffectDefinitions(rules, (setup.Cards ?? Array.Empty<CardSetup>()).Select(card => card.Id),
            setup.Spaces.Select(space => space.Id), opponents);
        var playerContest = effects.FreezePlayerContest(setup.PlayerContest);
        var cards = FreezeCards(setup, rules, effects, opponents);
        CardSetup? markerCard = null;
        if (setup.AlignmentMarker is { } alignmentMarker)
            markerCard = cards.TryGetValue(alignmentMarker, out var marker) &&
                marker.GoodAlignmentSide is "front" or "reverse"
                ? marker : throw new ArgumentException("An alignment marker needs a supported good side.", nameof(setup));
        var decks = rules.Decks.ToDictionary(
            deck => deck.Id,
            deck => new MatchDeck(deck, deck.Cards.Select(id => GetDeckCard(cards, deck, id))
                .ToArray(), random),
            StringComparer.Ordinal);

        var spaces = FreezeSpaces(setup, cards, rules, effects);
        var players = FreezePlayers(setup, cards, spaces, effects);
        var initialStats = players.Select(player => rules.GetInitialStats(player.InitialStats)).ToArray();
        if (players.Any(player => player.CombatRollRule is { } rule && (rule.Count is < 1 or > 20 ||
            rule.Choice is not ("highest" or "lowest" or "chosen") ||
            (rule.Stat is not null && !initialStats[0].ContainsKey(rule.Stat)))))
            throw new ArgumentException("A combat roll ability must reference an existing stat.", nameof(setup));
        if (cards.Values.SelectMany(card => card.FieldEntryRules!.Concat(card.CardLossRules!)).Concat(
                players.SelectMany(player => player.FieldEntryRules!.Concat(player.CardLossRules!)))
            .SelectMany(rule => rule.Fields).Any(field => !spaces.ContainsKey(field)))
            throw new ArgumentException("A field rule must reference known fields.", nameof(setup));
        return new MatchInitialization(rules, spaces, cards, decks, players, initialStats, playerContest, markerCard, opponents);
    }

    public void InitializeCharacters(string? spellDeck, MatchSpells spells)
    {
        spells.PrepareStartingDeck(spellDeck);
        for (var index = 0; index < Players.Length; index++)
        {
            var player = Players[index];
            if (player.StartingSpells < 0 || player.SpellReserve < 0 ||
                (!spells.HasStartingDeck && (player.StartingSpells > 0 || player.SpellReserve > 0)) ||
                player.FieldRollRetry is { Attempts: < 1 or > 10 } ||
                player.CombatLifeReward is { Stat: not ("power" or "magic") } or { Amount: < 1 } ||
                !ValidTrial(player.SpellDefense, requiresRanges: true) ||
                !ValidTrial(player.DisplaceDefeated, requiresRanges: false) ||
                player.EncounterAbilities?.Any(ability => string.IsNullOrWhiteSpace(ability.Subject) ||
                    !ValidTrial(ability.VictoryRoll, requiresRanges: true)) == true ||
                player.EquipmentRecovery?.Any(recovery => !Spaces.ContainsKey(recovery.Field) ||
                    !Cards.TryGetValue(recovery.Card, out var card) || !card.Collect ||
                    MatchDeck.SourceOf(Decks.Values, card) is not { IsEquipmentStock: true }) == true)
                throw new ArgumentException($"Invalid character rules for '{player.Name}'.");

            foreach (var card in player.InitialCards!)
            {
                if (MatchDeck.SourceOf(Decks.Values, Cards[card]) is { IsEquipmentStock: true } stock && !stock.Take(card))
                    throw new ArgumentException($"The initial equipment '{card}' is unavailable.");
            }
            spells.DrawStartingSpells(index);
        }

        for (var index = 0; index < Players.Length; index++)
            spells.RefillSpellReserve(index);
    }

    private static bool ValidTrial(DiceTrial? trial, bool requiresRanges) => trial is null ||
        (trial.Count is > 0 and <= 100 && trial.Sides is >= 2 and <= 1000 &&
            (!requiresRanges || trial.Success is { Count: > 0 } && trial.Success.All(range =>
                range.Minimum >= trial.Count && range.Minimum <= range.Maximum && range.Maximum <= trial.Count * trial.Sides)));

    private static Dictionary<string, CardSetup> FreezeCards(MatchSetup setup, MatchRules rules, EffectDefinitions effects, OpponentGroups opponents)
    {
        var cards = new Dictionary<string, CardSetup>(StringComparer.Ordinal);
        foreach (var card in setup.Cards ?? Array.Empty<CardSetup>())
        {
            if (card is null || string.IsNullOrWhiteSpace(card.Id) || string.IsNullOrWhiteSpace(card.Name) ||
                !Enum.IsDefined(card.HandTiming) || card.ResolutionOrder is < 0 or > 6 ||
                (card.Collect && (card.RemainOnField || card.RemainUnlessWon)) ||
                (card.RemainUnlessWon && card.Effects is not [ChallengeEffect { IsCombat: true }]) ||
                card.Stock < 0 || (card.Stock > 0 && !card.RemainOnField) ||
                card.AutomaticVictories?.Any(string.IsNullOrWhiteSpace) == true)
                throw new ArgumentException("Each card needs an ID, a name and supported timing.", nameof(setup));

            if (card.Stock > 0)
                rules.RequireStat(card.StockStat);
            if (card.CombatOptions is { } modes &&
                (modes.Any(mode => mode is null || mode.Bonuses is null || mode.Bonuses.Any(bonus => bonus is null) ||
                    (mode.Id is null ? string.IsNullOrWhiteSpace(mode.Label) :
                        string.IsNullOrWhiteSpace(mode.Id) || mode.Label is not null)) ||
                 modes.Where(mode => mode.Id is not null).GroupBy(mode => mode.Id, StringComparer.Ordinal).Any(group => group.Count() > 1)))
                throw new ArgumentException($"Card {card.Id} has invalid combat modes.", nameof(setup));
            foreach (var selector in (card.AutomaticVictories ?? Array.Empty<string>()).Concat(
                (card.CombatOptions ?? Array.Empty<CombatOption>()).SelectMany(mode => mode.Bonuses.Select(bonus => bonus.Opponent))))
                opponents.ValidateSelector(selector);
            cards.Add(card.Id, card with
            {
                OwnedBonuses = (card.OwnedBonuses ?? new Dictionary<string, int>()).ToDictionary(
                    pair => rules.RequireStat(pair.Key).Id, pair => pair.Value),
                CombatOptions = card.CombatOptions?.Select(option => option with
                {
                    Stat = rules.RequireStat(option.Stat).Id,
                    Bonuses = Array.AsReadOnly(option.Bonuses.ToArray())
                }).ToArray(),
                InventoryTrades = effects.FreezeTrades(card.InventoryTrades),
                Effects = effects.FreezeEffects(card.Effects),
                CombatLossRules = card.CombatLossRules?.Select(rule =>
                {
                    if (rule.Stat != null)
                        rules.RequireStat(rule.Stat);
                    if (!rule.Effects.All(EffectDefinitions.SupportsPlayerTarget))
                        throw new ArgumentException("Unsupported action in a combat loss reaction.");
                    return rule with { Effects = effects.FreezeEffects(rule.Effects, combatLoss: true) };
                }).ToArray(),
                Requirements = effects.FreezeRequirements(card.Requirements),
                FieldEntryRules = FreezeFieldRules(effects, card.FieldEntryRules),
                CardLossRules = FreezeFieldRules(effects, card.CardLossRules, allowAnyField: true),
                AutomaticVictories = card.AutomaticVictories?.ToArray()
            });
        }

        return cards;
    }

    private static Dictionary<string, BoardSpace> FreezeSpaces(MatchSetup setup, IReadOnlyDictionary<string, CardSetup> cards,
        MatchRules rules, EffectDefinitions effects)
    {
        var spaces = new Dictionary<string, BoardSpace>(StringComparer.Ordinal);
        foreach (var space in setup.Spaces)
        {
            if (space is null || string.IsNullOrWhiteSpace(space.Id) ||
                string.IsNullOrWhiteSpace(space.Name) || space.ProgressReward < 0 || space.Links is null)
                throw new ArgumentException("Each space needs an ID, a name, links and a nonnegative reward.", nameof(setup));

            if (space.Draw is { } draw)
                rules.ValidateDraw(draw.Deck, draw.Slots, isPrivate: false);

            spaces.Add(space.Id, space with
            {
                Links = Array.AsReadOnly(space.Links.Select(link =>
                {
                    if (link is null)
                        throw new ArgumentException("A board link cannot be empty.", nameof(setup));

                    return link with
                    {
                        Requirements = effects.FreezeRequirements(link.Requirements),
                        RequiredCards = FreezeRequiredCards(link.RequiredCards, cards)
                    };
                }).ToArray()),
                Effects = effects.FreezeEffects(space.Effects),
                FinishRequirements = effects.FreezeRequirements(space.FinishRequirements),
                FinishCards = FreezeRequiredCards(space.FinishCards, cards)
            });
        }

        foreach (var space in spaces.Values)
        {
            if (space.StayRoll is < 1 or > 6 || space.ChoiceRoll is < 1 or > 6 ||
                space.StayRoll.HasValue && space.StayRoll == space.ChoiceRoll)
                throw new ArgumentException($"Invalid movement outcomes at {space.Id}.", nameof(setup));

            if (space.Links.Any(link =>
                string.IsNullOrWhiteSpace(link.Direction) || string.IsNullOrWhiteSpace(link.Destination) ||
                (link.ContinueAs is not null && string.IsNullOrWhiteSpace(link.ContinueAs)) ||
                link.Roll is < 1 or > 6 || link.Kind is not ("path" or "wrap") ||
                (link.Roll.HasValue && link.Roll == space.StayRoll) || !spaces.ContainsKey(link.Destination)))
                throw new ArgumentException($"Invalid route at {space.Id}.", nameof(setup));
        }

        return spaces;
    }

    private static LocalPlayer[] FreezePlayers(MatchSetup setup, IReadOnlyDictionary<string, CardSetup> cards,
        IReadOnlyDictionary<string, BoardSpace> spaces, EffectDefinitions effects)
    {
        if (setup.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.Name) ||
            string.IsNullOrWhiteSpace(player.StartSpace) || !spaces.ContainsKey(player.StartSpace)))
            throw new ArgumentException("Each player needs a name and a valid starting space.", nameof(setup));

        return setup.Players.Select(player => player with
        {
            InventoryTrades = effects.FreezeTrades(player.InventoryTrades),
            SetupEffects = effects.FreezeEffects(player.SetupEffects),
            TurnStartEffects = effects.FreezeEffects(player.TurnStartEffects),
            InitialCards = FreezeRequiredCards(player.InitialCards, cards),
            FieldEntryRules = FreezeFieldRules(effects, player.FieldEntryRules),
            CardLossRules = FreezeFieldRules(effects, player.CardLossRules, allowAnyField: true)
        }).ToArray();
    }

    private static IReadOnlyList<string> FreezeRequiredCards(
        IReadOnlyList<string>? required, IReadOnlyDictionary<string, CardSetup> cards)
    {
        var copy = required?.ToArray() ?? Array.Empty<string>();
        if (copy.Any(id => id is null || !cards.TryGetValue(id, out var card) || !card.Collect))
            throw new ArgumentException("Card requirements must reference collectible cards.");

        return Array.AsReadOnly(copy);
    }

    private static CardSetup GetDeckCard(Dictionary<string, CardSetup> cards, DeckSetup deck, string id)
    {
        if (id is null || !cards.TryGetValue(id, out var card))
            throw new ArgumentException($"Unknown card '{id}' in deck '{deck.Id}'.");
        if (deck.IsPrivate && card.Collect)
            throw new ArgumentException($"Card '{id}' cannot be collected from a private deck.");

        return card;
    }

    private static IReadOnlyList<FieldEntryRule> FreezeFieldRules(EffectDefinitions effects, IReadOnlyList<FieldEntryRule>? rules, bool allowAnyField = false) =>
        (rules ?? Array.Empty<FieldEntryRule>()).Select(rule =>
        {
            if (rule.Fields is null || (!allowAnyField && rule.Fields.Count == 0) || rule.MinimumInventory < 0 ||
                rule.LossResource is { } resource && (!allowAnyField || !EffectDefinitions.IsLossResource(resource)) ||
                rule.Alignment is not null && (allowAnyField || rule.Alignment is not ("good" or "evil" or "neutral")) ||
                rule.PreventHealthLoss && allowAnyField)
                throw new ArgumentException("A field rule needs supported conditions.");
            return rule with { Fields = rule.Fields.ToArray(), Effects = effects.FreezeEffects(rule.Effects, inventoryLoss: allowAnyField) };
        }).ToArray();
}
