using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.2, kills W3 (B7, board q25-q27): kill moves, men knocked down alive, and the Tunnel bug's charge. Owned by the kills track.
// - A bug's blow that kills a man may start one of its kind's moves (data/battle/kills.json): the move picked by where he is (standing, in a trench, lying), what the bug still has
//   (its arms, a partner for a tug) and its weights, never the same move twice in a row by one bug. Who dies when is today's: the blow decides; the move only shows how,
//   except the owner's save window (q25): until the move's kill beat (saveWindow) he is held alive and badly wounded, and if the bug dies first he drops alive and wounded
//   (medics can take him). After the beat he is dead. Tears, the throw and the drop come on their own beats, in step with the clips (made to the same times).
// - Never taken: men riding, in a vehicle or the transport, inside a bunker or building, being carried, in the air, or gone. A full table gives today's plain death (KillsLost).
// - Heavy bugs (kills.json knock.by) knock a living man off his feet with a blow that doesn't kill: he flies, lands, lies knock.lie seconds and gets up (knock.getUp seconds, humans W5). A man dug in or in a
//   trench is never knocked (the owner: men dug in are safe from throws), and the NoStun cheat stops it; the jaw moves ("lifts") still drag men out of trenches.
// - Bugs don't pile onto a man: a bug in a move holds its place (Bug's gate), at most kills.ring bugs strike one man and the rest wait kills.ringGap further out or take another.
// - The Tunnel bug charges (kills.json charge) when enough men stand bunched in the open in its path: head down in a straight line, every man it meets in the open struck by
//   today's blow (deaths as today, the rest knocked), over trenches without harming them; the men in a trench meet only its kill moves.
// - One thread (after the bodies' deeds), fixed arrays, nothing allocated per tick. Saved with everything else.
public sealed partial class BattleSim
{
    /// <summary>One kill move under way: the bug, the man, a tug's partner (-1), the move, the tick it began, the beats done (1 kill, 2 tear, 4 second tear, 8 released).
    /// v0.3.1 (contract; v031-melee, plan 07): Partner2: a pack move's second partner (-1 none; set wherever a KillNow is made); HpAt: the bug's health at the grab (letGo); Beats also uses
    /// bits 16, 32, 64, 128 for bites before the kill beat.</summary>
    internal struct KillNow { public int Bug, Man, Partner, Move, Start; public byte Beats; public int Partner2; public float HpAt; }

    /// <summary>Per body: the Tunnel bug's charge (its way, metres left, seconds before the next) and the last move a bug did.
    /// v0.3.1 (contract; v031-melee, plan 07 A.3-A.6): Phase: the charge's phase (<see cref="ChargePhase"/>, written only by the bug's own tick and Kill); PhaseTime: seconds in it;
    /// Target: the man it goes back for (a place in the list, -1 none); Start: the tick this run began (a man is struck only if Body.Charged &lt; Start).</summary>
    internal struct KillState { public float X, Z, Left, Cool; public byte Last; public byte Phase; public float PhaseTime; public int Target, Start; }

    private KillNow[] _killing = []; private int _killingN;
    private int[] _knocked = []; private int _knockedN;
    private KillState[] _killState = [];
    /// <summary>Kills that found the table full and were plain deaths; men a bug's death saved inside the window; living men knocked down.</summary>
    public int KillsLost { get; private set; }
    public int MenSaved { get; private set; }
    public int MenKnocked { get; private set; }
    /// <summary>Kill moves under way now (for checks).</summary>
    public int KillsNow => _killingN;

    /// <summary>What a Strike's W means: a blow of the Tunnel bug's charge (no move, always a knock).</summary>
    private const ushort ChargeBlow = 1;
    /// <summary>The man's part bits as the rules number them (soldier body.json parts: rifle, arm_l, arm_r, leg_l, leg_r, head), and the waist: torn in two.</summary>
    public const int ManArmL = 1, ManArmR = 2, ManLegL = 3, ManLegR = 4, ManHead = 5, ManHalves = 6;

    [Save.Made("set in Struck around one blow, cleared after it")] private int _grabBy = -1;
    [Save.Made("set in Struck around one blow")] private byte _grabClass;
    [Save.Made("set around one fire's blow, cleared after it")] private bool _burnKill;
    [Save.Made("made again from the data when it changes")] private int[][] _movesOf = [];
    [Save.Made("made again from the data when it changes")] private float[] _knockShare = [], _knockSpeed = [], _knockUp = [];
    [Save.Made("made again from the data when it changes")] private int _burning = -1;
    [Save.Made("made again from the data when it changes")] private object? _movesFor;

    /// <summary>The moves, or none.</summary>
    private BattleData.KillMove[] Moves => _d.Kills.Moves ?? [];
    /// <summary>A man's Move from here on is a knock: KnockBase + way (back, forward, left, right).</summary>
    public int KnockBase => Moves.Length + 1;

    /// <summary>The per-kind lists, made again only when the data changes (load, or a number changed in the game). One thread.</summary>
    private void KillTables()
    {
        if (ReferenceEquals(_movesFor, _d.Kills) && _killState.Length == _b.Length) return;
        _movesFor = _d.Kills; var moves = Moves; var kinds = _d.Kinds; _movesOf = new int[kinds.Length][]; _burning = -1;
        for (var k = 0; k < kinds.Length; k++) { var n = 0; for (var m = 0; m < moves.Length; m++) if (moves[m].Bug == kinds[k].Name) n++; _movesOf[k] = new int[n]; n = 0; for (var m = 0; m < moves.Length; m++) if (moves[m].Bug == kinds[k].Name) _movesOf[k][n++] = m; }
        for (var m = 0; m < moves.Length; m++) if (moves[m].Victim == "fire") _burning = m;
        _knockShare = new float[kinds.Length]; _knockSpeed = new float[kinds.Length]; _knockUp = new float[kinds.Length];
        foreach (var by in _d.Kills.Knock?.By ?? []) for (var k = 0; k < kinds.Length; k++) if (kinds[k].Name == by.Name) { _knockShare[k] = by.Share; _knockSpeed[k] = by.Speed; _knockUp[k] = by.Up; }
        var most = Math.Max(0, _d.Kills.Most); if (_killing.Length != most) { var keep = Math.Min(_killingN, most); var a = new KillNow[most]; Array.Copy(_killing, a, keep); _killing = a; _killingN = keep; }
        if (_knocked.Length < 512) Array.Resize(ref _knocked, 512);
        if (_killState.Length != _b.Length) Array.Resize(ref _killState, _b.Length);
    }

    /// <summary>Where he is for a kill move: 0 standing in the open, 1 in a trench or dug in, 2 lying (down, asleep, crawling or knocked).</summary>
    private byte VictimClass(in Body v) => v.Down || v.Asleep || v.Act == Act.Crawl || v.KnockUntil != 0 ? (byte)2 : v.InTrench || DugIn(v) ? (byte)1 : (byte)0;

    /// <summary>Whether a man can be taken by a bug's move at all: not riding, not in a vehicle, bunker or building, not carried, not in the air, not gone, not taken already.</summary>
    private bool Takeable(in Body b) => b.Side == Side.Humans && !b.Riding && (b.Where == WhereIs.Room || b.Where is not (3 or 4) && b.Within < 0 && !InBuilding(b)) /* v0.1.2 (rooms W4, B17 3.2 5): kill moves play in rooms too */ && b.Carrier < 0 && b.Air <= 0 && b.VY == 0 && !b.Gone && b.Killer == 0 && _d.Kinds[b.Kind].Radius < 1;

    /// <summary>From Kill, while a bug's blow is carried out: picks a move and begins it. 0: none (a plain death), 1: taken alive (the death waits for the kill beat), 2: taken dead.</summary>
    private int Grab(int man)
    {
        KillTables(); var bug = _grabBy; ref var a = ref _b[bug]; ref var v = ref _b[man]; var kills = _d.Kills;
        if (!a.Able || a.Move != 0 || a.Side != Side.Bugs || !Takeable(v) || (uint)a.Kind >= (uint)_movesOf.Length || _movesOf[a.Kind].Length == 0) return 0;
        if (kills.Share < 1 && !a.Dice.Chance(kills.Share)) return 0;
        var moves = Moves; var list = _movesOf[a.Kind]; var cls = _grabClass; var total = 0f; var partner = -1; var last = (uint)bug < (uint)_killState.Length ? _killState[bug].Last : (byte)0;
        for (var pass = 0; pass < 2; pass++)
        {
            if (pass == 1) last = 0; // only one move fits: it may come twice in a row
            total = 0; foreach (var m in list) total += Fits(m, bug, man, cls, last, ref partner);
            if (total > 0) break;
        }
        if (total <= 0) return 0;
        if (_killingN >= _killing.Length) { KillsLost++; return 0; }
        var roll = a.Dice.Unit() * total; var pick = list[^1]; var p2 = -1;
        foreach (var m in list) { var w = Fits(m, bug, man, cls, last, ref p2); if (w <= 0) continue; roll -= w; if (roll <= 0) { pick = m; break; } }
        if (Fits(pick, bug, man, cls, last, ref partner) <= 0) return 0;
        var mv = moves[pick]; if (mv.Needs != "partner") partner = -1;
        _killing[_killingN++] = new KillNow { Bug = bug, Man = man, Partner = partner, Move = pick, Start = _tick };
        if ((uint)bug < (uint)_killState.Length) _killState[bug].Last = (byte)(pick + 1);
        Busy(ref a, pick, mv); if (partner >= 0) Busy(ref _b[partner], pick, mv); if (mv.Sweep > 0) Sweep(bug, man, Math.Min(mv.Sweep, Math.Max(0, kills.FurrowMost - 1)));
        v.Move = (byte)(pick + 1); v.Killer = bug + 1; v.MoveAt = _tick; v.KnockUntil = 0; v.VX = v.VZ = 0; if (mv.Lifts) v.InTrench = false; Hold(ref v, a, mv); RoomHeld(man);
        if (mv.SaveWindow <= 0) { _killing[_killingN - 1].Beats |= 1; return 2; }
        // Held alive and badly wounded until the kill beat.
        if (v.Carries >= 0) Put(man); v.Load = 0; if (!v.Down) { v.Down = true; v.Downs++; Tally.WentDown++; } v.Heavy = true; v.Stable = false; v.Up = false; v.Work = 0; v.Bleed = 0; v.Hp = MathF.Max(1, v.Full * 0.08f); v.Broken = false; Do(ref v, Act.Wounded);
        return 1;
    }

    /// <summary>How much a move is wanted for this man by this bug (0: it doesn't fit).</summary>
    private float Fits(int m, int bug, int man, byte cls, byte last, ref int partner)
    {
        var mv = Moves[m]; ref readonly var a = ref _b[bug]; if (mv.Weight <= 0 || last == m + 1) return 0;
        var fits = mv.Victim switch { "any" => true, "stand" => cls == 0, "trench" => cls == 1, "lying" => cls == 2, _ => false }; if (!fits) return 0;
        if (mv.Needs == "arms" && (a.PartsLost & 0x30) == 0x30) return 0; if (_b[man].Where == WhereIs.Room && (mv.ThrowSpeed > 0 || mv.Lift > 0.3f)) return 0; // v0.1.2 (rooms W4): in a room, only moves that keep him on the floor (no throws through walls)
        if (mv.Needs == "partner") { partner = Partner(bug, man); if (partner < 0) return 0; }
        return mv.Weight;
    }

    /// <summary>The Furrow (B7 2.1): up to <paramref name="most"/> other living men in the blade's front arc are knocked aside, unhurt beyond what the blow did (only the struck man dies).</summary>
    private void Sweep(int bug, int man, int most)
    {
        ref readonly var a = ref _b[bug]; var reach = _d.Kinds[a.Kind].Radius + _d.Kinds[a.Kind].Reach + 2; var half = _g.Half; float fx = MathF.Sin(a.Yaw), fz = MathF.Cos(a.Yaw); var speed = (uint)a.Kind < (uint)_knockSpeed.Length ? _knockSpeed[a.Kind] : 0; var up = (uint)a.Kind < (uint)_knockUp.Length ? _knockUp[a.Kind] : 30;
        int x0 = HashAxis(a.X - reach, half), x1 = HashAxis(a.X + reach, half), z0 = HashAxis(a.Z - reach, half), z1 = HashAxis(a.Z + reach, half);
        for (var cz = z0; cz <= z1 && most > 0; cz++)
            for (var cx = x0; cx <= x1 && most > 0;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to && most > 0; e++)
            {
                var j = _hashAt[e].I; if (j == man || _hashAt[e].Side != Side.Humans) continue; ref readonly var v = ref _b[j]; float dx = v.X - a.X, dz = v.Z - a.Z, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d > reach || d < 0.01f || (dx * fx + dz * fz) / d < 0.5f) continue; if (Knock(j, a, speed, up)) most--;
            } }
    }

    /// <summary>A second free bug of the same kind within kills.tugReach of the man, or -1.</summary>
    private int Partner(int bug, int man)
    {
        ref readonly var v = ref _b[man]; var reach = _d.Kills.TugReach; var half = _g.Half; var best = -1; var bd = float.MaxValue;
        int x0 = HashAxis(v.X - reach - 2, half), x1 = HashAxis(v.X + reach + 2, half), z0 = HashAxis(v.Z - reach - 2, half), z1 = HashAxis(v.Z + reach + 2, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                var j = _hashAt[e].I; if (j == bug) continue; ref readonly var p = ref _b[j]; if (p.Side != Side.Bugs || p.Kind != _b[bug].Kind || !p.Able || p.Move != 0 || p.Gone || p.Riding) continue;
                float dx = p.X - v.X, dz = p.Z - v.Z, d = MathF.Sqrt(dx * dx + dz * dz) - _d.Kinds[p.Kind].Radius; if (d < reach && d < bd) { bd = d; best = j; }
            } }
        return best;
    }

    /// <summary>A bug begins a move: it stands, strikes and is busy for the move's busy seconds. Its MoveAt is the move's start: HeldBug lets a bug go only 30 s after it (review: without
    /// it, any bug past the war's first 30 s was let go on its next tick, walked off with the man and its kill clip stopped).</summary>
    private void Busy(ref Body a, int pick, BattleData.KillMove mv) { a.Move = (byte)(pick + 1); a.MoveAt = _tick; a.VX = a.VZ = 0; a.Act = Act.Strike; a.ActTime = 0; a.Cool = MathF.Max(a.Cool, MathF.Max(mv.Busy, mv.Length)); }

    /// <summary>Where a held man is: the bug's place, plus the move's hold ahead and to its right. He faces the bug.</summary>
    private void Hold(ref Body v, in Body a, BattleData.KillMove mv)
    {
        float fx = MathF.Sin(a.Yaw), fz = MathF.Cos(a.Yaw), rx = -MathF.Cos(a.Yaw), rz = MathF.Sin(a.Yaw); var edge = _g.Half - 2;
        v.X = Math.Clamp(a.X + fx * mv.Ahead + rx * mv.Aside, -edge, edge); v.Z = Math.Clamp(a.Z + fz * mv.Ahead + rz * mv.Aside, -edge, edge); v.Yaw = v.AimYaw = a.Yaw + MathF.PI;
    }

    /// <summary>One tick of every move under way, then of the knocked. One thread, after the bodies' deeds and before the flying bodies move.</summary>
    private void Kills()
    {
        KillTables(); var moves = Moves; var now = _tick;
        for (var n = 0; n < _killingN;)
        {
            ref var k = ref _killing[n]; ref var a = ref _b[k.Bug]; ref var v = ref _b[k.Man]; var mv = (uint)k.Move < (uint)moves.Length ? moves[k.Move] : null; var t = (now - k.Start) * Dt;
            if (k.Partner >= 0 && !_b[k.Partner].Able) { _b[k.Partner].Move = 0; k.Partner = -1; } // a tug's partner died: the other finishes alone
            var held = (k.Beats & 8) == 0;
            if (mv is null || v.Gone || v.Carrier >= 0 || held && v.Killer != k.Bug + 1) { EndMove(n, false); continue; }
            var broken = !a.Able || a.Gone || mv.Needs == "arms" && (a.PartsLost & 0x30) == 0x30;
            if (broken && held) { Release(n, mv); continue; } // the bug died, or lost what it grips with: he falls where he is
            if (held) { Hold(ref v, a, mv); RoomHeld(k.Man); } // v0.1.2 (rooms W4): a man held in a room stays on its floor
            if ((k.Beats & 1) == 0 && t >= mv.SaveWindow) { k.Beats |= 1; if (v.Act != Act.Dead) { var g = _grabBy; _grabBy = -1; v.Down = false; Kill(k.Man, Way(a, mv.ThrowWay) * 2 + Vector3.UnitY, 0.6f, 0.5f); _grabBy = g; v.Move = (byte)(k.Move + 1); v.Killer = held ? k.Bug + 1 : 0; } }
            if (mv.Tear.Length > 0 && (k.Beats & 2) == 0 && t >= mv.TearAt && (k.Beats & 1) != 0) { k.Beats |= 2; Tear(ref v, a, mv.Tear, mv.ThrowWay); }
            if (mv.Tear2.Length > 0 && (k.Beats & 4) == 0 && t >= mv.Tear2At && (k.Beats & 1) != 0) { k.Beats |= 4; Tear(ref v, a, mv.Tear2, mv.ThrowWay + 180); }
            if (held && mv.ThrowSpeed > 0 && t >= mv.ThrowAt && (k.Beats & 1) != 0) { k.Beats |= 8; v.Killer = 0; var w = Way(a, mv.ThrowWay); Fly(k.Man, w.X, w.Z, MathF.Min(mv.ThrowSpeed, _d.Kills.MostThrow), mv.ThrowUp, mv.Lift); }
            if (held && t >= mv.Length) { k.Beats |= 8; v.Killer = 0; if (mv.Lift > 0.3f) Fly(k.Man, 0, 0, 0, 90, mv.Lift); }
            if (t >= MathF.Max(mv.Busy, mv.Length)) { EndMove(n, true); continue; }
            n++;
        }
        for (var n = 0; n < _knockedN;)
        {
            ref var b = ref _b[_knocked[n]];
            // v0.1.2 (humans W5): getting up. His lying done, he stands up for knock.getUp seconds (Move 0, KnockUntil still ahead: he doesn't think, steer or fire; the picture plays
            // the get-up clip from the moment Move turns 0), then he is free.
            if (b.Move == 0 && b.Killer == 0 && b.KnockUntil > now && b.KnockUntil != int.MaxValue && !b.Gone && b.Act != Act.Dead) { b.VX = b.VZ = 0; n++; continue; }
            var done = b.Gone || b.Killer != 0 || b.Move < KnockBase || b.KnockUntil == 0 || b.Act == Act.Dead || b.KnockUntil != int.MaxValue && b.KnockUntil <= now;
            if (!done) { n++; continue; }
            var up = (int)((_d.Kills.Knock?.GetUp ?? 0) * ISimView.TicksPerSecond);
            if (up > 0 && b.Killer == 0 && b.Move >= KnockBase && b.KnockUntil != 0 && b.KnockUntil != int.MaxValue && !b.Gone && b.Act != Act.Dead && !b.Down)
            { b.Move = 0; b.KnockUntil = now + up; b.VX = b.VZ = 0; Do(ref b, Act.Idle); n++; continue; }
            if (b.Killer == 0 && b.Move >= KnockBase) b.Move = 0; if (b.Killer == 0) b.KnockUntil = 0; if (b.Act != Act.Dead && !b.Down && b.Killer == 0) { b.LastDeed = now; Do(ref b, Act.Idle); }
            _knocked[n] = _knocked[--_knockedN];
        }
    }

    /// <summary>The way a move throws or flings: <paramref name="degrees"/> from the bug's heading, + to its right; flat, unit.</summary>
    private static Vector3 Way(in Body a, float degrees) { var y = a.Yaw + degrees * MathF.PI / 180; return new Vector3(MathF.Sin(y), 0, MathF.Cos(y)); }

    /// <summary>A move's tear beat: the part comes off (its PartsLost bit and a PartOff the picture throws from his real joint). "halves": in two at the waist.</summary>
    private void Tear(ref Body v, in Body a, string what, float wayDegrees)
    {
        int part = what switch { "arm_l" => ManArmL, "arm_r" => ManArmR, "leg_l" => ManLegL, "leg_r" => ManLegR, "head" => ManHead, "halves" => ManHalves, "arm" => v.Dice.Chance(0.5f) ? ManArmL : ManArmR, "leg" => v.Dice.Chance(0.5f) ? ManLegL : ManLegR, _ => -1 };
        if (part < 0 || (v.PartsLost & 1 << part) != 0) return;
        v.PartsLost |= (ushort)(1 << part); Tally.PartsOff++; var w = Way(a, wayDegrees); var push = new Vector3(w.X * 2.5f, 2.2f, w.Z * 2.5f);
        _h.Add(new Happening(HappeningKind.PartOff, 0.5f, v.Id, a.Id, (ushort)part, v.X, v.Z, part is ManLegL or ManLegR ? 0.5f : part == ManHalves ? 1.0f : part == ManHead ? 1.6f : 1.3f, push, 1));
    }

    /// <summary>Sends a body into the air along a flat way at a speed in m/s (not a push), from a height. The living are held out of their own thinking until they land.
    /// Past thrown.aloft it stays where it is. One thread.</summary>
    private bool Fly(int i, float hx, float hz, float speed, float upDegrees, float height)
    {
        ref var b = ref _b[i]; var room = Math.Max(0, _d.Thrown.Aloft); if (_aloft.Length != room && _aloftN == 0) _aloft = new int[room];
        if (_aloftN >= _aloft.Length) { ThrownLost++; return false; }
        var up = Math.Clamp(upDegrees, 0, 90) * MathF.PI / 180; speed = MathF.Max(0, speed); b.VX = hx * MathF.Cos(up) * speed; b.VZ = hz * MathF.Cos(up) * speed; b.VY = MathF.Sin(up) * speed; b.Air = MathF.Max(0.02f, height);
        b.InTrench = false; b.Up = false; if (b.Act != Act.Dead) { b.Where = 0; b.Node = -1; b.KnockUntil = int.MaxValue; }
        for (var k = 0; k < _aloftN; k++) if (_aloft[k] == i) return true; _aloft[_aloftN++] = i; return true;
    }

    /// <summary>The bug died, or lost its grip, before the move ended: he falls where he is. Alive (inside the window): he drops alive and badly wounded, and the medics may take him.</summary>
    private void Release(int n, BattleData.KillMove mv)
    {
        ref var k = ref _killing[n]; ref var v = ref _b[k.Man]; v.Killer = 0; v.Move = 0;
        if (v.Act != Act.Dead) { MenSaved++; v.Down = true; v.Heavy = true; v.Stable = false; v.Bleed = _d.People.Bleed * v.Dice.Range(0.7f, 1.3f); Do(ref v, Act.Wounded); }
        if (mv.Lift > 0.3f) Fly(k.Man, 0, 0, 0, 90, mv.Lift); else if (v.Act != Act.Dead) v.KnockUntil = 0;
        k.Beats |= 8; EndMove(n, true);
    }

    /// <summary>The move is over: the bugs are free, the man (if still held) let go. The entry leaves the table. The dead keep their Move: the picture holds the clip's end.</summary>
    private void EndMove(int n, bool done)
    {
        ref var k = ref _killing[n]; ref var a = ref _b[k.Bug]; if (a.Move == k.Move + 1) a.Move = 0; if (k.Partner >= 0 && _b[k.Partner].Move == k.Move + 1) _b[k.Partner].Move = 0;
        ref var v = ref _b[k.Man]; if (v.Killer == k.Bug + 1) v.Killer = 0; if (!done && v.Act != Act.Dead && v.Move == k.Move + 1) v.Move = 0;
        _killing[n] = _killing[--_killingN];
    }

    /// <summary>A heavy bug's blow that didn't kill knocks him off his feet (kills.json knock), or the charge does. Never a man dug in or in a trench, nor with the NoStun cheat.
    /// False: he wasn't knocked (the old stun may stand instead).</summary>
    private bool Knock(int i, in Body a, float speed, float up)
    {
        ref var b = ref _b[i]; if (speed <= 0 || b.Act == Act.Dead || !Takeable(b) || b.Where == WhereIs.Room /* rooms W4: never knocked flying inside walls */ || b.InTrench || DugIn(b) || On(CheatKind.NoStun) || b.KnockUntil != 0) return false;
        KillTables(); if (_knockedN >= _knocked.Length) return false;
        float dx = b.X - a.X, dz = b.Z - a.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 1e-3f) { dx = MathF.Sin(a.Yaw); dz = MathF.Cos(a.Yaw); d = 1; } dx /= d; dz /= d;
        if (!Fly(i, dx, dz, speed, up, 0.05f)) return false;
        if (b.Carries >= 0) Put(i); b.Load = 0; var ahead = dx * MathF.Sin(b.Yaw) + dz * MathF.Cos(b.Yaw); var right = -dx * MathF.Cos(b.Yaw) + dz * MathF.Sin(b.Yaw);
        var way = MathF.Abs(ahead) >= MathF.Abs(right) ? ahead < 0 ? 0 : 1 : right < 0 ? 2 : 3; b.Move = (byte)Math.Min(255, KnockBase + way); b.MoveAt = _tick; b.Broken = false; if (!b.Down) Do(ref b, Act.Crawl);
        _knocked[_knockedN++] = i; MenKnocked++; return true;
    }

    /// <summary>A living body came down (BattleSim.Thrown.cs Landed): a knocked man lies knock.lie seconds; one who was dropped lies as he is.</summary>
    private void LandedAlive(ref Body b)
    {
        if (b.Move >= KnockBase && b.Killer == 0) b.KnockUntil = _tick + Math.Max(1, (int)((_d.Kills.Knock?.Lie ?? 1.6f) * ISimView.TicksPerSecond)); else b.KnockUntil = 0;
    }

    /// <summary>A man killed by fire: the solo Burning move (no killer, nobody holds him). Not inside a bunker (he isn't drawn).</summary>
    private void Burnt(ref Body b) { KillTables(); if (_burning >= 0 && b.Side == Side.Humans && !InBuilding(b) && b.Within < 0 && !b.Riding && b.Killer == 0) { b.Move = (byte)(_burning + 1); b.MoveAt = _tick; } }

    /// <summary>A bug in a move holds its place and turns with the clip; nothing else. Any thread: writes only itself.</summary>
    private void HeldBug(int i, ref Body b)
    {
        if (b.Where == WhereIs.Room) b.VX = b.VZ = 0; else Move(i, ref b, 0, 0, false); /* v0.1.2 (rooms W4): in a room it holds its floor spot */ if (b.Act != Act.Strike) { b.Act = Act.Strike; b.ActTime = 0; }
        if (_tick - b.MoveAt > 30 * ISimView.TicksPerSecond) b.Move = 0; // never held for ever (a move lost with the table's size changed)
    }

    /// <summary>A man held by a bug, knocked flying, or lying after a knock: he doesn't think, steer or fire. Any thread: writes only himself.</summary>
    private bool HeldOrKnocked(in Body b) => b.Side == Side.Humans && b.Act != Act.Dead && (b.Killer != 0 || b.KnockUntil > _tick);

    // ---- Spacing: bugs don't pile onto a man (board q26) ----

    /// <summary>True when the man is already held by another bug, or kills.ring bugs already stand at him and this one is further out than all of them: it should wait or go elsewhere.
    /// Any thread: reads the table only.</summary>
    private bool Crowded(int i, in Body b, int man, float arm)
    {
        ref readonly var v = ref _b[man]; if (v.Killer != 0 && v.Killer != i + 1) return true; var most = Math.Max(1, _d.Kills.Ring);
        float bx = v.X - b.X, bz = v.Z - b.Z, mine = bx * bx + bz * bz; var at = 0; var half = _g.Half; var reach = arm + 1.5f;
        int x0 = HashAxis(v.X - reach, half), x1 = HashAxis(v.X + reach, half), z0 = HashAxis(v.Z - reach, half), z1 = HashAxis(v.Z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var n = ref _hashAt[e]; if (n.I == i || n.Side != Side.Bugs || n.Down || n.OnBack /* v0.3.1 (v031-medbug): a Medbug on a back is not one more at him */ || n.R > 1.5f) continue; float dx = v.X - n.X, dz = v.Z - n.Z, d2 = dx * dx + dz * dz; var near = n.R + 1.2f;
                if (d2 < near * near && d2 < mine) at++;
            } }
        return at >= most;
    }

    // ---- The Tunnel bug's charge (board q27) ----

    /// <summary>The Tunnel bug: charging, or choosing to. True: it charged this tick (nothing else). Any thread: writes only itself and its own deeds.</summary>
    private bool Charges(int i, ref Body b, BattleData.KindData k, bool think, FxList fx)
    {
        if ((uint)i >= (uint)_killState.Length || _d.Kills.Charge is not { } cd) return false; ref var c = ref _killState[i]; c.Cool -= Dt;
        if (b.Act == Act.Charge)
        {
            var v = MathF.Max(0.5f, cd.Speed); float x0 = b.X, z0 = b.Z; b.Over = MathF.Max(b.Over, Dt * 2); b.InTrench = false; Move(i, ref b, c.X * v, c.Z * v, true); b.Yaw = b.AimYaw = MathF.Atan2(c.X, c.Z);
            float gx = b.X - x0, gz = b.Z - z0; var gone = MathF.Sqrt(gx * gx + gz * gz); c.Left -= MathF.Max(gone, v * Dt * 0.25f);
            Tramples(i, b, k, cd, fx);
            if (c.Left <= 0 || gone < v * Dt * 0.2f && b.ActTime > 0.5f) { c.Cool = cd.Cooldown; c.Left = 0; b.Cool = MathF.Max(b.Cool, 0.5f); Do(ref b, Act.Idle); }
            return true;
        }
        if (!think || c.Cool > 0 || b.InTrench || b.Climb > 0 || b.Move != 0 || b.Riding || cd.Least <= 0) return false;
        var man = Closest(b.X, b.Z, cd.Look + k.Radius, Side.Humans, true); if (man < 0) return false; ref var s = ref _s[man];
        float ux = s.X - b.X, uz = s.Z - b.Z, l = MathF.Sqrt(ux * ux + uz * uz); if (l < 0.5f) return false; ux /= l; uz /= l;
        if (InPath(b.X, b.Z, ux, uz, cd.Look + k.Radius, k.Radius + cd.Wide) < cd.Least) return false;
        c.X = ux; c.Z = uz; c.Left = cd.Length; b.Yaw = b.AimYaw = MathF.Atan2(ux, uz); b.Act = Act.Charge; b.ActTime = 0; fx.Decide(i, false, Choice.Rush, Why.NearEnough, b.X, b.Z, man); return true;
    }

    /// <summary>Men standing in the open (not in a trench, not dug in, not riding or inside, not down) in a straight path ahead. Reads only.</summary>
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

    /// <summary>A man the charge can meet: alive, standing, in the open (a trench or a dug-in line keeps him from it), not riding, inside, held or flying.</summary>
    private bool Open(in Body b) => b.Alive && !b.Down && !b.Gone && !b.Riding && !b.InTrench && b.Within < 0 && b.Where is not (3 or 4) && b.Killer == 0 && b.Air <= 0 && b.KnockUntil == 0 && !DugIn(b);

    /// <summary>The charge meets every man in the open at its front: a blow each (deaths by today's rules; Struck knocks the rest). Its own deeds only.</summary>
    private void Tramples(int i, in Body b, BattleData.KindData k, BattleData.ChargeData cd, FxList fx)
    {
        var half = _g.Half; var r = k.Radius + 0.6f; float fx0 = b.X + MathF.Sin(b.Yaw) * k.Radius * 0.4f, fz0 = b.Z + MathF.Cos(b.Yaw) * k.Radius * 0.4f;
        int x0 = HashAxis(fx0 - r, half), x1 = HashAxis(fx0 + r, half), z0 = HashAxis(fz0 - r, half), z1 = HashAxis(fz0 + r, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.Down || m.InTrench || m.Inside || m.R >= 1) continue; if (!Open(_b[m.I])) continue;
                float dx = m.X - fx0, dz = m.Z - fz0; if (dx * dx + dz * dz > (r + m.R) * (r + m.R)) continue;
                ref var f = ref fx.Add(FxKind.Strike, i, m.I); f.P = k.Strike; f.Q = k.Reach + 2; f.At = 0.3f; f.W = ChargeBlow;
            } }
    }
}
