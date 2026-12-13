using System.Numerics;

namespace Dirtside.Sim.Battle;

// The ground of a war, where a whole planet would be a thousand million squares of 1 m. Pages of 32 m exist only where somebody stands, walks, shoots or looks, are made by
// whoever asks first, and are let go when nobody has asked for a while. What is in a page follows from the Earth and from what stands (Footing._standing) and from nothing else,
// so neither the order of making nor having been let go and made again changes anything. What squads see isn't so, and is kept by itself
// (_seen): only where somebody sees something. It is the only thing here that is saved.
internal sealed partial class Footing
{
    private const int PageSide = 32, Row = PageSide + 1;
    [Save.Made("from the Earth and from what stands")] private sealed class Page
    {
        /// <summary>Heights at every metre, the far edge included, so a height between four of them needs one page.</summary>
        public readonly float[] Walk = new float[Row * Row];
        /// <summary>4 m squares: how deep the water is (0 dry, 254 over the head, 255: nobody gets through).</summary>
        public readonly byte[] Water = new byte[64];
        /// <summary>Only where something stands in the way.</summary>
        public Walls? Walls; public bool Wet; public int X, Z, Used;
    }
    private sealed class Walls { public readonly float[] Top = new float[PageSide * PageSide]; public readonly bool[] Solid = new bool[PageSide * PageSide]; public readonly ushort[] Owner = new ushort[PageSide * PageSide]; }

    [Save.Made("pages")] private Page?[] _page = []; /* how many blocks reach into a page, there or not */ private byte[] _built = []; private int _across, _h, _now; [Save.Made("pages")] private int _sweep; [Save.Made("pages")] private readonly Stack<Page> _spare = new(); [Save.Made("pages")] private readonly Stack<Walls> _spareWalls = new(); [Save.Made("pages")] private readonly List<Page> _live = []; [Save.Made("locks")] private readonly object[] _gate = new object[32];
    /// <summary>For each page, there or not: which lookouts see each of its 4 m squares. Null where nobody sees anything, so after every tick the same war has the same ones. Dim: where somebody stopped seeing something in this tick.</summary>
    private ulong[]?[] _seen = []; [Save.Made("emptied every tick")] private readonly List<int> _dim = new(512); [Save.Made("empty")] private readonly Stack<ulong[]> _spareSeen = new();
    public int PagesLive => _live.Count; [Save.Made("measuring only")] private int _made; public int PagesMade => _made;
    /// <summary>Pages nobody has asked for this long are let go (in steps of 64 ticks).</summary>
    private const int KeepFor = 12;

    private void BeginPages(int spare)
    {
        _h = (int)Half; _across = (N + PageSide - 1) / PageSide; _page = new Page?[_across * _across]; _seen = new ulong[]?[_across * _across]; _built = new byte[_across * _across]; _districts = N / District + 1; _sets = new CornerSet?[_districts * _districts]; for (var i = 0; i < _gate.Length; i++) _gate[i] = new object(); _live.EnsureCapacity(spare * 2); for (var i = 0; i < spare; i++) _spare.Push(new Page());
    }

    // ---- Asking. Any thread.

    private Page PageFor(int ix, int iz)
    {
        ref var r = ref _page[(iz >> 5) * _across + (ix >> 5)]; var p = Volatile.Read(ref r) ?? MakePage(ref r, ix >> 5, iz >> 5); if (p.Used != _now) p.Used = _now; return p;
    }
    /// <summary>The nearest metre, as a number along one side of the map.</summary>
    private int Near(float v) => Math.Clamp((int)MathF.Floor(v + 0.5f) + _h, 0, N - 1);
    private int CellOf(float v) => Math.Clamp((int)MathF.Floor(v) + _h >> 2, 0, C - 1);

    private bool SolidAt(int ix, int iz) { if (!_war) return _solid[iz * N + ix]; var w = PageFor(ix, iz).Walls; return w is not null && w.Solid[(iz & 31) << 5 | ix & 31]; }
    private float WalkAt(int ix, int iz) => _war ? PageFor(ix, iz).Walk[(iz & 31) * Row + (ix & 31)] : _walk[iz * N + ix];
    private byte WaterAt(int ix, int iz) { if (!_war) return 0; var p = PageFor(ix, iz); return p.Wet ? p.Water[(iz >> 2 & 7) << 3 | ix >> 2 & 7] : (byte)0; }

    /// <summary>Whether nobody can stand there.</summary>
    public bool Stuck(float x, float z) { if (!_war) return _solid[At(x, z)]; int ix = Near(x), iz = Near(z); var w = PageFor(ix, iz).Walls; return w is not null && w.Solid[(iz & 31) << 5 | ix & 31]; }
    /// <summary>v0.3.9 (v039-temper): in a war: in the middle of a low hulk one can walk through (<see cref="Block.Open"/>): no place to stand for cover.</summary>
    public bool InHulk(float x, float z) { if (!_war) return false; int ix = Near(x), iz = Near(z); var p = PageFor(ix, iz); if (p.Walls is not { } w) return false; var i = (iz & 31) << 5 | ix & 31; return !w.Solid[i] && w.Top[i] > p.Walk[(iz & 31) * Row + (ix & 31)] + 0.5f; }
    /// <summary>The nearest point of the trench net, or <see cref="Nowhere"/>. Nobody digs trenches in a war yet.</summary>
    public int NodeOn(float x, float z) => _war ? Nowhere : NodeAt[At(x, z)];
    /// <summary>In a war: which building stands there, its place in the list + 1. Nobody's: 0.</summary>
    public int OwnerAt(float x, float z) { if (!_war) return 0; int ix = Near(x), iz = Near(z); var w = PageFor(ix, iz).Walls; return w is null ? 0 : w.Owner[(iz & 31) << 5 | ix & 31]; }
    /// <summary>Which lookouts see the 4 m square a place is in, bit by bit.</summary>
    public UInt128 Seen(float x, float z) { if (!_war) return SeenBy[CellAt(x, z)]; int cx = CellOf(x), cz = CellOf(z); return Volatile.Read(ref _seen[(cz >> 3) * _across + (cx >> 3)]) is { } p ? new UInt128(p[64 | (cz & 7) << 3 | cx & 7], p[(cz & 7) << 3 | cx & 7]) : 0; }
    /// <summary>How deep one stands in water: 0 dry .. 1 over the head. The old battle has none.</summary>
    public float Water(float x, float z) { if (!_war) return 0; int ix = Near(x), iz = Near(z); var p = PageFor(ix, iz); return p.Wet ? p.Water[(iz >> 2 & 7) << 3 | ix >> 2 & 7] / 255f : 0; }

    private float WalkFar(float x, float z)
    {
        float fx = MathF.Floor(x), fz = MathF.Floor(z), u = x - fx, v = z - fz; int ix = (int)fx + _h, iz = (int)fz + _h; if ((uint)ix >= (uint)(N - 1) || (uint)iz >= (uint)(N - 1)) { ix = Math.Clamp(ix, 0, N - 2); iz = Math.Clamp(iz, 0, N - 2); u = Math.Clamp(x + _h - ix, 0, 1); v = Math.Clamp(z + _h - iz, 0, 1); }
        var w = PageFor(ix, iz).Walk; var i = (iz & 31) * Row + (ix & 31); var a = w[i] + (w[i + 1] - w[i]) * u; var b = w[i + Row] + (w[i + Row + 1] - w[i + Row]) * u; return a + (b - a) * v;
    }

    private float TopFar(float x, float z) { int ix = Near(x), iz = Near(z); var p = PageFor(ix, iz); return p.Walls is { } w ? w.Top[(iz & 31) << 5 | ix & 31] : p.Walk[(iz & 31) * Row + (ix & 31)]; }

    /// <summary>Whether a building may stand between two places. Asks what is built, not the pages, so it makes none.</summary>
    private bool Walled(float ax, float az, float bx, float bz)
    {
        int x0 = Near(MathF.Min(ax, bx)) >> 5, x1 = Near(MathF.Max(ax, bx)) >> 5, z0 = Near(MathF.Min(az, bz)) >> 5, z1 = Near(MathF.Max(az, bz)) >> 5; for (var z = z0; z <= z1; z++) for (var x = x0; x <= x1; x++) if (_built[z * _across + x] > 0) return true; return false;
    }

    private bool ClearFar(float ax, float ay, float az, float dx, float dy, float dz, float len, float end)
    {
        var step = 1.4f / len; Page? p = null; var at = -1; for (var t = 1.1f / len; t < end; t += step)
        {
            int ix = Near(ax + dx * t), iz = Near(az + dz * t), k = (iz >> 5) * _across + (ix >> 5); if (k != at) { at = k; p = PageFor(ix, iz); } if ((p!.Walls is { } w ? w.Top[(iz & 31) << 5 | ix & 31] : p.Walk[(iz & 31) * Row + (ix & 31)]) > ay + dy * t) return false;
        }
        return true;
    }

    // ---- Making. Any thread, each page once.

    private Page MakePage(ref Page? r, int px, int pz)
    {
        lock (_gate[(px * 7 + pz) & 31])
        {
            if (r is { } there) return there; Page p; lock (_spare) p = _spare.Count > 0 ? _spare.Pop() : new Page(); p.X = px; p.Z = pz; p.Used = _now; var land = _f.Land!; double ox = px * PageSide - _h, oz = pz * PageSide - _h;
            p.Wet = false; for (var z = 0; z < Row; z += 2) for (var x = 0; x < Row; x += 2) if ((x & 3) == 2 && (z & 3) == 2) { p.Walk[z * Row + x] = land.Land.Sample(ox + x, oz + z, out var kind); p.Wet |= (p.Water[(z >> 2) * 8 + (x >> 2)] = Depth(kind)) > 0; } else p.Walk[z * Row + x] = land.Land.Height(ox + x, oz + z); Between(p.Walk);
            if (land.Changed(ox - 1, oz - 1, ox + Row, oz + Row)) for (var z = 0; z < Row; z++) for (var x = 0; x < Row; x++) if (land.Look(ox + x, oz + z, out var rise, out _)) p.Walk[z * Row + x] += rise;
            Wall(p); lock (_spare) { _live.Add(p); _made++; } Volatile.Write(ref r, p); return p;
        }
    }

    /// <summary>The land is asked at every second metre and is even between: a planet's ground costs half a millionth of a second each time, and feet don't feel the difference (a few centimetres).</summary>
    private static void Between(float[] w)
    {
        for (var z = 0; z < Row; z += 2) for (var x = 1; x < Row; x += 2) w[z * Row + x] = (w[z * Row + x - 1] + w[z * Row + x + 1]) * 0.5f;
        for (var z = 1; z < Row; z += 2) for (var x = 0; x < Row; x++) w[z * Row + x] = (w[(z - 1) * Row + x] + w[(z + 1) * Row + x]) * 0.5f;
    }
    /// <summary>One of those heights, to the bit, from what the Earth keeps.</summary>
    private float BaseAt(int ix, int iz) { var e = _f.Land!; float On(int z) => (ix & 1) == 0 ? e.Base(ix - _h, z - _h) : (e.Base(ix - 1 - _h, z - _h) + e.Base(ix + 1 - _h, z - _h)) * 0.5f; return (iz & 1) == 0 ? On(iz) : (On(iz - 1) + On(iz + 1)) * 0.5f; }

    /// <summary>How deep, from what the land says: 0.5 is the water's edge, and it grows by 1 / <see cref="LandKind.WaterReach"/> a metre. Over 15 m from the edge (a lake, the sea) nobody gets through.</summary>
    public static byte Depth(in LandKind k) => k.Water <= 0.5f ? (byte)0 : k.Water >= 0.97f ? (byte)255 : (byte)Math.Clamp((k.Water - 0.5f) * 6 * 254, 1, 254);

    /// <summary>The walls in a page, from what stands. While nobody else reads it.</summary>
    private void Wall(Page p)
    {
        Walls? w = null; float ox = p.X * PageSide - _h, oz = p.Z * PageSide - _h; void Need() { if (w is not null) return; w = p.Walls; if (w is null) lock (_spareWalls) w = _spareWalls.Count > 0 ? _spareWalls.Pop() : new Walls(); Array.Clear(w.Solid); Array.Clear(w.Owner); for (var z = 0; z < PageSide; z++) Array.Copy(p.Walk, z * Row, w.Top, z * PageSide, PageSide); }
        foreach (var (_, owner, block) in _standing)
        {
            var r = Round(block); if (block.X + r < ox || block.X - r > ox + PageSide || block.Z + r < oz || block.Z - r > oz + PageSide) continue; float c = MathF.Cos(block.Yaw), s = MathF.Sin(block.Yaw);
            for (var z = 0; z < PageSide; z++) for (var x = 0; x < PageSide; x++)
            {
                float dx = ox + x - block.X, dz = oz + z - block.Z, u = dx * c - dz * s, v = dx * s + dz * c; if (MathF.Abs(u) > block.HalfWide + 0.35f || MathF.Abs(v) > block.HalfThick + 0.35f) continue; Need(); var i = z << 5 | x; if (!block.Open) { w!.Solid[i] = true; w.Owner[i] = (ushort)(owner + 1); } w!.Top[i] = MathF.Max(w.Top[i], p.Walk[z * Row + x] + block.Height);
            }
        }
        if (p.Wet) for (var k = 0; k < 64; k++) if (p.Water[k] == 255) { Need(); for (var z = 0; z < 4; z++) for (var x = 0; x < 4; x++) w!.Solid[((k >> 3) * 4 + z) << 5 | (k & 7) * 4 + x] = true; }
        if (w is null && p.Walls is { } old) lock (_spareWalls) _spareWalls.Push(old); p.Walls = w;
    }

    private IEnumerable<Page> PagesIn(float x0, float z0, float x1, float z1) { for (var z = Near(z0) >> 5; z <= Near(z1) >> 5; z++) for (var x = Near(x0) >> 5; x <= Near(x1) >> 5; x++) if (_page[z * _across + x] is { } p) yield return p; }

    /// <summary>The Earth has changed round a place: the pages that are there take their heights from it again. One thread.</summary>
    private void ResamplePages(float x, float z, float reach)
    {
        var e = _f.Land!; int x0 = Near(x - reach), x1 = Near(x + reach) + 1, z0 = Near(z - reach), z1 = Near(z + reach) + 1;
        for (var pz = Math.Max(0, z0 - 1 >> 5); pz <= Math.Min(_across - 1, z1 >> 5); pz++) for (var px = Math.Max(0, x0 - 1 >> 5); px <= Math.Min(_across - 1, x1 >> 5); px++)
        {
            if (_page[pz * _across + px] is not { } p) continue; int ox = px * PageSide, oz = pz * PageSide; for (var iz = Math.Max(z0, oz); iz <= Math.Min(z1, oz + PageSide); iz++) for (var ix = Math.Max(x0, ox); ix <= Math.Min(x1, ox + PageSide); ix++) p.Walk[(iz - oz) * Row + ix - ox] = BaseAt(ix, iz) + (e.Look(ix - _h, iz - _h, out var rise, out _) ? rise : 0);
            if (p.Walls is not null) Wall(p);
        }
    }

    // ---- Letting go

    /// <summary>Once a tick, while nobody asks: a part of the pages is gone through, and those long unused go back to the store.</summary>
    public void Tidy(int tick)
    {
        foreach (var k in _dim) if (_seen[k] is { } s && !s.AsSpan().ContainsAnyExcept(0UL)) { _seen[k] = null; _spareSeen.Push(s); } _dim.Clear(); _now = tick >> 6; if (_live.Count == 0) return; for (var n = _live.Count / 256 + 1; n > 0; n--)
        {
            _sweep = _sweep <= 0 ? _live.Count - 1 : Math.Min(_sweep, _live.Count) - 1; if (_sweep < 0) return; var p = _live[_sweep]; if (_now - p.Used < KeepFor) continue;
            _page[p.Z * _across + p.X] = null; _live[_sweep] = _live[^1]; _live.RemoveAt(_live.Count - 1); if (p.Walls is { } w) { _spareWalls.Push(w); p.Walls = null; } _spare.Push(p);
        }
    }

    /// <summary>Makes the pages one lookout will need, so that looking itself is quick. Any thread. Changes nothing but the time.</summary>
    public void Prepare(Vector3 eye, int part, int parts) { var n = 0; for (var z = Near(eye.Z - 204) >> 5; z <= Near(eye.Z + 204) >> 5; z++) for (var x = Near(eye.X - 204) >> 5; x <= Near(eye.X + 204) >> 5; x++) if (n++ % parts == part && Touches(eye, x, z)) PageFor(x << 5, z << 5); }
    private bool Touches(Vector3 eye, int px, int pz) { float x0 = px * PageSide - _h, z0 = pz * PageSide - _h, dx = eye.X - Math.Clamp(eye.X, x0, x0 + PageSide), dz = eye.Z - Math.Clamp(eye.Z, z0, z0 + PageSide); return dx * dx + dz * dz < 204 * 204; }

    /// <summary>v0.3.11 (frame): a look is cut into this many pieces of work, each a share of the directions. Two squads look each tick and one look takes about 1.1 ms: done by one thread it was the
    /// longest piece of the tick's beginning, and all the others waited for it. The pieces only ever set "seen" in a scratch of their own look; whoever is last writes it into the pages. The same answer to the bit.</summary>
    public const int LookParts = 4; private const int Rays = 640, Across = 104;
    private sealed class Gaze { public int K = -1, Left; public Vector3 Eye, Was; public readonly bool[] Sees = new bool[Across * Across]; }
    [Save.Made("of use only within one look")] private Gaze[]? _gaze;
    private Gaze GazeAt(int slot) { if (_gaze is not { Length: 2 }) _gaze = [new Gaze(), new Gaze()]; return _gaze[slot]; }

    /// <summary>A whole look by one thread, in a scratch of that thread: when a war begins or is opened many squads look at once, a thread each (BattleSim.LookPiece).</summary>
    [ThreadStatic, Save.Made("of use only within one look")] private static Gaze? _mine;
    private void LookFar(int k) { var g = _mine ??= new Gaze(); Begin(g, k); for (var part = 0; part < LookParts; part++) Piece(g, part); }

    /// <summary>In a war: lookout k (-1: nobody) looks in this slot (0 or 1) now. One thread, before the pieces (<see cref="LookPart"/>) are handed out; its Lookout is set already.</summary>
    public void BeginLook(int slot, int k) => Begin(GazeAt(slot), k);
    private void Begin(Gaze g, int k)
    {
        g.K = k; if (k < 0) return; if (_lookedFrom is null || _lookedFrom.Length != Lookout.Length) _lookedFrom = new Vector3[Lookout.Length];
        g.Eye = Lookout[k]; g.Was = _lookedFrom[k]; _lookedFrom[k] = g.Eye; Array.Clear(g.Sees); g.Left = LookParts;
    }

    /// <summary>One piece of that look. Any thread; every piece once.</summary>
    public void LookPart(int slot, int part) => Piece(_gaze![slot], part);
    private void Piece(Gaze g, int part)
    {
        if (g.K < 0) return; var eye = g.Eye;
        if (MathF.Abs(eye.X) <= Half)
        {
            // Outwards in 640 directions, keeping the steepest line so far: what a body 0.9 m high shows above it is seen. A tenth of the work of one line to every square.
            var own = _ownEye is { } oe && (uint)g.K < (uint)oe.Length ? oe[g.K] : 0; const int side = Across; var sees = g.Sees; int c0 = CellOf(eye.X) - side / 2, d0 = CellOf(eye.Z) - side / 2; for (int a = part * Rays / LookParts, last = (part + 1) * Rays / LookParts; a < last; a++)
            {
                float dx = Ray[a].X, dz = Ray[a].Y, most = -1e9f; Page? p = null; var at = -1; for (var r = 1.2f; r < 200; r += 1.5f)
                {
                    float fx = eye.X + dx * r, fz = eye.Z + dz * r; if (MathF.Abs(fx) >= Half - 1 || MathF.Abs(fz) >= Half - 1) break; int ix = Near(fx), iz = Near(fz), q = (iz >> 5) * _across + (ix >> 5); if (q != at) { at = q; p = PageFor(ix, iz); } var h = p!.Walk[(iz & 31) * Row + (ix & 31)];
                    if (h + 0.9f >= eye.Y + most * r) sees[((iz >> 2) - d0) * side + (ix >> 2) - c0] = true; var s = ((p.Walls is { } w && (own == 0 || w.Owner[(iz & 31) << 5 | ix & 31] != own) ? w.Top[(iz & 31) << 5 | ix & 31] : h) - eye.Y) / r; if (s > most) most = s; /* v0.3.4 (v034-garrison, review 1): never its own building's walls (Footing.EyeIn) */
                }
            }
        }
        if (Interlocked.Decrement(ref g.Left) == 0) Looked(g);
    }

    /// <summary>All pieces are done: what it no longer sees goes out of the pages, what it sees goes in.</summary>
    private void Looked(Gaze g)
    {
        var k = g.K; var bit = 1UL << (k & 63); var off = k & 64; /* the first 64 squads are in the first half of a page, the others in the second */ var eye = g.Eye; var was = g.Was; var sees = g.Sees; const int side = Across; int c0 = CellOf(eye.X) - side / 2, d0 = CellOf(eye.Z) - side / 2;
        if (was != eye && was != default && MathF.Abs(was.X) <= Half) for (var z = Near(was.Z - 204) >> 5; z <= Near(was.Z + 204) >> 5; z++) for (var x = Near(was.X - 204) >> 5; x <= Near(was.X + 204) >> 5; x++) if (Volatile.Read(ref _seen[z * _across + x]) is { } p && Touches(was, x, z) && !(MathF.Abs(eye.X) <= Half && Touches(eye, x, z))) { var dim = false; for (var i = 0; i < 64; i++) if ((p[off | i] & bit) != 0) { Interlocked.And(ref p[off | i], ~bit); dim = true; } if (dim) lock (_dim) _dim.Add(z * _across + x); }
        if (MathF.Abs(eye.X) > Half) return;
        for (var z = Near(eye.Z - 204) >> 5; z <= Near(eye.Z + 204) >> 5; z++) for (var x = Near(eye.X - 204) >> 5; x <= Near(eye.X + 204) >> 5; x++)
        {
            if (!Touches(eye, x, z)) continue; var p = Volatile.Read(ref _seen[z * _across + x]); var dim = false; for (var i = 0; i < 64; i++)
            {
                int sx = x * 8 + (i & 7) - c0, sz = z * 8 + (i >> 3) - d0; var see = (uint)sx < side && (uint)sz < side && sees[sz * side + sx]; var had = p is not null && (p[off | i] & bit) != 0; if (see && !had) { p ??= SeenPage(z * _across + x); Interlocked.Or(ref p[off | i], bit); } else if (!see && had) { Interlocked.And(ref p![off | i], ~bit); dim = true; }
            }
            if (dim) lock (_dim) _dim.Add(z * _across + x);
        }
    }
    private static readonly Vector2[] Ray = Enumerable.Range(0, 640).Select(a => new Vector2((float)Math.Cos(a * Math.Tau / 640), (float)Math.Sin(a * Math.Tau / 640))).ToArray();

    private ulong[] SeenPage(int at) { lock (_spareSeen) { if (_seen[at] is { } there) return there; var s = _spareSeen.Count > 0 ? _spareSeen.Pop() : new ulong[128]; Volatile.Write(ref _seen[at], s); return s; } }

    /// <summary>After loading: pages and corners made for the war as it began are let go, and come again from the Earth and from what stands now.</summary>
    void Save.ILoaded.Loaded() { if (!_war) return; foreach (var p in _live) { _page[p.Z * _across + p.X] = null; if (p.Walls is { } w) { _spareWalls.Push(w); p.Walls = null; } _spare.Push(p); } _live.Clear(); Array.Clear(_sets); }
}
