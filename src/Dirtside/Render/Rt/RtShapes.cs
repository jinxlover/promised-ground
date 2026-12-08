using Dirtside.Gfx;

namespace Dirtside.Render.Rt;

/// <summary>
/// RT: the plain shapes the box passes draw without vertex buffers, as meshes rays can hit: one unit box and one unit lump of rock, shared by
/// every pass and sized by each instance (Places/BoxPass.cs). The numbers are those of shaders/box_common.glsl and ore_lump_common.glsl.
/// </summary>
public sealed class RtShapes : IDisposable
{
    public const int BoxTriangles = 12, LumpTriangles = 80, LumpPoints = 42;

    /// <summary>x and z from -1 to 1, y from 0 to 1 (a box's Half sizes it: half width, height, half depth).</summary>
    public Blas Box { get; }
    /// <summary>The ore fields' lump on the same footing: a box's Half sizes it as it does the drawn one.</summary>
    public Blas Lump { get; }

    public RtShapes(GpuContext gpu)
    {
        var (bp, bi) = BoxMesh(); var (lp, li) = LumpMesh();
        var made = Blas.BuildMany(gpu, [new BlasSource(bp, bi), new BlasSource(lp, li)]);
        Box = made[0]; Lump = made[1];
    }

    private static readonly float[] Corners = [-1, 0, -1, 1, 0, -1, 1, 1, -1, -1, 1, -1, -1, 0, 1, 1, 0, 1, 1, 1, 1, -1, 1, 1];
    private static readonly uint[] Faces = [4, 5, 6, 4, 6, 7, 1, 0, 3, 1, 3, 2, 5, 1, 2, 5, 2, 6, 0, 4, 7, 0, 7, 3, 7, 6, 2, 7, 2, 3, 0, 1, 5, 0, 5, 4];

    /// <summary>The unit box: 8 corners, 12 triangles (box_common.glsl CORNERS and FACES).</summary>
    public static (float[] Positions, uint[] Indices) BoxMesh() => ((float[])Corners.Clone(), (uint[])Faces.Clone());

    private const float G = 0.525731f, H = 0.850651f;
    private static readonly float[] Ball = [-G, H, 0, G, H, 0, -G, -H, 0, G, -H, 0, 0, -G, H, 0, G, H, 0, -G, -H, 0, G, -H, H, 0, -G, H, 0, G, -H, 0, -G, -H, 0, G];
    private static readonly int[] Edges =
    [
        0, 11, 5, 11, 0, 5, 1, 5, 0, 1, 1, 7, 0, 7, 7, 10, 0, 10, 10, 11, 5, 9, 1, 9, 4, 11, 4, 5, 2, 10, 2, 11, 6, 7, 6, 10, 1, 8, 7, 8, 3, 9, 4, 9, 3, 4, 2, 4, 2, 3, 2, 6, 3, 6, 6, 8, 3, 8, 8, 9,
    ];
    private static readonly uint[] LumpFaces =
    [
        0, 12, 14, 11, 13, 12, 5, 14, 13, 12, 13, 14, 0, 14, 16, 5, 15, 14, 1, 16, 15, 14, 15, 16, 0, 16, 18, 1, 17, 16, 7, 18, 17, 16, 17, 18, 0, 18, 20, 7, 19, 18, 10, 20, 19, 18, 19, 20,
        0, 20, 12, 10, 21, 20, 11, 12, 21, 20, 21, 12, 1, 15, 23, 5, 22, 15, 9, 23, 22, 15, 22, 23, 5, 13, 25, 11, 24, 13, 4, 25, 24, 13, 24, 25, 11, 21, 27, 10, 26, 21, 2, 27, 26, 21, 26, 27,
        10, 19, 29, 7, 28, 19, 6, 29, 28, 19, 28, 29, 7, 17, 31, 1, 30, 17, 8, 31, 30, 17, 30, 31, 3, 32, 34, 9, 33, 32, 4, 34, 33, 32, 33, 34, 3, 34, 36, 4, 35, 34, 2, 36, 35, 34, 35, 36,
        3, 36, 38, 2, 37, 36, 6, 38, 37, 36, 37, 38, 3, 38, 40, 6, 39, 38, 8, 40, 39, 38, 39, 40, 3, 40, 32, 8, 41, 40, 9, 32, 41, 40, 41, 32, 4, 33, 25, 9, 22, 33, 5, 25, 22, 33, 22, 25,
        2, 35, 27, 4, 24, 35, 11, 27, 24, 35, 24, 27, 6, 37, 29, 2, 26, 37, 10, 29, 26, 37, 26, 29, 8, 39, 31, 6, 28, 39, 7, 31, 28, 39, 28, 31, 9, 41, 23, 8, 30, 41, 1, 23, 30, 41, 30, 23,
    ];

    /// <summary>
    /// The unit lump: 12 corners and the middles of the 30 edges between them, 80 triangles (ore_lump_common.glsl). Every drawn lump pulls its
    /// corners in and out by its own number (0.62 to 1.22 of the ball); this one takes the middle of that (0.92), so its shadow is the average
    /// lump's. Its height is already the drawn one's (y * 0.62 + 0.42 of the box's height, the foot a little in the ground).
    /// </summary>
    public static (float[] Positions, uint[] Indices) LumpMesh()
    {
        const float corner = 0.92f, proud = 0.60f;
        var p = new float[LumpPoints * 3];
        for (var k = 0; k < 12; k++) for (var a = 0; a < 3; a++) p[k * 3 + a] = Ball[k * 3 + a] * corner;
        for (var e = 0; e < 30; e++) for (var a = 0; a < 3; a++) p[(12 + e) * 3 + a] = (p[Edges[e * 2] * 3 + a] + p[Edges[e * 2 + 1] * 3 + a]) * proud;
        for (var k = 0; k < LumpPoints; k++) p[k * 3 + 1] = p[k * 3 + 1] * 0.62f + 0.42f;
        return (p, (uint[])LumpFaces.Clone());
    }

    public void Dispose() { Box.Dispose(); Lump.Dispose(); }
}
