using System.Numerics;
using System.Runtime.InteropServices;

namespace WinterLine.Scene;

/// <summary>One terrain vertex as the GPU reads it (40 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TerrainVertex(Vector3 position, Vector3 normal, Vector4 masks)
{
    public Vector3 Position = position;
    public Vector3 Normal = normal;
    /// <summary>Same channels as <see cref="Terrain.Masks"/>.</summary>
    public Vector4 Masks = masks;
}

/// <summary>
/// Triangles for the whole terrain, built from 2.5 m tiles: 1 cell per tile in the surround, 0.25 m cells on the
/// detailed patch, 0.125 m cells along the trench (inside or outside the patch) and 0.0625 m cells on tiles that
/// hold a trench wall. Where a tile meets a coarser
/// neighbour its edge vertices are put on the neighbour's straight edge, so there are no cracks.
/// </summary>
public sealed class TerrainMesh
{
    public const float TileSize = 2.5f;
    public const int SurroundCells = 1;
    public const int PatchCells = 10;   // 0.25 m
    public const int TrenchCells = 20;  // 0.125 m
    public const int WallCells = 40;    // 0.0625 m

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
                float y;
                if (i == 0 && west < n) y = EdgeHeight(terrain, x0, z0, false, j, n, west);
                else if (i == n && east < n) y = EdgeHeight(terrain, x0 + TileSize, z0, false, j, n, east);
                else if (j == 0 && north < n) y = EdgeHeight(terrain, x0, z0, true, i, n, north);
                else if (j == n && south < n) y = EdgeHeight(terrain, x0, z0 + TileSize, true, i, n, south);
                else y = terrain.Height(x, z);

                vertices[v++] = new TerrainVertex(new Vector3(x, y, z), Normal(terrain, x, z, step), terrain.Masks(x, z));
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
        // Half the tile diagonal plus the reach: tiles holding a trench wall get the finest grid, any other tile
        // the trench shapes the next finest.
        var distance = terrain.DistanceToTrench(cx, cz);
        if (distance < TileSize * 0.7072f + Terrain.TrenchTopHalfWidth + 0.2f)
            return WallCells;
        if (distance < TileSize * 0.7072f + Terrain.TrenchInfluence)
            return TrenchCells;
        var inPatch = MathF.Abs(cx) < Terrain.PatchHalfX && MathF.Abs(cz) < Terrain.PatchHalfZ;
        return inPatch ? PatchCells : SurroundCells;
    }

    /// <summary>
    /// Height of vertex <paramref name="index"/> (of <paramref name="cells"/>) along a tile edge, placed on the
    /// straight line between the coarser neighbour's own vertices.
    /// </summary>
    private static float EdgeHeight(Terrain terrain, float x0, float z0, bool alongX, int index, int cells, int coarser)
    {
        var ratio = cells / coarser;
        var lower = index / ratio * ratio;
        if (lower == index)
            return terrain.Height(x0 + (alongX ? index : 0) * TileSize / cells, z0 + (alongX ? 0 : index) * TileSize / cells);

        var upper = lower + ratio;
        var t = (index - lower) / (float)ratio;
        var step = TileSize / cells;
        var h0 = terrain.Height(x0 + (alongX ? lower * step : 0f), z0 + (alongX ? 0f : lower * step));
        var h1 = terrain.Height(x0 + (alongX ? upper * step : 0f), z0 + (alongX ? 0f : upper * step));
        return h0 + (h1 - h0) * t;
    }

    private static Vector3 Normal(Terrain terrain, float x, float z, float step)
    {
        var e = MathF.Min(step, 0.5f) * 0.5f;
        var dx = terrain.Height(x + e, z) - terrain.Height(x - e, z);
        var dz = terrain.Height(x, z + e) - terrain.Height(x, z - e);
        return Vector3.Normalize(new Vector3(-dx, 2f * e, -dz));
    }
}
