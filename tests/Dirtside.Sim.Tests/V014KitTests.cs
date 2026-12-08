using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.4 (note 5, the owner: "The starter copper mine was outside my area of influence"): every starter-kit building stands whole inside the influence of what stood before
/// it (as a player's own would), and the kit has a copper mine on the small copper field near the ship. Many seeds, quick.</summary>
public class V014KitTests
{
    private static T F<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    /// <summary>The kit of one war, checked; the words say what is wrong, or null.</summary>
    internal static string? Wrong(BattleSim s, string where)
    {
        var w = F<WarState>(s, "_w"); var d = F<BattleData>(s, "_d"); var f = d.Influence; var ship = w.Ship; var all = w.Buildings;
        foreach (var good in (Good[])[Good.Coal, Good.Iron, Good.Copper])
            if (!all.Any(b => d.Buildings[b.Kind].Name == "mine" && b.Side == Side.Humans && b.Built >= 1 && b.Patch >= 0 && w.Planet.Patches[b.Patch].Good == good)) return $"{where}: no starter mine on {good}";
        for (var i = 0; i < all.Count; i++)
        {
            var b = all[i]; var k = d.Buildings[b.Kind]; if (b == ship || b.Side != Side.Humans || b.Ruin || !BattleSim.NeedsInfluence(k)) continue;
            // The circles as they stood when it was placed: the standing buildings of ours placed before it (BattleSim.FormInfluence's own sum).
            var before = all.Take(i).Where(o => o.Side == Side.Humans && !o.Ruin && o.Built >= 1 && d.Buildings[o.Kind].Influence > 0).ToArray(); var grow = MathF.Max(0, f.PerBuilding) * Math.Min(before.Length, Math.Max(0, f.CountMost));
            var whole = MathF.Sqrt(k.HalfWide * k.HalfWide + k.HalfDeep * k.HalfDeep); var depth = before.Length == 0 ? -1e6f : before.Max(o => d.Buildings[o.Kind].Influence * (o.Edge ? MathF.Max(1, f.EdgeBonus) : 1) + grow - Vector2.Distance(new(o.X, o.Z), new(b.X, b.Z)));
            if (depth < whole - 0.01f) return $"{where}: the starter {k.Name} at {b.X:0},{b.Z:0} reaches {whole - depth:0.0} m outside the influence";
        }
        return null;
    }

    [Fact]
    public void EveryStarterKitBuildingStandsWholeInsideTheInfluenceOnProvingGrounds()
    {
        for (ulong seed = 1; seed <= 6; seed++) { using var s = BattleSim.NewWar(seed, new WarSetup(Half: 1200, Apart: 1600, Squads: 12, Bugs: 0) { Colonies = 0 }); Assert.Null(Wrong(s, $"proving ground {seed}")); }
    }

    [Fact]
    public void EveryStarterKitBuildingStandsWholeInsideTheInfluenceOnPlanets()
    {
        for (ulong seed = 1; seed <= 8; seed++) { using var s = BattleSim.NewWar(seed * 7919, WarSetup.Standard with { Squads = 12, Bugs = 0, Colonies = 0 }); Assert.Null(Wrong(s, $"planet {seed * 7919}")); }
    }
}
