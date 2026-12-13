using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>v0310-lift: what a man aboard a Lifter Mach 1 does. Sits: in his seat, or lying in a rack. GoesIn: up the ramp to his seat. ToDoor: from his seat to the door he ropes from. RopeOut, RopeDown: onto the rope and down it.
/// WalksOut: out of his seat and out. RollsIn, RollsOut: on a stretcher, over the floor's rollers. Kept in saves: append only.</summary>
/// <remarks>v0310-medics-lifter, for the team of a medics' lifter: ToSeat, ToRamp: from a rack to his seat, or out by the ramp; ToRack: from his seat to a rack's end. RackIn, RackOut: one of the three of a stretcher that is carried up and put
/// on its rack, or taken off it and carried down (TripMan.Way says which of them). From ToSeat on: MedicMoves, BattleSim.War.CraftMedicsRack.cs.</remarks>
internal enum TripDoes : byte { Sits, GoesIn, ToDoor, RopeOut, RopeDown, WalksOut, RollsIn, RollsOut, ToSeat, ToRamp, ToRack, RackIn, RackOut }

/// <summary>v0310-lift, by man. T: seconds he has been at it. F, R, U: where he is in the aircraft's frame (metres forward of its middle, to its right, up from its skids). FromF, FromR: where he stood when he began. Way: his
/// rope, or the way he goes out by. There: he was brought where his squad goes.</summary>
internal struct TripMan { public TripDoes Does; public float T, F, R, U, FromF, FromR; public byte Way; public bool There; /* v0310-medics-lifter: how the stretcher lay when they came to the ramp with it (radians from the aircraft's nose) */ public float Turn; }

// v0.3.10 (v0310-lift, issue 82): the men aboard a Lifter Mach 1, between the ground, their seats and the ropes. A man aboard (WhereIs.Aircraft) is moved here, on his own thread, writing only himself (TripRides, from
// FliesAlong); when he begins the next thing, and when he is in or out, is decided on one thread (the trips: BattleSim.War.CraftLift.cs). A man on the ground who is being fetched queues behind the ramp (TripWalks).
// The places are the model's (tools/blender/build_air.py, lifter.vehicle.json): they go with it, so they are no settings. The moves on the rope are the clips' (docs/reports/v0310-clips.md). Paces, waits and
// the distances men keep are craft.json's (lifting).
// Everybody aboard is Where 7, the men on the ropes too: until his boots touch he is one of the aircraft's, and dies with it.
public sealed partial class BattleSim
{
    /// <summary>By man of ours (below FirstBug).</summary>
    private TripMan[] _tripMan = [];
    /// <summary>By squad: the Number of the trip that fetches it, 0 none.</summary>
    private int[] _tripOf = [];
    /// <summary>By squad of a trip: what it was told while it was aboard. SaysElse: another order, which it does once it is out. SaysAgain: to Lift somewhere else, when it was too late to turn: it is fetched again from where it gets out
    /// (TripSlot.NextX, NextZ).</summary>
    private byte[] _tripSays = []; private const byte SaysNothing = 0, SaysElse = 1, SaysAgain = 2;
    /// <summary>By squad: the order into a bunker or another building of ours or theirs that it was given while it was aboard an aircraft (What 2; else nothing is kept here). It is carried out when the last of them is out (GoesInNow).</summary>
    private Dirtside.Sim.Order[] _tripInto = [];
    /// <summary>Where a lifter comes down now, or stands: our men keep off it.</summary>
    [Save.Made("gathered again each tick")] private readonly Vector2[] _padAt = new Vector2[8]; [Save.Made("how many")] private int _padN;

    private void TripSize() { if (_tripMan.Length != FirstBug) Array.Resize(ref _tripMan, FirstBug); if (_tripOf.Length != _squads.Length) Array.Resize(ref _tripOf, _squads.Length); if (_tripSays.Length != _squads.Length) Array.Resize(ref _tripSays, _squads.Length); if (_tripInto.Length != _squads.Length) Array.Resize(ref _tripInto, _squads.Length); } // what is in them stays

    // ---- The aircraft's places, in its own frame: X forward, Y up from its skids, Z to its right

    /// <summary>lifter.vehicle.json. Deck: the floor's height; RampTop, RampEnd: where its ramp begins and ends (ramp, ramp_foot); RampAside: its two files, so far from its middle; SillAside: the side doors' sill (door_l, door_r);
    /// RackPoles: a stretcher's poles over its feet; DoorFoot: where one lands who steps out of a side door (door_out, and a step). The ways through the hold below (Path...) go between these places.</summary>
    private const float Deck = 0.8f, RampTop = -5.32f, RampEnd = -7.4f, RampAside = 0.45f, SillAside = 1.49f, RackPoles = 0.92f, DoorFoot = 2.3f;
    /// <summary>The clips' (rope_out, rope_slide, rope_land). RopeOutTime, RopeLandTime: their lengths (s); RopeHangs: he hangs this much lower than he stood (m); RopeHands: the second his feet leave the floor; from then on, as long
    /// again, he swings RopeAhead m out. RopeTouch: so near the ground (m) his boots touch. RopeLongest: a guard, nobody is on a rope longer (s).</summary>
    private const float RopeOutTime = 1.3f, RopeLandTime = 1.5f, RopeHangs = 0.23f, RopeHands = 0.6f, RopeAhead = 0.14f, RopeTouch = 0.03f, RopeLongest = 8;
    /// <summary>Places on the ground round the model, in its frame (m): they go with its ramp's foot and its hull (collision). RampFoot: who steps in stands this far behind the ramp, or within RampSteps of that. QueueBack: the first two
    /// of the queue. Hull...: the way round its hull for one who isn't behind its ramp: HullSlack, how far before its end that begins; HullAside, beside the hull; HullNear, under it; HullNose, its nose; HullTail, behind the ramp.
    /// Stray...: who gets out with no trip. RampDoorBack: where a stretcher is brought; Roll...: where it is put on the rollers. Crate...: a crate rolled out. Laid...: wounded laid down, one behind the other.</summary>
    private const float RampFoot = 0.4f, RampSteps = 2.2f, QueueBack = 0.7f, HullSlack = 0.2f, HullAside = 3.6f, HullNear = 3, HullNose = 8.5f, HullTail = 1.4f, StrayBack = 1, StrayAside = 1, RampDoorBack = 0.8f, RollBack = 1.2f, RollHigh = 0.15f,
        CrateBack = 1.6f, CrateAside = 2.6f, LaidBack = 1.4f, LaidStep = 1.1f, LaidAside = 1.2f;
    /// <summary>m/s: up the ramp and to a seat or a door; out again; a stretcher over the rollers.</summary>
    private float InPace => MathF.Max(0.5f, _d.Lifting.InPace); private float OutPace => MathF.Max(0.5f, _d.Lifting.OutPace); private float RollPace => MathF.Max(0.2f, _d.Lifting.RollPace);
    private const int LifterSeats = 12, RackSeat = 100; // a man in rack n has Port RackSeat + n
    private static readonly float[] SeatF = [3.4f, 3.4f, 2.6f, 2.6f, 1.8f, 1.8f, -1.95f, -1.95f, -2.7f, -2.7f, -3.45f, -3.45f];

    /// <summary>Seat n: from the front, left then right; the first six are before the doors, the others behind them, under the racks (with stretchers hung only the first six are used: lifting.sitting).</summary>
    private static Vector3 SeatAt(int n) { n = Math.Clamp(n, 0, 31); return n < LifterSeats ? new(SeatF[n], Deck, (n & 1) == 0 ? -0.93f : 0.93f) : new(1.2f - (n - LifterSeats) * 0.5f, Deck, 0); }
    /// <summary>Rack n: the middle of the stretcher's poles; the low two first.</summary>
    private static Vector3 RackAt(int n) { n &= 3; return new(-2.7f, n < 2 ? 1.32f : 2.04f, (n & 1) == 0 ? -0.66f : 0.66f); }
    /// <summary>Rope r hangs so far forward and so far to the right: two over each door, the left door's first.</summary>
    private static (float F, float R) RopeAt(int r) => ((r & 1) == 0 ? 0.3f : -0.74f, r < 2 ? -1.96f : 1.96f);
    private const int RopeMost = 4;

    private BattleData.AircraftData? LifterRow => _d.Aircraft.Length > (int)CraftKind.LifterMach1 ? _d.Aircraft[(int)CraftKind.LifterMach1] : null;
    private static Vector2 OnField(in CraftSlot c, float f, float r) { float n = MathF.Sin(c.Yaw), s = MathF.Cos(c.Yaw); return new(c.X + n * f - s * r, c.Z + s * f + n * r); }
    private static void InFrame(in CraftSlot c, float x, float z, out float f, out float r) { float n = MathF.Sin(c.Yaw), s = MathF.Cos(c.Yaw), dx = x - c.X, dz = z - c.Z; f = dx * n + dz * s; r = dz * n - dx * s; }
    /// <summary>The height of a place in the aircraft, above sea level.</summary>
    private float HullHigh(in CraftSlot c, float f, float r, float u) => c.Y - CraftKindOf(c).Tall / 2 + u + f * MathF.Sin(c.Nose) - r * MathF.Sin(c.Roll);

    /// <summary>Up the ramp and to this place inside. Gives how many points.</summary>
    private static int PathIn(Vector3 to, float fromF, float fromR, Span<Vector3> p)
    {
        var side = to.Z < 0 ? -1 : 1; p[0] = new(MathF.Min(fromF, RampEnd), 0, Math.Clamp(fromR, -2, 2)); p[1] = new(RampEnd, 0, side * RampAside); p[2] = new(RampTop, Deck - 0.04f, side * RampAside); p[3] = new(to.X, Deck, side * 0.3f); p[4] = to; return 5;
    }
    /// <summary>From this seat out: the six in front step down through the side doors, the rest run down the ramp.</summary>
    private static int PathOut(int seat, Span<Vector3> p)
    {
        var from = SeatAt(seat); var side = from.Z < 0 ? -1 : 1; p[0] = from; if (WayOut(seat) >= 2) { p[1] = new(from.X, Deck, side * 0.3f); p[2] = new(0, Deck, side * 0.5f); p[3] = new(0, Deck, side * SillAside); p[4] = new(0, 0, side * DoorFoot); return 5; }
        p[1] = new(from.X, Deck, side * 0.3f); p[2] = new(RampTop, Deck - 0.04f, side * RampAside); p[3] = new(RampEnd, 0, side * RampAside); p[4] = new(RampEnd - 0.8f, 0, side * RampAside); return 5;
    }
    /// <summary>0, 1: the ramp's left and right file; 2, 3: the left and the right door.</summary>
    private static int WayOut(int seat) => (seat < 6 ? 2 : 0) + (seat & 1);
    private static int PathRack(int rack, Span<Vector3> p) { if (rack < 0) /* one who sits: to his seat, not to a rack */ { var s = SeatAt(rack + RackSeat); p[0] = new(RampEnd - RollBack, RollHigh, 0); p[1] = new(RampTop, Deck + 0.1f, 0); p[2] = new(s.X, Deck + 0.12f, 0); p[3] = new(s.X, Deck + 0.12f, s.Z * 0.6f); p[4] = new(s.X, Deck + 0.12f, s.Z); return 5; } var to = RackAt(rack); p[0] = new(RampEnd - RollBack, RollHigh, 0); p[1] = new(RampTop, Deck + 0.1f, 0); p[2] = new(to.X, Deck + 0.12f, 0); p[3] = new(to.X, to.Y, to.Z * 0.6f); p[4] = to; return 5; }
    private static int PathDoor(int seat, int rope, Span<Vector3> p) { var (f, r) = RopeAt(rope); var from = SeatAt(seat); p[0] = from; p[1] = new(from.X, Deck, MathF.Sign(r) * 0.3f); p[2] = new(f, Deck, MathF.Sign(r) * 0.6f); p[3] = new(f, Deck, MathF.Sign(r) * SillAside); return 4; }

    private static float PathLong(ReadOnlySpan<Vector3> p) { var l = 0f; for (var k = 1; k < p.Length; k++) l += Vector3.Distance(p[k - 1], p[k]); return l; }
    /// <summary>The point d metres along it, and the way it goes there (forward, right).</summary>
    private static Vector3 PathAt(ReadOnlySpan<Vector3> p, float d, out Vector2 way)
    {
        way = new(1, 0); for (var k = 1; k < p.Length; k++) { var l = Vector3.Distance(p[k - 1], p[k]); if (l > 0.01f) way = new(p[k].X - p[k - 1].X, p[k].Z - p[k - 1].Z); if (d <= l && l > 0.01f) return Vector3.Lerp(p[k - 1], p[k], d / l); d -= l; } return p[^1];
    }

    // ---- The man himself (body threads; he writes only himself)

    /// <summary>FliesAlong, for a man aboard a Lifter Mach 1. False: another aircraft, or his own list isn't made yet.</summary>
    private bool TripRides(ref Body b, in CraftSlot c)
    {
        if (c.Kind != CraftKind.LifterMach1 || (uint)b.Group >= (uint)_squads.Length) return false; var i = _squads[b.Group].First + b.Slot; if ((uint)i >= (uint)_tripMan.Length) return false; ref var m = ref _tripMan[i]; if (c.Doing != CraftDoing.Falling) m.T += Dt;
        Span<Vector3> p = stackalloc Vector3[5]; var lies = b.Down || b.Asleep; Vector3 at; var way = new Vector2(1, 0); var act = Act.Ride; b.Job = BodyJob.Riding; if (b.Port < 0) b.Port = 0;
        switch (m.Does)
        {
            case TripDoes.GoesIn: { var n = PathIn(SeatAt(b.Port), m.FromF, m.FromR, p); at = PathAt(p[..n], m.T * InPace, out way); act = Act.Walk; b.Job = BodyJob.Boarding; break; }
            case TripDoes.WalksOut: { var n = PathOut(b.Port, p); at = PathAt(p[..n], m.T * OutPace, out way); act = Act.Run; break; }
            case TripDoes.RollsIn: { var n = PathRack(b.Port - RackSeat, p); at = PathAt(p[..n], m.T * RollPace, out _); act = Act.OnStretcher; break; }
            case TripDoes.RollsOut: { var n = PathRack(b.Port - RackSeat, p); at = PathAt(p[..n], MathF.Max(0, PathLong(p[..n]) - m.T * RollPace), out _); act = Act.OnStretcher; break; }
            case TripDoes.ToDoor: { var n = PathDoor(b.Port, m.Way, p); var l = PathLong(p[..n]); at = PathAt(p[..n], m.T * InPace, out way); act = m.T * InPace < l ? Act.Walk : Act.AtPost; b.Job = BodyJob.Roping; break; }
            case TripDoes.RopeOut: { var (f, r) = RopeAt(m.Way); at = new(f, Deck, MathF.Sign(r) * (SillAside + RopeAhead * Math.Clamp((m.T - RopeHands) / RopeHands, 0, 1))); way = new(0, r); act = Act.RopeOut; b.Job = BodyJob.Roping; break; }
            case TripDoes.RopeDown: { var (f, r) = RopeAt(m.Way); at = new(f, Deck - RopeHangs - m.T * MathF.Max(0.5f, _d.Lifting.RopePace), MathF.Sign(r) * (SillAside + RopeAhead)); way = new(0, r); act = Act.RopeSlide; b.Job = BodyJob.Roping; break; }
            case >= TripDoes.ToSeat: act = MedicMoves(b, m, out at, out way); if (m.Does is TripDoes.RackIn or TripDoes.RackOut) b.Job = BodyJob.CarryingStretcher; break; // v0310-medics-lifter
            default:
                if (b.Port >= RackSeat) { at = RackAt(b.Port - RackSeat); act = Act.OnStretcher; } else { at = SeatAt(b.Port); way = new(0, b.Port >= LifterSeats ? 0 : -at.Z); if (way.Y == 0) way.X = 1; } break;
        }
        m.F = at.X; m.U = at.Y; m.R = at.Z; var to = OnField(c, at.X, at.Z); float n0 = MathF.Sin(c.Yaw), s0 = MathF.Cos(c.Yaw); var yaw = lies && m.Does < TripDoes.ToSeat ? c.Yaw : MathF.Atan2(n0 * way.X - s0 * way.Y, s0 * way.X + n0 * way.Y);
        var far = Dist(to.X, to.Y, b.X, b.Z) / Dt; if (far < 60) { b.VX = (to.X - b.X) / Dt; b.VZ = (to.Y - b.Z) / Dt; } else { b.VX = (c.X - c.WasX) / Dt; b.VZ = (c.Z - c.WasZ) / Dt; } b.X = b.LastX = to.X; b.Z = b.LastZ = to.Y;
        b.Yaw = b.AimYaw = m.Does is TripDoes.Sits ? yaw : Turn(b.Yaw, yaw, 8 * Dt); b.Press = 0; b.Up = false; b.SinceMoved = b.Held = 0; if (lies && act == Act.Ride) { Do(ref b, Act.Ride); return true; } Do(ref b, act); return true;
    }

    /// <summary>How high a man aboard is drawn above the ground under him (BodyView.Lift).</summary>
    private float AboardHigh(int i, in Body b)
    {
        var k = CraftAt(b.Within); if (k < 0 || _craft[k].Kind != CraftKind.LifterMach1 || (uint)i >= (uint)_tripMan.Length) return AboardLift(b); ref readonly var c = ref _craft[k]; ref readonly var m = ref _tripMan[i];
        var lying = b.Act is Act.OnStretcher or Act.StretcherHeld; if (OffTheRamp(m, lying) is var off and >= 0) return off; /* v0310-medics-lifter */ var u = lying ? m.U - RackPoles + _d.Medics.Bed : m.U; return MathF.Max(0, HullHigh(c, m.F, m.R, u) - _g.Drawn(b.X, b.Z));
    }

    /// <summary>Man, for one on his feet on the ground: is his squad being fetched, or does he stand where a lifter comes down? True: he is at it.</summary>
    private bool TripWalks(int i, ref Body b, Squad q, ref Task t) => (uint)i < (uint)_tripMan.Length && i != _steerI && (Fetched(i, ref b, q, ref t) || TeamComes(i, ref b, q) /* v0310-medics-lifter */ || _padN > 0 && KeepsClear(ref b, i, q, ref t));

    /// <summary>StepTrips, once a tick: the places where a lifter is about to come down, comes down, or stands.</summary>
    private void PadsNow()
    {
        _padN = 0; for (var t = 0; t < _trips.Length && _padN < _padAt.Length; t++)
        {
            ref readonly var p = ref _trips[t]; if (p.Number == 0 || p.Kind == TripKind.Team /* v0310-medics-lifter: it stands in its bay */ || CraftAt(p.Craft) is not (var k and >= 0)) continue; ref readonly var c = ref _craft[k]; if (!IsLifter(c)) continue; var at = p.Stage is TripStage.Lands or TripStage.Boards ? new Vector2(p.FromX, p.FromZ) : new Vector2(p.ToX, p.ToZ);
            if (p.Stage is TripStage.Lands or TripStage.Boards or TripStage.Puts or TripStage.Brings or TripStage.Unloads || p.Stage == TripStage.Goes && !p.Ropes) { if (Dist(c.X, c.Z, at.X, at.Y) < (Aloft(c) ? _d.Lifting.Over : StandsAt)) _padAt[_padN++] = at; }
        }
    }

    private const float ClearMore = 2, ClearPast = 1, ClearStep = 4; // KeepsClear, m: a place this much farther off still turns his way; so far past the edge he goes; a step at a time between two places
    /// <summary>A soldier, Engineer or medic where a lifter comes down, of whatever squad: he runs out from under it. One whose post lies there waits beside it until it has gone, and fires as ever. So the next flight finds the place
    /// free where the last one's men have just got out.</summary>
    private bool KeepsClear(ref Body b, int i, Squad q, ref Task t)
    {
        if (q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || q.Enter >= 0 || b.InTrench || t.Duty is Duty.Fetch or Duty.Help or Duty.Build || AtItsLifter(q) /* v0310-medics-lifter */) return false; var clear = _d.Lifting.Square / 2 + _d.Lifting.Clear; float sx = 0, sz = 0; var many = 0; var inside = -1; var post = -1;
        for (var n = 0; n < _padN; n++) { var at = _padAt[n]; var d = Dist(b.X, b.Z, at.X, at.Y); if (d < clear) inside = n; if (d < clear + ClearMore) { var w = 1 / MathF.Max(1, d * d); sx += (b.X - at.X) * w; sz += (b.Z - at.Y) * w; many++; } if (Dist(t.X, t.Z, at.X, at.Y) < clear) post = n; }
        if (inside >= 0)
        {
            var l = MathF.Sqrt(sx * sx + sz * sz); if (l < 1e-3f) { sx = MathF.Sin(b.Slot * 2.4f); sz = MathF.Cos(b.Slot * 2.4f); l = 1; } var to = many == 1 ? _padAt[inside] + new Vector2(sx, sz) / l * (clear + ClearPast) : new Vector2(b.X + sx / l * ClearStep, b.Z + sz / l * ClearStep); // between two of them: out sideways
            if ((uint)q.I < (uint)_tripOf.Length && _tripOf[q.I] != 0) b.Job = BodyJob.Boarding; GoTo(i, ref b, to.X, to.Y, -1, _d.Kinds[b.Kind].Run * b.Pace, 0.5f); Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true;
        }
        if (post < 0) return false; var p = _padAt[post]; var off = Dist(b.X, b.Z, p.X, p.Y); if (off < clear + _d.Lifting.ClearStays) { t.X = b.X; t.Z = b.Z; } else { t.X = p.X + (b.X - p.X) / off * (clear + _d.Lifting.ClearWait); t.Z = p.Y + (b.Z - p.Y) / off * (clear + _d.Lifting.ClearWait); } t.Node = -1; return false; // his squad's next thought gives him his post again (Squads)
    }

    /// <summary>One whose squad is being fetched: to his place behind the ramp when it stands open. Those left for the next flight wait where they were to be fetched.</summary>
    private bool Fetched(int i, ref Body b, Squad q, ref Task t)
    {
        if ((uint)q.I >= (uint)_tripOf.Length || _tripOf[q.I] == 0 || _tripMan[i].There || IsAlone(i) /* told alone since: he does that */) return false; var n = TripAt(_tripOf[q.I]); if (n < 0) return false; ref readonly var p = ref _trips[n]; if (_tripSays[q.I] != SaysNothing && p.Stage != TripStage.Boards) return false; var run = _d.Kinds[b.Kind].Run * b.Pace;
        if (p.Stage == TripStage.Boards && CraftAt(p.Craft) is var k and >= 0)
        {
            ref readonly var c = ref _craft[k]; var place = 0; for (var o = 0; o < Infantry; o++) { if (_tripOf[o] != p.Number) continue; var sq = _squads[o]; for (var j = sq.First; j < sq.First + sq.Count && !(o == q.I && j >= i); j++) if (CanBoard(j, _b[j]) && !IsAlone(j)) place++; if (o == q.I) break; }
            Queues(i, ref b, c, place, run); return true;
        }
        if (p.Runs > 0) Waits(ref t, p, _d.Lifting); return false;
        static bool Waits(ref Task t, in TripSlot p, BattleData.LiftingData d) { const float turn = 1.5f; /* radians: not all of them in one line */ var a = t.X * 0.7f + t.Z; /* any number of his own */ var wide = MathF.Max(0.1f, d.LeftWide); var r = d.LeftWait + MathF.Abs(a) % wide; var way = MathF.Atan2(t.X - p.FromX, t.Z - p.FromZ); if (t.Duty == Duty.Hold && Dist(t.X, t.Z, p.FromX, p.FromZ) < d.LeftWait + wide + 1) return false; t.X = p.FromX + MathF.Sin(way + a % turn) * r; t.Z = p.FromZ + MathF.Cos(way + a % turn) * r; t.Duty = Duty.Hold; t.Node = -1; t.Other = -1; t.Way = 0; return false; }
    }

    /// <summary>To his place in the queue behind the ramp of a lifter that stands open, two abreast; from before it round its hull, never through it.</summary>
    private void Queues(int i, ref Body b, in CraftSlot c, int place, float run)
    {
        var at = OnField(c, RampEnd - QueueBack - place / 2 * _d.Lifting.Queue, (place & 1) == 0 ? -RampAside : RampAside); InFrame(c, b.X, b.Z, out var f, out var r); var goes = f > RampEnd - HullSlack; if (goes) { var side = r < 0 ? -HullAside : HullAside; at = MathF.Abs(r) < HullNear ? OnField(c, MathF.Min(f, HullNose), side) : OnField(c, RampEnd - HullTail, side); } /* round its hull, never through it */ b.Job = BodyJob.Boarding; if (GoTo(i, ref b, at.X, at.Y, -1, run, goes ? 0.8f : 0.4f)) { Move(i, ref b, 0, 0, false); b.Yaw = Turn(b.Yaw, c.Yaw, 4 * Dt); Do(ref b, Act.Idle); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run);
    }

    /// <summary>He could go aboard now: on his feet, steady, on the ground, held by nothing, not told by hand.</summary>
    private bool CanBoard(int i, in Body b) => i != _steerI && MayBoard(i, b);
    private bool MayBoard(int i, in Body b) => b.Able && !b.Broken && !b.Asleep && b.Where != WhereIs.Aircraft && !b.Riding && b.Within < 0 && b.Killer == 0 && b.Role is not (Role.Driver or Role.Hand) && (uint)i < (uint)_tripMan.Length && !_tripMan[i].There;
    /// <summary>The man in the player's hands isn't waited for and isn't sent to the queue, but walked to the foot of the ramp he goes in like the others, and the hand lets go of him (HandSeated).</summary>
    private bool HandBoards(int i, in Body b) => i == _steerI && _steerMode == SteerMode.Man && MayBoard(i, b);
    private void HandSeated(int i) { if (i == _steerI) LetGo("Aboard Lifter Mach 1"); }

    // ---- In and out (one thread)

    /// <summary>He goes up the ramp from where he stands, to this seat.</summary>
    private bool StepsIn(int i, int k, int seat)
    {
        ref var c = ref _craft[k]; ref var b = ref _b[i]; InFrame(c, b.X, b.Z, out var f, out var r); if (!BoardCraft(i, k, seat)) return false; if ((uint)i < (uint)_medicFor.Length && (_medicFor[i] >= 0 || _medicJob[i] != MedFree)) DropCare(i);
        _tripMan[i] = new TripMan { Does = TripDoes.GoesIn, FromF = f, FromR = r, F = f, R = r }; return true;
    }
    /// <summary>The first free seat, -1: full. Men who can't sit have racks.</summary>
    private int FreeSeat(int number)
    {
        var most = Math.Clamp(_d.Lifting.Seats, 1, 24); Span<bool> has = stackalloc bool[24]; has.Clear(); for (var i = 0; i < FirstBug; i++) { ref readonly var b = ref _b[i]; if (b.Where == WhereIs.Aircraft && b.Within == number && b.Act != Act.Dead && (uint)b.Port < 24) has[b.Port] = true; } for (var n = 0; n < most; n++) if (!has[n]) return n; return -1;
    }
    /// <summary>He is off the aircraft where he stands now in its frame, on the ground.</summary>
    private void GetsOff(int i, in CraftSlot c)
    {
        ref var m = ref _tripMan[i]; var p = OnField(c, m.F, m.R); if (_g.Stuck(p.X, p.Y)) for (var t = 0; t < 24; t++) /* round and round, a little farther each time */ { var a = t * 2.4f; var r = 0.5f + t * 0.1f; var q = new Vector2(p.X + MathF.Sin(a) * r, p.Y + MathF.Cos(a) * r); if (!_g.Stuck(q.X, q.Y)) { p = q; break; } }
        var roped = m.Does == TripDoes.RopeDown; AlightCraft(i, p.X, p.Y); m = new TripMan { There = true }; if (roped && _b[i].Able) Do(ref _b[i], Act.RopeLand);
    }
    /// <summary>He has just come down a rope and stands by it still: he lets go and steps back.</summary>
    private static bool LandsFromRope(in Body b) => b.Act == Act.RopeLand && b.ActTime < RopeLandTime;

    /// <summary>The men aboard this aircraft who were fetched walk out, each way one after another. True: none is aboard any more.</summary>
    private bool AllWalkOut(ref TripSlot p, in CraftSlot c, float now)
    {
        var left = false; Span<Vector3> path = stackalloc Vector3[5]; for (var i = 0; i < FirstBug && i < _tripMan.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act == Act.Dead || !b.Able || FliesHer(b)) continue; ref var m = ref _tripMan[i];
            if (m.Does == TripDoes.WalksOut) { var n = PathOut(b.Port, path); if (m.T * OutPace >= PathLong(path[..n])) { GetsOff(i, c); continue; } left = true; continue; }
            left = true; if (m.Does != TripDoes.Sits) { if (m.Does is TripDoes.GoesIn && m.T < _d.Lifting.InMost) continue; m.Does = TripDoes.Sits; } ref var free = ref WayFree(ref p, WayOut(b.Port)); if (now < free) continue; free = now + MathF.Max(0.2f, _d.Lifting.OutEach); m.Does = TripDoes.WalksOut; m.T = 0;
        }
        return !left;
    }
    private static ref float WayFree(ref TripSlot p, int way) { switch (way & 3) { case 0: return ref p.Way0; case 1: return ref p.Way1; case 2: return ref p.Way2; default: return ref p.Way3; } }

    /// <summary>The men aboard go down the ropes, one after another on each. more: others may begin (it isn't leaving). Gives how many are still aboard; hanging: how many of those are out of the door.</summary>
    private int AllRopeDown(ref TripSlot p, in CraftSlot c, float now, bool more, out int hanging)
    {
        var ropes = Math.Clamp(_d.Lifting.Ropes, 1, RopeMost); var each = MathF.Max(_d.Lifting.RopeEach, (_d.Lifting.RopeTime - RopeOutTime - _d.Lifting.RopeUp / MathF.Max(0.5f, _d.Lifting.RopePace)) / MathF.Max(1, MathF.Ceiling(_d.Lifting.Seats / (float)ropes))); hanging = 0; var left = 0;
        Span<int> waits = stackalloc int[RopeMost]; waits.Clear(); Span<Vector3> path = stackalloc Vector3[5];
        for (var i = 0; i < FirstBug && i < _tripMan.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || b.Act == Act.Dead || !b.Able || FliesHer(b)) continue; left++; ref var m = ref _tripMan[i];
            switch (m.Does)
            {
                case TripDoes.ToDoor: waits[m.Way & 3]++; if (!more || now < WayFree(ref p, m.Way)) break; { var n = PathDoor(b.Port, m.Way, path); if (m.T * InPace < PathLong(path[..n])) break; } WayFree(ref p, m.Way) = now + each; m.Does = TripDoes.RopeOut; m.T = 0; waits[m.Way & 3]--; hanging++; break;
                case TripDoes.RopeOut: hanging++; if (m.T >= RopeOutTime) { m.Does = TripDoes.RopeDown; m.T = 0; } break;
                case TripDoes.RopeDown: hanging++; if (HullHigh(c, m.F, m.R, m.U) <= _g.Drawn(b.X, b.Z) + RopeTouch || m.T > RopeLongest) { GetsOff(i, c); left--; hanging--; } break;
            }
        }
        if (more) for (var r = 0; r < ropes; r++) // whoever is next for a rope goes and stands in the door
        {
            if (waits[r] > 0) continue; var next = -1; for (var i = 0; i < FirstBug && i < _tripMan.Length; i++) { ref readonly var b = ref _b[i]; if (b.Where != WhereIs.Aircraft || b.Within != c.Number || !b.Able || FliesHer(b) || _tripMan[i].Does != TripDoes.Sits) continue; if (next < 0 || SameSide(b.Port, r) && !SameSide(_b[next].Port, r)) next = i; }
            if (next < 0) break; ref var m = ref _tripMan[next]; m.Does = TripDoes.ToDoor; m.Way = (byte)r; m.T = 0;
        }
        return left;
        static bool SameSide(int seat, int rope) => (seat & 1) == 0 == rope < 2;
    }
    /// <summary>For the medics' lifter (83): one of the Medic team that lives aboard it: no trip lets him out, and he keeps his seat.</summary>
    private bool FliesHer(in Body b) => !b.Down && !b.Asleep /* wounded, he is brought in like any other */ && CraftAt(b.Within) is var k and >= 0 && _craft[k].Medics > 0 && b.Group == _craft[k].Medics - 1;

    partial void LiftClears(KeptBy what, int at, int from)
    {
        switch (what)
        {
            case KeptBy.Body: if ((uint)at < (uint)_tripMan.Length) _tripMan[at] = (uint)from < (uint)_tripMan.Length ? _tripMan[from] : default; break;
            case KeptBy.Squad: if ((uint)at < (uint)_tripOf.Length) { var n = _tripOf[at]; _tripOf[at] = 0; if ((uint)at < (uint)_tripSays.Length) _tripSays[at] = SaysNothing; if ((uint)at < (uint)_tripInto.Length) _tripInto[at] = default; if (TripAt(n) is var t and >= 0 && _trips[t].Squad1 == at + 1) _trips[t].Squad1 = 0; } break;
            case KeptBy.Craft: for (var i = 0; i < _medicWard.Length; i++) if (_medicWard[i] == LifterRamp - at) _medicWard[i] = -1; break; // whoever carried a man to its ramp stands until StepCare finds another bed, within the second. A trip names its aircraft by its Number, which is never used again: StepTrips sees that it is gone
        }
    }
}
