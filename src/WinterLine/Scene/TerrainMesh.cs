using System.Numerics;
using System.Runtime.InteropServices;

namespace WinterLine.Scene;

/// <summary>One terrain vertex as the GPU reads it (44 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TerrainVertex(Vector3 position, Vector3 normal, Vector4 masks, float trenchDistance)
{
    public Vector3 Position = position;
    public Vector3 Normal = normal;
    /// <summary>Same channels as <see cref="Terrain.Masks"/>.</summary>
    public Vector4 Masks = masks;
    /// <summary><see cref="Terrain.DistanceToTrench"/>: the shader cuts the trench out of the ground below the lip.</summary>
    public float TrenchDistance = trenchDistance;
}

/// <summary>
/// Triangles for the ground with the trenches roofed over (<see cref="Terrain.GroundHeight"/>), built from 2.5 m
/// tiles: 1 cell per tile in the surround, 0.125 m cells on the detailed patch (fine enough for 0.7 m furrows)
/// and 0.25 m cells along the trench outside the patch. Where a tile meets a coarser neighbour its edge vertices
/// are put on the neighbour's straight edge, with the neighbour's interpolated normal, so there are no cracks and
/// no lighting seams. The trench itself is <see cref="TrenchMesh"/>.
/// </summary>
public sealed class TerrainMesh
{
    public const float TileSize = 2.5f;
    public const int SurroundCells = 1;
    public const int PatchCells = 20;        // 0.125 m
    public const int TrenchOutsideCells = 10; // 0.25 m
    /// <summary>Half the step of the central differences used for every vertex normal, whatever the tile's detail.</summary>
    public const float NormalStep = 0.04f;

    private const int TilesX = (int)(Terrain.OuterHalfX * 2f / TileSize);
    private const int TilesZ = (int)(Terrain.OuterHalfZ * 2f / TileSize);

    public TerrainVertex[] Vertices { get; }
    public uint[] Indices { get; }

    private TerrainMesh(TerrainVertex[] vertices, uint[] indices)
    {
        Vertices = vertices;
        Indices = indices;
    }

    public static TerrainMesh Build(Terrain terrain)
    {
        var cells = new int[TilesX * TilesZ];
        for (var tz = 0; tz < TilesZ; tz++)
        for (var tx = 0; tx < TilesX; tx++)
            cells[tz * TilesX + tx] = CellsFor(terrain, tx, tz);

        int Cells(int tx, int tz) =>
            tx < 0 || tz < 0 || tx >= TilesX || tz >= TilesZ ? int.MaxValue : cells[tz * TilesX + tx];

        long vertexCount = 0, indexCount = 0;
        foreach (var n in cells)
        {
            vertexCount += (n + 1) * (n + 1);
            indexCount += n * n * 6;
        }

        var vertices = new TerrainVertex[vertexCount];
        var indices = new uint[indexCount];

        // Tiles are independent, so build them in parallel into precomputed slices.
        var vertexStart = new long[cells.Length];
        var indexStart = new long[cells.Length];
        for (long i = 0, v = 0, x = 0; i < cells.Length; i++)
        {
            vertexStart[i] = v;
            indexStart[i] = x;
            v += (cells[i] + 1) * (cells[i] + 1);
            x += cells[i] * cells[i] * 6;
        }

        Parallel.For(0, cells.Length, tile =>
        {
            var tx = tile % TilesX;
            var tz = tile / TilesX;
            var n = cells[tile];
            var x0 = -Terrain.OuterHalfX + tx * TileSize;
            var z0 = -Terrain.OuterHalfZ + tz * TileSize;
            var step = TileSize / n;

            // Neighbour detail on each side; an edge only needs stitching when the neighbour is coarser.
            var west = Math.Min(n, Cells(tx - 1, tz));
            var east = Math.Min(n, Cells(tx + 1, tz));
            var north = Math.Min(n, Cells(tx, tz - 1));
            var south = Math.Min(n, Cells(tx, tz + 1));

            var v = vertexStart[tile];
            for (var j = 0; j <= n; j++)
            for (var i = 0; i <= n; i++)
            {
                var x = x0 + i * step;
                var z = z0 + j * step;
                (float Height, Vector3 Normal) s;
                if (i == 0 && west < n) s = EdgeSample(terrain, x0, z0, false, j, n, west);
                else if (i == n && east < n) s = EdgeSample(terrain, x0 + TileSize, z0, false, j, n, east);
                else if (j == 0 && north < n) s = EdgeSample(terrain, x0, z0, true, i, n, north);
                else if (j == n && south < n) s = EdgeSample(terrain, x0, z0 + TileSize, true, i, n, south);
                else s = (terrain.GroundHeight(x, z), Normal(terrain, x, z));

                vertices[v++] = new TerrainVertex(new Vector3(x, s.Height, z), s.Normal, terrain.Masks(x, z),
                    terrain.DistanceToTrench(x, z));
            }

            // Counter-clockwise when seen from above (+Y), with the diagonal alternating to avoid a grain.
            var k = indexStart[tile];
            var row = (uint)(n + 1);
            var first = (uint)vertexStart[tile];
            for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                var a = first + (uint)j * row + (uint)i; // (x, z)
                var b = a + 1;                          // (x + 1, z)
                var c = a + row;                        // (x, z + 1)
                var d = c + 1;                          // (x + 1, z + 1)
                if (((i + j) & 1) == 0)
                {
                    indices[k++] = a; indices[k++] = c; indices[k++] = d;
                    indices[k++] = a; indices[k++] = d; indices[k++] = b;
                }
                else
                {
                    indices[k++] = a; indices[k++] = c; indices[k++] = b;
                    indices[k++] = b; indices[k++] = c; indices[k++] = d;
                }
            }
        });

        return new TerrainMesh(vertices, indices);
    }

    private static int CellsFor(Terrain terrain, int tx, int tz)
    {
        var cx = -Terrain.OuterHalfX + (tx + 0.5f) * TileSize;
        var cz = -Terrain.OuterHalfZ + (tz + 0.5f) * TileSize;
        // A tile overlapping the patch (even partly) gets the patch grid.
        var overlapsPatch = MathF.Abs(cx) < Terrain.PatchHalfX + TileSize * 0.5f
            && MathF.Abs(cz) < Terrain.PatchHalfZ + TileSize * 0.5f;
        if (overlapsPatch)
            return PatchCells;
        // Half the tile diagonal plus the trench's reach: the lip and berm need a finer grid than the surround.
        return terrain.DistanceToTrench(cx, cz) < TileSize * 0.7072f + Terrain.TrenchInfluence
            ? TrenchOutsideCells
            : SurroundCells;
    }

    /// <summary>
    /// Height and normal of vertex <paramref name="index"/> (of <paramref name="cells"/>) along a tile edge, placed
    /// on the straight line between the coarser neighbour's own vertices, so it matches what the neighbour draws.
    /// </summary>
    private static (float, Vector3) EdgeSample(Terrain terrain, float x0, float z0, bool alongX, int index, int cells, int coarser)
    {
        var step = TileSize / cells;
        Vector2 At(int k) => new(x0 + (alongX ? k * step : 0f), z0 + (alongX ? 0f : k * step));

        var ratio = cells / coarser;
        var lower = index / ratio * ratio;
        var p0 = At(lower);
        var h0 = terrain.GroundHeight(p0.X, p0.Y);
        var n0 = Normal(terrain, p0.X, p0.Y);
        if (lower == index)
            return (h0, n0);

        var p1 = At(lower + ratio);
        var t = (index - lower) / (float)ratio;
        var h1 = terrain.GroundHeight(p1.X, p1.Y);
        var n1 = Normal(terrain, p1.X, p1.Y);
        return (h0 + (h1 - h0) * t, Vector3.Normalize(Vector3.Lerp(n0, n1, t)));
    }

    /// <summary>The ground normal at a point; the same step everywhere, so a shared vertex gets one normal.</summary>
    public static Vector3 Normal(Terrain terrain, float x, float z)
    {
        const float e = NormalStep;
        var dx = terrain.GroundHeight(x + e, z) - terrain.GroundHeight(x - e, z);
        var dz = terrain.GroundHeight(x, z + e) - terrain.GroundHeight(x, z - e);
        return Vector3.Normalize(new Vector3(-dx, 2f * e, -dz));
    }
}
