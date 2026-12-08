using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Dirtside.Anim;
using Dirtside.Assets;

namespace Dirtside.Scene;

/// <summary>
/// A hand-held weapon's data: the sidecar <c>assets/models/&lt;model&gt;.weapon.json</c> written by
/// tools/blender/build_weapons_1944.py (its shape adopted as is; unknown fields are ignored). Points and the ragdoll box
/// are in the weapon's model frame, the soldier's Rifle joint frame (metres, bore +Y, top +Z, right +X), before the hold
/// offset. Optional fields the builder does not write yet: <c>ballistics</c> (an id in <see cref="Weapons"/>: muzzle
/// speed, flash, light), <c>sound</c> (gun sound id), <c>magazine</c>, <c>tracer</c> {<c>loading</c>: indicator,
/// leader, belt_4_1 or every_round; <c>colour</c>: linear RGB}.
/// </summary>
public sealed record WeaponSpec(string Id, string Model, string Kind, string Attach, Matrix4x4 Hold,
    IReadOnlyDictionary<string, Vector3> Points, Vector3 BoxCentre, Vector3 BoxHalf)
{
    public string? Ballistics { get; init; }
    public string? Sound { get; init; }
    public int? Magazine { get; init; }
    public string? TracerLoading { get; init; }
    public Vector3? TracerColour { get; init; }

    /// <summary>Muzzle and stock end (the bore line from stock to muzzle is the firing direction), in the weapon frame.</summary>
    public Vector3 Muzzle => Points.TryGetValue("muzzle", out var m) ? m : Ragdoll.Muzzle;
    public Vector3 Stock => Points.TryGetValue("stock_end", out var s) ? s
        : Points.TryGetValue("breech", out var b) ? b : Ragdoll.Stock;

    /// <summary>The ragdoll capsule of the weapon in the joint frame (hold offset applied): along the box's longest side,
    /// radius the geometric mean of the other two half extents.</summary>
    public Ragdoll.Capsule RagdollCapsule
    {
        get
        {
            var h = BoxHalf;
            Vector3 axis; float half, radius;
            if (h.Y >= h.X && h.Y >= h.Z) (axis, half, radius) = (Vector3.UnitY, h.Y, MathF.Sqrt(h.X * h.Z));
            else if (h.X >= h.Z) (axis, half, radius) = (Vector3.UnitX, h.X, MathF.Sqrt(h.Y * h.Z));
            else (axis, half, radius) = (Vector3.UnitZ, h.Z, MathF.Sqrt(h.X * h.Y));
            var reach = MathF.Max(half - radius, 0f);
            return new Ragdoll.Capsule(Vector3.Transform(BoxCentre - axis * reach, Hold), Vector3.Transform(BoxCentre + axis * reach, Hold), radius);
        }
    }

    /// <summary>Reads a .weapon.json; anything missing or malformed is an <see cref="AssetException"/> naming the file.</summary>
    public static WeaponSpec Load(string path)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new AssetException(path, e is FileNotFoundException or DirectoryNotFoundException ? "the file is missing" : $"the file could not be read ({e.Message})", e);
        }
        catch (System.Text.Json.JsonException e)
        {
            throw new AssetException(path, $"the file is not valid JSON ({e.Message})", e);
        }
        try
        {
            return Parse(root ?? throw new FormatException("it is empty"));
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            throw new AssetException(path, e.Message, e);
        }
    }

    public static WeaponSpec Parse(JsonNode root)
    {
        string Str(JsonNode? n, string what) => n?.GetValue<string>() ?? throw new FormatException($"'{what}' is missing");
        static Vector3 Vec(JsonNode? n, string what)
        {
            var a = n as JsonArray ?? throw new FormatException($"'{what}' must be [x, y, z]");
            if (a.Count != 3)
                throw new FormatException($"'{what}' must be [x, y, z]");
            var v = new Vector3(a[0]!.GetValue<float>(), a[1]!.GetValue<float>(), a[2]!.GetValue<float>());
            return float.IsFinite(v.X + v.Y + v.Z) ? v : throw new FormatException($"'{what}' is not finite");
        }
        var hold = Matrix4x4.Identity;
        if (root["hold_offset"] is JsonObject h)
        {
            var r = h["rotation_xyz_deg"] is null ? Vector3.Zero : Vec(h["rotation_xyz_deg"], "hold_offset.rotation_xyz_deg") * (MathF.PI / 180f);
            var t = h["translation"] is null ? Vector3.Zero : Vec(h["translation"], "hold_offset.translation");
            hold = Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y) * Matrix4x4.CreateRotationZ(r.Z) * Matrix4x4.CreateTranslation(t);
        }
        var points = new Dictionary<string, Vector3>();
        if (root["points"] is JsonObject p)
            foreach (var (name, value) in p)
                points[name] = Vec(value, "points." + name);
        var box = root["ragdoll_box"] as JsonObject ?? throw new FormatException("'ragdoll_box' is missing");
        var half = Vec(box["half_extents"], "ragdoll_box.half_extents");
        if (half.X <= 0f || half.Y <= 0f || half.Z <= 0f)
            throw new FormatException("'ragdoll_box.half_extents' must be above 0");
        var tracer = root["tracer"] as JsonObject;
        var loading = tracer?["loading"]?.GetValue<string>();
        if (loading is not null && LoadingFor(loading, false) is null)
            throw new FormatException($"'tracer.loading' must be indicator, leader, belt_4_1, every_round or bolt, not '{loading}'");
        var magazine = root["magazine"]?.GetValue<int>();
        if (magazine is <= 0)
            throw new FormatException("'magazine' must be above 0");
        return new WeaponSpec(Str(root["id"], "id"), Str(root["model"], "model"), root["kind"]?.GetValue<string>() ?? "rifle",
            root["attach"]?.GetValue<string>() ?? Ragdoll.RifleBone, hold, points, Vec(box["centre"], "ragdoll_box.centre"), half)
        {
            Ballistics = root["ballistics"]?.GetValue<string>(),
            Sound = root["sound"]?.GetValue<string>(),
            Magazine = magazine,
            TracerLoading = loading,
            TracerColour = tracer?["colour"] is { } c ? Vec(c, "tracer.colour") : null,
        };
    }

    /// <summary>The tracer loading a sidecar names (null: unknown name).</summary>
    public static Loading? LoadingFor(string name, bool leader) => name switch
    {
        "indicator" => leader ? Loading.Leader : Loading.Indicator,
        "leader" => Loading.Leader,
        "belt_4_1" => Loading.FourToOne,
        "every_round" => Loading.EveryRound,
        "bolt" => Loading.EveryRound, // v0.1.2 (lasers W2): every laser bolt is seen
        _ => null,
    };

    /// <summary>
    /// The data of a rifle split off the shipped soldier (<see cref="HeldWeapon.Split"/>): the ragdoll's stock and
    /// muzzle points and a capsule-sized box, no hold offset, ballistics <paramref name="ballistics"/> (rifle_a / rifle_b).
    /// </summary>
    public static WeaponSpec ShippedRifle(string ballistics)
    {
        // A box whose capsule (RagdollCapsule) is the ragdoll's rifle capsule exactly: stock to muzzle, radius 0.035.
        var stock = Ragdoll.Stock;
        var muzzle = Ragdoll.Muzzle;
        var mid = (stock + muzzle) / 2f;
        var len = Vector3.Distance(stock, muzzle);
        return new WeaponSpec(ballistics, "(split from the soldier)", "rifle", Ragdoll.RifleBone, Matrix4x4.Identity,
            new Dictionary<string, Vector3> { ["muzzle"] = muzzle, ["stock_end"] = stock }, mid, new Vector3(0.035f, len / 2f + 0.035f, 0.035f))
        {
            Ballistics = ballistics,
            ShippedCapsule = new Ragdoll.Capsule(stock, muzzle, 0.035f),
        };
    }

    /// <summary>For <see cref="ShippedRifle"/>: the ragdoll's own capsule (its stock-to-muzzle line is slightly
    /// tilted, which a box along +Y cannot say).</summary>
    public Ragdoll.Capsule? ShippedCapsule { get; init; }

    /// <summary>The capsule the ragdoll uses for this weapon.</summary>
    public Ragdoll.Capsule Capsule => ShippedCapsule ?? RagdollCapsule;
}

/// <summary>
/// A weapon drawn in a soldier's hands: a rigid one-joint skinned model whose joint is the soldier's
/// <see cref="WeaponSpec.Attach"/> joint (the Rifle joint), with the spec's hold offset. Drawn through the skinned pass
/// (its own palette entry per pose: <see cref="SkinMatrix"/>), so shadows, velocity and ragdolls follow the joint.
/// </summary>
public sealed class HeldWeapon
{
    public WeaponSpec Spec { get; }
    /// <summary>The weapon as a one-joint skinned model (every vertex on joint 0, weight 1).</summary>
    public Model Model { get; }
    /// <summary>Its distance LOD (<see cref="SoldierKit.DistanceLod"/>), drawn with the soldier's far LOD.</summary>
    public Model FarModel { get; }
    /// <summary>Weapon frame -> joint frame for the vertices as stored: the hold offset, after the stored vertices'
    /// own inverse bind (identity for a weapon modelled in the joint frame).</summary>
    private readonly Matrix4x4 _toJoint;

    private HeldWeapon(WeaponSpec spec, Model model, Matrix4x4 inverseBind)
    {
        Spec = spec;
        Model = model;
        FarModel = SoldierKit.DistanceLod(model);
        _toJoint = inverseBind * spec.Hold;
    }

    /// <summary>The skinning matrix of one pose from the attach joint's model-space matrix.</summary>
    public Matrix4x4 SkinMatrix(in Matrix4x4 joint) => _toJoint * joint;

    /// <summary>A weapon model (unskinned, modelled in the joint frame) held per <paramref name="spec"/>.</summary>
    public static HeldWeapon Rigid(Model weapon, WeaponSpec spec)
    {
        if (weapon.Skeleton is not null)
            throw new AssetException(weapon.Path, "a weapon model must not be skinned (it rides the soldier's Rifle joint)");
        return new HeldWeapon(spec, OneJoint(weapon, weapon.Lods[0].Parts, Matrix4x4.Identity), Matrix4x4.Identity);
    }

    /// <summary>Loads <c>&lt;folder&gt;/&lt;name&gt;.glb</c> and its <c>.weapon.json</c>.</summary>
    public static HeldWeapon Load(string modelFolder, string name)
    {
        var spec = WeaponSpec.Load(Path.Combine(modelFolder, name + ".weapon.json"));
        return Rigid(GlbLoader.Load(Path.Combine(modelFolder, spec.Model.EndsWith(".glb", StringComparison.Ordinal) ? spec.Model : spec.Model + ".glb")), spec);
    }

    /// <summary>
    /// Splits a soldier with a merged weapon (today's soldier_skinned) into the body without it and the weapon: the
    /// triangles whose three corners ride the <paramref name="spec"/>'s attach joint alone. The weapon keeps its
    /// vertices as they are (in the soldier's bind pose) and uses that joint's inverse bind, so with no hold offset it
    /// is skinned by exactly the matrix the merged soldier used.
    /// </summary>
    public static (Model Body, HeldWeapon Weapon) Split(Model soldier, WeaponSpec spec)
    {
        var skeleton = soldier.Skeleton ?? throw new AssetException(soldier.Path, "the soldier has no skin");
        var joint = Array.IndexOf(skeleton.Names, spec.Attach);
        if (joint < 0)
            throw new AssetException(soldier.Path, $"the soldier has no {spec.Attach} joint");
        var body = new List<ModelPart>();
        var weapon = new List<ModelPart>();
        foreach (var p in soldier.Lods[0].Parts)
        {
            bool Rides(uint v) => p.Skin![v].Joint0 == joint && p.Skin[v].Weights.X > 0.999f;
            var keep = new List<uint>();
            var take = new List<uint>();
            for (var t = 0; t + 2 < p.Indices.Length; t += 3)
                (Rides(p.Indices[t]) && Rides(p.Indices[t + 1]) && Rides(p.Indices[t + 2]) ? take : keep)
                    .AddRange([p.Indices[t], p.Indices[t + 1], p.Indices[t + 2]]);
            if (keep.Count >= 3)
                body.Add(p with { Indices = keep.ToArray() });
            if (take.Count >= 3)
                weapon.Add(Compact(p, take));
        }
        if (weapon.Count == 0)
            throw new AssetException(soldier.Path, $"no triangles ride the {spec.Attach} joint alone, so there is no weapon to split off");
        var bodyModel = new Model
        {
            Path = soldier.Path, Materials = soldier.Materials, Lods = [new ModelLod("LOD0", body)],
            BoundsMin = soldier.BoundsMin, BoundsMax = soldier.BoundsMax, Radius = soldier.Radius, Skeleton = skeleton,
        };
        var inverseBind = skeleton.InverseBind[joint];
        return (bodyModel, new HeldWeapon(spec, OneJoint(soldier, weapon, inverseBind), inverseBind));
    }

    /// <summary>A part with only the vertices <paramref name="indices"/> use, renumbered (order kept).</summary>
    private static ModelPart Compact(ModelPart p, List<uint> indices)
    {
        var map = new Dictionary<uint, uint>();
        var used = new List<uint>();
        var remapped = new uint[indices.Count];
        for (var i = 0; i < indices.Count; i++)
        {
            if (!map.TryGetValue(indices[i], out var n))
            {
                n = (uint)used.Count;
                map[indices[i]] = n;
                used.Add(indices[i]);
            }
            remapped[i] = n;
        }
        return new ModelPart(p.Material, used.Select(u => p.Vertices[u]).ToArray(), remapped, used.Select(u => p.Skin![u]).ToArray());
    }

    /// <summary>A one-joint skinned model of <paramref name="parts"/> (every vertex on joint 0, weight 1), whose joint's
    /// inverse bind is <paramref name="inverseBind"/>. The path is kept, so own texture sets are found by its name.</summary>
    private static Model OneJoint(Model source, IReadOnlyList<ModelPart> parts, Matrix4x4 inverseBind)
    {
        var rigid = new SkinVertex { Joint0 = 0, Weights = new Vector4(1f, 0f, 0f, 0f) };
        var skinned = parts.Select(p => new ModelPart(p.Material, p.Vertices, p.Indices, Enumerable.Repeat(rigid, p.Vertices.Length).ToArray())).ToList();
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        var radius = 0f;
        foreach (var v in skinned.SelectMany(p => p.Vertices))
        {
            min = Vector3.Min(min, v.Position);
            max = Vector3.Max(max, v.Position);
            radius = MathF.Max(radius, v.Position.Length());
        }
        return new Model
        {
            Path = source.Path, Materials = source.Materials, Lods = [new ModelLod("LOD0", skinned)],
            BoundsMin = min, BoundsMax = max, Radius = radius,
            Skeleton = new Skeleton([Ragdoll.RifleBone], [-1], [inverseBind]),
        };
    }
}
