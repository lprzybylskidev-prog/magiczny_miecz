#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal enum MatchEventKind { TurnStarted, TurnEnded, Moved, Rolled, TrialResolved, StatChanged, DrewCards, Collected, Lost, Played, Challenge, PlanExecuted, PlanCancelled, DevelopmentAlignment, DevelopmentPlaced, DevelopmentRemoved, DevelopmentStatus, Transaction, SpellPassed }

internal sealed record MatchEvent(MatchEventKind Kind, int Player, string? Field = null, string? Stat = null,
    long Value = 0, IReadOnlyList<MatchCardFace>? Cards = null, ChallengeResult? Challenge = null,
    int? PrivateTo = null, string? PreviousField = null, IReadOnlyList<string>? Route = null, IReadOnlyList<MatchEvent>? Steps = null)
{
    internal int Position { get; init; } = -1;
}

internal sealed class MatchEvents
{
    private readonly List<MatchEvent> _events = [];
    private readonly List<MatchEvent> _transaction = [];
    private int _transactionDepth;

    public TransactionScope BeginTransaction()
    {
        _transactionDepth++;
        return new(this);
    }

    public readonly struct TransactionScope(MatchEvents owner) : System.IDisposable
    {
        public void Dispose() => owner.FinishTransaction();
    }

    private void FinishTransaction()
    {
        if (--_transactionDepth != 0 || _transaction.Count == 0)
            return;

        var first = _transaction[0];
        if (_transaction.Count == 1)
            Add(first);
        else
        {
            if (_transaction.Any(step => step.PrivateTo != first.PrivateTo))
                throw new System.InvalidOperationException("An atomic journal entry requires a common audience.");
            Add(new(MatchEventKind.Transaction, first.Player, PrivateTo: first.PrivateTo,
                Steps: System.Array.AsReadOnly(_transaction.ToArray())));
        }
        _transaction.Clear();
    }
    public int Count => _events.Count;
    public long CompletedTurns { get; private set; }
    public MatchEvent[] Capture() => _events.ToArray();
    public MatchEvent[] Prefix(int count) => _events.GetRange(0, count).ToArray();
    public int IndexOf(MatchEvent item) => item.Position >= 0 && item.Position < _events.Count &&
        ReferenceEquals(_events[item.Position], item) ? item.Position : -1;

    public void Restore(IEnumerable<MatchEvent> events)
    {
        _events.Clear();
        CompletedTurns = 0;
        foreach (var item in events)
            Add(item);
    }

    public void Add(MatchEvent item)
    {
        if (_transactionDepth > 0)
        {
            _transaction.Add(item);
            return;
        }
        _events.Add(item with { Position = _events.Count });
        if (item.Kind == MatchEventKind.TurnEnded)
            CompletedTurns++;
    }
    public IReadOnlyList<MatchEvent> Since(int viewer, int start, int? privateStart = null, bool reveal = false)
    {
        var firstPrivate = privateStart ?? start;
        var first = System.Math.Min(start, firstPrivate);
        return _events.Skip(first).Where((item, index) => item.PrivateTo is null
            ? first + index >= start
            : (reveal || item.PrivateTo == viewer) && first + index >= firstPrivate).ToArray();
    }
}
