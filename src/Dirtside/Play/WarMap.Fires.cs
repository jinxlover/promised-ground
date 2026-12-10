using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (track v032-guns, G04): our guns' fire marks on the map (WarMapV032.cs FireLines, called after AideLines): for each battery, Sower and howitzer tank of ours that is
// firing or holding, its block's outline, a Hold's trip line (dashed) and a Walk's arrow to where its last step lands. The Ours layer only; never on the bug player's map. No garbage.
public sealed partial class WarMap
{
    private static readonly Vector4 FireInk = new(1f, 0.42f, 0.1f, 0.9f), HoldInk = new(0.95f, 0.72f, 0.2f, 0.85f);

    partial void FireLines(PlayContext c, IUi ui, IWar war, float k)
    {
        if (Bugs || !Shows(MapLayer.Ours) || c.Sight is not { } s) return;
        foreach (ref readonly var g in s.Groups)
        {
            if (g.Side != _me || g.Able == 0 || g.Kind is not (GroupKind.Howitzers or GroupKind.Mortars or GroupKind.Vehicle)) continue; var f = c.Battle.Firing(g.Number); if (!f.Busy) continue;
            var ink = f.Laid ? HoldInk : FireInk; MapMark(ui, f.Mark, ink, (f.Laid ? 1.2f : 1.6f) * k, f.Laid);
            if (f.TripX != 0 || f.TripZ != 0 || f.TripToX != 0 || f.TripToZ != 0) { Vector2 a = OnWindow(new(f.TripX, f.TripZ)), b = OnWindow(new(f.TripToX, f.TripToZ)); var n = Math.Clamp((int)(Vector2.Distance(a, b) / 3), 1, 60); for (var d = 0; d < n; d += 2) Stroke(ui, Vector2.Lerp(a, b, d / (float)n), Vector2.Lerp(a, b, (d + 1) / (float)n), HoldInk, 1.2f * k); }
            if (f.Mode == 2 && f.Steps - 1 - f.Step > 0)
            {
                var from = OnWindow(f.Mark.Mid); var to = OnWindow(new(f.EndX, f.EndZ)); var way = to - from; var len = way.Length(); if (len < 2) continue; way /= len; Stroke(ui, from, to, FireInk, 1.4f * k);
                var side = new Vector2(-way.Y, way.X) * 3 * k; Stroke(ui, to, to - way * 5 * k + side, FireInk, 1.4f * k); Stroke(ui, to, to - way * 5 * k - side, FireInk, 1.4f * k);
            }
        }
    }

    /// <summary>A landing mark's outline on the map: a circle for a disc or an oval, the block's four sides (grown by its edge) otherwise; dashed for a Hold laid and waiting.</summary>
    private void MapMark(IUi ui, in LandMark m, Vector4 ink, float width, bool dashed)
    {
        if (!(m.Wide + m.Deep + m.Grow > 0) || !float.IsFinite(m.Mid.X + m.Mid.Y)) return; var q = OnWindow(m.Mid); if (!Inside(q, 2)) return;
        if (m.Shape is MarkShape.Disc or MarkShape.Oval) { var r = MathF.Max(1.5f, (MathF.Max(m.Wide, m.Deep) / 2 + m.Grow) / _scale); for (var i = 0; i < 24; i++) { if (dashed && (i & 1) == 1) continue; var t0 = i * MathF.Tau / 24; var t1 = (i + 1) * MathF.Tau / 24; Stroke(ui, q + new Vector2(MathF.Cos(t0), MathF.Sin(t0)) * r, q + new Vector2(MathF.Cos(t1), MathF.Sin(t1)) * r, ink, width); } return; }
        var a = m.Along.LengthSquared() > 1e-8f ? Vector2.Normalize(m.Along) : new Vector2(0, 1); var u = new Vector2(-a.Y, a.X); float hw = MathF.Max(0, m.Wide / 2) + m.Grow, hd = MathF.Max(0, m.Deep / 2) + m.Grow;
        if (m.Shape == MarkShape.Walk) { hw = m.Grow + MathF.Max(0, m.Wide / 2); hd = MathF.Max(0, m.Deep / 2) + MathF.Max(0, m.Wide / 2); }
        Span<Vector2> p = stackalloc Vector2[4]; p[0] = OnWindow(m.Mid + u * hw + a * hd); p[1] = OnWindow(m.Mid - u * hw + a * hd); p[2] = OnWindow(m.Mid - u * hw - a * hd); p[3] = OnWindow(m.Mid + u * hw - a * hd);
        for (var i = 0; i < 4; i++) { var b = p[(i + 1) % 4]; if (!dashed) { Stroke(ui, p[i], b, ink, width); continue; } var n = Math.Clamp((int)(Vector2.Distance(p[i], b) / 3), 1, 40); for (var d = 0; d < n; d += 2) Stroke(ui, Vector2.Lerp(p[i], b, d / (float)n), Vector2.Lerp(p[i], b, (d + 1) / (float)n), ink, width); }
    }
}
