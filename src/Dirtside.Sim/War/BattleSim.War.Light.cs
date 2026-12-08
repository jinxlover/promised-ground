using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (defences W3; B10 3 with the owner's decisions: no power). The spotlight: a big lamp high on an iron tower (warart's spotlight.place). It needs no power: it shines by itself from
// dusk to dawn (while the night is past light.on). At night it sweeps the arc set when it was placed (light.arc degrees either side of its front, light.sweep degrees a second), its pool
// light.pool metres across falling light.sweepAt of light.reach out, or where the ground cuts the beam (the beam is a ray from the lamp at light.height). When bugs stand in the pool it
// holds there and follows the biggest crowd in reach for light.hold seconds, then sweeps on. Orders on its panel: Point (a spot in its arc: it holds there) and Sweep.
// Slatted iron shutters close for light.shutFor seconds when a burst lands within light.shut metres: the blast hurts it light.shutBlast as much, and no light passes meanwhile.
// A Glue bug's resin within light.resin metres blinds the glass (no pool) until Engineers wipe it (light.clean team-seconds, as mending) or our fire burns the resin off.
// A ruin has no light. A shining pool is an eye of our own (BattleSim.War.Night.cs). One thread (the war's step), nothing allocated.
public sealed partial class BattleSim
{
    /// <summary>Every tick: each spotlight's beam moves; twice a second it looks for bugs in its pool and where the ground cuts the beam.</summary>
    private void StepLights()
    {
        if (Book is not { } bk) return; var ld = Ld; var all = _w!.Buildings; var twice = _tick % 10 == 3;
        for (var k = 0; k < all.Count && k < DefenceBook.Places; k++)
        {
            var s = all[k]; if (KindOf(s).Does != Purpose.Light || s.Side != Side.Humans) { if (bk.LightOwner[k] != 0) { bk.LightOwner[k] = 0; bk.Shines[k] = false; } continue; }
            if (bk.LightOwner[k] != s.Number) { bk.LightOwner[k] = s.Number; bk.Bearing[k] = s.Yaw; bk.AimBearing[k] = s.Yaw; bk.Out[k] = MathF.Max(1, ld.Reach) * Math.Clamp(ld.SweepAt, 0.05f, 1); bk.AimOut[k] = bk.Out[k]; bk.Mode[k] = 0; bk.Way[k] = 1; bk.Blinded[k] = false; bk.Clean[k] = 0; bk.HoldUntil[k] = bk.ShutUntil[k] = 0; bk.PoolX[k] = s.X; bk.PoolZ[k] = s.Z; }
            if (bk.Blinded[k] && s.Built >= 1 && !s.Ruin) { if (twice && ResinBurnt(s)) Unblind(s, k); else s.Why = Blinded; } else if (ReferenceEquals(s.Why, Blinded)) s.Why = "";
            var on = s.Stands && !bk.Blinded[k] && _dark >= Math.Clamp(ld.On, 0, 1) && ld.Pool > 0; bk.Shines[k] = on && bk.ShutUntil[k] <= _tick; if (!on) continue;
            // The beam: sweeping, pointed, or held on the crowd.
            var arc = MathF.Max(0, ld.Arc) * MathF.PI / 180; var half = MathF.Min(MathF.PI, arc);
            if (bk.Mode[k] == 2 && _tick >= bk.HoldUntil[k]) bk.Mode[k] = 0;
            if (bk.Mode[k] == 0)
            {
                var step = MathF.Max(0, ld.Sweep) * MathF.PI / 180 * Dt * bk.Way[k]; var off = Angle(s.Yaw, bk.Bearing[k]) + step; // from the front
                if (off > half) { off = half; bk.Way[k] = -1; } else if (off < -half) { off = -half; bk.Way[k] = 1; } bk.Bearing[k] = s.Yaw + off; bk.Out[k] = MathF.Max(1, ld.Reach) * Math.Clamp(ld.SweepAt, 0.05f, 1);
            }
            else if (bk.Mode[k] == 1) { bk.Bearing[k] = Turn(bk.Bearing[k], bk.AimBearing[k], 0.6f * Dt * MathF.Max(1, ld.Sweep)); bk.Out[k] = bk.AimOut[k]; }
            if (twice) { Cut(s, k); if (bk.Mode[k] != 1) Hold(s, k, half); }
            else { var (sn, cs) = MathF.SinCos(bk.Bearing[k]); var reach = MathF.Min(bk.Out[k], _lightCut[k] > 0 ? _lightCut[k] : bk.Out[k]); bk.PoolX[k] = s.X + sn * reach; bk.PoolZ[k] = s.Z + cs * reach; }
        }
    }
    private const string Blinded = "Blinded";
    /// <summary>By place: how far out the ground cuts the beam now (m; 0 not yet known). Worked out twice a second.</summary>
    [Save.Made("worked out twice a second from the beam and the ground")] private readonly float[] _lightCut = new float[DefenceBook.Places];

    /// <summary>The beam is a ray from the lamp (light.height above the tower's foot) towards the ground at its pool: where it meets the ground or a building, the pool is.</summary>
    private void Cut(Structure s, int k)
    {
        var bk = _def!; var (sn, cs) = MathF.SinCos(bk.Bearing[k]); var want = MathF.Max(2, bk.Out[k]); var y = _g.Walk(s.X, s.Z) + MathF.Max(1, Ld.Height);
        float tx = s.X + sn * want, tz = s.Z + cs * want; var dir = Vector3.Normalize(new Vector3(tx - s.X, _g.Walk(tx, tz) - y, tz - s.Z)); var flat = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
        var t = _g.Strike(s.X + sn * 2, y, s.Z + cs * 2, dir, want / MathF.Max(0.05f, flat) + 4); var reach = MathF.Min(want, 2 + t * flat); _lightCut[k] = reach; bk.PoolX[k] = s.X + sn * reach; bk.PoolZ[k] = s.Z + cs * reach;
    }

    /// <summary>Twice a second: bugs in the pool, and the light holds on them, following the biggest crowd in its reach and arc for light.hold seconds.</summary>
    private void Hold(Structure s, int k, float half)
    {
        var bk = _def!; var ld = Ld; var r = MathF.Max(1, ld.Pool) * 0.5f; var inPool = false;
        for (var n = 0; n < _houses.Length && !inPool; n++) { var h = _houses[n]; if (h.Used == 0 || h.Able == 0 || _box[n].Far(bk.PoolX[k], bk.PoolZ[k], r)) continue; for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able || b.Gone) continue; float dx = b.X - bk.PoolX[k], dz = b.Z - bk.PoolZ[k]; if (dx * dx + dz * dz <= r * r) { inPool = true; break; } } }
        if (inPool && bk.Mode[k] == 0) { bk.Mode[k] = 2; bk.HoldUntil[k] = _tick + (int)(MathF.Max(0, ld.Hold) * ISimView.TicksPerSecond); }
        if (bk.Mode[k] != 2) return;
        // The biggest crowd in reach and in the arc: the nest with the most bugs there, aimed at their middle.
        var reach = MathF.Max(1, ld.Reach); var best = 0; float bx = 0, bz = 0;
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || h.Able == 0 || _box[n].Far(s.X, s.Z, reach)) continue; var c = 0; float sx = 0, sz = 0;
            for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able || b.Gone) continue; float dx = b.X - s.X, dz = b.Z - s.Z; if (dx * dx + dz * dz > reach * reach || MathF.Abs(Angle(s.Yaw, MathF.Atan2(dx, dz))) > half) continue; c++; sx += b.X; sz += b.Z; }
            if (c > best) { best = c; bx = sx / c; bz = sz / c; }
        }
        if (best == 0) return; var to = MathF.Atan2(bx - s.X, bz - s.Z); bk.Bearing[k] = Turn(bk.Bearing[k], to, MathF.Max(1, ld.Sweep) * 3 * MathF.PI / 180 * 0.5f); bk.Out[k] = Math.Clamp(MathF.Sqrt((bx - s.X) * (bx - s.X) + (bz - s.Z) * (bz - s.Z)), 4, reach);
    }

    /// <summary>The player's Point (a spot: it turns there and holds) and Sweep (back to sweeping its arc). A spot outside its arc is held at the arc's edge, beyond its reach at its reach.</summary>
    private void LightOrder(Structure s, in Told o)
    {
        if (Book is not { } bk || KindOf(s).Does != Purpose.Light || (uint)s.Slot >= DefenceBook.Places) return; var k = s.Slot; if (bk.LightOwner[k] != s.Number) return;
        if (o.Kind == OrderKind.Sweep) { bk.Mode[k] = 0; return; }
        var ld = Ld; var half = MathF.Min(MathF.PI, MathF.Max(0, ld.Arc) * MathF.PI / 180); float dx = o.X - s.X, dz = o.Z - s.Z; var off = Math.Clamp(Angle(s.Yaw, MathF.Atan2(dx, dz)), -half, half);
        bk.AimBearing[k] = s.Yaw + off; bk.AimOut[k] = Math.Clamp(MathF.Sqrt(dx * dx + dz * dz), 4, MathF.Max(4, ld.Reach)); bk.Mode[k] = 1; _lightCut[k] = 0;
    }

    /// <summary>A Glue bug's resin lands at x, z: the glass of every spotlight of ours within light.resin metres is blinded until it is wiped. One thread.</summary>
    private void BlindLights(float x, float z)
    {
        if (Book is not { } bk) return; var all = _w!.Buildings; var r = MathF.Max(0, Ld.Resin);
        for (var k = 0; k < all.Count && k < DefenceBook.Places; k++)
        {
            if (bk.LightOwner[k] == 0) continue; var s = all[k]; if (s.Number != bk.LightOwner[k] || !s.Stands) continue; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz > r * r) continue;
            bk.Blinded[k] = true; bk.Clean[k] = 0; bk.Shines[k] = false; s.Why = Blinded; s.Version++;
        }
    }

    /// <summary>Wiped clean, or the resin burnt off: it shines again.</summary>
    private void Unblind(Structure s, int k) { var bk = _def!; bk.Blinded[k] = false; bk.Clean[k] = 0; if (ReferenceEquals(s.Why, Blinded)) s.Why = ""; s.Version++; }

    /// <summary>A fire one of ours lit burns at the lamp's foot (our flamer's gout): the resin burns off.</summary>
    private bool ResinBurnt(Structure s)
    {
        var now = _tick * Dt; for (var c = 0; c < _fireN; c++) { ref var f = ref _fires[c]; if (f.Until <= now || (uint)f.By >= (uint)_b.Length || _b[f.By].Side != Side.Humans) continue; float dx = f.X - s.X, dz = f.Z - s.Z, r = f.R + 2.5f; if (dx * dx + dz * dz <= r * r) return true; } return false;
    }

    /// <summary>Engineers at a blinded spotlight wipe the glass (team-seconds, light.clean in all). True: that was the work (it is not mended meanwhile).</summary>
    private bool WipeLight(Structure s, float team)
    {
        if (_def is not { } bk || (uint)s.Slot >= DefenceBook.Places || bk.LightOwner[s.Slot] != s.Number || !bk.Blinded[s.Slot]) return false;
        bk.Clean[s.Slot] += team; if (bk.Clean[s.Slot] >= MathF.Max(0.1f, Ld.Clean)) Unblind(s, s.Slot); return true;
    }

    /// <summary>A spotlight blinded by resin wants Engineers (as a hurt building does).</summary>
    private bool LightWantsWiping(Structure s) => _def is { } bk && (uint)s.Slot < DefenceBook.Places && bk.LightOwner[s.Slot] == s.Number && bk.Blinded[s.Slot] && s.Stands;

    /// <summary>A burst at x, z: the shutters of every spotlight within light.shut metres close for light.shutFor seconds. Returns the share of the blast the light at place k takes.</summary>
    private float Shutters(Structure s, float x, float z)
    {
        if (_def is not { } bk || (uint)s.Slot >= DefenceBook.Places || bk.LightOwner[s.Slot] != s.Number) return 1; var ld = Ld; float dx = s.X - x, dz = s.Z - z;
        if (dx * dx + dz * dz > ld.Shut * ld.Shut) return 1; bk.ShutUntil[s.Slot] = Math.Max(bk.ShutUntil[s.Slot], _tick + (int)(MathF.Max(0, ld.ShutFor) * ISimView.TicksPerSecond)); bk.Shines[s.Slot] = false; return Math.Clamp(ld.ShutBlast, 0, 1);
    }

    /// <summary>A known spotlight of ours that shines now (for the bugs: the Hive knows it, and at night it shines).</summary>
    private bool LightShines(int number, out Structure? light)
    {
        light = null; if (_def is not { } bk) return false; foreach (var s in _w!.Buildings) if (s.Number == number) { light = s; break; }
        return light is { } l && (uint)l.Slot < DefenceBook.Places && bk.LightOwner[l.Slot] == number && bk.Shines[l.Slot];
    }

    /// <summary>Our spotlights and their pools: standing ones, shining or not (a blinded or day-dark lamp still turns its head). Nothing allocated.</summary>
    public int CopyLights(Span<LightView> into)
    {
        if (_w is null || _def is not { } bk) return 0; var n = 0; var all = _w.Buildings; var ld = Ld; var r = MathF.Max(1, ld.Pool) * 0.5f;
        for (var k = 0; k < all.Count && k < DefenceBook.Places && n < into.Length; k++)
        {
            if (bk.LightOwner[k] == 0) continue; var s = all[k]; if (s.Number != bk.LightOwner[k] || !s.Stands) continue; var shut = bk.ShutUntil[k] > _tick ? 1f : 0f;
            var (sn, cs) = MathF.SinCos(bk.Bearing[k]); float px = bk.Shines[k] ? bk.PoolX[k] : s.X + sn * 20, pz = bk.Shines[k] ? bk.PoolZ[k] : s.Z + cs * 20; // dark: the head still points along its bearing
            into[n++] = new LightView(s.Number, s.X, s.Z, MathF.Max(1, ld.Height), px, pz, r, bk.Shines[k], bk.Blinded[k], shut);
        }
        return n;
    }
}
