using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class TrenchMeshTests
{
    private static readonly Terrain Ground = Terrain.Generate(1);
    private static readonly TrenchMesh Mesh = TrenchMesh.Build(Ground);

    [Fact]
    public void Visible_vertices_sit_on_Terrain_Height()
    {
        var checkedVertices = 0;
        foreach (var v in Mesh.Vertices)
        {
            // Strictly the deepest cut here (no margin): this surface is the ground.
            const float wf = Terrain.TrenchFloorHalfWidth;
            if (!InsidePatch(v.Position) || MathF.Max(v.Cut.Y, wf) < MathF.Max(v.Cut.X, wf))
                continue;
            var expected = Ground.Height(v.Position.X, v.Position.Z);
            Assert.True(MathF.Abs(v.Position.Y - expected) < 0.003f,
                $"vertex at {v.Position} is {v.Position.Y - expected} m off the ground (kind {v.Kind})");
            checkedVertices++;
        }

        Assert.True(checkedVertices > 1000, $"only {checkedVertices} vertices checked");
    }

    [Fact]
    public void Trench_mesh_covers_the_whole_cut_with_no_holes()
    {
        // Every point of the patch that lies inside a cut (below the lip) is drawn by exactly the trench mesh:
        // some triangle covers it, passes the visibility test there and has the ground's height.
        var grid = new TriangleGrid(Mesh);
        var samples = 0;
        for (var x = -Terrain.PatchHalfX; x <= Terrain.PatchHalfX; x += 0.093f)
        for (var z = -Terrain.PatchHalfZ; z <= Terrain.PatchHalfZ; z += 0.093f)
        {
            if (Ground.DistanceToTrench(x, z) > Terrain.TrenchTopHalfWidth - 0.03f)
                continue;
            samples++;
            var expected = Ground.Height(x, z);
            var best = float.MaxValue;
            var hits = grid.Hits(new Vector2(x, z)).ToList();
            foreach (var (y, cut) in hits)
                if (TrenchMesh.IsVisible(cut.X, cut.Y))
                    best = MathF.Min(best, MathF.Abs(y - expected));
            Assert.True(best < 0.02f, $"no visible trench surface at ({x}, {z}), height {expected}: "
                + string.Join("; ", hits.Select(h => $"y {h.Y} cut {h.Cut}")));
        }

        Assert.True(samples > 5000, $"only {samples} samples inside the trench");
    }

    [Fact]
    public void Every_drawn_point_of_every_triangle_lies_on_Terrain_Height()
    {
        // Samples the inside of each triangle the way the GPU does: interpolated position and cut distances,
        // the shader's visibility test, then the height there must be the ground's. Only where two cuts are
        // within the hide margin of each other (the crease sliver where both may draw) is a wall allowed off,
        // and then by at most the wall height the margin spans.
        const float wf = Terrain.TrenchFloorHalfWidth;
        // Margin plus a centimetre of interpolated distance on the wall's slope.
        const float creaseAllowance = TrenchMesh.HideMargin + Terrain.TrenchDepth * 0.01f
            / (Terrain.TrenchTopHalfWidth - Terrain.TrenchFloorHalfWidth);
        const int n = 6;
        var failures = new List<string>();
        var samples = 0;
        for (var i = 0; i < Mesh.Indices.Length; i += 3)
        {
            var a = Mesh.Vertices[Mesh.Indices[i]];
            var b = Mesh.Vertices[Mesh.Indices[i + 1]];
            var c = Mesh.Vertices[Mesh.Indices[i + 2]];
            if (!InsidePatch(a.Position))
                continue;
            for (var u = 0; u <= n; u++)
            for (var v = 0; u + v <= n; v++)
            {
                var wb = (u + 0.25f) / (n + 1f);
                var wc = (v + 0.25f) / (n + 1f);
                var wa = 1f - wb - wc;
                var p = wa * a.Position + wb * b.Position + wc * c.Position;
                var cut = wa * a.Cut + wb * b.Cut + wc * c.Cut;
                if (!TrenchMesh.IsVisible(cut.X, cut.Y))
                    continue;
                samples++;
                var error = p.Y - Ground.Height(p.X, p.Z);
                var nearCrease = MathF.Abs(MathF.Max(cut.Y, wf) - MathF.Max(cut.X, wf)) < 0.01f + TrenchMesh.HideMargin * 0.15f;
                var allowed = nearCrease ? creaseAllowance : 0.02f;
                if (MathF.Abs(error) > allowed && failures.Count < 20)
                    failures.Add($"({p.X:F2}, {p.Z:F2}) {error:+0.000;-0.000} m, kind {a.Kind}, cut {cut}");
            }
        }

        Assert.True(samples > 100_000, $"only {samples} samples");
        Assert.True(failures.Count == 0, "drawn trench surface off the ground at: " + string.Join("; ", failures));
    }

    [Fact]
    public void Walls_are_steep_and_face_into_the_trench()
    {
        var walls = 0;
        for (var i = 0; i < Mesh.Indices.Length; i += 3)
        {
            var a = Mesh.Vertices[Mesh.Indices[i]];
            if (a.Kind != TrenchMesh.WallKind || !InsidePatch(a.Position) || !TrenchMesh.IsVisible(a.Cut.X, a.Cut.Y))
                continue;
            var b = Mesh.Vertices[Mesh.Indices[i + 1]];
            var c = Mesh.Vertices[Mesh.Indices[i + 2]];
            // Only triangles drawn in full (half-hidden ones at a junction lean into the other trench).
            if (!TrenchMesh.IsVisible(b.Cut.X, b.Cut.Y) || !TrenchMesh.IsVisible(c.Cut.X, c.Cut.Y))
                continue;
            var face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            if (face.Length() < 1e-6f)
                continue;
            face = Vector3.Normalize(face);

            // Front faces (counter-clockwise, the side the renderer draws) look up and into the trench.
            Assert.True(Vector3.Dot(face, a.Normal) > 0.9f, $"wall triangle at {a.Position} is wound away from its normal");
            Assert.True(face.Y > 0f && face.Y < MathF.Sin(15f * MathF.PI / 180f) + 0.05f,
                $"wall at {a.Position} leans {MathF.Asin(face.Y) * 180f / MathF.PI} degrees from vertical");
            var centre = (a.Position + b.Position + c.Position) / 3f;
            var step = centre + new Vector3(face.X, 0f, face.Z) * 0.1f;
            Assert.True(Ground.DistanceToTrench(step.X, step.Z) < Ground.DistanceToTrench(centre.X, centre.Z),
                $"wall at {centre} faces away from the trench");
            walls++;
        }

        Assert.True(walls > 500, $"only {walls} wall triangles");
    }

    [Fact]
    public void Floor_triangles_face_up()
    {
        for (var i = 0; i < Mesh.Indices.Length; i += 3)
        {
            var a = Mesh.Vertices[Mesh.Indices[i]];
            if (a.Kind != TrenchMesh.FloorKind)
                continue;
            var b = Mesh.Vertices[Mesh.Indices[i + 1]];
            var c = Mesh.Vertices[Mesh.Indices[i + 2]];
            var face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            if (face.Length() < 1e-9f)
                continue; // the pit's centre spokes meet in a point
            Assert.True(face.Y > 0f, $"floor triangle at {a.Position} faces down");
        }
    }

    [Theory]
    [InlineData(0.1f, 1000f, true)]    // a floor with no other cut near
    [InlineData(0.1f, 0.2f, true)]     // two floors overlapping: the same surface, both may draw
    [InlineData(0.75f, 0.1f, false)]   // a wall inside another trench's floor
    [InlineData(0.75f, 0.70f, false)]  // a wall where another trench is deeper (it opens there)
    [InlineData(0.75f, 0.7502f, true)] // two walls at their crease: the shallower-or-equal one draws
    [InlineData(0.6285f, 0.3f, false)] // a wall's foot over another trench's floor: hidden
    [InlineData(0.1f, 0.7f, true)]     // a floor beside another trench's wall
    [InlineData(0.62f, 0.61f, true)]   // floor edge against another floor: same depth
    [InlineData(0.9f, 1000f, false)]   // past its own lip: not part of this cut at all
    public void Visibility_hides_a_surface_only_where_another_cut_is_deeper(float self, float other, bool visible)
    {
        Assert.Equal(visible, TrenchMesh.IsVisible(self, other));
    }
    private static bool InsidePatch(Vector3 p) =>
        MathF.Abs(p.X) < Terrain.PatchHalfX && MathF.Abs(p.Z) < Terrain.PatchHalfZ;

    /// <summary>Trench triangles bucketed on a 1 m grid by their footprint, for "which triangles cover this point".</summary>
    private sealed class TriangleGrid
    {
        private readonly Dictionary<(int, int), List<int>> _buckets = [];
        private readonly TrenchMesh _mesh;

        public TriangleGrid(TrenchMesh mesh)
        {
            _mesh = mesh;
            for (var i = 0; i < mesh.Indices.Length; i += 3)
            {
                var a = mesh.Vertices[mesh.Indices[i]].Position;
                var b = mesh.Vertices[mesh.Indices[i + 1]].Position;
                var c = mesh.Vertices[mesh.Indices[i + 2]].Position;
                if (!InsidePatch(a) && !InsidePatch(b) && !InsidePatch(c))
                    continue;
                for (var bx = (int)MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))); bx <= (int)MathF.Floor(MathF.Max(a.X, MathF.Max(b.X, c.X))); bx++)
                for (var bz = (int)MathF.Floor(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))); bz <= (int)MathF.Floor(MathF.Max(a.Z, MathF.Max(b.Z, c.Z))); bz++)
                {
                    if (!_buckets.TryGetValue((bx, bz), out var list))
                        _buckets[(bx, bz)] = list = [];
                    list.Add(i);
                }
            }
        }

        /// <summary>Height and interpolated cut distances of every triangle whose footprint covers <paramref name="p"/>.</summary>
        public IEnumerable<(float Y, Vector2 Cut)> Hits(Vector2 p)
        {
            if (!_buckets.TryGetValue(((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y)), out var list))
                yield break;
            foreach (var i in list)
            {
                var a = _mesh.Vertices[_mesh.Indices[i]];
                var b = _mesh.Vertices[_mesh.Indices[i + 1]];
                var c = _mesh.Vertices[_mesh.Indices[i + 2]];
                var a2 = new Vector2(a.Position.X, a.Position.Z);
                var b2 = new Vector2(b.Position.X, b.Position.Z);
                var c2 = new Vector2(c.Position.X, c.Position.Z);
                var area = Cross(b2 - a2, c2 - a2);
                if (MathF.Abs(area) < 1e-7f)
                    continue;
                var wb = Cross(p - a2, c2 - a2) / area;
                var wc = Cross(b2 - a2, p - a2) / area;
                var wa = 1f - wb - wc;
                const float slack = -1e-4f;
                if (wa < slack || wb < slack || wc < slack)
                    continue;
                yield return (wa * a.Position.Y + wb * b.Position.Y + wc * c.Position.Y, wa * a.Cut + wb * b.Cut + wc * c.Cut);
            }
        }

        private static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
    }
}
