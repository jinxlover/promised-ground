using System.Numerics;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using WinterLine.Gfx;
using WinterLine.Scene;

namespace WinterLine.Render;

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
        _matrices = matrices.ToArray();
        _versions = versions.ToArray();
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

    public GpuImage Map { get; }
    public int Resolution { get; }

    public ShadowPass(GpuContext gpu, int resolution)
    {
        Resolution = resolution;
        Map = new GpuImage(gpu, resolution, resolution, VkFormat.D32SFloat,
            VkImageUsageFlags.DepthStencilAttachmentBit | VkImageUsageFlags.SampledBit,
            layers: CascadeCount, arrayView: true);
    }

    private readonly ShadowCache _cache = new();

    /// <summary>Whether the last <see cref="Record"/> kept the previous frame's cascades.</summary>
    public bool LastKept { get; private set; }

    /// <summary>Set false to draw the cascades every frame (for timing comparisons).</summary>
    public bool CacheEnabled { get; set; } = true;

    public void Record(CommandBuffer commands, CascadeSet cascades, IReadOnlyList<IDepthCaster> casters, Action<string>? mark = null)
    {
        // The scene's shadow casters are static: with the camera still, the fitted cascades and the casters' content
        // are exactly last frame's, so the map (left readable at the end of last frame) is reused as it is.
        var versions = casters.Select(c => c.ShadowVersion).ToArray();
        if (!_cache.NeedsRedraw(cascades.ViewProj, versions) && CacheEnabled)
        {
            LastKept = true;
            return;
        }
        if (!CacheEnabled)
            _cache.Invalidate();
        LastKept = false;
        Map.Transition(commands, VkImageLayout.DepthStencilAttachmentOptimal,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.EarlyFragmentTestsBit | VkPipelineStageFlags.LateFragmentTestsBit,
            VkAccessFlags.None, VkAccessFlags.DepthStencilAttachmentWriteBit | VkAccessFlags.DepthStencilAttachmentReadBit,
            discard: true);

        for (var c = 0; c < CascadeCount; c++)
        {
            var depthAttachment = new VkRenderingAttachmentInfo
            {
                ImageView = Map.LayerViews[c],
                ImageLayout = VkImageLayout.DepthStencilAttachmentOptimal,
                LoadOp = VkAttachmentLoadOp.Clear,
                StoreOp = VkAttachmentStoreOp.Store,
                ClearValue = new VkClearDepthStencilValue { Depth = 0f },
            };
            commands.BeginRendering(new VkRenderingInfo
            {
                RenderArea = new VkRect2D(Map.Extent),
                LayerCount = 1,
                DepthAttachment = &depthAttachment,
            });
            commands.SetViewport(0, [new VkViewport { Width = Resolution, Height = Resolution, MinDepth = 0f, MaxDepth = 1f }]);
            commands.SetScissor(0, [new VkRect2D(Map.Extent)]);
            foreach (var caster in casters)
            {
                caster.DrawDepth(commands, cascades.ViewProj[c], DepthPassKind.Shadow);
                mark?.Invoke($"sh{c} {caster.GetType().Name}");
            }
            commands.EndRendering();
        }

        Map.Transition(commands, VkImageLayout.DepthStencilReadOnlyOptimal,
            VkPipelineStageFlags.LateFragmentTestsBit,
            VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.DepthStencilAttachmentWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public void Dispose() => Map.Dispose();
}
