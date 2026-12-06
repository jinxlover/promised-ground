using System.Numerics;
using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// Build 5 (items 7, 20, 35; W 7, AD 10.1-10.2, critic C4 and C11; the vehicles-wire track). A vehicle's sidecar, assets/models/&lt;family&gt;.vehicle.json, beside the model it is drawn from
/// ("truck.glb" is the family "truck"; "sower_hull.glb" and "plough_hull.glb" the families "sower" and "plough"). A sidecar with "variants" gives:
/// - the damaged and wreck models (the picture picks one by the body's health: war.json vehicleLooks; a wreck is drawn for a wreck object, IWar.CopyWrecks);
/// - the truck's bench seats (11, with the way each man faces) and its load box, the bed;
/// - the Sower's rockets (one model drawn per loaded slot, in firing order) and its legs (one piece turned about its pivot);
/// - the Plough's chain of pieces (cab, boom, stick, scoop, blade), each turned about its pin, its stowed pose and the dig cycle's keys (the plough track poses and draws the chain).
/// A missing or broken file falls back: a damaged model to the repaired one, a wreck to stand-in boxes, any piece of the Plough's arm to the Plough as boxes; each said once in the log.
/// Sidecars without "variants" (the Ox) are read as before: only the turret and gun pieces.
/// </summary>
public sealed partial class CrowdKind
{
    /// <summary>One piece of a chain (the Plough's arm): its kind, the link it hangs from (-1: the hull), its pin in the parent's frame, the axis it turns about and how far (radians).</summary>
    public readonly record struct ChainLink(string Name, CrowdKind Piece, int Parent, Vector3 At, Vector3 Axis, float Min, float Max);
    /// <summary>One key of the Plough's dig cycle (plough.vehicle.json "dig_cycle"): where the scoop's tip stands in the cab's frame (reach out, height over the ground, m), its curl, the cab's
    /// slew and the two-link answer (boom and stick), all in radians.</summary>
    public readonly record struct DigKey(string Phase, float Reach, float Height, float Curl, float Slew, float Boom, float Stick);
    /// <summary>A seat: where a man's feet are (the bed's floor under the bench, in this kind's frame) and the turn about up that faces him the way he sits (models face +X).</summary>
    public readonly record struct SeatPlace(Vector3 At, float Turn);

    /// <summary>The model drawn while it is damaged (below vehicleLooks.damagedBelow), or null: the repaired one stays.</summary>
    public CrowdKind? Damaged { get; private set; }
    /// <summary>The model drawn for its wreck (and when it lies dead), or null: stand-in boxes (<see cref="WreckStandIn"/>).</summary>
    public CrowdKind? Wreck { get; private set; }
    /// <summary>Bench seats from the sidecar (the truck: 11). Empty: riders sit on its back as before.</summary>
    public SeatPlace[] Seats { get; private set; } = [];
    /// <summary>The load box on the bed (centre and half size, this kind's frame); HasBed false: none.</summary>
    public Vector3 BedAt { get; private set; }
    public Vector3 BedHalf { get; private set; }
    public bool HasBed { get; private set; }
    /// <summary>The Sower: one rocket's model, drawn at each slot still loaded (the rack's frame, in firing order), and its legs: one piece at a pivot on the hull, turned about Axis by up to
    /// LegsUp (radians, raised) from down (0).</summary>
    public CrowdKind? Rocket { get; private set; }
    public Vector3[] RocketSlots { get; private set; } = [];
    public CrowdKind? Legs { get; private set; }
    public Vector3 LegsAt { get; private set; }
    public Vector3 LegsAxis { get; private set; } = Vector3.UnitZ;
    public float LegsUp { get; private set; }
    /// <summary>The Plough's arm, from the cab out: every link of the sidecar's "chain" in its order; the stowed pose (radians, by link); the scoop's tip in the scoop's frame; the cycle.</summary>
    public ChainLink[] Chain { get; private set; } = [];
    public float[] ChainStowed { get; private set; } = [];
    public Vector3 Tip { get; private set; }
    public DigKey[] DigCycle { get; private set; } = [];
    /// <summary>The family's sidecar has variants: a Build 5 vehicle (the truck, the Sower, the Plough).</summary>
    public bool IsVehicle { get; private set; }

    /// <summary>Reads the sidecar of a kind drawn from files, if it has one. False: the kind must be drawn as boxes (the Plough with a broken arm piece). One thread per kind.</summary>
    private static bool Vehicle(CrowdKind kind, KindInfo info, Action<string> say, string assets)
    {
        var model = Path.GetFileNameWithoutExtension(kind.Source.Model.Path); var hull = model.EndsWith("_hull", StringComparison.OrdinalIgnoreCase); var family = hull ? model[..^5] : model;
        var spec = Path.Combine(Path.GetDirectoryName(kind.Source.Model.Path)!, family + ".vehicle.json"); if (!File.Exists(spec)) return true;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(spec), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var r = doc.RootElement;
            var pieces = r.TryGetProperty("pieces"u8, out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
            if (hull && pieces.ValueKind == JsonValueKind.Object && !Riders(kind, info, say, assets, r, pieces)) return !r.TryGetProperty("chain"u8, out _); // the turret and gun (the Ox's way)
            if (!r.TryGetProperty("variants"u8, out var variants) || variants.ValueKind != JsonValueKind.Object) return true; // a Build 4 sidecar: nothing more
            kind.IsVehicle = true;
            // The variants: each its own model, with the hull's riding pieces (the damaged Sower keeps its rack).
            if (variants.TryGetProperty("damaged"u8, out var dm) && dm.GetString() is { Length: > 0 } damaged)
            {
                var d = Piece(info, damaged, say, assets, out var why); if (d is null) say($"BROKEN FILE for {damaged}: the {info.Name} keeps its whole look when damaged ({why})"); else { d.Share(kind); kind.Damaged = d; }
            }
            if (variants.TryGetProperty("wreck"u8, out var wr) && wr.GetString() is { Length: > 0 } wreck)
            {
                var w = Piece(info, wreck, say, assets, out var why); if (w is null) say($"BROKEN FILE for {wreck}: the {info.Name}'s wreck is drawn as boxes ({why})"); else kind.Wreck = w;
            }
            // Seats on the benches and the load box: a man's feet go on the bed's floor under his seat.
            var floor = r.TryGetProperty("bed"u8, out var bed) ? V(bed.GetProperty("centre"u8)).Y : float.NaN;
            if (r.TryGetProperty("bed"u8, out bed)) { kind.BedAt = V(bed.GetProperty("centre"u8)); kind.BedHalf = V(bed.GetProperty("half"u8)); kind.HasBed = true; }
            if (r.TryGetProperty("seats"u8, out var seats) && seats.ValueKind == JsonValueKind.Array)
            {
                var list = new List<SeatPlace>();
                foreach (var s in seats.EnumerateArray())
                {
                    var at = V(s.GetProperty("at"u8)); var face = s.TryGetProperty("face"u8, out var f) ? V(f) : new Vector3(0, 0, at.Z > 0 ? -1 : 1);
                    list.Add(new SeatPlace(at with { Y = float.IsFinite(floor) ? floor : at.Y - 0.45f }, MathF.Atan2(-face.Z, face.X))); // turned about up: +X goes to (cos, 0, -sin)
                }
                kind.Seats = [.. list]; kind.Damaged?.Share(kind);
            }
            // The Sower's rockets and legs.
            if (pieces.ValueKind == JsonValueKind.Object && pieces.TryGetProperty("Rocket"u8, out var rk) && r.TryGetProperty("rockets"u8, out var rockets))
            {
                var rocket = Piece(info, rk.GetString()!, say, assets, out var why);
                if (rocket is null) say($"BROKEN FILE for {rk.GetString()}: the {info.Name}'s rockets are drawn as rods ({why})"); else { kind.Rocket = rocket; kind.RocketSlots = [.. rockets.GetProperty("slots"u8).EnumerateArray().Select(V)]; }
            }
            if (pieces.ValueKind == JsonValueKind.Object && pieces.TryGetProperty("Legs"u8, out var lg) && r.TryGetProperty("legs"u8, out var legs))
            {
                var leg = Piece(info, lg.GetString()!, say, assets, out var why);
                if (leg is null) say($"BROKEN FILE for {lg.GetString()}: the {info.Name}'s legs are drawn as posts ({why})");
                else { kind.Legs = leg; kind.LegsAt = V(legs.GetProperty("at"u8)); kind.LegsAxis = Vector3.Normalize(V(legs.GetProperty("axis"u8))); kind.LegsUp = legs.GetProperty("up"u8).GetSingle() * (MathF.PI / 180); }
            }
            kind.Damaged?.Share(kind);
            // The Plough's chain: every piece must load, or the whole Plough is drawn as boxes (a hull with no arm would read wrong).
            if (r.TryGetProperty("chain"u8, out var chain) && chain.ValueKind == JsonValueKind.Array)
            {
                var links = new List<ChainLink>(); var made = new Dictionary<string, CrowdKind>(StringComparer.OrdinalIgnoreCase);
                if (kind.Pieces.Length >= 2) { made[pieces.GetProperty("Turret"u8).GetString()!] = kind.Pieces[0]; made[pieces.GetProperty("Gun"u8).GetString()!] = kind.Pieces[1]; }
                foreach (var c in chain.EnumerateArray())
                {
                    var name = c.GetProperty("piece"u8).GetString()!; var parent = c.GetProperty("parent"u8).GetString()!;
                    if (!made.TryGetValue(name, out var piece)) { piece = Piece(info, name, say, assets, out var why); if (piece is null) { say($"BROKEN FILE for {name}: the {info.Name} is drawn as boxes ({why})"); return false; } made[name] = piece; }
                    var up = links.FindIndex(l => l.Name.Equals(parent, StringComparison.OrdinalIgnoreCase)); if (up < 0 && !parent.Equals(model, StringComparison.OrdinalIgnoreCase)) throw new JsonException($"chain: {name} hangs from {parent}, which comes later or is not in it");
                    links.Add(new ChainLink(name, piece, up, V(c.GetProperty("at"u8)), Vector3.Normalize(V(c.GetProperty("axis"u8))), c.GetProperty("min"u8).GetSingle() * (MathF.PI / 180), c.GetProperty("max"u8).GetSingle() * (MathF.PI / 180)));
                }
                kind.Chain = [.. links]; kind.ChainStowed = new float[links.Count];
                if (r.TryGetProperty("stowed"u8, out var stowed))
                    for (var i = 0; i < links.Count; i++)
                    {
                        var key = links[i].Name.Contains("cab") ? "slew" : links[i].Name[(links[i].Name.LastIndexOf('_') + 1)..]; // plough_cab -> slew, plough_boom -> boom ...
                        if (stowed.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Number) kind.ChainStowed[i] = a.GetSingle() * (MathF.PI / 180);
                    }
                if (r.TryGetProperty("tip"u8, out var tip)) kind.Tip = V(tip);
                if (r.TryGetProperty("dig_cycle"u8, out var cycle) && cycle.TryGetProperty("keys"u8, out var keys))
                    kind.DigCycle = [.. keys.EnumerateArray().Select(k => new DigKey(k.GetProperty("phase"u8).GetString()!, F(k, "reach"u8), F(k, "height"u8), F(k, "curl"u8) * (MathF.PI / 180), F(k, "slew"u8) * (MathF.PI / 180), F(k, "boom"u8) * (MathF.PI / 180), F(k, "stick"u8) * (MathF.PI / 180)))];
            }
            return true;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException or IndexOutOfRangeException or ArgumentException or AssetException)
        {
            say($"BROKEN FILE {spec}, the {info.Name} is drawn without what it lists: {e.Message}"); return !HasChain(spec);
        }
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        static float F(JsonElement e, ReadOnlySpan<byte> n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : 0;
        static bool HasChain(string spec) { try { return File.ReadAllText(spec).Contains("\"chain\"", StringComparison.Ordinal); } catch (IOException) { return false; } }
    }

    /// <summary>The turret and gun riding a hull (the Ox's way, Build 4): "pieces" Turret and Gun, "turret_at", "gun_at", and the rail gun's "belt". False: a piece is missing or broken (said).</summary>
    private static bool Riders(CrowdKind hull, KindInfo info, Action<string> say, string assets, JsonElement r, JsonElement pieces)
    {
        string[] names = [pieces.GetProperty("Turret"u8).GetString()!, pieces.GetProperty("Gun"u8).GetString()!]; var made = new CrowdKind[names.Length];
        for (var k = 0; k < names.Length; k++) { var piece = Piece(info, names[k], say, assets, out var why); if (piece is null) { say($"BROKEN FILE for {names[k]}: the {info.Name} is drawn without it ({why})"); return false; } made[k] = piece; }
        hull.TurretAt = V(r.GetProperty("turret_at"u8)); hull.GunAt = V(r.GetProperty("gun_at"u8)); hull.Pieces = made;
        if (r.TryGetProperty("belt"u8, out var belt) && belt.GetProperty("uv_rect"u8) is var rect && hull.Source.Coat is not null)
            hull.Belt = new Vector4(rect[0].GetSingle(), rect[2].GetSingle(), 0, Math.Clamp(belt.GetProperty("period_v"u8).GetSingle(), 0, 0.5f));
        return true;
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    }

    /// <summary>A piece or variant from its own files, or null when they are missing or broken (never a stand-in in its place; the caller says so, once, with why).</summary>
    private static CrowdKind? Piece(KindInfo info, string name, Action<string> say, string assets, out string why)
    {
        var glb = Path.Combine(assets, "models", name + ".glb"); why = "the file is missing"; if (!File.Exists(glb)) return null;
        try { why = ""; return Bake(info with { Name = name }, FromFiles(info with { Name = name }, assets, glb), say); }
        catch (AssetException e) { why = e.Message; return null; }
    }

    /// <summary>A variant rides what its hull carries: the turret and gun, the seats, the bed, the Sower's rockets and legs.</summary>
    private void Share(CrowdKind hull)
    {
        Pieces = hull.Pieces; TurretAt = hull.TurretAt; GunAt = hull.GunAt; Belt = hull.Belt; Seats = hull.Seats; BedAt = hull.BedAt; BedHalf = hull.BedHalf; HasBed = hull.HasBed;
        Rocket = hull.Rocket; RocketSlots = hull.RocketSlots; Legs = hull.Legs; LegsAt = hull.LegsAt; LegsAxis = hull.LegsAxis; LegsUp = hull.LegsUp; IsVehicle = hull.IsVehicle;
    }

    /// <summary>Which model a living vehicle shows at this share of its health (0..1): the damaged one below <paramref name="damagedBelow"/>, else itself. Dead: its wreck (null: stand-in boxes).</summary>
    public CrowdKind? ByHealth(float health, bool dead, float damagedBelow) => dead ? Wreck : Damaged is { } d && health < damagedBelow ? d : this;

    // ---- Stand-ins -------------------------------------------------------------------------------------------------------

    /// <summary>STAND-IN wrecks (C11), until the wreck models are approved, or when they are missing: the vehicle's shape as charred, rusted boxes lying low, upright (never rolled).
    /// Truck and Sower: chassis, burnt cab, bed and bare hoops on its rims; the Sower its rack slumped. Plough: tracks, deck, cab and its pale arm slumped to the ground.</summary>
    public static CrowdKind WreckStandIn(WreckKind what, KindInfo info, Action<string> say)
    {
        (string Material, Vector4 Tint)[] paints = [("metal", new(0.035f, 0.032f, 0.03f, 1)), ("metal", new(0.16f, 0.075f, 0.04f, 1)), ("metal", new(0.38f, 0.36f, 0.33f, 1))];
        List<(Vector3, Vector3)> black, rust, pale; Vector3 min, max; string name;
        if (what == WreckKind.Plough)
        {
            name = "plough_wreck";
            black = [(new(0, 0.42f, 1.4f), new(2.4f, 0.4f, 0.3f)), (new(0, 0.42f, -1.4f), new(2.4f, 0.4f, 0.3f)), (new(0, 1.15f, 0), new(1.45f, 0.25f, 1.45f)), (new(0.55f, 1.85f, -0.85f), new(0.72f, 0.45f, 0.58f))];
            rust = [(new(-1.45f, 1.55f, 0), new(0.4f, 0.35f, 1.25f)), (new(-2.65f, 0.5f, 0), new(0.12f, 0.42f, 1.6f)), (new(4.6f, 0.35f, 0.25f), new(0.55f, 0.35f, 0.6f))];
            pale = [(new(2.8f, 0.85f, 0.25f), new(2.3f, 0.22f, 0.2f))]; // the boom, slumped
            min = new(-2.9f, 0, -1.7f); max = new(5.2f, 2.4f, 1.7f);
        }
        else
        {
            name = what == WreckKind.Sower ? "sower_wreck" : "truck_wreck"; const float drop = 0.23f;
            black = [(new(2.55f, 0.95f - drop, 0), new(0.85f, 0.75f, 1.15f)), (new(-1.65f, 1.3f - drop, 0), new(1.95f, 0.08f, 1.15f)), (new(0.2f, 0.7f - drop, 0), new(3.4f, 0.15f, 0.5f))];
            foreach (var x in new[] { 2.35f, -1.25f, -2.65f }) foreach (var s in new[] { -1, 1 }) black.Add((new(x, 0.32f, s * 1.0f), new(0.32f, 0.32f, 0.12f))); // burnt to the rims
            rust = [(new(-1.65f, 1.6f - drop, 1.15f), new(1.9f, 0.22f, 0.04f)), (new(-1.65f, 1.6f - drop, -1.15f), new(1.9f, 0.22f, 0.04f))];
            if (what == WreckKind.Sower) rust.Add((new(-1.2f, 1.9f - drop, 0), new(1.2f, 0.3f, 0.9f))); // the rack slumped on the bed
            else foreach (var x in new[] { 0.4f, -0.55f, -2.55f, -3.5f }) { rust.Add((new(x, 2.2f - drop, 1.1f), new(0.04f, 0.75f, 0.04f))); rust.Add((new(x, 2.2f - drop, -1.1f), new(0.04f, 0.75f, 0.04f))); } // bent hoops, one gone
            pale = [];
            min = new(-3.6f, 0, -1.25f); max = new(3.6f, 2.95f, 1.25f);
        }
        return Bake(info with { Name = name }, Generated(name, [black, rust, pale], paints, min, max), say);
    }
}
