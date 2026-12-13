using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Net;

/// <summary>
/// v0.3: the host's end of an online war (plan 2.4). It is the war's far seat (BattleSim.Online), takes the guest's orders, steering and questions from the pipe and gives them
/// through GiveAs, SteerAs and the side asks; after each step it makes the guest's frame from FarShown, the ground record and the panel lists (ViewFrom), Brotli-packed, and sends
/// it at online.json match.framesPerSecond; it keeps the shared pause, the chat, the drop and rejoin (PersonLeft, PersonBack), the end and Again.
/// The window (mp-warwin) calls BeforeStep and AfterStep around every step, on the stepping thread, and Frame once a frame on the window thread.
/// Threads: MayStep, BeforeStep and AfterStep run on the stepping thread between steps (the host's clock loop) and are the only members that touch the war; Frame and the
/// IMatchLink members run on the window thread and touch only the link. Both read the pipe (under the link's lock).
/// </summary>
public sealed class NetHost : MatchLink, IOnlineSeat
{
    private enum Guest : byte { Away, Hello, Ready, Live }

    /// <summary>Becomes the war's far seat at once (war.Online = this). Call between steps, before the first one.</summary>
    public NetHost(BattleSim war, OnlineStart start) : base(start)
    {
        War = war; Far = Wire.Other(start.Side); war.Online = this; _ground = new GroundSender(war, M); _fresh = !start.Resume && war.Tick == 0; _waitSince = Clock;
        _frameTicks = Math.Clamp(M.TicksPerFrame, 1, 20); _cap = Math.Clamp(M.SendQueueFrames, 1, 1000); _askBudget = AskCache.PerSecond(M);
        _asks = new AskHost(war, Far) { OwnGroup = g => _own.Contains(g), SeenBody = Seen, KnownBuilding = n => _known.Contains(n), StripTurn = () => Spend(ref _stripAskTokens, ref _stripAskAt, M.StripsPerSecond) /* v0310-strip */ };
        var most = Math.Max(64, (war.FarShown?.Bodies.Length ?? 0) + 64); _cur = new BodyView[most]; _curKey = new int[most]; _curGroup = new int[most];
        _held = new BodyView[most]; _heldGroup = new int[most]; _next = new BodyView[most]; _nextGroup = new int[most];
    }

    public BattleSim War { get; }
    /// <summary>The guest's side.</summary>
    public Side Far { get; }

    private readonly GroundSender _ground; private readonly AskHost _asks; private readonly int _frameTicks, _cap; private readonly bool _fresh;
    private Guest _guest; private bool _begun, _needFull = true, _ringOk, _leftPending, _backPending, _stepping, _wantFirst; private readonly double _waitSince; private List<(int X, int Z, ulong Hash)>? _ready;
    private readonly List<(int X, int Z, ulong Hash)> _checkIn = new(64); private readonly HashSet<(int X, int Z)> _checkKeys = []; private int _checksOpen; private bool _checkInFrame; private double _lastFirst = -1e9;
    private readonly Queue<OrderFrame> _ordersIn = new(64); private SteerFrame? _steerIn; private readonly Queue<byte[]> _asksIn = new(64);
    private double _orderTokens, _orderAt, _askTokens, _askAt, _stripAskTokens, _stripAskAt, _stripTokens, _stripAt; private readonly int _askBudget; private long _endTick; private double _tooBigSaid = -1e9;
    private float _camX, _camZ, _camWide = 1e6f; private long _frameNo, _sentTick = -1; private int _ticks;
    private readonly HashSet<int> _own = [], _known = [];

    /// <summary>The host's own link dropped after it had been open: the guest can't give orders now, so the war holds until it is back (review 4).</summary>
    private bool LinkLost => Pipe.State is PipeState.Down or PipeState.Connecting && Pipe.Opened > 0;

    /// <summary>Whether the war may step now: false while paused, while waiting for the guest to be ready, while the host's own link is lost, and once it is over. The host's
    /// clock loop asks before each step; between steps it also does what the link must do with the war while it stands still (the start, pages, a pause). Asked while a step
    /// runs (between BeforeStep and AfterStep, from another thread), it only answers.</summary>
    public bool MayStep { get { Pump(); lock (Gate) { if (!_stepping) WarWork(); return _begun && !IsOver && Paused == Side.Nobody && !LinkLost; } } }

    /// <summary>Stepping thread, right before a step: the guest's waiting orders (at most match.ordersPerSecond, the rest wait for the next step) and steering go in
    /// (GiveAs, SteerAs), their answers are queued.</summary>
    public void BeforeStep()
    {
        Pump();
        lock (Gate)
        {
            WarWork();
            if (IsOver) { _ordersIn.Clear(); _steerIn = null; }
            else
            {
                while (_ordersIn.Count > 0 && (_ordersIn.Peek().Order.Kind != OrderKind.StripDraw || Spend(ref _stripTokens, ref _stripAt, M.StripsPerSecond)) /* v0310-strip: dear; it waits its turn, and what was ordered after it */ && Spend(ref _orderTokens, ref _orderAt, M.OrdersPerSecond)) Give(_ordersIn.Dequeue());
                if (_steerIn is { } s)
                {
                    _steerIn = null;
                    try { War.SteerAs(Far, s.Steer); } catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidOperationException or NullReferenceException) { GameLog.Say(Area.Orders, $"Online steering refused: {e.Message}"); }
                }
            }
            _stepping = true;
        }
    }

    /// <summary>Stepping thread, right after a step: this tick's view is taken; every match.ticksPerFrame ticks a frame is made and sent.</summary>
    public void AfterStep()
    {
        lock (Gate)
        {
            _stepping = false;
            if (War.FarShown is { } fs && _guest == Guest.Live) foreach (ref readonly var h in fs.HappeningsNow) { if (_hapN == _hap.Length) break; _hap[_hapN] = h; _hapTick[_hapN++] = (byte)Math.Min(_ticks, 254); }
            if (_guest == Guest.Live) _movN += ((ISimView)War).CopyMoved(_mov.AsSpan(_movN)); // v0.3.1 (protocol 2): bodies moved to another place this tick (v031-regroup)
            _ticks++; RulesEnd();
            if (_ticks >= _frameTicks)
            {
                if (_guest == Guest.Live) { if (TrySendFrame(_needFull, pagesFollow: false)) _ground.SendPages(Pipe, Clock); }
                else { _ticks = 0; _hapN = 0; _movN = 0; }
                if (_ticks > LinkLimits.StaleTicks) { _ticks = 0; _hapN = 0; _movN = 0; _needFull = true; } // a link that takes nothing for ten seconds: start again with a full frame
            }
            WarWork();
        }
    }

    /// <summary>A bucket of <paramref name="perSecond"/> a second holding at most a quarter second's worth: true (and one spent) when one may go now. In any five seconds (the
    /// server's window) at most 5.25 x perSecond go, so the host's answers stay under match.framesPerSecondMost.</summary>
    private static bool Spend(ref double tokens, ref double at, int perSecond)
    {
        var now = Clock; var rate = Math.Max(1, perSecond); tokens = Math.Min(Math.Max(1, rate / 4.0), tokens + Math.Max(0, now - at) * rate); at = now;
        if (tokens < 1) return false; tokens--; return true;
    }

    /// <summary>Window thread, once a frame: messages from the pipe that aren't orders (hello, ready, ack, asks, pause, chat, gone, back, again), timers (pause, rejoin), lines.</summary>
    public void Frame(double now) => Pump();

    public override MatchState State
    {
        get
        {
            lock (Gate)
            {
                if (IsOver) return MatchState.Over; if (Pipe.State is PipeState.Down or PipeState.Connecting && Pipe.Opened > 0) return MatchState.LinkLost; if (OtherGone) return MatchState.TheyAreGone;
                if (!_begun) return MatchState.Waiting; return Paused != Side.Nobody ? MatchState.Paused : MatchState.Playing;
            }
        }
    }

    public override bool WishPause(bool pause) { lock (Gate) return Wish(Start.Side, pause); }

    public override void Leave()
    {
        lock (Gate) { if (!IsOver) { Finish(Far, EndWhy.Left); FrameWriter.Leave(Small); SendSmall(Small); } CloseSoon("left"); }
    }

    // ---- The pipe (under Gate)

    protected override void Connected()
    {
        FrameWriter.Hello(Small, new HelloFrame(Wire.Protocol, GameVersion.Build, Wire.DataHash(), SeatRole.Host, Start.Me, War.Tick)); SendSmall(Small);
        _guest = Guest.Away; _needFull = true; // after our own reconnect the guest says Hello again and catches up
        if (IsOver) SendEnd(); // the war ended while our link was down: the guest and the server hear it now (review 2)
    }

    protected override void TookHello(in HelloFrame h)
    {
        if (IsOver) { SendEnd(); return; } // a guest back after the end gets the End again (review 2)
        var first = !_saidResume; _guest = Guest.Hello; _needFull = true; _ready = null; _wantFirst = true; _checksOpen = 0; _checkIn.Clear(); _checkKeys.Clear(); _ground.FirstReady = true;
        if (!_begun && h.LastTick < 0) { _ground.Begin(); _ringOk = false; } else _ringOk = h.LastTick >= 0 && _ground.Rejoin(h.LastTick);
        if (Start.Resume && first) { _saidResume = true; FrameWriter.Resume(Small, new ResumeFrame(War.Tick)); SendSmall(Small); }
    }

    private void SendEnd() { if (Pipe.State != PipeState.Open) return; FrameWriter.End(Small, new EndFrame(WinnerSide, Why, _endTick)); SendSmall(Small); }
    private bool _saidResume;

    protected override void TookGone(bool final)
    {
        if (IsOver) return;
        if (final) { OtherClosed = true; if (_begun) Finish(Start.Side, EndWhy.NotBack); else Finish(Side.Nobody, EndWhy.Closed); return; }
        if (!OtherGone) { OtherGone = true; GoneUntil = Clock + Math.Max(1, M.RejoinSeconds); if (_begun) _leftPending = true; }
        _guest = Guest.Away;
    }

    protected override void TookBack() { if (!OtherGone) return; OtherGone = false; if (_begun) _backPending = true; }

    protected override void Mismatch() { EndWords = "files"; Finish(Side.Nobody, EndWhy.Closed); }

    protected override void Take(FrameKind kind, PackR r)
    {
        switch (kind)
        {
            case FrameKind.Ready:
                {
                    // Taken only when one is due (review 6): the whole ground once after each Hello, else one answer per check sent, only as many pages as a check names, each once.
                    if (_wantFirst) { _ready = GroundTaker.ReadReady(r, Wire.MostReadyPages); _wantFirst = false; }
                    else if (_checksOpen > 0)
                    {
                        _checksOpen--; var most = Math.Clamp(M.CheckPages, 1, 4096);
                        foreach (var p in GroundTaker.ReadReady(r, most)) if (_checkIn.Count < 2 * most && _checkKeys.Add((p.X, p.Z))) _checkIn.Add(p);
                    }
                    break;
                }
            case FrameKind.Ack:
                {
                    var a = FrameReader.Ack(r); _camX = a.CameraX; _camZ = a.CameraZ; _camWide = a.CameraWide;
                    if (a.Tick < 0) _needFull = true; else if (_guest == Guest.Live && !_begun && !IsOver) { _begun = true; GameLog.Say(Area.Game, "Online: the guest is ready; the war begins."); }
                    break;
                }
            // Orders wait in turn and go in at most match.ordersPerSecond (BeforeStep), so a burst that crossed the network bunched up is late, never lost (review 11); only a
            // flood past LinkLimits.OrdersWaiting is dropped. Steering keeps only the newest. Questions past one second's budget are dropped: the guest asks again (review 5).
            case FrameKind.Order: { var o = FrameReader.Order(r); if (!IsOver && _ordersIn.Count < LinkLimits.OrdersWaiting) _ordersIn.Enqueue(o); break; }
            case FrameKind.Steer: { var s = FrameReader.Steer(r); if (!IsOver) _steerIn = s; break; }
            case FrameKind.Ask: { if (_asksIn.Count < _askBudget) _asksIn.Enqueue(r.Bytes(r.Left).ToArray()); break; }
            case FrameKind.PauseWish: Wish(Far, FrameReader.PauseWish(r).Pause); break;
            case FrameKind.Leave: if (!IsOver) Finish(Start.Side, EndWhy.Left); break;
            default: break; // kinds the host never takes are dropped
        }
    }

    protected override void Timers(double now)
    {
        if (Paused != Side.Nobody && now >= PauseUntil) { Paused = Side.Nobody; SendPause(); }
        if (OtherGone && !OtherClosed && now >= GoneUntil && !IsOver) TookGone(true);
        if (!_begun && !IsOver && now - _waitSince > Math.Max(5, M.ReadySeconds)) Finish(Side.Nobody, EndWhy.Closed);
        if (Pipe.State == PipeState.Closed && !IsOver) { EndWords = "lost"; Finish(Side.Nobody, EndWhy.Closed); }
    }

    protected override void Finish(Side winner, EndWhy why)
    {
        if (IsOver) return; base.Finish(winner, why); _endTick = War.Tick; GameLog.Say(Area.Game, $"Online war over: {winner} won ({why}).");
        SendEnd(); // a link that is down now hears it when it is back (Connected, TookHello)
    }

    private bool Wish(Side side, bool pause)
    {
        if (IsOver || !_begun) return false;
        if (pause)
        {
            if (Paused != Side.Nobody) return false;
            if (side == Side.Humans) { if (HumansPauses <= 0) return false; HumansPauses--; } else { if (BugsPauses <= 0) return false; BugsPauses--; }
            Paused = side; PauseUntil = Clock + Math.Clamp(O.Pause.Seconds, 1, 3600);
        }
        else { if (Paused == Side.Nobody) return false; Paused = Side.Nobody; }
        SendPause(); return true;
    }

    private void SendPause()
    {
        FrameWriter.Pause(Small, new PauseFrame(Paused != Side.Nobody, Paused, Paused == Side.Nobody ? 0 : (float)Math.Max(0, PauseUntil - Clock), (byte)Math.Clamp(HumansPauses, 0, 255), (byte)Math.Clamp(BugsPauses, 0, 255)));
        SendSmall(Small);
    }

    // ---- With the war (stepping thread, between steps, under Gate)

    /// <summary>What the link does with the war between steps: the computer taking or giving back the guest's side, the guest's Ready, its questions, and the start: pages, then the
    /// first full frame (before the war has begun), or a full frame and then pages (a rejoin in a war that goes on).</summary>
    private void WarWork()
    {
        if (_leftPending) { _leftPending = false; try { War.PersonLeft(Far); } catch (Exception e) when (e is InvalidOperationException or ArgumentException or IndexOutOfRangeException) { GameLog.Say(Area.Game, $"Online: the computer could not take the guest's side: {e.Message}"); } }
        if (_backPending) { _backPending = false; try { War.PersonBack(Far); } catch (Exception e) when (e is InvalidOperationException or ArgumentException or IndexOutOfRangeException) { GameLog.Say(Area.Game, $"Online: the guest's side could not be given back: {e.Message}"); } }
        // The whole ground's Ready hashes every page of ours: at most once every LinkLimits.FirstReadySeconds (a later one waits its turn), so Hellos can't keep the host hashing.
        if (_ready is { } ready && Clock - _lastFirst >= LinkLimits.FirstReadySeconds)
        {
            _ready = null; _lastFirst = Clock;
            if (!(_fresh && !_begun) && _ringOk) _ground.FirstReady = false; // the record still holds what the guest missed: the frames mend its ground
            else { War.ViewFrom(Far); try { _ground.First(ready, _fresh && !_begun, War); } finally { War.ViewFrom(Side.Nobody); } }
            if (_guest == Guest.Hello) _guest = Guest.Ready;
        }
        if (_checkIn.Count > 0)
        {
            if (!_ground.FirstReady) { War.ViewFrom(Far); try { _ground.Answered(_checkIn, War); } finally { War.ViewFrom(Side.Nobody); } }
            _checkIn.Clear(); _checkKeys.Clear();
        }
        if (_asksIn.Count > 0) Answers();
        if (_guest == Guest.Ready && Pipe.State == PipeState.Open)
        {
            if (!_begun) { _ground.SendPages(Pipe, Clock); if (!_ground.Sending && TrySendFrame(true, pagesFollow: false)) Live(); }
            else if (TrySendFrame(true, pagesFollow: _ground.Sending)) { Live(); _ground.SendPages(Pipe, Clock); }
        }
        else if (_guest == Guest.Live && (!_begun || Paused != Side.Nobody)) _ground.SendPages(Pipe, Clock); // standing still: the pages still go (the frames so far hold every change)
    }

    private void Live() { _guest = Guest.Live; SendPause(); }

    private void Give(in OrderFrame o)
    {
        bool passed; try { passed = War.GiveAs(Far, o.Order); }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidOperationException or NullReferenceException or KeyNotFoundException) { GameLog.Say(Area.Orders, $"An online order was refused: {e.Message}"); passed = false; }
        IWar w = War; IBugWar b = War; ICommanded c = War; Span<int> made = stackalloc int[64], joined = stackalloc int[64];
        var nm = Math.Clamp(c.CopyMade(made), 0, 64); var nj = Math.Clamp(c.CopyJoined(joined), 0, 64);
        FrameWriter.Answer(Small, new AnswerFrame(o.Seq, passed, b.BugWhy ?? "", w.FetchWhy ?? "", c.DetachWhy ?? "", made[..nm].ToArray(), joined[..nj].ToArray(), null)); SendSmall(Small);
    }

    private void Answers()
    {
        War.ViewFrom(Far);
        try
        {
            while (_asksIn.Count > 0 && Spend(ref _askTokens, ref _askAt, _askBudget))
            {
                var a = _asksIn.Dequeue(); var r = new PackR(a, 0, a.Length); try { if (_asks.Answer(r, _reply)) SendSmall(_reply); } catch (BrokenFrame) { Broken(); }
            }
        }
        finally { War.ViewFrom(Side.Nobody); }
    }

    private void RulesEnd()
    {
        if (IsOver) return; var end = War.End; if (end == BattleEnd.None) return;
        Finish(end is BattleEnd.Won or BattleEnd.SaidWon or BattleEnd.NoBugs or BattleEnd.BugsGoHome ? Side.Humans : Side.Bugs, EndWhy.Won);
    }

    private bool Seen(int body)
    {
        var lo = 0; var hi = _heldN - 1; while (lo <= hi) { var mid = (lo + hi) >> 1; var id = _held[mid].Id; if (id == body) return true; if (id < body) lo = mid + 1; else hi = mid - 1; } return false;
    }

    // ---- The frame (docs/ONLINE.md 7.1)

    private readonly PackW _fw = new(1 << 20), _part = new(1 << 18), _part2 = new(1 << 18), _scratch = new(1 << 16), _reply = new(1 << 14); private readonly Squeeze _squeeze = new(); private byte[] _msg = new byte[1 << 16];
    private readonly Happening[] _hap = new Happening[Wire.MostHappenings]; private readonly byte[] _hapTick = new byte[Wire.MostHappenings]; private int _hapN;
    /// <summary>v0.3.1 (protocol 2): bodies that moved to another place in the list in this frame's ticks (Sec.Moved).</summary>
    private readonly Moved[] _mov = new Moved[Wire.MostListItems]; private int _movN;
    private BodyView[] _cur, _held, _next; private int[] _curKey, _curGroup, _heldGroup, _nextGroup; private int _heldN, _nextN;
    private PlaceView[] _heldP = new PlaceView[Wire.MostPlaces], _nextP = new PlaceView[Wire.MostPlaces]; private readonly PlaceView[] _curP = new PlaceView[Wire.MostPlaces]; private readonly int[] _curPKey = new int[Wire.MostPlaces]; private int _heldPN, _nextPN;
    private readonly byte[] _seenSent = new byte[IWar.SeenSide * IWar.SeenSide], _seenNext = new byte[IWar.SeenSide * IWar.SeenSide]; private int _seenVersion = int.MinValue, _seenVersionNext;
    private byte[] _watchedSent = [], _watchedNext = []; private int _watchedVersion = int.MinValue, _watchedVersionNext, _watchedSide = -1, _watchedSideNext; private bool _fogSeen, _fogWatched;
    private readonly byte[]?[] _panelSent = new byte[64][]; private readonly int[] _panelLen = new int[64]; private readonly List<(byte Id, int At, int Length)> _panelNew = new(64); private readonly List<byte> _panelLeft = new(64); private double _lastPanels = -1e9;
    private readonly RoundView[] _rounds = new RoundView[Wire.MostListItems];

    /// <summary>Makes and sends one frame. Full: everything, the guest starts afresh from it; pagesFollow: tells the guest pages are on their way (it shows "Catching up").
    /// False: not sent now (the link is down, or match.sendQueueFrames frames still wait: the next frame then covers the ticks of this one, skipping ahead).</summary>
    private bool TrySendFrame(bool full, bool pagesFollow)
    {
        if (Pipe.State != PipeState.Open) { _needFull = true; return false; }
        if (!full && Pipe.Waiting >= _cap) return false;
        EnsureRoom(); var now = Clock; var panels = full || now - _lastPanels >= 1.0 / Math.Clamp(M.PanelsPerSecond, 0.1f, 60); var most = Math.Max(65536, M.FrameMostBytes - 64);
        var mark = _ground.Save(); var length = Build(full, pagesFollow, panels, int.MaxValue, now);
        // Over the server's limit (it would close our link, and the rejoin would ask for the same frame): again with only as many panel lists, in order, as fit in half of it
        // unpacked (the rest go in the next frames); still over: this frame isn't sent, and the next is tried (review 9).
        if (length > most && panels) { _ground.Restore(mark); length = Build(full, pagesFollow, true, most / 2, now); }
        if (length > most)
        {
            _ground.Restore(mark); _needFull |= full;
            if (now - _tooBigSaid > 60) { _tooBigSaid = now; GameLog.Say(Area.Game, $"Online: a frame of {length} bytes is over match.frameMostBytes; it waits."); }
            return false;
        }
        if (!Pipe.Send(_msg.AsSpan(0, length))) { _ground.Restore(mark); _needFull = true; return false; }
        Commit(panels, full, now); _sentTick = War.Tick; _frameNo++; _ticks = 0; _hapN = 0; _movN = 0; if (full) _needFull = false; Measure(length, now);
        if (_checkInFrame) _checksOpen = Math.Min(_checksOpen + 1, LinkLimits.ChecksOpen);
        return true;
    }

    // ---- v0.3.1 (v031-bugmove, plan 03 section 4): what the frames weigh. Dashing, swerving bugs send more per body; the host says once a minute how much, so the owner's two-PC
    // try can report it after a big attack. No wire change.
    private long _sizeSum; private int _sizeN, _sizeMost; private double _sizeSaid = -1;
    private void Measure(int length, double now)
    {
        _sizeSum += length; _sizeN++; _sizeMost = Math.Max(_sizeMost, length); if (_sizeSaid < 0) { _sizeSaid = now; return; } if (now - _sizeSaid < 60) return;
        GameLog.Say(Area.Game, $"Online: {_sizeN} frames sent in the last minute, {_sizeSum / Math.Max(1, _sizeN)} bytes each on average, the largest {_sizeMost} bytes (packed)."); _sizeSaid = now; _sizeSum = 0; _sizeN = 0; _sizeMost = 0;
    }

    /// <summary>The body buffers follow the far side's view's size (made once; grown only if a loaded war's view is larger).</summary>
    private void EnsureRoom()
    {
        var need = (War.FarShown?.Bodies.Length ?? 0) + 64; if (_cur.Length >= need) return;
        Array.Resize(ref _cur, need); Array.Resize(ref _curKey, need); Array.Resize(ref _curGroup, need); Array.Resize(ref _held, need); Array.Resize(ref _heldGroup, need); Array.Resize(ref _next, need); Array.Resize(ref _nextGroup, need);
    }

    /// <summary>Builds the frame into _msg; returns its length (kind, flags and the packed body).</summary>
    private int Build(bool full, bool pagesFollow, bool panels, int panelBytes, double now)
    {
        var w = _fw; w.Clear(); var tick = War.Tick; w.I64(tick); w.U8((byte)Math.Clamp(_ticks, 1, 255)); w.U8(full ? pagesFollow ? (byte)2 : (byte)1 : (byte)0); w.I64(full ? -1 : _sentTick);
        War.ViewFrom(Far);
        try
        {
            Bodies(w, full, tick); Places(w, full); Happenings(w); Rounds(w); Aircraft(w); MovedList(w); Fog(w, full); _panelNew.Clear(); _panelLeft.Clear(); if (panels) Panels(w, full, panelBytes);
            w.U8(Sec.Steer); var at = w.BeginLength(); w.One(War.SteeringOf(Far)); w.EndLength(at);
            w.U8(Sec.Ground); at = w.BeginLength(); _ground.Ops(w, tick); w.EndLength(at);
            _checkInFrame = _ground.Check(w, Sec.Check, now, War);
        }
        finally { War.ViewFrom(Side.Nobody); }
        var packed = _squeeze.Pack(w.Written); if (_msg.Length < packed.Length + 2) _msg = new byte[Math.Max(packed.Length + 2, _msg.Length * 2)];
        _msg[0] = (byte)FrameKind.Frame; _msg[1] = (byte)FrameFlags.Brotli; packed.CopyTo(_msg.AsSpan(2)); return packed.Length + 2;
    }

    /// <summary>The frame went: what it held becomes what the guest holds. Panel lists left out for size go in the next frames (after a full frame, every one left out).</summary>
    private void Commit(bool panels, bool full, double now)
    {
        (_held, _next) = (_next, _held); (_heldGroup, _nextGroup) = (_nextGroup, _heldGroup); _heldN = _nextN;
        (_heldP, _nextP) = (_nextP, _heldP); _heldPN = _nextPN;
        if (_fogSeen) { _seenNext.CopyTo(_seenSent, 0); _seenVersion = _seenVersionNext; }
        if (_fogWatched) { if (_watchedSent.Length != _watchedNext.Length) _watchedSent = new byte[_watchedNext.Length]; _watchedNext.CopyTo(_watchedSent, 0); _watchedVersion = _watchedVersionNext; _watchedSide = _watchedSideNext; }
        if (!panels) return; _lastPanels = _panelLeft.Count > 0 ? -1e9 : now;
        foreach (var (id, at, len) in _panelNew) { var keep = _panelSent[id]; if (keep is null || keep.Length < len) _panelSent[id] = keep = new byte[Math.Max(64, len)]; _fw.Buffer.AsSpan(at, len).CopyTo(keep); _panelLen[id] = len; }
        if (full) foreach (var id in _panelLeft) _panelLen[id] = -1; // a full frame's lists not sent: each differs from "sent" and goes next time
        _own.Clear(); for (var i = 0; i < _groupsN; i++) if (_groups[i].Side == Far) _own.Add(_groups[i].Number);
        _known.Clear(); for (var i = 0; i < _buildingsN; i++) _known.Add(_buildings[i].Number);
    }

    /// <summary>Section Bodies: varint removed, their ids (each a zigzag varint from the one before), varint changed, each a zigzag varint id from the one before, a varint
    /// BodyBits mask and the fields of that mask (BodyWire). Every body the guest holds and that isn't named again has its act's time run on by the frame's seconds.</summary>
    private void Bodies(PackW w, bool full, long tick)
    {
        var fs = War.FarShown; var n = 0;
        if (fs is not null) { var src = fs.BodiesNow; n = Math.Min(src.Length, _cur.Length); for (var i = 0; i < n; i++) { _cur[i] = src[i]; _curKey[i] = src[i].Id; } }
        Array.Sort(_curKey, _cur, 0, n); var k = 0; for (var i = 0; i < n; i++) if (k == 0 || _curKey[i] != _curKey[k - 1]) { _cur[k] = _cur[i]; _curKey[k++] = _curKey[i]; } n = k; // one of each id
        ICommanded c = War; for (var i = 0; i < n; i++) _curGroup[i] = c.GroupOf(_cur[i].Id);
        var dt = full || _sentTick < 0 ? 0 : (tick - _sentTick) / (float)ISimView.TicksPerSecond; var far = Math.Max(50, M.FarMetres) + _camWide / 2; var every = (uint)Math.Max(1, M.FarEvery);
        var gone = _part; gone.Clear(); var changed = _part2; changed.Clear(); int goneN = 0, changedN = 0, lastGone = 0, lastId = 0, h = 0; _nextN = 0;
        for (var i = 0; i < n; i++)
        {
            var id = _curKey[i];
            while (!full && h < _heldN && _held[h].Id < id) { gone.VarI(_held[h].Id - lastGone); lastGone = _held[h].Id; goneN++; h++; }
            BodyBits m; var mirror = default(BodyView); var mg = -1;
            if (!full && h < _heldN && _held[h].Id == id)
            {
                mirror = _held[h]; mg = _heldGroup[h]; h++; mirror.ActTime += dt;
                m = BodyWire.Differ(_cur[i], _curGroup[i], mirror, mg); if (MathF.Abs(_cur[i].ActTime - mirror.ActTime) > 0.05f) m |= BodyBits.ActTime;
                if (m != BodyBits.None && (m & (BodyBits.Ident | BodyBits.Act | BodyBits.Health)) == 0)
                {
                    var dx = (float)(_cur[i].X - _camX); var dz = (float)(_cur[i].Z - _camZ); if (dx * dx + dz * dz > far * far && (_frameNo + (uint)id) % every != 0) m = BodyBits.None; // far from the guest's camera: now and then
                }
            }
            else m = BodyBits.All;
            if (m != BodyBits.None) { changed.VarI(id - lastId); lastId = id; changed.VarU((ulong)m); BodyWire.Write(changed, m, _cur[i], _curGroup[i]); changedN++; BodyWire.Take(ref mirror, ref mg, m, _cur[i], _curGroup[i]); }
            _next[_nextN] = mirror; _nextGroup[_nextN++] = mg;
        }
        while (!full && h < _heldN) { gone.VarI(_held[h].Id - lastGone); lastGone = _held[h].Id; goneN++; h++; }
        w.U8(Sec.Bodies); var at = w.BeginLength(); w.VarU((ulong)goneN); w.Bytes(gone.Written); w.VarU((ulong)changedN); w.Bytes(changed.Written); w.EndLength(at);
    }

    /// <summary>Section Places: varint removed and their ids (zigzag from the one before), varint changed, each a zigzag id from the one before, u8 0 and the whole PlaceView
    /// (Packer; Busy and Full as halves), or u8 1 and Busy, Full as f16 (only those moved).</summary>
    private void Places(PackW w, bool full)
    {
        var src = War.FarShown is { } fs ? fs.PlacesNow : default; var n = Math.Min(src.Length, _curP.Length);
        for (var i = 0; i < n; i++) { _curP[i] = src[i]; _curP[i].Busy = BodyWire.Q16(src[i].Busy); _curP[i].Full = BodyWire.Q16(src[i].Full); _curPKey[i] = src[i].Id; }
        Array.Sort(_curPKey, _curP, 0, n); var k = 0; for (var i = 0; i < n; i++) if (k == 0 || _curPKey[i] != _curPKey[k - 1]) { _curP[k] = _curP[i]; _curPKey[k++] = _curPKey[i]; } n = k;
        var gone = _part; gone.Clear(); var changed = _part2; changed.Clear(); int goneN = 0, changedN = 0, lastGone = 0, lastId = 0, h = 0; _nextPN = 0;
        for (var i = 0; i < n; i++)
        {
            var id = _curPKey[i]; while (!full && h < _heldPN && _heldP[h].Id < id) { gone.VarI(_heldP[h].Id - lastGone); lastGone = _heldP[h].Id; goneN++; h++; }
            var p = _curP[i];
            if (!full && h < _heldPN && _heldP[h].Id == id)
            {
                var was = _heldP[h++];
                if (p.Version == was.Version)
                {
                    if (p.Busy != was.Busy || p.Full != was.Full) { changed.VarI(id - lastId); lastId = id; changed.U8(1); changed.F16(p.Busy); changed.F16(p.Full); changedN++; was.Busy = p.Busy; was.Full = p.Full; }
                    _nextP[_nextPN++] = was; continue;
                }
            }
            changed.VarI(id - lastId); lastId = id; changed.U8(0); changed.One(p); changedN++; _nextP[_nextPN++] = p;
        }
        while (!full && h < _heldPN) { gone.VarI(_heldP[h].Id - lastGone); lastGone = _heldP[h].Id; goneN++; h++; }
        w.U8(Sec.Places); var at = w.BeginLength(); w.VarU((ulong)goneN); w.Bytes(gone.Written); w.VarU((ulong)changedN); w.Bytes(changed.Written); w.EndLength(at);
    }

    /// <summary>v0.3.1 (protocol 2). Section Moved: a packer list of Moved (Was, Now), the bodies that moved to another place in the frame's ticks, oldest first.</summary>
    private void MovedList(PackW w) { w.U8(Sec.Moved); var at = w.BeginLength(); w.List<Moved>(_mov.AsSpan(0, _movN)); w.EndLength(at); }

    /// <summary>Section Happenings: varint n, n x (u8 tick within the frame, 0 the first; the Happening by the packer).</summary>
    private void Happenings(PackW w)
    {
        w.U8(Sec.Happenings); var at = w.BeginLength(); w.VarU((ulong)_hapN); for (var i = 0; i < _hapN; i++) { w.U8(_hapTick[i]); w.One(_hap[i]); } w.EndLength(at);
    }

    /// <summary>Section Rounds: the rounds in the air the guest's side sees (a packer list of RoundView): its own, and the other side's whose muzzle or burst it watches now
    /// (review 1). A round's whole arc is sent, as a watched part of a known arc gives its muzzle anyway; a round whose ends are both hidden is never sent.</summary>
    private void Rounds(PackW w)
    {
        ISimView v = War; IWar fog = War; var got = Math.Clamp(v.CopyRounds(_rounds), 0, _rounds.Length); var n = 0;
        for (var i = 0; i < got; i++)
        {
            ref readonly var r = ref _rounds[i];
            if (r.Side == Far || fog.WatchedAt((float)r.FromX, (float)r.FromZ) || fog.WatchedAt((float)r.ToX, (float)r.ToZ)) _rounds[n++] = r;
        }
        w.U8(Sec.Rounds); var at = w.BeginLength(); w.List<RoundView>(_rounds.AsSpan(0, n)); w.EndLength(at);
    }

    /// <summary>v0.3.10 (protocol 9; contract): section Craft: our aircraft, all of them for the ship's guest; for a bug guest those the rules show him (CraftOut, through the bugs' eyes: how far, and nothing of what is aboard or what it was told). Left out when there is none.</summary>
    private void Aircraft(PackW w)
    {
        IWar v = War; var n = Fit(v.CopyCraft(_craft), _craft.Length);
        if (n == 0) return; w.U8(Sec.Craft); var at = w.BeginLength(); w.List<CraftView>(_craft.AsSpan(0, n)); w.EndLength(at);
    }

    /// <summary>Section Fog: u8 parts; part 0 (Seen): i32 version, u32 n, n bytes XOR the last sent (a full frame: XOR nothing); part 1 (Watched): u16 side, f32 square, i32 version,
    /// u32 n, n bytes XOR the last sent (XOR nothing in a full frame or when the side changed).</summary>
    private void Fog(PackW w, bool full)
    {
        IWar v = War; _fogSeen = _fogWatched = false; var seen = v.Seen; var watched = v.Watched; var side = v.WatchedSide;
        var doSeen = seen.Length == _seenSent.Length && (full || v.SeenVersion != _seenVersion);
        var doWatched = watched.Length > 0 && side is > 0 and <= 4096 && watched.Length == side * side && (full || v.WatchedVersion != _watchedVersion || side != _watchedSide);
        w.U8(Sec.Fog); var at = w.BeginLength(); w.U8((byte)((doSeen ? 1 : 0) + (doWatched ? 1 : 0)));
        if (doSeen)
        {
            w.U8(0); w.I32(v.SeenVersion); w.U32((uint)seen.Length); seen.CopyTo(_seenNext); for (var i = 0; i < seen.Length; i++) w.U8((byte)(seen[i] ^ (full ? 0 : _seenSent[i])));
            _seenVersionNext = v.SeenVersion; _fogSeen = true;
        }
        if (doWatched)
        {
            var same = !full && side == _watchedSide && _watchedSent.Length == watched.Length; if (_watchedNext.Length != watched.Length) _watchedNext = new byte[watched.Length]; watched.CopyTo(_watchedNext);
            w.U8(1); w.U16((ushort)side); w.F32(v.WatchedSquare); w.I32(v.WatchedVersion); w.U32((uint)watched.Length); for (var i = 0; i < watched.Length; i++) w.U8((byte)(watched[i] ^ (same ? _watchedSent[i] : 0)));
            _watchedVersionNext = v.WatchedVersion; _watchedSideNext = side; _fogWatched = true;
        }
        w.EndLength(at);
    }

    // ---- Panel lists (the guest's side, through its eyes; ViewFrom(far) is held)

    private readonly BuildingNow[] _buildings = new BuildingNow[IWar.MostBuildings + 64]; private int _buildingsN; private readonly GroupInfo[] _groups = new GroupInfo[Wire.MostListItems]; private int _groupsN;
    private readonly StoreNow[] _stores = new StoreNow[64]; private readonly QueueNow[] _queue = new QueueNow[64]; private readonly StockNow[] _stocks = new StockNow[64];
    private readonly LineNow[] _lines = new LineNow[Wire.MostListItems]; private readonly Vector2[] _v2 = new Vector2[Wire.MostListItems]; private readonly LinkNow[] _links = new LinkNow[Wire.MostListItems];
    private readonly PatchNow[] _patches = new PatchNow[Wire.MostListItems]; private readonly KnownBugs[] _knownBugs = new KnownBugs[Wire.MostListItems]; private readonly AideLineNow[] _aide = new AideLineNow[Wire.MostListItems];
    private readonly KitInfo[] _kits = new KitInfo[256]; private readonly TremorView[] _tremors = new TremorView[Wire.MostListItems]; private readonly int[] _ints = new int[Wire.MostListItems];
    private readonly HeaveView[] _heaves = new HeaveView[Wire.MostListItems]; private readonly WreckView[] _wrecks = new WreckView[Wire.MostListItems]; private readonly (float X, float Z, float R)[] _circles = new (float, float, float)[Wire.MostListItems];
    private readonly Vector3[] _v3 = new Vector3[Wire.MostListItems]; private readonly LiftNow[] _lifts = new LiftNow[Wire.MostListItems]; private readonly LightView[] _lights = new LightView[Wire.MostListItems];
    private readonly PieceView[] _pieces = new PieceView[Wire.MostListItems]; private readonly GroundView[] _groundItems = new GroundView[Wire.MostListItems]; private readonly VehicleNow[] _vehicles = new VehicleNow[Wire.MostListItems];
    private readonly HeardDot[] _heard = new HeardDot[Wire.MostListItems]; private readonly NestNow[] _nests = new NestNow[Wire.MostListItems]; private readonly PlaceNow[] _bugPlaces = new PlaceNow[Wire.MostListItems];
    private readonly LessonNow[] _lessons = new LessonNow[Wire.MostListItems]; private readonly ShellPick[] _shells = new ShellPick[256]; private readonly Order[] _queued = new Order[256]; private readonly PostGuess[] _going = new PostGuess[1024];
    private readonly CallNow[] _calls = new CallNow[16]; private readonly CallInfo[] _callInfos = new CallInfo[32]; private readonly KitLeftNow[] _crateKits = new KitLeftNow[64]; private readonly FlareView[] _flares = new FlareView[64]; // v0.3.2 (contract)
    private readonly TremorView[] _cracks = new TremorView[64]; // v0.3.3 (contract; v033-pit): at most hive.json lych.most (12) are settled at once; 64 is room
    private readonly MountView[] _mounts = new MountView[Wire.MostListItems], _mountsSeen = new MountView[Wire.MostListItems]; private readonly SkyRingNow[] _skyRings = new SkyRingNow[64]; // v0.3.4 (contract): the gun mounts; the bug side's sky rings (at most 32)
    private readonly StretcherView[] _stretchers = new StretcherView[256]; // v0.3.9 (contract two; v039-medics)
    private readonly CraftView[] _craft = new CraftView[64]; private readonly StripNow[] _strips = new StripNow[16] /* v0310-strip: the bugs' eyes also get strips that are gone, as they last saw them */; private readonly HangarNow[] _hangars = new HangarNow[32]; private readonly AskNow[] _askNow = new AskNow[1]; private readonly BurntWood[] _burntWoods = new BurntWood[1024]; private readonly RocketMarkNow[] _rocketMarks = new RocketMarkNow[16]; // v0.3.10 (contract): as long as the rules' lists

    /// <summary>Section Panels: the lists that changed (all in a full frame), in order, while they fit in <paramref name="most"/> bytes (the first always goes); the rest wait.</summary>
    private void Panels(PackW w, bool full, int most)
    {
        w.U8(Sec.Panels); var at = w.BeginLength(); var start = w.Length;
        for (var id = (byte)Panel.Head; id <= (byte)Panel.RocketMarks /* v0.3.10: the last panel */; id++)
        {
            _scratch.Clear(); Gather((Panel)id, _scratch); var bytes = _scratch.Written;
            if (!full && _panelSent[id] is { } was && _panelLen[id] == bytes.Length && bytes.SequenceEqual(was.AsSpan(0, bytes.Length))) continue;
            if (_panelNew.Count > 0 && w.Length - start + bytes.Length > most) { _panelLeft.Add(id); continue; }
            w.U8(id); w.U32((uint)bytes.Length); var from = w.Length; w.Bytes(bytes); _panelNew.Add((id, from, bytes.Length));
        }
        w.EndLength(at);
    }

    private static int Fit(int n, int most) => Math.Clamp(n, 0, Math.Min(most, Wire.MostListItems));

    /// <summary>The guest knows this building (this pass's Buildings list, through its eyes).</summary>
    private bool KnownBuilding(int number) { for (var i = 0; i < _buildingsN; i++) if (_buildings[i].Number == number) return _buildings[i].Known; return false; }
    /// <summary>The guest knows a building of the other side standing at this point (within a metre).</summary>
    private bool KnownTheirs(float x, float z)
    {
        for (var i = 0; i < _buildingsN; i++) { ref readonly var b = ref _buildings[i]; if (b.Side != Far && b.Known && MathF.Abs(b.X - x) < 1 && MathF.Abs(b.Z - z) < 1) return true; }
        return false;
    }

    private void Gather(Panel id, PackW s)
    {
        IWar w = War; IBugWar b = War; ICommanded c = War; ISimView v = War;
        switch (id)
        {
            case Panel.Head:
                {
                    var quiet = w.Quiet(out var why); ulong seenKinds = 0; if (Far == Side.Humans) for (var k = 0; k < 64; k++) if (War.KindSeen(k)) seenKinds |= 1UL << k;
                    s.One(new HeadNow(w.AtWar, w.War, w.WorkersGroup, b.BugSummary, b.PsybugCost, quiet, why ?? "", (byte)War.End, w.PostHears, w.InfluenceVersion, seenKinds, War.FirstHousehold, War.PlayedByPerson(Side.Humans), War.PlayedByPerson(Side.Bugs), b.ChrismCost, b.LychCost, w.Ages)); // v0.3.3 (protocol 4): w.Ages answers through the guest's eyes (the host asks Through its side)
                    break;
                }
            case Panel.Names:
                {
                    var kinds = v.Kinds; var n = Math.Min(kinds.Count, Wire.MostListItems); s.VarU((ulong)n); for (var i = 0; i < n; i++) s.One(kinds[i]); s.Strs(v.Items);
                    var goods = Enum.GetValues<Good>(); s.VarU((ulong)goods.Length); foreach (var g in goods) s.Str(w.NameOf(g)); break;
                }
            case Panel.BuildingKinds: { var l = w.BuildingKinds; var n = Math.Min(l.Count, Wire.MostListItems); s.VarU((ulong)n); for (var i = 0; i < n; i++) s.One(l[i]); break; }
            case Panel.Recipes: { var l = w.Recipes; var n = Math.Min(l.Count, Wire.MostListItems); s.VarU((ulong)n); for (var i = 0; i < n; i++) s.One(l[i]); break; }
            case Panel.Makes: { var l = w.Makes; var n = Math.Min(l.Count, Wire.MostListItems); s.VarU((ulong)n); for (var i = 0; i < n; i++) s.One(l[i]); break; }
            case Panel.Buildings: { _buildingsN = Math.Clamp(w.CopyBuildings(_buildings), 0, _buildings.Length); s.VarU((ulong)_buildingsN); for (var i = 0; i < _buildingsN; i++) s.One(_buildings[i]); break; }
            case Panel.Stores:
                {
                    var countAt = s.Length; s.U16(0); var n = 0;
                    for (var i = 0; i < _buildingsN && n < Wire.MostListItems; i++)
                    {
                        if (_buildings[i].Side != Far) continue; var num = _buildings[i].Number; var ns = Fit(w.CopyStore(num, _stores), _stores.Length); var nq = Fit(w.CopyQueue(num, _queue), _queue.Length); if (ns + nq == 0) continue;
                        s.VarI32(num); s.List<StoreNow>(_stores.AsSpan(0, ns)); s.List<QueueNow>(_queue.AsSpan(0, nq)); n++;
                    }
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(s.Buffer.AsSpan(countAt, 2), (ushort)n); break;
                }
            case Panel.Stocks: s.List<StockNow>(_stocks.AsSpan(0, Fit(w.CopyStocks(Far, _stocks), _stocks.Length))); break;
            case Panel.Lines: s.List<LineNow>(_lines.AsSpan(0, Fit(w.CopyLines(_lines), _lines.Length))); break;
            case Panel.Roads: s.List<Vector2>(_v2.AsSpan(0, Fit(w.CopyRoads(_v2), _v2.Length))); break;
            case Panel.Links: s.List<LinkNow>(_links.AsSpan(0, Fit(w.CopyLinks(_links), _links.Length))); break;
            case Panel.Patches: s.List<PatchNow>(_patches.AsSpan(0, Fit(w.CopyPatches(_patches), _patches.Length))); break;
            case Panel.KnownBugs: s.List<KnownBugs>(_knownBugs.AsSpan(0, Fit(w.CopyKnownBugs(_knownBugs), _knownBugs.Length))); break;
            case Panel.AideLines: s.List<AideLineNow>(_aide.AsSpan(0, Far == Side.Humans ? Fit(w.CopyAideLines(_aide), _aide.Length) : 0)); break; // the men's commander's plans
            case Panel.Kits: s.List<KitInfo>(_kits.AsSpan(0, Fit(w.CopyKits(_kits), _kits.Length))); break;
            case Panel.Tremors: s.List<TremorView>(_tremors.AsSpan(0, Fit(w.CopyTremors(_tremors), _tremors.Length))); break;
            case Panel.Research: { var n = Far == Side.Humans ? Fit(w.CopyResearch(_ints), _ints.Length) : 0; s.VarU((ulong)n); for (var i = 0; i < n; i++) s.VarI32(_ints[i]); break; } // the ship's queue
            case Panel.Heaves: s.List<HeaveView>(_heaves.AsSpan(0, Fit(w.CopyHeaves(_heaves), _heaves.Length))); break;
            case Panel.Wrecks: s.List<WreckView>(_wrecks.AsSpan(0, Fit(w.CopyWrecks(_wrecks), _wrecks.Length))); break;
            case Panel.Influence:
                {
                    var got = Fit(w.CopyInfluence(_circles), _circles.Length); var n = 0; // the ship's circles: a bug guest has only those round works it knows or watches
                    for (var i = 0; i < got; i++) if (Far == Side.Humans || w.WatchedAt(_circles[i].X, _circles[i].Z) || KnownTheirs(_circles[i].X, _circles[i].Z)) _circles[n++] = _circles[i];
                    s.VarU((ulong)n); for (var i = 0; i < n; i++) { s.F32(_circles[i].X); s.F32(_circles[i].Z); s.F32(_circles[i].R); } break;
                }
            case Panel.Doomed: s.List<Vector3>(_v3.AsSpan(0, Far == Side.Humans ? Fit(w.CopyDoomed(_v3), _v3.Length) : 0)); break; // the men's own Deconstruct marks
            case Panel.Lifts:
                {
                    var got = Fit(w.CopyLifts(_lifts), _lifts.Length); var n = 0; // crates in the men's hands: where the guest watches
                    for (var i = 0; i < got; i++) if (Far == Side.Humans || w.WatchedAt(_lifts[i].X, _lifts[i].Z)) _lifts[n++] = _lifts[i];
                    s.List<LiftNow>(_lifts.AsSpan(0, n)); break;
                }
            case Panel.Lights:
                {
                    var got = Fit(w.CopyLights(_lights), _lights.Length); var n = 0; // the men's spotlights: known ones, or where the tower or its pool is watched
                    for (var i = 0; i < got; i++) { ref readonly var l = ref _lights[i]; if (Far == Side.Humans || w.WatchedAt(l.X, l.Z) || w.WatchedAt(l.PoolX, l.PoolZ) || KnownBuilding(l.Number)) _lights[n++] = l; }
                    s.List<LightView>(_lights.AsSpan(0, n)); break;
                }
            case Panel.Pieces: s.List<PieceView>(_pieces.AsSpan(0, Fit(w.CopyPieces(_pieces), _pieces.Length))); break;
            case Panel.GroundItems: s.List<GroundView>(_groundItems.AsSpan(0, Fit(w.CopyGround(_groundItems), _groundItems.Length))); break;
            case Panel.Vehicles: s.List<VehicleNow>(_vehicles.AsSpan(0, Far == Side.Humans ? Fit(w.CopyVehicles(_vehicles), _vehicles.Length) : 0)); break; // the men's machine cards
            case Panel.Heard: s.List<HeardDot>(_heard.AsSpan(0, Fit(v.CopyHeard(_heard), _heard.Length))); break;
            case Panel.Groups:
                {
                    // The guest's own groups whole; the other side's only where it watches them now, and never where they are going or firing at (review 1).
                    var got = Fit(c.CopyGroups(_groups), _groups.Length); _groupsN = 0;
                    for (var i = 0; i < got; i++) { var g = _groups[i]; if (g.Side == Far) _groups[_groupsN++] = g; else if (w.WatchedAt(g.X, g.Z)) _groups[_groupsN++] = g with { ToX = g.X, ToZ = g.Z, Status = SquadStatus.None /* v0.3.9 (contract two) */, Craft = -1 /* v0.3.10 (contract) */ }; }
                    s.List<GroupInfo>(_groups.AsSpan(0, _groupsN)); break;
                }
            case Panel.GroupMore:
                {
                    var countAt = s.Length; s.U16(0); var n = 0;
                    for (var i = 0; i < _groupsN; i++)
                    {
                        if (_groups[i].Side != Far) continue; var g = _groups[i].Number; var fire = c.Firing(g); var nq = Fit(c.CopyQueue(g, _queued), _queued.Length); var ng = Fit(c.CopyGoing(g, _going), _going.Length); var nb = Fit(c.CopyBand(g, _ints), _ints.Length);
                        if (fire == default && nq + ng + nb == 0) continue;
                        s.VarI32(g); s.One(fire); s.VarU((ulong)nq); for (var k = 0; k < nq; k++) FrameWriter.OrderBody(s, _queued[k]); s.List<PostGuess>(_going.AsSpan(0, ng)); s.VarU((ulong)nb); for (var k = 0; k < nb; k++) s.VarI32(_ints[k]); n++;
                    }
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(s.Buffer.AsSpan(countAt, 2), (ushort)n); break;
                }
            case Panel.Nests: s.List<NestNow>(_nests.AsSpan(0, Fit(b.CopyNests(_nests), _nests.Length))); break;
            case Panel.BugPlaces: s.List<PlaceNow>(_bugPlaces.AsSpan(0, Fit(b.CopyPlaces(_bugPlaces), _bugPlaces.Length))); break;
            case Panel.Lessons: s.List<LessonNow>(_lessons.AsSpan(0, Fit(b.CopyLessons(_lessons), _lessons.Length))); break;
            case Panel.NestShells: s.List<ShellPick>(_shells.AsSpan(0, Fit(b.CopyNestShells(_shells), _shells.Length))); break;
            // ---- v0.3.2 (protocol 3; contract): the calls from orbit (BattleSim answers through the guest's eyes), the guest's weapon drops, the flares in the sky.
            case Panel.Calls: s.List<CallNow>(_calls.AsSpan(0, Fit(w.CopyCalls(_calls), _calls.Length))); break;
            case Panel.CallInfos: s.List<CallInfo>(_callInfos.AsSpan(0, Far == Side.Humans ? Fit(w.CopyCallInfos(_callInfos), _callInfos.Length) : 0)); break; // the ship's call bar
            case Panel.CrateKits:
                {
                    var countAt = s.Length; s.U16(0); var n = 0; var kinds = w.BuildingKinds;
                    for (var i = 0; i < _buildingsN && n < Wire.MostListItems; i++)
                    {
                        ref readonly var bn = ref _buildings[i]; if (bn.Side != Far || (uint)bn.Kind >= (uint)kinds.Count || kinds[bn.Kind].Does != Purpose.KitCrate) continue;
                        var nk = Fit(w.CopyCrateKits(bn.Number, _crateKits), _crateKits.Length); s.VarI32(bn.Number); s.List<KitLeftNow>(_crateKits.AsSpan(0, nk)); n++;
                    }
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(s.Buffer.AsSpan(countAt, 2), (ushort)n); break;
                }
            case Panel.Flares: s.List<FlareView>(_flares.AsSpan(0, Fit(w.CopyFlares(_flares), _flares.Length))); break; // everyone sees a flare in the sky
            case Panel.Cracks: s.List<TremorView>(_cracks.AsSpan(0, Fit(w.CopyCracks(_cracks), _cracks.Length))); break; // v0.3.3 (contract; v033-pit): through the guest's eyes
            // ---- v0.3.4 (protocol 5; contract)
            case Panel.Mounts: // the turning gun mounts on buildings the guest's own Buildings list holds (its own, and ours it has seen)
                {
                    var got = Fit(w.CopyMounts(_mounts), _mounts.Length); var n = 0;
                    for (var i = 0; i < got; i++) for (var j = 0; j < _buildingsN; j++) if (_buildings[j].Number == _mounts[i].Building) { _mountsSeen[n++] = _mounts[i]; break; }
                    s.List<MountView>(_mountsSeen.AsSpan(0, n)); break;
                }
            case Panel.SkyRings: s.List<SkyRingNow>(_skyRings.AsSpan(0, Far == Side.Bugs ? Fit(b.CopySkyRings(_skyRings), _skyRings.Length) : 0)); break; // v034-thatch: the bug guest's own knowledge
            case Panel.Stretchers: // v0.3.9 (protocol 8; contract two; v039-medics): the men's stretchers: a bug guest has those where it watches
                {
                    var got = Fit(w.CopyStretchers(_stretchers), _stretchers.Length); var n = 0;
                    for (var i = 0; i < got; i++) if (Far == Side.Humans || w.WatchedAt(_stretchers[i].X, _stretchers[i].Z)) _stretchers[n++] = _stretchers[i];
                    s.List<StretcherView>(_stretchers.AsSpan(0, n)); break;
                }
            // ---- v0.3.10 (protocol 9; contract)
            case Panel.Strips: s.List<StripNow>(_strips.AsSpan(0, Fit(w.CopyStrips(_strips), _strips.Length))); break; // v0310-strip: through the guest's eyes
            case Panel.Hangars: s.List<HangarNow>(_hangars.AsSpan(0, Far == Side.Humans ? Fit(w.CopyHangars(_hangars), _hangars.Length) : 0)); break; // v0310-hangar: the ship's guest only
            case Panel.Asks: s.List<AskNow>(_askNow.AsSpan(0, Far == Side.Humans ? Fit(w.CopyAsks(_askNow), _askNow.Length) : 0)); break; // v0310-asks: the ship's guest only
            case Panel.BurntWoods: s.List<BurntWood>(_burntWoods.AsSpan(0, Fit(w.CopyBurntWoods(_burntWoods), _burntWoods.Length))); break; // v0310-bugs: everyone sees the smoke
            case Panel.RocketMarks: s.List<RocketMarkNow>(_rocketMarks.AsSpan(0, Far == Side.Humans ? Fit(w.CopyRocketMarks(_rocketMarks), _rocketMarks.Length) : 0)); break; // v0310-rocket-bug: the ship's guest only
        }
    }

    /// <summary>The link closes (the war is the window's to throw away; it is never touched here, as it may still be stepping).</summary>
    public override void Dispose() => base.Dispose();
}
