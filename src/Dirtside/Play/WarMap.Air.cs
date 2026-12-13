using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 3.1, 5.4, 5.5): our aircraft's work on both maps, the ship's player only: the circle a Billygoat covers, where a Lifter Mach 1 goes, a supply route; and
// with Strike, Cover or Lift in hand and the mouse on the map, what the rules say a click there would do: the same line, circle or square as on the ground, red when it can't or when ours are in it. A click gives it
// (Commands.CallFromMap). The words stand over the row of loads, or on the big map in its corner.
public sealed partial class WarMap
{
    private bool _airAim; // the mouse aims one of these on this map now

    /// <summary>The aim's words on the big map, or null: nothing is aimed there.</summary>
    private string? AirWords(PlayContext c, IWar war)
    {
        if (!_airAim) return null; var aim = CallAim.Of(c); if (aim.OnMap is not { } at) return null; var g = aim.Ask(war, at, at, -1, out _); var says = CallMarks.MapWords(g, aim.Holds(CallKind.Strike)); return says == "" ? null : says;
    }

    private void AirMarks(PlayContext c, IUi ui, IWar war, float k)
    {
        var aim = CallAim.Of(c); _airAim = false; if (Bugs) { aim.OnMap = null; return; } var chosen = CraftHand.Of(c).Chosen; var standing = CallInk with { W = Math.Clamp(InterfaceData.Now.Calls.Standing + 0.2f, 0.2f, 1) };
        if (Shows(MapLayer.Ours)) foreach (ref readonly var a in AirBook.Of(c).Craft(war))
        {
            var at = new Vector2(a.TaskX, a.TaskZ); var end = AirBook.End(a); var faint = a.Number == chosen ? CallInk : standing; /* the one in hand stands out */ switch (a.Task)
            {
                case CraftTask.CircleAt or CraftTask.CircleOver: Dashes(ui, OnWindow(at), MathF.Max(4 * k, a.TaskReach / _scale), faint, 1.8f * k, 2); break;
                case CraftTask.Lift or CraftTask.Wounded: LiftMark(ui, OnWindow(end), a.Ropes, faint, k); break;
                case CraftTask.Route: LiftMark(ui, OnWindow(end), a.Ropes, faint, k); if (end != at) Steps(ui, OnWindow(at), OnWindow(end), faint, 1.4f * k); break;
            }
        }
        aim.OnMap = null; if (!aim.Flies || aim.At is not null || !In(_mouse, _at, _size) || c.Direct != DirectView.None) return; var m = OnMap(_mouse); var half = (float)(c.Sight?.Half ?? 0); if (MathF.Abs(m.X) > half || MathF.Abs(m.Y) > half) return; aim.OnMap = m; _airAim = true;
        var g = aim.Ask(war, m, m, -1, out _); var strike = aim.Holds(CallKind.Strike); var ink = CallAim.Unanswered(g) ? CallInk with { W = 0.4f } : !g.Can || strike && g.Ours > 0 ? Red : CallInk; var mid = OnWindow(g.Mark.Wide > 0 ? g.Mark.Mid : m);
        if (strike && g.Mark is { Shape: MarkShape.Walk, Deep: > 0 }) { var side = g.Mark.Along * g.Mark.Deep / 2; var (a, b) = (g.Mark.Mid - side, g.Mark.Mid + side); Way(ui, OnWindow(a), OnWindow(b), ink, k, MathF.Max(2.4f * k, g.Mark.Wide / _scale)); }
        else if (aim.Holds(CallKind.Lift)) LiftMark(ui, mid, aim.Ropes, ink, k); else Circle(ui, mid, MathF.Max(4 * k, g.Mark.Wide / 2 / _scale), ink, 2 * k);
    }

    /// <summary>A line and the way it is flown.</summary>
    private void Way(IUi ui, Vector2 a, Vector2 b, Vector4 ink, float k, float wide = 0)
    {
        if (wide <= 0) wide = 2.4f * k; Stroke(ui, a, b, ink, wide); var d = b - a; var len = d.Length(); if (len <= 4) return; d /= len; var side = new Vector2(-d.Y, d.X); var head = MathF.Min(6 * k, len * 0.4f) + wide / 2; Stroke(ui, b, b - d * head + side * head * 0.6f, ink, 2 * k); Stroke(ui, b, b - d * head - side * head * 0.6f, ink, 2 * k);
    }
    /// <summary>Land: a small square. Ropes: a small ring with a dot.</summary>
    private void LiftMark(IUi ui, Vector2 q, bool ropes, Vector4 ink, float k)
    {
        var r = 4.5f * k; if (!Inside(q, r)) return; if (ropes) { Circle(ui, q, r, ink, 1.6f * k); ui.Box(q - new Vector2(1.2f * k), new Vector2(2.4f * k), ink, 1.2f * k); return; }
        Vector2 a = q - new Vector2(r), c = q + new Vector2(r), b = new(c.X, a.Y), d = new(a.X, c.Y); Stroke(ui, a, b, ink, 1.6f * k); Stroke(ui, b, c, ink, 1.6f * k); Stroke(ui, c, d, ink, 1.6f * k); Stroke(ui, d, a, ink, 1.6f * k);
    }
    private void Steps(IUi ui, Vector2 a, Vector2 b, Vector4 ink, float wide) { var n = Math.Clamp((int)(Vector2.Distance(a, b) / 8), 1, 200); for (var i = 0; i < n; i++) Stroke(ui, Vector2.Lerp(a, b, i / (float)n), Vector2.Lerp(a, b, (i + 0.55f) / n), ink, wide); }
}
