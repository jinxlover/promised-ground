using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-picture, issue 89): our aircraft themselves on both maps: a point like an arrow's where each flies, the way it goes; amber when it is hurt. On the big map its picture beside it. Those on the
// ground are their hangar's affair. The bugs' player: the ones his bugs see or feel, in red, with his layer of men (plan 20, 6.7). Their lines, circles and routes are WarMap.Air.cs.
public sealed partial class WarMap
{
    private static readonly string[] CraftOnMap = ["craft.sparrow", "craft.billygoat", "craft.lifter"];

    private void CraftPoints(PlayContext c, IUi ui, IWar war, float k)
    {
        if (!Shows(Bugs ? MapLayer.Bugs : MapLayer.Ours)) return; var t = c.Live.Blend;
        foreach (ref readonly var a in AirBook.Of(c).Craft(war))
        {
            if (a.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Taxiing or CraftDoing.Burning) continue; var q = OnWindow(new Vector2(float.Lerp(a.X, a.ToX, t), float.Lerp(a.Z, a.ToZ, t))); var r = 4.5f * k; if (!Inside(q, r)) continue;
            var d = new Vector2(MathF.Sin(a.Yaw), MathF.Cos(a.Yaw)); var side = new Vector2(-d.Y, d.X); var ink = Bugs ? Red : a.Health < 0.6f ? Amber : Bone; Vector2 tip = q + d * r, left = q - d * r * 0.7f + side * r * 0.75f, right = q - d * r * 0.7f - side * r * 0.75f, root = q - d * r * 0.2f; var dark = new Vector4(0, 0, 0, 0.85f);
            for (var pass = 0; pass < 2; pass++) { var (w, colour) = pass == 0 ? (3.6f * k, dark) : (1.8f * k, ink); Stroke(ui, left, tip, colour, w); Stroke(ui, right, tip, colour, w); Stroke(ui, left, root, colour, w); Stroke(ui, right, root, colour, w); }
            if (k > 1 && Inside(q + new Vector2(18, 0), 14)) ui.Icon(CraftOnMap[Math.Min((int)a.Kind, CraftOnMap.Length - 1)], q + new Vector2(9, -8), 16, !Bugs && a.Health < 0.6f ? Amber : null);
        }
    }
}
