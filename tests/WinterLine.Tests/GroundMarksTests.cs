using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class GroundMarksTests
{
    private static readonly Lazy<Terrain> Shared = new(() => Terrain.Generate(1));
    private static Terrain Ground => Shared.Value;

    /// <summary>An open spot well away from the trench (checked in the tests that need it).</summary>
    private static readonly Vector2 Open = new(-30f, 20f);

    private static GroundMarks Marks(params GroundMark[] marks) => new(Ground, marks);

    private static GroundMark Stage1Crater(float time, Vector2 at, float r) =>
        new(MarkKind.Crater, time, at) { Radius = r, Depth = 0.2f * r, Rim = 0.12f * r };

    [Fact]
    public void No_offset_before_the_impact_and_the_full_stage_1_crater_0_1_s_after()
    {
        Assert.True(Ground.DistanceToTrench(Open.X, Open.Y) > 7f);
        const float r = 2f, t = 5f;
        var marks = Marks(Stage1Crater(t, Open, r));
        var dug = Terrain.Generate(1);
        dug.AddCrater(Open, r);
        for (var a = 0; a < 24; a++)
        for (var d = 0f; d < 2.3f * r; d += 0.37f)
        {
            var x = Open.X + MathF.Cos(a * 0.26f) * d;
            var z = Open.Y + MathF.Sin(a * 0.26f) * d;
            Assert.Equal(0f, marks.HeightOffset(x, z, t - 0.001f));
            Assert.Equal(0f, marks.HeightOffset(x, z, -100f));
            var full = dug.Height(x, z) - Ground.Height(x, z);
            Assert.True(MathF.Abs(marks.HeightOffset(x, z, t + 0.1f) - full) < 1e-4f, $"at {x}, {z}: {marks.HeightOffset(x, z, t + 0.1f)} vs stage 1 {full}");
        }
        Assert.True(marks.HeightOffset(Open.X, Open.Y, t + 0.1f) < -0.39f);
        Assert.Equal(Vector4.Zero, marks.MaskAt(Open.X, Open.Y, t - 0.01f));
        Assert.True(marks.MaskAt(Open.X, Open.Y, t + 0.1f).X > 0.9f, "the bowl is earth");
    }

    [Fact]
    public void Trench_walls_and_floor_are_never_altered()
    {
        // A big crater right on the trench centreline (the tank's HE round lands there in the look test).
        var at = new Vector2(1.8f, -16.5f);
        var marks = Marks(new GroundMark(MarkKind.Crater, 1f, at) { Radius = 2.5f, Depth = 1.2f, Rim = 0.4f });
        for (var x = at.X - 6f; x < at.X + 6f; x += 0.11f)
        for (var z = at.Y - 6f; z < at.Y + 6f; z += 0.13f)
            if (Ground.DistanceToTrench(x, z) <= Terrain.TrenchTopHalfWidth + 0.05f)
                Assert.Equal(0f, marks.HeightOffset(x, z, 10f));
        // ...while the open ground beside it is dug.
        Assert.Contains(Enumerable.Range(0, 40), i => MathF.Abs(marks.HeightOffset(at.X + 2.2f, at.Y - 2f + i * 0.1f, 10f)) > 0.05f);
    }

    [Fact]
    public void A_prop_grounded_at_a_time_matches_the_drawn_height_within_2_cm()
    {
        // The drawn ground: the terrain mesh's vertices raised by the height texel at each vertex (the canvas),
        // interpolated across each 0.125 m cell's triangles. The marks may add at most 2 cm to what the unmarked mesh
        // already differs from Terrain.Height (the stage 1 ruts' sharp edges: about 3 cm there).
        var terrain = Terrain.Generate(1);
        var mortar = Munitions.Mortar81;
        var e155 = new TimelineEvent(2f, EventKind.ShellImpact, new Vector3(Open.X, 0f, Open.Y), Vector3.Zero, 1f, 1) { Munition = Munitions.Howitzer155.Id };
        var e81 = new TimelineEvent(3f, EventKind.ShellImpact, new Vector3(Open.X + 6f, 0f, Open.Y - 3f), Vector3.Zero, 1f, 2) { Munition = mortar.Id };
        var delay = e155 with { Time = 4f, Position = new Vector3(Open.X - 7f, 0f, Open.Y + 2f), Fuze = Fuze.Delay };
        terrain.Marks = new GroundMarks(terrain, new[] { e155, e81, delay }.SelectMany(e => GroundMarks.FromEvent(e, 20f)));
        var canvas = new GroundCanvas(terrain.Marks);
        const float t = 6f;
        canvas.Update(t);
        var grid = GroundMarks.HeightGrid;
        var worst = 0f;
        var where = Vector2.Zero;
        for (var px = Open.X - 10f; px < Open.X + 10f; px += 0.093f)
        for (var pz = Open.Y - 6f; pz < Open.Y + 6f; pz += 0.087f)
        {
            var fi = (px - grid.OriginX) / grid.Step;
            var fj = (pz - grid.OriginZ) / grid.Step;
            var i = (int)fi;
            var j = (int)fj;
            var u = fi - i;
            var v = fj - j;
            // TerrainMesh splits each cell along one diagonal or the other, alternating with the cell's parity.
            float Mesh(Func<int, int, float> h)
            {
                var h00 = h(i, j); var h10 = h(i + 1, j); var h01 = h(i, j + 1); var h11 = h(i + 1, j + 1);
                return ((i + j) & 1) == 0
                    ? (u > v ? h00 + (h10 - h00) * u + (h11 - h10) * v : h00 + (h01 - h00) * v + (h11 - h01) * u)
                    : (u + v < 1f ? h00 + (h10 - h00) * u + (h01 - h00) * v : h11 + (h01 - h11) * (1f - u) + (h10 - h11) * (1f - v));
            }
            var drawn = Mesh((a, b) => terrain.GroundHeight(grid.X(a), grid.Z(b)) + canvas.Height[b * grid.Width + a]);
            var unmarked = Mesh((a, b) => terrain.GroundHeight(grid.X(a), grid.Z(b)));
            var err = MathF.Abs(terrain.HeightAt(px, pz, t) - drawn) - MathF.Abs(terrain.Height(px, pz) - unmarked);
            if (err > worst) { worst = err; where = new Vector2(px, pz); }
        }
        Assert.True(worst < 0.02f, $"the marks put a prop {worst * 100f:F1} cm further off the drawn ground at {where}");
        // The canvas's texel at a vertex is exactly the offset grounding uses.
        for (var k = 0; k < 2000; k++)
        {
            var i = 80 + k * 7 % 200;
            var j = 360 + k * 13 % 150;
            Assert.Equal(terrain.Marks.HeightOffset(grid.X(i), grid.Z(j), t), canvas.Height[j * grid.Width + i]);
        }
    }

    [Fact]
    public void Replaying_resets_all_offsets_and_any_time_shows_the_same_grids()
    {
        var marks = new GroundMarks(Ground,
        [
            Stage1Crater(1f, Open, 2f),
            Stage1Crater(1.03f, Open + new Vector2(1.5f, 0.5f), 1.2f),
            new GroundMark(MarkKind.Track, 0.5f, Open + new Vector2(-4f, 0f)) { HalfLength = 0.2f, HalfWidth = 0.1f, Strength = 0.6f },
            new GroundMark(MarkKind.Burn, 2f, Open + new Vector2(6f, 4f)) { Radius = 3f, Scorch = 2f, PepperRadius = 5f },
        ]);
        var stepped = new GroundCanvas(marks);
        for (var t = -2f; t < 3f; t += 1f / 30f)
            stepped.Update(t);
        Assert.Contains(stepped.Height, h => h < -0.3f);
        // Back to the loop start (or a replay): nothing is left.
        stepped.Update(-3f);
        Assert.All(stepped.Height, h => Assert.Equal(0f, h));
        Assert.All(stepped.Mask, m => Assert.Equal(0u, m));
        // Stepping again gives exactly what a fresh canvas shows at that time, mid-growth included.
        foreach (var at in new[] { 1.01f, 1.05f, 2.4f })
        {
            for (var t = -3f; t < at; t += 1f / 30f)
                stepped.Update(t);
            stepped.Update(at);
            var fresh = new GroundCanvas(marks);
            fresh.Update(at);
            Assert.Equal(fresh.Height, stepped.Height);
            Assert.Equal(fresh.Mask, stepped.Mask);
            stepped.Update(-3f);
        }
    }

    [Fact]
    public void Craters_follow_the_munition_and_fuze()
    {
        GroundMark Crater(Munition m, Fuze fuze = Fuze.PointDetonating) =>
            GroundMarks.FromEvent(new TimelineEvent(1f, EventKind.ShellImpact, new Vector3(Open.X, 0f, Open.Y), Vector3.Zero, 1f, 3)
            { Munition = m.Id, Fuze = fuze }, 20f).Single();
        var big = Crater(Munitions.Howitzer155);
        var small = Crater(Munitions.Mortar81);
        var delay = Crater(Munitions.Howitzer155, Fuze.Delay);
        Assert.Equal(MarkKind.Crater, big.Kind);
        Assert.True(big.Radius > 1.8f * small.Radius && big.Depth > 1.8f * small.Depth);
        Assert.True(delay.Depth > big.Depth && delay.Radius < big.Radius, "a delay fuze digs deeper and narrower");
        Assert.Equal(MarkKind.Pepper, Crater(Munitions.Howitzer155, Fuze.Airburst).Kind); // no crater, peppered snow
        // The approved stage 1 placements are dug at load and make no mark of their own.
        Assert.Empty(GroundMarks.FromEvent(Timeline.Default().Events.First(e => e.Name == "hero"), 20f));
    }

    [Fact]
    public void Flat_fire_throws_its_earth_on_along_the_flight()
    {
        var e = new TimelineEvent(1f, EventKind.ShellImpact, new Vector3(Open.X, 0f, Open.Y), new Vector3(1f, -0.1f, 0f), 1f, 3)
        { Munition = Munitions.TankHe.Id };
        var marks = new GroundMarks(Ground, GroundMarks.FromEvent(e, 20f));
        var r = marks.Marks[0].Radius;
        var ahead = Enumerable.Range(0, 30).Average(i => marks.MaskAt(Open.X + 2.6f * r, Open.Y - 1.5f + i * 0.1f, 2f).X);
        var behind = Enumerable.Range(0, 30).Average(i => marks.MaskAt(Open.X - 2.6f * r, Open.Y - 1.5f + i * 0.1f, 2f).X);
        Assert.True(ahead > behind + 0.2f, $"earth ahead {ahead}, behind {behind}");
    }

    [Fact]
    public void The_look_test_leaves_ruts_footprints_and_a_burning_wreck_as_they_happen()
    {
        var timeline = Timeline.Default();
        var kill = timeline.Events.First(e => e.Kind == EventKind.VehicleKill) with { Position = new Vector3(-12f, 0.8f, 1.5f) };
        var burn = new GroundMarks(Ground, GroundMarks.FromEvent(kill, timeline.LoopEnd));
        var near = kill.Position with { Y = 0f };
        Assert.Equal(Vector4.Zero, burn.MaskAt(near.X + 3f, near.Z, kill.Time - 0.1f));
        var early = burn.MaskAt(near.X + 1.3f, near.Z, kill.Time + 0.2f).W;
        var late = burn.MaskAt(near.X + 1.3f, near.Z, timeline.LoopEnd - 0.5f).W;
        Assert.True(late > 0.3f && late > early + 0.2f, $"the snow melts outward over time ({early} -> {late})");
        // Slowly and subtly: never fully bare, and far short of its full ring by the loop's end.
        Assert.True(burn.MaskAt(near.X, near.Z, timeline.LoopEnd - 0.5f).W <= GroundMarks.MeltStrength + 0.01f);
        Assert.True(burn.MaskAt(near.X + 3.6f, near.Z, timeline.LoopEnd - 0.5f).W < 0.1f, "the ring spreads slowly");
        Assert.True(burn.MaskAt(near.X, near.Z, kill.Time + 1f).Z > 0.8f, "scorched under the wreck");
    }

    [Fact]
    public void Shader_grids_match_the_marks_grids()
    {
        var glsl = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "shaders", "ground_marks.glsl"));
        string F(float v) => v.ToString("0.0###", System.Globalization.CultureInfo.InvariantCulture);
        var h = GroundMarks.HeightGrid;
        var m = GroundMarks.MaskGrid;
        Assert.Contains($"MARKS_ORIGIN = vec2({F(h.OriginX)}, {F(h.OriginZ)})", glsl);
        Assert.Contains($"MARKS_HEIGHT_STEP = {F(h.Step)};", glsl);
        Assert.Contains($"MARKS_HEIGHT_SIZE = ivec2({h.Width}, {h.Height})", glsl);
        Assert.Contains($"MARKS_MASK_STEP = {F(m.Step)};", glsl);
        Assert.Contains($"MARKS_MASK_SIZE = vec2({m.Width}.0, {m.Height}.0)", glsl);
        Assert.Equal(m.OriginX, h.OriginX);
        Assert.Equal(m.OriginZ, h.OriginZ);
        Assert.Equal(TerrainMesh.TileSize / TerrainMesh.PatchCells, h.Step); // one texel per terrain vertex
    }

    [Fact]
    public void Look_test_craters_dig_under_no_prop_and_no_fallen_soldier()
    {
        // Props stand on the ground of t = 0 (stage 1; craters keep the ground under them) and fallen bodies are baked
        // against the ground of their fall's time: a crater dug later must not reach under either, or they would float.
        var terrain = LookTest.CreateTerrain();
        var scene = LookTestScene.Build(terrain, LookTest.Seed);
        var squad = Squad.LookTest(terrain, scene);
        var timeline = Timeline.Default();
        terrain.Marks = new GroundMarks(terrain, timeline.Events.SelectMany(e => GroundMarks.FromEvent(e, timeline.LoopEnd)),
            GroundMarks.Anchors(scene));
        Assert.Contains(terrain.Marks.Marks, m => m.Kind == MarkKind.Crater);
        float MaxChange(Vector3 at, float radius, float from) => Enumerable.Range(0, 9).SelectMany(i => Enumerable.Range(0, 9).Select(j =>
        {
            var x = at.X + (i - 4) / 4f * radius;
            var z = at.Z + (j - 4) / 4f * radius;
            return MathF.Abs(terrain.HeightAt(x, z, timeline.LoopEnd - 0.01f) - terrain.HeightAt(x, z, from));
        })).Max();
        var floating = scene.Placements.Where(p => !p.Model.StartsWith("soldier_", StringComparison.Ordinal) && p.Model != "tank")
            .Select(p => (p, Change: MaxChange(p.Transform.Translation, 0.3f, -3f))).Where(x => x.Change >= 0.02f)
            .Select(x => $"{x.p.Model} at {x.p.Transform.Translation} ({x.Change:F2} m)").ToList();
        Assert.True(floating.Count == 0, "props that would float or sink in a later crater: " + string.Join("; ", floating));
        foreach (var t in squad.Tracks.Where(t => t.Fall is not null))
        {
            var at = WinterLine.Anim.Locomotion.At(t, t.Fall!.Time, terrain).Position;
            var change = MaxChange(at, 2.5f, t.Fall.Time);
            Assert.True(change < 0.02f, $"soldier {t.Id} falls at {at}; a crater dug later changes the ground under him by {change:F2} m");
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.05f)]
    public void A_body_killed_by_a_shell_lies_in_its_crater(float after)
    {
        // Killed at (or just after) the impact that digs a crater under him: he must come to rest on the dug ground,
        // not on the snow as it was before the crater grew (that left him floating over the bowl).
        const float impact = 2f;
        var terrain = Terrain.Generate(1);
        terrain.Marks = new GroundMarks(terrain, [Stage1Crater(impact, Open + new Vector2(0.5f, 0f), 3.5f)]);
        var track = new WinterLine.Anim.SoldierTrack(1, "a", 0,
            [new WinterLine.Anim.SoldierBeat(-5f, "kneel_aim", [Open, Open + Vector2.UnitX])])
        { Fall = new WinterLine.Anim.SoldierFall(impact + after, new Vector3(0.3f, 0.5f, 0f)) };
        var skeleton = ShippedClipTests.SkinnedSkeleton();
        var falls = WinterLine.Anim.SquadFalls.Bake([track], skeleton, WinterLine.Anim.ClipLibrary.Get, terrain.HeightFunc);
        var pose = new WinterLine.Anim.Pose(skeleton.Names.Length);
        Assert.True(falls.TryPose(track, impact + after + 6f, pose, out var model));
        var rotations = new Quaternion[skeleton.Names.Length];
        var joints = new Vector3[skeleton.Names.Length];
        WinterLine.Anim.Ragdoll.WorldJoints(skeleton, pose, rotations, joints);
        var gap = joints.Select(j => Vector3.Transform(j, model))
            .Min(w => w.Y - terrain.HeightAt(w.X, w.Z, impact + 10f));
        Assert.True(gap < 0.12f, $"the body rests {gap:F2} m above the crater's bowl");
        var worst = joints.Select((j, k) => (k, w: Vector3.Transform(j, model))).MinBy(x => x.w.Y - terrain.HeightAt(x.w.X, x.w.Z, impact + 10f));
        Assert.True(gap > -0.1f, $"the body is {-gap:F2} m under the ground: {skeleton.Names[worst.k]} at {worst.w}, ground {terrain.HeightAt(worst.w.X, worst.w.Z, impact + 10f)}, before {terrain.Height(worst.w.X, worst.w.Z)}, model {model.Translation}");
    }

    [Fact]
    public void Ruts_and_footprints_appear_where_and_when_the_movers_get_there()
    {
        // A runner crossing open snow from t = 1: prints only after he starts, along his path, left and right in turn.
        var from = Open;
        var to = Open + new Vector2(8f, 0f);
        var runner = new WinterLine.Anim.SoldierTrack(2, "a", 0, [new WinterLine.Anim.SoldierBeat(1f, "run", [from, to])]);
        var prints = GroundMarks.Footprints(runner, WinterLine.Anim.ClipLibrary.Get, -3f, 10f).ToList();
        Assert.True(prints.Count >= 5, $"{prints.Count} prints over 8 m");
        Assert.All(prints, m => Assert.True(m.Time > 1f, $"a print at {m.Time} s, before he set off"));
        var speed = WinterLine.Anim.ClipLibrary.Get("run").GroundSpeed;
        foreach (var m in prints)
        {
            Assert.InRange(m.Centre.X, from.X - 0.3f, to.X + 0.3f);
            Assert.InRange(MathF.Abs(m.Centre.Y - from.Y), 0.05f, 0.2f); // beside his line, not on it
            // Where he is at that time (within a stride).
            var at = WinterLine.Anim.Locomotion.At(runner, m.Time, WinterLine.Anim.ClipLibrary.Get, static (_, _) => 0f).Position;
            Assert.True(MathF.Abs(at.X - m.Centre.X) < 0.5f, $"print at {m.Centre} at {m.Time} s, runner at {at}");
        }
        Assert.Contains(prints, m => m.Centre.Y > from.Y);
        Assert.Contains(prints, m => m.Centre.Y < from.Y);
        Assert.True(prints.Max(m => m.Time) <= 1f + 8f / speed + 0.3f, "no prints after he stopped");
        // A soldier standing still and one on a vehicle leave none.
        var still = new WinterLine.Anim.SoldierTrack(3, "a", 0, [new WinterLine.Anim.SoldierBeat(-3f, "kneel_aim", [from, to])]);
        Assert.Empty(GroundMarks.Footprints(still, WinterLine.Anim.ClipLibrary.Get, -3f, 10f));
        Assert.Empty(GroundMarks.Footprints(runner with { Height = (_, _) => 2f }, WinterLine.Anim.ClipLibrary.Get, -3f, 10f));

        // Ruts: the look test's carrier waits, then moves off at CarrierGo; ruts appear only after that, under its
        // front wheels at each time, one either side.
        var vehicles = LookTestVehicles.Build(Ground, TankDriveTests.Rig("tank"), TankDriveTests.Rig("carrier"));
        var carrier = vehicles.Single(v => v.Name == "carrier");
        var ruts = GroundMarks.Ruts(carrier, Timeline.SceneStart, Timeline.SceneEnd).ToList();
        Assert.True(ruts.Count >= 20, $"{ruts.Count} rut stamps");
        Assert.All(ruts, m => Assert.True(m.Time >= LookTestVehicles.CarrierGo, $"a rut at {m.Time} s, before the carrier moved"));
        foreach (var m in ruts)
        {
            var (p, yaw) = TankDrive.Ground(carrier.Script, m.Time);
            var nose = p + new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)) * carrier.Rig.Spec.Contacts.Max(c => c.X);
            Assert.InRange(Vector2.Distance(m.Centre, nose), carrier.Rig.Spec.Gauge / 2f - 0.05f, carrier.Rig.Spec.Gauge / 2f + 0.05f);
        }
        // The tank stopped before the loop began: it lays no new ruts (its own are stage 1's).
        Assert.Empty(GroundMarks.Ruts(vehicles.Single(v => v.Name == "tank"), Timeline.SceneStart, Timeline.SceneEnd));

        // Build puts them all together with the timeline's craters.
        var timeline = Timeline.Default();
        var marks = GroundMarks.Build(Ground, timeline, [runner], WinterLine.Anim.ClipLibrary.Get, vehicles);
        Assert.Equal(prints.Count, marks.Marks.Count(m => m.Kind == MarkKind.Track && m.HalfLength < 0.2f));
        Assert.Equal(ruts.Count, marks.Marks.Count(m => m.Kind == MarkKind.Track && m.HalfLength > 0.2f));
        Assert.Contains(marks.Marks, m => m.Kind == MarkKind.Crater);
        Assert.Equal(0f, marks.MaskAt(ruts[0].Centre.X, ruts[0].Centre.Y, LookTestVehicles.CarrierGo - 0.1f).Y);
        Assert.True(marks.MaskAt(ruts[^1].Centre.X, ruts[^1].Centre.Y, ruts[^1].Time + 0.01f).Y > 0.5f);
    }
}
