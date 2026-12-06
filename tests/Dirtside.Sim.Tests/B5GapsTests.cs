using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, the gaps track (docs/reports/b5-gaps.md): small does-it-work checks for what the joins left undone. Nothing about balance. Each was seen failing once.</summary>
public class B5GapsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static void Empty(WarState w) { foreach (var b in w.Buildings) for (var g = 1; g < WarState.Goods; g++) b.Has[g] = 0; }
    private static void Fill(WarState w) { for (var g = 1; g < WarState.Goods; g++) w.Ship.Has[g] = 5000; }

    /// <summary>G3 (item 9, the owner: a flashing icon while goods are short, and a hover saying why): belt ghosts laid with empty stores say what they are short of; once the goods
    /// are in the stores they don't (they wait for Engineers, not goods). A building ghost the same: Short while short, None once the goods are there even before it is paid.</summary>
    [Fact]
    public void WaitingGhostsSayWhatTheyAreShortOfOnlyWhileShort()
    {
        using var s = BattleSim.NewWar(5, Small, With(("war.start.engineers", 0), ("war.start.workers", 0))); var w = Field<WarState>(s, "_w"); w.Known.Add("logistics");
        var yard = (int)Call(s, "FoundYard", new Vector2(w.Ship.X - 90, w.Ship.Z + 90))!; var g = w.Yards.Grids[yard]!; var c = g.Map.N / 2;
        Vector2 Cell(int x, int z) { ref var y = ref w.Yards.Yards[yard]; return new(y.X - y.Half + (x + 0.5f) * Factory.Map.Tile, y.Z - y.Half + (z + 0.5f) * Factory.Map.Tile); }
        Empty(w); Vector2 a = Cell(c, c), b = Cell(c + 3, c); var o = new Order(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: WarTests.Kind(s, "belt")); Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why);
        s.Give(o); s.Step(); Assert.Equal(4, g.Unpaid.Count);
        var things = new YardThing[64]; var n = s.CopyYardThings(yard, things); Assert.Equal(4, n); Assert.All(things[..n], t => Assert.NotEqual(Good.None, t.Short));
        Fill(w); n = s.CopyYardThings(yard, things); Assert.All(things[..n], t => Assert.Equal(Good.None, t.Short));

        Empty(w); var kind = WarTests.Kind(s, "depot"); var at = new Vector2(w.Ship.X + 60, w.Ship.Z - 40); var d = new Order(OrderKind.Build, -1, at.X, at.Y, at.X + 10, at.Y, kind);
        if (!s.CanBuild(d).Can) { at = new Vector2(w.Ship.X - 60, w.Ship.Z - 40); d = d with { X = at.X, Z = at.Y, ToX = at.X + 10, ToZ = at.Y }; } Assert.True(s.CanBuild(d).Can, s.CanBuild(d).Why);
        s.Give(d); var ghost = w.Buildings.Last(x => x.Kind == kind && !x.Ruin); for (var i = 0; i < 40; i++) s.Step();
        var all = new BuildingNow[1300]; BuildingNow Now() { var m = s.CopyBuildings(all); return all[..m].First(x => x.Number == ghost.Number); }
        Assert.True(Now().Waiting); Assert.NotEqual(Good.None, Now().Short);
        Fill(w); for (var i = 0; i < 40; i++) s.Step(); Assert.True(Now().Waiting, "nobody builds it: it is still not paid"); Assert.Equal(Good.None, Now().Short);
    }

    /// <summary>The whole-war tool (src/Dirtside.Tool/WholeTool.cs) asks the gun works for the Sower by its shown name; it asked for "Gun truck", which is gone, and would throw.</summary>
    [Fact]
    public void TheWholeWarToolFindsTheSowerRecipe()
    {
        using var s = BattleSim.NewWar(5, Small, With()); Assert.Single(s.Recipes, r => r.Shown == "Sower"); Assert.DoesNotContain(s.Recipes, r => r.Shown == "Gun truck");
        Assert.Contains("r.Shown == \"Sower\"", File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside.Tool", "WholeTool.cs")));
    }

    private static string Repo() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }
}
