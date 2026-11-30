using System.Numerics;
using WinterLine.Anim;
using WinterLine.Assets;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>Soldiers moving along scripted beats (Anim/Locomotion.cs), the scripted squad and the crowd, and the kit
/// variants and distance LOD of the skinned soldier.</summary>
public class LocomotionTests
{
    static readonly Lazy<Terrain> SharedTerrain = new(LookTest.CreateTerrain);
    static Terrain Ground => SharedTerrain.Value;

    // Open, gentle ground west of the trench (the look-test field).
    static readonly Vector2 Open = new(-30f, -20f);

    static AnimClip Clip(string name) => ClipLibrary.Get(name);

    static SoldierTrack RunThenKneel(float kneelAt) => new(1, "a", 0,
    [
        new SoldierBeat(0f, "run", [Open, Open + new Vector2(30f, 0f)]),
        new SoldierBeat(kneelAt, "kneel_fire", null),
    ]);

    [Fact]
    public void The_same_time_gives_the_same_state_whatever_was_asked_before()
    {
        var track = RunThenKneel(3f);
        var first = Locomotion.At(track, 2.345f, Ground);
        Locomotion.At(track, 7.1f, Ground);
        Locomotion.At(track, -2f, Ground);
        var again = Locomotion.At(track, 2.345f, Ground);
        Assert.Equal(first, again);
    }

    [Theory]
    [InlineData("run", 2f)]
    [InlineData("run", 5f)]
    [InlineData("crouch_walk", 4f)]
    // The crawl lurches (about 5 cm either side of a steady pace inside a cycle; the hands and knees stay planted), so
    // it is measured over whole cycles.
    [InlineData("prone_crawl", 10.4f)]
    public void Along_a_straight_path_the_distance_covered_is_the_clip_ground_speed_times_time(string clip, float time)
    {
        var track = new SoldierTrack(2, "a", 0, [new SoldierBeat(0f, clip, [Open, Open + new Vector2(30f, 0f)])]);
        var state = Locomotion.At(track, time, Ground);
        var covered = Vector2.Distance(Open, new Vector2(state.Position.X, state.Position.Z));
        var expected = Clip(clip).GroundSpeed * time;
        Assert.True(MathF.Abs(covered - expected) <= 0.02f * expected, $"{clip} covered {covered:F3} m in {time} s, expected {expected:F3} m");
        Assert.Equal(clip, state.Clip);
        Assert.Equal(0f, state.Yaw, 3); // the path runs along +X
    }

    [Fact]
    public void A_clip_change_blends_over_a_quarter_second()
    {
        var track = RunThenKneel(3f);
        var start = Locomotion.At(track, 3f + 1e-4f, Ground);
        Assert.Equal("kneel_fire", start.Clip);
        Assert.Equal("run", start.FromClip);
        Assert.True(start.Blend < 0.01f, $"blend {start.Blend} at the change");
        var middle = Locomotion.At(track, 3f + Locomotion.BlendSeconds / 2f, Ground);
        Assert.Equal("run", middle.FromClip);
        Assert.InRange(middle.Blend, 0.3f, 0.7f);
        var done = Locomotion.At(track, 3f + Locomotion.BlendSeconds + 1e-3f, Ground);
        Assert.Null(done.FromClip);
        Assert.Equal(1f, done.Blend);
        Assert.Equal(0.25f, Locomotion.BlendSeconds);
    }

    [Fact]
    public void The_position_height_follows_the_terrain()
    {
        // Across the field toward the trench, over uneven ground.
        var track = new SoldierTrack(3, "a", 0, [new SoldierBeat(0f, "run", [new Vector2(-20f, 14f), new Vector2(-2f, 6f)])]);
        var heights = new HashSet<float>();
        for (var t = 0f; t < 6f; t += 0.37f)
        {
            var p = Locomotion.At(track, t, Ground).Position;
            Assert.Equal(Ground.Height(p.X, p.Z) - Grounding.SoldierSink, p.Y, 4);
            heights.Add(MathF.Round(p.Y, 2));
        }
        Assert.True(heights.Count > 3, "the ground under the path should not be perfectly flat");
    }

    [Fact]
    public void Before_the_first_beat_and_after_the_last_the_soldier_holds_a_still_clip()
    {
        var end = Open + new Vector2(5f, 0f);
        var track = new SoldierTrack(4, "a", 0, [new SoldierBeat(1f, "run", [Open, end])]);
        foreach (var t in new[] { -5f, 0f, 0.99f })
        {
            var s = Locomotion.At(track, t, Ground);
            Assert.Equal(0f, Clip(s.Clip).GroundSpeed, 2);
            Assert.True(Vector2.Distance(Open, new Vector2(s.Position.X, s.Position.Z)) < 0.01f, $"at {t} s he is at {s.Position}");
        }
        var arrive = 1f + 5f / Clip("run").GroundSpeed;
        var a = Locomotion.At(track, arrive + 1f, Ground);
        var b = Locomotion.At(track, arrive + 30f, Ground);
        Assert.Equal(0f, Clip(a.Clip).GroundSpeed, 2);
        // Standing still: only the hips' idle sway moves the point under them.
        Assert.True(Vector3.Distance(a.Position, b.Position) < 0.03f, $"{a.Position} then {b.Position}");
        Assert.True(Vector2.Distance(end, new Vector2(a.Position.X, a.Position.Z)) < 0.15f, $"he stops at the path end, not at {a.Position}");
    }

    [Fact]
    public void A_clip_that_does_not_loop_carries_its_root_travel_into_the_position_and_the_next_beat_starts_there()
    {
        var dive = Clip("dive");
        var track = new SoldierTrack(5, "a", 0,
        [
            new SoldierBeat(0f, "dive", [Open, Open + new Vector2(1f, 0f)]),
            new SoldierBeat(dive.Length, "prone_aim", null),
        ]);
        var landed = Locomotion.At(track, dive.Length - 1e-3f, Ground).Position;
        var travel = dive.Root[^1] - dive.Root[0];
        Assert.True(MathF.Abs(landed.X - Open.X - travel.X) < 0.02f, $"dive landed at {landed}, travel {travel}");
        var after = Locomotion.At(track, dive.Length + 2f, Ground).Position;
        Assert.True(Vector2.Distance(new Vector2(landed.X, landed.Z), new Vector2(after.X, after.Z)) < 0.02f);
    }

    [Fact]
    public void Moving_soldiers_have_no_jumps_frame_to_frame()
    {
        var squad = Squad.LookTest(Ground, LookTestScene.Build(Ground, LookTest.Seed));
        foreach (var track in squad.Tracks)
        {
            var last = Locomotion.At(track, -3f, Ground).Position;
            for (var t = -3f + 1f / 30f; t < 20f; t += 1f / 30f)
            {
                var p = Locomotion.At(track, t, Ground).Position;
                var step = Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(last.X, last.Z));
                Assert.True(step < 0.2f, $"soldier {track.Id} jumps {step:F2} m at {t:F2} s");
                last = p;
            }
        }
    }

    [Fact]
    public void No_scripted_clip_lasts_less_than_a_blend_so_every_change_blends_from_a_settled_clip()
    {
        // A clip shorter than the blend (such as a sliver of standing still where a rush meets the next beat) would
        // pop: blends do not chain, so the soldier would snap to it and then blend away.
        var scene = LookTestScene.Build(Ground, LookTest.Seed);
        foreach (var squad in new[] { Squad.LookTest(Ground, scene), Squad.Crowd(Ground, scene, 120) })
            foreach (var track in squad.Tracks)
            {
                var spans = Locomotion.ClipSpans(track);
                for (var i = 0; i < spans.Count - 1; i++)
                    Assert.True(spans[i].End - spans[i].Start >= Locomotion.BlendSeconds,
                        $"soldier {track.Id}: {spans[i].Clip} lasts {(spans[i].End - spans[i].Start) * 1000:F3} ms from {spans[i].Start} s");
            }
    }

    [Fact]
    public void A_path_that_runs_out_just_before_the_next_beat_does_not_stop_to_stand()
    {
        var run = Clip("run");
        var near = 5f / run.GroundSpeed;
        var track = new SoldierTrack(6, "a", 0,
        [
            new SoldierBeat(0f, "run", [Open, Open + new Vector2(5f, 0f)]),
            new SoldierBeat(near + 0.1f, "kneel_fire", null),
        ]);
        Assert.All(Locomotion.ClipSpans(track), s => Assert.NotEqual(Locomotion.StillClip, s.Clip));
        var change = Locomotion.At(track, near + 0.1f + 1e-3f, Ground);
        Assert.Equal("run", change.FromClip);
    }

    [Fact]
    public void The_look_test_squad_plays_the_screenshot_1_actions_on_clear_ground()
    {
        var scene = LookTestScene.Build(Ground, LookTest.Seed);
        var squad = Squad.LookTest(Ground, scene);
        var clips = squad.Tracks.SelectMany(t => t.Beats.Select(b => b.Clip)).ToHashSet();
        foreach (var name in new[] { "run", "to_prone", "kneel_fire", "prone_crawl", "dive", "from_prone" })
            Assert.Contains(name, clips);
        Assert.InRange(squad.Tracks.Count(t => t.Faction == "a"), 12, 24);
        Assert.Contains(squad.Tracks, t => t.Faction == "b" && t.Beats.Any(b => b.Clip == "kneel_fire"));
        Assert.Equal(4, squad.Tracks.Count(t => t.Fall is not null)); // two thrown by the hero blast, two shot (ragdolls)
        // Every variant of each faction is used.
        foreach (var f in new[] { "a", "b" })
            Assert.True(squad.Tracks.Where(t => t.Faction == f).Select(t => t.Variant).Distinct().Count() >= Math.Min(6, squad.Tracks.Count(t => t.Faction == f)));
        CheckClear(squad, scene);
    }

    [Fact]
    public void The_crowd_has_the_asked_number_of_soldiers_on_clear_ground()
    {
        var scene = LookTestScene.Build(Ground, LookTest.Seed);
        var crowd = Squad.Crowd(Ground, scene, 120);
        Assert.Equal(120, crowd.Tracks.Count);
        Assert.Equal(crowd.Tracks.Count, crowd.Tracks.Select(t => t.Id).Distinct().Count());
        CheckClear(crowd, scene);
    }

    static void CheckClear(Squad squad, LookTestScene scene)
    {
        var blocking = scene.Placements.Where(p => Squad.Blocks(p.Model)).Select(p => new Vector2(p.Transform.M41, p.Transform.M43)).ToList();
        foreach (var track in squad.Tracks)
        {
            for (var t = -3f; t < 20f; t += 0.25f)
            {
                var p = Locomotion.At(track, t, Ground).Position;
                var q = new Vector2(p.X, p.Z);
                Assert.True(Ground.DistanceToTrench(q.X, q.Y) > Terrain.TrenchTopHalfWidth + 0.8f, $"soldier {track.Id} on a trench lip at {p}, {t} s");
                foreach (var (c, r) in Ground.Craters)
                    Assert.True(Vector2.Distance(c, q) > r * 1.1f, $"soldier {track.Id} in a crater at {p}, {t} s");
                foreach (var b in blocking)
                    Assert.True(Vector2.Distance(b, q) > 1.0f, $"soldier {track.Id} runs into scenery at {p}, {t} s");
            }
        }
    }

    [Fact]
    public void Each_faction_has_six_kit_variants_on_one_skeleton_and_a_lighter_distance_lod()
    {
        foreach (var file in new[] { "soldier_skinned.glb", "soldier_skinned_b.glb" })
        {
            var model = GlbLoader.Load(Path.Combine(AssetFolder.Find(), "models", file));
            var variants = SoldierKit.Variants(model);
            Assert.True(variants.Count >= 6);
            var looks = new HashSet<string>();
            foreach (var v in variants)
            {
                Assert.Same(model.Skeleton, v.Skeleton);
                // What a variant looks like: which parts it draws and each material's colour.
                looks.Add(string.Join(";", v.Lods[0].Parts.Select(p => v.Materials[p.Material].Name).Distinct().Order())
                          + "|" + string.Join(";", v.Materials.Select(m => $"{m.Name}={m.BaseColor}")));
                var lod = SoldierKit.DistanceLod(v);
                Assert.Same(model.Skeleton, lod.Skeleton);
                Assert.True(lod.Lods[0].TriangleCount < v.Lods[0].TriangleCount / 2,
                    $"LOD {lod.Lods[0].TriangleCount} triangles vs {v.Lods[0].TriangleCount}");
                Assert.All(lod.Lods[0].Parts, p => Assert.Equal(p.Vertices.Length, p.Skin!.Length));
            }
            Assert.Equal(variants.Count, looks.Count);
        }
    }
}
