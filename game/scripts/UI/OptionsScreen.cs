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
        var settings = new MatchPreferences();
        var enabled = GetNode<CheckButton>("%AutoSave");
        var interval = GetNode<SpinBox>("%AutoSaveInterval");
        var retention = GetNode<SpinBox>("%AutoSaveRetention");
        enabled.ButtonPressed = settings.AutoSave;
        interval.Value = settings.AutoSaveInterval;
        retention.Value = settings.AutoSaveRetention;
        interval.Editable = retention.Editable = enabled.ButtonPressed;
        enabled.Toggled += active =>
        {
            settings.Save("auto_save", active);
            interval.Editable = retention.Editable = active;
        };
        interval.ValueChanged += value => settings.Save("auto_save_interval", (int)value);
        retention.ValueChanged += value => settings.Save("auto_save_retention", (int)value);
    }

    public void Open()
    {
        _tabs.CurrentTab = 0;
        Show();
        _display.Open();
    }
}
