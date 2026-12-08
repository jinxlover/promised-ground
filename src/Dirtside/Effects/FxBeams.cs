using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Render;

namespace Dirtside.Effects;

/// <summary>
/// v0.1.2 (defences W3, B10 3): the spotlights' beams. Each shining spotlight is one soft see-through cone from its lamp to its pool on the ground, drawn additively in the particle
/// place (after the solid world, depth-tested, never written) by shaders/beam.vert and beam.frag. No vertex buffer: the cone is made from push constants, one draw a beam.
/// The places part fills <see cref="Set"/> each frame from the rules' lights (Places/DefenceDraw.cs). At most <see cref="Most"/>; nothing is allocated per frame.
/// </summary>
public sealed unsafe class FxBeams : IParticleEffect, IDisposable
{
    public const int Most = 32, Sides = 24;
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Vector4 Apex, Pool, Colour, More; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly VkPipelineLayout _layout; private readonly VkPipeline _pipeline;
    private readonly Push[] _beams = new Push[Most]; private int _n;

    public FxBeams(GpuContext gpu, FrameLighting frame)
    {
        _gpu = gpu; _frame = frame;
        try
        {
            var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout], [push], null);
            _pipeline = Pipelines.CreateGraphics(gpu, _layout, "beam.vert", "beam.frag", null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
        }
        catch { Dispose(); throw; }
    }

    /// <summary>Beams drawn last frame (for the summary and the checks).</summary>
    public int Count => _n;

    /// <summary>Forget last frame's beams.</summary>
    public void Clear() => _n = 0;

    /// <summary>One beam this frame: from the lamp at <paramref name="lamp"/> (picture space) to the pool's middle on the ground, with the pool's radius; colour and brightness;
    /// haze: how much of it shows in the air; night: 0 day .. 1.</summary>
    public void Set(Vector3 lamp, float lampRadius, Vector3 pool, float poolRadius, Vector3 colour, float brightness, float haze, float night)
    {
        if (_n >= Most || brightness <= 0 || night <= 0) return; _beams[_n++] = new Push { Apex = new Vector4(lamp, MathF.Max(0.1f, lampRadius)), Pool = new Vector4(pool, MathF.Max(0.5f, poolRadius)), Colour = new Vector4(colour, brightness), More = new Vector4(haze, night, 0, 0) };
    }

    public void Prepare(in FrameInfo frame) { }
    public void RecordCompute(CommandBuffer commands, in FrameInfo frame) { }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (_n == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []);
        for (var i = 0; i < _n; i++) { commands.PushConstants(_layout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, _beams[i]); commands.Draw(Sides * 6, 1, 0, 0); }
    }

    public void Dispose()
    {
        var device = _gpu.Device; if (!_pipeline.IsNull()) device.DestroyPipeline(_pipeline, null); if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
    }
}
