using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.ExceptionServices;
using Dirtside.Net;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Play;

/// <summary>
/// v0.3 (mp-warwin; plan 2.4, 2.5, 2.7, 2.8; contract.md 3 "mp-warwin"): the online war in the window. An online war is a kind of war, as Spectate is, never a setting:
/// - The host (the Humans player) makes the agreed war (or opens its own save of it for Resume) and runs it with a NetHost; the guest makes a RemoteWar and has no tape.
/// - The war has its own clock: real seconds while it may go on, never the frames' pace. While the window draws nothing for a while (minimised, dragged by its title bar) a keeper
///   thread steps it instead; the window and the keeper never touch the war at once (_warLock: the window holds it for each frame's work).
/// - 1x only; the pause is shared and counted (IMatchLink.WishPause); the menu doesn't pause it; F1, F12, saving and loading by hand and Spectate are off.
/// - The host keeps one automatic save of the war (start.SaveFile) every war.saveSeconds and when the game closes or leaves the war, for Resume; both PCs delete it and the note
///   once the war is over.
/// - The end panel: Keep watching, Numbers (the host's), Back to the lobby, Again (both press it: the next war is the link's Next).
/// </summary>
public sealed partial class PlayApp
{
    private readonly object _warLock = new(); private readonly Stopwatch _clock = new(); private PlaySetup? _first; private float _realDt;
    private NetHost? _host; private WarLink? _link; private OnlineWarPart? _online; private double _due; private bool _overSeen, _againBegun, _toLobby;
    private Thread? _keeper; private volatile bool _keeperStop; private long _workedAt; private Exception? _keeperFault;

    /// <summary>v0.3: an online war from the lobby (plan 2.7): the host makes the agreed war (or its save of it, for Resume) and runs it with a NetHost; the guest makes a RemoteWar.
    /// The war's setup is built fresh by the start (Data null: the game's own numbers). It begins at the end of the frame, as every war does.</summary>
    public void BeginOnline(OnlineStart start) { _keepMenu = false; Begin(start.Setup()); }

    /// <summary>Again (review 3): the next war skips the lobby, so its note for Resume is written here, as the lobby page writes it (match, opponent, opponentId, side, role, planet,
    /// size). The lobby page's own note of the same match, if it writes one too, is the same file with the same words.</summary>
    private static void NoteAgain(OnlineStart s)
    {
        if (s.Match.Length is 0 or > 64 || !s.Match.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) return;
        var note = new { s.Match, s.Opponent, s.OpponentId, Side = Wire.Word(s.Side), Role = s.Role == OnlineRole.Host ? Wire.Host : Wire.Guest, s.Planet, s.Size };
        try { Directory.CreateDirectory(Path.GetDirectoryName(s.NoteFile)!); File.WriteAllText(s.NoteFile, System.Text.Json.JsonSerializer.Serialize(note, Wire.Json)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, $"WRONG: the online war's note could not be written: {e.Message}"); }
    }

    /// <summary>v0.3: the online war's link now (NetHost on the host, RemoteWar on the guest, as the window holds it), or null outside an online war. Read on the window thread.</summary>
    public IMatchLink? Link => _link;

    /// <summary>An online war is being played (or was, and its end shows).</summary>
    private bool OnlineOn => _link is not null;

    /// <summary>The war has ended: an online war by its link (Over; the guest's Closed: the host's game is gone), any other by the rules.</summary>
    private bool WarOver => _link is { State: MatchState.Over or MatchState.Closed } || Real is { } r && r.End != BattleEnd.None;

    /// <summary>The war's files (the host's save, both notes) stay for Resume (review 1, 2): the host's game has closed (the guest's Closed), or a war ended with no winner after it was
    /// played (a resumed one, or one that stepped in this run: the connection broke or was lost for good; the server keeps its record then, End "closed"). A new war that never
    /// began has nothing to go on with: its notes go.</summary>
    private bool KeepFiles(IMatchLink l) => l.State == MatchState.Closed || l.State == MatchState.Over && l.Winner == Dirtside.Sim.Side.Nobody && (l.Start.Resume || Began);

    /// <summary>The war ended with no winner before it stepped in this run (not ready in time, other game files): it doesn't count, and both go back to the lobby.</summary>
    private bool NotBegun(IMatchLink l) => l.State == MatchState.Over && l.Winner == Dirtside.Sim.Side.Nobody && !Began;

    /// <summary>v0.3 review: the online war stepped in this run (its tick moved on from where it was shown).</summary>
    private bool Began => _sim is { } s && s.Tick > _onlineShownTick;
    private long _onlineShownTick;

    /// <summary>v0.3 review: why a war ended with no winner, in a player's words ("" when it simply never began): the link's EndWords (docs/ONLINE.md section 8).</summary>
    private static string NoWinnerWords(IMatchLink l) => (l is WarLink { Inner: MatchLink m } ? m.EndWords : "") switch
    {
        "files" => "Your game files differ from theirs.", "broken" => "Connection broken.", "lost" => "Connection lost.", _ => "",
    };

    /// <summary>The window's clock in seconds (chat lines and timers are on it).</summary>
    private double Now => _clock.Elapsed.TotalSeconds;

    /// <summary>Off the window thread: the war an online start describes. Host: a new war of the agreed planet, or the host's own save of it (Resume); guest: its RemoteWar.</summary>
    private static ISim MakeOnline(OnlineStart o)
    {
        if (o.Role == OnlineRole.Guest) return RemoteWar.Make(o);
        var war = o.Resume ? WarSave.Load(o.SaveFile) : BattleSim.NewWar(o.Seed, o.War(), null); WarSave.Prepare(war); return war;
    }

    /// <summary>The loading line of an online war.</summary>
    private static string MakingWords(OnlineStart o) => o.Resume ? $"Opening the war with {Them(o)} again..." : $"Making the war with {Them(o)}...";
    private static string Them(OnlineStart o) => o.Opponent is { Length: > 0 } n ? n : "your opponent";

    /// <summary>The war is on the window (end of Show, before its first step): the host's NetHost becomes the war's far seat, the link and the lines are made, the keeper starts.</summary>
    private void ShowOnline(PlayContext c)
    {
        if (Setup.Online is not { } start) return;
        IMatchLink inner; Action<double> frame;
        if (start.Role == OnlineRole.Host && _sim is BattleSim war) { var host = _host = new NetHost(war, start); inner = host; frame = host.Frame; }
        else if (start.Role == OnlineRole.Guest && _sim is RemoteWar remote) { inner = remote; frame = remote.Frame; }
        else throw new InvalidOperationException($"The online war is not what a {start.Role} makes.");
        _link = new WarLink(inner, frame); _online = new OnlineWarPart(_link, start); _online.UseKeys(c.Map);
        _due = _time; _overSeen = _againBegun = _toLobby = false; _onlineSavedTick = _onlineShownTick = _sim?.Tick ?? 0; _endState = MatchState.Waiting; _onlineEndSeen = false; c.Speed = 1;
        GameLog.Say(Area.Game, $"Online war {start.Match}: {start.Role}, playing {start.Side} against {start.Opponent}, planet {start.Planet} ({start.Size}){(start.Resume ? ", resumed" : "")}");
        StartKeeper();
    }

    /// <summary>The online war is taken down (TearDown): the keeper stops, the host's link goes, the connection closes. The guest's RemoteWar goes with the war itself.</summary>
    private void StopOnline()
    {
        StopKeeper(); if (_link is null) return; var pipe = _link.Start.Pipe;
        // v0.3 review: the game is closing (Quit after "Leaving counts as a loss", or the host's End): what waits to be sent (Leave, End) goes out first, for at most two seconds.
        // Otherwise the process ends before the pipe's own task sends it, and the other player waits out the whole rejoin time for a war that was already decided.
        if (_window.ShouldClose) { var until = Stopwatch.GetTimestamp() + 2 * Stopwatch.Frequency; while (pipe.Waiting > 0 && Stopwatch.GetTimestamp() < until) Thread.Sleep(20); }
        try { _host?.Dispose(); } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { GameLog.Say(Area.Game, "WRONG: the online war's link would not close: " + e.Message); }
        try { pipe.Dispose(); } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { GameLog.Say(Area.Game, "WRONG: the match connection would not close: " + e.Message); }
        _host = null; _link = null; _online = null;
    }

    /// <summary>The online war could not be made or shown: said on the menu, and back to the lobby. The other player's game hears the connection close.</summary>
    private void NoOnlineWar(Exception e)
    {
        GameLog.Say(Area.Game, $"WRONG: the online war could not begin: {e}"); var pipe = Setup.Online?.Pipe; TearDown();
        try { pipe?.Dispose(); } catch (Exception x) when (x is IOException or ObjectDisposedException or InvalidOperationException) { }
        ToLobby(); _menu.Trouble = e is FileNotFoundException or DirectoryNotFoundException or SaveTrouble ? "The saved war could not be opened." : "The online war could not begin.";
    }

    /// <summary>The menu's own battle behind it again, and the lobby page on top.</summary>
    private void ToLobby() { _keepMenu = true; _menu.Show(); _menu.Front = true; Begin(_first ?? new PlaySetup()); _menu.OpenLobby(); }

    // ---- Every frame

    /// <summary>The frame's work is done: the keeper waits while the window keeps drawing.</summary>
    private void Worked() => Volatile.Write(ref _workedAt, Stopwatch.GetTimestamp());

    /// <summary>Window thread, once a frame (and while the window is minimised): the link's own work, then what it means for the window: this player left (back to the lobby),
    /// the war is over (its save and note go), Again was agreed (the next war begins).</summary>
    private void FrameOnline()
    {
        if (Interlocked.Exchange(ref _keeperFault, null) is { } fault) ExceptionDispatchInfo.Throw(fault); // what failed while the keeper stepped the war is the window's crash
        if (_link is not { } l) return; l.Frame(Now);
        if (l.Left && !_toLobby) { _toLobby = true; if (!KeepFiles(l)) EndFiles(); ToLobby(); return; }
        if (l.State == MatchState.Over && !_overSeen)
        {
            _overSeen = true; GameLog.Say(Area.Game, $"The online war has ended: {l.Winner} won ({l.EndWhy})"); if (!KeepFiles(l)) EndFiles();
            // not ready in time (docs/ONLINE.md 9): both games go back to the lobby by themselves, and it doesn't count
            if (NotBegun(l) && !_toLobby) { var why = NoWinnerWords(l); _toLobby = true; ToLobby(); _menu.Trouble = why == "Your game files differ from theirs." ? why : "The war did not begin. It doesn't count."; return; }
        }
        if (l.Next is { } next && !_againBegun) { _againBegun = true; GameLog.Say(Area.Game, "Again: the next war begins"); NoteAgain(next); BeginOnline(next); }
    }

    /// <summary>1x, or nothing while the shared pause holds. The menu, the tutorial and direct control change nothing here.</summary>
    private void OnlineSpeed(PlayContext c) { if (_link is not { } l) return; c.Speed = l.PausedBy == Dirtside.Sim.Side.Nobody ? 1 : 0; c.SlowDown = false; }

    /// <summary>How fast the online war goes now: 1 while it may step (the host's NetHost says; the guest's war follows the host's ticks), else 0.</summary>
    private float OnlineEffective => _host is { } h ? (h.MayStep ? 1 : 0) : _link is { PausedBy: Dirtside.Sim.Side.Nobody, State: not (MatchState.Waiting or MatchState.Closed) } ? 1 : 0;

    /// <summary>Why the top bar's Pause can't be pressed now, or null.</summary>
    private string? PauseOff => _link is { PausedBy: Dirtside.Sim.Side.Nobody, MyPausesLeft: <= 0 } ? "No pauses left" : _link is { State: MatchState.Over or MatchState.Closed } ? "The war is over" : null;

    /// <summary>One step of the war, on whatever thread steps it (the window, the work beside the card, the keeper): the host's link before and after it. False: the host's war
    /// may not step now (paused, waiting, over).</summary>
    private bool StepWar()
    {
        if (_host is { } h) { if (!h.MayStep) return false; h.BeforeStep(); }
        _tape?.Feed(); _sim!.Step(); _tape?.Stepped(); _host?.AfterStep(); return true;
    }

    /// <summary>The online war's frame: its clock goes on by real seconds while it may (at most war.behindSeconds ahead of what was stepped, beyond that the war slows); what the
    /// keeper stepped while the window was away is shown at once; then tick by tick, as the battle does, within the frame's budget.</summary>
    private void AdvanceOnline(PlayContext c)
    {
        if (_sim!.Tick > _told + 1)
        {
            // the keeper stepped the war while the window was away: shown in one go (its happenings meanwhile were for nobody)
            _told = _sim.Tick; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); }
            _time = Math.Max(_time, _told * Tick - 1e-5); _due = Math.Max(_due, _time);
        }
        if (_effective > 0) _due += _realDt; var behind = Math.Max(0.1, OnlineData.Now.War.BehindSeconds); if (_due > _told * Tick + behind) _due = _told * Tick + behind;
        var began = Stopwatch.GetTimestamp(); var stepped = false;
        while (_told < Need(_due))
        {
            if (_sim.Tick == _told)
            {
                if (stepped && Stopwatch.GetElapsedTime(began).TotalMilliseconds > Budget || _effective <= 0) break;
                StepOnce(); if (_sim.Tick == _told) break; stepped = true; // the host's war may not step, or the guest's has no tick yet: it waits
            }
            _told++; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; _watch.Lap("rules (the picture waits)"); _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); _watch.Lap("sound");
            foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); }
        }
        _time = Math.Max(_time, Math.Min(_due, _told * Tick - 1e-5)); Ticked(c);
    }

    // ---- The keeper: the war goes on while the window draws nothing

    private void StartKeeper() { StopKeeper(); _keeperStop = false; Worked(); _keeper = new Thread(Keep) { IsBackground = true, Name = "Online war keeper", Priority = ThreadPriority.AboveNormal }; _keeper.Start(); }
    private void StopKeeper() { var k = _keeper; if (k is null) return; _keeperStop = true; if (k != Thread.CurrentThread) k.Join(2000); _keeper = null; }

    /// <summary>Every 20 ms: once the window has drawn nothing for war.awayMs, and while it isn't working, the keeper hears the link and steps the war up to its clock (at most
    /// war.catchUpTicks at once). It never runs beside the window's work or the step beside the card.</summary>
    private void Keep()
    {
        long baseTick = -1, baseAt = 0;
        while (!_keeperStop)
        {
            Thread.Sleep(20); var o = OnlineData.Now.War;
            if (Stopwatch.GetElapsedTime(Volatile.Read(ref _workedAt)).TotalMilliseconds < Math.Max(50, o.AwayMs)) { baseTick = -1; continue; }
            if (!Monitor.TryEnter(_warLock)) continue;
            try
            {
                if (_keeperStop || _link is not { } l || _sim is not { } sim || _ahead is { IsCompleted: false }) continue;
                l.Frame(Now); if (_host is { MayStep: false } || _host is null && l is not { PausedBy: Dirtside.Sim.Side.Nobody, State: not (MatchState.Waiting or MatchState.Closed) }) { baseTick = -1; continue; }
                var now = Stopwatch.GetTimestamp(); if (baseTick < 0) { baseTick = sim.Tick; baseAt = now; }
                var due = baseTick + (long)(Stopwatch.GetElapsedTime(baseAt, now).TotalSeconds * ISimView.TicksPerSecond); var most = Math.Clamp(o.CatchUpTicks, 1, 2000);
                for (var n = 0; sim.Tick < due && n < most; n++) { var was = sim.Tick; if (!StepWar() || sim.Tick == was) break; }
                if (due - sim.Tick > most) { baseTick = sim.Tick; baseAt = now; } // too far behind: the war slows instead of racing
                OnlineSaveDue(); // review 5: the host's save for Resume goes on while the window draws nothing
            }
            catch (Exception e) { Volatile.Write(ref _keeperFault, e); return; }
            finally { Monitor.Exit(_warLock); }
        }
    }

    // ---- The host's one save of the war, for Resume

    private const string OnlineKind = "online"; private long _onlineSavedTick;

    /// <summary>Each frame (SaveWork), and from the keeper while the window draws nothing: every war.saveSeconds of the war's own time (its ticks: a pause doesn't count), the host's
    /// game writes its one save of the war to start.SaveFile (never in the Load list).</summary>
    private void OnlineSave()
    {
        if (_host is not { } h || Setup.Online is not { } start || _c is null || Real is not { } war || WarOver || _link is { Left: true } || h.State is MatchState.Waiting) return;
        if (war.Tick - _onlineSavedTick < (long)(Math.Max(10, OnlineData.Now.War.SaveSeconds) * ISimView.TicksPerSecond) || _asked is not null || _writing is not null) return;
        _onlineSavedTick = war.Tick; try { Directory.CreateDirectory(Path.GetDirectoryName(start.SaveFile)!); _asked = new Asked(start.SaveFile, "Online war", OnlineKind); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, "WRONG: no folder for the online war's save: " + e.Message); }
    }

    /// <summary>The keeper's part of SaveWork (under the window's lock, while the window draws nothing): a finished write is taken in, a save that is due is made.</summary>
    private void OnlineSaveDue()
    {
        if (_host is null) return; if (_writing is { IsCompleted: true }) Written(); OnlineSave();
        if (_asked is { Kind: OnlineKind } && !_wantShot && !_shooting && _writing is null) Copy();
    }

    /// <summary>Leaving the war (the game closes, or another war begins): the host's war, still on, is saved for Resume and the window waits for it to be written. A war this
    /// player left, or one that is over, is saved no more: its files go, unless they stay for Resume (KeepFiles: the host's game closed, a resumed war not ready in time).</summary>
    private void OnlineLeaving()
    {
        if (_link is not { } l || Setup.Online is not { } start) return;
        if (l.Left || WarOver) { if (!KeepFiles(l)) EndFiles(); return; }
        if (_host is null || _c is null || Real is not { Tick: > 0 }) return; // a war that never began has nothing to go on with
        try { Directory.CreateDirectory(Path.GetDirectoryName(start.SaveFile)!); _asked = new Asked(start.SaveFile, "Online war", OnlineKind); Copy(); if (_writing is { } w) { try { w.Wait(); } catch (AggregateException) { } Written(); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, "WRONG: the online war could not be saved for Resume: " + e.Message); }
    }

    /// <summary>The war is over (or left): the host's save and both PCs' notes of it go, so it is never offered for Resume. A save still being written is finished first.</summary>
    private void EndFiles()
    {
        if (Setup.Online is not { } start) return; if (_writing is { } w) { try { w.Wait(); } catch (AggregateException) { } Written(); } _asked = null;
        foreach (var f in (ReadOnlySpan<string>)[start.SaveFile, start.NoteFile]) try { if (File.Exists(f)) File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, $"WRONG: {Path.GetFileName(f)} could not be deleted: {e.Message}"); }
    }

    /// <summary>The problem report's state line on the guest (no rules there).</summary>
    private string GuestState() => _link is { } l ? string.Create(CultureInfo.InvariantCulture, $"Online war, guest, tick {_sim?.Tick ?? 0}, {l.State}, up {l.Rate.Up:0} B/s, down {l.Rate.Down:0} B/s") : "";

    // ---- The end of an online war

    private MatchState _endState = MatchState.Waiting; private bool _onlineEndSeen; private string _againWords = "";

    /// <summary>The end panel of an online war: who won and why, then Keep watching, Numbers (the host's game counts them), Back to the lobby and Again (not once the host's game
    /// is gone). Again waits for both; the next war is the link's Next (FrameOnline begins it).</summary>
    private void OnlineEnding(Ui ui)
    {
        if (_link is not { } l || Setup.Online is not { } start) return; var state = l.State;
        if (state is not (MatchState.Over or MatchState.Closed)) { _endState = state; return; }
        if (state != _endState) { _endState = state; _onlineEndSeen = false; _numbersOpen = false; OnlineEnded(l, start); }
        if (_onlineEndSeen) return; const float wide = 560;
        if (ui.Panel("end", "", new Vector2((ui.Size.X - wide) / 2, ui.Size.Y * 0.16f), new Vector2(wide, 0), movable: false))
        {
            ui.Text(_endTitle, null, 24); ui.Text(_endLine);
            if (state == MatchState.Over && l.TheyWantAgain && !l.IWantAgain) ui.Text(_againWords, Ui.Glow);
            if (_numbersOpen) { ui.Space(); foreach (var (name, value) in _numbers) ui.Pair(name, value, 260); }
            ui.Space(); if (ui.Button("Keep watching", 126)) _onlineEndSeen = true;
            if (_numbers.Length > 0) { ui.SameLine(); if (ui.Button(_numbersOpen ? "Numbers  (open)" : "Numbers", 126)) _numbersOpen = !_numbersOpen; }
            ui.SameLine(); if (ui.Button("Back to the lobby", 150)) { _toLobby = true; if (!KeepFiles(l)) EndFiles(); ToLobby(); } // the host's game closed: its note stays, for Resume
            if (state == MatchState.Over) { ui.SameLine(); if (ui.Button(l.IWantAgain ? "Again (asked)" : "Again", 120)) l.WantAgain(!l.IWantAgain); }
        }
        ui.EndPanel();
    }

    /// <summary>The end's words and numbers, made once when it ends.</summary>
    private void OnlineEnded(IMatchLink l, OnlineStart start)
    {
        var them = start.Opponent is { Length: > 0 } n ? n : "Your opponent"; var time = Saves.Hours((_sim?.Tick ?? 0) / (double)ISimView.TicksPerSecond); _againWords = $"{them} wants to play again.";
        if (l.State == MatchState.Closed) { _endTitle = "The war ends here"; _endLine = $"{them}'s game has closed. War time {time}."; }
        else if (l.Winner == Dirtside.Sim.Side.Nobody) // the ready timeout or other game files before it began; a broken or lost connection after (docs/ONLINE.md 8, 9)
        {
            var why = NoWinnerWords(l); _endTitle = "The war ends here";
            _endLine = Began ? $"{(why.Length > 0 ? why : "The war stopped.")} It doesn't count. Resume it later from the lobby. War time {time}." : why.Length > 0 && !why.StartsWith("Connection", StringComparison.Ordinal) ? why : "The war did not begin. It doesn't count.";
        }
        else
        {
            var won = l.Winner == start.Side; _endTitle = won ? "You have won" : "You have lost";
            var why = l.EndWhy switch
            {
                EndWhy.Left => won ? $"{them} left." : "You left.", EndWhy.NotBack => won ? $"{them} did not come back in time." : "You did not come back in time.",
                EndWhy.Closed => $"{them}'s game has closed.", _ => l.Winner == Dirtside.Sim.Side.Humans ? EndWords(BattleEnd.Won) + "." : EndWords(BattleEnd.Lost) + ".",
            };
            _endLine = $"{why} War time {time}.";
        }
        _numbers = Real is { AtWar: true } r ? Numbers(r) : [];
    }
}
