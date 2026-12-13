using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim;

/// <summary>Where blood or bug juice ran into a river or lake, for the picture's short coloured plume (Build 5). Seconds: <see cref="Liquid.Seconds"/> when it ran in.</summary>
public readonly record struct LiquidPlume(float X, float Z, float Litres, float Juice, double Seconds);

/// <summary>
/// Blood and bug juice, the rules' copy (Build 5, item 1; U-liquids.md 3A-C as check-U and the critic corrected it). One metre cells in tiles of 32 x 32, only where
/// something is wet, owned and saved by the <see cref="Earth"/>. Each cell keeps how much lies on it (m3 on its square metre), which share of it is bug juice,
/// what most of it is (a kind byte: 0 blood, 1 bug juice, room for more), and how old it is. The ground under a cell is four heights half a metre apart, so a cell on a
/// trench's edge holds what the trench there holds: liquid finds the trench floor first and rises by volume. It runs to lower neighbours, thickens as it ages (rivers form
/// in the first minutes, then stop where they lie), soaks into the soil, dries into a stain, and is gone where it reaches a river (a plume for the picture).
/// Stepped every liquid.stepEvery ticks on the battle's own threads; nothing allocated per tick once the tiles exist. The card draws the detail near the camera from this.
/// Nobody drinks it in Build 5; <see cref="Take"/> is there for the liquid-carrying bugs of later builds.
/// </summary>
public sealed class Liquid
{
    public const int Side = 32, Cells = Side * Side; public const byte Blood = 0, Juice = 1;
    /// <summary>Earth's pull (m/s2), as everywhere in the game.</summary>
    private const float Pull = 8.83f;

    /// <summary>One 32 m tile where something is wet. Volume: m3 on each cell's square metre (its mean depth). Share: of bug juice, 0..1. Kind: what most of it is. Age: minutes, by volume.
    /// Ground: four heights a cell, lowest first. Soak: how readily the soil takes it, 0..1. Water: 1 where a river or lake takes it.</summary>
    public sealed class Tile : SlowPage
    {
        public int X, Z, DryFor;
        public readonly float[] Volume = new float[Cells], Share = new float[Cells], Age = new float[Cells], Ground = new float[Cells * 4], Soak = new float[Cells];
        public readonly byte[] Kind = new byte[Cells], Water = new byte[Cells];
        /// <summary>Something can run over its edge, so its neighbours must be there next step.</summary>
        public bool Edge;
        [Made("scratch of one step")] internal readonly float[] Out = new float[Cells * 4], WasShare = new float[Cells], WasAge = new float[Cells];
        [Made("linked again every step")] internal Tile? E, W, N, S; [Made("linked again every step")] internal SoilTile? Soil;
        [Made("scratch of one step")] internal readonly int[] Hot = new int[8]; [Made("scratch of one step")] internal int HotN;
        /// <summary>v0.3.11 (liquid): a bit for each square of 8 x 8 cells (x from the lowest bit, then z) whose ground, soil and water are taken. The rest is worked out the first time liquid
        /// comes near: a whole tile of ground cost 2 ms, and most of a tile never gets wet.</summary>
        [Made("worked out again as liquid comes near")] internal ushort Ready;
        /// <summary>v0.3.11 (liquid): a bit for each cell, a number for each row. Lies: liquid lay there when the step began; Gets: there or beside it, so something may lie there after it;
        /// Gave: Out holds what it gave in the last step. Lying: any bit of Lies.</summary>
        [Made("scratch of one step")] internal readonly uint[] Lies = new uint[Side], Gets = new uint[Side], Gave = new uint[Side]; [Made("scratch of one step")] internal bool Lying, Gave1;
        [Made("scratch of one step")] internal double Dried, Soaked, River, RiverX, RiverZ, RiverJuice; [Made("scratch of one step")] internal bool Any;
    }

    /// <summary>The soil under the liquid, kept after the liquid is gone. Soaked: mm the soil holds. Stain: what dried here, litres a square metre; StainShare: of bug juice. Last: <see cref="Steps"/> when it last dried and faded.</summary>
    public sealed class SoilTile : SlowPage
    {
        public int X, Z, Last;
        public readonly float[] Soaked = new float[Cells], Stain = new float[Cells], StainShare = new float[Cells];
    }

    /// <summary>A body pouring out over time: its place in the battle and its Id (it pours where it lies, thrown or carried), litres a second, seconds left, what it is.</summary>
    internal struct Pourer { public int Body, Id; public float X, Z, Rate, Left; public byte Kind; }
    private struct Spill { public float X, Z, Litres; public byte Kind; }

    private readonly Earth _earth;
    private readonly Dictionary<long, Tile> _wet = new(1024); private readonly List<Tile> _live = new(1024); [Made("empty tiles")] private readonly Stack<Tile> _spare = new();
    private readonly Dictionary<long, SoilTile> _soil = new(1024); private readonly List<SoilTile> _soils = new(1024); [Made("empty tiles")] private readonly Stack<SoilTile> _spareSoil = new(); private int _sweep;
    private readonly Pourer[] _pour = new Pourer[4096]; private int _pourN; private readonly Spill[] _spill = new Spill[4096]; private int _spillN;
    private readonly LiquidPlume[] _plumes = new LiquidPlume[64]; private int _plumeN;
    [Made("set before each step")] private readonly Vector3[] _hot = new Vector3[128]; [Made("set before each step")] private int _hotN;
    [Made("from the data: whoever steps it sets it")] private BattleData.LiquidData _rules = new();
    /// <summary>Whether a building stands on a point (the battle's Footing.Stuck): nothing soaks in under it. Set by whoever steps it; null: nothing stands anywhere.</summary>
    [Made("set by the battle each step")] internal Func<float, float, bool>? Built;
    [Made("a method")] private readonly Action<int, int> _look, _ground, _flow, _settle; [Made("true inside a step")] private bool _stepping; [Made("scratch of one step")] private float _dt;

    /// <summary>Counts in m3 since the war began: poured out of bodies, soaked into the soil, dried into stains, run into rivers, taken by <see cref="Take"/>, and lost because every tile was in use.</summary>
    public double Poured, Soaked, Dried, ToRiver, Taken, Lost;
    /// <summary>Steps so far, and the seconds they made.</summary>
    public int Steps { get; private set; }
    public double Seconds { get; private set; }

    public Liquid(Earth earth) { _earth = earth; _look = LookPiece; _ground = GroundPiece; _flow = FlowPiece; _settle = SettlePiece; }
    /// <summary>For the loader only.</summary>
    private Liquid() : this(null!) { }

    /// <summary>The numbers of war.json "liquid". Whoever steps it sets them each step (BattleSim.Liquid.cs).</summary>
    public BattleData.LiquidData Rules { get => _rules; set => _rules = value ?? new(); }
    /// <summary>The wet tiles, for the picture (read between steps).</summary>
    public IReadOnlyList<Tile> Wet => _live;
    /// <summary>The soil tiles: soaked soil and dried stains.</summary>
    public IReadOnlyList<SoilTile> Soils => _soils;
    /// <summary>v0.3.11 (liquid): the wet tile and the soil tile with this index (x, z of 32 m), or null (read between steps).</summary>
    public Tile? WetAt(int tx, int tz) => _wet.TryGetValue(Key(tx, tz), out var t) ? t : null;
    public SoilTile? SoilTileAt(int tx, int tz) => _soil.TryGetValue(Key(tx, tz), out var s) ? s : null;
    /// <summary>True while anything at all is wet.</summary>
    public bool Any => _live.Count > 0;
    /// <summary>Bodies pouring now.</summary>
    internal Span<Pourer> Pourers => _pour.AsSpan(0, _pourN);
    public int PouringNow => _pourN;

    private static long Key(int x, int z) => (long)x << 32 | (uint)z;
    private static int CellOf(float v) => (int)MathF.Floor(v);

    // ------------------------------------------------------------------------------------------------ asking (any thread, between steps)

    /// <summary>How much lies on the square metre at x, z (m3, its mean depth), 0 where dry.</summary>
    public float Volume(float x, float z) { int cx = CellOf(x), cz = CellOf(z); return _wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t) ? t.Volume[(cz & 31) << 5 | cx & 31] : 0; }

    /// <summary>The height of the liquid's top on the cell at x, z, or NaN where it is dry.</summary>
    public float Level(float x, float z)
    {
        int cx = CellOf(x), cz = CellOf(z); if (!_wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t)) return float.NaN; var i = (cz & 31) << 5 | cx & 31; var v = t.Volume[i]; return v > 0 ? LevelOf(t.Ground, i, v, out _) : float.NaN;
    }

    /// <summary>How deep it stands at a point (m): the top of the liquid on its cell less the ground there. 0 where dry.</summary>
    public float Depth(float x, float z)
    {
        int cx = CellOf(x), cz = CellOf(z); if (!_wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t)) return 0; var i = (cz & 31) << 5 | cx & 31; var v = t.Volume[i]; if (v <= 0) return 0;
        return MathF.Max(0, LevelOf(t.Ground, i, v, out _) - _earth.Height(x, z));
    }

    /// <summary>Depth at a point and the share of it that is bug juice. False where dry.</summary>
    public bool Wade(float x, float z, out float depth, out float juice)
    {
        depth = juice = 0; if (_live.Count == 0) return false; int cx = CellOf(x), cz = CellOf(z); if (!_wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t)) return false; var i = (cz & 31) << 5 | cx & 31; var v = t.Volume[i]; if (v <= 0) return false;
        depth = MathF.Max(0, LevelOf(t.Ground, i, v, out _) - _earth.Height(x, z)); juice = t.Share[i]; return depth > 0;
    }

    /// <summary>The share of bug juice on the cell at x, z (0 where dry or all blood).</summary>
    public float JuiceShare(float x, float z) { int cx = CellOf(x), cz = CellOf(z); return _wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t) ? t.Share[(cz & 31) << 5 | cx & 31] : 0; }
    /// <summary>What most of it is on the cell at x, z: <see cref="Blood"/>, <see cref="Juice"/>; 255 where dry.</summary>
    public byte KindAt(float x, float z) { int cx = CellOf(x), cz = CellOf(z); if (!_wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t)) return 255; var i = (cz & 31) << 5 | cx & 31; return t.Volume[i] > 0 ? t.Kind[i] : (byte)255; }

    /// <summary>A trench or foxhole floor at x, z standing under liquid.flooded metres of it: flooded, no cover (Footing.Flooded asks this).</summary>
    public bool Flooded(float x, float z) => _live.Count > 0 && _earth.Look(x, z, out _, out var t) && t < Earth.FloorHalf + 0.25f && Depth(x, z) > _rules.Flooded;

    /// <summary>Soaked soil (mm) and dried stain (litres a m2) at x, z.</summary>
    public (float Soaked, float Stain, float StainJuice) SoilAt(float x, float z) { int cx = CellOf(x), cz = CellOf(z); if (!_soil.TryGetValue(Key(cx >> 5, cz >> 5), out var s)) return default; var i = (cz & 31) << 5 | cx & 31; return (s.Soaked[i], s.Stain[i], s.StainShare[i]); }

    /// <summary>Everything lying, soaked and dried now (m3), for checks.</summary>
    public double Lying() { double v = 0; foreach (var t in _live) foreach (var x in t.Volume) v += x; return v; }

    /// <summary>The latest plumes, newest last (at most 64).</summary>
    public int CopyPlumes(Span<LiquidPlume> into) { var n = Math.Min(Math.Min(_plumeN, _plumes.Length), into.Length); for (var k = 0; k < n; k++) into[k] = _plumes[(_plumeN - n + k) % _plumes.Length]; return n; }

    /// <summary>The top of the liquid on cell i holding v m3: the four heights are each a quarter of the square metre, so it fills the lowest first. Wet: the share of the cell under it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float LevelOf(float[] g, int i, float v, out float wet)
    {
        int k = i * 4; float h0 = g[k], h1 = g[k + 1], h2 = g[k + 2], h3 = g[k + 3]; var c1 = 0.25f * (h1 - h0); if (v <= c1) { wet = 0.25f; return h0 + v * 4; }
        var c2 = c1 + 0.5f * (h2 - h1); if (v <= c2) { wet = 0.5f; return h1 + (v - c1) * 2; } var c3 = c2 + 0.75f * (h3 - h2); if (v <= c3) { wet = 0.75f; return h2 + (v - c2) / 0.75f; } wet = 1; return h3 + v - c3;
    }

    // ------------------------------------------------------------------------------------------------ pouring and taking (the stepping thread)

    /// <summary>Spills litres at once at x, z (a wound): kept until the next step.</summary>
    public void Pour(float x, float z, float litres, byte kind)
    {
        if (!(litres > 0) || !float.IsFinite(x) || !float.IsFinite(z)) return; if (_spillN == _spill.Length) Spills();
        _spill[_spillN++] = new Spill { X = x, Z = z, Litres = litres, Kind = kind };
    }

    /// <summary>A body pours out litres over seconds where it lies. False when 4,096 already pour (then it is spilled at once).</summary>
    internal bool Bleed(int body, int id, float x, float z, float litres, float seconds, byte kind)
    {
        if (!(litres > 0)) return true; if (_pourN == _pour.Length || !(seconds > 0)) { Pour(x, z, litres, kind); return false; }
        _pour[_pourN++] = new Pourer { Body = body, Id = id, X = x, Z = z, Rate = litres / seconds, Left = seconds, Kind = kind }; return true;
    }

    /// <summary>Takes up to litres from the cell at x, z (for the liquid-carrying bugs of later builds; nobody calls it in Build 5). Returns the litres taken.</summary>
    public float Take(float x, float z, float litres)
    {
        if (!(litres > 0)) return 0; int cx = CellOf(x), cz = CellOf(z); if (!_wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t)) return 0; var i = (cz & 31) << 5 | cx & 31; t.Touch();
        var m3 = MathF.Min(t.Volume[i], litres / 1000); t.Volume[i] -= m3; if (t.Volume[i] < 1e-9f) t.Volume[i] = 0; Taken += m3; return m3 * 1000;
    }

    private void Add(float x, float z, float m3, byte kind)
    {
        int cx = CellOf(x), cz = CellOf(z); var t = TileFor(cx >> 5, cz >> 5); if (t is null) { Lost += m3; return; } var i = (cz & 31) << 5 | cx & 31; t.Touch(); Poured += m3; AddTo(t, i, m3, kind == Juice ? 1 : 0, 0);
        if (!_stepping && (t.Ready >> GroupOf(i) & 1) == 0) TakeGround(t, GroupOf(i)); // v0.3.11: whoever asks before the next step finds its ground; inside a step GroundPiece does it
    }

    private static void AddTo(Tile t, int i, float m3, float share, float age)
    {
        if (!(m3 > 0)) return; /* v0.3.10 join: a body taken away pours out nothing more (StepLiquid sets its Left to 0), and nothing into a dry cell is 0 / 0: a share of no number, and whoever waded there stood nowhere */ var v = t.Volume[i]; var nv = v + m3; t.Share[i] = (v * t.Share[i] + m3 * share) / nv; t.Age[i] = (v * t.Age[i] + m3 * age) / nv; t.Volume[i] = nv; t.Kind[i] = t.Share[i] >= 0.5f ? Juice : Blood; t.DryFor = 0;
        int x = i & 31, z = i >> 5; if (x == 0 || x == 31 || z == 0 || z == 31) t.Edge = true;
    }

    private void Spills() { for (var k = 0; k < _spillN; k++) { ref var s = ref _spill[k]; Add(s.X, s.Z, s.Litres / 1000, s.Kind); } _spillN = 0; }

    // ------------------------------------------------------------------------------------------------ tiles

    private Tile? TileFor(int tx, int tz)
    {
        if (_wet.TryGetValue(Key(tx, tz), out var t)) return t; if (_wet.Count >= Math.Max(1, _rules.MostTiles)) return null;
        t = _spare.Count > 0 ? _spare.Pop() : new Tile(); t.Touch(); t.X = tx; t.Z = tz; t.DryFor = 0; t.Edge = false; Array.Clear(t.Volume); Array.Clear(t.Share); Array.Clear(t.Age); Array.Clear(t.Kind);
        t.Ready = 0; /* v0.3.11: its ground is taken where liquid comes near (GroundPiece) */ _wet.Add(Key(tx, tz), t); _live.Add(t); t.Soil = SoilFor(tx, tz); return t;
    }

    private SoilTile SoilFor(int tx, int tz)
    {
        if (_soil.TryGetValue(Key(tx, tz), out var s)) return s; s = _spareSoil.Count > 0 ? _spareSoil.Pop() : new SoilTile(); s.Touch(); s.X = tx; s.Z = tz; s.Last = Steps; Array.Clear(s.Soaked); Array.Clear(s.Stain); Array.Clear(s.StainShare);
        _soil.Add(Key(tx, tz), s); _soils.Add(s); return s;
    }

    private const int GroupCells = 8;
    /// <summary>The square of 8 x 8 cells a cell lies in (0..15).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)] private static int GroupOf(int i) => i >> 8 << 2 | (i & 31) >> 3;
    /// <summary>v0.3.11 (liquid): takes the ground of one square of 8 x 8 cells. Writes only this tile, so any thread may, each its own tile.</summary>
    private void TakeGround(Tile t, int g) { int x0 = (g & 3) * GroupCells, z0 = (g >> 2) * GroupCells; Ground(t, x0, z0, x0 + GroupCells - 1, z0 + GroupCells - 1); t.Ready |= (ushort)(1 << g); }
    private static bool LiesIn(Tile t, int g) { var at = ((g >> 2) << 5 | g & 3) << 3; for (var z = 0; z < GroupCells; z++, at += Side) if (t.Volume.AsSpan(at, GroupCells).ContainsAnyExcept(0f)) return true; return false; }

    /// <summary>Takes the ground of cells x0..x1, z0..z1 of a tile from the Earth: four heights, how readily the soil soaks, and whether water takes it.</summary>
    private void Ground(Tile t, int x0, int z0, int x1, int z1)
    {
        var land = _earth.Land; var r = _rules; Span<float> h = stackalloc float[4];
        for (var z = z0; z <= z1; z++) for (var x = x0; x <= x1; x++)
        {
            double wx = t.X * Side + x, wz = t.Z * Side + z; var i = z << 5 | x;
            h[0] = _earth.Height(wx + 0.25, wz + 0.25); h[1] = _earth.Height(wx + 0.75, wz + 0.25); h[2] = _earth.Height(wx + 0.25, wz + 0.75); h[3] = _earth.Height(wx + 0.75, wz + 0.75); h.Sort(); h.CopyTo(t.Ground.AsSpan(i * 4, 4));
            land.Sample(wx + 0.5, wz + 0.5, out var kind); t.Water[i] = kind.Water > 0.5f ? (byte)1 : (byte)0;
            var soil = _earth.Soil(wx + 0.5, wz + 0.5); var soak = (1 - soil.Y * (1 - r.PressedSoak)) * (1 - soil.W * (1 - r.ChalkSoak)); if (_earth.Look(wx + 0.5, wz + 0.5, out _, out var trench) && trench < Earth.FloorHalf + 0.25f) soak *= r.PressedSoak;
            soak *= 1 - Math.Clamp(kind.Road, 0, 1); if (Built is { } built && built((float)(wx + 0.5), (float)(wz + 0.5))) soak = 0; /* roads and buildings soak nothing (U 3B) */ t.Soak[i] = Math.Clamp(soak, 0, 1);
        }
    }

    /// <summary>The ground changed round x, z within reach (a crater, a trench, a bank, a slump): wet cells there take it again. Liquid stays; a bank under it lifts it, and it runs off.</summary>
    public void Reground(float x, float z, float reach)
    {
        if (_live.Count == 0) return; int cx0 = CellOf(x - reach), cx1 = CellOf(x + reach), cz0 = CellOf(z - reach), cz1 = CellOf(z + reach);
        for (var tz = cz0 >> 5; tz <= cz1 >> 5; tz++) for (var tx = cx0 >> 5; tx <= cx1 >> 5; tx++)
        {
            if (!_wet.TryGetValue(Key(tx, tz), out var t)) continue; t.Touch(); int x0 = Math.Max(0, cx0 - tx * Side), z0 = Math.Max(0, cz0 - tz * Side), x1 = Math.Min(Side - 1, cx1 - tx * Side), z1 = Math.Min(Side - 1, cz1 - tz * Side);
            // v0.3.11 (liquid): at once only where liquid lies (somebody may ask how deep it is); the rest when liquid next comes near.
            for (var gz = z0 >> 3; gz <= z1 >> 3; gz++) for (var gx = x0 >> 3; gx <= x1 >> 3; gx++)
            {
                var g = gz << 2 | gx; if (!LiesIn(t, g)) { t.Ready &= (ushort)~(1 << g); continue; } if ((t.Ready >> g & 1) == 0) { TakeGround(t, g); continue; }
                Ground(t, Math.Max(x0, gx * GroupCells), Math.Max(z0, gz * GroupCells), Math.Min(x1, gx * GroupCells + GroupCells - 1), Math.Min(z1, gz * GroupCells + GroupCells - 1));
            }
        }
    }

    /// <summary>A shell lands in liquid: what lay in the new hole (radius r) is thrown to its rim, kept, and runs back in. Then the ground there is taken again.</summary>
    public void Crater(float x, float z, float r, float reach)
    {
        if (_live.Count == 0) return; int cx0 = CellOf(x - r), cx1 = CellOf(x + r), cz0 = CellOf(z - r), cz1 = CellOf(z + r); double moved = 0, share = 0, age = 0;
        for (var cz = cz0; cz <= cz1; cz++) for (var cx = cx0; cx <= cx1; cx++)
        {
            float dx = cx + 0.5f - x, dz = cz + 0.5f - z; if (dx * dx + dz * dz > r * r || !_wet.TryGetValue(Key(cx >> 5, cz >> 5), out var t)) continue; var i = (cz & 31) << 5 | cx & 31; var v = t.Volume[i]; if (v <= 0) continue;
            t.Touch(); moved += v; share += v * t.Share[i]; age += v * t.Age[i]; t.Volume[i] = 0;
        }
        if (moved > 0)
        {
            float r0 = r, r1 = r + 1.5f; var ring = 0; int rx0 = CellOf(x - r1), rx1 = CellOf(x + r1), rz0 = CellOf(z - r1), rz1 = CellOf(z + r1);
            for (var pass = 0; pass < 2; pass++)
            {
                for (var cz = rz0; cz <= rz1; cz++) for (var cx = rx0; cx <= rx1; cx++)
                {
                    float dx = cx + 0.5f - x, dz = cz + 0.5f - z, d2 = dx * dx + dz * dz; if (d2 <= r0 * r0 || d2 > r1 * r1) continue; if (pass == 0) { ring++; continue; }
                    var t = TileFor(cx >> 5, cz >> 5); if (t is null) { Lost += moved / ring; continue; } t.Touch(); AddTo(t, (cz & 31) << 5 | cx & 31, (float)(moved / ring), (float)(share / moved), (float)(age / moved));
                }
                if (ring == 0) { Lost += moved; break; }
            }
        }
        Reground(x, z, reach);
    }

    // ------------------------------------------------------------------------------------------------ stepping

    /// <summary>Before a step: fires burning now dry what lies in them liquid.fireDries times faster.</summary>
    public void Cool() => _hotN = 0;
    public void Heat(float x, float z, float r) { if (_hotN < _hot.Length) _hot[_hotN++] = new Vector3(x, z, r); }

    /// <summary>One step of dt seconds (liquid.stepEvery ticks): spills and pourers poured, the liquid run, soaked, dried, run into rivers; tiles long dry let go.</summary>
    internal void Step(float dt, Crew? crew)
    {
        _dt = dt; Steps++; Seconds += dt; _stepping = true; Spills();
        for (var k = 0; k < _pourN; k++) { ref var p = ref _pour[k]; var much = p.Rate * MathF.Min(dt, p.Left); p.Left -= dt; Add(p.X, p.Z, much / 1000, p.Kind); if (p.Left <= 0) { _pour[k--] = _pour[--_pourN]; } }
        if (_live.Count == 0) { _stepping = false; Sweep(); return; }
        // Neighbours where something can run over an edge (v0.3.11: over that edge, more than the film that stays where it is); then everybody linked, touched before it changes, and the fires that reach it found.
        var film = _rules.Film / 1000;
        for (var k = 0; k < _live.Count; k++)
        {
            var t = _live[k]; if (!t.Edge) continue; var v = t.Volume; bool e = false, w = false, n = false, s = false; for (var i = 0; i < Side; i++) { e |= v[i << 5 | 31] > film; w |= v[i << 5] > film; n |= v[31 << 5 | i] > film; s |= v[i] > film; }
            if (e) TileFor(t.X + 1, t.Z); if (w) TileFor(t.X - 1, t.Z); if (n) TileFor(t.X, t.Z + 1); if (s) TileFor(t.X, t.Z - 1);
        }
        foreach (var t in _live)
        {
            t.Touch(); t.Soil ??= SoilFor(t.X, t.Z); t.Soil.Touch(); t.E = Find(t.X + 1, t.Z); t.W = Find(t.X - 1, t.Z); t.N = Find(t.X, t.Z + 1); t.S = Find(t.X, t.Z - 1); t.HotN = 0;
            float x0 = t.X * Side, z0 = t.Z * Side; for (var h = 0; h < _hotN && t.HotN < t.Hot.Length; h++) { var f = _hot[h]; if (f.X >= x0 - f.Z && f.X <= x0 + Side + f.Z && f.Y >= z0 - f.Z && f.Y <= z0 + Side + f.Z) t.Hot[t.HotN++] = h; }
        }
        All(_look, crew); All(_ground, crew); All(_flow, crew); All(_settle, crew); _stepping = false;
        var keep = MathF.Max(1, 60 / dt); // a tile dry for a minute is let go
        for (var k = _live.Count - 1; k >= 0; k--)
        {
            var t = _live[k]; Dried += t.Dried; Soaked += t.Soaked; if (t.River > 0) { ToRiver += t.River; _plumes[_plumeN++ % _plumes.Length] = new LiquidPlume((float)(t.RiverX / t.River), (float)(t.RiverZ / t.River), (float)(t.River * 1000), (float)(t.RiverJuice / t.River), Seconds); }
            if (t.Any) { t.DryFor = 0; continue; } if (++t.DryFor < keep) continue;
            _wet.Remove(Key(t.X, t.Z)); _live[k] = _live[^1]; _live.RemoveAt(_live.Count - 1); t.Touch(); t.E = t.W = t.N = t.S = null; t.Soil = null; _spare.Push(t);
        }
        Sweep();
    }

    /// <summary>v0.3.11 (liquid): tiles a thread takes at a time.</summary>
    private const int PieceTiles = 4;
    private void All(Action<int, int> job, Crew? crew) { var n = (_live.Count + PieceTiles - 1) / PieceTiles; if (crew is not null) crew.Run(job, n); else for (var k = 0; k < n; k++) job(k, 0); }
    private Span<Tile> Piece(int k) => CollectionsMarshal.AsSpan(_live).Slice(k * PieceTiles, Math.Min(PieceTiles, _live.Count - k * PieceTiles));

    /// <summary>v0.3.11 (liquid): before a step, where liquid lies in each tile. A battlefield's tiles are dry but for a few metres: the rest of the step looks only there.</summary>
    private void LookPiece(int piece, int worker)
    {
        foreach (var t in Piece(piece))
        {
            if (t.DryFor > 0) { if (t.Lying) { Array.Clear(t.Lies); t.Lying = false; } continue; } // nothing lay there after the last step, and nothing was poured since
            var any = 0u; ref var v = ref MemoryMarshal.GetArrayDataReference(t.Volume);
            for (var z = 0; z < Side; z++)
            {
                var m = 0u; for (var x = 0; x < Side; x += 8) m |= Vector256.GreaterThan(Vector256.LoadUnsafe(ref v, (nuint)(z * Side + x)), Vector256<float>.Zero).ExtractMostSignificantBits() << x;
                t.Lies[z] = m; any |= m;
            }
            t.Lying = any != 0;
        }
    }

    /// <summary>v0.3.11 (liquid): the cells of a tile something may lie on after this step (it lies there now, or beside it, also over the tile's edge), their ground taken where it wasn't yet.
    /// Writes only this tile.</summary>
    private void GroundPiece(int piece, int worker)
    {
        foreach (var t in Piece(piece))
        {
            Tile? e = t.E is { Lying: true } a ? a : null, w = t.W is { Lying: true } b ? b : null, n = t.N is { Lying: true } c ? c : null, s = t.S is { Lying: true } d ? d : null; t.Any = false; if (!t.Lying && e is null && w is null && n is null && s is null) continue;
            var need = 0; var l = t.Lies;
            for (var z = 0; z < Side; z++)
            {
                var m = l[z]; m |= m << 1 | m >> 1 | (z > 0 ? l[z - 1] : s is not null ? s.Lies[Side - 1] : 0) | (z < Side - 1 ? l[z + 1] : n is not null ? n.Lies[0] : 0); if (e is not null) m |= e.Lies[z] << 31; if (w is not null) m |= w.Lies[z] >> 31;
                t.Gets[z] = m; if (m == 0) continue; t.Any = true; var row = z >> 3 << 2; if ((m & 0xFF) != 0) need |= 1 << row; if ((m & 0xFF00) != 0) need |= 2 << row; if ((m & 0xFF0000) != 0) need |= 4 << row; if (m >> 24 != 0) need |= 8 << row;
            }
            for (need &= ~t.Ready; need != 0; need &= need - 1) TakeGround(t, BitOperations.TrailingZeroCount(need));
        }
    }

    private Tile? Find(int tx, int tz) => _wet.TryGetValue(Key(tx, tz), out var t) ? t : null;

    /// <summary>The neighbour of cell i in direction d (0 +x, 1 -x, 2 +z, 3 -z): its tile (null: none there) and its cell.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Tile? Next(Tile t, int i, int d, out int j)
    {
        int x = i & 31, z = i >> 5;
        switch (d)
        {
            case 0: if (x < 31) { j = i + 1; return t; } j = i - 31; return t.E;
            case 1: if (x > 0) { j = i - 1; return t; } j = i + 31; return t.W;
            case 2: if (z < 31) { j = i + Side; return t; } j = i - Side * 31; return t.N;
            default: if (z > 0) { j = i - Side; return t; } j = i + Side * 31; return t.S;
        }
    }

    /// <summary>First half of a step, one tile: how much each cell gives each lower neighbour. Liquid runs from the higher top to the lower, at most a quarter of the difference to each
    /// (so it never rings), slower as it thickens; a film of liquid.film mm stays where it is. Writes only this tile's scratch.</summary>
    private void FlowPiece(int piece, int worker) { foreach (var t in Piece(piece)) Flow(t); }
    private void Flow(Tile t)
    {
        // v0.3.11 (liquid): only cells where liquid lies can give; what others gave in the last step is wiped. The outcome is the same as looking at all of them.
        if (!t.Lying && !t.Gave1) return; var r = _rules; var v = t.Volume; var o = t.Out; var film = r.Film / 1000; var c0 = 0.25f * MathF.Min(1, MathF.Max(0, r.Pipe) * Pull * _dt); float from = r.SetsFrom, after = MathF.Max(r.SetsFrom + 0.01f, r.SetsAfter);
        Span<float> f = stackalloc float[4]; t.Gave1 = t.Lying;
        for (var z = 0; z < Side; z++)
        {
            var lies = t.Lies[z]; for (var wipe = t.Gave[z] & ~lies; wipe != 0; wipe &= wipe - 1) { var at = (z << 5 | BitOperations.TrailingZeroCount(wipe)) * 4; o[at] = o[at + 1] = o[at + 2] = o[at + 3] = 0; }
            t.Gave[z] = lies;
            for (; lies != 0; lies &= lies - 1)
            {
                var i = z << 5 | BitOperations.TrailingZeroCount(lies); t.WasShare[i] = t.Share[i]; t.WasAge[i] = t.Age[i];
                var at = i * 4; o[at] = o[at + 1] = o[at + 2] = o[at + 3] = 0; var vol = v[i]; if (vol <= film) continue;
                var top = LevelOf(t.Ground, i, vol, out var wa); var age = t.Age[i]; var thick = age <= from ? 1 : age >= after ? r.SetFlow : 1 + (r.SetFlow - 1) * (age - from) / (after - from); var c = c0 * thick; var sum = 0f;
                for (var d = 0; d < 4; d++)
                {
                    f[d] = 0; var n = Next(t, i, d, out var j); if (n is null) continue; var low = LevelOf(n.Ground, j, n.Volume[j], out var wb); if (low >= top) continue; f[d] = c * (top - low) * MathF.Min(wa, wb); sum += f[d];
                }
                if (sum <= 0) continue; var scale = MathF.Min(1, (vol - film) / sum); for (var d = 0; d < 4; d++) o[at + d] = f[d] * scale;
            }
        }
    }

    /// <summary>Second half, one tile: what came in and went out, mixed by volume; then soaking, drying (faster for a film, and in fire) and rivers. Writes only this tile and its soil.</summary>
    private void SettlePiece(int piece, int worker) { foreach (var t in Piece(piece)) Settle(t); }
    private void Settle(Tile t)
    {
        if (!t.Any) /* v0.3.11 (liquid): nothing lies here and nothing comes in (GroundPiece) */ { t.Dried = t.Soaked = t.River = t.RiverX = t.RiverZ = t.RiverJuice = 0; t.Edge = false; return; } var r = _rules; var s = t.Soil!; var v = t.Volume; var o = t.Out; float film = r.Film / 1000, hours = _dt / 3600, minutes = _dt / 60; double dried = 0, soaked = 0, river = 0, rx = 0, rz = 0, rj = 0; bool any = false, edge = false;
        for (var line = 0; line < Side; line++) for (var gets = t.Gets[line]; gets != 0; gets &= gets - 1)
        {
            var i = line << 5 | BitOperations.TrailingZeroCount(gets); var at = i * 4; var keep = MathF.Max(0, v[i] - (o[at] + o[at + 1] + o[at + 2] + o[at + 3])); float inV = 0, inS = 0, inA = 0;
            // What the four neighbours gave it: +x, -x, +z, -z, each by its opposite way out (v0.3.11: without asking for the tile where the neighbour is in this one).
            int x = i & 31; if (x < 31) In(t, i + 1, 1, ref inV, ref inS, ref inA); else if (t.E is { } e) In(e, i - 31, 1, ref inV, ref inS, ref inA); if (x > 0) In(t, i - 1, 0, ref inV, ref inS, ref inA); else if (t.W is { } w) In(w, i + 31, 0, ref inV, ref inS, ref inA);
            if (line < 31) In(t, i + Side, 3, ref inV, ref inS, ref inA); else if (t.N is { } n) In(n, i - Side * 31, 3, ref inV, ref inS, ref inA); if (line > 0) In(t, i - Side, 2, ref inV, ref inS, ref inA); else if (t.S is { } b) In(b, i + Side * 31, 2, ref inV, ref inS, ref inA);
            var nv = keep + inV; if (nv <= 0) { v[i] = 0; continue; }
            var share = (keep * t.WasShare[i] + inS) / nv; var age = (keep * t.WasAge[i] + inA) / nv + minutes;
            if (t.Water[i] != 0) { river += nv; rx += nv * (t.X * Side + (i & 31) + 0.5); rz += nv * (t.Z * Side + (i >> 5) + 0.5); rj += nv * share; v[i] = 0; continue; }
            // Soaking: fast into dry soil until it holds soakHolds mm, then slowly; pressed earth, trench floors and chalk take less.
            ref var wet = ref s.Soaked[i]; var soak = MathF.Min(nv, (wet < r.SoakHolds ? r.SoakDry : r.SoakWet) * t.Soak[i] * hours / 1000); if (soak > 0) { wet += soak * 1000; nv -= soak; soaked += soak; }
            // Drying: a film five times faster; in fire liquid.fireDries times. What dries leaves a stain.
            var hot = 1f; float cx = t.X * Side + (i & 31) + 0.5f, cz = t.Z * Side + (i >> 5) + 0.5f; for (var h = 0; h < t.HotN; h++) { var f = _hot[t.Hot[h]]; if ((f.X - cx) * (f.X - cx) + (f.Y - cz) * (f.Y - cz) <= f.Z * f.Z) { hot = MathF.Max(1, r.FireDries); break; } }
            var dry = MathF.Min(nv, r.Dry * (nv < film ? 5 : 1) * hot * hours / 1000); if (nv - dry < 1e-7f) dry = nv;
            if (dry > 0) { ref var stain = ref s.Stain[i]; var add = dry * 1000; s.StainShare[i] = (stain * s.StainShare[i] + add * share) / (stain + add); stain += add; nv -= dry; dried += dry; }
            v[i] = nv; t.Share[i] = share; t.Age[i] = age; t.Kind[i] = share >= 0.5f ? Juice : Blood;
            if (nv > 0) { any = true; if (nv > film && (x == 0 || x == 31 || line == 0 || line == 31)) edge = true; }
        }
        t.Dried = dried; t.Soaked = soaked; t.River = river; t.RiverX = rx; t.RiverZ = rz; t.RiverJuice = rj; t.Any = any; t.Edge = edge;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void In(Tile n, int j, int way, ref float v, ref float s, ref float a) { var q = n.Out[j * 4 + way]; if (q <= 0) return; v += q; s += q * n.WasShare[j]; a += q * n.WasAge[j]; }

    /// <summary>A few soil tiles a step: soaked soil dries back (liquid.soilDries mm an hour), stains fade over liquid.stainFades hours; clean soil with nothing wet on it is let go.</summary>
    private void Sweep()
    {
        if (_soils.Count == 0) return; var r = _rules; var n = Math.Min(_soils.Count, Math.Max(4, _soils.Count / 32));
        for (; n > 0; n--)
        {
            _sweep = _sweep <= 0 ? _soils.Count - 1 : Math.Min(_sweep, _soils.Count) - 1; var s = _soils[_sweep]; var hours = (float)((Steps - s.Last) * (double)_dt / 3600); s.Last = Steps; if (hours <= 0) continue; s.Touch();
            var dries = r.SoilDries * hours; var fade = r.StainFades > 0 ? MathF.Max(0, 1 - 3 * hours / r.StainFades) : 0; var clean = true;
            for (var i = 0; i < Cells; i++)
            {
                ref var w = ref s.Soaked[i]; if (w > 0) { w = MathF.Max(0, w - dries); clean &= w == 0; }
                ref var st = ref s.Stain[i]; if (st > 0) { st *= fade; if (st < 0.05f) st = 0; else clean = false; }
            }
            if (!clean || _wet.ContainsKey(Key(s.X, s.Z))) continue;
            _soil.Remove(Key(s.X, s.Z)); _soils[_sweep] = _soils[^1]; _soils.RemoveAt(_soils.Count - 1); _spareSoil.Push(s);
        }
    }
}
