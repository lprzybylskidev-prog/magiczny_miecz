using Godot;

namespace MagicznyMiecz;

public partial class ScreenFrame : MarginContainer
{
    [Export] public int MaximumWidth { get; set; } = 1200;

    public override void _Ready()
    {
        GetParent<Control>().Resized += FitContent;
        FitContent();
    }

    public override void _ExitTree() => GetParent<Control>().Resized -= FitContent;

    private void FitContent()
    {
        var extra = Mathf.Max(0f, (GetParent<Control>().Size.X - MaximumWidth) / 2);
        OffsetLeft = extra;
        OffsetRight = -extra;
    }
}
