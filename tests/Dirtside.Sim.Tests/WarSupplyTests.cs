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

    /// <summary>v0.1.1 (A2): a supply depot stuffed with ore still takes shells, carried by hand from the works (trucks carry no ammunition).</summary>
    [Fact]
    public void AFullDepotStillTakesShells()
    {
        using var s = BattleSim.NewWar(5, Small with { Works = false }); var w = (WarState)Field(s, "_w"); var kinds = s.Data.Buildings.ToList(); var shells = Array.FindIndex(s.Data.Recipes, r => r.Makes == Good.Shells && r.Raises is null);
        var works = (Structure)Call(s, "Place", kinds.FindIndex(k => k.Name == "ammo_works"), w.Ship.X - 90, w.Ship.Z + 60, 0f, 1f)!; works.Recipe = shells; works.Has[(int)Good.Shells] = 6;
        var depot = (Structure)Call(s, "Place", kinds.FindIndex(k => k.Name == "depot"), w.Ship.X - 110, w.Ship.Z + 110, 0f, 1f)!; depot.Has[(int)Good.Iron] = 400; depot.Has[(int)Good.Shells] = 0; w.Ship.Has[(int)Good.Shells] = 0;
        for (var i = 0; i < 20 * 120 && depot.Has[(int)Good.Shells] == 0; i++) s.Step(); Assert.True(depot.Has[(int)Good.Shells] > 0, $"no shells came to a supply depot full of ore ('{works.Why}', {depot.Coming[(int)Good.Shells]} coming)");
    }
}
