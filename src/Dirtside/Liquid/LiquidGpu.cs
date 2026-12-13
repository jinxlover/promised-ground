using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Gfx;
using Dirtside.Gore;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Liquid;

/// <summary>Mirrors LiquidParams in shaders/liquid_common.glsl.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct LiquidParams { public Vector4 Coarse, Step, Rules, Origin, Plumes, Fine; }

/// <summary>A block of 16 m (64 x 64 fine cells): its slot in the window, where it is (blocks), and a flag (new / vertex step).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct LiquidBlock { public int Slot, X, Z, W; }

/// <summary>
/// Blood and bug juice on the card (Build 5, liquid-look W3; U-liquids.md 3D as check-U and the critic corrected it). Holds the rules' copy as our side last saw it (one metre cells,
/// <see cref="CoarseSide"/> a side round the camera, written by <see cref="LiquidSeen"/>), and the card's own flow on quarter-metre cells (<see cref="FineSide"/> a side, 256 m)
/// that keeps its state from frame to frame: virtual pipes over the real ground, held to the rules' volume. Only wet blocks run, and only where our side watches now; the rest are
/// held as last seen. The flow is recorded in C0's compute hook before the ground is drawn (no frame late); the surface is drawn after the ground; the ground reads the same set
/// for soaked soil, stains, the far view and the plumes where blood reaches a river. Everything is made once: nothing is allocated per frame.
/// </summary>
public sealed unsafe class LiquidGpu : IDisposable
{
    public const int FineSide = 1024, BlockCells = 64, SlotsSide = FineSide / BlockCells, Slots = SlotsSide * SlotsSide, CoarseSide = 1024, MostPlumes = 64, MostDrawn = 2 * Slots;
    public const float Cell = 0.25f, BlockMetres = BlockCells * Cell;
    /// <summary>Ground for at most this many blocks a frame (64 x 64 heights each).</summary>
    public const int GroundBlocksAFrame = 8;
    /// <summary>Frames a block keeps running after the rules say it is dry, so what the card still holds drains away.</summary>
    private const int Linger = 150;
    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit | VkShaderStageFlags.ComputeBit;

    [StructLayout(LayoutKind.Sequential)] private struct FlowPush { public int Mode, Count; public float Pad0, Pad1; }
    [StructLayout(LayoutKind.Sequential)] private struct SurfacePush { public Matrix4x4 ViewProj; public Vector4 Info; }
    private struct Slot { public int X, Z, Linger; public byte State; public bool Placed, Ground, Started; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly Earth _earth;
    private readonly DescriptorSets _set; private readonly VkPipelineLayout _flowLayout, _surfaceLayout; private readonly VkPipeline _flow, _surface;
    private readonly (VkBuffer Buffer, VmaAllocation Allocation) _fine, _flux; private readonly GpuBuffer _near, _far; private readonly int _nearIndices, _farIndices;
    public readonly LiveBuffer<LiquidParams> Params; public readonly LiveBuffer<ulong> Coarse; public readonly LiveBuffer<uint> Soil; public readonly LiveBuffer<float> Ground;
    private readonly LiveBuffer<LiquidBlock> _slots, _run, _draw; public readonly LiveBuffer<Vector4> Plumes;
    private readonly Slot[] _slot = new Slot[Slots]; private readonly int[] _groundQueue = new int[Slots]; private int _queued;
    private int _runN, _freshN, _nearN, _farN; private bool _anyDrawn;

    /// <summary>The descriptor set every liquid pass and the ground read (liquid_common.glsl).</summary>
    public VkDescriptorSetLayout SetLayout => _set.Layout;
    public VkDescriptorSet Set => _set[0];
    /// <summary>The coarse window's lowest cell (map metres); set by <see cref="LiquidSeen.Place"/> when it moves the window.</summary>
    public int CoarseX { get; private set; } = int.MinValue / 2; public int CoarseZ { get; private set; } = int.MinValue / 2;
    /// <summary>The fine window's lowest block.</summary>
    public int FineX { get; private set; } = int.MinValue / 4; public int FineZ { get; private set; } = int.MinValue / 4;
    /// <summary>Blocks that ran, were held, and were drawn in the last frame; ground blocks filled.</summary>
    public int Running => _runN; public int Held { get; private set; } public int Drawn => _nearN + _farN; public long GroundFilled { get; private set; }
    /// <summary>Card steps a frame (2; 1 when the frame was slow).</summary>
    public int StepsAFrame { get; set; } = 2;

    public LiquidGpu(GpuContext gpu, FrameLighting frame, Earth earth)
    {
        _gpu = gpu; _frame = frame; _earth = earth; var device = gpu.Device;
        try
        {
            Params = new LiveBuffer<LiquidParams>(gpu, 1); Coarse = new LiveBuffer<ulong>(gpu, CoarseSide * CoarseSide, mostRanges: 2048); Soil = new LiveBuffer<uint>(gpu, CoarseSide * CoarseSide, mostRanges: 2048); // v0.3.11 (liquid): a changed tile is one range (LiquidSeen), and a frame changes each of the window's 1,024 at most twice. Past its limit a range costs a look through all of them (UploadBuffer.Add): that was the 55 ms of issue 142
            Ground = new LiveBuffer<float>(gpu, FineSide * FineSide); _slots = new LiveBuffer<LiquidBlock>(gpu, Slots); _run = new LiveBuffer<LiquidBlock>(gpu, Slots); _draw = new LiveBuffer<LiquidBlock>(gpu, MostDrawn);
            Plumes = new LiveBuffer<Vector4>(gpu, MostPlumes * 2);
            for (var i = 0; i < Slots; i++) _slots.Data[i] = new LiquidBlock { Slot = int.MinValue, X = int.MinValue, Z = 0, W = 0 }; _slots.Flush();
            _fine = DeviceBuffer((long)FineSide * FineSide * 16); _flux = DeviceBuffer((long)FineSide * FineSide * 16);
            var b = new Binding(VkDescriptorType.StorageBuffer, 1, Stages);
            _set = new DescriptorSets(gpu, [b, b, b, b, b, b, b, b, b, b]);
            _set.WriteBuffer(0, 0, VkDescriptorType.StorageBuffer, Params.Buffer, Params.Bytes); _set.WriteBuffer(0, 1, VkDescriptorType.StorageBuffer, Coarse.Buffer, Coarse.Bytes);
            _set.WriteBuffer(0, 2, VkDescriptorType.StorageBuffer, Soil.Buffer, Soil.Bytes);
            _set.WriteBuffer(0, 3, VkDescriptorType.StorageBuffer, _fine.Buffer, new ByteSize64((ulong)FineSide * FineSide * 16)); _set.WriteBuffer(0, 4, VkDescriptorType.StorageBuffer, _flux.Buffer, new ByteSize64((ulong)FineSide * FineSide * 16));
            _set.WriteBuffer(0, 5, VkDescriptorType.StorageBuffer, Ground.Buffer, Ground.Bytes); _set.WriteBuffer(0, 6, VkDescriptorType.StorageBuffer, _slots.Buffer, _slots.Bytes);
            _set.WriteBuffer(0, 7, VkDescriptorType.StorageBuffer, _run.Buffer, _run.Bytes); _set.WriteBuffer(0, 8, VkDescriptorType.StorageBuffer, _draw.Buffer, _draw.Bytes);
            _set.WriteBuffer(0, 9, VkDescriptorType.StorageBuffer, Plumes.Buffer, Plumes.Bytes);
            _flowLayout = device.CreatePipelineLayout([_set.Layout], [new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = ByteSize.Zero, Size = ByteSize.Of<FlowPush>() }], null);
            _surfaceLayout = device.CreatePipelineLayout([frame.Layout, _set.Layout], [new VkPushConstantRange { StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, Offset = ByteSize.Zero, Size = ByteSize.Of<SurfacePush>() }], null);
            _flow = Pipelines.CreateCompute(gpu, _flowLayout, "liquid_flow.comp");
            _surface = Pipelines.CreateGraphics(gpu, _surfaceLayout, "liquid_surface.vert", "liquid_surface.frag", null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
            var near = Lattice(1); var far = Lattice(2); _nearIndices = near.Length; _farIndices = far.Length;
            _near = GpuBuffer.CreateStatic<uint>(gpu, near, VkBufferUsageFlags.IndexBufferBit); _far = GpuBuffer.CreateStatic<uint>(gpu, far, VkBufferUsageFlags.IndexBufferBit);
            Params.Span[0] = new LiquidParams { Coarse = new Vector4(CoarseX, CoarseZ, 0, 30), Rules = new Vector4(3, 15, 0.15f, 0.002f) }; Params.Flush(); Coarse.Span.Clear(); Soil.Span.Clear(); Coarse.Flush(); Soil.Flush(); /* v0.3.11 (review): the window begins empty on the card too: LiquidSeen writes only where a tile lies or lay, and new memory there holds whatever was in it before */
        }
        catch { Dispose(); throw; }
    }

    private (VkBuffer, VmaAllocation) DeviceBuffer(long bytes)
    {
        var result = _gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = (ByteSize)bytes, Usage = VkBufferUsageFlags.StorageBufferBit }, new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice }, out var buffer, out var allocation, out VmaAllocationInfo _);
        if (result != VkResult.Success) throw new InvalidOperationException($"Could not create a liquid buffer: {result}");
        return (buffer, allocation);
    }

    /// <summary>Triangles over a block's vertex grid, a vertex every <paramref name="step"/> cells (the far edge is the next block's first row).</summary>
    private static uint[] Lattice(int step)
    {
        var side = BlockCells / step + 1; var all = new List<uint>(); uint V(int i, int j) => (uint)(j * side + i);
        for (var j = 0; j < side - 1; j++) for (var i = 0; i < side - 1; i++) all.AddRange([V(i, j), V(i, j + 1), V(i + 1, j + 1), V(i, j), V(i + 1, j + 1), V(i + 1, j)]);
        return all.ToArray();
    }

    // ------------------------------------------------------------------------------------------------ the windows

    /// <summary>Moves the coarse window so its lowest cell is here (map metres, whole tiles of 32). Only <see cref="LiquidSeen.Place"/> calls it, and writes the tiles that come in or go out.
    /// A metre cell x, z lies at: its tile's place (z / 32 &amp; 31, x / 32 &amp; 31) times 1,024, then its row in the tile, then the cell (coarseIndex in liquid_common.glsl).</summary>
    public void PlaceCoarse(int x, int z) { CoarseX = x; CoarseZ = z; }

    /// <summary>The ground changed in a circle: its blocks take the ground again (a few a frame).</summary>
    public void GroundChanged(float x, float z, float r)
    {
        int b0 = (int)MathF.Floor((x - r) / BlockMetres), b1 = (int)MathF.Floor((x + r) / BlockMetres), c0 = (int)MathF.Floor((z - r) / BlockMetres), c1 = (int)MathF.Floor((z + r) / BlockMetres);
        for (var bz = c0; bz <= c1; bz++) for (var bx = b0; bx <= b1; bx++) { ref var s = ref _slot[SlotOf(bx, bz)]; if (s.Placed && s.X == bx && s.Z == bz) Queue(SlotOf(bx, bz)); } // drawn on the old heights until the new are in
    }

    public static int SlotOf(int bx, int bz) => (bz & SlotsSide - 1) * SlotsSide + (bx & SlotsSide - 1);
    private void Queue(int slot) { for (var i = 0; i < _queued; i++) if (_groundQueue[i] == slot) return; if (_queued < Slots) _groundQueue[_queued++] = slot; }

    /// <summary>Each frame, before it is recorded. focus: where the camera looks (map metres). wet(bx, bz): the block holds liquid (as our side last saw it); watched(bx, bz): our side
    /// watches it now. eye: the camera (map metres), for how finely each block is drawn. dt: seconds since the last frame.</summary>
    public void Frame(Vector2 focus, Vector3 eye, float dt, double originX, double originZ, float time, Func<int, int, bool> wet, Func<int, int, bool> watched)
    {
        FineX = (int)MathF.Floor(focus.X / BlockMetres) - SlotsSide / 2; FineZ = (int)MathF.Floor(focus.Y / BlockMetres) - SlotsSide / 2;
        _runN = _freshN = _nearN = _farN = 0; var held = 0; var fresh = 0;
        for (var j = 0; j < SlotsSide; j++) for (var i = 0; i < SlotsSide; i++)
        {
            int bx = FineX + i, bz = FineZ + j, k = SlotOf(bx, bz); ref var s = ref _slot[k];
            var isWet = wet(bx, bz);
            if (!s.Placed || s.X != bx || s.Z != bz)
            {
                if (!isWet) { if (s.Placed) Empty(k); continue; }
                s = new Slot { X = bx, Z = bz, Placed = true }; Queue(k);
            }
            if (isWet) s.Linger = Linger; else if (--s.Linger <= 0) { Empty(k); continue; }
            // A block draws and flows only once its ground is in and it has started from the rules' copy (this frame's first dispatch starts it).
            if (!s.Ground) { _slots.Data[k] = new LiquidBlock { Slot = s.X, X = s.Z, Z = 0, W = 0 }; continue; }
            var flowing = watched(bx, bz); s.State = flowing ? (byte)1 : (byte)2;
            if (flowing) _run.Data[_runN++] = new LiquidBlock { Slot = k, X = bx, Z = bz, W = s.Started ? 0 : 1 };
            else { held++; if (!s.Started) _fresh[fresh++] = k; }
            s.Started = true; _anyDrawn = true; _slots.Data[k] = new LiquidBlock { Slot = s.X, X = s.Z, Z = s.State, W = 1 };
        }
        // Held blocks that have just come in start from the rules' copy too: they follow the flowing ones in the list, and only start.
        for (var f = 0; f < fresh; f++) { ref var s = ref _slot[_fresh[f]]; _run.Data[_runN + f] = new LiquidBlock { Slot = _fresh[f], X = s.X, Z = s.Z, W = 1 }; }
        _freshN = fresh;
        Held = held;
        // Near blocks get every cell, far ones every second.
        for (var pass = 0; pass < 2; pass++) for (var k = 0; k < Slots; k++)
        {
            ref var s = ref _slot[k]; if (!s.Placed || !s.Ground) continue;
            var middle = new Vector3((s.X + 0.5f) * BlockMetres, eye.Y, (s.Z + 0.5f) * BlockMetres); var near = Vector3.Distance(middle, eye) < 70;
            if (near != (pass == 0)) continue; _draw.Data[_nearN + _farN] = new LiquidBlock { Slot = k, X = s.X, Z = s.Z, W = near ? 1 : 2 }; if (near) _nearN++; else _farN++;
        }
        FillGround(GroundBlocksAFrame);
        var r = Params.Data[0]; var step = Math.Clamp(dt, 0, 1 / 30f) / Math.Max(1, StepsAFrame);
        r.Step = r.Step with { X = step }; r.Origin = new Vector4((float)originX, (float)originZ, time, StepsAFrame);
        r.Fine = new Vector4(FineX * BlockCells, FineZ * BlockCells, (FineX + SlotsSide) * BlockCells, (FineZ + SlotsSide) * BlockCells); r.Plumes.W = Drawn; Params.Data[0] = r;
        Params.Flush(); _slots.Flush(); _run.Flush(0, _runN + _freshN); _draw.Flush(0, _nearN + _farN); // v0.2 (frames): what this frame wrote goes to the card at the submit
    }
    private readonly int[] _fresh = new int[Slots];
    private void Empty(int k) { _slot[k] = default; _slots.Data[k] = new LiquidBlock { Slot = int.MinValue, X = int.MinValue }; }

    /// <summary>The rules' numbers the flow goes by (war.json "liquid"), the coarse window's state and the plumes' clock.</summary>
    public void Rules(Sim.Battle.BattleData.LiquidData d, bool any, double seconds, int plumes)
    {
        var r = Params.Data[0];
        r.Coarse = new Vector4(CoarseX, CoarseZ, any ? 1 : 0, MathF.Max(d.SoakHolds, 1));
        r.Step = new Vector4(r.Step.X, 8.83f * d.Pipe, d.Loss, (float)seconds); r.Rules = new Vector4(d.SetsFrom, d.SetsAfter, d.SetFlow, d.Film / 1000f);
        r.Plumes = new Vector4(plumes, d.PlumeSeconds, d.PlumeLong, r.Plumes.W); Params.Data[0] = r; Params.Flush();
    }

    /// <summary>Heights of the fine cells of a few queued blocks (the ground with trenches cut in, from the Earth).</summary>
    public void FillGround(int most)
    {
        for (var n = 0; n < most && _queued > 0; n++)
        {
            var k = _groundQueue[0]; _groundQueue[0] = _groundQueue[--_queued]; ref var s = ref _slot[k]; if (!s.Placed) continue;
            var first = (s.Z * BlockCells & FineSide - 1) * FineSide; var at = first + (s.X * BlockCells & FineSide - 1);
            _earth.PageHeights(s.X, s.Z, new Span<float>(Ground.Data + at, FineSide * (BlockCells - 1) + BlockCells), FineSide); // v0.3.11 (liquid): a block is a page of the Earth's: 0.7 ms a block when each height was asked for
            Ground.Flush(first, BlockCells * FineSide); // whole rows: rows next to each other go as one copy
            s.Ground = true; GroundFilled++;
        }
    }

    // ------------------------------------------------------------------------------------------------ recording

    /// <summary>C0's compute hook, before the ground is drawn: new blocks start from the rules' copy, then pipes, depths, and the nudge toward the rules' volume.</summary>
    public void RecordFlow(CommandBuffer commands, FrameInfo info)
    {
        if (_runN + _freshN == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _flow); commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _flowLayout, 0, [_set[0]], []);
        void Run(int mode, int count) { commands.PushConstants(_flowLayout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, new FlowPush { Mode = mode, Count = count }); commands.Dispatch(count * 16, 1, 1); Barrier(commands); }
        Run(0, _runN + _freshN);
        if (_runN > 0) { for (var s = 0; s < Math.Max(1, StepsAFrame); s++) { Run(1, _runN); Run(2, _runN); } Run(3, _runN); }
        // No clearing of the run list's 'new' marks here: it is mapped memory the card reads when the frame runs, after this returns. Frame() writes it whole each frame.
        _freshN = 0;
    }

    private static void Barrier(CommandBuffer commands) => Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit | VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit,
        VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit | VkAccessFlags.ShaderWriteBit);

    /// <summary>The surface, after the ground (scene scope open, depth tested, not written).</summary>
    public void DrawSurface(CommandBuffer commands, in FrameInfo info)
    {
        if (_nearN + _farN == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _surface); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _surfaceLayout, 0, [_frame.Set, _set[0]], []);
        if (_nearN > 0) Lod(commands, info.ViewProj, 0, _nearN, 1, _near, _nearIndices);
        if (_farN > 0) Lod(commands, info.ViewProj, _nearN, _farN, 2, _far, _farIndices);
    }

    private void Lod(CommandBuffer commands, Matrix4x4 viewProj, int first, int count, int step, GpuBuffer index, int indices)
    {
        commands.PushConstants(_surfaceLayout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, new SurfacePush { ViewProj = viewProj, Info = new Vector4(first, step, BlockCells / step + 1, 0) });
        commands.BindIndexBuffer(index.Buffer, new ByteSize64(0), VkIndexType.UInt32); commands.DrawIndexed(indices, count, 0, 0, 0);
    }

    public bool AnyDrawn => _anyDrawn;

    public void Dispose()
    {
        var device = _gpu.Device;
        if (!_flow.IsNull()) device.DestroyPipeline(_flow, null); if (!_surface.IsNull()) device.DestroyPipeline(_surface, null);
        if (!_flowLayout.IsNull()) device.DestroyPipelineLayout(_flowLayout, null); if (!_surfaceLayout.IsNull()) device.DestroyPipelineLayout(_surfaceLayout, null);
        _set?.Dispose(); _near?.Dispose(); _far?.Dispose();
        if (!_fine.Buffer.IsNull()) _gpu.Allocator.DestroyBuffer(_fine.Buffer, _fine.Allocation); if (!_flux.Buffer.IsNull()) _gpu.Allocator.DestroyBuffer(_flux.Buffer, _flux.Allocation);
        Params?.Dispose(); Coarse?.Dispose(); Soil?.Dispose(); Ground?.Dispose(); _slots?.Dispose(); _run?.Dispose(); _draw?.Dispose(); Plumes?.Dispose();
    }
}
