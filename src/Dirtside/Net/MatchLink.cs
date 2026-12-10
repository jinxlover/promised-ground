using System.Diagnostics;
using Dirtside.Sim;

namespace Dirtside.Net;

/// <summary>
/// v0.3 (mp-netwar): what both ends of an online war share (NetHost on the host, RemoteWar on the guest): the pipe, Hello and its check, the chat, the shared pause as this PC
/// sees it, the other's going and coming back, the end, Again, broken messages and the byte rates. Every member that touches these state fields holds <see cref="Gate"/>;
/// nothing here blocks or waits on the network.
/// </summary>
public abstract class MatchLink : IMatchLink, IDisposable
{
    protected readonly object Gate = new();
    protected readonly OnlineData.MatchData M; protected readonly OnlineData O;
    protected readonly PackW Small = new(1024); private readonly PackR _reader = new(); private readonly Unsqueeze _unsqueeze = new(); private readonly Squeeze _squeeze = new();
    private int _openedSeen; private readonly Queue<double> _broken = new(); private readonly ChatLine[] _chat; private int _chatN, _chatHead, _chatVersion; private readonly Queue<double> _said = new();
    private long _upWas, _downWas; private double _rateAt; private float _up, _down;

    protected MatchLink(OnlineStart start)
    {
        Start = start; O = OnlineData.Now; M = O.Match; _chat = new ChatLine[Math.Clamp(O.Chat.KeptLines, 8, 1000)]; _rateAt = Clock;
        int each = Math.Clamp(O.Pause.PerPlayer, 0, 100); HumansPauses = BugsPauses = each;
    }

    public OnlineStart Start { get; }
    protected IPipe Pipe => Start.Pipe;
    /// <summary>The other side.</summary>
    protected Side Other => Wire.Other(Start.Side);
    /// <summary>Seconds on a steady clock (the window's "now" is not needed for the link's own timers).</summary>
    protected static double Clock => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    // ---- The shared state, as this PC knows it
    protected bool IsOver; protected Side WinnerSide = Side.Nobody; protected EndWhy Why = EndWhy.Won;
    /// <summary>The other game's connection is gone (the server's Gone), and until when it may come back.</summary>
    protected bool OtherGone; protected double GoneUntil; protected bool OtherClosed;
    protected Side Paused = Side.Nobody; protected double PauseUntil; protected int HumansPauses, BugsPauses;
    private bool _iWant, _theyWant; private OnlineStart? _next;
    /// <summary>Words for the war's window when it ends without a winner ("files": the games differ; "broken": too many broken messages), else "".</summary>
    public string EndWords { get; protected set; } = "";
    /// <summary>The other player's Hello (null until it came).</summary>
    protected HelloFrame? TheirHello;

    public abstract MatchState State { get; }
    public Side PausedBy { get { lock (Gate) return Paused; } }
    public float PauseLeft { get { lock (Gate) return Paused == Side.Nobody ? 0 : (float)Math.Max(0, PauseUntil - Clock); } }
    public int MyPausesLeft { get { lock (Gate) return Start.Side == Side.Humans ? HumansPauses : BugsPauses; } }
    public int TheirPausesLeft { get { lock (Gate) return Start.Side == Side.Humans ? BugsPauses : HumansPauses; } }
    public abstract bool WishPause(bool pause);
    public float GoneLeft { get { lock (Gate) return OtherGone && !OtherClosed ? (float)Math.Max(0, GoneUntil - Clock) : 0; } }
    public Side Winner { get { lock (Gate) return WinnerSide; } }
    public EndWhy EndWhy { get { lock (Gate) return Why; } }
    public bool IWantAgain { get { lock (Gate) return _iWant; } }
    public bool TheyWantAgain { get { lock (Gate) return _theyWant; } }
    public OnlineStart? Next { get { lock (Gate) return _next; } }

    public abstract void Leave();

    public void WantAgain(bool wants)
    {
        lock (Gate) { if (!IsOver || _next is not null || Pipe.State != PipeState.Open) return; _iWant = wants; FrameWriter.Again(Small, new AgainFrame(wants)); Pipe.Send(Small.Written); }
    }

    // ---- Chat
    public int ChatVersion { get { lock (Gate) return _chatVersion; } }
    public int CopyChat(Span<ChatLine> into)
    {
        lock (Gate) { var n = Math.Min(_chatN, into.Length); var first = _chatN - n; for (var i = 0; i < n; i++) into[i] = _chat[(_chatHead + first + i) % _chat.Length]; return n; }
    }
    public bool Say(string text)
    {
        var line = Wire.CleanChat(text, Math.Clamp(O.Chat.Most, 1, Wire.MostString / 2)); if (line.Length == 0) return false;
        lock (Gate)
        {
            var now = Clock; while (_said.Count > 0 && now - _said.Peek() > Math.Max(0.5f, O.Chat.PerSeconds)) _said.Dequeue(); if (_said.Count >= Math.Max(1, O.Chat.Lines)) return false;
            if (Pipe.State != PipeState.Open) return false; FrameWriter.Chat(Small, new ChatFrame(line)); if (!Pipe.Send(Small.Written)) return false; _said.Enqueue(now); AddChat(Start.Me, line, true); return true;
        }
    }
    private void AddChat(string name, string text, bool mine)
    {
        var at = Clock; var line = new ChatLine(name, text, mine, at);
        if (_chatN < _chat.Length) _chat[(_chatHead + _chatN++) % _chat.Length] = line; else { _chat[_chatHead] = line; _chatHead = (_chatHead + 1) % _chat.Length; }
        _chatVersion++;
    }

    public (float Up, float Down) Rate { get { lock (Gate) { Rates(); return (_up, _down); } } }
    private void Rates()
    {
        var now = Clock; if (now - _rateAt < 1) return; long up = Pipe.SentBytes, down = Pipe.TakenBytes; var dt = (float)(now - _rateAt);
        _up = (up - _upWas) / dt; _down = (down - _downWas) / dt; _upWas = up; _downWas = down; _rateAt = now;
    }

    // ---- The pipe

    /// <summary>Takes every waiting message and hands each to <see cref="Take"/> (the caller holds no lock; this takes Gate). Says Hello again after every (re)connect.</summary>
    protected void Pump()
    {
        lock (Gate)
        {
            if (Pipe.Opened != _openedSeen && Pipe.State == PipeState.Open) { _openedSeen = Pipe.Opened; Connected(); }
            while (Pipe.TryTake(out var m))
            {
                try
                {
                    if (m.Text || m.Length < 2) throw new BrokenFrame("not a frame");
                    var kind = (FrameKind)m.Bytes[0]; var flags = (FrameFlags)m.Bytes[1];
                    if (kind == FrameKind.Matched) { TookMatched(m.Bytes.AsSpan(2, m.Length - 2)); continue; }
                    if ((flags & FrameFlags.Brotli) != 0) { var (b, n) = _unsqueeze.Unpack(m.Bytes.AsSpan(2, m.Length - 2)); _reader.Reset(b, 0, n); } else _reader.Reset(m.Bytes, 2, m.Length);
                    if (!TakeShared(kind, _reader)) Take(kind, _reader);
                }
                catch (BrokenFrame) { Broken(); }
                catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or InvalidCastException or OverflowException) { Broken(); }
                finally { Pipe.Return(m); }
            }
            Rates(); Timers(Clock);
        }
    }

    /// <summary>The pipe has (re)opened: say Hello (the subclass knows lastTick).</summary>
    protected abstract void Connected();
    /// <summary>One message of a kind the subclass handles. The reader stands at the body.</summary>
    protected abstract void Take(FrameKind kind, PackR r);
    /// <summary>The link's own clocks (pause, rejoin wait, ready wait), under Gate.</summary>
    protected abstract void Timers(double now);

    private bool TakeShared(FrameKind kind, PackR r)
    {
        switch (kind)
        {
            case FrameKind.Hello: { var h = FrameReader.Hello(r); TheirHello = h; if (h.Proto != Wire.Protocol || h.Build != GameVersion.Build || h.Data != Wire.DataHash() || h.Role == (Start.Role == OnlineRole.Host ? SeatRole.Host : SeatRole.Guest)) Mismatch(); else TookHello(h); return true; }
            case FrameKind.Chat: { var c = FrameReader.Chat(r); var line = Wire.CleanChat(c.Text, Math.Clamp(O.Chat.Most, 1, Wire.MostString / 2)); if (line.Length > 0) AddChat(Start.Opponent, line, false); return true; }
            case FrameKind.Again: { _theyWant = FrameReader.Again(r).Wants; return true; }
            case FrameKind.Gone: { var g = FrameReader.Gone(r); if (IsTheirs(g.Seat)) TookGone(g.Final); return true; }
            case FrameKind.Back: { var b = FrameReader.Back(r); if (IsTheirs(b.Seat)) TookBack(); return true; }
            default: return false;
        }
    }

    private bool IsTheirs(SeatRole seat) => seat == (Start.Role == OnlineRole.Host ? SeatRole.Guest : SeatRole.Host);

    /// <summary>The other's Hello came and fits.</summary>
    protected abstract void TookHello(in HelloFrame h);
    protected abstract void TookGone(bool final);
    protected abstract void TookBack();
    /// <summary>The other game has other files, another build or another protocol: the war ends for both with no loss.</summary>
    protected abstract void Mismatch();

    private void TookMatched(ReadOnlySpan<byte> json)
    {
        if (_next is not null || LobbyMsg.FromJson(json) is not { } msg) return; msg.T = LobbyT.Matched; _next = OnlineStart.From(msg, Start.Me);
    }

    /// <summary>A broken message: dropped and counted; LinkLimits.BrokenPerMinute in a minute end the war ("Connection broken."). The link closes once what waits has gone
    /// (the host's End among it: review 8). On the guest that is leaving: the host's computer looks after its side, and it is scored as not back.</summary>
    protected void Broken()
    {
        var now = Clock; _broken.Enqueue(now); while (_broken.Count > 0 && now - _broken.Peek() > 60) _broken.Dequeue();
        if (_broken.Count >= LinkLimits.BrokenPerMinute && !IsOver) { EndWords = "broken"; Finish(Side.Nobody, EndWhy.Closed); CloseSoon("broken"); }
    }

    /// <summary>The war is over here (the host also tells the guest: End).</summary>
    protected virtual void Finish(Side winner, EndWhy why) { if (IsOver) return; IsOver = true; WinnerSide = winner; Why = why; Paused = Side.Nobody; }

    /// <summary>Sends one small frame from <see cref="Small"/>, Brotli-packed when it is large. False: not sent.</summary>
    protected bool SendSmall(PackW w, int most = int.MaxValue)
    {
        if (w.Length > 4096 && (w.Buffer[1] & (byte)FrameFlags.Brotli) == 0)
        {
            var packed = _squeeze.Pack(w.Written[2..]); Span<byte> head = [w.Buffer[0], (byte)(w.Buffer[1] | (byte)FrameFlags.Brotli)];
            var all = new byte[2 + packed.Length]; head.CopyTo(all); packed.CopyTo(all.AsSpan(2)); return Pipe.Send(all, false, most);
        }
        return Pipe.Send(w.Written, false, most);
    }

    /// <summary>Closes the pipe once what waits has gone out (at most two seconds), on a task of its own.</summary>
    protected void CloseSoon(string why)
    {
        var pipe = Pipe; _ = Task.Run(async () => { for (var i = 0; i < 40 && pipe.Waiting > 0 && pipe.State == PipeState.Open; i++) await Task.Delay(50).ConfigureAwait(false); await Task.Delay(150).ConfigureAwait(false); pipe.Close(why); });
    }

    protected int PausesOf(Side side) => side == Side.Humans ? HumansPauses : BugsPauses;

    /// <summary>The game closes the link (the window closing, or the war thrown away). Nothing is said to the other game: no End, no Leave. The server tells it this seat is
    /// gone; on the host that keeps the war for Resume (its automatic save), on the guest the host's computer looks after its side until it comes back or the time runs out.</summary>
    public virtual void Dispose() { Pipe.Close("closed"); Pipe.Dispose(); GC.SuppressFinalize(this); }
}

/// <summary>
/// v0.3 (mp-netwar): the link's own safety limits, in one place: how much of a flood is kept, how long words lost with a dropped connection are waited for. They guard the
/// link, not the war; every number about online play itself is in data/online.json.
/// </summary>
public static class LinkLimits
{
    /// <summary>Broken messages in a minute that end the war.</summary>
    public const int BrokenPerMinute = 3;
    /// <summary>Ticks the host goes on without a frame going out before it starts again with a full frame (ten seconds).</summary>
    public const int StaleTicks = 200;
    /// <summary>Seconds past a pause's end, or past the rejoin time, the guest waits for the host's word that was lost with a dropped link.</summary>
    public const double PauseSlackSeconds = 5, GoneSlackSeconds = 30;
    /// <summary>The guest's orders waiting to go; the host's orders from the guest waiting to go in (past it, a flood: dropped).</summary>
    public const int OrdersQueued = 512, OrdersWaiting = 256;
    /// <summary>Answers the guest keeps, and how long one unused is kept once that many are held.</summary>
    public const int AsksKept = 2048; public const double AskUnusedSeconds = 5;
    /// <summary>Seconds between two whole-ground Readies the host hashes (a later one waits; two Hellos crossing at the start cost at most this).</summary>
    public const double FirstReadySeconds = 1;
    /// <summary>Ground checks the host counts as unanswered (each lets one answering Ready in).</summary>
    public const int ChecksOpen = 4;
    /// <summary>Host messages a second kept free under match.framesPerSecondMost for the rest (pause, chat, end, again).</summary>
    public const int SpareMessages = 6;
}
