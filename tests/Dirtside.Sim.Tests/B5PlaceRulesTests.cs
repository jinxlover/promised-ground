using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, place-rules (items 19, 9, 11): the base's influence, waiting ghosts, smart Deconstruct. Does it work and not break; nothing about balance.
/// Each was seen failing once (docs/reports/b5-place-rules.md).</summary>
public class B5PlaceRulesTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Structure Put(BattleSim s, string kind, Vector2 at, float built) => (Structure)Call(s, "Place", WarTests.Kind(s, kind), at.X, at.Y, 0f, built)!;

    /// <summary>Open, flat ground this far from the ship along a bearing (or the nearest such bearing), with nothing on it.</summary>
    private static Vector2 Open(BattleSim s, float from, out Vector2 way)
    {
        var g = Field<Footing>(s, "_g"); var ship = War(s).Ship;
        bool Clear(Vector2 p) { for (var x = -14; x <= 14; x += 2) for (var z = -14; z <= 14; z += 2) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        for (var k = 0; k < 48; k++) { var d = new Vector2(MathF.Cos(k * MathF.Tau / 48), MathF.Sin(k * MathF.Tau / 48)); var p = new Vector2(ship.X, ship.Z) + d * from; if (Clear(p) && Clear(new Vector2(ship.X, ship.Z) + d * (from + 65))) { way = d; return p; } }
        throw new InvalidOperationException("no open ground");
    }

    /// <summary>Item 19: a supply depot finished 185 m out is an edge building and widens the rim on that side (not the other); a building outside is refused with the owner's sentence
    /// and a trench there is allowed; finding the influence makes nothing. Ruining the depot shrinks it again, and the ruin fading changes nothing more.</summary>
    [Fact]
    public void ASupplyDepotAtTheRimWidensThatSide()
    {
        using var s = BattleSim.NewWar(9, Small, With()); var w = War(s); var ship = new Vector2(w.Ship.X, w.Ship.Z);
        var at = Open(s, 185, out var way); var probe = ship + way * 250; var back = ship - way * 250;
        Assert.True(s.InInfluence(ship.X + way.X * 150, ship.Y + way.Y * 150)); Assert.False(s.InInfluence(probe.X, probe.Y), "250 m out was inside before the depot");
        var mine = new Order(OrderKind.Build, -1, probe.X, probe.Y, probe.X + 10, probe.Y, WarTests.Kind(s, "depot")); var no = s.CanBuild(mine);
        Assert.False(no.Can); Assert.True(no.Outside); Assert.Equal("This area is outside your influence, build more buildings nearby to expand influence", no.Why);
        var trench = new Order(OrderKind.Build, -1, probe.X - 6, probe.Y, probe.X + 6, probe.Y, WarTests.Kind(s, "trench_line")); Assert.False(s.CanBuild(trench).Outside, s.CanBuild(trench).Why);
        var v0 = s.InfluenceVersion; var depot = Put(s, "depot", at, 1f); Assert.True(depot.Edge, "a depot at the rim is no edge building"); Assert.True(s.InfluenceVersion > v0);
        Assert.True(s.InInfluence(probe.X, probe.Y), "the depot did not widen that side"); Assert.False(s.InInfluence(back.X, back.Y), "the other side grew as much");
        Assert.True(s.CanBuild(mine).Can || !s.CanBuild(mine).Outside, s.CanBuild(mine).Why);
        for (var i = 0; i < 1000; i++) s.InInfluence(probe.X, probe.Y); var bytes = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 10000; i++) s.InInfluence(probe.X + i % 7, probe.Y);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
        Call(s, "Wreck", depot, false); var v1 = s.InfluenceVersion; Assert.True(v1 > v0 + 1, "a ruin did not move the influence"); Assert.False(s.InInfluence(probe.X, probe.Y), "the ruin still gives influence");
        depot.RuinAt = 0; for (var i = 0; i < 20 * 5; i++) s.Step(); Assert.Equal(v1, s.InfluenceVersion); Assert.False(s.InInfluence(probe.X, probe.Y));
        Assert.False(s.InInfluence(float.NaN, 0)); Assert.True(float.IsFinite(s.InfluenceEdge(1)));
    }

    /// <summary>Join W3: a building refused for standing on another names that one (BuildGuess.Blocker), so ghosts can outline it in red.</summary>
    [Fact]
    public void ARefusalNamesTheBuildingInTheWay()
    {
        using var s = BattleSim.NewWar(9, Small, With()); var at = Open(s, 60, out _); var depot = Put(s, "depot", at, 1f);
        var g = s.CanBuild(new Order(OrderKind.Build, -1, at.X + 1, at.Y, at.X + 11, at.Y, WarTests.Kind(s, "depot")));
        Assert.False(g.Can); Assert.True(depot.Number == g.Blocker, g.Why);
    }

    /// <summary>Item 9: a building ordered with nothing in store waits, unpaid, short of iron, and no team goes to it; iron arrives, builders start, and only then is it paid, once.
    /// A waiting ghost given up gives nothing back.</summary>
    [Fact]
    public void AWaitingGhostIsPaidOnlyWhenGoodsArriveAndBuildersStart()
    {
        using var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 1), ("war.start.workers", 0))); var w = War(s); var iron = (int)Good.Iron; w.Ship.Has[iron] = 0;
        var at = Open(s, 70, out _); var kind = WarTests.Kind(s, "depot"); var price = s.Data.Buildings[kind].Cost[Good.Iron]; Assert.True(price > 0);
        var o = new Order(OrderKind.Build, -1, at.X, at.Y, at.X + 10, at.Y, kind); Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why); s.Give(o);
        var ghost = w.Buildings.Last(b => b.Kind == kind && !b.Ruin); Assert.True(ghost.Waiting); Assert.Equal(0, w.Ship.Has[iron]);
        for (var i = 0; i < 20 * 40; i++) s.Step(); Assert.Equal(0f, ghost.Built); Assert.True(ghost.Waiting); Assert.Equal(Good.Iron, ghost.Short); Assert.Equal("Waiting for iron", ghost.Why);
        w.Ship.Has[iron] = 100; for (var i = 0; i < 40; i++) s.Step(); Assert.Equal(0f, ghost.Built); Assert.Equal(100, w.Ship.Has[iron]); // goods are there, but the Engineers are still on their way: not paid yet
        for (var i = 0; i < 20 * 120 && ghost.Built <= 0; i++) s.Step(); Assert.True(ghost.Built > 0, $"never built ({ghost.Why})"); Assert.False(ghost.Waiting); Assert.Equal(100 - price, w.Ship.Has[iron]);
        for (var i = 0; i < 20 * 5; i++) s.Step(); Assert.Equal(100 - price, w.Ship.Has[iron]);
        w.Ship.Has[iron] = 0; s.Give(o with { X = at.X + 30, ToX = at.X + 40 }); var second = w.Buildings.Last(b => b.Kind == kind && !b.Ruin); Assert.True(second.Waiting && second != ghost);
        s.Give(new Order(OrderKind.Deconstruct, second.Number)); s.Step(); Assert.True(second.Ruin); Assert.Equal(0, w.Ship.Has[iron]);
    }

    /// <summary>Item 11: a drag that starts on a belt marks only the belts in the square (not the pole in it); from empty ground it marks the pole too; started on a marked belt it takes
    /// the marks off. Workers then take marked belts up, and a little of their price comes back.</summary>
    [Fact]
    public void ADragStartingOnABeltMarksOnlyBelts()
    {
        using var s = BattleSim.NewWar(5, Small, With(("war.start.workers", 6))); var w = War(s); w.Known.Add("logistics"); w.Ship.Has[(int)Good.Iron] += 500; w.Ship.Has[(int)Good.Copper] += 200;
        var yard = (int)Call(s, "FoundYard", new Vector2(w.Ship.X - 90, w.Ship.Z + 90))!; var g = w.Yards.Grids[yard]!; var c = g.Map.N / 2;
        Vector2 Cell(int x, int z) { ref var y = ref w.Yards.Yards[yard]; return new(y.X - y.Half + (x + 0.5f) * Factory.Map.Tile, y.Z - y.Half + (z + 0.5f) * Factory.Map.Tile); }
        Vector2 a = Cell(c, c), b = Cell(c + 7, c); var o = new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: WarTests.Kind(s, "belt")); Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why);
        s.Give(o); s.Step(); Assert.Equal(8, g.Pending.Count); foreach (var id in g.Pending) g.Works.Finish(id); g.Pending.Clear(); g.Unpaid.Clear(); s.Step();
        var pole = Cell(c + 3, c + 3); var p = (int)Call(s, "AddPole", WarTests.Kind(s, "small_pole"), pole.X, pole.Y, 1f)!; var doomed = Field<bool[]>(s, "_poleDoomed");
        var far = Cell(c + 9, c + 5);
        var guess = s.GuessDeconstruct(a.X, a.Y, far.X, far.Y, new Vector2[64]); Assert.Equal(8, guess.Count); Assert.Equal("belts", guess.What);
        s.Give(new Order(OrderKind.Deconstruct, -1, a.X, a.Y, far.X, far.Y)); s.Step(); Assert.Equal(8, g.Doomed.Count); Assert.False(doomed[p], "a drag from a belt marked a pole");
        s.Give(new Order(OrderKind.Deconstruct, -1, a.X, a.Y, a.X, a.Y)); s.Step(); Assert.Equal(7, g.Doomed.Count); // started on a marked belt: a click takes its mark off
        var empty = Cell(c + 5, c + 6); s.Give(new Order(OrderKind.Deconstruct, -1, empty.X, empty.Y, a.X, a.Y - 0.5f)); s.Step(); Assert.True(doomed[p], "from empty ground the pole was not marked");
        float Back() => w.Ship.Has[(int)Good.Iron] + Field<float[]>(s, "_owed")[(int)Good.Iron]; var iron = Back(); var left = g.Doomed.Count; // a belt's share is less than a whole iron: it waits in _owed
        for (var i = 0; i < 20 * 150 && g.Doomed.Count > left - 2; i++) s.Step(); Assert.True(g.Doomed.Count <= left - 2, $"workers took up {left - g.Doomed.Count} marked belts");
        Assert.True(Back() > iron, $"nothing came back: {iron} to {Back()}");
        Assert.True(s.CopyDoomed(new Vector3[64]) > 0);
    }

    /// <summary>Item 11: a trench of the AI commander's that is deconstructed is left for good (its line never laid again); one never dug is given up at once and left too.</summary>
    [Fact]
    public void ADeconstructedCommanderTrenchIsNotRedone()
    {
        using var s = BattleSim.NewWar(9, Small, With()); var w = War(s); var a = w.Aide; var at = Open(s, 120, out _);
        var dug = Put(s, "trench_line", at, 0f); dug.Long = 12; Call(s, "Finish", dug);
        var plan = Put(s, "trench_line", at + new Vector2(0, 30), 0f); plan.Long = 12;
        a.LineN = 2; for (var i = 0; i < 2; i++) { var m = i == 0 ? at : at + new Vector2(0, 30); a.AX[i] = m.X - 6; a.BX[i] = m.X + 6; a.AZ[i] = a.BZ[i] = m.Y; }
        a.Building[0] = dug.Number; a.State[0] = (byte)AideLine.Dug; a.Building[1] = -1; a.State[1] = (byte)AideLine.Planned;
        s.Give(new Order(OrderKind.Deconstruct, -1, at.X, at.Y, at.X, at.Y)); s.Step(); Assert.True(dug.Doomed); Assert.Equal((byte)AideLine.Left, a.State[0]);
        s.Give(new Order(OrderKind.Deconstruct, plan.Number)); s.Step(); Assert.True(plan.Ruin); Assert.Equal((byte)AideLine.Left, a.State[1]);
        for (var i = 0; i < 20 * 5; i++) s.Step(); Assert.Equal((byte)AideLine.Left, a.State[0]); Assert.Equal((byte)AideLine.Left, a.State[1]);
    }
}
