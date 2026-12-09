using Dirtside.Sim;

namespace Dirtside.Liquid;

/// <summary>
/// The liquid as our side last saw it (Build 5, item 14 with item 1; Z5-critic C3): a copy of the rules' tiles, refreshed only in the squares our side watches now. Pools,
/// stains and soaked soil are drawn from this, so a fight nobody of ours watched shows nothing until we look, and a place we watched and left stays as we saw it.
/// Tiles of 32 m as the rules', made when first seen and kept while anything lies in them; nothing allocated once they exist.
/// </summary>
public sealed class LiquidSeen
{
    public const int Side = Sim.Liquid.Side, Cells = Side * Side, Groups = 16; // a tile's watched groups: 8 x 8 cells
    public sealed class Snap
    {
        public int X, Z, Soil = -1; public ushort Looked; public byte Wet; public bool Dirty, Any;
        public readonly float[] Volume = new float[Cells], Share = new float[Cells], Age = new float[Cells];
        public readonly byte[] Soaked = new byte[Cells], Stain = new byte[Cells], StainShare = new byte[Cells];
    }

    private readonly Dictionary<long, Snap> _snaps = new(1024); private readonly Stack<Snap> _spare = new(); private readonly List<Snap> _all = new(1024);
    private readonly Dictionary<long, Sim.Liquid.Tile> _wet = new(1024); private readonly Dictionary<long, Sim.Liquid.SoilTile> _soil = new(1024);
    /// <summary>Tiles kept now; cells written to the card in the last update.</summary>
    public int Kept => _all.Count; public long Written { get; private set; }

    private static long Key(int x, int z) => (long)x << 32 | (uint)z;

    /// <summary>Takes what our side watches now from the rules' copy (between the rules' steps). watched: a point is watched now (null: everything is, a proving ground).
    /// holds: mm of soaked soil (and litres a m2 of stain) that reads as full.</summary>
    public void Update(Sim.Liquid liquid, Func<float, float, bool>? watched, float holds)
    {
        _wet.Clear(); _soil.Clear();
        var wet = liquid.Wet; var soils = liquid.Soils; // by index: a foreach over the list's interface would make an enumerator each step
        for (var k = 0; k < wet.Count; k++) { var t = wet[k]; _wet[Key(t.X, t.Z)] = t; Find(t.X, t.Z, watched); }
        for (var k = 0; k < soils.Count; k++) { var s = soils[k]; _soil[Key(s.X, s.Z)] = s; Find(s.X, s.Z, watched); }
        for (var n = _all.Count - 1; n >= 0; n--)
        {
            var snap = _all[n]; var looked = Look(snap.X, snap.Z, watched); if (looked == 0) continue;
            _wet.TryGetValue(Key(snap.X, snap.Z), out var t); _soil.TryGetValue(Key(snap.X, snap.Z), out var s);
            if (t is null && s is null && !snap.Any) { Free(n); continue; }
            Copy(snap, t, s, looked, holds);
            if (t is null && s is null && !snap.Any) Free(n);
        }
    }

    private Snap? Find(int x, int z, Func<float, float, bool>? watched)
    {
        if (_snaps.TryGetValue(Key(x, z), out var snap)) return snap;
        if (Look(x, z, watched) == 0) return null; // never seen: nothing to keep yet
        snap = _spare.Count > 0 ? _spare.Pop() : new Snap(); snap.X = x; snap.Z = z; snap.Soil = -1; snap.Wet = 0; snap.Any = false; snap.Dirty = true;
        Array.Clear(snap.Volume); Array.Clear(snap.Share); Array.Clear(snap.Age); Array.Clear(snap.Soaked); Array.Clear(snap.Stain); Array.Clear(snap.StainShare);
        _snaps[Key(x, z)] = snap; _all.Add(snap); return snap;
    }

    private void Free(int n) { var snap = _all[n]; _snaps.Remove(Key(snap.X, snap.Z)); _all[n] = _all[^1]; _all.RemoveAt(_all.Count - 1); snap.Dirty = true; snap.Any = false; _spare.Push(snap); _freed.Add((snap.X, snap.Z)); }
    private readonly List<(int X, int Z)> _freed = new(64);

    /// <summary>Which 8 x 8 groups of a tile are watched now, a bit each.</summary>
    private static ushort Look(int tx, int tz, Func<float, float, bool>? watched)
    {
        if (watched is null) return 0xffff; ushort m = 0;
        for (var g = 0; g < Groups; g++) if (watched(tx * Side + (g & 3) * 8 + 4, tz * Side + (g >> 2) * 8 + 4)) m |= (ushort)(1 << g);
        return m;
    }

    private void Copy(Snap snap, Sim.Liquid.Tile? t, Sim.Liquid.SoilTile? s, ushort looked, float holds)
    {
        // Soil changes only when it dries or fades; skip it while nothing new can be seen of it.
        var soilNew = s is null ? snap.Soil != -2 : s.Last != snap.Soil || looked != snap.Looked;
        if (t is null && snap.Wet == 0 && !soilNew && looked == snap.Looked) return;
        for (var g = 0; g < Groups; g++)
        {
            if ((looked >> g & 1) == 0) continue;
            int x0 = (g & 3) * 8, z0 = (g >> 2) * 8;
            for (var z = z0; z < z0 + 8; z++) for (var x = x0; x < x0 + 8; x++)
            {
                var i = z << 5 | x;
                if (t is not null) { snap.Volume[i] = t.Volume[i]; snap.Share[i] = t.Share[i]; snap.Age[i] = t.Age[i]; } else { snap.Volume[i] = 0; snap.Share[i] = 0; snap.Age[i] = 0; }
                if (soilNew)
                {
                    if (s is not null) { snap.Soaked[i] = B(s.Soaked[i] / holds); snap.Stain[i] = B(s.Stain[i] / holds); snap.StainShare[i] = B(s.StainShare[i]); }
                    else { snap.Soaked[i] = 0; snap.Stain[i] = 0; snap.StainShare[i] = 0; }
                }
            }
        }
        snap.Soil = s?.Last ?? -2; snap.Looked = looked; snap.Dirty = true;
        byte wet = 0; var any = false;
        for (var i = 0; i < Cells; i++)
        {
            if (snap.Volume[i] > 0) { wet |= (byte)(1 << (((i >> 5) >> 4) << 1 | (i & 31) >> 4)); any = true; }
            else if (snap.Soaked[i] != 0 || snap.Stain[i] != 0) any = true;
        }
        snap.Wet = wet; snap.Any = any;
    }

    private static byte B(float v) => (byte)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);

    /// <summary>Whether a block of 16 m (blocks counted from the map's 0) holds liquid as our side last saw it.</summary>
    public bool Wet(int bx, int bz) => _snaps.TryGetValue(Key(bx >> 1, bz >> 1), out var s) && (s.Wet >> ((bz & 1) << 1 | bx & 1) & 1) != 0;

    /// <summary>Writes what changed (everything, after the window moved) into the card's coarse window.</summary>
    public void Write(LiquidGpu gpu, bool all)
    {
        long written = 0;
        foreach (var (x, z) in _freed) written += Put(gpu, x, z, null);
        _freed.Clear();
        foreach (var snap in _all) if (all || snap.Dirty) { written += Put(gpu, snap.X, snap.Z, snap); snap.Dirty = false; }
        Written = written;
    }

    private static long Put(LiquidGpu gpu, int tx, int tz, Snap? snap)
    {
        int x0 = tx * Side, z0 = tz * Side; if (!gpu.InCoarse(x0, z0) && !gpu.InCoarse(x0 + Side - 1, z0 + Side - 1)) return 0;
        var coarse = gpu.Coarse.Span; var soil = gpu.Soil.Span; long n = 0;
        for (var z = 0; z < Side; z++) for (var x = 0; x < Side; x++)
        {
            int cx = x0 + x, cz = z0 + z; if (!gpu.InCoarse(cx, cz)) continue; var k = LiquidGpu.CoarseIndex(cx, cz); var i = z << 5 | x;
            if (snap is null) { coarse[k] = 0; soil[k] = 0; n++; continue; }
            coarse[k] = H(snap.Volume[i]) | (ulong)H(snap.Share[i]) << 16 | (ulong)H(snap.Age[i]) << 32;
            soil[k] = snap.Soaked[i] | (uint)snap.Stain[i] << 8 | (uint)snap.StainShare[i] << 16 | 255u << 24; n++;
        }
        // v0.2 (frames): the tile's rows go to the card at the submit (a tile is 32-aligned, so a row of it never wraps)
        if (n > 0) for (var z = 0; z < Side; z++) { var at = LiquidGpu.CoarseIndex(x0, z0 + z); gpu.Coarse.Flush(at, Side); gpu.Soil.Flush(at, Side); }
        return n;
    }

    private static ulong H(float v) => BitConverter.HalfToUInt16Bits((Half)Math.Clamp(v, 0, 60000));
}
