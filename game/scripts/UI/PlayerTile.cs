#nullable enable

using System;
using Godot;

namespace MagicznyMiecz;

public partial class PlayerTile : PanelContainer
{
    private LineEdit _name = null!;
    private Label _error = null!;
    private Button _draw = null!;
    private Button _remove = null!;
    private CardPreview _portrait = null!;

    internal Button PickButton { get; private set; } = null!;
    public event Action<string>? NameSubmitted;
    public event Action? PickRequested;
    public event Action? DrawRequested;
    public event Action? RemoveRequested;

    public override void _Ready()
    {
        _name = GetNode<LineEdit>("%PlayerName");
        _error = GetNode<Label>("%NameError");
        _draw = GetNode<Button>("%Draw");
        _remove = GetNode<Button>("%Remove");
        _portrait = GetNode<CardPreview>("%Portrait");
        PickButton = GetNode<Button>("%Pick");

        _name.TextSubmitted += SubmitName;
        _name.FocusExited += () => SubmitName(_name.Text);
        _name.TextChanged += _ => ShowNameError(null);
        PickButton.Pressed += () => PickRequested?.Invoke();
        _draw.Pressed += () => DrawRequested?.Invoke();
        _remove.Pressed += () => RemoveRequested?.Invoke();
    }

    private void SubmitName(string value)
    {
        if (IsInsideTree() && value != _name.TooltipText)
            NameSubmitted?.Invoke(value);
    }

    internal void EditName(string name)
    {
        _name.Text = name;
        _name.TooltipText = name;
    }

    internal void ShowNameError(string? message)
    {
        _error.Text = message ?? "";
        _error.Visible = message is not null;
    }

    internal void ShowCharacter(string? name, string? image, bool canDraw, bool canRemove)
    {
        GetNode<Label>("%Character").Text = name ?? "Nie wybrano postaci";
        _portrait.Visible = name is not null;
        _portrait.SetImage(image);
        PickButton.Text = name is null ? "Wybierz postać" : "Zmień postać";
        _draw.Disabled = !canDraw;
        _remove.Disabled = !canRemove;
    }
}
