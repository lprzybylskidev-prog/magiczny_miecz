using Godot;

namespace MagicznyMiecz;

internal static class PlayerColours
{
    public static readonly string[] Names = ["Błękitny", "Bursztynowy", "Zielony", "Fioletowy", "Różowy", "Turkusowy"];
    private static readonly Color[] Palette =
        [new("86bfff"), new("f4c166"), new("9fd773"), new("c6a4ff"), new("ff9faf"), new("65dfd2")];

    public static Color At(int index) => Palette[index];
}
