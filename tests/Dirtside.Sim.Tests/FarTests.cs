using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>The war on a whole planet: what is made on demand must be the same whoever asked first, far from the middle must be as good as the middle, and time run fast must be the same war.</summary>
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

    [Fact]
    public void AFightFarOutIsAFightAndTheSameOnAnyThreads()
    {
        (ulong, int, int, int) Play(int threads, float x, float z) { using var s = BattleSim.NewWar(11, Whole, null, threads); Meet(s, x, z); for (var i = 0; i < 1200; i++) s.Step(); return (s.Hash(), s.Tally.BugsLost, s.Tally.StuckBugs + s.Tally.StuckMen, s.Tally.Shots); }
        var far = Play(1, 14500, -14600); Assert.Equal(far, Play(4, 14500, -14600)); var near = Play(4, 500, 400); Assert.True(far.Item2 > 60 && near.Item2 > 60, $"{far} far out, {near} near the middle"); Assert.InRange(far.Item3, 0, 10);
    }

    /// <summary>Pages of ground are let go and made again, by whoever asks: never another height, wall or way.</summary>
    [Fact]
    public void GroundMadeAgainIsTheSameGround()
    {
        var d = BattleData.Load(); var f = Battle.Planet.Field(5, Whole, d); var one = new Footing(f); var land = f.Land!; var block = new Block("x", 707, 333, 0.4f, 9, 5, 6); one.Stand(block, true, 3); for (var i = 0; i < 40; i++) { one.Walk(700 + i * 5, 300 + i * 3); one.Crater(700 + i * 4.3f, 320 + i * 2.1f, 1 + i % 3); } one.Mound(690, 310, 3, 1.2f);
        var two = new Footing(f); two.Stand(new Block("y", 500, 333, 0, 5, 5, 5), true, 2); two.Stand(block, true, 3); two.Stand(new Block("y", 500, 333, 0, 5, 5, 5), false, 2); void Same(string when) { for (var z = 620; z >= 250; z -= 3) for (var x = 660.3f; x < 900; x += 2.7f) { Assert.Equal(one.Walk(x, z), two.Walk(x, z)); Assert.Equal(one.Top(x, z), two.Top(x, z)); Assert.Equal(one.Stuck(x, z), two.Stuck(x, z)); Assert.Equal(one.OwnerAt(x, z), two.OwnerAt(x, z)); } Assert.True(one.Stuck(707, 333), when); Assert.Equal(one.Way(690, 333, 725, 335, out var a, out _), two.Way(690, 333, 725, 335, out var b, out _)); Assert.Equal(a, b); }
        Same("made in another order"); var made = one.PagesMade; for (var t = 0; t < 64 * 40; t++) one.Tidy(t); Assert.Equal(0, one.PagesLive); Same("made again"); Assert.True(one.PagesMade > made); for (var x = 700; x < 800; x += 4) Assert.InRange(one.Walk(x, 330) - land.Roofed(x, 330), -0.25, 0.25);
    }

    [Fact]
    public void TimeRunFastIsTheSameWarAndStopsForAFight()
    {
        static void Tell(BattleSim s) { s.Building(s.War.Ours, out var ship); s.Do(new Cheat(CheatKind.Put, Put(s, "Bugs, mixed"), 40, ship.X - 900, ship.Z)); s.Give(new Order(OrderKind.Attack, 0, ship.X - 900, ship.Z)); s.Give(new Order(OrderKind.Move, 1, ship.X - 400, ship.Z + 2500)); }
        using var a = BattleSim.NewWar(4, Whole, null, 3); using var b = BattleSim.NewWar(4, Whole, null, 2); Tell(a); Tell(b); var why = ""; var happened = 0; while (a.Tick < 6000) { var n = a.Run(40, out why); Assert.InRange(n, 1, 40); if (why != "") break; } Assert.NotEqual("", why); Assert.InRange(a.Tick, 100, 5999); Assert.Equal(0, a.Tally.MenLost); Assert.InRange(a.Tally.Shots, 0, 30);
        while (b.Tick < a.Tick) { b.Step(); foreach (ref readonly var h in b.Happenings) if (h.Kind == HappeningKind.Shot) happened++; } Assert.Equal(b.Hash(), a.Hash()); Assert.Equal(b.Bodies.Length, a.Bodies.Length); for (var i = 0; i < 300; i++) { a.Run(1, out _); b.Step(); } Assert.Equal(b.Hash(), a.Hash()); Assert.True(a.Tally.Shots > 0);
    }

    [Fact]
    public void ASquadSentFarRidesAndOneAttackedGetsOut()
    {
        using var s = BattleSim.NewWar(8, Whole with { Bugs = 0 }, null, 3); s.Building(s.War.Ours, out var ship); float x = ship.X - 300, z = ship.Z + 2600; s.Give(new Order(OrderKind.Move, 0, x, z)); s.Give(new Order(OrderKind.Attack, 1, x + 60, z)); var rode = false; var t = 0; for (; t < 20 * 900; t++) { s.Step(); var g = Groups(s).First(g => g.Number == 0); rode |= g.Doing == "Riding"; if (g.Doing == "Holding") break; }
        Assert.True(rode, "nobody rode"); Assert.InRange(t / 20, 120, 480); var walker = Groups(s).First(g => g.Number == 1); Assert.True(Math.Abs(walker.Z - z) > 300, "the walkers are as fast as the truck"); foreach (ref readonly var b in s.Bodies) Assert.False(b.Act == Act.Ride); Assert.Contains(Groups(s), g => g.Number == 0 && g.Able == 11);
        // Back again, and the truck is destroyed on the way: they are on the ground beside it, some hurt, and go on.
        s.Give(new Order(OrderKind.Move, 0, ship.X - 100, ship.Z)); var riding = 0; for (t = 0; t < 20 * 300 && riding < 11; t++) { s.Step(); riding = 0; foreach (ref readonly var b in s.Bodies) if (b.Act == Act.Ride) riding++; } if (riding == 0) return; for (t = 0; t < 400; t++) s.Step();
        BodyView truck = default; foreach (ref readonly var b in s.Bodies) if (b.Act == Act.Ride) { var c = b.Carrier; foreach (ref readonly var k in s.Bodies) if (k.Id == c) truck = k; break; } if (truck.Id == 0) return; s.Do(new Cheat(CheatKind.Burst, X: (float)truck.X, Z: (float)truck.Z, Size: 12)); for (t = 0; t < 30; t++) s.Step(); foreach (ref readonly var b in s.Bodies) Assert.False(b.Act == Act.Ride);
    }

    /// <summary>A whole planet, saved while long ways are being worked out, trucks fetch squads and a fight goes on far out: it goes on as if nothing had been, on any number of threads.</summary>
    [Fact]
    public void AWarOnAPlanetComesBackFromItsSave()
    {
        using var a = BattleSim.NewWar(9, Whole, null, 4); a.Building(a.War.Ours, out var ship); a.Building(a.War.Theirs, out var hive); float wx = (hive.X - ship.X) / 18, wz = (hive.Z - ship.Z) / 18; for (var k = 0; k < 4; k++) a.Give(new Order(k % 2 == 0 ? OrderKind.Move : OrderKind.Attack, k, ship.X + wx * (3 + k), ship.Z + wz * (3 + k)));
        Meet(a, ship.X + wx * 2, ship.Z + wz * 2); a.Give(new Order(OrderKind.Attack, a.FirstHousehold, ship.X, ship.Z)); var file = Path.Combine(Path.GetTempPath(), $"dirtside {Guid.NewGuid():N}.war"); try
        {
            // At once, in the middle of the first maps, in the fight, long after.
            foreach (var (steps, on) in (ReadOnlySpan<(int, int)>)[(1, 1), (2, 10), (37, 2), (600, 1), (3000, 4)])
            {
                for (var i = 0; i < steps; i++) a.Step(); WarSave.Take(a, new SaveInfo("t", "own", default, 1, "", "")).Write(file); using var b = WarSave.Load(file, on); Assert.Equal(a.Hash(), b.Hash()); Assert.Empty(b.DiffersFrom(a)); for (var i = 0; i < 400; i++) { a.Step(); b.Step(); } Assert.Empty(b.DiffersFrom(a)); Assert.Equal(a.Hash(), b.Hash());
            }
            Assert.True(a.Tally.BugsLost > 20 && a.Tally.Shots > 500, "nobody fought"); Assert.NotNull(a.Map);
        }
        finally { File.Delete(file); }
    }
}
