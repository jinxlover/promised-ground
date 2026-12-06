using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Factory;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 8 (track belt-bugs): what blasts and bugs do to the factory. Does-it-break checks only; how it plays is the owner's to see.
/// Each was seen failing once (docs/reports/b4-belt-bugs.md).</summary>
public class B4BeltBugsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w");
    private static Vector2 Cell(BattleSim s, int x, int z) { ref var y = ref War(s).Yards.Yards[0]; return new(y.X - y.Half + (x + 0.5f) * Factory.Map.Tile, y.Z - y.Half + (z + 0.5f) * Factory.Map.Tile); }

    /// <summary>A war with a yard beside the ship and in it one built belt of eight tiles running east (no power, so what rides on it stays), each tile loaded with iron ore.</summary>
    private static (BattleSim S, YardGrid G, int C) Belt(params (string, float)[] changed)
    {
        var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 50, Works: false), With(changed)); var w = War(s);
        foreach (var r in new[] { "logistics" }) w.Known.Add(r); w.Ship.Has[(int)Good.Iron] += 500; w.Ship.Has[(int)Good.Copper] += 200;
        var at = new Vector2(w.Ship.X - 100, w.Ship.Z + 100); Assert.Equal(0, (int)Call(s, "FoundYard", at)!); /* Build 5: inside the ship's influence (200 m) */ var g = w.Yards.Grids[0]!; var c = g.Map.N / 2;
        Vector2 a = Cell(s, c, c), b = Cell(s, c + 7, c); var o = new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: Kind(s, "belt")); Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why);
        s.Give(o); s.Step(); Assert.Equal(8, g.Pending.Count); foreach (var id in g.Pending) g.Works.Finish(id); g.Pending.Clear(); s.Step(); // the run is made
        for (var x = 0; x < 8; x++) { var slot = g.Works.Things[g.Map.Top[g.Map.At(c + x, c)] - 1].Slot; g.Works.Load(slot, 0, (int)Good.IronOre); g.Works.Load(slot, 1, (int)Good.IronOre); }
        Assert.True(g.Works.BeltItems >= 12, $"only {g.Works.BeltItems} items were laid on the belt (the check checks nothing then)"); return (s, g, c);
    }

    /// <summary>A blast on a belt breaks the tiles near it: they stand no more, their ghosts wait for Engineers, what rode on them fell and lies in the wrecks. Mended, the wrecks go and what
    /// fell is picked up and goes back to the ship.</summary>
    [Fact]
    public void ABlastBreaksTilesAndDropsItems()
    {
        var (s, g, c) = Belt(); using var _ = s; var w = War(s); var before = g.Works.BeltItems; var mid = Cell(s, c + 4, c);
        Call(s, "Blast", mid.X, mid.Y, 0.5f, 99, 0, -1, 0f, 5f); // 5 kg: torn to pieces within about 4 m
        s.Step(); // the belt's runs are made again round the broken tiles
        var live = 0; for (var x = 0; x < 8; x++) if (g.Works.Things[g.Map.Top[g.Map.At(c + x, c)] - 1].Live) live++;
        var fell = 0; for (var k = 0; k < YardBook.Wrecks; k++) if (w.Yards.WreckUsed[k]) for (var q = 0; q < WarState.Goods; q++) fell += w.Yards.WreckFell[k * WarState.Goods + q];
        Assert.True(live < 8 && w.Yards.WreckCount > 0 && g.Pending.Count == 8 - live, $"the blast broke {8 - live} of 8 tiles, {w.Yards.WreckCount} wrecks, {g.Pending.Count} ghosts");
        Assert.True(fell > 0 && g.Works.BeltItems == before - fell, $"{fell} items fell, the belt went from {before} to {g.Works.BeltItems}");
        var ore = w.Ship.Has[(int)Good.IronOre]; foreach (var id in g.Pending) g.Works.Finish(id); g.Pending.Clear(); Call(s, "TendWrecks");
        Assert.True(w.Yards.WreckCount == 0 && w.Ship.Has[(int)Good.IronOre] == ore + fell, $"mended: {w.Yards.WreckCount} wrecks left, the ship got {w.Ship.Has[(int)Good.IronOre] - ore} of {fell} ore");
        for (var i = 0; i < 40; i++) s.Step(); // and the war goes on
    }

    /// <summary>Review: taking up a blast's wreck pays back as for a belt that stood (builders.takenDown), never the full price of a fresh ghost: breaking your own belts makes no iron.</summary>
    [Fact]
    public void ATakenUpWreckPaysBackAsOneThatStood()
    {
        var (s, g, c) = Belt(); using var _ = s; var w = War(s); var mid = Cell(s, c + 4, c);
        Call(s, "Blast", mid.X, mid.Y, 0.5f, 99, 0, -1, 0f, 5f); s.Step(); Assert.True(g.Pending.Count > 0, "the blast broke nothing (the check checks nothing then)");
        var iron = w.Ship.Has[(int)Good.Iron]; var take = Cell(s, c + 4, c); Assert.False(g.Works.Things[g.Map.Top[g.Map.At(c + 4, c)] - 1].Live, "the tile under the blast still stands");
        s.Give(new Order(OrderKind.Remove, -1, take.X, take.Y, take.X, take.Y, What: BattleSim.TakeUpGrid)); s.Step();
        var per = s.Data.Buildings[Kind(s, "belt")].Cost[Good.Iron]; var back = (int)(per * s.Data.Builders.TakenDown);
        Assert.True(w.Ship.Has[(int)Good.Iron] - iron == back, $"the wreck paid back {w.Ship.Has[(int)Good.Iron] - iron} iron; one that stood pays back {back} (a fresh ghost {per})");
    }

    /// <summary>A Porter sent to a loaded belt walks there, lifts what rides on it into its load and the belt has that much less.</summary>
    [Fact]
    public void APorterOnABeltLiftsAnItem()
    {
        var (s, g, c) = Belt(("hive.hive.grace", 0)); using var _ = s; var b = (Body[])Field(s, "_b"); var task = (Dirtside.Sim.Battle.Task[])Field(s, "_task");
        var p = Array.FindIndex(b, x => x.Side == Side.Bugs && x.Role == Role.Porter && x.Able); Assert.True(p >= 0, "no Porter in the war (the check checks nothing then)");
        var spot = Cell(s, c + 4, c); var before = g.Works.BeltItems; b[p].X = spot.X + 3; b[p].Z = spot.Y; b[p].Load = 0; b[p].Many = 0; b[p].Wait = 0;
        task[p] = new Dirtside.Sim.Battle.Task { Duty = Duty.Fetch, Other = (int)typeof(BattleSim).GetField("BeltRaid", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!, X = spot.X, Z = spot.Y, Node = -1 };
        for (var i = 0; i < 20 * 15 && b[p].Load == 0; i++) s.Step();
        Assert.True(b[p].Load == (int)Good.IronOre && b[p].Many > 0, $"the Porter lifted nothing (load {b[p].Load} x {b[p].Many}, task {task[p].Duty} {task[p].Other}, at {b[p].X:F1},{b[p].Z:F1}, act {b[p].Act})");
        Assert.Equal(before - b[p].Many, g.Works.BeltItems);
    }

    /// <summary>The Hive sends Porters to a loaded belt by itself once the calm is over (at most works.bugs.porters to one belt), and a blast's wreck draws a carrier.</summary>
    [Fact]
    public void BugsAreSentToBeltsAndWrecks()
    {
        var (s, g, c) = Belt(("hive.hive.grace", 0), ("works.works.bugs.reach", 100000)); using var _ = s; var task = (Dirtside.Sim.Battle.Task[])Field(s, "_task"); var w = War(s);
        var raid = (int)typeof(BattleSim).GetField("BeltRaid", BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;
        int belt = 0, wreck = 0; void Count() { belt = wreck = 0; foreach (var t in task) { if (t.Duty != Duty.Fetch) continue; if (t.Other == raid) belt++; else if (t.Other <= -2) wreck++; } }
        for (var i = 0; i < 20 * 12 && belt == 0; i++) { s.Step(); Count(); }
        Assert.True(belt is > 0 and <= 2, $"{belt} Porters were sent to the belt (spots {Field(s, "_raidN")}, items {g.Works.BeltItems})");
        var mid = Cell(s, c + 7, c); Call(s, "Blast", mid.X, mid.Y, 0.5f, 99, 0, -1, 0f, 1f); Assert.True(w.Yards.WreckCount > 0, "the blast left no wreck (the check checks nothing then)");
        for (var i = 0; i < 20 * 12 && wreck == 0; i++) { s.Step(); Count(); }
        Assert.True(wreck > 0, $"no bug was sent to the {w.Yards.WreckCount} wrecks");
    }
}
