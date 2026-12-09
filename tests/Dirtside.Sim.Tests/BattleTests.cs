using Dirtside.Sim;
using Dirtside.Sim.Battle;

/// <summary>The promises of the battle's rules that nothing else would notice breaking. Short fights on small numbers.</summary>
[Collection(Alone.Name)] // v0.1.5: StepsWithoutAllocating counts the memory of the whole process, so nothing runs beside this class
public class BattleTests
{
    private static BattleSim Make(ulong seed, int threads, int bugs = 900, int men = 120) => new(new BattleSetup(seed, bugs, men, BattleField.Barrows(seed), threads) { Gathered = true });

    [Theory, InlineData(false), InlineData(true)]
    public void StepsWithoutAllocating(bool country)
    {
        // A list may grow once in a battle, and the test runner writes a line now and then; a battle that allocates does it in every stretch.
        using var s = country ? new BattleSim(new BattleSetup(2, 900, 120, BattleField.Country(new Earth(new Land(2)), 2, 120), 4) { Gathered = true }) : Make(2, 4); for (var i = 0; i < 900; i++) s.Step(); var least = long.MaxValue;
        for (var k = 0; k < 3; k++) { var before = GC.GetTotalAllocatedBytes(true); for (var i = 0; i < 300; i++) s.Step(); least = Math.Min(least, GC.GetTotalAllocatedBytes(true) - before); }
        Assert.True(least < 300 * 16, $"{least} bytes in 300 ticks"); Assert.True(!country || s.Tally.Blasts > 10, "no shell fell");
    }

    [Fact]
    public void OnTheRealLandRulesAndPictureShareOneGround()
    {
        // v0.1.5: one war on 4 threads (it also compared 1 and 6 threads by hash; the war need not come out the same twice).
        var earth = new Earth(new Land(5)); using var s = new BattleSim(new BattleSetup(5, 900, 120, BattleField.Country(earth, 5, 120), 4) { Gathered = true }); Assert.Same(earth, s.Earth); var holes = 0;
        for (var i = 0; i < 1000; i++) { s.Step(); if (s.Tick > 1) foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Ground) { holes++; Assert.Equal(earth.Height(h.X, h.Z), s.Ground(h.X, h.Z)); } }
        Assert.True(holes > 5, $"only {holes} changes of the ground");
    }

    [Fact]
    public void EveryoneStaysOnTheMapAndNobodyComesFromNowhere()
    {
        using var s = Make(3, 4); var ids = new HashSet<int>(); foreach (ref readonly var b in s.Bodies) ids.Add(b.Id); Assert.Equal(1020, ids.Count);
        for (var i = 0; i < 1200; i++)
        {
            s.Step(); if (i % 40 != 0) continue; foreach (ref readonly var b in s.Bodies) { Assert.Contains(b.Id, ids); Assert.True(double.IsFinite(b.X) && double.IsFinite(b.Z) && Math.Abs(b.X) <= s.HalfSize && Math.Abs(b.Z) <= s.HalfSize && float.IsFinite(b.Yaw) && float.IsFinite(b.Lift)); Assert.InRange(b.Health, 0, 1); }
        }
        Assert.Equal(ids.Count, s.Bodies.Length + s.Tally.CarriedHome + s.Tally.Inside);
    }

    [Fact]
    public void EveryChoiceHasAReason()
    {
        using var s = Make(4, 4); var into = new Decision[4096]; var n = 0; for (var i = 0; i < 1200; i++) { s.Step(); var c = s.CopyDecisions(into); for (var k = 0; k < c; k++) { n++; Assert.NotEqual(Why.None, into[k].Why); Assert.Equal(s.Tick, into[k].Tick); } } Assert.True(n > 300, $"only {n} choices");
    }
}

/// <summary>v0.1.5: the sim tests run side by side (the whole suite has to fit in a few minutes); a class in this collection runs after them, on its own.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class Alone { public const string Name = "Alone"; }
