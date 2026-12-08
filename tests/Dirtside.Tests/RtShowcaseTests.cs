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
        var downs = 0; for (var f = 0; f < 400; f++) if (g.Feed(17, 18, 16, false).Move == GovernorMove.Down) downs++;
        Assert.Equal(rays.Steps.Count, downs); Assert.Equal(0, g.Held); Assert.Equal(0, rays.Budget.HeroTriangles); Assert.Equal(1, rays.Budget.LightShadows);
        for (var f = 0; f < 2000; f++) g.Feed(9, 11, 8, false);
        Assert.Equal(0, g.Level); Assert.Equal(new RayBudget(), rays.Budget); // all given back on a fast card
    }

    [Fact]
    public void When_the_processor_holds_the_frame_up_only_the_rungs_that_spare_it_are_taken()
    {
        var rays = new RayGovernor(new RayBudget()); var g = ShowcaseGovernor.For(new ShowcaseBudget { Scale = 0.64f, Bugs = 1500 }, rays.Steps);
        for (var f = 0; f < 400; f++) g.Feed(10, 20, 1, false); // card fast, the frame slow, almost no wait for the card
        Assert.Equal(3, g.Level); Assert.All(Enumerable.Range(0, g.Ladder.Count).Where(g.Taken), i => Assert.False(g.Ladder[i].Card));
        Assert.Equal(new RayBudget().AoDistance, rays.Budget.AoDistance); Assert.Equal(0, rays.Budget.HeroTriangles); Assert.Equal(80, rays.Budget.CrowdRange);
    }

    [Theory]
    [InlineData(13.0, 15.5, 0)]
    [InlineData(15.0, 16.0, 6)]
    public void A_flat_input_never_swings(double card, double frame, int level)
    {
        var rays = new RayGovernor(new RayBudget()); var g = ShowcaseGovernor.For(new ShowcaseBudget { Scale = 0.64f, Bugs = 1500 }, rays.Steps);
        for (var f = 0; f < 3000; f++) g.Feed(card, frame, card - 1, false);
        Assert.Equal(level, g.Level); Assert.Equal(level, g.Log.Count);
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
