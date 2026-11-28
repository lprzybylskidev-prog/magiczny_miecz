#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz.Presentation;

internal sealed class LocalMatchSession(LocalMatch match, IReadOnlyList<int> colours, string catalogJson)
{
    private readonly DateTimeOffset _started = DateTimeOffset.UtcNow;
    private DateTimeOffset? _finished;
    private int _viewer = -1;
    private int _eventCursor;
    private readonly int[] _privateNoticeCursors = new int[match.Players.Count];
    public MatchPerspective? View { get; private set; }
    public IReadOnlyList<int> Colours { get; } = colours;
    public IReadOnlyList<BoardSetup> Boards => match.BoardDefinitions;
    public IReadOnlyDictionary<string, MatchFieldView> Fields { get; } = match.Fields.ToDictionary(field => field.Id);
    public DecisionText DecisionText { get; } = new(DecisionText.ReadCaptions(catalogJson),
        id => id is null ? "" : match.RecordName(id), match.StatName, player => match.Players[player].Name);
    public string NextPlayer => match.Players[match.Controller].Name;
    public string NextCharacter => match.CharacterName(match.Controller);
    public string StatName(string stat) => match.StatName(stat);
    public string RecordName(string id) => match.RecordName(id);
    public TimeSpan Duration => (_finished ?? DateTimeOffset.UtcNow) - _started;
    public bool Handoff => _viewer != match.Controller || match.Phase == TurnPhase.Handoff;
    public IReadOnlyList<MatchEvent> History => View is { } view ? match.Events.Since(view.Viewer, 0) : [];
    public IReadOnlyList<MatchEvent> Updates { get; private set; } = [];
    public IReadOnlyList<MatchEvent> NoticeUpdates { get; private set; } = [];

    public void Ready()
    {
        if (!Handoff && match.Phase != TurnPhase.Handoff)
            return;
        _viewer = match.Controller;
        if (match.Phase == TurnPhase.Handoff)
            match.AcceptTurn();
        match.AdvanceAutomatic();
        Refresh();
    }

    public bool Submit(MatchAction action)
    {
        if (View is null || !View.Actions.Any(current => ReferenceEquals(current, action)))
            return false;

        View = null;
        match.Execute(action);
        Refresh();
        return true;
    }

    public bool Plan(PlanOffer offer)
    {
        if (View is not { } current || !current.PlanOffers.Any(candidate => ReferenceEquals(candidate, offer)))
            return false;
        if (!match.AddPlan(current.Viewer, offer))
            return false;
        Refresh();
        return true;
    }

    public void CancelPlan(long id)
    {
        if (View is not { } current || !current.Plans.Any(plan => plan.Id == id))
            return;
        match.CancelPlan(current.Viewer, id);
        Refresh();
    }

    private void Refresh()
    {
        // Reaction handoff is presentation-only. The engine continues to own the decision.
        if (Handoff && match.Phase != TurnPhase.Finished)
        {
            View = null;
            Updates = [];
            NoticeUpdates = [];
            return;
        }
        if (match.Phase == TurnPhase.SpellReaction && !match.HasAcceptedReaction)
        {
            match.AcceptSpellReaction();
            if (Handoff)
            {
                View = null;
                Updates = [];
                NoticeUpdates = [];
                return;
            }
        }
        if (match.Phase == TurnPhase.Finished)
            _finished ??= DateTimeOffset.UtcNow;
        View = match.ViewFor(_viewer);
        Updates = match.Events.Since(_viewer, _eventCursor);
        NoticeUpdates = match.Events.Since(_viewer, _eventCursor, _privateNoticeCursors[_viewer]);
        _eventCursor = match.Events.Count;
        _privateNoticeCursors[_viewer] = _eventCursor;
    }
}
