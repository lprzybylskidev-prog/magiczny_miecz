#nullable enable

using System;
using Godot;

namespace MagicznyMiecz;

internal sealed class WindowModeTransition(Window _window, DisplayCapabilities _capabilities)
{
    public const ulong ApplyTimeout = 5_000;
    private const ulong WaylandRetryInterval = 500;

    private (int Screen, Window.ModeEnum Mode, ulong Deadline)? _pendingFullscreen;
    private (Vector2I Size, ulong Deadline, ulong RetryAt)? _pendingWaylandSize;

    public void Request(DisplayPreferences settings, DisplayMonitor monitor, bool canMove)
    {
        _pendingFullscreen = null;
        _pendingWaylandSize = null;
        var targetMode = NativeMode(settings.Mode);
        var moving = canMove && _window.CurrentScreen != monitor.Index;
        var windowed = targetMode == Window.ModeEnum.Windowed;
        var waitForWindowed = _capabilities.IsWayland && windowed && _window.Mode != Window.ModeEnum.Windowed;

        if (moving || windowed)
            _window.Mode = Window.ModeEnum.Windowed;
        _window.MinSize = monitor.MinWindowSize;
        _window.Unresizable = false;
        _window.Borderless = false;

        if (moving || windowed)
        {
            // A Wayland compositor can send the previous window size when leaving fullscreen.
            if (waitForWindowed)
            {
                var now = Time.GetTicksMsec();
                _pendingWaylandSize = (settings.WindowSize, now + ApplyTimeout, now + WaylandRetryInterval);
            }
            else
                _window.Size = settings.WindowSize;
            if (canMove)
                _window.Position = monitor.WorkArea.Position + (monitor.WorkArea.Size - settings.WindowSize) / 2;
        }

        // A window manager can apply the new position asynchronously.
        if (moving && !windowed)
            _pendingFullscreen = (monitor.Index, targetMode, Time.GetTicksMsec() + 2000);
        else if (!windowed)
            _window.Mode = targetMode;
    }

    public bool IsApplied(DisplayPreferences settings, DisplayMonitor monitor, bool canMove)
    {
        if (_pendingFullscreen is not null || _pendingWaylandSize is not null || _window.Mode != NativeMode(settings.Mode) ||
            canMove && _window.CurrentScreen != monitor.Index)
            return false;

        var size = DisplayServer.WindowGetSize();
        // Wayland reports the configured mode and can override windowed and fullscreen sizes.
        if (_capabilities.IsWayland)
            return size.X > 0 && size.Y > 0;

        if (settings.Mode == DisplayMode.Windowed)
            return size == settings.WindowSize;

        // X11 reports the requested mode before the window manager resizes the window.
        var desktop = monitor.Desktop.Size;
        return size.X >= desktop.X - 1 && size.Y >= desktop.Y - 1;
    }

    public bool Advance(ulong now, bool allowFallback, Action beforeFallback)
    {
        if (_pendingWaylandSize is { } windowed)
        {
            if (_window.Mode == Window.ModeEnum.Windowed)
            {
                _pendingWaylandSize = null;
                _window.Size = windowed.Size;
            }
            else if (now >= windowed.Deadline)
                _pendingWaylandSize = null;
            else if (now >= windowed.RetryAt)
            {
                // A configure received during the previous transition can supersede the request.
                _pendingWaylandSize = (windowed.Size, windowed.Deadline, now + WaylandRetryInterval);
                _window.Mode = Window.ModeEnum.Windowed;
            }
        }
        if (_pendingFullscreen is { } pending)
        {
            if (_window.CurrentScreen == pending.Screen)
            {
                _pendingFullscreen = null;
                _window.Mode = pending.Mode;
            }
            else if (allowFallback && now >= pending.Deadline)
            {
                _pendingFullscreen = null;
                beforeFallback();
                _window.Mode = pending.Mode;
                return true;
            }
        }
        return false;
    }

    private static Window.ModeEnum NativeMode(DisplayMode mode) => mode switch
    {
        DisplayMode.Windowed => Window.ModeEnum.Windowed,
        DisplayMode.Fullscreen => Window.ModeEnum.ExclusiveFullscreen,
        _ => Window.ModeEnum.Fullscreen
    };
}
