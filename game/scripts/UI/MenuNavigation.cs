#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed partial class MenuNavigation : Control
{
    private const string CatalogPath = "res://assets/match_catalog.json";

    private readonly Stack<(Control Screen, Control? Focus)> _history = new();
    private Control _current = null!;
    private MainMenu _main = null!;
    private string? _catalogJson;
    private NewGameDraft? _draft;
    private LocalMatchCatalog? _catalog;

    public override void _Ready()
    {
        MatchInput.Apply(new MatchPreferences());
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _main = Load<MainMenu>("main_menu");
        _main.NewGameRequested += OpenNewGame;
        _main.OptionsRequested += OpenOptions;
        _main.ExitRequested += QuitGame;
        _current = _main;
        AddChild(_main);
        _main.FocusNewGame();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (_history.Count == 0 || _current is MatchScreen || !input.IsActionPressed("ui_cancel", allowEcho: false, exactMatch: true))
            return;

        GetViewport().SetInputAsHandled();
        Back();
    }

    private void OpenNewGame()
    {
        try
        {
            using var file = Godot.FileAccess.Open(CatalogPath, Godot.FileAccess.ModeFlags.Read);
            if (file is null)
                throw new IOException($"Nie można odczytać opublikowanego katalogu: {Godot.FileAccess.GetOpenError()}.");

            var json = file.GetAsText();
            if (_draft is null || json != _catalogJson)
            {
                var catalog = LocalMatchCatalog.Read(json);
                _draft = catalog.CreateDraft();
                _catalog = catalog;
                _catalogJson = json;
            }
        }
        catch (Exception error) when (error is ArgumentException or JsonException or IOException)
        {
            _main.ShowError(error.Message);
            return;
        }

        _main.ShowError("");
        var setup = Load<NewGameScreen>("new_game");
        setup.Initialize(_draft);
        setup.StartRequested += () => StartMatch(setup);
        setup.BackRequested += Back;
        setup.OptionsRequested += OpenOptions;
        setup.PickerRequested += id => OpenPicker(setup, id);
        Push(setup);
        setup.FocusSlot(_draft.Slots[0].Id);
    }

    private void StartMatch(NewGameScreen setup)
    {
        if (_draft is not { Ready: true } draft || _catalog is null || _catalogJson is null)
            return;
        try
        {
            var match = _catalog.CreateMatch(draft);
            if (match.BoardDefinitions.Count == 0)
                throw new ArgumentException("Opublikuj katalog z geometrią planszy w edytorze.");
            var screen = Load<MatchScreen>("local_match");
            screen.Initialize(new LocalMatchSession(match, draft.Slots.Select(slot => slot.Colour).ToArray(), _catalogJson));
            screen.LeaveRequested += () =>
            {
                while (_history.Count > 0)
                    Back();
            };
            Push(screen);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException)
        {
            setup.ShowError(error.Message);
        }
    }

    private void OpenPicker(NewGameScreen setup, int id)
    {
        var draft = _draft!;
        var picker = Load<CharacterPicker>("character_picker");
        picker.Initialize(draft, id);
        picker.CancelRequested += Back;
        picker.CharacterConfirmed += character =>
        {
            draft.SelectCharacter(id, character);
            setup.RefreshCharacters();
            Back();
        };
        Push(picker);
        picker.FocusCharacter();
    }

    private void OpenOptions()
    {
        var options = Load<OptionsScreen>("options");
        options.BackRequested += Back;
        Push(options);
        options.Open();
    }

    private void Push(Control screen)
    {
        _history.Push((_current, GetViewport().GuiGetFocusOwner()));
        _current.Hide();
        _current = screen;
        AddChild(screen);
    }

    private void Back()
    {
        var (previous, focus) = _history.Pop();
        RemoveChild(_current);
        _current.QueueFree();
        _current = previous;
        previous.Show();
        if (GodotObject.IsInstanceValid(focus) && focus!.IsVisibleInTree())
            focus.GrabFocus();
    }

    private void QuitGame()
    {
        GetNode<DisplaySettingsService>("/root/DisplaySettings").StoreWindowGeometry();
        GetTree().Quit();
    }

    private static T Load<T>(string name) where T : Control =>
        GD.Load<PackedScene>($"res://scenes/{name}.tscn").Instantiate<T>();
}
