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
[JsonDerivedType(typeof(TaxEffect), "tax")]
[JsonDerivedType(typeof(HealEffect), "heal")]
[JsonDerivedType(typeof(TakeSourceHealthEffect), "takeSourceHealth")]
[JsonDerivedType(typeof(RecruitSourceEffect), "recruitSource")]
[JsonDerivedType(typeof(OfferSpellEffect), "offerSpell")]
[JsonDerivedType(typeof(PetrifyEffect), "petrify")]
[JsonDerivedType(typeof(FortuneNatureEffect), "fortuneNature")]
[JsonDerivedType(typeof(SwampEffect), "swamp")]
[JsonDerivedType(typeof(InventoryLossEffect), "inventoryLoss")]
[JsonDerivedType(typeof(CancelInventoryLossEffect), "cancelInventoryLoss")]
[JsonDerivedType(typeof(CliffEffect), "cliff")]
[JsonDerivedType(typeof(RavineEffect), "ravine")]
[JsonDerivedType(typeof(BridgeTrapEffect), "bridgeTrap")]
[JsonDerivedType(typeof(IgnoreFieldEffect), "ignoreField")]
public abstract record MatchEffect;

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
public sealed record ChooseEffect(string Prompt, IReadOnlyList<EffectOption> Options, bool Optional = false) : MatchEffect;
public sealed record TradeEffect(
    string Give, int GiveAmount, string Receive, int ReceiveAmount, IReadOnlyList<MatchEffect>? OnUnavailable = null)
    : MatchEffect;
public sealed record RollRange(int Minimum, int Maximum, IReadOnlyList<MatchEffect> Effects);
public sealed record RollTableEffect(IReadOnlyList<RollRange> Ranges, int Sides = 6, int Count = 1) : MatchEffect;
public sealed record ConditionalEffect(
    IReadOnlyList<StatRequirement> Requirements,
    IReadOnlyList<MatchEffect> OnMatch,
    IReadOnlyList<MatchEffect>? Otherwise = null
) : MatchEffect;
public sealed record WinMatchEffect : MatchEffect;
public sealed record SkipTurnsEffect(int Turns, bool IncludesCurrent = false, string Target = "self") : MatchEffect;
public sealed record TaxEffect(int Gold, int Health, string? Alignment = null, string? Area = null) : MatchEffect;
public sealed record HealEffect(int Amount) : MatchEffect;
public sealed record TakeSourceHealthEffect(int Amount = 1) : MatchEffect;
public sealed record RecruitSourceEffect(int HealthCost) : MatchEffect;
public sealed record OfferSpellEffect(string Deck, string Alignment, int Count = 1) : MatchEffect;
public sealed record PetrifyEffect(int Turns, string Marker, string? OneGold, string Deck,
    bool DropItems, bool DropGold, bool DiscardCompanions, bool BlockSpells, bool PreventHealthLoss) : MatchEffect;
public sealed record FortuneNatureEffect(string Source, string Destination) : MatchEffect;
public sealed record SwampEffect : MatchEffect;
public sealed record InventoryLossEffect(string Resource = "item_or_companion") : MatchEffect;
public sealed record CancelInventoryLossEffect : MatchEffect;
public sealed record CliffEffect(int Maximum = 2) : MatchEffect;
public sealed record RavineEffect(string Opponent, int Minimum = 4) : MatchEffect;
public sealed record BridgeTrapEffect(string Stat, IReadOnlyList<string> Destinations) : MatchEffect;
public sealed record IgnoreFieldEffect : MatchEffect;
internal sealed record ResolveBridgeTrapEffect(BridgeTrapEffect Trap, int Bonus) : MatchEffect;
internal sealed record ApplyRollResultEffect(RollTableEffect Table, int Result) : MatchEffect;
internal sealed record ResolveCombatRollEffect(ChallengeEffect Challenge, int Roll) : MatchEffect;
internal sealed record ResolveOpposedRollEffect(ChallengeEffect Challenge, int Roll, int OpposingRoll) : MatchEffect;
internal sealed record MoveEventSpellEffect(DrawnCard Spell, DrawnCard Event, string Source, string Destination) : MatchEffect;
internal sealed record LeaveInventoryEffect(int Player, int Index) : MatchEffect;
internal sealed record SelectedInventoryLossEffect(int Index, string? Field = null) : MatchEffect;
internal sealed record ContinueInventoryLossEffect(InventoryLossEffect Loss, IReadOnlyList<FieldEntryRule> Rules,
    int NextRule, int? Selected = null) : MatchEffect;
internal sealed record KeepSpellEffect(DrawnCard Chosen, IReadOnlyList<DrawnCard> Unchosen) : MatchEffect;
internal sealed record PlayerSpoilsEffect(bool WinnerIsActive, bool MayRepeat) : MatchEffect;
internal sealed record TakeSpoilsEffect(int Winner, int Loser, string Kind, int Item, bool MayRepeat) : MatchEffect;

[JsonConverter(typeof(JsonStringEnumConverter<HandTiming>))]
public enum HandTiming { BeforeRoll, AfterEncounter, MoveEvent, CounterSpell }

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
    int HealthStock = 0,
    int OwnedMagic = 0,
    IReadOnlyList<int>? CombatProtectionRolls = null,
    IReadOnlyList<WeaponBonus>? WeaponBonuses = null,
    IReadOnlyList<FieldBonus>? FieldBonuses = null,
    IReadOnlyList<string>? SpellTriggers = null,
    string? GoodAlignmentSide = null,
    bool CanSell = false,
    int GoldPerItem = 0,
    bool IsCompanion = false,
    IReadOnlyList<FieldEntryRule>? FieldEntryRules = null,
    int SpellChoiceCount = 0,
    IReadOnlyList<FieldEntryRule>? CardLossRules = null,
    string? Image = null
);

public sealed record DeckSetup(string Id, IReadOnlyList<string> Cards, bool IsPrivate = false, bool Shuffle = false);
public sealed record FieldDraw(string Deck, int Slots);
public sealed record PlayerContestSetup(
    string Stat,
    IReadOnlyList<MatchEffect>? OnSuccess = null,
    IReadOnlyList<MatchEffect>? OnFailure = null,
    IReadOnlyList<MatchEffect>? OnTie = null,
    bool ChooseSpoils = false
);
public sealed record CombatRollRule(string? Stat, int Count, string Choice, bool Optional);
public sealed record WeaponBonus(int Amount, string? Opponent);
public sealed record FieldBonus(string Field, int Amount, string? Stat);
public sealed record FieldEntryRule(IReadOnlyList<string> Fields, IReadOnlyList<MatchEffect> Effects, int MinimumInventory = 0,
    string? LossResource = null);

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
    bool CanRepeatAttack = false,
    IReadOnlyList<FieldEntryRule>? FieldEntryRules = null,
    IReadOnlyList<FieldEntryRule>? CardLossRules = null
);

public sealed record BoardPoint(float X, float Y);

public sealed record BoardLink(
    string Destination,
    string Direction,
    string? ContinueAs = null,
    IReadOnlyList<StatRequirement>? Requirements = null,
    IReadOnlyList<string>? RequiredCards = null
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
    BoardPoint? Pawn = null
);

public sealed record MatchTestPreset(string Name, IReadOnlyList<string> Starts, string Finish,
    string? ExtraItem = null, bool SwapEquipment = false);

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
    IReadOnlyList<MatchTestPreset>? TestPresets = null,
    string? AlignmentMarker = null,
    string? BoardImage = null
);
