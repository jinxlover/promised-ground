using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Places;

/// <summary>One place as the graphics card gets it (96 bytes; place_common.glsl names the fields, one vec4 each from location 6: keep the two the same, CutAwayTests checks).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PlaceInstance
{
    /// <summary>xyz, w yaw.</summary>
    public Vector4 Place;
    /// <summary>Built, health, busy, full.</summary>
    public Vector4 State;
    /// <summary>Phase now, phase last frame, seed 0..1, first part in the parts buffer (the pass fills it in).</summary>
    public Vector4 Move;
    /// <summary>Colour of what it holds, w height (the pass fills it in).</summary>
    public Vector4 Tint;
    /// <summary>Lamps, fires, 0..1; z size (1 as built).</summary>
    public Vector4 Light;
    /// <summary>v0.1.2 (cutaway W3, <see cref="CutAway"/>): x the cut's height in its own metres, y the dithered band, z 1 cut away; all 0 (the default): whole.
    /// Only the camera's passes cut; the shadows keep the whole building. v0.3.10 (v0310-picture, StripDraw): z -1 or -2: it lies on a slope instead, x and y the rise a metre along its
    /// own x and z; -2: its lamps burn red.</summary>
    public Vector4 Cut;
}

/// <summary>
/// Draws thousands of places: instanced, three levels of detail, culled for each view, one draw a kind and level (all materials are in one
/// texture array). Still geometry keeps its shadow cascades; moving parts (<see cref="Moving"/>) go through the velocity prepass.
/// </summary>
public sealed unsafe class PlacePass : IDepthCaster, IOpaquePass, Dirtside.Render.Rt.IRayCaster, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct Push { public Matrix4x4 ViewProj; public Vector4 Misc; } // cards promise room for 128 bytes, no more
    [StructLayout(LayoutKind.Sequential)] private struct GpuPart { public Vector4 Pivot, Axis, How; }

    private sealed class Level(GpuBuffer vertices, GpuBuffer indices, int count, int still) { public readonly GpuBuffer Vertices = vertices, Indices = indices; public readonly int Count = count, Still = still; }

    private sealed class Kind
    {
        public required PlaceModel Model; public required Level[] Levels; public int FirstPart; public Vector3 Centre; public float Radius; public bool Moves;
        /// <summary>v0.1.3 (perf, playtest 13): the whole model moves (a turning spotlight head, a carried crate): all of it is drawn with the moving parts, none with the kept shadows.</summary>
        public bool AllMoving;
        /// <summary>Where the still part of a level's indices ends for this kind (0 when all of it moves).</summary>
        public int StillOf(Level level) => AllMoving ? 0 : level.Still;
        public PlaceInstance[] Items = new PlaceInstance[16]; public Vector3[] Points = new Vector3[16]; public byte[] Lod = new byte[16]; public int Count; public float Reach = 1;
        public int[] First = new int[3], Number = new int[3]; // the camera's own instance runs, shared by its passes
        // RT: the middle level as a mesh rays can hit (its still part; all of it for a moving twin), and a flat colour for a bounce.
        public Blas? Rays; public BlasSource? RaySource; public Vector3 RayTone = RayColour;
    }

    /// <summary>The moving parts' share of the pass: drawn over the kept shadows, with velocity.</summary>
    public sealed class MovingParts(PlacePass pass) : IMovingPass
    {
        public bool HasContent => pass._anyMoving;
        public long ShadowVersion { get; internal set; }
        public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind) { if (kind == DepthPassKind.Shadow) pass.Shadows(commands, viewProj, true); }
        public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame) => pass.Camera(commands, frame, pass._velocity, true);
    }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly List<Kind> _kinds = []; private readonly List<GpuPart> _parts = []; private bool _partsChanged = true;
    private readonly DescriptorSets _set; private readonly VkPipelineLayout _colourLayout, _depthLayout; private readonly VkPipeline _colour, _shadow, _prepass, _velocity; private readonly UploadBuffer _instances, _partBuffer;
    private int _cursor, _capacity; private bool _anyMoving; private FrameInfo _info;

    public LayerTextures Textures { get; }
    public MovingParts Moving { get; }
    public long ShadowVersion { get; private set; }
    /// <summary>Near level while the bounding sphere's radius is at least this many pixels; a quarter of it: the middle level.</summary>
    public float NearPixels { get; set; } = 130f;
    /// <summary>v0.1.2 (cutaway W3): the vec4s of <see cref="PlaceInstance"/>, each one instance attribute from location 6 (place_common.glsl).</summary>
    public static readonly int InstanceVectors = sizeof(PlaceInstance) / 16;
    public long LastTriangles { get; private set; }
    public int LastDrawn { get; private set; }

    public PlacePass(GpuContext gpu, FrameLighting frame, LayerTextures textures)
    {
        _gpu = gpu; _frame = frame; Textures = textures; Moving = new MovingParts(this); _instances = new UploadBuffer(gpu, VkBufferUsageFlags.VertexBufferBit); _partBuffer = new UploadBuffer(gpu, VkBufferUsageFlags.StorageBufferBit);
        // v0.3.8 (places track): 3 each layer's height (G22), 4 the close-up detail kinds (G26), 5 place.frag's layer table (LayerTextures.Table).
        _set = new DescriptorSets(gpu, [new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit), new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit), new Binding(VkDescriptorType.StorageBuffer, 1, VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit),
            new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit), new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit), new Binding(VkDescriptorType.UniformBuffer, 1, VkShaderStageFlags.FragmentBit)]);
        _set.WriteSampled(0, 0, textures.Colour, textures.Sampler, Assets.Texture.Layout); _set.WriteSampled(0, 1, textures.Detail, textures.Sampler, Assets.Texture.Layout);
        _set.WriteSampled(0, 3, textures.Height, textures.Sampler, Assets.Texture.Layout); _set.WriteSampled(0, 4, textures.Close, textures.Sampler, Assets.Texture.Layout); _set.WriteUniform(0, 5, textures.Table.Buffer, new ByteSize64((ulong)textures.TableBytes));
        var push = new VkPushConstantRange { StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() };
        _colourLayout = gpu.Device.CreatePipelineLayout([frame.Layout, _set.Layout], [push], null); _depthLayout = gpu.Device.CreatePipelineLayout([_set.Layout], [push], null);
        var input = new VertexInput(2, 6 + InstanceVectors).AddBinding(0, ByteSize.Of<PlaceVertex>(), VkVertexInputRate.Vertex).AddBinding(1, ByteSize.Of<PlaceInstance>(), VkVertexInputRate.Instance)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, (ByteSize)0).AddAttribute(1, 0, VkFormat.R16G16SFloat, (ByteSize)12).AddAttribute(2, 0, VkFormat.R8G8B8A8SNorm, (ByteSize)16)
            .AddAttribute(3, 0, VkFormat.R8G8B8A8SNorm, (ByteSize)20).AddAttribute(4, 0, VkFormat.R8G8B8A8UNorm, (ByteSize)24).AddAttribute(5, 0, VkFormat.R8G8B8A8UInt, (ByteSize)28);
        for (var i = 0; i < InstanceVectors; i++) input = input.AddAttribute(6 + i, 1, VkFormat.R32G32B32A32SFloat, (ByteSize)(i * 16));
        // Both sides are drawn: unfinished and broken places show their insides, and closed ones hide them for almost nothing after the prepass.
        _colour = Pipelines.CreateGraphics(gpu, _colourLayout, "place.vert", "place.frag", input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.TestOnly);
        _shadow = Pipelines.CreateGraphics(gpu, _depthLayout, "place_depth.vert", "place_depth.frag", input, VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
        _prepass = Pipelines.CreateGraphics(gpu, _depthLayout, "place_depth.vert", "place_depth.frag", input, VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.None);
        _velocity = Pipelines.CreateGraphics(gpu, _depthLayout, "place_depth.vert", "place_velocity.frag", input, SceneTargets.VelocityFormat, SceneTargets.DepthFormat, VkCullModeFlags.None);
    }

    // RT: kinds whose ray mesh waits to be built (all in one go, the next time the scene is filled).
    private readonly List<Kind> _rayDue = [];
    /// <summary>What a bounce off a building looks like when its kind says nothing better (<see cref="RayTone"/>).</summary>
    public static readonly Vector3 RayColour = new(0.30f, 0.28f, 0.25f);
    /// <summary>RT T5: what a bounce off a grown work (a bug work) looks like: dark resin and shell.</summary>
    public static readonly Vector3 GrownTone = new(0.17f, 0.13f, 0.11f);

    /// <summary>RT T5: the flat colour of one of place.frag's material layers, for a bounce: masonry and concrete, iron and steel, timber, loose
    /// goods, glass, the black of a fire's bed. First numbers by eye from the layers' names, not measured from their pictures; plate, iron and farm earth
    /// (v0.3.7, repainted soot black and dug grey) are their new pictures' mean linear colour, so a bounce off them is no longer the old pale tone.
    /// v0.3.8 (places G12): the plate's new picture is about 8% darker on average (chips kept to edges, grime in the seams): its own tone, iron keeps its.</summary>
    public static Vector3 LayerTone(int layer) => layer switch
    {
        0 or 6 => new(0.30f, 0.29f, 0.27f),
        1 => new(0.041f, 0.039f, 0.035f),
        2 => new(0.045f, 0.042f, 0.038f),
        4 or 7 => new(0.14f, 0.13f, 0.12f),
        8 or 9 => new(0.22f, 0.15f, 0.09f),
        10 => new(0.20f, 0.17f, 0.13f),
        17 => new(0.062f, 0.061f, 0.055f),
        15 => new(0.05f, 0.06f, 0.07f),
        16 => new(0.03f, 0.03f, 0.03f),
        25 => new(0.063f, 0.060f, 0.056f), // v0.3.10 (art-field): the airstrip's planks, their white paint, its rolled stone
        26 => new(0.356f, 0.340f, 0.300f),
        27 => new(0.154f, 0.145f, 0.132f),
        _ => RayColour,
    };

    /// <summary>RT T5: a kind's one colour for a bounce: its points' layers mixed (a grown work: <see cref="GrownTone"/>).</summary>
    public static Vector3 RayTone(ReadOnlySpan<PlaceVertex> vertices, bool grown)
    {
        if (grown) return GrownTone; if (vertices.Length == 0) return RayColour;
        var sum = Vector3.Zero; foreach (ref readonly var v in vertices) sum += LayerTone(v.Layer);
        return sum / vertices.Length;
    }

    /// <summary>RT T5: how strongly a place glows for a bounce: our places' fires (Light.Y, 0 to 1) while it stands at a quarter health or more, as
    /// place.frag lights them. A grown work's Light.Y is its breathing, not a fire.</summary>
    public static float RayGlow(in PlaceInstance t) => t.Light.W < 0.5f && t.State.Y >= 0.25f ? MathF.Max(t.Light.Y, 0f) * Dirtside.Render.Rt.RayScene.PlaceFire : 0f;

    /// <summary>RT: what rays hit of a kind: the first <paramref name="indexCount"/> indices of a level, with the foundations reaching down into the
    /// ground as place_common.glsl founded() draws them (not for grown works). Null when that is nothing.</summary>
    public static (float[] Positions, uint[] Indices)? RayMesh(PlaceLevel level, int indexCount, bool grown)
    {
        if (indexCount < 3) return null; var positions = new float[level.Vertices.Length * 3];
        for (var i = 0; i < level.Vertices.Length; i++)
        {
            ref readonly var v = ref level.Vertices[i]; var y = v.Position.Y; if (y < 0.004f && v.Part == 0 && !grown) y -= 1.2f;
            positions[i * 3] = v.Position.X; positions[i * 3 + 1] = y; positions[i * 3 + 2] = v.Position.Z;
        }
        return (positions, level.Indices.AsSpan(0, indexCount / 3 * 3).ToArray());
    }

    private void RayMeshFor(Kind k)
    {
        if (!_gpu.HasRays) return; // a card without rays has no scene
        var level = k.Model.Levels[Math.Min(1, k.Model.Levels.Count - 1)];
        if (RayMesh(level, k.AllMoving ? level.Indices.Length : level.StillIndices, k.Model.Grown) is { } m) { k.RaySource = new BlasSource(m.Positions, m.Indices); k.RayTone = RayTone(level.Vertices, k.Model.Grown); _rayDue.Add(k); }
    }

    /// <summary>RT: every place near enough that is at least a third built: sized, turned and put down as place_common.glsl placeWorld does. A building the
    /// camera has cut away is in the scene for the sun's rays only (its rooms stay in its shade), not for the rays that gather light inside it.
    /// Half-built and ruined places cast as whole ones; parts that move within a still place cast nothing.</summary>
    public void AddRays(Dirtside.Render.Rt.RayScene scene, in FrameInfo frame)
    {
        if (_rayDue.Count > 0)
        {
            var sources = new BlasSource[_rayDue.Count]; for (var i = 0; i < sources.Length; i++) sources[i] = _rayDue[i].RaySource!.Value;
            var made = Blas.BuildMany(_gpu, sources); for (var i = 0; i < made.Length; i++) { _rayDue[i].Rays = made[i]; _rayDue[i].RaySource = null; }
            _rayDue.Clear();
        }
        foreach (var k in _kinds)
        {
            if (k.Rays is not { } mesh || k.Count == 0) continue; var address = mesh.Address.Value; var still = k.AllMoving ? Dirtside.Render.Rt.RayScene.Rigid : Dirtside.Render.Rt.RayScene.Static;
            for (var i = 0; i < k.Count; i++)
            {
                ref var t = ref k.Items[i]; if (t.State.X < 0.35f || t.Light.Z < 0.01f || !scene.InRange(k.Points[i], k.Radius * t.Light.Z)) continue;
                var slot = scene.Reserve(1, out var custom); if (slot.IsEmpty) return;
                slot[0] = Dirtside.Render.Rt.RtInstance.MakeYaw(address, new Vector3(t.Place.X, t.Place.Y, t.Place.Z), t.Place.W, new Vector3(t.Light.Z), t.Cut.Z > 0.5f ? Dirtside.Render.Rt.RayScene.CutAway : still, custom);
                if (t.Cut.Z < -0.5f) { slot[0].Transform[4] += t.Cut.X * t.Light.Z; slot[0].Transform[6] += t.Cut.Y * t.Light.Z; } // v0.3.10 (v0310-picture): sloped, as placeWorld does
                scene.Colours(custom, 1)[0] = Dirtside.Render.Rt.RayScene.Pack(k.RayTone, RayGlow(t)); // RT T5: its kind's tone, and its fires glow
            }
        }
    }

    /// <summary>Uploads a kind; the answer is its number for <see cref="Set"/>.</summary>
    public int Add(PlaceModel model)
    {
        var levels = model.Levels.Select(l => new Level(GpuBuffer.CreateStatic<PlaceVertex>(_gpu, l.Vertices, VkBufferUsageFlags.VertexBufferBit), GpuBuffer.CreateStatic<uint>(_gpu, l.Indices, VkBufferUsageFlags.IndexBufferBit), l.Indices.Length, l.StillIndices)).ToArray();
        // Rooms for what moves out of the box (gates, hammers).
        _kinds.Add(new Kind { Model = model, Levels = levels, FirstPart = _parts.Count, Centre = (model.Min + model.Max) / 2, Radius = Vector3.Distance(model.Min, model.Max) / 2 + 0.5f, Moves = model.Parts.Count > 0 });
        _parts.AddRange(model.Parts.Select(p => new GpuPart { Pivot = new Vector4(p.Pivot, (float)p.Type), Axis = new Vector4(p.Axis, 0), How = new Vector4(p.Rate, p.Amp, 0, 0) })); _partsChanged = true;
        RayMeshFor(_kinds[^1]); // RT
        return _kinds.Count - 1;
    }

    /// <summary>v0.1.3 (perf, playtest 13): a second kind with the same model and buffers, all of it drawn as moving: for copies that turn or travel every frame (spotlight
    /// heads, crates in their carriers' hands), so they never make the kept shadows of everything else be drawn again.</summary>
    public int AddMovingTwin(int kind)
    {
        var k = _kinds[kind]; _kinds.Add(new Kind { Model = k.Model, Levels = k.Levels, FirstPart = k.FirstPart, Centre = k.Centre, Radius = k.Radius, Moves = true, AllMoving = true }); RayMeshFor(_kinds[^1]); /* RT */ return _kinds.Count - 1;
    }

    /// <summary>Replaces what is drawn of a kind. <paramref name="stillChanged"/>: a place came, went, or changed its still shape, so kept shadows are wrong.</summary>
    public void Set(int kind, ReadOnlySpan<PlaceInstance> items, bool stillChanged)
    {
        var k = _kinds[kind]; if (k.Items.Length < items.Length) { var n = (int)BitOperations.RoundUpToPowerOf2((uint)items.Length); k.Items = new PlaceInstance[n]; k.Points = new Vector3[n]; k.Lod = new byte[n]; }
        items.CopyTo(k.Items); k.Count = items.Length; k.Reach = 1; if (stillChanged) ShadowVersion++;
        for (var i = 0; i < k.Count; i++)
        {
            ref var t = ref k.Items[i]; t.Move.W = k.FirstPart; t.Tint.W = k.Model.Max.Y; var (s, c) = MathF.SinCos(t.Place.W);
            var m = k.Centre * t.Light.Z; k.Points[i] = new Vector3(t.Place.X + m.X * c + m.Z * s, t.Place.Y + m.Y, t.Place.Z - m.X * s + m.Z * c); k.Reach = MathF.Max(k.Reach, t.Light.Z);
        }
    }

    public void Prepare(in FrameInfo frame)
    {
        _info = frame; _cursor = 0; LastTriangles = 0; LastDrawn = 0; var total = 0; _anyMoving = false; foreach (var k in _kinds) { total += k.Count; _anyMoving |= k.Moves && k.Count > 0; }
        Moving.ShadowVersion++; if (_instances.Ensure(Math.Max(1, total * (ShadowPass.CascadeCount * 2 + 1)) * (long)sizeof(PlaceInstance)) || _capacity == 0) _capacity = (int)(_instances.Capacity / sizeof(PlaceInstance));
        var bytes = 2 * sizeof(Matrix4x4) + Math.Max(1, _parts.Count) * (long)sizeof(GpuPart);
        if (_partBuffer.Ensure(bytes)) { _set.WriteBuffer(0, 2, VkDescriptorType.StorageBuffer, _partBuffer.Buffer, new ByteSize64((ulong)_partBuffer.Capacity)); _partsChanged = true; }
        if (_partsChanged) { CollectionsMarshal.AsSpan(_parts).CopyTo(new Span<GpuPart>(_partBuffer.Data + 2 * sizeof(Matrix4x4), _parts.Count)); _partsChanged = false; }
        *(Matrix4x4*)_partBuffer.Data = frame.PrevViewProj; ((Matrix4x4*)_partBuffer.Data)[1] = frame.ViewProjNoJitter; _partBuffer.Flush(bytes);

        // The camera's list: prepass, velocity and colour draw the same runs.
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(frame.ViewProj, planes); frame.ClampFar(planes); var perRadian = frame.PixelsPerRadian; var data = (PlaceInstance*)_instances.Data;
        foreach (var k in _kinds)
        {
            for (var i = 0; i < k.Count; i++)
            {
                if (!MeshPass.SphereVisible(planes, k.Points[i], k.Radius * k.Reach)) { k.Lod[i] = 255; continue; }
                var px = k.Radius / MathF.Max(1f, Vector3.Distance(frame.CameraPosition, k.Points[i])) * perRadian; k.Lod[i] = (byte)(px >= NearPixels ? 0 : px >= NearPixels / 4 ? 1 : 2);
            }
            for (byte l = 0; l < 3; l++)
            {
                k.First[l] = _cursor; for (var i = 0; i < k.Count; i++) if (k.Lod[i] == l) data[_cursor++] = k.Items[i];
                k.Number[l] = _cursor - k.First[l]; LastDrawn += k.Number[l];
            }
        }
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        _instances.Flush((long)_cursor * sizeof(PlaceInstance)); if (LastDrawn == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _colour); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 0, [_frame.Set, _set[0]], []);
        commands.PushConstants(_colourLayout, Stages, ByteSize.Zero, new Push { ViewProj = frame.ViewProj, Misc = new Vector4(frame.Time, 0, 0, 1) }); // w 1: the camera's pass, cut away (cutaway W3)
        foreach (var k in _kinds) for (var l = 0; l < 3; l++) LastTriangles += Run(commands, k, l, k.First[l], k.Number[l], 0, k.Levels[l].Count);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind) { if (kind == DepthPassKind.Shadow) Shadows(commands, viewProj, false); else Camera(commands, _info, _prepass, false); }

    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;

    private void Camera(CommandBuffer commands, in FrameInfo frame, VkPipeline pipeline, bool moving)
    {
        if (LastDrawn == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _depthLayout, 0, [_set[0]], []);
        commands.PushConstants(_depthLayout, Stages, ByteSize.Zero, new Push { ViewProj = frame.ViewProj, Misc = new Vector4(frame.Time, moving ? frame.ScreenWidth : 0, frame.ScreenHeight, 1) }); // w 1: cut away (cutaway W3)
        foreach (var k in _kinds) for (var l = 0; l < 3; l++) { var level = k.Levels[l]; var still = k.StillOf(level); if (moving) Run(commands, k, l, k.First[l], k.Number[l], still, level.Count - still); else Run(commands, k, l, k.First[l], k.Number[l], 0, still); }
    }

    private void Shadows(CommandBuffer commands, Matrix4x4 viewProj, bool moving)
    {
        // The width of the cascade picks the level: coarse texels can't show more.
        var width = 2f / MathF.Max(new Vector3(viewProj.M11, viewProj.M21, viewProj.M31).Length(), 1e-6f); var l = width < 45f ? 0 : width < 260f ? 1 : 2; Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(viewProj, planes); var data = (PlaceInstance*)_instances.Data; var bound = false;
        foreach (var k in _kinds)
        {
            var level = k.Levels[l]; var still = k.StillOf(level); var (from, count) = moving ? (still, level.Count - still) : (0, still); if (count == 0 || k.Count == 0 || k.Radius * 2 < width / 1200f) continue;
            var first = _cursor; for (var i = 0; i < k.Count && _cursor < _capacity; i++) if (MeshPass.SphereVisible(planes, k.Points[i], k.Radius * k.Reach)) data[_cursor++] = k.Items[i];
            if (_cursor == first) continue;
            if (!bound)
            {
                commands.BindPipeline(VkPipelineBindPoint.Graphics, _shadow); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _depthLayout, 0, [_set[0]], []); commands.PushConstants(_depthLayout, Stages, ByteSize.Zero, new Push { ViewProj = viewProj }); bound = true;
            }
            Run(commands, k, l, first, _cursor - first, from, count);
        }
    }

    private long Run(CommandBuffer commands, Kind k, int l, int first, int number, int from, int count)
    {
        if (number == 0 || count == 0) return 0; var level = k.Levels[l];
        commands.BindVertexBuffers(0, [level.Vertices.Buffer, _instances.Buffer], [new ByteSize64(0), new ByteSize64((ulong)first * (ulong)sizeof(PlaceInstance))]); commands.BindIndexBuffer(level.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        commands.DrawIndexed(count, number, from, 0, 0); return (long)count / 3 * number;
    }

    public void Dispose()
    {
        foreach (var l in _kinds.SelectMany(k => k.Levels).Distinct()) { l.Vertices.Dispose(); l.Indices.Dispose(); } // a moving twin shares its kind's buffers
        foreach (var k in _kinds) k.Rays?.Dispose(); // RT
        _kinds.Clear(); foreach (var p in new[] { _velocity, _prepass, _shadow, _colour }) if (!p.IsNull()) _gpu.Device.DestroyPipeline(p, null);
        _gpu.Device.DestroyPipelineLayout(_depthLayout, null); _gpu.Device.DestroyPipelineLayout(_colourLayout, null); _set.Dispose(); _instances.Dispose(); _partBuffer.Dispose(); Textures.Dispose();
    }
}

/// <summary>Smoke from stacks, drawn as sunlit puffs that follow from the time alone (no memory, any number of stacks). A plain stand-in beside
/// the ray-marched smoke of the effects track: switch it off with <see cref="On"/> if that takes the stacks over.</summary>
public sealed unsafe class PlaceSmokePass : IOpaquePass, IDisposable
{
    public const int Puffs = 56;
    [StructLayout(LayoutKind.Sequential)] public struct Stack { public Vector4 At, How; }
    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly DescriptorSets _set; private readonly VkPipelineLayout _layout; private readonly VkPipeline _pipeline; private readonly UploadBuffer _buffer; private Stack[] _stacks = new Stack[64]; private float[] _far = new float[64];
    public int Count { get; private set; }
    public bool On { get; set; } = true;

    public PlaceSmokePass(GpuContext gpu, FrameLighting frame)
    {
        _gpu = gpu; _frame = frame; _buffer = new UploadBuffer(gpu, VkBufferUsageFlags.StorageBufferBit); _set = new DescriptorSets(gpu, [new Binding(VkDescriptorType.StorageBuffer, 1, VkShaderStageFlags.VertexBit)]);
        _layout = gpu.Device.CreatePipelineLayout([frame.Layout, _set.Layout], [], null); _pipeline = Pipelines.CreateGraphics(gpu, _layout, "place_smoke.vert", "place_smoke.frag", null, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Particles);
    }

    public void Clear() => Count = 0;
    public void Add(Vector3 at, float radius, float strength, float seed, float soot)
    {
        if (Count == _stacks.Length) { Array.Resize(ref _stacks, Count * 2); Array.Resize(ref _far, Count * 2); }
        _stacks[Count++] = new Stack { At = new Vector4(at, radius), How = new Vector4(strength, seed, soot, 0) };
    }

    public void Prepare(in FrameInfo frame)
    {
        var eye = frame.CameraPosition; for (var i = 0; i < Count; i++) _far[i] = -Vector3.DistanceSquared(eye, new Vector3(_stacks[i].At.X, _stacks[i].At.Y, _stacks[i].At.Z));
        Array.Sort(_far, _stacks, 0, Count); var bytes = 16 + Math.Max(1, Count) * (long)sizeof(Stack);
        if (_buffer.Ensure(bytes)) _set.WriteBuffer(0, 0, VkDescriptorType.StorageBuffer, _buffer.Buffer, new ByteSize64((ulong)_buffer.Capacity));
        *(Vector4*)_buffer.Data = new Vector4(WindNow.High, Puffs); _stacks.AsSpan(0, Count).CopyTo(new Span<Stack>(_buffer.Data + 16, Count)); _buffer.Flush(bytes); // v0.1.7 (item 6): the one wind, up where chimneys' smoke rises
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (!On || Count == 0) return;
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set, _set[0]], []); commands.Draw(6, Count * Puffs, 0, 0);
    }

    public void Dispose() { _gpu.Device.DestroyPipeline(_pipeline, null); _gpu.Device.DestroyPipelineLayout(_layout, null); _set.Dispose(); _buffer.Dispose(); }
}
