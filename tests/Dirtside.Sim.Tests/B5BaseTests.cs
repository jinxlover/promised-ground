using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, track commander (items 15, 30, the garrison): the AI commander entrenches the base. Code checks only, headless rules on a small proving ground, seconds each:
/// it outlines a base line on the influence hull with depth, a driven man's shots change no post, Advance leaves a garrison, a Deconstructed base work is not laid again.
/// Nothing here is about balance.</summary>
public class B5BaseTests
{
    private static BattleSim War(int squads, int engineers) => BattleSim.NewWar(11, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 120, Works: false),
        BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0 }));
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].Where(v => v.Side == Side.Humans && v.Able > 0 && v.Kind is GroupKind.Squad or GroupKind.Engineers).ToArray(); }
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }
    private static void Hand(BattleSim s, int mode) { foreach (var g in Groups(s)) s.Give(new Order(OrderKind.Auto, g.Number, What: mode)); }
    private static BuildingNow[] Buildings(BattleSim s) { var all = new BuildingNow[4096]; var n = s.CopyBuildings(all); return all[..n]; }

    /// <summary>Troops at the HQ in Defend: within a few thinks a base line of 6 to 16 sides is laid out round the ship, every side outside the influence edge, with depth behind it
    /// (a support line or the reserve trench); outlines are ordered; and 200 thinks allocate nothing.</summary>
    [Fact]
    public void BaseLineOnTheInfluenceHull()
    {
        using var s = War(4, 2); Steps(s, 20); Hand(s, 1); Steps(s, 10 * ISimView.TicksPerSecond); var a = s.AideNow!;
        Assert.InRange(a.SideN, 6, 16);
        var sides = Enumerable.Range(0, a.WorkN).Where(j => a.WPart[j] == (byte)AideLinePart.Main && a.WState[j] != (byte)AideLine.Left).ToArray();
        Assert.True(sides.Select(j => a.WSide[j]).Distinct().Count() >= a.SideN / 2, $"only {sides.Length} side works for {a.SideN} sides");
        foreach (var j in sides) { var mx = (a.WAX[j] + a.WBX[j]) / 2; var mz = (a.WAZ[j] + a.WBZ[j]) / 2; Assert.True(s.EdgeDepth(mx, mz) < 0, $"side work {j} at {mx:0},{mz:0} lies {s.EdgeDepth(mx, mz):0} m inside the influence"); }
        Assert.Contains(Enumerable.Range(0, a.WorkN), j => a.WPart[j] is (byte)AideLinePart.Support or (byte)AideLinePart.Reserve);
        Assert.Contains(Enumerable.Range(0, a.WorkN), j => a.WPlannedAt[j] >= 0); // outlines ordered
        Assert.StartsWith("Base:", s.War.AideWhy);
        var brain = s.Brain(); brain.Think(); var was = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 200; i++) brain.Think(); var used = GC.GetAllocatedBytesForCurrentThread() - was;
        Assert.True(used == 0, $"{used} bytes over 200 thinks at the base");
    }

    /// <summary>Item 30: with the commander's squads posted, a man of one of them is driven by hand and fires 50 shots. His squad is the player's again; no other squad's post
    /// (what it was told, the dug mark aside) or role changes.</summary>
    [Fact]
    public void DrivenShotsChangeNoPost()
    {
        using var s = War(6, 0); Steps(s, 20); Hand(s, 2); Steps(s, 40 * ISimView.TicksPerSecond); var a = s.AideNow!;
        var mine = Groups(s).Where(g => g.Aide > 0 && g.Kind == GroupKind.Squad).ToArray(); Assert.True(mine.Length >= 4, "the commander has too few squads");
        var driven = mine[^1]; var b = (Body[])typeof(BattleSim).GetField("_b", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(s)!;
        var man = Enumerable.Range(0, b.Length).First(i => b[i].Group == driven.Number && b[i].Able && b[i].Side == Side.Humans && b[i].Role == Role.Rifleman && !b[i].Riding && b[i].Within < 0 && !b[i].Gone);
        var id = b[man].Id; s.Steer(new Steer(id, System.Numerics.Vector2.Zero, b[man].Yaw, 0, SteerKeys.None, 0, 0, 1)); s.Step();
        var told = mine.ToDictionary(g => g.Number, g => (a.Told[g.Number] & ~(1 << 24), a.Role[g.Number]));
        for (var shot = 0; shot < 50; shot++) for (var t = 0; t < 6; t++) { s.Steer(new Steer(id, System.Numerics.Vector2.Zero, b[man].Yaw, 0, t == 0 ? SteerKeys.Fire : t == 3 && b[man].Rounds == 0 ? SteerKeys.Reload : SteerKeys.None, 0, 0, 1)); s.Step(); }
        Assert.Equal(0, Groups(s).Single(g => g.Number == driven.Number).Aide);
        foreach (var g in mine) { if (g.Number == driven.Number) continue; Assert.Equal(told[g.Number], (a.Told[g.Number] & ~(1 << 24), a.Role[g.Number])); }
    }

    /// <summary>Owner's answer 8: 8 squads on Advance leave 2 at the base as its garrison; one squad alone advances.</summary>
    [Fact]
    public void AdvanceLeavesAGarrison()
    {
        using var s = War(8, 0); Steps(s, 20); Hand(s, 2); Steps(s, 10 * ISimView.TicksPerSecond); var a = s.AideNow!;
        var mine = Groups(s).Where(g => g.Aide > 0 && g.Kind == GroupKind.Squad).ToArray(); Assert.Equal(8, mine.Length);
        Assert.Equal(2, mine.Count(g => a.Role[g.Number] == (byte)AideRole.Garrison)); Assert.True(a.SideN > 0, "no base line for the garrison");
        using var one = War(1, 0); Steps(one, 20); Hand(one, 2); Steps(one, 10 * ISimView.TicksPerSecond); var g1 = Groups(one).Single(g => g.Kind == GroupKind.Squad);
        Assert.NotEqual((byte)AideRole.Garrison, one.AideNow!.Role[g1.Number]);
    }

    /// <summary>Item 11: a base work laid by the commander and then Deconstructed by the player is left, and nothing is laid there again.</summary>
    [Fact]
    public void DeconstructedBaseWorkIsNotRedone()
    {
        using var s = War(3, 2); Steps(s, 20); Hand(s, 1); var a = s.AideNow!; var j = -1;
        for (var t = 0; t < 120 && j < 0; t++) { Steps(s, ISimView.TicksPerSecond); for (var k = 0; k < a.WorkN && j < 0; k++) if (a.WBuilding[k] >= 0) j = k; }
        Assert.True(j >= 0, "no base work was laid"); var number = a.WBuilding[j]; float mx = (a.WAX[j] + a.WBX[j]) / 2, mz = (a.WAZ[j] + a.WBZ[j]) / 2;
        s.Give(new Order(OrderKind.Deconstruct, number)); s.Step(); Assert.Equal((byte)AideLine.Left, a.WState[j]);
        Steps(s, 60 * ISimView.TicksPerSecond);
        var again = Buildings(s).Where(x => x.Number != number && x.Long > 0 && !x.Ruin && MathF.Abs(x.X - mx) < 5 && MathF.Abs(x.Z - mz) < 5).ToArray();
        Assert.True(again.Length == 0, $"laid again: {again.Length}"); Assert.DoesNotContain(Enumerable.Range(0, a.WorkN), k => k != j && a.WState[k] != (byte)AideLine.Left && MathF.Abs((a.WAX[k] + a.WBX[k]) / 2 - mx) < 5 && MathF.Abs((a.WAZ[k] + a.WBZ[k]) / 2 - mz) < 5);
    }
}
