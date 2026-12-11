// v0.1.2 (kills W3, B7 2.5 B): bakes every man's kill-move clip, once, offline, one thread, CPU only, with Jolt (Anim/RagdollBake.cs: pins, tears, his last effort), on whatever
// skeleton the men's models have (the humans track runs it on the Mixamo skeleton once that is merged). For each move in data/battle/kills.json done by a bug, it loads that bug's
// model, its kill clip (assets/anim/<bug>_kill_<move>.wlanim, made to the same times) and its grip and jaw sockets, and lets the bug's sockets take hold of the man:
// pins from the grip to the release, the tears on their beats (the torn limb written held to its parent: the gore throws the real piece), his effort fading, the throw left to the
// rules (they carry him; the crowd plays a thrown fall). A stamp, a swat, a crush or a press is the bug's foot, arm or head as a moving box that strikes him.
// The clip is in his own frame at the move's hold (kills.json ahead, lift, aside), facing the bug: the frame the crowd draws him in (Crowd/CrowdKills.cs HeldBy).
// Writes assets/anim/killed_<move>.wlanim (and torn_lower for a man torn in two); <kind>_killed_<move> for a man whose skeleton differs from the rifleman's.
// Usage: dotnet run --project tools/killbake -- [out-folder] [--only <move> ...] [--holds]
//   --holds: writes each move's hold into kills.json from the bug's grip at the grip beat, so the rules hold him where the picture does (run it whenever a bug's kill clip changes).
// The same inputs always give the same clips. The knocked and burning clips are Mixamo's (the humans track), not baked here.
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Sim.Battle;

var assets = AssetFolder.Find(); var repo = Path.GetDirectoryName(assets)!; var opts = args.ToList(); var holds = opts.Remove("--holds");
var only = new HashSet<string>(); var from = opts.IndexOf("--only"); if (from >= 0) { var to = from + 1; while (to < opts.Count && !opts[to].StartsWith("--", StringComparison.Ordinal)) only.Add(opts[to++]); opts.RemoveRange(from, to - from); }
var outDir = opts.Count > 0 ? opts[0] : Path.Combine(assets, "anim"); Directory.CreateDirectory(outDir);
var moves = BattleData.Load().Kills.Moves ?? []; string[] men = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "worker"];
Skeleton Skin(string kind) => GlbLoader.Load(Path.Combine(assets, "models", kind + ".glb")).Skeleton ?? throw new InvalidDataException($"{kind}.glb has no skin");
// v0.3.7 (F15): his ragdoll's shapes fitted to his own mesh (its first level), as the live ragdolls fit them (Ragdoll.Fit).
Ragdoll.Capsule[][] Fit(string kind, Skeleton skin)
{
    var model = GlbLoader.Load(Path.Combine(assets, "models", kind + ".glb")); var at = new List<Vector3>(); var joint = new List<byte>();
    foreach (var part in model.Lods[0].Parts)
    {
        if (part.Skin is not { } sk) continue;
        for (var i = 0; i < part.Vertices.Length && i < sk.Length; i++)
        {
            var v = part.Vertices[i]; if (v.Uv.X < -0.5f) continue; var w = sk[i].Weights; var j = sk[i].Joint0; var most = w.X;
            if (w.Y > most) { most = w.Y; j = sk[i].Joint1; } if (w.Z > most) { most = w.Z; j = sk[i].Joint2; } if (w.W > most) j = sk[i].Joint3;
            if (j < 256) { at.Add(v.Position); joint.Add((byte)j); }
        }
    }
    return Ragdoll.Fit(skin, [.. at], [.. joint]);
}
var watch = System.Diagnostics.Stopwatch.StartNew(); var shared = Skin(men[0]); var written = new Dictionary<string, (float Ahead, float Lift, float Aside)>();
foreach (var kind in men)
{
    if (!File.Exists(Path.Combine(assets, "models", kind + ".glb"))) continue;
    var skin = kind == men[0] ? shared : Skin(kind); if (kind != men[0] && skin.Names.SequenceEqual(shared.Names) && skin.Parents.SequenceEqual(shared.Parents)) { Console.WriteLine($"{kind}: same skeleton as {men[0]}, uses the shared clips"); continue; }
    var stand = AnimClip.Load(Path.Combine(assets, "anim", $"{kind}_idle.wlanim")); skin.Require(stand, kind + "_idle"); var fit = Fit(kind, skin);
    foreach (var m in moves)
    {
        if (m.Bug.Length == 0 || !m.Bake /* v0.3.3 (v033-pit): the pit moves' men clips are Mixamo (tools/mixamo/clips.json): never baked over */ || only.Count > 0 && !only.Contains(m.Name)) continue;
        var bake = KillBake.Bake(assets, skin, stand, m, holds && kind == men[0], fit); var name = (kind == men[0] ? "" : kind + "_") + "killed_" + m.Name;
        Save(bake.Clip with { Name = name }, Path.Combine(outDir, name + ".wlanim"), skin);
        if (bake.Lower is { } lower) Save(lower with { Name = (kind == men[0] ? "" : kind + "_") + "torn_lower" }, Path.Combine(outDir, (kind == men[0] ? "" : kind + "_") + "torn_lower.wlanim"), skin);
        if (bake.Hold is { } h) written[m.Name] = h;
    }
}
if (holds && written.Count > 0) KillBake.WriteHolds(Path.Combine(repo, "data", "battle", "kills.json"), written);
Console.WriteLine($"done in {watch.Elapsed.TotalSeconds:F1} s"); return 0;

static void Save(AnimClip clip, string path, Skeleton skin)
{
    ThrownClips.Write(clip, path); var back = AnimClip.Load(path); skin.Require(back, path);
    Console.WriteLine($"{Path.GetFileNameWithoutExtension(path)}: {back.FrameCount} frames ({back.Length:F2} s), hips from {back.Root[0].Y:F2} m to {back.Root[^1].Y:F2} m");
}

/// <summary>The bake of one move on one man's skeleton.</summary>
public static class KillBake
{
    public const float Fps = 30f;
    /// <summary>How each move takes hold of him: the shared pin table (src/Dirtside/Anim/KillPins.cs, v0.3.1: the live ragdolls use the same rows).</summary>
    public static Dictionary<string, ((string Bone, string Socket)[] Pins, (string Joint, float Half)[] Strike)> Ways => KillPins.Ways;

    public static string Bone(string part) => KillPins.Bone(part);

    public readonly record struct Baked(AnimClip Clip, AnimClip? Lower, (float Ahead, float Lift, float Aside)? Hold);

    public static Baked Bake(string assets, Skeleton man, AnimClip stand, BattleData.KillMove m, bool hold, Ragdoll.Capsule[][]? fit = null)
    {
        var bugGlb = Path.Combine(assets, "models", m.Bug + ".glb"); var bug = GlbLoader.Load(bugGlb).Skeleton ?? throw new InvalidDataException($"{m.Bug}.glb has no skin");
        var clipPath = Path.Combine(assets, "anim", $"{m.Bug}_kill_{m.Name}.wlanim"); var clip = AnimClip.Load(clipPath); bug.Require(clip, clipPath);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(assets, "models", m.Bug + ".body.json"))); var root = doc.RootElement; var sockets = root.GetProperty("sockets");
        var bugPose = new Pose(bug.Names.Length); var bq = new Quaternion[bug.Names.Length]; var bp = new Vector3[bug.Names.Length];
        Vector3 Socket(string name, float t)
        {
            Pose.Sample(clip, Math.Clamp(t, 0, clip.Length), bugPose); Ragdoll.WorldJoints(bug, bugPose, bq, bp); var j = Array.IndexOf(bug.Names, sockets.GetProperty(name).GetString());
            var point = root.TryGetProperty(name, out var e) ? new Vector3(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle()) : Vector3.Zero; return bp[j] + Vector3.Transform(point, bq[j]);
        }
        Matrix4x4 JointAt(string joint, float t) { Pose.Sample(clip, Math.Clamp(t, 0, clip.Length), bugPose); Ragdoll.WorldJoints(bug, bugPose, bq, bp); var j = Array.IndexOf(bug.Names, joint); var w = Matrix4x4.CreateFromQuaternion(bq[j]); w.Translation = bp[j]; return w; }
        var grip = KillPins.Grip(m); var release = KillPins.Release(m); var way = KillPins.Of(m.Name);
        // His frame: at the hold, facing the bug (his +X is the bug's -X). The hold comes from the first grip at the grip beat when asked (--holds), else from kills.json.
        var stance = new Pose(man.Names.Length); var before = new Pose(man.Names.Length); const float dt = 1f / 30f; Pose.Sample(stand, 0.4f, stance); Pose.Sample(stand, 0.4f - dt, before);
        var mq = new Quaternion[man.Names.Length]; var mp = new Vector3[man.Names.Length]; Ragdoll.WorldJoints(man, stance, mq, mp);
        var H = new Vector3(m.Ahead, m.Lift, m.Aside); (float, float, float)? wrote = null;
        if (hold && way.Pins.Length > 0 && way.Pins[0].Socket != "partner")
        {
            var at = Socket(way.Pins[0].Socket, grip); var bone = mp[Array.IndexOf(man.Names, way.Pins[0].Bone)]; var inBug = new Vector3(-bone.X, bone.Y, -bone.Z); // his bone, in the bug's frame when he stands at H
            H = at - inBug; H.Y = MathF.Max(0, H.Y); wrote = (MathF.Round(H.X, 2), MathF.Round(H.Y, 2), MathF.Round(H.Z, 2));
        }
        Vector3 Mine(Vector3 p) { var d = p - H; return new Vector3(-d.X, d.Y, -d.Z); }
        var pins = new List<RagdollPin>();
        foreach (var (bone, socket) in way.Pins)
        {
            if (socket is "partner" or "partner2")
            {
                // v0.3.1 (v031-melee, plan 07 B.4): a partner stands at its spot beside the main bug (kills.json, where the rules walk it), facing him, and plays the same clip: its own grip
                // (the main's socket path turned to its place) holds him. A move with no spot keeps the old way: the second Blade bug backs off opposite the first.
                var spot = socket == "partner" ? new Vector3(m.PartnerAhead, 0, m.PartnerAside) : new Vector3(m.Partner2Ahead, 0, m.Partner2Aside); var own = socket == "partner" ? "grip_l" : "grip_r";
                if (spot.LengthSquared() < 1e-4f) { pins.Add(new RagdollPin(bone, t => { var g = Mine(Socket("grip_l", t)); return new Vector3(-g.X * 1.2f, g.Y, -g.Z * 1.2f) + new Vector3(-0.6f * Math.Clamp((t - grip) / MathF.Max(0.1f, m.SaveWindow - grip), 0, 1), 0, 0); }, grip, release)); continue; }
                var face = MathF.Atan2(-(H.Z - spot.Z), H.X - spot.X); var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, face); // its +X toward him
                pins.Add(new RagdollPin(bone, t => Mine(spot + Vector3.Transform(Socket(own, t), turn)), grip, release)); continue;
            }
            pins.Add(new RagdollPin(bone, t => Mine(Socket(socket, t)), grip, release));
        }
        var strikes = new List<RagdollObstacle>();
        foreach (var (joint, half) in way.Strike)
            strikes.Add(new RagdollObstacle(joint, [new ObstacleBox(Vector3.Zero, new Vector3(half), Quaternion.Identity)], t => { var j = JointAt(joint, t); var a = Mine(j.Translation); var r = Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI) * Quaternion.CreateFromRotationMatrix(j)); r.Translation = a; return r; }, false, m.Length));
        var tears = new List<RagdollTear>();
        foreach (var (part, at) in (ReadOnlySpan<(string, float)>)[(m.Tear, m.TearAt), (m.Tear2, m.Tear2At)]) if (Bone(part) is { Length: > 0 } b) tears.Add(new RagdollTear(b, at, part != "halves"));
        foreach (var bite in m.Bites ?? []) if (Bone(bite.Tear) is { Length: > 0 } b && !tears.Exists(x => x.Bone == b)) tears.Add(new RagdollTear(b, bite.At, bite.Tear != "halves")); // v0.3.1: a maul's bites, before the kill beat too
        // He stands on the ground under the bug (H.Y below his frame's origin); a man in a trench stands on its step, 1.2 m lower, in a trench 1.2 m wide across the bug's way.
        var feet = float.MaxValue; foreach (var v in mp) feet = MathF.Min(feet, v.Y); var trench = m.Victim == "trench" ? 1.2f : 0f; var down = new Vector3(0, -H.Y - trench - feet + 0.04f, 0);
        stance.Root += down; before.Root += down; var top = -H.Y; float Ground(float x, float z) => trench > 0 && MathF.Abs(x) < 0.6f ? top - trench - 0.04f : top - 0.04f + 0 * z;
        var fall = RagdollBake.Run(man, stance, before, dt, Vector3.Zero, Ground, m.Name.GetHashCode(StringComparison.Ordinal) & 0xFFFF, strikes, null, new RagdollHold(pins, tears, MathF.Min(m.SaveWindow, 0.5f), m.Length), fit);
        var frames = Math.Max(2, (int)MathF.Round(m.Length * Fps) + 1); var n = man.Names.Length; var pose = new Pose(n); var halves = m.Tear == "halves" || m.Tear2 == "halves" || (m.Bites ?? []).Any(b => b.Tear == "halves"); var cut = MathF.Max(m.Tear == "halves" || m.Tear2 == "halves" ? MathF.Max(m.TearAt, m.Tear2At) : 0, (m.Bites ?? []).Where(b => b.Tear == "halves").Select(b => b.At).DefaultIfEmpty(0).Max());
        var spine = Array.IndexOf(man.Names, "Spine"); var spineBody = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == "Spine"); var rest = man.RestLocalTranslation;
        AnimClip Clip(bool lower)
        {
            var rootAt = new Vector3[frames]; var local = new Quaternion[frames * n];
            for (var f = 0; f < frames; f++)
            {
                var t = f / Fps; fall.Sample(t, pose); var r = pose.Root;
                // In two: the upper half's clip follows its own spine (its hips are drawn gone); the lower half's keeps the hips.
                if (halves && !lower && spine > 0 && spineBody >= 0 && t >= cut - 1e-3f) r = fall.BodyPosition(Math.Min(fall.FrameCount - 1, (int)MathF.Round(t * fall.Rate)), spineBody) - Vector3.Transform(rest[spine], pose.Local[0]);
                rootAt[f] = r; for (var k = 0; k < n; k++) local[f * n + k] = Quaternion.Normalize(pose.Local[k]);
            }
            return new AnimClip(lower ? "torn_lower" : "killed_" + m.Name, Fps, false, frames, (string[])man.Names.Clone(), rootAt, local) { Parents = (int[])man.Parents.Clone() };
        }
        return new Baked(Clip(false), halves ? Clip(true) : null, wrote);
    }

    /// <summary>Writes each move's hold (ahead, lift, aside) into kills.json, leaving everything else as it was.</summary>
    public static void WriteHolds(string file, Dictionary<string, (float Ahead, float Lift, float Aside)> holds)
    {
        var node = JsonNode.Parse(File.ReadAllText(file))!; foreach (var mv in node["kills"]!["moves"]!.AsArray()) if (holds.TryGetValue((string)mv!["name"]!, out var h)) { mv["ahead"] = h.Ahead; mv["lift"] = h.Lift; mv["aside"] = h.Aside; }
        File.WriteAllText(file, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n"); Console.WriteLine($"kills.json: {holds.Count} holds written");
    }
}
