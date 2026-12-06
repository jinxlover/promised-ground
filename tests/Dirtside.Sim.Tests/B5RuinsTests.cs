using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, buildings-wire (owner answer 7, Z5-critic C11): a building's ruin fades over war.json ruins.fade, then is gone from the picture and its place is free.
/// Does it work and not break; nothing about balance. Seen failing once (docs/reports/b5-buildings-wire.md).</summary>
public class B5RuinsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Stock: 4, Works: false);
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);

    [Fact]
    public void ARuinFadesThenItsPlaceIsFree()
    {
        var data = BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.ruins.fade"] = 2 });
        using var s = BattleSim.NewWar(9, Small, data); var w = Field<WarState>(s, "_w");
        var depot = (Structure)Call(s, "Place", WarTests.Kind(s, "depot"), w.Ship.X + 120, w.Ship.Z, 0f, 1f)!; s.Step();
        Call(s, "Wreck", depot, false); Assert.True(depot.Ruin); Assert.True(depot.RuinAt >= 0, "no time of fall");
        float Age() { foreach (var p in s.Places) if (p.Id == depot.Number) return p.RuinAge; return -1; }
        s.Step(); var a0 = Age(); Assert.InRange(a0, 0, 0.2f); for (var i = 0; i < 20; i++) s.Step(); var a1 = Age(); Assert.True(a1 > a0 && a1 < 1, $"age {a0} then {a1}");
        Assert.Equal(0, s.Places.ToArray().First(p => p.Id == w.Ship.Number).RuinAge);
        for (var i = 0; i < 30; i++) s.Step(); Assert.Equal(-1, Age()); // faded: gone from the picture
        var slot = depot.Slot; var next = (Structure)Call(s, "Place", WarTests.Kind(s, "farm"), w.Ship.X - 120, w.Ship.Z, 0f, 0f)!; Assert.Equal(slot, next.Slot); Assert.NotEqual(depot.Number, next.Number);
        for (var i = 0; i < 20; i++) s.Step(); Assert.Contains(s.Places.ToArray(), p => p.Id == next.Number);
        // Taken down (quietly, as Deconstruct does) is not a ruin to see: gone at once.
        var shed = (Structure)Call(s, "Place", WarTests.Kind(s, "depot"), w.Ship.X, w.Ship.Z + 120, 0f, 1f)!; s.Step(); Assert.Contains(s.Places.ToArray(), p => p.Id == shed.Number);
        Call(s, "Wreck", shed, true); s.Step(); Assert.DoesNotContain(s.Places.ToArray(), p => p.Id == shed.Number);
    }
}
