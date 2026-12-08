using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>Particles made afresh each frame as a pure function of time (vehicle exhaust, track spray, gun smoke),
/// drawn and lit with the debris.</summary>
public interface IParticleSource
{
    void Emit(float time, List<ParticlePass.DebrisGpu> into);
}

/// <summary>One ground blast's debris, following its volume's age (so loops and speed match the explosion).</summary>
/// <summary>Debris of one burst. <paramref name="Rate"/>: debris seconds per scene second from the instance's start
/// (1 = real time); null = the instance's own speed (the approved stage 1 blasts).</summary>
public sealed record ParticleBlast(VolumeInstance Instance, float Life, Particle[] Debris, float? Rate = null)
{
    public float Age(float time) => Rate is { } r ? (time - Instance.StartTime) * r : Instance.Age(time, Life);
}

/// <summary>
/// Debris, sparks and falling snow. Per frame:
/// <see cref="Prepare"/> (CPU) evaluates every blast's debris in closed form (Emitters.PositionAt, the tested code),
/// sorts it back to front and writes it to a mapped buffer; <see cref="RecordCompute"/> runs particle.comp, which
/// lights each particle once (cascades x smoke shadow, sky, snow bounce, blast lights) and makes the falling snow
/// (closed form in time, world-periodic tiles round the camera); <see cref="Draw"/> draws every particle as a
/// screen-aligned tapered ribbon (particle.vert/frag), premultiplied alpha, depth tested, no depth writes.
/// Snow is drawn first, then the sorted debris.
/// </summary>
public sealed unsafe class ParticlePass : IParticleEffect, IDisposable
{
    public const int MaxDebris = 16384;
    /// <summary>GPU-only kind for a clod that has landed (particle_common.glsl KIND_CLOD_LANDED).</summary>
    public const float LandedClodKind = 8f;
    public const int SnowFar = 3200, SnowMid = 2600, SnowNear = 240;
    public const int MaxSnow = SnowFar + SnowMid + SnowNear;

    [StructLayout(LayoutKind.Sequential)]
    public struct DebrisGpu
    {
        public Vector4 Head;   // xyz, width (m)
        public Vector4 Tail;   // xyz, width (m)
        public Vector4 Colour; // albedo or emission colour, alpha
        public Vector4 Params; // kind, spin angle, emission strength, tint
    }

    /// <summary>Push constant bytes (particle_common.glsl Push: eight vec4).</summary>
    public static int PushSize => Marshal.SizeOf<Push>();

    [StructLayout(LayoutKind.Sequential)]
    private struct Push
    {
        public Vector4 Info;   // x debris count, y snow count, z time, w focus distance (m)
        public Vector4 Far, FarB, Mid, MidB, Near, NearB; // layer: centre xyz + tile; count, flake size, alpha, first index
        public Vector4 Draw;   // x pixels per (metre / distance), y near-flake blur (px), z min radius (px), w 0
    }

    /// <summary>Bytes per lit particle (particle_common.glsl Lit: six vec4).</summary>
    public const int OutStride = 96;

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly SceneTargets _scene;
    private readonly VkBuffer _input, _output;
    private readonly VmaAllocation _inputAllocation, _outputAllocation;
    private readonly nint _inputMapped;
    private readonly VkSampler _depthSampler;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _compute, _draw;
    private readonly DebrisGpu[] _staging = new DebrisGpu[MaxDebris];
    private readonly float[] _keys = new float[MaxDebris];
    private readonly int[] _order = new int[MaxDebris]; private readonly Comparison<int> _byKey;
    private Push _push;
    private int _debris;

    public List<ParticleBlast> Blasts { get; } = [];
    /// <summary>Particle sources evaluated each frame at <see cref="SourceTime"/> (null: the frame time).</summary>
    public List<IParticleSource> Sources { get; } = [];
    public float? SourceTime { get; set; }
    private readonly List<DebrisGpu> _emitted = [];
    /// <summary>The camera the snow tiles follow (its focus and zoom).</summary>
    public OrbitCamera? Camera { get; set; }
    public float Aspect { get; set; } = 16f / 9f;
    public bool Snow { get; set; } = true;
    /// <summary>Time the falling snow follows; null = the frame time. The live window passes a time that never wraps,
    /// so the snow does not jump when the explosion loop starts again.</summary>
    public float? SnowTime { get; set; }
    /// <summary>Debris particles drawn in the last prepared frame.</summary>
    public int LastDebris => _debris;
    public long Bytes { get; }

    public ParticlePass(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _byKey = (a, b) => { var k = _keys[a].CompareTo(_keys[b]); return k != 0 ? k : a.CompareTo(b); };
        _gpu = gpu;
        _frame = frame;
        _scene = scene;
        var device = gpu.Device;
        try
        {
            var inSize = (ulong)(MaxDebris * Marshal.SizeOf<DebrisGpu>());
            var outSize = (ulong)((MaxDebris + MaxSnow) * OutStride);
            Check(gpu.Allocator.CreateBuffer(
                new VkBufferCreateInfo { Size = (ByteSize)(long)inSize, Usage = VkBufferUsageFlags.StorageBufferBit },
                new VmaAllocationCreateInfo
                {
                    Usage = VmaMemoryUsage.Auto,
                    Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
                },
                out var input, out var inputAllocation, out var inputInfo), "particle input buffer");
            _input = input;
            _inputAllocation = inputAllocation;
            _inputMapped = (nint)inputInfo.PMappedData;
            Check(gpu.Allocator.CreateBuffer(
                new VkBufferCreateInfo { Size = (ByteSize)(long)outSize, Usage = VkBufferUsageFlags.StorageBufferBit },
                new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
                out var output, out var outputAllocation, out VmaAllocationInfo _), "particle buffer");
            _output = output;
            _outputAllocation = outputAllocation;
            Bytes = (long)(inSize + outSize);

            _depthSampler = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _sets = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.StorageBuffer),
                new Binding(VkDescriptorType.StorageBuffer),
                new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.CombinedImageSampler),
            ]);
            _sets.WriteBuffer(0, 0, VkDescriptorType.StorageBuffer, _input, new ByteSize64(inSize));
            _sets.WriteBuffer(0, 1, VkDescriptorType.StorageBuffer, _output, new ByteSize64(outSize));
            _sets.WriteSampled(0, 2, scene.DepthView, _depthSampler, SceneTargets.DepthReadLayout);
            _sets.WriteSampled(0, 3, scene.VolumeDepth.View, _depthSampler, VkImageLayout.General);

            var stages = VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
            var push = new VkPushConstantRange { StageFlags = stages, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _compute = Pipelines.CreateCompute(gpu, _layout, "particle.comp");
            _draw = Pipelines.CreateGraphics(gpu, _layout, "particle.vert", "particle.frag", null,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static void Check(VkResult result, string what)
    {
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the {what}: {result}");
    }

    /// <summary>Adds the debris of every ground blast in <paramref name="volumes"/> (smoke has none).</summary>
    public void AddBlasts(VolumePass volumes, Func<float, float, float> ground)
    {
        foreach (var v in volumes.Instances)
        {
            var asset = volumes.AssetFor(v);
            if (!asset.Burns)
                continue;
            // Debris leaves the ground surface (the volume's pivot sits a little below it).
            var origin = new Vector3(v.Position.X, ground(v.Position.X, v.Position.Z), v.Position.Z);
            Blasts.Add(new ParticleBlast(v, asset.Life, Emitters.BlastDebris(origin, v.Seed * 7919 + 13, ground, v.Scale)));
        }
    }

    /// <summary>Colour, alpha, emission of one debris particle at an age (the look of each kind).</summary>
    public static DebrisGpu Appearance(Particle p, float age, float fade, Vector3 head, Vector3 tail, (float Head, float Tail) width)
    {
        var t = MathF.Max(age - p.Delay, 0f);
        var vis = Emitters.Visibility(p, age) * fade;
        Vector3 colour;
        float alpha, emission = 0f;
        switch (p.Kind)
        {
            case ParticleKind.Spark:
            {
                var hot = Math.Clamp(1f - t / p.Life, 0f, 1f);
                colour = Vector3.Lerp(new Vector3(1f, 0.3f, 0.05f), new Vector3(1f, 0.68f, 0.3f), hot);
                alpha = vis;
                emission = 10f + 24f * hot * hot;
                break;
            }
            case ParticleKind.Finger:
                colour = new Vector3(0.036f, 0.022f, 0.012f) * (0.7f + 0.6f * p.Tint);
                alpha = 0.97f * vis;
                // The root glows from the fire for a moment.
                emission = 12f * MathF.Exp(-t / 0.28f);
                break;
            case ParticleKind.SnowSpike:
                colour = new Vector3(0.8f, 0.81f, 0.83f) * (0.9f + 0.1f * p.Tint);
                alpha = 0.65f * vis;
                emission = 6f * MathF.Exp(-t / 0.1f);
                break;
            case ParticleKind.SnowPuff:
                colour = new Vector3(0.82f, 0.83f, 0.85f);
                alpha = 0.4f * vis;
                break;
            case ParticleKind.Flame:
            {
                var hot = Math.Clamp(1f - t / p.Life, 0f, 1f);
                colour = Vector3.One;
                alpha = vis;
                emission = 6f + 22f * hot;
                break;
            }
            case ParticleKind.Grain:
                colour = new Vector3(0.04f, 0.029f, 0.02f) * (0.7f + 0.6f * p.Tint);
                alpha = vis;
                break;
            default: // clod: dark earth, some grey frozen lumps, some redder clay; lighter or darker by Tint
            {
                var family = Emitters.Variation(p);
                var earth = family < 0.25f ? new Vector3(0.078f, 0.07f, 0.062f)
                    : family > 0.8f ? new Vector3(0.088f, 0.052f, 0.032f)
                    : new Vector3(0.07f, 0.05f, 0.034f);
                colour = earth * (0.6f + 0.8f * p.Tint);
                alpha = vis;
                break;
            }
        }
        var spin = p.Phase + p.Spin * MathF.Min(t, p.LandTime);
        // A clod lying on the snow is drawn with its contact shadow and splash (particle.frag, LandedClodKind).
        var kind = p.Kind == ParticleKind.Clod && t >= p.LandTime ? LandedClodKind : (float)p.Kind;
        return new DebrisGpu
        {
            Head = new Vector4(head, width.Head),
            Tail = new Vector4(tail, width.Tail),
            Colour = new Vector4(colour, alpha),
            Params = new Vector4(kind, spin, emission, p.Tint),
        };
    }

    public void Prepare(in FrameInfo frame)
    {
        var eye = frame.CameraPosition;
        var n = 0;
        foreach (var blast in Blasts)
        {
            var v = blast.Instance;
            var age = blast.Age(frame.Time);
            if (!(age >= 0f))
                continue;
            // A looping copy fades its debris with its smoke (VolumeInstance.FadeShare), so the restart is invisible.
            var fade = 1f;
            if (v.Loop)
            {
                var share = age / blast.Life;
                fade = share <= 1f - VolumeInstance.FadeShare ? 1f : Math.Clamp((1f - share) / VolumeInstance.FadeShare, 0f, 1f);
            }
            foreach (var p in blast.Debris)
            {
                if (n >= MaxDebris)
                    break;
                if (Emitters.Visibility(p, age) * fade <= 0f)
                    continue;
                var (head, tail) = Emitters.Streak(p, age);
                var g = Appearance(p, age, fade, head, tail, Emitters.Widths(p, age));
                _staging[n] = g;
                _keys[n] = -Vector3.DistanceSquared(eye, 0.5f * (head + tail)); // far first
                n++;
            }
        }
        var sourceTime = SourceTime ?? frame.Time;
        foreach (var source in Sources)
        {
            _emitted.Clear();
            source.Emit(sourceTime, _emitted);
            foreach (var g in _emitted)
            {
                if (n >= MaxDebris)
                    break;
                _staging[n] = g;
                var mid = 0.5f * (new Vector3(g.Head.X, g.Head.Y, g.Head.Z) + new Vector3(g.Tail.X, g.Tail.Y, g.Tail.Z));
                _keys[n] = -Vector3.DistanceSquared(eye, mid);
                n++;
            }
        }
        // Stable order for equal keys, so two captures are identical.
        // v0.1.3 (perf, playtests 11-12): sorted in place in kept arrays (key, then the place it came in: the same order as before), not by a new list a frame.
        var order = _order.AsSpan(0, n);
        for (var i = 0; i < n; i++)
            order[i] = i;
        order.Sort(_byKey);
        var dst = new Span<DebrisGpu>((void*)_inputMapped, MaxDebris);
        for (var i = 0; i < n; i++)
            dst[i] = _staging[order[i]];
        if (n > 0)
        {
            var flushed = _gpu.Allocator.FlushAllocation(_inputAllocation, ByteSize.Zero, (ByteSize)(n * Marshal.SizeOf<DebrisGpu>()));
            if (flushed != VkResult.Success)
                throw new InvalidOperationException($"Could not flush the particle buffer: {flushed}");
        }
        _debris = n;

        // Snow: three world-periodic tiles of flakes round the view. Far: always, over the whole field; mid and near:
        // only when zoomed in (near = a few large blurred flakes just in front of the lens).
        var camera = Camera;
        var focus = camera?.Focus ?? Vector3.Zero;
        var width = camera?.ViewWidthMetres ?? 40f;
        var forward = Vector3.Normalize(focus - eye);
        var distance = Vector3.Distance(focus, eye);
        var midAlpha = 1f - SmoothStep(30f, 60f, width);
        var nearAlpha = 1f - SmoothStep(14f, 28f, width);
        var snow = Snow ? MaxSnow : 0;
        _push = new Push
        {
            Info = new Vector4(n, snow, SnowTime ?? frame.Time, distance),
            Far = new Vector4(focus + new Vector3(0f, 22f, 0f), 120f),
            FarB = new Vector4(SnowFar, 0.13f, 0.95f, 0f),
            Mid = new Vector4(eye + forward * MathF.Min(26f, distance * 0.5f), 34f),
            MidB = new Vector4(SnowMid, 0.05f, 0.8f * midAlpha, SnowFar),
            Near = new Vector4(eye + forward * 6.5f, 9f),
            NearB = new Vector4(SnowNear, 0.03f, 0.85f * nearAlpha, SnowFar + SnowMid),
            Draw = new Vector4(frame.PixelsPerRadian, 4.5f, 0.6f, 0f),
        };
    }

    private static float SmoothStep(float a, float b, float x)
    {
        var t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private int Total => _debris + (int)_push.Info.Y;

    public void RecordCompute(CommandBuffer commands, in FrameInfo frame)
    {
        if (Total == 0)
            return;
        // Last frame's vertex reads of the lit particles finish before this frame's compute rewrites them.
        Sync.Memory(commands, VkPipelineStageFlags.VertexShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _compute);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[0]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
            ByteSize.Zero, _push);
        commands.Dispatch((Total + 63) / 64, 1, 1);
        // The lit particles are read by the vertex shader of the draw that follows.
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.VertexShaderBit,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (Total == 0)
            return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _draw);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set, _sets[0]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
            ByteSize.Zero, _push);
        commands.Draw(Total * 6, 1, 0, 0);
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        foreach (var p in new[] { _compute, _draw })
            if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_depthSampler.IsNull()) device.DestroySampler(_depthSampler, null);
        if (!_input.IsNull()) _gpu.Allocator.DestroyBuffer(_input, _inputAllocation);
        if (!_output.IsNull()) _gpu.Allocator.DestroyBuffer(_output, _outputAllocation);
    }
}
