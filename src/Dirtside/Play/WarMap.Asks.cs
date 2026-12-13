using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 5.2): a sergeant's request on both maps, as long as it stands: his line the way he would have it flown, the circle he wants covered, or where a Lifter Mach 1 should
// come, in a ring that breathes so that it is found. A click on it looks there, as a click on his line over the small map does. The big map's key names it while nothing is aimed there.
public sealed partial class WarMap
{
    private const float AskRing = 9;

    private void AskMark(PlayContext c, IUi ui, float k)
    {
        var r = RadioLine.Of(c); if (Bugs || !r.Stands) return; var mid = OnWindow(r.Mid); if (!Inside(mid, AskRing * k)) return; var ink = CallInk with { W = 0.65f + 0.35f * MathF.Sin(_now * 4) }; var a = OnWindow(new(r.Ask.X, r.Ask.Z)); var b = OnWindow(new(r.Ask.ToX, r.Ask.ToZ)); var half = Vector2.Distance(a, b) / 2;
        if (half < 0.01f && r.Kind != CallKind.Lift && c.War is { } war && r.Guess(war).Mark is { Wide: > 0 } m) { if (r.Strike) { var to = m.Along * (m.Deep / 2); a = OnWindow(m.Mid - to); b = OnWindow(m.Mid + to); half = Vector2.Distance(a, b) / 2; } else half = m.Wide / 2 / _scale; } // a circle, or a known Rocket bug: how it would be flown is the rules' answer
        if (r.Strike) Way(ui, a, b, ink, k); else if (r.Kind == CallKind.Lift) LiftMark(ui, mid, false, ink, k); else if (half > 3 * k) Dashes(ui, mid, half, ink, 1.8f * k, 2);
        Circle(ui, mid, MathF.Max(r.Strike ? half + 4 * k : 0, AskRing * k) + 1.5f * k * MathF.Sin(_now * 4), ink, 2 * k); ui.Call("map.ask", mid - new Vector2(AskRing * k), new Vector2(2 * AskRing * k));
    }

    /// <summary>The big map's key while a request stands, or null.</summary>
    private static string? AskWords(PlayContext c) => RadioLine.Of(c) is { Stands: true } r ? r.Who : null;

    /// <summary>A left click on the mark, with nothing in hand that takes a click on the map: the view goes there.</summary>
    private bool AskClick(PlayContext c, PlayInput input)
    {
        if (!input.LeftPressed || input.OverPanel || Bugs || c.Armed || c.MapPoint is not null || RadioLine.Of(c) is not { Stands: true } r || !In(input.Mouse, _at, _size)) return false; var mid = OnWindow(r.Mid); var k = _open ? 1.6f : 1; if (!Inside(mid, AskRing * k) || Vector2.Distance(mid, input.Mouse) > (AskRing + 2) * k) return false;
        r.Look(c); _open = false; Eat(input); return true;
    }
}
