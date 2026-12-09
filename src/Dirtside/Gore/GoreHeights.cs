using System.Diagnostics;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Gore;

/// <summary>
/// The ground round the camera as a half-metre grid, asked of the simulation only once per point: pieces, drops and running fluid
/// read it many thousand times a second, and the stain pass reads the same numbers. The window slides with the camera; points are
/// kept at (ix mod N, iz mod N). Outside it the simulation is asked directly.
/// </summary>
public sealed unsafe class GoreHeights : IDisposable
{
    public const int N = 512; public const float Cell = 0.5f; public const float Unknown = -1e9f;
    private readonly ISimView _sim; private readonly float[] _h = new float[N * N]; private int _x0, _z0, _scan; private bool _placed;
    public LiveBuffer<float> Buffer { get; }
    public Vector4 Window => new(_x0 * Cell, _z0 * Cell, Cell, N);

    public GoreHeights(Gfx.GpuContext gpu, ISimView sim) { _sim = sim; Buffer = new LiveBuffer<float>(gpu, N * N); Array.Fill(_h, Unknown); Buffer.Span.Fill(Unknown); Buffer.Flush(); }

    public void Centre(double x, double z)
    {
        var nx = (int)Math.Floor(x / Cell) - N / 2 & ~15; var nz = (int)Math.Floor(z / Cell) - N / 2 & ~15;
        if (_placed && nx == _x0 && nz == _z0) return;
        if (!_placed || Math.Abs(nx - _x0) >= N || Math.Abs(nz - _z0) >= N) { Array.Fill(_h, Unknown); Buffer.Span.Fill(Unknown); Buffer.Flush(); }
        else
        {
            for (var ix = Math.Min(nx, _x0); ix < Math.Max(nx, _x0); ix++) for (var i = 0; i < N; i++) Set(ix & N - 1, i, Unknown);
            for (var iz = Math.Min(nz, _z0); iz < Math.Max(nz, _z0); iz++) for (var i = 0; i < N; i++) Set(i, iz & N - 1, Unknown);
        }
        _x0 = nx; _z0 = nz; _placed = true; _scan = 0;
    }

    /// <summary>Asks for points nobody needed yet, for at most this long (the card needs them all).</summary>
    public void Fill(double milliseconds)
    {
        if (_scan >= N * N) return;
        var until = Stopwatch.GetTimestamp() + (long)(milliseconds * Stopwatch.Frequency / 1000);
        for (; _scan < N * N; _scan++)
        {
            if ((_scan & 63) == 0 && Stopwatch.GetTimestamp() > until) return;
            // From the middle row outwards: what the camera looks at comes first.
            var row = _scan / N; row = N / 2 + ((row & 1) == 0 ? row / 2 : -(row / 2 + 1)); Point(_x0 + _scan % N, _z0 + row);
        }
    }

    private void Set(int cx, int cz, float v) { _h[cz * N + cx] = v; Buffer.Data[cz * N + cx] = v; Buffer.Flush(cz * N + cx, 1); }

    private float Point(int ix, int iz)
    {
        if ((uint)(ix - _x0) >= N || (uint)(iz - _z0) >= N) return _sim.Ground(ix * (double)Cell, iz * (double)Cell);
        var at = (iz & N - 1) * N + (ix & N - 1); var v = _h[at]; if (v != Unknown) return v;
        v = _sim.Ground(ix * (double)Cell, iz * (double)Cell); _h[at] = v; Buffer.Data[at] = v; Buffer.Flush(at, 1); return v;
    }

    public float At(float x, float z)
    {
        float gx = x / Cell, gz = z / Cell, fx = MathF.Floor(gx), fz = MathF.Floor(gz); int ix = (int)fx, iz = (int)fz; fx = gx - fx; fz = gz - fz;
        float a = Point(ix, iz), b = Point(ix + 1, iz), c = Point(ix, iz + 1), d = Point(ix + 1, iz + 1);
        return a + (b - a) * fx + (c - a) * fz + (a - b - c + d) * fx * fz;
    }

    /// <summary>Downhill slope: metres fallen per metre, along x and z.</summary>
    public Vector2 Fall(float x, float z) => new Vector2(At(x - Cell, z) - At(x + Cell, z), At(x, z - Cell) - At(x, z + Cell)) / (2 * Cell);

    /// <summary>The ground changed here: ask again.</summary>
    public void Changed(float x, float z, float radius)
    {
        int a = (int)MathF.Floor((x - radius) / Cell), b = (int)MathF.Ceiling((x + radius) / Cell), c = (int)MathF.Floor((z - radius) / Cell), d = (int)MathF.Ceiling((z + radius) / Cell);
        for (var iz = Math.Max(c, _z0); iz <= Math.Min(d, _z0 + N - 1); iz++) for (var ix = Math.Max(a, _x0); ix <= Math.Min(b, _x0 + N - 1); ix++) { _h[(iz & N - 1) * N + (ix & N - 1)] = Unknown; Point(ix, iz); }
    }

    public void Dispose() => Buffer.Dispose();
}
