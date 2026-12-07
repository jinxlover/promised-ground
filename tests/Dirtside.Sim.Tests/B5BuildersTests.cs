using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, builders (items 3, 6, 33, 34; crews from idle workers; the dug and flooded queries). Does it work and not break; nothing about balance.</summary>
public class B5BuildersTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Squad[] Squads(BattleSim s) => Field<Squad[]>(s, "_squads");
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");

    /// <summary>Open, flat ground this far from the ship with nothing on it.</summary>
    private static Vector2 Open(BattleSim s, float from)
    {
        var g = Field<Footing>(s, "_g"); s.Building(s.War.Ours, out var ship);
        bool Clear(Vector2 p) { for (var x = -30; x <= 30; x += 3) for (var z = -30; z <= 30; z += 3) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        return Enumerable.Range(0, 400).Select(k => new Vector2(ship.X, ship.Z) + (from + k / 24 * 12) * new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24))).First(Clear);
    }

    /// <summary>Item 6: a 40 m trench line with four Engineer teams: four different stretches, and every digger at least builders.manGap from every other.</summary>
    [Fact]
    public void FourTeamsTakeFourStretchesAndStandApart()
    {
        using var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 4), ("war.start.workers", 0))); var at = Open(s, 70);
        var o = new Order(OrderKind.Build, -1, at.X - 20, at.Y, at.X + 20, at.Y, WarTests.Kind(s, "trench_line")); Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why); s.Give(o);
        var line = War(s).Buildings.Last(x => x.Long > 0); Assert.Equal(4, LineStretches.Count(line.Long, s.Data.Builders.LineStep, s.Data.Builders.StretchLeast));
        for (var i = 0; i < 20 * 45; i++) s.Step();
        var of = Field<int[]>(s, "_stretchOf"); var site = Field<int[]>(s, "_stretchSite"); var teams = Squads(s).Where(q => q.Trade == Trade.Engineers && q.Able > 0).ToArray(); Assert.Equal(4, teams.Length);
        var taken = teams.Where(q => q.Site == line.Number && site[q.I] == line.Number).Select(q => of[q.I]).ToArray();
        Assert.True(taken.Length == 4 && taken.Distinct().Count() == 4, $"stretches taken: {string.Join(", ", taken)} (sites {string.Join(", ", teams.Select(q => q.Site))}, line {line.Number})");
        var task = Field<Dirtside.Sim.Battle.Task[]>(s, "_task"); var spots = new List<Vector2>(); var who = new List<string>(); foreach (var q in teams) for (var m = q.First; m < q.First + q.Count; m++) if (task[m].Duty == Duty.Build && task[m].Other == line.Slot) { spots.Add(new(task[m].X, task[m].Z)); who.Add($"{q.I}/{m - q.First} k{of[q.I]} ({task[m].X - line.X:0.0},{task[m].Z - line.Z:0.0})"); }
        Assert.True(spots.Count >= 12, $"only {spots.Count} Engineers digging");
        var gap = s.Data.Builders.ManGap - 0.2f; for (var a = 0; a < spots.Count; a++) for (var b = a + 1; b < spots.Count; b++) Assert.True(Vector2.Distance(spots[a], spots[b]) >= gap, $"two diggers {Vector2.Distance(spots[a], spots[b]):0.00} m apart: {who[a]} and {who[b]}; all {string.Join("; ", who)}");
        Assert.True(line.Built > 0, "nothing dug");
    }

    /// <summary>Items 3, 34: Engineers never take a job beyond builders.reach of their anchor by themselves; assigned (Mend on it, the hammer) they do, and the anchor moves there.
    /// Placed far by the player with no team in hand, the idle team is sent.</summary>
    [Fact]
    public void AFarJobIsTakenOnlyWhenAssignedOrPlaced()
    {
        using (var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 1), ("war.start.workers", 0), ("war.builders.reach", 100))))
        {
            var far = Open(s, 250); var team = Squads(s).First(q => q.Trade == Trade.Engineers && q.Able > 0);
            var line = (Structure)Call(s, "Place", WarTests.Kind(s, "trench_line"), far.X, far.Y, 0f, 0f)!; line.Long = 10; // the commander's kind: not the player's own
            for (var i = 0; i < 20 * 30; i++) s.Step(); Assert.NotEqual(line.Number, team.Site); Assert.Equal(0, line.Built);
            s.Give(new Order(OrderKind.Mend, team.I, What: line.Number)); s.Step(); Assert.Equal(line.Number, team.Site); Assert.True(Vector2.Distance(new(team.AnchorX, team.AnchorZ), new(line.X, line.Z)) < 1, "the anchor did not move to the job");
        }
        using (var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 1), ("war.start.workers", 0), ("war.builders.reach", 100))))
        {
            var far = Open(s, 250); var team = Squads(s).First(q => q.Trade == Trade.Engineers && q.Able > 0); for (var i = 0; i < 40; i++) s.Step();
            s.Give(new Order(OrderKind.Build, -1, far.X - 5, far.Y, far.X + 5, far.Y, WarTests.Kind(s, "trench_line"))); var line = War(s).Buildings.Last(x => x.Long > 0); Assert.True(line.Asked);
            Assert.Equal(line.Number, team.Site);
        }
        using (var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 2), ("war.start.workers", 0), ("war.builders.reach", 100))))
        {
            // Review: a far outline the player placed that another team has in its reach (here: sent there, still walking) is left to that team; an idle team elsewhere stays put.
            var far = Open(s, 250); var teams = Squads(s).Where(q => q.Trade == Trade.Engineers && q.Able > 0).ToArray(); var (a, b) = (teams[0], teams[1]); for (var i = 0; i < 40; i++) s.Step();
            s.Give(new Order(OrderKind.Move, b.I, far.X, far.Y)); s.Step();
            var line = (Structure)Call(s, "Place", WarTests.Kind(s, "trench_line"), far.X, far.Y, 0f, 0f)!; line.Long = 10; line.Asked = true;
            for (var i = 0; i < 20 * 5; i++) s.Step(); Assert.NotEqual(line.Number, a.Site);
        }
    }

    /// <summary>Item 33: a squad stopped in the open scrapes foxholes, digs them, and digIn.joinAfter after they are dug they become one trench line along the row (v0.1.1: laid at once,
    /// its ground dug already); the foxholes go.</summary>
    [Fact]
    public void ASquadInTheOpenDigsFoxholesThatJoin()
    {
        using var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0), ("war.start.workers", 0), ("war.builders.kit", 0), ("war.digIn.after", 2), ("war.digIn.deepen", 6), ("war.digIn.joinAfter", 4)));
        var q = Squads(s).First(x => x.Able > 5 && x.Trade == Trade.Soldiers); var home = Open(s, 70); s.Give(new Order(OrderKind.Move, q.I, home.X, home.Y));
        for (var i = 0; i < 20 * 90 && q.Order.ToString() != "Hold"; i++) s.Step(); Assert.Equal("Hold", q.Order.ToString());
        var w = War(s); var len = s.Data.DigIn.Foxhole + 0.01f; int Holes() => w.Buildings.Count(x => x.Fox == q.I && !x.Ruin && x.Long <= len);
        var most = 0; for (var i = 0; i < 20 * 10; i++) { s.Step(); most = Math.Max(most, Holes()); } Assert.True(most >= 2, $"{most} foxholes laid");
        bool Joined(Structure x) => x.Fox < 0 && !x.Ruin && x.Long > len && x.Built >= 1 && Vector2.Distance(new(x.X, x.Z), new(q.X, q.Z)) < 30;
        Structure? join = null; for (var i = 0; i < 20 * 120 && join is null; i++) { s.Step(); join = w.Buildings.FirstOrDefault(Joined); }
        Assert.NotNull(join); Assert.Equal(0, Holes()); Assert.True(join.Long >= most * s.Data.DigIn.Foxhole - 0.05f, $"the trench is {join.Long:0.0} m for {most} foxholes");
    }

    /// <summary>Crews come from idle workers: a squad with too few is refused with the count; with enough the workers are taken when it is paid and given back when it is taken back.</summary>
    [Fact]
    public void AMakeNeedsIdleWorkersAndACancelGivesThemBack()
    {
        using (var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 0), ("war.start.workers", 2))))
        {
            for (var i = 0; i < 20; i++) s.Step(); var why = (string)Call(s, "WhyNot", WarTests.Make(s, "squad"))!; Assert.Equal("Needs 11 idle labourers (8 idle)", why);
            s.Give(new Order(OrderKind.Make, s.War.Ours, What: WarTests.Make(s, "squad"))); for (var i = 0; i < 40; i++) s.Step(); s.Building(s.War.Ours, out _); Assert.False(Field<WarState>(s, "_w").Ship.Paid);
        }
        using (var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 0), ("war.start.workers", 3), ("war.makes.squad.seconds", 120))))
        {
            for (var i = 0; i < 20; i++) s.Step(); Assert.Equal(12, s.IdleWorkers());
            s.Give(new Order(OrderKind.Make, s.War.Ours, What: WarTests.Make(s, "squad"))); for (var i = 0; i < 30; i++) s.Step(); Assert.True(War(s).Ship.Paid, "not paid"); Assert.Equal(1, s.IdleWorkers());
            s.Give(new Order(OrderKind.Unmake, s.War.Ours, What: 0)); for (var i = 0; i < 30; i++) s.Step(); Assert.Equal(12, s.IdleWorkers());
        }
    }

    /// <summary>C3: IsDug follows the pieces dug, in any order (a line dug from its far stretch first); IsFlooded is false where nothing is dug or the trench is dry.</summary>
    [Fact]
    public void DugPiecesInAnyOrderAndTheFloodedQuery()
    {
        using var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 0), ("war.start.workers", 0))); var at = Open(s, 70);
        var line = (Structure)Call(s, "Place", WarTests.Kind(s, "trench_line"), at.X, at.Y, MathF.PI / 2, 0f)!; line.Long = 30; Call(s, "Lay", line); Assert.Equal(0UL, line.Dug);
        line.Got![2] = 10; Call(s, "Lay", line); // only the last stretch dug
        Vector2 P(float metre) => new Vector2(line.X, line.Z) + new Vector2(MathF.Sin(line.Yaw), MathF.Cos(line.Yaw)) * (metre - line.Long / 2);
        bool Dug(Vector2 p) => (bool)Call(s, "IsDug", p.X, p.Y)!; bool Flooded(Vector2 p) => (bool)Call(s, "IsFlooded", p.X, p.Y)!;
        Assert.True(Dug(P(25)), "the dug stretch is not dug"); Assert.False(Dug(P(5)), "the first stretch is dug before anyone dug it"); Assert.Equal(1UL << 2, line.Dug);
        Assert.False(Flooded(P(25)), "a dry trench is flooded"); Assert.False(Flooded(P(5)), "open ground is flooded");
        // Join wave 2: with liquid-sim's flow in, a flooded stretch is still dug and now flooded (IsDug once asked the "dry and dug" answer, so this was never true).
        var l = s.Earth.Liquid; l.Rules = new BattleData.LiquidData();
        for (var k = 0; k < 400 && !Flooded(P(25)); k++) { var q = P(21 + k % 8); l.Pour(q.X, q.Y, 60, Liquid.Blood); l.Step(0.2f, null); }
        Assert.True(Flooded(P(25)), "a trench full of blood is not flooded"); Assert.True(Dug(P(25)), "a flooded trench is no longer dug"); Assert.False(Flooded(P(5)), "open ground is flooded");
    }
}
