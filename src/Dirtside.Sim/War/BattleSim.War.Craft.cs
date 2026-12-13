using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>What an aircraft is told now (v0310-craft). Stay: it stands on the ground. Taxi: over the ground to Aim. Roll: a run along Aim to AimTo until it flies. Go: to Aim; there it circles, or
/// hangs if it can. Land: one that rolls comes down along Aim to AimTo and stops at AimTo; one that doesn't comes straight down at Aim. Winch (v0310-hangar): turned to the yaw AimToX, then drawn backwards to Aim. Kept in saves: append only.</summary>
internal enum CraftAim : byte { Stay, Taxi, Roll, Go, Circle, Hover, Land, Winch }

// v0.3.10 (v0310-craft, issue 75): the aircraft in the rules: raised, hurt, lost, sent home and why, and the men aboard. How one flies: BattleSim.War.CraftFly.cs. Plan 20, sections 2 and 7.1.
// For the tracks that come after. All of it on the one thread of StepWar, unless it says otherwise:
//   RaiseCraft, HurtCraft, HomeCraft, BoardCraft, AlightCraft, AboardCraft                   here
//   TaxiCraft, RollCraft, SendCraft, CircleCraft, HoverCraft, LandCraft, Aloft, SoundRun     CraftFly.cs
// and the hooks at the end of this file, for the tracks named there.
public sealed partial class BattleSim
{
    private BattleData.AircraftData CraftKindOf(in CraftSlot c) => _d.Aircraft[Math.Clamp((int)c.Kind, 0, _d.Aircraft.Length - 1)];
    /// <summary>It can't leave the ground without a run (a Sparrow); the others go straight up.</summary>
    private static bool NeedsRun(BattleData.AircraftData a) => a.Roll > 0;

    /// <summary>A new aircraft stands at x, z, whole, its boxes full. hangar, strip: the buildings' Numbers (0 none). Its place in the list, or -1: there are as many as may be (craft.most).</summary>
    private int RaiseCraft(CraftKind kind, float x, float z, float yaw, int hangar = 0, byte bay = 0, int strip = 0)
    {
        if (_w is null || (uint)kind >= (uint)_d.Aircraft.Length) return -1; var n = 0; for (var j = 0; j < _craft.Length; j++) if (_craft[j].Number != 0) n++;
        if (n >= _d.Craft.Most) return -1; var k = TakeCraft(kind); if (k < 0) return -1; ref var c = ref _craft[k]; var a = CraftKindOf(c);
        c.X = c.WasX = x; c.Z = c.WasZ = z; c.Y = c.WasY = _g.Drawn(x, z) + a.Tall / 2; c.Yaw = yaw; c.Hp = a.Health; c.Boxes = a.Boxes; c.Wheels = 1; c.Hangar = hangar; c.Bay = bay; c.Strip = strip; return k;
    }

    /// <summary>Those who fly our aircraft: part of it, not bodies on the field; they count against the homes (PopUsed).</summary>
    private int CraftCrews() { var n = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0) n += Math.Max(0, CraftKindOf(_craft[k]).Crew); return n; }

    partial void StepCraft()
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref var c = ref _craft[k]; if (c.Number == 0) continue; c.WasX = c.X; c.WasY = c.Y; c.WasZ = c.Z; if (c.Doing is CraftDoing.Falling or CraftDoing.Burning) continue; // v0310-down moves these (StepDown)
            if (c.Hp <= 0) { LoseCraft(k); continue; }
            LookOut(k); /* v0310-rocket-bug */ if (c.Home && Aloft(c)) HomeStep(k); FlyCraft(k);
        }
        if (_tick % ISimView.TicksPerSecond == 13) for (var q = 0; q < Infantry; q++) if (_squads[q].InCraft != 0 && !AnyAboard(_squads[q], _squads[q].InCraft) /* v0310-lift: a wounded man of it in another one doesn't count */) _squads[q].InCraft = 0; // the last of it died, or got off some other way
    }

    // ---- Hurt and lost

    /// <summary>An aircraft is hit. Below craft.hurtHome of its health, in the air, it turns for home by itself. The step after its last health is gone it is lost (LoseCraft).</summary>
    private void HurtCraft(int k, float damage)
    {
        if ((uint)k >= (uint)_craft.Length || damage <= 0) return; ref var c = ref _craft[k]; if (c.Number == 0 || c.Hp <= 0) return; c.Hp = MathF.Max(0, c.Hp - damage);
        if (c.Hp > 0 && c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome) HomeCraft(k, CraftWhy.Hit); if (c.Hp > 0 && Aloft(c)) CraftHurt(k);
    }

    /// <summary>Blast: what bursts near an aircraft on the ground hurts it, in full up to near, down to nothing at far, measured from its hull. One in the air isn't hurt from the ground.</summary>
    private void BlastCraft(float x, float z, float near, float far, float damage)
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref var c = ref _craft[k]; if (c.Number == 0 || Aloft(c)) continue; var d = MathF.Max(0, Dist(c.X, c.Z, x, z) - CraftKindOf(c).Long * 0.4f); if (d >= far) continue;
            HurtCraft(k, damage * (d <= near ? 1 : (far - d) / MathF.Max(0.1f, far - near)));
        }
    }

    /// <summary>It can fly no more. v0310-down takes it from here (it falls, burns and lies); until that track is in, it is gone at once, and everybody aboard with it (the owner: "They die").</summary>
    private void LoseCraft(int k)
    {
        ref var c = ref _craft[k]; var number = c.Number; LetStripGo(c); var took = false; CraftLost(k, ref took); if (took) return;
        for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != number || b.Act == Act.Dead) continue; HarmIs(i, LossCause.Vehicles); Kill(i, new Vector3(0, 1, 0), 0, 0.5f); }
        FreeCraft(k);
    }

    // ---- Home

    /// <summary>It goes home, and why (the first reason stays until it flies again). Whoever keeps it busy (a line, a circle, a trip) looks at <see cref="CraftSlot.Home"/> and lets go.</summary>
    private void HomeCraft(int k, CraftWhy why) { if ((uint)k >= (uint)_craft.Length) return; ref var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c) || c.Home) return; c.Why = why; c.Home = true; c.Firing = false; NoTask(ref c); }
    /// <summary>Its task is over: nothing of it is shown any more (issue 102).</summary>
    private static void NoTask(ref CraftSlot c) { c.Task = CraftTask.None; c.TaskX = c.TaskZ = c.TaskToX = c.TaskToZ = c.TaskReach = 0; c.TaskSquad1 = c.Call = 0; c.Ropes = false; }
    partial void CraftClears(KeptBy what, int at, int from)
    {
        if (what == KeptBy.Squad) for (var k = 0; k < _craft.Length; k++) if (_craft[k].TaskSquad1 == at + 1) NoTask(ref _craft[k]); // the squad it circled over is gone: the next one in that place never asked for it
    }

    /// <summary>Each tick of the way home: down as soon as it may; until then it circles where it would come down, and Wait says why.</summary>
    private void HomeStep(int k)
    {
        ref var c = ref _craft[k]; var a = CraftKindOf(c); var ship = _w!.Ship; float x = ship.X, z = ship.Z;
        if (!NeedsRun(a))
        {
            if (c.Aim == CraftAim.Land) return; var by = Find(c.Hangar) is { Stands: true } h ? h : ship; var off = KindOf(by).HalfDeep + a.Long; x = by.X + MathF.Sin(by.Yaw) * off; z = by.Z + MathF.Cos(by.Yaw) * off; var free = true; CraftPad(k, ref x, ref z, ref free); if (c.Aim == CraftAim.Land) return; // the hangar track says which spot, or sent it down already
            c.Wait = free ? CraftWhy.None : CraftWhy.StripBusy; if (free && Dist(c.X, c.Z, x, z) < MathF.Max(60, a.Speed * 2)) { LandCraft(k, x, z, x, z); return; } if (!free) StillUp(ref c); // v0310-hangar
            if (c.Aim is not (CraftAim.Go or CraftAim.Hover) || Dist(c.AimX, c.AimZ, x, z) > 5) SendCraft(k, x, z); return;
        }
        if (c.Aim == CraftAim.Land && c.Leg == 2) return; // it has touched
        if (ComesDownDry(k)) return; LoadTooHeavy(ref c, a); // v0310-hangar (BattleSim.War.StripQueue.cs)
        var need = LandRoll(c, a); var s = StripAt(c.Strip); if (s < 0 || _strips[s].Open == 0 || SoundRun(_strips[s], out _, out _) < need) s = AnyStrip(need) is >= 0 and var other ? other : s;
        if (s < 0) c.Wait = CraftWhy.NoStrip;
        else
        {
            x = _strips[s].X; z = _strips[s].Z; if (SoundRun(_strips[s], out _, out _) < need) c.Wait = CraftWhy.StripCut; else if (StripLands(k, s, need)) return; // v0310-strip: when, over which metres, the lamps, who is on the plate (BattleSim.War.AirstripAsk.cs)
        }
        StillUp(ref c); /* v0310-hangar */ LetStripGo(c); if (c.Aim != CraftAim.Circle || Dist(c.AimX, c.AimZ, x, z) > 5) CircleCraft(k, x, z);
    }

    /// <summary>Another strip it can come down on: the one with the longest sound run, at least so long, with an open end; -1 none.</summary>
    private int AnyStrip(float least) { var best = -1; var most = least; for (var s = 0; s < _strips.Length; s++) if (_strips[s].Number != 0 && _strips[s].Open != 0 && SoundRun(_strips[s], out _, out _) is var run && run >= most && Find(_strips[s].Number) is { Doomed: false } /* v0310-hangar: not one that is coming down */) { most = run; best = s; } return best; }
    /// <summary>The strip it held for its run or its landing is free for the next.</summary>
    private void LetStripGo(in CraftSlot c) { for (var s = 0; s < _strips.Length; s++) StripLeft(s, c.Number); }

    /// <summary>The player's words for a reason ("": none).</summary>
    public static string CraftWord(CraftWhy why) => why switch
    {
        CraftWhy.BugsThere => "Bugs at the landing place", CraftWhy.NoRoom => "No room to land", CraftWhy.NobodyCame => "Nobody came", CraftWhy.NoGoods => "No ammunition", CraftWhy.NoMedics => "No medics there", // v0310-lift
        CraftWhy.TooFar => "Too far", CraftWhy.BugsNearThem => "Bugs near them", CraftWhy.RocketNearThem => "Rocket bug near them", CraftWhy.OurFireThere => "Our fire there", // v0310-medics-lifter
        CraftWhy.Told => "Called home", CraftWhy.Spent => "Nothing left to drop", CraftWhy.Hit => "Hit, going home", CraftWhy.Unseen => "Nobody could see it", CraftWhy.BugsGone => "Bugs gone", CraftWhy.OursThere => "Ours were there",
        CraftWhy.RocketBug => "Rocket bug", CraftWhy.StripCut => "Strip cut", CraftWhy.StripBusy => "Waiting to land", CraftWhy.NoStrip => "No strip", CraftWhy.NoWayIn => "Too near the edge", CraftWhy.SetDown => "Hit, setting down",
        CraftWhy.StripShort => StripIsShort, CraftWhy.StripShut => "Ends blocked", CraftWhy.StripBugs => StripBugs, CraftWhy.StripTaken => "Strip in use", CraftWhy.StripPeople => StripPeopleWords, CraftWhy.NoHands => WaitHands, CraftWhy.NoShells => WaitShells, CraftWhy.NoCoal => WaitCoal,
        CraftWhy.NoRockets => WaitRockets, CraftWhy.NoIron => WaitIron, CraftWhy.OnFire => WaitFire, CraftWhy.NoLoad => "No load", CraftWhy.NoLine => "Couldn't line up", /* v0310-strike */ CraftWhy.Reload => "Reloading", CraftWhy.SquadGone => "Squad gone" /* v0310-cover */, _ => ""
    };

    // ---- The men aboard. Where 7, Within the aircraft's Number, Port his seat, Riding; Carrier and his squad's Truck stay -1: an aircraft is nobody's body. Riding and Within keep the other rules off him.

    /// <summary>Man i is aboard from now on, in this seat. Who may come, and how many, the caller has asked. False: he can't (dead, gone, held, on a truck or inside something).</summary>
    private bool BoardCraft(int i, int k, int seat)
    {
        ref var c = ref _craft[k]; ref var b = ref _b[i]; if (c.Number == 0 || Aloft(c) || b.Side != Side.Humans || b.Act == Act.Dead || b.Gone || b.Riding || b.Within >= 0 || b.Killer != 0 || (uint)b.Group >= (uint)(b.Down || b.Asleep ? _squads.Length : Infantry) /* v0310-lift: anybody of ours who is carried in wounded */) return false;
        if (b.Carries >= 0) Put(i); if (b.Carrier >= 0 && _b[b.Carrier].Carries == i) Put(b.Carrier); /* whoever carries him sets him down inside: two may not move one man */ b.Riding = true; b.Carrier = -1; b.Where = WhereIs.Aircraft; b.Within = c.Number; b.Port = seat; b.InTrench = false; b.Node = -1; b.Climb = 0; b.Up = false; b.Target = b.Threat = -1;
        _squads[b.Group].InCraft = c.Number; return true;
    }

    /// <summary>Man i is out, at x, z on the ground. His squad's posts are still where they were: whoever lets them out gives it its new place.</summary>
    private void AlightCraft(int i, float x, float z)
    {
        ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft) return; OffCraft(ref b); b.VX = b.VZ = 0; b.X = b.LastX = x; b.Z = b.LastZ = z; b.GoX = x; b.GoZ = z; b.SinceMoved = b.Held = 0; if (!b.Down) Do(ref b, Act.Idle);
        if ((uint)b.Group < (uint)Infantry && !AnyAboard(_squads[b.Group], _squads[b.Group].InCraft)) _squads[b.Group].InCraft = 0;
    }

    private static void OffCraft(ref Body b) { b.Riding = false; b.Where = 0; b.Within = -1; b.Port = -1; }
    private bool AnyAboard(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Where == WhereIs.Aircraft && _b[i].Act != Act.Dead) return true; return false; }

    /// <summary>Nobody of it who could walk is still on the ground.</summary>
    private bool AllAboard(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Where != WhereIs.Aircraft) return false; return true; }

    /// <summary>How many living are aboard the aircraft with this Number; down: of them, those who can't walk.</summary>
    private int AboardCraft(int number, out int down)
    {
        var n = 0; down = 0; if (number <= 0) return 0;
        for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != number || b.Act == Act.Dead) continue; n++; if (b.Down || b.Asleep) down++; } return n;
    }

    /// <summary>A man aboard, each tick (body threads; he writes only himself, and no aircraft moves meanwhile): he is where it is. It is gone: he stands on the ground under it.</summary>
    private void FliesAlong(ref Body b)
    {
        var k = CraftAt(b.Within); if (k < 0) { OffCraft(ref b); return; } ref readonly var c = ref _craft[k]; if (TripRides(ref b, c)) return; /* v0310-lift: in, out, in their seats and on the ropes */ float n = MathF.Sin(c.Yaw), s = MathF.Cos(c.Yaw); var seat = Math.Max(0, b.Port); var f = 2.4f - seat / 2 * 0.9f; var r = seat % 2 == 0 ? 0.9f : -0.9f; // two rows, as RidesAlong lays its benches
        b.X = b.LastX = c.X + n * f - s * r; b.Z = b.LastZ = c.Z + s * f + n * r; b.VX = (c.X - c.WasX) / Dt; b.VZ = (c.Z - c.WasZ) / Dt; b.Yaw = b.AimYaw = c.Yaw; b.Press = 0; b.Up = false; b.SinceMoved = b.Held = 0; b.Job = BodyJob.Riding; if (!b.Down) Do(ref b, Act.Ride);
    }

    /// <summary>The height of his feet: its floor, above sea level (table threads).</summary>
    private float FootAboard(in Body b) { var k = CraftAt(b.Within); return k < 0 ? _g.Drawn(b.X, b.Z) : _craft[k].Y - CraftKindOf(_craft[k]).Tall / 2; }

    // ---- To the view, and orders

    partial void CraftOut(Span<CraftView> into, ref int n)
    {
        for (var k = 0; k < _craft.Length && n < into.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || BugEyes && !WatchedAt(c.X, c.Z) && !CraftKnown(k) /* v0.3.10 (v0310-rocket-bug) */) continue; var wounded = 0; if (c.Medics > 0 && !BugEyes) AboardCraft(c.Number, out wounded); var health = Math.Clamp(c.Hp / MathF.Max(1, CraftKindOf(c).Health), 0, 1);
            into[n++] = new CraftView(c.Number, c.Kind, c.WasX, c.WasY, c.WasZ, c.X, c.Y, c.Z, c.Speed, c.Yaw, c.Nose, c.Roll, c.Doing, health, c.EnginesOut, c.Wheels, c.Doors, c.Firing, GunYaw: c.GunYaw, GunPitch: c.GunPitch, Packed: BugEyes ? (ushort)0 : CratesPacked(c.Number) /* v0310-picture */);
            if (!BugEyes) into[n - 1] = into[n - 1] with { Load = c.Load, Boxes = c.Boxes, Medics = c.Medics - 1, Wounded = wounded, Task = c.Task, TaskX = c.TaskX, TaskZ = c.TaskZ, TaskToX = c.TaskToX, TaskToZ = c.TaskToZ, TaskReach = c.TaskReach, TaskGroup = c.TaskSquad1 - 1, Call = c.Call, Ropes = c.Ropes, Why = c.Wait != CraftWhy.None ? c.Wait : c.Why }; /* issue 102: the bugs are told nothing of what it carries or was told */
            if (!BugEyes) MedicShown(k, ref into[n - 1]); // v0310-medics-lifter
            if (!BugEyes) CoverShown(k, ref into[n - 1]); // v0310-cover
            if (!BugEyes) into[n - 1] = into[n - 1] with { Crates = LiftCrates(c.Number, out var hook, out var lying), Hook = hook, Wounded = Math.Max(wounded, lying), Rounds = (ushort)Math.Clamp(c.Rounds, 0, ushort.MaxValue), Rockets = (byte)Math.Clamp(c.Rockets, 0, 255), Passes = c.Load == CraftLoad.Crew ? (byte)0 : c.Passes, Belts = c.Belts /* v0310-hand */ }; // v0310-lift
        }
    }

    partial void CraftDoOrder(in Told o)
    {
        if (!CraftDoes(o)) return; if (o.What == (int)CraftJob.KeepUp) { CraftKeepUp(StripAt(o.Group), o); return; } if (o.What == (int)CraftJob.ComeHome) CoverStops(CraftAt(o.Group)); // v0310-cover: its circle is over, on the ground too
        var k = CraftAt(o.Group); switch ((CraftJob)o.What)
        {
            case CraftJob.ComeHome: if (StrikeCalledOff(k) /* v0310-strike */) break; if (LeavesToKeep(_craft[k])) StaysHere(k, CraftWhy.Told); /* v0310-asks: still on the ground, on its way out to be kept up */ else if (!KeptCalledOff(k) /* on its run */) HomeCraft(k, CraftWhy.Told); break;
            case CraftJob.FixLoad: CraftFixLoad(k, o); break;
            case CraftJob.MoveCircle: CraftMoveCircle(k, o); break;
            case CraftJob.MoveRoute: CraftMoveRoute(k, o); break;
            case CraftJob.MedicsOut: CraftMedicsOut(k); break;
        }
        if (o.What == (int)CraftJob.ComeHome) LiftStops(k); // v0310-lift: a lifter that stands, or waits in its bay for its route
    }

    // ---- Hooks for the tracks that come after, each implemented once, in that track's own file (empty until then).
    /// <summary>v0310-down: it was hit in the air and still flies.</summary>
    partial void CraftHurt(int k);
    /// <summary>v0310-down: it can fly no more. took: the track has it now (Doing Falling or Burning; StepDown moves it and frees the slot).</summary>
    partial void CraftLost(int k, ref bool took);
    /// <summary>v0310-hangar: it stands again after landing (Doing Landed): where to now?</summary>
    partial void CraftCame(int k);
    /// <summary>v0310-hangar: may it come down on this strip now (who goes first, bugs or men on it)?</summary>
    partial void CraftMayLand(int k, int strip, ref bool may);
    /// <summary>v0310-hangar: where one that comes straight down lands at home, and whether that spot is free.</summary>
    partial void CraftPad(int k, ref float x, ref float z, ref bool free);
    /// <summary>v0310-hangar: the load the player fixed (o.Dir).</summary>
    partial void CraftFixLoad(int k, in Told o);
    /// <summary>v0310-asks: how many Sparrows this strip keeps up (o.Dir).</summary>
    partial void CraftKeepUp(int strip, in Told o);
    /// <summary>v0310-cover: the circle is moved to o.X, o.Z.</summary>
    partial void CraftMoveCircle(int k, in Told o);
    /// <summary>v0310-lift: the two ends of its route are moved.</summary>
    partial void CraftMoveRoute(int k, in Told o);
    /// <summary>v0310-medics-lifter: the Medic team gets out.</summary>
    partial void CraftMedicsOut(int k);
}
