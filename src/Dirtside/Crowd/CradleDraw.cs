using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.3.5 (v035-raid, C17; the model is tools/blender/war/build_crate.py's "cradle"): a cradle carried (by its four men, or home on a bug's back) is drawn from IWar.CopyLifts as its own
// model, moving with them; its young stirs in the net (the model's own idle part). A cradle on the ground is a building as any other (its model and its ruin from the places list).
// LiftNow's bay shares are BattleSim.CradleMark for a cradle. Nothing is made per frame after the first.
public sealed partial class PlacesPart
{
    private KindDraw? _cradleHeld; private bool _cradleLooked;

    /// <summary>One carried cradle, at the height of the hands that hold it, turned along their way.</summary>
    private void CarriedCradle(LiveContext c, in LiftNow l)
    {
        if (!_cradleLooked) { _cradleLooked = true; if (PlaceModel.Exists("cradle")) _cradleHeld = Twin(Load("cradle")); } if (_cradleHeld is not { } k) return;
        var phase = (float)(c.Time % 600.0) * MathF.Max(0.5f, k.Idle); var seed = (uint)l.Crate * 2654435761u / 4294967296f;
        Add(k, new PlaceInstance { Place = new Vector4((float)(l.X - c.OriginX), l.Y, (float)(l.Z - c.OriginZ), l.Yaw), State = new Vector4(1, 1, MathF.Max(0.5f, k.Idle), 0), Move = new Vector4(phase, phase, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0) });
    }
}
