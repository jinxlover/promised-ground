using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// v0.3.8 (light, G18): the small shadows close up (shaders/contact_shadow.comp): from each pixel the depth picture is walked toward the sun, so caps, stones, boots and
/// grass that the sun's rays are too coarse for sit in the ground with a shadow. One picture a frame slot (RGBA8 at the render's size: r the sun, g the shade, b and a
/// the pixel's depth), each set as that slot's set 0 contact binding (<see cref="FrameLighting.SetFrameImage"/>) once, when made. Recorded right after the depth prepass.
/// Close up only: when the close-up share (frame.hero.x) is 0 the dispatch is skipped and the slot's picture is made white once. The steps are planet.json
/// look.light.contactSteps times the quality's step scale (frame.hero.w). Allocates nothing after it is made.
/// </summary>
public sealed unsafe class ContactShadowPass : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Vector4 Params, More; }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly GpuImage[] _images = new GpuImage[GpuContext.FramesInFlight];
    private readonly bool[] _white = new bool[GpuContext.FramesInFlight];
    private readonly VkSampler _nearest;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;
    private bool _bound;

    public ContactShadowPass(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _gpu = gpu;
        _frame = frame;
        try
        {
            _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
            // RGBA8: a storage format every card has (a one-byte picture would need the extended storage formats, which not every card turns on).
            for (var i = 0; i < _images.Length; i++)
                _images[i] = new GpuImage(gpu, scene.Width, scene.Height, VkFormat.R8G8B8A8UNorm,
                    VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
            gpu.SubmitAndWait(commands => { foreach (var image in _images) White(commands, image, true); });
            for (var i = 0; i < _white.Length; i++) _white[i] = true;
            _sets = new DescriptorSets(gpu, [new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage)], GpuContext.FramesInFlight);
            for (var slot = 0; slot < GpuContext.FramesInFlight; slot++)
            {
                _sets.WriteSampled(slot, 0, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
                _sets.WriteStorage(slot, 1, _images[slot].View);
            }
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout],
                [new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }], null);
            _pipeline = Pipelines.CreateCompute(gpu, _layout, "contact_shadow.comp");
            for (var slot = 0; slot < GpuContext.FramesInFlight; slot++)
                frame.SetFrameImage(frame.ContactShadowBinding, slot, _images[slot].View, _nearest, VkImageLayout.General);
            _bound = true;
        }
        catch
        {
            Dispose(); // a missing shader: free what was made
            throw;
        }
    }

    /// <summary>Makes a picture white (lit at any depth), leaving it in General layout. <paramref name="first"/>: its layout is still Undefined.</summary>
    private static void White(CommandBuffer commands, GpuImage image, bool first)
    {
        if (first)
            image.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
        else
            Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit, VkAccessFlags.TransferWriteBit);
        var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(1f, 1f, 1f, 1f) };
        commands.ClearColorImage(image.Image, VkImageLayout.General, &clear, [image.FullRange]);
        Sync.Memory(commands, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
            VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
    }

    /// <summary>Record after SceneTargets.EndDepthPrepass and before anything is shaded, inside the frame (GpuContext.Slot is this frame's).
    /// <paramref name="hero"/> is this frame's frame.hero (x the close-up share, w the quality's step scale).</summary>
    public void Record(CommandBuffer commands, Vector4 hero, Dirtside.Sim.Battle.BattleData.LightLook look)
    {
        var slot = _gpu.Slot;
        if (hero.X <= 0f || hero.W <= 0f)
        {
            if (!_white[slot]) { White(commands, _images[slot], false); _white[slot] = true; }
            return;
        }
        _white[slot] = false;
        // What read this slot's picture last (the shading two frames ago) is done before it is written again.
        Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[slot]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, new Push
        {
            Params = new Vector4(MathF.Max(2f, MathF.Round(look.ContactSteps * hero.W)), look.ContactReach, look.ContactThick, look.ContactShade),
            More = new Vector4(Dirtside.Crowd.HeldView.Sliver, 0f, 0f, 0f),
        });
        var image = _images[slot];
        commands.Dispatch((image.Width + 7) / 8, (image.Height + 7) / 8, 1);
        Sync.ComputeToRead(commands);
    }

    /// <summary>Safe after a failed constructor. Set 0 goes back to its white stand-in first.</summary>
    public void Dispose()
    {
        if (_bound) _frame.ClearFrameImage(_frame.ContactShadowBinding);
        if (!_pipeline.IsNull()) _gpu.Device.DestroyPipeline(_pipeline, null);
        if (!_layout.IsNull()) _gpu.Device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_nearest.IsNull()) _gpu.Device.DestroySampler(_nearest, null);
        foreach (var image in _images) image?.Dispose();
    }
}
