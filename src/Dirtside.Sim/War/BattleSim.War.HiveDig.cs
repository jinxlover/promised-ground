using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Bug tunnels and bug holes (Build 4, item 9; v0.1.2 bugs W1, B3 2; the owner: "The Tunnel bug burrows in itself and comes up at the far end", leaving "a permanent pair of bug holes.
// Bugs that go in come out the other end after a few seconds").
// - Digging: the Hive sends the nearest free Tunnel bug (Role.Bier, shown "Tunnel bug") to where it goes under (a lone bug hole it holds there, re-used, else the open ground). Out of the
//   Hive's circle the order travels with a Psybug (BattleSim.War.HiveMail.cs). There it burrows (Act.Burrow, HappeningKind.Burrowed What 0): hole A opens at its feet and it is underground.
//   The head travels at tunnel.speed with the moving heave over it (MovingHeaves); our side feels rough tremor marks (a listening post hears it closer: BattleSim.War.Sight.cs).
//   Where it comes up (within tunnel.reach of A) the ground heaves for tunnel.warn seconds and hole B already stands, so it can be shelled: blown in then, the Tunnel bug dies with the
//   chance tunnel.crushed, else it turns back and comes up at A. Then B opens and it climbs out (Emerge, Burrowed What 1): the two holes are joined for good (Structure.Pair).
//   Killed underground, hole A stays a lone hole.
// - Where B comes up: before the lesson "beneath", tunnel.outside metres beyond the reach it knows we have there (HiveMind.ReachAt, recorded by Stung), and never less than the longest
//   small-arms reach in weapons.json. Once it knows "beneath", with chance tunnel.underChance it comes up right under men it saw lately, steering after their footsteps.
// - Going through: any of its nests may go in at either hole of a pair and comes out of the other tunnel.through seconds later, both ways (a fixed ring of tunnel.inside bodies a pair).
//   NestRoute picks a chain of pairs when an order lands, if it saves tunnel.saves of the walk (a small search over at most 48 holes in fixed arrays, never each tick).
// - Closing (v0.1.1 rules, BattleSim.War.BugRules.cs): Engineers fill a hole, or hole.blast of explosives caves it in. That cuts the pair: bodies inside come out of the other end (blown:
//   tunnel.crushed of them die); the other hole stays a lone hole a Tunnel bug may burrow from later. Both closed at once: those inside die. Our men never go into a tunnel.
// FAIR (the hive-fair rule): every step it decides passes the Hive's seat; it digs towards what it knows (its own copy). One thread (StepHive: tunnels once a second, the pairs every tick).
// Nothing here allocates while it runs.
public sealed partial class BattleSim
{
    private const byte TunnelFree = 0, TunnelDigging = 1, TunnelWaiting = 2, TunnelOpen = 3, TunnelFallen = 5, TunnelGoing = 6;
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
        var m = _hive; if (m.Mind.At.Length == 0 || _w is null) return; if (m.ReachAt.Length != m.Mind.At.Length) m.ReachAt = new float[m.Mind.At.Length]; var s = _w.Squares.At(x, z); if (far > m.ReachAt[s]) m.ReachAt[s] = far;
    }

    /// <summary>The reach it believes we have round here: the longest it was hurt from within three squares (768 m), never less than the longest small-arms reach.</summary>
    private float KnownReach(float x, float z)
    {
        var reach = FirstReach(); var m = _hive; if (m.ReachAt.Length == 0) return reach; var q = _w!.Squares; int cx = Math.Clamp((int)((x + _g.Half) / Squares.Size), 0, q.Side - 1), cz = Math.Clamp((int)((z + _g.Half) / Squares.Size), 0, q.Side - 1);
        for (var j = Math.Max(0, cz - 3); j <= Math.Min(q.Side - 1, cz + 3); j++) for (var i = Math.Max(0, cx - 3); i <= Math.Min(q.Side - 1, cx + 3); i++) reach = MathF.Max(reach, m.ReachAt[j * q.Side + i]); return reach;
    }

    /// <summary>Whether a hole here would be out of the reach it believes we have: no man of ours seen in the last two minutes, and nothing of ours it knows, within that reach plus tunnel.outside.</summary>
    private bool OutOfReach(float x, float z) { var far = KnownReach(x, z) + Td.Outside; return MenNear(x, z, far, 120 * ISimView.TicksPerSecond, out _, out _) == 0 && !NearKnown(x, z, far); }

    // ---- Holes.

    /// <summary>A bug hole by its Number and the place it had in the war's buildings: null once that place holds something else.</summary>
    private Structure? HoleAt(int slot, int number) { var list = _w!.Buildings; return (uint)slot < (uint)list.Count && list[slot].Number == number ? list[slot] : null; }
    private static bool IsOpenHole(Structure? s) => s is { Ruin: false, Built: >= 1 };
    /// <summary>A bug hole standing alone (not one end of a pair): a Tunnel bug may burrow from it.</summary>
    private bool LoneHole(Structure s) => s.Side == Side.Bugs && s.Stands && KindOf(s).Does == Purpose.BugHole && s.Pair < 0 && !HoleBusy(s.Number);
    private bool HoleBusy(int number) { foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State != TunnelFree && (t.HoleA == number || t.Hole == number)) return true; return false; }

    // ---- Starting a tunnel (the Hive's attacks call TunnelRaid; probes call TunnelFor).

    /// <summary>How many tunnels are walked to, dug or heaving now; how many pairs stand.</summary>
    private int TunnelsBusy() { var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State is TunnelGoing or TunnelDigging or TunnelWaiting) n++; return n; }
    private int PairsStanding() { var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State == TunnelOpen) n++; return n; }

    /// <summary>Where a tunnel towards (ax, az) starts: a lone bug hole it holds that is nearer the aim than (x, z) and no nearer than its reach, else (x, z) itself. From: the hole's number, or -1.</summary>
    private (float X, float Z, int From) TunnelStart(float x, float z, float ax, float az)
    {
        var best = -1; float bx = x, bz = z, bd = (x - ax) * (x - ax) + (z - az) * (z - az), least = KnownReach(ax, az) + Td.Outside; least *= least;
        foreach (var s in _w!.Buildings) { if (!LoneHole(s)) continue; var d = (s.X - ax) * (s.X - ax) + (s.Z - az) * (s.Z - az); if (d >= bd || d < least) continue; bd = d; bx = s.X; bz = s.Z; best = s.Number; }
        return (bx, bz, best);
    }

    /// <summary>The nearest free Tunnel bug to a place: of a nest of the Hive, not wild, not attacking, on no errand. -1: none.</summary>
    private int FreeBier(float x, float z)
    {
        var m = _hive; var best = -1; var bd = float.MaxValue;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || Wild(h) || (uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0 || m.Doing[h.I] is HiveMind.Attacking or HiveMind.Founding) continue;
            for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (b.Role != Role.Bier || !b.Able || Errand(i) != ErrandNone || b.Riding || BierBusy(i)) continue; var d = (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z); if (d < bd) { bd = d; best = i; } }
        }
        return best;
    }
    private bool BierBusy(int body) { foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State is TunnelGoing or TunnelDigging or TunnelWaiting && t.Bier == body) return true; return false; }

    /// <summary>A Tunnel bug is sent to dig from (sx, sz) (or the lone hole numbered from) towards (ax, az), at most tunnel.reach. True: it is under way. False: no slot, no Tunnel bug, too many
    /// pairs, or not food enough. Paid when it goes under: tunnel.digFood for each 100 m. With the lesson "beneath" it comes up beneath men seen near the aim lately, with chance tunnel.underChance.</summary>
    private bool DigTunnel(int bier, float sx, float sz, float ax, float az, int from = -1)
    {
        var td = Td; var m = _hive; if (td.Most <= 0 || (uint)bier >= (uint)_b.Length || TunnelsBusy() >= Math.Min(td.Most, HiveMind.TunnelsMost) || TunnelsBusy() + PairsStanding() >= Math.Min(Math.Max(0, td.Pairs), HiveMind.TunnelsMost)) return false;
        var k = -1; for (var n = 0; n < m.Tunnels.Length; n++) if (m.Tunnels[n].State == TunnelFree && m.InN[n] == 0) { k = n; break; } if (k < 0) return false;
        ref var b = ref _b[bier]; if (b.Role != Role.Bier || !b.Able || Errand(bier) != ErrandNone || BierBusy(bier)) return false; var h = _houses[b.Group]; if (Wild(h)) return false;
        float mx = 0, mz = 0; var under = Knows(Lesson.Beneath) && _dice.Chance(td.UnderChance) && MenNear(ax, az, 600, Fresh, out mx, out mz) > 0; if (under) { ax = mx; az = mz; }
        var length = MathF.Sqrt((sx - ax) * (sx - ax) + (sz - az) * (sz - az)); var reach = MathF.Max(50, td.Reach); if (length > reach) { ax = sx + (ax - sx) / length * reach; az = sz + (az - sz) / length * reach; length = reach; }
        var food = (int)MathF.Ceiling(length / 100 * MathF.Max(0, td.DigFood)); if (food > 0 && !CanPay(Side.Bugs, new Cost(0, 0, 0, food))) return false;
        int slotA = -1; if (from >= 0) foreach (var s in _w!.Buildings) if (s.Number == from && LoneHole(s)) { slotA = s.Slot; sx = s.X; sz = s.Z; break; }
        m.Tunnels[k] = new Tunnel { State = TunnelGoing, Bier = bier, BierId = b.Id, Nest = b.Group, HoleA = slotA >= 0 ? from : -1, SlotA = slotA, Hole = -1, SlotB = -1, Since = _tick, StartX = sx, StartZ = sz, X = sx, Z = sz, AimX = ax, AimZ = az, Under = under, Paid = food };
        // The order to dig: at once within the Hive's circle, else a Psybug carries it to the Tunnel bug's nest.
        if (HiveMinded || CircleAt(b.X, b.Z) == 0 || !Post(h, new Told(OrderKind.Move, 0, sx, sz), k)) m.Tunnels[k].Ordered = true; // v0.2.1: the person's word needs no messenger
        Think($"A Tunnel bug is sent to dig {length:F0} m from here{(under ? ", to come up beneath their men" : ", to come up outside their reach")} ({food} food)", sx, sz); return true;
    }

    /// <summary>A Tunnel bug digs from near (x, z) towards (ax, az): from a lone hole it holds on the way if there is one. True: one is under way.</summary>
    private bool TunnelFor(float x, float z, float ax, float az) { var (sx, sz, from) = TunnelStart(x, z, ax, az); var bier = FreeBier(sx, sz); return bier >= 0 && DigTunnel(bier, sx, sz, ax, az, from); }

    /// <summary>A new attack of two nests or more: with chance tunnel.share a Tunnel bug digs from where they gather towards the aim. Its strike goes through the pair once it stands (NestRoute).</summary>
    private bool TunnelRaid(HiveAttack a) { var td = Td; var share = td.Share + (td.Share > 0 && KnownWallAcross(a.GX, a.GZ, a.X, a.Z) ? MathF.Max(0, Wl.Under) : 0); /* v0.3.4 (v034-walls): under a wall it knows */ if (a.Nests.Count < 2 || share <= 0 || !_dice.Chance(Math.Clamp(share, 0, 1))) return false; return TunnelFor(a.GX, a.GZ, a.X, a.Z); }

    // ---- Each second.

    private void StepTunnels()
    {
        var m = _hive; if (m.PlaceOf.Length == 0) return;
        for (var k = 0; k < m.Tunnels.Length; k++)
        {
            ref var t = ref m.Tunnels[k]; switch (t.State)
            {
                case TunnelGoing: TunnelGoes(ref t, k); break;
                case TunnelDigging: DigOn(ref t, k); if (t.State is TunnelDigging or TunnelWaiting) FeelTunnel(ref t); break; // not once it is given up (t is cleared)
                case TunnelWaiting: Heaves(ref t); if (t.State == TunnelWaiting) FeelTunnel(ref t); break;
                case TunnelFallen: if (m.InN[k] == 0) t = default; break;
            }
        }
        MovingHeaves();
    }

    // ---- Build 5 (item 36, fog W2): the ground heaving over a tunnel as it travels. Look only: it never touches the ground or the liquid.

    [Save.Made("worked out again each second from the tunnels")] private readonly HeaveView[] _heaves = new HeaveView[HiveMind.TunnelsMost + HiveMind.SummonsMost]; // v0.3.2 (v032-bugs): and the summons' answers
    [Save.Made("worked out again each second from the tunnels")] private readonly bool[] _heaveWatched = new bool[HiveMind.TunnelsMost + HiveMind.SummonsMost];
    [Save.Made("worked out again each second from the tunnels")] private int _heavesN;

    /// <summary>Once a second: where the ground heaves over each tunnel: the Tunnel bug travelling its way, and waiting under the hole it comes up by, churning.
    /// Where somebody of ours watches, a Heave happening (From: the way it goes) carries the dust and the rumble.</summary>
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
                default: continue;
            }
            var size = MathF.Max(0, td.HeaveSize) * 0.8f; if (size <= 0) continue; // one Tunnel bug: about a nest's heave of old
            var watched = sight.Watched(x, z); _heaveWatched[_heavesN] = watched; _heaves[_heavesN++] = new HeaveView(x, z, size, way, strength);
            if (watched && t.State != TunnelWaiting) _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, x, z, 0, new System.Numerics.Vector3(MathF.Sin(way), 0, MathF.Cos(way)), size)); // From level: a heave on the move (EffectsPart; heaveRumble). Waiting, the hole's own heave says it
        }
        foreach (ref readonly var s in m.Summons.AsSpan()) if (_heavesN < _heaves.Length && SummonHeave(s, out var v)) { _heaveWatched[_heavesN] = sight.Watched(v.X, v.Z); _heaves[_heavesN++] = v; } // v0.3.2 (v032-bugs, G05): the ground heaving over a summons' answer (its hole's own heave sounds it)
    }

    /// <summary>The heaves our side sees now: only over ground somebody of ours watches (the window's "show all": every one). Unwatched, a tunnel is at most a tremor mark.</summary>
    public int CopyHeaves(Span<HeaveView> into) { var n = 0; for (var k = 0; k < _heavesN && n < into.Length; k++) if (_heaveWatched[k] || ShowAllNow || Viewer == Side.Bugs) into[n++] = _heaves[k]; return n; } // v0.2.1: the bugs' own player sees its own heaves

    /// <summary>Its bodies alive, above or below.</summary>
    private int AliveIn(int nest) { if ((uint)nest >= (uint)_houses.Length) return 0; var h = _houses[nest]; var n = 0; for (var i = h.First; i < h.First + h.Count; i++) if (_b[i].Act != Act.Dead) n++; return n; }
    /// <summary>Its bodies inside a tunnel now, going through.</summary>
    private int BelowIn(int nest) => InTunnel(nest);
    private int InTunnel(int nest) => (uint)nest < (uint)_hive.InTunnel.Length ? _hive.InTunnel[nest] : 0;
    /// <summary>Whether this nest has bodies inside a tunnel now: away, not dead.</summary>
    private bool Held(int nest) => InTunnel(nest) > 0;

    /// <summary>The Tunnel bug of a tunnel, alive (above or below), or false.</summary>
    private bool BierLives(in Tunnel t) => (uint)t.Bier < (uint)_b.Length && _b[t.Bier].Id == t.BierId && _b[t.Bier].Act != Act.Dead;

    /// <summary>Walking to where it goes under (its order may still be on the way with a Psybug). There it burrows when the seat lets it: hole A opens at its feet; a moment later it is under.</summary>
    private void TunnelGoes(ref Tunnel t, int k)
    {
        if (!BierLives(t) || !_b[t.Bier].Able) { EndTunnel(ref t, "the Tunnel bug sent to dig is gone"); return; }
        if (!t.Ordered) { if ((_tick - t.Since) * Dt > 1800) EndTunnel(ref t, "the order to dig never reached the Tunnel bug"); return; }
        ref var b = ref _b[t.Bier]; if (_errand[t.Bier] == ErrandNone) { _errand[t.Bier] = ErrandDig; _task[t.Bier] = new Task { Duty = Duty.Scout, X = t.StartX, Z = t.StartZ, Node = -1, Other = -1 }; Stir(t.Bier); /* v0.3.7 (pace, S1) */ t.Since = _tick; t.Due = 0; }
        t.Way = 1 + _w!.Ways.Ask(t.StartX, t.StartZ, _tick, b.X, b.Z);
        if (b.Act == Act.Burrow) { if (b.Climb <= 0) TunnelDown(ref t, k); return; }
        var close = (b.X - t.StartX) * (b.X - t.StartX) + (b.Z - t.StartZ) * (b.Z - t.StartZ) < 6 * 6; var there = close || (_tick - t.Since) * Dt > 900; if (!there || On(CheatKind.CommandBugs) && !t.Player) return;
        if (!close && t.Due == 0 && t.SlotA < 0) { t.StartX = b.X; t.StartZ = b.Z; } // it never got there: it goes under where it stands
        if (t.Due == 0) { t.Due = _tick + (t.Player ? 1 : DelayTicks); return; } if (_tick < t.Due || !t.Player && !SeatLand()) return; // v0.2.1: the person's tunnel needs no seat
        if (t.Paid > 0 && !Pay(Side.Bugs, new Cost(0, 0, 0, t.Paid))) { EndTunnel(ref t, "not food enough for the tunnel"); return; }
        // It burrows: hole A at its feet (or the lone hole it came to).
        var a = HoleAt(t.SlotA, t.HoleA); if (a is null || !IsOpenHole(a)) { var r = Td.Hole * 0.8f; GroundCrater(t.StartX, t.StartZ, r, Side.Bugs); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, t.StartX, t.StartZ, 0, default, r)); a = Place(BuildingKind("bug_hole"), t.StartX, t.StartZ, MathF.Atan2(t.AimX - t.StartX, t.AimZ - t.StartZ), 1); t.HoleA = a?.Number ?? -1; t.SlotA = a?.Slot ?? -1; }
        b.X = t.StartX; b.Z = t.StartZ; b.VX = b.VZ = 0; b.Yaw = b.AimYaw = MathF.Atan2(t.AimX - t.StartX, t.AimZ - t.StartZ); b.Climb = MathF.Max(0.5f, Td.Rise * 2); Do(ref b, Act.Burrow);
        _h.Add(new Happening(HappeningKind.Burrowed, 0, b.Id, -1, 0, t.StartX, t.StartZ, 0, default, Td.Hole));
    }

    /// <summary>It is under: the way is planned, and the head starts digging.</summary>
    private void TunnelDown(ref Tunnel t, int k)
    {
        ref var b = ref _b[t.Bier]; if (b.Carries >= 0) Put(t.Bier); b.Load = 0; b.Many = 0; b.InTrench = false; b.Threat = -1; b.VX = b.VZ = 0; b.Gone = true; b.Under = -1; b.Climb = 0;
        t.X = t.StartX; t.Z = t.StartZ; t.State = TunnelDigging; t.Since = _tick; t.Due = 0; t.Dug = 0; PlanTunnel(ref t, k, t.X, t.Z, t.AimX, t.AimZ);
        Think($"A Tunnel bug burrows{(t.Under ? " towards their men" : "")}: {WayLeft(ref t, k):F0} m to go", t.X, t.Z);
    }

    /// <summary>Metres left along its way.</summary>
    private float WayLeft(ref Tunnel t, int k)
    {
        var m = _hive; float x = t.X, z = t.Z, sum = 0; for (var w = t.Way; w < t.Ways; w++) { float wx = m.TunnelWayX[k * HiveMind.TunnelWays + w], wz = m.TunnelWayZ[k * HiveMind.TunnelWays + w]; sum += MathF.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z)); x = wx; z = wz; } return sum;
    }

    /// <summary>The way from here to the aim (straight). Not beneath: the end is pulled back along the way until it is outside the reach it knows (<see cref="OutOfReach"/>).</summary>
    private void PlanTunnel(ref Tunnel t, int k, float fx, float fz, float ax, float az)
    {
        var m = _hive; var at = k * HiveMind.TunnelWays; var n = 0;
        m.TunnelWayX[at + n] = ax; m.TunnelWayZ[at + n] = az; n++; t.Ways = n; t.Way = 0;
        if (t.Under) return;
        for (var w = n - 1; w >= 0; w--)
        {
            float bx = m.TunnelWayX[at + w], bz = m.TunnelWayZ[at + w], cx = w > 0 ? m.TunnelWayX[at + w - 1] : fx, cz = w > 0 ? m.TunnelWayZ[at + w - 1] : fz; var len = MathF.Sqrt((bx - cx) * (bx - cx) + (bz - cz) * (bz - cz));
            for (var s = 0f; s <= len; s += 10)
            {
                float x = bx + (cx - bx) * (len > 0 ? s / len : 0), z = bz + (cz - bz) * (len > 0 ? s / len : 0); if (!OutOfReach(x, z)) continue;
                m.TunnelWayX[at + w] = x; m.TunnelWayZ[at + w] = z; t.Ways = w + 1; return;
            }
        }
        m.TunnelWayX[at] = fx + (ax - fx) * 0.5f; m.TunnelWayZ[at] = fz + (az - fz) * 0.5f; t.Ways = 1; // nowhere on the way is out of their reach: it comes up halfway
    }

    /// <summary>The head digs on for a second. Beneath: every two seconds it feels for footsteps within tunnel.feel and steers to the nearest. At the end of its way it stops; hole B is decided
    /// (it waits hive.delay and tunnel.warn while the ground heaves). Killed underground: hole A stays a lone hole.</summary>
    private void DigOn(ref Tunnel t, int k)
    {
        if (!BierLives(t)) { EndTunnel(ref t, "the Tunnel bug died underground"); return; }
        var m = _hive; var td = Td; var at = k * HiveMind.TunnelWays;
        if (t.Under && (_tick - t.Since) % 40 < 20 && Footsteps(t.X, t.Z, td.Feel, out var fx, out var fz)) { var w = Math.Clamp(t.Ways - 1, 0, HiveMind.TunnelWays - 1); m.TunnelWayX[at + w] = fx; m.TunnelWayZ[at + w] = fz; t.Way = Math.Min(t.Way, w); t.Ways = w + 1; }
        var step = MathF.Max(0, td.Speed); while (t.Way < t.Ways && step > 0)
        {
            float wx = m.TunnelWayX[at + t.Way], wz = m.TunnelWayZ[at + t.Way], dx = wx - t.X, dz = wz - t.Z, d = MathF.Sqrt(dx * dx + dz * dz); var go = MathF.Min(step, d); float nx = t.X + (d > 0 ? dx / d * go : 0), nz = t.Z + (d > 0 ? dz / d * go : 0);
            t.X = nx; t.Z = nz; t.Dug += go; step -= go; if (go >= d) t.Way++;
        }
        ref var b = ref _b[t.Bier]; b.X = t.X; b.Z = t.Z; // underground with the head
        if (t.Way < t.Ways) return;
        if (t.Under && Footsteps(t.X, t.Z, td.Feel, out var ux, out var uz) && (ux - t.X) * (ux - t.X) + (uz - t.Z) * (uz - t.Z) > td.OpenWithin * td.OpenWithin) { var w = Math.Clamp(t.Ways - 1, 0, HiveMind.TunnelWays - 1); m.TunnelWayX[at + w] = ux; m.TunnelWayZ[at + w] = uz; t.Way = w; t.Ways = w + 1; return; } // they moved: follow
        Arrives(ref t, t.Under ? Footsteps(t.X, t.Z, td.Feel, out _, out _) ? "Underground it feels their footsteps overhead: the ground heaves beneath their men" : "Its tunnel is where their men were, but it feels no footsteps: the ground heaves" : "Its tunnel is out of their reach: the ground heaves");
    }

    /// <summary>The head stops here: hole B stands at once (it can be shot and shelled while the ground heaves), and the opening waits hive.delay and tunnel.warn.</summary>
    private void Arrives(ref Tunnel t, string why)
    {
        t.State = TunnelWaiting; t.Since = _tick; t.HoleX = t.X; t.HoleZ = t.Z; t.Due = _tick + Math.Max(t.Player ? 0 : DelayTicks, (int)MathF.Round(MathF.Max(0, Td.Warn) * ISimView.TicksPerSecond));
        var hole = Place(BuildingKind("bug_hole"), t.HoleX, t.HoleZ, MathF.Atan2(t.AimX - t.HoleX, t.AimZ - t.HoleZ), 1); t.Hole = hole?.Number ?? -1; t.SlotB = hole?.Slot ?? -1; Think(why, t.HoleX, t.HoleZ);
        if (hole is null) BackUp(ref t, "no room for its hole");
    }

    /// <summary>Its far hole, if it still stands.</summary>
    private Structure? HoleOf(in Tunnel t) => HoleAt(t.SlotB, t.Hole);

    /// <summary>The ground heaves (look only, Build 5): each second a Heave happening (dust, and the sound track's heave). Then the hole opens, when the hand allows.</summary>
    private void Heaves(ref Tunnel t)
    {
        if (HoleOf(t) is not { } hole || hole.Ruin) { FallsIn(ref t, HoleOf(t) is not { Shut: true }); return; } if (!BierLives(t)) { EndTunnel(ref t, "the Tunnel bug died underground"); return; }
        var td = Td; var r = MathF.Max(0.5f, td.Hole); var left = Math.Max(0, (t.Due - _tick) / ISimView.TicksPerSecond);
        _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, (ushort)left, t.HoleX, t.HoleZ, 0, default, r));
        if (_tick < t.Due || !t.Player && (On(CheatKind.CommandBugs) || !SeatLand())) return; OpenHole(ref t);
    }

    /// <summary>Hole B breaks open (a crater: it obeys the ground's floor) and the Tunnel bug climbs out: the two holes are a pair for good.</summary>
    private void OpenHole(ref Tunnel t)
    {
        var td = Td; var r = MathF.Max(0.5f, td.Hole); GroundCrater(t.HoleX, t.HoleZ, r, Side.Bugs); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, t.HoleX, t.HoleZ, 0, default, r));
        _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, 0, t.HoleX, t.HoleZ, 0, new System.Numerics.Vector3(0, 1, 0), r)); // From up: it breaks open now
        ref var b = ref _b[t.Bier]; _errand[t.Bier] = ErrandNone; _task[t.Bier].Duty = Duty.Rest; ComesOutAt(ref b, t.HoleX, t.HoleZ, MathF.Atan2(t.HoleX - t.StartX, t.HoleZ - t.StartZ));
        _h.Add(new Happening(HappeningKind.Burrowed, 0, b.Id, -1, 1, t.HoleX, t.HoleZ, 0, default, r));
        var a = HoleAt(t.SlotA, t.HoleA); var z = HoleOf(t); if (a is null || z is null || !IsOpenHole(a)) { Think("A Tunnel bug comes up, but the hole it went in by is gone: a lone hole", t.HoleX, t.HoleZ); t = default; return; }
        a.Pair = z.Number; z.Pair = a.Number; a.Version++; z.Version++; t.State = TunnelOpen; t.Since = _tick;
        Think($"A Tunnel bug comes up: two bug holes {MathF.Sqrt((t.HoleX - t.StartX) * (t.HoleX - t.StartX) + (t.HoleZ - t.StartZ) * (t.HoleZ - t.StartZ)):F0} m apart are joined for good", t.HoleX, t.HoleZ);
        if (_w!.Sight.Watched(t.HoleX, t.HoleZ)) { Lost(); if (t.Under) Used(Lesson.Beneath, "The bugs come up beneath our men now", t.HoleX, t.HoleZ); }
    }

    /// <summary>The Tunnel bug turns back underground and comes up at the first hole (its far hole was closed before it opened, or there was no room for one). A stays a lone hole.</summary>
    private void BackUp(ref Tunnel t, string why)
    {
        if (BierLives(t)) { ref var b = ref _b[t.Bier]; _errand[t.Bier] = ErrandNone; _task[t.Bier].Duty = Duty.Rest; if (b.Gone) ComesOutAt(ref b, t.StartX, t.StartZ, MathF.Atan2(t.StartX - t.HoleX, t.StartZ - t.HoleZ)); }
        Think($"Tunnel given up: {why}", t.HoleX, t.HoleZ); t = default;
    }

    /// <summary>A hole of this tunnel was brought down: by explosives (crater; BattleSim.War.BugRules.cs BlownIn leaves the crater of the far hole to this) or Engineers' shovels (no crater:
    /// ShutHole calls this for the far hole). Waiting to open: the Tunnel bug dies with the chance tunnel.crushed, else it turns back. A pair: it is cut (<see cref="Cut"/>).</summary>
    private void FallsIn(ref Tunnel t, bool crater = true)
    {
        if (t.State == TunnelOpen) { for (var k = 0; k < _hive.Tunnels.Length; k++) if (_hive.Tunnels[k].Hole == t.Hole && _hive.Tunnels[k].HoleA == t.HoleA && _hive.Tunnels[k].State == TunnelOpen) { Crater(t.HoleX, t.HoleZ, crater); Cut(ref t, k, 1, crater); return; } return; }
        if (t.State != TunnelWaiting) return; Crater(t.HoleX, t.HoleZ, crater);
        if (crater && BierLives(t) && _dice.Chance(Math.Clamp(Td.Crushed, 0, 1))) { ref var b = ref _b[t.Bier]; _errand[t.Bier] = ErrandNone; b.X = t.HoleX; b.Z = t.HoleZ; Tally.ByBlast++; Kill(t.Bier, default, 0, 0); b.Gone = true; Undead(t.Bier); _hive.BreachLost++; Think("Its hole was blown in before it opened: the Tunnel bug died underground", t.HoleX, t.HoleZ); t = default; return; }
        BackUp(ref t, crater ? "its hole was blown in before it opened" : "its hole was filled before it opened");
    }

    /// <summary>A hole blown in leaves a crater (one filled leaves none).</summary>
    private void Crater(float x, float z, bool blown) { if (!blown) return; var r = MathF.Max(0.5f, Td.Hole) * 1.6f; GroundCrater(x, z, r, Side.Bugs); CraterNoted(x, z, r) /* v0.3.6 (v036-minds, D16): blown in by our explosives, so Masons may heal it; whose stays the bugs' */; _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Crater, x, z, 0, default, r)); }

    /// <summary>A body that died underground is not one carriers may fetch.</summary>
    private void Undead(int body) { var dead = _hive.Dead; for (var j = dead.Count - 1; j >= 0 && j >= dead.Count - 4; j--) if (dead[j] == body) { dead.RemoveAt(j); _hive.DeadBy.RemoveAt(j); return; } }

    /// <summary>The tunnel is given up (walking or digging); the Tunnel bug is its nest's again. A hole already open stays a lone hole.</summary>
    private void EndTunnel(ref Tunnel t, string why)
    {
        if ((uint)t.Bier < (uint)_errand.Length && BierLives(t)) { ref var b = ref _b[t.Bier]; _errand[t.Bier] = ErrandNone; _task[t.Bier].Duty = Duty.Rest; if (b.Act == Act.Burrow) Do(ref b, Act.Idle); if (b.Gone && t.State is TunnelDigging or TunnelWaiting) ComesOutAt(ref b, t.StartX, t.StartZ, b.Yaw); }
        else if ((uint)t.Bier < (uint)_errand.Length && _b[t.Bier].Id == t.BierId) _errand[t.Bier] = ErrandNone;
        Think(t.State == TunnelGoing ? $"No tunnel after all: {why}" : $"Tunnel given up: {why}", t.X, t.Z); t = default;
    }

    // ---- Pairs: bodies going through, every tick.

    /// <summary>Every tick: a pair whose hole was closed is cut; bodies due come out of their end; every other tick, nests on a way through go in.</summary>
    private void StepPairs()
    {
        var m = _hive; if (m.InBody.Length == 0) return;
        for (var k = 0; k < m.Tunnels.Length; k++)
        {
            ref var t = ref m.Tunnels[k]; if (t.State == TunnelOpen)
            {
                var a = HoleAt(t.SlotA, t.HoleA); var z = HoleAt(t.SlotB, t.Hole); bool aOpen = IsOpenHole(a), zOpen = IsOpenHole(z);
                if (!aOpen || !zOpen) { var closed = !aOpen && !zOpen ? 2 : !aOpen ? 0 : 1; var blown = closed == 0 ? a is not { Shut: true } : z is not { Shut: true }; if (closed != 0) Crater(t.HoleX, t.HoleZ, blown); Cut(ref t, k, closed, blown); }
            }
            if (m.InN[k] > 0) Pour(ref t, k);
        }
        if ((_tick & 1) == 0) GoIn();
    }

    /// <summary>A pair is cut: end 0 or 1 was closed (2: both). Those inside come out of the other end (blown: tunnel.crushed of them die); with both closed they all die. The other hole
    /// stands alone from now on.</summary>
    private void Cut(ref Tunnel t, int k, int closed, bool blown)
    {
        var m = _hive; var at = k * m.Inside; var crushed = 0; var out_ = 0; var half = (int)(MathF.Max(0, Td.Through) * ISimView.TicksPerSecond / 2);
        for (var j = m.InN[k] - 1; j >= 0; j--)
        {
            var i = m.InBody[at + j]; if (closed == 2 || blown && _dice.Chance(Math.Clamp(Td.Crushed, 0, 1))) { ref var b = ref _b[i]; b.X = closed == 0 ? t.StartX : t.HoleX; b.Z = closed == 0 ? t.StartZ : t.HoleZ; Tally.ByBlast++; Kill(i, default, 0, 0); b.Gone = true; Undead(i); Inside(i, -1); _errand[i] = ErrandNone; Unring(k, j); crushed++; continue; }
            if (m.InOut[at + j] == closed) { var e = 1 - closed; m.InOut[at + j] = (byte)e; var due = Math.Max(_tick + half, m.InLast[k * 2 + e] + 1); m.InLast[k * 2 + e] = due; m.InDue[at + j] = due; } out_++;
        }
        if (crushed > 0) m.BreachLost += crushed;
        var a = HoleAt(t.SlotA, t.HoleA); var z = HoleAt(t.SlotB, t.Hole); if (a is not null) { a.Pair = -1; a.Version++; } if (z is not null) { z.Pair = -1; z.Version++; }
        t.State = TunnelFallen; t.Since = _tick;
        Think(closed == 2 ? $"Both holes of a tunnel are closed: {crushed} inside die" : $"A hole of a tunnel was {(blown ? "blown in" : "filled")}: {crushed} crushed, {out_} come out at the other end; it stands alone now", closed == 0 ? t.StartX : t.HoleX, closed == 0 ? t.StartZ : t.HoleZ);
    }

    /// <summary>A body leaves a pair's ring (the last takes its place).</summary>
    private void Unring(int k, int j) { var m = _hive; var at = k * m.Inside; m.InN[k]--; var last = at + m.InN[k]; m.InBody[at + j] = m.InBody[last]; m.InDue[at + j] = m.InDue[last]; m.InOut[at + j] = m.InOut[last]; }

    /// <summary>Bodies due come out of their end of the pair (earth thrown up where somebody of ours watches).</summary>
    private void Pour(ref Tunnel t, int k)
    {
        var m = _hive; var at = k * m.Inside;
        for (var j = m.InN[k] - 1; j >= 0; j--)
        {
            if (m.InDue[at + j] > _tick) continue; var i = m.InBody[at + j]; var end = m.InOut[at + j]; Unring(k, j);
            ref var b = ref _b[i]; Inside(i, -1); if (b.Act == Act.Dead) { _errand[i] = ErrandNone; continue; }
            float x = end == 0 ? t.StartX : t.HoleX, z = end == 0 ? t.StartZ : t.HoleZ, ox = end == 0 ? t.HoleX : t.StartX, oz = end == 0 ? t.HoleZ : t.StartZ; ComesOutAt(ref b, x, z, MathF.Atan2(x - ox, z - oz));
            var nest = b.Group; if ((uint)nest < (uint)m.CameOut.Length) m.CameOut[nest] = _tick; _errand[i] = t.State == TunnelOpen && OnRoute(nest, k, end) ? ErrandWait : ErrandNone;
            if (_w!.Sight.Watched(x, z)) _h.Add(new Happening(HappeningKind.Heave, 0, -1, -1, ushort.MaxValue, x, z, 0, default, MathF.Max(0.5f, Td.Hole) * 0.35f));
        }
    }

    /// <summary>One body more or fewer inside a tunnel, for its nest.</summary>
    private void Inside(int body, int by) { var n = _b[body].Group; if ((uint)n < (uint)_hive.InTunnel.Length) _hive.InTunnel[n] = Math.Max(0, _hive.InTunnel[n] + by); }

    /// <summary>Whether this nest's way through goes out of this end of this pair on the leg it is on (its bodies wait there for the rest).</summary>
    private bool OnRoute(int nest, int tunnel, int end)
    {
        var m = _hive; if ((uint)nest >= (uint)m.RouteN.Length || m.RouteK[nest] >= m.RouteN[nest]) return false; var leg = m.Route[nest * HiveMind.RouteMost + m.RouteK[nest]]; return leg / 2 == tunnel && 1 - leg % 2 == end;
    }

    /// <summary>Where the hole a leg goes in by is.</summary>
    private (float, float) HoleXZ(int leg) { ref readonly var t = ref _hive.Tunnels[leg / 2]; return leg % 2 == 0 ? (t.StartX, t.StartZ) : (t.HoleX, t.HoleZ); }

    /// <summary>The hole a body of this nest walks into now (its leg's), for its own step. False: none.</summary>
    private bool LegHole(int nest, out float x, out float z)
    {
        var m = _hive; x = z = 0; if ((uint)nest >= (uint)m.RouteN.Length || m.RouteK[nest] >= m.RouteN[nest]) return HideHole(nest, out x, out z); /* v0.3.10 (v0310-minds): the hole it hides in from our aircraft */ (x, z) = HoleXZ(m.Route[nest * HiveMind.RouteMost + m.RouteK[nest]]); return true;
    }

    /// <summary>Every other tick: the bodies of nests on a way through that stand at the hole of their leg go in; a nest that has all gone through (or waited three minutes) goes on.</summary>
    private void GoIn()
    {
        var m = _hive; var td = Td; var mouth = MathF.Max(0.5f, td.Hole) + 1.5f; var through = (int)(MathF.Max(0, td.Through) * ISimView.TicksPerSecond); var gap = Math.Max(1, (int)MathF.Round(ISimView.TicksPerSecond / MathF.Max(0.05f, td.Pour)));
        for (var n = 0; n < m.RouteN.Length; n++)
        {
            if (m.RouteN[n] == 0) continue; var h = _houses[n]; if (h.Used == 0 || Wild(h)) { EndRoute(n, false); continue; } var leg = m.Route[n * HiveMind.RouteMost + m.RouteK[n]]; var k = leg / 2;
            if (m.Tunnels[k].State != TunnelOpen) { if (h.Able > 0 || !Held(n)) EndRoute(n, true); /* v0.3.10 (v0310-minds): all of it still inside: its order waits until the first is up */ continue; } var (hx, hz) = HoleXZ(leg); var at = k * m.Inside; var left = 0;
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref var b = ref _b[i]; if (!b.Able || b.Riding) continue; var e = Errand(i); if (e is ErrandRun or ErrandDig or ErrandWait) continue; var d = (b.X - hx) * (b.X - hx) + (b.Z - hz) * (b.Z - hz);
                if (e == ErrandNone) { left++; if (d < 30 * 30 && b.Climb <= 0) _errand[i] = ErrandIn; continue; }
                left++; if (d > mouth * mouth || m.InN[k] >= m.Inside) continue;
                // In: underground, due out of the other end tunnel.through seconds from now.
                if (b.Carries >= 0) Put(i); b.Load = 0; b.Many = 0; b.InTrench = false; b.Threat = -1; b.VX = b.VZ = 0; b.Gone = true; b.Under = -1; b.Climb = 0; _errand[i] = ErrandInside;
                var outEnd = 1 - leg % 2; var due = Math.Max(_tick + through, m.InLast[k * 2 + outEnd] + gap); m.InLast[k * 2 + outEnd] = due; // one after another, tunnel.pour a second
                m.InBody[at + m.InN[k]] = i; m.InDue[at + m.InN[k]] = due; m.InOut[at + m.InN[k]] = (byte)outEnd; m.InN[k]++; Inside(i, 1); left--;
            }
            if (left == 0 && InTunnel(n) == 0 || (_tick - m.RouteAt[n]) * Dt > 180) NextLeg(n);
        }
    }

    /// <summary>A nest has gone through the pair of its leg: on to the next leg, or to its order.</summary>
    private void NextLeg(int n)
    {
        var m = _hive; var h = _houses[n]; Free(n, ErrandWait); Free(n, ErrandIn); m.RouteK[n]++; m.RouteAt[n] = _tick;
        if (m.RouteK[n] < m.RouteN[n]) { var (x, z) = HoleXZ(m.Route[n * HiveMind.RouteMost + m.RouteK[n]]); GiveHouse(h, new Told(m.RouteTo[n].Kind == OrderKind.Attack ? OrderKind.Attack : OrderKind.Move, 0, x, z)); return; }
        var o = m.RouteTo[n]; m.RouteN[n] = 0; GiveHouse(h, o); // v0.3.10 (v0310-minds): GiveHouse counts them itself: the last count may be from before they came up
    }

    /// <summary>A nest's way through ends (cut, or a new order). Its order is given straight (give), or dropped (it died, it went wild).</summary>
    private void EndRoute(int n, bool give)
    {
        var m = _hive; if ((uint)n >= (uint)m.RouteN.Length || m.RouteN[n] == 0) return; Free(n, ErrandWait); Free(n, ErrandIn); m.RouteN[n] = 0; if (give && _houses[n].Able > 0) GiveHouse(_houses[n], m.RouteTo[n]);
    }

    private void Free(int n, byte errand) { var h = _houses[n]; for (var i = h.First; i < h.First + h.Count; i++) if (_errand[i] == errand) _errand[i] = ErrandNone; }

    // ---- NestRoute: when an order lands, the way through the pairs if it saves enough of the walk.

    /// <summary>An order of the Hive lands for a nest (FlushHand, or a messenger hands it over): straight, or by a chain of pairs if that saves tunnel.saves of the walk.</summary>
    private void GiveNest(Household h, in Told o)
    {
        PlanksGo(h, o); /* v0.3.10 */ var m = _hive; EndRoute(h.I, false); if (o.Kind is not (OrderKind.Move or OrderKind.Attack or OrderKind.Back) || o.Force /* v0.3.1 (v031-medbug, plan 06 Q10): a charge goes straight, over the ground */ || m.RouteN.Length <= h.I || PairsStanding() == 0 || KeptOut(h) /* v0.3.3 (contract): a flight flies, a Verger household walks: never by tunnel */) { GiveHouse(h, o); return; }
        var legs = NestRoute(h, o.X, o.Z, m.Route.AsSpan(h.I * HiveMind.RouteMost, HiveMind.RouteMost)); if (legs == 0) { GiveHouse(h, o); return; }
        m.RouteN[h.I] = legs; m.RouteK[h.I] = 0; m.RouteAt[h.I] = _tick; m.RouteTo[h.I] = o; var (x, z) = HoleXZ(m.Route[h.I * HiveMind.RouteMost]);
        GiveHouse(h, new Told(o.Kind == OrderKind.Attack ? OrderKind.Attack : OrderKind.Move, 0, x, z)); Think($"A nest goes by tunnel ({legs} {(legs == 1 ? "pair" : "pairs")})", x, z);
    }

    /// <summary>The cheapest way from the nest to (gx, gz): walking (metres) and through pairs (tunnel.through seconds at its march). Fills the holes it goes in by (tunnel * 2 + end), in order;
    /// returns how many (0: walking is as good, within tunnel.saves). A search over at most 48 holes in fixed arrays.</summary>
    private int NestRoute(Household h, float gx, float gz, Span<int> into)
    {
        var m = _hive; const int N = HiveMind.TunnelsMost * 2; Span<float> cost = stackalloc float[N], hx = stackalloc float[N], hz = stackalloc float[N]; Span<int> from = stackalloc int[N]; Span<bool> thru = stackalloc bool[N], done = stackalloc bool[N], open = stackalloc bool[N];
        var direct = MathF.Sqrt((h.X - gx) * (h.X - gx) + (h.Z - gz) * (h.Z - gz)); if (direct < 300) return 0; var inside = MathF.Max(0, Td.Through) * MathF.Max(1, h.March); var any = false;
        for (var j = 0; j < N; j++)
        {
            ref readonly var t = ref m.Tunnels[j / 2]; open[j] = t.State == TunnelOpen; done[j] = false; thru[j] = false; from[j] = -1; cost[j] = float.MaxValue; if (!open[j]) continue; any = true;
            hx[j] = j % 2 == 0 ? t.StartX : t.HoleX; hz[j] = j % 2 == 0 ? t.StartZ : t.HoleZ; cost[j] = MathF.Sqrt((h.X - hx[j]) * (h.X - hx[j]) + (h.Z - hz[j]) * (h.Z - hz[j]));
        }
        if (!any) return 0;
        while (true)
        {
            var u = -1; for (var j = 0; j < N; j++) if (open[j] && !done[j] && (u < 0 || cost[j] < cost[u])) u = j; if (u < 0 || cost[u] == float.MaxValue) break; done[u] = true;
            var o = u ^ 1; if (open[o] && !done[o] && cost[u] + inside < cost[o]) { cost[o] = cost[u] + inside; from[o] = u; thru[o] = true; }
            for (var j = 0; j < N; j++) { if (!open[j] || done[j] || j == o) continue; var c = cost[u] + MathF.Sqrt((hx[u] - hx[j]) * (hx[u] - hx[j]) + (hz[u] - hz[j]) * (hz[u] - hz[j])); if (c < cost[j]) { cost[j] = c; from[j] = u; thru[j] = false; } }
        }
        var best = -1; var bc = direct * (1 - Math.Clamp(Td.Saves, 0, 1)); for (var j = 0; j < N; j++) { if (!open[j] || cost[j] == float.MaxValue) continue; var c = cost[j] + MathF.Sqrt((hx[j] - gx) * (hx[j] - gx) + (hz[j] - gz) * (hz[j] - gz)); if (c < bc && HasThrough(j, from, thru)) { bc = c; best = j; } }
        if (best < 0) return 0;
        // Back from the last hole: each "through" step's start is a hole it goes in by.
        var n = 0; for (var j = best; j >= 0 && n <= N; j = from[j]) if (thru[j]) n++; if (n == 0 || n > into.Length) return 0;
        var k = n; for (var j = best; j >= 0 && k > 0; j = from[j]) if (thru[j]) into[--k] = from[j]; return n;
    }

    private static bool HasThrough(int j, Span<int> from, Span<bool> thru) { for (var n = 0; j >= 0 && n < 64; j = from[j], n++) if (thru[j]) return true; return false; }

    // ---- Its two new senses.

    /// <summary>Underground: the nearest of ours on foot or wheels within so far of the head (footsteps; the true place, but only within tunnel.feel).</summary>
    private bool Footsteps(float x, float z, float far, out float fx, out float fz)
    {
        fx = x; fz = z; var bd = far * far; var found = false; for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (!b.Able) continue; var d = (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z); if (d < bd) { bd = d; fx = b.X; fz = b.Z; found = true; } } return found;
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

    // ---- The Tunnel bug's own step, and a body walking into a hole (any thread: writes only itself).

    /// <summary>A Tunnel bug sent to dig: to where it goes under, then still while it burrows (Act.Burrow, Climb counting down). True: that was its tick.</summary>
    private bool Digger(int i, ref Body b, BattleData.KindData k, float pace)
    {
        foreach (ref readonly var t in _hive.Tunnels.AsSpan())
        {
            if (t.Bier != i || t.State != TunnelGoing) continue; if (b.Act == Act.Burrow) { b.Climb -= Dt; b.ActTime += Dt; Move(i, ref b, 0, 0, false); return true; }
            RunTo(i, ref b, t.StartX, t.StartZ, t.Way, k.Walk * pace * 1.2f, Act.Walk); return true;
        }
        return false;
    }

    /// <summary>A body of a nest on a way through, within 30 m of its leg's hole: straight into the mouth. True: that was its tick.</summary>
    private bool IntoHole(int i, ref Body b, BattleData.KindData k, float pace)
    {
        if (b.Climb > 0 || !LegHole(b.Group, out var x, out var z)) return false; RunTo(i, ref b, x, z, 0, k.Run * pace, Act.Run); return true;
    }

    /// <summary>A body comes up out of a hole at (x, z), facing yaw, one after another (Build 5: it rises, then walks out tunnel.walkOut metres before it does anything else).</summary>
    private void ComesOutAt(ref Body b, float x, float z, float yaw)
    {
        (x, z) = FreeSpot(x, z); b.Gone = false; b.Under = 0; b.X = x; b.Z = z; b.VX = b.VZ = 0; b.Yaw = b.AimYaw = yaw; b.LastX = b.X; b.LastZ = b.Z; b.SinceMoved = b.Held = 0; b.Climb = MathF.Max(0, Td.Rise) + WalkOutTime(b); Do(ref b, Act.Emerge);
    }

    /// <summary>For tools and tests: the tunnels now (state, where the head and holes are).</summary>
    internal int CopyTunnels(Span<Tunnel> into) { var n = 0; foreach (ref readonly var t in _hive.Tunnels.AsSpan()) if (t.State != TunnelFree && n < into.Length) into[n++] = t; return n; }
}
