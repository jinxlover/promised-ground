using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Gore;
using Dirtside.Render;
using Dirtside.Render.Rt;

namespace Dirtside.Flight;

/// <summary>v0.3.10 (v0310-picture): the aircraft's push constants (shaders/air_common.glsl AirPush).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct AirPush { public Matrix4x4 ViewProj; public Vector4 Material, Tint, More; }

/// <summary>
/// v0.3.10 (v0310-picture, issue 89): draws our aircraft, piece by piece: the prepass with velocity, the colour pass in the army's paint, the sun's cascades, and the rays' scene. One instanced draw for each
/// model, level and part, however many fly. <see cref="Open"/> begins one aircraft (its pieces share one level, picked by its size on the screen, one fade and one test against the view), <see cref="Add"/> puts in
/// its pieces. Marked still as well as moving for the rays: far from where the camera looks the sun asks only for still things, and an aircraft's shadow must be there before it is. Nothing is made per frame.
/// </summary>
internal sealed unsafe class AirPass : IMovingPass, IOpaquePass, IRayCaster, IDisposable
{
    /// <summary>64 aircraft, 256 wrecks (as the rules keep them) with the two pieces that flew off each, and the loads that lie about in the hangars near the eye.</summary>
    public const int MostPieces = 5376, MostCraft = 1280;
    private const int Levels = 3, Row = 8;

    [StructLayout(LayoutKind.Sequential)] private struct Gpu { public Vector4 Place; public Quaternion Turn; public Vector4 Before; public Quaternion TurnBefore; }
    private struct One { public Vector3 At, Was; public Quaternion Turn, TurnWas; public float Stretch; public short Mesh, Craft; public byte Least, Most; }
    private struct Craft { public Vector3 Centre; public float Radius, Fade; public bool Fades, Seen, Hides; public int Level; }
    private readonly record struct Piece(int FirstIndex, int IndexCount, int VertexOffset, int Set, AirPush Push);
    private sealed class Level(GpuBuffer vertices, GpuBuffer indices, Piece[] pieces) { public readonly GpuBuffer Vertices = vertices, Indices = indices; public readonly Piece[] Pieces = pieces; }
    private sealed class Mesh { public required string Name; public required Level[] Levels; public float Nose, Radius, Tall; public bool Painted; public Vector3 Tone; public BlasSource? Source; public Blas? Rays; }

    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly MeshPass _meshes; private readonly string _folder;
    private readonly List<Mesh> _models = []; private readonly List<string> _maskFiles = []; private readonly List<(Vector3 Bare, Vector3 Rim)> _under = [];
    private PaintMasks? _masks; private DescriptorSets? _paintSet; private UploadBuffer? _paint; private int _worn = -1;
    private VkPipelineLayout _layout; private VkPipeline _colour, _velocity, _shadow; private readonly LiveBuffer<Gpu> _list;
    private readonly One[] _ones = new One[MostPieces]; private readonly Craft[] _craft = new Craft[MostCraft]; private int _n, _crafts; private bool _hadAny, _raysDue;
    private int[] _first = [], _seen = [], _count = [], _next = []; private long _version; private int _cast;

    public AirPass(GpuContext gpu, FrameLighting frame, MeshPass meshes, string folder) { _gpu = gpu; _frame = frame; _meshes = meshes; _folder = folder; _list = new LiveBuffer<Gpu>(gpu, MostPieces, VkBufferUsageFlags.VertexBufferBit); }

    private readonly Dictionary<string, Model> _read = [];
    /// <summary>v0.3.11 (load): reads these models side by side and sends the pictures they wear to the card, in the order <see cref="Load"/> will ask for them. One that can't be read is left to it.</summary>
    public void Ahead(IReadOnlyList<string> names)
    {
        var read = new Model?[names.Count]; Parallel.For(0, read.Length, i => { try { read[i] = GlbLoader.Load(Path.Combine(_folder, names[i] + ".glb")); } catch (AssetException) { } });
        for (var i = 0; i < read.Length; i++) if (read[i] is { } m) _read[names[i]] = m;
        _meshes.LoadSets(read.OfType<Model>().SelectMany(m => m.Lods.Take(Levels).SelectMany(l => l.Parts.Where(p => p.Vertices.Length > 0 && p.Indices.Length >= 3).Select(p => (m, p.Material)))));
    }

    /// <summary>The number of a model file, loaded once. Only before <see cref="Ready"/>.</summary>
    public int Load(string name)
    {
        for (var i = 0; i < _models.Count; i++) if (_models[i].Name == name) return i;
        if (!_read.Remove(name, out var model)) model = GlbLoader.Load(Path.Combine(_folder, name + ".glb")); var layer = -1; var levels = new Level[Math.Min(Levels, model.Lods.Count)];
        foreach (var m in model.Materials) if (MeshPass.OwnSetName(m.Name) is { } set && Path.Combine(MeshPass.OwnSetFolder(model, set), "paint.png") is var file && File.Exists(file)) { layer = LayerOf(file); break; }
        for (var l = 0; l < levels.Length; l++) levels[l] = Upload(model, model.Lods[l], layer);
        var mesh = new Mesh { Name = name, Levels = levels, Nose = MathF.Max(0, model.BoundsMax.Z), Radius = model.Radius, Tall = (model.BoundsMax.Y - model.BoundsMin.Y) / 2, Painted = layer >= 0 };
        if (_gpu.HasRays && MeshPass.RayMesh(model) is { } rays) { mesh.Source = new BlasSource(rays.Positions, rays.Indices); mesh.Tone = rays.Colour; _raysDue = true; }
        _models.Add(mesh); return _models.Count - 1;
    }

    /// <summary>The paint of the hull a piece wears: its mask, and what its hull's .body.json says is under the paint (every piece wears its hull's, docs/reports/v0310-art-air.md 1).</summary>
    private int LayerOf(string mask)
    {
        var full = Path.GetFullPath(mask); var at = _maskFiles.IndexOf(full); if (at >= 0) return at;
        var hull = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(full)!)!); var body = Path.Combine(_folder, hull + ".body.json"); Vector3 bare = new(0.2f, 0.2f, 0.21f), rim = new(0.42f, 0.40f, 0.38f);
        if (File.Exists(body))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(body)); if (doc.RootElement.TryGetProperty("paint"u8, out var paint))
            {
                Vector3 V(string key, Vector3 or) => paint.TryGetProperty(key, out var e) ? new Vector3(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()) : or; bare = V("bare", bare); rim = V("rim", rim);
            }
        }
        _maskFiles.Add(full); _under.Add((bare, rim)); return _maskFiles.Count - 1;
    }

    private Level Upload(Model model, ModelLod lod, int layer)
    {
        var vertices = new List<MeshVertex>(); var indices = new List<uint>(); var pieces = new List<Piece>();
        foreach (var part in lod.Parts)
        {
            if (part.Vertices.Length == 0 || part.Indices.Length < 3) continue; var (set, push, _) = _meshes.Resolve(model, part.Material);
            pieces.Add(new Piece(indices.Count, part.Indices.Length, vertices.Count, set, new AirPush { Material = push.Material, Tint = push.Tint, More = new Vector4(layer, 0, 0, 0) })); vertices.AddRange(part.Vertices); indices.AddRange(part.Indices);
        }
        return new Level(GpuBuffer.CreateStatic<MeshVertex>(_gpu, CollectionsMarshal.AsSpan(vertices), VkBufferUsageFlags.VertexBufferBit), GpuBuffer.CreateStatic<uint>(_gpu, CollectionsMarshal.AsSpan(indices), VkBufferUsageFlags.IndexBufferBit), [.. pieces]);
    }

    /// <summary>Every model is loaded: the paint and the pipelines are made.</summary>
    public void Ready()
    {
        var all = _models.Count * Levels; _first = new int[all]; _seen = new int[all]; _count = new int[all]; _next = new int[all];
        _masks = new PaintMasks(_gpu, _maskFiles); _paintSet = new DescriptorSets(_gpu, [new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit), new Binding(VkDescriptorType.StorageBuffer, 1, VkShaderStageFlags.FragmentBit)]);
        var bytes = (long)Math.Max(1, _maskFiles.Count) * Row * sizeof(Vector4); _paint = new UploadBuffer(_gpu, VkBufferUsageFlags.StorageBufferBit); _paint.Ensure(bytes);
        _paintSet.WriteSampled(0, 0, _masks.View, _masks.Sampler, Texture.Layout); _paintSet.WriteBuffer(0, 1, VkDescriptorType.StorageBuffer, _paint.Buffer, new ByteSize64((ulong)bytes));
        var push = new VkPushConstantRange { StageFlags = Stages, Offset = ByteSize.Zero, Size = ByteSize.Of<AirPush>() }; _layout = _gpu.Device.CreatePipelineLayout([_frame.Layout, _meshes.MaterialSets.Layout, _paintSet.Layout], [push], null);
        var input = new VertexInput(2, 9).AddBinding(0, ByteSize.Of<MeshVertex>(), VkVertexInputRate.Vertex).AddBinding(1, ByteSize.Of<Gpu>(), VkVertexInputRate.Instance)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Position))).AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Normal)))
            .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Tangent))).AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Uv)))
            .AddAttribute(4, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Color)));
        for (var k = 0; k < 4; k++) input = input.AddAttribute(5 + k, 1, VkFormat.R32G32B32A32SFloat, (ByteSize)(k * 16));
        // Both sides are drawn: torn plate, blades and open doors show their backs.
        _colour = Pipelines.CreateGraphics(_gpu, _layout, "air.vert", "air.frag", input, SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.TestOnly);
        _velocity = Pipelines.CreateGraphics(_gpu, _layout, "air.vert", "air_velocity.frag", input, SceneTargets.VelocityFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.Default);
        _shadow = Pipelines.CreateGraphics(_gpu, _layout, "air.vert", "round_none.frag", input, VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
    }

    /// <summary>How far a load's nose is ahead of its middle (m).</summary>
    public float Nose(int mesh) => _models[mesh].Nose;
    /// <summary>A sphere round a model's origin holding all of it (m).</summary>
    public float RadiusOf(int mesh) => _models[mesh].Radius;
    /// <summary>Half of how tall a model is (m).</summary>
    public float HalfTall(int mesh) => _models[mesh].Tall;
    /// <summary>Aircraft and pieces put in this frame; what found no room since the start.</summary>
    public int Crafts => _crafts; public int Pieces => _n; public int Lost { get; private set; }
    public void Begin() { _n = 0; _crafts = 0; }

    /// <summary>One aircraft (or wreck) this frame: a sphere round it. The pieces added next are its. False: no room.</summary>
    /// <param name="fades">It flies: it fades when it is about to pass through the commander's eye. Its shadow stays.</param>
    /// <param name="hides">v0310-hand: the player looks along its gun: it isn't drawn, its shadow is.</param>
    public bool Open(Vector3 centre, float radius, bool fades, bool hides = false) { if (_crafts >= MostCraft) { Lost++; return false; } _craft[_crafts++] = new Craft { Centre = centre, Radius = radius, Fades = fades, Hides = hides }; return true; }

    /// <param name="least">Drawn from this level (0 near, 1 middle, 2 far) to <paramref name="most"/>.</param>
    /// <param name="stretch">Its length along its own Y: 1 as made.</param>
    public void Add(int mesh, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas, int least = 0, int most = 2, float stretch = 1)
    {
        if (mesh < 0) return; if (_n >= MostPieces) { Lost++; return; } _ones[_n++] = new One { Mesh = (short)mesh, Craft = (short)(_crafts - 1), At = at, Turn = turn, Was = was, TurnWas = turnWas, Least = (byte)least, Most = (byte)most, Stretch = stretch };
    }

    /// <summary>Set each frame from planet.json look.craft: an aircraft bigger than this many pixels (its radius) is drawn at its near level, its middle level; and it fades when the eye is this near its side (m).</summary>
    public float NearPixels { get; set; } = 48; public float MiddlePixels { get; set; } = 14; public float FadeNear { get; set; } = 12;

    /// <summary>Whether a thing with this sphere is drawn at its near level from where the camera was last frame, and not fading before the eye: then its crew are seen.</summary>
    public bool Near(Vector3 centre, float radius, bool fades) { var off = Vector3.Distance(_eye, centre); return _perRadian > 0 && radius / MathF.Max(0.1f, off) * _perRadian >= NearPixels * 0.97f /* a little before the panes go */ && !Fading(centre, radius, fades); }
    /// <summary>It is about to pass through the commander's eye, and is drawn thinned out or not at all.</summary>
    public bool Fading(Vector3 centre, float radius, bool fades) => fades && _above && FadeNear > 0 && Vector3.Distance(_eye, centre) - radius < FadeNear;
    private Vector3 _eye; private float _perRadian; private bool _above;

    public bool HasContent => _n > 0;
    public long ShadowVersion => _version;

    /// <summary>Each aircraft's level, its fade and whether it is in view; then the card's list: by model and level, those in view first (the cascades draw all of them). The kept shadows are drawn again only
    /// when something that casts them is elsewhere, turned or at another level: a field of parked aircraft keeps them.</summary>
    public void Prepare(in FrameInfo frame)
    {
        _eye = frame.CameraPosition; _perRadian = frame.PixelsPerRadian; _above = float.IsPositiveInfinity(frame.Far); Array.Clear(_count); Array.Clear(_seen); if (_n == 0) { if (_hadAny) { _hadAny = false; _cast = 0; _version++; } return; } _hadAny = true; if (_worn != PaintSchemes.Worn) Paint();
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(frame.ViewProj, planes); frame.ClampFar(planes); var above = float.IsPositiveInfinity(frame.Far); // only the commander's view has no far end
        for (var i = 0; i < _crafts; i++)
        {
            ref var c = ref _craft[i]; var off = Vector3.Distance(frame.CameraPosition, c.Centre); var px = c.Radius / MathF.Max(0.1f, off) * frame.PixelsPerRadian; c.Level = px >= NearPixels ? 0 : px >= MiddlePixels ? 1 : 2;
            c.Fade = c.Hides ? 0 : c.Fades && above && FadeNear > 0 ? Math.Clamp((off - c.Radius) / FadeNear, 0, 1) : 1; c.Seen = c.Fade > 0 && MeshPass.SphereVisible(planes, c.Centre, c.Radius);
        }
        var cast = new HashCode(); for (var i = 0; i < _n; i++) { ref readonly var o = ref _ones[i]; var g = GroupOf(o, out var seen); if (g < 0) continue; _count[g]++; if (seen) _seen[g]++; cast.Add(g); cast.Add(o.At); cast.Add(o.Turn); cast.Add(o.Stretch); }
        var now = cast.ToHashCode(); if (now != _cast) { _cast = now; _version++; }
        var at = 0; for (var g = 0; g < _count.Length; g++) { _first[g] = at; at += _count[g]; } _first.CopyTo(_next, 0);
        for (var pass = 0; pass < 2; pass++) for (var i = 0; i < _n; i++)
        {
            ref readonly var o = ref _ones[i]; var g = GroupOf(o, out var seen); if (g < 0 || seen != (pass == 0)) continue;
            _list.Data[_next[g]++] = new Gpu { Place = new Vector4(o.At, _craft[o.Craft].Fade), Turn = o.Turn, Before = new Vector4(o.Was, o.Stretch), TurnBefore = o.TurnWas };
        }
        _list.Flush(0, at);
    }

    private int GroupOf(in One o, out bool seen) { ref readonly var c = ref _craft[o.Craft]; seen = c.Seen; return c.Level < o.Least || c.Level > o.Most ? -1 : o.Mesh * Levels + Math.Min(c.Level, _models[o.Mesh].Levels.Length - 1); }

    /// <summary>The army's colours as they are now (the player may change them while he plays), and what is under them, for each hull.</summary>
    private void Paint()
    {
        _worn = PaintSchemes.Worn; if (_maskFiles.Count == 0) return; var rows = (Vector4*)_paint!.Data; var scheme = PaintSchemes.Table.AsSpan(_worn * Row, Row);
        for (var m = 0; m < _under.Count; m++) { for (var k = 0; k < 5; k++) rows[m * Row + k] = scheme[k]; rows[m * Row + 5] = new Vector4(_under[m].Bare, 0); rows[m * Row + 6] = new Vector4(_under[m].Rim, 0); rows[m * Row + 7] = default; }
        _paint.Flush((long)_under.Count * Row * sizeof(Vector4));
    }

    public void AddRays(RayScene scene, in FrameInfo frame)
    {
        if (_raysDue)
        {
            _raysDue = false; var due = _models.Where(m => m.Source is not null).ToList(); var sources = new BlasSource[due.Count]; for (var i = 0; i < sources.Length; i++) sources[i] = due[i].Source!.Value;
            var made = Blas.BuildMany(_gpu, sources); for (var i = 0; i < made.Length; i++) { due[i].Rays = made[i]; due[i].Source = null; }
        }
        if (_n == 0) return; var plates = PaintSchemes.Table[PaintSchemes.Worn * Row]; var paint = new Vector3(plates.X, plates.Y, plates.Z);
        for (var i = 0; i < _n; i++)
        {
            ref readonly var o = ref _ones[i]; if (o.Most < 2 || o.Least > 0) continue; var m = _models[o.Mesh]; if (m.Rays is not { } rays || !scene.InRange(o.At, m.Radius)) continue; // what is drawn from afar is what casts
            var world = Matrix4x4.CreateFromQuaternion(o.Turn); world.Translation = o.At; scene.Add(rays, world, RayScene.Static | RayScene.Rigid, m.Painted ? paint : m.Tone);
        }
    }

    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;

    private void Record(CommandBuffer c, VkPipeline pipeline, Matrix4x4 viewProj, int[] count, bool colour)
    {
        c.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []); if (colour) c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 2, [_paintSet![0]], []);
        for (var g = 0; g < count.Length; g++)
        {
            if (count[g] == 0) continue; var level = _models[g / Levels].Levels[g % Levels];
            c.BindVertexBuffers(0, [level.Vertices.Buffer, _list.Buffer], [new ByteSize64(0), new ByteSize64((ulong)_first[g] * (ulong)sizeof(Gpu))]); c.BindIndexBuffer(level.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
            foreach (var p in level.Pieces)
            {
                if (colour) c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 1, [_meshes.MaterialSets[p.Set]], []);
                c.PushConstants(_layout, Stages, ByteSize.Zero, p.Push with { ViewProj = viewProj }); c.DrawIndexed(p.IndexCount, count[g], p.FirstIndex, p.VertexOffset, 0);
            }
        }
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind) { if (kind == DepthPassKind.Shadow && _n > 0) Record(commands, _shadow, viewProj, _count, false); }
    public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame) { if (_n > 0) Record(commands, _velocity, frame.ViewProj, _seen, false); }
    public void Draw(CommandBuffer commands, in FrameInfo frame) { if (_n > 0) Record(commands, _colour, frame.ViewProj, _seen, true); }

    public void Dispose()
    {
        var d = _gpu.Device; foreach (var p in new[] { _colour, _velocity, _shadow }) if (!p.IsNull()) d.DestroyPipeline(p, null); if (!_layout.IsNull()) d.DestroyPipelineLayout(_layout, null);
        foreach (var m in _models) { foreach (var l in m.Levels) { l.Vertices.Dispose(); l.Indices.Dispose(); } m.Rays?.Dispose(); }
        _models.Clear(); _paintSet?.Dispose(); _masks?.Dispose(); _paint?.Dispose(); _list.Dispose();
    }
}
