#nullable enable

using System;
using System.IO;
using System.Linq;
using Godot;

namespace MagicznyMiecz;

public partial class CardPreview : PanelContainer
{
    public void SetImage(string? path) => SetTexture(LoadImage(path));

    internal void SetTexture(Texture2D? texture, float angle = 0)
    {
        var artwork = GetNode<TextureRect>("%Artwork");
        artwork.Texture = texture;
        artwork.Rotation = angle;
        void FitRotation()
        {
            artwork.PivotOffset = artwork.Size / 2;
            var source = texture?.GetSize() ?? Vector2.One;
            if (artwork.Size.X <= 0 || artwork.Size.Y <= 0 || source.X <= 0 || source.Y <= 0)
                return;
            var contain = Mathf.Min(artwork.Size.X / source.X, artwork.Size.Y / source.Y);
            var cosine = Mathf.Abs(Mathf.Cos(angle));
            var sine = Mathf.Abs(Mathf.Sin(angle));
            var rotated = new Vector2(source.X * cosine + source.Y * sine, source.X * sine + source.Y * cosine);
            artwork.Scale = Vector2.One * Mathf.Min(1, Mathf.Min(artwork.Size.X / rotated.X, artwork.Size.Y / rotated.Y) / contain);
        }
        if (angle != 0)
        {
            artwork.Resized += FitRotation;
            FitRotation();
        }
        artwork.Visible = artwork.Texture is not null;
        GetNode<Label>("%MissingImage").Visible = !artwork.Visible;
    }

    internal static Texture2D? LoadImage(string? path)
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
