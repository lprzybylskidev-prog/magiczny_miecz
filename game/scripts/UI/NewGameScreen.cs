#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

public partial class NewGameScreen : Control
{
    private DraftCharacterDraw _characterDraw = null!;
    private NewGameDraft _draft = null!;
    private GridContainer _slots = null!;
    private ScrollContainer _scroll = null!;
    private readonly Dictionary<int, PlayerTile> _tiles = new();

    public event Action? StartRequested;
    public event Action? BackRequested;
    public event Action? OptionsRequested;
    public event Action<int>? PickerRequested;

    internal void Initialize(NewGameDraft draft) => _draft = draft;

    public override void _Ready()
    {
        _slots = GetNode<GridContainer>("%Slots");
        _scroll = GetNode<ScrollContainer>("%Scroll");
        _scroll.Resized += FitSlots;
        GetNode<Button>("%Start").Pressed += () => StartRequested?.Invoke();
        GetNode<Button>("%Back").Pressed += () => BackRequested?.Invoke();
        GetNode<Button>("%Options").Pressed += () => OptionsRequested?.Invoke();
        GetNode<Button>("%Add").Pressed += AddSlot;
        _characterDraw = new(GetNode<MatchCardDrawDialog>("%CharacterDraw"), _draft);
        foreach (var slot in _draft.Slots)
            AddTile(slot);
        RefreshCharacters();
        FitSlots();
    }

    internal void FocusSlot(int id) => _tiles[id].PickButton.GrabFocus();

    internal void RefreshCharacters()
    {
        foreach (var slot in _draft.Slots)
        {
            _tiles[slot.Id].ShowColours(slot.Colour, colour => _draft.CanUseColour(slot.Id, colour));
            _tiles[slot.Id].ShowCharacter(slot.Character?.Name, CharacterPicker.FindCard(_draft.Setup, slot.Character)?.Image,
                _draft.CanDrawCharacter(slot.Id), _draft.CanRemoveSlot);
        }

        GetNode<Button>("%Add").Visible = _draft.CanAddSlot;
        GetNode<Label>("%Count").Text = $"Gracze  {_draft.Slots.Count} / {_draft.Capacity}";
        GetNode<Button>("%Start").Disabled = !_draft.Ready;
        ShowError(_draft.Ready ? "" : "Wybierz postać dla każdego gracza.");
    }

    internal void ShowError(string message) => GetNode<Label>("%Status").Text = message;

    private void AddSlot()
    {
        var slot = _draft.AddSlot();
        AddTile(slot);
        RefreshCharacters();
        FocusSlot(slot.Id);
    }

    private void RemoveSlot(int id)
    {
        var index = _draft.Slots.ToList().FindIndex(slot => slot.Id == id);
        _draft.RemoveSlot(id);
        var tile = _tiles[id];
        _tiles.Remove(id);
        _slots.RemoveChild(tile);
        tile.QueueFree();
        RefreshCharacters();
        FocusSlot(_draft.Slots[Math.Min(index, _draft.Slots.Count - 1)].Id);
    }

    private void AddTile(PlayerSlot slot)
    {
        var tile = GD.Load<PackedScene>("res://scenes/ui/player_tile.tscn").Instantiate<PlayerTile>();
        _tiles.Add(slot.Id, tile);
        _slots.AddChild(tile);
        tile.EditName(slot.Name);
        tile.NameSubmitted += name =>
        {
            var error = _draft.Rename(slot.Id, name);
            if (error is null)
                tile.EditName(_draft.Slot(slot.Id).Name);
            tile.ShowNameError(error);
        };
        tile.ColourSelected += colour =>
        {
            _draft.SetColour(slot.Id, colour);
            RefreshCharacters();
        };
        tile.PickRequested += () => PickerRequested?.Invoke(slot.Id);
        tile.DrawRequested += () => _characterDraw.Choose(slot.Id, _draft.Slot(slot.Id).Character, character =>
        {
            _draft.SelectCharacter(slot.Id, character);
            RefreshCharacters();
        });
        tile.RemoveRequested += () => RemoveSlot(slot.Id);
    }

    private void FitSlots() => _slots.Columns = _scroll.Size.X >= 820 ? 3 : _scroll.Size.X >= 500 ? 2 : 1;
}
