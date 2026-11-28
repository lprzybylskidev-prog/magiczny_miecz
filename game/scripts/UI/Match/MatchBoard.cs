#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MagicznyMiecz.Gameplay;

namespace MagicznyMiecz;

internal sealed partial class MatchBoard : Control
{
    private readonly record struct Camera(Vector2 Center, float Zoom);
    private static readonly Camera WholeBoard = new(new Vector2(0.5f, 0.5f), 1);
    private const float Perspective = 0.23f;
    private const int PawnsPerRow = 3;
    private readonly Dictionary<string, Camera> _manualViews = [];
    private readonly MatchTextures _images = new();
    private readonly Dictionary<int, Rect2> _pawnPositions = [];
    private readonly Dictionary<int, PawnMotion> _motions = [];
    private sealed record PawnMotion(Vector2[] Path, float Progress = 0)
    {
        public Vector2 Position
        {
            get
            {
                var step = Math.Min(Path.Length - 2, (int)Progress);
                return Path[step].Lerp(Path[step + 1], Mathf.SmoothStep(0, 1, Progress - step));
            }
        }
    }
    private float _transition = 1;
    private BoardSetup? _board;
    private MatchFieldView[] _fields = [];
    private MatchPerspective? _match;
    private IReadOnlyList<int> _colours = [];
    private HashSet<string> _targets = [];
    private Camera _current = WholeBoard;
    private Camera _destination = WholeBoard;
    private float _speed = 1;
    private float _hoverTime;
    private string? _hover;
    private string? _stackHover;
    private string? _selected;
    private bool _dragging;
    private float _dragScale;
    private float _zoomScale;
    private float _keyScale;
    private bool _edgePan;

    public string? BoardId => _board?.Id;
    public event Action<string?, bool>? Selected;
    public event Action<string>? StackOpened;
    public event Action<int, bool>? PawnSelected;
    public event Action<string?>? Hovered;
    public event Action? ManualCamera;
    public event Action? CenterPlayer;
    public event Action? Follow;
    public event Action<int>? RingRequested;

    public override void _Ready()
    {
        var settings = new MatchPreferences();
        _dragScale = (float)settings.Read("drag_scale", 1d).AsDouble();
        _zoomScale = (float)settings.Read("zoom_scale", 1d).AsDouble();
        _keyScale = (float)settings.Read("key_pan_scale", 1d).AsDouble();
        _edgePan = settings.Read("edge_pan", false).AsBool();
        ClipContents = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        FocusMode = FocusModeEnum.All;
        Resized += QueueRedraw;
        MouseExited += CancelHover;
    }

    public void Present(MatchPerspective match, IReadOnlyList<int> colours, string? selected, float speed, IEnumerable<MatchEvent>? events = null)
    {
        _match = match;
        _colours = colours;
        _selected = selected;
        _speed = speed;
        if (speed == 0)
        {
            _motions.Clear();
            _transition = 1;
        }
        if (events is not null)
            foreach (var entry in events.Where(entry => entry.Kind == MatchEventKind.Moved))
            {
                var path = new[] { entry.PreviousField }.Concat(entry.Route ?? [entry.Field!])
                    .Select(id => _fields.FirstOrDefault(field => field.Id == id)?.Pawn)
                    .ToArray();
                if (speed > 0 && path.Length > 1 && path.All(point => point is not null))
                {
                    var points = path.Select(point => Point(point!));
                    if (_motions.TryGetValue(entry.Player, out var running))
                        points = new[] { running.Position }.Concat(running.Path.Skip((int)running.Progress + 1)).Concat(points.Skip(1));
                    _motions[entry.Player] = new(points.ToArray());
                }
            }
        _targets = match.Actions.Select(action => action.Target?.Field).OfType<string>().ToHashSet();
        QueueRedraw();
    }

    public void ClearPerspective()
    {
        _match = null;
        _selected = null;
        _targets.Clear();
        _motions.Clear();
        _pawnPositions.Clear();
        CancelHover();
    }

    public void Open(BoardSetup board, IEnumerable<MatchFieldView> fields, bool restoreManualView = false)
    {
        if (_board?.Id == board.Id)
        {
            if (restoreManualView)
                RestoreManualView();
            return;
        }
        _transition = _board is null || _speed == 0 ? 1 : 0;
        _pawnPositions.Clear();
        _motions.Clear();
        _board = board;
        _fields = fields.Where(field => field.Board == board.Id).ToArray();
        RestoreManualView();
        _current = _destination;
        CancelHover();
        QueueRedraw();
    }

    private void RestoreManualView()
    {
        if (_board is { } board)
            _destination = _manualViews.GetValueOrDefault(board.Id, WholeBoard);
    }

    public Texture2D? FieldPreview(MatchFieldView field, BoardSetup board)
    {
        if (field.Polygon.Count == 0 || Image(board.Image) is not { } image)
            return null;
        var bounds = Bounds(field.Polygon.Select(point => Point(point) * image.GetSize()));
        return new AtlasTexture { Atlas = image, Region = bounds };
    }

    public void Fit() => MoveCamera(WholeBoard, true);
    public void Zoom(float factor) => ZoomAt(Size / 2, factor);
    public void Center(MatchFieldView field, bool manual)
    {
        if (field.Pawn is { } point)
            MoveCamera(new(Project(Point(point)), 3), manual);
    }
    public void Ring(string area)
    {
        var points = _fields.Where(field => field.Area == area).SelectMany(field => field.Polygon)
            .Select(point => Project(Point(point))).ToArray();
        if (points.Length < 3)
            return;
        var bounds = Bounds(points);
        MoveCamera(new(bounds.GetCenter(), Math.Clamp(0.86f / Math.Max(bounds.Size.X, bounds.Size.Y), 1, 8)), true);
    }

    public override void _Process(double delta)
    {
        if (_edgePan && IsVisibleInTree() && GetGlobalRect().HasPoint(GetGlobalMousePosition()) &&
            GetViewport().GuiGetHoveredControl() == this)
        {
            var mouse = GetLocalMousePosition();
            var direction = new Vector2(mouse.X < 12 ? -1 : mouse.X > Size.X - 12 ? 1 : 0,
                mouse.Y < 12 ? -1 : mouse.Y > Size.Y - 12 ? 1 : 0);
            if (direction != Vector2.Zero)
                Pan(direction * (float)delta * 370 * _keyScale);
        }
        if (HasFocus() && IsVisibleInTree())
        {
            var arrows = Input.GetVector(MatchInput.PanLeft, MatchInput.PanRight, MatchInput.PanUp, MatchInput.PanDown);
            if (arrows != Vector2.Zero)
                Pan(arrows * (float)delta * 440 * _keyScale);
        }
        if (_motions.Count > 0)
        {
            foreach (var (player, motion) in _motions.ToArray())
            {
                var progress = motion.Progress + (float)delta * _speed * 5.5f;
                if (progress >= motion.Path.Length - 1)
                    _motions.Remove(player);
                else
                    _motions[player] = motion with { Progress = progress };
            }
            QueueRedraw();
        }
        if (_transition < 1)
        {
            _transition = Math.Min(1, _transition + (float)delta * _speed * 5);
            QueueRedraw();
        }
        if (_current != _destination)
        {
            var weight = _speed <= 0 ? 1f : 1 - Mathf.Exp(-16f * _speed * (float)delta);
            _current = _current.Center.DistanceSquaredTo(_destination.Center) < 0.000001f &&
                Math.Abs(_current.Zoom - _destination.Zoom) < 0.001f ? _destination :
                new(_current.Center.Lerp(_destination.Center, weight), Mathf.Lerp(_current.Zoom, _destination.Zoom, weight));
            QueueRedraw();
        }
        if (_hover is not null && _hoverTime > 0)
        {
            _hoverTime -= (float)delta;
            if (_hoverTime <= 0)
                Hovered?.Invoke(_hover);
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseMotion motion)
        {
            if (_dragging || Input.IsActionPressed(MatchInput.PanDrag, exactMatch: true))
                Pan(-motion.Relative * _dragScale);
            var field = FieldAt(motion.Position);
            var stack = StackAt(motion.Position);
            if (_hover != field || _stackHover != stack)
            {
                _hover = field;
                _stackHover = stack;
                _hoverTime = 0.45f;
                Hovered?.Invoke(null);
                QueueRedraw();
            }
            return;
        }
        if (input is InputEventMouseButton button)
        {
            if (input.IsAction(MatchInput.PanDrag, exactMatch: true))
                _dragging = button.Pressed;
            else if (!button.Pressed)
                return;
            else if (input.IsActionPressed(MatchInput.ZoomIn, exactMatch: true))
                ZoomAt(button.Position, Mathf.Pow(1.18f, _zoomScale));
            else if (input.IsActionPressed(MatchInput.ZoomOut, exactMatch: true))
                ZoomAt(button.Position, Mathf.Pow(1 / 1.18f, _zoomScale));
            else if (input.IsActionPressed(MatchInput.CenterField, exactMatch: true) && FieldAt(button.Position) is { } center)
                Center(_fields.First(field => field.Id == center), true);
            else if (button.ButtonIndex == MouseButton.Left)
            {
                GrabFocus();
                if (StackAt(button.Position) is { } stack)
                    StackOpened?.Invoke(stack);
                else if (!button.DoubleClick && PawnAt(button.Position) is { } pawn)
                    PawnSelected?.Invoke(pawn, false);
                else if (button.DoubleClick && FieldAt(button.Position) is { } field && !_targets.Contains(field) &&
                    PawnAt(button.Position) is { } character)
                    PawnSelected?.Invoke(character, true);
                else
                    Selected?.Invoke(FieldAt(button.Position), button.DoubleClick);
            }
            else if (!CameraCommand(input))
                return;
            AcceptEvent();
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!IsVisibleInTree() || !input.IsPressed() || input is InputEventMouseButton && !HasFocus())
            return;
        if (CameraCommand(input))
            GetViewport().SetInputAsHandled();
    }

    private bool CameraCommand(InputEvent input)
    {
        bool Pressed(string name) => input.IsActionPressed(name, exactMatch: true);
        if (Pressed(MatchInput.Fit))
            Fit();
        else if (Pressed(MatchInput.Center))
            CenterPlayer?.Invoke();
        else if (Pressed(MatchInput.CenterField) && FieldAt(GetLocalMousePosition()) is { } field)
            Center(_fields.First(entry => entry.Id == field), true);
        else if (Pressed(MatchInput.Follow))
            Follow?.Invoke();
        else if (Pressed(MatchInput.ZoomIn))
            Zoom(1.2f);
        else if (Pressed(MatchInput.ZoomOut))
            Zoom(1 / 1.2f);
        else
        {
            for (var index = 0; index < 9; index++)
                if (Pressed(MatchInput.Ring(index)))
                {
                    RingRequested?.Invoke(index);
                    return true;
                }
            return false;
        }
        return true;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("11161d"));
        if (_board is null)
            return;
        if (Image(_board.Image) is { } texture)
            DrawArtwork(texture);
        _pawnPositions.Clear();
        foreach (var field in _fields)
        {
            var selected = field.Id == _selected;
            var target = _targets.Contains(field.Id);
            if (field.Polygon.Count < 3 || !selected && !target && field.Id != _hover)
                continue;
            var polygon = field.Polygon.Select(point => ToScreen(Point(point))).ToArray();
            var tint = selected ? new Color("f4c166") : target ? new Color("86d9c8") : new Color("ffffff");
            DrawColoredPolygon(polygon, new Color(tint, selected || target ? 0.25f : 0.15f));
            DrawPolyline([.. polygon, polygon[0]], tint, selected || target ? 2 : 1, true);
        }
        if (_match is not { } match)
            return;
        foreach (var group in match.Players.Select((entry, index) => (entry, index)).GroupBy(item => item.entry.State.SpaceId))
        {
            var field = _fields.FirstOrDefault(field => field.Id == group.Key);
            if (field?.Pawn is not { } pawn)
                continue;
            var width = PawnWidth;
            var center = ToScreen(Point(pawn));
            var occupants = group.ToArray();
            for (var index = 0; index < occupants.Length; index++)
            {
                var item = occupants[index];
                var row = index / PawnsPerRow;
                var columns = Math.Min(PawnsPerRow, occupants.Length - row * PawnsPerRow);
                var offset = new Vector2((index % PawnsPerRow - (columns - 1) / 2f) * (width + 5),
                    row * (width * 1.16f + 5));
                var position = _motions.TryGetValue(item.index, out var motion)
                    ? ToScreen(motion.Position) : center;
                var rect = new Rect2(position + offset - new Vector2(width / 2, width * 0.58f), new Vector2(width, width * 1.16f));
                _pawnPositions[item.index] = rect;
                var colour = PlayerColours.At(_colours[item.index]);
                DrawRect(rect.Grow(2), colour);
                if (Image(item.entry.Character?.Image) is { } portrait)
                    DrawTextureRect(portrait, rect, false);
                else
                    DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(3, 14), (item.index + 1).ToString(),
                        fontSize: 12, modulate: new Color("18212d"));
            }
        }
        foreach (var field in _fields)
        {
            if (!match.Stacks.TryGetValue(field.Id, out var stack) || field.Pawn is null)
                continue;
            var marker = StackBounds(field);
            DrawRect(marker, new Color("222c3a"));
            DrawRect(marker, field.Id == _stackHover ? Colors.White : new Color("a7b6c8"), false, 1);
            DrawString(ThemeDB.FallbackFont, marker.Position + new Vector2(5, marker.Size.Y - 5),
                stack.Count.ToString(), fontSize: 14);
        }
    }

    private void DrawArtwork(Texture2D texture)
    {
        const int strips = 20;
        var tint = new[] { new Color(1, 1, 1, _transition) };
        for (var index = 0; index < strips; index++)
        {
            var top = (float)index / strips;
            var bottom = (float)(index + 1) / strips;
            Vector2[] uv = [new(0, top), new(1, top), new(1, bottom), new(0, bottom)];
            DrawPolygon(uv.Select(ToScreen).ToArray(), tint, uv, texture);
        }
    }

    private Rect2 StackBounds(MatchFieldView field)
    {
        var marker = Math.Clamp(14 + _current.Zoom * 3, 18, 32);
        var center = ToScreen(Point(field.Pawn!));
        return new Rect2(center - new Vector2(marker / 2, PawnWidth * 0.58f + marker + 5), new Vector2(marker, marker));
    }

    private float PawnWidth => Math.Clamp(FitSize.X * _current.Zoom * 0.045f, 16, 58);

    private string? StackAt(Vector2 position) => _match is { } match ? _fields.FirstOrDefault(field =>
        field.Pawn is not null && match.Stacks.ContainsKey(field.Id) && StackBounds(field).HasPoint(position))?.Id : null;

    private string? FieldAt(Vector2 position)
    {
        var projected = _current.Center + (position - Size / 2) / (FitSize * _current.Zoom);
        var point = Unproject(projected);
        return _fields.FirstOrDefault(field => field.Polygon.Count >= 3 &&
            Geometry2D.IsPointInPolygon(point, field.Polygon.Select(Point).ToArray()))?.Id;
    }

    private void Pan(Vector2 amount) => MoveCamera(_destination with
    {
        Center = _destination.Center + amount / (FitSize * _destination.Zoom)
    }, true);

    private void ZoomAt(Vector2 position, float factor)
    {
        var zoom = Math.Clamp(_destination.Zoom * factor, 0.8f, 8);
        var offset = (position - Size / 2) / FitSize;
        MoveCamera(new(_destination.Center + offset * (1 / _destination.Zoom - 1 / zoom), zoom), true);
    }

    private void MoveCamera(Camera camera, bool manual)
    {
        if (_board is null)
            return;
        _destination = camera with { Center = camera.Center.Clamp(-0.15f, 1.15f) };
        if (manual)
        {
            _manualViews[_board.Id] = _destination;
            ManualCamera?.Invoke();
        }
    }

    private void CancelHover()
    {
        _dragging = false;
        _hover = null;
        _stackHover = null;
        Hovered?.Invoke(null);
        QueueRedraw();
    }

    private Vector2 FitSize
    {
        get
        {
            var aspect = _board is { } board ? (float)board.Width / board.Height / 0.84f : 1;
            var width = Math.Max(1, Math.Min(Size.X - 12, (Size.Y - 12) * aspect));
            return new(width, width / aspect);
        }
    }

    private static Vector2 Project(Vector2 point)
    {
        var width = (1 - Perspective) + Perspective * point.Y;
        return new((point.X - 0.5f) * width + 0.5f, point.Y);
    }

    private static Vector2 Unproject(Vector2 point)
    {
        var width = (1 - Perspective) + Perspective * point.Y;
        return new((point.X - 0.5f) / width + 0.5f, point.Y);
    }

    private Vector2 ToScreen(Vector2 point) => Size / 2 + (Project(point) - _current.Center) * FitSize * _current.Zoom;
    private static Vector2 Point(BoardPoint point) => new(point.X, point.Y);
    private static Rect2 Bounds(IEnumerable<Vector2> points)
    {
        using var iterator = points.GetEnumerator();
        iterator.MoveNext();
        var result = new Rect2(iterator.Current, Vector2.Zero);
        while (iterator.MoveNext())
            result = result.Expand(iterator.Current);
        return result;
    }

    private int? PawnAt(Vector2 point) => _pawnPositions.Where(entry => entry.Value.HasPoint(point))
        .Select(entry => (int?)entry.Key).LastOrDefault();
    public Vector2? PawnPosition(int player) => _pawnPositions.TryGetValue(player, out var position) ? position.GetCenter() : null;
    public Vector2? StackPosition(string field) => _fields.FirstOrDefault(entry => entry.Id == field && entry.Pawn is not null)
        is { } entry ? StackBounds(entry).GetCenter() : null;

    private Texture2D? Image(string? path) => _images.Read(path);
}
