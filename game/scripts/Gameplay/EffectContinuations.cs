#nullable enable

using System.Collections.Generic;

namespace MagicznyMiecz.Gameplay;

internal sealed record CombatLossReactionEffect(int Player, IReadOnlyList<CombatLossRule> Rules,
    IReadOnlyList<MatchEffect> Loss) : MatchEffect;
internal sealed record FinishCombatLossEffect(IReadOnlyList<MatchEffect> Loss) : MatchEffect;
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
    int NextRule, CardView? Selected = null) : MatchEffect;
internal sealed record DrawSpellChoiceEffect(MatchDeck Deck, int Count) : MatchEffect;
internal sealed record KeepSpellEffect(DrawnCard Chosen, IReadOnlyList<DrawnCard> Unchosen) : MatchEffect;
internal sealed record PlayerSpoilsEffect(bool WinnerIsActive, bool MayRepeat, string Stat) : MatchEffect;
internal sealed record TakeSpoilsEffect(int Winner, int Loser, string Kind, int Item, bool MayRepeat, string Stat,
    int Amount = 1, bool Transfer = false) : MatchEffect;
internal sealed record TakePlayerHealthEffect(int Winner, int Loser, int Amount, bool Transfer) : MatchEffect;

internal sealed record RetryTableEffect(RollTableEffect Table, int Remaining) : MatchEffect;
internal sealed record ResolveEncounterAbilityEffect(DrawnCard Drawn, EncounterAbility Ability, bool Use, int Next = 0) : MatchEffect;
internal sealed record ResolveFieldVictoryEffect(DrawnCard? Opponent, string? Equipment = null) : MatchEffect;
internal sealed record ResolveCombatVictoryEffect(ChallengeEffect Challenge) : MatchEffect;
internal sealed record TryCombatVictoryEffect(ChallengeEffect Challenge, DiceTrial Trial) : MatchEffect;
internal sealed record SkipPlayerTurnsEffect(int Player, SkipTurnsEffect Skip) : MatchEffect;
internal sealed record ApplyPlayerTargetEffect(int Player, MatchEffect Effect) : MatchEffect;
