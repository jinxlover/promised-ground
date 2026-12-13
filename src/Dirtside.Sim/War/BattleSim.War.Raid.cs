using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>v0.3.5 (v035-raid, C17): one young of the Hive out of its nursery, in a cradle. On: in use. Number, Slot: the cradle building. Warren: the Warren it was taken from (its
/// Number); Bit: its egg bit there; Place: its colony (a place of the Hive). Squad: the squad of ours that last carried it and takes it up again when it falls (-1: none; an Unload or a Stop
/// lets it go). Bug, BugId: the Basket bug or Biter sent for it (-1 none); Held: that bug carries it now. CallAt: the tick of its last call. X, Z: where it is; HomeX, HomeZ: where its bug
/// carries it.</summary>
internal struct CradleOut
{
    public bool On, Held; public int Number, Slot, Warren, Bit, Place, Squad, Bug, BugId, CallAt; public float X, Z, HomeX, HomeZ;
}

// v0.3.5 (v035-raid, C17; E:/Dirtside-data/v033-prep/13-objectives.md section 3, E:/Dirtside-data/v035-prep/plan-v035-raid.md): Take one alive.
// - Take alive (a squad's war order, What = a bug Warren): the squad is sent to clear it (EnterRooms) and wishes it. In the nursery the first man of it takes one young instead of breaking it
//   (TakeYoung, from Eggs at the clutch pace); the rest are broken as before. The young lies in a cradle (a building of row "cradle", Purpose.Cradle) outside the Warren's nearest way out.
// - Its team (four men, the crate team) lifts and carries it as a crate (Crates.cs: Young lifts), at raid.pace of a walk, never set down for danger. Once the squad is out of the Warren and
//   within raid.again m, its team takes it up by itself, and again whenever a carrier falls. Unload sets it down; Get takes it up as a crate. Unload on the ship: the study.
// - Every raid.callEvery s it is out, the young calls: its colony wakes and turns toward it (the place's threat), the Hive learns where it is, and a Psybug near men within raid.callReach may
//   summon. Nobody is told: it is seen in the bugs turning.
// - With no man of ours within raid.guard m of it on the ground, the nearest free Basket bug or Biter of its colony within raid.fetchReach (any colony's once its own has fallen) is sent
//   (ErrandCradle), lifts it and carries it home; put into a living Warren, the young is whole again (its egg bit cleared). Nothing is lost for the bugs.
// - It can be destroyed as any building (a ruin, the young dead). Set down on the ship it is studied for raid.studySeconds (Structure.Study; the ship's too, for its panel); then it is gone,
//   empty, and the head of the research queue gains raid.studyShare of its work (WarState.StudyOwed holds it until a paid research is at the head).
// - At most raid.most out at once. The ship's computer player raids too (HumanRaid): never before raid.aiFrom minutes.
// One thread (Step035, the orders, Eggs); a bug's errand step writes only itself. Fixed arrays; nothing is made per tick.
public sealed partial class BattleSim
{
    private const int MostCradles = 8;
    /// <summary>LiftNow's three bay shares are this for a cradle (it has no bays): the picture draws the cradle's own model (Crowd/CrateDraw.cs).</summary>
    public const float CradleMark = -1;
    private static readonly BattleData.RaidData NoRaid = new();
    /// <summary>war.json raid.</summary>
    private BattleData.RaidData Rad => _d.Raid ?? NoRaid;
    private float RaidPace => Math.Clamp(Rad.Pace, 0.1f, 2f);
    private int RaidMost => Math.Clamp(Rad.Most, 0, MostCradles);
    private int CallTicks => Math.Max(1, (int)(MathF.Max(1, Rad.CallEvery) * ISimView.TicksPerSecond));

    /// <summary>The young out of their nurseries (cradles), at most MostCradles.</summary>
    private CradleOut[] _cradles = new CradleOut[MostCradles];
    /// <summary>By squad: the Warren (its Number) it was told to take a young from (-1 none), and since when (tick).</summary>
    private int[] _raidWant = [], _raidWantAt = [];
    /// <summary>By body: the cradle (its place + 1; 0 none) a bug on ErrandCradle goes for. Written on one thread (StepRaid); the bug reads it.</summary>
    private int[] _cradleOf = [];
    /// <summary>The computer player's raid: the Warren (its Number; -1 none), the cradle it took (-1 none), its escort's first man's Id, the tick it last told its squads where to go;
    /// Warrens it raided and found no young in (a ring of eight Numbers, -1 none).</summary>
    private int _raidWarren = -1, _raidCradle = -1, _raidEscortId, _raidAsked;
    private int[] _raidSpent = [-1, -1, -1, -1, -1, -1, -1, -1]; private int _raidSpentN;
    [Save.Made("from the data")] private int _cradleKind1;
    private int CradleKind { get { if (_cradleKind1 == 0) _cradleKind1 = 1 + BuildingKind("cradle"); return _cradleKind1 - 1; } }

    private void SizeRaid()
    {
        if (_raidWant.Length != Infantry) { _raidWant = new int[Infantry]; Array.Fill(_raidWant, -1); _raidWantAt = new int[Infantry]; }
        if (_raidWantAt.Length != Infantry) _raidWantAt = new int[Infantry];
        if (_cradleOf.Length != _b.Length) Array.Resize(ref _cradleOf, _b.Length);
        if (_cradles.Length != MostCradles) Array.Resize(ref _cradles, MostCradles);
        if (_raidSpent.Length != 8) { _raidSpent = new int[8]; Array.Fill(_raidSpent, -1); }
    }

    private int CradlesOut() { var n = 0; foreach (ref readonly var c in _cradles.AsSpan()) if (c.On) n++; return n; }
    private int CradleIndex(int number) { for (var k = 0; k < _cradles.Length; k++) if (_cradles[k].On && _cradles[k].Number == number) return k; return -1; }
    /// <summary>Its cradle building (standing or a ruin), or null when it is gone.</summary>
    private Structure? CradleBuilding(in CradleOut c)
    {
        var w = _w!; return (uint)c.Slot < (uint)w.Buildings.Count && w.Buildings[c.Slot].Number == c.Number ? w.Buildings[c.Slot] : Find(c.Number);
    }
    private static bool IsYoung(RoomFile.Egg e) => e.Piece == "warren_young";
    /// <summary>A cradle (Deconstruct never marks one: it is carried, set down, fetched or destroyed, never taken down).</summary>
    private bool Cradled(Structure s) => KindOf(s).Does == Purpose.Cradle;

    /// <summary>A Warren still holding a young (its nursery's young piece not broken nor taken).</summary>
    private bool YoungLeft(Structure s)
    {
        var rn = RoomsOf(s); var p = rn is null ? null : PlanOf(rn); if (rn is null || p is null) return false;
        foreach (var e in p.F.Eggs) if (IsYoung(e) && (rn.EggsGone & 1u << e.Bit) == 0) return true; return false;
    }

    /// <summary>The colony a Warren belongs to: the place whose Warren it is, else the place it is a work of (the nearest within 400 m), else the nearest standing place.</summary>
    private int ColonyOf(Structure s)
    {
        var m = _hive; for (var k = 0; k < m.Places.Count; k++) if (m.Places[k].Warren == s) return k; var p = PlaceOfWork(s); return p >= 0 ? p : NearestPlace(s.X, s.Z);
    }

    // ---- The order, and the take in the nursery

    /// <summary>Take alive: Group a squad of ours, What a living bug Warren with a young left. The squad is sent in to clear it and wishes it. Why not: in FetchWhy (the hands read it).</summary>
    partial void TakeAliveOrder(in Told o)
    {
        _fetchWhy = "Can't take"; if (_w is null || (uint)o.Group >= (uint)Infantry || CradleKind < 0) return; SizeRaid(); var q = _squads[o.Group]; if (q.Used == 0 || q.Trade != Trade.Soldiers) return;
        if (LiftOfSquad(q.I) >= 0) { _fetchWhy = "Already carrying"; return; }
        _fetchWhy = "Not a warren"; if (Find(o.What) is not { } s || s.Side != Side.Bugs || !s.Stands || KindOf(s).Does != Purpose.Warren) return;
        _fetchWhy = "No young left"; if (!YoungLeft(s)) return;
        _fetchWhy = "One at a time"; if (CradlesOut() >= RaidMost) return;
        _fetchWhy = "Too few men"; if (Standing(q) <= CrateTeam) return;
        RaidWish(q.I, s.Number); GiveSquad(q, new Told(OrderKind.Move, q.I, s.X, s.Z, What: 2)); // in, room by room (Clear.cs)
        if (q.Enter != s.Number && !KeptInto(q.I) /* v0310-fix-lift: in the air: in when they are out */) { _raidWant[q.I] = -1; _fetchWhy = "Can't go in"; return; }
        _fetchWhy = "";
    }

    private void RaidWish(int squad, int warren) { SizeRaid(); if ((uint)squad >= (uint)_raidWant.Length) return; _raidWant[squad] = warren; _raidWantAt[squad] = _tick; }

    /// <summary>Eggs, at the clutch pace: a man of a squad that wishes this Warren stands in a room with a young: he takes it alive (took: no clutch is broken this time).</summary>
    partial void TakeYoung(Structure s, RoomsNow rn, RoomPlan p, RoomFile.Egg e, ref bool took)
    {
        if (_w is null || s.Side != Side.Bugs || _raidWant.Length != Infantry || KindOf(s).Does != Purpose.Warren || CradleKind < 0 || CradlesOut() >= RaidMost) return;
        foreach (var g in p.F.Eggs)
        {
            var bit = 1u << g.Bit; if (!IsYoung(g) || (rn.EggsGone & bit) != 0 || (rn.OursIn & ~rn.BugsIn & 1u << g.Room) == 0) continue;
            for (var k = 0; k < rn.InN; k++)
            {
                var i = rn.In[k]; if ((uint)i >= (uint)_b.Length) continue; ref readonly var b = ref _b[i];
                if (b.Side != Side.Humans || !b.Able || b.Room - 1 != g.Room || (uint)b.Group >= (uint)Infantry || _raidWant[b.Group] != s.Number) continue;
                if (TakeOne(s, rn, p, g, i)) took = true; return;
            }
        }
    }

    /// <summary>He wraps the young; it is carried out and set down in its cradle outside the nearest way out (it stands there until his squad is out to carry it). False: no room.</summary>
    private bool TakeOne(Structure s, RoomsNow rn, RoomPlan p, RoomFile.Egg g, int man)
    {
        var kind = CradleKind; if (kind < 0 || !Room()) return false; ref var b = ref _b[man]; var d = KindOf(s);
        var exit = NearestExit(s, p, rn, b.X, b.Z); var o = exit >= 0 ? ExitOut(s, p, rn, exit) : new Vector2(s.X, s.Z + d.HalfDeep + 4);
        float ax = o.X - s.X, az = o.Y - s.Z, al = MathF.Max(0.1f, MathF.Sqrt(ax * ax + az * az)); ax /= al; az /= al; var door = MathF.Max(0, Rad.DoorOut); float x = o.X + ax * door, z = o.Y + az * door; var yaw = YawAlong(-az, ax); // across the way out
        if (SpotFor(x, z, yaw, out var sx, out var sz, -1, kind)) { x = sx; z = sz; }
        var slot = -1; for (var k = 0; k < _cradles.Length; k++) if (!_cradles[k].On) { slot = k; break; } if (slot < 0) return false;
        var c = Place(kind, x, z, yaw, 0); if (c is null) return false; c.Built = 1; c.Known = true; c.BugKnown = true; c.Version++; Foot(c); // made whole at once, as a crate is (no Finish: no building done)
        rn.EggsGone |= 1u << g.Bit; s.Version++; var at = World(s, g.At[0], g.At[2]); b.Act = Act.CrateLift; b.ActTime = 0; b.Yaw = b.AimYaw = MathF.Atan2(at.X - b.X, at.Y - b.Z);
        _cradles[slot] = new CradleOut { On = true, Number = c.Number, Slot = c.Slot, Warren = s.Number, Bit = g.Bit, Place = ColonyOf(s), Squad = b.Group, Bug = -1, BugId = -1, CallAt = _tick - CallTicks, X = x, Z = z };
        _raidWant[b.Group] = -1; return true;
    }

    // ---- Carried: set down, the ship

    /// <summary>The ship's ground (and raid.shipReach m round it) holds x, z: an Unload there is on the ship.</summary>
    private bool ShipNear(float x, float z)
    {
        var ship = _w!.Ship; if (ship.Ruin) return false; var d = KindOf(ship); var (sn, cs) = MathF.SinCos(ship.Yaw); float dx = x - ship.X, dz = z - ship.Z, reach = MathF.Max(0, Rad.ShipReach);
        return MathF.Abs(dx * cs - dz * sn) <= d.HalfWide + reach && MathF.Abs(dx * sn + dz * cs) <= d.HalfDeep + reach;
    }

    /// <summary>How far from the ship's middle a cradle is set down for its study: past its longer half by raid.shipOut, so it stands clear of the ship's ground whichever side its team
    /// comes from (a crate never stands within a building's longer half: CrateFits).</summary>
    private float ShipRing(Structure ship) { var d = KindOf(ship); return MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, Rad.ShipOut); }

    /// <summary>A cradle at x, z is still at the ship for its study: within ShipRing and the reach Settle may move it by (supply.crateSetFrom), and a metre more.</summary>
    private bool AtShip(float x, float z)
    {
        var ship = _w!.Ship; if (!ship.Stands) return false; var r = ShipRing(ship) + MathF.Max(0, _d.Supply.CrateSetFrom) + 1; float dx = x - ship.X, dz = z - ship.Z; return dx * dx + dz * dz <= r * r;
    }

    /// <summary>UnloadOne, no supply depot there: a cradle unloaded on the ship goes down beside it, on the side its team comes from, for its study.</summary>
    partial void ShipUnder(int lift, ref float x, ref float z)
    {
        if ((uint)lift >= (uint)_lifts.Length) return; ref var l = ref _lifts[lift]; if (!l.Young || !ShipNear(x, z)) return; var ship = _w!.Ship;
        l.Into = ship.Number; float ax = l.X - ship.X, az = l.Z - ship.Z, al = MathF.Max(0.1f, MathF.Sqrt(ax * ax + az * az)); var off = ShipRing(ship); // the study holds while AtShip: the same ring
        x = ship.X + ax / al * off; z = ship.Z + az / al * off;
    }

    /// <summary>Settle, for a cradle: it stands where it may (the nearest spot; none: where it is); lowered by an Unload on the ship, its study begins. Set down by a fall, its team's squad
    /// takes it up again; set down on purpose, nobody does.</summary>
    private void CradleDown(int k, Structure crate, float x, float z, bool lowered)
    {
        ref var l = ref _lifts[k]; if (SpotFor(x, z, l.Yaw, out var sx, out var sz, k, crate.Kind)) { x = sx; z = sz; }
        crate.X = x; crate.Z = z; crate.Yaw = l.Yaw; Foot(crate); crate.Version++; var ship = _w!.Ship;
        if (lowered && l.Into >= 0 && l.Into == ship.Number && ship.Stands) crate.Study = _tick + Math.Max(1, (int)(MathF.Max(1, Rad.StudySeconds) * ISimView.TicksPerSecond));
        var ci = CradleIndex(crate.Number); if (ci < 0) return; ref var c = ref _cradles[ci]; c.X = x; c.Z = z; c.Squad = lowered ? -1 : l.Squad;
    }

    /// <summary>Stop: the cradle its team set down is not taken up again by itself.</summary>
    private void CradleLetGo(int number) { var ci = CradleIndex(number); if (ci >= 0) _cradles[ci].Squad = -1; }

    /// <summary>For Lifted (any thread, reads only): a bug carries this cradle home now.</summary>
    private bool BugHolds(Structure s) { foreach (ref readonly var c in _cradles.AsSpan()) if (c.On && c.Held && c.Number == s.Number) return true; return false; }

    /// <summary>CopyLifts: the cradles the bugs carry, on the carrier's back, along its way.</summary>
    private int CopyCradlesHeld(Span<LiftNow> into, int n)
    {
        foreach (ref readonly var c in _cradles.AsSpan())
        {
            if (n >= into.Length) break; if (!c.On || !c.Held || (uint)c.Bug >= (uint)_b.Length || _b[c.Bug].Id != c.BugId) continue; ref readonly var b = ref _b[c.Bug];
            var y = _g.Walk(b.X, b.Z) + _d.Kinds[b.Kind].Height * 0.55f; into[n++] = new LiftNow(b.X, y, b.Z, YawAlong(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)), 1) { Crate = c.Number, Cartridges = CradleMark, Shells = CradleMark, Rockets = CradleMark };
        }
        return n;
    }

    // ---- Once a second (Step035): wishes, the study's gain, each young's call, its fetching home, its study

    partial void StepRaid()
    {
        if (_w is not { } w || CradleKind < 0) return; SizeRaid(); const int T = ISimView.TicksPerSecond;
        for (var k = 0; k < _raidWant.Length; k++) if (_raidWant[k] >= 0 && (_squads[k].Used == 0 || _squads[k].Enter != _raidWant[k] && !KeptInto(k) && _tick - _raidWantAt[k] > MathF.Max(0, Rad.WishSeconds) * T)) _raidWant[k] = -1; // told elsewhere
        GiveOwed(w); var bugs = !Frozen(Side.Bugs); var study = 0;
        for (var ci = 0; ci < _cradles.Length; ci++)
        {
            ref var c = ref _cradles[ci]; if (!c.On) continue; var s = CradleBuilding(c);
            if (s is null || s.Ruin) { EndFetch(ref c); c.On = false; continue; } // destroyed (the young is dead) or gone: its call stops
            if (c.Held) { if (!Carried(ref c, s)) continue; }
            else if (Lifted(s)) { c.X = s.X; c.Z = s.Z; if (c.Bug >= 0) EndFetch(ref c); s.Study = 0; var k = LiftOf(s.Number); if (k >= 0) c.Squad = _lifts[k].Squad; } // ours carry it: no study while carried
            else
            {
                c.X = s.X; c.Z = s.Z;
                if (s.Study > 0) { if (!AtShip(s.X, s.Z)) s.Study = 0; else if (_tick >= s.Study) { StudyDone(ref c, s, w); continue; } else study = Math.Max(study, s.Study); }
                if (c.Squad >= 0) TakeUpAgain(ref c, s);
                if (bugs) Fetch(ref c, ci, s);
            }
            if (bugs && _tick - c.CallAt >= CallTicks) { c.CallAt = _tick; Call(in c); }
            if (PersonBugs) BugSaw(s); // the bugs always see their young
        }
        if (w.Ship is { Ruin: false } ship && ship.Study != study) { ship.Study = study; ship.Version++; } // the ship's panel: "Study 2:10"
    }

    /// <summary>The lift carrying this cradle (or going for it), or -1.</summary>
    private int LiftOf(int number) { for (var k = 0; k < _lifts.Length; k++) if (_lifts[k].Stage != LiftNone && _lifts[k].Crate == number) return k; return -1; }

    /// <summary>A cradle set down by a fall: its squad's team takes it up again once the squad is out of any building and within raid.again m (FetchOrder, as Get crate).</summary>
    private void TakeUpAgain(ref CradleOut c, Structure s)
    {
        if ((uint)c.Squad >= (uint)Infantry) { c.Squad = -1; return; } var q = _squads[c.Squad]; if (q.Used == 0 || q.Trade != Trade.Soldiers || Standing(q) == 0) { c.Squad = -1; return; }
        if (Claimed(s) || LiftOfSquad(q.I) >= 0 || q.Enter >= 0 || q.Carried || q.Band >= 0 && q.Band != q.I) return; var again = MathF.Max(0, Rad.Again);
        if ((q.X - s.X) * (q.X - s.X) + (q.Z - s.Z) * (q.Z - s.Z) > again * again) return; var why = _fetchWhy; FetchOrder(new Told(OrderKind.Fetch, q.I, 0, What: s.Number)); _fetchWhy = why;
    }

    /// <summary>The young calls: its colony wakes and turns toward it, the Hive learns where it is, and (the computer's Hive) a Psybug near men within raid.callReach may summon.</summary>
    private void Call(in CradleOut c)
    {
        var m = _hive; float x = c.X, z = c.Z;
        if ((uint)c.Place < (uint)m.Places.Count && m.Places[c.Place].State == HivePlace.Standing) { WakePlace(c.Place, x, z); var p = m.Places[c.Place]; p.ThreatAt = _tick; p.ThreatX = x; p.ThreatZ = z; }
        Spotted(x, z, Math.Max(1, CountNear(x, z, MathF.Max(1, Rad.Guard) * 2, Side.Humans)), false, 0); Think("The young calls: its colony turns toward it", x, z);
        if (HiveMinded) return; var reach = MathF.Max(0, Rad.CallReach); var eyes = MathF.Max(20, _d.Hive.Eyes);
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || Wild(h) || (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) > reach * reach || CountNear(h.X, h.Z, eyes, Side.Humans) == 0) continue;
            if (!CanSummon(h, out var psybug, out _)) continue; if (StartSummon(h, psybug, x, z, false)) break;
        }
    }

    // ---- The bugs take it back

    /// <summary>On the ground with no man of ours within raid.guard: the nearest free Basket bug or Biter of its colony within raid.fetchReach is sent (any colony's once its own has fallen);
    /// at it, it lifts it. A man coming near, or our team going for it, ends the errand.</summary>
    private void Fetch(ref CradleOut c, int ci, Structure s)
    {
        var guarded = CountNear(s.X, s.Z, MathF.Max(0, Rad.Guard), Side.Humans) > 0 || (uint)c.Squad < (uint)Infantry && _squads[c.Squad].Used > 0 && _squads[c.Squad].Enter == c.Warren && Standing(_squads[c.Squad]) > 0; // its squad still clearing the Warren keeps it
        if (c.Bug >= 0)
        {
            if (guarded || Claimed(s) || !FetcherOk(c)) { EndFetch(ref c); return; }
            ref var b = ref _b[c.Bug]; var reach = _d.Kinds[b.Kind].Radius + 3f; if ((b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z) > reach * reach) return;
            c.Held = true; Unfoot(s); s.Version++; var home = HomeOf(c); c.HomeX = home.X; c.HomeZ = home.Y; _task[c.Bug].Duty = Duty.Carry; Stir(c.Bug); /* v0.3.7 (pace, S1) */ Think("A Basket bug lifts the young to carry it home", s.X, s.Z); return;
        }
        if (guarded || Claimed(s)) return; var m = _hive; var own = (uint)c.Place < (uint)m.Places.Count && m.Places[c.Place].State == HivePlace.Standing;
        var far = MathF.Max(0, Rad.FetchReach); var bd = far * far; var best = -1;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || Wild(h) || own && ((uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] != c.Place)) continue;
            if ((h.X - s.X) * (h.X - s.X) + (h.Z - s.Z) * (h.Z - s.Z) > (far + MathF.Max(0, Rad.FetchMore)) * (far + MathF.Max(0, Rad.FetchMore))) continue; // its bugs keep near it
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref readonly var b = ref _b[i]; if (b.Role is not (Role.Porter or Role.Biter) || !b.Able || b.Gone || b.Riding || InRoom(b) || b.Load != 0 || b.Carries >= 0 || Errand(i) != ErrandNone) continue;
                var d = (b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z); if (d < bd) { bd = d; best = i; }
            }
        }
        if (best < 0) return; Stir(best); ref var f = ref _b[best]; _errand[best] = ErrandCradle; _cradleOf[best] = ci + 1; c.Bug = best; c.BugId = f.Id; c.Held = false;
        f.Threat = -1; f.Wait = 0; f.Work = 0; if (f.InTrench) { f.InTrench = false; f.Node = -1; } _task[best] = new Task { Duty = Duty.Fetch, X = s.X, Z = s.Z, Node = -1, Other = -1 };
        Think("A Basket bug goes for the young", s.X, s.Z);
    }

    /// <summary>The bug sent for it is still on that errand.</summary>
    private bool FetcherOk(in CradleOut c) => (uint)c.Bug < (uint)_b.Length && (uint)c.Bug < (uint)_cradleOf.Length && _b[c.Bug].Id == c.BugId && _b[c.Bug].Able && !_b[c.Bug].Gone && Errand(c.Bug) == ErrandCradle;

    /// <summary>The bug's errand ends (its cradle is set down where it is if it was carrying it).</summary>
    private void EndFetch(ref CradleOut c)
    {
        if (c.Bug >= 0 && (uint)c.Bug < (uint)_b.Length && _b[c.Bug].Id == c.BugId && Errand(c.Bug) == ErrandCradle)
        {
            var i = c.Bug; _errand[i] = ErrandNone; if ((uint)i < (uint)_cradleOf.Length) _cradleOf[i] = 0; ref var b = ref _b[i]; b.Work = 0; if (b.Act is Act.Work or Act.Carry) Do(ref b, Act.Idle); ref var t = ref _task[i]; t.Duty = Duty.Rest; t.Other = -1;
        }
        if (c.Held && CradleBuilding(c) is { Ruin: false } s) { if (SpotFor(c.X, c.Z, s.Yaw, out var sx, out var sz, -1, s.Kind)) { c.X = sx; c.Z = sz; } s.X = c.X; s.Z = c.Z; Foot(s); s.Version++; } // set down where it fell
        c.Bug = -1; c.BugId = -1; c.Held = false;
    }

    /// <summary>A bug carries it: it follows the bug; killed or let go, it is set down there; at a living Warren (or the Hive), the young is whole again. False: done with this cradle.</summary>
    private bool Carried(ref CradleOut c, Structure s)
    {
        if (!FetcherOk(c)) { EndFetch(ref c); return true; } ref readonly var b = ref _b[c.Bug]; c.X = b.X; c.Z = b.Z; s.X = b.X; s.Z = b.Z; s.Yaw = YawAlong(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw));
        var home = CradleHome(c); if (home is null) { c.Held = false; Vanish(s, false); EndFetch(ref c); c.On = false; return false; } // nowhere left to take it: it is gone with its bug
        c.HomeX = home.X; c.HomeZ = home.Z; var d = KindOf(home); var near = MathF.Max(d.HalfWide, d.HalfDeep) + 6; if ((b.X - home.X) * (b.X - home.X) + (b.Z - home.Z) * (b.Z - home.Z) > near * near) return true;
        if (RoomsOf(home) is { } rn && PlanOf(rn) is { } p) // the young is whole again in a nursery: its own bit at its own Warren, else the first young taken or broken there
        {
            var bit = home.Number == c.Warren ? 1u << c.Bit : 0; if (bit == 0) foreach (var e in p.F.Eggs) if (IsYoung(e) && (rn.EggsGone & 1u << e.Bit) != 0) { bit = 1u << e.Bit; break; }
            if (bit != 0) { rn.EggsGone &= ~bit; home.Version++; }
        }
        Think("The young is carried home and put back to grow", home.X, home.Z); c.Held = false; Vanish(s, false); EndFetch(ref c); c.On = false; return false;
    }

    /// <summary>Where a bug takes the young: its own Warren standing, else its colony's Warren, else the nearest living Warren, else the Hive. Null: none stands.</summary>
    private Structure? CradleHome(in CradleOut c)
    {
        if (Find(c.Warren) is { Side: Side.Bugs, Ruin: false } own && own.Stands) return own; var m = _hive;
        if ((uint)c.Place < (uint)m.Places.Count && m.Places[c.Place].Warren is { Ruin: false } colony && colony.Stands) return colony;
        Structure? best = null; var bd = float.MaxValue; foreach (var s in _w!.Buildings) { if (s.Side != Side.Bugs || !s.Stands || KindOf(s).Does != Purpose.Warren) continue; var d = (s.X - c.X) * (s.X - c.X) + (s.Z - c.Z) * (s.Z - c.Z); if (d < bd) { bd = d; best = s; } }
        return best ?? (_w.Hive is { Ruin: false } hive ? hive : null);
    }
    private Vector2 HomeOf(in CradleOut c) => CradleHome(c) is { } h ? new Vector2(h.X, h.Z) : new Vector2(c.X, c.Z);

    /// <summary>OnErrand for ErrandCradle (many threads: writes only this body): to the cradle at a run, then (it lifted it) home at raid.pace of its walk.</summary>
    private bool CradleErrand(int i, ref Body b, BattleData.KindData k, float pace)
    {
        var ci = (uint)i < (uint)_cradleOf.Length ? _cradleOf[i] - 1 : -1; if ((uint)ci >= (uint)_cradles.Length || !_cradles[ci].On) { Move(i, ref b, 0, 0, false); if (b.Act != Act.Idle) Do(ref b, Act.Idle); return true; } // StepRaid ends it
        ref readonly var c = ref _cradles[ci];
        if (c.Held && c.Bug == i) { if (WalkTo(i, ref b, c.HomeX, c.HomeZ, 3, k.Walk * pace * RaidPace, Act.Carry)) { if (b.Act != Act.Idle) Do(ref b, Act.Idle); } return true; }
        if (!WalkTo(i, ref b, c.X, c.Z, k.Radius + 1.6f, k.Run * pace, Act.Run)) return true;
        b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(c.X - b.X, c.Z - b.Z), k.Turn * Dt); b.Work = 0; if (b.Act != Act.Work) Do(ref b, Act.Work); return true; // at it: takes hold (StepRaid lifts it)
    }

    // ---- The study at the ship

    /// <summary>The study is over: the cradle is gone, empty; the head research gains raid.studyShare of its work (held until a paid research is at the head).</summary>
    private void StudyDone(ref CradleOut c, Structure s, WarState w)
    {
        s.Study = 0; Vanish(s, true); EndFetch(ref c); c.On = false; w.StudyOwed += Math.Clamp(Rad.StudyShare, 0, 1); GiveOwed(w);
    }

    /// <summary>What a study gave and no research took yet goes to the research at the head of the ship's queue once it is paid for (the rest to the next).</summary>
    private void GiveOwed(WarState w)
    {
        if (w.StudyOwed <= 0 || w.Ship is not { Ruin: false } ship) return; var at = Head(ship, true); if (at < 0) return; var make = ship.Queue[at]; ResearchSized();
        if ((uint)make >= (uint)w.ResearchPart.Length || !w.ResearchPaid[make]) return; var room = MathF.Max(0, 1 - w.ResearchPart[make]); var add = MathF.Min(room, w.StudyOwed);
        w.ResearchPart[make] += add; w.StudyOwed = MathF.Max(0, w.StudyOwed - add); if (w.StudyOwed < 1e-4f) w.StudyOwed = 0;
    }

    // ---- The ship's computer player raids too (an errand: its Clearing squad and an escort, taken back from the commander and handed back after)

    partial void HumanRaid()
    {
        if (_w is not { } w || Spectated || CradleKind < 0) return; SizeRaid(); var m = _humans; var r = Rad; const float T = ISimView.TicksPerSecond;
        if (m.Raid >= 0) { HumanRaiding(); return; }
        if (_tick < MathF.Max(0, r.AiFrom) * 60 * T || _tick < m.RaidNext || CradlesOut() >= RaidMost) return; var n = HumanNames();
        Structure? warren = null; var bd = float.MaxValue; // the nearest bug Warren our side knows standing, within raid.aiReach past our edge, not raided in vain
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Bugs || !s.Known || s.SeenRuin || KindOf(s).Does != Purpose.Warren || Array.IndexOf(_raidSpent, s.Number) >= 0 || EdgeDepth(s.X, s.Z) < -MathF.Max(0, r.AiReach)) continue;
            var d = (s.X - w.Ship.X) * (s.X - w.Ship.X) + (s.Z - w.Ship.Z) * (s.Z - w.Ship.Z); if (d < bd) { bd = d; warren = s; }
        }
        if (warren is null) return; int raider = -1, escort = -1; float rd = float.MaxValue, ed = float.MaxValue;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Used == 0 || q.Aide != 2 || q.Trade != Trade.Soldiers || q.Band >= 0 || q.Carried || q.Enter >= 0 || OnErrand(k) || LiftOfSquad(k) >= 0 || !Clearing(n, q) || Standing(q) <= CrateTeam) continue;
            var d = (q.X - warren.X) * (q.X - warren.X) + (q.Z - warren.Z) * (q.Z - warren.Z); if (d < rd) { rd = d; raider = k; }
        }
        if (raider < 0) return; var rq = _squads[raider];
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (k == raider || q.Used == 0 || q.Aide != 2 || q.Trade != Trade.Soldiers || q.Band >= 0 || q.Carried || OnErrand(k) || Standing(q) == 0) continue;
            var d = (q.X - rq.X) * (q.X - rq.X) + (q.Z - rq.Z) * (q.Z - rq.Z); if (d < ed) { ed = d; escort = k; }
        }
        if (escort < 0) return;
        m.Raid = raider; m.RaidId = _b[rq.First].Id; m.RaidStage = 1; m.RaidSince = _tick; m.RaidEscort = escort; _raidEscortId = _b[_squads[escort].First].Id; _raidWarren = warren.Number; _raidCradle = -1;
        m.RaidNext = _tick + (int)(MathF.Max(1, r.AiEvery) * 60 * T); _raidAsked = _tick; RaidWish(raider, warren.Number);
        HumanDecide(raider, new Told(OrderKind.Move, raider, warren.X, warren.Z, What: 2)); HumanDecide(escort, new Told(OrderKind.Move, escort, warren.X, warren.Z));
    }

    /// <summary>The raid under way. 1: the Clearing squad clears the Warren (its wish kept); a young taken: 2, out of the Warren to it, carried home and unloaded at the ship;
    /// standing at the ship: 3, guarded while it is studied. Losing it (a bug carries it, or bugs and none of ours by it): a shelling on it if one is ready. raid.aiMost minutes: given up.</summary>
    private void HumanRaiding()
    {
        var m = _humans; var r = Rad; const float T = ISimView.TicksPerSecond; var k = m.Raid; var w = _w!;
        if (!ErrandSquad(k, m.RaidId)) { EndRaid(false); return; } if (m.RaidEscort >= 0 && !ErrandSquad(m.RaidEscort, _raidEscortId)) m.RaidEscort = -1;
        if (_tick - m.RaidSince > MathF.Max(1, r.AiMost) * 60 * T) { EndRaid(m.RaidStage == 1); return; } // given up (its time runs only while nothing goes on: carried or studied, it is kept up to now below)
        var q = _squads[k]; var tell = _tick - _raidAsked >= MathF.Max(1, r.AiTell) * T; // its squads are told again at most every raid.aiTell s
        if (m.RaidStage == 1)
        {
            for (var ci = 0; ci < _cradles.Length; ci++) if (_cradles[ci].On && _cradles[ci].Warren == _raidWarren && _cradles[ci].Squad == k) { _raidCradle = _cradles[ci].Number; break; }
            if (_raidCradle >= 0) { m.RaidStage = 2; m.RaidSince = _tick; if ((uint)k < (uint)_raidWant.Length) _raidWant[k] = -1; tell = true; }
            else
            {
                if (Find(_raidWarren) is not { } wr || wr.SeenRuin) { EndRaid(false); return; } RaidWish(k, _raidWarren);
                if (tell && q.Enter != _raidWarren) { _raidAsked = _tick; HumanDecide(k, new Told(OrderKind.Move, k, wr.X, wr.Z, What: 2)); if (m.RaidEscort >= 0) HumanDecide(m.RaidEscort, new Told(OrderKind.Move, m.RaidEscort, wr.X, wr.Z)); }
                return;
            }
        }
        var ci2 = CradleIndex(_raidCradle); if (ci2 < 0 || CradleBuilding(_cradles[ci2]) is not { Ruin: false } s) { EndRaid(false); return; } var c = _cradles[ci2]; // studied, taken home, or dead
        var lift = LiftOfSquad(k); var ours = lift >= 0 && _lifts[lift].Crate == s.Number;
        if (c.Held || !ours && !Lifted(s) && CountNear(s.X, s.Z, MathF.Max(0, r.Guard), Side.Humans) == 0 && CountNear(s.X, s.Z, MathF.Max(0, r.Guard), Side.Bugs) > 0) Scorch(c.X, c.Z); // rather dead than theirs
        if (m.RaidStage == 2)
        {
            if (ours && _lifts[lift].Stage >= LiftLifting) m.RaidSince = _tick; // carried: the long walk home is not given up
            if (ours && _lifts[lift].Stage >= LiftLifting && !_lifts[lift].Unload) { HumanDecide(k, new Told(OrderKind.Unload, k, w.Ship.X, w.Ship.Z)); _raidAsked = _tick; return; } // to the ship
            if (s.Study > 0 && !ours) { m.RaidStage = 3; m.RaidSince = _tick; tell = true; }
            else
            {
                if (!tell) return; _raidAsked = _tick;
                if (ours && _lifts[lift].Unload) { HumanDecide(k, new Told(OrderKind.Move, k, w.Ship.X, w.Ship.Z)); if (m.RaidEscort >= 0) HumanDecide(m.RaidEscort, new Told(OrderKind.Move, m.RaidEscort, q.X, q.Z)); return; } // the squad walks home with its team
                if (!ours && !c.Held && !Lifted(s)) _cradles[ci2].Squad = k; // on the ground, not studied: its team takes it up once the squad is by it (TakeUpAgain)
                if (!ours) HumanDecide(k, new Told(OrderKind.Move, k, s.X, s.Z)); if (m.RaidEscort >= 0) HumanDecide(m.RaidEscort, new Told(OrderKind.Move, m.RaidEscort, s.X, s.Z)); // to it (out of the Warren), so its team takes it up
                return;
            }
        }
        if (s.Study > 0) m.RaidSince = _tick; else { m.RaidStage = 2; m.RaidSince = _tick; _raidAsked = _tick - (int)(MathF.Max(1, r.AiTell) * T); return; } // studied: kept; the study broken off (moved away): back to carrying it
        if (!tell) return; _raidAsked = _tick; HumanDecide(k, new Told(OrderKind.Move, k, s.X, s.Z)); if (m.RaidEscort >= 0) HumanDecide(m.RaidEscort, new Told(OrderKind.Move, m.RaidEscort, s.X, s.Z)); // guards it while it is studied
    }

    /// <summary>A shelling on the spot, if one is ready and none of ours would be under it.</summary>
    private void Scorch(float x, float z)
    {
        for (var n = 0; n < _d.Calls.Length; n++)
        {
            if (_d.Calls[n].Kind != CallKind.Shelling || CallWhyNot(n, out _) != "") continue; var o = CallAt(n, x, z, x, z); var g = GuessCall(o); if (g.Can && g.Ours == 0) { HumanDecide(KeyCall + n, o); return; }
        }
    }

    /// <summary>The raid is over: both squads go back to the commander. Spent: nothing was taken there (that Warren is not raided again).</summary>
    private void EndRaid(bool spent)
    {
        var m = _humans; if (spent && _raidWarren >= 0) { _raidSpent[_raidSpentN % _raidSpent.Length] = _raidWarren; _raidSpentN++; }
        if ((uint)m.Raid < (uint)_raidWant.Length) _raidWant[m.Raid] = -1; if (m.Raid >= 0 && ErrandSquad(m.Raid, m.RaidId)) HandBack(m.Raid); if (m.RaidEscort >= 0 && ErrandSquad(m.RaidEscort, _raidEscortId)) HandBack(m.RaidEscort);
        m.Raid = -1; m.RaidEscort = -1; m.RaidStage = 0; _raidWarren = -1; _raidCradle = -1;
    }
}
