using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Two holes found by reading the code (track fix-sleep): blasts that passed through sleeping nests, and code that still counted 64 squads when a war has 128.</summary>
public class SleepAndSquadTests
{
    private static object Field(object o, string name) => o.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;

    /// <summary>A shell that lands among a nest deep asleep hurts the bugs it reaches, and the hurt wakes the nest (the Hive is passive until attacked).</summary>
    [Fact]
    public void ABlastHurtsSleepersAndWakesTheirNest()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 5, Bugs: 600));
        bool[] Deep() => (bool[])Field(Field(s, "_hive"), "Deep"); var houses = (Household[])Field(s, "_houses"); var b = (Body[])Field(s, "_b"); var cell = (int[])Field(s, "_hashCell");
        var nest = -1; for (var t = 0; t < 20 * 120 && nest < 0; t++) { s.Step(); nest = Array.IndexOf(Deep(), true); }
        Assert.True(nest >= 0, "no nest fell deep asleep in two minutes"); s.Step(); // its bodies leave the table on the next tick
        var h = houses.First(x => x.I == nest); var i = -1;
        for (var k = h.First; k < h.First + h.Count && i < 0; k++) if (b[k].Alive && !b[k].Gone && !b[k].Riding && cell[k] < 0) i = k;
        Assert.True(i >= 0, "the sleeping nest has nobody left out of the table");
        var hp = b[i].Hp; s.Do(new Cheat(CheatKind.Burst, X: b[i].X, Z: b[i].Z, Size: 20)); s.Step();
        Assert.True(!b[i].Alive || b[i].Hp < hp, $"a 20 kg shell on a sleeping bug left it whole ({b[i].Hp} of {hp})");
        Assert.True(h.Awake, "the nest slept on after one of its bugs was shelled"); Assert.False(Deep()[nest]);
    }

    /// <summary>A nest woken after the table was made (the once-a-second count, when one of ours comes near) still has its bodies outside the table until the next tick: a shell landing in that tick must find them all the same.</summary>
    [Fact]
    public void ABlastFindsANestWokenSinceTheTable()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 5, Bugs: 600));
        bool[] Deep() => (bool[])Field(Field(s, "_hive"), "Deep"); var houses = (Household[])Field(s, "_houses"); var b = (Body[])Field(s, "_b"); var cell = (int[])Field(s, "_hashCell");
        var nest = -1; for (var t = 0; t < 20 * 120 && nest < 0; t++) { s.Step(); nest = Array.IndexOf(Deep(), true); }
        Assert.True(nest >= 0, "no nest fell deep asleep in two minutes"); s.Step();
        var h = houses.First(x => x.I == nest); var i = -1;
        for (var k = h.First; k < h.First + h.Count && i < 0; k++) if (b[k].Alive && !b[k].Gone && !b[k].Riding && cell[k] < 0) i = k;
        Assert.True(i >= 0, "the sleeping nest has nobody left out of the table");
        Deep()[nest] = false; // woken by the count, after the table was made this tick
        var hp = b[i].Hp; typeof(BattleSim).GetMethod("Blast", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(s, [b[i].X, b[i].Z, 0.1f, 0, 0, -1, 0f, 20f]);
        Assert.True(!b[i].Alive || b[i].Hp < hp, $"a shell on a nest woken since the table left its bug whole ({b[i].Hp} of {hp})");
    }

    /// <summary>A nest forgets the guns and losses of every lookout, not only the first 64; and a squad without eyes of its own (gun crews, gangs) never borrows squad 64's.</summary>
    [Fact]
    public void EverySquadPastSixtyFourCounts()
    {
        using var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 5, Bugs: 600)); s.Step();
        var h = ((Household[])Field(s, "_houses"))[0]; h.Gun[100] = 1; h.Cost[100] = 1; h.Gun[127] = 1;
        typeof(BattleSim).GetMethod("Learn", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(s, [h]);
        Assert.True(h.Gun[100] < 1 && h.Cost[100] < 1 && h.Gun[127] < 1, $"lookout 100 never fades: gun {h.Gun[100]}, cost {h.Cost[100]}; lookout 127: {h.Gun[127]}");
        var eyes = ((Footing)Field(s, "_g")).Lookout.Length; var without = 0;
        foreach (var q in (Squad[])Field(s, "_squads")) if (q.I >= eyes) { without++; Assert.True(q.Lookout < 0, $"squad {q.I} has no eyes of its own but looks through lookout {q.Lookout}"); }
        Assert.True(without > 0, "no squad without eyes to check");
    }
}
