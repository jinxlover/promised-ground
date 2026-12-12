using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// v0.3.3 (v033-perf 2d, plan-v033-perf.md section 10): the far ground shaded once per 2x2 pixels. Each frame, after the depth prepass, a small compute pass
/// (shaders/ground_rate.comp) fills a rate image (one R8_UINT texel per <see cref="GpuContext.RateTexel"/> pixels a side): 2x2 where every pixel of the block covers at
/// least planet.json look.frames.groundCoarse metres of ground (where ground.frag has already faded its finest detail), else 1x1. Only the land's own pipeline reads it
/// (Ground/GroundPass.cs DrawLand, in its own scope: SceneTargets.Begin with the rate image); units, buildings, trenches, stones, grass, plants and the gore shade every
/// pixel. Made only on a card that can (GpuContext.RateTexel &gt; 0); without, nothing changes. Not a player setting.
/// v0.3.8 (speed, G06): where every pixel of the block covers at least look.frames.groundCoarser metres (the farthest ground), once per 4x4 pixels, on a card that lists 4x4
/// (GpuContext.RateFour; else 2x2 stays the coarsest). ground.frag already corrects its texture levels for any rate (v0.3.7 F27).
/// </summary>
public sealed unsafe class GroundRate : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Vector4 Params; }

    private readonly GpuContext _gpu;
    private readonly GpuImage _image = null!;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;
    private readonly VkSampler _nearest;

    /// <summary>Pixels a side one texel covers.</summary>
    public int Texel { get; }
    /// <summary>The rate image, in FragmentShadingRateAttachmentOptimalKHR once <see cref="Record"/> has run this frame.</summary>
    public VkImageView View => _image.View;

    public GroundRate(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _gpu = gpu; Texel = Math.Max(1, gpu.RateTexel);
        try
        {
            int w = (scene.Width + Texel - 1) / Texel, h = (scene.Height + Texel - 1) / Texel;
            _image = new GpuImage(gpu, Math.Max(1, w), Math.Max(1, h), VkFormat.R8UInt, VkImageUsageFlags.StorageBit | VkImageUsageFlags.FragmentShadingRateAttachmentBitKHR);
            _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _sets = new DescriptorSets(gpu, [new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage)]);
            _sets.WriteSampled(0, 0, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
            _sets.WriteStorage(0, 1, _image.View);
            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _pipeline = Pipelines.CreateCompute(gpu, _layout, "ground_rate.comp");
        }
        catch
        {
            Dispose(); // a missing shader: free what was made
            throw;
        }
    }

    /// <summary>After the depth prepass (depth readable), before the shading scope: the rate image for this frame. <paramref name="coarse"/>: metres of ground a pixel
    /// from which the land is shaded once per 2x2 pixels; <paramref name="coarser"/>: once per 4x4 (v0.3.8, G06; not on a card without 4x4).</summary>
    public void Record(CommandBuffer commands, FrameLighting frame, float coarse, float coarser)
    {
        // Last frame's land read it as its rate; this frame writes it.
        _image.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.FragmentShadingRateAttachmentBitKHR | VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.None, VkAccessFlags.ShaderWriteBit, discard: true);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [frame.Set, _sets[0]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, new Push { Params = new Vector4(MathF.Max(1e-3f, coarse), Texel, _gpu.RateFour ? MathF.Max(MathF.Max(1e-3f, coarse), coarser) : 0f, 0f) });
        commands.Dispatch((_image.Width + 7) / 8, (_image.Height + 7) / 8, 1);
        _image.Transition(commands, VkImageLayout.FragmentShadingRateAttachmentOptimalKHR, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.FragmentShadingRateAttachmentBitKHR,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.FragmentShadingRateAttachmentReadBitKHR);
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        if (!_pipeline.IsNull()) device.DestroyPipeline(_pipeline, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_nearest.IsNull()) device.DestroySampler(_nearest, null);
        _image?.Dispose();
    }
}
