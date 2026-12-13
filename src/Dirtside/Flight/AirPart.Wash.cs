using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Flight;

// v0.3.10 (v0310-picture, issue 89; docs/v0310/20-aircraft-plan.md 2.2, 8.3, 8.5): what one that flies by does to what is round it: the air of its fans lays the grass flat (Render/CraftWind.cs), its engine's fire lights what is near
// by night (one light in all), and men who stand idle look after it (Crowd/CrowdPart.cs). Nothing is made per tick or frame.
public sealed partial class AirPart
{
    // ---- The air under its fans

    /// <summary>A Billygoat or Lifter Mach 1 with its fans turning, lower than look.craft windLow: the grass under it and round it lies down, the harder the lower it is. A Sparrow has no fans.</summary>
    private void Washes(LiveContext c, in Flown f, Vector3 at)
    {
        if (f.V.Kind == CraftKind.Sparrow || f.V.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Burning) return; var look = Look(c); var focus = c.Camera.Focus; float dx = at.X - focus.X, dz = at.Z - focus.Z; if (dx * dx + dz * dz > look.WindSeen * look.WindSeen) return;
        var high = MathF.Max(0, at.Y - c.Sim.Ground(at.X + c.OriginX, at.Z + c.OriginZ)); var force = 1 - high / MathF.Max(1, look.WindLow); if (force > 0) CraftWind.Add(at, (f.V.Kind == CraftKind.Billygoat ? 12 : 16) + high * 0.4f, MathF.Sqrt(force), focus);
    }

    // ---- The fire in its engine

    /// <summary>The engine nearest to the middle of the view that burns: where its fire shines out (picture space), and how hard it is driven (0..1). Number 0: none. Whether it is dark enough to see is the asker's to say.</summary>
    public (int Number, Vector3 At, float Hard) Fire => _fire;
    private (int Number, Vector3 At, float Hard) _fire;

    private void Burns(LiveContext c, in Flown f, Vector3 mouth)
    {
        if (f.V.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Burning || f.V.Kind == CraftKind.Sparrow && f.V.EnginesOut != 0) return; var focus = c.Camera.Focus; if (_fire.Number != 0 && Vector3.DistanceSquared(_fire.At, focus) <= Vector3.DistanceSquared(mouth, focus)) return;
        _fire = (f.Number, mouth, f.V.Doing is CraftDoing.Rolling or CraftDoing.Climbing or CraftDoing.Attacking or CraftDoing.Hovering or CraftDoing.Ropes ? 1 : 0.6f);
    }

    // ---- Who looks after it

    private readonly (float X, float Z)[] _seen = new (float, float)[Most]; private int _seenN;

    /// <summary>At the tick's end: those in the air low enough to turn a head.</summary>
    private void Seen(LiveContext c)
    {
        _seenN = 0; for (var k = 0; k < Most; k++) { ref readonly var f = ref _flown[k]; if (f.Number != 0 && !Wheeled(f.V.Doing) && f.BY - c.Sim.Ground(f.BX, f.BZ) < 90) _seen[_seenN++] = ((float)f.BX, (float)f.BZ); }
    }

    /// <summary>The way (the rules' yaw) from x, z to the nearest aircraft in the air within so many metres. False: none. Any thread, between this part's ticks.</summary>
    public bool Passes(double x, double z, float within, out float way)
    {
        var best = within * within; way = 0; var there = false; for (var i = 0; i < _seenN; i++) { float dx = _seen[i].X - (float)x, dz = _seen[i].Z - (float)z; if (dx * dx + dz * dz is var off && off < best) { best = off; way = MathF.Atan2(dx, dz); there = true; } } return there;
    }
}
