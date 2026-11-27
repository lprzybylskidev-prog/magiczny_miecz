#nullable enable

using System;
using Godot;

namespace MagicznyMiecz;

public partial class MainMenu : Control
{
    public event Action? NewGameRequested;
    public event Action? OptionsRequested;
    public event Action? ExitRequested;

    public override void _Ready()
    {
        GetNode<Button>("%NewGame").Pressed += () => NewGameRequested?.Invoke();
        GetNode<Button>("%Options").Pressed += () => OptionsRequested?.Invoke();
        GetNode<Button>("%Exit").Pressed += () => ExitRequested?.Invoke();
    }

    public void FocusNewGame() => GetNode<Button>("%NewGame").GrabFocus();

    public void ShowError(string message)
    {
        var error = GetNode<Label>("%Error");
        error.Text = message;
        error.Visible = message.Length > 0;
    }
}
