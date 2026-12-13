using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>
/// Instanced meshes (trees, bushes, props, trench dressing): an opaque pass on <see cref="FrameRenderer.Opaque"/>
/// and a shadow / prepass caster on <see cref="FrameRenderer.Casters"/>, alpha-tested twig cards included.
/// Models come from <see cref="GlbLoader"/>; their material names pick texture sets from
/// <see cref="MaterialLibrary"/>. Each frame every instance picks LOD0 or LOD1 by its size on screen, and each
/// pass draws only the instances inside its own frustum.
/// </summary>
public sealed unsafe class MeshPass : IDepthCaster, IOpaquePass, Rt.IRayCaster, IDisposable
{
    /// <summary>Material names the Blender scripts may use (tools/blender/common.py MATERIALS, checked by tests).</summary>
    public static readonly string[] MaterialLibrary = ["bark", "twig_card", "planks", "burlap", "metal", "snow", "earth", "paint", "cloth", "skin", "leather"];
    /// <summary>Which materials get the settling-snow layer in mesh.frag.</summary>
    public static readonly HashSet<string> SnowLayer = ["bark", "planks", "burlap", "metal", "earth", "paint", "cloth", "leather"];

    /// <summary>The library entry of a model material: a name may carry a variant after a dot ("cloth.jacket",
    /// "cloth.vest"), which shares the textures and keeps its own tint.</summary>
    public static string LibraryName(string material)
    {
        var dot = material.IndexOf('.');
        return dot < 0 ? material : material[..dot];
    }
    private static readonly Dictionary<string, string> Folders = new()
    {
        ["planks"] = "weathered_brown_planks",
        ["snow"] = "snow_02",
        ["earth"] = "brown_mud_leaves_01",
    };
    public static readonly string[] Maps = ["Diffuse", "nor_gl", "arm"];

    /// <summary>The texture folder (under assets/textures) of a library material.</summary>
    public static string FolderFor(string material) => Folders.GetValueOrDefault(material, material);

    /// <summary>Material names starting with this use the model's own texture set (docs/asset-conventions.md):
    /// <c>own.&lt;set&gt;</c> reads <c>textures/models/&lt;model&gt;/&lt;set&gt;/{Diffuse,nor_gl,arm}.png</c> on the model's
    /// unique UV unwrap.</summary>
    public const string OwnPrefix = "own.";
    /// <summary>Own sets one MeshPass can hold (descriptor sets are made up front, after the library's).</summary>
    public const int MaxOwnSets = 160; // v0.1.2 (humans W5): the officer's body and the lasers held in first person (92 sets shipped at the humans review; room for the other tracks)

    /// <summary>v0.3.10: the share of the card's memory the own sets may take at full size. What is loaded past it is loaded at <see cref="SmallSide"/> instead, a quarter of the memory: the crowd's sets come first, so men and
    /// bugs keep theirs longest. All of v0.3.10's (4.1 GB) are full on a card of 11 GB or more; before, a card of 8 GB or less had to hold them all the same.</summary>
    private const double OwnShare = 0.4;
    private const int SmallSide = 1024;
    /// <summary>The bytes of a set of three maps of 2048 x 2048 with their smaller levels.</summary>
    private const long FullSet = 3L * 2048 * 2048 * 4 * 4 / 3;
    private int _smaller;

    public static bool IsOwn(string material) => material.StartsWith(OwnPrefix, StringComparison.Ordinal);

    /// <summary>The set name of an own material ("own.body" -> "body"), or null when the name is not a valid own name
    /// (set: lower case letters, digits and '_', as tools/blender/check_assets.py requires).</summary>
    public static string? OwnSetName(string material)
    {
        if (!IsOwn(material))
            return null;
        var set = material[OwnPrefix.Length..]; var at = set.IndexOf('@'); // v0.1.2 (humans W5): "own.<set>@<model>" wears another model's set (a man's first-person arms hold the laser's own textures)
        return set.Length > 0 && set.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' or '@') && set.Count(c => c == '@') <= 1 && at != 0 && at != set.Length - 1 ? set : null;
    }

    /// <summary>The torn-off pieces of a body (<c>&lt;kind&gt;.gore</c>) wear the body's own textures.</summary>
    /// <summary>The body a model's textures belong to: "x.gore", and (Build 5, fp W1) a man's first-person models "x.fp" and "x.legs", wear x's.</summary>
    private static string BodyName(string name) => name.EndsWith(".gore", StringComparison.Ordinal) ? name[..^5] : Dirtside.Crowd.CrowdKind.ViewOf(name);

    /// <summary>
    /// The folder of a model's own texture set: <c>&lt;root&gt;/textures/models/&lt;model&gt;/&lt;set&gt;</c>, where the root
    /// is the folder above the .glb's folder when that holds the set (assets/models/x.glb -> assets/textures/models/x;
    /// test fixtures keep the same layout), else the game's assets folder.
    /// </summary>
    public static string OwnSetFolder(Model model, string set)
    {
        if (set.IndexOf('@') is var at and > 0) { var other = set[(at + 1)..]; set = set[..at]; model = new Model { Path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(model.Path)) ?? "", other + ".glb"), Materials = model.Materials, Lods = model.Lods }; } // v0.1.2 (humans W5): another model's set
        if (!model.Path.StartsWith("generated:", StringComparison.Ordinal))
        {
            var modelsDir = Path.GetDirectoryName(Path.GetFullPath(model.Path));
            var root = modelsDir is null ? null : Path.GetDirectoryName(modelsDir);
            if (root is not null)
            {
                var local = Path.Combine(root, "textures", "models", BodyName(model.Name), set);
                if (Directory.Exists(local))
                    return local;
            }
        }
        return Path.Combine(AssetFolder.Find(), "textures", "models", BodyName(model.Name), set);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Push
    {
        public Matrix4x4 ViewProj;
        /// <summary>x alpha cutoff (0 opaque), y flags (1 snow layer, 2 double sided, 4 snow material), z roughness, w metallic.</summary>
        public Vector4 Material;
        public Vector4 Tint;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Instance
    {
        public Matrix4x4 Model;
        /// <summary>x variation 0..1, y snow bias, z camera fade (1 solid, 0 gone; always 1 in the shadow cascades).</summary>
        public Vector4 Params;
    }

    private sealed record GpuPart(int FirstIndex, int IndexCount, int VertexOffset, int Material, Push Push, bool DoubleSided);

    private sealed class GpuLod(GpuBuffer vertices, GpuBuffer indices, GpuPart[] parts, int triangles) : IDisposable
    {
        public GpuBuffer Vertices { get; } = vertices;
        public GpuBuffer Indices { get; } = indices;
        public GpuPart[] Parts { get; } = parts;
        public int Triangles { get; } = triangles;
        public void Dispose()
        {
            Vertices.Dispose();
            Indices.Dispose();
        }
    }

    private sealed class Entry
    {
        public required Model Model;
        public required GpuLod[] Lods;
        public Vector3 Centre;
        public float Radius;
        public Instance[] Instances = [];
        public float[] Scales = [];
        public byte[] Lod = [];
        public float[] Fade = [];
        /// <summary>v0.3.7 (F22): each instance's bounding sphere (middle in the picture, radius), kept with the instances, not worked out per pass.</summary>
        public Vector3[] Centres = []; public float[] Radii = [];
        /// <summary>v0.3.7 (F22): the camera's visible instances of each level this frame, written once in <see cref="Prepare"/>: where they start in the frame's
        /// instance buffer and how many. The prepass and the colour pass both draw these ranges.</summary>
        public int[] CamFirst = [], CamCount = [];
        public bool FadesNearCamera;
        /// <summary>v0.1.3 (perf, playtest 12): too small to show in any shadow cascade (spent cartridges): never drawn into them, so its changes keep the kept shadows.</summary>
        public bool NoShadow;
        // RT: the far level's solid triangles as a mesh rays can hit (null: none, or not built yet), and one flat colour for a bounce.
        public Blas? Rays; public BlasSource? RaySource; public Vector3 RayColour;
    }

    // RT: models whose ray mesh waits to be built (all in one go, the next time the scene is filled).
    private readonly List<Entry> _rayDue = [];

    /// <summary>RT: what rays hit of a model: its far level without the alpha-tested parts (twig cards cast nothing), and the mean of those parts' tints.
    /// Null when nothing solid is left.</summary>
    public static (float[] Positions, uint[] Indices, Vector3 Colour)? RayMesh(Model model)
    {
        var lod = model.Lods[^1]; var positions = new List<float>(); var indices = new List<uint>(); var colour = Vector3.Zero; var weight = 0f;
        foreach (var part in lod.Parts)
        {
            var material = model.Materials[part.Material]; if (material.AlphaTested || part.Vertices.Length == 0 || part.Indices.Length < 3) continue;
            var first = (uint)(positions.Count / 3); foreach (var v in part.Vertices) { positions.Add(v.Position.X); positions.Add(v.Position.Y); positions.Add(v.Position.Z); }
            foreach (var i in part.Indices) indices.Add(first + i);
            var tint = new Vector3(material.BaseColor.X, material.BaseColor.Y, material.BaseColor.Z); colour += tint * part.Indices.Length; weight += part.Indices.Length;
        }
        return indices.Count < 3 ? null : (positions.ToArray(), indices.ToArray(), colour / weight * 0.5f); // half: the textures under the tint are mid grey at best
    }

    /// <summary>RT: every instance near enough, as it stands this frame. Meshes that cast no shadow (spent cartridges) are not in the scene.</summary>
    public void AddRays(Rt.RayScene scene, in FrameInfo frame)
    {
        if (_rayDue.Count > 0)
        {
            var sources = new BlasSource[_rayDue.Count]; for (var i = 0; i < sources.Length; i++) sources[i] = _rayDue[i].RaySource!.Value;
            var made = Blas.BuildMany(_gpu, sources); for (var i = 0; i < made.Length; i++) { _rayDue[i].Rays = made[i]; _rayDue[i].RaySource = null; }
            _rayDue.Clear();
        }
        foreach (var entry in _entries.Values)
        {
            if (entry.Rays is not { } mesh || entry.NoShadow) continue;
            for (var i = 0; i < entry.Instances.Length; i++)
            {
                ref var m = ref entry.Instances[i].Model; var r = entry.Radius * entry.Scales[i];
                if (r >= 0.3f && scene.InRange(Vector3.Transform(entry.Centre, m), r)) scene.Add(mesh, m, Rt.RayScene.Static, entry.RayColour);
            }
        }
    }

    private readonly GpuContext _gpu;
    private readonly FrameLighting _frame;
    private readonly List<Texture> _textures = [];
    private readonly List<Texture> _ownTextures = [];
    /// <summary>v0.3.11 (load): every set of pictures here by the name the next battle finds it under (<see cref="CardKeep"/>).</summary>
    private readonly List<(string Name, Texture[] Set)> _held = [];
    /// <summary>Own sets loaded so far: folder (full path, lower case) -> descriptor set index.</summary>
    private readonly Dictionary<string, int> _ownSets = [];
    private int _prepared; // v0.3.8 (speed, G02): frames prepared so far (an own set loaded after the first is a freeze in play)
    private readonly DescriptorSets? _materials;
    private readonly VkPipelineLayout _layout, _depthLayout;
    private readonly VkPipeline _colour, _colourTwoSided, _shadow, _prepass, _prepassTwoSided;
    private readonly Dictionary<Model, Entry> _entries = [];
    private VkBuffer _instanceBuffer;
    private UploadBuffer? _instances; // v0.2 (frames): copied to the card at the submit
    private Instance* _instanceData;
    private int _instanceCapacity;
    private int _instanceCursor;

    /// <summary>An instance uses LOD0 while its bounding sphere is at least this many pixels in radius.</summary>
    public float LodPixels { get; set; } = 250f;
    /// <summary>Shadow cascades wider than this (metres) draw every mesh at its far level.</summary>
    public float ShadowDetailWidth
    {
        get => _shadowDetailWidth;
        set
        {
            if (value != _shadowDetailWidth)
                ShadowVersion++; // which cascades take the far levels changes what they draw
            _shadowDetailWidth = value;
        }
    }
    private float _shadowDetailWidth = 12f;
    /// <summary>Triangles drawn by the last colour pass.</summary>
    public long LastTriangles { get; private set; }
    public int InstanceCount => _entries.Values.Sum(e => e.Instances.Length);

    /// <summary>Changes when models or instances change, or when <see cref="Prepare"/> picks a different level of
    /// detail for any instance (detailed cascades use them). See <see cref="IDepthCaster.ShadowVersion"/>.</summary>
    public long ShadowVersion { get; private set; }
    private byte[] _lastLods = []; private int _lastLodsCount = -1;

    public MeshPass(GpuContext gpu, FrameLighting frame)
    {
        _gpu = gpu;
        _frame = frame;
        var device = gpu.Device;
        try
        {
            var root = Path.Combine(AssetFolder.Find(), "textures");
            // v0.3.8 (speed, G02): every library map decoded side by side on the processor's threads, then each material's three sent in one submit (load time).
            // v0.3.11 (load): and not at all when the last battle left them on the card (CardKeep).
            bool[] colour = [.. Maps.Select(map => map == "Diffuse")]; var kept = MaterialLibrary.Select(material => gpu.Kept.Take("library|" + material)).ToArray();
            try
            {
                using var ahead = new PicturesAhead(MaterialLibrary.Where((_, m) => kept[m] is null).SelectMany(material => Maps.Select(map => FindMap(root, FolderFor(material), map))));
                using var room = new Dirtside.Places.MappedBuffer(gpu, VkBufferUsageFlags.TransferSrcBit);
                for (var m = 0; m < MaterialLibrary.Length; m++)
                {
                    var set = kept[m]; kept[m] = null;
                    if (set is null) { DecodedImage[] three = [ahead.Next(), ahead.Next(), ahead.Next()]; set = TextureLoad.UploadMany(gpu, three, colour, room); foreach (var d in three) PixelRoom.Give(d.Rgba); }
                    _textures.AddRange(set); _held.Add(("library|" + MaterialLibrary[m], set));
                }
            }
            finally { foreach (var left in kept) if (left is not null) foreach (var t in left) t.Dispose(); } // only after a failure: nobody has them
            var snow = Array.IndexOf(MaterialLibrary, "snow") * Maps.Length;
            var earth = Array.IndexOf(MaterialLibrary, "earth") * Maps.Length;

            var image = new Binding(VkDescriptorType.CombinedImageSampler, 1, VkShaderStageFlags.FragmentBit);
            // The library's sets first, then room for the own sets of models drawn later (written as they arrive).
            _materials = new DescriptorSets(gpu, [image, image, image, image, image, image, image], MaterialLibrary.Length + MaxOwnSets);
            for (var m = 0; m < MaterialLibrary.Length; m++)
            {
                int[] sources = [m * 3, m * 3 + 1, m * 3 + 2, snow, snow + 1, snow + 2, earth];
                for (var b = 0; b < sources.Length; b++)
                    _materials.WriteSampled(m, b, _textures[sources[b]].View, _textures[sources[b]].Sampler, Texture.Layout);
            }

            var push = new VkPushConstantRange
            {
                StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
                Offset = (ByteSize)0,
                Size = ByteSize.Of<Push>(),
            };
            _layout = device.CreatePipelineLayout([frame.Layout, _materials.Layout], [push], null);
            _depthLayout = device.CreatePipelineLayout([_materials.Layout], [push], null);

            var input = VertexLayout(depthOnly: false);
            var depthInput = VertexLayout(depthOnly: true);
            _colour = Pipelines.CreateGraphics(gpu, _layout, "mesh.vert", "mesh.frag", input,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.BackBit, GraphicsOptions.TestOnly);
            _colourTwoSided = Pipelines.CreateGraphics(gpu, _layout, "mesh.vert", "mesh.frag", input,
                SceneTargets.ColorFormat, SceneTargets.DepthFormat, VkCullModeFlags.None, GraphicsOptions.TestOnly);
            _shadow = Pipelines.CreateGraphics(gpu, _depthLayout, "mesh_depth.vert", "mesh_depth.frag", depthInput,
                VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
            _prepass = Pipelines.CreateGraphics(gpu, _depthLayout, "mesh_depth.vert", "mesh_depth.frag", depthInput,
                VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.BackBit);
            _prepassTwoSided = Pipelines.CreateGraphics(gpu, _depthLayout, "mesh_depth.vert", "mesh_depth.frag", depthInput,
                VkFormat.Undefined, SceneTargets.DepthFormat, VkCullModeFlags.None);
            EnsureInstanceCapacity(4096);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static string FindMap(string root, string folder, string map)
    {
        foreach (var ext in new[] { ".png", ".jpg" })
        {
            var path = Path.Combine(root, folder, map + ext);
            if (File.Exists(path))
                return path;
        }
        return Path.Combine(root, folder, map + ".png"); // TextureLoad names the missing file
    }

    /// <summary>Vertex layout: binding 0 per vertex, binding 1 per instance. The depth passes read only the
    /// position, the UV (alpha test), the model matrix and the params (camera fade).</summary>
    private static VertexInput VertexLayout(bool depthOnly)
    {
        var input = new VertexInput(2, depthOnly ? 7 : 10)
            .AddBinding(0, ByteSize.Of<MeshVertex>(), VkVertexInputRate.Vertex)
            .AddBinding(1, ByteSize.Of<Instance>(), VkVertexInputRate.Instance)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Position)))
            .AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Uv)));
        for (var row = 0; row < 4; row++)
            input = input.AddAttribute(5 + row, 1, VkFormat.R32G32B32A32SFloat, (ByteSize)(row * 16));
        input = input.AddAttribute(9, 1, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<Instance>(nameof(Instance.Params)));
        if (depthOnly)
            return input;
        return input
            .AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Normal)))
            .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Tangent)))
            .AddAttribute(4, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Color)));
    }

    /// <summary>
    /// Draws <paramref name="instances"/> of <paramref name="model"/> every frame from now on (replacing any list
    /// given before for that model; an empty list removes it). Uploads the model the first time. Instances use
    /// rotation, translation and uniform scale. Throws <see cref="AssetException"/> for a material outside the
    /// library. <paramref name="fadeNearCamera"/>: dither instances out of the camera passes when the eye is in or
    /// next to their bounding box (trees, bushes). Leave it off for map-wide or code-made models (wires, trench
    /// dressing): their box spans the map, so the whole model would vanish at once.
    /// </summary>
    /// <para>v0.1.3 (perf, playtest 12): <paramref name="castsShadow"/> false for things smaller than a shadow texel (spent cartridges): they are left out of the
    /// cascades, so a new list of them doesn't make the kept shadows be drawn again. The lists are kept in the same arrays while their length holds.</para>
    public void Draw(Model model, ReadOnlySpan<Matrix4x4> instances, bool fadeNearCamera = false, bool castsShadow = true)
    {
        if (!_entries.TryGetValue(model, out var entry))
        {
            // Nothing to draw (no instances, or a model made in code that came out empty): GPU buffers need data.
            if (instances.IsEmpty || model.Lods.Any(l => !l.Parts.Any(p => p.Vertices.Length > 0 && p.Indices.Length >= 3)))
                return;
            entry = Upload(model);
            _entries[model] = entry;
        }
        if (castsShadow || !entry.NoShadow) ShadowVersion++;
        entry.FadesNearCamera = fadeNearCamera; entry.NoShadow = !castsShadow;
        if (entry.Instances.Length != instances.Length)
        {
            entry.Instances = new Instance[instances.Length];
            entry.Scales = new float[instances.Length];
            entry.Lod = new byte[instances.Length];
            entry.Fade = new float[instances.Length];
            entry.Centres = new Vector3[instances.Length]; entry.Radii = new float[instances.Length];
        }
        for (var i = 0; i < instances.Length; i++)
        {
            var m = instances[i];
            var t = m.Translation;
            entry.Instances[i] = new Instance
            {
                Model = m,
                Params = new Vector4(Hash(Whole(t.X) * 12.9898f + Whole(t.Z) * 78.233f), 0f, 1f, 0f),
            };
            entry.Scales[i] = MathF.Sqrt(MathF.Max(m.M11 * m.M11 + m.M12 * m.M12 + m.M13 * m.M13,
                MathF.Max(m.M21 * m.M21 + m.M22 * m.M22 + m.M23 * m.M23, m.M31 * m.M31 + m.M32 * m.M32 + m.M33 * m.M33)));
            entry.Centres[i] = Vector3.Transform(entry.Centre, m); entry.Radii[i] = entry.Radius * entry.Scales[i];
        }
        _camReady = false; // v0.3.7 (F22): the camera's ranges are made again at the next Prepare
    }

    /// <summary>v0.3.11 (card): the model, its own textures and its ray mesh go to the card now, with nothing drawn yet: for a thing a war brings later, called while the battle loads.
    /// Its first <see cref="Draw"/> did this in the middle of the war (a spent dart's textures: a freeze of 0.7 s in the owner's battle).</summary>
    public void Ready(Model model)
    {
        if (!_entries.ContainsKey(model) && model.Lods.All(l => l.Parts.Any(p => p.Vertices.Length > 0 && p.Indices.Length >= 3))) _entries[model] = Upload(model);
    }

    /// <summary>The picture's zero point moved: everything stands at p + by now.</summary>
    public void Moved(Vector3 by)
    {
        ShadowVersion++; foreach (var e in _entries.Values) { foreach (ref var i in e.Instances.AsSpan()) i.Model.Translation += by; foreach (ref var c in e.Centres.AsSpan()) c += by; }
        _camReady = false;
    }

    /// <summary>The same for the same place on the map, whatever the picture's origin is.</summary>
    private static float Whole(float v) => v - MathF.Floor(v / 1024) * 1024;

    private static float Hash(float v)
    {
        var s = MathF.Sin(v) * 43758.5453f;
        return s - MathF.Floor(s);
    }

    private Entry Upload(Model model)
    {
        var lods = new List<GpuLod>();
        try
        {
            foreach (var lod in model.Lods)
            {
                var vertices = new List<MeshVertex>();
                var indices = new List<uint>();
                var parts = new List<GpuPart>();
                foreach (var part in lod.Parts.Where(p => p.Vertices.Length > 0 && p.Indices.Length >= 3))
                {
                    var (library, push, doubleSided) = Resolve(model, part.Material);
                    parts.Add(new GpuPart(indices.Count, part.Indices.Length, vertices.Count, library, push, doubleSided));
                    vertices.AddRange(part.Vertices);
                    indices.AddRange(part.Indices);
                }
                var vb = GpuBuffer.CreateStatic<MeshVertex>(_gpu, vertices.ToArray(), VkBufferUsageFlags.VertexBufferBit);
                GpuBuffer ib;
                try
                {
                    ib = GpuBuffer.CreateStatic<uint>(_gpu, indices.ToArray(), VkBufferUsageFlags.IndexBufferBit);
                }
                catch
                {
                    vb.Dispose();
                    throw;
                }
                lods.Add(new GpuLod(vb, ib, parts.ToArray(), indices.Count / 3));
            }
        }
        catch
        {
            foreach (var l in lods)
                l.Dispose();
            throw;
        }

        var centre = (model.BoundsMin + model.BoundsMax) / 2f;
        var entry = new Entry
        {
            Model = model,
            Lods = lods.ToArray(),
            Centre = centre,
            Radius = Vector3.Distance(centre, model.BoundsMax),
            CamFirst = new int[lods.Count], CamCount = new int[lods.Count],
        };
        // RT: its ray mesh is built with the others that are new, when the scene is next filled (a card without rays has no scene).
        if (_gpu.HasRays && RayMesh(model) is { } rays) { entry.RaySource = new BlasSource(rays.Positions, rays.Indices); entry.RayColour = rays.Colour; _rayDue.Add(entry); }
        return entry;
    }

    /// <summary>The material descriptor sets (one per <see cref="MaterialLibrary"/> entry: albedo, normal, ARM, snow maps,
    /// earth; then one per own set loaded), shared with <see cref="SkinnedMeshPass"/> so the textures are loaded once.</summary>
    public DescriptorSets MaterialSets => _materials!;

    /// <summary>GPU memory of the library's textures and of the own sets loaded so far (RGBA8 with every mip level).</summary>
    public long LibraryTextureBytes => _textures.Sum(TextureBytes);
    public long OwnTextureBytes => _ownTextures.Sum(TextureBytes);
    public int OwnSetCount => _ownSets.Count;
    /// <summary>One line for start-up logs: texture memory of the model materials, library and own sets (the ground's
    /// textures are not counted).</summary>
    public string TextureSummary => FormattableString.Invariant(
        $"Model texture VRAM: {(LibraryTextureBytes + OwnTextureBytes) / 1048576.0:F0} MB (library {LibraryTextureBytes / 1048576.0:F0} MB, own sets {OwnTextureBytes / 1048576.0:F1} MB in {OwnSetCount} sets{(_smaller > 0 ? $", {_smaller} of them at most {SmallSide} wide for a card of this size" : "")})");

    public static long TextureBytes(Texture t)
    {
        long bytes = 0;
        for (int level = 0, w = t.Width, h = t.Height; level < t.MipLevels; level++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            bytes += (long)w * h * 4;
        return bytes;
    }

    /// <summary>
    /// A model material's descriptor set index (library entry, or the model's own set, loaded the first time it is
    /// asked for) with its push constants and sidedness: <see cref="MaterialFor"/> for the pass. Throws
    /// <see cref="AssetException"/> for a material outside the library, a bad own name or a missing own map.
    /// </summary>
    public (int Set, Push Push, bool DoubleSided) Resolve(Model model, int materialIndex)
    {
        var (library, push, doubleSided) = MaterialFor(model, materialIndex);
        if (library >= 0)
            return (library, push, doubleSided);
        var folder = OwnSetFolder(model, OwnSetName(model.Materials[materialIndex].Name)!);
        var key = Path.GetFullPath(folder).ToLowerInvariant();
        if (!_ownSets.TryGetValue(key, out var set))
        {
            if (_ownSets.Count >= MaxOwnSets)
                throw new AssetException(model.Path, $"more than {MaxOwnSets} own texture sets are loaded at once");
            // v0.3.8 (speed, G02): every kind the war can field has its sets loaded at battle load (CrowdPass's constructor, LoadSets); one loaded after the first frame is a freeze, said in the log.
            var began = System.Diagnostics.Stopwatch.GetTimestamp();
            LoadFolders([folder]);
            if (_prepared > 0) GameLog.Say(Area.Graphics, FormattableString.Invariant($"A model's own textures were loaded on first sight, mid-play: {model.Name} {Path.GetFileName(folder)}, {System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:0} ms"));
            set = _ownSets[key];
        }
        return (set, push, doubleSided);
    }

    /// <summary>v0.3.11 (load): the own sets of many models at once, so <see cref="Resolve"/> finds them there: unpacked on every thread while this one sends them to the card, some at a time in one
    /// submit. In the order given, which also decides which are halved on a small card. What isn't an own set, or has a map missing, is passed over: <see cref="Resolve"/> says what is wrong with it.</summary>
    public void LoadSets(IEnumerable<(Model Model, int Material)> wanted)
    {
        var folders = new List<string>(); var asked = new HashSet<(Model, int)>();
        foreach (var (model, material) in wanted)
            if (asked.Add((model, material)) && OwnSetName(model.Materials[material].Name) is { } own && OwnSetFolder(model, own) is var folder && Maps.All(map => File.Exists(Path.Combine(folder, map + ".png")))) folders.Add(folder);
        LoadFolders(folders);
    }

    /// <summary>Sets sent to the card in one submit.</summary>
    private const int SetsAtOnce = 4;

    private void LoadFolders(IEnumerable<string> folders)
    {
        var due = new List<(string Key, string Folder, Texture[]? Full, Texture[]? Small)>(); var seen = new HashSet<string>();
        foreach (var folder in folders)
        {
            var key = Path.GetFullPath(folder).ToLowerInvariant(); if (_ownSets.ContainsKey(key) || !seen.Add(key) || _ownSets.Count + due.Count >= MaxOwnSets) continue;
            due.Add((key, folder, _gpu.Kept.Take("own|" + key), _gpu.Kept.Take("small|" + key)));
        }
        if (due.Count == 0) return; var at = 0;
        bool Fresh((string Key, string Folder, Texture[]? Full, Texture[]? Small) d) => d.Full is null && d.Small is null; // not on the card from the last battle in either size
        try
        {
            using var ahead = new PicturesAhead(due.Where(Fresh).SelectMany(d => Maps.Select(map => Path.Combine(d.Folder, map + ".png"))), (file, image) => { if (Path.GetFileName(file) == Maps[0] + ".png") TextureLoad.Toned(file, image); });
            using var room = new Dirtside.Places.MappedBuffer(_gpu, VkBufferUsageFlags.TransferSrcBit);
            var images = new List<DecodedImage>(); var sets = new List<(string Name, string Key)>(); long coming = 0;
            void Send()
            {
                if (sets.Count == 0) return;
                if (_gpu.Kept.Count > 0 && _gpu.Memory() is var m && m.Held + coming > m.Allowed * 9 / 10) _gpu.Kept.Clear(); // what nobody has asked for yet makes room first
                var colour = new bool[images.Count]; for (var i = 0; i < colour.Length; i += Maps.Length) colour[i] = true;
                var made = TextureLoad.UploadMany(_gpu, images, colour, room); foreach (var d in images) PixelRoom.Give(d.Rgba);
                for (var i = 0; i < sets.Count; i++) { var set = made.AsSpan(i * Maps.Length, Maps.Length).ToArray(); LoadTimes.Set(false, set.Sum(TextureBytes)); Enter(sets[i].Key, sets[i].Name, set); }
                images.Clear(); sets.Clear(); coming = 0;
            }
            for (; at < due.Count; at++)
            {
                var d = due[at]; DecodedImage[]? three = Fresh(d) ? [ahead.Next(), ahead.Next(), ahead.Next()] : null;
                // v0.3.10: past a share of the card's memory a set is loaded at most SmallSide wide, in the order they come.
                var small = OwnTextureBytes + coming + FullSet > _gpu.Memory().Has * OwnShare; if (small) _smaller++;
                if (!small && d.Full is { } full) { due[at] = d with { Full = null }; LoadTimes.Set(true, full.Sum(TextureBytes)); Enter(d.Key, "own|" + d.Key, full); continue; }
                if (small && d.Small is { } less) { due[at] = d with { Small = null }; LoadTimes.Set(true, less.Sum(TextureBytes)); Enter(d.Key, "small|" + d.Key, less); continue; }
                three ??= TextureLoad.DecodeAll([.. Maps.Select(map => Path.Combine(d.Folder, map + ".png"))]); // it lay there in the other size
                for (var i = 0; i < three.Length; i++)
                {
                    while (small && three[i].Width > SmallSide && three[i].Width % 2 == 0 && three[i].Height % 2 == 0) { var whole = three[i]; three[i] = TextureLoad.Halved(whole, i == 0); PixelRoom.Give(whole.Rgba); }
                    images.Add(three[i]); coming += three[i].Rgba.Length * 4L / 3;
                }
                sets.Add(((small ? "small|" : "own|") + d.Key, d.Key)); if (sets.Count == SetsAtOnce) Send();
            }
            Send();
        }
        finally { foreach (var (_, _, full, small) in due) foreach (var t in (full ?? []).Concat(small ?? [])) t.Dispose(); } // of the other size, or left over after a failure
    }

    /// <summary>A set's pictures are on the card: its number, and its descriptors. Between frames (draws are given before a frame is recorded), so the set is not in use yet.</summary>
    private void Enter(string key, string name, Texture[] set)
    {
        var number = MaterialLibrary.Length + _ownSets.Count; _ownTextures.AddRange(set); _held.Add((name, set)); var snow = Array.IndexOf(MaterialLibrary, "snow") * Maps.Length; var earth = Array.IndexOf(MaterialLibrary, "earth") * Maps.Length;
        Texture[] sources = [set[0], set[1], set[2], _textures[snow], _textures[snow + 1], _textures[snow + 2], _textures[earth]];
        for (var b = 0; b < sources.Length; b++) _materials!.WriteSampled(number, b, sources[b].View, sources[b].Sampler, Texture.Layout);
        _ownSets[key] = number;
    }

    /// <summary>
    /// A model material's library entry (-1 for an own set) and push constants (alpha cutoff, flags, roughness,
    /// metallic, tint), and whether it is double sided. Own sets (<c>own.&lt;set&gt;</c>) take colour, roughness and metal
    /// from their maps as they are (tint white, factors 1: Blender writes no factors for them) and get the snow layer.
    /// Throws <see cref="AssetException"/> for a material outside the library, a bad own set name, or an own set whose
    /// maps are missing (so a capture's pre-GPU check stops on it). Skinned meshes add flag 8 (patterns from the bind
    /// pose) themselves.
    /// </summary>
    public static (int Library, Push Push, bool DoubleSided) MaterialFor(Model model, int materialIndex)
    {
        var material = model.Materials[materialIndex];
        if (IsOwn(material.Name))
        {
            var set = OwnSetName(material.Name)
                ?? throw new AssetException(model.Path, $"material '{material.Name}' is not a valid own set name (own.<set>, set = a-z, 0-9, _)");
            var folder = OwnSetFolder(model, set);
            foreach (var map in Maps)
                if (!File.Exists(Path.Combine(folder, map + ".png")))
                    throw new AssetException(model.Path, $"material '{material.Name}' needs {Path.Combine(folder, map + ".png")}, which is missing");
            var ownPush = new Push
            {
                Material = new Vector4(material.AlphaTested ? material.AlphaCutoff : 0f, 1f + (material.DoubleSided ? 2f : 0f), 1f, 1f),
                Tint = new Vector4(1f, 1f, 1f, material.BaseColor.W),
            };
            return (-1, ownPush, material.DoubleSided);
        }
        var library = Array.IndexOf(MaterialLibrary, LibraryName(material.Name));
        if (library < 0)
            throw new AssetException(model.Path,
                $"material '{material.Name}' is not in the material library ({string.Join(", ", MaterialLibrary)})");
        var flags = (SnowLayer.Contains(LibraryName(material.Name)) ? 1f : 0f) + (material.DoubleSided ? 2f : 0f) +
            (LibraryName(material.Name) == "snow" ? 4f : 0f);
        var push = new Push
        {
            Material = new Vector4(material.AlphaTested ? material.AlphaCutoff : 0f, flags, material.Roughness, material.Metallic),
            Tint = material.BaseColor,
        };
        return (library, push, material.DoubleSided);
    }

    public void Prepare(in FrameInfo frame)
    {
        if (_prepared++ == 1) GameLog.Say(Area.Graphics, TextureSummary + " after the first frame"); // v0.3.8 (speed, G02, G09): what the model textures take on the card in a battle
        _instanceCursor = 0; _camReady = false;
        var eye = frame.CameraPosition;
        var pixelsPerRadian = frame.PixelsPerRadian;
        var needed = 0;
        foreach (var entry in _entries.Values)
            needed += entry.Instances.Length;
        // Worst case: every instance in the camera's list (Prepare), in all four cascades, and in the prepass's and the colour pass's own lists should either have to gather
        // again (the picture moved between Prepare and Record): 4 + 3 lists. Record cannot grow the buffer once lists are bound, so this must hold every one.
        EnsureInstanceCapacity(needed * (ShadowPass.CascadeCount + 3));
        // v0.3.7 (F22): one walk over the instances a frame: the level, the camera fade, and the camera's cull, written once into the instance buffer by level.
        Span<Vector4> planes = stackalloc Vector4[6];
        FrustumPlanes(frame.ViewProj, planes);
        foreach (var entry in _entries.Values)
        {
            for (var i = 0; i < entry.Instances.Length; i++)
            {
                var distance = MathF.Max(Vector3.Distance(eye, entry.Centres[i]), 0.1f);
                var pixels = entry.Radii[i] / distance * pixelsPerRadian;
                entry.Lod[i] = (byte)(pixels >= LodPixels || entry.Lods.Length == 1 ? 0 : 1);
                entry.Fade[i] = InstanceFade(entry.FadesNearCamera, eye, entry.Instances[i].Model, entry.Model.BoundsMin, entry.Model.BoundsMax);
            }
            Gather(entry, planes, coarse: false, shadow: false, entry.CamFirst, entry.CamCount);
        }
        _camViewProj = frame.ViewProj; _camReady = true;
        // v0.1.3 (perf, playtest 11): the levels chosen are compared with last frame's in place (no new array a frame); what casts no shadow is left out.
        var casting = 0;
        foreach (var entry in _entries.Values)
            if (!entry.NoShadow)
                casting += entry.Lod.Length;
        var changed = casting != _lastLodsCount;
        if (_lastLods.Length < casting)
        {
            Array.Resize(ref _lastLods, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)casting));
            changed = true;
        }
        var at = 0;
        foreach (var entry in _entries.Values)
        {
            if (entry.NoShadow)
                continue;
            var into = _lastLods.AsSpan(at, entry.Lod.Length);
            if (!changed && !into.SequenceEqual(entry.Lod))
                changed = true;
            entry.Lod.CopyTo(into);
            at += entry.Lod.Length;
        }
        _lastLodsCount = casting;
        if (changed)
            ShadowVersion++;
        if (_instanceCursor > 0)
            _instances!.Flush((long)_instanceCursor * sizeof(Instance));
        LastTriangles = 0;
    }

    // v0.3.7 (F22): the camera's ranges (Prepare) and the matrix they were culled with; the instance indices of one level while a cascade is gathered (kept, never made per frame).
    private Matrix4x4 _camViewProj; private bool _camReady; private int[][] _levelPicks = [];

    /// <summary>v0.3.7 (F22): one walk over an entry's instances: those inside <paramref name="planes"/> go into the frame's instance buffer, grouped by level.
    /// <paramref name="coarse"/>: every one at the far level (wide cascades). <paramref name="shadow"/>: no camera fade (shadows keep everything).</summary>
    private void Gather(Entry entry, ReadOnlySpan<Vector4> planes, bool coarse, bool shadow, Span<int> firsts, Span<int> counts)
    {
        var levels = Math.Min(entry.Lods.Length, Math.Min(firsts.Length, counts.Length)); var n = entry.Instances.Length;
        if (_levelPicks.Length < levels) Array.Resize(ref _levelPicks, levels);
        for (var l = 0; l < levels; l++) { counts[l] = 0; firsts[l] = _instanceCursor; if (_levelPicks[l] is null || _levelPicks[l].Length < n) _levelPicks[l] = new int[Math.Max(64, (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(n, 1)))]; }
        if (shadow && entry.NoShadow) return;
        for (var i = 0; i < n; i++)
        {
            // The camera passes dither out what the eye is inside or right next to; shadows keep everything.
            if (!shadow && entry.Fade[i] <= 0f)
                continue;
            if (!SphereVisible(planes, entry.Centres[i], entry.Radii[i]))
                continue;
            var level = coarse ? levels - 1 : entry.Lod[i];
            _levelPicks[level][counts[level]++] = i;
        }
        for (var l = 0; l < levels; l++)
        {
            firsts[l] = _instanceCursor; var picks = _levelPicks[l]; var wrote = 0;
            for (var k = 0; k < counts[l]; k++)
            {
                if (_instanceCursor >= _instanceCapacity)
                    break; // cannot happen: Prepare sized the buffer for the worst case
                var i = picks[k]; var instance = entry.Instances[i];
                instance.Params.Z = shadow ? 1f : entry.Fade[i];
                _instanceData[_instanceCursor++] = instance; wrote++;
            }
            counts[l] = wrote;
        }
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_frame.Set], []);
        LastTriangles = Record(commands, frame.ViewProj, Pass.Colour);
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind) =>
        Record(commands, viewProj, kind == DepthPassKind.Shadow ? Pass.Shadow : Pass.Prepass);

    private enum Pass { Shadow, Prepass, Colour }

    private long Record(CommandBuffer commands, Matrix4x4 viewProj, Pass pass)
    {
        Span<Vector4> planes = stackalloc Vector4[6];
        FrustumPlanes(viewProj, planes);
        long triangles = 0;
        var layout = pass == Pass.Colour ? _layout : _depthLayout;
        var materialSet = pass == Pass.Colour ? 1 : 0;
        var stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
        var bound = -1;
        // Wide shadow cascades (more than ShadowDetailWidth across) take every mesh's far level: the texels are too
        // coarse to show the difference, and it roughly halves the cost of the cascades.
        var cascadeWidth = 2f / MathF.Max(new Vector3(viewProj.M11, viewProj.M21, viewProj.M31).Length(), 1e-6f);
        var coarse = pass == Pass.Shadow && cascadeWidth > ShadowDetailWidth;
        // v0.3.7 (F22): the prepass and the colour pass draw the camera's lists made in Prepare (culled and written once); a cascade gathers its own in one walk.
        var camera = pass != Pass.Shadow && _camReady && viewProj.Equals(_camViewProj);
        var cursorBefore = _instanceCursor;
        Span<int> firsts = stackalloc int[8], counts = stackalloc int[8];

        foreach (var entry in _entries.Values)
        {
            if (pass == Pass.Shadow && entry.NoShadow)
                continue;
            var levels = Math.Min(entry.Lods.Length, 8);
            if (camera && entry.CamFirst.Length >= levels) { entry.CamFirst.AsSpan(0, levels).CopyTo(firsts); entry.CamCount.AsSpan(0, levels).CopyTo(counts); }
            else Gather(entry, planes, coarse, pass == Pass.Shadow, firsts, counts);
            for (var level = 0; level < levels; level++)
            {
                var first = firsts[level]; var count = counts[level];
                if (count == 0)
                    continue;
                var lod = entry.Lods[level];
                commands.BindVertexBuffers(0, [lod.Vertices.Buffer, _instanceBuffer],
                    [new ByteSize64(0), new ByteSize64((ulong)first * (ulong)sizeof(Instance))]);
                commands.BindIndexBuffer(lod.Indices.Buffer, new ByteSize64(0), VkIndexType.UInt32);
                foreach (var part in lod.Parts)
                {
                    var which = pass == Pass.Shadow ? 0 : (pass == Pass.Prepass ? 1 : 3) + (part.DoubleSided ? 1 : 0);
                    if (which != bound)
                    {
                        commands.BindPipeline(VkPipelineBindPoint.Graphics, which switch
                        {
                            0 => _shadow,
                            1 => _prepass,
                            2 => _prepassTwoSided,
                            3 => _colour,
                            _ => _colourTwoSided,
                        });
                        bound = which;
                    }
                    commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, layout, materialSet, [_materials![part.Material]], []);
                    var push = part.Push with { ViewProj = viewProj };
                    commands.PushConstants(layout, stages, ByteSize.Zero, push);
                    commands.DrawIndexed(part.IndexCount, count, part.FirstIndex, part.VertexOffset, 0);
                    triangles += (long)part.IndexCount / 3 * count;
                }
            }
        }
        // v0.3.7 (F41): only what this pass wrote goes to the card (the camera's lists went once, in Prepare).
        if (_instanceCursor > cursorBefore)
            _instances!.Flush((long)cursorBefore * sizeof(Instance), (long)(_instanceCursor - cursorBefore) * sizeof(Instance));
        return triangles;
    }

    /// <summary>Camera fade starts this far (metres) from an instance's bounding box and is complete at
    /// <see cref="FadeNear"/>: nothing the eye is inside, or that could cross the near plane, stays drawn.</summary>
    public const float FadeFar = 3f, FadeNear = 0.75f;

    /// <summary>
    /// How solid an instance is drawn for a camera at <paramref name="eye"/> (1 solid .. 0 gone), by the eye's
    /// distance to the instance's bounding box (model bounds, transformed; instances use uniform scale). The near
    /// plane is 0.5 m from the eye, so anything that could cut it is within <see cref="FadeNear"/> and gone.
    /// </summary>
    public static float CameraFade(Vector3 eye, Matrix4x4 instance, Vector3 boundsMin, Vector3 boundsMax)
    {
        if (!Matrix4x4.Invert(instance, out var inverse))
            return 1f;
        var local = Vector3.Transform(eye, inverse);
        var outside = Vector3.Max(Vector3.Max(boundsMin - local, local - boundsMax), Vector3.Zero);
        var scale = new Vector3(instance.M11, instance.M12, instance.M13).Length();
        var distance = outside.Length() * scale;
        var t = Math.Clamp((distance - FadeNear) / (FadeFar - FadeNear), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>The fade an instance gets: <see cref="CameraFade"/> for models drawn with fading on, else 1.</summary>
    public static float InstanceFade(bool fadesNearCamera, Vector3 eye, Matrix4x4 instance, Vector3 boundsMin, Vector3 boundsMax) =>
        fadesNearCamera ? CameraFade(eye, instance, boundsMin, boundsMax) : 1f;

    /// <summary>Planes (xyz normal pointing inside, w offset) of a reversed-Z view-projection (row vectors).</summary>
    public static void FrustumPlanes(Matrix4x4 m, Span<Vector4> planes)
    {
        var c0 = new Vector4(m.M11, m.M21, m.M31, m.M41);
        var c1 = new Vector4(m.M12, m.M22, m.M32, m.M42);
        var c2 = new Vector4(m.M13, m.M23, m.M33, m.M43);
        var c3 = new Vector4(m.M14, m.M24, m.M34, m.M44);
        planes[0] = c3 + c0;
        planes[1] = c3 - c0;
        planes[2] = c3 + c1;
        planes[3] = c3 - c1;
        planes[4] = c2;      // z >= 0 (far, in reversed Z)
        planes[5] = c3 - c2; // z <= w (near)
    }

    public static bool SphereVisible(ReadOnlySpan<Vector4> planes, Vector3 centre, float radius)
    {
        foreach (var p in planes)
        {
            var n = new Vector3(p.X, p.Y, p.Z);
            if (Vector3.Dot(n, centre) + p.W < -radius * n.Length())
                return false;
        }
        return true;
    }

    private void EnsureInstanceCapacity(int count)
    {
        if (count <= _instanceCapacity && _instanceData != null)
            return;
        var capacity = Math.Max(4096, (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(count, 1)));
        // v0.2 (frames): the old buffer goes once the frames that may draw from it have finished (UploadBuffer.Dispose).
        FreeInstanceBuffer();
        _instances = new UploadBuffer(_gpu, (long)capacity * sizeof(Instance), VkBufferUsageFlags.VertexBufferBit);
        _instanceBuffer = _instances.Buffer;
        _instanceData = (Instance*)_instances.Data;
        _instanceCapacity = capacity;
    }

    private void FreeInstanceBuffer()
    {
        if (_instanceData == null)
            return;
        _instances?.Dispose(); _instances = null;
        _instanceData = null;
        _instanceCapacity = 0;
    }

    /// <summary>Safe after a failed constructor: frees only what exists.</summary>
    public void Dispose()
    {
        var device = _gpu.Device;
        foreach (var entry in _entries.Values)
            entry.Rays?.Dispose(); // RT
        foreach (var entry in _entries.Values)
        foreach (var lod in entry.Lods)
            lod.Dispose();
        _entries.Clear();
        FreeInstanceBuffer();
        foreach (var p in new[] { _prepassTwoSided, _prepass, _shadow, _colourTwoSided, _colour })
            if (!p.IsNull()) device.DestroyPipeline(p, null);
        if (!_depthLayout.IsNull()) device.DestroyPipelineLayout(_depthLayout, null);
        if (!_layout.IsNull()) device.DestroyPipelineLayout(_layout, null);
        _materials?.Dispose();
        foreach (var (name, set) in _held)
            _gpu.Kept.Give(name, set); // v0.3.11 (load): the next battle may want them
        _held.Clear(); _textures.Clear(); _ownTextures.Clear();
        _ownSets.Clear();
    }
}
