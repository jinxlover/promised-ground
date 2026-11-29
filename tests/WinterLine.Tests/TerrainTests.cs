using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class TerrainTests
{
    [Fact]
    public void Same_seed_gives_equal_heights_and_masks()
    {
        var a = Terrain.Generate(42);
        var b = Terrain.Generate(42);
        foreach (var (x, z) in Grid(step: 3.7f))
        {
            Assert.Equal(a.Height(x, z), b.Height(x, z));
            Assert.Equal(a.Masks(x, z), b.Masks(x, z));
        }
    }

    [Fact]
    public void Different_seeds_give_different_ground()
    {
        var a = Terrain.Generate(1);
        var b = Terrain.Generate(2);
        Assert.Contains(Grid(step: 3.7f), p => MathF.Abs(a.Height(p.x, p.z) - b.Height(p.x, p.z)) > 0.01f);
    }

    [Fact]
    public void Trench_centreline_is_1_4_to_2_0_m_below_the_ground_3_m_to_either_side()
    {
        var terrain = Terrain.Generate(7);
        var checkedPoints = 0;
        foreach (var line in terrain.Trenches)
        for (var i = 1; i < line.Count - 1; i += 3)
        {
            var point = line[i];
            if (!InsideTerrain(point))
                continue; // the main trench runs on past the edge of the terrain
            var tangent = Vector2.Normalize(line[i + 1] - line[i - 1]);
            var normal = new Vector2(-tangent.Y, tangent.X);
            var floor = terrain.Height(point.X, point.Y);

            foreach (var side in new[] { normal, -normal })
            {
                var beside = point + side * 3f;
                // Skip sides that land in another bend or in the spur.
                if (terrain.DistanceToTrench(beside.X, beside.Y) < 2.9f)
                    continue;
                var drop = terrain.Height(beside.X, beside.Y) - floor;
                Assert.InRange(drop, 1.4f, 2.0f);
                checkedPoints++;
            }
        }

        Assert.True(checkedPoints > 40, $"only {checkedPoints} points were checked");
    }

    [Fact]
    public void Trench_winds_in_smooth_curves_and_has_steep_walls()
    {
        var terrain = Terrain.Generate(7);
        var line = terrain.TrenchCentreline;

        // Smooth: over any metre of trench the direction turns by less than 25 degrees (no zig-zag corners).
        var sharpest = 1f;
        for (var i = 4; i < line.Count - 4; i++)
        {
            var before = Vector2.Normalize(line[i] - line[i - 4]);
            var after = Vector2.Normalize(line[i + 4] - line[i]);
            sharpest = MathF.Min(sharpest, Vector2.Dot(before, after));
        }
        Assert.True(sharpest > MathF.Cos(25f * MathF.PI / 180f), $"a {MathF.Acos(sharpest) * 180f / MathF.PI} degree turn within 1 m");

        // Winding: inside the wide view it strays well away from the straight line between its ends there.
        var inView = line.Where(p => MathF.Abs(p.Y) < 30f).ToList();
        var chord = Vector2.Normalize(inView[^1] - inView[0]);
        var normal = new Vector2(-chord.Y, chord.X);
        var offsets = inView.Select(p => Vector2.Dot(p - inView[0], normal)).ToList();
        Assert.True(offsets.Max() - offsets.Min() > 4f, $"the trench strays only {offsets.Max() - offsets.Min()} m");
        var signChanges = 0;
        for (var i = 8; i < inView.Count; i += 8)
        {
            var c0 = Cross(inView[i - 8], inView[i - 4], inView[i]);
            var c1 = i + 8 < inView.Count ? Cross(inView[i], inView[i + 4], inView[i + 8]) : c0;
            if (MathF.Sign(c0) != MathF.Sign(c1) && MathF.Abs(c0) > 1e-3f && MathF.Abs(c1) > 1e-3f)
                signChanges++;
        }
        Assert.True(signChanges >= 3, $"only {signChanges} changes of bend direction: not an S-shaped trench");

        // Steep walls: across the wall the ground rises over 1.2 m within 0.4 m, at most places along the trench
        // inside the terrain (the spur junction cuts the wall at a slant, so not everywhere).
        var steepPlaces = 0;
        var places = 0;
        for (var i = 10; i < line.Count - 10; i += 10)
        {
            if (!InsideTerrain(line[i]))
                continue;
            var tangent = Vector2.Normalize(line[i + 1] - line[i - 1]);
            var across = new Vector2(-tangent.Y, tangent.X);
            var steepest = 0f;
            for (var s = 0f; s < 2f; s += 0.05f)
            {
                var inner = line[i] + across * s;
                var outer = line[i] + across * (s + 0.4f);
                steepest = MathF.Max(steepest, terrain.Height(outer.X, outer.Y) - terrain.Height(inner.X, inner.Y));
            }

            places++;
            if (steepest > 1.2f)
                steepPlaces++;
        }
        Assert.True(steepPlaces >= places * 0.9f, $"only {steepPlaces} of {places} places have a steep wall");

        static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
    }

    [Fact]
    public void Main_trench_runs_off_the_terrain_beyond_what_any_camera_sees_from_the_default_focus()
    {
        // The farthest ground any screen corner shows at the widest zoom, any pitch and yaw, focus at the centre.
        var farthest = 0f;
        for (var pitch = OrbitCamera.MinPitch; pitch <= OrbitCamera.MaxPitch; pitch += 5f)
        for (var yaw = 0f; yaw < 360f; yaw += 10f)
        {
            var camera = new OrbitCamera { Focus = Vector3.Zero, YawDeg = yaw, PitchDeg = pitch, ViewWidthMetres = OrbitCamera.MaxViewWidth };
            var eye = camera.Position(16f / 9f);
            foreach (var corner in camera.NearPlaneCorners(16f / 9f))
            {
                var dir = Vector3.Normalize(corner - eye);
                var hit = eye + dir * (eye.Y / -dir.Y);
                farthest = MathF.Max(farthest, new Vector2(hit.X, hit.Z).Length());
            }
        }

        var terrain = Terrain.Generate(1);
        var line = terrain.TrenchCentreline;
        foreach (var end in new[] { line[0], line[^1] })
        {
            Assert.True(end.Length() > farthest + 50f, $"trench end {end} is within {farthest} m + 50 m of the focus");
            // The end (and its rounded cap) lies outside the terrain, so no blunt end exists anywhere.
            Assert.True(MathF.Abs(end.Y) > Terrain.OuterHalfZ + Terrain.TrenchTopHalfWidth || MathF.Abs(end.X) > Terrain.OuterHalfX + Terrain.TrenchTopHalfWidth,
                $"trench end {end} is inside the terrain");
        }

        // And it really is cut all the way: deep everywhere along the centreline inside the terrain.
        foreach (var p in line.Where(InsideTerrain))
            Assert.True(terrain.Height(p.X, p.Y) < terrain.GroundHeight(p.X, p.Y) - Terrain.TrenchDepth + 0.01f, $"not cut at {p}");
    }

    [Fact]
    public void Height_is_ground_height_outside_the_trench_and_the_trench_profile_inside()
    {
        var terrain = Terrain.Generate(4);
        var inside = 0;
        foreach (var (x, z) in Grid(step: 0.37f))
        {
            var d = terrain.DistanceToTrench(x, z);
            var ground = terrain.GroundHeight(x, z);
            if (d >= Terrain.TrenchTopHalfWidth)
                Assert.Equal(ground, terrain.Height(x, z));
            else
            {
                inside++;
                Assert.Equal(ground + Terrain.TrenchCut(d), terrain.Height(x, z), 5);
            }
        }

        Assert.True(inside > 500, $"only {inside} samples inside the trench");
        Assert.Equal(-Terrain.TrenchDepth, Terrain.TrenchCut(0f));
        Assert.Equal(-Terrain.TrenchDepth, Terrain.TrenchCut(Terrain.TrenchFloorHalfWidth));
        Assert.Equal(-Terrain.TrenchDepth * 0.5f, Terrain.TrenchCut((Terrain.TrenchFloorHalfWidth + Terrain.TrenchTopHalfWidth) / 2f), 5);
        Assert.Equal(0f, Terrain.TrenchCut(Terrain.TrenchTopHalfWidth));
    }

    [Fact]
    public void Distance_to_trench_is_the_nearest_of_the_cuts()
    {
        var terrain = Terrain.Generate(2);
        foreach (var (x, z) in Grid(step: 1.9f))
        {
            var nearest = Enumerable.Range(0, Terrain.CutCount).Min(c => terrain.DistanceToCut(c, x, z));
            Assert.Equal(nearest, terrain.DistanceToTrench(x, z));
        }

        Assert.Equal(0f, terrain.DistanceToCut(2, terrain.PitCentre.X, terrain.PitCentre.Y));
    }

    [Fact]
    public void Furrows_repeat_every_0_7_m()
    {
        Assert.Equal(0.7f, Terrain.FurrowSpacing);
        var terrain = Terrain.Generate(1);
        var along = Vector2.Normalize(new Vector2(0.523f, 0.852f));
        var across = new Vector2(along.Y, -along.X);
        float samePhase = 0f, halfPhase = 0f;
        for (var i = 0; i < 100; i++)
        {
            var p = new Vector2(-45f, -30f) + along * (i * 0.2f);
            var h = terrain.Height(p.X, p.Y);
            samePhase += MathF.Abs(terrain.Height(p.X + across.X * 0.7f, p.Y + across.Y * 0.7f) - h);
            halfPhase += MathF.Abs(terrain.Height(p.X + across.X * 0.35f, p.Y + across.Y * 0.35f) - h);
        }

        Assert.True(samePhase < halfPhase * 0.6f, $"one period apart differs by {samePhase}, half a period by {halfPhase}");
    }
    [Fact]
    public void AddCrater_lowers_the_centre_and_raises_a_rim()
    {
        var terrain = Terrain.Generate(3);
        var centreBefore = terrain.Height(0f, 0f);
        var rimBefore = Enumerable.Range(0, 16).Select(i => RimPoint(i)).Select(p => terrain.Height(p.X, p.Y)).ToArray();

        terrain.AddCrater(Vector2.Zero, 3f);

        Assert.True(terrain.Height(0f, 0f) <= centreBefore - 0.5f);
        var rimAfter = Enumerable.Range(0, 16).Select(i => RimPoint(i)).Select(p => terrain.Height(p.X, p.Y)).ToArray();
        for (var i = 0; i < 16; i++)
            Assert.True(rimAfter[i] > rimBefore[i] + 0.1f, $"rim point {i} rose only {rimAfter[i] - rimBefore[i]} m");
        Assert.True(terrain.Masks(0f, 0f).Z > 0.9f, "the crater floor is scorched");

        static Vector2 RimPoint(int i)
        {
            var angle = i * MathF.Tau / 16f;
            return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 3.3f;
        }
    }

    [Fact]
    public void Masks_stay_in_range_and_mark_trench_and_field()
    {
        var terrain = Terrain.Generate(5);
        foreach (var (x, z) in Grid(step: 1.3f))
        {
            var m = terrain.Masks(x, z);
            foreach (var c in new[] { m.X, m.Y, m.Z, m.W })
                Assert.InRange(c, 0f, 1f);
        }

        var middle = terrain.TrenchCentreline[terrain.TrenchCentreline.Count / 2];
        Assert.True(terrain.Masks(middle.X, middle.Y).X > 0.9f, "trench floor is mud");
        Assert.True(terrain.Masks(middle.X, middle.Y).W < 0.1f, "no furrows in the trench");
        Assert.True(terrain.Masks(-35f, 0f).W > 0.9f, "the field west of the trench is ploughed");
        Assert.Contains(Grid(step: 0.5f), p => terrain.Masks(p.x, p.z).Y > 0.9f);
    }

    [Fact]
    public void Terrain_covers_at_least_260_by_200_m_and_heights_are_finite_and_gentle_outside_the_patch()
    {
        var terrain = Terrain.Generate(9);
        Assert.True(Terrain.OuterHalfX * 2f >= 260f && Terrain.OuterHalfZ * 2f >= 200f);
        for (var x = -Terrain.OuterHalfX; x <= Terrain.OuterHalfX; x += 5f)
        for (var z = -Terrain.OuterHalfZ; z <= Terrain.OuterHalfZ; z += 5f)
        {
            var h = terrain.Height(x, z);
            Assert.True(float.IsFinite(h));
            Assert.InRange(h, -2.5f, 1.5f);
        }
    }

    [Theory]
    [InlineData(25f)]
    [InlineData(65f)]
    public void Ground_seen_at_150_m_zoom_stays_inside_the_terrain(float pitch)
    {
        // Every screen corner ray must hit the terrain, even with the focus at a corner of the patch.
        foreach (var focus in new[] { Vector3.Zero, new Vector3(50f, 0f, 35f), new Vector3(-50f, 0f, -35f) })
        for (var yaw = 0f; yaw < 360f; yaw += 15f)
        {
            var camera = new OrbitCamera { Focus = focus, YawDeg = yaw, PitchDeg = pitch, ViewWidthMetres = 150f };
            var eye = camera.Position(16f / 9f);
            foreach (var corner in camera.NearPlaneCorners(16f / 9f))
            {
                var dir = Vector3.Normalize(corner - eye);
                Assert.True(dir.Y < 0f, "every corner ray points down");
                var t = eye.Y / -dir.Y;
                var hit = eye + dir * t;
                Assert.True(MathF.Abs(hit.X) < Terrain.OuterHalfX - 5f && MathF.Abs(hit.Z) < Terrain.OuterHalfZ - 5f,
                    $"corner ray hits {hit}, outside the terrain (yaw {yaw}, focus {focus})");
            }
        }
    }

    private static bool InsideTerrain(Vector2 p) =>
        MathF.Abs(p.X) < Terrain.OuterHalfX - 10f && MathF.Abs(p.Y) < Terrain.OuterHalfZ - 10f;

    private static IEnumerable<(float x, float z)> Grid(float step)
    {
        for (var x = -Terrain.PatchHalfX; x <= Terrain.PatchHalfX; x += step)
        for (var z = -Terrain.PatchHalfZ; z <= Terrain.PatchHalfZ; z += step)
            yield return (x, z);
    }
}
