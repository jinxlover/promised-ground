using System.Numerics;
using System.Text.Json;
using WinterLine.Assets;

namespace WinterLine.Scene;

/// <summary>Where each soldier pose touches the ground, in model space (x forward, y up), from
/// assets/models/soldier_contacts.json (written by tools/blender/build_soldier.py).</summary>
public sealed class SoldierContacts
{
    /// <summary>Points that touch the ground (within 2.5 cm of the lowest point).</summary>
    public IReadOnlyDictionary<string, Vector3[]> Poses { get; }
    /// <summary>Points within 10 cm of the ground (a prone body along its length): used to fit the slope.</summary>
    public IReadOnlyDictionary<string, Vector3[]> Support { get; }

    private SoldierContacts(Dictionary<string, Vector3[]> poses, Dictionary<string, Vector3[]> support)
    {
        Poses = poses;
        Support = support;
    }

    private static readonly Lazy<SoldierContacts> Shared = new(() => Load(Path.Combine(AssetFolder.Find(), "models", "soldier_contacts.json")));

    /// <summary>The contacts file next to the models (read once).</summary>
    public static SoldierContacts Default => Shared.Value;

    /// <summary>Reads a contacts file; a missing or damaged file throws <see cref="AssetException"/> naming it.</summary>
    public static SoldierContacts Load(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Dictionary<string, Vector3[]> Read(JsonElement table)
            {
                var result = new Dictionary<string, Vector3[]>();
                foreach (var pose in table.EnumerateObject())
                {
                    var points = pose.Value.EnumerateArray()
                        .Select(p => new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle())).ToArray();
                    if (points.Length == 0)
                        throw new InvalidDataException($"pose '{pose.Name}' has no contact points");
                    result[pose.Name] = points;
                }
                return result;
            }
            var poses = Read(doc.RootElement.GetProperty("poses"u8));
            var support = doc.RootElement.TryGetProperty("support"u8, out var s) ? Read(s) : poses;
            foreach (var name in poses.Keys.Where(n => !support.ContainsKey(n)).ToList())
                support[name] = poses[name];
            return new SoldierContacts(poses, support);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException
                                       or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        {
            throw new AssetException(path, e is FileNotFoundException or DirectoryNotFoundException ? "the file is missing" : e.Message);
        }
    }
}

/// <summary>
/// Puts vehicles and soldiers on the terrain so they rest on it: nothing floats above the ground and nothing sinks
/// further than a little way into the snow. Model conventions: front = +X, up = +Y, origin on the ground.
/// </summary>
public static class Grounding
{
    /// <summary>How far a soldier's lowest contact presses into the snow.</summary>
    public const float SoldierSink = 0.02f;
    /// <summary>How far the tank's tracks sit down in the snow.</summary>
    public const float TankSink = 0.05f;

    /// <summary>Track contact points of tank.glb in model space: the bottom run of each track under the road wheels
    /// (tools/blender/build_tank.py: wheels at x -1.95..1.95, tracks at z = +-1.3).</summary>
    public static readonly Vector3[] TankContacts = BuildTankContacts();

    private static Vector3[] BuildTankContacts()
    {
        var list = new List<Vector3>();
        foreach (var z in new[] { -1.3f, 1.3f })
        foreach (var dz in new[] { -0.2f, 0.2f })
            for (var x = -2.2f; x <= 2.21f; x += 0.55f)
                list.Add(new Vector3(x, 0f, z + dz));
        return list.ToArray();
    }

    /// <summary>Yaw (about +Y) that turns model +X toward the given ground-plane direction (x, z).</summary>
    public static float YawToward(Vector2 direction) => MathF.Atan2(-direction.Y, direction.X);

    /// <summary>
    /// Places a model so its contact points rest on the terrain: optionally tilted to the plane that best fits the
    /// ground under the contacts, then lifted or lowered until no contact is above the ground: the contact over the
    /// lowest-lying ground sits <paramref name="sink"/> into the snow, the others a little deeper where the ground
    /// rises under them (by how much the ground departs from the fitted plane). Nothing floats.
    /// </summary>
    public static Matrix4x4 Place(Func<float, float, float> height, Vector2 position, float yaw, IReadOnlyList<Vector3> contacts,
        bool followSlope, float sink, IReadOnlyList<Vector3>? fitPoints = null)
    {
        var fit = fitPoints ?? contacts;
        var rotation = Matrix4x4.CreateRotationY(yaw);
        if (followSlope)
        {
            // Fit the ground plane y = a x + b z + c under the contacts (least squares), then tilt the model's up to it.
            double sxx = 0, sxz = 0, szz = 0, sx = 0, sz = 0, sxy = 0, szy = 0, sy = 0;
            var n = fit.Count;
            foreach (var c in fit)
            {
                var w = Vector3.Transform(c, rotation);
                var px = position.X + w.X;
                var pz = position.Y + w.Z;
                var y = height(px, pz);
                var dx = w.X;
                var dz = w.Z;
                sxx += dx * dx; sxz += dx * dz; szz += dz * dz; sx += dx; sz += dz;
                sxy += dx * y; szy += dz * y; sy += y;
            }
            // Centre the sums so the plane fit is well conditioned.
            var mx = sx / n;
            var mz = sz / n;
            var my = sy / n;
            var cxx = sxx / n - mx * mx;
            var cxz = sxz / n - mx * mz;
            var czz = szz / n - mz * mz;
            var cxy = sxy / n - mx * my;
            var czy = szy / n - mz * my;
            var det = cxx * czz - cxz * cxz;
            if (Math.Abs(det) > 1e-9)
            {
                var a = (cxy * czz - czy * cxz) / det;
                var b = (czy * cxx - cxy * cxz) / det;
                var up = Vector3.Normalize(new Vector3((float)-a, 1f, (float)-b));
                var axis = Vector3.Cross(Vector3.UnitY, up);
                if (axis.LengthSquared() > 1e-10)
                    rotation *= Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(up.Y, -1f, 1f)));
            }
        }

        var lift = float.PositiveInfinity;
        foreach (var c in contacts)
        {
            var w = Vector3.Transform(c, rotation);
            var ground = height(position.X + w.X, position.Y + w.Z);
            lift = MathF.Min(lift, ground - w.Y);
        }
        return rotation * Matrix4x4.CreateTranslation(position.X, lift - sink, position.Y);
    }

    /// <summary>For each contact: its height above the terrain once placed (negative = pressed into the snow).</summary>
    public static float[] ContactHeights(Func<float, float, float> height, Matrix4x4 transform, IReadOnlyList<Vector3> contacts) =>
        contacts.Select(c =>
        {
            var w = Vector3.Transform(c, transform);
            return w.Y - height(w.X, w.Z);
        }).ToArray();
}

/// <summary>One soldier in the look test: pose, faction ("a" attackers in dark green, "b" defenders in grey-blue
/// and tan), where he stands and which way he faces.</summary>
public sealed record SoldierSpot(string Pose, string Faction, Vector2 Position, float Yaw)
{
    public string Model => Faction == "b" ? $"soldier_{Pose}_b" : $"soldier_{Pose}";
}

/// <summary>The look test's vehicle and squads, laid out after screenshot 1.</summary>
public static class LookTestUnits
{
    public static readonly string[] Poses = ["run", "kneel_aim", "prone", "crouch_walk"];

    /// <summary>Tank centre and heading: on its own ruts, stopped with the ruts' end under its front.</summary>
    public static (Vector2 Centre, Vector2 Heading) TankStop(Terrain terrain)
    {
        var path = terrain.RutPath;
        // Walk back 2.6 m from the end of the ruts: the ruts then end under the front of the hull.
        var back = 2.6f;
        var i = path.Count - 1;
        while (i > 0 && back > 0f)
        {
            back -= Vector2.Distance(path[i], path[i - 1]);
            i--;
        }
        var heading = Vector2.Normalize(path[Math.Min(i + 2, path.Count - 1)] - path[Math.Max(i - 2, 0)]);
        return (path[i], heading);
    }

    /// <summary>
    /// The attackers spread over the open field west of the trench (faction a, facing east toward it, a few round
    /// the tank), and the defenders at the pit and along the main trench (faction b, facing west). Spots that land
    /// on scenery, in a trench or crater, or on too steep ground are nudged to the nearest free place.
    /// </summary>
    public static List<SoldierSpot> Squads(Terrain terrain, SoldierContacts contacts, Func<Vector2, float, bool> free, int seed)
    {
        var rng = new Random(seed * 7907 + 3);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var spots = new List<SoldierSpot>();
        var (tank, heading) = TankStop(terrain);
        var tankYaw = Grounding.YawToward(heading);
        var east = 0f;
        var west = MathF.PI;

        // (pose, faction, position, yaw). Positions in metres; the tank group is relative to the tank.
        var side = new Vector2(heading.Y, -heading.X);   // to the tank's right
        var plan = new List<(string Pose, string Faction, Vector2 P, float Yaw)>
        {
            // Round the tank: one kneeling at its front corner, one moving up behind it, one prone beside it.
            ("kneel_aim", "a", tank + heading * 4.4f + side * 1.6f, tankYaw - 0.15f),
            ("crouch_walk", "a", tank - heading * 4.6f + side * 0.6f, tankYaw + 0.2f),
            ("prone", "a", tank + heading * 1.0f + side * 3.4f, tankYaw - 0.35f),
            ("run", "a", tank - heading * 2.0f - side * 3.2f, tankYaw + 0.1f),
            // Spread over the field toward the lower left, running and stopping in short rushes.
            ("run", "a", new(-12.5f, -4.5f), east + 0.25f),
            ("prone", "a", new(-19.5f, -1.5f), east + 0.1f),
            ("kneel_aim", "a", new(-9.5f, 2.5f), east - 0.1f),
            ("run", "a", new(-16.5f, 4.5f), east + 0.35f),
            ("crouch_walk", "a", new(-21.5f, 8.5f), east + 0.2f),
            ("run", "a", new(-13f, 11f), east + 0.05f),
            ("prone", "a", new(-8.5f, 9f), east - 0.2f),
            ("run", "a", new(-19f, 15.5f), east + 0.3f),
            ("crouch_walk", "a", new(-11.5f, 18f), east + 0.15f),
            ("kneel_aim", "a", new(-23.5f, 20.5f), east + 0.2f),
            ("run", "a", new(-15.5f, 24f), east + 0.25f),
            // Defenders at the pit and the main trench (in the extreme view's frame).
            ("kneel_aim", "b", new(6.6f, 0.35f), west + 0.15f),
            ("prone", "b", new(7.4f, -6.6f), west - 0.25f),
            ("crouch_walk", "b", new(6.9f, -4.5f), west + 0.5f),
            ("run", "b", new(13.6f, -6.4f), west - 0.6f),
        };
        foreach (var (pose, faction, p0, yaw0) in plan)
        {
            var yaw = yaw0 + R(-0.08f, 0.08f);
            var p = p0;
            // Nudge outward on a spiral until the whole footprint is clear of scenery, trenches, craters and rough ground.
            for (var k = 0; k < 160 && !Suitable(terrain, p, yaw, contacts.Support[pose], free); k++)
            {
                var a = k * 2.399963f;
                p = p0 + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (0.2f + 0.08f * k);
            }
            spots.Add(new SoldierSpot(pose, faction, p, yaw));
        }
        return spots;
    }

    /// <summary>Whether a soldier with these ground contacts may be at p facing yaw: his middle well back from any
    /// trench and clear of scenery (the caller's <paramref name="free"/> check), every contact off the trench lips,
    /// out of craters and clear of scenery, on ground that is not too uneven under him.</summary>
    public static bool Suitable(Terrain terrain, Vector2 p, float yaw, IReadOnlyList<Vector3> contacts, Func<Vector2, float, bool> free)
    {
        if (terrain.DistanceToTrench(p.X, p.Y) < Terrain.TrenchTopHalfWidth + 0.95f || !free(p, 0.45f))
            return false;
        var rotation = Matrix4x4.CreateRotationY(yaw);
        var lo = float.MaxValue;
        var hi = float.MinValue;
        foreach (var c in contacts)
        {
            var w = Vector3.Transform(c, rotation);
            var q = p + new Vector2(w.X, w.Z);
            if (terrain.DistanceToTrench(q.X, q.Y) < Terrain.TrenchTopHalfWidth + 0.3f || !free(q, 0.3f))
                return false;
            foreach (var (centre, r) in terrain.Craters)
                if (Vector2.Distance(centre, q) < r * 1.3f)
                    return false;
            var h = terrain.Height(q.X, q.Y);
            lo = MathF.Min(lo, h);
            hi = MathF.Max(hi, h);
        }
        return hi - lo < 0.2f;
    }
}

/// <summary>
/// Kit variants of the skinned soldier, made in memory from soldier_skinned[_b].glb: the same skeleton, bind and mesh
/// (so every clip fits unchanged), with kit parts left off (assault pack, bedroll, pouches) and other colours for the
/// helmet cover, face mask, smock, trousers, vest and gloves. Per soldier, the instance params add tone, snow and mud
/// on top (<see cref="InstanceParams"/>). Also the distance LOD, a vertex-clustered copy for soldiers far away.
/// </summary>
public static class SoldierKit
{
    private sealed record Kit(string[] Drop, (string Material, Vector3 Tint)[] Tints);

    // Linear tints (the cloth texture is about 0.7 linear, so 0.8 reads as off-white snow kit).
    private static readonly Vector3 SnowWhite = new(0.80f, 0.81f, 0.79f);
    private static readonly Vector3 Black = new(0.035f, 0.035f, 0.035f);

    private static readonly Kit[] FactionA =
    [
        new([], []),
        new(["cloth.pack", "cloth.roll"], [("cloth.helmet", SnowWhite), ("cloth.gaiter", new(0.42f, 0.42f, 0.40f))]),
        new([], [("cloth.jacket", SnowWhite), ("cloth.helmet", SnowWhite), ("cloth.gaiter", new(0.62f, 0.62f, 0.60f))]),
        new(["cloth.pouch"], [("cloth.gaiter", new(0.24f, 0.15f, 0.085f)), ("leather.gloves", Black), ("cloth.helmet", new(0.085f, 0.095f, 0.055f))]),
        new(["cloth.roll"], [("cloth.vest", new(0.36f, 0.28f, 0.16f)), ("cloth.pouch", new(0.34f, 0.27f, 0.155f)), ("cloth.gaiter", new(0.30f, 0.30f, 0.30f))]),
        new(["cloth.pack", "cloth.roll"], [("cloth.trousers", new(0.70f, 0.71f, 0.69f)), ("cloth.helmet", SnowWhite), ("cloth.gaiter", Black), ("leather.gloves", new(0.45f, 0.44f, 0.40f))]),
    ];

    private static readonly Kit[] FactionB =
    [
        new([], []),
        new(["cloth.pack", "cloth.roll"], [("cloth.helmet", SnowWhite), ("cloth.gaiter", Black)]),
        new([], [("cloth.jacket", SnowWhite), ("cloth.helmet", SnowWhite), ("cloth.gaiter", new(0.55f, 0.55f, 0.53f))]),
        new(["cloth.pouch"], [("cloth.helmet", new(0.15f, 0.17f, 0.10f)), ("cloth.gaiter", new(0.24f, 0.15f, 0.085f)), ("leather.gloves", new(0.30f, 0.22f, 0.13f))]),
        new(["cloth.roll"], [("cloth.jacket", new(0.16f, 0.17f, 0.19f)), ("cloth.trousers", new(0.15f, 0.16f, 0.18f)), ("cloth.gaiter", Black)]),
        new(["cloth.pack", "cloth.roll"], [("cloth.trousers", new(0.70f, 0.71f, 0.69f)), ("cloth.gaiter", new(0.30f, 0.34f, 0.40f)), ("leather.gloves", new(0.20f, 0.18f, 0.14f))]),
    ];

    /// <summary>The kit variants of one faction's skinned soldier (variant 0 is the glb as built).</summary>
    public static IReadOnlyList<Model> Variants(Model soldier)
    {
        var kits = soldier.Name.EndsWith("_b", StringComparison.Ordinal) ? FactionB : FactionA;
        return kits.Select(kit =>
        {
            var materials = soldier.Materials.Select(m =>
                kit.Tints.FirstOrDefault(t => t.Material == m.Name) is { Material: not null } t
                    ? m with { BaseColor = new Vector4(t.Tint, m.BaseColor.W) }
                    : m).ToList();
            var parts = soldier.Lods[0].Parts.Where(p => !kit.Drop.Contains(soldier.Materials[p.Material].Name)).ToList();
            return new Model
            {
                Path = soldier.Path, Materials = materials, Lods = [new ModelLod("LOD0", parts)],
                BoundsMin = soldier.BoundsMin, BoundsMax = soldier.BoundsMax, Radius = soldier.Radius, Skeleton = soldier.Skeleton,
            };
        }).ToList();
    }

    /// <summary>
    /// The far LOD: per part, vertices merged on a <paramref name="cell"/> grid in the bind pose (one vertex kept per cell
    /// and facing, so the thin layers of kit over the body stay apart), triangles that collapse dropped.
    /// </summary>
    public static Model DistanceLod(Model soldier, float cell = 0.045f)
    {
        var parts = new List<ModelPart>();
        foreach (var part in soldier.Lods[0].Parts)
        {
            var cells = new Dictionary<(int, int, int, int), uint>();
            var vertices = new List<MeshVertex>();
            var skin = new List<SkinVertex>();
            var remap = new uint[part.Vertices.Length];
            for (var i = 0; i < part.Vertices.Length; i++)
            {
                var v = part.Vertices[i];
                var n = v.Normal;
                var a = Vector3.Abs(n);
                var facing = a.X >= a.Y && a.X >= a.Z ? (n.X > 0 ? 0 : 1) : a.Y >= a.Z ? (n.Y > 0 ? 2 : 3) : (n.Z > 0 ? 4 : 5);
                var key = ((int)MathF.Floor(v.Position.X / cell), (int)MathF.Floor(v.Position.Y / cell), (int)MathF.Floor(v.Position.Z / cell), facing);
                if (!cells.TryGetValue(key, out var index))
                {
                    index = (uint)vertices.Count;
                    cells[key] = index;
                    vertices.Add(v);
                    skin.Add(part.Skin![i]);
                }
                remap[i] = index;
            }
            var indices = new List<uint>();
            for (var t = 0; t + 2 < part.Indices.Length; t += 3)
            {
                uint a = remap[part.Indices[t]], b = remap[part.Indices[t + 1]], c = remap[part.Indices[t + 2]];
                if (a != b && b != c && a != c)
                    indices.AddRange([a, b, c]);
            }
            if (indices.Count >= 3)
                parts.Add(new ModelPart(part.Material, vertices.ToArray(), indices.ToArray(), skin.ToArray()));
        }
        return new Model
        {
            Path = soldier.Path, Materials = soldier.Materials, Lods = [new ModelLod("LOD0", parts)],
            BoundsMin = soldier.BoundsMin, BoundsMax = soldier.BoundsMax, Radius = soldier.Radius, Skeleton = soldier.Skeleton,
        };
    }

    /// <summary>Per-soldier instance params from his id: x tone (0..1, also shifts the snow and dirt patterns), y snow
    /// (some carry more from lying in it), z camera fade (1), w mud and grime (0..1).</summary>
    public static Vector4 InstanceParams(int id)
    {
        static float H(int id, int salt)
        {
            var h = (uint)(id * 73856093) ^ (uint)(salt * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return (h & 0xffffff) / (float)0x1000000;
        }
        return new Vector4(H(id, 1), -0.05f + 0.3f * H(id, 2), 1f, H(id, 3));
    }
}
