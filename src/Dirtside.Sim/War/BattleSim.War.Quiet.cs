using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>Squares of 256 m over the whole planet that know whether the enemy is near. Looked at anew twice a second, and at once where something bursts.</summary>
internal sealed class Squares
{
    public const int Size = 256; public readonly int Side; private readonly float _half; private readonly byte[] _who, _near; private readonly int[] _hot; private readonly List<int> _used = new(1024);
    public Squares(float half) { _half = half; Side = (int)MathF.Ceiling(2 * half / Size); _who = new byte[Side * Side]; _near = new byte[Side * Side]; _hot = new int[Side * Side]; }
    /// <summary>1 ours, 2 bugs, 4 bugs that are awake and not on their way home.</summary>
    public const byte Ours = 1, Bugs = 2, Awake = 4;
    public int At(float x, float z) => Math.Clamp((int)((z + _half) / Size), 0, Side - 1) * Side + Math.Clamp((int)((x + _half) / Size), 0, Side - 1);
    public void Begin() { foreach (var s in _used) { _who[s] = 0; for (var n = 0; n < 9; n++) if (Beside(s, n) is >= 0 and var o) _near[o] = 0; } _used.Clear(); }
    public void Add(float x, float z, byte who) { var s = At(x, z); if (_who[s] == 0) _used.Add(s); _who[s] |= who; }
    public void End(out bool clash) { clash = false; foreach (var s in _used) for (var n = 0; n < 9; n++) if (Beside(s, n) is >= 0 and var o) _near[o] |= _who[s]; foreach (var s in _used) clash |= (_who[s] & Ours) != 0 && (_near[s] & Awake) != 0; }
    private int Beside(int s, int n) { int x = s % Side + n % 3 - 1, z = s / Side + n / 3 - 1; return (uint)x < Side && (uint)z < Side ? z * Side + x : -1; }
    /// <summary>Something burst or was hit there: nobody round it is calm for a while.</summary>
    public void Heat(float x, float z, int until) { var s = At(x, z); if (_hot[s] >= until - 20) return; for (var n = 0; n < 9; n++) if (Beside(s, n) is >= 0 and var o) _hot[o] = Math.Max(_hot[o], until); }
    /// <summary>No enemy within 256 m, and nothing has burst there lately.</summary>
    public bool Calm(float x, float z, byte enemy, int tick) { var s = At(x, z); return (_near[s] & enemy) == 0 && _hot[s] <= tick; }
    /// <summary>For the Hive's eyes (hive): the squares in use since the last survey, what is in one, whether bugs are in it or beside it, and its middle.</summary>
    public int UsedN => _used.Count; public int UsedAt(int k) => _used[k]; public byte Who(int s) => _who[s]; public bool BugsNear(int s) => (_near[s] & Bugs) != 0;
    public float MiddleX(int s) => (s % Side + 0.5f) * Size - _half; public float MiddleZ(int s) => (s / Side + 0.5f) * Size - _half;

}

// Who is far from any enemy costs little. A walker with nobody to fear thinks and makes room every fourth tick and walks straight on between; one who stands looks up every eighth;
// squads look about only when they have moved. They are the same bodies in the same places all the time, so waking them is nothing but doing the next tick in full.
// And while nothing fights, time may run fast (Run), which stops by itself.
public sealed partial class BattleSim
{
    private bool CalmAt(float x, float z, Side mine) => _w!.Squares.Calm(x, z, mine == Side.Humans ? Squares.Bugs : Squares.Ours, _tick);

    /// <summary>Twice a second: where everybody is.</summary>
    private void Survey()
    {
        if (_tick % 10 != 1) return; var w = _w!; var s = w.Squares; s.Begin(); for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (b.Act != Act.Dead && !b.Gone) s.Add(b.X, b.Z, Squares.Ours); }
        foreach (var h in _houses) { if (h.Used == 0 || h.Able == 0) continue; var who = (byte)(Squares.Bugs | (h.Awake && h.Plan is not (Plan.Leave or Plan.Back) ? Squares.Awake : 0)); for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Act != Act.Dead && !b.Gone) s.Add(b.X, b.Z, who); } }
        foreach (var b in w.Buildings) if (b.Side == Side.Humans && !b.Ruin) s.Add(b.X, b.Z, Squares.Ours); s.End(out _); w.Clash = BugSeenNow(); _bugClash = BugsSeated && BugClashNow(); /* v0.3: whenever a person plays the bugs */ /* v0.2.1: men near the Hive's own, in a war played as the bugs (BattleSim.War.SideSight.cs) */ // v0.1.2 (defences W3; 3-hour run issue 4): only a bug really seen
    }

    /// <summary>v0.1.2 (defences W3; the owner, 6 Dec: "the slow-down should only happen when a bug is actually seen ... not by cheating distance"; 3-hour run issue 4): an awake bug (not on
    /// its way home) that something of ours sees now: one a squad's own eyes picked out (its line of sight, the night's reach), one standing in a shining spotlight's pool, or one within a
    /// man's sight (rifleman's, the night's share) of a standing building of ours. Never by the 256 m squares alone. One thread, twice a second.</summary>
    private bool BugSeenNow()
    {
        for (var k = 0; k < _squads.Length; k++) { var q = _squads[k]; if (q.Able == 0) continue; for (var j = 0; j < q.SeenN; j++) { var i = q.Seen[j]; if ((uint)i < (uint)_b.Length && Threat(i)) return true; } }
        var reach = NightReach(_d.Kinds[Rifleman].Sight);
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || h.Able == 0 || !h.Awake || h.Plan is Plan.Leave or Plan.Back) continue;
            for (var c = 0; c < _poolN; c++) if (!_box[n].Far(_litX[c], _litZ[c], _litR[c])) for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able || b.Gone) continue; float dx = b.X - _litX[c], dz = b.Z - _litZ[c]; if (dx * dx + dz * dz <= _litR[c] * _litR[c] && !CrewBlind(c, b.X, b.Z) /* v0.3.10 (v0310-cover) */) return true; }
            foreach (var s in _w!.Buildings)
            {
                if (s.Side != Side.Humans || !s.Stands || _box[n].Far(s.X, s.Z, reach + 8)) continue; var d = KindOf(s); var r = reach + MathF.Max(d.HalfWide, d.HalfDeep);
                for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able || b.Gone) continue; float dx = b.X - s.X, dz = b.Z - s.Z; if (dx * dx + dz * dz <= r * r) return true; }
            }
        }
        return false;
    }

    /// <summary>A bug that counts for <see cref="BugSeenNow"/>: alive, above ground, of an awake nest not on its way home.</summary>
    private bool Threat(int i) { ref var b = ref _b[i]; if (b.Side != Side.Bugs || !b.Able || b.Gone || (uint)b.Group >= (uint)_houses.Length) return false; var h = _houses[b.Group]; return h.Awake && h.Plan is not (Plan.Leave or Plan.Back); }

    /// <summary>One tick of a body far from any enemy, if it needs no more than that. Never the body driven by hand (BattleSim.Steer.cs): it answers the keys every tick. Writes only itself.</summary>
    private bool Coasts(int i, ref Body b)
    {
        if (i == _steerI || b.Role == Role.Driver /* v0.1.2 (drive W3): vehicles always go through their drive model */ || b.Hurt > 0 || b.Down || b.Broken || b.Riding || b.InTrench || b.Climb > 0 || b.Stuck > 0 || b.Threat >= 0 || b.Bleed > 0 || b.Role == Role.Chrism && ChrismBusy(i) /* v0.3.1 (v031-medbug): a Medbug tending or filling its sac counts every tick */ || b.Role is Role.Lych or Role.Verger or Role.Mourner /* v0.3.3 (contract): their own ticks (a Lych's errands, a Verger's blade, a flyer's height) never coast */ || !CalmAt(b.X, b.Z, b.Side)) return false;
        if (b.Act is Act.Walk or Act.Run or Act.Carry)
        {
            if ((_tick + i & 3) == 0 || b.VX * b.VX + b.VZ * b.VZ < 0.5f) return false; float x = b.X + b.VX * Dt, z = b.Z + b.VZ * Dt, edge = _g.Half - 2; if (MathF.Abs(x) > edge || MathF.Abs(z) > edge || _g.Stuck(x, z)) return false; b.X = x; b.Z = z; b.SinceMoved += Dt; b.Held += Dt;
        }
        else if (b.Act != Act.Idle || (_tick + i & 7) == 0 || (b.Role is Role.Hand or Role.Driver) && b.Side == Side.Humans || b.Reload > 0 || b.VX != 0 || b.VZ != 0) return false;
        b.Think -= Dt; b.Wait -= Dt; b.Cool -= Dt; if (b.Side == Side.Humans) { b.Grenade -= Dt; b.Press = MathF.Max(0, b.Press - _d.People.PressFade * Dt); } return true;
    }

    // ---- Who looks about next. Those in a fight every two seconds, those on the way when they have come some distance, the rest seldom.
    // One who stands where he last looked from, far from any enemy, would see the same again: every ten minutes is enough. (Once a minute made the ground round
    // every such squad again and again, for squads spread over the planet the most of all page making.)

    private void ChooseEyes()
    {
        var w = _w!; w.Look0 = w.Look1 = w.Look2 = -1; float s0 = 1, s1 = 1, s2 = 0.6f; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; var at = _g.Lookout[k]; float score; if (q.Able == 0) { if (at == Nowhere) continue; score = 5; }
            else if (at == Nowhere) score = 1000; else { var moved = MathF.Sqrt((q.X - at.X) * (q.X - at.X) + (q.Z - at.Z) * (q.Z - at.Z)); float age = _tick - w.Looked[k]; score = CalmAt(q.X, q.Z, Side.Humans) ? moved / 40 + age / (moved < 4 ? 12000 : 1200) : moved / 6 + age / (q.Near + q.Crowd > 0 || q.Order is Order.Reinforce or Order.Counter or Order.FallBack ? 40 : 100); }
            if (score > s0) { w.Look2 = w.Look1; s2 = s1; w.Look1 = w.Look0; s1 = s0; w.Look0 = k; s0 = score; } else if (score > s1) { w.Look2 = w.Look1; s2 = s1; w.Look1 = k; s1 = score; } else if (score > s2) { w.Look2 = k; s2 = score; }
        }
        // Two look in the next tick; the ground round the third is made ready meanwhile.
        for (var n = 0; n < 2; n++) { var k = n == 0 ? w.Look0 : w.Look1; if (k >= 0) w.Looked[k] = _tick; }
    }

    // ---- Time

    /// <summary>A shot, a bite, a burst or a blow at a wall, now.</summary>
    private void Fought(float x, float z) { if (_w is not { } w) return; w.FoughtAt = _tick; }
    private void Lost() { if (_w is not { } w || !HumansSeated) return; w.LostAt = _tick; } // v0.3: whenever a person plays the ship (both sides' losses stop fast time online) // v0.2.1: the humans' losses; in a war played as the bugs it is the Hive's that stop fast time (BugsLost) // v0.1.2 (C0): no words (news is gone); fast time still stops

    public bool Quiet(out string why)
    {
        why = ""; if (_w is not { } w) { why = "Only in a war"; return false; } if (End != BattleEnd.None) why = "The war is over"; else if (w.LostAt == _tick) why = "Losses"; /* v0.3.2 (playtest, item 6): a word for the speed buttons ("Slowed: losses"); no news line, no sound */ else if (HumansSeated && w.Clash || BugsSeated && _bugClash) why = HumansSeated && w.Clash ? "Bugs in sight" : "Men nearby"; /* v0.3: each side a person plays */ /* v0.2.1: in a war played as the bugs, men near an awake nest or a bug building */ /* v0.1.2 (defences W3): Clash is a bug really seen now */ else if (_flyN > 0 || _rocketN > 0 || _aloftN > 0 || _tick - w.FoughtAt < 100) why = "There is fighting"; /* shells, rockets or thrown bodies in the air (Build 4) */ return why == "" && w.LostAt != _tick; // v0.1.2 (C0): something of ours lost stops it
    }

    /// <remarks>v0.3.7 (pace, F03): steered by the clock, not by a guess of a tick's cost: after each tick, once <see cref="StopAt"/> has passed and the picture waits
    /// (<see cref="PictureWaits"/>), the batch ends there with no reason (why stays ""): fewer ticks than asked, and fast time goes on. The ask still bounds every batch.</remarks>
    public int Run(int ticks, out string why)
    {
        why = ""; if (_w is null || !Quiet(out why)) { Step(); return 1; } var n = 0; _hush = true; _crew.Warm = true; /* v0.3.7 (pace, S2) */ try { while (n < ticks) { Step(); n++; _keep = true; if (!Quiet(out why)) break; if (n < ticks && TimeIsUp()) break; } } finally { _hush = _keep = false; _crew.Warm = false; } Show(); return n;
    }
    /// <summary>v0.3.3 (v033-perf 4a): at 2x and 4x, the frame's ticks stepped in one go beside the card (IWar.Batch): every happening of them stays in the list for the picture,
    /// as fast time keeps them, and it never stops early for a quiet war ending (only for the war's end). The same war as stepping them one by one.</summary>
    public int Batch(int ticks)
    {
        if (_w is null || End != BattleEnd.None || ticks <= 1) { Step(); return 1; }
        var n = 0; _hush = true; _crew.Warm = true; /* v0.3.7 (pace, S2) */ try { while (n < ticks) { Step(); n++; _keep = true; if (End != BattleEnd.None) break; if (n < ticks && TimeIsUp()) break; } } finally { _hush = _keep = false; _crew.Warm = false; } Show(); return n; // v0.3.7 (pace, F03): the same clock as Run
    }
    /// <summary>v0.3.7 (pace, F03): the earliest moment a batch (Run, Batch) may end before its count, as a Stopwatch timestamp; 0: never, the whole count is stepped (tools, checks).
    /// Set by the window before each batch, with <see cref="PictureWaits"/>. Not saved: only of use within one batch.</summary>
    [Save.Made("set before each batch")] public long StopAt;
    /// <summary>v0.3.7 (pace, F03): the window waits for this batch to show its frame (set by its Wait, cleared when it starts a batch). With <see cref="StopAt"/> passed, the batch ends.</summary>
    [Save.Made("set before each batch")] public volatile bool PictureWaits;
    private bool TimeIsUp() { if (StopAt == 0 || !PictureWaits || System.Diagnostics.Stopwatch.GetTimestamp() < StopAt) return false; ClockStops++; return true; }
    /// <summary>Hush: the list for the picture isn't made. Keep: what happened in the ticks before stays in the list, so that the picture misses nothing.</summary>
    private bool _hush, _keep;
}
