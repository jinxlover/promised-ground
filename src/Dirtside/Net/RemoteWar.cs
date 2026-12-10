using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

/// <summary>
/// v0.3: the guest's war (plan 2.4): it holds no rules, only its own side's view as the host sends it, and answers every question the window asks of a war from that.
/// Its Step takes the next tick from a short buffer that follows the host's ticks (online.json match.bufferMs; holds the last when dry, steps twice when too full). Orders, steering
/// and questions go to the host (Order, Steer, Ask frames); answers come about one round trip late. Its ground is made from the seed and mended by the host's ground record and pages.
/// The window (mp-warwin) makes it with <see cref="Make"/> off the window thread, as it makes a BattleSim, steps it in StepOnce, and calls Frame once a frame.
/// Threads: Step (and Run) may run on the window's stepping thread; every other member is the window thread's, read between steps as a BattleSim's are. The frames wait in a
/// queue under their own lock; the ground is changed only inside Step (or Make), under the ground's lock.
/// Files: RemoteWar.cs (the link and the stepping), RemoteWar.Read.cs (reading frames), RemoteWar.War.cs (what the window asks).
/// </summary>
public sealed partial class RemoteWar : MatchLink, ISim, IEarthed, ISideWar, IMatchLink, IDisposable
{
    private RemoteWar(OnlineStart start, Earth earth, PlanetMap? map, BattleData data) : base(start)
    {
        Earth = earth; _map = map; _data = data; HalfSize = start.War().Half; Seed = start.Seed; _ask = new AskCache(start.Pipe, start.Side, M); _born = Clock;
        _day = data.Look.Day ?? new BattleData.DayLook(Length: 0);
    }

    /// <summary>The guest's war for this start: the ground made from the seed (BattleSim.GroundOf) and the planet's map, then the host's pages and first full frame (the
    /// kinds of bodies, the panels). Blocks until that frame came, the war ended (another build, the host gone), or online.json match.readySeconds passed.</summary>
    public static RemoteWar Make(OnlineStart start)
    {
        var war = start.War(); var data = BattleData.Load(); var earth = BattleSim.GroundOf(start.Seed, war);
        var map = war.Half >= PlanetMap.Least ? PlanetMap.Make(start.Seed, war, data) : null; var r = new RemoteWar(start, earth, map, data); r.Join(); return r;
    }

    public Earth Earth { get; }

    // ---- ISimView
    public long Tick { get; private set; }
    public IReadOnlyList<KindInfo> Kinds => _kinds;
    public IReadOnlyList<string> Items => _items;
    public ReadOnlySpan<BodyView> Bodies => _vb.AsSpan(0, _vn);
    public ReadOnlySpan<PlaceView> Places => _vp.AsSpan(0, _vpn);
    public ReadOnlySpan<Happening> Happenings => _vh.AsSpan(0, _vhn);
    public float Ground(double x, double z) => Earth.Height(x, z);
    public double HalfSize { get; }
    public ulong Seed { get; }

    // ---- ISideWar: this PC's side; the host already looked through its eyes.
    public Side PlayerSide => Start.Side;
    public Side Viewer => Start.Side;
    public bool HivePlayed => Start.Side == Side.Bugs;
    public bool PlayedByPerson(Side side) => side switch { Side.Humans => !_hasHead || _head.HumansPerson, Side.Bugs => !_hasHead || _head.BugsPerson, _ => false };

    // ---- What a BattleSim also tells the window (mp-warwin's PlayApp reads these of the war it shows)
    /// <summary>How the war stands, as BattleSim.End: Won when the humans won, Lost when the bugs won (by the host's End, or the rules' end in the host's view); None while it goes on
    /// or when it ended with no winner (Link.State says Over then).</summary>
    public BattleEnd End { get { lock (Gate) return IsOver ? WinnerSide == Side.Humans ? BattleEnd.Won : WinnerSide == Side.Bugs ? BattleEnd.Lost : BattleEnd.None : _hasHead ? (BattleEnd)Math.Min(_head.End, (byte)BattleEnd.SaidLost) : BattleEnd.None; } }
    /// <summary>The bodies this side sees now, counted (Men, Bugs and Down only; the rest stay 0: the guest never knows them).</summary>
    public BattleTally Tally { get; } = new();
    /// <summary>As BattleSim.FirstHousehold (the first nest's group number).</summary>
    public int FirstHousehold => _head.FirstHousehold;
    /// <summary>As BattleSim.KindSeen: the humans' records have seen this body kind (only when this PC plays the humans).</summary>
    public bool KindSeen(int kind) => (uint)kind < 64 && (_head.KindsSeen >> kind & 1) != 0;
    /// <summary>Where this PC's camera looks (metres; wide: how many metres across it sees). The window tells it once a frame; the host sends bodies far from it less often.</summary>
    public void Look(float x, float z, float wide) { if (float.IsFinite(x + z + wide)) { _camX = x; _camZ = z; _camWide = Math.Max(1, wide); } }
    /// <summary>Grows each time the host's answer to an order came (BugWhy, FetchWhy, DetachWhy, CopyMade, CopyJoined then hold it): the window may tell a late refusal.</summary>
    public int AnswerVersion { get { lock (Gate) return _answerVersion; } }

    private readonly PlanetMap? _map; private readonly BattleData _data; private readonly BattleData.DayLook _day; private readonly AskCache _ask; private readonly double _born;
    private float _camX, _camZ, _camWide = 1e6f; private double _lastAck; private bool _gotFirst, _catching, _wantFull, _needReady; private long _stepped = -1;
    private readonly object _earthGate = new(); private readonly PackW _stepW = new(4096);

    // ---- The link

    /// <summary>Window thread, once a frame: messages from the pipe, the Ack (twice a second at least), the Ready when the host needs one, timers.</summary>
    public void Frame(double now)
    {
        Pump();
        lock (Gate)
        {
            SendOut(); if (Pipe.State == PipeState.Open && _gotFirst && Clock - _lastAck >= Math.Clamp(M.AckSeconds, 0.05f, 0.5f)) SendAck();
            if (_needReady && Pipe.State == PipeState.Open && Monitor.TryEnter(_earthGate)) { try { SendReady(); } finally { Monitor.Exit(_earthGate); } }
        }
    }

    private void SendAck()
    {
        _lastAck = Clock; long tick; lock (_q) tick = _wantFull ? -1 : _lastDecoded?.Tick ?? -1;
        FrameWriter.Ack(Small, new AckFrame(tick, _camX, _camZ, _camWide)); SendSmall(Small);
    }

    /// <summary>Our Ready: the whole ground's page hashes (the ground's lock is held).</summary>
    private void SendReady() { _needReady = false; GroundTaker.Ready(Small, Earth); SendSmall(Small); }

    public override MatchState State
    {
        get
        {
            lock (Gate)
            {
                if (IsOver) return MatchState.Over; if (OtherClosed) return MatchState.Closed; if (Pipe.State is PipeState.Down or PipeState.Connecting && Pipe.Opened > 0) return MatchState.LinkLost;
                if (OtherGone) return MatchState.TheyAreGone; if (!_gotFirst) return MatchState.Waiting; if (_catching) return MatchState.CatchingUp; return Paused != Side.Nobody ? MatchState.Paused : MatchState.Playing;
            }
        }
    }

    public override bool WishPause(bool pause)
    {
        lock (Gate)
        {
            if (IsOver || !_gotFirst || Pipe.State != PipeState.Open) return false;
            if (pause ? Paused != Side.Nobody || PausesOf(Start.Side) <= 0 : Paused == Side.Nobody) return false;
            FrameWriter.PauseWish(Small, new PauseWishFrame(pause)); return SendSmall(Small);
        }
    }

    public override void Leave()
    {
        lock (Gate) { if (!IsOver) { FrameWriter.Leave(Small); SendSmall(Small); Finish(Other, EndWhy.Left); } CloseSoon("left"); }
    }

    protected override void Connected()
    {
        long last; lock (_q) { last = _stepped; Forget(); }
        FrameWriter.Hello(Small, new HelloFrame(Wire.Protocol, GameVersion.Build, Wire.DataHash(), SeatRole.Guest, Start.Me, last)); SendSmall(Small); _needReady = true; if (_gotFirst) _catching = true; _ask.Clear();
    }

    /// <summary>The host says Hello each time its own link opens, and then waits for ours: so ours goes again every time, from where we stand, and we catch up as on a rejoin.
    /// At the start too: our first Hello may have gone before the host's link was up, and the server keeps nothing for a seat with no link (review 3). A repeat costs the host
    /// only a second Ready.</summary>
    protected override void TookHello(in HelloFrame h)
    {
        long last; lock (_q) { last = _stepped; Forget(); }
        FrameWriter.Hello(Small, new HelloFrame(Wire.Protocol, GameVersion.Build, Wire.DataHash(), SeatRole.Guest, Start.Me, last)); SendSmall(Small); _needReady = true; if (_gotFirst) _catching = true;
    }

    protected override void TookGone(bool final) { if (IsOver) return; if (!OtherGone) { OtherGone = true; GoneUntil = Clock + Math.Max(1, M.RejoinSeconds); } if (final) OtherClosed = true; }
    protected override void TookBack() { OtherGone = false; OtherClosed = false; }
    protected override void Mismatch() { EndWords = "files"; Finish(Side.Nobody, EndWhy.Closed); }

    protected override void Take(FrameKind kind, PackR r)
    {
        switch (kind)
        {
            case FrameKind.Frame: TakeFrame(r); break;
            case FrameKind.Pages: TakePages(r); break;
            case FrameKind.AskReply: _ask.Took(r, Clock); break;
            case FrameKind.Answer:
                {
                    var a = FrameReader.Answer(r); _bugWhy = a.BugWhy; _fetchWhy = a.FetchWhy; _detachWhy = a.DetachWhy; _made = a.Made; _joined = a.Joined; _answerVersion++;
                    break;
                }
            case FrameKind.Pause:
                {
                    var p = FrameReader.Pause(r); Paused = p.Paused ? p.By == Side.Nobody ? Other : p.By : Side.Nobody; PauseUntil = Clock + p.SecondsLeft; HumansPauses = p.HumansLeft; BugsPauses = p.BugsLeft; break;
                }
            case FrameKind.End: { var e = FrameReader.End(r); Finish(e.Winner, e.Why); break; }
            case FrameKind.Resume: _catching = true; break;
            case FrameKind.Leave: if (!IsOver) Finish(Start.Side, EndWhy.Left); break;
            default: break; // kinds the guest never takes are dropped
        }
    }

    protected override void Timers(double now)
    {
        if (Paused != Side.Nobody && now > PauseUntil + LinkLimits.PauseSlackSeconds) Paused = Side.Nobody; // the host's go-on was lost with a dropped link
        if (!_gotFirst && !IsOver && now - _born > Math.Max(5, M.ReadySeconds)) { EndWords = "lost"; Finish(Side.Nobody, EndWhy.Closed); }
        if (OtherGone && !OtherClosed && now > GoneUntil + LinkLimits.GoneSlackSeconds) OtherClosed = true; // the server's final word never came
        if (Pipe.State == PipeState.Closed && !IsOver && Next is null) { EndWords = Pipe.Why == "over" ? "" : "lost"; if (OtherGone) OtherClosed = true; else Finish(Side.Nobody, EndWhy.Closed); }
    }

    /// <summary>Blocks (Make's thread) until the first full frame, applying the pages that come before it.</summary>
    private void Join()
    {
        while (true)
        {
            Pump(); bool ready; lock (Gate) { ready = _gotFirst || IsOver || OtherClosed; if (_needReady && Pipe.State == PipeState.Open) lock (_earthGate) SendReady(); }
            lock (_q) lock (_earthGate) LeadingPages();
            if (ready) return; Thread.Sleep(10);
        }
    }

    // ---- Stepping (the window's stepping thread)

    /// <summary>The next tick from the buffer (window's stepping, as BattleSim.Step).</summary>
    public void Step()
    {
        lock (_q)
        {
            _vhn = 0; _vmn = 0; lock (_earthGate) LeadingPages(); // v0.3.1 (v031-regroup): moves cleared once per Step; One() appends each frame's
            var buffered = Buffered(); var tickMs = 1000.0 / ISimView.TicksPerSecond;
            if (_frames.Count == 0) { _priming = true; return; } // dry: time stands still until the buffer is filled again
            if (_priming) { if (buffered * tickMs < M.BufferMs) return; _priming = false; }
            var steps = buffered * tickMs > M.BufferMostMs ? 2 : 1;
            for (var s = 0; s < steps && _frames.Count > 0; s++) { lock (_earthGate) { LeadingPages(); One(); } }
            Count();
        }
    }

    /// <summary>A fast step is never asked online (1x only): one step.</summary>
    public int Run(int ticks, out string why) { why = ""; Step(); return 1; }

    private int Buffered() { var n = 0; foreach (var f in _frames) if (!f.IsPages) n += f.Ticks; return n - _sub; }

    private void Count()
    {
        int men = 0, bugs = 0, down = 0; for (var i = 0; i < _vn; i++) { ref readonly var b = ref _vb[i]; if (b.Act == Act.Dead) continue; if (b.Side == Side.Humans) { men++; if (b.Act == Act.Wounded) down++; } else if (b.Side == Side.Bugs) bugs++; }
        Tally.Men = men; Tally.Bugs = bugs; Tally.Down = down;
    }

    public override void Dispose() { base.Dispose(); }
}
