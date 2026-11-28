#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace MagicznyMiecz.Gameplay;

internal static class MatchBoardGeometry
{
    public static IReadOnlyList<BoardSetup> Freeze(IReadOnlyList<BoardSetup>? configured, IEnumerable<BoardSpace> spaces)
    {
        if (configured is null)
            return [];
        var boards = new Dictionary<string, BoardSetup>(StringComparer.Ordinal);
        var byBoard = spaces.ToLookup(space => space.Board);
        foreach (var board in configured)
        {
            if (board is null || string.IsNullOrWhiteSpace(board.Id) || string.IsNullOrWhiteSpace(board.Name) ||
                string.IsNullOrWhiteSpace(board.Image) || board.Width <= 0 || board.Height <= 0 || board.Rings is null ||
                board.Rings.Any(string.IsNullOrWhiteSpace) || board.Rings.Distinct().Count() != board.Rings.Count ||
                !byBoard.Contains(board.Id) || board.Rings.Any(ring => !byBoard[board.Id].Any(space => space.Area == ring)) ||
                !boards.TryAdd(board.Id, board with { Rings = Array.AsReadOnly(board.Rings.ToArray()) }))
                throw new ArgumentException($"Invalid board geometry: '{board?.Id}'.");
        }

        foreach (var group in byBoard)
        {
            if (group.Key is not { } id || !boards.ContainsKey(id))
                throw new ArgumentException($"Field '{group.First().Id}' references unavailable board '{group.Key}'.");
            foreach (var field in group)
                if (field.Pawn is not { } pawn || field.Polygon is not { Count: >= 3 } polygon ||
                    !Contains(polygon, pawn))
                    throw new ArgumentException($"Field '{field.Id}' has an outline that does not enclose its pawn.");
        }
        return Array.AsReadOnly(boards.Values.ToArray());
    }

    public static bool InBounds(BoardPoint? point) =>
        point is { X: >= 0 and <= 1, Y: >= 0 and <= 1 };

    private static bool Contains(IReadOnlyList<BoardPoint> polygon, BoardPoint point)
    {
        var inside = false;
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Count];
            if ((a.Y > point.Y) != (b.Y > point.Y) &&
                point.X < a.X + (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y))
                inside = !inside;
        }
        return inside;
    }
}
