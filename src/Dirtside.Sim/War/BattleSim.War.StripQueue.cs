using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hangar, issue 77, second half; docs/v0310/20-aircraft-plan.md 3.3, 4.5 and 4.6): an aircraft's way out of its bay and off the ground, and who goes first on the strip.
// Out: out of the bay to its apron. One that rises straight up leaves from there. A Sparrow waits there for its turn, goes along the lane toward where its run begins, waits there beside the strip, rolls onto it as
// soon as the one before has begun its run (so they start airstrip.gap apart), turns, and runs. Its turn (MayLane): never while one comes in or stands in the way, as the lane and the link are too narrow for two, and in the order of
//   1 coming in hurt or out of coal; 2 coming in that waited craft.before seconds; 3 going out for something the player ordered; 4 coming in; 5 going out for anything else (Keep up).
// One told to leave and then stopped (strip cut, blocked) goes back to its bay, and CraftStays says so. One ready Sparrow stands beside the strip's head, off the plate, where no lane is and the ground is level (Beside).
// The tracks that come after call SendsOut, and ask LeavesIn. One thread; nothing is made.
public sealed partial class BattleSim
{
    private const float LinkAt = 7.5f; // the middle of the link between strip and lane, metres from the home end (the model's)

    private static bool GoesOut(CraftGoes g) => g is >= CraftGoes.Out and <= CraftGoes.Beside;
    private static bool GoesInside(CraftGoes g) => g is >= CraftGoes.Along and <= CraftGoes.Back;
    /// <summary>It is between its apron and its run: on the lane, beside the strip to roll, or on the plate.</summary>
    private static bool OnItsWayOut(CraftGoes g) => g is CraftGoes.OutLane or CraftGoes.OutHold or CraftGoes.OutOn or CraftGoes.ToBeside;

    /// <summary>For strike (78), cover, lift and asks: aircraft k, on the ground, is to leave for x, z; there it circles or hangs (SendCraft's way). called: for something the player ordered; else (Keep up) it lets
    /// everybody before it. It needs coal, its engines and craft.hurtHome of its health, not its whole load: whoever sends it looks at Load, Passes and Belts. What is being done to it stops. False: it can't. From the next
    /// tick CraftSlot.Goes says where it is; if it can't get off after all CraftStays is called, its Task is emptied and it goes back. Asked again on its way, it only changes where to.</summary>
    private bool SendsOut(int k, float x, float z, bool called)
    {
        if ((uint)k >= (uint)_craft.Length) return false; ref var c = ref _craft[k]; if (c.Number == 0 || Aloft(c) || Downed(c.Doing) || c.Doing == CraftDoing.Rolling || GoesInside(c.Goes) || c.Goes == CraftGoes.Aside || !c.Coal || c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome) return false;
        if (!GoesOut(c.Goes) || c.Beside || c.Goes == CraftGoes.Beside) { c.OutSince = _tick * Dt; c.Held = 0; } c.Over = false; c.ThenX = x; c.ThenZ = z; c.Called = called; c.Beside = false; if (c.Goes == CraftGoes.Beside) { c.Goes = CraftGoes.OutHold; return true; } if (GoesOut(c.Goes)) return true;
        var h = HangarAt(c.Hangar); if (h >= 0 && InBay(c, _hangars[h])) { LeavesBay(k, h); return true; } if (!NeedsRun(CraftKindOf(c))) return SendCraft(k, x, z); if (StripAt(c.Strip) < 0) return false; c.Goes = CraftGoes.OutHold; return true;
    }
    private void LeavesBay(int k, int h) { ref var c = ref _craft[k]; c.Held = 0; JobStops(ref _bays[h * 2 + c.Bay], HangarOf(h)); c.Strip = _hangars[h].Strip; c.Goes = CraftGoes.Out; c.Why = c.Wait = CraftWhy.None; }

    /// <summary>The seconds until aircraft k is off the ground if it is sent now, the strip being free (what is still to be loaded: ReadyIn). Nobody's turn is looked at.</summary>
    private float LeavesIn(int k) => LeavesIn(_craft[k]);
    /// <summary>The same for an aircraft as it will be (v0310-strike: with another load under it).</summary>
    private float LeavesIn(in CraftSlot c)
    {
        if (c.Number == 0) return float.MaxValue; if (Aloft(c)) return 0; var a = CraftKindOf(c); var taxi = MathF.Max(0.5f, _d.Craft.Taxi); var h = HangarAt(c.Hangar); var bay = h >= 0 && InBay(c, _hangars[h]); var t = bay ? (ApronOut - ParkAt(c.Kind)) / taxi : 0; if (!NeedsRun(a)) return t;
        var s = StripAt(c.Strip); if (s < 0) return float.MaxValue; StripFrom(_strips[s], c.X, c.Z, out var at, out var aside, out _); if (!RunsFrom(c, a, s, aside >= 0 ? 1 : -1, at, out var enter, out _, out _)) return float.MaxValue;
        if (bay || c.Goes is CraftGoes.Out or CraftGoes.OutApron) t += ((_d.Hangar.Apron + _d.Hangar.Lane) / 2 + MathF.Abs(at - enter)) / taxi + 3; else if (c.Goes == CraftGoes.OutLane) t += MathF.Abs(at - enter) / taxi; return t + HangarLane.Mid / taxi + 4 + RollsFor(c, a);
    }
    /// <summary>The seconds of its run.</summary>
    private static float RollsFor(in CraftSlot c, BattleData.AircraftData a) => 2 * RunOf(c, a) / LiftOff(c, a);
    private float RunNeeds(in CraftSlot c) => Heavy(c) ? _d.Airstrip.Full : _d.Airstrip.Light;

    /// <summary>Where the run of Sparrow c on strip s would begin and end (metres), if it comes along the lane on that side: enter is where it leaves the lane; with no lane beside it, at, where it stands. False: not
    /// enough of it is whole and open for what it carries.</summary>
    private bool RunsFrom(in CraftSlot c, BattleData.AircraftData a, int s, int side, float at, out float enter, out float from, out float to)
    {
        ref readonly var t = ref _strips[s]; enter = from = to = 0; StripRun(t, out var r0, out var r1); var roll = RunOf(c, a) + 1; var need = MathF.Max(roll, RunNeeds(c)); if (r1 - r0 < need - 0.5f || (t.Open & 3) == 0) return false;
        var home = (t.Open & 2) == 0; var first = home ? r0 + need : r0; if (!LaneRound(t, side, PieceAt(t, at), first, out enter)) enter = at; // as StripAsk: outward if the far end is open
        if (home) { from = enter >= r0 + roll && enter <= first ? enter : first; to = from - roll; } else { from = enter >= r0 && enter + roll <= r0 + need ? enter : first; to = from + roll; } return true;
    }

    // ---- Who goes first

    /// <summary>Its place in the order above: 0 to 4.</summary>
    private int StripRank(in CraftSlot c)
    {
        if (!Aloft(c)) return c.Called ? 2 : 4; return c.EnginesOut != 0 || c.Hp < CraftKindOf(c).Health * _d.Craft.HurtHome || c.Held >= _d.Craft.Hold ? 0 : c.Held >= _d.Craft.Before ? 1 : 3;
    }
    /// <summary>It circles and waits for nothing but its turn.</summary>
    private bool WaitsToLand(in CraftSlot c) => c.Home && Aloft(c) && c.Aim != CraftAim.Land && c.Wait is CraftWhy.StripBusy or CraftWhy.StripPeople && NeedsRun(CraftKindOf(c));

    /// <summary>Sparrow k on its apron may go onto the lane to strip s now. One that has the strip to come down, but is far out and comes after k in the order, goes round once more if k is off before it would touch.</summary>
    private bool MayLane(int k, int s)
    {
        ref readonly var c = ref _craft[k]; var number = _strips[s].Number; var rank = StripRank(c); var gives = 0; StripFrom(_strips[s], c.X, c.Z, out _, out var aside, out _); var side = aside < 0 ? -1 : 1;
        for (var j = 0; j < _craft.Length; j++)
        {
            ref readonly var o = ref _craft[j]; if (j == k || o.Number == 0 || Downed(o.Doing)) continue; if (!Aloft(o) && (o.Goes == CraftGoes.Aside || o.Goes == CraftGoes.Nowhere && o.Aim == CraftAim.Stay) && BlocksStrip(_strips[s], o, o.Goes == CraftGoes.Aside, side) && !(HangarAt(o.Hangar) is var h and >= 0 && InBay(o, _hangars[h]))) return false; // on the plate or in this lane, whoever it is: it makes room first (BaysGiven). Not one in its bay, just past this strip's end: it is in nobody's way
            if (o.Strip != number) continue; var a = CraftKindOf(o); if (o.Goes is CraftGoes.Along or CraftGoes.Cross or CraftGoes.Lane) return false; if (!NeedsRun(a)) continue;
            if (o.Aim == CraftAim.Land) { if (!GivesWay(o, a, k)) return false; gives = o.Number; continue; }
            if (WaitsToLand(o) && StripRank(o) < rank || o.Goes == CraftGoes.OutApron && (StripRank(o) < rank || StripRank(o) == rank && (o.OutSince < c.OutSince || o.OutSince == c.OutSince && j < k))) return false;
        }
        if (gives != 0) StripLeft(s, gives); return true;
    }
    /// <summary>o is coming down, after Sparrow k in the order and so far out still that k is off before it would touch: it may go round once more.</summary>
    private bool GivesWay(in CraftSlot o, BattleData.AircraftData a, int k) => o.Aim == CraftAim.Land && o.Leg != 2 && StripRank(o) > StripRank(_craft[k]) && TouchesIn(o, a) >= LeavesIn(k) + 2;
    /// <summary>Another one has its turn on the strip aircraft c stands at: the queue moves, and c isn't stuck.</summary>
    private bool OthersTurn(in CraftSlot c) => StripAt(c.Strip) is var s and >= 0 && _strips[s].Rolls != 0 && _strips[s].Rolls != c.Number;

    /// <summary>Sparrow k, coming home, may have strip number strip: not while one is on its way out to it, nor before one that comes first.</summary>
    partial void CraftMayLand(int k, int strip, ref bool may)
    {
        ref readonly var c = ref _craft[k]; var number = _strips[strip].Number; var rank = StripRank(c);
        for (var j = 0; j < _craft.Length && may; j++)
        {
            ref readonly var o = ref _craft[j]; if (j == k || o.Number == 0 || Downed(o.Doing)) continue;
            if (o.Strip == number && (OnItsWayOut(o.Goes) || o.Goes == CraftGoes.OutApron && StripRank(o) < rank)) may = false;
            else if (WaitsToLand(o) && StripAt(o.Strip) == strip && (StripRank(o) < rank || StripRank(o) == rank && (o.Held > c.Held || o.Held == c.Held && j < k))) may = false;
        }
    }

    /// <summary>StepHangars, once a second, for each strip: one that comes in and can't wait (rank 0) gets it from one that is still far out and can.</summary>
    private void UrgentFirst(int s)
    {
        if (CraftAt(_strips[s].Rolls) is not (var k and >= 0) || _craft[k].Aim != CraftAim.Land || _craft[k].Leg != 0 || StripRank(_craft[k]) == 0 || TouchesIn(_craft[k], CraftKindOf(_craft[k])) < _d.Airstrip.Lamp) return;
        for (var j = 0; j < _craft.Length; j++) if (j != k && _craft[j].Number != 0 && WaitsToLand(_craft[j]) && StripAt(_craft[j].Strip) == s && StripRank(_craft[j]) == 0) { StripLeft(s, _craft[k].Number); return; }
    }

    // ---- The way out

    /// <summary>GoesIn, for one on its way out, when it has come to its last point.</summary>
    private void StepsOut(int k, ref CraftSlot c)
    {
        var a = CraftKindOf(c); var taxi = MathF.Max(0.5f, _d.Craft.Taxi); Vector2 to; if (c.Goes == CraftGoes.Beside) { c.Doing = CraftDoing.Parked; return; } if (c.Goes == CraftGoes.OutApron) c.Held = 0; else if (c.Goes == CraftGoes.Out || !OthersTurn(c)) c.Held += Dt; if (c.Held >= _d.Craft.Before) { c.Held = 0; StaysHere(k, c.Wait == CraftWhy.StripPeople ? CraftWhy.StripPeople : CraftWhy.StripBusy); return; } // stuck out there it would keep those who come in from landing
        if (c.Goes == CraftGoes.Out)
        {
            var h = HangarAt(c.Hangar); if (h < 0) { c.Goes = CraftGoes.OutApron; return; } to = BayPoint(_hangars[h], c.Bay, ApronOut); if (Dist(c.X, c.Z, to.X, to.Y) < 0.5f) { c.Goes = CraftGoes.OutApron; return; }
            if (CraftAt(_bays[h * 2 + 1 - c.Bay].Craft) is var j and >= 0 && _craft[j].Goes is CraftGoes.Apron or CraftGoes.Back || CraftStands(k, to.X, to.Y, a.Long / 2)) return; if (!InItsWay(k, to.X, to.Y)) TaxiCraft(k, to.X, to.Y); return; // the other one turns there, or comes down there
        }
        if (!NeedsRun(a)) { c.Goes = CraftGoes.Nowhere; SendCraft(k, c.ThenX, c.ThenZ); return; }
        var s = StripAt(c.Strip); if (s < 0) { StaysHere(k, CraftWhy.NoStrip); return; } ref readonly var t = ref _strips[s]; StripFrom(t, c.X, c.Z, out var at, out var aside, out _); var side = aside >= 0 ? 1 : -1; float enter = 0, from = 0, end = 0;
        if (c.Goes is CraftGoes.OutApron or CraftGoes.OutLane or CraftGoes.OutHold && !RunsFrom(c, a, s, side, at, out enter, out from, out end)) { StaysHere(k, CraftWhy.StripCut); return; }
        switch (c.Goes)
        {
            case CraftGoes.OutApron:
                if ((_tick + k) % 10 != 0) return; if (!LaneSound(s, side, PieceAt(t, at), PieceAt(t, enter))) { StaysHere(k, CraftWhy.StripCut); return; } if (!MayLane(k, s)) { c.Wait = CraftWhy.StripBusy; return; } c.Wait = CraftWhy.None; c.Goes = CraftGoes.OutLane; return;
            case CraftGoes.OutLane:
                if (!LaneSound(s, side, PieceAt(t, at), PieceAt(t, enter))) { StaysHere(k, CraftWhy.StripCut); return; } LanePlace(s, side, MathF.Abs(MathF.Abs(aside) - HangarLane.Mid) > 0.6f ? at : enter, out to.X, out _, out to.Y); // onto the lane first, then along it
                if (MathF.Abs(MathF.Abs(aside) - HangarLane.Mid) <= 0.6f && MathF.Abs(at - enter) < 0.5f) { c.Goes = CraftGoes.OutHold; return; } if (!InItsWay(k, to.X, to.Y)) TaxiCraft(k, to.X, to.Y); return;
            case CraftGoes.OutHold:
            {
                if ((_tick + k) % 4 != 0) return; var now = _tick * Dt;
                if (c.Beside) { if (!BesideStill(c, a, s, out var place) || NeverThere(k, c.RunX, c.RunZ)) { StaysHere(k, CraftWhy.StripBusy); return; } if (StripTaken(s, c.Number, false, now, MathF.Min(at, place) - 8, MathF.Max(at, place) + 8, now + Dist(c.X, c.Z, c.RunX, c.RunZ) / taxi + 4)) c.Goes = CraftGoes.ToBeside; return; }
                var across = (MathF.Abs(aside) + MathF.Abs(from - at)) / taxi + 4; var says = StripAsk(s, c.Number, false, RunNeeds(c), RunOf(c, a), now + across, out _, out _); c.Wait = says == StripSays.People ? CraftWhy.StripPeople : CraftWhy.StripBusy;
                if (says == StripSays.Taken && CraftAt(t.Rolls) is var lands and >= 0 && GivesWay(_craft[lands], CraftKindOf(_craft[lands]), k)) { StripLeft(s, t.Rolls); return; } // one that stood ready beside the strip never asked MayLane: it has its turn at the next look
                var goes = says is StripSays.Fine or StripSays.People && RunTaken(s, c, a, now + across, from, end) // people walk off when the lamp goes red; it looks again before it rolls
                    || says == StripSays.Taken && CraftAt(t.Rolls) is var r and >= 0 && _craft[r].Doing == CraftDoing.Rolling && PlateStands(t, c.Number, from - 10, from + 10) == StripSays.Fine; // the one before has begun its run: onto the plate behind it
                if (goes) { StripPlace(t, from, 0, out c.RunX, out _, out c.RunZ); c.RunBack = end < from; c.Goes = CraftGoes.OutOn; c.Wait = CraftWhy.None; } else if (says is StripSays.Cut or StripSays.Short or StripSays.Blocked or StripSays.NoStrip) StaysHere(k, CraftWhy.StripCut); return;
            }
            case CraftGoes.OutOn:
            {
                if (Dist(c.X, c.Z, c.RunX, c.RunZ) > 0.5f) { if (!InItsWay(k, c.RunX, c.RunZ)) TaxiCraft(k, c.RunX, c.RunZ); return; } var yaw = MathF.Atan2(t.ToX - t.X, t.ToZ - t.Z) + (c.RunBack ? MathF.PI : 0); if (MathF.Abs(Angle(c.Yaw, yaw)) > 0.05f) { AimCraft(ref c, CraftAim.Winch, c.X, c.Z, MathF.IEEERemainder(yaw, MathF.Tau)); return; } // it turns where it stands
                if ((_tick + k) % 4 != 0) return; var now = _tick * Dt; var roll = RunOf(c, a) + 1; from = at; end = c.RunBack ? at - roll : at + roll; var says = StripAsk(s, c.Number, false, RunNeeds(c), RunOf(c, a), now, out _, out _); c.Wait = says == StripSays.People ? CraftWhy.StripPeople : CraftWhy.StripBusy;
                if (says == StripSays.People) { RunTaken(s, c, a, now + 1, from, end); return; } if (says is StripSays.Cut or StripSays.Short or StripSays.Blocked or StripSays.NoStrip || says == StripSays.Fine && !StripSound(s, from, end)) { StaysHere(k, CraftWhy.StripCut); return; }
                if (says != StripSays.Fine || !StripTaken(s, c.Number, false, now, from, end, now + RollsFor(c, a))) return; StripPlace(t, end, 0, out var ex, out _, out var ez); c.Goes = CraftGoes.Nowhere; if (!RollCraft(k, c.X, c.Z, ex, ez, c.ThenX, c.ThenZ)) StaysHere(k, CraftWhy.StripCut); return;
            }
            case CraftGoes.ToBeside:
            {
                if (!BesideStill(c, a, s, out var metre) || NeverThere(k, c.RunX, c.RunZ)) { StaysHere(k, CraftWhy.StripBusy); return; } if (Dist(c.X, c.Z, c.RunX, c.RunZ) > 0.5f) { if (!InItsWay(k, c.RunX, c.RunZ)) TaxiCraft(k, c.RunX, c.RunZ); return; } // a wreck lies in its way now: not for a minute
                StripPlace(t, metre, 0, out var mx, out _, out var mz); var yaw = MathF.Atan2(mx - c.X, mz - c.Z); if (MathF.Abs(Angle(c.Yaw, yaw)) > 0.05f) { AimCraft(ref c, CraftAim.Winch, c.X, c.Z, yaw); return; } StripLeft(s, c.Number); c.Goes = c.Beside ? CraftGoes.Beside : CraftGoes.OutHold; return; // nose to the strip; or it was called meanwhile
            }
        }
    }

    /// <summary>StripTaken for a run from metre from to end that begins at battle second at: the lamps are red over all StripAsk looks at for it, so whoever stands in its way there leaves (LeavesPlate).</summary>
    private bool RunTaken(int s, in CraftSlot c, BattleData.AircraftData a, float at, float from, float end) { StripRun(_strips[s], out var r0, out _); return StripTaken(s, c.Number, false, at, MathF.Min(r0, MathF.Min(from, end)), MathF.Max(r0 + MathF.Max(RunNeeds(c), RunOf(c, a)), MathF.Max(from, end)), at + RollsFor(c, a)); }

    /// <summary>It can't get off after all: it lets go of the strip, whoever sent it is told, and it goes back to its bay (BaysGiven); out of the way first if others behind it are on their way out. The load its bay was asked for once
    /// (BaySlot.Want) isn't kept for it any longer, unless a line still waits for that.</summary>
    private void StaysHere(int k, CraftWhy why)
    {
        ref var c = ref _craft[k]; LetStripGo(c); c.Aim = CraftAim.Stay; c.Speed = 0; StopsHere(ref c); var told = c.Called; c.Called = c.Beside = c.Over = false; c.Held = 0; c.Why = why; c.Wait = CraftWhy.None; if (told || c.Task != CraftTask.None) CraftStays(k, why); NoTask(ref c);
        if (_strike[k].Call == 0 && BayOf(k) is var b and >= 0) _bays[b].Want = CraftLoad.Crew; if (!Aloft(c) && LaneTaken(c.Strip)) GoesAside(k);
    }
    /// <summary>For strike (78), cover, lift and asks (one implementation, in strike's file): aircraft k was sent (SendsOut) and can't leave: why. Its Task and Call are emptied right after.</summary>
    partial void CraftStays(int k, CraftWhy why);

    // ---- One ready beside the strip

    /// <summary>Where Sparrow k waits beside strip s: at a metre from which its run can begin, off the plate, where no lane lies or will lie, on level ground with nothing built or lying there, and its way over the plate free; the nearest to
    /// metre enter, where it leaves the lane on side lane. False: there is none now, and it waits in its bay.</summary>
    private bool BesidePlace(int k, int s, float enter, int lane, out Vector2 place)
    {
        ref readonly var c = ref _craft[k]; ref readonly var t = ref _strips[s]; place = default; var a = CraftKindOf(c); StripRun(t, out var r0, out var r1); var roll = RunOf(c, a) + 1; var need = MathF.Max(roll, RunNeeds(c)); if (r1 - r0 < need - 0.5f || (t.Open & 3) == 0) return false;
        float from = r0, to = r0 + need - roll; if ((t.Open & 2) == 0) { from = r0 + roll; to = r0 + need; } from = MathF.Max(from, a.Wide / 2); if (to < from) return false; enter = Math.Clamp(enter, from, to); LanePlace(s, lane, enter, out var x0, out _, out var z0); const float Step = 8; var most = (int)((to - from) / Step) + 1; uint right = LaneToBe(t, 1), left = LaneToBe(t, -1); // as RunsFrom
        for (var m = 0; m <= most; m++) for (var way = m == 0 ? 1 : -1; way <= 1; way += 2) for (var n = 0; n < 2; n++)
        {
            var metre = enter + way * m * Step; var side = n == 0 ? -lane : lane; if (metre < from || metre > to || !NoLaneBy(side > 0 ? right : left, t, metre, a.Long / 2 + PastLaneEnd)) continue; StripPlace(t, metre, side * ClearOf(c), out place.X, out _, out place.Y); if (!RollShut(k, x0, z0, place.X, place.Y, float.MaxValue, true) && HullFits(k, t, metre, side, FlatWithin)) return true;
        }
        return false;
    }
    /// <summary>The place Sparrow c was given beside strip s (RunX, RunZ) will still do: no lane lies there now, and its run can begin there. metre: where that is.</summary>
    private bool BesideStill(in CraftSlot c, BattleData.AircraftData a, int s, out float metre)
    {
        ref readonly var t = ref _strips[s]; StripFrom(t, c.RunX, c.RunZ, out metre, out var aside, out _); var side = aside < 0 ? -1 : 1; return MathF.Abs(MathF.Abs(aside) - ClearOf(c)) < 1 && NoLaneBy(LaneToBe(t, side), t, metre, a.Long / 2 + PastLaneEnd) && RunsFrom(c, a, s, side, metre, out _, out var from, out _) && MathF.Abs(from - metre) < 1;
    }

    /// <summary>StepHangars, once a second, for each strip: one ready Sparrow, the one with the shortest way, goes to wait beside its head, and stays there until it is sent. It goes back in when something is left to do to it,
    /// when the strip is cut, or when Bomber bugs our side sees are near.</summary>
    private void BesideTurn(int s)
    {
        ref readonly var t = ref _strips[s]; var bombers = BombersNear(t.X, t.Z);
        for (var k = 0; k < _craft.Length; k++)
        {
            ref var c = ref _craft[k]; if (c.Number == 0 || c.Strip != t.Number || !c.Beside && c.Goes != CraftGoes.Beside) continue; if (bombers && c.Goes == CraftGoes.Beside && RaidLeaves(k)) return; /* v0310-asks: off the ground, rather than into its bay */ if (c.Goes == CraftGoes.Beside && (bombers || !AllDone(k) || !BesideStill(c, CraftKindOf(c), s, out _) || Dist(c.X, c.Z, c.RunX, c.RunZ) > 3 /* a lane is laid there now, or the strip grew or was cut: another place */)) { c.Goes = CraftGoes.Nowhere; c.Beside = false; } return;
        }
        if (bombers || (_tick / ISimView.TicksPerSecond + s) % 5 != 0) return; var best = -1; var least = float.MaxValue; float leaves = 0; var beside = 0;
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Hp <= 0 || c.Strip != t.Number || c.Task != CraftTask.None || !NeedsRun(CraftKindOf(c)) || HangarAt(c.Hangar) is not (var h and >= 0) || !InBay(c, _hangars[h]) || HangarOf(h) is not { Doomed: false, Alight: <= 0 } || _bays[h * 2 + c.Bay].State != BayState.Ready) continue; var a = CraftKindOf(c);
            StripFrom(t, c.X, c.Z, out var at, out var aside, out _); var side = aside >= 0 ? 1 : -1; if (!RunsFrom(c, a, s, side, at, out var enter, out _, out _) || !LaneSound(s, side, PieceAt(t, at), PieceAt(t, enter)) || MathF.Abs(at - enter) >= least) continue; least = MathF.Abs(at - enter); best = k; leaves = enter; beside = side;
        }
        if (best < 0 || !BesidePlace(best, s, leaves, beside, out var place)) return; ref var b = ref _craft[best]; b.RunX = place.X; b.RunZ = place.Y; b.Beside = true; b.Called = false; b.OutSince = _tick * Dt; LeavesBay(best, HangarAt(b.Hangar));
    }

    /// <summary>A Bomber bug in the air within 1,500 m of x, z that our side sees.</summary>
    private bool BombersNear(float x, float z)
    {
        if (MournerKind < 0) return false; foreach (var q in _houses) { if (q.Used == 0 || !FlightHouse(q)) continue; for (var i = q.First; i < q.First + q.Used; i++) { ref readonly var b = ref _b[i]; if (b.Able && Flies(i) && Dist(b.X, b.Z, x, z) < _d.Hangar.Bombers && _w!.Sight.Watched(b.X, b.Z)) return true; } } return false;
    }

    // ---- Coming home with no turn, or no strip

    /// <summary>HomeStep, each tick it can't come down yet: it burns its coal. After craft.hold seconds it has none left and goes first.</summary>
    private static void StillUp(ref CraftSlot c) => c.Held += Dt;

    /// <summary>HomeStep, for one that rolls. With a load for which no strip is long enough now, but one is without it, it lets it go (unarmed, as a hurt one does: CraftHurt).</summary>
    private void LoadTooHeavy(ref CraftSlot c, BattleData.AircraftData a)
    {
        if (!Heavy(c) || AnyStrip(LandRoll(c, a)) >= 0 || AnyStrip(MathF.Max(20, a.RollLight) * _d.Craft.LandRoll) < 0) return; c.Load = CraftLoad.Crew; c.Passes = 0;
    }

    /// <summary>HomeStep, for one that rolls: craft.dry seconds after its coal ran out it comes down whatever the strip is like: on the longest sound run if that is half of what it needs, rolling on over its end, where
    /// holes hurt it by its speed (OnWheels); else beside the strip, and it is lost. True: it is being dealt with here.</summary>
    private bool ComesDownDry(int k)
    {
        ref var c = ref _craft[k]; if (c.Held < _d.Craft.Hold + _d.Craft.Dry) return false; var a = CraftKindOf(c); var now = _tick * Dt;
        if (c.Aim == CraftAim.Land) { if (c.Leg < 2 && StripAt(c.Strip) is var on and >= 0) { StripFrom(_strips[on], c.AimX, c.AimZ, out var x0, out _, out _); StripFrom(_strips[on], c.AimToX, c.AimToZ, out var x1, out _, out _); var left = TouchesIn(c, a); StripTaken(on, c.Number, true, now + left, x0, x1, now + left + RollsOut(c, a)); } return true; }
        if ((_tick + k) % ISimView.TicksPerSecond != 0) return true; var need = LandRoll(c, a); var s = -1; float from = 0, to = 0; for (var j = 0; j < _strips.Length; j++) { if (_strips[j].Number == 0) continue; StripRun(_strips[j], out var r0, out var r1); if (r1 - r0 < need * 0.5f || s >= 0 && r1 - r0 <= to - from) continue; s = j; from = r0; to = r1; }
        if (s >= 0)
        {
            ref readonly var t = ref _strips[s]; StripFrom(t, t.X, t.Z, out _, out _, out var length); float r0 = from, r1 = to, x = 0, z = 0, tx = 0, tz = 0; var can = false;
            for (var way = 0; way < 2 && !can; way++) { (from, to) = way == 0 ? (r1, MathF.Max(0, r1 - need)) : (r0, MathF.Min(length, r0 + need)); StripPlace(t, from, 0, out x, out _, out z); StripPlace(t, to, 0, out tx, out _, out tz); can = CanComeIn(a, new(x, z), new(tx, tz)); } // toward the home end if the map lets it; it always touches on what is whole
            if (can)
            {
                if (t.Rolls != 0 && t.Rolls != c.Number) { if (CraftAt(t.Rolls) is var o and >= 0 && _craft[o].Aim == CraftAim.Land && _craft[o].Leg == 0) StripLeft(s, t.Rolls); else return true; } if (now < t.NextAt) return true; // in a moment
                LetStripGo(c); c.Strip = t.Number; c.Wait = CraftWhy.None; LandCraft(k, x, z, tx, tz); var left = TouchesIn(c, a); StripTaken(s, c.Number, true, now + left, from, to, now + left + RollsOut(c, a)); return true;
            }
        }
        c.Why = CraftWhy.NoStrip; c.Hp = 0; return true; // StepCraft loses it in the next tick: it glides down near the strip
    }

    // ---- Wrecks in the way

    /// <summary>StepHangars, once a second: a wreck on a lane, an apron or a hangar's floor is marked to be cleared, as one on the plate is (StripWrecks).</summary>
    private void YardWrecks()
    {
        if (_w!.WreckCount == 0) return; var list = _w.Wrecks; for (var r = 0; r < list.Length; r++)
        {
            if (!list[r].Used || list[r].Doomed) continue; var half = MathF.Max(2, LiesHalf(r)); var off = false;
            for (var k = 0; k < _strips.Length && !off; k++) { ref readonly var t = ref _strips[k]; if (t.Number == 0 || (t.Right | t.Left) == 0) continue; StripFrom(t, list[r].X, list[r].Z, out var at, out var aside, out var length); off = at > -half && at < length + half && MathF.Abs(MathF.Abs(aside) - HangarLane.Mid) < HangarLane.Half + half && ((aside > 0 ? t.Right : t.Left) >> PieceAt(t, at) & 1) != 0; }
            for (var h = 0; h < _hangars.Length && !off; h++) { ref readonly var g = ref _hangars[h]; if (g.Number == 0 || !g.Levelled) continue; HangarFrom(g, list[r].X, list[r].Z, out var u, out var v); off = MathF.Abs(u) < 15 + half && v > -_d.Hangar.Deep / 2 - half && v < _d.Hangar.Deep / 2 + _d.Hangar.Apron + half; }
            if (off) list[r].Doomed = true;
        }
    }
    /// <summary>A wreck lies within r metres of x, z.</summary>
    private bool WreckAt(float x, float z, float r) { if (_w!.WreckCount == 0) return false; var list = _w.Wrecks; for (var k = 0; k < list.Length; k++) if (list[k].Used && Dist(list[k].X, list[k].Z, x, z) < r + LiesHalf(k)) return true; return false; }
}
