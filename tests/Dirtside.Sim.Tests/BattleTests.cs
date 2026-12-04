using Dirtside.Sim;
using Dirtside.Sim.Battle;

/// <summary>The promises of the battle's rules that nothing else would notice breaking. Short fights on small numbers.</summary>
public class BattleTests
{
    private static BattleSim Make(ulong seed, int threads, int bugs = 900, int men = 120) => new(new BattleSetup(seed, bugs, men, BattleField.Barrows(seed), threads) { Gathered = true });

    [Fact]
    public void SameSeedSameBattleWhateverTheThreads()
    {
        using var a = Make(5, 1); using var b = Make(5, 7); using var c = Make(6, 7); for (var i = 0; i < 1500; i++) { a.Step(); b.Step(); c.Step(); }
        Assert.Equal(a.Hash(), b.Hash()); Assert.NotEqual(a.Hash(), c.Hash()); Assert.True(a.Tally.BugsLost > 50, "nobody fought");
    }

    [Fact]
    public void StepsWithoutAllocating()
    {
        using var s = Make(2, 4); for (var i = 0; i < 900; i++) s.Step(); var before = GC.GetTotalAllocatedBytes(true); for (var i = 0; i < 600; i++) s.Step(); var bytes = GC.GetTotalAllocatedBytes(true) - before;
        // The test runner itself writes a line now and then; a battle that allocates does it every tick.
        Assert.True(bytes < 600 * 64, $"{bytes} bytes in 600 ticks");
    }

    [Fact]
    public void EveryoneStaysOnTheMapAndNobodyComesFromNowhere()
    {
        using var s = Make(3, 4); var ids = new HashSet<int>(); foreach (ref readonly var b in s.Bodies) ids.Add(b.Id); Assert.Equal(1020, ids.Count);
        for (var i = 0; i < 1200; i++)
        {
            s.Step(); if (i % 40 != 0) continue; foreach (ref readonly var b in s.Bodies) { Assert.Contains(b.Id, ids); Assert.True(double.IsFinite(b.X) && double.IsFinite(b.Z) && Math.Abs(b.X) <= s.HalfSize && Math.Abs(b.Z) <= s.HalfSize && float.IsFinite(b.Yaw) && float.IsFinite(b.Lift)); Assert.InRange(b.Health, 0, 1); }
        }
        Assert.Equal(ids.Count, s.Bodies.Length + s.Tally.CarriedHome);
    }

    [Fact]
    public void EveryChoiceHasAReason()
    {
        using var s = Make(4, 4); var into = new Decision[4096]; var n = 0; for (var i = 0; i < 1200; i++) { s.Step(); var c = s.CopyDecisions(into); for (var k = 0; k < c; k++) { n++; Assert.NotEqual(Why.None, into[k].Why); Assert.Equal(s.Tick, into[k].Tick); } } Assert.True(n > 300, $"only {n} choices");
    }
}
