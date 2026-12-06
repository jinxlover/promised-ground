using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Bug tunnels and bug holes (Build 4, item 9; R-tunnels-probes.md 4, 6, 7; TRACK "tunnels"). There is no digging bug: the nest digs (the owner's default). It walks out of sight to
// where it goes down (the attack's gathering place, or a bug hole the Hive still holds that is nearer), goes underground whole, and the head of its tunnel creeps on at tunnel.speed.
// Our side feels only rough tremor marks (a listening post hears it closer: BattleSim.War.Sight.cs). Where the tunnel ends the ground heaves for tunnel.warn seconds and the hole can
// already be shelled; then it opens and the family pours out one after another, tunnel.pour bugs a second. Shells and charges that bring the hole down make the tunnel fall in:
// tunnel.crushed of those still inside die, the rest come out at home. A hole the Hive still holds afterwards is where its next tunnel near there starts (bugs re-use).
// Where it comes up: before the lesson "beneath", tunnel.outside metres beyond the reach it knows we have there: the longest range its bugs were hurt from near there
// (HiveMind.ReachAt, recorded by Stung), and never less than the longest small-arms reach in weapons.json. Once it knows "beneath", with chance tunnel.underChance a hole comes up
// right under men it saw in the last 30 s, steering after their footsteps. Its bugs killed between a hole and its aim (BreachLost) are what teach it "beneath".
// FAIR (the hive-fair rule, Build 3 item 4): it sees what its bodies see, within hive.eyes, and two new senses, both short or loud: underground the head feels footsteps within tunnel.feel
// (40 m), and a working thump post of the sonic fence is heard within tunnel.heard (1500 m). It routes round a fence only where it knows the posts; one it didn't know stops the head,
// which then feels the thumping and digs round. Every step it decides passes the Hive's seat (hive.delay and the hand limit): the walk to the start is a Move order; going down and
// opening are hive-only decisions inside the rules (no OrderKind: the player's orders never reach them), which wait their delay and take a place in the hand. F12 thoughts say it all.
// One thread (StepHive, once a second; the head's steps are a second long). Nothing here allocates while it runs.
public sealed partial class BattleSim
{
    private const byte TunnelFree = 0, TunnelDigging = 1, TunnelWaiting = 2, TunnelOpen = 3, TunnelSpent = 4, TunnelFallen = 5, TunnelGoing = 6;
    private static readonly BattleData.TunnelData NoTunnels = new();
    private BattleData.TunnelData Td => _d.Hive.Tunnel ?? NoTunnels;
    private int DelayTicks => (int)MathF.Round(MathF.Max(0, _d.Hive.Delay) * ISimView.TicksPerSecond);

    /// <summary>The longest reach of our small arms (weapons.json "most"): its guess at our reach before any of its bugs has been hurt from further.</summary>
    private float FirstReach() => MathF.Max(MathF.Max(MathF.Max(_d.Rifle.Most, _d.Gun.Most), MathF.Max(_d.Launcher.Most, _d.Marksman.Most)), MathF.Max(_d.Flamer.Most, _d.Shortgun.Most));

    /// <summary>A decision that gives no order lands now, if the hand allows: it takes its place in the hand limit like an order. False: the hand is full this tick.</summary>
    private bool SeatLand()
    {
        var seat = _hive.Seat; SeatFromData(seat); if (!seat.HandFree(_tick)) return false; seat.LandedAt[seat.Landed % Seat.Hands] = _tick; seat.Landed++; return true;
    }

    // ---- What it knows of our reach (recorded where it was hurt from; Stung calls this).

    /// <summary>One of its bugs was hurt from about here, from so far: the reach it knows we have near there grows to that.</summary>
    private void RecordReach(float x, float z, float far)
    {
        var m = _hive; if (m.SeenAt.Length == 0 || _w is null) return; if (m.ReachAt.Length != m.SeenAt.Length) m.ReachAt = new float[m.SeenAt.Length]; var s = _w.Squares.At(x, z); if (far > m.ReachAt[s]) m.ReachAt[s] = far;
    }

    /// <summary>The reach it believes we have round here: the longest it was hurt from within three squares (768 m), never less than the longest small-arms reach.</summary>
    private float KnownReach(float x, float z)
    {
        var reach = FirstReach(); var m = _hive; if (m.ReachAt.Length == 0) return reach; var q = _w!.Squares; int cx = Math.Clamp((int)((x + _g.Half) / Squares.Size), 0, q.Side - 1), cz = Math.Clamp((int)((z + _g.Half) / Squares.Size), 0, q.Side - 1);
        for (var j = Math.Max(0, cz - 3); j <= Math.Min(q.Side - 1, cz + 3); j++) for (var i = Math.Max(0, cx - 3); i <= Math.Min(q.Side - 1, cx + 3); i++) reach = MathF.Max(reach, m.ReachAt[j * q.Side + i]); return reach;
    }

    /// <summary>Whether a hole here would be out of the reach it believes we have: no man of ours seen in the last two minutes, and nothing of ours it knows, within that reach plus tunnel.outside.</summary>
    private bool OutOfReach(float x, float z) { var far = KnownReach(x, z) + Td.Outside; return MenNear(x, z, far, 120 * ISimView.TicksPerSecond, out _, out _) == 0 && !NearKnown(x, z, far); }

    // ---- Starting a tunnel (the Hive's attacks call TunnelRaid; the probes track may call DigTunnel for a tunnel probe: before "beneath" it simply comes up outside our reach).

    /// <summary>How many tunnels are dug, walked to, heaving or pouring now.</summary>
    private int TunnelsBusy() { var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State is not TunnelFree) n++; return n; }

    /// <summary>Where a tunnel towards (ax, az) starts: a bug hole the Hive still holds that is nearer the aim than (x, z) and no nearer than its reach, else (x, z) itself. From: the hole's number, or -1.</summary>
    private (float X, float Z, int From) TunnelStart(float x, float z, float ax, float az)
    {
        var best = -1; float bx = x, bz = z, bd = (x - ax) * (x - ax) + (z - az) * (z - az), least = KnownReach(ax, az) + Td.Outside; least *= least;
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Bugs || !s.Stands || KindOf(s).Does != Purpose.BugHole) continue; var d = (s.X - ax) * (s.X - ax) + (s.Z - az) * (s.Z - az); if (d >= bd || d < least) continue; bd = d; bx = s.X; bz = s.Z; best = s.Number;
        }
        return (bx, bz, best);
    }

    /// <summary>A nest (and a second, or -1) goes to (sx, sz), goes underground there and digs towards (ax, az). True: it is under way. False: no tunnel free, too few bugs, or not food enough.
    /// Paid at once: tunnel.food for each 100 m of the straight way. With the lesson "beneath" it comes up beneath men seen near the aim lately, with chance tunnel.underChance.</summary>
    private bool DigTunnel(Household h, int second, float sx, float sz, float ax, float az, int from = -1)
    {
        var td = Td; var m = _hive; if (td.Most <= 0 || TunnelsBusy() >= Math.Min(td.Most, HiveMind.TunnelsMost) || h.Able == 0 || Wild(h)) return false; var k = -1; for (var n = 0; n < m.Tunnels.Length; n++) if (m.Tunnels[n].State == TunnelFree) { k = n; break; } if (k < 0) return false;
        var length = MathF.Sqrt((sx - ax) * (sx - ax) + (sz - az) * (sz - az)); var food = (int)MathF.Ceiling(length / 100 * MathF.Max(0, td.Food)); if (food > 0 && !CanPay(Side.Bugs, new Cost(0, 0, 0, food))) return false;
        float mx = 0, mz = 0; var under = Knows(Lesson.Beneath) && _dice.Chance(td.UnderChance) && MenNear(ax, az, 600, Fresh, out mx, out mz) > 0; if (under) { ax = mx; az = mz; }
        m.Tunnels[k] = new Tunnel { State = TunnelGoing, Nest = h.I, Second = second, From = from, Hole = -1, Since = _tick, StartX = sx, StartZ = sz, X = sx, Z = sz, AimX = ax, AimZ = az, Under = under, Paid = food };
        SetDoing(h.I, HiveMind.Attacking); Decide(h, new Told(OrderKind.Move, 0, sx, sz)); if (second >= 0) { SetDoing(second, HiveMind.Attacking); Decide(_houses[second], new Told(OrderKind.Move, 0, sx, sz)); }
        Think($"A nest{(second >= 0 ? " and another" : "")} will tunnel {length:F0} m from here{(under ? ", to come up beneath their men" : ", to come up outside their reach")} ({food} food)", sx, sz); return true;
    }

    /// <summary>A new attack: tunnel.share of its nests (at most tunnel.perTunnel, only attacks of two nests or more) go by tunnel from where the others gather; they leave the attack and are a raid of their own.</summary>
    private void TunnelRaid(HiveAttack a)
    {
        var td = Td; if (a.Nests.Count < 2 || td.Share <= 0 || td.PerTunnel <= 0) return; var many = Math.Min(td.PerTunnel, Math.Max(1, (int)MathF.Round(a.Nests.Count * td.Share))); many = Math.Min(many, a.Nests.Count - 1);
        // The last nests chosen are the furthest: they go round underneath. Two of them ride one tunnel.
        var first = a.Nests[^1]; var second = many >= 2 ? a.Nests[^2] : -1; var (sx, sz, from) = TunnelStart(a.GX, a.GZ, a.X, a.Z);
        if (!DigTunnel(_houses[first], second, sx, sz, a.X, a.Z, from)) return; a.Nests.Remove(first); if (second >= 0) a.Nests.Remove(second);
    }

    // ---- Each second.

    private void StepTunnels()
    {
        var m = _hive; if (m.PlaceOf.Length == 0) return; if (_tick % 40 == 5) HearPosts();
        for (var k = 0; k < m.Tunnels.Length; k++)
        {
            ref var t = ref m.Tunnels[k]; switch (t.State)
            {
                case TunnelGoing: TunnelGoes(ref t, k); break;
                case TunnelDigging: DigOn(ref t, k); if (t.State is TunnelDigging or TunnelWaiting) FeelTunnel(ref t); break; // not once it is given up (t is cleared)
                case TunnelWaiting: Heaves(ref t); if (t.State == TunnelWaiting) FeelTunnel(ref t); break;
                case TunnelOpen: Pours(ref t); break;
                case TunnelSpent: RaidOn(ref t); break;
                case TunnelFallen: FellIn(ref t); break;
            }
        }
        MovingHeaves();
    }

    // ---- Build 5 (item 36, fog W2): the ground heaving over a tunnel as it travels. Look only: it never touches the ground or the liquid.

    [Save.Made("worked out again each second from the tunnels")] private readonly HeaveView[] _heaves = new HeaveView[HiveMind.TunnelsMost];
    [Save.Made("worked out again each second from the tunnels")] private readonly bool[] _heaveWatched = new bool[HiveMind.TunnelsMost];
    [Save.Made("worked out again each second from the tunnels")] private int _heavesN;

    /// <summary>Once a second: where the ground heaves over each tunnel. The head while it digs (sized by the bugs inside, travelling its way); the head waiting under the hole, churning;
    /// and after a fall-in, the bugs going back along it towards home. Where somebody of ours watches, a Heave happening (From: the way it goes) carries the dust and the rumble.</summary>
    private void MovingHeaves()
    {
        var m = _hive; var td = Td; _heavesN = 0; var sight = _w!.Sight;
        for (var k = 0; k < m.Tunnels.Length; k++)
        {
            ref var t = ref m.Tunnels[k]; float x, z, way, strength; var at = k * HiveMind.TunnelWays;
            switch (t.State)
            {
                case TunnelDigging:
                {
                    x = t.X; z = t.Z; var w = Math.Min(t.Way, Math.Max(0, t.Ways - 1)); float dx = m.TunnelWayX[at + w] - x, dz = m.TunnelWayZ[at + w] - z; if (dx * dx + dz * dz < 0.01f) { dx = t.AimX - x; dz = t.AimZ - z; }
                    way = MathF.Atan2(dx, dz); strength = 1; break;
                }
                case TunnelWaiting: x = t.HoleX; z = t.HoleZ; way = MathF.Atan2(t.AimX - t.HoleX, t.AimZ - t.HoleZ); strength = 0.6f; break;
                case TunnelFallen:
                {
                    var gone = (_tick - t.Since) * Dt / 12.5f; if (gone >= 1 || BelowIn(t.Nest) + BelowIn(t.Second) == 0) continue; // they come out at home within 10 to 15 s (FallsIn)
                    x = t.HoleX + (t.StartX - t.HoleX) * gone; z = t.HoleZ + (t.StartZ - t.HoleZ) * gone; way = MathF.Atan2(t.StartX - t.HoleX, t.StartZ - t.HoleZ); strength = 0.7f; break;
                }
                default: continue;
            }
            var below = BelowIn(t.Nest) + BelowIn(t.Second); var size = MathF.Max(0, td.HeaveSize) * Math.Clamp(MathF.Sqrt(below / 30f), 0.6f, 1.8f); if (size <= 0) continue;
            var watched = sight.Watched(x, z); _heaveWatched[_heavesN] = watched; _heaves[_heavesN++] = new HeaveView(x, z, size, way, strength);
            if (watched && t.State != TunnelWaiting) _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, x, z, 0, new System.Numerics.Vector3(MathF.Sin(way), 0, MathF.Cos(way)), size)); // From level: a heave on the move (EffectsPart; heaveRumble). Waiting, the hole's own heave says it
        }
    }

    /// <summary>Every tick, before the bodies move: for each bug that comes up out of an open hole this tick, earth thrown up at the mouth (a Heave of the largest What: EffectsPart).
    /// Only where somebody of ours watches the hole.</summary>
    private void PourDust()
    {
        foreach (ref readonly var t in _hive.Tunnels.AsSpan())
        {
            if (t.State != TunnelOpen || !_w!.Sight.Watched(t.HoleX, t.HoleZ)) continue; var up = false;
            foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second]) { if ((uint)nest >= (uint)_houses.Length) continue; var h = _houses[nest]; for (var i = h.First; i < h.First + h.Count && !up; i++) { ref readonly var b = ref _b[i]; up = b.Gone && b.Under == 1 && b.Act != Act.Dead; } }
            if (up) _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, ushort.MaxValue, t.HoleX, t.HoleZ, 0, default, MathF.Max(0.5f, Td.Hole) * 0.35f));
        }
    }

    /// <summary>The heaves our side sees now: only over ground somebody of ours watches (the window's "show all": every one). Unwatched, a tunnel is at most a tremor mark.</summary>
    public int CopyHeaves(Span<HeaveView> into) { var n = 0; for (var k = 0; k < _heavesN && n < into.Length; k++) if (_heaveWatched[k] || ShowAll) into[n++] = _heaves[k]; return n; }

    /// <summary>A nest that rides this tunnel: alive (some of it, above or below), still the Hive's and not wild.</summary>
    private bool RidesTunnel(int nest) => (uint)nest < (uint)_houses.Length && _houses[nest].Used > 0 && !Wild(_houses[nest]) && _hive.PlaceOf[nest] >= 0 && !Empty(_houses[nest].First, _houses[nest].Count);
    /// <summary>Its bodies alive, above or below.</summary>
    private int AliveIn(int nest) { if ((uint)nest >= (uint)_houses.Length) return 0; var h = _houses[nest]; var n = 0; for (var i = h.First; i < h.First + h.Count; i++) if (_b[i].Act != Act.Dead) n++; return n; }
    /// <summary>Its bodies still underground, waiting to come out.</summary>
    private int BelowIn(int nest) { if ((uint)nest >= (uint)_houses.Length) return 0; var h = _houses[nest]; var n = 0; for (var i = h.First; i < h.First + h.Count; i++) if (_b[i].Act != Act.Dead && _b[i].Gone && _b[i].Under != 0) n++; return n; }

    /// <summary>Whether this nest is underground in a tunnel now (held, or waiting its turn to come out): it is away, not dead.</summary>
    private bool Held(int nest) { foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State is TunnelDigging or TunnelWaiting or TunnelOpen or TunnelFallen && (t.Nest == nest || t.Second == nest)) return true; return false; }

    /// <summary>Walking to where it goes down. Once there (or after ten minutes), going down is decided: it lands after hive.delay, when the hand allows.</summary>
    private void TunnelGoes(ref Tunnel t, int k)
    {
        if (!RidesTunnel(t.Nest)) { if (t.Second >= 0 && RidesTunnel(t.Second)) { t.Nest = t.Second; t.Second = -1; } else { EndTunnel(ref t, "the nest that was to tunnel is gone"); return; } } if (t.Second >= 0 && !RidesTunnel(t.Second)) t.Second = -1;
        var h = _houses[t.Nest]; var close = (h.X - t.StartX) * (h.X - t.StartX) + (h.Z - t.StartZ) * (h.Z - t.StartZ) < 45 * 45; var there = close || (_tick - t.Since) * Dt > 600; if (!there || On(CheatKind.CommandBugs)) return;
        if (!close && t.Due == 0 && h.Able > 0) { t.StartX = h.X; t.StartZ = h.Z; } // it never got there: it goes down where it stands
        if (t.Due == 0) { t.Due = _tick + DelayTicks; return; } if (_tick < t.Due || !SeatLand()) return; TunnelDown(ref t, k);
    }

    /// <summary>The nests go underground where they stand, the way is planned, and the head starts digging.</summary>
    private void TunnelDown(ref Tunnel t, int k)
    {
        if (t.Paid > 0 && !Pay(Side.Bugs, new Cost(0, 0, 0, t.Paid))) { EndTunnel(ref t, "not food enough for the tunnel"); return; }
        TakeUnder(t.Nest); TakeUnder(t.Second); var r = Td.Hole * 0.8f; _g.Crater(t.StartX, t.StartZ, r); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, t.StartX, t.StartZ, 0, default, r));
        t.X = t.StartX; t.Z = t.StartZ; t.State = TunnelDigging; t.Since = _tick; t.Due = 0; t.Dug = 0; PlanTunnel(ref t, k, t.X, t.Z, t.AimX, t.AimZ);
        Think($"A nest goes underground and digs{(t.Under ? " towards their men" : "")}: {WayLeft(ref t, k):F0} m to go", t.X, t.Z);
    }

    /// <summary>Every body of the nest that stands goes down: whatever it carried is dropped, riders get off, and it waits underground until the hole opens (Under -1: held).</summary>
    private void TakeUnder(int nest)
    {
        if ((uint)nest >= (uint)_houses.Length) return; var h = _houses[nest];
        for (var i = h.First; i < h.First + h.Count; i++)
        {
            ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone) continue; if (b.Carries >= 0) Put(i); b.Load = 0; b.Many = 0; b.Riding = false; b.Carrier = -1; b.Climb = 0; b.InTrench = false; b.Threat = -1; b.VX = b.VZ = 0; b.Gone = true; b.Under = -1;
            ref var task = ref _task[i]; if (task.Duty is Duty.Fetch or Duty.Carry) { task.Duty = Duty.Attack; task.Other = -1; }
        }
    }

    /// <summary>Metres left along its way.</summary>
    private float WayLeft(ref Tunnel t, int k)
    {
        var m = _hive; float x = t.X, z = t.Z, sum = 0; for (var w = t.Way; w < t.Ways; w++) { float wx = m.TunnelWayX[k * HiveMind.TunnelWays + w], wz = m.TunnelWayZ[k * HiveMind.TunnelWays + w]; sum += MathF.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z)); x = wx; z = wz; } return sum;
    }

    /// <summary>The way from here to the aim: round the ends of every fence it knows (tunnel.clear beyond the band), at most six turning points. A closed ring, or no way round in six:
    /// it comes up outside the band. Not beneath: the end is pulled back along the way until it is outside the reach it knows (<see cref="OutOfReach"/>).</summary>
    private void PlanTunnel(ref Tunnel t, int k, float fx, float fz, float ax, float az)
    {
        var m = _hive; var at = k * HiveMind.TunnelWays; var n = 0; float px = fx, pz = fz;
        while (true)
        {
            var band = KnownBandAcross(px, pz, ax, az); if (band < 0) break;
            if (n >= HiveMind.TunnelWays - 1 || !WayRound(band, ax, az, out var wx, out var wz, out var ux, out var uz, out var toward)) { (ax, az) = ShortOfBand(px, pz, ax, az, band); Think("A fence it knows closes the way: it will come up outside it", ax, az); break; }
            // Fence track (wave 5): the way round an end turns at two corners of a square beyond it, on this side and then on the aim's, so neither leg cuts the end of the band
            // (a straight leg from here to the point beyond the end clipped the last post's band, and the head gave up there).
            // Review: where the fence bends (an L, three sides of a box) the way first follows it on the head's side, a turning point outside each bend, and the square is turned by
            // the END stretch (ux, uz: out of the end), not the stretch crossed (whose sideways pointed back along the end stretch and put the first corner on the end post).
            float nx = -uz, nz = ux, o = _d.Fence.BandHalf + Td.Clear, ex = wx - ux * o, ez = wz - uz * o; var side = HeadSide(band, toward, px, pz);
            n = Bends(band, toward, side, o, at, n, HiveMind.TunnelWays - 3);
            float here = side, there = (ax - ex) * nx + (az - ez) * nz;
            if (n + 2 <= HiveMind.TunnelWays - 1 && (here < 0) != (there < 0)) { var sp = here < 0 ? -o : o; m.TunnelWayX[at + n] = wx + nx * sp; m.TunnelWayZ[at + n] = wz + nz * sp; n++; wx -= nx * sp; wz -= nz * sp; }
            m.TunnelWayX[at + n] = wx; m.TunnelWayZ[at + n] = wz; n++; px = wx; pz = wz;
        }
        m.TunnelWayX[at + n] = ax; m.TunnelWayZ[at + n] = az; n++; t.Ways = n; t.Way = 0;
        if (t.Under) return;
        // Not beneath: walk back from the aim, ten metres at a time along the way, to the first place out of their reach.
        for (var w = n - 1; w >= 0; w--)
        {
            float bx = m.TunnelWayX[at + w], bz = m.TunnelWayZ[at + w], cx = w > 0 ? m.TunnelWayX[at + w - 1] : fx, cz = w > 0 ? m.TunnelWayZ[at + w - 1] : fz; var len = MathF.Sqrt((bx - cx) * (bx - cx) + (bz - cz) * (bz - cz));
            for (var s = 0f; s <= len; s += 10)
            {
                float x = bx + (cx - bx) * (len > 0 ? s / len : 0), z = bz + (cz - bz) * (len > 0 ? s / len : 0); if (!OutOfReach(x, z)) continue;
                m.TunnelWayX[at + w] = x; m.TunnelWayZ[at + w] = z; t.Ways = w + 1; return;
            }
        }
        m.TunnelWayX[at] = fx; m.TunnelWayZ[at] = fz; t.Ways = 1; // nowhere on the way is out of their reach: it comes up where it went down
    }

    /// <summary>The head digs on for a second. A fence it didn't know stops it (it feels the thumping, knows those posts now, and plans again from here). Beneath: every two seconds it
    /// feels for footsteps within tunnel.feel and steers to the nearest. At the end of its way it stops; the hole is decided (it waits hive.delay and tunnel.warn while the ground heaves).</summary>
    private void DigOn(ref Tunnel t, int k)
    {
        if (!RidesTunnel(t.Nest) && !RidesTunnel(t.Second)) { EndTunnel(ref t, "the nests in the tunnel are gone"); return; }
        var m = _hive; var td = Td; var at = k * HiveMind.TunnelWays;
        if (t.Under && (_tick - t.Since) % 40 < 20 && Footsteps(t.X, t.Z, td.Feel, out var fx, out var fz)) { var w = Math.Clamp(t.Ways - 1, 0, HiveMind.TunnelWays - 1); m.TunnelWayX[at + w] = fx; m.TunnelWayZ[at + w] = fz; t.Way = Math.Min(t.Way, w); t.Ways = w + 1; }
        var step = MathF.Max(0, td.Speed); while (t.Way < t.Ways && step > 0)
        {
            float wx = m.TunnelWayX[at + t.Way], wz = m.TunnelWayZ[at + t.Way], dx = wx - t.X, dz = wz - t.Z, d = MathF.Sqrt(dx * dx + dz * dz); var go = MathF.Min(step, d); float nx = t.X + (d > 0 ? dx / d * go : 0), nz = t.Z + (d > 0 ? dz / d * go : 0);
            if (go > 0 && BandBlocks(t.X, t.Z, nx, nz))
            {
                if (t.Blocked) { Arrives(ref t, "Its tunnel can't get past a fence: it comes up here"); return; } t.Blocked = true; var known = FeelThumping(t.X, t.Z);
                Think($"Underground it feels thumping ahead: {(known > 0 ? "a fence it didn't know" : "something it can't get under")}. It digs round", t.X, t.Z); PlanTunnel(ref t, k, t.X, t.Z, t.AimX, t.AimZ); return;
            }
            t.Blocked = false; t.X = nx; t.Z = nz; t.Dug += go; step -= go; if (go >= d) t.Way++;
        }
        if (t.Way < t.Ways) return;
        if (t.Under && Footsteps(t.X, t.Z, td.Feel, out var ux, out var uz) && (ux - t.X) * (ux - t.X) + (uz - t.Z) * (uz - t.Z) > td.OpenWithin * td.OpenWithin) { var w = Math.Clamp(t.Ways - 1, 0, HiveMind.TunnelWays - 1); m.TunnelWayX[at + w] = ux; m.TunnelWayZ[at + w] = uz; t.Way = w; t.Ways = w + 1; return; } // they moved: follow
        Arrives(ref t, t.Under ? Footsteps(t.X, t.Z, td.Feel, out _, out _) ? "Underground it feels their footsteps overhead: the ground heaves beneath their men" : "Its tunnel is where their men were, but it feels no footsteps: the ground heaves" : "Its tunnel is out of their reach: the ground heaves");
    }

    /// <summary>The head stops here: the bug hole stands at once (it can be shot and shelled while the ground heaves), and the opening waits hive.delay and tunnel.warn.</summary>
    private void Arrives(ref Tunnel t, string why)
    {
        t.State = TunnelWaiting; t.Since = _tick; t.HoleX = t.X; t.HoleZ = t.Z; t.Due = _tick + Math.Max(DelayTicks, (int)MathF.Round(MathF.Max(0, Td.Warn) * ISimView.TicksPerSecond));
        var hole = Place(BuildingKind("bug_hole"), t.HoleX, t.HoleZ, MathF.Atan2(t.AimX - t.HoleX, t.AimZ - t.HoleZ), 1); t.Hole = hole?.Number ?? -1; Think(why, t.HoleX, t.HoleZ);
    }

    /// <summary>Its hole, if it still stands.</summary>
    private Structure? HoleOf(in Tunnel t) => t.Hole < 0 ? null : Find(t.Hole);

    /// <summary>The ground heaves: each second a little higher, with a Heave happening (dust, and the sound track's heave). Then the hole opens, when the hand allows.</summary>
    private void Heaves(ref Tunnel t)
    {
        if (HoleOf(t) is { Ruin: true }) { FallsIn(ref t); return; } if (!RidesTunnel(t.Nest) && !RidesTunnel(t.Second)) { EndTunnel(ref t, "the nests in the tunnel are gone"); return; }
        var td = Td; var r = MathF.Max(0.5f, td.Hole); var left = Math.Max(0, (t.Due - _tick) / ISimView.TicksPerSecond); var rise = r * 0.25f / MathF.Max(1, td.Warn); // the ground rises a quarter of the hole's size over the warning
        if ((_tick - t.Since) * Dt <= MathF.Max(1, td.Warn)) { _g.Mound(t.HoleX, t.HoleZ, r * 1.4f, rise); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, t.HoleX, t.HoleZ, 0, new System.Numerics.Vector3(0, rise, 0), r * 1.4f)); } // it rises only for tunnel.warn seconds, however long the opening waits
        _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, (ushort)left, t.HoleX, t.HoleZ, 0, default, r));
        if (_tick < t.Due || On(CheatKind.CommandBugs) || !SeatLand()) return; OpenHole(ref t);
    }

    /// <summary>The hole breaks open: a crater (it obeys the ground's floor), and every body below comes out in turn, tunnel.pour a second, through <see cref="ComesOut"/>.</summary>
    private void OpenHole(ref Tunnel t)
    {
        var td = Td; var r = MathF.Max(0.5f, td.Hole); _g.Crater(t.HoleX, t.HoleZ, r); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, t.HoleX, t.HoleZ, 0, default, r));
        _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, t.HoleX, t.HoleZ, 0, new System.Numerics.Vector3(0, 1, 0), r)); // From up: it breaks open now
        var gap = ISimView.TicksPerSecond / MathF.Max(0.05f, td.Pour); var n = 0; foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second])
        {
            if ((uint)nest >= (uint)_houses.Length) continue; var h = _houses[nest]; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead || !b.Gone || b.Under >= 0) continue; b.Under = 1 + (int)(n++ * gap); }
        }
        t.State = TunnelOpen; t.Since = _tick; t.Sent = false; t.AtOpen = AliveIn(t.Nest) + AliveIn(t.Second); t.Lost = 0;
        Think($"A bug hole opens: {n} bugs pour out{(t.Under ? " beneath their men" : "")}", t.HoleX, t.HoleZ);
        if (_w!.Sight.Watched(t.HoleX, t.HoleZ)) { Tell(NewsKind.Bad, "Bugs are breaking out of the ground", t.HoleX, t.HoleZ); if (t.Under) Used(Lesson.Beneath, "The bugs come up beneath our men now", t.HoleX, t.HoleZ); }
    }

    /// <summary>Pouring out. The nests are sent at the aim as soon as the first of them stand (that order was part of the opening). The hole falls in if it is brought down.</summary>
    private void Pours(ref Tunnel t)
    {
        if (HoleOf(t) is { Ruin: true }) { FallsIn(ref t); return; } CountBreach(ref t); SendOut(ref t);
        if (BelowIn(t.Nest) + BelowIn(t.Second) == 0) { t.State = TunnelSpent; Think("Every bug is out of the hole", t.HoleX, t.HoleZ); }
    }

    private void SendOut(ref Tunnel t)
    {
        if (t.Sent) return; foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second]) if ((uint)nest < (uint)_houses.Length && _houses[nest].Able == 0 && BelowIn(nest) > 0) return; // each nest that rides it has some out
        foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second]) if ((uint)nest < (uint)_houses.Length && _houses[nest].Able > 0) { var (x, z) = Quarry(ref t, _houses[nest]); GiveHouse(_houses[nest], new Told(OrderKind.Attack, 0, x, z)); SetDoing(nest, HiveMind.Attacking); }
        t.Sent = true;
    }

    /// <summary>What a nest out of the hole goes for: the nearest of ours it has seen lately within hive.eyes of it, else what the tunnel came for.</summary>
    private (float, float) Quarry(ref Tunnel t, Household h) => MenNear(h.X, h.Z, _d.Hive.Eyes, Fresh, out var x, out var z) > 0 ? (x, z) : (t.AimX, t.AimZ);

    /// <summary>Its bugs killed since the hole opened, while they fight for the aim: what teaches it to come up beneath (lesson "beneath": hive.json breachLost).</summary>
    private void CountBreach(ref Tunnel t)
    {
        var lost = Math.Max(0, t.AtOpen - AliveIn(t.Nest) - AliveIn(t.Second)); if (lost > t.Lost) { _hive.BreachLost += lost - t.Lost; t.Lost = lost; }
    }

    /// <summary>Out and fighting. After tunnel.lasts seconds, or when they are spent, the raid goes home; the hole stays, the Hive's to use again.</summary>
    private void RaidOn(ref Tunnel t)
    {
        SendOut(ref t); CountBreach(ref t); var left = AliveIn(t.Nest) + AliveIn(t.Second);
        if ((_tick - t.Since) * Dt < Td.Lasts && left > t.AtOpen * 0.25f) { if ((_tick - t.Since) % 100 < 20 && !On(CheatKind.CommandBugs)) foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second]) if ((uint)nest < (uint)_houses.Length && _houses[nest].Able > 0 && !Wild(_houses[nest])) { var (x, z) = Quarry(ref t, _houses[nest]); Send(_houses[nest], x, z); } return; } // every five seconds: after what it sees
        foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second]) if ((uint)nest < (uint)_houses.Length && _hive.Doing[nest] == HiveMind.Attacking && !(_hive.Now?.Nests.Contains(nest) ?? false)) GoHome(_houses[nest]);
        EndTunnel(ref t, $"The tunnel raid is over: {t.Lost} of {t.AtOpen} lost");
    }

    /// <summary>The hole is brought down: the tunnel falls in. tunnel.crushed of those still below die (blasts killed them: the arms race sees it); the rest go back and come out at home.</summary>
    private void FallsIn(ref Tunnel t)
    {
        var td = Td; var below = BelowIn(t.Nest) + BelowIn(t.Second); var crush = (int)MathF.Round(below * Math.Clamp(td.Crushed, 0, 1)); var crushed = 0;
        foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second])
        {
            if ((uint)nest >= (uint)_houses.Length) continue; var h = _houses[nest]; for (var i = h.First; i < h.First + h.Count; i++)
            {
                ref var b = ref _b[i]; if (b.Act == Act.Dead || !b.Gone || b.Under == 0) continue;
                if (crushed < crush) { crushed++; b.X = t.HoleX; b.Z = t.HoleZ; Tally.ByBlast++; Kill(i, default, 0, 0); b.Gone = true; var dead = _hive.Dead; if (dead.Count > 0 && dead[^1] == i) { dead.RemoveAt(dead.Count - 1); _hive.DeadBy.RemoveAt(_hive.DeadBy.Count - 1); } continue; }
                b.Under = 200 + b.Dice.Below(100); // back along the tunnel; they come out at home (ComesOut)
            }
        }
        var r = MathF.Max(0.5f, td.Hole) * 1.6f; _g.Crater(t.HoleX, t.HoleZ, r); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, t.HoleX, t.HoleZ, 0, default, r));
        if (t.State == TunnelOpen) CountBreach(ref t); _hive.BreachLost += crushed; t.State = TunnelFallen; t.Since = _tick;
        Think($"Its tunnel fell in: {crushed} crushed, {below - crushed} go back home", t.HoleX, t.HoleZ); if (_w!.Sight.Watched(t.HoleX, t.HoleZ)) Tell(NewsKind.Good, "A bug tunnel has fallen in", t.HoleX, t.HoleZ);
    }

    /// <summary>Fallen in: waits until those who went back are out at home, then sends them to their places.</summary>
    private void FellIn(ref Tunnel t)
    {
        if (BelowIn(t.Nest) + BelowIn(t.Second) > 0 && (_tick - t.Since) * Dt < 60) return;
        foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second]) if ((uint)nest < (uint)_houses.Length && _houses[nest].Able > 0 && !(_hive.Now?.Nests.Contains(nest) ?? false)) GoHome(_houses[nest]);
        t.State = TunnelFree;
    }

    /// <summary>The tunnel is given up or done; any nest still held comes out at home.</summary>
    private void EndTunnel(ref Tunnel t, string why)
    {
        foreach (var nest in (ReadOnlySpan<int>)[t.Nest, t.Second])
        {
            if ((uint)nest >= (uint)_houses.Length) continue; var h = _houses[nest]; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Act != Act.Dead && b.Gone && b.Under < 0) b.Under = 1 + b.Dice.Below(200); }
            if (t.State == TunnelGoing && h.Able > 0 && _hive.Doing[nest] == HiveMind.Attacking) GoHome(h);
        }
        if (t.State != TunnelSpent) Think(t.State == TunnelGoing ? $"No tunnel after all: {why}" : $"Tunnel given up: {why}", t.X, t.Z); else Think(why, t.HoleX, t.HoleZ); t = default;
    }

    // ---- Its two new senses.

    /// <summary>Underground: the nearest of ours on foot or wheels within so far of the head (footsteps; the true place, but only within tunnel.feel).</summary>
    private bool Footsteps(float x, float z, float far, out float fx, out float fz)
    {
        fx = x; fz = z; var bd = far * far; var found = false; for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (!b.Able) continue; var d = (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z); if (d < bd) { bd = d; fx = b.X; fz = b.Z; found = true; } } return found;
    }

    /// <summary>A head that ran into a fence feels the thumping: the posts of working bands within reach of it become known. How many fence buildings it learnt.</summary>
    private int FeelThumping(float x, float z)
    {
        var f = _w!.Fence; var near = _d.Fence.BandHalf + Td.Clear + MathF.Max(1, Td.Speed) * 2; var n = 0;
        for (var k = 0; k < f.Count; k++) { ref readonly var b = ref f.Bands[k]; if (!b.Working || SegmentGap(x, z, x, z, b.AX, b.AZ, b.BX, b.BZ) > near || KnowsBuilding(b.Building)) continue; if (Find(b.Building) is { } s) { Know(s); n++; } } return n;
    }

    /// <summary>Every two seconds: a working thump post is loud. One within tunnel.heard of a place of the Hive, a nest's eyes or a tunnel's head is known from then on.</summary>
    private void HearPosts()
    {
        var f = _w!.Fence; if (f.Count == 0) return; var far = Td.Heard * Td.Heard; var last = -1;
        for (var k = 0; k < f.Count; k++)
        {
            ref readonly var b = ref f.Bands[k]; if (!b.Working || b.Building == last) continue; if (KnowsBuilding(b.Building)) { last = b.Building; continue; }
            if (!HeardFrom(b.AX, b.AZ, far) && !HeardFrom(b.BX, b.BZ, far)) continue; if (Find(b.Building) is { } s) { Know(s); last = b.Building; Think("It hears a thump post: a fence stands here", b.AX, b.AZ); }
        }
    }

    private bool HeardFrom(float x, float z, float far)
    {
        foreach (var p in _hive.Places) if (p.State == HivePlace.Standing && (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < far) return true;
        for (var k = 0; k < _eyeR.Length; k++) { if (_eyeR[k] <= 0) continue; var h = _houses[k]; if ((h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) < far) return true; }
        foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State == TunnelDigging && (t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z) < far) return true; return false;
    }

    private bool KnowsBuilding(int number) { foreach (var k in _hive.Buildings) if (k.Number == number) return !k.Gone; return false; }

    // ---- Fences it knows, and the way round them.

    /// <summary>The first working band it knows (nearest the start) that the straight way from (px, pz) to (qx, qz) passes through, or -1.</summary>
    private int KnownBandAcross(float px, float pz, float qx, float qz)
    {
        var f = _w!.Fence; var half = _d.Fence.BandHalf; var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < f.Count; k++)
        {
            ref readonly var b = ref f.Bands[k]; if (!b.Working || SegmentGap(px, pz, qx, qz, b.AX, b.AZ, b.BX, b.BZ) >= half || !KnowsBuilding(b.Building)) continue; var d = SegmentGap(px, pz, px, pz, b.AX, b.AZ, b.BX, b.BZ); if (d < bd) { bd = d; best = k; }
        }
        return best;
    }

    /// <summary>The way round a band: along the fence it knows to its nearer open end (where no working band it knows goes on), then tunnel.clear beyond the band. False: a closed ring.</summary>
    private bool WayRound(int band, float ax, float az, out float wx, out float wz, out float dx, out float dz, out bool toward)
    {
        wx = ax; wz = az; dx = 1; dz = 0; toward = true; var best = float.MaxValue; var found = false; var out1 = _d.Fence.BandHalf + Td.Clear;
        foreach (var toB in (ReadOnlySpan<bool>)[true, false])
        {
            if (!AlongFence(band, toB, out var ex, out var ez, out var ux, out var uz, out var len)) continue; float x = ex + ux * out1, z = ez + uz * out1; var cost = len + MathF.Sqrt((x - ax) * (x - ax) + (z - az) * (z - az));
            if (cost < best) { best = cost; wx = x; wz = z; dx = ux; dz = uz; toward = toB; found = true; }
        }
        return found;
    }

    /// <summary>Which side of a band the head is on, walking it towards its B end (toB) or its A end: -1 right, 1 left. The same side all along the fence it follows.</summary>
    private float HeadSide(int band, bool toB, float px, float pz)
    {
        ref readonly var b = ref _w!.Fence.Bands[band]; float ix = toB ? b.AX : b.BX, iz = toB ? b.AZ : b.BZ, dx = (toB ? b.BX : b.AX) - ix, dz = (toB ? b.BZ : b.AZ) - iz;
        return (px - ix) * -dz + (pz - iz) * dx < 0 ? -1 : 1;
    }

    /// <summary>Review (fence): turning points outside each bend of the fence it follows from a band to its end, on the head's side, so far from both stretches; written from n,
    /// at most up to most. Straight joins (the posts of one line) need none. As <see cref="AlongFence"/> walks it. The new n.</summary>
    private int Bends(int start, bool toB, float side, float o, int at, int n, int most)
    {
        var f = _w!.Fence; var m = _hive; var cur = start;
        for (var guard = 0; guard < 128 && n < most; guard++)
        {
            ref readonly var b = ref f.Bands[cur]; float ox = toB ? b.BX : b.AX, oz = toB ? b.BZ : b.AZ, dx = ox - (toB ? b.AX : b.BX), dz = oz - (toB ? b.AZ : b.BZ), l = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)); dx /= l; dz /= l;
            var next = -1; var nextToB = true; for (var j = 0; j < f.Count; j++)
            {
                if (j == cur) continue; ref readonly var q = ref f.Bands[j]; if (!q.Working || !KnowsBuilding(q.Building)) continue;
                if ((q.AX - ox) * (q.AX - ox) + (q.AZ - oz) * (q.AZ - oz) < 4) { next = j; nextToB = true; break; } if ((q.BX - ox) * (q.BX - ox) + (q.BZ - oz) * (q.BZ - oz) < 4) { next = j; nextToB = false; break; }
            }
            if (next < 0 || next == start) break;
            ref readonly var c = ref f.Bands[next]; float ex = (nextToB ? c.BX : c.AX) - ox, ez = (nextToB ? c.BZ : c.AZ) - oz, el = MathF.Max(0.01f, MathF.Sqrt(ex * ex + ez * ez)); ex /= el; ez /= el;
            if (dx * ex + dz * ez < 0.985f) // a bend: the point o from both stretches, on the head's side
            {
                float n1x = -dz, n1z = dx, n2x = -ez, n2z = ex, k = side * o / MathF.Max(0.3f, 1 + n1x * n2x + n1z * n2z);
                m.TunnelWayX[at + n] = ox + (n1x + n2x) * k; m.TunnelWayZ[at + n] = oz + (n1z + n2z) * k; n++;
            }
            cur = next; toB = nextToB;
        }
        return n;
    }

    /// <summary>Follows the fence from a band towards one end, band to band where they meet (2 m), to where it ends or has a gap. Out: the end, the way out of it, metres along. False: it came round to where it began.</summary>
    private bool AlongFence(int start, bool toB, out float ex, out float ez, out float ux, out float uz, out float len)
    {
        var f = _w!.Fence; var cur = start; len = 0; ex = ez = ux = uz = 0;
        for (var guard = 0; guard < 128; guard++)
        {
            ref readonly var b = ref f.Bands[cur]; float ox = toB ? b.BX : b.AX, oz = toB ? b.BZ : b.AZ, ix = toB ? b.AX : b.BX, iz = toB ? b.AZ : b.BZ, l = MathF.Max(0.01f, MathF.Sqrt((ox - ix) * (ox - ix) + (oz - iz) * (oz - iz))); len += l;
            var next = -1; var nextToB = true; for (var j = 0; j < f.Count; j++)
            {
                if (j == cur) continue; ref readonly var o = ref f.Bands[j]; if (!o.Working || !KnowsBuilding(o.Building)) continue;
                if ((o.AX - ox) * (o.AX - ox) + (o.AZ - oz) * (o.AZ - oz) < 4) { next = j; nextToB = true; break; } if ((o.BX - ox) * (o.BX - ox) + (o.BZ - oz) * (o.BZ - oz) < 4) { next = j; nextToB = false; break; }
            }
            if (next < 0) { ex = ox; ez = oz; ux = (ox - ix) / l; uz = (oz - iz) / l; return true; }
            if (next == start) return false; cur = next; toB = nextToB;
        }
        return false;
    }

    /// <summary>Where it comes up when a band it can't go round lies across its way: tunnel.clear short of the band, on its own side.</summary>
    private (float, float) ShortOfBand(float px, float pz, float qx, float qz, int band)
    {
        ref readonly var b = ref _w!.Fence.Bands[band]; var keep = _d.Fence.BandHalf + Td.Clear; float dx = qx - px, dz = qz - pz, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 1) return (px, pz); dx /= len; dz /= len;
        for (var s = 0f; s <= len; s += 5) if (SegmentGap(px + dx * s, pz + dz * s, px + dx * s, pz + dz * s, b.AX, b.AZ, b.BX, b.BZ) < keep) return (px + dx * MathF.Max(0, s - 5), pz + dz * MathF.Max(0, s - 5)); return (px, pz);
    }

    /// <summary>The least distance between two pieces of line on the ground (0 when they cross).</summary>
    internal static float SegmentGap(float ax, float az, float bx, float bz, float cx, float cz, float dx, float dz)
    {
        static float Cross(float ox, float oz, float px, float pz, float qx, float qz) => (px - ox) * (qz - oz) - (pz - oz) * (qx - ox);
        float d1 = Cross(cx, cz, dx, dz, ax, az), d2 = Cross(cx, cz, dx, dz, bx, bz), d3 = Cross(ax, az, bx, bz, cx, cz), d4 = Cross(ax, az, bx, bz, dx, dz);
        if ((d1 > 0) != (d2 > 0) && (d3 > 0) != (d4 > 0) && d1 != 0 && d2 != 0 && d3 != 0 && d4 != 0) return 0;
        return MathF.Min(MathF.Min(ToSegment(ax, az, cx, cz, dx, dz), ToSegment(bx, bz, cx, cz, dx, dz)), MathF.Min(ToSegment(cx, cz, ax, az, bx, bz), ToSegment(dx, dz, ax, az, bx, bz)));
        static float ToSegment(float px, float pz, float ax, float az, float bx, float bz) { float ex = bx - ax, ez = bz - az, l = ex * ex + ez * ez; var t = l > 0 ? Math.Clamp(((px - ax) * ex + (pz - az) * ez) / l, 0, 1) : 0; float x = ax + ex * t - px, z = az + ez * t - pz; return MathF.Sqrt(x * x + z * z); }
    }

    // ---- Where bugs come out (ComesOut, any thread: reads only).

    /// <summary>Where a body of this nest comes out: at the hole of the tunnel it rides while it pours, else at home. And the way it faces.</summary>
    private bool TunnelMouth(int nest, out float x, out float z, out float yaw)
    {
        foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State == TunnelOpen && (t.Nest == nest || t.Second == nest)) { x = t.HoleX; z = t.HoleZ; yaw = MathF.Atan2(t.AimX - t.HoleX, t.AimZ - t.HoleZ); return true; }
        x = z = yaw = 0; return false;
    }

    /// <summary>For tools and tests: the tunnels now (state, where the head and hole are, how many ride it below).</summary>
    internal int CopyTunnels(Span<Tunnel> into) { var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State != TunnelFree && n < into.Length) into[n++] = t; return n; }
}
