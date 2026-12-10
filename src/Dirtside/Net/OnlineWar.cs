using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

// v0.3 contract (online war; E:/Dirtside-data/mp-prep/contract.md). Wave 0, frozen: how an online war is started (OnlineStart, made by the lobby page) and what the war's window asks
// of it (IMatchLink, answered by NetHost on the host and RemoteWar on the guest, both mp-netwar's).

/// <summary>This PC's part in an online war: the host runs the war (the Humans player, plan question 8); the guest sees its own side's view and sends orders.</summary>
public enum OnlineRole : byte { Host, Guest }

/// <summary>
/// How an online war begins (plan 2.3, 2.7): made by the lobby page from <c>matched</c> (or the match server's Matched after Again) and given to PlayApp.BeginOnline.
/// Side: this PC's side. Opponent: their name as shown. Pipe: the open match connection (a WsPipe; a LoopPipe in the one crash check). Match: the match id.
/// Planet: the planet's name as agreed (the seed is NewWar.NumberOf of it). Size: a planet.json size name. Resume: the host goes on from its automatic save of this match.
/// </summary>
public sealed record OnlineStart(OnlineRole Role, Side Side, string Opponent, IPipe Pipe)
{
    public string Match { get; init; } = "";
    public string Planet { get; init; } = "";
    public string Size { get; init; } = "standard";
    public bool Resume { get; init; }
    /// <summary>The opponent's lobby handle, for Again and the Resume list ("" unknown).</summary>
    public string OpponentId { get; init; } = "";
    /// <summary>This PC's player's name (for Hello and chat).</summary>
    public string Me { get; init; } = "";

    /// <summary>The start a <c>matched</c> message (the lobby's, or the match server's Matched after Again) describes, with a new WsPipe to its match opened at once (headers
    /// X-PG-Build, X-PG-Proto, X-PG-Token; match.reconnectSeconds; keep-alive as online.json). Null when the message is not a whole matched (it is then ignored).</summary>
    public static OnlineStart? From(LobbyMsg m, string me)
    {
        if (m.T != LobbyT.Matched || m.Match is not { Length: > 0 } match || m.Token is not { Length: > 0 } token || Wire.SideOf(m.Side) is var side && side == Side.Nobody || m.Role is not (Wire.Host or Wire.Guest)) return null;
        var o = OnlineData.Now; var pipe = new WsPipe(o.Socket(Wire.MatchPath + Uri.EscapeDataString(match)), [(Wire.BuildHeader, GameVersion.Build), (Wire.ProtoHeader, Wire.Protocol.ToString(System.Globalization.CultureInfo.InvariantCulture)), (Wire.TokenHeader, token)],
            o.Match.ReconnectSeconds, o.Match.KeepAliveSeconds, o.Match.KeepAliveTimeoutSeconds);
        return new OnlineStart(m.Role == Wire.Host ? OnlineRole.Host : OnlineRole.Guest, side, m.Opponent?.Name ?? "", pipe) { Match = match, Planet = m.Planet ?? "", Size = m.Size ?? "standard", Resume = m.Resume is { Length: > 0 }, OpponentId = m.Opponent?.Id ?? "", Me = me };
    }

    /// <summary>The planet's number: the same on both PCs.</summary>
    public ulong Seed => NewWar.NumberOf(Planet);

    /// <summary>The war both PCs agree on, built fresh from the game's own numbers (never the window's setup: it may carry the player's F1 changes). Player: this PC's side;
    /// Far: the other's. The size as planet.json has it, the distance as the size has it, the ordinary squads, bugs, stock and starter kit.</summary>
    public WarSetup War()
    {
        var sizes = BattleData.Load().Planet.Sizes; var size = sizes.FirstOrDefault(s => s.Name == Size) ?? sizes.FirstOrDefault(s => s.Name == "standard") ?? sizes[0];
        return new WarSetup(size.Across / 2, 0) { Player = Side, Far = Wire.Other(Side) };
    }

    /// <summary>The window's setup for this war: Data null (the game's own numbers), the war above, and this start.</summary>
    public PlaySetup Setup() => new(Seed, 0, 0, null) { War = War(), Online = this };

    /// <summary>Where the host keeps its one automatic save of this war, for Resume (never in the Load list).</summary>
    public string SaveFile => Path.Combine(SettingsState.Usual, "online", (Match.Length > 0 ? Match : "war") + ".war");
    /// <summary>The note both PCs keep of a war that may be resumed (JSON: match, opponent, opponentId, side, role, planet, size): written by the lobby page when the war begins,
    /// deleted with SaveFile by the war's window when it ends (End). The lobby page lists the notes for Resume challenges.</summary>
    public string NoteFile => Path.Combine(SettingsState.Usual, "online", (Match.Length > 0 ? Match : "war") + ".json");
}

/// <summary>Where an online war stands, for the window's lines. Waiting: for the other game to be ready (start, rejoin). CatchingUp: the guest takes in ground and its first
/// frame. Playing. Paused (Pause tells by whom and how long). TheyAreGone: the other's connection is gone and the rejoin time runs (GoneLeft). LinkLost: our own connection
/// is down and reconnecting. Over: the war has ended (Winner, EndWhy). Closed: the other game has closed for good (the guest's view when the host's game is gone).</summary>
public enum MatchState : byte { Waiting, CatchingUp, Playing, Paused, TheyAreGone, LinkLost, Over, Closed }

/// <summary>One chat line in the war. Mine: this PC's player said it. At: seconds on the window's clock when it came (for fading).</summary>
public readonly record struct ChatLine(string Name, string Text, bool Mine, double At);

/// <summary>
/// What the online war's window (mp-warwin: OnlineWarPart, HudStrip, the end panel, the menu) asks of the war's link, on the window thread, once a frame or on a click.
/// NetHost (host) and RemoteWar (guest) answer it. Nothing here blocks.
/// </summary>
public interface IMatchLink
{
    OnlineStart Start { get; }
    MatchState State { get; }
    /// <summary>The pause: who paused (Side.Nobody: not paused), seconds left, pauses left for this PC's player and for the other.</summary>
    Side PausedBy { get; }
    float PauseLeft { get; }
    int MyPausesLeft { get; }
    int TheirPausesLeft { get; }
    /// <summary>This PC's player asks to pause (true) or go on (false). False: not now (no pauses left, already so, or the war is over).</summary>
    bool WishPause(bool pause);
    /// <summary>Seconds of the rejoin time left while the other is gone (TheyAreGone), else 0.</summary>
    float GoneLeft { get; }
    /// <summary>The chat lines of this war, oldest first, as many as fit; returns how many. Version grows when a line comes.</summary>
    int CopyChat(Span<ChatLine> into);
    int ChatVersion { get; }
    /// <summary>Sends a line (Wire.CleanChat first). False: nothing to send, or too fast.</summary>
    bool Say(string text);
    /// <summary>Over: who won, and why.</summary>
    Side Winner { get; }
    EndWhy EndWhy { get; }
    /// <summary>This PC's player leaves the war: it counts as a loss (the window asks first). The link closes; the window goes back to the lobby.</summary>
    void Leave();
    /// <summary>Again after the end: this PC wants it (true) or takes it back. TheyWantAgain: the other pressed it. Next: once both did, the next war's start (same planet, sides
    /// swapped); the window begins it.</summary>
    void WantAgain(bool wants);
    bool IWantAgain { get; }
    bool TheyWantAgain { get; }
    OnlineStart? Next { get; }
    /// <summary>Bytes a second sent and received lately, for the problem report.</summary>
    (float Up, float Down) Rate { get; }
}
