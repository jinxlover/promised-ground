using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Play;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Places;

/// <summary>One ghost box (80 bytes; ghost_box.vert names the fields). At: middle of its foot in picture metres, w yaw. Half: half width, height, half depth.
/// Colour: its own colour. Tint: the ghost's colour, a its strength. Info: x built (0: not started), y height of the whole, z seed, w picture height below which it stands built.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GhostBox { public Vector4 At, Half, Colour, Tint, Info; }

/// <summary>One ghost of a place model (48 bytes; ghost.vert). Place: xyz picture metres, w yaw. Tint as <see cref="GhostBox.Tint"/>. Info: x built, y model height, z seed, w size.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GhostModelItem { public Vector4 Place, Tint, Info; }

/// <summary>What the hand holds this frame (Build 5, item 9): <see cref="WarBar"/> writes it, <see cref="PlacesPart"/> turns it into ghosts. Fixed room, nothing made each frame.
/// Kind: the war's building kind (<see cref="Dirtside.Sim.BuildingInfo.Number"/>). A line goes from X, Z to ToX, ToZ; anything else stands at X, Z facing Yaw.</summary>
public static class GhostHand
{
    public enum Look : byte { Good, Refused, Waiting }
    public struct Item { public int Kind; public float X, Z, ToX, ToZ, Yaw; public Look State; }
    public const int Most = 256;
    public static readonly Item[] Items = new Item[Most];
    public static int Count;
    /// <summary>Where our base lies (the ship): a trench's spoil heap goes on the side toward it. Written by <see cref="PlacesPart"/>.</summary>
    public static Vector2 Base;
    public static void Clear() { Count = 0; StripGhost.Clear(); /* v0.3.10 (v0310-hand) */ }
    public static void Add(int kind, float x, float z, float toX, float toZ, float yaw, Look state) { if (Count < Most) Items[Count++] = new Item { Kind = kind, X = x, Z = z, ToX = toX, ToZ = toZ, Yaw = yaw, State = state }; }
}

/// <summary>The ghosts of one frame, before they go to the card: boxes, and items for each place model. Grows only when it is fuller than ever before; cleared each frame.</summary>
public sealed class GhostBatch
{
    private GhostBox[] _boxes = new GhostBox[1024]; private GhostModelItem[][] _items = []; private int[] _counts = [];
    public int Boxes { get; private set; }
    public int Models => _counts.Length;
    public ReadOnlySpan<GhostBox> BoxSpan => _boxes.AsSpan(0, Boxes);
    public ReadOnlySpan<GhostModelItem> ItemsOf(int model) => _items[model].AsSpan(0, _counts[model]);
    public int Count(int model) => _counts[model];
    public int Items { get { var n = 0; foreach (var c in _counts) n += c; return n; } }

    /// <summary>Makes room for one more model (once, when it is first needed).</summary>
    public int AddModel() { var i = _counts.Length; Array.Resize(ref _items, i + 1); Array.Resize(ref _counts, i + 1); _items[i] = new GhostModelItem[16]; return i; }
    public void Clear() { Boxes = 0; Array.Clear(_counts); }
    public void Add(in GhostBox box) { if (Boxes == _boxes.Length) Array.Resize(ref _boxes, Boxes * 2); _boxes[Boxes++] = box; }
    public void Add(int model, in GhostModelItem item) { ref var a = ref _items[model]; ref var n = ref _counts[model]; if (n == a.Length) Array.Resize(ref a, n * 2); a[n++] = item; }

    /// <summary>Every box of a lot (as WarYard built it, relative to the lot), placed in the picture and tinted. cutY: picture height below which it is built already (only while rising).</summary>
    public void AddLot(BoxLot lot, double originX, double originZ, Vector4 tint, float built, float seed)
    {
        var at = new Vector4((float)(lot.X - originX), lot.Y, (float)(lot.Z - originZ), 0); var cut = lot.Y + MathF.Max(0.15f, built * lot.Height);
        foreach (ref readonly var b in CollectionsMarshal.AsSpan(lot.Boxes)) Add(new GhostBox { At = b.At + at, Half = b.Half with { W = 0 }, Colour = b.Colour with { W = 0 }, Tint = tint, Info = new Vector4(built, lot.Height, seed, cut) });
    }
}

/// <summary>
/// Build 5, item 9 (X 9.6): the ghosts. What the hand holds, and what is ordered but not yet built, drawn as itself (the place model, or WarYard's stand-in boxes) see-through:
/// the model's own light and dark lit by the sun, mixed toward its tint (green: it may go there; red: it may not; amber: it waits for goods; pale: ordered), a bright rim,
/// a faint band rising through it, and only a faint outline where the land or a building stands in front. Drawn in the renderer's Overlay list, after TAA and the grade,
/// so a ghost that follows the mouse never smears. Two steps a ghost: its own depth first (only its nearest surface shows), then its colour where that depth is equal.
/// Casts no shadow, writes no depth of the scene. Tints and strengths: data/interface.json "ghost".
/// </summary>
public sealed unsafe class GhostPass : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Matrix4x4 ViewProj; public Vector4 Camera, Sun, Screen, Look; } // 128 bytes: what every card promises
    private sealed class Model(GpuBuffer vertices, GpuBuffer indices, int count, float height) { public readonly GpuBuffer Vertices = vertices, Indices = indices; public readonly int Count = count; public readonly float Height = height; }

    private readonly GpuContext _gpu; private readonly FrameRenderer _renderer; private readonly DescriptorSets _set; private readonly VkSampler _sampler; private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _modelDepth, _modelColour, _boxDepth, _boxColour; private readonly UploadBuffer _instances; private readonly List<Model> _models = [];
    private GpuImage? _depth;

    public GhostBatch Batch { get; } = new();
    /// <summary>Ghost boxes and model items drawn last frame.</summary>
    public int LastDrawn { get; private set; }
    /// <summary>The method the renderer's Overlay list calls (made once, so nothing is made each frame).</summary>
    public Action<CommandBuffer, FrameInfo> Recorder { get; }

    public GhostPass(GpuContext gpu, FrameRenderer renderer)
    {
        _gpu = gpu; _renderer = renderer; _instances = new UploadBuffer(gpu, VkBufferUsageFlags.VertexBufferBit); _sampler = Sync.CreateSampler(gpu, VkFilter.Nearest);
        _set = new DescriptorSets(gpu, [new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit)]); _set.WriteSampled(0, 0, renderer.Scene.DepthView, _sampler, SceneTargets.DepthReadLayout);
        var push = new VkPushConstantRange { StageFlags = Stages, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }; _layout = gpu.Device.CreatePipelineLayout([_set.Layout], [push], null);
        var model = new VertexInput(2, 9).AddBinding(0, ByteSize.Of<PlaceVertex>(), VkVertexInputRate.Vertex).AddBinding(1, ByteSize.Of<GhostModelItem>(), VkVertexInputRate.Instance)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, (ByteSize)0).AddAttribute(1, 0, VkFormat.R16G16SFloat, (ByteSize)12).AddAttribute(2, 0, VkFormat.R8G8B8A8SNorm, (ByteSize)16)
            .AddAttribute(3, 0, VkFormat.R8G8B8A8SNorm, (ByteSize)20).AddAttribute(4, 0, VkFormat.R8G8B8A8UNorm, (ByteSize)24).AddAttribute(5, 0, VkFormat.R8G8B8A8UInt, (ByteSize)28);
        for (var i = 0; i < 3; i++) model = model.AddAttribute(6 + i, 1, VkFormat.R32G32B32A32SFloat, (ByteSize)(i * 16));
        var box = new VertexInput(1, 5).AddBinding(0, ByteSize.Of<GhostBox>(), VkVertexInputRate.Instance); for (var i = 0; i < 5; i++) box = box.AddAttribute(i, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)(i * 16));
        // Both steps blend premultiplied; the depth step writes colour 0 (nothing). Reversed Z: nearer is larger.
        var depth = new GraphicsOptions(DepthWrite: true, DepthCompare: VkCompareOp.GreaterOrEqual, Blend: BlendMode.Premultiplied); var colour = new GraphicsOptions(DepthWrite: false, DepthCompare: VkCompareOp.Equal, Blend: BlendMode.Premultiplied);
        _modelDepth = Pipelines.CreateGraphics(gpu, _layout, "ghost.vert", "ghost.frag", model, OffscreenTarget.Format, VkFormat.D32SFloat, VkCullModeFlags.None, depth);
        _modelColour = Pipelines.CreateGraphics(gpu, _layout, "ghost.vert", "ghost.frag", model, OffscreenTarget.Format, VkFormat.D32SFloat, VkCullModeFlags.None, colour);
        _boxDepth = Pipelines.CreateGraphics(gpu, _layout, "ghost_box.vert", "ghost.frag", box, OffscreenTarget.Format, VkFormat.D32SFloat, VkCullModeFlags.None, depth);
        _boxColour = Pipelines.CreateGraphics(gpu, _layout, "ghost_box.vert", "ghost.frag", box, OffscreenTarget.Format, VkFormat.D32SFloat, VkCullModeFlags.None, colour);
        Recorder = Record;
    }

    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;

    /// <summary>Uploads a place model's nearest level for ghosts; the answer is its number in <see cref="Batch"/>.</summary>
    public int Add(PlaceModel m)
    {
        var l = m.Levels[0]; _models.Add(new Model(GpuBuffer.CreateStatic<PlaceVertex>(_gpu, l.Vertices, VkBufferUsageFlags.VertexBufferBit), GpuBuffer.CreateStatic<uint>(_gpu, l.Indices, VkBufferUsageFlags.IndexBufferBit), l.Indices.Length, m.Max.Y));
        var i = Batch.AddModel(); return i;
    }

    /// <summary>Records the ghosts into the finished picture (the renderer's Overlay list).</summary>
    public void Record(CommandBuffer commands, FrameInfo frame)
    {
        var b = Batch; var items = b.Items; LastDrawn = b.Boxes + items; if (LastDrawn == 0) return;
        var output = _renderer.Output;
        if (_depth is null || _depth.Width != output.Width || _depth.Height != output.Height) { _depth?.Dispose(); _depth = new GpuImage(_gpu, output.Width, output.Height, VkFormat.D32SFloat, VkImageUsageFlags.DepthStencilAttachmentBit); }
        var bytes = (long)b.Boxes * sizeof(GhostBox) + (long)items * sizeof(GhostModelItem); _instances.Ensure(Math.Max(256, bytes));
        var at = _instances.Data; var boxAt = 0L; b.BoxSpan.CopyTo(new Span<GhostBox>(at, b.Boxes)); var next = (long)b.Boxes * sizeof(GhostBox);
        Span<long> modelAt = stackalloc long[Math.Max(1, b.Models)];
        for (var m = 0; m < b.Models; m++) { modelAt[m] = next; var s = b.ItemsOf(m); s.CopyTo(new Span<GhostModelItem>(at + next, s.Length)); next += (long)s.Length * sizeof(GhostModelItem); }
        _instances.Flush(next);

        // The finished picture back into a drawing target; the ghosts' own depth, cleared.
        commands.PipelineBarrier(VkPipelineStageFlags.TransferBit | VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.ColorAttachmentOutputBit, VkDependencyFlags.None, [], [],
            [new VkImageMemoryBarrier { SrcAccessMask = VkAccessFlags.ColorAttachmentWriteBit | VkAccessFlags.TransferReadBit, DstAccessMask = VkAccessFlags.ColorAttachmentReadBit | VkAccessFlags.ColorAttachmentWriteBit, OldLayout = VkImageLayout.TransferSrcOptimal,
                NewLayout = VkImageLayout.ColorAttachmentOptimal, SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, Image = output.Image, SubresourceRange = Subresources.Single(VkImageAspectFlags.ColorBit) }]);
        _depth.Transition(commands, VkImageLayout.DepthStencilAttachmentOptimal, VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit, VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit, VkAccessFlags.DepthStencilAttachmentReadBit | VkAccessFlags.DepthStencilAttachmentWriteBit, discard: true);
        var colourAttachment = new VkRenderingAttachmentInfo { ImageView = output.View, ImageLayout = VkImageLayout.ColorAttachmentOptimal, LoadOp = VkAttachmentLoadOp.Load, StoreOp = VkAttachmentStoreOp.Store };
        var depthAttachment = new VkRenderingAttachmentInfo { ImageView = _depth.View, ImageLayout = VkImageLayout.DepthStencilAttachmentOptimal, LoadOp = VkAttachmentLoadOp.Clear, StoreOp = VkAttachmentStoreOp.DontCare, ClearValue = new VkClearDepthStencilValue { Depth = 0f } };
        commands.BeginRendering(new VkRenderingInfo { RenderArea = new VkRect2D(output.Extent), LayerCount = 1, ColorAttachmentCount = 1, ColorAttachments = &colourAttachment, DepthAttachment = &depthAttachment });
        commands.SetViewport(0, [new VkViewport { Width = output.Width, Height = output.Height, MinDepth = 0f, MaxDepth = 1f }]); commands.SetScissor(0, [new VkRect2D(output.Extent)]);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_set[0]], []);
        var look = InterfaceData.Now.Ghost; var sun = Vector3.Normalize(_renderer.Sun.Direction);
        var push = new Push { ViewProj = frame.ViewProjNoJitter == default ? frame.ViewProj : frame.ViewProjNoJitter, Camera = new Vector4(frame.CameraPosition, frame.Time), Sun = new Vector4(sun, 0),
            Screen = new Vector4(1f / output.Width, 1f / output.Height, look.XRay, look.Rim), Look = new Vector4(look.Opacity, look.Mix, look.Band, look.Bias) };
        for (var step = 0; step < 2; step++)
        {
            push.Sun.W = step; var boxes = step == 0 ? _boxDepth : _boxColour; var models = step == 0 ? _modelDepth : _modelColour;
            if (b.Boxes > 0) { commands.BindPipeline(VkPipelineBindPoint.Graphics, boxes); commands.PushConstants(_layout, Stages, ByteSize.Zero, push); commands.BindVertexBuffers(0, [_instances.Buffer], [new ByteSize64((ulong)boxAt)]); commands.Draw(36, b.Boxes, 0, 0); }
            var bound = false;
            for (var m = 0; m < b.Models && m < _models.Count; m++)
            {
                var n = b.Count(m); if (n == 0) continue; if (!bound) { commands.BindPipeline(VkPipelineBindPoint.Graphics, models); commands.PushConstants(_layout, Stages, ByteSize.Zero, push); bound = true; }
                var g = _models[m]; commands.BindVertexBuffers(0, [g.Vertices.Buffer, _instances.Buffer], [new ByteSize64(0), new ByteSize64((ulong)modelAt[m])]); commands.BindIndexBuffer(g.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32); commands.DrawIndexed(g.Count, n, 0, 0, 0);
            }
        }
        commands.EndRendering();
        commands.PipelineBarrier(VkPipelineStageFlags.ColorAttachmentOutputBit, VkPipelineStageFlags.TransferBit | VkPipelineStageFlags.ColorAttachmentOutputBit, VkDependencyFlags.None, [], [],
            [new VkImageMemoryBarrier { SrcAccessMask = VkAccessFlags.ColorAttachmentWriteBit, DstAccessMask = VkAccessFlags.TransferReadBit | VkAccessFlags.ColorAttachmentWriteBit, OldLayout = VkImageLayout.ColorAttachmentOptimal,
                NewLayout = VkImageLayout.TransferSrcOptimal, SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED, Image = output.Image, SubresourceRange = Subresources.Single(VkImageAspectFlags.ColorBit) }]);
    }

    public void Dispose()
    {
        foreach (var m in _models) { m.Vertices.Dispose(); m.Indices.Dispose(); } _models.Clear();
        foreach (var p in new[] { _modelDepth, _modelColour, _boxDepth, _boxColour }) if (!p.IsNull()) _gpu.Device.DestroyPipeline(p, null);
        _gpu.Device.DestroyPipelineLayout(_layout, null); _gpu.Device.DestroySampler(_sampler, null); _set.Dispose(); _instances.Dispose(); _depth?.Dispose();
    }
}
