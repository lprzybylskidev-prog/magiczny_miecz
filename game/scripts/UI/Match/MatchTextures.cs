#nullable enable

using System.Collections.Generic;
using Godot;

namespace MagicznyMiecz;

internal sealed class MatchTextures
{
    private readonly Dictionary<string, Texture2D?> _textures = [];

    public Texture2D? Read(string? path)
    {
        if (path is null)
            return null;
        if (_textures.TryGetValue(path, out var cached))
            return cached;

        var texture = CardPreview.LoadImage(path);
        using var image = texture?.GetImage();
        if (image is not null && !image.IsEmpty() && !image.IsCompressed() && image.GenerateMipmaps() == Error.Ok)
            texture = ImageTexture.CreateFromImage(image);
        _textures[path] = texture;
        return texture;
    }
}
