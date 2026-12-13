using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim.Battle;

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
/// Build 4 (item 5, N-rockets.md 4.2): the shoulder-fired rockets as the picture keeps them, a fixed list of <see cref="Max"/> and nothing allocated. A rocket is one record:
/// where and when it left the tube, its way and its motor (the rules' <see cref="RocketMotor"/>), and once its Blast happening comes, when and where it burst. Everything drawn
/// (the missile, its tracer and flame, the trail, launch smoke, back-blast) is made on the card from that record and the time (fx.comp, <c>rocket</c>), with the same path maths
/// as the rules (<see cref="RocketPath"/>), so the drawn missile meets its burst. Each frame a rocket asks for at most <see cref="EachMost"/> blocks of 64, and all rockets
/// together at most <see cref="MostBlocks"/>: when many are up, far ones and then all of them lay their trail at half the density.
/// </summary>
public sealed class FxRockets
{
    public const int Max = 128, MostBlocks = 256, EachMost = 4; // Build 5: six Sowers rippling together put 96 rockets up at once
    /// <summary>Seconds a trail puff lasts (fx_common.glsl ROCKET_SMOKE); seconds the launch smoke and back-blast last.</summary>
    public const float SmokeLife = 6f, LaunchLife = 4.6f;

    public struct One { public double Start, End; public Vector3 From, Dir, Fix; public RocketMotor Motor; public int Shooter; public float Seed; public bool Used; }
    /// <summary>A block a rocket wants drawn: <see cref="What"/> 0 the rocket's own (missile, flashes, smoke, back-blast), 1 its trail a puff every 0.5 m, 2 every 1 m.</summary>
    public readonly record struct Planned(uint What, uint First, uint Count);

    private readonly One[] _all = new One[Max]; private int _next;
    public ref One this[int i] => ref _all[i];
    /// <summary>Rockets that had to take the place of one still drawn (more than <see cref="Max"/> at once): only an old trail is cut short.</summary>
    public int Lost { get; private set; }

    /// <summary>A rocket left the tube at <paramref name="start"/>. Returns its place in the list.</summary>
    public int Add(Vector3 from, Vector3 dir, in RocketMotor motor, int shooter, double start, float seed)
    {
        var at = -1; for (var n = 0; n < Max && at < 0; n++) { var i = (_next + n) % Max; if (!Alive(i, start)) at = i; }
        if (at < 0) { at = 0; for (var i = 1; i < Max; i++) if (_all[i].Start < _all[at].Start) at = i; Lost++; }
        _next = (at + 1) % Max;
        _all[at] = new One { Start = start, End = double.PositiveInfinity, From = from, Dir = dir, Motor = motor, Shooter = shooter, Seed = seed, Used = true };
        return at;
    }

    /// <summary>The rocket <paramref name="shooter"/> fired burst at <paramref name="at"/> at <paramref name="when"/> (its Blast happening). Returns its place, or -1 if none of his is up.
    /// The small difference between where the picture had it and the burst (a trench's depth, a tick's rounding) is kept and spread over the flight, so the missile ends in the blast.</summary>
    public int End(int shooter, Vector3 at, double when)
    {
        // Of his rockets still up, the one whose drawn path is nearest the burst at that time (two of his can be up at once, and the later one can burst first).
        var best = -1; var bestMiss = float.MaxValue;
        for (var i = 0; i < Max; i++)
        {
            ref var r = ref _all[i]; if (!r.Used || r.Shooter != shooter || !double.IsPositiveInfinity(r.End) || r.Start > when + 0.06) continue;
            var off = Vector3.DistanceSquared(at, RocketPath.At(r.Motor, r.From, r.Dir, (float)Math.Max(0, when - r.Start))); if (off < bestMiss) { bestMiss = off; best = i; }
        }
        if (best < 0) return -1; ref var o = ref _all[best]; o.End = Math.Max(when, o.Start + 0.001);
        var miss = at - RocketPath.At(o.Motor, o.From, o.Dir, (float)(o.End - o.Start)); o.Fix = miss.LengthSquared() > 36 ? Vector3.Zero : miss; return best;
    }

    /// <summary>A rocket that never burst (it left the map) stops being drawn after its motor's longest flight. True: its end changed.</summary>
    public bool Expire(int i, double now)
    {
        ref var r = ref _all[i]; if (!r.Used || !double.IsPositiveInfinity(r.End) || now - r.Start < r.Motor.MaxSeconds) return false; r.End = r.Start + r.Motor.MaxSeconds; return true;
    }

    /// <summary>Seconds it flies (to its burst, or its motor's longest flight while that isn't known).</summary>
    public float Flight(int i) { ref var r = ref _all[i]; return (float)Math.Min(r.End - r.Start, r.Motor.MaxSeconds); }
    /// <summary>Seconds from the launch until the last of it (missile, trail, launch smoke) is gone.</summary>
    public float Life(int i) { ref var r = ref _all[i]; var f = Flight(i); return MathF.Max(LaunchLife, MathF.Max(f, MathF.Min(f, r.Motor.CoastSeconds + r.Motor.Burn) + SmokeLife)); }
    public bool Alive(int i, double now) { ref var r = ref _all[i]; if (!r.Used) return false; var t = now - r.Start; return t >= -0.25 && t < Life(i); }

    /// <summary>Where the missile is (or burst) at <paramref name="now"/>.</summary>
    public Vector3 Head(int i, double now)
    {
        ref var r = ref _all[i]; var f = Flight(i); var t = Math.Clamp((float)(now - r.Start), 0, f); return RocketPath.At(r.Motor, r.From, r.Dir, t) + r.Fix * (f > 0 ? t / f : 0);
    }

    /// <summary>Whether its sustainer burns at <paramref name="now"/>, and where its flame is.</summary>
    public bool Burning(int i, double now, out Vector3 at)
    {
        ref var r = ref _all[i]; var t = (float)(now - r.Start); at = default; if (!r.Used || t < r.Motor.CoastSeconds || t > r.Motor.CoastSeconds + r.Motor.Burn || t >= Flight(i)) return false;
        at = Head(i, now) - r.Dir * 0.8f; return true;
    }

    /// <summary>Trail puffs born by <paramref name="now"/>, one every <paramref name="step"/> half metres it flew while the motor burned (0 once they are all gone).</summary>
    public int Puffs(int i, double now, int step)
    {
        ref var r = ref _all[i]; var m = r.Motor; var t = (float)(now - r.Start); if (t <= 0 || t > m.CoastSeconds + m.Burn + SmokeLife) return 0;
        var last = MathF.Min(m.DistanceAt(MathF.Min(t, Flight(i))), m.BurnEndMetres); return last < m.Coast ? 0 : (int)((last - m.Coast) / (0.5f * step)) + 1;
    }

    /// <summary>The blocks rocket <paramref name="i"/> wants this frame, at most <paramref name="budget"/>: its own while the missile flies or its launch smoke lasts, then its
    /// trail, at half the density when <paramref name="far"/> or when the whole trail wouldn't fit. Returns how many were written into <paramref name="into"/>.</summary>
    public int Plan(int i, double now, int budget, bool far, Span<Planned> into)
    {
        var n = 0; budget = Math.Min(budget, into.Length); var t = (float)(now - _all[i].Start);
        if (t < MathF.Max(LaunchLife, Flight(i)) && n < budget) into[n++] = new Planned(0, 0, 64);
        var step = far ? 2 : 1; var puffs = Puffs(i, now, step); if (step == 1 && (puffs + 63) / 64 > budget - n) puffs = Puffs(i, now, step = 2);
        for (var first = 0; first < puffs && n < budget; first += 64) into[n++] = new Planned((uint)step, (uint)first, (uint)Math.Min(64, puffs - first));
        return n;
    }

    /// <summary>The picture's zero point moved.</summary>
    public void Shift(Vector3 by) { for (var i = 0; i < Max; i++) _all[i].From += by; }
}

/// <summary>
/// The live battle's particles. An event (blast, shot, hit, fire) is one small record in a fixed ring; each frame the processor only
/// sorts what is alive and in view into blocks of 64, and the card makes, lights and draws every particle from the record's seed
/// (fx.comp, fx.vert, fx.frag). Hard caps: <see cref="MaxBlocks"/> blocks, the farthest and oldest left out first; far blasts make fewer, the
/// same ones each frame.
/// </summary>
public sealed unsafe class FxParticles : IParticleEffect, IDisposable
{
    public const int MaxBlasts = 144, MaxSmall = 4096, MaxFires = 96, MaxBlocks = 768, MaxSmallDrawn = 1600; // Build 5: a Sower's salvo leaves 16 fires
    /// <summary>Build 4: where the rockets' records start (after the blasts, fires and small events).</summary>
    private const int FirstRocket = MaxBlasts + MaxFires + MaxSmall;
    private const int Patch = 10, GroundN = 6;
    /// <summary>What a blast struck, for which of its parts are drawn (EffectsPart reads the Blast happening's Other and what stands at the point).</summary>
    public const byte OnGround = 0, OnHard = 1, InAir = 2;

    [StructLayout(LayoutKind.Sequential)] public struct Event { public Vector4 At, Dir, More, Tint; }
    [StructLayout(LayoutKind.Sequential)] private struct Block { public uint Event, What, First, Count; }
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Vector4 A, B; }

    private enum What : uint { Dust, Jet, Clod, Trail, Grain, Spark, Ember, Puff, Fire, Small, Hang, Rocket, RocketTrail, RocketTrail2 }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly VkBuffer[] _buffers = new VkBuffer[5];
    private readonly VmaAllocation[] _memory = new VmaAllocation[5];
    private readonly nint[] _mapped = new nint[5];
    private readonly UploadBuffer?[] _up = new UploadBuffer?[5]; // v0.2 (frames): the ones the processor writes, copied to the card at the submit
    private readonly VkSampler _sampler;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _compute, _draw;

    // Kept here and copied over when they change: the card's copy is write-only memory.
    private readonly Event[] _events = new Event[FirstRocket + FxRockets.Max];
    private readonly Vector4[] _ground = new Vector4[MaxBlasts * Patch];
    private readonly double[] _start = new double[FirstRocket + FxRockets.Max];
    private readonly bool[] _asPuffs = new bool[MaxBlasts];
    private readonly byte[] _surface = new byte[MaxBlasts];
    private readonly FxRockets.Planned[] _plan = new FxRockets.Planned[FxRockets.EachMost];
    private readonly int[] _fireOwner = new int[MaxFires];
    private readonly Block[] _blocks = new Block[MaxBlocks];
    private readonly uint[] _list = new uint[MaxSmallDrawn];
    private readonly (float Key, int Event)[] _order = new (float, int)[MaxBlasts + MaxFires + FxRockets.Max];
    private readonly Plane[] _planes = new Plane[4];
    private int _nextBlast, _nextSmall, _count;
    private double _epoch;
    private Push _push;
    private double _lastNow = double.NaN;

    public double Now { get; set; }
    public Vector3 Wind { get; set; }
    /// <summary>Build 5 (item 32, look-wire W4): the live particles of the picture now, for the ground's drifting motes (Ground/GroundMotes.cs).</summary>
    public static FxParticles? Current { get; private set; }
    /// <summary>Build 5: the earth a burst or a hit throws on open ground (planet.json look "dust"). Callers pass it (EffectsPart's earth); grit, clay and chitin keep their own.</summary>
    public static Vector3 LookDust() { var d = Sim.Battle.BattleData.GameLook.Dust; return new Vector3(d[0], d[1], d[2]); }
    public int LastBlocks => _count;
    public int MostBlocks { get; private set; }
    public int Skipped { get; private set; }
    /// <summary>Build 4: the rockets in the air and their smoke; blocks they took last frame, and the most ever.</summary>
    public FxRockets Rockets { get; } = new();
    public int RocketBlocks { get; private set; }
    public int MostRocketBlocks { get; private set; }

    public FxParticles(GpuContext gpu, FrameLighting frame, SceneTargets scene, VolumePass volumes)
    {
        _gpu = gpu; _frame = frame; var device = gpu.Device; Array.Fill(_start, double.NegativeInfinity);
        try
        {
            long[] sizes = [_events.Length * 64L, MaxBlocks * 16L, _ground.Length * 16L, MaxBlocks * 64L * 112, MaxSmallDrawn * 4L];
            for (var i = 0; i < 5; i++)
            {
                var host = i != 3;
                if (host) { _up[i] = new UploadBuffer(gpu, sizes[i], VkBufferUsageFlags.StorageBufferBit); (_buffers[i], _mapped[i]) = (_up[i]!.Buffer, (nint)_up[i]!.Data); _up[i]!.FlushAll(); continue; }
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
                new Binding(VkDescriptorType.StorageImage), // 8: SceneTargets.Particles, how each pixel's particles moved and how far TAA may trust its history
            ]);
            for (var i = 0; i < 5; i++) _sets.WriteBuffer(0, i == 4 ? 7 : i, VkDescriptorType.StorageBuffer, _buffers[i], new ByteSize64((ulong)sizes[i]));
            _sets.WriteSampled(0, 4, scene.DepthView, _sampler, SceneTargets.DepthReadLayout);
            _sets.WriteSampled(0, 5, scene.VolumeDepth.View, _sampler, VkImageLayout.General);
            _sets.WriteSampled(0, 6, volumes.Noise.View, volumes.NoiseSampler, VkImageLayout.ShaderReadOnlyOptimal);
            _sets.WriteStorage(0, 8, scene.Particles.View);
            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit | VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _compute = Pipelines.CreateCompute(gpu, _layout, "fx.comp");
            _draw = Pipelines.CreateGraphics(gpu, _layout, "fx.vert", "fx.frag", null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
            Current = this;
        }
        catch { Dispose(); throw; }
    }

    private void Store(int i, double start, in Event e)
    {
        _start[i] = start; _events[i] = e; _events[i].At.W = (float)(start - _epoch); ((Event*)_mapped[0])[i] = _events[i]; _up[0]!.Flush((long)i * sizeof(Event), sizeof(Event)); // v0.3.7 (F41): only this event goes to the card
    }

    /// <summary>A burst of size <paramref name="k"/> (1 = 6.8 kg) with earth of this colour thrown along <paramref name="lean"/>.
    /// Build 4: <paramref name="surface"/> says what it struck: the ground throws everything; a wall or building (<see cref="OnHard"/>) no fountain of earth, its
    /// colour is the wall's; in the air (<see cref="InAir"/>) no earth at all, only fire, sparks and smoke.</summary>
    public void Blast(Vector3 at, float k, Vector3 lean, Vector3 earth, double start, ref Sim.Dice d, bool asPuffs, Func<float, float, float> ground, byte surface = OnGround)
    {
        var i = _nextBlast; _nextBlast = (_nextBlast + 1) % MaxBlasts; _asPuffs[i] = asPuffs; _surface[i] = surface;
        var half = 3f + 13f * k; var g = _ground.AsSpan(i * Patch, Patch);
        for (var n = 0; n < GroundN * GroundN; n++) g[n / 4][n % 4] = ground(at.X + (n % GroundN / (GroundN - 1f) * 2 - 1) * half, at.Z + (n / GroundN / (GroundN - 1f) * 2 - 1) * half);
        g[9] = new Vector4(at.X, at.Z, half, 0); g.CopyTo(new Span<Vector4>((Vector4*)_mapped[2] + i * Patch, Patch)); _up[2]!.Flush((long)i * Patch * 16, Patch * 16L); /* v0.3.7 (F41) */
        Store(i, start, new Event { At = new Vector4(at, 0), Dir = new Vector4(lean, k), More = new Vector4(i, d.Range(1, 900), (asPuffs ? 14f : 18f) * Math.Clamp(MathF.Sqrt(k), 0.75f, 1.5f), 0), Tint = new Vector4(earth, 1) });
    }

    /// <summary><paramref name="what"/>: 0 shot, 1 shot with a tracer, 2 earth struck, 3 metal struck, 4 shell struck (5 back-blast wedge, 6 motes: <see cref="Motes"/>).</summary>
    /// v0.1.7: <paramref name="bright"/> (tint.w) how bright a laser's marks glow (look.bolts.marks; what 7 only reads it).
    public void Small(int what, Vector3 at, Vector3 dir, float size, float life, float far, Vector3 tint, double start, ref Sim.Dice d, float bright = 1)
    {
        var i = MaxBlasts + MaxFires + _nextSmall; _nextSmall = (_nextSmall + 1) % MaxSmall;
        Store(i, start, new Event { At = new Vector4(at, 0), Dir = new Vector4(dir, size), More = new Vector4(what, d.Range(1, 900), life, far), Tint = new Vector4(tint, bright) });
    }

    /// <summary>Build 4 (item 5): a rocket left the tube at <paramref name="from"/> along <paramref name="dir"/> (already raised) at <paramref name="start"/>; it flies on
    /// <paramref name="motor"/> until <see cref="RocketBurst"/> for the same <paramref name="shooter"/>.</summary>
    public void Rocket(Vector3 from, Vector3 dir, in RocketMotor motor, int shooter, double start, ref Sim.Dice d) => WriteRocket(Rockets.Add(from, dir, motor, shooter, start, d.Range(1, 900)));

    /// <summary>The rocket <paramref name="shooter"/> fired burst at <paramref name="at"/> (the Blast happening, What = the rocket). False: none of his was up.</summary>
    public bool RocketBurst(int shooter, Vector3 at, double when) { var i = Rockets.End(shooter, at, when); if (i >= 0) WriteRocket(i); return i >= 0; }

    private void WriteRocket(int i)
    {
        ref var r = ref Rockets[i]; var m = r.Motor; var end = double.IsPositiveInfinity(r.End) ? 1e7f : (float)(r.End - _epoch);
        Store(FirstRocket + i, r.Start, new Event { At = new Vector4(r.From, 0), Dir = new Vector4(r.Dir, end), More = new Vector4(m.Boost, m.Coast, m.Sustain, m.Burn), Tint = new Vector4(r.Fix, r.Seed) });
    }

    /// <summary>Build 5 (item 32): eight motes drifting low over the ground round <paramref name="at"/> (picture place), across <paramref name="wide"/> metres, for
    /// <paramref name="life"/> seconds: spores over living ground, or (<paramref name="ember"/>) embers over burnt ground and glowing cracks. Colour from the look.</summary>
    public void Motes(Vector3 at, float wide, float life, bool ember, Vector3 colour, double start, ref Sim.Dice d) => Small(6, at, new Vector3(ember ? 1 : 0, 0, 0), wide, life, 0, colour, start, ref d);
    /// <summary>Build 5 (item 32): a breath of a volcanic vent's smoke column at <paramref name="at"/>: eight puffs climbing for <paramref name="life"/> seconds.</summary>
    public void Vent(Vector3 at, float wide, float life, Vector3 colour, double start, ref Sim.Dice d) => Small(6, at, new Vector3(2, 0, 0), wide, life, 0, colour, start, ref d);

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

    /// <summary>v0.3.10: the fire that burns here was put out (<see cref="LiveVolumes.PutOut"/>).</summary>
    public void PutOut(Vector3 at, float seconds, double start)
    {
        for (var i = 0; i < MaxFires; i++)
        {
            var n = MaxBlasts + i; if (_fireOwner[i] >= 0 || start >= _start[n] + _events[n].More.Z || Vector2.DistanceSquared(new(_events[n].At.X, _events[n].At.Z), new(at.X, at.Z)) >= 4) continue;
            _events[n].More.Z = MathF.Min(_events[n].More.Z, (float)(start - _start[n]) + seconds); Store(n, _start[n], _events[n]);
        }
    }

    /// <summary>The picture's zero point moved.</summary>
    public void Shift(Vector3 by)
    {
        for (var i = 0; i < _events.Length; i++) { _events[i].At += new Vector4(by, 0); ((Event*)_mapped[0])[i] = _events[i]; }
        Rockets.Shift(by);
        for (var i = 0; i < MaxBlasts; i++)
        {
            for (var n = 0; n < 9; n++) _ground[i * Patch + n] += new Vector4(by.Y); _ground[i * Patch + 9] += new Vector4(by.X, by.Z, 0, 0);
        }
        _ground.CopyTo(new Span<Vector4>((void*)_mapped[2], _ground.Length)); _up[0]!.FlushAll(); _up[2]!.FlushAll(); // v0.3.7 (F41): everything moved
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
        if (Now - _epoch > 900) { _epoch = Math.Floor(Now) - 60; for (var i = 0; i < _events.Length; i++) if (_start[i] > double.NegativeInfinity) { _events[i].At.W = (float)(_start[i] - _epoch); ((Event*)_mapped[0])[i] = _events[i]; } _up[0]!.FlushAll(); /* v0.3.7 (F41): every start re-timed */ for (var i = 0; i < FxRockets.Max; i++) if (Rockets[i].Used) WriteRocket(i); }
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
        // Build 4: rockets, judged by the stretch from the tube to the missile (their smoke drifts a few metres off it).
        var rockets = 0;
        for (var r = 0; r < FxRockets.Max; r++)
        {
            if (!Rockets.Alive(r, Now)) continue; if (Rockets.Expire(r, Now)) WriteRocket(r);
            var from = Rockets[r].From; var head = Rockets.Head(r, Now); var p = (from + head) * 0.5f; var reach = Vector3.Distance(from, head) * 0.5f + 12;
            if (!Seen(p, reach) || frame.Beyond(p, reach)) continue;
            _order[n++] = (-Vector3.DistanceSquared(p, eye), FirstRocket + r); rockets++;
        }
        var each = Math.Min(FxRockets.EachMost, FxRockets.MostBlocks / Math.Max(1, rockets)); RocketBlocks = 0;
        // Far first. (By hand: the library sort makes garbage, and the order hardly changes from frame to frame.)
        for (var i = 1; i < n; i++) { var x = _order[i]; var j = i - 1; while (j >= 0 && (_order[j].Key > x.Key || _order[j].Key == x.Key && _order[j].Event > x.Event)) { _order[j + 1] = _order[j]; j--; } _order[j + 1] = x; }
        // Near ones matter most: if they can't all be drawn, the far ones at the front of the list lose their place.
        for (var o = 0; o < n; o++)
        {
            var i = _order[o].Event;
            if (i >= FirstRocket)
            {
                // A rocket: a metre-long thing under 6 pixels across is far; far ones lay half the puffs.
                var far = 1.2f * pixels / MathF.Sqrt(MathF.Max(-_order[o].Key, 1)) < 6f; var planned = Rockets.Plan(i - FirstRocket, Now, each, far, _plan);
                for (var b = 0; b < planned && _count < MaxBlocks; b++) { var w = _plan[b]; _blocks[_count++] = new Block { Event = (uint)i, What = (uint)What.Rocket + w.What, First = w.First, Count = w.Count }; RocketBlocks++; }
                continue;
            }
            ref var e = ref _events[i]; var t = (float)(Now - _start[i]); var k = e.Dir.W; var q = MathF.Sqrt(k); var px = 8f * k * pixels / MathF.Sqrt(-_order[o].Key);
            var part = Math.Clamp(px / 170f, 0.12f, 1f);
            if (i >= MaxBlasts) { Add(i, What.Fire, e.Tint.W > 0.5f ? 64 : 48, MathF.Min(1, part * 1.6f)); continue; }
            // Build 4: what it struck says what it throws: earth only off the ground, a wall's grit and chips off a wall, nothing but fire and smoke in the air.
            var air = _surface[i] == InAir; var earth = _surface[i] == OnGround;
            if (!air && t < 5.5f * q) Add(i, What.Dust, 64, MathF.Min(1, part * 1.5f));
            if (_asPuffs[i] && t < 5.3f * q) Add(i, What.Puff, 40, 1);
            if (earth && t < 2.5f * q) Add(i, What.Jet, 512, Math.Clamp(px / 70f, 0.35f, 1f));
            if (!air && t < 5f * q) Add(i, What.Trail, 128, part);
            if (t > 0.8f * q) Add(i, What.Hang, 8, 1);
            if (!air) Add(i, What.Clod, earth ? 128 : 64, part);
            if (!air && t < 4f * q) Add(i, What.Grain, 256, part);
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
        MostBlocks = Math.Max(MostBlocks, _count); MostRocketBlocks = Math.Max(MostRocketBlocks, RocketBlocks);
        _blocks.AsSpan(0, _count).CopyTo(new Span<Block>((void*)_mapped[1], MaxBlocks)); _list.AsSpan(0, drawn).CopyTo(new Span<uint>((void*)_mapped[4], MaxSmallDrawn));
        _up[1]!.Flush(_count * 16L); _up[4]!.Flush(drawn * 4L); // v0.2 (frames): this frame's lists. v0.3.7 (F41): the events and ground go as they are written (Store, Blast, Shift), not whole every frame
        // B.w: seconds since the last frame, so fx.comp can place every solid particle where it was then too (its motion for TAA); 0 after a cut.
        var since = frame.Cut || double.IsNaN(_lastNow) ? 0 : Math.Clamp(Now - _lastNow, 0, 0.25); _lastNow = Now;
        _push = new Push { A = new Vector4((float)(Now - _epoch), _count, pixels, 0.55f), B = new Vector4(Wind, (float)since) };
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
        if (Current == this) Current = null; var device = _gpu.Device;
        foreach (var p in new[] { _compute, _draw }) if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
        if (!_sampler.IsNull()) device.DestroySampler(_sampler, null);
        for (var i = 0; i < 5; i++) if (_up[i] is { } up) up.Dispose(); else if (!_buffers[i].IsNull()) _gpu.Allocator.DestroyBuffer(_buffers[i], _memory[i]);
    }
}
