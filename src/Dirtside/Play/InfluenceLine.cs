using System.Numerics;

namespace Dirtside.Play;

/// <summary>
/// Build 5, item 19 (the picture; Z5 7): the edge of our influence, a soft line on the ground. Hidden normally: it shows only while a building in hand points outside
/// the influence (the owner: "the circle does become visible when you try to build outside of it"), fades in, and fades out after the pointer is back inside; a refused
/// click flashes it. The rules answer how far inside the edge a point is (<see cref="Dirtside.Sim.IWar.EdgeDepth"/>); this samples that on a coarse grid round the pointer and
/// follows the zero line (marching squares), again only when the influence or the grid's place changes. Fixed arrays: nothing is made each frame. Numbers: interface.json "influence".
/// </summary>
public sealed class InfluenceLine
{
    /// <summary>Metres a grid cell; cells a side (the square round the pointer that is looked at).</summary>
    public const float Cell = 4; public const int Side = 96;
    private readonly float[] _depth = new float[(Side + 1) * (Side + 1)];
    private readonly Vector2[] _a = new Vector2[Side * Side * 2], _b = new Vector2[Side * Side * 2], _out = new Vector2[Side * Side * 2];
    private int _version = int.MinValue; private Vector2 _corner = new(float.NaN); private float _flash;

    /// <summary>Pieces of the line found last time it was worked out.</summary>
    public int Segments { get; private set; }
    /// <summary>0 hidden .. 1 fully shown.</summary>
    public float Alpha { get; private set; }
    public bool Visible => Alpha > 0.001f && Segments > 0;
    /// <summary>A place lies outside the influence when the rules' depth there is below zero.</summary>
    public static bool Outside(float depth) => depth < 0;

    /// <summary>Flash it for so many seconds (a click refused for influence).</summary>
    public void Flash(float seconds) => _flash = MathF.Max(_flash, seconds);

    /// <summary>Once a frame. outside: a building in hand points outside the influence now. depth: the rules' metres inside the edge (made once by the caller).</summary>
    public void Frame(float dt, bool outside, Vector2 pointer, Func<float, float, float> depth, int version, InfluenceLook look)
    {
        if (!float.IsFinite(dt) || dt < 0) dt = 0; _flash = MathF.Max(0, _flash - dt); var want = outside || _flash > 0;
        Alpha = want ? MathF.Min(1, Alpha + dt / MathF.Max(0.01f, look.FadeIn)) : MathF.Max(0, Alpha - dt / MathF.Max(0.01f, look.FadeOut));
        if (want && Alpha <= 0.001f) Alpha = 0.002f; // it begins this frame
        if (Alpha > 0 && float.IsFinite(pointer.X) && float.IsFinite(pointer.Y)) Build(pointer, depth, version);
    }

    /// <summary>The square round the pointer, sampled and followed again when the influence changed or the pointer went into another part of the map.</summary>
    private void Build(Vector2 pointer, Func<float, float, float> depth, int version)
    {
        const float block = Cell * 8; var half = Side * Cell / 2; var corner = new Vector2(MathF.Floor((pointer.X - half) / block) * block, MathF.Floor((pointer.Y - half) / block) * block);
        if (version == _version && corner == _corner) return; _version = version; _corner = corner;
        for (var z = 0; z <= Side; z++) for (var x = 0; x <= Side; x++) { var d = depth(corner.X + x * Cell, corner.Y + z * Cell); _depth[z * (Side + 1) + x] = float.IsFinite(d) ? d : 1e6f; }
        var n = 0; Span<Vector2> hit = stackalloc Vector2[4];
        for (var z = 0; z < Side; z++)
            for (var x = 0; x < Side; x++)
            {
                float v0 = D(x, z), v1 = D(x + 1, z), v2 = D(x + 1, z + 1), v3 = D(x, z + 1); var k = 0; Vector2 p0 = P(x, z), p1 = P(x + 1, z), p2 = P(x + 1, z + 1), p3 = P(x, z + 1);
                if (v0 >= 0 != v1 >= 0) hit[k++] = Cross(p0, p1, v0, v1); if (v1 >= 0 != v2 >= 0) hit[k++] = Cross(p1, p2, v1, v2); if (v2 >= 0 != v3 >= 0) hit[k++] = Cross(p2, p3, v2, v3); if (v3 >= 0 != v0 >= 0) hit[k++] = Cross(p3, p0, v3, v0);
                if (k == 2) Add(ref n, hit[0], hit[1], depth); else if (k == 4) { if ((v0 + v1 + v2 + v3) * (v0 >= 0 ? 1 : -1) >= 0) { Add(ref n, hit[0], hit[3], depth); Add(ref n, hit[1], hit[2], depth); } else { Add(ref n, hit[0], hit[1], depth); Add(ref n, hit[2], hit[3], depth); } }
            }
        Segments = n;
    }
    private float D(int x, int z) => _depth[z * (Side + 1) + x];
    private Vector2 P(int x, int z) => _corner + new Vector2(x * Cell, z * Cell);
    private static Vector2 Cross(Vector2 a, Vector2 b, float va, float vb) { var t = va / (va - vb); return Vector2.Lerp(a, b, float.IsFinite(t) ? Math.Clamp(t, 0, 1) : 0.5f); }
    private void Add(ref int n, Vector2 a, Vector2 b, Func<float, float, float> depth)
    {
        if (n >= _a.Length) return; var d = b - a; var l = d.Length(); var o = l > 1e-4f ? new Vector2(d.Y, -d.X) / l : Vector2.UnitX; var mid = (a + b) / 2;
        if (depth(mid.X + o.X, mid.Y + o.Y) > depth(mid.X - o.X, mid.Y - o.Y)) o = -o; // outward: where the depth falls
        _a[n] = a; _b[n] = b; _out[n] = o; n++;
    }

    /// <summary>The line on the ground: three parallel lines, the outer ones fainter (the feather).</summary>
    public void Draw(IUi ui, InfluenceLook look)
    {
        if (!Visible) return; var c = look.Colour; var ink = new Vector4(c.Length > 0 ? c[0] : 1, c.Length > 1 ? c[1] : 1, c.Length > 2 ? c[2] : 1, look.Alpha * Alpha); var f = MathF.Max(0, look.Feather);
        for (var i = 0; i < Segments; i++) { ui.Line(_a[i], _b[i], ink, 3); if (f > 0) { var o = _out[i]; ui.Line(_a[i] + o * f * 0.5f, _b[i] + o * f * 0.5f, ink with { W = ink.W * 0.45f }, 2); ui.Line(_a[i] + o * f, _b[i] + o * f, ink with { W = ink.W * 0.2f }, 1.5f); } }
    }
}
