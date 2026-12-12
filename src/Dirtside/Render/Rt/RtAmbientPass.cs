using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render.Rt;

/// <summary>
/// RT: ambient occlusion by rays (shaders/rt_ambient.comp), in the place the screen-space pass (<see cref="SsaoPass"/>) ran. At half size: short
/// rays from every second pixel over the half of the sky its surface faces, then a blend with what the same surface had in the frames before;
/// at full size: a rebuild by depth. <see cref="Output"/> (R32F, General layout) is set 0 binding 3, which shade() reads for the sky and bounce
/// light exactly as it read the old pass's. <see cref="Bounce"/> (RGBA16F, General) is set 0 binding 8: the light one longer ray a pixel brings back from what it finds (T5), which shade() takes in place of the old two-colour sky.
/// How many rays and how far: <see cref="RayBudget.AoRays"/>, <see cref="RayBudget.AoDistance"/>. Allocates nothing after it is made.
/// </summary>
public sealed unsafe class RtAmbientPass : IDisposable
{
    /// <summary>Last frame's result is dropped where last frame's depth is off by more than this share of the depth expected (another surface stood there).</summary>
    public const float RejectShare = 0.06f;
    /// <summary>The most of a pixel the frames before may be (the newest frame is never less than a tenth).</summary>
    public const float MostHistory = 0.9f;
    /// <summary>The rebuild at full size: a half-size sample whose depth is off by this share weighs 1/e, and the fall-off by distance (in half-size pixels, squared).</summary>
    public const float DepthSharp = 0.01f, FallOff = 0.45f;
    /// <summary>A ray starts this much further off its surface for each metre from the camera.</summary>
    public const float BiasPerMetre = 0.002f;

    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Vector4 Params, More, Land, Burnt, Gain; }

    private readonly GpuContext _gpu;
    private readonly GpuImage _traced = null!;
    private readonly GpuImage[] _history = new GpuImage[2], _depth = new GpuImage[2];
    private readonly VkSampler _nearest, _linear;
    /// <summary>v0.3.8 (light, G15): how burnt the ground is round the focus, for the bounce rays.</summary>
    private readonly BurntNear _burnt = null!;
    private Vector4 _land, _burntAt, _gain = Vector4.One;
    private Dirtside.Ground.LandMap? _gainMap; private int _gainVersion = -1;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;
    private readonly FrameLighting _frame; // v0.3.8 (contract): set 0 is per frame slot, so its set is read each frame
    private int _turn;

    /// <summary>Full size, 1 open to 0 shut: what the old pass's Output was.</summary>
    public GpuImage Output { get; } = null!;
    /// <summary>Full size: rgb the bounce light (T5: what the long ray of each pixel brought back, blended and rebuilt as the occlusion is), a how far
    /// it is to be believed (0: none here, shade() keeps the old two-colour sky).</summary>
    public GpuImage Bounce { get; } = null!;
    /// <summary>v0.3.8 (contract): the half-size depth history (r linear depth in m, g frames blended so far), read only, for the shore track's set 0 binding 14
    /// (FrameLighting.ShoreDepthBinding). Two pictures used in turn: a Record writes <c>DepthHistory(Turn)</c> (after it, this frame's) and reads <c>DepthHistory(Turn ^ 1)</c>
    /// (the frame before's). Both are made with sampled use and stay in General layout; this pass writes them in compute and makes them readable before it returns.</summary>
    public GpuImage DepthHistory(int turn) => _depth[turn & 1];
    /// <summary>v0.3.8 (contract): which of the two depth histories the last <see cref="Record"/> wrote (it flips each Record).</summary>
    public int Turn => _turn;
    /// <summary>The size the rays are traced at.</summary>
    public int HalfWidth => _traced.Width;
    public int HalfHeight => _traced.Height;

    /// <summary>Half of a full size, rounded up: every full-size pixel has a half-size sample at or before it (sample q stands at pixel 2q).</summary>
    public static int Half(int full) => (full + 1) / 2;

    /// <summary>T5: whether half-size pixel (<paramref name="x"/>, <paramref name="y"/>) sends a bounce ray in frame <paramref name="frame"/>: every
    /// pixel when <paramref name="every"/> is 1 (<see cref="RayBudget.GiEvery"/>), with 2 every other one like a chessboard that swaps colours each
    /// frame. rt_ambient.comp ambBounceHere has the same rule.</summary>
    public static bool BounceHere(int x, int y, int frame, int every) => every < 2 || ((x + y + frame) & 1) == 0;

    /// <summary>Work groups of 8 that cover <paramref name="size"/> pixels.</summary>
    public static int Groups(int size) => (size + 7) / 8;

    /// <summary>Whether last frame's sample may be used: it had been traced (<paramref name="frames"/> at least 1) and its depth is what this surface's
    /// should have been then, within <see cref="RejectShare"/>. rt_ambient.comp blend() has the same rule.</summary>
    public static bool HistoryFits(float was, float expected, float frames) =>
        frames >= 0.5f && expected > 0f && MathF.Abs(was - expected) <= RejectShare * expected;

    /// <summary>The share of a pixel the frames before keep once <paramref name="frames"/> of them are blended: n / (n + 1), never more than <see cref="MostHistory"/>.</summary>
    public static float Keep(float frames) => frames <= 0f ? 0f : MathF.Min(frames / (frames + 1f), MostHistory);

    /// <summary>Where a still surface was last frame and how deep it should have been there (metres from the lens), as rt_ambient.comp blend()
    /// works it out: the pixel at <paramref name="uv"/> (0 to 1) with depth-buffer value <paramref name="depth"/> is taken back into the world
    /// through this frame's lens, made a point in metres (the division by w: without it the depth comes out as a ratio near 1, and every still
    /// pixel's history is thrown away), then put through last frame's lens. A depth of 0 or less (behind last frame's lens) fits nothing.</summary>
    public static (Vector2 Uv, float Depth) Before(Vector2 uv, float depth, in Matrix4x4 invViewProjNoJitter, in Matrix4x4 prevViewProj)
    {
        var world = Vector4.Transform(new Vector4(uv * 2f - Vector2.One, depth, 1f), invViewProjNoJitter);
        world /= world.W;
        var prev = Vector4.Transform(world, prevViewProj);
        return (new Vector2(prev.X, prev.Y) / MathF.Max(prev.W, 1e-6f) * 0.5f + new Vector2(0.5f), MathF.Min(prev.W, Far));
    }

    /// <summary>The largest depth kept (the sky's): rt_ambient.comp AMB_FAR.</summary>
    public const float Far = 60000f;

    /// <summary>Whether the frames before are forgotten this frame: a cut (<see cref="FrameInfo.Cut"/>), or TAA told to start afresh by its
    /// caller's settings (<see cref="PostSettings.TaaReset"/>) without the renderer's ResetHistory.</summary>
    public static bool Forgets(bool cut, bool taaReset) => cut || taaReset;

    /// <summary>The weights of the 4 x 4 half-size samples round full-size pixel (<paramref name="x"/>, <paramref name="y"/>), rows first, as the rebuild
    /// gives them: by distance and by how near each sample's depth is to the pixel's. They sum to 1; when no sample is at the pixel's depth the
    /// nearest in depth has it all. A sample off the half-size picture (<paramref name="halfWidth"/> x <paramref name="halfHeight"/>) is the one on
    /// its edge, and its distance is that one's, as in the shader; <paramref name="depths"/> are given the same way. Returns the half-size place
    /// of the first sample before that clamp.</summary>
    public static (int X, int Y) RebuildWeights(int x, int y, int halfWidth, int halfHeight, ReadOnlySpan<float> depths, float centre, Span<float> weights)
    {
        var at = new Vector2(x, y) * 0.5f;
        var (baseX, baseY) = ((int)MathF.Floor(at.X) - 1, (int)MathF.Floor(at.Y) - 1);
        float sum = 0f, best = float.MaxValue; var nearest = 0;
        for (var i = 0; i < 16; i++)
        {
            var gap = MathF.Abs(depths[i] - centre) / MathF.Max(centre, 1e-3f);
            var d = new Vector2(Math.Clamp(baseX + i % 4, 0, halfWidth - 1), Math.Clamp(baseY + i / 4, 0, halfHeight - 1)) - at;
            weights[i] = MathF.Exp(-gap / DepthSharp) * MathF.Exp(-FallOff * d.LengthSquared());
            sum += weights[i];
            if (gap < best) { best = gap; nearest = i; }
        }
        if (sum > 1e-4f)
            for (var i = 0; i < 16; i++) weights[i] /= sum;
        else
            for (var i = 0; i < 16; i++) weights[i] = i == nearest ? 1f : 0f;
        return (baseX, baseY);
    }

    public RtAmbientPass(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _gpu = gpu;
        _frame = frame;
        try
        {
            var usage = VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit;
            var (halfWidth, halfHeight) = (Half(scene.Width), Half(scene.Height));
            const VkFormat colour = VkFormat.R16G16B16A16SFloat; // a basic storage format on every card
            _traced = new GpuImage(gpu, halfWidth, halfHeight, colour, usage);
            for (var i = 0; i < 2; i++)
            {
                _history[i] = new GpuImage(gpu, halfWidth, halfHeight, colour, usage);
                _depth[i] = new GpuImage(gpu, halfWidth, halfHeight, colour, usage); // r linear depth, g frames blended (two-channel storage is not on every card)
            }
            Output = new GpuImage(gpu, scene.Width, scene.Height, VkFormat.R32SFloat, usage);
            Bounce = new GpuImage(gpu, scene.Width, scene.Height, colour, usage);
            _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _linear = Sync.CreateSampler(gpu, VkFilter.Linear);
            _burnt = new BurntNear(gpu);
            // Everything starts open and never traced, in the layout it keeps, so nothing ever reads a picture nobody wrote.
            gpu.SubmitAndWait(commands =>
            {
                Clear(commands, _traced, 0f, 1f); Clear(commands, Output, 1f, 1f); Clear(commands, Bounce, 0f, 0f); // a 0: no bounce light yet
                for (var i = 0; i < 2; i++) { Clear(commands, _history[i], 0f, 1f); Clear(commands, _depth[i], 0f, 0f); }
            });
            // A set for each of this frame's velocity target (two, used in turn by PostPass) and each of the two history pictures to write.
            _sets = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.CombinedImageSampler), // 0 scene depth
                new Binding(VkDescriptorType.StorageImage),         // 1 traced, half size
                new Binding(VkDescriptorType.StorageImage),         // 2 last frame's result
                new Binding(VkDescriptorType.StorageImage),         // 3 occlusion out, full size
                new Binding(VkDescriptorType.StorageImage),         // 4 bounce out, full size
                new Binding(VkDescriptorType.CombinedImageSampler), // 5 velocity
                new Binding(VkDescriptorType.StorageImage),         // 6 this frame's result
                new Binding(VkDescriptorType.StorageImage),         // 7 last frame's depth and frame count
                new Binding(VkDescriptorType.StorageImage),         // 8 this frame's
                new Binding(VkDescriptorType.CombinedImageSampler), // 9 v0.3.8 (light, G15): the land map (BindLand; the burnt picture until then)
                new Binding(VkDescriptorType.CombinedImageSampler), // 10 how burnt the ground is round the focus
            ], 4);
            for (var slot = 0; slot < 2; slot++)
                for (var turn = 0; turn < 2; turn++)
                {
                    var set = slot * 2 + turn;
                    _sets.WriteSampled(set, 0, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
                    _sets.WriteStorage(set, 1, _traced.View);
                    _sets.WriteStorage(set, 2, _history[1 - turn].View);
                    _sets.WriteStorage(set, 3, Output.View);
                    _sets.WriteStorage(set, 4, Bounce.View);
                    _sets.WriteSampled(set, 5, scene.Velocity[slot].View, _nearest, SceneTargets.VelocityReadLayout);
                    _sets.WriteStorage(set, 6, _history[turn].View);
                    _sets.WriteStorage(set, 7, _depth[1 - turn].View);
                    _sets.WriteStorage(set, 8, _depth[turn].View);
                    _sets.WriteSampled(set, 9, _burnt.Image.View, _linear, VkImageLayout.ShaderReadOnlyOptimal);
                    _sets.WriteSampled(set, 10, _burnt.Image.View, _linear, VkImageLayout.ShaderReadOnlyOptimal);
                }
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout],
                [new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }],
                null);
            _pipeline = Pipelines.CreateCompute(gpu, _layout, "rt_ambient.comp");
        }
        catch
        {
            Dispose(); // a missing shader: free what was made
            throw;
        }
    }

    private static void Clear(CommandBuffer commands, GpuImage image, float rgb, float a)
    {
        image.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
            VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
        var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(image.Format == VkFormat.R32SFloat ? a : rgb, rgb, rgb, a) };
        commands.ClearColorImage(image.Image, VkImageLayout.TransferDstOptimal, &clear, [image.FullRange]);
        image.Transition(commands, VkImageLayout.General, VkPipelineStageFlags.TransferBit,
            VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.FragmentShaderBit,
            VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
    }

    /// <summary>v0.3.8 (light, G15): the bounce rays read the land's own colour from <paramref name="land"/> (GroundPass.Map.Land, kept in ShaderReadOnlyOptimal). Once,
    /// when the ground exists (a descriptor write waits for the card).</summary>
    public void BindLand(GpuImage land)
    {
        for (var set = 0; set < 4; set++)
            _sets.WriteSampled(set, 9, land.View, _linear, VkImageLayout.ShaderReadOnlyOptimal);
    }

    /// <summary>v0.3.8 (light, G15): each frame before it is recorded (the rules stand still): where the land map lies (<paramref name="mapScale"/> one over its width,
    /// 0 none; the picture's origin on the map), a few more rows of how burnt the ground is round <paramref name="focus"/> (picture m), and the land's mean colour, so
    /// the land's colour only shifts the look's ground bounce (planet.json look.bounce) from place to place and doesn't change it on the whole.</summary>
    public void Land(Dirtside.Sim.Earth earth, float mapScale, double originX, double originZ, Vector3 focus)
    {
        _burnt.Step(earth, focus.X + originX, focus.Z + originZ);
        var map = Dirtside.Ground.LandMap.Current;
        if (map is not null && (map != _gainMap || map.Version != _gainVersion))
        {
            (_gainMap, _gainVersion) = (map, map.Version);
            if (map.Version >= 1) _gain = LandGain(map.Pixels);
        }
        _land = new Vector4(mapScale > 0f && map is not null && map.Version >= 1 ? mapScale : 0f, (float)originX, (float)originZ, 0f);
    }

    private static readonly float[] Linear = MakeLinear();
    private static float[] MakeLinear() { var t = new float[256]; for (var i = 0; i < 256; i++) t[i] = MathF.Pow(i / 255f, 2.2f); return t; }

    /// <summary>One over the land map's mean colour (linear, as rt_ambient.comp reads it), from its smallest level (128 squared).</summary>
    public static Vector4 LandGain(ReadOnlySpan<uint> pixels)
    {
        int at = 0, side = Dirtside.Ground.LandMap.Side;
        for (var m = 1; m < Dirtside.Ground.LandMap.Levels; m++) { at += side * side; side /= 2; }
        if (at + side * side > pixels.Length) return Vector4.One;
        double r = 0, g = 0, b = 0;
        foreach (var p in pixels.Slice(at, side * side)) { r += Linear[p & 255]; g += Linear[p >> 8 & 255]; b += Linear[p >> 16 & 255]; }
        var n = (double)side * side;
        return new Vector4((float)(n / Math.Max(r, n * 1e-3)), (float)(n / Math.Max(g, n * 1e-3)), (float)(n / Math.Max(b, n * 1e-3)), 0f);
    }

    /// <summary>Record after SceneTargets.EndDepthPrepass (depth and this frame's velocity are readable) and before the opaque shading pass.
    /// <paramref name="velocitySlot"/> is the velocity target this frame's prepass wrote (PostPass.NextSlot). After a cut (<see cref="FrameInfo.Cut"/>)
    /// or when <paramref name="taaReset"/> (the flag the post pass gets, <see cref="PostSettings.TaaReset"/>) the frames before are forgotten.</summary>
    public void Record(CommandBuffer commands, in FrameInfo frame, int velocitySlot, bool taaReset)
    {
        var forget = Forgets(frame.Cut, taaReset);
        _burnt.Record(commands); // v0.3.8 (light, G15): a finished fill of the burnt picture
        if (_burnt.Holds) { _land.W = 1f; _burntAt = new Vector4(_burnt.Corner, 1f / (BurntNear.Side * BurntNear.Metres), 0f); }
        // The land map may have been sent this frame (GroundPass's Record): its copy finishes before the rays read it.
        Sync.Memory(commands, VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
        // Last frame's shading read Output and Bounce; this frame overwrites them.
        Sync.Memory(commands, VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit,
            VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        _turn ^= 1;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[(velocitySlot & 1) * 2 + _turn]], []);
        var more = new Vector4(DepthSharp, FallOff, Dirtside.Crowd.HeldView.Sliver, BiasPerMetre);
        for (var mode = 0; mode < 3; mode++)
        {
            commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero,
                new Push { Params = new Vector4(mode, forget ? 1f : 0f, RejectShare, MostHistory), More = more, Land = _land, Burnt = _burntAt, Gain = _gain });
            if (mode < 2)
                commands.Dispatch(Groups(_traced.Width), Groups(_traced.Height), 1);
            else
                commands.Dispatch(Groups(Output.Width), Groups(Output.Height), 1);
            Sync.ComputeToRead(commands);
        }
    }

    /// <summary>Safe after a failed constructor.</summary>
    public void Dispose()
    {
        if (!_pipeline.IsNull()) _gpu.Device.DestroyPipeline(_pipeline, null);
        if (!_layout.IsNull()) _gpu.Device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_nearest.IsNull()) _gpu.Device.DestroySampler(_nearest, null);
        if (!_linear.IsNull()) _gpu.Device.DestroySampler(_linear, null);
        _burnt?.Dispose();
        _traced?.Dispose();
        foreach (var image in _history) image?.Dispose();
        foreach (var image in _depth) image?.Dispose();
        Output?.Dispose();
        Bounce?.Dispose();
    }
}
