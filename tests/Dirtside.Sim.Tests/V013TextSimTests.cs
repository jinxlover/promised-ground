using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.3, track text: does-it-crash-or-break checks only, each seconds long. Each was seen failing once (docs/reports/v013-text.md).</summary>
public class V013TextSimTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static Body[] Bodies(BattleSim s) => (Body[])s.GetType().GetField("_b", Any)!.GetValue(s)!;

    /// <summary>#6: a bug that is hit, or at a man, says Fighting, never Resting; left alone again it no longer does.</summary>
    [Fact]
    public void AHitBugSaysFighting()
    {
        using var s = BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 1200, Squads: 1, Bugs: 600)); for (var t = 0; t < 10; t++) s.Step(); s.ShowAll = true; var b = Bodies(s);
        var i = Enumerable.Range(0, b.Length).First(k => b[k].Side == Side.Bugs && b[k].Alive && !b[k].Gone && s.InspectBug(b[k].Id).Health > 0);
        b[i].Hurt = 0; b[i].Threat = -1; b[i].Target = -1; b[i].Act = Act.Idle; Assert.NotEqual(BattleSim.BugFights, s.InspectBug(b[i].Id).Doing);
        b[i].Hurt = 1; Assert.Equal(BattleSim.BugFights, s.InspectBug(b[i].Id).Doing);
        b[i].Hurt = 0; b[i].Act = Act.Strike; Assert.Equal(BattleSim.BugFights, s.InspectBug(b[i].Id).Doing);
    }

    /// <summary>#19: wherever the guns are aimed, enemies counted as seen there mean the place is seen (one rule for both), and the aim never breaks.</summary>
    [Fact]
    public void SeenFollowsTheEnemyCount()
    {
        using var s = new BattleSim(new BattleSetup(5, 300, 200, BattleField.Barrows(5), 6) { Gathered = true }); for (var t = 0; t < 40; t++) s.Step();
        var g = new GroupInfo[200]; var n = s.CopyGroups(g.AsSpan()); var guns = g[..n].First(x => x.Kind == GroupKind.Howitzers).Number; var counted = 0;
        for (var x = -140f; x <= 140; x += 10) for (var z = -90f; z <= 90; z += 10)
        {
            var f = s.Guess(new Order(OrderKind.Fire, guns, x, z - 10, x, z + 10)); if (f.Enemies > 0) counted++;
            Assert.False(f.Enemies > 0 && !f.Seen, $"at {x}, {z}: {f.Enemies} enemies seen there, but the place is unseen"); Assert.True(float.IsFinite(f.Mark.Mid.X + f.Mark.Wide + f.Mark.Grow));
        }
        Assert.True(counted > 0, "no aim had an enemy in it: the check proves nothing");
    }

    /// <summary>#35: the trench's card is its name and its time, nothing more.</summary>
    [Fact]
    public void TrenchCardIsPlain() => Assert.Equal("", BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()).Buildings.First(k => k.Name == "trench_line").Means);
}
