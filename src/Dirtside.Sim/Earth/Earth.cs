using System.Numerics;
using System.Runtime.CompilerServices;
using Dirtside.Sim.Save;

namespace Dirtside.Sim;

/// <summary>A game that keeps its own ground. The picture then draws this very object, instead of rebuilding one from the happenings.</summary>
public interface IEarthed { Earth Earth { get; } }

/// <summary>Where the ground changed, in metres.</summary>
public readonly record struct EarthChange(double X0, double Z0, double X1, double Z1, bool Height, bool Trench);

/// <summary>
/// Every change of the ground by its number, oldest first, with bounded memory: the latest <see cref="Kept"/> one by one, all before them as one
/// entry for each 16 m square (the rest of the old numbers are empty). A reader remembers how many it has seen; one that starts from 0 misses
/// nothing, and one that has started must not fall more than <see cref="Kept"/> behind.
/// </summary>
public sealed class EarthChanges : IReadOnlyList<EarthChange>
{
    public const int Kept = 16384;
    private readonly EarthChange[] _ring = new EarthChange[Kept]; private EarthChange[] _old = new EarthChange[2048]; private int _oldN; private readonly Dictionary<long, int> _oldAt = new(4096);
    public int Count { get; private set; }
    public EarthChange this[int i] => (uint)i >= (uint)Count ? throw new ArgumentOutOfRangeException(nameof(i)) : i >= Count - Kept ? _ring[i % Kept] : i < _oldN ? _old[i] : new EarthChange(1e9, 1e9, 1e9, 1e9, false, false);

    internal void Add(in EarthChange c)
    {
        if (Count >= Kept) // the oldest one by one becomes part of its squares
        {
            ref var o = ref _ring[Count % Kept];
            for (var z = (int)Math.Floor(o.Z0 / 16); z <= (int)Math.Floor((o.Z1 - 0.01) / 16); z++) for (var x = (int)Math.Floor(o.X0 / 16); x <= (int)Math.Floor((o.X1 - 0.01) / 16); x++)
            {
                var key = (long)x << 32 | (uint)z; if (_oldAt.TryGetValue(key, out var at)) { ref var w = ref _old[at]; if (o.Height && !w.Height || o.Trench && !w.Trench) w = w with { Height = w.Height | o.Height, Trench = w.Trench | o.Trench }; continue; }
                if (_oldN == _old.Length) Array.Resize(ref _old, _oldN * 2); _oldAt[key] = _oldN; _old[_oldN++] = new EarthChange(x * 16.0, z * 16.0, x * 16.0 + 16, z * 16.0 + 16, o.Height, o.Trench);
            }
        }
        _ring[Count % Kept] = c; Count++;
    }
    public IEnumerator<EarthChange> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>One dug piece of trench, for the timber on its walls.</summary>
public readonly record struct TrenchPiece(double X0, double Z0, double X1, double Z1);

/// <summary>
/// The ground as it is now: untouched <see cref="ILand"/> plus everything done to it, kept for ever.
/// Changes live in pages of 64 x 64 cells of 0.25 m, made where something happened, with coarser copies for the far view.
/// A cell holds how much the ground rose or sank, its distance to the nearest trench line (so trench edges stay ruler sharp
/// at any angle), and what was done to the soil. The cost of a change depends only on its size, never on how many there were.
/// </summary>
public sealed class Earth : ILoaded
{
    public const float Cell = 0.25f;
    public const int PageCells = 64, Levels = 12;
    public const double PageMetres = 16;
    /// <summary>A trench: flat floor to FloorHalf from its line, straight wall up to the lip at TopHalf, this far below the untouched ground.</summary>
    public const float FloorHalf = 0.62f, TopHalf = 0.86f, TrenchDepth = 1.7f, NoTrench = 4f;

    /// <summary>Shape: two half floats, rise in metres and distance to a trench line. Soil: bytes, bare earth, pressed flat, burnt, chalk.</summary>
    public sealed class Page : SlowPage
    {
        public readonly uint[] Shape = new uint[PageCells * PageCells], Soil = new uint[PageCells * PageCells];
        public bool Trench;
        /// <summary>Cells trodden since <see cref="Changes"/> was last read, as a rectangle; empty when X1 is below X0.</summary>
        internal int X, Z, X0, Z0, X1 = -1, Z1 = -1;
        /// <summary>Feet: nothing but feet has ever been here. Fresh: somebody trod here since it was last looked at.</summary>
        internal bool Feet, Fresh;
        /// <summary>When feet (or fading wear) last came here, by <see cref="Now"/>.</summary>
        internal int Trod;
        public Page() => Array.Fill(Shape, Untouched);
        internal void Clear() { Touch(); Array.Fill(Shape, Untouched); Array.Clear(Soil); Trench = Feet = Fresh = false; X1 = -1; }
    }

    public static readonly uint Untouched = PackShape(0, NoTrench);
    public static uint PackShape(float rise, float trench) => BitConverter.HalfToUInt16Bits((Half)rise) | (uint)BitConverter.HalfToUInt16Bits((Half)trench) << 16;
    public static float Rise(uint s) => (float)BitConverter.UInt16BitsToHalf((ushort)s);
    public static float Trench(uint s) => (float)BitConverter.UInt16BitsToHalf((ushort)(s >> 16));

    private readonly Dictionary<long, Page>[] _pages = Enumerable.Range(0, Levels).Select(_ => new Dictionary<long, Page>()).ToArray();
    private readonly float[]?[]?[] _base;
    private readonly int _blocks; private readonly int[] _baseUsed; private int _baseN, _baseClock; private readonly Queue<Page> _feet = new(1024);
    private readonly EarthChanges _changes = new(); private readonly List<Page> _trodden = new(1024); private readonly Stack<Page> _spare = new();
    private readonly List<TrenchPiece> _trenches = [];
    /// <summary>Build 4 (the ground track fills it): the floor map, the lowest untouched dry ground near each overview square, so no crater goes deeper than
    /// ground.maxDepth below it (P-terrain.md section A). Null until made; it comes from the seed, so it isn't saved.</summary>
    [Made("made from the seed")] private float[]? _low = null;
    /// <summary>The floor map has been made (the ground track).</summary>
    public bool HasLow => _low is not null;

    /// <summary>Called before a war is saved: the ground track drains its deferred slump ring here, so a save never holds half a slump. Empty until then.</summary>
    public void BeforeSave() { }

    public ILand Land { get; }
    /// <summary>Every change so far; see <see cref="EarthChanges"/>. Footprints are gathered by 16 m square until somebody asks, so don't ask while the game steps.</summary>
    public EarthChanges Changes
    {
        get
        {
            foreach (var p in _trodden) { if (p.X1 < 0) continue; _changes.Add(new EarthChange(p.X * PageMetres + p.X0 * Cell, p.Z * PageMetres + p.Z0 * Cell, p.X * PageMetres + (p.X1 + 1) * Cell, p.Z * PageMetres + (p.Z1 + 1) * Cell, false, false)); p.X1 = -1; }
            _trodden.Clear(); return _changes;
        }
    }
    public IReadOnlyList<TrenchPiece> Trenches => _trenches;
    public int PageCount => _pages[0].Count;

    public Earth(ILand land)
    {
        Land = land; _blocks = (int)Math.Ceiling(land.HalfSize * 2 / (PageMetres * 64)) + 2; _base = new float[]?[]?[_blocks * _blocks]; _baseUsed = new int[_blocks * _blocks];
    }

    // ------------------------------------------------------------------------------------------------ asking

    private static long Key(int x, int z) => (long)x << 32 | (uint)z;
    public Page? PageAt(int level, int x, int z) => _pages[level].GetValueOrDefault(Key(x, z));

    /// <summary>The land before anything was done to it, from a kept 1 m lattice (within a centimetre of <see cref="ILand.Height"/>, and much cheaper).</summary>
    public float Base(double x, double z)
    {
        var px = (int)Math.Floor(x / PageMetres); var pz = (int)Math.Floor(z / PageMetres); var ox = px + _blocks * 32; var oz = pz + _blocks * 32;
        if ((uint)ox >= (uint)(_blocks * 64) || (uint)oz >= (uint)(_blocks * 64)) return Land.Height(x, z);
        var at0 = (oz >> 6) * _blocks + (ox >> 6); var block = _base[at0] ??= new float[]?[4096]; if (_baseUsed[at0] != _baseClock) _baseUsed[at0] = _baseClock; var slot = (oz & 63) * 64 + (ox & 63); var page = block[slot];
        if (page is null)
        {
            page = new float[17 * 17];
            for (var j = 0; j < 17; j++) for (var i = 0; i < 17; i++) page[j * 17 + i] = Land.Height(px * PageMetres + i, pz * PageMetres + j);
            block[slot] = page; Interlocked.Increment(ref _baseN);
        }
        var fx = (float)(x - px * PageMetres); var fz = (float)(z - pz * PageMetres); var ix = Math.Min((int)fx, 15); var iz = Math.Min((int)fz, 15); fx -= ix; fz -= iz; var at = iz * 17 + ix;
        var a = page[at] + (page[at + 1] - page[at]) * fx; var b = page[at + 17] + (page[at + 18] - page[at + 17]) * fx; return a + (b - a) * fz;
    }

    /// <summary>Height of the ground now, down into craters and trenches.</summary>
    public float Height(double x, double z)
    {
        var h = Base(x, z); if (!Look(x, z, out var rise, out var trench)) return h;
        var top = h + rise; return trench >= TopHalf ? top : TrenchHeight(h, top, trench);
    }

    /// <summary>As <see cref="Height"/>, but with every trench roofed over at its lip (what the drawn ground follows, and a camera stays above).</summary>
    public float Roofed(double x, double z) => Base(x, z) + (Look(x, z, out var rise, out _) ? rise : 0);

    /// <summary>The cut: the floor stays level with the untouched land whatever falls on the edges, and a deep crater swallows it.</summary>
    public static float TrenchHeight(float baseHeight, float top, float distance)
    {
        var floor = Math.Min(top, baseHeight - TrenchDepth); return floor + (top - floor) * Math.Clamp((distance - FloorHalf) / (TopHalf - FloorHalf), 0, 1);
    }

    /// <summary>Change at a point: false where nothing was ever done.</summary>
    public bool Look(double x, double z, out float rise, out float trench)
    {
        rise = 0; trench = NoTrench; if (_pages[0].Count == 0) return false;
        var gx = x / Cell - 0.5; var gz = z / Cell - 0.5; var ix = (int)Math.Floor(gx); var iz = (int)Math.Floor(gz); float fx = (float)(gx - ix), fz = (float)(gz - iz);
        var a = ShapeAt(ix, iz); var b = ShapeAt(ix + 1, iz); var c = ShapeAt(ix, iz + 1); var d = ShapeAt(ix + 1, iz + 1);
        if (a == Untouched && b == Untouched && c == Untouched && d == Untouched) return false;
        rise = Mix(Rise(a), Rise(b), Rise(c), Rise(d), fx, fz); trench = Mix(Trench(a), Trench(b), Trench(c), Trench(d), fx, fz); return true;
        static float Mix(float a, float b, float c, float d, float u, float v) { var p = a + (b - a) * u; var q = c + (d - c) * u; return p + (q - p) * v; }
    }

    /// <summary>Whether anything was ever done in this rectangle.</summary>
    public bool Changed(double x0, double z0, double x1, double z1)
    {
        for (var z = (int)Math.Floor(z0 / PageMetres); z <= (int)Math.Floor(z1 / PageMetres); z++) for (var x = (int)Math.Floor(x0 / PageMetres); x <= (int)Math.Floor(x1 / PageMetres); x++) if (_pages[0].ContainsKey(Key(x, z))) return true; return false;
    }

    /// <summary>What was done to the soil here: X bare earth, Y pressed flat, Z burnt, W chalk, each 0..1.</summary>
    public Vector4 Soil(double x, double z)
    {
        var ix = (int)Math.Floor(x / Cell); var iz = (int)Math.Floor(z / Cell); var p = PageAt(0, ix >> 6, iz >> 6); if (p is null) return default;
        var s = p.Soil[(iz & 63) * 64 + (ix & 63)]; return new Vector4(s & 255, s >> 8 & 255, s >> 16 & 255, s >> 24) / 255f;
    }

    private uint ShapeAt(int ix, int iz) => _pages[0].TryGetValue(Key(ix >> 6, iz >> 6), out var p) ? p.Shape[(iz & 63) * 64 + (ix & 63)] : Untouched;

    // ------------------------------------------------------------------------------------------------ changing

    /// <summary>Does what a <see cref="HappeningKind.Ground"/> says (see <see cref="GroundShape"/> for what its numbers mean).</summary>
    public void Apply(in Happening h)
    {
        if (h.Kind != HappeningKind.Ground) return;
        switch ((GroundShape)h.What)
        {
            case GroundShape.Crater: Crater(h.X, h.Z, h.Size); break;
            case GroundShape.Trench: Dig(h.X, h.Z, h.X + h.From.X, h.Z + h.From.Z); break;
            case GroundShape.Fill: Fill(h.X, h.Z, h.Size); break;
            case GroundShape.Mound: Mound(h.X, h.Z, h.Size, h.From.Y > 0 ? h.From.Y : h.Size * 0.5f); break;
            case GroundShape.Scorch: Scorch(h.X, h.Z, h.Size); break;
            case GroundShape.Rut: Rut(h.X, h.Z, h.X + h.From.X, h.Z + h.From.Z, h.Size); break;
            case GroundShape.Wear: Wear(h.X, h.Z, h.Size, h.From.Y); break;
        }
    }

    /// <summary>A shell hole: steep bowl with a sharp lip, a heaped rim, clods and rays of thrown earth, grass pressed outwards.</summary>
    /// <param name="age">0 fresh .. 1 weeks old: half filled, the lip washed round, no soot, grass coming back.</param>
    public void Crater(double x, double z, float radius, float age = 0)
    {
        Land.Sample(x, z, out var kind); if (kind.Water > 0.5f || radius <= 0) return;
        var deep = 0.46f * MathF.Pow(radius, 0.92f) * (1 - 0.48f * age); Look(x, z, out var was, out _);
        deep *= Math.Clamp(1 + was / (1.7f * deep), 0.12f, 1); var heap = deep * 0.42f; var reach = radius * 3.2f;
        var seed = (int)(Dice.Mix((ulong)BitConverter.DoubleToInt64Bits(x) ^ (ulong)BitConverter.DoubleToInt64Bits(z) * 31) & 255);
        Each(x, z, reach, reach, false, true, new Cratered(reach, radius, deep, heap, seed, age));
    }

    /// <summary>Digs trench along a straight piece. Pieces join wherever they touch, so any line, bend or crossing can be dug.</summary>
    public void Dig(double x0, double z0, double x1, double z1)
    {
        _trenches.Add(new TrenchPiece(x0, z0, x1, z1)); var half = new Vector2((float)(x1 - x0) / 2, (float)(z1 - z0) / 2); var len2 = Math.Max(1e-6f, half.LengthSquared());
        Each((x0 + x1) / 2, (z0 + z1) / 2, Math.Abs(half.X) + NoTrench, Math.Abs(half.Y) + NoTrench, true, true, new Dug(half, len2));
    }

    private static float Parapet(float d, float slow, float fine)
    {
        if (d >= 3.1f) return 0; var up = Ramp(TopHalf - 0.1f, 1.45f, d) * 0.9f + 0.1f; var down = 1 - Ramp(1.6f, 3.1f, d);
        return 0.46f * up * down * (1 + 0.5f * slow) + (d > TopHalf + 0.1f ? fine * 0.09f * down : 0);
    }

    /// <summary>Puts the earth back: holes level out, trenches close.</summary>
    public void Fill(double x, double z, float radius) => Each(x, z, radius + 2, radius + 2, true, true, new Filled(radius));

    /// <summary>A heap of dug earth.</summary>
    public void Mound(double x, double z, float radius, float height) => Each(x, z, radius * 1.5f, radius * 1.5f, false, true, new Mounded(radius, height));

    public void Scorch(double x, double z, float radius) => Each(x, z, radius * 1.8f, radius * 1.8f, false, false, new Burnt(radius));

    /// <summary>One wheel or track along a straight piece, <paramref name="half"/> metres to each side. Passing again presses deeper, up to a point.</summary>
    public void Rut(double x0, double z0, double x1, double z1, float half)
    {
        half = Math.Max(half, 0.12f); var h = new Vector2((float)(x1 - x0) / 2, (float)(z1 - z0) / 2); var len2 = Math.Max(1e-6f, h.LengthSquared()); var reach = half + 0.5f;
        Each((x0 + x1) / 2, (z0 + z1) / 2, Math.Abs(h.X) + reach, Math.Abs(h.Y) + reach, false, true, new Rutted(h, len2, half, reach));
    }

    /// <summary>Ground worn by long use (a yard, the edge of a trench, a much-shelled field): bare earth with ragged islands of grass left in it. No height.</summary>
    public void Wear(double x, double z, float radius, float amount) => Each(x, z, radius * 1.35f, radius * 1.35f, false, false, new Worn(radius, amount));
    /// <summary>The same, but the mark may fade: where nothing else was done, its page is grass again when pages run short (<see cref="MostTrodden"/>), the oldest first, like footprints. For roads and yards in a war of tens of hours.</summary>
    public void Wear(double x, double z, float radius, float amount, bool fades) => Each(x, z, radius * 1.35f, radius * 1.35f, false, false, new Worn(radius, amount), fades);

    /// <summary>Feet: grass is pressed flat and slowly worn away. No height, and no entry of its own in <see cref="Changes"/>, so it is cheap enough for thousands of bodies.</summary>
    public void Trample(double x, double z, float radius, float amount)
    {
        int x0 = (int)Math.Floor((x - radius) / Cell), x1 = (int)Math.Floor((x + radius) / Cell), z0 = (int)Math.Floor((z - radius) / Cell), z1 = (int)Math.Floor((z + radius) / Cell); var r2 = 1 / (radius * radius);
        for (var pz = z0 >> 6; pz <= z1 >> 6; pz++) for (var px = x0 >> 6; px <= x1 >> 6; px++)
        {
            var page = PageAt(0, px, pz); if (page is null) { if (PageCount >= MostTrodden && (Now < _fullUntil || !Overgrow())) continue; page = Make(0, px, pz); page.Feet = true; _feet.Enqueue(page); } page.Touch(); page.Fresh = true; page.Trod = Now; int ax = Math.Max(x0, px << 6) & 63, bx = Math.Min(x1, (px << 6) + 63) & 63, az = Math.Max(z0, pz << 6) & 63, bz = Math.Min(z1, (pz << 6) + 63) & 63;
            for (var iz = az; iz <= bz; iz++)
            {
                var dz = (float)(((pz << 6) + iz + 0.5) * Cell - z);
                for (var ix = ax; ix <= bx; ix++)
                {
                    var dx = (float)(((px << 6) + ix + 0.5) * Cell - x); var s = (dx * dx + dz * dz) * r2; if (s > 1) continue; ref var soil = ref page.Soil[iz << 6 | ix];
                    float flat = (soil >> 8 & 255) / 255f, earth = (soil & 255) / 255f, add = amount * (1 - s); soil = Most(soil, Math.Min(0.8f, earth + add * 0.12f * flat * (0.6f + Fine((px << 6) + ix, (pz << 6) + iz))), Math.Min(1, flat + add), 0, 0);
                }
            }
            if (page.X1 < 0) { _trodden.Add(page); (page.X0, page.Z0, page.X1, page.Z1) = (ax, az, bx, bz); } else (page.X0, page.Z0, page.X1, page.Z1) = (Math.Min(page.X0, ax), Math.Min(page.Z0, az), Math.Max(page.X1, bx), Math.Max(page.Z1, bz));
        }
        Coarser(x0, z0, x1, z1, false, FeetLevels);
    }

    // ------------------------------------------------------------------------------------------------ the pages

    /// <summary>What is done to one cell. A struct, so nothing is allocated for it.</summary>
    private interface ITouch { void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz); }
    private readonly struct Cratered(float reach, float radius, float deep, float heap, int seed, float age) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            var far = MathF.Sqrt(dx * dx + dz * dz); if (far > reach) return;
            float slow = Slow(ix, iz, seed), fine = Fine(ix, iz), ray = Slow(ix, iz, seed + 7), s = far / (radius * (1 + 0.30f * slow + 0.07f * fine)), rise = 0;
            if (s < 1) { var s3 = s * s * s; rise = -deep * (1 - (s3 + (s * s - s3) * age)) + heap * s3 * s3 + fine * 0.06f * radius * (0.3f + s); }
            else if (s < 2.6f) { var e = MathF.Exp(-(s - 1) * 3.1f); rise = heap * e * (0.85f + 0.9f * slow + 0.5f * fine) + MathF.Max(0, fine - 0.25f) * 0.22f * radius * e; }
            var earth = 1 - Ramp(1.25f + 0.8f * ray, 2.0f + 2.0f * ray + 0.7f * fine, s); if (s < 3.1f && fine + 0.35f * ray > 0.17f + 0.07f * s) earth = Math.Max(earth, 0.95f);
            var burnt = (1 - Ramp(0.35f, 1.5f + 0.8f * slow, s)) * 0.8f; var flat = 1 - Ramp(1.6f, 3.2f, s);
            var chalk = deep > 0.7f ? Ramp(0.15f, 0.45f, slow + fine * 0.4f) * (1 - Ramp(0.8f, 2.1f, s)) * Math.Min(1, deep - 0.4f) : 0;
            if (age > 0) { burnt *= 1 - age; earth *= 1 - age * Math.Clamp(0.45f + 1.1f * slow + 0.5f * (s - 1), 0, 1); }
            if (rise != 0) shape = Raise(shape, rise);
            soil = Most(soil, earth, flat, burnt, chalk);
        }
    }

    private readonly struct Dug(Vector2 half, float len2) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            var p = new Vector2(dx, dz); var d = Vector2.Distance(p, half * Math.Clamp(Vector2.Dot(p, half) / len2, -1, 1)); var old = Trench(shape); if (d >= old) return;
            float slow = Slow(ix, iz, 3), fine = Fine(ix, iz);
            // The parapet depends only on the distance to all trench lines together, so pieces that join don't heap twice.
            shape = PackShape(Rise(shape) + Parapet(d, slow, fine) - Parapet(old, slow, fine), d);
            soil = Most(soil, 1 - Ramp(2.2f, 3.2f, d + fine * 0.9f + slow * 0.6f), 1 - Ramp(2.6f, 3.9f, d), 0, Ramp(0.0f, 0.4f, slow + fine * 0.5f) * (1 - Ramp(1.9f, 3.0f, d)) * 0.8f);
        }
    }

    private readonly struct Filled(float radius) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            var far = MathF.Sqrt(dx * dx + dz * dz); var keep = Ramp(radius * 0.75f, radius + 1.2f, far); var old = Trench(shape); var trench = old;
            if (trench < NoTrench) trench = Math.Min(NoTrench, Math.Max(trench, radius - far + TopHalf));
            if (keep >= 1 && trench == old) return;
            shape = PackShape(Rise(shape) * keep + (1 - keep) * (0.08f + Fine(ix, iz) * 0.07f), trench); soil = Most(soil, 1 - keep, 1 - keep, 0, 0);
        }
    }

    private readonly struct Mounded(float radius, float height) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            float slow = Slow(ix, iz, 5), fine = Fine(ix, iz), s = MathF.Sqrt(dx * dx + dz * dz) / (radius * (1 + 0.18f * slow)); if (s > 1.35f) return;
            if (s < 1) shape = Raise(shape, height * (1 - s) * (1 + 0.35f * s) + fine * 0.05f * Math.Min(1, height) * Math.Min(1, 3 - 3 * s));
            soil = Most(soil, 1 - Ramp(0.95f, 1.3f, s + fine * 0.15f), 1 - Ramp(1, 1.35f, s), 0, Ramp(0.1f, 0.5f, slow) * 0.6f * (1 - Ramp(0.8f, 1, s)));
        }
    }

    private readonly struct Burnt(float radius) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            var s = MathF.Sqrt(dx * dx + dz * dz) / radius + 0.75f * Slow(ix, iz, 9) + 0.35f * Fine(ix, iz); if (s > 1.2f) return;
            soil = Most(soil, 0.25f * (1 - Ramp(0.2f, 0.7f, s)), 0.7f * (1 - Ramp(0.5f, 1, s)), 0.95f - 0.95f * Ramp(0.25f, 1.15f, s), 0);
        }
    }

    private readonly struct Rutted(Vector2 h, float len2, float half, float reach) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            var p = new Vector2(dx, dz); var d = Vector2.Distance(p, h * Math.Clamp(Vector2.Dot(p, h) / len2, -1, 1)); if (d > reach) return;
            var fresh = 1 - (soil >> 8 & 255) / 255f; var inside = 1 - Ramp(half * 0.8f, half + 0.12f, d); var edge = Ramp(half, half + 0.2f, d) * (1 - Ramp(half + 0.2f, reach, d));
            shape = Raise(shape, (-0.16f * inside + 0.05f * edge) * (0.15f + 0.85f * fresh) * (Rise(shape) < -0.5f ? 0.2f : 1));
            soil = Most(soil, inside * (0.95f + 0.3f * Fine(ix, iz)), Math.Max(inside, 0.4f * (1 - Ramp(half, reach, d))), 0, 0);
        }
    }

    private readonly struct Worn(float radius, float amount) : ITouch
    {
        public void At(ref uint shape, ref uint soil, float dx, float dz, int ix, int iz)
        {
            var s = MathF.Sqrt(dx * dx + dz * dz) / radius + 0.7f * Slow(ix >> 2, iz >> 2, 13) + 0.45f * Slow(ix, iz, 17); var t = amount * (1 - Ramp(0.45f, 1.15f, s)); if (t <= 0.01f) return;
            var bare = Math.Clamp(t * 1.25f + 0.9f * Slow(ix, iz, 21) + 0.45f * Fine(ix, iz) - 0.12f, 0, 1) * Math.Min(1, t * 3); soil = Most(soil, bare, Math.Min(1, t * 1.3f), 0, 0);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)] private void Each<T>(double x, double z, float reachX, float reachZ, bool trench, bool height, T touch, bool fades = false) where T : struct, ITouch
    {
        int x0 = (int)Math.Floor((x - reachX) / Cell), x1 = (int)Math.Floor((x + reachX) / Cell), z0 = (int)Math.Floor((z - reachZ) / Cell), z1 = (int)Math.Floor((z + reachZ) / Cell);
        for (var pz = z0 >> 6; pz <= z1 >> 6; pz++) for (var px = x0 >> 6; px <= x1 >> 6; px++)
        {
            Page page; if (!fades) { page = Make(0, px, pz); page.Trench |= trench; page.Feet = false; }
            else if (PageAt(0, px, pz) is { } there) { page = Make(0, px, pz); page.Fresh |= page.Feet; page.Trod = Now; }
            else { if (PageCount >= MostTrodden && (Now < _fullUntil || !Overgrow())) continue; page = Make(0, px, pz); page.Feet = page.Fresh = true; page.Trod = Now; _feet.Enqueue(page); }
            int ax = Math.Max(x0, px << 6), bx = Math.Min(x1, (px << 6) + 63), az = Math.Max(z0, pz << 6), bz = Math.Min(z1, (pz << 6) + 63);
            for (var iz = az; iz <= bz; iz++)
            {
                var row = (iz & 63) << 6; var dz = (float)((iz + 0.5) * Cell - z);
                for (var ix = ax; ix <= bx; ix++) touch.At(ref page.Shape[row + (ix & 63)], ref page.Soil[row + (ix & 63)], (float)((ix + 0.5) * Cell - x), dz, ix, iz);
            }
        }
        Coarser(x0, z0, x1, z1, trench); _changes.Add(new EarthChange(x0 * Cell, z0 * Cell, (x1 + 1) * Cell, (z1 + 1) * Cell, height, trench));
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)] private void Coarser(int x0, int z0, int x1, int z1, bool trench, int levels = Levels)
    {
        // Coarser copies: each cell is the mean of the four below it. One page below at a time, so it is looked up once.
        int cx0 = x0, cx1 = x1, cz0 = z0, cz1 = z1;
        for (var level = 1; level < levels; level++)
        {
            cx0 >>= 1; cx1 >>= 1; cz0 >>= 1; cz1 >>= 1;
            for (var qz = cz0 >> 5; qz <= cz1 >> 5; qz++) for (var qx = cx0 >> 5; qx <= cx1 >> 5; qx++)
            {
                if (PageAt(level - 1, qx, qz) is not { } from) continue;
                var page = Make(level, qx >> 1, qz >> 1); page.Trench |= trench; var s = from.Shape;
                int ax = Math.Max(cx0, qx << 5), bx = Math.Min(cx1, (qx << 5) + 31), az = Math.Max(cz0, qz << 5), bz = Math.Min(cz1, (qz << 5) + 31);
                for (var iz = az; iz <= bz; iz++) for (var ix = ax; ix <= bx; ix++)
                {
                    var i = (iz * 2 & 63) * 64 + (ix * 2 & 63); var o = (iz & 63) * 64 + (ix & 63);
                    page.Shape[o] = PackShape((Rise(s[i]) + Rise(s[i + 1]) + Rise(s[i + 64]) + Rise(s[i + 65])) / 4, (Trench(s[i]) + Trench(s[i + 1]) + Trench(s[i + 64]) + Trench(s[i + 65])) / 4);
                    page.Soil[o] = Mean(from.Soil[i], from.Soil[i + 1], from.Soil[i + 64], from.Soil[i + 65]);
                }
            }
        }
    }

    /// <summary>The page, for changing.</summary>
    private Page Make(int level, int x, int z)
    {
        if (!_pages[level].TryGetValue(Key(x, z), out var page)) { page = _spare.Count > 0 ? _spare.Pop() : new Page(); page.X = x; page.Z = z; _pages[level][Key(x, z)] = page; }
        page.Touch(); return page;
    }

    /// <summary>After loading: whoever draws the ground reads <see cref="Changes"/> from the beginning and finds every page once.</summary>
    void ILoaded.Loaded() { _trodden.Clear(); foreach (var p in _pages[0].Values) { p.X1 = -1; _changes.Add(new EarthChange(p.X * PageMetres, p.Z * PageMetres, (p.X + 1) * PageMetres, (p.Z + 1) * PageMetres, true, p.Trench)); } }

    /// <summary>How many of the coarser copies feet are worth: a path is nothing in a picture of a whole country.</summary>
    private const int FeetLevels = 6;

    /// <summary>A page that only feet (or fading wear) made, and that nobody has walked on for <see cref="FeetLast"/>, is grass again. False: there is none; then no new footprints are made for a while.</summary>
    private bool Overgrow()
    {
        for (var n = _feet.Count; n > 0; n--) { var p = _feet.Dequeue(); if (!p.Feet) continue; if (Now - p.Trod < FeetLast) { _feet.Enqueue(p); continue; } Forget(p); return true; }
        _fullUntil = Now + 200; return false; // everything is still walked on: no new footprints for ten seconds, rather than forgetting what is in use
    }

    private void Forget(Page gone)
    {
        int x = gone.X, z = gone.Z; _changes.Add(new EarthChange(x * PageMetres, z * PageMetres, (x + 1) * PageMetres, (z + 1) * PageMetres, false, false)); _pages[0].Remove(Key(x, z)); gone.Clear(); _spare.Push(gone); var missing = true;
        for (var level = 1; level < FeetLevels; level++, x >>= 1, z >>= 1)
        {
            if (PageAt(level, x >> 1, z >> 1) is not { } up) return; if (!missing) { Coarser(level, x, z); continue; } up.Touch(); var row = ((z & 1) * 32) * 64 + (x & 1) * 32; for (var i = 0; i < 32; i++) { Array.Fill(up.Shape, Untouched, row + i * 64, 32); Array.Clear(up.Soil, row + i * 64, 32); }
            int bx = x & ~1, bz = z & ~1; missing = PageAt(level - 1, bx, bz) is null && PageAt(level - 1, bx + 1, bz) is null && PageAt(level - 1, bx, bz + 1) is null && PageAt(level - 1, bx + 1, bz + 1) is null; if (!missing) continue; _pages[level].Remove(Key(x >> 1, z >> 1)); up.Clear(); _spare.Push(up);
        }
    }

    /// <summary>A quarter of a coarser page taken again from the whole page below it.</summary>
    private void Coarser(int level, int x, int z)
    {
        if (PageAt(level - 1, x, z) is not { } from || PageAt(level, x >> 1, z >> 1) is not { } to) return; to.Touch(); for (var iz = 0; iz < 32; iz++) for (var ix = 0; ix < 32; ix++) { var i = iz * 128 + ix * 2; to.Soil[((z & 1) * 32 + iz) * 64 + (x & 1) * 32 + ix] = Mean(from.Soil[i], from.Soil[i + 1], from.Soil[i + 64], from.Soil[i + 65]); }
    }

    /// <summary>Now and then, while nobody else asks for heights: kept heights of land nobody has asked about for long are let go. They come again from the land.</summary>
    public void Tidy(int most = 60000)
    {
        _baseClock++; for (var n = 0; n < 64 && _baseN > most; n++) { var old = -1; for (var i = 0; i < _base.Length; i++) if (_base[i] is not null && (old < 0 || _baseUsed[i] < _baseUsed[old])) old = i; if (old < 0 || _baseUsed[old] >= _baseClock - 1) return; foreach (var p in _base[old]!) if (p is not null) _baseN--; _base[old] = null; }
    }

    /// <summary>The most pages while feet make new ones (32 KB each): then what feet left longest ago is overgrown again. What shells and spades did stays for ever; roads and yards worn with fades: true are like feet.</summary>
    public int MostTrodden { get; set; } = int.MaxValue;
    /// <summary>The tick, set by whoever steps the battle; and how long (in ticks) a page of footprints is kept after feet last came, before it may be grass again.</summary>
    public int Now { get; set; } public int FeetLast { get; set; } = 6000; private int _fullUntil;

    /// <summary>Makes this many pages ready for wherever they will be needed, on a map too large for <see cref="Reserve"/>.</summary>
    public void Spare(int pages) { for (var level = 0; level < Levels; level++) _pages[level].EnsureCapacity(Math.Max(64, pages >> level)); _spare.EnsureCapacity(pages); while (_spare.Count < pages) _spare.Push(new Page()); }

    /// <summary>Makes ready what changes all over a square of this half width round the middle will need, so a battle there allocates nothing while it runs.</summary>
    public void Reserve(double half)
    {
        var side = 2 * half / PageMetres + 2; var need = 0; for (var level = 0; level < Levels; level++, side = side / 2 + 1) { var n = (int)(side * side); _pages[level].EnsureCapacity(n); need += Math.Max(0, n - _pages[level].Count); }
        _spare.EnsureCapacity(need); while (_spare.Count < need) _spare.Push(new Page());
        for (var z = -half; z <= half; z += PageMetres / 2) for (var x = -half; x <= half; x += PageMetres / 2) Base(x, z);
    }

    private static uint Mean(uint a, uint b, uint c, uint d)
    {
        const uint m = 0x00FF00FF, r = 0x00020002; var lo = (a & m) + (b & m) + (c & m) + (d & m) + r; var hi = (a >> 8 & m) + (b >> 8 & m) + (c >> 8 & m) + (d >> 8 & m) + r;
        return (lo >> 2 & m) | (hi >> 2 & m) << 8;
    }

    private static uint Raise(uint shape, float by) => (shape & 0xFFFF0000u) | BitConverter.HalfToUInt16Bits((Half)(Rise(shape) + by));

    private static uint Most(uint soil, float earth, float flat, float burnt, float chalk)
    {
        return Math.Max(soil & 255, B(earth)) | Math.Max(soil >> 8 & 255, B(flat)) << 8 | Math.Max(soil >> 16 & 255, B(burnt)) << 16 | Math.Max(soil >> 24, B(chalk)) << 24;
        static uint B(float v) => (uint)(Math.Clamp(v, 0, 1) * 255f + 0.5f);
    }

    private static float Ramp(float a, float b, float v) => Sim.Land.Smooth(a, b, v);

    // Two small tiling noise maps, one value a cell, -0.5..0.5: lumps of about 2 m, and clods of about half a metre.
    private static readonly float[] SlowMap = Tile(32, 3, 901), FineMap = Tile(128, 2, 902);
    private static float Slow(int x, int z, int seed) => SlowMap[((z + seed * 37) & 255) << 8 | (x + seed * 91) & 255];
    private static float Fine(int x, int z) => FineMap[(z & 255) << 8 | x & 255];

    private static float[] Tile(int cells, int octaves, ulong seed)
    {
        var map = new float[65536]; float amp = 1, total = 0;
        for (var o = 0; o < octaves; o++, cells *= 2, amp *= 0.5f)
        {
            var d = new Dice(seed + (ulong)o); var v = new float[cells * cells]; for (var i = 0; i < v.Length; i++) v[i] = d.Unit() - 0.5f;
            total += amp;
            for (var z = 0; z < 256; z++) for (var x = 0; x < 256; x++)
            {
                float fx = x * cells / 256f, fz = z * cells / 256f; int ix = (int)fx, iz = (int)fz; fx -= ix; fz -= iz; fx = fx * fx * (3 - 2 * fx); fz = fz * fz * (3 - 2 * fz); int jx = (ix + 1) % cells, jz = (iz + 1) % cells;
                var a = v[iz * cells + ix] + (v[iz * cells + jx] - v[iz * cells + ix]) * fx; var b = v[jz * cells + ix] + (v[jz * cells + jx] - v[jz * cells + ix]) * fx; map[z * 256 + x] += (a + (b - a) * fz) * amp;
            }
        }
        for (var i = 0; i < map.Length; i++) map[i] = Math.Clamp(map[i] / total * 1.35f, -0.5f, 0.5f);
        return map;
    }
}
