using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Dirtside.Net;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>A war that may be gone on with (Resume), as both PCs note it when it begins (OnlineStart.NoteFile; deleted by the war's window at its end).</summary>
public sealed record WarNote(string Match, string Opponent, string OpponentId, string Side, string Role, string Planet, string Size);

/// <summary>
/// v0.3 (mp-lobby): the menu's Play Online page (plan 2.6; study 03 section 4). Before going online: the name and Go online. In the lobby: a header with the counts, and three
/// panels: You (name, side, the queue, the match found with its countdown and Cancel, challenge cards), Players (a row each with Challenge, Hide and Resume; the challenge panel),
/// and Chat. The lobby link lives while the menu is open: closing the menu (a war beginning, Continue) leaves the lobby (plan question 22). At the countdown's end the page writes
/// the war's note, closes the lobby and begins the online war (PlayApp.BeginOnline).
/// </summary>
public sealed class OnlinePage(PlayApp app)
{
    private static readonly string[] SideWords = [Wire.Humans, Wire.Bugs, Wire.Either];
    private static readonly BattleData.PlanetSize[] Sizes = BattleData.Load().Planet.Sizes; private static readonly string[] SizeNames = [.. Sizes.Select(s => s.Shown)];
    private static readonly Vector4 Others = new(0.62f, 0.59f, 0.52f, 1);

    private LobbyLink? _link; private string _name = app.Settings.OnlineName, _say = "", _planet = "1"; private int _side, _chSide, _chSize = Math.Max(0, Array.FindIndex(Sizes, s => s.Name == "standard"));
    private string? _to, _trouble, _noted, _starting; private List<WarNote> _notes = []; private double _notesAt = double.NegativeInfinity;
    // Words made again only when something changes (the link's Version, a second of a clock).
    private int _wordsOf = -1; private readonly List<Row> _rows = []; private string _header = "", _queue = "", _players = "", _match = "", _matchSides = "", _out = "", _menuLine = ""; private readonly List<(LobbyChallenge Card, string Who, string Sides, string Where)> _cards = [];

    /// <summary>Connected (or trying to be): the lobby link is there and not closed for good.</summary>
    public bool Live => _link is { Gone: false };
    /// <summary>A line for the main menu while this page isn't shown ("Rook challenges you."), or null.</summary>
    public string? MenuLine { get { if (_link is not { Incoming.Count: > 0 }) return null; Words(); return _menuLine; } }

    /// <summary>Goes online with the name in the box (kept in the settings), or says what is wrong with it.</summary>
    public void Connect()
    {
        var n = OnlineData.Now.Names; var name = Wire.CleanName(_name, n.Least, n.Most); if (name is null) { _trouble = LobbyLink.Words(LobbyWhy.BadName, null); return; }
        _name = name; if (app.Settings.OnlineName != name) app.Remember(app.Settings with { OnlineName = name }); _link?.Dispose(); _trouble = _starting = null; _to = null; _say = "";
        try { _link = LobbyLink.Open(name); }
        catch (Exception e) when (e is UriFormatException or ArgumentException) { _link = null; _trouble = LobbyLink.Words(null, null); GameLog.Say(Area.Game, $"WRONG: online.json's server address can't be used: {e.Message}"); return; } // review 4: a broken address says "No connection."
        _link.Hidden = IsHidden; _link.Refuse = Refused; _wordsOf = -1; _notesAt = double.NegativeInfinity;
    }

    /// <summary>Leaves the lobby (the queue and any challenge go with it).</summary>
    public void Leave() { _link?.Dispose(); _link = null; _to = null; }

    /// <summary>The menu closed (a war begins, or Continue): the lobby is left; an online war that has just begun gets its note (Again and Resume wars too).</summary>
    public void Closed()
    {
        Leave(); _starting = null; if (app.Setup.Online is { } s && s.Match != _noted && app.Link?.State is not (MatchState.Over or MatchState.Closed)) Note(s);
    }

    /// <summary>Once a frame while the menu shows, whatever page: takes in the lobby's messages; a match found shows this page; the countdown's end begins the war.</summary>
    public void Frame(double now)
    {
        if (_link is null) return; _link.Frame(now);
        if (_link.Matched is { } m)
        {
            if (app.Menu.Shown != PlayMenu.Page.Online) app.Menu.Show(PlayMenu.Page.Online);
            if (now >= _link.StartsAt) Begin(m);
        }
    }

    private void Begin(LobbyMsg m)
    {
        var me = _link?.Me?.Name ?? _name; var start = OnlineStart.From(m, me); Leave(); // the lobby closes at the countdown's end (docs/ONLINE.md 3, "The countdown and the start")
        if (start is null) { _trouble = LobbyLink.Words(null, null); return; }
        Note(start); _starting = $"Starting the war with {start.Opponent}."; app.BeginOnline(start);
    }

    /// <summary>Writes the war's note (OnlineStart.NoteFile) for Resume, once per match.</summary>
    private void Note(OnlineStart s)
    {
        _noted = s.Match; if (s.Match.Length == 0 || s.Match.Length > 64 || !s.Match.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) return;
        var note = new WarNote(s.Match, s.Opponent, s.OpponentId, Wire.Word(s.Side), s.Role == OnlineRole.Host ? Wire.Host : Wire.Guest, s.Planet, s.Size);
        try { Directory.CreateDirectory(Path.GetDirectoryName(s.NoteFile)!); File.WriteAllText(s.NoteFile, JsonSerializer.Serialize(note, Wire.Json)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, $"The online war's note could not be written: {e.Message}"); }
    }

    /// <summary>Where the host keeps a war's save (OnlineStart.SaveFile).</summary>
    private static string SaveOf(string match) => new OnlineStart(OnlineRole.Host, Side.Nobody, "", null!) { Match = match }.SaveFile;
    private static string NotesFolder => Path.GetDirectoryName(new OnlineStart(OnlineRole.Host, Side.Nobody, "", null!).NoteFile)!;

    /// <summary>The notes of wars that may be gone on with, read again at most every ten seconds.</summary>
    private void Notes(double now)
    {
        if (now - _notesAt < 10) return; _notesAt = now; _wordsOf = -1; var notes = new List<WarNote>(); // the rows are made again with the notes read
        try
        {
            if (Directory.Exists(NotesFolder)) foreach (var f in Directory.EnumerateFiles(NotesFolder, "*.json").Take(100))
                    try { if (new FileInfo(f).Length < 4096 && JsonSerializer.Deserialize<WarNote>(File.ReadAllText(f), Wire.Json) is { Match: { Length: > 0 }, Opponent: { Length: > 0 }, Side: Wire.Humans or Wire.Bugs } n && Path.GetFileNameWithoutExtension(f) == n.Match) notes.Add(n); }
                    catch (JsonException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        _notes = notes;
    }

    private bool IsHidden(string name) => app.Settings.Hidden is { } h && Array.IndexOf(h, name) >= 0;
    private void Hide(string name, bool hide)
    {
        var h = (app.Settings.Hidden ?? []).Where(n => n != name).ToList(); if (hide) h.Add(name); var most = Math.Max(1, OnlineData.Now.Chat.HiddenMost); if (h.Count > most) h.RemoveRange(0, h.Count - most);
        app.Remember(app.Settings with { Hidden = [.. h] }); _wordsOf = -1; if (_link is { } l && hide) { foreach (var c in l.Incoming.Where(c => c.Name == name).ToList()) l.Decline(c); }
    }
    /// <summary>A challenge declined unseen: from a hidden player, or a Resume this PC would host without the war's save.</summary>
    private bool Refused(LobbyChallenge c) => IsHidden(c.Name) || c.Resume is { } r && Wire.Other(Wire.SideOf(c.Side)) == Side.Humans && !File.Exists(SaveOf(r));

    // ---- Drawing

    public void Draw(Ui ui, Vector2 at)
    {
        var now = LobbyLink.Clock; var tall = ui.Size.Y - at.Y - 16; if (_link is null || !_link.Welcomed) { Door(ui, at); return; }
        var link = _link; Notes(now); Words(); var me = link.Me!; var room = MathF.Max(600, ui.Size.X - at.X - 16);
        const float youW = 320; var chatW = Math.Clamp(room * 0.3f, 240, 440); var playersW = room - youW - chatW - 24; if (playersW < 470) { playersW = 470; chatW = MathF.Max(200, room - youW - playersW - 24); }
        ui.TextAt(at + new Vector2(2, 2), _header, Ui.Bone, 16); var top = at.Y + 30; tall -= 30;

        if (ui.Panel("online you", "", new Vector2(at.X, top), new Vector2(youW, tall), false)) You(ui, link, me, now);
        ui.EndPanel();
        if (ui.Panel("online players", "", new Vector2(at.X + youW + 12, top), new Vector2(playersW, tall), false)) Players(ui, link, me);
        ui.EndPanel();
        var sayTall = UiStyle.Row + 2 * UiStyle.Pad + 2; var chatAt = new Vector2(at.X + youW + playersW + 24, top);
        if (ui.Panel("online chat", "", chatAt, new Vector2(chatW, tall - sayTall - 8), false))
        {
            ui.StickToEnd(); ui.Text("Chat", Ui.Glow, 14); foreach (var l in link.Chat) ui.Text(l.Words, l.Kind == 2 ? Ui.Dim : l.Kind == 1 ? Ui.Bone : Others, 14);
        }
        ui.EndPanel();
        if (ui.Panel("online say", "", chatAt + new Vector2(0, tall - sayTall), new Vector2(chatW, sayTall), false))
        {
            var said = ui.ChatBox("say", ref _say, MathF.Max(60, chatW - 2 * UiStyle.Pad - 90), OnlineData.Now.Chat.Most); ui.SameLine(); said |= ui.Button("Send", 80);
            if (said && link.Say(_say)) _say = "";
        }
        ui.EndPanel();
    }

    /// <summary>Before the lobby: the name, Go online, and what went wrong.</summary>
    private void Door(Ui ui, Vector2 at)
    {
        if (ui.Panel("online door", "", at, new Vector2(380, 0), false))
        {
            ui.Text("Play Online", null, 22); ui.Space(); ui.Text("Name"); NameBox(ui, 220); ui.Space();
            if (_starting is { } starting) // the war is being made; the menu closes when it is ready. Back (review 1): a war that couldn't be made leaves the page usable again
            {
                ui.Text(starting, Ui.Glow, 14); ui.Space(4); if (ui.Button("Back", 120)) { _starting = null; app.Menu.Shown = PlayMenu.Page.None; }
            }
            else if (_link is { Gone: false } trying)
            {
                ui.Text(trying.Pipe.State == PipeState.Down ? "No connection. Trying again." : "Connecting.", Ui.Dim, 14); ui.Space(4);
                if (ui.Button("Back", 120)) { Leave(); app.Menu.Shown = PlayMenu.Page.None; }
            }
            else
            {
                if (!app.Menu.Front && app.Setup.Online is null) { ui.Text("Your war here ends. Save it first if you want it.", Ui.Glow, 14); ui.Space(4); }
                if (ui.Button("Go online", 160)) Connect(); ui.SameLine(); if (ui.Button("Back", 120)) { Leave(); app.Menu.Shown = PlayMenu.Page.None; }
            }
            if ((_link?.Refused ?? _trouble ?? (_link is { Gone: true } ? LobbyLink.Words(null, null) : null)) is { } t) { ui.Space(4); ui.Text(t, Ui.Glow, 14); }
        }
        ui.EndPanel();
    }

    /// <summary>The name box: only name letters, at most names.most.</summary>
    private void NameBox(Ui ui, float width)
    {
        if (!ui.TextBox("name", ref _name, width)) return; var most = OnlineData.Now.Names.Most; var kept = new string([.. _name.Where(Wire.NameChar).Take(most)]); if (kept != _name) _name = kept; _trouble = null;
    }

    private void You(Ui ui, LobbyLink link, LobbyPlayer me, double now)
    {
        var n = OnlineData.Now.Names; ui.Text(me.Name, null, 22); ui.Space(4);
        ui.Text("Name", Ui.Dim, 14); NameBox(ui, 170); ui.SameLine(); var clean = Wire.CleanName(_name, n.Least, n.Most); var busy = link.Queued || link.Outgoing is not null || link.Matched is not null;
        if (ui.Button("Change", 90, clean is null || clean == me.Name ? "" : busy ? LobbyLink.Words(LobbyWhy.Queued, null) : null) && clean is not null && link.Rename(clean)) app.Remember(app.Settings with { OnlineName = clean });
        ui.Space(); ui.Text("Play as"); if (ui.Tabs("side", ref _side, "Humans", "Bugs", "Either") && link.Queued) link.Queue(SideWords[_side]);
        if (link.Queued) { if (ui.Button("Leave the queue", 200)) link.Unqueue(); ui.Text("Waiting " + Time(now - link.QueuedSince), Ui.Dim, 14); }
        else if (ui.Button("Join the queue", 200, link.Matched is not null ? "" : null)) link.Queue(SideWords[_side]);
        ui.Text(_queue, Ui.Dim, 14);

        if (link.Matched is not null)
        {
            ui.Space(); ui.Text(_match, Ui.Glow); ui.Text(_matchSides, null, 14); ui.Text("Starting in " + Time(MathF.Max(0, (float)(link.StartsAt - now)) + 0.999), Ui.Dim, 14);
            if (ui.Button("Cancel", 120)) link.Unmatch();
        }
        if (link.Outgoing is { } o)
        {
            ui.Space(); ui.Text(_out, null, 14); ui.Text((o.Sent ? "Waiting for an answer " : "Sending ") + Time(MathF.Max(0, (float)(o.Until - now))), Ui.Dim, 14); if (ui.Button("Cancel", 120)) link.Cancel();
        }
        for (var i = 0; i < _cards.Count; i++)
        {
            var (card, who, sides, where) = _cards[i]; if (!link.Incoming.Contains(card)) continue;
            ui.Space(); ui.Text(who, Ui.Glow); ui.Text(sides, null, 14); ui.Text(where, Ui.Dim, 14);
            if (ui.IdButton("accept " + card.Other, "Accept", 90)) { link.Accept(card); break; } ui.SameLine(); if (ui.IdButton("decline " + card.Other, "Decline", 90)) { link.Decline(card); break; }
            ui.SameLine(); ui.Text(Time(MathF.Max(0, (float)(card.Until - now))), Ui.Dim, 14);
        }
        if ((link.Trouble ?? _trouble) is { } t) { ui.Space(); ui.Text(t, Ui.Glow, 14); }
        ui.Space(); ui.Space(); if (ui.Button("Leave the lobby", 200)) { Leave(); app.Menu.Shown = PlayMenu.Page.None; }
    }

    private void Players(Ui ui, LobbyLink link, LobbyPlayer me)
    {
        if (_to is { } to && link.Players.Find(p => p.Id == to) is { } target) Challenging(ui, link, target); else _to = null;
        ui.Text(_players, Ui.Glow, 14);
        ui.Cell(me.Name, 130, Ui.Dim); ui.SameLine(); ui.Cell(SideWord(me.Side), 64, Ui.Dim); ui.SameLine(); ui.Cell(StateWord(me.State), 100, Ui.Dim); ui.SameLine(); ui.Cell("you", 60, Ui.Dim);
        foreach (var (p, hidden, challengeId, hideId, resumeId, note, save) in _rows)
        {
            ui.Cell(p.Name, 130, hidden ? Ui.Dim : Ui.Bone); ui.SameLine(); ui.Cell(SideWord(p.Side), 64, Ui.Dim); ui.SameLine(); ui.Cell(StateWord(p.State), 100, Ui.Dim); ui.SameLine();
            string? off = p.State == LobbyState.War ? "At war" : p.State == LobbyState.Matched || link.Matched is not null ? "Busy" : link.Outgoing is not null ? LobbyLink.Words(LobbyWhy.One, null) : null;
            if (ui.IdButton(challengeId, "Challenge", 96, off)) { _to = p.Id; _chSide = _side == 1 ? 1 : 0; _planet = app.Settings.Planet is { Length: > 0 } pl ? pl : "1"; }
            ui.SameLine(); if (ui.IdButton(hideId, hidden ? "Show" : "Hide", 60)) Hide(p.Name, !hidden); // the rows are made again next frame
            if (note is not null)
            {
                ui.SameLine(); if (ui.IdButton(resumeId, "Resume", 80, off ?? (save ? null : "The war's save is gone."))) link.Challenge(p.Id, note.Side, note.Planet, note.Size, note.Match);
            }
        }
    }

    /// <summary>The challenge panel: your side, the planet (a name, or Surprise me) and its size; everything else is the game's own (no sliders: both play the same rules).</summary>
    private void Challenging(Ui ui, LobbyLink link, LobbyPlayer target)
    {
        ui.Text("Challenge " + target.Name, Ui.Glow); ui.Text("Play as", null, 14); ui.Tabs("challenge side", ref _chSide, "Humans", "Bugs");
        ui.Text("Planet (a name or a number)", null, 14); ui.TextBox("challenge planet", ref _planet, 210); ui.SameLine(); if (ui.Button("Surprise me")) _planet = Random.Shared.Next(1, 1000000).ToString(CultureInfo.InvariantCulture);
        ui.Text("Size", null, 14); ui.Tabs("challenge size", ref _chSize, SizeNames);
        if (ui.Button("Send", 120, link.Outgoing is not null ? LobbyLink.Words(LobbyWhy.One, null) : null) && link.Challenge(target.Id, _chSide == 1 ? Wire.Bugs : Wire.Humans, _planet, Sizes[Math.Clamp(_chSize, 0, Sizes.Length - 1)].Name)) _to = null;
        ui.SameLine(); if (ui.Button("Cancel", 120)) _to = null; ui.Space(12);
    }

    // ---- Words

    private void Words()
    {
        if (_link is not { } link || link.Version == _wordsOf) return; _wordsOf = link.Version; var c = link.Counts;
        _header = string.Create(CultureInfo.InvariantCulture, $"{c.Online} in the lobby. Queue: {c.Humans} Humans, {c.Bugs} Bugs, {c.Either} Either. {c.Wars} {(c.Wars == 1 ? "war" : "wars")} on.");
        _queue = string.Create(CultureInfo.InvariantCulture, $"In the queue: Humans {c.Humans}, Bugs {c.Bugs}, Either {c.Either}");
        _players = string.Create(CultureInfo.InvariantCulture, $"Players ({link.Players.Count + 1})");
        if (link.Matched is { } m)
        {
            var foe = m.Opponent?.Name ?? ""; var mine = Wire.SideOf(m.Side); var theirs = Wire.Other(mine); _match = $"Match found: {foe} ({SideName(theirs)})";
            _matchSides = $"You play the {SideName(mine)}. {foe} plays the {SideName(theirs)}." + (m.Resume is { Length: > 0 } ? $" Going on with your war on {m.Planet}." : $" Planet {m.Planet}, {SizeShown(m.Size)}.");
        }
        if (link.Outgoing is { } o) _out = o.Resume is not null ? $"You asked {o.Name} to go on with your war." : $"You challenged {o.Name}. You: {SideName(Wire.SideOf(o.Side))}. Planet {o.Planet}, {SizeShown(o.Size)}.";
        _cards.Clear();
        foreach (var k in link.Incoming)
        {
            var theirs = Wire.SideOf(k.Side); var mine = Wire.Other(theirs);
            _cards.Add((k, k.Resume is not null ? $"{k.Name} wants to go on with your war." : $"{k.Name} challenges you.", $"You: {SideName(mine)}. {k.Name}: {SideName(theirs)}.", k.Resume is not null ? $"Planet {k.Planet}" : $"Planet {k.Planet}, {SizeShown(k.Size)}"));
        }
        _menuLine = link.Incoming.Count > 0 ? _cards[^1].Who : "";
        // The Players rows (review 7): ids, hidden and Resume made here, not each frame for each row.
        _rows.Clear();
        foreach (var p in link.Players)
        {
            var note = _notes.Find(w => w.Opponent == p.Name); var save = note is not null && (Wire.SideOf(note.Side) != Side.Humans || File.Exists(SaveOf(note.Match)));
            _rows.Add(new Row(p, IsHidden(p.Name), "challenge " + p.Id, "hide " + p.Id, "resume " + p.Id, note, save));
        }
    }

    /// <summary>A Players row as drawn: the player, hidden by this PC, its button ids, the note of a war with them (or null) and whether that war's save is here.</summary>
    private readonly record struct Row(LobbyPlayer P, bool Hidden, string ChallengeId, string HideId, string ResumeId, WarNote? Note, bool Save);

    private static string SideName(Side side) => side == Side.Bugs ? "Bugs" : "Humans";
    private static string SideWord(string side) => side switch { Wire.Humans => "Humans", Wire.Bugs => "Bugs", Wire.Either => "Either", _ => "-" };
    private static string StateWord(string state) => state switch { LobbyState.Queue => "in the queue", LobbyState.Matched => "starting", LobbyState.War => "at war", _ => "in the lobby" };
    private static string SizeShown(string? size) => Array.Find(Sizes, s => s.Name == size)?.Shown ?? size ?? "";

    /// <summary>"1:12" for seconds, made once per second shown.</summary>
    private static string Time(double seconds) { var s = Math.Clamp((int)seconds, 0, Times.Length - 1); return Times[s] ??= string.Create(CultureInfo.InvariantCulture, $"{s / 60}:{s % 60:00}"); }
    private static readonly string?[] Times = new string?[6000];
}
