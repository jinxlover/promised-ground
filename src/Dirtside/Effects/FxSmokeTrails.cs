using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Gore;
using Dirtside.Render;

namespace Dirtside.Effects;

/// <summary>
/// v0.3.10 (v0310-bugs-seen): thin smoke or steam left hanging along a way that was flown, as one ribbon turned to the eye (shaders/smoke_trail.vert, .frag): lit by the sun and the sky, wider and thinner as it
/// ages. Whoever flies gives it piece by piece each frame. A Rocket bug's darts use it (FxRounds.Darts.cs); an aircraft's brown smoke can too. Drawn in the particle place, depth tested, never written.
/// </summary>
public sealed unsafe class FxSmokeTrails : IParticleEffect, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Gpu { public Vector4 Ahead, From, To, Behind, Colour, Size; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly VkPipelineLayout _layout; private readonly VkPipeline _pipeline;
    private readonly LiveBuffer<Gpu> _list; private int _n; private Vector4 _more;

    public FxSmokeTrails(GpuContext gpu, FrameLighting frame, int most)
    {
        _gpu = gpu; _frame = frame; _list = new LiveBuffer<Gpu>(gpu, most, VkBufferUsageFlags.VertexBufferBit);
        try
        {
            _layout = gpu.Device.CreatePipelineLayout([frame.Layout], [new VkPushConstantRange { StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, Offset = ByteSize.Zero, Size = ByteSize.Of<RoundPush>() }], null);
            var input = new VertexInput(1, 6).AddBinding(0, ByteSize.Of<Gpu>(), VkVertexInputRate.Instance); for (var k = 0; k < 6; k++) input = input.AddAttribute(k, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)(k * 16));
            _pipeline = Pipelines.CreateGraphics(gpu, _layout, "smoke_trail.vert", "smoke_trail.frag", input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
        }
        catch { Dispose(); throw; }
    }

    /// <param name="pixels">The thinnest it is drawn, in pixels: from far off it fades instead of breaking up.</param>
    public void Begin(float pixels) { _n = 0; _more = new Vector4(0, MathF.Max(0, pixels), 0, 0); }

    /// <summary>One piece of a ribbon, newest end first: its two ends (picture space; w the seconds since that place was passed), the places before and after them for the bend, its colour (w how thick, 0..1) and its
    /// size (x metres wide when new, y when old, z the seconds it lasts).</summary>
    public void Add(Vector4 ahead, Vector4 from, Vector4 to, Vector4 behind, Vector4 colour, Vector4 size) { if (_n < _list.Length) _list.Data[_n++] = new Gpu { Ahead = ahead, From = from, To = to, Behind = behind, Colour = colour, Size = size }; }

    public void Prepare(in FrameInfo frame) { _more.X = frame.PixelsPerRadian; if (_n > 0) _list.Flush(0, _n); }
    public void RecordCompute(CommandBuffer commands, in FrameInfo frame) { }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (_n == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []);
        commands.PushConstants(_layout, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, ByteSize.Zero, new RoundPush { ViewProj = frame.ViewProj, More = _more }); commands.BindVertexBuffers(0, [_list.Buffer], [new ByteSize64(0)]);
        commands.Draw(6, _n, 0, 0);
    }

    public void Dispose()
    {
        var d = _gpu.Device; if (!_pipeline.IsNull()) d.DestroyPipeline(_pipeline, null); if (!_layout.IsNull()) d.DestroyPipelineLayout(_layout, null); _list?.Dispose();
    }
}
