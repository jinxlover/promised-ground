using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1, track steel (A5, note 27; the owner's A5.1-A5.4): steel, the advanced furnace and the Construction Vehicle. Does-it-break checks only, nothing about balance.
/// Each was seen failing once (docs/reports/v011-steel.md).</summary>
public class V011SteelTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static T Static<T>(string name) => (T)typeof(BattleSim).GetField(name, Any)!.GetValue(null)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static WarState W(BattleSim s) => Field<WarState>(s, "_w");
    private static Structure Place(BattleSim s, string kind, float x, float z, float built = 1) => (Structure)Call(s, "Place", WarTests.Kind(s, kind), x, z, 0f, built)!;
    private static int Make(BattleSim s, string name) => s.Makes.First(m => m.Name == name).Number;
    private static int Recipe(BattleSim s, string name) => Array.FindIndex(s.Data.Recipes, r => r.Name == name);

    /// <summary>A small war with no start base; trucks killed unless asked for (so only what the check does moves goods).</summary>
    private static BattleSim War(bool trucks, params (string, float)[] more)
    {
        var n = new Dictionary<string, float> { ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0, ["war.start.iron"] = 600, ["war.start.copper"] = 300,
            ["war.start.food"] = 300, ["war.start.coal"] = 300, ["works.power.smallPole.supply"] = 400 };
        foreach (var (k, v) in more) n[k] = v;
        var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 30, Works: false), BattleNumbers.Own(0, 0).Make(n));
        if (!trucks) { var b = Field<Body[]>(s, "_b"); foreach (var q in Field<Squad[]>(s, "_squads")) if (q.Trade == Trade.Trucks) for (var i = q.First; i < q.First + q.Count; i++) { b[i].Act = Act.Dead; b[i].Gone = true; } }
        return s;
    }

    /// <summary>Power beside the ship: pump, boiler with coal, steam engine and a small pole whose square (made wide) reaches the furnace.</summary>
    private static void Power(BattleSim s)
    {
        var w = W(s); float x = w.Ship.X - 150, z = w.Ship.Z + 200; Place(s, "offshore_pump", x, z); var boiler = Place(s, "boiler", x + 3, z); boiler.Has[(int)Good.Coal] = 200; Place(s, "steam_engine", x + 7.25f, z);
        Call(s, "AddPole", WarTests.Kind(s, "small_pole"), x + 7.25f, z + 5, 1f);
    }

    /// <summary>Check 1 (A5.1): an advanced furnace with iron, coal and power makes steel; with no power it makes none and says why.
    /// Break: let it smelt with no power.</summary>
    [Fact]
    public void SteelIsMadeOnPowerAndNoneWithout()
    {
        foreach (var powered in (ReadOnlySpan<bool>)[true, false])
        {
            using var s = War(false); var w = W(s); if (powered) Power(s);
            var f = Place(s, "advanced_furnace", w.Ship.X - 170, w.Ship.Z + 170); f.Has[(int)Good.Iron] = 60; f.Has[(int)Good.Coal] = 12; var before = w.In[1, (int)Good.Steel];
            for (var i = 0; i < 60 * ISimView.TicksPerSecond; i++) s.Step(); var made = w.In[1, (int)Good.Steel] - before;
            if (powered) Assert.True(made > 0 && f.Has[(int)Good.Steel] > 0 && f.Has[(int)Good.Coal] < 12, $"with power: {made} steel made in a minute, {f.Has[(int)Good.Iron]} iron and {f.Has[(int)Good.Coal]} coal left, \"{f.Why}\"");
            else Assert.True(made == 0 && f.Has[(int)Good.Iron] == 60 && f.Why.Length > 0, $"without power: {made} steel made, {f.Has[(int)Good.Iron]} iron left, \"{f.Why}\"");
        }
    }

    /// <summary>Check 2: trucks carry the furnace's steel away (to the ship) and never take its iron or coal. Break: "gives only what it made" off for the advanced furnace.</summary>
    [Fact]
    public void TrucksTakeOnlyTheSteel()
    {
        using var s = War(true); var w = W(s); var f = Place(s, "advanced_furnace", w.Ship.X - 90, w.Ship.Z + 60); f.Has[(int)Good.Steel] = 60; f.Has[(int)Good.Iron] = 40; f.Has[(int)Good.Coal] = 10;
        var gun = Place(s, "gun_works", w.Ship.X + 80, w.Ship.Z - 70); gun.Recipe = Recipe(s, "howitzer"); // a works that wants iron, so the furnace's iron is tempting
        Assert.Equal(0, (int)Call(s, "Spare", f, Good.Iron)!); Assert.Equal(0, (int)Call(s, "Spare", f, Good.Coal)!); Assert.Equal(60, (int)Call(s, "Spare", f, Good.Steel)!);
        Call(s, "PlanHauls"); var h = Field<object>(s, "_haul"); var jobs = Field<Haulage.Job[]>(h, "Jobs"); var n = Field<int>(h, "JobsN"); var steel = 0;
        for (var k = 0; k < n; k++) if (jobs[k].From == f.Slot) { Assert.Equal(Good.Steel, jobs[k].Good); steel++; }
        Assert.True(steel > 0, "no truck job takes the furnace's steel");
    }

    /// <summary>Check 3 (A5.3): no steel, no Construction Vehicle ("Not enough steel", nothing taken); with 30 it is made and the steel is gone. Break: Steel left out of Cost's indexer.</summary>
    [Fact]
    public void TheConstructionVehicleCostsSteel()
    {
        using var s = War(false, ("war.makes.plough.seconds", 1), ("war.start.workers", 8)); var w = W(s); s.Building(s.War.Ours, out var ship); w.Known.Add("steelmaking"); w.Known.Add("ploughs");
        w.Ship.Has[(int)Good.Steel] = 0; var iron = w.Ship.Has[(int)Good.Iron]; s.Give(new Order(OrderKind.Make, ship.Number, What: Make(s, "plough")));
        var into = new QueueNow[8]; for (var i = 0; i < 2 * ISimView.TicksPerSecond; i++) s.Step();
        Assert.True(s.CopyQueue(ship.Number, into) == 1 && !into[0].Paid && into[0].Why == "Not enough steel", $"no steel: queue says \"{into[0].Why}\", paid {into[0].Paid}");
        Assert.Equal(iron, w.Ship.Has[(int)Good.Iron]);
        w.Ship.Has[(int)Good.Steel] = 30; var made = false; var g = new GroupInfo[512];
        for (var i = 0; i < 20 * ISimView.TicksPerSecond && !made; i++) { s.Step(); var c = s.CopyGroups(g); for (var k = 0; k < c; k++) made |= g[k].Kind == GroupKind.Plough && g[k].Able > 0; }
        Assert.True(made, "with 30 steel no Construction Vehicle was made"); Assert.Equal(0, w.Ship.Has[(int)Good.Steel]);
    }

    /// <summary>Check 4 (A5.3): a gun works on the Ox waits for steel ("Waiting for steel") and makes nothing; trucks bring the ship's steel and it starts. Break: the recipe's steel not paid.</summary>
    [Fact]
    public void AnOxWaitsForSteel()
    {
        using var s = War(true, ("war.start.workers", 12), ("war.start.iron", 2000)); var w = W(s); foreach (var r in new[] { "artillery", "howitzer_tank", "tanks", "steelmaking" }) w.Known.Add(r);
        var gun = Place(s, "gun_works", w.Ship.X - 60, w.Ship.Z + 50); gun.Recipe = Recipe(s, "ox"); var ox = s.Data.Recipes[gun.Recipe];
        gun.Has[(int)Good.Iron] = 200; gun.Has[(int)Good.Copper] = 80; gun.Has[(int)Good.Coal] = 40; w.Ship.Has[(int)Good.Steel] = 0;
        for (var i = 0; i < 30 * ISimView.TicksPerSecond; i++) s.Step();
        Assert.True(gun.Why == "Waiting for steel" && gun.Work <= 0, $"no steel: the gun works says \"{gun.Why}\", work {gun.Work}");
        w.Ship.Has[(int)Good.Steel] = 60; var started = false;
        for (var i = 0; i < 90 * ISimView.TicksPerSecond && !started; i++) { s.Step(); started = gun.Work > 0; }
        Assert.True(started, $"with steel at the ship the Ox never started: \"{gun.Why}\", the works holds {gun.Has[(int)Good.Steel]} steel, the ship {w.Ship.Has[(int)Good.Steel]}");
        Assert.True(gun.Has[(int)Good.Steel] < ox.Cost[Good.Steel] || w.Out[1, (int)Good.Steel] >= ox.Cost[Good.Steel], "the Ox started but its steel was not paid");
    }

    /// <summary>Check 5 (note 27): the Construction Vehicle may build every building Engineers may build, and one finishes a hospital sooner than one team of Engineers.
    /// Break: BuildingInfo.By("plough") back to its own list; plough.buildTeams 0.5.</summary>
    [Fact]
    public void TheConstructionVehicleBuildsEverythingAndSooner()
    {
        int Ticks(bool cv)
        {
            using var s = War(false, ("war.start.engineers", cv ? 0 : 1), ("war.makes.plough.seconds", 1), ("war.start.workers", 8)); var w = W(s); s.Building(s.War.Ours, out var ship);
            if (cv)
            {
                foreach (var k in s.BuildingKinds) if (k.Side == Side.Humans && k.By("engineers")) Assert.True(k.By("plough"), $"the Construction Vehicle may not build {k.Name}");
                w.Known.Add("ploughs"); w.Ship.Has[(int)Good.Steel] = 30; s.Give(new Order(OrderKind.Make, ship.Number, What: Make(s, "plough"))); var g = new GroupInfo[512]; var made = false;
                for (var i = 0; i < 30 * ISimView.TicksPerSecond && !made; i++) { s.Step(); var c = s.CopyGroups(g); for (var k = 0; k < c; k++) made |= g[k].Kind == GroupKind.Plough && g[k].Able > 0; }
                Assert.True(made, "no Construction Vehicle was made");
            }
            var site = Place(s, "hospital", ship.X - 60, ship.Z + 60, 0); var t = 0;
            for (; t < 400 * ISimView.TicksPerSecond && site.Built < 1; t++) s.Step();
            Assert.True(site.Built >= 1, $"{(cv ? "the Construction Vehicle" : "the Engineers")} never finished the hospital ({site.Built:P0}, \"{site.Why}\")"); return t;
        }
        int byCv = Ticks(true), byTeam = Ticks(false);
        Assert.True(byCv < byTeam, $"the Construction Vehicle took {byCv / ISimView.TicksPerSecond} s, one Engineers team {byTeam / ISimView.TicksPerSecond} s");
    }

    /// <summary>Check 6 (A5.2): the Construction Vehicle's research is locked until steel is known, steel until electric smelting is. Break: drop the needs from the row.</summary>
    [Fact]
    public void ResearchOrder()
    {
        using var s = War(false); var w = W(s); s.Building(s.War.Ours, out var ship); var into = new QueueNow[8];
        bool Takes(string research) { s.Give(new Order(OrderKind.Make, ship.Number, What: Make(s, research))); var n = s.CopyQueue(ship.Number, into); var takes = false; for (var k = 0; k < n; k++) takes |= s.Makes[into[k].Make].Name == research; return takes; }
        w.Known.Remove("electric_smelting"); w.Known.Remove("steelmaking");
        Assert.False(Takes("steelmaking"), "steel was taken before electric smelting"); Assert.False(Takes("ploughs"), "the Construction Vehicle was taken before steel");
        w.Known.Add("electric_smelting"); Assert.True(Takes("steelmaking"), "steel refused after electric smelting");
        w.Known.Add("steelmaking"); Assert.True(Takes("ploughs"), "the Construction Vehicle refused after steel");
    }

    /// <summary>Check 7 (A5.4): every word list and per-good table has a place for every good (12), WreckFell included. Break: "Waiting for steel" left out.</summary>
    [Fact]
    public void EveryGoodHasItsWords()
    {
        foreach (var list in (ReadOnlySpan<string>)["GoodNames", "NotEnough", "WaitingFor", "GoodWords"]) Assert.True(Static<string[]>(list).Length == WarState.Goods, $"{list} has {Static<string[]>(list).Length} words for {WarState.Goods} goods");
        Assert.Equal("Waiting for steel", Static<string[]>("WaitingFor")[(int)Good.Steel]); Assert.Equal("Not enough steel", Static<string[]>("NotEnough")[(int)Good.Steel]);
        Assert.Equal(YardBook.Wrecks * WarState.Goods, new YardBook().WreckFell.Length);
    }
}
