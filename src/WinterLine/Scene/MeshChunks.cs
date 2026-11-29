using System.Numerics;

namespace WinterLine.Scene;

/// <summary>A run of triangles in a chunked index buffer, with the box round them.</summary>
public readonly record struct MeshChunk(int FirstIndex, int IndexCount, Vector3 Min, Vector3 Max);

/// <summary>
/// Splits a big static mesh (the ground) into square cells on the ground plane so each pass draws only the cells
/// inside its frustum. Triangles are reordered by cell (keeping their order inside a cell); the triangles themselves,
/// and so every pixel they cover, are unchanged.
/// </summary>
public static class MeshChunks
{
    public static (uint[] Indices, MeshChunk[] Chunks) Build(Func<uint, Vector3> position, uint[] indices, float cellMetres)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellMetres);
        if (indices.Length % 3 != 0)
            throw new ArgumentException("The index count must be a multiple of 3.", nameof(indices));
        var triangles = indices.Length / 3;
        var keys = new (int Cz, int Cx, int Tri)[triangles];
        for (var t = 0; t < triangles; t++)
        {
            var c = (position(indices[t * 3]) + position(indices[t * 3 + 1]) + position(indices[t * 3 + 2])) / 3f;
            keys[t] = ((int)MathF.Floor(c.Z / cellMetres), (int)MathF.Floor(c.X / cellMetres), t);
        }
        // Row by row (z, then x), original order inside a cell: a stable sort on the cell.
        Array.Sort(keys, (a, b) => a.Cz != b.Cz ? a.Cz.CompareTo(b.Cz) : a.Cx != b.Cx ? a.Cx.CompareTo(b.Cx) : a.Tri.CompareTo(b.Tri));

        var sorted = new uint[indices.Length];
        var chunks = new List<MeshChunk>();
        var start = 0;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var k = 0; k < triangles; k++)
        {
            if (k > 0 && (keys[k].Cz != keys[k - 1].Cz || keys[k].Cx != keys[k - 1].Cx))
            {
                chunks.Add(new MeshChunk(start * 3, (k - start) * 3, min, max));
                start = k;
                min = new Vector3(float.MaxValue);
                max = new Vector3(float.MinValue);
            }
            var t = keys[k].Tri;
            for (var v = 0; v < 3; v++)
            {
                var index = indices[t * 3 + v];
                sorted[k * 3 + v] = index;
                var p = position(index);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
        }
        if (triangles > 0)
            chunks.Add(new MeshChunk(start * 3, (triangles - start) * 3, min, max));
        return (sorted, chunks.ToArray());
    }

    /// <summary>
    /// The index ranges (first, count) to draw for a frustum given as planes (normal pointing inside; see
    /// Render.MeshPass.FrustumPlanes): visible chunks next to each other in the buffer are merged into one draw.
    /// </summary>
    public static void VisibleRuns(ReadOnlySpan<MeshChunk> chunks, ReadOnlySpan<Vector4> planes, List<(int First, int Count)> runs)
    {
        runs.Clear();
        int first = -1, end = -1;
        foreach (var chunk in chunks)
        {
            if (!BoxVisible(planes, chunk.Min, chunk.Max))
                continue;
            if (chunk.FirstIndex == end)
            {
                end += chunk.IndexCount;
                continue;
            }
            if (first >= 0)
                runs.Add((first, end - first));
            first = chunk.FirstIndex;
            end = chunk.FirstIndex + chunk.IndexCount;
        }
        if (first >= 0)
            runs.Add((first, end - first));
    }

    /// <summary>False only when the box lies wholly outside one of the planes (conservative).</summary>
    public static bool BoxVisible(ReadOnlySpan<Vector4> planes, Vector3 min, Vector3 max)
    {
        foreach (var p in planes)
        {
            // The box corner furthest along the plane's normal.
            var corner = new Vector3(p.X >= 0f ? max.X : min.X, p.Y >= 0f ? max.Y : min.Y, p.Z >= 0f ? max.Z : min.Z);
            // A centimetre of slack, so a box touching the frustum is never dropped by rounding.
            if (p.X * corner.X + p.Y * corner.Y + p.Z * corner.Z + p.W < -0.01f * new Vector3(p.X, p.Y, p.Z).Length())
                return false;
        }
        return true;
    }
}
