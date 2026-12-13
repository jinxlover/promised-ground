using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>v0.1.2 (crates W2, B2): one team carrying an ammo crate. Stage: <see cref="BattleSim.LiftNone"/> .. <see cref="BattleSim.LiftLowering"/>. Squad: the squad the team is of.
/// Man0..Man3: the carriers by body Id (-1: none), Man0 the one who leads the crate along its way. Store, StoreSlot: the supply depot or the crate on the ground they go to (stage 1).
/// Crate, CrateSlot: the crate once it exists (a building of its own all the while, so it can be hit, and is lost with what is in it when it is destroyed). Takes: the kinds a new crate
/// takes, a bit each (1 laser cartridges, 2 shells, 4 rockets). Want0..2: what was promised at the supply depot, by kind. X, Z, Yaw: the crate's middle and its turn (its long side
/// along the walk); Up: 0 on the ground .. 1 held. Unload: told where to set it down (ToX, ToZ); Into: the supply depot (by Number) it is emptied into first, -1 none. Way: the long way
/// the leader walks, + 1. Until: the tick a lift or a lowering is done. Still: seconds the crate has come no nearer where it goes (or, at the store, the leader has waited); StillX: the nearest it came.</summary>
internal struct CrateLift
{
    public byte Stage, Takes; public bool Unload; public int Squad, Man0, Man1, Man2, Man3, Store, StoreSlot, Crate, CrateSlot, Want0, Want1, Want2, Into, Way, AskedAt, Until;
    public float X, Z, Yaw, Up, ToX, ToZ, Still, StillX;
    /// <summary>v0.3.5 (v035-raid, C17): the team carries a cradle with a young in it, not an ammo crate (raid.pace; never set down for danger; Into: the ship, for the study).</summary>
    public bool Young;
    /// <summary>v0.3.9 (v039-upkeep): the squad sent for it by itself (CratesSelf), so it is set down by the squad with no order.</summary>
    public bool Self;
    /// <summary>v0.3.9: the way round, for <see cref="BattleSim.GoingRound"/>: where the leader was when he last got on (MarkX, MarkZ), and the metres he has walked since he last came nearer.</summary>
    public float MarkX, MarkZ, Round;
}

// v0.1.2 (crates W2; B2 with the owner's decisions of 6 December). Ammo crates are fetched, never built. Get crate, then a click on one of our supply depots (crates come from supply depots
// only) or a crate lying on the ground: supply.crateTeam men of the squad (never its leader, machine gunner or engineer) walk there, take hold of the four rope handles, lift together, and
// carry it slowly, unable to fire, after their squad. Unload, then a click: they walk there, lower it and go back to their squad. A carrier who falls (killed, wounded, broken, knocked down,
// split off, merged away, taken in direct control, told alone) sets it down where it is with everything kept; so do Stop, and a squad going into a building or onto a transport (at the
// door or the tailgate). A crate destroyed while carried is lost. It holds ten times what it did, in the same box, and takes in only the kinds switched on. A fetch starts when
// ordered, or (v0.3.9, v039-upkeep, the owner's Q6) by itself when a standing squad is low on ammunition with no store near and the way is safe (CratesSelf). Planned and stepped on one thread (StepLifts, each tick, before anybody moves); the men walk on many (Carrier: they write only themselves).
public sealed partial class BattleSim
{
    internal const byte LiftNone = 0, LiftToStore = 1, LiftLifting = 2, LiftCarrying = 3, LiftToSpot = 4, LiftLowering = 5; private const int MostLifts = 64;
    private CrateLift[] _lifts = new CrateLift[MostLifts];
    /// <summary>By body place: the lift + 1 he was last given to (0: none). Read with his Id, so a stale entry is harmless.</summary>
    [Save.Made("found again from the lifts every tick")] private int[] _liftOf = [];
    [Save.Made("from the data")] private int _crateKind1;
    /// <summary>Measuring only (check 9): bytes the crates' own step made on the stepping thread; the way maps and the footing are left out.</summary>
    [Save.Made("measuring only")] internal long _crateBytes;

    private int CrateKind { get { if (_crateKind1 == 0) _crateKind1 = 1 + BuildingKind("crate"); return _crateKind1 - 1; } }
    /// <summary>v0.3.2 (v032-orbit): an ammo crate of any kind (the plain crate, an ammunition drop): lifted, switched and drawn as one.</summary>
    private bool IsCrate(Structure s) => KindOf(s).Does == Purpose.Crate;
    /// <summary>v0.3.5 (v035-raid, C17): a thing a team lifts and carries: an ammo crate of any kind, or a cradle (a young taken alive). The ammunition paths keep to IsCrate.</summary>
    private bool Liftable(Structure s) => KindOf(s).Does is Purpose.Crate or Purpose.Cradle;
    private int CrateTeam => Math.Clamp(_d.Supply.CrateTeam, 1, 4);
    private float CratePace => Math.Clamp(_d.Supply.CratePace, 0.1f, 1.5f);
    private int LiftTicks => Math.Max(1, (int)MathF.Ceiling(MathF.Max(0, _d.Supply.CrateLift) * ISimView.TicksPerSecond));
    private (float Along, float Across) Hands { get { var c = _d.Supply.CrateCorners; return (c is { Length: > 0 } ? c[0] : 1.15f, c is { Length: > 1 } ? c[1] : 0.85f); } }
    private static int Bit(Good g) => 1 << AmmoIx(g);

    private static int ManOf(in CrateLift l, int p) => p switch { 0 => l.Man0, 1 => l.Man1, 2 => l.Man2, _ => l.Man3 };
    private static void SetMan(ref CrateLift l, int p, int id) { if (p == 0) l.Man0 = id; else if (p == 1) l.Man1 = id; else if (p == 2) l.Man2 = id; else l.Man3 = id; }
    private static int WantOf(in CrateLift l, Good g) => g == Good.Cartridges ? l.Want0 : g == Good.Shells ? l.Want1 : l.Want2;
    private static void SetWant(ref CrateLift l, Good g, int n) { if (g == Good.Cartridges) l.Want0 = n; else if (g == Good.Shells) l.Want1 = n; else l.Want2 = n; }
    /// <summary>His place in the team (0 leads), or -1.</summary>
    private static int PlaceIn(in CrateLift l, int id) { if (id < 0) return -1; for (var p = 0; p < 4; p++) if (ManOf(l, p) == id) return p; return -1; }

    /// <summary>The crate's forward (the way its long side points, and the team walks) and right, from its turn: its long side is its own X.</summary>
    private static (float FX, float FZ, float RX, float RZ) CrateFrame(float yaw) { var (s, c) = MathF.SinCos(yaw); return (c, -s, s, c); }
    /// <summary>Where the man at a place stands round the crate: 0 front left, 1 front right, 2 back left, 3 back right; each at a rope handle.</summary>
    private (float X, float Z) Corner(float x, float z, float yaw, int place)
    {
        var (along, across) = Hands; var (fx, fz, rx, rz) = CrateFrame(yaw); var a = place < 2 ? along : -along; var r = place % 2 == 0 ? -across : across; return (x + fx * a + rx * r, z + fz * a + rz * r);
    }
    /// <summary>The crate's turn that points its long side (and the team) along a heading (the way one walks: sin, cos).</summary>
    private static float YawAlong(float dx, float dz) => MathF.Atan2(dx, dz) - MathF.PI / 2;
    private static float Heading(float yaw) => yaw + MathF.PI / 2;

    /// <summary>The lift of a squad's team, or -1.</summary>
    private int LiftOfSquad(int squad) { for (var k = 0; k < _lifts.Length; k++) if (_lifts[k].Stage != LiftNone && _lifts[k].Squad == squad) return k; return -1; }
    /// <summary>A crate carried (or being lifted or lowered) now: not a store anybody draws from, fills or fetches, and not drawn where it stood. Any thread: reads only.</summary>
    private bool Lifted(Structure s)
    {
        if (!Liftable(s)) return false; /* v0.3.2 (v032-orbit): a dropped crate too; v0.3.5 (v035-raid): a cradle too */ foreach (ref readonly var l in _lifts.AsSpan()) if (l.Stage >= LiftLifting && l.Crate == s.Number) return true; return BugHolds(s); // v0.3.5 (v035-raid): a cradle a bug carries home (BattleSim.War.Raid.cs)
    }
    /// <summary>A crate on the ground some team is on its way to fetch.</summary>
    private bool Claimed(Structure s) { foreach (ref readonly var l in _lifts.AsSpan()) if (l.Stage != LiftNone && (l.Crate == s.Number || l.Stage == LiftToStore && l.Store == s.Number)) return true; return false; }
    /// <summary>He carries (or goes to fetch) a crate now.</summary>
    private bool IsCarrier(int i) => (uint)i < (uint)_liftOf.Length && _liftOf[i] > 0 && _lifts[_liftOf[i] - 1] is { Stage: not LiftNone } l && PlaceIn(l, _b[i].Id) >= 0;

    // ---- Orders (Give, before the war-only shortcut): Fetch, Unload, Takes; and what ends a carry from outside (Stop to the squad, any order to a carrier alone).

    /// <summary>True: the order was a crate order and is done with (taken or refused). One thread.</summary>
    private bool CrateHeard(in Told o)
    {
        switch (o.Kind)
        {
            case OrderKind.Fetch: FetchOrder(o); return true;
            case OrderKind.Takes: TakesOrder(o); return true;
            case OrderKind.Unload: return UnloadOrder(o); // not a carrying squad: the transport's Unload (drive W3) goes on
            case OrderKind.Stop when o.Man < 0 && (uint)o.Group < (uint)Infantry: { var k = LiftOfSquad(o.Group); if (k >= 0) { var young = _lifts[k].Young ? _lifts[k].Crate : -1; Drop(k); if (young >= 0) CradleLetGo(young); } return false; } // Stop: set down where it is (v0.3.5, v035-raid: a cradle set down on purpose is not taken up again by itself)
            case OrderKind.Detach: return false; // the carrier's place is left as nobody: the step sees him gone
        }
        if (o.Man >= 0 && o.Kind != OrderKind.Labour /* v0.3.2 (contract): Labour's Man is a mask of slots, not a body */ && SlotOf(o.Man) is >= 0 and var i && IsCarrier(i)) Drop(_liftOf[i] - 1); // a carrier told alone lets go
        return false;
    }

    /// <summary>v0.1.3 (orders, playtest #15): why the last Get crate was refused, in a few words ("Depot empty"), or "" when a team went. Read by the hands in the same frame.</summary>
    [Save.Made("the answer to the last Get crate, read by the hands in the same frame")] private string _fetchWhy = "";
    public string FetchWhy => _fetchWhy;

    /// <summary>Get crate: Group the squad, What the supply depot's or crate's Number, X the kinds a new crate takes.</summary>
    private void FetchOrder(in Told o)
    {
        _fetchWhy = "Can't fetch"; if (_w is null || (uint)o.Group >= (uint)Infantry || CrateKind < 0) return; var q = _squads[o.Group]; if (q.Trade != Trade.Soldiers) return; if (q.Band >= 0 && q.Band != q.I || LiftOfSquad(q.I) >= 0) { _fetchWhy = "Already carrying"; return; }
        _fetchWhy = "Click a supply depot"; if (Find(o.What) is not { } s || s.Side != Side.Humans || !s.Stands || s.Doomed) return; var p = KindOf(s).Does; var takes = (byte)((int)o.X & 7);
        if (p is Purpose.Crate or Purpose.Cradle) { if (Lifted(s) || Claimed(s)) { _fetchWhy = "Already taken"; return; } } // two squads sent for one crate: one gets it (v0.3.5, v035-raid: a cradle on the ground is got as a crate)
        else if (p != Purpose.Depot) return; // B2 board q8 (the owner): supply depots only
        else if (!AmmoThere(s, takes)) { _fetchWhy = AmmoThere(s, 7) ? "None of those there" : "Depot empty"; return; }
        _fetchWhy = "Too many crates on the move"; var slot = -1; for (var k = 0; k < _lifts.Length; k++) if (_lifts[k].Stage == LiftNone) { slot = k; break; } if (slot < 0) return; _fetchWhy = "Too few men";
        ref var l = ref _lifts[slot]; l = new CrateLift { Squad = q.I, Man0 = -1, Man1 = -1, Man2 = -1, Man3 = -1, Crate = -1, CrateSlot = -1, Into = -1, Takes = takes };
        var team = CrateTeam; for (var p2 = 0; p2 < team; p2++) { var m = PickCarrier(q, l); if (m < 0) { l = default; return; } SetMan(ref l, p2, _b[m].Id); } // too few men: refused
        l.Store = s.Number; l.StoreSlot = s.Slot; l.Stage = LiftToStore; l.AskedAt = _tick - 1000;
        if (p is Purpose.Crate or Purpose.Cradle) { l.Crate = s.Number; l.CrateSlot = s.Slot; l.X = s.X; l.Z = s.Z; l.Yaw = s.Yaw; l.Takes = s.Takes; l.Young = p == Purpose.Cradle; }
        else
        {
            // a new crate stands up beside the depot on the squad's side, its long side towards them; what it will hold is promised now
            var d = KindOf(s); float dx = q.X - s.X, dz = q.Z - s.Z, far = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); var off = MathF.Max(d.HalfWide, d.HalfDeep) + 2.6f; l.X = s.X + dx / far * off; l.Z = s.Z + dz / far * off; l.Yaw = YawAlong(dx / far, dz / far);
            if (SpotFor(l.X, l.Z, l.Yaw, out var sx, out var sz, slot)) { l.X = sx; l.Z = sz; }
            foreach (var g in AmmoGoods) { var n = (takes & Bit(g)) == 0 ? 0 : Math.Max(0, Math.Min(CrateRoom(g), s.Has[(int)g] - s.Going[(int)g])); if (g == Good.Rockets && !RocketsOpen()) n = 0; SetWant(ref l, g, n); s.Going[(int)g] += n; }
        }
        GiveLift(slot); _fetchWhy = "";
    }

    /// <summary>A supply depot has something of the kinds switched on to fill a crate with.</summary>
    private bool AmmoThere(Structure s, int takes) { foreach (var g in AmmoGoods) if ((takes & Bit(g)) != 0 && s.Has[(int)g] - s.Going[(int)g] > 0 && (g != Good.Rockets || RocketsOpen())) return true; return false; }

    /// <summary>The next carrier for a squad's team: able, on his feet, not its leader, machine gunner or engineer, not its runner, not loaded, not already in the team; the nearest
    /// riflemen first. -1: none.</summary>
    private int PickCarrier(Squad q, in CrateLift l)
    {
        var best = -1; var bd = float.MaxValue;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Load != 0 || b.Carries >= 0 || i == q.Leader || i == q.Fetcher || i == _steerI || b.Role is Role.Leader or Role.Gunner or Role.Engineer or Role.Medic or Role.Crew) continue;
            if (PlaceIn(l, b.Id) >= 0 || IsCarrier(i)) continue; var d = (b.X - q.X) * (b.X - q.X) + (b.Z - q.Z) * (b.Z - q.Z) + (b.Role == Role.Rifleman ? 0 : 400); if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    /// <summary>Takes: Group a crate's Number (its switches), or a squad (the crate its team carries; before a fetch, the switches travel with Get crate).</summary>
    private void TakesOrder(in Told o)
    {
        var mask = (byte)(o.What & 7);
        if ((uint)o.Group < (uint)Infantry && _squads[o.Group].Band == o.Group) { for (var m = 0; m < Infantry; m++) if (_squads[m].Band == o.Group && m != o.Group) TakesOrder(o with { Group = m }); } // a band: every member's crate
        if ((uint)o.Group < (uint)Infantry) { var k = LiftOfSquad(o.Group); if (k < 0) return; ref var l = ref _lifts[k]; l.Takes = mask; if (l.Crate >= 0 && Find(l.Crate) is { Ruin: false } c) { c.Takes = mask; c.Version++; } return; }
        if (Find(o.Group) is not { Side: Side.Humans, Ruin: false } s || !IsCrate(s)) return; s.Takes = mask; s.Version++; // v0.3.2 (v032-orbit): a dropped crate's switches too
    }

    /// <summary>Unload: Group a squad whose team carries a crate: they set it down at X, Z (on a supply depot: it is emptied into the depot first). False: not a carrying squad.</summary>
    private bool UnloadOrder(in Told o)
    {
        if ((uint)o.Group < (uint)Infantry && _squads[o.Group].Band == o.Group) { for (var k = 0; k < Infantry; k++) if (_squads[k].Band == o.Group) UnloadOne(o with { Group = k }); return _squads[o.Group].Trade == Trade.Soldiers; } // a band: each member's team
        return UnloadOne(o);
    }
    private bool UnloadOne(in Told o)
    {
        if ((uint)o.Group >= (uint)Infantry || _squads[o.Group].Trade != Trade.Soldiers) return false; var k = LiftOfSquad(o.Group); if (k < 0 || !float.IsFinite(o.X + o.Z)) return true; // refused: not carrying
        ref var l = ref _lifts[k]; if (l.Stage == LiftToStore || l.Stage == LiftLowering) return true; var edge = _g.Half - 8; float x = Math.Clamp(o.X, -edge, edge), z = Math.Clamp(o.Z, -edge, edge); l.Into = -1;
        if (!l.Young && DepotUnder(x, z) is { } s) // v0.3.5 (v035-raid): a cradle never goes into a supply depot
        {
            // on a supply depot of ours: into it, the rest set down beside it (B2 2.1, so a crate can be taken back)
            var d = KindOf(s); l.Into = s.Number; float ax = l.X - s.X, az = l.Z - s.Z, al = MathF.Max(0.1f, MathF.Sqrt(ax * ax + az * az)); var off = MathF.Max(d.HalfWide, d.HalfDeep) + 2.6f; x = s.X + ax / al * off; z = s.Z + az / al * off;
        }
        else ShipUnder(k, ref x, ref z); // v0.3.5 (contract; v035-raid, C17): a cradle set down on the ship (BattleSim.V035.cs)
        l.ToX = x; l.ToZ = z; if (SpotFor(x, z, l.Yaw, out var sx, out var sz, k, LiftKind(l))) { l.ToX = sx; l.ToZ = sz; } l.Unload = true; if (l.Stage == LiftCarrying) l.Stage = LiftToSpot; l.Still = 0; l.AskedAt = _tick - 1000; return true;
    }

    /// <summary>A standing supply depot of ours whose ground (and 1.5 m round it) holds x, z, or null. Any thread: reads only.</summary>
    private Structure? DepotUnder(float x, float z)
    {
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does != Purpose.Depot) continue; var d = KindOf(s); var (sn, cs) = MathF.SinCos(s.Yaw); float dx = x - s.X, dz = z - s.Z;
            if (MathF.Abs(dx * cs - dz * sn) <= d.HalfWide + 1.5f && MathF.Abs(dx * sn + dz * cs) <= d.HalfDeep + 1.5f) return s;
        }
        return null;
    }

    /// <summary>For the window (Unload's aim turns red where not, B2 2.2): the crate the squad's team (or a band's) carries could be set down at x, z as it is, or goes into the supply
    /// depot there. True when no crate is carried. Any thread: reads only.</summary>
    public bool CrateStands(int squad, float x, float z)
    {
        if (_w is null || (uint)squad >= (uint)Infantry || CrateKind < 0 || !float.IsFinite(x + z)) return true; var k = LiftOfSquad(squad);
        if (k < 0 && _squads[squad].Band == squad) for (var m = 0; m < Infantry && k < 0; m++) if (_squads[m].Band == squad) k = LiftOfSquad(m);
        if (k < 0) return true; ref readonly var l = ref _lifts[k]; return l.Young ? ShipNear(x, z) || CrateFits(x, z, l.Yaw, LiftKind(l)) : DepotUnder(x, z) is not null || CrateFits(x, z, l.Yaw); // v0.3.5 (v035-raid): a cradle goes to the ship, never into a depot
    }

    /// <summary>v0.3.5 (v035-raid): the kind of building a lift carries (the crate or cradle it holds; the plain crate before it exists).</summary>
    private int LiftKind(in CrateLift l) => CrateOf(l) is { } c ? c.Kind : CrateKind;

    // ---- Where a crate may stand: on open ground its box fits (Footing.Fits: not in water, not too steep, nothing standing there, not off the map), not in a trench or foxhole, not on
    // another building's ground. Else the nearest such spot within supply.crateSetFrom; none: what it holds goes into piles (nothing is lost by a set-down).

    private bool CrateFits(float x, float z, float yaw, int kind = -1)
    {
        if (kind < 0) kind = CrateKind; if ((uint)kind >= (uint)_d.Buildings.Length) return false; var d = _d.Buildings[kind]; /* v0.3.5 (v035-raid): a cradle's own box */ if (!_g.Fits(Box(d, x, z, yaw), MathF.Max(0.2f, _d.Builders.Steep), out _)) return false;
        var (fx, fz, rx, rz) = CrateFrame(yaw); for (var c = 0; c < 5; c++) { float a = c == 0 ? 0 : (c < 3 ? 1 : -1) * d.HalfWide, r = c == 0 ? 0 : (c % 2 == 0 ? 1 : -1) * d.HalfDeep; if (_g.Dug(x + fx * a + rx * r, z + fz * a + rz * r)) return false; }
        foreach (var s in _w!.Buildings)
        {
            if (s.Ruin || Liftable(s) && Lifted(s)) continue; /* v0.3.2 (v032-orbit): any crate carried; v0.3.5 (v035-raid): a cradle carried */ var k = KindOf(s); if (k.Does == Purpose.Pile || k.HalfWide <= 0) continue;
            if (Lined(k)) { var (sn, cs) = MathF.SinCos(s.Yaw); float lx = x - s.X, lz = z - s.Z; if (MathF.Abs(lx * cs - lz * sn) < MathF.Max(k.HalfWide, 1.2f) + 1 && MathF.Abs(lx * sn + lz * cs) < s.Long / 2 + 1) return false; continue; }
            var r2 = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(d.HalfWide, d.HalfDeep) + 0.4f; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < r2 * r2) return false;
        }
        return true;
    }

    /// <summary>The nearest spot to x, z where a crate may stand, within supply.crateSetFrom. False: none.</summary>
    private bool SpotFor(float x, float z, float yaw, out float sx, out float sz, int self = -1, int kind = -1)
    {
        sx = x; sz = z; if (_w is null) return false; if (CrateFits(x, z, yaw, kind) && !NearLift(x, z, self)) return true; var most = MathF.Max(0, _d.Supply.CrateSetFrom);
        for (var r = 1f; r <= most + 0.01f; r += 1)
        {
            var n = Math.Max(8, (int)(r * 6)); for (var k = 0; k < n; k++) { var a = k * MathF.Tau / n + r * 0.7f; float px = x + MathF.Sin(a) * r, pz = z + MathF.Cos(a) * r; if (CrateFits(px, pz, yaw, kind) && !NearLift(px, pz, self)) { sx = px; sz = pz; return true; } }
        }
        return false;
    }

    /// <summary>Another team's crate is (or will be) within 3 m of x, z: two crates never stand on one spot.</summary>
    private bool NearLift(float x, float z, int self)
    {
        for (var k = 0; k < _lifts.Length; k++) { ref readonly var l = ref _lifts[k]; if (k == self || l.Stage == LiftNone) continue; float ax = l.Unload ? l.ToX : l.X, az = l.Unload ? l.ToZ : l.Z; if ((ax - x) * (ax - x) + (az - z) * (az - z) < 9) return true; }
        return false;
    }

    // ---- The crate as a building: it stands in the way while it is on the ground, never while it is carried.

    /// <summary>The footing and the way maps are the land's: what they make is left out of the crates' measuring.</summary>
    private void Foot(Structure s) { var d = KindOf(s); if (!Solid(d)) return; var was = GC.GetAllocatedBytesForCurrentThread(); _g.Stand(Box(d, s.X, s.Z, s.Yaw), true, s.Slot); _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); _crateBytes -= GC.GetAllocatedBytesForCurrentThread() - was; }
    private void Unfoot(Structure s) { var d = KindOf(s); if (!Solid(d)) return; var was = GC.GetAllocatedBytesForCurrentThread(); _g.Stand(Box(d, s.X, s.Z, s.Yaw), false, s.Slot); _w!.Ways.Changed(s.X, s.Z, d.HalfWide + d.HalfDeep); _crateBytes -= GC.GetAllocatedBytesForCurrentThread() - was; }
    /// <summary>A crate that is gone without a trace (emptied into a depot or into piles): no ruin, no scorch, its place free at once. Nobody is promised anything from it any more.</summary>
    private void Vanish(Structure s, bool footed)
    {
        if (s.Ruin) return; if (footed) Unfoot(s); s.Ruin = true; s.RuinAt = LongFaded; s.Hp = 0; s.Busy = 0; Array.Clear(s.Has); Array.Clear(s.Coming); Array.Clear(s.Going); s.Version++;
    }
    /// <summary>The crate building of a lift (standing, or a ruin: destroyed while carried), or null when it is gone.</summary>
    private Structure? CrateOf(in CrateLift l)
    {
        if (l.Crate < 0) return null; var w = _w!; var s = (uint)l.CrateSlot < (uint)w.Buildings.Count && w.Buildings[l.CrateSlot].Number == l.Crate ? w.Buildings[l.CrateSlot] : Find(l.Crate); return s;
    }

    // ---- Each tick, one thread, before anybody moves.

    private void StepLifts()
    {
        if (_w is null) return; var was = GC.GetAllocatedBytesForCurrentThread(); if (_liftOf.Length != _b.Length) _liftOf = new int[_b.Length];
        for (var k = 0; k < _lifts.Length; k++) if (_lifts[k].Stage != LiftNone) StepLift(k);
        if (_tick % ISimView.TicksPerSecond == 16) CratesSelf();
        _crateBytes += GC.GetAllocatedBytesForCurrentThread() - was;
    }

    /// <summary>A carrier still holds his place in the team: alive, on his feet, not broken, still of the squad, not knocked down or in a bug's jaws, not driven by hand, not in a building
    /// or on a vehicle.</summary>
    private bool Holds(int slot, in CrateLift l)
    {
        ref readonly var b = ref _b[slot]; return b.Able && !b.Broken && b.Group == l.Squad && slot != _steerI && b.KnockUntil <= _tick && b.Move == 0 && b.Carrier < 0 && !b.Riding && b.Within < 0 && !b.Asleep;
    }

    /// <summary>By squad: when it last said no way to a depot was safe; and the crate (its Number + 1, 0 none) it fetched by itself, so one set down for danger and taken up again
    /// (CratesAgain, BattleSim.War.FootCrews.cs) is still its own.</summary>
    [Save.Made("a minute's quiet between two feed lines")] private int[] _crateSelfSaid = [];
    private int[] _crateSelf = [];
    /// <summary>v0.3.9: by squad: the tick before which it doesn't fetch a crate by itself again (<see cref="WaitForCrate"/>).</summary>
    private int[] _crateWait = [];

    /// <summary>v0.3.9 (v039-upkeep, T16; the owner's Q6): once a second, one thread: a standing squad of the player's, calm, low on ammunition and with no store its runner can reach, sends a
    /// team for a crate from the nearest supply depot within supply.crateFrom if neither the depot nor the way there is in danger. Back by the squad, they set it down.</summary>
    private void CratesSelf()
    {
        var w = _w!; if (CrateKind < 0) return; if (_crateSelf.Length != Infantry) _crateSelf = new int[Infantry]; if (_crateSelfSaid.Length != Infantry) { _crateSelfSaid = new int[Infantry]; Array.Fill(_crateSelfSaid, -100000); }
        var near = MathF.Max(0, _d.Supply.CrateSetFrom); near *= near; var from = _d.Supply.CrateFrom; var back = (_d.SelfCare?.HandsBack ?? 20) * ISimView.TicksPerSecond;
        for (var i = 0; i < Infantry; i++)
        {
            var q = _squads[i]; if (q.Trade != Trade.Soldiers) { _crateSelf[i] = 0; continue; } var k = LiftOfSquad(i); var calm = q.Near + q.Inside + q.Crowd == 0;
            if (k >= 0)
            {
                ref var l = ref _lifts[k]; if (!l.Self && _crateSelf[i] != 0 && l.Crate + 1 == _crateSelf[i]) l.Self = true; _crateSelf[i] = l.Self && l.Crate >= 0 ? l.Crate + 1 : 0;
                if (!l.Self || l.Unload || l.Stage != LiftCarrying || !calm || q.Order != Order.Hold) continue;
                // LeadGoal brings it to the leader; a squad spread along a trench may have its middle further off
                var lead = q.Leader >= 0 && q.Leader < _b.Length && _b[q.Leader].Able && !IsCarrier(q.Leader) ? q.Leader : -1; float dx = l.X - q.X, dz = l.Z - q.Z;
                if (dx * dx + dz * dz <= near) { UnloadOne(new Told(OrderKind.Unload, i, q.X, q.Z)); continue; }
                if (lead < 0) continue; dx = l.X - _b[lead].X; dz = l.Z - _b[lead].Z; if (dx * dx + dz * dz <= near) UnloadOne(new Told(OrderKind.Unload, i, l.X, l.Z)); continue;
            }
            if (_crateSelf[i] != 0 && ((uint)i >= (uint)_crateBack.Length || _crateBack[i] != _crateSelf[i])) _crateSelf[i] = 0; else if (_crateSelf[i] != 0) continue; // set down for danger: CratesAgain takes it up
            if (!calm || q.Aide != 0 || q.Order != Order.Hold || q.Forced || q.QueueN > 0 || q.Patrols || q.Follows >= 0 || q.Carried || WaitsForLift(q) /* v0310-fix-lift */ || q.Enter >= 0 || q.Band >= 0 && q.Band != q.I || q.Ammo >= _d.Squads.LowAmmo || _tick - q.Quiet < back
                || i == SteeredSquad || q.Manning || q.LineState != 0 || q.RoutLeg != 0 || OnErrand(i) || (uint)i < (uint)_crateBack.Length && _crateBack[i] != 0 || (uint)i < (uint)_crateWait.Length && _tick < _crateWait[i] || Standing(q) == 0 || CanFetch(q)) continue;
            Structure? best = null; var bd = from * from; for (var n = 0; n < w.Buildings.Count; n++)
            {
                var s = w.Buildings[n]; if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does != Purpose.Depot || s.Has[(int)Good.Cartridges] - s.Going[(int)Good.Cartridges] <= 0) continue;
                float dx = s.X - q.X, dz = s.Z - q.Z, d = dx * dx + dz * dz; if (d <= bd) { bd = d; best = s; }
            }
            if (best is null) continue;
            if (InDanger(best.X, best.Z) || InDanger((best.X + q.X) / 2, (best.Z + q.Z) / 2))
            {
                if (_tick - _crateSelfSaid[i] >= 60 * ISimView.TicksPerSecond) { _crateSelfSaid[i] = (int)_tick; Log(i, true, Side.Humans, Choice.FetchAmmunition, Why.Dangerous, best.X, best.Z, -1); } continue;
            }
            var why = _fetchWhy; FetchOrder(new Told(OrderKind.Fetch, i, 7, What: best.Number)); _fetchWhy = why; // 7: every kind it takes; the answer is the player's own last one
            if (LiftOfSquad(i) is >= 0 and var mine) { _lifts[mine].Self = true; Log(i, true, Side.Humans, Choice.FetchAmmunition, Why.LowAmmunition, best.X, best.Z, -1); }
        }
    }

    private void StepLift(int k)
    {
        ref var l = ref _lifts[k]; var q = _squads[l.Squad]; var team = 0; var fell = false;
        for (var p = 0; p < 4; p++) { var id = ManOf(l, p); if (id < 0) continue; var s = SlotOf(id); if (s < 0 || !Holds(s, l)) { fell = true; continue; } team++; _liftOf[s] = k + 1; }
        var crate = CrateOf(l);
        if (l.Stage >= LiftLifting && (crate is null || crate.Ruin)) { Release(k); return; } // destroyed while carried: lost, with what was in it
        if (fell || team == 0) { if (l.Stage == LiftToStore) Cancel(k); else Settle(k, l.X, l.Z, false); return; } // a carrier fell: set down here, everything kept
        if (l.Stage >= LiftLifting && l.Stage != LiftLowering && !l.Young /* v0.3.5 (v035-raid): a cradle is never put down for danger: the bugs come for it all the way */ && CrateInDanger(l)) { CrateLater(l); Settle(k, l.X, l.Z, false); Log(l.Squad, true, Side.Humans, Choice.Drop, Why.Crowded, l.X, l.Z, -1); return; } // v0.3.1 (plan 05 H4): bugs or a shell coming: set down here, everything kept
        if (q.Fetcher >= 0 && IsCarrier(q.Fetcher)) q.Fetcher = -1;
        if (l.Stage == LiftToStore)
        {
            var store = l.Crate >= 0 ? crate : (uint)l.StoreSlot < (uint)_w!.Buildings.Count && _w.Buildings[l.StoreSlot].Number == l.Store ? _w.Buildings[l.StoreSlot] : Find(l.Store);
            if (store is null || !store.Stands || store.Side != Side.Humans || store.Doomed && l.Crate < 0 || l.Crate >= 0 && Lifted(store) || q.Enter >= 0 || q.Carried) { Cancel(k); return; }
            if (l.Crate >= 0) { l.X = store.X; l.Z = store.Z; l.Yaw = store.Yaw; }
        }
        else if (l.Stage is LiftLifting or LiftCarrying or LiftToSpot && (q.Enter >= 0 || q.Carried) && !l.Unload) AtTheDoor(ref l, q, k); // into a building or onto a transport: set down at the door or the tailgate
        var lead = SlotOf(l.Man0);
        switch (l.Stage)
        {
            case LiftToStore:
            {
                // all at their handles (or the leader there and the rest near): they lift together
                var ready = true; var near = true; for (var p = 0; p < 4; p++) { var s = SlotOf(ManOf(l, p)); if (s < 0) continue; var (cx, cz) = Corner(l.X, l.Z, l.Yaw, p); var d = MathF.Sqrt((_b[s].X - cx) * (_b[s].X - cx) + (_b[s].Z - cz) * (_b[s].Z - cz)); if (d > 0.9f) ready = false; if (d > 2.5f) near = false; }
                var waited = Waited(ref l, lead); if (ready || near && waited) { if (!LiftUp(k)) return; break; }
                if (waited && l.Still > MathF.Max(1, _d.Supply.CrateStuck) * 3 || NotGetting(ref l, lead)) { Cancel(k); return; } // they can't all get there: given up
                AskThere(ref l, lead);
                break;
            }
            case LiftLifting: l.Up = 1 - Math.Clamp((l.Until - _tick) / (float)LiftTicks, 0, 1); if (_tick >= l.Until) { l.Up = 1; l.Stage = l.Unload ? LiftToSpot : LiftCarrying; l.Still = 0; } break;
            case LiftCarrying or LiftToSpot:
            {
                l.Up = 1; if (lead >= 0) Walked(ref l, lead, q);
                if (l.Stage == LiftToSpot) { float dx = l.ToX - l.X, dz = l.ToZ - l.Z; if (dx * dx + dz * dz < 0.8f * 0.8f) { l.Stage = LiftLowering; l.Until = _tick + LiftTicks; break; } }
                if (Stuck(ref l, lead)) { if (l.Self) WaitForCrate(l.Squad); Settle(k, l.X, l.Z, false); return; }
                break;
            }
            case LiftLowering: l.Up = Math.Clamp((l.Until - _tick) / (float)LiftTicks, 0, 1); if (_tick >= l.Until) { Settle(k, l.X, l.Z, true); return; } break;
        }
        if (crate is { Ruin: false } && l.Stage >= LiftLifting) { crate.X = l.X; crate.Z = l.Z; crate.Yaw = l.Yaw; }
        if (l.Stage == LiftToStore) { for (var p = 0; p < 4; p++) if (SlotOf(ManOf(l, p)) is >= 0 and var s) _task[s].Way = l.Way; } // v0.3.9: on the way there each walks by himself, so each has the long way
        else if (lead >= 0) _task[lead].Way = l.Way;
    }

    /// <summary>v0.3.9: on the way to the store the team walks the war's long way, asked again every 5 s while one of them is far, as the leader does with the crate (Walked): before, they went
    /// straight at it and stood at the first wall or river. Near it (LongWay's 60 m, less the crate's own size) the fine way leads them, once it gets there (v0.3.10, issue 66).</summary>
    private void AskThere(ref CrateLift l, int lead)
    {
        if (lead < 0 || _tick - l.AskedAt < 100) return; l.AskedAt = _tick; var far = false;
        for (var p = 0; p < 4 && !far; p++) { var s = SlotOf(ManOf(l, p)); if (s < 0) continue; float dx = l.X - _b[s].X, dz = l.Z - _b[s].Z; far = dx * dx + dz * dz >= 55 * 55 || NoNearWay(_b[s]); }
        l.Way = far ? 1 + CrateWay(l.X, l.Z, _b[lead].X, _b[lead].Z) : 0;
    }

    /// <summary>v0.3.10: he looked for his way a moment ago, and the near finder didn't get there (LongWay): he still needs the long way, however near he is.</summary>
    private bool NoNearWay(in Body b) => b.WayAt > 0 && _tick - b.WayAt < 20 && !b.WayFine;

    /// <summary>v0.3.9: the leader came nearer: the count of his way round starts again from here.</summary>
    private void Nearer(ref CrateLift l, int lead, float d) { l.StillX = d; l.MarkX = _b[lead].X; l.MarkZ = _b[lead].Z; l.Round = 0; }
    /// <summary>v0.3.9: no nearer in a straight line, yet he walks on (3 m or more since he last got on): he is on his way round a wall or a river, so he isn't stuck, for supply.crateRound metres
    /// at most. So a team shut in, or one that walks to and fro, still gives up.</summary>
    private bool GoingRound(ref CrateLift l, int lead)
    {
        float dx = _b[lead].X - l.MarkX, dz = _b[lead].Z - l.MarkZ, m = MathF.Sqrt(dx * dx + dz * dz); if (m < 3) return false; l.MarkX = _b[lead].X; l.MarkZ = _b[lead].Z; l.Round += m; return l.Round <= _d.Supply.CrateRound;
    }

    /// <summary>v0.3.9: a squad's own fetch came to nothing: it tries again only after supply.crateRetry seconds, so its men stay with it meanwhile.</summary>
    private void WaitForCrate(int squad)
    {
        if ((uint)squad >= (uint)Infantry) return; if (_crateWait.Length != Infantry) _crateWait = new int[Infantry]; _crateWait[squad] = _tick + (int)(MathF.Max(0, _d.Supply.CrateRetry) * ISimView.TicksPerSecond);
    }

    /// <summary>The leader is at his handle and waits for the rest: true once he has (the time counted in Still).</summary>
    private bool Waited(ref CrateLift l, int lead)
    {
        if (lead < 0) return false; var (cx, cz) = Corner(l.X, l.Z, l.Yaw, 0); float dx = _b[lead].X - cx, dz = _b[lead].Z - cz; if (dx * dx + dz * dz > 0.9f * 0.9f) { l.Still = 0; return false; } l.Still += Dt; return l.Still > 2;
    }

    /// <summary>On the way to the store the leader hasn't come 0.5 m nearer his handle for supply.crateStuck x 2 seconds, nor got on round something in his way (GoingRound): true (the fetch is
    /// given up). Counted in Until (ticks).</summary>
    private bool NotGetting(ref CrateLift l, int lead)
    {
        if (lead < 0 || _d.Supply.CrateStuck <= 0) return false; var (cx, cz) = Corner(l.X, l.Z, l.Yaw, 0); float dx = _b[lead].X - cx, dz = _b[lead].Z - cz, d = MathF.Sqrt(dx * dx + dz * dz);
        if (d < 0.9f) { l.Until = 0; return false; } if (l.Until == 0 || d < l.StillX - 0.5f) { Nearer(ref l, lead, d); l.Until = _tick; return false; } if (GoingRound(ref l, lead)) { l.Until = _tick; return false; } return (_tick - l.Until) * Dt > _d.Supply.CrateStuck * 2;
    }

    /// <summary>The team takes hold: a new crate is filled from the supply depot (what was promised, as far as it is there), or the crate on the ground is lifted as it is. False: nothing
    /// to lift (the lift is given up).</summary>
    private bool LiftUp(int k)
    {
        ref var l = ref _lifts[k]; var w = _w!; Structure crate;
        if (l.Crate >= 0) { if (CrateOf(l) is not { Ruin: false } c) { Cancel(k); return false; } crate = c; Unfoot(crate); }
        else
        {
            var depot = Find(l.Store); if (depot is null || !depot.Stands || !Room()) { Cancel(k); return false; } var got = 0;
            Span<int> take = stackalloc int[3]; foreach (var g in AmmoGoods) { var want = WantOf(l, g); depot.Going[(int)g] = Math.Max(0, depot.Going[(int)g] - want); var n = Math.Clamp(depot.Has[(int)g] - depot.Going[(int)g], 0, want); take[AmmoIx(g)] = n; got += n; SetWant(ref l, g, 0); }
            if (got == 0) { Cancel(k); return false; } // nothing there any more
            var placed = Place(CrateKind, l.X, l.Z, l.Yaw, 0); if (placed is null) { Cancel(k); return false; } crate = placed; crate.Built = 1; crate.Known = true; crate.Takes = l.Takes; crate.Version++;
            foreach (var g in AmmoGoods) { var n = take[AmmoIx(g)]; depot.Has[(int)g] -= n; crate.Has[(int)g] += n; } depot.Version++; l.Crate = crate.Number; l.CrateSlot = crate.Slot;
        }
        l.Stage = LiftLifting; l.Until = _tick + LiftTicks; l.Up = 0; l.Still = 0; l.Way = 0; return true;
    }

    /// <summary>The leader walks the crate: its middle follows him (he holds the front left handle), turned along the way it goes. Where he walks: the squad (stage 3), or the spot.</summary>
    private void Walked(ref CrateLift l, int lead, Squad q)
    {
        ref readonly var b = ref _b[lead]; float gx, gz;
        if (l.Stage == LiftToSpot) { gx = l.ToX; gz = l.ToZ; } else { var at = q.Leader >= 0 && q.Leader < _b.Length && _b[q.Leader].Able && !IsCarrier(q.Leader) ? q.Leader : -1; gx = at >= 0 ? _b[at].X : q.X; gz = at >= 0 ? _b[at].Z : q.Z; }
        float dx = gx - l.X, dz = gz - l.Z, far = MathF.Sqrt(dx * dx + dz * dz); if (far > 1.5f) { var want = YawAlong(dx / far, dz / far); var turn = MathF.IEEERemainder(want - l.Yaw, MathF.Tau); l.Yaw += Math.Clamp(turn, -1.2f * Dt, 1.2f * Dt); }
        // the middle is behind and right of the leader's handle
        var (along, across) = Hands; var (fx, fz, rx, rz) = CrateFrame(l.Yaw); l.X = b.X - fx * along + rx * across; l.Z = b.Z - fz * along + rz * across;
        // the long way, asked again every 5 s when it is far
        if (_tick - l.AskedAt >= 100) { l.AskedAt = _tick; float wx = gx - b.X, wz = gz - b.Z; l.Way = wx * wx + wz * wz < 55 * 55 && !NoNearWay(b) ? 0 : 1 + CrateWay(gx, gz, b.X, b.Z); } // v0.3.9: from 55 m (was 80, so from 60 to 80 m he went blind)
    }
    private int CrateWay(float x, float z, float fromX, float fromZ) { var was = GC.GetAllocatedBytesForCurrentThread(); var way = _w!.Ways.Ask(x, z, _tick, fromX, fromZ); _crateBytes -= GC.GetAllocatedBytesForCurrentThread() - was; return way; }

    /// <summary>Where the leader goes now: his handle when the crate stands at the goal. Stage 3 stops by the squad (within 5 m).</summary>
    private (float X, float Z, bool Go) LeadGoal(in CrateLift l)
    {
        float gx, gz; if (l.Stage == LiftToSpot) { gx = l.ToX; gz = l.ToZ; }
        else { var q = _squads[l.Squad]; var at = q.Leader >= 0 && q.Leader < _b.Length && _b[q.Leader].Able && !IsCarrier(q.Leader) ? q.Leader : -1; gx = at >= 0 ? _b[at].X : q.X; gz = at >= 0 ? _b[at].Z : q.Z; float dx = gx - l.X, dz = gz - l.Z; if (dx * dx + dz * dz < 5 * 5) return (0, 0, false); }
        var (cx, cz) = Corner(gx, gz, l.Yaw, 0); return (cx, cz, true);
    }

    /// <summary>The crate has come no nearer where it goes (by 0.5 m) for supply.crateStuck seconds: the team sets it down there (B2 4). StillX: the nearest it came; Still: seconds since.
    /// v0.3.9: with a crate for a place that stands still (the squad holds, or the spot told), a way round counts as getting on (GoingRound).</summary>
    private bool Stuck(ref CrateLift l, int lead)
    {
        var (gx, gz, go) = LeadGoal(l); if (!go || lead < 0) { l.Still = 0; return false; } float dx = gx - _b[lead].X, dz = gz - _b[lead].Z; var d = MathF.Sqrt(dx * dx + dz * dz);
        if (l.Still <= 0 || d < l.StillX - 0.5f) { Nearer(ref l, lead, d); l.Still = Dt; return false; } if ((l.Stage == LiftToSpot || _squads[l.Squad].Order == Order.Hold) && GoingRound(ref l, lead)) { l.Still = Dt; return false; } l.Still += Dt; return _d.Supply.CrateStuck > 0 && l.Still >= _d.Supply.CrateStuck;
    }

    /// <summary>The squad goes into a building or onto a transport: the team sets the crate down at the door or the tailgate, then goes in with them.</summary>
    private void AtTheDoor(ref CrateLift l, Squad q, int self)
    {
        float x, z; if (q.Enter >= 0 && Find(q.Enter) is { } s) (x, z) = DoorOf(s);
        else if (q.Truck >= 0 && q.Truck < _b.Length) { ref readonly var t = ref _b[q.Truck]; var (sn, cs) = MathF.SinCos(t.Yaw); x = t.X - sn * 5; z = t.Z - cs * 5; }
        else return;
        l.ToX = x; l.ToZ = z; if (SpotFor(x, z, l.Yaw, out var sx, out var sz, self)) { l.ToX = sx; l.ToZ = sz; } l.Unload = true; l.Into = -1; if (l.Stage == LiftCarrying) l.Stage = LiftToSpot; l.Still = 0; l.AskedAt = _tick - 1000;
    }

    /// <summary>A carrier fell, Stop, or the team let go: the crate is set down where it is (at once), everything kept.</summary>
    private void Drop(int k) { ref var l = ref _lifts[k]; if (l.Stage == LiftNone) return; if (l.Stage == LiftToStore) Cancel(k); else Settle(k, l.X, l.Z, false); }

    /// <summary>The crate is down: emptied into the supply depot it was put on as far as there is room, then stood where it may stand (the nearest allowed spot), or, if there is none,
    /// what it holds goes into piles there. The team goes back to its squad. One thread.</summary>
    private void Settle(int k, float x, float z, bool lowered)
    {
        ref var l = ref _lifts[k]; var crate = CrateOf(l); if (crate is null || crate.Ruin) { Release(k); return; }
        if (l.Young) { CradleDown(k, crate, x, z, lowered); Release(k); return; } // v0.3.5 (v035-raid): a cradle stands where it is set down; on the ship, its study begins (BattleSim.War.Raid.cs)
        if (lowered && l.Into >= 0 && Find(l.Into) is { } depot && depot.Stands && KindOf(depot).Does == Purpose.Depot)
            foreach (var g in AmmoGoods) { var n = Math.Min(crate.Has[(int)g], RoomFor(depot, g)); if (n <= 0) continue; crate.Has[(int)g] -= n; depot.Has[(int)g] += n; depot.Version++; }
        var empty = true; foreach (var g in AmmoGoods) if (crate.Has[(int)g] > 0) empty = false;
        if (empty && l.Into >= 0) Vanish(crate, false); // all of it went into the depot
        else if (SpotFor(x, z, l.Yaw, out var sx, out var sz, k)) { crate.X = sx; crate.Z = sz; crate.Yaw = l.Yaw; Foot(crate); crate.Version++; }
        else { foreach (var g in AmmoGoods) { var n = crate.Has[(int)g]; crate.Has[(int)g] = 0; if (n > 0) SetDown(x, z, g, n); } Vanish(crate, false); } // nowhere to stand: into piles, nothing lost
        Release(k);
    }

    /// <summary>A fetch given up before anything was lifted: the depot's promise is freed, the team goes back to its squad.</summary>
    private void Cancel(int k)
    {
        ref var l = ref _lifts[k]; if (l.Self) WaitForCrate(l.Squad); if (l.Crate < 0 && Find(l.Store) is { } s) foreach (var g in AmmoGoods) { var n = WantOf(l, g); if (n > 0) s.Going[(int)g] = Math.Max(0, s.Going[(int)g] - n); SetWant(ref l, g, 0); }
        Release(k);
    }

    /// <summary>The team lets go and walks back to its place in the squad (the squad's own order goes on; if only they are left, they are the squad). One thread.</summary>
    private void Release(int k)
    {
        ref var l = ref _lifts[k]; var q = _squads[l.Squad];
        for (var p = 0; p < 4; p++)
        {
            var i = SlotOf(ManOf(l, p)); if (i < 0) continue; if ((uint)i < (uint)_liftOf.Length) _liftOf[i] = 0; ref var b = ref _b[i]; if (b.Job is BodyJob.FetchingCrate or BodyJob.CarryingCrate) { b.Job = BodyJob.None; b.JobOf = 0; }
            if (!b.Able || b.Group != l.Squad) continue; var slot = b.Slot; _task[i] = new Task { Duty = Duty.Hold, X = q.PostX[slot], Z = q.PostZ[slot], Node = q.PostNode[slot], Other = -1, Way = q.Way };
        }
        l = default;
    }

    private void GiveLift(int k) { ref var l = ref _lifts[k]; if (_liftOf.Length != _b.Length) _liftOf = new int[_b.Length]; for (var p = 0; p < 4; p++) { var i = SlotOf(ManOf(l, p)); if (i >= 0) _liftOf[i] = k + 1; } }

    // ---- A carrier's tick (many threads: writes only himself). He never fires while he carries.

    private bool Carrier(int i, ref Body b, FxList fx)
    {
        if ((uint)i >= (uint)_liftOf.Length || _liftOf[i] == 0) return false; ref readonly var l = ref _lifts[_liftOf[i] - 1]; if (l.Stage == LiftNone) return false; var place = PlaceIn(l, b.Id); if (place < 0) return false;
        b.Up = false; b.Burst = 0; b.Reload = MathF.Max(0, b.Reload); var walk = _d.Kinds[b.Kind].Walk * b.Pace; var run = _d.Kinds[b.Kind].Run * b.Pace; var face = Heading(l.Yaw);
        switch (l.Stage)
        {
            case LiftToStore:
            {
                b.Job = BodyJob.FetchingCrate; b.JobOf = l.Young ? (ushort)Math.Max(0, CradleKind) : (ushort)0; var (cx, cz) = Corner(l.X, l.Z, l.Yaw, place);
                if (GoTo(i, ref b, cx, cz, -1, run, 0.5f)) { Move(i, ref b, 0, 0, false); b.Yaw = face; Do(ref b, Act.Idle); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true;
            }
            case LiftLifting or LiftLowering: b.Job = BodyJob.CarryingCrate; b.JobOf = l.Young ? (ushort)Math.Max(0, CradleKind) : (ushort)0; Move(i, ref b, 0, 0, false); b.Yaw = face; Do(ref b, l.Stage == LiftLifting ? Act.CrateLift : Act.CrateLower); return true;
            default:
            {
                b.Job = BodyJob.CarryingCrate; b.JobOf = l.Young ? (ushort)Math.Max(0, CradleKind) : (ushort)0; var pace = walk * (l.Young ? RaidPace : CratePace); // v0.3.5 (v035-raid): a cradle at raid.pace; the hover names it
                if (place == 0) { var (gx, gz, go) = LeadGoal(l); if (!go || GoTo(i, ref b, gx, gz, -1, pace, 0.4f)) { Move(i, ref b, 0, 0, false); b.Yaw = face; } }
                else { var (cx, cz) = Corner(l.X, l.Z, l.Yaw, place); float dx = cx - b.X, dz = cz - b.Z; var behind = MathF.Sqrt(dx * dx + dz * dz); if (GoTo(i, ref b, cx, cz, -1, MathF.Min(run, pace * (1.2f + behind)), 0.25f)) { Move(i, ref b, 0, 0, false); b.Yaw = face; } }
                Do(ref b, Act.CrateCarry); return true;
            }
        }
    }

    // ---- Shown

    /// <summary>The crates being lifted, carried or lowered, for the picture (Crowd/CrateDraw.cs): where, how high, the four men, and how full each bay is.</summary>
    public int CopyLifts(Span<LiftNow> into)
    {
        if (_w is null) return 0; var n = 0; var high = MathF.Max(0, _d.Supply.CrateHigh);
        foreach (ref readonly var l in _lifts.AsSpan())
        {
            if (n == into.Length) break; if (l.Stage < LiftLifting || CrateOf(l) is not { Ruin: false } c) continue; var y = _g.Walk(l.X, l.Z) + l.Up * high;
            into[n++] = l.Young ? new LiftNow(l.X, y, l.Z, l.Yaw, l.Up, l.Man0, l.Man1, l.Man2, l.Man3) { Crate = c.Number, Cartridges = CradleMark, Shells = CradleMark, Rockets = CradleMark } // v0.3.5 (v035-raid): a cradle has no bays (the picture draws it as one)
                : new LiftNow(l.X, y, l.Z, l.Yaw, l.Up, l.Man0, l.Man1, l.Man2, l.Man3) { Crate = c.Number, Cartridges = Share(c, Good.Cartridges), Shells = Share(c, Good.Shells), Rockets = Share(c, Good.Rockets) };
        }
        n = CopyCradlesHeld(into, n); // v0.3.5 (v035-raid): cradles the bugs carry home, on their backs (BattleSim.War.Raid.cs)
        return n;
    }
    /// <summary>How full a crate's bay of one kind is, 0..1, of what the crate holds of it at most (switched on or not).</summary>
    private float Share(Structure c, Good g) => Math.Clamp(c.Has[(int)g] / (float)Math.Max(1, CrateRoom(g)), 0, 1);

    /// <summary>For the window: the squad's team carries a crate now (Unload is lit).</summary>
    private bool CarriesCrate(int squad) => _w is not null && LiftOfSquad(squad) is >= 0 and var k && _lifts[k].Stage >= LiftLifting;
    /// <summary>For the window: some squad of the band carries a crate.</summary>
    private bool BandCarriesCrate(int head) { if (_w is null) return false; for (var k = 0; k < Infantry; k++) if (_squads[k].Band == head && CarriesCrate(k)) return true; return false; }
}
