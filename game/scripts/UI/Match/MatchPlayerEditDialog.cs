#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal sealed partial class MatchPlayerEditDialog : ConfirmationDialog
{
    private readonly Dictionary<string, SpinBox> _stats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (CheckButton Enabled, SpinBox Turns)> _statuses = new(StringComparer.Ordinal);
    private static readonly string[] Alignments = ["good", "neutral", "evil"];
    private OptionButton _alignment = null!;
    private Label _error = null!;
    private int _player;

    public event Action<int, IReadOnlyDictionary<string, int>, string?, IReadOnlyDictionary<string, int>>? Apply;

    public override void _Ready()
    {
        _alignment = GetNode<OptionButton>("%Alignment");
        _error = GetNode<Label>("%PlayerEditError");
        Confirmed += () => Apply?.Invoke(_player, _stats.ToDictionary(entry => entry.Key, entry => (int)entry.Value.Value),
            _alignment.Selected <= 0 ? null : Alignments[_alignment.Selected - 1],
            _statuses.Where(entry => entry.Value.Enabled.ButtonPressed)
                .ToDictionary(entry => entry.Key, entry => (int)entry.Value.Turns.Value));
    }

    public void Present(int player, PlayerState state, IEnumerable<(StatSetup Definition, int Value, int Minimum)> stats,
        IEnumerable<(string Marker, string Name, int Turns, bool Active)> statuses)
    {
        _player = player;
        Title = "Edytuj postać · " + state.Name;
        var rows = GetNode<VBoxContainer>("%Stats");
        MatchControls.Clear(rows);
        _stats.Clear();
        foreach (var (definition, value, minimum) in stats)
        {
            var row = new HBoxContainer();
            rows.AddChild(row);
            MatchControls.Text(row, definition.Name);
            var input = new SpinBox { MinValue = minimum, MaxValue = definition.Maximum, Step = 1, Value = value };
            row.AddChild(input);
            _stats.Add(definition.Id, input);
        }
        _statuses.Clear();
        var options = statuses.ToArray();
        if (options.Length > 0)
        {
            MatchControls.Text(rows, "Stany postaci", "SectionTitle");
            foreach (var (marker, name, turns, active) in options)
            {
                var row = new HBoxContainer();
                rows.AddChild(row);
                var enabled = new CheckButton { Text = name, ButtonPressed = active, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                row.AddChild(enabled);
                var length = new SpinBox { MinValue = 1, MaxValue = int.MaxValue, Step = 1, Value = turns,
                    Editable = active, TooltipText = "Pozostałe tury" };
                row.AddChild(length);
                enabled.Toggled += pressed => length.Editable = pressed;
                _statuses.Add(marker, (enabled, length));
            }
        }
        _alignment.Select(Array.IndexOf(Alignments, state.Alignment) + 1);
        _error.Text = "";
        PopupCentered(new Vector2I(370, 302));
        GetCancelButton().GrabFocus();
    }

    public void ShowInvalid() => _error.Text = "Zmiana jest niedostępna przy bieżącej decyzji lub przekracza granice statystyki.";
}
