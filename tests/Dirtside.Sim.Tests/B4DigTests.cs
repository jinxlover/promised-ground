using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 4, workers-dig (items 11, 12): everyone digs for real. Does it work and not break; nothing about balance.</summary>
public class B4DigTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a.GetType()).ToArray())!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static Squad Soldiers(BattleSim s) => ((Squad[])Field(s, "_squads")).First(x => x.Able > 5 && x.Trade == Trade.Soldiers);
    private static Structure Outline(BattleSim s, string kind, float x, float z, float yaw, float metres) { var t = (Structure)Call(s, "Place", WarTests.Kind(s, kind), x, z, yaw, 0f)!; t.Long = metres; return t; }

    /// <summary>Open, flat ground near the ship with nothing built on it.</summary>
    private static Vector2 Open(BattleSim s, float from)
    {
        var g = (Footing)Field(s, "_g"); s.Building(s.War.Ours, out var ship);
        bool Clear(Vector2 p) { for (var x = -30; x <= 30; x += 3) for (var z = -30; z <= 30; z += 3) if (g.Stuck(p.X + x, p.Y + z) || g.Water(p.X + x, p.Y + z) > 0) return false; return true; }
        return Enumerable.Range(0, 400).Select(k => new Vector2(ship.X, ship.Z) + (from + k / 24 * 12) * new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24))).First(Clear);
    }

    /// <summary>The soldiers' squad walks to open ground and holds there.</summary>
    private static Squad Holding(BattleSim s)
    {
        var q = Soldiers(s); var home = Open(s, 70); s.Give(new Order(OrderKind.Move, q.I, home.X, home.Y));
        for (var i = 0; i < 20 * 90 && q.Order.ToString() != "Hold"; i++) s.Step(); Assert.Equal("Hold", q.Order.ToString()); return q;
    }

    /// <summary>A squad's engineer heaping his banks (no outline near) digs, and so do his riflemen; a team of Engineers putting up a depot works (Work), never digs.</summary>
    [Fact]
    public void DiggersOfHeapsAndLinesDigAndBuildersWork()
    {
        using (var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0), ("war.builders.kit", 3))))
        {
            var q = Holding(s); var b = Bodies(s); bool engineer = false, mate = false;
            for (var i = 0; i < 20 * 40 && !(engineer && mate); i++)
            {
                s.Step(); for (var m = q.First; m < q.First + q.Count; m++) if (b[m].Act == Act.Dig) { if (b[m].Role == Role.Engineer) engineer = true; else if (b[m].Role == Role.Rifleman) mate = true; }
            }
            Assert.True(engineer, "the squad's engineer never dug his heap"); Assert.True(mate, "no rifleman dug beside him");
        }
        using (var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 1))))
        {
            var at = Open(s, 70); var depot = (Structure)Call(s, "Place", WarTests.Kind(s, "depot"), at.X, at.Y, 0f, 0f)!; var b = Bodies(s); var squads = (Squad[])Field(s, "_squads"); var team = squads.First(x => x.Trade == Trade.Engineers && x.Able > 0);
            bool work = false, dig = false; for (var i = 0; i < 20 * 60 && !work; i++) { s.Step(); for (var m = team.First; m < team.First + team.Count; m++) { work |= b[m].Act == Act.Work; dig |= b[m].Act == Act.Dig; } }
            Assert.True(work, $"the Engineers never worked at the depot ({depot.Built:P0} built)"); Assert.False(dig, "an Engineer dug at a depot");
        }
    }

    /// <summary>A trench line drawn beside a squad that holds: its engineer digs it, and with the riflemen beside him (works.mateShare) more of it is dug in the same time than without.</summary>
    [Fact]
    public void RiflemenBesideTheirEngineerSpeedTheWork()
    {
        float Dug(float share, out bool riflemenDug)
        {
            using var s = BattleSim.NewWar(9, Small, With(("war.start.engineers", 0), ("war.builders.kit", 0), ("works.works.mateShare", share))); var q = Holding(s); var b = Bodies(s);
            var line = Outline(s, "trench_line", q.X + 12, q.Z, 0f, 40); riflemenDug = false;
            for (var i = 0; i < 20 * 70; i++) { s.Step(); for (var m = q.First; m < q.First + q.Count; m++) riflemenDug |= b[m].Act == Act.Dig && b[m].Role == Role.Rifleman; }
            return line.Built;
        }
        var alone = Dug(0, out var none); var with = Dug(0.25f, out var some);
        Assert.True(alone > 0, "the engineer dug nothing"); Assert.False(none, "riflemen dug with mateShare 0"); Assert.True(some, "no rifleman dug beside his engineer");
        Assert.True(with > alone * 1.2f, $"with the riflemen {with:P1} was dug, alone {alone:P1}");
    }

    /// <summary>A trench line given to the workers (the build bar's "Dug by: workers", Group = WorkersGroup) is dug by free workers to the end; they dig with a shovel (Act.Dig) and go back to rest.</summary>
    [Fact]
    public void AWorkerOrderedOntoATrenchLineDigsIt()
    {
        using var s = BattleSim.NewWar(9, Small with { Squads = 0 }, With(("war.start.engineers", 0), ("war.start.workers", 2))); var at = Open(s, 60); var b = Bodies(s);
        var o = new Order(OrderKind.Build, s.WorkersGroup, at.X - 10, at.Y, at.X + 10, at.Y, WarTests.Kind(s, "trench_line")); Assert.True(s.WorkersGroup >= 0, "no workers' group"); Assert.True(s.CanBuild(o).Can, s.CanBuild(o).Why);
        s.Give(o); var w = (WarState)Field(s, "_w"); var line = w.Buildings.Last(x => x.Long > 0); var dug = false;
        for (var i = 0; i < 20 * 300 && line.Built < 1; i++) { s.Step(); if (i % 10 == 0) for (var m = 0; m < b.Length && !dug; m++) dug = b[m].Role == Role.Hand && b[m].Act == Act.Dig; }
        Assert.True(dug, "no worker dug"); Assert.True(line.Built >= 1, $"the workers dug {line.Built:P0} of the line");
        for (var i = 0; i < 40; i++) s.Step(); Assert.Equal(0, s.HandsOn(line.Number));
    }
}
