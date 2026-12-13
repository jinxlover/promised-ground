using System.Numerics;
using System.Runtime.CompilerServices;

namespace Dirtside.Gore;

/// <summary>
/// The stains of the whole battle in fixed memory: at most <see cref="PerCell"/> stamps for every 2 x 2 m of ground (when a cell is full the
/// smallest of a few goes), in a fixed number of cells (the one longest without new blood and far from the camera goes).
/// </summary>
public sealed class StainList
{
    public const float CellSize = 2f, MaxRadius = 3.5f; public const int PerCell = 32, Cells = 16384; private const int Table = 65536, Sorted = 131072;
    private struct Cell { public long Key; public int Count, Table; public float Last; }

    private readonly Stamp[] _list = new Stamp[Cells * PerCell]; private readonly Cell[] _cells = new Cell[Cells]; private readonly int[] _table = new int[Table]; private int _used, _cursor;
    // What Gather found, as the stamp's birth (its bits: in order for every time from 0 on) over its place in _list; the second array and the counts are for the sort.
    private ulong[] _found = new ulong[Sorted], _spare = new ulong[Sorted]; private readonly int[] _digits = new int[3 * Digit]; private const int Digit = 2048; private Roll _roll = new(77);
    public Vector2 Camera; public int Count { get; private set; }

    public StainList() => Array.Fill(_table, -1);

    private static long Key(int x, int z) => (long)x << 32 | (uint)z;
    private static int Slot(long key) => (int)((ulong)(key * -7046029254386353131L) >> 48);

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Find(long key)
    {
        for (var i = Slot(key); ; i = i + 1 & Table - 1) { var c = _table[i]; if (c < 0) return -1; if (_cells[c].Key == key) return c; }
    }

    private int Make(long key, float time)
    {
        int c;
        if (_used < Cells) c = _used++;
        else
        {
            // Full: the cell longest without new blood among a few goes (far from the camera first).
            c = -1; var worst = float.MaxValue;
            for (var k = 0; k < 24; k++)
            {
                _cursor = (_cursor + 1) % Cells; ref var o = ref _cells[_cursor]; var d = MathF.Abs((int)(o.Key >> 32) * CellSize - Camera.X) + MathF.Abs((int)o.Key * CellSize - Camera.Y);
                var score = o.Last - MathF.Min(d, 600f); if (score < worst) { worst = score; c = _cursor; }
            }
            Count -= _cells[c].Count; Remove(_cells[c].Table);
        }
        var i = Slot(key); while (_table[i] >= 0) i = i + 1 & Table - 1;
        _table[i] = c; _cells[c] = new Cell { Key = key, Table = i, Last = time }; return c;
    }

    private void Remove(int hole)
    {
        for (var i = hole; ;)
        {
            i = i + 1 & Table - 1; var c = _table[i]; if (c < 0) break; var home = Slot(_cells[c].Key);
            if ((i - home & Table - 1) >= (i - hole & Table - 1)) { _table[hole] = c; _cells[c].Table = hole; hole = i; }
        }
        _table[hole] = -1;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Keep(in Stamp s)
    {
        var key = Key((int)MathF.Floor(s.X / CellSize), (int)MathF.Floor(s.Z / CellSize)); var c = Find(key); if (c < 0) c = Make(key, s.Birth);
        ref var cell = ref _cells[c]; cell.Last = s.Birth; var at = c * PerCell;
        if (cell.Count < PerCell) { _list[at + cell.Count++] = s; Count++; return; }
        var pick = 0; var least = float.MaxValue;
        for (var k = 0; k < 6; k++) { var i = _roll.Below(PerCell); ref var o = ref _list[at + i]; var w = o.Radius * o.Radius * o.Amount; if (w < least) { least = w; pick = i; } }
        // What goes leaves its weight to what comes, so a killing ground stays thick.
        ref var old = ref _list[at + pick]; if (s.Radius * s.Radius * s.Amount < least * 0.3f) { old.Amount = MathF.Min(1f, old.Amount + 0.05f); return; }
        old = s;
    }

    /// <summary>Forgets what lies in a circle; returns the reach of the widest stamp forgotten (0: nothing).</summary>
    public float Dig(float x, float z, float radius)
    {
        int a = (int)MathF.Floor((x - radius) / CellSize), b = (int)MathF.Floor((x + radius) / CellSize), n = (int)MathF.Floor((z - radius) / CellSize), m = (int)MathF.Floor((z + radius) / CellSize); var gone = 0f;
        for (var iz = n; iz <= m; iz++) for (var ix = a; ix <= b; ix++)
        {
            var c = Find(Key(ix, iz)); if (c < 0) continue; ref var cell = ref _cells[c];
            for (var i = cell.Count - 1; i >= 0; i--)
            {
                var s = _list[c * PerCell + i]; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) > radius * radius) continue;
                _list[c * PerCell + i] = _list[c * PerCell + --cell.Count]; Count--; gone = MathF.Max(gone, s.Radius * MathF.Max(1f, s.Along.Length()));
            }
        }
        return gone;
    }

    /// <summary>Stamps that touch the rectangle and are not smaller than <paramref name="least"/>, oldest first. Returns how many.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public int Gather(float x0, float z0, float x1, float z1, float least, Span<Stamp> into)
    {
        var n = 0; var most = Math.Min(into.Length, _found.Length); int a = (int)MathF.Floor((x0 - MaxRadius) / CellSize), b = (int)MathF.Floor((x1 + MaxRadius) / CellSize), p = (int)MathF.Floor((z0 - MaxRadius) / CellSize), q = (int)MathF.Floor((z1 + MaxRadius) / CellSize);
        void Take(int c)
        {
            for (var i = 0; i < _cells[c].Count && n < most; i++)
            {
                var at = c * PerCell + i; ref var s = ref _list[at]; var reach = s.Radius * MathF.Max(1f, s.Along.Length()) * 1.1f;
                if (s.Radius < least || s.X + reach < x0 || s.X - reach > x1 || s.Z + reach < z0 || s.Z - reach > z1) continue;
                _found[n++] = (ulong)BitConverter.SingleToUInt32Bits(MathF.Max(0, s.Birth)) << 32 | (uint)at;
            }
        }
        if ((long)(b - a + 1) * (q - p + 1) > _used) { for (var c = 0; c < _used; c++) { int cx = (int)(_cells[c].Key >> 32), cz = (int)_cells[c].Key; if (cx >= a && cx <= b && cz >= p && cz <= q) Take(c); } }
        else for (var iz = p; iz <= q; iz++) for (var ix = a; ix <= b; ix++) { var c = Find(Key(ix, iz)); if (c >= 0) Take(c); }
        Order(n); for (var i = 0; i < n; i++) into[i] = _list[(uint)_found[i]]; return n;
    }

    /// <summary>v0.3.11 (gore): the first <paramref name="n"/> found, oldest first: three passes of eleven bits. A strip of ground newly seen holds up to 130,000 stains, and sorting them
    /// whole by comparing took up to 10 ms in the one frame the camera reached it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Order(int n)
    {
        if (n < 512) { _found.AsSpan(0, n).Sort(); return; }
        Array.Clear(_digits); var d = _digits; for (var i = 0; i < n; i++) { var k = (uint)(_found[i] >> 32); d[k & Digit - 1]++; d[Digit + (k >> 11 & Digit - 1)]++; d[2 * Digit + (k >> 22)]++; }
        for (var pass = 0; pass < 3; pass++)
        {
            var count = d.AsSpan(pass * Digit, Digit); var shift = 32 + 11 * pass; if (count[(int)(_found[0] >> shift) & Digit - 1] == n) continue; // all alike here
            var at = 0; for (var i = 0; i < Digit; i++) { var here = count[i]; count[i] = at; at += here; }
            var from = _found; var to = _spare; for (var i = 0; i < n; i++) { var f = from[i]; to[count[(int)(f >> shift) & Digit - 1]++] = f; }
            (_found, _spare) = (to, from);
        }
    }
}
