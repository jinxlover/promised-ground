using System.Numerics;

namespace Dirtside.Crowd;

/// <summary>
/// How high the dead lie and big backs stand, in cells of three quarters of a metre round what is looked at: small bugs walk over that instead of through it.
/// Only the picture knows this; the rules go on as if the ground were bare.
/// </summary>
internal sealed class CrowdHeap
{
    private const int N = 512, Mask = N - 1; private const float Cell = 0.75f;
    private readonly float[] _still = new float[N * N], _backs = new float[N * N]; private readonly int[] _touched = new int[N * N]; private int _count, _row; private double _atX, _atZ;

    /// <summary>The window follows the view; what was far away is forgotten as its cells come round again.</summary>
    public void Begin(double x, double z)
    {
        for (var i = 0; i < _count; i++) _backs[_touched[i]] = 0; _count = 0;
        if (Math.Abs(x - _atX) + Math.Abs(z - _atZ) > N * Cell * 0.2) { if (Math.Abs(x - _atX) + Math.Abs(z - _atZ) > N * Cell * 0.5) Array.Clear(_still); (_atX, _atZ) = (x, z); }
        // Heaps sink away over about two minutes (some are carried off, the rest is trodden flat).
        for (var r = 0; r < 4; r++, _row = _row + 1 & Mask) { var row = _still.AsSpan(_row * N, N); for (var i = 0; i < N; i++) row[i] *= 0.95f; }
    }

    private bool Near(double x, double z) => Math.Abs(x - _atX) < N * Cell * 0.45 && Math.Abs(z - _atZ) < N * Cell * 0.45;

    /// <summary>A body came to rest, or a living back stands here: a low dome.</summary>
    public void Put(double x, double z, float yaw, float half, float wide, float height, bool still)
    {
        if (!Near(x, z)) return; var (s, c) = MathF.SinCos(yaw); var reach = (int)MathF.Ceiling(half / Cell); int cx = (int)Math.Floor(x / Cell), cz = (int)Math.Floor(z / Cell);
        for (var j = -reach; j <= reach; j++) for (var i = -reach; i <= reach; i++)
        {
            float dx = (float)((cx + i + 0.5) * Cell - x), dz = (float)((cz + j + 0.5) * Cell - z), along = (dx * s + dz * c) / half, across = (dx * c - dz * s) / wide, q = along * along + across * across; if (q >= 1) continue;
            var k = (cz + j & Mask) * N + (cx + i & Mask); var h = height * MathF.Sqrt(1 - q);
            if (still) _still[k] = MathF.Min(MathF.Max(_still[k], h) + 0.35f * MathF.Min(_still[k], h), 1.5f);
            else { if (_backs[k] == 0) _touched[_count++] = k; _backs[k] = MathF.Max(_backs[k], h); }
        }
    }

    public float At(double x, double z)
    {
        if (!Near(x, z)) return 0; double gx = x / Cell - 0.5, gz = z / Cell - 0.5; int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz); float fx = (float)(gx - ix), fz = (float)(gz - iz);
        float V(int i, int j) { var k = (iz + j & Mask) * N + (ix + i & Mask); return MathF.Max(_still[k], _backs[k]); }
        var a = V(0, 0) + (V(1, 0) - V(0, 0)) * fx; var b = V(0, 1) + (V(1, 1) - V(0, 1)) * fx; return a + (b - a) * fz;
    }
}
