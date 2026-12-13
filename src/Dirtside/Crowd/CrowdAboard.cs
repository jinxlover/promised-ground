using System.Numerics;
using Dirtside.Flight;
using Dirtside.Sim;

namespace Dirtside.Crowd;

// v0.3.10 (v0310-picture, issue 89): the men aboard an aircraft (BodyView.Where 7: in their seats, in a rack, on the ramp, at the door, on a rope). The rules lay them out flat: a place on the map and a height over the ground
// under it, which runs away at 60 m/s over hill and trench. Drawn so, they would bob in their seats and stand upright in a hull that leans. So each is put back into the aircraft's own frame and drawn where that is drawn
// (AirPart.HullOf), leaning with it. Where the rules seat them is where the model has its seats and racks (assets/models/lifter.vehicle.json, BattleSim.War.CraftLiftMen.cs). Reads only, from many threads.
public sealed partial class CrowdPart
{
    /// <summary>At a tick: how high the rules have him. Over the true ground: the cheap slope of the crowd's Stand is for feet.</summary>
    private void Aboard(ref Slot s, in BodyView b) { s.Up1 = Vector3.UnitY; s.Ground = _c.Sim.Ground(b.X, b.Z); s.Slope = default; s.AskedX = b.X; s.AskedZ = b.Z; s.Y1 = s.Ground + b.Lift; }

    /// <summary>In a frame: his place and turn as the aircraft carries him. Unchanged when that aircraft isn't drawn.</summary>
    private void Carried(in Slot s, ref Vector3 at, ref Quaternion turn)
    {
        if (AirPart.Current is not { } air || !air.HullOf(s.Flies, out var h)) return; var place = AirPart.InHull(h, at.X + _c.OriginX, at.Y, at.Z + _c.OriginZ); at = h.At + Vector3.Transform(place, h.Turn); turn = Quaternion.Normalize(AirPart.Leans(h) * turn);
    }

    /// <summary>His aircraft is about to pass through the commander's eye and is thinned out: nobody is left hanging in the air.</summary>
    private static bool Thinned(in Slot s) => s.Flies != 0 && AirPart.Current is { } air && air.HullOf(s.Flies, out var h) && h.Fades;

    /// <summary>For a stretcher or a crate in the hold: the aircraft body <paramref name="id"/> is aboard, and his place in its frame. False: he isn't in one that is drawn.</summary>
    public bool AboardNow(int id, out AirPart.Hull hull, out Vector3 at)
    {
        hull = default; at = default; var i = id < 0 ? -1 : Find(id); if (i < 0) return false; ref var s = ref _slots[i]; if (s.Flies == 0 || s.Seen == 0 || AirPart.Current is not { } air || !air.HullOf(s.Flies, out hull)) return false;
        var b = _blend; at = AirPart.InHull(hull, s.X0 + (s.X1 - s.X0) * b, s.Y0 + (s.Y1 - s.Y0) * b, s.Z0 + (s.Z1 - s.Z0) * b); return true;
    }
}
