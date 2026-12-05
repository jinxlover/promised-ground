using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, cover: the one cover score sees buildings, idle squads go into new cover (not under Hold), and the ghosts of a moving squad are its posts. "Does it work and not break" only.</summary>
public class B3CoverTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static Squad Soldiers(BattleSim s) => ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers);
    private static int Kind(BattleSim s, string name) { var k = s.BuildingKinds; return Enumerable.Range(0, k.Count).First(i => k[i].Name == name); }

    /// <summary>A trench line of so many metres through X, Z along yaw, dug at once.</summary>
    private static void Trench(BattleSim s, float x, float z, float yaw, float metres)
    {
        var t = (Structure)Call(s, "Place", Kind(s, "trench_line"), x, z, yaw, 0f)!; t.Long = metres; t.Built = 1; Call(s, "Lay", t);
    }

    /// <summary>A man looking at the back wall of a finished bunker, 1 m from it, is in high cover; on the same spot with no bunker, in the open.</summary>
    [Fact]
    public void BehindAFinishedBunkerIsHighCoverAndWithoutItOpen()
    {
        using var s = BattleSim.NewWar(7, Small); s.Building(s.War.Ours, out var ship); var g = (Footing)Field(s, "_g"); var d = s.BuildingKinds[Kind(s, "bunker")];
        float Cover(float x, float z) => (float)Call(s, "CoverAt", x, z, 0f)!; CoverLevel Level(float x, float z) => (CoverLevel)Call(s, "LevelOf", Cover(x, z), false)!;
        var at = Enumerable.Range(0, 200).Select(k => new Vector2(ship.X + 60 + k % 20 * 9, ship.Z + 60 + k / 20 * 9)).First(p => !g.Stuck(p.X, p.Y) && Cover(p.X, p.Y) < 0.1f); // a flat open spot
        Assert.Equal(CoverLevel.Open, Level(at.X, at.Y));
        Call(s, "Place", Kind(s, "bunker"), at.X, at.Y + d.HalfDeep + 1, 0f, 1f); // its back wall 1 m in front of him (he looks along +Z)
        Assert.Equal(CoverLevel.High, Level(at.X, at.Y));
    }

    /// <summary>An idle squad goes into a trench dug 15 m from it by itself; told Hold (H), it stays.</summary>
    [Fact]
    public void AnIdleSquadGoesIntoATrenchDugNearItButNotUnderHold()
    {
        int InTrench(bool hold)
        {
            using var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0))); var q = Soldiers(s); var b = Bodies(s); var g = (Footing)Field(s, "_g"); s.Building(s.War.Ours, out var ship);
            bool Clear(Vector2 p) { for (var x = -30; x <= 30; x += 3) for (var z = -30; z <= 30; z += 3) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
            var home = Enumerable.Range(0, 400).Select(k => new Vector2(ship.X, ship.Z) + (70 + k / 24 * 12) * new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24))).First(Clear); // open ground, nothing built near
            s.Give(new Order(OrderKind.Move, q.I, home.X, home.Y)); for (var i = 0; i < 20 * 90 && q.Order.ToString() != "Hold"; i++) s.Step(); Assert.Equal("Hold", q.Order.ToString());
            if (hold) s.Give(new Order(OrderKind.Hold, q.I)); for (var i = 0; i < 20 * 2; i++) s.Step();
            Trench(s, q.X + 15, q.Z, 0f, 24); for (var i = 0; i < 20 * 45; i++) s.Step(); // idleWait 6 s, the walk and the climb down, a little more
            return Enumerable.Range(q.First, q.Count).Count(i => b[i].Able && g.DugIn(b[i].X, b[i].Z)) * 100 / Math.Max(1, q.Able);
        }
        var idle = InTrench(false); Assert.True(idle >= 70, $"only {idle}% of the idle squad went into the trench"); Assert.Equal(0, InTrench(true));
    }

    /// <summary>The ghosts of a squad on its way (Shift) are the very posts it was given, and asking moves nothing.</summary>
    [Fact]
    public void WhereAMovingSquadWillStandIsItsPostsAndAskingChangesNothing()
    {
        using var s = BattleSim.NewWar(9, Small); var q = Soldiers(s); for (var i = 0; i < 40; i++) s.Step(); var go = new Order(OrderKind.Move, q.I, q.X + 90, q.Z + 30);
        var before = new PostGuess[32]; var n = s.CopyPosts(go, before); s.Give(go); var x = q.PostX.ToArray(); var z = q.PostZ.ToArray(); var yaw = q.PostYaw.ToArray();
        var going = new PostGuess[32]; var m = s.CopyGoing(q.I, going); Assert.Equal(n, m); Assert.True(m > 3);
        for (var k = 0; k < m; k++) { Assert.Equal(before[k].Body, going[k].Body); Assert.Equal(before[k].X, going[k].X, 3); Assert.Equal(before[k].Z, going[k].Z, 3); Assert.Equal(before[k].Yaw, going[k].Yaw, 3); Assert.Equal(before[k].Level, going[k].Level); }
        Assert.Equal(x, q.PostX); Assert.Equal(z, q.PostZ); Assert.Equal(yaw, q.PostYaw); Assert.Equal(0, s.CopyGoing(q.I, going.AsSpan(0, 0))); Assert.Equal(0, s.CopyGoing(-1, going)); Assert.Equal(0, s.CopyGoing(99999, going));
    }
}
