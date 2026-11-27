#nullable enable

using System;
using Godot;

namespace MagicznyMiecz;

public partial class OptionsScreen : Control
{
    private TabContainer _tabs = null!;
    private DisplaySettingsMenu _display = null!;

    public event Action? BackRequested;

    public override void _Ready()
    {
        _tabs = GetNode<TabContainer>("%Tabs");
        _display = GetNode<DisplaySettingsMenu>("%DisplayOptions");
        GetNode<Button>("%Back").Pressed += () => BackRequested?.Invoke();
    }

    public void Open()
    {
        _tabs.CurrentTab = 0;
        Show();
        _display.Open();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!IsVisibleInTree() || !input.IsActionPressed("ui_cancel", allowEcho: false, exactMatch: true))
            return;
        GetViewport().SetInputAsHandled();
        BackRequested?.Invoke();
    }
}
