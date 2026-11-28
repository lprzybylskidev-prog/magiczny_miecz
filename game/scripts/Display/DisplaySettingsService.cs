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
    private WindowModeTransition _windowTransition = null!;
    private Preview? _preview;
    private ulong _nextMonitorCheck;
    private int _lastNativeScreen;
    private bool _embedded;

    private const ulong ConfirmationTimeout = 15_000;

    private sealed record Preview(DisplayPreferences Previous, ulong ApplyDeadline,
        ulong? ConfirmationDeadline = null, bool CancelRequested = false);

    public DisplayPreferences Current { get; private set; } = new();
    public IReadOnlyList<DisplayMonitor> Monitors => _monitors;
    public bool CanChooseMonitor => _capabilities.CanMoveWindow && !_embedded;
    public bool CanChooseMode => !_embedded;
    public bool HasExclusiveFullscreen => _capabilities.HasExclusiveFullscreen;
    public float EffectiveScale => _window.ContentScaleFactor;
    public bool IsVSyncApplied => !_capabilities.HasDesktop ||
        DisplayServer.WindowGetVsyncMode() == VSyncMode(Current.VSync);
    internal Vector2I? AdjustedWindowSize
    {
        get
        {
            if (!_capabilities.IsWayland || Current.Mode != DisplayMode.Windowed)
                return null;
            var size = DisplayServer.WindowGetSize();
            return size == Current.WindowSize ? null : size;
        }
    }
    public DisplayMonitor MonitorFor(string id) => _capabilities.Resolve(_monitors, id, _window.CurrentScreen);
    public event Action? Changed;
    public event Action<int?>? PreviewTick;
    public event Action<string>? PreviewEnded;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _window = GetTree().Root;
        _windowTransition = new WindowModeTransition(_window, _capabilities);
        _window.GuiEmbedSubwindows = true;
        _embedded = Engine.IsEmbeddedInEditor();
        _lastNativeScreen = _window.CurrentScreen;
        _monitors = _capabilities.ReadMonitors(MonitorNames.Read());
        Current = Normalize(_store.Load());
        Apply(Current, changeWindow: true);
        _window.SizeChanged += UpdateUiScale;
        _window.DpiChanged += UpdateUiScale;
        _window.CloseRequested += StoreWindowGeometry;
        AddChild(new DisplayConfirmation { Name = "DisplayPreview" });
    }

    public DisplayPreferences Defaults() => Normalize(new DisplayPreferences());

    public DisplayPreferences Snapshot()
    {
        if (!_capabilities.HasDesktop || _embedded || Current.Mode != DisplayMode.Windowed ||
            _window.Mode != Window.ModeEnum.Windowed)
            return Current;
        var monitor = _monitors.FirstOrDefault(screen => screen.Index == _window.CurrentScreen) ?? MonitorFor(Current.Monitor);
        return Normalize(Current with { Monitor = monitor.Id, WindowSize = DisplayServer.WindowGetSize() });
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
            _preview = new Preview(previous, Time.GetTicksMsec() + WindowModeTransition.ApplyTimeout);

        Current = next;
        Apply(next, changeWindow);
        if (_preview is null)
            PreviewEnded?.Invoke(Save());
        else
            PreviewTick?.Invoke(null);
    }

    public void Confirm()
    {
        if (_preview?.ConfirmationDeadline is not ulong deadline)
            return;
        if (Time.GetTicksMsec() >= deadline)
        {
            Revert();
            return;
        }
        if (!WindowChangeApplied())
        {
            RejectWindowChange();
            return;
        }

        _preview = null;
        Current = Snapshot();
        PreviewEnded?.Invoke(Save());
    }

    public void Revert()
    {
        if (_capabilities.IsWayland && _preview is { ConfirmationDeadline: null } applying)
        {
            // Reversing the mode before the compositor responds can be ignored by the backend.
            _preview = applying with { CancelRequested = true };
            return;
        }
        Restore("");
    }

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
        if (_windowTransition.Advance(now, allowFallback: _preview is null, AdoptNativeMonitor))
            Changed?.Invoke();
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
        AdvancePreview(now);
    }

    private void AdoptNativeMonitor()
    {
        var screen = _monitors.FirstOrDefault(monitor => monitor.Index == _window.CurrentScreen);
        if (screen is not null)
            Current = _capabilities.Validate(Current, screen);
    }

    private bool WindowChangeApplied() =>
        _windowTransition.IsApplied(Current, MonitorFor(Current.Monitor), CanChooseMonitor);

    private void AdvancePreview(ulong now)
    {
        if (_preview is not { } preview)
            return;

        if (preview.ConfirmationDeadline is not ulong deadline)
        {
            var applied = WindowChangeApplied();
            if (preview.CancelRequested && (applied || now >= preview.ApplyDeadline))
            {
                Restore("");
                return;
            }
            if (applied)
            {
                deadline = now + ConfirmationTimeout;
                _preview = preview with { ConfirmationDeadline = deadline };
            }
            else
            {
                if (now >= preview.ApplyDeadline)
                    RejectWindowChange();
                return;
            }
        }

        if (now >= deadline)
            Revert();
        else
            PreviewTick?.Invoke((int)((deadline - now + 999) / 1000));
    }

    private void RejectWindowChange()
    {
        var monitor = MonitorFor(Current.Monitor);
        GD.PushWarning($"Display transition on {DisplayServer.GetName()}: requested {Current.Mode} on screen {monitor.Index}, " +
            $"desktop {monitor.Desktop.Size}, windowed size {Current.WindowSize}; actual {_window.Mode} on screen " +
            $"{_window.CurrentScreen}, window size {DisplayServer.WindowGetSize()}.");
        Restore("System nie zastosował wybranego trybu, monitora lub rozmiaru. Przywrócono poprzednie ustawienia.");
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
                _windowTransition.Request(settings, MonitorFor(settings.Monitor), CanChooseMonitor);
        }
        UpdateUiScale();
        Changed?.Invoke();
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
}
