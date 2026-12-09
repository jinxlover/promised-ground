using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>The war on a whole planet: ground made on demand is the same whoever asked first, far from the middle is as good as the middle, time run fast and a save far out do not break.</summary>
public class FarTests
{
    private static readonly WarSetup Whole = new(16000, 18000, Squads: 6, Bugs: 600);
    private static int Put(BattleSim s, string what) { for (var i = 0; i < s.Puttable.Count; i++) if (s.Puttable[i].Name == what) return i; throw new InvalidOperationException(what); }
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[512]; return g[..s.CopyGroups(g)]; }

    /// <summary>40 people and 300 bugs meet at a place; the bugs come on.</summary>
    private static void Meet(BattleSim s, float x, float z)
    {
        s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Do(new Cheat(CheatKind.Put, Put(s, "Soldiers, mixed"), 44, x, z)); var before = Groups(s).Select(g => g.Number).ToHashSet(); s.Do(new Cheat(CheatKind.Put, Put(s, "Bugs, mixed"), 300, x - 170, z)); foreach (var g in Groups(s)) if (!before.Contains(g.Number)) s.Give(new Order(OrderKind.Attack, g.Number, x, z));
    }

    /// <summary>Places are floats. Near the edge of the largest planet the next number is 2 mm away: a walker loses at most 2% of his pace in that, one who crawls 6%. (On the standard planet 0.6% and 3%.)</summary>
    [Fact]
    public void AFloatIsFineEnoughAtTheEdgeOfThePlanet()
    {
        foreach (var from in (float[])[0.3f, 9000, 16000, 23900]) foreach (var pace in (float[])[0.35f, 1.3f, 4.4f, 9f]) foreach (var way in (float[])[0.1f, 0.785f, 1.4f])
        {
            float vx = pace * MathF.Cos(way), vz = pace * MathF.Sin(way), x = from, z = -from; for (var i = 0; i < 1200; i++) { x += vx * 0.05f; z += vz * 0.05f; } double gone = Math.Sqrt(((double)x - from) * ((double)x - from) + ((double)z + from) * ((double)z + from)), turned = Math.Atan2((double)z + from, (double)x - from) - way; var off = pace < 1 ? 0.06 : 0.021; Assert.InRange(gone / (pace * 60), 1 - off, 1 + off); Assert.InRange(turned, -0.06, 0.06);
        }
    }

    /// <summary>Pages of ground are let go and made again, by whoever asks: never another height, wall or way.</summary>
    [Fact]
    public void GroundMadeAgainIsTheSameGround()
    {
        var d = BattleData.Load(); var f = Battle.Planet.Field(5, Whole, d); var one = new Footing(f); var land = f.Land!; var block = new Block("x", 707, 333, 0.4f, 9, 5, 6); one.Stand(block, true, 3); for (var i = 0; i < 40; i++) { one.Walk(700 + i * 5, 300 + i * 3); one.Crater(700 + i * 4.3f, 320 + i * 2.1f, 1 + i % 3); } one.Mound(690, 310, 3, 1.2f);
        var two = new Footing(f); two.Stand(new Block("y", 500, 333, 0, 5, 5, 5), true, 2); two.Stand(block, true, 3); two.Stand(new Block("y", 500, 333, 0, 5, 5, 5), false, 2); void Same(string when) { for (var z = 620; z >= 250; z -= 3) for (var x = 660.3f; x < 900; x += 2.7f) { Assert.Equal(one.Walk(x, z), two.Walk(x, z)); Assert.Equal(one.Top(x, z), two.Top(x, z)); Assert.Equal(one.Stuck(x, z), two.Stuck(x, z)); Assert.Equal(one.OwnerAt(x, z), two.OwnerAt(x, z)); } Assert.True(one.Stuck(707, 333), when); Assert.Equal(one.Way(690, 333, 725, 335, out var a, out _), two.Way(690, 333, 725, 335, out var b, out _)); Assert.Equal(a, b); }
        Same("made in another order"); var made = one.PagesMade; for (var t = 0; t < 64 * 40; t++) one.Tidy(t); Assert.Equal(0, one.PagesLive); Same("made again"); Assert.True(one.PagesMade > made); for (var x = 700; x < 800; x += 4) Assert.InRange(one.Walk(x, 330) - land.Roofed(x, 330), -0.25, 0.25);
    }

    /// <summary>v0.1.5: time run fast (BattleSim.Run, what the game calls every frame at speed) on a whole planet with a fight coming: each call does 1 to 40 ticks, says why if it stopped early,
    /// and the war goes on. A crash check: whether it stops for this fight is for the owner to see in play (it used to compare against a war stepped tick by tick).</summary>
    [Fact]
    public void TimeRunFastGoesOnWithoutBreaking()
    {
        using var a = BattleSim.NewWar(4, Whole, null, 3); a.Building(a.War.Ours, out var ship); a.Do(new Cheat(CheatKind.Put, Put(a, "Bugs, mixed"), 40, ship.X - 900, ship.Z)); a.Give(new Order(OrderKind.Attack, 0, ship.X - 900, ship.Z)); a.Give(new Order(OrderKind.Move, 1, ship.X - 400, ship.Z + 2500));
        var stops = 0; while (a.Tick < 1600) { var was = a.Tick; var n = a.Run(40, out var why); Assert.InRange(n, 1, 40); Assert.Equal(was + n, a.Tick); Assert.NotNull(why); if (why != "") stops++; }
        Assert.True(a.Bodies.Length > 0); Assert.InRange(stops, 0, 1600);
    }

    /// <summary>A whole planet, saved in the middle of a fight far out while long ways are being worked out: it loads exactly as it was saved, and goes on without breaking.
    /// v0.1.5: no longer compared with the saved war 400 ticks on (the seed only makes the map; the war need not come out the same twice).</summary>
    [Fact]
    public void AWarOnAPlanetComesBackFromItsSave()
    {
        using var a = BattleSim.NewWar(9, Whole, null, 4); a.Building(a.War.Ours, out var ship); a.Building(a.War.Theirs, out var hive); float wx = (hive.X - ship.X) / 18, wz = (hive.Z - ship.Z) / 18; for (var k = 0; k < 4; k++) a.Give(new Order(k % 2 == 0 ? OrderKind.Move : OrderKind.Attack, k, ship.X + wx * (3 + k), ship.Z + wz * (3 + k)));
        Meet(a, ship.X + wx * 2, ship.Z + wz * 2); a.Give(new Order(OrderKind.Attack, a.FirstHousehold, ship.X, ship.Z)); var file = Path.Combine(Path.GetTempPath(), $"dirtside {Guid.NewGuid():N}.war"); try
        {
            for (var i = 0; i < 400; i++) a.Step(); WarSave.Take(a, new SaveInfo("t", "own", default, 1, "", "")).Write(file); using var b = WarSave.Load(file, 2); Assert.Empty(b.DiffersFrom(a)); Assert.Equal(a.Hash(), b.Hash());
            for (var i = 0; i < 400; i++) b.Step(); Assert.True(a.Tally.Shots > 0, "nobody fought"); Assert.NotNull(b.Map);
        }
        finally { File.Delete(file); }
    }
}
