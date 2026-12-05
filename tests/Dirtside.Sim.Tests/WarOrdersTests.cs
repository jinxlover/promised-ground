using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Track hands, second run: the orders of CONTROLS.md in the rules. The queue, Stop, Face, Post and the ghosts that tell the truth, for squads and the gun truck.</summary>
public class WarOrdersTests
{
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static BattleSim Quiet(int squads = 1, int threads = 0) => BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 120), With(("war.start.engineers", 0), ("war.start.mortars", 0), ("war.start.howitzers", 0), ("war.steady.landed", 0), ("war.builders.kit", 0)), threads); // join: no squad engineer heaping banks, which would walk him away from his ghost after builders.digAfter
    private static GroupInfo[] Ours(BattleSim s) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].Where(v => v.Kind == GroupKind.Squad && v.Side == Side.Humans && v.Able > 0).ToArray(); }
    private static GroupInfo Group(BattleSim s, int number) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].First(v => v.Number == number); }
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }
    private static Vector2 At(in GroupInfo g) => new(g.X, g.Z);
    private static List<BodyView> Men(BattleSim s, int group) { var l = new List<BodyView>(); foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Humans && b.Act is not (Act.Dead or Act.Wounded) && s.GroupOf(b.Id) == group) l.Add(b); return l; }
    /// <summary>Steps until the group stands (its order is over) and a little more, or fails.</summary>
    private static void Arrive(BattleSim s, int group, int most = 3000) { for (var i = 0; i < most; i++) { s.Step(); if (i > 40 && i % 20 == 0 && Group(s, group).Doing is "Holding" or "Firing") { for (var k = 0; k < 800 && Men(s, group).Any(b => b.Act is Act.Walk or Act.Run); k++) s.Step(); Steps(s, 40); return; } } Assert.Fail($"group {group + 1} never got there: {Group(s, group).Doing}"); }

    /// <summary>Shift: one order after another. They go to A, then B, then C, and the queue shows what waits.</summary>
    [Fact]
    public void TheQueueIsCarriedOutInOrder()
    {
        using var s = Quiet(); Steps(s, 20); var g = Ours(s)[0]; var from = At(g); Vector2 a = from + new Vector2(40, 0), b = from + new Vector2(40, 40), c = from + new Vector2(0, 40);
        s.Give(new Order(OrderKind.Move, g.Number, a.X, a.Y)); s.Give(new Order(OrderKind.Move, g.Number, b.X, b.Y, Then: true)); s.Give(new Order(OrderKind.Move, g.Number, c.X, c.Y, Then: true));
        var queue = new Order[8]; Assert.Equal(2, s.CopyQueue(g.Number, queue)); Assert.Equal(b.X, queue[0].X);
        var seen = new List<char>(); for (var i = 0; i < 6000 && seen.Count < 3; i++)
        {
            s.Step(); var at = At(Group(s, g.Number)); foreach (var (p, name) in new[] { (a, 'A'), (b, 'B'), (c, 'C') }) if (Vector2.Distance(at, p) < 6 && (seen.Count == 0 || seen[^1] != name) && !seen.Contains(name)) seen.Add(name);
        }
        Assert.Equal("ABC", new string(seen.ToArray())); Assert.Equal(0, s.CopyQueue(g.Number, queue));
        // Eight wait at most; a ninth is not taken.
        s.Give(new Order(OrderKind.Move, g.Number, a.X, a.Y)); for (var i = 0; i < 10; i++) s.Give(new Order(OrderKind.Move, g.Number, a.X + i, a.Y, Then: true)); Assert.Equal(BattleSim.QueueMost, s.CopyQueue(g.Number, queue));
    }

    /// <summary>The same orders, with ghosts and a queue, give the same war on one thread and on four.</summary>
    [Fact]
    public void TheSameOrdersGiveTheSameWarOnAnyThreads()
    {
        ulong Play(int threads)
        {
            using var s = Quiet(3, threads); Steps(s, 40); var all = Ours(s).Take(3).ToArray(); var mid = all.Aggregate(Vector2.Zero, (m, g) => m + At(g)) / all.Length; Vector2 a = mid + new Vector2(50, -30), b = mid + new Vector2(50, 30);
            var orders = all.Select(g => new Order(OrderKind.Move, g.Number, a.X, a.Y, b.X, b.Y, What: 1)).ToArray(); var ghosts = new PostGuess[512]; var n = s.CopyPosts(orders, ghosts); var at = 0;
            foreach (var o in orders) { var men = 0; while (at < n && s.GroupOf(ghosts[at].Body) == o.Group) { var p = ghosts[at++]; s.Give(new Order(OrderKind.Post, o.Group, p.X, p.Z, p.X, p.Z + 1, What: men++)); } s.Give(o); s.Give(new Order(OrderKind.Patrol, o.Group, mid.X, mid.Y, Then: true)); }
            s.Give(new Order(OrderKind.Face, all[0].Number, mid.X, mid.Y - 50, Then: true)); Steps(s, 900); s.Give(new Order(OrderKind.Stop, all[1].Number)); Steps(s, 200); return s.Hash();
        }
        Assert.Equal(Play(1), Play(4));
    }

    /// <summary>S: every order dropped, what waits too, and they halt where they stand.</summary>
    [Fact]
    public void StopDropsEverythingAndHalts()
    {
        using var s = Quiet(); Steps(s, 20); var g = Ours(s)[0]; var far = At(g) + new Vector2(300, 0);
        s.Give(new Order(OrderKind.Move, g.Number, far.X, far.Y)); s.Give(new Order(OrderKind.Patrol, g.Number, far.X, far.Y + 50, Then: true)); Steps(s, 100); var walked = At(Group(s, g.Number)); Assert.True(Vector2.Distance(walked, At(g)) > 10, "they never set out");
        s.Give(new Order(OrderKind.Stop, g.Number)); var queue = new Order[8]; Assert.Equal(0, s.CopyQueue(g.Number, queue)); var then = Men(s, g.Number).ToDictionary(b => b.Id, b => new Vector2((float)b.X, (float)b.Z));
        Steps(s, 200); var now = Group(s, g.Number); Assert.True(now.Doing is "Holding" or "Firing", now.Doing); foreach (var b in Men(s, g.Number)) Assert.True(Vector2.Distance(then[b.Id], new((float)b.X, (float)b.Z)) < 2.5f, $"a man walked on {Vector2.Distance(then[b.Id], new((float)b.X, (float)b.Z)):0.0} m after Stop");
    }

    /// <summary>Face: they turn on the spot to look there. Nobody leaves his place.</summary>
    [Fact]
    public void FaceTurnsThemOnTheSpot()
    {
        using var s = Quiet(); Steps(s, 60); var g = Ours(s)[0]; var then = Men(s, g.Number).ToDictionary(b => b.Id, b => new Vector2((float)b.X, (float)b.Z));
        foreach (var to in new[] { new Vector2(0, 50), new Vector2(-50, 0) })
        {
            var look = At(g) + to; s.Give(new Order(OrderKind.Face, g.Number, look.X, look.Y)); Steps(s, 200); var want = MathF.Atan2(to.X, to.Y);
            foreach (var b in Men(s, g.Number)) { var off = MathF.Abs(MathF.IEEERemainder(b.Yaw - want, 2 * MathF.PI)); Assert.True(off < 0.35f, $"a man looks {b.Yaw:0.00}, not {want:0.00}"); Assert.True(Vector2.Distance(then[b.Id], new((float)b.X, (float)b.Z)) < 2, "a man left his place"); }
        }
    }

    /// <summary>The check of CONTROLS.md 6: give an order in a quiet war and compare every soldier with his ghost. Three squads on one drawn line, then one in a ring: the hands send Post for each man, then the order.</summary>
    [Fact]
    public void EverySoldierStandsWhereHisGhostStood()
    {
        using var s = Quiet(3); Steps(s, 40); var all = Ours(s).Where(g => g.Kind == GroupKind.Squad).Take(3).ToArray(); Assert.Equal(3, all.Length); var mid = all.Aggregate(Vector2.Zero, (m, g) => m + At(g)) / all.Length;
        Vector2 a = mid + new Vector2(60, -40), b = mid + new Vector2(60, 40); var orders = all.Select(g => new Order(OrderKind.Move, g.Number, a.X, a.Y, b.X, b.Y, What: 1)).ToArray();
        Check(s, orders, all.Select(g => g.Number).ToArray());
        var ring = new[] { new Order(OrderKind.Move, all[0].Number, mid.X - 40, mid.Y, Shape: Formation.Ring) }; Check(s, ring, [all[0].Number]);
        var column = new[] { new Order(OrderKind.Move, all[1].Number, mid.X - 40, mid.Y + 60, Shape: Formation.Column) }; Check(s, column, [all[1].Number]);
    }

    private static void Check(BattleSim s, Order[] orders, int[] groups)
    {
        var ghosts = new PostGuess[512]; var n = s.CopyPosts(orders, ghosts); Assert.True(n >= groups.Length * 4, $"only {n} ghosts");
        for (var i = 0; i < n; i++) for (var j = i + 1; j < n; j++) Assert.True(Vector2.Distance(new(ghosts[i].X, ghosts[i].Z), new(ghosts[j].X, ghosts[j].Z)) > 0.9f, "two ghosts share one place");
        var again = new PostGuess[512]; Assert.Equal(n, s.CopyPosts(orders, again)); Assert.True(ghosts.AsSpan(0, n).SequenceEqual(again.AsSpan(0, n)), "asking twice gave two answers: asking changed something");
        // What the hands send: each man's place, then the order.
        var at = 0; foreach (var o in orders) { var men = 0; while (at < n && s.GroupOf(ghosts[at].Body) == o.Group) { var p = ghosts[at++]; s.Give(new Order(OrderKind.Post, o.Group, p.X, p.Z, p.X + MathF.Sin(p.Yaw), p.Z + MathF.Cos(p.Yaw), What: men++)); } s.Give(o); }
        foreach (var g in groups) Arrive(s, g);
        var worst = 0f; for (var i = 0; i < n; i++) { var ghost = ghosts[i]; BodyView? man = null; foreach (ref readonly var b in s.Bodies) if (b.Id == ghost.Body) man = b; Assert.True(man is not null, "a man is gone"); var d = Vector2.Distance(new(ghost.X, ghost.Z), new((float)man!.Value.X, (float)man.Value.Z)); worst = MathF.Max(worst, d); Assert.True(d < 1.6f, $"a man stands {d:0.0} m from his ghost: {man.Value.Act}, at {man.Value.X:0.0},{man.Value.Z:0.0}, ghost {ghost.X:0.0},{ghost.Z:0.0}, {orders[0].Shape}, group {Group(s, s.GroupOf(ghost.Body)).Doing}"); }
        Console.WriteLine($"{n} men, each at most {worst:0.00} m from his ghost");
    }

    /// <summary>The gun truck takes the same orders: a queue, then Stop. Its gunner looks and shoots from up on the truck.</summary>
    [Fact]
    public void TheGunTruckTakesEveryOrderAndShootsFromUpOnIt()
    {
        using var s = BattleSim.NewWar(7, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 600), With(("war.start.iron", 400), ("war.start.copper", 200), ("war.armed.most", 2), ("war.start.mortars", 0), ("war.start.howitzers", 0), ("war.start.engineers", 0)));
        s.Building(s.War.Ours, out var ship); s.Building(s.War.Theirs, out var hive); var works = (Structure)typeof(BattleSim).GetMethod("Place", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, [WarTests.Kind(s, "gun_works"), ship.X - 60, ship.Z - 85, 0f, 1f])!;
        s.Give(new Order(OrderKind.Switch, works.Number, What: s.Recipes.First(r => r.Shown == "Gun truck").Number)); typeof(BattleSim).GetMethod("RaiseArmed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, [works]); Steps(s, 40);
        var g = new GroupInfo[512]; var n0 = s.CopyGroups(g); var v = g[..n0].First(x => x.Kind == GroupKind.Vehicle); var from = At(v);
        float dx = hive.X - ship.X, dz = hive.Z - ship.Z, l = MathF.Sqrt(dx * dx + dz * dz); var side = new Vector2(-dz / l, dx / l); Vector2 a = from + side * 60, b = a + new Vector2(dx / l, dz / l) * 40;
        s.Give(new Order(OrderKind.Move, v.Number, a.X, a.Y)); s.Give(new Order(OrderKind.Move, v.Number, b.X, b.Y, Then: true)); var reachedA = false; for (var i = 0; i < 3000; i++) { s.Step(); var at = At(Group(s, v.Number)); reachedA |= Vector2.Distance(at, a) < 12; if (reachedA && Vector2.Distance(at, b) < 12) break; }
        Assert.True(reachedA, "it never went to the first place"); Assert.True(Vector2.Distance(At(Group(s, v.Number)), b) < 12, $"it never went on to the second: {At(Group(s, v.Number))}, wanted {b}");
        var far = b + side * 300; s.Give(new Order(OrderKind.Move, v.Number, far.X, far.Y)); Steps(s, 60); s.Give(new Order(OrderKind.Stop, v.Number)); var stopped = At(Group(s, v.Number)); Steps(s, 200); Assert.True(Vector2.Distance(At(Group(s, v.Number)), stopped) < 8, "it drove on after Stop");
        // Bugs walk at it: the gunner's rounds leave from up on the truck, not from a man's height on the ground.
        var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs); var here = At(Group(s, v.Number)); s.Do(new Cheat(CheatKind.Put, kind, 8, here.X + 90, here.Y)); s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Step();
        var all = new GroupInfo[512]; var n = s.CopyGroups(all); var house = all[..n].Where(x => x.Kind == GroupKind.Household && x.Able > 0).OrderBy(x => Vector2.Distance(At(x), here + new Vector2(90, 0))).First(); s.Give(new Order(OrderKind.Move, house.Number, here.X, here.Y));
        var crew = Men(s, v.Number).Select(m => m.Id).ToHashSet(); float lift = -1; for (var t = 0; t < 3000 && lift < 0; t++) { s.Step(); foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Shot && crew.Contains(h.Body)) { lift = h.Lift; break; } }
        Assert.True(lift > 0, "the gunner never fired"); Console.WriteLine($"The gunner fires from {lift:0.00} m"); Assert.True(lift > 2.0f, $"he fires from {lift:0.00} m, as if on the ground");
    }
}
