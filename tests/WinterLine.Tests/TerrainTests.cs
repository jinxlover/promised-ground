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
            var tangent = Vector2.Normalize(line[i + 1] - line[i - 1]);
            var normal = new Vector2(-tangent.Y, tangent.X);
            var floor = terrain.Height(point.X, point.Y);

            foreach (var side in new[] { normal, -normal })
            {
                var beside = point + side * 3f;
                // Skip sides that land in another arm of the zig-zag or in the spur.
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
    public void Trench_has_zig_zag_traverses_and_steep_walls()
    {
        var terrain = Terrain.Generate(7);
        var line = terrain.TrenchCentreline;

        // Traverses: the centreline turns by more than 60 degrees at several distinct corners. The directions are
        // taken 0.5 m either side of the point, so a corner falling between samples still counts in full.
        var sharpTurns = 0;
        for (var i = 4; i < line.Count - 4; i++)
        {
            var before = Vector2.Normalize(line[i - 2] - line[i - 4]);
            var after = Vector2.Normalize(line[i + 4] - line[i + 2]);
            if (Vector2.Dot(before, after) < MathF.Cos(60f * MathF.PI / 180f))
            {
                sharpTurns++;
                i += 8; // one count per corner
            }
        }
        Assert.True(sharpTurns >= 4, $"{sharpTurns} sharp turns");

        // Steep walls: across the wall the ground rises over 1.2 m within 0.4 m, at most places along the trench
        // (corners and the spur junction cut the wall at a slant, so not everywhere).
        var steepPlaces = 0;
        var places = 0;
        for (var i = 10; i < line.Count - 10; i += 10)
        {
            var tangent = Vector2.Normalize(line[i + 1] - line[i - 1]);
            var normal = new Vector2(-tangent.Y, tangent.X);
            var steepest = 0f;
            for (var s = 0f; s < 2f; s += 0.05f)
            {
                var inner = line[i] + normal * s;
                var outer = line[i] + normal * (s + 0.4f);
                steepest = MathF.Max(steepest, terrain.Height(outer.X, outer.Y) - terrain.Height(inner.X, inner.Y));
            }

            places++;
            if (steepest > 1.2f)
                steepPlaces++;
        }
        Assert.True(steepPlaces >= places * 0.7f, $"only {steepPlaces} of {places} places have a steep wall");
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

    private static IEnumerable<(float x, float z)> Grid(float step)
    {
        for (var x = -Terrain.PatchHalfX; x <= Terrain.PatchHalfX; x += step)
        for (var z = -Terrain.PatchHalfZ; z <= Terrain.PatchHalfZ; z += step)
            yield return (x, z);
    }
}
