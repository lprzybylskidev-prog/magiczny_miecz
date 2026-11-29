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
    private long? _announced;

    public PlansState Capture() => new(_next, _queue.Select(plan => new SavedPlan(plan.Id, plan.Owner,
        plan.Offer with { Ability = null }, plan.EarliestTurn, plan.Source as DrawnCard, plan.Source as CardView,
        plan.Trade)).ToArray(), _announced);

    public void Restore(PlansState state, IReadOnlyList<LocalPlayer> players)
    {
        _queue.Clear();
        _next = state.LastId;
        _announced = state.Announced;
        if (_announced is { } announced && !state.Queue.Any(plan => plan.Id == announced))
            throw new ArgumentException("The announced plan is missing.");
        foreach (var plan in state.Queue)
        {
            if (plan.Owner < 0 || plan.Owner >= players.Count || plan.Id <= 0 || plan.Id > _next ||
                plan.EarliestTurn < 0 || _queue.Any(entry => entry.Id == plan.Id))
                throw new ArgumentException("The saved plan is invalid.");

            var offer = plan.Offer;
            object? source;
            if (offer.Slot < 0 || offer.Target.Player is int target && (target < 0 || target >= players.Count))
                throw new ArgumentException("The saved plan has an invalid target.");
            switch (offer.Operation)
            {
                case PlanOperation.EncounterAbility when offer.Window == PlanWindow.Encounter &&
                    offer.Source.Id == players[plan.Owner].CharacterCard:
                    var abilities = players[plan.Owner].EncounterAbilities!;
                    if (offer.Slot < 0 || offer.Slot >= abilities.Count)
                        throw new ArgumentException("The saved encounter ability is unavailable.");
                    var ability = abilities[offer.Slot];
                    source = ability;
                    offer = offer with { Ability = ability };
                    break;
                case PlanOperation.Trade when offer.Window == PlanWindow.TurnOpening:
                    source = plan.Trade is { } trade && plan.Item?.Id == offer.Source.Id &&
                        trade.Stat == offer.Stat && trade.Amount == offer.Amount ? plan.Item : null;
                    break;
                case PlanOperation.PlaySpell when offer.Window == PlanWindow.TurnOpening && offer.Source.Id == plan.Spell?.Card.Id:
                    source = plan.Spell;
                    break;
                case PlanOperation.Counter when offer.Window == PlanWindow.CounterSpell &&
                    offer.Target.Player is int opponent && opponent != plan.Owner && offer.Source.Id == plan.Spell?.Card.Id:
                    source = plan.Spell;
                    break;
                default:
                    source = null;
                    break;
            }
            _queue.Add(new(plan.Id, plan.Owner, offer, source ??
                throw new ArgumentException("The saved plan has no source."), plan.EarliestTurn, plan.Trade));
        }
    }

    public bool Add(int owner, PlanOffer offer, object source, long earliestTurn, InventoryTradeEffect? trade = null)
    {
        if (_queue.Any(plan => plan.Owner == owner && SameSource(plan.Source, source) &&
            plan.Trade == trade && plan.Offer.Operation == offer.Operation && plan.Offer.Target == offer.Target))
            return false;
        _queue.Add(new(++_next, owner, offer, source, earliestTurn, trade));
        return true;
    }

    private static bool SameSource(object first, object second) => first is CardView { Instance: { } id } &&
        second is CardView card ? card.Instance == id : ReferenceEquals(first, second);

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

    public bool ExpireNextOpening(int owner, long turn)
    {
        var plan = _queue.Find(entry => entry.Owner == owner && entry.EarliestTurn <= turn &&
            entry.Offer.Window == PlanWindow.TurnOpening);
        if (plan is null)
            return false;
        _queue.Remove(plan);
        ReportCancellation(plan, PlanCancellation.WindowPassed);
        return true;
    }

    public void Run(int owner, long turn, PlanWindow window, Func<PlannedAction, bool> matches,
        Func<PlannedAction, bool> available, Action<PlannedAction> execute, Func<bool> windowStillOpen,
        Action? record)
    {
        foreach (var plan in For(owner).Where(plan => plan.EarliestTurn <= turn && plan.Offer.Window == window && matches(plan)))
        {
            if (_announced != plan.Id)
            {
                var cancellation = !windowStillOpen() ? PlanCancellation.WindowPassed :
                    available(plan) ? (PlanCancellation?)null : PlanCancellation.Unavailable;
                if (cancellation is { } reason)
                {
                    _queue.Remove(plan);
                    ReportCancellation(plan, reason);
                    record?.Invoke();
                    continue;
                }
                _announced = plan.Id;
                ReportExecution(plan);
                record?.Invoke();
            }
            _announced = null;
            _queue.Remove(plan);
            execute(plan);
        }
    }

    private void ReportExecution(PlannedAction plan) =>
        events.Add(new(MatchEventKind.PlanExecuted, plan.Owner, Cards: [plan.Offer.Source], PrivateTo: plan.Owner));

    private void ReportCancellation(PlannedAction plan, PlanCancellation reason) =>
        events.Add(new(MatchEventKind.PlanCancelled, plan.Owner, Value: (long)reason,
            Cards: [plan.Offer.Source], PrivateTo: plan.Owner));
}
