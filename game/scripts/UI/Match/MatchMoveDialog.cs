#nullable enable

using System;
using System.Linq;
using Godot;
using MagicznyMiecz.Presentation;

namespace MagicznyMiecz;

internal sealed partial class MatchMoveDialog : ConfirmationDialog
{
    private OptionButton _players = null!;
    private OptionButton _mode = null!;
    private LocalMatchSession? _session;
    private string _field = "";

    public event Action<string>? Moved;

    public override void _Ready()
    {
        _players = GetNode<OptionButton>("%MovePlayer");
        _mode = GetNode<OptionButton>("%MoveMode");
        _players.ItemSelected += _ => UpdateActions();
        Confirmed += Move;
    }

    public void Present(string field, LocalMatchSession session)
    {
        if (session.View is not { } view)
            return;
        _session = session;
        _field = field;
        Title = session.Fields[field].Name;
        _players.Clear();
        foreach (var (player, index) in view.Players.Select((player, index) => (player, index)))
            if (session.CanDevelopmentMove(index, field, explore: false))
                _players.AddItem(player.State.Name, index);
        if (_players.ItemCount == 0)
            return;
        _players.Select(0);
        _mode.Select(0);
        UpdateActions();
        PopupCentered(new Vector2I(430, 170));
        _players.GrabFocus();
    }

    private void UpdateActions()
    {
        var canExplore = _session?.CanDevelopmentMove(_players.GetSelectedId(), _field, explore: true) == true;
        _mode.SetItemDisabled(1, !canExplore);
        if (!canExplore)
            _mode.Select(0);
    }

    private void Move()
    {
        if (_session?.DevelopmentMove(_players.GetSelectedId(), _field, _mode.Selected == 1) != true)
            return;
        Hide();
        Moved?.Invoke(_field);
    }
}
