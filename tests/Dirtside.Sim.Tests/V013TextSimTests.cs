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

    /// <summary>#19: a place where we see an enemy standing is seen (the narrow circle), even where its very middle is hidden; enemies are never counted as seen at an unseen place;
    /// the aim never breaks.</summary>
    [Fact]
    public void SeenFollowsTheEnemyCount()
    {
        using var s = new BattleSim(new BattleSetup(5, 300, 200, BattleField.Barrows(5), 6) { Gathered = true }); for (var t = 0; t < 40; t++) s.Step();
        var g = new GroupInfo[200]; var n = s.CopyGroups(g.AsSpan()); var guns = g[..n].First(x => x.Kind == GroupKind.Howitzers).Number; var plain = 0; var hidden = 0; var b = Bodies(s);
        var watched = s.GetType().GetMethod("Watched", Any, [typeof(float), typeof(float)])!; bool Sees(float x, float z) => (bool)watched.Invoke(s, [x, z])!;
        for (var x = -140f; x <= 140; x += 5) for (var z = -90f; z <= 90; z += 5)
        {
            var f = s.Guess(new Order(OrderKind.Fire, guns, x, z - 10, x, z + 10)); Assert.True(float.IsFinite(f.Mark.Mid.X + f.Mark.Wide + f.Mark.Grow)); Assert.False(f.Enemies > 0 && !f.Seen, $"at {x}, {z}: {f.Enemies} enemies seen there, but the place is unseen");
            var r = MathF.Max(1, MathF.Min(f.Wide, f.Deep) / 2); var mid = f.Mark.Mid; if (!b.Any(o => o.Side == Side.Bugs && o.Alive && !o.Gone && Vector2.Distance(new(o.X, o.Z), mid) <= r && Sees(o.X, o.Z))) continue;
            plain++; if (!Sees(mid.X, mid.Y)) hidden++; Assert.True(f.Seen, $"at {x}, {z}: an enemy we see stands in the middle, but the place is unseen");
        }
        Assert.True(plain > 0 && hidden > 0, $"{plain} aims at a seen enemy, {hidden} of them with the middle hidden: the check proves nothing");
    }

    /// <summary>#35: the trench's card is its name and its time, nothing more.</summary>
    [Fact]
    public void TrenchCardIsPlain() => Assert.Equal("", BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()).Buildings.First(k => k.Name == "trench_line").Means);
}
