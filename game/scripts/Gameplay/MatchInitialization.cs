#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed record MatchInitialization(
    MatchRules Rules, Dictionary<string, BoardSpace> Spaces, Dictionary<string, CardSetup> Cards,
    Dictionary<string, MatchDeck> Decks, LocalPlayer[] Players, IReadOnlyDictionary<string, int>[] InitialStats,
    PlayerContestSetup? PlayerContest, CardSetup? AlignmentMarker, OpponentGroups Opponents, IReadOnlyList<BoardSetup> Boards, IReadOnlyDictionary<string, TimedStatusEffect> Statuses)
{
    public static MatchInitialization Prepare(MatchSetup setup, MatchRandom random, MatchCardInstances instances, bool restoring)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.Players is not { Count: >= MatchSetup.MinimumPlayers and <= MatchSetup.MaximumPlayers } || setup.Spaces is not { Count: > 0 } ||
            setup.FirstPlayer < 0 || setup.FirstPlayer >= setup.Players.Count || setup.ProgressGoal < 1)
            throw new ArgumentException("Expected two to six players, a valid first player and a positive goal.", nameof(setup));

        var (rules, spaces, cards, effects, playerContest, markerCard, opponents) = FreezeDefinitions(setup);
        var decks = rules.Decks.ToDictionary(
            deck => deck.Id,
            deck => new MatchDeck(deck, deck.Cards.Select(id => GetDeckCard(cards, deck, id))
                .ToArray(), random, instances, restoring),
            StringComparer.Ordinal);

        var players = FreezePlayers(setup, cards, spaces, effects);
        var initialStats = players.Select(player => rules.GetInitialStats(player.InitialStats)).ToArray();
        ValidatePlayers(setup, rules, cards, spaces, players, opponents);
        return new MatchInitialization(rules, spaces, cards, decks, players, initialStats, playerContest, markerCard, opponents, MatchBoardGeometry.Freeze(setup.Boards, spaces.Values), effects.Statuses);
    }

    internal static void ValidateCatalog(MatchSetup setup)
    {
        if (setup.ProgressGoal < 1)
            throw new ArgumentException("The catalog needs a positive goal.", nameof(setup));
        var (rules, spaces, cards, effects, _, _, opponents) = FreezeDefinitions(setup);
        MatchBoardGeometry.Freeze(setup.Boards, spaces.Values);
        foreach (var deck in rules.Decks)
            foreach (var id in deck.Cards)
                GetDeckCard(cards, deck, id);
        var players = FreezePlayers(setup with { Players = setup.CharacterPool! }, cards, spaces, effects);
        foreach (var player in players)
            rules.GetInitialStats(player.InitialStats);
        ValidatePlayers(setup, rules, cards, spaces, players, opponents);
    }

    private static (MatchRules Rules, Dictionary<string, BoardSpace> Spaces, Dictionary<string, CardSetup> Cards,
        EffectDefinitions Effects, PlayerContestSetup? PlayerContest, CardSetup? MarkerCard, OpponentGroups Opponents)
        FreezeDefinitions(MatchSetup setup)
    {
        var rules = new MatchRules(setup);
        var opponents = new OpponentGroups(setup.OpponentGroups, setup.Cards);
        var effects = new EffectDefinitions(rules,
            (setup.Cards ?? Array.Empty<CardSetup>()).Select(card =>
                card?.Id ?? throw new ArgumentException("Each card needs an ID.", nameof(setup))),
            setup.Spaces.Select(space =>
                space?.Id ?? throw new ArgumentException("Each space needs an ID.", nameof(setup))), opponents);
        var playerContest = effects.FreezePlayerContest(setup.PlayerContest);
        var cards = FreezeCards(setup, rules, effects, opponents);
        CardSetup? markerCard = null;
        if (setup.AlignmentMarker is { } alignmentMarker)
            markerCard = cards.TryGetValue(alignmentMarker, out var marker) &&
                marker.GoodAlignmentSide is "front" or "reverse"
                ? marker : throw new ArgumentException("An alignment marker needs a supported good side.", nameof(setup));
        var spaces = FreezeSpaces(setup, cards, rules, effects);
        return (rules, spaces, cards, effects, playerContest, markerCard, opponents);
    }

    private static void ValidatePlayers(MatchSetup setup, MatchRules rules, Dictionary<string, CardSetup> cards,
        Dictionary<string, BoardSpace> spaces, LocalPlayer[] players, OpponentGroups opponents)
    {
        if (setup.SpellDeck is { } spellDeck && (!rules.TryGetDeck(spellDeck, out var deck) || !deck.IsPrivate))
            throw new ArgumentException("Starting spell and reserve rules require a private spell deck.", nameof(setup));
        foreach (var player in players)
        {
            if (player.StartingSpells < 0 || player.SpellReserve < 0 || player.SpellTheftCount < 0 ||
                (setup.SpellDeck is null && (player.StartingSpells > 0 || player.SpellReserve > 0)) ||
                player.FieldRollRetry is { Context: not "prayer" } or { Attempts: < 1 } ||
                player.CombatLifeReward is { Stat: not ("power" or "magic") } or { Amount: < 1 } ||
                !ValidTrial(player.SpellDefense, requiresRanges: true) || !player.OptionalSpellDefense && player.SpellDefense is null ||
                player.SpellDefense?.Success?.Any(range => range.Opponent is not null) == true ||
                !ValidTrial(player.DisplaceDefeated, requiresRanges: false) ||
                player.EquipmentRecovery?.Any(recovery => recovery is null || string.IsNullOrWhiteSpace(recovery.Field) ||
                    string.IsNullOrWhiteSpace(recovery.Card) || !spaces.ContainsKey(recovery.Field) ||
                    !cards.TryGetValue(recovery.Card, out var card) || !card.Collect ||
                    !rules.Decks.Any(stock => stock.ReturnDiscarded && stock.Cards.Contains(recovery.Card))) == true)
                throw new ArgumentException($"Invalid character rules for '{player.Name}'.", nameof(setup));
            opponents.ValidateSelector(player.CombatRollRule?.Opponent);
            foreach (var ability in player.EncounterAbilities ?? Array.Empty<EncounterAbility>())
            {
                if (ability is null || string.IsNullOrWhiteSpace(ability.Subject) ||
                    !ValidTrial(ability.VictoryRoll, requiresRanges: true))
                    throw new ArgumentException($"Invalid encounter ability for '{player.Name}'.", nameof(setup));
                opponents.ValidateSelector(ability.Subject);
                opponents.ValidateSelector(ability.Opponent);
                foreach (var range in ability.VictoryRoll?.Success ?? Array.Empty<DiceRange>())
                    opponents.ValidateSelector(range.Opponent);
            }
        }
        if (players.Any(player => player.CombatRollRule is { } rule && (rule.Count is < 1 or > 100 ||
            rule.Choice is not ("highest" or "lowest" or "chosen"))))
            throw new ArgumentException("A combat roll ability needs a supported rule and one to one hundred rolls.", nameof(setup));
        foreach (var stat in players.Select(player => player.CombatRollRule?.Stat).OfType<string>())
            rules.RequireStat(stat);
        if (cards.Values.SelectMany(card => card.FieldEntryRules!.Concat(card.CardLossRules!)).Concat(
                players.SelectMany(player => player.FieldEntryRules!.Concat(player.CardLossRules!)))
            .SelectMany(rule => rule.Fields).Any(field => !spaces.ContainsKey(field)))
            throw new ArgumentException("A field rule must reference known fields.", nameof(setup));
        foreach (var card in cards.Values)
            if (card.FieldBonuses?.Any(bonus => string.IsNullOrWhiteSpace(bonus.Field) || !spaces.ContainsKey(bonus.Field)) == true)
                throw new ArgumentException($"Field bonus on '{card.Id}' must reference a known field.", nameof(setup));
    }

    public void InitializeCharacters(MatchSpells spells, bool deferStartingSpells)
    {
        for (var index = 0; index < Players.Length; index++)
        {
            var player = Players[index];
            foreach (var card in player.InitialCards!)
            {
                if (MatchDeck.SourceOf(Decks.Values, Cards[card]) is { IsEquipmentStock: true } stock && !stock.Take(card))
                    throw new ArgumentException($"The initial equipment '{card}' is unavailable.");
            }
            if (!deferStartingSpells)
                spells.DrawStartingSpells(index);
        }

        if (!deferStartingSpells)
            for (var index = 0; index < Players.Length; index++)
                spells.RefillSpellReserve(index);
    }

    private static bool ValidTrial(DiceTrial? trial, bool requiresRanges)
    {
        if (trial is null)
            return true;
        if (trial.Count is < 1 or > 100 || trial.Sides is < 2 or > 1000)
            return false;
        if (!requiresRanges)
            return trial.Success is not { Count: > 0 };
        if (trial.Success is not { Count: > 0 } ranges || ranges.Any(range => range is null ||
            range.Minimum < trial.Count || range.Minimum > range.Maximum || range.Maximum > trial.Count * trial.Sides))
            return false;
        var ordered = ranges.OrderBy(range => range.Minimum).ToArray();
        return ordered.Zip(ordered.Skip(1)).All(pair => pair.First.Maximum < pair.Second.Minimum);
    }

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
                card.SpellChoiceCount < 0 ||
                card.SpellTriggers is { Count: > 0 } configuredTriggers &&
                    (card.HandTiming is not (HandTiming.MoveEvent or HandTiming.RemoveEvent) ||
                        configuredTriggers.Distinct(StringComparer.Ordinal).Count() != configuredTriggers.Count ||
                        configuredTriggers.Any(trigger => trigger is not ("turn_start" or "after_movement"))) ||
                card.AutomaticVictories?.Any(string.IsNullOrWhiteSpace) == true ||
                card.OptionalVictories?.Any(string.IsNullOrWhiteSpace) == true ||
                card.RequiredSpellTargetTriggers is { } triggers &&
                    (card.HandTiming is not (HandTiming.MoveEvent or HandTiming.RemoveEvent) ||
                        triggers.Distinct(StringComparer.Ordinal).Count() != triggers.Count ||
                        triggers.Any(trigger => trigger is not ("turn_start" or "after_movement") ||
                            card.SpellTriggers?.Contains(trigger) != true)))
                throw new ArgumentException("Each card needs an ID, a name and supported timing.", nameof(setup));

            if (card.Stock > 0)
                rules.RequireStat(card.StockStat);
            if (card.CombatLossRules?.Any(rule => rule is null || rule.Effects is null) == true ||
                card.FieldBonuses?.Any(bonus => bonus is null) == true)
                throw new ArgumentException($"Card {card.Id} has an incomplete reaction.", nameof(setup));
            foreach (var bonus in card.FieldBonuses ?? Array.Empty<FieldBonus>())
                if (bonus.Stat is { } stat)
                    rules.RequireStat(stat);
            if (card.CombatOptions is { } modes &&
                (modes.Any(mode => mode is null || mode.Bonuses is null || mode.Bonuses.Any(bonus => bonus is null) ||
                    string.IsNullOrWhiteSpace(mode.Id)) ||
                 modes.GroupBy(mode => mode.Id, StringComparer.Ordinal).Any(group => group.Count() > 1)))
                throw new ArgumentException($"Card {card.Id} has invalid combat modes.", nameof(setup));
            foreach (var selector in (card.AutomaticVictories ?? Array.Empty<string>())
                .Concat(card.OptionalVictories ?? Array.Empty<string>()).Concat(
                (card.CombatOptions ?? Array.Empty<CombatOption>()).SelectMany(mode =>
                    mode.Bonuses.Select(bonus => bonus.Opponent).Append(mode.Opponent))).Concat(
                (card.CombatLossRules ?? Array.Empty<CombatLossRule>()).Select(rule => rule.Opponent)))
                opponents.ValidateSelector(selector);
            cards.Add(card.Id, card with
            {
                OwnedBonuses = (card.OwnedBonuses ?? new Dictionary<string, int>()).ToDictionary(
                    pair => rules.RequireStat(pair.Key).Id, pair => pair.Value),
                CombatOptions = card.CombatOptions?.Select(option => option with
                {
                    Stat = rules.RequireStat(option.Stat).Id,
                    Conditions = effects.FreezeCombatConditions(option.Conditions),
                    Bonuses = Array.AsReadOnly(option.Bonuses.Select(bonus => bonus with
                    {
                        Conditions = effects.FreezeCombatConditions(bonus.Conditions)
                    }).ToArray())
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
                FieldBonuses = card.FieldBonuses?.ToArray(),
                SpellTriggers = card.SpellTriggers?.ToArray(),
                RequiredSpellTargetTriggers = card.RequiredSpellTargetTriggers?.ToArray(),
                AutomaticVictories = card.AutomaticVictories?.ToArray(),
                OptionalVictories = card.OptionalVictories?.ToArray()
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

            if (space.Pawn is { } pawn && (!(pawn.X >= 0 && pawn.X <= 1) || !(pawn.Y >= 0 && pawn.Y <= 1)))
                throw new ArgumentException($"Invalid pawn coordinates at {space.Id}.", nameof(setup));
            if (!float.IsFinite(space.PreviewRotation) || space.Polygon is { } outline &&
                (outline.Count < 3 || outline.Distinct().Count() != outline.Count || outline.Any(point => !MatchBoardGeometry.InBounds(point))))
                throw new ArgumentException($"Invalid outline at '{space.Id}'.", nameof(setup));
            if (space.Draw is { } draw)
            {
                if (draw.Slots < 1)
                    throw new ArgumentException($"Invalid field draw at {space.Id}.", nameof(setup));
                rules.ValidateDraw(draw.Deck, draw.Slots, isPrivate: false);
            }

            spaces.Add(space.Id, space with
            {
                Polygon = space.Polygon is { } points ? Array.AsReadOnly(points.ToArray()) : null,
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
            if (space.Links.Where(link => link.Requirements!.Count == 0 && link.RequiredCards!.Count == 0)
                .GroupBy(link => (link.Destination, link.Direction, link.Roll, link.ContinueAs))
                .Any(group => group.Count() > 1))
                throw new ArgumentException($"Duplicate route at {space.Id}.", nameof(setup));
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
            if (rule is null || rule.Fields is null || (!allowAnyField && rule.Fields.Count == 0) || rule.MinimumInventory < 0 ||
                rule.LossResource is { } resource && (!allowAnyField || !EffectDefinitions.IsLossResource(resource)) ||
                rule.Alignment is not null && (allowAnyField || rule.Alignment is not ("good" or "evil" or "neutral")) ||
                rule.PreventHealthLoss && allowAnyField)
                throw new ArgumentException("A field rule needs supported conditions.");
            return rule with { Fields = rule.Fields.ToArray(), Effects = effects.FreezeEffects(rule.Effects, inventoryLoss: allowAnyField) };
        }).ToArray();
}
