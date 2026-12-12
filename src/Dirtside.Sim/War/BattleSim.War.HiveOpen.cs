using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.1 (A6, opening W1): how a war opens. TRACK "opening".
// From the landing the Hive and its colonies defend and watch. Every place but the Hive's own is a colony: one wakes alone (a sting, a work of it hurt, our men within opening.near),
// its nests get up and it defends itself; nothing else comes. The Hive turns to war (WokenAt, "The Hive is awake", then today's war: probes, offensives, tunnels, lessons) when we
// go for the fortress (a sting at its own place, a Hive work hurt, our men within opening.hiveNear), when opening.colonyShare of all colonies that ever stood are lost, or after
// opening.patience minutes from the landing. Watchers: a few small groups sent from the nearest colony stand on high ground about opening.watchAt metres from what it knows of ours.
// Builder bugs (Role.Mason): a bug work raised during the war grows only while builders work at it. The Hive knows only what its bodies saw (v0.1.2: not where the ship came down; a colony
// knows what its own bugs saw, and sends scouts out until it finds us: BattleSim.War.HiveKnow.cs).
// Once a second on one thread (Opening, MasonsHive); every tick: GrowBugWorks; each builder's own step: Builds (any thread, writes only itself).
public sealed partial class BattleSim
{
    private BattleData.OpeningData Op => _d.Hive.Opening ?? NoOpening; private static readonly BattleData.OpeningData NoOpening = new();
    private BattleData.ColoniesData Cd => _d.Hive.Colonies ?? NoColonies; private static readonly BattleData.ColoniesData NoColonies = new();
    private BattleData.MasonsData Md => _d.Hive.Masons ?? NoMasons; private static readonly BattleData.MasonsData NoMasons = new();

    // ---- Colonies at the landing (A6.2): a colony's size follows its field.

    /// <summary>Nests of a colony on a field of so much ore: colonies.bugsPerOre bugs a piece, between colonies.nestsLeast and colonies.nestsMost nests.</summary>
    private int NestsFor(int ore) { var c = Cd; var size = Math.Max(1, _d.Household.Size); var n = (int)MathF.Ceiling(MathF.Max(0, ore) * c.BugsPerOre / size); return Math.Clamp(n, Math.Max(0, c.NestsLeast), Math.Max(Math.Max(0, c.NestsLeast), c.NestsMost)); }

    /// <summary>Nest places the colonies of the landing and the watchers need on top of the Hive's own (the nest array is made once, before the landing).</summary>
    private int OpeningSlots(Planet p) { var n = Math.Max(0, Op.Watchers) + 2; foreach (var c in p.Colonies) if ((uint)c < (uint)p.Patches.Length) n += NestsFor(p.Patches[c].Full); return n + Math.Max(0, Ptd.Each) * p.Colonies.Length + Math.Max(0, Ptd.Hive); } // v0.3.2 (v032-bugs): and the patrols

    /// <summary>The landing: on each colony field a burrow, a dig on the field, a psy tower and two sap gardens, whole, and its nests resting at home. Places 1..n of the Hive. One thread.</summary>
    private void SettleColonies()
    {
        var w = _w!; var m = _hive; var p = w.Planet; var size = _d.Household.Size; int burrow = BuildingKind("bug_burrow"), pit = BuildingKind("hive_pit"), tower = BuildingKind("psy_tower"), garden = BuildingKind("hive_garden"); if (burrow < 0 || pit < 0) return;
        foreach (var f in p.Colonies)
        {
            if ((uint)f >= (uint)p.Patches.Length || m.Places.Count >= PlacesOpen) continue; /* v0.1.2 (B9 critic 4): hive.json places, the founding's room kept */ var o = p.Patches[f]; var home = MathF.Atan2(p.HiveX - o.X, p.HiveZ - o.Z); // its burrow on the side of the field that faces the Hive
            if (!Spot(burrow, o.X, o.Z, home, o.Radius + 15, o.Radius + 90, out var bx, out var bz)) continue; var yaw = MathF.Atan2(bx - o.X, bz - o.Z);
            var den = Place(burrow, bx, bz, yaw, 1); if (den is null) continue; var b = new Burrow { X = bx, Z = bz, Yaw = yaw, MouthX = bx + MathF.Sin(yaw) * 5.2f, MouthZ = bz + MathF.Cos(yaw) * 5.2f }; Array.Resize(ref _burrows, _burrows.Length + 1); _burrows[^1] = b; HeapBurrow(b);
            var k = m.Places.Count; var nests = NestsFor(o.Full); var place = new HivePlace { Field = f, X = bx, Z = bz, Room = nests * size, State = HivePlace.Standing, Founded = _tick, LastRaise = _tick, Burrow = _burrows.Length - 1, Den = den }; m.Places.Add(place); m.ColoniesMade++; m.ColoniesLanded++;
            Structure? Whole(int kind, float x, float z, float near, float far) => kind >= 0 && Spot(kind, x, z, yaw, near, far, out var px, out var pz) ? Place(kind, px, pz, MathF.Atan2(px - x, pz - z), 1) : null;
            place.Pit = Whole(pit, o.X, o.Z, 0, MathF.Min(o.Radius, 40)); place.Tower = Whole(tower, bx, bz, 25, 60); place.Garden = Whole(garden, bx, bz, 40, 110); place.Garden2 = Whole(garden, bx, bz, 40, 110); o.FoundBugs = true;
            for (var n = 0; n < nests; n++)
            {
                var at = FreeHouse(); if (at < 0) break; var spot = SpotFor(k, at); var got = RaiseHouse(size, SeamOf(_dice.Below(64)), spot.X, spot.Y, place.Burrow); if (got < 0) break;
                var h = _houses[got]; m.PlaceOf[got] = k; SetDoing(got, HiveMind.Home); m.Wild[got] = false; m.Cut[got] = -1; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Act != Act.Dead) m.Grown[_b[i].Shell]++;
            }
            Think($"A colony on the {NameOf(o.Good).ToLowerInvariant()} field: {nests} nests, digging in", bx, bz);
        }
        SettleWarrens(); // v0.1.2 (rooms W4, B17 1.4): the Warrens round the colonies and the Hive, the old fallen ones, their residents and the Hive's guards
    }

    // ---- v0.1.2 (rooms W4, B17 1.4): Warrens. They are map: dice from the map's seed, placed once at the landing, after the colonies so they keep clear of them.

    /// <summary>The Warrens of the landing, in an order that never leaves a colony bare when stacks.most is reached: the Hive's ring (living, then fallen), one living Warren for every colony,
    /// the rest of each colony's living ones (stacks.perNest a nest), the colonies' fallen ones (stacks.colonyRuins), then fallen ones in the wild along the old lines between colonies and to the
    /// Hive (stacks.wildRuinsPerKm2). Never within stacks.fromShip of our landing, closer than stacks.apart to another, on an ore field, in water or on ground steeper than stacks.slopeMost.
    /// Fallen Warrens are standing buildings of the _ruin kinds (never Ruin: they stay and give cover). Then residents move in, and the Hive's guards.</summary>
    private void SettleWarrens()
    {
        var w = _w!; var st = St; var p = w.Planet; var most = Math.Max(0, st.Most); if (most == 0) return; var dice = new Dice(Dice.Mix(Seed ^ 0x5741525245_4E53UL));
        int low = BuildingKind("warren_low"), mid = BuildingKind("warren_mid"), tall = BuildingKind("warren_tall"), lowR = BuildingKind("warren_low_ruin"), midR = BuildingKind("warren_mid_ruin"), tallR = BuildingKind("warren_tall_ruin"); if (low < 0 || mid < 0 || tall < 0) return;
        var placed = new List<Vector2>(); var made = 0; var m = _hive; var ring = st.Ring is { Length: 2 } r0 ? r0 : [40f, 140f]; var hiveRing = st.HiveRing is { Length: 2 } r1 ? r1 : [60f, 260f];
        int Ruin(int kind) => kind == low ? lowR : kind == mid ? midR : tallR;
        bool Put(int kind, float cx, float cz, float near, float far, int place)
        {
            if (made >= most || kind < 0) return false;
            for (var t = 0; t < 24; t++)
            {
                var a = dice.Range(0, MathF.Tau); var rr = dice.Range(near, far); float x = cx + MathF.Sin(a) * rr, z = cz + MathF.Cos(a) * rr, yaw = dice.Range(0, MathF.Tau); if (!WarrenFits(kind, x, z, yaw, placed)) continue;
                var s = Place(kind, x, z, yaw, 1); if (s is null) return false; placed.Add(new(x, z)); made++; if (place >= 0 && (uint)place < (uint)m.Places.Count && KindOf(s).Name is "warren_low" or "warren_mid" or "warren_tall") m.Places[place].Warren ??= s; return true;
            }
            return false;
        }
        int Living(int nests) => nests <= 2 ? low : nests <= 4 ? mid : tall;
        // 1. The Hive's ring.
        for (var n = 0; n < st.HiveStacks; n++) Put(dice.Chance(0.6f) ? tall : mid, p.HiveX, p.HiveZ, hiveRing[0], hiveRing[1], 0);
        for (var n = 0; n < st.HiveRuins; n++) Put(Ruin(dice.Chance(0.5f) ? tall : mid), p.HiveX, p.HiveZ, hiveRing[0], hiveRing[1], -1);
        // 2. One living Warren for every colony, then 3. the rest of theirs, then 4. their fallen ones.
        var nestsAt = new int[m.Places.Count]; foreach (var h in _houses) if (h.Used > 0 && (uint)h.I < (uint)m.PlaceOf.Length && m.PlaceOf[h.I] is >= 1 and var k && k < nestsAt.Length) nestsAt[k]++;
        for (var k = 1; k < m.Places.Count; k++) { var c = m.Places[k]; Put(Living(nestsAt[k]), c.X, c.Z, ring[0], ring[1], k); }
        var per = st.PerNest is { Length: 2 } pn ? pn : [1, 3]; var cr = st.ColonyRuins is { Length: 2 } cn ? cn : [1, 3];
        for (var k = 1; k < m.Places.Count; k++) { var c = m.Places[k]; var want = Math.Clamp(nestsAt[k] * per[0] + dice.Below(Math.Max(1, per[1] - per[0] + 1)), per[0], Math.Max(per[0], nestsAt[k] * per[1])) - 1; for (var n = 0; n < want; n++) Put(dice.Chance(0.5f) ? Living(nestsAt[k]) : low, c.X, c.Z, ring[0], ring[1], k); }
        for (var k = 1; k < m.Places.Count; k++) { var c = m.Places[k]; var want = cr[0] + dice.Below(Math.Max(1, cr[1] - cr[0] + 1)); for (var n = 0; n < want; n++) Put(Ruin(dice.Chance(0.5f) ? low : mid), c.X, c.Z, ring[1] * 0.8f, ring[1] * 1.4f, -1); }
        // 5. In the wild, along the old lines: colony to its nearest colony, and colony to the Hive.
        var side = 2 * _g.Half / 1000f; var wild = (int)MathF.Round(MathF.Max(0, st.WildRuinsPerKm2) * side * side);
        for (var n = 0; n < wild && made < most; n++)
        {
            if (m.Places.Count < 2) break; var a = m.Places[1 + dice.Below(m.Places.Count - 1)]; var to = dice.Chance(0.4f) ? m.Places[0] : NearestOther(a); if (to is null) continue; var t = dice.Range(0.2f, 0.8f);
            float x = a.X + (to.X - a.X) * t, z = a.Z + (to.Z - a.Z) * t; Put(Ruin(dice.Chance(0.4f) ? mid : low), x, z, 0, 60, -1);
        }
        Residents(); HiveGuards();
    }

    /// <summary>The colony nearest another one, or null.</summary>
    private HivePlace? NearestOther(HivePlace a) { HivePlace? best = null; var bd = float.MaxValue; foreach (var c in _hive.Places) { if (c == a || c == _hive.Places[0]) continue; var d = (c.X - a.X) * (c.X - a.X) + (c.Z - a.Z) * (c.Z - a.Z); if (d < bd) { bd = d; best = c; } } return best; }

    /// <summary>A Warren may stand there: on the map, not near our landing, not too near another, off ore fields, on ground it fits (not wet, not too steep), clear of every building.</summary>
    private bool WarrenFits(int kind, float x, float z, float yaw, List<Vector2> placed)
    {
        var w = _w!; var st = St; var d = _d.Buildings[kind]; var p = w.Planet; var r = MathF.Max(d.HalfWide, d.HalfDeep);
        if (MathF.Abs(x) > _g.Half - r - 20 || MathF.Abs(z) > _g.Half - r - 20) return false; if ((x - p.ShipX) * (x - p.ShipX) + (z - p.ShipZ) * (z - p.ShipZ) < st.FromShip * st.FromShip) return false;
        foreach (var o in placed) if (Vector2.DistanceSquared(o, new(x, z)) < st.Apart * st.Apart) return false;
        foreach (var o in p.Patches) { var e = o.Radius + r; if ((o.X - x) * (o.X - x) + (o.Z - z) * (o.Z - z) < e * e) return false; }
        foreach (var s in w.Buildings) { if (s.Ruin) continue; var k = KindOf(s); var e = MathF.Max(k.HalfWide, k.HalfDeep) + r + 4; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < e * e) return false; }
        foreach (var b in _burrows) { var e = r + 10; if ((b.MouthX - x) * (b.MouthX - x) + (b.MouthZ - z) * (b.MouthZ - z) < e * e) return false; }
        return _g.Fits(Box(d, x, z, yaw), MathF.Max(0.5f, st.SlopeMost * 2 * r), out _);
    }

    /// <summary>stacks.residentShare of each nest's bugs small enough for the throats live in its place's living Warrens (the nearest), as many as their slots hold: Porters in the larders,
    /// stores and nurseries, the rest in rest, guard and hall rooms. They are inside (Where 6) and asleep as their nest is.</summary>
    private void Residents()
    {
        var w = _w!; var st = St; if (st.ResidentShare <= 0) return; SizeRooms(); var m = _hive;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || (uint)h.I >= (uint)m.PlaceOf.Length || m.PlaceOf[h.I] < 0) continue; var homes = WarrensOf(m.PlaceOf[h.I]); if (homes.Count == 0) continue;
            var want = (int)MathF.Round(h.Used * Math.Clamp(st.ResidentShare, 0, 1)); var moved = 0;
            for (var i = h.First; i < h.First + h.Used && moved < want; i++)
            {
                ref var b = ref _b[i]; if (!b.Able || _d.Kinds[b.Kind].Radius > st.ThroatRadius) continue; var porter = b.Role == Role.Porter;
                foreach (var s in homes) { var rn = RoomsOf(s); var p = rn is null ? null : PlanOf(rn); if (rn is null || p is null) continue; var g = RestSlot(p, rn, porter); if (g >= 0 && PutInRoom(i, s, rn, g)) { b.Act = Act.Idle; moved++; break; } }
            }
        }
    }

    /// <summary>A place's standing living Warrens, nearest its middle first.</summary>
    private List<Structure> WarrensOf(int place)
    {
        var w = _w!; var m = _hive; var list = new List<Structure>(); if ((uint)place >= (uint)m.Places.Count) return list; var c = m.Places[place]; var r = place == 0 ? 320f : 220f;
        foreach (var s in w.Buildings) if (s.Stands && s.Side == Side.Bugs && KindOf(s).Name is "warren_low" or "warren_mid" or "warren_tall" && (s.X - c.X) * (s.X - c.X) + (s.Z - c.Z) * (s.Z - c.Z) < r * r) list.Add(s);
        list.Sort((a, b) => ((a.X - c.X) * (a.X - c.X) + (a.Z - c.Z) * (a.Z - c.Z)).CompareTo((b.X - c.X) * (b.X - c.X) + (b.Z - c.Z) * (b.Z - c.Z))); return list;
    }

    /// <summary>A free slot for a resident: by its trade's rooms first, never an egg's.</summary>
    private static int RestSlot(RoomPlan p, RoomsNow rn, bool porter)
    {
        for (var pass = 0; pass < 2; pass++) for (var g = 0; g < p.Slots; g++)
        {
            if (rn.Occ[g] >= 0 || p.SpotKind[g] == RoomPlan.Egg) continue; var kind = p.F.Rooms[p.SpotRoom[g]].Kind; var fits = porter ? kind is "larder" or "store" or "nursery" : kind is "rest" or "guard" or "hall" or "gallery";
            if (pass == 1 || fits) return g;
        }
        return -1;
    }

    // ---- The opening, once a second while the Hive has not turned.

    /// <summary>Once a second (StepHive): the three rules that turn the Hive to war; colonies woken by our men near; their nests getting up; awake places defend; watchers; what it knows of
    /// us sorted into sectors (so its first probe after the turn goes where it is least sure). After the turn only the watchers come home.</summary>
    private void Opening()
    {
        var w = _w!; var m = _hive; var op = Op; if (m.PlaceOf.Length == 0 || m.Places.Count == 0) return; if (!HiveMinded) ColonyScouts(); Patrols(); // v0.3.2 (v032-bugs, G08): all war, and the bug player's (BattleSim.War.Patrol.cs)
        if (PersonBugs) { OpeningPlayed(); return; } // v0.2.1: a war played as the bugs is on from the landing: no watchers, no turn; places only wake when our men come near (War/BattleSim.War.BugHand.cs)
        if (w.WokenAt >= 0) { foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && m.Doing[h.I] == HiveMind.Watching) GoHome(h, true); return; }
        var hive = m.Places[0];
        // 1. We go for the fortress: our men seen within opening.hiveNear of it, and nearer to it than to where the ship came down (on the small proving ground the two stand close).
        if (MenNear(hive.X, hive.Z, op.HiveNear, Fresh, out var nx, out var nz) > 0 && Vector2.DistanceSquared(new(nx, nz), new(hive.X, hive.Z)) < Vector2.DistanceSquared(new(nx, nz), new(w.Planet.ShipX, w.Planet.ShipZ))) { Turn(1, nx, nz); return; }
        // 2. Too many colonies lost, as the Hive has heard (v0.1.2: a Psybug brings the word). 3. The time is up.
        if (m.ColoniesMade > 0 && m.ColoniesHeardLost >= Math.Max(1, (int)MathF.Ceiling(op.ColonyShare * m.ColoniesMade))) { Turn(2, hive.X, hive.Z); return; }
        if (op.Patience > 0 && _tick * Dt >= op.Patience * 60) { Turn(3, hive.X, hive.Z); return; }
        for (var k = 1; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing) continue;
            if (p.AwakeAt < 0) { if (MenNear(k, p.X, p.Z, op.Near, Fresh, out var cx, out var cz) > 0 && Vector2.DistanceSquared(new(cx, cz), new(p.X, p.Z)) < Vector2.DistanceSquared(new(cx, cz), new(w.Planet.ShipX, w.Planet.ShipZ))) WakePlace(k, cx, cz); continue; }
            if ((_tick - p.AwakeAt) * Dt < op.WakeLocal) continue; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && !h.Awake && m.PlaceOf[h.I] == k && m.Doing[h.I] != HiveMind.Watching) { h.Awake = true; h.AbleThen = h.Fighters; m.Deep[h.I] = false; }
        }
        if (!HiveMinded) { Defend(awakeOnly: true); Watchers(); }
        if (_tick % (2 * ISimView.TicksPerSecond) < ISimView.TicksPerSecond) KnowSectors(FreeStrength());
    }

    /// <summary>The Hive turns to war. Why: 1 the fortress, 2 its colonies, 3 the time. Today's waking follows (hive.wake, then every nest is up and it makes war).</summary>
    private void Turn(int why, float x, float z)
    {
        var w = _w!; if (w.WokenAt >= 0) return; _hive.Why = why; Woken(x, z);
        Think(why switch { 1 => "They came for the Hive: war", 2 => "Too many colonies lost: war", _ => "Waited long enough: war" }, x, z);
    }

    /// <summary>One colony wakes: the nests nearest the trouble at once, the rest within opening.wakeLocal seconds; it defends itself. The Hive's own place turns the whole Hive instead.</summary>
    private void WakePlace(int k, float x, float z)
    {
        var m = _hive; if ((uint)k >= (uint)m.Places.Count) return; if (PersonBugs) { WakePlayed(k, x, z); return; } /* v0.2.1 (War/BattleSim.War.BugHand.cs) */ if (k == 0) { Turn(1, x, z); return; } var p = m.Places[k]; if (p.AwakeAt >= 0 || p.State != HivePlace.Standing || _w!.WokenAt >= 0) return;
        p.AwakeAt = _tick; p.ThreatAt = _tick; p.ThreatX = x; p.ThreatZ = z; Lost(); BugsLost(); Think("A colony is woken: it fights alone", p.X, p.Z);
        foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && m.PlaceOf[h.I] == k && m.Doing[h.I] != HiveMind.Watching && (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) < 250 * 250) { h.Awake = true; h.AbleThen = h.Fighters; m.Deep[h.I] = false; }
    }

    /// <summary>Whether a nest's place is awake: a colony woken, or the Hive turned.</summary>
    private bool PlaceAwake(int house) { var m = _hive; if (_w!.WokenAt >= 0 && !PersonBugs) return true; /* v0.2.1: a war played as the bugs: only a woken place */ var k = (uint)house < (uint)m.PlaceOf.Length ? m.PlaceOf[house] : -1; return (uint)k < (uint)m.Places.Count && k > 0 && m.Places[k].AwakeAt >= 0; }

    /// <summary>One of ours hurt a bug work (BattleSim.War.Build.cs HurtWall): its place wakes; at the Hive's own place, the Hive turns. A bug hole or a work with no place: the Hive turns.</summary>
    private void WorkHurt(Structure s)
    {
        var m = _hive; if (m.Places.Count == 0) { Woken(s.X, s.Z); return; } var k = PlaceOfWork(s); if (k <= 0) Turn(1, s.X, s.Z); else WakePlace(k, s.X, s.Z);
    }

    /// <summary>The place a bug work belongs to: the one that holds it, else the nearest within 400 m; -1 none.</summary>
    private int PlaceOfWork(Structure s)
    {
        var m = _hive; for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (s == p.Den || s == p.Pit || s == p.Tower || s == p.Garden || s == p.Garden2 || s == p.Garden3 || s == p.Garden4 || s == p.Cistern || s == p.Feeler /* v0.3.4 (v034-hive) */) return k; } if (s == _w!.Hive) return 0;
        for (var j = 0; j < Math.Min(m.SummonHoleN, HiveMind.SummonHolesMost); j++) if (m.SummonHole[j] == s.Number && (uint)m.SummonHolePlace[j] < (uint)m.Places.Count) return m.SummonHolePlace[j]; // v0.3.2 (v032-bugs): a summons' hole is its answer's colony's
        var best = -1; var bd = 400f * 400; for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.State == HivePlace.Lost) continue; var d = (p.X - s.X) * (p.X - s.X) + (p.Z - s.Z) * (p.Z - s.Z); if (d < bd) { bd = d; best = k; } } return best;
    }

    /// <summary>A colony of the landing, or one founded later, is lost (CountHive): it counts toward the turn; its field is ours to see and mine.</summary>
    private void ColonyLost(HivePlace p)
    {
        var w = _w!; _hive.ColoniesLost++; w.Sight.See(p.X, p.Z, 450);
        if ((uint)p.Field < (uint)w.Planet.Patches.Length) { var o = w.Planet.Patches[p.Field]; o.Found = true; w.Sight.See(o.X, o.Z, o.Radius + 250); }
    }

    // ---- Watchers (A6.6): small groups on high ground about opening.watchAt metres from what it knows of ours, facing us. Built on the scouts' walk (BattleSim.War.HiveWar.cs Scouts).

    /// <summary>Once a second while the Hive has not turned: enough watchers out (the first free, later ones paid, nest price times watchSize / household size), each sent to its spot;
    /// every opening.watchEvery seconds a new look at where to stand.</summary>
    private void Watchers()
    {
        var w = _w!; var m = _hive; var op = Op; if (op.Watchers <= 0 || op.WatchSize <= 0) return; if (m.WatchX.Length != _houses.Length) { Array.Resize(ref m.WatchX, _houses.Length); Array.Resize(ref m.WatchZ, _houses.Length); }
        // v0.1.2: what the colonies know is looked through square by square, so the front is worked out again every five seconds, or when a watcher has none.
        if (_frontAt < 0 || _tick - _frontAt >= 5 * ISimView.TicksPerSecond || (uint)_frontFrom >= (uint)m.Places.Count) { _frontAt = _tick; if (!Front(out _frontX, out _frontZ, out _frontFrom)) _frontFrom = -1; }
        if (_frontFrom < 0 || m.Places[_frontFrom].State != HivePlace.Standing) return; float fx = _frontX, fz = _frontZ; var from = _frontFrom; var sender = m.Places[from];
        var out_ = 0; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && m.Doing[h.I] == HiveMind.Watching) out_++;
        var again = _tick >= m.NextWatch; if (again) m.NextWatch = _tick + (int)(MathF.Max(10, op.WatchEvery) * ISimView.TicksPerSecond);
        if (out_ < op.Watchers)
        {
            // A small nest at home goes out again first (one shot at came home); else a new one is raised at the colony that sends them.
            Household? pick = null; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && h.Able <= op.WatchSize * 1.5f && m.PlaceOf[h.I] >= 0 && m.Doing[h.I] == HiveMind.Home && !m.Wild[h.I] && !PatrolHouse(h) && !KeptOut(h) /* v0.3.3 (contract) */ /* v0.3.2: a patrol resting at home stays one */ && !h.Awake && h.Plan != Plan.Attack && (_tick - m.Since[h.I]) * Dt > 60) { pick = h; break; }
            if (pick is null && sender.State == HivePlace.Standing && (from == 0 || sender.Den is { Stands: true }) && NestMake() is { } nest)
            {
                var f = op.WatchSize / (float)Math.Max(1, _d.Household.Size); var c = nest.Cost; var cost = new Cost((int)MathF.Ceiling(c.Iron * f), (int)MathF.Ceiling(c.Copper * f), (int)MathF.Ceiling(c.Coal * f), (int)MathF.Ceiling(c.Food * f)); var free = m.Watchers < op.Watchers;
                if (free || CanPay(Side.Bugs, cost))
                {
                    var at = FreeHouse(); if (at >= 0) { var spot = SpotFor(from, at); if (!free) Pay(Side.Bugs, cost); var got = RaiseHouse(op.WatchSize, SeamOf(_dice.Below(64)), spot.X, spot.Y, from == 0 ? -1 : sender.Burrow); if (got >= 0) { var h = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = from; m.Wild[got] = false; m.Cut[got] = -1; m.Watchers++; if (!free) m.PaidNests++; pick = h; } else if (!free) PayBack(Side.Bugs, cost); }
                }
            }
            if (pick is not null) { SetDoing(pick.I, HiveMind.Watching); m.WatchX[pick.I] = float.NaN; again = true; }
        }
        // Each watcher its own spot: fanned out on our side of the colony that sent them.
        var n = 0; foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || m.Doing[h.I] != HiveMind.Watching) continue; var g = n++; if (!again && !float.IsNaN(m.WatchX[h.I])) continue;
            var (sx, sz) = WatchSpot(fx, fz, sender.X, sender.Z, g, Math.Max(op.Watchers, n), from == 0 ? TheHive : from); m.WatchX[h.I] = fx; m.WatchZ[h.I] = fz; if ((h.GoX - sx) * (h.GoX - sx) + (h.GoZ - sz) * (h.GoZ - sz) > 30 * 30) DecideHere(h, new Told(OrderKind.Move, 0, sx, sz)); // the colony's own word
        }
    }

    [Save.Made("worked out again every five seconds")] private int _frontAt = -1, _frontFrom = -1; [Save.Made("worked out again every five seconds")] private float _frontX, _frontZ;

    /// <summary>What of ours the watchers watch: of what each colony knows by its own bugs (v0.1.2: never where the ship came down), the nearest to that colony; and that colony
    /// (the Hive's own place, by its copy, only when no colony knows of anything). False: nothing is known, so nothing is watched.</summary>
    private bool Front(out float fx, out float fz, out int from)
    {
        var w = _w!; var m = _hive; fx = fz = 0; from = -1; var bd = float.MaxValue;
        for (var k = 1; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var d = NearestKnown(k, p.X, p.Z, out var kx, out var kz); if (d < bd) { bd = d; from = k; fx = kx; fz = kz; } }
        if (from < 0 && m.Places[0].State == HivePlace.Standing && !w.Hive.Ruin) { var d = NearestKnown(TheHive, w.Hive.X, w.Hive.Z, out var kx, out var kz); if (d < float.MaxValue) { from = 0; fx = kx; fz = kz; } }
        return from >= 0;
    }

    /// <summary>A watcher's spot: opening.watchAt metres from the nearest of ours it knows, towards the colony that sent it, fanned out by its number; of a few spots there, the highest.
    /// Never nearer than watchAt to anything of ours the colony knows.</summary>
    private (float, float) WatchSpot(float fx, float fz, float cx, float cz, int g, int all, int who)
    {
        var op = Op; var r = op.WatchAt; var edge = _g.Half - 60; var a = MathF.Atan2(cx - fx, cz - fz) + (g - (all - 1) / 2f) * 0.5f; float bx = fx, bz = fz, bh = float.MinValue; var land = _field.Land!.Land;
        for (var n = 0; n < 7; n++)
        {
            var b = a + (n % 3 - 1) * 0.12f; var rr = r + (n / 3 - 1) * 25; float x = Math.Clamp(fx + rr * MathF.Sin(b), -edge, edge), z = Math.Clamp(fz + rr * MathF.Cos(b), -edge, edge);
            for (var t = 0; t < 8; t++) { var near = NearestKnown(who, x, z, out var kx, out var kz); if (near >= r - 20) break; var d = MathF.Max(1, near); x = Math.Clamp(x + (x - kx) / d * (r - near + 5), -edge, edge); z = Math.Clamp(z + (z - kz) / d * (r - near + 5), -edge, edge); }
            var h = land.Height(x, z); if (h > bh) { bh = h; bx = x; bz = z; }
        }
        return (bx, bz);
    }

    // ---- v0.1.2 (bugs W1, B3 3): a colony's scouts. Nobody hands a colony where we are: while it knows of nothing it sends opening.scouts small groups of opening.scoutSize bugs, one every
    // opening.scoutEvery seconds, each walking a slow ring outward to opening.scoutOut metres. A scout that sees anything of ours runs home with it; at home the colony knows, raises its
    // watchers and sends a Psybug to the Hive. The first scouts are free, those that replace them are paid like watchers.

    private const int ScoutLegs = 6;

    private void ColonyScouts()
    {
        var m = _hive; var op = Op; if (op.Scouts <= 0 || op.ScoutSize <= 0 || m.Leg.Length != _houses.Length) return; var every = (int)(MathF.Max(1, op.ScoutEvery) * ISimView.TicksPerSecond); var edge = _g.Half - 60;
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || m.Doing[h.I] != HiveMind.Looking || Wild(h)) continue; var k = m.PlaceOf[h.I]; if ((uint)k >= (uint)m.Places.Count) continue; var p = m.Places[k];
            if (m.Holding[h.I] || m.Leg[h.I] >= ScoutLegs || (_tick - m.Since[h.I]) * Dt > 3 * 3600) { GoHome(h, true); Think(m.Holding[h.I] ? "A scout saw something of theirs: it runs home with it" : "A scout found nothing and comes home", h.X, h.Z); continue; }
            if ((h.X - h.GoX) * (h.X - h.GoX) + (h.Z - h.GoZ) * (h.Z - h.GoZ) > 80 * 80 && (_tick - m.Since[h.I]) * Dt < 900 * (m.Leg[h.I] + 1)) continue;
            m.Leg[h.I]++; var (x, z) = ScoutLeg(p, h.I, m.Leg[h.I]); DecideHere(h, new Told(OrderKind.Move, 0, Math.Clamp(x, -edge, edge), Math.Clamp(z, -edge, edge)));
        }
        for (var k = 1; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing || p.Den is not { Stands: true } || _tick - p.ScoutAt < every || KnowsAny(k, Stale)) continue; var out_ = 0; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && m.PlaceOf[h.I] == k && m.Doing[h.I] == HiveMind.Looking) out_++; if (out_ >= op.Scouts) continue;
            // A scout group that came home before goes out again (so a colony never piles up little nests of old scouts); else a new one is raised.
            Household? again = null; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && h.Used <= op.ScoutSize && m.PlaceOf[h.I] == k && m.Doing[h.I] == HiveMind.Home && !Wild(h) && h.Plan != Plan.Attack && !PatrolHouse(h) && !KeptOut(h) /* v0.3.3 (contract) */) { again = h; break; }
            if (again is not null) { m.Holding[again.I] = false; m.NestNews[again.I] = 0; m.Leg[again.I] = 0; SetDoing(again.I, HiveMind.Looking); p.ScoutAt = _tick; var (ax, az) = ScoutLeg(p, again.I, 0); DecideHere(again, new Told(OrderKind.Move, 0, Math.Clamp(ax, -edge, edge), Math.Clamp(az, -edge, edge))); Think("A colony knows nothing of them: its scouts go out again", p.X, p.Z); continue; }
            var free = p.Scouts < op.Scouts; var nest = NestMake(); if (nest is null) continue; var f = op.ScoutSize / (float)Math.Max(1, _d.Household.Size); var c = nest.Cost; var cost = new Cost((int)MathF.Ceiling(c.Iron * f), (int)MathF.Ceiling(c.Copper * f), (int)MathF.Ceiling(c.Coal * f), (int)MathF.Ceiling(c.Food * f));
            if (!free && !CanPay(Side.Bugs, cost)) continue; var at = FreeHouse(); if (at < 0) return; var spot = SpotFor(k, at); if (!free) Pay(Side.Bugs, cost); var got = RaiseHouse(op.ScoutSize, SeamOf(_dice.Below(64)), spot.X, spot.Y, p.Burrow); if (got < 0) { if (!free) PayBack(Side.Bugs, cost); continue; }
            var s = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = k; m.Wild[got] = false; m.Cut[got] = -1; m.Holding[got] = false; m.NestNews[got] = 0; m.Leg[got] = 0; SetDoing(got, HiveMind.Looking); p.Scouts++; p.ScoutAt = _tick; if (!free) m.PaidNests++;
            var (x, z) = ScoutLeg(p, got, 0); DecideHere(s, new Told(OrderKind.Move, 0, Math.Clamp(x, -edge, edge), Math.Clamp(z, -edge, edge))); Think("A colony knows nothing of them: scouts go out", p.X, p.Z);
        }
    }

    /// <summary>Where a scout walks on its leg: a ring round its colony, wider each leg, out to opening.scoutOut.</summary>
    private (float, float) ScoutLeg(HivePlace p, int nest, int leg) { var r = Op.ScoutOut * (leg + 1) / ScoutLegs; var a = nest * 2.39996f + leg * 1.3f; if ((uint)nest < (uint)_hive.Since.Length) a += _hive.Since[nest] / (int)(MathF.Max(1, Op.ScoutEvery) * ISimView.TicksPerSecond) * 2.60258f; /* v0.3.6 (v036-minds, D08): each trip turns to new ground (SetDoing stamps Since before leg 0); 2.60258 is (sqrt 2 - 1) of a full turn, so trips never line up again soon (0.9 came back round after 7) */ return (p.X + r * MathF.Sin(a), p.Z + r * MathF.Cos(a)); }

    /// <summary>Which way a watcher looks: at what it watches. False: it isn't one.</summary>
    private bool WatchFacing(Household h, out Vector3 at)
    {
        var m = _hive; at = default; if ((uint)h.I >= (uint)m.Doing.Length || m.Doing[h.I] != HiveMind.Watching || (uint)h.I >= (uint)m.WatchX.Length || float.IsNaN(m.WatchX[h.I])) return false; at = new Vector3(m.WatchX[h.I], 0, m.WatchZ[h.I]); return true;
    }

    // ---- Builder bugs (A6.7, A1.3): a bug work raised during the war grows only while builders work at it, within masons.reach; masons.build of its own pace for each, at most
    // masons.most counted. Works standing at the landing are whole; bug holes of tunnels are made whole. With nobody there it waits. A finished work never grows.

    [Save.Made("counted again every second")] private int[] _builders = [];

    /// <summary>Once a second: who builds where. Builders at work are counted at their work (Structure.Hands); each growing work short of builders gets the nearest free ones, from any place.</summary>
    private void MasonsHive()
    {
        var w = _w!; var md = Md; var n = w.Buildings.Count; if (_builders.Length < WarState.Most + 64) _builders = new int[WarState.Most + 64]; Array.Clear(_builders, 0, Math.Min(n, _builders.Length)); var growing = false;
        foreach (var s in w.Buildings) if (s.Side == Side.Bugs && !s.Ruin && (s.Built < 1 || BugMending(s))) { s.Hands = 0; growing = true; } // v0.3.4 (v034-hive, B14): and the hurt works Masons mend
        for (var i = FirstBug; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Role != Role.Mason) continue; ref var t = ref _task[i]; if (t.Duty != Duty.Build) continue;
            if (!b.Able || (uint)t.Other >= (uint)n || w.Buildings[t.Other] is not { } s || s.Ruin || s.Built >= 1 && (!BugMending(s) || !MendPaid(s)) /* v0.3.4 (v034-hive, B14): finished and whole, a fight near, or no sap to pay: done */ || s.Side != Side.Bugs || !Employable(_houses[b.Group])) { t.Duty = Duty.Rest; t.Other = -1; if (b.Act == Act.Work) Do(ref b, Act.Idle); continue; }
            _builders[t.Other]++; if (b.Act == Act.Work && AtGrowth(s, b.X, b.Z, md.Reach)) s.Hands++; // v0.3.4 (v034-walls): a Ridge is worked at its growing front (BattleSim.War.Walls.cs)
        }
        if (!growing || md.Most <= 0) return;
        for (var pass = 0; pass < 2; pass++) foreach (var s in w.Buildings) // v0.3.4 (v034-hive, B14): outlines first, then the hurt works the store can pay to mend
        {
            if (s.Side != Side.Bugs || s.Ruin || (pass == 0 ? s.Built >= 1 : s.Built < 1 || !Hurt034(s) || !MendPaid(s)) || s.Slot >= _builders.Length) continue; var most = s.Built >= 1 ? Math.Min(md.Most, Math.Max(0, md.MendMost)) : md.Most; // v0.3.4 (v034-hive, B14): a hurt work gets masons.mendMost
            while (_builders[s.Slot] < most)
            {
                var best = -1; var bd = float.MaxValue; for (var i = FirstBug; i < _b.Length; i++)
                {
                    ref var b = ref _b[i]; if (b.Role != Role.Mason || !b.Able || b.Riding || b.Gone) continue; ref var t = ref _task[i]; if (t.Duty is Duty.Build or Duty.Fetch or Duty.Carry) continue; if (!Employable(_houses[b.Group])) continue;
                    var d = (b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z); if (d < bd) { bd = d; best = i; }
                }
                if (best < 0) return; _task[best] = new Task { Duty = Duty.Build, Other = s.Slot, X = s.X, Z = s.Z, Node = -1 }; Stir(best); /* v0.3.7 (pace, S1) */ _builders[s.Slot]++;
            }
        }
    }

    /// <summary>A nest whose builders the Hive may send: its own, not wild, not attacking or falling back.</summary>
    private bool Employable(Household h) => (uint)h.I < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[h.I] >= 0 && !_hive.Wild[h.I] && h.Plan is not (Plan.Attack or Plan.Back) && _hive.Doing[h.I] is HiveMind.Home or HiveMind.Founding or HiveMind.Defending && RegroupOf(h.I) < 0; // v0.3.1 (v031-regroup): no new work for a household whose bugs are joining another

    /// <summary>Every tick: bug works grow by their builders at work (masons.build of the work's own pace each, at most masons.most). Replaces "grow by themselves".</summary>
    private void GrowBugWorks()
    {
        var w = _w!; var md = Md; for (var bi = 0; bi < w.Buildings.Count; bi++) /* v0.3.6 (contract, D01): by index; the body can reach Place */
        {
            var s = w.Buildings[bi]; if (s.Ruin || s.Side != Side.Bugs) continue; if (s.Built >= 1) { if (s.Hands > 0) MendBugWork(s, md); continue; } /* v0.3.4 (v034-hive, B14): Masons at a hurt work mend it, paid in sap */ Rise(s); /* v0.3.9 (v039-small, N1): begun, it stops shots */ var at = Math.Min(s.Hands, md.Most); if (at <= 0) { s.GainNow = 0; continue; }
            var gain = md.Build * at / GrowSeconds(s); /* v0.3.4 (v034-walls): a Ridge its seconds a metre */ s.GainNow = gain; s.Built = MathF.Min(1, s.Built + gain * Dt); RidgeGrown(s); if (s.Built >= 1) { s.GainNow = 0; s.Hands = 0; Finish(s); }
        }
    }

    /// <summary>One builder for one tick: to its own side of the work, then at work. Any thread: writes only itself. True: that was its tick.</summary>
    private bool Builds(int i, ref Body b, ref Task t, BattleData.KindData k, float pace)
    {
        if (b.Role != Role.Mason || t.Duty != Duty.Build) return false; var w = _w!; if ((uint)t.Other >= (uint)w.Buildings.Count || w.Buildings[t.Other] is not { } s || s.Ruin || s.Built >= 1 && !(s.Hp < FullHp(s)) /* v0.3.4 (v034-hive, B14): a hurt work is mended */) { Move(i, ref b, 0, 0, false); if (b.Act == Act.Work) Do(ref b, Act.Idle); return true; }
        var d0 = KindOf(s); var r = MathF.Max(d0.HalfWide, d0.HalfDeep) + MathF.Min(1.5f, Md.Reach * 0.5f); var a = MathF.Atan2(b.X - s.X, b.Z - s.Z) + (b.Slot % 5 - 2) * 0.05f; float tx = s.X + r * MathF.Sin(a), tz = s.Z + r * MathF.Cos(a);
        var ridge = s.Long > 0 && d0.Does == Purpose.Ridge; if (ridge) { var at = GrowSpot(s, b.X, b.Z); tx = at.X + (b.Slot % 5 - 2) * 0.6f * MathF.Sin(s.Yaw); tz = at.Y + (b.Slot % 5 - 2) * 0.6f * MathF.Cos(s.Yaw); } // v0.3.4 (v034-walls): Builder bugs at a Ridge's growing front
        float dx = tx - b.X, dz = tz - b.Z, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz));
        if (d > 1.5f && !(d < 10 && b.Held > 0.8f)) { if (b.Held > 1 && b.Over <= 0) b.Over = 4; float ux = dx / d, uz = dz / d, v = k.Walk * pace; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Walk); return true; }
        Move(i, ref b, 0, 0, false); if (b.Act != Act.Work) { b.Work = 0; Do(ref b, Act.Work); } var face = ridge ? LinePoint(s, Math.Clamp(s.Laid + 1, 0, s.Long), 0) : new Vector2(s.X, s.Z); b.Yaw = b.AimYaw = MathF.Atan2(face.X - b.X, face.Y - b.Z); return true;
    }

    /// <summary>For tests and tools: the Hive's mind.</summary>
    internal HiveMind HiveMindNow => _hive;
}
