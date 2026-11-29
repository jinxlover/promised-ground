using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class TerrainMeshTests
{
    private static readonly Terrain Ground = Terrain.Generate(11);
    private static readonly TerrainMesh Mesh = TerrainMesh.Build(Ground);

    [Fact]
    public void Patch_grid_is_no_coarser_than_a_quarter_metre_and_finer_by_the_trench()
    {
        var patchTriangles = 0;
        var trenchTriangles = 0;
        for (var i = 0; i < Mesh.Indices.Length; i += 3)
        {
            var a = Mesh.Vertices[Mesh.Indices[i]].Position;
            var b = Mesh.Vertices[Mesh.Indices[i + 1]].Position;
            var c = Mesh.Vertices[Mesh.Indices[i + 2]].Position;
            var centre = (a + b + c) / 3f;
            if (MathF.Abs(centre.X) > Terrain.PatchHalfX || MathF.Abs(centre.Z) > Terrain.PatchHalfZ)
                continue;

            var longest = MathF.Max(Flat(a - b), MathF.Max(Flat(b - c), Flat(c - a)));
            Assert.True(longest <= 0.25f * MathF.Sqrt(2f) + 1e-3f, $"triangle at {centre} has a {longest} m edge");
            patchTriangles++;

            if (Ground.DistanceToTrench(centre.X, centre.Z) < 1.5f)
            {
                Assert.True(longest <= 0.125f * MathF.Sqrt(2f) + 1e-3f,
                    $"trench triangle at {centre} has a {longest} m edge");
                trenchTriangles++;
            }

            // The steep walls get the finest grid, so their edges do not saw-tooth at the extreme zoom.
            var d = Ground.DistanceToTrench(centre.X, centre.Z);
            if (d > Terrain.TrenchFloorHalfWidth - 0.1f && d < Terrain.TrenchTopHalfWidth + 0.1f)
                Assert.True(longest <= 0.0625f * MathF.Sqrt(2f) + 1e-3f,
                    $"wall triangle at {centre} has a {longest} m edge");
        }

        Assert.True(patchTriangles > 100_000);
        Assert.True(trenchTriangles > 1_000);
    }

    [Fact]
    public void Mesh_covers_the_whole_terrain()
    {
        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        foreach (var v in Mesh.Vertices)
        {
            min = Vector2.Min(min, new Vector2(v.Position.X, v.Position.Z));
            max = Vector2.Max(max, new Vector2(v.Position.X, v.Position.Z));
        }

        Assert.Equal(-Terrain.OuterHalfX, min.X, 3);
        Assert.Equal(-Terrain.OuterHalfZ, min.Y, 3);
        Assert.Equal(Terrain.OuterHalfX, max.X, 3);
        Assert.Equal(Terrain.OuterHalfZ, max.Y, 3);
    }

    [Fact]
    public void Vertices_follow_the_terrain_and_have_upward_unit_normals()
    {
        for (var i = 0; i < Mesh.Vertices.Length; i += 97)
        {
            var v = Mesh.Vertices[i];
            Assert.Equal(1f, v.Normal.Length(), 3);
            Assert.True(v.Normal.Y > 0f);
        }

        // Away from tile borders a vertex sits exactly on the height function.
        var inside = Mesh.Vertices.First(v => MathF.Abs(v.Position.X - 1.25f) < 1e-4f && MathF.Abs(v.Position.Z - 0.75f) < 1e-4f);
        Assert.Equal(Ground.Height(1.25f, 0.75f), inside.Position.Y, 4);
    }

    [Fact]
    public void Mesh_has_no_cracks_between_tiles_of_different_detail()
    {
        // Every edge used by only one triangle is either on the outer border or lies on a longer
        // one-sided edge from the coarser neighbour, with its end heights on that edge's straight line.
        var edges = new Dictionary<(long, long), int>();
        for (var i = 0; i < Mesh.Indices.Length; i += 3)
        for (var k = 0; k < 3; k++)
        {
            var key = EdgeKey(Mesh.Vertices[Mesh.Indices[i + k]].Position, Mesh.Vertices[Mesh.Indices[i + (k + 1) % 3]].Position);
            edges[key] = edges.GetValueOrDefault(key) + 1;
        }

        var positions = new Dictionary<long, Vector3>();
        foreach (var v in Mesh.Vertices)
        {
            var id = PointId(v.Position);
            if (positions.TryGetValue(id, out var other))
                Assert.Equal(other.Y, v.Position.Y, 4);
            else
                positions[id] = v.Position;
        }

        var lonely = edges.Where(e => e.Value == 1).Select(e => (positions[e.Key.Item1], positions[e.Key.Item2])).ToList();
        var interior = lonely.Where(e => !OnOuterBorder(e.Item1) || !OnOuterBorder(e.Item2)).ToList();
        Assert.NotEmpty(interior);

        // Group by the axis-aligned line the edge lies on.
        var byLine = interior.GroupBy(e => LineKey(e.Item1, e.Item2)).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var (line, list) in byLine)
        {
            foreach (var (a, b) in list)
            {
                foreach (var p in new[] { a, b })
                {
                    var coarse = list.FirstOrDefault(e => Length(e) > Length((a, b)) + 1e-3f && Contains(e, p));
                    if (coarse == default)
                        continue; // p is an end of the coarse edge itself
                    var t = Along(coarse, p);
                    var expected = coarse.Item1.Y + (coarse.Item2.Y - coarse.Item1.Y) * t;
                    Assert.Equal(expected, p.Y, 3);
                }
            }
        }
    }

    private static float Flat(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);
    private static float Length((Vector3, Vector3) e) => Flat(e.Item2 - e.Item1);

    private static long PointId(Vector3 p) =>
        ((long)MathF.Round(p.X * 64f) << 32) ^ (uint)(int)MathF.Round(p.Z * 64f);

    // Ordered so both windings of a shared edge give the same key.
    private static (long, long) EdgeKey(Vector3 a, Vector3 b)
    {
        var ia = PointId(a);
        var ib = PointId(b);
        return ia < ib ? (ia, ib) : (ib, ia);
    }

    private static bool OnOuterBorder(Vector3 p) =>
        MathF.Abs(MathF.Abs(p.X) - Terrain.OuterHalfX) < 1e-3f || MathF.Abs(MathF.Abs(p.Z) - Terrain.OuterHalfZ) < 1e-3f;

    private static (int axis, int at) LineKey(Vector3 a, Vector3 b) =>
        MathF.Abs(a.X - b.X) < 1e-4f ? (0, (int)MathF.Round(a.X * 64f)) : (1, (int)MathF.Round(a.Z * 64f));

    private static bool Contains((Vector3, Vector3) e, Vector3 p)
    {
        var t = Along(e, p);
        var onLine = Flat(e.Item1 + (e.Item2 - e.Item1) * t - p) < 1e-3f;
        return onLine && t > 1e-4f && t < 1f - 1e-4f;
    }

    private static float Along((Vector3, Vector3) e, Vector3 p)
    {
        var d = new Vector2(e.Item2.X - e.Item1.X, e.Item2.Z - e.Item1.Z);
        var q = new Vector2(p.X - e.Item1.X, p.Z - e.Item1.Z);
        return Vector2.Dot(q, d) / d.LengthSquared();
    }
}
