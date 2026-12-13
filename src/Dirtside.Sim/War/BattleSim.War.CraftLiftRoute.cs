using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-lift, issue 82; docs/v0310/20-aircraft-plan.md 5.5): a supply route: ammunition out, wounded back, again and again until the player stops it ("No only when crewed by medics": no lifter goes for wounded unasked,
// and this is the asking).
// - It is one lifter's, which waits in its bay. There are never more routes told than lifters: a click more takes the place of a route that has none now, or is refused. Its lifter lost, the route waits for another, a new one too.
//   "Come home" ends it wherever its lifter is.
// - It flies when the place has less than lifting.routeShare of what two crates hold, or lifting.routeWounded men lie there who need a hospital. With ropes: crates only.
// - The crates are filled in its bay from the colony's stores: what they cost is taken there, and goes back when they come home unused. Lost with the aircraft they are lost.
// - There the crates are rolled out beside the ramp as ammo crates of ours (or lowered on the hook, one by one). The wounded are brought by the medics there, who know the lifter is coming (RampFor, from CareTo in
//   BattleSim.War.Rescue.cs). It stands lifting.ground seconds, longer (bearerTimes) for a man who is nearly there (bearerNear).
// - Wounded aboard go to the ship's bay: it lands beside it, they are rolled out, and medics or else labourers carry them in.
// - A known Rocket bug that reaches the place, or too many bugs there: it stays at home and says so. Hit or chased off it comes home, and flies again after lifting.routeAgain seconds.
// One thread, but TripDrags (the labourer's own). Nothing is made.
public sealed partial class BattleSim
{
    /// <summary>Medic's place to carry to (_medicWard): the ramp of the lifter in place k of the list is LifterRamp - k.</summary>
    private const int LifterRamp = -10;
    /// <summary>TripMan.Way of a wounded man a lifter brought to the ship, until somebody has him.</summary>
    private const byte Brought = 200;

    private string RouteGiven(in Told o)
    {
        if (RouteTo(o.X, o.Z) is var t and >= 0) { _trips[t].Ropes = o.Dir == 1; return ""; } // there is one to that place: only how it gets down changes
        if (!RouteRoom(out var idle)) return LiftRoutes; if (idle >= 0) _trips[idle] = default; /* nothing is aboard one without a lifter */ return NewTrip(TripKind.Route, o.X, o.Z, o.Dir == 1) < 0 ? LiftFull : "";
    }
    /// <summary>The route to that place, -1 none.</summary>
    private int RouteTo(float x, float z) { for (var t = 0; t < _trips.Length; t++) if (_trips[t].Number != 0 && _trips[t].Kind == TripKind.Route && !_trips[t].Ends && Dist(_trips[t].X, _trips[t].Z, x, z) < _d.Lifting.Square * _d.Lifting.RouteSame) return t; return -1; }
    /// <summary>One route more may be told: there is a lifter for it, or a route that has none now gives up its place (idle, the oldest; -1 none has to).</summary>
    private bool RouteRoom(out int idle)
    {
        idle = -1; var n = 0; for (var t = 0; t < _trips.Length; t++) { ref readonly var p = ref _trips[t]; if (p.Number == 0 || p.Kind != TripKind.Route || p.Ends) continue; n++; if (p.Craft == 0 && (idle < 0 || p.Number < _trips[idle].Number)) idle = t; } if (n < Lifters()) { idle = -1; return true; } return idle >= 0;
    }

    /// <summary>CraftDo, move its route (o.ToX, o.ToZ: its far end; its near end is always its own bay). One without a route: nothing.</summary>
    partial void CraftMoveRoute(int k, in Told o)
    {
        if ((uint)k >= (uint)_craft.Length || TripOfCraft(_craft[k].Number) is not (var t and >= 0) || _trips[t].Kind != TripKind.Route || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return; ref var p = ref _trips[t]; float x = o.ToX, z = o.ToZ; if (x == 0 && z == 0) { x = o.X; z = o.Z; }
        var yaw = 0f; if (!TripPlace(x, z, p.Ropes, t, TripReach(p.Ropes), out _, out _, ref yaw, out _)) return; p.X = x; p.Z = z; p.NextAt = 0; if (p.Stage == TripStage.Goes && Aloft(_craft[k]) && !_craft[k].Home && ToPlace(t)) SendCraft(k, p.ToX, p.ToZ); if (_craft[k].Task == CraftTask.Route) TripTask(ref _craft[k], p);
    }

    /// <summary>For the view: the crates aboard the aircraft with this Number, how far down its hook is (m), and how many wounded its route has aboard.</summary>
    private byte LiftCrates(int craft, out float hook, out int wounded)
    {
        hook = wounded = 0; var t = TripOfCraft(craft); if (t >= 0 && _trips[t].Kind == TripKind.Medics) AboardCraft(craft, out wounded); /* v0310-medics-lifter */ if (t < 0 || _trips[t].Kind != TripKind.Route) return 0; hook = _trips[t].Hook; if (_trips[t].Stage >= TripStage.Puts) AboardCraft(craft, out wounded); return (byte)Math.Clamp(_trips[t].Crates, 0, 255);
    }

    /// <summary>What is in its crates goes back to our stores.</summary>
    private void CratesBack(ref TripSlot p, Structure? near)
    {
        var from = near ?? _w!.Ship; Back(Good.Cartridges, p.Cartridges); Back(Good.Shells, p.Shells); Back(Good.Rockets, p.Rockets); p.Crates = p.Cartridges = p.Shells = p.Rockets = 0;
        void Back(Good g, int left) // as PayBack, but what finds no room lies in a pile: nothing is lost
        {
            if (left <= 0) return; _w!.Out[(int)Side.Humans, (int)g] -= left; while (left > 0 && HomeFor(from, g, false) is { } to) { var put = Math.Min(left, RoomFor(to, g)); if (put <= 0) break; to.Has[(int)g] += put; to.Version++; left -= put; } if (left > 0) { var (x, z) = DoorOf(from); SetDown(x, z, g, left); }
        }
    }
    /// <summary>Another trip of the player's has its lifter, which stands in its bay: the route waits for it, or for another.</summary>
    private void RouteLetsGo(int t) { ref var p = ref _trips[t]; if (CraftAt(p.Craft) is var k and >= 0) { CratesBack(ref p, Find(_craft[k].Hangar)); NoTask(ref _craft[k]); } p.Craft = 0; TripGoes(ref p, TripStage.Waits, _tick * Dt); }
    /// <summary>The player stops it. In its bay or on its way out of it: at once. Standing at the place: it shuts its doors and comes home; in the air it comes home first (HomeCraft, if it wasn't on its way).</summary>
    private void RouteStops(int t)
    {
        ref var p = ref _trips[t]; p.Ends = true; var k = CraftAt(p.Craft); if (k >= 0 && Aloft(_craft[k])) return; if (p.Stage == TripStage.Puts) { p.Second = true; return; } if (p.Stage is not (TripStage.Waits or TripStage.Goes)) return;
        if (k >= 0 && p.Crates > 0 && p.Stage == TripStage.Waits && !(HangarAt(_craft[k].Hangar) is var h and >= 0 && InBay(_craft[k], _hangars[h]))) return; // it has crates aboard and isn't in yet: they go back when it is (AtHome)
        RouteLetsGo(t); p = default; if (k >= 0 && GoesOut(_craft[k].Goes)) StaysHere(k, CraftWhy.Told);
    }

    private void RouteStep(int t, float now)
    {
        ref var p = ref _trips[t]; var k = CraftAt(p.Craft); if (p.Craft != 0 && (k < 0 || !IsLifter(_craft[k]))) { p.Craft = p.Crates = p.Cartridges = p.Shells = p.Rockets = 0; k = -1; TripGoes(ref p, TripStage.Waits, now); p.NextAt = now + _d.Lifting.RouteAgain; } // lost, and what it carried
        if (k < 0)
        {
            if ((_tick + t) % 20 != 0) return; if (p.Ends) { p = default; return; } /* with no lifter at all it waits for a new one */ k = FreeLifter(p.X, p.Z, true); if (k < 0) return; p.Craft = _craft[k].Number; p.FromX = _craft[k].X; p.FromZ = _craft[k].Z; TripGoes(ref p, TripStage.Waits, now); TripTask(ref _craft[k], p); return;
        }
        ref var c = ref _craft[k]; if (c.Home && p.Stage != TripStage.Back) { if (c.Why == CraftWhy.Told) p.Ends = true; p.NextAt = now + _d.Lifting.RouteAgain; p.Hook = 0; TripGoes(ref p, TripStage.Back, now); }
        if (p.Ends && p.Stage == TripStage.Waits && !Aloft(c) && p.Crates == 0) { NoTask(ref c); p = default; return; }
        switch (p.Stage)
        {
            case TripStage.Waits: AtHome(t, k, now); return;
            case TripStage.Goes:
                if (!Aloft(c)) { if (!GoesOut(c.Goes)) { p.NextAt = now + _d.Lifting.RouteAgain; NoTask(ref c); TripGoes(ref p, TripStage.Waits, now); } return; } // it couldn't leave after all
                if (Dist(c.X, c.Z, p.ToX, p.ToZ) > _d.Lifting.Over || (_tick + t) % LandLook != 0) return; if (!MayLand(ref p, k, p.X, p.Z, p.Ropes, t, ref p.ToX, ref p.ToZ, ref p.ToYaw)) { TripTask(ref c, p); if (p.Held > _d.Lifting.Wait) HomeCraft(k, c.Wait == CraftWhy.None ? CraftWhy.NoRoom : c.Wait); return; } TripTask(ref c, p);
                if (!p.Ropes) { LandCraft(k, p.ToX, p.ToZ, p.ToX, p.ToZ); TripGoes(ref p, TripStage.Puts, now); } else if (Dist(c.X, c.Z, p.ToX, p.ToZ) < OverIt) { HoverCraft(k, p.ToX, p.ToZ, MathF.Max(3, _d.Lifting.RopeUp)); TripGoes(ref p, TripStage.Ropes, now); } else High(k, p.ToX, p.ToZ); return;
            case TripStage.Puts: Delivers(t, k, now); return;
            case TripStage.Ropes: Lowers(t, k, now); return;
            case TripStage.Brings:
            {
                if (!Aloft(c)) { SendCraft(k, p.ToX, p.ToZ); return; } if (Dist(c.X, c.Z, p.ToX, p.ToZ) > _d.Lifting.Over || (_tick + t) % LandLook != 0) return; var (bx, bz) = CareDoor(ShipBay); var yaw = 0f; if (MayLand(ref p, k, bx, bz, false, t, ref p.ToX, ref p.ToZ, ref yaw)) { LandCraft(k, p.ToX, p.ToZ, p.ToX, p.ToZ); TripGoes(ref p, TripStage.Unloads, now); }
                else if (p.Held > _d.Lifting.Wait) HomeCraft(k, c.Wait == CraftWhy.None ? CraftWhy.NoRoom : c.Wait); return; // it takes them to its hangar then
            }
            case TripStage.Unloads: Unloads(t, k, now); return;
            case TripStage.Back:
                if (Aloft(c)) { if (c.Task == CraftTask.None) TripTask(ref c, p); return; } if (OthersAboard(c.Number) > 0) { TripGoes(ref p, TripStage.Unloads, now); return; }
                NoTask(ref c); TripGoes(ref p, TripStage.Waits, now); return; // the hangar draws it in now (BaysGiven)
            default: TripGoes(ref p, TripStage.Waits, now); return;
        }
    }

    /// <summary>It stands in its bay, or is on its way into it. Once a second: is something wanted there? Then its crates are filled, one after another, and it goes.</summary>
    private void AtHome(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (Aloft(c)) { if (!c.Home) HomeCraft(k, CraftWhy.None); return; } if ((_tick + t) % 20 != 0) return; var h = HangarAt(c.Hangar);
        if (h < 0) { while (p.Crates > 0) { var at = OnField(c, RampEnd - CrateBack, (p.Crates & 1) == 0 ? -CrateAside : CrateAside); CrateDown(ref p, at.X, at.Y, c.Yaw); } RouteLetsGo(t); return; } // its hangar fell: its crates stand beside it, and any other lifter may take the route
        if (!InBay(c, _hangars[h])) { if (c.Goes == CraftGoes.Nowhere) NoTask(ref c); return; } /* the hangar draws it in (BaysGiven) */ if (c.Task == CraftTask.None) { p.FromX = c.X; p.FromZ = c.Z; TripTask(ref c, p); if (p.Crates > 0) CratesBack(ref p, Find(c.Hangar)); } /* what it brought home unused */ if (p.Ends) return;
        c.Wait = CraftWhy.None; if (!c.Coal || !Whole(c) || HangarOf(h) is not { Alight: <= 0 } s || now < p.NextAt) return; var d = _d.Lifting; var most = Math.Max(0, d.Crates); var hurt = !p.Ropes && WoundedThere(p.X, p.Z) >= Math.Max(1, d.RouteWounded); var lacks = most > 0 && PlaceLacks(p.X, p.Z); var carries = hurt && MedicThere(p.X, p.Z); if (!lacks && !carries) { StaysIn(ref p, ref c, hurt ? CraftWhy.NoMedics : CraftWhy.None); return; }
        if (RingAt(p.X, p.Z) >= 0) { StaysIn(ref p, ref c, CraftWhy.RocketBug); return; } if (Inside(new LandMark(new Vector2(p.X, p.Z), new Vector2(0, 1), d.BugsNear * 2, d.BugsNear * 2, 0, MarkShape.Disc), 0, Side.Bugs) >= Math.Max(1, d.Bugs)) { StaysIn(ref p, ref c, CraftWhy.BugsThere); return; }
        if (p.Opened > 0) { if (now - p.Opened < d.CrateTime) return; p.Opened = 0; } // the last one is in
        if (lacks && p.Crates < most) { if (FillCrate(ref p)) { p.Opened = now; return; } if (p.Crates == 0 && !carries) { c.Wait = CraftWhy.NoGoods; return; } }
        if (!ToPlace(t)) { StaysIn(ref p, ref c, CraftWhy.NoRoom); p.NextAt = now + d.RouteAgain; return; } if (!SendsOut(k, p.ToX, p.ToZ, true)) return; TripGoes(ref p, TripStage.Goes, now); TripTask(ref c, p);
    }

    /// <summary>It doesn't fly now, and why: what is in its crates goes back to the stores until it does.</summary>
    private void StaysIn(ref TripSlot p, ref CraftSlot c, CraftWhy why) { c.Wait = why; p.Opened = 0; if (p.Crates > 0) CratesBack(ref p, Find(c.Hangar)); }

    /// <summary>One crate more: filled as an ammunition drop is (war.json calls, the supply row), as far as our stores go. False: they have nothing to put in.</summary>
    private bool FillCrate(ref TripSlot p)
    {
        if (CallRowOf(CallKind.Supply) is not { } r) return false; FormNet(); int cart = Less(Good.Cartridges, r.FillCartridges), shells = Less(Good.Shells, r.FillShells), rockets = RocketsOpen() ? Less(Good.Rockets, r.FillRockets) : 0; if (cart + shells + rockets <= 0 || !Pay(Side.Humans, new Cost(0, 0, 0, 0, Rockets: rockets, Cartridges: cart, Shells: shells))) return false;
        p.Crates++; p.Cartridges += cart; p.Shells += shells; p.Rockets += rockets; return true;
        int Less(Good g, int want) => Math.Clamp(Stored(Side.Humans, g), 0, Math.Clamp(want, 0, CrateRoom(g)));
    }

    /// <summary>The stores within lifting.routeNear of x, z hold less than lifting.routeShare of the cartridges that all its crates bring, and somebody of ours is there to use them.</summary>
    private bool PlaceLacks(float x, float z)
    {
        var near = MathF.Max(10, _d.Lifting.RouteNear); var any = false; for (var k = 0; k < Infantry && !any; k++) { var q = _squads[k]; any = q.Able > 0 && q.InCraft == 0 && Dist(q.X, q.Z, x, z) < near; } if (!any || CallRowOf(CallKind.Supply) is not { } r) return false;
        var has = 0; var list = _w!.Buildings; for (var n = 0; n < list.Count; n++) { var s = list[n]; if (s.Side == Side.Humans && s.Stands && Dist(s.X, s.Z, x, z) < near && KindOf(s).Does is Purpose.Crate or Purpose.Depot or Purpose.Magazine or Purpose.Headquarters) has += s.Has[(int)Good.Cartridges]; }
        return has < r.FillCartridges * Math.Max(1, _d.Lifting.Crates) * Math.Clamp(_d.Lifting.RouteShare, 0, 1);
    }
    /// <summary>Men of ours within lifting.routeNear of x, z who lie there until somebody carries them to a bed.</summary>
    private int WoundedThere(float x, float z) { var n = 0; var near = MathF.Max(10, _d.Lifting.RouteNear); for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Act != Act.Dead && (b.Down || b.Asleep) && WaitsForMedic(b) && !InBay(i) && Dist(b.X, b.Z, x, z) < near) n++; } return n; }

    /// <summary>A medic on his feet is near enough to bring them to the ramp: only medics carry. Without one it would fly there for nothing, again and again.</summary>
    private bool MedicThere(float x, float z) { var near = MathF.Max(10, _d.Lifting.RouteNear) + _d.Medics.Reach; for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Role == Role.Medic && b.Able && !b.Riding && b.Within < 0 && Dist(b.X, b.Z, x, z) < near) return true; } return false; }

    /// <summary>One crate's share of what is aboard is set down at x, z as an ammo crate; nowhere for it: in piles. Nothing is lost.</summary>
    private void CrateDown(ref TripSlot p, float x, float z, float yaw)
    {
        if (p.Crates <= 0) return; int cart = p.Cartridges / p.Crates, shells = p.Shells / p.Crates, rockets = p.Rockets / p.Crates; p.Crates--; p.Cartridges -= cart; p.Shells -= shells; p.Rockets -= rockets;
        if (Room() && SpotFor(x, z, yaw, out var sx, out var sz) && Place(CrateKind, sx, sz, yaw, 1) is { } s) { s.Known = true; s.Takes = 7; s.Has[(int)Good.Cartridges] += cart; s.Has[(int)Good.Shells] += shells; s.Has[(int)Good.Rockets] += rockets; s.Version++; return; }
        SetDown(x, z, Good.Cartridges, cart); SetDown(x, z, Good.Shells, shells); SetDown(x, z, Good.Rockets, rockets);
    }

    /// <summary>It stands at the place with its doors open: crates out, wounded in.</summary>
    private void Delivers(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; var d = _d.Lifting; if (Aloft(c)) { if (c.Aim != CraftAim.Land) TripGoes(ref p, TripStage.Goes, now); return; } var moving = Settling(c.Number);
        if (!p.Second)
        {
            if (!DoorsOpen(ref p, ref c, now)) return; if (p.Crates > 0 && now >= p.Way0) { var at = OnField(c, RampEnd - CrateBack, (p.Crates & 1) == 0 ? -CrateAside : CrateAside); CrateDown(ref p, at.X, at.Y, c.Yaw); p.Way0 = now + MathF.Max(0.2f, d.CrateOut); return; }
            if ((_tick + t) % 10 != 0) return; var stood = now - p.Opened; var full = WoundedRoom(k) <= 0; if (BugsUpon(c)) { p.Second = true; return; } if (stood < d.Ground && (p.Crates > 0 || !full && (stood < d.StandsLeast || WoundedThere(p.X, p.Z) > 0 && MedicThere(p.X, p.Z)))) return; if (!full && stood < d.Ground * d.BearerTimes && BearerNear(k, d.BearerNear)) return; p.Second = true; return;
        }
        if (moving || !DoorsShut(ref c)) return; if (OthersAboard(c.Number) == 0) { p.NextAt = now + d.RouteAgain; LeavesFor(k, CraftWhy.None); TripGoes(ref p, TripStage.Back, now); return; }
        var (x, z) = CareDoor(ShipBay); var yaw = 0f; if (!TripPlace(x, z, false, t, d.Reach, out p.ToX, out p.ToZ, ref yaw, out _)) { p.ToX = x; p.ToZ = z; } SendCraft(k, p.ToX, p.ToZ); TripGoes(ref p, TripStage.Brings, now); TripTask(ref c, p);
    }

    /// <summary>HookAt, HookTop: where the hook hangs when it is up (lifter.vehicle.json, hook); CrateTall: an ammo crate's height (war.json, crate). HookAside, HookHigh: it hangs still enough for the hook: m aside, m too high or
    /// low.</summary>
    private const float HookAt = -6.3f, HookTop = 2.56f, CrateTall = 0.8f, HookAside = 1, HookHigh = 0.5f;
    /// <summary>It hangs over the place: crate after crate goes down on the hook, which is at the open ramp.</summary>
    private void Lowers(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (c.Breaks > 0) return; if (p.Hook <= 0 && p.Crates <= 0) { p.Hook = 0; p.NextAt = now + _d.Lifting.RouteAgain; LeavesFor(k, CraftWhy.None); TripGoes(ref p, TripStage.Back, now); return; }
        if (Dist(c.X, c.Z, p.ToX, p.ToZ) > HookAside || c.Speed > StillPace || MathF.Abs(c.Y - LiftHangs(c)) > HookHigh) { if (p.Hook <= 0) { if (now - p.Since > _d.Lifting.Steady) { TripGoes(ref p, TripStage.Goes, now); SendCraft(k, p.ToX, p.ToZ); } return; } }
        var under = OnField(c, HookAt, 0); var step = MathF.Max(0.2f, _d.Lifting.HookPace) * Dt; if (p.Second) { p.Hook = MathF.Max(0, p.Hook - step * _d.Lifting.HookUp); if (p.Hook <= 0) p.Second = false; return; } // up again, empty
        p.Hook += step; if (HullHigh(c, HookAt, 0, HookTop) - p.Hook - CrateTall > _g.Drawn(under.X, under.Y)) return; CrateDown(ref p, under.X, under.Y, c.Yaw); p.Second = true;
    }

    // ---- Wounded in

    /// <summary>How many more wounded the lifter in place k has room for: racks first, then seats.</summary>
    private int WoundedRoom(int k) { AboardCraft(_craft[k].Number, out var down); var team = LinkedTo(_craft[k].Number); /* v0310-medics-lifter: they sit in the seats the stretchers leave free */ return Math.Min(Math.Max(0, _d.Lifting.Stretchers), 4) + Math.Max(0, _d.Lifting.Sitting - TeamAboard(team, _craft[k].Number) - TeamAshore(team, _craft[k].X, _craft[k].Z, _d.Lifting.Reach)) - down; }

    /// <summary>The lifter in place k takes wounded aboard: it stands open at a route's far end. coming: or it is on its way there, so they can be brought to where its ramp will be.</summary>
    private bool RampOpen(int k, bool coming)
    {
        if ((uint)k >= (uint)_craft.Length || !IsLifter(_craft[k]) || TripOfCraft(_craft[k].Number) is not (var t and >= 0)) return false; ref readonly var p = ref _trips[t]; if (p.Kind == TripKind.Medics) return p.Stage == TripStage.Boards && !p.Second && p.Opened > 0; /* v0310-medics-lifter: only for those it has taken (CareToOf) */ if (p.Kind != TripKind.Route || p.Ropes || _craft[k].Home) return false;
        return p.Stage == TripStage.Puts ? !p.Second && (coming || p.Opened > 0) : coming && p.Stage == TripStage.Goes && Aloft(_craft[k]);
    }
    /// <summary>Where a stretcher is brought to for it: behind its ramp, or where that will be (it comes down facing the way it flew).</summary>
    private Vector2 RampDoor(int k)
    {
        if ((uint)k >= (uint)_craft.Length) return default; ref readonly var c = ref _craft[k]; if (!Aloft(c)) return OnField(c, RampEnd - RampDoorBack, 0); var t = TripOfCraft(c.Number); float x = t >= 0 ? _trips[t].ToX : c.X, z = t >= 0 ? _trips[t].ToZ : c.Z, dx = c.X - x, dz = c.Z - z, l = MathF.Sqrt(dx * dx + dz * dz); var off = _d.Lifting.Square / 2 + _d.Lifting.RampOut; return l < StandsAt ? OnField(c, -off, 0) : new(x + dx / l * off, z + dz / l * off);
    }
    /// <summary>CareTo: the lifter a wounded man at x, z is best brought to (as a medic's place: LifterRamp - k), or 0. now: the one chosen already, kept while it takes him.</summary>
    private int RampFor(int now, float x, float z)
    {
        if (now <= LifterRamp && RampAsks(LifterRamp - now)) return now; for (var k = 0; k < _craft.Length; k++)
        {
            if (_craft[k].Number == 0 || !RampAsks(k)) continue; ref readonly var p = ref _trips[TripOfCraft(_craft[k].Number)]; if (Dist(x, z, p.ToX, p.ToZ) > _d.Lifting.RouteNear) continue; var room = WoundedRoom(k); for (var i = 0; i < _medicWard.Length; i++) if (_medicWard[i] == LifterRamp - k && _medicJob[i] == MedBear) room--; if (room > 0) return LifterRamp - k;
        }
        return 0;
    }
    /// <summary>It takes anybody who is brought: a route's. The medics' own lifter takes only those its team went for.</summary>
    private bool RampAsks(int k) => RampOpen(k, true) && _trips[TripOfCraft(_craft[k].Number)].Kind == TripKind.Route;
    /// <summary>A medic with a man for this lifter is within r metres of its ramp.</summary>
    private bool BearerNear(int k, float r) { var at = RampDoor(k); for (var i = 0; i < _medicWard.Length && i < FirstBug; i++) if (_medicWard[i] == LifterRamp - k && _b[i].Carries >= 0 && Dist(_b[i].X, _b[i].Z, at.X, at.Y) < r) return true; return false; }

    /// <summary>Bears, at the ramp: the man medic i carries goes aboard the lifter in place k. False: not yet (it isn't down, or its doors are shut).</summary>
    private bool WoundedIn(int i, int k)
    {
        if (!RampOpen(k, false)) return false; ref var c = ref _craft[k]; var v = _b[i].Carries; if ((uint)v >= (uint)_tripMan.Length) return false; if ((uint)_b[v].Group >= (uint)_squads.Length) return true; if (TripOfCraft(c.Number) is var own and >= 0 && _trips[own].Kind == TripKind.Medics) { if (RacksIn(i, v, k, own, out var alone)) return true; if (!alone) return false; } /* v0310-medics-lifter: two carry him up themselves */ Span<bool> has = stackalloc bool[4]; has.Clear(); for (var j = 0; j < FirstBug; j++) if (_b[j].Where == WhereIs.Aircraft && _b[j].Within == c.Number && _b[j].Port is >= RackSeat and < RackSeat + 4) has[_b[j].Port - RackSeat] = true;
        var seat = -1; for (var n = 0; n < Math.Min(4, _d.Lifting.Stretchers) && seat < 0; n++) if (!has[n]) seat = RackSeat + n; if (seat < 0) seat = FreeSeat(c.Number); if (seat < 0) return false; Put(i); var q = _squads[_b[v].Group]; var was = q.InCraft;
        if (!BoardCraft(v, k, seat)) return false; q.InCraft = was; _tripMan[v] = new TripMan { Does = TripDoes.RollsIn, F = RampEnd - RollBack, U = RollHigh }; return true; // only he is taken: his squad stays where it is
    }

    // ---- Wounded out, and in to the ship's bay

    private void Unloads(int t, int k, float now)
    {
        ref var p = ref _trips[t]; ref var c = ref _craft[k]; if (Aloft(c)) { if (c.Aim != CraftAim.Land) TripGoes(ref p, TripStage.Brings, now); return; } if (p.Second) { if (!DoorsShut(ref c)) return; if (HangarAt(c.Hangar) is var h and >= 0 && Dist(c.X, c.Z, _hangars[h].X, _hangars[h].Z) < _d.Hangar.Deep + _d.Hangar.Apron) { NoTask(ref c); TripGoes(ref p, TripStage.Waits, now); return; } LeavesFor(k, CraftWhy.None); TripGoes(ref p, TripStage.Back, now); return; } if (!DoorsOpen(ref p, ref c, now)) return;
        var rolls = RollsDown(ref p, c, Brought); if (OthersAboard(c.Number) == 0) { p.Second = true; return; } if (!rolls && now >= p.Way0 && RollsNext(c)) p.Way0 = now + _d.Lifting.RackEach;
    }

    /// <summary>Those who roll down the ramp on their stretchers and are at its foot lie beside it now, one behind the other; mark: TripMan.Way from then on. True: one is still on his way.</summary>
    private bool RollsDown(ref TripSlot p, in CraftSlot c, byte mark)
    {
        var rolls = false; Span<Vector3> path = stackalloc Vector3[5]; for (var i = 0; i < FirstBug && i < _tripMan.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act == Act.Dead) continue; ref var m = ref _tripMan[i]; if (m.Does != TripDoes.RollsOut) continue; var n = PathRack(b.Port - RackSeat, path); if (m.T * RollPace < PathLong(path[..n])) { rolls = true; continue; }
            p.Runs++; m.F = RampEnd - LaidBack - p.Runs % 3 * LaidStep; m.R = (p.Runs & 1) == 0 ? -LaidAside : LaidAside; GetsOff(i, c); m = new TripMan { Way = mark, Of = -1 };
        }
        return rolls;
    }
    /// <summary>The next who is to be taken off, whoever isn't of the team that lives aboard, begins to roll down. False: nobody.</summary>
    private bool RollsNext(in CraftSlot c)
    {
        for (var i = 0; i < FirstBug && i < _tripMan.Length; i++) { ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act == Act.Dead || FliesHer(b) || _tripMan[i].Does != TripDoes.Sits) continue; ref var m = ref _tripMan[i]; m.Does = TripDoes.RollsOut; m.T = 0; return true; } return false;
    }

    private const float HandTakes = 1.8f, HandLays = 3.5f; // m: near enough to take hold of him; at the bay's door, as for a medic (Bears)
    /// <summary>The ship's own people: a labourer with free hands takes each man a lifter brought whom no medic has by then, and drags him in to the bay. Who goes is chosen every lifting.dragLook seconds; what he does with him is done here, his
    /// walking by himself (TripDrags).</summary>
    private void HandsDrag()
    {
        if (_tick % 5 != 1 || _w!.Ship.Ruin || _inBay.Length != FirstBug || _tripMan.Length != FirstBug) return; var pick = _tick % (5 * Math.Max(1, (int)MathF.Round(_d.Lifting.DragLook / (5 * Dt)))) == 1;
        for (var i = 0; i < FirstBug; i++)
        {
            ref var m = ref _tripMan[i]; if (m.Does != TripDoes.Drags) { if (m.Way == Brought && pick) Taken(i, ref m); continue; } ref var b = ref _b[i]; var v = SlotOf(m.Of);
            if (v < 0 || !b.Able || b.Broken || _b[v].Act == Act.Dead || _inBay[v] || _b[v].Where == WhereIs.Aircraft || !(_b[v].Down || _b[v].Asleep) || Spoken(v) || _b[v].Carrier >= 0 && _b[v].Carrier != i) { if (b.Carries >= 0 && b.Carries == v) Put(i); m = default; continue; }
            if (b.Carries != v) { if (b.Carries < 0 && b.Load == 0 && Within2(b, _b[v].X, _b[v].Z, HandTakes)) { _b[v].Carrier = i; b.Carries = v; _b[v].InTrench = false; _b[v].Helper = i + 1; _b[v].Helper2 = 0; } continue; } var (x, z) = CareDoor(ShipBay); if (!Within2(b, x, z, HandLays)) continue; Put(i); LayInBay(v, ref _b[v]); _tripMan[v] = default; m = default;
        }
    }
    private void Taken(int v, ref TripMan m)
    {
        ref readonly var s = ref _b[v]; if (!WaitsForMedic(s) || InBay(v)) { m = default; return; } if (Spoken(v) || s.Carrier >= 0) return; var best = -1; var bd = _d.Lifting.DragFrom; for (var u = 0; u < WorkerSlots; u++) { var j = FirstWorker + u; if ((uint)j >= (uint)_tripMan.Length || _tripMan[j].Does == TripDoes.Drags || !FreeHand(u)) continue; var d = Dist(_b[j].X, _b[j].Z, s.X, s.Z); if (d < bd) { bd = d; best = j; } }
        if (best < 0) return; for (var j = FirstWorker; j < FirstWorker + WorkerSlots && j < _tripMan.Length; j++) if (_tripMan[j].Does == TripDoes.Drags && _tripMan[j].Of == s.Id) return; _tripMan[best] = new TripMan { Does = TripDoes.Drags, Of = s.Id };
    }
    /// <summary>Keeps (BattleSim.War.Rescue.cs): this labourer has a wounded man by the collar, though he is no medic.</summary>
    private bool HandHasHim(int i) => (uint)i < (uint)_tripMan.Length && _tripMan[i].Does == TripDoes.Drags;

    /// <summary>Man, before a labourer's own work: he fetches the wounded man from the ramp and drags him in. His own thread: he writes only himself.</summary>
    private bool TripDrags(int i, ref Body b)
    {
        if (!HandHasHim(i)) return false; var v = SlotOf(_tripMan[i].Of); if (v < 0) return false; var run = _d.Kinds[b.Kind].Run * b.Pace; ref var s = ref _s[v]; b.Up = false;
        if (b.Carries == v) { var (x, z) = CareDoor(ShipBay); var yaw = b.Yaw; GoTo(i, ref b, x, z, -1, _d.People.Drag, 1.5f); b.Job = BodyJob.Rescuing; DragsOn(ref b, yaw); return true; }
        b.Job = BodyJob.Rescuing; if (GoTo(i, ref b, s.X, s.Z, -1, run, 1.2f)) { b.Yaw = Turn(b.Yaw, MathF.Atan2(s.X - b.X, s.Z - b.Z), 5 * Dt); Do(ref b, Act.Tend); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true;
    }

    /// <summary>StretchersOut: those in the racks and on the rollers, while it stands (in the air its doors are shut, and nobody sees them).</summary>
    private void TripStretchers(Span<StretcherView> into, ref int n)
    {
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!IsLifter(c) || Aloft(c) || c.Doors <= 0 || BugEyes) continue;
            for (var i = 0; i < FirstBug && i < _tripMan.Length && n < into.Length; i++) { ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act is not (Act.OnStretcher or Act.StretcherHeld)) continue; ref readonly var m = ref _tripMan[i]; var carried = m.Does is TripDoes.RackIn or TripDoes.RackOut; int front = -1, back = -1; if (carried && TripOfCraft(c.Number) is var t and >= 0) { front = _trips[t].OpFront - 1; back = _trips[t].OpBack - 1; } /* v0310-medics-lifter */ into[n++] = new StretcherView(b.X, OffTheRamp(m, true) is var off and >= 0 ? _g.Drawn(b.X, b.Z) + off : HullHigh(c, m.F, m.R, m.U - RackPoles + _d.Medics.Bed), b.Z, carried ? b.Yaw : c.Yaw, 1, front, back, b.Id); }
        }
    }
}
