using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 (app): crash and break checks only, each seconds long (docs/reports/v012-app.md). A ruined Hive ends the war as won, not as a cheat's end; the war's
/// records count without making anything. Each was seen failing once on purpose.</summary>
public class V012AppTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 3, Bugs: 300);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));

    [Fact]
    public void A_ruined_Hive_ends_the_war_as_won()
    {
        using var s = BattleSim.NewWar(5, Small, With(("war.buildings.hive.health", 4000))); s.Building(s.War.Theirs, out var h);
        for (var i = 0; i < 600 && s.End == BattleEnd.None; i++) { if (i % 10 == 0) s.Do(new Cheat(CheatKind.Burst, X: h.X + i % 30, Z: h.Z + 21, Size: 50)); s.Step(); }
        Assert.Equal(BattleEnd.Won, s.End); // the real end, never the cheat's SaidWon
    }

    [Fact]
    public void The_records_count_and_make_nothing()
    {
        using var s = BattleSim.NewWar(5, Small); for (var i = 0; i < 30; i++) s.Step();
        const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic;
        var recorded = typeof(BattleSim).GetMethod("Recorded", Own)!.CreateDelegate<Action>(s); var minuted = typeof(BattleSim).GetMethod("Minuted", Own)!.CreateDelegate<Action>(s); var spotted = typeof(BattleSim).GetMethod("KindsSpotted", Own)!.CreateDelegate<Action>(s);
        recorded(); minuted(); spotted(); // warm
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 2000; i++) recorded(); for (var i = 0; i < 300; i++) minuted(); for (var i = 0; i < 50; i++) spotted(); // past the whole war's 120 steps: they fold
        var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, made);
        var r = s.Records; Assert.True(r.Sent > 0, "nobody was counted as sent"); Assert.True(r.WholeSpan > 1 && r.WholeN <= WarRecords.Whole, $"the whole war's steps didn't fold ({r.WholeN} of {r.WholeSpan} min)");
        var (bolt, blast, fire) = s.BugsKilledBy(); Assert.True(bolt >= 0 && blast >= 0 && fire >= 0);
    }
}
