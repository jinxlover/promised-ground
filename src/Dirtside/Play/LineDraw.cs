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

    /// <summary>The piece from a to b lengthened by "past" metres at each end that is a joint, so dug floors overlap with no step of earth at the corner.</summary>
    public static (Vector2 A, Vector2 B) Joined(Vector2 a, Vector2 b, bool jointA, bool jointB, float past)
    {
        var d = b - a; if (d.LengthSquared() < 1e-6f) return (a, b); d = Vector2.Normalize(d); return (jointA ? a - d * past : a, jointB ? b + d * past : b);
    }

    // ---- Build 5 (item 9, b5-ghosts): snapping a free building, rows, and the ghosts of lines.

    /// <summary>A free building's place on the world grid of so many metres (0 or less: as it is).</summary>
    public static Vector2 OnGrid(Vector2 p, float grid) => grid <= 0 ? p : new Vector2(MathF.Round(p.X / grid) * grid, MathF.Round(p.Y / grid) * grid);

    /// <summary>Copies of a building laid along a drag from a to b (Factorio's row): each its footprint along the drag apart, plus gap. Into the span; how many (at least one).</summary>
    public static int Row(Vector2 a, Vector2 b, float yaw, float halfWide, float halfDeep, float gap, Span<Vector2> into)
    {
        if (into.Length == 0) return 0; into[0] = a; var d = b - a; var len = d.Length(); if (!(len > 0.01f) || !float.IsFinite(len)) return 1; var u = d / len;
        var f = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); var r = new Vector2(f.Y, -f.X); var step = 2 * (MathF.Abs(Vector2.Dot(u, r)) * MathF.Max(0.1f, halfWide) + MathF.Abs(Vector2.Dot(u, f)) * MathF.Max(0.1f, halfDeep)) + MathF.Max(0, gap);
        var n = Math.Min(into.Length, (int)MathF.Floor(len / step) + 1); for (var i = 1; i < n; i++) into[i] = a + u * (step * i); return n;
    }

    /// <summary>The numbers a line's ghost needs: the spoil heap as the Plough dumps it (war.json plough.spoil, AD 5: metres out from the line to the heap's middle, its radius, its height).</summary>
    /// v0.3.4 (v034-walls): a wall's ditch (m outside), fire step (m inside, its height), crib (half thickness, height); a Ridge's band (half width) and height (war.json walls, ridge).
    public readonly record struct LineLook(float SpoilOut = 2.4f, float SpoilRadius = 1.2f, float SpoilHigh = 0.45f, float DitchAt = 2.4f, float StepAt = 1.5f, float Step = 1.3f, float CribHalf = 0.6f, float CribHigh = 2.2f, float RidgeHalf = 2f, float RidgeHigh = 2.2f)
    { public LineLook() : this(2.4f, 1.2f, 0.45f) { } }

    /// <summary>
    /// The ghost of a line from a to b (map metres) as boxes into the lot (the lot stands at a): a trench as its open cut with the spoil heaped at the BACK, the side toward
    /// <paramref name="home"/> (our base: the owner, the spoil counts as a bank); a bank as a low heap. Anything else: a plain block along the line. Nothing is made but what the lot's list needs the first time.
    /// depth: how deep a trench is cut (war.json digIn.depth, v0.1.4).
    /// </summary>
    public static void Ghost(Purpose does, float height, float halfWide, Vector2 a, Vector2 b, Vector2 home, Func<double, double, float> ground, in LineLook look, Places.BoxLot into, float depth)
    {
        var y0 = ground(a.X, a.Y); into.Boxes.Clear(); into.X = a.X; into.Z = a.Y; into.Y = y0; var d = b - a; var len = d.Length(); if (!float.IsFinite(len)) len = 0;
        var u = len > 0.01f ? d / len : new Vector2(0, 1); var yaw = MathF.Atan2(u.X, u.Y); var side = new Vector2(u.Y, -u.X); into.Height = MathF.Max(1, height); into.Radius = len / 2 + 6;
        var dark = new Vector3(0.10f, 0.08f, 0.06f); var earth = new Vector3(0.30f, 0.23f, 0.15f); var iron = new Vector3(0.24f, 0.24f, 0.25f); var concrete = new Vector3(0.42f, 0.40f, 0.36f);
        var pieces = Math.Clamp((int)MathF.Ceiling(len / 4), 1, 400); var half = MathF.Max(0.25f, len / pieces / 2); var back = Vector2.Dot(side, home - (a + b) / 2) >= 0 ? side : -side;
        for (var i = 0; i < pieces; i++)
        {
            var at = d * ((i + 0.5f) / pieces); var g = ground(a.X + at.X, a.Y + at.Y) - y0;
            switch (does)
            {
                case Purpose.Trench:
                    Put(into, at, g - depth, Earth.TopHalf, depth + 0.06f, half, dark, yaw); // the cut, its depth seen faintly through the ground
                    var heap = at + back * MathF.Max(Earth.TopHalf + MathF.Max(0.1f, look.SpoilRadius), look.SpoilOut); Put(into, heap, ground(a.X + heap.X, a.Y + heap.Y) - y0, MathF.Max(0.1f, look.SpoilRadius), MathF.Max(0.1f, look.SpoilHigh), half, earth, yaw); break;
                case Purpose.Bank: Put(into, at, g, 1, MathF.Max(0.5f, height), half, earth, yaw); break;
                case Purpose.Wire: Put(into, at - u * (half - 0.05f), g, 0.06f, 1.15f, 0.06f, iron, yaw); Put(into, at, g + 0.15f, MathF.Max(0.3f, halfWide * 0.5f), 0.75f, half, iron * 0.8f, yaw); break; // v0.1.2 (defences W3): a picket and its coils
                case Purpose.Traps: for (var r = -1; r <= 1; r += 2) Put(into, at + side * (r * MathF.Max(0.5f, halfWide) * 0.4f) + u * (r * half * 0.5f), g, 0.45f, MathF.Max(0.5f, height), 0.45f, iron, yaw + MathF.PI / 4); break; // v0.1.2 (defences W3): two staggered rows of traps
                case Purpose.Mines: for (var r = -1; r <= 1; r += 2) Put(into, at + side * (r * 1.5f) + u * (r * half * 0.5f), g, 0.17f, 0.08f, 0.17f, iron, yaw); break; // v0.3.2 (v032-field): two staggered rows of mines
                case Purpose.Wall: // v0.3.4 (v034-walls): the cribs on the axis, the bare ditch outside (away from our base, as the rules decide: WallMath.Inside), the fire step inside
                {
                    var outward = side * -WallMath.Inside(a, b, home); var ditch = at + outward * look.DitchAt; var step = at - outward * look.StepAt;
                    Put(into, at, g, MathF.Max(0.2f, look.CribHalf), MathF.Max(0.5f, look.CribHigh), half - 0.04f, iron, yaw);
                    Put(into, ditch, ground(a.X + ditch.X, a.Y + ditch.Y) - y0 - depth, Earth.TopHalf, depth + 0.06f, half, dark, yaw);
                    Put(into, step, ground(a.X + step.X, a.Y + step.Y) - y0, 0.9f, MathF.Max(0.2f, look.Step), half, earth, yaw); break;
                }
                case Purpose.Ridge: // v0.3.4 (v034-walls): the bugs' bank, low and wide, a narrower crest on it
                    Put(into, at, g, MathF.Max(0.5f, look.RidgeHalf), MathF.Max(0.3f, look.RidgeHigh * 0.55f), half, earth * 0.8f, yaw); Put(into, at, g, MathF.Max(0.3f, look.RidgeHalf * 0.45f), MathF.Max(0.4f, look.RidgeHigh), half * 0.9f, earth * 0.65f, yaw); break;
                default: Put(into, at, g, MathF.Max(0.3f, halfWide), MathF.Max(0.3f, height), half, concrete, yaw); break;
            }
        }
        into.Big = into.Boxes.Count;
    }
    /// <summary>Most runs of uncut ground <see cref="Uncut"/> gives back for one stretch; GhostStep: how finely it looks along the line (m).</summary>
    public const int MostRuns = 16; private const float GhostStep = 0.5f;

    /// <summary>v0.1.4 (note 8): the runs of metres t0..t1 along the line from a (unit dir) where the earth is not cut yet (no trench reaches the line there), into runs; how many.
    /// A trench is dug 2 m at a time behind its men: only these runs get the dark ghost of the cut, so it never paints undug ground as dug nor a dug trench as still to dig.</summary>
    public static int Uncut(Earth earth, Vector2 a, Vector2 dir, float t0, float t1, Span<(float From, float To)> runs)
    {
        var found = 0; var from = -1f; var n = Math.Max(1, (int)MathF.Ceiling((t1 - t0) / GhostStep));
        for (var i = 0; i <= n && found < runs.Length; i++)
        {
            var t = i == n ? t1 : t0 + i * (t1 - t0) / n; var p = a + dir * t; var cut = earth.Look(p.X, p.Y, out _, out var d) && d < Earth.TopHalf;
            if (!cut && from < 0) from = t;
            if ((cut || i == n) && from >= 0) { var to = cut ? MathF.Max(from, t - (t1 - t0) / n * 0.5f) : t; if (to - from > 0.05f) runs[found++] = (from, to); from = -1; }
        }
        return found;
    }

    private static void Put(Places.BoxLot l, Vector2 at, float y, float hx, float h, float hz, Vector3 colour, float yaw) => l.Boxes.Add(new Places.Box { At = new Vector4(at.X, y, at.Y, yaw), Half = new Vector4(hx, h, hz, 0), Colour = new Vector4(colour, 1) });
}
