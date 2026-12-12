using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// v0.3.8 (speed back): the clouds' shadows, worked out once a frame. Every lit pixel (ground, men, bugs, buildings, gore) worked out the cloud noise for its sun
/// shadow: two gradient noises, 8 hashes, 8 sines and 8 cosines. Now shaders/cloud_map.comp keeps that noise on a map of <see cref="Size"/> squares a side,
/// <see cref="Metres"/> m each, round the cloud layer's point over the camera, and lighting.glsl cloudNoiseAt reads four squares and blends them. The noise's
/// features are 390 m and 1150 m across, so over 8 m it is as good as straight; the shade's steep edge is made after the blend, never blended.
/// The map wraps round: a square holds the noise at the point that falls on it nearest the camera's, and the noise there never changes, so a frame works out
/// only the squares whose point changed (a strip at the far edge as the camera and the wind move), and every square the first time. The map lives in set 0
/// (<see cref="FrameLighting.CloudMapImage"/>). Recorded first thing in the frame, before anything lit. Allocates nothing after it is made.
/// </summary>
public sealed unsafe class CloudMap : IDisposable
{
    /// <summary>Squares a side and metres a square: lighting.glsl CLOUD_MAP_SIZE and CLOUD_MAP_TEXEL must match. Not a setting: the map must stay far finer than
    /// the clouds (390 m and up) for the picture to be the same, and it costs almost nothing as it is.</summary>
    public const int Size = 1024;
    public const float Metres = 8f;
    /// <summary>What every square holds before the map is first made: the shaders see it and work the noise out themselves (lighting.glsl cloudNoiseAt).</summary>
    public const float NotMade = -1e30f;

    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Vector4 Middle, More; }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame = null!;
    private readonly DescriptorSets _sets = null!;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;
    private readonly VkDescriptorSet[] _bound = null!; // made once: nothing allocated a frame
    private Vector2 _middle, _made;
    private bool _clouds, _ever;

    public CloudMap(GpuContext gpu, FrameLighting frame)
    {
        _gpu = gpu;
        try
        {
            _frame = frame;
            _sets = new DescriptorSets(gpu, [new Binding(VkDescriptorType.StorageImage, Stages: VkShaderStageFlags.ComputeBit)]);
            _sets.WriteStorage(0, 0, frame.CloudMapImage.View);
            _bound = [frame.Set, _sets[0]]; // set 0 is per frame slot; [0] is set again each frame (Record)
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _sets.Layout],
                [new VkPushConstantRange { StageFlags = VkShaderStageFlags.ComputeBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }], null);
            _pipeline = Pipelines.CreateCompute(gpu, _layout, "cloud_map.comp");
        }
        catch { Dispose(); throw; }
    }

    /// <summary>This frame's constants, as they go to the card: the map's middle is the cloud layer's point over the camera (lighting.glsl cloudMapMiddle).</summary>
    public void Prepare(in FrameConstants constants)
    {
        _clouds = constants.World.Z > 0f; // no clouds: lighting.glsl cloudShade never reads the map
        _middle = new Vector2(constants.Camera.X, constants.Camera.Z) + new Vector2(constants.World.X, constants.World.Y) + new Vector2(6f, 2.5f) * constants.Camera.W;
    }

    /// <summary>Works out the squares whose point changed. Record before any lit pass (fragment shaders read it).</summary>
    public void Record(CommandBuffer commands)
    {
        if (!_clouds || !float.IsFinite(_middle.X) || !float.IsFinite(_middle.Y))
            return;
        // What read the map before (the last frame, still on the card) is done before it is written again.
        Sync.Memory(commands, VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.ComputeShaderBit,
            VkAccessFlags.ShaderReadBit, VkAccessFlags.ShaderWriteBit);
        _bound[0] = _frame.Set;
        commands.BindPipeline(VkPipelineBindPoint.Compute, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Compute, _layout, 0, _bound, []);
        commands.PushConstants(_layout, VkShaderStageFlags.ComputeBit, ByteSize.Zero, new Push
        {
            Middle = new Vector4(_middle.X, _middle.Y, _made.X, _made.Y),
            More = new Vector4(_ever ? 0f : 1f, 0f, 0f, 0f),
        });
        commands.Dispatch(Size / 8, Size / 8, 1);
        Sync.Memory(commands, VkPipelineStageFlags.ComputeShaderBit, VkPipelineStageFlags.AllCommandsBit,
            VkAccessFlags.ShaderWriteBit, VkAccessFlags.ShaderReadBit);
        _made = _middle;
        _ever = true;
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        if (!_pipeline.IsNull()) device.DestroyPipeline(_pipeline, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _sets?.Dispose();
    }
}
