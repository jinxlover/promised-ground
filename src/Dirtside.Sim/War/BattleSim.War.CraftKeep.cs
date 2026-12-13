using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>An aircraft kept up (v0310-asks), by its place in the list of aircraft. All of it nought: it isn't. Strip: the Number of the strip it is kept up for (0 none). Raid: it left the ground because of Bomber bugs. Up: it
/// has been in the air for it, since the battle second Since. Coal: what is left of the coal it took along for it. Again: the battle second from which it may be told again, after it couldn't leave. Told: the player
/// called it home while it ran to take off; it turns round as soon as it flies.</summary>
internal struct KeptSlot { public int Strip; public bool Raid, Up; public float Coal, Since, Again; public bool Told; }

// v0.3.10 (v0310-asks, issue 84; docs/v0310/20-aircraft-plan.md 5.1 and 5.3): aircraft that circle over the ship.
// - Keep up (CraftDo, craft.keepMost at most for each strip): so many Sparrows circle over the ship with what they carry, craft.keepFor seconds each. The next goes up before the one before comes down. Each takes the coal for
//   its whole time along (craft.keepCoal a minute), out of its hangar's store; what it didn't burn goes back there when it stands in its bay again.
// - They attack nothing: no line, no circle, no bug is looked at here. The player's own next line takes one of them (CanFly in CraftStrike.cs); after it, it goes home and the next one goes up.
// - Bomber bugs near a strip: every aircraft of it that is ready, of any kind, leaves the ground by itself, circles over the ship and fires at nothing. It comes down when they have been gone for craft.raidCalm seconds, or when
//   the coal of its flight is used up (craft.hold). A supply route's lifter goes too; its route waits for it.
// - Never into a known Rocket bug's ring: while one reaches the circle nobody goes up, and whoever is kept up comes down.
// CraftSlot.Task is KeptUp for all of them; whoever gives one another Task has it. One thread (StepWar). Nothing is made.
public sealed partial class BattleSim
{
    private readonly KeptSlot[] _kept = new KeptSlot[MostCraft];
    /// <summary>The battle second Bomber bugs were last seen near one of our strips.</summary>
    private float _raidAt;

    private int KeepMost => Math.Clamp(_d.Craft.KeepMost, 1, 8);
    /// <summary>It is on its way out of its bay only to be kept up, so a line of the player's may have it (CanFly).</summary>
    private static bool LeavesToKeep(in CraftSlot c) => c.Task == CraftTask.KeptUp && GoesOut(c.Goes);

    /// <summary>CraftDo, keep up: how many Sparrows this strip keeps in the air (o.Dir). More than craft.keepMost: refused, as the gate lets any number up to 8 through.</summary>
    partial void CraftKeepUp(int strip, in Told o)
    {
        if ((uint)strip >= (uint)_strips.Length || _strips[strip].Number == 0 || o.Dir > KeepMost) return; ref var t = ref _strips[strip]; t.KeepUp = o.Dir; var have = 0;
        for (var k = 0; k < _kept.Length; k++) { ref var v = ref _kept[k]; if (v.Strip != t.Number) continue; if (_craft[k].Task == CraftTask.KeptUp) have++; else { v.Strip = 0; v.Raid = v.Up = false; } } // a line has that one since the last tick, or it goes home: it is left alone
        for (var up = 0; up < 2; up++) for (var k = 0; k < _kept.Length && have > o.Dir; k++) // fewer: those still on the ground first. One that rolls can't stop: it is called home from the air (KeepStep)
        {
            if (_kept[k].Strip != t.Number || Aloft(_craft[k]) != (up == 1) || _craft[k].Doing == CraftDoing.Rolling) continue; if (up == 1) HomeCraft(k, CraftWhy.Told); else StaysHere(k, CraftWhy.Told); _kept[k].Strip = 0; _kept[k].Up = false; _kept[k].Again = 0; have--;
        }
        if (o.Dir == 0) for (var k = 0; k < _craft.Length; k++) if (_craft[k].Strip == t.Number && _craft[k].Why == CraftWhy.NoCoal && !Aloft(_craft[k])) _craft[k].Why = CraftWhy.None; // it waits for none any more
    }

    /// <summary>It was told to leave, and can't: it isn't kept up. It is told again in a while.</summary>
    partial void KeptStays(int k, CraftWhy why) { ref var v = ref _kept[k]; if (v.Strip == 0 && !v.Raid) return; v.Strip = 0; v.Raid = v.Up = false; v.Again = _tick * Dt + _d.Craft.Before; }

    /// <summary>CraftDo, come home: one kept up that runs to take off can't stop. Nobody has it from now on, so the next one may go up, and StepKept turns it home when it flies. False: it doesn't run, or isn't kept up.</summary>
    private bool KeptCalledOff(int k)
    {
        ref var c = ref _craft[k]; if (c.Doing != CraftDoing.Rolling || c.Task != CraftTask.KeptUp) return false; ref var v = ref _kept[k]; v.Strip = 0; v.Raid = v.Up = false; v.Told = true; NoTask(ref c); return true;
    }

    private void StepKept()
    {
        var now = _tick * Dt; for (var k = 0; k < _kept.Length; k++)
        {
            ref var v = ref _kept[k]; if (v.Strip == 0 && !v.Raid && !v.Told && v.Coal <= 0) continue; ref var c = ref _craft[k]; if (c.Number == 0 || Downed(c.Doing)) { v = default; continue; }
            if (v.Told) { if (c.Doing == CraftDoing.Rolling) continue; v.Told = false; HomeCraft(k, CraftWhy.Told); } // called home on its run: it flies now
            if (v.Strip == 0 && !v.Raid) { if ((_tick + k) % ISimView.TicksPerSecond == 0) CoalBack(k, ref v); continue; } if (c.Task != CraftTask.KeptUp || Aloft(c) && c.Home) { v.Strip = 0; v.Raid = v.Up = false; continue; } // a line has it, or it goes home
            if (!Aloft(c)) continue; if (!v.Up) { v.Up = true; v.Since = now; } v.Coal = MathF.Max(0, v.Coal - MathF.Max(0, _d.Craft.KeepCoal) / 60 * Dt); if (NeedsRun(CraftKindOf(c)) || c.Aim is not (CraftAim.Go or CraftAim.Hover)) continue;
            var ship = _w!.Ship; if (Dist(c.X, c.Z, ship.X, ship.Z) < KeptRound(CraftKindOf(c)) * 2) CircleCraft(k, ship.X, ship.Z); // those on fans would all hang over one spot
        }
        if (_tick % 10 == 5) RaidStep(now); if (_tick % ISimView.TicksPerSecond == 17) for (var s = 0; s < _strips.Length; s++) if (_strips[s].Number != 0) KeepStep(s, now); if (_tick % ISimView.TicksPerSecond == 18) KeepEnds(now);
    }
    /// <summary>How wide it circles there (CircleCraft's own).</summary>
    private static float KeptRound(BattleData.AircraftData a) => MathF.Max(30, TurnOf(a) * 1.3f);
    /// <summary>A known Rocket bug reaches the circle over the ship.</summary>
    private bool KeptRing() => RingAt(_w!.Ship.X, _w.Ship.Z, KeptRound(_d.Aircraft[(int)CraftKind.Sparrow])) >= 0;

    /// <summary>It stands in its bay again: the coal it took along and didn't burn goes back into that store, as far as there is room; the rest waits aboard.</summary>
    private void CoalBack(int k, ref KeptSlot v)
    {
        ref readonly var c = ref _craft[k]; if (HangarAt(c.Hangar) is not (var h and >= 0) || !InBay(c, _hangars[h]) || HangarOf(h) is not { Stands: true } s) return; var all = (int)v.Coal; if (all <= 0) { v.Coal = 0; return; } /* under one: burnt */ var put = Math.Min(all, HangarRoom(Good.Coal) - s.Has[(int)Good.Coal]); if (put <= 0) return; GoodsMove(s, (0, put, 0, 0), -1); s.Version++; v.Coal -= put;
    }

    private static void KeptTask(ref CraftSlot c, float x, float z, float round) { c.Task = CraftTask.KeptUp; c.TaskX = c.TaskToX = x; c.TaskZ = c.TaskToZ = z; c.TaskReach = round; }

    /// <summary>Once a second, for one strip: one goes up while there are too few, or when the time of one that is up will be over before the next could be off the ground; with the next one up, the oldest goes home.</summary>
    private void KeepStep(int s, float now)
    {
        ref readonly var t = ref _strips[s]; var want = Math.Min(t.KeepUp, KeepMost); var up = 0; var oldest = -1; for (var k = 0; k < _kept.Length; k++) if (_kept[k].Strip == t.Number && _kept[k].Up) { up++; if (oldest < 0 || _kept[k].Since < _kept[oldest].Since) oldest = k; }
        if (up > want) HomeCraft(oldest, CraftWhy.None); if (want == 0 || StripWhy(s) != CraftWhy.None || KeptRing()) return;
        var best = -1; var poor = -1; float soonest = float.MaxValue, later = float.MaxValue; for (var k = 0; k < _craft.Length; k++) // the soonest of those whose own hangar has the coal
        {
            if (_craft[k].Strip != t.Number || !MayKeep(k, now) || HangarOf(HangarAt(_craft[k].Hangar)) is not { } at) continue; var leaves = LeavesIn(k); if (ShortOf(at, (0, KeepNeeds(_kept[k]), 0, 0)) != BayWait.None) { if (leaves < later) { later = leaves; poor = k; } continue; }
            if (_craft[k].Why == CraftWhy.NoCoal) _craft[k].Why = CraftWhy.None; if (leaves < soonest) { soonest = leaves; best = k; }
        }
        if (best < 0) { best = poor; soonest = later; } if (best < 0) return;
        var have = 0; for (var k = 0; k < _kept.Length; k++) { ref readonly var v = ref _kept[k]; if (v.Strip == t.Number && (!v.Up || KeptLeft(v, now) > soonest)) have++; } if (have >= want || HangarOf(HangarAt(_craft[best].Hangar)) is not { } store) return;
        ref var c = ref _craft[best]; ref var w = ref _kept[best]; var need = KeepNeeds(w); if (best == poor) { c.Why = CraftWhy.NoCoal; return; } // none of them has it
        var ship = _w!.Ship; if (!SendsOut(best, ship.X, ship.Z, false)) { w.Again = now + _d.Craft.Before; return; } GoodsMove(store, (0, need, 0, 0), 1); store.Version++; w.Coal += need; w.Strip = t.Number; w.Raid = w.Up = false; KeptTask(ref c, ship.X, ship.Z, KeptRound(CraftKindOf(c)));
    }
    /// <summary>The coal it takes along for its whole time up there, less what it has left of the last one. Never more than half of what a full store holds.</summary>
    private int KeepNeeds(in KeptSlot v) => Math.Max(0, Math.Min((int)MathF.Ceiling(_d.Craft.KeepCoal * _d.Craft.KeepFor / 60 - v.Coal), Math.Max(1, HangarRoom(Good.Coal) / 2)));
    /// <summary>Sparrow k is ready in its bay or beside its strip, with something hung or its cannon full, and nobody wants it.</summary>
    private bool MayKeep(int k, float now)
    {
        ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Kind != CraftKind.Sparrow || !c.Coal || now < _kept[k].Again || !AtHand(k, out var b) || !HasOn(c, CraftLoad.Crew) || c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome || HangarOf(b / 2) is not { Stands: true, Doomed: false, Alight: <= 0 }) return false;
        return c.Goes == CraftGoes.Beside || InBay(c, _hangars[b / 2]) && _bays[b].State == BayState.Ready && _bays[b].Want == CraftLoad.Crew;
    }

    /// <summary>How long one that is up stays there yet (s): its time, or until the coal it took along is burnt.</summary>
    private float KeptLeft(in KeptSlot v, float now) => MathF.Min(_d.Craft.KeepFor - (now - v.Since), _d.Craft.KeepCoal > 0 ? v.Coal * 60 / _d.Craft.KeepCoal : float.MaxValue);

    /// <summary>Once a second: whose time is over goes home, and whoever is up for a strip that is gone; with a Rocket bug's ring over the ship everybody, those too that only left because of Bomber bugs (RaidStep ends those else).</summary>
    private void KeepEnds(float now)
    {
        var ring = false; var asked = false; for (var k = 0; k < _kept.Length; k++)
        {
            ref readonly var v = ref _kept[k]; if (v.Strip == 0 && !v.Raid || !v.Up || !Aloft(_craft[k])) continue; if (!asked) { asked = true; ring = KeptRing(); } if (ring) HomeCraft(k, CraftWhy.RocketBug); else if (v.Strip != 0 && (KeptLeft(v, now) <= 0 || StripAt(v.Strip) < 0)) HomeCraft(k, CraftWhy.None);
        }
    }

    // ---- Bomber bugs come

    /// <summary>Twice a second: our side sees Bomber bugs near a strip: what is ready there leaves. They are gone: it comes down again.</summary>
    private void RaidStep(float now)
    {
        var any = false; for (var k = 0; k < _craft.Length && !any; k++) any = _craft[k].Number != 0; if (!any) return;
        for (var s = 0; s < _strips.Length; s++) { ref readonly var t = ref _strips[s]; if (t.Number == 0 || !BombersNear(t.X, t.Z)) continue; _raidAt = now; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Strip == t.Number) RaidLeaves(k); }
        for (var k = 0; k < _kept.Length; k++) { ref readonly var v = ref _kept[k]; if (v.Raid && v.Up && Aloft(_craft[k]) && (now - _raidAt > _d.Craft.RaidCalm || now - v.Since > _d.Craft.Hold || IsLifter(_craft[k]) && LifterWanted())) HomeCraft(k, CraftWhy.None); } // on its way home it can be given a trip (FreeLifter)
        if (now - _raidAt > _d.Craft.RaidCalm) for (var k = 0; k < _kept.Length; k++) if (_kept[k].Raid && !Aloft(_craft[k]) && _craft[k].Doing != CraftDoing.Rolling) { StaysHere(k, CraftWhy.None); _kept[k].Again = 0; } // they are gone before it was off the ground: back into its bay. One that rolls can't stop
    }
    /// <summary>The player told somebody to be fetched, and no lifter has that trip yet.</summary>
    private bool LifterWanted() { for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0 && _trips[t].Kind == TripKind.Fetch && _trips[t].Craft == 0 && !_trips[t].Ends) return true; return false; }

    /// <summary>Aircraft k leaves the ground to be out of the way, if it is ready and has nothing to do. Also asked for the one that waits beside the strip (BesideTurn), so that it doesn't go back in first. False: it stays.</summary>
    private bool RaidLeaves(int k)
    {
        ref var c = ref _craft[k]; var now = _tick * Dt; ref var v = ref _kept[k]; if (Aloft(c) || c.Hp <= 0 || !c.Coal || now < v.Again || _strike[k].Call != 0 || _cover[k].On || BayOf(k) is not (var b and >= 0) || HangarOf(b / 2) is null || KeptRing()) return false;
        if (c.Goes != CraftGoes.Beside && (!InBay(c, _hangars[b / 2]) || _bays[b].Job != BayJob.None || _bays[b].State is not (BayState.Ready or BayState.Waiting))) return false; var trip = TripOfCraft(c.Number);
        if (trip >= 0 ? _trips[trip].Kind != TripKind.Route || _trips[trip].Stage != TripStage.Waits || _onceTrip[trip] == _trips[trip].Number : c.Task != CraftTask.None) return false; if (NeedsRun(CraftKindOf(c)) && (StripAt(c.Strip) is not (var s and >= 0) || StripWhy(s) != CraftWhy.None || LeavesIn(k) == float.MaxValue)) return false;
        if (c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome) return false; if (trip >= 0) RouteLetsGo(trip); var ship = _w!.Ship; if (!SendsOut(k, ship.X, ship.Z, false)) { v.Again = now + _d.Craft.Before; return false; }
        v.Strip = 0; v.Raid = true; v.Up = false; KeptTask(ref c, ship.X, ship.Z, KeptRound(CraftKindOf(c))); return true;
    }
}
