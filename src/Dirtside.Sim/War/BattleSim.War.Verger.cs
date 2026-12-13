using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.3 (v033-hill, H01; E:/Dirtside-data/v033-prep/plan-v033-hill.md, contract.md 6.5): the Hill bug, the bugs' Verger. A house-sized, slow bug with a ploughshare head. It walks
// to our trench and bank lines and along them; men in the trench ahead of its blade are thrown out to both sides, alive; behind the blade the cut is closed and the ground laid back
// as it was (turf: the soil marks fade), the line an outline for Engineers again stretch by stretch; wire is pressed flat, traps thrown aside, mines go off under it, gun pits and
// small works are ground down and smoothed over. Its household walks in its lee and is linked by its own circle; when it falls they falter. The computer Hive grows one at the Great
// Comb once it has learnt "hill" and sends it at the longest trench line between it and what it attacks, the rest of the attack waiting behind it. Numbers: tactics.json verger (Vg),
// hive.json hive.verger (Hl). Its joint behind the head (JointRound, JointBlast): hits from the side, behind or above near it do verger.joint times the harm.
// Threads: Ploughs runs in the bodies' pass (writes only its own body and deeds); everything else is one thread. Nothing is made per tick: the arrays are sized once to the bodies.
public sealed partial class BattleSim
{
    // ---- By body (saved; an old save lacks them: sized again in StepVergers, read through a length check).
    /// <summary>The line it walks: its building Number + 1 (0: none), and the way along it (+1 from its start, -1 back).</summary>
    private int[] _vLine = []; private int[] _vDir = [];
    /// <summary>Where it walks now (NaN: its task's point), and where the last blade step and turf were laid.</summary>
    private float[] _vGoX = [], _vGoZ = [], _vStepX = [], _vStepZ = [], _vTurfX = [], _vTurfZ = [];
    /// <summary>Ticks: the last blade step, the last time the blade moved earth, the last blow (a sweep or a vehicle); the household's order (Since) its line was chosen for.</summary>
    private int[] _vStepAt = [], _vWorkAt = [], _vStruckAt = [], _vOrder = [];
    /// <summary>It waits: a man in its way could not be put in the air (thrown.aloft full) or is held; the blade never closes over a man.</summary>
    private bool[] _vHold = [];
    /// <summary>By household: the body of its living Verger at the last StepVergers (-1 none). Made again every five ticks.</summary>
    [Save.Made("found again from the bodies every five ticks")] private int[] _vOf = [];
    [Save.Made("worked out once a tick when asked")] private int _vFreeAt = -1; [Save.Made("the same")] private bool _vFree;

    // ---- Who is a Verger.

    /// <summary>The household's living Verger (its body), or -1. Any thread: reads only.</summary>
    private int VergerOf(Household h)
    {
        if ((uint)h.I < (uint)_vOf.Length) { var v = _vOf[h.I]; if (v < 0) return -1; if ((uint)v < (uint)_b.Length && _b[v].Role == Role.Verger && _b[v].Group == h.I && _b[v].Alive && !_b[v].Gone) return v; }
        for (var i = h.First; i < h.First + h.Used && i < _b.Length; i++) if (_b[i].Role == Role.Verger && _b[i].Alive && !_b[i].Gone) return i; return -1;
    }
    /// <summary>A household with a living Verger (a Verger household). Any thread.</summary>
    private bool HillHouse(Household h) => VergerOf(h) >= 0;

    /// <summary>Vergers alive now, with the Verger households waiting in every place's queue. One thread.</summary>
    private int VergersAlive()
    {
        var n = 0; foreach (var h in _houses) if (h.Used > 0 && VergerOf(h) >= 0) n++;
        foreach (var p in _hive.Places) for (var q = 0; q < p.QueueN && q < p.Queue.Length; q++) if (p.Queue[q] / 1000 == NestHill) n++; return n;
    }

    /// <summary>A line of ours that can be filled: our trench or bank line, standing, with at least one dug stretch.</summary>
    private bool HillLineOk(Structure? s) => s is { Ruin: false, Side: Side.Humans } && s.Long > 0 && (Dug(KindOf(s)) || KindOf(s).Does == Purpose.Wall) && HillDugMetres(s) > 0; // v0.3.4 (v034-walls): and our walls
    /// <summary>Metres of the line laid in the ground now (v0.3.4, v034-walls: a wall's standing cribs).</summary>
    private float HillDugMetres(Structure s) { if (KindOf(s).Does == Purpose.Wall) return WallStandingMetres(s); var n = StretchCount(s); var m = 0f; for (var k = 0; k < n && k < 64; k++) if (LaidSpan(s, k, out var lo, out var hi)) m += hi - lo; return m; }

    /// <summary>Where a launcher aims at a body it chose (the window's snapshot only): a Hill bug's joint behind its head, at verger.jointUp of its height; anything else its middle, half up.
    /// Any thread.</summary>
    private (float X, float Z, float Up) JointAim(in Snap v)
    {
        if (v.Kind == SnufferKind) return (v.X - MathF.Sin(v.Yaw) * Sn.RootAt, v.Z - MathF.Cos(v.Yaw) * Sn.RootAt, Sn.RootUp); // v0.3.10 (v0310-rocket-bug): a Rocket bug's bladders
        if (v.Kind != VergerKind || VergerKind < 0) return (v.X, v.Z, 0.5f); var r = Vg.JointAt * _d.Kinds[v.Kind].Radius; return (v.X + MathF.Sin(v.Yaw) * r, v.Z + MathF.Cos(v.Yaw) * r, Vg.JointUp);
    }

    // ---- Its own tick (the bodies' pass, many threads: only itself and its deeds).

    partial void Ploughs(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, FxList fx, ref bool took)
    {
        if (_w is null || Errand(i) != ErrandNone) return; took = true; // a battle without a war: a plain big bug; an errand (none it is given): the errand's own code
        if (b.Air > 0 || b.VY != 0) return; // thrown: Thrown.cs carries it
        var v = Vg; var legs = BitOperations.PopCount((uint)(b.PartsLost & 15)); var pace = MathF.Max(0.15f, b.Pace * (1 - v.LegLoss * legs) * (b.Hp < b.Full * v.HurtAt ? v.HurtPace : 1));
        var on = (uint)i < (uint)_vGoX.Length && float.IsFinite(_vGoX[i]); var hold = (uint)i < (uint)_vHold.Length && _vHold[i];
        float gx = on ? _vGoX[i] : t.X, gz = on ? _vGoZ[i] : t.Z, dx = gx - b.X, dz = gz - b.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        var resting = !on && (t.Duty is Duty.Rest or Duty.Hold || !h.Awake);
        var fast = on ? d > v.RunFar : t.Duty is Duty.Attack or Duty.Back or Duty.Mass or Duty.Go or Duty.Fast or Duty.Leave && d > v.RunFar; /* far from its line or its point: at its run */ var speed = (fast ? k.Run : k.Walk) * pace; var moving = false;
        if (hold || d < (on ? 2f : resting ? 5f : 4f)) { Move(i, ref b, 0, 0, false); if (on && d > 0.3f) b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(dx, dz), k.Turn * Dt); }
        else if (b.Held > v.StuckAfter && t.Way > 0 && !on) { RunTo(i, ref b, gx, gz, t.Way, speed, fast ? Act.Run : Act.Walk); moving = true; } // stuck at a straight line: round water and cliffs by the household's way map
        else
        {
            // A plough goes where it faces: it turns slowly toward its point and walks on, slower while it turns.
            var want = MathF.Atan2(dx, dz); b.Yaw = Turn(b.Yaw, want, k.Turn * Dt); b.AimYaw = b.Yaw; var off = MathF.Abs(Angle(b.Yaw, want)); var go = speed * MathF.Max(0.15f, MathF.Cos(MathF.Min(off, 1.45f)));
            Move(i, ref b, MathF.Sin(b.Yaw) * go, MathF.Cos(b.Yaw) * go, false); moving = true;
        }
        var struck = (uint)i < (uint)_vStruckAt.Length && (_tick - _vStruckAt[i]) * Dt < 0.9f; var worked = (uint)i < (uint)_vWorkAt.Length && (_tick - _vWorkAt[i]) * Dt < 1f;
        var act = struck ? Act.Strike : worked ? Act.Work : moving && b.VX * b.VX + b.VZ * b.VZ > 0.04f ? speed > k.Walk * 1.2f ? Act.Run : Act.Walk : Act.Idle; Do(ref b, act);
    }

    /// <summary>DefenceSlow (in its Move, many threads): its four feet among the mines, each a quarter of its width; one goes off at a time. Itself and its deeds only.</summary>
    private void VergerTreads(int i, ref Body b, DefenceBook bk, FxList fx)
    {
        var k = _d.Kinds[b.Kind]; float s = MathF.Sin(b.Yaw), c = MathF.Cos(b.Yaw), ahead = k.Radius * 0.55f, aside = k.Radius * 0.6f, foot = k.Radius * 0.15f;
        for (var f = 0; f < 4; f++) { float a = (f & 1) == 0 ? ahead : -ahead, w = (f & 2) == 0 ? aside : -aside; if (MineUnderfoot(i, ref b, bk, fx, b.X + s * a + c * w, b.Z + c * a - s * w, foot)) return; }
    }

    // ---- Every five ticks: lines, the blade and the turf (one thread).

    partial void StepVergers()
    {
        if (_w is null || VergerKind < 0) return; VergerArrays(); var v = Vg; Array.Fill(_vOf, -1);
        foreach (var h in _houses)
        {
            if (h.Used == 0) continue;
            for (var i = h.First; i < h.First + h.Used && i < _b.Length; i++)
            {
                ref var b = ref _b[i]; if (b.Role != Role.Verger || !b.Alive || b.Gone) continue; if ((uint)h.I < (uint)_vOf.Length) _vOf[h.I] = i;
                if (b.Move != 0 || Rises(b)) continue; if (_tick % 10 == 3 || _vLine[i] == 0 && !float.IsFinite(_vGoX[i])) VergerLine(i, ref b, h);
                BladeStep(i, ref b, v); TurfTrail(i, ref b, v);
            }
        }
    }

    /// <summary>The by-body arrays are as long as the bodies (an old save, a new war): sized here, on the one thread, never in Ploughs.</summary>
    private void VergerArrays()
    {
        var n = _b.Length; if (_vOf.Length != _houses.Length) _vOf = new int[_houses.Length]; if (_vLine.Length == n && _vHold.Length == n && _vOrder.Length == n) return;
        Array.Resize(ref _vLine, n); Array.Resize(ref _vDir, n); Array.Resize(ref _vStepAt, n); Array.Resize(ref _vWorkAt, n); Array.Resize(ref _vStruckAt, n); Array.Resize(ref _vOrder, n); Array.Resize(ref _vHold, n);
        static void Nan(ref float[] a, int n) { var was = a.Length; Array.Resize(ref a, n); for (var j = was; j < n; j++) a[j] = float.NaN; }
        Nan(ref _vGoX, n); Nan(ref _vGoZ, n); Nan(ref _vStepX, n); Nan(ref _vStepZ, n); Nan(ref _vTurfX, n); Nan(ref _vTurfZ, n);
    }

    /// <summary>Twice a second: the line it walks (kept while dug and its order stands), or a new one: the hill raid's, one near where its household was sent, one ahead of it on its way;
    /// else a gun pit of ours ahead; else none (its task's point). On a line: the point verger.lineAhead m on along it.</summary>
    private void VergerLine(int i, ref Body b, Household h)
    {
        var v = Vg; var m = _hive; var t = _task[i]; var going = h.Plan is Plan.Attack or Plan.Mass or Plan.Probe && t.Duty is Duty.Attack or Duty.Mass or Duty.Go or Duty.Fast;
        var raid = m.HillNest == h.I && m.HillLine >= 0 && m.HillAt >= 0; if (!going && !raid) { VergerDrop(i); return; } // at home, falling back, regrouping: no line
        if (_vOrder[i] != h.Since && !raid) { _vOrder[i] = h.Since; _vLine[i] = 0; } // a fresh order: the line is chosen again
        var s = _vLine[i] > 0 ? Find(_vLine[i] - 1) : null; if (!HillLineOk(s)) s = null;
        if (s is null && raid && Find(m.HillLine) is { } r && HillLineOk(r)) s = r;
        if (s is null) s = HillLineNear(h.GoX, h.GoZ, v.OrderNear, b.X, b.Z, 0, 360);
        if (s is null) s = HillLineNear(b.X, b.Z, v.Seek, b.X, b.Z, b.Yaw, v.Ahead);
        if (s is null) { if (HillPitAhead(ref b, v) is { } pit) { _vLine[i] = 0; _vGoX[i] = pit.X; _vGoZ[i] = pit.Z; } else VergerDrop(i); return; }
        var was = _vLine[i]; _vLine[i] = s.Number + 1; var at = Metre(s, b.X, b.Z);
        if (was != _vLine[i] || _vDir[i] == 0) { var ahead = 0f; var behind = 0f; var n = StretchCount(s); for (var k = 0; k < n && k < 64; k++) if (LaidSpan(s, k, out var lo, out var hi)) { ahead += MathF.Max(0, hi - MathF.Max(lo, at)); behind += MathF.Max(0, MathF.Min(hi, at) - lo); } _vDir[i] = ahead >= behind ? 1 : -1; }
        var reach = _d.Kinds[b.Kind].Radius + v.BladeAhead; var atB = Metre(s, b.X + MathF.Sin(b.Yaw) * reach, b.Z + MathF.Cos(b.Yaw) * reach); // where its blade is along the line
        if (!HillDugBeyond(s, atB, _vDir[i])) _vDir[i] = -_vDir[i]; // nothing dug ahead of the blade this way (what is left lies behind it): it turns round
        var to = LinePoint(s, Math.Clamp(atB + _vDir[i] * MathF.Max(1, v.LineAhead), 0, s.Long), 0); _vGoX[i] = to.X; _vGoZ[i] = to.Y;
    }
    private void VergerDrop(int i) { _vLine[i] = 0; _vDir[i] = 0; _vGoX[i] = _vGoZ[i] = float.NaN; }
    /// <summary>Anything still dug on the line from 2 m behind metre at onward, the way dir (what lies right under the blade counts as ahead).</summary>
    private bool HillDugBeyond(Structure s, float at, int dir) { if (KindOf(s).Does == Purpose.Wall) return WallBeyond(s, at, dir); /* v0.3.4 (v034-walls): a standing crib beyond */ var n = StretchCount(s); for (var k = 0; k < n && k < 64; k++) if (LaidSpan(s, k, out var lo, out var hi) && (dir > 0 ? hi > at - 2 : lo < at + 2)) return true; return false; }

    /// <summary>The nearest of our dug lines with a dug stretch within reach of x, z (and within ahead degrees of yaw, seen from fromX, fromZ; 360: any way), by the stretches' index.</summary>
    private Structure? HillLineNear(float x, float z, float reach, float fromX, float fromZ, float yaw, float ahead)
    {
        if (_def is not { Ready: true } bk || reach <= 0) return null; Span<int> found = stackalloc int[16]; var all = _w!.Buildings; Structure? best = null; var bd = reach * reach; var c = DefenceBook.Cell; var arc = ahead * MathF.PI / 180;
        for (var gz = z - reach; gz <= z + reach + c * 0.5f; gz += c) for (var gx = x - reach; gx <= x + reach + c * 0.5f; gx += c)
        {
            var n = bk.StretchesAt(gx, gz, found);
            for (var j = 0; j < n; j++)
            {
                var k = found[j] / 64; var st = found[j] % 64; if ((uint)k >= (uint)all.Count) continue; var s = all[k]; if (s == best || s.Ruin || s.Side != Side.Humans || s.Long <= 0 || !LaidSpan(s, st, out var lo, out var hi)) continue;
                var p = LinePoint(s, Math.Clamp(Metre(s, x, z), lo, hi), 0); var d = (p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z); if (d >= bd) continue;
                if (arc < MathF.PI && MathF.Abs(Angle(yaw, MathF.Atan2(p.X - fromX, p.Y - fromZ))) > arc) continue; bd = d; best = s;
            }
        }
        return best;
    }

    /// <summary>A gun pit of ours within verger.seek and verger.ahead degrees of its way, or null.</summary>
    private Structure? HillPitAhead(ref Body b, BattleData.VergerData v)
    {
        Structure? best = null; var bd = v.Seek * v.Seek; var arc = v.Ahead * MathF.PI / 180;
        foreach (var s in _w!.Buildings) { if (s.Ruin || s.Side != Side.Humans || !IsGunPost(KindOf(s).Does) /* v0.3.4 (contract; v034-sky) */) continue; float dx = s.X - b.X, dz = s.Z - b.Z, d = dx * dx + dz * dz; if (d >= bd || MathF.Abs(Angle(b.Yaw, MathF.Atan2(dx, dz))) > arc) continue; bd = d; best = s; }
        return best;
    }

    /// <summary>A blade step: after verger.step metres walked, or every verger.stepAt seconds while it stands. Men first (thrown out of the cut, the dead and down lifted out, those in the
    /// open swept aside); if any could not be put in the air, it waits and nothing else happens. Then the earth: the cut under the blade closed, every dug stretch it meets filled (an outline
    /// again), wire, traps and mines in it, our buildings ground down (small works smoothed over once they fall), vehicles struck.</summary>
    private void BladeStep(int i, ref Body b, BattleData.VergerData v)
    {
        float sx = _vStepX[i], sz = _vStepZ[i]; var walked = float.IsFinite(sx) ? MathF.Sqrt((b.X - sx) * (b.X - sx) + (b.Z - sz) * (b.Z - sz)) : float.MaxValue; var since = (_tick - _vStepAt[i]) * Dt;
        if (walked < MathF.Max(0.3f, v.Step) && since < MathF.Max(0.2f, v.StepAt)) return; _vStepX[i] = b.X; _vStepZ[i] = b.Z; _vStepAt[i] = _tick; var spent = Math.Clamp(since, 5 * Dt, MathF.Max(0.2f, v.StepAt));
        var k = _d.Kinds[b.Kind]; float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), ax = hz, az = -hx; var mid = new Vector2(b.X + hx * (k.Radius + v.BladeAhead), b.Z + hz * (k.Radius + v.BladeAhead));
        float half = MathF.Max(0.5f, v.BladeHalf), deep = MathF.Max(0.5f, v.BladeDeep) * 0.5f; var hurtNow = (_tick - _vStruckAt[i]) * Dt >= MathF.Max(0.5f, k.Pause);
        // In the box: along its way within deep of the middle (and clear more ahead for those in the cut), across within half.
        bool In(float x, float z, float more, float wide, out float across) { float rx = x - mid.X, rz = z - mid.Y, al = rx * hx + rz * hz; across = rx * ax + rz * az; return al >= -deep - wide && al <= deep + more + wide && MathF.Abs(across) <= half + wide; }

        // ---- Men first: the blade never closes over a man.
        var hold = false; var swept = false; var first = FirstBug; var reach = half + deep + v.Clear + 2;
        for (var j = 0; j < first; j++)
        {
            ref var m = ref _b[j]; if (m.Side != Side.Humans || m.Gone || m.Riding || MathF.Abs(m.X - mid.X) > reach || MathF.Abs(m.Z - mid.Y) > reach || IsVehicle(j) || _d.Kinds[m.Kind].Radius >= 1) continue;
            if (m.Where is 3 or 4 || m.Within >= 0 || InBuilding(m) || m.Where == WhereIs.Room) continue; // inside a bunker or truck: the blade grinds the walls, not him
            var cut = m.InTrench || DugIn(m) || m.Where == 1 || _g.Dug(m.X, m.Z); if (!In(m.X, m.Z, cut ? v.Clear : 0, 0.4f, out var across)) continue;
            var side = across >= 0 ? 1f : -1f; float wx = ax * side + hx * 0.25f, wz = az * side + hz * 0.25f;
            if (m.Air > 0 || m.VY != 0) continue; // already in the air
            if (!cut) { if (!m.Alive || m.Down || !hurtNow) continue; if (Knock(j, b, v.SweepSpeed, v.SweepUp, -1, wx, wz)) { HurtPerson(j, k.Strike, new Vector3(wx, 0.4f, wz) * 4, 0.2f, 0.5f, _d.People.Down * 0.8f, 0, LossCause.Bites); swept = true; } continue; } // in the open, in its way: swept aside
            if (m.Carrier >= 0) continue; // being carried out: he goes with his bearer
            if (m.Killer != 0) { hold = true; continue; } // held in a bug's grip: it waits
            if (!m.Alive || m.Down || m.Asleep) { if (!Fly(j, wx, wz, v.DownSpeed, 45, 0.05f)) hold = true; continue; } // the dead, the wounded and the gassed lifted out onto the ground beside it
            if (Knock(j, b, v.ThrowSpeed, v.ThrowUp, v.ThrowLie, wx, wz, -1, 0.05f, fromTrench: true)) { HurtPerson(j, v.ThrowHurt, new Vector3(wx, 0.6f, wz) * 3, 0, 0.5f, _d.People.Down * 0.5f, 0, LossCause.Bites); continue; }
            if (!Fly(j, wx, wz, v.ThrowSpeed, v.ThrowUp, 0.05f)) hold = true; // no knock (lying knocked already): he is still put out of the cut, or it waits
        }
        if (swept) _vStruckAt[i] = _tick; _vHold[i] = hold; if (hold) return;

        // ---- The earth under the blade: the cut closed (a trench of ours, a foxhole), laid back as untouched ground. Only the blade's own box is filled: a row of fills across it, each
        // as deep as the box, the outer ones set in by their radius, so nothing is closed beyond where the men were thrown out (review, finding 1).
        var worked = false; var rf = MathF.Max(1f, MathF.Min(deep, half)); var span = MathF.Max(0, half - rf); var cols = 1 + (int)MathF.Ceiling(2 * span / rf);
        for (var col = 0; col < cols; col++)
        {
            var o = cols == 1 ? 0 : -span + 2 * span * col / (cols - 1); float cx = mid.X + ax * o, cz = mid.Y + az * o; var cut = false;
            for (var p = 0; p < 9 && !cut; p++) { float pa = (p / 3 - 1) * deep * 0.7f, pc = (p % 3 - 1) * rf * 0.5f; cut = _g.Dug(cx + hx * pa + ax * pc, cz + hz * pa + az * pc); }
            if (!cut) continue; GroundFill(cx, cz, rf, Side.Bugs, turf: true); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, cx, cz, 0, new Vector3(hx, 1, hz), rf)); worked = true;
        }

        // ---- Every dug stretch of our lines it meets: a bank pressed flat where it lies in the box (a trench's ground is the row above); the stretch an outline again once its middle
        // is in the box, or once none of its trench is left in the ground (UndoStretch: the bookkeeping only, never a fill along the whole stretch).
        if (_def is { Ready: true } bk)
        {
            Span<int> found = stackalloc int[16]; Span<int> done = stackalloc int[32]; var nd = 0; var all = _w!.Buildings; var c = DefenceBook.Cell; var r = half + deep + c;
            for (var gz = mid.Y - r; gz <= mid.Y + r; gz += c) for (var gx = mid.X - r; gx <= mid.X + r; gx += c)
            {
                var n = bk.StretchesAt(gx, gz, found);
                for (var j = 0; j < n; j++)
                {
                    var val = found[j]; if (done[..nd].Contains(val)) continue; if (nd < done.Length) done[nd++] = val; var place = val / 64; var st = val % 64; if ((uint)place >= (uint)all.Count) continue; var s = all[place];
                    if (s.Ruin || s.Side != Side.Humans || s.Long <= 0 || !LaidSpan(s, st, out var lo, out var hi)) continue;
                    if (KindOf(s).Does == Purpose.Wall) { var dm = WallDitch(s, (lo + hi) / 2); if (In(dm.X, dm.Y, 0, 1.5f, out _)) { FillDitch(s, st, true, ground: false); if (_tick - s.HurtAt > 600) Lost(); s.HurtAt = _tick; Fought(s.X, s.Z); worked = true; } continue; } // v0.3.4 (v034-walls): the blade's fill above closed the wall's ditch here: noted, Engineers dig it again
                    if (!Dug(KindOf(s))) continue; var bank = KindOf(s).Does != Purpose.Trench; var meets = false; var left = false;
                    for (var tm = lo; tm <= hi + 0.01f; tm += 1.5f)
                    {
                        var q = LinePoint(s, MathF.Min(tm, hi), 0);
                        if (In(q.X, q.Y, 0, 0, out _)) { meets = true; if (bank) { GroundFill(q.X, q.Y, rf, Side.Bugs, turf: true); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, q.X, q.Y, 0, new Vector3(hx, 1, hz), rf)); } }
                        if (!bank && !left) left = _g.Dug(q.X, q.Y);
                    }
                    if (!meets) continue; if (_tick - s.HurtAt > 600) Lost(); s.HurtAt = _tick; Fought(s.X, s.Z); worked = true;
                    var middle = LinePoint(s, (lo + hi) / 2, 0); if (In(middle.X, middle.Y, 0, 0.5f, out _) || !bank && !left) UndoStretch(s, st, lo, hi);
                }
            }
            // Wire pressed flat, traps thrown aside, mines set off: what lies in the blade.
            Span<short> pieces = stackalloc short[32]; Span<int> keys = stackalloc int[16]; var nk = 0;
            for (var gz = mid.Y - r; gz <= mid.Y + r; gz += c) for (var gx = mid.X - r; gx <= mid.X + r; gx += c) { var key = bk.Key(gx, gz); if (key < 0 || nk == keys.Length || keys[..nk].Contains(key)) continue; keys[nk++] = key; }
            for (var q = 0; q < nk; q++)
            {
                var n = bk.PiecesAt(keys[q], pieces);
                for (var j = 0; j < n; j++)
                {
                    var p = pieces[j]; if (!Standing(bk, p) || !In(bk.X[p] + bk.OffX[p], bk.Z[p] + bk.OffZ[p], 0, 0.5f, out _)) continue;
                    if (bk.Kind[p] == DefenceBook.Wire) HurtPiece(bk, p, Wd.Crush * MathF.Max(1, v.Crush), ByCrush, i); else if (bk.Kind[p] == DefenceBook.Trap) HurtPiece(bk, p, Trd.Ram * MathF.Max(1, v.Ram), ByRam, i);
                    else if (bk.Kind[p] == DefenceBook.WallKind) { HurtPiece(bk, p, v.Blade * spent * MathF.Max(0, Wl.VsBlade), ByBlade, i); worked = true; } // v0.3.4 (v034-walls): its blade grinds the cribs
                    else if (bk.Kind[p] == DefenceBook.RidgeKind) { } // their own bank
                    else if (LiveMine(bk, p)) MineGoesOff(bk, p, i, 0.5f);
                }
            }
        }

        // ---- Our buildings in its way, ground down (a solid one stops it: the step comes again while it stands); small works smoothed over once they fall.
        var w = _w!;
        for (var slot = 0; slot < w.Buildings.Count; slot++)
        {
            var s = w.Buildings[slot]; if (s.Ruin || s.Side != Side.Humans) continue; var d = KindOf(s); if (d.Does.IsLine()) continue; var big = MathF.Max(d.HalfWide, d.HalfDeep);
            if (MathF.Abs(s.X - mid.X) > half + deep + big || MathF.Abs(s.Z - mid.Y) > half + deep + big || !In(s.X, s.Z, 0, big, out _)) continue;
            HurtWall(slot, v.Blade * spent, s.X, s.Z, v.BladePen, i, 0.5f); worked = true;
            if (s.Ruin && (d.Does is Purpose.Gun or Purpose.Crate or Purpose.Pile or Purpose.Light or Purpose.Post or Purpose.KitCrate or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (contract; v034-sky) */) && !IsSection(s) /* v0.3.4 (contract; v034-garrison): the Mast is a post now */ && !CutManNear(s.X, s.Z, big + 1.3f)) { var rr = big + 1; GroundFill(s.X, s.Z, rr, Side.Bugs, turf: true); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, s.X, s.Z, 0, new Vector3(hx, 1, hz), rr)); }
        }

        // ---- Vehicles of ours in its way: its blow, once a pause.
        if (hurtNow) for (var n = 0; n < _vliveN; n++) { var j = _vlive[n]; if (_b[j].Side != Side.Humans || !In(_b[j].X, _b[j].Z, 0, 2.5f, out _)) continue; ArmourBlow(i, j, k.Strike, 0.5f); _vStruckAt[i] = _tick; break; }

        if (worked) { _vWorkAt[i] = _tick; Used(Lesson.Hill, "", b.X, b.Z); } // the first time in a war: fast time slows, as for any new thing the Hive does
    }

    /// <summary>While it has been filling (within verger.turfFor s), every verger.turfEvery metres: the ground behind it laid back as it was (shell holes and ruts smoothed). Not on the march.</summary>
    private void TurfTrail(int i, ref Body b, BattleData.VergerData v)
    {
        if ((_tick - _vWorkAt[i]) * Dt >= v.TurfFor || v.Turf <= 0) return; float tx = _vTurfX[i], tz = _vTurfZ[i]; if (float.IsFinite(tx) && (b.X - tx) * (b.X - tx) + (b.Z - tz) * (b.Z - tz) < v.TurfEvery * v.TurfEvery) return;
        _vTurfX[i] = b.X; _vTurfZ[i] = b.Z; var k = _d.Kinds[b.Kind]; float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), x = b.X - hx * k.Radius * 0.8f, z = b.Z - hz * k.Radius * 0.8f; var r = MathF.Min(v.Turf, 32);
        if (CutManNear(x, z, r + 0.3f)) return; // a man in a cut behind it (back in the trench, a foxhole beside the line): that patch is left as it is
        GroundFill(x, z, r, Side.Bugs, turf: true); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Fill, x, z, 0, new Vector3(hx, 1, hz), r));
    }

    /// <summary>A man of ours in a cut (a trench, a foxhole; not in a bunker or truck, not in the air) within r of x, z: the Verger's fills never close over him. One thread.</summary>
    private bool CutManNear(float x, float z, float r)
    {
        var first = FirstBug;
        for (var j = 0; j < first; j++)
        {
            ref var m = ref _b[j]; if (m.Side != Side.Humans || m.Gone || m.Riding || MathF.Abs(m.X - x) > r || MathF.Abs(m.Z - z) > r || IsVehicle(j) || _d.Kinds[m.Kind].Radius >= 1) continue;
            if (m.Where is 3 or 4 || m.Within >= 0 || InBuilding(m) || m.Where == WhereIs.Room || m.Air > 0 || m.VY != 0 || (m.X - x) * (m.X - x) + (m.Z - z) * (m.Z - z) > r * r) continue;
            if (m.InTrench || DugIn(m) || m.Where == 1 || _g.Dug(m.X, m.Z)) return true;
        }
        return false;
    }

    // ---- The joint behind its head.

    /// <summary>A hit at x, z is at its joint: within verger.jointNear of the joint's place along its body (verger.jointAt of its radius ahead of its middle), and from above or from
    /// outside verger.frontArc of its nose (from: the way the hit came from, radians). Reads only.</summary>
    private bool HillJoint(in Body b, float x, float z, bool above, float from)
    {
        var r = _d.Kinds[b.Kind].Radius; float hx = MathF.Sin(b.Yaw), hz = MathF.Cos(b.Yaw), along = (x - b.X) * hx + (z - b.Z) * hz;
        if (MathF.Abs(along - Vg.JointAt * r) > Vg.JointNear) return false; return above || MathF.Abs(Angle(b.Yaw, from)) > Vg.FrontArc * MathF.PI / 180;
    }

    partial void JointRound(int i, in Body b, Vector3 dir, float x, float z, ref float damage)
    {
        if (HillJoint(b, x, z, dir.Y < -0.5f, MathF.Atan2(-dir.X, -dir.Z))) damage *= MathF.Max(1, Vg.Joint);
    }

    partial void JointBlast(int i, in Body b, in BurstAt u, ref float face, ref float times)
    {
        var k = _d.Kinds[b.Kind]; var from = MathF.Atan2(u.X - b.X, u.Z - b.Z); var turned = MathF.Abs(Angle(b.Yaw, from));
        var falls = u.What is Howitzer or Mortar or OrbitShell or FlightBomb or SalvoRocket; var under = u.What == MineBlast; // shells and bombs from above; a mine from below: the thinner plates
        face = (falls || under ? k.Top : turned < 0.9f ? k.Front : turned < 2.2f ? k.BySide : k.Rear) * _d.Shells[b.Shell].Armour;
        if (!under && HillJoint(b, u.X, u.Z, falls, from)) times *= MathF.Max(1, Vg.Joint);
    }

    // ---- When it falls.

    partial void KilledVerger(int i, ref Body b)
    {
        if ((uint)i < (uint)_vLine.Length) { VergerDrop(i); _vHold[i] = false; }
        if ((uint)b.Group < (uint)_houses.Length) { var h = _houses[b.Group]; h.Shock = _tick + (int)(MathF.Max(0, Vg.Shock) * ISimView.TicksPerSecond); h.Accord *= 0.5f; if ((uint)h.I < (uint)_vOf.Length) _vOf[h.I] = -1; }
        if (_w is not null && _hive.HillNest == b.Group) _hive.HillNest = _hive.HillLine = -1; // the lead is over: its household stays in the attack as any other
    }

    // ---- The Hive's other plans, the link, the hover.

    partial void HillKept(Household h, ref bool kept) { if (HillHouse(h)) kept = true; }
    partial void HillLinked(Household h, ref bool linked)
    {
        var at = VergerOf(h); if (at < 0) return; float dx = h.X - _b[at].X, dz = h.Z - _b[at].Z; var r = MathF.Max(Vg.Link, _d.Kinds[_b[at].Kind].Radius + Vg.LinkMore); if (dx * dx + dz * dz < r * r * 4) linked = true; // its household round it (its middle within twice its circle)
    }
    partial void HillDoing(int i, ref byte doing) { if (_b[i].Role == Role.Verger && (uint)i < (uint)_vWorkAt.Length && _vWorkAt[i] > 0 && (_tick - _vWorkAt[i]) * Dt < 2) doing = BugFills; }
    partial void HillMakeWhy(int place, ref string why) { if (place != 0) why = "place"; else if (VergersAlive() >= Math.Max(0, Hl.Most)) why = "room"; }

    // ---- The computer Hive.

    partial void HillGrow(int place, ref bool raised)
    {
        var m = _hive; var w = _w!; if (!Knows(Lesson.Hill) || VergerKind < 0 || (uint)place >= (uint)m.Places.Count || NestMakeOf(NestHill) is not { } make) return;
        if ((_tick - m.LastVerger) * Dt < Hl.Every || VergersAlive() >= Math.Max(0, Hl.Most)) return;
        var p = m.Places[place]; var size = _d.Household.Size; var total = 0; foreach (var q in m.Places) if (q.State == HivePlace.Standing) total += q.Bugs;
        if (p.State != HivePlace.Standing || (place == 0 ? w.Hive.Ruin : p.Den is not { Stands: true }) || p.Bugs + size > p.Room || total + size > _d.Hive.Most || !CanPay(Side.Bugs, make.Cost)) return;
        var at = FreeHouse(); if (at < 0) return; var spot = SpotFor(place, at); Pay(Side.Bugs, make.Cost); var got = RaiseNest(size, SeamFor(), spot.X, spot.Y, place == 0 ? -1 : p.Burrow, NestHill); if (got < 0) { PayBack(Side.Bugs, make.Cost); return; }
        var h = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = place; SetDoing(got, HiveMind.Home); m.Wild[got] = false; m.Cut[got] = -1; if (PlaceAwake(got)) h.Awake = true;
        p.LastRaise = _tick; p.Bugs += h.Able; p.Nests++; m.Raised++; m.PaidNests++; for (var i = h.First; i < h.First + h.Used; i++) m.Grown[_b[i].Shell]++;
        m.LastVerger = _tick; raised = true; Think("A Verger household is grown", spot.X, spot.Y);
    }

    /// <summary>A Verger household at home, free for an attack (asked once a tick).</summary>
    private bool VergerFree()
    {
        if (_vFreeAt == _tick) return _vFree; _vFreeAt = _tick; _vFree = false; if (VergerKind < 0 || !Knows(Lesson.Hill)) return false;
        foreach (var h in _houses) if (Free(h) && h.Plan != Plan.Attack && VergerOf(h) >= 0) { _vFree = true; break; } return _vFree;
    }

    partial void HillWorth(in HiveKnows k, ref float worth)
    {
        if ((uint)k.Kind >= (uint)_d.Buildings.Length || !(_d.Buildings[k.Kind].Does.IsDug() || _d.Buildings[k.Kind].Does == Purpose.Wall) || !VergerFree()) return; if (HillLineOk(Find(k.Number))) worth = MathF.Max(worth, Hl.Worth);
    }

    partial void HillRaid(HiveAttack a)
    {
        var m = _hive; if (!Knows(Lesson.Hill) || VergerKind < 0) return; Household? pick = null; var pd = float.MaxValue;
        foreach (var h in _houses) { if (!Free(h) || h.Plan == Plan.Attack || a.Nests.Contains(h.I) || VergerOf(h) < 0) continue; var d = (h.X - a.X) * (h.X - a.X) + (h.Z - a.Z) * (h.Z - a.Z); if (d < pd) { pd = d; pick = h; } }
        if (pick is null) return; var reach = MathF.Max(1, Hl.LineReach); Structure? best = null; var bs = 0f; var from = new Vector2(pick.X, pick.Z); var to = new Vector2(a.X, a.Z);
        foreach (var k in m.Mind.Buildings)
        {
            if (k.Gone || (uint)k.Kind >= (uint)_d.Buildings.Length || !(_d.Buildings[k.Kind].Does.IsDug() || _d.Buildings[k.Kind].Does == Purpose.Wall)) continue; var d = HillGap(new Vector2(k.X, k.Z), from, to); if (d > reach) continue;
            var s = Find(k.Number); if (!HillLineOk(s)) continue; var score = HillDugMetres(s!) / (1 + d / reach); if (score > bs) { bs = score; best = s; }
        }
        if (best is null) return; a.Nests.Insert(0, pick.I); m.HillNest = pick.I; m.HillLine = best.Number; m.HillAt = -1;
        Think($"Attack {m.Attacks + 1}: a Verger goes first, at the {KindOf(best).Shown.ToLowerInvariant()}", best.X, best.Z);
    }
    private static float HillGap(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; var l = ab.LengthSquared(); var t = l < 1e-3f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / l, 0, 1); return Vector2.Distance(p, a + ab * t); }

    partial void HillLeads(HiveAttack a, ref bool wait)
    {
        var m = _hive; if (m.HillNest < 0 || !a.Nests.Contains(m.HillNest)) return; var h = _houses[m.HillNest]; var v = VergerOf(h); var s = m.HillLine >= 0 ? Find(m.HillLine) : null;
        if (v < 0 || !HillLineOk(s)) { m.HillNest = m.HillLine = -1; return; } // the Verger fell or the line is gone: the attack goes in as before
        if (m.HillAt < 0)
        {
            var n = a.Nests.IndexOf(h.I); float gx = n % 2 == 0 ? a.GX : a.GX2, gz = n % 2 == 0 ? a.GZ : a.GZ2; // the slow one: wait until it too stands where they gather
            if ((h.X - gx) * (h.X - gx) + (h.Z - gz) * (h.Z - gz) > 220 * 220 && (_tick - a.Began) * Dt < Hl.GatherWait) { wait = true; return; }
            var p = LinePoint(s!, Metre(s!, h.X, h.Z), 0); m.HillAt = _tick; Send(h, p.X, p.Y, true); Think($"Attack {m.Attacks}: the Verger walks out alone, at the {KindOf(s!).Shown.ToLowerInvariant()}", p.X, p.Y); wait = true; return;
        }
        var b = _b[v]; var q = LinePoint(s!, Metre(s!, b.X, b.Z), 0); if ((q.X - b.X) * (q.X - b.X) + (q.Y - b.Z) * (q.Y - b.Z) <= Vg.Lead * Vg.Lead) return; // at its line: the rest go in behind it
        if ((_tick - m.HillAt) * Dt < Vg.LeadWait) wait = true;
    }

    partial void HillDone(HiveAttack a, ref bool done) { if (a.Target >= 0 && Find(a.Target) is { } s && s.Side == Side.Humans && (Dug(KindOf(s)) || IsWallLine(s))) done = s.Ruin || HillDugMetres(s) <= 0; }
    partial void HillKeeps(int nest, ref bool keep) { var m = _hive; if (nest == m.HillNest && m.HillLine >= 0 && (uint)nest < (uint)_houses.Length && VergerOf(_houses[nest]) >= 0) keep = true; }
}
