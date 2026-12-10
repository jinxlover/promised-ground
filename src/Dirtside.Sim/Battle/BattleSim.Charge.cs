using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md A): big bugs charge, wheel round and maul. Owned by the melee track.
// - Every kind with a kills.json charge.by entry charges (the Tunnel bug, the Shield bug, the Hive guard): on a think, not cooling, in the open, when at least `least` men stand in the
//   open in a straight lane ahead (a person's press order: charge.pressLeast; a wild household: 1, the Shield bug at the nearest man firing). A household whose will holds or falls back
//   doesn't break cover to charge (plan 03 B.4); a press order skips that.
// - Brace (the cue): it stops, turns to face the lane at wheelTurn (never in one tick) and digs in for windUp seconds. Men in the lane who see it may dive clear (BraceDeed, one thread).
//   If the lane empties, the charge is called off (cooldown x 0.3).
// - Run: straight at `speed`; men and small bugs don't push it (Body.Over), but its own front point meets what stops it: a live vehicle box (heavier than shoveMost or tipped: a ram
//   blow and a stumble; lighter: FxKind.Ram, shoved and maybe rolled), a living big body, a tank trap, a wall (a blow to the building). Each man in the open at its front is struck once
//   a charge (Body.Charged against KillState.Start): thrown to the side he stood on (the bow wave), or, within `under` of the centre line, knocked flat where he stands.
// - Wheel: it brakes over `skid` metres along its old heading while turning at wheelTurn toward the nearest man it knocked down. Back: it runs back to him and seizes him (FxKind.Seize:
//   a maul move, BattleSim.Kills.cs). It ends after maulFor seconds, with nobody left lying within maulReach, when a fresh lane opens, or when it stalls; then the cooldown runs.
// - Stumble: stopped hard, it stands head down `stumble` seconds, then wheels round if it knocked anyone.
// - Wild households' big bugs with nothing to fight tear at the nearest dead (each corpse once).
// Threads: Charges runs on the body threads and writes only itself and its deeds; Brace, Seize and Ram deeds, the ruts and the vehicles' roll are one thread.
public sealed partial class BattleSim
{
    [Save.Made("made again from the data when it changes")] private BattleData.ChargeKind?[] _chargeOf = [];
    [Save.Made("made again from the data when it changes")] private BattleData.WoundKind?[] _woundOf = [];
    [Save.Made("made again from the data when it changes")] private bool[] _maulMove = [];

    /// <summary>What a Strike's W means for a charge blow on a man right under its feet (knocked flat where he stands, a bigger blow).</summary>
    private const ushort ChargeUnder = 2;
    /// <summary>The victim class of a maul (a lying man the bug came back for): only moves with victim "maul" fit.</summary>
    private const byte MaulClass = 3;

    /// <summary>The per-kind charge and wound numbers and the maul moves, made with the kill tables (one thread).</summary>
    private void ChargeTables()
    {
        var kinds = _d.Kinds; _chargeOf = new BattleData.ChargeKind?[kinds.Length]; _woundOf = new BattleData.WoundKind?[kinds.Length];
        foreach (var by in _d.Kills.Charge?.By ?? []) for (var k = 0; k < kinds.Length; k++) if (kinds[k].Name == by.Name) _chargeOf[k] = by;
        foreach (var by in _d.Kills.Wound?.By ?? []) for (var k = 0; k < kinds.Length; k++) if (kinds[k].Name == by.Name) _woundOf[k] = by;
        var moves = Moves; _maulMove = new bool[moves.Length]; for (var m = 0; m < moves.Length; m++) _maulMove[m] = moves[m].Victim == "maul";
    }

    private BattleData.ChargeKind? ChargeOf(int kind) => (uint)kind < (uint)_chargeOf.Length ? _chargeOf[kind] : null;
    private BattleData.WoundKind? WoundOf(int kind) => (uint)kind < (uint)_woundOf.Length ? _woundOf[kind] : null;
    /// <summary>A body's Move (number + 1) is a maul move.</summary>
    private bool MaulMove(byte move) => move > 0 && move - 1 < _maulMove.Length && _maulMove[move - 1];

    /// <summary>Whether a body of this kind may charge (Bug() asks before Charges): every kind with a kills.json charge.by entry.</summary>
    private bool Charger(byte kind) => ChargeOf(kind) is not null;

    /// <summary>A turn of at most <paramref name="most"/> radians toward <paramref name="to"/>, at a steady rate (BattleSim.Turn eases).</summary>
    private static float TurnAt(float from, float to, float most) => MathF.IEEERemainder(from + Math.Clamp(Angle(from, to), -most, most), MathF.Tau);

    // ---- The bug's own tick (body threads; writes only itself and its deeds)

    /// <summary>A big bug: charging, or choosing to. True: that was its tick.</summary>
    private bool Charges(int i, ref Body b, BattleData.KindData k, bool think, FxList fx)
    {
        if ((uint)i >= (uint)_killState.Length || ChargeOf(b.Kind) is not { } ck || _d.Kills.Charge is not { } cd) return false; ref var c = ref _killState[i]; c.Cool -= Dt;
        switch ((ChargePhase)c.Phase)
        {
            case ChargePhase.Brace: return Braces(i, ref b, k, ck, ref c);
            case ChargePhase.Run: return Runs(i, ref b, k, ck, think, ref c, fx);
            case ChargePhase.Wheel: return Wheels(i, ref b, ck, think, ref c);
            case ChargePhase.Back: return GoesBack(i, ref b, k, ck, cd, think, ref c, fx);
            case ChargePhase.Stumble: return Stumbles(i, ref b, ck, ref c);
        }
        if (b.Act is Act.Charge or Act.Brace or Act.Skid or Act.Stumble) Do(ref b, Act.Idle); // an old save's run, or a phase cleared under it
        if (!think || c.Cool > 0 || b.InTrench || b.Climb > 0 || b.Move != 0 || b.Riding || b.Carries >= 0 || b.Where == WhereIs.Room || b.Act == Act.Climb) return false;
        var h = _houses[b.Group]; var wild = _w is not null && Wild(h); var forced = h.Forced;
        if (!wild && !forced && h.Band is (byte)WillBand.Hold or (byte)WillBand.FallBack) return false; // a household holding in cover doesn't break cover to charge (plan 03 B.4)
        var least = forced ? Math.Max(1, cd.PressLeast) : wild ? 1 : ck.Least; if (least <= 0) return false;
        var man = wild && b.Kind == Shoveller ? Loudest(b.X, b.Z, ck.Look + k.Radius) : ClosestOpen(b.X, b.Z, ck.Look + k.Radius);
        if (man < 0) { if (wild && b.Threat < 0) TearsDead(b, ck, ref c); return false; }
        if (!LaneFrom(b, k, ck, man, least, out var ux, out var uz)) return false;
        // The brace: a real stop, the readable cue. The lane's end is the dash it has promised (plan 03 A.4).
        c.X = ux; c.Z = uz; c.Left = ck.Length; c.Phase = (byte)ChargePhase.Brace; c.PhaseTime = 0; c.Start = _tick + 1; c.Target = -1; c.Struck = false; c.Past = 0; c.Speed = 0; c.RutX = b.X; c.RutZ = b.Z;
        b.NextX = b.X + ux * ck.Length; b.NextZ = b.Z + uz * ck.Length; Move(i, ref b, 0, 0, false); Do(ref b, Act.Brace);
        ref var f = ref fx.Add(FxKind.Brace, i); f.X = b.NextX; f.Z = b.NextZ; f.P = k.Radius + ck.Wide; f.Q = ck.Look + k.Radius;
        fx.Decide(i, false, Choice.Rush, Why.NearEnough, b.X, b.Z, man); return true;
    }

    /// <summary>A lane toward man: within wheelTurn x windUp of where it faces, with at least <paramref name="least"/> men in the open in it. Reads only.</summary>
    private bool LaneFrom(in Body b, BattleData.KindData k, BattleData.ChargeKind ck, int man, int least, out float ux, out float uz)
    {
        ref readonly var s = ref _s[man]; ux = s.X - b.X; uz = s.Z - b.Z; var l = MathF.Sqrt(ux * ux + uz * uz); if (l < 0.5f) return false; ux /= l; uz /= l;
        if (MathF.Abs(Angle(b.Yaw, MathF.Atan2(ux, uz))) > ck.WheelTurn * MathF.Max(0.05f, ck.WindUp)) return false;
        return InPath(b.X, b.Z, ux, uz, ck.Look + k.Radius, k.Radius + ck.Wide) >= least;
    }

    private bool Braces(int i, ref Body b, BattleData.KindData k, BattleData.ChargeKind ck, ref KillState c)
    {
        c.PhaseTime += Dt; var lane = MathF.Atan2(c.X, c.Z); Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = TurnAt(b.Yaw, lane, ck.WheelTurn * Dt); Do(ref b, Act.Brace);
        if (c.PhaseTime < ck.WindUp) return true;
        if (InPath(b.X, b.Z, c.X, c.Z, ck.Look + k.Radius, k.Radius + ck.Wide) == 0) { EndCharge(ref b, ref c, ck.Cooldown * 0.3f); return true; } // the lane emptied: called off
        b.Yaw = b.AimYaw = lane; c.Phase = (byte)ChargePhase.Run; c.PhaseTime = 0; c.Past = 0; c.Speed = ck.Speed; Do(ref b, Act.Charge); return true;
    }

    private bool Runs(int i, ref Body b, BattleData.KindData k, BattleData.ChargeKind ck, bool think, ref KillState c, FxList fx)
    {
        c.PhaseTime += Dt; var v = MathF.Max(0.5f, ck.Speed); float ux = c.X, uz = c.Z; var reach = k.Radius * 0.9f + v * Dt; float px = b.X + ux * reach, pz = b.Z + uz * reach;
        // What its front point meets this tick (Move is left alone: Over also lets bugs out of tunnel mouths and over sleepers).
        if (_w is not null)
            for (var m = 0; m < _vliveN; m++)
            {
                var j = _vlive[m]; if (BoxGap(j, px, pz) > 0.05f) continue; var t = j - FirstTruck; var tipped = Tipped(j);
                if (tipped || _vbox[t].Mass > ck.ShoveMost) { ref var r = ref fx.Add(FxKind.Strike, i, j); r.P = k.Strike * ck.RamShare; r.Q = k.Reach + 2; r.At = 0.3f; Stumble(ref b, ref c); return true; } // a wall: one ram blow
                ref var f = ref fx.Add(FxKind.Ram, i, j); f.P = v; f.X = ux; f.Z = uz; f.At = 0.3f; Stumble(ref b, ref c); return true; // a light vehicle: shoved, maybe rolled (RamDeed may send it on to Wheel)
            }
        for (var m = 0; m < _bigN; m++)
        {
            var j = _big[m]; if (j == i || _w is not null && IsVehicle(j)) continue; ref readonly var s = ref _s[j]; if (!s.Alive || s.Gone) continue; var r = _d.Kinds[s.Kind].Radius;
            if ((s.X - px) * (s.X - px) + (s.Z - pz) * (s.Z - pz) < r * r) { Stumble(ref b, ref c); return true; } // another living big body
        }
        if (_w is not null && (uint)i < (uint)_onTrap.Length && _onTrap[i] != 0) { Stumble(ref b, ref c); return true; } // a tank trap holds it
        if (_g.Stuck(px, pz)) { RamWall(i, b, k, ck, px, pz, fx); Stumble(ref b, ref c); return true; } // a building, a bunker, a wall, a cliff
        float x0 = b.X, z0 = b.Z; b.Over = MathF.Max(b.Over, Dt * 2); b.InTrench = false; Move(i, ref b, ux * v, uz * v, true); b.Yaw = b.AimYaw = MathF.Atan2(ux, uz);
        float gx = b.X - x0, gz = b.Z - z0; var gone = MathF.Sqrt(gx * gx + gz * gz); c.Left -= MathF.Max(gone, v * Dt * 0.25f); c.Past += gone;
        if (Tramples(i, b, k, ck, c.Start, c.X, c.Z, fx) > 0) { c.Struck = true; c.Past = 0; }
        var slowed = gone < v * Dt * 0.5f && c.PhaseTime > 0.4f; // wire, a slope or anything the rules hold it with: under half its speed, the run ends
        var through = c.Struck ? c.Past >= ck.Overshoot : think && c.Past >= ck.Overshoot && InPath(b.X, b.Z, ux, uz, MathF.Max(0, c.Left), k.Radius + ck.Wide) == 0;
        if (c.Left <= 0 || slowed || through) EndRun(ref b, ck, ref c);
        return true;
    }

    /// <summary>The run is over: it wheels round for the men it knocked down, or (nobody struck) the charge ends.</summary>
    private static void EndRun(ref Body b, BattleData.ChargeKind ck, ref KillState c)
    {
        if (!c.Struck) { EndCharge(ref b, ref c, ck.Cooldown); return; }
        c.Phase = (byte)ChargePhase.Wheel; c.PhaseTime = 0; c.Speed = MathF.Min(ck.Speed, MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ) + 0.5f); c.Target = -1; Do(ref b, Act.Skid);
    }

    /// <summary>Stopped hard: a stumble (head down, standing). Its speed is gone.</summary>
    private static void Stumble(ref Body b, ref KillState c) { c.Phase = (byte)ChargePhase.Stumble; c.PhaseTime = 0; c.Speed = 0; b.VX = b.VZ = 0; b.Over = 0; Do(ref b, Act.Stumble); }

    /// <summary>The charge is over: the cooldown starts, back to plain fighting and its duty.</summary>
    private static void EndCharge(ref Body b, ref KillState c, float cool) { c.Phase = (byte)ChargePhase.None; c.PhaseTime = 0; c.Cool = MathF.Max(c.Cool, cool); c.Target = -1; c.Speed = 0; b.Cool = MathF.Max(b.Cool, 0.5f); b.Over = 0; Do(ref b, Act.Idle); }

    /// <summary>v0.3.1 (join review): a bug that goes on an errand (into a tunnel, to dig) in the middle of a charge ends it there, cooldown and all. Its own tick only.</summary>
    private void ChargeOff(int i, ref Body b) { if ((uint)i < (uint)_killState.Length && _killState[i].Phase != (byte)ChargePhase.None && ChargeOf(b.Kind) is { } ck) EndCharge(ref b, ref _killState[i], ck.Cooldown); }

    /// <summary>Its front ran into a building: half a ram blow to it, the way buildings take blows (FxKind.Wall).</summary>
    private void RamWall(int i, in Body b, BattleData.KindData k, BattleData.ChargeKind ck, float x, float z, FxList fx)
    {
        if (_w is null || MathF.Abs(x) >= _g.Half - 1 || MathF.Abs(z) >= _g.Half - 1) return; var o = _g.OwnerAt(x, z); if (o == 0 || (uint)(o - 1) >= (uint)_w.Buildings.Count || _w.Buildings[o - 1].Side == b.Side) return;
        ref var f = ref fx.Add(FxKind.Wall, i); f.P = o - 1; f.Q = k.Strike * ck.RamShare * 0.5f; f.Y = k.Front + 4; f.X = x; f.Z = z; f.At = 0.3f;
    }

    private bool Wheels(int i, ref Body b, BattleData.ChargeKind ck, bool think, ref KillState c)
    {
        c.PhaseTime += Dt; var brake = ck.Speed * ck.Speed / (2 * MathF.Max(0.3f, ck.Skid)); c.Speed = MathF.Max(0, c.Speed - brake * Dt);
        if (think || c.Target < 0 || !MaulOk(c.Target, false)) c.Target = MaulTarget(b, ck, c.Start);
        var want = b.Yaw; if (c.Target >= 0) { ref readonly var s = ref _s[c.Target]; want = MathF.Atan2(s.X - b.X, s.Z - b.Z); }
        // The skid drives the velocity itself: along the old heading, easing to nothing over `skid` metres; the body slews round by hand.
        Move(i, ref b, c.X * c.Speed, c.Z * c.Speed, false); b.Yaw = b.AimYaw = TurnAt(b.Yaw, want, ck.WheelTurn * Dt); Do(ref b, Act.Skid);
        if (c.Speed > 0.05f) return true;
        if (c.Target < 0) { EndCharge(ref b, ref c, ck.Cooldown); return true; }
        if (MathF.Abs(Angle(b.Yaw, want)) < 0.3f || c.PhaseTime > 2 + MathF.PI / MathF.Max(0.2f, ck.WheelTurn)) { c.Phase = (byte)ChargePhase.Back; c.PhaseTime = 0; c.Past = 0; c.Until = _tick + (int)(MathF.Max(1, _d.Kills.Charge?.MaulFor ?? 20) * ISimView.TicksPerSecond); }
        return true;
    }

    private bool GoesBack(int i, ref Body b, BattleData.KindData k, BattleData.ChargeKind ck, BattleData.ChargeData cd, bool think, ref KillState c, FxList fx)
    {
        c.PhaseTime += Dt; var h = _houses[b.Group]; var wild = _w is not null && Wild(h);
        if (_tick > c.Until) { EndCharge(ref b, ref c, ck.Cooldown); return true; }
        var dead = c.Target >= 0 && (uint)c.Target < (uint)_b.Length && _b[c.Target].Act == Act.Dead;
        if (think && !dead)
        {
            var near = ClosestOpen(b.X, b.Z, ck.Look + k.Radius); if (near >= 0 && LaneFrom(b, k, ck, near, h.Forced ? Math.Max(1, cd.PressLeast) : ck.Least, out _, out _)) { EndCharge(ref b, ref c, ck.Cooldown); return true; } // a fresh lane: this one is over
            var other = MaulTarget(b, ck, c.Start); if (other >= 0) c.Target = other; // a nearer lying man on the way
        }
        if (c.Target < 0 || !MaulOk(c.Target, wild && dead)) c.Target = dead ? -1 : MaulTarget(b, ck, c.Start);
        if (c.Target < 0) { EndCharge(ref b, ref c, ck.Cooldown); return true; }
        ref readonly var v = ref _b[c.Target]; float dx = v.X - b.X, dz = v.Z - b.Z, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)); var to = MathF.Atan2(dx, dz);
        if (d - _d.Kinds[b.Kind].Radius - 0.4f < k.Reach + 0.6f)
        {
            Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = TurnAt(b.Yaw, to, k.Turn * 1.4f * Dt); Do(ref b, Act.Idle);
            if (b.Cool <= 0 && MathF.Abs(Angle(b.Yaw, to)) < 0.5f) { fx.Add(FxKind.Seize, i, c.Target).At = 0.3f; b.Cool = 0.5f; } // the deed pass begins the maul (or it picks again)
            return true;
        }
        var run = k.Run * b.Pace; float x0 = b.X, z0 = b.Z; Move(i, ref b, dx / d * run, dz / d * run, true); Do(ref b, Act.Run);
        float gx = b.X - x0, gz = b.Z - z0, least = run * Dt * 0.2f; if (gx * gx + gz * gz < least * least) c.Past += Dt; else c.Past = 0;
        if (c.Past > 0.5f) EndCharge(ref b, ref c, ck.Cooldown); // stalled: plain Fights (which goes round things) takes over
        return true;
    }

    private bool Stumbles(int i, ref Body b, BattleData.ChargeKind ck, ref KillState c)
    {
        c.PhaseTime += Dt; Move(i, ref b, 0, 0, false); Do(ref b, Act.Stumble); if (c.PhaseTime < ck.Stumble) return true;
        if (c.Struck) { c.Phase = (byte)ChargePhase.Wheel; c.PhaseTime = 0; c.Speed = 0; c.Target = -1; Do(ref b, Act.Skid); } else EndCharge(ref b, ref c, ck.Cooldown);
        return true;
    }

    /// <summary>A wild big bug with nothing to fight goes for the nearest dead man within maulReach it hasn't torn (DOCTRINE 3b): a Back phase with a dead target.</summary>
    private void TearsDead(in Body b, BattleData.ChargeKind ck, ref KillState c)
    {
        var dead = DeadNear(b.X, b.Z, ck.MaulReach); if (dead < 0) { c.Cool = MathF.Max(c.Cool, 2); return; }
        c.Phase = (byte)ChargePhase.Back; c.PhaseTime = 0; c.Past = 0; c.Target = dead; c.Start = _tick + 1; c.Struck = false; c.Until = _tick + (int)(MathF.Max(1, _d.Kills.Charge?.MaulFor ?? 20) * ISimView.TicksPerSecond);
    }

    // ---- Who it meets (reads only)

    /// <summary>Men standing in the open in a straight path ahead. Reads only.</summary>
    private int InPath(float x, float z, float ux, float uz, float length, float wide)
    {
        var half = _g.Half; var n = 0; float ex = x + ux * length, ez = z + uz * length; int x0 = HashAxis(MathF.Min(x, ex) - wide, half), x1 = HashAxis(MathF.Max(x, ex) + wide, half), z0 = HashAxis(MathF.Min(z, ez) - wide, half), z1 = HashAxis(MathF.Max(z, ez) + wide, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.Down || m.InTrench || m.Inside || m.R >= 1) continue; ref readonly var b = ref _b[m.I]; if (!Open(b)) continue;
                float dx = m.X - x, dz = m.Z - z, along = dx * ux + dz * uz, aside = MathF.Abs(dx * uz - dz * ux); if (along > 0 && along < length && aside < wide) n++;
            } }
        return n;
    }

    /// <summary>A man the charge can meet: alive, standing, in the open (a trench or a dug-in line keeps him from it), not riding, inside, held, knocked or flying.</summary>
    private bool Open(in Body b) => b.Alive && !b.Down && !b.Gone && !b.Riding && !b.InTrench && b.Within < 0 && b.Where is not (3 or 4) && b.Killer == 0 && b.Air <= 0 && b.KnockUntil == 0 && !DugIn(b);

    /// <summary>The nearest man in the open within reach, or -1. Reads only.</summary>
    private int ClosestOpen(float x, float z, float reach) => NearestOpen(x, z, reach, false);
    /// <summary>The wild Shield bug's mark (DOCTRINE 3b, "the loudest thing in a straight line"): the nearest man in the open firing now, or -1. Reads only.</summary>
    private int Loudest(float x, float z, float reach) => NearestOpen(x, z, reach, true);

    private int NearestOpen(float x, float z, float reach, bool firing)
    {
        var half = _g.Half; var best = -1; var bd = reach * reach; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half), z0 = HashAxis(z - reach, half), z1 = HashAxis(z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.Down || m.InTrench || m.Inside || m.R >= 1 || firing && _s[m.I].Act != Act.Fire) continue; float dx = m.X - x, dz = m.Z - z, d = dx * dx + dz * dz; if (d >= bd || !Open(_b[m.I])) continue; bd = d; best = m.I;
            } }
        return best;
    }

    /// <summary>The charge meets every man in the open at its front that this charge hasn't struck: a blow each (thrown to his side, or under its feet). Its own deeds only. The count sent.</summary>
    private int Tramples(int i, in Body b, BattleData.KindData k, BattleData.ChargeKind ck, int start, float ux, float uz, FxList fx)
    {
        var half = _g.Half; var r = k.Radius + 0.6f; float fx0 = b.X + ux * k.Radius * 0.4f, fz0 = b.Z + uz * k.Radius * 0.4f; var n = 0;
        int x0 = HashAxis(fx0 - r, half), x1 = HashAxis(fx0 + r, half), z0 = HashAxis(fz0 - r, half), z1 = HashAxis(fz0 + r, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.Down || m.InTrench || m.Inside || m.R >= 1) continue; ref readonly var v = ref _b[m.I]; if (!Open(v) || v.Charged >= start) continue;
                float dx = m.X - fx0, dz = m.Z - fz0; if (dx * dx + dz * dz > (r + m.R) * (r + m.R)) continue; var under = MathF.Abs((m.X - b.X) * uz - (m.Z - b.Z) * ux) < ck.Under;
                ref var f = ref fx.Add(FxKind.Strike, i, m.I); f.P = k.Strike * (under ? 1 + ck.UnderStrike : 1); f.Q = k.Reach + 2; f.At = 0.3f; f.W = under ? ChargeUnder : ChargeBlow; n++;
            } }
        return n;
    }

    /// <summary>A man a big bug may maul: lying (knocked, down, asleep, crawling) outside a trench, room or building, not held or carried, takeable. A wild bug's: a dead man it hasn't torn.</summary>
    private bool MaulOk(int j, bool wild)
    {
        if ((uint)j >= (uint)_b.Length) return false; ref readonly var v = ref _b[j];
        if (v.Side != Side.Humans || v.Gone || v.Carrier >= 0 || v.Killer != 0 || v.Riding || v.InTrench || v.Within >= 0 || v.Where == WhereIs.Room || v.Air > 0 || v.VY != 0 || _d.Kinds[v.Kind].Radius >= 1) return false;
        if (v.Act == Act.Dead) return wild && !MaulMove(v.Move) && !InBuilding(v);
        return VictimClass(v) == 2 && Takeable(v) && !DugIn(v);
    }

    /// <summary>The nearest man it may maul within maulReach, preferring the men this charge struck. -1: none. Reads only.</summary>
    private int MaulTarget(in Body b, BattleData.ChargeKind ck, int start)
    {
        var reach = MathF.Max(1, ck.MaulReach); var half = _g.Half; var best = -1; var bd = float.MaxValue; int x0 = HashAxis(b.X - reach, half), x1 = HashAxis(b.X + reach, half), z0 = HashAxis(b.Z - reach, half), z1 = HashAxis(b.Z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.InTrench || m.Inside || m.R >= 1) continue; float dx = m.X - b.X, dz = m.Z - b.Z, d = dx * dx + dz * dz; if (d > reach * reach) continue;
                if (_b[m.I].Charged >= start) d *= 0.25f; if (d >= bd || !MaulOk(m.I, false)) continue; bd = d; best = m.I;
            } }
        return best;
    }

    /// <summary>The nearest dead man within reach a wild bug hasn't torn (the dead are not in the body table: our men's places are looked at in turn). Reads only.</summary>
    private int DeadNear(float x, float z, float reach)
    {
        var best = -1; var bd = reach * reach; var n = Math.Min(FirstBug, _b.Length);
        for (var j = 0; j < n; j++) { ref readonly var v = ref _b[j]; if (v.Act != Act.Dead || v.Gone) continue; float dx = v.X - x, dz = v.Z - z, d = dx * dx + dz * dz; if (d < bd && MaulOk(j, true)) { bd = d; best = j; } }
        return best;
    }

    // ---- The hit rule (plan 03 A.4 vs 07 C): what a charging bug has promised. Parallel pieces: writes only s.
    partial void ChargeSnap(int i, ref Body b, ref Snap s)
    {
        if ((uint)i >= (uint)_killState.Length || ChargeOf(b.Kind) is not { } ck) return; ref readonly var c = ref _killState[i]; s.StopLeft = 0;
        switch ((ChargePhase)c.Phase)
        {
            case ChargePhase.Brace: s.LegLeft = MathF.Max(0, ck.WindUp - c.PhaseTime); s.NextVX = c.X * ck.Speed; s.NextVZ = c.Z * ck.Speed; break; // the stop before it; the charge is the next dash
            case ChargePhase.Run: s.LegLeft = MathF.Max(0, c.Left) / MathF.Max(0.5f, ck.Speed); s.NextVX = s.NextVZ = 0; break; // one straight dash to the lane's end
            default: s.LegLeft = 0; s.NextVX = s.NextVZ = 0; break; // the current velocity is the guess
        }
    }

    /// <summary>In Kill: a bug's charge ends with it (a new bug made in its place never starts in the middle of it).</summary>
    partial void KilledCharge(int i, ref Body b)
    {
        if ((uint)i < (uint)_killState.Length && b.Side == Side.Bugs) { ref var c = ref _killState[i]; var cool = c.Cool; var last = c.Last; c = default; c.Cool = cool; c.Last = last; c.Target = -1; b.Over = 0; }
    }

    // ---- The deeds (one thread)

    /// <summary>FxKind.Brace: men in the lane who see the bug bracing dive clear, by their nerve (charge.dive): sideways away from the lane, lying charge.diveLie.</summary>
    partial void BraceDeed(in Fx f)
    {
        if ((uint)f.A >= (uint)_b.Length || _d.Kills.Charge is not { Dive: > 0 } cd) return; ref readonly var a = ref _b[f.A]; if (!a.Able) return; KillTables();
        float ux = f.X - a.X, uz = f.Z - a.Z, length = MathF.Sqrt(ux * ux + uz * uz); if (length < 0.5f) return; ux /= length; uz /= length; var wide = MathF.Max(0.5f, f.P); var half = _g.Half; var p = _d.People;
        int x0 = HashAxis(MathF.Min(a.X, f.X) - wide, half), x1 = HashAxis(MathF.Max(a.X, f.X) + wide, half), z0 = HashAxis(MathF.Min(a.Z, f.Z) - wide, half), z1 = HashAxis(MathF.Max(a.Z, f.Z) + wide, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.Down || m.InTrench || m.Inside || m.R >= 1) continue; var j = m.I; ref var v = ref _b[j]; if (!Open(v)) continue;
                float dx = v.X - a.X, dz = v.Z - a.Z, along = dx * ux + dz * uz, aside = dx * uz - dz * ux; if (along <= 0 || along >= length || MathF.Abs(aside) >= wide) continue;
                if (MathF.Abs(Angle(v.Yaw, MathF.Atan2(a.X - v.X, a.Z - v.Z))) > cd.DiveSight * MathF.PI / 180 || v.Press > p.Pinned || v.Broken || v.Carries >= 0 || v.Role == Role.Crew || v.Load != 0) continue; // he must see it, and be free to go
                if (!v.Dice.Chance(cd.Dive * Math.Clamp(v.Nerve / 100f, 0, 1))) continue;
                var s = aside >= 0 ? 1 : -1; float wx = uz * s, wz = -ux * s; var right = -wx * MathF.Cos(v.Yaw) + wz * MathF.Sin(v.Yaw);
                Knock(j, a, cd.DiveSpeed, cd.DiveUp, cd.DiveLie, wx, wz, right < 0 ? 5 : 6);
            } }
    }

    /// <summary>FxKind.Seize: a big bug back at a man it knocked down begins a maul move (a wild one, at the dead). Not takeable any more: nothing, and it picks again.</summary>
    partial void SeizeDeed(in Fx f)
    {
        if ((uint)f.A >= (uint)_b.Length || (uint)f.B >= (uint)_b.Length) return; ref var a = ref _b[f.A]; if (!a.Able || a.Move != 0 || a.Side != Side.Bugs) return;
        var wild = _w is not null && Wild(_houses[a.Group]); if (!MaulOk(f.B, wild)) return; ref readonly var v = ref _b[f.B]; float dx = v.X - a.X, dz = v.Z - a.Z; var reach = _d.Kinds[a.Kind].Radius + _d.Kinds[a.Kind].Reach + 1.5f; if (dx * dx + dz * dz > reach * reach) return;
        KillTables(); var g = _grabBy; var cls = _grabClass; _grabBy = f.A; _grabClass = MaulClass; Grab(f.B, v.Act == Act.Dead, true); _grabBy = g; _grabClass = cls;
    }

    /// <summary>FxKind.Ram: a charging big bug runs into a light vehicle. The vehicle is shoved (a short knock: (1 + bounce) x bug mass x closing speed over both masses) and takes the ram blow
    /// on the side hit; the part of the hit across it starts it rolling about its far wheels (StepTips). Rolled over: the bug wheels round for the men it threw; not: it stumbles.</summary>
    partial void RamDeed(in Fx f)
    {
        if ((uint)f.A >= (uint)_b.Length || !IsVehicle(f.B) || _d.Kills.Charge is not { } cd) return; ref var a = ref _b[f.A]; ref var v = ref _b[f.B]; if (!a.Alive || !v.Able || ChargeOf(a.Kind) is not { } ck) return;
        var t = f.B - FirstTruck; ref var d = ref _drive[t]; if (d.Id != v.Id) DriveFresh(t, v.Id); var k = DK(v.Kind); float mb = _d.Kinds[a.Kind].Mass, mv = _d.Kinds[v.Kind].Mass;
        float nx = v.X - a.X, nz = v.Z - a.Z, nl = MathF.Sqrt(nx * nx + nz * nz); if (nl < 0.01f) { nx = f.X; nz = f.Z; nl = 1; } nx /= nl; nz /= nl;
        var closing = MathF.Max(0, (f.X * f.P - v.VX) * nx + (f.Z * f.P - v.VZ) * nz); var dv = (1 + cd.Bounce) * mb * closing / MathF.Max(1, mb + mv);
        ArmourBlow(f.A, f.B, _d.Kinds[a.Kind].Strike * ck.RamShare * closing / MathF.Max(0.5f, ck.Speed), f.At); if (!v.Able) return;
        if (mv > ck.ShoveMost || d.Lies != 0) return; // heavy, or already on its side: a wall (the bug stumbles)
        d.ShoveX += nx * dv; d.ShoveZ += nz * dv;
        // The roll: only the part of the hit across it turns it (along its length it only slides). + rolls it to its right.
        float rx = -MathF.Cos(v.Yaw), rz = MathF.Sin(v.Yaw); var across = dv * (nx * rx + nz * rz); if (k.CgHigh <= 0 || k.Track <= 0 || MathF.Abs(across) < 0.05f) return;
        var (r, beta, inertia) = RollShape(k); var w0 = across * ck.HitHigh / inertia; var s = MathF.Sign(w0);
        if (d.Tip == 0 && d.TipRate == 0) { d.TipBy = f.A + 1; d.TipStart = (uint)f.A < (uint)_killState.Length ? _killState[f.A].Start : _tick; d.TipOver = false; }
        d.TipRate += w0;
        // Will it go over? The turn's energy against lifting its middle over the far wheels (from the tilt of the ground it stands on).
        var phi = -s * d.Roll + s * d.Tip; var rise = Gravity * r * (1 - MathF.Cos(MathF.Max(0, beta - phi))); var spin = d.TipRate * s;
        if (spin > 0 && 0.5f * inertia * spin * spin > rise && (uint)f.A < (uint)_killState.Length) { ref var c = ref _killState[f.A]; if ((ChargePhase)c.Phase == ChargePhase.Stumble) { c.Struck = true; c.Phase = (byte)ChargePhase.Wheel; c.PhaseTime = 0; c.Speed = 0; c.Target = -1; Do(ref a, Act.Skid); } }
    }

    /// <summary>The roll's shape for a vehicle kind: the arm from the far wheels' edge to its middle of mass, the balance angle, and (gyre^2 + arm^2), all per unit of mass.</summary>
    private static (float R, float Beta, float Inertia) RollShape(BattleData.DriveKind k)
    {
        var half = k.Track * 0.5f; var r = MathF.Sqrt(half * half + k.CgHigh * k.CgHigh); return (r, MathF.Atan2(half, MathF.Max(0.05f, k.CgHigh)), k.Gyre * k.Gyre + r * r);
    }

    // ---- The trampled strip (one thread, twice a second, at most charge.ruts strokes)

    /// <summary>The feet of charging big bugs press a trampled strip: soft ground rutted, firm ground worn, never across a trench (the ground ops go to the guest, so they are capped).</summary>
    private void ChargeRuts()
    {
        if (_d.Kills.Charge is not { } cd || _field.Land is not { } e || _killState.Length == 0) return; var most = cd.Ruts; var n = Math.Min(_b.Length, _killState.Length);
        for (var i = FirstBug; i < n && most > 0; i++)
        {
            ref var c = ref _killState[i]; if (c.Phase is not ((byte)ChargePhase.Run or (byte)ChargePhase.Wheel)) continue; ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone) continue;
            float dx = b.X - c.RutX, dz = b.Z - c.RutZ; if (dx * dx + dz * dz < 1) continue; var r = _d.Kinds[b.Kind].Radius * 0.45f;
            if (!Trenched(c.RutX, c.RutZ, b.X, b.Z)) { if (_w is not null && SoftAt(WetAt(b.X, b.Z), b.X, b.Z) > 0.3f) GroundRut(e, c.RutX, c.RutZ, b.X, b.Z, r, b.Side); else GroundWear(e, (c.RutX + b.X) * 0.5f, (c.RutZ + b.Z) * 0.5f, r, 0.3f, true, b.Side); }
            c.RutX = b.X; c.RutZ = b.Z; most--;
        }
    }
}
