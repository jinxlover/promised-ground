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
    private void CallKey(PlayContext c, IUi ui, IWar war)
    {
        var at = _at + new Vector2(12, _size.Y - 12 - 30); var size = new Vector2(262, 30); ui.Box(at, size, Frame, UiStyle.Round); Edges(ui, at, size);
        Circle(ui, at + new Vector2(20, 15), 6, CallInk, 2); var aims = AirWords(c, war); /* v0.3.10 (v0310-hand): what a click there would do */ var key = Bugs ? BugUi.Word("map.sky", "Fire from above") : aims ?? AskWords(c) ?? CallKeyWords; var long_ = ui is Ui u ? u.Measure(key, 14) : key.Length * 7; ui.TextAt(at + new Vector2(37, 6), key, Bone, 14 * Math.Clamp((size.X - 43) / MathF.Max(1, long_), 0.6f, 1));
    }
    private const string CallKeyWords = "Calls and aircraft";

    partial void CallRings(PlayContext c, IUi ui, IWar war, float k)
    {
        if (k <= 1) { var aim = CallAim.Of(c); aim.MapAt = _at; aim.MapSize = _size; aim.MapFrame = (int)(_now * 60); }
        AskMark(c, ui, k); /* a sergeant's request (WarMap.Asks.cs) */ AirMarks(c, ui, war, k); if (k > 1) CallKey(c, ui, war); // v0.3.10 (v0310-hand, WarMap.Air.cs): our aircraft's work, and the aim; the big map: the calls' key, bottom left
        var n = war.CopyCalls(_callsOnMap); for (var i = 0; i < n; i++)
        {
            ref readonly var call = ref _callsOnMap[i]; if (call.Stage == CallStage.Off || call.Stage == CallStage.Landing && call.Until <= 0) continue; var ink = CallInk with { W = call.Stage == CallStage.Marking ? 0.5f : 0.7f + 0.3f * MathF.Sin(_now * 5) };
            if (CallMarks.Line(call.Kind))
            {
                var a = OnWindow(new(call.X, call.Z)); var b = OnWindow(new(call.ToX, call.ToZ)); if (Inside(a, 2) || Inside(b, 2)) Way(ui, a, b, ink, k); continue;
            }
            var q = OnWindow(call.Mark.Mid); var r = MathF.Max(3 * k, call.Mark.Wide * 0.5f / _scale); if (!Inside(q, 2)) continue; Circle(ui, q, r, ink, 2 * k);
        }
        CraftPoints(c, ui, war, k); // v0.3.10 (v0310-picture, WarMap.Craft.cs): the aircraft themselves, over their lines
    }
}
