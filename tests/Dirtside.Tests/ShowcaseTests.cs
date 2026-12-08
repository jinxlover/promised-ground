using Dirtside.Live;

namespace Dirtside.Tests;

/// <summary>The battle film (--showcase) without the game: the shot table, the speed of time, the governor, the frame-rate panel, the command line.</summary>
public class ShowcaseTests
{
    // ---- The shot table

    [Fact]
    public void The_film_is_45_seconds_and_2700_frames()
    {
        Assert.Equal(45f, ShowcaseShots.Seconds, 3); Assert.Equal(2700, ShowcaseShots.Frames()); Assert.Equal(8, ShowcaseShots.Table.Length);
        Assert.Equal(3, ShowcaseShots.Table.Count(s => s.Slow < 1)); // three slow-motion zooms
        Assert.Equal(150f, ShowcaseShots.Table[0].From.Width); // the wide opening
    }

    [Fact]
    public void Every_frame_lies_in_one_shot_and_the_shots_follow_one_another_without_a_gap()
    {
        var last = 0; var seen = new int[ShowcaseShots.Table.Length];
        for (var f = 0; f < ShowcaseShots.Frames(); f++)
        {
            var (shot, local) = ShowcaseShots.Where(f / 60.0); Assert.InRange(shot, last, last + 1); Assert.InRange(local, 0, ShowcaseShots.Table[shot].Seconds);
            if (shot != last) Assert.InRange(local, 0, 1.5f / 60); // a new shot starts at its beginning
            Assert.Equal(f / 60f, ShowcaseShots.Start(shot) + local, 3); last = shot; seen[shot]++;
        }
        for (var i = 0; i < seen.Length; i++) Assert.Equal((int)MathF.Round(ShowcaseShots.Table[i].Seconds * 60), seen[i]);
        Assert.Equal(ShowcaseShots.Table.Length - 1, ShowcaseShots.Where(1e6).Shot); Assert.Equal(0, ShowcaseShots.Where(-3).Shot);
    }

    [Fact]
    public void Inside_a_shot_the_camera_never_jumps()
    {
        for (var i = 0; i < ShowcaseShots.Table.Length; i++)
        {
            var s = ShowcaseShots.Table[i]; Assert.Equal(s.From, ShowcaseShots.PoseAt(i, 0)); var end = ShowcaseShots.PoseAt(i, s.Seconds);
            Assert.Equal(s.To.Width, end.Width, 3); Assert.Equal(s.To.Yaw, end.Yaw, 3); Assert.Equal(s.To.X, end.X, 3);
            var was = s.From;
            for (var f = 1; f <= s.Seconds * 60; f++)
            {
                var p = ShowcaseShots.PoseAt(i, f / 60f);
                Assert.InRange(MathF.Abs(p.X - was.X) + MathF.Abs(p.Z - was.Z), 0, 0.6f); Assert.InRange(MathF.Abs(p.Yaw - was.Yaw), 0, 1f); Assert.InRange(MathF.Abs(p.Pitch - was.Pitch), 0, 0.5f);
                Assert.InRange(p.Width / was.Width, 1 / 1.03f, 1.03f); Assert.InRange(p.Width, 4, 400); Assert.InRange(p.Pitch, 3, 75); was = p;
            }
            Assert.InRange(s.StillAt, 0, s.Seconds - 0.1f);
        }
    }

    // ---- Slow motion

    [Fact]
    public void Slow_motion_ramps_never_goes_below_a_fifth_and_lasts_four_seconds_at_most()
    {
        foreach (var s in ShowcaseShots.Table)
        {
            Assert.InRange(s.Slow, ShowcaseShots.SlowestSpeed, 1); if (s.Slow >= 1) continue;
            Assert.InRange(s.SlowFor, 2 * ShowcaseShots.Ramp, ShowcaseShots.LongestSlow); Assert.True(s.SlowFrom > 0 && s.SlowFrom + s.SlowFor < s.Seconds, $"{s.Name}: full speed at both ends, so a cut never falls in slow motion");
            Assert.Equal(1f, ShowcaseShots.Speed(s, 0)); Assert.Equal(1f, ShowcaseShots.Speed(s, s.Seconds)); Assert.Equal(s.Slow, ShowcaseShots.Speed(s, s.SlowFrom + s.SlowFor / 2), 4);
            Assert.Equal((1 + s.Slow) / 2, ShowcaseShots.Speed(s, s.SlowFrom + ShowcaseShots.Ramp / 2), 3); // half way down the ramp
        }
        var was = 1f; var step = (1 - ShowcaseShots.SlowestSpeed) / (ShowcaseShots.Ramp * 60) + 1e-3f;
        for (var f = 0; f < ShowcaseShots.Frames(); f++) { var v = ShowcaseShots.Speed(f / 60.0); Assert.InRange(v, ShowcaseShots.SlowestSpeed, 1); Assert.InRange(MathF.Abs(v - was), 0, step); was = v; }
    }

    [Fact]
    public void The_speed_curve_adds_up_to_the_battle_time_the_table_promises()
    {
        // 45 s of film less what three slow motions take: (1 - 0.2) x 3.65 + (1 - 0.25) x 3.75 + (1 - 0.3) x 3.75 = 8.3575 s.
        Assert.Equal(45 - 8.3575, ShowcaseShots.SimSecondsExact, 1e-3);
        Assert.Equal(ShowcaseShots.SimSecondsExact, ShowcaseShots.SimSeconds(ShowcaseShots.Frames()), 1.5 / 60);
        Assert.Equal(6.0, ShowcaseShots.SimSeconds(360), 6); // the first shot runs at full speed
        Assert.Equal(ShowcaseShots.SimSecondsExact, ShowcaseShots.SimSeconds(ShowcaseShots.Frames(30) , 30), 2.0 / 30); // and at another frame rate
    }

    [Fact]
    public void What_is_made_to_happen_is_in_order_and_the_zooms_have_their_shells()
    {
        var c = ShowcaseShots.Cues; Assert.True(c.Length > 30); Assert.True(c.Count(q => q.At > 0 && q.Kind == FilmCueKind.Burst) >= 20, "shells all through the film");
        for (var i = 1; i < c.Length; i++) Assert.True(c[i - 1].At <= c[i].At);
        Assert.All(c, q => { Assert.InRange(q.At, -ShowcaseShots.PreRoll, ShowcaseShots.Seconds); if (q.Kind == FilmCueKind.Burst) Assert.InRange(q.Size, 5, 30); if (q.Kind == FilmCueKind.Put) { Assert.InRange(q.What, 0, 14); Assert.InRange(q.Many, 1, 60); } });
        Assert.True(c.Count(q => q.At < 0 && q.Kind == FilmCueKind.Burst) >= 10); // the field is torn up before the first frame
        Assert.True(c.Count(q => q.Kind == FilmCueKind.Burst) <= 50, "not so many that smoke hides the battle (the first stills)");
        foreach (var i in (int[])[2, 6]) // a shell lands just before time slows
        {
            var s = ShowcaseShots.Table[i]; var from = ShowcaseShots.Start(i);
            Assert.Contains(c, q => q.Kind == FilmCueKind.Burst && q.On == s.On && q.At > from && q.At < from + s.SlowFrom + ShowcaseShots.Ramp);
        }
        Assert.Contains(c, q => q.Kind == FilmCueKind.Put && q.What == ShowcaseShots.FlameBugs && q.At > ShowcaseShots.Start(4) - 8 && q.At < ShowcaseShots.Start(4));
        Assert.Equal(1, c.Count(q => q.Kind == FilmCueKind.Fire));
        // A switch that is put on is put off again before the next shot.
        var on = c.Single(q => q.Kind == FilmCueKind.Switch && q.Many == 1); var off = c.Single(q => q.Kind == FilmCueKind.Switch && q.Many == 0);
        Assert.Equal((int)Dirtside.Sim.CheatKind.TheirsLive, on.What); Assert.Equal(on.What, off.What); Assert.True(off.At > on.At && off.At < ShowcaseShots.Start(5));
    }

    // ---- The governor

    private static (ShowcaseGovernor G, ShowcaseBudget B) Plain(float scale = 0.77f, int bugs = 2500) { var b = new ShowcaseBudget { Scale = scale, Bugs = bugs }; return (ShowcaseGovernor.For(b), b); }

    [Fact]
    public void This_copys_ladder_is_render_scale_then_fewer_bugs()
    {
        var (g, b) = Plain(); Assert.Equal(["render scale 0.70", "render scale 0.64", "bugs 2500 to 1500"], g.Ladder.Select(s => s.Name).ToArray());
        Assert.All(g.Ladder, s => Assert.False(s.Live)); Assert.Equal([true, true, false], g.Ladder.Select(s => s.Card).ToArray());
        g.Ladder[0].Down(); Assert.Equal(0.70f, b.Scale); g.Ladder[1].Down(); Assert.Equal(0.64f, b.Scale); g.Ladder[1].Up(); Assert.Equal(0.70f, b.Scale); g.Ladder[0].Up(); Assert.Equal(0.77f, b.Scale);
        g.Ladder[2].Down(); Assert.Equal(1500, b.Bugs); g.Ladder[2].Up(); Assert.Equal(2500, b.Bugs);
        Assert.Equal(["render scale 0.64", "bugs 2000 to 1500"], Plain(0.70f, 2000).G.Ladder.Select(s => s.Name).ToArray()); // a film started lower has less ladder left
        Assert.Empty(Plain(0.64f, 1500).G.Ladder); // where a film starts by default: nothing left to size, so no remakes
        Assert.Empty(Plain(0.64f, 900).G.Ladder); // never below the fewest bugs
        var first = new GovernorStep("rays", true, true, () => { }, () => { }); Assert.Equal("rays", ShowcaseGovernor.For(new ShowcaseBudget(), [first]).Ladder[0].Name); // another copy's steps come first
    }

    [Fact]
    public void A_slow_card_walks_the_ladder_down_one_step_in_twenty_frames_and_a_fast_one_walks_it_up()
    {
        var (g, b) = Plain(); var moves = new List<int>();
        for (var f = 1; f <= 100; f++) if (g.Feed(16.0, 17.5, 15.0, true).Move == GovernorMove.Down) moves.Add(f);
        Assert.Equal([20, 40, 60], moves.ToArray()); Assert.Equal(3, g.Level); Assert.Equal(0.64f, b.Scale); Assert.Equal(1500, b.Bugs);
        for (var f = 0; f < 60; f++) Assert.Equal(GovernorMove.None, g.Feed(16.0, 17.5, 15.0, true).Move); // the bottom: nothing left to take
        moves.Clear(); for (var f = 1; f <= 100; f++) if (g.Feed(9.0, 11.0, 8.0, true).Move == GovernorMove.Up) moves.Add(f);
        Assert.Equal(3, moves.Count); Assert.Equal((20, 20), (moves[1] - moves[0], moves[2] - moves[1])); Assert.Equal(0, g.Level); Assert.Equal(0.77f, b.Scale); Assert.Equal(2500, b.Bugs); Assert.Equal(6, g.Log.Count);
    }

    [Theory]
    [InlineData(13.0, 15.5, 0)] // between the limits: left alone
    [InlineData(10.0, 12.0, 0)] // fast, and nothing taken: nothing to give back
    [InlineData(14.4, 16.3, 0)] // just under both
    [InlineData(15.0, 16.0, 3)] // the card over its limit: all the way down, and it stays there
    public void A_flat_input_never_swings(double card, double frame, int level)
    {
        var (g, _) = Plain(); for (var f = 0; f < 2000; f++) g.Feed(card, frame, card - 1, true);
        Assert.Equal(level, g.Level); Assert.Equal(level, g.Log.Count);
    }

    [Fact]
    public void A_step_that_is_given_back_and_needed_again_at_once_stays_taken()
    {
        // A card that is just over without the step and just under the lower limit with it: the worst case for swinging.
        var (g, _) = Plain(); for (var f = 0; f < 5000; f++) { var card = g.Taken(0) ? 11.9 : 14.6; g.Feed(card, card + 1.5, card - 1, true); }
        Assert.Equal(1, g.Level); Assert.Equal(3, g.Log.Count); // down, up, down: and then never again
    }

    [Fact]
    public void While_the_film_runs_a_step_that_needs_the_picture_made_again_is_only_counted()
    {
        var (g, b) = Plain(); var held = 0; for (var f = 0; f < 200; f++) if (g.Feed(16, 18, 15, false).Move == GovernorMove.Held) held++;
        Assert.Equal(10, held); Assert.Equal(10, g.Held); Assert.Equal(0, g.Level); Assert.Equal(0.77f, b.Scale); Assert.Equal("nothing scaled down", g.Now);
        // A step that can change between frames is taken even then.
        var rays = 2; var live = new ShowcaseGovernor([new GovernorStep("fewer rays", true, true, () => rays = 1, () => rays = 2)]); for (var f = 0; f < 30; f++) live.Feed(16, 18, 15, false);
        Assert.Equal(1, rays); Assert.Equal("fewer rays", live.Now);
    }

    [Fact]
    public void With_the_ladder_empty_a_slow_film_is_still_counted()
    {
        // Every step taken while the film was sized (as in the bench: scale 0.64, bugs 1500), then 200 slow film frames: nothing to take, but the stats must say so.
        var (g, _) = Plain(); for (var f = 0; f < 100; f++) g.Feed(16, 17.5, 15, true); Assert.Equal(3, g.Level);
        for (var f = 0; f < 200; f++) Assert.Equal(GovernorMove.None, g.Feed(22, 25, 21, false).Move);
        Assert.Equal(200, g.FilmFrames); Assert.Equal(200, g.Over); Assert.Equal(0, g.Held); Assert.Equal(10, g.NoneLeft); // once in twenty frames, like Held
        // Fast frames are not counted as over; sizing frames are not film frames.
        for (var f = 0; f < 50; f++) g.Feed(10, 13, 9, false); Assert.Equal(250, g.FilmFrames); Assert.Equal(200, g.Over); Assert.Equal(3, g.Level); // never given back while the steps need a remake
    }

    [Fact]
    public void When_the_card_is_not_what_holds_the_frame_up_the_render_scale_is_left_alone()
    {
        // The card well inside its time and hardly waited for, the frame too long: the processor. Fewer bugs is the step that helps.
        var (g, b) = Plain(); for (var f = 0; f < 200; f++) g.Feed(8.0, 22.0, 2.0, true);
        Assert.Equal(1, g.Level); Assert.Equal(0.77f, b.Scale); Assert.Equal(1500, b.Bugs); Assert.True(g.Taken(2));
        // The frame too long and most of it spent waiting for the card: the card after all.
        (g, b) = Plain(); for (var f = 0; f < 25; f++) g.Feed(14.0, 18.0, 13.0, true); Assert.Equal(0.70f, b.Scale); Assert.Equal(2500, b.Bugs);
    }

    [Fact]
    public void While_the_film_is_sized_nothing_is_given_back()
    {
        var (g, b) = Plain(); g.NeverUp = true; for (var f = 0; f < 25; f++) g.Feed(16, 18, 15, true); for (var f = 0; f < 500; f++) g.Feed(9, 11, 8, true);
        Assert.Equal(1, g.Level); Assert.Equal(0.70f, b.Scale);
    }

    // ---- The frame-rate panel

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1280, 720)]
    public void The_panel_writes_inside_its_box_top_right_and_nowhere_else(int w, int h)
    {
        var stamp = new FpsStamp(w, h); var (bx, by, bw, bh) = stamp.Box;
        Assert.True(bx > w / 2 && bx + bw <= w && by >= 0 && by + bh < h / 4, "top right"); Assert.InRange(w - (bx + bw), 0, 40);
        var frame = new byte[w * h * 4]; var r = new Random(7); r.NextBytes(frame); var before = (byte[])frame.Clone();
        for (var i = 0; i < 30; i++) stamp.Frame(15.8); stamp.Draw(frame, 15.8, 13.2, 0.25f);
        var changed = 0;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var at = (y * w + x) * 4; var same = frame.AsSpan(at, 4).SequenceEqual(before.AsSpan(at, 4)); var inside = x >= bx && x < bx + bw && y >= by && y < by + bh;
                if (!inside) Assert.True(same, $"pixel {x},{y} outside the box was written"); else if (!same) changed++;
            }
        Assert.True(changed > bw * bh * 9 / 10, "the whole panel is drawn");
        // Letters: bright pixels on the dark panel, in all three lines.
        int Bright(int top, int bottom) { var n = 0; for (var y = by + top * h / 1080; y < by + bottom * h / 1080; y++) for (var x = bx + 6; x < bx + bw - 6; x++) if (frame[(y * w + x) * 4 + 1] > 170) n++; return n; }
        Assert.True(Bright(15, 76) > 300, "the big number"); Assert.True(Bright(84, 110) > 150, "frame and card"); Assert.True(Bright(114, 142) > 100, "slow motion");
        // At full speed the third line is empty.
        r = new Random(7); r.NextBytes(frame); stamp.Draw(frame, 15.8, 13.2, 1f); Assert.Equal(0, Bright(114, 142));
    }

    [Fact]
    public void The_big_number_is_the_mean_of_the_last_twenty_frames()
    {
        var stamp = new FpsStamp(640, 360); Assert.Equal(0, stamp.Fps); stamp.Frame(10); Assert.Equal(100, stamp.Fps, 6);
        for (var i = 0; i < 40; i++) stamp.Frame(i < 20 ? 50 : i % 2 == 0 ? 15 : 18.3333333); Assert.Equal(60, stamp.Fps, 3); // only the last twenty count
        Assert.Throws<ArgumentException>(() => stamp.Draw(new byte[100], 16, 12, 1));
    }

    // ---- The command line

    [Fact]
    public void The_command_line_is_read()
    {
        var o = ShowcaseRun.Parse(["--showcase"]);
        Assert.Equal((1500, 300, 60, 0.64f, "normal", 1920, 1080, 1UL), (o.Bugs, o.Men, o.Fps, o.Scale, o.Quality, o.W, o.H, o.Seed)); Assert.False(o.Bench || o.Stills || o.KeepFrames);
        Assert.Equal("E:/Dirtside-data/out/showcase/plain/film.mp4", o.Out); Assert.Equal("plain", ShowcaseRun.Copy);
        o = ShowcaseRun.Parse(["--showcase", "--bench", "--seconds", "10", "--bugs", "1500", "--men", "200", "--seed", "7", "--scale", "0.7", "--out", "x/film.mp4", "--mute", "--keep-frames", "--max-minutes", "9"]);
        Assert.Equal((true, 10f, 1500, 200, 7UL, 0.7f, "x/film.mp4", true, 9.0), (o.Bench, o.Seconds, o.Bugs, o.Men, o.Seed, o.Scale, o.Out, o.KeepFrames, o.MaxMinutes));
        Assert.True(ShowcaseRun.Parse(["--showcase", "--stills"]).Stills);
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--bench", "--stills"]));
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--bugs"]));
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--bugs", "many"]));
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--scale", "0.2"]));
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--out", "film.png"]));
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--rays", "4"]));
        Assert.Throws<ArgumentException>(() => ShowcaseRun.Parse(["--showcase", "--max-minutes", "45"])); // never past the 20-minute rule
    }
}
