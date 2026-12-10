using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-orbit, G01): each call from orbit on its way on the map, for both sides: an orange ring as wide as where it lands (a bombing run: its stroke, the way it goes), pulsing while
// the orange smoke stands. The small map's frame is told to the call bar (CallMarks.cs), which stands against its right edge.
public sealed partial class WarMap
{
    private readonly CallNow[] _callsOnMap = new CallNow[16];
    private static readonly Vector4 CallInk = new(1f, 0.45f, 0.12f, 0.95f);

    /// <summary>The big map's key for the calls, its own small box in the map's bottom left corner (clear of the key, whatever its height, the help line in the middle and the scale on
    /// the right): an orange ring, "Calls from orbit" (the bugs: "Fire from above").</summary>
    private void CallKey(IUi ui)
    {
        var at = _at + new Vector2(12, _size.Y - 12 - 30); var size = new Vector2(262, 30); ui.Box(at, size, Frame, UiStyle.Round); Edges(ui, at, size);
        Circle(ui, at + new Vector2(20, 15), 6, CallInk, 2); ui.TextAt(at + new Vector2(37, 6), Bugs ? BugUi.Word("map.sky", "Fire from above") : CallKeyWords, Bone, 14);
    }
    private const string CallKeyWords = "Calls from orbit";

    partial void CallRings(PlayContext c, IUi ui, IWar war, float k)
    {
        if (k <= 1) { var aim = CallAim.Of(c); aim.MapAt = _at; aim.MapSize = _size; aim.MapFrame = (int)(_now * 60); }
        else CallKey(ui); // the big map: the calls' key, bottom left
        var n = war.CopyCalls(_callsOnMap); for (var i = 0; i < n; i++)
        {
            ref readonly var call = ref _callsOnMap[i]; if (call.Stage == CallStage.Off || call.Stage == CallStage.Landing && call.Until <= 0) continue; var ink = CallInk with { W = call.Stage == CallStage.Marking ? 0.5f : 0.7f + 0.3f * MathF.Sin(_now * 5) };
            if (call.Kind == CallKind.Bombing)
            {
                var a = OnWindow(new(call.X, call.Z)); var b = OnWindow(new(call.ToX, call.ToZ)); if (!Inside(a, 2) && !Inside(b, 2)) continue; Stroke(ui, a, b, ink, 2.4f * k);
                var d = b - a; var len = d.Length(); if (len > 4) { d /= len; var side = new Vector2(-d.Y, d.X); var head = MathF.Min(6 * k, len * 0.4f); Stroke(ui, b, b - d * head + side * head * 0.6f, ink, 2 * k); Stroke(ui, b, b - d * head - side * head * 0.6f, ink, 2 * k); }
                continue;
            }
            var q = OnWindow(call.Mark.Mid); var r = MathF.Max(3 * k, call.Mark.Wide * 0.5f / _scale); if (!Inside(q, 2)) continue; Circle(ui, q, r, ink, 2 * k);
        }
    }
}
