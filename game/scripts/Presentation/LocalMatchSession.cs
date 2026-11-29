#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz.Presentation;

internal sealed class LocalMatchSession(LocalMatch match, IReadOnlyList<int> colours, string catalogJson, LocalMatchCatalog catalog, long historyBudget, MatchSaveInfo? restored = null)
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _priorDuration = restored?.Duration ?? TimeSpan.Zero;
    private int _viewer = restored?.Viewer ?? -1;
    public Guid MatchId { get; } = restored?.MatchId ?? Guid.NewGuid();
    public string MatchName { get; } = restored?.MatchName ?? $"{match.Players[0].Name} i pozostałych {match.Players.Count - 1}";
    private bool _reveal;
    private bool _skipHandoff;
    private readonly MatchHistory _history = new(historyBudget);
    public bool Development { get; private set; }
    private int _eventCursor = restored is null ? 0 : match.Events.Count;
    private readonly int[] _privateNoticeCursors = Enumerable.Repeat(restored is null ? 0 : match.Events.Count, match.Players.Count).ToArray();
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
    public TimeSpan Duration => _priorDuration + _clock.Elapsed;
    public bool Dirty { get; private set; } = restored is null;
    public long CompletedTurns => match.Events.CompletedTurns;
    public string[] CharacterNames => Enumerable.Range(0, match.Players.Count).Select(match.CharacterName).ToArray();

    public MatchSave CreateSave(Guid id, string name, SaveKind kind) => CreateSave(match, id, name, kind, Duration, _viewer);

    private MatchSave CreateSave(LocalMatch source, Guid id, string name, SaveKind kind, TimeSpan duration, int viewer)
    {
        var snapshot = source.Capture();
        var field = Fields[source.CurrentSpace.Id];
        var board = Boards.FirstOrDefault(entry => entry.Id == field.Board);
        var addOns = Boards.Where(entry => entry.CatalogSet is not null && entry.CatalogSet != "podstawka")
            .Select(entry => entry.CatalogSet!).Distinct(StringComparer.Ordinal).ToArray();
        var info = new MatchSaveInfo(id, MatchId, name, MatchName, DateTimeOffset.UtcNow, duration, source.Round,
            snapshot.Players.ToArray(), CharacterNames, addOns, kind, source.UsedDevelopment, board?.Image, snapshot.Publication,
            MatchSnapshot.Format, Colours.ToArray(), viewer, "");
        return new(info, snapshot);
    }

    public void MarkSaved() => Dirty = false;

    public DiceRequest? PendingRoll => match.PendingRoll;
    public CardDrawRequest? PendingDraw => match.PendingDraw;
    public IReadOnlyList<CardDrawOption> DrawOptions => match.DrawOptions;

    public bool CanDevelopmentMove(int player, string destination, bool explore) =>
        Development && match.CanDevelopmentMove(player, destination, explore);

    public bool DevelopmentMove(int player, string destination, bool explore)
    {
        if (!CanDevelopmentMove(player, destination, explore) || !match.DevelopmentMove(player, destination, explore))
            return false;
        Dirty = true;
        Refresh();
        return true;
    }

    public bool CanEditCards(DevelopmentCardTarget target) => Development && match.CanEditCards(target);
    public IReadOnlyList<MatchCardFace> DevelopmentCards(DevelopmentCardTarget target, bool copy) =>
        CanEditCards(target) ? match.DevelopmentCards(target, copy) : [];

    public bool AddDevelopmentCard(DevelopmentCardTarget target, string id, bool copy)
    {
        if (!CanEditCards(target) || !match.AddDevelopmentCard(target, id, copy))
            return false;
        Dirty = true;
        Refresh();
        return true;
    }

    public bool RemoveDevelopmentCard(DevelopmentCardTarget target, long instance, bool spell)
    {
        if (!CanEditCards(target) || !match.RemoveDevelopmentCard(target, instance, spell))
            return false;
        Dirty = true;
        Refresh();
        return true;
    }

    public void ResolveDraw(IReadOnlyList<int>? cards)
    {
        View = null;
        match.ResolveDraw(cards);
        Dirty = true;
        Refresh();
    }
    public IEnumerable<(StatSetup Definition, int Value, int Minimum)> DevelopmentStats(int player) =>
        match.DevelopmentStats(player);

    public IEnumerable<(string Marker, string Name, int Turns, bool Active)> DevelopmentStatuses(int player) =>
        match.DevelopmentStatuses(player);

    public bool CanEditDevelopmentPlayer(int player) => Development && match.CanEditDevelopmentPlayer(player);

    public bool EditDevelopmentPlayer(int player, IReadOnlyDictionary<string, int> stats, string? alignment,
        IReadOnlyDictionary<string, int> statuses)
    {
        if (!CanEditDevelopmentPlayer(player) || !match.EditDevelopmentPlayer(player, stats, alignment, statuses))
            return false;
        Dirty = true;
        Refresh();
        return true;
    }

    public string PlayerName(int player) => match.Players[player].Name;

    public void ResolveRoll(IReadOnlyList<int>? rolls)
    {
        View = null;
        match.ResolveRoll(rolls);
        Dirty = true;
        Refresh();
    }
    public bool Starting => match.Starting;
    public bool Handoff => _viewer != match.Controller || match.Phase == TurnPhase.Handoff;
    public IReadOnlyList<MatchEvent> History => View is { } view ? match.Events.Since(view.Viewer, 0, reveal: _reveal) : [];
    public IReadOnlyList<MatchEvent> Updates { get; private set; } = [];
    public IReadOnlyList<MatchEvent> NoticeUpdates { get; private set; } = [];

    public void ConfigureDevelopment(bool enabled, bool reveal, bool skipHandoff, bool intercept)
    {
        var wasEnabled = Development;
        Development = enabled;
        _reveal = enabled && reveal;
        _skipHandoff = enabled && skipHandoff;
        if (enabled && !match.UsedDevelopment)
        {
            match.MarkDevelopmentUsed();
            Dirty = true;
        }
        if (enabled && !wasEnabled)
            match.JournalCheckpoint += RecordCheckpoint;
        else if (!enabled && wasEnabled)
        {
            match.JournalCheckpoint -= RecordCheckpoint;
            _history.Clear();
        }
        SetRandomInterception(enabled && intercept);
        match.StartInitialization();
        match.ResumeCheckpoint();
        Refresh();
    }

    private void SetRandomInterception(bool intercept)
    {
        match.ConfigureRandom(intercept);
        if (intercept)
            return;
        if (match.PendingRoll is not null)
            match.ResolveRoll(null);
        else if (match.PendingDraw is not null)
            match.ResolveDraw(null);
        else
            return;
        Dirty = true;
    }

    private void RecordCheckpoint(int position, bool resumeEffects)
    {
        var snapshot = match.Capture(withJournal: false, resumeEffects: resumeEffects);
        _history.Add(position, snapshot, Duration, _viewer);
    }

    public bool HasCheckpoint(MatchEvent entry) => Development && _history.Contains(match.Events.IndexOf(entry));

    private (int Position, LocalMatch Match, TimeSpan Duration, int Viewer) RestoreCheckpoint(MatchEvent entry)
    {
        var position = match.Events.IndexOf(entry);
        if (!Development || !_history.Contains(position))
            throw new InvalidOperationException("Migawka tego wpisu jest niedostępna.");
        var (snapshot, duration, viewer) = _history.Read(position);
        var candidate = catalog.Restore(snapshot);
        candidate.Events.Restore(match.Events.Prefix(position + 1));
        return (position, candidate, duration, viewer);
    }

    public MatchSave CreateHistoricalSave(MatchEvent entry, string name)
    {
        var (_, candidate, duration, viewer) = RestoreCheckpoint(entry);
        return CreateSave(candidate, Guid.NewGuid(), name, SaveKind.Historical, duration, viewer);
    }

    public void Rewind(MatchEvent entry, bool intercept)
    {
        var (position, candidate, duration, viewer) = RestoreCheckpoint(entry);
        match.JournalCheckpoint -= RecordCheckpoint;
        match = candidate;
        _history.Truncate(position);
        _viewer = viewer;
        _eventCursor = match.Events.Count;
        Array.Fill(_privateNoticeCursors, _eventCursor);
        _priorDuration = duration;
        _clock.Restart();
        View = null;
        Dirty = true;
        match.JournalCheckpoint += RecordCheckpoint;
        SetRandomInterception(intercept);
        match.ResumeCheckpoint();
        Refresh();
    }

    public void Ready()
    {
        if (!Handoff && match.Phase != TurnPhase.Handoff)
            return;
        AcceptControl();
        Refresh();
    }

    private void AcceptControl()
    {
        Dirty = true;
        _viewer = match.Controller;
        if (match.Phase == TurnPhase.Handoff)
            match.AcceptTurn();
        match.AdvanceAutomatic();
    }

    public bool Submit(MatchAction action)
    {
        if (View is null || !View.Actions.Any(current => ReferenceEquals(current, action)))
            return false;

        View = null;
        Dirty = true;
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
        Dirty = true;
        Refresh();
        return true;
    }

    public void CancelPlan(long id)
    {
        if (View is not { } current || !current.Plans.Any(plan => plan.Id == id))
            return;
        match.CancelPlan(current.Viewer, id);
        Dirty = true;
        Refresh();
    }

    private void Refresh()
    {
        // The engine still determines who can act when the cover is skipped.
        while (match.Phase != TurnPhase.Finished)
        {
            if (match.Starting)
            {
                View = null;
                Updates = [];
                NoticeUpdates = [];
                return;
            }
            if (Handoff)
            {
                if (!_skipHandoff)
                {
                    View = null;
                    Updates = [];
                    NoticeUpdates = [];
                    return;
                }
                AcceptControl();
                continue;
            }
            if (match.Phase != TurnPhase.SpellReaction || match.HasAcceptedReaction)
                break;
            match.AcceptSpellReaction();
            Dirty = true;
        }
        if (match.Phase == TurnPhase.Finished)
            _clock.Stop();
        View = match.ViewFor(_viewer, _reveal);
        Updates = match.Events.Since(_viewer, _eventCursor);
        NoticeUpdates = match.Events.Since(_viewer, _eventCursor, _privateNoticeCursors[_viewer]);
        _eventCursor = match.Events.Count;
        _privateNoticeCursors[_viewer] = _eventCursor;
    }
}
