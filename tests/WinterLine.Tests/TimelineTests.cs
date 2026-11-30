using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class TimelineTests
{
    static TimelineEvent Ev(float t, float life, int seed = 1) =>
        new(t, EventKind.ShellImpact, Vector3.Zero, Vector3.Zero, 1f, seed) { Munition = Munitions.Mortar81.Id, Life = life };

    static Timeline Simple() => new([Ev(3f, 2f, 3), Ev(0f, 1.5f, 1), Ev(1f, 4f, 2), Ev(9f, 5f, 4)], -1f, 10f);

    [Fact]
    public void ActiveAt_is_pure_and_ordered()
    {
        var t = Simple();
        var a = t.ActiveAt(3.5f).ToList();
        var b = t.ActiveAt(3.5f).ToList();
        Assert.Equal(a, b);
        Assert.Equal([2, 3], a.Select(e => e.Event.Seed));
        Assert.True(t.Events.Zip(t.Events.Skip(1)).All(p => p.First.Time <= p.Second.Time));
    }

    [Fact]
    public void An_event_is_active_from_its_time_to_its_life_end()
    {
        var t = Simple();
        Assert.DoesNotContain(t.ActiveAt(2.999f), e => e.Event.Seed == 3);
        var at = Assert.Single(t.ActiveAt(3f), e => e.Event.Seed == 3);
        Assert.Equal(0f, at.Age);
        Assert.Contains(t.ActiveAt(4.99f), e => e.Event.Seed == 3);
        Assert.DoesNotContain(t.ActiveAt(5f), e => e.Event.Seed == 3);
    }

    [Fact]
    public void Wrapping_the_loop_gives_the_same_set_as_the_first_pass()
    {
        var t = Timeline.Default();
        for (var time = t.LoopStart; time < t.LoopEnd; time += 0.37f)
        {
            var first = t.ActiveAt(time).Select(e => (e.Index, e.Age)).ToList();
            var later = t.ActiveAt(time + 3f * t.Length).Select(e => (e.Index, MathF.Round(e.Age, 3))).ToList();
            Assert.Equal(first.Select(e => (e.Index, MathF.Round(e.Age, 3))), later);
        }
    }

    [Fact]
    public void Replay_and_loop_leave_no_event_from_the_previous_pass()
    {
        var t = Simple();
        // The last event would run past the loop end; it stops there and is not active after the wrap.
        Assert.Contains(t.ActiveAt(9.9f), e => e.Event.Seed == 4);
        Assert.DoesNotContain(t.ActiveAt(10.05f), e => e.Event.Seed == 4);
        Assert.DoesNotContain(t.ActiveAt(t.LoopStart), e => e.Event.Time > t.LoopStart);
        var scene = Timeline.Default();
        foreach (var e in scene.ActiveAt(scene.LoopStart))
            Assert.True(e.Event.Time <= scene.LoopStart, $"{e.Event.Name ?? e.Event.Kind.ToString()} at {e.Event.Time}");
        Assert.True(Enumerable.Range(0, scene.Events.Count).All(i => scene.EndOf(i) <= scene.LoopEnd));
    }

    [Fact]
    public void The_scene_loop_covers_the_soldier_script_and_keeps_the_hero()
    {
        var t = Timeline.Default();
        Assert.True(t.LoopStart <= Squad.ScriptStart && t.LoopEnd >= Squad.ScriptEnd + 3f);
        var hero = Assert.Single(t.Events, e => e.Name == "hero");
        Assert.Equal(LookTestBlasts.HeroStart, hero.Time);
        Assert.Equal(new AuthoredPlacement(LookTestBlasts.Blast, LookTestBlasts.HeroYaw, LookTestBlasts.HeroScale, LookTestBlasts.HeroSpeed, false), hero.Authored);
        Assert.Contains(t.Events, e => e.Kind == EventKind.VehicleKill);
        Assert.Contains(t.Events, e => e.Kind == EventKind.TankFire);
    }

    [Fact]
    public void The_stage_1_blasts_are_placed_exactly_as_before()
    {
        float Ground(float x, float z) => 0.1f * x - 0.05f * z;
        var set = Impacts.Build(Timeline.Default(), Ground, _ => 90f / 24f, debris: false);
        var hero = Assert.Single(set.Volumes, v => v.Seed == 1);
        Assert.Equal(new VolumeInstance(LookTestBlasts.Blast, new Vector3(-9f, Ground(-9f, 9f) - 0.15f * 1.25f, 9f), 0.4f, 1.25f, -0.6f, 0.7f, false) { Seed = 1 }, hero);
        Assert.Equal(7, set.Volumes.Count(v => v.Seed <= 7 && v.Asset is LookTestBlasts.Blast or LookTestBlasts.Smoke));
    }

    [Fact]
    public void At_most_sixteen_volumes_burn_at_once_in_the_scene()
    {
        var t = Timeline.Default();
        var set = Impacts.Build(t, (_, _) => 0f, _ => 3f, debris: false);
        for (var time = t.LoopStart; time < t.LoopEnd; time += 0.05f)
        {
            var n = set.Volumes.Count(v => v.TryFrame(time, 48, 16f, out _, out _, out _, out _));
            Assert.True(n <= 16, $"{n} volumes at {time:F2} s");
        }
    }

    [Fact]
    public void A_seamless_loop_has_no_fade_at_the_wrap_and_ends_on_time()
    {
        var v = new VolumeInstance("vehicle_fire", Vector3.Zero, 0f, 1f, 2f, 1f, false) { Seamless = true, FadeIn = 1f, EndTime = 20f };
        Assert.True(v.TryFrame(2f + 4f - 0.01f, 64, 16f, out var a, out var b, out _, out var fade));
        Assert.Equal(63, a);
        Assert.Equal(0, b);
        Assert.Equal(1f, fade, 4);
        Assert.False(v.TryFrame(20f, 64, 16f, out _, out _, out _, out _));
        Assert.True(v.TryFrame(2.5f, 64, 16f, out _, out _, out _, out var growing));
        Assert.Equal(0.5f, growing, 4);
    }

    [Fact]
    public void Vehicle_events_are_bound_to_where_the_vehicle_is()
    {
        var t = Timeline.Default().Bind((name, time) => name == "carrier" ? (new Vector3(5f, 2f, 7f), Vector3.Zero) : null, (_, _) => 1f);
        var kill = Assert.Single(t.Events, e => e.Kind == EventKind.VehicleKill);
        Assert.Equal(new Vector3(5f, 1f + 0.8f, 7f), kill.Position);
    }

    [Fact]
    public void A_timeline_file_round_trips_and_a_broken_one_is_named()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wl_timeline_{Guid.NewGuid():N}.json");
        try
        {
            var t = Timeline.Default();
            t.Save(path);
            var back = Timeline.Load(path);
            Assert.Equal(t.Events, back.Events);
            Assert.Equal(t.LoopEnd, back.LoopEnd);
            File.WriteAllText(path, "{ not json");
            var e = Assert.Throws<WinterLine.Assets.AssetException>(() => Timeline.Load(path));
            Assert.Contains(path, e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
