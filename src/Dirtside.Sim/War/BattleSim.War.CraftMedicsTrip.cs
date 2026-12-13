using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-medics-lifter, issue 83; docs/v0310/20-aircraft-plan.md 5.7): one flight of the medics' Lifter Mach 1 for wounded. A trip of its own kind (TripKind.Medics) in lift's list, with lift's stages:
// - Comes, Lands: to the wounded (FromX, FromZ). It only ever lands. A bug that ours see within medicLift.clear, our own fire there, or no room: it waits high for lifting.wait seconds, then goes home and leaves the place alone for a
//   while (Bans). A Rocket bug that fires at it on the way out: home at once.
// - Boards: it stands open, medicLift.doors seconds at most. The team gets out, binds and carries them up the ramp, and comes in again. Bugs come (leaveBugs within leaveNear), or it is hurt: the team is called in, and after
//   medicLift.waits seconds it goes with whoever is aboard. Who isn't is a Medic team on foot there, and is fetched as the wounded are.
// - Brings, Unloads: to the nearest hospital with beds for all of them, within medicLift.door of it, else to the ship's bay (Ward). There the team carries them in and gets back aboard.
// - Back: it goes home, or has set down hurt, with wounded aboard: they are carried in from where it stands if a bed is near; else its crew patch it up first, and it goes on.
// With nobody left of the team it takes whoever is aboard to the ship, where the labourers bring them in, and is an ordinary Lifter Mach 1 again.
// One thread (StepMedicLifts). Nothing is made.
public sealed partial class BattleSim
{
    private static void MedTask(ref CraftSlot c, in TripSlot p) { var to = p.Stage >= TripStage.Brings; c.Task = CraftTask.Wounded; c.TaskX = p.FromX; c.TaskZ = p.FromZ; c.TaskToX = to ? p.ToX : p.FromX; c.TaskToZ = to ? p.ToZ : p.FromZ; c.TaskReach = 0; c.TaskSquad1 = 0; c.Ropes = false; }
    private static void RescueGoes(ref TripSlot p, ref CraftSlot c, TripStage stage, float now) { TripGoes(ref p, stage, now); p.Runs = 0; p.Placed = p.Calls = false; p.CallsAt = p.OpAt = 0; p.Turns = CraftWhy.None; MedTask(ref c, p); }

    private void RescueStep(int t, float now)
    {
        ref var p = ref _trips[t]; var k = CraftAt(p.Craft); if (k < 0 || !IsLifter(_craft[k])) { LetsGoOf(p.Number); p = default; return; } // lost: whoever lies there calls again at once
        ref var c = ref _craft[k]; var second = (_tick + t) % ISimView.TicksPerSecond == 0; if (second) BindsAboard(c); if (c.Home && p.Stage != TripStage.Back) { RescueTurns(t, k, now); return; } if (c.Task == CraftTask.None) MedTask(ref c, p); var team = p.Team1 - 1;
        switch (p.Stage)
        {
            case TripStage.Comes or TripStage.Lands:
                if (!Aloft(c))
                {
                    if (p.Stage == TripStage.Lands) { RescueGoes(ref p, ref c, TripStage.Boards, now); return; } if (p.Ends || !GoesOut(c.Goes) /* it couldn't leave after all */ || second && (team < 0 || _team[team].Off || NobodyThere(p))) RescueOver(t, k, CraftWhy.None, now); return;
                }
                if (c.Breaks > 0) { Bans(p.FromX, p.FromZ, CraftWhy.RocketNearThem); HomeCraft(k, CraftWhy.RocketBug); return; } if (c.Aim == CraftAim.Land) return; if (!LifterFit(c)) { HomeCraft(k, CraftWhy.Hit); return; } if (second && (team < 0 || _team[team].Off || NobodyThere(p))) { RescueOver(t, k, CraftWhy.None, now); return; }
                if (p.Stage == TripStage.Comes) { if (Dist(c.X, c.Z, p.FromX, p.FromZ) < _d.Lifting.Over) TripGoes(ref p, TripStage.Lands, now); return; } if ((_tick + t) % LandLook == 0) OverThem(t, k); return;
            case TripStage.Boards: Loads(t, k, now); return;
            case TripStage.Brings:
            {
                if (!Aloft(c)) { if (LifterFit(c)) SendCraft(k, p.ToX, p.ToZ); return; } if (c.Aim == CraftAim.Land) return; if (second && !BedHere(p)) { if (BedFor(t, k)) SendCraft(k, p.ToX, p.ToZ); MedTask(ref c, p); } // full or fallen meanwhile
                if (Dist(c.X, c.Z, p.ToX, p.ToZ) > _d.Lifting.Over || (_tick + t) % LandLook != 0) return; var (x, z) = BedDoor(p); var yaw = 0f; if (MayLand(ref p, k, x, z, false, t, ref p.ToX, ref p.ToZ, ref yaw)) { LandCraft(k, p.ToX, p.ToZ, p.ToX, p.ToZ); RescueGoes(ref p, ref c, TripStage.Unloads, now); return; }
                MedTask(ref c, p); if (p.Held <= _d.Lifting.Wait) return; var kept = c.Wait == CraftWhy.None ? CraftWhy.NoRoom : c.Wait; Bans(p.ToX, p.ToZ, kept); if (p.Ward > 0 && BedFor(t, k)) { p.Held = 0; SendCraft(k, p.ToX, p.ToZ); } else HomeCraft(k, kept); return; // another bed, or they are carried in from its hangar
            }
            case TripStage.Unloads: PutsThem(t, k, now); return;
            case TripStage.Back: BackWithThem(t, k, now, second); return;
            default: RescueOver(t, k, CraftWhy.None, now); return;
        }
    }

    /// <summary>None of its wounded lies there any more, and nobody of its team was left there.</summary>
    private bool NobodyThere(in TripSlot p) => StillOut(p.Number) == 0 && !(p.Team1 > 0 && _team[p.Team1 - 1].Left && TeamAshore(p.Team1 - 1, p.FromX, p.FromZ, _d.MedicLift.Group * 2) > 0);

    /// <summary>Over the wounded: may it come down? Its own limits first (no bug that ours see near them), then those every lifter has (MayLand).</summary>
    private void OverThem(int t, int k)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; var kept = RingAt(p.FromX, p.FromZ) >= 0 ? CraftWhy.RocketNearThem : SeenNear(p.FromX, p.FromZ, _d.MedicLift.Clear) ? CraftWhy.BugsNearThem : FireOver(p.FromX, p.FromZ) ? CraftWhy.OurFireThere : CraftWhy.None; var yaw = 0f;
        if (kept != CraftWhy.None) { p.Held += LandLook * Dt; c.Wait = kept; High(k, p.FromX, p.FromZ); } else if (MayLand(ref p, k, p.X, p.Z, false, t, ref p.FromX, ref p.FromZ, ref yaw)) { LandCraft(k, p.FromX, p.FromZ, p.FromX, p.FromZ); MedTask(ref c, p); return; } else kept = c.Wait == CraftWhy.None ? CraftWhy.NoRoom : c.Wait;
        MedTask(ref c, p); if (p.Held <= _d.Lifting.Wait && kept != CraftWhy.RocketNearThem) return; Bans(p.FromX, p.FromZ, kept); HomeCraft(k, kept);
    }

    /// <summary>It has turned for home: hit, a Rocket bug, called, no place. With wounded aboard a hit or a Rocket bug doesn't stop it on its way to their beds, unless home is nearer or it must set down.</summary>
    private void RescueTurns(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; var why = c.Why; AboardCraft(c.Number, out var down); LetsGoOf(p.Number); if (why == CraftWhy.Told && !p.Ends) { p.Ends = true; Bans(p.FromX, p.FromZ, why); }
        if (down > 0 && p.Stage == TripStage.Brings && c.Aim != CraftAim.Land && why is CraftWhy.Hit or CraftWhy.RocketBug) { var home = HomeOf(c); if (why == CraftWhy.RocketBug && BedFor(t, k) || Dist(c.X, c.Z, p.ToX, p.ToZ) <= Dist(c.X, c.Z, home.X, home.Y)) { Sets(k, p.ToX, p.ToZ); MedTask(ref c, p); return; } }
        RescueGoes(ref p, ref c, TripStage.Back, now); if (down == 0) NoTask(ref c);
    }

    /// <summary>Home, or down in the field. Nobody lies in it: the trip is over, and the hangar draws it in.</summary>
    private void BackWithThem(int t, int k, float now, bool second)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; AboardCraft(c.Number, out var down); if (down == 0) { NoTask(ref c); p = default; return; } if (Aloft(c) || !second) return; p.ToX = c.X; p.ToZ = c.Z;
        if (BedAway(c.X, c.Z) > (TeamHands(p, c) > 0 ? _d.MedicLift.BedFar : _d.Lifting.DragFrom)) { if (!LifterFit(c)) return; /* its crew patch it up first (FieldMends) */ if (BedFor(t, k) && Sets(k, p.ToX, p.ToZ)) { RescueGoes(ref p, ref c, TripStage.Brings, now); return; } p.ToX = c.X; p.ToZ = c.Z; }
        var (sx, sz) = CareDoor(ShipBay); p.Ward = TeamHands(p, c) > 0 && WardFor(-1, c.X, c.Z) is { } s && DoorOf(s) is var (wx, wz) && (_w!.Ship.Ruin || Dist(wx, wz, c.X, c.Z) < Dist(sx, sz, c.X, c.Z)) ? s.Number : 0; RescueGoes(ref p, ref c, TripStage.Unloads, now);
    }

    /// <summary>The flight is over: to the next group if there is one it can fetch, else home. One on its way out of the hangar goes back in; one before its own hangar is drawn in.</summary>
    private void RescueOver(int t, int k, CraftWhy why, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; LetsGoOf(p.Number); var ends = p.Ends; p = default; NoTask(ref c); if (GoesOut(c.Goes)) { StaysHere(k, ends ? CraftWhy.Told : CraftWhy.None); return; } if (AtHomeBay(c)) return;
        if (!ends && !c.Home && LifterFit(c) && SeeksWounded(k, now)) return; if (!Aloft(c) && HangarAt(c.Hangar) is var h and >= 0 && Dist(c.X, c.Z, _hangars[h].X, _hangars[h].Z) < _d.Hangar.Deep + _d.Hangar.Apron) return; LeavesFor(k, ends ? CraftWhy.Told : why);
    }
    /// <summary>The player's Lift comes first: one that flies to the wounded with nobody but its team aboard may turn to that instead (FreeLifter, LifterGoes).</summary>
    private bool MayBreakOff(in TripSlot p) => p.Kind == TripKind.Medics && p.Stage is TripStage.Comes or TripStage.Lands && p.Team1 > 0;
    private void BreaksOff(int t) { ref var p = ref _trips[t]; var k = CraftAt(p.Craft); LetsGoOf(p.Number); p = default; if (k >= 0) NoTask(ref _craft[k]); }
    /// <summary>CraftDo, come home, for one that stands by the wounded or by the beds, or is on its way out: it finishes what it has begun and goes home then. In the air RescueTurns sees it.</summary>
    private void RescueStops(int t) { ref var p = ref _trips[t]; if (p.Ends) return; p.Ends = true; Bans(p.FromX, p.FromZ, CraftWhy.Told); }

    // ---- By the wounded

    private void Loads(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (Aloft(c)) { TripGoes(ref p, TripStage.Lands, now); return; } var d = _d.MedicLift; var team = p.Team1 - 1; TeamSettles(t, k); RackStep(t, k, now); var moving = Settling(c.Number);
        if (!p.Second) // it stands open
        {
            if (!DoorsOpen(ref p, ref c, now)) return; if ((_tick + t) % 10 == 0)
            {
                var why = CountNear(c.X, c.Z, d.LeaveNear, Side.Bugs) >= Math.Max(1, d.LeaveBugs) ? CraftWhy.BugsNearThem : LifterFit(c) ? CraftWhy.None : CraftWhy.Hit; if (p.Calls) { if (why != CraftWhy.None) p.Turns = why; }
                else if (TakesOver(t, k) == 0 || why != CraftWhy.None || team < 0 || p.Ends || _team[team].Off || TeamHands(p, c) == 0 || now - p.Opened > MathF.Max(d.Waits, d.Doors - d.Waits)) { p.Calls = true; p.CallsAt = now; p.Turns = why; CallsIn(t, k); } else CallNow(p.Number);
            }
            if (!p.Calls) { if (team >= 0 && StillOut(p.Number) > 0) TeamOut(ref p, c, team, now); return; } if (team >= 0 && p.Op == RackOp.None && TeamIn(ref p, k, team, now)) return;
            var coming = TeamAshore(team, c.X, c.Z, d.Group * 2); if (coming > 0 && (now - p.CallsAt < d.Waits || p.Turns == CraftWhy.None && now - p.Opened < d.Doors) || p.Op != RackOp.None || moving) return; p.Second = true; p.Runs = StillOut(p.Number); LetsGoOf(p.Number); return;
        }
        if (moving || p.Op != RackOp.None || !DoorsShut(ref c)) return; var turns = p.Turns; LeftBehind(team, c); AboardCraft(c.Number, out var down); if (turns != CraftWhy.None || down == 0 && (p.Runs > 0 || team >= 0 && _team[team].Left)) Bans(p.FromX, p.FromZ, turns == CraftWhy.Hit ? CraftWhy.BugsNearThem : turns); // chased off; or it stood there for nothing: not at once again
        if (down > 0) { var bed = BedFor(t, k); SendCraft(k, bed ? p.ToX : c.X, bed ? p.ToZ : c.Z); RescueGoes(ref p, ref c, TripStage.Brings, now); if (!bed) HomeCraft(k, CraftWhy.NoRoom); return; } // nowhere to land near a bed: to its hangar with them (RescueTurns)
        if (!LifterFit(c)) { SendCraft(k, c.X, c.Z); HomeCraft(k, CraftWhy.Hit); return; } RescueOver(t, k, turns, now);
    }

    /// <summary>The wounded of this trip call now, not only every medics.ask seconds: the team stands beside them.</summary>
    private void CallNow(int trip) { for (var v = 0; v < _medMen.Length && v < _careAsk.Length; v++) if (_medMen[v].Trip == trip) _careAsk[v] = 0; }

    /// <summary>The team is called back in: each lets go of what he does, but for those who have a man nearly at the ramp (lifting.bearerNear).</summary>
    private void CallsIn(int t, int k)
    {
        ref readonly var p = ref _trips[t]; if (p.Team1 == 0) return; var q = _squads[p.Team1 - 1]; var ramp = RampDoor(k); var near = _d.Lifting.BearerNear; for (var i = q.First; i < q.First + q.Count && i < _medicFor.Length; i++)
        {
            if (_b[i].Where == WhereIs.Aircraft || _medicFor[i] is not (var v and >= 0)) continue; var front = _medicJob[i] == MedBack ? _carer[v] : i; if (_medicJob[i] != MedBind && front >= 0 && _b[front].Carries == v && Dist(_b[front].X, _b[front].Z, ramp.X, ramp.Y) < near && (front == i || _b[v].Helper2 == i + 1)) continue; DropCare(i);
        }
    }
    /// <summary>It goes: whoever of the team isn't aboard is a Medic team on foot there, until it is fetched (NextLonely).</summary>
    private void LeftBehind(int team, in CraftSlot c) { if (team >= 0) _team[team].Left = TeamAshore(team, c.X, c.Z, _d.MedicLift.Group * 2) > 0; }

    /// <summary>Once a second, in its seats: each of the team binds one of those aboard who still bleeds. Nobody is healed there.</summary>
    private void BindsAboard(in CraftSlot c)
    {
        if (c.Medics == 0) return; var hands = TeamAboard(c.Medics - 1, c.Number); for (var v = 0; v < FirstBug && hands > 0; v++)
        {
            ref var b = ref _b[v]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || !b.Down || b.Stable || b.Act == Act.Dead) continue; hands--; b.Work += 1; if (b.Work < _d.People.TreatMedic) continue; b.Stable = true; b.Work = 0; b.Marks |= BodyMarks.Bandaged; Tally.Bandaged++;
        }
    }

    // ---- By the beds

    /// <summary>The bed it was sent to is there and free: a hospital's, or the ship's bay, which has room for any.</summary>
    private bool BedHere(in TripSlot p) => p.Ward > 0 ? Find(p.Ward) is { Stands: true, Men: { } men } s && s.Held < men.Length : !_w!.Ship.Ruin;
    private (float X, float Z) BedDoor(in TripSlot p) => p.Ward > 0 && Find(p.Ward) is { } s ? DoorOf(s) : CareDoor(ShipBay);
    /// <summary>Beds of this hospital that nobody is on his way to, on foot or in another lifter.</summary>
    private int BedsFree(Structure s, int trip)
    {
        var n = s.Men!.Length - s.Held; for (var i = 0; i < _medicWard.Length && i < _medicJob.Length; i++) if (_medicJob[i] == MedBear && _medicWard[i] == s.Slot) n--;
        for (var t = 0; t < _trips.Length; t++) if (t != trip && _trips[t].Number != 0 && _trips[t].Kind == TripKind.Medics && _trips[t].Ward == s.Number && _trips[t].Stage is TripStage.Brings or TripStage.Unloads) { AboardCraft(_trips[t].Craft, out var down); n -= down; } return n;
    }

    /// <summary>Where those aboard are taken (Ward, ToX, ToZ): the nearest hospital with a free bed for each of them and room to land by its door, else the ship's bay. With nobody to carry them always the ship's, where the labourers
    /// do. False: no room to land at either.</summary>
    private bool BedFor(int t, int k)
    {
        ref var p = ref _trips[t]; ref readonly var c = ref _craft[k]; AboardCraft(c.Number, out var down); var d = _d.MedicLift; var yaw = 0f; var list = _w!.Buildings; var least = -1f; if (TeamHands(p, c) > 0) for (var tries = 0; tries < 4; tries++) // the nearest first
        {
            Structure? best = null; var bd = float.MaxValue; for (var n = 0; n < list.Count; n++)
            {
                var s = list[n]; if (s.Side != Side.Humans || !s.Stands || s.Men is null || KindOf(s).Does != Purpose.Hospital || BedsFree(s, t) < Math.Max(1, down)) continue; var (x, z) = DoorOf(s); var far = Dist(c.X, c.Z, x, z); if (far <= least || far >= bd || BannedAt(x, z).Until > 0 || RingAt(x, z) >= 0) continue; bd = far; best = s;
            }
            if (best is null) break; least = bd; var (dx, dz) = DoorOf(best); if (!TripPlace(dx, dz, false, t, d.Door, out var px, out var pz, ref yaw, out _)) continue; p.Ward = best.Number; p.ToX = px; p.ToZ = pz; return true;
        }
        if (_w.Ship.Ruin) return false; var (bx, bz) = CareDoor(ShipBay); if (!TripPlace(bx, bz, false, t, MathF.Max(d.Door, _d.Lifting.Reach), out var sx, out var sz, ref yaw, out _)) return false; p.Ward = 0; p.ToX = sx; p.ToZ = sz; return true;
    }

    /// <summary>It stands by the beds. Two of the team to a stretcher, out of its rack, down the ramp and in at the door; then back for the next, and at last aboard. With fewer than two of them the stretchers are rolled down the ramp.</summary>
    private void PutsThem(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (Aloft(c)) { if (c.Aim != CraftAim.Land) RescueGoes(ref p, ref c, TripStage.Brings, now); return; } var d = _d.MedicLift; var team = p.Team1 - 1; TeamSettles(t, k); RackStep(t, k, now); RollsDown(ref p, c, p.Ward == 0 ? Brought : (byte)0); var moving = Settling(c.Number);
        if (!p.Second)
        {
            if (!DoorsOpen(ref p, ref c, now)) return; if (p.OpAt == 0) p.OpAt = now; AboardCraft(c.Number, out var down); var lying = StillOut(p.Number); if ((_tick + t) % 10 == 0)
            {
                if (p.Turns == CraftWhy.None && BugsUpon(c)) { p.Turns = CraftWhy.BugsThere; p.CallsAt = now; } p.Calls = p.Turns != CraftWhy.None || down > 0 || lying == 0; if (!p.Calls) CallNow(p.Number);
            }
            if (p.Op == RackOp.None && p.Calls && team >= 0 && TeamIn(ref p, k, team, now)) { p.OpAt = now; return; } var here = p.Turns == CraftWhy.None && BedHere(p); var hands = TeamHands(p, c); if (!p.Calls && down == 0 && team >= 0) TeamOut(ref p, c, team, now);
            if (p.Op == RackOp.None && !moving && down > 0 && here) { var racked = RackedMan(c.Number); if (hands >= 2 && racked >= 0 ? RackOut(t, k, racked) : now >= p.Way1 && RollsNext(c)) { p.OpAt = now; p.Way1 = now + _d.Lifting.RackEach; return; } }
            var ashore = TeamAshore(team, c.X, c.Z, d.Group * 2); if (p.Op != RackOp.None || moving || !(down == 0 && ashore == 0 && (lying == 0 || hands == 0) || !here && (ashore == 0 || now - MathF.Max(p.CallsAt, p.OpAt) > d.Waits) || now - p.OpAt > d.Stays)) return; p.Second = true; LetsGoOf(p.Number); return;
        }
        if (moving || p.Op != RackOp.None || !DoorsShut(ref c)) return; LeftBehind(team, c); AboardCraft(c.Number, out var left); if (left == 0) { RescueOver(t, k, CraftWhy.None, now); return; }
        Bans(p.ToX, p.ToZ, p.Turns == CraftWhy.None ? CraftWhy.NoRoom : p.Turns); var bed = BedFor(t, k); SendCraft(k, bed ? p.ToX : c.X, bed ? p.ToZ : c.Z); RescueGoes(ref p, ref c, TripStage.Brings, now); if (!bed) HomeCraft(k, CraftWhy.NoRoom); // no bed here after all: to the next
    }
}
