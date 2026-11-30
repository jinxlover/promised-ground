using System.Numerics;

namespace WinterLine.Scene;

/// <summary>Points and headings along a ground path (x, z polyline) by distance from its start, clamped to its ends.</summary>
public static class PathFollow
{
    /// <summary>How far either side the heading looks, so a soldier turns smoothly through a corner.</summary>
    public const float TurnReach = 0.6f;

    public static float Length(IReadOnlyList<Vector2> path)
    {
        var length = 0f;
        for (var i = 1; i < path.Count; i++)
            length += Vector2.Distance(path[i - 1], path[i]);
        return length;
    }

    public static Vector2 PointAt(IReadOnlyList<Vector2> path, float distance)
    {
        if (path.Count == 1 || distance <= 0f)
            return path[0];
        for (var i = 1; i < path.Count; i++)
        {
            var step = Vector2.Distance(path[i - 1], path[i]);
            if (distance <= step && step > 0f)
                return Vector2.Lerp(path[i - 1], path[i], distance / step);
            distance -= step;
        }
        return path[^1];
    }

    /// <summary>Unit heading at <paramref name="distance"/>: the chord from <see cref="TurnReach"/> before to after it
    /// (clamped to the ends), so corners are rounded; +X for a path with no length.</summary>
    public static Vector2 HeadingAt(IReadOnlyList<Vector2> path, float distance)
    {
        var length = Length(path);
        var a = PointAt(path, Math.Clamp(distance - TurnReach, 0f, length));
        var b = PointAt(path, Math.Clamp(distance + TurnReach, 0f, length));
        var d = b - a;
        return d.LengthSquared() > 1e-10f ? Vector2.Normalize(d) : Vector2.UnitX;
    }
}
