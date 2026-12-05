using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Effects;

/// <summary>More than one particle drawer in the renderer's single place (effects, gore...): <see cref="Add"/> joins them in order.</summary>
public sealed class ParticleChain : IParticleEffect
{
    private readonly List<IParticleEffect> _all = [];
    public static void Add(FrameRenderer renderer, IParticleEffect effect)
    {
        if (renderer.Particles is null) { renderer.Particles = effect; return; }
        if (renderer.Particles is not ParticleChain chain) { chain = new ParticleChain(); chain._all.Add(renderer.Particles); renderer.Particles = chain; }
        chain._all.Add(effect);
    }
    public void Prepare(in FrameInfo frame) { foreach (var p in _all) p.Prepare(frame); }
    public void RecordCompute(CommandBuffer commands, in FrameInfo frame) { foreach (var p in _all) p.RecordCompute(commands, frame); }
    public void Draw(CommandBuffer commands, in FrameInfo frame) { foreach (var p in _all) p.Draw(commands, frame); }
}

/// <summary>
/// The live battle's particles. An event (blast, shot, hit, fire) is one small record in a fixed ring; each frame the processor only
/// sorts what is alive and in view into blocks of 64, and the card makes, lights and draws every particle from the record's seed
/// (fx.comp, fx.vert, fx.frag). Hard caps: <see cref="MaxBlocks"/> blocks, the farthest and oldest left out first; far blasts make fewer, the
/// same ones each frame.
/// </summary>
public sealed unsafe class FxParticles : IParticleEffect, IDisposable
{
    public const int MaxBlasts = 144, MaxSmall = 4096, MaxFires = 48, MaxBlocks = 768, MaxSmallDrawn = 1600;
    private const int Patch = 10, GroundN = 6;

    [StructLayout(LayoutKind.Sequential)] public struct Event { public Vector4 At, Dir, More, Tint; }
    [StructLayout(LayoutKind.Sequential)] private struct Block { public uint Event, What, First, Count; }
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Vector4 A, B; }

    private enum What : uint { Dust, Jet, Clod, Trail, Grain, Spark, Ember, Puff, Fire, Small, Hang }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly VkBuffer[] _buffers = new VkBuffer[5];
    private readonly VmaAllocation[] _memory = new VmaAllocation[5];
    private readonly nint[] _mapped = new nint[5];
    private readonly VkSampler _sampler;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _compute, _draw;

    // Kept here and copied over when they change: the card's copy is write-only memory.
    private readonly Event[] _events = new Event[MaxBlasts + MaxFires + MaxSmall];
    private readonly Vector4[] _ground = new Vector4[MaxBlasts * Patch];
    private readonly double[] _start = new double[MaxBlasts + MaxFires + MaxSmall];
    private readonly bool[] _asPuffs = new bool[MaxBlasts];
    private readonly int[] _fireOwner = new int[MaxFires];
    private readonly Block[] _blocks = new Block[MaxBlocks];
    private readonly uint[] _list = new uint[MaxSmallDrawn];
    private readonly (float Key, int Event)[] _order = new (float, int)[MaxBlasts + MaxFires];
    private readonly Plane[] _planes = new Plane[4];
    private int _nextBlast, _nextSmall, _count;
    private double _epoch;
    private Push _push;

    public double Now { get; set; }
    public Vector3 Wind { get; set; }
    public int LastBlocks => _count;
    public int MostBlocks { get; private set; }
    public int Skipped { get; private set; }

    public FxParticles(GpuContext gpu, FrameLighting frame, SceneTargets scene, VolumePass volumes)
    {
        _gpu = gpu; _frame = frame; var device = gpu.Device; Array.Fill(_start, double.NegativeInfinity);
        try
        {
            long[] sizes = [_events.Length * 64L, MaxBlocks * 16L, _ground.Length * 16L, MaxBlocks * 64L * 96, MaxSmallDrawn * 4L];
            for (var i = 0; i < 5; i++)
            {
                var host = i != 3;
                if (gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)sizes[i], Usage = VkBufferUsageFlags.StorageBufferBit },
                        new VmaAllocationCreateInfo { Usage = host ? VmaMemoryUsage.Auto : VmaMemoryUsage.AutoPreferDevice, Flags = host ? VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit : default },
                        out var buffer, out var memory, out VmaAllocationInfo info) != VkResult.Success) throw new InvalidOperationException("Could not create a live particle buffer.");
                (_buffers[i], _memory[i], _mapped[i]) = (buffer, memory, host ? (nint)info.PMappedData : 0);
            }
            _sampler = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _sets = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.StorageBuffer), new Binding(VkDescriptorType.StorageBuffer), new Binding(VkDescriptorType.StorageBuffer), new Binding(VkDescriptorType.StorageBuffer),
                new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.StorageBuffer),
            ]);
            for (var i = 0; i < 5; i++) _sets.WriteBuffer(0, i == 4 ? 7 : i, VkDescriptorType.StorageBuffer, _buffers[i], new ByteSize64((ulong)sizes[i]));
            _sets.WriteSampled(0, 4, scene.DepthView, _sampler, SceneTargets.DepthReadLayout);
            _sets.WriteSampled(0, 5, scene.VolumeDepth.View, _sampler, VkImageLayout.General);
            _sets.WriteSampled(0, 6, volumes.Noise.View, volumes.NoiseSampler, VkImageLayout.ShaderReadOnlyOptimal);
            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _compute = Pipelines.CreateCompute(gpu, _layout, "fx.comp");
            _draw = Pipelines.CreateGraphics(gpu, _layout, "fx.vert", "fx.frag", null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
        }
        catch { Dispose(); throw; }
    }

    private void Store(int i, double start, in Event e)
    {
        _start[i] = start; _events[i] = e; _events[i].At.W = (float)(start - _epoch); ((Event*)_mapped[0])[i] = _events[i];
    }

    /// <summary>A burst of size <paramref name="k"/> (1 = 6.8 kg) with earth of this colour thrown along <paramref name="lean"/>.</summary>
    public void Blast(Vector3 at, float k, Vector3 lean, Vector3 earth, double start, ref Sim.Dice d, bool asPuffs, Func<float, float, float> ground)
    {
        var i = _nextBlast; _nextBlast = (_nextBlast + 1) % MaxBlasts; _asPuffs[i] = asPuffs;
        var half = 3f + 13f * k; var g = _ground.AsSpan(i * Patch, Patch);
        for (var n = 0; n < GroundN * GroundN; n++) g[n / 4][n % 4] = ground(at.X + (n % GroundN / (GroundN - 1f) * 2 - 1) * half, at.Z + (n / GroundN / (GroundN - 1f) * 2 - 1) * half);
        g[9] = new Vector4(at.X, at.Z, half, 0); g.CopyTo(new Span<Vector4>((Vector4*)_mapped[2] + i * Patch, Patch));
        Store(i, start, new Event { At = new Vector4(at, 0), Dir = new Vector4(lean, k), More = new Vector4(i, d.Range(1, 900), (asPuffs ? 14f : 18f) * Math.Clamp(MathF.Sqrt(k), 0.75f, 1.5f), 0), Tint = new Vector4(earth, 1) });
    }

    /// <summary><paramref name="what"/>: 0 shot, 1 shot with a tracer, 2 earth struck, 3 metal struck, 4 shell struck.</summary>
    public void Small(int what, Vector3 at, Vector3 dir, float size, float life, float far, Vector3 tint, double start, ref Sim.Dice d)
    {
        var i = MaxBlasts + MaxFires + _nextSmall; _nextSmall = (_nextSmall + 1) % MaxSmall;
        Store(i, start, new Event { At = new Vector4(at, 0), Dir = new Vector4(dir, size), More = new Vector4(what, d.Range(1, 900), life, far), Tint = new Vector4(tint, 1) });
    }

    /// <summary>Embers over a lasting fire; with <paramref name="whole"/> also its flames and smoke (no volume was free).</summary>
    public void Fire(Vector3 at, float size, float seconds, bool whole, double start, int owner, ref Sim.Dice d)
    {
        var free = 0;
        for (var i = 0; i < MaxFires; i++)
        {
            var n = MaxBlasts + i; var alive = start < _start[n] + _events[n].More.Z;
            if (alive && (owner >= 0 ? _fireOwner[i] == owner : Vector3.DistanceSquared(new Vector3(_events[n].At.X, _events[n].At.Y, _events[n].At.Z), at) < 4))
            {
                _events[n].More.Z = (float)(start - _start[n]) + seconds; Store(n, _start[n], _events[n]); return;
            }
            if (!alive) free = i;
        }
        _fireOwner[free] = owner; Store(MaxBlasts + free, start, new Event { At = new Vector4(at, 0), Dir = new Vector4(0, 1, 0, size), More = new Vector4(0, d.Range(1, 900), seconds, 0), Tint = new Vector4(0, 0, 0, whole ? 1 : 0) });
    }

    /// <summary>The picture's zero point moved.</summary>
    public void Shift(Vector3 by)
    {
        for (var i = 0; i < _events.Length; i++) { _events[i].At += new Vector4(by, 0); ((Event*)_mapped[0])[i] = _events[i]; }
        for (var i = 0; i < MaxBlasts; i++)
        {
            for (var n = 0; n < 9; n++) _ground[i * Patch + n] += new Vector4(by.Y); _ground[i * Patch + 9] += new Vector4(by.X, by.Z, 0, 0);
        }
        _ground.CopyTo(new Span<Vector4>((void*)_mapped[2], _ground.Length));
    }

    private bool Seen(Vector3 p, float radius) { foreach (var s in _planes) if (Plane.DotCoordinate(s, p) < -radius) return false; return true; }

    private void Add(int e, What what, int of, float part)
    {
        var n = Math.Min(of, (int)MathF.Ceiling(of * part / 8f) * 8);
        for (var first = 0; first < n && _count < MaxBlocks; first += 64) _blocks[_count++] = new Block { Event = (uint)e, What = (uint)what, First = (uint)first, Count = (uint)Math.Min(64, n - first) };
    }

    public void Prepare(in FrameInfo frame)
    {
        // Seconds are kept small enough for a float.
        if (Now - _epoch > 900) { _epoch = Math.Floor(Now) - 60; for (var i = 0; i < _events.Length; i++) if (_start[i] > double.NegativeInfinity) { _events[i].At.W = (float)(_start[i] - _epoch); ((Event*)_mapped[0])[i] = _events[i]; } }
        var m = frame.ViewProj; var eye = frame.CameraPosition; var pixels = frame.PixelsPerRadian;
        Vector4 c1 = new(m.M11, m.M21, m.M31, m.M41), c2 = new(m.M12, m.M22, m.M32, m.M42), c4 = new(m.M14, m.M24, m.M34, m.M44);
        Set(0, c4 + c1); Set(1, c4 - c1); Set(2, c4 + c2); Set(3, c4 - c2); void Set(int i, Vector4 v) => _planes[i] = Plane.Normalize(new Plane(v));
        _count = 0; var n = 0;
        for (var i = 0; i < MaxBlasts + MaxFires; i++)
        {
            ref var e = ref _events[i]; var t = Now - _start[i]; if (t < 0 || t > e.More.Z) continue;
            var p = new Vector3(e.At.X, e.At.Y, e.At.Z); if (!Seen(p + new Vector3(0, 5f * e.Dir.W, 0), (i < MaxBlasts ? 17f : 12f) * e.Dir.W + 4f) || frame.Beyond(p, (i < MaxBlasts ? 22f : 17f) * e.Dir.W + 4f)) continue;
            _order[n++] = (-Vector3.DistanceSquared(p, eye), i);
        }
        // Far first. (By hand: the library sort makes garbage, and the order hardly changes from frame to frame.)
        for (var i = 1; i < n; i++) { var x = _order[i]; var j = i - 1; while (j >= 0 && (_order[j].Key > x.Key || _order[j].Key == x.Key && _order[j].Event > x.Event)) { _order[j + 1] = _order[j]; j--; } _order[j + 1] = x; }
        // Near ones matter most: if they can't all be drawn, the far ones at the front of the list lose their place.
        for (var o = 0; o < n; o++)
        {
            var i = _order[o].Event; ref var e = ref _events[i]; var t = (float)(Now - _start[i]); var k = e.Dir.W; var q = MathF.Sqrt(k); var px = 8f * k * pixels / MathF.Sqrt(-_order[o].Key);
            var part = Math.Clamp(px / 170f, 0.12f, 1f);
            if (i >= MaxBlasts) { Add(i, What.Fire, e.Tint.W > 0.5f ? 64 : 48, MathF.Min(1, part * 1.6f)); continue; }
            if (t < 5.5f * q) Add(i, What.Dust, 64, MathF.Min(1, part * 1.5f));
            if (_asPuffs[i] && t < 5.3f * q) Add(i, What.Puff, 40, 1);
            if (t < 2.5f * q) Add(i, What.Jet, 512, Math.Clamp(px / 70f, 0.35f, 1f));
            if (t < 5f * q) Add(i, What.Trail, 128, part);
            if (t > 0.8f * q) Add(i, What.Hang, 8, 1);
            Add(i, What.Clod, 128, part);
            if (t < 4f * q) Add(i, What.Grain, 256, part);
            if (t < 5.5f * q) Add(i, What.Ember, 64, part);
            if (t < 1.3f * q) Add(i, What.Spark, 128, part);
        }
        // Small events, newest first, in groups of eight; a tracer is seen far from its gun.
        var drawn = 0;
        for (var b = 0; b < MaxSmall && drawn < MaxSmallDrawn; b++)
        {
            var i = MaxBlasts + MaxFires + (_nextSmall - 1 - b + MaxSmall) % MaxSmall; ref var e = ref _events[i]; var t = Now - _start[i]; if (t < 0 || t > e.More.Z) continue;
            var p = new Vector3(e.At.X, e.At.Y, e.At.Z); var tracer = e.More.X is > 0.5f and < 1.5f && t * 620 < e.More.W;
            if (!tracer && !Seen(p, 2f + 2f * e.Dir.W)) continue;
            // Smoke of a far rifle: too faint to spend anything on.
            if (!tracer && t > 0.12 && e.More.X < 1.5f && e.Dir.W * pixels / Vector3.Distance(p, eye) < 5f) continue;
            _list[drawn++] = (uint)i;
        }
        for (var f = 0; f < drawn && _count < MaxBlocks; f += 8) _blocks[_count++] = new Block { Event = (uint)f, What = (uint)What.Small, First = 0, Count = (uint)Math.Min(64, (drawn - f) * 8) };
        if (_count == MaxBlocks) Skipped++;
        MostBlocks = Math.Max(MostBlocks, _count);
        _blocks.AsSpan(0, _count).CopyTo(new Span<Block>((void*)_mapped[1], MaxBlocks)); _list.AsSpan(0, drawn).CopyTo(new Span<uint>((void*)_mapped[4], MaxSmallDrawn));
        foreach (var i in (ReadOnlySpan<int>)[0, 1, 2, 4]) _gpu.Allocator.FlushAllocation(_memory[i], ByteSize.Zero, VkWhole);
        _push = new Push { A = new Vector4((float)(Now - _epoch), _count, pixels, 0.55f), B = new Vector4(Wind, 0) };
    }

    private static readonly ByteSize VkWhole = new(unchecked((nuint)ulong.MaxValue)); // VK_WHOLE_SIZE

    public void RecordCompute(CommandBuffer commands, in FrameInfo frame)
    {
        if (_count == 0) return;
        Sync.Memory(commands, VkPipelineStageFlags.VertexShaderBit, VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _compute);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[0]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, _push);
        commands.Dispatch(_count, 1, 1);
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.VertexShaderBit, VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (_count == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _draw);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set, _sets[0]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, _push);
        commands.Draw(_count * 64 * 6, 1, 0, 0);
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        foreach (var p in new[] { _compute, _draw }) if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_sampler.IsNull()) device.DestroySampler(_sampler, null);
        for (var i = 0; i < 5; i++) if (!_buffers[i].IsNull()) _gpu.Allocator.DestroyBuffer(_buffers[i], _memory[i]);
    }
}
