using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>One square of ground to draw, as ground_common.glsl's Patch reads it (48 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GroundPatch
{
    /// <summary>xy corner (picture metres), z width, w camera distance at which it has become its coarser parent's shape.</summary>
    public Vector4 Place;
    /// <summary>x base layer, y change layer (-1: nothing was ever done here), zw where its corner lies in the base layer (grid steps).</summary>
    public Vector4 Layers;
    /// <summary>xy where its corner lies in the change layer (texels), z change texels a metre, w base grid steps a metre.</summary>
    public Vector4 Change;
}

/// <summary>
/// Chooses the squares of ground a view needs (a quadtree over the map, finer where it looks larger) and keeps their data in texture
/// layers: untouched heights and kinds from <see cref="ILand"/>, worked out on the processor's threads so they are the rules' own
/// numbers, and what was done to the ground, copied from <see cref="Earth"/>'s pages. A change rewrites only the texels it touched.
/// </summary>
public sealed unsafe class GroundTiles : IDisposable
{
    /// <summary>Quads along a square's side; its smallest width in metres; levels up to a 131 km root.</summary>
    public const int Quads = 64, MinSize = 16, TopLevel = 13;
    public const int BaseTexels = 72, BaseBorder = 3;
    /// <summary>A change layer: 256 texels over a square of 64 m or more, and a border so filtering never sees its edge.</summary>
    public const int ChangeCells = 256, ChangeBorder = 4, ChangeTexels = ChangeCells + 2 * ChangeBorder, ChangeMinLevel = 2;
    private const int BaseLayers = 1400, ChangeLayers = 224;
    private const long StagingBytes = 64L << 20;

    public sealed class Node
    {
        public int Level, X, Z; public float Low, High; public float Size; public Vector2 Corner; public Vector3 Min, Max; public GroundPatch Patch; public bool Cut; public float Distance;
        /// <summary>v0.3.8 (shore, G19b): standing water may lie here (ground.frag's river shore, bog or wheel ruts in its untouched land, or anything changed: crater
        /// floors), so GroundPass may draw it with the near shader's traced mirror past the relief's reach.
        /// v0.3.8 (speed back, ground P1): only where the traced mirror can really show: the untouched land's own water (MayHoldWater), or changed ground that is
        /// steep (BaseSteep) or has a change page under or within a metre of it dug deeper than 0.25 m (DeepRise). A footprint or a shallow scrape on flat ground no
        /// longer counts. Set in Prepare once the frame's changes are copied, so it never lags the texels the card reads.</summary>
        public bool Water;
        /// <summary>v0.3.8 (speed back, ground P1): the untouched land's slope here is over SteepSlope somewhere (Steep). Kept apart from Water so a steep square
        /// takes the mirror only where main's drew it: within the relief's reach (GroundPass.Land: every near square had it) or with a change page (main's Water).</summary>
        internal bool BaseSteep;
        internal bool BaseWater; internal ChangeTile? Changed;
    }

    private sealed class BaseTile { public int Layer = -1; public long Used; public float[] Height = null!; public uint[] Kind = null!; public float Low, High; public bool Water, Steep; }
    /// <summary>A change layer. v0.3.8 (speed back, ground P1): Deep holds one bit for each Earth page of the layer's 6 x 6 window (row by row from its corner page) that was ever copied
    /// with a rise under <see cref="DeepRise"/>; never cleared while the layer lives (a filled hole stays marked: only ever too many water squares, never too few).</summary>
    internal sealed class ChangeTile { public int Level, X, Z, Layer; public long Used; public bool Trench; public int X0, Z0, X1 = -1, Z1 = -1; public int SX0, SZ0, SX1 = -1, SZ1 = -1; public ulong Deep; }

    private readonly GpuContext _gpu; private readonly Earth _earth;
    private readonly Dictionary<(int, int, int), BaseTile> _base = []; private readonly Dictionary<(int, int, int), ChangeTile> _change = []; private readonly Dictionary<(int, int, int), (float Low, float High)> _bounds = [];
    private readonly Stack<int> _freeBase = new(Enumerable.Range(0, BaseLayers).Reverse()), _freeChange = new(Enumerable.Range(0, ChangeLayers).Reverse());
    private readonly List<BaseTile> _newBase = []; private readonly List<Node> _nodes = []; private readonly Stack<Node> _pool = new();
    private readonly List<(int X, int Z, int Level, BaseTile Tile)> _missing = [];
    private readonly UploadBuffer _staging; private readonly byte* _mapped; private long _cursor; // v0.2 (frames): copied to the card at the submit, ahead of the frame's copies into the images
    private readonly List<VkBufferImageCopy> _heightCopies = [], _kindCopies = [], _shapeCopies = [], _soilCopies = [];
    private int _seen; private long _frame;

    public GpuImage Heights { get; } public GpuImage Kinds { get; } public GpuImage Shape { get; } public GpuImage Soil { get; }
    /// <summary>The squares chosen for this frame: everything the camera or a shadow map sees.</summary>
    public IReadOnlyList<Node> Nodes => _nodes;
    /// <summary>Grows when a drawn height changed (shadow maps must be drawn again).</summary>
    public long HeightVersion { get; private set; }
    public double OriginX { get; private set; } public double OriginZ { get; private set; }
    /// <summary>A grid step may look this many pixels wide before the ground is split finer.</summary>
    public float StepPixels { get; set; } = 5f;
    public int LastMade { get; private set; } public long LastUploadBytes { get; private set; } public double LastMs { get; private set; }

    public GroundTiles(GpuContext gpu, Earth earth)
    {
        _gpu = gpu; _earth = earth; var usage = VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit;
        Heights = new GpuImage(gpu, BaseTexels, BaseTexels, VkFormat.R32SFloat, usage, layers: BaseLayers, arrayView: true);
        Kinds = new GpuImage(gpu, BaseTexels, BaseTexels, VkFormat.R8G8B8A8UNorm, usage, layers: BaseLayers, arrayView: true);
        Shape = new GpuImage(gpu, ChangeTexels, ChangeTexels, VkFormat.R16G16SFloat, usage, layers: ChangeLayers, arrayView: true);
        Soil = new GpuImage(gpu, ChangeTexels, ChangeTexels, VkFormat.R8G8B8A8UNorm, usage, layers: ChangeLayers, arrayView: true);
        _staging = HostBuffer(gpu, StagingBytes, VkBufferUsageFlags.TransferSrcBit); _mapped = _staging.Data;
        gpu.SubmitAndWait(c => { foreach (var i in new[] { Heights, Kinds, Shape, Soil }) i.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.AllCommandsBit, VkAccessFlags.None, VkAccessFlags.ShaderReadBit, discard: true); });
    }

    /// <summary>v0.2 (frames): a buffer the processor writes (UploadBuffer: its changes reach the card at the submit).</summary>
    internal static UploadBuffer HostBuffer(GpuContext gpu, long bytes, VkBufferUsageFlags usage) => new(gpu, bytes, usage);

    /// <summary>The map point that is (0, 0) in the picture.</summary>
    public void SetOrigin(double x, double z) { if (x != OriginX || z != OriginZ) HeightVersion++; OriginX = x; OriginZ = z; }

    /// <summary>New squares made in one frame, at most (about; stills take all they need).</summary>
    public int Budget { get; set; } = int.MaxValue;
    private readonly HashSet<(int, int, int)> _hold = [];

    private static float SizeOf(int level) => MinSize << level;

    /// <summary>Chooses the squares for this frame and fills the staging buffer with what is missing or changed. Call before recording.</summary>
    /// <param name="frusta">Planes (6 each) of the camera and of every shadow map.</param>
    /// <param name="pixel">Radians a pixel covers.</param>
    public void Prepare(Vector3 eye, float pixel, ReadOnlySpan<Vector4> frusta)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp(); _frame++; _cursor = 0; LastMade = 0; _heightCopies.Clear(); _kindCopies.Clear(); _shapeCopies.Clear(); _soilCopies.Clear();
        foreach (var n in _nodes) _pool.Push(n);
        _nodes.Clear(); _missing.Clear(); _hold.Clear(); TakeChanges();
        // A fast camera meets more new squares than one frame should make: then some are drawn as their coarser parent for a frame or a few.
        for (var pass = 0; ; pass++)
        {
            Visit(TopLevel, -1, -1, eye, pixel, frusta, -90, 420); Visit(TopLevel, 0, -1, eye, pixel, frusta, -90, 420); Visit(TopLevel, -1, 0, eye, pixel, frusta, -90, 420); Visit(TopLevel, 0, 0, eye, pixel, frusta, -90, 420);
            if (_missing.Count <= Budget || pass == 3) break;
            foreach (var m in _missing) if (m.Level < 6 && !_hold.Contains((m.Level + 1, m.X >> 1, m.Z >> 1))) _hold.Add((m.Level + 1, m.X >> 1, m.Z >> 1));
            foreach (var n in _nodes) _pool.Push(n); _nodes.Clear(); _missing.Clear();
        }
        for (var i = 0; i < _missing.Count; i++) { var m = _missing[i]; if (_freeBase.Count == 0) DropBase(); _base[(m.Level, m.X, m.Z)] = m.Tile = new BaseTile { Layer = _freeBase.Pop(), Used = _frame }; _missing[i] = m; }

        if (_missing.Count > 0)
        {
            LastMade = _missing.Count; MakeMissing();
            foreach (var (x, z, level, tile) in _missing) { _bounds[(level, x, z)] = (tile.Low, tile.High); PutBase(tile); }
        }
        foreach (var n in _nodes) Finish(n);
        foreach (var t in _change.Values)
        {
            // Footprints come by the hundred every tick, all over: each layer takes its collected ones every sixteenth frame.
            if (t.SX1 >= t.SX0 && (_frame + t.Layer) % 16 == 0) { Grow(ref t.X0, ref t.Z0, ref t.X1, ref t.Z1, t.SX0, t.SZ0, t.SX1, t.SZ1); t.SX0 = t.SZ0 = 0; t.SX1 = t.SZ1 = -1; }
            if (t.X1 >= t.X0) PutChange(t);
        }
        foreach (var n in _nodes) n.Water = n.BaseWater || n.Changed is { } c && (n.BaseSteep || DeepNear(n, c)); // v0.3.8 (speed back, ground P1): after the copies, as the card will read them
        if (_cursor > 0) _staging.Flush(_cursor);
        LastUploadBytes = _cursor; LastMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private void Visit(int level, int x, int z, Vector3 eye, float pixel, ReadOnlySpan<Vector4> frusta, float low, float high)
    {
        var size = SizeOf(level); var cx = (float)((double)x * size - OriginX); var cz = (float)((double)z * size - OriginZ);
        if (size <= 2048)
        {
            if (!_bounds.TryGetValue((level, x, z), out var b)) _bounds[(level, x, z)] = b = Feel(level, x, z);
            (low, high) = (b.Low - 0.5f, b.High + 0.5f);
        }
        var min = new Vector3(cx, low - 6, cz); var max = new Vector3(cx + size, high + 6, cz + size); var camera = BoxVisible(frusta[..6], min, max); var seen = camera;
        for (var f = 6; f < frusta.Length && !seen; f += 6) seen = BoxVisible(frusta.Slice(f, 6), min, max);
        if (!seen) return;
        var d = Vector3.Distance(eye, Vector3.Clamp(eye, min, max));
        // A square is fine enough where even its nearest point sees grid steps under StepPixels.
        // What only throws shadows into the picture may be coarser.
        if (level > 0 && d < Range(level - 1, pixel) * (camera ? 1f : 0.45f) && (_hold.Count == 0 || !_hold.Contains((level, x, z))))
        {
            for (var i = 0; i < 4; i++) Visit(level - 1, x * 2 + (i & 1), z * 2 + (i >> 1), eye, pixel, frusta, low, high);
            return;
        }
        var n = _pool.Count > 0 ? _pool.Pop() : new Node(); n.Level = level; n.X = x; n.Z = z; n.Size = size; n.Corner = new Vector2(cx, cz); n.Min = min; n.Max = max; n.Distance = d; n.Patch.Place = new Vector4(cx, cz, size, level == TopLevel ? 1e9f : Range(level, pixel));
        if (_base.TryGetValue((level, x, z), out var tile)) tile.Used = _frame; else _missing.Add((x, z, level, null!));
        _nodes.Add(n);
    }

    /// <summary>Roughly how low and high a square reaches, from sixteen points, until its real data says so.</summary>
    private (float, float) Feel(int level, int x, int z)
    {
        var size = (double)SizeOf(level); float low = float.MaxValue, high = float.MinValue;
        for (var j = 0; j < 4; j++) for (var i = 0; i < 4; i++) { var h = _earth.Land.Height((x + i / 3.0) * size, (z + j / 3.0) * size); low = Math.Min(low, h); high = Math.Max(high, h); }
        var spare = (float)size * 0.07f + 0.5f; return (low - spare, high + spare);
    }

    /// <summary>Beyond this distance a square of this level is drawn as its parent.</summary>
    private float Range(int level, float pixel) => 2 * SizeOf(level) / Quads / (StepPixels * pixel);

    private void Finish(Node n)
    {
        var b = _base[(n.Level, n.X, n.Z)]; n.Patch.Layers = new Vector4(b.Layer, -1, 0, 0); n.Patch.Change = new Vector4(0, 0, 0, Quads / n.Size); n.Cut = false; n.BaseWater = b.Water; n.BaseSteep = b.Steep; n.Changed = null;
        var cl = Math.Max(n.Level, ChangeMinLevel); var shift = cl - n.Level; int tx = n.X >> shift, tz = n.Z >> shift;
        if (ChangeAt(cl, tx, tz) is not { } t) return;
        var scale = ChangeCells / SizeOf(cl); n.Patch.Layers.Y = t.Layer; n.Cut = t.Trench; n.Changed = t; // v0.3.8 (shore): changed ground may hold crater water (speed back P1: where dug deep, DeepNear)
        n.Patch.Change = new Vector4((n.X - (tx << shift)) * n.Size * scale + ChangeBorder, (n.Z - (tz << shift)) * n.Size * scale + ChangeBorder, scale, Quads / n.Size);
    }

    // ------------------------------------------------------------------------------------------------ untouched land

    /// <summary>Works out the missing squares row by row on all threads, so one new square while panning costs a fraction of a millisecond.</summary>
    private void MakeMissing()
    {
        foreach (var (_, _, _, t) in _missing) { t.Height = _spareHeights.Count > 0 ? _spareHeights.Pop() : new float[BaseTexels * BaseTexels]; t.Kind = _spareKinds.Count > 0 ? _spareKinds.Pop() : new uint[BaseTexels * BaseTexels]; }
        Parallel.For(0, _missing.Count * (BaseTexels / 4), row =>
        {
            var (x, z, level, t) = _missing[row / (BaseTexels / 4)]; var first = row % (BaseTexels / 4) * 4; var step = (double)SizeOf(level) / Quads; double x0 = (double)x * SizeOf(level), z0 = (double)z * SizeOf(level);
            for (var j = first; j < first + 4; j++) for (var i = 0; i < BaseTexels; i++) { t.Height[j * BaseTexels + i] = _earth.Land.Sample(x0 + (i - BaseBorder) * step, z0 + (j - BaseBorder) * step, out var kind); t.Kind[j * BaseTexels + i] = kind.Pack(); }
        });
        foreach (var (_, _, level, t) in _missing) { t.Low = float.MaxValue; t.High = float.MinValue; foreach (var h in t.Height) { t.Low = Math.Min(t.Low, h); t.High = Math.Max(t.High, h); } t.Water = MayHoldWater(t.Kind); t.Steep = Steep(t.Height, SizeOf(level) / Quads); }
    }

    /// <summary>v0.3.8 (speed back, ground P1): the untouched land's slope (as ground.vert makes it, over one grid step and over two) over <see cref="SteepSlope"/>
    /// anywhere on the square. ground.frag's standing water is held by its crater term only on flat ground (flatGround: 1 below a slope of 0.10, 0 from 0.22); where
    /// that falls toward 0 the water term no longer forbids water, so such a square may show it whatever was dug there (see <see cref="DeepRise"/>). A pixel's slope
    /// lies between its corners', so their largest is its bound.</summary>
    private static bool Steep(float[] height, float step)
    {
        float near = SteepSlope * 2 * step, wide = SteepSlope * 4 * step; near *= near; wide *= wide;
        for (var j = BaseBorder; j <= BaseBorder + Quads; j++) for (var i = BaseBorder; i <= BaseBorder + Quads; i++)
        {
            var o = j * BaseTexels + i;
            float nx = height[o + 1] - height[o - 1], nz = height[o + BaseTexels] - height[o - BaseTexels], wx = height[o + 2] - height[o - 2], wz = height[o + 2 * BaseTexels] - height[o - 2 * BaseTexels];
            if (nx * nx + nz * nz > near || wx * wx + wz * wz > wide) return true;
        }
        return false;
    }

    /// <summary>v0.3.8 (speed back, ground P1): the bounds that decide which squares may show the traced mirror (GroundPass draws only those with the mirror's shader).
    /// The mirror needs puddle over 0.3 with a pixel under 0.12 m (ground.frag 'traced'), so deep over about 0.11, so stand over about -0.09 (its noise adds at most
    /// 0.235, its -0.04 and the clods' height only take away): the crater term hole = (-sunk - level) * 4 * flatGround must be over about -0.09. level is at least
    /// 0.42 and sunk is never below rise. Where every rise is -0.25 or more and every slope 0.12 or less (flatGround 0.93 or more), hole is at most -0.63: no mirror.
    /// The bog, ruts and river shore come from the land's kinds (MayHoldWater). If ground.frag's standing water changes, change these with it.</summary>
    private const float SteepSlope = 0.12f; private const uint DeepRise = 0x3400; // half-float bits of 0.25 m

    /// <summary>v0.3.8 (speed back, ground P1): whether a page dug deeper than <see cref="DeepRise"/> lies under the node's square grown by a metre (two change texels at
    /// the least, for the linear reads at its edges).</summary>
    private static bool DeepNear(Node n, ChangeTile t)
    {
        if (t.Deep == 0) return false;
        var cl = Math.Max(n.Level, ChangeMinLevel); var shift = cl - n.Level; var cells = ChangeCells >> shift; var grow = Math.Max((int)MathF.Ceiling(ChangeCells / SizeOf(cl)), 2);
        int x0 = t.X * 4 - 1, z0 = t.Z * 4 - 1;
        int px0 = Math.Max((n.X * cells - grow) >> 6, x0), px1 = Math.Min((n.X * cells + cells - 1 + grow) >> 6, x0 + 5), pz0 = Math.Max((n.Z * cells - grow) >> 6, z0), pz1 = Math.Min((n.Z * cells + cells - 1 + grow) >> 6, z0 + 5);
        for (var pz = pz0; pz <= pz1; pz++) for (var px = px0; px <= px1; px++) if ((t.Deep >> ((pz - z0) * 6 + px - x0) & 1) != 0) return true;
        return false;
    }

    /// <summary>v0.3.8 (speed back, ground P1): a rise (the low half of Earth.PackShape) under -<see cref="DeepRise"/> anywhere in these cells.</summary>
    private static bool AnyDeep(ReadOnlySpan<uint> shape)
    {
        foreach (var s in shape) if ((s & 0x8000) != 0 && (s & 0x7FFF) > DeepRise) return true;
        return false;
    }
    /// <summary>v0.3.8 (shore, G19b): whether ground.frag can show standing water anywhere on this untouched land, kept wide of its own thresholds so no water square is
    /// missed: the river shore needs water over about 0.46 (taken from 0.35), bog wet over about 0.17 (from 0.1), wheel ruts road over about 0.7 (from 0.5).
    /// Bytes as <see cref="Dirtside.Sim.Earth.LandKind.Pack"/> packs them.</summary>
    private static bool MayHoldWater(uint[] kinds)
    {
        foreach (var k in kinds) if ((k & 0xFF) >= 128 || (k >> 8 & 0xFF) >= 90 || (k >> 16 & 0xFF) >= 26) return true;
        return false;
    }
    private readonly Stack<float[]> _spareHeights = new(); private readonly Stack<uint[]> _spareKinds = new();

    private void DropBase()
    {
        // Throw out the quarter longest unused; a layer used by this very frame stays.
        foreach (var k in _base.Where(p => p.Value.Used < _frame).OrderBy(p => p.Value.Used).Take(BaseLayers / 4).Select(p => p.Key).ToList()) { _freeBase.Push(_base[k].Layer); _base.Remove(k); }
        if (_freeBase.Count == 0) throw new InvalidOperationException($"This view needs more than {BaseLayers} squares of ground.");
    }

    private void PutBase(BaseTile t)
    {
        const int bytes = BaseTexels * BaseTexels * 4; if (_cursor + bytes * 2 > StagingBytes) throw new InvalidOperationException("Ground staging buffer full.");
        fixed (float* h = t.Height) System.Buffer.MemoryCopy(h, _mapped + _cursor, bytes, bytes);
        _heightCopies.Add(Copy(_cursor, BaseTexels, t.Layer, 0, 0, BaseTexels, BaseTexels)); _cursor += bytes;
        fixed (uint* k = t.Kind) System.Buffer.MemoryCopy(k, _mapped + _cursor, bytes, bytes);
        _kindCopies.Add(Copy(_cursor, BaseTexels, t.Layer, 0, 0, BaseTexels, BaseTexels)); _cursor += bytes; if (_spareHeights.Count < 64) { _spareHeights.Push(t.Height); _spareKinds.Push(t.Kind); } t.Height = null!; t.Kind = null!;
    }

    // ------------------------------------------------------------------------------------------------ what was done to it

    private ChangeTile? ChangeAt(int level, int x, int z)
    {
        if (_change.TryGetValue((level, x, z), out var t)) { t.Used = _frame; return t; }
        // Cells of a change layer are Earth's pages of level - 2: the same 4 texels a grid step at every distance.
        var pl = level - ChangeMinLevel; if (pl >= Earth.Levels) return null; var any = false; var trench = false;
        for (var j = -1; j <= 4; j++) for (var i = -1; i <= 4; i++) if (_earth.PageAt(pl, x * 4 + i, z * 4 + j) is { } p) { any = true; trench |= p.Trench; }
        if (!any) return null;
        if (_freeChange.Count == 0)
        {
            foreach (var k in _change.Where(p => p.Value.Used < _frame).OrderBy(p => p.Value.Used).Take(ChangeLayers / 4).Select(p => p.Key).ToList()) { _freeChange.Push(_change[k].Layer); _change.Remove(k); }
            if (_freeChange.Count == 0) return null;                              // more changed squares in view than layers: the farthest stay untouched
        }
        t = new ChangeTile { Level = level, X = x, Z = z, Layer = _freeChange.Pop(), Used = _frame, Trench = trench, X1 = ChangeTexels - 1, Z1 = ChangeTexels - 1 }; _change[(level, x, z)] = t; return t;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)] private void TakeChanges()
    {
        var all = _earth.Changes; if (_seen == all.Count) return;
        for (; _seen < all.Count; _seen++)
        {
            var c = all[_seen]; if (c.Height) HeightVersion++;
            foreach (var t in _change.Values)
            {
                var size = SizeOf(t.Level); var scale = ChangeCells / size; double x0 = (double)t.X * size, z0 = (double)t.Z * size;
                var ax = (int)Math.Floor((c.X0 - x0) * scale) + ChangeBorder; var bx = (int)Math.Ceiling((c.X1 - x0) * scale) + ChangeBorder; var az = (int)Math.Floor((c.Z0 - z0) * scale) + ChangeBorder; var bz = (int)Math.Ceiling((c.Z1 - z0) * scale) + ChangeBorder;
                if (bx < 0 || bz < 0 || ax >= ChangeTexels || az >= ChangeTexels) continue;
                ax = Math.Max(ax, 0); az = Math.Max(az, 0); bx = Math.Min(bx, ChangeTexels - 1); bz = Math.Min(bz, ChangeTexels - 1); t.Trench |= c.Trench;
                if (c.Height) Grow(ref t.X0, ref t.Z0, ref t.X1, ref t.Z1, ax, az, bx, bz); else Grow(ref t.SX0, ref t.SZ0, ref t.SX1, ref t.SZ1, ax, az, bx, bz);
            }
        }
    }

    private static void Grow(ref int x0, ref int z0, ref int x1, ref int z1, int ax, int az, int bx, int bz)
    {
        if (x1 < x0) (x0, z0, x1, z1) = (ax, az, bx, bz); else (x0, z0, x1, z1) = (Math.Min(x0, ax), Math.Min(z0, az), Math.Max(x1, bx), Math.Max(z1, bz));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)] private void PutChange(ChangeTile t)
    {
        int w = t.X1 - t.X0 + 1, h = t.Z1 - t.Z0 + 1; long bytes = (long)w * h * 4; if (_cursor + bytes * 2 > StagingBytes) return;      // the rest goes with the next frame
        var shape = (uint*)(_mapped + _cursor); var soil = (uint*)(_mapped + _cursor + bytes); int pl = t.Level - ChangeMinLevel, gx = t.X * ChangeCells - ChangeBorder + t.X0, gz = t.Z * ChangeCells - ChangeBorder + t.Z0;
        for (var pz = gz >> 6; pz <= (gz + h - 1) >> 6; pz++) for (var px = gx >> 6; px <= (gx + w - 1) >> 6; px++)
        {
            var page = _earth.PageAt(pl, px, pz); int ax = Math.Max(gx, px << 6), bx = Math.Min(gx + w, (px << 6) + 64), az = Math.Max(gz, pz << 6), bz = Math.Min(gz + h, (pz << 6) + 64), n = bx - ax;
            var deep = 1UL << ((pz - (t.Z * 4 - 1)) * 6 + px - (t.X * 4 - 1));
            for (var z = az; z < bz; z++)
            {
                var to = (z - gz) * w + ax - gx;
                if (page is null) { new Span<uint>(shape + to, n).Fill(Earth.Untouched); new Span<uint>(soil + to, n).Clear(); continue; }
                var from = (z & 63) * 64 + (ax & 63); page.Shape.AsSpan(from, n).CopyTo(new Span<uint>(shape + to, n)); page.Soil.AsSpan(from, n).CopyTo(new Span<uint>(soil + to, n));
                if ((t.Deep & deep) == 0 && AnyDeep(page.Shape.AsSpan(from, n))) t.Deep |= deep; // v0.3.8 (speed back, ground P1)
            }
        }
        _shapeCopies.Add(Copy(_cursor, w, t.Layer, t.X0, t.Z0, w, h)); _soilCopies.Add(Copy(_cursor + bytes, w, t.Layer, t.X0, t.Z0, w, h)); _cursor += bytes * 2; t.X0 = t.Z0 = 0; t.X1 = t.Z1 = -1;
    }

    private static VkBufferImageCopy Copy(long at, int row, int layer, int x, int z, int w, int h) => new()
    {
        BufferOffset = new ByteSize64((ulong)at), BufferRowLength = row, BufferImageHeight = 0,
        ImageSubresource = new VkImageSubresourceLayers { AspectMask = VkImageAspectFlags.ColorBit, MipLevel = 0, BaseArrayLayer = layer, LayerCount = 1 },
        ImageOffset = new VkOffset3D { X = x, Y = z, Z = 0 }, ImageExtent = new VkExtent3D { Width = w, Height = h, Depth = 1 },
    };

    /// <summary>Records the copies <see cref="Prepare"/> made ready (first in the frame).</summary>
    public void Record(CommandBuffer commands)
    {
        Send(commands, Heights, _heightCopies); Send(commands, Kinds, _kindCopies); Send(commands, Shape, _shapeCopies); Send(commands, Soil, _soilCopies);
    }

    private void Send(CommandBuffer commands, GpuImage image, List<VkBufferImageCopy> copies)
    {
        if (copies.Count == 0) return; var readers = VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit;
        image.Transition(commands, VkImageLayout.TransferDstOptimal, readers, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        commands.CopyBufferToImage(_staging.Buffer, image.Image, VkImageLayout.TransferDstOptimal, CollectionsMarshal.AsSpan(copies));
        image.Transition(commands, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, readers, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public static bool BoxVisible(ReadOnlySpan<Vector4> planes, Vector3 min, Vector3 max)
    {
        foreach (var p in planes) if (p.X * (p.X > 0 ? max.X : min.X) + p.Y * (p.Y > 0 ? max.Y : min.Y) + p.Z * (p.Z > 0 ? max.Z : min.Z) + p.W < 0) return false;
        return true;
    }

    public void Dispose()
    {
        _staging?.Dispose();
        Heights?.Dispose(); Kinds?.Dispose(); Shape?.Dispose(); Soil?.Dispose();
    }
}
