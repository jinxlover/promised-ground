using System.Numerics;

namespace Dirtside.Sim.Battle;

// Ways round things that stand. In a battle nothing that stands moves, so the outer corners of everything solid are found once, with the
// shortest way between any two of them; a way is then: straight to a corner that can be seen, round corners, straight on.
// In a war buildings rise and fall: Stand() changes the ground, and the corners are found again once, when one is finished or falls.
internal sealed partial class Footing
{
    private Vector2[] _corner = []; private float[] _between = []; private ushort[] _via = [];
    public int Corners => _corner.Length;

    private bool Stands(int x, int z) => (uint)x < (uint)N && (uint)z < (uint)N && Solid[z * N + x];

    private void FindCorners()
    {
        var found = new List<Vector2>(); if (_war) { foreach (var i in _edge.Order()) { var (x, z) = (i % N, i / N); if (x >= 2 && z >= 2 && x < N - 2 && z < N - 2) Corner(x, z); } } else for (var z = 2; z < N - 2; z++) for (var x = 2; x < N - 2; x++) Corner(x, z);
        void Corner(int x, int z)
        {
            if (Solid[z * N + x]) return; var outer = false; for (var k = 0; k < 4 && !outer; k++) { int dx = (k & 1) * 2 - 1, dz = (k >> 1) * 2 - 1; outer = Stands(x + dx, z + dz) && !Stands(x + dx, z) && !Stands(x, z + dz); }
            if (outer) found.Add(new Vector2(x - Half, z - Half));
        }
        _corner = found.ToArray(); var n = _corner.Length; _between = new float[n * n]; _via = new ushort[n * n]; Array.Fill(_between, 1e9f);
        Parallel.For(0, n, a => { for (var b = 0; b < n; b++) { _via[a * n + b] = (ushort)b; if (a == b) _between[a * n + b] = 0; else if (Vector2.DistanceSquared(_corner[a], _corner[b]) < _link * _link && Open(_corner[a].X, _corner[a].Y, _corner[b].X, _corner[b].Y)) _between[a * n + b] = Vector2.Distance(_corner[a], _corner[b]); } });
        for (var k = 0; k < n; k++) for (var a = 0; a < n; a++) { var ak = _between[a * n + k]; if (ak > 1e8f) continue; for (var b = 0; b < n; b++) if (ak + _between[k * n + b] < _between[a * n + b] - 1e-3f) { _between[a * n + b] = ak + _between[k * n + b]; _via[a * n + b] = _via[a * n + k]; } }
    }

    // ---- A war's buildings

    private readonly bool _war; private float _link = 1e9f; private ulong _sum; private readonly HashSet<int> _edge = [];
    /// <summary>In a war: which building stands on a 1 m square, its number + 1. Nobody's: 0.</summary>
    public readonly ushort[] Owner = [];

    /// <summary>The squares under a block become solid, or open again.</summary>
    private void Fill(in Block block, bool on, int owner)
    {
        float c = MathF.Cos(block.Yaw), s = MathF.Sin(block.Yaw); var b = block with { X = block.X + block.Ahead * s, Z = block.Z + block.Ahead * c }; var r = b.HalfWide + b.HalfThick + 1;
        for (var z = (int)(b.Z - r + Half); z <= b.Z + r + Half; z++) for (var x = (int)(b.X - r + Half); x <= b.X + r + Half; x++)
        {
            if ((uint)x >= N || (uint)z >= N) continue; float dx = x - Half - b.X, dz = z - Half - b.Z, u = dx * c - dz * s, v = dx * s + dz * c; if (_war && on) _edge.Add(z * N + x);
            if (MathF.Abs(u) > b.HalfWide + 0.35f || MathF.Abs(v) > b.HalfThick + 0.35f) continue; var i = z * N + x;
            if (on) { Solid[i] = true; _top[i] = MathF.Max(_top[i], (_war ? _walk[i] : _base[i]) + b.Height); if (_war) Owner[i] = (ushort)owner; } else if (Owner[i] == owner) { Solid[i] = false; _top[i] = _walk[i]; Owner[i] = 0; }
        }
    }

    /// <summary>A building of a war stands from now on, or no longer does. Between steps or where one thread works alone. Costs some milliseconds when many stand.</summary>
    public void Stand(in Block block, bool on, int number) { Fill(block, on, number + 1); Roughen(block.X, block.Z, block.HalfWide + block.HalfThick + 1); FindCorners(); _sum = Dice.Mix(_sum ^ (ulong)(number + 1) << 1 ^ (on ? 1UL : 0)); }

    /// <summary>Whether a block would stand on free, fairly level ground. Why: what is wrong, in plain words.</summary>
    public bool Fits(in Block b, float steep, out string why)
    {
        why = ""; var r = b.HalfWide + b.HalfThick + 1; if (MathF.Abs(b.X) + r > Half - 6 || MathF.Abs(b.Z) + r > Half - 6) { why = "Too near the edge of the map"; return false; }
        float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw), lo = 1e9f, hi = -1e9f; for (var z = (int)(b.Z - r + Half); z <= b.Z + r + Half; z++) for (var x = (int)(b.X - r + Half); x <= b.X + r + Half; x++)
        {
            float dx = x - Half - b.X, dz = z - Half - b.Z, u = dx * c - dz * s, v = dx * s + dz * c; if (MathF.Abs(u) > b.HalfWide + 1.5f || MathF.Abs(v) > b.HalfThick + 1.5f) continue; var i = z * N + x; if (Solid[i]) { why = "Something stands there"; return false; } lo = MathF.Min(lo, _walk[i]); hi = MathF.Max(hi, _walk[i]);
        }
        if (hi - lo > steep * 2 * MathF.Max(b.HalfWide, b.HalfThick) + 0.6f) { why = "Too steep"; return false; } return true;
    }

    /// <summary>Whether a person can walk straight from one place to the other.</summary>
    public bool Open(float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 0.5f) return true; var n = (int)(len / 0.45f) + 1; dx /= n; dz /= n; var inside = Solid[At(ax, az)];
        for (var i = 1; i <= n; i++) { if (!Solid[At(ax + dx * i, az + dz * i)]) { inside = false; continue; } if (!inside) return false; } return true;
    }

    /// <summary>Metres to walk from a to b round everything that stands, and where to walk to first. 1e9 when there is no way.</summary>
    public float Way(float ax, float az, float bx, float bz, out float x, out float z)
    {
        x = bx; z = bz; float dx = bx - ax, dz = bz - az; if (Open(ax, az, bx, bz)) return MathF.Sqrt(dx * dx + dz * dz); var n = _corner.Length;
        // A goal inside something is reached beside it.
        if (Solid[At(bx, bz)]) { var found = false; for (var r = 1; r <= 8 && !found; r++) for (var k = 0; k < 8 * r && !found; k++) { var t = k * MathF.Tau / (8 * r); float px = bx + MathF.Cos(t) * r, pz = bz + MathF.Sin(t) * r; if (!Solid[At(px, pz)]) { bx = px; bz = pz; found = true; } } if (!found) return 1e9f; x = bx; z = bz; if (Open(ax, az, bx, bz)) return MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); }
        Span<int> last = stackalloc int[n]; var lasts = 0; for (var k = 0; k < n; k++) if (Vector2.DistanceSquared(_corner[k], new Vector2(bx, bz)) < _link * _link && Open(_corner[k].X, _corner[k].Y, bx, bz)) last[lasts++] = k; var to = new Vector2(bx, bz); var from = new Vector2(ax, az); var best = 1e9f;
        for (var k = 0; k < n; k++)
        {
            var d = Vector2.Distance(from, _corner[k]); if (d >= best || d > _link) continue; var rest = 1e9f; var end = -1; for (var e = 0; e < lasts; e++) { var r = _between[k * n + last[e]] + Vector2.Distance(_corner[last[e]], to); if (r < rest) { rest = r; end = last[e]; } }
            if (end < 0 || d + rest >= best || !Open(ax, az, _corner[k].X, _corner[k].Y)) continue; best = d + rest; var at = _corner[k]; if (d < 0.8f) at = k == end ? to : _corner[_via[k * n + end]]; x = at.X; z = at.Y;
        }
        return best;
    }
}
