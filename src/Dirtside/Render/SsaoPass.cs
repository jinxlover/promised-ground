using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// Screen-space ambient occlusion from the depth prepass (shaders/ssao.comp) at half size, then a depth-aware blur back to full size. The result
/// (<see cref="Output"/>, R32F, General layout) is sampled by shade() for the sky and bounce light only.
/// </summary>
public sealed unsafe class SsaoPass : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Vector4 Params; }

    private readonly GpuContext _gpu;
    private readonly GpuImage _raw = null!;
    private readonly VkSampler _depthSampler;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;

    public GpuImage Output { get; } = null!;
    public float RadiusMetres { get; set; } = 0.55f;
    public float Power { get; set; } = 1.0f;
    public int Samples { get; set; } = 12;

    public SsaoPass(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _gpu = gpu;
        _frame = frame;
        try
        {
        var usage = VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit;
        // The samples are taken at half size (a quarter of the pixels; the costly part) and rebuilt at full size by depth (ssao.comp).
        _raw = new GpuImage(gpu, (scene.Width + 1) / 2, (scene.Height + 1) / 2, VkFormat.R16G16B16A16SFloat, usage); // a basic storage format on every card
        Output = new GpuImage(gpu, scene.Width, scene.Height, VkFormat.R32SFloat, usage);
        _depthSampler = Sync.CreateSampler(gpu, VkFilter.Nearest);
        _sets = new DescriptorSets(gpu,
        [
            new Binding(VkDescriptorType.CombinedImageSampler),
            new Binding(VkDescriptorType.StorageImage),
            new Binding(VkDescriptorType.StorageImage),
        ]);
        _sets.WriteSampled(0, 0, scene.DepthView, _depthSampler, SceneTargets.DepthReadLayout);
        _sets.WriteStorage(0, 1, _raw.View);
        _sets.WriteStorage(0, 2, Output.View);
        _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout],
            [new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }],
            null);
        _pipeline = Pipelines.CreateCompute(gpu, _layout, "ssao.comp");
        }
        catch
        {
            Dispose(); // a missing shader: free what was made
            throw;
        }
    }

    private readonly FrameLighting _frame; // v0.3.8 (contract): set 0 is per frame slot, so its set is read each frame

    /// <summary>Puts both images in General layout once (before the first frame records anything that reads them).</summary>
    public void Prepare(CommandBuffer commands)
    {
        foreach (var image in new[] { _raw, Output })
            if (image.Layout != VkImageLayout.General)
                image.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit,
                    VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
                    VkAccessFlags.None, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
    }

    /// <summary>Record after SceneTargets.EndDepthPrepass and before the opaque shading pass.</summary>
    public void Record(CommandBuffer commands, bool enabled)
    {
        Prepare(commands);
        // Last frame's shading read Output; this frame overwrites it.
        Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        if (!enabled)
            return;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[0]], []);
        var groupsX = (Output.Width + 7) / 8;
        var groupsY = (Output.Height + 7) / 8;

        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push { Params = new Vector4(0f, RadiusMetres, Power, Samples) });
        commands.Dispatch((_raw.Width + 7) / 8, (_raw.Height + 7) / 8, 1);
        Sync.ComputeToRead(commands);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push { Params = new Vector4(1f, RadiusMetres, Power, Samples) });
        commands.Dispatch(groupsX, groupsY, 1);
        Sync.ComputeToRead(commands);
    }

    /// <summary>Safe after a failed constructor.</summary>
    public void Dispose()
    {
        if (!_pipeline.IsNull()) _gpu.Device.DestroyPipeline(_pipeline, null);
        if (!_layout.IsNull()) _gpu.Device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_depthSampler.IsNull()) _gpu.Device.DestroySampler(_depthSampler, null);
        _raw?.Dispose();
        Output?.Dispose();
    }
}
