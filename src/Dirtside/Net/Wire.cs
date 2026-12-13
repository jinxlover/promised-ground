using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dirtside.Net;

// v0.3 contract (online play). Wave 0, frozen: docs/ONLINE.md is the full description and wins where this file is short. The server (server/src) follows the same words and numbers.
// A change to any message, frame kind, field or limit here raises Wire.Protocol and is made in docs/ONLINE.md first.

/// <summary>The protocol's numbers and the checks every end shares.</summary>
public static class Wire
{
    /// <summary>The network protocol number. Raised whenever a message, frame or limit changes; games of another number never meet (refused "proto").</summary>
    public const int Protocol = 9; // v0.3.10 (contract): aircraft, airstrips, hangars, requests, the Rocket bug (docs/ONLINE.md section 16). v0.3.9 was 8: v0.3.9 (contract two): minds, medics, motions, signs (docs/ONLINE.md section 15). v0.3.6 was 7: v0.3.6 (contract, fixes only): GroupInfo.Idle (docs/ONLINE.md section 14). v0.3.5 (contract): OrderKind FireAt/Recrew/TakeAlive, CallKind.Plug, RoundKind.Plug, WreckKind.Carcass, Purpose.Cradle, view fields (BuildingNow Alight/Burnt/Study, PlaceView.Charred, PieceView.Plated, GroupInfo FireX/FireZ), CallData.CanCall (docs/ONLINE.md section 13). v0.3.4 was 5 // v0.3.4 (contract): Good.Stone (Cost and every per-good list), Purpose values, view fields (PlaceView.Open, BuildingInfo Eye/Page/Slot/SkyReach/Fire/FireLeast/Arc/OnWall/Digs/Fixed, MakeInfo.Where, BuildGuess Place/Key/Share/Snapped/SnapX/SnapZ/SnapYaw, BuildingNow.Housing, PlaceNow Gardens/GardensMost/Warrens/WarrenRoom/Feeler/Cistern, BugNow.TakeBack, SteerNow.Fuze and Mode 3), RoundKind.Sky, WreckKind Thatch/Ruin, Labour Dir 4, bug Rally, panels Mounts and SkyRings (docs/ONLINE.md). v0.3.3 was 4 // v0.3.3 (contract): new orders (Lych, Pit, Grow), view fields (GroupInfo.Flight, QueueNow.Nest, NestNow.Lychs/LychsBelow, BugNow growth, MakeInfo.Age, HeadNow.LychCost/Ages), panel Cracks, Fill's turf flag (docs/ONLINE.md). v0.3.2 was 3

    // ---- Routes and headers (docs/ONLINE.md "Routes")
    public const string LobbyPath = "/lobby", CountPath = "/count", MatchPath = "/match/", BanPath = "/admin/ban";
    public const string BuildHeader = "X-PG-Build", ProtoHeader = "X-PG-Proto", TokenHeader = "X-PG-Token";

    // ---- Limits a received message is checked against before anything is used (docs/ONLINE.md "Limits"). Protocol, not tuning: the same on every end of one protocol number.
    /// <summary>Bodies in one frame (a war has fewer than 65,000).</summary>
    public const int MostBodies = 65536;
    /// <summary>Places (buildings) in one frame: IWar.MostBuildings and a little room.</summary>
    public const int MostPlaces = Sim.IWar.MostBuildings + 64;
    /// <summary>Happenings in one frame (two ticks).</summary>
    public const int MostHappenings = 2 * Sim.SideShown.MostHappenings;
    /// <summary>Ground changes in one frame.</summary>
    public const int MostGroundOps = 8192;
    /// <summary>Ground pages in one Pages message, and page hashes in one Ready.</summary>
    public const int MostPagesPerMessage = 64, MostReadyPages = 50000;
    /// <summary>Items in one list of a frame's panel lists, or of an ask or its answer.</summary>
    public const int MostListItems = 4096;
    /// <summary>Bytes of one string in a frame (a name, a word, a chat line).</summary>
    public const int MostString = 512;
    /// <summary>Bytes a decompressed message may grow to; more is a broken message.</summary>
    public const int MostUnpacked = 32 << 20;
    /// <summary>The build string in hello and Hello.</summary>
    public const int MostBuild = 128;

    // ---- Words that travel as text (docs/ONLINE.md "Words")
    public const string Humans = "humans", Bugs = "bugs", Either = "either";
    public const string Host = "host", Guest = "guest";

    /// <summary>"humans", "bugs" for a side; "" for any other.</summary>
    public static string Word(Sim.Side side) => side switch { Sim.Side.Humans => Humans, Sim.Side.Bugs => Bugs, _ => "" };
    /// <summary>The side a word names; Side.Nobody for any other word ("either" too).</summary>
    public static Sim.Side SideOf(string? word) => word switch { Humans => Sim.Side.Humans, Bugs => Sim.Side.Bugs, _ => Sim.Side.Nobody };
    /// <summary>The other side of a war of two.</summary>
    public static Sim.Side Other(Sim.Side side) => side == Sim.Side.Humans ? Sim.Side.Bugs : side == Sim.Side.Bugs ? Sim.Side.Humans : Sim.Side.Nobody;

    /// <summary>A letter a name may have: A-Z, a-z, 0-9, space, '-', '_'.</summary>
    public static bool NameChar(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or ' ' or '-' or '_';
    /// <summary>The name as it goes online (trimmed, inner runs of spaces made one), or null when it breaks the rules (a letter not allowed, shorter than least, longer than most).</summary>
    public static string? CleanName(string? name, int least, int most)
    {
        if (name is null) return null; var t = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)); if (t.Length < least || t.Length > most) return null;
        foreach (var c in t) if (!NameChar(c)) return null; return t;
    }
    /// <summary>A letter chat keeps: printable ASCII and printable Latin-1 (the game's font has them). Everything else (control letters, emoji, other scripts) is removed.</summary>
    public static bool ChatChar(char c) => c is >= ' ' and <= '~' or >= '¡' and <= 'ÿ';
    /// <summary>A chat line as it goes online: letters chat doesn't keep removed, trimmed, cut to most; "" when nothing is left.</summary>
    public static string CleanChat(string? text, int most)
    {
        if (string.IsNullOrEmpty(text)) return ""; var b = new StringBuilder(Math.Min(text.Length, most)); foreach (var c in text) { if (b.Length == most) break; if (ChatChar(c)) b.Append(c); } return b.ToString().Trim();
    }

    /// <summary>The hash of the war's data as shipped (data/battle, data/paint, data/bug_names.json): lowercase hex SHA-256 of every file in order of its path ('/' between
    /// folders, ordinal), each as its path's UTF-8, a 0 byte, its length (8 bytes, little-endian) and its bytes. "" when there is no data folder. Worked out once.</summary>
    public static string DataHash() => _dataHash.Value;
    private static readonly Lazy<string> _dataHash = new(() => OnlineData.DataFolder() is { } d ? DataHashOf(d) : "");
    public static string DataHashOf(string dataFolder)
    {
        var files = new List<string>(); foreach (var sub in new[] { "battle", "paint" }) { var p = Path.Combine(dataFolder, sub); if (Directory.Exists(p)) files.AddRange(Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories)); }
        var names = Path.Combine(dataFolder, "bug_names.json"); if (File.Exists(names)) files.Add(names);
        var keyed = files.Select(f => (Key: Path.GetRelativePath(dataFolder, f).Replace('\\', '/'), File: f)).OrderBy(f => f.Key, StringComparer.Ordinal);
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); Span<byte> len = stackalloc byte[8];
        foreach (var (key, file) in keyed) { var bytes = File.ReadAllBytes(file); h.AppendData(Encoding.UTF8.GetBytes(key)); h.AppendData([0]); BitConverter.TryWriteBytes(len, (long)bytes.Length); if (!BitConverter.IsLittleEndian) len.Reverse(); h.AppendData(len); h.AppendData(bytes); }
        return Convert.ToHexStringLower(h.GetHashAndReset());
    }

    /// <summary>How lobby messages are written and read: camelCase names, nulls left out.</summary>
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, PropertyNameCaseInsensitive = false };
}

// ---- The lobby: JSON text messages (docs/ONLINE.md "Lobby messages")

/// <summary>Lobby message types ("t").</summary>
public static class LobbyT
{
    // From the game
    public const string Hello = "hello", Name = "name", Chat = "chat", Queue = "queue", Unqueue = "unqueue", Challenge = "challenge", Cancel = "cancel", Accept = "accept", Decline = "decline", Unmatch = "unmatch";
    // From the lobby (Chat as above)
    public const string Welcome = "welcome", Counts = "counts", Joined = "joined", Changed = "changed", Left = "left", Challenged = "challenged", Sent = "sent", Declined = "declined",
        Cancelled = "cancelled", Expired = "expired", Matched = "matched", Unmatched = "unmatched", Error = "error", Refused = "refused";
}

/// <summary>Where a player is: "lobby", "queue", "matched" (counting down to a war), "war".</summary>
public static class LobbyState { public const string Lobby = "lobby", Queue = "queue", Matched = "matched", War = "war"; }

/// <summary>Why words (docs/ONLINE.md section 4). Error (the connection stays): busy, gone, one, fast, name, badname, resume, queued, self, notyou, files.
/// Refused (then closed): update, proto, banned, fast, name, badname, full, hello, replaced.</summary>
public static class LobbyWhy
{
    public const string Busy = "busy", Gone = "gone", One = "one", Fast = "fast", Name = "name", BadName = "badname", Resume = "resume", Queued = "queued", Self = "self", NotYou = "notyou";
    public const string Update = "update", Proto = "proto", Banned = "banned", Files = "files", Full = "full", Hello = "hello", Replaced = "replaced";
}

/// <summary>A player as the lobby shows them. Id: the lobby's handle for them this connection (never their private id); Side: "humans", "bugs", "either" or "" (none chosen);
/// State: a <see cref="LobbyState"/> word.</summary>
public sealed record LobbyPlayer(string Id, string Name, string Side, string State);

/// <summary>Online: sockets in this build's lobby. Humans, Bugs, Either: waiting in the queue as each. Wars: wars on now (begun and not ended).</summary>
public sealed record LobbyCounts(int Online, int Humans, int Bugs, int Either, int Wars);

/// <summary>One lobby message, every type in one shape: T says which, and only that type's fields are set (docs/ONLINE.md lists them). Written and read with <see cref="Wire.Json"/>.</summary>
public sealed class LobbyMsg
{
    public string T { get; set; } = "";
    // hello
    public int? Proto { get; set; }
    public string? Build { get; set; }
    public string? Data { get; set; }
    /// <summary>hello: the player's private id (32 hex letters, made on first launch); never sent to other players.</summary>
    public string? Id { get; set; }
    public string? Name { get; set; }
    // chat
    public string? Text { get; set; }
    /// <summary>chat, challenged, accept, decline: a player's lobby handle (LobbyPlayer.Id).</summary>
    public string? From { get; set; }
    // queue, challenge, challenged, matched
    public string? Side { get; set; }
    public string? To { get; set; }
    /// <summary>The planet's name as typed (any text; the seed is NewWar.NumberOf of it). The queue's wars: a random number as text.</summary>
    public string? Planet { get; set; }
    /// <summary>A planet size's name in data/battle/planet.json "sizes": "small", "standard", "vast".</summary>
    public string? Size { get; set; }
    /// <summary>A Resume challenge: the match id of the saved war.</summary>
    public string? Resume { get; set; }
    // lobby to game
    public LobbyPlayer? You { get; set; }
    public LobbyPlayer[]? Players { get; set; }
    public LobbyPlayer? Player { get; set; }
    public LobbyCounts? Counts { get; set; }
    public string? Match { get; set; }
    public string? Token { get; set; }
    /// <summary>matched: "host" or "guest".</summary>
    public string? Role { get; set; }
    public LobbyPlayer? Opponent { get; set; }
    /// <summary>challenged, sent: seconds until it expires; matched: the countdown's seconds.</summary>
    public float? Seconds { get; set; }
    public string? Why { get; set; }
    /// <summary>refused "update": the newest build the server takes, as a player reads it ("v0.3").</summary>
    public string? Need { get; set; }
    /// <summary>declined, cancelled, unmatched: who did it (a handle).</summary>
    public string? By { get; set; }

    public string ToJson() => JsonSerializer.Serialize(this, Wire.Json);
    /// <summary>Null when the text is not a lobby message.</summary>
    public static LobbyMsg? FromJson(ReadOnlySpan<byte> utf8) { try { return JsonSerializer.Deserialize<LobbyMsg>(utf8, Wire.Json); } catch (JsonException) { return null; } }
}

// ---- The match: binary frames (docs/ONLINE.md "Match frames")

/// <summary>A match frame's first byte. Numbers never change within one protocol.</summary>
public enum FrameKind : byte
{
    /// <summary>Game to game, first after every connect: proto, build, data, role, name, lastTick.</summary>
    Hello = 1,
    /// <summary>Guest to host: its ground's height hash and page hashes; it is ready for the first frame.</summary>
    Ready = 2,
    /// <summary>Host to guest: ground pages' heights (start, rejoin, resume, a checksum that differed).</summary>
    Pages = 3,
    /// <summary>Host to guest: two ticks of the guest's own view (full, or a difference from an acknowledged frame).</summary>
    Frame = 4,
    /// <summary>Guest to host: the newest frame it holds and where its camera is.</summary>
    Ack = 5,
    /// <summary>Guest to host: one order, numbered.</summary>
    Order = 6,
    /// <summary>Guest to host: the hands on its driven body.</summary>
    Steer = 7,
    /// <summary>Guest to host: a question asked while aiming, with the asker's side.</summary>
    Ask = 8,
    /// <summary>Host to guest: its answer.</summary>
    AskReply = 9,
    /// <summary>Host to guest: what came of an order (refusal words, squads made and joined).</summary>
    Answer = 10,
    /// <summary>Guest to host: wants a pause, or to go on.</summary>
    PauseWish = 11,
    /// <summary>Host to guest: how the pause stands.</summary>
    Pause = 12,
    /// <summary>Either way: a chat line.</summary>
    Chat = 13,
    /// <summary>Either way (the server reads it): this player leaves the war and loses.</summary>
    Leave = 14,
    /// <summary>Server to game: the other seat's connection is gone (final: for good).</summary>
    Gone = 15,
    /// <summary>Server to game: the other seat is back.</summary>
    Back = 16,
    /// <summary>Host to guest (the server reads it): the war is over.</summary>
    End = 17,
    /// <summary>Host to guest: this war goes on from the host's automatic save at a tick; catch up as on a rejoin.</summary>
    Resume = 18,
    /// <summary>Game to server (passed on): wants Again (1) or takes it back (0).</summary>
    Again = 19,
    /// <summary>Server to game: both wanted Again; the next war's start, as the lobby's matched (JSON body).</summary>
    Matched = 20,
}

/// <summary>A frame's second byte.</summary>
[Flags]
public enum FrameFlags : byte { None = 0, Brotli = 1 }

/// <summary>Which seat: 0 the host, 1 the guest.</summary>
public enum SeatRole : byte { Host = 0, Guest = 1 }

/// <summary>Why a war ended (End.Why).</summary>
public enum EndWhy : byte { Won = 0, Left = 1, NotBack = 2, Closed = 3 }

/// <summary>The questions asked while aiming (plan 2.4), each answered by the host through the asker's side (BattleSim's side overloads, War/BattleSim.War.Online.cs).</summary>
public enum AskKind : byte { CanBuild = 0, Guess = 1, Stakes = 2, Posts = 3, CanEnter = 4, LineUp = 5, CanEntrench = 6, Deconstruct = 7, CrateStands = 8, DepotFor = 9, WhyShort = 10, JoinRefused = 11, InNestRange = 12, InInfluence = 13, EdgeDepth = 14 }

// The small frames, as read. FrameWriter and FrameReader (mp-netwar) write and read them exactly as docs/ONLINE.md lays them out.
public readonly record struct HelloFrame(int Proto, string Build, string Data, SeatRole Role, string Name, long LastTick);
public readonly record struct AckFrame(long Tick, float CameraX, float CameraZ, float CameraWide);
public readonly record struct OrderFrame(uint Seq, Sim.Order Order);
public readonly record struct SteerFrame(uint Seq, Sim.Steer Steer);
public readonly record struct AnswerFrame(uint Seq, bool Passed, string BugWhy, string FetchWhy, string DetachWhy, int[] Made, int[] Joined, string? JoinRefused);
public readonly record struct PauseWishFrame(bool Pause);
public readonly record struct PauseFrame(bool Paused, Sim.Side By, float SecondsLeft, byte HumansLeft, byte BugsLeft);
public readonly record struct ChatFrame(string Text);
public readonly record struct GoneFrame(SeatRole Seat, bool Final);
public readonly record struct BackFrame(SeatRole Seat);
public readonly record struct EndFrame(Sim.Side Winner, EndWhy Why, long Tick);
public readonly record struct ResumeFrame(long Tick);
public readonly record struct AgainFrame(bool Wants);
