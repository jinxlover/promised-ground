using System.Numerics;
using Dirtside.Gfx;
using Dirtside.Gore;

namespace Dirtside.Render.Rt;

/// <summary>
/// RT: broken-off parts as meshes rays can hit (docs/rt/PLAN.md T3): one mesh for each shape, from its second level, built when the shapes are
/// uploaded (Gore/GorePieces.cs, which also keeps the pieces' places on this side and fills the scene: the card's own memory is never read back).
/// Drops, strings, sheets and mist cast nothing.
/// </summary>
public sealed class RtGore(GpuContext gpu) : IDisposable
{
    /// <summary>Most pieces in the scene, how near where the camera looks they must be (m, across the ground), and how big a lying one (m, radius). One in the air is in whatever its size.</summary>
    public const int Most = 2000; public const float Range = 60f, SmallestLying = 0.15f;
    /// <summary>What a bounce off a piece is coloured: dark wet meat and shell.</summary>
    public static readonly Vector4 Tone = new(0.10f, 0.06f, 0.05f, 0);

    private readonly List<Blas> _all = []; private ulong[] _address = [];
    /// <summary>Last frame: pieces in the scene, and those left out because <see cref="Most"/> or the scene was full.</summary>
    public int Last { get; set; }
    public int LastDropped { get; set; }

    /// <summary>What rays hit of a shape: its second level (its only one if it has no other), about its middle of mass, at size 1. Null: nothing.</summary>
    public static (float[] Positions, uint[] Indices)? Mesh(PieceShapes shapes, int shape)
    {
        var levels = shapes.All[shape].Levels; if (levels.Length == 0) return null; var m = levels[Math.Min(1, levels.Length - 1)]; if (m.IndexCount < 3) return null;
        var indices = new uint[m.IndexCount / 3 * 3]; uint most = 0; for (var i = 0; i < indices.Length; i++) { indices[i] = shapes.Indices[m.FirstIndex + i]; most = Math.Max(most, indices[i]); }
        if (most < 2) return null;
        var positions = new float[(most + 1) * 3]; for (var v = 0; v <= most; v++) { var p = shapes.Vertices[m.VertexOffset + v].Position; positions[v * 3] = p.X; positions[v * 3 + 1] = p.Y; positions[v * 3 + 2] = p.Z; }
        return (positions, indices);
    }

    /// <summary>Builds the meshes of the shapes that have none yet (the list only grows), all in one go.</summary>
    public void Build(PieceShapes shapes)
    {
        var from = _address.Length; if (shapes.All.Count <= from) return;
        var sources = new List<BlasSource>(); var of = new List<int>();
        for (var s = from; s < shapes.All.Count; s++) if (Mesh(shapes, s) is { } mesh) { sources.Add(new BlasSource(mesh.Positions, mesh.Indices)); of.Add(s); }
        var made = Blas.BuildMany(gpu, sources); _all.AddRange(made);
        Array.Resize(ref _address, shapes.All.Count); for (var i = 0; i < made.Length; i++) _address[of[i]] = made[i].Address.Value;
    }

    /// <summary>The mesh of a shape (0: none).</summary>
    public ulong Of(int shape) => (uint)shape < (uint)_address.Length ? _address[shape] : 0;

    /// <summary>gore_piece.vert: how far what lies there has sunk towards the ground (0..0.72), by its age in seconds and its own chance number.</summary>
    public static float Sunk(float age, float chance)
    {
        var t = Math.Clamp((age - 2.5f) / (11f - 2.5f), 0f, 1f); return t * t * (3 - 2 * t) * (0.42f + 0.30f * chance);
    }

    /// <summary>gore_piece.vert as one matrix: size, turn, place (in the picture), and its sinking as a squash of its height towards the
    /// <paramref name="ground"/> under it (the drawn piece squashes only what is above the ground; a mesh can only be squashed whole).</summary>
    public static Matrix4x4 PieceMatrix(Vector3 at, Quaternion turn, float size, float sunk, float ground)
    {
        var m = Matrix4x4.CreateScale(size) * Matrix4x4.CreateFromQuaternion(turn); var y = at.Y;
        if (sunk > 0) { var keep = 1 - sunk; m.M12 *= keep; m.M22 *= keep; m.M32 *= keep; y = ground + (at.Y - ground) * keep - 0.015f * sunk; }
        m.M41 = at.X; m.M42 = y; m.M43 = at.Z; return m;
    }

    public void Dispose() { foreach (var b in _all) b?.Dispose(); _all.Clear(); }
}
