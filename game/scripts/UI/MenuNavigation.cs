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
    private MatchSaveStore _store = null!;

    public override void _Ready()
    {
        MatchInput.Apply(new MatchPreferences());
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _store = new MatchSaveStore(ProjectSettings.GlobalizePath("user://saves"));
        _main = Load<MainMenu>("main_menu");
        _main.NewGameRequested += OpenNewGame;
        _main.ContinueRequested += ContinueGame;
        _main.LoadRequested += OpenSavedGames;
        _main.OptionsRequested += OpenOptions;
        _main.ExitRequested += QuitGame;
        _current = _main;
        AddChild(_main);
        _main.FocusNewGame();
        UpdateContinue();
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
            RefreshCatalog();
            _draft ??= _catalog!.CreateDraft();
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
            var settings = new MatchPreferences();
            var match = _catalog.CreateMatch(draft, settings.Development && settings.Intercept);
            if (match.BoardDefinitions.Count == 0)
                throw new ArgumentException("Opublikuj katalog z geometrią planszy w edytorze.");
            OpenMatch(new LocalMatchSession(match, draft.Slots.Select(slot => slot.Colour).ToArray(), _catalogJson, _catalog, TechnicalMatchSettings.HistoryBudget()));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException)
        {
            setup.ShowError(error.Message);
        }
    }

    private void RefreshCatalog()
    {
        using var file = Godot.FileAccess.Open(CatalogPath, Godot.FileAccess.ModeFlags.Read);
        if (file is null)
            throw new IOException($"Nie można odczytać opublikowanego katalogu: {Godot.FileAccess.GetOpenError()}.");
        var json = file.GetAsText();
        if (json == _catalogJson)
            return;
        var catalog = LocalMatchCatalog.Read(json);
        _draft = null;
        _catalogJson = json;
        _catalog = catalog;
    }

    private LocalMatchSession RestoreSave(Guid id)
    {
        var save = _store.Read(id);
        var match = _catalog!.Restore(save.Snapshot);
        if (match.BoardDefinitions.Count == 0 || match.Round != save.Info.Round ||
            match.UsedDevelopment != save.Info.UsedDevelopment)
            throw new InvalidDataException("Metadane i stan rozgrywki są niespójne.");
        return new LocalMatchSession(match, save.Info.Colours, _catalogJson!, _catalog, TechnicalMatchSettings.HistoryBudget(), save.Info);
    }

    private LocalMatchSession? RestoreLatestCompatibleSave()
    {
        RefreshCatalog();
        foreach (var row in _store.List())
        {
            if (row.Info?.Publication != _catalog!.Publication)
                continue;
            try
            {
                return RestoreSave(row.Id);
            }
            catch (Exception error) when (MatchSaveStore.IsStorageError(error))
            {
                continue;
            }
        }
        return null;
    }

    private void UpdateContinue()
    {
        try
        {
            _main.AllowContinue(RestoreLatestCompatibleSave() is not null);
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            _main.AllowContinue(false);
        }
    }

    private void ContinueGame()
    {
        try
        {
            if (RestoreLatestCompatibleSave() is not { } session)
            {
                _main.AllowContinue(false);
                _main.ShowError("Brak poprawnego zapisu zgodnego z aktualnym katalogiem.");
                return;
            }
            OpenMatch(session);
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            _main.ShowError(error.Message);
        }
    }

    private void OpenSavedGames()
    {
        string? publication = null;
        try
        {
            RefreshCatalog();
            publication = _catalog!.Publication;
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            _main.ShowError(error.Message);
        }
        var screen = Load<SavedGamesScreen>("saved_games");
        screen.Initialize(_store, publication);
        screen.BackRequested += Back;
        screen.LoadRequested += LoadGame;
        Push(screen);
    }

    private void LoadGame(Guid id)
    {
        try
        {
            RefreshCatalog();
            var session = RestoreSave(id);
            OpenMatch(session, replace: _current is MatchScreen);
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            switch (_current)
            {
                case MatchScreen match: match.ShowLoadError(error.Message); break;
                case SavedGamesScreen saves: saves.ShowError(error.Message); break;
                default: _main.ShowError(error.Message); break;
            }
        }
    }

    private void OpenMatch(LocalMatchSession session, bool replace = false)
    {
        var screen = Load<MatchScreen>("local_match");
        screen.Initialize(session, _store);
        screen.LoadRequested += LoadGame;
        screen.LeaveRequested += () =>
        {
            while (_history.Count > 0)
                Back();
        };
        if (!replace)
        {
            Push(screen);
            return;
        }
        var old = _current;
        _current = screen;
        RemoveChild(old);
        old.QueueFree();
        AddChild(screen);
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
        if (ReferenceEquals(previous, _main))
            UpdateContinue();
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
