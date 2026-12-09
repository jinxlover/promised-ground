using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Render;
using Look = Dirtside.Sim.Battle.BattleData;

namespace Dirtside.Effects;

/// <summary>
/// v0.1.2 (lasers W2, plan B16 3.1-3.2): the laser bolts as the picture keeps them. A bolt is one record in a fixed ring (look.bolts.most): where and when it left the muzzle,
/// its way, how far it goes (to what it strikes or the ground), its speed, length and width (weapons.json bolt) and its weapon (colour by weapon: look.bolts.byWeapon). Each
/// frame the ring is walked once (no allocation): where each bolt's head and tail are now, the nearest look.bolts.drawnMost are projected and binned into 16 x 16 tiles of
/// the picture and drawn after TAA (shaders/bolts.comp through <see cref="PostPass"/>), and the nearest look.bolts.lightsMost, with each strike's and muzzle's flash, become
/// line lights (<see cref="BoltLights"/>) that light the ground, the men, the bugs and the smoke in their colour.
/// </summary>
public sealed unsafe class FxBolts : IParticleEffect, IPostBolts, IDisposable
{
    /// <summary>The weapons, in the order of look.bolts.byWeapon: 0 rifle, 1 machine gun, 2 marksman's, 3 short gun, 4 pistol.</summary>
    public const int Rifle = 0, Gun = 1, Marksman = 2, Shortgun = 3, Pistol = 4, Weapons = 5;
    private const int Tile = 16, PerTile = 48, MaxIndices = 1 << 17, MaxFlashes = 512, MaxDrawnCap = 8192;

    /// <summary>The weapon of a Shot's or Bolt's What (BattleSim.WeaponWhat): 0 rifle, 1 machine gun, 12 marksman, 13 short gun, 14 pistol.</summary>
    public static int WeaponOf(int what) => (what & 0xFF) switch { 1 => Gun, 12 => Marksman, 13 => Shortgun, 14 => Pistol, _ => Rifle };

    private struct One { public double Start; public Vector3 From, Dir; public float End, Speed, Length, Width; public byte Weapon; public bool Used; }
    private struct Flash { public double Start; public Vector3 At; public float Life, Strength; public byte Weapon; }
    [StructLayout(LayoutKind.Sequential)] private struct Gpu { public Vector4 A, B, Colour, More; }
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Vector4 Params, More; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly SceneTargets _scene;
    private readonly One[] _all; private int _next; private readonly Flash[] _flashes = new Flash[MaxFlashes]; private int _nextFlash;
    private readonly float[] _key; private readonly int[] _order; private readonly Gpu[] _drawn; private readonly Vector3[] _colour = new Vector3[Weapons];
    private readonly int _tilesX, _tilesY; private readonly uint[] _tileCount, _tileStart, _index = new uint[MaxIndices];
    private readonly VkBuffer _list, _tiles; private readonly VmaAllocation _listMemory, _tilesMemory; private readonly nint _listMapped, _tilesMapped;
    private readonly DescriptorSets _sets = null!; private readonly VkPipelineLayout _layout; private readonly VkPipeline _pipeline; private readonly VkSampler _nearest;
    private int _drawnN; private Push _push; private bool _bound;

    public double Now { get; set; }
    /// <summary>0 day .. 1 night (the air glows more at night: look.bolts.nightAir).</summary>
    public float Night { get; set; }
    /// <summary>Bolts that took the place of one still flying (the ring was full).</summary>
    public int Lost { get; private set; }
    public int DrawnLast => _drawnN;
    public int Capacity => _all.Length;

    public FxBolts(GpuContext gpu, FrameLighting frame, SceneTargets scene)
    {
        _gpu = gpu; _frame = frame; _scene = scene; var look = Look.GameLook.Bolts ?? new Look.BoltsLook();
        _all = new One[Math.Clamp(look.Most, 256, 1 << 15)]; _key = new float[_all.Length]; _order = new int[_all.Length]; _drawn = new Gpu[MaxDrawnCap];
        // Drawn after TAA: tiles at the output's size.
        _tilesX = (scene.OutputWidth + Tile - 1) / Tile; _tilesY = (scene.OutputHeight + Tile - 1) / Tile; _tileCount = new uint[_tilesX * _tilesY]; _tileStart = new uint[_tilesX * _tilesY];
        try
        {
            (_list, _listMemory, _listMapped) = Make((long)MaxDrawnCap * sizeof(Gpu));
            (_tiles, _tilesMemory, _tilesMapped) = Make((_tileCount.Length + (long)MaxIndices) * 4);
            new Span<uint>((void*)_tilesMapped, _tileCount.Length).Clear();
            _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
            _sets = new DescriptorSets(gpu,
            [
                new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler), new Binding(VkDescriptorType.CombinedImageSampler),
                new Binding(VkDescriptorType.StorageImage), new Binding(VkDescriptorType.StorageBuffer), new Binding(VkDescriptorType.StorageBuffer),
            ], 3);
            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout], [push], null);
            _pipeline = Pipelines.CreateCompute(gpu, _layout, "bolts.comp");
        }
        catch { Dispose(); throw; }
    }

    private (VkBuffer, VmaAllocation, nint) Make(long bytes)
    {
        if (_gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)bytes, Usage = VkBufferUsageFlags.StorageBufferBit },
                new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto, Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit },
                out var buffer, out var memory, out VmaAllocationInfo info) != VkResult.Success) throw new InvalidOperationException("Could not create a bolt buffer.");
        return (buffer, memory, (nint)info.PMappedData);
    }

    /// <summary>The post pass's three pictures the bolts may be drawn from: the two TAA histories and the depth of field's; they are drawn into the last.</summary>
    public void Bind(GpuImage history0, GpuImage history1, GpuImage dof)
    {
        var sources = new[] { history0, history1, dof };
        for (var i = 0; i < 3; i++)
        {
            _sets.WriteSampled(i, 0, _scene.DepthView, _nearest, SceneTargets.DepthReadLayout);
            _sets.WriteSampled(i, 1, _scene.VolumeDepth.View, _nearest, VkImageLayout.General);
            _sets.WriteSampled(i, 2, sources[i].View, _nearest, VkImageLayout.General);
            _sets.WriteStorage(i, 3, dof.View);
            _sets.WriteBuffer(i, 4, VkDescriptorType.StorageBuffer, _list, new ByteSize64((ulong)(MaxDrawnCap * sizeof(Gpu))));
            _sets.WriteBuffer(i, 5, VkDescriptorType.StorageBuffer, _tiles, new ByteSize64((ulong)((_tileCount.Length + MaxIndices) * 4L)));
        }
        _bound = true;
    }

    /// <summary>A bolt leaves <paramref name="from"/> (picture place) along <paramref name="dir"/> at <paramref name="start"/>, and ends <paramref name="end"/> metres on.</summary>
    public void Fly(Vector3 from, Vector3 dir, float end, int weapon, float speed, float length, float width, double start)
    {
        if (end <= 0 || speed <= 0) return; ref var o = ref _all[_next];
        if (o.Used && Now - o.Start < (o.End + o.Length) / o.Speed) Lost++;
        o = new One { Start = start, From = from, Dir = dir, End = end, Speed = speed, Length = MathF.Max(0.1f, length), Width = MathF.Max(0.005f, width), Weapon = (byte)Math.Clamp(weapon, 0, Weapons - 1), Used = true };
        _next = (_next + 1) % _all.Length;
    }

    /// <summary>A short flash of light in the weapon's colour at <paramref name="at"/> (a strike, or the emitter as the bolt leaves).</summary>
    public void Glow(Vector3 at, int weapon, double start, float life, float strength)
    {
        _flashes[_nextFlash] = new Flash { Start = start, At = at, Life = life, Strength = strength, Weapon = (byte)Math.Clamp(weapon, 0, Weapons - 1) }; _nextFlash = (_nextFlash + 1) % MaxFlashes;
    }

    /// <summary>The colour of a weapon's bolt (linear rgb, look.bolts.byWeapon).</summary>
    public static Vector3 ColourOf(int weapon, Look.BoltsLook look)
    {
        var c = look.ByWeapon; var v = weapon switch { Gun => c?.Gun, Marksman => c?.Marksman, Shortgun => c?.Shortgun, Pistol => c?.Pistol, _ => c?.Rifle } ?? (weapon == Gun ? [1f, 0.12f, 0.08f] : weapon is Marksman or Shortgun ? [0.3f, 1f, 0.35f] : [0.25f, 0.55f, 1f]);
        return v.Length >= 3 ? new Vector3(v[0], v[1], v[2]) : Vector3.One;
    }

    /// <summary>How far a weapon's bolt lights (m, look.bolts.reach).</summary>
    public static float ReachOf(int weapon, Look.BoltsLook look)
    {
        var r = look.Reach; return weapon switch { Gun => r?.Gun, Marksman => r?.Marksman, Shortgun => r?.Shortgun, Pistol => r?.Pistol, _ => r?.Rifle } ?? 6;
    }

    /// <summary>The picture's zero point moved.</summary>
    public void Shift(Vector3 by) { for (var i = 0; i < _all.Length; i++) _all[i].From += by; for (var i = 0; i < MaxFlashes; i++) _flashes[i].At += by; }

    public void Prepare(in FrameInfo frame)
    {
        var look = Look.GameLook.Bolts ?? new Look.BoltsLook(); for (var k = 0; k < Weapons; k++) _colour[k] = ColourOf(k, look); _frame.Bolts.Look(_colour, look.Scorch, look.OnSurfaces, look.Soft, look.InSmoke, look.AirWidth + (look.NightAirWidth - look.AirWidth) * Night, look.AirMost, look.SmokeMost);
        var eye = frame.CameraPosition; var n = 0;
        for (var i = 0; i < _all.Length; i++)
        {
            ref var o = ref _all[i]; if (!o.Used) continue; var t = (float)(Now - o.Start); if (t < 0) continue; var head = MathF.Min(t * o.Speed, o.End); var tail = MathF.Max(0.35f, t * o.Speed - o.Length);
            if (tail >= o.End) { o.Used = false; continue; } if (head <= tail) continue; // still in the emitter
            var mid = o.From + o.Dir * ((head + tail) * 0.5f); _key[n] = Vector3.DistanceSquared(mid, eye); _order[n++] = i;
        }
        MemoryExtensions.Sort(_key.AsSpan(0, n), _order.AsSpan(0, n)); // nearest first

        // Lights: the nearest bolts, then the flashes.
        var lights = _frame.Bolts; lights.Begin(); var most = Math.Clamp(look.LightsMost, 0, BoltLights.MaxLights); var bright = look.Light;
        for (var k = 0; k < n && lights.Count < most; k++)
        {
            ref var o = ref _all[_order[k]]; var t = (float)(Now - o.Start); var head = MathF.Min(t * o.Speed, o.End); var tail = MathF.Max(0.35f, t * o.Speed - o.Length);
            lights.Add(o.From + o.Dir * tail, o.From + o.Dir * head, ReachOf(o.Weapon, look), _colour[o.Weapon] * bright, ReachOf(o.Weapon, look) * look.GroundReach); // v0.1.8 round 2 (item 8): a smaller pool on the ground
        }
        for (var f = 0; f < MaxFlashes && lights.Count < most; f++)
        {
            ref var g = ref _flashes[f]; var t = (float)(Now - g.Start); if (g.Life <= 0 || t < 0 || t > g.Life) continue; var left = 1 - t / g.Life;
            lights.Add(g.At, g.At + new Vector3(0, 0.05f, 0), ReachOf(g.Weapon, look) * 0.8f, _colour[g.Weapon] * (bright * g.Strength * left), ReachOf(g.Weapon, look) * 0.8f * look.GroundReach);
        }
        lights.End(eye, look.Cell, look.PerCell, look.InAir, look.InVolume, look.Air + look.NightAir * Night);

        // Drawn: the nearest drawnMost, projected and binned into tiles.
        var draw = Math.Min(n, Math.Clamp(look.DrawnMost, 0, MaxDrawnCap)); _drawnN = 0; Array.Clear(_tileCount); var vp = frame.ViewProjNoJitter == default ? frame.ViewProj : frame.ViewProjNoJitter;
        float w = _scene.OutputWidth, h = _scene.OutputHeight; var perRadian = frame.PixelsPerRadian * (h / MathF.Max(1, frame.ScreenHeight));
        for (var k = 0; k < draw; k++)
        {
            ref var o = ref _all[_order[k]]; var t = (float)(Now - o.Start); var headM = MathF.Min(t * o.Speed, o.End); var tailM = MathF.Max(0.35f, t * o.Speed - o.Length);
            var a = Vector4.Transform(new Vector4(o.From + o.Dir * tailM, 1), vp); var b = Vector4.Transform(new Vector4(o.From + o.Dir * headM, 1), vp); var fadeTail = 0.5f;
            const float near = 0.05f; if (a.W < near && b.W < near) continue;
            if (a.W < near) { var s = (near - a.W) / (b.W - a.W); a = Vector4.Lerp(a, b, s); fadeTail = 0.05f; } else if (b.W < near) { var s = (near - b.W) / (a.W - b.W); b = Vector4.Lerp(b, a, s); }
            Vector2 sa = new((a.X / a.W * 0.5f + 0.5f) * w, (a.Y / a.W * 0.5f + 0.5f) * h), sb = new((b.X / b.W * 0.5f + 0.5f) * w, (b.Y / b.W * 0.5f + 0.5f) * h);
            float ra = 0.5f * o.Width * perRadian / a.W, rb = 0.5f * o.Width * perRadian / b.W; var reach = MathF.Max(ra, rb) * 14 + 30;
            if (MathF.Max(sa.X, sb.X) < -reach || MathF.Min(sa.X, sb.X) > w + reach || MathF.Max(sa.Y, sb.Y) < -reach || MathF.Min(sa.Y, sb.Y) > h + reach) continue;
            var core = o.Weapon == Gun ? 1.15f : o.Weapon == Marksman ? 1.3f : 1f; var appear = Math.Clamp(t / 0.03f, 0, 1);
            _drawn[_drawnN] = new Gpu { A = new Vector4(sa, a.Z / a.W, ra), B = new Vector4(sb, b.Z / b.W, rb), Colour = new Vector4(_colour[o.Weapon], core), More = new Vector4(fadeTail, appear, 0, 0) };
            Bin(_drawnN, sa, sb, reach, pass: 0); _drawnN++;
        }
        if (_drawnN == 0) return;
        uint sum = 0; for (var c = 0; c < _tileCount.Length; c++) { var m = Math.Min(_tileCount[c], (uint)PerTile); if (sum + m > MaxIndices) m = sum >= MaxIndices ? 0 : MaxIndices - sum; _tileStart[c] = sum; sum += m; _tileCount[c] = 0; }
        for (var k = 0; k < _drawnN; k++) { ref var g = ref _drawn[k]; var r = MathF.Max(g.A.W, g.B.W) * 14 + 30; Bin(k, new Vector2(g.A.X, g.A.Y), new Vector2(g.B.X, g.B.Y), r, pass: 1); }
        var tiles = new Span<uint>((void*)_tilesMapped, _tileCount.Length + MaxIndices); uint used = 0;
        for (var c = 0; c < _tileCount.Length; c++) { tiles[c] = _tileStart[c] | Math.Min(_tileCount[c], 255u) << 24; used = Math.Max(used, _tileStart[c] + _tileCount[c]); }
        _index.AsSpan(0, (int)used).CopyTo(tiles[_tileCount.Length..]); _drawn.AsSpan(0, _drawnN).CopyTo(new Span<Gpu>((void*)_listMapped, MaxDrawnCap));
        _gpu.Allocator.FlushAllocation(_listMemory, ByteSize.Zero, VkWhole); _gpu.Allocator.FlushAllocation(_tilesMemory, ByteSize.Zero, VkWhole);
        _push = new Push { Params = new Vector4(_tilesX, 0, look.Halo, look.Sheath), More = new Vector4(look.Core, _tilesY, look.Smoke, 0) };
    }

    /// <summary>The tiles a bolt's capsule (ends a and b, out to <paramref name="reach"/> pixels) touches: counted (pass 0) or listed (pass 1).</summary>
    private void Bin(int bolt, Vector2 a, Vector2 b, float reach, int pass)
    {
        int x0 = Math.Max(0, (int)((MathF.Min(a.X, b.X) - reach) / Tile)), x1 = Math.Min(_tilesX - 1, (int)((MathF.Max(a.X, b.X) + reach) / Tile));
        int y0 = Math.Max(0, (int)((MathF.Min(a.Y, b.Y) - reach) / Tile)), y1 = Math.Min(_tilesY - 1, (int)((MathF.Max(a.Y, b.Y) + reach) / Tile));
        var ab = b - a; var len2 = MathF.Max(Vector2.Dot(ab, ab), 1e-4f); var near = reach + Tile * 0.75f;
        for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
            {
                var centre = new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile); var s = Math.Clamp(Vector2.Dot(centre - a, ab) / len2, 0, 1); if (Vector2.DistanceSquared(centre, a + ab * s) > near * near) continue;
                var c = y * _tilesX + x; if (pass == 0) { _tileCount[c]++; continue; }
                var room = (c + 1 < _tileStart.Length ? _tileStart[c + 1] : (uint)MaxIndices) - _tileStart[c]; if (_tileCount[c] >= room) continue; _index[_tileStart[c] + _tileCount[c]++] = (uint)bolt;
            }
    }

    private static readonly ByteSize VkWhole = new(unchecked((nuint)ulong.MaxValue));

    public void RecordCompute(CommandBuffer commands, in FrameInfo frame) { }
    public void Draw(CommandBuffer commands, in FrameInfo frame) { }

    /// <summary>Draws the bolts of the last <see cref="Prepare"/> over the post picture <paramref name="source"/> (0, 1 the TAA histories, 2 the depth of field's) into the depth of field's
    /// picture. False: nothing to draw (the source stays as it was).</summary>
    public bool Record(CommandBuffer commands, int source)
    {
        if (_drawnN == 0 || !_bound) return false;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, [_frame.Set, _sets[source]], []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, _push with { Params = _push.Params with { Y = source == 2 ? 1 : 0 } });
        commands.Dispatch(_tilesX, _tilesY, 1);
        return true;
    }

    public void Dispose()
    {
        var device = _gpu.Device; if (!_pipeline.IsNull()) device.DestroyPipeline(_pipeline, null); if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null); _sets?.Dispose();
        if (!_nearest.IsNull()) device.DestroySampler(_nearest, null);
        if (!_list.IsNull()) _gpu.Allocator.DestroyBuffer(_list, _listMemory); if (!_tiles.IsNull()) _gpu.Allocator.DestroyBuffer(_tiles, _tilesMemory);
        _frame.Bolts.Begin(); _frame.Bolts.End(Vector3.Zero, 8, 1, 0, 0, 0); // no bolt light left behind
    }
}
