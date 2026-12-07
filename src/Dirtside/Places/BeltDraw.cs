using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// Build 4 draw hook (C0 contract), owned by the yards-look track (item 8; plan Q 3.4, 3.7). The yards' belts: painted ground tiles with direction chevrons and a surface that moves at
/// the belt's speed, Factorio's style in our own drawing (shaders/belt.*); the items riding them as one instanced draw of boxes without shadows; far away one plate a stretch, each lane
/// in the colour of what rides it; arms swinging; and on the yard's machines (electric mine, electric furnace, hand furnace, whose boxes WarYard draws) a front arrow and what
/// tells them apart. What is where comes from <see cref="BeltLook"/>, which asks IWar.CopyYards, CopyYardThings, CopyLanes, CopyRiders and CopyRidersIn.
/// Made by <see cref="WarYard"/> in a war and called once a frame from its <see cref="WarYard.Frame"/>. It decides nothing and allocates nothing per frame or per body.
/// </summary>
public sealed class BeltDraw : IDisposable
{
    private readonly IWar _war; private readonly BeltLook? _look; private readonly BeltPass _plates; private readonly BoxPass _items, _marks;
    private readonly YardThing[] _things = new YardThing[BeltLook.MostThings]; private readonly LaneStrip[] _strips = new LaneStrip[BeltLook.MostStrips]; private readonly Rider[] _riders = new Rider[1 << 17];
    private readonly BuildingNow[] _all = new BuildingNow[1300]; private readonly Purpose[] _does; private readonly float[] _kindHeight, _kindDeep, _kindWide;
    private readonly List<BoxLot> _spare = []; private int _used, _marksHash = -1; private long _tick = -1, _lanesAt = -100, _marksAt = -100; private double _lastTime = -1;
    private static readonly Vector3 Bone = new(0.85f, 0.83f, 0.76f), Steel = new(0.33f, 0.34f, 0.36f), Soot = new(0.06f, 0.055f, 0.05f), Brick = new(0.32f, 0.08f, 0.04f), Yellow = new(0.85f, 0.62f, 0.05f), Wood = new(0.30f, 0.20f, 0.09f), Glow = new(1, 0.45f, 0.10f);

    public BeltDraw(LiveContext c, IWar war)
    {
        _war = war; var kinds = war.BuildingKinds; _does = new Purpose[kinds.Count]; _kindHeight = new float[kinds.Count]; _kindDeep = new float[kinds.Count]; _kindWide = new float[kinds.Count]; int belt = -1, arm = -1;
        foreach (var k in kinds) { if ((uint)k.Number >= (uint)_does.Length) continue; _does[k.Number] = k.Does; _kindHeight[k.Number] = k.Height; _kindDeep[k.Number] = k.HalfDeep; _kindWide[k.Number] = k.HalfWide; if (k.Does == Purpose.Belt) belt = k.Number; if (k.Does == Purpose.Arm) arm = k.Number; }
        _modelled = new bool[kinds.Count]; foreach (var k in kinds) if ((uint)k.Number < (uint)_modelled.Length) _modelled[k.Number] = WarYard.Modelled(k.Name); // Build 5 (buildings-wire W4)
        var sim = c.Sim; if (belt >= 0) _look = new BeltLook((x, z) => sim.Ground(x, z), belt, arm);
        _plates = new BeltPass(c.Gpu, c.Renderer.Lighting); c.Renderer.Opaque.Add(_plates); c.Renderer.Casters.Add(_plates);
        _items = new BoxPass(c.Gpu, c.Renderer.Lighting) { CastsShadows = false }; c.Renderer.Opaque.Add(_items); c.Renderer.Casters.Add(_items);
        _marks = new BoxPass(c.Gpu, c.Renderer.Lighting); c.Renderer.Opaque.Add(_marks); c.Renderer.Casters.Add(_marks);
        _items.SetOrigin(c.OriginX, c.OriginZ); _marks.SetOrigin(c.OriginX, c.OriginZ);
    }

    /// <summary>Once a frame: the war asked once a tick (stretches and their lanes every half second), the plates and items placed every frame.</summary>
    public void Frame(LiveContext c)
    {
        _items.SetOrigin(c.OriginX, c.OriginZ); _marks.SetOrigin(c.OriginX, c.OriginZ); var tick = c.Sim.Tick; Marks(c, tick); if (_look is null) return;
        var data = c.Sim is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Works : null; const float tickSeconds = 1f / 20;
        if (tick != _tick)
        {
            var lanes = tick - _lanesAt >= 10 || tick < _lanesAt; if (lanes) _lanesAt = tick; _tick = tick; if (data is not null) _look.PerLane = Math.Max(1, data.Belt.PerLane > 0 ? data.Belt.PerLane : 4);
            _look.Refresh(_war, lanes, _things, _strips, _riders);
        }
        var dt = _lastTime < 0 ? 0 : (float)(c.Time - _lastTime); _lastTime = c.Time;
        _look.BeltSpeed = (data?.Belt.Speed ?? 1) * BeltLook.Cell; var swing = (data?.Arm.Swing ?? 24) * tickSeconds; var farLod = data?.FarLod ?? 150;
        var widthPerMetre = 2 * MathF.Tan(c.Camera.FovDeg * MathF.PI / 360) * c.Aspect; var behind = (1 - Math.Clamp(c.Blend, 0, 1)) * tickSeconds;
        _look.Frame(c.Camera.ViewProj(c.Aspect), c.Camera.Position(c.Aspect), c.OriginX, c.OriginZ, widthPerMetre, farLod, swing, behind, dt);
        _plates.Tiles = _look.Tiles; _plates.Count = _look.TilesCount; _items.Loose = _look.Items; _items.LooseCount = _look.ItemsCount;
    }

    // ---- The yard's machines: what WarYard's plain box lacks (a front arrow, what tells them apart). Built again only when they change, at most every half second.

    private void Marks(LiveContext c, long tick)
    {
        if (tick - _marksAt < 10 && tick >= _marksAt) return; _marksAt = tick; var n = _war.CopyBuildings(_all); var hash = n;
        for (var i = 0; i < n; i++) { ref var x = ref _all[i]; if (!Ours(x)) continue; hash = hash * 31 + x.Number * 17 + (int)(x.Built * 16) + (x.Ruin ? 1 : 0) + (x.Busy > 0.05f ? 7 : 0); }
        if (hash == _marksHash) return; _marksHash = hash; _used = 0;
        for (var i = 0; i < n; i++) { ref var x = ref _all[i]; if (Ours(x) && !x.Ruin && x.Built >= 1) Mark(c, x); }
        _marks.Lots.Clear(); for (var i = 0; i < _used; i++) _marks.Lots.Add(_spare[i]); _marks.Changed();
    }

    private bool Ours(in BuildingNow x) => x.Side == Side.Humans && (uint)x.Kind < (uint)_does.Length && _does[x.Kind] is Purpose.ElectricMine or Purpose.ElectricFurnace or Purpose.HandFurnace or Purpose.AdvancedFurnace;

    /// <summary>
    /// On the electric mine, electric furnace and hand furnace: a pale arrow on the roof towards its front (where it gives out), and: the mine's drill head and the chute at its front;
    /// the electric furnace's yellow band and coil; the advanced furnace's band and two short stacks; the hand furnace's brick crown, chimney and fire mouth (glowing while it works).
    /// </summary>
    private void Mark(LiveContext c, in BuildingNow b)
    {
        float h = _kindHeight[b.Kind], d = _kindDeep[b.Kind], w = _kindWide[b.Kind], yaw = b.Yaw; var busy = b.Busy > 0.05f;
        if (_used == _spare.Count) _spare.Add(new BoxLot()); var l = _spare[_used++]; l.Boxes.Clear(); l.X = b.X; l.Z = b.Z; l.Y = c.Sim.Ground(b.X, b.Z); l.Radius = MathF.Max(w, d) + 3; l.Height = h + 3; l.Big = 0;
        _lot = l; _yaw = yaw; // At() puts onto this lot (a method, not a local function: no closure made per building)
        if (_modelled[b.Kind]) { for (var k = -1; k <= 1; k += 2) At(k * 0.32f, 0.02f, d + 1.45f, 0.1f, 0.06f, 0.5f, Bone, 0, -k * MathF.PI / 4); At(0, 0.02f, d + 0.8f, 0.09f, 0.06f, 0.6f, Bone); return; } // Build 5 (buildings-wire W4): its own model shows the drill head, band or crown; the front arrow stays, on the ground before its front
        var top = h + 0.02f; for (var k = -1; k <= 1; k += 2) At(k * 0.32f, top, d * 0.45f, 0.1f, 0.06f, 0.5f, Bone, 0, -k * MathF.PI / 4); At(0, top, d * 0.05f, 0.09f, 0.06f, d * 0.4f, Bone); // the front arrow
        switch (_does[b.Kind])
        {
            case Purpose.ElectricMine: At(0, h, -d * 0.2f, w * 0.35f, 1.4f, w * 0.35f, Steel); At(0, h + 1.4f, -d * 0.2f, w * 0.18f, 0.5f, w * 0.18f, Soot); At(0, 0, d + 0.45f, 0.5f, 0.6f, 0.45f, Steel * 0.8f); At(0, 0.62f, d + 0.6f, 0.4f, 0.06f, 0.3f, busy ? Glow : Soot, busy ? 0.3f : 0); break; // drill head; the chute where ore goes out
            case Purpose.ElectricFurnace: At(0, h * 0.62f, 0, w + 0.03f, h * 0.1f, d + 0.03f, Yellow); At(-w * 0.5f, h, -d * 0.5f, 0.5f, 0.9f, 0.5f, Steel); At(0, h * 0.25f, d + 0.02f, w * 0.3f, h * 0.2f, 0.05f, busy ? Glow : Soot, busy ? 0.4f : 0); break; // band, coil, window
            case Purpose.AdvancedFurnace: At(0, h * 0.62f, 0, w + 0.03f, h * 0.1f, d + 0.03f, Yellow); for (var k = -1; k <= 1; k += 2) At(k * w * 0.4f, h, -d * 0.45f, 0.4f, 1.1f, 0.4f, Soot); At(0, h * 0.25f, d + 0.02f, w * 0.3f, h * 0.2f, 0.05f, busy ? Glow : Soot, busy ? 0.4f : 0); break; // v0.1.1 (A5) stand-in: band, two short dark stacks, window
            case Purpose.HandFurnace: At(0, h, 0, w * 0.8f, 0.5f, d * 0.8f, Brick); At(-w * 0.45f, h, -d * 0.45f, 0.35f, 2.8f, 0.35f, Soot); At(0, 0.3f, d + 0.02f, w * 0.35f, 0.7f, 0.06f, busy ? Glow : Soot, busy ? 0.5f : 0); break; // crown, chimney, fire mouth
        }
    }

    private BoxLot? _lot; private float _yaw; private readonly bool[] _modelled;
    private void At(float x, float y, float z, float hx, float hh, float hz, Vector3 ink, float glow = 0, float turn = 0)
    {
        var l = _lot!; var (s, co) = MathF.SinCos(_yaw); l.Boxes.Add(new Box { At = new Vector4(x * co + z * s, y, -x * s + z * co, _yaw + turn), Half = new Vector4(hx, hh, hz, glow), Colour = new Vector4(ink, glow > 0 ? 0 : 1) }); l.Big = l.Boxes.Count;
    }

    public void Dispose() { _plates.Dispose(); _items.Dispose(); _marks.Dispose(); }
}

/// <summary>The belt plates (<see cref="BeltTile"/>) in one instanced draw, and into the camera's depth with the same cut-outs. Flat on the ground: no shadows of their own.</summary>
public sealed unsafe class BeltPass : IDepthCaster, IOpaquePass, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Matrix4x4 ViewProj; }
    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit; private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly VkPipelineLayout _layout, _depthLayout; private readonly VkPipeline _colour, _prepass; private readonly MappedBuffer _plates; private int _count;
    /// <summary>The plates to draw, <see cref="Count"/> of them; read once a frame in <see cref="Prepare"/>.</summary>
    public BeltTile[] Tiles { get; set; } = [];
    public int Count { get; set; }
    public long ShadowVersion => 0;

    public BeltPass(GpuContext gpu, FrameLighting frame)
    {
        _gpu = gpu; _frame = frame; _plates = new MappedBuffer(gpu, VkBufferUsageFlags.VertexBufferBit); var push = new VkPushConstantRange { StageFlags = Stages, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
        _layout = gpu.Device.CreatePipelineLayout([frame.Layout], [push], null); _depthLayout = gpu.Device.CreatePipelineLayout([], [push], null);
        var input = new VertexInput(1, 5).AddBinding(0, ByteSize.Of<BeltTile>(), VkVertexInputRate.Instance); for (var i = 0; i < 5; i++) input = input.AddAttribute(i, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)(i * 16));
        _colour = Pipelines.CreateGraphics(gpu, _layout, "belt.vert", "belt.frag", input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.TestOnly);
        _prepass = Pipelines.CreateGraphics(gpu, _depthLayout, "belt.vert", "belt_depth.frag", input, VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.None);
    }

    public void Prepare(in FrameInfo frame)
    {
        _count = Math.Clamp(Count, 0, Tiles.Length); if (_count == 0) return; _plates.Ensure((long)_count * sizeof(BeltTile)); var room = (int)(_plates.Capacity / sizeof(BeltTile)); _count = Math.Min(_count, room);
        Tiles.AsSpan(0, _count).CopyTo(new Span<BeltTile>((BeltTile*)_plates.Data, _count)); _plates.Flush((long)_count * sizeof(BeltTile));
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (_count == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, _colour); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []); Run(commands, _layout, frame.ViewProj);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        if (kind != DepthPassKind.Prepass || _count == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, _prepass); Run(commands, _depthLayout, viewProj);
    }

    private void Run(CommandBuffer commands, VkPipelineLayout layout, Matrix4x4 viewProj)
    {
        commands.PushConstants(layout, Stages, ByteSize.Zero, new Push { ViewProj = viewProj }); commands.BindVertexBuffers(0, [_plates.Buffer], [new ByteSize64(0)]); commands.Draw(6, _count, 0, 0);
    }

    public void Dispose()
    {
        foreach (var p in new[] { _prepass, _colour }) if (!p.IsNull()) _gpu.Device.DestroyPipeline(p, null); _gpu.Device.DestroyPipelineLayout(_depthLayout, null); _gpu.Device.DestroyPipelineLayout(_layout, null); _plates.Dispose();
    }
}
