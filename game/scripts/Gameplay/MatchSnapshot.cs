#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace MagicznyMiecz.Gameplay;

internal sealed record SnapshotPlayer(string Character, string Name);

internal sealed class MatchSnapshot
{
    internal const int Format = 1;

    private sealed record Payload(int Version, string Publication, SnapshotPlayer[] Players, int FirstPlayer,
        ulong RandomState, DrawnCardState[] Instances, JsonElement State);

    private readonly Payload _payload;

    private MatchSnapshot(Payload payload)
    {
        if (payload.Version != Format)
            throw new JsonException("Nieobsługiwana wersja migawki rozgrywki.");
        if (payload.Publication is not { Length: 64 } || payload.Players is not { Length: >= 2 and <= 6 } ||
            payload.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.Character) ||
                string.IsNullOrWhiteSpace(player.Name)) ||
            payload.FirstPlayer < 0 || payload.FirstPlayer >= payload.Players.Length ||
            payload.Instances is null || payload.State.ValueKind != JsonValueKind.Object)
            throw new JsonException("Niekompletna migawka rozgrywki.");
        _payload = payload;
        Players = Array.AsReadOnly(payload.Players);
    }

    public string Publication => _payload.Publication;
    public IReadOnlyList<SnapshotPlayer> Players { get; }
    public int FirstPlayer => _payload.FirstPlayer;
    public ulong RandomState => _payload.RandomState;

    public static MatchSnapshot Read(ReadOnlySpan<byte> data) =>
        new(JsonSerializer.Deserialize<Payload>(data, EnvelopeOptions)
            ?? throw new JsonException("Pusta migawka rozgrywki."));

    public byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(_payload, EnvelopeOptions);

    internal sealed class Codec
    {
        private readonly MatchSnapshotReferences _references;
        private readonly JsonSerializerOptions _options;

        public Codec(IReadOnlyDictionary<string, CardSetup> cards, IReadOnlyDictionary<string, MatchDeck> decks)
        {
            _references = new(cards, decks);
            _options = StateOptions(_references);
        }

        public MatchSnapshot Encode(string publication, SnapshotPlayer[] players, int firstPlayer, ulong random, MatchState state)
        {
            try
            {
                var contents = JsonSerializer.SerializeToElement(state, _options);
                return new(new(Format, publication, players, firstPlayer, random, _references.Capture(), contents));
            }
            finally
            {
                _references.Clear();
            }
        }

        public MatchState Decode(MatchSnapshot snapshot)
        {
            try
            {
                _references.Restore(snapshot._payload.Instances);
                var state = snapshot._payload.State.Deserialize<MatchState>(_options)
                    ?? throw new JsonException("Brak stanu rozgrywki w migawce.");
                var owned = state.Participants.Players.SelectMany(player => player.Inventory.Select(card => card.Instance ?? 0))
                    .Concat(state.Encounters.Fields.Values.SelectMany(stack => stack.Select(card => card.Instance)))
                    .Concat(state.Spells.Hands.SelectMany(hand => hand.Select(card => card.Instance)))
                    .Concat(state.Spells.Pending is { } cast ? [cast.Spell.Instance] : Array.Empty<long>())
                    .ToArray();
                if (owned.Any(id => id <= 0) || owned.Distinct().Count() != owned.Length ||
                    _references.LastInstance > state.LastInstance)
                    throw new JsonException("Nieprawidłowe instancje kart w migawce.");
                return state;
            }
            finally
            {
                _references.Clear();
            }
        }
    }

    private static readonly JsonSerializerOptions EnvelopeOptions = CreateOptions();

    private static JsonSerializerOptions CreateOptions() => new(MatchSetupJson.Options)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                type =>
                {
                    if (type.Type == typeof(Payload) || type.Type == typeof(SnapshotPlayer) ||
                        type.Type == typeof(DrawnCardState) || type.Type == typeof(MatchState) ||
                        type.Type == typeof(CoordinatorState) || type.Type == typeof(ParticipantState) ||
                        type.Type == typeof(FieldEncounterState) || type.Type == typeof(SpellState) ||
                        type.Type == typeof(InventoryState) || type.Type == typeof(DeckState) ||
                        type.Type == typeof(CombatState) || type.Type == typeof(EffectSequenceState) ||
                        type.Type == typeof(PlansState) || type.Type == typeof(DiceState) ||
                        type.Type == typeof(SuspendedDevelopmentTurn) || type.Type == typeof(CardDrawRequest) ||
                        type.Type == typeof(DiceRequest) || type.Type == typeof(PendingEffectDecision) ||
                        type.Type == typeof(EffectFrame) || type.Type == typeof(EffectTarget) ||
                        type.Type == typeof(SavedPlan) || type.Type == typeof(StatusActivation))
                        foreach (var property in type.Properties)
                            property.IsRequired = type.Type != typeof(CoordinatorState) ||
                                property.AttributeProvider is not PropertyInfo { Name: nameof(CoordinatorState.RunningOpeningPlans) };
                }
            }
        }
    };

    private static JsonSerializerOptions StateOptions(MatchSnapshotReferences references)
    {
        var options = CreateOptions();
        var resolver = (DefaultJsonTypeInfoResolver)options.TypeInfoResolver!;
        resolver.Modifiers.Add(ConfigureContinuations);
        options.Converters.Add(new MatchSnapshotReferences.DrawnCardConverter(references));
        options.Converters.Add(new MatchSnapshotReferences.CardViewConverter(references));
        options.Converters.Add(new MatchSnapshotReferences.DeckConverter(references));
        options.Converters.Add(new MatchSnapshotReferences.CardFaceConverter(references));
        return options;
    }

    private static void ConfigureContinuations(JsonTypeInfo type)
    {
        if (type.Type == typeof(MatchEffect))
        {
            foreach (var (derived, name) in RuntimeEffects)
                type.PolymorphismOptions!.DerivedTypes.Add(new(derived, name));
        }
        else if (type.Type == typeof(EffectCompletion))
        {
            type.PolymorphismOptions = new() { TypeDiscriminatorPropertyName = "type" };
            type.PolymorphismOptions.DerivedTypes.Add(new(typeof(FinishFieldEntry), "fieldEntry"));
            type.PolymorphismOptions.DerivedTypes.Add(new(typeof(FinishFieldInstructions), "fieldInstructions"));
            type.PolymorphismOptions.DerivedTypes.Add(new(typeof(FinishCardEncounter), "cardEncounter"));
            type.PolymorphismOptions.DerivedTypes.Add(new(typeof(FinishPlayerEncounter), "playerEncounter"));
            type.PolymorphismOptions.DerivedTypes.Add(new(typeof(ClearArrivalOrigin), "arrival"));
        }
        else if (type.Type == typeof(ChallengeEffect))
        {
            foreach (var name in new[] { nameof(ChallengeEffect.CombinedTarget), nameof(ChallengeEffect.VictoryChoiceResolved),
                nameof(ChallengeEffect.EquipmentVictoryDeclined), nameof(ChallengeEffect.NextVictoryTrial) })
            {
                var member = type.Type.GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
                var property = type.CreateJsonPropertyInfo(member.PropertyType, JsonNamingPolicy.CamelCase.ConvertName(name));
                property.Get = member.GetValue;
                property.Set = member.SetValue;
                type.Properties.Add(property);
            }
        }
    }

    private static readonly (Type Type, string Id)[] RuntimeEffects =
    [
        (typeof(CombatLossReactionEffect), "combatLossReaction"),
        (typeof(FinishCombatLossEffect), "finishCombatLoss"),
        (typeof(RelocateToEffect), "relocateTo"),
        (typeof(ExecuteTradeEffect), "executeTrade"),
        (typeof(ExchangeInventoryEffect), "exchangeInventory"),
        (typeof(RollWithStatBonusEffect), "rollWithStatBonus"),
        (typeof(ApplyRollResultEffect), "applyRollResult"),
        (typeof(ResolveCombatRollEffect), "resolveCombatRoll"),
        (typeof(ResolveOpposedRollEffect), "resolveOpposedRoll"),
        (typeof(CastSpellEffect), "castSpell"),
        (typeof(FieldCardSpellEffect), "fieldCardSpell"),
        (typeof(HealPlayerEffect), "healPlayer"),
        (typeof(SpellEffects), "spellEffects"),
        (typeof(RelocatePlayerEffect), "relocatePlayer"),
        (typeof(DisplacePlayerEffect), "displacePlayer"),
        (typeof(LeaveInventoryEffect), "leaveInventory"),
        (typeof(ContinueInventoryLossEffect), "continueInventoryLoss"),
        (typeof(DrawSpellChoiceEffect), "drawSpellChoice"),
        (typeof(KeepSpellEffect), "keepSpell"),
        (typeof(PlayerSpoilsEffect), "playerSpoils"),
        (typeof(TakeSpoilsEffect), "takeSpoils"),
        (typeof(TakePlayerHealthEffect), "takePlayerHealth"),
        (typeof(RetryTableEffect), "retryTable"),
        (typeof(ResolveEncounterAbilityEffect), "resolveEncounterAbility"),
        (typeof(ResolveFieldVictoryEffect), "resolveFieldVictory"),
        (typeof(ResolveCombatVictoryEffect), "resolveCombatVictory"),
        (typeof(TryCombatVictoryEffect), "tryCombatVictory"),
        (typeof(SkipPlayerTurnsEffect), "skipPlayerTurns"),
        (typeof(ApplyPlayerTargetEffect), "applyPlayerTarget"),
        (typeof(ApplyCombatBonusesEffect), "applyCombatBonuses"),
        (typeof(RollMovementEffect), "rollMovement"),
        (typeof(RollCombatDiceEffect), "rollCombatDice"),
        (typeof(RollOpposingDiceEffect), "rollOpposingDice"),
        (typeof(TryEncounterVictoryEffect), "tryEncounterVictory"),
        (typeof(DrawFieldCardsEffect), "drawFieldCards"),
        (typeof(DrawToHandEffect), "drawToHand"),
        (typeof(StealSpellEffect), "stealSpell"),
        (typeof(RefillSpellReserveEffect), "refillSpellReserve"),
        (typeof(AdvanceTurnEffect), "advanceTurn"),
        (typeof(ExpireSkippedTurnEffect), "expireSkippedTurn"),
        (typeof(ExploreDevelopmentFieldEffect), "exploreDevelopmentField"),
        (typeof(ApplyEncounterVictoryEffect), "applyEncounterVictory"),
        (typeof(CompleteFieldEncounterEffect), "completeFieldEncounter"),
        (typeof(ApplyCombatVictoryTrialEffect), "applyCombatVictoryTrial"),
        (typeof(SelectStartingPlayerEffect), "selectStartingPlayer"),
        (typeof(DealStartingSpellsEffect), "dealStartingSpells"),
        (typeof(FinishStartupEffect), "finishStartup")
    ];
}
