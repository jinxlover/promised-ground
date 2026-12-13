using System.Reflection;
using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Net;

/// <summary>
/// v0.3: every number of online play (data/online.json; docs/ONLINE.md). Read once: the file beside the assets (walking up from them, as audio.json), else the copy built into the
/// program (a zip that lost the file still plays online). A broken file keeps the built-in numbers. Nothing here is a rule of the war.
/// </summary>
public sealed class OnlineData
{
    /// <summary>The Worker's address (https://...workers.dev). The game makes wss:// of it for its connections.</summary>
    public string Server { get; init; } = "https://promised-ground-online.promised-ground.workers.dev";
    public MenuData Menu { get; init; } = new();
    public NamesData Names { get; init; } = new();
    public ChatData Chat { get; init; } = new();
    public LobbyData Lobby { get; init; } = new();
    public MatchData Match { get; init; } = new();
    public PauseData Pause { get; init; } = new();
    public WarData War { get; init; } = new();

    public sealed class MenuData { public float CountPollSeconds { get; init; } = 60; public float TimeoutSeconds { get; init; } = 8; }
    public sealed class NamesData { public int Least { get; init; } = 3; public int Most { get; init; } = 16; }
    public sealed class ChatData
    {
        public int Most { get; init; } = 200; public int Lines { get; init; } = 5; public float PerSeconds { get; init; } = 10; public int Strikes { get; init; } = 2; public int KeptLines { get; init; } = 100;
        public int WarLines { get; init; } = 6; public float WarFadeSeconds { get; init; } = 10; public int HiddenMost { get; init; } = 500;
    }
    public sealed class LobbyData
    {
        public float ChallengeSeconds { get; init; } = 30; public float CountdownSeconds { get; init; } = 5; public int ConnectsPerMinute { get; init; } = 10; public float HelloSeconds { get; init; } = 10;
        public int MessageMostBytes { get; init; } = 4096; public int MessagesPerTenSeconds { get; init; } = 40; public float[] ReconnectSeconds { get; init; } = [1, 2, 5, 10, 20];
        public float KeepAliveSeconds { get; init; } = 15; public float KeepAliveTimeoutSeconds { get; init; } = 20;
    }
    public sealed class MatchData
    {
        public float ReadySeconds { get; init; } = 120; public float RejoinSeconds { get; init; } = 300; public float TokenHours { get; init; } = 12;
        public int FramesPerSecond { get; init; } = 10; public int TicksPerFrame { get; init; } = 2; public float BufferMs { get; init; } = 125; public float BufferMostMs { get; init; } = 400; public int SendQueueFrames { get; init; } = 20;
        public int PieceBytes { get; init; } = 262144; public int FrameMostBytes { get; init; } = 1048576; public int FramesPerSecondMost { get; init; } = 240; public int PagesPerSecond { get; init; } = 8; public float ChecksumSeconds { get; init; } = 5;
        public float PanelsPerSecond { get; init; } = 3; public float FarMetres { get; init; } = 600; public int FarEvery { get; init; } = 5;
        public int OrdersPerSecond { get; init; } = 20; public int AsksPerSecond { get; init; } = 30; public int StripsPerSecond { get; init; } = 4; /* v0310-strip */ public float AskCacheMs { get; init; } = 250;
        public float[] ReconnectSeconds { get; init; } = [1, 2, 3, 5, 10]; public float KeepAliveSeconds { get; init; } = 15; public float KeepAliveTimeoutSeconds { get; init; } = 20;
        // mp-netwar
        public float AckSeconds { get; init; } = 0.2f; public int SteerPerSecond { get; init; } = 10; public int PagesPerMessage { get; init; } = 16; public int CheckPages { get; init; } = 512;
    }
    public sealed class PauseData { public int PerPlayer { get; init; } = 3; public float Seconds { get; init; } = 60; }
    public sealed class WarData
    {
        public float StartLineSeconds { get; init; } = 8; public float LeaveLineSeconds { get; init; } = 6; public float SaveSeconds { get; init; } = 120;
        public float AwayMs { get; init; } = 150; public int CatchUpTicks { get; init; } = 40; public float BehindSeconds { get; init; } = 2; // mp-warwin: the online war's own clock (PlayApp.Online.cs)
    }

    /// <summary>The one copy, read at first use.</summary>
    public static OnlineData Now => Loaded.Value;
    private static readonly Lazy<OnlineData> Loaded = new(LoadUsual);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>The game's data folder (the one holding online.json, battle, paint), walking up from the assets; null when there is none (only the built-in copy then).</summary>
    public static string? DataFolder()
    {
        try { for (var d = new DirectoryInfo(AssetFolder.Find()); d is not null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "data", "online.json")) || Directory.Exists(Path.Combine(d.FullName, "data", "battle"))) return Path.Combine(d.FullName, "data"); }
        catch (Exception e) when (e is DirectoryNotFoundException or IOException or UnauthorizedAccessException or AssetException) { }
        return null;
    }

    /// <summary>data/online.json beside the assets, else the copy built into the program, else the numbers written here.</summary>
    public static OnlineData LoadUsual()
    {
        try { if (DataFolder() is { } data && Path.Combine(data, "online.json") is var path && File.Exists(path)) return Read(File.ReadAllText(path)) ?? BuiltIn(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return BuiltIn();
    }

    private static OnlineData BuiltIn()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("online.json"); if (s is null) return new OnlineData();
        using var r = new StreamReader(s); return Read(r.ReadToEnd()) ?? new OnlineData();
    }

    /// <summary>From the text of an online.json; null when it can't be read.</summary>
    public static OnlineData? Read(string text) { try { return JsonSerializer.Deserialize<OnlineData>(text, Json); } catch (JsonException) { return null; } }

    /// <summary>The address for a path on the server as a WebSocket address: https becomes wss, http ws.</summary>
    public Uri Socket(string path) { var u = Plain(path); return new UriBuilder(u) { Scheme = u.Scheme == "http" ? "ws" : "wss", Port = u.IsDefaultPort ? -1 : u.Port }.Uri; }
    /// <summary>The address for a plain request (GET /count).</summary>
    public Uri Plain(string path) => new(new Uri(Server.TrimEnd('/') + "/"), path.TrimStart('/'));
}
