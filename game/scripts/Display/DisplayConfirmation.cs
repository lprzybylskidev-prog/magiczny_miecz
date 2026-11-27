#nullable enable

using Godot;

namespace MagicznyMiecz;

public partial class DisplayConfirmation : ConfirmationDialog
{
    private DisplaySettingsService _settings = null!;
    private AcceptDialog _notice = null!;
    private int _remaining;

    public override void _Ready()
    {
        _settings = GetParent<DisplaySettingsService>();
        Title = "Potwierdzenie ustawień wyświetlania";
        OkButtonText = "Zachowaj ustawienia";
        CancelButtonText = "Przywróć poprzednie";
        Transient = true;
        Exclusive = true;
        Unresizable = true;
        DialogHideOnOk = false;
        Confirmed += _settings.Confirm;
        Canceled += _settings.Revert;

        _notice = new AcceptDialog
        {
            Visible = false,
            Title = "Ustawienia wyświetlania",
            Transient = true,
            Exclusive = true
        };
        Callable.From(() => _settings.AddChild(_notice)).CallDeferred();
        _settings.PreviewTick += OnPreviewTick;
        _settings.PreviewEnded += OnPreviewEnded;
        GetTree().Root.SizeChanged += Recenter;
    }

    private void OnPreviewTick(int remaining)
    {
        if (_remaining != remaining)
        {
            _remaining = remaining;
            DialogText = $"Zachować nowe ustawienia wyświetlania?\nPrzywrócenie za {remaining} s.";
        }
        if (Visible)
            return;
        PopupCentered();
        GetCancelButton().GrabFocus();
    }

    private void OnPreviewEnded(string message)
    {
        var wasVisible = Visible;
        Hide();
        _remaining = 0;
        if (wasVisible && message.Length > 0)
        {
            _notice.DialogText = message;
            _notice.PopupCentered();
        }
    }

    private void Recenter()
    {
        if (Visible)
            PopupCentered();
    }
}
