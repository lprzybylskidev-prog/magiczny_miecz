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
        AddThemeConstantOverride("separation", 12);
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true
        };
        AddChild(scroll);
        var fields = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        fields.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(fields);
        scroll.Resized += () => fields.CustomMinimumSize = new Vector2(Mathf.Clamp(scroll.Size.X - 20, 0, 860), 0);

        _mode = AddOption(fields, "Tryb wyświetlania", "Mode");
        _mode.AddItem(Windowed);
        _mode.AddItem(Fullscreen);
        _mode.AddItem(Borderless);
        _mode.SetItemDisabled((int)DisplayMode.Fullscreen, !_settings.HasExclusiveFullscreen);
        _mode.Disabled = !_settings.CanChooseMode;
        _mode.ItemSelected += index =>
        {
            _draft = _draft with { Mode = (DisplayMode)index };
            FillResolutions();
        };

        _monitor = AddOption(fields, "Monitor", "Monitor");
        _monitor.Disabled = !_settings.CanChooseMonitor;
        _monitor.ItemSelected += index =>
        {
            _draft = _draft with { Monitor = _listedMonitors[(int)index].Id };
            FillResolutions();
        };

        _resolution = AddOption(fields, "Rozdzielczość", "Resolution");
        _resolution.ItemSelected += index => _draft = _draft with { WindowSize = _sizes[(int)index] };

        _scale = AddOption(fields, "Skala interfejsu", "UiScale");
        foreach (var scale in DisplayPreferences.Scales)
            _scale.AddItem($"{scale}%", scale);
        _scale.ItemSelected += index => _draft = _draft with { UiScale = _scale.GetItemId((int)index) };
        _scaleNote = AddLabel(fields, "");

        _vsync = AddOption(fields, "VSync", "VSync");
        _vsync.AddItem("Włączony");
        _vsync.AddItem("Wyłączony");
        _vsync.ItemSelected += index => _draft = _draft with { VSync = index == 0 };
        _vsyncNote = AddLabel(fields, "Sterownik nie zastosował wybranego ustawienia VSync.");

        _fps = AddOption(fields, "Limit FPS", "FpsLimit");
        _fps.TooltipText = "Przy włączonym VSync częstotliwość monitora może dodatkowo ograniczać liczbę klatek.";
        foreach (var limit in DisplayPreferences.Limits)
            _fps.AddItem(limit == 0 ? "Bez limitu" : $"{limit}", limit);
        _fps.ItemSelected += index => _draft = _draft with { FpsLimit = _fps.GetItemId((int)index) };

        _status = AddLabel(fields, "");
        if (!_settings.CanChooseMode)
            AddLabel(fields, "Rozmiar i tryb okna kontroluje edytor Godota.");
        else if (!_settings.CanChooseMonitor)
            AddLabel(fields, "Monitor wybiera system. Przenieś grę przy użyciu narzędzi pulpitu.");

        var buttons = new HFlowContainer();
        buttons.AddThemeConstantOverride("h_separation", 8);
        buttons.AddThemeConstantOverride("v_separation", 8);
        AddChild(buttons);
        AddButton(buttons, "Zastosuj", () => _settings.Request(_draft));
        AddButton(buttons, "Cofnij zmiany", () => Load(_settings.Snapshot()));
        AddButton(buttons, "Przywróć ustawienia domyślne", () => Load(_settings.Defaults()));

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
        (_mode.Disabled ? _scale : _mode).GrabFocus();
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
        _mode.Select((int)value.Mode);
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

    private static OptionButton AddOption(BoxContainer parent, string label, string name)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        parent.AddChild(row);
        var caption = AddLabel(row, label);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var value = new OptionButton
        {
            Name = name,
            FitToLongestItem = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            CustomMinimumSize = new Vector2(220, 36)
        };
        row.AddChild(value);
        return value;
    }

    private static Label AddLabel(Control parent, string text)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        parent.AddChild(label);
        return label;
    }

    private static void AddButton(Container parent, string text, Action action)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 36) };
        button.Pressed += action;
        parent.AddChild(button);
    }
}
