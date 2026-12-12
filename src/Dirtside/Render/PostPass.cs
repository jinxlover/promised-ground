using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>Film-look settings for one frame.</summary>
public sealed record PostSettings
{
    /// <summary>Weight of the new frame in the TAA blend (1 = no history; captures use 1/(n+1) then 1/16).</summary>
    public float TaaBlend { get; init; } = 0.1f;
    /// <summary>Drop the history (first frame, or after a cut).</summary>
    public bool TaaReset { get; init; }
    public float TaaClipGamma { get; init; } = 1.25f;
    /// <summary>Reproject moving things by the velocity target (off: by depth and camera only, as in stage 1; for comparisons).</summary>
    public bool TaaVelocity { get; init; } = true;
    /// <summary>TAA debug view: colours each pixel by what happened to its history (taa.comp, end of main).</summary>
    public bool TaaDebug { get; init; }
    /// <summary>Focus distance in metres along the view axis (the orbit camera's focus).</summary>
    public float FocusDistance { get; init; } = 100f;
    /// <summary>Blur in output pixels per unit of relative depth from the focus; 0 = depth of field off.</summary>
    public float DofPixels { get; init; }
    public float DofMaxPixels { get; init; } = 24f;
    public int DofTaps { get; init; } = 48;
    public float Exposure { get; init; } = 0.6f;
    /// <summary>Contrast-adaptive sharpening in the grade, 0..1 (0 = off).</summary>
    public float Sharpen { get; init; } = 0.5f;
    public float Grain { get; init; } = 0.012f;
    public float Vignette { get; init; } = 0.12f;
    public float Saturation { get; init; } = 0.86f;
    public float Contrast { get; init; } = 0.3f;
    public float ShadowCool { get; init; } = 0.8f;
    public float HighlightWarm { get; init; } = 0.2f;
}

/// <summary>v0.1.2 (lasers W2, B16 3.1): something drawn after TAA and depth of field and before bloom (the laser bolts, Effects/FxBolts.cs): <see cref="Bind"/> once with the
/// post pass's pictures; <see cref="Record"/> each frame draws over picture <c>source</c> (0, 1 the TAA histories, 2 the depth of field's) into the depth of field's, and says
/// whether it did. Never into a history: what TAA keeps must not carry the bolts on into later frames.</summary>
public interface IPostBolts
{
    void Bind(GpuImage history0, GpuImage history1, GpuImage dof);
    bool Record(CommandBuffer commands, int source);
}

/// <summary>
/// Everything after the HDR scene: TAA -> depth of field -> (v0.1.2: the laser bolts, <see cref="Bolts"/>) -> bloom -> grade into the 8-bit output. Volumes and
/// particles are drawn into the scene colour before <see cref="Record"/>, so they get all of it.
/// Post images stay in General layout; scene colour and depth are read in their SceneTargets read layouts.
/// </summary>
public sealed unsafe class PostPass : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Push1 { public Vector4 Params; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Push2 { public Vector4 Params; public Vector4 Grade; public Vector4 Sharpen; public Vector4 Adapt; }

    /// <summary>v0.3.8 (light, G08): the blur's numbers (dof.comp): params as Push1's, more x the blur (half pixels) under which a quarter of the samples are taken.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PushDof { public Vector4 Params, More; }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly GpuImage[] _history = new GpuImage[2];
    private readonly GpuImage _dof = null!;
    private readonly GpuImage _dofDepth = null!;
    /// <summary>v0.3.3 (v033-perf 3b): the blur gathered at half size (dof.comp); dof_merge.comp mixes it into <see cref="_dof"/>, which stays full size
    /// (the bolts are drawn into it, bloom and the grade read it). <see cref="_dofDepth"/> is at this size too.</summary>
    private readonly GpuImage _dofHalf = null!;
    private readonly DescriptorSets _mergeSets = null!;
    private readonly VkPipelineLayout _mergeLayout;
    private readonly VkPipeline _mergePipeline;
    private readonly GpuImage[] _owned = [];
    private readonly GpuImage _bloom = null!;
    /// <summary>v0.3.8 (light, G11): the eye's adaptation, 1x1 (r the frame's mean brightness after the hour's exposure, log2, eased over time; g 1 once it holds one).
    /// adapt.comp reads and writes it once a frame, after the bloom chain; the grade reads it. Kept on the card from frame to frame (nothing read back).</summary>
    private readonly GpuImage _adapt = null!;
    private readonly DescriptorSets _adaptSets = null!;
    private readonly VkPipelineLayout _adaptLayout;
    private readonly VkPipeline _adaptPipeline;
    private long _adaptAt;
    /// <summary>v0.3.8 (light, G11): which bloom level the grade reads as the wide light level for local contrast.</summary>
    private readonly int _wideMip;
    private readonly VkSampler _linear, _nearest;
    private readonly DescriptorSets _taaSets = null!, _dofSets = null!, _dofDepthSets = null!, _bloomSets = null!, _gradeSets = null!;
    private readonly VkPipelineLayout _computeLayout, _bloomLayout, _gradeLayout;
    private readonly VkPipeline _taa, _dofPipeline, _dofDepthPipeline, _bloomPipeline, _grade;
    private readonly VkPipelineLayout _dofDepthLayout;
    private int _current;

    public int BloomMips { get; }

    /// <summary>v0.3.8 (light): planet.json look.light, set by the renderer before each <see cref="Record"/>: the glow, local contrast, the eye's adaptation and the cheaper
    /// blur. Null: the glow as it was (0.05) and none of the rest.</summary>
    public Dirtside.Sim.Battle.BattleData.LightLook? Light { get; set; }

    private IPostBolts? _bolts;
    /// <summary>v0.1.2 (lasers W2): the bolts, drawn after TAA and depth of field, before bloom (null: none).</summary>
    public IPostBolts? Bolts { get => _bolts; set { _bolts = value; value?.Bind(_history[0], _history[1], _dof); } }

    /// <summary>The velocity target (SceneTargets.Velocity index) the next <see cref="Record"/> reads as this frame's.</summary>
    public int NextSlot => _current ^ 1;
    /// <summary>v0.3.8 (shore track, G19b): the history TAA wrote last (last frame's finished picture before depth of field, in General layout), null until
    /// <see cref="Record"/> has run once. Render/ShoreMirror.cs points set 0 at it, so water can mirror what was on screen.</summary>
    public GpuImage? LastHistory => _recorded ? _history[_current] : null;
    private bool _recorded;

    public PostPass(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _gpu = gpu;
        _frame = frame;
        var device = gpu.Device;
        try
        {
        // TAA rebuilds the picture at the output's size (it may be larger than the render's); all after it works there.
        int w = scene.OutputWidth, h = scene.OutputHeight;
        var usage = VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit;
        _history[0] = new GpuImage(gpu, w, h, VkFormat.R16G16B16A16SFloat, usage);
        _history[1] = new GpuImage(gpu, w, h, VkFormat.R16G16B16A16SFloat, usage);
        _dof = new GpuImage(gpu, w, h, VkFormat.R16G16B16A16SFloat, usage);
        int hw = (w + 1) / 2, hh = (h + 1) / 2; // v0.3.3 (v033-perf 3b)
        _dofHalf = new GpuImage(gpu, hw, hh, VkFormat.R16G16B16A16SFloat, usage);
        _dofDepth = new GpuImage(gpu, hw, hh, VkFormat.R32SFloat, usage);
        int bw = Math.Max(1, w / 2), bh = Math.Max(1, h / 2);
        BloomMips = Math.Clamp((int)Math.Floor(Math.Log2(Math.Min(bw, bh))) - 2, 1, 6);
        _bloom = new GpuImage(gpu, bw, bh, VkFormat.R16G16B16A16SFloat, usage, mips: BloomMips);
        _wideMip = Math.Min(4, BloomMips - 1);
        _adapt = new GpuImage(gpu, 1, 1, VkFormat.R16G16B16A16SFloat, usage | VkImageUsageFlags.TransferDstBit); // a basic storage format on every card

        _linear = Sync.CreateSampler(gpu, VkFilter.Linear);
        _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
        const VkImageLayout general = VkImageLayout.General;

        // TAA: set i reads history[1 - i], writes history[i].
        _taaSets = new DescriptorSets(gpu,
        [
            new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
            new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage),
            new Binding(VkDescriptorType.CombinedImageSampler), // volume depth
            new Binding(VkDescriptorType.CombinedImageSampler), // velocity, this frame
            new Binding(VkDescriptorType.CombinedImageSampler), // velocity, last frame
            new Binding(VkDescriptorType.StorageImage),         // the particles' notes (SceneTargets.Particles)
        ], 2);
        // Depth of field: set i reads history[i], the combined depth and this frame's velocity target.
        _dofSets = new DescriptorSets(gpu,
        [
            new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
            new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.CombinedImageSampler),
        ], 2);
        // max(scene depth, volume depth) once per half pixel for the depth of field (dof_depth.comp: the farthest of each 2x2).
        _dofDepthSets = new DescriptorSets(gpu,
        [
            new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
            new Binding(VkDescriptorType.StorageImage),
        ]);
        _dofDepthSets.WriteSampled(0, 0, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
        _dofDepthSets.WriteSampled(0, 1, scene.VolumeDepth.View, _nearest, general);
        _dofDepthSets.WriteStorage(0, 2, _dofDepth.View);
        for (var i = 0; i < 2; i++)
        {
            _taaSets.WriteSampled(i, 0, scene.ColorView, _nearest, SceneTargets.ColorReadLayout);
            _taaSets.WriteSampled(i, 1, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
            _taaSets.WriteSampled(i, 2, _history[1 - i].View, _linear, general);
            _taaSets.WriteStorage(i, 3, _history[i].View);
            _taaSets.WriteSampled(i, 4, scene.VolumeDepth.View, _nearest, general);
            // Set i runs on frames whose velocity went into target i (see NextSlot); the other holds last frame's.
            _taaSets.WriteSampled(i, 5, scene.Velocity[i].View, _nearest, SceneTargets.VelocityReadLayout);
            _taaSets.WriteSampled(i, 6, scene.Velocity[1 - i].View, _nearest, SceneTargets.VelocityReadLayout);
            _taaSets.WriteStorage(i, 7, scene.Particles.View);
            _dofSets.WriteSampled(i, 0, _history[i].View, _linear, general);
            _dofSets.WriteSampled(i, 1, _dofDepth.View, _nearest, general);
            _dofSets.WriteStorage(i, 2, _dofHalf.View);
            _dofSets.WriteSampled(i, 3, scene.Velocity[i].View, _nearest, SceneTargets.VelocityReadLayout);
        }

        // v0.3.3 (v033-perf 3b): the full-size merge: set i reads history[i] (sharp), the half blur, both depths and this frame's velocity; writes dof.
        _mergeSets = new DescriptorSets(gpu,
        [
            new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
            new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage),
        ], 2);
        for (var i = 0; i < 2; i++)
        {
            _mergeSets.WriteSampled(i, 0, _history[i].View, _nearest, general);
            _mergeSets.WriteSampled(i, 1, _dofHalf.View, _linear, general);
            _mergeSets.WriteSampled(i, 2, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
            _mergeSets.WriteSampled(i, 3, scene.VolumeDepth.View, _nearest, general);
            _mergeSets.WriteSampled(i, 4, scene.Velocity[i].View, _nearest, SceneTargets.VelocityReadLayout);
            _mergeSets.WriteStorage(i, 5, _dof.View);
        }
        _owned = [_history[0], _history[1], _dof, _dofHalf, _dofDepth, _bloom, _adapt];
        // v0.3.8 (light, G11): the eye starts with nothing measured (g 0): its first frame takes the measure whole.
        gpu.SubmitAndWait(c =>
        {
            _adapt.Transition(c, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit, VkAccessFlags.None, VkAccessFlags.TransferWriteBit, discard: true);
            var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(0f, 0f, 0f, 0f) };
            c.ClearColorImage(_adapt.Image, VkImageLayout.General, &clear, [_adapt.FullRange]);
            Sync.Memory(c, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
        });
        _adaptSets = new DescriptorSets(gpu, [new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage)]);
        _adaptSets.WriteSampled(0, 0, _bloom.MipViews[BloomMips - 1], _nearest, general); // the smallest level: the upsampling never writes it
        _adaptSets.WriteStorage(0, 1, _adapt.View);

        // Bloom: sets 0..2 = first downsample from history[0], history[1], dof; then one per further step.
        var bloomSetCount = 3 + (BloomMips - 1) * 2;
        _bloomSets = new DescriptorSets(gpu,
            [new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageImage)], bloomSetCount);
        var sources = new[] { _history[0], _history[1], _dof };
        for (var s = 0; s < 3; s++)
        {
            _bloomSets.WriteSampled(s, 0, sources[s].View, _linear, general);
            _bloomSets.WriteStorage(s, 1, _bloom.MipViews[0]);
        }
        for (var m = 1; m < BloomMips; m++)
        {
            var down = 3 + (m - 1);
            _bloomSets.WriteSampled(down, 0, _bloom.MipViews[m - 1], _linear, general);
            _bloomSets.WriteStorage(down, 1, _bloom.MipViews[m]);
            var up = 3 + (BloomMips - 1) + (m - 1); // source mip m -> target mip m - 1
            _bloomSets.WriteSampled(up, 0, _bloom.MipViews[m], _linear, general);
            _bloomSets.WriteStorage(up, 1, _bloom.MipViews[m - 1]);
        }

        // Grade: sets 0..2 read history[0], history[1], dof. v0.3.8 (light, G11): also the eye's adaptation and a wide bloom level for local contrast.
        _gradeSets = new DescriptorSets(gpu,
            [new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
             new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler)], 3);
        for (var s = 0; s < 3; s++)
        {
            _gradeSets.WriteSampled(s, 0, sources[s].View, _nearest, general);
            _gradeSets.WriteSampled(s, 1, _bloom.MipViews[0], _linear, general);
            _gradeSets.WriteSampled(s, 2, _adapt.View, _nearest, general);
            _gradeSets.WriteSampled(s, 3, _bloom.MipViews[_wideMip], _linear, general);
        }

        var push1 = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push1>() };
        _computeLayout = device.CreatePipelineLayout([frame.Layout, _taaSets.Layout], [push1], null);
        _taa = Pipelines.CreateCompute(gpu, _computeLayout, "taa.comp");
        _dofLayout = device.CreatePipelineLayout([frame.Layout, _dofSets.Layout],
            [new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<PushDof>() }], null); // v0.3.8 (light, G08)
        _dofPipeline = Pipelines.CreateCompute(gpu, _dofLayout, "dof.comp");
        _dofDepthLayout = device.CreatePipelineLayout([frame.Layout, _dofDepthSets.Layout], [push1], null);
        _dofDepthPipeline = Pipelines.CreateCompute(gpu, _dofDepthLayout, "dof_depth.comp");
        _mergeLayout = device.CreatePipelineLayout([frame.Layout, _mergeSets.Layout], [push1], null);
        _mergePipeline = Pipelines.CreateCompute(gpu, _mergeLayout, "dof_merge.comp");
        _bloomLayout = device.CreatePipelineLayout([_bloomSets.Layout], [push1], null);
        _adaptLayout = device.CreatePipelineLayout([frame.Layout, _adaptSets.Layout], [push1], null); // v0.3.8 (light, G11)
        _adaptPipeline = Pipelines.CreateCompute(gpu, _adaptLayout, "adapt.comp");
        _bloomPipeline = Pipelines.CreateCompute(gpu, _bloomLayout, "bloom.comp");
        _gradeLayout = device.CreatePipelineLayout([frame.Layout, _gradeSets.Layout],
            [new VkPushConstantRange { StageFlags = VkShaderStageFlags.FragmentBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push2>() }],
            null);
        _grade = Pipelines.CreateGraphics(gpu, _gradeLayout, "present.vert", "grade.frag", null,
            OffscreenTarget.Format, VkFormat.Undefined, VkCullModeFlags.None);
        }
        catch
        {
            Dispose(); // a missing shader: free what was made
            throw;
        }
    }

    private readonly VkPipelineLayout _dofLayout;

    private void Prepare(CommandBuffer commands)
    {
        foreach (var image in _owned)
            if (image.Layout != VkImageLayout.General)
                image.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit,
                    VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
                    VkAccessFlags.None, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
    }

    /// <summary>
    /// Records TAA, depth of field and bloom (after SceneTargets.End), then the grade into <paramref name="output"/>.
    /// </summary>
    public void Record(CommandBuffer commands, OffscreenTarget output, PostSettings settings)
    {
        Prepare(commands);
        _current ^= 1; _recorded = true; // v0.3.8 (shore): LastHistory
        var cur = _current;
        // Last frame's reads (grade, bloom, DoF) finish before this frame overwrites the images.
        Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);

        int gx = (_history[0].Width + 7) / 8, gy = (_history[0].Height + 7) / 8;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _taa);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _computeLayout, 0, [_frame.Set, _taaSets[cur]], []);
        commands.PushConstants(_computeLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push1 { Params = new Vector4(settings.TaaReset ? 1f : settings.TaaBlend, settings.TaaReset ? 1f : 0f, settings.TaaClipGamma,
                settings.TaaDebug ? 2f : settings.TaaVelocity ? 0f : 1f) });
        commands.Dispatch(gx, gy, 1);
        Sync.ComputeToRead(commands);

        var source = cur; // 0, 1 = history; 2 = dof
        if (settings.DofPixels > 0f)
        {
            // v0.3.3 (v033-perf 3b): depth and the gather at half size (blur numbers in half pixels), then the full-size merge into dof.
            int hx = (_dofHalf.Width + 7) / 8, hy = (_dofHalf.Height + 7) / 8;
            commands.BindPipeline(VkPipelineBindPoint.Compute, _dofDepthPipeline);
            commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _dofDepthLayout, 0, [_frame.Set, _dofDepthSets[0]], []);
            commands.PushConstants(_dofDepthLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, new Push1 { Params = new Vector4(_dof.Width, _dof.Height, 0f, 0f) });
            commands.Dispatch(hx, hy, 1);
            Sync.ComputeToRead(commands);
            commands.BindPipeline(VkPipelineBindPoint.Compute, _dofPipeline);
            commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _dofLayout, 0, [_frame.Set, _dofSets[cur]], []);
            commands.PushConstants(_dofLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
                new PushDof { Params = new Vector4(settings.FocusDistance, settings.DofPixels * 0.5f, settings.DofMaxPixels * 0.5f, settings.DofTaps),
                    More = new Vector4((Light?.DofSmall ?? 0f) * 0.5f, 0f, 0f, 0f) }); // v0.3.8 (light, G08): in half pixels, as the gather works
            commands.Dispatch(hx, hy, 1);
            Sync.ComputeToRead(commands);
            commands.BindPipeline(VkPipelineBindPoint.Compute, _mergePipeline);
            commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _mergeLayout, 0, [_frame.Set, _mergeSets[cur]], []);
            commands.PushConstants(_mergeLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
                new Push1 { Params = new Vector4(settings.FocusDistance, settings.DofPixels, settings.DofMaxPixels, 0f) });
            commands.Dispatch(gx, gy, 1);
            Sync.ComputeToRead(commands);
            source = 2;
        }

        // v0.1.2 (lasers W2): the bolts, crisp after TAA, into the depth of field's picture (the histories stay as TAA left them); bloom and the grade read it.
        if (_bolts is not null && _bolts.Record(commands, source))
        {
            Sync.ComputeToRead(commands);
            source = 2;
        }

        // Bloom chain.
        commands.BindPipeline(VkPipelineBindPoint.Compute, _bloomPipeline);
        BloomStep(commands, source, 0f, new Vector2(1f / _history[0].Width, 1f / _history[0].Height), 0);
        for (var m = 1; m < BloomMips; m++)
            BloomStep(commands, 3 + (m - 1), 1f, MipTexel(m - 1), m);
        for (var m = BloomMips - 1; m >= 1; m--)
            BloomStep(commands, 3 + (BloomMips - 1) + (m - 1), 2f, MipTexel(m), m - 1);

        // v0.3.8 (light, G11): the eye adapts to this frame's mean brightness (the smallest bloom level), eased over look.light.adaptSeconds; a cut takes it whole.
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = _adaptAt == 0 ? 0f : (float)Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(_adaptAt, now).TotalSeconds, 0, 0.25);
        _adaptAt = now;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _adaptPipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _adaptLayout, 0, [_frame.Set, _adaptSets[0]], []);
        commands.PushConstants(_adaptLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push1 { Params = new Vector4(dt, Light?.AdaptSeconds ?? 4f, settings.TaaReset || dt == 0f ? 1f : 0f, 0f) });
        commands.Dispatch(1, 1, 1);
        Sync.ComputeToRead(commands);

        var light = Light;
        output.Record(commands, new Brutal.Numerics.float4(0f, 0f, 0f, 1f), c =>
        {
            c.BindPipeline(VkPipelineBindPoint.Graphics, _grade);
            c.SetViewport(0, [new VkViewport { Width = output.Width, Height = output.Height, MaxDepth = 1f }]);
            c.SetScissor(0, [new VkRect2D(output.Extent)]);
            c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _gradeLayout, 0, [_frame.Set, _gradeSets[source]], []);
            c.PushConstants(_gradeLayout, VkShaderStageFlags.FragmentBit, ByteSize.Zero, new Push2
            {
                Params = new Vector4(settings.Exposure, light?.Bloom ?? 0.05f, settings.Grain, settings.Vignette),
                Grade = new Vector4(settings.Saturation, settings.Contrast, settings.ShadowCool, settings.HighlightWarm),
                // v0.3.8 (light, G11): y one over the bloom levels summed in level 0, z the same for the wide level, w the most local contrast moves (stops)
                Sharpen = new Vector4(settings.Sharpen, 1f / BloomMips, 1f / (BloomMips - _wideMip), light?.LocalContrast ?? 0f),
                // x log2 of the mean the eye adapts toward, y the most it adapts by day (stops), z at night
                Adapt = new Vector4(MathF.Log2(light?.AdaptKey ?? 0.085f), light?.AdaptStops ?? 0f, light?.AdaptNight ?? 0f, 0f),
            });
            c.Draw(3, 1, 0, 0);
        });
    }

    private Vector2 MipTexel(int mip) =>
        new(1f / Math.Max(1, _bloom.Width >> mip), 1f / Math.Max(1, _bloom.Height >> mip));

    private void BloomStep(CommandBuffer commands, int set, float mode, Vector2 sourceTexel, int targetMip)
    {
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _bloomLayout, 0, [_bloomSets[set]], []);
        commands.PushConstants(_bloomLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
            new Push1 { Params = new Vector4(mode, sourceTexel.X, sourceTexel.Y, 0f) });
        int w = Math.Max(1, _bloom.Width >> targetMip), h = Math.Max(1, _bloom.Height >> targetMip);
        commands.Dispatch((w + 7) / 8, (h + 7) / 8, 1);
        Sync.ComputeToRead(commands);
    }

    public void Dispose()
    {
        // Safe after a failed constructor: only what exists is destroyed.
        var device = _gpu.Device;
        foreach (var p in new[] { _taa, _dofPipeline, _dofDepthPipeline, _mergePipeline, _bloomPipeline, _grade, _adaptPipeline })
            if (!p.IsNull()) device.DestroyPipeline(p, null);
        foreach (var l in new[] { _computeLayout, _dofLayout, _dofDepthLayout, _mergeLayout, _bloomLayout, _gradeLayout, _adaptLayout })
            if (!l.IsNull()) device.DestroyPipelineLayout(l, null);
        _taaSets?.Dispose();
        _dofSets?.Dispose();
        _dofDepthSets?.Dispose();
        _mergeSets?.Dispose();
        _bloomSets?.Dispose();
        _gradeSets?.Dispose();
        _adaptSets?.Dispose();
        if (!_linear.IsNull()) device.DestroySampler(_linear, null);
        if (!_nearest.IsNull()) device.DestroySampler(_nearest, null);
        _history[0]?.Dispose();
        _history[1]?.Dispose();
        _dof?.Dispose();
        _dofDepth?.Dispose();
        _dofHalf?.Dispose();
        _bloom?.Dispose();
        _adapt?.Dispose();
    }
}
