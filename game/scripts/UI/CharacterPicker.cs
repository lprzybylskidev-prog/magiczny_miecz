#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

public partial class CharacterPicker : Control
{
    private NewGameDraft _draft = null!;
    private int _slotId;
    private LocalPlayer? _highlighted;
    private Button _confirm = null!;
    private Button _draw = null!;
    private DraftCharacterDraw _characterDraw = null!;
    private readonly Dictionary<LocalPlayer, Button> _buttons = new();

    internal event Action<LocalPlayer>? CharacterConfirmed;
    public event Action? CancelRequested;

    internal void Initialize(NewGameDraft draft, int slotId)
    {
        _draft = draft;
        _slotId = slotId;
    }

    public override void _Ready()
    {
        var slot = _draft.Slot(_slotId);
        GetNode<Label>("%PlayerName").Text = slot.Name;
        GetNode<Button>("%Cancel").Pressed += () => CancelRequested?.Invoke();
        _confirm = GetNode<Button>("%Confirm");
        _confirm.Pressed += () =>
        {
            if (_highlighted is { } character && _draft.IsAvailable(_slotId, character))
                CharacterConfirmed?.Invoke(character);
        };
        _characterDraw = new(GetNode<MatchCardDrawDialog>("%CharacterDraw"), _draft);
        _draw = GetNode<Button>("%Draw");
        _draw.Pressed += () => _characterDraw.Choose(_slotId, _highlighted, Highlight);

        var list = GetNode<VBoxContainer>("%Characters");
        var group = new ButtonGroup();
        foreach (var character in _draft.Characters)
        {
            var assigned = _draft.AssignedSlot(character);
            var occupied = assigned is not null && assigned.Id != _slotId;
            var caption = occupied ? $"{character.Name} · {assigned!.Name}" : character.Name;
            var button = new Button
            {
                Text = caption,
                TooltipText = caption,
                ToggleMode = true,
                ButtonGroup = group,
                ThemeTypeVariation = occupied ? "OccupiedCharacter" : "CharacterChoice",
                Alignment = HorizontalAlignment.Left,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            list.AddChild(button);
            button.Pressed += () => Highlight(character);
            _buttons.Add(character, button);
        }

        Highlight(slot.Character);
    }

    internal void FocusCharacter() =>
        (_highlighted is not null ? _buttons[_highlighted] : _buttons.Values.First()).GrabFocus();

    private void Highlight(LocalPlayer? character)
    {
        _highlighted = character;
        var detail = GetNode<VBoxContainer>("%Detail");
        detail.Visible = character is not null;
        GetNode<Label>("%Hint").Visible = character is null;
        _confirm.Disabled = character is null || !_draft.IsAvailable(_slotId, character);
        _draw.Disabled = !_draft.CanDrawCharacter(_slotId);
        if (character is null)
            return;

        var button = _buttons[character];
        button.ButtonPressed = true;
        GetNode<ScrollContainer>("%ListScroll").EnsureControlVisible(button);
        GetNode<ScrollContainer>("%DetailScroll").ScrollVertical = 0;
        var card = FindCard(_draft.Setup, character);
        GetNode<CardPreview>("%Card").SetImage(card?.Image);
        SetDetail("%CharacterName", character.Name);
        var assigned = _draft.AssignedSlot(character);
        SetDetail("%Availability", assigned is not null && assigned.Id != _slotId ? $"Gracz: {assigned.Name}" : "");
        SetDetail("%Stats", _draft.Setup.Stats is { } stats ? string.Join("  ·  ", stats.Select(stat =>
            $"{stat.Name} {character.InitialStats?.GetValueOrDefault(stat.Id, stat.Initial) ?? stat.Initial}")) : "");
        SetDetail("%StartSpace", $"Pole startowe: {_draft.Setup.Spaces.First(space => space.Id == character.StartSpace).Name}");
        var alignment = character.Alignment switch { "good" => "dobra", "evil" => "zła", _ => "chaotyczna" };
        SetDetail("%Alignment", $"Natura: {alignment}");
        SetDetail("%Spells", character.StartingSpells > 0 ? $"Zaklęcia na start: {character.StartingSpells}" : "");
        SetDetail("%Equipment", character.InitialCards is { Count: > 0 } items
            ? $"Wyposażenie: {string.Join(", ", items.Select(id => _draft.Setup.Cards?.FirstOrDefault(item => item.Id == id)?.Name ?? id))}"
            : "");
        SetDetail("%Description", card?.Description ?? "");
    }

    private void SetDetail(string node, string text)
    {
        var label = GetNode<Label>(node);
        label.Text = text;
        label.Visible = !string.IsNullOrWhiteSpace(text);
    }

    internal static CardSetup? FindCard(MatchSetup setup, LocalPlayer? character) =>
        setup.Cards?.FirstOrDefault(card => card.Id == character?.CharacterCard);
}
