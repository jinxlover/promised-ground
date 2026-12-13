using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Flight;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

// v0.3.10 (v0310-picture, issue 89, third part): what of the places is carried by an aircraft, drawn as the aircraft is drawn in this frame (Flight/AirPart.Crew.cs) and not where the rules' last tick had it: the ammunition crates in
// a Lifter Mach 1's hold and on its hook, the stretchers in its racks. A place turns about the upright only, so one that leans with the hull is sheared along it, as the airstrip's pieces are (Cut.Z -1). And the light of a
// Billygoat's lamp on the ground. Nothing is made per frame.
public sealed partial class PlacesPart
{
    /// <summary>A place's yaw (its +Z along the aircraft's nose) and its rise a metre along its own X and Z, in a hull turned so.</summary>
    private static (float Yaw, Vector4 Cut) Laid(Quaternion hull)
    {
        var ahead = Vector3.Transform(Vector3.UnitX, hull); var left = Vector3.Transform(-Vector3.UnitZ, hull); return (MathF.Atan2(ahead.X, ahead.Z), new Vector4(left.Y / MathF.Max(0.2f, MathF.Sqrt(left.X * left.X + left.Z * left.Z)), ahead.Y / MathF.Max(0.2f, MathF.Sqrt(ahead.X * ahead.X + ahead.Z * ahead.Z)), -1, 0));
    }

    /// <summary>The crates aboard, and the one on the hook, each as full as it will stand there.</summary>
    private void CraftCrates(LiveContext c)
    {
        if (AirPart.Current is not { } air || CrateLooks(c) is not { Length: > 0 } looks) return; Span<Vector3> at = stackalloc Vector3[4];
        for (var h = 0; air.CratesOf(h, at, out var hull, out var packed) is >= 0 and var n; h++) for (var i = 0; i < n; i++)
        {
            var (yaw, cut) = Laid(hull.Turn); var item = new PlaceInstance { Place = new Vector4(hull.At + Vector3.Transform(at[i], hull.Turn), yaw), State = new Vector4(1, 1, 0, 1), Move = new Vector4(0, 0, (hull.Number * 0.618f + i * 0.37f) % 1, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0), Cut = cut };
            Add(looks[0].BoxHeld, item); for (var b = 0; b < looks[0].BaysHeld.Length; b++) if (looks[0].BaysHeld[b] is { } bay) Add(bay, item with { State = new Vector4(1, 1, 0, (packed >> b * 5 & 31) / 31f) });
        }
    }

    /// <summary>A stretcher in a rack, or on the rollers of the ramp: under its man, as the aircraft carries him. False: he isn't aboard one that is drawn.</summary>
    private bool Racked(in StretcherView s, KindDraw k, float seed)
    {
        if (CrowdPart.Current is not { } crowd || !crowd.AboardNow(s.Man, out var hull, out var at)) return false; if (hull.Fades) return true; at.Y -= BedUp; var (yaw, cut) = Laid(hull.Turn);
        Add(k, new PlaceInstance { Place = new Vector4(hull.At + Vector3.Transform(at, hull.Turn), yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = Vector4.Zero, Light = new Vector4(0.5f, 0, 1, 0), Cut = cut }); return true;
    }

    /// <summary>By night, over its circle, the lamp of the Billygoat nearest to the middle of the view lights the ground it looks at, as wide as the rules say its crew sees there (craft.json cover.lamp, cover.dark). One lamp in
    /// all: the lights are few, and a spotlight's counts among them.</summary>
    private void CraftLamp(LiveContext c, float dark)
    {
        if (dark > 0.1f && AirPart.Current?.Fire is { Number: > 0 } fire) _lights.Add((fire.At, 0.45f * fire.Hard * dark, 6, LightFire)); // and the fire in one engine, the nearest to the middle of the view
        if (AirPart.Current is not { } air || air.Lamp is not { Number: > 0 } lamp || (c.Sim as IChanging)?.Data is not { } d || dark < d.Cover.Dark || lamp.Way.Y > -0.03f) return; var far = d.Cover.Reach; var spot = lamp.At;
        // Down to where it meets the land: the fall there is measured again from the land under the last guess.
        for (var i = 0; i < 4; i++) { var t = Math.Clamp((lamp.At.Y - c.Sim.Ground(spot.X + c.OriginX, spot.Z + c.OriginZ)) / -lamp.Way.Y, 0, far); spot = lamp.At + lamp.Way * t; }
        spot.Y = c.Sim.Ground(spot.X + c.OriginX, spot.Z + c.OriginZ); var wide = MathF.Max(1, d.Cover.Lamp); _lights.Add((spot + Vector3.UnitY * MathF.Max(4, wide * 0.7f), dark, wide, LightSpot)); _beams?.Set(lamp.At, 0.25f, spot, wide, SpotColour, d.Light.Beam, 0.35f, dark);
    }
}
