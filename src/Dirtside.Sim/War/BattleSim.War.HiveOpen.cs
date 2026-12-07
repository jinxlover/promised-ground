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
    private int OpeningSlots(Planet p) { var n = Math.Max(0, Op.Watchers) + 2; foreach (var c in p.Colonies) if ((uint)c < (uint)p.Patches.Length) n += NestsFor(p.Patches[c].Full); return n; }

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
    }

    // ---- The opening, once a second while the Hive has not turned.

    /// <summary>Once a second (StepHive): the three rules that turn the Hive to war; colonies woken by our men near; their nests getting up; awake places defend; watchers; what it knows of
    /// us sorted into sectors (so its first probe after the turn goes where it is least sure). After the turn only the watchers come home.</summary>
    private void Opening()
    {
        var w = _w!; var m = _hive; var op = Op; if (m.PlaceOf.Length == 0 || m.Places.Count == 0) return; if (!On(CheatKind.CommandBugs)) ColonyScouts();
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
        if (!On(CheatKind.CommandBugs)) { Defend(awakeOnly: true); Watchers(); }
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
        var m = _hive; if ((uint)k >= (uint)m.Places.Count) return; if (k == 0) { Turn(1, x, z); return; } var p = m.Places[k]; if (p.AwakeAt >= 0 || p.State != HivePlace.Standing || _w!.WokenAt >= 0) return;
        p.AwakeAt = _tick; p.ThreatAt = _tick; p.ThreatX = x; p.ThreatZ = z; Lost(); Think("A colony is woken: it fights alone", p.X, p.Z);
        foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && m.PlaceOf[h.I] == k && m.Doing[h.I] != HiveMind.Watching && (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) < 250 * 250) { h.Awake = true; h.AbleThen = h.Fighters; m.Deep[h.I] = false; }
    }

    /// <summary>Whether a nest's place is awake: a colony woken, or the Hive turned.</summary>
    private bool PlaceAwake(int house) { var m = _hive; if (_w!.WokenAt >= 0) return true; var k = (uint)house < (uint)m.PlaceOf.Length ? m.PlaceOf[house] : -1; return (uint)k < (uint)m.Places.Count && k > 0 && m.Places[k].AwakeAt >= 0; }

    /// <summary>One of ours hurt a bug work (BattleSim.War.Build.cs HurtWall): its place wakes; at the Hive's own place, the Hive turns. A bug hole or a work with no place: the Hive turns.</summary>
    private void WorkHurt(Structure s)
    {
        var m = _hive; if (m.Places.Count == 0) { Woken(s.X, s.Z); return; } var k = PlaceOfWork(s); if (k <= 0) Turn(1, s.X, s.Z); else WakePlace(k, s.X, s.Z);
    }

    /// <summary>The place a bug work belongs to: the one that holds it, else the nearest within 400 m; -1 none.</summary>
    private int PlaceOfWork(Structure s)
    {
        var m = _hive; for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (s == p.Den || s == p.Pit || s == p.Tower || s == p.Garden || s == p.Garden2) return k; } if (s == _w!.Hive) return 0;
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
            Household? pick = null; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && h.Able <= op.WatchSize * 1.5f && m.PlaceOf[h.I] >= 0 && m.Doing[h.I] == HiveMind.Home && !m.Wild[h.I] && !h.Awake && h.Plan != Plan.Attack && (_tick - m.Since[h.I]) * Dt > 60) { pick = h; break; }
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
            Household? again = null; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && h.Used <= op.ScoutSize && m.PlaceOf[h.I] == k && m.Doing[h.I] == HiveMind.Home && !Wild(h) && h.Plan != Plan.Attack) { again = h; break; }
            if (again is not null) { m.Holding[again.I] = false; m.NestNews[again.I] = 0; m.Leg[again.I] = 0; SetDoing(again.I, HiveMind.Looking); p.ScoutAt = _tick; var (ax, az) = ScoutLeg(p, again.I, 0); DecideHere(again, new Told(OrderKind.Move, 0, Math.Clamp(ax, -edge, edge), Math.Clamp(az, -edge, edge))); Think("A colony knows nothing of them: its scouts go out again", p.X, p.Z); continue; }
            var free = p.Scouts < op.Scouts; var nest = NestMake(); if (nest is null) continue; var f = op.ScoutSize / (float)Math.Max(1, _d.Household.Size); var c = nest.Cost; var cost = new Cost((int)MathF.Ceiling(c.Iron * f), (int)MathF.Ceiling(c.Copper * f), (int)MathF.Ceiling(c.Coal * f), (int)MathF.Ceiling(c.Food * f));
            if (!free && !CanPay(Side.Bugs, cost)) continue; var at = FreeHouse(); if (at < 0) return; var spot = SpotFor(k, at); if (!free) Pay(Side.Bugs, cost); var got = RaiseHouse(op.ScoutSize, SeamOf(_dice.Below(64)), spot.X, spot.Y, p.Burrow); if (got < 0) { if (!free) PayBack(Side.Bugs, cost); continue; }
            var s = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = k; m.Wild[got] = false; m.Cut[got] = -1; m.Holding[got] = false; m.NestNews[got] = 0; m.Leg[got] = 0; SetDoing(got, HiveMind.Looking); p.Scouts++; p.ScoutAt = _tick; if (!free) m.PaidNests++;
            var (x, z) = ScoutLeg(p, got, 0); DecideHere(s, new Told(OrderKind.Move, 0, Math.Clamp(x, -edge, edge), Math.Clamp(z, -edge, edge))); Think("A colony knows nothing of them: scouts go out", p.X, p.Z);
        }
    }

    /// <summary>Where a scout walks on its leg: a ring round its colony, wider each leg, out to opening.scoutOut.</summary>
    private (float, float) ScoutLeg(HivePlace p, int nest, int leg) { var r = Op.ScoutOut * (leg + 1) / ScoutLegs; var a = nest * 2.39996f + leg * 1.3f; return (p.X + r * MathF.Sin(a), p.Z + r * MathF.Cos(a)); }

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
        foreach (var s in w.Buildings) if (s.Side == Side.Bugs && !s.Ruin && s.Built < 1) { s.Hands = 0; growing = true; }
        for (var i = FirstBug; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (b.Role != Role.Mason) continue; ref var t = ref _task[i]; if (t.Duty != Duty.Build) continue;
            if (!b.Able || (uint)t.Other >= (uint)n || w.Buildings[t.Other] is not { } s || s.Ruin || s.Built >= 1 || s.Side != Side.Bugs || !Employable(_houses[b.Group])) { t.Duty = Duty.Rest; t.Other = -1; if (b.Act == Act.Work) Do(ref b, Act.Idle); continue; }
            _builders[t.Other]++; var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + md.Reach; if (b.Act == Act.Work && (b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z) <= r * r) s.Hands++;
        }
        if (!growing || md.Most <= 0) return; var most = md.Most;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Bugs || s.Ruin || s.Built >= 1 || s.Slot >= _builders.Length) continue;
            while (_builders[s.Slot] < most)
            {
                var best = -1; var bd = float.MaxValue; for (var i = FirstBug; i < _b.Length; i++)
                {
                    ref var b = ref _b[i]; if (b.Role != Role.Mason || !b.Able || b.Riding || b.Gone) continue; ref var t = ref _task[i]; if (t.Duty is Duty.Build or Duty.Fetch or Duty.Carry) continue; if (!Employable(_houses[b.Group])) continue;
                    var d = (b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z); if (d < bd) { bd = d; best = i; }
                }
                if (best < 0) return; _task[best] = new Task { Duty = Duty.Build, Other = s.Slot, X = s.X, Z = s.Z, Node = -1 }; _builders[s.Slot]++;
            }
        }
    }

    /// <summary>A nest whose builders the Hive may send: its own, not wild, not attacking or falling back.</summary>
    private bool Employable(Household h) => (uint)h.I < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[h.I] >= 0 && !_hive.Wild[h.I] && h.Plan is not (Plan.Attack or Plan.Back) && _hive.Doing[h.I] is HiveMind.Home or HiveMind.Founding or HiveMind.Defending;

    /// <summary>Every tick: bug works grow by their builders at work (masons.build of the work's own pace each, at most masons.most). Replaces "grow by themselves".</summary>
    private void GrowBugWorks()
    {
        var w = _w!; var md = Md; foreach (var s in w.Buildings)
        {
            if (s.Built >= 1 || s.Ruin || s.Side != Side.Bugs) continue; var at = Math.Min(s.Hands, md.Most); if (at <= 0) { s.GainNow = 0; continue; }
            var gain = md.Build * at / MathF.Max(0.1f, KindOf(s).Seconds); s.GainNow = gain; s.Built = MathF.Min(1, s.Built + gain * Dt); if (s.Built >= 1) { s.GainNow = 0; s.Hands = 0; Finish(s); }
        }
    }

    /// <summary>One builder for one tick: to its own side of the work, then at work. Any thread: writes only itself. True: that was its tick.</summary>
    private bool Builds(int i, ref Body b, ref Task t, BattleData.KindData k, float pace)
    {
        if (b.Role != Role.Mason || t.Duty != Duty.Build) return false; var w = _w!; if ((uint)t.Other >= (uint)w.Buildings.Count || w.Buildings[t.Other] is not { } s || s.Ruin || s.Built >= 1) { Move(i, ref b, 0, 0, false); if (b.Act == Act.Work) Do(ref b, Act.Idle); return true; }
        var d0 = KindOf(s); var r = MathF.Max(d0.HalfWide, d0.HalfDeep) + MathF.Min(1.5f, Md.Reach * 0.5f); var a = MathF.Atan2(b.X - s.X, b.Z - s.Z) + (b.Slot % 5 - 2) * 0.05f; float tx = s.X + r * MathF.Sin(a), tz = s.Z + r * MathF.Cos(a);
        float dx = tx - b.X, dz = tz - b.Z, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz));
        if (d > 1.5f && !(d < 10 && b.Held > 0.8f)) { if (b.Held > 1 && b.Over <= 0) b.Over = 4; float ux = dx / d, uz = dz / d, v = k.Walk * pace; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Walk); return true; }
        Move(i, ref b, 0, 0, false); if (b.Act != Act.Work) { b.Work = 0; Do(ref b, Act.Work); } b.Yaw = b.AimYaw = MathF.Atan2(s.X - b.X, s.Z - b.Z); return true;
    }

    /// <summary>For tests and tools: the Hive's mind.</summary>
    internal HiveMind HiveMindNow => _hive;
}
