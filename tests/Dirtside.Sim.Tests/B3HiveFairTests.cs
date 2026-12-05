using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, item 4: the Hive plays fair (track hive-fair). Small checks that the rules hold and nothing breaks; how it plays is the owner's to see.</summary>
public class B3HiveFairTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 5, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);

    /// <summary>On Expert (delay 0) a decision's order lands at once; at 2.5 s it lands 50 ticks later, not one tick sooner.</summary>
    [Fact]
    public void ADecisionWaitsItsDelay()
    {
        int Lands(float delay)
        {
            using var s = BattleSim.NewWar(5, Small, With(("hive.hive.delay", delay))); s.Step(); var h = ((Household[])Field(s, "_houses"))[0]; Assert.True(h.Able > 0);
            float x = h.X + 150, z = h.Z + 90; Call(s, "Decide", [h, new Order(OrderKind.Attack, 0, x, z)]);
            for (var n = 0; n <= 200; n++) { if (h.Plan == Plan.Attack && MathF.Abs(h.GoX - x) < 1 && MathF.Abs(h.GoZ - z) < 1) return n; s.Step(); } return -1;
        }
        Assert.Equal(0, Lands(0)); Assert.Equal(50, Lands(2.5f));
    }

    /// <summary>The hand limit: thirty orders decided at once, and in no five seconds do more than 22 land; all of them land in the end.</summary>
    [Fact]
    public void NoMoreThan22OrdersIn5Seconds()
    {
        var seat = new Seat { Delay = 0, Hand = 22, Per = 5 }; for (var g = 0; g < 30; g++) Assert.True(seat.Decide(g, new Order(OrderKind.Move, 0, g, g), 0));
        var landed = new List<int>(); for (var t = 0; t < 400; t++) while (seat.Next(t, out _)) landed.Add(t);
        Assert.Equal(30, landed.Count); for (var k = 0; k < landed.Count; k++) Assert.True(landed.Count(t => t >= landed[k] && t < landed[k] + 5 * ISimView.TicksPerSecond) <= 22, $"more than 22 orders from tick {landed[k]}");
    }

    /// <summary>A rich field the Hive has never been near is never chosen for a new place; once it knows of it, it is.</summary>
    [Fact]
    public void AnUnfoundFieldIsNeverChosen()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 600), With(("hive.hive.grace", 0))); s.Step(); s.Building(s.War.Theirs, out var hive);
        var patches = (Patch[])Field(Field(Field(s, "_w"), "Planet"), "Patches"); var rich = patches[0]; rich.X = hive.X; rich.Z = Math.Clamp(hive.Z + 1100, -1300, 1300); rich.Left = rich.Full = 10_000_000;
        int Chosen() { var args = new object?[] { 0 }; return (int)Call(s, "ChooseField", args)!; }
        rich.FoundBugs = false; Assert.NotEqual(0, Chosen());
        rich.FoundBugs = true; Assert.Equal(0, Chosen());
    }

    /// <summary>A burrow the Hive digs at a new place starts at built 0 and rises by itself over its own minute.</summary>
    [Fact]
    public void ANewBurrowStartsAtNothing()
    {
        using var s = BattleSim.NewWar(5, Small); s.Step(); s.Building(s.War.Theirs, out var hive); var args = new object?[] { hive.X + 300, hive.Z - 200, 0f, null };
        Assert.True((int)Call(s, "DigDen", args)! > 0); var den = (Structure)args[3]!; Assert.Equal(0f, den.Built); Assert.False(den.Stands);
        for (var i = 0; i < 20 * 62; i++) s.Step(); Assert.True(den.Stands, $"built {den.Built}");
    }
}
