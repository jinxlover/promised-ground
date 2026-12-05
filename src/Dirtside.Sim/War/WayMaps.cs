using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>
/// Long ways on a war's large map. One map for each place somebody is going to, on 8 m squares, shared by everybody who goes there: trucks, marching squads, households.
/// Who wants to go somewhere asks with <see cref="Ask"/> (one thread, between the thinking and the moving) and walks down the map with <see cref="Next"/> (any thread);
/// until the map is ready <see cref="Next"/> says straight ahead. At most one map is worked out in a tick.
/// </summary>
internal sealed class WayMaps
{
    public const float Cell = 8; private const int Maps = 96, Ring = 4096, None = int.MaxValue / 2;
    private sealed class Map { public int Goal = -1, Used = -1, Made = -1; public int[] Cost = []; }
    private readonly Footing _g; private readonly float _half; public readonly int C; private readonly Map[] _map = new Map[Maps]; private readonly int[] _step, _head = new int[Ring], _entryCell, _entryNext; private readonly Queue<int> _todo = new(Maps); private int _grounded;

    public WayMaps(Footing g) { _g = g; _half = g.Half; C = (int)MathF.Ceiling(2 * g.Half / Cell); _step = new int[C * C]; _entryCell = new int[C * C * 8]; _entryNext = new int[C * C * 8]; for (var i = 0; i < Maps; i++) _map[i] = new Map(); }

    private int At(float x, float z) => Math.Clamp((int)((z + _half) / Cell), 0, C - 1) * C + Math.Clamp((int)((x + _half) / Cell), 0, C - 1);
    private Vector2 Middle(int c) => new((c % C + 0.5f) * Cell - _half, (c / C + 0.5f) * Cell - _half);

    /// <summary>The number of the map to a place. Ask again now and then (at least every few seconds) as long as it is used, or it is given to somebody else.</summary>
    public int Ask(float x, float z, int tick)
    {
        var goal = At(x, z); var old = 0; for (var i = 0; i < Maps; i++) { if (_map[i].Goal == goal) { _map[i].Used = tick; return i; } if (_map[i].Used < _map[old].Used) old = i; }
        var m = _map[old]; m.Goal = goal; m.Used = tick; m.Made = -1; if (m.Cost.Length == 0) m.Cost = new int[C * C]; if (!_todo.Contains(old)) _todo.Enqueue(old); return old;
    }

    /// <summary>The ground has changed for walkers: buildings stood up or fell. All maps in use are worked out again, one a tick; until then the old ones serve.</summary>
    public void Changed() { _grounded = -1; for (var i = 0; i < Maps; i++) if (_map[i].Goal >= 0 && !_todo.Contains(i)) _todo.Enqueue(i); }

    /// <summary>One map of those asked for. While nobody moves.</summary>
    public void Work(int tick)
    {
        if (_grounded <= 0) { _grounded = 1; Ground(); } if (_todo.Count == 0) return; var m = _map[_todo.Dequeue()]; var c0 = C; var d = m.Cost; Array.Fill(d, None); Array.Fill(_head, -1); var used = 0; void Put(int c, int v) { if (used == _entryCell.Length) return; _entryCell[used] = c; _entryNext[used] = _head[v & (Ring - 1)]; _head[v & (Ring - 1)] = used++; }
        d[m.Goal] = 0; Put(m.Goal, 0); var empty = 0; for (var v = 0; empty < Ring; v++)
        {
            var e = _head[v & (Ring - 1)]; if (e < 0) { empty++; continue; } empty = 0; _head[v & (Ring - 1)] = -1;
            for (; e >= 0; e = _entryNext[e])
            {
                var c = _entryCell[e]; if (d[c] != v) continue; int cx = c % c0, cz = c / c0; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((ox | oz) == 0 || (uint)(cx + ox) >= c0 || (uint)(cz + oz) >= c0) continue; var o = c + oz * c0 + ox; var w = v + (ox != 0 && oz != 0 ? _step[o] * 14 / 10 : _step[o]); if (w < d[o]) { d[o] = w; Put(o, w); } }
            }
        }
        m.Made = tick;
    }

    /// <summary>What crossing each square costs, from the 4 m squares in it.</summary>
    private void Ground()
    {
        for (var c = 0; c < _step.Length; c++)
        {
            int x = c % C * 2, z = c / C * 2, sum = 0, shut = 0, n = 0; for (var k = 0; k < 4; k++) { int cx = x + (k & 1), cz = z + (k >> 1); if (cx >= _g.C || cz >= _g.C) continue; n++; var r = _g.Rough[cz * _g.C + cx]; if (r == 255) shut++; else sum += r; }
            _step[c] = shut >= 3 || n == 0 ? 900 : 10 + sum / Math.Max(1, n) / 3 + shut * 25;
        }
    }

    /// <summary>Where to walk to first on the way from here. False: near enough to walk straight, or the map isn't ready yet.</summary>
    public bool Next(int map, float x, float z, out float nx, out float nz, int ahead = 5)
    {
        nx = nz = 0; if (map < 0) return false; var m = _map[map]; if (m.Made < 0) return false; var d = m.Cost; var at = At(x, z); var c = at; for (var step = 0; step < ahead; step++)
        {
            var best = c; int cx = c % C, cz = c / C; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((uint)(cx + ox) >= C || (uint)(cz + oz) >= C) continue; var o = c + oz * C + ox; if (d[o] < d[best]) best = o; } if (best == c) break; c = best;
        }
        if (c == at || c == m.Goal) return false; var p = Middle(c); nx = p.X; nz = p.Y; return true;
    }

    /// <summary>Metres to go from here, about; a very large number when there is no way or no map yet.</summary>
    public float Far(int map, float x, float z) => map < 0 || _map[map].Made < 0 || _map[map].Cost[At(x, z)] >= None ? 1e6f : _map[map].Cost[At(x, z)] * (Cell / 10);

    /// <summary>The whole way, for drawing. Returns how many points.</summary>
    public int Copy(int map, float x, float z, Span<Vector2> into, int every = 3)
    {
        if (into.Length < 2) return 0; var n = 0; into[n++] = new Vector2(x, z); while (n < into.Length - 1 && Next(map, into[n - 1].X, into[n - 1].Y, out var a, out var b, every)) into[n++] = new Vector2(a, b); if (map >= 0 && _map[map].Goal >= 0) into[n++] = Middle(_map[map].Goal); return n;
    }
}
