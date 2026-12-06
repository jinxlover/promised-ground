using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Factory;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 8 stages 3-4 (track yards): belts, arms, electric mines and furnaces in a yard, on the war's power net. Does-it-break checks only; how it plays is the owner's to see.
/// Each was seen failing once (docs/reports/b4-yards.md).</summary>
public class B4YardsTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static Structure Place(BattleSim s, string kind, float x, float z, float yaw = 0) => (Structure)Call(s, "Place", Kind(s, kind), x, z, yaw, 1f)!;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside yards tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A war without the start base (so only our furnace makes iron) and without trucks (so only belts and arms carry), with the research for the yard known.</summary>
    private static BattleSim NewWar(params (string, float)[] changed)
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 50, Works: false), With(changed)); var w = War(s);
        foreach (var r in new[] { "steam_power", "logistics", "automation", "electric_mining", "electric_smelting" }) w.Known.Add(r);
        var b = (Body[])Field(s, "_b"); foreach (var q in (Squad[])Field(s, "_squads")) if (q.Trade == Battle.Trade.Trucks) for (var i = q.First; i < q.First + q.Count; i++) { b[i].Act = Act.Dead; b[i].Gone = true; }
        w.Ship.Has[(int)Good.Iron] += 500; w.Ship.Has[(int)Good.Copper] += 200; w.Ship.Has[(int)Good.IronOre] = 0; return s;
    }

    /// <summary>The middle of cell (x, z) of yard 0, in metres.</summary>
    private static Vector2 Cell(BattleSim s, int x, int z) { ref var y = ref War(s).Yards.Yards[0]; return new(y.X - y.Half + (x + 0.5f) * Factory.Map.Tile, y.Z - y.Half + (z + 0.5f) * Factory.Map.Tile); }

    /// <summary>A yard founded beside the ship, and in it, from west to east along one row: an electric mine facing east (preloaded with ore if asked), a belt of four tiles, an arm, an
    /// electric furnace. Power (if asked): pump, boiler with coal, steam engine and a small pole whose square (works.power.smallPole.supply, made wide in the test) reaches all of it.
    /// Belt and arm are ordered as the player does; their ghosts are then finished at once (Engineers' walking is not what this checks).</summary>
    private static (Structure Mine, Structure Furnace, YardGrid Grid) Chain(BattleSim s, bool power, int ore = 0)
    {
        var w = War(s); var at = new Vector2(w.Ship.X - 150, w.Ship.Z + 150); var k = (int)Call(s, "FoundYard", at)!; Assert.Equal(0, k); var g = w.Yards.Grids[0]!; var c = g.Map.N / 2;
        var m = Cell(s, c + 1, c + 1); var mine = Place(s, "electric_mine", m.X, m.Y, MathF.PI / 2); mine.Patch = Array.FindIndex(w.Planet.Patches, p => p.Good == Good.Iron && p.Left > 1000); mine.Has[(int)Good.IronOre] = ore;
        var f = Cell(s, c + 9, c + 1); var furnace = Place(s, "electric_furnace", f.X, f.Y, MathF.PI / 2); Call(s, "TakeIn", mine); Call(s, "TakeIn", furnace); // as the Build order does
        Vector2 a = Cell(s, c + 3, c + 1), b = Cell(s, c + 6, c + 1), arm = Cell(s, c + 7, c + 1);
        Assert.True(s.CanBuild(new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: Kind(s, "belt"))).Can, s.CanBuild(new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: Kind(s, "belt"))).Why);
        s.Give(new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: Kind(s, "belt"))); s.Give(new Order(OrderKind.Build, -1, arm.X, arm.Y, arm.X, arm.Y, What: Kind(s, "arm"), Dir: 1));
        s.Step(); Assert.Equal(5, g.Pending.Count); foreach (var id in g.Pending) g.Works.Finish(id); g.Pending.Clear();
        if (power)
        {
            float x = w.Ship.X - 150, z = w.Ship.Z + 200; Place(s, "offshore_pump", x, z); var boiler = Place(s, "boiler", x + 3, z); boiler.Has[(int)Good.Coal] = 50; Place(s, "steam_engine", x + 7.25f, z);
            Call(s, "AddPole", Kind(s, "small_pole"), x + 7.25f, z + 5, 1f);
        }
        return (mine, furnace, g);
    }

    private static readonly (string, float)[] Wide = [("works.power.smallPole.supply", 400)];

    /// <summary>The chain the owner asked for: an electric mine puts ore on a belt, the belt carries it, an arm feeds it to an electric furnace, the furnace makes iron. All on power.</summary>
    [Fact]
    public void MineBeltArmFurnaceMakesIron()
    {
        using var s = NewWar(Wide); var (mine, furnace, g) = Chain(s, true); var w = War(s); var before = w.In[1, (int)Good.Iron];
        for (var i = 0; i < 20 * 60; i++) s.Step(); var made = w.In[1, (int)Good.Iron] - before;
        Assert.True(made > 0, $"no iron in a minute (mine has {mine.Has[(int)Good.IronOre]} ore, \"{mine.Why}\"; {g.Works.BeltItems} on the belt; furnace has {furnace.Has[(int)Good.IronOre]} ore, \"{furnace.Why}\")");
    }

    /// <summary>No pole: the belt stands still with the ore on it, the arm does not swing, the furnace gets nothing and makes nothing.</summary>
    [Fact]
    public void NoPowerStopsIt()
    {
        using var s = NewWar(Wide); var (_, furnace, g) = Chain(s, false, ore: 40); var w = War(s); var before = w.In[1, (int)Good.Iron];
        for (var i = 0; i < 20 * 30; i++) s.Step();
        Assert.True(g.Works.BeltItems > 0, "the mine put nothing on the belt (the check checks nothing then)");
        Assert.True(furnace.Has[(int)Good.IronOre] == 0 && w.In[1, (int)Good.Iron] == before, $"without power the furnace got {furnace.Has[(int)Good.IronOre]} ore and {w.In[1, (int)Good.Iron] - before} iron was made");
    }

    /// <summary>A war with a running yard is saved and loaded: the items on its belts, its things and its stores come back, and it goes on running.</summary>
    [Fact]
    public void SaveAndLoadKeepTheBeltItems()
    {
        using var s = NewWar(Wide); Chain(s, true, ore: 60); for (var i = 0; i < 20 * 20; i++) s.Step(); Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "yards.war");
        var a = new YardView[8]; var n = s.CopyYards(a); Assert.Equal(1, n); Assert.True(a[0].Riders > 0, "nothing rode the belt before saving (the check checks nothing then)");
        WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file); using var l = WarSave.Load(file);
        var b = new YardView[8]; Assert.Equal(1, l.CopyYards(b)); Assert.Equal(a[0].Riders, b[0].Riders); Assert.Equal(a[0].Things, b[0].Things); Assert.Equal(a[0].Lanes, b[0].Lanes);
        var riders = new Rider[256]; Assert.Equal(s.CopyRiders(0, riders), l.CopyRiders(0, riders));
        for (var i = 0; i < 100; i++) { s.Step(); l.Step(); } Assert.Equal(1, l.CopyYards(b));
    }

    /// <summary>Engineers build the ghosts of an ordered belt piece, tile by tile, by themselves (as they build any outline).</summary>
    [Fact]
    public void EngineersBuildTheGhosts()
    {
        using var s = NewWar(); var w = War(s); var at = new Vector2(w.Ship.X - 120, w.Ship.Z + 120); Call(s, "FoundYard", at); var g = w.Yards.Grids[0]!; var c = g.Map.N / 2;
        Vector2 a = Cell(s, c, c), b = Cell(s, c + 5, c); s.Give(new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: Kind(s, "belt"))); s.Step(); Assert.Equal(6, g.Pending.Count);
        Call(s, "RaiseSquad", Battle.Trade.Engineers, 4, at.X + 20, at.Y); for (var i = 0; i < 20 * 90 && g.Pending.Count > 0; i++) s.Step();
        Assert.True(g.Pending.Count == 0, $"Engineers left {g.Pending.Count} of 6 belt ghosts unbuilt in 90 s"); Assert.Equal(6, g.Works.BeltTiles);
    }

    /// <summary>Review: a belt can't be laid through something that is not on the yard's grid (here a Hive building standing in the yard; trench lines are the same).</summary>
    [Fact]
    public void BeltsDoNotGoThroughBuildingsOffTheGrid()
    {
        using var s = NewWar(); var w = War(s); var at = new Vector2(w.Ship.X - 150, w.Ship.Z + 150); Call(s, "FoundYard", at); var g = w.Yards.Grids[0]!; var c = g.Map.N / 2;
        Vector2 a = Cell(s, c - 10, c), b = Cell(s, c + 10, c); var o = new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: Kind(s, "belt"));
        Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why); var mid = Cell(s, c, c); Place(s, "psy_tower", mid.X, mid.Y);
        Assert.False(s.CanBuild(o).Can, "a belt was allowed through a building standing in the yard");
    }

    /// <summary>50,000 items on belts (about 200 rows of 32 tiles), on power: a thousand yard steps allocate nothing.</summary>
    [Fact]
    public void FiftyThousandItemsAllocateNothing()
    {
        using var s = NewWar([.. Wide, ("works.works.limits.beltTiles", 20000)]); Chain(s, true); var w = War(s); var g = w.Yards.Grids[0]!; var belt = w.Yards.Cat!.Building(Catalog.Belt); var c = g.Map.N / 2;
        const int Rows = 200, Long = 32; for (var r = 0; r < Rows; r++) for (var x = 0; x < Long; x++) g.Works.Finish(g.Works.Plan(belt, 20 + x, 20 + r * 2, 0, 0, -1, ""));
        Assert.True(c > 20 + Long + 4, "the rows run into the chain");
        var step = s.GetType().GetMethod("StepYards", Any)!.CreateDelegate<Action>(s); var me = Expression.Parameter(typeof(BattleSim)); // the war's clock goes on, without boxing a number each step
        var tick = Expression.Lambda<Action<BattleSim>>(Expression.PreIncrementAssign(Expression.Field(me, s.GetType().GetField("_tick", Any)!)), me).Compile();
        for (var t = 0; t < 400 && g.Works.BeltItems < 50000; t++)
        {
            w.Yards.World!.Begin(); for (var r = 0; r < g.Works.RunSlots; r++) if (g.Works.RunUsed(r)) g.Works.SetRunPower(r, 8);
            for (var r = 0; r < Rows; r++) { var slot = g.Works.Things[g.Map.Top[g.Map.At(20, 20 + r * 2)] - 1].Slot; g.Works.Load(slot, 0, (int)Good.IronOre); g.Works.Load(slot, 1, (int)Good.Coal); }
            g.Works.Step();
        }
        Assert.True(g.Works.BeltItems >= 50000, $"only {g.Works.BeltItems} items were laid on the belts");
        for (var i = 0; i < 60; i++) { tick(s); step(); }
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 1000; i++) { tick(s); step(); } var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(made == 0, $"1,000 yard steps with {g.Works.BeltItems} items allocated {made} bytes");
    }
}
