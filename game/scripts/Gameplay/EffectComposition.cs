#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal static class EffectComposition
{
    public static EffectStep Execute(EffectFrame frame, EffectSequence effects, int active,
        IReadOnlyList<PlayerState> players, IReadOnlyDictionary<string, BoardSpace> spaces,
        IReadOnlyDictionary<string, CardSetup> cards, bool areaChanged, Func<string, bool> fieldHasCards)
    {
        var target = frame.Target;
        var subject = players[target.Player ?? active];
        switch (frame.Effect)
        {
            case ConditionalEffect condition:
                var matches = condition.Requirements.All(req => subject.Stats[req.Stat] >= req.Minimum) &&
                    (!condition.AreaChanged || areaChanged) &&
                    (!condition.FieldEmpty || !fieldHasCards(subject.SpaceId)) &&
                    (condition.AvailableBoard is not { } board || spaces.Values.Any(space => space.Board == board)) &&
                    (condition.Alignments is not { Count: > 0 } || condition.Alignments.Contains(subject.Alignment));
                effects.Push(matches ? condition.OnMatch : condition.Otherwise!, target);
                break;
            case GroupEffect group:
                if (group.Scope is "players" or "alignment" or "ring")
                {
                    for (var participant = players.Count - 1; participant >= 0; participant--)
                    {
                        if (group.Scope == "alignment" && players[participant].Alignment != group.Alignment ||
                            group.Scope == "ring" && spaces[players[participant].SpaceId].Area != group.Ring)
                            continue;
                        effects.Push(group.Effects, new EffectTarget(null, participant));
                    }
                }
                else if (group.Scope == "once")
                    effects.Push(group.Effects, target);
                else
                    foreach (var card in players[active].Inventory.Where(card => group.Scope == "inventory" ||
                        cards[card.Id].IsCompanion == (group.Scope == "companion")))
                        effects.Push(group.Effects, new EffectTarget(card, target.Player));
                break;
        }
        return EffectStep.Continue;
    }
}
