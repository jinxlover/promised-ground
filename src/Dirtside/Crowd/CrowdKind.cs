using System.Numerics;
using System.Text.Json;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>What an act plays: a clip, the ground speed its feet were made for (0: not a walk), and whether it stops on its last frame.</summary>
public sealed record CrowdAct(int Clip, float Speed = 0, bool Hold = false);

/// <summary>What the shell of a body looks like: linear colour, roughness, metal, and the colour it wears to at its edges.</summary>
public sealed record CrowdLook(Vector3 Shell, float Rough, float Metal, Vector3 Wear)
{
    private static readonly Vector3 Umber = new(0.092f, 0.074f, 0.056f), Horn = new(0.33f, 0.275f, 0.205f);
    /// <summary>One family: every shell is drawn most of the way to a dark umber grey. What a bug is made of stays a tint, not a coat of paint.</summary>
    public static Vector3 Earthy(Vector3 shell) => Near(shell, Umber, 0.36f);
    public static Vector3 EarthyWear(Vector3 wear) => Near(wear, Horn, 0.45f);
    private static Vector3 Near(Vector3 c, Vector3 to, float keep) { float F(float v, float t) => t * MathF.Pow(MathF.Max(v, 0.004f) / t, keep); return new Vector3(F(c.X, to.X), F(c.Y, to.Y), F(c.Z, to.Z)); }
}

/// <summary>A kind as its maker gave it: files (docs/BODIES.md) or code (CrowdInsect).</summary>
/// <param name="Painted">Made in code: crowd.frag paints it from its vertex colours instead of textures.</param>
public sealed record CrowdSource(Model Model, AnimClip[] Clips, Dictionary<string, CrowdAct> Acts, List<(string Name, string[] Joints)> Parts, Dictionary<string, string> Sockets,
    Dictionary<string, CrowdLook> Looks, Vector3 Glow, bool Painted)
{
    /// <summary>Where a socket is in its joint's own frame, when that isn't the joint itself.</summary>
    public Dictionary<string, Vector3> Points { get; init; } = [];
    /// <summary>The army may repaint it: its colours come from a scheme through its masks. Null: the textures stay as they are.</summary>
    public CrowdCoat? Coat { get; init; }
}

/// <summary>One kind ready to draw: packed levels of detail, every clip baked to rows of joint matrices, acts by number.</summary>
public sealed class CrowdKind
{
    /// <summary>A clip inside <see cref="Rows"/>: its first frame, how many, and how fast.</summary>
    public readonly record struct Baked(int First, int Frames, float Fps, bool Loops) { public float Length => (Frames - 1) / Fps; }
    public readonly record struct Play(byte Clip, float Speed, bool Hold);

    public required string Name { get; init; }
    public required CrowdSource Source { get; init; }
    /// <summary>Red blood, not violet.</summary>
    public required bool Human { get; init; }
    public required CrowdLod[] Lods { get; init; }
    public required int Joints { get; init; }
    /// <summary>Three rows for each joint of each frame of each clip: point (x, y, z, 1) dotted with row 0, 1, 2 is the posed point.</summary>
    public required Vector4[] Rows { get; init; }
    public required Baked[] Clips { get; init; }
    /// <summary>By (int)Act. More than one entry (Dead, Dead2, Dead3...): a body picks one by its Id. Empty: only for Dead, when there is no such clip.</summary>
    public required Play[][] Acts { get; init; }
    public required Vector3 Centre { get; init; }
    public required float Radius { get; init; }
    /// <summary>How wide it looks standing (m, the side of a square as big as what one sees of it): what its level of detail is picked by.</summary>
    public required float Across { get; init; }
    public required CrowdLook[] Looks { get; init; }
    /// <summary>Joint and bind point of the "load" socket (-1: none, carried things go on top).</summary>
    public int LoadJoint { get; private set; } = -1;
    /// <summary>A truck made of boxes: its load lies on the open bed behind the cab.</summary>
    public bool Bed => Source.Model.Path == "generated:truck";
    public Vector3[] JointAt { get; private set; } = [];
    /// <summary>Each joint's bind pose: joint frame to body frame.</summary>
    public Matrix4x4[] Bind { get; private set; } = [];
    public string[] PartNames { get; private set; } = [];
    /// <summary>First joint of each breakable part, by bit.</summary>
    public int[] PartJoint { get; private set; } = [];
    /// <summary>Where this kind's rows begin in the shared buffer (in frames' rows), set by the pass.</summary>
    public int FirstRow { get; set; }
    public int FirstLook { get; set; }

    public static CrowdKind Load(KindInfo info, Action<string> say)
    {
        var assets = AssetFolder.Find(); var glb = Path.Combine(assets, "models", info.Name + ".glb");
        if (info.Name == "truck" && !File.Exists(Path.ChangeExtension(glb, ".body.json"))) return Bake(info, Truck(info.Height, info.Radius), say);
        if (File.Exists(glb))
        {
            try { return Bake(info, FromFiles(info, assets, glb), say); }
            catch (AssetException e) { say($"BROKEN FILE for {info.Name}, drawn as a stand-in: {e.Message}"); }
        }
        var source = info.Side == Side.Bugs ? CrowdInsect.Make(info.Name, info.Height) : info.Height < 2.4f ? Soldier(assets) : Crate(info.Height, info.Radius);
        return Bake(info, source, say);
    }

    // ---- Files ------------------------------------------------------------------------------------------------------------

    private static CrowdSource FromFiles(KindInfo info, string assets, string glb)
    {
        var json = Path.Combine(assets, "models", info.Name + ".body.json"); var model = GlbLoader.Load(glb);
        if (!File.Exists(json)) throw new AssetException(json, "the file is missing (docs/BODIES.md)");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(json), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var root = doc.RootElement;
            var clips = new List<AnimClip>(); var byName = new Dictionary<string, int>(); var acts = new Dictionary<string, CrowdAct>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in root.GetProperty("acts"u8).EnumerateObject())
            {
                if (!Enum.TryParse<Act>(a.Name.TrimEnd('1', '2', '3', '4', '5', '6', '7', '8', '9'), true, out _)) throw new AssetException(json, $"there is no act called '{a.Name}'");
                // "others": more clips for the same act (several ways to die); a body picks one by its Id.
                string[] wanted = [a.Value.GetProperty("clip"u8).GetString()!, .. a.Value.TryGetProperty("others"u8, out var others) ? others.EnumerateArray().Select(o => o.GetString()!) : []];
                foreach (var (clip, i) in wanted.Select((w, i) => (w, i)))
                {
                    if (!byName.TryGetValue(clip, out var n))
                    {
                        var path = Path.Combine(assets, "anim", $"{info.Name}_{clip}.wlanim"); var loaded = AnimClip.Load(path);
                        (model.Skeleton ?? throw new AssetException(glb, "it has clips but no skin")).Require(loaded, path); byName[clip] = n = clips.Count; clips.Add(loaded);
                    }
                    acts[i == 0 ? a.Name : $"{a.Name}{i + 1}"] = new CrowdAct(n, a.Value.TryGetProperty("speed"u8, out var s) ? s.GetSingle() : 0, a.Value.TryGetProperty("hold"u8, out var h) && h.GetBoolean());
                }
            }
            var parts = new List<(string, string[])>();
            if (root.TryGetProperty("parts"u8, out var list)) foreach (var p in list.EnumerateArray()) parts.Add((p.GetProperty("name"u8).GetString()!, [.. p.GetProperty("joints"u8).EnumerateArray().Select(j => j.GetString()!)]));
            var sockets = new Dictionary<string, string>(); if (root.TryGetProperty("sockets"u8, out var so)) foreach (var s in so.EnumerateObject()) sockets[s.Name] = s.Value.GetString()!;
            var looks = new Dictionary<string, CrowdLook>();
            if (root.TryGetProperty("looks"u8, out var lo)) foreach (var l in lo.EnumerateObject().Where(l => l.Value.TryGetProperty("shell"u8, out _))) // a look without a shell colour leaves the textures as they are
                looks[l.Name] = new CrowdLook(Coat(l.Value.GetProperty("shell"u8)), Number(l.Value, "rough", 0.7f), Number(l.Value, "metal", 0), l.Value.TryGetProperty("wear"u8, out var w) ? CrowdLook.EarthyWear(Colour(w)) : new Vector3(0.36f, 0.30f, 0.22f));
            var glow = root.TryGetProperty("glow"u8, out var g) ? Colour(g) : Vector3.Zero;
            // A point with a socket's name ("muzzle": [x, y, z]) says where on its joint the socket is.
            var points = sockets.Keys.Where(k => root.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.Array).ToDictionary(k => k, k => Colour(root.GetProperty(k)));
            CrowdCoat? coat = null;
            if (root.TryGetProperty("paint"u8, out var pa) && pa.GetProperty("zones"u8).GetString() == "soldier")
            {
                var set = Path.Combine(assets, "textures", "models", Path.GetFileNameWithoutExtension(glb), "body", "paint.png"); if (!File.Exists(set)) throw new AssetException(set, "the paint mask is missing (docs/BODIES.md)");
                coat = new CrowdCoat(set, Colour(pa.GetProperty("bare"u8)), Colour(pa.GetProperty("rim"u8)), pa.TryGetProperty("number"u8, out var nu) ? new Vector4(nu[0].GetSingle(), nu[1].GetSingle(), nu[2].GetSingle(), nu[3].GetSingle()) : default);
            }
            return new CrowdSource(model, [.. clips], acts, parts, sockets, looks, glow, false) { Points = points, Coat = coat };
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException or IndexOutOfRangeException or ArgumentException)
        {
            throw new AssetException(json, e.Message, e);
        }
        static Vector3 Coat(JsonElement e) => CrowdLook.Earthy(Colour(e));
        static Vector3 Colour(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        static float Number(JsonElement e, string name, float other) => e.TryGetProperty(name, out var v) ? v.GetSingle() : other;
    }

    /// <summary>A person without files of his own wears the rifleman. Nothing falls back to WinterLine's soldiers.</summary>
    private static CrowdSource Soldier(string assets) => FromFiles(new KindInfo("soldier_rifle", Side.Humans, false, 0.4f, 1.85f, ["standard"], []), assets, Path.Combine(assets, "models", "soldier_rifle.glb"));

    /// <summary>STAND-IN for a vehicle without files: a riveted box of the right size.</summary>
    private static CrowdSource Crate(float height, float radius) => Still("crate", "metal", Boxes([(new Vector3(0, height * 0.45f, 0), new Vector3(radius * 0.9f, height * 0.35f, radius * 0.45f)), (new Vector3(-radius * 0.2f, height * 0.85f, 0), new Vector3(radius * 0.4f, height * 0.15f, radius * 0.35f))]));

    /// <summary>STAND-IN: one sees which end is the front, and the bed is open for what it carries.</summary>
    private static CrowdSource Truck(float h, float r) => Still("truck", "metal", Boxes([
        (new Vector3(r * 1.05f, h * 0.58f, 0), new Vector3(r * 0.45f, h * 0.40f, r * 0.62f)), (new Vector3(r * 1.62f, h * 0.36f, 0), new Vector3(r * 0.16f, h * 0.16f, r * 0.55f)), (new Vector3(-r * 0.35f, h * 0.31f, 0), new Vector3(r * 1.35f, h * 0.06f, r * 0.66f)),
        (new Vector3(-r * 0.55f, h * 0.45f, r * 0.64f), new Vector3(r * 1.1f, h * 0.12f, 0.05f)), (new Vector3(-r * 0.55f, h * 0.45f, -r * 0.64f), new Vector3(r * 1.1f, h * 0.12f, 0.05f)), (new Vector3(-r * 1.65f, h * 0.45f, 0), new Vector3(0.05f, h * 0.12f, r * 0.66f)),
        .. new[] { 1.1f, -0.7f, -1.3f }.SelectMany(x => new[] { -1, 1 }.Select(s => (new Vector3(x * r, h * 0.17f, s * r * 0.60f), new Vector3(r * 0.24f, h * 0.17f, r * 0.12f))))]));

    /// <summary>A heap of lumps about a metre across, coloured by its look: the carried load.</summary>
    public static CrowdSource Heap()
    {
        var d = new Dice(7); var boxes = new List<(Vector3, Vector3)>();
        for (var i = 0; i < 16; i++) { var a = d.Range(0, MathF.Tau); var r = MathF.Sqrt(d.Unit()) * 0.36f; var s = d.Range(0.08f, 0.17f); boxes.Add((new Vector3(MathF.Cos(a) * r, 0.05f + (0.40f - r) * d.Range(0.4f, 0.9f), MathF.Sin(a) * r), new Vector3(s, s * 0.8f, s * d.Range(0.7f, 1.2f)))); }
        return Still("load", "leather", Boxes(boxes, d)) with { Painted = true };
    }

    private static CrowdSource Still(string name, string material, ModelPart part)
    {
        var model = new Model { Path = $"generated:{name}", Materials = [new ModelMaterial(material, Vector4.One, 1, 0, false, 0.5f, false)], Lods = [new ModelLod("LOD0", [part])], BoundsMin = -Vector3.One, BoundsMax = Vector3.One, Radius = 1 };
        return new CrowdSource(model, [], [], [], [], [], Vector3.Zero, false);
    }

    private static ModelPart Boxes(IReadOnlyList<(Vector3 At, Vector3 Half)> boxes, Dice? turns = null)
    {
        var v = new List<MeshVertex>(); var ix = new List<uint>(); var d = turns ?? new Dice(1); Vector3[] normals = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];
        foreach (var (at, half) in boxes)
        {
            var q = turns is null ? Quaternion.Identity : Quaternion.CreateFromYawPitchRoll(d.Range(0, 6), d.Range(-1, 1), d.Range(-1, 1));
            foreach (var n in normals)
            {
                var a = Math.Abs(n.Y) > 0.5f ? Vector3.UnitX : Vector3.UnitY; var b = Vector3.Cross(n, a); var start = (uint)v.Count;
                foreach (var (s, t) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    var p = (n + a * s + b * t) * half; v.Add(new MeshVertex { Position = at + Vector3.Transform(p, q), Normal = Vector3.Transform(n, q), Tangent = new Vector4(Vector3.Transform(a, q), 1), Uv = new Vector2(s, t) * 0.4f, Color = new Vector4(1, 0.1f, 1, 1) });
                }
                ix.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
            }
        }
        return new ModelPart(0, [.. v], [.. ix]);
    }

    // ---- Baking -----------------------------------------------------------------------------------------------------------

    public static CrowdKind Bake(KindInfo info, CrowdSource source, Action<string> say)
    {
        var model = source.Model; var bones = model.Skeleton ?? new Skeleton(["root"], [-1], [Matrix4x4.Identity]); var n = bones.Names.Length;
        if (n > 255) throw new AssetException(model.Path, $"{n} joints, at most 255 can be drawn");
        if (n > 48 && !source.Painted) say($"{info.Name}: {n} joints, docs/BODIES.md asks for 48 at most");
        int Joint(string name) { var j = Array.IndexOf(bones.Names, name); return j >= 0 ? j : throw new AssetException(model.Path, $"there is no joint called '{name}'"); }
        // The simulation's part order decides the bits; a file that names other parts is wrong.
        var partOf = Enumerable.Repeat((byte)255, n).ToArray(); var partNames = info.Parts.Count > 0 ? info.Parts.ToArray() : [.. source.Parts.Select(p => p.Name)]; var partJoint = new int[partNames.Length]; Array.Fill(partJoint, -1);
        foreach (var (name, joints) in source.Parts)
        {
            var bit = Array.IndexOf(partNames, name); if (bit < 0) { say($"{info.Name}: the simulation knows no part '{name}', so it never comes off"); continue; }
            if (bit > 15) throw new AssetException(model.Path, "more than 16 breakable parts"); foreach (var j in joints) partOf[Joint(j)] = (byte)bit; partJoint[bit] = Joint(joints[0]);
        }
        foreach (var (name, i) in partNames.Select((p, i) => (p, i))) if (partJoint[i] < 0 && source.Parts.Count > 0) say($"{info.Name}: part '{name}' is missing from its files");
        var clips = new Baked[source.Clips.Length + 1]; var frames = 1 + source.Clips.Sum(c => c.FrameCount); var rows = new Vector4[frames * n * 3]; var pose = new Pose(n); var palette = new Matrix4x4[n]; var at = 0;
        void Keep() { for (var j = 0; j < n; j++) { ref var m = ref palette[j]; var o = (at * n + j) * 3; rows[o] = new(m.M11, m.M21, m.M31, m.M41); rows[o + 1] = new(m.M12, m.M22, m.M32, m.M42); rows[o + 2] = new(m.M13, m.M23, m.M33, m.M43); } at++; }
        for (var c = 0; c < source.Clips.Length; c++)
        {
            var clip = source.Clips[c]; clips[c] = new Baked(at, clip.FrameCount, clip.Fps, clip.Loops);
            for (var f = 0; f < clip.FrameCount; f++)
            {
                // Walks are drawn in place: the simulation moves the body, so any travel in the clip is taken out evenly.
                pose.Root = clip.Root[f] - clip.CycleOffset * (f / (float)Math.Max(1, clip.FrameCount - 1)); Array.Copy(clip.Local, f * n, pose.Local, 0, n); Pose.SkinMatrices(bones, pose, palette); Keep();
            }
        }
        clips[^1] = new Baked(at, 1, 30, false); Array.Fill(palette, Matrix4x4.Identity); Keep(); // the rest pose: what plays when there is no clip at all

        var acts = new Play[Enum.GetValues<Act>().Length][];
        Play[] Own(Act a) => [.. source.Acts.Where(p => p.Key.TrimEnd('1', '2', '3', '4', '5', '6', '7', '8', '9').Equals(a.ToString(), StringComparison.OrdinalIgnoreCase)).OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new Play((byte)p.Value.Clip, p.Value.Speed > 0 ? p.Value.Speed : a is Act.Walk or Act.Run or Act.Crawl or Act.Carry ? source.Clips[p.Value.Clip].GroundSpeed : 0, p.Value.Hold || a == Act.Dead))];
        foreach (var act in Enum.GetValues<Act>())
        {
            Act[] chain = act switch
            {
                Act.Run => [Act.Run, Act.Walk, Act.Idle], Act.Walk => [Act.Walk, Act.Run, Act.Idle], Act.Crawl or Act.Carry => [act, Act.Walk, Act.Run, Act.Idle], Act.Fire or Act.Reload or Act.TakeCover => [act, Act.Aim, Act.Idle],
                Act.Fly => [act, Act.Run, Act.Idle], Act.Dead => [act], Act.Work => [act, Act.Strike, Act.Idle], _ => [act, Act.Idle],
            };
            acts[(int)act] = chain.Select(Own).FirstOrDefault(p => p.Length > 0) ?? (act == Act.Dead ? [] : [new Play((byte)(clips.Length - 1), 0, true)]);
        }

        var lods = new List<CrowdLod>(); var given = model.Lods.Select(l => l.Parts).ToList(); var first = given[0].Sum(p => p.Indices.Length / 3);
        if (given.Count < 2 && first > 2500) { given.Add(Simpler(given[0], Math.Max(1800, first / 8))); }
        if (given.Count < 3 && first > 600) { given.Add(Simpler(given[^1], Math.Max(300, first / 60))); }
        foreach (var parts in given.Take(3)) lods.Add(CrowdLod.Pack(model, parts, partOf));
        static IReadOnlyList<ModelPart> Simpler(IReadOnlyList<ModelPart> p, int t) => CrowdLod.Coarser(p, t);

        // A sphere round everything the body does in any clip, from its simplest level.
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue); var coarse = lods[^1].Points;
        for (var f = 0; f < frames; f += Math.Max(1, frames / 200)) foreach (ref readonly var p in coarse.AsSpan()) { var q = Posed(rows, n, f, (int)(p.Joints & 255), p.Position); min = Vector3.Min(min, q); max = Vector3.Max(max, q); }
        var rest = lods[0].Points.Aggregate((new Vector3(9e9f), new Vector3(-9e9f)), (a, p) => (Vector3.Min(a.Item1, p.Position), Vector3.Max(a.Item2, p.Position))); var box = rest.Item2 - rest.Item1;
        var looks = new CrowdLook[Math.Max(1, info.Looks.Count)]; var usual = source.Looks.GetValueOrDefault("plain") ?? source.Looks.Values.FirstOrDefault() ?? CrowdInsect.Looks["plain"];
        for (var i = 0; i < looks.Length; i++)
        {
            looks[i] = i < info.Looks.Count && source.Looks.TryGetValue(info.Looks[i], out var look) ? look : usual; if (source.Looks.Count > 0 && i < info.Looks.Count && !source.Looks.ContainsKey(info.Looks[i])) say($"{info.Name}: no look '{info.Looks[i]}' in its files, drawn plain");
        }
        var kind = new CrowdKind { Name = info.Name, Source = source, Human = info.Side == Side.Humans, Lods = [.. lods], Joints = n, Rows = rows, Clips = clips, Acts = acts, Centre = (min + max) / 2, Radius = Vector3.Distance(min, max) / 2 * 1.03f, Across = MathF.Sqrt((box.X * box.Y + box.X * box.Z + box.Z * box.Y) / 3), Looks = looks };
        kind.Bind = [.. bones.InverseBind.Select(m => Matrix4x4.Invert(m, out var b) ? b : Matrix4x4.Identity)]; kind.JointAt = [.. kind.Bind.Select(b => b.Translation)]; kind.PartNames = partNames; kind.PartJoint = partJoint;
        if (source.Sockets.TryGetValue("load", out var socket)) kind.LoadJoint = Joint(socket);
        say($"{info.Name}: {(model.Path.StartsWith("generated") ? "stand-in" : Path.GetFileName(model.Path))}, {string.Join(" / ", lods.Select(l => l.Triangles))} triangles, {n} joints, {source.Clips.Length} clips, {rows.Length * 16 / 1024} KB of poses, reaches {kind.Radius:F1} m");
        return kind;
    }

    private static Vector3 Posed(Vector4[] rows, int joints, int frame, int joint, Vector3 p)
    {
        var o = (frame * joints + joint) * 3; var v = new Vector4(p, 1); return new Vector3(Vector4.Dot(v, rows[o]), Vector4.Dot(v, rows[o + 1]), Vector4.Dot(v, rows[o + 2]));
    }

    /// <summary>Where a bind-pose point carried by a joint is at a (fractional) baked frame, in the body's own frame.</summary>
    public Vector3 At(float frame, int joint, Vector3 p) { var f = (int)frame; var a = Posed(Rows, Joints, f, joint, p); var t = frame - f; return t <= 0 ? a : Vector3.Lerp(a, Posed(Rows, Joints, f + 1, joint, p), t); }

    /// <summary>How a joint has turned since the bind pose at a baked frame.</summary>
    public Quaternion TurnOf(float frame, int joint)
    {
        var o = ((int)frame * Joints + joint) * 3; var (a, b, c) = (Rows[o], Rows[o + 1], Rows[o + 2]); return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(a.X, b.X, c.X, 0, a.Y, b.Y, c.Y, 0, a.Z, b.Z, c.Z, 0, 0, 0, 0, 1)));
    }
}
