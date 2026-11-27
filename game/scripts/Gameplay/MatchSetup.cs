#nullable enable

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

public sealed record StatSetup(
    string Id, string Name, int Initial, int Minimum = 0, int Maximum = int.MaxValue, bool UseInitialAsMinimum = false);
public sealed record StatRequirement(string Stat, int Minimum);
public sealed record HandLimitBand(int Minimum, int Capacity);
public sealed record HandLimitSetup(string Stat, IReadOnlyList<HandLimitBand> Bands);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ChangeStatEffect), "changeStat")]
[JsonDerivedType(typeof(DrawHandEffect), "drawHand")]
[JsonDerivedType(typeof(ChallengeEffect), "challenge")]
[JsonDerivedType(typeof(ChooseEffect), "choose")]
[JsonDerivedType(typeof(TradeEffect), "trade")]
[JsonDerivedType(typeof(RollTableEffect), "rollTable")]
[JsonDerivedType(typeof(ConditionalEffect), "conditional")]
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
public abstract record MatchEffect;

public sealed record GroupEffect(string Scope, IReadOnlyList<MatchEffect> Effects, string? Alignment = null, string? Ring = null) : MatchEffect;
public sealed record TimedStatusEffect(string Marker, int Turns, IReadOnlyList<string> Restrictions) : MatchEffect;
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
    int WeaponBonus = 0,
    bool CombatChoiceMade = false,
    IReadOnlyList<string>? AdditionalOpponents = null,
    string RollChoice = "highest",
    bool PlayerOpponent = false,
    int OpponentRollCount = 1,
    string OpponentRollChoice = "highest",
    bool OpponentChoiceMade = false,
    int OpponentWeaponBonus = 0
) : MatchEffect;
public sealed record EffectOption(
    string Label, IReadOnlyList<MatchEffect> Effects, IReadOnlyList<StatRequirement>? Requirements = null);
public sealed record ChooseEffect(string Prompt, IReadOnlyList<EffectOption> Options, bool Optional = false,
    bool Repeat = false) : MatchEffect;
public sealed record TradeEffect(
    string Give, int GiveAmount, string Receive, int ReceiveAmount, IReadOnlyList<MatchEffect>? OnUnavailable = null,
    bool Repeat = false, bool LimitReceiveToInitial = false)
    : MatchEffect;
public sealed record RollRange(int Minimum, int Maximum, IReadOnlyList<MatchEffect> Effects);
public sealed record RollTableEffect(IReadOnlyList<RollRange> Ranges, int Sides = 6, int Count = 1,
    string? Context = null, string? AdjustmentStat = null, bool SubtractStat = false, bool ClampToRanges = false) : MatchEffect;
public sealed record ConditionalEffect(
    IReadOnlyList<StatRequirement> Requirements,
    IReadOnlyList<MatchEffect> OnMatch,
    IReadOnlyList<MatchEffect>? Otherwise = null,
    IReadOnlyList<string>? Alignments = null, bool AreaChanged = false
) : MatchEffect;
public sealed record WinMatchEffect : MatchEffect;
public sealed record SkipTurnsEffect(int Turns, bool IncludesCurrent = false, string Target = "self") : MatchEffect;
public sealed record HealEffect(int Amount) : MatchEffect;
public sealed record TakeStockEffect(int Amount = 1, bool LimitToInitial = true) : MatchEffect;
public sealed record RecruitSourceEffect(int HealthCost) : MatchEffect;
public sealed record OfferSpellEffect(string Deck, string Alignment, int Count = 1) : MatchEffect;
public sealed record SetAlignmentEffect(string Alignment) : MatchEffect;
public sealed record InventoryLossEffect(string Resource = "item_or_companion") : MatchEffect;
public sealed record CancelCombatLossEffect : MatchEffect;
public sealed record CombatLossRule(string? Stat, bool Optional, IReadOnlyList<MatchEffect> Effects);
internal sealed record CombatLossReactionEffect(int Player, IReadOnlyList<CombatLossRule> Rules,
    IReadOnlyList<MatchEffect> Loss) : MatchEffect;
internal sealed record FinishCombatLossEffect(IReadOnlyList<MatchEffect> Loss) : MatchEffect;
public sealed record CancelInventoryLossEffect : MatchEffect;
public sealed record IgnoreFieldEffect : MatchEffect;
public sealed record ExtraMoveEffect(int Count) : MatchEffect;
public sealed record RelocateEffect(string Destination, bool ExploreOnArrival, bool Optional = false,
    IReadOnlyList<MatchEffect>? OnArrival = null) : MatchEffect;
public sealed record ShopEffect(string Deck, string Card, int Price) : MatchEffect;
public sealed record InventoryTradeEffect(string Resource, string Stat, int Amount, bool Repeat = false) : MatchEffect;
internal sealed record RelocateToEffect(string Destination, bool ExploreOnArrival, IReadOnlyList<MatchEffect>? OnArrival = null) : MatchEffect;
internal sealed record ExecuteTradeEffect(TradeEffect Trade) : MatchEffect;
internal sealed record ExchangeInventoryEffect(int Index, InventoryTradeEffect Sale) : MatchEffect;
internal sealed record RollWithStatBonusEffect(RollTableEffect Table, int Bonus) : MatchEffect;
internal sealed record ApplyRollResultEffect(RollTableEffect Table, int Result) : MatchEffect;
internal sealed record ResolveCombatRollEffect(ChallengeEffect Challenge, int Roll) : MatchEffect;
internal sealed record ResolveOpposedRollEffect(ChallengeEffect Challenge, int Roll, int OpposingRoll) : MatchEffect;
internal sealed record CastSpellEffect(DrawnCard Spell, MatchEffect Outcome, int? Target = null) : MatchEffect;
internal sealed record FieldCardSpellEffect(DrawnCard Event, string Source, string? Destination = null) : MatchEffect;
internal sealed record HealPlayerEffect(int Player) : MatchEffect;
internal sealed record SpellEffects(IReadOnlyList<MatchEffect> Effects) : MatchEffect;
internal sealed record RelocatePlayerEffect(int Player, string Destination) : MatchEffect;
internal sealed record DisplacePlayerEffect(int Player, DiceTrial Trial) : MatchEffect;
internal sealed record LeaveInventoryEffect(int Player, int Index) : MatchEffect;
internal sealed record ContinueInventoryLossEffect(InventoryLossEffect Loss, IReadOnlyList<FieldEntryRule> Rules,
    int NextRule, int? Selected = null) : MatchEffect;
internal sealed record DrawSpellChoiceEffect(MatchDeck Deck, int Count) : MatchEffect;
internal sealed record KeepSpellEffect(DrawnCard Chosen, IReadOnlyList<DrawnCard> Unchosen) : MatchEffect;
internal sealed record PlayerSpoilsEffect(bool WinnerIsActive, bool MayRepeat, string Stat) : MatchEffect;
internal sealed record TakeSpoilsEffect(int Winner, int Loser, string Kind, int Item, bool MayRepeat, string Stat,
    int Amount = 1, bool Transfer = false) : MatchEffect;
internal sealed record TakePlayerHealthEffect(int Winner, int Loser, int Amount, bool Transfer) : MatchEffect;

[JsonConverter(typeof(JsonStringEnumConverter<HandTiming>))]
public enum HandTiming { BeforeRoll, AfterEncounter, MoveEvent, CounterSpell, RemoveEvent, RestorePlayer, ReplaceMovement, OpeningSpell }

public sealed record CardSetup(
    string Id,
    string Name,
    string Description = "",
    IReadOnlyList<MatchEffect>? Effects = null,
    HandTiming HandTiming = HandTiming.BeforeRoll,
    IReadOnlyList<StatRequirement>? Requirements = null,
    bool EndsEncounter = false,
    bool Collect = false,
    int ResolutionOrder = 0,
    bool RemainOnField = false,
    bool RemainUnlessWon = false,
    int Stock = 0,
    string StockStat = "health",
    IReadOnlyDictionary<string, int>? OwnedBonuses = null,
    IReadOnlyList<CombatLossRule>? CombatLossRules = null,
    IReadOnlyList<CombatOption>? CombatOptions = null,
    IReadOnlyList<FieldBonus>? FieldBonuses = null,
    IReadOnlyList<string>? SpellTriggers = null,
    string? GoodAlignmentSide = null,
    bool CanSell = false,
    IReadOnlyList<InventoryTradeEffect>? InventoryTrades = null,
    bool IsCompanion = false,
    IReadOnlyList<FieldEntryRule>? FieldEntryRules = null,
    int SpellChoiceCount = 0,
    IReadOnlyList<FieldEntryRule>? CardLossRules = null,
    string? Image = null,
    string? EncounterKind = null,
    IReadOnlyList<string>? AutomaticVictories = null,
    string? BackImage = null,
    string? PawnImage = null,
    string? PawnBackImage = null,
    bool OptionalSpellSelection = false
);

public sealed record DeckSetup(string Id, IReadOnlyList<string> Cards, bool IsPrivate = false, bool Shuffle = false,
    bool ReturnDiscarded = false, bool RecycleDiscarded = false);
public sealed record FieldDraw(string Deck, int Slots);
public sealed record PlayerContestSetup(
    string Stat,
    IReadOnlyList<MatchEffect>? OnSuccess = null,
    IReadOnlyList<MatchEffect>? OnFailure = null,
    IReadOnlyList<MatchEffect>? OnTie = null,
    bool ChooseSpoils = false
);
public sealed record CombatRollRule(string? Stat, int Count, string Choice, bool Optional);
public sealed record CombatOption(string Label, string Stat, IReadOnlyList<WeaponBonus> Bonuses);
public sealed record WeaponBonus(int Amount, string? Opponent);
public sealed record FieldBonus(string Field, int Amount, string? Stat);
public sealed record FieldEntryRule(IReadOnlyList<string> Fields, IReadOnlyList<MatchEffect> Effects, int MinimumInventory = 0,
    string? LossResource = null, string? Alignment = null, bool PreventHealthLoss = false);
public sealed record DiceRange(int Minimum, int Maximum);
public sealed record DiceTrial(int Count, int Sides, IReadOnlyList<DiceRange>? Success = null);
public sealed record EncounterAbility(string Subject, bool Optional = false, bool NewlyDrawn = false, DiceTrial? VictoryRoll = null);
public sealed record RollRetry(string Context, int Attempts);
public sealed record LifeReward(string Stat, int Amount, bool Transfer = false);
public sealed record EquipmentRecovery(string Field, string Card);

public sealed record LocalPlayer(
    string Name,
    string StartSpace,
    IReadOnlyDictionary<string, int>? InitialStats = null,
    IReadOnlyList<MatchEffect>? SetupEffects = null,
    IReadOnlyList<MatchEffect>? TurnStartEffects = null,
    IReadOnlyList<string>? InitialCards = null,
    CombatRollRule? CombatRollRule = null,
    string? Alignment = null,
    int SpellTheftCount = 0,
    string? RepeatAttackExceptSpoils = null,
    IReadOnlyList<FieldEntryRule>? FieldEntryRules = null,
    IReadOnlyList<FieldEntryRule>? CardLossRules = null,
    string? CharacterCard = null,
    int StartingSpells = 0,
    int SpellReserve = 0,
    bool SkipFieldFaceDown = false,
    IReadOnlyList<EncounterAbility>? EncounterAbilities = null,
    DiceTrial? SpellDefense = null,
    RollRetry? FieldRollRetry = null,
    DiceTrial? DisplaceDefeated = null,
    LifeReward? CombatLifeReward = null,
    IReadOnlyList<InventoryTradeEffect>? InventoryTrades = null,
    IReadOnlyList<EquipmentRecovery>? EquipmentRecovery = null
);

public sealed record BoardPoint(float X, float Y);

public sealed record BoardLink(
    string Destination,
    string Direction,
    string? ContinueAs = null,
    IReadOnlyList<StatRequirement>? Requirements = null,
    IReadOnlyList<string>? RequiredCards = null,
    int? Roll = null,
    string Kind = "path"
);
public sealed record BoardSpace(
    string Id,
    string Name,
    IReadOnlyList<BoardLink> Links,
    string Description = "",
    int ProgressReward = 0,
    bool IsFinish = false,
    IReadOnlyList<MatchEffect>? Effects = null,
    FieldDraw? Draw = null,
    IReadOnlyList<StatRequirement>? FinishRequirements = null,
    IReadOnlyList<string>? FinishCards = null,
    string? Area = null,
    int? FixedMovement = null,
    BoardPoint? Pawn = null,
    string? Board = null,
    string? Image = null,
    string? AreaName = null
);

public sealed record MatchSetup(
    IReadOnlyList<LocalPlayer> Players,
    IReadOnlyList<BoardSpace> Spaces,
    int FirstPlayer,
    int ProgressGoal,
    IReadOnlyList<StatSetup>? Stats = null,
    IReadOnlyList<CardSetup>? Cards = null,
    IReadOnlyList<DeckSetup>? Decks = null,
    HandLimitSetup? HandLimit = null,
    PlayerContestSetup? PlayerContest = null,
    string Description = "",
    string? AlignmentMarker = null,
    string? BoardImage = null,
    bool CardsBeforeFieldEffects = false,
    IReadOnlyList<LocalPlayer>? CharacterPool = null,
    string? SpellDeck = null
);
