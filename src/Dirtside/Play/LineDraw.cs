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

    // ---- Build 4 yards (the yards-look track): the grid of a yard, cells of 1.5 m. Yards lie on the planet's 1.5 m lattice (a yard's corner is a whole number of cells from 0, 0),
    // so before the first piece founds a yard the lattice from 0, 0 is the grid it will have.

    /// <summary>A yard's cell, in metres (the factory's tile).</summary>
    public const float Cell = 1.5f;

    /// <summary>The cell holding a place, counted from a corner (a yard's north-west corner, or 0, 0 of the lattice).</summary>
    public static (int X, int Z) CellOf(Vector2 p, Vector2 corner) => ((int)MathF.Floor((p.X - corner.X) / Cell), (int)MathF.Floor((p.Y - corner.Y) / Cell));
    /// <summary>The middle of a cell, in metres.</summary>
    public static Vector2 CellMid(int x, int z, Vector2 corner) => corner + new Vector2((x + 0.5f) * Cell, (z + 0.5f) * Cell);
    /// <summary>The order's direction (<see cref="Order.Dir"/>: 0 +Z, 1 +X, 2 -Z, 3 -X) of a step on the grid; the direction of a yaw (0 looks along +Z), to the nearest quarter.</summary>
    public static byte DirOf(int dx, int dz) => Math.Abs(dx) >= Math.Abs(dz) ? dx >= 0 ? (byte)1 : (byte)3 : dz >= 0 ? (byte)0 : (byte)2;
    public static byte DirOf(float yaw) => (byte)(((int)MathF.Round(yaw / (MathF.PI / 2)) % 4 + 4) % 4);
    /// <summary>The step on the grid a direction makes.</summary>
    public static (int X, int Z) Step(int dir) => (dir & 3) switch { 0 => (0, 1), 1 => (1, 0), 2 => (0, -1), _ => (-1, 0) };

    /// <summary>
    /// A belt dragged from cell a to cell b, Factorio's way: an L that goes first along x (<paramref name="xFirst"/>) or z to the corner, then the other way to b. One or two straight
    /// pieces (from cell, to cell, the way it runs); the first stops a cell short of the corner, so the corner's tile turns to run the second way. A click (a = b): one tile running
    /// <paramref name="single"/> (turned with R). Dragging over belts that run another way turns them: the rules replace their direction.
    /// </summary>
    public static int BeltPath((int X, int Z) a, (int X, int Z) b, bool xFirst, byte single, Span<(int AX, int AZ, int BX, int BZ, byte Dir)> into)
    {
        if (into.Length < 2) return 0; if (a == b) { into[0] = (a.X, a.Z, a.X, a.Z, (byte)(single & 3)); return 1; }
        var k = xFirst ? (X: b.X, Z: a.Z) : (X: a.X, Z: b.Z); if (k == a || k == b) { into[0] = (a.X, a.Z, b.X, b.Z, DirOf(b.X - a.X, b.Z - a.Z)); return 1; }
        var first = DirOf(k.X - a.X, k.Z - a.Z); var (sx, sz) = Step(first); into[0] = (a.X, a.Z, k.X - sx, k.Z - sz, first); into[1] = (k.X, k.Z, b.X, b.Z, DirOf(b.X - k.X, b.Z - k.Z)); return 2;
    }

    /// <summary>The cells a piece covers, one after the other from its start, as many as fit.</summary>
    public static int PieceCells((int AX, int AZ, int BX, int BZ, byte Dir) p, Span<(int X, int Z)> into)
    {
        var n = Math.Abs(p.BX - p.AX) + Math.Abs(p.BZ - p.AZ) + 1; int sx = Math.Sign(p.BX - p.AX), sz = Math.Sign(p.BZ - p.AZ); n = Math.Min(n, into.Length); for (var i = 0; i < n; i++) into[i] = (p.AX + sx * i, p.AZ + sz * i); return n;
    }

    /// <summary>Where a grid building (yard box, electric mine, electric furnace, arm) put down at p stands: its middle on the cells, as the rules snap it (its cells across and along
    /// by its turn, the first cell rounded), and its half sizes along x and z.</summary>
    public static (Vector2 Middle, float Ex, float Ez) Snapped(Vector2 p, Vector2 corner, float halfWide, float halfDeep, int dir)
    {
        float ex = (dir & 1) == 0 ? halfWide : halfDeep, ez = (dir & 1) == 0 ? halfDeep : halfWide; int w = Math.Max(1, (int)MathF.Round(2 * ex / Cell)), h = Math.Max(1, (int)MathF.Round(2 * ez / Cell));
        int cx = (int)MathF.Round((p.X - corner.X) / Cell - w / 2f), cz = (int)MathF.Round((p.Y - corner.Y) / Cell - h / 2f); return (corner + new Vector2((cx + w / 2f) * Cell, (cz + h / 2f) * Cell), w * Cell / 2, h * Cell / 2);
    }
}
