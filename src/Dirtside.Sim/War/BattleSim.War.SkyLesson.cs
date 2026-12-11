namespace Dirtside.Sim.Battle;

// v034-thatch (B05; E:/Dirtside-data/v034-prep/plan-v034-thatch.md "The Hive learns the sky guns"; GAME_BIBLE 8.49): the bugs learn our guns against the sky.
// - What teaches it: every Mourner a sky round kills (SkyHurt, called by v034-sky's SkyBurst) counts in HiveMind.RoundLost; lesson "round" (hive.json, after "sky", skyLost) is met by it.
//   A sky round that hurts a flight still linked to the Hive also tells the Hive where it came from (a Sky gun's crewman, a Thatch): a ring of 16 felt places (SkyFelt*), as FarStung.
// - What it knows (honest): once a second (FlightHive, both hands) the sky rings are rebuilt from the Sky guns the bugs have seen (HiveMind.Mind.Buildings, reach skyGun.mount.reach) and
//   the places sky rounds came from within mourner.feltAge seconds (reach thatch.mount.reach), each widened by mourner.gunMargin; at most 32, the nearest to the Hive kept.
// - Once "round" is known, every flight (the computer's and the person's) bends round them: SkyBend moves the goal of a flight on its way (out on a raid or a move, home, carrying) to the
//   edge of the nearest ring its straight way crosses, recomputed every tick, so the file flies an arc round the guns. Never in a bombing run or a glide, nor when the goal or the Mourner
//   is inside the ring. The computer's raids skip marks inside a ring (RaidPoint: no raid when nothing is outside), and its Mourners stop stoning inside one (Look).
// - The ground answer: a known Sky gun is worth hive.skyWorth more to the computer Hive's attacks once sky rounds have killed a Mourner (SkyWorth).
// - The bug player sees the rings whether or not "round" is known (CopySkyRings): knowing a gun is sight, going round it is the lesson.
// _skyRings is written only in FlightHive (one thread, between body ticks) and read in Wings (many threads): no race. Nothing is allocated per tick.
public sealed partial class BattleSim
{
    private const int SkyRingsMost = 32;
    /// <summary>The Hive's thought when a raid it sends bends round a sky ring.</summary>
    private const string RoundWhy = "Mourners fly round the sky guns";
    [Save.Made("rebuilt once a second from what the Hive knows")] private readonly float[] _skyRingX = new float[SkyRingsMost], _skyRingZ = new float[SkyRingsMost], _skyRingR = new float[SkyRingsMost];
    [Save.Made("rebuilt once a second from what the Hive knows")] private readonly bool[] _skyRingFelt = new bool[SkyRingsMost];
    [Save.Made("rebuilt once a second from what the Hive knows")] private int _skyRingN;

    /// <summary>A sky round reached a flyer (v034-sky's SkyBurst, one thread): a Mourner killed teaches "round"; one hurt while its flight is linked to the Hive tells it where the round came from.</summary>
    partial void SkyHurt(int flyer, int by, bool killed)
    {
        if (_w is null || (uint)flyer >= (uint)_b.Length) return; ref readonly var f = ref _b[flyer]; if (f.Side != Side.Bugs || f.Role != Role.Mourner) return;
        var m = _hive; if (killed) m.RoundLost++;
        if ((uint)by >= (uint)_b.Length || _b[by].Side != Side.Humans || (uint)f.Group >= (uint)_houses.Length) return; var h = _houses[f.Group];
        if (Wild(h) || (uint)h.I < (uint)m.Cut.Length && m.Cut[h.I] >= 0) return; // cut off from the Hive: nothing reaches it
        ref readonly var o = ref _b[by]; float x = o.X, z = o.Z; if (o.Riding && (uint)o.Carrier < (uint)_b.Length) { x = _b[o.Carrier].X; z = _b[o.Carrier].Z; }
        var near = MathF.Max(10, Mo.GunMargin); near *= near; var slot = -1;
        for (var k = 0; k < m.SkyFeltAt.Length; k++) if (m.SkyFeltAt[k] >= 0 && (m.SkyFeltX[k] - x) * (m.SkyFeltX[k] - x) + (m.SkyFeltZ[k] - z) * (m.SkyFeltZ[k] - z) < near) { slot = k; break; }
        if (slot < 0) { slot = (int)((uint)m.SkyFeltN % (uint)m.SkyFeltAt.Length); m.SkyFeltN++; }
        m.SkyFeltX[slot] = x; m.SkyFeltZ[slot] = z; m.SkyFeltAt[slot] = Math.Max(0, (int)_tick);
    }

    /// <summary>WorthOf a known Sky gun: worth hive.skyWorth more once sky rounds have killed one of its Mourners or it knows "round" (its ground attacks go for the guns that shut the sky).</summary>
    partial void SkyWorth(in HiveKnows k, ref float worth) { if (_hive.RoundLost > 0 || Knows(Lesson.Round)) worth += MathF.Max(0, _d.Hive.SkyWorth); }

    /// <summary>FlightHive (once a second, one thread, both hands): the sky rings from what the bugs know now.</summary>
    private void SkyRings()
    {
        var m = _hive; var mo = Mo; var n = 0; float hx = _w!.Hive.X, hz = _w.Hive.Z; var gun = _d.SkyGun.M.Reach + MathF.Max(0, mo.GunMargin); var felt = _d.Thatch.M.Reach + MathF.Max(0, mo.GunMargin);
        foreach (var k in m.Mind.Buildings)
        {
            if (k.Gone || (uint)k.Kind >= (uint)_d.Buildings.Length || _d.Buildings[k.Kind].Does != Purpose.SkyGun) continue; n = AddRing(n, k.X, k.Z, gun, false, hx, hz);
        }
        var age = (int)(MathF.Max(0, mo.FeltAge) * ISimView.TicksPerSecond);
        for (var k = 0; k < m.SkyFeltAt.Length; k++)
        {
            var at = m.SkyFeltAt[k]; if (at < 0 || _tick - at > age) continue; float x = m.SkyFeltX[k], z = m.SkyFeltZ[k]; var inside = false;
            for (var j = 0; j < n && !inside; j++) inside = !_skyRingFelt[j] && (x - _skyRingX[j]) * (x - _skyRingX[j]) + (z - _skyRingZ[j]) * (z - _skyRingZ[j]) < MathF.Max(10, mo.GunMargin) * MathF.Max(10, mo.GunMargin); // a Sky gun it knows there already
            if (!inside) n = AddRing(n, x, z, felt, true, hx, hz);
        }
        _skyRingN = n;
    }

    /// <summary>One ring more; full: it takes the place of the one farthest from the Hive, if it is nearer. The new count.</summary>
    private int AddRing(int n, float x, float z, float r, bool felt, float hx, float hz)
    {
        var at = n; if (n >= SkyRingsMost)
        {
            var far = -1f; at = -1; for (var j = 0; j < SkyRingsMost; j++) { var d = (_skyRingX[j] - hx) * (_skyRingX[j] - hx) + (_skyRingZ[j] - hz) * (_skyRingZ[j] - hz); if (d > far) { far = d; at = j; } }
            if (at < 0 || (x - hx) * (x - hx) + (z - hz) * (z - hz) >= far) return n;
        }
        _skyRingX[at] = x; _skyRingZ[at] = z; _skyRingR[at] = r; _skyRingFelt[at] = felt; return Math.Max(n, at + 1);
    }

    /// <summary>Inside a sky ring the bugs know (after "round": what the computer's raids and Mourners leave alone).</summary>
    private bool InSkyRing(float x, float z)
    {
        for (var j = 0; j < _skyRingN; j++) { float dx = x - _skyRingX[j], dz = z - _skyRingZ[j]; if (dx * dx + dz * dz < _skyRingR[j] * _skyRingR[j]) return true; } return false;
    }

    /// <summary>Once "round" is known, a flight on its way bends round the sky rings: of the rings its straight way from (x, z) to the goal passes through (neither the goal nor the Mourner
    /// inside it), the first along the way moves the goal to the ring's edge times mourner.bendOut, on the side the way passes (the left when it runs through the middle). Read-only,
    /// stateless: called every tick from the Mourner's own tick (many threads).</summary>
    private void SkyBend(float x, float z, ref float gx, ref float gz)
    {
        if (_skyRingN == 0 || !Knows(Lesson.Round)) return; float dx = gx - x, dz = gz - z, len2 = dx * dx + dz * dz; if (len2 < 1) return;
        var best = -1; var bt = float.MaxValue; float bpx = 0, bpz = 0;
        for (var j = 0; j < _skyRingN; j++)
        {
            float cx = _skyRingX[j], cz = _skyRingZ[j], r2 = _skyRingR[j] * _skyRingR[j];
            if ((x - cx) * (x - cx) + (z - cz) * (z - cz) < r2 || (gx - cx) * (gx - cx) + (gz - cz) * (gz - cz) < r2) continue;
            var t = ((cx - x) * dx + (cz - z) * dz) / len2; if (t <= 0 || t >= 1 || t >= bt) continue; float px = x + dx * t, pz = z + dz * t;
            if ((px - cx) * (px - cx) + (pz - cz) * (pz - cz) >= r2) continue; bt = t; best = j; bpx = px; bpz = pz;
        }
        if (best < 0) return; float ox = bpx - _skyRingX[best], oz = bpz - _skyRingZ[best], ol = MathF.Sqrt(ox * ox + oz * oz);
        if (ol < 0.5f) { var len = MathF.Sqrt(len2); ox = -dz / len; oz = dx / len; ol = 1; }
        var out_ = _skyRingR[best] * MathF.Max(1, Mo.BendOut); gx = _skyRingX[best] + ox / ol * out_; gz = _skyRingZ[best] + oz / ol * out_;
    }

    /// <summary>The straight way from (x, z) to (gx, gz) crosses a sky ring the bugs know.</summary>
    private bool SkyCrossed(float x, float z, float gx, float gz) { float bx = gx, bz = gz; var k = Knows(Lesson.Round); if (!k) return false; SkyBend(x, z, ref bx, ref bz); return bx != gx || bz != gz; }

    /// <summary>The sky rings the bug side knows (IBugWar; the bug player's eyes: drawn as dashed sky rings while a flight is in hand). At most 32.</summary>
    public int CopySkyRings(Span<SkyRingNow> into)
    {
        if (_w is null) return 0; var n = Math.Min(_skyRingN, into.Length); for (var j = 0; j < n; j++) into[j] = new SkyRingNow(_skyRingX[j], _skyRingZ[j], _skyRingR[j], _skyRingFelt[j]); return n;
    }
}
