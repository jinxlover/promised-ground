using System.Numerics;
using WinterLine.Assets;

namespace WinterLine.Scene;

/// <summary>
/// Bends the Blender revetment modules (plank walls with stakes) along every trench wall and the pit ring, and
/// lays duckboards on the floors, following <see cref="Terrain"/>'s trench lines so boards sit on the wall planes.
/// Module space (tools/blender/build_trenchkit.py): x along the wall 0..1, y up from the floor (1.7 = lip),
/// z from the earth wall into the trench. The result is one static model (identity transform).
/// </summary>
public static class TrenchDressing
{
    /// <summary>Nominal module height in its own space (the lip); stretched to the real floor-to-lip height.</summary>
    public const float ModuleDepth = 1.7f;
    /// <summary>Boards sit this far in front of the earth wall, so they never fight it for depth.</summary>
    public const float WallGap = 0.004f;
    /// <summary>Only dress what the look-test cameras can see (the detailed patch plus a margin).</summary>
    public const float HalfX = Terrain.PatchHalfX + 4f, HalfZ = Terrain.PatchHalfZ + 4f;

    private const float WallRise = (Terrain.TrenchTopHalfWidth - Terrain.TrenchFloorHalfWidth) / Terrain.TrenchDepth;

    public static Model Build(Terrain terrain, IReadOnlyList<Model> revetments, Model? duckboard, int seed)
    {
        if (revetments.Count == 0)
            throw new ArgumentException("At least one revetment module is needed.", nameof(revetments));
        var rng = new Random(seed * 4241 + 7);
        var materials = new List<ModelMaterial>();
        var parts = new Dictionary<int, (List<MeshVertex> V, List<uint> I)>();

        // Trench walls: both sides of the main trench (cut 0) and the spur (cut 1).
        for (var cut = 0; cut < 2; cut++)
        {
            var line = terrain.Trenches[cut];
            foreach (var side in new[] { 1, -1 })
            {
                var path = side > 0 ? line.ToArray() : line.Reverse().ToArray();
                foreach (var run in VisibleRuns(path))
                    DressWall(terrain, run, cut, offset: 0f, closed: false, revetments, rng, materials, parts);
            }
            if (duckboard is not null)
                foreach (var run in VisibleRuns(line.ToArray()))
                    LayDuckboards(terrain, run, cut, duckboard, rng, materials, parts);
        }

        // The pit: a ring round its centre, the wall measured from radius PitRadius.
        var ring = new Vector2[97];
        for (var i = 0; i < ring.Length; i++)
        {
            var a = i / (float)(ring.Length - 1) * MathF.Tau;
            ring[i] = terrain.PitCentre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * Terrain.PitRadius;
        }
        DressWall(terrain, ring, 2, offset: 0f, closed: true, revetments, rng, materials, parts);

        var list = parts.Select(p => new ModelPart(p.Key, p.Value.V.ToArray(), p.Value.I.ToArray())).ToList();
        return Model.FromParts("trench_dressing", materials, list);
    }

    /// <summary>Splits a polyline into the pieces inside the dressed area.</summary>
    private static IEnumerable<Vector2[]> VisibleRuns(Vector2[] path)
    {
        var run = new List<Vector2>();
        foreach (var p in path)
        {
            if (MathF.Abs(p.X) < HalfX && MathF.Abs(p.Y) < HalfZ)
                run.Add(p);
            else if (run.Count > 0)
            {
                if (run.Count > 4)
                    yield return run.ToArray();
                run = [];
            }
        }
        if (run.Count > 4)
            yield return run.ToArray();
    }

    /// <summary>Arc-length lookups along a polyline.</summary>
    private sealed class Path2
    {
        private readonly Vector2[] _p;
        private readonly float[] _s;
        public float Length => _s[^1];

        public Path2(Vector2[] points)
        {
            _p = points;
            _s = new float[points.Length];
            for (var i = 1; i < points.Length; i++)
                _s[i] = _s[i - 1] + Vector2.Distance(points[i - 1], points[i]);
        }

        public (Vector2 Point, Vector2 Tangent) At(float s)
        {
            s = Math.Clamp(s, 0f, Length);
            var i = Array.BinarySearch(_s, s);
            if (i < 0)
                i = ~i - 1;
            i = Math.Clamp(i, 0, _p.Length - 2);
            var seg = _s[i + 1] - _s[i];
            var f = seg > 1e-6f ? (s - _s[i]) / seg : 0f;
            var point = Vector2.Lerp(_p[i], _p[i + 1], f);
            // Smooth tangent: central difference over about half a metre.
            var a = Sample(s - 0.25f);
            var b = Sample(s + 0.25f);
            var t = b - a;
            return (point, t.LengthSquared() > 1e-10f ? Vector2.Normalize(t) : Vector2.UnitY);
        }

        private Vector2 Sample(float s)
        {
            s = Math.Clamp(s, 0f, Length);
            var i = Array.BinarySearch(_s, s);
            if (i < 0)
                i = ~i - 1;
            i = Math.Clamp(i, 0, _p.Length - 2);
            var seg = _s[i + 1] - _s[i];
            return Vector2.Lerp(_p[i], _p[i + 1], seg > 1e-6f ? (s - _s[i]) / seg : 0f);
        }
    }

    /// <summary>Points to the wall on the right of the walking direction (x z plane); with the module's x along
    /// the walk, y up and z into the trench this keeps the frame right-handed.</summary>
    private static Vector2 RightOf(Vector2 t) => new(t.Y, -t.X);

    private static void DressWall(Terrain terrain, Vector2[] centre, int cut, float offset, bool closed,
        IReadOnlyList<Model> modules, Random rng, List<ModelMaterial> materials,
        Dictionary<int, (List<MeshVertex> V, List<uint> I)> parts)
    {
        var path = new Path2(centre);
        // The wall is longer or shorter than the centreline on bends; size slots by the wall's mid height.
        var mid = (Terrain.TrenchFloorHalfWidth + Terrain.TrenchTopHalfWidth) / 2f;
        var wallLength = cut == 2 ? path.Length * (Terrain.PitRadius + mid) / Terrain.PitRadius : path.Length;
        var slots = Math.Max(1, (int)MathF.Round(wallLength / 1.0f));
        var slotArc = path.Length / slots;

        for (var k = 0; k < slots; k++)
        {
            // Skip a slot where the wall opens into another cut (spur junction, pit entrance).
            var open = false;
            for (var f = 0f; f <= 1.001f; f += 0.25f)
            {
                var (c, t) = path.At((k + f) * slotArc);
                var lip = c + RightOf(t) * Terrain.TrenchTopHalfWidth;
                var foot = c + RightOf(t) * Terrain.TrenchFloorHalfWidth;
                for (var other = 0; other < Terrain.CutCount; other++)
                {
                    if (other == cut)
                        continue;
                    if (terrain.DistanceToCut(other, lip.X, lip.Y) < Terrain.TrenchTopHalfWidth + 0.15f ||
                        terrain.DistanceToCut(other, foot.X, foot.Y) < Terrain.TrenchTopHalfWidth + 0.15f)
                        open = true;
                }
            }
            if (open)
                continue;

            var module = modules[rng.Next(modules.Count)];
            foreach (var part in module.Lods[0].Parts)
            {
                var (vertices, indices) = Target(module, part, materials, parts);
                var start = (uint)vertices.Count;
                foreach (var v in part.Vertices)
                {
                    var s = (k + Math.Clamp(v.Position.X, -0.05f, 1.05f)) * slotArc;
                    var (c, t) = path.At(closed ? (s % path.Length + path.Length) % path.Length : s);
                    var right = RightOf(t);
                    var foot = c + right * Terrain.TrenchFloorHalfWidth;
                    var top = c + right * Terrain.TrenchTopHalfWidth;
                    var floorY = terrain.Height(foot.X, foot.Y);
                    var lipY = terrain.GroundHeight(top.X, top.Y);
                    var scale = (lipY - floorY) / ModuleDepth;
                    var f = Math.Clamp(v.Position.Y / ModuleDepth, 0f, 1f);
                    var wall = Terrain.TrenchFloorHalfWidth + (Terrain.TrenchTopHalfWidth - Terrain.TrenchFloorHalfWidth) * f;
                    var lateral = wall - v.Position.Z - WallGap;
                    var xz = c + right * lateral;
                    var position = new Vector3(xz.X, floorY + v.Position.Y * scale, xz.Y);

                    // Frame: x along the walk, z into the trench (leaning with the battered wall), y = z cross x.
                    var along = new Vector3(t.X, 0f, t.Y);
                    var into = Vector3.Normalize(new Vector3(-right.X, WallRise, -right.Y));
                    var up = Vector3.Normalize(Vector3.Cross(into, along));
                    var normal = Vector3.Normalize(along * v.Normal.X + up * v.Normal.Y + into * v.Normal.Z);
                    var tangent = Vector3.Normalize(along * v.Tangent.X + up * v.Tangent.Y + into * v.Tangent.Z);
                    vertices.Add(v with { Position = position, Normal = normal, Tangent = new Vector4(tangent, v.Tangent.W) });
                }
                foreach (var i in part.Indices)
                    indices.Add(start + i);
            }
        }
    }

    private static void LayDuckboards(Terrain terrain, Vector2[] centre, int cut, Model board, Random rng,
        List<ModelMaterial> materials, Dictionary<int, (List<MeshVertex> V, List<uint> I)> parts)
    {
        var path = new Path2(centre);
        var slots = (int)(path.Length / 1.02f);
        for (var k = 0; k < slots; k++)
        {
            if (rng.NextDouble() < 0.3)
                continue; // some boards missing or sunk in the mud
            var (c0, _) = path.At(k * 1.02f);
            var (c1, _) = path.At(k * 1.02f + 1f);
            var blocked = false;
            for (var other = 0; other < Terrain.CutCount; other++)
                if (other != cut && (terrain.DistanceToCut(other, c0.X, c0.Y) < 1.2f || terrain.DistanceToCut(other, c1.X, c1.Y) < 1.2f))
                    blocked = true;
            if (blocked)
                continue;
            var sink = (float)rng.NextDouble() * 0.02f;
            var shift = ((float)rng.NextDouble() - 0.5f) * 0.12f;
            foreach (var part in board.Lods[0].Parts)
            {
                var (vertices, indices) = Target(board, part, materials, parts);
                var start = (uint)vertices.Count;
                foreach (var v in part.Vertices)
                {
                    var (c, t) = path.At(k * 1.02f + Math.Clamp(v.Position.X, -0.05f, 1.05f));
                    var along = new Vector3(t.X, 0f, t.Y);
                    var across = Vector3.Cross(along, Vector3.UnitY); // module +z
                    var xz = c + new Vector2(across.X, across.Z) * (v.Position.Z + shift);
                    var floorY = terrain.Height(xz.X, xz.Y);
                    var position = new Vector3(xz.X, floorY + v.Position.Y - sink, xz.Y);
                    var normal = Vector3.Normalize(along * v.Normal.X + Vector3.UnitY * v.Normal.Y + across * v.Normal.Z);
                    var tangent = Vector3.Normalize(along * v.Tangent.X + Vector3.UnitY * v.Tangent.Y + across * v.Tangent.Z);
                    vertices.Add(v with { Position = position, Normal = normal, Tangent = new Vector4(tangent, v.Tangent.W) });
                }
                foreach (var i in part.Indices)
                    indices.Add(start + i);
            }
        }
    }

    private static (List<MeshVertex> V, List<uint> I) Target(Model module, ModelPart part, List<ModelMaterial> materials,
        Dictionary<int, (List<MeshVertex> V, List<uint> I)> parts)
    {
        var material = module.Materials[part.Material];
        var index = materials.FindIndex(m => m == material);
        if (index < 0)
        {
            materials.Add(material);
            index = materials.Count - 1;
        }
        if (!parts.TryGetValue(index, out var lists))
        {
            lists = ([], []);
            parts[index] = lists;
        }
        return lists;
    }
}
