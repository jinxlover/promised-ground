using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.1 (plan 05 section 2.1; v031-infantry). One base of soldier behaviour that every man of ours on foot runs, whoever gives his orders (the player, the AI commander, the computer
// player, the far player online), before his job: a soldier at his post, a man on the move, a labourer, a crate carrier, a gun crew, a runner, a rescuer, a medic, a builder.
//   - Danger (selfCare.lead seconds before a shell or bug grenade lands, gas, fire, a Sower's back-blast, our own fire marks): inside a burst's near ring he runs, in its splinters' ring he
//     drops (weapons.json burst, the same numbers that hurt him); a man on the move sidesteps across his way and goes on; in a trench he moves along it to a free place (a burst inside
//     the trench, plan 05 M-d; gas, M-r: selfCare.gasClear past the cloud) else ducks; a soldier at his post steps to a care spot as before (BattleSim.SelfCare.cs keeps it).
//     Under Hold (H) he only ducks, without moving (the owner's rule, Q9). A forced order (double right-click) is never overruled.
//   - Under fire at a job: pinned (as Men.cs) means he stops and takes cover; at work again selfCare.jobBack seconds after a danger has passed.
//   - Self-defence at a job: a bug within selfCare.armsLength is fought (Close); a runner or rescuer with rounds shoots one within selfCare.runnerShoots.
// Many threads: each man writes only himself (and claims a trench place by compare-and-swap). Nothing allocated.
public sealed partial class BattleSim
{
    private const byte BaseRun = 1, BaseWalk = 2, BaseSide = 3;
    /// <summary>By body (ours): where the base layer sends him and until when (seconds), how (Base*), and when he may go back to his job (seconds).</summary>
    [Save.Made("v0.3.1: an escape is worked out again after a load")] private float[] _bsX = [], _bsZ = [], _bsUntil = [], _bsBack = [];
    [Save.Made("v0.3.1: an escape is worked out again after a load")] private byte[] _bsKind = [];

    private void BaseSize() { var n = FirstBug; if (_bsUntil.Length != n) { _bsX = new float[n]; _bsZ = new float[n]; _bsUntil = new float[n]; _bsBack = new float[n]; _bsKind = new byte[n]; } }

    /// <summary>He is at a job of his own rather than soldiering: a labourer, a gun crewman, a crate carrier, a runner, a rescuer, a builder, a medic on his round.</summary>
    private bool OnJob(int i, in Body b, in Task t) => b.Role is Role.Hand or Role.Crew || t.Duty is Duty.Help or Duty.Fetch or Duty.Build or Duty.Carry || (uint)i < (uint)_liftOf.Length && _liftOf[i] != 0 || b.Role == Role.Medic && (uint)i < (uint)_medicFor.Length && _medicFor[i] >= 0;

    /// <summary>The base step (from Man, right after the broken; any thread, writes only him). True: it moved him this tick (his job waits).</summary>
    private bool Base(int i, ref Body b, Squad q, ref Task t, bool think, FxList fx)
    {
        var sc = _d.SelfCare; if (_w is null || sc is null || b.Role == Role.Driver || q.Enter >= 0 || (uint)i >= (uint)_bsUntil.Length || (uint)i >= (uint)_duckUntil.Length) return false; // told into a building (a bunker, the Hive's rooms): its own rules
        var now = _tick * Dt; var moving = q.Order is Order.Reinforce or Order.Counter or Order.FallBack;
        if (q.Forced && moving) { _bsUntil[i] = _bsBack[i] = 0; return false; } // a forced order: nothing stops them until they arrive
        var job = OnJob(i, in b, in t); var free = !q.Holds && !moving && t.Duty == Duty.Hold && q.Enter < 0 && q.Truck < 0 && !job; // as self-care's gate: a soldier at his post moves by his care spot
        // 1. Danger
        if (think && _dangerN > 0)
        {
            var k = DangerAt(b.X, b.Z, b.InTrench, out var duck, out var along);
            if (k >= 0 && q.Holds) { if (_dangerKind[k] is not (DangerGas or DangerFire)) duck = true; k = -1; } // L3: Hold means hold; he only goes low
            if (duck) _duckUntil[i] = now + sc.DuckFor;
            var safe = _bsUntil[i] > now && !InDanger(_bsX[i], _bsZ[i]) || free && _careKind[i] == CareDanger && !InDanger(_careX[i], _careZ[i]);
            if (k >= 0 && !safe)
            {
                var until = MathF.Max(_dangerUntil[k], now + 0.5f); var kind = _dangerKind[k];
                if (b.InTrench && (along || kind == DangerGas) && TrenchWalk(i, ref b, k, out var to)) Out(i, q, free, to, until, BaseWalk); // M-d, M-r: along the trench
                else if (b.InTrench && along) _duckUntil[i] = now + sc.DuckFor; // nowhere free along it: heads down
                else if (!free && !job && Sidestep(i, ref b, k, in t, out var side)) Out(i, q, false, side, MathF.Min(until, now + sc.SidestepMost), BaseSide); // on the move: across his way, then on
                else if (EscapeTo(k, ref b, q, out var away)) Out(i, q, free, away, until, BaseRun);
            }
        }
        // 2. Going out of it (all but a soldier at his post, whose care spot takes him).
        if (_bsUntil[i] > now && !free)
        {
            if (GoTo(i, ref b, _bsX[i], _bsZ[i], -1, _d.Kinds[b.Kind].Run * b.Pace, 0.7f)) { Move(i, ref b, 0, 0, false); b.Up = false; b.Burst = 0; Do(ref b, _duckUntil[i] > now ? Act.TakeCover : Act.Aim); if (_bsKind[i] == BaseSide) _bsUntil[i] = 0; }
            else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run);
            if (job) _bsBack[i] = MathF.Max(_bsBack[i], _bsUntil[i] + MathF.Max(0, sc.JobBack)); return true;
        }
        if (_bsUntil[i] > now) _bsUntil[i] = 0;
        if (job && _bsBack[i] > now) { Move(i, ref b, 0, 0, false); b.Up = false; Do(ref b, _duckUntil[i] > now ? Act.TakeCover : Act.Aim); return true; } // back to the job after selfCare.jobBack
        // 3. Down flat for a burst (a soldier at his post ducks in his own step, rifle and all).
        if (!free && _duckUntil[i] > now) { Move(i, ref b, 0, 0, false); b.Up = false; b.Burst = 0; Do(ref b, Act.TakeCover); return true; }
        if (!job) return false;
        // 4. Pinned at a job: he stops and takes cover (as a soldier does, Men.cs).
        var p = _d.People; if (b.Press > p.Pinned * (0.8f + 0.3f * b.Skill)) { Move(i, ref b, 0, 0, false); b.Up = false; b.Burst = 0; if (b.Act != Act.TakeCover) fx.Decide(i, false, Choice.TakeCover, Why.Pinned, b.X, b.Z); Do(ref b, Act.TakeCover); return true; }
        // 5. Self-defence at a job.
        if (b.Threat >= 0 && _s[b.Threat].Alive)
        {
            var d = Distance(ref b, b.Threat); if (d < sc.ArmsLength || d < sc.RunnerShoots && b.Rounds > 0 && t.Duty is Duty.Fetch or Duty.Help) { if (b.Carries >= 0) fx.Add(FxKind.Put, i); b.Cool -= Dt; Close(i, ref b, fx); return true; }
        }
        return false;
    }

    /// <summary>Sends him out of a danger: a soldier at his post by his care spot (self-care walks him and lets him shoot there), anyone else by the base layer's own spot.</summary>
    private void Out(int i, Squad q, bool free, Vector2 to, float until, byte how)
    {
        if (free) { Care(i, q, to, CareDanger, until); return; } var e = _g.Half - 5; _bsX[i] = Math.Clamp(to.X, -e, e); _bsZ[i] = Math.Clamp(to.Y, -e, e); _bsUntil[i] = until; _bsKind[i] = how;
    }

    /// <summary>A man on the move steps across his way out of danger k (its run ring plus selfCare.clear), a little on: the side away from its middle. False: blocked or into another.</summary>
    private bool Sidestep(int i, ref Body b, int k, in Task t, out Vector2 to)
    {
        to = default; var pos = new Vector2(b.X, b.Z); var h = new Vector2(t.X - b.X, t.Z - b.Z); if (h.LengthSquared() < 1) h = new Vector2(b.VX, b.VZ); if (h.LengthSquared() < 0.01f) return false; h = Vector2.Normalize(h);
        var mid = new Vector2(_dangerX[k], _dangerZ[k]); var perp = new Vector2(h.Y, -h.X); var rel = pos - mid; var off = Vector2.Dot(rel, perp); var ring = _dangerNear[k] + (_dangerKind[k] == DangerBlast ? _d.SelfCare!.Clear : 0) + 0.5f;
        for (var side = 0; side < 2; side++)
        {
            var s = (off >= 0) == (side == 0) ? perp : -perp; var need = MathF.Max(1.5f, ring - MathF.Abs(off) * (side == 0 ? 1 : -1)); var at = pos + s * need + h * 1.5f;
            if (_g.Stuck(at.X, at.Y) || InDanger(at.X, at.Y)) continue; to = at; return true;
        }
        return false;
    }

    /// <summary>Plan 05 M-d and M-r, written once: a man in a trench walks along his line away from danger k to the first even place clear of it (a burst: selfCare.trenchClear or its
    /// run ring, whichever is more; gas: the cloud plus selfCare.gasClear), dug, dry, out of every danger, free in the post grid and claimed. False: none on his line.</summary>
    private bool TrenchWalk(int i, ref Body b, int k, out Vector2 to)
    {
        to = default; var sc = _d.SelfCare!; var line = TrenchNear(b.X, b.Z, 1.6f, default, out var along, out _); if (line < 0) return false; var s = _w!.Buildings[line];
        var a = LineStart(s); var dir = Along(s); var mid = new Vector2(_dangerX[k], _dangerZ[k]); var tc = Vector2.Dot(mid - a, dir); var gas = _dangerKind[k] == DangerGas;
        var need = gas ? _dangerR[k] + MathF.Max(0, sc.GasClear) : MathF.Max(sc.TrenchClear, _dangerNear[k] + 0.5f); var sp = MathF.Max(0.1f, _d.Commands.TrenchSpace); var many = TrenchPlaces(s.Long, sp, out var p0);
        var step = along >= tc ? 1 : -1; var j = Math.Clamp((int)MathF.Round((along - p0) / sp), 0, many - 1);
        for (; j >= 0 && j < many; j += step)
        {
            var tt = p0 + j * sp; var c = a + dir * tt; if (Vector2.DistanceSquared(c, mid) < need * need) continue; if (!CoversAt(s, tt) || IsFlooded(c.X, c.Y) || InDanger(c.X, c.Y) || InGas(c.X, c.Y)) continue;
            if (PostNear(c, TrenchGap, -1, i) || !ClaimPlace(s.Number, j, i)) continue; to = c; return true;
        }
        return false;
    }

    // ---- v0.3.1 (plan 05 H8 steps 6, 7; M-h; M-q step 3): small per-man helpers of the base layer

    /// <summary>By man: a Go man's cover to shoot from (H8 step 6) and a pinned man's cover to crawl to (step 7): where, and when it was chosen (tick). NaN: none near.</summary>
    [Save.Made("v0.3.1: chosen again after a load")] private float[] _stopX = [], _stopZ = [], _crawlX = [], _crawlZ = []; [Save.Made("v0.3.1: chosen again after a load")] private int[] _stopAt = [], _crawlAt = [];
    /// <summary>By man: his leader is near or a mate close by fires: pinning fades faster (M-h step 4). Made by his own Feel.</summary>
    [Save.Made("v0.3.1: made again by Feel")] private byte[] _fadeFast = [];
    /// <summary>By bug (its place less FirstBug): the tick it was last seen within escort.hull of one of our vehicles (M-q step 3). A stamp, nothing cleared.</summary>
    [Save.Made("v0.3.1: marked again a quarter second after a load")] private int[] _hullAt = [];

    private void FootSize()
    {
        var n = FirstBug; if (_stopAt.Length != n) { _stopX = new float[n]; _stopZ = new float[n]; _crawlX = new float[n]; _crawlZ = new float[n]; _stopAt = new int[n]; _crawlAt = new int[n]; Array.Fill(_stopAt, -100000); Array.Fill(_crawlAt, -100000); _fadeFast = new byte[n]; }
        var m = Math.Max(0, _b.Length - FirstBug); if (_hullAt.Length != m) { _hullAt = new int[m]; Array.Fill(_hullAt, -100000); }
    }

    /// <summary>H8 step 6: a man walking forward who stops to shoot first takes the best cover within squads.boundCover (chosen on his think, kept selfCare.coverKeep seconds). False: none; he shoots where he is.</summary>
    private bool GoCover(int i, ref Body b, Squad q, in Task t, bool think, out float x, out float z)
    {
        x = b.X; z = b.Z; if ((uint)i >= (uint)_stopAt.Length) return false; var reach = _d.Squads.BoundCover;
        if (think && (_tick - _stopAt[i] > (_d.SelfCare?.CoverKeep ?? 3) * ISimView.TicksPerSecond || float.IsFinite(_stopX[i]) && (_stopX[i] - b.X) * (_stopX[i] - b.X) + (_stopZ[i] - b.Z) * (_stopZ[i] - b.Z) > (reach + 3) * (reach + 3)))
        {
            _stopAt[i] = (int)_tick; var c = NearCover(q, i, new Vector2(b.X, b.Z), reach, new Vector2(t.X, t.Z)); _stopX[i] = c?.X ?? float.NaN; _stopZ[i] = c?.Y ?? float.NaN;
        }
        if (!float.IsFinite(_stopX[i])) return false; x = _stopX[i]; z = _stopZ[i]; return true;
    }

    /// <summary>H8 step 7: pinned in the open, he crawls to the best cover within selfCare.pinnedCrawl (chosen on his think, every selfCare.crawlLook seconds; he crawls at selfCare.crawlSpeed). False: none, or he is there: he goes to ground.</summary>
    private bool Crawls(int i, ref Body b, Squad q, in Task t, bool think)
    {
        if ((uint)i >= (uint)_crawlAt.Length) return false; var reach = _d.SelfCare?.PinnedCrawl ?? 0; if (reach <= 0) return false;
        if (think && _tick - _crawlAt[i] > (_d.SelfCare?.CrawlLook ?? 2) * ISimView.TicksPerSecond) { _crawlAt[i] = (int)_tick; var c = NearCover(q, i, new Vector2(b.X, b.Z), reach, new Vector2(t.X, t.Z)); _crawlX[i] = c?.X ?? float.NaN; _crawlZ[i] = c?.Y ?? float.NaN; }
        if (!float.IsFinite(_crawlX[i])) return false; float dx = _crawlX[i] - b.X, dz = _crawlZ[i] - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 0.5f) { _crawlX[i] = float.NaN; return false; }
        b.Up = false; b.Burst = 0; var crawl = _d.SelfCare?.CrawlSpeed ?? 0.35f; Move(i, ref b, dx / d * crawl, dz / d * crawl, true); b.Yaw = Turn(b.Yaw, MathF.Atan2(dx, dz), 4 * Dt); Do(ref b, Act.Crawl); return true;
    }

    /// <summary>M-q step 3, a quarter second, one thread: every bug our side sees within escort.hull of one of our vehicles is stamped, so a man reads one stamp per bug in Look.</summary>
    private void HullMarks()
    {
        if (_w is null || _hullAt.Length == 0) return; var hull = _d.Escort.Hull; if (hull <= 0) return; var eyes = Eyes(); var half = _g.Half; var first = FirstBug;
        for (var k = 0; k < _w.Rides.Length; k++)
        {
            var v = FirstTruck + k; if ((uint)v >= (uint)_b.Length || !_b[v].Alive || _b[v].Gone || _b[v].Side != Side.Humans || _w.Rides[k].Lift == Lift.None) continue; ref var c = ref _b[v]; var r = hull + _d.Kinds[c.Kind].Radius;
            int x0 = HashAxis(c.X - r, half), x1 = HashAxis(c.X + r, half);
            for (var cz = HashAxis(c.Z - r, half); cz <= HashAxis(c.Z + r, half); cz++)
                for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++) { ref var n = ref _hashAt[e]; if (n.Side != Side.Bugs || n.Down || (uint)(n.I - first) >= (uint)_hullAt.Length) continue; float dx = n.X - c.X, dz = n.Z - c.Z; if (dx * dx + dz * dz > r * r || (_g.Seen(n.X, n.Z) & eyes) == 0) continue; _hullAt[n.I - first] = (int)_tick; } }
        }
    }
}
