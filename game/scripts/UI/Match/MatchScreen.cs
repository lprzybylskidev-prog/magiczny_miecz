#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed partial class MatchScreen : Control
{
    private const float StackPanelWidth = 300;
    private LocalMatchSession _session = null!;
    private MatchBoard _board = null!;
    private MatchSidePanels _panels = null!;
    private MatchDetailsPanel _details = null!;
    private ConfirmationModal _confirm = null!;
    private MatchMoveDialog _moveDialog = null!;
    private MatchPlayerEditDialog _playerEditor = null!;
    private Action<IReadOnlyList<int>?>? _developmentSelection;
    private MatchCardDrawDialog _drawDialog = null!;
    private MatchRollDialog _rollDialog = null!;
    private MatchSaveDialog _saveDialog = null!;
    private MatchSaveStore _saveStore = null!;
    private Action? _confirmAction;
    private Action? _confirmCancel;
    private bool _saveAndLeave;
    private MatchEvent? _historyEntry;
    private MatchEvent? _historicalSave;
    private long _autoSaveCursor;
    private double _saveToastTime;
    private readonly MatchPreferences _settings = new();
    private MatchSelection? _selection;
    private MatchAction? _pending;
    private int? _inventory;
    private string? _stack;
    private string? _category;
    private bool _dockedInventory;
    private bool _follow;
    private bool _followDetails = true;
    private bool _menu;
    private bool _handoff;
    private int _lastViewer = -1;
    private MatchNotices _notices = null!;
    private Control? _beforeMenu;
    private PanelContainer _preview = null!;
    private PanelContainer _stackPanel = null!;
    private MatchPlayback _playback = null!;
    private VBoxContainer _stackContents = null!;
    private Button? _stackClose;
    private ScrollContainer? _stackScroll;
    private VBoxContainer? _stackRows;
    private string? _renderedStack;
    private IReadOnlyList<MatchCardFace> _renderedStackCards = [];
    private float AnimationSpeed => new[] { 1f, 2f, 4f, 0f }[Node<OptionButton>("Speed").Selected];

    public event Action? LeaveRequested;
    public event Action<Guid>? LoadRequested;

    public void Initialize(LocalMatchSession session, MatchSaveStore store)
    {
        _session = session;
        _saveStore = store;
        _autoSaveCursor = session.CompletedTurns;
    }

    public void ShowLoadError(string message) => ShowSaveError(message);

    public override void _Ready()
    {
        _board = Node<MatchBoard>("MatchBoard");
        _panels = new(this, _session);
        _notices = new(Node<Label>("Notice"));
        _details = new(Node<HBoxContainer>("Details"), _session, _board, id => CenterOn(id, true),
            AddDevelopmentCard, RemoveDevelopmentCard, field => _moveDialog.Present(field, _session));
        _moveDialog = Node<MatchMoveDialog>("MoveDialog");
        _moveDialog.Moved += field => Callable.From(() =>
        {
            Refresh();
            if (_session.View is not null)
            {
                CenterOn(field, true);
                RenderContext();
            }
        }).CallDeferred();
        _panels.AddCard += AddDevelopmentCard;
        _playerEditor = Node<MatchPlayerEditDialog>("PlayerEditor");
        _panels.EditPlayer += player =>
        {
            if (CanBrowse && _session.CanEditDevelopmentPlayer(player) && _session.View is { } view)
                _playerEditor.Present(player, view.Players[player].State, _session.DevelopmentStats(player), _session.DevelopmentStatuses(player));
        };
        _playerEditor.Apply += (player, stats, alignment, statuses) =>
        {
            if (!_session.EditDevelopmentPlayer(player, stats, alignment, statuses))
            {
                _playerEditor.ShowInvalid();
                return;
            }
            _playerEditor.Hide();
            Refresh();
            _panels.FocusPlayer(player);
        };
        _panels.Select += Select;
        var historyMenu = Node<PopupMenu>("HistoryMenu");
        historyMenu.AddItem("Przywróć stan rozgrywki", 0);
        historyMenu.AddItem("Zapisz historyczny stan", 1);
        _panels.HistoryContext += (entry, point) =>
        {
            if (!CanBrowse || !_session.HasCheckpoint(entry))
                return;
            _historyEntry = entry;
            historyMenu.Position = (Vector2I)GetViewport().GetScreenTransform().BasisXform(point);
            historyMenu.Popup();
            historyMenu.SetFocusedItem(0);
        };
        historyMenu.IdPressed += id =>
        {
            if (_historyEntry is not { } entry || !_session.HasCheckpoint(entry))
                return;
            _historyEntry = null;
            if (id == 0)
                Rewind(entry);
            else
                OpenSaveDialog(leave: false, entry);
        };
        _panels.Choose += Choose;
        _panels.Confirm += action =>
        {
            if (CanBrowse && ReferenceEquals(_pending, action))
                Submit(action);
        };
        _panels.CategorySelected += category =>
        {
            _category = category;
            if (_selection is { Kind: SelectedKind.Inventory or SelectedKind.Hand })
                ClearSelection();
        };
        _panels.Plan += offer =>
        {
            var actionFocused = _panels.ActionHasFocus();
            if (CanBrowse && _session.Plan(offer))
            {
                Refresh();
                if (actionFocused && !_panels.FocusLastPlan())
                    _panels.FocusFirstAction();
            }
        };
        _panels.CancelPlan += id =>
        {
            if (CanBrowse)
            {
                var planFocused = _panels.PlanHasFocus();
                _session.CancelPlan(id);
                Refresh();
                if (planFocused && !_panels.FocusLastPlan() && !_panels.FocusFirstAction())
                    Node<Button>("PlansToggle").GrabFocus();
            }
        };
        _panels.ToggleInventory += player =>
        {
            _inventory = null;
            _category = null;
            _selection = MatchSelection.Character(player);
            _pending = null;
            RenderContext();
            _panels.FocusPlayer(player);
        };
        _panels.Preview += card =>
        {
            if (card is null)
                HidePreview();
            else if (CanBrowse)
                ShowPreview(card.Name, card.Image);
        };

        _follow = _settings.Follow;
        _board.ManualCamera += () => _follow = false;
        _board.CenterPlayer += CenterViewer;
        _board.Follow += Follow;
        _board.RingRequested += Ring;
        _board.Selected += FieldSelected;
        _board.StackOpened += OpenStack;
        _board.PawnSelected += (player, center) => Select(MatchSelection.Character(player), center);
        _board.Hovered += field =>
        {
            if (CanBrowse && field is { } id)
                ShowFieldPreview(_session.Fields[id]);
            else
                HidePreview();
        };
        Node<Button>("Fit").Pressed += _board.Fit;
        Node<Button>("Follow").Pressed += Follow;
        Node<Button>("CenterPlayer").Pressed += CenterViewer;
        Node<Button>("ZoomIn").Pressed += () => _board.Zoom(1.2f);
        Node<Button>("ZoomOut").Pressed += () => _board.Zoom(1 / 1.2f);
        Node<OptionButton>("RingList").ItemSelected += index => Ring((int)index - 1);
        var speed = Node<OptionButton>("Speed");
        foreach (var text in new[] { "×1", "×2", "×4", "Natychmiast" })
            speed.AddItem(text);
        speed.Select(_settings.Animation);
        _notices.SetSpeed(AnimationSpeed);
        speed.ItemSelected += index =>
        {
            _settings.Save("animation", (int)index);
            _notices.SetSpeed(AnimationSpeed);
            _playback.SetSpeed(AnimationSpeed);
            if (_session.View is { } view)
                _playback.Present(view, []);
            RenderBoard();
        };

        foreach (var name in new[] { "Players", "History", "Actions", "Plans", "Decks", "Details" })
            Node<Button>($"{name}Toggle").Pressed += () =>
            {
                _settings.Save(name, !_settings.Open(name));
                UpdatePanelVisibility();
            };

        _preview = FloatingPanel(0, 12, 40, Control.MouseFilterEnum.Ignore);
        _stackPanel = FloatingPanel(StackPanelWidth, 14, 56, Control.MouseFilterEnum.Stop);
        _stackContents = new VBoxContainer();
        _stackPanel.AddChild(_stackContents);
        _playback = new MatchPlayback();
        _board.AddChild(_playback);
        _playback.Attach(_board, _session);
        _playback.ChoiceRequested += Choose;
        _playback.SetSpeed(AnimationSpeed);
        _confirm = Node<ConfirmationModal>("ConfirmLeave");
        _confirm.Confirmed += () =>
        {
            var action = _confirmAction;
            _confirmAction = null;
            _confirmCancel = null;
            _confirm.Dismiss();
            action?.Invoke();
        };
        _confirm.Canceled += () =>
        {
            var cancel = _confirmCancel;
            _confirmAction = null;
            _confirmCancel = null;
            _confirm.Dismiss();
            if (cancel is not null)
                cancel();
            else
                ReopenRandomDialog();
        };
        Node<AcceptDialog>("SaveAlert").Confirmed += ReopenRandomDialog;
        Node<AcceptDialog>("SaveAlert").Canceled += ReopenRandomDialog;
        _saveDialog = Node<MatchSaveDialog>("SaveDialog");
        _saveDialog.SaveRequested += SaveNamed;
        _saveDialog.Canceled += ReopenRandomDialog;
        _rollDialog = Node<MatchRollDialog>("RollDialog");
        _rollDialog.Result += results =>
        {
            _session.ResolveRoll(results);
            Callable.From(Refresh).CallDeferred();
        };
        _rollDialog.SaveRequested += () =>
        {
            _rollDialog.Hide();
            OpenSaveDialog(leave: false);
        };
        _rollDialog.MenuRequested += () => OpenMenuFrom(_rollDialog);
        _drawDialog = Node<MatchCardDrawDialog>("CardDrawDialog");
        _drawDialog.Result += cards =>
        {
            if (_developmentSelection is { } complete)
            {
                _developmentSelection = null;
                complete(cards);
                return;
            }
            _session.ResolveDraw(cards);
            Callable.From(Refresh).CallDeferred();
        };
        _drawDialog.SaveRequested += () =>
        {
            _drawDialog.Hide();
            OpenSaveDialog(leave: false);
        };
        _drawDialog.MenuRequested += () => OpenMenuFrom(_drawDialog);
        _rollDialog.WindowInput += input => HandleRandomDialogShortcuts(_rollDialog, input);
        _drawDialog.WindowInput += input => HandleRandomDialogShortcuts(_drawDialog, input);
        Node<Button>("Menu").Pressed += ToggleMenu;
        var development = Node<Button>("Development");
        development.SetPressedNoSignal(_settings.Development);
        development.Toggled += active =>
        {
            _settings.Save("development", active);
            ApplyDevelopmentPreferences();
        };
        var developmentOptions = Node<MenuButton>("DevelopmentOptions").GetPopup();
        developmentOptions.AddCheckItem("Ujawnij informacje", 0);
        developmentOptions.AddCheckItem("Pomiń zasłonę przekazania", 1);
        developmentOptions.AddCheckItem("Przechwytuj losowania", 2);
        developmentOptions.IdPressed += id =>
        {
            var key = id switch { 0 => "development_reveal", 1 => "development_skip_handoff", _ => "development_intercept" };
            _settings.Save(key, !_settings.Read(key, id == 2).AsBool());
            ApplyDevelopmentPreferences();
            Node<MenuButton>("DevelopmentOptions").GrabFocus();
        };
        Resized += () =>
        {
            UpdateResponsiveLayout();
            var dock = Size.X >= 1040;
            if (_dockedInventory != dock)
            {
                _dockedInventory = dock;
                RenderContext();
            }
        };
        _dockedInventory = Size.X >= 1040;
        UpdateResponsiveLayout();
        ApplyDevelopmentPreferences();
    }

    private void ApplyDevelopmentPreferences()
    {
        var active = Node<Button>("Development").ButtonPressed;
        Node<Label>("DevelopmentStatus").Visible = active;
        var options = Node<MenuButton>("DevelopmentOptions");
        options.Visible = active;
        options.GetPopup().SetItemChecked(0, _settings.Reveal);
        options.GetPopup().SetItemChecked(1, _settings.SkipHandoff);
        options.GetPopup().SetItemChecked(2, _settings.Intercept);
        _session.ConfigureDevelopment(active, _settings.Reveal, _settings.SkipHandoff, _settings.Intercept);
        _notices.Clear();
        Refresh();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input.IsActionPressed(MatchInput.QuickSave, allowEcho: false, exactMatch: true) &&
            !_confirm.Visible && !_saveDialog.Visible)
        {
            GetViewport().SetInputAsHandled();
            Save(_session.MatchId, "Szybki zapis", SaveKind.Quick);
            return;
        }
        if (input.IsActionPressed(MatchInput.QuickLoad, allowEcho: false, exactMatch: true) &&
            !_confirm.Visible && !_saveDialog.Visible)
        {
            GetViewport().SetInputAsHandled();
            QuickLoad();
            return;
        }
        if (!input.IsActionPressed(MatchInput.Menu, allowEcho: false, exactMatch: true))
            return;
        GetViewport().SetInputAsHandled();
        if (_confirm.Visible || _session.View?.Winner is not null)
            return;
        ToggleMenu();
    }

    public override void _Process(double delta)
    {
        if (_saveToastTime > 0)
        {
            _saveToastTime -= delta;
            if (_saveToastTime <= 0)
                HideSaveToast();
        }
        if (CanBrowse)
            _notices.Advance(delta);
        if (_stackPanel is { Visible: true } && _stack is { } field && _board.StackPosition(field) is { } point)
        {
            FitStackPanel();
            var limits = (_board.Size - _stackPanel.Size).Max(Vector2.Zero);
            _stackPanel.Position = (point + new Vector2(12, -12)).Clamp(Vector2.Zero, limits);
        }
        if (_preview is { Visible: true })
        {
            var pointUnderCursor = _board.GetLocalMousePosition();
            var x = pointUnderCursor.X > _board.Size.X / 2 ? 8 : Math.Max(8, _board.Size.X - _preview.Size.X - 8);
            _preview.Position = new Vector2(x, 8);
        }
    }

    private void FitStackPanel()
    {
        if (_stackScroll is not { } scroll)
            return;
        var header = _stackContents.GetChild<Control>(0);
        var chrome = _stackPanel.GetThemeStylebox("panel").GetMinimumSize().Y +
            header.GetCombinedMinimumSize().Y + _stackContents.GetThemeConstant("separation");
        var height = Math.Clamp(_board.Size.Y - chrome, 0, Math.Min(_renderedStackCards.Count * 34, 134));
        var width = Math.Min(StackPanelWidth, _board.Size.X);
        if (scroll.CustomMinimumSize.Y != height || _stackPanel.CustomMinimumSize.X != width)
        {
            scroll.CustomMinimumSize = new Vector2(0, height);
            _stackPanel.CustomMinimumSize = new Vector2(width, 0);
            _stackPanel.ResetSize();
        }
    }

    private void UpdateResponsiveLayout()
    {
        var compact = Size.Y < 500 || Size.X < 760;
        GetNode<Control>("Layout/Body/Left").CustomMinimumSize = new Vector2(Math.Clamp(Size.X * 0.16f, 144, 208), 0);
        GetNode<Control>("Layout/Body/Right").CustomMinimumSize = new Vector2(Math.Clamp(Size.X * 0.18f, 152, 232), 0);
        Node<ScrollContainer>("DetailsScroll").CustomMinimumSize = new Vector2(0, compact ? 72 : 110);
        foreach (var control in new[] { "Fit", "Follow", "CenterPlayer", "ZoomIn", "ZoomOut", "RingList", "Speed" })
        {
            var button = Node<Control>(control);
            if (compact)
                button.AddThemeFontSizeOverride("font_size", 14);
            else
                button.RemoveThemeFontSizeOverride("font_size");
        }
    }

    private bool CanBrowse => !_handoff && !_menu && _session.View is { Winner: null };

    private void Refresh()
    {
        AutoSave();
        HidePreview();
        _pending = null;
        if (_session.View is not { } view)
        {
            _handoff = true;
            _lastViewer = -1;
            _selection = null;
            _inventory = null;
            _category = null;
            _stack = null;
            ClearStackPanel();
            _board.ClearPerspective();
            _playback.Clear();
            _notices.Clear();
            foreach (var name in new[] { "Players", "History", "Actions", "Plans", "Decks", "Details", "Inventory" })
                MatchControls.Clear(Node<Container>(name));
            GetNode<Control>("Layout").Hide();
            var panel = ShowOverlay();
            if (_session.Starting)
            {
                MatchControls.Text(panel, "Przygotowanie partii", "ScreenTitle");
                UpdateRollDialog();
                return;
            }
            MatchControls.Text(panel, _session.NextPlayer, "ScreenTitle");
            MatchControls.Text(panel, _session.NextCharacter);
            MatchControls.Button(panel, "Gotowy", () =>
            {
                _session.Ready();
                Refresh();
            }).GrabFocus();
            MatchControls.Button(panel, "Menu", ToggleMenu);
            return;
        }

        _handoff = false;
        HideOverlay();
        GetNode<Control>("Layout").Show();
        if (view.Winner is { } winner)
        {
            _notices.Clear();
            ShowResult(view, winner);
            return;
        }

        var newViewer = _lastViewer != view.Viewer;
        _lastViewer = view.Viewer;
        var newTurn = _session.Updates.Any(entry => entry.Kind == MatchEventKind.TurnStarted);
        if (newTurn && view.Viewer == view.Active)
        {
            _follow = _settings.Follow;
            _followDetails = true;
            _selection = null;
        }

        if (_board.BoardId is null && _session.Boards.FirstOrDefault() is { } first)
            _board.Open(first, _session.Fields.Values);
        if (_follow && (newViewer || newTurn || _session.Updates.Any(entry => entry.Kind == MatchEventKind.Moved)))
            CenterOn(view.Players[view.Active].State.SpaceId, false);

        if (_selection is { } selection)
        {
            _selection = CurrentSelection(view, selection) ??
                (_inventory is { } player ? MatchSelection.Character(player) : null);
        }

        var active = view.Players[view.Active].State.Name;
        var waiting = view.Controller != view.Active || view.Decision is not null
            ? $" · decyzja: {view.Players[view.Controller].State.Name}" : "";
        var status = Node<Label>("Status");
        status.Text = $"Runda {view.Round} · {active} · {MatchControls.Phase(view.Phase)}{waiting}";
        status.TooltipText = status.Text;

        RenderTabs(view);
        RenderContext(afterAction: true);
        _panels.Decks(view);
        _panels.History(_session.History, view);
        UpdatePanelVisibility();
        PresentEvents(view);
        UpdateRollDialog();
        if (newViewer && !_rollDialog.Visible && !_drawDialog.Visible)
            _board.GrabFocus();
    }

    private void AddDevelopmentCard(DevelopmentCardTarget target, bool copy)
    {
        if (!CanBrowse)
            return;
        var options = _session.DevelopmentCards(target, copy);
        if (options.Count == 0)
        {
            ShowSaveError("Brak kart dostępnych dla tego miejsca.");
            return;
        }
        _developmentSelection = selected =>
        {
            if (selected is not [var index])
                return;
            if (options[index].Id is { } card && _session.AddDevelopmentCard(target, card, copy))
                Refresh();
            else
                ShowSaveError("Nie udało się dodać wybranej karty.");
        };
        _drawDialog.Present(new("", target.Player ?? 0, target.Field, 1),
            options.Select((card, index) => new CardDrawOption(index, card, false)).ToArray(),
            target.Player is { } player ? _session.PlayerName(player) : _session.RecordName(target.Field!),
            copy ? "Utwórz kopię" : "Pobierz z talii", edit: true);
    }

    private void RemoveDevelopmentCard(MatchSelection selection)
    {
        if (!CanBrowse || selection.Instance is not { } instance)
            return;
        var target = selection.Kind == SelectedKind.StackCard ? new DevelopmentCardTarget(Field: selection.Id) :
            new DevelopmentCardTarget(Player: selection.Player);
        if (_session.RemoveDevelopmentCard(target, instance, selection.Kind == SelectedKind.Hand))
            Refresh();
        else
            ShowSaveError("Nie udało się usunąć tej karty.");
    }

    private void ReopenRandomDialog() => Callable.From(UpdateRollDialog).CallDeferred();

    private void UpdateRollDialog()
    {
        if (_menu)
            return;
        if (_session.PendingRoll is { } request && _session.View is not null)
            _rollDialog.Present(request, _session.PlayerName(request.Player),
                request.Source is { } source ? _session.RecordName(source) : "");
        else
            _rollDialog.Reset();
        if (_session.PendingDraw is { } draw && (_session.View is not null || _session.Starting))
            _drawDialog.Present(draw, _session.DrawOptions,
                draw.Operation == CardSelectionOperation.FirstPlayer ? "Kolejność rozpoczęcia partii" : _session.PlayerName(draw.Player),
                draw.Source is { } sourceId ? _session.RecordName(sourceId) : _session.RecordName(draw.Deck));
        else
            _drawDialog.Reset();
    }

    private void RenderTabs(MatchPerspective view)
    {
        var list = Node<HBoxContainer>("BoardTabs");
        if (list.GetChildCount() == 0)
            foreach (var board in _session.Boards)
            {
                var tab = MatchControls.Button(list, board.Name, () => OpenBoardTab(board));
                tab.CustomMinimumSize = new Vector2(110, 0);
                tab.ToggleMode = true;
            }

        foreach (var (board, index) in _session.Boards.Select((board, index) => (board, index)))
        {
            var active = _session.Fields[view.Players[view.Active].State.SpaceId].Board == board.Id;
            var count = view.Players.Count(player => _session.Fields[player.State.SpaceId].Board == board.Id);
            var tab = list.GetChild<Button>(index);
            tab.Text = $"{(active ? "▶ " : "")}{board.Name} · {count}";
            tab.TooltipText = tab.Text;
            tab.SetPressedNoSignal(_board.BoardId == board.Id);
        }

        var rings = Node<OptionButton>("RingList");
        rings.Clear();
        rings.AddItem("Kręgi");
        if (_session.Boards.FirstOrDefault(board => board.Id == _board.BoardId) is { } visible)
            foreach (var area in visible.Rings)
                rings.AddItem(_session.Fields.Values.First(field => field.Board == visible.Id && field.Area == area).AreaName ?? area);
        rings.Visible = rings.ItemCount > 1;
    }

    private void OpenBoardTab(BoardSetup board)
    {
        if (!CanBrowse || _session.View is not { } view)
            return;
        _follow = false;
        _board.Open(board, _session.Fields.Values, restoreManualView: true);
        _stack = null;
        RenderTabs(view);
        RenderContext();
    }

    private void RenderContext(bool afterAction = false)
    {
        if (_session.View is not { } view)
            return;
        _panels.Players(view, _inventory, _category, _selection,
            afterAction ? _session.Updates : [], AnimationSpeed, _dockedInventory, afterAction);
        _panels.Actions(view, _selection, _pending);
        _panels.Plans(view, _selection);
        var automatic = _followDetails ? view.Encounter ??
            _session.Updates.LastOrDefault(entry => entry.Kind is MatchEventKind.DrewCards or MatchEventKind.Played)?
                .Cards?.FirstOrDefault() : null;
        _details.Render(view, _selection, _selection is { } selected ? CardAt(view, selected) : automatic);
        RenderStack(view);
        RenderBoard(afterAction);
        UpdatePanelVisibility();
        _panels.RestorePlayerPanelFocus();
    }

    private void RenderBoard(bool afterAction = false)
    {
        if (_session.View is { } view)
            _board.Present(view, _session.Colours, _selection is { Kind: SelectedKind.Field } value ? value.Id : null, AnimationSpeed, afterAction ? _session.Updates : null);
    }

    private void FieldSelected(string? id, bool doubleClick)
    {
        if (!CanBrowse || _session.View is not { } view)
            return;
        if (id is null)
        {
            ClearSelection();
            return;
        }
        if (doubleClick && view.Actions.FirstOrDefault(action => action.Kind == MatchIntent.Move && action.Target?.Field == id) is { } move)
        {
            Submit(move);
            return;
        }
        Select(MatchSelection.Field(id), false);
    }

    private void Select(MatchSelection selection, bool center)
    {
        if (!CanBrowse || _session.View is not { } view || !Exists(view, selection))
            return;
        _followDetails = false;
        _pending = null;
        _selection = selection;
        var opensInventory = selection.Kind == SelectedKind.Player && _inventory != selection.Player;
        if (selection.Kind == SelectedKind.Player)
        {
            if (_inventory != selection.Player)
                _category = null;
            _inventory = selection.Player;
            if (center)
                CenterOn(view.Players[selection.Player].State.SpaceId, true);
        }
        else if (selection.Kind is SelectedKind.Inventory or SelectedKind.Hand)
        {
            _inventory = selection.Player;
            _category = CardAt(view, selection)?.Category ?? "Karty";
        }
        else if (center && selection is { Kind: SelectedKind.Field, Id: { } field })
            CenterOn(field, true);
        var options = view.Actions.Where(action => action.Target is { } target && selection.Matches(target)).ToArray();
        if (options.Length == 1 && options[0].Kind is MatchIntent.Choose or MatchIntent.Move or MatchIntent.Meet)
            _pending = options[0];
        RenderContext();
        if (opensInventory)
            _panels.FocusInventory();
    }

    private void ClearSelection()
    {
        _selection = _inventory is { } player ? MatchSelection.Character(player) : null;
        _pending = null;
        RenderContext();
    }

    private void Choose(MatchAction action)
    {
        if (!CanBrowse)
            return;
        if (action.Target is not null)
        {
            var actionFocused = _panels.ActionHasFocus();
            _pending = action;
            RenderContext();
            if (actionFocused)
                _panels.FocusFirstAction();
            return;
        }
        Submit(action);
    }

    private void Submit(MatchAction action)
    {
        var actionFocused = _panels.ActionHasFocus();
        if (_session.Submit(action))
        {
            Refresh();
            if (actionFocused && CanBrowse && !_panels.FocusFirstAction())
                _board.GrabFocus();
        }
    }

    private void OpenStack(string field)
    {
        if (!CanBrowse)
            return;
        _stack = _stack == field ? null : field;
        if (_selection is { Kind: SelectedKind.StackCard } card && card.Id != _stack)
            ClearSelection();
        else
            RenderStack(_session.View!);
        _stackClose?.GrabFocus();
    }

    private void RenderStack(MatchPerspective view)
    {
        if (_stack is not { } field || !view.Stacks.TryGetValue(field, out var cards))
        {
            ClearStackPanel();
            return;
        }

        if (_renderedStack == field && _renderedStackCards.SequenceEqual(cards) && _stackRows is { } existing)
        {
            for (var index = 0; index < cards.Count; index++)
                existing.GetChild<Button>(index).SetPressedNoSignal(StackCardSelected(field, cards[index], index));
            return;
        }

        ClearStackPanel();
        _stackPanel.ResetSize();
        _stackPanel.Show();
        _renderedStack = field;
        _renderedStackCards = cards;
        var header = new HBoxContainer();
        _stackContents.AddChild(header);
        var title = MatchControls.Text(header, _session.Fields[field].Name, "SectionTitle");
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        title.TooltipText = title.Text;
        title.MouseFilter = MouseFilterEnum.Pass;
        _stackClose = MatchControls.Button(header, "Zamknij stos", () => OpenStack(field));
        _stackClose.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _stackClose.ClipText = false;
        _stackClose.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        _stackScroll = new ScrollContainer
        {
            FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        _stackContents.AddChild(_stackScroll);
        _stackRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stackScroll.AddChild(_stackRows);
        foreach (var (card, index) in cards.Select((card, index) => (card, index)))
        {
            var selection = new MatchSelection(SelectedKind.StackCard, field, index, Card: card.Id, Instance: card.Instance);
            _panels.Card(_stackRows, card, selection, StackCardSelected(field, card, index) ? selection : null);
        }
        FitStackPanel();
    }

    private bool StackCardSelected(string field, MatchCardFace card, int index) =>
        _selection is { Kind: SelectedKind.StackCard } selected && selected.Id == field &&
            (card.Instance is { } instance ? selected.Instance == instance : selected.Instance is null && selected.Index == index);

    private void ClearStackPanel()
    {
        if (GetViewport().GuiGetFocusOwner() is { } focus && _stackPanel.IsAncestorOf(focus) && CanBrowse)
            _board.GrabFocus();
        _stackPanel.Hide();
        MatchControls.Clear(_stackContents);
        _stackClose = null;
        _stackScroll = null;
        _stackRows = null;
        _renderedStack = null;
        _renderedStackCards = [];
    }

    private static MatchCardFace? CardAt(MatchPerspective view, MatchSelection selection)
    {
        var cards = CardsFor(view, selection);
        if (cards is null)
            return null;
        if (selection.Instance is { } instance)
            return cards.FirstOrDefault(card => card.Instance == instance);
        if (selection.Index < 0 || selection.Index >= cards.Count)
            return null;
        var card = cards[selection.Index];
        return (selection.Kind == SelectedKind.StackCard ? selection.Card : selection.Id) == card.Id ? card : null;
    }

    private MatchSelection? CurrentSelection(MatchPerspective view, MatchSelection selection)
    {
        if (selection.Instance is { } instance && CardsFor(view, selection) is { } cards)
        {
            for (var index = 0; index < cards.Count; index++)
                if (cards[index].Instance == instance)
                    return selection with { Index = index };
            return null;
        }
        return Exists(view, selection) ? selection : null;
    }

    private static IReadOnlyList<MatchCardFace>? CardsFor(MatchPerspective view, MatchSelection selection) =>
        selection.Kind switch
        {
            SelectedKind.Inventory => view.Players[selection.Player].Inventory,
            SelectedKind.Hand => view.Players[selection.Player].Hand,
            SelectedKind.StackCard when selection.Id is { } field && view.Stacks.TryGetValue(field, out var stack) => stack,
            _ => null
        };

    private bool Exists(MatchPerspective view, MatchSelection selection) => selection.Kind switch
    {
        SelectedKind.Field => selection.Id is { } id && _session.Fields.ContainsKey(id),
        SelectedKind.Player => selection.Player >= 0 && selection.Player < view.Players.Count,
        SelectedKind.Deck or SelectedKind.Discard => view.Decks.Any(deck => deck.Status.Id == selection.Id),
        _ => CardAt(view, selection) is not null
    };

    private void CenterViewer()
    {
        if (_session.View is { } view)
            CenterOn(view.Players[view.Viewer].State.SpaceId, true);
    }

    private void Follow()
    {
        _follow = true;
        _followDetails = true;
        if (_session.View is { } view)
        {
            _selection = null;
            CenterOn(view.Players[view.Active].State.SpaceId, false);
            RenderContext();
        }
    }

    private void CenterOn(string fieldId, bool manual)
    {
        var field = _session.Fields[fieldId];
        if (_session.Boards.FirstOrDefault(board => board.Id == field.Board) is not { } board)
            return;
        var changed = _board.BoardId != board.Id;
        _board.Open(board, _session.Fields.Values);
        _board.Center(field, manual);
        if (changed && _session.View is { } view)
        {
            _stack = null;
            RenderTabs(view);
        }
    }

    private void Ring(int index)
    {
        if (_session.Boards.FirstOrDefault(board => board.Id == _board.BoardId) is { } current &&
            index >= 0 && index < current.Rings.Count)
            _board.Ring(current.Rings[index]);
    }

    private void ShowFieldPreview(MatchFieldView field) =>
        ShowPreview(field.Name, null, _details.FieldImage(field), -Mathf.DegToRad(field.PreviewRotation));

    private void ShowPreview(string name, string? image, Texture2D? texture = null, float angle = 0)
    {
        MatchControls.Clear(_preview);
        var stack = new VBoxContainer();
        _preview.AddChild(stack);
        var width = Math.Min(206, _board.Size.X * 0.66f);
        var height = Math.Min(224, _board.Size.Y * 0.7f);
        MatchControls.Preview(stack, image, width, height, texture, angle);
        if (name.Length > 0)
            MatchControls.Text(stack, name);
        MatchControls.MakePassive(_preview);
        _preview.ResetSize();
        _preview.Show();
    }

    private void HidePreview()
    {
        _preview.Hide();
        MatchControls.Clear(_preview);
    }

    private void PresentEvents(MatchPerspective view)
    {
        var decision = view.Decision is { } pending ? _session.DecisionText.Prompt(pending) :
            view.Phase == TurnPhase.SpellReaction ? "Rozpatrz reakcję na zaklęcie" :
            view.Actions.Any(action => action.Kind == MatchIntent.Discard) ? "Wybierz zaklęcie do odrzucenia" : "";
        var colour = PlayerColours.At(_session.Colours[view.Controller]);
        _notices.Present(_session.NoticeUpdates, entry => (_panels.EventText(entry, view),
            PlayerColours.At(_session.Colours[entry.Player])), decision, colour);
        _playback.Present(view, _session.Updates);
    }

    private void UpdatePanelVisibility()
    {
        Node<ScrollContainer>("InventoryDock").Visible = _dockedInventory && _inventory.HasValue && _settings.Open("Players");
        foreach (var name in new[] { "Players", "History", "Actions", "Plans", "Decks", "Details" })
        {
            var available = Node<Container>(name).GetChildCount() > 0;
            Node<Button>($"{name}Toggle").Visible = available;
            Node<ScrollContainer>($"{name}Scroll").Visible = available && _settings.Open(name);
        }
    }

    private void OpenMenuFrom(Window dialog)
    {
        dialog.Hide();
        ToggleMenu();
    }

    private void ToggleMenu()
    {
        if (_session.View?.Winner is not null)
            return;
        _menu = !_menu;
        if (!_menu)
        {
            if (_handoff)
            {
                Refresh();
                return;
            }
            HideOverlay();
            GetNode<Control>("Layout").Show();
            if (_session.View is { } view)
                _playback.Present(view, []);
            if (IsInstanceValid(_beforeMenu) && _beforeMenu!.IsVisibleInTree())
                _beforeMenu.GrabFocus();
            ReopenRandomDialog();
            return;
        }

        _beforeMenu = GetViewport().GuiGetFocusOwner();
        HidePreview();
        _playback.Clear();
        ShowMenu();
    }

    private void ShowMenu()
    {
        var panel = ShowOverlay();
        GetNode<Control>("Layout").Hide();
        MatchControls.Text(panel, "Menu rozgrywki", "ScreenTitle");
        MatchControls.Button(panel, "Wróć do gry", ToggleMenu).GrabFocus();
        MatchControls.Button(panel, "Zapisz grę", () => OpenSaveDialog(leave: false));
        MatchControls.Button(panel, "Opuść rozgrywkę", PresentLeave);
    }

    private void Rewind(MatchEvent entry)
    {
        try
        {
            _session.Rewind(entry, _settings.Intercept);
            _autoSaveCursor = _session.CompletedTurns;
            _rollDialog.Reset();
            _drawDialog.Reset();
            _playback.Clear();
            _notices.Clear();
            HideSaveToast();
            _board.ClearPerspective();
            _selection = null;
            _inventory = null;
            _category = null;
            _stack = null;
            _followDetails = true;
            _lastViewer = -1;
            ClearStackPanel();
            if (_session.View is { } restored)
                CenterOn(restored.Players[restored.Active].State.SpaceId, false);
            Refresh();
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            ShowSaveError(error.Message);
        }
    }

    private void AutoSave()
    {
        var turns = _session.CompletedTurns;
        if (turns <= _autoSaveCursor)
            return;
        _autoSaveCursor = turns;
        if (_settings.AutoSave && turns % _settings.AutoSaveInterval == 0)
            Save(Guid.NewGuid(), $"Automatyczny zapis · tura {turns}", SaveKind.Automatic);
    }

    private void HandleRandomDialogShortcuts(Window window, InputEvent input)
    {
        if (_developmentSelection is not null)
            return;
        if (input.IsActionPressed(MatchInput.QuickSave, allowEcho: false, exactMatch: true))
        {
            window.SetInputAsHandled();
            Save(_session.MatchId, "Szybki zapis", SaveKind.Quick);
        }
        else if (input.IsActionPressed(MatchInput.QuickLoad, allowEcho: false, exactMatch: true))
        {
            window.SetInputAsHandled();
            window.Hide();
            Callable.From(QuickLoad).CallDeferred();
        }
    }

    private void QuickLoad()
    {
        try
        {
            _ = _saveStore.Read(_session.MatchId);
            Confirm("Wczytać szybki zapis?", "Bieżący niezapisany postęp zostanie utracony.", "Wczytaj",
                () => LoadRequested?.Invoke(_session.MatchId));
        }
        catch (System.IO.FileNotFoundException)
        {
            ShowSaveError("Ta rozgrywka nie ma szybkiego zapisu.");
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            ShowSaveError(error.Message);
        }
    }

    private void Confirm(string title, string detail, string confirm, Action action, Action? canceled = null)
    {
        _confirmAction = action;
        _confirmCancel = canceled;
        _confirm.Present(title, detail, confirm, "Anuluj");
    }

    private void PresentLeave()
    {
        if (!_session.Dirty)
        {
            LeaveRequested?.Invoke();
            return;
        }
        var panel = ShowOverlay();
        MatchControls.Text(panel, "Opuścić rozgrywkę?", "ScreenTitle");
        MatchControls.Text(panel, "Partia ma niezapisany postęp.");
        MatchControls.Button(panel, "Zapisz i wyjdź", () => OpenSaveDialog(leave: true)).GrabFocus();
        MatchControls.Button(panel, "Wyjdź bez zapisywania", () => LeaveRequested?.Invoke());
        MatchControls.Button(panel, "Anuluj", () =>
        {
            if (_menu)
            {
                ShowMenu();
            }
            else if (_session.View is { Winner: { } winner } view)
                ShowResult(view, winner);
        });
    }

    private void OpenSaveDialog(bool leave, MatchEvent? historical = null)
    {
        _saveAndLeave = leave;
        _historicalSave = historical;
        try
        {
            _saveDialog.Present(historical is not null ? [] : _saveStore.List().Select(entry => entry.Info).OfType<MatchSaveInfo>()
                .Where(info => info.MatchId == _session.MatchId && info.Kind is SaveKind.Manual or SaveKind.Historical).ToArray());
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            ShowSaveError(error.Message);
        }
    }

    private void SaveNamed(Guid? existing, string name)
    {
        if (existing is { } id)
        {
            _saveDialog.Hide();
            Confirm("Nadpisać zapis?", "Zapisany stan zostanie zastąpiony bieżącym.", "Nadpisz",
                () =>
                {
                    _saveDialog.Resume();
                    CompleteNamedSave(id, name);
                }, _saveDialog.Resume);
            return;
        }
        CompleteNamedSave(Guid.NewGuid(), name);
    }

    private void CompleteNamedSave(Guid id, string name)
    {
        if (_historicalSave is { } historical)
        {
            try
            {
                _saveStore.Write(_session.CreateHistoricalSave(historical, name));
            }
            catch (Exception error) when (MatchSaveStore.IsStorageError(error))
            {
                _saveDialog.Report(error.Message);
                return;
            }
        }
        else if (!Save(id, name, SaveKind.Manual))
            return;
        _historicalSave = null;
        _saveDialog.Close();
        if (_saveAndLeave)
            LeaveRequested?.Invoke();
        else
            ReopenRandomDialog();
    }

    private bool Save(Guid id, string name, SaveKind kind)
    {
        try
        {
            _saveStore.Write(_session.CreateSave(id, name, kind),
                kind == SaveKind.Automatic ? _settings.AutoSaveRetention : null);
            _session.MarkSaved();
            var message = kind switch { SaveKind.Automatic => "Zapisano automatycznie",
                SaveKind.Quick => "Zapisano szybko", _ => "Zapisano grę" };
            _saveToastTime = 1.8;
            foreach (var nodeName in new[] { "SaveToast", "OverlaySaveToast" })
            {
                var toast = Node<Label>(nodeName);
                toast.Text = message;
                toast.Show();
            }
            return true;
        }
        catch (Exception error) when (MatchSaveStore.IsStorageError(error))
        {
            if (_saveDialog.Visible)
                _saveDialog.Report(error.Message);
            else
                ShowSaveError(error.Message);
            return false;
        }
    }

    private void HideSaveToast()
    {
        _saveToastTime = 0;
        Node<Label>("SaveToast").Hide();
        Node<Label>("OverlaySaveToast").Hide();
    }

    private void ShowSaveError(string message)
    {
        var alert = Node<AcceptDialog>("SaveAlert");
        if (_rollDialog.Visible)
            _rollDialog.Hide();
        if (_drawDialog.Visible)
            _drawDialog.Hide();
        alert.DialogText = message;
        Callable.From(() => alert.PopupCentered()).CallDeferred();
    }

    private void ShowResult(MatchPerspective view, int winner)
    {
        GetNode<Control>("Layout").Hide();
        var panel = ShowOverlay();
        MatchControls.Text(panel, $"{view.Players[winner].State.Name} wygrywa", "ScreenTitle");
        MatchControls.Text(panel, $"Rundy {view.Round} · czas {_session.Duration:hh\\:mm\\:ss}");
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(300, 150) };
        panel.AddChild(scroll);
        var rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(rows);
        foreach (var player in view.Players)
        {
            var row = new HBoxContainer();
            rows.AddChild(row);
            MatchControls.Preview(row, player.Character?.Image, 42, 52);
            MatchControls.Text(row, player.State.Name + "\n" +
                string.Join(" · ", player.State.Stats.Select(stat => $"{_session.StatName(stat.Key)} {stat.Value}")));
        }
        MatchControls.Button(panel, "Zapisz grę", () => OpenSaveDialog(leave: false));
        MatchControls.Button(panel, "Menu główne", PresentLeave).GrabFocus();
    }

    private VBoxContainer ShowOverlay()
    {
        var panel = Node<VBoxContainer>("OverlayContent");
        MatchControls.Clear(panel);
        Node<ColorRect>("Overlay").Show();
        return panel;
    }

    private void HideOverlay()
    {
        Node<ColorRect>("Overlay").Hide();
        MatchControls.Clear(Node<VBoxContainer>("OverlayContent"));
    }

    private PanelContainer FloatingPanel(float width, float x, float y, MouseFilterEnum filter)
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(width, 0),
            Position = new Vector2(x, y),
            ThemeTypeVariation = "RaisedPanel",
            MouseFilter = filter,
            Visible = false
        };
        _board.AddChild(panel);
        return panel;
    }

    private T Node<T>(string name) where T : Node => GetNode<T>($"%{name}");
}
