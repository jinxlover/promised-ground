using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, bug-arms: the Glue bug's grenades (smoke, gas, HE) and the Flame bug. Quick "does it work and not break" checks only; the look and the feel are the owner's to judge in the game.</summary>
public class B3BugArmsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleSim Make(int threads = 1) => new(new BattleSetup(5, 60, 200, BattleField.Barrows(5), threads) { Gathered = true, SpareMen = 44, SpareBugs = 500 });
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static int Put(BattleSim s, string name) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == name) return i; throw new InvalidOperationException(name); }
    private static void Teach(BattleSim s, Lesson l) { var m = Field(s, "_hive"); var f = m.GetType().GetField("Known", Any)!; f.SetValue(m, (ulong)f.GetValue(m)! | 1UL << (int)l); }

    /// <summary>The first squad, and a point <paramref name="far"/> metres from it towards the bugs.</summary>
    private static (GroupInfo Squad, float X, float Z) Front(BattleSim s, float far)
    {
        var g = new GroupInfo[300]; var n = s.CopyGroups(g.AsSpan()); var q = g[..n].First(x => x.Kind == GroupKind.Squad && x.Able > 3);
        double bx = 0, bz = 0; var c = 0; foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Bugs) { bx += b.X; bz += b.Z; c++; }
        float dx = (float)(bx / c) - q.X, dz = (float)(bz / c) - q.Z, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); return (q, q.X + dx / d * far, q.Z + dz / d * far);
    }

    /// <summary>Glue bugs in front of a squad that stands still (frozen, so the bugs live long enough), for up to 60 seconds; what was thrown, counted.
    /// The bugs are told where the guns are (every lookout dangerous), as scouts would have told them.</summary>
    private static (int Smoke, int Spray, int BugHe, int Blasts) Throw(BattleSim s)
    {
        s.Do(new Cheat(CheatKind.FreezeOurs, 1)); s.Step(); var (_, x, z) = Front(s, 40); s.Do(new Cheat(CheatKind.Put, Put(s, "Glue bugs"), 6, x, z));
        var glue = new HashSet<int>(); int smoke = 0, spray = 0, he = 0; var blasts = s.Tally.Blasts; var houses = (Array)Field(s, "_houses");
        for (var t = 0; t < 20 * 60 && smoke + he < 3; t++)
        {
            if (t % 20 == 0) foreach (var h in houses) if ((int)Field(h, "Used") > 0) Array.Fill((float[])Field(h, "Gun"), 1f);
            s.Step(); if (glue.Count == 0) foreach (ref readonly var b in s.Bodies) if (b.Kind == 6 && b.Act != Act.Dead) glue.Add(b.Id);
            foreach (ref readonly var h in s.Happenings) { if (h.Kind == HappeningKind.Spray) spray++; if (h.Kind == HappeningKind.Smoke && glue.Contains(h.Other)) smoke++; if (h.Kind == HappeningKind.Blast && h.What == 9) he++; }
        }
        return (smoke, spray, he, s.Tally.Blasts - blasts);
    }

    /// <summary>Before the Hive learns anything its Glue bugs throw smoke, and nothing throws glue any more.</summary>
    [Fact]
    public void GlueBugsThrowSmokeBeforeAnyLesson()
    {
        using var s = Make(); var (smoke, spray, he, _) = Throw(s);
        Assert.True(smoke > 0, "no Glue bug threw smoke"); Assert.Equal(0, spray); Assert.Equal(0, he);
    }

    /// <summary>With HE known, a Glue bug's throw is a blast (counted in Tally.Blasts).</summary>
    [Fact]
    public void WithHeKnownAThrowIsABlast()
    {
        using var s = Make(); Teach(s, Lesson.He); var (_, _, he, blasts) = Throw(s);
        Assert.True(he > 0, "no HE grenade burst"); Assert.True(blasts >= he, $"{blasts} blasts counted for {he} bug grenades");
    }

    /// <summary>Gas puts the men in it to sleep, alive, and they are still asleep five minutes later (only a medic or the bugs move them).</summary>
    [Fact]
    public void GasSendsMenToSleepAndTheyStayAsleep()
    {
        using var s = Make(); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); s.Step(); var (q, _, _) = Front(s, 0);
        typeof(BattleSim).GetMethod("Launch", Any)!.Invoke(s, [8, q.X, q.Z, 0f, 0, 40f]); for (var t = 0; t < 20 * 16; t++) s.Step();
        var asleep = new HashSet<int>(); foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Humans && b.Asleep && b.Act != Act.Dead) asleep.Add(b.Id);
        Assert.True(asleep.Count >= 3, $"{asleep.Count} asleep");
        s.Do(new Cheat(CheatKind.FreezeOurs, 0)); for (var t = 0; t < 20 * 300; t++) s.Step();
        var still = 0; foreach (ref readonly var b in s.Bodies) if (asleep.Contains(b.Id) && b.Asleep && b.Act == Act.Wounded) still++; // lying, not only marked
        Assert.Equal(asleep.Count, still);
    }

    /// <summary>A Flame bug burns a man and leaves a fire, and a step with fires burning allocates nothing.</summary>
    [Fact]
    public void FlameBugBurnsAndLeavesAFireWithoutAllocating()
    {
        using var s = Make(); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); s.Step(); var (_, x, z) = Front(s, 22); Assert.StartsWith("4 put", s.Do(new Cheat(CheatKind.Put, Put(s, "Flame bugs"), 4, x, z)));
        int fires = 0, burnt = 0; for (var t = 0; t < 20 * 60 && (fires == 0 || burnt == 0); t++) { s.Step(); foreach (ref readonly var h in s.Happenings) { if (h.Kind == HappeningKind.Fire && h.Body < 0) fires++; if (h.Kind == HappeningKind.Hit && h.Other < 0 && h.Size > 0) burnt++; } }
        Assert.True(fires > 0, "no Flame bug burnt"); Assert.True(burnt > 0, "nobody was burnt"); Assert.True((int)Field(s, "_fireN") > 0, "no fire left burning");
        for (var t = 0; t < 40; t++) s.Step(); var before = GC.GetAllocatedBytesForCurrentThread(); for (var t = 0; t < 60; t++) s.Step(); Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
