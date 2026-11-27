#nullable enable

using System;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

public partial class DisplaySettingsMenu : VBoxContainer
{
    private const string Windowed = "Okno";
    private const string Fullscreen = "Pełny ekran";
    private const string Borderless = "Okno bez ramek";

    private DisplaySettingsService _settings = null!;
    private OptionButton _mode = null!;
    private OptionButton _monitor = null!;
    private OptionButton _resolution = null!;
    private OptionButton _scale = null!;
    private OptionButton _vsync = null!;
    private OptionButton _fps = null!;
    private Label _scaleNote = null!;
    private Label _vsyncNote = null!;
    private Label _status = null!;
    private DisplayPreferences _draft = new();
    private DisplayMonitor[] _listedMonitors = [];
    private Vector2I[] _sizes = [];

    public override void _Ready()
    {
        _settings = GetNode<DisplaySettingsService>("/root/DisplaySettings");
        var scroll = GetNode<ScrollContainer>("%FieldsScroll");
        var fields = GetNode<VBoxContainer>("%Fields");
        scroll.Resized += () => fields.CustomMinimumSize = new Vector2(Mathf.Clamp(scroll.Size.X - 20, 0, 860), 0);

        _mode = GetNode<OptionButton>("%Mode");
        _mode.AddItem(Windowed, (int)DisplayMode.Windowed);
        if (_settings.HasExclusiveFullscreen)
            _mode.AddItem(Fullscreen, (int)DisplayMode.Fullscreen);
        _mode.AddItem(_settings.HasExclusiveFullscreen ? Borderless : Fullscreen, (int)DisplayMode.Borderless);
        _mode.Disabled = !_settings.CanChooseMode;
        _mode.ItemSelected += index =>
        {
            _draft = _draft with { Mode = (DisplayMode)_mode.GetItemId((int)index) };
            FillResolutions();
        };

        _monitor = GetNode<OptionButton>("%Monitor");
        _monitor.Disabled = !_settings.CanChooseMonitor;
        _monitor.ItemSelected += index =>
        {
            _draft = _draft with { Monitor = _listedMonitors[(int)index].Id };
            FillResolutions();
        };

        _resolution = GetNode<OptionButton>("%Resolution");
        _resolution.ItemSelected += index => _draft = _draft with { WindowSize = _sizes[(int)index] };

        _scale = GetNode<OptionButton>("%UiScale");
        foreach (var scale in DisplayPreferences.Scales)
            _scale.AddItem($"{scale}%", scale);
        _scale.ItemSelected += index => _draft = _draft with { UiScale = _scale.GetItemId((int)index) };
        _scaleNote = GetNode<Label>("%ScaleNote");

        _vsync = GetNode<OptionButton>("%VSync");
        _vsync.AddItem("Włączony");
        _vsync.AddItem("Wyłączony");
        _vsync.ItemSelected += index => _draft = _draft with { VSync = index == 0 };
        _vsyncNote = GetNode<Label>("%VSyncNote");

        _fps = GetNode<OptionButton>("%FpsLimit");
        _fps.TooltipText = "Przy włączonym VSync częstotliwość monitora może dodatkowo ograniczać liczbę klatek.";
        foreach (var limit in DisplayPreferences.Limits)
            _fps.AddItem(limit == 0 ? "Bez limitu" : $"{limit}", limit);
        _fps.ItemSelected += index => _draft = _draft with { FpsLimit = _fps.GetItemId((int)index) };

        _status = GetNode<Label>("%Status");
        var platformNote = GetNode<Label>("%PlatformNote");
        platformNote.Text = (!_settings.CanChooseMode, !_settings.CanChooseMonitor) switch
        {
            (true, _) => "Gra jest osadzona w Godocie. Aby użyć pełnego ekranu, w edytorze otwórz zakładkę Game, " +
                "wyłącz „Embed Game on Next Play” i uruchom grę ponownie (F5).",
            (_, true) => "Monitor wybiera system. Przenieś grę przy użyciu narzędzi pulpitu.",
            _ => ""
        };
        platformNote.Visible = platformNote.Text.Length > 0;
        if (!_settings.CanChooseMode)
            fields.MoveChild(platformNote, 0);

        GetNode<Button>("%Apply").Pressed += () => _settings.Request(_draft);
        GetNode<Button>("%Discard").Pressed += () => Load(_settings.Snapshot());
        GetNode<Button>("%Defaults").Pressed += () => Load(_settings.Defaults());

        _settings.Changed += Refresh;
        _settings.PreviewEnded += OnPreviewEnded;
    }

    public override void _ExitTree()
    {
        _settings.Changed -= Refresh;
        _settings.PreviewEnded -= OnPreviewEnded;
    }

    public void Open()
    {
        Load(_settings.Snapshot());
        var focus = _mode.Disabled ? _scale : _mode;
        focus.GrabFocus();
        var scroll = GetNode<ScrollContainer>("%FieldsScroll");
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(scroll) || !scroll.IsInsideTree() || !focus.HasFocus())
                return;

            scroll.ScrollVertical = 0;
        }).CallDeferred();
    }

    private void OnPreviewEnded(string message)
    {
        if (IsVisibleInTree())
            Load(_settings.Snapshot(), message);
    }

    private void Load(DisplayPreferences value, string message = "")
    {
        _draft = value;
        _status.Text = message;
        _status.Visible = message.Length > 0;
        _mode.Select(_mode.GetItemIndex((int)value.Mode));
        _scale.Select(_scale.GetItemIndex(value.UiScale));
        _vsync.Select(value.VSync ? 0 : 1);
        _fps.Select(_fps.GetItemIndex(value.FpsLimit));
        FillMonitors();
        Refresh();
    }

    private void FillMonitors()
    {
        _listedMonitors = _settings.Monitors.ToArray();
        _monitor.Clear();
        foreach (var monitor in _listedMonitors)
            _monitor.AddItem(monitor.Primary ? $"{monitor.Label} (główny)" : monitor.Label);
        _monitor.Select(_settings.MonitorFor(_draft.Monitor).Index);
        FillResolutions();
    }

    private void FillResolutions()
    {
        var monitor = _settings.MonitorFor(_draft.Monitor);
        var size = monitor.ClampWindowSize(_draft.WindowSize);
        _draft = _draft with { Monitor = monitor.Id, WindowSize = size };
        _resolution.Clear();
        _resolution.Disabled = !_settings.CanChooseMode || _draft.Mode != DisplayMode.Windowed;
        _sizes = _resolution.Disabled ? [monitor.Desktop.Size] : monitor.WindowSizes(size).ToArray();
        foreach (var resolution in _sizes)
            _resolution.AddItem($"{resolution.X} × {resolution.Y}");
        _resolution.Select(_resolution.Disabled ? 0 : Array.IndexOf(_sizes, size));
        _resolution.TooltipText = _resolution.Disabled
            ? "Tryby pełnoekranowe używają bieżącej rozdzielczości monitora."
            : "Rozmiar obszaru gry. Okno można też przeciągnąć za krawędź.";
    }

    private void Refresh()
    {
        if (!IsVisibleInTree())
            return;
        if (!_listedMonitors.SequenceEqual(_settings.Monitors) ||
            _monitor.Selected != _settings.MonitorFor(_draft.Monitor).Index)
            FillMonitors();
        var scale = Mathf.RoundToInt(_settings.EffectiveScale * 100);
        _scaleNote.Visible = scale != _settings.Current.UiScale;
        _scaleNote.Text = $"Bieżąca skala w tym oknie: {scale}%";
        _vsyncNote.Visible = !_settings.IsVSyncApplied;
    }
}
