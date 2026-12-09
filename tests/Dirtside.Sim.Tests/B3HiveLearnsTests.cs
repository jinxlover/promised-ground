using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, item 2 (track hive-learns): the Hive learns from its losses, soak waves, fire nests, and bugs carry bodies only after a fight. Small "does it work and not break" checks;
/// how it plays is the owner's to see in the game.</summary>
public class B3HiveLearnsTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 5, Bugs: 600);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static HiveMind Mind(BattleSim s) => (HiveMind)Field(s, "_hive");
    private static bool Knows(BattleSim s, Lesson l) => (Mind(s).Known & 1UL << (int)l) != 0;
    private static void Steps(BattleSim s, float seconds) { for (var t = 0; t < seconds * ISimView.TicksPerSecond; t++) s.Step(); }

    /// <summary>A lesson comes from losses only: 400 melee dead for 100 of ours (a bill of 4) teach nothing; for 10 of ours (40) soak waves are learnt, once settle has passed.</summary>
    [Fact]
    public void ALessonComesFromLossesOnly()
    {
        using var s = BattleSim.NewWar(5, Small); s.Step(); var m = Mind(s);
        Assert.True(Knows(s, Lesson.Smoke)); Assert.False(Knows(s, Lesson.Soak)); Steps(s, 10); Assert.False(Knows(s, Lesson.Soak)); // nothing lost, nothing learnt
        m.MeleeLost = 400; m.MeleeWon = 100; Steps(s, 130); Assert.False(Knows(s, Lesson.Soak));
        m.MeleeWon = 10; Steps(s, 60); Assert.False(Knows(s, Lesson.Soak)); // not before it has settled
        Steps(s, 70); Assert.True(Knows(s, Lesson.Soak)); Assert.False(Knows(s, Lesson.Flame));
    }

    /// <summary>With Flame bugs known and every new nest a fire nest, a raised nest holds about 30% Flame bugs (tactics.json fireHousehold).</summary>
    [Fact]
    public void AFireNestHoldsFlameBugs()
    {
        using var s = BattleSim.NewWar(5, Small, With(("hive.hive.fireNests", 1))); s.Step(); s.Building(s.War.Theirs, out var hive); var m = Mind(s); m.Known |= 1UL << (int)Lesson.Flame;
        var houses = (Household[])Field(s, "_houses"); var size = With().Household.Size; var b = (Body[])Field(s, "_b");
        var at = (int)Call(s, "RaiseNest", size, 0, hive.X + 200, hive.Z, -1)!; Assert.True(at >= 0, "no room for a nest"); var h = houses[at];
        var tapers = 0; for (var i = h.First; i < h.First + h.Used; i++) if (b[i].Role == Role.Taper && b[i].Act != Act.Dead) tapers++;
        var share = tapers / (float)h.Used; Assert.InRange(share, 0.25f, 0.35f);
    }
}
