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
/// All the fluid that ever fell, as a list (<see cref="StainList"/>). Round the camera it is drawn into three ground-aligned layers that wrap round as the camera moves: only new stamps and newly seen strips are drawn.
/// <see cref="Show"/> then puts the layers on whatever the depth buffer says lies at ground level.
/// </summary>
public sealed unsafe class GoreStains : IOpaquePass, IDisposable
{
    public const int MaxDrawn = 131072;
    private const int Snap = 128, Rects = 32;
    private static readonly (int Size, float Texel)[] Spec = [(3072, 0.025f), (2048, 0.1f), (1024, 0.5f)];

    private sealed class Layer { public required GpuImage Image; public int Size, X0, Z0; public float Texel; public bool Placed; public readonly (int X, int Z, int W, int H)[] Dirty = new (int, int, int, int)[Rects]; public int Count; }

    private readonly GoreGpu _g; private readonly Layer[] _layers; private readonly LiveBuffer<Stamp> _drawn; private readonly VkPipeline _stamp, _clear, _show;
    private readonly StainList _list = new();
    private readonly Stamp[] _new = new Stamp[16384]; private int _newCount; private bool _tooMany;

    public int Kept => _list.Count;
    public int LastDrawn { get; private set; }
    public bool Any => Kept > 0;

    public GoreStains(GoreGpu g)
    {
        _g = g;
        _layers = Spec.Select(s => new Layer { Size = s.Size, Texel = s.Texel, Image = new GpuImage(g.Gpu, s.Size, s.Size, VkFormat.R16G16B16A16SFloat, VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit) }).ToArray();
        g.Gpu.SubmitAndWait(c => { foreach (var l in _layers) { l.Image.Transition(c, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true); var none = new VkClearColorValue(); c.ClearColorImage(l.Image.Image, VkImageLayout.TransferDstOptimal, &none, [l.Image.FullRange]); l.Image.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit); } });
        _drawn = new LiveBuffer<Stamp>(g.Gpu, MaxDrawn); g.Buffer(6, _drawn);
        for (var i = 0; i < 3; i++) g.Image(7 + i, _layers[i].Image.View);
        const VkFormat f = VkFormat.R16G16B16A16SFloat; var gather = new GraphicsOptions(DepthWrite: false, Blend: BlendMode.Gather); var off = new GraphicsOptions(DepthWrite: false);
        _stamp = g.Pipeline("gore_stamp.vert", "gore_stamp.frag", f, VkFormat.Undefined, gather);
        _clear = g.Pipeline("gore_screen.vert", "gore_clear.frag", f, VkFormat.Undefined, off);
        _show = g.Pipeline("gore_screen.vert", "gore_stain.frag", SceneTargets.ColorFormat, SceneTargets.DepthFormat, new GraphicsOptions(DepthWrite: false, DepthCompare: VkCompareOp.Always, Blend: BlendMode.Premultiplied));
    }

    /// <param name="keep">False: too small to remember, it is only drawn now.</param>
    public void Add(in Stamp s, bool keep = true) { if (_newCount < _new.Length) _new[_newCount++] = s; else _tooMany = true; if (keep) _list.Keep(s); }

    /// <summary>A crater was dug: the stained earth there is gone.</summary>
    public void Dig(float x, float z, float radius)
    {
        var gone = _list.Dig(x, z, radius); if (gone <= 0) return;
        var r = radius + gone * 1.3f; foreach (var l in _layers) if (l.Placed) Redraw(l, (int)MathF.Floor((x - r) / l.Texel), (int)MathF.Floor((z - r) / l.Texel), (int)MathF.Ceiling((x + r) / l.Texel), (int)MathF.Ceiling((z + r) / l.Texel));
    }

    // ------------------------------------------------------------------ the layers

    private static void Redraw(Layer l, int x0, int z0, int x1, int z1)
    {
        x0 = Math.Max(x0, l.X0); z0 = Math.Max(z0, l.Z0); x1 = Math.Min(x1, l.X0 + l.Size); z1 = Math.Min(z1, l.Z0 + l.Size); if (x1 <= x0 || z1 <= z0) return;
        // v0.3.11 (gore): one that lies inside another is drawn with it. With no place left it joins the one that grows least: the whole layer was wiped and drawn again then, every
        // stain round the camera in one frame (a barrage digs more than 32 holes), and the drops too small to be remembered were lost everywhere.
        var least = long.MaxValue; var into = -1;
        for (var i = 0; i < l.Count; i++)
        {
            var o = l.Dirty[i]; var more = (Math.Max(x1, o.X + o.W) - Math.Min(x0, o.X)) * (long)(Math.Max(z1, o.Z + o.H) - Math.Min(z0, o.Z)) - o.W * (long)o.H; if (more < least) { least = more; into = i; }
        }
        if (into >= 0 && (l.Count == Rects || least <= 0 || least + l.Dirty[into].W * (long)l.Dirty[into].H <= (x1 - x0) * (long)(z1 - z0)))
        {
            var o = l.Dirty[into]; int a = Math.Min(x0, o.X), b = Math.Min(z0, o.Z); l.Dirty[into] = (a, b, Math.Max(x1, o.X + o.W) - a, Math.Max(z1, o.Z + o.H) - b); return;
        }
        l.Dirty[l.Count++] = (x0, z0, x1 - x0, z1 - z0);
    }

    /// <summary>Slides the layers so the camera's focus (map metres) is near their middle.</summary>
    public void Centre(double x, double z)
    {
        _list.Camera = new Vector2((float)x, (float)z);
        foreach (var l in _layers)
        {
            var nx = (int)Math.Round(x / l.Texel / Snap) * Snap - l.Size / 2; var nz = (int)Math.Round(z / l.Texel / Snap) * Snap - l.Size / 2;
            if (l.Placed && nx == l.X0 && nz == l.Z0) continue;
            int ox = l.X0, oz = l.Z0; l.X0 = nx; l.Z0 = nz;
            if (!l.Placed || Math.Abs(nx - ox) >= l.Size || Math.Abs(nz - oz) >= l.Size) { l.Placed = true; l.Count = 0; Redraw(l, nx, nz, nx + l.Size, nz + l.Size); continue; }
            for (var i = l.Count - 1; i >= 0; i--)
            {
                // v0.3.11 (gore): what waits to be drawn is cut to the ground the layer holds now (the rest has left it, and its place in the image is another's).
                var o = l.Dirty[i]; int x0 = Math.Max(o.X, nx), z0 = Math.Max(o.Z, nz), x1 = Math.Min(o.X + o.W, nx + l.Size), z1 = Math.Min(o.Z + o.H, nz + l.Size);
                if (x1 <= x0 || z1 <= z0) l.Dirty[i] = l.Dirty[--l.Count]; else l.Dirty[i] = (x0, z0, x1 - x0, z1 - z0);
            }
            if (nx > ox) Redraw(l, ox + l.Size, nz, nx + l.Size, nz + l.Size); else if (nx < ox) Redraw(l, nx, nz, ox, nz + l.Size);
            if (nz > oz) Redraw(l, nx, oz + l.Size, nx + l.Size, nz + l.Size); else if (nz < oz) Redraw(l, nx, nz, nx + l.Size, oz);
        }
    }

    public Vector4 Window(int i) { var l = _layers[i]; return new Vector4(l.X0 * l.Texel, l.Z0 * l.Texel, l.Size * l.Texel, l.Texel); }

    public void Record(CommandBuffer c, FrameInfo frame)
    {
        if (_tooMany) { foreach (var l in _layers) { l.Count = 0; if (l.Placed) Redraw(l, l.X0, l.Z0, l.X0 + l.Size, l.Z0 + l.Size); } _tooMany = false; _newCount = 0; }
        LastDrawn = 0; var any = _newCount > 0; foreach (var l in _layers) any |= l.Count > 0; if (!any) return;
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
                var first = at; var d = l.Dirty[r]; var n = _list.Gather(d.X * l.Texel, d.Z * l.Texel, (d.X + d.W) * l.Texel, (d.Z + d.H) * l.Texel, l.Texel * 0.35f, _drawn.Span[first..]); at += n; Pieces(c, l, l.Dirty[r], first, n, true);
            }
            l.Count = 0; c.EndRendering();
            l.Image.Transition(c, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.ColorAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
        }
        _drawn.Flush(0, at); LastDrawn = at; _newCount = 0;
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
