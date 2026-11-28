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

    public void Initialize(LocalMatchSession session) => _session = session;

    public override void _Ready()
    {
        _board = Node<MatchBoard>("MatchBoard");
        _panels = new(this, _session);
        _notices = new(Node<Label>("Notice"));
        _details = new(Node<HBoxContainer>("Details"), _session, _board, id => CenterOn(id, true));
        _panels.Select += Select;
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
        _confirm.Confirmed += () => LeaveRequested?.Invoke();
        _confirm.Canceled += _confirm.Dismiss;
        Node<Button>("Menu").Pressed += ToggleMenu;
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
        Refresh();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!input.IsActionPressed(MatchInput.Menu, allowEcho: false, exactMatch: true))
            return;
        GetViewport().SetInputAsHandled();
        if (_confirm.Visible || _handoff || _session.View?.Winner is not null)
            return;
        ToggleMenu();
    }

    public override void _Process(double delta)
    {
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
            MatchControls.Text(panel, _session.NextPlayer, "ScreenTitle");
            MatchControls.Text(panel, _session.NextCharacter);
            MatchControls.Button(panel, "Gotowy", () =>
            {
                _session.Ready();
                Refresh();
            }).GrabFocus();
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
        if (newViewer)
            _board.GrabFocus();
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

    private void ToggleMenu()
    {
        if (_handoff || _session.View?.Winner is not null)
            return;
        _menu = !_menu;
        if (!_menu)
        {
            HideOverlay();
            GetNode<Control>("Layout").Show();
            if (_session.View is { } view)
                _playback.Present(view, []);
            if (IsInstanceValid(_beforeMenu) && _beforeMenu!.IsVisibleInTree())
                _beforeMenu.GrabFocus();
            return;
        }

        _beforeMenu = GetViewport().GuiGetFocusOwner();
        HidePreview();
        _playback.Clear();
        var panel = ShowOverlay();
        GetNode<Control>("Layout").Hide();
        MatchControls.Text(panel, "Menu rozgrywki", "ScreenTitle");
        MatchControls.Button(panel, "Wróć do gry", ToggleMenu).GrabFocus();
        MatchControls.Button(panel, "Opuść rozgrywkę", () => _confirm.Present(
            "Opuścić rozgrywkę?", "Postęp tej partii zostanie utracony.", "Opuść", "Anuluj"));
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
        MatchControls.Button(panel, "Menu główne", () => LeaveRequested?.Invoke()).GrabFocus();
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
