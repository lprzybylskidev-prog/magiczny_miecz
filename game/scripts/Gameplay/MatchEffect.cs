#nullable enable

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ChangeStatEffect), "changeStat")]
[JsonDerivedType(typeof(DrawHandEffect), "drawHand")]
[JsonDerivedType(typeof(ChallengeEffect), "challenge")]
[JsonDerivedType(typeof(ChooseEffect), "choose")]
[JsonDerivedType(typeof(TradeEffect), "trade")]
[JsonDerivedType(typeof(RollTableEffect), "rollTable")]
[JsonDerivedType(typeof(ConditionalEffect), "conditional")]
[JsonDerivedType(typeof(ConditionSetEffect), "conditionSet")]
[JsonDerivedType(typeof(WinMatchEffect), "winMatch")]
[JsonDerivedType(typeof(SkipTurnsEffect), "skipTurns")]
[JsonDerivedType(typeof(HealEffect), "heal")]
[JsonDerivedType(typeof(TakeStockEffect), "takeStock")]
[JsonDerivedType(typeof(RecruitSourceEffect), "recruitSource")]
[JsonDerivedType(typeof(OfferSpellEffect), "offerSpell")]
[JsonDerivedType(typeof(SetAlignmentEffect), "setAlignment")]
[JsonDerivedType(typeof(InventoryLossEffect), "inventoryLoss")]
[JsonDerivedType(typeof(CancelCombatLossEffect), "cancelCombatLoss")]
[JsonDerivedType(typeof(CancelInventoryLossEffect), "cancelInventoryLoss")]
[JsonDerivedType(typeof(IgnoreFieldEffect), "ignoreField")]
[JsonDerivedType(typeof(ExtraMoveEffect), "extraMove")]
[JsonDerivedType(typeof(RelocateEffect), "relocate")]
[JsonDerivedType(typeof(ShopEffect), "shop")]
[JsonDerivedType(typeof(InventoryTradeEffect), "inventoryTrade")]
[JsonDerivedType(typeof(GroupEffect), "group")]
[JsonDerivedType(typeof(TimedStatusEffect), "timedStatus")]
[JsonDerivedType(typeof(MoveInventoryEffect), "moveInventory")]
[JsonDerivedType(typeof(DropStatEffect), "dropStat")]
[JsonDerivedType(typeof(PlayerTargetsEffect), "playerTargets")]
public abstract record MatchEffect;

public sealed record GroupEffect(string Scope, IReadOnlyList<MatchEffect> Effects, string? Alignment = null, string? Ring = null) : MatchEffect;
public sealed record PlayerTargetsEffect(string Target, MatchEffect Effect) : MatchEffect;
public sealed record TimedStatusEffect(string Marker, int Turns, IReadOnlyList<string> Restrictions, string? Status = null) : MatchEffect;
public sealed record MoveInventoryEffect(string Resource, bool Drop) : MatchEffect;
public sealed record DropStatEffect(string Stat, string Card) : MatchEffect;

public sealed record ChangeStatEffect(string Stat, [property: JsonRequired] int Amount, bool OtherPlayer = false) : MatchEffect;
public sealed record DrawHandEffect(string Deck, [property: JsonRequired] int Count) : MatchEffect;
public sealed record ChallengeEffect(
    string Stat,
    [property: JsonRequired] int Target,
    IReadOnlyList<MatchEffect>? OnSuccess = null,
    IReadOnlyList<MatchEffect>? OnFailure = null,
    bool RollAgainst = false,
    IReadOnlyList<MatchEffect>? OnTie = null,
    bool IsCombat = false,
    int RollCount = 1,
    string? Opponent = null,
    long WeaponBonus = 0,
    bool CombatChoiceMade = false,
    IReadOnlyList<string>? AdditionalOpponents = null,
    string RollChoice = "highest",
    bool PlayerOpponent = false,
    int OpponentRollCount = 1,
    string OpponentRollChoice = "highest",
    bool OpponentChoiceMade = false,
    long OpponentWeaponBonus = 0,
    IReadOnlyList<string>? OpponentGroups = null
) : MatchEffect
{
    internal long? CombinedTarget { get; init; }
    internal bool VictoryChoiceResolved { get; init; }
    internal bool EquipmentVictoryDeclined { get; init; }
    internal int NextVictoryTrial { get; init; }
}
public sealed record EffectOption(
    IReadOnlyList<MatchEffect> Effects, IReadOnlyList<StatRequirement>? Requirements = null,
    string? Id = null, CombatDecisionMode? CombatMode = null, DecisionTarget? Target = null, int? Value = null);
public sealed record ChooseEffect(IReadOnlyList<EffectOption> Options, bool Optional = false,
    bool Repeat = false, DecisionKind Kind = DecisionKind.Action, string? Source = null, int? Player = null,
    int? Value = null) : MatchEffect;
public sealed record TradeEffect(
    string Give, int GiveAmount, string Receive, int ReceiveAmount, IReadOnlyList<MatchEffect>? OnUnavailable = null,
    bool Repeat = false, bool LimitReceiveToInitial = false, bool RequireFirstExchange = false)
    : MatchEffect;
public sealed record RollRange(int Minimum, int Maximum, IReadOnlyList<MatchEffect> Effects);
public sealed record RollTableEffect(IReadOnlyList<RollRange> Ranges, int Sides = 6, int Count = 1,
    string? Context = null, string? AdjustmentStat = null, bool SubtractStat = false,
    bool ClampToRanges = false, bool AllowUnmatched = false) : MatchEffect;
public sealed record CardResourceRequirement(string Resource, int Minimum);
public sealed record EffectPredicate(
    IReadOnlyList<StatRequirement> Requirements, IReadOnlyList<string>? Alignments = null,
    bool AreaChanged = false, bool FieldEmpty = false, string? AvailableBoard = null, string? Opponent = null,
    string? AtField = null, int MinimumInventory = 0, bool InCombat = false, string? CombatStat = null,
    CardResourceRequirement? CardResource = null, bool Negated = false);
public sealed record ConditionSetEffect(IReadOnlyList<EffectPredicate> Tests, bool Any,
    IReadOnlyList<MatchEffect> Effects) : MatchEffect;
public sealed record ConditionalEffect(
    IReadOnlyList<StatRequirement> Requirements,
    IReadOnlyList<MatchEffect> OnMatch,
    IReadOnlyList<MatchEffect>? Otherwise = null,
    IReadOnlyList<string>? Alignments = null, bool AreaChanged = false,
    bool FieldEmpty = false, string? AvailableBoard = null, string? Opponent = null,
    string? AtField = null, int MinimumInventory = 0, bool InCombat = false, string? CombatStat = null,
    CardResourceRequirement? CardResource = null
) : MatchEffect
{
    internal EffectPredicate Predicate => new(Requirements, Alignments, AreaChanged, FieldEmpty, AvailableBoard,
        Opponent, AtField, MinimumInventory, InCombat, CombatStat, CardResource);
}
public sealed record WinMatchEffect : MatchEffect;
public sealed record SkipTurnsEffect(int Turns, bool IncludesCurrent = false, string Target = "self") : MatchEffect;
public sealed record HealEffect(int Amount) : MatchEffect;
public sealed record TakeStockEffect(int Amount = 1, bool LimitToInitial = true) : MatchEffect;
public sealed record RecruitSourceEffect(int HealthCost) : MatchEffect;
public sealed record OfferSpellEffect(string Deck, string Alignment, int Count = 1) : MatchEffect;
public sealed record SetAlignmentEffect(string Alignment) : MatchEffect;
public sealed record InventoryLossEffect(string Resource = "item_or_companion") : MatchEffect;
public sealed record CancelCombatLossEffect : MatchEffect;
public sealed record CancelInventoryLossEffect : MatchEffect;
public sealed record IgnoreFieldEffect : MatchEffect;
public sealed record ExtraMoveEffect(int Count) : MatchEffect;
public sealed record RelocateEffect(string Destination, bool ExploreOnArrival, bool Optional = false,
    IReadOnlyList<MatchEffect>? OnArrival = null) : MatchEffect;
public sealed record ShopEffect(string Deck, string Card, int Price) : MatchEffect;
public sealed record InventoryTradeEffect(string Resource, string Stat, int Amount, bool Repeat = false, bool Optional = true) : MatchEffect;
