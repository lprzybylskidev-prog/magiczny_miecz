#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

internal static class MatchInput
{
    internal const string PanLeft = "match_pan_left";
    internal const string PanRight = "match_pan_right";
    internal const string PanUp = "match_pan_up";
    internal const string PanDown = "match_pan_down";
    internal const string ZoomIn = "match_zoom_in";
    internal const string ZoomOut = "match_zoom_out";
    internal const string PanDrag = "match_pan_drag";
    internal const string CenterField = "match_center_field";
    internal const string Fit = "match_fit";
    internal const string Center = "match_center";
    internal const string Follow = "match_follow";
    internal const string QuickSave = "match_quick_save";
    internal const string QuickLoad = "match_quick_load";
    internal const string Menu = "match_menu";
    internal static string Ring(int index) => $"match_ring_{index + 1}";
    internal sealed record Binding(string Id, string Caption, IReadOnlyList<InputEvent> Defaults);
    internal static readonly IReadOnlyList<Binding> All =
    [
        new(PanLeft, "Przesuń w lewo", [Keyboard(Key.Left)]),
        new(PanRight, "Przesuń w prawo", [Keyboard(Key.Right)]),
        new(PanUp, "Przesuń w górę", [Keyboard(Key.Up)]),
        new(PanDown, "Przesuń w dół", [Keyboard(Key.Down)]),
        new(ZoomIn, "Przybliż", [Keyboard(Key.Equal), Keyboard(Key.Equal, shift: true), Keyboard(Key.KpAdd), Mouse(MouseButton.WheelUp)]),
        new(ZoomOut, "Oddal", [Keyboard(Key.Minus), Keyboard(Key.KpSubtract), Mouse(MouseButton.WheelDown)]),
        new(PanDrag, "Przeciągnij planszę", [Mouse(MouseButton.Right)]),
        new(CenterField, "Wycentruj pole pod kursorem", [Mouse(MouseButton.Middle)]),
        new(Fit, "Pokaż całą planszę", [Keyboard(Key.Home)]),
        new(Center, "Wycentruj własną postać", [Keyboard(Key.Space)]),
        new(Follow, "Wznów podążanie", [Keyboard(Key.F)]),
        new(QuickSave, "Szybki zapis", [Keyboard(Key.F5)]),
        new(QuickLoad, "Szybkie wczytanie", [Keyboard(Key.F9)]),
        new(Menu, "Menu rozgrywki", [Keyboard(Key.Escape)]),
        .. Enumerable.Range(0, 9).Select(index => new Binding(Ring(index), $"Widok kręgu {index + 1}",
            [Keyboard(Key.Key1 + index), Keyboard(Key.Kp1 + index)]))
    ];

    public static void Apply(MatchPreferences settings)
    {
        foreach (var binding in All)
        {
            if (!InputMap.HasAction(binding.Id))
                InputMap.AddAction(binding.Id);
            InputMap.ActionEraseEvents(binding.Id);
            foreach (var input in Read(settings, binding))
                InputMap.ActionAddEvent(binding.Id, input);
        }
    }

    public static string? Assign(MatchPreferences settings, Binding binding, InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } ||
            input is InputEventKey key && (key.AltPressed || key.CtrlPressed || key.MetaPressed || OpensContextMenu(key)))
            return "To przypisanie jest używane przez interfejs.";
        if (binding.Id == PanDrag && input is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown
                or MouseButton.WheelLeft or MouseButton.WheelRight })
            return "Przeciąganie wymaga przytrzymania klawisza lub przycisku.";
        foreach (var other in All.Where(other => other != binding))
            if (Read(settings, other).Any(existing => Encode(existing) == Encode(input)))
                return $"To przypisanie jest już używane przez „{other.Caption}”.";
        settings.Save(binding.Id, Encode(input));
        Apply(settings);
        return null;
    }

    internal static bool OpensContextMenu(InputEventKey key)
    {
        var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
        return !key.AltPressed && !key.CtrlPressed && !key.MetaPressed &&
            (key.ShiftPressed ? code == Key.F10 : code == Key.Menu);
    }

    public static void Reset(MatchPreferences settings)
    {
        foreach (var row in All)
            settings.Save(row.Id, "");
        Apply(settings);
    }

    public static IReadOnlyList<InputEvent> Read(MatchPreferences settings, Binding binding)
    {
        var code = settings.Read(binding.Id, "").AsString();
        if (code.StartsWith("key:") && long.TryParse(code[4..], out var key))
            return [Keyboard((Key)key)];
        if (code.StartsWith("shift:") && long.TryParse(code[6..], out var shiftedKey))
            return [Keyboard((Key)shiftedKey, shift: true)];
        if (code.StartsWith("mouse:") && int.TryParse(code[6..], out var button) && button is >= 2 and <= 9)
            return [Mouse((MouseButton)button)];
        return binding.Defaults;
    }

    private static string Encode(InputEvent input) => input switch
    {
        InputEventKey key => $"{(key.ShiftPressed ? "shift" : "key")}:{(long)(key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode)}",
        InputEventMouseButton button => $"mouse:{(int)button.ButtonIndex}",
        _ => ""
    };
    private static InputEventKey Keyboard(Key key, bool shift = false) => new() { PhysicalKeycode = key, ShiftPressed = shift };
    private static InputEventMouseButton Mouse(MouseButton button) => new() { ButtonIndex = button };
}
