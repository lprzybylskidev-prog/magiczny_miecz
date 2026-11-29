#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal sealed partial class MatchCardDrawDialog : ConfirmationDialog
{
    private CardDrawRequest? _request;
    private IReadOnlyList<CardDrawOption> _options = [];
    private readonly List<int> _selected = [];
    private Button _save = null!;
    private Button _menu = null!;
    private LineEdit _search = null!;

    public event Action<IReadOnlyList<int>?>? Result;
    public event Action? SaveRequested;
    public event Action? MenuRequested;

    public override void _Ready()
    {
        _search = GetNode<LineEdit>("%CardSearch");
        _search.TextChanged += _ => Render();
        GetNode<Button>("%UndoDrawSelection").Pressed += UndoSelection;
        _save = AddButton("Zapisz grę", false, "save");
        _menu = GetNode<Button>("%MatchMenu");
        _menu.Pressed += () => MenuRequested?.Invoke();
        CustomAction += action =>
        {
            if (action == "save")
                SaveRequested?.Invoke();
        };
        Confirmed += () => Resolve(_selected.ToArray());
        Canceled += () => Resolve(null);
    }

    public void Present(CardDrawRequest request, IReadOnlyList<CardDrawOption> options, string player, string source, bool edit = false, bool canSave = true)
    {
        Title = edit ? "Dodaj kartę" : request.Operation switch
        {
            CardSelectionOperation.FirstPlayer => "Wybierz pierwszego gracza",
            CardSelectionOperation.Character => "Wybierz wynik losowania postaci",
            CardSelectionOperation.OpponentHand => "Wybierz kradzione zaklęcia",
            _ => "Wybierz dobierane karty"
        };
        CancelButtonText = edit ? "Anuluj" : "Losuj normalnie";
        _save.Visible = _menu.Visible = !edit && canSave;
        if (_request != request)
        {
            _request = request;
            _options = options;
            _selected.Clear();
            _search.Text = "";
            GetNode<Label>("%CardPreview").Text = "";
            var context = GetNode<Label>("%DrawContext");
            context.Text = source.Length == 0 ? player : $"{player} · {source}";
            context.TooltipText = context.Text;
            Render();
        }
        if (!Visible)
        {
            PopupCentered(new Vector2I(480, 348));
            _search.GrabFocus();
        }
    }

    public void Reset()
    {
        Hide();
        _request = null;
    }

    private void Resolve(IReadOnlyList<int>? selection)
    {
        if (_request is not { } request || selection is not null && selection.Count != request.Count)
            return;
        Reset();
        Result?.Invoke(selection);
    }

    private void Render()
    {
        if (_request is not { } request)
            return;
        var rows = GetNode<VBoxContainer>("%CardRows");
        var preview = GetNode<Label>("%CardPreview");
        var filter = _search.Text.Trim();
        var recycle = _selected.Count >= _options.Count(option => !option.Recycled);
        MatchControls.Clear(rows);
        GetOkButton().Disabled = _selected.Count != request.Count;
        var selection = GetNode<Label>("%SelectedCards");
        selection.Text = _selected.Count == 0
            ? request.Operation switch
            {
                CardSelectionOperation.FirstPlayer => "Wskaż gracza",
                CardSelectionOperation.Character => "Wskaż postać",
                _ => $"Wybierz kolejno {request.Count} kart"
            }
            : string.Join(" → ", _selected.Select(index => _options[index].Face.Name));
        selection.TooltipText = selection.Text;
        GetNode<Button>("%UndoDrawSelection").Disabled = _selected.Count == 0;
        foreach (var option in _options.Where(option => !_selected.Contains(option.Id) && option.Recycled == recycle &&
            (option.Face.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) ||
                option.Face.Category?.Contains(filter, StringComparison.CurrentCultureIgnoreCase) == true)))
        {
            var row = new HBoxContainer();
            rows.AddChild(row);
            MatchControls.Preview(row, option.Face.Image, 34, 45);
            var add = MatchControls.Button(row, string.Join(" · ", new[] { option.Face.Name, option.Face.Category }.OfType<string>()), () =>
            {
                _selected.Add(option.Id);
                preview.Text = option.Face.Description;
                Render();
                _search.GrabFocus();
            }, option.Face.Description);
            add.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            add.Disabled = _selected.Count == request.Count;
        }
    }

    public void UndoSelection()
    {
        if (_selected.Count > 0)
        {
            _selected.RemoveAt(_selected.Count - 1);
            Render();
        }
    }
}
