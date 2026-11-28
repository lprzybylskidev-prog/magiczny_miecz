#nullable enable

using System;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal static class MatchControls
{
    public static void Clear(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }

    public static Label Text(Node parent, string text, string variation = "")
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ThemeTypeVariation = variation
        };
        parent.AddChild(label);
        return label;
    }

    public static Button Button(Node parent, string text, Action pressed, string? tooltip = null)
    {
        var button = new Button
        {
            Text = text,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            TooltipText = tooltip ?? text,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    public static CardPreview Preview(Node parent, string? image, float width, float height, Texture2D? texture = null, float angle = 0)
    {
        var preview = GD.Load<PackedScene>("res://scenes/ui/card_preview.tscn").Instantiate<CardPreview>();
        preview.CustomMinimumSize = new Vector2(width, height);
        parent.AddChild(preview);
        if (texture is not null)
            preview.SetTexture(texture, angle);
        else
            preview.SetImage(image);
        return preview;
    }

    public static void MakePassive(Node node)
    {
        if (node is Control control)
            control.MouseFilter = Control.MouseFilterEnum.Ignore;
        foreach (var child in node.GetChildren())
            MakePassive(child);
    }

    public static string Phase(TurnPhase phase) => phase switch
    {
        TurnPhase.Handoff => "Przekazanie kontroli",
        TurnPhase.Roll => "Przed ruchem",
        TurnPhase.Move => "Wybór pola",
        TurnPhase.Resolve => "Badanie pola",
        TurnPhase.Encounter => "Spotkanie",
        TurnPhase.End => "Koniec tury",
        TurnPhase.Finished => "Wynik",
        TurnPhase.SpellReaction => "Reakcja na zaklęcie",
        _ => phase.ToString(),
    };
}
