using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>The Hive as somebody (track hive). The long proofs are Dirtside.Tool hive --grow, --near, --war, --siege, --fall, --hash; these are the quick ones.</summary>
public class WarHiveTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 5, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;

    /// <summary>A nest is raised only when the Hive can pay for it, and the price leaves its store. No free waves.</summary>
    [Fact]
    public void ANestIsPaidFor()
    {
        using (var poor = BattleSim.NewWar(5, Small, With(("hive.hive.food", 0), ("hive.hive.grace", 0), ("war.buildings.hive_garden.rate", 0))))
        { for (var i = 0; i < 20 * 150; i++) poor.Step(); Assert.Equal(0, poor.Hive().Raised); }
        using var s = BattleSim.NewWar(5, Small, With(("hive.hive.grace", 0))); for (var i = 0; i < 20 * 150; i++) s.Step();
        var h = s.Hive(); Assert.True(h.Raised >= 1, "nothing raised"); Assert.True(h.Bugs > 600, $"{h.Bugs} bugs");
    }

    /// <summary>Workers fill baskets at its digs and gardens and carry them into the burrow: that is how the Hive's store grows. In the calm at the start they keep away from us.</summary>
    [Fact]
    public void WorkersCarryBasketsHome()
    {
        using (var calm = BattleSim.NewWar(5, Small)) { for (var i = 0; i < 20 * 120; i++) calm.Step(); Assert.Equal(0, calm.Hive().Carrying); }
        using var s = BattleSim.NewWar(5, Small, With(("hive.hive.grace", 0))); var carried = 0; for (var i = 0; i < 20 * 180; i++) { s.Step(); carried = Math.Max(carried, s.Hive().Carrying); }
        Assert.True(carried > 0, "nobody carried"); Assert.True(s.Hive().Delivered > 50, $"{s.Hive().Delivered} brought home");
    }

    /// <summary>Wild nests fight each other (the owner's demo: "what is left of them runs wild"). Nobody of ours is near: whoever dies, dies by another bug.</summary>
    [Fact]
    public void WildNestsFightEachOther()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 600), With(("war.buildings.hive.health", 8000))); s.Building(s.War.Theirs, out var h);
        for (var i = 0; i < 600 && s.End == BattleEnd.None; i++) { if (i % 10 == 0) s.Do(new Cheat(CheatKind.Burst, X: h.X + i % 30, Z: h.Z + 21, Size: 50)); s.Step(); }
        Assert.Equal(BattleEnd.Won, s.End); for (var i = 0; i < 40; i++) s.Step(); var lost = s.Tally.BugsLost; for (var i = 0; i < 20 * 120; i++) s.Step();
        Assert.True(s.Tally.BugsLost > lost, $"no bug killed another in two minutes of wild nests ({s.Hive().Wild} wild)");
    }

    /// <summary>When the Hive falls every link goes at once and what is left runs wild.</summary>
    [Fact]
    public void WhenTheHiveFallsTheyGoWild()
    {
        using var s = BattleSim.NewWar(5, Small, With(("war.buildings.hive.health", 8000))); s.Building(s.War.Theirs, out var h); for (var i = 0; i < 600 && s.End == BattleEnd.None; i++) { if (i % 10 == 0) s.Do(new Cheat(CheatKind.Burst, X: h.X + i % 30, Z: h.Z + 21, Size: 50)); s.Step(); }
        Assert.Equal(BattleEnd.Won, s.End); for (var i = 0; i < 40; i++) s.Step(); var hv = s.Hive(); Assert.True(hv.Nests > 0 && hv.Wild == hv.Nests, $"{hv.Wild} of {hv.Nests} wild");
        var into = new Thought[64]; var n = s.CopyThoughts(into); Assert.Contains(into[..n], t => t.Words.Contains("wild"));
    }

    /// <summary>The smallest arms race: new nests lean towards the shell that lost fewest to what killed most of them; at 0 it never changes.</summary>
    [Fact]
    public void NewNestsLeanTowardsTheShellThatDidBest()
    {
        int Lean(float change)
        {
            using var s = BattleSim.NewWar(5, Small, With(("hive.hive.change", change))); s.Step(); var m = Field(s, "_hive"); var killed = (long[,])Field(m, "Killed"); var grown = (long[])Field(m, "Grown");
            var shells = (BattleData.Shell[])Field(Field(s, "_d"), "Shells"); int iron = Array.FindIndex(shells, x => x.Name == "iron"), stone = Array.FindIndex(shells, x => x.Name == "stone");
            grown[iron] = 1000; grown[stone] = 1000; killed[0, iron] = 100; killed[0, stone] = 400; killed[1, stone] = 10; s.GetType().GetMethod("Lean", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, []);
            var lean = (int)Field(m, "Lean"); return lean < 0 ? -1 : shells[lean].Name == "iron" ? 1 : 0;
        }
        Assert.Equal(1, Lean(0.5f)); Assert.Equal(-1, Lean(0));
    }
}
