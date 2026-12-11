using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// v0.2 (performance, Step 2b of docs/PERFORMANCE_FIXES.md): the bolts' glow in the air, worked out once a frame. Every lit pixel of the ground, men, bugs and buildings
/// looped over up to look.bolts.inAir bolts in lighting.glsl hazed (two arc tangents and a square root each), twice where the haze was asked twice. Now one small compute
/// pass (shaders/air_glow.comp) fills a grid over the picture (<see cref="Across"/> x <see cref="Down"/> cells, <see cref="Slices"/> slices spaced evenly in log distance
/// from 2 m to <see cref="FogGrid.Far"/>), and hazed reads that. Each slice of each cell holds two texels: the glow gathered from the camera to the slice's near side, and
/// what the slice itself adds with where along the ray it rises and how sharply, so a pixel inside a slice gets the rise where the bolt is, not spread over the slice
/// (review of v02-ground: a man in front of a bolt took half its glow). Twice the fog grid's cells across, so a far bolt's narrow core keeps its brightness.
/// It runs first thing in the frame, after the bolts are written and before anything lit is drawn. The grid lives in set 0 (<see cref="FrameLighting.AirGlowGrid"/>).
/// Nothing is allocated per frame.
/// </summary>
public sealed unsafe class AirGlow : IDisposable
{
    /// <summary>The grid's cells across and down and its slices; lighting.glsl AIR_X, AIR_Y, AIR_SLICES must match (and AIR_NEAR, AIR_FAR 2 m and <see cref="FogGrid.Far"/>).
    /// The volume is <see cref="Depth"/> deep: two texels a slice.</summary>
    public const int Across = 256, Down = 144, Slices = 48, Depth = Slices * 2;

    private readonly GpuContext _gpu;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _fill;
    private readonly VkDescriptorSet[] _bound = null!; // made once: nothing allocated a frame
    private readonly FrameLighting _frame = null!;

    public AirGlow(GpuContext gpu, FrameLighting frame)
    {
        _gpu = gpu;
        try
        {
            _sets = new DescriptorSets(gpu, [new Binding(VkDescriptorType.StorageImage, Stages: VkShaderStageFlags.ComputeBit)]);
            _sets.WriteStorage(0, 0, frame.AirGlowGrid.View);
            _frame = frame;
            _bound = [frame.Set, _sets[0]]; // v0.3.8 (contract): set 0 is per frame slot; [0] is set again each frame (Record)
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout], [], null);
            _fill = Pipelines.CreateCompute(gpu, _layout, "air_glow.comp");
        }
        catch { Dispose(); throw; }
    }

    /// <summary>Fills the grid. Record before any lit pass (they read it in every stage).</summary>
    public void Record(CommandBuffer commands)
    {
        // What read the grid before (the last frame, still on the card) is done before it is written again.
        Sync.Memory(commands, VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        _bound[0] = _frame.Set;
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, _bound, []);
        commands.BindPipeline(VkPipelineBindPoint.Compute, _fill);
        commands.Dispatch(Across / 8, Down / 8, Slices);
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.AllCommandsBit,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        if (!_fill.IsNull()) device.DestroyPipeline(_fill, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
    }
}
