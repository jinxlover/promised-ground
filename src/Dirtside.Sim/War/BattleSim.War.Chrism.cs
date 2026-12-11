using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.1, v031-medbug (E:/Dirtside-data/v031-prep/06-medic-bug-and-press.md): the Medbug, the bugs' Chrism (part A), and the person's charge for bugs (part B).
// - Who tends whom is chosen once a second on one thread (StepChrisms, beside StepMedics): a patient is a bug of the Medbug's own household, hurt below chrism.pickBelow, bleeding or
//   with a part to grow back, standing on the ground, within chrism.pickReach. One patient each, one Medbug per patient. The link is _tends[medbug] (the patient's place, -1 none).
// - A Medbug's own tick (Tends, any thread) writes only itself and its own _tends entry, and reads its patient only through the snapshot (_s): Move, Phase, Aloft, place, speed.
//   It runs to the patient's flank, climbs on (Act.Board, chrism.climbTime) when the patient is slower than chrism.climbCatch, rides (Act.Ride) at the patient's back point
//   (bodies.json "backs", the same point the picture seats it on), and every chrism.spitEvery seconds spits a gob (Act.Fire, FxKind.Salve). It never fights (Sense skips it).
//   On a back its Climb is its height above the ground, so the table, a leap and a death on a back all start where it is.
// - It gets off by a real leap from where it is (Air, VY: it falls under 8.83 m/s2 in its own tick, sideways to a free spot beside the patient): when the patient is whole,
//   the sac is dry, the link is cut (the patient died, was moved, burrowed, a blast knocked it off), or the patient is thrown. Through a kill move it hops off to the tail side
//   and keeps its link, and climbs back on when the move ends. Through a big bug's charge it stays on; it never starts a climb in the charge's Brace, Run, Wheel or Back.
// - The deed pass (SalveDeed, one thread) heals: health up by the gob, bleeding stopped, the sac down by what was given, and one lost part at a time grows back over chrism.regrow
//   seconds of tending (GrowPart, Grow; the picture scales it in). Shell chips are not healed: the salve heals flesh.
// - An empty sac is filled at a Basket bug of its household (or the nest's mouth) in chrism.refillTime seconds for chrism.refillSap food, paid on the one thread.
// - Cut off, it gets off and holds still; wild, it spills its sac on the ground and runs with the rest.
// Nothing here allocates once the war runs: the arrays are made once (lazily, on the one thread) and every loop runs over fixed ranges.
public sealed partial class BattleSim
{
    private BattleData.ChrismData Ch => _d.Chrism;

    /// <summary>Per body: where an empty Medbug goes to fill its sac: a Basket bug's place, -2 its nest's mouth, -1 nowhere. Sized on the one thread (StepChrisms); an old save may lack it.</summary>
    private int[] _fill = [];
    /// <summary>Per household (plan 06 B.4): the point of the person's charge, and the tick since which no man was within commands.sting of it (an Attack charge ends after press.calm s).</summary>
    private float[] _chargeX = [], _chargeZ = []; private int[] _chargeCalm = [];
    /// <summary>Health the Medbugs gave in the Hive's attack now (its Began tick, -1 none): one line of the Hive's thinking when it ends.</summary>
    private float _healedNow; private int _healedAttack = -1;
    /// <summary>Each kind's back point (metres ahead of its middle, up from its feet): bodies.json "backs", or most of its height on its middle. Worked out once.</summary>
    [Save.Made("worked out from the data when first asked")] private float[]? _backAhead, _backUp;
    /// <summary>Set in Kill for the Death happening's lift: the height a Medbug died at on a back or in a leap (0 for anyone else). One thread.</summary>
    [Save.Made("set and read within one Kill")] private float _chrismLift;

    // ---- The back point.

    private void MakeBacks()
    {
        var n = _d.Kinds.Length; var ahead = new float[n]; var up = new float[n];
        for (var k = 0; k < n; k++) { up[k] = _d.Kinds[k].Height * 0.8f; foreach (var p in _d.Backs) if (p.Name == _d.Kinds[k].Name) { ahead[k] = p.Ahead; if (p.Up > 0) up[k] = p.Up; } }
        _backUp = up; _backAhead = ahead; // the second written last: a reader that sees it sees both
    }
    private float BackAhead(int kind) { var a = _backAhead; if (a is null) { MakeBacks(); a = _backAhead!; } return (uint)kind < (uint)a.Length ? a[kind] : 0; }
    private float BackUp(int kind) { if (_backAhead is null) MakeBacks(); var u = _backUp!; return (uint)kind < (uint)u.Length ? u[kind] : 1; }

    /// <summary>The patient's place in the list, or -1. Any thread.</summary>
    private int PatientOf(int i) => (uint)i < (uint)_tends.Length ? _tends[i] : -1;
    private void Let(int i, int p) { if ((uint)i < (uint)_tends.Length) _tends[i] = p; }
    /// <summary>A Medbug with a patient, or on its way to fill its sac or filling it: it never coasts (BattleSim.War.Quiet.cs), as its climb, its spits and its filling time run on its own tick. Any thread.</summary>
    private bool ChrismBusy(int i) => PatientOf(i) >= 0 || (uint)i < (uint)_fill.Length && _fill[i] != -1;

    /// <summary>A Medbug on a back (climbing on, riding or spitting there): what the table flags OnBack. Any thread.</summary>
    private bool OnBack(int i, in Body b) => b.Role == Role.Chrism && b.Act is Act.Board or Act.Ride or Act.Fire && b.Air <= 0 && b.VY == 0 && PatientOf(i) >= 0;

    /// <summary>The table (SnapBodies): a Medbug's feet above the ground under it: on a back its height there, in a leap its height in the air. False for anyone else.</summary>
    private bool ChrismFoot(int i, in Body b, out float lift)
    {
        lift = 0; if (b.Role != Role.Chrism) return false; if (b.Air > 0 || b.VY != 0) { lift = MathF.Max(0, b.Air); return true; }
        if (!OnBack(i, b)) return false; lift = b.Climb; return true;
    }

    /// <summary>A body that may be tended (StepChrisms, one thread: reads _b): of the household, alive and able, standing on the ground, not a Medbug, not in a room, a trench, a tunnel,
    /// a kill move or the air, not climbing a wall, not coming up out of the ground, not riding.</summary>
    private bool Tendable(int j, Household h)
    {
        ref readonly var q = ref _b[j]; return q.Able && q.Group == h.I && q.Side == Side.Bugs && q.Role != Role.Chrism && !q.Riding && !q.InTrench && q.Where != WhereIs.Room && q.Move == 0 && q.Air <= 0 && q.VY == 0
            && q.Act is not (Act.Climb or Act.Burrow or Act.Emerge) && !Rises(q) && Errand(j) == ErrandNone && !IsVehicle(j);
    }
    /// <summary>How much a bug needs tending: hurt below chrism.pickBelow (its lost share), bleeding, or a part to grow back (legs, working limbs, plates; never the head).</summary>
    private float Need(in Body q)
    {
        var share = q.Hp / MathF.Max(1, q.Full); if (q.Hp < q.Full * Ch.PickBelow) return 1 - share; if (q.Bleed > 0) return MathF.Max(0.05f, 1 - share); return (q.PartsLost & RegrowMask(q)) != 0 ? 0.02f : 0; /* v0.3.3 (v033-bomber): a Mourner's wings too */
    }
    private float Worth(int kind) { var name = _d.Kinds[kind].Name; foreach (var w in Ch.Worth ?? []) if (w.Name == name) return w.Worth; return 1; }
    private static bool Whole(in Body q) => q.Hp >= q.Full && q.Bleed <= 0 && (q.PartsLost & RegrowMask(q)) == 0; // v0.3.3 (v033-bomber): RegrowMask

    // ---- Once a second (one thread).

    partial void StepChrisms()
    {
        if (_w is null || ChrismKind < 0) return; var n = _b.Length; if (_tends.Length != n) { _tends = new int[n]; Array.Fill(_tends, -1); } if (_fill.Length != n) { _fill = new int[n]; Array.Fill(_fill, -1); } // an old save: made once
        if (_backAhead is null) MakeBacks(); Span<int> medics = stackalloc int[32]; Span<int> taken = stackalloc int[32];
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0) continue; var m = 0; var wild = Wild(h); var cut = (uint)h.I < (uint)_hive.Cut.Length && _hive.Cut[h.I] >= 0;
            for (var i = h.First; i < h.First + h.Used && m < medics.Length; i++) if (_b[i].Role == Role.Chrism && _b[i].Able && Errand(i) == ErrandNone) medics[m++] = i;
            if (m == 0) continue; var t = 0;
            // Links that no longer hold: the patient died, went, was moved or is no longer of the nest; two on one patient (the later lets go); whole again, or the sac dry.
            for (var k = 0; k < m; k++)
            {
                var i = medics[k]; var p = _tends[i]; if (p < 0) continue; var keep = (uint)p < (uint)n && _b[p].Alive && !_b[p].Gone && (_b[p].Group == h.I || WingPatient(p)) /* v0.3.3 (v033-bomber): a lame Mourner of a flight nearby */ && _b[p].Role != Role.Chrism && !wild && !cut;
                for (var o = 0; o < t && keep; o++) if (taken[o] == p) keep = false; if (keep && (Whole(_b[p]) || _b[i].Sac < 1)) keep = false;
                if (!keep) { if (_b[i].Act is Act.Board or Act.Ride or Act.Fire) LeapOff(i, ref _b[i], p, false); else _tends[i] = -1; continue; } if (t < taken.Length) taken[t++] = p; // off the back by a leap beside it
            }
            if (wild || cut) continue; // no new patients: Tends spills or holds still
            // Empty sacs: where to fill, and the filling paid once the Medbug has stood there chrism.refillTime seconds (the Hive can't pay: it waits).
            for (var k = 0; k < m; k++)
            {
                var i = medics[k]; ref var b = ref _b[i]; if (_tends[i] >= 0 || b.Sac >= Ch.SpitHeal && _fill[i] == -1) continue;
                if (b.Sac >= Ch.Sac) { _fill[i] = -1; b.Work = 0; continue; }
                var f = _fill[i]; if (f >= 0 && ((uint)f >= (uint)n || !_b[f].Able || _b[f].Group != h.I || _b[f].Role != Role.Porter || _b[f].Carries >= 0)) f = -1;
                if (f == -1) { f = -2; var bd = Ch.RefillReach * Ch.RefillReach; for (var j = h.First; j < h.First + h.Used; j++) { ref readonly var q = ref _b[j]; if (q.Role != Role.Porter || !q.Able || q.Carries >= 0) continue; var d = (q.X - b.X) * (q.X - b.X) + (q.Z - b.Z) * (q.Z - b.Z); if (d < bd) { bd = d; f = j; } } }
                if (_fill[i] != f) b.Work = 0; _fill[i] = f;
                if (b.Work >= Ch.RefillTime) { var cost = new Cost(0, 0, 0, (int)MathF.Ceiling(Ch.RefillSap)); if (cost.Food <= 0 || CanPay(Side.Bugs, cost)) { if (cost.Food > 0) Pay(Side.Bugs, cost); b.Sac = Ch.Sac; b.Work = 0; _fill[i] = -1; } }
            }
            // New patients for the free Medbugs with salve: the one who needs it most first (worth to the nest, how hurt, bleeding twice, nearer first).
            for (var k = 0; k < m; k++)
            {
                var i = medics[k]; ref readonly var b = ref _b[i]; if (_tends[i] >= 0 || b.Sac < Ch.SpitHeal || _fill[i] != -1 || b.Air > 0) continue; var best = -1; var bs = 0f; var reach = Ch.PickReach * Ch.PickReach;
                for (var j = h.First; j < h.First + h.Used; j++)
                {
                    ref readonly var q = ref _b[j]; if (q.Role == Role.Chrism || !q.Able) continue; var need = Need(q); if (need <= 0) continue; var d = (q.X - b.X) * (q.X - b.X) + (q.Z - b.Z) * (q.Z - b.Z); if (d > reach || !Tendable(j, h)) continue;
                    var tended = false; for (var o = 0; o < t; o++) if (taken[o] == j) { tended = true; break; } if (tended) continue;
                    var s = need * Worth(q.Kind) * (q.Bleed > 0 ? 2 : 1) / (1 + MathF.Sqrt(d) / 20); if (s > bs) { bs = s; best = j; }
                }
                if (best < 0) best = LamePatient(i, taken[..t]); /* v0.3.3 (v033-bomber): none of its own: a lame Mourner of a flight within its reach */
                if (best < 0) continue; _tends[i] = best; Stir(i); /* v0.3.7 (pace, S1) */ if (t < taken.Length) taken[t++] = best;
            }
        }
        // The Hive's attack: one line of its thinking when it ends, if its Medbugs healed anybody.
        var now = _hive.Now; var at = now?.Began ?? -1; if (at != _healedAttack) { if (_healedAttack >= 0 && _healedNow >= 1) Think($"Medbugs healed {_healedNow:F0} this attack", now?.X ?? 0, now?.Z ?? 0); _healedAttack = at; _healedNow = 0; }
    }

    // ---- A Medbug's own tick (any thread: writes only itself and _tends[i]).

    partial void Tends(int i, ref Body b, Household h, FxList fx, ref bool took)
    {
        if (_w is null) return; // a Medbug put in a battle stands with its household
        var k = _d.Kinds[b.Kind]; b.InTrench = false;
        if (b.Air > 0 || b.VY != 0) { Falls(ref b); took = true; return; } // in a leap off a back
        var p = PatientOf(i); var on = b.Act is Act.Board or Act.Ride or Act.Fire; b.Job = p >= 0 ? BodyJob.Treating : BodyJob.None; // plan 06 A.8: the job "Treating" (the hover says it through InspectBug's BugTreats)
        if (on && p < 0) { LeapOff(i, ref b, -1, false); took = true; return; } // the link was cut without a leap (02's regroup moves): it lets go where it is
        // Errands (a tunnel, a walk to join), wild, cut off: off the back first.
        var wild = Wild(h); var cut = (uint)h.I < (uint)_hive.Cut.Length && _hive.Cut[h.I] >= 0;
        if (Errand(i) != ErrandNone || wild || cut)
        {
            if (on) { LeapOff(i, ref b, p, false); took = true; return; } if (p >= 0) Let(i, -1);
            if (wild) { if (b.Sac > 0) { ref var f = ref fx.Add(FxKind.Salve, i, -1); f.P = b.Sac; } return; } // spills it all on the ground once, then runs with the rest
            if (Errand(i) != ErrandNone) return; Move(i, ref b, 0, 0, false); if (b.Act != Act.Idle) Do(ref b, Act.Idle); took = true; return; // cut off: holds still
        }
        if (p >= 0) { Tend(i, ref b, p, k, fx); took = true; return; }
        b.Climb = 0; if (b.Act == Act.Fire) Do(ref b, Act.Idle);
        // Empty: to a Basket bug of its household, or the nest's mouth, and stands there while it fills (StepChrisms pays).
        var fill = (uint)i < (uint)_fill.Length ? _fill[i] : -1; if (fill == -1) return;
        float gx, gz; var near = k.Radius + Ch.FillNear; if (fill >= 0 && (uint)fill < (uint)_s.Length && _s[fill].Alive) { gx = _s[fill].X; gz = _s[fill].Z; near += _d.Kinds[_s[fill].Kind].Radius; } else { gx = h.HomeX; gz = h.HomeZ; }
        var pace = b.Pace * (1 - 0.22f * BitOperations.PopCount((uint)(b.PartsLost & 15))); float dx = gx - b.X, dz = gz - b.Z, dist = MathF.Sqrt(dx * dx + dz * dz);
        if (dist > near) { b.Work = 0; Move(i, ref b, dx / dist * k.Run * pace, dz / dist * k.Run * pace, true); Do(ref b, Act.Run); }
        else { b.Work += Dt; Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(dx, dz), k.Turn * Dt); Do(ref b, Act.Idle); }
        took = true;
    }

    /// <summary>With a patient: to its flank, on, riding and spitting, or waiting behind it. Reads the patient through the snapshot only.</summary>
    private void Tend(int i, ref Body b, int p, BattleData.KindData k, FxList fx)
    {
        var c = Ch; if ((uint)p >= (uint)_s.Length) { Let(i, -1); return; } ref readonly var s = ref _s[p]; var on = b.Act is Act.Board or Act.Ride or Act.Fire;
        if (!s.Alive || s.Gone || s.Inside || s.Group != b.Group && s.Kind != MournerKind /* v0.3.3 (v033-bomber): a lame Mourner of a flight */ || s.Act is Act.Climb or Act.Burrow or Act.Emerge || s.Aloft) { if (on) LeapOff(i, ref b, p, false); else Let(i, -1); return; } // gone where nobody follows, or thrown: let go at once
        if (on && s.Move != 0) { LeapOff(i, ref b, p, true, true); return; } // it tears a man: hop off to the tail side, wait, climb on again after
        var speed = MathF.Sqrt(s.VX * s.VX + s.VZ * s.VZ); var charge = (ChargePhase)s.Phase is ChargePhase.Brace or ChargePhase.Run or ChargePhase.Wheel or ChargePhase.Back;
        float sy = MathF.Sin(s.Yaw), cy = MathF.Cos(s.Yaw), ahead = BackAhead(s.Kind), bx = s.X + s.VX * Dt + sy * ahead, bz = s.Z + s.VZ * Dt + cy * ahead;
        var up = BackUp(s.Kind) * (s.Act == Act.TakeCover ? 0.6f : 1) - (s.InTrench ? _field.TrenchDepth : 0);
        if (b.Act == Act.Board)
        {
            // A climb is cut short if the patient starts a charge or runs: it leaps off from the height it has reached, keeps the link and waits.
            if (charge || speed > c.ClimbCatch) { LeapOff(i, ref b, p, true); return; }
            var t = Math.Clamp(b.ActTime / MathF.Max(0.05f, c.ClimbTime), 0, 1); var e = t * t * (3 - 2 * t); float fromX = s.X + cy * b.FloorX + sy * b.FloorZ, fromZ = s.Z - sy * b.FloorX + cy * b.FloorZ; // the start, kept in the patient's frame
            b.X = fromX + (bx - fromX) * e; b.Z = fromZ + (bz - fromZ) * e; b.Climb = MathF.Max(0, up) * e; b.VX = s.VX; b.VZ = s.VZ; b.Yaw = b.AimYaw = Turn(b.Yaw, s.Yaw, k.Turn * Dt * 2);
            if (t >= 1) { Do(ref b, Act.Ride); b.Cool = MathF.Min(b.Cool, c.SpitEvery * 0.5f); } return;
        }
        if (on)
        {
            // Riding: at the back point, along the back, through anything the patient does on its feet (a big bug's charge too). Spits on its clock.
            var edge = _g.Half - 2; b.X = Math.Clamp(bx, -edge, edge); b.Z = Math.Clamp(bz, -edge, edge); b.Climb = MathF.Max(0, up); b.VX = s.VX; b.VZ = s.VZ; b.Yaw = b.AimYaw = s.Yaw; b.Node = -1;
            if (b.Act == Act.Fire && b.ActTime >= MathF.Min(c.SpitClip, c.SpitEvery * 0.8f)) Do(ref b, Act.Ride); // the spit clip played, it clings again
            if (b.Cool <= 0 && b.Sac >= 1) { b.Cool = c.SpitEvery; Do(ref b, Act.Fire); ref var f = ref fx.Add(FxKind.Salve, i, p); f.P = MathF.Min(c.SpitHeal, b.Sac); f.At = 0.5f; }
            return;
        }
        // On the ground: to its flank and up, or a body length behind it while it runs, charges or tears.
        b.Climb = 0; var pr = _d.Kinds[s.Kind].Radius; var side = (i & 1) == 0 ? 1f : -1f; float rx = cy * side, rz = -sy * side; var wait = charge || s.Move != 0 || speed > c.ClimbCatch;
        float gx = wait ? s.X - sy * (pr + k.Radius + c.Wait) : s.X + rx * (pr + k.Radius * 0.6f) + sy * ahead * 0.5f, gz = wait ? s.Z - cy * (pr + k.Radius + c.Wait) : s.Z + rz * (pr + k.Radius * 0.6f) + cy * ahead * 0.5f;
        float dx = gx - b.X, dz = gz - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var pace = b.Pace * (1 - 0.22f * BitOperations.PopCount((uint)(b.PartsLost & 15)));
        if (!wait && d < 0.6f)
        {
            // Up: the climb starts from where it stands, kept as an offset in the patient's frame (so a patient that shuffles doesn't drag it through the air).
            float ox = b.X - s.X, oz = b.Z - s.Z; b.FloorX = ox * cy - oz * sy; b.FloorZ = ox * sy + oz * cy; Do(ref b, Act.Board); b.VX = s.VX; b.VZ = s.VZ; return;
        }
        if (d < 0.6f) { Move(i, ref b, s.VX, s.VZ, false); b.Yaw = b.AimYaw = Turn(b.Yaw, s.Yaw, k.Turn * Dt); Do(ref b, speed > 0.3f ? Act.Walk : Act.Idle); return; }
        var want = MathF.Min(k.Run * pace, d * 3 + speed); Move(i, ref b, dx / d * want, dz / d * want, true); Do(ref b, want > k.Walk * 1.2f ? Act.Run : Act.Walk);
    }

    /// <summary>Off a back by a leap from where it is: to a free spot beside the patient (its radius + its own + chrism.leapGap on its side, else the other side, else behind the tail),
    /// with the sideways speed that lands it there when it reaches the ground, plus the patient's own. keep: the link stays (it waits to climb on again). tail: behind the tail first.</summary>
    private void LeapOff(int i, ref Body b, int p, bool keep, bool tail = false)
    {
        var h0 = b.Act is Act.Board or Act.Ride or Act.Fire ? MathF.Max(0, b.Climb) : 0; b.Climb = 0; if (!keep) Let(i, -1); float vx = 0, vz = 0, lx = b.X, lz = b.Z;
        if ((uint)p < (uint)_s.Length)
        {
            ref readonly var s = ref _s[p]; var k = _d.Kinds[b.Kind]; var r = _d.Kinds[s.Kind].Radius + k.Radius + Ch.LeapGap; float sy = MathF.Sin(s.Yaw), cy = MathF.Cos(s.Yaw); var side = (i & 1) == 0 ? 1f : -1f;
            Span<float> tx = stackalloc float[3], tz = stackalloc float[3]; tx[0] = s.X + cy * side * r; tz[0] = s.Z - sy * side * r; tx[1] = s.X - cy * side * r; tz[1] = s.Z + sy * side * r; tx[2] = s.X - sy * r; tz[2] = s.Z - cy * r;
            var first = tail ? 2 : 0; lx = tx[first]; lz = tz[first]; for (var n = 0; n < 3; n++) { var m = (first + n) % 3; if (Landable(tx[m], tz[m], k.Radius)) { lx = tx[m]; lz = tz[m]; break; } }
            vx = s.VX; vz = s.VZ;
        }
        var t = MathF.Max(0.12f, MathF.Sqrt(2 * MathF.Max(h0, 0.05f) / global::Dirtside.Sim.Planet.Gravity)); b.VX = vx + (lx - b.X) / t; b.VZ = vz + (lz - b.Z) / t; b.VY = 0; b.Air = MathF.Max(0.02f, h0); Do(ref b, Act.Flinch);
    }

    /// <summary>Ground a small body can land on: on the map, not inside a building or a vehicle's box.</summary>
    private bool Landable(float x, float z, float r)
    {
        var edge = _g.Half - 3; if (MathF.Abs(x) > edge || MathF.Abs(z) > edge || _g.Stuck(x, z)) return false;
        for (var m = 0; m < _vliveN; m++) { var j = _vlive[m]; if (MathF.Abs(_vbox[j - FirstTruck].X - x) < 12 && MathF.Abs(_vbox[j - FirstTruck].Z - z) < 12 && BoxGap(j, x, z) < r) return false; }
        return true;
    }

    /// <summary>One tick of a living Medbug's leap: plain flight under gravity, no pushing, stopped by walls; on the ground it stands. No hurt from the fall (small and light).</summary>
    private void Falls(ref Body b)
    {
        var edge = _g.Half - 2; float nx = Math.Clamp(b.X + b.VX * Dt, -edge, edge), nz = Math.Clamp(b.Z + b.VZ * Dt, -edge, edge); if (_g.Stuck(nx, nz)) { nx = b.X; nz = b.Z; b.VX = b.VZ = 0; }
        b.X = nx; b.Z = nz; b.VY -= global::Dirtside.Sim.Planet.Gravity * Dt; b.Air += b.VY * Dt; if (b.VX * b.VX + b.VZ * b.VZ > 0.05f) b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(b.VX, b.VZ), 4 * Dt);
        if (b.Air <= 0) { b.Air = 0; b.VY = 0; b.VX = b.VZ = 0; b.LastX = b.X; b.LastZ = b.Z; Do(ref b, Act.Idle); }
    }

    // ---- The deed pass, Kill and blasts (one thread).

    partial void SalveDeed(in Fx f)
    {
        if ((uint)f.A >= (uint)_b.Length) return; ref var m = ref _b[f.A]; if (!m.Able || m.Role != Role.Chrism) return;
        if (f.B < 0) { if (m.Sac <= 0) return; _h.Add(new Happening(HappeningKind.Salve, f.At, m.Id, -1, 0, m.X, m.Z, 0.25f, new Vector3(MathF.Sin(m.Yaw), 0, MathF.Cos(m.Yaw)), m.Sac)); m.Sac = 0; return; } // wild: the whole sac on the ground
        if ((uint)f.B >= (uint)_b.Length || PatientOf(f.A) != f.B || m.Act is not (Act.Ride or Act.Fire)) return; ref var q = ref _b[f.B]; if (!q.Able || q.Group != m.Group && !WingPatient(f.B)) return; // v0.3.3 (v033-bomber): or a lame Mourner
        var give = MathF.Min(MathF.Min(f.P, m.Sac), MathF.Max(0, q.Full - q.Hp)); q.Hp += give; q.Bleed = 0; m.Sac = MathF.Max(0, m.Sac - give); // the first gob seals the wound; shell chips stay (the salve heals flesh)
        // One lost part at a time grows back while it is tended (legs, working limbs, plates; never the head): chrism.regrow seconds of gobs.
        var lost = q.PartsLost & RegrowMask(q); if (lost != 0) // v0.3.3 (v033-bomber): a Mourner's wing grows back too
        {
            if (q.GrowPart == 0 || (q.PartsLost & 1 << (q.GrowPart - 1)) == 0) { q.GrowPart = (byte)(BitOperations.TrailingZeroCount((uint)lost) + 1); q.Grow = 0; }
            q.Grow += Ch.SpitEvery / MathF.Max(1, Ch.Regrow); if (q.Grow >= 1) { q.PartsLost &= (ushort)~(1 << (q.GrowPart - 1)); q.GrowPart = 0; q.Grow = 0; }
        }
        float ahead = BackAhead(q.Kind); _h.Add(new Happening(HappeningKind.Salve, f.At, m.Id, q.Id, 0, q.X + MathF.Sin(q.Yaw) * ahead, q.Z + MathF.Cos(q.Yaw) * ahead, BackUp(q.Kind), new Vector3(MathF.Sin(m.Yaw), 0, MathF.Cos(m.Yaw)), give));
        if (_hive.Now is { } a && a.Nests.Contains(q.Group)) _healedNow += give;
    }

    partial void KilledChrism(int i, ref Body b)
    {
        _chrismLift = 0; if (_w is null) return;
        if (b.Role == Role.Chrism)
        {
            var p = PatientOf(i); var h = 0f; float vx = 0, vz = 0;
            if (b.Air > 0) h = b.Air; // in a leap
            else if (p >= 0 && b.Climb > 0 && (uint)p < (uint)_b.Length && (uint)i < (uint)_s.Length && _s[i].Act is Act.Board or Act.Ride or Act.Fire) // on a back: Kill has set Act.Dead already, so the tick's snapshot says what it was doing
            {
                h = MathF.Max(0, b.Climb); ref readonly var q = ref _b[p]; var r = _d.Kinds[q.Kind].Radius + Ch.FallGap; var side = (i & 1) == 0 ? 1f : -1f; float lx = q.X + MathF.Cos(q.Yaw) * side * r, lz = q.Z - MathF.Sin(q.Yaw) * side * r, t = MathF.Max(0.12f, MathF.Sqrt(2 * MathF.Max(h, 0.05f) / global::Dirtside.Sim.Planet.Gravity));
                vx = (lx - b.X) / t + q.VX; vz = (lz - b.Z) / t + q.VZ;
            }
            Let(i, -1); b.Climb = 0; if ((uint)i < (uint)_fill.Length) _fill[i] = -1; if (h > 0.05f) { Drop(i, h, vx, vz); _chrismLift = h; } return;
        }
        if (b.Side != Side.Bugs || (uint)b.Group >= (uint)_houses.Length) return; var o = _houses[b.Group];
        for (var j = o.First; j < o.First + o.Used; j++) if (_b[j].Role == Role.Chrism && PatientOf(j) == i) { if (_b[j].Act is Act.Board or Act.Ride or Act.Fire && _b[j].Alive) LeapOff(j, ref _b[j], i, false); else Let(j, -1); } // a dead patient frees its Medbug: off its back by a leap beside it
    }

    /// <summary>A Medbug's body falls from where it died (a back, a leap): on the list of the thrown at that height, with a sideways speed so it lands beside its patient, not in it.
    /// The die clip and the tumble draw it; bugs have no ragdolls.</summary>
    private void Drop(int i, float height, float vx, float vz)
    {
        ref var b = ref _b[i]; var room = Math.Max(0, _d.Thrown.Aloft); if (_aloft.Length != room && _aloftN == 0) _aloft = new int[room]; if (_aloftN >= _aloft.Length) { ThrownLost++; b.Air = 0; b.VY = 0; return; }
        b.VX = vx; b.VZ = vz; b.VY = 0; b.Air = MathF.Max(0.02f, height); b.InTrench = false; for (var k = 0; k < _aloftN; k++) if (_aloft[k] == i) return; _aloft[_aloftN++] = i;
    }

    partial void BlastedChrism(int i, ref Body b) { if (b.Role == Role.Chrism && OnBack(i, b)) LeapOff(i, ref b, PatientOf(i), false); } // knocked off its back: it lets go and falls

    // ---- The charge (part B).

    partial void ChargeWord(Household h, ref string? word) { if (h.Forced && h.Able > 0) word = "Charging"; }

    /// <summary>GiveHouse, one thread: a person's double right-click on a Move or Attack makes it a charge; any other order (and every order the rules make: Force false) ends it.</summary>
    private void Charged(Household h, in Told o)
    {
        h.Forced = o.Force && o.Kind is OrderKind.Move or OrderKind.Attack; if (!h.Forced) return; var n = _houses.Length;
        if (_chargeX.Length != n) { _chargeX = new float[n]; _chargeZ = new float[n]; _chargeCalm = new int[n]; }
        _chargeX[h.I] = o.X; _chargeZ[h.I] = o.Z; _chargeCalm[h.I] = _tick;
    }

    /// <summary>The household's think (any thread, its own household only): a Move charge ends within press.arrive of its point, an Attack charge once no man has been within
    /// commands.sting of the point for press.calm seconds. Then the plain order's sense runs.</summary>
    private void ChargeEnds(Household h)
    {
        if ((uint)h.I >= (uint)_chargeX.Length) { h.Forced = false; return; } float x = _chargeX[h.I], z = _chargeZ[h.I];
        if (h.Plan != Plan.Attack) { float dx = h.X - x, dz = h.Z - z; if (dx * dx + dz * dz < _d.Press.Arrive * _d.Press.Arrive) h.Forced = false; return; }
        if (Closest(x, z, _d.Commands.Sting, Side.Humans, true) >= 0) _chargeCalm[h.I] = _tick; else if ((_tick - _chargeCalm[h.I]) * Dt >= _d.Press.Calm) h.Forced = false;
    }

    // ---- The nest panel and the bug player's hand.

    partial void ChrismCount(Household h, ref int with, ref int coming)
    {
        for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Role != Role.Chrism || !b.Able) continue; if (Errand(i) == ErrandJoin) coming++; else with++; }
    }
    /// <summary>Medbugs with a nest (able, not still walking to join it).</summary>
    private int ChrismsWith(Household h) { int with = 0, coming = 0; ChrismCount(h, ref with, ref coming); return with; }
}
