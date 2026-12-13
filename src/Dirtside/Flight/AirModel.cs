using System.Numerics;
using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Flight;

/// <summary>What moves a piece of an aircraft (v0310-picture). Rest: nothing; it stands at its sidecar's "rest".</summary>
internal enum AirMove : byte { Rest, Arm, Fan, Flap, Brake, Bay, SideDoor, Clinker, Leg, Wheel, Ramp, Turret, Gun, LampTurn, Lamp, DoorArm, DoorTurn, DoorGun, Hook, Winch }

/// <summary>One moving piece: its mesh (-1: a turn only), the joint it rides on (-1: the hull; always earlier in the list), its place there, its axis, and its range in degrees (Slide: metres along the axis).
/// Engine: which engine turns it (a fan), as CraftView.EnginesOut counts them. Far: still drawn at the far level. Side: whose door gun it belongs to, -1 left, 1 right. PoseA, PoseB: where it stands in the two poses
/// of the file's "door_guns" (the Lifter Mach 1: stowed, out; the Billygoat: its gunner at the left gun, at the right one).</summary>
internal struct AirJoint { public string Name; public int Mesh, On, Engine; public AirMove Move; public bool Slide, Far; public Vector3 At, Axis; public float From, To, Rest, Spins, PoseA, PoseB; public sbyte Side; }

/// <summary>Where one of the crew is, in the hull's frame: the floor under his seat or his feet, and the way he faces. Kneels: the Billygoat's door gunner.</summary>
internal readonly record struct AirSeat(Vector3 At, Vector3 Face, bool Kneels);

/// <summary>
/// v0.3.10 (v0310-picture, issue 89): one aircraft as the art made it, read from assets/models/&lt;craft&gt;.vehicle.json (docs/reports/v0310-art-air.md): every moving piece with its place, axis and range, and the
/// places for loads, ropes, smoke. X front, Y up, Z right, metres; the origin on the ground under its weight; turns right-handed, in degrees. No place or range is written in code.
/// </summary>
internal sealed class AirModel
{
    /// <summary>The sidecars, in CraftKind's order.</summary>
    public static readonly string[] Names = ["sparrow", "billygoat", "lifter"];
    /// <summary>Most moving pieces one aircraft may have (wheels counted).</summary>
    public const int MostJoints = 32;

    public required string Name; public required AirJoint[] Joints; public required int Hull, Hurt, Wreck, Glass; public required int[] Thrown;
    /// <summary>Its crew, in the file's order (Crew.cs says who plays what).</summary>
    public AirSeat[] Crew = [];
    /// <summary>The wire the hook hangs on (-1: none), where it leaves the hull, and its length as made (m). Crates: where the undersides of the two crates in the hold lie. LampAt: where the lamp's light leaves it, in the lamp's own frame.</summary>
    public int Cable = -1; public Vector3 CableAt, LampAt; public float CableLong = 8; public Vector3[] Crates = [];
    /// <summary>Its side doors have guns that must be stowed before they shut (the Lifter Mach 1).</summary>
    public bool Stows;
    /// <summary>It rolls and pitches about this point.</summary>
    public Vector3 Middle;
    /// <summary>Where its smoke leaves it: in one, whole (the middle of its chimneys) and hurt.</summary>
    public Vector3 Exhaust, Smoke;
    public float WheelRadius = 0.4f, RopeLong = 8; public int Rope = -1, RopeEnd = -1;
    public Vector3[] Racks = [], Tubes = [], Ropes = []; public Vector3? Bay;

    /// <param name="mesh">Loads a model file by its name; the answer is its number.</param>
    public static AirModel Read(string folder, string name, Func<string, int> mesh)
    {
        var path = Path.Combine(folder, name + ".vehicle.json");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path)); var root = doc.RootElement; var moving = root.GetProperty("moving"u8); var left = moving.EnumerateObject().ToList(); var joints = new List<AirJoint>(); var engines = 0;
            while (left.Count > 0)
            {
                var before = left.Count;
                for (var i = 0; i < left.Count; i++)
                {
                    var (key, e) = (left[i].Name, left[i].Value); var on = Text(e, "on"); var at = on is null ? -1 : joints.FindIndex(o => o.Name == on); if (on is not null && at < 0) continue; // its carrier first
                    var slide = e.TryGetProperty("slide"u8, out var way); var move = MoveOf(key, slide); var piece = Text(e, "piece");
                    joints.Add(new AirJoint { Name = key, Mesh = piece is null ? -1 : mesh(piece), On = at, At = V(e.GetProperty("at"u8)), Slide = slide, Axis = V(slide ? way : e.GetProperty("axis"u8)), From = F(e, "from", 0), To = F(e, "to", 0), Rest = F(e, "rest", 0),
                        Spins = F(e, "spins", 0), Move = move, Engine = move == AirMove.Fan ? engines++ : 0, Far = move is AirMove.Arm or AirMove.Fan or AirMove.Flap, Side = (sbyte)(!key.StartsWith("door_", StringComparison.Ordinal) ? 0 : key.EndsWith("_l", StringComparison.Ordinal) ? -1 : 1), PoseA = Posed(root, "stow", "at_left", key, F(e, "rest", 0)), PoseB = Posed(root, "out", "at_right", key, F(e, "rest", 0)) });
                    left.RemoveAt(i--);
                }
                if (left.Count == before) throw new AssetException(path, $"'{left[0].Name}' rides on a piece that isn't there");
            }
            var radius = 0.4f;
            if (root.TryGetProperty("wheels"u8, out var wheels))
            {
                var tyre = mesh(wheels.GetProperty("piece"u8).GetString()!); radius = F(wheels, "radius", radius);
                foreach (var leg in wheels.GetProperty("at"u8).EnumerateObject())
                {
                    var on = joints.FindIndex(o => o.Name == leg.Name); if (on < 0) throw new AssetException(path, $"a wheel is on '{leg.Name}', which isn't there");
                    joints.Add(new AirJoint { Name = "wheel_" + leg.Name, Mesh = tyre, On = on, At = V(wheels.GetProperty("on_leg"u8)), Axis = V(wheels.GetProperty("axis"u8)), Move = AirMove.Wheel, Far = true });
                }
            }
            if (joints.Count > MostJoints) throw new AssetException(path, $"{joints.Count} moving pieces, but at most {MostJoints} are drawn");
            var variants = root.GetProperty("variants"u8); var exhaust = Points(root, "exhaust"); var mean = Vector3.Zero; foreach (var p in exhaust) mean += p / exhaust.Length;
            var model = new AirModel
            {
                Name = name, Joints = [.. joints], WheelRadius = MathF.Max(0.05f, radius), Middle = V(root.GetProperty("middle"u8)), Exhaust = mean, Smoke = V(root.GetProperty("smoke"u8).GetProperty("at"u8)),
                Hull = mesh(variants.GetProperty("repaired"u8).GetString()!), Hurt = mesh(variants.GetProperty("damaged"u8).GetString()!), Wreck = mesh(variants.GetProperty("wreck"u8).GetString()!),
                Glass = mesh(root.GetProperty("glass"u8).GetProperty("piece"u8).GetString()!), Thrown = [.. root.GetProperty("thrown"u8).EnumerateArray().Select(t => mesh(t.GetString()!))],
                Racks = Points(root, "racks"), Tubes = Points(root, "rocket_slots"), Ropes = Points(root, "ropes"), Bay = root.TryGetProperty("bay"u8, out var bay) ? V(bay.GetProperty("at"u8)) : null,
            };
            if (root.TryGetProperty("crew"u8, out var crew)) model.Crew = [.. crew.EnumerateArray().Select(s => new AirSeat(V(s.GetProperty("at"u8)), V(s.GetProperty("face"u8)), s.TryGetProperty("kneels"u8, out var kneels) && kneels.GetBoolean()))];
            if (root.TryGetProperty("cable"u8, out var cable)) { model.Cable = mesh(cable.GetProperty("piece"u8).GetString()!); model.CableAt = V(cable.GetProperty("at"u8)); model.CableLong = MathF.Max(0.1f, F(cable, "long", 8)); }
            model.Crates = Points(root, "crates"); if (root.TryGetProperty("lamp_at"u8, out var lamp)) model.LampAt = V(lamp.GetProperty("at"u8)); model.Stows = root.TryGetProperty("door_guns"u8, out var guns) && guns.TryGetProperty("stow"u8, out _);
            if (root.TryGetProperty("rope"u8, out var rope)) { model.Rope = mesh(rope.GetProperty("piece"u8).GetString()!); model.RopeEnd = mesh(rope.GetProperty("end"u8).GetString()!); model.RopeLong = F(rope, "long", 8); }
            return model;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException) { throw new AssetException(path, e.Message, e); }
    }

    /// <summary>Where a piece stands in one of the two poses of "door_guns"; a piece it doesn't name, or a file without them: at rest.</summary>
    private static float Posed(JsonElement root, string one, string other, string key, float rest) => root.TryGetProperty("door_guns"u8, out var g) && (g.TryGetProperty(one, out var p) || g.TryGetProperty(other, out p)) && p.TryGetProperty(key, out var v) ? v.GetSingle() : rest;

    /// <summary>What drives a piece, by the name the sidecar gives it. Any other name stands at rest.</summary>
    private static AirMove MoveOf(string name, bool slide) => name switch
    {
        _ when name.StartsWith("arm", StringComparison.Ordinal) => AirMove.Arm, _ when name.StartsWith("fan", StringComparison.Ordinal) => AirMove.Fan, _ when name.StartsWith("flap", StringComparison.Ordinal) => AirMove.Flap,
        _ when name.StartsWith("brake", StringComparison.Ordinal) => AirMove.Brake, "door_l" or "door_r" => slide ? AirMove.SideDoor : AirMove.Bay, "clinker" => AirMove.Clinker, _ when name.StartsWith("leg", StringComparison.Ordinal) => AirMove.Leg,
        "ramp" => AirMove.Ramp, "turret" => AirMove.Turret, "gun" => AirMove.Gun, "lamp_turn" => AirMove.LampTurn, "lamp" => AirMove.Lamp, "hook" => AirMove.Hook, "winch" => AirMove.Winch,
        _ when name.StartsWith("door_arm_", StringComparison.Ordinal) => AirMove.DoorArm, _ when name.StartsWith("door_turn_", StringComparison.Ordinal) => AirMove.DoorTurn, _ when name.StartsWith("door_gun_", StringComparison.Ordinal) => AirMove.DoorGun, _ => AirMove.Rest,
    };

    private static string? Text(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static float F(JsonElement e, string key, float or) => e.TryGetProperty(key, out var v) ? v.GetSingle() : or;
    internal static Vector3 V(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    private static Vector3[] Points(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? [.. v.EnumerateArray().Select(V)] : [];
}
