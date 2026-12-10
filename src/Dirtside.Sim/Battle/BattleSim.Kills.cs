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
    internal struct KillState { public float X, Z, Left, Cool; public byte Last; public byte Phase; public float PhaseTime; public int Target, Start;
        /// <summary>v031-melee (plan 07 A.4-A.5): metres run since the last man struck (Run) or seconds stalled (Back); the skid's speed; the last point of its trampled strip; whether this
        /// charge struck anyone; the tick its maul time ends (Back).</summary>
        public float Past, Speed, RutX, RutZ; public bool Struck; public int Until; }

    private KillNow[] _killing = []; private int _killingN;
    private int[] _knocked = []; private int _knockedN;
    /// <summary>v031-melee (plan 07 A.4): beside each knocked man, the ticks he lies once he lands (0: knock.lie). Saved with _knocked.</summary>
    private int[] _knockLie = [];
    /// <summary>v031-melee (plan 07 B.4): where each partner of a tug or pack move stands (the clip's spot beside the main bug), set by Kills() for the partner's own tick; NaN none.</summary>
    [Save.Made("set every tick by Kills")] private float[] _spotX = [], _spotZ = [], _spotYaw = [];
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
    /// <summary>v031-melee (plan 07 B.6): a man's four limb bits (arms and legs); bit 0 is his weapon.</summary>
    private const ushort LimbBits = 0x1E;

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
        if (ReferenceEquals(_movesFor, _d.Kills) && _killState.Length == _b.Length && _spotX.Length == _b.Length && _knockLie.Length >= _knocked.Length && _knocked.Length >= 512) return;
        _movesFor = _d.Kills; var moves = Moves; var kinds = _d.Kinds; _movesOf = new int[kinds.Length][]; _burning = -1;
        for (var k = 0; k < kinds.Length; k++) { var n = 0; for (var m = 0; m < moves.Length; m++) if (moves[m].Bug == kinds[k].Name) n++; _movesOf[k] = new int[n]; n = 0; for (var m = 0; m < moves.Length; m++) if (moves[m].Bug == kinds[k].Name) _movesOf[k][n++] = m; }
        for (var m = 0; m < moves.Length; m++) if (moves[m].Victim == "fire") _burning = m;
        _knockShare = new float[kinds.Length]; _knockSpeed = new float[kinds.Length]; _knockUp = new float[kinds.Length];
        foreach (var by in _d.Kills.Knock?.By ?? []) for (var k = 0; k < kinds.Length; k++) if (kinds[k].Name == by.Name) { _knockShare[k] = by.Share; _knockSpeed[k] = by.Speed; _knockUp[k] = by.Up; }
        var most = Math.Max(0, _d.Kills.Most); if (_killing.Length != most) { var keep = Math.Min(_killingN, most); var a = new KillNow[most]; Array.Copy(_killing, a, keep); _killing = a; _killingN = keep; }
        if (_knocked.Length < 512) Array.Resize(ref _knocked, 512); if (_knockLie.Length < _knocked.Length) Array.Resize(ref _knockLie, _knocked.Length);
        if (_killState.Length != _b.Length) Array.Resize(ref _killState, _b.Length);
        if (_spotX.Length != _b.Length) { _spotX = new float[_b.Length]; _spotZ = new float[_b.Length]; _spotYaw = new float[_b.Length]; Array.Fill(_spotX, float.NaN); }
        ChargeTables(); // v031-melee: the charge and wound numbers by kind, the maul moves (BattleSim.Charge.cs)
    }

    /// <summary>Where he is for a kill move: 0 standing in the open, 1 in a trench or dug in, 2 lying (down, asleep, crawling or knocked).</summary>
    private byte VictimClass(in Body v) => v.Down || v.Asleep || v.Act == Act.Crawl || v.KnockUntil != 0 ? (byte)2 : v.InTrench || DugIn(v) ? (byte)1 : (byte)0;

    /// <summary>Whether a man can be taken by a bug's move at all: not riding, not in a vehicle, bunker or building, not carried, not in the air, not gone, not taken already.</summary>
    private bool Takeable(in Body b) => b.Side == Side.Humans && !b.Riding && (b.Where == WhereIs.Room || b.Where is not (3 or 4) && b.Within < 0 && !InBuilding(b)) /* v0.1.2 (rooms W4, B17 3.2 5): kill moves play in rooms too */ && b.Carrier < 0 && b.Air <= 0 && b.VY == 0 && !b.Gone && b.Killer == 0 && _d.Kinds[b.Kind].Radius < 1;

    /// <summary>From Kill, while a bug's blow is carried out: picks a move and begins it. 0: none (a plain death), 1: taken alive (the death waits for the kill beat), 2: taken dead.</summary>
    /// <param name="dead">v031-melee (plan 07 A.7): a wild bug tears at a corpse: the move starts with its kill beat done and nothing about him changes but his parts.</param>
    /// <param name="maul">v031-melee: a maul (FxKind.Seize), not a killing blow: no kills.share roll.</param>
    private int Grab(int man, bool dead = false, bool maul = false)
    {
        KillTables(); var bug = _grabBy; ref var a = ref _b[bug]; ref var v = ref _b[man]; var kills = _d.Kills;
        if (!a.Able || a.Move != 0 || a.Side != Side.Bugs || !Takeable(v) || (uint)a.Kind >= (uint)_movesOf.Length || _movesOf[a.Kind].Length == 0) return 0;
        if (!maul && kills.Share < 1 && !a.Dice.Chance(kills.Share)) return 0;
        var moves = Moves; var list = _movesOf[a.Kind]; var cls = _grabClass; var total = 0f; int partner = -1, partner2 = -1; var last = (uint)bug < (uint)_killState.Length ? _killState[bug].Last : (byte)0;
        for (var pass = 0; pass < 2; pass++)
        {
            if (pass == 1) last = 0; // only one move fits: it may come twice in a row
            total = 0; foreach (var m in list) total += Fits(m, bug, man, cls, last, ref partner, ref partner2);
            if (total > 0) break;
        }
        if (total <= 0) return 0;
        if (_killingN >= _killing.Length) { KillsLost++; return 0; }
        var roll = a.Dice.Unit() * total; var pick = list[^1]; int p1 = -1, p2 = -1;
        foreach (var m in list) { var w = Fits(m, bug, man, cls, last, ref p1, ref p2); if (w <= 0) continue; roll -= w; if (roll <= 0) { pick = m; break; } }
        if (Fits(pick, bug, man, cls, last, ref partner, ref partner2) <= 0) return 0;
        var mv = moves[pick]; if (mv.Needs is not ("partner" or "pack")) partner = -1; if (mv.Needs != "pack") partner2 = -1;
        _killing[_killingN++] = new KillNow { Bug = bug, Man = man, Partner = partner, Move = pick, Start = _tick, Partner2 = partner2, HpAt = a.Hp }; // v031-melee: Partner2 -1 unless a pack move; the bug's health at the grab (letGo)
        if ((uint)bug < (uint)_killState.Length) _killState[bug].Last = (byte)(pick + 1);
        Busy(ref a, pick, mv); if (partner >= 0) Busy(ref _b[partner], pick, mv); if (partner2 >= 0) Busy(ref _b[partner2], pick, mv); if (mv.Sweep > 0) Sweep(bug, man, Math.Min(mv.Sweep, Math.Max(0, kills.FurrowMost - 1)));
        v.Move = (byte)(pick + 1); v.Killer = bug + 1; v.MoveAt = _tick; v.KnockUntil = 0; v.VX = v.VZ = 0; if (mv.Lifts) v.InTrench = false; Hold(ref v, a, mv); RoomHeld(man);
        if (dead || mv.SaveWindow <= 0) { _killing[_killingN - 1].Beats |= 1; return 2; }
        // Held alive and badly wounded until the kill beat.
        if (v.Carries >= 0) Put(man); v.Load = 0; if (!v.Down) { v.Down = true; v.Downs++; Tally.WentDown++; } v.Heavy = true; v.Stable = false; v.Up = false; v.Work = 0; v.Bleed = 0; v.Hp = MathF.Max(1, v.Full * 0.08f); v.Broken = false; Do(ref v, Act.Wounded);
        return 1;
    }

    /// <summary>How much a move is wanted for this man by this bug (0: it doesn't fit).</summary>
    private float Fits(int m, int bug, int man, byte cls, byte last, ref int partner, ref int partner2)
    {
        var mv = Moves[m]; ref readonly var a = ref _b[bug]; if (mv.Weight <= 0 || last == m + 1) return 0;
        var fits = cls == LychGrab ? mv.Victim == "pit" : cls == MaulClass ? mv.Victim == "maul" : mv.Victim switch /* v0.3.3 (contract; v033-pit): only a Lych's strike takes pit moves; "pit" fits no other class */ { "any" => true, "stand" => cls == 0, "trench" => cls == 1, "lying" => cls == 2, _ => false }; if (!fits) return 0; // v031-melee: a maul takes only maul moves, and only a maul takes them
        if (mv.Needs == "arms" && (a.PartsLost & 0x30) == 0x30) return 0; if (_b[man].Where == WhereIs.Room && (mv.ThrowSpeed > 0 || mv.Lift > 0.3f)) return 0; // v0.1.2 (rooms W4): in a room, only moves that keep him on the floor (no throws through walls)
        var weight = mv.Weight;
        if (mv.Needs is "partner" or "pack")
        {
            partner = Partner(bug, man, -1); if (partner < 0) return 0;
            if (mv.Needs == "pack") { partner2 = Partner(bug, man, partner); if (partner2 < 0) return 0; }
            if (Striking(partner)) weight *= MathF.Max(1, _d.Kills.Wound?.PackWeight ?? 1); // v031-melee (plan 07 B.4): two or more of a kind at one man within a second: their pack moves come more
        }
        return weight;
    }

    /// <summary>A bug that struck (or cocked a strike) within the last second.</summary>
    private bool Striking(int j) => (uint)j < (uint)_b.Length && _b[j].Act is Act.Strike or Act.Ready && _b[j].ActTime < 1;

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
    private int Partner(int bug, int man, int not)
    {
        ref readonly var v = ref _b[man]; var reach = _d.Kills.TugReach; var half = _g.Half; var best = -1; var bd = float.MaxValue;
        int x0 = HashAxis(v.X - reach - 2, half), x1 = HashAxis(v.X + reach + 2, half), z0 = HashAxis(v.Z - reach - 2, half), z1 = HashAxis(v.Z + reach + 2, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                var j = _hashAt[e].I; if (j == bug || j == not) continue; ref readonly var p = ref _b[j]; if (p.Side != Side.Bugs || p.Kind != _b[bug].Kind || !p.Able || p.Move != 0 || p.Gone || p.Riding) continue;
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
            if (k.Partner >= 0 && !_b[k.Partner].Able) { _b[k.Partner].Move = 0; Unspot(k.Partner); k.Partner = -1; } // a tug's partner died: the other finishes alone
            if (mv?.Needs != "pack") k.Partner2 = -1; else if (k.Partner2 >= 0 && !_b[k.Partner2].Able) { _b[k.Partner2].Move = 0; Unspot(k.Partner2); k.Partner2 = -1; } // v031-melee: a pack's second partner (an old save's entry has none)
            var held = (k.Beats & 8) == 0;
            if (mv is null || v.Gone || v.Carrier >= 0 || held && v.Killer != k.Bug + 1) { EndMove(n, false); continue; }
            var broken = !a.Able || a.Gone || mv.Needs == "arms" && (a.PartsLost & 0x30) == 0x30;
            if (broken && held) { Release(n, mv); continue; } // the bug died, or lost what it grips with: he falls where he is
            if (held && (k.Beats & 1) == 0 && mv.LetGo > 0 && a.Hp < k.HpAt - mv.LetGo * a.Full) { var bug = k.Bug; Release(n, mv); LetGoOf(bug); continue; } // v031-melee (plan 07 A.7): hurt badly in the window, it lets go
            if (held && (k.Beats & 1) == 0 && mv.Victim == "pit") { var free = false; PitPulled(n, ref free); if (free) { var bug = k.Bug; Release(n, mv); LetGoOf(bug); continue; } } // v0.3.3 (contract; v033-pit): two mates haul him out
            if (held) { Hold(ref v, a, mv); RoomHeld(k.Man); } // v0.1.2 (rooms W4): a man held in a room stays on its floor
            if (held) { Spot(k.Partner, a, mv.PartnerAhead, mv.PartnerAside, v); Spot(k.Partner2, a, mv.Partner2Ahead, mv.Partner2Aside, v); } // v031-melee (plan 07 B.4): partners stand where the clip says
            if (mv.Bites is { } bites) for (var q = 0; q < bites.Length && q < 4; q++) { var bit = (byte)(16 << q); if ((k.Beats & bit) == 0 && t >= bites[q].At) { k.Beats |= bit; Tear(ref v, a, bites[q].Tear, bites[q].Way * 180 / MathF.PI, bites[q].Fling); } } // v031-melee (plan 07 A.7): bites, before the kill beat too
            if ((k.Beats & 1) == 0 && t >= mv.SaveWindow) { k.Beats |= 1; if (v.Act != Act.Dead) { if (mv.Victim is "maul" or "pit") _hive.MeleeWon++; /* v031-melee: a maul's kill isn't made by Struck; v0.3.3 (contract; v033-pit): nor a Lych's */ var g = _grabBy; _grabBy = -1; v.Down = false; HarmIs(k.Man, LossCause.Bites); /* v0.3.2 (playtest, item 7) */ Kill(k.Man, Way(a, mv.ThrowWay) * 2 + Vector3.UnitY, 0.6f, 0.5f); _grabBy = g; v.Move = (byte)(k.Move + 1); v.Killer = held ? k.Bug + 1 : 0; } }
            if (mv.Tear.Length > 0 && (k.Beats & 2) == 0 && t >= mv.TearAt && (k.Beats & 1) != 0) { k.Beats |= 2; Tear(ref v, a, mv.Tear, mv.ThrowWay); }
            if (mv.Tear2.Length > 0 && (k.Beats & 4) == 0 && t >= mv.Tear2At && (k.Beats & 1) != 0) { k.Beats |= 4; Tear(ref v, a, mv.Tear2, mv.ThrowWay + 180); }
            if (held && mv.ThrowSpeed > 0 && t >= mv.ThrowAt && (k.Beats & 1) != 0) { k.Beats |= 8; v.Killer = 0; var w = Way(a, mv.ThrowWay); Fly(k.Man, w.X, w.Z, MathF.Min(mv.ThrowSpeed, _d.Kills.MostThrow), mv.ThrowUp, mv.Lift); }
            if (held && t >= mv.Length) { k.Beats |= 8; v.Killer = 0; if (mv.Lift > 0.3f) Fly(k.Man, 0, 0, 0, 90, mv.Lift); }
            if (t >= MathF.Max(mv.Busy, mv.Length)) { if (mv.Takes) TakenUnder(k.Bug, k.Man); EndMove(n, true); continue; } // v0.3.3 (contract; v033-pit): a move that takes him: pulled under, carried home through the ground
            n++;
        }
        if (_tick % 10 == 5) ChargeRuts(); // v031-melee (plan 07 A.4): the charges' trampled strip (BattleSim.Charge.cs)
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
            _knocked[n] = _knocked[--_knockedN]; if (n < _knockLie.Length && _knockedN < _knockLie.Length) _knockLie[n] = _knockLie[_knockedN];
        }
    }

    /// <summary>The way a move throws or flings: <paramref name="degrees"/> from the bug's heading, + to its right; flat, unit.</summary>
    private static Vector3 Way(in Body a, float degrees) { var y = a.Yaw + degrees * MathF.PI / 180; return new Vector3(MathF.Sin(y), 0, MathF.Cos(y)); }

    /// <summary>A move's tear beat: the part comes off (its PartsLost bit and a PartOff the picture throws from his real joint). "halves": in two at the waist.</summary>
    private void Tear(ref Body v, in Body a, string what, float wayDegrees, float fling = 2.5f)
    {
        int part = what switch { "arm_l" => ManArmL, "arm_r" => ManArmR, "leg_l" => ManLegL, "leg_r" => ManLegR, "head" => ManHead, "halves" => ManHalves, "arm" => v.Dice.Chance(0.5f) ? ManArmL : ManArmR, "leg" => v.Dice.Chance(0.5f) ? ManLegL : ManLegR, _ => -1 };
        if (part < 0 || (v.PartsLost & 1 << part) != 0) return;
        v.PartsLost |= (ushort)(1 << part); Tally.PartsOff++; var w = Way(a, wayDegrees); var push = new Vector3(w.X * fling, 2.2f, w.Z * fling);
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
        if (v.Act != Act.Dead) { MenSaved++; v.Down = true; v.Heavy = true; v.Stable = false; v.Bleed = _d.People.Bleed * v.Dice.Range(0.7f, 1.3f) / ((v.PartsLost & LimbBits) != 0 ? MathF.Max(1, _d.Kills.Wound?.TornBleed ?? 1) : 1); Do(ref v, Act.Wounded); } // v031-melee (plan 07 B.6): missing a limb, he bleeds tornBleed times as fast
        if (mv.Lift > 0.3f) Fly(k.Man, 0, 0, 0, 90, mv.Lift); else if (v.Act != Act.Dead) v.KnockUntil = 0;
        PitReleased(k.Man, mv); // v0.3.3 (contract; v033-pit): a man let out of a pit climbs out (knock way 7)
        k.Beats |= 8; EndMove(n, true);
    }

    /// <summary>v031-melee (plan 07 A.7, review): a big bug hurt into letting go gives up its maul: its charge ends on its next tick (so it never seizes the man it dropped again at
    /// once) and it reels for its kind's stumble seconds before it strikes again. One thread.</summary>
    private void LetGoOf(int bug)
    {
        if ((uint)bug >= (uint)_b.Length || (uint)bug >= (uint)_killState.Length) return; ref var c = ref _killState[bug]; if (c.Phase == (byte)ChargePhase.Back) c.Until = _tick;
        if (ChargeOf(_b[bug].Kind) is { } ck) _b[bug].Cool = MathF.Max(_b[bug].Cool, ck.Stumble);
    }

    /// <summary>The move is over: the bugs are free, the man (if still held) let go. The entry leaves the table. The dead keep their Move: the picture holds the clip's end.</summary>
    private void EndMove(int n, bool done)
    {
        ref var k = ref _killing[n]; ref var a = ref _b[k.Bug]; if (a.Move == k.Move + 1) a.Move = 0; if (k.Partner >= 0 && _b[k.Partner].Move == k.Move + 1) _b[k.Partner].Move = 0; Unspot(k.Partner);
        if (k.Partner2 >= 0 && (uint)k.Move < (uint)Moves.Length && Moves[k.Move].Needs == "pack") { if (_b[k.Partner2].Move == k.Move + 1) _b[k.Partner2].Move = 0; Unspot(k.Partner2); }
        ref var v = ref _b[k.Man]; if (v.Killer == k.Bug + 1) v.Killer = 0; if (!done && v.Act != Act.Dead && v.Move == k.Move + 1) v.Move = 0;
        _killing[n] = _killing[--_killingN];
    }

    /// <summary>A heavy bug's blow that didn't kill knocks him off his feet (kills.json knock), or the charge does. Never a man dug in or in a trench, nor with the NoStun cheat.
    /// False: he wasn't knocked (the old stun may stand instead).</summary>
    /// <param name="lie">v031-melee (plan 07 A.4): seconds he lies once he lands (below 0: knock.lie).</param>
    /// <param name="wx">v031-melee: the flat way he flies (NaN: away from the bug); <paramref name="way"/>: the picture's way (below 0: from the flight: 0 back, 1 forward, 2 left, 3 right;
    /// 4 under its feet, 5 a dive to his left, 6 to his right); <paramref name="height"/>: where he starts (a rider thrown from a truck's bed).</param>
    /// <param name="fromTrench">v0.3.3 (contract; v033-hill): a Hill bug's blade throws him out of his trench or hole (the trench and dug-in refusals don't hold).</param>
    private bool Knock(int i, in Body a, float speed, float up, float lie = -1, float wx = float.NaN, float wz = 0, int way = -1, float height = 0.05f, bool fromTrench = false)
    {
        ref var b = ref _b[i]; if (speed <= 0 || b.Act == Act.Dead || !Takeable(b) || b.Where == WhereIs.Room /* rooms W4: never knocked flying inside walls */ || !fromTrench && (b.InTrench || DugIn(b)) || On(CheatKind.NoStun) || b.KnockUntil != 0) return false;
        KillTables(); if (_knockedN >= _knocked.Length) return false;
        float dx, dz; if (float.IsFinite(wx)) { var l = MathF.Max(1e-3f, MathF.Sqrt(wx * wx + wz * wz)); dx = wx / l; dz = wz / l; } else { dx = b.X - a.X; dz = b.Z - a.Z; var d = MathF.Sqrt(dx * dx + dz * dz); if (d < 1e-3f) { dx = MathF.Sin(a.Yaw); dz = MathF.Cos(a.Yaw); d = 1; } dx /= d; dz /= d; }
        if (!Fly(i, dx, dz, speed, up, height)) return false;
        if (b.Carries >= 0) Put(i); b.Load = 0; var ahead = dx * MathF.Sin(b.Yaw) + dz * MathF.Cos(b.Yaw); var right = -dx * MathF.Cos(b.Yaw) + dz * MathF.Sin(b.Yaw);
        if (way < 0) way = MathF.Abs(ahead) >= MathF.Abs(right) ? ahead < 0 ? 0 : 1 : right < 0 ? 2 : 3; b.Move = (byte)Math.Min(255, KnockBase + way); b.MoveAt = _tick; b.Broken = false; if (!b.Down) Do(ref b, Act.Crawl);
        _knockLie[_knockedN] = lie < 0 ? 0 : Math.Max(1, (int)(lie * ISimView.TicksPerSecond)); _knocked[_knockedN++] = i; MenKnocked++; return true;
    }

    /// <summary>A living body came down (BattleSim.Thrown.cs Landed): a knocked man lies knock.lie seconds; one who was dropped lies as he is.</summary>
    private void LandedAlive(int i, ref Body b)
    {
        var lie = 0; for (var n = 0; n < _knockedN && n < _knockLie.Length; n++) if (_knocked[n] == i) { lie = _knockLie[n]; break; } // v031-melee: a charge's knock lies charge.lie, a dive charge.diveLie
        if (b.Move >= KnockBase && b.Killer == 0) b.KnockUntil = _tick + (lie > 0 ? lie : Math.Max(1, (int)((_d.Kills.Knock?.Lie ?? 1.6f) * ISimView.TicksPerSecond))); else b.KnockUntil = 0;
    }

    /// <summary>A man killed by fire: the solo Burning move (no killer, nobody holds him). Not inside a bunker (he isn't drawn).</summary>
    private void Burnt(ref Body b) { KillTables(); if (_burning >= 0 && b.Side == Side.Humans && !InBuilding(b) && b.Within < 0 && !b.Riding && b.Killer == 0) { b.Move = (byte)(_burning + 1); b.MoveAt = _tick; } }

    /// <summary>A bug in a move holds its place and turns with the clip; nothing else. Any thread: writes only itself.</summary>
    private void HeldBug(int i, ref Body b)
    {
        if (b.Where != WhereIs.Room && (uint)i < (uint)_spotX.Length && float.IsFinite(_spotX[i])) // v031-melee (plan 07 B.4): a partner walks to its spot beside the main bug (a real Move, no snap)
        {
            float dx = _spotX[i] - b.X, dz = _spotZ[i] - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var k = _d.Kinds[b.Kind]; var v = MathF.Min(k.Run, d * 4);
            if (d > 0.15f) Move(i, ref b, dx / d * v, dz / d * v, false); else Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = TurnAt(b.Yaw, _spotYaw[i], k.Turn * 2 * Dt);
        }
        else if (b.Where == WhereIs.Room) b.VX = b.VZ = 0; else Move(i, ref b, 0, 0, false); /* v0.1.2 (rooms W4): in a room it holds its floor spot */ if (b.Act != Act.Strike) { b.Act = Act.Strike; b.ActTime = 0; }
        if (_tick - b.MoveAt > 30 * ISimView.TicksPerSecond) b.Move = 0; // never held for ever (a move lost with the table's size changed)
    }

    /// <summary>A partner's spot: <paramref name="ahead"/>, <paramref name="aside"/> from the main bug as Hold places the man; it faces the man. One thread.</summary>
    private void Spot(int p, in Body a, float ahead, float aside, in Body man)
    {
        if ((uint)p >= (uint)_spotX.Length || ahead == 0 && aside == 0) return; float fx = MathF.Sin(a.Yaw), fz = MathF.Cos(a.Yaw), rx = -MathF.Cos(a.Yaw), rz = MathF.Sin(a.Yaw); var edge = _g.Half - 2;
        _spotX[p] = Math.Clamp(a.X + fx * ahead + rx * aside, -edge, edge); _spotZ[p] = Math.Clamp(a.Z + fz * ahead + rz * aside, -edge, edge); _spotYaw[p] = MathF.Atan2(man.X - _spotX[p], man.Z - _spotZ[p]);
    }
    private void Unspot(int p) { if ((uint)p < (uint)_spotX.Length) _spotX[p] = float.NaN; }

    /// <summary>A man held by a bug, knocked flying, or lying after a knock: he doesn't think, steer or fire. Any thread: writes only himself.</summary>
    private bool HeldOrKnocked(in Body b) => b.Side == Side.Humans && b.Act != Act.Dead && (b.Killer != 0 || b.KnockUntil > _tick || b.Act == Act.Flinch && b.Move == 0 && b.MoveAt > _tick && !b.Down); // v031-melee (plan 07 B.3): staggered by a blow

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
                ref var n = ref _hashAt[e]; if (n.I == i || n.Side != Side.Bugs || n.Down || n.OnBack /* v0.3.1 (v031-medbug): a Medbug on a back is not one more at him */ || n.Up /* v0.3.3 (contract; v033-bomber): nor a flyer overhead */ || n.R > 1.5f) continue; float dx = v.X - n.X, dz = v.Z - n.Z, d2 = dx * dx + dz * dz; var near = n.R + 1.2f;
                if (d2 < near * near && d2 < mine) at++;
            } }
        return at >= most;
    }
}
