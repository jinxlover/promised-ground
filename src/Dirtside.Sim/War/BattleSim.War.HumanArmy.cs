using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.2.1 (playable bugs; track v021-humanai): the ship's computer player's army (00-design.md 2.4 step 6). The fighting is the AI commander's (Commander.cs), reused, never rewritten:
// every fighting squad of ours (soldiers, Clearing squads, Sowers, howitzer tanks, Ox tanks) is handed over with Auto, and the mind says only Defend or Advance, and where: Advance on the
// nearest known bug building (else the orbit guess) once war.humanAi.attackAt able squads are under the commander, back to Defend when they fall to holdAt.
// Three errands, one squad each, taken back from the commander and handed back when done: a crate carried up behind the front when it is far from every store with ammunition
// (crates are fetched from a supply depot, never built), a scout sent to ground we have never seen while no bug building is known (on a transport when it is far), and a squad
// walked to the fitting hall for kit. It reads only what HumanMind.cs allows. Nothing made per tick.
public sealed partial class BattleSim
{
    private void HumanArmy(HumanNameTable n)
    {
        HumanErrands(); HumanHandOver(); HumanAttack(); HumanCrate(); HumanScout(); HumanKits(n); HumanHold(); // v0.3.2 (v032-guns, G04): its mortars hold a line while it defends (BattleSim.War.Guns032.cs)
        HumanThatches(); // v0.3.4 (contract; v034-thatch): never handed to the AI commander
        HumanRaid(); // v0.3.5 (contract; v035-raid, C17): Take one alive, an errand (BattleSim.V035.cs)
    }

    /// <summary>A fighting squad of ours: soldiers (Clearing squads too) and the vehicles with crews that fight.</summary>
    private static bool Fights(Squad q) => q.Trade is Trade.Soldiers or Trade.Armed or Trade.GunTank or Trade.Tank;

    /// <summary>The squad is on one of the mind's errands.</summary>
    private bool OnErrand(int k) { var m = _humans; return k == m.Scout || k == m.Crate || k == m.Fit || k == m.Raid || k == m.RaidEscort; /* v0.3.5 (contract; v035-raid): the raid and its escort */ }

    /// <summary>The squad in this place is still the one the errand took (its place is given again when it is spent).</summary>
    private bool ErrandSquad(int k, int id) => (uint)k < (uint)Infantry && _squads[k] is { Used: > 0 } q && Standing(q) > 0 && _b[q.First].Id == id;

    /// <summary>Back to the commander, in the mode the mind has set (Advance on its goal, or Defend), so a squad handed back never calls the army's mode off.</summary>
    private void HandBack(int k)
    {
        var m = _humans; HumanDecide(k, m.Attacking ? new Told(OrderKind.Auto, k, m.AttackX, m.AttackZ, What: 2) : new Told(OrderKind.Auto, k, What: 1));
    }

    /// <summary>Errands whose squad is spent are over.</summary>
    private void HumanErrands()
    {
        var m = _humans; if (m.Scout >= 0 && !ErrandSquad(m.Scout, m.ScoutId)) m.Scout = -1; if (m.Crate >= 0 && !ErrandSquad(m.Crate, m.CrateId)) m.Crate = -1;
        if (m.Fit >= 0 && !ErrandSquad(m.Fit, m.FitId)) { m.Fit = -1; m.FitKit = -1; }
    }

    /// <summary>Every fighting squad of ours that is nobody's (new from the ship or a works, or let go) is handed to the commander.</summary>
    private void HumanHandOver()
    {
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used == 0 || q.Aide != 0 || !Fights(q) || Standing(q) == 0 || OnErrand(k) || q.Band >= 0 && q.Band != k) continue; HandBack(k); }
    }

    /// <summary>Able squads under the commander.</summary>
    private int UnderCommander() { var c = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Used > 0 && q.Aide > 0 && Fights(q) && Standing(q) > 0) c++; } return c; }

    /// <summary>Advance once attackAt squads are under the commander and something is known to attack (a new goal when what it knows moves); Defend again at holdAt.</summary>
    private void HumanAttack()
    {
        var m = _humans; var h = _d.HumanAi; var many = UnderCommander(); var one = -1; for (var k = 0; k < Infantry && one < 0; k++) if (_squads[k] is { Used: > 0, Aide: > 0 } q && Fights(q) && Standing(q) > 0 && !OnErrand(k)) one = k; // never a squad an errand has just taken (its Aide clears when that order lands)
        if (one < 0) return;
        if (!m.Attacking)
        {
            if (many < h.AttackAt || !HumanTarget(out var t)) return; HumanBoreAim(ref t); /* v0.3.6 (contract; v036-bore, D15) */ m.Attacking = true; m.AttackX = t.X; m.AttackZ = t.Y; HumanDecide(KeyAttack, new Told(OrderKind.Auto, one, t.X, t.Y, What: 2)); return;
        }
        if (many <= h.HoldAt) { m.Attacking = false; HumanDecide(KeyAttack, new Told(OrderKind.Auto, one, What: 1)); return; }
        var aimed = HumanTarget(out var to); if (aimed) HumanBoreAim(ref to); // v0.3.6 (contract; v036-bore, D15): a running bug bore's known mouth
        if (aimed && Vector2.DistanceSquared(to, new(m.AttackX, m.AttackZ)) > h.AimMoved * h.AimMoved) { m.AttackX = to.X; m.AttackZ = to.Y; HumanDecide(KeyAttack, new Told(OrderKind.Auto, one, to.X, to.Y, What: 2)); }
        else if (_w!.Aide.Mode != 2) HumanDecide(KeyAttack, new Told(OrderKind.Auto, one, m.AttackX, m.AttackZ, What: 2)); // the commander forgot it (it had nobody for a while): told again
    }

    // ---- Supply on the march: one crate at a time, fetched from a supply depot and set down behind the front

    private void HumanCrate()
    {
        var w = _w!; var m = _humans; var h = _d.HumanAi; var a = w.Aide; var now = _tick; const float T = ISimView.TicksPerSecond;
        if (m.Crate >= 0)
        {
            var k = m.Crate; var lift = LiftOfSquad(k); var stage = lift >= 0 ? _lifts[lift].Stage : LiftNone; var waited = now - m.CrateSince;
            switch (m.CrateStage)
            {
                case 1: // fetching: once the crate is carried, down behind the front
                    if (stage == LiftCarrying) { m.CrateStage = 2; m.CrateSince = now; HumanDecide(k, new Told(OrderKind.Unload, k, m.CrateX, m.CrateZ)); }
                    else if (stage == LiftNone && waited > h.FetchWait * T || waited > h.FetchMost * T) EndCrate(); // refused, or it never came
                    return;
                case 2: // carrying: set down where it was told, then back to the commander
                    if (stage == LiftNone) EndCrate(); else if (waited > h.CarryMost * T) { m.CrateStage = 3; m.CrateSince = now; HumanDecide(k, new Told(OrderKind.Stop, k)); } // too long: set down where it is
                    return;
                default: if (stage == LiftNone || waited > h.SetDownMost * T) EndCrate(); return;
            }
        }
        if (a.Mode != 2 || !m.Attacking || (uint)a.Front >= (uint)a.LineN || CrateKind < 0) return; var front = new Vector2((a.AX[a.Front] + a.BX[a.Front]) / 2, (a.AZ[a.Front] + a.BZ[a.Front]) / 2);
        var far2 = h.CrateFar * h.CrateFar; Structure? depot = null; var dd = float.MaxValue;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || s.Doomed) continue; var does = KindOf(s).Does; if (does is not (Purpose.Headquarters or Purpose.Depot or Purpose.Crate)) continue; var d = Vector2.DistanceSquared(front, new(s.X, s.Z));
            if (does == Purpose.Crate && d < far2) return; // a crate of ours lies near the front already
            if (!AmmoThere(s, 7)) continue; if (d < far2) return; // a store with ammunition is near enough
            if (does == Purpose.Depot && d < dd) { dd = d; depot = s; }
        }
        if (depot is null) return; var runner = -1; var rd = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Aide != 2 || q.Trade != Trade.Soldiers || q.Band >= 0 || q.Truck >= 0 || OnErrand(k) || Standing(q) < CrateTeam || LiftOfSquad(k) >= 0) continue;
            var d = (q.X - depot.X) * (q.X - depot.X) + (q.Z - depot.Z) * (q.Z - depot.Z); if (d < rd) { rd = d; runner = k; }
        }
        if (runner < 0) return; var back = new Vector2(w.Ship.X, w.Ship.Z) - front; var l = back.Length(); var spot = l < 1 ? front : front + back / l * MathF.Min(h.CrateBehind, l);
        m.Crate = runner; m.CrateId = _b[_squads[runner].First].Id; m.CrateStage = 1; m.CrateSince = now; m.CrateX = spot.X; m.CrateZ = spot.Y;
        HumanDecide(runner, new Told(OrderKind.Fetch, runner, 7, What: depot.Number)); // X = 7: every kind of ammunition it takes
    }

    private void EndCrate() { var m = _humans; if (m.Crate >= 0) HandBack(m.Crate); m.Crate = -1; m.CrateStage = 0; }

    // ---- Scouting: while no bug building is known, a squad goes to the nearest ground we have never seen beyond the influence edge, riding when it is far

    private void HumanScout()
    {
        var w = _w!; var m = _humans; var h = _d.HumanAi; var now = _tick; const float T = ISimView.TicksPerSecond;
        if (m.Scout >= 0)
        {
            var k = m.Scout; var q = _squads[k]; var at = new Vector2(q.X, q.Z); var goal = new Vector2(m.ScoutX, m.ScoutZ); var arrived = Vector2.DistanceSquared(at, goal) < h.ScoutThere * h.ScoutThere || HumansSaw(m.ScoutX, m.ScoutZ) || q.SeenN > 0;
            var riding = q.Truck >= 0 && IsVehicle(q.Truck); var waited = now - m.ScoutSince;
            if (waited > h.ScoutMost * T) { EndScout(riding); return; }
            switch (m.ScoutStage)
            {
                case 1: // boarding: once aboard and driving, the transport takes them there (Ferry)
                    if (riding && w.Rides[q.Truck - FirstTruck].Lift == Lift.Driving) { m.ScoutStage = 2; m.ScoutSince = now; HumanDecide(k, new Told(OrderKind.Move, k, m.ScoutX, m.ScoutZ)); }
                    else if (waited > h.BoardWait * T) { m.ScoutStage = 3; m.ScoutSince = now; HumanDecide(k, new Told(OrderKind.Move, k, m.ScoutX, m.ScoutZ)); } // no ride came: on foot
                    return;
                case 2: // riding: out where it is going, or where bugs are met
                    if (!riding) { m.ScoutStage = 3; if (!arrived) HumanDecide(k, new Told(OrderKind.Move, k, m.ScoutX, m.ScoutZ)); }
                    else if (arrived) { m.ScoutStage = 4; m.ScoutSince = now; HumanDecide(k, new Told(OrderKind.Unload, k)); }
                    return;
                case 4: if (!riding || waited > h.AlightWait * T) EndScout(riding); return; // getting out
                default: if (arrived) EndScout(riding); return; // walking
            }
        }
        if (now < m.ScoutNext || HumansKnowBugWorks()) return; m.ScoutNext = now + (int)(MathF.Max(1, h.ScoutEvery) * ISimView.TicksPerSecond);
        if (!ScoutGoal(out var to)) return; var pick = -1; var pd = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Aide == 0 || q.Trade != Trade.Soldiers || q.Band >= 0 || q.Truck >= 0 || OnErrand(k) || Standing(q) == 0 || LiftOfSquad(k) >= 0) continue;
            var d = Vector2.DistanceSquared(new(q.X, q.Z), to); if (d < pd) { pd = d; pick = k; }
        }
        if (pick < 0) return; m.Scout = pick; m.ScoutId = _b[_squads[pick].First].Id; m.ScoutSince = now; m.ScoutX = to.X; m.ScoutZ = to.Y;
        var truck = pd > h.RideFrom * h.RideFrom ? FreeTransport(_squads[pick]) : -1;
        if (truck >= 0) { m.ScoutStage = 1; HumanDecide(pick, new Told(OrderKind.Move, pick, _b[truck].X, _b[truck].Z, What: 2)); } // into the transport (Move What 2 on it)
        else { m.ScoutStage = 3; HumanDecide(pick, new Told(OrderKind.Move, pick, to.X, to.Y)); }
    }

    private void EndScout(bool riding)
    {
        var m = _humans; if (m.Scout < 0) return; var k = m.Scout; if (riding && m.ScoutStage != 4) { m.ScoutStage = 4; m.ScoutSince = _tick; HumanDecide(k, new Told(OrderKind.Unload, k)); return; } // out first
        HandBack(k); m.Scout = -1; m.ScoutStage = 0;
    }

    /// <summary>The nearest ground our side has never seen beyond the influence edge: rings round the ship (war.humanAi scoutRing apart, out to scoutReach times the half-width, scoutBearings spots each), the spot of the nearest ring that lies nearest the way to the bugs.</summary>
    private bool ScoutGoal(out Vector2 to)
    {
        var w = _w!; var h = _d.HumanAi; var ship = new Vector2(w.Ship.X, w.Ship.Z); var dir = HumanThreatDir(); to = default; var ring = MathF.Max(10, h.ScoutRing); var n = Math.Max(1, h.ScoutBearings);
        for (var r = ring; r < _g.Half * h.ScoutReach; r += ring)
        {
            var best = -2f;
            for (var b = 0; b < n; b++)
            {
                var a = b * MathF.Tau / n + r * 0.001f; var v = new Vector2(MathF.Sin(a), MathF.Cos(a)); var p = ship + v * r; if (!HumanOnMap(p, 60) || HumansSaw(p.X, p.Y) || InInfluence(p.X, p.Y)) continue;
                var lean = Vector2.Dot(v, dir); if (lean > best) { best = lean; to = p; }
            }
            if (best > -2) return true;
        }
        return false;
    }

    /// <summary>A transport of ours standing free (nobody aboard, nobody driving it by hand), the nearest to the squad. -1: none.</summary>
    private int FreeTransport(Squad q)
    {
        var w = _w!; var best = -1; var bd = float.MaxValue;
        for (var t = 0; t < TruckSlots; t++)
        {
            var i = FirstTruck + t; ref readonly var b = ref _b[i]; if (!b.Able || b.Side != Side.Humans || !Hauler(b) || w.Rides[t].Lift != Lift.None || Steered(i)) continue;
            var d = (b.X - q.X) * (b.X - q.X) + (b.Z - q.Z) * (b.Z - q.Z); if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // ---- Kit: one squad at a time walks to the fitting hall and is fitted there

    /// <summary>Once a fitting hall of ours stands: for each kit of the list that is unlocked, squads under Defend without it are fitted until many have it, one at a time: the squad is
    /// taken back, walked to the hall, the kit ordered for it (Make at the hall, X = its number + 1), and handed back once it carries it.</summary>
    private void HumanKits(HumanNameTable n)
    {
        var w = _w!; var m = _humans; var h = _d.HumanAi; var now = _tick; const float T = ISimView.TicksPerSecond;
        if (m.Fit >= 0)
        {
            var q = _squads[m.Fit]; var hall = Find(m.FitHall); var bit = 1 << m.FitKit;
            if ((KitsOf(q) & bit) != 0) { HandBack(m.Fit); m.Fit = -1; m.FitKit = -1; return; } // fitted
            if (hall is not { Ruin: false } || now - m.FitSince > h.FitMost * T || (KitsWaiting(m.Fit) & bit) == 0 && now - m.FitSince > (MathF.Max(0, m.Seat.Delay) + h.FitWait) * T)
            {
                if (hall is { Ruin: false }) for (var i = 0; i < hall.Queue.Count && i < hall.For.Count; i++) if (hall.For[i] == m.Fit && hall.Queue[i] == m.FitKit) { HumanDecide(KeyUnkit, new Told(OrderKind.Unmake, hall.Number, What: i)); break; }
                m.Seat.Forget(KeyKit); HandBack(m.Fit); m.Fit = -1; m.FitKit = -1; return; // the hall fell, it was refused, or it never came: given up (a kit order still in its seat never lands)
            }
            if (!AtHall(hall!, q) && now - m.FitSent > h.FitResend * T) { m.FitSent = now; HumanDecide(m.Fit, new Told(OrderKind.Move, m.Fit, hall!.X, hall.Z)); }
            return;
        }
        Structure? at = null; var ad = float.MaxValue; foreach (var s in w.Buildings) { if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Fitting) continue; var d = (s.X - w.Ship.X) * (s.X - w.Ship.X) + (s.Z - w.Ship.Z) * (s.Z - w.Ship.Z); if (d < ad) { ad = d; at = s; } }
        if (at is null || HumanPending(KeyUnkit)) return;
        if (at.Queue.Count > 0) { HumanDecide(KeyUnkit, new Told(OrderKind.Unmake, at.Number, What: 0)); return; } // no fitting is going on, so a kit waiting there is one given up: taken off
        for (var e = 0; e < n.Kits.Length; e++)
        {
            var kit = n.Kits[e]; if (kit < 0 || !Unlocked(_d.Kits[kit].Needs) || !HumanAfford(_d.Kits[kit].Cost) /* v0.3.6 (v036-minds, D05): what its outlines are owed comes first */) continue; var bit = 1 << kit; var have = 0; var pick = -1; var pd = float.MaxValue;
            for (var k = 0; k < Infantry; k++)
            {
                var q = _squads[k]; if (q.Used == 0 || q.Able == 0 || q.Trade != Trade.Soldiers) continue; if ((KitsOf(q) & bit) != 0) { have++; continue; }
                if (q.Aide != 1 || q.Band >= 0 || q.Truck >= 0 || OnErrand(k) || !KitFits(q, kit)) continue; var d = (q.X - at.X) * (q.X - at.X) + (q.Z - at.Z) * (q.Z - at.Z); if (d < pd) { pd = d; pick = k; }
            }
            if (have >= n.KitsMany[e] || pick < 0) continue;
            m.Fit = pick; m.FitId = _b[_squads[pick].First].Id; m.FitKit = kit; m.FitHall = at.Number; m.FitSince = m.FitSent = now;
            HumanDecide(pick, new Told(OrderKind.Move, pick, at.X, at.Z)); HumanDecide(KeyKit, new Told(OrderKind.Make, at.Number, pick + 1, What: kit)); return;
        }
    }

    /// <summary>A decision under this key is still waiting in its seat.</summary>
    private bool HumanPending(int key) { var seat = _humans.Seat; for (var k = 0; k < seat.Count; k++) if (seat.Pending[(seat.Head + k) % Seat.Ring].Group == key) return true; return false; }

    /// <summary>KitWhyNot's test without its words: soldiers, the kit not carried nor waiting, a free slot, riflemen enough for a swap, an engineer for charges.</summary>
    private bool KitFits(Squad q, int kit)
    {
        if (q.Able == 0 || q.Trade != Trade.Soldiers || q.Spare && q.Used == 0) return false; var has = KitsOf(q) | KitsWaiting(q.I); if ((has & 1 << kit) != 0 || System.Numerics.BitOperations.PopCount((uint)has) >= Math.Max(0, _d.Kit.Slots)) return false;
        var d = _d.Kits[kit]; if (d.Swap is not null) { var riflemen = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Act != Act.Dead && _b[i].Role == Role.Rifleman) riflemen++; if (riflemen < Math.Max(1, d.Many)) return false; }
        if (d.Charges > 0) { var engineer = false; for (var i = q.First; i < q.First + q.Count; i++) engineer |= _b[i].Act != Act.Dead && _b[i].Role == Role.Engineer; if (!engineer) return false; }
        return true;
    }
}
