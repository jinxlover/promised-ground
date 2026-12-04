using System.Numerics;
using System.Runtime.InteropServices;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Render;

namespace Dirtside.Gore;

public enum StampKind : byte { Drop, Splat, Smear, Pool, Burst }

/// <summary>One mark of fluid on the ground (32 bytes). Mirrors Stamp in gore_common.glsl.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Stamp
{
    public float X, Z, Radius;
    /// <summary>Seconds since the run began.</summary>
    public float Birth;
    /// <summary>Where it was thrown; the length is how many times longer than wide it is (1 = round).</summary>
    public Vector2 Along;
    /// <summary>Fluid added at its middle (1 = a film nothing shows through).</summary>
    public float Amount;
    /// <summary>Bits 0-2 kind, 3 human, 8-31 chance.</summary>
    public uint Code;
}

/// <summary>
/// All the fluid that ever fell. The truth is a list: at most <see cref="PerCell"/> stamps for every 2 x 2 m of ground (when a cell is
/// full the smallest of a few goes), in a fixed number of cells (the one longest without new blood goes). Round the camera it is drawn
/// into three ground-aligned layers that wrap round as the camera moves: only new stamps and newly seen strips are drawn.
/// <see cref="Show"/> then puts the layers on whatever the depth buffer says lies at ground level.
/// </summary>
public sealed unsafe class GoreStains : IOpaquePass, IDisposable
{
    public const float CellSize = 2f, MaxRadius = 3.5f; public const int PerCell = 32, Cells = 16384, Table = 65536, MaxDrawn = 131072;
    private const int Snap = 128, Rects = 32;
    private static readonly (int Size, float Texel)[] Spec = [(3072, 0.025f), (2048, 0.1f), (1024, 0.5f)];

    private sealed class Layer { public required GpuImage Image; public int Size, X0, Z0; public float Texel; public bool Placed; public readonly (int X, int Z, int W, int H)[] Dirty = new (int, int, int, int)[Rects]; public int Count; }
    private struct Cell { public long Key; public int Count, Table; public float Last; }

    private readonly GoreGpu _g; private readonly Layer[] _layers; private readonly LiveBuffer<Stamp> _drawn; private readonly VkPipeline _stamp, _clear, _show;
    private readonly Stamp[] _list = new Stamp[Cells * PerCell]; private readonly Cell[] _cells = new Cell[Cells]; private readonly int[] _table = new int[Table]; private int _used, _cursor;
    private readonly Stamp[] _new = new Stamp[16384]; private int _newCount; private bool _tooMany;
    private readonly float[] _births = new float[MaxDrawn]; private readonly Stamp[] _sort = new Stamp[MaxDrawn]; private Roll _roll = new(77);
    private Vector2 _camera;

    public int Kept { get; private set; }
    public int LastDrawn { get; private set; }
    public bool Any => Kept > 0;

    public GoreStains(GoreGpu g)
    {
        _g = g; Array.Fill(_table, -1);
        _layers = Spec.Select(s => new Layer { Size = s.Size, Texel = s.Texel, Image = new GpuImage(g.Gpu, s.Size, s.Size, VkFormat.R16G16B16A16SFloat, VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit) }).ToArray();
        g.Gpu.SubmitAndWait(c => { foreach (var l in _layers) { l.Image.Transition(c, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true); var none = new VkClearColorValue(); c.ClearColorImage(l.Image.Image, VkImageLayout.TransferDstOptimal, &none, [l.Image.FullRange]); l.Image.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit); } });
        _drawn = new LiveBuffer<Stamp>(g.Gpu, MaxDrawn); g.Buffer(6, _drawn);
        for (var i = 0; i < 3; i++) g.Image(7 + i, _layers[i].Image.View);
        const VkFormat f = VkFormat.R16G16B16A16SFloat; var gather = new GraphicsOptions(DepthWrite: false, Blend: BlendMode.Gather); var off = new GraphicsOptions(DepthWrite: false);
        _stamp = g.Pipeline("gore_stamp.vert", "gore_stamp.frag", f, VkFormat.Undefined, gather);
        _clear = g.Pipeline("gore_screen.vert", "gore_clear.frag", f, VkFormat.Undefined, off);
        _show = g.Pipeline("gore_screen.vert", "gore_stain.frag", SceneTargets.ColorFormat, SceneTargets.DepthFormat, new GraphicsOptions(DepthWrite: false, DepthCompare: VkCompareOp.Always, Blend: BlendMode.Premultiplied));
    }

    // ------------------------------------------------------------------ the list

    private static long Key(int x, int z) => (long)x << 32 | (uint)z;
    private static int Slot(long key) => (int)((ulong)(key * -7046029254386353131L) >> 48);

    private int Find(long key)
    {
        for (var i = Slot(key); ; i = i + 1 & Table - 1) { var c = _table[i]; if (c < 0) return -1; if (_cells[c].Key == key) return c; }
    }

    private int Make(long key, float time)
    {
        int c;
        if (_used < Cells) c = _used++;
        else
        {
            // Full: the cell longest without new blood among a few goes (far from the camera first).
            c = -1; var worst = float.MaxValue;
            for (var k = 0; k < 24; k++)
            {
                _cursor = (_cursor + 1) % Cells; ref var o = ref _cells[_cursor]; var d = MathF.Abs((int)(o.Key >> 32) * CellSize - _camera.X) + MathF.Abs((int)o.Key * CellSize - _camera.Y);
                var score = o.Last - MathF.Min(d, 600f); if (score < worst) { worst = score; c = _cursor; }
            }
            Kept -= _cells[c].Count; Remove(_cells[c].Table);
        }
        var i = Slot(key); while (_table[i] >= 0) i = i + 1 & Table - 1;
        _table[i] = c; _cells[c] = new Cell { Key = key, Table = i, Last = time }; return c;
    }

    private void Remove(int hole)
    {
        for (var i = hole; ;)
        {
            i = i + 1 & Table - 1; var c = _table[i]; if (c < 0) break; var home = Slot(_cells[c].Key);
            if ((i - home & Table - 1) >= (i - hole & Table - 1)) { _table[hole] = c; _cells[c].Table = hole; hole = i; }
        }
        _table[hole] = -1;
    }

    /// <param name="keep">False: too small to remember, it is only drawn now.</param>
    public void Add(in Stamp s, bool keep = true)
    {
        if (_newCount < _new.Length) _new[_newCount++] = s; else _tooMany = true;
        if (!keep) return;
        var key = Key((int)MathF.Floor(s.X / CellSize), (int)MathF.Floor(s.Z / CellSize)); var c = Find(key); if (c < 0) c = Make(key, s.Birth);
        ref var cell = ref _cells[c]; cell.Last = s.Birth; var at = c * PerCell;
        if (cell.Count < PerCell) { _list[at + cell.Count++] = s; Kept++; return; }
        var pick = 0; var least = float.MaxValue;
        for (var k = 0; k < 6; k++) { var i = _roll.Below(PerCell); ref var o = ref _list[at + i]; var w = o.Radius * o.Radius * o.Amount; if (w < least) { least = w; pick = i; } }
        // What goes leaves its weight to what comes, so a killing ground stays thick.
        ref var old = ref _list[at + pick]; if (s.Radius * s.Radius * s.Amount < least * 0.3f) { old.Amount = MathF.Min(1f, old.Amount + 0.05f); return; }
        old = s;
    }

    /// <summary>A crater was dug: the stained earth there is gone.</summary>
    public void Dig(float x, float z, float radius)
    {
        int a = (int)MathF.Floor((x - radius) / CellSize), b = (int)MathF.Floor((x + radius) / CellSize), n = (int)MathF.Floor((z - radius) / CellSize), m = (int)MathF.Floor((z + radius) / CellSize); var gone = 0f;
        for (var iz = n; iz <= m; iz++) for (var ix = a; ix <= b; ix++)
        {
            var c = Find(Key(ix, iz)); if (c < 0) continue; ref var cell = ref _cells[c];
            for (var i = cell.Count - 1; i >= 0; i--)
            {
                var s = _list[c * PerCell + i]; if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) > radius * radius) continue;
                _list[c * PerCell + i] = _list[c * PerCell + --cell.Count]; Kept--; gone = MathF.Max(gone, s.Radius * MathF.Max(1f, s.Along.Length()));
            }
        }
        if (gone <= 0) return;
        var r = radius + gone * 1.3f;
        foreach (var l in _layers) if (l.Placed) Redraw(l, (int)MathF.Floor((x - r) / l.Texel), (int)MathF.Floor((z - r) / l.Texel), (int)MathF.Ceiling((x + r) / l.Texel), (int)MathF.Ceiling((z + r) / l.Texel));
    }

    // ------------------------------------------------------------------ the layers

    private static void Redraw(Layer l, int x0, int z0, int x1, int z1)
    {
        x0 = Math.Max(x0, l.X0); z0 = Math.Max(z0, l.Z0); x1 = Math.Min(x1, l.X0 + l.Size); z1 = Math.Min(z1, l.Z0 + l.Size); if (x1 <= x0 || z1 <= z0) return;
        if (l.Count == Rects) { l.Dirty[0] = (l.X0, l.Z0, l.Size, l.Size); l.Count = 1; return; }
        l.Dirty[l.Count++] = (x0, z0, x1 - x0, z1 - z0);
    }

    /// <summary>Slides the layers so the camera's focus (map metres) is near their middle.</summary>
    public void Centre(double x, double z)
    {
        _camera = new Vector2((float)x, (float)z);
        foreach (var l in _layers)
        {
            var nx = (int)Math.Round(x / l.Texel / Snap) * Snap - l.Size / 2; var nz = (int)Math.Round(z / l.Texel / Snap) * Snap - l.Size / 2;
            if (l.Placed && nx == l.X0 && nz == l.Z0) continue;
            int ox = l.X0, oz = l.Z0; l.X0 = nx; l.Z0 = nz;
            if (!l.Placed || Math.Abs(nx - ox) >= l.Size || Math.Abs(nz - oz) >= l.Size) { l.Placed = true; l.Count = 0; Redraw(l, nx, nz, nx + l.Size, nz + l.Size); continue; }
            if (nx > ox) Redraw(l, ox + l.Size, nz, nx + l.Size, nz + l.Size); else if (nx < ox) Redraw(l, nx, nz, ox, nz + l.Size);
            if (nz > oz) Redraw(l, nx, oz + l.Size, nx + l.Size, nz + l.Size); else if (nz < oz) Redraw(l, nx, nz, nx + l.Size, oz);
        }
    }

    public Vector4 Window(int i) { var l = _layers[i]; return new Vector4(l.X0 * l.Texel, l.Z0 * l.Texel, l.Size * l.Texel, l.Texel); }

    public void Record(CommandBuffer c, FrameInfo frame)
    {
        if (_tooMany) { foreach (var l in _layers) { l.Count = 0; if (l.Placed) Redraw(l, l.X0, l.Z0, l.X0 + l.Size, l.Z0 + l.Size); } _tooMany = false; _newCount = 0; }
        LastDrawn = 0; if (_newCount == 0 && _layers.All(l => l.Count == 0)) return;
        var at = 0; if (_newCount > 0) { _new.AsSpan(0, _newCount).CopyTo(_drawn.Span); at = _newCount; }
        _g.Bind(c);
        foreach (var l in _layers)
        {
            if (!l.Placed || _newCount == 0 && l.Count == 0) continue;
            l.Image.Transition(c, VkImageLayout.ColorAttachmentOptimal, VkPipelineStageFlags.FragmentShaderBit, VkPipelineStageFlags.ColorAttachmentOutputBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.ColorAttachmentReadBit);
            var attachment = new VkRenderingAttachmentInfo { ImageView = l.Image.View, ImageLayout = VkImageLayout.ColorAttachmentOptimal, LoadOp = VkAttachmentLoadOp.Load, StoreOp = VkAttachmentStoreOp.Store };
            c.BeginRendering(new VkRenderingInfo { RenderArea = new VkRect2D(l.Image.Extent), LayerCount = 1, ColorAttachmentCount = 1, ColorAttachments = &attachment });
            c.SetViewport(0, [new VkViewport { Width = l.Size, Height = l.Size, MinDepth = 0, MaxDepth = 1 }]);
            // New stamps first: the strips that follow are wiped and hold them already.
            if (_newCount > 0) Pieces(c, l, (l.X0, l.Z0, l.Size, l.Size), 0, _newCount, false);
            for (var r = 0; r < l.Count; r++)
            {
                var first = at; var n = Gather(l, l.Dirty[r], first); at += n; Pieces(c, l, l.Dirty[r], first, n, true);
            }
            l.Count = 0; c.EndRendering();
            l.Image.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
        }
        LastDrawn = at; _newCount = 0;
    }

    /// <summary>Remembered stamps that touch the rectangle, oldest first, into the frame's buffer.</summary>
    private int Gather(Layer l, (int X, int Z, int W, int H) r, int first)
    {
        float x0 = r.X * l.Texel - MaxRadius, z0 = r.Z * l.Texel - MaxRadius, x1 = (r.X + r.W) * l.Texel + MaxRadius, z1 = (r.Z + r.H) * l.Texel + MaxRadius; var n = 0; var most = MaxDrawn - first; var least = l.Texel * 0.35f;
        int a = (int)MathF.Floor(x0 / CellSize), b = (int)MathF.Floor(x1 / CellSize), p = (int)MathF.Floor(z0 / CellSize), q = (int)MathF.Floor(z1 / CellSize);
        void Take(int c)
        {
            for (var i = 0; i < _cells[c].Count && n < most; i++)
            {
                ref var s = ref _list[c * PerCell + i]; var reach = s.Radius * MathF.Max(1f, s.Along.Length()) * 1.1f;
                if (s.Radius < least || s.X + reach < x0 + MaxRadius || s.X - reach > x1 - MaxRadius || s.Z + reach < z0 + MaxRadius || s.Z - reach > z1 - MaxRadius) continue;
                _births[n] = s.Birth; _sort[n++] = s;
            }
        }
        if ((long)(b - a + 1) * (q - p + 1) > _used) { for (var c = 0; c < _used; c++) { int cx = (int)(_cells[c].Key >> 32), cz = (int)_cells[c].Key; if (cx >= a && cx <= b && cz >= p && cz <= q) Take(c); } }
        else for (var iz = p; iz <= q; iz++) for (var ix = a; ix <= b; ix++) { var c = Find(Key(ix, iz)); if (c >= 0) Take(c); }
        _births.AsSpan(0, n).Sort(_sort.AsSpan(0, n)); _sort.AsSpan(0, n).CopyTo(_drawn.Span[first..]); return n;
    }

    /// <summary>Draws into one map rectangle of a layer. The image wraps, so it may be up to four pieces of it.</summary>
    private void Pieces(CommandBuffer c, Layer l, (int X, int Z, int W, int H) r, int first, int count, bool wipe)
    {
        for (var tz = (int)MathF.Floor(r.Z / (float)l.Size); tz * l.Size < r.Z + r.H; tz++) for (var tx = (int)MathF.Floor(r.X / (float)l.Size); tx * l.Size < r.X + r.W; tx++)
        {
            int x0 = Math.Max(r.X, tx * l.Size), z0 = Math.Max(r.Z, tz * l.Size), x1 = Math.Min(r.X + r.W, (tx + 1) * l.Size), z1 = Math.Min(r.Z + r.H, (tz + 1) * l.Size); if (x1 <= x0 || z1 <= z0) continue;
            c.SetScissor(0, [new VkRect2D { Offset = new VkOffset2D { X = x0 - tx * l.Size, Y = z0 - tz * l.Size }, Extent = new VkExtent2D(x1 - x0, z1 - z0) }]);
            if (wipe) { c.BindPipeline(VkPipelineBindPoint.Graphics, _clear); c.Draw(3, 1, 0, 0); }
            if (count == 0) continue;
            c.BindPipeline(VkPipelineBindPoint.Graphics, _stamp);
            _g.Push(c, new GorePush { Eye = new Vector4(tx * l.Size * l.Texel, tz * l.Size * l.Texel, l.Size * l.Texel, l.Texel) });
            c.Draw(6, count, 0, first);
        }
    }

    // ------------------------------------------------------------------ on screen

    public void Prepare(in FrameInfo frame) { }

    public void Draw(CommandBuffer c, in FrameInfo frame)
    {
        if (!Any) return;
        c.BindPipeline(VkPipelineBindPoint.Graphics, _show); _g.Bind(c); _g.Push(c, default); c.Draw(3, 1, 0, 0);
    }

    public void Dispose() { foreach (var l in _layers) l.Image.Dispose(); _drawn.Dispose(); }
}
