using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, item 13 (track gaps): four Build 3 gaps. Quick "does it work and not break" checks only; how it plays is the owner's to judge in the game.</summary>
public class B4GapsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static void SetField(object o, string name, object v) => o.GetType().GetField(name, Any)!.SetValue(o, v);
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static int Kind(BattleSim s, string name) { var kinds = s.BuildingKinds; return Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == name); }
    private static WarSetup Small => new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4);

    /// <summary>A war with one squad inside a finished bunker 30 m from where it stood, a stocked depot 40 m behind the bunker, every man's magazines empty.</summary>
    private static (BattleSim S, Squad Q, object Bunker, int Number) EmptyInside() { var (s, q, bunker, number, _) = EmptyInsideWithStore(); return (s, q, bunker, number); }

    private static (BattleSim S, Squad Q, object Bunker, int Number, object Depot) EmptyInsideWithStore()
    {
        var s = BattleSim.NewWar(5, Small, With(("war.start.engineers", 0))); for (var t = 0; t < 40; t++) s.Step();
        var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers); var bunker = Call(s, "Place", Kind(s, "bunker"), q.X + 30, q.Z, 0f, 1f)!; var number = (int)Field(bunker, "Number");
        var depot = Call(s, "Place", Kind(s, "depot"), q.X + 30, q.Z - 45, 0f, 1f)!; ((int[])Field(depot, "Has"))[(int)Good.Cartridges] = 50;
        var b = Bodies(s); s.Give(new Order(OrderKind.Move, q.I, (float)Field(bunker, "X"), (float)Field(bunker, "Z"), What: 2));
        bool All() { for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able && b[i].Within != number) return false; return true; }
        for (var t = 0; t < 20 * 90 && !All(); t++) s.Step(); Assert.True(All(), "not all went in");
        for (var i = q.First; i < q.First + q.Count; i++) { b[i].Mags = 0; b[i].Rounds = 0; b[i].Reload = 0; }
        return (s, q, bunker, number, depot);
    }

    /// <summary>Gap 1: a squad inside runs short; one man (never the gunner or the sergeant) goes out by the door, comes back in with a crate, and the magazines go round. Nobody else leaves.</summary>
    [Fact]
    public void ARunnerLeavesTheBunkerAndComesBackWithACrate()
    {
        var (s, q, _, number) = EmptyInside(); using var _s = s; var b = Bodies(s); var runner = -1; var others = false;
        for (var t = 0; t < 20 * 120 && !(runner >= 0 && b[runner].Within == number && Enumerable.Range(q.First, q.Count).Sum(i => b[i].Mags) > 0); t++)
        {
            s.Step();
            for (var i = q.First; i < q.First + q.Count; i++)
            {
                if (!b[i].Able || b[i].Within == number) continue; if (runner < 0 && b[i].Port >= 0) runner = i; else if (i != runner) others = true;
            }
        }
        Assert.True(runner >= 0, "nobody went out for ammunition"); Assert.False(others, "more than the runner left the bunker");
        Assert.True(b[runner].Role is not (Role.Gunner or Role.Leader), "the gunner or the sergeant ran");
        Assert.Equal(number, b[runner].Within); Assert.True(Enumerable.Range(q.First, q.Count).Sum(i => b[i].Mags) > 0, "the crate never went round");
    }

    /// <summary>Gap 1 (review): the store runs dry while the runner is out. He comes back in empty-handed, stops being the runner, and nobody goes in and out for ever.</summary>
    [Fact]
    public void ARunnerBackEmptyStaysIn()
    {
        var (s, q, _, number, _) = EmptyInsideWithStore(); using var _s = s; var b = Bodies(s); var runner = -1;
        for (var t = 0; t < 20 * 60 && runner < 0; t++) { s.Step(); for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able && b[i].Within != number) runner = i; }
        Assert.True(runner >= 0, "nobody went out"); Assert.Equal(0, (int)b[runner].Load);
        void Dry() { foreach (var st in (System.Collections.IEnumerable)Field(Field(s, "_w"), "Buildings")) ((int[])Field(st, "Has"))[(int)Good.Cartridges] = 0; } // every store kept dry, the ship too (deliveries would fill them again)
        Dry(); for (var t = 0; t < 20 * 90 && b[runner].Within != number; t++) { s.Step(); Dry(); } Assert.Equal(number, b[runner].Within);
        for (var t = 0; t < 20 * 15; t++) { s.Step(); Dry(); Assert.True(!b[runner].Able || b[runner].Within == number, $"the runner went out again with nothing to fetch (after {t} ticks)"); }
        Assert.Equal(-1, q.Fetcher);
    }

    /// <summary>Gap 1, the owner's rule: while the bunker itself is being struck (within bunker.runnerWait), its runner waits inside.</summary>
    [Fact]
    public void NoRunnerWhileTheBunkerIsStruck()
    {
        var (s, q, bunker, number) = EmptyInside(); using var _s = s; var b = Bodies(s);
        for (var t = 0; t < 20 * 30; t++)
        {
            SetField(bunker, "HurtAt", (int)Field(s, "_tick")); s.Step();
            for (var i = q.First; i < q.First + q.Count; i++) Assert.True(!b[i].Able || b[i].Within == number, $"man {i} went out while the bunker was struck");
        }
    }

    private static int Iron(BattleSim s) { var into = new StockNow[16]; var n = s.CopyStocks(Side.Humans, into); return into[..n].Where(k => k.Good == Good.Iron).Sum(k => k.Has); }
}
