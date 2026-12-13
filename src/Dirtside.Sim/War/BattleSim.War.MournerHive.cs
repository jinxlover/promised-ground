using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.3, v033-bomber (H08; E:/Dirtside-data/v033-prep/plan-v033-bomber.md): the Mourners' flights. This file: the flight's order as its bodies read it (StepFlights, every tick),
// the Hive raising flights and sending raids (FlightHive, once a second; the computer only), two of a flight carrying one of the dead home between fights (both players' flights),
// what teaches "sky", the far lead, the link on an errand, and the bug player's orders and makes. One thread throughout.
// - A flight is a household raised as one (HiveMind.Flight, RaiseHouse NestFlight): mourner.flightSize Mourners and nothing else. Its roost is its own spot at its place (HomeSpot),
//   where it lands to take stones while the place's dig stands (the Hive's own place while the Hive stands). The roost follows its place: a lost place's flight roosts at the next.
// - Its order, read from the household (GiveHouse: Plan and GoX, GoZ, a new Since each order): Attack is a raid on the point (drop on whatever fires there, home for another stone,
//   again, until told otherwise; the Hive ends its own raids after mourner.raids stones each, or when a trip found nothing); Move flies there and lands; Hold or Stop lands where it
//   is; Back (or a Move to its roost) is home. The household's other plans (the swarm's will and gathering) leave the flight's order as it was.
// - The trade (the owner's rule: never during a fight): a flight at its roost with no order standing sends two whole Mourners without stones for the nearest of the dead that no
//   walking carrier can reach (further than hive.fetch from every burrow), within mourner.carryReach, where it is quiet and carriers may take it (MayCarry): ours first, then theirs.
public sealed partial class BattleSim
{
    /// <summary>By household: a flight's order as its bodies read it (<see cref="FlightState"/>). Sized lazily in StepFlights; an old save lacks it.</summary>
    private FlightState[] _flights = [];

    // ================================================================================================================================================================
    // Every tick (StepWar, one thread, before the bodies move).

    partial void StepFlights()
    {
        if (_w is null || MournerKind < 0) return; SizeFlights();
        foreach (var h in _houses)
        {
            if (h.Used == 0 || !FlightHouse(h)) continue; ref var f = ref _flights[h.I]; var id = _b[h.First].Id;
            if (f.Id != id) { var (rx, rz) = HomeSpot(h); f = new FlightState { Id = id, Since = int.MinValue, OutAt = -1, EndAt = -100000, Began = _tick, RoostX = rx, RoostZ = rz, Ord = FlightState.Roost }; f.Stones = StonesAt(h); }
            if (h.Since != f.Since) { f.Since = h.Since; NewOrder(h, ref f); }
            if ((_tick + h.I) % ISimView.TicksPerSecond == 0)
            {
                f.Stones = StonesAt(h); f.Person = PersonBugs || SwarmLeaves(h);
                var (hx, hz) = HomeSpot(h); if (Dist(hx, hz, f.RoostX, f.RoostZ) > Mo.GlideFrom * 3) { f.RoostX = hx; f.RoostZ = hz; } // its place was lost (or its spot moved off from ours): the roost goes with it
                var inside = InNestRange(h.X, h.Z); if (!inside) HillLinked(h, ref inside); if (inside) f.OutAt = -1; // inside a circle: the errand's clock starts again when it leaves
            }
            var home = false;
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref var b = ref _b[i]; if (b.Role != Role.Mourner || (uint)i >= (uint)_wing.Length) continue; ref var w = ref _wing[i];
                if (w.Empty) { w.Empty = false; f.Empty++; }
                if (b.Able && w.Phase == WingState.Perched && Dist(b.X, b.Z, f.RoostX, f.RoostZ) < Mo.GlideFrom * 2) home = true;
                // A pair broken: the first fell, lost its wing, or its second is gone: the body is let go where it hangs (it falls and lies there, still the Hive's to fetch).
                if (b.Carries >= 0 && w.Leads)
                {
                    var m = w.Mate; var broken = Wild(h) /* gone wild: it lets the body go where it is (never paid for it anywhere but home) */ || !b.Able || w.Phase is WingState.Falling or WingState.Grounded || (uint)m >= (uint)_b.Length || !_b[m].Able || _b[m].Gone || (uint)m < (uint)_wing.Length && _wing[m].Mate != i;
                    if (broken) { LetGo(i, ref b); w.Mate = -1; w.Corpse = -1; if ((uint)m < (uint)_wing.Length && _wing[m].Mate == i) { _wing[m].Mate = -1; _wing[m].Corpse = -1; } }
                }
            }
            if (home) f.OutAt = -1;
        }
    }

    /// <summary>The per-body and per-household tables, made once (an old save, or the first tick of a war).</summary>
    private void SizeFlights()
    {
        if (_wing.Length != _b.Length) { _wing = new WingState[_b.Length]; for (var i = 0; i < _wing.Length; i++) _wing[i] = WingState.Fresh(int.MinValue, _tick); }
        if (_flights.Length != _houses.Length) Array.Resize(ref _flights, _houses.Length);
    }

    /// <summary>The household was given an order (GiveHouse): what it means to a flight.</summary>
    private void NewOrder(Household h, ref FlightState f)
    {
        switch (h.Plan)
        {
            case Plan.Attack:
                f.Ord = FlightState.Raid; f.X = h.GoX; f.Z = h.GoZ; f.Dropped = f.Empty = 0; f.Began = _tick; FreshWord(h, ref f);
                for (var i = h.First; i < h.First + h.Used; i++) if ((uint)i < (uint)_wing.Length) { _wing[i].Sorties = 0; _wing[i].Seek = 0; } break;
            case Plan.Mass:
            {
                // Home first (its own spot at its place, or the roost it has): told home where it stands is still home, not a halt.
                var (hx, hz) = HomeSpot(h); var near = Mo.GlideFrom * 3;
                if (Dist(h.GoX, h.GoZ, hx, hz) < near) { f.Ord = FlightState.Roost; f.RoostX = hx; f.RoostZ = hz; }
                else if (Dist(h.GoX, h.GoZ, f.RoostX, f.RoostZ) < near) f.Ord = FlightState.Roost;
                else if (Dist(h.GoX, h.GoZ, h.X, h.Z) < 3) { f.Ord = FlightState.Hold; f.X = h.X; f.Z = h.Z; }
                else { f.Ord = FlightState.Move; f.X = h.GoX; f.Z = h.GoZ; }
                FreshWord(h, ref f); break;
            }
            case Plan.Back: { var (hx, hz) = HomeSpot(h); f.Ord = FlightState.Roost; f.RoostX = hx; f.RoostZ = hz; FreshWord(h, ref f); break; }
        }
    }

    /// <summary>A new word from the Hive (or the person) reaches a flight still linked: its errand's clock starts again. The cut-off's own word (LinkHive's turn back) does not: then
    /// the usual waver and wild.</summary>
    private void FreshWord(Household h, ref FlightState f) { if ((uint)h.I >= (uint)_hive.Cut.Length || _hive.Cut[h.I] < 0) f.OutAt = -1; }

    /// <summary>Stones for a flight: its place's dig stands (the Hive's own place: the Hive stands).</summary>
    private bool StonesAt(Household h)
    {
        var k = (uint)h.I < (uint)_hive.PlaceOf.Length ? _hive.PlaceOf[h.I] : -1; if (k < 0 || k >= _hive.Places.Count) return false; if (k == 0) return !_w!.Hive.Ruin;
        return _hive.Places[k].Pit is { Stands: true };
    }

    /// <summary>The first of a pair lets the body go (Put); it falls from where it hung and lies where it lands.</summary>
    private void LetGo(int i, ref Body b)
    {
        var c = b.Carries; if ((uint)c >= (uint)_b.Length) { b.Carries = -1; return; } float vx = b.VX, vz = b.VZ; Put(i); ref var v = ref _b[c];
        if (!v.Gone && v.Air > 0.02f) Drop(c, v.Air, vx, vz); else { v.Air = 0; }
    }

    // ================================================================================================================================================================
    // Once a second (StepHive, second 14, one thread).

    partial void FlightHive()
    {
        if (_w is null || MournerKind < 0 || _hive.PlaceOf.Length == 0) return; SizeFlights(); SkyRings(); /* v0.3.4 (v034-thatch, B05): what the bugs know of our sky guns (SkyLesson.cs), both hands */ Pairs();
        if (PersonBugs || On(CheatKind.CommandBugs) || !Knows(Lesson.Sky)) return; // the computer's own flights only: raising and raids
        RaiseFlight(); Raids();
    }

    // ---- The trade: two carry one home.

    private void Pairs()
    {
        var m = _hive; var mo = Mo;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || !FlightHouse(h) || (uint)h.I >= (uint)_flights.Length) continue; ref var f = ref _flights[h.I]; if (f.Id != _b[h.First].Id) continue;
            var cut = Wild(h) || (uint)h.I < (uint)m.Cut.Length && m.Cut[h.I] >= 0; var out_ = false;
            // Pairs still going out: called off if the body may not be carried now (a fight came near, it was taken, it is no longer where it lay).
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                if ((uint)i >= (uint)_wing.Length) continue; ref var w = ref _wing[i]; if (!w.Leads || w.Corpse < 0) continue; ref var b = ref _b[i]; var c = w.Corpse; out_ = true;
                if (b.Carries == c) continue; // lifted: StepFlights watches it home
                var k = m.Dead.IndexOf(c); var keep = b.Able && k >= 0 && m.DeadBy[k] == i && (uint)c < (uint)_b.Length && Fetchable(_b[c]) && MayCarry(c) && QuietAt(_b[c].X, _b[c].Z) && !cut;
                var mate = w.Mate; keep &= (uint)mate < (uint)_b.Length && _b[mate].Able && (uint)mate < (uint)_wing.Length && _wing[mate].Mate == i;
                if (keep) { _task[i].Duty = Duty.Carry; _task[i].Other = c; continue; } // Prune keeps the claim while the task says so
                if (k >= 0 && m.DeadBy[k] == i) m.DeadBy[k] = -1; w.Corpse = -1; w.Mate = -1; if ((uint)mate < (uint)_wing.Length && _wing[mate].Mate == i) { _wing[mate].Mate = -1; _wing[mate].Corpse = -1; }
                if (_task[i].Duty == Duty.Carry) { _task[i].Duty = Duty.Rest; _task[i].Other = -1; }
            }
            if (out_ || cut || f.Ord != FlightState.Roost || (uint)h.I < (uint)m.Doing.Length && m.Doing[h.I] != HiveMind.Home && !f.Person) continue;
            // A new pair: two whole Mourners perched at the roost, the stones set down.
            int lead = -1, second = -1; for (var i = h.First; i < h.First + h.Used && second < 0; i++)
            {
                ref readonly var b = ref _b[i]; if (!b.Able || b.Role != Role.Mourner || (b.PartsLost & WingBits) != 0 || b.Hp < b.Full * 0.5f || (uint)i >= (uint)_wing.Length) continue; ref readonly var w = ref _wing[i];
                if (w.Phase != WingState.Perched || w.Corpse >= 0 || Dist(b.X, b.Z, f.RoostX, f.RoostZ) > mo.GlideFrom * 2) continue; if (lead < 0) lead = i; else second = i;
            }
            if (second < 0) continue; var dead = FarDead(f.RoostX, f.RoostZ); if (dead < 0) continue; var body = m.Dead[dead];
            m.DeadBy[dead] = lead; _task[lead].Duty = Duty.Carry; _task[lead].Other = body; Stir(lead); /* v0.3.7 (pace, S1) */
            ref var a = ref _wing[lead]; ref var s = ref _wing[second]; var (hx, hz) = (f.RoostX, f.RoostZ);
            a.Leads = true; a.Mate = second; a.Corpse = body; a.HomeX = hx; a.HomeZ = hz; s.Leads = false; s.Mate = lead; s.Corpse = body; s.HomeX = hx; s.HomeZ = hz;
            _b[lead].Load = 0; _b[lead].Many = 0; _b[second].Load = 0; _b[second].Many = 0; // a stone is set down first
            Think(_b[body].Side == Side.Humans ? "Two Mourners fly out for one of their dead" : "Two Mourners fly out for one of its dead", _b[body].X, _b[body].Z);
        }
    }

    /// <summary>The nearest of the dead no walking carrier can reach (further than hive.fetch from every standing burrow and the Hive, or behind our wire or a trench we hold from each
    /// that is nearer: Barred), within mourner.carryReach of the roost,
    /// quiet, that carriers may take now (MayCarry: ours only once marked), nobody fetching it: ours first. Its index in the Hive's list of the dead, or -1.</summary>
    private int FarDead(float rx, float rz)
    {
        var m = _hive; var w = _w!; var reach = Mo.CarryReach * Mo.CarryReach; var fetch = _d.Hive.Fetch * _d.Hive.Fetch; int best = -1; var bs = float.MaxValue;
        for (var k = 0; k < m.Dead.Count; k++)
        {
            if (m.DeadBy[k] >= 0) continue; var c = m.Dead[k]; if ((uint)c >= (uint)_b.Length) continue; ref readonly var v = ref _b[c]; if (v.Carrier >= 0 || !Fetchable(v)) continue;
            float dx = v.X - rx, dz = v.Z - rz, d2 = dx * dx + dz * dz; if (d2 > reach) continue; var score = d2 + (v.Side == Side.Humans ? 0 : reach); if (score >= bs) continue;
            var walkable = !w.Hive.Ruin && (w.Hive.X - v.X) * (w.Hive.X - v.X) + (w.Hive.Z - v.Z) * (w.Hive.Z - v.Z) < fetch && !Barred(w.Hive.X, w.Hive.Z, v.X, v.Z);
            for (var p = 1; p < m.Places.Count && !walkable; p++) { var q = m.Places[p]; if (q.State != HivePlace.Standing) continue; float px = q.Den?.X ?? q.X, pz = q.Den?.Z ?? q.Z; if ((px - v.X) * (px - v.X) + (pz - v.Z) * (pz - v.Z) < fetch && !Barred(px, pz, v.X, v.Z)) walkable = true; }
            if (walkable || !QuietAt(v.X, v.Z) || !MayCarry(c)) continue; bs = score; best = k;
        }
        return best;
    }

    /// <summary>Our wire, or a trench with one of ours within mourner.lineHeld, on the straight way from a burrow to a body (a look every mourner.lineStep m): walking carriers are kept off it.</summary>
    private bool Barred(float ax, float az, float bx, float bz)
    {
        var mo = Mo; float dx = bx - ax, dz = bz - az, d = MathF.Sqrt(dx * dx + dz * dz); var step = MathF.Max(1, mo.LineStep); var n = Math.Min(1000, (int)(d / step));
        for (var k = 1; k <= n; k++)
        {
            float t = k * step / MathF.Max(1, d), x = ax + dx * t, z = az + dz * t;
            if (WireCost(x, z) > 0 || _g.Dug(x, z) && Closest(x, z, MathF.Max(0.5f, mo.LineHeld), Side.Humans, false) >= 0) return true;
        }
        return false;
    }

    // ---- The computer Hive: raising flights.

    private void RaiseFlight()
    {
        var w = _w!; var m = _hive; if (w.Hive.Ruin || NestMakeOf(NestFlight) is not { } make) return; var mo = Mo; var size = Math.Max(1, mo.FlightSize); var hd = _d.Hive;
        var flights = 0; var total = 0; foreach (var p in m.Places) if (p.State == HivePlace.Standing) total += p.Bugs;
        Span<int> at = stackalloc int[Math.Min(m.Places.Count, 256)]; foreach (var h in _houses) { if (h.Used == 0 || h.Able == 0 || !FlightHouse(h) || Wild(h) /* gone wild: no longer the Hive's */ || (uint)h.I >= (uint)m.PlaceOf.Length) continue; flights++; var k = m.PlaceOf[h.I]; if ((uint)k < (uint)at.Length) at[k]++; }
        var n = Math.Min(Math.Min(m.Places.Count, at.Length), PlacesMost); if (n == 0) return; var from = (int)(_tick / 20 % n);
        for (var j = 0; j < n; j++)
        {
            var k = (from + j) % n; var p = m.Places[k];
            var can = p.State == HivePlace.Standing && (k == 0 || p.Den is { Stands: true } && p.Pit is { Stands: true }) && at[k] < Math.Max(0, mo.FlightsPerPlace) && flights < Math.Max(0, mo.FlightsMost)
                && p.Bugs + size <= p.Room && total + size <= hd.Most && (_tick - p.LastRaise) * Dt >= make.Seconds && CanPay(Side.Bugs, make.Cost);
            if (!Noticed(FlightClock + k, can)) continue;
            var free = FreeHouse(); if (free < 0) break; var spot = SpotFor(k, free); Pay(Side.Bugs, make.Cost); var got = RaiseNest(size, SeamFor(), spot.X, spot.Y, k == 0 ? -1 : p.Burrow, NestFlight); if (got < 0) { PayBack(Side.Bugs, make.Cost); break; }
            var h = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = k; SetDoing(got, HiveMind.Home); m.Wild[got] = false; m.Cut[got] = -1; h.Awake = true; if (got < m.Deep.Length) m.Deep[got] = false;
            p.LastRaise = _tick; p.Bugs += h.Able; p.Nests++; m.Raised++; m.PaidNests++; for (var i = h.First; i < h.First + h.Used; i++) m.Grown[_b[i].Shell]++;
            Think(k == 0 ? "A flight of Mourners rises at the Hive" : "A flight of Mourners rises at a colony", spot.X, spot.Y); break;
        }
    }

    // ---- The computer Hive: raids.

    private void Raids()
    {
        var m = _hive; var mo = Mo;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || !FlightHouse(h) || Wild(h) || (uint)h.I >= (uint)_flights.Length || (uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0 || SwarmLeaves(h)) continue;
            ref var f = ref _flights[h.I]; if (f.Id != _b[h.First].Id) continue;
            if (f.Ord == FlightState.Raid)
            {
                var able = 0; var spent = 0; for (var i = h.First; i < h.First + h.Used; i++) { if (!_b[i].Able || _b[i].Role != Role.Mourner) continue; able++; if ((uint)i < (uint)_wing.Length && _wing[i].Sorties >= Math.Max(1, mo.Raids)) spent++; }
                var over = able == 0 || spent >= able || f.Empty >= Math.Max(1, able) || (_tick - f.Began) * Dt > mo.OutMost + mo.RaidReach / MathF.Max(1, mo.Fly) * 2 || f.OutAt >= 0 && (_tick - f.OutAt) * Dt > mo.CallHome;
                if (over && (_tick - f.EndAt) * Dt > mo.RaidGap) { f.EndAt = _tick; GoHome(h, true); Think(f.Dropped > 0 ? $"The Mourners come home: {f.Dropped} stones dropped" : "The Mourners come home: nothing to stone there", h.X, h.Z); }
                continue;
            }
            // Landed somewhere on a move (sent back towards a circle when cut off, or to a new place's spot): once linked again, home to its roost.
            if (f.Ord is FlightState.Move or FlightState.Hold) { if ((uint)h.I < (uint)m.Cut.Length && m.Cut[h.I] < 0 && InNestRange(f.RoostX, f.RoostZ) && (_tick - f.EndAt) * Dt > mo.RaidGap) { f.EndAt = _tick; GoHome(h, true); } continue; } // a roost outside every circle: it waits linked where it is
            if (f.Ord != FlightState.Roost || m.Doing[h.I] != HiveMind.Home || !f.Stones) continue;
            var armed = 0; var able2 = 0; var pair = false; for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (!b.Able || b.Role != Role.Mourner) continue; able2++; if (b.Load != 0) armed++; if ((uint)i < (uint)_wing.Length && _wing[i].Corpse >= 0) pair = true; }
            if (pair || able2 == 0 || armed * 2 < able2) continue; // a pair is out with the dead, or too few stones yet
            if (!RaidPoint(f.RoostX, f.RoostZ, out var x, out var z, out var why)) continue;
            Decide(h, new Told(OrderKind.Attack, 0, x, z)); SetDoing(h.I, HiveMind.Attacking); Think(why, x, z);
        }
    }

    /// <summary>Where the Hive sends a raid from a roost (honest: never where a gun truly is): the newest far lead within mourner.raidReach (a mark along the way shots came from far off,
    /// then on along that way half of mourner.seekMost), else the nearest gun building of ours it knows within raidReach.</summary>
    private bool RaidPoint(float rx, float rz, out float x, out float z, out string why)
    {
        var m = _hive; var mo = Mo; x = z = 0; why = ""; var reach = mo.RaidReach * mo.RaidReach; var best = -1; var newest = int.MinValue; var edge = _g.Half - 60; var round = _skyRingN > 0 && Knows(Lesson.Round); // v0.3.4 (v034-thatch, B05)
        for (var k = 0; k < m.SkyLeadAt.Length; k++)
        {
            var at = m.SkyLeadAt[k]; if (at <= 0 || (_tick - at) * Dt > mo.LeadAge || at <= newest) continue; float dx = m.SkyLeadX[k] - rx, dz = m.SkyLeadZ[k] - rz; if (dx * dx + dz * dz > reach) continue;
            if (round && InSkyRing(m.SkyLeadX[k] + MathF.Sin(m.SkyLeadYaw[k]) * MathF.Max(0, mo.SeekMost) * 0.5f, m.SkyLeadZ[k] + MathF.Cos(m.SkyLeadYaw[k]) * MathF.Max(0, mo.SeekMost) * 0.5f)) continue; // v0.3.4 (v034-thatch): not into a sky ring it knows
            newest = at; best = k;
        }
        if (best >= 0)
        {
            var on = MathF.Max(0, mo.SeekMost) * 0.5f; x = Math.Clamp(m.SkyLeadX[best] + MathF.Sin(m.SkyLeadYaw[best]) * on, -edge, edge); z = Math.Clamp(m.SkyLeadZ[best] + MathF.Cos(m.SkyLeadYaw[best]) * on, -edge, edge);
            why = SkyCrossed(rx, rz, x, z) ? RoundWhy : "Mourners fly out the way the far guns fired from"; return true;
        }
        var known = m.Mind.Buildings; var bd = reach; var pick = -1;
        for (var q = 0; q < known.Count; q++) { var kn = known[q]; if (kn.Gone || (uint)kn.Kind >= (uint)_d.Buildings.Length || !IsGunPost(_d.Buildings[kn.Kind].Does) /* v0.3.4 (contract; v034-sky) */ && (!AirMark(kn.Kind) || StripLeft(kn)) /* v0.3.10 (v0310-minds): or a hangar, or a strip */ || round && InSkyRing(kn.X, kn.Z) /* v0.3.4 (v034-thatch): not inside a sky ring it knows */) continue; float dx = kn.X - rx, dz = kn.Z - rz, d2 = dx * dx + dz * dz; if (d2 > reach) continue; d2 *= RaidPull(kn.Kind); /* v0.3.10 (v0310-minds) */ if (d2 < bd) { bd = d2; pick = q; } }
        if (pick < 0) return false; x = known[pick].X; z = known[pick].Z; why = SkyCrossed(rx, rz, x, z) ? RoundWhy : AirMark(known[pick].Kind) ? "Mourners fly out to their airstrip" : "Mourners fly out to a gun it knows"; return true;
    }

    // ---- What it learns and where shots came from.

    /// <summary>Stung from further than hive.hear: the mark and the way (a ring of 16; a mark within mourner.seekMost of one it keeps freshens that one).</summary>
    partial void FarStung(Household h, float ax, float az, float way)
    {
        var m = _hive; var near = Mo.SeekMost * 0.5f; near *= near; var slot = -1;
        for (var k = 0; k < m.SkyLeadAt.Length; k++) if (m.SkyLeadAt[k] > 0 && (m.SkyLeadX[k] - ax) * (m.SkyLeadX[k] - ax) + (m.SkyLeadZ[k] - az) * (m.SkyLeadZ[k] - az) < near) { slot = k; break; }
        if (slot < 0) { slot = (int)((uint)m.SkyLeadN % (uint)m.SkyLeadAt.Length); m.SkyLeadN++; }
        m.SkyLeadX[slot] = ax; m.SkyLeadZ[slot] = az; m.SkyLeadYaw[slot] = way; m.SkyLeadAt[slot] = Math.Max(1, _tick);
    }

    /// <summary>The link: a flight away from its roost (on its raid, its move, a halt out there, on the way home) or on a carry stays linked for mourner.outMost s after it left every
    /// circle (it flies on the word it left with). At its roost with no order it is linked as any nest.</summary>
    partial void FlightLinked(Household h, ref bool linked)
    {
        if (linked || !FlightHouse(h) || (uint)h.I >= (uint)_flights.Length) return; ref var f = ref _flights[h.I]; if (f.Id == 0 || f.Id != _b[h.First].Id) return;
        var errand = f.Ord != FlightState.Roost || Dist(h.X, h.Z, f.RoostX, f.RoostZ) > Mo.GlideFrom * 3; if (!errand) for (var i = h.First; i < h.First + h.Used && !errand; i++) errand = (uint)i < (uint)_wing.Length && _wing[i].Corpse >= 0;
        if (!errand) return;
        if (f.OutAt < 0) { if ((uint)h.I < (uint)_hive.Cut.Length && _hive.Cut[h.I] >= 0) return; f.OutAt = _tick; } // cut off already (its roost outside every circle): no new errand starts
        linked = (_tick - f.OutAt) * Dt < Mo.OutMost;
    }

    /// <summary>BugHand's Reaches: a flight inside the bugs' circles may be sent to a point within mourner.raidReach of it (it flies on the word it left with).</summary>
    private bool FlightReaches(Household h, float x, float z) => FlightHouse(h) && InNestRange(h.X, h.Z) && Dist(h.X, h.Z, x, z) <= Mo.RaidReach;

    // ---- The bug player.

    /// <summary>A flight takes Move, Attack, Hold, Stop, Back, Patrol and Auto; nothing else (no Psybug, Medbug, summons, founding, digging, Lych).</summary>
    partial void FlightOrder(Household h, in Told o, ref bool refused)
    {
        if (o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Stop or OrderKind.Back or OrderKind.Patrol or OrderKind.Auto) return; refused = true; _bugWhy = "kind";
    }

    /// <summary>A flight is asked for at place k: its dig must stand (the Hive's own place: always); at most mourner.flightsMost flights, alive and waiting, Hive-wide.</summary>
    partial void FlightMakeWhy(int place, ref string why)
    {
        var m = _hive; if ((uint)place >= (uint)m.Places.Count) { why = "place"; return; } if (place > 0 && m.Places[place].Pit is not { Stands: true }) { why = "place"; return; }
        var n = 0; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && FlightHouse(h) && !Wild(h)) n++; foreach (var p in m.Places) for (var j = 0; j < p.QueueN; j++) if (p.Queue[j] / 1000 == NestFlight) n++;
        if (n >= Math.Max(0, Mo.FlightsMost)) why = "room";
    }

    // ---- Small helpers other files ask.

    /// <summary>The Medbugs (BattleSim.War.Chrism.cs): a Mourner of a flight that lost a wing, on the ground, able: any Medbug near may tend it (a flight has none of its own).</summary>
    private bool WingPatient(int j) => (uint)j < (uint)_b.Length && _b[j] is { Role: Role.Mourner, Gone: false } q && q.Able && (q.PartsLost & WingBits) != 0 && q.Air <= 0 && q.VY == 0 && !q.Riding && q.Move == 0;

    /// <summary>StepChrisms: a free Medbug with none of its own to tend takes the nearest lame Mourner of a flight within chrism.pickReach that no other Medbug tends. -1: none.</summary>
    private int LamePatient(int medbug, ReadOnlySpan<int> taken)
    {
        if (MournerKind < 0) return -1; ref readonly var b = ref _b[medbug]; var reach = Ch.PickReach * Ch.PickReach; var best = -1; var bd = reach;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || !FlightHouse(h)) continue;
            for (var j = h.First; j < h.First + h.Used; j++)
            {
                if (!WingPatient(j)) continue; ref readonly var q = ref _b[j]; var d = (q.X - b.X) * (q.X - b.X) + (q.Z - b.Z) * (q.Z - b.Z); if (d >= bd) continue;
                var tended = taken.Contains(j); if (!tended) for (var k = 0; k < _tends.Length && !tended; k++) tended = _tends[k] == j; if (tended) continue; bd = d; best = j;
            }
        }
        return best;
    }

    /// <summary>Every able Mourner of a flight is in the air (the Listening Posts hear the ground).</summary>
    private bool AllAloft(Household h) { if (!FlightHouse(h)) return false; var any = false; for (var i = h.First; i < h.First + h.Used; i++) { if (!_b[i].Able) continue; if (!Flies(i)) return false; any = true; } return any; }
}

/// <summary>v0.3.3 (v033-bomber): a flight's order as its bodies read it (BattleSim.War.MournerHive.cs). Id: its first body's Id when it was taken (a slot raised again starts fresh);
/// Since: the household's order it read last; Ord: Roost (home, no order: the trade), Move (fly there and land), Raid (Attack), Hold (land where it is); X, Z: the order's point;
/// RoostX, RoostZ: its roost; Stones: its place's dig stands; Person: the person's (or held); OutAt: when it left every circle on its errand (-1 not out); Began: when the order came;
/// Dropped: stones dropped on it; Empty: Mourners that came home with their stones; EndAt: when the Hive last called its raid home.</summary>
internal struct FlightState
{
    public const byte Roost = 0, Move = 1, Raid = 2, Hold = 3;
    public int Id, Since, OutAt, Began, Dropped, Empty, EndAt; public byte Ord; public bool Stones, Person; public float X, Z, RoostX, RoostZ;
}
