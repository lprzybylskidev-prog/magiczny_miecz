#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed partial class MatchPlayback : PanelContainer
{
    private readonly Queue<MatchEvent> _queue = [];
    private MatchBoard _board = null!;
    private LocalMatchSession _session = null!;
    private MatchPerspective? _view;
    private MatchEvent? _current;
    private float _elapsed;
    private Label? _die;
    private HFlowContainer? _cards;
    private bool _battleDecision;
    public event Action<MatchAction>? ChoiceRequested;
    public float Speed { get; private set; } = 1;

    public void Attach(MatchBoard board, LocalMatchSession session)
    {
        _board = board;
        _session = session;
        MouseFilter = MouseFilterEnum.Ignore;
        ThemeTypeVariation = "RaisedPanel";
        Hide();
    }

    public void Present(MatchPerspective view, IReadOnlyList<MatchEvent> updates)
    {
        _view = view;
        if (Speed > 0)
            foreach (var entry in updates)
                if (entry.Kind is MatchEventKind.Challenge or MatchEventKind.DrewCards or MatchEventKind.Rolled or MatchEventKind.TrialResolved)
                    _queue.Enqueue(entry);
        _battleDecision = view.Decision?.Kind is DecisionKind.CombatMode or DecisionKind.CombatRoll or
            DecisionKind.CombatBonus or DecisionKind.CombatReaction or DecisionKind.CombatSpoils or
            DecisionKind.CombatDisplace or DecisionKind.CombatRepeat;
        if (_current is null)
            Next();
    }

    public void SetSpeed(float speed)
    {
        Speed = speed;
        if (speed == 0)
        {
            _queue.Clear();
            _current = null;
            Next();
        }
    }

    public void Clear()
    {
        _queue.Clear();
        _view = null;
        _current = null;
        _battleDecision = false;
        Next();
    }

    public override void _Process(double delta)
    {
        if (_view is null || !Visible)
            return;
        var center = (_board.Size - Size) / 2;
        Position = new Vector2(Math.Max(4, center.X), Math.Max(4, center.Y));
        if (_current is not { } entry)
            return;
        _elapsed += Speed * (float)delta;
        Modulate = new Color(1, 1, 1, Math.Min(1, _elapsed * 9));
        if (_die is { } die)
        {
            die.Rotation = Mathf.Sin(_elapsed * 34) * Mathf.Max(0, 0.3f - _elapsed);
            die.PivotOffset = die.Size / 2;
        }
        if (_cards is { } cards)
        {
            FitDrawCards(cards);
            if (_elapsed > 0.85f)
            {
                var progress = Mathf.Clamp((_elapsed - 0.85f) / 0.55f, 0, 1);
                var destination = entry.Field is { } field && _board.StackPosition(field) is { } stack
                    ? stack : _board.PawnPosition(entry.Player) ?? _board.Size / 2;
                Position = Position.Lerp(destination - Size / 2, Mathf.SmoothStep(0, 1, progress));
                cards.Modulate = new Color(1, 1, 1, 1 - progress);
            }
        }
        if (_elapsed >= 1.45f)
            Next();
    }

    private void Next()
    {
        MatchControls.Clear(this);
        ResetSize();
        _current = null;
        _cards = null;
        _die = null;
        _elapsed = 0;
        Modulate = Colors.White;
        if (_view is not { } view)
        {
            Hide();
            return;
        }

        if (_queue.TryDequeue(out var entry))
        {
            _current = entry;
            var column = AddColumn();
            switch (entry.Kind)
            {
                case MatchEventKind.Challenge when entry.Challenge is { } result:
                    ShowBattle(column, view, entry, result);
                    break;
                case MatchEventKind.DrewCards:
                    MatchControls.Text(column, "Dobrane karty", "SectionTitle");
                    _cards = new HFlowContainer();
                    column.AddChild(_cards);
                    foreach (var card in entry.Cards ?? [])
                        MatchControls.Preview(_cards, card.Image, 54, 75);
                    FitDrawCards(_cards);
                    break;
                case MatchEventKind.Rolled or MatchEventKind.TrialResolved:
                    _die = MatchControls.Text(column, $"Rzut · {entry.Value}", "SectionTitle");
                    break;
            }
            MatchControls.MakePassive(this);
            Show();
        }
        else if (_battleDecision && view.Decision is { } decision)
        {
            var column = AddColumn();
            MatchControls.Text(column, "Walka", "SectionTitle");
            MatchControls.Text(column, _session.DecisionText.Prompt(decision), "MutedText");
            var buttons = new VBoxContainer();
            column.AddChild(buttons);
            foreach (var action in view.Actions.Where(action => action.Target is null))
            {
                var label = action.Option is { } option
                    ? _session.DecisionText.Label(decision, decision.Options.First(entry => entry.Id == option))
                    : "Pomiń";
                var button = MatchControls.Button(buttons, label, () => ChoiceRequested?.Invoke(action));
                button.CustomMinimumSize = new Vector2(165, 0);
            }
            MouseFilter = MouseFilterEnum.Ignore;
            Show();
        }
        else
            Hide();
    }

    private void FitDrawCards(HFlowContainer cards)
    {
        if (_board.Size.X <= 0)
            return;
        var preferredWidth = Math.Clamp(cards.GetChildCount() * 60, 160, 300);
        var padding = GetThemeStylebox("panel").GetMinimumSize().X;
        var width = Math.Min(preferredWidth, Math.Max(0, _board.Size.X - padding));
        if (Mathf.IsEqualApprox(cards.CustomMinimumSize.X, width))
            return;
        cards.CustomMinimumSize = new Vector2(width, 0);
        ResetSize();
    }

    private void ShowBattle(Node column, MatchPerspective view, MatchEvent entry, ChallengeResult result)
    {
        MatchControls.Text(column, MatchSidePanels.Outcome(result), "SectionTitle");
        var cards = new HBoxContainer();
        column.AddChild(cards);
        if (view.Players[entry.Player].Character is { } character)
            MatchControls.Preview(cards, character.Image, 47, 65);
        if (result.OpponentPlayer is { } opponent)
            MatchControls.Preview(cards, view.Players[opponent].Character?.Image, 47, 65);
        else
            foreach (var card in entry.Cards ?? [])
                MatchControls.Preview(cards, card.Image, 47, 65);
        MatchControls.Text(column, $"{_session.StatName(result.Stat)} · {result.Total} / {result.Target}");
        if (!result.Automatic)
            MatchControls.Text(column, $"Kości {result.Roll}" + (result.OpponentRoll is { } opposed ? $" / {opposed}" : ""));
        if (result.Bonus != 0 || result.OpponentBonus != 0)
            MatchControls.Text(column, $"Premie {result.Bonus:+0;-0;0} / {result.OpponentBonus:+0;-0;0}");
    }

    private VBoxContainer AddColumn()
    {
        var column = new VBoxContainer();
        AddChild(column);
        return column;
    }

}
