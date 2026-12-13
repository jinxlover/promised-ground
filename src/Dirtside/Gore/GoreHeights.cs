using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Dirtside.Sim;

namespace Dirtside.Gore;

/// <summary>
/// The ground round the camera as a half-metre grid, asked of the simulation only once per point: pieces, drops and running fluid
/// read it many thousand times a second, and the stain pass reads the same numbers. The window slides with the camera; points are
/// kept at (ix mod N, iz mod N).
/// v0.3.11 (gore): outside the window the same points are kept in small squares (<see cref="Square"/>), so what flies out of sight asks the simulation
/// once per point as well. It asked four times for every foot of every piece in every step: ten times the cost of a piece in sight, and ticks of 35 to 60 ms.
/// </summary>
public sealed unsafe class GoreHeights : IDisposable
{
    public const int N = 512; public const float Cell = 0.5f; public const float Unknown = -1e9f;
    /// <summary>The squares out of sight: points a side (one more is kept, so a place never needs two squares), squares a side of the table (it wraps every 512 m; the newest takes the
    /// place), and after how many ticks a square is asked again (ground that changed where nobody of ours watched is not told to the picture).</summary>
    private const int Points = 16, Wide = Points + 1, Squares = 64, Fresh = 200;
    private struct Square { public int X, Z; public long Until; }
    private readonly ISimView _sim; private readonly float[] _h = new float[N * N]; private int _x0, _z0, _scan; private bool _placed;
    private readonly Square[] _square = new Square[Squares * Squares]; private readonly float[] _far = new float[Squares * Squares * Wide * Wide];
    // Which points of each row of the window changed since they were last sent to the card (none: Lo above Hi).
    private readonly int[] _lo = new int[N], _hi = new int[N]; private bool _unsent;
    /// <summary>The tick the picture stands at.</summary>
    public long Now;
    public LiveBuffer<float> Buffer { get; }
    public Vector4 Window => new(_x0 * Cell, _z0 * Cell, Cell, N);

    public GoreHeights(Gfx.GpuContext gpu, ISimView sim) { _sim = sim; Buffer = new LiveBuffer<float>(gpu, N * N, mostRanges: N); Array.Fill(_lo, N); Array.Fill(_hi, -1); Forget(); }

    private void Forget() { Array.Fill(_h, Unknown); Buffer.Span.Fill(Unknown); Buffer.Flush(); }

    public void Centre(double x, double z)
    {
        var nx = (int)Math.Floor(x / Cell) - N / 2 & ~15; var nz = (int)Math.Floor(z / Cell) - N / 2 & ~15;
        if (_placed && nx == _x0 && nz == _z0) return;
        if (!_placed || Math.Abs(nx - _x0) >= N || Math.Abs(nz - _z0) >= N) Forget();
        else
        {
            for (var ix = Math.Min(nx, _x0); ix < Math.Max(nx, _x0); ix++) for (var i = 0; i < N; i++) Set(ix & N - 1, i, Unknown);
            for (var iz = Math.Min(nz, _z0); iz < Math.Max(nz, _z0); iz++) for (var i = 0; i < N; i++) Set(i, iz & N - 1, Unknown);
        }
        _x0 = nx; _z0 = nz; _placed = true; _scan = 0;
    }

    /// <summary>Asks for points nobody needed yet, for at most this long (the card needs them all), and sends what changed. Once a frame.</summary>
    public void Fill(double milliseconds)
    {
        if (_scan < N * N) Ask(milliseconds); if (!_unsent) return; _unsent = false;
        for (var row = 0; row < N; row++) if (_hi[row] >= _lo[row]) { Buffer.Flush(row * N + _lo[row], _hi[row] - _lo[row] + 1); _lo[row] = N; _hi[row] = -1; }
    }

    private void Ask(double milliseconds)
    {
        var until = Stopwatch.GetTimestamp() + (long)(milliseconds * Stopwatch.Frequency / 1000);
        for (; _scan < N * N; _scan++)
        {
            if ((_scan & 63) == 0 && Stopwatch.GetTimestamp() > until) return;
            // From the middle row outwards: what the camera looks at comes first.
            var row = _scan / N; row = N / 2 + ((row & 1) == 0 ? row / 2 : -(row / 2 + 1)); Point(_x0 + _scan % N, _z0 + row);
        }
    }

    private void Set(int cx, int cz, float v) { var at = cz * N + cx; _h[at] = v; Buffer.Data[at] = v; if (cx < _lo[cz]) _lo[cz] = cx; if (cx > _hi[cz]) _hi[cz] = cx; _unsent = true; }

    /// <summary>A point of the window.</summary>
    private float Point(int ix, int iz)
    {
        var v = _h[(iz & N - 1) * N + (ix & N - 1)]; if (v != Unknown) return v;
        v = _sim.Ground(ix * (double)Cell, iz * (double)Cell); Set(ix & N - 1, iz & N - 1, v); return v;
    }

    /// <summary>v0.3.11 (gore): asked some 50 times a tick for every piece in the air, so it is made in its fast form from the first call (the slow first form cost four times as much
    /// through the first fight), and looks for a point not asked yet with one sum (no ground is anywhere near as low).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public float At(float x, float z)
    {
        float gx = x * (1 / Cell), gz = z * (1 / Cell); int ix = (int)gx, iz = (int)gz; if (gx < ix) ix--; if (gz < iz) iz--; float fx = gx - ix, fz = gz - iz, a, b, c, d;
        if ((uint)(ix - _x0) < N - 1 && (uint)(iz - _z0) < N - 1)
        {
            int r = (iz & N - 1) * N, s = (iz + 1 & N - 1) * N, p = ix & N - 1, q = ix + 1 & N - 1; ref var h = ref MemoryMarshal.GetArrayDataReference(_h);
            a = Unsafe.Add(ref h, r + p); b = Unsafe.Add(ref h, r + q); c = Unsafe.Add(ref h, s + p); d = Unsafe.Add(ref h, s + q);
            if (a + b + c + d < Unknown / 2) { a = Point(ix, iz); b = Point(ix + 1, iz); c = Point(ix, iz + 1); d = Point(ix + 1, iz + 1); }
        }
        else Far(ix, iz, out a, out b, out c, out d);
        return a + (b - a) * fx + (c - a) * fz + (a - b - c + d) * fx * fz;
    }

    /// <summary>Four points out of the window, from their square (each asked of the simulation the first time).</summary>
    private void Far(int ix, int iz, out float a, out float b, out float c, out float d)
    {
        int sx = ix >> 4, sz = iz >> 4; var k = (sz & Squares - 1) * Squares + (sx & Squares - 1); ref var s = ref _square[k]; var own = _far.AsSpan(k * Wide * Wide, Wide * Wide);
        if (s.X != sx || s.Z != sz || s.Until <= Now || s.Until > Now + Fresh) { own.Fill(Unknown); s = new Square { X = sx, Z = sz, Until = Now + Fresh }; }
        var at = (iz & Points - 1) * Wide + (ix & Points - 1); a = own[at]; b = own[at + 1]; c = own[at + Wide]; d = own[at + Wide + 1];
        if (a == Unknown) own[at] = a = Ground(ix, iz); if (b == Unknown) own[at + 1] = b = Ground(ix + 1, iz); if (c == Unknown) own[at + Wide] = c = Ground(ix, iz + 1); if (d == Unknown) own[at + Wide + 1] = d = Ground(ix + 1, iz + 1);
    }
    private float Ground(int ix, int iz) => _sim.Ground(ix * (double)Cell, iz * (double)Cell);

    /// <summary>Downhill slope: metres fallen per metre, along x and z.</summary>
    public Vector2 Fall(float x, float z) => new Vector2(At(x - Cell, z) - At(x + Cell, z), At(x, z - Cell) - At(x, z + Cell)) / (2 * Cell);

    /// <summary>The ground changed here: ask again.</summary>
    public void Changed(float x, float z, float radius)
    {
        int a = (int)MathF.Floor((x - radius) / Cell), b = (int)MathF.Ceiling((x + radius) / Cell), c = (int)MathF.Floor((z - radius) / Cell), d = (int)MathF.Ceiling((z + radius) / Cell);
        for (var iz = Math.Max(c, _z0); iz <= Math.Min(d, _z0 + N - 1); iz++) for (var ix = Math.Max(a, _x0); ix <= Math.Min(b, _x0 + N - 1); ix++) { _h[(iz & N - 1) * N + (ix & N - 1)] = Unknown; Point(ix, iz); }
        // The squares it touches (a square's last row and column are its neighbour's first) are asked again whole, when somebody next needs them.
        for (var sz = c - 1 >> 4; sz <= d >> 4; sz++) for (var sx = a - 1 >> 4; sx <= b >> 4; sx++) { ref var s = ref _square[(sz & Squares - 1) * Squares + (sx & Squares - 1)]; if (s.X == sx && s.Z == sz) s.Until = 0; }
    }

    public void Dispose() => Buffer.Dispose();
}
