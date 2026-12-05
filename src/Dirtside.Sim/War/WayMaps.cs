using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>
/// Long ways over a whole planet. For each place somebody is going to there is one coarse map on 64 m squares: how far from every square to there, by steepness, water and the roads
/// trucks have worn. It reaches as far as those who asked are away. Near a walker it is made fine: pieces of 256 m on 8 m squares, with everything that stands, shared by all who go
/// that way. Who wants to go somewhere asks with <see cref="Ask"/> (one thread) and follows <see cref="Next"/> (any thread); until there is a map, that says straight ahead.
/// All work is cut small and done while nobody moves: so many squares a tick, always in the same order.
/// </summary>
internal sealed class WayMaps
{
    public const float Cell = 8; private const int Big = 64, Tile = 256, In = 32, Wide = 64, Flat = 10, Maps = 192, Ring = 4096, None = int.MaxValue / 2, Pops = 16000, Batch = 8, MostNeeds = 48, KeepMap = 1200, KeepPiece = 1200, Again2 = 2400;
    /// <summary>An 8 m square of water nobody gets through. 250: something stands there, which is only very dear.</summary>
    private const byte Deep = 251;
    private sealed class Fine { public int Used; public readonly int[] Cost = new int[Wide * Wide]; }
    private sealed class Map
    {
        /// <summary>Goal: its 64 m square, or -1. Reach: the cost up to which the map is right; None: everywhere. Needs: the squares it was asked from.</summary>
        public int Goal = -1, Used = -1, Reach = -1, Again, Born, MadeAt; public ulong Worn; public bool Queued, Whole; public readonly List<int> Needs = new(MostNeeds), Tiles = new(256); public int[] Cost = []; public Fine?[] At = []; public int[] Asked = [];
        public bool Made => Reach >= 0;
    }
    private struct Job { public int Map, Tile, Born; public Fine Fine; public bool Done; }

    private readonly Footing _g; private readonly ILand _land; /* a real planet knows its own coarse ground and on which bank of the rivers a place lies */ private readonly Overview? _o; private readonly PlanetLand? _planet; private readonly float _half; private readonly int _c, _t; private readonly Map[] _map = new Map[Maps]; private readonly Queue<int> _todo = new(Maps);
    private readonly ushort[] _step; private readonly byte[] _paved; private readonly byte[]?[] _road, _soil; private readonly int[] _soilUsed; private readonly object[] _gate = new object[16];
    private readonly Stack<Fine> _spareFine = new(); private readonly Stack<int[]> _spareCost = new(); private readonly Stack<byte[]> _spareSoil = new();
    private readonly int[] _want = new int[1 << 16]; private int _wantN; private readonly Queue<(int, int)> _pieces = new(1024); private readonly HashSet<long> _waiting = new(1024); private readonly Job[] _batch = new Job[Batch]; private int _batchN; private int _tick;
    // The coarse map being worked out, and how far it has come.
    private int _now = -1, _v, _left, _free, _used, _stop; private int[] _work = []; private readonly int[] _head = new int[Ring]; private int[] _entryCell = new int[1 << 16], _entryNext = new int[1 << 16];

    public int PiecesLive { get; private set; } public int PiecesMade { get; private set; } public int MapsMade { get; private set; }

    public WayMaps(Footing g, ILand land, Overview? overview = null)
    {
        _o = overview; _planet = land as PlanetLand; _g = g; _land = land; _half = g.Half; _c = (int)MathF.Ceiling(2 * g.Half / Big); _t = (int)MathF.Ceiling(2 * g.Half / Tile); _step = new ushort[_c * _c]; _paved = new byte[_c * _c]; _road = new byte[]?[_t * _t]; _soil = new byte[]?[_t * _t]; _soilUsed = new int[_t * _t]; for (var i = 0; i < Maps; i++) _map[i] = new Map(); for (var i = 0; i < _gate.Length; i++) _gate[i] = new object(); Parallel.For(0, _c, Ground);
    }

    // ---- The ground. Only from the land, what stands and what trucks have worn, so it can be forgotten and worked out again.

    /// <summary>What crossing one row of 64 m squares costs: 80 on level ground, more where it is steep or wet, 0 where nobody gets through.</summary>
    private void Ground(int cz)
    {
        // A river is narrower than a square: nine looks can miss it, the planet's own overview never does.
        if (_o is { } o) { for (var c = cz * _c; c < (cz + 1) * _c; c++) _step[c] = o.Cost[c] <= 0 ? (ushort)0 : (ushort)Math.Clamp(8 * Flat * o.Cost[c], 8 * Flat, 2800); return; }
        Span<float> h = stackalloc float[9]; for (var cx = 0; cx < _c; cx++)
        {
            int wet = 0, deep = 0; for (var k = 0; k < 9; k++) { h[k] = _land.Sample(cx * Big - _half + 10.7 + k % 3 * 21.3, cz * Big - _half + 10.7 + k / 3 * 21.3, out var kind); var d = Footing.Depth(kind); if (d == 255) deep++; else if (d > 0) wet++; }
            var slope = 0f; for (var k = 0; k < 9; k++) { if (k % 3 < 2) slope += MathF.Abs(h[k + 1] - h[k]); if (k < 6) slope += MathF.Abs(h[k + 3] - h[k]); } slope /= 12 * 21.3f * 0.7f;
            _step[cz * _c + cx] = deep >= 4 ? (ushort)0 : (ushort)(8 * Flat * Steep(slope) + 60 * Math.Min(1, wet / 3f) + 40 * deep);
        }
    }
    private static float Steep(float slope) => 1 + 1.2f * MathF.Min(2, slope);
    private int StepOf(int c) => _paved[c] >= 6 ? _step[c] * 5 / 8 : _step[c];

    /// <summary>What crossing each 8 m square of a piece costs: 10 on level ground; 250: something stands there.</summary>
    private byte[] SoilOf(int tile)
    {
        if (_soilUsed[tile] != _tick) _soilUsed[tile] = _tick; ref var r = ref _soil[tile]; if (Volatile.Read(ref r) is { } there) return there; lock (_gate[tile & 15])
        {
            if (r is { } now) return now; byte[] s; lock (_spareSoil) s = _spareSoil.Count > 0 ? _spareSoil.Pop() : new byte[In * In]; float x0 = tile % _t * Tile - _half, z0 = tile / _t * Tile - _half; Span<float> h = stackalloc float[(In + 1) * (In + 1)]; for (var z = 0; z <= In; z++) for (var x = 0; x <= In; x++) h[z * (In + 1) + x] = _land.Height(x0 + x * Cell, z0 + z * Cell);
            for (var z = 0; z < In; z++) for (var x = 0; x < In; x++)
            {
                var i = z * (In + 1) + x; float a = h[i], b = h[i + 1], c = h[i + In + 1], d = h[i + In + 2], gx = (b + d - a - c) / 16, gz = (c + d - a - b) / 16; _land.Sample(x0 + x * Cell + 4, z0 + z * Cell + 4, out var kind); var w = Footing.Depth(kind); s[z * In + x] = w == 255 ? Deep : (byte)MathF.Min(200, Flat * Steep(MathF.Sqrt(gx * gx + gz * gz)) / (1 - 0.65f * w / 255));
            }
            _g.Shut(x0, z0, In, Cell, s); Volatile.Write(ref r, s); return s;
        }
    }

    /// <summary>Something stood up or fell: the fine pieces round it are worked out again; until then the old ones serve. One thread.</summary>
    public void Changed(float x, float z, float r)
    {
        r += Cell; int x0 = Tiled(x - r), x1 = Tiled(x + r), z0 = Tiled(z - r), z1 = Tiled(z + r); for (var tz = z0; tz <= z1; tz++) for (var tx = x0; tx <= x1; tx++) if (_soil[tz * _t + tx] is { } s) { _spareSoil.Push(s); _soil[tz * _t + tx] = null; }
        x0 = Tiled(x - r - Tile / 2); x1 = Tiled(x + r + Tile / 2); z0 = Tiled(z - r - Tile / 2); z1 = Tiled(z + r + Tile / 2); for (var i = 0; i < Maps; i++) if (_map[i].Goal >= 0) for (var tz = z0; tz <= z1; tz++) for (var tx = x0; tx <= x1; tx++) if (_map[i].At[tz * _t + tx] is not null) Enqueue(i, tz * _t + tx);
    }

    /// <summary>Wheels went over a place. Roads come from that and from nothing else. One thread. True: it has become a road, or a better one.</summary>
    public bool Wear(float x, float z, int much)
    {
        var tile = Tiled(z) * _t + Tiled(x); var r = _road[tile] ??= new byte[In * In]; int ix = (int)((x + _half) / Cell) & In - 1, iz = (int)((z + _half) / Cell) & In - 1; ref var w = ref r[iz * In + ix]; var was = w; w = (byte)Math.Min(255, w + much); if (was < 64 && w >= 64) { ref var p = ref _paved[BigAt(x, z)]; if (p < 255) p++; } if (w != was) Worn = Dice.Mix(Worn ^ (ulong)(uint)(tile * 1024 + iz * In + ix) ^ (ulong)w << 40); return was < 64 && w >= 64 || was < 160 && w >= 160;
    }
    /// <summary>One number for all the roads there are.</summary>
    public ulong Worn { get; private set; }
    /// <summary>How good the road is there: 0 none .. 1. Any thread.</summary>
    public float Road(float x, float z) { if (MathF.Abs(x) >= _half || MathF.Abs(z) >= _half) return 0; var r = _road[Tiled(z) * _t + Tiled(x)]; return r is null ? 0 : r[((int)((z + _half) / Cell) & In - 1) * In + ((int)((x + _half) / Cell) & In - 1)] / 255f; }
    /// <summary>The roads of the planet, for a map: every 64 m square through which one runs. Returns how many.</summary>
    public int CopyRoads(Span<Vector2> into) { var n = 0; for (var c = 0; c < _paved.Length && n < into.Length; c++) if (_paved[c] >= 6) into[n++] = Middle(c); return n; }

    private int Tiled(float v) => Math.Clamp((int)((v + _half) / Tile), 0, _t - 1);
    private int BigAt(float x, float z) => Math.Clamp((int)((z + _half) / Big), 0, _c - 1) * _c + Math.Clamp((int)((x + _half) / Big), 0, _c - 1);
    private Vector2 Middle(int c) => new((c % _c + 0.5f) * Big - _half, (c / _c + 0.5f) * Big - _half);

    // ---- Asking

    /// <summary>The number of the map to a place, for somebody at fromX, fromZ (left out: for everybody, anywhere). Ask again at least every half minute as long as it is used, or it is given up. One thread.</summary>
    public int Ask(float x, float z, int tick, float fromX = float.NaN, float fromZ = float.NaN)
    {
        var goal = Dry(x, z); var old = 0; var at = -1; for (var i = 0; i < Maps; i++) { if (_map[i].Goal == goal) { at = i; break; } if (_map[i].Used < _map[old].Used) old = i; }
        if (at < 0) { at = old; LetGo(at); _map[at].Goal = goal; if (_map[at].At.Length == 0) { _map[at].At = new Fine?[_t * _t]; _map[at].Asked = new int[_t * _t]; } }
        var m = _map[at]; m.Used = tick; if (float.IsNaN(fromX)) { if (!m.Whole) { m.Whole = true; if (m.Reach != None) Solve(at); } return at; }
        var from = BigAt(fromX, fromZ); if (m.Made && (m.Reach == None || m.Cost[from] <= m.Reach)) return at; if (m.Whole || m.Needs.Contains(from)) { if (!m.Made) Solve(at); return at; } if (m.Needs.Count == MostNeeds) m.Whole = true; else m.Needs.Add(from); Solve(at); return at;
    }

    /// <summary>The square of a place. Where a river runs through it: the nearest square that can be walked on the same bank, so that nobody is sent to the wrong side.</summary>
    private int Dry(float x, float z)
    {
        var c = BigAt(x, z); if (_step[c] != 0 || _planet is null || _o is null) return c; var bank = _planet.BankOf(x, z); var best = c; var bd = 1e9f; for (var oz = -2; oz <= 2; oz++) for (var ox = -2; ox <= 2; ox++) { int qx = c % _c + ox, qz = c / _c + oz; if ((uint)qx >= _c || (uint)qz >= _c) continue; var q = qz * _c + qx; if (_step[q] == 0 || _o.Bank[q] != bank) continue; var d = Vector2.DistanceSquared(Middle(q), new(x, z)); if (d < bd) { bd = d; best = q; } } return best;
    }

    private void Solve(int map) { var m = _map[map]; if (map == _now) { m.Again = 1; return; } if (m.Queued) return; m.Queued = true; _todo.Enqueue(map); }

    private void LetGo(int map)
    {
        var m = _map[map]; if (m.Goal < 0) return; m.Goal = -1; m.Reach = -1; m.Whole = false; m.Again = 0; m.Needs.Clear(); if (m.Cost.Length > 0) _spareCost.Push(m.Cost); m.Cost = []; foreach (var tile in m.Tiles) { _spareFine.Push(m.At[tile]!); m.At[tile] = null; PiecesLive--; } m.Tiles.Clear(); m.Born++; if (map == _now) { _now = -1; _spareCost.Push(_work); _work = []; }
    }

    /// <summary>Where to walk to first on the way from here. False: near enough to walk straight, or there is no map yet. Any thread. Looking: for a picture, so nothing is asked for.</summary>
    public bool Next(int map, float x, float z, out float nx, out float nz, int ahead = 5, bool looking = false)
    {
        nx = nz = 0; if (map < 0) return false; var m = _map[map]; if (!m.Made || MathF.Abs(x) >= _half || MathF.Abs(z) >= _half) return false; var goal = Middle(m.Goal); if ((goal.X - x) * (goal.X - x) + (goal.Y - z) * (goal.Y - z) < 64 * 64) return false; int tx = Tiled(x), tz = Tiled(z), tile = tz * _t + tx;
        if (Volatile.Read(ref m.At[tile]) is { } f)
        {
            if (!looking && f.Used != _tick) f.Used = _tick; var d = f.Cost; int cx = (int)((x + _half) / Cell) - tx * In + In / 2, cz = (int)((z + _half) / Cell) - tz * In + In / 2, at = cz * Wide + cx, c = at; for (var step = 0; step < ahead; step++)
            {
                var best = c; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { int qx = c % Wide + ox, qz = c / Wide + oz; if ((uint)qx < Wide && (uint)qz < Wide && d[qz * Wide + qx] < d[best]) best = qz * Wide + qx; } if (best == c) break; c = best;
            }
            if (c != at && d[at] < None) { nx = (c % Wide + 0.5f - In / 2) * Cell + tx * Tile - _half; nz = (c / Wide + 0.5f - In / 2) * Cell + tz * Tile - _half; return true; }
        }
        else if (!looking && m.Asked[tile] != _tick) { m.Asked[tile] = _tick; var n = Interlocked.Increment(ref _wantN) - 1; if (n < _want.Length) _want[n] = map << 16 | tile; }
        var b = BigAt(x, z); var b0 = b; for (var step = 0; step < 2; step++) { var best = b; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { int qx = b % _c + ox, qz = b / _c + oz; if ((uint)qx < _c && (uint)qz < _c && m.Cost[qz * _c + qx] < m.Cost[best]) best = qz * _c + qx; } if (best == b) break; b = best; }
        if (b == b0) return false; var p = Middle(b); nx = p.X; nz = p.Y; return true;
    }

    /// <summary>Metres to go from here, about; a very large number when there is no way or no map yet.</summary>
    public float Far(int map, float x, float z) { if (map < 0 || !_map[map].Made) return 1e6f; var v = _map[map].Cost[BigAt(x, z)]; return v >= None || v > _map[map].Reach ? 1e6f : v * (Cell / Flat); }

    /// <summary>The whole way, for drawing. Returns how many points.</summary>
    public int Copy(int map, float x, float z, Span<Vector2> into, int every = 3)
    {
        if (into.Length < 2) return 0; var n = 0; into[n++] = new Vector2(x, z); while (n < into.Length - 1 && Next(map, into[n - 1].X, into[n - 1].Y, out var a, out var b, every, true)) into[n++] = new Vector2(a, b); if (map >= 0 && _map[map].Goal >= 0) into[n++] = Middle(_map[map].Goal); return n;
    }

    // ---- Working. Turn (one thread) says what is done next and takes in what is done; Slice and Piece do it, while nobody moves.

    public int Pieces => _batchN;

    public void Turn(int tick)
    {
        for (var i = 0; i < _batchN; i++) { var j = _batch[i]; var m = _map[j.Map]; _waiting.Remove((long)j.Map << 32 | (uint)j.Tile); if (!j.Done || m.Goal < 0 || m.Born != j.Born) { _spareFine.Push(j.Fine); continue; } if (m.At[j.Tile] is { } was) _spareFine.Push(was); else { PiecesLive++; m.Tiles.Add(j.Tile); } PiecesMade++; j.Fine.Used = _tick; m.At[j.Tile] = j.Fine; } _batchN = 0;
        // What walkers asked for came from many threads: in order, and each once.
        var n = Math.Min(_wantN, _want.Length); if (n > 0) { var w = _want.AsSpan(0, n); w.Sort(); for (var i = 0; i < n; i++) if (i == 0 || w[i] != w[i - 1]) Enqueue(w[i] >> 16, w[i] & 0xFFFF); _wantN = 0; }
        _tick = tick; while (_batchN < Batch && _pieces.Count > 0) { var (map, tile) = _pieces.Dequeue(); if (_map[map].Goal < 0 || !_map[map].Made) { _waiting.Remove((long)map << 32 | (uint)tile); continue; } _batch[_batchN++] = new Job { Map = map, Tile = tile, Born = _map[map].Born, Fine = _spareFine.Count > 0 ? _spareFine.Pop() : new Fine() }; }
        if (_now >= 0 && _left == 0) Finished(); if (_now < 0 && _todo.Count > 0) Begin(_todo.Dequeue()); if (tick % 20 != 0) return;
        var k = tick / 20 % Maps; var old = _map[k]; if (old.Goal >= 0 && tick - old.Used > KeepMap) LetGo(k); else if (old.Goal >= 0)
        {
            for (var i = old.Tiles.Count - 1; i >= 0; i--) { var tile = old.Tiles[i]; var f = old.At[tile]!; if (tick - f.Used <= KeepPiece) continue; old.Tiles[i] = old.Tiles[^1]; old.Tiles.RemoveAt(old.Tiles.Count - 1); old.At[tile] = null; _spareFine.Push(f); PiecesLive--; }
            if (old.Made && old.Worn != Worn && tick - old.MadeAt > Again2) { old.Worn = Worn; Solve(k); foreach (var tile in old.Tiles) Enqueue(k, tile); } // the roads have changed
        }
        for (var i = tick / 20 % 64; i < _soil.Length; i += 64) if (_soil[i] is { } s && tick - _soilUsed[i] > KeepPiece) { _spareSoil.Push(s); _soil[i] = null; }
    }

    private void Enqueue(int map, int tile) { if (_waiting.Add((long)map << 32 | (uint)tile)) _pieces.Enqueue((map, tile)); }

    private void Begin(int map)
    {
        var m = _map[map]; m.Queued = false; if (m.Goal < 0) return; _now = map; m.Again = 0; _work = _spareCost.Count > 0 ? _spareCost.Pop() : new int[_c * _c]; Array.Fill(_work, None); Array.Fill(_head, -1); _used = 0; _free = -1; _v = 0; _stop = None; _left = 0; _work[m.Goal] = 0; Put(m.Goal, 0);
    }

    private void Put(int c, int v)
    {
        int e; if (_free >= 0) { e = _free; _free = _entryNext[e]; } else { if (_used == _entryCell.Length) { Array.Resize(ref _entryCell, _used * 2); Array.Resize(ref _entryNext, _used * 2); } e = _used++; } _entryCell[e] = c; _entryNext[e] = _head[v & (Ring - 1)]; _head[v & (Ring - 1)] = e; _left++;
    }

    /// <summary>Some thousand squares more of the coarse map, outwards from its goal, until all who asked are well inside.</summary>
    public void Slice()
    {
        if (_now < 0) return; var m = _map[_now]; var d = _work; var c0 = _c; var pops = 0; while (_left > 0 && pops < Pops)
        {
            var e = _head[_v & (Ring - 1)]; if (e < 0) { _v++; if (_v > _stop) { _left = 0; break; } if ((_v & 255) == 0 && _stop == None && !m.Whole && m.Needs.Count > 0) { var far = 0; foreach (var q in m.Needs) far = Math.Max(far, d[q]); if (far < _v) _stop = far + far / 5 + 1200; } continue; }
            _head[_v & (Ring - 1)] = _entryNext[e]; _left--; pops++; var c = _entryCell[e]; _entryNext[e] = _free; _free = e; if (d[c] != _v) continue; int cx = c % c0, cz = c / c0;
            for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((ox | oz) == 0 || (uint)(cx + ox) >= c0 || (uint)(cz + oz) >= c0) continue; var o = c + oz * c0 + ox; var s = StepOf(o); if (s == 0) continue; var w = _v + (ox != 0 && oz != 0 ? s * 14 / 10 : s); if (w < d[o]) { d[o] = w; Put(o, w); } }
        }
    }

    private void Finished()
    {
        var m = _map[_now]; var was = _now; if (m.Cost.Length > 0) _spareCost.Push(m.Cost); m.Cost = _work; _work = []; m.Reach = _stop == None ? None : _stop; _now = -1; MapsMade++; m.MadeAt = _tick; m.Worn = Worn; if (m.Again != 0) { m.Again = 0; Solve(was); }
    }

    /// <summary>One fine piece: from its rim, where the coarse map says how far it is, inwards. Any thread, each its own.</summary>
    public void Piece(int number)
    {
        ref var j = ref _batch[number]; var m = _map[j.Map]; if (m.Born != j.Born || !m.Made) return; var d = j.Fine.Cost; Array.Fill(d, None); int tx = j.Tile % _t, tz = j.Tile / _t; Span<int> step = stackalloc int[Wide * Wide]; step.Clear(); for (var qz = tz - 1; qz <= tz + 1; qz++) for (var qx = tx - 1; qx <= tx + 1; qx++)
        {
            if ((uint)qx >= _t || (uint)qz >= _t) continue; var s = SoilOf(qz * _t + qx); var r = _road[qz * _t + qx]; int bx = (qx - tx) * In + In / 2, bz = (qz - tz) * In + In / 2; for (var z = Math.Max(0, -bz); z < Math.Min(In, Wide - bz); z++) for (var x = Math.Max(0, -bx); x < Math.Min(In, Wide - bx); x++) { int v = s[z * In + x]; if (v == Deep) v = 0; else if (v == 250) v = 400; else if (r is not null) v -= v * r[z * In + x] * 3 / 2040; step[(bz + z) * Wide + bx + x] = v; }
        }
        var heap = Heap ??= new long[Wide * Wide * 4]; var n = 0; void Push(int c, int v) { if (n == heap.Length) return; var k = (long)v << 12 | (uint)c; var i = n++; while (i > 0) { var up = (i - 1) / 2; if (heap[up] <= k) break; heap[i] = heap[up]; i = up; } heap[i] = k; }
        float x0 = tx * Tile - _half - Tile / 2, z0 = tz * Tile - _half - Tile / 2; for (var i = 0; i < Wide; i++) foreach (var c in (ReadOnlySpan<int>)[i, (Wide - 1) * Wide + i, i * Wide, i * Wide + Wide - 1])
        {
            if (step[c] == 0) continue; float px = x0 + (c % Wide + 0.5f) * Cell, pz = z0 + (c / Wide + 0.5f) * Cell; var v = Guess(m, px, pz); if (v < d[c]) { d[c] = v; Push(c, v); }
        }
        var goal = Middle(m.Goal); int gx = (int)((goal.X - x0) / Cell), gz = (int)((goal.Y - z0) / Cell); if (goal.X > x0 && goal.Y > z0 && gx < Wide && gz < Wide) { d[gz * Wide + gx] = 0; Push(gz * Wide + gx, 0); }
        j.Done = n > 0; while (n > 0)
        {
            var k = heap[0]; var l = heap[--n]; { var i = 0; while (true) { var a = 2 * i + 1; if (a >= n) break; if (a + 1 < n && heap[a + 1] < heap[a]) a++; if (heap[a] >= l) break; heap[i] = heap[a]; i = a; } heap[i] = l; }
            var c = (int)(k & 4095); var v = (int)(k >> 12); if (d[c] != v) continue; int cx = c % Wide, cz = c / Wide; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((ox | oz) == 0 || (uint)(cx + ox) >= Wide || (uint)(cz + oz) >= Wide) continue; var o = c + oz * Wide + ox; if (step[o] == 0) continue; var w = v + (ox != 0 && oz != 0 ? step[o] * 14 / 10 : step[o]); if (w < d[o]) { d[o] = w; Push(o, w); } }
        }
    }
    [ThreadStatic] private static long[]? Heap;

    /// <summary>What the coarse map says of a point between its squares.</summary>
    private int Guess(Map m, float x, float z)
    {
        var at = BigAt(x, z); var best = None; var bank = _o is null ? 0 : _planet!.BankOf(x, z); for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { int qx = at % _c + ox, qz = at / _c + oz; if ((uint)qx >= _c || (uint)qz >= _c) continue; var c = qz * _c + qx; var v = m.Cost[c]; if (v >= None || v > m.Reach) continue; if (_o is not null && _o.Bank[c] != bank && _o.Ground[c] != GroundKind.Ford && _o.Ground[at] != GroundKind.Ford) continue; var p = Middle(c); var w = v + (int)(MathF.Sqrt((p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z)) * StepOf(at == c || _step[at] == 0 ? c : at) / Big); if (w < best) best = w; } return best;
    }

    // ---- For a save. The roads can't be worked out again; the maps could, but not at the same moment, and then the war would go on a little differently.

    public void Write(BinaryWriter to)
    {
        void All(int[] a) { to.Write(a.Length); to.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); } to.Write(Worn); to.Write(_tick); var roads = Enumerable.Range(0, _road.Length).Where(i => _road[i] is not null).ToArray(); to.Write(roads.Length); foreach (var i in roads) { to.Write(i); to.Write(_road[i]!); } to.Write(_paved);
        foreach (var m in _map)
        {
            to.Write(m.Queued); to.Write(m.Born); to.Write(m.Goal); if (m.Goal < 0) continue; to.Write(m.Used); to.Write(m.Reach); to.Write(m.Again); to.Write(m.MadeAt); to.Write(m.Worn); to.Write(m.Whole); to.Write(m.Needs.Count); foreach (var n in m.Needs) to.Write(n); All(m.Cost); to.Write(m.Tiles.Count); foreach (var tile in m.Tiles) { to.Write(tile); to.Write(m.At[tile]!.Used); All(m.At[tile]!.Cost); }
        }
        to.Write(_todo.Count); foreach (var i in _todo) to.Write(i); to.Write(_pieces.Count); foreach (var (m, t) in _pieces) { to.Write(m); to.Write(t); } to.Write(_batchN); for (var i = 0; i < _batchN; i++) { to.Write(_batch[i].Map); to.Write(_batch[i].Tile); to.Write(_batch[i].Born); }
        to.Write(_now); foreach (var v in (ReadOnlySpan<int>)[_v, _left, _free, _used, _stop]) to.Write(v); if (_now >= 0) { All(_work); All(_head); All(_entryCell[.._used]); All(_entryNext[.._used]); } to.Write(_wantN); for (var i = 0; i < _wantN; i++) to.Write(_want[i]);
    }

    public void Read(BinaryReader from)
    {
        int[] All() { var a = new int[from.ReadInt32()]; from.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); return a; } Worn = from.ReadUInt64(); _tick = from.ReadInt32(); Array.Clear(_road); for (var n = from.ReadInt32(); n > 0; n--) { var i = from.ReadInt32(); _road[i] = from.ReadBytes(In * In); } from.BaseStream.ReadExactly(_paved);
        for (var i = 0; i < Maps; i++)
        {
            LetGo(i); var m = _map[i]; m.Queued = from.ReadBoolean(); m.Born = from.ReadInt32(); m.Goal = from.ReadInt32(); if (m.Goal < 0) continue; m.At = new Fine?[_t * _t]; m.Asked = new int[_t * _t]; m.Used = from.ReadInt32(); m.Reach = from.ReadInt32(); m.Again = from.ReadInt32(); m.MadeAt = from.ReadInt32(); m.Worn = from.ReadUInt64(); m.Whole = from.ReadBoolean(); for (var n = from.ReadInt32(); n > 0; n--) m.Needs.Add(from.ReadInt32()); m.Cost = All(); for (var n = from.ReadInt32(); n > 0; n--) { var tile = from.ReadInt32(); var f = new Fine { Used = from.ReadInt32() }; All().CopyTo(f.Cost, 0); m.At[tile] = f; m.Tiles.Add(tile); PiecesLive++; }
        }
        _todo.Clear(); for (var n = from.ReadInt32(); n > 0; n--) _todo.Enqueue(from.ReadInt32()); _pieces.Clear(); _waiting.Clear(); for (var n = from.ReadInt32(); n > 0; n--) Enqueue(from.ReadInt32(), from.ReadInt32()); _batchN = from.ReadInt32(); for (var i = 0; i < _batchN; i++) { _batch[i] = new Job { Map = from.ReadInt32(), Tile = from.ReadInt32(), Born = from.ReadInt32(), Fine = new Fine() }; _waiting.Add((long)_batch[i].Map << 32 | (uint)_batch[i].Tile); }
        _now = from.ReadInt32(); _v = from.ReadInt32(); _left = from.ReadInt32(); _free = from.ReadInt32(); _used = from.ReadInt32(); _stop = from.ReadInt32(); if (_now >= 0) { _work = All(); All().CopyTo(_head, 0); var a = All(); var b = All(); if (a.Length > _entryCell.Length) { _entryCell = new int[a.Length * 2]; _entryNext = new int[a.Length * 2]; } a.CopyTo(_entryCell, 0); b.CopyTo(_entryNext, 0); } _wantN = from.ReadInt32(); for (var i = 0; i < _wantN; i++) _want[i] = from.ReadInt32();
    }
}
