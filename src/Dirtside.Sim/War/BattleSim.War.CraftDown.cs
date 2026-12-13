using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>How an aircraft that can fly no more comes down (v0310-down). Kept in saves: append only.</summary>
internal enum CraftFall : byte { None, Glides, Spirals }

/// <summary>What was hung under an aircraft that is down, until the fire reaches it. What 0: nothing here.</summary>
internal struct CraftCook { public byte What; public float X, Z, Kg; public int At; }

// v0.3.10 (v0310-down, issue 79): an aircraft is hurt, sets down, or is lost. Plan 20, section 7.2. The owner: "They die ."
// - Hurt under craft.hurtHome in the air: it lets go of its load (unarmed: it buries itself and does not go off) and goes home (HurtCraft), an engine out. One that can hang and is hurt under craft.setDown comes
//   down on the nearest open ground instead: nobody is lost.
// - Lost in the air: it glides (craft.glide metres for each metre of height, towards open ground) or spirals in. Where it strikes, everybody aboard dies, a strip of ground is crushed and torn, ours too.
// - Lost while it stands: those aboard get out beside it, hurt.
// - Either way it is a wreck from then on (WarState.Wrecks: cleared by labourers or stripped by Chewer bugs like any other), it burns, what it carried goes up 4 to 12 s later, and its place in the list is free in
//   the same tick (FreeCraft): nothing can still point at it.
// One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    private const int CookMost = 16;
    /// <summary>Loads lying in a burning wreck. Kept by nothing: each place is emptied when it goes up.</summary>
    private readonly CraftCook[] _cook = new CraftCook[CookMost];
    /// <summary>True while a burst or a crash belongs to nobody: it wakes a nest, but points at no man of ours and earns nobody anything (as a mine's or a Magazine's).</summary>
    [Save.Made("only while a crash or a load going up is worked out")] private bool _nobodys;
    private bool Nobodys(int what) => what is MineBlast or MagazineBlast || _nobodys || _unpointed /* v0310-strike */;

    // ---- Hurt

    /// <summary>HurtCraft, in the air and still flying: what its health says now. Engines go out as it is hurt; the Rocket bug's darts may put out more.</summary>
    partial void CraftHurt(int k)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var d = _d.Craft; var part = c.Hp / MathF.Max(1, a.Health); if (part >= d.HurtHome) return;
        c.EnginesOut |= 1; if (Laden(c)) { c.Load = CraftLoad.Crew; c.Passes = 0; /* v0310-hangar */ } if (NeedsRun(a) || part >= d.SetDown) return;
        if (a.Engines > 2) c.EnginesOut |= 2; if (c.Aim == CraftAim.Land || _tick < c.LookAgain) return;
        c.LookAgain = (int)_tick + Math.Max(1, (int)(d.SetDownAgain * ISimView.TicksPerSecond)); // found or not: one look, however often it is hit
        if (OpenSpot(c.X, c.Z, a.Long, out var at, k)) { LandCraft(k, at.X, at.Y, at.X, at.Y); c.Wait = CraftWhy.SetDown; }
    }

    /// <summary>The nearest place it can set down on: level and dry, with no building, wall or trench, strip, lane or apron, tree, wreck, other aircraft (k: itself), and none of ours or of theirs there. rough: trees and a slope will do (one that has
    /// hung in the air for long). False: none within reach (it goes on home).</summary>
    private bool OpenSpot(float x, float z, float size, out Vector2 at, int k = -1, bool rough = false)
    {
        var edge = _g.Half - 20; var reach = MathF.Max(0, _d.Craft.SetDownReach); var step = MathF.Max(4, reach / 10); for (var r = 0f; r <= reach; r += step)
        {
            var n = r == 0 ? 1 : Math.Clamp((int)(r * MathF.Tau / (step * 1.5f)), 8, 24); for (var j = 0; j < n; j++)
            {
                var way = j * MathF.Tau / n + r; float px = x + MathF.Sin(way) * r, pz = z + MathF.Cos(way) * r; if (MathF.Abs(px) > edge || MathF.Abs(pz) > edge || BuiltNear(px, pz, size * 0.6f) || CraftStands(k, px, pz, size + 2) || WreckAt(px, pz, size * 0.5f) || AnyoneNear(px, pz, size * 0.5f) || (rough ? _g.Water(px, pz) > 0 : !LevelDry(px, pz, size * 0.5f) || TreeWithin(px, pz, size * 0.5f))) continue;
                at = new(px, pz); return true;
            }
        }
        at = default; return false;
    }
    /// <summary>Something built, its whole length, or an airstrip with its lanes and aprons, lies within reach metres (a square).</summary>
    private bool BuiltNear(float x, float z, float reach) => StripNear(x, z, reach) || BuiltOn(x, z, 0, reach, reach);
    /// <summary>A square of ground r metres to each side of x, z is as level as a Lifter Mach 1 needs it to land, dry, and nothing is dug there.</summary>
    private bool LevelDry(float x, float z, float r)
    {
        if (!_g.Fits(new Block("", x, z, 0, r, r, HullHeight), MathF.Max(0.01f, _d.Lifting.Steep), out _)) return false; for (var i = -2; i <= 2; i++) for (var j = -2; j <= 2; j++) if (_g.Dug(x + i * r / 2, z + j * r / 2)) return false; return true;
    }
    private bool AnyoneNear(float x, float z, float reach)
    {
        var half = _g.Half; int x1 = HashAxis(x + reach, half); for (var cz = HashAxis(z - reach, half); cz <= HashAxis(z + reach, half); cz++)
            for (var cx = HashAxis(x - reach, half); cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++) { ref readonly var b = ref _b[_hashAt[e].I]; if (b.Alive && !b.Gone && b.Where != WhereIs.Aircraft && Dist(b.X, b.Z, x, z) < reach) return true; } }
        return false;
    }

    // ---- Lost

    partial void CraftLost(int k, ref bool took)
    {
        took = true; ref var c = ref _craft[k]; if (!Aloft(c)) { GetOut(k); BecomesWreck(k, 0); return; }
        var a = CraftKindOf(c); c.Doing = CraftDoing.Falling; NoTask(ref c); c.Home = false; c.Firing = false; c.Why = c.Wait = CraftWhy.None; c.Aim = CraftAim.Stay; c.EnginesOut = (byte)((1 << Math.Clamp(a.Engines, 1, 8)) - 1);
        c.Fall = _dice.Chance(_d.Craft.Spirals) ? CraftFall.Spirals : CraftFall.Glides; if (c.Fall == CraftFall.Glides) GlideTo(ref c, a);
    }

    /// <summary>Where its glide would end, in nine ways from straight on to nearly square: the one with the fewest of ours and no building, the straightest of those.</summary>
    private void GlideTo(ref CraftSlot c, BattleData.AircraftData a)
    {
        var far = MathF.Max(20, (c.Y - _g.Drawn(c.X, c.Z)) * MathF.Max(1, _d.Craft.Glide)); var edge = _g.Half - 10; var best = float.MaxValue;
        for (var n = -4; n <= 4; n++)
        {
            var yaw = c.Yaw + n * 0.35f; float x = Math.Clamp(c.X + MathF.Sin(yaw) * far, -edge, edge), z = Math.Clamp(c.Z + MathF.Cos(yaw) * far, -edge, edge); var bad = Math.Abs(n) * 0.2f; if (BuiltNear(x, z, a.Long)) bad += 10;
            for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Alive && !b.Gone && b.Where != WhereIs.Aircraft && Dist(b.X, b.Z, x, z) < a.Long * 1.5f) bad++; }
            if (bad < best) { best = bad; c.AimX = x; c.AimZ = z; }
        }
    }

    partial void StepDown()
    {
        for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Doing == CraftDoing.Falling) FallStep(k);
        for (var j = 0; j < _cook.Length; j++)
        {
            ref var q = ref _cook[j]; if (q.What == 0 || _tick < q.At) continue; var now = q; q = default; // emptied first: what it brings down may lay another here
            var first = _h.Count; _nobodys = true; Blast(now.X, now.Z, 0.5f, now.What, by: 0, struck: -1, at: 0, size: now.Kg); _nobodys = false; NamesCraft(first, now.What, 0); /* not body 0's */
        }
    }

    private void FallStep(int k)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var d = _d.Craft; c.WasX = c.X; c.WasY = c.Y; c.WasZ = c.Z; var edge = _g.Half - 5; float sink;
        if (c.Fall == CraftFall.Spirals)
        {
            c.Yaw = MathF.IEEERemainder(c.Yaw + 2.6f * Dt, MathF.Tau); c.Speed += (a.Work - c.Speed) * MathF.Min(1, Dt); c.Rise = MathF.Max(-d.FallMost, c.Rise - global::Dirtside.Sim.Planet.Gravity * Dt); sink = -c.Rise; Leans(ref c, -CraftBank, -0.5f);
        }
        else
        {
            var want = NeedsRun(a) ? d.GlideFast : d.GlideSlow; c.Speed += Math.Clamp(want - c.Speed, -15 * Dt, 15 * Dt); var turn = Math.Clamp(Angle(c.Yaw, MathF.Atan2(c.AimX - c.X, c.AimZ - c.Z)), -a.Turn * 0.6f, a.Turn * 0.6f); if (Dist(c.X, c.Z, c.AimX, c.AimZ) < 25) turn = 0;
            c.Yaw = MathF.IEEERemainder(c.Yaw + turn * Dt, MathF.Tau); sink = MathF.Max(2, c.Speed / MathF.Max(1, d.Glide)); c.Rise += Math.Clamp(-sink - c.Rise, -8 * Dt, 8 * Dt); sink = MathF.Max(0, -c.Rise); Leans(ref c, -turn, -0.15f);
        }
        c.X = Math.Clamp(c.X + MathF.Sin(c.Yaw) * c.Speed * Dt, -edge, edge); c.Z = Math.Clamp(c.Z + MathF.Cos(c.Yaw) * c.Speed * Dt, -edge, edge); c.Y -= sink * Dt;
        var floor = _g.Drawn(c.X, c.Z); var list = _w!.Buildings; for (var n = 0; n < list.Count; n++) { var s = list[n]; if (s.Ruin) continue; var kind = KindOf(s); if (c.Y < floor + kind.Height && Dist(s.X, s.Z, c.X, c.Z) < MathF.Min(kind.HalfWide, kind.HalfDeep)) { Strikes(k); return; } }
        if (c.Y <= floor + a.Tall / 2) Strikes(k);
    }

    /// <summary>It is down: those aboard die, one after another, the ordinary way; the ground it ran over is crushed and torn; a wreck lies there.</summary>
    private void Strikes(int k)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var number = c.Number; _rec.VehiclesLost++; _rec.LostBy[(int)LossCause.Vehicles] += Math.Max(0, a.Crew); Tally.MenLost += Math.Max(0, a.Crew); Lost();
        for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != number || b.Act == Act.Dead) continue; HarmIs(i, LossCause.Vehicles); Kill(i, new Vector3(0, 1, 0), 0, 0.5f); }
        float sn = MathF.Sin(c.Yaw), cs = MathF.Cos(c.Yaw), edge = _g.Half - 5; var r = MathF.Max(1, a.Long * _d.Craft.CrashWide); var steps = c.Fall == CraftFall.Spirals ? 1 : 3; _nobodys = true;
        for (var n = 0; n < steps; n++)
        {
            c.X = Math.Clamp(c.X + (n > 0 ? sn * r * 1.5f : 0), -edge, edge); c.Z = Math.Clamp(c.Z + (n > 0 ? cs * r * 1.5f : 0), -edge, edge); Crush(c.X, c.Z, r, 0, 0.5f); BlastCraft(c.X, c.Z, r, r + 0.3f, Oh.CrushDamage);
        }
        _nobodys = false; BecomesWreck(k, (byte)(c.Fall == CraftFall.Spirals ? 1 : 0));
    }

    /// <summary>Lost while it stood: those aboard get out round it, hurt, alive. Those who fly it walk away: they are no bodies, and nobody counts them lost.</summary>
    private void GetOut(int k)
    {
        ref readonly var c = ref _craft[k]; var a = CraftKindOf(c); var number = c.Number; var n = 0; _rec.VehiclesLost++; Lost();
        for (var g = 0; g < _squads.Length /* v0310-lift: a wounded labourer too */; g++)
        {
            var q = _squads[g]; var theirs = q.InCraft == number; var any = false; /* v0310-lift: a wounded man it carries is of a squad that is elsewhere */
            for (var i = q.First; i < q.First + q.Count; i++)
            {
                ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != number || b.Act == Act.Dead) continue; float x = c.X, z = c.Z;
                for (var t = 0; t < 12; t++) { var way = n++ * 2.4f; var off = a.Long * 0.5f + 2 + t * 0.5f; x = c.X + MathF.Sin(way) * off; z = c.Z + MathF.Cos(way) * off; if (!_g.Stuck(x, z)) break; }
                AlightCraft(i, x, z); b.Hp = MathF.Max(1, b.Hp - b.Full * Math.Clamp(_d.Craft.OutHurt, 0, 0.95f)); b.Hurt = 1; any = true;
            }
            if (any && theirs) Send(q, Order.Hold, c.X - MathF.Sin(c.Yaw) * (a.Long + 8), c.Z - MathF.Cos(c.Yaw) * (a.Long + 8)); // behind it, clear of the fire: not back to where they stood before they boarded
        }
    }

    /// <summary>The aircraft is a wreck where it lies, on fire, and its place in the list is free. What hung under it goes up when the fire reaches it.</summary>
    private void BecomesWreck(int k, byte lies)
    {
        ref readonly var c = ref _craft[k]; var d = _d.Craft; float x = c.X, z = c.Z; var kind = (WreckKind)((int)WreckKind.Sparrow + Math.Clamp((int)c.Kind, 0, 2)); var a = CraftKindOf(c); var yaw = c.Yaw; var load = c.Load;
        for (var n = 0; n < 20 && _g.Stuck(x, z); n++) { x = c.X - MathF.Sin(yaw) * (n + 1) * 2; z = c.Z - MathF.Cos(yaw) * (n + 1) * 2; } // never inside a building's walls: back the way it came
        var known = CraftKnown(k); /* v0.3.10: the bugs watched it come down: they know where it lies */ FreeCraft(k); AddWreck(x, z, yaw, kind, IronBackOf(kind), lies, known); LeaveFire(x, z, -1, 0.5f, a.Long * 0.35f, d.WreckBurns, d.WreckHot); Cooks(x, z, load);
    }

    private void Cooks(float x, float z, CraftLoad load)
    {
        var at = (int)load - 1; if (at < 0 || at >= _d.CraftLoads.Length || load > CraftLoad.BigBomb) return; var row = _d.CraftLoads[at]; var kg = load == CraftLoad.Rockets ? _d.Launcher.Kg * row.Count : row.Kg * row.Count; if (kg <= 0) return;
        for (var j = 0; j < _cook.Length; j++) if (_cook[j].What == 0) { _cook[j] = new CraftCook { What = load == CraftLoad.BigBomb ? CraftBigBomb : CraftBomb, X = x, Z = z, Kg = kg, At = (int)_tick + (int)(_dice.Range(_d.Craft.CookLeast, MathF.Max(_d.Craft.CookLeast, _d.Craft.CookMost)) * ISimView.TicksPerSecond) }; return; }
    }
}
