using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Dirtside.Sim;

namespace Dirtside.Liquid;

/// <summary>
/// The liquid as our side last saw it (Build 5, item 14 with item 1; Z5-critic C3): a copy of the rules' tiles, refreshed only in the squares our side watches now. Pools,
/// stains and soaked soil are drawn from this, so a fight nobody of ours watched shows nothing until we look, and a place we watched and left stays as we saw it.
/// Tiles of 32 m as the rules', made when first seen and kept while anything lies in them; nothing allocated once they exist.
/// v0.3.11 (liquid, issue 142): the copy is kept as the card reads it, and what changes in it inside the card's window goes to the card at once, so copy and card are never apart
/// (a block that starts from the rules' copy on the card never finds an old tile). After each step of the rules the tiles are gone through a few a frame, within a budget: those round
/// the camera first, then all others, round and round. It stood still for 55 ms five times a second before, the longer the war the worse.
/// </summary>
public sealed unsafe class LiquidSeen
{
    public const int Side = Sim.Liquid.Side, Cells = Side * Side;
    private const int AcrossTiles = LiquidGpu.CoarseSide / Side, WindowTiles = AcrossTiles * AcrossTiles;
    /// <summary>A soil cell of a tile we know, with nothing in it: only "seen".</summary>
    private const uint SeenOnly = 255u << 24;
    /// <summary>Tiles round the camera gone through first after every step: the card's own flow (256 m) and some way beyond it.</summary>
    private const int NearReach = 6;
    /// <summary>The share of a frame's time the tiles round the camera may take while others wait: in fast time every frame brings a step, and the others must still get their turn.</summary>
    private const double NearShare = 0.6;

    /// <summary>A tile as we saw it. Cell: halves of volume, juice share and age (minutes); Ground: bytes soaked, stain, juice share of the stain, seen: both as the card has them.</summary>
    private sealed class Snap
    {
        public int X, Z, At, Round; /* its place in the list; the round it was last gone through in */ public int Soil; /* SoilTile.Last when last taken, -2: none there */ public int Dry; /* the step its tile was last wet in, when it was taken dry; -1: it wasn't */
        public ushort Looked, Lies, Stained; /* squares of 8 x 8 cells, a bit each: watched when last taken; liquid lies there; soaked or stained */ public bool Filled; /* Cell may hold anything but noughts */
        public readonly ulong[] Cell = new ulong[Cells]; public readonly uint[] Ground = new uint[Cells];
    }

    private readonly LiquidGpu? _gpu; private readonly Dictionary<long, Snap> _snaps = new(1024); private readonly Stack<Snap> _spare = new(); private readonly List<Snap> _all = new(1024);
    // The card's window, a place for each tile: which tile's cells the card holds there (by key), and what may be in them: 1 liquid, 2 soil.
    private readonly long[] _held = new long[WindowTiles]; private readonly byte[] _holds = new byte[WindowTiles];
    private static readonly (int X, int Z)[] Near = Nearest(); private enum Stage { Done, Wet, Soil, Rest }
    private int _steps = -1, _near = Near.Length, _nearSteps = -1, _midX, _midZ, _round, _roundSteps = -1, _at; private Stage _stage;

    /// <summary>Tiles kept now.</summary>
    public int Kept => _all.Count;
    /// <summary>Since the start: tiles whose cells went to the card, and the longest a frame spent here (ms).</summary>
    public long Sent { get; private set; } public double Most { get; private set; }

    public LiquidSeen(LiquidGpu? gpu) { _gpu = gpu; Array.Fill(_held, long.MinValue); }

    private static long Key(int x, int z) => (long)x << 32 | (uint)z;
    private static int PlaceOf(int tx, int tz) => (tz & AcrossTiles - 1) * AcrossTiles + (tx & AcrossTiles - 1);
    private static (int, int)[] Nearest()
    {
        var all = new List<(int X, int Z)>(); for (var z = -NearReach; z <= NearReach; z++) for (var x = -NearReach; x <= NearReach; x++) all.Add((x, z)); all.Sort((a, b) => (a.X * a.X + a.Z * a.Z).CompareTo(b.X * b.X + b.Z * b.Z)); return all.ToArray();
    }

    // ------------------------------------------------------------------------------------------------ the card's window

    /// <summary>Moves the card's window so its lowest cell is here (map metres, whole tiles). Cells of tiles that stay inside keep their place on the card; only those that come in or go
    /// out are written, all in this call: a column of tiles as the camera moves on, everything new after a jump.</summary>
    public void Place(int x, int z)
    {
        if (_gpu is null || x == _gpu.CoarseX && z == _gpu.CoarseZ) return; _gpu.PlaceCoarse(x, z); int x0 = x >> 5, z0 = z >> 5;
        for (var j = 0; j < AcrossTiles; j++) for (var i = 0; i < AcrossTiles; i++)
        {
            int tx = x0 + i, tz = z0 + j, k = PlaceOf(tx, tz); var key = Key(tx, tz); if (_held[k] == key) continue; _held[k] = key; _snaps.TryGetValue(key, out var snap); Show(k, snap);
        }
    }

    private bool InWindow(int tx, int tz, out int place) { place = PlaceOf(tx, tz); return _gpu is not null && _held[place] == Key(tx, tz); }

    /// <summary>The whole tile into its place on the card (null: nothing is there).</summary>
    private void Show(int place, Snap? snap)
    {
        ref var holds = ref _holds[place]; var first = place * Cells; var card = _gpu!;
        if (snap is { Filled: true }) { snap.Cell.CopyTo(new Span<ulong>(card.Coarse.Data + first, Cells)); card.Coarse.Flush(first, Cells); } else if ((holds & 1) != 0) { new Span<ulong>(card.Coarse.Data + first, Cells).Clear(); card.Coarse.Flush(first, Cells); }
        if (snap is not null) { snap.Ground.CopyTo(new Span<uint>(card.Soil.Data + first, Cells)); card.Soil.Flush(first, Cells); } else if ((holds & 2) != 0) { new Span<uint>(card.Soil.Data + first, Cells).Clear(); card.Soil.Flush(first, Cells); }
        holds = (byte)((snap is { Filled: true } ? 1 : 0) | (snap is not null ? 2 : 0)); Sent++;
    }

    // ------------------------------------------------------------------------------------------------ taking what changed

    /// <summary>Each frame, while the rules stand still: goes on taking what our side watches now from the rules' copy, for about this many ms. midX, midZ: where the camera looks (map metres).
    /// The first time (a battle begun or loaded) all of it at once, however long that takes.
    /// watched: a point is watched now (null: everything is, a proving ground). holds: mm of soaked soil (and litres a m2 of stain) that reads as full.</summary>
    public void Look(Sim.Liquid liquid, Func<float, float, bool>? watched, float holds, float midX, float midZ, double ms)
    {
        var first = _steps < 0; if (liquid.Steps != _steps) { _steps = liquid.Steps; if (_stage == Stage.Done) { _stage = Stage.Wet; _at = 0; _round++; _roundSteps = _steps; } }
        // Round the camera again after each step, also when the last round of all isn't through yet; but only once the last time round the camera is, or its outer tiles would never come when steps come fast.
        if (_near == Near.Length && _nearSteps != _steps) { _near = 0; _nearSteps = _steps; _midX = (int)MathF.Floor(midX) >> 5; _midZ = (int)MathF.Floor(midZ) >> 5; }
        if (_near == Near.Length && _stage == Stage.Done) return;
        var began = Stopwatch.GetTimestamp(); var until = first ? long.MaxValue : began + (long)(ms * Stopwatch.Frequency / 1000); var nearUntil = first ? long.MaxValue : began + (long)(ms * NearShare * Stopwatch.Frequency / 1000);
        while (_near < Near.Length) { var (x, z) = Near[_near++]; Visit(liquid, _midX + x, _midZ + z, watched, holds, true); if (Stopwatch.GetTimestamp() > nearUntil) break; }
        var wet = liquid.Wet; var soils = liquid.Soils; var n = 0;
        while (_stage != Stage.Done)
        {
            switch (_stage)
            {
                case Stage.Wet: if (_at < wet.Count) { var t = wet[_at++]; Visit(liquid, t.X, t.Z, watched, holds, false); } else { _stage = Stage.Soil; _at = 0; } break;
                case Stage.Soil: if (_at < soils.Count) { var s = soils[_at++]; Visit(liquid, s.X, s.Z, watched, holds, false); } else { _stage = Stage.Rest; _at = _all.Count; } break;
                // What we remember and the rules no longer have: gone, once we look there again.
                case Stage.Rest: if (--_at >= 0) { if (_at < _all.Count && _all[_at] is { } s1 && s1.Round != _round) Visit(liquid, s1.X, s1.Z, watched, holds, false); } else if (_roundSteps == _steps) _stage = Stage.Done; else { _stage = Stage.Wet; _at = 0; _round++; _roundSteps = _steps; } break;
            }
            if ((++n & 7) == 0 && Stopwatch.GetTimestamp() > until) break;
        }
        Spent(began);
    }

    private void Spent(long began) => Most = Math.Max(Most, Stopwatch.GetElapsedTime(began).TotalMilliseconds);

    private void Visit(Sim.Liquid liquid, int tx, int tz, Func<float, float, bool>? watched, float holds, bool again)
    {
        var key = Key(tx, tz); if (_snaps.TryGetValue(key, out var snap)) { if (snap.Round == _round && !again) return; snap.Round = _round; }
        var t = liquid.WetAt(tx, tz); var s = liquid.SoilTileAt(tx, tz); if (snap is null && t is null && s is null) return;
        var looked = LookedAt(tx, tz, watched); if (looked == 0) return; // as last seen; never seen: nothing to keep yet
        var made = snap is null; snap ??= Make(key, tx, tz); var shown = InWindow(tx, tz, out var place); var card = shown && !made ? place * Cells : -1;
        TakeWet(snap, t, liquid.Steps, looked, card); TakeSoil(snap, s, looked, holds, card); snap.Looked = looked;
        if (t is null && s is null && (snap.Lies | snap.Stained) == 0) { Free(snap, key); if (shown) Show(place, null); return; }
        if (shown) { if (made) Show(place, snap); else if (snap.Filled) _holds[place] |= 1; }
    }

    private Snap Make(long key, int tx, int tz)
    {
        var snap = _spare.Count > 0 ? _spare.Pop() : new Snap(); snap.X = tx; snap.Z = tz; snap.Soil = -1; snap.Dry = -1; snap.Looked = snap.Lies = snap.Stained = 0; snap.Filled = false; snap.Round = _round; Array.Clear(snap.Cell); Array.Fill(snap.Ground, SeenOnly);
        snap.At = _all.Count; _all.Add(snap); _snaps[key] = snap; return snap;
    }
    private void Free(Snap snap, long key) { _snaps.Remove(key); var last = _all[^1]; _all[snap.At] = last; last.At = snap.At; _all.RemoveAt(_all.Count - 1); _spare.Push(snap); }

    /// <summary>Which 8 x 8 squares of a tile are watched now, a bit each. What is watched goes by squares of the map wider than a tile, so its four corners tell when all of it is alike.</summary>
    private static ushort LookedAt(int tx, int tz, Func<float, float, bool>? watched)
    {
        if (watched is null) return 0xffff; float x = tx * Side, z = tz * Side; var a = watched(x + 4, z + 4); if (watched(x + 28, z + 4) == a && watched(x + 4, z + 28) == a && watched(x + 28, z + 28) == a) return a ? (ushort)0xffff : (ushort)0;
        ushort m = 0; for (var g = 0; g < 16; g++) if (watched(x + (g & 3) * 8 + 4, z + (g >> 2) * 8 + 4)) m |= (ushort)(1 << g); return m;
    }

    /// <summary>Takes the liquid of the squares looked at, as the card reads it; rows that changed go to the card (card: the tile's first cell there, -1: not now).</summary>
    private void TakeWet(Snap snap, Sim.Liquid.Tile? t, int steps, ushort looked, int card)
    {
        if (t is null)
        {
            if (!snap.Filled) return; int from = Side, to = -1;
            for (var z = 0; z < Side; z++) for (var g = 0; g < 4; g++) if ((looked >> (z >> 3 << 2 | g) & 1) != 0) { var c = snap.Cell.AsSpan(z << 5 | g << 3, 8); if (!c.ContainsAnyExcept(0ul)) continue; c.Clear(); from = Math.Min(from, z); to = z; }
            snap.Lies &= (ushort)~looked; snap.Dry = -1; if (looked == 0xffff) snap.Filled = false; Wrote(snap.Cell, card, from, to); return;
        }
        var dry = t.DryFor > 0 ? steps - t.DryFor : -1; if (dry >= 0 && dry == snap.Dry && looked == snap.Looked) return; // dry when last taken, and ever since
        snap.Dry = dry; snap.Filled = true; int lies = snap.Lies & ~looked, first = Side, last = -1; ref var v = ref MemoryMarshal.GetArrayDataReference(t.Volume); ref var s = ref MemoryMarshal.GetArrayDataReference(t.Share); ref var a = ref MemoryMarshal.GetArrayDataReference(t.Age); ref var into = ref MemoryMarshal.GetArrayDataReference(snap.Cell);
        for (var z = 0; z < Side; z++)
        {
            var change = Vector256<ulong>.Zero;
            for (var g = 0; g < 4; g++)
            {
                var bit = 1 << (z >> 3 << 2 | g); if ((looked & bit) == 0) continue; var i = (nuint)(z << 5 | g << 3); var volume = Vector256.LoadUnsafe(ref v, i); if (Vector256.GreaterThanAny(volume, Vector256<float>.Zero)) lies |= bit;
                var two = Halves(volume) | Halves(Vector256.LoadUnsafe(ref s, i)) << 16; var age = Halves(Vector256.LoadUnsafe(ref a, i));
                var low = Vector256.WidenLower(two) | Vector256.WidenLower(age) << 32; var high = Vector256.WidenUpper(two) | Vector256.WidenUpper(age) << 32;
                change |= low ^ Vector256.LoadUnsafe(ref into, i) | high ^ Vector256.LoadUnsafe(ref into, i + 4); low.StoreUnsafe(ref into, i); high.StoreUnsafe(ref into, i + 4);
            }
            if (change != Vector256<ulong>.Zero) { first = Math.Min(first, z); last = z; }
        }
        snap.Lies = (ushort)lies; Wrote(snap.Cell, card, first, last);
    }

    /// <summary>The same for the soil. It changes only when it dries or fades; it is passed over while nothing new can be seen of it.</summary>
    private void TakeSoil(Snap snap, Sim.Liquid.SoilTile? s, ushort looked, float holds, int card)
    {
        if ((s is null ? -2 : s.Last) == snap.Soil && looked == snap.Looked) return; snap.Soil = s?.Last ?? -2; int stained = snap.Stained & ~looked, first = Side, last = -1; ref var into = ref MemoryMarshal.GetArrayDataReference(snap.Ground);
        for (var z = 0; z < Side; z++)
        {
            var change = Vector256<uint>.Zero;
            for (var g = 0; g < 4; g++)
            {
                var bit = 1 << (z >> 3 << 2 | g); if ((looked & bit) == 0) continue; var i = (nuint)(z << 5 | g << 3); var now = Vector256.Create(SeenOnly);
                if (s is not null)
                {
                    var full = Vector256.Create(holds); var two = Bytes(Vector256.LoadUnsafe(ref s.Soaked[0], i) / full) | Bytes(Vector256.LoadUnsafe(ref s.Stain[0], i) / full) << 8; if (two != Vector256<uint>.Zero) stained |= bit;
                    now |= two | Bytes(Vector256.LoadUnsafe(ref s.StainShare[0], i)) << 16;
                }
                change |= now ^ Vector256.LoadUnsafe(ref into, i); now.StoreUnsafe(ref into, i);
            }
            if (change != Vector256<uint>.Zero) { first = Math.Min(first, z); last = z; }
        }
        snap.Stained = (ushort)stained; if (card < 0 || last < 0) return; var at = first * Side; var n = (last - first + 1) * Side; snap.Ground.AsSpan(at, n).CopyTo(new Span<uint>(_gpu!.Soil.Data + card + at, n)); _gpu.Soil.Flush(card + at, n); Sent++;
    }

    private void Wrote(ulong[] cells, int card, int first, int last)
    {
        if (card < 0 || last < 0) return; var at = first * Side; var n = (last - first + 1) * Side; cells.AsSpan(at, n).CopyTo(new Span<ulong>(_gpu!.Coarse.Data + card + at, n)); _gpu.Coarse.Flush(card + at, n); Sent++;
    }

    /// <summary>0..1 as a byte, eight at once: the nearest.</summary>
    private static Vector256<uint> Bytes(Vector256<float> v) => Vector256.Min(Vector256.Max(Vector256.ConvertToInt32(v * 255f + Vector256.Create(0.5f)), Vector256<int>.Zero), Vector256.Create(255)).AsUInt32();

    /// <summary>Eight numbers as half floats (0 to 60,000; below nought or no number: 0), rounded as (Half) rounds. The framework turns them one by one, some 10 ns each.</summary>
    internal static Vector256<uint> Halves(Vector256<float> v)
    {
        v = Vector256.MinNative(Vector256.MaxNative(v, Vector256<float>.Zero), Vector256.Create(60000f)); var bits = v.AsInt32();
        var normal = bits - Vector256.Create((112 << 23) - 0xFFF) + (bits >> 13 & Vector256<int>.One) >> 13; // the exponent moved to a half's, the last 13 bits rounded to the nearest, a tie to the even
        var small = (v + Vector256.Create(0.5f)).AsInt32() - Vector256.Create(0.5f).AsInt32(); // below a half's least full number: adding 0.5 leaves just the bits that count
        return Vector256.ConditionalSelect(Vector256.LessThan(bits, Vector256.Create(113 << 23)), small, normal).AsUInt32();
    }

    /// <summary>Whether a block of 16 m (blocks counted from the map's 0) holds liquid as our side last saw it.</summary>
    public bool Wet(int bx, int bz) => _snaps.TryGetValue(Key(bx >> 1, bz >> 1), out var s) && (s.Lies & 0x33 << ((bz & 1) * 8 + (bx & 1) * 2)) != 0;
}
