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
/// - the Plough's wreck (its chain of pieces, stowed pose and dig cycle are read by the Plough's own loader, CrowdPlough.cs, which calls this for its variants).
/// A missing or broken file falls back: a damaged model to the repaired one, a wreck to stand-in boxes; each said once in the log.
/// Sidecars without "variants" (the Ox) are read as before: only the turret and gun pieces.
/// </summary>
public sealed partial class CrowdKind
{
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
    /// <summary>The family's sidecar has variants: a Build 5 vehicle (the truck, the Sower, the Plough).</summary>
    public bool IsVehicle { get; private set; }
    /// <summary>Build 5 (W 7.8, the gaps track): where its smoke rises, the sidecar's "smoke.at" (this kind's frame): over the engine. NaN: none given (the stand-in's own point is used).</summary>
    public Vector3 SmokeAt { get; private set; } = new(float.NaN);

    // ---- v0.1.2 (vehiclelook, plan B12 2.8): the running gear as the picture draws it (CrowdRide.cs, CrowdRiding.cs) ----

    /// <summary>A wheel drawn as its own piece: its hub at rest (this kind's frame), on the right (the left model turned half round), steered by BodyView.Steer, flat (the
    /// flat model, lower, not turning its flat spot round), and which spring point it rides.</summary>
    public readonly record struct WheelPiece(Vector3 At, bool Right, bool Steered, bool Flat, int Point);
    /// <summary>The wheels drawn as pieces (the truck's and the Sower's six); empty for tracks (their wheels are in the hull, their links run on its strips).</summary>
    public WheelPiece[] WheelPieces { get; private set; } = [];
    /// <summary>The wheel's model and the flat one's (null when its files are missing: said once), and their radii (m).</summary>
    public CrowdKind? WheelModel { get; private set; }
    public CrowdKind? FlatWheelModel { get; private set; }
    public float WheelRadius { get; private set; } = 0.5f;
    public float FlatRadius { get; private set; } = 0.4f;
    /// <summary>Where each spring asks the ground (x forward, y the kind's right, m): each wheel, or each road wheel of each track. Empty: not a vehicle that rides.</summary>
    public Vector2[] RidePoints { get; private set; } = [];
    /// <summary>On tracks (else wheels); half the distance between its two sides (m).</summary>
    public bool Tracked { get; private set; }
    public float HalfTrack { get; private set; } = 1;
    /// <summary>The springs' feel (the sidecar's "springs"; plain ones when it gives none, said once).</summary>
    public RideMaths.Spec Springs { get; private set; } = RideMaths.Spec.Plain;
    /// <summary>The tracks' strips in the hull's texture (the sidecar's "track_uv"): the left's u from X to Y, the right's from Z to W; a link's length in v (0: no running
    /// tracks) and in metres. crowd.vert slides each strip by the share of a link its track has run (CrowdPass's track rows, the body's Age bits 18-31).</summary>
    public Vector4 TrackStrips { get; private set; }
    /// <summary>The strips' extent along v (the left's from X to Y, the right's from Z to W): only texels inside both their u and v slide, so the swatches and the cut strip that
    /// share the strips' columns in the kit's maps stay put.</summary>
    public Vector4 TrackStripsV { get; private set; }
    public float TrackPeriod { get; private set; }
    public float TrackLink { get; private set; } = 0.16f;
    /// <summary>The seats are in the turret's frame and turn with it (the howitzer tank's open-backed turret: "seats_on": "turret").</summary>
    public bool SeatsOnTurret { get; private set; }
    /// <summary>v0.1.6 (crews): its crew ride inside, out of sight (the Ox: the sidecar's "crew"), but for its machine gunner, who stands at GunnerAt (feet, hull frame) turned GunnerTurn
    /// about up, working the gun on the deck.</summary>
    public bool CrewInside { get; private set; }
    public bool HasGunner { get; private set; }
    public Vector3 GunnerAt { get; private set; }
    public float GunnerTurn { get; private set; }
    /// <summary>v0.3.4 (v034-thatch): the Thatch's spotter, the crew's leader, is drawn too: kneeling at SpotterAt (feet, in the turret's frame: he turns with the hood) turned
    /// SpotterTurn about up, his head at the hood's slot (the sidecar's crew.spotter).</summary>
    public bool HasSpotter { get; private set; }
    public Vector3 SpotterAt { get; private set; }
    public float SpotterTurn { get; private set; }
    /// <summary>Exhaust pipes' mouths and the way their smoke leaves (this kind's frame), and its two headlamps; empty when the sidecar gives none.</summary>
    public Vector3[] Exhausts { get; private set; } = [];
    public Vector3 ExhaustDir { get; private set; } = Vector3.UnitY;
    public Vector3[] Lamps { get; private set; } = [];

    /// <summary>Reads the sidecar of a kind drawn from files, if it has one. A broken sidecar leaves the kind without what it lists, said. One thread per kind.</summary>
    private static void Vehicle(CrowdKind kind, KindInfo info, Action<string> say, string assets)
    {
        var model = Path.GetFileNameWithoutExtension(kind.Source.Model.Path); var hull = model.EndsWith("_hull", StringComparison.OrdinalIgnoreCase); var family = hull ? model[..^5] : model;
        var spec = Path.Combine(Path.GetDirectoryName(kind.Source.Model.Path)!, family + ".vehicle.json"); if (!File.Exists(spec)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(spec), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); var r = doc.RootElement;
            var pieces = r.TryGetProperty("pieces"u8, out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
            if (hull && pieces.ValueKind == JsonValueKind.Object && !r.TryGetProperty("chain"u8, out _) && !Riders(kind, info, say, assets, r, pieces)) return; // the turret and gun (the Ox's way); a chain's pieces are the Plough loader's
            Running(kind, info, say, assets, r, family); // v0.1.2 (vehiclelook): wheels, springs, tracks, exhausts, lamps
            if (!r.TryGetProperty("variants"u8, out var variants) || variants.ValueKind != JsonValueKind.Object) return; // a Build 4 sidecar: nothing more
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
            if (r.TryGetProperty("smoke"u8, out var sm) && sm.ValueKind == JsonValueKind.Object && sm.TryGetProperty("at"u8, out var sa) && sa.ValueKind == JsonValueKind.Array && sa.GetArrayLength() >= 3)
            {
                var at = V(sa); if (float.IsFinite(at.X + at.Y + at.Z)) kind.SmokeAt = at; else say($"BROKEN FILE for {family}.vehicle.json: its smoke point is not a number; the stand-in's is used");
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
                kind.Seats = [.. list]; kind.SeatsOnTurret = r.TryGetProperty("seats_on"u8, out var on) && on.ValueKind == JsonValueKind.String && on.GetString() == "turret"; kind.Damaged?.Share(kind);
            }
            if (r.TryGetProperty("crew"u8, out var crew) && crew.ValueKind == JsonValueKind.Object) // v0.1.6 (crews): the Ox's crew inside, its machine gunner at his gun
            {
                kind.CrewInside = crew.TryGetProperty("inside"u8, out var inside) && inside.ValueKind == JsonValueKind.True;
                if (crew.TryGetProperty("gunner"u8, out var gn) && gn.ValueKind == JsonValueKind.Object)
                {
                    var f = gn.TryGetProperty("face"u8, out var gf) ? V(gf) : new Vector3(-1, 0, 0); kind.GunnerAt = V(gn.GetProperty("at"u8)); kind.GunnerTurn = MathF.Atan2(-f.Z, f.X); kind.HasGunner = true;
                }
                if (crew.TryGetProperty("spotter"u8, out var sp) && sp.ValueKind == JsonValueKind.Object) // v0.3.4 (v034-thatch): the Thatch's spotter at the hood's slot
                {
                    var f = sp.TryGetProperty("face"u8, out var sf) ? V(sf) : new Vector3(1, 0, 0); kind.SpotterAt = V(sp.GetProperty("at"u8)); kind.SpotterTurn = MathF.Atan2(-f.Z, f.X); kind.HasSpotter = true;
                }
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
            if (kind.Damaged is { } hurt && r.TryGetProperty("wheel_pieces"u8, out var wp) && wp.TryGetProperty("flat_in"u8, out var fi) && fi.TryGetProperty("damaged"u8, out var flats) && flats.ValueKind == JsonValueKind.Array)
            {
                var names = flats.EnumerateArray().Select(f => f.GetString()).ToHashSet(); var at = wp.GetProperty("at"u8); var order = at.EnumerateObject().Select(o => o.Name).ToArray(); // the same order Running read them in
                hurt.WheelPieces = [.. hurt.WheelPieces.Select((w, i) => i < order.Length && names.Contains(order[i]) ? w with { Flat = true } : w)];
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException or IndexOutOfRangeException or ArgumentException or AssetException)
        {
            say($"BROKEN FILE {spec}, the {info.Name} is drawn without what it lists: {e.Message}");
        }
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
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
        WheelPieces = hull.WheelPieces; WheelModel = hull.WheelModel; FlatWheelModel = hull.FlatWheelModel; WheelRadius = hull.WheelRadius; FlatRadius = hull.FlatRadius; RidePoints = hull.RidePoints; Tracked = hull.Tracked;
        HalfTrack = hull.HalfTrack; Springs = hull.Springs; TrackStrips = hull.TrackStrips; TrackStripsV = hull.TrackStripsV; TrackPeriod = hull.TrackPeriod; TrackLink = hull.TrackLink; SeatsOnTurret = hull.SeatsOnTurret; Exhausts = hull.Exhausts;
        CrewInside = hull.CrewInside; HasGunner = hull.HasGunner; GunnerAt = hull.GunnerAt; GunnerTurn = hull.GunnerTurn; // v0.1.6 (crews)
        HasSpotter = hull.HasSpotter; SpotterAt = hull.SpotterAt; SpotterTurn = hull.SpotterTurn; // v0.3.4 (v034-thatch)
        ExhaustDir = hull.ExhaustDir; Lamps = hull.Lamps; SmokeAt = hull.SmokeAt;
    }

    /// <summary>v0.1.2 (vehiclelook): the running gear from the sidecar. Each part missing from it is said once (when the kind is made) and drawn without: no wheel pieces, plain
    /// springs on the contacts, still tracks. Never throws for a missing entry; a broken one is the caller's BROKEN FILE.</summary>
    private static void Running(CrowdKind kind, KindInfo info, Action<string> say, string assets, JsonElement r, string family)
    {
        static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
        static bool Has(JsonElement r, ReadOnlySpan<byte> name, JsonValueKind of, out JsonElement e) => r.TryGetProperty(name, out e) && e.ValueKind == of;
        var file = family + ".vehicle.json"; kind.Tracked = Has(r, "kind"u8, JsonValueKind.String, out var k) && k.GetString() == "tracked";
        var points = new List<Vector2>(); var wheels = new List<WheelPiece>();
        // Wheels as pieces (the truck, the Sower).
        if (Has(r, "wheel_pieces"u8, JsonValueKind.Object, out var wp))
        {
            var whole = Piece(info, wp.GetProperty("whole"u8).GetString()!, say, assets, out var why); if (whole is null) say($"BROKEN FILE for {info.Name}'s wheels ({file}): drawn without them ({why})");
            var flat = wp.TryGetProperty("flat"u8, out var fl) ? Piece(info, fl.GetString()!, say, assets, out var whyFlat) : null; kind.WheelModel = whole; kind.FlatWheelModel = flat ?? whole;
            kind.WheelRadius = Math.Clamp(wp.TryGetProperty("radius"u8, out var rr) ? rr.GetSingle() : 0.5f, 0.05f, 3); kind.FlatRadius = Math.Clamp(wp.TryGetProperty("flat_radius"u8, out var fr) ? fr.GetSingle() : kind.WheelRadius, 0.05f, kind.WheelRadius);
            var steered = wp.TryGetProperty("steered"u8, out var st) && st.ValueKind == JsonValueKind.Array ? st.EnumerateArray().Select(e => e.GetString()).ToHashSet() : [];
            foreach (var w in wp.GetProperty("at"u8).EnumerateObject())
            {
                var at = V(w.Value); if (points.Count >= RideMaths.Most || !float.IsFinite(at.X + at.Y + at.Z)) continue;
                wheels.Add(new WheelPiece(at, at.Z > 0, steered.Contains(w.Name), false, points.Count)); points.Add(new Vector2(at.X, at.Z));
            }
        }
        else if (!kind.Tracked) say($"{file} has no wheel_pieces: the {info.Name}'s wheels are drawn as part of its body");
        // Springs: the road wheels of each track, or the wheels; else the contacts.
        if (Has(r, "springs"u8, JsonValueKind.Object, out var sp))
        {
            float N(ReadOnlySpan<byte> name, float or) => sp.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number ? e.GetSingle() : or;
            var plain = RideMaths.Spec.Plain; kind.Springs = new RideMaths.Spec(N("travel"u8, plain.Travel), N("springHz"u8, plain.Hz), N("damping"u8, plain.Damping), N("pitchPerAccel"u8, plain.PitchPerAccel), N("rollPerSide"u8, plain.RollPerSide), N("jolt"u8, plain.Jolt));
            if (kind.Tracked && sp.TryGetProperty("bogies"u8, out var bogies) && bogies.ValueKind == JsonValueKind.Array)
            {
                var y = N("track_y"u8, r.TryGetProperty("track_y"u8, out var ty) ? ty.GetSingle() : 1.3f);
                foreach (var side in (ReadOnlySpan<float>)[-1f, 1f]) foreach (var b in bogies.EnumerateArray()) if (points.Count < RideMaths.Most) points.Add(new Vector2(b.GetSingle(), side * y));
            }
        }
        else say($"{file} has no springs: the {info.Name} rides on plain ones");
        if (points.Count == 0 && Has(r, "contacts"u8, JsonValueKind.Array, out var contacts)) foreach (var c in contacts.EnumerateArray()) if (points.Count < RideMaths.Most) { var at = V(c); points.Add(new Vector2(at.X, at.Z)); }
        kind.RidePoints = [.. points.Where(p => float.IsFinite(p.X + p.Y))]; kind.WheelPieces = [.. wheels]; kind.HalfTrack = kind.RidePoints.Length > 0 ? MathF.Max(0.5f, kind.RidePoints.Max(p => MathF.Abs(p.Y))) : 1;
        // Tracks that run.
        if (Has(r, "track_uv"u8, JsonValueKind.Object, out var tu))
        {
            var left = tu.GetProperty("left"u8); var right = tu.GetProperty("right"u8); var period = tu.GetProperty("period_v"u8).GetSingle(); var link = tu.TryGetProperty("link"u8, out var l) ? l.GetSingle() : 0.16f;
            if (period > 0 && period < 0.5f && link > 0.01f && float.IsFinite(period + link)) { kind.TrackStrips = new Vector4(left[0].GetSingle(), left[2].GetSingle(), right[0].GetSingle(), right[2].GetSingle()); kind.TrackStripsV = new Vector4(left[1].GetSingle(), left[3].GetSingle(), right[1].GetSingle(), right[3].GetSingle()); kind.TrackPeriod = period; kind.TrackLink = link; }
            else say($"BROKEN FILE for {file}: its track_uv's period or link is out of range; the tracks stand still");
        }
        else if (kind.Tracked) say($"{file} has no track_uv: the {info.Name}'s tracks stand still");
        // Exhausts and lamps (for the dust and smoke, and the headlamps on the sprung hull).
        if (Has(r, "exhaust"u8, JsonValueKind.Array, out var ex)) kind.Exhausts = [.. ex.EnumerateArray().Take(4).Select(V).Where(p => float.IsFinite(p.X + p.Y + p.Z))];
        if (Has(r, "exhaust_dir"u8, JsonValueKind.Array, out var ed) && V(ed) is var dir && dir.LengthSquared() > 1e-4f && float.IsFinite(dir.X + dir.Y + dir.Z)) kind.ExhaustDir = Vector3.Normalize(dir);
        if (Has(r, "headlamps"u8, JsonValueKind.Array, out var hl)) kind.Lamps = [.. hl.EnumerateArray().Take(2).Select(V).Where(p => float.IsFinite(p.X + p.Y + p.Z))];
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
        if (what is WreckKind.Ox or WreckKind.HowitzerTank or WreckKind.Thatch /* v0.3.4 (v034-thatch) */) // v0.1.2 (armour W4): a tank burnt out on its tracks, the turret jammed askew (until vehicle-look's wreck models)
        {
            name = what == WreckKind.Ox ? "ox_wreck" : what == WreckKind.Thatch ? "thatch_wreck" : "howitzer_tank_wreck"; var ox = what == WreckKind.Ox; float hl = ox ? 3.8f : what == WreckKind.Thatch ? 3.0f : 3.6f, hw = ox ? 1.8f : what == WreckKind.Thatch ? 1.5f : 1.7f;
            black = [(new(0, 0.5f, hw - 0.33f), new(hl, 0.5f, 0.33f)), (new(0, 0.5f, -hw + 0.33f), new(hl, 0.5f, 0.33f)), (new(0, 1.25f, 0), new(hl * 0.9f, 0.3f, hw * 0.75f))];
            rust = [(new(ox ? 0.2f : -0.8f, ox ? 1.85f : 2.0f, 0.15f), new(1.2f, 0.35f, 1.1f))]; pale = [(new(ox ? 2.6f : 1.4f, ox ? 1.95f : 2.3f, 0.5f), new(2.2f, 0.14f, 0.14f))]; // the barrel, dropped and askew
            min = new(-hl, 0, -hw); max = new(hl + 2.5f, 2.6f, hw);
        }
        else if (what == WreckKind.Plough)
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
