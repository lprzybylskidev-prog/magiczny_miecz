#nullable enable

using Godot;

namespace MagicznyMiecz;

public partial class ConfirmationModal : ConfirmationDialog
{
    private Control? _previousFocus;

    public void Present(string title, string message, string confirm, string cancel)
    {
        Title = title;
        DialogText = message;
        OkButtonText = confirm;
        CancelButtonText = cancel;
        GetOkButton().ThemeTypeVariation = "PrimaryButton";
        GetCancelButton().ThemeTypeVariation = "CancelButton";
        if (Visible)
            return;

        _previousFocus = GetParent().GetViewport().GuiGetFocusOwner();
        PopupCentered();
        GetCancelButton().GrabFocus();
    }

    public void Dismiss()
    {
        Hide();
        var previous = _previousFocus;
        _previousFocus = null;
        if (IsInstanceValid(previous) && previous!.IsVisibleInTree())
            previous.GrabFocus();
    }

    public void Recenter()
    {
        if (Visible)
            PopupCentered();
    }
}
