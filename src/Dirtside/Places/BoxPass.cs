using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Places;

/// <summary>One box. At: middle of its foot from the middle of its lot, w yaw. Half: half width, height, half depth, light of its own. Colour: linear, w how dirty.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Box { public Vector4 At, Half, Colour; }

/// <summary>Boxes that belong together (a building): drawn or left out as one. Big: from far only so many of them, the first.</summary>
public sealed class BoxLot { public double X, Z; public float Y, Radius, Height; public readonly List<Box> Boxes = []; public int Big; public bool Drawn; public float Pixels; }

/// <summary>v0.1.3 (look, playtest #24): how a pass draws each box: a plain box, or a broken lump of rock as wide, high and deep (ore_lump_common.glsl; the ore fields).</summary>
public enum BoxShape { Box, Lump }

/// <summary>Thousands of plain boxes in one draw a view. They stand still: kept shadows are drawn again only when <see cref="Changed"/> was called.</summary>
public sealed unsafe class BoxPass : IDepthCaster, IOpaquePass, Dirtside.Render.Rt.IRayCaster, IDisposable
{
    private readonly bool _lumps;
    /// <summary>RT: every box of every lot near enough, as the shared unit box or lump sized and turned (box_common.glsl). Not the loose boxes (small, moving),
    /// nor a pass that casts no shadows.</summary>
    public void AddRays(Dirtside.Render.Rt.RayScene scene, in FrameInfo frame)
    {
        if (!CastsShadows || Lots.Count == 0) return; var address = (_lumps ? scene.Shapes.Lump : scene.Shapes.Box).Address.Value;
        foreach (var l in Lots)
        {
            var at = new Vector3((float)(l.X - _ox), l.Y, (float)(l.Z - _oz)); if (l.Radius < 0.3f || l.Boxes.Count == 0 || !scene.InRange(at, l.Radius + l.Height)) continue;
            var boxes = CollectionsMarshal.AsSpan(l.Boxes); var slots = scene.Reserve(boxes.Length, out var first); if (slots.IsEmpty) return; var colours = scene.Colours(first, boxes.Length);
            for (var i = 0; i < boxes.Length; i++)
            {
                ref var b = ref boxes[i];
                slots[i] = Dirtside.Render.Rt.RtInstance.MakeYaw(address, at + new Vector3(b.At.X, b.At.Y, b.At.Z), b.At.W, new Vector3(b.Half.X, b.Half.Y, b.Half.Z), MathF.Min(b.Half.X, MathF.Min(b.Half.Y, b.Half.Z)) > 1e-3f ? Dirtside.Render.Rt.RayScene.Static : 0u, first + i); // a box of no size is hit by nothing
                colours[i] = Dirtside.Render.Rt.RayScene.PackBox(new Vector3(b.Colour.X, b.Colour.Y, b.Colour.Z), _lumps ? 0 : b.Half.W); // RT T5: a lump's fourth number is its glint, not a light
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Push { public Matrix4x4 ViewProj; }
    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit; private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly VkPipelineLayout _layout, _depthLayout; private readonly VkPipeline _colour, _prepass, _shadow; private readonly UploadBuffer _boxes; private int _cursor, _room, _first, _count; private double _ox, _oz; private readonly int _vertices;
    public List<BoxLot> Lots { get; } = [];
    /// <summary>Build 4 yards: boxes their owner places afresh each frame (picture coordinates, already culled), drawn after the lots: <see cref="LooseCount"/> of <see cref="Loose"/>.</summary>
    public Box[] Loose { get; set; } = [];
    public int LooseCount { get; set; }
    /// <summary>False: nothing of this pass goes into the sun's shadows (items riding belts: many, small, moving). They still fill the camera's depth.</summary>
    public bool CastsShadows { get; init; } = true;
    public long ShadowVersion { get; private set; }
    public int LastBoxes => _count;
    public void Changed() => ShadowVersion++;
    /// <summary>The map point that is (0, 0) in the picture.</summary>
    public void SetOrigin(double x, double z) { if (x != _ox || z != _oz) ShadowVersion++; (_ox, _oz) = (x, z); }

    public BoxPass(GpuContext gpu, FrameLighting frame, BoxShape shape = BoxShape.Box)
    {
        var lumps = shape == BoxShape.Lump; _lumps = lumps; /* RT */ _vertices = lumps ? 240 : 36; string vert = lumps ? "ore_lump.vert" : "box.vert", frag = lumps ? "ore_lump.frag" : "box.frag", depth = lumps ? "ore_lump_depth.vert" : "box_depth.vert";
        _gpu = gpu; _frame = frame; _boxes = new UploadBuffer(gpu, VkBufferUsageFlags.VertexBufferBit); var push = new VkPushConstantRange { StageFlags = Stages, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
        _layout = gpu.Device.CreatePipelineLayout([frame.Layout], [push], null); _depthLayout = gpu.Device.CreatePipelineLayout([], [push], null);
        var input = new VertexInput(1, 3).AddBinding(0, ByteSize.Of<Box>(), VkVertexInputRate.Instance); for (var i = 0; i < 3; i++) input = input.AddAttribute(i, 0, VkFormat.R32G32B32A32SFloat, (ByteSize)(i * 16));
        _colour = Pipelines.CreateGraphics(gpu, _layout, vert, frag, input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.TestOnly);
        _prepass = Pipelines.CreateGraphics(gpu, _depthLayout, depth, "crowd_depth.frag", input, VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.None);
        _shadow = Pipelines.CreateGraphics(gpu, _depthLayout, depth, "crowd_depth.frag", input, VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
    }

    public void Prepare(in FrameInfo frame)
    {
        _cursor = 0; var loose = Math.Clamp(LooseCount, 0, Loose.Length); var total = 1 + loose; foreach (var l in Lots) total += l.Boxes.Count; if (_boxes.Ensure((long)total * (ShadowPass.CascadeCount + 1) * sizeof(Box)) || _room == 0) _room = (int)(_boxes.Capacity / sizeof(Box));
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(frame.ViewProj, planes); frame.ClampFar(planes); var perRadian = frame.PixelsPerRadian; _first = 0;
        foreach (var l in Lots)
        {
            var mid = new Vector3((float)(l.X - _ox), l.Y + l.Height / 2, (float)(l.Z - _oz)); l.Drawn = MeshPass.SphereVisible(planes, mid, l.Radius); if (!l.Drawn) continue; l.Pixels = l.Radius / MathF.Max(1, Vector3.Distance(frame.CameraPosition, mid)) * perRadian; if (l.Pixels < 0.7f) { l.Drawn = false; continue; }
            Put(l, mid with { Y = l.Y }, l.Pixels < 16 ? l.Big : l.Boxes.Count);
        }
        if (loose > 0) { var n = Math.Min(loose, _room - _cursor); Loose.AsSpan(0, n).CopyTo(new Span<Box>((Box*)_boxes.Data + _cursor, n)); _cursor += n; }
        _count = _cursor;
    }
    private void Put(BoxLot l, Vector3 at, int many) { var to = (Box*)_boxes.Data; var b = CollectionsMarshal.AsSpan(l.Boxes); for (var i = 0; i < many && _cursor < _room; i++) { var x = b[i]; x.At += new Vector4(at, 0); to[_cursor++] = x; } }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        _boxes.Flush((long)_cursor * sizeof(Box)); if (_count == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, _colour); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []); Run(commands, _layout, frame.ViewProj, _first, _count);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        if (kind == DepthPassKind.Prepass) { if (_count == 0) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, _prepass); Run(commands, _depthLayout, viewProj, _first, _count); return; }
        if (!CastsShadows) return;
        var width = 2f / MathF.Max(new Vector3(viewProj.M11, viewProj.M21, viewProj.M31).Length(), 1e-6f); Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(viewProj, planes); var first = _cursor;
        foreach (var l in Lots) { if (l.Radius * 2 < width / 1000) continue; var at = new Vector3((float)(l.X - _ox), l.Y, (float)(l.Z - _oz)); if (MeshPass.SphereVisible(planes, at with { Y = l.Y + l.Height / 2 }, l.Radius)) Put(l, at, width > 400 ? l.Big : l.Boxes.Count); }
        if (_cursor == first) return; commands.BindPipeline(VkPipelineBindPoint.Graphics, _shadow); Run(commands, _depthLayout, viewProj, first, _cursor - first);
    }

    private void Run(CommandBuffer commands, VkPipelineLayout layout, Matrix4x4 viewProj, int first, int count)
    {
        commands.PushConstants(layout, Stages, ByteSize.Zero, new Push { ViewProj = viewProj }); commands.BindVertexBuffers(0, [_boxes.Buffer], [new ByteSize64(0)]); commands.Draw(_vertices, count, 0, first);
    }

    public void Dispose()
    {
        foreach (var p in new[] { _shadow, _prepass, _colour }) if (!p.IsNull()) _gpu.Device.DestroyPipeline(p, null); _gpu.Device.DestroyPipelineLayout(_depthLayout, null); _gpu.Device.DestroyPipelineLayout(_layout, null); _boxes.Dispose();
    }
}
