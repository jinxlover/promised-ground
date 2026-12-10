using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Dirtside.Net;

/// <summary>A lobby chat line as shown: Words is "Name: text" (or a notice), made once when it comes. Kind: 0 another player, 1 this PC's player, 2 a notice from the lobby.</summary>
public sealed record LobbyLine(string Name, string Words, byte Kind);

/// <summary>A challenge on a card: From/To is the other player's lobby handle, Name their name, Side the challenger's side word, Planet and Size as agreed, Resume a saved war's match id
/// (or null), Until the clock's second it expires, Sent: the lobby took it (an outgoing one).</summary>
public sealed record LobbyChallenge(string Other, string Name, string Side, string Planet, string Size, string? Resume, double Until)
{
    public bool Sent { get; init; }
}

/// <summary>
/// v0.3 (mp-lobby): this PC's connection to its build's lobby (docs/ONLINE.md section 3), and what the lobby looks like from here. The pipe (a WsPipe to
/// OnlineData.Socket(Wire.LobbyPath) with the build and protocol headers, reconnecting at lobby.reconnectSeconds) runs on its own task, and so does this link's own loop: it says
/// hello first after every connection (whenever IPipe.Opened grows), so a window that draws nothing for a while (minimised) is never closed for a missing hello, and reads every
/// message into a queue. The window thread calls <see cref="Frame"/> once a frame to take them in, and reads the state below; nothing here blocks.
/// Everything a stranger sends is cleaned before it is kept: names to name letters, chat and planets to chat letters, lists capped.
/// </summary>
public sealed class LobbyLink : IDisposable
{
    /// <summary>Most players kept (the lobby holds at most 1,000 sockets); most incoming challenge cards.</summary>
    private const int MostPlayers = 2000, MostCards = 16, MostMessage = 1 << 20, MostPlanet = 64;
    public static double Clock => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private readonly IPipe _pipe; private readonly string _id; private volatile string _name; private readonly ConcurrentQueue<(LobbyMsg Msg, int On)> _in = new(); private readonly CancellationTokenSource _stop = new(); private readonly Task _loop;
    private int _helloed, _dropped; private int _welcomedOn = -1; private bool _disposed; private readonly Queue<double> _sends = new(), _says = new(); private readonly OnlineData _o = OnlineData.Now;

    /// <param name="pipe">The connection (a WsPipe; the crash check may give a LoopPipe).</param>
    /// <param name="id">This PC's private id (<see cref="OnlineId"/>).</param>
    /// <param name="name">The name to go online with (already cleaned by Wire.CleanName).</param>
    public LobbyLink(IPipe pipe, string id, string name)
    {
        _pipe = pipe; _id = id; _name = name; _loop = Task.Run(Loop);
    }

    /// <summary>A link to the real lobby, connecting at once.</summary>
    public static LobbyLink Open(string name)
    {
        var o = OnlineData.Now; var pipe = new WsPipe(o.Socket(Wire.LobbyPath), [(Wire.BuildHeader, GameVersion.Build), (Wire.ProtoHeader, Wire.Protocol.ToString(CultureInfo.InvariantCulture))], o.Lobby.ReconnectSeconds, o.Lobby.KeepAliveSeconds, o.Lobby.KeepAliveTimeoutSeconds);
        return new LobbyLink(pipe, OnlineId.Get(), name);
    }

    public IPipe Pipe => _pipe;

    // ---- What the lobby looks like (window thread)

    /// <summary>This player as the lobby has them (null until welcome). Their handle, name, queued side and state.</summary>
    public LobbyPlayer? Me { get; private set; }
    /// <summary>Everybody else in the lobby, by name.</summary>
    public List<LobbyPlayer> Players { get; } = [];
    public LobbyCounts Counts { get; private set; } = new(0, 0, 0, 0, 0);
    /// <summary>The chat, oldest first, at most chat.keptLines. Nothing is kept after the link closes.</summary>
    public List<LobbyLine> Chat { get; } = [];
    /// <summary>Challenges to this player, oldest first.</summary>
    public List<LobbyChallenge> Incoming { get; } = [];
    /// <summary>This player's one open challenge, or null.</summary>
    public LobbyChallenge? Outgoing { get; private set; }
    /// <summary>A match found and counting down (the lobby's matched), and the clock's second the war begins.</summary>
    public LobbyMsg? Matched { get; private set; }
    public double StartsAt { get; private set; }
    /// <summary>The clock's second this player joined the queue (meaningful while Me.State is "queue").</summary>
    public double QueuedSince { get; private set; }
    /// <summary>Words for the last thing that went wrong (an error from the lobby, or too fast here), or null; cleared by <see cref="Calm"/>.</summary>
    public string? Trouble { get; private set; }
    /// <summary>Words for why the lobby closed this link for good (a refusal), or null.</summary>
    public string? Refused { get; private set; }
    /// <summary>Grows whenever anything above changes (the page makes its words again only then).</summary>
    public int Version { get; private set; }
    /// <summary>Asked when a challenge comes: true declines it at once, unseen (a hidden player's; a Resume this PC can't host).</summary>
    public Func<LobbyChallenge, bool>? Refuse { get; set; }
    /// <summary>Names whose chat isn't shown (hidden players).</summary>
    public Func<string, bool>? Hidden { get; set; }

    /// <summary>Welcomed on the connection now open: the lobby is usable.</summary>
    public bool Welcomed => Me is not null && _welcomedOn == _pipe.Opened && _pipe.State == PipeState.Open;
    /// <summary>The link is gone for good (refused, closed, or a pipe that can't connect).</summary>
    public bool Gone => _pipe.State == PipeState.Closed;
    public bool Queued => Me?.State == LobbyState.Queue;

    public void Calm() { if (Trouble is null) return; Trouble = null; Version++; }

    /// <summary>Once a frame, window thread: takes in what the lobby said; drops expired cards.</summary>
    public void Frame(double now)
    {
        while (_in.TryDequeue(out var m)) Take(m.Msg, m.On, now);
        if (Incoming.RemoveAll(c => c.Until < now - 2) > 0) Version++;
        if (Outgoing is { } o && o.Until < now - 5) { Outgoing = null; Version++; } // the lobby says "expired"; this is only in case it never does
    }

    // ---- Saying things (window thread). False: not sent (not welcomed, or too fast: Trouble says so).

    public bool Say(string text)
    {
        var t = Wire.CleanChat(text, _o.Chat.Most); if (t.Length == 0 || !Welcomed) return false;
        // A margin under the lobby's own limit (review 5): it counts by arrival, in fixed windows, so a line fewer in a second longer keeps uneven delays from striking.
        var now = Clock; while (_says.Count > 0 && _says.Peek() < now - (_o.Chat.PerSeconds + 1)) _says.Dequeue(); if (_says.Count >= Math.Max(1, _o.Chat.Lines - 1)) { Fast(); return false; }
        if (!Send(new LobbyMsg { T = LobbyT.Chat, Text = t })) return false; _says.Enqueue(now); Line(Me!.Name, t, 1); return true;
    }
    public bool Rename(string name) { var n = Wire.CleanName(name, _o.Names.Least, _o.Names.Most); if (n is null) { Fail(LobbyWhy.BadName); return false; } return Send(new LobbyMsg { T = LobbyT.Name, Name = n }); }
    /// <summary>Joins the queue (or changes side in it). The lobby takes back this player's open challenge and tells only the other player, so it goes here too (review 3).</summary>
    public bool Queue(string side)
    {
        if (side is not (Wire.Humans or Wire.Bugs or Wire.Either) || !Send(new LobbyMsg { T = LobbyT.Queue, Side = side })) return false;
        if (Outgoing is not null) { Outgoing = null; Version++; } return true;
    }
    public bool Unqueue() => Send(new LobbyMsg { T = LobbyT.Unqueue });
    /// <summary>A challenge to the player with this handle. Side: the challenger's (humans or bugs). Resume: a saved war's match id (then side, planet and size are that war's).</summary>
    public bool Challenge(string to, string side, string planet, string size, string? resume = null)
    {
        if (Players.Find(p => p.Id == to) is not { } p || side is not (Wire.Humans or Wire.Bugs)) return false; planet = Wire.CleanChat(planet, MostPlanet); if (planet.Length == 0) planet = "1";
        if (!Send(new LobbyMsg { T = LobbyT.Challenge, To = to, Side = side, Planet = planet, Size = size, Resume = resume })) return false;
        Outgoing = new LobbyChallenge(to, p.Name, side, planet, size, resume, Clock + _o.Lobby.ChallengeSeconds); Version++; return true;
    }
    public bool Cancel() { if (Outgoing is null) return false; var sent = Send(new LobbyMsg { T = LobbyT.Cancel }); Outgoing = null; Version++; return sent; }
    public bool Accept(LobbyChallenge c) { var sent = Send(new LobbyMsg { T = LobbyT.Accept, From = c.Other }); if (sent) { Incoming.Remove(c); Version++; } return sent; }
    public bool Decline(LobbyChallenge c) { var sent = Send(new LobbyMsg { T = LobbyT.Decline, From = c.Other }); Incoming.Remove(c); Version++; return sent; }
    /// <summary>Cancel during the countdown.</summary>
    public bool Unmatch() { if (Matched is not { Match: { } match }) return false; return Send(new LobbyMsg { T = LobbyT.Unmatch, Match = match }); }

    private bool Send(LobbyMsg m)
    {
        if (!Welcomed) return false; var now = Clock; while (_sends.Count > 0 && _sends.Peek() < now - 10) _sends.Dequeue();
        if (_sends.Count >= Math.Max(1, _o.Lobby.MessagesPerTenSeconds - 2)) { Fast(); return false; } // two kept back for the hello after a reconnect
        var bytes = Encoding.UTF8.GetBytes(m.ToJson()); if (bytes.Length > _o.Lobby.MessageMostBytes || !_pipe.Send(bytes, text: true)) return false; _sends.Enqueue(now); return true;
    }
    private void Fast() { Fail(LobbyWhy.Fast); }
    private void Fail(string why) { Trouble = Words(why, null); Version++; }

    // ---- The link's own task: hello after every connection, and every message read into the queue

    private async Task Loop()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var opened = _pipe.Opened; if (_pipe.State == PipeState.Open && opened != _helloed && opened > 0)
                {
                    var hello = new LobbyMsg { T = LobbyT.Hello, Proto = Wire.Protocol, Build = GameVersion.Build, Data = Wire.DataHash(), Id = _id, Name = _name };
                    if (_pipe.Send(Encoding.UTF8.GetBytes(hello.ToJson()), text: true)) _helloed = opened;
                }
                while (_pipe.TryTake(out var message))
                {
                    try { if (message.Text && message.Length <= MostMessage && LobbyMsg.FromJson(message.Span) is { T.Length: > 0 } m) _in.Enqueue((m, _pipe.Opened)); /* the connection it came on: a welcome counts for that one only */ }
                    catch (Exception e) when (e is not OperationCanceledException) { if (_dropped++ < 3) GameLog.Say(Area.Game, $"WRONG: a lobby message couldn't be read: {e.Message}"); } // one bad message is dropped; the link goes on (review 8)
                    finally { _pipe.Return(message); }
                }
                if (_pipe.State == PipeState.Closed) break;
                await Task.Delay(25, _stop.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { GameLog.Say(Area.Game, $"WRONG: the lobby link stopped: {e}"); }
    }

    // ---- Taking a message in (window thread)

    private void Take(LobbyMsg m, int on, double now)
    {
        Version++;
        switch (m.T)
        {
            case LobbyT.Welcome:
                if (Clean(m.You) is not { } you) return; Me = you; _name = you.Name; _welcomedOn = on; Players.Clear();
                if (m.Players is { } all) foreach (var p in all.Take(MostPlayers)) if (Clean(p) is { } c && c.Id != you.Id) Players.Add(c);
                Sort(); if (m.Counts is { } k) Counts = Fixed(k); Incoming.Clear(); Outgoing = null; if (you.State != LobbyState.Matched) Matched = null; if (you.State == LobbyState.Queue) QueuedSince = now; Trouble = null; break;
            case LobbyT.Counts: if (m.Counts is { } counts) Counts = Fixed(counts); break;
            case LobbyT.Joined: if (Clean(m.Player) is { } j && j.Id != Me?.Id && Players.Count < MostPlayers) { Players.RemoveAll(p => p.Id == j.Id); Players.Add(j); Sort(); if (Hidden?.Invoke(j.Name) != true) Line(j.Name, j.Name + " joined.", 2); } break;
            case LobbyT.Changed:
                if (Clean(m.Player) is not { } ch) return;
                if (ch.Id == Me?.Id) { if (ch.State == LobbyState.Queue && Me.State != LobbyState.Queue) QueuedSince = now; Me = ch; _name = ch.Name; }
                else { var i = Players.FindIndex(p => p.Id == ch.Id); if (i >= 0) { Players[i] = ch; Sort(); } }
                break;
            case LobbyT.Left:
                if (m.Id is not { } gone) return; var who = Players.Find(p => p.Id == gone); Players.RemoveAll(p => p.Id == gone); Incoming.RemoveAll(c => c.Other == gone);
                if (who is not null && Hidden?.Invoke(who.Name) != true) Line(who.Name, who.Name + " left.", 2); break;
            case LobbyT.Chat:
                if (CleanName(m.Name) is not { } name || Wire.CleanChat(m.Text, _o.Chat.Most) is not { Length: > 0 } text || Hidden?.Invoke(name) == true) return; Line(name, text, 0); break;
            case LobbyT.Challenged:
                if (m.From is not { Length: > 0 } from || CleanName(m.Name) is not { } by || m.Side is not (Wire.Humans or Wire.Bugs) || !Plain(m.Resume)) return;
                var card = new LobbyChallenge(from, by, m.Side, Wire.CleanChat(m.Planet, MostPlanet), SizeOf(m.Size), m.Resume is { Length: > 0 } r ? r : null, now + Seconds(m.Seconds, _o.Lobby.ChallengeSeconds));
                if (Refuse?.Invoke(card) == true) { Send(new LobbyMsg { T = LobbyT.Decline, From = from }); return; }
                Incoming.RemoveAll(c => c.Other == from); if (Incoming.Count >= MostCards) Incoming.RemoveAt(0); Incoming.Add(card); break;
            case LobbyT.Sent: if (Outgoing is { } o && o.Other == m.To) Outgoing = o with { Sent = true, Until = now + Seconds(m.Seconds, _o.Lobby.ChallengeSeconds) }; break;
            case LobbyT.Declined: if (Outgoing is { } d) { Trouble = d.Name + " said no."; Outgoing = null; } break;
            case LobbyT.Cancelled: Incoming.RemoveAll(c => c.Other == m.By); break;
            case LobbyT.Expired:
                if (m.From == Me?.Id && Outgoing is { } e) { Trouble = "No answer from " + e.Name + "."; Outgoing = null; } else Incoming.RemoveAll(c => c.Other == m.From); break;
            case LobbyT.Matched:
                if (m.Match is not { Length: > 0 } match || !Plain(match) || !Plain(m.Resume) || m.Token is not { Length: > 0 and <= 4096 } || m.Role is not (Wire.Host or Wire.Guest) || m.Side is not (Wire.Humans or Wire.Bugs) || Clean(m.Opponent) is not { } foe) return;
                m.Opponent = foe; m.Planet = Wire.CleanChat(m.Planet, MostPlanet) is { Length: > 0 } pl ? pl : "1"; m.Size = SizeOf(m.Size);
                Matched = m; StartsAt = now + Seconds(m.Seconds, _o.Lobby.CountdownSeconds); Incoming.Clear(); Outgoing = null; Trouble = null; break;
            case LobbyT.Unmatched:
                if (Matched is null || m.Match != Matched.Match) return; var foeName = Matched.Opponent?.Name ?? ""; Matched = null; if (m.By != Me?.Id && foeName != "") Trouble = foeName + " cancelled."; break;
            case LobbyT.Error: Trouble = Words(m.Why, m.Need); break;
            case LobbyT.Refused: Refused = Words(m.Why, m.Need); _pipe.Close("refused"); break;
        }
    }

    private void Line(string name, string text, byte kind)
    {
        Chat.Add(new LobbyLine(name, kind == 2 ? text : name + ": " + text, kind)); var most = Math.Max(1, _o.Chat.KeptLines); if (Chat.Count > most) Chat.RemoveRange(0, Chat.Count - most); Version++;
    }
    private void Sort() => Players.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase) is var c && c != 0 ? c : string.CompareOrdinal(a.Id, b.Id));

    /// <summary>A player as sent, made safe to show: a handle of plain letters, a name of name letters, known words for side and state. Null: broken.</summary>
    private LobbyPlayer? Clean(LobbyPlayer? p)
    {
        if (p is null || p.Id is not { Length: > 0 and <= 64 } id || !Plain(id) || CleanName(p.Name) is not { } name) return null;
        return new LobbyPlayer(id, name, p.Side is Wire.Humans or Wire.Bugs or Wire.Either ? p.Side : "", p.State is LobbyState.Lobby or LobbyState.Queue or LobbyState.Matched or LobbyState.War ? p.State : LobbyState.Lobby);
    }
    private string? CleanName(string? name)
    {
        if (name is null) return null; var b = new StringBuilder(Math.Min(name.Length, _o.Names.Most)); foreach (var c in name) { if (b.Length == _o.Names.Most) break; if (Wire.NameChar(c)) b.Append(c); } var t = b.ToString().Trim(); return t.Length == 0 ? null : t;
    }
    /// <summary>Letters, digits, '-' and '_' only (handles and match ids, which become file names): null or "" passes.</summary>
    private static bool Plain(string? s) { if (s is null) return true; if (s.Length > 64) return false; foreach (var c in s) if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')) return false; return true; }
    private static LobbyCounts Fixed(LobbyCounts c) => new(Math.Max(0, c.Online), Math.Max(0, c.Humans), Math.Max(0, c.Bugs), Math.Max(0, c.Either), Math.Max(0, c.Wars));
    private static float Seconds(float? s, float usual) => s is { } v && float.IsFinite(v) && v >= 0 && v <= 600 ? v : usual;
    private static string SizeOf(string? size) => size is { } s && Sim.Battle.BattleData.Load().Planet.Sizes.Any(z => z.Name == s) ? s : "standard";

    /// <summary>A why word (docs/ONLINE.md section 4) in a player's words.</summary>
    public static string Words(string? why, string? need)
    {
        var n = OnlineData.Now.Names; return why switch
        {
            LobbyWhy.Update or LobbyWhy.Proto => need is { Length: > 0 and <= 32 } v && v.All(c => char.IsAsciiLetterOrDigit(c) || c == '.') ? $"Online needs {v}." : "Online needs a newer version.",
            LobbyWhy.Name => "That name is in use.",
            LobbyWhy.BadName => $"Names are {n.Least} to {n.Most} letters, digits, spaces, - or _.",
            LobbyWhy.Files => "Your game files differ from theirs.",
            LobbyWhy.Banned => "You can't play online.",
            LobbyWhy.Fast => "Too fast. Wait a moment.",
            LobbyWhy.Full => "The lobby is full. Try again later.",
            LobbyWhy.Replaced => "You went online from another window.",
            LobbyWhy.Busy => "They're busy.",
            LobbyWhy.Gone => "They have left.",
            LobbyWhy.One => "One challenge at a time.",
            LobbyWhy.Resume => "That war wasn't with them.",
            LobbyWhy.Queued => "Leave the queue first.",
            LobbyWhy.Self => "That's you.",
            LobbyWhy.NotYou => "That challenge wasn't yours.",
            _ => "No connection.",
        };
    }

    /// <summary>Leaves the lobby: closes the connection for good (the queue and any challenge go with it).</summary>
    public void Close() { if (_disposed) return; _pipe.Close("bye"); _stop.Cancel(); }
    /// <summary>Closes, then lets go of the pipe once the link's task has ended, without waiting for it on the window thread (review 9).</summary>
    public void Dispose()
    {
        if (_disposed) return; Close(); _disposed = true;
        _loop.ContinueWith(_ => { _pipe.Dispose(); _stop.Dispose(); }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}
