using System.Numerics;
using System.Runtime.InteropServices;

namespace Dirtside.Assets;

/// <summary>A model or other asset file is missing or damaged. The message names the file.</summary>
public sealed class AssetException(string path, string reason, Exception? inner = null)
    : Exception($"Asset {path}: {reason}", inner)
{
    public string Path { get; } = path;
    public string Reason { get; } = reason;
}

/// <summary>One mesh vertex as MeshPass draws it (64 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct MeshVertex
{
    public Vector3 Position;
    public Vector3 Normal;
    /// <summary>xyz tangent along +U, w handedness (+1 or -1).</summary>
    public Vector4 Tangent;
    public Vector2 Uv;
    /// <summary>r snow allowance, g dirt / wetness, b baked cavity occlusion, a 1 (see tools/blender/common.py).</summary>
    public Vector4 Color;
}

/// <summary>A glTF material as the game uses it: the name picks a texture set, the factors tint it.</summary>
public sealed record ModelMaterial(string Name, Vector4 BaseColor, float Roughness, float Metallic, bool AlphaTested,
    float AlphaCutoff, bool DoubleSided);

/// <summary>Per-vertex skin data (JOINTS_0 / WEIGHTS_0): four joints (indices into <see cref="Model.Skeleton"/>) and
/// their weights, normalised to sum to 1 (24 bytes; SkinnedMeshPass reads it as a second vertex stream).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SkinVertex
{
    public ushort Joint0, Joint1, Joint2, Joint3;
    public Vector4 Weights;
}

/// <summary>Triangles of one material. <paramref name="Skin"/> (one entry per vertex) when the mesh is skinned.
/// <paramref name="Glow"/> (v0.1.2 bugart, one entry per vertex, the glTF attribute <c>_GLOW</c>): a bug's night glow dots as four bytes,
/// x how much this place glows, y the dots' spacing (0..1 = 0..0.4 m), z the share of places that carry a dot, w the kind's own pattern seed
/// (tools/blender/bugs/paint.py glow). Null: it never glows.</summary>
public sealed record ModelPart(int Material, MeshVertex[] Vertices, uint[] Indices, SkinVertex[]? Skin = null, uint[]? Glow = null);

/// <summary>One level of detail (node LOD0, LOD1, ...).</summary>
public sealed record ModelLod(string Name, IReadOnlyList<ModelPart> Parts)
{
    public int TriangleCount => Parts.Sum(p => p.Indices.Length / 3);
}

/// <summary>
/// One named node of a model file (task 5): its parent (index into <see cref="Model.Nodes"/>, -1 for a root), its
/// transform relative to the parent, and its own meshes in its own frame (filled for models split into named parts,
/// e.g. vehicles: Hull, Turret, Gun, wheels, track links, ramp; empty for markers such as seats, and for models made
/// only of LOD nodes, whose meshes are in <see cref="Model.Lods"/>).
/// </summary>
public sealed record ModelNode(string Name, int Parent, Matrix4x4 Local, IReadOnlyList<ModelPart> Parts);

/// <summary>A loaded model: CPU-side meshes in game space (metres, Y up), ready for MeshPass.</summary>
public sealed class Model
{
    /// <summary>Every node in the file, parents before children (see <see cref="ModelNode"/>).</summary>
    public IReadOnlyList<ModelNode> Nodes { get; init; } = [];
    /// <summary>The node named <paramref name="name"/>, or -1.</summary>
    public int NodeIndex(string name)
    {
        for (var i = 0; i < Nodes.Count; i++)
            if (Nodes[i].Name == name)
                return i;
        return -1;
    }

    public required string Path { get; init; }
    public required IReadOnlyList<ModelMaterial> Materials { get; init; }
    /// <summary>LOD0 first (the most detailed).</summary>
    public required IReadOnlyList<ModelLod> Lods { get; init; }
    public Vector3 BoundsMin { get; init; }
    public Vector3 BoundsMax { get; init; }
    /// <summary>Radius of a sphere round the model's origin holding every level.</summary>
    public float Radius { get; init; }
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
    /// <summary>The skin's joints when the model is skinned (every part then has <see cref="ModelPart.Skin"/>).</summary>
    public Dirtside.Anim.Skeleton? Skeleton { get; init; }

    /// <summary>A model made in code (trench dressing, wires): one level, bounds computed from the parts. Parts
    /// with no vertices or no triangles are dropped (a model with no parts left draws nothing).</summary>
    public static Model FromParts(string name, IReadOnlyList<ModelMaterial> materials, IReadOnlyList<ModelPart> parts)
    {
        parts = parts.Where(p => p.Vertices.Length > 0 && p.Indices.Length >= 3).ToList();
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        var radius = 0f;
        foreach (var v in parts.SelectMany(p => p.Vertices))
        {
            min = Vector3.Min(min, v.Position);
            max = Vector3.Max(max, v.Position);
            radius = MathF.Max(radius, v.Position.Length());
        }
        return new Model
        {
            Path = $"generated:{name}", Materials = materials, Lods = [new ModelLod("LOD0", parts)],
            BoundsMin = min, BoundsMax = max, Radius = radius,
        };
    }
}

/// <summary>
/// Reads binary glTF (.glb) files written by tools/blender (common.export_glb). Levels of detail are the nodes
/// named LOD0, LOD1, ... (with their children); a file without such nodes is one level made of every mesh in
/// the scene. Node transforms are applied, except to skinned meshes (glTF: their vertices are already in model
/// space). A skinned file (tools/blender/export_clips.py) gives <see cref="Model.Skeleton"/> from its one skin
/// (joint order, parents, inverse binds) and <see cref="ModelPart.Skin"/> from JOINTS_0 / WEIGHTS_0, weights
/// normalised. Every problem (missing, truncated, malformed, no normals, a joint index outside the skin, weights
/// that cannot be normalised) throws an <see cref="AssetException"/> naming the file.
/// </summary>
public static class GlbLoader
{
    private const uint Magic = 0x46546C67; // "glTF"
    private const uint JsonChunk = 0x4E4F534A;
    private const uint BinChunk = 0x004E4942;

    public static Model Load(string path)
    {
        byte[] bytes;
        try
        {
            bytes = AssetFiles.Read(path); // v0.3.11 (load)
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new AssetException(path, "the file is missing", e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new AssetException(path, $"the file could not be read ({e.Message})", e);
        }

        try
        {
            return Parse(path, bytes);
        }
        catch (AssetException)
        {
            throw;
        }
        catch (Exception e)
        {
            // The glTF library and span slicing throw many kinds of exception on damaged data; all mean the same.
            throw new AssetException(path, $"the file is damaged or not a model ({e.GetType().Name}: {e.Message})", e);
        }
    }

    private static Model Parse(string path, byte[] bytes)
    {
        var (json, bin) = SplitChunks(path, bytes);
        var gltf = Brutal.GltfApi.GltfUtility.DeserializeModelJson(json);
        var nodes = gltf.Nodes ?? [];
        var meshes = gltf.Meshes ?? [];
        if (meshes.Length == 0)
            throw new AssetException(path, "it holds no meshes");

        var materials = (gltf.Materials ?? []).Select(ReadMaterial).ToList();
        var defaultMaterial = -1;

        // Root nodes: the default scene's, else every node that is nobody's child.
        int[] roots;
        if (gltf.Scenes is { Length: > 0 } scenes)
            roots = scenes[gltf.Scene ?? 0].Nodes ?? [];
        else
        {
            var children = nodes.SelectMany(n => n.Children ?? []).ToHashSet();
            roots = Enumerable.Range(0, nodes.Length).Where(i => !children.Contains(i)).ToArray();
        }

        // Find LOD nodes anywhere below the roots, with their world transforms.
        var lodNodes = new SortedDictionary<int, (int Node, Matrix4x4 World)>();
        var all = new List<(int Node, Matrix4x4 World)>();
        var parentOfWalked = new List<int>(); // index into `all` of each walked node's parent (-1: root)
        var visited = new HashSet<int>();
        var walkParent = -1;
        void Walk(int index, Matrix4x4 parent, int depth)
        {
            if (depth > 64 || index < 0 || index >= nodes.Length)
                throw new AssetException(path, $"node {index} is out of range or nested too deep");
            if (!visited.Add(index))
                throw new AssetException(path, $"node {index} is reached twice (a loop or a shared child)");
            var world = LocalMatrix(nodes[index]) * parent;
            all.Add((index, world));
            parentOfWalked.Add(walkParent);
            var me = all.Count - 1;
            var name = nodes[index].Name ?? "";
            if (name.StartsWith("LOD", StringComparison.Ordinal) && int.TryParse(name.AsSpan(3), out var level) && level >= 0)
                if (!lodNodes.TryAdd(level, (index, world)))
                    throw new AssetException(path, $"two nodes are named LOD{level}");
            foreach (var child in nodes[index].Children ?? [])
            {
                walkParent = me;
                Walk(child, world, depth + 1);
            }
        }
        foreach (var root in roots)
        {
            walkParent = -1;
            Walk(root, Matrix4x4.Identity, 0);
        }

        // One skin per model (the soldier's): the skeleton every skinned primitive's joint indices refer to.
        var skinIndex = -1;
        foreach (var (node, _) in all)
            if (nodes[node].Skin is { } s && nodes[node].Mesh is not null)
            {
                if (skinIndex >= 0 && s != skinIndex)
                    throw new AssetException(path, $"meshes use two different skins ({skinIndex} and {s})");
                skinIndex = s;
            }
        var skeleton = skinIndex >= 0 ? ReadSkin(gltf, bin, path, skinIndex) : null;

        var lods = new List<ModelLod>();
        if (lodNodes.Count > 0)
        {
            if (!lodNodes.ContainsKey(0))
                throw new AssetException(path, "it has LOD nodes but no LOD0");
            foreach (var (level, (node, world)) in lodNodes)
            {
                var parts = new List<ModelPart>();
                CollectMeshes(node, world, parts, 0);
                lods.Add(new ModelLod($"LOD{level}", Merge(parts)));
            }
        }
        else
        {
            var parts = new List<ModelPart>();
            foreach (var (node, world) in all)
                if (nodes[node].Mesh is { } mesh)
                    parts.AddRange(ReadMesh(mesh, world));
            lods.Add(new ModelLod("LOD0", Merge(parts)));
        }

        if (lods.Any(l => l.Parts.Count == 0))
            throw new AssetException(path, $"{lods.First(l => l.Parts.Count == 0).Name} has no triangles");
        if (skeleton is not null && lods.Any(l => l.Parts.Any(p => p.Skin is null)))
            throw new AssetException(path, "it mixes skinned and unskinned meshes");
        if (defaultMaterial >= 0)
            materials.Add(new ModelMaterial("default", Vector4.One, 1f, 0f, false, 0.5f, false));

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        var radius = 0f;
        foreach (var v in lods.SelectMany(l => l.Parts).SelectMany(p => p.Vertices))
        {
            min = Vector3.Min(min, v.Position);
            max = Vector3.Max(max, v.Position);
            radius = MathF.Max(radius, v.Position.Length());
        }

        // Named nodes. Their own meshes (in their own frame) only for models split into named parts: a mesh on a node
        // that is not a LOD node (vehicles); LOD-only models keep their meshes in the levels alone.
        var split = skeleton is null && all.Any(a => nodes[a.Node].Mesh is not null && !IsLodName(nodes[a.Node].Name));
        var named = new List<ModelNode>(all.Count);
        for (var i = 0; i < all.Count; i++)
        {
            var n = nodes[all[i].Node];
            var own = split && n.Mesh is { } mesh ? Merge(ReadMesh(mesh, Matrix4x4.Identity).ToList()) : [];
            named.Add(new ModelNode(n.Name ?? $"node{all[i].Node}", parentOfWalked[i], LocalMatrix(n), own));
        }

        return new Model
        {
            Path = path, Materials = materials, Lods = lods, BoundsMin = min, BoundsMax = max, Radius = radius, Skeleton = skeleton,
            Nodes = named,
        };

        static bool IsLodName(string? n) => n is not null && n.StartsWith("LOD", StringComparison.Ordinal) && int.TryParse(n.AsSpan(3), out _);

        void CollectMeshes(int node, Matrix4x4 world, List<ModelPart> parts, int depth)
        {
            if (depth > 64)
                throw new AssetException(path, "nodes are nested too deep");
            if (nodes[node].Mesh is { } mesh)
                parts.AddRange(ReadMesh(mesh, world));
            foreach (var child in nodes[node].Children ?? [])
            {
                if (child < 0 || child >= nodes.Length)
                    throw new AssetException(path, $"node {child} is out of range");
                CollectMeshes(child, LocalMatrix(nodes[child]) * world, parts, depth + 1);
            }
        }

        IEnumerable<ModelPart> ReadMesh(int meshIndex, Matrix4x4 world)
        {
            if (meshIndex < 0 || meshIndex >= meshes.Length)
                throw new AssetException(path, $"mesh {meshIndex} is out of range");
            foreach (var primitive in meshes[meshIndex].Primitives ?? [])
            {
                if (primitive.Mode != Brutal.GltfApi.MeshPrimitive.ModeEnum.Triangles)
                    throw new AssetException(path, $"mesh {meshIndex} has a primitive that is not triangles ({primitive.Mode})");
                var attributes = primitive.Attributes ?? [];
                if (!attributes.TryGetValue("POSITION", out var positionAccessor))
                    throw new AssetException(path, $"mesh {meshIndex} has a primitive without positions");
                if (!attributes.TryGetValue("NORMAL", out var normalAccessor))
                    throw new AssetException(path, $"mesh {meshIndex} has a primitive without normals");

                var positions = ReadFloats(gltf, bin, path, positionAccessor, 3);
                var count = positions.Length / 3;
                var normals = ReadFloats(gltf, bin, path, normalAccessor, 3);
                var uvs = attributes.TryGetValue("TEXCOORD_0", out var uvAccessor) ? ReadFloats(gltf, bin, path, uvAccessor, 2) : null;
                var colours = attributes.TryGetValue("COLOR_0", out var colourAccessor) ? ReadColours(gltf, bin, path, colourAccessor) : null;
                var tangents = attributes.TryGetValue("TANGENT", out var tangentAccessor) ? ReadFloats(gltf, bin, path, tangentAccessor, 4) : null;
                var glow = attributes.TryGetValue("_GLOW", out var glowAccessor) ? ReadColours(gltf, bin, path, glowAccessor) : null; // v0.1.2 bugart: a bug's night glow dots
                if (glow is not null && glow.Length != count * 4) throw new AssetException(path, $"mesh {meshIndex} has a _GLOW of another length than its positions");
                if (normals.Length != count * 3 || (uvs is not null && uvs.Length != count * 2) ||
                    (colours is not null && colours.Length != count * 4) || (tangents is not null && tangents.Length != count * 4))
                    throw new AssetException(path, $"mesh {meshIndex} has attributes of different lengths");

                // Skinned: joints and weights per vertex; the node transform does not apply (glTF skinning rule).
                SkinVertex[]? skin = null;
                var hasJoints = attributes.TryGetValue("JOINTS_0", out var jointsAccessor);
                var hasWeights = attributes.TryGetValue("WEIGHTS_0", out var weightsAccessor);
                if (hasJoints != hasWeights)
                    throw new AssetException(path, $"mesh {meshIndex} has JOINTS_0 without WEIGHTS_0 or the other way round");
                if (attributes.ContainsKey("JOINTS_1") || attributes.ContainsKey("WEIGHTS_1"))
                    throw new AssetException(path, $"mesh {meshIndex} has more than four joints per vertex (JOINTS_1), which is not supported");
                if (hasJoints)
                {
                    if (skeleton is null)
                        throw new AssetException(path, $"mesh {meshIndex} has joints and weights but its node has no skin");
                    skin = ReadSkinVertices(gltf, bin, path, meshIndex, jointsAccessor, weightsAccessor, count, skeleton.Names.Length);
                }
                var transform = skin is null ? world : Matrix4x4.Identity;
                Matrix4x4.Invert(transform, out var inverse);
                var normalMatrix = Matrix4x4.Transpose(inverse);

                var indices = primitive.Indices is { } indexAccessor
                    ? ReadIndices(gltf, bin, path, indexAccessor)
                    : Enumerable.Range(0, count).Select(i => (uint)i).ToArray();
                if (count == 0 || indices.Length == 0)
                    throw new AssetException(path, $"mesh {meshIndex} has a primitive with no vertices or no triangles");
                if (indices.Length % 3 != 0 || indices.Any(i => i >= count))
                    throw new AssetException(path, $"mesh {meshIndex} has broken triangle indices");

                var vertices = new MeshVertex[count];
                for (var i = 0; i < count; i++)
                {
                    var p = Vector3.Transform(new Vector3(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]), transform);
                    var n = Vector3.TransformNormal(new Vector3(normals[i * 3], normals[i * 3 + 1], normals[i * 3 + 2]), normalMatrix);
                    if (!(n.LengthSquared() > 1e-12f) || !float.IsFinite(p.X + p.Y + p.Z))
                        throw new AssetException(path, $"mesh {meshIndex} has a vertex with no normal or a non-finite position");
                    vertices[i] = new MeshVertex
                    {
                        Position = p,
                        Normal = Vector3.Normalize(n),
                        Uv = uvs is null ? Vector2.Zero : new Vector2(uvs[i * 2], uvs[i * 2 + 1]),
                        Color = colours is null ? Vector4.One : new Vector4(colours[i * 4], colours[i * 4 + 1], colours[i * 4 + 2], colours[i * 4 + 3]),
                    };
                    if (tangents is not null)
                    {
                        var t = Vector3.TransformNormal(new Vector3(tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]), transform);
                        vertices[i].Tangent = new Vector4(t.LengthSquared() > 1e-12f ? Vector3.Normalize(t) : Vector3.UnitX,
                            tangents[i * 4 + 3] < 0f ? -1f : 1f);
                    }
                }
                if (tangents is null)
                    ComputeTangents(vertices, indices);

                int material;
                if (primitive.Material is { } m && m >= 0 && m < materials.Count)
                    material = m;
                else if (primitive.Material is null)
                {
                    defaultMaterial = materials.Count; // appended after reading
                    material = defaultMaterial;
                }
                else
                    throw new AssetException(path, $"mesh {meshIndex} uses material {primitive.Material}, which does not exist");
                yield return new ModelPart(material, vertices, indices, skin, glow is null ? null : PackGlow(glow));
            }
        }
    }

    /// <summary>Joins parts that share a material, so each level draws once per material (skin data stays with
    /// its vertices; a merged part is skinned only if all its sources are).</summary>
    private static List<ModelPart> Merge(List<ModelPart> parts) =>
        parts.GroupBy(p => p.Material).Select(g =>
        {
            if (g.Count() == 1)
                return g.First();
            var vertices = new List<MeshVertex>();
            var indices = new List<uint>();
            var skinned = g.All(p => p.Skin is not null);
            var skin = new List<SkinVertex>();
            var glows = g.Any(p => p.Glow is not null); var glow = new List<uint>(); // v0.1.2 bugart: a part without glow glows nowhere
            foreach (var part in g)
            {
                var start = (uint)vertices.Count;
                vertices.AddRange(part.Vertices);
                indices.AddRange(part.Indices.Select(i => i + start));
                if (skinned)
                    skin.AddRange(part.Skin!);
                if (glows)
                    glow.AddRange(part.Glow ?? new uint[part.Vertices.Length]);
            }
            return new ModelPart(g.Key, vertices.ToArray(), indices.ToArray(), skinned ? skin.ToArray() : null, glows ? glow.ToArray() : null);
        }).ToList();

    /// <summary>
    /// The skin's joints in skin order: names, parents (index of the parent joint, -1 for a joint whose parent is not
    /// in the skin; parents must come first, as Pose.ModelMatrices needs) and inverse bind matrices (identity when
    /// the file has none). glTF stores matrices column-major; read in file order they fill System.Numerics'
    /// row-vector layout directly.
    /// </summary>
    private static Dirtside.Anim.Skeleton ReadSkin(Brutal.GltfApi.Gltf gltf, byte[] bin, string path, int skinIndex)
    {
        var skins = gltf.Skins ?? [];
        if (skinIndex < 0 || skinIndex >= skins.Length)
            throw new AssetException(path, $"skin {skinIndex} is out of range");
        var nodes = gltf.Nodes ?? [];
        var joints = skins[skinIndex].Joints ?? [];
        if (joints.Length == 0 || joints.Length > ushort.MaxValue)
            throw new AssetException(path, $"skin {skinIndex} has {joints.Length} joints");
        if (joints.Any(j => j < 0 || j >= nodes.Length) || joints.Distinct().Count() != joints.Length)
            throw new AssetException(path, $"skin {skinIndex} names a joint node that is out of range or twice");

        var parentOf = new Dictionary<int, int>();
        for (var i = 0; i < nodes.Length; i++)
            foreach (var c in nodes[i].Children ?? [])
                parentOf[c] = i;
        var names = new string[joints.Length];
        var parents = new int[joints.Length];
        for (var k = 0; k < joints.Length; k++)
        {
            names[k] = nodes[joints[k]].Name ?? $"joint{k}";
            parents[k] = parentOf.TryGetValue(joints[k], out var p) ? Array.IndexOf(joints, p) : -1;
            if (parents[k] >= k)
                throw new AssetException(path, $"joint {names[k]} comes before its parent in the skin (parents must come first)");
        }

        var inverseBind = new Matrix4x4[joints.Length];
        if (skins[skinIndex].InverseBindMatrices is { } accessor)
        {
            var f = ReadFloats(gltf, bin, path, accessor, 16);
            if (f.Length != joints.Length * 16)
                throw new AssetException(path, $"skin {skinIndex} has {f.Length / 16} inverse bind matrices for {joints.Length} joints");
            for (var k = 0; k < joints.Length; k++)
            {
                var o = k * 16;
                var m = new Matrix4x4(f[o], f[o + 1], f[o + 2], f[o + 3], f[o + 4], f[o + 5], f[o + 6], f[o + 7],
                    f[o + 8], f[o + 9], f[o + 10], f[o + 11], f[o + 12], f[o + 13], f[o + 14], f[o + 15]);
                var det = m.GetDeterminant();
                if (!float.IsFinite(det) || MathF.Abs(det) < 1e-12f)
                    throw new AssetException(path, $"joint {names[k]} has an inverse bind matrix that cannot be inverted");
                inverseBind[k] = m;
            }
        }
        else
            Array.Fill(inverseBind, Matrix4x4.Identity);
        return new Dirtside.Anim.Skeleton(names, parents, inverseBind);
    }

    /// <summary>JOINTS_0 (unsigned byte or short) and WEIGHTS_0 (float, or normalised unsigned byte or short), four
    /// per vertex. Every joint index must be inside the skin (even with weight 0); weights must be finite, not
    /// negative and not all zero, and are normalised to sum to 1.</summary>
    private static SkinVertex[] ReadSkinVertices(Brutal.GltfApi.Gltf gltf, byte[] bin, string path, int meshIndex,
        int jointsIndex, int weightsIndex, int count, int jointCount)
    {
        var jointData = AccessorBytes(gltf, bin, path, jointsIndex, out var ja, out var jointStride, out _);
        if (ComponentCount(ja) != 4 || ja.Count != count)
            throw new AssetException(path, $"mesh {meshIndex}: JOINTS_0 must hold four joints for each of its {count} vertices");
        var weightData = AccessorBytes(gltf, bin, path, weightsIndex, out var wa, out var weightStride, out _);
        if (ComponentCount(wa) != 4 || wa.Count != count)
            throw new AssetException(path, $"mesh {meshIndex}: WEIGHTS_0 must hold four weights for each of its {count} vertices");
        if (wa.ComponentType != Brutal.GltfApi.Accessor.ComponentTypeEnum.Float && !wa.Normalized)
            throw new AssetException(path, $"mesh {meshIndex}: integer WEIGHTS_0 must be normalized (glTF requires it)");

        var result = new SkinVertex[count];
        Span<int> j = stackalloc int[4];
        Span<float> w = stackalloc float[4];
        for (var i = 0; i < count; i++)
        {
            var jat = jointData[(i * jointStride)..];
            var wat = weightData[(i * weightStride)..];
            for (var c = 0; c < 4; c++)
            {
                j[c] = ja.ComponentType switch
                {
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedByte => jat[c],
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedShort => BitConverter.ToUInt16(jat[(c * 2)..]),
                    _ => throw new AssetException(path, $"mesh {meshIndex}: JOINTS_0 must be unsigned bytes or shorts"),
                };
                w[c] = wa.ComponentType switch
                {
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.Float => BitConverter.ToSingle(wat[(c * 4)..]),
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedByte => wat[c] / 255f,
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedShort => BitConverter.ToUInt16(wat[(c * 2)..]) / 65535f,
                    _ => throw new AssetException(path, $"mesh {meshIndex}: WEIGHTS_0 must be floats or normalised unsigned bytes or shorts"),
                };
                if (j[c] >= jointCount)
                    throw new AssetException(path, $"mesh {meshIndex}: vertex {i} uses joint {j[c]}, but the skin has {jointCount} joints");
                if (!float.IsFinite(w[c]) || w[c] < 0f)
                    throw new AssetException(path, $"mesh {meshIndex}: vertex {i} has a negative or non-finite weight ({w[c]})");
            }
            var sum = w[0] + w[1] + w[2] + w[3];
            if (!(sum > 1e-6f))
                throw new AssetException(path, $"mesh {meshIndex}: vertex {i} has no weight on any joint");
            result[i] = new SkinVertex
            {
                Joint0 = (ushort)j[0], Joint1 = (ushort)j[1], Joint2 = (ushort)j[2], Joint3 = (ushort)j[3],
                Weights = new Vector4(w[0], w[1], w[2], w[3]) / sum,
            };
        }
        return result;
    }


    private static (string Json, byte[] Bin) SplitChunks(string path, byte[] bytes)
    {
        if (bytes.Length < 20)
            throw new AssetException(path, $"the file is too short to be a .glb ({bytes.Length} bytes)");
        var span = bytes.AsSpan();
        if (BitConverter.ToUInt32(span) != Magic)
            throw new AssetException(path, "the file is not a binary glTF (.glb)");
        var version = BitConverter.ToUInt32(span[4..]);
        if (version != 2)
            throw new AssetException(path, $"glTF version {version} is not supported");
        var length = BitConverter.ToUInt32(span[8..]);
        if (length != bytes.Length)
            throw new AssetException(path, $"the file is truncated or padded: the header says {length} bytes, it has {bytes.Length}");

        string? json = null;
        byte[] bin = [];
        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunkLength = BitConverter.ToUInt32(span[offset..]);
            var type = BitConverter.ToUInt32(span[(offset + 4)..]);
            if (chunkLength > bytes.Length - offset - 8)
                throw new AssetException(path, "a chunk runs past the end of the file");
            var data = span.Slice(offset + 8, (int)chunkLength);
            if (type == JsonChunk && json is null)
                json = System.Text.Encoding.UTF8.GetString(data);
            else if (type == BinChunk && bin.Length == 0)
                bin = data.ToArray();
            offset += 8 + (int)chunkLength;
        }
        return (json ?? throw new AssetException(path, "the file has no JSON chunk"), bin);
    }

    private static Matrix4x4 LocalMatrix(Brutal.GltfApi.Node node)
    {
        var m = node.Matrix;
        var matrix = new Matrix4x4(
            m.X.X, m.X.Y, m.X.Z, m.X.W,
            m.Y.X, m.Y.Y, m.Y.Z, m.Y.W,
            m.Z.X, m.Z.Y, m.Z.Z, m.Z.W,
            m.W.X, m.W.Y, m.W.Z, m.W.W);
        if (!matrix.IsIdentity)
            return matrix;
        var s = node.Scale;
        var r = node.Rotation;
        var t = node.Translation;
        return Matrix4x4.CreateScale(s.X, s.Y, s.Z)
            * Matrix4x4.CreateFromQuaternion(new Quaternion(r.X, r.Y, r.Z, r.W))
            * Matrix4x4.CreateTranslation(t.X, t.Y, t.Z);
    }

    private static ModelMaterial ReadMaterial(Brutal.GltfApi.Material m)
    {
        var name = m.Name ?? "default";
        var pbr = m.PbrMetallicRoughness;
        var colour = pbr is null ? Vector4.One : new Vector4(pbr.BaseColorFactor.X, pbr.BaseColorFactor.Y, pbr.BaseColorFactor.Z, pbr.BaseColorFactor.W);
        // Alpha testing follows the glTF mode, and the game's naming rule (*_card) used by the Blender scripts.
        var masked = m.AlphaMode != Brutal.GltfApi.Material.AlphaModeEnum.Opaque || name.EndsWith("_card", StringComparison.Ordinal);
        return new ModelMaterial(name, colour, pbr?.RoughnessFactor ?? 1f, pbr?.MetallicFactor ?? 0f, masked,
            m.AlphaMode == Brutal.GltfApi.Material.AlphaModeEnum.Mask ? m.AlphaCutoff : 0.5f, m.DoubleSided || masked);
    }

    private static ReadOnlySpan<byte> AccessorBytes(Brutal.GltfApi.Gltf gltf, byte[] bin, string path, int index,
        out Brutal.GltfApi.Accessor accessor, out int stride, out int elementSize)
    {
        var accessors = gltf.Accessors ?? [];
        if (index < 0 || index >= accessors.Length)
            throw new AssetException(path, $"accessor {index} is out of range");
        accessor = accessors[index];
        if (accessor.Count < 0 || accessor.ByteOffset < 0)
            throw new AssetException(path, $"accessor {index} has a negative count or offset");
        if (accessor.BufferView is not { } viewIndex || accessor.Sparse is not null)
            throw new AssetException(path, $"accessor {index} has no buffer view (sparse data is not supported)");
        var views = gltf.BufferViews ?? [];
        if (viewIndex < 0 || viewIndex >= views.Length)
            throw new AssetException(path, $"buffer view {viewIndex} is out of range");
        var view = views[viewIndex];
        if (view.Buffer != 0)
            throw new AssetException(path, "only the .glb's own binary chunk is supported as a buffer");
        elementSize = (int)accessor.ElementSize();
        stride = view.ByteStride ?? elementSize;
        if (view.ByteOffset < 0 || view.ByteLength < 0 || stride < elementSize || stride > 252)
            throw new AssetException(path, $"buffer view {viewIndex} has a bad offset, length or stride ({stride})");
        // Checked before any allocation: a count the data cannot hold is damage, not a reason to allocate.
        if ((long)accessor.Count * stride > bin.Length + (long)stride)
            throw new AssetException(path, $"accessor {index} claims {accessor.Count} elements, more than the file holds");
        var needed = accessor.Count == 0 ? 0L : (long)accessor.ByteOffset + (long)(accessor.Count - 1) * stride + elementSize;
        if (view.ByteOffset < 0 || view.ByteLength < needed || (long)view.ByteOffset + view.ByteLength > bin.Length)
            throw new AssetException(path, $"accessor {index} reads past the end of the binary data");
        return bin.AsSpan(view.ByteOffset + accessor.ByteOffset, (int)Math.Max(0, needed - accessor.ByteOffset));
    }

    private static float[] ReadFloats(Brutal.GltfApi.Gltf gltf, byte[] bin, string path, int index, int components)
    {
        var data = AccessorBytes(gltf, bin, path, index, out var accessor, out var stride, out _);
        if (accessor.ComponentType != Brutal.GltfApi.Accessor.ComponentTypeEnum.Float || ComponentCount(accessor) != components)
            throw new AssetException(path, $"accessor {index} should hold {components} floats per element");
        var result = new float[accessor.Count * components];
        for (var i = 0; i < accessor.Count; i++)
        for (var c = 0; c < components; c++)
            result[i * components + c] = BitConverter.ToSingle(data[(i * stride + c * 4)..]);
        return result;
    }

    /// <summary>v0.1.2 bugart: four 0..1 values a vertex as four bytes (x lowest).</summary>
    public static uint[] PackGlow(float[] values)
    {
        var packed = new uint[values.Length / 4];
        for (var i = 0; i < packed.Length; i++)
            for (var c = 0; c < 4; c++)
                packed[i] |= (uint)MathF.Round(Math.Clamp(values[i * 4 + c], 0f, 1f) * 255f) << c * 8;
        return packed;
    }

    private static float[] ReadColours(Brutal.GltfApi.Gltf gltf, byte[] bin, string path, int index)
    {
        var data = AccessorBytes(gltf, bin, path, index, out var accessor, out var stride, out _);
        var components = ComponentCount(accessor);
        if (components is not (3 or 4))
            throw new AssetException(path, $"colour accessor {index} must be RGB or RGBA");
        var result = new float[accessor.Count * 4];
        for (var i = 0; i < accessor.Count; i++)
        {
            result[i * 4 + 3] = 1f;
            for (var c = 0; c < components; c++)
            {
                var at = data[(i * stride)..];
                result[i * 4 + c] = accessor.ComponentType switch
                {
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.Float => BitConverter.ToSingle(at[(c * 4)..]),
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedShort => BitConverter.ToUInt16(at[(c * 2)..]) / 65535f,
                    Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedByte => at[c] / 255f,
                    _ => throw new AssetException(path, $"colour accessor {index} has an unsupported component type"),
                };
            }
        }
        return result;
    }

    private static uint[] ReadIndices(Brutal.GltfApi.Gltf gltf, byte[] bin, string path, int index)
    {
        var data = AccessorBytes(gltf, bin, path, index, out var accessor, out var stride, out _);
        if (ComponentCount(accessor) != 1)
            throw new AssetException(path, $"index accessor {index} must be scalar");
        var result = new uint[accessor.Count];
        for (var i = 0; i < accessor.Count; i++)
            result[i] = accessor.ComponentType switch
            {
                Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedInt => BitConverter.ToUInt32(data[(i * stride)..]),
                Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedShort => BitConverter.ToUInt16(data[(i * stride)..]),
                Brutal.GltfApi.Accessor.ComponentTypeEnum.UnsignedByte => data[i * stride],
                _ => throw new AssetException(path, $"index accessor {index} has an unsupported component type"),
            };
        return result;
    }

    private static int ComponentCount(Brutal.GltfApi.Accessor a) => a.Type switch
    {
        Brutal.GltfApi.Accessor.TypeEnum.Scalar => 1,
        Brutal.GltfApi.Accessor.TypeEnum.Vec2 => 2,
        Brutal.GltfApi.Accessor.TypeEnum.Vec3 => 3,
        Brutal.GltfApi.Accessor.TypeEnum.Vec4 => 4,
        Brutal.GltfApi.Accessor.TypeEnum.Mat4 => 16,
        _ => 0,
    };

    /// <summary>Per-vertex tangents from UV gradients (used only when the file has none).</summary>
    public static void ComputeTangents(MeshVertex[] vertices, uint[] indices)
    {
        var tan = new Vector3[vertices.Length];
        var bit = new Vector3[vertices.Length];
        for (var i = 0; i + 2 < indices.Length; i += 3)
        {
            var (a, b, c) = (indices[i], indices[i + 1], indices[i + 2]);
            var e1 = vertices[b].Position - vertices[a].Position;
            var e2 = vertices[c].Position - vertices[a].Position;
            var d1 = vertices[b].Uv - vertices[a].Uv;
            var d2 = vertices[c].Uv - vertices[a].Uv;
            var det = d1.X * d2.Y - d2.X * d1.Y;
            if (MathF.Abs(det) < 1e-12f)
                continue;
            var r = 1f / det;
            var t = (e1 * d2.Y - e2 * d1.Y) * r;
            var bt = (e2 * d1.X - e1 * d2.X) * r;
            foreach (var v in new[] { a, b, c })
            {
                tan[v] += t;
                bit[v] += bt;
            }
        }
        for (var i = 0; i < vertices.Length; i++)
        {
            var n = vertices[i].Normal;
            var t = tan[i] - n * Vector3.Dot(n, tan[i]);
            if (t.LengthSquared() < 1e-12f)
                t = Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
            t = Vector3.Normalize(t);
            var w = Vector3.Dot(Vector3.Cross(n, t), bit[i]) < 0f ? -1f : 1f;
            vertices[i].Tangent = new Vector4(t, w);
        }
    }
}
