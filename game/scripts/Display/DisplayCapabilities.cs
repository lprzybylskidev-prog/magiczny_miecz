#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

public sealed record DisplayMonitor(int Index, string Id, string Label, Rect2I Desktop, Rect2I WorkArea, bool Primary)
{
    // Client area leaves room for the window manager's decorations.
    public Vector2I MaxWindowSize => (WorkArea.Size - new Vector2I(32, 64)).Max(Vector2I.One);
    public Vector2I MinWindowSize => MaxWindowSize.Min(DisplayCapabilities.MinimumInterfaceSize);
    public Vector2I DefaultWindowSize => ClampWindowSize(Desktop.Size * 4 / 5);
    public Vector2I ClampWindowSize(Vector2I size) => size.Max(MinWindowSize).Min(MaxWindowSize);

    public IEnumerable<Vector2I> WindowSizes(Vector2I current)
    {
        var sizes = new HashSet<Vector2I> { DefaultWindowSize, MaxWindowSize, ClampWindowSize(current) };
        // A window can use arbitrary sizes. Derive useful presets from the available work area.
        foreach (var aspect in new[] { 16f / 9, 16f / 10, 4f / 3, Desktop.Size.Aspect() })
        {
            var largestHeight = Math.Min(MaxWindowSize.Y, MaxWindowSize.X / aspect);
            foreach (var fraction in new[] { 0.6f, 0.8f, 1f })
            {
                var height = largestHeight * fraction;
                var size = new Vector2I((int)(height * aspect) / 8 * 8, (int)height / 8 * 8);
                if (size == ClampWindowSize(size))
                    sizes.Add(size);
            }
        }
        return sizes.OrderBy(size => size.X).ThenBy(size => size.Y);
    }
}

internal sealed class DisplayCapabilities
{
    public static readonly Vector2I DesignSize = new(1920, 1080);
    public static readonly Vector2I MinimumInterfaceSize = new(520, 380);
    public bool CanMoveWindow { get; } = DisplayServer.GetName() is "Windows" or "X11" or "macOS";
    public bool HasDesktop { get; } = DisplayServer.GetName() != "headless";
    public bool HasExclusiveFullscreen => DisplayServer.GetName() is "Windows" or "X11" or "macOS";
    public bool IsWayland { get; } = DisplayServer.GetName() == "Wayland";

    public DisplayMonitor[] ReadMonitors(IReadOnlyDictionary<Vector2I, MonitorIdentity> names)
    {
        var count = DisplayServer.GetScreenCount();
        if (count <= 0)
        {
            var area = new Rect2I(Vector2I.Zero, DesignSize);
            return [new DisplayMonitor(0, "", "Monitor główny", area, area, true)];
        }

        var primary = Math.Clamp(DisplayServer.GetPrimaryScreen(), 0, count - 1);
        var monitors = Enumerable.Range(0, count).Select(index =>
        {
            var position = DisplayServer.ScreenGetPosition(index);
            var size = DisplayServer.ScreenGetSize(index);
            var desktop = new Rect2I(position, size.X > 0 && size.Y > 0 ? size : DesignSize);
            var workArea = DisplayServer.ScreenGetUsableRect(index);
            if (!workArea.HasArea())
                workArea = desktop;
            var identity = CanMoveWindow ? names.GetValueOrDefault(position) : default;
            var id = identity.Id ?? (CanMoveWindow ? $"position:{position.X},{position.Y}" : $"screen:{index}");
            var label = identity.Name is { Length: > 0 } name ? name : $"Monitor {index + 1}";
            return new DisplayMonitor(index, id, label, desktop, workArea, identity.Primary);
        }).ToArray();
        if (!monitors.Any(monitor => monitor.Primary))
            monitors[primary] = monitors[primary] with { Primary = true };
        return monitors;
    }

    public DisplayMonitor Resolve(DisplayMonitor[] monitors, string id, int currentScreen) =>
        CanMoveWindow
            ? monitors.FirstOrDefault(monitor => monitor.Id == id) ?? monitors.First(monitor => monitor.Primary)
            : monitors.FirstOrDefault(monitor => monitor.Index == currentScreen) ?? monitors.First(monitor => monitor.Primary);

    public DisplayPreferences Validate(DisplayPreferences settings, DisplayMonitor monitor)
    {
        var mode = Enum.IsDefined(settings.Mode) ? settings.Mode : DisplayMode.Borderless;
        var fullscreen = HasExclusiveFullscreen && settings.LastFullscreen == DisplayMode.Fullscreen
            ? DisplayMode.Fullscreen : DisplayMode.Borderless;
        if (mode == DisplayMode.Fullscreen && !HasExclusiveFullscreen)
            mode = DisplayMode.Borderless;
        return settings with
        {
            Mode = mode,
            Monitor = CanMoveWindow ? monitor.Id : "",
            WindowSize = settings.WindowSize.X > 0 && settings.WindowSize.Y > 0
                ? monitor.ClampWindowSize(settings.WindowSize) : monitor.DefaultWindowSize,
            UiScale = DisplayPreferences.Scales.Contains(settings.UiScale) ? settings.UiScale : 100,
            FpsLimit = DisplayPreferences.Limits.Contains(settings.FpsLimit) ? settings.FpsLimit : 60,
            LastFullscreen = mode == DisplayMode.Windowed ? fullscreen : mode
        };
    }
}
