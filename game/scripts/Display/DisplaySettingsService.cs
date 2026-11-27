#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

public partial class DisplaySettingsService : Node
{
    private readonly DisplayCapabilities _capabilities = new();
    private readonly DisplayPreferencesStore _store = new();
    private DisplayMonitor[] _monitors = [];
    private Window _window = null!;
    private Preview? _preview;
    private (int Screen, Window.ModeEnum Mode, ulong Deadline)? _pendingFullscreen;
    private ulong _nextMonitorCheck;
    private int _lastNativeScreen;
    private bool _embedded;

    private sealed record Preview(DisplayPreferences Previous, ulong Deadline);

    public DisplayPreferences Current { get; private set; } = new();
    public IReadOnlyList<DisplayMonitor> Monitors => _monitors;
    public bool CanChooseMonitor => _capabilities.CanMoveWindow && !_embedded;
    public bool CanChooseMode => !_embedded;
    public bool HasExclusiveFullscreen => _capabilities.HasExclusiveFullscreen;
    public float EffectiveScale => _window.ContentScaleFactor;
    public bool IsVSyncApplied => !_capabilities.HasDesktop ||
        DisplayServer.WindowGetVsyncMode() == VSyncMode(Current.VSync);
    public DisplayMonitor MonitorFor(string id) => _capabilities.Resolve(_monitors, id, _window.CurrentScreen);
    public event Action? Changed;
    public event Action<int>? PreviewTick;
    public event Action<string>? PreviewEnded;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _window = GetTree().Root;
        _window.GuiEmbedSubwindows = true;
        _embedded = OS.GetCmdlineArgs().Contains("--wid");
        _lastNativeScreen = _window.CurrentScreen;
        _monitors = _capabilities.ReadMonitors(MonitorNames.Read());
        Current = Normalize(_store.Load());
        Apply(Current, changeWindow: true);
        _window.SizeChanged += UpdateUiScale;
        _window.DpiChanged += UpdateUiScale;
        _window.CloseRequested += StoreWindowGeometry;
        AddChild(new DisplayConfirmation { Name = "DisplayConfirmation", Visible = false });
    }

    public DisplayPreferences Defaults() => Normalize(new DisplayPreferences());

    public DisplayPreferences Snapshot()
    {
        if (!_capabilities.HasDesktop || _embedded || Current.Mode != DisplayMode.Windowed ||
            _window.Mode != Window.ModeEnum.Windowed)
            return Current;
        var monitor = _monitors.FirstOrDefault(screen => screen.Index == _window.CurrentScreen) ?? MonitorFor(Current.Monitor);
        return Normalize(Current with { Monitor = monitor.Id, WindowSize = _window.Size });
    }

    public void Request(DisplayPreferences requested)
    {
        if (_preview is not null)
            return;

        var previous = Snapshot();
        var next = Normalize(requested);
        if (_embedded)
            next = next with { Mode = previous.Mode, Monitor = previous.Monitor, WindowSize = previous.WindowSize };
        var changeWindow = next.Mode != previous.Mode || next.Monitor != previous.Monitor ||
            next.Mode == DisplayMode.Windowed && next.WindowSize != previous.WindowSize;
        if (changeWindow && _capabilities.HasDesktop)
            _preview = new Preview(previous, Time.GetTicksMsec() + 15_000);

        Current = next;
        Apply(next, changeWindow);
        if (_preview is null)
            PreviewEnded?.Invoke(Save());
        else
            PreviewTick?.Invoke(15);
    }

    public void Confirm()
    {
        if (_preview is null)
            return;
        if (Time.GetTicksMsec() >= _preview.Deadline)
        {
            Revert();
            return;
        }
        var monitor = MonitorFor(Current.Monitor);
        var expectedSize = Current.Mode == DisplayMode.Windowed ? Current.WindowSize : monitor.Desktop.Size;
        if (_window.Mode != NativeMode(Current.Mode) || _window.Size != expectedSize ||
            CanChooseMonitor && _window.CurrentScreen != monitor.Index)
        {
            Restore("System nie zastosował wybranego trybu, monitora lub rozmiaru. Przywrócono poprzednie ustawienia.");
            return;
        }

        _preview = null;
        PreviewEnded?.Invoke(Save());
    }

    public void Revert() => Restore("");

    public override void _Input(InputEvent input)
    {
        if (_embedded || !_capabilities.HasDesktop || input is not InputEventKey
            { Pressed: true, Echo: false, AltPressed: true, CtrlPressed: false, ShiftPressed: false, MetaPressed: false } key
            || key.Keycode is not (Key.Enter or Key.KpEnter))
            return;
        GetViewport().SetInputAsHandled();
        if (_preview is null)
            ToggleFullscreen();
    }

    private void ToggleFullscreen()
    {
        var current = Snapshot();
        Request(current with { Mode = current.Mode == DisplayMode.Windowed ? current.LastFullscreen : DisplayMode.Windowed });
    }

    public override void _Process(double delta)
    {
        var now = Time.GetTicksMsec();
        if (_preview is { } preview)
        {
            if (now >= preview.Deadline)
                Revert();
            else
                PreviewTick?.Invoke((int)((preview.Deadline - now + 999) / 1000));
        }
        if (_pendingFullscreen is { } pending)
        {
            if (_window.CurrentScreen == pending.Screen)
            {
                _pendingFullscreen = null;
                _window.Mode = pending.Mode;
            }
            else if (_preview is null && now >= pending.Deadline)
            {
                _pendingFullscreen = null;
                var screen = _monitors.FirstOrDefault(monitor => monitor.Index == _window.CurrentScreen);
                if (screen is not null)
                    Current = _capabilities.Validate(Current, screen);
                _window.Mode = pending.Mode;
                Changed?.Invoke();
            }
        }
        if (_capabilities.HasDesktop && now >= _nextMonitorCheck)
        {
            _nextMonitorCheck = now + 1_500;
            RefreshMonitors();
            if (_window.CurrentScreen != _lastNativeScreen)
            {
                _lastNativeScreen = _window.CurrentScreen;
                Changed?.Invoke();
            }
            UpdateUiScale();
        }
    }

    private void Restore(string message)
    {
        if (_preview is not { } preview)
            return;
        _preview = null;
        Current = Normalize(preview.Previous);
        Apply(Current, changeWindow: true);
        PreviewEnded?.Invoke(message);
    }

    private void RefreshMonitors()
    {
        var detected = _capabilities.ReadMonitors(MonitorNames.Read());
        if (_monitors.SequenceEqual(detected))
            return;
        var previousMonitor = MonitorFor(Current.Monitor);
        _monitors = detected;
        var next = Normalize(Current);
        if (CanChooseMonitor && (next != Current || !detected.Contains(previousMonitor)))
        {
            if (_preview is not null)
                Restore("Zmieniono konfigurację monitorów. Przywrócono dostępne ustawienia.");
            else
            {
                Current = next;
                Apply(Current, changeWindow: true);
            }
        }
        Changed?.Invoke();
    }

    private DisplayPreferences Normalize(DisplayPreferences settings) =>
        _capabilities.Validate(settings, MonitorFor(settings.Monitor));

    private void Apply(DisplayPreferences settings, bool changeWindow)
    {
        Engine.MaxFps = settings.FpsLimit;
        if (_capabilities.HasDesktop)
        {
            var vsync = VSyncMode(settings.VSync);
            if (DisplayServer.WindowGetVsyncMode() != vsync)
                DisplayServer.WindowSetVsyncMode(vsync);
            if (changeWindow && !_embedded)
                ApplyWindow(settings);
        }
        UpdateUiScale();
        Changed?.Invoke();
    }

    private void ApplyWindow(DisplayPreferences settings)
    {
        _pendingFullscreen = null;
        var monitor = MonitorFor(settings.Monitor);
        var targetMode = NativeMode(settings.Mode);
        var moving = CanChooseMonitor && _window.CurrentScreen != monitor.Index;

        if (moving || targetMode == Window.ModeEnum.Windowed)
            _window.Mode = Window.ModeEnum.Windowed;
        _window.MinSize = monitor.MinWindowSize;
        _window.Unresizable = false;
        _window.Borderless = false;

        if (moving || targetMode == Window.ModeEnum.Windowed)
        {
            _window.Size = settings.WindowSize;
            if (CanChooseMonitor)
                _window.Position = monitor.WorkArea.Position + (monitor.WorkArea.Size - settings.WindowSize) / 2;
        }

        // A window manager can apply the new position asynchronously.
        if (moving && targetMode != Window.ModeEnum.Windowed)
            _pendingFullscreen = (monitor.Index, targetMode, Time.GetTicksMsec() + 2000);
        else
            _window.Mode = targetMode;
    }

    private void UpdateUiScale()
    {
        // Retain enough logical space for the responsive layout and embedded dialogs.
        var pixels = _window.Size;
        if (pixels.X <= 0 || pixels.Y <= 0)
            return;
        var minimum = DisplayCapabilities.MinimumInterfaceSize;
        var maxScale = Math.Min((float)pixels.X / minimum.X, (float)pixels.Y / minimum.Y);
        var scale = Math.Max(0.25f, Math.Min(Current.UiScale / 100f, maxScale));
        if (!Mathf.IsEqualApprox(scale, _window.ContentScaleFactor))
        {
            _window.ContentScaleFactor = scale;
            Changed?.Invoke();
        }
    }

    internal void StoreWindowGeometry()
    {
        if (_preview is not null)
            return;
        var windowGeometry = Snapshot();
        if (windowGeometry == Current)
            return;
        Current = windowGeometry;
        var message = Save();
        if (message.Length > 0)
            GD.PushWarning(message);
    }

    private string Save() => _store.Save(Current) == Error.Ok
        ? "" : "Ustawienia zastosowano, ale zapis na dysku się nie powiódł.";

    private static DisplayServer.VSyncMode VSyncMode(bool enabled) =>
        enabled ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;

    private static Window.ModeEnum NativeMode(DisplayMode mode) => mode switch
    {
        DisplayMode.Windowed => Window.ModeEnum.Windowed,
        DisplayMode.Fullscreen => Window.ModeEnum.ExclusiveFullscreen,
        _ => Window.ModeEnum.Fullscreen
    };
}
