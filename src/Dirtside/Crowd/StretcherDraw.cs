using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

// v0.3.9 (v039-medics, G5; the model is tools/blender/war/build_crate.py's "stretcher"): each stretcher out now (IWar.CopyStretchers) is drawn between its two bearers, level, under the man
// on it, who is a body as any other, lifted to the bed's height (BodyView.Lift). The list says only which stretchers are out: its places change with the rules' ticks, online three times a
// second. Where each one is comes every frame from its bearers and its man as the crowd draws them (CrowdPart.CarryNow), so all four glide as one. With a bearer out of sight the list's own
// place is used, eased from one to the next. Nothing is made per frame after the first.
public sealed partial class PlacesPart
{
    /// <summary>The bed's height above the model's feet (build_crate.py ST_BED).</summary>
    private const float BedUp = 0.12f;
    /// <summary>Further than this (m) from where it was drawn it was put there, not carried there.</summary>
    private const float BedLeap = 4;
    /// <summary>The longest the list's places are eased over (s): somewhat more than the time between two of them online (online.json match.panelsPerSecond).</summary>
    private const double BedEase = 0.4;

    /// <summary>One stretcher between frames, by the man on it: where it was drawn, and the list's last place and the one it is eased from, with when and over how long. Led: drawn by its bearers.</summary>
    private struct BedNow { public int Man; public bool Led; public double X, Z, FromX, FromZ, ToX, ToZ, Since, Over; public float Y, Yaw, FromY, FromYaw, ToY, ToYaw; }

    private KindDraw? _stretcher; private bool _stretcherLooked; private readonly StretcherView[] _stretchers = new StretcherView[256]; private BedNow[] _beds = new BedNow[256], _bedsWas = new BedNow[256]; private int _bedsN;

    private void CarriedStretchers(LiveContext c)
    {
        if (_war is null) return; if (!_stretcherLooked) { _stretcherLooked = true; if (PlaceModel.Exists("stretcher")) _stretcher = Twin(Load("stretcher")); } // with the war's first picture, never in the middle of a fight
        var n = _war.CopyStretchers(_stretchers); (_beds, _bedsWas) = (_bedsWas, _beds); var was = _bedsN; _bedsN = n; if (n == 0 || _stretcher is not { } k) { _bedsN = 0; return; }
        for (var i = 0; i < n; i++)
        {
            ref readonly var s = ref _stretchers[i]; ref var b = ref _beds[i]; var kept = false; for (var j = 0; j < was && !kept; j++) if (_bedsWas[j].Man == s.Man) { b = _bedsWas[j]; kept = true; }
            if (!kept) b = new BedNow { Man = s.Man, X = s.X, Z = s.Z, Y = s.Y, Yaw = s.Yaw };
            var seed = (uint)s.Man * 2654435761u / 4294967296f; if (Racked(s, k, seed)) { b.Led = true; continue; } // v0.3.10 (v0310-picture): aboard an aircraft (Places/CraftHold.cs)
            if (!Led(c, s, ref b)) Listed(c, s, ref b, kept);
            Add(k, new PlaceInstance { Place = new Vector4((float)(b.X - c.OriginX), b.Y - BedUp, (float)(b.Z - c.OriginZ), b.Yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0) });
        }
    }

    /// <summary>Midway between its bearers as drawn in this frame, facing the front one, at the height of the man on it (he out of sight: over their feet). False: one of them is not in view, or
    /// does not carry in the picture yet, or no longer.</summary>
    private static bool Led(LiveContext c, in StretcherView s, ref BedNow b)
    {
        if (CrowdPart.Current is not { } crowd || !crowd.CarryNow(s.Front, Act.BearFront, out var front) || !crowd.CarryNow(s.Back, Act.BearBack, out var back)) return false;
        float dx = front.X - back.X, dz = front.Z - back.Z; if (dx * dx + dz * dz < 0.01f) return false;
        if (crowd.CarryNow(s.Man, Act.OnStretcher, out var man)) b.Y = man.Y; else if (c.Sim is Dirtside.Sim.Battle.IChanging { Data.Medics: { } m }) b.Y = (front.Y + back.Y) / 2 + m.Bed; else return false;
        b.X = (front.X + back.X) / 2 + c.OriginX; b.Z = (front.Z + back.Z) / 2 + c.OriginZ; b.Yaw = MathF.Atan2(dx, dz); b.Led = true; return true;
    }

    /// <summary>The list's own place, eased from where the stretcher was drawn when that place came.</summary>
    private static void Listed(LiveContext c, in StretcherView s, ref BedNow b, bool kept)
    {
        double ox = s.X - b.X, oz = s.Z - b.Z; if (!kept || c.Time < b.Since || ox * ox + oz * oz > BedLeap * BedLeap) { b.X = s.X; b.Z = s.Z; b.Y = s.Y; b.Yaw = s.Yaw; b.Over = 0; }
        if (b.Led || b.Over <= 0 || s.X != b.ToX || s.Z != b.ToZ || s.Y != b.ToY || s.Yaw != b.ToYaw)
        {
            b.Over = b.Led || b.Over <= 0 ? BedEase : Math.Clamp(c.Time - b.Since, 1.0 / ISimView.TicksPerSecond, BedEase); b.Since = c.Time; b.Led = false;
            b.FromX = b.X; b.FromZ = b.Z; b.FromY = b.Y; b.FromYaw = b.Yaw; b.ToX = s.X; b.ToZ = s.Z; b.ToY = s.Y; b.ToYaw = s.Yaw;
        }
        var t = Math.Clamp((c.Time - b.Since) / b.Over, 0, 1); b.X = b.FromX + (b.ToX - b.FromX) * t; b.Z = b.FromZ + (b.ToZ - b.FromZ) * t; b.Y = b.FromY + (b.ToY - b.FromY) * (float)t; b.Yaw = b.FromYaw + MathF.IEEERemainder(b.ToYaw - b.FromYaw, MathF.Tau) * (float)t;
    }
}
