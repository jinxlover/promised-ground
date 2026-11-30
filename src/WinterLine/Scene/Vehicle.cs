using System.Numerics;
using System.Text.Json;
using WinterLine.Anim;
using WinterLine.Assets;

namespace WinterLine.Scene;

/// <summary>A collision box of a vehicle part, in that part's (node's) own frame: centre, half sizes, rotation.</summary>
public sealed record VehicleBox(string Node, Vector3 Centre, Vector3 Half, Quaternion Rotation);

/// <summary>One track loop of a tracked vehicle (from the sidecar): the side ("L" or "R"), its lateral position z,
/// the loop through the link centres in the side plane (x forward, y up), and its links (Link_&lt;side&gt;&lt;k&gt;, the
/// k-th centred at arc length (k + 0.5) * <see cref="Pitch"/> along the loop at rest).</summary>
public sealed record TrackLoop(string Side, float Z, float Pitch, int Links, float Length, Vector2[] Loop)
{
    /// <summary>Point and direction angle (radians, in the x-y side plane) at arc length <paramref name="s"/>, wrapped
    /// round the loop. Straight segments between loop points, as the Blender script placed the links.</summary>
    public (Vector2 Point, float Angle) At(float s)
    {
        s %= Length;
        if (s < 0f)
            s += Length;
        var n = Loop.Length;
        for (var i = 0; i < n; i++)
        {
            var a = Loop[i];
            var b = Loop[(i + 1) % n];
            var seg = Vector2.Distance(a, b);
            if (s <= seg || i == n - 1)
            {
                var d = b - a;
                return (a + d * MathF.Min(s / MathF.Max(seg, 1e-9f), 1f), MathF.Atan2(d.Y, d.X));
            }
            s -= seg;
        }
        return (Loop[0], 0f);
    }
}

/// <summary>
/// What a vehicle model needs besides its meshes, from <c>assets/models/&lt;name&gt;.vehicle.json</c> (written by its
/// Blender script): tracked or wheeled, how far it sits into the snow, ground contacts, each turning wheel's radius and
/// side, steering wheels, track loops, the turret and gun nodes, the muzzle (gun frame), exhausts (hull frame) and the
/// collision boxes ragdolls hit. A missing or damaged file is an <see cref="AssetException"/> naming it.
/// </summary>
public sealed class VehicleSpec
{
    public required string Kind { get; init; }
    public float Sink { get; init; }
    public required Vector3[] Contacts { get; init; }
    public required IReadOnlyDictionary<string, float> Wheels { get; init; }
    public required IReadOnlyDictionary<string, string> WheelSide { get; init; }
    /// <summary>Steering share per wheel (1 = the full steering angle; absent = does not steer).</summary>
    public IReadOnlyDictionary<string, float> Steer { get; init; } = new Dictionary<string, float>();
    public float Wheelbase { get; init; }
    public IReadOnlyList<TrackLoop> Tracks { get; init; } = [];
    public string Turret { get; init; } = "Turret";
    public string Gun { get; init; } = "Gun";
    public Vector3 Muzzle { get; init; }
    /// <summary>The coaxial machine gun's muzzle (gun frame), when the vehicle has one.</summary>
    public Vector3? Coax { get; init; }
    public Vector3[] Exhausts { get; init; } = [];
    public Vector3 ExhaustDirection { get; init; } = Vector3.UnitY;
    public required IReadOnlyList<VehicleBox> Collision { get; init; }

    /// <summary>Distance between the left and right ground lines (track or wheel centres).</summary>
    public float Gauge => Contacts.Length == 0 ? 2.6f
        : (Contacts.Where(c => c.Z > 0f).DefaultIfEmpty(Vector3.Zero).Average(c => c.Z) - Contacts.Where(c => c.Z < 0f).DefaultIfEmpty(Vector3.Zero).Average(c => c.Z));

    public static VehicleSpec Load(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var r = doc.RootElement;
            static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
            Dictionary<string, T> Map<T>(string name, Func<JsonElement, T> read) =>
                r.TryGetProperty(name, out var m) ? m.EnumerateObject().ToDictionary(p => p.Name, p => read(p.Value)) : [];
            var boxes = r.GetProperty("collision"u8).EnumerateArray().Select(b =>
            {
                var q = b.GetProperty("rotation"u8);
                var box = new VehicleBox(b.GetProperty("node"u8).GetString()!, V(b.GetProperty("centre"u8)), V(b.GetProperty("half"u8)),
                    Quaternion.Normalize(new Quaternion(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle())));
                if (!(box.Half.X > 0f && box.Half.Y > 0f && box.Half.Z > 0f))
                    throw new InvalidDataException($"collision box on {box.Node} has a size that is not positive");
                return box;
            }).ToList();
            var tracks = r.TryGetProperty("tracks"u8, out var t)
                ? t.EnumerateArray().Select(x => new TrackLoop(x.GetProperty("side"u8).GetString()!, x.GetProperty("z"u8).GetSingle(),
                    x.GetProperty("pitch"u8).GetSingle(), x.GetProperty("links"u8).GetInt32(), x.GetProperty("length"u8).GetSingle(),
                    x.GetProperty("loop"u8).EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray())).ToList()
                : [];
            var wheels = Map("wheels", e => e.GetSingle());
            if (wheels.Values.Any(w => !(w > 0f)))
                throw new InvalidDataException("a wheel radius is not positive");
            var contacts = r.GetProperty("contacts"u8).EnumerateArray().Select(V).ToArray();
            if (contacts.Length < 3)
                throw new InvalidDataException("fewer than three ground contacts");
            return new VehicleSpec
            {
                Kind = r.GetProperty("kind"u8).GetString()!,
                Sink = r.TryGetProperty("sink"u8, out var sink) ? sink.GetSingle() : 0f,
                Contacts = contacts,
                Wheels = wheels,
                WheelSide = Map("wheel_side", e => e.GetString()!),
                Steer = Map("steer", e => e.GetSingle()),
                Wheelbase = r.TryGetProperty("wheelbase"u8, out var wb) ? wb.GetSingle() : 0f,
                Tracks = tracks,
                Turret = r.TryGetProperty("turret"u8, out var tu) ? tu.GetString()! : "Turret",
                Gun = r.TryGetProperty("gun"u8, out var gu) ? gu.GetString()! : "Gun",
                Muzzle = r.TryGetProperty("muzzle"u8, out var mz) ? V(mz) : Vector3.Zero,
                Coax = r.TryGetProperty("coax"u8, out var cx) ? V(cx) : null,
                Exhausts = r.TryGetProperty("exhaust"u8, out var ex) ? ex.EnumerateArray().Select(V).ToArray() : [],
                ExhaustDirection = r.TryGetProperty("exhaust_dir"u8, out var ed) ? Vector3.Normalize(V(ed)) : Vector3.UnitY,
                Collision = boxes,
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException
                                       or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        {
            throw new AssetException(path, e is FileNotFoundException or DirectoryNotFoundException ? "the file is missing" : e.Message, e);
        }
    }
}

/// <summary>
/// A vehicle model as a rigid rig (task 5): every node under LOD0 (hull, turret, gun, wheels, track links, ramp,
/// hatches, markers) is a joint, and every vertex is bound with weight 1 to its own node, so the vehicle draws
/// through <see cref="Render.SkinnedMeshPass"/> (velocity for TAA, shadows, culling) and any part can be given its
/// own pose: turning wheels, running links, a recoiling gun, an opening ramp, a part torn off and flying away.
/// <see cref="Pose"/> turns a <see cref="TankState"/> into joint matrices in the vehicle's model frame.
/// </summary>
public sealed class VehicleRig
{
    public Model Source { get; }
    public VehicleSpec Spec { get; }
    /// <summary>The skinned model drawn (one joint per node).</summary>
    public Model Skinned { get; }
    public Skeleton Skeleton => Skinned.Skeleton!;
    /// <summary>Each joint's bind (rest) matrix in the model frame.</summary>
    public Matrix4x4[] Bind { get; }
    private readonly Matrix4x4[] _local;
    private readonly int _hull, _turret, _gun;
    private readonly (int Joint, float Radius, string Side, float Steer)[] _wheels;
    private readonly (int Joint, TrackLoop Loop, float RestAt, float RestAngle, Vector2 RestPoint)[] _links;

    /// <summary>Centre and radius of a sphere round the model origin holding the whole vehicle (culling).</summary>
    public Vector3 CullCentre { get; }
    public float CullRadius { get; }

    public VehicleRig(Model model, VehicleSpec spec)
    {
        Source = model;
        Spec = spec;
        var root = model.NodeIndex("LOD0");
        if (root < 0)
            throw new AssetException(model.Path, "the vehicle has no LOD0 node");
        // Joints: LOD0's descendants, parents first (Model.Nodes is already in walk order).
        var joints = new List<int>();
        var jointOf = new Dictionary<int, int>();
        for (var i = 0; i < model.Nodes.Count; i++)
        {
            var p = model.Nodes[i].Parent;
            if (p == root || (p >= 0 && jointOf.ContainsKey(p)))
            {
                jointOf[i] = joints.Count;
                joints.Add(i);
            }
        }
        var n = joints.Count;
        var names = joints.Select(i => model.Nodes[i].Name).ToArray();
        var parents = joints.Select(i => jointOf.TryGetValue(model.Nodes[i].Parent, out var pj) ? pj : -1).ToArray();
        _local = joints.Select(i => model.Nodes[i].Local).ToArray();
        Bind = new Matrix4x4[n];
        for (var j = 0; j < n; j++)
            Bind[j] = parents[j] < 0 ? _local[j] : _local[j] * Bind[parents[j]];
        var inverse = Bind.Select(b => Matrix4x4.Invert(b, out var inv) ? inv
            : throw new AssetException(model.Path, "a node transform cannot be inverted")).ToArray();

        // Every node's meshes moved into the model frame, bound to their node; merged by material.
        var byMaterial = new SortedDictionary<int, (List<MeshVertex> V, List<uint> I, List<SkinVertex> S)>();
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var j = 0; j < n; j++)
        {
            var bind = Bind[j];
            Matrix4x4.Invert(bind, out var inv);
            var normalMatrix = Matrix4x4.Transpose(inv);
            foreach (var part in model.Nodes[joints[j]].Parts)
            {
                if (!byMaterial.TryGetValue(part.Material, out var bucket))
                    byMaterial[part.Material] = bucket = ([], [], []);
                var start = (uint)bucket.V.Count;
                foreach (var v in part.Vertices)
                {
                    var moved = v;
                    moved.Position = Vector3.Transform(v.Position, bind);
                    moved.Normal = Vector3.Normalize(Vector3.TransformNormal(v.Normal, normalMatrix));
                    var t = Vector3.TransformNormal(new Vector3(v.Tangent.X, v.Tangent.Y, v.Tangent.Z), bind);
                    moved.Tangent = new Vector4(t.LengthSquared() > 1e-12f ? Vector3.Normalize(t) : Vector3.UnitX, v.Tangent.W);
                    bucket.V.Add(moved);
                    bucket.S.Add(new SkinVertex { Joint0 = (ushort)j, Weights = new Vector4(1f, 0f, 0f, 0f) });
                    min = Vector3.Min(min, moved.Position);
                    max = Vector3.Max(max, moved.Position);
                }
                bucket.I.AddRange(part.Indices.Select(i => i + start));
            }
        }
        if (byMaterial.Count == 0)
            throw new AssetException(model.Path, "the vehicle's nodes hold no meshes");
        var parts = byMaterial.Select(kv => new ModelPart(kv.Key, kv.Value.V.ToArray(), kv.Value.I.ToArray(), kv.Value.S.ToArray())).ToList();
        Skinned = new Model
        {
            Path = model.Path, Materials = model.Materials, Lods = [new ModelLod("LOD0", parts)], BoundsMin = min, BoundsMax = max,
            Radius = MathF.Max(min.Length(), max.Length()), Skeleton = new Skeleton(names, parents, inverse), Nodes = model.Nodes,
        };
        CullCentre = (min + max) / 2f;
        CullRadius = Vector3.Distance(min, max) / 2f + 0.3f;

        int Joint(string name, bool required)
        {
            var j = Array.IndexOf(names, name);
            if (j < 0 && required)
                throw new AssetException(model.Path, $"the vehicle has no node {name}");
            return j;
        }
        _hull = Joint("Hull", true);
        _turret = Joint(spec.Turret, false);
        _gun = Joint(spec.Gun, false);
        _wheels = spec.Wheels.Select(w => (Joint(w.Key, true), w.Value, spec.WheelSide.GetValueOrDefault(w.Key, "L"),
            spec.Steer.GetValueOrDefault(w.Key, 0f))).ToArray();
        var links = new List<(int, TrackLoop, float, float, Vector2)>();
        foreach (var loop in spec.Tracks)
            for (var k = 0; k < loop.Links; k++)
            {
                var j = Joint($"Link_{loop.Side}{k}", true);
                var rest = (k + 0.5f) * loop.Pitch;
                var (point, angle) = loop.At(rest);
                links.Add((j, loop, rest, angle, point));
            }
        _links = links.ToArray();
        foreach (var box in spec.Collision)
            Joint(box.Node, true);
    }

    public int JointCount => Bind.Length;
    public int JointIndex(string name) => Array.IndexOf(Skeleton.Names, name);

    /// <summary>
    /// Every joint's matrix in the vehicle's model frame (the frame of <see cref="TankState.Chassis"/>) for a state:
    /// the hull rocked on its suspension, the turret turned about its pivot, the gun raised about its trunnions and
    /// recoiled along its barrel, wheels turned by the distance their side has run (front wheels steered), each track
    /// link moved round its loop by its side's track offset; <see cref="TankState.Parts"/> override any joint.
    /// </summary>
    public void Pose(TankState state, Span<Matrix4x4> joints)
    {
        if (joints.Length < Bind.Length)
            throw new ArgumentException("too few joint matrices", nameof(joints));
        var parents = Skeleton.Parents;
        Matrix4x4.Invert(state.Chassis, out var toChassis);
        var rock = state.Hull * toChassis;
        for (var j = 0; j < Bind.Length; j++)
        {
            var l = _local[j];
            if (j == _hull)
                l = l * rock;
            else if (j == _turret)
                l = Matrix4x4.CreateRotationY(state.TurretYaw) * l;
            else if (j == _gun)
                l = Matrix4x4.CreateTranslation(-state.Recoil, 0f, 0f) * Matrix4x4.CreateRotationZ(state.GunPitch) * l;
            joints[j] = parents[j] < 0 ? l : l * joints[parents[j]];
        }
        foreach (var (j, radius, side, steer) in _wheels)
        {
            var distance = side == "R" ? state.TrackOffsetR : state.TrackOffsetL;
            var spin = Matrix4x4.CreateRotationZ(-distance / radius);
            var turn = steer != 0f ? Matrix4x4.CreateRotationY(state.Steer * steer) : Matrix4x4.Identity;
            var l = spin * turn * _local[j];
            joints[j] = parents[j] < 0 ? l : l * joints[parents[j]];
        }
        foreach (var (j, loop, rest, restAngle, _) in _links)
        {
            var offset = loop.Side == "R" ? state.TrackOffsetR : state.TrackOffsetL;
            var (point, angle) = loop.At(rest - offset); // the bottom run stays on the ground: links run backward round the loop
            // The link's node sits at its rest centre with no rotation; turn it by the change of direction and move it.
            var l = Matrix4x4.CreateRotationZ(angle - restAngle) * Matrix4x4.CreateTranslation(point.X, point.Y, loop.Z);
            var parent = parents[j];
            if (parent >= 0)
            {
                Matrix4x4.Invert(Bind[parent], out var inv);
                l = l * inv * joints[parent];
            }
            joints[j] = l;
        }
        if (state.Parts is { } overrides)
            foreach (var (name, m) in overrides)
                if (JointIndex(name) is var j and >= 0)
                    joints[j] = m;
    }

    /// <summary>Skinning matrices (inverse bind times joint) for <see cref="Render.SkinnedMeshPass"/>.</summary>
    public void SkinMatrices(TankState state, Span<Matrix4x4> joints, Span<Matrix4x4> palette)
    {
        Pose(state, joints);
        var inverse = Skeleton.InverseBind;
        for (var j = 0; j < Bind.Length; j++)
            palette[j] = inverse[j] * joints[j];
    }

    /// <summary>World matrix of one joint for a state (its model matrix times the chassis).</summary>
    public Matrix4x4 JointWorld(TankState state, string name)
    {
        Span<Matrix4x4> joints = new Matrix4x4[Bind.Length];
        Pose(state, joints);
        return joints[JointIndex(name)] * state.Chassis;
    }

    /// <summary>The muzzle in the world for a state.</summary>
    public Vector3 MuzzleWorld(TankState state) => Vector3.Transform(Spec.Muzzle, JointWorld(state, Spec.Gun));

    /// <summary>The coaxial machine gun's muzzle in the world for a state (the main muzzle if the vehicle has none).</summary>
    public Vector3 CoaxWorld(TankState state) => Vector3.Transform(Spec.Coax ?? Spec.Muzzle, JointWorld(state, Spec.Gun));
}

/// <summary>
/// A vehicle as ragdoll obstacles (task 5): one kinematic body per node that has collision boxes (hull, turret, gun,
/// ramp, hatches), each following its node over the vehicle's script. <see cref="Obstacles"/> makes a fresh set (each
/// with its own cache of the last pose asked for, so one fall's bake evaluates the vehicle once per step), safe to
/// call from several baking threads at once. Times are scene seconds; poses are world matrices.
/// </summary>
public sealed class VehicleObstacleSource(VehicleRig rig, TankScript script, Func<float, float, float> height)
{
    public VehicleRig Rig { get; } = rig;
    public TankScript Script { get; } = script;
    public Func<float, float, float> Height { get; } = height;
    /// <summary>Scene time after which the vehicle no longer moves.</summary>
    public float StillAfter { get; } = TankDrive.StillAfter(script);

    public IReadOnlyList<Anim.RagdollObstacle> Obstacles()
    {
        var joints = new Matrix4x4[Rig.JointCount];
        var cachedTime = float.NaN;
        var chassis = Matrix4x4.Identity;
        Matrix4x4 World(int joint, float time)
        {
            if (time != cachedTime)
            {
                var state = TankDrive.At(Script, time, Height);
                Rig.Pose(state, joints);
                chassis = state.Chassis;
                cachedTime = time;
            }
            return joints[joint] * chassis;
        }
        return Rig.Spec.Collision.GroupBy(b => b.Node).Select(g =>
        {
            var joint = Rig.JointIndex(g.Key);
            var boxes = g.Select(b => new Anim.ObstacleBox(b.Centre, b.Half, b.Rotation)).ToList();
            return new Anim.RagdollObstacle($"{Rig.Source.Name}.{g.Key}", boxes, t => World(joint, t), MovesUntil: StillAfter);
        }).ToList();
    }
}
