namespace Dirtside.Sim.Battle;

// v0.3.1, v031-bugmove (E:/Dirtside-data/v031-prep/03-bug-movement.md A.3-A.4, B.3, A.6): the stride clock. Near our side each bug runs in short dashes with a lean to one side, stops a
// moment at the end of some, and picks where each dash ends a dash ahead: by the Hive's danger maps and by cover (a fold out of a known gun's sight, a crater, a trench lip, a wreck or a
// dead Tunnel or Shield bug). Far from any enemy it runs on with a gentle weave and never stops; rushing in, and in a charge, a fast weave with no stops. Wild bugs run dead straight.
// The beat is worked out from the tick and the bug's Id (its own length and phase, each beat's stop from bugs.stride.stops); the next dash's end is kept on the body (NextX, NextZ) and
// promised to the hit rule (StrideSnap, Meets.Test): a bolt flies to where the bug really goes. Each dash is fast enough that the forward pace holds (rule 3 of the plan).
// Any thread: a bug's tick writes only itself; StrideSnap writes only the snapshot.
public sealed partial class BattleSim
{
    // ---- Body.Stride: On: it ran on the clock this tick; Full: its dashes have promised ends (GoX, GoZ this one, NextX, NextZ the next); Next: NextX, NextZ hold a promise;
    // GoCover, NextCover: that dash ends in cover; Right: the side of this dash's lean; Stops: this dash may stop at its end; Was: it was on the clock the tick before.
    private const byte StOn = 1, StFull = 2, StNext = 4, StGoCover = 8, StNextCover = 16, StRight = 32, StStops = 64, StWas = 128;
    /// <summary>Body.HoldWhy: why a bug holds where it stands (State 4 at GoX, GoZ): none, a hole from a gun, a Psybug's death, the household holds (will), badly wounded,
    /// no room at a man (it waits in cover beside him).</summary>
    internal const byte HoldNone = 0, HoldCover = 1, HoldShock = 2, HoldBand = 3, HoldHurt = 4, HoldQueue = 5;

    /// <summary>How a mover strides: its own way, rushing in (no stops, a fast weave), or a scout (half the skitter).</summary>
    private enum Gait : byte { Walk, Rush, Scout }

    /// <summary>Set while Move runs for a stride stop: the stall timers hold instead of resetting, so a bug dashing into a wall still finds another way (plan 03 risks).</summary>
    [ThreadStatic, Save.Made("true only inside one Move call on this thread, never between steps")] private static bool _strideStop;

    private static readonly BattleData.StrideData NoStride = new(); private static readonly BattleData.CrowdCoverData NoCrowdCover = new(); private static readonly BattleData.HurtBackData NoHurtBack = new();
    private static readonly BattleData.CoverWeightData NoCoverWeight = new(); private static readonly BattleData.WillData NoWill = new(); private static readonly BattleData.FrontData NoFront = new();
    private BattleData.StrideData Sd => _d.Bugs.Stride ?? NoStride;

    private static uint Mix(uint a, uint b) { var h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u) * 0x85EBCA77u; h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15; return h; }
    private static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;
    /// <summary>Turns a direction by a (radians, the way yaw grows).</summary>
    private static void Rot(ref float x, ref float z, float a) { float c = MathF.Cos(a), s = MathF.Sin(a), nx = x * c + z * s; z = z * c - x * s; x = nx; }

    /// <summary>The bug's beat: its length (s), the beat number now, and seconds into it. Its length and phase come from its Id, so no two bugs move in step.</summary>
    private void BeatOf(in Body b, out float beat, out int n, out float into)
    {
        var s = Sd; float b0 = s.Beat is { Length: >= 2 } bb ? bb[0] : 0.7f, b1 = s.Beat is { Length: >= 2 } bc ? bc[1] : 1.5f; var h = Mix((uint)b.Id, 0x51EDu);
        beat = MathF.Max(0.2f, b0 + (b1 - b0) * Unit(h)); var t = _tick * (double)Dt + Unit(h >> 5 ^ h << 11) * beat; var whole = Math.Floor(t / beat); n = (int)(long)whole; into = (float)(t - whole * beat);
    }

    /// <summary>This beat's stop share (bugs.stride.stops, times the kind's skitter).</summary>
    private float StopShare(in Body b, int n, float skitter) { var t = Sd.Stops; if (t is not { Length: > 0 }) return 0; return Math.Clamp(t[Mix((uint)b.Id, (uint)n) % (uint)t.Length] * skitter, 0, 0.9f); }
    /// <summary>True: beat n leans to the other side from beat n - 1 (bugs.stride.alternate).</summary>
    private bool Flips(in Body b, int n) => Unit(Mix((uint)b.Id ^ 0xA5A5u, (uint)n)) < Sd.Alternate;

    /// <summary>Rule 3: the dash's speed so the forward pace holds through the stop, the lean and the slow start; never past run × bugs.stride.dashMost.</summary>
    private float DashSpeed(BattleData.KindData k, float run, float stop, float lean, float dashTime)
    {
        var s = Sd; var v = run * s.Pace / MathF.Max(0.2f, (1 - stop) * MathF.Cos(MathF.Min(1.4f, MathF.Abs(lean))));
        var a = MathF.Min(1, k.Accel * Dt / MathF.Max(0.5f, v) + 0.08f); var ramp = dashTime / MathF.Max(1e-3f, dashTime + Dt * (1 / a - 1)); v /= MathF.Max(0.3f, ramp);
        return MathF.Min(v, run * MathF.Max(1, s.DashMost));
    }

    /// <summary>One tick of a bug moving on the stride clock towards its goal (way unit ux, uz; d metres to go; run its straight speed). True: it moved this tick (the caller is done).
    /// False: not now (too close, in a trench, climbing, wild, a kind that doesn't skitter): the caller moves it as before.</summary>
    private bool Stride(int i, ref Body b, Household h, BattleData.KindData k, float run, float ux, float uz, float d, Gait gait)
    {
        if (run < 0.5f || d < 3 || b.InTrench || b.Riding || b.Climb > 0 || b.Over > 0 || b.Stuck > 0 || _w is not null && Wild(h)) return false;
        var s = Sd; var skit = k.Skitter * (gait == Gait.Scout ? 0.5f : 1); if (skit <= 0) return false;
        var rush = gait == Gait.Rush || h.Forced || b.Rushed; var calm = !rush && _w is not null && CalmAt(b.X, b.Z, Side.Bugs); var light = calm || rush;
        var danger = light ? 0 : DangerAt(h, b.X, b.Z); var hurt = b.Hurt > 0.2f; var fire = !light && (danger >= s.DangerFull || hurt);
        var lean = calm ? s.Calm : rush ? s.RushSwerve : hurt ? s.Hard : s.Calm + (s.Hard - s.Calm) * Math.Clamp(danger / MathF.Max(0.01f, s.DangerFull), 0, 1); lean *= skit; if (Narrow(b.X, b.Z, ux, uz)) lean = 0;
        BeatOf(b, out var beat, out var n, out var into); var was = (b.Stride & StWas) != 0; var fresh = !was || b.Beat != (byte)n; b.Stride |= StOn;
        var side = (b.Stride & StRight) != 0 ? 1f : -1f; if (fresh) { side = !was ? Unit(Mix((uint)b.Id, (uint)n ^ 0x3C3Cu)) < 0.5f ? 1 : -1 : Flips(b, n) ? -side : side; b.Stride = (byte)(side > 0 ? b.Stride | StRight : b.Stride & ~StRight); }
        if (light)
        {
            // Far from the enemy, or rushing in: a weave, no stops, no promised ends.
            b.Stride &= unchecked((byte)~(StFull | StNext | StGoCover | StNextCover | StStops)); b.Beat = (byte)n; b.Lean = side * lean;
            float hx = ux, hz = uz; Rot(ref hx, ref hz, b.Lean); var v = MathF.Min(run * MathF.Max(1, s.DashMost), run / MathF.Max(0.3f, MathF.Cos(lean))); Round2(ref b, ref hx, ref hz); Move(i, ref b, hx * v, hz * v, true); Do(ref b, Act.Run); return true;
        }
        var stop = StopShare(b, n, skit); var dashT = beat * (1 - stop);
        if (fresh || (b.Stride & StFull) == 0) NewDash(i, ref b, h, k, run, ux, uz, n, beat, side, lean, stop, dashT, fire);
        var mayStop = (b.Stride & StStops) != 0; float gx = b.GoX - b.X, gz = b.GoZ - b.Z, gd = MathF.Sqrt(gx * gx + gz * gz);
        if (into < dashT || !mayStop)
        {
            float tx = gx, tz = gz, td = gd, left = dashT - into; if (into >= dashT || gd < 0.4f) { if ((b.Stride & StNext) != 0) { tx = b.NextX - b.X; tz = b.NextZ - b.Z; td = MathF.Sqrt(tx * tx + tz * tz); left = beat - into + dashT; } else { tx = ux; tz = uz; td = 1; left = 1; } }
            if (td < 0.3f) { tx = ux; tz = uz; td = 1; }
            var v = Math.Clamp(td / MathF.Max(Dt, left), run * 0.5f, run * MathF.Max(1, s.DashMost)); float hx = tx / td, hz = tz / td; Round2(ref b, ref hx, ref hz); Move(i, ref b, hx * v, hz * v, true); Do(ref b, Act.Run); return true;
        }
        // The stop at the end of the dash: it brakes over bugs.stride.brake and stands (in cover if the dash ended there: lower in the hit rule). Pushed hard by those behind, it moves on.
        var since = into - dashT; var sp = MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ); var want = since < s.Brake && s.Brake > 0 ? sp * (1 - since / s.Brake) : 0; float wx = 0, wz = 0; if (want > 0 && sp > 0.01f) { wx = b.VX / sp * want; wz = b.VZ / sp * want; }
        float x0 = b.X, z0 = b.Z; _strideStop = true; try { Move(i, ref b, wx, wz, want > 0); } finally { _strideStop = false; }
        var pushed = want <= 0 && (b.X - x0) * (b.X - x0) + (b.Z - z0) * (b.Z - z0) > s.Yield * Dt * s.Yield * Dt; if (pushed) b.Stride &= unchecked((byte)~StStops); // the stop ends: on to the next dash's end from the next tick
        var stopLen = beat - dashT; Do(ref b, pushed || stopLen < 0.2f ? Act.Run : (b.Stride & StGoCover) != 0 ? Act.TakeCover : Act.Idle); return true;
    }

    /// <summary>A new beat on the full clock: the promised end becomes this dash's end (or a new one is picked when there is none to keep), and the dash after it is picked and promised.</summary>
    private void NewDash(int i, ref Body b, Household h, BattleData.KindData k, float run, float ux, float uz, int n, float beat, float side, float lean, float stop, float dashT, bool fire)
    {
        var len = DashSpeed(k, run, stop, lean, dashT) * dashT; var breakAway = b.Hurt > Sd.BreakHurt; var skit = k.Skitter;
        var keep = (b.Stride & (StFull | StNext)) == (StFull | StNext) && (b.NextX - b.X) * (b.NextX - b.X) + (b.NextZ - b.Z) * (b.NextZ - b.Z) < (len * 1.8f + 4) * (len * 1.8f + 4);
        bool cover; float gx, gz; if (keep) { gx = b.NextX; gz = b.NextZ; cover = (b.Stride & StNextCover) != 0; } else cover = Pick(b, h, b.X, b.Z, ux, uz, side, lean, len, breakAway, out gx, out gz);
        b.GoX = gx; b.GoZ = gz; var stop1 = StopShare(b, n + 1, skit); var dashT1 = beat * (1 - stop1); var len1 = DashSpeed(k, run, stop1, lean, dashT1) * dashT1; var side1 = Flips(b, n + 1) ? -side : side;
        var cover1 = Pick(b, h, gx, gz, ux, uz, side1, lean, len1, breakAway && keep, out var nx, out var nz); b.NextX = nx; b.NextZ = nz;
        var flags = (byte)(b.Stride & ~(StGoCover | StNextCover | StStops)); flags |= StFull | StNext; if (cover) flags |= StGoCover; if (cover1) flags |= StNextCover; if (stop > 0 && (!fire || cover)) flags |= StStops;
        b.Stride = flags; b.Beat = (byte)n; b.Lean = side * lean;
    }

    /// <summary>B.3: where a dash from fx, fz ends: stride.picks points at stride.reach metres along the way, inside the lean, each scored by the danger there less cover.weight × its cover
    /// (less stride.offWay for each radian off the lean; every other pick stride.oddReach as far); points that can't be walked to are dropped. Breaking away (hurt past stride.breakHurt): away from the worst gun it knows that sees it, at one of
    /// stride.breakAngles to either side; with none known, square to its run. True: the end is in cover.</summary>
    private bool Pick(in Body b, Household h, float fx, float fz, float ux, float uz, float side, float lean, float len, bool breakAway, out float px, out float pz)
    {
        var s = Sd; float r0 = s.Reach is { Length: >= 2 } rr ? rr[0] : 4, r1 = s.Reach is { Length: >= 2 } rs ? rs[1] : 12; var r = Math.Clamp(len, r0, MathF.Max(r0, r1)); float bx = ux, bz = uz; var spread = lean; var worst = WorstGun(h, fx, fz);
        if (breakAway)
        {
            if (worst >= 0) { var l = _g.Lookout[worst]; float gx = l.X - fx, gz = l.Z - fz, gl = MathF.Max(0.1f, MathF.Sqrt(gx * gx + gz * gz)); bx = gx / gl; bz = gz / gl; var ang = s.BreakAngles is { Length: > 0 } ba ? ba[Mix((uint)b.Id, (uint)_tick) % (uint)ba.Length] : 130; Rot(ref bx, ref bz, side * ang * (MathF.PI / 180)); }
            else Rot(ref bx, ref bz, side * MathF.PI / 2); spread = 0.25f;
        }
        var picks = Math.Clamp(s.Picks, 1, 8); var best = -1e9f; px = fx; pz = fz; var found = false; var bestCover = false; var cw = (_d.Bugs.Cover ?? NoCoverWeight).Weight;
        for (var j = 0; j < picks; j++)
        {
            var a = side * (picks == 1 ? spread : spread * (1 - 2f * j / (picks - 1))); var dist = Math.Clamp(r * (j % 2 == 0 ? 1 : s.OddReach), r0, MathF.Max(r0, r1)); float hx = bx, hz = bz; Rot(ref hx, ref hz, a);
            float cx = fx + hx * dist, cz = fz + hz * dist; if (!Walkable(fx, fz, cx, cz, dist)) continue; var cover = CoverAt(h, cx, cz, worst); var score = -DangerAt(h, cx, cz) + cw * cover - s.OffWay * MathF.Abs(a - side * spread);
            if (score > best) { best = score; px = cx; pz = cz; found = true; bestCover = cover >= 0.5f; }
        }
        if (!found) { var r2 = MathF.Min(r, 4); float cx = fx + ux * r2, cz = fz + uz * r2; if (Walkable(fx, fz, cx, cz, r2)) { px = cx; pz = cz; } }
        return found && bestCover;
    }

    /// <summary>The worst gun this household knows of that sees the place (its lookout), or -1. Reads only.</summary>
    private int WorstGun(Household h, float x, float z) { var m = _g.Seen(x, z); var worst = -1; var w = 0.1f; while (m != 0) { var k = First(m); m &= m - 1; if (h.Gun[k] > w) { w = h.Gun[k]; worst = k; } } return worst; }

    /// <summary>A dash's end can be walked to: on the planet, not inside anything, open and dry on the way there (the long ways' own test), no steeper than stride.steepest,
    /// not deep water, not standing wire.</summary>
    private bool Walkable(float fx, float fz, float x, float z, float dist)
    {
        var edge = _g.Half - 4; if (MathF.Abs(x) > edge || MathF.Abs(z) > edge || _g.Stuck(x, z)) return false;
        if (_w is not null && (!_g.Clear(fx, fz, x, z) || _g.Water(x, z) > 0.6f || WireCost(x, z) > 0)) return false;
        return _g.Walk(x, z) - _g.Walk(fx, fz) <= Sd.Steepest * MathF.Max(1, dist);
    }

    /// <summary>Within stride.narrow of a ford, a tunnel mouth or a building's door (the narrow map, BattleSim.War.Danger.cs), a wall to either side, or wire ahead (its gap): no swerve.</summary>
    private bool Narrow(float x, float z, float ux, float uz)
    {
        if (_w is null) return false; var r = Sd.Narrow; if (r <= 0) return false; if (_g.Water(x, z) > 0.05f || NarrowAt(x, z)) return true;
        return _g.Stuck(x + uz * r, z - ux * r) || _g.Stuck(x - uz * r, z + ux * r) || WireCost(x + ux * r, z + uz * r) > 0;
    }

    /// <summary>B.3: how much cover a place gives (no new map): out of sight of the worst known gun that sees it (the old Hole test, only when such a gun is known: 1), down in a crater deeper
    /// than cover.dip (cover.crater), under a trench's lip (cover.lip), against one of our wrecks or a dead Tunnel or Shield bug of theirs (cover.wreck: their own wrecks are cover first; a dash
    /// that passes close hugs them).</summary>
    private float CoverAt(Household h, float x, float z, int worst)
    {
        var cv = _d.Bugs.Cover ?? NoCoverWeight; var c = 0f; var y = _g.Walk(x, z); if (worst >= 0) { var l = _g.Lookout[worst]; if (!_g.Clear(l.X, l.Y, l.Z, x, y + 0.55f, z, 0.5f)) c += 1; }
        var rim = (_g.Walk(x + 2.5f, z) + _g.Walk(x - 2.5f, z) + _g.Walk(x, z + 2.5f) + _g.Walk(x, z - 2.5f)) * 0.25f; if (rim - y > cv.Dip) c += cv.Crater;
        if (_w is not null && !_g.Dug(x, z) && (_g.Dug(x + 2, z) || _g.Dug(x - 2, z) || _g.Dug(x, z + 2) || _g.Dug(x, z - 2))) c += cv.Lip;
        if (Beside(x, z, 3)) c += cv.Wreck; return c;
    }

    /// <summary>A wreck of ours or a dead Tunnel or Shield bug of theirs within so many metres of the place.</summary>
    private bool Beside(float x, float z, float within)
    {
        if (_w is { WreckCount: > 0 } w) for (var k = 0; k < w.Wrecks.Length; k++) { ref readonly var r = ref w.Wrecks[k]; if (!r.Used) continue; float dx = r.X - x, dz = r.Z - z; if (dx * dx + dz * dz < (within + 2.5f) * (within + 2.5f)) return true; }
        for (var k = 0; k < _carcass.Length; k++)
        {
            var c = _carcass[k]; if ((uint)c >= (uint)_s.Length || c == 0 && _s[0].Side != Side.Bugs) continue; ref readonly var s = ref _s[c]; if (s.Gone || s.Alive || s.Side != Side.Bugs) continue; var r = _d.Kinds[s.Kind].Radius + within; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz < r * r) return true;
        }
        return false;
    }

    /// <summary>The best cover within radius of x, z (8 points on two rings, turned by the bug's own hash), no further than within metres from ax, az; false when none gives cover.</summary>
    private bool CoverNear(in Body b, Household h, float x, float z, float radius, float ax, float az, float within, out float px, out float pz)
    {
        px = x; pz = z; var worst = WorstGun(h, x, z); var best = 0.45f; var found = false; var turn = Unit(Mix((uint)b.Id, (uint)(_tick / 20))) * MathF.Tau;
        for (var j = 0; j < 8; j++)
        {
            var a = turn + j * (MathF.Tau / 8) + (j & 1) * 0.4f; var r = radius * (j < 4 ? 0.45f : 1); float cx = x + MathF.Sin(a) * r, cz = z + MathF.Cos(a) * r;
            if ((cx - ax) * (cx - ax) + (cz - az) * (cz - az) > within * within || !Walkable(b.X, b.Z, cx, cz, r)) continue; var c = CoverAt(h, cx, cz, worst) - DangerAt(h, cx, cz) * 0.1f; if (c > best) { best = c; px = cx; pz = cz; found = true; }
        }
        return found;
    }

    /// <summary>True while it runs a dash whose end it promised to the hit rule (on the full clock, before the dash's time is up): a new choice may not take it elsewhere until then.</summary>
    private bool Dashing(in Body b)
    {
        if ((b.Stride & (StWas | StFull)) != (StWas | StFull)) return false; BeatOf(b, out var beat, out var n, out var into); return b.Beat == (byte)n && into < beat * (1 - StopShare(b, n, _d.Kinds[b.Kind].Skitter));
    }

    /// <summary>The bug holds at a spot (State 4: it runs there and waits, TakeCover), for so many seconds, for a reason; its promised dashes are given up.</summary>
    private static void HoldAt(ref Body b, float x, float z, float seconds, byte why) { b.GoX = x; b.GoZ = z; b.State = 4; b.Wait = seconds; b.HoldWhy = why; b.Stride &= unchecked((byte)~(StFull | StNext)); }

    /// <summary>Its tick began: what it did on the clock last tick is "was"; nothing is on the clock until a mover says so. A bug that was off the clock keeps no promise (an old one would
    /// send it back to where it once meant to go). First in Bug().</summary>
    private static void StrideTick(ref Body b) => b.Stride = (byte)((b.Stride & StOn) != 0 ? (b.Stride | StWas) & ~StOn : b.Stride & ~(StWas | StOn | StFull | StNext));

    /// <summary>In SnapBodies: what this bug has promised to the hit rule. On the full clock: the time left of this dash (to its end, at its pace), the stop after it, and the velocity of the
    /// next dash; on the weave: the rest of the beat and the next beat's lean. Off the clock: zeros (Meets keeps the straight-line guess). Parallel pieces: writes only s.</summary>
    partial void StrideSnap(int i, ref Body b, ref Snap s)
    {
        if ((uint)i < (uint)_leanOn.Length) _leanOn[i] = b.Side == Side.Humans && (b.Role is Role.Medic or Role.Engineer or Role.Launcher || b.Load != 0 && b.Role is not (Role.Driver or Role.Hand)); // for Prey (03 B.5): bodies read the snapshot
        s.LegLeft = s.StopLeft = s.NextVX = s.NextVZ = 0; if (b.Side != Side.Bugs || (b.Stride & StOn) == 0 || b.Act == Act.Dead || b.Gone || b.Move != 0) return;
        BeatOf(b, out var beat, out var n, out var into); var sp = MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ);
        if ((b.Stride & StFull) == 0)
        {
            if (sp < 0.3f) return; float vx = b.VX / sp, vz = b.VZ / sp; var next = Flips(b, n + 1) ? -b.Lean : b.Lean; Rot(ref vx, ref vz, next - b.Lean); s.LegLeft = MathF.Max(Dt, beat - into); s.NextVX = vx * sp; s.NextVZ = vz * sp; return;
        }
        var k = _d.Kinds[b.Kind]; var stop = StopShare(b, n, k.Skitter); var dashT = beat * (1 - stop); float gx = b.GoX - b.X, gz = b.GoZ - b.Z, gd = MathF.Sqrt(gx * gx + gz * gz);
        float leg, stopLeft; if ((b.Stride & StStops) != 0) { leg = into < dashT ? MathF.Min(dashT - into, gd / MathF.Max(0.5f, sp)) : 0; stopLeft = MathF.Max(0, beat - into - leg); } else { leg = MathF.Max(Dt, beat - into); stopLeft = 0; }
        s.LegLeft = leg; s.StopLeft = stopLeft; if ((b.Stride & StNext) == 0) return; var stop1 = StopShare(b, n + 1, k.Skitter); var dashT1 = MathF.Max(0.1f, beat * (1 - stop1));
        s.NextVX = (b.NextX - b.GoX) / dashT1; s.NextVZ = (b.NextZ - b.GoZ) / dashT1;
    }

    /// <summary>The fastest any bug can dash (m/s): the hit rule's search band widens by it (A.4 fix 4). Worked out from bodies.json once.</summary>
    [Save.Made("worked out from bodies.json")] private float _fastest = -1;
    private float Fastest { get { if (_fastest < 0) { var f = 0f; foreach (var k in _d.Kinds) if (k.Side == "bugs") f = MathF.Max(f, k.Run); _fastest = f * MathF.Max(1, Sd.DashMost); } return _fastest; } }

    /// <summary>B.4 / 06 B.3 (Q9): the nest's mood word: "Holding" while it holds in cover, "Falling back" while it falls back to gather; null otherwise (a pressing nest says its plan, "Attacking").</summary>
    partial void MoodWord(Household h, ref string? word)
    {
        if (h.Forced || h.Plan != Plan.Attack) return; if (h.Leg is 1 or 2) word = "Falling back"; else if (h.Band == (byte)WillBand.Hold && !h.HoldSpent) word = "Holding"; else if (h.Band == (byte)WillBand.GoHome) word = "Going home";
    }
}
