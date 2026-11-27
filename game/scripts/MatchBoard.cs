#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

public partial class MatchBoard : Control
{
    private static readonly Color FinishColor = new("#ffdb76");
    private static readonly Color MoveColor = new("#a4ffdf");
    private static readonly Color[] PlayerColors = { new("#abdcff"), new("#ffc2b3"), new("#b9e4a3"), new("#f6d683"), new("#dab5f2"), new("#88ded7") };

    private MatchSetup? _setup;
    private Texture2D? _texture;
    private Dictionary<string, BoardSpace> _spaces = new();
    private LocalMatch? _match;

    public void SetMatch(LocalMatch match, MatchSetup setup)
    {
        if (!ReferenceEquals(_setup, setup))
        {
            _setup = setup;
            _texture = Bootstrap.LoadAssetTexture(setup.BoardImage);
            _spaces = setup.Spaces.ToDictionary(space => space.Id, StringComparer.Ordinal);
        }

        _match = match;
        Visible = _texture is not null;
        QueueRedraw();
    }

    public override void _Ready() => Resized += QueueRedraw;

    public override void _Draw()
    {
        if (_texture is null || _match is null || Size.X <= 0 || Size.Y <= 0)
            return;

        var unit = 1 / GetWindow().ContentScaleFactor;
        var imageSize = _texture.GetSize();
        var scale = Math.Min(Size.X / imageSize.X, Size.Y / imageSize.Y);
        var board = new Rect2((Size - imageSize * scale) / 2, imageSize * scale);
        DrawTextureRect(_texture, board, false);

        foreach (var finish in _spaces.Values.Where(space => space.IsFinish))
            if (PointOnBoard(finish.Pawn, board) is { } position)
                DrawRing(position, 18 * unit, FinishColor, unit);

        foreach (var destination in _match.Destinations)
            if (PointOnBoard(destination.Pawn, board) is { } position)
                DrawRing(position, 23 * unit, MoveColor, unit);

        var players = _match.Players;
        for (var index = 0; index < players.Count; index++)
        {
            if (!_spaces.TryGetValue(players[index].SpaceId, out var space)
                || PointOnBoard(space.Pawn, board) is not { } position)
                continue;

            var group = Enumerable.Range(0, players.Count).Where(slot => players[slot].SpaceId == space.Id).ToArray();
            if (group.Length > 1)
            {
                var angle = Mathf.Tau * Array.IndexOf(group, index) / group.Length;
                position += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (group.Length > 3 ? 26 : 16) * unit;
            }
            DrawCircle(position, 13 * unit, Colors.Black, antialiased: true);
            DrawCircle(position, 10 * unit, PlayerColors[index], antialiased: true);
            var font = GetThemeDefaultFont();
            var label = (index + 1).ToString();
            var fontSize = Mathf.RoundToInt(14 * unit);
            var halfWidth = font.GetStringSize(label, fontSize: fontSize).X / 2;
            DrawString(font, position + new Vector2(-halfWidth, 5 * unit), label, fontSize: fontSize, modulate: Colors.Black);
        }
    }

    private void DrawRing(Vector2 position, float radius, Color color, float unit)
    {
        DrawArc(position, radius, 0, Mathf.Tau, 48, Colors.Black, 6 * unit, true);
        DrawArc(position, radius, 0, Mathf.Tau, 48, color, 3 * unit, true);
    }

    private static Vector2? PointOnBoard(BoardPoint? point, Rect2 board) =>
        point is { X: >= 0 and <= 1, Y: >= 0 and <= 1 }
            ? board.Position + board.Size * new Vector2(point.X, point.Y)
            : null;
}
