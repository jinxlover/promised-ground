using System.Numerics;
using WinterLine.Render;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class MeshChunkTests
{
    private static readonly TerrainMesh Ground = TerrainMesh.Build(Terrain.Generate(1));

    private static (uint[] Indices, MeshChunk[] Chunks) Chunked() =>
        MeshChunks.Build(i => Ground.Vertices[i].Position, Ground.Indices, TerrainPass.ChunkMetres);

    private static string Key(uint a, uint b, uint c) => $"{a},{b},{c}";

    [Fact]
    public void Every_triangle_is_kept_exactly_once_with_its_winding()
    {
        var (indices, chunks) = Chunked();
        Assert.Equal(Ground.Indices.Length, indices.Length);
        var before = new Dictionary<string, int>();
        for (var t = 0; t < Ground.Indices.Length; t += 3)
            before[Key(Ground.Indices[t], Ground.Indices[t + 1], Ground.Indices[t + 2])] = before.GetValueOrDefault(Key(Ground.Indices[t], Ground.Indices[t + 1], Ground.Indices[t + 2])) + 1;
        for (var t = 0; t < indices.Length; t += 3)
        {
            var k = Key(indices[t], indices[t + 1], indices[t + 2]);
            Assert.True(before.TryGetValue(k, out var n) && n > 0, $"triangle {k} is new or repeated");
            before[k] = n - 1;
        }
        Assert.Equal(indices.Length, chunks.Sum(c => c.IndexCount));
        Assert.True(chunks.Length > 50, $"only {chunks.Length} chunks");
    }

    [Fact]
    public void Chunks_tile_the_buffer_and_their_boxes_hold_their_triangles()
    {
        var (indices, chunks) = Chunked();
        var next = 0;
        foreach (var chunk in chunks)
        {
            Assert.Equal(next, chunk.FirstIndex);
            next += chunk.IndexCount;
            for (var i = chunk.FirstIndex; i < chunk.FirstIndex + chunk.IndexCount; i++)
            {
                var p = Ground.Vertices[indices[i]].Position;
                Assert.True(p.X >= chunk.Min.X && p.Y >= chunk.Min.Y && p.Z >= chunk.Min.Z && p.X <= chunk.Max.X && p.Y <= chunk.Max.Y && p.Z <= chunk.Max.Z);
            }
        }
        Assert.Equal(indices.Length, next);
    }

    [Fact]
    public void A_close_view_draws_a_fraction_and_keeps_every_triangle_on_screen()
    {
        var (indices, chunks) = Chunked();
        var camera = OrbitCamera.Preset("extreme");
        var viewProj = camera.ViewProj(16f / 9f);
        Span<Vector4> planes = stackalloc Vector4[6];
        MeshPass.FrustumPlanes(viewProj, planes);
        var runs = new List<(int First, int Count)>();
        MeshChunks.VisibleRuns(chunks, planes, runs);
        var drawn = runs.Sum(r => r.Count);
        Assert.True(drawn < indices.Length / 4, $"extreme view draws {drawn} of {indices.Length} indices");

        // Any triangle with a vertex inside the view must be in a drawn run.
        var inRun = new bool[indices.Length / 3];
        foreach (var (first, count) in runs)
            for (var t = first / 3; t < (first + count) / 3; t++)
                inRun[t] = true;
        for (var t = 0; t < indices.Length / 3; t++)
        {
            for (var v = 0; v < 3; v++)
            {
                var clip = Vector4.Transform(new Vector4(Ground.Vertices[indices[t * 3 + v]].Position, 1f), viewProj);
                var onScreen = clip.W > 0f && MathF.Abs(clip.X) <= clip.W && MathF.Abs(clip.Y) <= clip.W && clip.Z <= clip.W;
                Assert.False(onScreen && !inRun[t], $"triangle {t} is on screen but culled");
            }
        }
    }

    [Fact]
    public void Neighbouring_visible_chunks_merge_into_one_draw()
    {
        MeshChunk[] chunks =
        [
            new(0, 3, Vector3.Zero, Vector3.One), new(3, 6, Vector3.Zero, Vector3.One),
            new(9, 3, new Vector3(100f), new Vector3(101f)), new(12, 3, Vector3.Zero, Vector3.One),
        ];
        // Keep x <= 10 only.
        Vector4[] planes = [new(-1f, 0f, 0f, 10f)];
        var runs = new List<(int First, int Count)>();
        MeshChunks.VisibleRuns(chunks, planes, runs);
        Assert.Equal([(0, 9), (12, 3)], runs);
    }
}
