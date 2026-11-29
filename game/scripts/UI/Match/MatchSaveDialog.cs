#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed partial class MatchSaveDialog : ConfirmationDialog
{
    private LineEdit _name = null!;
    private OptionButton _target = null!;
    private Label _message = null!;
    private IReadOnlyList<MatchSaveInfo> _existing = [];
    private Control? _origin;

    public event Action<Guid?, string>? SaveRequested;

    public override void _Ready()
    {
        _name = GetNode<LineEdit>("%SaveName");
        _target = GetNode<OptionButton>("%SaveTarget");
        _message = GetNode<Label>("%SaveError");
        _target.ItemSelected += index => _name.Text = index <= 0 ? "" : _existing[(int)index - 1].Name;
        Confirmed += Submit;
        _name.TextSubmitted += _ => Submit();
        Canceled += Close;
    }

    public void Present(IReadOnlyList<MatchSaveInfo> existing, string? rename = null)
    {
        _origin = GetParent().GetViewport().GuiGetFocusOwner();
        _existing = existing;
        _target.Clear();
        _target.AddItem("Nowy zapis");
        foreach (var save in existing)
            _target.AddItem(save.Name);
        _target.Select(0);
        _target.Visible = rename is null;
        _target.Disabled = existing.Count == 0;
        _name.Text = rename ?? "";
        _message.Text = "";
        Resume();
    }

    public void Resume()
    {
        PopupCentered(new Vector2I(350, 208));
        _name.GrabFocus();
    }

    public void Report(string message) => _message.Text = message;

    public void Close()
    {
        Hide();
        if (IsInstanceValid(_origin) && _origin!.IsVisibleInTree())
            _origin.GrabFocus();
        _origin = null;
    }

    private void Submit()
    {
        var name = _name.Text.Trim();
        if (!MatchSaveStore.ValidName(name))
        {
            Report("Podaj nazwę zapisu do 120 znaków.");
            return;
        }
        SaveRequested?.Invoke(_target.Selected == 0 ? null : _existing[_target.Selected - 1].Id, name);
    }
}
