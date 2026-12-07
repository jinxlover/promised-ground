using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1 contracts (C0), crash and break checks only: the new enum members stand at the ends of their lists, and RoundsNear counts what lies in an ammo crate.
/// Each check was seen failing once on purpose (docs/reports/v011-contracts.md).</summary>
public class V011ContractsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);

    /// <summary>New members are at the end, so the older numbers stay what they were.</summary>
    [Fact]
    public void The_new_members_end_their_lists()
    {
        Assert.Equal(Good.Steel, Enum.GetValues<Good>().Max()); Assert.Equal(12, WarState.Goods); Assert.Equal(WarState.Goods, Enum.GetValues<Good>().Length);
        Assert.Equal(Purpose.AdvancedFurnace, Enum.GetValues<Purpose>().Max()); Assert.Equal(Purpose.AdvancedFurnace - 1, Purpose.Crate);
        Assert.Equal(Role.Mason, Enum.GetValues<Role>().Max()); Assert.Equal(HiveMind.Scouting + 1, (int)HiveMind.Watching);
        Assert.Equal(-1, new Order(OrderKind.Move, 0).Man); Assert.Equal(30, new Cost(0, 0, 0, 0, Steel: 30)[Good.Steel]);
    }

    /// <summary>A crate of ours with rounds in it is counted near it and not far from it; the data reads (crate, advanced furnace, steel on the Construction Vehicle).</summary>
    [Fact]
    public void RoundsNear_counts_a_crate()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Works: false)); s.Step();
        Assert.True(Kind(s, "crate") >= 0 && Kind(s, "advanced_furnace") >= 0, "war.json has the crate and the advanced furnace");
        Assert.Equal(30, s.Data.Makes.First(m => m.Name == "plough").Cost[Good.Steel]); Assert.NotNull(s.Data.Works.AdvancedFurnace); Assert.NotNull(s.Data.Hive.Opening);
        var w = (WarState)s.GetType().GetField("_w", Any)!.GetValue(s)!; float x = w.Ship.X + 900, z = w.Ship.Z + 900;
        var before = s.RoundsNear(x, z, 30); var crate = (Structure)Call(s, "Place", Kind(s, "crate"), x, z, 0f, 1f)!; crate.Has[(int)Good.Cartridges] = 7;
        Assert.Equal(before + 7, s.RoundsNear(x, z, 30)); Assert.Equal(0, s.RoundsNear(x + 400, z, 30));
        for (var i = 0; i < 20; i++) s.Step(); // a crate standing in the war breaks nothing
    }
}
