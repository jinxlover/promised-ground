using System.Numerics;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

/// <summary>
/// Long ways over a whole planet. For each place somebody is going to there is one coarse map on 64 m squares: how far from every square to there, by steepness, water and the roads
/// trucks have worn. It reaches as far as those who asked are away. Near a walker it is made fine: pieces of 256 m on 8 m squares, with everything that stands, shared by all who go
/// that way. Who wants to go somewhere asks with <see cref="Ask"/> (one thread) and follows <see cref="Next"/> (any thread); until there is a map, that says straight ahead.
/// All work is cut small and done while nobody moves: so many squares a tick, always in the same order.
/// </summary>
internal sealed partial class WayMaps : ILoaded
{
    public const float Cell = 8; private const int Big = 64, Tile = 256, In = 32, Wide = 64, Flat = 10, Maps = 192, Ring = 4096, None = int.MaxValue / 2, Pops = 16000, Batch = 8, MostNeeds = 48, KeepMap = 1200, KeepPiece = 1200, Again2 = 2400;
    /// <summary>An 8 m square of water nobody gets through. 250: something stands there, which is only very dear.</summary>
    private const byte Deep = 251;
    /// <summary>What the way costs from each square of a piece or of the planet. Once worked out it stays as it is, so a save can take it a little later.</summary>
    private sealed class Costs : SlowPage { public int[] At = []; public Costs() { } public Costs(int n) => At = new int[n]; }
    private sealed class Fine { public int Used; public readonly Costs Cost = new(Wide * Wide); }
    private sealed class Map : ILoaded
    {
        /// <summary>Goal: its 64 m square, or -1. Reach: the cost up to which the map is right; None: everywhere. Needs: the squares it was asked from.</summary>
        public int Goal = -1, Used = -1, Reach = -1, Again, Born, MadeAt; public ulong Worn, Low; public bool Queued, Whole;
        /// <summary>v0.3.1 (v031-bugmove, 03 B.2): a bug map: its squares cost more where the Hive remembers death (the far danger map); Danger: that map's print when it was made.</summary>
        public bool Bug; public ulong Danger; public readonly List<int> Needs = new(MostNeeds), Tiles = new(256); /* there once Made */ public Costs? Cost; public Fine?[] At = []; [Made("scratch of one step")] public int[] Asked = []; void ILoaded.Loaded() => Asked = new int[At.Length];
        public bool Made => Reach >= 0;
    }
    private struct Job { public int Map, Tile, Born; public Fine Fine; public bool Done; }

    [Made("where the war is")] private readonly Footing _g; private readonly ILand _land; /* a real planet knows its own coarse ground and on which bank of the rivers a place lies */ private readonly Overview? _o; private readonly PlanetLand? _planet; private readonly float _half; private readonly int _c, _t; private readonly Map[] _map = new Map[Maps]; private readonly Queue<int> _todo = new(Maps);
    [Made("from the land")] private readonly ushort[] _step; private readonly byte[] _paved; private readonly byte[]?[] _road; [Made("from the land and what stands")] private readonly byte[]?[] _soil; [Made("the same")] private readonly int[] _soilUsed; [Made("locks")] private readonly object[] _gate = new object[16];
    [Made("empty")] private readonly Stack<Fine> _spareFine = new(); [Made("empty")] private readonly Stack<Costs> _spareCost = new(); [Made("empty")] private readonly Stack<byte[]> _spareSoil = new();
    [Made("emptied in every step")] private readonly int[] _want = new int[1 << 16]; private int _wantN; private readonly Queue<(int, int)> _pieces = new(1024); private readonly HashSet<long> _waiting = new(1024); private readonly Job[] _batch = new Job[Batch]; private int _batchN; private int _tick;
    // The coarse map being worked out, and how far it has come.
    private int _now = -1, _v, _left, _free, _used, _stop; private Costs? _work; private readonly int[] _head = new int[Ring]; private int[] _entryCell = new int[1 << 16], _entryNext = new int[1 << 16];

    public int PiecesLive { get; private set; } public int PiecesMade { get; private set; } public int MapsMade { get; private set; }
    // Ground worn down by shelling (Build 4, P-terrain.md step 9): what crossing a 64 m square costs now, where that is no longer what the land says. Put back into _step after loading.
    private readonly Dictionary<int, ushort> _lowStep = new(4096); private readonly Queue<int> _lowDue = new(LowMost); private readonly byte[] _lowIn; [Made("scratch of one step")] private readonly Vector2[] _lowSpots = new Vector2[256];
    private const int LowMost = 4096, LowEach = 8;
    /// <summary>One number for all the squares whose cost the shelling changed; a map made before it changed is made again (as for roads, at most every few minutes).</summary>
    public ulong Low { get; private set; }

    public WayMaps(Footing g, ILand land, Overview? overview = null)
    {
        _o = overview; _planet = land as PlanetLand; _g = g; _land = land; _half = g.Half; _c = (int)MathF.Ceiling(2 * g.Half / Big); _t = (int)MathF.Ceiling(2 * g.Half / Tile); _step = new ushort[_c * _c]; _paved = new byte[_c * _c]; _road = new byte[]?[_t * _t]; _soil = new byte[]?[_t * _t]; _soilUsed = new int[_t * _t]; for (var i = 0; i < Maps; i++) _map[i] = new Map(); for (var i = 0; i < _gate.Length; i++) _gate[i] = new object(); _lowIn = new byte[_c * _c]; Parallel.For(0, _c, Ground);
    }

    // ---- The ground. Only from the land, what stands and what trucks have worn, so it can be forgotten and worked out again.

    /// <summary>What crossing one row of 64 m squares costs: 80 on level ground, more where it is steep or wet, 0 where nobody gets through.</summary>
    private void Ground(int cz) { for (var c = cz * _c; c < (cz + 1) * _c; c++) _step[c] = Untouched(c); }

    /// <summary>What crossing a 64 m square costs by the untouched land.</summary>
    private ushort Untouched(int c)
    {
        // A river is narrower than a square: nine looks can miss it, the planet's own overview never does.
        if (_o is { } o) return o.Cost[c] <= 0 ? (ushort)0 : (ushort)Math.Clamp(8 * Flat * o.Cost[c], 8 * Flat, 2800);
        Span<float> h = stackalloc float[9]; int cx = c % _c, cz = c / _c, wet = 0, deep = 0; for (var k = 0; k < 9; k++) { h[k] = _land.Sample(cx * Big - _half + 10.7 + k % 3 * 21.3, cz * Big - _half + 10.7 + k / 3 * 21.3, out var kind); var d = Footing.Depth(kind); if (d == 255) deep++; else if (d > 0) wet++; }
        return deep >= 4 ? (ushort)0 : (ushort)(8 * Flat * Steep(Slope(h)) + 60 * Math.Min(1, wet / 3f) + 40 * deep);
    }
    /// <summary>Metres a metre, from nine heights 21.3 m apart.</summary>
    private static float Slope(ReadOnlySpan<float> h) { var slope = 0f; for (var k = 0; k < 9; k++) { if (k % 3 < 2) slope += MathF.Abs(h[k + 1] - h[k]); if (k < 6) slope += MathF.Abs(h[k + 3] - h[k]); } return slope / (12 * 21.3f * 0.7f); }
    private static float Steep(float slope) => 1 + 1.2f * MathF.Min(2, slope);

    /// <summary>A 64 m square where shells fell: what crossing it costs now that its ground has been worn down (or heaped up), by the slope of the ground as the Earth has it.
    /// A change of less than a sixteenth is left; otherwise the fine pieces there are made again, and maps when they are next looked at. One thread.</summary>
    private void Relower(int c)
    {
        if (_g.Earth is not { } e) return; var first = Untouched(c); if (first == 0) return; var was = Trees(c, first); Span<float> a = stackalloc float[9], b = stackalloc float[9]; int cx = c % _c, cz = c / _c;
        for (var k = 0; k < 9; k++) { double x = cx * Big - _half + 10.7 + k % 3 * 21.3, z = cz * Big - _half + 10.7 + k / 3 * 21.3; a[k] = e.Base(x, z); b[k] = a[k] + e.Broad(x, z); }
        var now = (ushort)Math.Clamp(MathF.Round(was * Steep(Slope(b)) / Steep(Slope(a))), Flat, 2800); if (Math.Abs(now - _step[c]) * 16 < _step[c]) return;
        _step[c] = now; if (now == first) _lowStep.Remove(c); else _lowStep[c] = now; Low = Dice.Mix(Low ^ (ulong)(uint)c ^ (ulong)now << 32); var m = Middle(c); Changed(m.X, m.Y, Big / 2);
    }

    /// <summary>v0.3.10 (v0310-bugs): what the untouched square costs once its wood has burnt down: what it would without trees.</summary>
    private ushort Trees(int c, ushort cost)
    {
        if (_o is null || _planet is null || _o.Ground[c] != GroundKind.Wood || Wire is null) return cost; var m = Middle(c); return Wire.BurntAt(m.X, m.Y) ? (ushort)Math.Clamp(8 * Flat * _o.Cost[c] / _planet.WoodSlow, 8 * Flat, 2800) : cost;
    }
    /// <summary>v0.3.10 (v0310-bugs): the wood round x, z burned down: its square is costed again in the next seconds (Lowering). One thread.</summary>
    internal void Burnt(float x, float z) { var c = BigAt(x, z); if (_lowIn[c] != 0 || _lowDue.Count >= LowMost) return; _lowIn[c] = 1; _lowDue.Enqueue(c); }

    /// <summary>Takes where the ground was dug or slid (from the footing) and, once a second, costs a few of those squares again. One thread.</summary>
    private void Lowering(int tick)
    {
        _g.Settle(); var n = _g.TakeLowered(_lowSpots); for (var i = 0; i < n; i++) { var c = BigAt(_lowSpots[i].X, _lowSpots[i].Y); if (_lowIn[c] != 0 || _lowDue.Count >= LowMost) continue; _lowIn[c] = 1; _lowDue.Enqueue(c); }
        if (tick % 20 != 10) return; for (var k = 0; k < LowEach && _lowDue.Count > 0; k++) { var c = _lowDue.Dequeue(); _lowIn[c] = 0; Relower(c); }
    }
    private int StepOf(int c) => _paved[c] >= 6 ? _step[c] * 5 / 8 : _step[c];

    /// <summary>What crossing each 8 m square of a piece costs: 10 on level ground; 250: something stands there.</summary>
    private byte[] SoilOf(int tile)
    {
        if (_soilUsed[tile] != _tick) _soilUsed[tile] = _tick; ref var r = ref _soil[tile]; if (Volatile.Read(ref r) is { } there) return there; lock (_gate[tile & 15])
        {
            if (r is { } now) return now; byte[] s; lock (_spareSoil) s = _spareSoil.Count > 0 ? _spareSoil.Pop() : new byte[In * In]; float x0 = tile % _t * Tile - _half, z0 = tile / _t * Tile - _half; Span<float> h = stackalloc float[(In + 1) * (In + 1)]; for (var z = 0; z <= In; z++) for (var x = 0; x <= In; x++) h[z * (In + 1) + x] = _land.Height(x0 + x * Cell, z0 + z * Cell) + (_g.Earth is { } e ? e.Broad(x0 + x * Cell, z0 + z * Cell) : 0);
            for (var z = 0; z < In; z++) for (var x = 0; x < In; x++)
            {
                var i = z * (In + 1) + x; float a = h[i], b = h[i + 1], c = h[i + In + 1], d = h[i + In + 2], gx = (b + d - a - c) / 16, gz = (c + d - a - b) / 16; _land.Sample(x0 + x * Cell + 4, z0 + z * Cell + 4, out var kind); var w = Footing.Depth(kind); s[z * In + x] = w == 255 ? Deep : (byte)MathF.Min(200, Flat * Steep(MathF.Sqrt(gx * gx + gz * gz)) / (1 - 0.65f * w / 255));
                if (w != 255) { var extra = ExtraCost(x0 + x * Cell + 4, z0 + z * Cell + 4); if (extra > 0) s[z * In + x] = (byte)Math.Min(200, s[z * In + x] + extra); } // v0.1.2 (C0 hook): wire (defences W3, WayMaps.Extra.cs)
                if (w != 255 && TrenchIn(x0 + x * Cell + 4, z0 + z * Cell + 4) is > 0 and var dug) s[z * In + x] = (byte)Math.Min(200, s[z * In + x] + dug); // v0.1.2 (squads W4): men and bugs may cross a trench, but it costs the climb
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

    /// <summary>A map's number as handed out: its place and how often that place was given before. A number from before the place was given to another goal is refused, so nobody follows somebody else's map.</summary>
    private int Handle(int map) => map | (_map[map].Born & 0x3FFFFF) << 8;
    private Map? Held(int handle, out int map) { map = handle & 0xFF; if (handle < 0 || map >= Maps) return null; var m = _map[map]; return (m.Born & 0x3FFFFF) == handle >> 8 ? m : null; }
    /// <summary>True while the number still means the map it was given for.</summary>
    public bool Holds(int handle) => Held(handle, out _) is { Goal: >= 0 };

    /// <summary>The number of the map to a place, for somebody at fromX, fromZ (left out: for everybody, anywhere). Ask again at least every half minute as long as it is used, or it is given up;
    /// if its place was given to another goal meanwhile, the old number is refused (Next says no) until you ask again. One thread.</summary>
    public int Ask(float x, float z, int tick, float fromX = float.NaN, float fromZ = float.NaN, bool bug = false)
    {
        var goal = Dry(x, z); var old = 0; var at = -1; for (var i = 0; i < Maps; i++) { if (_map[i].Goal == goal && _map[i].Bug == bug) { at = i; break; } if (_map[i].Used < _map[old].Used) old = i; } // v0.3.1 (03 B.2): bugs that hear the Hive ask for their own map
        if (at < 0) { at = old; LetGo(at); _map[at].Goal = goal; _map[at].Bug = bug; if (_map[at].At.Length == 0) { _map[at].At = new Fine?[_t * _t]; _map[at].Asked = new int[_t * _t]; } }
        var m = _map[at]; m.Used = tick; if (float.IsNaN(fromX)) { if (!m.Whole) { m.Whole = true; if (m.Reach != None) Solve(at); } return Handle(at); }
        var from = BigAt(fromX, fromZ); if (m.Made && (m.Reach == None || m.Cost!.At[from] <= m.Reach)) return Handle(at); if (m.Whole || m.Needs.Contains(from)) { if (!m.Made) Solve(at); return Handle(at); } if (m.Needs.Count == MostNeeds) m.Whole = true; else m.Needs.Add(from); Solve(at); return Handle(at);
    }

    /// <summary>The square of a place. Where a river runs through it: the nearest square that can be walked on the same bank, so that nobody is sent to the wrong side.</summary>
    private int Dry(float x, float z)
    {
        var c = BigAt(x, z); if (_step[c] != 0 || _planet is null || _o is null) return c; var bank = _planet.BankOf(x, z); var best = c; var bd = 1e9f; for (var oz = -2; oz <= 2; oz++) for (var ox = -2; ox <= 2; ox++) { int qx = c % _c + ox, qz = c / _c + oz; if ((uint)qx >= _c || (uint)qz >= _c) continue; var q = qz * _c + qx; if (_step[q] == 0 || _o.Bank[q] != bank) continue; var d = Vector2.DistanceSquared(Middle(q), new(x, z)); if (d < bd) { bd = d; best = q; } } return best;
    }

    private void Solve(int map) { var m = _map[map]; if (map == _now) { m.Again = 1; return; } if (m.Queued) return; m.Queued = true; _todo.Enqueue(map); }

    private void LetGo(int map)
    {
        var m = _map[map]; if (m.Goal < 0) return; m.Goal = -1; m.Bug = false; m.Reach = -1; m.Whole = false; m.Again = 0; m.Needs.Clear(); if (m.Cost is { } c) _spareCost.Push(c); m.Cost = null; foreach (var tile in m.Tiles) { _spareFine.Push(m.At[tile]!); m.At[tile] = null; PiecesLive--; } m.Tiles.Clear(); m.Born++; if (map == _now) { _now = -1; _spareCost.Push(_work!); _work = null; }
    }

    /// <summary>Where to walk to first on the way from here. False: near enough to walk straight, or there is no map yet. Any thread. Looking: for a picture, so nothing is asked for.</summary>
    /// <remarks>v0.1.2 (squads W4): smooth: the way is looked down further (squads.lookAhead squares) and he walks straight to the furthest of those he can reach in a straight line
    /// that stays open, dry and on the way down the map, instead of square to square (zigzags on the 8 m grid, and everybody funnelled through the same middles).
    /// v0.3.10: close: it leads on inside 64 m of its goal's middle too, for one whose near way doesn't get there (LongWay).</remarks>
    public bool Next(int handle, float x, float z, out float nx, out float nz, int ahead = 5, bool looking = false, bool smooth = false, bool close = false)
    {
        nx = nz = 0; if (Held(handle, out var map) is not { } m || !m.Made || MathF.Abs(x) >= _half || MathF.Abs(z) >= _half) return false; var goal = Middle(m.Goal); var end = close ? Cell : 64; if ((goal.X - x) * (goal.X - x) + (goal.Y - z) * (goal.Y - z) < end * end) return false; int tx = Tiled(x), tz = Tiled(z), tile = tz * _t + tx;
        if (Volatile.Read(ref m.At[tile]) is { } f)
        {
            if (!looking && f.Used != _tick) f.Used = _tick; var d = f.Cost.At; int cx = (int)((x + _half) / Cell) - tx * In + In / 2, cz = (int)((z + _half) / Cell) - tz * In + In / 2, at = cz * Wide + cx, c = at;
            if (smooth) ahead = Math.Clamp(LookAhead, ahead, 16); Span<int> down = stackalloc int[16]; var downs = 0;
            for (var step = 0; step < ahead; step++)
            {
                var best = c; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { int qx = c % Wide + ox, qz = c / Wide + oz; if ((uint)qx < Wide && (uint)qz < Wide && d[qz * Wide + qx] < d[best]) best = qz * Wide + qx; } if (best == c) break; c = best; if (downs < down.Length) down[downs++] = c;
            }
            if (smooth && downs > 1 && d[at] < None) c = Furthest(d, at, down[..downs], tx, tz, x, z);
            // Pushed off the way, onto a square nobody gets through (the edge of a river): back to the cheapest one beside it.
            if (d[at] >= None) { var best = at; for (var oz = -2; oz <= 2; oz++) for (var ox = -2; ox <= 2; ox++) { int qx = at % Wide + ox, qz = at / Wide + oz; if ((uint)qx < Wide && (uint)qz < Wide && d[qz * Wide + qx] < d[best]) best = qz * Wide + qx; } if (best != at) { nx = (best % Wide + 0.5f - In / 2) * Cell + tx * Tile - _half; nz = (best / Wide + 0.5f - In / 2) * Cell + tz * Tile - _half; return true; } }
            if (c != at && d[at] < None) { nx = (c % Wide + 0.5f - In / 2) * Cell + tx * Tile - _half; nz = (c / Wide + 0.5f - In / 2) * Cell + tz * Tile - _half; return true; }
        }
        else if (!looking && m.Asked[tile] != _tick) { m.Asked[tile] = _tick; var n = Interlocked.Increment(ref _wantN) - 1; if (n < _want.Length) _want[n] = map << 16 | tile; }
        var costs = m.Cost!.At; var b = BigAt(x, z); var b0 = b; for (var step = 0; step < 2; step++) { var best = b; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { int qx = b % _c + ox, qz = b / _c + oz; if ((uint)qx < _c && (uint)qz < _c && costs[qz * _c + qx] < costs[best]) best = qz * _c + qx; } if (best == b) break; b = best; }
        if (b == b0) return false; var p = Middle(b); nx = p.X; nz = p.Y; return true;
    }

    /// <summary>The furthest square of the way down (in order) that he can walk to straight from x, z: open and dry (Footing.Clear), every square crossed still on the way
    /// (its cost no more than a little above where he stands, so no shortcut through wire, a trench line or a bog the map went round). The first square when none is.</summary>
    private int Furthest(int[] d, int at, ReadOnlySpan<int> down, int tx, int tz, float x, float z)
    {
        var top = d[at] + 2 * Flat;
        for (var k = down.Length - 1; k > 0; k--)
        {
            int c = down[k]; float px = (c % Wide + 0.5f - In / 2) * Cell + tx * Tile - _half, pz = (c / Wide + 0.5f - In / 2) * Cell + tz * Tile - _half; var ok = true;
            float dx = px - x, dz = pz - z; var n = (int)(MathF.Sqrt(dx * dx + dz * dz) / (Cell * 0.5f)) + 1;
            // review: the limit falls with the way (as far down the line as the way has fallen, plus a little), so wire or a bog near the far end isn't let through on the start's cost
            for (var i = 1; i < n && ok; i++) { int qx = (int)((x + dx * i / n + _half) / Cell) - tx * In + In / 2, qz = (int)((z + dz * i / n + _half) / Cell) - tz * In + In / 2; if ((uint)qx >= Wide || (uint)qz >= Wide || d[qz * Wide + qx] > top - (long)(d[at] - d[c]) * i / n) ok = false; }
            if (ok && _g.Clear(x, z, px, pz)) return c;
        }
        return down[0];
    }

    /// <summary>v0.1.2 (squads W4): how many squares a smoothed way looks down (tactics squads.lookAhead), and what crossing a trench adds to a square (squads.trenchCost), from the war's data.</summary>
    private int LookAhead => Wire?.WayLookAhead ?? 10;
    private byte TrenchCost => Wire?.WayTrenchCost ?? 6;

    /// <summary>What a trench in the 8 m square round x, z adds to crossing it (its floor at the middle or a corner). Any thread: reads the Earth.</summary>
    private byte TrenchIn(float x, float z)
    {
        if (TrenchCost == 0) return 0; for (var k = 0; k < 5; k++) { float ox = k == 0 ? 0 : (k & 1) == 0 ? 2.5f : -2.5f, oz = k == 0 ? 0 : k < 3 ? 2.5f : -2.5f; if (_g.Dug(x + ox, z + oz)) return TrenchCost; } return 0;
    }

    /// <summary>v0.3.10: whether this map ends (the middle of its goal's square) within that many metres of x, z. False when the number no longer means a map.</summary>
    public bool EndsWithin(int handle, float x, float z, float metres) => Held(handle, out _) is { Goal: >= 0 } m && Vector2.DistanceSquared(Middle(m.Goal), new(x, z)) < metres * metres;

    /// <summary>Metres to go from here, about; a very large number when there is no way or no map yet.</summary>
    public float Far(int handle, float x, float z) { if (Held(handle, out _) is not { Made: true } m) return 1e6f; var v = m.Cost!.At[BigAt(x, z)]; return v >= None || v > m.Reach ? 1e6f : v * (Cell / Flat); }

    /// <summary>The whole way, for drawing. Returns how many points.</summary>
    public int Copy(int map, float x, float z, Span<Vector2> into, int every = 3)
    {
        if (into.Length < 2) return 0; var n = 0; into[n++] = new Vector2(x, z); while (n < into.Length - 1 && Next(map, into[n - 1].X, into[n - 1].Y, out var a, out var b, every, true)) into[n++] = new Vector2(a, b); if (Held(map, out _) is { Goal: >= 0 } held) into[n++] = Middle(held.Goal); return n;
    }

    // ---- Working. Turn (one thread) says what is done next and takes in what is done; Slice and Piece do it, while nobody moves.

    public int Pieces => _batchN;

    public void Turn(int tick)
    {
        Lowering(tick);
        for (var i = 0; i < _batchN; i++) { var j = _batch[i]; var m = _map[j.Map]; _waiting.Remove((long)j.Map << 32 | (uint)j.Tile); if (!j.Done || m.Goal < 0 || m.Born != j.Born) { _spareFine.Push(j.Fine); continue; } if (m.At[j.Tile] is { } was) _spareFine.Push(was); else { PiecesLive++; m.Tiles.Add(j.Tile); } PiecesMade++; j.Fine.Used = _tick; m.At[j.Tile] = j.Fine; } _batchN = 0;
        // What walkers asked for came from many threads: in order, and each once.
        Gather();
        _tick = tick; while (_batchN < Batch && _pieces.Count > 0) { var (map, tile) = _pieces.Dequeue(); if (_map[map].Goal < 0 || !_map[map].Made) { _waiting.Remove((long)map << 32 | (uint)tile); continue; } _batch[_batchN++] = new Job { Map = map, Tile = tile, Born = _map[map].Born, Fine = _spareFine.Count > 0 ? _spareFine.Pop() : new Fine() }; }
        if (_now >= 0 && _left == 0) Finished(); if (_now < 0 && _todo.Count > 0) Begin(_todo.Dequeue()); if (tick % 20 != 0) return;
        var k = tick / 20 % Maps; var old = _map[k]; if (old.Goal >= 0 && tick - old.Used > KeepMap) LetGo(k); else if (old.Goal >= 0)
        {
            for (var i = old.Tiles.Count - 1; i >= 0; i--) { var tile = old.Tiles[i]; var f = old.At[tile]!; if (tick - f.Used <= KeepPiece) continue; old.Tiles[i] = old.Tiles[^1]; old.Tiles.RemoveAt(old.Tiles.Count - 1); old.At[tile] = null; _spareFine.Push(f); PiecesLive--; }
            if (old.Made && (old.Worn != Worn || old.Low != Low || old.Bug && old.Danger != DangerPrint) && tick - old.MadeAt > Again2) { old.Worn = Worn; old.Low = Low; old.Danger = DangerPrint; Solve(k); foreach (var tile in old.Tiles) Enqueue(k, tile); } // the roads, or the ground, have changed
        }
        for (var i = tick / 20 % 64; i < _soil.Length; i += 64) if (_soil[i] is { } s && tick - _soilUsed[i] > KeepPiece) { _spareSoil.Push(s); _soil[i] = null; }
    }

    /// <summary>What walkers asked for in this step, also once at its end: nothing is left lying between steps. One thread.</summary>
    public void Gather() { var n = Math.Min(_wantN, _want.Length); if (n == 0) return; var w = _want.AsSpan(0, n); w.Sort(); for (var i = 0; i < n; i++) if (i == 0 || w[i] != w[i - 1]) Enqueue(w[i] >> 16, w[i] & 0xFFFF); _wantN = 0; }

    /// <summary>After loading: the ground of the war as it began is forgotten.</summary>
    void ILoaded.Loaded() { Array.Clear(_soil); foreach (var (c, v) in _lowStep) _step[c] = v; }

    private void Enqueue(int map, int tile) { if (_waiting.Add((long)map << 32 | (uint)tile)) _pieces.Enqueue((map, tile)); }

    private void Begin(int map)
    {
        var m = _map[map]; m.Queued = false; if (m.Goal < 0) return; _now = map; m.Again = 0; _work = _spareCost.Count > 0 ? _spareCost.Pop() : new Costs(_c * _c); _work.Touch(); Array.Fill(_work.At, None); Array.Fill(_head, -1); _used = 0; _free = -1; _v = 0; _stop = None; _left = 0; _work.At[m.Goal] = 0; Put(m.Goal, 0);
    }

    private void Put(int c, int v)
    {
        int e; if (_free >= 0) { e = _free; _free = _entryNext[e]; } else { if (_used == _entryCell.Length) { Array.Resize(ref _entryCell, _used * 2); Array.Resize(ref _entryNext, _used * 2); } e = _used++; } _entryCell[e] = c; _entryNext[e] = _head[v & (Ring - 1)]; _head[v & (Ring - 1)] = e; _left++;
    }

    /// <summary>Some thousand squares more of the coarse map, outwards from its goal, until all who asked are well inside.</summary>
    public void Slice()
    {
        if (_now < 0) return; _work!.Touch(); var m = _map[_now]; var d = _work.At; var c0 = _c; var pops = 0; while (_left > 0 && pops < Pops)
        {
            var e = _head[_v & (Ring - 1)]; if (e < 0) { _v++; if (_v > _stop) { _left = 0; break; } if ((_v & 255) == 0 && _stop == None && !m.Whole && m.Needs.Count > 0) { var far = 0; foreach (var q in m.Needs) far = Math.Max(far, d[q]); if (far < _v) _stop = far + far / 5 + 1200; } continue; }
            _head[_v & (Ring - 1)] = _entryNext[e]; _left--; pops++; var c = _entryCell[e]; _entryNext[e] = _free; _free = e; if (d[c] != _v) continue; int cx = c % c0, cz = c / c0;
            for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((ox | oz) == 0 || (uint)(cx + ox) >= c0 || (uint)(cz + oz) >= c0) continue; var o = c + oz * c0 + ox; var s = StepOf(o); if (s == 0) continue; if (m.Bug) s += DangerStep(o); /* v0.3.1 (03 B.2) */ var w = _v + (ox != 0 && oz != 0 ? s * 14 / 10 : s); if (w < d[o]) { d[o] = w; Put(o, w); } }
        }
    }

    private void Finished()
    {
        var m = _map[_now]; var was = _now; if (m.Cost is { } c) _spareCost.Push(c); m.Cost = _work; _work = null; m.Reach = _stop == None ? None : _stop; _now = -1; MapsMade++; m.MadeAt = _tick; m.Worn = Worn; m.Low = Low; m.Danger = DangerPrint; if (m.Again != 0) { m.Again = 0; Solve(was); }
    }

    /// <summary>One fine piece: from its rim, where the coarse map says how far it is, inwards. Any thread, each its own.</summary>
    public void Piece(int number)
    {
        ref var j = ref _batch[number]; var m = _map[j.Map]; if (m.Born != j.Born || !m.Made) return; j.Fine.Cost.Touch(); var d = j.Fine.Cost.At; Array.Fill(d, None); int tx = j.Tile % _t, tz = j.Tile / _t; Span<int> step = stackalloc int[Wide * Wide]; step.Clear(); for (var qz = tz - 1; qz <= tz + 1; qz++) for (var qx = tx - 1; qx <= tx + 1; qx++)
        {
            if ((uint)qx >= _t || (uint)qz >= _t) continue; var s = SoilOf(qz * _t + qx); var r = _road[qz * _t + qx]; int bx = (qx - tx) * In + In / 2, bz = (qz - tz) * In + In / 2; for (var z = Math.Max(0, -bz); z < Math.Min(In, Wide - bz); z++) for (var x = Math.Max(0, -bx); x < Math.Min(In, Wide - bx); x++) { int v = s[z * In + x]; if (v == Deep) v = 0; else if (v == 250) v = 400; else if (r is not null) v -= v * r[z * In + x] * 3 / 2040; step[(bz + z) * Wide + bx + x] = v; }
        }
        if (m.Bug) BugSteps(step, tx, tz); // v0.3.1 (03 B.2): the fine piece too, or the last 500 m would ignore where they died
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
    [ThreadStatic, Made("scratch of one piece")] private static long[]? Heap;

    /// <summary>v0.3.1 (v031-bugmove, 03 B.2): a bug map's 8 m squares of one piece cost more by the far danger of the 64 m square each lies in (an eighth of it a square, as a square is an
    /// eighth of one); never on a square nobody gets through (0). Any thread: reads the far map, which nothing writes while pieces are made.</summary>
    private void BugSteps(Span<int> step, int tx, int tz)
    {
        if (Wire is null) return; float x0 = tx * Tile - _half - Tile / 2, z0 = tz * Tile - _half - Tile / 2; int bx0 = (int)MathF.Floor((x0 + _half) / Big), bz0 = (int)MathF.Floor((z0 + _half) / Big);
        Span<int> cost = stackalloc int[10 * 10]; for (var j = 0; j < 10; j++) for (var i = 0; i < 10; i++) { int bx = bx0 + i, bz = bz0 + j; cost[j * 10 + i] = (uint)bx < (uint)_c && (uint)bz < (uint)_c ? DangerStep(bz * _c + bx) / 8 : 0; }
        for (var c = 0; c < step.Length; c++)
        {
            if (step[c] == 0) continue; int i = (int)MathF.Floor((x0 + (c % Wide + 0.5f) * Cell + _half) / Big) - bx0, j = (int)MathF.Floor((z0 + (c / Wide + 0.5f) * Cell + _half) / Big) - bz0;
            if ((uint)i < 10 && (uint)j < 10) step[c] += cost[j * 10 + i];
        }
    }

    /// <summary>What the coarse map says of a point between its squares.</summary>
    private int Guess(Map m, float x, float z)
    {
        var at = BigAt(x, z); var best = None; var bank = _o is null ? 0 : _planet!.BankOf(x, z); for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { int qx = at % _c + ox, qz = at / _c + oz; if ((uint)qx >= _c || (uint)qz >= _c) continue; var c = qz * _c + qx; var v = m.Cost!.At[c]; if (v >= None || v > m.Reach) continue; if (_o is not null && _o.Bank[c] != bank && _o.Ground[c] != GroundKind.Ford && _o.Ground[at] != GroundKind.Ford) continue; var p = Middle(c); var w = v + (int)(MathF.Sqrt((p.X - x) * (p.X - x) + (p.Y - z) * (p.Y - z)) * StepOf(at == c || _step[at] == 0 ? c : at) / Big); if (w < best) best = w; } return best;
    }
}
