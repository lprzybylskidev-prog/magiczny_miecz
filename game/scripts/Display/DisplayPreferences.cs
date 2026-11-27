#nullable enable

using System;
using Godot;

namespace MagicznyMiecz;

public enum DisplayMode { Windowed, Fullscreen, Borderless }

public sealed record DisplayPreferences(
    DisplayMode Mode = DisplayMode.Borderless,
    string Monitor = "",
    Vector2I WindowSize = default,
    int UiScale = 100,
    bool VSync = true,
    int FpsLimit = 60,
    DisplayMode LastFullscreen = DisplayMode.Borderless)
{
    public static ReadOnlySpan<int> Scales => [75, 100, 125, 150, 175, 200];
    public static ReadOnlySpan<int> Limits => [30, 60, 120, 144, 165, 240, 0];
}

internal sealed class DisplayPreferencesStore
{
    private const string Path = "user://settings.cfg";
    private const string Section = "display";

    public DisplayPreferences Load()
    {
        using var file = new ConfigFile();
        var error = file.Load(Path);
        if (error != Error.Ok)
        {
            if (error != Error.FileNotFound)
                GD.PushWarning("Nie udało się wczytać ustawień wyświetlania. Użyto wartości domyślnych.");
            return new DisplayPreferences();
        }

        return new DisplayPreferences(
            (DisplayMode)ReadInt("mode", (int)DisplayMode.Borderless),
            Read("monitor", Variant.Type.String, "").AsString(),
            Read("window_size", Variant.Type.Vector2I, Vector2I.Zero).AsVector2I(),
            ReadInt("ui_scale", 100),
            Read("vsync", Variant.Type.Bool, true).AsBool(),
            ReadInt("fps_limit", 60),
            (DisplayMode)ReadInt("last_fullscreen", (int)DisplayMode.Borderless));

        Variant Read(string key, Variant.Type type, Variant fallback)
        {
            var value = file.GetValue(Section, key, fallback);
            return value.VariantType == type ? value : fallback;
        }

        int ReadInt(string key, int fallback)
        {
            var value = Read(key, Variant.Type.Int, fallback).AsInt64();
            return value is >= int.MinValue and <= int.MaxValue ? (int)value : fallback;
        }
    }

    public Error Save(DisplayPreferences settings)
    {
        using var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok)
            file.Clear();
        file.SetValue(Section, "mode", (int)settings.Mode);
        file.SetValue(Section, "monitor", settings.Monitor);
        file.SetValue(Section, "window_size", settings.WindowSize);
        file.SetValue(Section, "ui_scale", settings.UiScale);
        file.SetValue(Section, "vsync", settings.VSync);
        file.SetValue(Section, "fps_limit", settings.FpsLimit);
        file.SetValue(Section, "last_fullscreen", (int)settings.LastFullscreen);

        var temporary = Path + ".tmp";
        var error = file.Save(temporary);
        return error == Error.Ok
            ? DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temporary), ProjectSettings.GlobalizePath(Path))
            : error;
    }
}
