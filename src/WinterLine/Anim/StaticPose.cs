using System.Numerics;
using System.Text.Json.Nodes;
using WinterLine.Assets;

namespace WinterLine.Anim;

/// <summary>
/// A hand-authored still pose (<c>assets/anim/poses/&lt;name&gt;.json</c>) on the shipped soldier skeleton, loaded as a
/// one-frame <see cref="AnimClip"/> that does not loop, so it plays and blends like any clip (ClipLibrary finds it by
/// name when there is no .wlanim). It is data, not a clip export. Format:
/// <code>
/// { "base": "rest" | { "clip": "idle_ready", "seconds": 0 },
///   "root": [x, y, z],                       // hips (bone 0) position, model space; default: the base's
///   "turns": [ { "joint": "LeftUpLeg", "axis": [0, 0, 1], "deg": 90 }, ... ],
///   "seat": { "height": 0.45, "front": 0.12, "back": -0.30, "half_width": 0.25 } }   // optional
/// </code>
/// Model space is the clips': metres, +Y up, the soldier faces +X, his right is +Z, origin on the ground under the hips.
/// Each turn rotates a joint (and so everything below it) about a model-space axis through the joint, applied in order
/// on the pose so far. <c>seat</c> describes the seat the pose is made for (top height and its front / back edges in
/// x): used by checks and <c>--inspect --pose</c>, ignored by the game.
/// </summary>
public static class StaticPose
{
    /// <summary>The seat box a pose declares: top at <see cref="Height"/>, from <see cref="Back"/> to <see cref="Front"/>
    /// in x, +-<see cref="HalfWidth"/> in z, down to the ground.</summary>
    public sealed record Seat(float Height, float Front, float Back, float HalfWidth);

    /// <summary>The folder of the pose files.</summary>
    public static string Folder => Path.Combine(AssetFolder.Find(), "anim", "poses");

    public static AnimClip Load(string path, Skeleton skeleton, Func<string, AnimClip> clips) => Load(path, skeleton, clips, out _);

    /// <summary>Reads a pose file; anything missing or malformed is an <see cref="AssetException"/> naming the file.</summary>
    public static AnimClip Load(string path, Skeleton skeleton, Func<string, AnimClip> clips, out Seat? seat)
    {
        JsonNode root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(path)) ?? throw new FormatException("it is empty");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new AssetException(path, e is FileNotFoundException or DirectoryNotFoundException ? "the file is missing" : $"the file could not be read ({e.Message})", e);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or FormatException)
        {
            throw new AssetException(path, $"the file is not valid JSON ({e.Message})", e);
        }
        try
        {
            return Build(Path.GetFileNameWithoutExtension(path), root, skeleton, clips, out seat);
        }
        catch (Exception e) when (e is FormatException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            throw new AssetException(path, e.Message, e);
        }
    }

    public static AnimClip Build(string name, JsonNode root, Skeleton skeleton, Func<string, AnimClip> clips, out Seat? seat)
    {
        var n = skeleton.Names.Length;
        var pose = new Pose(n);
        switch (root["base"])
        {
            case null:
            case JsonValue v when v.GetValue<string>() == "rest":
                pose = skeleton.RestPose();
                break;
            case JsonObject o:
                var clip = clips(o["clip"]?.GetValue<string>() ?? throw new FormatException("'base.clip' is missing"));
                if (clip.Bones.Length != n)
                    throw new FormatException($"base clip {clip.Name} has {clip.Bones.Length} bones, the skeleton {n}");
                Pose.Sample(clip, o["seconds"]?.GetValue<float>() ?? 0f, pose);
                break;
            default:
                throw new FormatException("'base' must be \"rest\" or { \"clip\": name, \"seconds\": s }");
        }
        if (root["root"] is { } r)
            pose.Root = Vec(r, "root");

        var rotation = new Quaternion[n];
        var position = new Vector3[n];
        var turns = root["turns"] as JsonArray ?? [];
        foreach (var t in turns)
        {
            var joint = t?["joint"]?.GetValue<string>() ?? throw new FormatException("a turn has no 'joint'");
            var j = Array.IndexOf(skeleton.Names, joint);
            if (j < 0)
                throw new FormatException($"a turn names joint '{joint}', which the skeleton does not have");
            var axis = Vec(t["axis"], $"{joint} axis");
            if (axis.LengthSquared() < 1e-8f)
                throw new FormatException($"the turn of {joint} has a zero axis");
            var deg = t["deg"]?.GetValue<float>() ?? throw new FormatException($"the turn of {joint} has no 'deg'");
            Ragdoll.WorldJoints(skeleton, pose, rotation, position);
            var turned = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), deg * MathF.PI / 180f) * rotation[j]);
            var parent = skeleton.Parents[j];
            pose.Local[j] = parent < 0 ? turned : Quaternion.Normalize(Quaternion.Conjugate(rotation[parent]) * turned);
        }

        seat = root["seat"] is JsonObject s
            ? new Seat(Num(s["height"], "seat.height"), Num(s["front"], "seat.front"), Num(s["back"], "seat.back"), Num(s["half_width"], "seat.half_width"))
            : null;
        return new AnimClip(name, 30f, false, 1, skeleton.Names, [pose.Root], pose.Local) { Parents = skeleton.Parents };
    }

    private static float Num(JsonNode? n, string what) =>
        n?.GetValue<float>() is { } f && float.IsFinite(f) ? f : throw new FormatException($"'{what}' must be a number");

    private static Vector3 Vec(JsonNode? n, string what)
    {
        var a = n as JsonArray ?? throw new FormatException($"'{what}' must be [x, y, z]");
        if (a.Count != 3)
            throw new FormatException($"'{what}' must be [x, y, z]");
        var v = new Vector3(a[0]!.GetValue<float>(), a[1]!.GetValue<float>(), a[2]!.GetValue<float>());
        return float.IsFinite(v.X + v.Y + v.Z) ? v : throw new FormatException($"'{what}' is not finite");
    }

    /// <summary>The seat a pose file declares (null: none).</summary>
    public static Seat? SeatOf(string name)
    {
        var path = Path.Combine(Folder, name + ".json");
        Load(path, ShippedSkeleton, ClipLibrary.Get, out var seat);
        return seat;
    }

    private static readonly Lazy<Skeleton> Shipped = new(() =>
    {
        var path = Path.Combine(AssetFolder.Find(), "models", "soldier_skinned.glb");
        return GlbLoader.Load(path).Skeleton ?? throw new AssetException(path, "the soldier has no skin");
    });

    /// <summary>The shipped soldier's skeleton (every body copies it, so poses fit all of them).</summary>
    public static Skeleton ShippedSkeleton => Shipped.Value;
}
