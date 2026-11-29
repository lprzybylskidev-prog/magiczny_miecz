#nullable enable

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

public sealed record StatSetup(
    string Id, string Name, int Initial, int Minimum = 0, int Maximum = int.MaxValue, bool UseInitialAsMinimum = false);
public sealed record StatRequirement(string Stat, int Minimum);
public sealed record HandLimitBand(int Minimum, int Capacity);
public sealed record HandLimitSetup(string Stat, IReadOnlyList<HandLimitBand> Bands);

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
    bool OptionalSpellSelection = false,
    IReadOnlyList<string>? OptionalVictories = null,
    bool MayDeclineSpellTarget = true,
    IReadOnlyList<string>? RequiredSpellTargetTriggers = null,
    string? Category = null,
    string? Subtype = null,
    Guid? Uuid = null,
    Guid? BackUuid = null,
    Guid? PawnUuid = null,
    Guid? PawnBackUuid = null
);

public sealed record DeckSetup(string Id, IReadOnlyList<string> Cards, bool IsPrivate = false, bool Shuffle = false,
    bool ReturnDiscarded = false, bool RecycleDiscarded = false, string? Name = null,
    string? Category = null, string? BackImage = null);
public sealed record FieldDraw(string Deck, int Slots);
public sealed record PlayerContestSetup(
    string Stat,
    IReadOnlyList<MatchEffect>? OnSuccess = null,
    IReadOnlyList<MatchEffect>? OnFailure = null,
    IReadOnlyList<MatchEffect>? OnTie = null,
    bool ChooseSpoils = false
);
public sealed record CombatRollRule(string? Stat, int Count, string Choice, bool Optional, string? Opponent = null);
public sealed record CombatOption(string Id, string Stat, IReadOnlyList<WeaponBonus> Bonuses, string? Opponent = null,
    CombatConditions? Conditions = null);
public sealed record CombatConditions(IReadOnlyList<EffectPredicate> Tests, bool Any = false);
public sealed record WeaponBonus(int Amount, string? Opponent, bool Optional = false,
    CombatConditions? Conditions = null);
public sealed record FieldBonus(string Field, int Amount, string? Stat);
public sealed record FieldEntryRule(IReadOnlyList<string> Fields, IReadOnlyList<MatchEffect> Effects, int MinimumInventory = 0,
    string? LossResource = null, string? Alignment = null, bool PreventHealthLoss = false);
public sealed record EncounterAbility(string Subject, bool Optional = false, bool NewlyDrawn = false, DiceTrial? VictoryRoll = null, string? Opponent = null);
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
    IReadOnlyList<EquipmentRecovery>? EquipmentRecovery = null,
    bool OptionalSpellDefense = true
);

public sealed record CombatLossRule(string? Stat, bool Optional, IReadOnlyList<MatchEffect> Effects, string? Opponent = null);
public sealed record DiceRange(int Minimum, int Maximum, string? Opponent = null);
public sealed record DiceTrial(int Count, int Sides, IReadOnlyList<DiceRange>? Success = null);

public sealed record BoardPoint(float X, float Y);
public sealed record BoardSetup(string Id, string Name, string Image, int Width, int Height, IReadOnlyList<string> Rings, Guid? Uuid = null, string? CatalogSet = null);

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
    string? AreaName = null,
    int? StayRoll = null,
    int? ChoiceRoll = null,
    IReadOnlyList<BoardPoint>? Polygon = null,
    float PreviewRotation = 0,
    Guid? Uuid = null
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
    string? SpellDeck = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? OpponentGroups = null,
    IReadOnlyList<BoardSetup>? Boards = null
)
{
    internal const int MinimumPlayers = 2;
    internal const int MaximumPlayers = 6;
}
