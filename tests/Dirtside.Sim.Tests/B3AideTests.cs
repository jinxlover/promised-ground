using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, track aide (item 21): the AI troop commander. Code checks only: it takes and gives back, never spends, digs and mans a line, allocates nothing. Nothing here is about balance.</summary>
public class B3AideTests
{
    private static BattleSim War(int squads, int engineers, float hqNear = 400) => BattleSim.NewWar(11, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 120, Works: false),
        BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0, ["war.commander.hqNear"] = hqNear }));
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].Where(v => v.Side == Side.Humans && v.Able > 0 && v.Kind is GroupKind.Squad or GroupKind.Engineers).ToArray(); }
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }
    private static void Hand(BattleSim s, int mode) { foreach (var g in Groups(s)) s.Give(new Order(OrderKind.Auto, g.Number, What: mode)); }

    /// <summary>Auto in a war gives a squad to the commander (Aide set, not the player's); any order from outside, here a Move, takes it back.</summary>
    [Fact]
    public void HandOverAndTakeBack()
    {
        using var s = War(2, 0); Steps(s, 20); var g = Groups(s)[0];
        s.Give(new Order(OrderKind.Auto, g.Number, What: 2)); var now = Groups(s).Single(x => x.Number == g.Number); Assert.Equal(2, now.Aide); Assert.False(now.Player);
        Assert.Equal(2, s.War.AideMode);
        s.Give(new Order(OrderKind.Move, g.Number, g.X + 20, g.Z)); now = Groups(s).Single(x => x.Number == g.Number); Assert.Equal(0, now.Aide); Assert.True(now.Player);
    }

    /// <summary>4 squads and 2 Engineers in Advance for 3 sim-minutes: iron, copper and coal are as they were, nothing is queued at the ship, and no building with a price was placed.</summary>
    [Fact]
    public void NeverSpends()
    {
        using var s = War(4, 2); Steps(s, 20); var before = Stocks(s); var had = Numbers(s); Hand(s, 2);
        Steps(s, 3 * 60 * ISimView.TicksPerSecond);
        Assert.True(s.AideNow!.LineN > 0, "the commander planned no line at all"); Assert.Equal(before, Stocks(s)); Assert.Equal(0, s.CopyQueue(s.War.Ours, new QueueNow[8]));
        var kinds = s.BuildingKinds; var all = new BuildingNow[2048]; var n = s.CopyBuildings(all);
        for (var i = 0; i < n; i++) if (!had.Contains(all[i].Number)) Assert.True(Commander.Free(kinds[all[i].Kind].Cost), $"it placed a {kinds[all[i].Kind].Name}, which has a price");
    }

    /// <summary>Defend with no line near: a free trench is planned where they stand, dug, and at least half its men end on its floor. Build 5: away from the HQ (hqNear 0 here: at
    /// the HQ it digs the base line instead, B5BaseTests).</summary>
    [Fact]
    public void DefendDigsAndMansALine()
    {
        using var s = War(2, 2, hqNear: 0); Steps(s, 20); Hand(s, 1); var a = s.AideNow!; var on = false;
        for (var t = 0; t < 8 * 60 && !on; t++) { Steps(s, ISimView.TicksPerSecond); on = a.LineN > 0 && a.State[0] >= (byte)AideLine.Dug && s.AideMenOnLine(0) * 2 >= s.AideMen(); }
        Assert.True(a.LineN > 0, "no line planned"); var all = new BuildingNow[2048]; var n = s.CopyBuildings(all); var line = all[..n].Single(b => b.Number == a.Building[0]);
        Assert.Equal(Purpose.Trench, s.BuildingKinds[line.Kind].Does); Assert.True(on, $"line state {a.State[0]}, built {line.Built:0.00}, {s.AideMenOnLine(0)} of {s.AideMen()} men on its floor");
    }

    /// <summary>Its thinking allocates nothing: 200 thinks while it holds a line.</summary>
    [Fact]
    public void ThinkingAllocatesNothing()
    {
        using var s = War(3, 1); Steps(s, 20); Hand(s, 1); Steps(s, 30 * ISimView.TicksPerSecond); var brain = s.Brain(); brain.Think();
        var was = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 200; i++) brain.Think(); var used = GC.GetAllocatedBytesForCurrentThread() - was;
        Assert.True(used == 0, $"{used} bytes over 200 thinks");
    }

    private static string Stocks(BattleSim s) { var into = new StockNow[16]; var n = s.CopyStocks(Side.Humans, into); return string.Join(" ", into[..n].Where(k => k.Good is Good.Iron or Good.Copper or Good.Coal).Select(k => $"{k.Good}={k.Has}")); }
    private static HashSet<int> Numbers(BattleSim s) { var all = new BuildingNow[2048]; var n = s.CopyBuildings(all); return all[..n].Select(b => b.Number).ToHashSet(); }
}
