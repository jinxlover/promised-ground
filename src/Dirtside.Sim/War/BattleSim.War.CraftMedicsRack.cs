using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>v0310-medics-lifter: what two of the team do with a stretcher inside their aircraft, one at a time. In: up the ramp with it and onto its rack. To: each from his seat to an end of the rack. Out: off the rack, down the
/// ramp, and turned about, so that they go on from there as any two bearers do. Kept in saves: append only.</summary>
internal enum RackOp : byte { None, In, To, Out }

// v0.3.10 (v0310-medics-lifter, issue 83): the stretchers of the medics' Lifter Mach 1, between the ground behind its ramp and its four racks. The moves at the rack are the clips' (docs/reports/v0310-clips.md: StretcherOnLow
// and the rest): the two men stand at its two ends and face each other, and both play the same clip, begun together. While they are on the ramp or inside they are aboard (Where 7), all three of them.
// Where each of the three is follows from the seconds since they began (TripMan.T, the same for all three) and nothing else, so each moves himself on his own thread (MedicMoves, from TripRides). When the next thing begins is
// decided on one thread (RackStep). Nothing is made.
public sealed partial class BattleSim
{
    /// <summary>TripMan.Way of those three: the rack, and which of them he is: 0 the one at its end toward the nose, 4 the one toward the tail, 8 the man on it.</summary>
    private const byte AtNose = 0, AtTail = 4, OnIt = 8;
    /// <summary>lifter.vehicle.json and the clips, m: a rack's middle; from there to each bearer; how far over the deck its poles lie, low and high. LineOut: the line they walk begins so far behind the ramp's foot; TurnsAt: the
    /// stretcher's middle, so far behind it, when they turn about on the ground.</summary>
    private const float RackF = -2.7f, RackStand = 1.47f, RackLow = 0.52f, RackHigh = 1.24f, LineOut = 6, TurnsAt = 1.6f;
    /// <summary>The clips' lengths, s; LinesUpLeast: the least they take to bring the stretcher round behind the ramp, however well it lies already.</summary>
    private const float OnLowLong = 2.57f, OnHighLong = 2.37f, OffLowLong = 2.47f, OffHighLong = 2.27f, LinesUpLeast = 0.2f;

    private float RackPaceNow => MathF.Max(0.3f, _d.MedicLift.RackPace); private float RackTurnNow => MathF.Max(0.1f, _d.MedicLift.RackTurn); private float SwingNow => MathF.Max(0.5f, _d.MedicLift.Swing);
    /// <summary>Between two bearers on foot (medics.gap), never more than at a rack.</summary>
    private float BearGap => Math.Clamp(_d.Medics.Gap, 1.5f, 2 * RackStand);

    /// <summary>The line the bearers walk: straight up the ramp, over to the rack's side, along it to its far end. Gives its length.</summary>
    private static float RackLine(int rack, Span<Vector3> p)
    {
        var r = RackAt(rack).Z; p[0] = new(RampEnd - LineOut, 0, 0); p[1] = new(RampEnd, 0, 0); p[2] = new(RampTop, Deck - 0.04f, 0); p[3] = new(RackF - RackStand, Deck, r); p[4] = new(RackF + RackStand, Deck, r); return PathLong(p[..5]);
    }
    /// <summary>Seconds they take to bring the stretcher from where it was when they came to the ramp into line with it: the front man to its foot, the other round to behind him.</summary>
    private float BroughtRound(in TripMan m) => MathF.Max(LinesUpLeast, MathF.Max(MathF.Sqrt((m.FromF - RampEnd + RampDoorBack) * (m.FromF - RampEnd + RampDoorBack) + m.FromR * m.FromR), MathF.Abs(m.Turn) * BearGap) / RackPaceNow);
    /// <summary>Seconds until the man on it lies in this rack; until they stand on the ground with him, turned about.</summary>
    private float RackInLong(int rack, in TripMan m) { Span<Vector3> w = stackalloc Vector3[5]; return BroughtRound(m) + (RackLine(rack, w) - (LineOut - RampDoorBack)) / RackPaceNow + RackTurnNow + (rack < 2 ? OnLowLong : OnHighLong); }
    private float RackOutLong(int rack) { Span<Vector3> w = stackalloc Vector3[5]; return (rack < 2 ? OffLowLong : OffHighLong) + RackTurnNow + (RackLine(rack, w) - (LineOut - TurnsAt + BearGap / 2)) / RackPaceNow + SwingNow; }

    /// <summary>The poles' height over the deck, s seconds into the clip (its table in docs/reports/v0310-clips.md).</summary>
    private static float PolesOn(bool low, float s) => low ? s < 0.1f ? RackPoles : s < 1.1f ? Between(RackPoles, 0.58f, (s - 0.1f) / 1) : Between(0.58f, RackLow, (s - 1.1f) / 0.25f) : s < 0.3f ? Between(RackPoles, 0.88f, s / 0.3f) : s < 1.05f ? Between(0.88f, 1.31f, (s - 0.3f) / 0.75f) : Between(1.31f, RackHigh, (s - 1.05f) / 0.35f);
    private static float PolesOff(bool low, float s) => low ? Between(RackLow, RackPoles, (s - 0.9f) / 1.2f) : Between(RackHigh, RackPoles, (s - 0.7f) / 1.4f);
    private static float Between(float a, float b, float u) => a + (b - a) * Math.Clamp(u, 0, 1);

    /// <summary>From a rack's end to this seat; from there out by the ramp; from this seat to a rack's end. Each gives how many points.</summary>
    private static int PathSeat(Vector3 to, float fromF, float fromR, Span<Vector3> p) { p[0] = new(fromF, Deck, fromR); p[1] = new(fromF, Deck, MathF.Sign(fromR) * 0.3f); p[2] = new(to.X, Deck, MathF.Sign(to.Z) * 0.3f); p[3] = to; return 4; }
    private static int PathLeave(float fromF, float fromR, Span<Vector3> p) { var side = fromR < 0 ? -1 : 1; p[0] = new(fromF, Deck, fromR); p[1] = new(fromF, Deck, side * 0.3f); p[2] = new(RampTop, Deck - 0.04f, side * RampAside); p[3] = new(RampEnd, 0, side * RampAside); p[4] = new(RampEnd - RampDoorBack, 0, side * RampAside); return 5; }
    private static int PathToRack(int seat, int way, Span<Vector3> p) { var from = SeatAt(seat); var r = RackAt(way & 3).Z; var f = (way & AtTail) != 0 ? RackF - RackStand : RackF + RackStand; p[0] = from; p[1] = new(from.X, Deck, MathF.Sign(from.Z) * 0.3f); p[2] = new(f, Deck, MathF.Sign(r) * 0.3f); p[3] = new(f, Deck, r); return 4; }

    /// <summary>TripRides, for one of the team inside, and for the man on the stretcher they carry: where he is, which way he faces, what he does.</summary>
    private Act MedicMoves(in Body b, in TripMan m, out Vector3 at, out Vector2 way)
    {
        Span<Vector3> w = stackalloc Vector3[5]; switch (m.Does)
        {
            case TripDoes.ToSeat: { var n = PathSeat(SeatAt(b.Port), m.FromF, m.FromR, w); at = PathAt(w[..n], m.T * InPace, out way); return Act.Walk; }
            case TripDoes.ToRamp: { var n = PathLeave(m.FromF, m.FromR, w); at = PathAt(w[..n], m.T * OutPace, out way); return Act.Run; }
            case TripDoes.ToRack: { var n = PathToRack(b.Port, m.Way, w); at = PathAt(w[..n], m.T * InPace, out way); if (m.T * InPace < PathLong(w[..n])) return Act.Walk; way = new((m.Way & AtTail) != 0 ? 1 : -1, 0); return Act.AtPost; } // he waits for the other, his face to the stretcher
        }
        var rack = m.Way & 3; var low = rack < 2; var all = RackLine(rack, w); var gap = BearGap; var turn = RackTurnNow; Vector3 nose = w[4], tail = w[3]; Vector2 noseWay = new(-1, 0), tailWay = new(1, 0), lies = new(1, 0); Act nosed = Act.BearWait, tailed = Act.BearWait, held = Act.OnStretcher; float poles;
        if (m.Does == TripDoes.RackIn)
        {
            var up = BroughtRound(m); var walk = (all - (LineOut - RampDoorBack)) / RackPaceNow; var s = m.T - up - walk; poles = RackPoles; if (m.T < up)
            {
                var u = m.T / up; var a = m.Turn * (1 - u); lies = new(MathF.Cos(a), MathF.Sin(a)); nose = new(Between(m.FromF, RampEnd - RampDoorBack, u), 0, Between(m.FromR, 0, u)); tail = nose - new Vector3(lies.X, 0, lies.Y) * gap; noseWay = tailWay = lies; nosed = Act.BearFront; tailed = Act.BearBack;
            }
            else if (s < 0)
            {
                var u = (m.T - up) / walk; nose = PathAt(w, Between(LineOut - RampDoorBack, all, u), out noseWay); tail = PathAt(w, Between(LineOut - RampDoorBack - gap, all - 2 * RackStand, u), out tailWay); nosed = Act.BearFront; tailed = Act.BearBack;
            }
            else if (s >= turn) { poles = PolesOn(low, s - turn); nosed = tailed = low ? Act.StretcherOnLow : Act.StretcherOnHigh; held = Act.StretcherHeld; }
        }
        else
        {
            var clip = low ? OffLowLong : OffHighLong; poles = RackPoles; var s = m.T - clip - turn; var walk = (all - (LineOut - TurnsAt + gap / 2)) / RackPaceNow; if (m.T < clip) { poles = PolesOff(low, m.T); nosed = tailed = low ? Act.StretcherOffLow : Act.StretcherOffHigh; held = Act.StretcherHeld; }
            else if (s < 0) tailWay = new(-1, 0); // the one toward the tail turns: he goes first
            else if (s < walk) { var u = s / walk; nose = PathAt(w, Between(all, LineOut - TurnsAt + gap / 2, u), out noseWay); tail = PathAt(w, Between(all - 2 * RackStand, LineOut - TurnsAt - gap / 2, u), out tailWay); noseWay = -noseWay; tailWay = -tailWay; tailed = Act.BearFront; nosed = Act.BearBack; }
            else { var a = MathF.PI * Math.Clamp((s - walk) / SwingNow, 0, 1); lies = new(MathF.Cos(a), MathF.Sin(a)); var arm = new Vector3(lies.X, 0, lies.Y) * (gap / 2); var mid = new Vector3(RampEnd - TurnsAt, 0, 0); nose = mid + arm; tail = mid - arm; noseWay = -lies; tailWay = lies; } // about, on the ground: whoever came last goes first from here
        }
        if ((m.Way & OnIt) != 0) { at = (nose + tail) / 2; at.Y += poles; way = lies; return held; } var fore = (m.Way & AtTail) == 0; at = fore ? nose : tail; way = fore ? noseWay : tailWay; return fore ? nosed : tailed;
    }

    /// <summary>How high one who lies on a carried stretcher, or walks with it, is over the ground under him, while that is the field's and not the aircraft's floor; below nought: it is the aircraft's (AboardHigh).</summary>
    private float OffTheRamp(in TripMan m, bool lying) => m.Does is TripDoes.RackIn or TripDoes.RackOut && m.F < RampEnd ? lying ? _d.Medics.Bed : 0 : -1;

    /// <summary>The man who lies in a rack of this aircraft and is taken out first, -1 none: the high ones before the low.</summary>
    private int RackedMan(int number) { var best = -1; for (var i = 0; i < FirstBug && i < _tripMan.Length; i++) { ref readonly var b = ref _b[i]; if (b.Where == WhereIs.Aircraft && b.Within == number && b.Act != Act.Dead && b.Port >= RackSeat && _tripMan[i].Does == TripDoes.Sits && (best < 0 || b.Port > _b[best].Port)) best = i; } return best; }

    /// <summary>WoundedIn, for the medics' own lifter: medic i in front and his mate have man v at the foot of the ramp. They go up with him and put him on a rack, if one is free and nobody is in the way. False: not yet, they wait there.
    /// alone: he has no mate, no rack is left, or they aren't of its team any more: the stretcher is put on the floor's rollers, as with any lifter.</summary>
    private bool RacksIn(int i, int v, int k, int t, out bool alone)
    {
        alone = false; ref var p = ref _trips[t]; ref readonly var c = ref _craft[k]; if (p.Op != RackOp.None || Settling(c.Number)) return false; var j = _bearer[v]; Span<bool> has = stackalloc bool[4]; has.Clear(); for (var o = 0; o < FirstBug; o++) if (_b[o].Where == WhereIs.Aircraft && _b[o].Within == c.Number && _b[o].Port is >= RackSeat and < RackSeat + 4) has[_b[o].Port - RackSeat] = true;
        var rack = -1; for (var n = 0; n < Math.Min(4, _d.Lifting.Stretchers) && rack < 0; n++) if (!has[n]) rack = n; if (rack < 0 || j < 0 || !Fit(i) || !Fit(j) || p.Team1 == 0 || _b[i].Group != p.Team1 - 1 || _b[j].Group != p.Team1 - 1 /* they don't live in it, so they don't go in */) { alone = true; return false; } if (_b[v].Helper2 != j + 1) return false; /* his mate is just coming up */
        var q = _squads[_b[v].Group]; var was = q.InCraft; Put(i); Tally.Rescued--; /* he is counted when he is in a bed */ if (!BoardCraft(v, k, RackSeat + rack)) return true; if (q.I != p.Team1 - 1) q.InCraft = was; _craft[k].Medics = p.Team1; BoardCraft(i, k, FreeSeat(c.Number)); BoardCraft(j, k, FreeSeat(c.Number)); InFrame(c, _b[i].X, _b[i].Z, out var f, out var r); InFrame(c, _b[j].X, _b[j].Z, out var f2, out var r2); var turn = MathF.Atan2(r - r2, f - f2); Begins(v, OnIt); Begins(i, AtNose); Begins(j, AtTail);
        p.Op = RackOp.In; p.OpMan = _b[v].Id + 1; p.OpFront = _b[i].Id + 1; p.OpBack = _b[j].Id + 1; return true;
        bool Fit(int n) { ref readonly var b = ref _b[n]; return b.Able && !b.Broken && !b.Asleep && b.Killer == 0 && !b.Riding && b.Within < 0 && n != _steerI; }
        void Begins(int n, byte way) => _tripMan[n] = new TripMan { Does = TripDoes.RackIn, Way = (byte)(way | rack), FromF = f, FromR = r, Turn = turn, F = f, R = r, U = way == OnIt ? RackPoles : 0 };
    }

    /// <summary>Two of the team who sit in it get up for the man in this rack. False: there aren't two yet.</summary>
    private bool RackOut(int t, int k, int v)
    {
        ref var p = ref _trips[t]; if (p.Team1 == 0) return false; var q = _squads[p.Team1 - 1]; var number = _craft[k].Number; int one = -1, two = -1; for (var i = q.First; i < q.First + q.Count && i < _tripMan.Length; i++) { ref readonly var b = ref _b[i]; if (!b.Able || b.Where != WhereIs.Aircraft || b.Within != number || _tripMan[i].Does != TripDoes.Sits) continue; if (one < 0) one = i; else if (two < 0) two = i; }
        if (two < 0) return false; var rack = _b[v].Port - RackSeat; Goes(one, AtNose); Goes(two, AtTail); p.Op = RackOp.To; p.OpMan = _b[v].Id + 1; p.OpFront = _b[one].Id + 1; p.OpBack = _b[two].Id + 1; return true;
        void Goes(int i, byte way) { ref var m = ref _tripMan[i]; m = new TripMan { Does = TripDoes.ToRack, Way = (byte)(way | rack), F = m.F, R = m.R, U = m.U }; }
    }

    /// <summary>Each tick: the three are where this part of it ends, so the next begins.</summary>
    private void RackStep(int t, int k, float now)
    {
        ref var p = ref _trips[t]; if (p.Op == RackOp.None) return; ref readonly var c = ref _craft[k]; int v = SlotOf(p.OpMan - 1), f = SlotOf(p.OpFront - 1), a = SlotOf(p.OpBack - 1); if (!Here(v, c) || !Here(f, c) || !Here(a, c)) { Sits(v, c); Sits(f, c); Sits(a, c); p.Op = RackOp.None; return; } // one of them is gone: the others are as they were
        var rack = _b[v].Port - RackSeat; Span<Vector3> w = stackalloc Vector3[5]; switch (p.Op)
        {
            case RackOp.In:
                if (_tripMan[v].T < RackInLong(rack, _tripMan[v])) return; Sits(v, c); var more = !p.Calls && !p.Second && StillOut(p.Number) > 0; Goes(f, more); Goes(a, more); p.Op = RackOp.None; return;
            case RackOp.To:
                var nf = PathToRack(_b[f].Port, _tripMan[f].Way, w); if (_tripMan[f].T * InPace < PathLong(w[..nf])) return; var na = PathToRack(_b[a].Port, _tripMan[a].Way, w); if (_tripMan[a].T * InPace < PathLong(w[..na])) return; Off(f, AtNose, rack); Off(a, AtTail, rack); Off(v, OnIt, rack); p.Op = RackOp.Out; return;
            default:
                if (_tripMan[v].T < RackOutLong(rack)) return; foreach (var i in (ReadOnlySpan<int>)[v, f, a]) { GetsOff(i, c); _tripMan[i] = default; } _medMen[f].Out = _medMen[a].Out = true; p.Op = RackOp.None; p.OpAt = now; // on the ground: from here they are two bearers as any
                var to = p.Ward > 0 && Find(p.Ward) is { } s ? s.Slot : ShipBay; Take(f, v, MedBear, to); Take(a, v, MedBack, -1); _task[f] = _task[a] = new Task { Duty = Duty.Help, Other = v, Why = Why.Bleeding, X = _b[v].X, Z = _b[v].Z, Node = -1 }; ref var m = ref _b[v]; m.Carrier = f; _b[f].Carries = v; m.Helper = f + 1; m.Helper2 = a + 1; m.InTrench = false; Do(ref m, Act.OnStretcher); return;
        }
        bool Here(int i, in CraftSlot at) => (uint)i < (uint)_tripMan.Length && _b[i].Where == WhereIs.Aircraft && _b[i].Within == at.Number && _b[i].Act != Act.Dead;
        void Sits(int i, in CraftSlot at) { if (Here(i, at)) { ref var m = ref _tripMan[i]; m = new TripMan { F = m.F, R = m.R, U = m.U }; } }
        void Goes(int i, bool out2) { ref var m = ref _tripMan[i]; m = new TripMan { Does = out2 ? TripDoes.ToRamp : TripDoes.ToSeat, FromF = m.F, FromR = m.R, F = m.F, R = m.R, U = m.U }; }
        void Off(int i, byte way, int r) { ref var m = ref _tripMan[i]; m = new TripMan { Does = TripDoes.RackOut, Way = (byte)(way | r), F = m.F, R = m.R, U = m.U }; }
    }

    // ---- On the ground, round its hull

    private const float HullPast = 2, HullFarOff = 30; // m: they go so far past a corner; a lifter farther off than this isn't asked
    /// <summary>A medic who goes for a man, or brings him, never walks through a lifter that stands between: x, z is then the corner of its hull he must go round first. Any thread; it only reads.</summary>
    private void RoundHull(in Body b, ref float x, ref float z)
    {
        for (var t = 0; t < _trips.Length; t++)
        {
            ref readonly var p = ref _trips[t]; if (p.Number == 0 || p.Craft == 0 || p.Stage is not (TripStage.Boards or TripStage.Puts or TripStage.Unloads) || CraftAt(p.Craft) is not (var k and >= 0)) continue; ref readonly var c = ref _craft[k]; if (Aloft(c) || Dist(b.X, b.Z, c.X, c.Z) > HullFarOff) continue;
            InFrame(c, b.X, b.Z, out var f, out var r); InFrame(c, x, z, out var tf, out var tr); if (InHull(tf, tr) || !ThroughHull(f, r, tf, tr)) continue; var aside = HullAside + HullPast; if (InHull(f, r)) { var o = OnField(c, f, r < 0 ? -aside : aside); x = o.X; z = o.Y; return; } // he has just stepped out of its side door
            var best = float.MaxValue; float gf = tf, gr = tr; for (var n = 0; n < 4; n++)
            {
                float cf = (n & 1) == 0 ? RampEnd - HullPast : HullNose + HullPast, cr = (n & 2) == 0 ? -aside : aside, there = Dist(f, r, cf, cr); if (there < HullPast || ThroughHull(f, r, cf, cr)) continue; var on = Dist(cf, cr, tf, tr) + (ThroughHull(cf, cr, tf, tr) ? 2 * aside : 0); if (there + on < best) { best = there + on; gf = cf; gr = cr; }
            }
            var q = OnField(c, gf, gr); x = q.X; z = q.Y; return;
        }
    }
    private static bool InHull(float f, float r) => f > RampEnd && f < HullNose && MathF.Abs(r) < HullNear;
    /// <summary>The straight way from one place to another, in its frame, goes through its hull.</summary>
    private static bool ThroughHull(float f, float r, float tf, float tr)
    {
        float from = 0, to = 1; return Cut(f, tf - f, RampEnd, HullNose, ref from, ref to) && Cut(r, tr - r, -HullNear, HullNear, ref from, ref to) && from < to;
        static bool Cut(float at, float by, float low, float high, ref float from, ref float to) { if (MathF.Abs(by) < 1e-4f) return at > low && at < high; float a = (low - at) / by, b = (high - at) / by; if (a > b) (a, b) = (b, a); from = MathF.Max(from, a); to = MathF.Min(to, b); return true; }
    }
}
