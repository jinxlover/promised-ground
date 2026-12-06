using System.Runtime.CompilerServices;

namespace Dirtside.Sim.Factory;

public sealed record Patch(int Item, int X, int Z, int Radius, long Start) { public long Left; public bool Bugs; }

/// <summary>The ground in square tiles: what lies in it, what stands on it, what it costs to walk over. East is +X, south is +Z.</summary>
public sealed class Map
{
    public const float Tile = 1.5f;
    public readonly int N; public readonly double HalfSize;
    /// <summary>What stands on a tile (thing number + 1), pipes apart: they lie in covered channels and may run under belts and roads.</summary>
    public readonly int[] Top, PipeAt;
    public readonly ushort[] Ore; public readonly int[] OreLeft;
    public readonly bool[] Water, Keep;
    public readonly byte[] Cost;
    public readonly List<Patch> Patches = []; public readonly short[] PatchAt;
    public const byte Free = 10, Street = 6, Step = 15;

    public Map(int n) : this(n, true) { }
    /// <summary>Ore: false for a war yard (Build 4), whose ground and ore are the planet's: no ore, patches or kept tiles here, only what stands on each tile.</summary>
    public Map(int n, bool ore)
    {
        N = n; HalfSize = n * Tile / 2; var a = n * n; Top = new int[a]; PipeAt = new int[a]; Water = new bool[a]; Cost = new byte[a]; Array.Fill(Cost, Free);
        Ore = ore ? new ushort[a] : []; OreLeft = ore ? new int[a] : []; Keep = ore ? new bool[a] : []; PatchAt = ore ? new short[a] : [];
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public int At(int x, int z) => z * N + x;
    public bool In(int x, int z) => (uint)x < (uint)N && (uint)z < (uint)N;
    public double Wx(double tx) => tx * Tile - HalfSize;
    public int Tx(double wx) => Math.Clamp((int)((wx + HalfSize) / Tile), 0, N - 1);
    public bool Clear(int x, int z, int w, int h, bool oreOk = true)
    {
        if (x < 1 || z < 1 || x + w >= N || z + h >= N) return false;
        for (var j = z; j < z + h; j++) for (var i = x; i < x + w; i++) { var t = At(i, j); if (Top[t] != 0 || Water[t] || !oreOk && Ore.Length > 0 && Ore[t] != 0) return false; }
        return true;
    }

    /// <summary>A rough blob of ore, richest in the middle, holding exactly <paramref name="total"/>.</summary>
    public Patch AddPatch(int item, int cx, int cz, int radius, long total, ref Dice d, bool bugs = false)
    {
        double p1 = d.Range(0, 6.28f), p2 = d.Range(0, 6.28f), sum = 0; var w = new List<(int T, double W)>();
        for (var z = cz - radius - 4; z <= cz + radius + 4; z++) for (var x = cx - radius - 4; x <= cx + radius + 4; x++)
        {
            if (!In(x, z)) continue; double dx = x - cx, dz = z - cz, a = Math.Atan2(dz, dx), r = radius * (1 + 0.16 * Math.Sin(2 * a + p1) + 0.11 * Math.Sin(3 * a + p2)), q = 1 - Math.Sqrt(dx * dx + dz * dz) / r;
            if (q <= 0 || Water[At(x, z)] || Ore[At(x, z)] != 0) continue; w.Add((At(x, z), 0.25 + q)); sum += 0.25 + q;
        }
        var patch = new Patch(item, cx, cz, radius, total) { Left = total, Bugs = bugs }; Patches.Add(patch); long given = 0;
        for (var i = 0; i < w.Count; i++) { var n = i == w.Count - 1 ? total - given : (long)(total * w[i].W / sum); given += n; Ore[w[i].T] = (ushort)item; OreLeft[w[i].T] = (int)n; PatchAt[w[i].T] = (short)Patches.Count; }
        return patch;
    }
    public bool Dig(int tile) { if (OreLeft[tile] <= 0) return false; OreLeft[tile]--; Patches[PatchAt[tile] - 1].Left--; if (OreLeft[tile] == 0) Ore[tile] = 0; return true; }
}

/// <summary>Cheapest way over a grid of costs (0 = blocked). Nothing is allocated after the first call.</summary>
public sealed class PathFinder(int n, byte[] cost, int least)
{
    private readonly int[] _g = new int[n * n], _from = new int[n * n], _seen = new int[n * n]; private int[] _heap = new int[4096], _key = new int[4096]; private int _heapCount, _stamp;
    private readonly int[] _line = new int[8192];
    private static readonly int[] Dx = [1, 0, -1, 0, 1, -1, -1, 1], Dz = [0, 1, 0, -1, 1, 1, -1, -1];
    public long Searches, Opened;

    private void Push(int node, int key)
    {
        if (_heapCount == _heap.Length) { Array.Resize(ref _heap, _heapCount * 2); Array.Resize(ref _key, _heapCount * 2); }
        var i = _heapCount++; while (i > 0) { var p = (i - 1) >> 1; if (_key[p] <= key) break; _heap[i] = _heap[p]; _key[i] = _key[p]; i = p; }
        _heap[i] = node; _key[i] = key;
    }
    private int Pop()
    {
        var top = _heap[0]; var node = _heap[--_heapCount]; var key = _key[_heapCount]; var i = 0;
        while (true) { var c = i * 2 + 1; if (c >= _heapCount) break; if (c + 1 < _heapCount && _key[c + 1] < _key[c]) c++; if (_key[c] >= key) break; _heap[i] = _heap[c]; _key[i] = _key[c]; i = c; }
        _heap[i] = node; _key[i] = key; return top;
    }
    private bool Open(int x, int z) => (uint)x < (uint)n && (uint)z < (uint)n && cost[z * n + x] != 0;

    /// <summary>Corners of the way from a to b, b last, start left out. Blocked ends are allowed (people step out of and into doors). 0 = no way.</summary>
    public int Find(int ax, int az, int bx, int bz, Span<int> corners, bool straighten = true, int most = 120000)
    {
        Searches++; if (ax == bx && az == bz) { corners[0] = bz * n + bx; return 1; }
        _stamp++; _heapCount = 0; int start = az * n + ax, goal = bz * n + bx, opened = 0; _g[start] = 0; _from[start] = -1; _seen[start] = _stamp; Push(start, 0); var found = false;
        while (_heapCount > 0 && opened++ < most)
        {
            var c = Pop(); if (c == goal) { found = true; break; }
            int x = c % n, z = c / n, g = _g[c]; if (g < 0) continue;
            for (var k = 0; k < 8; k++)
            {
                int nx = x + Dx[k], nz = z + Dz[k]; if ((uint)nx >= (uint)n || (uint)nz >= (uint)n) continue;
                var t = nz * n + nx; int w = cost[t]; if (w == 0) { if (t != goal) continue; w = 10; }
                if (k >= 4 && (!Open(x + Dx[k], z) || !Open(x, z + Dz[k]))) continue;
                var ng = g + (k < 4 ? w * 10 : w * 14); if (_seen[t] == _stamp && _g[t] <= ng) continue;
                _seen[t] = _stamp; _g[t] = ng; _from[t] = c; int hx = Math.Abs(nx - bx), hz = Math.Abs(nz - bz); Push(t, ng + least * (10 * Math.Max(hx, hz) + 4 * Math.Min(hx, hz)));
            }
        }
        Opened += opened; if (!found) return 0;
        var len = 0; for (var c = goal; c != start && len < _line.Length; c = _from[c]) _line[len++] = c;
        if (len >= _line.Length) return 0;
        var count = 0;
        if (!straighten) { for (var i = len - 1; i >= 0 && count < corners.Length; i--) corners[count++] = _line[i]; return i0(count, len); }
        var at = start; var idx = len - 1;
        while (idx >= 0 && count < corners.Length)
        {
            var j = idx; var step = 1; while (j - step >= 0 && j > idx - 40 && Straight(at, _line[j - step])) j -= step;
            corners[count++] = at = _line[j]; idx = j - 1;
        }
        return count;
        static int i0(int c, int l) => c == l ? c : 0;
    }

    /// <summary>The straight line costs no more per step than the cheaper of its ends, and nothing blocks it.</summary>
    private bool Straight(int a, int b)
    {
        int ax = a % n, az = a / n, bx = b % n, bz = b / n, steps = Math.Max(Math.Abs(bx - ax), Math.Abs(bz - az)) * 2; var limit = Math.Max(cost[a], cost[b]); if (limit == 0) return steps <= 2;
        int px = ax, pz = az;
        for (var i = 1; i < steps; i++)
        {
            int x = (ax * (steps - i) + bx * i + steps / 2) / steps, z = (az * (steps - i) + bz * i + steps / 2) / steps; var w = cost[z * n + x]; if (w == 0 || w > limit) return false;
            if (x != px && z != pz && (cost[z * n + px] == 0 || cost[pz * n + x] == 0)) return false; px = x; pz = z;
        }
        return true;
    }
}
