using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>Where a snap landed: nowhere, on another line's end, or on its middle (a T-join).</summary>
public enum SnapTo { None, End, Middle }

/// <summary>
/// The maths of drawing banks and trench lines (Build 3, item 14), with no state: the two ends of our lines of one kind, snapping a point onto
/// them, and straight pieces in fixed steps of angle from the piece before. The build bar (<see cref="WarBar"/>) uses it; it decides nothing for the game.
/// </summary>
public static class LineDraw
{
    /// <summary>The two ends of every line of ours of this kind (built, being dug or planned), into the span. How many.</summary>
    public static int Ends(ReadOnlySpan<BuildingNow> all, int kind, Span<(Vector2 A, Vector2 B)> into)
    {
        var n = 0; foreach (ref readonly var b in all)
        {
            if (n >= into.Length) break; if (b.Kind != kind || b.Side != Side.Humans || b.Ruin || b.Long <= 0) continue;
            var dir = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var a = new Vector2(b.X, b.Z) - dir * (b.Long / 2); into[n++] = (a, a + dir * b.Long);
        }
        return n;
    }

    /// <summary>
    /// The point p moved onto the nearest end of a line within endReach (metres), else onto the nearest point of a line's middle within middleReach.
    /// Unmoved when neither is near. Ends always win over middles.
    /// </summary>
    public static SnapTo Snap(Vector2 p, ReadOnlySpan<(Vector2 A, Vector2 B)> lines, float endReach, float middleReach, out Vector2 at)
    {
        at = p; var best = endReach * endReach; var found = SnapTo.None; if (!float.IsFinite(p.X + p.Y)) return SnapTo.None;
        foreach (var (a, b) in lines) foreach (var e in (ReadOnlySpan<Vector2>)[a, b]) { var d = Vector2.DistanceSquared(e, p); if (d <= best) { best = d; at = e; found = SnapTo.End; } }
        if (found != SnapTo.None) return found;
        best = middleReach * middleReach; foreach (var (a, b) in lines)
        {
            var ab = b - a; var t = ab.LengthSquared() < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0, 1); var q = a + ab * t; var d = Vector2.DistanceSquared(q, p); if (d <= best) { best = d; at = q; found = SnapTo.Middle; }
        }
        return found;
    }

    /// <summary>
    /// The piece from "from" towards "to", turned to the nearest whole step of stepDegrees measured from "before" (the previous piece's direction,
    /// or the screen's up on the ground). 0 is dead straight on. The length is kept.
    /// </summary>
    public static Vector2 Straight(Vector2 from, Vector2 to, Vector2 before, float stepDegrees)
    {
        var d = to - from; var len = d.Length(); if (len < 1e-4f || before.LengthSquared() < 1e-8f || !(stepDegrees > 0) || !float.IsFinite(len)) return to;
        var b = Vector2.Normalize(before); var turn = MathF.Atan2(b.X * d.Y - b.Y * d.X, Vector2.Dot(b, d)); var step = stepDegrees * MathF.PI / 180; var a = MathF.Round(turn / step) * step;
        var (s, c) = MathF.SinCos(a); return from + new Vector2(b.X * c - b.Y * s, b.X * s + b.Y * c) * len;
    }

    /// <summary>Build 4 power: where a click (one pole) or a drag from a to b (a line) puts poles, spaced at most so far apart (a little under the wire reach), both ends included.
    /// The same places the rules use (<see cref="Dirtside.Sim.Battle.BattleSim.PolesAlong"/>). Pipes are drawn like the other lines.</summary>
    public static int Poles(Vector2 a, Vector2 b, float spacing, Span<Vector2> into) => Dirtside.Sim.Battle.BattleSim.PolesAlong(a, b, spacing, into);

    /// <summary>The piece from a to b lengthened by "past" metres at each end that is a joint, so dug floors overlap with no step of earth at the corner.</summary>
    public static (Vector2 A, Vector2 B) Joined(Vector2 a, Vector2 b, bool jointA, bool jointB, float past)
    {
        var d = b - a; if (d.LengthSquared() < 1e-6f) return (a, b); d = Vector2.Normalize(d); return (jointA ? a - d * past : a, jointB ? b + d * past : b);
    }
}
