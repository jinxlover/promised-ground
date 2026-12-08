using System.Text.Json;

namespace Dirtside.Sim.Battle;

/// <summary>v0.1.2 (warrenart, plan B17 1.7 and 2.1): a building's rooms as its model was built: assets/places/rooms/&lt;file&gt;.rooms.json, written by the
/// same Blender run that writes the model (tools/blender/rooms.py, the format is described there), built into the rules (Dirtside.Sim.csproj embeds them as
/// rooms.&lt;file&gt;.rooms.json). Space: metres in the model's own frame (X right, Y up, Z out of its front; the rules turn it by the building's yaw);
/// yaw in radians. Read once per file and kept: the rules (rooms W4, Rooms.cs) build their plans on it; nothing here is stepped.</summary>
public sealed record RoomFile(string Kind, float[] Floors, RoomFile.Room[] Rooms, RoomFile.Door[] Doors, RoomFile.Stair[] Stairs, RoomFile.Window[] Windows, RoomFile.Egg[] Eggs, RoomFile.Flag[] Flags, RoomFile.HeartAt? Heart)
{
    /// <summary>At most this many rooms in one building (one bit each, B17 1.3).</summary>
    public const int MostRooms = 32;

    /// <summary>A room: its kind (hall, rest, nursery, larder, store, guard, heart; ours: floor, gallery, hall, room), its floor (index into Floors), its middle, its outline (x, z) and its slots.</summary>
    public sealed record Room(string Name, string Kind, int Floor, float[] At, float[][] Outline, Slot[] Slots);
    /// <summary>A place one body stands in a room: corner, door (covering a doorway), window (at a window), egg (by the eggs). Yaw: the way it faces.</summary>
    public sealed record Slot(string Name, float[] At, float Yaw, string Kind);
    /// <summary>A doorway from room A to room B (-1: the outside). Throat: a bug throat, round, only as big as the largest who lives there.</summary>
    public sealed record Door(string Name, int A, int B, float[] At, float Width, float Height, bool Throat);
    /// <summary>A ramp or stair from room A up to room B: three points along it.</summary>
    public sealed record Stair(string Name, int A, int B, float[][] Path);
    /// <summary>A window of a room: its middle, the way out (x, z), the sill above the room's floor, the half-angle a man there fires through (degrees); Slot: where he stands.</summary>
    public sealed record Window(string Name, int Room, int Slot, float[] At, float[] Out, float Sill, float Arc);
    /// <summary>Eggs or young in a room (Bit: its bit in BuildingNow.EggsGone; Piece: the model drawn there, whole, and Piece + "_broken" once destroyed).</summary>
    public sealed record Egg(string Name, int Room, int Bit, float[] At, float Yaw, string Piece);
    /// <summary>Where our flag hangs once it is secured: from the top (Hang "top") or down the wall from a window ("window"); Out: the way the rod points.</summary>
    public sealed record Flag(string Name, float[] At, float[] Out, string Hang);
    /// <summary>The Hive's heart: its room, where it lies, how big; Pieces: its models whole, hurt, torn, dead.</summary>
    public sealed record HeartAt(string Name, int Room, float[] At, float Radius, float Height, string[] Pieces);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    [Save.Made("read from the files built into the rules")] private static readonly Dictionary<string, RoomFile?> Read = [];

    /// <summary>Reads a rooms file's text.</summary>
    public static RoomFile Parse(string json) => JsonSerializer.Deserialize<RoomFile>(json, Options) ?? throw new InvalidDataException("an empty rooms file");

    /// <summary>The files built into the rules, by name (warren_low, warren_low_2_ruin, hive, block ...).</summary>
    public static IReadOnlyList<string> Names { get; } = typeof(RoomFile).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("rooms.") && n.EndsWith(".rooms.json")).Select(n => n[6..^11]).Order().ToArray();

    /// <summary>The rooms file of that name, or null when the building has none (not enterable this way). Read once.</summary>
    public static RoomFile? Of(string name)
    {
        lock (Read)
        {
            if (Read.TryGetValue(name, out var f)) return f;
            using var s = typeof(RoomFile).Assembly.GetManifestResourceStream($"rooms.{name}.rooms.json"); f = s is null ? null : Parse(new StreamReader(s).ReadToEnd()); Read[name] = f; return f;
        }
    }

    /// <summary>The file a building's model and rooms come from: a Warren is one of two of its size, by its number (the renderer draws the same one, PlacesPart).
    /// warren_low with an odd number is warren_low_2; warren_low_ruin with an odd number is warren_low_2_ruin. Every other kind is its own name.</summary>
    public static string FileOf(string kind, int number)
    {
        if (!kind.StartsWith("warren_", StringComparison.Ordinal) || (number & 1) == 0) return kind;
        return kind.EndsWith("_ruin", StringComparison.Ordinal) ? kind[..^5] + "_2_ruin" : kind + "_2";
    }

    /// <summary>What is wrong with it for the rules: empty when it can be used. At most 32 rooms, every room with a slot and an outline, every slot inside its room,
    /// every link to rooms that exist, a doorway to the outside, every room reachable from one, windows and eggs in rooms, egg bits unique and under 32.</summary>
    public List<string> Problems()
    {
        var bad = new List<string>(); var n = Rooms.Length;
        if (n is < 1 or > MostRooms) bad.Add($"{Kind}: {n} rooms (1 to {MostRooms})");
        foreach (var r in Rooms)
        {
            if (r.Slots.Length == 0) bad.Add($"{Kind}: {r.Name} has no slots");
            if (r.Floor < 0 || r.Floor >= Floors.Length) bad.Add($"{Kind}: {r.Name} is on floor {r.Floor}, the file has {Floors.Length}");
            if (r.Outline.Length < 3) bad.Add($"{Kind}: {r.Name} has no outline");
            else foreach (var s in r.Slots) if (!Inside(s.At[0], s.At[2], r.Outline, 0.35f)) bad.Add($"{Kind}: {s.Name} stands outside its room");
        }
        foreach (var d in Doors) if (d.A < 0 || d.A >= n || d.B < -1 || d.B >= n || d.A == d.B) bad.Add($"{Kind}: {d.Name} joins rooms that are not there");
        foreach (var s in Stairs) if (s.A < 0 || s.A >= n || s.B < 0 || s.B >= n || s.A == s.B || s.Path.Length != 3) bad.Add($"{Kind}: {s.Name} is broken");
        foreach (var w in Windows) if (w.Room < 0 || w.Room >= n || w.Slot < 0 || w.Slot >= Rooms[w.Room].Slots.Length) bad.Add($"{Kind}: {w.Name} is in no room");
        foreach (var e in Eggs) if (e.Room < 0 || e.Room >= n || e.Bit is < 0 or > 31) bad.Add($"{Kind}: {e.Name} is in no room or past bit 31");
        if (Eggs.Select(e => e.Bit).Distinct().Count() != Eggs.Length) bad.Add($"{Kind}: egg bits repeat");
        if (Heart is { } h && (h.Room < 0 || h.Room >= n)) bad.Add($"{Kind}: the heart is in no room");
        if (bad.Count > 0) return bad;
        if (!Doors.Any(d => d.B < 0)) bad.Add($"{Kind}: no doorway to the outside");
        var reached = Reached(); for (var i = 0; i < n; i++) if ((reached & (1u << i)) == 0) bad.Add($"{Kind}: {Rooms[i].Name} can't be reached from an outer doorway");
        return bad;
    }

    /// <summary>The rooms that can be reached from the outside, a bit each.</summary>
    public uint Reached()
    {
        uint seen = 0; foreach (var d in Doors) if (d.B < 0 && d.A is >= 0 and < MostRooms) seen |= 1u << d.A;
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var (a, b) in Links()) { if ((seen & (1u << a)) != 0 && (seen & (1u << b)) == 0) { seen |= 1u << b; grew = true; } if ((seen & (1u << b)) != 0 && (seen & (1u << a)) == 0) { seen |= 1u << a; grew = true; } }
        }
        return seen;
    }

    /// <summary>Room-to-room links: doorways between rooms and stairs.</summary>
    public IEnumerable<(int A, int B)> Links() => Doors.Where(d => d.B >= 0).Select(d => (d.A, d.B)).Concat(Stairs.Select(s => (s.A, s.B)));

    /// <summary>The next room on the shortest way (fewest links) from any room to any other: [from * 32 + to], 255 where there is none, the room itself when from = to.
    /// Made once per file (rooms W4 keeps it in its plan; B17 2.1).</summary>
    public byte[] NextHop()
    {
        var n = Rooms.Length; var next = new byte[MostRooms * MostRooms]; Array.Fill(next, (byte)255); var near = new List<int>[n]; for (var i = 0; i < n; i++) near[i] = [];
        foreach (var (a, b) in Links()) { near[a].Add(b); near[b].Add(a); }
        var queue = new Queue<int>(); var first = new int[n];
        for (var from = 0; from < n; from++)
        {
            Array.Fill(first, -1); first[from] = from; next[from * MostRooms + from] = (byte)from; queue.Clear();
            foreach (var b in near[from]) if (first[b] < 0) { first[b] = b; queue.Enqueue(b); }
            while (queue.Count > 0) { var r = queue.Dequeue(); next[from * MostRooms + r] = (byte)first[r]; foreach (var b in near[r]) if (first[b] < 0) { first[b] = first[r]; queue.Enqueue(b); } }
        }
        return next;
    }

    /// <summary>Point (x, z) inside the outline, or within margin of its edge.</summary>
    public static bool Inside(float x, float z, float[][] poly, float margin)
    {
        var hit = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            float x1 = poly[j][0], z1 = poly[j][1], x2 = poly[i][0], z2 = poly[i][1];
            if ((z1 > z) != (z2 > z) && x < x1 + (z - z1) * (x2 - x1) / (z2 - z1)) hit = !hit;
        }
        if (hit) return true;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            float x1 = poly[j][0], z1 = poly[j][1], dx = poly[i][0] - x1, dz = poly[i][1] - z1, l = MathF.Max(1e-9f, dx * dx + dz * dz), t = Math.Clamp(((x - x1) * dx + (z - z1) * dz) / l, 0, 1);
            if (MathF.Sqrt((x - x1 - t * dx) * (x - x1 - t * dx) + (z - z1 - t * dz) * (z - z1 - t * dz)) <= margin) return true;
        }
        return false;
    }
}
