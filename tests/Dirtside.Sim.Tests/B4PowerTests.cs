using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 8 (track power): the war's power net. Does-it-break checks only; how it plays is the owner's to see. Each was seen failing once (docs/reports/b4-power.md).</summary>
public class B4PowerTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static Structure Place(BattleSim s, string kind, float x, float z) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, 1f)!;
    private static int Pole(BattleSim s, float x, float z) => (int)Call(s, "AddPole", Kind(s, "small_pole"), x, z, 1f)!;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside power tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    /// <summary>A pump, a boiler with coal and a steam engine side by side (one steam net), a small pole beside the engine, and a short sonic fence (two posts) in the pole's square.
    /// The fence's posts ask for kw each; the engine gives 900 kW.</summary>
    private static (BattleSim S, Structure Fence) Plant(float postKw)
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200), With(("war.fence.kw", postKw))); var w = War(s); float x = w.Ship.X - 150, z = w.Ship.Z + 150;
        Place(s, "offshore_pump", x, z); var boiler = Place(s, "boiler", x + 3, z); boiler.Has[(int)Good.Coal] = 40; Place(s, "steam_engine", x + 7.25f, z);
        Pole(s, x + 7.25f, z + 5); var fence = Place(s, "sonic_fence", x + 7.25f, z + 6); fence.Long = 2;
        return (s, fence);
    }

    /// <summary>Twice the demand of what the engines give: everything on the grid runs at half (Factorio's brownout).</summary>
    [Fact]
    public void AGridWithTwiceTheDemandRunsAtHalf()
    {
        var (s, fence) = Plant(900); using var _ = s; for (var i = 0; i < 40; i++) s.Step();
        var grids = new PowerView[8]; var n = s.CopyGrids(grids); Assert.Equal(1, n);
        Assert.True(MathF.Abs(grids[0].SupplyKw - 900) < 1 && MathF.Abs(grids[0].DemandKw - 1800) < 1, $"the grid gives {grids[0].SupplyKw} kW and is asked {grids[0].DemandKw} kW (expected 900 of 1800)");
        var share = (float)Call(s, "PowerShare", fence)!; Assert.True(MathF.Abs(share - 0.5f) < 0.01f, $"the fence runs at {share:0.00}, not half");
    }

    /// <summary>Three poles in a row are one grid; taking down the middle one (the player's order) leaves two.</summary>
    [Fact]
    public void CuttingAPoleSplitsTheGrid()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200)); var w = War(s); float x = w.Ship.X - 150, z = w.Ship.Z + 150;
        for (var k = 0; k < 3; k++) Pole(s, x + k * 10, z); for (var i = 0; i < 20; i++) s.Step(); var grids = new PowerView[8]; Assert.Equal(1, s.CopyGrids(grids)); Assert.Equal(3, grids[0].Poles);
        s.Give(new Order(OrderKind.Remove, -1, x + 10.5f, z, What: BattleSim.TakeDownPole)); for (var i = 0; i < 20; i++) s.Step();
        Assert.Equal(2, s.CopyGrids(grids)); var poles = new PowerPoleView[8]; Assert.Equal(2, s.CopyPoles(poles)); Assert.NotEqual(poles[0].Grid, poles[1].Grid);
    }

    /// <summary>An offshore pump on dry ground is refused, and says why.</summary>
    [Fact]
    public void APumpOffTheShoreIsRefused()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200)); var w = War(s); w.Known.Add("steam_power"); float x = w.Ship.X - 100, z = w.Ship.Z + 100;
        Assert.False((bool)Call(s, "Wet", x, z)!, "the test's place is water"); var g = s.CanBuild(new Order(OrderKind.Build, -1, x, z, x, z + 10, What: Kind(s, "offshore_pump")));
        Assert.False(g.Can, "an offshore pump was allowed on dry ground"); Assert.Contains("water's edge", g.Why);
    }

    /// <summary>Review: a boiler may be put down beside a standing steam engine (the player's order, not placed by hand) and the two then join by touching.</summary>
    [Fact]
    public void ABoilerBesideAnEngineCanBePutDownAndJoins()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200)); var w = War(s); w.Known.Add("steam_power"); float x = w.Ship.X - 150, z = w.Ship.Z + 150;
        var engine = Place(s, "steam_engine", x, z); var at = x + 2.25f + 1.5f + 2.5f; var g = s.CanBuild(new Order(OrderKind.Build, -1, at, z, at, z + 10, What: Kind(s, "boiler")));
        Assert.True(g.Can, $"a boiler 2.5 m beside an engine was refused: {g.Why}"); var boiler = Place(s, "boiler", at, z);
        Assert.True((bool)Call(s, "Touch", engine, boiler)!, "a boiler put down beside an engine does not join it");
    }

    /// <summary>Once the net has settled, its half-second step allocates nothing.</summary>
    [Fact]
    public void ThePowerStepAllocatesNothingOnceSettled()
    {
        var (s, _) = Plant(300); using var _s = s; for (var i = 0; i < 40; i++) s.Step(); var step = s.GetType().GetMethod("StepPower", Any)!.CreateDelegate<Action>(s); step(); step();
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 200; i++) step(); var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(made == 0, $"200 power steps allocated {made} bytes");
    }

    /// <summary>A war with a net is saved and loaded: the poles, wires, grid and the boiler's coal come back, and it goes on running.</summary>
    [Fact]
    public void ANetIsSavedAndLoaded()
    {
        var (s, _) = Plant(300); using var _s = s; for (var i = 0; i < 40; i++) s.Step(); Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "power.war");
        WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file); using var l = WarSave.Load(file);
        var a = new PowerView[8]; var b = new PowerView[8]; Assert.Equal(s.CopyGrids(a), l.CopyGrids(b)); Assert.Equal(a[0].SupplyKw, b[0].SupplyKw); Assert.Equal(s.CopyPoles(new PowerPoleView[8]), l.CopyPoles(new PowerPoleView[8]));
        for (var i = 0; i < 40; i++) { s.Step(); l.Step(); } Assert.Equal(1, l.CopyGrids(b)); Assert.True(b[0].SupplyKw > 0, "the loaded war's engine gives nothing");
    }
}
