#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal enum MatchEventKind { TurnStarted, TurnEnded, Moved, Rolled, TrialResolved, StatChanged, DrewCards, Collected, Lost, Played, Challenge, PlanExecuted, PlanCancelled }

internal sealed record MatchEvent(MatchEventKind Kind, int Player, string? Field = null, string? Stat = null,
    long Value = 0, IReadOnlyList<MatchCardFace>? Cards = null, ChallengeResult? Challenge = null,
    int? PrivateTo = null, string? PreviousField = null, IReadOnlyList<string>? Route = null);

internal sealed class MatchEvents
{
    private readonly List<MatchEvent> _events = [];
    public int Count => _events.Count;
    public void Add(MatchEvent item) => _events.Add(item);
    public IReadOnlyList<MatchEvent> Since(int viewer, int start, int? privateStart = null)
    {
        var firstPrivate = privateStart ?? start;
        var first = System.Math.Min(start, firstPrivate);
        return _events.Skip(first).Where((item, index) => item.PrivateTo is null
            ? first + index >= start
            : item.PrivateTo == viewer && first + index >= firstPrivate).ToArray();
    }
}
