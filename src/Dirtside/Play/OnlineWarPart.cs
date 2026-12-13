using System.Globalization;
using System.Numerics;
using Dirtside.Net;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.3 (mp-warwin): the window's hold on an online war's link (plan 2.5, 2.8). It answers IMatchLink by passing every question to the real link (NetHost on the host, RemoteWar
/// on the guest) and notes when this PC's player leaves, so the window goes back to the lobby once the link has been told (IMatchLink.Leave: "the window goes back").
/// PlayApp.Link gives this out; the in-war menu (mp-lobby) calls Leave through it.
/// </summary>
public sealed class WarLink(IMatchLink inner, Action<double> frame) : IMatchLink
{
    /// <summary>The real link.</summary>
    public IMatchLink Inner { get; } = inner;
    /// <summary>This PC's player left the war (Leave was called). Read on the window thread.</summary>
    public bool Left { get; private set; }
    /// <summary>The link's own once-a-frame work (NetHost.Frame or RemoteWar.Frame): messages, timers, lines. Seconds on the window's clock.</summary>
    public void Frame(double now) => frame(now);

    public OnlineStart Start => Inner.Start;
    public MatchState State => Inner.State;
    public Side PausedBy => Inner.PausedBy;
    public float PauseLeft => Inner.PauseLeft;
    public int MyPausesLeft => Inner.MyPausesLeft;
    public int TheirPausesLeft => Inner.TheirPausesLeft;
    public bool WishPause(bool pause) => Inner.WishPause(pause);
    public float GoneLeft => Inner.GoneLeft;
    public int CopyChat(Span<ChatLine> into) => Inner.CopyChat(into);
    public int ChatVersion => Inner.ChatVersion;
    public bool Say(string text) => Inner.Say(text);
    public Side Winner => Inner.Winner;
    public EndWhy EndWhy => Inner.EndWhy;
    public void Leave() { if (Left) return; Left = true; Inner.Leave(); }
    public void WantAgain(bool wants) => Inner.WantAgain(wants);
    public bool IWantAgain => Inner.IWantAgain;
    public bool TheyWantAgain => Inner.TheyWantAgain;
    public OnlineStart? Next => Inner.Next;
    public (float Up, float Down) Rate => Inner.Rate;
}

/// <summary>
/// v0.3 (mp-warwin; plan 2.6 "In the war", study 03 section 5): what an online war says on the window, over the war and over its menu.
/// - The start line ("You play the Humans. Rook plays the Bugs." and whose PC runs the war) for online.json war.startLineSeconds once the war is on.
/// - One line under the top bar for where the war stands: waiting, catching up, paused (by whom, the seconds left, the pauses left), the other gone (the rejoin time left), our
///   own connection lost; "Rook is back." and "Connected again." for war.leaveLineSeconds.
/// - The chat strip at the left above the bottom panels: the last chat.warLines lines, each fading after chat.warFadeSeconds (all of them while the box is open), and the box,
///   opened with the chat key (KeyMap "chat"). While the box is open it takes every key: Enter sends, Esc closes, Backspace takes a letter back.
/// Words are made again only when what they say changes (seconds, names, lines), never every frame. It is made by PlayApp for an online war only; it is not an IPlayPart.
/// </summary>
public sealed class OnlineWarPart
{
    private readonly IMatchLink _link; private readonly OnlineStart _start; private readonly string _them; private readonly OnlineData _o = OnlineData.Now;
    private readonly string _startLine, _runsLine, _waiting, _goneBack, _lostBack;
    private readonly ChatLine[] _chat = new ChatLine[128]; private readonly string[] _chatShown; private readonly ChatLine[] _chatLines; private int _chatN, _chatVersion = -1;
    private MatchState _was = MatchState.Waiting; private double _startedAt = -1, _backUntil, _now; private string _back = "";
    private string _line = ""; private int _lineKey = int.MinValue; private string _pauses = ""; private int _pausesKey = -1;
    private bool _open; private string _text = "", _box = "", _boxCaret = "", _said = ""; private string _hint = "", _hintKey = "";

    public OnlineWarPart(IMatchLink link, OnlineStart start)
    {
        _link = link; _start = start; _them = start.Opponent is { Length: > 0 } n ? n : "Your opponent"; var host = start.Role == OnlineRole.Host;
        _startLine = $"You play {SideWords(start.Side)}. {_them} plays {SideWords(Wire.Other(start.Side))}."; _runsLine = host ? "Your PC runs the war." : $"{_them}'s PC runs the war.";
        _waiting = $"Waiting for {_them}"; _goneBack = $"{_them} is back."; _lostBack = "Connected again.";
        var lines = Math.Clamp(_o.Chat.WarLines, 1, 32); _chatShown = new string[lines]; _chatLines = new ChatLine[lines]; Array.Fill(_chatShown, "");
    }

    private static string SideWords(Side side) => side == Side.Bugs ? "the Bugs" : "the Humans";

    /// <summary>The chat box is open and takes every key.</summary>
    public bool Typing => _open;

    /// <summary>Before direct control and the parts see the hands: the chat key opens the box; while it is open, the letters typed go into it and no key reaches the war.
    /// The menu closes it (Esc opens the menu only while the box is shut).</summary>
    public void Keys(PlayInput input, string typed, KeyMap map, bool menuOpen)
    {
        _keyShown = map["chat"]; if (menuOpen) { if (_open) Shut(); return; }
        if (!_open) { if (_link.State is MatchState.Over or MatchState.Closed || !input.Take(map["chat"])) return; _open = true; _text = _said = ""; Boxed(); input.Held.Remove(map["chat"]); return; }
        var changed = false; var most = Math.Clamp(_o.Chat.Most, 1, 2000);
        foreach (var ch in typed) if (Wire.ChatChar(ch) && _text.Length < most) { _text += ch; changed = true; }
        foreach (var k in input.Pressed)
        {
            if (k == "Backspace" && _text.Length > 0) { _text = _text[..^1]; changed = true; }
            else if (k == "Escape") { Shut(); break; }
            else if (k == "Enter")
            {
                if (Wire.CleanChat(_text, most).Length == 0) { Shut(); break; } // nothing left to send once cleaned: the box just shuts (review nit)
                if (_link.Say(_text)) { Shut(); break; }
                _said = "Too fast. Wait a moment."; changed = true;
            }
        }
        input.Pressed.Clear(); input.Held.Clear(); if (changed) Boxed();
    }
    private void Shut() { _open = false; _text = _said = ""; }
    private void Boxed() { _box = "Say: " + _text; _boxCaret = _box + "_"; }

    /// <summary>Every frame, after the war's own interface: the lines and the chat. Over the menu only the line of where the war stands.</summary>
    public void Draw(IUi ui, double now, bool menuOpen)
    {
        _now = now; var state = _link.State; Moved(state);
        var notice = UiStyle.NoticeY + 12; var middle = ui.Size.X / 2;
        if (StandsLine(state) is { Length: > 0 } line) ui.TextAt(new Vector2(middle, notice), line, Ui.Bone, 20, middle: true);
        if (state == MatchState.Paused) ui.TextAt(new Vector2(middle, notice + 26), Pauses(), Ui.Dim, UiStyle.TextSmall, middle: true);
        else if (now < _backUntil && _back != "") ui.TextAt(new Vector2(middle, notice), _back, Ui.Bone, 18, middle: true);
        if (menuOpen) return;
        if (_startedAt >= 0 && now - _startedAt < Math.Max(0, _o.War.StartLineSeconds))
        {
            var fade = (float)Math.Clamp(Math.Max(0, _o.War.StartLineSeconds) - (now - _startedAt), 0, 1); var y = ui.Size.Y * 0.26f;
            ui.TextAt(new Vector2(middle, y), _startLine, Ui.Bone with { W = fade }, 24, middle: true); ui.TextAt(new Vector2(middle, y + 32), _runsLine, Ui.Dim with { W = fade }, 16, middle: true);
        }
        Chat(ui, now);
    }

    /// <summary>v0.3.10 (comments-bubble): before the labels are placed: where everything <see cref="Draw"/> writes will stand, so that no label and no man's words lie under it.</summary>
    public void Keep(Labels labels, Ui ui, double now)
    {
        var state = _link.State; var notice = UiStyle.NoticeY + 12; var middle = ui.Size.X / 2; labels.KeepWords(ui, new Vector2(middle, notice), StandsLine(state), 20, middle: true);
        if (state == MatchState.Paused) labels.KeepWords(ui, new Vector2(middle, notice + 26), Pauses(), UiStyle.TextSmall, middle: true);
        else if (now < _backUntil) labels.KeepWords(ui, new Vector2(middle, notice), _back, 18, middle: true);
        if (_startedAt >= 0 && now - _startedAt < Math.Max(0, _o.War.StartLineSeconds))
        {
            var top = ui.Size.Y * 0.26f; labels.KeepWords(ui, new Vector2(middle, top), _startLine, 24, middle: true); labels.KeepWords(ui, new Vector2(middle, top + 32), _runsLine, 16, middle: true);
        }
        ReadChat(); var bottom = ChatBottom(ui); var y = bottom - ChatRow * _chatN; var fadeAfter = Math.Max(0.5, _o.Chat.WarFadeSeconds);
        if (_open) { labels.Keep(new Vector2(ChatX - 6, y - 4), ChatBox(ui)); labels.KeepWords(ui, new Vector2(ChatX, bottom + 2), _boxCaret, UiStyle.TextSmall); labels.KeepWords(ui, new Vector2(ChatX, bottom + ChatRow + 4), _said, UiStyle.TextSmall); }
        else if (state is not (MatchState.Over or MatchState.Closed)) labels.KeepWords(ui, new Vector2(ChatX, bottom + 2), ChatHint(), UiStyle.TextSmall);
        for (var i = 0; i < _chatN; i++, y += ChatRow) if (_open || now - _chatLines[i].At < fadeAfter) labels.KeepWords(ui, new Vector2(ChatX, y), _chatShown[i], UiStyle.TextSmall);
    }

    /// <summary>What changed since the last frame: the war has begun (the start line), the other came back, our connection came back.</summary>
    private void Moved(MatchState state)
    {
        if (state == _was) return;
        if (_startedAt < 0 && state == MatchState.Playing) _startedAt = _now;
        var hold = Math.Max(0, _o.War.LeaveLineSeconds);
        if (_was == MatchState.TheyAreGone && state is MatchState.Playing or MatchState.Paused) { _back = _goneBack; _backUntil = _now + hold; }
        else if (_was == MatchState.LinkLost && state is MatchState.Playing or MatchState.Paused or MatchState.CatchingUp) { _back = _lostBack; _backUntil = _now + hold; }
        if (state is MatchState.Over or MatchState.Closed) Shut();
        _was = state; _lineKey = int.MinValue;
    }

    /// <summary>The line of where the war stands, or "" while it simply goes on (or is over: the end panel says that).</summary>
    private string StandsLine(MatchState state)
    {
        switch (state)
        {
            case MatchState.Waiting: return _waiting;
            case MatchState.CatchingUp: return "Catching up";
            case MatchState.LinkLost: return "Connection lost. Trying again";
            case MatchState.TheyAreGone:
                { var s = Secs(_link.GoneLeft); if (_lineKey != s) { _lineKey = s; _line = $"{_them} has left. Waiting {Clock(s)}."; } return _line; }
            case MatchState.Paused:
                {
                    var mine = _link.PausedBy == _start.Side; var s = Secs(_link.PauseLeft); var key = mine ? s : -1 - s;
                    if (_lineKey != key) { _lineKey = key; _line = mine ? $"Paused. {Clock(s)}  (Space goes on)" : $"Paused by {_them}. {Clock(s)}  (Space goes on)"; }
                    return _line;
                }
            default: return "";
        }
    }
    private string Pauses()
    {
        var key = Math.Clamp(_link.MyPausesLeft, 0, 999) * 1000 + Math.Clamp(_link.TheirPausesLeft, 0, 999);
        if (key != _pausesKey) { _pausesKey = key; _pauses = string.Create(CultureInfo.InvariantCulture, $"Pauses left: you {Math.Max(0, _link.MyPausesLeft)}, {_them} {Math.Max(0, _link.TheirPausesLeft)}"); }
        return _pauses;
    }
    private static int Secs(float s) => float.IsFinite(s) ? (int)MathF.Ceiling(Math.Clamp(s, 0, 359999)) : 0;
    private static string Clock(int s) => string.Create(CultureInfo.InvariantCulture, $"{s / 60}:{s % 60:00}");

    /// <summary>The chat strip and its box, at the left above the order buttons and the small map.</summary>
    private void Chat(IUi ui, double now)
    {
        ReadChat(); const float row = ChatRow, x = ChatX; var bottom = ChatBottom(ui); var fadeAfter = Math.Max(0.5, _o.Chat.WarFadeSeconds); var y = bottom - row * _chatN;
        if (_open) ui.Box(new Vector2(x - 6, y - 4), ChatBox(ui), Ui.Black with { W = 0.55f }, 4);
        for (var i = 0; i < _chatN; i++, y += row)
        {
            var age = now - _chatLines[i].At; var a = _open ? 1f : (float)Math.Clamp(fadeAfter - age, 0, 1); if (a <= 0) continue;
            ui.TextAt(new Vector2(x, y), _chatShown[i], (_chatLines[i].Mine ? Ui.Dim : Ui.Bone) with { W = a }, UiStyle.TextSmall);
        }
        if (_open)
        {
            ui.TextAt(new Vector2(x, bottom + 2), now % 1 < 0.6 ? _boxCaret : _box, Ui.Glow, UiStyle.TextSmall);
            if (_said != "") ui.TextAt(new Vector2(x, bottom + row + 4), _said, Ui.Dim, UiStyle.TextSmall);
            return;
        }
        if (_link.State is MatchState.Over or MatchState.Closed) return;
        ui.TextAt(new Vector2(x, bottom + 2), ChatHint(), Ui.Dim with { W = 0.6f }, UiStyle.TextSmall);
    }
    private const float ChatRow = 19, ChatX = 14;
    /// <summary>v0.3.10 (v0310-hand): the top of a sergeant's request over the small map (RadioLine.cs), which the chat stands above; nothing there: as low as it ever goes. PlayApp says it each frame, before <see cref="Keep"/>.</summary>
    public float Above { get; set; } = float.MaxValue;
    private float ChatBottom(IUi ui) => MathF.Max(UiStyle.TopBar + 120, MathF.Min(ui.Size.Y - 500, Above - 2 * ChatRow - 10));
    private Vector2 ChatBox(IUi ui) => new(MathF.Min(520, ui.Size.X - 2 * ChatX), ChatRow * _chatN + ChatRow + 12);
    private string ChatHint() { var key = _keyShown; if (!ReferenceEquals(key, _hintKey)) { _hintKey = key; _hint = KeyMap.Shown(key) + ": chat"; } return _hint; }
    /// <summary>The last lines said, made into words only when there is a new one.</summary>
    private void ReadChat()
    {
        if (_link.ChatVersion == _chatVersion) return;
        _chatVersion = _link.ChatVersion; var n = Math.Clamp(_link.CopyChat(_chat), 0, _chat.Length); var keep = Math.Min(n, _chatShown.Length); _chatN = keep;
        for (var i = 0; i < keep; i++) { var l = _chat[n - keep + i]; _chatLines[i] = l; _chatShown[i] = $"{(l.Mine ? "You" : l.Name)}: {l.Text}"; }
    }

    /// <summary>The chat key as the player set it (the Keys page), for the hint under the strip.</summary>
    private string _keyShown = "F2";
    public void UseKeys(KeyMap map) => _keyShown = map["chat"];
}
