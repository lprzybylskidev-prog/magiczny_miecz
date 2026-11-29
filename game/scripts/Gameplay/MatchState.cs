#nullable enable

using System.Collections.Generic;

namespace MagicznyMiecz.Gameplay;

internal sealed record DevelopmentCardTarget(int? Player = null, string? Field = null);

internal sealed record DeckState(string Id, string[] Available, string[] Discarded);
internal sealed record StatusActivation(int Player, string Marker);
internal sealed record ParticipantState(PlayerState[] Players, TimedStatusEffect[][] Statuses, StatusActivation[] Activated);
internal sealed record InventoryState(bool LossPending, bool LossCancelled);
internal enum DiceOperation { Movement, Table, Combat, Opponent, Victory, Displacement, SpellDefense }
internal sealed record DiceRequest(DiceOperation Operation, int Player, string? Source, int Count, int Sides);
internal sealed record DiceState(int? LastRoll, DiceRequest? Pending);
internal sealed record CombatState(ChallengeResult? LastResult, bool? LossCancelled);
internal sealed record PendingEffectDecision(ChooseEffect Choice, EffectTarget Target, MatchEffect? OnDecline);
internal sealed record EffectSequenceState(EffectFrame[] Pending, EffectCompletion? Completion, PendingEffectDecision? Decision);
internal sealed record FieldEncounterState(Dictionary<string, DrawnCard[]> Fields, DrawnCard[] Encounter, DrawnCard[] NewlyDrawn);
internal sealed record SpellState(DrawnCard[][] Hands, CastSpellEffect? Pending,
    int ReactionPlayer, bool AcceptedReaction, bool TriedDefense, string? Deck);

internal sealed record SavedPlan(long Id, int Owner, PlanOffer Offer, long EarliestTurn,
    DrawnCard? Spell, CardView? Item, InventoryTradeEffect? Trade);
internal sealed record PlansState(long LastId, SavedPlan[] Queue, long? Announced);

internal sealed record SuspendedDevelopmentTurn(int Player, TurnPhase Phase, int? LastRoll, bool HasMoved,
    int? EncounteredPlayer, bool IgnoreField, TurnPhase SpellReturnPhase,
    Dictionary<string, IReadOnlyList<string>> Destinations, string[] RelocationTrail, long ExtraMoves,
    bool OpeningPlans, CombatState Combat, int? LastTableRoll);

internal sealed record CoordinatorState(TurnPhase Phase, int ActivePlayer, int Round, int? LastRoll, bool HasMoved,
    bool[] Started, long[] SkippedTurns, int? EncounteredPlayer, bool EndCurrentTurn, bool IgnoreField,
    bool PreventFieldHealthLoss, TurnPhase SpellReturnPhase, Dictionary<string, IReadOnlyList<string>> Destinations,
    string[] RelocationTrail, RelocateToEffect? Arrival, string? ArrivalOrigin, string? FieldInstructionsAfterCards,
    long ExtraMoves, long TurnNumber, bool OpeningPlans, bool ResumeEffects, SuspendedDevelopmentTurn? SuspendedDevelopmentTurn,
    bool Starting, bool RunningOpeningPlans = false);

internal sealed record MatchState(CoordinatorState Turn, long LastInstance, ParticipantState Participants,
    FieldEncounterState Encounters, DeckState[] Decks, InventoryState Inventory, SpellState Spells, CombatState Combat,
    DiceState Dice, EffectSequenceState Effects, PlansState Plans, MatchEvent[] Journal, bool UsedDevelopment, CardDrawRequest? PendingDraw);
