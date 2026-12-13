using System.Numerics;

namespace Dirtside.Sim.Battle;

// Build 5 (item 26, AB 26 as check5-AB and the owner corrected it). OWNER: the men track (wave 2).
// Soldiers care about their own lives, always under orders. Who may move a man (critic C8), first wins: broken (runs) > driven by hand > forced order > Hold (stays, even in blasts)
// > the player's order > self-care > dig-in > the commander's re-post. Self-care never changes a squad's order: it moves one man's spot (his "care" spot, kept beside his post),
// at most every selfCare.every seconds; an escape from a landing shell, gas or fire is the one move it makes sooner. What it does:
//   - steps out of danger: a shell or bug grenade about to land (selfCare.lead seconds ahead), a fire, gas, a Sower's back-blast; selfCare.clear metres out, never into another;
//     in a trench he ducks for a blast and leaves only for gas or fire; back to his post when it is over;
//   - keeps out of our own lanes of fire (machine gunners, flamers, marksmen and gun trucks with a target): a sidestep out of the lane, in front of the shooter;
//   - seeks cover under fire: a man in the open, pressed or with bugs in his squad's opening range, takes the best cover within selfCare.reach of his post (a dug trench within
//     selfCare.squadReach), never a flooded trench (IsFlooded), never inside a danger;
//   - leaves a flooded spot even when nobody shoots;
//   - lowers his pose (BattleSim.Pose.cs);
//   - falls back from a hopeless spot (the squad's order, the owner's own rule: overrun selfCare.overrun to one, fewer than selfCare.spent of the squad standing, or out of rounds,
//     with bugs near), once in selfCare.rest seconds; it then holds where it fell back to; an alert says so;
//   - helps the wounded only when it is safe (BattleSim.Squads.cs Assign: no bug within selfCare.rescueSafe of him, not inside a danger).
// Under Hold (H) none of it moves him: Hold means hold (the owner). A forced order (double right-click) turns it all off until the squad arrives. Broken men run as ever.
// The dangers and lanes are made once a quarter second on one thread (Queues) into fixed arrays; men read them while they think. Nothing is allocated in the step.
public sealed partial class BattleSim
{
    private const byte DangerBlast = 0, DangerFire = 1, DangerGas = 2, DangerBack = 3, /* v0.3.1 (plan 05 M-l): one of our own fire missions */ DangerMark = 4, CareNone = 0, CareDanger = 1, CareLane = 2, CareCover = 3, CareDry = 4;
    [Save.Made("made again every quarter second from what flies, burns and drifts")] private readonly float[] _dangerX = new float[256], _dangerZ = new float[256], _dangerR = new float[256], _dangerDue = new float[256], _dangerUntil = new float[256];
    [Save.Made("made again every quarter second")] private readonly byte[] _dangerKind = new byte[256]; [Save.Made("made again every quarter second")] private int _dangerN;
    /// <summary>v0.3.1 (plan 05 H2): by danger, the ring inside which a man runs (selfCare.clear is added); between it and _dangerR he drops. Fire, gas, back-blast, marks: the whole circle.</summary>
    [Save.Made("made again every quarter second")] private readonly float[] _dangerNear = new float[256];
    // v0.3.1 (plan 05 cost): the dangers bucketed into 16 m cells once a quarter second, so each man reads one cell, not the whole list. A crowded cell reads the whole list.
    private const float DzCell = 16; private const int DzBuckets = 1024, DzCap = 12;
    [Save.Made("made again every quarter second")] private readonly short[] _dzList = new short[DzBuckets * DzCap]; [Save.Made("made again every quarter second")] private readonly int[] _dzN = new int[DzBuckets], _dzStamp = new int[DzBuckets];
    [Save.Made("made again every quarter second")] private int _dzGen;
    private static int DzHash(int cx, int cz) => (int)((uint)(cx * 73856093 ^ cz * 19349663) & (DzBuckets - 1));
    [Save.Made("made again every half second from who shoots at what")] private readonly float[] _laneAX = new float[64], _laneAZ = new float[64], _laneBX = new float[64], _laneBZ = new float[64];
    [Save.Made("made again every half second")] private readonly int[] _laneBy = new int[64]; [Save.Made("made again every half second")] private int _laneN;
    /// <summary>By body (ours, below FirstBug): his care spot, what made it (Care*), the squad order (Squad.Since) it belongs to, until when it holds (seconds; escapes), and when he last moved for himself (tick).</summary>
    private float[] _careX = [], _careZ = [], _careUntil = [], _duckUntil = []; private byte[] _careKind = []; private int[] _careFor = [], _careAt = [];
    /// <summary>By squad: the tick it last fell back by itself (rests selfCare.rest seconds after).</summary>
    private int[] _fellAt = [];
    /// <summary>By squad: it fell back by itself and has not been given another order since; on arrival it holds there as under Hold (the owner: "it holds where it fell back to").</summary>
    private bool[] _fellBack = [];
    /// <summary>A new order ends a fall back of its own (called wherever an order is carried out).</summary>
    private void NotFellBack(Squad q) { if ((uint)q.I < (uint)_fellBack.Length) _fellBack[q.I] = false; }
    /// <summary>On arrival of a fall back it made by itself: Hold, until the next order (from Bounds).</summary>
    private void HoldWhereFell(Squad q) { if (q.Order == Order.FallBack && (uint)q.I < (uint)_fellBack.Length && _fellBack[q.I]) { _fellBack[q.I] = false; q.Holds = true; WantMerge(q); /* v0.3.1 (plan 05 L6): a remnant may now join a squad near by */ } }

    /// <summary>Each tick, one thread (from <see cref="Queues"/>): room made once, the dangers every quarter second, the lanes every half, the hopeless look once a second.</summary>
    private void SelfCareTick()
    {
        var n = FirstBug; if (_careX.Length != n) { _careX = new float[n]; _careZ = new float[n]; _careUntil = new float[n]; _duckUntil = new float[n]; _careKind = new byte[n]; _careFor = new int[n]; _careAt = new int[n]; Array.Fill(_careAt, -100000); }
        BaseSize(); AssignSize(); FootSize(); // v0.3.1 (plan 05 2.1): the base layer's room (BattleSim.FootBase.cs)
        if (_fellAt.Length != Infantry) { _fellAt = new int[Infantry]; Array.Fill(_fellAt, -100000); } if (_fellBack.Length != Infantry) _fellBack = new bool[Infantry];
        if (_tick % 5 == 0) { Dangers(); HullMarks(); /* v0.3.1 (plan 05 M-q): bugs at our vehicles' hulls */ } if (_tick % 10 == 3) Lanes(); if (_tick % ISimView.TicksPerSecond == 11) for (var k = 0; k < Infantry; k++) Hopeless(_squads[k]); if (_tick % ISimView.TicksPerSecond == 13) DefendTick(); if (_tick % ISimView.TicksPerSecond == 9) CrewTick(); if (_tick % ISimView.TicksPerSecond == 10 && _w is not null) { Rallies(); Remnants(); StepChain(); CratesAgain(); } /* M-f: where broken men run */ /* v0.3.1 (plan 05 H3): gun crews break and run, and come back (War/BattleSim.War.FootCrews.cs) */ // v0.1.3 (orders, #9): squads go for bugs in the base (War/BattleSim.War.Defend.cs)
        if (_w is not null) { if (_tick % ISimView.TicksPerSecond == 12) ManTick(); if (_tick % ISimView.TicksPerSecond == 14) StepShelter(); /* v0.3.9 (v039-temper) */ if (_tick % ISimView.TicksPerSecond == 15) BackToLine(); } // v0.3.9 (contract; v039-posts, v039-orders)
        SergeantTick(); // v0.1.2 (sergeant W5): kit, Give orders, squads told onto a bug (War/BattleSim.War.Sergeant.cs)
    }

    /// <summary>Danger circles: shells and grenades in the air (where and when they land: v0.3.1, plan 05 H2, two rings from weapons.json burst, the run ring and the splinters), fires,
    /// gas (in flight: the cloud it makes), the back-blast behind a Sower that ripples, and (05 M-l) each of our own fire missions as one circle: its mark's edge plus the weapon's own danger.</summary>
    private void Dangers()
    {
        _dangerN = 0; var now = _tick * Dt; var most = Math.Clamp(_d.SelfCare?.Dangers ?? 128, 1, _dangerX.Length); var bu = _d.Burst;
        for (var k = 0; k < _flyN && _dangerN < most; k++)
        {
            ref var f = ref _fly[k]; if (f.What is SmokeShell or BugSmoke or Resin or MarkerCan or DropCase or CraftSmokeCan /* v0.3.10 (v0310-strike) */) continue; /* v0.3.2 (contract; v032-orbit): the marker canister and a drop make no blast (CallDangers rings a call) */ var gas = f.What == BugGas; var kg = f.What switch { Howitzer => f.At > 0 ? f.At : _d.Howitzer.Kg, Mortar => _d.Mortar.Kg, Grenade => _d.Grenade.Kg, Rocket => _d.Launcher.Kg, _ => MathF.Max(0.2f, f.At) };
            var root = MathF.Cbrt(kg); if (gas) { var r = MathF.Max(1, _d.Spray.GasWide * 0.5f); Danger(f.X, f.Z, r, r, f.Due, f.Due + 4, DangerGas); } else { Danger(f.X, f.Z, bu.Far * root, bu.Near * root, f.Due, f.Due + 0.4f, DangerBlast); if (_w is not null && f.Due - now < 1) NoteBlast(f.X, f.Z); } // 05 M-k: the squads near it remember it
        }
        for (var k = 0; k < _fireN && _dangerN < most; k++) if (_fires[k].Until > now) Danger(_fires[k].X, _fires[k].Z, _fires[k].R, _fires[k].R, now, _fires[k].Until, DangerFire);
        for (var k = 0; k < _cloudN && _dangerN < most; k++) if (_clouds[k].Kind == 1 && _clouds[k].Until > now) Danger(_clouds[k].X, _clouds[k].Z, _clouds[k].R, _clouds[k].R, now, _clouds[k].Until, DangerGas);
        if (_w is not null && _d.Salvo?.Rocket is { } r0) for (var k = 0; k < _w.Rides.Length && _dangerN < most; k++)
        {
            if (!_w.Rides[k].Rippling) continue; var t = FirstTruck + k; if ((uint)t >= (uint)_b.Length || !_b[t].Alive) continue; ref var v = ref _b[t]; var back = r0.BackHurt * 0.55f;
            Danger(v.X - MathF.Sin(v.Yaw) * back, v.Z - MathF.Cos(v.Yaw) * back, back + 1, back + 1, now, now + 1, DangerBack); // behind the rack: the Sower fires over the cab (the owner's answer)
        }
        if (_w is not null) { FireMarks(now, most); CallDangers(now, most); /* v0.3.2 (contract; v032-orbit): a call's ring from its smoke to its last burst */ AgeDangers(now, most); /* v0.3.3 (contract; v033-ages): a falling section's ring */ }
        // Bucketed for the men's reads.
        _dzGen++; if (_dzGen == int.MaxValue) { _dzGen = 1; Array.Clear(_dzStamp); }
        for (var k = 0; k < _dangerN; k++)
        {
            var r = _dangerR[k] + (_d.SelfCare?.Clear ?? 3); int x0 = (int)MathF.Floor((_dangerX[k] - r) / DzCell), x1 = (int)MathF.Floor((_dangerX[k] + r) / DzCell), z0 = (int)MathF.Floor((_dangerZ[k] - r) / DzCell), z1 = (int)MathF.Floor((_dangerZ[k] + r) / DzCell);
            for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1; cx++)
            {
                var h = DzHash(cx, cz); if (_dzStamp[h] != _dzGen) { _dzStamp[h] = _dzGen; _dzN[h] = 0; } var n = _dzN[h]; if (n > DzCap) continue; if (n == DzCap) { _dzN[h] = DzCap + 1; continue; } // full: read the whole list there
                var seen = false; for (var j = 0; j < n && !seen; j++) seen = _dzList[h * DzCap + j] == k; if (seen) continue; _dzList[h * DzCap + n] = (short)k; _dzN[h] = n + 1;
            }
        }
    }
    private void Danger(float x, float z, float r, float near, float due, float until, byte kind) { var n = _dangerN++; _dangerX[n] = x; _dangerZ[n] = z; _dangerR[n] = r; _dangerNear[n] = MathF.Min(r, near); _dangerDue[n] = due; _dangerUntil[n] = until; _dangerKind[n] = kind; }

    /// <summary>v0.3.1 (plan 05 M-l): each fire mission of ours as one danger circle, due at its first landing: the player's drawn fire (each firing battery block), the howitzer
    /// tanks', the Sowers' and the Ox's missions. One thread.</summary>
    private void FireMarks(float now, int most)
    {
        var bu = _d.Burst;
        foreach (var y in _batteries)
        {
            if (!y.Player || !y.Firing || y.Smoke || y.Plan.Guns == 0 || _dangerN >= most) continue; var d = y.Mortar ? _d.Mortar : _d.Howitzer; var p = y.Plan;
            var r = MathF.Max(p.Wide, p.Deep) * 0.5f + MathF.Max(d.Danger, bu.Far * MathF.Cbrt(d.Kg)); Danger(p.Mid.X, p.Mid.Y, r, r, MathF.Min(y.Land, now), now + 0.6f, DangerMark);
        }
        var w = _w!; for (var k = 0; k < w.Rides.Length && _dangerN < most; k++)
        {
            ref readonly var rd = ref w.Rides[k]; if (rd.Lift == Lift.None || !rd.Mission || !(rd.GunTank || rd.Armed || rd.BattleTank) || !float.IsFinite(rd.AimX + rd.AimZ)) continue; var t = FirstTruck + k; if ((uint)t >= (uint)_b.Length || !_b[t].Alive) continue;
            var kg = rd.GunTank ? _d.Howitzer.Kg : rd.Armed ? _d.Salvo?.Kg ?? 3 : _d.Launcher.Kg; var far = MathF.Sqrt((rd.AimX - _b[t].X) * (rd.AimX - _b[t].X) + (rd.AimZ - _b[t].Z) * (rd.AimZ - _b[t].Z));
            var spread = rd.Armed ? 15 : MathF.Max(2, far * 0.01f); var r = spread + bu.Far * MathF.Cbrt(kg); Danger(rd.AimX, rd.AimZ, r, r, now, now + 0.6f, DangerMark);
        }
    }

    /// <summary>The danger X, Z lies in now, or -1. A blast counts selfCare.lead seconds before it lands (our own fire marks from the order on); inside its near ring plus selfCare.clear he runs,
    /// between that and its splinters' reach he drops (duck). In a trench a blast makes him duck, unless it lands in the trench within selfCare.trenchClear of him (along: he goes along it,
    /// plan 05 M-d); gas and fire count there as in the open.</summary>
    private int DangerAt(float x, float z, bool trench, out bool duck) => DangerAt(x, z, trench, out duck, out _);
    private int DangerAt(float x, float z, bool trench, out bool duck, out bool along)
    {
        duck = false; along = false; if (_dangerN == 0) return -1; var now = _tick * Dt; var sc = _d.SelfCare; var lead = sc?.Lead ?? 2; var clear = sc?.Clear ?? 3; var tclear = sc?.TrenchClear ?? 5;
        var h = DzHash((int)MathF.Floor(x / DzCell), (int)MathF.Floor(z / DzCell)); if (_dzStamp[h] != _dzGen) return -1; var n = _dzN[h]; var all = n > DzCap; var count = all ? _dangerN : n;
        for (var j = 0; j < count; j++)
        {
            var k = all ? j : _dzList[h * DzCap + j]; float dx = x - _dangerX[k], dz = z - _dangerZ[k], r = _dangerR[k]; var d2 = dx * dx + dz * dz; if (d2 > r * r || _dangerUntil[k] < now) continue; var kind = _dangerKind[k];
            if (kind == DangerBlast && _dangerDue[k] - now > lead) continue;
            if (trench && kind is DangerBlast or DangerBack or DangerMark)
            {
                if (kind == DangerBlast && _w is not null && IsDug(_dangerX[k], _dangerZ[k]) && d2 < MathF.Max(tclear, _dangerNear[k]) * MathF.Max(tclear, _dangerNear[k])) { along = true; return k; } // into the trench itself: out along it
                duck = true; continue;
            }
            if (kind == DangerBlast) { var run = _dangerNear[k] + clear; if (d2 > run * run) { duck = true; continue; } } // H2: the splinters' ring: down flat
            return k;
        }
        return -1;
    }
    /// <summary>Inside any danger's run ring now or soon (for rescues, cover and escapes).</summary>
    private bool InDanger(float x, float z) => DangerAt(x, z, false, out _) >= 0;

    /// <summary>Lanes of our own fire: each machine gunner, flamer and marksman of ours with a target, and the gun on each gun truck that has one (up to 64).</summary>
    private void Lanes()
    {
        _laneN = 0; var n = FirstBug;
        for (var i = 0; i < n && _laneN < _laneAX.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Able || b.Target < 0 || b.Role is not (Role.Gunner or Role.Flamer or Role.Marksman) || (uint)b.Target >= (uint)_b.Length) continue; ref var t = ref _b[b.Target]; if (!t.Alive) continue;
            var k = _laneN++; _laneAX[k] = b.X; _laneAZ[k] = b.Z; _laneBX[k] = t.X; _laneBZ[k] = t.Z; _laneBy[k] = i;
        }
        if (_w is not null) for (var r = 0; r < _w.Rides.Length && _laneN < _laneAX.Length; r++) // the gun on a gun truck or tank with a target
        {
            var v = FirstTruck + r; var aim = _w.Rides[r].Target; if ((uint)v >= (uint)_b.Length || (uint)aim >= (uint)_b.Length || !_b[v].Alive || _b[v].Gone || !_b[aim].Alive) continue;
            var k = _laneN++; _laneAX[k] = _b[v].X; _laneAZ[k] = _b[v].Z; _laneBX[k] = _b[aim].X; _laneBZ[k] = _b[aim].Z; _laneBy[k] = v;
        }
    }

    /// <summary>A lane of our fire passes within selfCare.lane of X, Z, in front of its shooter (not man i himself): the way to step out of it (unit, sideways), else zero.</summary>
    private Vector2 InLane(int i, float x, float z)
    {
        var lane = _d.SelfCare?.Lane ?? 1.5f;
        for (var k = 0; k < _laneN; k++)
        {
            if (_laneBy[k] == i) continue; var a = new Vector2(_laneAX[k], _laneAZ[k]); var d = new Vector2(_laneBX[k], _laneBZ[k]) - a; var len = d.Length(); if (len < 2) continue; d /= len;
            var p = new Vector2(x, z) - a; var along = Vector2.Dot(p, d); if (along < 1.5f || along > len) continue; var off = p.X * d.Y - p.Y * d.X; if (MathF.Abs(off) > lane) continue;
            var side = new Vector2(d.Y, -d.X); return off >= 0 ? side : -side;
        }
        return Vector2.Zero;
    }

    /// <summary>One man, as he thinks (any thread, writes only him): may self-care move his spot? Then where. False: he goes to his post as told. Out: where to stand, a node there
    /// or -1, and whether he only ducks (in a trench, a blast coming).</summary>
    private bool CareSpot(int i, ref Body b, Squad q, in Task t, bool think, out float x, out float z, out bool duck)
    {
        x = t.X; z = t.Z; duck = false; var sc = _d.SelfCare; if (sc is null || (uint)i >= (uint)_careX.Length) return false;
        var now = _tick * Dt; duck = _duckUntil[i] > now;
        // Who may not be moved by self-care: Hold means hold, a forced order runs until they arrive, a squad on the move goes where it is sent, and jobs of their own.
        var free = !q.Holds && !q.Forced && q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack) && t.Duty == Duty.Hold && q.Enter < 0 && !q.Carried && i != _steerI;
        // v0.3.1 (plan 05 L9): the halted half of a bounding squad still steps out of our own lanes of fire (never a man on the move: a column would zigzag).
        var halted = _w is not null && !free && !q.Holds && !q.Forced && q.Order is Order.Reinforce or Order.Counter && t.Duty == Duty.Hold && q.Enter < 0 && !q.Carried && i != _steerI && !IsAlone(i);
        if (!free && !halted) { _careKind[i] = CareNone; _duckUntil[i] = 0; duck = false; return false; }
        if (halted && _careKind[i] is not (CareNone or CareLane)) _careKind[i] = CareNone;
        if (_careKind[i] != CareNone && (_careFor[i] != q.Since || _careKind[i] is CareDanger or CareLane && _careUntil[i] < now)) _careKind[i] = CareNone; // a new order, or the danger is over: back to his post
        if (think)
        {
            var trench = b.InTrench; var every = _tick - _careAt[i] >= sc.Every * ISimView.TicksPerSecond;
            // v0.3.1 (plan 05 H1): getting out of a blast, gas or fire is the base layer's, for every man on foot (BattleSim.FootBase.cs); here only lanes, wet feet and cover.
            if (_careKind[i] != CareDanger && every)
            {
                var lane = trench ? Vector2.Zero : InLane(i, b.X, b.Z);
                if (lane != Vector2.Zero) { var to = new Vector2(b.X, b.Z) + lane * (sc.Lane * 2 + 0.5f); if (!_g.Stuck(to.X, to.Y) && !InDanger(to.X, to.Y)) Care(i, q, to, CareLane, now + 2); }
                else if (halted) { }
                else if (_w is not null && Here(i, q, t) is var spot && IsFlooded(spot.X, spot.Y)) { if (Cover(i, ref b, q, spot, sc, true) is { } dry) Care(i, q, dry, CareDry, float.MaxValue); }
                else if (_careKind[i] == CareNone && OutOfCover(b) && (b.Press > sc.Crouch || q.Crowd > 0) && Cover(i, ref b, q, new Vector2(t.X, t.Z), sc, false) is { } cover) Care(i, q, cover, CareCover, float.MaxValue);
            }
        }
        if (_careKind[i] == CareNone) return false; x = _careX[i]; z = _careZ[i]; return true;
    }

    /// <summary>Where he stands for the order now: his care spot if he has one, else his post.</summary>
    private Vector2 Here(int i, Squad q, in Task t) => _careKind[i] != CareNone ? new Vector2(_careX[i], _careZ[i]) : new Vector2(t.X, t.Z);

    private void Care(int i, Squad q, Vector2 to, byte kind, float until) { var e = _g.Half - 5; _careX[i] = Math.Clamp(to.X, -e, e); _careZ[i] = Math.Clamp(to.Y, -e, e); _careKind[i] = kind; _careFor[i] = q.Since; _careUntil[i] = until; _careAt[i] = _tick; }

    /// <summary>Out of danger k: away from its middle to selfCare.clear beyond its run ring; of the ways turned a little either way that are clear and out of every danger, for gas the
    /// one most to the rear of the squad (plan 05 M-r), for a blast one that is dug first (M-r step 4), else the straightest. False: nowhere.</summary>
    private bool EscapeTo(int k, ref Body b, Squad q, out Vector2 to)
    {
        var sc = _d.SelfCare!; var mid = new Vector2(_dangerX[k], _dangerZ[k]); var away = new Vector2(b.X, b.Z) - mid; var l = away.Length(); away = l < 0.1f ? new Vector2(MathF.Sin(b.Yaw + MathF.PI), MathF.Cos(b.Yaw + MathF.PI)) : away / l; var far = _dangerNear[k] + sc.Clear + 0.5f;
        var back = -new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); var gas = _dangerKind[k] == DangerGas; to = default; var best = float.MinValue;
        for (var turn = 0; turn < 7; turn++)
        {
            var a = (turn + 1) / 2 * 0.6f * (turn % 2 == 0 ? 1 : -1); float c = MathF.Cos(a), s = MathF.Sin(a); var d = new Vector2(away.X * c - away.Y * s, away.X * s + away.Y * c); var at = mid + d * far;
            if (_g.Stuck(at.X, at.Y) || InDanger(at.X, at.Y)) continue; var score = -turn * 0.01f - (_w is not null && PostNear(at, OpenGap(q), -1, -1) ? 0.5f : 0); // M-k step 4: not onto another man's place
            if (gas) score += Vector2.Dot(d, back); else if (_w is not null && IsDug(at.X, at.Y) && !IsFlooded(at.X, at.Y)) score += 1;
            if (score > best) { best = score; to = at; }
        }
        return best > float.MinValue;
    }

    /// <summary>The best cover near his post: rings out to selfCare.reach (a dug trench out to selfCare.squadReach), facing the bugs, clear of his mates' places, never flooded or in danger.
    /// Only a clear gain on where he stands now counts (any dry place, when dry). Null: none.</summary>
    private Vector2? Cover(int i, ref Body b, Squad q, Vector2 post, BattleData.SelfCareData sc, bool dry)
    {
        var face = new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); var here = dry ? -1e9f : Score(b.X, b.Z, face); var best = post; var bs = here + 0.35f; var found = false; var edge = _g.Half - 5;
        var far = MathF.Max(sc.Reach, sc.SquadReach);
        for (var ring = 1; ring <= 6; ring++)
        {
            var r = far * ring / 6; var many = Math.Clamp((int)(r * 1.6f), 6, 24); var trenchOnly = r > sc.Reach;
            for (var n = 0; n < many; n++)
            {
                var a = n * MathF.Tau / many + ring * 0.37f; var p = post + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; if (MathF.Abs(p.X) > edge || MathF.Abs(p.Y) > edge || _g.Stuck(p.X, p.Y) || _g.Lip(p.X, p.Y)) continue; // v0.1.1 item 18: never on a trench's lip
                var dug = _w is not null && IsDug(p.X, p.Y); if (trenchOnly && !dug) continue; if (_w is not null && dug && IsFlooded(p.X, p.Y)) continue; if (InDanger(p.X, p.Y) || Taken(q, i, p)) continue;
                var score = Score(p.X, p.Y, face) - 0.06f * r - (_w is not null && ShelledSpot(q, p) ? 1 : 0); /* v0.3.1 (plan 05 M-k): not where the bugs keep hitting */ if (score > bs) { bs = score; best = p; found = true; }
            }
        }
        if (!found) return null;
        // v0.3.1 (plan 01 2B, 2C): a dug spot is the even place of its line, taken by compare-and-swap so two men thinking at once never take one place; none free: no move.
        if (_w is not null && IsDug(best.X, best.Y)) { if (!TrenchSnap(best, -1, i, out var at, out var line, out var place) || !ClaimPlace(line, place, i)) return null; best = at; }
        return best;
    }

    /// <summary>A mate of his has his post or care spot near p, or (v0.3.1, plan 01 2B) a man of any other squad stands or goes there (the post grid). Near: the gap of the place
    /// (<see cref="GapAt"/>: 0.75 x trenchSpace in a trench, squads.postGap in the open, squads.spacing while shelled).</summary>
    private bool Taken(Squad q, int i, Vector2 p)
    {
        var room = _w is null ? 1.2f : GapAt(p, q); var gap = room * room;
        for (var m = 0; m < q.Count; m++)
        {
            var o = q.First + m; if (o == i || !_b[o].Able) continue; var at = (uint)o < (uint)_careX.Length && _careKind[o] != CareNone ? new Vector2(_careX[o], _careZ[o]) : new Vector2(q.PostX[m], q.PostZ[m]);
            if (Vector2.DistanceSquared(at, p) < gap) return true;
        }
        return _w is not null && PostNear(p, room, q.I, i);
    }

    /// <summary>Once a second, one thread: a squad on foot in a hopeless spot falls back by itself (the owner: then it holds where it fell back to). Not under Hold, not while forced, not on the
    /// move, in a bunker or on a truck, not the squad of the man you drive. Once in selfCare.rest seconds. v0.3.1 (plan 05 M-m, H5): it counts only bugs it sees; it may also leave early,
    /// before it is overrun (seen bugs over selfCare.outnumber to one, the nearest still past selfCare.leaveBy, a clear way back), but only together with every neighbour on foot within
    /// selfCare.agreeReach that sees bugs (the owner, round 2: "Yes if other squads in the area agree"); its gunner and leader cover the others for selfCare.coverFor seconds. A squad the
    /// AI commander or the computer player runs is sent back by the commander (its seat), which keeps the rest of its line.</summary>
    private void Hopeless(Squad q)
    {
        var sc = _d.SelfCare; if (sc is null || q.Able == 0 || q.Holds || q.Forced || q.Enter >= 0 || q.Carried || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics) || _w is null && !q.Player) return; // the first battle's own commander keeps its squads
        if (q.WantsBack && q.Order != Order.FallBack && _tick - _fellAt[q.I] >= sc.Rest * ISimView.TicksPerSecond) { q.WantsBack = false; AideBack(q.I, 0); } // the commander may use it again
        if (q.Band >= 0 && q.Band != q.I || q.Order is Order.Reinforce or Order.Counter or Order.FallBack || _tick - _fellAt[q.I] < sc.Rest * ISimView.TicksPerSecond) return;
        if (_steerI >= 0 && (q.I == _steerGroup || q.Band >= 0 && _steerGroup >= 0 && _squads[_steerGroup].Band == q.Band)) return;
        if (q.SeenN == 0 && q.Near + q.Inside == 0) return; var able = BandAble(q); if (able == 0) return;
        var bugs = 0; for (var n = 0; n < q.SeenN; n++) if (q.SeenAt[n] < 25 && _s[q.Seen[n]].Alive) bugs++; // seen bugs only (the fairness rule): never ones nobody saw
        var men = 0; if (q.Band < 0) men = HadMen(q); else for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.Band) men += HadMen(_squads[k]);
        var why = bugs > 0 && bugs > sc.Overrun * able ? "overrun" : bugs > 0 && able < sc.Spent * men ? "too few left" : bugs > 0 && q.Ammo < 0.02f ? "out of ammo" : _w is not null && q.Nerve < _d.People.Shaken && q.Near + q.Inside > 0 ? "shaken" : null; // v0.1.2 (sergeant W5): back before it breaks
        var early = false; if (why is null && _w is not null && LeaveEarly(q, able)) { why = "early"; early = true; }
        if (why is null) return;
        FallBackNow(q, why); if (!early) return;
        // Together: every neighbour that agreed goes now too, so no squad leaves another alone.
        for (var k = 0; k < Infantry; k++) { var o = _squads[k]; if (o == q || o.Band >= 0 && (o.Band == q.Band || o.Band != o.I) || !AgreeNear(q, o) || !FreeToLeave(o) || !Judges(o, BandAble(o), out _)) continue; FallBackNow(o, "early"); }
    }

    /// <summary>Sends a squad (or its band) back by itself: the player's own by its own order (it holds where it lands); the commander's through the commander's seat. The covering pair
    /// (its gunner and leader) holds and fires selfCare.coverFor seconds first.</summary>
    private void FallBackNow(Squad q, string why)
    {
        var sc = _d.SelfCare!; var cover = (int)(_tick + MathF.Max(0, sc.CoverFor) * ISimView.TicksPerSecond);
        if (q.Aide != 0 && _w is not null)
        {
            if (q.Band >= 0) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.Band) { _fellAt[k] = _tick; _squads[k].WantsBack = true; AideBack(k, (int)(_tick + sc.Rest * ISimView.TicksPerSecond)); } }
            else { _fellAt[q.I] = _tick; q.WantsBack = true; AideBack(q.I, (int)(_tick + sc.Rest * ISimView.TicksPerSecond)); }
            AideDecide(Commander.KeyMove + q.I, new Dirtside.Sim.Order(OrderKind.Back, q.I)); // H5 step 4: the commander is told; it keeps the rest of its line. The covering pair holds from when the order lands (CoverOnLanding).
        }
        else
        {
            _fellAt[q.I] = _tick; var o = new Dirtside.Sim.Order(OrderKind.Back, q.I);
            if (q.Band >= 0) { DefendOrder(q, o); /* v0310-fix-lift: not those of the band who wait for a Lift elsewhere, or fly */ for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.Band && _squads[k].Since == _tick) { _fellAt[k] = _tick; _fellBack[k] = _squads[k].Order == Order.FallBack; _squads[k].CoverUntil = cover; } if (_w is not null) FellBackAlone(q.Band >= 0 ? _squads[q.Band] : q); /* v0.3.9 (contract; v039-orders): once, with the head */ }
            else { GiveSquad(q, o); _fellBack[q.I] = q.Order == Order.FallBack; q.CoverUntil = cover; if (_w is not null) FellBackAlone(q); } // after the order (Obey clears the mark): on arrival they hold there
        }
        Log(q.I, true, Side.Humans, Choice.FallBack, why == "overrun" ? Why.Crowded : why == "out of ammo" ? Why.Empty : why == "shaken" ? Why.Afraid : why == "early" ? Why.OthersAgree : why == "pinned" ? Why.Pinned /* v0.3.2 (contract; v032-field) */ : Why.Losses, q.X, q.Z, -1);
        if (_w is not null) Lost();
    }

    /// <summary>Plan 05 M-m review: a fall back a commander's squad chose itself lands now, after the seat's delay (War/BattleSim.War.Aide.cs GiveAide): its gunner and leader hold and fire
    /// selfCare.coverFor seconds from here, for the squad or every squad of its band that asked to go back.</summary>
    private void CoverOnLanding(Squad q)
    {
        var sc = _d.SelfCare; if (sc is null) return; var until = (int)(_tick + MathF.Max(0, sc.CoverFor) * ISimView.TicksPerSecond);
        if (q.Band < 0) { if (q.WantsBack && q.Order == Order.FallBack) q.CoverUntil = until; return; }
        for (var k = 0; k < Infantry; k++) { var o = _squads[k]; if (o.Band == q.Band && o.WantsBack && o.Order == Order.FallBack) o.CoverUntil = until; }
    }

    /// <summary>The commander keeps this squad off its lines until then (0: free again). Saved in WarState.Aide.</summary>
    private void AideBack(int k, int until) { if (_w is null) return; var a = _w.Aide; if ((uint)k < (uint)a.BackUntil.Length) a.BackUntil[k] = until; }

    /// <summary>Plan 05 M-m early leave, the owner's round 2: this squad judges the fight hopeless and so does every neighbour that sees bugs; a lone squad decides for itself.</summary>
    private bool LeaveEarly(Squad q, int able)
    {
        if (!Judges(q, able, out var clear) || !clear) return false;
        for (var k = 0; k < Infantry; k++)
        {
            var o = _squads[k]; if (o == q || o.Able == 0 || q.Band >= 0 && o.Band == q.Band || !AgreeNear(q, o)) continue;
            if (!FreeToLeave(o)) return false; // told to stay, forced, on the move, resting from its last fall back, or the man you drive is in it: it never agrees, so its neighbours stay too
            if (!Judges(o, BandAble(o), out var oc) || !oc) return false;
        }
        return true;
    }
    /// <summary>A squad (judged by its band's head) that may fall back by itself now, as <see cref="Hopeless"/> asks of a squad itself: not told Hold, not forced, not on a move (the
    /// player's plain right-click too), not within selfCare.rest of its last fall back, not the squad or band of the man you drive.</summary>
    private bool FreeToLeave(Squad o)
    {
        var sc = _d.SelfCare!; var h = o.Band >= 0 ? _squads[o.Band] : o;
        if (h.Holds || h.Forced || h.Order is Order.Reinforce or Order.Counter or Order.FallBack || _tick - _fellAt[h.I] < sc.Rest * ISimView.TicksPerSecond) return false;
        return !(_steerI >= 0 && (h.I == _steerGroup || h.Band >= 0 && _steerGroup >= 0 && _squads[_steerGroup].Band == h.Band));
    }

    /// <summary>A neighbour for the early leave: on foot, standing, within selfCare.agreeReach, seeing bugs.</summary>
    private bool AgreeNear(Squad q, Squad o) { var r = _d.SelfCare?.AgreeReach ?? 60; return o.Able > 0 && o.Trade is Trade.Soldiers or Trade.Engineers && o.Enter < 0 && !o.Carried && o.SeenN > 0 && (o.X - q.X) * (o.X - q.X) + (o.Z - q.Z) * (o.Z - q.Z) < r * r; }
    /// <summary>Its seen bugs within its opening range over selfCare.outnumber to its able men, the nearest still past selfCare.leaveBy; clear: the way back passes no bug it sees (the costly look
    /// last). A band counts its head's bugs against all its able men.</summary>
    private bool Judges(Squad q, int able, out bool clear)
    {
        clear = false; var sc = _d.SelfCare!; if (able <= 0 || q.SeenN == 0) return false; var head = q.Band >= 0 ? _squads[q.Band] : q; var nearest = float.MaxValue; for (var n = 0; n < head.SeenN; n++) nearest = MathF.Min(nearest, head.SeenAt[n]);
        if (head.Crowd <= sc.Outnumber * able || nearest <= sc.LeaveBy) return false; BackTo(head, out clear); return true;
    }
}
