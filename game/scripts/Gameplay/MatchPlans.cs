#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal enum PlanWindow { TurnOpening, CounterSpell, Encounter }
internal enum PlanOperation { PlaySpell, Trade, Counter, EncounterAbility }
internal enum PlanCancellation { Unavailable, WindowPassed, Requested }
internal sealed record PlanOffer(PlanOperation Operation, PlanWindow Window, MatchCardFace Source,
    DecisionTarget Target, int Slot, string? Stat = null, int? Amount = null, EncounterAbility? Ability = null);
internal sealed record PlannedAction(long Id, int Owner, PlanOffer Offer, object Source, long EarliestTurn,
    InventoryTradeEffect? Trade = null);

internal sealed class MatchPlans(MatchEvents events)
{
    private readonly List<PlannedAction> _queue = [];
    private long _next;

    public bool Add(int owner, PlanOffer offer, object source, long earliestTurn, InventoryTradeEffect? trade = null)
    {
        if (_queue.Any(plan => plan.Owner == owner && ReferenceEquals(plan.Source, source) &&
            plan.Trade == trade && plan.Offer.Operation == offer.Operation && plan.Offer.Target == offer.Target))
            return false;
        _queue.Add(new(++_next, owner, offer, source, earliestTurn, trade));
        return true;
    }

    public IReadOnlyList<PlannedAction> For(int owner) => _queue.Where(plan => plan.Owner == owner).ToArray();

    public bool UseEncounterAbility(int owner, EncounterAbility ability)
    {
        var plan = _queue.Find(entry => entry.Owner == owner && entry.Offer.Window == PlanWindow.Encounter &&
            ReferenceEquals(entry.Source, ability));
        if (plan is null)
            return false;
        _queue.Remove(plan);
        ReportExecution(plan);
        return true;
    }

    public void Cancel(int owner, long id)
    {
        var plan = _queue.Find(entry => entry.Owner == owner && entry.Id == id);
        if (plan is not null)
        {
            _queue.Remove(plan);
            ReportCancellation(plan, PlanCancellation.Requested);
        }
    }

    public void ExpireOpening(int owner, long turn)
    {
        foreach (var plan in For(owner).Where(plan => plan.EarliestTurn <= turn && plan.Offer.Window == PlanWindow.TurnOpening))
        {
            _queue.Remove(plan);
            ReportCancellation(plan, PlanCancellation.WindowPassed);
        }
    }

    public void Run(int owner, long turn, PlanWindow window, Func<PlannedAction, bool> matches,
        Func<PlannedAction, bool> available, Action<PlannedAction> execute, Func<bool> windowStillOpen)
    {
        foreach (var plan in For(owner).Where(plan => plan.EarliestTurn <= turn && plan.Offer.Window == window && matches(plan)))
        {
            _queue.Remove(plan);
            if (!windowStillOpen())
            {
                ReportCancellation(plan, PlanCancellation.WindowPassed);
                continue;
            }
            if (!available(plan))
            {
                ReportCancellation(plan, PlanCancellation.Unavailable);
                continue;
            }
            ReportExecution(plan);
            execute(plan);
        }
    }

    private void ReportExecution(PlannedAction plan) =>
        events.Add(new(MatchEventKind.PlanExecuted, plan.Owner, Cards: [plan.Offer.Source], PrivateTo: plan.Owner));

    private void ReportCancellation(PlannedAction plan, PlanCancellation reason) =>
        events.Add(new(MatchEventKind.PlanCancelled, plan.Owner, Value: (long)reason,
            Cards: [plan.Offer.Source], PrivateTo: plan.Owner));
}
