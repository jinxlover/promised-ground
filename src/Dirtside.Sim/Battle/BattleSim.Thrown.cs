using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 4, item 6 (O-gore.md 3 steps 1-4; critic 2.4, 3.1): blasts throw bodies. Owned by the blast-rules track.
// The rules own where a corpse ends up; the picture only draws it (BodyView.Lift is its height in the air, Velocity its way), so carriers walk to where it really lies.
// - A body killed by a blast (or by a back-blast) is launched inside Kill from the blast's push: speed = push * thrown.perStrength over its weight, at most thrown.mostMan
//   (about 9 m for a man) or thrown.mostBug, at thrown.elevationLeast..Most degrees. The wounded (down, not dead) are not thrown. Riders, men inside, carried bodies and bodies
//   wider than thrown.heaviest are not thrown. Bullets never throw (only bursts set _blasting).
// - Men lose limbs (arm_l, arm_r, leg_l, leg_r, head: their PartsLost bits 1..5, as soldier_*.body.json lists them) only when a heavy blast tears them (torn over 0.8), never from bullets.
// - Every flying body is stepped on one thread after the rockets: plain flight at 8.83 m/s2, stopped by walls, reading the ground as it is now (after this tick's craters);
//   it bounces (thrown.bounce), slides (thrown.slide) and lies; on a trench line it lies in the trench. At most thrown.aloft at once; past that a body falls in place.
//   Landing sends HappeningKind.Thrown (To: where it landed; From: its way and speed then; Size: how hard, 0..1).
// - ThrowNear (the Blast hook): corpses already lying near a burst are thrown again with thrown.again of the push, weaker further out; inside thrown.tearNear of the near reach
//   of a burst of thrown.tearKg or more, a lying corpse loses limbs (PartOff). Lying corpses are found in a small table made only on ticks with a burst.
// v0.3.1 (v031-melee, plan 07 D.2): the rules decide every flight and landing; near the camera the picture animates thrown, knocked and torn men as live Jolt ragdolls
// (src/Dirtside/Anim/RagdollLive.cs), pulled to where the rules put them. Past the ragdoll budget (planet.json ragdoll.most, a number, never a switch) and far away, the baked
// falls of before are the fallback.
public sealed partial class BattleSim
{
    /// <summary>True while a burst (or a back-blast) is being carried out: only then does a death throw the body. One thread.</summary>
    [Save.Made("set and cleared within one burst")] private bool _blasting;
    /// <summary>The bodies in the air or sliding, by place in the body list; _aloftN of them.</summary>
    private int[] _aloft = []; private int _aloftN;
    /// <summary>Bodies that found no place in the air (more than thrown.aloft at once): they fell where they died.</summary>
    public int ThrownLost { get; private set; }
    /// <summary>Bodies in the air or sliding now (for checks and the save rule).</summary>
    public int BodiesAloft => _aloftN;

    // The table of lying corpses, made on the first burst of a tick: one list per square of the body table (HashSide x HashSide, wrapping as it does).
    [Save.Made("made again on the first burst of a tick")] private int[] _lieHead = [], _lieNext = [], _lieUsed = [];
    [Save.Made("made again on the first burst of a tick")] private int _lieUsedN, _lieTick = -1;

    /// <summary>On the ground and still: not flying, not sliding. Carriers wait for this (Fetchable, Pick).</summary>
    private static bool OnTheGround(in Body b) => b.Air <= 0 && b.VY == 0 && b.Killer == 0 && (b.Act != Act.Dead || b.VX == 0 && b.VZ == 0); // v0.1.2 (kills W3): never while a bug holds him

    /// <summary>From Kill, after the Death happening: a blast's dead are thrown, and a heavy blast tears limbs off a man. One thread.</summary>
    private void Fling(int i, Vector3 push, float torn, float at)
    {
        if (!_blasting) return; ref var b = ref _b[i]; var th = _d.Thrown;
        if (b.Side == Side.Humans && torn > 0.8f) Limbs(ref b, 1 + b.Dice.Below(3), push, at);
        if (b.Riding || b.Within >= 0 || InBuilding(b) || b.Where == 4 || b.Carrier >= 0 || b.Gone || b.Killer != 0 || _d.Kinds[b.Kind].Radius > th.Heaviest) return; // v0.1.2: a man a bug holds goes with the bug
        var strength = push.Length(); if (strength >= th.Least) Launch(i, push, strength);
    }

    /// <summary>Sends a body into the air along push. Past thrown.aloft it stays where it is.</summary>
    private void Launch(int i, Vector3 push, float strength)
    {
        ref var b = ref _b[i]; var th = _d.Thrown; var k = _d.Kinds[b.Kind]; var room = Math.Max(0, th.Aloft);
        if (_aloft.Length != room && _aloftN == 0) _aloft = new int[room]; // once, and again only if the number is changed in the game
        if (_aloftN >= _aloft.Length) { ThrownLost++; return; }
        var weight = MathF.Pow(MathF.Max(0.2f, k.Radius) / 0.4f, 0.75f); var speed = MathF.Min(strength * th.PerStrength / weight, b.Side == Side.Humans ? th.MostMan : th.MostBug); if (speed < 0.5f) return;
        float flat = MathF.Sqrt(push.X * push.X + push.Z * push.Z), hx, hz; if (flat > 1e-3f) { hx = push.X / flat; hz = push.Z / flat; } else { var a = b.Dice.Unit() * MathF.Tau; hx = MathF.Sin(a); hz = MathF.Cos(a); }
        var least = th.ElevationLeast * MathF.PI / 180; var most = MathF.Max(least, th.ElevationMost * MathF.PI / 180); var up = Math.Clamp(MathF.Atan2(push.Y, flat), least, most);
        b.VX = hx * MathF.Cos(up) * speed; b.VZ = hz * MathF.Cos(up) * speed; b.VY = MathF.Sin(up) * speed; b.InTrench = false;
        if (b.Air > 0.02f) { for (var k2 = 0; k2 < _aloftN; k2++) if (_aloft[k2] == i) return; } else b.Air = 0.02f; // v0.3.1 (v031-medbug): a Medbug that died on a back is already falling from there (BattleSim.War.Chrism.cs Drop): it keeps its height
        _aloft[_aloftN++] = i;
    }

    /// <summary>A man loses n limbs (a head only now and then): his PartsLost bits 1..5 and a PartOff for the picture.</summary>
    private void Limbs(ref Body b, int n, Vector3 push, float at)
    {
        for (var j = 0; j < n; j++)
        {
            var r = b.Dice.Unit(); var part = r < 0.3f ? 1 : r < 0.6f ? 2 : r < 0.75f ? 3 : r < 0.9f ? 4 : 5; if ((b.PartsLost & 1 << part) != 0) continue;
            b.PartsLost |= (ushort)(1 << part); Tally.PartsOff++; _h.Add(new Happening(HappeningKind.PartOff, at, b.Id, -1, (ushort)part, b.X, b.Z, part is 3 or 4 ? 0.5f : 1.3f, push, 1));
        }
    }

    /// <summary>Every body in the air or sliding moves one tick. One thread, after the rockets.</summary>
    private void Aloft()
    {
        var keep = 0; for (var k = 0; k < _aloftN; k++)
        {
            var i = _aloft[k]; ref var b = ref _b[i]; if (b.Gone || b.Act != Act.Dead && b.KnockUntil == 0 || b.Carrier >= 0 || b.Killer != 0) { b.VX = b.VZ = b.VY = 0; b.Air = 0; continue; } // v0.1.2 (kills W3): the living fly too when knocked or dropped
            if (Flight(ref b)) _aloft[keep++] = i; else Landed(i);
        }
        _aloftN = keep;
    }

    /// <summary>A bug's corpse that has come to rest goes back on the Hive's list of the dead. Fallen put it there when it died, but Prune drops a body that is still flying
    /// (Fetchable waits for landing) and FindDead looks only for ours, so without this a thrown bug would never be carried home. One thread.</summary>
    private void Landed(int i)
    {
        ref var b = ref _b[i]; if (b.Act != Act.Dead) { LandedAlive(i, ref b); return; } // v0.1.2 (kills W3): a knocked man lies, then gets up (BattleSim.Kills.cs)
        if (_w is null) return; var m = _hive;
        if (b.Side != Side.Bugs || b.Act != Act.Dead || b.Gone || b.Carrier >= 0 || b.Kind == BierKind || b.Kind == VergerKind /* v0.3.3 (v033-hill) */ || m.Dead.Count >= 500 || m.PlaceOf.Length == 0 || m.Dead.Contains(i)) return;
        m.Dead.Add(i); m.DeadBy.Add(-1);
    }

    /// <summary>One tick of a thrown body. True: it still moves.</summary>
    private bool Flight(ref Body b)
    {
        var th = _d.Thrown; var edge = _g.Half - 2; var y = _g.Walk(b.X, b.Z) + b.Air; float nx = b.X + b.VX * Dt, nz = b.Z + b.VZ * Dt;
        if (MathF.Abs(nx) > edge) { nx = Math.Clamp(nx, -edge, edge); b.VX = 0; } if (MathF.Abs(nz) > edge) { nz = Math.Clamp(nz, -edge, edge); b.VZ = 0; }
        var floor = _g.Walk(nx, nz); if (_g.Top(nx, nz) > MathF.Max(y, floor) + 0.3f) { nx = b.X; nz = b.Z; b.VX = b.VZ = 0; floor = _g.Walk(nx, nz); } // a wall or block: it stops against it and drops
        if (b.Air > 0 || b.VY > 0)
        {
            b.VY -= global::Dirtside.Sim.Planet.Gravity * Dt; y += b.VY * Dt; b.X = nx; b.Z = nz;
            if (y > floor) { b.Air = y - floor; return true; }
            var hard = -b.VY; b.Air = 0; b.VY = 0; if (hard >= 2) _h.Add(new Happening(HappeningKind.Thrown, 0.5f, b.Id, -1, 0, b.X, b.Z, 0, new Vector3(b.VX, -hard, b.VZ), MathF.Min(1, hard / MathF.Max(1, th.MostMan))));
            if (hard * th.Bounce > 1) { b.VY = hard * th.Bounce; b.VX *= 0.6f; b.VZ *= 0.6f; b.Air = 0.01f; return true; } // a bounce
            if (b.VX == 0 && b.VZ == 0) { Lies(ref b); return false; }
            return true;
        }
        // Sliding on the ground until the grip stops it.
        var v = MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ); var slow = th.Slide * global::Dirtside.Sim.Planet.Gravity * Dt; if (v <= slow) { Lies(ref b); return false; }
        b.X = nx; b.Z = nz; b.VX *= (v - slow) / v; b.VZ *= (v - slow) / v; return true;
    }

    /// <summary>It comes to rest: on a trench line it lies in the trench.</summary>
    private void Lies(ref Body b) { b.VX = b.VZ = b.VY = 0; b.Air = 0; var node = _g.NodeOn(b.X, b.Z); if (node != Footing.Nowhere) { b.InTrench = true; b.Node = node; } }

    /// <summary>Called by <see cref="Blast"/> after the crater, before works and walls. <paramref name="reach"/>: metres round the burst that were searched for bodies. Corpses already
    /// lying near it are thrown again, and lose limbs close to a big one. One thread.</summary>
    private void ThrowNear(in BurstAt burst, float reach)
    {
        var th = _d.Thrown; if (th.Again <= 0 && th.TearNear <= 0) return; Lying(); var half = _g.Half; var m = HashSide - 1; var far = burst.Far; var kg = burst.Root * burst.Root * burst.Root;
        int x0 = HashAxis(burst.X - far, half), x1 = Math.Min(HashAxis(burst.X + far, half), x0 + m), z0 = HashAxis(burst.Z - far, half), z1 = Math.Min(HashAxis(burst.Z + far, half), z0 + m);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1; cx++)
                for (var j = _lieHead[(cz & m) * HashSide + (cx & m)]; j >= 0; j = _lieNext[j])
                {
                    ref var b = ref _b[j]; if (b.Gone || b.Act != Act.Dead || b.Carrier >= 0 || !OnTheGround(b)) continue; var k = _d.Kinds[b.Kind];
                    float dx = b.X - burst.X, dz = b.Z - burst.Z, full = MathF.Sqrt(dx * dx + dz * dz), d = MathF.Max(0, full - k.Radius * 0.7f); if (d > far) continue;
                    var each = b.Side == Side.Humans ? 3 : 4; var push = new Vector3(dx, 1.2f + burst.Near * 0.5f, dz) / MathF.Max(1, full) * (each + each * burst.Root) * th.Again * (1 - d / far);
                    if (d < burst.Near * th.TearNear && kg >= th.TearKg) { if (b.Side == Side.Humans) Limbs(ref b, 1, push, burst.At); else for (var p = 1 + b.Dice.Below(2); p > 0; p--) { var q = b.Dice.Below(11); if ((b.PartsLost & 1 << q) == 0) Off(ref b, q, push, burst.At); } }
                    if (k.Radius > th.Heaviest || b.Within >= 0 || th.Again <= 0) continue; var strength = push.Length(); if (strength >= th.Least) Launch(j, push, strength);
                }
    }

    /// <summary>The table of corpses lying still, made once in a tick (on its first burst). One thread.</summary>
    private void Lying()
    {
        if (_lieTick == _tick) return; _lieTick = _tick; var cells = HashSide * HashSide;
        if (_lieHead.Length != cells) { _lieHead = new int[cells]; Array.Fill(_lieHead, -1); _lieNext = new int[_b.Length]; _lieUsed = new int[_b.Length]; _lieUsedN = 0; } // once
        for (var u = 0; u < _lieUsedN; u++) _lieHead[_lieUsed[u]] = -1; _lieUsedN = 0; var half = _g.Half; var m = HashSide - 1;
        for (var i = 0; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Act != Act.Dead || b.Gone || b.Carrier >= 0 || !OnTheGround(b)) continue; var c = (HashAxis(b.Z, half) & m) * HashSide + (HashAxis(b.X, half) & m);
            if (_lieHead[c] < 0) _lieUsed[_lieUsedN++] = c; _lieNext[i] = _lieHead[c]; _lieHead[c] = i;
        }
    }
}
