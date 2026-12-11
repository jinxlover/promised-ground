using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// track/render-perf (8 December 2026, step 7 of the smoke and anti-aliasing research): the fog grid for far and old smoke. The 32 marched
/// clouds (<see cref="VolumePass"/>) are for smoke that is young and near; what is left when one ends, one that had to give its slot up,
/// and a blast no slot was worth, go on here as soft puffs (up to <see cref="MostPuffs"/>), for a fixed cost however many there are.
/// Each frame the puffs are poured into a grid over the picture (<see cref="Across"/> x <see cref="Down"/> cells, <see cref="Slices"/> deep,
/// shaders/fog_*.comp), every cell is lit (the sun through the shadow cascades, so walls, wrecks and soldiers cast shafts through the smoke;
/// the sky; fires; laser bolts), summed along each ray and laid over the picture by depth, before the marched clouds go over it.
/// The puffs drift with the wind, rise a little, spread and thin out. Nothing is allocated after it is made.
/// v0.1.6 (item 6, the owner: a fresh puff looked "very harsh", square blotches and a hard-edged block): each cell was sampled at one fixed point, the same every frame,
/// so a puff smaller than a cell's depth (slices are 12% of their distance deep) showed in steps, and its 15-pixel cells showed through the plain linear filter. Now each
/// frame samples a different point inside every cell (a low-discrepancy walk) and keeps look.linger.keep (per sixtieth of a second) of the last frame's grid, reprojected, so over a few frames every
/// cell holds the average over its whole volume; the picture reads the grid through a smooth (B-spline) filter across, so no cell edge shows. Up to all the puffs
/// reach a group of cells (before, past 128 the rest were dropped in that 8 x 8 block).
/// v0.3.8 (air, G24): close up, the grid also holds a thin dust over the ground near the focus (look.air, frame.lookAir), lit by the sun through the
/// shadows, so a low sun throws shafts through it; then it runs even with no puffs. At wide views there is no dust and nothing changes.
/// </summary>
public sealed unsafe class FogGrid : IDisposable
{
    public const int Across = 128, Down = 72, Slices = 64, MostPuffs = 256;
    /// <summary>Farthest the grid reaches along a ray (m); smoke beyond is not drawn.</summary>
    public const float Far = 3000f;

    [StructLayout(LayoutKind.Sequential)] private struct PuffGpu { public Vector4 At, Look, More; }
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Vector4 Params, Wind, Eye; }

    private struct Puff
    {
        public bool Used;
        public double Start;
        public Vector2 Air; // v0.1.7 (item 6, review): how far the air had gone when it was hung; it drifts the way the air has gone since
        public float Life, Radius, Grow, Density, Rise, Seed, Ragged;
        public Vector3 At, Albedo;
    }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly SceneTargets _scene;
    /// <summary>Two scatter grids, this frame's and last frame's (kept and reprojected), taking turns.</summary>
    private readonly GpuVolume[] _scatter = new GpuVolume[2];
    private readonly GpuVolume _summed = null!;
    private readonly UploadBuffer _up = null!; // v0.2 (frames): copied to the card at the submit
    private VkBuffer _buffer => _up.Buffer;
    private nint _mapped => (nint)_up.Data;
    private readonly VkSampler _linear, _nearest;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _inject, _integrate, _apply;
    private readonly Puff[] _puffs = new Puff[MostPuffs];
    private readonly PuffGpu[] _drawn = new PuffGpu[MostPuffs];
    private int _next, _count, _turn;
    /// <summary>v0.3.8 (air): the grid is drawn this frame (puffs, or dust near the focus).</summary>
    private bool _on;
    private Push _push;
    /// <summary>Last frame's unjittered view-projection and eye, for the grid kept from it; false when there is nothing worth keeping (none drawn, a cut, the zero point moved).</summary>
    private Matrix4x4 _lastViewProj; private Vector3 _lastEye; private bool _kept; private long _lastTick;

    /// <summary>The live battle's clock (s) and wind (m/s), set by the effects each frame.</summary>
    public double Now { get; set; }
    public Vector3 Wind { get; set; }
    /// <summary>Puffs alive in the last prepared frame, and the most there have been.</summary>
    public int Alive => _count;
    public int Most { get; private set; }

    public FogGrid(GpuContext gpu, FrameLighting frame, SceneTargets scene, VolumePass volumes)
    {
        _gpu = gpu; _frame = frame; _scene = scene; var device = gpu.Device;
        try
        {
            var usage = VkImageUsageFlags.StorageBit | VkImageUsageFlags.SampledBit;
            _scatter[0] = new GpuVolume(gpu, Across, Down, Slices, VkFormat.R16G16B16A16SFloat, usage);
            _scatter[1] = new GpuVolume(gpu, Across, Down, Slices, VkFormat.R16G16B16A16SFloat, usage);
            _summed = new GpuVolume(gpu, Across, Down, Slices, VkFormat.R16G16B16A16SFloat, usage);
            gpu.SubmitAndWait(c =>
            {
                foreach (var v in new[] { _scatter[0], _scatter[1], _summed })
                    v.Transition(c, VkImageLayout.General, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.ComputeShaderBit,
                        VkAccessFlags.None, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
            });
            var bytes = (ByteSize)(MostPuffs * sizeof(PuffGpu));
            _up = new UploadBuffer(gpu, (long)bytes, VkBufferUsageFlags.StorageBufferBit);
            _linear = Sync.CreateSampler(gpu, VkFilter.Linear);
            _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _sets = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.StorageBuffer), new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.StorageImage),
                new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.CombinedImageSampler),
            ], 2);
            for (var k = 0; k < 2; k++) // set k writes scatter grid k and reads the other as last frame's
            {
                _sets.WriteBuffer(k, 0, VkDescriptorType.StorageBuffer, _buffer, new ByteSize64((ulong)(MostPuffs * sizeof(PuffGpu))));
                _sets.WriteStorage(k, 1, _scatter[k].View);
                _sets.WriteStorage(k, 2, _summed.View);
                _sets.WriteSampled(k, 3, _summed.View, _linear, VkImageLayout.General);
                _sets.WriteSampled(k, 4, volumes.Noise.View, volumes.NoiseSampler, VkImageLayout.ShaderReadOnlyOptimal);
                _sets.WriteSampled(k, 5, scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
                _sets.WriteStorage(k, 6, scene.ColorView);
                _sets.WriteSampled(k, 7, _scatter[1 - k].View, _linear, VkImageLayout.General);
            }
            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _inject = Pipelines.CreateCompute(gpu, _layout, "fog_inject.comp");
            _integrate = Pipelines.CreateCompute(gpu, _layout, "fog_integrate.comp");
            _apply = Pipelines.CreateCompute(gpu, _layout, "fog_apply.comp");
        }
        catch { Dispose(); throw; }
    }

    /// <summary>A puff of smoke that hangs: centred at <paramref name="at"/> (picture place), <paramref name="radius"/> metres, spreading by
    /// <paramref name="grow"/> times its size over its <paramref name="life"/> seconds and thinning to nothing; <paramref name="density"/> is
    /// its extinction at the centre (1/m), <paramref name="albedo"/> its colour, <paramref name="ragged"/> how much the noise tears it (0..1).
    /// When all are taken, the oldest gives way.</summary>
    public void Add(Vector3 at, float radius, float density, Vector3 albedo, float life, double start, float grow = 1.6f, float rise = 0.25f, float ragged = 0.8f, float seed = 0)
    {
        if (radius <= 0.1f || density <= 0 || life <= 0) return;
        var slot = -1; var oldest = double.MaxValue;
        for (var k = 0; k < MostPuffs; k++)
        {
            var i = (_next + k) % MostPuffs;
            if (!_puffs[i].Used) { slot = i; break; }
            var ends = _puffs[i].Start + _puffs[i].Life; if (ends < oldest) { oldest = ends; slot = i; }
        }
        _next = (slot + 1) % MostPuffs;
        _puffs[slot] = new Puff { Used = true, Start = start, Air = WindNow.Travelled, Life = life, Radius = radius, Grow = MathF.Max(grow, 1), Density = density, Rise = rise, Seed = seed, Ragged = Math.Clamp(ragged, 0, 1), At = at, Albedo = albedo };
    }

    /// <summary>The picture's zero point moved: everything that stood at p stands at p + by now.</summary>
    public void Shift(Vector3 by) { for (var i = 0; i < MostPuffs; i++) _puffs[i].At += by; if (by != Vector3.Zero) _kept = false; }

    /// <summary>Before the frame constants go up: the puffs as they are now, and the grid's numbers (FrameConstants.Fog).</summary>
    public void Prepare(in FrameInfo frame, ref FrameConstants constants)
    {
        _count = 0; var linger = Sim.Battle.BattleData.GameLook.Linger ?? new Sim.Battle.BattleData.LingerLook(); var fadeIn = MathF.Max(0.01f, linger.FadeIn);
        for (var i = 0; i < MostPuffs; i++)
        {
            ref var p = ref _puffs[i]; if (!p.Used) continue;
            var t = (float)(Now - p.Start); if (t > p.Life) { p.Used = false; continue; } if (t < 0) continue;
            var share = t / p.Life;
            // It spreads (fast at first), drifts with the wind and rises a little; spreading thins it, and it fades in its last third.
            var spread = 1 + (p.Grow - 1) * (1 - MathF.Exp(-3 * share)) / (1 - MathF.Exp(-3));
            var radius = p.Radius * spread;
            var density = p.Density / (spread * spread) * Smooth(0, fadeIn, t) * (1 - Smooth(0.66f, 1, share)) /* fades in (look.linger.fadeIn) as the marched cloud fades out */;
            var at = p.At + WindNow.Along(Wind, p.Air) * t * 0.85f + new Vector3(0, p.Rise * t, 0);
            if (density < 1e-4f || frame.Beyond(at, radius)) continue;
            _drawn[_count++] = new PuffGpu { At = new Vector4(at, radius), Look = new Vector4(p.Albedo, density), More = new Vector4(p.Seed, p.Ragged, 0, 0) };
        }
        Most = Math.Max(Most, _count);
        // v0.3.8 (air, G24): the grid also runs with no puffs while there is dust in the air near the focus (frame.lookAir.x, filled before this by
        // LookSlots.Air: the dust times the close-up share). At wide views that is 0, and with no puffs nothing is recorded, as before.
        _on = _count > 0 || constants.LookAir.X > 0f;
        constants.Fog = new Vector4(Slices, Far, _on ? 1 : 0, 1);
        // Last frame's grid is kept only if it was drawn and the view it was drawn from is the one the frame says came before (no cut, no skipped frame).
        var eye = new Vector3(constants.Camera.X, constants.Camera.Y, constants.Camera.Z);
        // look.linger.keep is the share kept per sixtieth of a second, so the puffs settle in the same time at any frame rate (a share per frame settled
        // three times slower at 20 frames a second than at 60).
        var tick = System.Diagnostics.Stopwatch.GetTimestamp(); var dt = _lastTick == 0 ? 1 / 60.0 : Math.Clamp((tick - _lastTick) / (double)System.Diagnostics.Stopwatch.Frequency, 0, 0.25); _lastTick = tick;
        var keep = _kept && constants.PrevViewProj == _lastViewProj ? Math.Clamp(MathF.Pow(Math.Clamp(linger.Keep, 0f, 0.97f), (float)(dt * 60)), 0f, 0.97f) : 0f;
        var lastEye = _lastEye; _lastViewProj = constants.ViewProjNoJitter; _lastEye = eye; _kept = _on;
        if (!_on) return;
        if (_count > 0)
        {
            _drawn.AsSpan(0, _count).CopyTo(new Span<PuffGpu>((void*)_mapped, MostPuffs));
            _up.Flush((long)_count * sizeof(PuffGpu));
        }
        _turn ^= 1;
        _push = new Push { Params = new Vector4(_count, (float)(Now % 1000), keep, 0), Wind = new Vector4(Wind, 0), Eye = new Vector4(lastEye, 0) };
    }

    private static float Smooth(float a, float b, float x) { var t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3 - 2 * t); }

    /// <summary>After the opaque scene (colour in SceneTargets.ColorReadLayout), before the marched clouds: fills, lights, sums and lays the
    /// grid over the picture; leaves colour as it found it. False: no puffs and no dust, nothing recorded.</summary>
    public bool Record(CommandBuffer commands, in FrameInfo frame)
    {
        if (!_on) return false;
        // Last frame's reads of the grid are done before it is filled again.
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[_turn]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, _push);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _inject);
        commands.Dispatch(Across / 8, Down / 8, Slices);
        Sync.ComputeToRead(commands);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _integrate);
        commands.Dispatch(Across / 8, Down / 8, 1);
        Sync.ComputeToRead(commands);
        _scene.ColorToGeneral(commands);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _apply);
        commands.Dispatch((_scene.Width + 7) / 8, (_scene.Height + 7) / 8, 1);
        _scene.ColorFromGeneral(commands);
        return true;
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        foreach (var p in new[] { _inject, _integrate, _apply }) if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        foreach (var s in new[] { _linear, _nearest }) if (!s.IsNull()) device.DestroySampler(s, null);
        _up?.Dispose();
        foreach (var v in _scatter) v?.Dispose();
        _summed?.Dispose();
    }
}
