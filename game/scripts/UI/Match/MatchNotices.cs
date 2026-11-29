#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal sealed class MatchNotices(Label label)
{
    private readonly Queue<(string Text, Color Colour)> _waiting = new();
    private (string Text, Color Colour)? _current;
    private string _decision = "";
    private Color _controllerColour;
    private double _remaining;
    private double _duration = 2.3;

    public void SetSpeed(float speed)
    {
        var duration = 2.3 / Math.Max(1, speed);
        _remaining *= duration / _duration;
        _duration = duration;
    }

    public void Present(IReadOnlyList<MatchEvent> events, Func<MatchEvent, (string, Color)> describe,
        string decision, Color controllerColour)
    {
        _decision = decision;
        _controllerColour = controllerColour;
        foreach (var item in events)
            if (item.Kind is MatchEventKind.TurnStarted or MatchEventKind.StatChanged or MatchEventKind.DrewCards or
                MatchEventKind.Collected or MatchEventKind.Lost or MatchEventKind.Played or MatchEventKind.Challenge or
                MatchEventKind.PlanExecuted or MatchEventKind.PlanCancelled or MatchEventKind.Transaction)
                _waiting.Enqueue(describe(item));
        if (_current is null)
            Next();
        else
            Render();
    }

    public void Advance(double delta)
    {
        if (_current is null)
            return;
        _remaining -= delta;
        if (_remaining <= 0)
            Next();
    }

    public void Clear()
    {
        _waiting.Clear();
        _current = null;
        _decision = "";
        Render();
    }

    private void Next()
    {
        _current = _waiting.TryDequeue(out var notice) ? notice : null;
        _remaining = _duration;
        Render();
    }

    private void Render()
    {
        var text = _current?.Text ?? "";
        label.Text = _decision.Length == 0 ? text : text.Length == 0 ? _decision : _decision + "\n" + text;
        label.TooltipText = label.Text;
        label.AddThemeColorOverride("font_color", _current?.Colour ?? _controllerColour);
        label.Visible = label.Text.Length > 0;
        label.OffsetBottom = label.OffsetTop;
    }
}
