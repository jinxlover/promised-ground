using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.3, v033-pit (H06; E:/Dirtside-data/v033-prep/plan-v033-pit.md, the contract's hooks in Battle/BattleSim.V033.cs): the Lych, our men's Pit bug. It lies under worn ground.
// - Grown at the Hive once it knows "pits" (a nest is born with hive household.lychs of them; the computer Hive grows more into resting nests, paid as the bug player's). A Lych is no
//   fighter of its nest: with no job it sits by its nest's burrow mouth and fights only men within lych.defend.
// - Sent (PlaceLychs, once every lych.every s through the Hive's seat): to a 256 m square where its own bodies saw our men or wheels lych.seenUses separate times (each after 30 s unseen,
//   each within lych.seenWithin s of the one before, the last within lych.seenWithin s; Knowledge.Uses, counted in Spotted: what reached the Hive's copy only). There it reads the ground (PickSpot): bare and pressed earth, our roads, the stops our vehicles came back to
//   (felt in the ground, HiveMind.Stood*). Never in or by a trench, by a building of ours, in water, or near another Lych's spot. The bug player places one by a click (OrderKind.Pit).
// - It walks (slow) to a point out of the reach the Hive believes we have (or a lone bug hole), digs in (Act.Burrow) and goes the rest under ground at lych.speed. While it digs and
//   travels our squads and listening posts feel it as they feel a tunnel (the tremor mark, the tunnel numbers). Settled, after lych.settle s a faint ring of cracked earth shows where
//   our side looks (CopyCracks: in the world only, never on the map, no word, no sound).
// - It strikes once (LychTriggers, every 4 ticks): it lets riflemen pass and opens under the first worth taking (lych.takes, anyone carrying, a runner) or anyone after lych.patience;
//   or under a vehicle of ours over its lid (the track or wheel set over it broken, one blow through the side). A man is held in a pit move (kills.json victim "pit") until its kill
//   beat: two mates haul him out (Pullers, Hauls, PitPulled), or the Lych is killed or hurt into letting go; else he is pulled under at the move's end (TakenUnder: gone, carried home).
// - Spent: slow for lych.spent s, walking home; used again later. A burst over its lid reaches it at lych.underShare, a fire on it burns it; hurt, it is flushed out spent.
// One thread for everything that decides (StepLychs, in StepHive), each Lych's own tick writes only itself. Fixed arrays, sized lazily for an old save; nothing allocated per tick.
public sealed partial class BattleSim
{
    /// <summary>Per body: 1 + the Lych entry (HiveMind.Lychs) this body is, 0 none. Written on the one thread; read by the body's own tick.</summary>
    private int[] _lychAt = [];
    /// <summary>Per Lych entry: 1 + the way map it walks by (0 none).</summary>
    private readonly int[] _lychWay = new int[HiveMind.LychsMost];
    /// <summary>Per body: 1 + the man of ours he runs to haul out of a pit (0 none). Given again every quarter second by <see cref="Pullers"/>.</summary>
    [Save.Made("given again every quarter second by Pullers")] private int[] _hauler = [];
    /// <summary>The pulls under way: the man in the pit (-1 none), up to <see cref="PullBy"/> mates hauling him (-1 none), and seconds of hauling done.</summary>
    private const int PullsMost = 32, PullBy = 4;
    private readonly int[] _pullMan = MinusOnes(PullsMost), _pullHelp = MinusOnes(PullsMost * PullBy); private readonly float[] _pullDone = new float[PullsMost];
    /// <summary>lych.takes as bits by Role, made once from the data.</summary>
    [Save.Made("made again from the data when it changes")] private ulong _lychTakes; [Save.Made("made again from the data when it changes")] private object? _lychTakesFor;
    /// <summary>Our buildings near a spot being read (PickSpot): their middles and reach. Scratch, filled and read within one call.</summary>
    [Save.Made("scratch within one PickSpot")] private readonly float[] _nearX = new float[96], _nearZ = new float[96], _nearR = new float[96];
    [Save.Made("scratch within one PickSpot")] private readonly int[] _stoodNear = new int[64];

    private static int[] MinusOnes(int n) { var a = new int[n]; Array.Fill(a, -1); return a; }

    // ---- Small reads.

    /// <summary>The Lych entry a body is (-1 none). Any thread.</summary>
    private int LychOf(int i) => (uint)i < (uint)_lychAt.Length ? _lychAt[i] - 1 : -1;
    /// <summary>The entry's body is still the Lych it was sent with, alive.</summary>
    private bool LychLives(in Lych e) => (uint)e.Body < (uint)_b.Length && _b[e.Body].Id == e.BodyId && _b[e.Body].Act != Act.Dead && _b[e.Body].Role == Role.Lych;
    private void SizeLychs()
    {
        if (_lychAt.Length != _b.Length) Array.Resize(ref _lychAt, _b.Length); if (_hauler.Length != _b.Length) Array.Resize(ref _hauler, _b.Length);
        var saw = _hive.Saw; var mind = _hive.Mind; if (saw.Uses.Length != saw.At.Length) saw.Uses = new ushort[saw.At.Length]; if (mind.Uses.Length != mind.At.Length) mind.Uses = new ushort[mind.At.Length]; // an old save: counted from now
    }
    private int LychsOut() { var n = 0; foreach (ref readonly var e in _hive.Lychs.AsSpan()) if (e.State != Lych.Free) n++; return n; }
    private static int LyTicks(float s) => (int)MathF.Round(MathF.Max(0, s) * ISimView.TicksPerSecond);

    /// <summary>A Lych with no job: of a nest of the Hive, able, on no errand and with no entry.</summary>
    private bool FreeLych(int i) { ref readonly var b = ref _b[i]; return b.Role == Role.Lych && b.Able && !b.Riding && b.Move == 0 && b.Climb <= 0 && Errand(i) == ErrandNone && LychOf(i) < 0; }

    /// <summary>One worth taking: a labourer, anyone carrying goods, ammunition or a man, a runner, or a role in lych.takes.</summary>
    private bool Worth(in Body v)
    {
        if (!ReferenceEquals(_lychTakesFor, Ly)) { _lychTakesFor = Ly; ulong bits = 0; foreach (var name in Ly.Takes ?? []) if (Enum.TryParse<Role>(name, true, out var r) && (int)r < 64) bits |= 1UL << (int)r; _lychTakes = bits; }
        return v.Load != 0 || v.Carries >= 0 || v.Job is BodyJob.Runner or BodyJob.Carrying or BodyJob.CarryingCrate or BodyJob.FetchingCrate || (int)v.Role < 64 && (_lychTakes & 1UL << (int)v.Role) != 0;
    }

    // ---- Every tick (StepHive, one thread).

    partial void StepLychs()
    {
        if (_w is null || LychKind < 0 || _hive.PlaceOf.Length == 0) return; SizeLychs();
        if (_tick % 4 == 1) LychTriggers();
        if (_tick % 5 == 2) Pullers();
        if (_tick % ISimView.TicksPerSecond == 13) { LychSecond(); Stood(); }
        var every = Math.Max(1, LyTicks(Ly.Every)); if (_tick % every == 17) { PlaceLychs(); GrowLychs(); }
    }

    // ---- Once a second: each Lych with a job.

    private void LychSecond()
    {
        var m = _hive; var ly = Ly;
        for (var k = 0; k < m.Lychs.Length; k++)
        {
            ref var e = ref m.Lychs[k]; if (e.State == Lych.Free) continue;
            if (!LychLives(e)) { if ((uint)e.Body < (uint)_lychAt.Length && _lychAt[e.Body] == k + 1) _lychAt[e.Body] = 0; if (e.State is Lych.Under or Lych.Waiting) Think("A Lych died under its lid", e.X, e.Z); e = default; continue; }
            ref var b = ref _b[e.Body]; var i = e.Body; _lychAt[i] = k + 1;
            switch (e.State)
            {
                case Lych.Going:
                {
                    if (!b.Able && !b.Gone) { EndLych(k, ref e); break; }
                    float dx = b.X - e.FromX, dz = b.Z - e.FromZ; var close = dx * dx + dz * dz < ly.Arrive * ly.Arrive; var long_ = (_tick - e.Since) * Dt > ly.WalkMost;
                    if (!close && !long_) { if (_tick % (5 * ISimView.TicksPerSecond) == 13 || _lychWay[k] == 0) _lychWay[k] = 1 + _w!.Ways.Ask(e.FromX, e.FromZ, _tick, b.X, b.Z); break; }
                    if (!close) { e.FromX = b.X; e.FromZ = b.Z; } // it never got there: it digs in where it stands
                    DigIn(ref e, ref b); break;
                }
                case Lych.Digging:
                    if (b.Act != Act.Burrow) { b.Climb = MathF.Max(0.2f, ly.BurrowTime); Do(ref b, Act.Burrow); }
                    if (b.Climb <= 0) GoesUnder(k, ref e, ref b); break;
                case Lych.Under: Travels(k, ref e, ref b); break;
                case Lych.Waiting: Waits(k, ref e, ref b); break;
                case Lych.Striking: if (b.Move == 0 && !b.Gone) Spends(k, ref e, ref b, "The Lych crawls out of its pit, spent"); break;
                case Lych.Spent:
                {
                    if (b.Gone) break; var h = _houses[b.Group]; float dx = b.X - h.HomeX, dz = b.Z - h.HomeZ; var tired = e.Struck >= 0 && (_tick - e.Struck) * Dt < ly.Spent;
                    if (_lychWay[k] == 0 || _tick % (5 * ISimView.TicksPerSecond) == 13) _lychWay[k] = 1 + _w!.Ways.Ask(h.HomeX, h.HomeZ, _tick, b.X, b.Z);
                    if (dx * dx + dz * dz < ly.HomeAt * ly.HomeAt && !tired) { _errand[i] = ErrandNone; _task[i].Duty = Duty.Rest; _lychAt[i] = 0; _lychWay[k] = 0; e = default; }
                    break;
                }
            }
        }
    }

    /// <summary>At its dig-in point: it digs in (Act.Burrow for lych.burrowTime s); a small heap of dug earth where it went down, unless it went in by a lone bug hole.</summary>
    private void DigIn(ref Lych e, ref Body b)
    {
        b.VX = b.VZ = 0; b.Yaw = b.AimYaw = MathF.Atan2(e.X - b.X, e.Z - b.Z); b.Climb = MathF.Max(0.2f, Ly.BurrowTime); Do(ref b, Act.Burrow); e.State = Lych.Digging; e.Since = _tick; e.FromX = b.X; e.FromZ = b.Z;
        var hole = false; foreach (var s in _w!.Buildings) if (s.Side == Side.Bugs && s.Stands && KindOf(s).Does == Purpose.BugHole && (s.X - b.X) * (s.X - b.X) + (s.Z - b.Z) * (s.Z - b.Z) < Ly.HoleAt * Ly.HoleAt) { hole = true; break; }
        if (!hole) { GroundCrater(b.X, b.Z, 0.9f, Side.Bugs); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, b.X, b.Z, 0, default, 0.9f)); }
        _h.Add(new Happening(HappeningKind.Burrowed, 0, b.Id, -1, 0, b.X, b.Z, 0, default, 1.2f));
    }

    /// <summary>It is under: gone from the ground, its head travelling to its spot.</summary>
    private void GoesUnder(int k, ref Lych e, ref Body b)
    {
        var i = e.Body; if (b.Carries >= 0) Put(i); b.Load = 0; b.Many = 0; b.InTrench = false; b.Threat = -1; b.Target = -1; b.VX = b.VZ = 0; b.Gone = true; b.Under = -1; b.Climb = 0;
        _errand[i] = ErrandLychBelow; e.State = Lych.Under; e.Since = _tick; e.HeadX = b.X; e.HeadZ = b.Z; e.Felt = false;
        Think($"A Lych burrows: {MathF.Sqrt((e.X - e.HeadX) * (e.X - e.HeadX) + (e.Z - e.HeadZ) * (e.Z - e.HeadZ)):F0} m under ground to its spot", e.HeadX, e.HeadZ);
    }

    /// <summary>A second under ground: the head moves lych.speed metres toward its spot (or back to where it went down, going home). Felt as a tunnel is.</summary>
    private void Travels(int k, ref Lych e, ref Body b)
    {
        var home = e.Due == 1; float tx = home ? e.FromX : e.X, tz = home ? e.FromZ : e.Z, dx = tx - e.HeadX, dz = tz - e.HeadZ, d = MathF.Sqrt(dx * dx + dz * dz), go = MathF.Min(d, MathF.Max(0.05f, Ly.Speed));
        if (d > 0) { e.HeadX += dx / d * go; e.HeadZ += dz / d * go; } b.X = e.HeadX; b.Z = e.HeadZ; FeelLych(ref e);
        if (d - go > 0.3f) return;
        if (home) { Spends(k, ref e, ref b, "The Lych gives up its wait and comes up to walk home", tired: false); return; }
        e.State = Lych.Waiting; e.Since = _tick; e.Due = 0; Think("A Lych lies in wait under a way their men use", e.X, e.Z);
    }

    /// <summary>A second lying in wait: still felt a while after it stops; moves on when its wait is long, when one of our buildings or a trench is now over it; burns under a fire.</summary>
    private void Waits(int k, ref Lych e, ref Body b)
    {
        var ly = Ly; if ((_tick - e.Since) * Dt < ly.MarkLinger) FeelLych(ref e); else e.Felt = false;
        if (LidBurns(k, ref e, ref b)) return;
        var spoilt = !GroundFree(e.X, e.Z, 0.5f);
        if (!spoilt && (_tick - e.Since) * Dt < ly.Wait) return;
        if (PickSpot(e.X, e.Z, e.Body, out var sx, out var sz, away: MathF.Max(0, ly.MoveOn)) && (sx - e.FromX) * (sx - e.FromX) + (sz - e.FromZ) * (sz - e.FromZ) < ly.UnderMost * ly.UnderMost)
        { e.HeadX = e.X; e.HeadZ = e.Z; e.X = sx; e.Z = sz; e.State = Lych.Under; e.Since = _tick; Think(spoilt ? "Something of theirs stands over the Lych now: it moves on under ground" : "The Lych has waited long: it moves on under ground", sx, sz); return; }
        e.HeadX = e.X; e.HeadZ = e.Z; e.Due = 1; e.State = Lych.Under; e.Since = _tick; // back the way it came, under ground, then home
    }

    /// <summary>A fire of ours on its lid: lych.fireHurt a second. Killed: it dies there. Hurt: flushed out, spent. True: it is no longer waiting.</summary>
    private bool LidBurns(int k, ref Lych e, ref Body b)
    {
        var hurt = 0f; var r = _d.Kinds[b.Kind].Radius; for (var c = 0; c < _fireN; c++) { ref readonly var f = ref _fires[c]; var ours = f.All || (uint)f.By < (uint)_b.Length && _b[f.By].Side == Side.Humans; if (!ours) continue; float dx = f.X - e.X, dz = f.Z - e.Z, reach = f.R + r * 0.6f; if (dx * dx + dz * dz < reach * reach) { hurt = Ly.FireHurt; break; } }
        if (hurt <= 0) return false; b.Hp -= hurt; b.Hurt = 1;
        if (b.Hp <= 0) { DiesUnder(ref e, ref b, "A fire on its lid burnt the Lych under it"); return true; }
        if (b.Hp < b.Full * Ly.FireFlush) { Spends(k, ref e, ref b, "Fire on its lid drives the Lych out"); return true; }
        return false;
    }

    /// <summary>Killed under its lid: it dies there and is never fetched.</summary>
    private void DiesUnder(ref Lych e, ref Body b)
    {
        var i = e.Body; b.X = e.State == Lych.Waiting ? e.X : e.HeadX; b.Z = e.State == Lych.Waiting ? e.Z : e.HeadZ; Kill(i, default, 0, 0); b.Gone = true; Undead(i); _errand[i] = ErrandNone; if ((uint)i < (uint)_lychAt.Length) _lychAt[i] = 0; e = default;
    }
    private void DiesUnder(ref Lych e, ref Body b, string why) { var (x, z) = (e.X, e.Z); DiesUnder(ref e, ref b); Think(why, x, z); }

    /// <summary>Out of the ground (if under it) and spent: it walks home, slow for lych.spent s after a strike (tired: false, at its own pace).</summary>
    private void Spends(int k, ref Lych e, ref Body b, string why, bool tired = true)
    {
        var i = e.Body; float x = b.Gone ? e.State == Lych.Under ? e.HeadX : e.X : b.X, z = b.Gone ? e.State == Lych.Under ? e.HeadZ : e.Z : b.Z;
        if (b.Gone) { var h = _houses[b.Group]; ComesOutAt(ref b, x, z, MathF.Atan2(h.HomeX - x, h.HomeZ - z)); _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, x, z, 0, new Vector3(0, 1, 0), 1.6f)); _h.Add(new Happening(HappeningKind.Burrowed, 0, b.Id, -1, 1, x, z, 0, default, 1.2f)); }
        _errand[i] = ErrandLychSpent; _task[i] = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 }; e.State = Lych.Spent; e.Since = _tick; e.Felt = false; if (!tired) e.Struck = -1; else if (e.Struck < 0) e.Struck = _tick; _lychWay[k] = 0; Think(why, x, z);
    }

    /// <summary>The entry ends, the Lych is its nest's again where it stands.</summary>
    private void EndLych(int k, ref Lych e)
    {
        var i = e.Body; if ((uint)i < (uint)_b.Length && _b[i].Id == e.BodyId) { ref var b = ref _b[i]; if (Errand(i) is ErrandLychGo or ErrandLychBelow or ErrandLychSpent) _errand[i] = ErrandNone; if (b.Act == Act.Burrow) Do(ref b, Act.Idle); if (b.Gone && b.Act != Act.Dead) ComesOutAt(ref b, e.HeadX, e.HeadZ, b.Yaw); if ((uint)i < (uint)_lychAt.Length) _lychAt[i] = 0; }
        _lychWay[k] = 0; e = default;
    }

    /// <summary>FeelTunnel's rule (BattleSim.War.Sight.cs) for a Lych digging or travelling: our squads within tunnel.tremor, our listening posts within tunnel.postHears; a mark put again
    /// every 5 s (2 s for a post), blurred by tunnel.tremorBlur (tunnel.postBlur). No word and no stop of fast time: the mark is all.</summary>
    private void FeelLych(ref Lych e)
    {
        var w = _w!; var td = Td; var near = td.Tremor * td.Tremor; var hears = td.PostHears * td.PostHears; bool felt = false, post = false; float x = e.HeadX, z = e.HeadZ;
        for (var k = 0; k < _squads.Length && !felt; k++) { var q = _squads[k]; if (q.Used > 0 && q.Able > 0 && (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z) < near) felt = true; }
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands) continue; var d = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (KindOf(s).Does == Purpose.Post && d < hears) { felt = post = true; break; } if (d < near) felt = true;
        }
        if (!felt) { e.Felt = false; return; }
        var every = (post ? 2 : 5) * ISimView.TicksPerSecond; if (!e.Felt || e.Post != post || _tick - e.MarkAt >= every)
        {
            var blur = post ? td.PostBlur : td.TremorBlur; float a = _dice.Range(0, MathF.Tau), r = blur * MathF.Sqrt(_dice.Unit()); e.MarkX = x + r * MathF.Sin(a); e.MarkZ = z + r * MathF.Cos(a); e.MarkR = MathF.Max(2, blur); e.MarkAt = _tick;
        }
        e.Felt = true; e.Post = post;
    }

    // ---- Every 4 ticks: who opens the lid.

    private void LychTriggers()
    {
        var m = _hive; var ly = Ly; var half = _g.Half; var reach = MathF.Max(0.3f, ly.Trigger);
        for (var k = 0; k < m.Lychs.Length; k++)
        {
            ref var e = ref m.Lychs[k]; if (e.State != Lych.Waiting || !LychLives(e)) continue; var anyone = (_tick - e.Since) * Dt >= ly.Patience; int man = -1, vehicle = -1; var best = float.MaxValue;
            int x0 = HashAxis(e.X - reach - 6, half), x1 = HashAxis(e.X + reach + 6, half), z0 = HashAxis(e.Z - reach - 6, half), z1 = HashAxis(e.Z + reach + 6, half);
            for (var cz = z0; cz <= z1; cz++)
                for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var n = from; n < to; n++)
                {
                    ref readonly var near = ref _hashAt[n]; if (near.Side != Side.Humans || near.Inside) continue; var j = near.I;
                    if (IsVehicle(j)) { if (vehicle < 0 && _b[j].Able && _vbox[j - FirstTruck].Live && BoxGap(j, e.X, e.Z) < 0.3f) vehicle = j; continue; }
                    if (near.Down || near.InTrench) continue; float dx = near.X - e.X, dz = near.Z - e.Z, d = dx * dx + dz * dz; if (d > reach * reach || d >= best) continue;
                    ref readonly var v = ref _b[j]; if (!Takeable(v) || v.Act == Act.Dead || v.Move != 0 || v.KnockUntil != 0 || !anyone && !Worth(v)) continue; best = d; man = j;
                } }
            if (man >= 0) StrikeMan(k, ref e, man); else if (vehicle >= 0) StrikeVehicle(k, ref e, vehicle);
        }
    }

    /// <summary>The earth gives way: the pit opens (a crater, dust, the heave breaking open).</summary>
    private void OpenPit(float x, float z)
    {
        var r = MathF.Max(0.5f, Ly.Pit); GroundCrater(x, z, r, Side.Bugs); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, r));
        _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, x, z, 0, new Vector3(0, 1, 0), r)); // From up: it breaks open now
    }

    /// <summary>Up out of its lid at its spot, facing (fx, fz).</summary>
    private void LidUp(ref Lych e, ref Body b, float fx, float fz)
    {
        b.Gone = false; b.Under = 0; b.X = b.LastX = e.X; b.Z = b.LastZ = e.Z; b.VX = b.VZ = 0; b.Yaw = b.AimYaw = MathF.Atan2(fx - e.X, fz - e.Z); b.Climb = 0; b.SinceMoved = b.Held = 0; b.Threat = -1; Do(ref b, Act.Idle);
        _h.Add(new Happening(HappeningKind.Burrowed, 0, b.Id, -1, 1, e.X, e.Z, 0, default, 1.2f)); e.Struck = _tick; e.Felt = false;
    }

    /// <summary>It opens under a man: the pit, the lid up, the rakes take him (a pit move: held alive until its kill beat). The table full or him no longer takeable: knocked, and it is spent.</summary>
    private void StrikeMan(int k, ref Lych e, int man)
    {
        var lych = e.Body; ref var b = ref _b[lych]; ref var v = ref _b[man]; float vx = v.X, vz = v.Z; OpenPit(e.X, e.Z); LidUp(ref e, ref b, vx, vz); e.State = Lych.Striking; e.Since = _tick;
        var g = _grabBy; var cls = _grabClass; _grabBy = lych; _grabClass = LychGrab; var took = Grab(man, false, true); _grabBy = g; _grabClass = cls;
        var seen = _w!.Sight.Watched(e.X, e.Z); if (seen) Used(Lesson.Pits, "", e.X, e.Z);
        if (took == 0) { Knock(man, b, Ly.MissSpeed, Ly.MissUp); Spends(k, ref e, ref b, "The Lych opens under a man of theirs but cannot hold him"); return; }
        Think(_b[man].Role is Role.Hand ? "The Lych opens under one of their labourers and takes him" : "The Lych opens under a man of theirs and takes him", e.X, e.Z);
    }

    /// <summary>It opens under a vehicle of ours: the track or wheel set over its lid is broken, one blow through the side plate, and it comes up beside the hull, spent.</summary>
    private void StrikeVehicle(int k, ref Lych e, int vehicle)
    {
        var lych = e.Body; ref var b = ref _b[lych]; ref var v = ref _b[vehicle]; OpenPit(e.X, e.Z); Layouts(); var t = vehicle - FirstTruck; ref var a = ref ArmourNow(t);
        if (a.Layout >= 0 && a.Layout < _layouts.Length)
        {
            var l = _layouts[a.Layout]; float hx = MathF.Sin(v.Yaw), hz = MathF.Cos(v.Yaw), ox = e.X - v.X, oz = e.Z - v.Z, f = ox * hx + oz * hz, r = -ox * hz + oz * hx; var part = -1; var pd = float.MaxValue;
            for (var p = 0; p < l.N; p++)
            {
                if (l.Does[p] is not (DoesTracks or DoesWheels)) continue; var mr = (l.R0[p] + l.R1[p]) * 0.5f; if (mr * r < 0 && MathF.Abs(r) > 0.3f) continue; // the side over the lid
                var df = f < l.F0[p] ? l.F0[p] - f : f > l.F1[p] ? f - l.F1[p] : 0; var dr = r < l.R0[p] ? l.R0[p] - r : r > l.R1[p] ? r - l.R1[p] : 0; var d = df * df + dr * dr; if (d < pd) { pd = d; part = p; }
            }
            if (part >= 0) PartHurt(t, ref a, l, part, MathF.Max(0, Ly.TrackHarm), new Vector3(0, 1, 0), HitBlow, 0);
        }
        float sx = e.X - v.X, sz = e.Z - v.Z; var sl = MathF.Max(0.1f, MathF.Sqrt(sx * sx + sz * sz)); var out_ = MathF.Max(_vbox[t].HW, _vbox[t].HL) + _d.Kinds[b.Kind].Radius + 0.6f;
        var (ux, uz) = FreeSpot(v.X + sx / sl * out_, v.Z + sz / sl * out_); e.X = ux; e.Z = uz; LidUp(ref e, ref b, v.X, v.Z);
        if (_b[vehicle].Able) ArmourBlow(lych, vehicle, _d.Kinds[b.Kind].Strike * MathF.Max(0, Ly.VehicleBlow), 0);
        if (_w!.Sight.Watched(e.X, e.Z)) Used(Lesson.Pits, "", e.X, e.Z);
        Spends(k, ref e, ref b, "The Lych opens under one of their vehicles: its tracks are broken");
    }

    // ---- The rescue: two mates haul him out (TACTICS D1).

    /// <summary>Every quarter second: for each man held in a pit move still in its window, up to lych.pullers free mates of ours within lych.pullReach (his own squad first) are given
    /// him; men no longer needed are let go. One thread.</summary>
    private void Pullers()
    {
        var ly = Ly; var moves = Moves;
        for (var p = 0; p < PullsMost; p++) // pulls that ended
        {
            var man = _pullMan[p]; if (man < 0) continue; var live = false;
            for (var n = 0; n < _killingN; n++) { ref readonly var kn = ref _killing[n]; if (kn.Man == man && (uint)kn.Move < (uint)moves.Length && moves[kn.Move].Victim == "pit" && (kn.Beats & 9) == 0) { live = true; break; } }
            if (!live) EndPull(p);
        }
        for (var n = 0; n < _killingN; n++)
        {
            ref readonly var kn = ref _killing[n]; if ((uint)kn.Move >= (uint)moves.Length || moves[kn.Move].Victim != "pit" || (kn.Beats & 9) != 0) continue;
            var man = kn.Man; var p = Array.IndexOf(_pullMan, man); if (p < 0) { p = Array.IndexOf(_pullMan, -1); if (p < 0) continue; _pullMan[p] = man; _pullDone[p] = 0; for (var s = 0; s < PullBy; s++) _pullHelp[p * PullBy + s] = -1; }
            var want = Math.Clamp(ly.Pullers, 0, PullBy); ref readonly var v = ref _b[man]; var reach = MathF.Max(0, ly.PullReach);
            for (var s = 0; s < PullBy; s++) { var j = _pullHelp[p * PullBy + s]; if (j < 0) continue; if (s >= want || !CanHaul(j, man, reach)) { Unhaul(j); _pullHelp[p * PullBy + s] = -1; } else _hauler[j] = man + 1; } // kept: given again (after a load too)
            for (var s = 0; s < want; s++)
            {
                if (_pullHelp[p * PullBy + s] >= 0) continue; var j = NearestHauler(man, v.X, v.Z, reach, true); if (j < 0) j = NearestHauler(man, v.X, v.Z, reach, false); if (j < 0) break;
                _pullHelp[p * PullBy + s] = j; _hauler[j] = man + 1;
            }
        }
    }
    private void EndPull(int p) { for (var s = 0; s < PullBy; s++) { var j = _pullHelp[p * PullBy + s]; if (j >= 0) Unhaul(j); _pullHelp[p * PullBy + s] = -1; } _pullMan[p] = -1; _pullDone[p] = 0; }
    private void Unhaul(int j) { if ((uint)j >= (uint)_hauler.Length) return; _hauler[j] = 0; ref var b = ref _b[j]; if (b.Job == BodyJob.Rescuing) b.Job = BodyJob.None; if (b.Act == Act.Haul) Do(ref b, Act.Idle); }

    /// <summary>A man of ours free to haul this one out: not the man the player steers, able, on foot, not broken, not held or knocked, carrying nothing, not a driver or a gun's crew, within reach, not hauling another.</summary>
    private bool CanHaul(int j, int man, float reach)
    {
        if (j == man || j == _steerI || (uint)j >= (uint)_b.Length || IsVehicle(j)) return false; /* the man the player steers is his own */ ref readonly var b = ref _b[j]; ref readonly var v = ref _b[man];
        if (b.Side != Side.Humans || !b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Where is 3 or 4 || b.Where == WhereIs.Room || b.Move != 0 || b.KnockUntil != 0 || b.Killer != 0 || b.Carries >= 0 || b.Load != 0 || b.Air > 0) return false;
        if (b.Role is Role.Driver or Role.Crew || b.Job == BodyJob.CarryingCrate) return false; var h = (uint)j < (uint)_hauler.Length ? _hauler[j] - 1 : -1; if (h >= 0 && h != man) return false;
        float dx = b.X - v.X, dz = b.Z - v.Z; return dx * dx + dz * dz <= reach * reach;
    }

    /// <summary>The nearest man free to haul (of his own squad only, or anyone of ours). -1 none.</summary>
    private int NearestHauler(int man, float x, float z, float reach, bool own)
    {
        var half = _g.Half; var best = -1; var bd = float.MaxValue; var group = _b[man].Group; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half), z0 = HashAxis(z - reach, half), z1 = HashAxis(z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var n = from; n < to; n++)
            {
                ref readonly var near = ref _hashAt[n]; if (near.Side != Side.Humans || near.Down || near.Inside) continue; var j = near.I; if (own && _b[j].Group != group) continue; if ((uint)j < (uint)_hauler.Length && _hauler[j] != 0) continue;
                float dx = near.X - x, dz = near.Z - z, d = dx * dx + dz * dz; if (d < bd && CanHaul(j, man, reach)) { bd = d; best = j; }
            } }
        return best;
    }

    /// <summary>Where hauler j stands at the rim: lych.pullAt from the man, away from the Lych, a little to one side by his place among the haulers.</summary>
    private bool RimFor(int j, int man, out float rx, out float rz)
    {
        rx = rz = 0; ref readonly var v = ref _b[man]; var bug = v.Killer - 1; if ((uint)bug >= (uint)_b.Length) return false; ref readonly var a = ref _b[bug];
        float dx = v.X - a.X, dz = v.Z - a.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 0.05f) { dx = MathF.Sin(a.Yaw); dz = MathF.Cos(a.Yaw); d = 1; } dx /= d; dz /= d;
        var side = (j & 1) == 0 ? 0.55f : -0.55f; float c = MathF.Cos(side), s = MathF.Sin(side), wx = dx * c - dz * s, wz = dx * s + dz * c; var at = MathF.Max(0.5f, Ly.PullAt);
        rx = v.X + wx * at; rz = v.Z + wz * at; return true;
    }

    partial void Hauls(int i, ref Body b, Squad q, ref bool took)
    {
        if ((uint)i >= (uint)_hauler.Length) return; var man = _hauler[i] - 1; if (man < 0) return; ref readonly var v = ref _b[man];
        if (v.Killer == 0 || v.Move == 0 || v.Act == Act.Dead && v.Killer == 0 || !RimFor(i, man, out var rx, out var rz)) return; // the pull ended: Pullers lets him go
        b.Job = BodyJob.Rescuing; b.Target = -1; b.Up = false;
        if (GoTo(i, ref b, rx, rz, -1, _d.Kinds[b.Kind].Run * b.Pace, 0.45f)) { Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = MathF.Atan2(v.X - b.X, v.Z - b.Z); Do(ref b, Act.Haul); }
        else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run);
        took = true;
    }

    partial void PitPulled(int n, ref bool free)
    {
        ref readonly var kn = ref _killing[n]; var p = Array.IndexOf(_pullMan, kn.Man); if (p < 0) return; ref readonly var v = ref _b[kn.Man]; var near = MathF.Max(0.5f, Ly.PullAt) + 0.6f; var hauling = 0;
        for (var s = 0; s < PullBy; s++) { var j = _pullHelp[p * PullBy + s]; if (j < 0) continue; ref readonly var h = ref _b[j]; if (h.Act == Act.Haul && h.Able && (h.X - v.X) * (h.X - v.X) + (h.Z - v.Z) * (h.Z - v.Z) <= near * near) hauling++; }
        if (hauling == 0) return; _pullDone[p] += Dt * (hauling >= 2 ? 1 : 1 / MathF.Max(1, Ly.PullAlone));
        if (_pullDone[p] < MathF.Max(0.05f, Ly.PullTime)) return; free = true; Think("Two of their men haul a man out of a Lych's pit", v.X, v.Z); EndPull(p);
    }

    partial void PitReleased(int man, BattleData.KillMove mv)
    {
        if (mv.Victim != "pit") return; ref var v = ref _b[man]; if (v.Act == Act.Dead || v.Gone) return; KillTables(); if (_knockedN >= _knocked.Length) return;
        var bug = -1; for (var n = 0; n < _killingN; n++) if (_killing[n].Man == man) { bug = _killing[n].Bug; break; }
        if ((uint)bug < (uint)_b.Length) { ref readonly var a = ref _b[bug]; float dx = v.X - a.X, dz = v.Z - a.Z, d = MathF.Max(0.05f, MathF.Sqrt(dx * dx + dz * dz)); var rim = MathF.Max(0.6f, Ly.Pit * 0.95f); var edge = _g.Half - 2; v.X = Math.Clamp(a.X + dx / d * rim, -edge, edge); v.Z = Math.Clamp(a.Z + dz / d * rim, -edge, edge); v.Yaw = v.AimYaw = MathF.Atan2(dx, dz); }
        v.Move = (byte)Math.Min(255, KnockBase + 7); v.MoveAt = _tick; v.KnockUntil = _tick + Math.Max(1, LyTicks(Ly.OutTime)); v.VX = v.VZ = 0; // he climbs out (knock way 7, the clip pit_out), and lies wounded at the rim
        for (var n = 0; n < _knockedN; n++) if (_knocked[n] == man) return; _knockLie[_knockedN] = 0; _knocked[_knockedN++] = man;
    }

    partial void TakenUnder(int bug, int man)
    {
        if ((uint)man >= (uint)_b.Length || (uint)bug >= (uint)_b.Length) return; ref var v = ref _b[man]; if (v.Act != Act.Dead || v.Gone || _w is null) return;
        v.Gone = true; v.Marked = false; v.Carrier = -1; if (_hive.PlaceOf.Length > 0) BroughtHome(bug, man); // pulled under: nothing is left lying there; his body goes home through the ground
        Think("The Lych pulls a man of theirs under: his body goes home through the ground", v.X, v.Z);
    }

    // ---- A burst over its lid.

    partial void BlastUnder(in BurstAt u, float r)
    {
        var m = _hive; if (m.PlaceOf.Length == 0) return; var share = Math.Clamp(Ly.UnderShare, 0, 1); if (share <= 0) return;
        for (var k = 0; k < m.Lychs.Length; k++)
        {
            ref var e = ref m.Lychs[k]; if (e.State is not (Lych.Under or Lych.Waiting) || !LychLives(e)) continue; ref var b = ref _b[e.Body]; if (!b.Gone) continue;
            float x = e.State == Lych.Waiting ? e.X : e.HeadX, z = e.State == Lych.Waiting ? e.Z : e.HeadZ, dx = x - u.X, dz = z - u.Z; var k2 = _d.Kinds[b.Kind]; var d = MathF.Max(0, MathF.Sqrt(dx * dx + dz * dz) - k2.Radius * 0.7f); if (d >= u.Near * 1.2f) continue;
            var face = k2.Top * _d.Shells[b.Shell].Armour; var hit = u.Damage * (1 - 0.65f * MathF.Min(1, d / MathF.Max(0.1f, u.Near))) * share * Math.Clamp(1.15f - 0.09f * face, 0.35f, 1); if (hit < 1) continue;
            b.Hp -= Mighty(hit, b.Hp); b.Hurt = 1; if (_w is not null && OursBurst(u.What, u.By)) Stung(_houses[b.Group], u.What is MineBlast or MagazineBlast ? -1 : u.By); // v0.3.4 (v034-stores): a Magazine going up points at nobody too
            if (b.Hp <= 0) { Tally.ByBlast++; Earned(u.What == MagazineBlast ? -1 : u.By, b.Kind); var thrown = _blasting; _blasting = false; DiesUnder(ref e, ref b, "A shell on its lid killed the Lych under it"); _blasting = thrown; continue; } // dead under the earth: never thrown
            Spends(k, ref e, ref b, "A shell on its lid drives the Lych out");
        }
    }

    // ---- A Lych's own tick (any thread: writes only itself).

    partial void LychTick(int i, ref Body b, Household h, FxList fx, ref bool took)
    {
        if (_w is null || b.Gone) return; var e = LychOf(i); var errand = Errand(i); var k = _d.Kinds[b.Kind]; var legs = System.Numerics.BitOperations.PopCount((uint)(b.PartsLost & 15)); var pace = MathF.Max(0.15f, b.Pace * (1 - 0.22f * legs));
        b.Think -= Dt; var think = b.Think <= 0; if (think) b.Think = 0.25f + 0.15f * b.Dice.Unit();
        if (e < 0)
        {
            if (errand != ErrandNone) return; // walking to join its nest, or a tunnel's errand: as any bug
            if (think) { var reach = MathF.Max(1, Ly.Defend); b.Threat = Wild(h) ? -1 : Prey(b.X, b.Z, reach); }
            if (b.Threat >= 0 && _s[b.Threat].Alive) { if (!Fights(i, ref b, k, pace, think, fx)) b.Threat = -1; took = true; return; }
            b.Threat = -1; var slot = (b.Slot * 2.39996f) % MathF.Tau; float hx = h.HomeX + MathF.Sin(slot) * 6, hz = h.HomeZ + MathF.Cos(slot) * 6;
            if ((b.X - hx) * (b.X - hx) + (b.Z - hz) * (b.Z - hz) > 4 * 4) RunTo(i, ref b, hx, hz, 0, k.Walk * pace, Act.Walk); else { Move(i, ref b, 0, 0, false); if (b.Act is not (Act.Idle or Act.Strike or Act.Flinch)) Do(ref b, Act.Idle); }
            took = true; return;
        }
        LychOn(i, ref b, e, k, pace, think, fx); took = true;
    }

    partial void LychErrand(int i, ref Body b, BattleData.KindData k, float pace, byte errand, ref bool took)
    {
        var e = LychOf(i); if (e < 0) { _errand[i] = ErrandNone; return; } LychOn(i, ref b, e, k, pace, true, null); took = true;
    }

    /// <summary>A Lych with a job, above ground: walking to its dig-in point, digging in, or spent and walking home (striking back at what comes within reach).</summary>
    private void LychOn(int i, ref Body b, int e, BattleData.KindData k, float pace, bool think, FxList? fx)
    {
        ref readonly var l = ref _hive.Lychs[e]; var h = _houses[b.Group];
        switch (l.State)
        {
            case Lych.Going: RunTo(i, ref b, l.FromX, l.FromZ, _lychWay[e], k.Walk * pace, Act.Walk); return;
            case Lych.Digging: b.Climb -= Dt; b.ActTime += Dt; Move(i, ref b, 0, 0, false); if (b.Act != Act.Burrow) Do(ref b, Act.Burrow); return;
            case Lych.Spent:
            {
                var tired = l.Struck >= 0 && (_tick - l.Struck) * Dt < Ly.Spent; var p = pace * (tired ? Math.Clamp(Ly.SpentPace, 0.05f, 1) : 1);
                if (fx is not null && think) b.Threat = Prey(b.X, b.Z, k.Radius + k.Reach + 0.8f);
                if (fx is not null && b.Threat >= 0 && _s[b.Threat].Alive && Fights(i, ref b, k, p, think, fx)) return; b.Threat = -1;
                RunTo(i, ref b, h.HomeX, h.HomeZ, _lychWay[e], k.Walk * p, Act.Walk); return;
            }
            default: Move(i, ref b, 0, 0, false); return; // striking: the move holds it (HeldBug)
        }
    }

    /// <summary>The hover's word: digging in (going to its point), burrowing, spent.</summary>
    partial void LychDoing(int i, byte errand, ref byte doing)
    {
        if (errand == ErrandLychGo) doing = _b[i].Act == Act.Burrow ? BugBurrows : BugDigsIn; else if (errand == ErrandLychSpent && doing != BugFights) doing = _b[i].Act == Act.Emerge ? BugRises : BugSpent;
    }

    // ---- Sending: the computer Hive and the bug player.

    /// <summary>Whether a Lych may lie at (x, z): on the map, not in water or a wall, not in or by a trench or within lych.clear of a building of ours (the buildings near come from
    /// <see cref="LychBuildings"/>; within radius of the spot).</summary>
    private bool GroundFree(float x, float z, float extra)
    {
        var edge = _g.Half - 20; if (MathF.Abs(x) > edge || MathF.Abs(z) > edge) return false; var clear = MathF.Max(0, Ly.Clear);
        if (_g.Stuck(x, z) || _g.Water(x, z) > 0 || _g.Lip(x, z) || _g.TrenchDistance(x, z, out _) < clear) return false;
        foreach (var s in _w!.Buildings) { if (s.Side != Side.Humans || s.Ruin) continue; var d = KindOf(s); var reach = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + clear + extra; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < reach * reach) return false; }
        return true;
    }

    /// <summary>Our buildings that could matter within (radius) of (x, z), into the scratch lists. How many.</summary>
    private int LychBuildings(float x, float z, float radius)
    {
        var n = 0; var clear = MathF.Max(0, Ly.Clear);
        foreach (var s in _w!.Buildings) { if (n == _nearX.Length) break; if (s.Side != Side.Humans || s.Ruin) continue; var d = KindOf(s); var reach = MathF.Sqrt(d.HalfWide * d.HalfWide + d.HalfDeep * d.HalfDeep) + clear; var far = radius + reach; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) > far * far) continue; _nearX[n] = s.X; _nearZ[n] = s.Z; _nearR[n++] = reach; }
        return n;
    }

    /// <summary>The 8 m cell key of a place.</summary>
    private int StoodKeyOf(float x, float z) { var half = _g.Half; return (int)((z + half) / 8) * 65536 + (int)((x + half) / 8); }
    /// <summary>Separate stops of our vehicles felt in this cell.</summary>
    private int Visits(int key) { var m = _hive; for (var s = 0; s < HiveMind.StoodMost; s++) if (m.StoodKey[s] == key) return m.StoodN[s]; return 0; }

    /// <summary>The Lych reads the ground round (x, z) within lych.search, every lych.step m: the most-worn spot (bare and pressed earth, our roads, our vehicles' stops), where it may lie.
    /// away: at least so many metres from (x, z) (a Lych moving on). not: a Lych body whose own spot does not count against lych.apart. False: nowhere fits.</summary>
    private bool PickSpot(float x, float z, int not, out float sx, out float sz, float away = 0)
    {
        sx = x; sz = z; var ly = Ly; var w = _w!; var land = _field.Land; var search = MathF.Max(2, ly.Search); var step = MathF.Max(0.5f, ly.Step); var apart = MathF.Max(0, ly.Apart); var best = 0f; var found = false;
        var near = LychBuildings(x, z, search); var stood = 0; var m = _hive; var half = _g.Half; var edge = half - 20;
        for (var s = 0; s < HiveMind.StoodMost && stood < _stoodNear.Length; s++) { var key = m.StoodKey[s]; if (key < 0) continue; float cx = (key % 65536) * 8 + 4 - half, cz = (key / 65536) * 8 + 4 - half; if ((cx - x) * (cx - x) + (cz - z) * (cz - z) < (search + 8) * (search + 8)) _stoodNear[stood++] = s; }
        for (var dz = -search; dz <= search; dz += step)
            for (var dx = -search; dx <= search; dx += step)
            {
                if (dx * dx + dz * dz > search * search || dx * dx + dz * dz < away * away) continue; float px = x + dx, pz = z + dz; if (MathF.Abs(px) > edge || MathF.Abs(pz) > edge) continue;
                var bare = 0f; var flat = 0f; if (land is not null) { var soil = land.Soil(px, pz); bare = soil.X; flat = soil.Y; } var road = w.Ways.Road(px, pz); var visits = 0;
                if (stood > 0) { var key = StoodKeyOf(px, pz); for (var q = 0; q < stood; q++) if (m.StoodKey[_stoodNear[q]] == key) { visits = m.StoodN[_stoodNear[q]]; break; } }
                if (bare < ly.BareLeast && road <= 0 && visits == 0) continue;
                var score = bare * MathF.Max(0.2f, flat) + ly.RoadWeight * road + ly.StoodWeight * visits; if (score <= best) continue;
                var ok = true; for (var q = 0; q < near && ok; q++) if ((_nearX[q] - px) * (_nearX[q] - px) + (_nearZ[q] - pz) * (_nearZ[q] - pz) < _nearR[q] * _nearR[q]) ok = false; if (!ok) continue;
                foreach (ref readonly var o in m.Lychs.AsSpan()) if (o.State != Lych.Free && o.Body != not && (o.X - px) * (o.X - px) + (o.Z - pz) * (o.Z - pz) < apart * apart) { ok = false; break; } if (!ok) continue;
                if (_g.Stuck(px, pz) || _g.Water(px, pz) > 0 || _g.Lip(px, pz) || _g.TrenchDistance(px, pz, out _) < MathF.Max(0, ly.Clear)) continue;
                best = score; sx = px; sz = pz; found = true;
            }
        return found;
    }

    /// <summary>Where a Lych goes under for a spot: a lone bug hole within lych.underMost of the spot that is out of the reach the Hive believes we have, else the first point out of that reach
    /// walking back from the spot toward (fx, fz) in lych.backStep m steps, at most lych.underMost from the spot.</summary>
    private (float X, float Z) LychStart(float fx, float fz, float x, float z)
    {
        var most = MathF.Max(5, Ly.UnderMost); float bx = 0, bz = 0; var bd = float.MaxValue;
        foreach (var s in _w!.Buildings) { if (!LoneHole(s)) continue; var d = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z); if (d > most * most || d >= bd || !OutOfReach(s.X, s.Z)) continue; bd = d; bx = s.X; bz = s.Z; }
        if (bd < float.MaxValue) return (bx, bz);
        float dx = fx - x, dz = fz - z, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 1) return (fx, fz); dx /= len; dz /= len; var far = MathF.Min(len, most);
        var back = MathF.Max(1, Ly.BackStep); for (var s = back; s <= far; s += back) { float px = x + dx * s, pz = z + dz * s; if (OutOfReach(px, pz)) return (px, pz); }
        return (x + dx * far, z + dz * far);
    }

    /// <summary>A Lych (body i) is sent to lie under (x, z). False: no entry free.</summary>
    private bool SendLych(int i, float x, float z, bool player)
    {
        var m = _hive; var k = -1; for (var n = 0; n < m.Lychs.Length; n++) if (m.Lychs[n].State == Lych.Free) { k = n; break; } if (k < 0) return false; SizeLychs();
        ref var b = ref _b[i]; var (fx, fz) = LychStart(b.X, b.Z, x, z); _lychWay[k] = 1 + _w!.Ways.Ask(fx, fz, _tick, b.X, b.Z);
        m.Lychs[k] = new Lych { State = Lych.Going, Player = player, Body = i, BodyId = b.Id, Nest = b.Group, Since = _tick, Struck = -1, X = x, Z = z, FromX = fx, FromZ = fz, HeadX = fx, HeadZ = fz };
        _lychAt[i] = k + 1; Stir(i); _errand[i] = ErrandLychGo; _task[i] = new Task { Duty = Duty.Scout, X = fx, Z = fz, Node = -1, Other = -1 }; b.Threat = -1;
        Think(player ? "A Lych is sent to lie in wait" : "A Lych goes to lie under a way their men use", x, z); return true;
    }

    /// <summary>The computer Hive (once a lych.every, through its seat): a used way it has seen, the most-worn spot there, the nearest free Lych within lych.reach of a nest in a circle.</summary>
    private void PlaceLychs()
    {
        if (!Knows(Lesson.Pits) || HivePlayed || LychsOut() >= Math.Min(Ly.Most, HiveMind.LychsMost)) return; var ly = Ly; var mind = _hive.Mind; if (mind.Uses.Length != mind.At.Length) return;
        var within = LyTicks(ly.SeenWithin); var best = -1; var bw = 0f;
        for (var s = 0; s < mind.At.Length; s++)
        {
            if (mind.Uses[s] < Math.Max(1, ly.SeenUses) || mind.At[s] == 0 || _tick - mind.At[s] > within) continue; var worth = mind.Uses[s] * (mind.Wheels[s] ? ly.WheelsWorth : 1);
            var taken = false; foreach (ref readonly var o in _hive.Lychs.AsSpan()) if (o.State != Lych.Free && (o.X - mind.X[s]) * (o.X - mind.X[s]) + (o.Z - mind.Z[s]) * (o.Z - mind.Z[s]) < Squares.Size * Squares.Size * 0.25f) { taken = true; break; } if (taken) continue;
            if (worth > bw) { bw = worth; best = s; }
        }
        if (best < 0) return; float ax = mind.X[best], az = mind.Z[best]; var lych = -1; var ld = ly.Reach * ly.Reach;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || Wild(h) || (uint)h.I >= (uint)_hive.PlaceOf.Length || _hive.PlaceOf[h.I] < 0 || CircleAt(h.X, h.Z) < 0) continue;
            for (var i = h.First; i < h.First + h.Used; i++) { if (!FreeLych(i)) continue; var d = (_b[i].X - ax) * (_b[i].X - ax) + (_b[i].Z - az) * (_b[i].Z - az); if (d < ld) { ld = d; lych = i; } }
        }
        if (lych < 0 || !PickSpot(ax, az, -1, out var sx, out var sz) || !SeatLand()) return; SendLych(lych, sx, sz, false);
    }

    /// <summary>The computer Hive keeps lych.growWant free Lychs at home: one more is grown into a resting home nest with room (paid as the bug player's).</summary>
    private void GrowLychs()
    {
        if (!Knows(Lesson.Pits) || HivePlayed || Bp.Lych is not { } price) return; var free = 0; foreach (var h in _houses) { if (h.Used == 0 || (uint)h.I >= (uint)_hive.PlaceOf.Length || _hive.PlaceOf[h.I] < 0) continue; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Role == Role.Lych && _b[i].Act != Act.Dead && LychOf(i) < 0) free++; }
        if (free >= Ly.GrowWant) return; var m = _hive;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able < 20 || Wild(h) || KeptOut(h) || (uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0 || m.Doing[h.I] != HiveMind.Home || h.Plan == Plan.Attack) continue;
            var why = _bugWhy; var grown = GrowOne(h, Role.Lych, price.Cost, Math.Max(0, Bp.LychsMost)); _bugWhy = why; if (grown) return;
        }
    }

    // ---- Our vehicles' stops, felt in the ground (once a second).

    private void Stood()
    {
        var m = _hive; var least = LyTicks(Ly.StoodLeast); if (m.StoodCell.Length < TruckSlots) return; var first = FirstTruck;
        for (var t = 0; t < TruckSlots; t++)
        {
            var i = first + t; if ((uint)i >= (uint)_b.Length) break; ref readonly var v = ref _b[i];
            if (v.Side != Side.Humans || !v.Able || v.Gone || v.VX * v.VX + v.VZ * v.VZ > 0.09f || !SeatTaken(t, SeatDriver)) { m.StoodCell[t] = -1; continue; }
            var key = StoodKeyOf(v.X, v.Z); if (m.StoodCell[t] != key) { m.StoodCell[t] = key; m.StoodSince[t] = _tick; m.StoodCounted[t] = false; continue; }
            if (m.StoodCounted[t] || _tick - m.StoodSince[t] < least) continue; m.StoodCounted[t] = true;
            int at = -1, empty = -1, old = -1; for (var s = 0; s < HiveMind.StoodMost; s++) { if (m.StoodKey[s] == key) { at = s; break; } if (m.StoodKey[s] < 0) { if (empty < 0) empty = s; } else if (old < 0 || m.StoodAt[s] < m.StoodAt[old]) old = s; }
            if (at < 0) { at = empty >= 0 ? empty : Math.Max(0, old); m.StoodKey[at] = key; m.StoodN[at] = 0; } // a new cell, or the stop felt longest ago gives way
            m.StoodN[at] = Math.Min(10000, m.StoodN[at] + 1); m.StoodAt[at] = _tick;
        }
    }

    // ---- The bug player's orders.

    partial void LychOrder(in Told o)
    {
        if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); return; } if (LychKind < 0 || Bp.Lych is null) { _bugWhy = "kind"; return; } if (!Knows(Lesson.Pits)) { _bugWhy = "pits"; return; } if (Wild(h)) { _bugWhy = "wild"; return; }
        if (o.Kind == OrderKind.Lych)
        {
            var many = Math.Clamp(o.What <= 0 ? 1 : o.What, 1, Math.Max(1, Bp.LychsAtOnce)); for (var n = 0; n < many; n++) if (!GrowOne(h, Role.Lych, Bp.Lych.Cost, Math.Max(0, Bp.LychsMost))) break; return;
        }
        if (!Reaches(h, o.X, o.Z, true)) { _bugWhy = "reach"; return; } if (!GroundFree(o.X, o.Z, 0)) { _bugWhy = "ground"; return; }
        var lych = -1; var ld = float.MaxValue; for (var i = h.First; i < h.First + h.Used; i++) { if (!FreeLych(i)) continue; var d = (_b[i].X - o.X) * (_b[i].X - o.X) + (_b[i].Z - o.Z) * (_b[i].Z - o.Z); if (d < ld) { ld = d; lych = i; } }
        if (lych < 0) { _bugWhy = "nolych"; return; } if (!SendLych(lych, o.X, o.Z, true)) _bugWhy = "busy";
    }

    partial void LychCount(Household h, ref int lychs, ref int below)
    {
        for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Role != Role.Lych || b.Act == Act.Dead) continue; if (b.Gone && b.Under < 0) { lychs++; below++; } else if (!b.Gone) lychs++; }
    }

    /// <summary>What one Lych costs the bug player (hive.json bugPlayer.lych).</summary>
    public Cost LychCost => _d.BugPlayer.Lych?.Cost ?? default;

    // ---- What our side sees: the tremor marks (Sight.cs CopyTremors asks this) and the cracked rings.

    /// <summary>Into the tremor marks after the tunnels': a Lych digging in, travelling or newly settled (lych.markLinger), as tunnels are felt; true where the viewer is the bugs or "show all".</summary>
    private int LychTremors(Span<TremorView> into, int n)
    {
        var linger = LyTicks(Ly.MarkLinger);
        foreach (ref readonly var e in _hive.Lychs.AsSpan())
        {
            if (n >= into.Length) break; var moving = e.State == Lych.Under; var settling = e.State == Lych.Waiting && _tick - e.Since < linger; if (!moving && !settling) continue;
            if (ShowAllNow || BugEyes) into[n++] = new TremorView(moving ? e.HeadX : e.X, moving ? e.HeadZ : e.Z, 2, 1); else if (e.Felt) into[n++] = new TremorView(e.MarkX, e.MarkZ, e.MarkR, e.Post ? 1 : 0.6f);
        }
        return n;
    }

    public int CopyCracks(Span<TremorView> into)
    {
        if (_w is null || _hive.PlaceOf.Length == 0) return 0; var n = 0; var settle = LyTicks(Ly.Settle); var sight = ViewSight; var ly = Ly;
        foreach (ref readonly var e in _hive.Lychs.AsSpan())
        {
            if (n >= into.Length) break; if (e.State != Lych.Waiting || _tick - e.Since < settle) continue;
            if (ShowAllNow || BugEyes || sight.Watched(e.X, e.Z)) into[n++] = new TremorView(e.X, e.Z, MathF.Max(0.3f, ly.Crack), Math.Clamp(ly.CrackFaint, 0, 1));
        }
        return n;
    }
}
