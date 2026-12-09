using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 8 stage 1 (track ore-furnace): the hand furnace and workers going home. Does-it-break checks only; how it plays is the owner's to see.
/// Each was seen failing once (docs/reports/b4-ore-furnace.md).</summary>
public class B4OreFurnaceTests
{
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);

    private static Structure Furnace(BattleSim s) => ((WarState)Field(s, "_w")).Buildings.First(b => b.Kind == s.Data.Buildings.ToList().FindIndex(k => k.Name == "hand_furnace"));
    private static int FirstWorker(BattleSim s) => (int)s.GetType().GetProperty("FirstWorker", Any)!.GetValue(s)!;
    private static int Workers(BattleSim s) => ((Haulage)Field(s, "_haul")).WorksAt.Length;

    /// <summary>The start base's hand furnace, filled with ore and coal, makes iron once its workers are there; with every worker gone it makes none and says it waits for workers.</summary>
    [Fact]
    public void AHandFurnaceMakesIronOnlyWithCrew()
    {
        foreach (var crew in (ReadOnlySpan<bool>)[true, false])
        {
            using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200)); var f = Furnace(s);
            f.Has[(int)Good.IronOre] = 50; f.Has[(int)Good.Coal] = 10; f.Has[(int)Good.Iron] = 0; var b = (Body[])Field(s, "_b");
            if (!crew) for (var u = 0; u < Workers(s); u++) { ref var x = ref b[FirstWorker(s) + u]; x.Act = Act.Dead; x.Gone = true; }
            var w = (WarState)Field(s, "_w"); var before = w.In[1, (int)Good.Iron]; for (var i = 0; i < 20 * (crew ? 120 : 30); i++) { s.Step(); if (w.In[1, (int)Good.Iron] > before) break; } /* v0.1.5: stops at the first iron; 30 s without crew */ var made = w.In[1, (int)Good.Iron] - before; // only furnaces make iron now
            if (crew) Assert.True(made > 0 && made % s.Data.Works.HandFurnace.Makes == 0 && f.Crew > 0, $"a crewed hand furnace made no iron in two minutes (crew {f.Crew}, why \"{f.Why}\")");
            else { Assert.Equal(0L, made); Assert.StartsWith("No crew", f.Why); }
        }
    }

    /// <summary>v0.1.4 (note 9): the start base's hand furnace takes the iron ore beside the ship straight from the shared stock (nothing is carried to it) and uses it.</summary>
    [Fact]
    public void TheFurnaceUsesIronOreFromTheSharedStock()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200)); var f = Furnace(s); var w = (WarState)Field(s, "_w");
        Assert.Equal(s.Data.Works.StartIronOre, w.Ship.Has[(int)Good.IronOre]); var used = w.Out[1, (int)Good.IronOre];
        for (var i = 0; i < 20 * 120 && w.Out[1, (int)Good.IronOre] == used; i++) s.Step();
        Assert.True(w.Out[1, (int)Good.IronOre] > used, $"the hand furnace used no iron ore in two minutes (ship has {w.Ship.Has[(int)Good.IronOre]}, it says \"{f.Why}\")");
    }


}
