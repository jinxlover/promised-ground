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
            var w = (WarState)Field(s, "_w"); var before = w.In[1, (int)Good.Iron]; for (var i = 0; i < 20 * 120; i++) s.Step(); var made = w.In[1, (int)Good.Iron] - before; // only furnaces make iron now
            if (crew) Assert.True(made > 0 && made % s.Data.Works.HandFurnace.Makes == 0 && f.Crew > 0, $"a crewed hand furnace made no iron in two minutes (crew {f.Crew}, why \"{f.Why}\")");
            else { Assert.Equal(0L, made); Assert.Equal("Waiting for workers", f.Why); }
        }
    }

    /// <summary>Trucks feed a hand furnace by themselves: the iron ore beside the ship at the start is carried to the start base's furnace (an explicit goods list: iron ore lies at the end of the goods).</summary>
    [Fact]
    public void TrucksBringIronOreToTheFurnace()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200)); var f = Furnace(s); var w = (WarState)Field(s, "_w");
        Assert.Equal(s.Data.Works.StartIronOre, w.Ship.Has[(int)Good.IronOre]); var came = 0;
        for (var i = 0; i < 20 * 120 && came == 0; i++) { var was = f.Has[(int)Good.IronOre]; s.Step(); came += Math.Max(0, f.Has[(int)Good.IronOre] - was); }
        Assert.True(came > 0, $"no iron ore was brought to the hand furnace in two minutes (ship has {w.Ship.Has[(int)Good.IronOre]}, coming {f.Coming[(int)Good.IronOre]})");
    }

    /// <summary>With nothing to build or crew, a worker idle works.idleLeave seconds walks to the ship and is gone (dead and gone, so the slot is given again); the news says so.
    /// While an outline of a crewed building waits, nobody leaves.</summary>
    [Fact]
    public void AnIdleWorkerLeavesAndStaysWhileAnOutlineWaits()
    {
        foreach (var outline in (ReadOnlySpan<bool>)[false, true])
        {
            using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 200, Works: false), With(("works.works.idleLeave", 3))); var w = (WarState)Field(s, "_w");
            if (outline) Call(s, "Place", s.Data.Buildings.ToList().FindIndex(k => k.Name == "hand_furnace"), w.Ship.X - 150, w.Ship.Z + 150, 0f, 0f);
            var b = (Body[])Field(s, "_b"); int first = FirstWorker(s), n = Workers(s); var were = Enumerable.Range(first, n).Where(i => b[i].Role == Role.Hand && b[i].Able).ToArray(); Assert.NotEmpty(were); bool Gone() { foreach (var i in were) if (b[i].Act == Act.Dead && b[i].Gone) return true; return false; }
            for (var i = 0; i < 20 * (outline ? 30 : 90) && !Gone(); i++) s.Step(); // with an outline: before Engineers could build it
            if (outline) { Assert.False(Gone(), "a worker went home while an outline that wants workers waited"); continue; }
            Assert.True(Gone(), "no idle worker went back to the ship in 90 s");
            var news = new News[64]; bool Told() { var k = s.CopyNews(news); for (var j = 0; j < k; j++) if (news[j].Words.Contains("went back to the ship")) return true; return false; } for (var i = 0; i < 20 * 60 && !Told(); i++) s.Step(); Assert.True(Told(), "the news never said workers went back to the ship");
            Assert.True((bool)Call(s, "RaiseHand", Trade.Workers, w.Ship.X - 30, w.Ship.Z - 30, "truck")!, "the place of a worker who went home was not given again");
        }
    }
}
