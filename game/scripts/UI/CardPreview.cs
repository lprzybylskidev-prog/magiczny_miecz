#nullable enable

using System;
using System.IO;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

public partial class CardPreview : PanelContainer
{
    public void SetImage(string? path)
    {
        var artwork = GetNode<TextureRect>("%Artwork");
        artwork.Texture = LoadImage(path);
        artwork.Visible = artwork.Texture is not null;
        GetNode<Label>("%MissingImage").Visible = !artwork.Visible;
    }

    private static Texture2D? LoadImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Split('/').Any(part => part is "" or "." or ".."))
            return null;

        var extension = Path.GetExtension(path);
        if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase))
            return null;

        var resource = $"res://assets/{path}";
        return ResourceLoader.Exists(resource, "Texture2D") ? GD.Load<Texture2D>(resource) : null;
    }
}
