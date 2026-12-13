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
    /// <summary>Clips loaded for no act, by name (a soldier's "kneel_aim", "prone_aim"): the idle poses use them (item 9).</summary>
    public Dictionary<string, int> Extra { get; init; } = [];
    /// <summary>Parts always put away (body.json "stowed": the worker's rifle). Never a wound.</summary>
    public string[] Stowed { get; init; } = [];
    /// <summary>v0.1.6 (fp): a first-person model's own clips for the held view, by act (body.json "held": {"Aim": "tube_aim", ...}, each one of its extras): the launcher's
    /// arms hold the tube on his shoulder, not where the rifleman's clips hold a rifle. Empty: the held view plays the acts' clips.</summary>
    public Dictionary<string, int> Held { get; init; } = [];
    /// <summary>v0.1.8 (fp, round 15: the rifle's reload showed no cell change): parts made of whole materials, not joints (body.json parts: {"name": "cell", "materials": [3],
    /// "shows": [4]}): the triangles of each material in "materials" are that part's (hidden when it is lost); those in "shows" are seen only while it is lost. The first-person
    /// rifle's cell in the weapon is one, the fresh cell in his right hand the other; HeldView takes the part off while the hand has the cell out. By material number.</summary>
    public Dictionary<int, (string Part, bool Shows)> PartMaterials { get; init; } = [];
    /// <summary>v0.1.8 (round 2, item 1): a first-person model whose held view sprints on its aim clip (body.json "sprintOnAim": true; the pistol's sergeant and officer: his run
    /// clip swings the gun in one hand). Its acts keep the run clip, so its clips stay its man's (CrowdPart.View refuses a file whose clips differ).</summary>
    public bool SprintOnAim { get; init; }
}

/// <summary>One kind ready to draw: packed levels of detail, every clip baked to rows of joint matrices, acts by number.</summary>
public sealed partial class CrowdKind
{
    /// <summary>A clip inside <see cref="Rows"/>: its first frame, how many, and how fast.</summary>
    public readonly record struct Baked(int First, int Frames, float Fps, bool Loops) { public float Length => (Frames - 1) / Fps; }
    public readonly record struct Play(byte Clip, float Speed, bool Hold);

    public required string Name { get; init; }
    public required CrowdSource Source { get; init; }
    /// <summary>Red blood, not violet.</summary>
    public required bool Human { get; init; }
    public required CrowdLod[] Lods { get; init; }
    /// <summary>v0.3.8 (speed back, P4): levels below this draw two baked frames blended (and the clip being left); the rest the nearest frame. The coarsest of three or more
    /// levels is the only one that does not blend (with two levels or one, all blend), as before the in-between level came.</summary>
    public int BlendBelow => Lods.Length >= 3 ? Lods.Length - 1 : Lods.Length;
    /// <summary>v0.3.8 (speed back, P4): where the in-between level's triangles sit between the middle level's and the far one's, as powers (0.5: their geometric mean).
    /// planet.json look.frames.crowdBetween; set from the battle's look before its kinds load (CrowdPart). Kinds already kept with another share are made again.</summary>
    public static float BetweenShare { get; set; } = new Dirtside.Sim.Battle.BattleData.FramesLook().CrowdBetween;
    public required int Joints { get; init; }
    /// <summary>Three rows for each joint of each frame of each clip: point (x, y, z, 1) dotted with row 0, 1, 2 is the posed point.</summary>
    public required Vector4[] Rows { get; init; }
    public required Baked[] Clips { get; init; }
    /// <summary>By (int)Act. More than one entry (Dead, Dead2, Dead3...): a body picks one by its Id. Empty: only for Dead, when there is no such clip.</summary>
    public required Play[][] Acts { get; init; }
    /// <summary>v0.3.10 (v0310-rocket-bug): a Rocket bug. BodyView.Legs says which of its Fire clips it plays (the stem that fires), and, dead, whether it died with its stems up (its last Dead clip).</summary>
    public bool Stems { get; init; }
    /// <summary>By (int)<see cref="IdlePose"/>: what an idle soldier plays in each pose. Null: this kind has no idle poses (bugs, machines, stand-ins).</summary>
    public Play[]? Poses { get; init; }
    /// <summary>v0.1.2 (B11): a soldier's crouched walk (Walk while his pose is Crouch; Walk itself is the upright walk), the fire and reload
    /// of each low stance (kneeling, prone), and the moves between stances (index: <see cref="IdleTable.Between"/>). Null when he has none.</summary>
    public Play? CrouchWalk { get; init; }
    /// <summary>v0.3.9 (v039-motions): his clips for steps back and aside, turns, the limp, low throws and the dive (CrowdMotions.cs), or null. Astern: the clips that go another way than ahead:
    /// they always play forwards, whichever way his body faces.</summary>
    public MotionClips? Moves { get; init; }
    public bool[] Astern { get; init; } = [];
    /// <summary>v0.3.1 (v031-melee, plan 07 D.3): lying with a torn arm or leg (clutching the shoulder, the thigh); standing and running with his weapon snapped (empty hands).</summary>
    public Play? WoundedArm { get; init; } public Play? WoundedLeg { get; init; } public Play? UnarmedIdle { get; init; } public Play? UnarmedRun { get; init; }
    public Play? KneelFire { get; init; }
    public Play? KneelReload { get; init; }
    public Play? ProneFire { get; init; }
    public Play? ProneReload { get; init; }
    /// <summary>v0.1.2 (economy clips, Wave 1 join): a carrier standing still with his load: a box at the chest, or a sack (or a man) on the shoulder. Null when he has none.</summary>
    public Play? CarryIdle { get; init; }
    public Play? CarryIdleSack { get; init; }
    /// <summary>v0.1.2 (Wave 2 join): one of a crate team stopped with the crate, standing holding it (Mixamo Box Idle).</summary>
    public Play? CrateCarryIdle { get; init; }
    /// <summary>v0.1.2 (Wave 3 join): a man waiting his turn to board a transport ("board_wait").</summary>
    public Play? BoardWait { get; init; }
    /// <summary>v0.1.2 (Wave 4 join; armour's named moves): a man on a transport's bench aiming ("ride_aim") and firing ("ride_fire") from his seat.</summary>
    public Play? RideAim { get; init; }
    public Play? RideFire { get; init; }
    /// <summary>v0.1.6 (crews): the howitzer tank's layer laying and firing the gun from his seat under the sight hood ("crew_lay_seat").</summary>
    public Play? SeatLay { get; init; }
    public int[] Between { get; init; } = [-1, -1, -1, -1];
    public required Vector3 Centre { get; init; }
    public required float Radius { get; init; }
    /// <summary>v0.3.7 (F42): a sphere round what the body does in each baked clip (xyz its middle, w its radius; the clip's own travel included, since it is drawn),
    /// and which clip each baked frame belongs to. <see cref="Centre"/> and <see cref="Radius"/> cover every clip at once: one bad clip (the gunner's tunnel kill
    /// reached 18 m) made every man of the kind stay in the draw lists far off screen.</summary>
    public Vector4[] ClipSpheres { get; private set; } = [];
    public ushort[] ClipOfFrame { get; private set; } = [];

    /// <summary>v0.3.7 (F42): the sphere round a body as it is drawn now (crowd_common.glsl crowdPose reads frame floor(x) and the next, and the old clip's frame
    /// round(y) while z &gt; 0): the clips of those frames; the whole kind's for a live pose (frames below 0) or one outside the table.</summary>
    public void SphereFor(in Vector4 pose, out Vector3 centre, out float radius)
    {
        var n = ClipOfFrame.Length; var a = (int)MathF.Floor(pose.X);
        if (n == 0 || a < 0 || a >= n || !float.IsFinite(pose.X)) { centre = Centre; radius = Radius; return; }
        var s = ClipSpheres[ClipOfFrame[a]]; var next = ClipOfFrame[Math.Min(a + 1, n - 1)]; if (next != ClipOfFrame[a]) s = Join(s, ClipSpheres[next]);
        if (pose.Z > 0)
        {
            var b = (int)MathF.Floor(pose.Y + 0.5f); if (b < 0 || b >= n || !float.IsFinite(pose.Y)) { centre = Centre; radius = Radius; return; }
            if (ClipOfFrame[b] != ClipOfFrame[a]) s = Join(s, ClipSpheres[ClipOfFrame[b]]);
        }
        centre = new Vector3(s.X, s.Y, s.Z); radius = s.W;
        static Vector4 Join(Vector4 p, Vector4 q)
        {
            var d = Vector3.Distance(new Vector3(p.X, p.Y, p.Z), new Vector3(q.X, q.Y, q.Z)); if (d + q.W <= p.W) return p; if (d + p.W <= q.W) return q;
            var r = (d + p.W + q.W) / 2; var from = new Vector3(p.X, p.Y, p.Z); var to = new Vector3(q.X, q.Y, q.Z); var c = from + (to - from) * ((r - p.W) / MathF.Max(d, 1e-6f)); return new Vector4(c, r);
        }
    }
    /// <summary>How wide it looks standing (m, the side of a square as big as what one sees of it): what its level of detail is picked by.</summary>
    public required float Across { get; init; }
    public required CrowdLook[] Looks { get; init; }
    /// <summary>Joint and bind point of the "load" socket (-1: none, carried things go on top).</summary>
    public int LoadJoint { get; private set; } = -1;
    /// <summary>A truck made of boxes, or a model with a load box in its sidecar (Build 5: the truck's bed between the benches): its load lies on the bed behind the cab.</summary>
    public bool Bed => HasBed || Source.Model.Path == "generated:truck";
    public Vector3[] JointAt { get; private set; } = [];
    /// <summary>Each joint's bind pose: joint frame to body frame.</summary>
    public Matrix4x4[] Bind { get; private set; } = [];
    public string[] PartNames { get; private set; } = [];
    /// <summary>Build 4 (critic 3.5): the bit of the "rifle" part (one parts list for every soldier: rifle, arm_l, arm_r, leg_l, leg_r, head), -1 none. Hidden while
    /// he digs or carries a tube: that is <see cref="StowedAlways"/> plus what CrowdPart adds, and is never counted as a wound.</summary>
    public int RifleBit { get; private set; } = -1;
    /// <summary>Parts this kind always has put away (body.json "stowed").</summary>
    public ushort StowedAlways { get; private set; }
    /// <summary>First joint of each breakable part, by bit.</summary>
    public int[] PartJoint { get; private set; } = [];
    /// <summary>Where this kind's rows begin in the shared buffer (in frames' rows), set by the pass.</summary>
    public int FirstRow { get; set; }
    /// <summary>v0.3.1 (v031-medbug): a bug kind, whose lost parts a Medbug grows back: only its part roots go to crowd_common.glsl crowdGrow (CrowdPass), so no other kind's glow bits are read as a growing part.</summary>
    public bool Grows { get; set; }
    public int FirstLook { get; set; }

    /// <summary>Build 4 (the Ox): pieces drawn riding this kind, each turned by the body's turret (<see cref="BodyView.AimYaw"/>); the second also pitched by <see cref="BodyView.AimPitch"/>.
    /// Empty: none. Read from the model's vehicle sidecar (assets/models/&lt;name&gt;.vehicle.json "pieces", "turret_at", "gun_at") when the kind is drawn from "&lt;name&gt;_hull".</summary>
    public CrowdKind[] Pieces { get; private set; } = [];
    /// <summary>Where the turret's pivot sits in this kind's frame, and the gun's trunnion in the turret's (m; +X forward, +Y up, +Z right).</summary>
    public Vector3 TurretAt { get; private set; }
    public Vector3 GunAt { get; private set; }
    /// <summary>The rail gun's ammunition belt (the vehicle sidecar's "belt"): its strip of the texture across (u from X to Y) and how far one round is along it (W, in v); W 0: no belt.
    /// crowd.vert slides the belt's texture by W times the share of a round fed, so the rounds move from the box into the gun as the gunner fires (CrowdPieces.cs counts them).</summary>
    public Vector4 Belt { get; private set; }

    public static CrowdKind Load(KindInfo info, Action<string> say) => Load(info, say, AssetFolder.Find());

    /// <summary>A kind from the files in <paramref name="assets"/> (the game's own folder, or a test's). A kind drawn from files reads its vehicle sidecar too (CrowdVehicle.cs): the turret
    /// and gun of a hull, and (Build 5) the variants, seats, bed, rockets, legs and chain. The Plough has its own loader (CrowdPlough.cs).</summary>
    public static CrowdKind Load(KindInfo info, Action<string> say, string assets) => Kept($"{Key(info)}|{assets}", say, s => LoadFresh(info, s, assets));

    // ---- v0.3.7 (F43): kinds kept between battles ---------------------------------------------------------------------------------------------------------------------
    // The menu's battle and the war after it loaded the same 92-104 kinds (597 MB, about 22 s) twice. What is read from the files and baked on the processor is kept here,
    // by kind and folder, for the next battle; only what lives on the card is made again (CrowdPass). One copy: the battles never stand at once (PlayApp.TearDown frees the
    // old picture first). The pass's own numbers on a kind (FirstRow, FirstLook) are set again by each new pass. A kind whose load threw is not kept: it is tried again. A kind the
    // loader made anyway (a stand-in for a missing or broken file) is kept, with the lines its load wrote; a battle that takes it writes them again, so each battle's log tells the same.
    private sealed record KeptKind(CrowdKind Kind, string[] Said);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<KeptKind>> KeptKinds = Made();
    private static System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<KeptKind>> Made() { AppDomain.CurrentDomain.ProcessExit += (_, _) => ForgetKept(); return new(); } // freed on exit
    private static int _keptHits;
    /// <summary>v0.3.7 (F43): kinds taken from the last battles since this was last read (for the log), and kinds kept now.</summary>
    public static int TakeKeptHits() => Interlocked.Exchange(ref _keptHits, 0);
    public static int KeptCount => KeptKinds.Count;
    /// <summary>v0.3.7 (F43): lets every kept kind go (the game is closing).</summary>
    public static void ForgetKept() { KeptKinds.Clear(); ReadClips.Clear(); lock (KeptPoses) KeptPoses.Clear(); }
    /// <summary>v0.3.11 (load): this kind is neither kept nor being made.</summary>
    public static bool Missing(KindInfo info) => !KeptKinds.ContainsKey($"{Key(info)}|{AssetFolder.Find()}");
    /// <summary>v0.3.11 (load): makes a kind before anybody asks (CrowdAhead). Whoever asks meanwhile waits for it; its lines come when it is asked for, and it isn't counted as kept from the last battle.</summary>
    public static void Ahead(KindInfo info)
    {
        var assets = AssetFolder.Find(); var key = $"{Key(info)}|{assets}"; if (KeptKinds.ContainsKey(key)) return;
        try { Kept(key, _ => { }, s => { Early[key] = true; return LoadFresh(info, s, assets); }); } catch (Exception e) when (e is not OutOfMemoryException) { Early.TryRemove(key, out _); } // tried again, and said, when it is asked for
    }
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Early = new();
    /// <summary>v0.3.11 (load): a clip is read once: the riflemen's 204 were read for each of twelve bodies. Nobody changes one after it is read.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<AnimClip>> ReadClips = new(StringComparer.OrdinalIgnoreCase);
    private static AnimClip Clip(string path) { try { return ReadClips.GetOrAdd(path, p => new Lazy<AnimClip>(() => AnimClip.Load(p))).Value; } catch { ReadClips.TryRemove(path, out _); throw; } }
    /// <summary>v0.3.11 (load): bodies with the same bones and clips have the same baked poses (18 of the 42 men and bugs have another's, 370 MB of 590): one array for them all, here and on the card (CrowdPass).</summary>
    private static readonly List<Vector4[]> KeptPoses = [];
    private static Vector4[] Same(Vector4[] rows)
    {
        if (rows.Length < 4096) return rows;
        lock (KeptPoses) // one at a time: bodies of the same clips are baked at the same moment
        {
            foreach (var p in KeptPoses) if (p.Length == rows.Length && System.Runtime.InteropServices.MemoryMarshal.AsBytes(p.AsSpan()).SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(rows.AsSpan()))) return p;
            KeptPoses.Add(rows); return rows;
        }
    }
    private static string Key(KindInfo i) => FormattableString.Invariant($"{i.Name}|{i.Side}|{i.IsPlace}|{i.Radius:R}|{i.Height:R}|{string.Join(",", i.Looks)}|{string.Join(",", i.Parts)}|{BetweenShare:R}"); // v0.3.8 (speed back, P4): the in-between level depends on it
    private static CrowdKind Kept(string key, Action<string> say, Func<Action<string>, CrowdKind> make)
    {
        var fresh = new Lazy<KeptKind>(() => { var said = new List<string>(); var kind = make(line => { lock (said) said.Add(line); say(line); }); lock (said) return new KeptKind(kind, [.. said]); },
            LazyThreadSafetyMode.ExecutionAndPublication);
        var lazy = KeptKinds.GetOrAdd(key, fresh);
        try
        {
            var kept = lazy.Value; if (ReferenceEquals(lazy, fresh)) return kept.Kind;
            if (!Early.TryRemove(key, out _)) Interlocked.Increment(ref _keptHits); foreach (var line in kept.Said) say(line); // its load's lines again (a stand-in's BROKEN FILE / MISSING FILE stays in this battle's log)
            return kept.Kind;
        }
        catch { KeptKinds.TryRemove(new KeyValuePair<string, Lazy<KeptKind>>(key, lazy)); throw; }
    }

    private static CrowdKind LoadFresh(KindInfo info, Action<string> say, string assets)
    {
        if (info.Name == "plough") return PloughKind(info, say, assets); // Build 5 (item 35): one loader for the Plough, its hull and its arm's chain, or the stand-in boxes (CrowdPlough.cs)
        var kind = LoadOne(info, say, assets); if (kind.Source.Model.Path.StartsWith("generated:", StringComparison.Ordinal)) return kind;
        Vehicle(kind, info, say, assets); return kind;
    }

    private static CrowdKind LoadOne(KindInfo info, Action<string> say, string assets)
    {
        var glb = Path.Combine(assets, "models", info.Name + ".glb");
        // Build 4 (item 11): a kind without files of its own that is drawn as another (the colony's colonist is a worker, never a rifleman).
        if (!File.Exists(glb) && DrawnAs.TryGetValue(info.Name, out var like) && File.Exists(Path.Combine(assets, "models", like + ".glb")))
        {
            try { return Bake(info, FromFiles(info with { Name = like }, assets, Path.Combine(assets, "models", like + ".glb")), say); }
            catch (AssetException e) { say($"BROKEN FILE for {info.Name} (drawn as {like}), drawn as a stand-in: {e.Message}"); }
        }
        if (info.Name == "truck" && !File.Exists(Path.ChangeExtension(glb, ".body.json"))) return Bake(info, Truck(info.Height, info.Radius), say);
        if (info.Name == "plough") return PloughKind(info, say, assets); // Build 5 (item 35): the hull and its arm, or the stand-in boxes (CrowdPlough.cs)
        // Crash guards only, never a look: drawn when the howitzer tank's or the Ox's files are missing (v0.1.2: both have real models, tools/blender/build_howitzer_tank.py and build_ox.py).
        if (info.Name == "howitzer_tank" && !File.Exists(glb)) return Bake(info, Tank(info.Name, 7.2f, 3.4f, 2.4f, 1.3f, 6.5f, true), say);
        if (info.Name == "battle_tank" && !File.Exists(glb)) return Bake(info, Tank(info.Name, 7.6f, 3.6f, 2.2f, 1.1f, 4.8f, false), say);
        if (info.Name == "thatch" && !File.Exists(glb)) return Bake(info, Tank(info.Name, 6.0f, 3.0f, 2.0f, 1.2f, 2.2f, false), say); // v0.3.4 (v034-thatch): crash guard only (its model: tools/blender/build_thatch.py)
        if (File.Exists(glb))
        {
            try { return Bake(info, FromFiles(info, assets, glb), say); }
            catch (AssetException e) { say($"BROKEN FILE for {info.Name}, drawn as a stand-in: {e.Message}"); }
        }
        var source = info.Side == Side.Bugs ? CrowdInsect.Make(info.Name, info.Height) : info.Height < 2.4f ? Soldier(assets) : Crate(info.Height, info.Radius);
        return Bake(info, source, say);
    }

    // ---- Files ------------------------------------------------------------------------------------------------------------

    /// <summary>Build 5 (fp W1): a man's first-person models, "x.fp" (his arms and rifle as the eye sees them) and "x.legs" (his body below the eye), play x's clips and wear x's
    /// textures; every other name is itself.</summary>
    public static string ViewOf(string name) { var b = name.EndsWith(".fp", StringComparison.Ordinal) ? name[..^3] : name.EndsWith(".legs", StringComparison.Ordinal) ? name[..^5] : name; return SameBody.GetValueOrDefault(b, b); }

    /// <summary>v0.1.2 (humans W5): kinds of soldier drawn in another's body and clips (the marksman, the short gun and the launcher are riflemen with another weapon); each has
    /// its own first-person file. The officer has his own body but the sergeant's clips (<see cref="ClipsOf"/>).</summary>
    public static readonly IReadOnlyDictionary<string, string> SameBody = new Dictionary<string, string> { ["soldier_marksman"] = "soldier_rifle", ["soldier_shortgun"] = "soldier_rifle", ["soldier_launcher"] = "soldier_rifle" };
    public static readonly IReadOnlyDictionary<string, string> SameClips = new Dictionary<string, string> { ["soldier_officer"] = "soldier_sergeant", ["worker_hangar"] = "worker", ["soldier_flyer"] = "worker" /* v0.3.10 (v0310-art-crew) */ };
    /// <summary>Whose clip files a kind plays (assets/anim/&lt;ClipsOf&gt;_&lt;clip&gt;.wlanim).</summary>
    public static string ClipsOf(string name) { var b = ViewOf(name); return SameClips.GetValueOrDefault(b, b); }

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
                        var path = Path.Combine(assets, "anim", $"{ClipsOf(info.Name)}_{clip}.wlanim"); var loaded = Clip(path);
                        (model.Skeleton ?? throw new AssetException(glb, "it has clips but no skin")).Require(loaded, path); byName[clip] = n = clips.Count; clips.Add(loaded);
                    }
                    acts[i == 0 ? a.Name : $"{a.Name}{i + 1}"] = new CrowdAct(n, a.Value.TryGetProperty("speed"u8, out var s) ? s.GetSingle() : 0, a.Value.TryGetProperty("hold"u8, out var h) && h.GetBoolean());
                }
            }
            // A man's extra clips (the idle poses' kneeling and lying watch, the baked thrown falls, the Mixamo moves the picture plays: IdleTable.ExtraClips, ThrownClips.Names) are
            // listed in his body file ("extras"), his own file first, else the shared one. v0.1.2 (humans W5): a listed clip that is missing or doesn't fit is a load error naming
            // the file, never skipped.
            var extra = new Dictionary<string, int>();
            if (info.Side == Side.Humans && model.Skeleton is { } skin)
            {
                if (!root.TryGetProperty("extras"u8, out var extras)) throw new AssetException(json, "a man's body file must list his extra clips (\"extras\")");
                foreach (var e in extras.EnumerateArray())
                {
                    var name = e.GetString()!; var path = Path.Combine(assets, "anim", $"{ClipsOf(info.Name)}_{name}.wlanim"); if (!File.Exists(path) && !IdleTable.OwnOnly.Contains(name)) path = Path.Combine(assets, "anim", $"{name}.wlanim");
                    if (!File.Exists(path)) throw new AssetException(path, $"the extra clip '{name}' is missing");
                    var loaded = Clip(path); skin.Require(loaded, path); extra[name] = clips.Count; clips.Add(loaded);
                }
            }
            // v0.1.2 (kills W3, B7 2.6): the kill clips. A fighting bug's own, one for each of its moves (assets/anim/<kind>_kill_<move>.wlanim): a missing one is a load error naming the file.
            // A man's (killed_<move>, knocked_<way>, torn_lower) are shared by every human kind, like the thrown falls; the humans track makes them on the new skeleton (until then a man
            // plays his own Wounded and death clips, held where the bug holds him).
            if (info.Side == Side.Bugs) foreach (var move in KillClips.Of(info.Name))
                {
                    var path = Path.Combine(assets, "anim", $"{ClipsOf(info.Name)}_{move}.wlanim"); if (!File.Exists(path)) throw new AssetException(path, "the kill clip is missing (data/battle/kills.json)");
                    var loaded = Clip(path); (model.Skeleton ?? throw new AssetException(glb, "it has clips but no skin")).Require(loaded, path); extra[move] = clips.Count; clips.Add(loaded);
                }
            if (info.Side == Side.Humans && model.Skeleton is { } man)
                foreach (var name in KillClips.Men)
                {
                    var path = Path.Combine(assets, "anim", $"{ClipsOf(info.Name)}_{name}.wlanim"); if (!File.Exists(path)) path = Path.Combine(assets, "anim", $"{name}.wlanim"); // v0.1.2 (humans W5): every man has every one
                    if (!File.Exists(path)) throw new AssetException(path, $"the man's kill clip '{name}' is missing (tools/killbake, data/battle/kills.json)");
                    var loaded = Clip(path); man.Require(loaded, path); extra[name] = clips.Count; clips.Add(loaded);
                }
            var parts = new List<(string, string[])>();
            var partMaterials = new Dictionary<int, (string, bool)>();
            if (root.TryGetProperty("parts"u8, out var list)) foreach (var p in list.EnumerateArray())
                {
                    var partName = p.GetProperty("name"u8).GetString()!; parts.Add((partName, p.TryGetProperty("joints"u8, out var pj) ? [.. pj.EnumerateArray().Select(j => j.GetString()!)] : []));
                    foreach (var (key, shows) in new[] { ("materials", false), ("shows", true) }) if (p.TryGetProperty(key, out var pm)) foreach (var m in pm.EnumerateArray()) partMaterials[m.GetInt32()] = (partName, shows); // v0.1.8 (fp)
                }
            var sockets = new Dictionary<string, string>(); if (root.TryGetProperty("sockets"u8, out var so)) foreach (var s in so.EnumerateObject()) sockets[s.Name] = s.Value.GetString()!;
            var looks = new Dictionary<string, CrowdLook>();
            if (root.TryGetProperty("looks"u8, out var lo)) foreach (var l in lo.EnumerateObject().Where(l => l.Value.TryGetProperty("shell"u8, out _))) // a look without a shell colour leaves the textures as they are
                looks[l.Name] = new CrowdLook(Coat(l.Value.GetProperty("shell"u8)), Number(l.Value, "rough", 0.7f), Number(l.Value, "metal", 0), l.Value.TryGetProperty("wear"u8, out var w) ? CrowdLook.EarthyWear(Colour(w)) : new Vector3(0.36f, 0.30f, 0.22f));
            var glow = root.TryGetProperty("glow"u8, out var g) ? Colour(g) : Vector3.Zero;
            // A point with a socket's name ("muzzle": [x, y, z]) says where on its joint the socket is.
            var points = sockets.Keys.Where(k => root.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.Array).ToDictionary(k => k, k => Colour(root.GetProperty(k)));
            CrowdCoat? coat = null;
            // Build 4: "machine" (the Ox) is the soldier's channels, but its accent (the roof plate) is coloured on both sides.
            if (root.TryGetProperty("paint"u8, out var pa) && pa.GetProperty("zones"u8).GetString() is "soldier" or "machine")
            {
                var set = Path.Combine(assets, "textures", "models", ViewOf(Path.GetFileNameWithoutExtension(glb)), "body", "paint.png"); if (!File.Exists(set)) throw new AssetException(set, "the paint mask is missing (docs/BODIES.md)");
                coat = new CrowdCoat(set, Colour(pa.GetProperty("bare"u8)), Colour(pa.GetProperty("rim"u8)), pa.TryGetProperty("number"u8, out var nu) ? new Vector4(nu[0].GetSingle(), nu[1].GetSingle(), nu[2].GetSingle(), nu[3].GetSingle()) : default)
                { Own = pa.TryGetProperty("own"u8, out var own) ? new Vector4(Colour(own), 1) : default, Machine = pa.GetProperty("zones"u8).GetString() == "machine" }; // Build 4: the worker's smock, its own zone (default pale)
            }
            string[] stowed = root.TryGetProperty("stowed"u8, out var st) ? [.. st.EnumerateArray().Select(j => j.GetString()!)] : [];
            var held = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("held"u8, out var he)) foreach (var h in he.EnumerateObject()) // v0.1.6 (fp): a listed clip that isn't one of his extras is a load error naming the file
                    held[h.Name] = extra.TryGetValue(h.Value.GetString()!, out var hc) ? hc : throw new AssetException(json, $"the held clip '{h.Value.GetString()}' is not one of its extras");
            var sprintOnAim = root.TryGetProperty("sprintOnAim"u8, out var soa) && soa.ValueKind == JsonValueKind.True;
            return new CrowdSource(model, [.. clips], acts, parts, sockets, looks, glow, false) { Points = points, Coat = coat, Extra = extra, Stowed = stowed, Held = held, PartMaterials = partMaterials, SprintOnAim = sprintOnAim };
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException or IndexOutOfRangeException or ArgumentException)
        {
            throw new AssetException(json, e.Message, e);
        }
        static Vector3 Coat(JsonElement e) => CrowdLook.Earthy(Colour(e));
        static Vector3 Colour(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        static float Number(JsonElement e, string name, float other) => e.TryGetProperty(name, out var v) ? v.GetSingle() : other;
    }

    /// <summary>Kinds drawn with another kind's files when they have none of their own.</summary>
    public static readonly IReadOnlyDictionary<string, string> DrawnAs = new Dictionary<string, string> { ["colonist"] = "worker", ["battle_tank"] = "ox_hull", ["howitzer_tank"] = "howitzer_tank_hull", ["thatch"] = "thatch_hull" /* v0.3.4 (v034-thatch) */,
        ["soldier_marksman"] = "soldier_rifle", ["soldier_shortgun"] = "soldier_rifle", ["soldier_launcher"] = "soldier_rifle" }; // v0.1.2 (humans W5): riflemen with another weapon // Build 4: the Ox is the b4-tankmodel model (its turret and gun ride it: Pieces); v0.1.2 (vehiclelook): the howitzer tank is its own model the same way. The Plough has its own loader (CrowdPlough.cs)

    /// <summary>A person without files of his own wears the rifleman. Nothing falls back to WinterLine's soldiers.</summary>
    private static CrowdSource Soldier(string assets) => FromFiles(new KindInfo("soldier_rifle", Side.Humans, false, 0.4f, 1.85f, ["standard"], []), assets, Path.Combine(assets, "models", "soldier_rifle.glb"));

    /// <summary>STAND-IN for a vehicle without files: a riveted box of the right size.</summary>
    private static CrowdSource Crate(float height, float radius) => Still("crate", "metal", Boxes([(new Vector3(0, height * 0.45f, 0), new Vector3(radius * 0.9f, height * 0.35f, radius * 0.45f)), (new Vector3(-radius * 0.2f, height * 0.85f, 0), new Vector3(radius * 0.4f, height * 0.15f, radius * 0.35f))]));

    /// <summary>STAND-IN: one sees which end is the front, and the bed is open for what it carries.</summary>
    private static CrowdSource Truck(float h, float r) => Still("truck", "metal", Boxes([
        (new Vector3(r * 1.05f, h * 0.58f, 0), new Vector3(r * 0.45f, h * 0.40f, r * 0.62f)), (new Vector3(r * 1.62f, h * 0.36f, 0), new Vector3(r * 0.16f, h * 0.16f, r * 0.55f)), (new Vector3(-r * 0.35f, h * 0.31f, 0), new Vector3(r * 1.35f, h * 0.06f, r * 0.66f)),
        (new Vector3(-r * 0.55f, h * 0.45f, r * 0.64f), new Vector3(r * 1.1f, h * 0.12f, 0.05f)), (new Vector3(-r * 0.55f, h * 0.45f, -r * 0.64f), new Vector3(r * 1.1f, h * 0.12f, 0.05f)), (new Vector3(-r * 1.65f, h * 0.45f, 0), new Vector3(0.05f, h * 0.12f, r * 0.66f)),
        .. new[] { 1.1f, -0.7f, -1.3f }.SelectMany(x => new[] { -1, 1 }.Select(s => (new Vector3(x * r, h * 0.17f, s * r * 0.60f), new Vector3(r * 0.24f, h * 0.17f, r * 0.12f))))]));

    /// <summary>Build 5 (item 20, the sower track): the Sower, drawn for a truck body the rules mark as one (BodyView.Look 1). The model art is approved and in (6 Dec 2026; vehicles-wire W4
    /// wires it); this STAND-IN is drawn only when its files are missing or broken: the truck's boxes with a slatted blast plate behind the cab, a turntable post on the bed and, riding it as the Ox's turret and gun ride its hull (CrowdPieces.cs), a box
    /// rack of 4 x 4 open rails that faces forward over the cab and tilts with the rack's elevation. Its 16 rods (one a rocket) and its two legs are drawn by the crowd (CrowdPart.cs).
    /// Readable: cab in front, rack up or down, how many rockets are left, legs down or up. Each colour is its own tinted material; the band at the rack's mouth is orange here (the
    /// model's band wears the scheme's band zone, CrowdPaint.SowerBand).</summary>
    public static CrowdKind Sower(KindInfo truck, Action<string> say) { var assets = AssetFolder.Find(); return Kept($"sower|{Key(truck)}|{assets}", say, s => Sower(truck, s, assets)); } // v0.3.7 (F43): kept too

    /// <summary>Build 5 (C4, vehicles-wire): the Sower's model when its files are there (sower_hull.glb with its mount and rack riding it, its rockets, legs and variants, sower.vehicle.json);
    /// else, or when they are broken (said), the stand-in below.</summary>
    public static CrowdKind Sower(KindInfo truck, Action<string> say, string assets)
    {
        if (File.Exists(Path.Combine(assets, "models", "sower_hull.glb")))
        {
            var model = Load(truck with { Name = "sower_hull" }, say, assets); if (model.Source.Model.Path.EndsWith("sower_hull.glb", StringComparison.OrdinalIgnoreCase) && model.Pieces.Length >= 2) return model;
            say("BROKEN FILE for sower_hull: the Sower is drawn as boxes");
        }
        float h = truck.Height, r = truck.Radius; var info = truck with { Name = "sower" };
        (string Material, Vector4 Tint)[] paints = [("metal", new(0.10f, 0.10f, 0.105f, 1)), ("metal", new(0.05f, 0.05f, 0.055f, 1)), ("paint", new(0.92f, 0.42f, 0.08f, 1)), ("metal", new(0.24f, 0.24f, 0.25f, 1))];
        var body = new List<(Vector3, Vector3)> { (new(r * 1.05f, h * 0.58f, 0), new(r * 0.45f, h * 0.40f, r * 0.62f)), (new(r * 1.62f, h * 0.36f, 0), new(r * 0.16f, h * 0.16f, r * 0.55f)), (new(-r * 0.35f, h * 0.31f, 0), new(r * 1.35f, h * 0.06f, r * 0.66f)) };
        var dark = new List<(Vector3, Vector3)>(); foreach (var x in new[] { 1.1f, -0.7f, -1.3f }) foreach (var s in new[] { -1, 1 }) dark.Add((new(x * r, h * 0.17f, s * r * 0.60f), new(r * 0.24f, h * 0.17f, r * 0.12f)));
        for (var k = 0; k < 5; k++) dark.Add((new(r * 0.52f, h * 0.62f + k * h * 0.075f, 0), new(0.04f, h * 0.025f, r * 0.6f))); // the blast plate's slats behind the cab
        foreach (var s in new[] { -1, 1 }) dark.Add((new(-r * 1.55f, h * 0.42f, s * r * 0.62f), new(0.14f, h * 0.06f, 0.14f))); // the legs' sockets at the back corners
        var hull = Generated("sower", [body, dark], paints, new Vector3(-r * 1.7f, 0, -r * 0.7f), new Vector3(r * 1.8f, h, r * 0.7f));
        var post = Generated("sower_turntable", [[(new(0, 0.42f, 0), new(0.28f, 0.42f, 0.28f))], [(new(0, 0.86f, 0), new(0.55f, 0.04f, 0.55f))]], paints, new Vector3(-0.6f, 0, -0.6f), new Vector3(0.6f, 0.9f, 0.6f));
        var rack = new List<(Vector3, Vector3)> { (new(0.4f, 0, 0.47f), new(1.1f, 0.33f, 0.03f)), (new(0.4f, 0, -0.47f), new(1.1f, 0.33f, 0.03f)), (new(0.4f, 0.33f, 0), new(1.1f, 0.03f, 0.47f)), (new(0.4f, -0.33f, 0), new(1.1f, 0.03f, 0.47f)) };
        foreach (var y in new[] { -0.16f, 0f, 0.16f }) rack.Add((new(0.4f, y, 0), new(1.05f, 0.012f, 0.46f))); foreach (var z in new[] { -0.24f, 0f, 0.24f }) rack.Add((new(0.4f, 0, z), new(1.05f, 0.32f, 0.012f))); // the rails
        var band = new List<(Vector3, Vector3)> { (new(1.46f, 0, 0.48f), new(0.05f, 0.35f, 0.02f)), (new(1.46f, 0, -0.48f), new(0.05f, 0.35f, 0.02f)), (new(1.46f, 0.35f, 0), new(0.05f, 0.02f, 0.48f)), (new(1.46f, -0.35f, 0), new(0.05f, 0.02f, 0.48f)) };
        var frame = Generated("sower_rack", [[], rack, band], paints, new Vector3(-0.7f, -0.4f, -0.5f), new Vector3(1.6f, 0.4f, 0.5f));
        var kind = Bake(info, hull, say); kind.Pieces = [Bake(info with { Name = "sower_turntable" }, post, say), Bake(info with { Name = "sower_rack" }, frame, say)];
        kind.TurretAt = new Vector3(-0.8f, h * 0.37f, 0); kind.GunAt = new Vector3(0, 2.9f - h * 0.37f, 0); return kind; // the rack's pivot 2.9 m up and 0.8 m behind the middle (BattleSim RackUp, RackBack)
    }

    /// <summary>The Sower's rods in its rack (BattleSim.War.Armed.cs): where rod <paramref name="k"/> of 16 lies in the rack's frame (+X along the rails).</summary>
    public static Vector3 SowerRod(int k) => new(0.35f, -0.24f + 0.16f * (k / 4 % 4), -0.36f + 0.24f * (k % 4));

    /// <summary>A model of tinted boxes: each list wears its own of <paramref name="paints"/>.</summary>
    private static CrowdSource Generated(string name, List<(Vector3, Vector3)>[] parts, (string Material, Vector4 Tint)[] paints, Vector3 min, Vector3 max)
    {
        var model = new Model
        {
            Path = "generated:" + name, Materials = [.. paints.Select(p => new ModelMaterial(p.Material, p.Tint, 0.7f, p.Material == "metal" ? 0.5f : 0, false, 0.5f, false))],
            Lods = [new ModelLod("LOD0", [.. parts.Select((b, i) => (b, i)).Where(p => p.b.Count > 0).Select(p => Boxes(p.b) with { Material = p.i })])], BoundsMin = min, BoundsMax = max, Radius = MathF.Max(max.Length(), min.Length()),
        };
        return new CrowdSource(model, [], [], [], [], [], Vector3.Zero, false);
    }

    /// <summary>A tank as plain boxes, facing +X like the Plough: a dark hull on two tracks, a turret box riding on it and its gun, an orange front plate so its front reads.
    /// Long, wide, hull high, turret high, gun long (m). Howitzer: a long, thick barrel set high. Until the model tracks replace it.</summary>
    private static CrowdSource Tank(string name, float length, float width, float hull, float turret, float gun, bool howitzer)
    {
        (string Material, Vector4 Tint)[] paints = [("metal", new(0.06f, 0.06f, 0.065f, 1)), ("metal", new(0.13f, 0.13f, 0.13f, 1)), ("paint", new(0.86f, 0.85f, 0.80f, 1)), ("paint", new(0.92f, 0.42f, 0.08f, 1))];
        float l = length / 2, w = width / 2, h = hull / 2, track = 0.45f;
        var black = new List<(Vector3, Vector3)> { (new(0, track + h, 0), new(l * 0.92f, h, w * 0.8f)), (new(-l * 0.1f, hull + track + turret / 2, 0), new(l * 0.42f, turret / 2, w * 0.62f)) };
        var soot = new List<(Vector3, Vector3)> { (new(0, track, w * 0.9f), new(l, track, w * 0.18f)), (new(0, track, -w * 0.9f), new(l, track, w * 0.18f)) };
        var bore = howitzer ? 0.22f : 0.12f; var white = new List<(Vector3, Vector3)> { (new(l * 0.32f + gun / 2, hull + track + turret * (howitzer ? 0.75f : 0.5f), 0), new(gun / 2, bore, bore)) };
        var orange = new List<(Vector3, Vector3)> { (new(l * 0.95f, track + h, 0), new(0.06f, h * 0.8f, w * 0.75f)), (new(-l * 0.1f, hull + track + turret + 0.02f, 0), new(l * 0.2f, 0.03f, w * 0.3f)) };
        List<(Vector3, Vector3)>[] parts = [black, soot, white, orange]; var top = hull + track + turret; var front = l * 0.32f + gun;
        var model = new Model
        {
            Path = "generated:" + name, Materials = [.. paints.Select(p => new ModelMaterial(p.Material, p.Tint, 0.7f, p.Material == "metal" ? 0.5f : 0, false, 0.5f, false))],
            Lods = [new ModelLod("LOD0", [.. parts.Select((b, i) => Boxes(b) with { Material = i })])], BoundsMin = new Vector3(-l, 0, -w), BoundsMax = new Vector3(MathF.Max(l, front), top, w), Radius = MathF.Max(l, front),
        };
        return new CrowdSource(model, [], [], [], [], [], Vector3.Zero, false);
    }

    /// <summary>A heap of lumps about a metre across, coloured by its look: the carried load.</summary>
    public static CrowdSource Heap()
    {
        var d = new Dice(7); var boxes = new List<(Vector3, Vector3)>();
        for (var i = 0; i < 16; i++) { var a = d.Range(0, MathF.Tau); var r = MathF.Sqrt(d.Unit()) * 0.36f; var s = d.Range(0.08f, 0.17f); boxes.Add((new Vector3(MathF.Cos(a) * r, 0.05f + (0.40f - r) * d.Range(0.4f, 0.9f), MathF.Sin(a) * r), new Vector3(s, s * 0.8f, s * d.Range(0.7f, 1.2f)))); }
        return Still("load", "leather", Boxes(boxes, d)) with { Painted = true };
    }

    /// <summary>STAND-IN prop: one plain box of a colour (binoculars, rank bars, kit). Carried on a man's joint by the crowd, like a load.</summary>
    public static CrowdSource Prop(string name, Vector3 half, CrowdLook look) => Still(name, "leather", Boxes([(Vector3.Zero, half)])) with { Painted = true, Looks = new() { ["plain"] = look } };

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
        // v0.1.8 (fp): a part made of materials alone (the first-person cell) is the picture's own, never the simulation's: it takes the next bit after the simulation's parts.
        foreach (var (name, joints) in source.Parts) if (joints.Length == 0 && Array.IndexOf(partNames, name) < 0) { partNames = [.. partNames, name]; partJoint = [.. partJoint, -1]; }
        foreach (var (name, joints) in source.Parts)
        {
            var bit = Array.IndexOf(partNames, name); if (bit < 0) { say($"{info.Name}: the simulation knows no part '{name}', so it never comes off"); continue; }
            if (bit > 15) throw new AssetException(model.Path, "more than 16 breakable parts"); if (joints.Length == 0) continue; foreach (var j in joints) partOf[Joint(j)] = (byte)bit; partJoint[bit] = Joint(joints[0]);
        }
        var partOfMaterial = new Dictionary<int, uint>(); // v0.1.8 (fp): CrowdLod.Pack's part of a material's every point (16 + bit: seen only while that part is lost)
        foreach (var (m, (name, shows)) in source.PartMaterials) if (Array.IndexOf(partNames, name) is var mb and >= 0 and < 16) partOfMaterial[m] = (shows ? 16u : 0u) + (uint)mb; else say($"{info.Name}: material {m}'s part '{name}' is not one of its parts");
        foreach (var (name, i) in partNames.Select((p, i) => (p, i))) if (partJoint[i] < 0 && source.Parts.Count > 0 && !source.PartMaterials.Values.Any(v => v.Part == name)) say($"{info.Name}: part '{name}' is missing from its files");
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
        rows = Same(rows); // v0.3.11 (load)

        var acts = new Play[Enum.GetValues<Act>().Length][];
        Play[] Own(Act a) => [.. source.Acts.Where(p => p.Key.TrimEnd('1', '2', '3', '4', '5', '6', '7', '8', '9').Equals(a.ToString(), StringComparison.OrdinalIgnoreCase)).OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new Play((byte)p.Value.Clip, p.Value.Speed > 0 ? p.Value.Speed : a is Act.Walk or Act.Run or Act.Crawl or Act.Carry or Act.TeamCarry or Act.CrateCarry ? source.Clips[p.Value.Clip].GroundSpeed : 0, p.Value.Hold || a == Act.Dead))];
        foreach (var act in Enum.GetValues<Act>())
        {
            Act[] chain = act switch
            {
                Act.Run => [Act.Run, Act.Walk, Act.Idle], Act.Walk => [Act.Walk, Act.Run, Act.Idle], Act.Crawl or Act.Carry => [act, Act.Walk, Act.Run, Act.Idle], Act.Fire or Act.Reload or Act.TakeCover => [act, Act.Aim, Act.Idle],
                Act.Fly => [act, Act.Run, Act.Idle], Act.Dead => [act], Act.Work => [act, Act.Strike, Act.Idle], Act.Dig => [act, Act.Work, Act.Strike, Act.Idle],
                Act.Lift or Act.SetDown or Act.Feed => [act, Act.Lift, Act.Work, Act.Idle], Act.TeamCarry => [act, Act.Carry, Act.Walk, Act.Run, Act.Idle], Act.CrateLift => [act, Act.Lift, Act.Work, Act.Idle], Act.CrateLower => [act, Act.SetDown, Act.Lift, Act.Work, Act.Idle], Act.CrateCarry => [act, Act.TeamCarry, Act.Carry, Act.Walk, Act.Idle], /* v0.1.2 (crates W2): a crate team's lift, carry and lower until their own clips come (humans W5) */ Act.Drag => [act, Act.Walk, Act.Idle], /* v0.1.2 (artillery W2): a gun crew dragging its gun, until the humans track's "drag" clip comes */ Act.Stack => [act, Act.Aim, Act.Idle], Act.EnterRoom => [act, Act.Run, Act.Walk, Act.Idle], Act.WindowAim => [act, Act.TakeCover, Act.Aim, Act.Idle], Act.Ramp => [act, Act.Walk, Act.Run, Act.Idle], Act.Hand => [act, Act.Lift, Act.Work, Act.Idle], Act.Loot => [act, Act.Work, Act.Idle], /* v0.1.2 (Wave 5 join): the sergeant's hand over and kneel at a body, on hand_over and kneel_body */ Act.Climb => [act, Act.Run, Act.Walk, Act.Idle], Act.Lay or Act.Swab => [act, Act.Work, Act.Idle], Act.Load or Act.Pull => [act, Act.Lift, Act.Work, Act.Idle], Act.Ears => [act, Act.TakeCover, Act.Idle], /* v0.1.6 (crews): a gun's crew at work, on the crew_ clips */ Act.Haul => [act, Act.Drag, Act.Idle], Act.Land => [act, Act.Fly, Act.Idle], Act.Fall => [act, Act.Flinch, Act.Idle], /* v0.3.3 (contract): v033-pit's haulers; v033-bomber's landing and falling Mourner */ Act.Brace => [act, Act.Idle], Act.Skid => [act, Act.Run, Act.Idle], Act.Stumble => [act, Act.Flinch, Act.Idle], Act.Ready => [act, Act.Strike, Act.Idle], /* v0.3.1 (v031-melee, plan 07 D.1): a big bug's charge cue, skid and stumble; a small bug's cocked weapon */ /* v0.1.2 (rooms W4): stacked at a door, going in, under a window's sill, on a ramp, climbing a wall, until their own clips come (humans W5: stack_door, enter_room, window_aim, ramp; bugs: climb) */
                // v0.3.9 (contract two): the medics', motions' and signs' acts, until their own clips come (v039-motions)
                Act.Bandage or Act.Tend or Act.Compress => [act, Act.Loot, Act.Work, Act.Idle], Act.DragMan => [act, Act.Haul, Act.Drag, Act.Walk, Act.Idle], Act.Dragged or Act.OnStretcher or Act.CallMedic => [act, Act.Wounded, Act.Idle],
                Act.BearFront or Act.BearBack => [act, Act.TeamCarry, Act.Carry, Act.Walk, Act.Idle], Act.DropIn or Act.Vault => [act, Act.Run, Act.Walk, Act.Idle], Act.PopUp or Act.LeanLeft or Act.LeanRight => [act, Act.Aim, Act.Idle],
                Act.BlindFire => [act, Act.Fire, Act.Aim, Act.Idle],
                // v0.3.10 (v0310-clips): the air and ground crews, the ropes, a stretcher at the ramp
                Act.Pilot or Act.GunSeat => [act, Act.Ride, Act.Idle], Act.DoorGun => [act, Act.Aim, Act.Idle], Act.DoorGunFire => [act, Act.Fire, Act.Aim, Act.Idle], Act.DoorGunLow => [act, Act.DoorGun, Act.Aim, Act.Idle], Act.DoorGunLowFire => [act, Act.DoorGunFire, Act.Fire, Act.Aim, Act.Idle], Act.HangBomb or Act.TurnWinch => [act, Act.Work, Act.Idle],
                Act.PushTrolley => [act, Act.Walk, Act.Idle], Act.PinPlank => [act, Act.Dig, Act.Work, Act.Idle], Act.RopeLand => [act, Act.DropIn, Act.Idle], Act.StretcherOnLow or Act.StretcherOnHigh => [act, Act.SetDown, Act.Idle],
                Act.StretcherOffLow or Act.StretcherOffHigh => [act, Act.Lift, Act.Idle], Act.StretcherHeld => [act, Act.OnStretcher, Act.Wounded, Act.Idle],
                _ => [act, Act.Idle], // v0.1.2 (economy W1): a labourer's lift, set-down, feed and team carry until their own clips come (humans W5)
            };
            acts[(int)act] = chain.Select(Own).FirstOrDefault(p => p.Length > 0) ?? (act == Act.Dead ? [] : [new Play((byte)(clips.Length - 1), 0, true)]);
        }

        // Item 9: what each idle pose plays, for a soldier with his own clips. Crouch is his crouched walk held still.
        Play[]? poses = null;
        if (info.Side == Side.Humans && model.Skeleton is not null && !source.Painted && Own(Act.Idle) is { Length: > 0 } idle)
        {
            Play Pick(Play[] p, Play other) => p.Length > 0 ? p[0] : other; Play Held(Play p) => p with { Speed = 0, Hold = !source.Clips[p.Clip].Loops };
            Play? Extra(string name) => source.Extra.TryGetValue(name, out var c) ? new Play((byte)c, 0, !source.Clips[c].Loops) : null;
            var cover = Held(Pick(Own(Act.TakeCover), idle[0]));
            poses = new Play[IdleTable.PoseNames.Length];
            poses[(int)IdlePose.Idle] = idle[0] with { Speed = 0 }; poses[(int)IdlePose.Aim] = Pick(Own(Act.Aim), idle[0]) with { Speed = 0, Hold = false }; poses[(int)IdlePose.Cover] = cover;
            poses[(int)IdlePose.Prone] = Extra("prone_aim") ?? Held(Pick(Own(Act.Wounded), cover)); poses[(int)IdlePose.KneelAim] = Extra("kneel_aim") ?? cover;
            poses[(int)IdlePose.Crouch] = Extra("crouch_idle") ?? Pick(Own(Act.Walk), cover) with { Speed = 0, Hold = true }; poses[(int)IdlePose.Reload] = Pick(Own(Act.Reload), idle[0]) with { Speed = 0, Hold = false };
        }
        // v0.1.2 (B11): the soldier's own low-stance clips (extras, his own files only).
        Play? Own_(string name, bool walks = false) => info.Side == Side.Humans && source.Extra.TryGetValue(name, out var c) ? new Play((byte)c, walks ? source.Clips[c].GroundSpeed : 0, false) : null;
        var between = IdleTable.BetweenClips.Select(b => source.Extra.TryGetValue(b, out var c) ? c : -1).ToArray();

        var lods = new List<CrowdLod>(); var given = model.Lods.Select(l => l.Parts).ToList(); var first = given[0].Sum(p => p.Indices.Length / 3);
        if (given.Count < 2 && first > 2500) { given.Add(Simpler(given[0], Math.Max(1800, first / 8))); }
        if (given.Count < 3 && first > 600) { given.Add(Simpler(given[^1], Math.Max(300, first / 60))); }
        var taken = given.Take(3).ToList();
        // v0.3.8 (speed back, P4): a level between the middle one and the far one, so a body just too big for the far level no longer carries the middle one's 3-10 times
        // the triangles. Its triangles sit BetweenShare of the way (as powers) from the middle level's to the far one's. It is drawn only up to the size the detail rule
        // gives it (CrowdPass), at most about 90 pixels across, and keeps texture seams and hard edges (CrowdLod.Coarser's seams). None when the two are close.
        if (taken.Count == 3 && Count(taken[1]) is var middle && Count(taken[2]) is var far && middle >= 2 * far)
        {
            var share = Math.Clamp(BetweenShare, 0.05f, 0.95f); var want = (int)MathF.Round(MathF.Pow(middle, 1 - share) * MathF.Pow(far, share));
            var inBetween = CrowdLod.Coarser(taken[1], want, seams: true); var got = Count(inBetween);
            if (got < middle && got > far) taken.Insert(2, inBetween);
        }
        foreach (var parts in taken) lods.Add(CrowdLod.Pack(model, parts, partOf, partOfMaterial));
        static IReadOnlyList<ModelPart> Simpler(IReadOnlyList<ModelPart> p, int t) => CrowdLod.Coarser(p, t);
        static int Count(IReadOnlyList<ModelPart> p) => p.Sum(q => q.Indices.Length / 3);

        // A sphere round everything the body does in any clip, from its simplest level.
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue); var coarse = new BodySpan(lods[^1].Points); // v0.3.11 (load): the same numbers, some forty times as fast
        for (var f = 0; f < frames; f += Math.Max(1, frames / 200)) coarse.Grow(rows, n, f, ref min, ref max);
        var rest = lods[0].Points.Aggregate((new Vector3(9e9f), new Vector3(-9e9f)), (a, p) => (Vector3.Min(a.Item1, p.Position), Vector3.Max(a.Item2, p.Position))); var box = rest.Item2 - rest.Item1;
        var looks = new CrowdLook[Math.Max(1, info.Looks.Count)]; var usual = source.Looks.GetValueOrDefault("plain") ?? source.Looks.Values.FirstOrDefault() ?? CrowdInsect.Looks["plain"];
        for (var i = 0; i < looks.Length; i++)
        {
            looks[i] = i < info.Looks.Count && source.Looks.TryGetValue(info.Looks[i], out var look) ? look : usual; if (source.Looks.Count > 0 && i < info.Looks.Count && !source.Looks.ContainsKey(info.Looks[i])) say($"{info.Name}: no look '{info.Looks[i]}' in its files, drawn plain");
        }
        var kind = new CrowdKind { Name = info.Name, Stems = info.Name == "bug_snuffer", Source = source, Human = info.Side == Side.Humans, Lods = [.. lods], Joints = n, Rows = rows, Clips = clips, Acts = acts, Poses = poses, CrouchWalk = Own_("crouch_walk", true), Moves = MotionClips.Of(Own_), Astern = [.. source.Clips.Select(c => c.CycleOffset is var o && c.Loops && o.Length() > 0.05f && o.X < 0.7f * o.Length()), false], KneelFire = Own_("kneel_fire"), KneelReload = Own_("kneel_reload"), ProneFire = Own_("prone_fire"), ProneReload = Own_("prone_reload"), CarryIdle = Own_("carry_idle"), CarryIdleSack = Own_("carry_idle_sack"), CrateCarryIdle = Own_("crate_carry_idle"), BoardWait = Own_("board_wait"), RideAim = Own_("ride_aim"), RideFire = Own_("ride_fire"), SeatLay = Own_("crew_lay_seat"), WoundedArm = Own_("wounded_arm"), WoundedLeg = Own_("wounded_leg"), UnarmedIdle = Own_("unarmed_idle"), UnarmedRun = Own_("unarmed_run", true), Between = between, Centre = (min + max) / 2, Radius = Vector3.Distance(min, max) / 2 * 1.03f, Across = MathF.Sqrt((box.X * box.Y + box.X * box.Z + box.Z * box.Y) / 3), Looks = looks };
        // v0.3.7 (F42): one sphere a clip, its frames sampled more closely than the whole kind's above (at most 32 steps a clip, and its last frame).
        var spheres = new Vector4[clips.Length]; var clipOf = new ushort[frames];
        for (var c = 0; c < clips.Length; c++)
        {
            var b = clips[c]; var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue); var step = Math.Max(1, b.Frames / 32);
            for (var f = 0; f < b.Frames; f += step) Grow(b.First + f); if ((b.Frames - 1) % step != 0) Grow(b.First + b.Frames - 1);
            for (var f = 0; f < b.Frames && b.First + f < frames; f++) clipOf[b.First + f] = (ushort)c;
            spheres[c] = lo.X > hi.X ? new Vector4(kind.Centre, kind.Radius) : new Vector4((lo + hi) / 2, Vector3.Distance(lo, hi) / 2 * 1.05f);
            void Grow(int f) => coarse.Grow(rows, n, f, ref lo, ref hi);
        }
        kind.ClipSpheres = spheres; kind.ClipOfFrame = clipOf;
        kind.Bind = [.. bones.InverseBind.Select(m => Matrix4x4.Invert(m, out var b) ? b : Matrix4x4.Identity)]; kind.JointAt = [.. kind.Bind.Select(b => b.Translation)]; kind.PartNames = partNames; kind.PartJoint = partJoint;
        kind.RifleBit = Array.IndexOf(partNames, "rifle"); foreach (var p in source.Stowed) if (Array.IndexOf(partNames, p) is var b and >= 0 and < 16) kind.StowedAlways |= (ushort)(1 << b);
        if (source.Sockets.TryGetValue("load", out var socket)) kind.LoadJoint = Joint(socket);
        say($"{info.Name}: {(model.Path.StartsWith("generated") ? "stand-in" : Path.GetFileName(model.Path))}, {string.Join(" / ", lods.Select(l => l.Triangles))} triangles, {n} joints, {source.Clips.Length} clips, {rows.Length * 16 / 1024} KB of poses, reaches {kind.Radius:F1} m");
        return kind;
    }

    /// <summary>Where a point carried wholly by one joint is at a baked frame, in the body's own frame. RT: public, so the ray meshes' skinning is checked against it (Render/Rt/RtCrowd.cs).</summary>
    public static Vector3 Posed(Vector4[] rows, int joints, int frame, int joint, Vector3 p)
    {
        if (frame < 0) return Dirtside.Anim.LiveRows.Posed(-frame - 1, joint, p); // v0.3.1 (v031-melee): a live ragdoll's or a still's pose (frames below 0)
        var o = (frame * joints + joint) * 3; var v = new Vector4(p, 1); return new Vector3(Vector4.Dot(v, rows[o]), Vector4.Dot(v, rows[o + 1]), Vector4.Dot(v, rows[o + 2]));
    }

    /// <summary>Where a bind-pose point carried by a joint is at a (fractional) baked frame, in the body's own frame.</summary>
    public Vector3 At(float frame, int joint, Vector3 p) { var f = (int)MathF.Floor(frame); var a = Posed(Rows, Joints, f, joint, p); var t = frame - f; return t <= 0 ? a : Vector3.Lerp(a, Posed(Rows, Joints, f + 1, joint, p), t); }

    /// <summary>How a joint has turned since the bind pose at a baked frame.</summary>
    public Quaternion TurnOf(float frame, int joint)
    {
        if (frame < -0.5f) return Dirtside.Anim.LiveRows.TurnOf(Dirtside.Anim.LiveRows.Decode(frame), joint); // v0.3.1 (v031-melee): a live ragdoll's or a still's pose
        var o = ((int)frame * Joints + joint) * 3; var (a, b, c) = (Rows[o], Rows[o + 1], Rows[o + 2]); return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(a.X, b.X, c.X, 0, a.Y, b.Y, c.Y, 0, a.Z, b.Z, c.Z, 0, 0, 0, 0, 1)));
    }
}

/// <summary>How an idle soldier stands (item 9, looks only: the rules still have him standing). Each plays an existing clip; no new art.</summary>
public enum IdlePose : byte { Idle, Aim, Cover, Prone, KneelAim, Crouch, Reload }

/// <summary>What an idle man shows now: his pose, how far he looks off his post (radians), and whether he is the one with the binoculars.</summary>
public readonly record struct IdlePick(IdlePose Pose, float Yaw, bool Glasses);

/// <summary>
/// The idle mix (item 9): for each place a man can idle, the share of each pose and how far he may look off his post. Rows: one per
/// <see cref="BodyView.Where"/> (open, trench, bank, bunker, truck, building), then one per <see cref="Purpose"/>, then any by building name
/// ("gun_works"). Read from assets/anim/idles.json; without it, or for a row it leaves out, the built-in mix below. Shares only, not balance.
/// </summary>
public sealed class IdleTable
{
    public static readonly string[] WhereNames = ["open", "trench", "bank", "bunker", "truck", "building"];
    public static readonly string[] PoseNames = ["idle", "aim", "cover", "prone", "kneel_aim", "crouch", "reload"];
    /// <summary>v0.1.2 (B11): the moves between stances, played once when the rules change a man's pose: stand to kneel, kneel to stand, down to prone, up from prone.</summary>
    public static readonly string[] BetweenClips = ["stand_to_kneel", "kneel_to_stand", "kneel_to_prone", "prone_to_kneel"];
    /// <summary>Clips a soldier loads for no act, for his poses.</summary>
    public static readonly string[] ExtraClips = ["kneel_aim", "prone_aim", "slide", "crouch_walk", "crouch_idle", "kneel_fire", "kneel_reload", "prone_fire", "prone_reload", "carry_idle", "carry_idle_sack", "crate_carry_idle", "board_wait", "ride_aim", "ride_fire", "crew_lay_seat", .. BetweenClips]; // Build 5 (gaps): "slide", feet first, for the driven man (CrowdPart plays it while the rules say he slides). v0.1.2 (B11): the rest, Mixamo moves
    /// <summary>v0.1.2 (B11): extras a man loads only from his own files (no shared WinterLine clip stands in for them).</summary>
    /// <summary>v0.1.6 (fp): the launcher's tube on his shoulder (tools/blender/mixamo_clips.py mode T; build_gore.TUBE, same order): his own files only (CrowdPart.TubeClips).</summary>
    public static readonly string[] TubeClips = ["tube_idle", "tube_walk", "tube_run", "tube_aim", "tube_fire", "tube_reload", "tube_kneel_aim", "tube_kneel_fire", "tube_crouch_walk", "tube_prone_aim",
        "tube_kneel_reload", "tube_prone_fire", "tube_prone_reload", "tube_stand_to_kneel", "tube_kneel_to_stand", "tube_kneel_to_prone", "tube_prone_to_kneel"];
    public static readonly string[] OwnOnly = ["up_from_back", "up_from_stomach", "kneel_body", "hand_over", "crouch_walk", "crouch_idle", "kneel_fire", "kneel_reload", "prone_fire", "prone_reload", "carry_idle", "carry_idle_sack", "crate_carry_idle", "board_wait", "ride_aim", "ride_fire", "crew_lay_seat", .. BetweenClips, .. TubeClips];
    /// <summary>Which of <see cref="BetweenClips"/> plays going from one pose to another, or -1.</summary>
    public static int Between(BodyPose from, BodyPose to) => (from, to) switch
    {
        (BodyPose.Stand, BodyPose.Crouch) or (BodyPose.Stand, BodyPose.Prone) => 0, (BodyPose.Crouch, BodyPose.Stand) => 1, (BodyPose.Crouch, BodyPose.Prone) => 2, (BodyPose.Prone, BodyPose.Crouch) or (BodyPose.Prone, BodyPose.Stand) => 3, _ => -1,
    };
    /// <summary>Review (B11): the second move, for the two that go through the kneel (stand to prone: then down to prone; prone to stand: then up from the kneel), or -1.</summary>
    public static int Then(BodyPose from, BodyPose to) => (from, to) switch { (BodyPose.Stand, BodyPose.Prone) => 2, (BodyPose.Prone, BodyPose.Stand) => 1, _ => -1 };
    private static readonly int Purposes = Enum.GetValues<Purpose>().Length;
    private const int Poses = 7;

    /// <summary>Per row, the running total of the shares, ending at 1.</summary>
    private readonly float[] _upTo; private readonly float[] _drift; private readonly Dictionary<string, int> _named;
    /// <summary>It came from the file (false: the built-in mix).</summary>
    public bool FromFile { get; }
    public int Rows => _drift.Length;

    private IdleTable(float[] upTo, float[] drift, Dictionary<string, int> named, bool fromFile) { _upTo = upTo; _drift = drift; _named = named; FromFile = fromFile; }

    /// <summary>The row of a man standing <paramref name="where"/> (BodyView.Where), beside a building of this purpose and name when at one (Where 5).</summary>
    public int Row(byte where, Purpose? purpose, string? building)
    {
        if (where != 5) return where < 5 ? where : 0;
        if (building is not null && _named.TryGetValue(building, out var r)) return r;
        return purpose is { } p && (int)p < Purposes ? WhereNames.Length + (int)p : 5;
    }

    public IdlePose Choose(int row, float u)
    {
        row = (uint)row < (uint)Rows ? row : 0; for (var i = 0; i < Poses - 1; i++) if (u < _upTo[row * Poses + i]) return (IdlePose)i; return (IdlePose)(Poses - 1);
    }

    /// <summary>How far, in radians, a man of this row may look off his post.</summary>
    public float Drift(int row) => _drift[(uint)row < (uint)Rows ? row : 0];

    // ---- The built-in mix ------------------------------------------------------------------------------------------------

    /// <summary>(pose, share) by name; "drift" in degrees.</summary>
    private static readonly (string Row, string Mix)[] Builtin =
    [
        ("open", "cover 30 prone 25 crouch 10 kneel_aim 10 idle 15 aim 10 drift 45"), ("trench", "idle 45 aim 35 cover 20 drift 45"), ("bank", "cover 45 aim 25 kneel_aim 15 prone 15 drift 45"),
        ("bunker", "aim 55 idle 35 reload 10 drift 20"), ("truck", "cover 50 crouch 40 idle 10 drift 30"), ("building", "idle 50 crouch 20 cover 20 reload 10 drift 40"),
        ("headquarters", "idle 50 aim 20 reload 15 crouch 15 drift 45"), ("mine", "crouch 40 cover 30 idle 30 drift 40"), ("farm", "cover 40 idle 40 crouch 20 drift 40"), ("works", "idle 45 reload 30 crouch 25 drift 35"),
        ("depot", "crouch 35 reload 35 idle 30 drift 35"), ("gun", "kneel_aim 30 cover 30 idle 25 reload 15 drift 45"), ("bank", "cover 45 aim 25 kneel_aim 15 prone 15 drift 45"), ("burrow", "aim 50 kneel_aim 30 cover 20 drift 45"),
        ("tower", "aim 50 kneel_aim 30 prone 20 drift 45"), ("trench", "idle 45 aim 35 cover 20 drift 45"), ("bunker", "cover 35 idle 35 aim 30 drift 45"), ("post", "prone 35 kneel_aim 35 aim 30 drift 45"),
        ("hospital", "cover 45 crouch 30 idle 25 drift 30"), ("fitting", "idle 40 reload 40 crouch 20 drift 35"),
    ];
    private static readonly (string Name, string Mix)[] BuiltinNamed = [("gun_works", "reload 40 idle 30 crouch 30 drift 35"), ("ammo_works", "reload 50 crouch 25 idle 25 drift 35")];

    public static IdleTable Default()
    {
        var rows = WhereNames.Length + Purposes; var shares = new float[rows * Poses]; var drift = new float[rows];
        for (var r = 0; r < rows; r++) { var (_, mix) = r < Builtin.Length ? Builtin[r] : Builtin[5]; Words(mix, shares.AsSpan(r * Poses, Poses), out drift[r]); }
        return Make(shares, drift, Named(), false);
    }

    private static List<(string Name, float[] Shares, float Drift)> Named()
    {
        var all = new List<(string, float[], float)>(); foreach (var (name, mix) in BuiltinNamed) { var s = new float[Poses]; Words(mix, s, out var d); all.Add((name, s, d)); }
        return all;
    }

    private static void Words(string mix, Span<float> into, out float drift)
    {
        drift = 45; var w = mix.Split(' ');
        for (var i = 0; i + 1 < w.Length; i += 2) { var v = float.Parse(w[i + 1], System.Globalization.CultureInfo.InvariantCulture); if (w[i] == "drift") drift = v; else into[Array.IndexOf(PoseNames, w[i])] = v; }
    }

    private static IdleTable Make(float[] shares, float[] drift, List<(string Name, float[] Shares, float Drift)> named, bool fromFile)
    {
        var rows = drift.Length + named.Count; var upTo = new float[rows * Poses]; var turn = new float[rows]; var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var r = 0; r < rows; r++)
        {
            ReadOnlySpan<float> s = r < drift.Length ? shares.AsSpan(r * Poses, Poses) : named[r - drift.Length].Shares; turn[r] = (r < drift.Length ? drift[r] : named[r - drift.Length].Drift) * (MathF.PI / 180);
            var sum = 0f; foreach (var v in s) sum += MathF.Max(0, v); var run = 0f;
            for (var i = 0; i < Poses; i++) { run += sum > 0 ? MathF.Max(0, s[i]) / sum : i == 0 ? 1 : 0; upTo[r * Poses + i] = run; }
            upTo[r * Poses + Poses - 1] = 1; if (r >= drift.Length) names[named[r - drift.Length].Name] = r;
        }
        return new IdleTable(upTo, turn, names, fromFile);
    }

    // ---- The file --------------------------------------------------------------------------------------------------------

    /// <summary>
    /// assets/anim/idles.json: <c>{ "where": { "open": { "cover": 30, "prone": 25, "drift": 45 }, ... }, "purpose": { "mine": {...} }, "building": { "gun_works": {...} } }</c>.
    /// Missing or broken: the built-in mix, said once. A row or pose it leaves out keeps the built-in one.
    /// </summary>
    public static IdleTable Load(string path, Action<string>? say = null)
    {
        if (!File.Exists(path)) { say?.Invoke($"no {Path.GetFileName(path)}: idle men use the built-in mix"); return Default(); }
        try { return Parse(File.ReadAllText(path)); }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or IOException or KeyNotFoundException or ArgumentException)
        {
            say?.Invoke($"BROKEN FILE {path}, idle men use the built-in mix: {e.Message}"); return Default();
        }
    }

    public static IdleTable Parse(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var root = doc.RootElement;
        var rows = WhereNames.Length + Purposes; var shares = new float[rows * Poses]; var drift = new float[rows]; var builtin = Default();
        for (var r = 0; r < rows; r++) { drift[r] = builtin._drift[r] * (180 / MathF.PI); for (var i = 0; i < Poses; i++) shares[r * Poses + i] = builtin._upTo[r * Poses + i] - (i > 0 ? builtin._upTo[r * Poses + i - 1] : 0); }
        if (root.TryGetProperty("where"u8, out var where)) foreach (var w in where.EnumerateObject()) { var r = Array.IndexOf(WhereNames, w.Name); if (r >= 0) Read(w.Value, shares.AsSpan(r * Poses, Poses), ref drift[r]); }
        if (root.TryGetProperty("purpose"u8, out var purpose)) foreach (var p in purpose.EnumerateObject()) if (Enum.TryParse<Purpose>(p.Name, true, out var which) && Enum.IsDefined(which)) { var r = WhereNames.Length + (int)which; Read(p.Value, shares.AsSpan(r * Poses, Poses), ref drift[r]); }
        var named = Named();
        if (root.TryGetProperty("building"u8, out var building))
            foreach (var b in building.EnumerateObject())
            {
                var at = named.FindIndex(n => n.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase)); (string Name, float[] Shares, float Drift) row = at >= 0 ? named[at] : (b.Name, new float[Poses], 45f);
                Read(b.Value, row.Shares, ref row.Drift); if (at >= 0) named[at] = row; else named.Add(row);
            }
        return Make(shares, drift, named, true);

        static void Read(JsonElement row, Span<float> into, ref float drift)
        {
            var any = false; Span<float> given = stackalloc float[Poses];
            foreach (var v in row.EnumerateObject())
            {
                if (v.Name == "drift") { drift = v.Value.GetSingle(); continue; }
                var i = Array.IndexOf(PoseNames, v.Name); if (i < 0) continue; given[i] = v.Value.GetSingle(); any = true;
            }
            if (any) given.CopyTo(into);
        }
    }
}

/// <summary>Item 9 (looks only): which pose an idle man shows, and where he looks, as a pure function of who he is and the tick.</summary>
public static class IdleLooks
{
    /// <summary>Ticks between the moments a man may change (1 s). Man of place p changes only on ticks t with t mod Grid == p mod Grid, so no two
    /// men of a squad (places 0..19) ever change on the same tick.</summary>
    public const int Grid = ISimView.TicksPerSecond;
    /// <summary>The officer's sweep: ±60 degrees over 8 s.</summary>
    public const float Sweep = 60 * MathF.PI / 180; public const int SweepTicks = 8 * ISimView.TicksPerSecond;

    /// <summary>
    /// The pose and look of an idle man: he keeps one for 4 to 9 s (by a hash of his Id), then takes another from his row's mix and looks a new way, up to the row's
    /// drift off his post. The officer (the sergeant, or place 1 when he is dead) instead holds his binoculars up and sweeps.
    /// </summary>
    public static IdlePick Pick(IdleTable table, int row, int id, int place, long tick, bool officer)
    {
        if (officer) return new IdlePick(IdlePose.Aim, MathF.Sin((float)((tick + (long)(Hash(id, 0, 70) * SweepTicks)) % SweepTicks / (double)SweepTicks) * MathF.Tau) * Sweep, true);
        var r = (int)((uint)place % Grid); var step = FloorDiv(tick - r, Grid);
        var every = 4 + Math.Min(5, (int)(Hash(id, 0, 71) * 6)); var epoch = FloorDiv(step + (long)(Hash(id, 0, 72) * every), every);
        return new IdlePick(table.Choose(row, Hash(id, epoch, 73)), (Hash(id, epoch, 74) * 2 - 1) * table.Drift(row), false);
    }

    private static long FloorDiv(long a, long b) => a >= 0 ? a / b : -((-a + b - 1) / b);
    private static float Hash(int id, long epoch, int what) => (Dice.Mix(Dice.Mix((ulong)(uint)id * 131 + (ulong)what) ^ (ulong)epoch) >> 40) * (1f / 16777216f);
}

/// <summary>
/// Build 4 (items 11, 12; looks only), Build 5 (item 12, the folding tool): digging as the picture shows it, from assets/anim/work.json. Dig: the stroke's length, when the blade is
/// driven and when the earth is thrown (s), how many puffs of earth at the throw and at the drive, their size (m), life (s) and how far from the camera they are made (m).
/// Tool: the folding entrenching tool everybody digs with, out of his pack and in his hands while he digs: its haft (thick, long) and blade (wide, long, thick) in metres, and how
/// far a digger's tool is drawn (m, so diggers read from afar). Kit: the Engineers' load strapped to the pack, every piece its own model (<see cref="KitPiece"/>).
/// </summary>
public sealed record WorkLooks(float Loop = 1.6f, float Drive = 0.30f, float Throw = 0.95f, int Puffs = 3, int DrivePuffs = 1, float PuffSize = 0.6f, float PuffLife = 1.2f, float PuffFar = 250,
    float HaftThick = 0.03f, float HaftLong = 0.45f, float BladeWide = 0.16f, float BladeLong = 0.20f, float BladeThick = 0.012f, float ToolFar = 160)
{
    /// <summary>The Engineers' kit (work.json "kit"), every piece on the joint it names, in the bind pose; the folded tool is the piece called "tool".</summary>
    public KitPiece[] Kit { get; init; } = KitPiece.Usual;
    /// <summary>v0.1.2 (humans W5): the opened folding tool in a digger's hands (assets/models/&lt;ToolModel&gt;.glb, its grip at the origin, the haft along +Y).</summary>
    public string ToolModel { get; init; } = "held_tool";

    /// <summary>The file, or these numbers when it is missing or broken (said once).</summary>
    public static WorkLooks Load(string path, Action<string>? say = null)
    {
        if (!File.Exists(path)) { say?.Invoke($"no {Path.GetFileName(path)}: digging uses the built-in numbers"); return new WorkLooks(); }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var r = doc.RootElement; var w = new WorkLooks();
            static float F(JsonElement e, string n, float d) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) ? v.GetSingle() : d;
            static float A(JsonElement e, string n, int i, float d) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.GetArrayLength() > i ? v[i].GetSingle() : d;
            static Vector3 V(JsonElement e, string n, Vector3 d) => e.TryGetProperty(n, out var v) && v.GetArrayLength() >= 3 ? new Vector3(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle()) : d;
            var dig = r.TryGetProperty("dig"u8, out var a) ? a : default; var t = r.TryGetProperty("tool"u8, out var b) ? b : default;
            var kit = w.Kit; if (r.TryGetProperty("kit"u8, out var k) && k.TryGetProperty("pieces"u8, out var pieces))
                kit = [.. pieces.EnumerateArray().Select(p => new KitPiece(p.GetProperty("name"u8).GetString()!, p.TryGetProperty("joint"u8, out var j) ? j.GetString()! : "Spine2", V(p, "size", new Vector3(0.05f)), V(p, "at", default), V(p, "tilt", default),
                    p.GetProperty("model"u8).GetString()!))];
            return new WorkLooks(F(dig, "loop", w.Loop), F(dig, "drive", w.Drive), F(dig, "throw", w.Throw), (int)F(dig, "puffs", w.Puffs), (int)F(dig, "drivePuffs", w.DrivePuffs), F(dig, "puffSize", w.PuffSize),
                F(dig, "puffLife", w.PuffLife), F(dig, "puffFar", w.PuffFar), A(t, "haft", 0, w.HaftThick), A(t, "haft", 1, w.HaftLong), A(t, "blade", 0, w.BladeWide), A(t, "blade", 1, w.BladeLong), A(t, "blade", 2, w.BladeThick),
                F(t, "far", w.ToolFar)) { Kit = kit, ToolModel = t.ValueKind == JsonValueKind.Object && t.TryGetProperty("model"u8, out var tm) ? tm.GetString()! : w.ToolModel };
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or IOException or KeyNotFoundException or IndexOutOfRangeException)
        {
            say?.Invoke($"BROKEN FILE {path}, digging uses the built-in numbers: {e.Message}"); return new WorkLooks();
        }
    }
}

/// <summary>
/// Build 5 (item 12; V 5h), v0.1.2 (humans W5): one piece of the Engineers' kit strapped to the pack, its own model (the owner: a readable load, compact, never above the shoulders;
/// gear is never hidden). <paramref name="Size"/>: the model's full width (X, ahead), length (Y, up) and depth (Z, his right) in metres before it is tilted; <paramref name="At"/>: its middle
/// in the bind pose (+X ahead, +Y up, -Z his left), carried by <paramref name="Joint"/>; <paramref name="Tilt"/>: degrees about X, Y and Z, in that order; <paramref name="Model"/>: assets/models/&lt;Model&gt;.glb.
/// </summary>
public sealed record KitPiece(string Name, string Joint, Vector3 Size, Vector3 At, Vector3 Tilt, string Model)
{
    /// <summary>The turn of the piece (its tilt).</summary>
    public Quaternion Turn
    {
        get { const float D = MathF.PI / 180; return Quaternion.CreateFromAxisAngle(Vector3.UnitX, Tilt.X * D) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, Tilt.Y * D) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, Tilt.Z * D); }
    }

    /// <summary>The highest point of the tilted piece in the bind pose (m): what must stay below the head.</summary>
    public float Top
    {
        get
        {
            var q = Turn; var h = Size / 2; var top = float.MinValue;
            for (var c = 0; c < 8; c++) top = MathF.Max(top, Vector3.Transform(new Vector3((c & 1) == 0 ? -h.X : h.X, (c & 2) == 0 ? -h.Y : h.Y, (c & 4) == 0 ? -h.Z : h.Z), q).Y);
            return At.Y + top;
        }
    }

    /// <summary>The kit when work.json has none: as the file ships.</summary>
    public static readonly KitPiece[] Usual =
    [
        new("tool", "Spine2", new(0.036f, 0.515f, 0.16f), new(-0.27f, 1.06f, 0.08f), new(-50, 0, 0), "held_tool_folded"),
        new("pick", "Spine2", new(0.048f, 0.505f, 0.37f), new(-0.24f, 1.08f, -0.19f), new(0, 0, 0), "kit_pick"),
        new("cutters", "Hips", new(0.03f, 0.34f, 0.06f), new(0.0f, 0.90f, 0.21f), new(0, 0, 0), "kit_cutters"),
        new("sandbags", "Spine2", new(0.126f, 0.126f, 0.32f), new(-0.22f, 0.93f, -0.04f), new(0, 0, 0), "kit_sandbags"),
        new("sandbags", "Spine2", new(0.126f, 0.126f, 0.32f), new(-0.22f, 1.05f, -0.04f), new(0, 0, 0), "kit_sandbags"),
    ];
}

/// <summary>v0.1.2 (kills W3, B7 2.6): the kill clips' names, from data/battle/kills.json (the rules' own copy, read once). A bug plays "kill_&lt;move&gt;" (its own file); a man plays
/// "killed_&lt;move&gt;" while a bug holds him and after, "knocked_&lt;way&gt;" when a heavy blow throws him alive, and "torn_lower" is the lower half of a man torn in two.</summary>
public static class KillClips
{
    /// <summary>The moves in kills.json order (the rules' Move - 1).</summary>
    public static readonly Dirtside.Sim.Battle.BattleData.KillMove[] Moves = Dirtside.Sim.Battle.BattleData.Load().Kills.Moves ?? [];
    /// <summary>The ways a knocked man flies, as the rules number them (Move - KnockBase): back, forward, left, right, under, dive left, dive right.</summary>
    public static readonly string[] Knocked = ["knocked_back", "knocked_forward", "knocked_left", "knocked_right", /* v0.3.1 (v031-melee, plan 07 A.3-A.4): under a charge's feet; diving clear to his left, to his right */ "knocked_under", "dive_left", "dive_right", /* v0.3.3 (v033-pit): climbing out of a Lych's pit, pulled out by his mates (the rules' KnockBase + 7) */ "pit_out"];
    /// <summary>v0.3.1 (v031-melee): the knock ways that leave him on his face (he gets up from his stomach): forward, under, both dives.</summary>
    public static bool OnFace(int way) => way is 1 or 4 or 5 or 6;
    /// <summary>v0.3.1 (v031-melee): a dive clear of a charge (the dive clips play; never a live ragdoll). v0.3.3 (v033-pit): and the climb out of a pit (way 7: it starts below the ground).</summary>
    public static bool Dive(int way) => way is 5 or 6 or 7;
    /// <summary>v0.3.3 (v033-pit): a Lych's pit move (kills.json victim "pit"): he sinks below the ground, so he is never a live ragdoll (one would stand him on it).</summary>
    public static bool Pit(int move) => move >= 1 && move <= Moves.Length && Moves[move - 1].Victim == "pit";
    /// <summary>Every man's clip by name: one for each move, the four knocks, and the lower half.</summary>
    public static readonly string[] Men = [.. Moves.Select(m => "killed_" + m.Name), .. Knocked, "torn_lower"];
    /// <summary>A bug kind's own kill clips ("kill_&lt;move&gt;"), in kills.json order.</summary>
    public static string[] Of(string kind) => [.. Moves.Where(m => m.Bug == kind).Select(m => "kill_" + m.Name)];
    /// <summary>The first knock's Move (the rules' KnockBase).</summary>
    public static int KnockBase => Moves.Length + 1;
}
