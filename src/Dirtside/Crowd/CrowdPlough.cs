using System.Numerics;
using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// Build 5, item 35 (the owner: "the plough sucks"; AD sections 4, 6 and 10.6; the plough track owns this file). The Plough is a tracked digger of our own: a hull with a blade at the
/// back, a deck that slews on a ring, a long boom (white in the default scheme), a stick (black) and a toothed scoop as wide as a trench floor. The hull is the body's kind; the deck,
/// boom, stick, scoop and blade ride it as a chain of pieces (<see cref="Chain"/>), drawn by CrowdPieces.cs like the Ox's turret and gun, one drawing path for both.
/// The rules decide only the deck's bearing (BodyView.AimYaw) and where the scoop is in its cycle and how far it reaches (BodyView.AimPitch, BattleSim.PloughArm; NaN: stowed); the
/// arm's angles come from the cycle's keys (<see cref="ArmLook"/>) and a two-link solve (boom and stick), so the scoop really goes into the cut's end wherever the hull stopped.
/// Files: assets/models/plough_hull.glb and one .glb per piece, and plough.vehicle.json as tools/blender/build_plough.py writes it (<see cref="ReadPlough"/>). The art is approved and in
/// (6 Dec 2026); without those files the Plough is the STAND-IN below: the same chain of boxes, so it digs and reads the same. A broken file: the whole Plough is boxes, said once.
/// </summary>
public sealed partial class CrowdKind
{
    /// <summary>One joint of a chain of pieces: its parent (an earlier link, or -1 for the hull), where its pivot sits in the parent's frame (m; +X forward, +Y up, +Z right), and
    /// whether it turns about up (a deck, a turret) or pitches about its Z (a boom, a gun: a positive angle lifts its +X end).</summary>
    public readonly record struct Link(int Parent, Vector3 At, bool Yaw);

    /// <summary>Build 5: the pieces' chain, one link a piece in <see cref="Pieces"/>' order. Empty: the Ox's two (turret, gun), made from <see cref="TurretAt"/> and <see cref="GunAt"/>.</summary>
    public Link[] Chain { get; private set; } = [];
    /// <summary>Build 5: how the Plough's arm moves (null for every other kind).</summary>
    public ArmLook? Arm { get; private set; }
    /// <summary>v0.1.4 (note 8): the arm digs to the war's own trench depth (war.json digIn.depth), so its scoop's floor keys land on the drawn floor.</summary>
    public void DigTo(float depth) { if (Arm is { } a && depth > 0) Arm = a with { Depth = depth }; }
    private Link[]? _twoLinks;

    /// <summary>The chain the pieces are drawn on: <see cref="Chain"/>, or the Ox's turret and gun as two links (made once).</summary>
    public Link[] Links => Chain.Length > 0 ? Chain : Pieces.Length < 2 ? [] : _twoLinks ??= [new Link(-1, TurretAt, true), new Link(0, GunAt, false)];

    /// <summary>The Plough: its model and its chain from the files, or the stand-in boxes (missing files: quietly; broken ones: said).</summary>
    private static CrowdKind PloughKind(KindInfo info, Action<string> say, string assets)
    {
        var models = Path.Combine(assets, "models"); var hull = Path.Combine(models, "plough_hull.glb"); var spec = Path.Combine(models, "plough.vehicle.json");
        if (File.Exists(hull) && File.Exists(spec))
        {
            try { var kind = PloughFromFiles(info, say, assets, hull, spec); Vehicle(kind, info, say, assets); return kind; } // the sidecar's variants (its wreck), vehicles-wire's reader
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException or IndexOutOfRangeException or ArgumentException or AssetException)
            { say($"BROKEN FILE for the Plough ({e.Message}): it is drawn as the stand-in boxes"); }
        }
        return PloughStandIn(info, say);
    }

    private static CrowdKind PloughFromFiles(KindInfo info, Action<string> say, string assets, string hullGlb, string spec)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(spec), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var (links, names, look) = ReadPlough(doc.RootElement); var pieces = new CrowdKind[names.Length];
        for (var k = 0; k < names.Length; k++)
        {
            var glb = Path.Combine(assets, "models", names[k] + ".glb"); if (!File.Exists(glb)) throw new FileNotFoundException($"{names[k]}.glb is missing");
            pieces[k] = Bake(info with { Name = names[k] }, FromFiles(info with { Name = names[k] }, assets, glb), say);
        }
        var kind = Bake(info, FromFiles(info with { Name = "plough_hull" }, assets, hullGlb), say); kind.Pieces = pieces; kind.Chain = links; kind.Arm = look; return kind;
    }

    /// <summary>Where each named key of the sidecar's dig cycle falls in a scoop (the rules' phases: reach to 0.30, bite 0.30-0.45, lift to 0.60, slew to 0.75, dump to 0.85, back).</summary>
    private static float PhaseOf(string name) => name switch { "reach" => 0.20f, "bite" => 0.30f, "scoop" => 0.45f, "lift" => 0.60f, "swing" => 0.675f, "dump" => 0.80f, "back" => 0.90f, _ => throw new FormatException($"a dig cycle key called '{name}'") };

    /// <summary>The Plough's sidecar (assets/models/plough.vehicle.json, from tools/blender/build_plough.py): "pieces" (Hull, Turret the deck, Gun the boom, Stick, Bucket, Blade),
    /// "chain" (each piece on its parent at "at", turning about "axis"), "tip" (the teeth in the scoop's frame), "stowed" (degrees), "depth" (the trench, 1.7 m if left out; the war's own depth replaces it, DigTo) and
    /// "dig_cycle" "keys" (by name, the teeth's reach and height in the deck's frame, the scoop's curl from the stick in degrees). The keys are kept relative to the bite's reach,
    /// so the arm works over the cut wherever the rules put it; the bite and the scoop are kept relative to the trench floor. Public for the checks.</summary>
    public static (Link[] Links, string[] Pieces, ArmLook Arm) ReadPlough(JsonElement r)
    {
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e.GetArrayLength() > 2 ? e[2].GetSingle() : 0);
        static float Deg(JsonElement e, string key, float or = 0) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() * MathF.PI / 180 : or;
        var named = r.GetProperty("pieces"u8); string Piece(string role) => named.GetProperty(role).GetString()!; var hull = Piece("Hull");
        var chain = r.GetProperty("chain"u8); var n = chain.GetArrayLength(); if (n is < 4 or > CrowdPart.MostPieces) throw new FormatException($"the chain has {n} pieces; 4 to {CrowdPart.MostPieces} are drawn");
        var links = new Link[n]; var names = new string[n];
        for (var k = 0; k < n; k++)
        {
            var e = chain[k]; names[k] = e.GetProperty("piece"u8).GetString()!; var parentName = e.GetProperty("parent"u8).GetString()!; var parent = parentName == hull ? -1 : Array.IndexOf(names, parentName, 0, k);
            if (parent < 0 && parentName != hull) throw new FormatException($"{names[k]}: its parent {parentName} must come before it"); var axis = V(e.GetProperty("axis"u8));
            if (MathF.Abs(axis.Y) < 0.9f && MathF.Abs(axis.Z) < 0.9f) throw new FormatException($"{names[k]} turns about {axis}: only up (a slew) or Z (a pitch) are drawn");
            links[k] = new Link(parent, V(e.GetProperty("at"u8)), MathF.Abs(axis.Y) >= 0.9f);
        }
        int Of(string role) { var i = Array.IndexOf(names, Piece(role)); return i >= 0 ? i : throw new FormatException($"the chain has no {role}"); }
        var blade = named.TryGetProperty("Blade"u8, out var bl) ? Array.IndexOf(names, bl.GetString()) : -1; var tip = r.GetProperty("tip"u8); var stowed = r.GetProperty("stowed"u8);
        var depth = r.TryGetProperty("depth"u8, out var dp) ? dp.GetSingle() : 1.7f; var keys = r.GetProperty("dig_cycle"u8).GetProperty("keys"u8); var bite = float.NaN;
        foreach (var e in keys.EnumerateArray()) if (e.GetProperty("phase"u8).GetString() == "bite") bite = e.GetProperty("reach"u8).GetSingle(); if (!float.IsFinite(bite)) throw new FormatException("the dig cycle has no bite");
        var list = new List<ArmKey>();
        foreach (var e in keys.EnumerateArray())
        {
            var name = e.GetProperty("phase"u8).GetString()!; var low = name is "bite" or "scoop"; var height = e.GetProperty("height"u8).GetSingle();
            list.Add(new ArmKey(PhaseOf(name), e.GetProperty("reach"u8).GetSingle() - bite, low ? height + depth : height, e.GetProperty("curl"u8).GetSingle(), true, low));
        }
        var look = ArmLook.Make(links, Of("Turret"), Of("Gun"), Of("Stick"), Of("Bucket"), blade, new Vector2(tip[0].GetSingle(), tip[1].GetSingle()), depth,
            [Deg(stowed, "boom"), Deg(stowed, "stick"), Deg(stowed, "bucket")], 0, Deg(stowed, "blade"), [.. list]);
        return (links, names, look);
    }

    /// <summary>STAND-IN for the Plough (AD section 3 and 10.6; metres, +X the front, +Z right; origin on the ground under the middle). The hull: two tracks, the under-frame, the slew
    /// ring. Riding it: the deck (black, the cab on its left front with our one orange roof plate, the counterweight behind with a white number plate, timber racks on the right), the
    /// boom (white), the stick (black, a white band at its pin), the scoop (iron, six pale teeth, 1.24 m wide: a trench floor) and the blade at the back (soot grey, pale edge).
    /// Stowed it is about 9.4 m long and 3.4 m high. Each colour is its own tinted material, so the parts read apart.</summary>
    private static CrowdKind PloughStandIn(KindInfo info, Action<string> say)
    {
        (string Material, Vector4 Tint)[] paints = [("metal", new(0.06f, 0.06f, 0.065f, 1)), ("metal", new(0.13f, 0.13f, 0.13f, 1)), ("paint", new(0.86f, 0.85f, 0.80f, 1)), ("paint", new(0.92f, 0.42f, 0.08f, 1)),
            ("metal", new(0.30f, 0.30f, 0.32f, 1)), ("planks", new(0.70f, 0.70f, 0.66f, 1)), ("paint", new(0.22f, 0.22f, 0.21f, 1))];
        // 0 black, 1 soot (tracks), 2 white (panel), 3 orange, 4 iron, 5 timber, 6 coat (soot grey)
        List<(Vector3, Vector3)>[] Parts() => [[], [], [], [], [], [], []];
        var h = Parts(); h[1].Add((new(0, 0.45f, 1.4f), new(2.3f, 0.45f, 0.3f))); h[1].Add((new(0, 0.45f, -1.4f), new(2.3f, 0.45f, 0.3f)));
        h[0].Add((new(0, 0.75f, 0), new(1.6f, 0.25f, 1.1f))); h[4].Add((new(0, 1.05f, 0), new(1.0f, 0.08f, 1.0f)));
        foreach (var z in new[] { -1.4f, 1.4f }) { h[4].Add((new(-2.25f, 0.5f, z), new(0.2f, 0.32f, 0.34f))); h[4].Add((new(2.2f, 0.45f, z), new(0.18f, 0.26f, 0.32f))); } // sprocket behind, idler in front
        var deck = Parts(); deck[0].Add((new(-0.2f, 0.25f, 0), new(1.8f, 0.25f, 1.5f))); deck[0].Add((new(0.6f, 1.15f, -0.75f), new(0.8f, 0.7f, 0.6f))); deck[3].Add((new(0.6f, 1.88f, -0.75f), new(0.95f, 0.04f, 0.72f)));
        deck[4].Add((new(1.41f, 1.3f, -0.75f), new(0.01f, 0.08f, 0.45f))); deck[0].Add((new(-1.6f, 0.8f, 0), new(0.4f, 0.55f, 1.4f))); deck[2].Add((new(-2.01f, 0.85f, 0), new(0.01f, 0.22f, 0.3f)));
        deck[5].Add((new(-0.4f, 0.75f, 1.2f), new(1.0f, 0.2f, 0.22f))); deck[4].Add((new(-0.7f, 1.0f, -0.95f), new(0.3f, 0.35f, 0.3f))); deck[4].Add((new(0.9f, 0.7f, 0.55f), new(0.3f, 0.3f, 0.25f)));
        var boom = Parts(); boom[2].Add((new(2.9f, 0, 0), new(2.9f, 0.24f, 0.2f))); boom[4].Add((new(1.3f, -0.36f, 0), new(1.2f, 0.08f, 0.08f)));
        var stick = Parts(); stick[0].Add((new(1.5f, 0, 0), new(1.6f, 0.17f, 0.15f))); stick[2].Add((new(0.15f, 0, 0), new(0.12f, 0.19f, 0.17f)));
        var bucket = Parts(); bucket[4].Add((new(0.45f, -0.25f, 0), new(0.5f, 0.45f, 0.62f))); for (var t = 0; t < 6; t++) bucket[2].Add((new(0.98f, -0.72f, -0.5f + 0.2f * t), new(0.07f, 0.1f, 0.06f)));
        var blade = Parts(); blade[6].Add((new(-0.15f, 0, 0), new(0.12f, 0.5f, 1.7f))); blade[2].Add((new(-0.2f, -0.47f, 0), new(0.1f, 0.04f, 1.72f)));
        var kind = Bake(info, Generated("plough", h, paints, new Vector3(-2.5f, 0, -1.7f), new Vector3(2.4f, 1.15f, 1.7f)), say);
        kind.Pieces = [Bake(info with { Name = "plough_cab" }, Generated("plough_cab", deck, paints, new Vector3(-2.1f, 0, -1.6f), new Vector3(1.9f, 2.0f, 1.6f)), say),
            Bake(info with { Name = "plough_boom" }, Generated("plough_boom", boom, paints, new Vector3(-0.3f, -0.5f, -0.3f), new Vector3(6.0f, 0.4f, 0.3f)), say),
            Bake(info with { Name = "plough_stick" }, Generated("plough_stick", stick, paints, new Vector3(-0.2f, -0.3f, -0.2f), new Vector3(3.2f, 0.3f, 0.2f)), say),
            Bake(info with { Name = "plough_bucket" }, Generated("plough_bucket", bucket, paints, new Vector3(-0.1f, -0.9f, -0.7f), new Vector3(1.1f, 0.3f, 0.7f)), say),
            Bake(info with { Name = "plough_blade" }, Generated("plough_blade", blade, paints, new Vector3(-0.4f, -0.6f, -1.8f), new Vector3(0.1f, 0.6f, 1.8f)), say)];
        kind.Chain = StandInChain; kind.Arm = StandInArm; return kind;
    }

    /// <summary>The stand-in's chain: deck on the ring, boom on the deck right of the cab, stick at the boom's tip, scoop at the stick's end, blade at the hull's back.</summary>
    public static readonly Link[] StandInChain = [new(-1, new(0, 1.13f, 0), true), new(0, new(0.9f, 0.95f, 0.55f), false), new(1, new(5.8f, 0, 0), false), new(2, new(3.0f, 0, 0), false), new(-1, new(-2.35f, 0.55f, 0), false)];

    /// <summary>The stand-in's arm (the model's sidecar gives its own, read by <see cref="ReadPlough"/>; these are its keys): the scoop's teeth 1.05 m out and 0.8 m down from its pin;
    /// a trench as deep as war.json digIn.depth (DigTo). The cycle as the rules run it: out over the cut, the bite (teeth down), the scoop curled shut, the lift, the slew to the spoil side, the dump
    /// (opened), back. Every key's reach is from the cut's end the rules give; the bite's and the scoop's heights are from the trench floor, the rest from the ground; the curl is the
    /// scoop's from the stick (degrees). Stowed: boom a little up, stick tucked under, scoop ahead of the tracks.</summary>
    public static readonly ArmLook StandInArm = ArmLook.Make(StandInChain, 0, 1, 2, 3, 4, new Vector2(1.05f, -0.8f), 1.7f, [0.22f, -1.97f, 2.35f], 0.14f, -0.2f,
    [
        new(0.20f, 1.8f, 0.6f, -70, true, false), new(0.30f, 0f, 0.15f, -15, true, true), new(0.45f, -1.1f, 0.45f, 50, true, true), new(0.60f, -0.8f, 2.0f, 70, true, false),
        new(0.675f, -1.0f, 2.4f, 70, true, false), new(0.80f, -1.2f, 2.2f, -95, true, false), new(0.90f, 0.4f, 1.4f, -80, true, false),
    ]);
}

/// <summary>A key of the scoop's cycle: at <paramref name="Phase"/> (0..1) the teeth stand <paramref name="Reach"/> m out from the slew ring (plus the rules' reach to the cut when
/// <paramref name="Rel"/>) and <paramref name="Height"/> m up (from the trench floor when <paramref name="Floor"/>, else the ground), the scoop turned <paramref name="Curl"/> degrees
/// from the stick (+ curls it shut, as the chain's pitch).</summary>
public readonly record struct ArmKey(float Phase, float Reach, float Height, float Curl, bool Rel, bool Floor);

/// <summary>How a digger's arm moves (Build 5, the Plough). The chain's links by job (Slew, Boom, Stick, Bucket, Blade or -1), the boom's foot (its pin, m out from the slew ring
/// and up from the ground), the boom's and the stick's lengths, the teeth in the scoop's frame, the trench's depth, the stowed angles of boom, stick and scoop, the blade's
/// angle down at work and up to drive, and the cycle's keys in phase order.</summary>
public sealed record ArmLook(int Slew, int Boom, int Stick, int Bucket, int Blade, Vector2 Foot, float BoomLong, float StickLong, Vector2 Tip, float Depth, float[] Stowed, float BladeDown, float BladeUp, ArmKey[] Keys)
{
    public static ArmLook Make(CrowdKind.Link[] chain, int slew, int boom, int stick, int bucket, int blade, Vector2 tip, float depth, float[] stowed, float bladeDown, float bladeUp, ArmKey[] keys)
    {
        if (keys.Length < 2 || stowed.Length < 3) throw new FormatException("a dig cycle needs two keys at least and three stowed angles");
        foreach (var i in new[] { slew, boom, stick, bucket }) if ((uint)i >= (uint)chain.Length) throw new FormatException("the arm names a piece the chain doesn't have");
        if (blade >= chain.Length) throw new FormatException("the blade is not in the chain");
        var a = chain[stick].At; var b = chain[bucket].At; var foot = new Vector2(chain[boom].At.X, chain[slew].At.Y + chain[boom].At.Y);
        return new ArmLook(slew, boom, stick, bucket, blade, foot, MathF.Max(0.1f, new Vector2(a.X, a.Y).Length()), MathF.Max(0.1f, new Vector2(b.X, b.Y).Length()), tip, depth, stowed, bladeDown, bladeUp, [.. keys.OrderBy(k => k.Phase)]);
    }

    /// <summary>Where the teeth go at <paramref name="phase"/>, in the arm's plane (m out from the slew ring, m up from the ground), and the scoop's turn from the stick (radians), for a
    /// cut <paramref name="reach"/> m away; <paramref name="surface"/>: no trench (a building, a bank line).</summary>
    public (Vector2 Tip, float Curl) At(float phase, float reach, bool surface)
    {
        var n = Keys.Length; phase -= MathF.Floor(phase); var j = n - 1; for (var k = 0; k < n; k++) if (Keys[k].Phase <= phase) j = k; var k0 = Keys[j]; var k1 = Keys[(j + 1) % n];
        float p0 = k0.Phase, p1 = j + 1 < n ? k1.Phase : Keys[0].Phase + 1, ph = phase < p0 ? phase + 1 : phase; var t = Math.Clamp((ph - p0) / MathF.Max(1e-4f, p1 - p0), 0, 1); t = t * t * (3 - 2 * t);
        Vector2 P(ArmKey k) => new(k.Reach + (k.Rel ? reach : 0), k.Height + (k.Floor && !surface ? -Depth : 0));
        return (Vector2.Lerp(P(k0), P(k1), t), (k0.Curl + (k1.Curl - k0.Curl) * t) * MathF.PI / 180);
    }

    /// <summary>The angles of boom, stick, scoop and blade (into <paramref name="ang"/> at their links; the slew is the caller's) at that point of the cycle, eased to stowed by
    /// <paramref name="stow"/> (0 at work .. 1 stowed). With the scoop's curl from the stick given, the stick and scoop are one rigid piece from the boom's tip to the teeth, so boom
    /// and that piece are solved as two links with the elbow up, and the teeth land where the key puts them. Allocates nothing.</summary>
    public void Angles(float phase, float reach, bool surface, float stow, Span<float> ang)
    {
        var (tip, curl) = At(phase, reach, surface); float c = MathF.Cos(curl), s = MathF.Sin(curl);
        var v = new Vector2(StickLong + Tip.X * c - Tip.Y * s, Tip.X * s + Tip.Y * c); float l1 = BoomLong, l2 = v.Length(), off = MathF.Atan2(v.Y, v.X); // the boom's tip to the teeth, in the stick's frame
        var d = tip - Foot; var len = Math.Clamp(d.Length(), MathF.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.01f);
        var boom = MathF.Atan2(d.Y, d.X) + MathF.Acos(Math.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1, 1));
        var elbow = Foot + l1 * new Vector2(MathF.Cos(boom), MathF.Sin(boom)); var to = tip - elbow; var stick = MathF.Atan2(to.Y, to.X) - off - boom;
        stick = MathF.IEEERemainder(stick, MathF.Tau); if (!float.IsFinite(boom + stick)) { boom = Stowed[0]; stick = Stowed[1]; }
        stow = Math.Clamp(stow, 0, 1); ang[Boom] = boom + (Stowed[0] - boom) * stow; ang[Stick] = stick + (Stowed[1] - stick) * stow; ang[Bucket] = curl + (Stowed[2] - curl) * stow;
        if (Blade >= 0) ang[Blade] = BladeDown + (BladeUp - BladeDown) * stow;
    }
}
