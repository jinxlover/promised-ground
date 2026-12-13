using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.3.9 (v039-medics, G5; the model is tools/blender/war/build_crate.py's "stretcher"): each stretcher out now (IWar.CopyStretchers) is drawn between its two bearers, level, at the height
// the rules give its bed; the man on it is a body as any other, lifted to the same height (BodyView.Lift). Nothing is made per frame after the first.
public sealed partial class PlacesPart
{
    /// <summary>The bed's height above the model's feet (build_crate.py ST_BED).</summary>
    private const float BedUp = 0.12f;
    private KindDraw? _stretcher; private bool _stretcherLooked; private readonly StretcherView[] _stretchers = new StretcherView[256];

    private void CarriedStretchers(LiveContext c)
    {
        if (_war is null) return; if (!_stretcherLooked) { _stretcherLooked = true; if (PlaceModel.Exists("stretcher")) _stretcher = Twin(Load("stretcher")); } // with the war's first picture, never in the middle of a fight
        var n = _war.CopyStretchers(_stretchers); if (n == 0 || _stretcher is not { } k) return;
        for (var i = 0; i < n; i++)
        {
            ref readonly var s = ref _stretchers[i]; var seed = (uint)s.Man * 2654435761u / 4294967296f;
            Add(k, new PlaceInstance { Place = new Vector4((float)(s.X - c.OriginX), s.Y - BedUp, (float)(s.Z - c.OriginZ), s.Yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0) });
        }
    }
}
