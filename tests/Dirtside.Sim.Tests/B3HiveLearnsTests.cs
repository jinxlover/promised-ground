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

    /// <summary>With soak waves known, an attack that strikes sends its soak nests in first; the main body waits until hive.mainWait, then goes too. Both through the Hive's seat (its delay).</summary>
    [Fact]
    public void SoakNestsGoFirstAndTheMainBodyWaits()
    {
        using var s = BattleSim.NewWar(5, Small); s.Step(); var m = Mind(s); m.Known |= 1UL << (int)Lesson.Soak; s.Building(s.War.Ours, out var ship);
        var houses = (Household[])Field(s, "_houses"); var a = new HiveAttack { X = ship.X, Z = ship.Z, Target = -1, Began = -100000, What = "camp" };
        foreach (var h in houses) if (h.Used > 0 && h.Able > 20) a.Nests.Add(h.I); Assert.True(a.Nests.Count >= 2, $"{a.Nests.Count} nests");
        a.GX = a.GX2 = houses[a.Nests[0]].X; a.GZ = a.GZ2 = houses[a.Nests[0]].Z; m.Now = a; m.Attacks++;
        Call(s, "RunAttack", a); Assert.Equal(HiveAttack.Striking, a.Phase); Assert.NotEmpty(a.Soak); Assert.True(a.Soak.Count < a.Nests.Count);
        Steps(s, 4); Call(s, "RunAttack", a); Steps(s, 4);
        foreach (var i in a.Nests) Assert.Equal(a.Soak.Contains(i), houses[i].Plan == Plan.Attack);
        a.StruckAt -= (int)((With().Hive.MainWait + 1) * ISimView.TicksPerSecond); Call(s, "RunAttack", a); Assert.NotEqual(1, a.Wave); Steps(s, 4);
        foreach (var i in a.Nests) if (houses[i].Able > 0) Assert.Equal(Plan.Attack, houses[i].Plan);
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

    /// <summary>A body near a fight is marked; a carrier doesn't come for it while the fight goes on, and does once no fight has been near for carry.calm seconds.</summary>
    [Fact]
    public void ACarrierWaitsForTheCalm()
    {
        using var s = BattleSim.NewWar(5, Small, With(("hive.hive.grace", 0))); s.Step(); s.Building(s.War.Theirs, out var hive); var m = Mind(s);
        var houses = (Household[])Field(s, "_houses"); var h = houses.First(x => x.Used > 0 && x.Able > 20 && m.PlaceOf[x.I] == 0); var b = (Body[])Field(s, "_b"); var tasks = (Dirtside.Sim.Battle.Task[])Field(s, "_task");
        var man = 0; float x = h.HomeX + 25, z = h.HomeZ; b[man].X = b[man].LastX = x; b[man].Z = b[man].LastZ = z; Call(s, "Kill", man, Vector3.UnitY, 0f, 0f); Assert.Equal(Act.Dead, b[man].Act);
        bool Fetched() { if (b[man].Carrier >= 0 || b[man].Gone) return true; for (var i = 0; i < tasks.Length; i++) if (tasks[i].Duty == Duty.Carry && tasks[i].Other == man && b[i].Side == Side.Bugs) return true; return false; }
        for (var t = 0; t < 20 * 30; t++) { Call(s, "Fight", x + 10, z); s.Step(); Assert.False(Fetched(), $"fetched {t} ticks into the fight"); } // the fight goes on beside him
        Assert.True(b[man].Marked, "not marked");
        var calm = With().Hive.Carry!.Calm; var got = false; for (var t = 0; t < (calm + 30) * 20 && !got; t++) { s.Step(); got = Fetched(); }
        Assert.True(got, "nobody came for him after the calm");
    }
}
