using System.Text.RegularExpressions;
using Dirtside.Live;
using Dirtside.Render.Rt;

namespace Dirtside.Tests;

/// <summary>RT (T6): the ray-traced copy's part of the film, without the game: the ray rungs of the governor, what the stats say, the card's timer marks.</summary>
public class RtShowcaseTests
{
    private static readonly string[] Names =
    [
        "ambient rays shorter (AO 1.2 m, bounce 20 m), bounce on every other pixel", "one shadowed light a pixel", "close-up bodies 30,000 triangles",
        "close-up bodies none (all posed stand-ins)", "bodies off screen cast within 80 m", "moving things cast within 100 m of the focus",
    ];

    [Fact]
    public void The_ray_rungs_follow_the_plan_and_each_moves_only_its_own_numbers()
    {
        var start = new RayBudget { AoDistance = 2, GiDistance = 40, GiEvery = 1, LightShadows = 2, HeroTriangles = 60_000, CrowdRange = 120, SunStillBeyond = 150 };
        var g = new RayGovernor(start); Assert.Equal(Names, g.Steps.Select(s => s.Name).ToArray());
        Assert.All(g.Steps, s => Assert.True(s.Live)); Assert.Equal([true, true, false, false, false, true], g.Steps.Select(s => s.Card).ToArray());
        Assert.Equal(start, g.Budget);
        g.Steps[0].Down(); Assert.Equal(start with { AoDistance = 1.2f, GiDistance = 20, GiEvery = 2 }, g.Budget);
        g.Steps[1].Down(); Assert.Equal(1, g.Budget.LightShadows);
        g.Steps[2].Down(); Assert.Equal(30_000, g.Budget.HeroTriangles); g.Steps[3].Down(); Assert.Equal(0, g.Budget.HeroTriangles);
        g.Steps[4].Down(); g.Steps[5].Down();
        Assert.Equal(start with { AoDistance = 1.2f, GiDistance = 20, GiEvery = 2, LightShadows = 1, HeroTriangles = 0, CrowdRange = 80, SunStillBeyond = 100 }, g.Budget);
        for (var i = g.Steps.Count - 1; i >= 0; i--) g.Steps[i].Up(); // given back in the order the governor gives them back: the last first
        Assert.Equal(start, g.Budget);
        g.Steps[0].Up(); Assert.Equal(start, g.Budget); // giving back what was never taken changes nothing
    }

    [Fact]
    public void A_start_already_low_has_fewer_rungs()
    {
        var g = new RayGovernor(new RayBudget { AoDistance = 1, GiDistance = 20, GiEvery = 2, LightShadows = 1, HeroTriangles = 20_000, CrowdRange = 80, SunStillBeyond = 150 });
        Assert.Equal(["close-up bodies none (all posed stand-ins)", "moving things cast within 100 m of the focus"], g.Steps.Select(s => s.Name).ToArray());
    }

    [Fact]
    public void The_ray_rungs_come_before_render_scale_and_are_taken_while_the_film_runs()
    {
        var rays = new RayGovernor(new RayBudget()); var b = new ShowcaseBudget { Scale = 0.64f, Bugs = 1500 }; var g = ShowcaseGovernor.For(b, rays.Steps);
        Assert.Equal(rays.Steps.Select(s => s.Name).ToArray(), g.Ladder.Select(s => s.Name).ToArray()); // at 0.64 and 1500 nothing else is left
        Assert.Equal(Names[0], ShowcaseGovernor.For(new ShowcaseBudget { Scale = 0.77f, Bugs = 2500 }, new RayGovernor(new RayBudget()).Steps).Ladder[0].Name);
        var downs = 0; for (var f = 0; f < 400; f++) if (g.Feed(15.2, 18, 14, false).Move == GovernorMove.Down) downs++;
        Assert.Equal(rays.Steps.Count, downs); Assert.Equal(0, g.Held); Assert.Equal(0, rays.Budget.HeroTriangles); Assert.Equal(1, rays.Budget.LightShadows);
        for (var f = 0; f < 2000; f++) g.Feed(9, 11, 8, false);
        Assert.Equal(0, g.Level); Assert.Equal(new RayBudget(), rays.Budget); // all given back on a fast card
    }

    [Theory]
    [InlineData(10.0, 20.0, 1.0)]  // the processor holds the frame up: the card barely waited for
    [InlineData(13.5, 18.0, 13.0)] // the card within its limit, but most of the frame spent waiting for it (the first stills: all six rungs went here for nothing)
    public void While_the_card_is_within_its_limit_no_ray_rung_is_spent(double card, double frame, double wait)
    {
        var rays = new RayGovernor(new RayBudget()); var g = ShowcaseGovernor.For(new ShowcaseBudget { Scale = 0.64f, Bugs = 1500 }, rays.Steps);
        Assert.All(g.Ladder, s => Assert.True(s.CardOver));
        for (var f = 0; f < 400; f++) g.Feed(card, frame, wait, false);
        Assert.Equal(0, g.Level); Assert.Equal(new RayBudget(), rays.Budget); Assert.True(g.NoneLeft > 0); // still counted as a slow frame nothing could help
        for (var f = 0; f < 40; f++) g.Feed(15.3, frame, wait, false); Assert.Equal(2, g.Level); // the card over: the rungs are taken again, one in twenty frames
        var (plain, _) = (ShowcaseGovernor.For(new ShowcaseBudget { Scale = 0.77f, Bugs = 2500 }), 0); Assert.All(plain.Ladder, s => Assert.False(s.CardOver)); // the plain copy's rungs as they were
    }

    [Theory]
    [InlineData(13.0, 15.5, 0)]
    [InlineData(15.0, 16.0, 6)]
    [InlineData(19.0, 21.0, 0)] // far over: the rungs can't save that much, so none is spent (asked with nothing to take, counted)
    public void A_flat_input_never_swings(double card, double frame, int level)
    {
        var rays = new RayGovernor(new RayBudget()); var g = ShowcaseGovernor.For(new ShowcaseBudget { Scale = 0.64f, Bugs = 1500 }, rays.Steps);
        for (var f = 0; f < 3000; f++) g.Feed(card, frame, card - 1, false);
        Assert.Equal(level, g.Level); Assert.Equal(level, g.Log.Count); if (level == 0) Assert.Equal(card > ShowcaseGovernor.CardHigh, g.NoneLeft > 0);
    }

    [Fact]
    public void The_stats_say_rt_and_count_the_crowd_in_the_ray_scene()
    {
        Assert.Equal("rt", ShowcaseRt.Copy); Assert.Equal("E:/Dirtside-data/out/showcase/rt/film.mp4", ShowcaseRt.Out);
        Assert.Equal(ShowcaseRt.Out, ShowcaseRun.Parse(["--showcase", "--out", ShowcaseRt.Out]).Out);
        var note = ShowcaseRt.Note(812.4, 31, 6.5, 9, 41_000, 0.2, 3);
        Assert.Contains("812 posed stand-ins (proxies)", note); Assert.Contains("31 rigid", note); Assert.Contains("6.5 close-up heroes", note); Assert.Contains("9 at most", note);
        Assert.Contains("0.2 dropped", note); Assert.Contains("(3 at most)", note);
        var n = ShowcaseRt.Numbers(new RayBudget()); Assert.Contains("AO 2.0 m", n); Assert.Contains("every pixel", n); Assert.Contains("60000 triangles", n);
    }

    [Fact]
    public void The_card_time_by_shot_is_a_mean_per_pass_and_leaves_out_tiny_passes()
    {
        var shots = ShowcaseShots.Table.Length; var by = new double[shots * 4]; var frames = new int[shots];
        frames[0] = 10; by[0] = 35; by[1] = 0.5; by[2] = 4; frames[2] = 2; by[2 * 4 + 0] = 10; by[2 * 4 + 1] = 0.1; by[2 * 4 + 2] = 0;
        var lines = ShowcaseRt.ByShot(["terrain", "tiny", "rt ambient"], by, frames, 4).ToArray();
        Assert.Equal(4, lines.Length); Assert.DoesNotContain("tiny", lines[1]); Assert.Contains("terrain | rt ambient", lines[1]);
        Assert.StartsWith("  " + ShowcaseShots.Table[0].Name, lines[2]); Assert.Contains("3.50", lines[2]); Assert.Contains("0.40", lines[2]);
        Assert.StartsWith("  " + ShowcaseShots.Table[2].Name, lines[3]); Assert.Contains("5.00", lines[3]); Assert.Contains("0.00", lines[3]); // a shot with no frames is left out
    }

    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }

    [Fact]
    public void The_panels_card_time_counts_the_ray_passes()
    {
        var renderer = File.ReadAllText(Path.Combine(Root(), "src", "Dirtside", "Render", "FrameRenderer.cs"));
        Assert.Contains("_timer.Mark(commands, \"rt build\")", renderer); Assert.Contains("_timer.Mark(commands, \"rt ambient\")", renderer);
        Assert.InRange(Regex.Matches(renderer, @"_timer\.Mark\(").Count, 2, 31); // the timer holds 32 marks
        var run = File.ReadAllText(Path.Combine(Root(), "src", "Dirtside", "Live", "ShowcaseRun.cs"));
        Assert.Contains("foreach (var (_, ms) in _renderer.LastTimings) card += ms;", run); // every mark, the ray ones with them, goes into the panel's "card"
        Assert.Contains("ShowcaseRt.Install()", File.ReadAllText(Path.Combine(Root(), "src", "Dirtside", "Program.cs")));
    }
}
