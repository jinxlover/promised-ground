using System.Numerics;
using System.Runtime.InteropServices;

namespace WinterLine.Scene;

/// <summary>One trench vertex as the GPU reads it (60 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TrenchVertex
{
    public Vector3 Position;
    public Vector3 Normal;
    /// <summary>xyz: direction of increasing U; w: +1 or -1, so bitangent = w * cross(normal, tangent) points along -V.</summary>
    public Vector4 Tangent;
    /// <summary>Floor: world X and Z in metres. Wall: metres along the wall, metres down from the lip.</summary>
    public Vector2 Uv;
    /// <summary>
    /// x: distance to this vertex's own cut; y: distance to the nearest other cut. See <see cref="TrenchMesh.IsVisible"/>.
    /// </summary>
    public Vector2 Cut;
    /// <summary><see cref="TrenchMesh.FloorKind"/> or <see cref="TrenchMesh.WallKind"/>.</summary>
    public float Kind;
}

/// <summary>
/// The cut part of the ground as real geometry: for every trench a flat floor strip and two straight, battered
/// walls from the floor up to the lip, and for the pit a floor disc and a ring wall. Every vertex sits on
/// <see cref="Terrain.Height"/>. Where cuts overlap (the spur joining the main trench, the spur entering the
/// pit) each surface is drawn only where no other cut is deeper (<see cref="IsVisible"/>); the fragment shader
/// applies the same test per pixel, so walls open cleanly into each other.
/// </summary>
public sealed class TrenchMesh
{
    public const float FloorKind = 1f;
    public const float WallKind = 2f;
    /// <summary>Used for "no other cut" in <see cref="TrenchVertex.Cut"/>.</summary>
    public const float FarAway = 1000f;
    private const int PitSegments = 96;

    public TrenchVertex[] Vertices { get; }
    public uint[] Indices { get; }

    private TrenchMesh(TrenchVertex[] vertices, uint[] indices)
    {
        Vertices = vertices;
        Indices = indices;
    }

    /// <summary>
    /// How much deeper (in metres of depth) another cut must be before a surface hides. Distances are
    /// interpolated across triangles that differ between the two meshes and can disagree by a centimetre; on a
    /// floor that changes nothing (floors are flat), so a small depth margin is enough to keep floor seams closed.
    /// Inside it both surfaces draw: two floors are the same surface, two walls overlap only in a sliver at their
    /// crease. Comparing depths, not distances, keeps a wall's foot from standing on a neighbour's floor.
    /// </summary>
    public const float HideMargin = 0.02f;

    /// <summary>Depth margin for walls: only rounding slack.</summary>
    public const float WallHideMargin = 0.002f;

    /// <summary>Slack past the lip for interpolated own-cut distances on the wall's top edge.</summary>
    public const float LipSlack = 0.005f;

    /// <summary>
    /// Whether a surface of a cut is the ground at a point, given the distance to its own cut and to the nearest
    /// other cut: it is, if the point lies within its own cut (not past the lip) and no other cut is deeper there.
    /// Mirrors the test in shaders/terrain.frag.
    /// </summary>
    public static bool IsVisible(float self, float other)
    {
        if (self > Terrain.TrenchTopHalfWidth + LipSlack)
            return false; // outside this cut: the ground (or another cut) is drawn there
        // Floors keep the margin (hiding a floor too eagerly opens holes); a wall hides as soon as another cut is
        // deeper, so its foot never shows as a sliver on a neighbour's floor.
        var own = Terrain.TrenchCut(self);
        var margin = self <= Terrain.TrenchFloorHalfWidth ? HideMargin : WallHideMargin;
        return Terrain.TrenchCut(other) >= own - margin;
    }
    public static TrenchMesh Build(Terrain terrain)
    {
        var vertices = new List<TrenchVertex>();
        var indices = new List<uint>();

        // No strip runs past its centreline's ends: the main trench's ends lie off the terrain, and the spur's
        // round ends lie inside the main trench and the pit, which draw them.
        for (var cut = 0; cut < terrain.Trenches.Count; cut++)
            AddTrench(terrain, cut, terrain.Trenches[cut].ToArray(), vertices, indices);
        AddPit(terrain, vertices, indices);

        return new TrenchMesh(vertices.ToArray(), indices.ToArray());
    }

    private static void AddTrench(Terrain terrain, int cut, Vector2[] line, List<TrenchVertex> vertices, List<uint> indices)
    {
        const float wf = Terrain.TrenchFloorHalfWidth;
        const float wt = Terrain.TrenchTopHalfWidth;
        // Across the section: floor at -wf .. wf in 4 steps, then each wall bottom and top.
        float[] floorOffsets = [-wf, -wf * 0.5f, 0f, wf * 0.5f, wf];
        const int perSection = 5 + 4;

        var along = 0f;
        for (var i = 0; i < line.Length; i++)
        {
            if (i > 0)
                along += Vector2.Distance(line[i], line[i - 1]);
            var t2 = Vector2.Normalize(line[Math.Min(i + 1, line.Length - 1)] - line[Math.Max(i - 1, 0)]);
            var n2 = new Vector2(-t2.Y, t2.X);
            var t3 = new Vector3(t2.X, 0f, t2.Y);
            var n3 = new Vector3(n2.X, 0f, n2.Y);

            foreach (var s in floorOffsets)
            {
                var p = line[i] + n2 * s;
                var normal = TerrainMesh.Normal(terrain, p.X, p.Y);
                vertices.Add(Vertex(terrain, cut, p, normal, new Vector3(1f, 0f, 0f), p, FloorKind));
            }

            foreach (var side in new[] { -1f, 1f })
            {
                var bottom = line[i] + n2 * (side * wf);
                var top = line[i] + n2 * (side * wt);
                var yTop = OwnHeight(terrain, cut, top);
                var yBottom = OwnHeight(terrain, cut, bottom);
                // Faces the trench's centre, tilted up by the batter.
                var inward = -side * n3;
                var normal = Vector3.Normalize(inward * MathF.Max(yTop - yBottom, 0.05f) + Vector3.UnitY * (wt - wf));
                // U runs along the trench on both walls; the tangent's handedness sign takes care of the mirror.
                var u = along;
                vertices.Add(Vertex(terrain, cut, bottom, normal, t3, new Vector2(u, yTop - yBottom), WallKind));
                vertices.Add(Vertex(terrain, cut, top, normal, t3, new Vector2(u, 0f), WallKind));
            }
        }

        // Quads between consecutive sections. Within a section: 0..4 floor, 5/6 left wall bottom/top, 7/8 right.
        var baseIndex = (uint)(vertices.Count - line.Length * perSection);
        for (var i = 0; i + 1 < line.Length; i++)
        {
            var a = baseIndex + (uint)(i * perSection);
            var b = a + perSection;
            for (uint k = 0; k < 4; k++)
                Quad(vertices, indices, a + k, a + k + 1, b + k + 1, b + k);
            Quad(vertices, indices, a + 5, a + 6, b + 6, b + 5);
            Quad(vertices, indices, a + 7, a + 8, b + 8, b + 7);
        }
    }

    private static void AddPit(Terrain terrain, List<TrenchVertex> vertices, List<uint> indices)
    {
        const float wf = Terrain.TrenchFloorHalfWidth;
        const float wt = Terrain.TrenchTopHalfWidth;
        var centre = terrain.PitCentre;
        const int cut = 2;
        float[] floorRadii = [0f, Terrain.PitRadius * 0.5f, Terrain.PitRadius, Terrain.PitRadius + wf * 0.5f, Terrain.PitRadius + wf];
        const int perSpoke = 5 + 2;

        var start = (uint)vertices.Count;
        for (var k = 0; k <= PitSegments; k++)
        {
            var angle = k * MathF.Tau / PitSegments;
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            foreach (var r in floorRadii)
            {
                var p = centre + dir * r;
                vertices.Add(Vertex(terrain, cut, p, TerrainMesh.Normal(terrain, p.X, p.Y), new Vector3(1f, 0f, 0f), p, FloorKind));
            }

            var bottom = centre + dir * (Terrain.PitRadius + wf);
            var top = centre + dir * (Terrain.PitRadius + wt);
            var yTop = OwnHeight(terrain, cut, top);
            var yBottom = OwnHeight(terrain, cut, bottom);
            var inward = new Vector3(-dir.X, 0f, -dir.Y);
            var normal = Vector3.Normalize(inward * MathF.Max(yTop - yBottom, 0.05f) + Vector3.UnitY * (wt - wf));
            var tangent = new Vector3(-dir.Y, 0f, dir.X);
            var u = angle * (Terrain.PitRadius + wt);
            vertices.Add(Vertex(terrain, cut, bottom, normal, tangent, new Vector2(u, yTop - yBottom), WallKind));
            vertices.Add(Vertex(terrain, cut, top, normal, tangent, new Vector2(u, 0f), WallKind));
        }

        for (var k = 0; k < PitSegments; k++)
        {
            var a = start + (uint)(k * perSpoke);
            var b = a + perSpoke;
            for (uint r = 0; r < 4; r++)
                Quad(vertices, indices, a + r, a + r + 1, b + r + 1, b + r);
            Quad(vertices, indices, a + 5, a + 6, b + 6, b + 5);
        }
    }

    private static TrenchVertex Vertex(Terrain terrain, int cut, Vector2 p, Vector3 normal, Vector3 uDirection, Vector2 uv, float kind)
    {
        var self = terrain.DistanceToCut(cut, p.X, p.Y);
        var nearestOther = FarAway;
        for (var other = 0; other < Terrain.CutCount; other++)
            if (other != cut)
                nearestOther = MathF.Min(nearestOther, terrain.DistanceToCut(other, p.X, p.Y));

        // Tangent frame: T along U (made perpendicular to the normal), bitangent along -V.
        var tangent = Vector3.Normalize(uDirection - normal * Vector3.Dot(uDirection, normal));
        // Floor: V is world Z, so -V is -Z. Wall: V runs down from the lip, so -V is up.
        var minusV = kind == FloorKind ? -Vector3.UnitZ : Vector3.UnitY;
        var handedness = Vector3.Dot(Vector3.Cross(normal, tangent), minusV) >= 0f ? 1f : -1f;

        return new TrenchVertex
        {
            Position = new Vector3(p.X, OwnHeight(terrain, cut, p), p.Y),
            Normal = normal,
            Tangent = new Vector4(tangent, handedness),
            Uv = uv,
            Cut = new Vector2(self, nearestOther),
            Kind = kind,
        };
    }

    /// <summary>
    /// The ground as this cut alone shapes it. Where the surface is visible (this cut is the deepest) it equals
    /// <see cref="Terrain.Height"/>; elsewhere it is hidden, and keeping it on its own profile keeps the visible
    /// part of a half-hidden triangle flat instead of sagging toward the other cut.
    /// </summary>
    public static float OwnHeight(Terrain terrain, int cut, Vector2 p) =>
        terrain.GroundHeight(p.X, p.Y) + Terrain.TrenchCut(terrain.DistanceToCut(cut, p.X, p.Y));

    /// <summary>Two triangles a-b-c, a-c-d, wound so they face the way the vertex normals point.</summary>
    private static void Quad(List<TrenchVertex> vertices, List<uint> indices, uint a, uint b, uint c, uint d)
    {
        var pa = vertices[(int)a].Position;
        var pb = vertices[(int)b].Position;
        var pc = vertices[(int)c].Position;
        var pd = vertices[(int)d].Position;
        var expected = vertices[(int)a].Normal + vertices[(int)c].Normal;
        var face = Vector3.Cross(pb - pa, pc - pa) + Vector3.Cross(pc - pa, pd - pa);
        if (Vector3.Dot(face, expected) >= 0f)
            indices.AddRange([a, b, c, a, c, d]);
        else
            indices.AddRange([a, c, b, a, d, c]);
    }
}
