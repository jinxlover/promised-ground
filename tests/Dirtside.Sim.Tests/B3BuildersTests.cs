using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, track builders (items 12, 8, 22): Engineers stacking on one building, the meeting point on a building, the Plough. Code checks only, nothing about balance.</summary>
public class B3BuildersTests
{
    private static BattleSim War(int engineers, params (string, float)[] more)
    {
        var n = new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0, ["war.start.iron"] = 400, ["war.start.copper"] = 200, ["war.start.food"] = 200 };
        foreach (var (k, v) in more) n[k] = v; return BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 60, Works: false), BattleNumbers.Own(0, 0).Make(n));
    }
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(o)!;
    private static Structure Place(BattleSim s, string kind, float x, float z, float built) => (Structure)typeof(BattleSim).GetMethod("Place", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(s, [WarTests.Kind(s, kind), x, z, 0f, built])!;
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }
    private static int Make(BattleSim s, string name) => s.Makes.First(m => m.Name == name).Number;

    /// <summary>The owner's table: 1 squad 100%, 2 150%, 3 200%, 4 250%, and no more after 4. Half a team (men lost) counts half.</summary>
    [Fact]
    public void GainTable()
    {
        using var s = War(0); float[] teams = [0.5f, 1, 2, 3, 4, 6], want = [0.5f, 1, 1.5f, 2, 2.5f, 2.5f];
        for (var k = 0; k < teams.Length; k++) Assert.True(MathF.Abs(s.Gain(teams[k]) - want[k]) < 1e-4f, $"{teams[k]} teams build as {s.Gain(teams[k])}, not {want[k]}");
    }

    /// <summary>6 idle Engineer squads and 2 outlines, one nearer: 4 take the nearer, the other 2 go to the one nobody is on.</summary>
    [Fact]
    public void SixTeamsSplitFourAndTwo()
    {
        using var s = War(6); s.Building(s.War.Ours, out var ship); var near = Place(s, "depot", ship.X - 70, ship.Z - 60, 0); var far = Place(s, "depot", ship.X - 70, ship.Z + 140, 0);
        Steps(s, 2 * ISimView.TicksPerSecond); var squads = Field<Squad[]>(s, "_squads");
        int On(Structure b) => squads.Count(q => q.Trade == Trade.Engineers && q.Able > 0 && q.Site == b.Number);
        Assert.True(On(near) == 4 && On(far) == 2, $"{On(near)} squads on the nearer outline and {On(far)} on the other");
    }

    /// <summary>Before "Research: Plough" the ship won't take one. Known, it makes one with its crew aboard; alone it digs a 100 m trench line; a nest put 50 m from it sends it back.</summary>
    [Fact]
    public void PloughLockedThenDigsAndBacksOff()
    {
        using var s = War(0, ("war.makes.plough.seconds", 1)); s.Building(s.War.Ours, out var ship); var into = new QueueNow[8];
        s.Give(new Order(OrderKind.Make, ship.Number, What: Make(s, "plough"))); Assert.Equal(0, s.CopyQueue(ship.Number, into));
        Field<WarState>(s, "_w").Known.Add("steelmaking"); Field<WarState>(s, "_w").Known.Add("ploughs"); Field<WarState>(s, "_w").Ship.Has[(int)Good.Steel] += 30; /* v0.1.1 (A5): it costs steel */ s.Give(new Order(OrderKind.Make, ship.Number, What: Make(s, "plough")));
        GroupInfo? p = null; var g = new GroupInfo[512]; for (var i = 0; i < 400 && p is null; i++) { s.Step(); var n = s.CopyGroups(g); for (var k = 0; k < n; k++) if (g[k].Kind == GroupKind.Plough && g[k].Able > 0) p = g[k]; }
        Assert.True(p is not null, "no Plough was made"); var q = Field<Squad[]>(s, "_squads")[p.Value.Number]; var b = Field<Body[]>(s, "_b"); Assert.True(q.Truck >= 0, "it has no machine");
        Assert.Equal("plough", s.Kinds[b[q.Truck].Kind].Name);

        var line = Place(s, "trench_line", ship.X - 120, ship.Z + 90, 0); line.Long = 100; line.Yaw = MathF.PI / 2; // along +X, from x - 50 to x + 50
        for (var i = 0; i < 400 * ISimView.TicksPerSecond && line.Built < 1; i++) s.Step();
        Assert.True(line.Built >= 1, $"the line is {line.Built:P0} dug; the Plough at {b[q.Truck].X:0},{b[q.Truck].Z:0}, line from {line.X - 50:0},{line.Z:0}");

        var at = (b[q.Truck].X, b[q.Truck].Z); var nest = Place(s, "bug_burrow", at.X, at.Z - 50, 1); Steps(s, 15 * ISimView.TicksPerSecond);
        float dx = b[q.Truck].X - nest.X, dz = b[q.Truck].Z - nest.Z; var now = MathF.Sqrt(dx * dx + dz * dz);
        var g2 = new GroupInfo[512]; var n2 = s.CopyGroups(g2); var doing = g2[..n2].First(x => x.Number == p.Value.Number).Doing;
        Assert.True(now > 70 && doing == "Bugs near: backing off", $"the Plough is {now:0} m from the nest, \"{doing}\"");
    }

    /// <summary>The ship's meeting point on our bunker: a new squad is told to go into it (Move What 2, at the bunker). The bunker taken down: the next goes to where it stood, and the player is told.</summary>
    [Fact]
    public void RallyOnABunkerThenItIsGone()
    {
        using var s = War(0, ("war.makes.squad.seconds", 1), ("war.start.workers", 6)); s.Building(s.War.Ours, out var ship); var bunker = Place(s, "bunker", ship.X - 90, ship.Z + 70, 1);
        s.Give(new Order(OrderKind.Rally, ship.Number, bunker.X + 3, bunker.Z, What: bunker.Number + 1)); s.Building(ship.Number, out var now); Assert.Equal(bunker.Number, now.RallyOn);
        var squads = Field<Squad[]>(s, "_squads"); var seen = new HashSet<int>(); Squad? New() => squads.FirstOrDefault(q => q.Trade == Trade.Soldiers && q.Able > 0 && q.Used > 0 && !seen.Contains(q.I));
        Squad? Wait() { s.Give(new Order(OrderKind.Make, ship.Number, What: Make(s, "squad"))); Squad? q = null; for (var i = 0; i < 600 && q is null; i++) { s.Step(); q = New(); } if (q is not null) seen.Add(q.I); return q; }
        var first = Wait(); Assert.NotNull(first);
        Assert.True(first.Enter == bunker.Number || MathF.Abs(first.GoX - bunker.X) < 1 && MathF.Abs(first.GoZ - bunker.Z) < 1, $"the new squad goes to {first.GoX:0},{first.GoZ:0} (enter {first.Enter}), the bunker is at {bunker.X:0},{bunker.Z:0}");

        s.Give(new Order(OrderKind.Remove, bunker.Number)); var second = Wait(); Assert.NotNull(second); s.Building(ship.Number, out now); Assert.Equal(-1, now.RallyOn);
        Assert.True(MathF.Abs(second.GoX - bunker.X) < 1 && MathF.Abs(second.GoZ - bunker.Z) < 1 && second.Enter != bunker.Number, $"the next squad goes to {second.GoX:0},{second.GoZ:0}");
        var news = new News[64]; var nn = s.CopyNews(news); Assert.Contains(news[..nn], x => x.Words.StartsWith("Meeting point lost"));
    }
}
