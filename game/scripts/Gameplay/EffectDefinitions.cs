#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal sealed class EffectDefinitions(MatchRules rules, IEnumerable<string> cardIds, IEnumerable<string> fieldIds, OpponentGroups opponents)
{
    private readonly MatchRules _rules = rules;
    private readonly HashSet<string> _cardIds = cardIds.ToHashSet();
    private readonly HashSet<string> _fieldIds = fieldIds.ToHashSet();

    private readonly Dictionary<string, TimedStatusEffect> _statuses = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, TimedStatusEffect> Statuses => _statuses;

    public static bool IsLossResource(string value) => value is "item" or "companion" or "item_or_companion";
    public PlayerContestSetup? FreezePlayerContest(PlayerContestSetup? contest)
    {
        if (contest is null)
            return null;

        _rules.RequireStat(contest.Stat);
        return contest with
        {
            OnSuccess = FreezeEffects(contest.OnSuccess),
            OnFailure = FreezeEffects(contest.OnFailure),
            OnTie = FreezeEffects(contest.OnTie)
        };
    }

    public IReadOnlyList<StatRequirement> FreezeRequirements(IReadOnlyList<StatRequirement>? requirements)
    {
        var copy = requirements?.ToArray() ?? Array.Empty<StatRequirement>();
        foreach (var requirement in copy)
        {
            if (requirement is null)
                throw new ArgumentException("A stat requirement cannot be empty.");

            _rules.RequireStat(requirement.Stat);
        }

        return Array.AsReadOnly(copy);
    }

    public IReadOnlyList<MatchEffect> FreezeEffects(IReadOnlyList<MatchEffect>? effects,
        bool inventoryTarget = false, bool combatLoss = false, bool onArrival = false, bool inventoryLoss = false) =>
        Array.AsReadOnly(effects?.Select(effect => FreezeEffect(effect, inventoryTarget, combatLoss, onArrival, inventoryLoss))
            .ToArray() ?? Array.Empty<MatchEffect>());

    private MatchEffect FreezeEffect(MatchEffect effect, bool inventoryTarget = false, bool combatLoss = false,
        bool onArrival = false, bool inventoryLoss = false)
    {
        IReadOnlyList<MatchEffect> Children(IReadOnlyList<MatchEffect>? children) =>
            FreezeEffects(children, inventoryTarget, combatLoss, onArrival, inventoryLoss);

        switch (effect)
        {
            case ChangeStatEffect change:
                _rules.RequireStat(change.Stat);
                return change;
            case DrawHandEffect draw:
                _rules.ValidateDraw(draw.Deck, draw.Count, isPrivate: true);
                return draw;
            case ChallengeEffect challenge:
                _rules.RequireStat(challenge.Stat);
                if (challenge.RollCount is < 1 or > 100 || challenge.OpponentRollCount is < 1 or > 100 ||
                    challenge.RollChoice is not ("highest" or "lowest" or "chosen") ||
                    challenge.OpponentRollChoice is not ("highest" or "lowest" or "chosen"))
                    throw new ArgumentException("Each participant needs one to one hundred rolls and a supported rule for keeping a result.");
                if (challenge.OpponentGroups is { Count: > 0 } && (!challenge.IsCombat || challenge.PlayerOpponent))
                    throw new ArgumentException("Only combat with a generated opponent can specify opponent groups.");
                return challenge with
                {
                    OnSuccess = Children(challenge.OnSuccess),
                    OnFailure = Children(challenge.OnFailure),
                    OnTie = Children(challenge.OnTie),
                    OpponentGroups = opponents.FreezeMembership(challenge.OpponentGroups)
                };
            case ChooseEffect choice:
                if (choice.Options is not { Count: > 0 } ||
                    (choice.Repeat && !choice.Optional) ||
                    choice.Value is not null || choice.Player is not null ||
                    choice.Options.Any(option => option is null || option.Effects is null || option.CombatMode is not null ||
                        option.Target is not null || option.Value is not null))
                    throw new ArgumentException("A choice needs available continuations and a bounded repetition.");
                if (choice.Kind is not (DecisionKind.Action or DecisionKind.OptionalAction) ||
                    choice.Source is not { } source || (!_cardIds.Contains(source) && !_fieldIds.Contains(source)) ||
                    choice.Options.Any(option => string.IsNullOrWhiteSpace(option.Id)) ||
                    choice.Options.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() != choice.Options.Count ||
                    choice.Kind == DecisionKind.Action && choice.Options.Any(option => !IsCatalogOptionId(option.Id)) ||
                    choice.Kind == DecisionKind.OptionalAction &&
                    (!choice.Optional || choice.Repeat || choice.Options is not [{ Id: "apply" }]))
                    throw new ArgumentException("A configured choice needs a source and distinct option IDs.");

                return choice with
                {
                    Options = Array.AsReadOnly(choice.Options.Select(option => option with
                    {
                        Effects = Children(option.Effects),
                        Requirements = FreezeRequirements(option.Requirements)
                    }).ToArray())
                };
            case TradeEffect trade:
                _rules.RequireStat(trade.Give);
                _rules.RequireStat(trade.Receive);
                if (trade.Give == trade.Receive || trade.GiveAmount <= 0 || trade.ReceiveAmount <= 0 ||
                    trade.RequireFirstExchange && !trade.Repeat)
                    throw new ArgumentException("A trade needs two distinct stats and positive quantities.");

                return trade with { OnUnavailable = Children(trade.OnUnavailable) };
            case RollTableEffect table:
                if (table.Count is < 1 or > 100 || table.Sides is < 2 or > 1000 ||
                    table.Ranges is not { Count: > 0 } ||
                    table.Ranges.Any(range => range is null ||
                        (table.AdjustmentStat is null && (range.Minimum < table.Count || range.Maximum > table.Count * table.Sides)) ||
                        range.Minimum > range.Maximum || range.Effects is null))
                    throw new ArgumentException("A roll table needs valid dice and reachable ranges.");

                if (table.ClampToRanges && table.AllowUnmatched ||
                    table.AdjustmentStat is null && (table.SubtractStat || table.Context == "stat_check") ||
                    table.AdjustmentStat is not null && !table.ClampToRanges && !table.AllowUnmatched)
                    throw new ArgumentException("Invalid roll table adjustment or unmatched result policy.");

                if (table.AdjustmentStat is { } adjustmentStat)
                    _rules.RequireStat(adjustmentStat);
                var ranges = table.Ranges.OrderBy(range => range.Minimum).ToArray();
                for (var index = 1; index < ranges.Length; index++)
                {
                    if (ranges[index - 1].Maximum >= ranges[index].Minimum)
                        throw new ArgumentException("Roll table ranges must not overlap.");
                    if (!table.AllowUnmatched && (long)ranges[index - 1].Maximum + 1 != ranges[index].Minimum)
                        throw new ArgumentException("Roll table ranges must cover their results or allow unmatched results.");
                }
                if (!table.AllowUnmatched && !table.ClampToRanges &&
                    (ranges[0].Minimum != table.Count || ranges[^1].Maximum != table.Count * table.Sides))
                    throw new ArgumentException("Roll table must cover the possible dice results.");
                return table with
                {
                    Ranges = Array.AsReadOnly(ranges.Select(range => range with
                        { Effects = Children(range.Effects) }).ToArray())
                };
            case ConditionalEffect condition:
                if (condition.OnMatch is null)
                    throw new ArgumentException("A conditional effect needs requirements and a matching branch.");
                var predicate = FreezePredicate(condition.Predicate, combatLoss, onArrival);
                return condition with
                {
                    Requirements = predicate.Requirements,
                    OnMatch = Children(condition.OnMatch),
                    Otherwise = Children(condition.Otherwise),
                    Alignments = predicate.Alignments
                };
            case ConditionSetEffect conditions when conditions.Tests is { Count: >= 1 and <= 30 } && conditions.Effects is { Count: > 0 }:
                return conditions with
                {
                    Tests = Array.AsReadOnly(conditions.Tests.Select(test => FreezePredicate(test, combatLoss, onArrival)).ToArray()),
                    Effects = Children(conditions.Effects)
                };
            case WinMatchEffect:
                return effect;
            case SkipTurnsEffect skip when skip.Turns > 0 && skip.Target is "self" or "one" or "area" or "all" or "ring":
                return skip;
            case HealEffect { Amount: > 0 }:
                _rules.RequireStat("health");
                return effect;
            case TakeStockEffect { Amount: > 0 }:
                return effect;
            case RecruitSourceEffect recruit when recruit.HealthCost > 0:
                _rules.RequireStat("health");
                return recruit;
            case OfferSpellEffect offer when offer.Count > 0 && offer.Alignment is "any" or "good" or "neutral" or "evil":
                _rules.ValidateDraw(offer.Deck, offer.Count, isPrivate: true);
                return offer;
            case PlayerTargetsEffect targeted when targeted.Target is "one" or "area" or "all" &&
                targeted.Effect is ChangeStatEffect { OtherPlayer: false } or HealEffect or OfferSpellEffect or TimedStatusEffect:
                return targeted with { Effect = FreezeEffect(targeted.Effect, inventoryTarget, combatLoss, onArrival, inventoryLoss) };
            case GroupEffect group when group.Scope == "players" || group.Scope == "alignment" &&
                    group.Alignment is "good" or "neutral" or "evil" || group.Scope == "ring" && !string.IsNullOrEmpty(group.Ring):
                if (group.Effects is null || !group.Effects.All(SupportsPlayerTarget))
                    throw new ArgumentException("Unsupported action for a player group.");
                return group with { Effects = Children(group.Effects) };
            case GroupEffect group when group.Effects is not null && group.Scope is "once" or "inventory" or "companion" or "item":
                return group with { Effects = FreezeEffects(group.Effects, inventoryTarget || group.Scope != "once",
                    combatLoss, onArrival, inventoryLoss) };
            case TimedStatusEffect status when status.Turns > 0 && _cardIds.Contains(status.Marker) &&
                    (status.Status is null || !string.IsNullOrWhiteSpace(status.Status) && status.Status != "unresolved") &&
                    status.Restrictions != null && status.Restrictions.All(value => value is "own_companions" or
                        "use_spells" or "take_turn" or "player_encounter" or "targeted_spell" or "owner_health_loss"):
                var frozen = status with { Restrictions = Array.AsReadOnly(status.Restrictions.ToArray()) };
                _statuses.TryAdd(status.Marker, frozen);
                return frozen;
            case DropStatEffect drop when _cardIds.Contains(drop.Card):
                _rules.RequireStat(drop.Stat);
                return drop;
            case MoveInventoryEffect { Resource: "companion" or "item" }:
            case SetAlignmentEffect { Alignment: "good" or "neutral" or "evil" }:
            case IgnoreFieldEffect:
            case CancelInventoryLossEffect when inventoryLoss:
            case CancelCombatLossEffect when combatLoss:
                return effect;
            case InventoryLossEffect loss when IsLossResource(loss.Resource) || inventoryTarget && loss.Resource == "selected":
                return loss;
            case ExtraMoveEffect { Count: > 0 }:
                return effect;
            case RelocateEffect { Destination.Length: > 0 } relocation:
                return relocation with { OnArrival = FreezeEffects(relocation.OnArrival, onArrival: true) };
            case InventoryTradeEffect { Resource: "item" or "companion", Amount: > 0 } tradeItem:
                _rules.RequireStat(tradeItem.Stat);
                return effect;
            case ShopEffect shop when shop.Price >= 0 && _rules.TryGetDeck(shop.Deck, out var stock) &&
                stock.ReturnDiscarded && !stock.IsPrivate && stock.Cards.Contains(shop.Card):
                _rules.RequireStat("gold");
                return shop;
            default:
                throw new ArgumentException("The match contains an unsupported effect.");
        }
    }

    private static bool IsCatalogOptionId(string? id) =>
        id is { Length: 32 } && id.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    public CombatConditions? FreezeCombatConditions(CombatConditions? conditions)
    {
        if (conditions is null)
            return null;
        if (conditions.Tests is not { Count: >= 1 and <= 30 })
            throw new ArgumentException("A combat condition needs supported requirements.");
        return conditions with
        {
            Tests = Array.AsReadOnly(conditions.Tests.Select(test => FreezePredicate(test, combatContext: true, onArrival: false)).ToArray())
        };
    }

    private EffectPredicate FreezePredicate(EffectPredicate condition, bool combatContext, bool onArrival)
    {
        if (condition is null || condition.Requirements is null || condition.AreaChanged && !onArrival ||
            condition.MinimumInventory < 0 ||
            condition.CardResource is { } cards && (cards.Minimum < 0 || cards.Resource is not ("item" or "companion" or "spell")) ||
            condition.AtField is { } field && (string.IsNullOrWhiteSpace(field) || field == "unresolved") ||
            (condition.InCombat || condition.CombatStat is not null || condition.Opponent is not null) && !combatContext ||
            condition.AvailableBoard is { } board && (string.IsNullOrWhiteSpace(board) || board == "unresolved") ||
            (condition.Requirements.Count == 0 && condition.Alignments is not { Count: > 0 } &&
                !condition.AreaChanged && !condition.FieldEmpty && condition.AvailableBoard is null && condition.Opponent is null &&
                condition.AtField is null && condition.MinimumInventory == 0 && !condition.InCombat && condition.CombatStat is null &&
                condition.CardResource is null) ||
            condition.Alignments?.Any(alignment => alignment is not ("good" or "neutral" or "evil")) == true)
            throw new ArgumentException("A conditional effect needs supported requirements.");
        opponents.ValidateSelector(condition.Opponent);
        if (condition.CombatStat is { } stat)
            _rules.RequireStat(stat);
        return condition with
        {
            Requirements = FreezeRequirements(condition.Requirements),
            Alignments = Array.AsReadOnly(condition.Alignments?.ToArray() ?? Array.Empty<string>())
        };
    }

    public static bool SupportsPlayerTarget(MatchEffect effect) => effect switch
    {
        ChangeStatEffect { OtherPlayer: false } or HealEffect or OfferSpellEffect or SetAlignmentEffect or CancelCombatLossEffect
            or SkipTurnsEffect or TimedStatusEffect or MoveInventoryEffect or DropStatEffect => true,
        PlayerTargetsEffect targeted => SupportsPlayerTarget(targeted.Effect),
        RollTableEffect table => table.Ranges?.All(row => row?.Effects?.All(SupportsPlayerTarget) == true) == true,
        ChooseEffect choice => choice.Options?.All(row => row?.Effects?.All(SupportsPlayerTarget) == true) == true,
        GroupEffect { Scope: "once" } group => group.Effects?.All(SupportsPlayerTarget) == true,
        ConditionalEffect condition => condition.OnMatch?.All(SupportsPlayerTarget) == true &&
            (condition.Otherwise?.All(SupportsPlayerTarget) ?? true),
        ConditionSetEffect conditions => conditions.Effects?.All(SupportsPlayerTarget) == true,
        _ => false
    };

    public IReadOnlyList<InventoryTradeEffect> FreezeTrades(IReadOnlyList<InventoryTradeEffect>? trades) =>
        Array.AsReadOnly((trades ?? Array.Empty<InventoryTradeEffect>()).Select(trade => (InventoryTradeEffect)FreezeEffect(trade)).ToArray());
}
