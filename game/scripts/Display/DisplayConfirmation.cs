#nullable enable

using Godot;

namespace MagicznyMiecz;

internal sealed partial class DisplayConfirmation : Node
{
    private DisplaySettingsService _settings = null!;
    private ConfirmationModal _modal = null!;
    private AcceptDialog _notice = null!;
    private int? _remaining;
    private bool _previewVisible;

    public override void _Ready()
    {
        _settings = GetParent<DisplaySettingsService>();
        _modal = GD.Load<PackedScene>("res://scenes/ui/confirmation_modal.tscn").Instantiate<ConfirmationModal>();
        _modal.Name = "DisplayConfirmation";
        AddChild(_modal);
        _modal.Confirmed += _settings.Confirm;
        _modal.Canceled += _settings.Revert;

        _notice = new AcceptDialog
        {
            Visible = false,
            Title = "Ustawienia wyświetlania",
            Transient = true,
            Exclusive = true
        };
        AddChild(_notice);
        _settings.PreviewTick += OnPreviewTick;
        _settings.PreviewEnded += OnPreviewEnded;
        GetTree().Root.SizeChanged += _modal.Recenter;
    }

    public override void _ExitTree()
    {
        _settings.PreviewTick -= OnPreviewTick;
        _settings.PreviewEnded -= OnPreviewEnded;
        GetTree().Root.SizeChanged -= _modal.Recenter;
    }

    private void OnPreviewTick(int? remaining)
    {
        if (_previewVisible && _remaining == remaining)
            return;

        var becameReady = _previewVisible && _remaining is null && remaining is not null;
        _previewVisible = true;
        _remaining = remaining;
        var message = remaining is int seconds
            ? $"Zachować nowe ustawienia wyświetlania?\nPrzywrócenie za {seconds} s."
            : "Czekam na zastosowanie ustawień przez system…";
        if (remaining is not null && _settings.AdjustedWindowSize is { } size)
            message += $"\nSystem ustawił okno w rozmiarze {size.X} × {size.Y}.";
        _modal.Present("Potwierdzenie ustawień wyświetlania", message, "Zachowaj ustawienia", "Przywróć poprzednie");
        _modal.GetOkButton().Disabled = remaining is null;
        if (becameReady)
            _modal.Recenter();
    }

    private void OnPreviewEnded(string message)
    {
        var hadPreview = _previewVisible;
        _previewVisible = false;
        _modal.Dismiss();
        if (hadPreview && message.Length > 0)
        {
            _notice.DialogText = message;
            _notice.PopupCentered();
        }
    }
}
