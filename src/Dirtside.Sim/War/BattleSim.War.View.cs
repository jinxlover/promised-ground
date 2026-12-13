using System.Numerics;

namespace Dirtside.Sim.Battle;

// What the player sees of the war (WarView.cs). Only reading; nothing here changes the war.
public sealed partial class BattleSim : IWar
{
    private static readonly string[] GoodNames = ["", "Laser cartridges", "Shells", "Iron", "Copper", "Coal", "Food", "Howitzers", "Mortars", "Iron ore", "Rockets", "Steel", "Stone"]; // v0.3.4 (v034-stores): Good.Stone

    public bool AtWar => _w is not null;
    public string NameOf(Good good) => (uint)good < (uint)GoodNames.Length ? GoodNames[(int)good] : "";
    private bool Unlocked(string? needs) => string.IsNullOrEmpty(needs) || _w!.Known.Contains(needs);
    /// <summary>v0.1.3 (playtest #21, the owner): every lock is research, and every one reads just "Needs Research"; the research's own name is in the tree.</summary>
    internal const string NeedsResearch = "Needs Research";
    private string LockOf(string? needs) => Unlocked(needs) ? "" : "Research";
    /// <summary>Several prerequisites (a research row's "needs" list): all must be known. The lock names the first that isn't.</summary>
    private bool Unlocked(string[]? needs) { if (needs is null) return true; foreach (var n in needs) if (!Unlocked(n)) return false; return true; }
    private string LockOf(string[]? needs) { if (needs is null) return ""; foreach (var n in needs) if (!Unlocked(n)) return LockOf(n); return ""; }

    public IReadOnlyList<BuildingInfo> BuildingKinds => _w is null ? [] : _d.Buildings.Select((b, i) => new BuildingInfo(i, b.Name, b.Shown, b.Means, b.Whose, b.Does, b.Does == Purpose.Airstrip ? StripPrice : b.Cost, b.Does == Purpose.Airstrip ? _d.Airstrip.Work : b.Seconds /* v0.3.10 (v0310-hand): one piece of it, for the build list */, b.Crew, b.Does == Purpose.Crate ? _d.Supply.CrateReach : b.Reach /* v0.1.1 (A2): a squad's crate is within supply.crateReach */, b.HalfWide, b.HalfDeep, b.Height, b.CanBuild, LockOf(b.Needs), b.Room, b.BuiltBy, b.Improves ?? "", Eye: b.Eye, Page: (byte)Math.Clamp(b.Page, 0, 255), Slot: (byte)Math.Clamp(b.Slot, 0, 255),
        SkyReach: b.Does == Purpose.SkyGun ? _d.SkyGun.M.Reach : 0, Fire: RingsOf(b).Fire, FireLeast: RingsOf(b).Least, Arc: RingsOf(b).Arc, OnWall: (byte)Math.Clamp(b.OnWall, 0, 2), Digs: b.Digs, Fixed: b.Does == Purpose.Headquarters || IsSectionKind(i))).ToArray(); // v0.3.4 (contract): see BuildingInfo
    public IReadOnlyList<RecipeInfo> Recipes => _w is null ? [] : _d.Recipes.Select((r, i) => new RecipeInfo(i, r.Shown, r.At, r.Makes, r.Many, r.Seconds, r.Cost, LockOf(r.Needs)) { Name = r.Name, Crew = Math.Max(0, r.Pop) }).ToArray(); // v0.1.2 (economy W1): the population a vehicle raised here takes
    public IReadOnlyList<MakeInfo> Makes => _w is null ? [] : _d.Makes.Select((m, i) => new MakeInfo(i, m.Name, m.Shown, m.Means, m.Hidden ? Side.Nobody /* v0310-hangar: no side's list shows it */ : m.At == "hive" ? Side.Bugs : Side.Humans, m.Made, m.Cost, m.Seconds, _w.Known.Contains(m.Name), WhyNot(i)) { Needs = m.Needs ?? [], Icon = m.Icon ?? "", Crew = Math.Max(0, m.Pop), Age = m.Age /* v0.3.3 (contract; v033-ages) */, Where = m.Also is { Length: > 0 } also ? [m.At, .. also] : [m.At] /* v0.3.4 (contract; v034-garrison) */ }).ToArray(); // v0.1.2 (economy W1): Crew is the population it takes

    /// <summary>Where orbit saw the Hive at the landing: a circle of radius Guess that holds it, its middle off the Hive by up to half of that, the same in every run of this war.</summary>
    private (float X, float Z, float R) HiveGuess()
    {
        var w = _w!; var r = _d.Hive.Guess; if (r <= 0) return (0, 0, 0); var h = Dice.Mix((ulong)w.Hive.Number * 0x9E3779B97F4A7C15UL ^ BitConverter.SingleToUInt32Bits(w.Hive.X) ^ (ulong)BitConverter.SingleToUInt32Bits(w.Hive.Z) << 32);
        var a = (h & 0xFFFF) / 65536f * MathF.Tau; var off = (h >> 16 & 0xFFFF) / 65536f * 0.5f * r; return (w.Hive.X + MathF.Sin(a) * off, w.Hive.Z + MathF.Cos(a) * off, r);
    }

    public WarNow War
    {
        get
        {
            if (_w is not { } w) return default; if (BugEyes) return BugWarNow(w); /* v0.2.1: seen by the bugs (below) */ if (_headsAt == _tick + 1) return WarOf(w, _heads); /* v0.3.11 (frame): the maps and the Make bar ask several times a frame, and it looks at every body's place there is */ int soldiers = 0, engineers = 0, workers = 0, free = 0, carrying = 0, bugs = 0, left = 0; for (var i = 0; i < _b.Length; i++)
            {
                ref var b = ref _b[i]; if (b.Act == Act.Dead) continue; if (b.Side == Side.Bugs) { bugs++; continue; }
                switch (_squads[b.Group].Trade) { case Trade.Engineers: engineers++; break; case Trade.Trucks: break; case Trade.Workers: workers++; if (HandCarries(i - FirstWorker)) carrying++; else if (FreeHand(i - FirstWorker)) free++; break; default: soldiers++; break; }
            }
            for (var k = 0; k < Infantry; k++) if (_squads[k].Used == 0 || Empty(_squads[k].First, _squads[k].Count)) left++;
            _heads = (soldiers, engineers, workers, free, carrying, bugs, left); _headsAt = _tick + 1; return WarOf(w, _heads);
        }
    }
    /// <summary>v0.3.11 (frame): the bodies counted for <see cref="War"/>, and in which tick (+ 1). All else in it is asked anew each time.</summary>
    [Save.Made("counted again when asked")] private (int Soldiers, int Engineers, int Workers, int Free, int Carrying, int Bugs, int Left) _heads; [Save.Made("counted again when asked")] private long _headsAt;
    private WarNow WarOf(WarState w, in (int Soldiers, int Engineers, int Workers, int Free, int Carrying, int Bugs, int Left) n)
    {
            var (gx, gz, gr) = HiveGuess(); return new WarNow(w.Ship.Number, HealthOf(w.Ship), w.Hive.Number, HealthSeen(w.Hive), /* Build 5 (fog): the Hive as last seen */ w.WokenAt >= 0, n.Soldiers, n.Engineers, n.Workers, n.Free, n.Bugs, n.Left, _d.Hive.Link, gx, gz, gr, w.Hive.Known, w.Aide.Mode, w.Aide.Stage, Commander.WhyText(w.Aide.Why), _heardN,
                PopUsed(), PopCap(), n.Carrying); // v0.1.1: Heard (opening W1); v0.1.2 (economy W1): population used and its cap, labourers carrying
    }
    private float HealthOf(Structure s) => Math.Clamp(s.Hp / MathF.Max(1, FullHp(s)), 0, 1); // v0.3.4 (contract; v034-garrison): FullHp
    /// <summary>v0.2.1: the war as the bugs see it. Ours: the Hive; Theirs: the ship, as the bugs last saw it; the guess circle round the ship until they have seen it (ShipGuess);
    /// Bugs: their able bugs. Every part that only means something to the humans is 0.</summary>
    private WarNow BugWarNow(WarState w)
    {
        var bugs = 0; for (var i = FirstBug; i < _b.Length; i++) if (_b[i].Side == Side.Bugs && _b[i].Able) bugs++;
        var (gx, gz, gr) = ShipGuess(); return new WarNow(w.Hive.Number, HealthOf(w.Hive), w.Ship.Number, HealthSeen(w.Ship), true, 0, 0, 0, 0, bugs, 0, _d.Hive.Link, gx, gz, gr, w.Ship.BugKnown);
    }

    private BuildingNow Now(Structure s)
    {
        var d = KindOf(s); if (!AsSeen(s)) { var own = new BuildingNow(s.Number, s.Kind, s.Side, s.X, s.Z, s.Yaw, s.Built, s.Hp, FullHp(s) /* v0.3.4 (contract; v034-garrison) */, s.Busy, s.Crew, d.Crew, s.Recipe, s.Ruin, s.RallyX, s.RallyZ, s.Why, KnownToViewer(s) || ShowAllNow /* v0.2.1: the viewer's side has seen it */, s.Long, s.RallyOn, s.Teams, s.GainNow, s.Held, d.Room, Waiting: s.Waiting, Doomed: s.Doomed, Dug: s.Dug, Flooded: FloodedWork(s), Short: s.Waiting ? s.Short : Good.None, Closed: HoleShut(s, d, s.Ruin), Beds: d.Beds > 0 /* v0.3.4 (contract; v034-garrison): any row with beds */ ? d.Beds : s == _w!.Ship ? _d.Population.ShipBeds : 0, Enough: s.Enough, Pair: s.Pair, Housing: s.Housing /* v0.3.4 (contract; v034-hive) */, Alight: s.Alight > 0, Burnt: s.Burnt, Study: s.Study > _tick ? (s.Study - _tick) * Dt : 0 /* v0.3.5 (contract): v035-siege, v035-raid */).WithRooms(this, s); /* v0.1.2 (rooms W4): Secured, rooms cleared, floors, eggs, flag */ CrewNow(s, d, ref own); FieldNow(s, d, ref own); /* v0.3.2 (contract; v032-workers, v032-field: BattleSim.V032.cs) */ return own; } // Build 5: Flooded is liquid-sim's; v0.1.2 (economy W1): Beds, Enough; (bugs W1): Pair, a bug hole's other end
        // Build 5 (item 14, fog): a bug building as our side last saw it; what goes on inside it isn't seen at all. LastSeen: nobody watches it now.
        if (BugEyes && d.Does == Purpose.Airstrip) return StripSeenNow(s, d); /* v0310-strip: piece by piece (BattleSim.War.AirstripHurt.cs) */ var now = ViewSight.Watched(s.X, s.Z); var ruin = RuinSeen(s); /* v0.2.1: as the viewer's side last saw it */ return new BuildingNow(s.Number, s.Kind, s.Side, s.X, s.Z, s.Yaw, BuiltSeen(s), ruin ? 0 : BugEyes ? s.BugSeenHp : s.SeenHp, d.Health, 0, 0, d.Crew, -1, ruin, s.X, s.Z, "", KnownToViewer(s), s.Long, -1, 0, 0, 0, d.Room, Flooded: now && FloodedWork(s), LastSeen: !now, Closed: HoleShut(s, d, ruin)).WithRooms(this, s); // liquid in a work nobody watches now is not seen either
    }
    /// <summary>owed-rules review: how a bug hole closed (shovelled shut or blown in), for its picture and its label; Open for anything standing or not a hole.</summary>
    private static HoleClosed HoleShut(Structure s, BattleData.BuildingData d, bool ruin) => d.Does == Purpose.BugHole && ruin ? s.Shut ? HoleClosed.Filled : HoleClosed.BlownIn : HoleClosed.Open;
    /// <summary>Every building of ours, and those of theirs our side has found (Build 5, item 14: one never seen isn't in the list at all).</summary>
    public int CopyBuildings(Span<BuildingNow> into) { if (_w is null) return 0; var n = 0; foreach (var s in _w.Buildings) { if (n == into.Length) break; if (Unfound(s) && !ShowAllNow) continue; /* v0.2.1: the other side's, never seen by the viewer's */ into[n++] = Now(s); } return n; }
    public bool Building(int number, out BuildingNow now) { if (_w is not null && Find(number) is { } s && !(FarAsking && Unfound(s))) { now = Now(s); return true; } /* v0.3: the far side asks only of what it has found */ now = default; return false; }

    public int CopyStore(int building, Span<StoreNow> into)
    {
        if (_w is null || Find(building) is not { } s || FarAsking && s.Side != _viewAs) return 0; var n = 0; var net = NetStore(s); // v0.3: the far side sees inside its own stores only // v0.1.4 (note 9): a linked store shows the network's stock of each pooled good
        for (var g = 1; g < WarState.Goods && n < into.Length; g++) { var most = Maker(s) && s.Side == Side.Humans && Pooled((Good)g) ? 0 : MostOf(s, (Good)g); /* a works keeps no bulk goods: it draws from the network */ var has = net && Pooled((Good)g) ? NetStock((Good)g) : s.Has[g]; if (most > 0 || has > 0) into[n++] = new StoreNow((Good)g, has, s.Coming[g], most, net && Pooled((Good)g)); /* v0.1.8 (ui, item 23): Shared: these are every linked store's numbers, so the card can say so */ } return n;
    }

    public int CopyQueue(int building, Span<QueueNow> into)
    {
        if (_w is null || Find(building) is not { } s || FarAsking && s.Side != _viewAs) return 0; /* v0.3: its own queues only */ if (KindOf(s).Does == Purpose.Fitting) return CopyKitQueue(s, into); /* a fitting hall: Make is the kit (BattleSim.War.Kit.cs) */ if (s.Side == Side.Bugs) return CopyNestQueue(s, into); /* v0.2.1: the Hive's or a colony burrow's nests waiting (War/BattleSim.War.BugView.cs) */ var n = 0; foreach (var m in s.Queue)
        {
            // build: two lines, research and the rest; the first of each goes on.
            if (n == into.Length) break; var research = _d.Makes[m].Made == Made.Research; var head = n == Head(s, research); var kept = research ? ResearchNow(m) : default; /* v0.3.2 (v032-workers, G20): a research's own progress, head or not */
            var paid = research ? kept.Paid : head && s.Paid; into[n] = new QueueNow(m, research ? kept.Part : head ? s.Part : 0, paid, head && !paid ? WhyNot(m, s) : "", s.Repeats.Contains(m)); /* v0.1.2 (ui-build W4): the loop mark */ n++;
        }
        return n;
    }

    public int CopyStocks(Side side, Span<StockNow> into)
    {
        if (_w is not { } w) return 0; var n = 0; var old = (w.Mark + 1) % 12; for (var g = 1; g < WarState.Goods && n < into.Length; g++)
        {
            // Has: in every standing building. Ready: what building and orders may spend (Stored: headquarters and depots, less what trucks were promised). Most: their room for it.
            int has = 0, ready = 0, most = 0; if (side == Side.Humans && Pooled((Good)g)) { has = ready = NetStock((Good)g); most = NetCap((Good)g); } // v0.1.4 (note 9): one number, the network's, everywhere
            else foreach (var s in w.Buildings)
            {
                if (s.Side != side || !s.Stands) continue; has += s.Has[g]; var p = KindOf(s).Does; if (side == Side.Bugs && p == Purpose.Cistern) { most += Math.Max(0, _d.Cistern.Room); continue; } /* v0.3.4 (v034-hive, B16): a Cistern's room in the one store */ if (p is not (Purpose.Headquarters or Purpose.Depot) && !(p is Purpose.Crate or Purpose.Magazine /* v0.3.4 (v034-stores): a Magazine's too */ && Ammo((Good)g))) continue; ready += s.Has[g] - s.Going[g]; most += MostOf(s, (Good)g); // v0.1.1 (A2): ammo crates count too
            }
            into[n++] = new StockNow((Good)g, has, (w.In[(int)side, g] - w.InWas[old, (int)side, g]) / 2f, (w.Out[(int)side, g] - w.OutWas[old, (int)side, g]) / 2f, ready, most);
        }
        return n;
    }

    public int CopyRoads(Span<Vector2> into)
    {
        var n = _w?.Ways.CopyRoads(into) ?? 0; if (!BugEyes || ShowAllNow) return n; var m = 0; /* v0.2.1: seen by the bugs, only the roads where a bug has looked */
        for (var k = 0; k < n; k++) if (ViewSight.SeenAt(into[k].X, into[k].Y)) into[m++] = into[k]; return m;
    }
    public int CopyPatches(Span<PatchNow> into) { if (_w is null) return 0; var p = _w.Planet.Patches; var n = Math.Min(p.Length, into.Length); for (var i = 0; i < n; i++) into[i] = new PatchNow(i, p[i].Good, p[i].X, p[i].Z, p[i].Radius, p[i].Left, p[i].Full, BugEyes ? p[i].FoundBugs : p[i].Found); /* v0.2.1: found by the viewer's side */ return n; }
    public PlanetMap? Map => _w?.Planet.Map;

    /// <summary>The list of places for the picture, as the viewer's side sees them: the guns that are there, and every building. Into into; returns how many.
    /// here: this PC's own list (the guns' fill is kept on _places too, as it always was); false: the far side's (v0.3, ShowFor), which writes nothing else.</summary>
    private int ShowWar(PlaceView[] into, bool here)
    {
        var w = _w!; var n = 0; for (var k = 0; k < _tubes.Length && k < _places.Length && n < into.Length; k++) if (!_tubes[k].Missing && (!BugEyes || ShowAllNow || w.BugSight.Watched(_tubes[k].X, _tubes[k].Z))) { /* v0.2.1: seen by the bugs, our guns only where a bug watches */ var p = _places[k]; p.Full = Math.Clamp(_tubes[k].Rounds / (float)Math.Max(1, _tubes[k].Mortar ? _d.Mortar.Rounds : _d.Howitzer.Rounds), 0, 1); if (here) _places[k].Full = p.Full; into[n++] = p; }
        foreach (var s in w.Buildings)
        {
            if (n == into.Length) break; if (!KnownToViewer(s) && !ShowAllNow || RuinSeen(s) && RuinGone(s) || !s.Ruin && Lifted(s)) continue; /* v0.1.2 (crates W2): a carried crate is drawn in its carriers' hands (CopyLifts) */ /* Build 5 (buildings-wire W4): a ruin that has faded is gone; theirs only once seen fallen (fog) */ var d = KindOf(s); var seen = AsSeen(s); var built = BuiltSeen(s); BuildingNow lies = default; var asLies = BugEyes && !ShowAllNow && d.Does == Purpose.Airstrip; if (asLies) { lies = StripSeenNow(s, d); if (!lies.Known) continue; built = lies.Built; } /* v0.3.10: an airstrip for the bugs: only the pieces they have seen, its place and its Version too (panel 42 and the buildings' list say the same) */ var health = RuinSeen(s) ? 0 : HealthSeen(s); var most = 0; var good = 0; var full = 0; if (!seen) for (var g = 1; g < WarState.Goods; g++) { full += s.Has[g]; if (s.Has[g] > most) { most = s.Has[g]; good = g; } } // Build 5 (item 14): theirs as last seen, nothing of what is inside
            var room = d.Holds; if (d.Does is Purpose.Crate or Purpose.Gun or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (contract; v034-sky): a post's stack as a gun's */ or Purpose.Magazine /* v0.3.4 (v034-stores): full by its own rooms */ && !seen) { room = 0; foreach (var g in AmmoGoods) room += MostOf(s, g); if (d.Does == Purpose.Crate) good = 0; } // v0.1.1 (A2): an ammo crate full by what it holds (no piles beside it: it is the box); a gun's stack of shells piled by it
            KitFull(s, d, seen, ref room, ref full); // v0.3.2 (contract; v032-orbit): a weapon drop empties as its kits go (BattleSim.V032.cs)
            // The version changes when the shape does: in twentieths, so the shadows aren't drawn again for every scratch.
            into[n++] = new PlaceView
            {
                Id = s.Number, Kind = (ushort)(FirstBuildingKind + s.Kind), Side = s.Side, X = asLies ? lies.X : s.X, Z = asLies ? lies.Z : s.Z, Yaw = asLies ? lies.Yaw : s.Yaw, Built = MathF.Min(1, MathF.Floor(built * 20) / 20), Health = MathF.Ceiling(health * 20) / 20, Busy = seen ? 0 : s.Busy,
                Full = room > 0 ? Math.Clamp(full / (float)room, 0, 1) : 0, Holds = good == 0 ? default : new Cargo((ushort)good, (ushort)Math.Min(60000, most)), Version = (asLies ? (int)(lies.X * 2) * 31 + (int)(lies.Z * 2) : s.Version) * 1024 + (int)(built * 20) * 32 + (int)MathF.Ceiling(health * 20), Inside = seen ? (byte)0 : (byte)Math.Clamp(s.Held, 0, 255),
                RuinAge = RuinSeen(s) ? RuinAge(s) : 0, // Build 5 (buildings-wire W4): the ruin sinks and fades over war.json ruins.fade
                Waiting = !seen && s.Waiting, Short = seen ? Good.None : s.Short, // Build 5 (item 9, b5-ghosts): an ordered ghost waiting for goods, and what it is short of
                Closed = HoleShut(s, d, RuinSeen(s)), // owed-rules: shovelled shut or blown in, for its picture
                Open = d.Does == Purpose.Gate && !seen ? s.Open : 0, // v0.3.4 (v034-walls): a gate's leaves
                Charred = s.Side == Side.Humans && s.Burnt && RuinSeen(s), // v0.3.5 (contract; v035-siege, C13): a ruin of ours that fell burning
            };
        }
        return n;
    }
    private int FirstBuildingKind => _d.Kinds.Length + 3;
}
