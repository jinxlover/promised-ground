using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1, track owed-rules: does-it-break checks only, nothing about balance. Each was seen failing once (docs/reports/v011-owed-rules.md).</summary>
public class V011OwedRulesTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static BuildingNow B(BattleSim s, int number) { s.Building(number, out var b); return b; }
    private static GroupInfo[] Groups(BattleSim s, GroupKind kind) { var g = new GroupInfo[1024]; var n = s.CopyGroups(g); return g[..n].Where(x => x.Kind == kind && x.Able > 0 && x.Side == Side.Humans).OrderBy(x => x.Number).ToArray(); }
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside owed tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>Item 1 (v0.1.2: population is a cap): the starter kit lands with homes, so a new war has room for Engineers and a Rifle squad at once.
    /// Broken once: starterKit.workers 0.</summary>
    [Fact]
    public void TheStartLeavesIdleWorkersForEngineersAndARifleSquad()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Stock: 4), With()); for (var t = 0; t < 20 * 30; t++) s.Step();
        var kit = Field<WarState>(s, "_w").Buildings.Count(b => b.Side == Side.Humans && b.Stands && b.Number != s.War.Ours); Assert.True(kit >= 5, $"the starter kit stands: {kit}");
        var room = s.War.PopulationCap - s.War.Population; Assert.True(room >= 15, $"population {s.War.Population} of {s.War.PopulationCap}: no room for Engineers and a Rifle squad"); // v0.1.2: population is a cap
        foreach (var name in new[] { "engineers", "squad" }) Assert.Equal("", (string)Call(s, "WhyNot", WarTests.Make(s, name))!);
        s.Give(new Order(OrderKind.Make, s.War.Ours, What: WarTests.Make(s, "engineers"))); s.Give(new Order(OrderKind.Make, s.War.Ours, What: WarTests.Make(s, "squad")));
        var engineers = Groups(s, GroupKind.Engineers).Length; for (var t = 0; t < 20 * 90 && (Groups(s, GroupKind.Engineers).Length == engineers || Groups(s, GroupKind.Squad).Length == 0); t++) s.Step();
        Assert.True(Groups(s, GroupKind.Engineers).Length > engineers && Groups(s, GroupKind.Squad).Length > 0, "the first Engineers and Rifle squad weren't made");
    }

    /// <summary>Item 2 (the owner's A5: steel on heavy vehicles, tanks and howitzer tanks): everything that costs steel needs research that leads through Steel, so nothing can be
    /// ordered that waits for steel that can never be made. Broken once: howitzer_tank without steelmaking.</summary>
    [Fact]
    public void EverythingThatCostsSteelNeedsTheSteelResearch()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Works: false), With()); var d = Field<BattleData>(s, "_d");
        bool Leads(string? research, int depth = 0) { if (research is null || depth > 32) return false; if (research == "steelmaking") return true; var m = d.Makes.FirstOrDefault(x => x.Name == research); return m?.Needs is { } n && n.Any(x => Leads(x, depth + 1)); }
        var costly = 0; foreach (var r in d.Recipes.Where(r => r.Cost[Good.Steel] > 0)) { costly++; Assert.True(Leads(r.Needs), $"recipe {r.Name} costs steel, but its research {r.Needs} doesn't need Steel"); }
        foreach (var m in d.Makes.Where(m => m.Cost[Good.Steel] > 0)) { costly++; Assert.True(m.Needs?.Any(x => Leads(x)) == true, $"{m.Name} costs steel, but its research doesn't need Steel"); }
        Assert.True(costly >= 3, "the Construction Vehicle, the Ox and the howitzer tank cost steel");
        foreach (var name in new[] { "howitzer_tank", "tanks" }) Assert.True(Leads(name), $"{name} research doesn't need Steel");
    }

    /// <summary>Item 3: an outline given to a Construction Vehicle (and any outline when only vehicles are left to build) says "Waiting for Construction Vehicle", never "Waiting for
    /// Engineers". Broken once: the word put back to "Waiting for Engineers".</summary>
    [Fact]
    public void AnOutlineAConstructionVehicleWillBuildWaitsForIt()
    {
        var n = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0, ["war.start.iron"] = 400,
            ["war.start.copper"] = 200, ["war.start.food"] = 200, ["war.makes.plough.seconds"] = 1 };
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 60, Works: false), BattleNumbers.Own(0, 0).Make(n)); s.Building(s.War.Ours, out var ship); var w = Field<WarState>(s, "_w");
        w.Known.Add("steelmaking"); w.Known.Add("ploughs"); w.Ship.Has[(int)Good.Steel] += 30; s.Give(new Order(OrderKind.Make, ship.Number, What: WarTests.Make(s, "plough")));
        for (var t = 0; t < 400 && Groups(s, GroupKind.Plough).Length == 0; t++) s.Step(); var plough = Assert.Single(Groups(s, GroupKind.Plough));
        int Put(int group, Vector2 near)
        {
            var kind = WarTests.Kind(s, "hospital"); for (var r = 0f; r < 300; r += 6) for (var a = 0; a < 24; a++)
            {
                var p = near + r * new Vector2(MathF.Cos(a * MathF.Tau / 24), MathF.Sin(a * MathF.Tau / 24)); var o = new Order(OrderKind.Build, group, p.X, p.Y, p.X, p.Y + 10, What: kind); if (!s.CanBuild(o).Can) continue;
                s.Give(o); s.Step(); var all = new BuildingNow[2048]; var c = s.CopyBuildings(all); return all[..c].Where(b => b.Kind == kind).Max(b => b.Number);
            }
            throw new Xunit.Sdk.XunitException("nowhere for a hospital");
        }
        var given = Put(plough.Number, new(ship.X + 70, ship.Z + 60)); Assert.Equal(BattleSim.WaitingForPlough, B(s, given).Why);
        var other = Put(-1, new(ship.X - 70, ship.Z - 60)); for (var t = 0; t < 40; t++) s.Step(); Assert.NotEqual("Waiting for Engineers", B(s, other).Why); Assert.Equal(BattleSim.WaitingForPlough, B(s, other).Why); // no Engineers: only the vehicle builds it
    }

    /// <summary>Item 4: Engineer teams keep their numbers through a save and load, and a team made after the load gets the next number, not 1 again. Broken once: TeamsMade not saved.</summary>
    [Fact]
    public void EngineerTeamNumbersAreKeptAfterALoad()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Stock: 4), With(("war.start.engineers", 3), ("war.makes.engineers.seconds", 1))); s.Step();
        Assert.Equal([1, 2, 3], Groups(s, GroupKind.Engineers).Select(g => g.Team).ToArray());
        s.Give(new Order(OrderKind.Make, s.War.Ours, What: WarTests.Make(s, "engineers"))); for (var t = 0; t < 20 * 30 && Groups(s, GroupKind.Engineers).Length < 4; t++) s.Step(); // one more than landed, before the save
        Assert.Equal([1, 2, 3, 4], Groups(s, GroupKind.Engineers).Select(g => g.Team).Order().ToArray());
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "teams.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file);
        using var back = WarSave.Load(file); Assert.Equal([1, 2, 3, 4], Groups(back, GroupKind.Engineers).Select(g => g.Team).Order().ToArray());
        back.Give(new Order(OrderKind.Make, back.War.Ours, What: WarTests.Make(back, "engineers"))); for (var t = 0; t < 20 * 30 && Groups(back, GroupKind.Engineers).Length < 5; t++) back.Step();
        Assert.Equal([1, 2, 3, 4, 5], Groups(back, GroupKind.Engineers).Select(g => g.Team).Order().ToArray());
    }

    /// <summary>Item 5: the picture is told how a bug hole closed: shovelled shut by our Engineers (it stays a while, fading like a ruin) or blown in by explosives.
    /// Broken once: the filled hole gone at once (no RuinAt).</summary>
    [Fact]
    public void AClosedBugHoleTellsThePictureHowItClosed()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 1200, Squads: 1, Bugs: 300), With(("war.ruins.fade", 10))); for (var t = 0; t < 20 * 12; t++) s.Step(); var w = Field<WarState>(s, "_w"); // past the first ruins.fade seconds
        Structure Hole(float along) { float x = w.Planet.ShipX + (w.Planet.HiveX - w.Planet.ShipX) * along, z = w.Planet.ShipZ + (w.Planet.HiveZ - w.Planet.ShipZ) * along + 40; var h = (Structure)Call(s, "Place", (int)Call(s, "BuildingKind", "bug_hole")!, x, z, 0f, 1f)!; h.Known = true; return h; }
        PlaceView? Shown(Structure h) { foreach (var p in s.Places) if (p.Id == h.Number) return p; return null; }
        var a = Hole(0.3f); var b = Hole(0.4f); s.Step(); Assert.Equal(HoleClosed.Open, Shown(a)!.Value.Closed);
        Call(s, "ShutHole", b); var by = Array.FindIndex(Field<Body[]>(s, "_b"), x => x.Side == Side.Humans && x.Able);
        for (var n = 0; n < 20 && !a.Ruin; n++) Call(s, "Blast", a.X + 1, a.Z, 0.1f, 0, by, -1, 0f, 0f); Assert.True(a.Ruin && !a.Shut && b.Ruin && b.Shut);
        for (var t = 0; t < 20 * 5; t++) s.Step();
        Assert.Equal(HoleClosed.Filled, Assert.NotNull(Shown(b)).Closed); Assert.Equal(HoleClosed.BlownIn, Assert.NotNull(Shown(a)).Closed);
        Assert.Equal(HoleClosed.Filled, B(s, b.Number).Closed); Assert.Equal(HoleClosed.BlownIn, B(s, a.Number).Closed); // review: the label says "filled", not "in ruins"
        foreach (var p in s.Places) if (p.Id != a.Number && p.Id != b.Number) Assert.Equal(HoleClosed.Open, p.Closed);
        for (var t = 0; t < 20 * 8; t++) s.Step(); Assert.Null(Shown(b)); // the scar fades like any ruin, and is gone
    }
    /// <summary>Review: men split off an Engineers team are a new team with the next number, not a number left in the squad slot by whoever had it before.
    /// Broken once: NewSquad not giving a number.</summary>
    [Fact]
    public void MenSplitOffATeamAreANewTeamWithTheNextNumber()
    {
        using var s = BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 0), With(("war.start.engineers", 2), ("war.start.mortars", 0), ("war.start.howitzers", 0), ("war.steady.landed", 0), ("war.builders.kit", 0)));
        for (var t = 0; t < 20; t++) s.Step(); var teams = Groups(s, GroupKind.Engineers); Assert.Equal([1, 2], teams.Select(g => g.Team).ToArray());
        var men = new List<int>(); foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead && s.GroupOf(b.Id) == teams[0].Number) men.Add(b.Id); Assert.True(men.Count >= 2, $"team 1 has {men.Count} men");
        foreach (var id in men.Take(2)) s.Give(new Order(OrderKind.Detach, id, What: 1)); s.Give(new Order(OrderKind.Detach, -1, What: 1)); var made = new int[8]; var n = s.CopyMade(made); Assert.Equal("", s.DetachWhy); Assert.Equal(1, n); s.Step();
        Assert.Equal(3, Assert.Single(Groups(s, GroupKind.Engineers), g => g.Number == made[0]).Team);
    }

    /// <summary>Review (found by the builder): a building taken down quietly in the war's first ruins.fade seconds is gone at once, as it is later; its RuinAt was below 0 and it never faded.
    /// Broken once: the old RuinAt (a tick before the fade).</summary>
    [Fact]
    public void ABuildingTakenDownQuietlyEarlyIsGoneAtOnce()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Works: false), With(("war.ruins.fade", 120))); s.Step(); var w = Field<WarState>(s, "_w");
        var h = (Structure)Call(s, "Place", (int)Call(s, "BuildingKind", "hospital")!, w.Planet.ShipX + 80, w.Planet.ShipZ + 80, 0f, 1f)!; h.Known = true; s.Step();
        Assert.Contains(s.Places.ToArray(), p => p.Id == h.Number);
        typeof(BattleSim).GetMethod("Wreck", Any, [typeof(Structure), typeof(bool)])!.Invoke(s, [h, true]); s.Step(); Assert.True(h.Ruin);
        Assert.DoesNotContain(s.Places.ToArray(), p => p.Id == h.Number);
    }
    /// <summary>Integration (v0.1.1 owed run): a cargo truck told to wait is still waiting after the war is saved and loaded (the save copies every field, the truck's hold too).
    /// Broken once: the hold cleared after loading.</summary>
    [Fact]
    public void AHeldCargoTruckStillWaitsAfterALoad()
    {
        using var s = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10) { Colonies = 0 }, With()); for (var t = 0; t < 20 * 3; t++) s.Step();
        var truckKind = s.Kinds.Select((k, i) => (k, i)).First(x => x.k.Name == "truck").i;
        var truck = s.Bodies.ToArray().First(b => b.Kind == truckKind && b.Side == Side.Humans && b.Role == 15 && b.Look != 1 && b.Act != Act.Dead && s.GroupOf(b.Id) < 0).Id;
        s.Give(new Order(OrderKind.Stop, -1, Man: truck)); s.Step(); Assert.True(s.TruckWaits(truck), "Stop didn't hold the truck");
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "held.war"); WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file); Assert.True(l.TruckWaits(truck), "the held truck went back to work after a load"); for (var t = 0; t < 20; t++) l.Step(); Assert.True(l.TruckWaits(truck));
    }
}
