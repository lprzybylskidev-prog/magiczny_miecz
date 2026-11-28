#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal static class EffectComposition
{
    public static bool Matches(EffectPredicate condition, IReadOnlyDictionary<string, int> stats, string? alignment,
        string space, int inventoryCount, Func<string, int> countCards, EffectTarget target, IReadOnlyDictionary<string, BoardSpace> spaces,
        OpponentGroups opponents, bool areaChanged, Func<string, bool> fieldHasCards) =>
        condition.Negated != (condition.Requirements.All(req => stats[req.Stat] >= req.Minimum) &&
        (!condition.AreaChanged || areaChanged) &&
        (!condition.FieldEmpty || !fieldHasCards(space)) &&
        (condition.AtField is null || condition.AtField == space) &&
        inventoryCount >= condition.MinimumInventory &&
        (condition.CardResource is not { } resource || countCards(resource.Resource) >= resource.Minimum) &&
        (!condition.InCombat || target.Combat is not null) &&
        (condition.CombatStat is null || target.Combat?.Stat == condition.CombatStat) &&
        (condition.AvailableBoard is not { } board || spaces.Values.Any(entry => entry.Board == board)) &&
        (condition.Opponent is null || target.Combat is { } combat && opponents.MatchesChallenge(condition.Opponent, combat)) &&
        (condition.Alignments is not { Count: > 0 } || condition.Alignments.Contains(alignment)));

    public static EffectStep Execute(EffectFrame frame, EffectSequence effects, int active,
        IReadOnlyList<PlayerState> players, IReadOnlyDictionary<string, BoardSpace> spaces,
        IReadOnlyDictionary<string, CardSetup> cards,
        Func<EffectPredicate, EffectTarget, IReadOnlyDictionary<string, int>, bool> matches)
    {
        var target = frame.Target;
        var subject = players[target.Player ?? active];
        switch (frame.Effect)
        {
            case PlayerTargetsEffect selection:
                var origin = spaces[subject.SpaceId];
                if (selection.Target == "one")
                {
                    effects.Offer(new ChooseEffect(players.Select((_, index) =>
                        EffectSequence.Option(new ApplyPlayerTargetEffect(index, selection.Effect),
                            target: new DecisionTarget(Player: index))).ToArray(),
                        Kind: DecisionKind.EffectPlayerTarget, Player: target.Player ?? active), target);
                    return EffectStep.Suspend;
                }
                for (var index = players.Count - 1; index >= 0; index--)
                {
                    var space = spaces[players[index].SpaceId];
                    if (selection.Target == "all" || (space.Board, space.Area) == (origin.Board, origin.Area))
                        effects.Push(selection.Effect, target with { Player = index });
                }
                break;
            case ApplyPlayerTargetEffect selected:
                effects.Push(selected.Effect, target with { Player = selected.Player });
                break;
            case ConditionalEffect condition:
                effects.Push(matches(condition.Predicate, target, subject.Stats) ? condition.OnMatch : condition.Otherwise!, target);
                break;
            case ConditionSetEffect conditions:
                if (conditions.Any ? conditions.Tests.Any(Matches) : conditions.Tests.All(Matches))
                    effects.Push(conditions.Effects, target);
                break;
            case GroupEffect group:
                if (group.Scope is "players" or "alignment" or "ring")
                {
                    for (var participant = players.Count - 1; participant >= 0; participant--)
                    {
                        if (group.Scope == "alignment" && players[participant].Alignment != group.Alignment ||
                            group.Scope == "ring" && spaces[players[participant].SpaceId].Area != group.Ring)
                            continue;
                        effects.Push(group.Effects, target with { Card = null, Player = participant });
                    }
                }
                else if (group.Scope == "once")
                    effects.Push(group.Effects, target);
                else
                    foreach (var card in subject.Inventory.Where(card => group.Scope == "inventory" ||
                        cards[card.Id].IsCompanion == (group.Scope == "companion")))
                        effects.Push(group.Effects, target with { Card = card });
                break;
        }
        return EffectStep.Continue;

        bool Matches(EffectPredicate predicate) => matches(predicate, target, subject.Stats);
    }
}
