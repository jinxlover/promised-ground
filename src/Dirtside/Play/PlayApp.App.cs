using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (app): the window's own settings (interface size, brightness, vsync, frame limit, the volumes, quiet behind, colours), the frame's time for the rules
/// and the real speed, the end of a war (its words, the war's time and its Numbers), and the log's once-a-minute supply line.
/// </summary>
public sealed partial class PlayApp
{
    // ---- The player's settings, used at once

    /// <summary>Puts the window's settings to work: interface size, brightness, colours, vsync (the swapchain is built again when it changes).</summary>
    private void Apply(PlaySettings s, bool first = false)
    {
        Ui.SizeShare = s.UiSize; Picture.Brightness = s.Brightness; Palette.Use(s.Colours);
        if (_swapchain.Vsync != s.Vsync || first) { var was = _swapchain.Vsync; _swapchain.Vsync = s.Vsync; if (!first || was != s.Vsync) if (_swapchain.Width > 0 && _swapchain.Height > 0) _swapchain.Rebuild(_swapchain.Width, _swapchain.Height); }
    }
    private void Use(PlaySettings s) { Remember(s); Apply(s); }
    /// <summary>A slider's value while it is dragged: used at once, written to the file when the game closes (as the volumes are).</summary>
    private void Try(PlaySettings s) { Settings = s; Apply(s); }
    public void SetUiSize(float share) => Use(Settings with { UiSize = Math.Clamp(share, PlaySettings.UiLeast, PlaySettings.UiMost) });
    public void SetBrightness(float b) => Try(Settings with { Brightness = Math.Clamp(b, PlaySettings.BrightLeast, PlaySettings.BrightMost) });
    public void SetVsync(bool on) => Use(Settings with { Vsync = on });
    public void SetFrameLimit(int fps) => Use(Settings with { FrameLimit = Array.IndexOf(PlaySettings.Limits, fps) >= 0 ? fps : 0 });
    public void SetColours(string name) => Use(Settings with { Colours = name is "redGreen" ? name : "usual" });
    /// <summary>The Master, Interface and Ambience sliders (0..1), and "Quiet when the window is not in front".</summary>
    public void SetLevels(float master, float face, float ambience) => Settings = Settings with { MasterVolume = Math.Clamp(master, 0, 1), InterfaceVolume = Math.Clamp(face, 0, 1), AmbienceVolume = Math.Clamp(ambience, 0, 1) };
    /// <summary>v0.3.10 (issue 92): the Aircraft slider (0..1).</summary>
    public void SetAircraftVolume(float share) => Settings = Settings with { AircraftVolume = Math.Clamp(share, 0, 1) };
    public void SetQuietBehind(bool on) => Remember(Settings with { QuietBehind = on });

    /// <summary>The master level now: the slider, and nothing while the window is behind another (when the player asked for that).</summary>
    private float Master() => Settings.QuietBehind && !_hands.Focused ? 0 : Settings.MasterVolume;

    /// <summary>The frame limit: the frame waits until its share of a second is over (sleeping, then a short spin for the last millisecond).</summary>
    private void Limit(Stopwatch watch)
    {
        if (Settings.FrameLimit <= 0) { _frameAt = watch.Elapsed.TotalSeconds; return; }
        if (!_fineTimer) { _fineTimer = true; if (OperatingSystem.IsWindows()) try { _ = TimeBeginPeriod(1); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { } } // review: Windows sleeps in 15.6 ms steps unless asked for 1 ms
        var next = _frameAt + 1.0 / Settings.FrameLimit; var now = watch.Elapsed.TotalSeconds; if (next < now - 0.25) next = now; // far behind: no catching up
        while ((now = watch.Elapsed.TotalSeconds) < next) { if (next - now > 0.002) Thread.Sleep(1); else Thread.SpinWait(64); }
        _frameAt = next;
    }
    private double _frameAt; private bool _fineTimer;
    [System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] private static extern uint TimeBeginPeriod(uint ms);

    // ---- The rules' share of a frame (3-hour run issue 11)

    /// <summary>Milliseconds one frame may spend on the rules (data/interface.json app.frameBudgetMs).</summary>
    public static double Budget => Math.Clamp(InterfaceData.Now.App.FrameBudgetMs, 4, 200);
    /// <summary>v0.3.7 (pace, F03): what a tick took in the last batches, without Show: measuring only (the state line). Fast time no longer guesses from it (PlayApp.Steer).</summary>
    private double _msPerTick;

    /// <summary>The speed the war really ran at over the last half second (1x = 20 ticks a second), and whether it is short of the speed chosen.</summary>
    public float RealSpeed { get; private set; } = 1;
    private long _realTick = -1; private double _realAt; private string _realWords = ""; private int _realShown = -1;

    /// <summary>After the frame's ticks: the first war tick (the player's graphics back), the real speed, the log's minute line.</summary>
    private void Ticked(PlayContext c)
    {
        if (!_warTicked && _sim is IWar { AtWar: true } && _told >= 1) GoodStart();
        var now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; if (_realTick < 0 || _told < _realTick) { _realTick = _told; _realAt = now; }
        else if (now - _realAt >= 0.5) { RealSpeed = (float)((_told - _realTick) / (now - _realAt) / ISimView.TicksPerSecond); _realTick = _told; _realAt = now; }
        if (c.War is { } war && _told / WarRecords.Minute != _minuteLogged) { _minuteLogged = _told / WarRecords.Minute; if (_told >= WarRecords.Minute) SupplyLine(war); }
    }
    private long _minuteLogged = -1;

    /// <summary>v0.3.2 (playtest, item 6): the rules slowed fast time to 1x by themselves and the player hasn't chosen since.</summary>
    private bool SlowedNow(PlayContext c) => _link is null && _wanted > 1 && c.Speed == 1;
    /// <summary>v0.3.2 (playtest, item 6): under the speed buttons while slowed, in amber: why ("Slowed: fighting"). The speed that was chosen is underlined dim (HudStrip).</summary>
    private void SlowedLine(PlayContext c, Ui ui)
    {
        if (SlowedShows(c)) ui.TextAt(SpeedAt, _slowWhy, Palette.Warn, UiStyle.TextSmall);
    }
    /// <summary>Under the speed buttons, while fast time can't keep up: the speed it really runs at.</summary>
    private void RealSpeedLine(PlayContext c, Ui ui) { if (RealSpeedShows(c)) ui.TextAt(SpeedAt, _realWords, Ui.Dim, UiStyle.TextSmall); }
    // v0.3.10 (comments-bubble): whether each line shows is asked twice: before the labels, which leave its place free (PlayApp.Notices.cs), and as it is drawn.
    private Vector2 SpeedAt => new(_strip.Right.X + UiStyle.Pad, _strip.Right.W + 4);
    private bool SlowedShows(PlayContext c) => SlowedNow(c) && !_menu.Open && _slowWhy != "";
    private bool RealSpeedShows(PlayContext c)
    {
        if (c.Speed <= 1 || _menu.Open || RealSpeed >= c.Speed * Math.Clamp(InterfaceData.Now.App.RealSpeedBelow, 0.1f, 1)) return false; var shown = (int)MathF.Round(RealSpeed);
        if (shown != _realShown) { _realShown = shown; _realWords = string.Create(CultureInfo.InvariantCulture, $"Real speed {Math.Max(0, shown)}x"); }
        return true;
    }

    // ---- The log (3-hour run issue 18): once a minute, the supply

    private BuildingNow[] _logBuildings = new BuildingNow[IWar.MostBuildings]; private readonly StringBuilder _line = new(512); private readonly Dictionary<(int Kind, string Why), int> _waits = [];
    /// <summary>"Supply: 40 labourers, 22 at work, 6 carrying, 12 idle. Waiting: Ore Mine x2 (Waiting for labourers); Gun works (Needs Iron)."</summary>
    private void SupplyLine(IWar war)
    {
        var w = war.War; var carrying = Math.Max(0, w.Carrying); var idle = Math.Max(0, w.LabourersIdle); var work = Math.Max(0, w.Labourers - idle - carrying);
        if (_logBuildings.Length < IWar.MostBuildings) _logBuildings = new BuildingNow[IWar.MostBuildings]; var n = war.CopyBuildings(_logBuildings); _waits.Clear();
        for (var i = 0; i < n; i++) { ref readonly var b = ref _logBuildings[i]; if (b.Side != Dirtside.Sim.Side.Humans || b.Ruin || b.Built < 1 || string.IsNullOrEmpty(b.Why)) continue; var key = (b.Kind, b.Why); _waits[key] = _waits.GetValueOrDefault(key) + 1; }
        _line.Clear().Append(CultureInfo.InvariantCulture, $"Supply: {w.Labourers} labourers, {work} at work, {carrying} carrying, {idle} idle. ");
        if (_waits.Count == 0) _line.Append("Nothing waits.");
        else { _line.Append("Waiting: "); var first = true; foreach (var ((kind, why), many) in _waits.OrderBy(x => x.Key.Kind).ThenBy(x => x.Key.Why, StringComparer.Ordinal)) { if (!first) _line.Append("; "); first = false; _line.Append(kind < war.BuildingKinds.Count ? war.BuildingKinds[kind].Shown : "?"); if (many > 1) _line.Append(CultureInfo.InvariantCulture, $" x{many}"); _line.Append(" (").Append(why).Append(')'); } _line.Append('.'); }
        GameLog.Say(Area.Game, _line.ToString());
    }

    // ---- The end of a war (B13 gaps 56, 57)

    /// <summary>v0.2.1: whether the person won: the Hive fell and they play the humans, or the ship fell and they play the bugs. The rules' Won and Lost stay the humans' (the tools read them).</summary>
    public static bool PlayerWon(BattleEnd end, Dirtside.Sim.Side player) => player == Dirtside.Sim.Side.Bugs ? end == BattleEnd.Lost : end is BattleEnd.Won or BattleEnd.SaidWon;
    /// <summary>v0.2.1: by the side the person plays; the humans' words are as before.</summary>
    public static string EndWords(BattleEnd end, Dirtside.Sim.Side player) => player == Dirtside.Sim.Side.Bugs && end is BattleEnd.Won or BattleEnd.Lost ? EndWords(end) + (PlayerWon(end, player) ? ". You have won" : ". You have lost") : EndWords(end);
    /// <summary>The end's words: the real ends of a war ("The Hive has fallen", "The ship has fallen"), a battle's, and the cheats' own.</summary>
    public static string EndWords(BattleEnd end) => end switch
    {
        BattleEnd.Won => "The Hive has fallen", BattleEnd.Lost => "The ship has fallen", BattleEnd.SaidWon => "You have won (you said so)", BattleEnd.SaidLost => "You have lost (you said so)",
        BattleEnd.NoPeople => "The trench has fallen", BattleEnd.NoBugs => "Every bug is dead", _ => "The bugs are going home",
    };

    private bool _numbersOpen; private string _endTitle = "", _endLine = ""; private (string Name, string Value)[] _numbers = [];
    private void Ending(Ui ui)
    {
        if (Real is not { } s) return; var end = s.End; if (end == BattleEnd.None || _endSeen && end == _endWas) return;
        if (end != _endWas) { GameLog.Say(Area.Rules, $"The battle has ended: {end}"); _endSeen = false; _endWas = end; _numbersOpen = false; Ended(end); }
        const float wide = 460;
        if (ui.Panel("end", "", new Vector2((ui.Size.X - wide) / 2, ui.Size.Y * 0.16f), new Vector2(wide, 0), movable: false))
        {
            ui.Text(_endTitle, null, 24); ui.Text(_endLine);
            if (_numbersOpen) { ui.Space(); foreach (var (name, value) in _numbers) ui.Pair(name, value, 260); }
            ui.Space(); if (ui.Button("Keep watching", 136)) _endSeen = true; ui.SameLine();
            if (s.AtWar) { if (ui.Button(_numbersOpen ? "Numbers  (open)" : "Numbers", 136)) _numbersOpen = !_numbersOpen; } else if (ui.Button("Again", 136)) Begin(Setup);
            ui.SameLine(); if (ui.Button("New Game", 136)) { _endSeen = true; _menu.Show(PlayMenu.Page.NewWar); }
        }
        ui.EndPanel();
    }

    /// <summary>The end's words and numbers, made once when it ends.</summary>
    private void Ended(BattleEnd end)
    {
        var s = Real!; var t = s.Tally; _endTitle = EndWords(end, s.PlayerSide);
        if (s.AtWar) { _endLine = string.Create(CultureInfo.InvariantCulture, $"War time {Saves.Hours(s.Tick / (double)ISimView.TicksPerSecond)}. {t.MenLost:N0} people and {t.BugsLost:N0} bugs died."); _numbers = Numbers(s); return; }
        _endLine = $"{(end == BattleEnd.NoPeople ? "Nobody is left who can fight. " : end == BattleEnd.BugsGoHome ? "Every nest has given up. " : "")}{(int)_time / 60} min {(int)_time % 60} s. {t.MenLost} people and {t.BugsLost} bugs died."; _numbers = [];
    }

    /// <summary>The war's Numbers (B13 gap 57): numbers only, no praise.</summary>
    public static (string Name, string Value)[] Numbers(BattleSim s)
    {
        var r = s.Records; var t = s.Tally; var (bolt, blast, fire) = s.BugsKilledBy(); static string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);
        return [("People sent", N(r.Sent)), ("People lost", N(t.MenLost)), ("Wounded saved", N(r.Saved)), ("Killed by our own fire", N(r.OwnFire)),
            ("Bugs killed by bolt", N(bolt)), ("Bugs killed by blast", N(blast)), ("Bugs killed by fire", N(fire)),
            ("Buildings built", N(r.Built)), ("Buildings lost", N(r.Lost)), ("Ore dug", N(s.OreDug)), ("Shells fired", N(r.ShellsFired)),
            ("People lost to", Records.LostTo(r) is { Length: > 0 } to ? to : "nothing"), ("Vehicles lost", N(r.VehiclesLost)), ("Bugs seen", N(r.BugsSeen))]; // v0.3.2 (playtest, item 7)
    }
}
