#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal sealed partial class MatchRollDialog : ConfirmationDialog
{
    private DiceRequest? _request;
    private readonly List<SpinBox> _dice = [];

    public event Action<IReadOnlyList<int>?>? Result;
    public event Action? SaveRequested;
    public event Action? MenuRequested;

    public override void _Ready()
    {
        AddButton("Zapisz grę", false, "save");
        GetNode<Button>("%MatchMenu").Pressed += () => MenuRequested?.Invoke();
        CustomAction += action =>
        {
            if (action == "save")
                SaveRequested?.Invoke();
        };
        Confirmed += () => Resolve(_dice.Select(die => (int)die.Value).ToArray());
        Canceled += () => Resolve(null);
    }

    public void Present(DiceRequest request, string player, string source)
    {
        if (_request != request)
        {
            _request = request;
            var rows = GetNode<VBoxContainer>("%DiceRows");
            MatchControls.Clear(rows);
            _dice.Clear();
            var title = request.Operation switch
            {
                DiceOperation.Movement => "Rzut na ruch",
                DiceOperation.Combat => "Rzut w walce",
                DiceOperation.Opponent => "Rzut przeciwnika",
                DiceOperation.Victory => "Próba zwycięstwa",
                DiceOperation.Displacement => "Rzut na przemieszczenie",
                DiceOperation.SpellDefense => "Obrona przed zaklęciem",
                _ => "Rzut wynikający z reguły"
            };
            Title = title;
            GetNode<Label>("%RollContext").Text = source.Length == 0 ? player : $"{player} · {source}";
            for (var index = 0; index < request.Count; index++)
            {
                var row = new HBoxContainer();
                rows.AddChild(row);
                MatchControls.Text(row, $"Kość {index + 1}");
                var die = new SpinBox { MinValue = 1, MaxValue = request.Sides, Value = 1, Step = 1 };
                _dice.Add(die);
                row.AddChild(die);
            }
        }
        if (!Visible)
        {
            PopupCentered(new Vector2I(480, Math.Min(320, 160 + 32 * request.Count)));
            _dice[0].GetLineEdit().GrabFocus();
        }
    }

    public void Reset()
    {
        Hide();
        _request = null;
    }

    private void Resolve(IReadOnlyList<int>? rolls)
    {
        if (_request is null)
            return;
        Reset();
        Result?.Invoke(rolls);
    }
}
