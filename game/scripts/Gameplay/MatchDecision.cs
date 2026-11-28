#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace MagicznyMiecz.Gameplay;

[JsonConverter(typeof(JsonStringEnumConverter<DecisionKind>))]
public enum DecisionKind
{
    Legacy, Action, OptionalAction, CombatMode, CombatReaction, CombatSpoils, CombatDisplace, CombatRepeat,
    CombatRoll, StatBonus, RollBonus, RollRetry, StatExchange, InventoryExchange, InventoryLoss,
    SpellPlayer, SpellRelocation, SpellDraw, SpellKeep, SpellEvent, SpellEventDestination,
    EncounterAbility, Displacement, Relocation
}

public sealed record CombatDecisionMode(string? Card, string? Mode, int Rolls, string Keep, bool UseRollAbility);
public sealed record DecisionTarget(string? Card = null, string? Field = null, int? Player = null, int? Slot = null);
public sealed record CombatSpoils(string Kind, int Amount, bool Transfer);
public enum EncounterResponse { Continue, Ignore, RollForVictory }

public sealed record MatchDecisionOption(string Id, int Index, IReadOnlyList<MatchEffect> Effects,
    IReadOnlyList<StatRequirement> Requirements, CombatDecisionMode? CombatMode, DecisionTarget? Target, int? Value,
    CombatSpoils? Spoils = null, EncounterResponse? Encounter = null)
{
    internal static MatchDecisionOption From(int index, EffectOption option) =>
        new(EffectSequence.OptionId(option, index), index,
            Array.AsReadOnly(option.Effects.Select(PublicEffect).OfType<MatchEffect>().ToArray()),
            option.Requirements ?? Array.Empty<StatRequirement>(), option.CombatMode, option.Target, option.Value,
            option.Effects is [TakeSpoilsEffect spoils] ? new(spoils.Kind, spoils.Amount, spoils.Transfer) : null,
            option.Effects switch
            {
                [ResolveEncounterAbilityEffect { Use: false }] => EncounterResponse.Continue,
                [ResolveEncounterAbilityEffect { Ability.VictoryRoll: null }] => EncounterResponse.Ignore,
                [ResolveEncounterAbilityEffect] => EncounterResponse.RollForVictory,
                _ => null
            });

    private static MatchEffect? PublicEffect(MatchEffect effect) => effect switch
    {
        ExecuteTradeEffect exchange => exchange.Trade,
        ExchangeInventoryEffect exchange => exchange.Sale,
        ChooseEffect { Kind: DecisionKind.Legacy or DecisionKind.Action or DecisionKind.OptionalAction } => effect,
        ChooseEffect => null,
        _ when effect.GetType().IsPublic => effect,
        _ => null
    };
}

public sealed record MatchDecision(DecisionKind Kind, string? Source, int Player, string? TargetCard,
    bool Optional, IReadOnlyList<MatchDecisionOption> Options, int? Value);
