using System.Numerics;

namespace Dirtside.Sim.Battle;

// Ways round things that stand. Nothing that stands moves during a battle, so the outer corners of everything solid are found once, with the
// shortest way between any two of them; a way is then: straight to a corner that can be seen, round corners, straight on.
internal sealed partial class Footing
{
    private Vector2[] _corner = []; private float[] _between = []; private ushort[] _via = [];
    public int Corners => _corner.Length;

    private bool Stands(int x, int z) => (uint)x < (uint)N && (uint)z < (uint)N && Solid[z * N + x];

    private void FindCorners()
    {
        var found = new List<Vector2>(); for (var z = 2; z < N - 2; z++) for (var x = 2; x < N - 2; x++)
        {
            if (Solid[z * N + x]) continue; var outer = false; for (var k = 0; k < 4 && !outer; k++) { int dx = (k & 1) * 2 - 1, dz = (k >> 1) * 2 - 1; outer = Stands(x + dx, z + dz) && !Stands(x + dx, z) && !Stands(x, z + dz); }
            if (outer) found.Add(new Vector2(x - Half, z - Half));
        }
        _corner = found.ToArray(); var n = _corner.Length; _between = new float[n * n]; _via = new ushort[n * n]; Array.Fill(_between, 1e9f);
        Parallel.For(0, n, a => { for (var b = 0; b < n; b++) { _via[a * n + b] = (ushort)b; if (a == b) _between[a * n + b] = 0; else if (Open(_corner[a].X, _corner[a].Y, _corner[b].X, _corner[b].Y)) _between[a * n + b] = Vector2.Distance(_corner[a], _corner[b]); } });
        for (var k = 0; k < n; k++) for (var a = 0; a < n; a++) { var ak = _between[a * n + k]; if (ak > 1e8f) continue; for (var b = 0; b < n; b++) if (ak + _between[k * n + b] < _between[a * n + b] - 1e-3f) { _between[a * n + b] = ak + _between[k * n + b]; _via[a * n + b] = _via[a * n + k]; } }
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
        Span<int> last = stackalloc int[n]; var lasts = 0; for (var k = 0; k < n; k++) if (Open(_corner[k].X, _corner[k].Y, bx, bz)) last[lasts++] = k; var to = new Vector2(bx, bz); var from = new Vector2(ax, az); var best = 1e9f;
        for (var k = 0; k < n; k++)
        {
            var d = Vector2.Distance(from, _corner[k]); if (d >= best) continue; var rest = 1e9f; var end = -1; for (var e = 0; e < lasts; e++) { var r = _between[k * n + last[e]] + Vector2.Distance(_corner[last[e]], to); if (r < rest) { rest = r; end = last[e]; } }
            if (end < 0 || d + rest >= best || !Open(ax, az, _corner[k].X, _corner[k].Y)) continue; best = d + rest; var at = _corner[k]; if (d < 0.8f) at = k == end ? to : _corner[_via[k * n + end]]; x = at.X; z = at.Y;
        }
        return best;
    }
}
