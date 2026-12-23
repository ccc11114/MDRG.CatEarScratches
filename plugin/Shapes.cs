using System;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Live2D.Cubism.Rendering;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CatEarScratches;

// Coordinates glued to the head: (0, 0) is the lower left corner of the game's head pat area, (1, 1) is the upper right one.
// The tip of an ear has the same coordinates here no matter how the head is turned.
internal readonly struct HeadFrame
{
    private readonly Point _corner, _right, _up;
    private readonly float _size;

    public HeadFrame(Il2CppStructArray<Vector3> area)
    {
        Vector3 lowerLeft = area[0], lowerRight = area[0], upperLeft = area[0];
        for (int i = 1; i < area.Length; i++)
        {
            var p = area[i];
            if (p.x + p.y < lowerLeft.x + lowerLeft.y) lowerLeft = p;
            if (p.x - p.y > lowerRight.x - lowerRight.y) lowerRight = p;
            if (p.y - p.x > upperLeft.y - upperLeft.x) upperLeft = p;
        }
        _corner = new Point(lowerLeft.x, lowerLeft.y);
        _right = new Point(lowerRight.x, lowerRight.y) - _corner;
        _up = new Point(upperLeft.x, upperLeft.y) - _corner;
        _size = _right.X * _up.Y - _right.Y * _up.X;
    }

    public bool Valid => Math.Abs(_size) > 1e-10f;

    public Point ToHead(Vector3 vertex)
    {
        var p = new Point(vertex.x, vertex.y) - _corner;
        return new Point((p.X * _up.Y - p.Y * _up.X) / _size, (_right.X * p.Y - _right.Y * p.X) / _size);
    }

    public Point FromHead(Point p) => _corner + _right * p.X + _up * p.Y;
}

// One drawable of the model (a piece of the hand or of an ear) that we can draw differently from the game.
internal sealed class Shape
{
    private readonly CubismRenderer _renderer;
    private Vector3[] _game;            // the vertices as the game wants them
    private bool _painted;              // the mesh holds our vertices now
    private float _gameOpacity;
    private float? _ourOpacity;

    public Shape(Live2DController.Live2DControllerPart part) => _renderer = part.CubismRenderer;

    public IntPtr Id => _renderer.Pointer;

    public void Remember(Il2CppStructArray<Vector3> vertices)
    {
        if (_game == null) _game = new Vector3[vertices.Length];
        for (int i = 0; i < _game.Length; i++) _game[i] = vertices[i];
    }

    public Point[] Read(HeadFrame head)
    {
        if (_game == null) Remember(_renderer.Mesh.vertices);
        return Array.ConvertAll(_game, head.ToHead);
    }

    public void Paint(HeadFrame head, Point[] points)
    {
        var vertices = (Vector3[])_game.Clone();
        for (int i = 0; i < vertices.Length; i++)
        {
            var p = head.FromHead(points[i]);
            vertices[i].x = p.X;
            vertices[i].y = p.Y;
        }
        Write(_renderer.Mesh, vertices);
        _painted = true;
    }

    // Cubism draws two meshes in turn, so both have to be cleaned. Otherwise the old picture flashes for one frame.
    public void Restore()
    {
        if (!_painted) return;
        foreach (var mesh in _renderer.Meshes) Write(mesh, _game);
        _painted = false;
    }

    private static void Write(Mesh mesh, Vector3[] vertices)
    {
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }

    // The game checks the mouse against the bounds of the mesh, so this moves the clickable zone and changes nothing on screen.
    public void SetClickZone(HeadFrame head, Point[] zone)
    {
        Point min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var corner in zone)
        {
            var p = head.FromHead(corner);
            min = Point.Min(min, p);
            max = Point.Max(max, p);
        }
        var mesh = _renderer.Mesh;
        var bounds = mesh.bounds;
        bounds.center = new Vector3((min.X + max.X) / 2f, (min.Y + max.Y) / 2f, bounds.center.z);
        bounds.extents = new Vector3((max.X - min.X) / 2f, (max.Y - min.Y) / 2f, bounds.extents.z);
        mesh.bounds = bounds;
    }

    // Shows only a share (0 to 1) of the opacity the game wants.
    public void Fade(float share)
    {
        float now = _renderer.Opacity;
        if (now != _ourOpacity) _gameOpacity = now;
        SetOpacity(_gameOpacity * share);
        _ourOpacity = _renderer.Opacity;
    }

    // Stays invisible until the game sets its own opacity again.
    public void EndFade()
    {
        if (_ourOpacity == null) return;
        SetOpacity(0f);
        _ourOpacity = null;
    }

    private void SetOpacity(float value)
    {
        _renderer.OnDrawableOpacityDidChange(value);
        foreach (var mesh in _renderer.Meshes) mesh.colors = _renderer.VertexColors;
    }
}

// The same piece (front, middle or back) of both cat ears.
// The game's hand only ever bends the left ear. For the right ear we copy that bend, mirrored.
internal sealed class EarPair
{
    private readonly Shape _left, _right;
    private Point[] _rest;                                  // the left ear with no hand on it
    private (int vertex, float share)[][] _neighbours;      // for every right ear vertex: the closest vertices of the mirrored left ear

    public EarPair(Shape left, Shape right) => (_left, _right) = (left, right);

    public void RememberRest(HeadFrame head) => _rest = _left.Read(head);

    // The ears have different vertices, so each right one follows the 3 closest left ones; the closer, the stronger.
    public void FindNeighbours(HeadFrame head, float mirrorX)
    {
        _neighbours = Array.ConvertAll(_right.Read(head), p =>
        {
            var mirrored = new Point(2f * mirrorX - p.X, p.Y);
            var closest = _rest
                .Select((q, i) => (vertex: i, share: 1f / (Point.Distance(q, mirrored) + 0.0001f)))
                .OrderByDescending(x => x.share).Take(3).ToArray();
            float sum = closest.Sum(x => x.share);
            return Array.ConvertAll(closest, x => (x.vertex, x.share / sum));
        });
    }

    // Bends one ear: side is 1 for the left one, -1 for the right one, 0 for none. The other ear stands straight.
    public void Paint(HeadFrame head, int side, float press)
    {
        var bend = _left.Read(head);
        for (int i = 0; i < bend.Length; i++) bend[i] -= _rest[i];

        var left = (Point[])_rest.Clone();
        if (side > 0)
            for (int i = 0; i < left.Length; i++) left[i] += bend[i] * press;
        _left.Paint(head, left);

        if (side >= 0)
        {
            _right.Restore();
            return;
        }
        var right = _right.Read(head);
        for (int i = 0; i < right.Length; i++)
            foreach (var (vertex, share) in _neighbours[i])
                right[i] += new Point(-bend[vertex].X, bend[vertex].Y) * share * press;
        _right.Paint(head, right);
    }

    public void Restore()
    {
        _left.Restore();
        _right.Restore();
    }
}
