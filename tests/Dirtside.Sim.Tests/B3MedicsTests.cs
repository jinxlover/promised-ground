using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, medics: gassed sleepers, medics and the hospital. Quick "does it work and not break" checks only; how it looks and feels is the owner's to judge in the game.</summary>
public class B3MedicsTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static float Apart(in Body a, float x, float z) => MathF.Sqrt((a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z));

    /// <summary>A war with one squad; its medic, one of its men gassed asleep, and a finished hospital 30 m off.</summary>
    private static (BattleSim S, Squad Q, int Medic, int Sleeper, object Ward, int Number) Gassed(WarSetup war, ulong seed = 5)
    {
        var s = BattleSim.NewWar(seed, war, With(("war.medics.calm", 2), ("war.medics.wake", 5), ("war.start.engineers", 0)));
        for (var t = 0; t < 40; t++) s.Step(); var b = Bodies(s); var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers);
        var medic = Enumerable.Range(q.First, q.Count).First(i => b[i].Role == Role.Medic && b[i].Able); var v = Enumerable.Range(q.First, q.Count).First(i => b[i].Role == Role.Rifleman && b[i].Able);
        ref var g = ref b[v]; g.Asleep = g.Down = g.Stable = true; g.Bleed = 0; g.VX = g.VZ = 0; g.Work = 0; g.Target = -1; g.Act = Act.Wounded; g.ActTime = 0; // as gas leaves him (BattleSim.Fires.cs Sleep)
        var kinds = s.BuildingKinds; var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == "hospital");
        var ward = Call(s, "Place", kind, b[medic].X + 30, b[medic].Z, 0f, 1f)!; return (s, q, medic, v, ward, (int)Field(ward, "Number"));
    }

    /// <summary>The medic carries the sleeper into the hospital; there he wakes, comes out and walks back to his squad.</summary>
    [Fact]
    public void AMedicCarriesASleeperInAndHeWakesAndGoesBack()
    {
        var (s, q, medic, v, _, number) = Gassed(new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4)); using var _s = s; var b = Bodies(s);
        bool carried = false, inside = false, woke = false, back = false;
        for (var t = 0; t < 20 * 120 && !back; t++)
        {
            s.Step(); carried |= b[medic].Carries == v; inside |= b[v].Within == number; if (inside && !b[v].Asleep && b[v].Within < 0 && !b[v].Down) woke = true;
            if (woke && t % 20 == 0 && Apart(b[v], q.X, q.Z) < 12) back = true;
        }
        Assert.True(carried, "the medic never picked him up"); Assert.True(inside, "he was never put into the hospital"); Assert.True(woke, "he never woke and came out"); Assert.True(back, $"he didn't walk back to his squad ({Apart(b[v], q.X, q.Z):0} m off)");
        s.Building(number, out var ward); Assert.Equal(0, ward.Inside);
    }

    /// <summary>With bugs within medics.danger the medic stays; once they are gone (and medics.calm has passed) he goes, so the bugs were the only thing holding him.</summary>
    [Fact]
    public void NoMedicGoesOutWhileBugsAreNear()
    {
        var (s, _, medic, v, _, _) = Gassed(new WarSetup(Half: 1500, Apart: 2400, Squads: 1, Bugs: 120), 7); using var _s = s; var b = Bodies(s);
        float x = b[medic].X - 50, z = b[medic].Z; var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs);
        s.Do(new Cheat(CheatKind.Put, kind, 6, x, z)); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Step(); var put = 0;
        for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone && Apart(b[i], x, z) < 20) { b[i].Hp = 1e9f; put++; } Assert.True(put > 0, "no bugs were put");
        var errand = (int[])Field(s, "_medicFor");
        for (var t = 0; t < 20 * 30; t++) { s.Step(); Assert.True(errand[medic] < 0 && b[medic].Carries < 0, $"the medic went out with bugs {Apart(b[medic], x, z):0} m off"); }
        s.Do(new Cheat(CheatKind.Kill, 0, 0, x, z, 20)); var went = false; for (var t = 0; t < 20 * 15 && !went; t++) { s.Step(); went = errand[medic] == v; }
        Assert.True(went, "with the bugs dead the medic still didn't go");
    }

    /// <summary>A hospital that falls puts its sleepers out at the door, still asleep. (The bunkers' Evict, once joined, may do it first; either way they come out asleep.)</summary>
    [Fact]
    public void AWreckedHospitalPutsItsSleepersOutAsleep()
    {
        var (s, _, _, v, ward, number) = Gassed(new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4)); using var _s = s; var b = Bodies(s);
        for (var t = 0; t < 20 * 60 && b[v].Within != number; t++) s.Step(); Assert.True(b[v].Within == number, "he was never put into the hospital");
        Call(s, "Wreck", ward, false); for (var t = 0; t < 40; t++) s.Step(); var (dx, dz) = ((float, float))Call(s, "DoorOf", ward)!;
        Assert.Equal(-1, b[v].Within); Assert.True(b[v].Asleep && b[v].Down && b[v].Alive, "he didn't come out asleep"); Assert.True(Apart(b[v], dx, dz) < 4, $"he lies {Apart(b[v], dx, dz):0} m from the door");
        Assert.Equal(0, (int)Field(ward, "Held"));
    }
}
