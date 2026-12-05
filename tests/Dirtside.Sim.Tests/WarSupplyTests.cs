using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Supply: stores, trucks, lines. The long proofs on the whole planet are `Dirtside.Tool supply --chain | --far | --hash`.</summary>
public class WarSupplyTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 2, Bugs: 300);
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);

    /// <summary>A depot stuffed with ore still takes shells, says that ore fills it, and the ore is carried away.</summary>
    [Fact]
    public void AFullDepotStillTakesShells()
    {
        using var s = BattleSim.NewWar(5, Small); var depot = s.BuildingKinds.First(k => k.Name == "depot").Number; var into = new BuildingNow[256]; var n = s.CopyBuildings(into); var d = into[..n].First(b => b.Kind == depot).Number;
        var it = Call(s, "Find", d)!; var has = (int[])Field(it, "Has"); has[(int)Good.Iron] = 400; has[(int)Good.Shells] = 0; has[(int)Good.Rounds] = 0;
        for (var i = 0; i < 40; i++) s.Step(); s.Building(d, out var now); Assert.Equal("Ore fills this depot", now.Why);
        var coming = ((int[])Field(it, "Coming"))[(int)Good.Shells]; Assert.True(coming > 0 && has[(int)Good.Iron] == 400, $"while the ore is still there, no shells are sent ({coming} coming)");
        for (var i = 0; i < 20 * 90 && has[(int)Good.Shells] == 0; i++) s.Step(); Assert.True(has[(int)Good.Shells] > 0, "no shells came to a depot full of ore");
        for (var i = 0; i < 20 * 60 && has[(int)Good.Iron] >= 400; i++) s.Step(); Assert.True(has[(int)Good.Iron] < 400, "the ore stays");
    }
}
