using Godot;

namespace MagicznyMiecz;

public partial class Bootstrap : Control
{
    public override void _Ready()
    {
        AddChild(new MenuNavigation());
        GD.Print("BOOTSTRAP_READY");
    }
}
