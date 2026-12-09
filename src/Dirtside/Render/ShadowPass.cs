using System.Numerics;
using System.Runtime.InteropServices;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>Which depth-only pass a caster is drawing into.</summary>
public enum DepthPassKind
{
    /// <summary>A sun shadow cascade: no culling (thin walls cast from both sides), negative depth bias.</summary>
    Shadow,
    /// <summary>The camera's depth prepass (feeds SSAO and early depth rejection): back faces culled, no bias.</summary>
    Prepass,
}

/// <summary>
/// Anything opaque: draws its depth into the shadow cascades and the camera prepass. Alpha-tested geometry (twigs)
/// discards in its own depth fragment shader. Draw with the given matrix; the pass has set viewport and scissor.
/// </summary>
public interface IDepthCaster
{
    void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind);

    /// <summary>
    /// Changes whenever what this caster draws into a shadow cascade may have changed (geometry, instances, chosen
    /// levels of detail). The shadow pass keeps last frame's cascades while every caster's version and every cascade
    /// matrix are unchanged.
    /// </summary>
    long ShadowVersion { get; }
}

/// <summary>
/// Decides whether last frame's shadow cascades can be kept: only when the cascade matrices and every caster's
/// <see cref="IDepthCaster.ShadowVersion"/> are exactly the same, so a kept map is bit-identical to a redrawn one.
/// </summary>
public sealed class ShadowCache
{
    private Matrix4x4[]? _matrices;
    private long[] _versions = [];

    /// <summary>True when the cascades must be drawn (and remembers this frame's key).</summary>
    public bool NeedsRedraw(IReadOnlyList<Matrix4x4> matrices, IReadOnlyList<long> versions)
    {
        var same = _matrices is not null && _matrices.Length == matrices.Count && _versions.Length == versions.Count;
        for (var i = 0; same && i < matrices.Count; i++)
            same = _matrices![i].Equals(matrices[i]);
        for (var i = 0; same && i < versions.Count; i++)
            same = _versions[i] == versions[i];
        if (same)
            return false;
        // v0.1.3 (perf, playtest 11): kept in the same arrays when the counts hold (the moving casters change every frame): no garbage a frame.
        if (_matrices is null || _matrices.Length != matrices.Count) _matrices = new Matrix4x4[matrices.Count];
        if (_versions.Length != versions.Count) _versions = new long[versions.Count];
        for (var i = 0; i < matrices.Count; i++) _matrices[i] = matrices[i];
        for (var i = 0; i < versions.Count; i++) _versions[i] = versions[i];
        return true;
    }

    /// <summary>Forget the key: the next frame redraws.</summary>
    public void Invalidate() => _matrices = null;
}

/// <summary>
/// The sun's shadow cascades: one D32 array layer per cascade, reversed Z (cleared to 0, nearer the sun is larger).
/// After <see cref="Record"/> the map is in DepthStencilReadOnlyOptimal for fragment and compute shaders.
/// </summary>
public sealed unsafe class ShadowPass : IDisposable
{
    public const int CascadeCount = 4;
    /// <summary>Depth bias for casters' shadow pipelines (reversed Z: negative pushes away from the sun).</summary>
    public static readonly GraphicsOptions CasterOptions = new(DepthBiasConstant: -2f, DepthBiasSlope: -1.25f);

    private readonly GpuContext _gpu;

    public GpuImage Map { get; }
    public int Resolution { get; }

    public ShadowPass(GpuContext gpu, int resolution)
    {
        _gpu = gpu;
        Resolution = resolution;
        Map = new GpuImage(gpu, resolution, resolution, VkFormat.D32SFloat,
            VkImageUsageFlags.DepthStencilAttachmentBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit,
            layers: CascadeCount, arrayView: true);
    }

    private readonly ShadowCache _cache = new();
    private readonly List<IDepthCaster> _statics = [], _moving = []; private readonly List<long> _staticVersions = [], _movingVersions = [];
    private static List<long> Versions(List<IDepthCaster> casters, List<long> into) { into.Clear(); foreach (var c in casters) into.Add(c.ShadowVersion); return into; }
    private readonly Matrix4x4[] _stillMatrix = new Matrix4x4[CascadeCount]; private readonly long[]?[] _stillVersions = new long[]?[CascadeCount]; private int _turn;
    /// <summary>How many of the still casters' cascades the last <see cref="Record"/> drew again.</summary>
    public int LastStillDrawn { get; private set; }
    private readonly ShadowCache _movingCache = new();
    /// <summary>The still casters' cascades, kept while they do not change; made when the first moving caster shows up.</summary>
    private GpuImage? _static;
    private bool _mapHasMoving;

    /// <summary>Whether the last <see cref="Record"/> kept the previous frame's cascades (all of them).</summary>
    public bool LastKept { get; private set; }

    /// <summary>Whether the last <see cref="Record"/> kept the still casters' cascades (true also when it kept everything).</summary>
    public bool LastStaticKept { get; private set; }

    /// <summary>
    /// Draws the cascades, keeping what has not changed. Still casters only: as in stage 1, the map is reused while the
    /// cascade matrices and every caster's version are unchanged. With moving casters (<see cref="IMovingPass"/>, the
    /// soldiers, whose version changes every animated frame) the still casters go into their own map, kept on the same
    /// terms; that copy is laid into <see cref="Map"/> and only the moving casters are drawn on top. Depth tests make
    /// the result the same as drawing everything together.
    /// </summary>
    public void Record(CommandBuffer commands, CascadeSet cascades, IReadOnlyList<IDepthCaster> casters)
    {
        // v0.1.3 (perf, playtest 11): the frame's lists are kept, not made anew each frame.
        var statics = _statics; var moving = _moving; statics.Clear(); moving.Clear();
        foreach (var c in casters) if (c is not IMovingPass) statics.Add(c); else if (c is IMovingPass { HasContent: true }) moving.Add(c);
        if (moving.Count == 0)
        {
            // The scene's shadow casters are static: with the camera still, the fitted cascades and the casters' content
            // are exactly last frame's, so the map (left readable at the end of last frame) is reused as it is.
            if (_mapHasMoving)
                _cache.Invalidate(); // last frame's map holds soldiers that are gone
            _mapHasMoving = false;
            if (!_cache.NeedsRedraw(cascades.ViewProj, Versions(statics, _staticVersions)))
            {
                LastKept = LastStaticKept = true;
                return;
            }
            LastKept = LastStaticKept = false;
            DrawCascades(commands, Map, cascades, statics, clear: true,
                VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit);
            Map.Transition(commands, VkImageLayout.DepthStencilReadOnlyOptimal,
                VkPipelineStageFlags.LateFragmentTestsBit,
                VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
                VkAccessFlags.DepthStencilAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
            return;
        }

        if (_static is null)
            _static = new GpuImage(_gpu, Resolution, Resolution, VkFormat.D32SFloat,
                VkImageUsageFlags.DepthStencilAttachmentBit | VkImageUsageFlags.TransferSrcBit, layers: CascadeCount, arrayView: true);
        // Each cascade's still map is kept for itself. One that moved is drawn now; one whose casters changed (a new shell hole, a tree's other level of detail)
        // now if it is one of the two near ones, else when its turn comes: one far cascade a frame.
        var still = Versions(statics, _staticVersions); var draw = 0; _turn++;
        for (var c = 0; c < CascadeCount; c++)
        {
            var moved = _stillVersions[c] is null || !_stillMatrix[c].Equals(cascades.ViewProj[c]); var changed = moved || !_stillVersions[c]!.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(still));
            if (moved || changed && (c < 2 || _turn % 2 == c - 2)) { draw |= 1 << c; _stillMatrix[c] = cascades.ViewProj[c]; var kept = _stillVersions[c]; if (kept is null || kept.Length != still.Count) _stillVersions[c] = kept = new long[still.Count]; still.CopyTo(kept); }
        }
        var staticRedraw = draw != 0; LastStillDrawn = BitOperations.PopCount((uint)draw);
        var movingRedraw = _movingCache.NeedsRedraw(cascades.ViewProj, Versions(moving, _movingVersions));
        LastStaticKept = !staticRedraw;
        LastKept = !staticRedraw && !movingRedraw && _mapHasMoving;
        if (LastKept)
            return;
        if (staticRedraw)
        {
            // Earlier frames' copies (transfer) read the still map.
            DrawCascades(commands, _static, cascades, statics, clear: true, VkPipelineStageFlags.TransferBit, draw);
            _static.Transition(commands, VkImageLayout.TransferSrcOptimal, VkPipelineStageFlags.LateFragmentTestsBit,
                VkPipelineStageFlags.TransferBit, VkAccessFlags.DepthStencilAttachmentWriteBit, VkAccessFlags.TransferReadBit);
        }

        // Lay the still cascades into the map (last read by the previous frame's shading), then draw the moving casters on top.
        Map.Transition(commands, VkImageLayout.TransferDstOptimal,
            VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.TransferBit,
            VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
        var layers = new VkImageSubresourceLayers
        {
            AspectMask = VkImageAspectFlags.DepthBit, MipLevel = 0, BaseArrayLayer = 0, LayerCount = CascadeCount,
        };
        commands.CopyImage(_static.Image, VkImageLayout.TransferSrcOptimal, Map.Image, VkImageLayout.TransferDstOptimal,
        [
            new VkImageCopy
            {
                SrcSubresource = layers,
                DstSubresource = layers,
                Extent = new VkExtent3D { Width = Resolution, Height = Resolution, Depth = 1 },
            },
        ]);
        Map.Transition(commands, VkImageLayout.DepthStencilAttachmentOptimal, VkPipelineStageFlags.TransferBit,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.TransferWriteBit, VkAccessFlags.DepthStencilAttachmentWriteBit | VkAccessFlags.DepthStencilAttachmentReadBit);
        DrawCascades(commands, Map, cascades, moving, clear: false, VkPipelineStageFlags.None);
        Map.Transition(commands, VkImageLayout.DepthStencilReadOnlyOptimal,
            VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
        _mapHasMoving = true;
        _cache.Invalidate(); // the still-only path must redraw if the moving casters go away
    }

    /// <summary>RT: every cascade cleared with nothing drawn into it (nothing between any point and the sun) and left readable, once. The sun's shadows are
    /// traced; this keeps the map valid for the bindings and harmless for a shader that still reads it.</summary>
    public void RecordEmpty(CommandBuffer commands, CascadeSet cascades)
    {
        DrawCascades(commands, Map, cascades, [], clear: true,
            VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit);
        Map.Transition(commands, VkImageLayout.DepthStencilReadOnlyOptimal,
            VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
        LastKept = LastStaticKept = true;
    }

    /// <summary>Draws <paramref name="casters"/> into every cascade of <paramref name="target"/>. With
    /// <paramref name="clear"/> the image is first made an attachment (contents discarded; <paramref name="lastReaders"/>
    /// are the stages that read it before); without, it must already be an attachment and is loaded.</summary>
    private void DrawCascades(CommandBuffer commands, GpuImage target, CascadeSet cascades, IReadOnlyList<IDepthCaster> casters,
        bool clear, VkPipelineStageFlags lastReaders, int which = (1 << CascadeCount) - 1)
    {
        if (clear)
            target.Transition(commands, VkImageLayout.DepthStencilAttachmentOptimal, lastReaders,
                VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
                VkAccessFlags.None, VkAccessFlags.DepthStencilAttachmentWriteBit | VkAccessFlags.DepthStencilAttachmentReadBit,
                discard: which == (1 << CascadeCount) - 1);
        for (var c = 0; c < CascadeCount; c++)
        {
            if ((which >> c & 1) == 0) continue;
            var depthAttachment = new VkRenderingAttachmentInfo
            {
                ImageView = target.LayerViews[c],
                ImageLayout = VkImageLayout.DepthStencilAttachmentOptimal,
                LoadOp = clear ? VkAttachmentLoadOp.Clear : VkAttachmentLoadOp.Load,
                StoreOp = VkAttachmentStoreOp.Store,
                ClearValue = new VkClearDepthStencilValue { Depth = 0f },
            };
            commands.BeginRendering(new VkRenderingInfo
            {
                RenderArea = new VkRect2D(target.Extent),
                LayerCount = 1,
                DepthAttachment = &depthAttachment,
            });
            commands.SetViewport(0, [new VkViewport { Width = Resolution, Height = Resolution, MinDepth = 0f, MaxDepth = 1f }]);
            commands.SetScissor(0, [new VkRect2D(target.Extent)]);
            foreach (var caster in casters)
                caster.DrawDepth(commands, cascades.ViewProj[c], DepthPassKind.Shadow);
            commands.EndRendering();
        }
    }

    public void Dispose()
    {
        _static?.Dispose();
        Map.Dispose();
    }
}
