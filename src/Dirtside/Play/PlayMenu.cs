using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>The menu over the dimmed battle: new game, load and save, graphics, sound, the keys, and leaving. Outlives battles. v0.1.2 (C0): no tutorial, no new battle;
/// the trench fight behind the menu is a picture only (nobody plays it). v0.1.5: Spectate battle, under New Game.</summary>
public sealed class PlayMenu(PlayApp app)
{
    public enum Page { None, NewWar, Load, Save, Graphics, Sound, Keys, Credits, Book, /* v0.3: the lobby (Play/OnlinePage.cs, mp-lobby) */ Online }
    private static readonly string[] Qualities = ["low", "normal", "high"];
    /// <summary>v0.2.1 (window): the Window tabs, in order, as PlaySettings.Window says them.</summary>
    private static readonly string[] Windows = ["windowed", "borderless", "full"];
    private float _scale = app.Settings.RenderScale; private int _quality = Array.IndexOf(Qualities, app.Settings.Quality);

    private readonly SavesPage _saves = new(app);
    public bool Open { get; set; } = true;
    /// <summary>Before anybody has begun to play: the battle behind goes on by itself.</summary>
    public bool Front { get; set; } = true;
    public Page Shown { get; set; }
    /// <summary>Something that went wrong, in plain words.</summary>
    public string? Trouble { get; set; }

    public NewWar War { get; } = new(app);
    /// <summary>v0.3 (mp-lobby): the Play Online page and its lobby link (lives while the menu is open).</summary>
    public OnlinePage Lobby { get; } = new(app);
    private readonly Net.CountPoll _count = new();
    /// <summary>v0.3: a question before leaving an online war ("Leaving counts as a loss.").</summary>
    private enum Ask { None, Leave, Quit }
    private Ask _ask;

    public void Close() { Open = Front = false; Shown = Page.None; Trouble = null; _ask = Ask.None; Lobby.Closed(); }
    /// <summary>v0.3: an online war is on and not over: the menu has the in-war buttons (plan 2.6) and leaving asks first.</summary>
    private bool AtOnlineWar => app.Setup.Online is { } on && !ReferenceEquals(on, _left) && !Front && app.Link?.State is not (Net.MatchState.Over or Net.MatchState.Closed);
    /// <summary>The online war this player left (it is over for them at once, whatever the link says yet).</summary>
    private Net.OnlineStart? _left;
    /// <summary>v0.3 (review 2): no saving by hand in an online war, over or not (plan: saving rule; docs/ONLINE.md 9).</summary>
    private bool CanSave => app.CanSave && app.Setup.Online is null;
    /// <summary>v0.3 (review 2): the war behind the menu is the online war this player left: no Continue back into it.</summary>
    private bool LeftWar => app.Setup.Online is { } on && ReferenceEquals(on, _left);
    /// <summary>v0.1.2 (app): the Graphics page shows what is in use again (the player's graphics were put back).</summary>
    public void Graphics() { _scale = app.Settings.RenderScale; _quality = Math.Max(0, Array.IndexOf(Qualities, app.Settings.Quality)); }
    private readonly FieldBook _book = new();
    public void Show(Page page = Page.None) { Open = true; Shown = page; }
    /// <summary>v0.3: the lobby page, connecting at once with the name last used if it isn't connected (the end panel's Back to the lobby; after leaving an online war).</summary>
    public void OpenLobby() { _ask = Ask.None; Show(Page.Online); if (!Lobby.Live && app.Settings.OnlineName != "") Lobby.Connect(); }

    public void Draw(Ui ui)
    {
        var now = Net.LobbyLink.Clock; Lobby.Frame(now); var online = AtOnlineWar; if (online && Shown is Page.NewWar or Page.Load or Page.Save or Page.Online) Shown = Page.None; var n = 0; var playTop = float.NaN;
        ui.Box(Vector2.Zero, ui.Size, new Vector4(0.002f, 0.002f, 0.0025f, Front ? 0.50f : 0.62f)); var left = MathF.Max(24, ui.Size.X * 0.045f); var top = MathF.Max(16, ui.Size.Y * 0.07f);
        ui.TextAt(new Vector2(left, top), Homes.Name.ToUpperInvariant(), Ui.Bone, 70); ui.Box(new Vector2(left + 3, top + 84), new Vector2(64, 4), Ui.Orange); ui.TextAt(new Vector2(left + 3, top + 92), Dirtside.GameVersion.Shown, Ui.Dim, 14); top += 112; // Build 5: "v0.1" small under the orange bar
        if (ui.Panel("menu", "", new Vector2(left, top), new Vector2(236, 0), movable: false))
        {
            const float w = 212; bool B(string words) { n++; return ui.Button(words, w); }
            if (online) // v0.3 (mp-lobby): an online war's menu (plan 2.6): no New Game, Play Online, Spectate, Load or Save; leaving asks first
            {
                if (B("Continue")) app.Continue(); if (B("Leave the war")) { _ask = Ask.Leave; Shown = Page.None; } ui.Space(6);
                if (B("Graphics")) Turn(Page.Graphics); if (B("Sound")) Turn(Page.Sound); if (B("Keys")) Turn(Page.Keys); if (B(FieldBook.Title)) Turn(Page.Book); ui.Space(6); if (B("Quit")) { _ask = Ask.Quit; Shown = Page.None; }
            }
            else
            {
                if (!Front && !LeftWar && B("Continue")) app.Continue(); if (B("New Game")) Turn(Page.NewWar); if (B("Play Online")) Turn(Page.Online); playTop = ui.RowTop; if (B("Spectate battle")) { Lobby.Leave(); app.Spectate(); } if (B("Load")) Turn(Page.Load); if (CanSave && B("Save")) Turn(Page.Save); ui.Space(6);
                if (B("Graphics")) Turn(Page.Graphics); if (B("Sound")) Turn(Page.Sound); if (B("Keys")) Turn(Page.Keys); if (B(FieldBook.Title)) Turn(Page.Book); if (B("Credits")) Turn(Page.Credits); ui.Space(6); if (B("Quit")) app.Quit();
            }
        }
        ui.EndPanel();
        if (!online && Shown != Page.Online && !float.IsNaN(playTop)) { _count.Frame(now); if (Shown == Page.None && _count.Words is { Length: > 0 } count) ui.TextAt(new Vector2(left + 246, playTop + 9), count, Ui.Dim, 14); } // v0.3: "12 online" beside Play Online, asked only while the main menu shows
        if (Front && Shown == Page.None && _ask == Ask.None) KeysPage.Ask(ui, app, new Vector2(left + 252, top));
        var below = top + 46 + 32 * n; // under the buttons (v0.1.2 (app), v0.1.5, v0.3: 32 a button)
        if (Shown != Page.Online && Lobby.MenuLine is { } call) { if (ui.Panel("lobby call", "", new Vector2(left, below), new Vector2(236, 0), false)) { ui.Text(call, Ui.Glow, 14); if (ui.Button("See", 100)) Turn(Page.Online); } ui.EndPanel(); below += 84; } // v0.3: a challenge waits while another page shows
        if (Trouble is { } t) { if (ui.Panel("trouble", "", new Vector2(left, below), new Vector2(236, 0), false)) ui.Text(t, Ui.Glow); ui.EndPanel(); }
        if (_ask != Ask.None) { Asking(ui, new Vector2(left + 252, top)); return; }
        if (Shown == Page.None) return; var at = new Vector2(left + 252, top); if (Shown == Page.Online) { Lobby.Draw(ui, at); return; } if (Shown == Page.NewWar) { War.Draw(ui, at); return; } if (Shown is Page.Load or Page.Save) { if (Shown == Page.Save && !CanSave) Shown = Page.None; else _saves.Draw(ui, at, Shown == Page.Save); return; } if (Shown == Page.Book) { _book.Draw(ui, at, app); return; } var wide = MathF.Min(Shown is Page.Keys or Page.Credits ? 720 : 520, ui.Size.X - at.X - 16);
        if (ui.Panel("page " + Shown, "", at, new Vector2(wide, ui.Size.Y - at.Y - 16), false))
            switch (Shown)
            {
                case Page.Graphics:
                    ui.Text("Graphics", null, 22); ui.Space(); ui.Text("Quality"); ui.Tabs("quality", ref _quality, "Low", "Normal", "High"); ui.Space(); ui.Text("Window"); var window = Array.IndexOf(Windows, app.Settings.Window); if (ui.Tabs("window", ref window, "Windowed", "Borderless", "Full screen")) app.SetWindow(Windows[Math.Max(0, window)]); ui.Text("F11: windowed and back", Ui.Dim, 14); ui.Space(); // v0.2.1 (window)
                    ui.Text("Gore"); var gore = app.Settings.Gore; if (ui.Tabs("gore", ref gore, "Off", "Less", "Full")) app.SetGore(gore); ui.Space();
                    ui.Slider("scale", "Sharpness", ref _scale, 0.5f, 1, "0.00", "Lower is faster and softer"); ui.Space();
                    if (_quality == Array.IndexOf(Qualities, app.Settings.Quality) && _scale == app.Settings.RenderScale && !app.PictureIsOld) { ui.Text("In use now.", Ui.Dim, 14); ui.Text(app.CardWords, Ui.Dim, 14); }
                    else { if (ui.Button("Use these", 160)) app.SetGraphics(Qualities[_quality], _scale); ui.Text("Blood and pieces on the ground are lost", Ui.Dim, 14); }
                    Screen(ui); break;
                case Page.Sound:
                    ui.Text("Sound", null, 22); ui.Space(); var ma = app.Settings.MasterVolume * 100; if (ui.Slider("master", "Master", ref ma, 0, 100, "0")) app.SetLevels(ma / 100, app.Settings.InterfaceVolume, app.Settings.AmbienceVolume); ui.Space(4);
                    var v = app.Settings.Volume * 100; if (ui.Slider("volume", "Effects", ref v, 0, 100, "0")) app.SetVolume(v / 100); var mv = app.Settings.MusicVolume * 100; if (ui.Slider("music", "Music", ref mv, 0, 100, "0")) app.SetMusicVolume(mv / 100);
                    var iv = app.Settings.InterfaceVolume * 100; if (ui.Slider("interface", "Interface", ref iv, 0, 100, "0")) app.SetLevels(app.Settings.MasterVolume, iv / 100, app.Settings.AmbienceVolume);
                    var av = app.Settings.AmbienceVolume * 100; if (ui.Slider("ambience", "Ambience", ref av, 0, 100, "0")) app.SetLevels(app.Settings.MasterVolume, app.Settings.InterfaceVolume, av / 100);
                    var cv = app.Settings.AircraftVolume * 100; if (ui.Slider("aircraft", "Aircraft", ref cv, 0, 100, "0")) app.SetAircraftVolume(cv / 100); ui.Space(); // v0.3.10 (issue 92)
                    var quiet = app.Settings.QuietBehind; if (ui.Toggle("Quiet when the window is not in front", ref quiet)) app.SetQuietBehind(quiet); break;
                case Page.Credits:
                    ui.Text("Credits", null, 22); foreach (var l in Credits.Value) if (l == "") ui.Space(); else if (l.StartsWith("# ")) { ui.Space(); ui.Text(l[2..], Ui.Glow); } else ui.Text(l, null, 14); break;
                case Page.Keys: KeysPage.Draw(ui, app); break;
            }
        ui.EndPanel();
    }

    /// <summary>data/credits.txt, which also goes beside the licences in the public download.</summary>
    private static readonly Lazy<string[]> Credits = new(() => { try { return [.. File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Assets.AssetFolder.Find())!, "data", "credits.txt")).Select(l => l.TrimEnd())]; } catch (IOException) { return ["# BRUTAL", Brutal, "The list is missing: see the LICENSES folder."]; } });
    /// <summary>The licence wants these words on the credits (2.1).</summary>
    public const string Brutal = "BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.";

    private void Turn(Page page) { _ask = Ask.None; Shown = Shown == page ? Page.None : page; if (Shown == Page.Graphics) Graphics(); }

    /// <summary>v0.3 (mp-lobby): Leave the war or Quit in an online war: it counts as a loss, so the menu asks first. Leaving goes back to the lobby.</summary>
    private void Asking(Ui ui, Vector2 at)
    {
        if (ui.Panel("ask leave", "", at, new Vector2(360, 0), false))
        {
            ui.Text("Leaving counts as a loss."); ui.Space();
            if (ui.Button(_ask == Ask.Quit ? "Quit" : "Leave", 140)) { var quit = _ask == Ask.Quit; _ask = Ask.None; _left = app.Setup.Online; app.Link?.Leave(); if (quit) app.Quit(); else OpenLobby(); }
            ui.SameLine(); if (ui.Button("Stay", 140)) _ask = Ask.None;
        }
        ui.EndPanel();
    }

    private static readonly float[] Sizes = [0.75f, 0.9f, 1, 1.1f, 1.25f, 1.5f]; private static readonly string[] SizeNames = ["75%", "90%", "100%", "110%", "125%", "150%"];
    private static readonly string[] LimitNames = [.. PlaySettings.Limits.Select(l => l == 0 ? "None" : l.ToString(System.Globalization.CultureInfo.InvariantCulture))];
    /// <summary>v0.1.2 (app; B13 gaps 59, 60, 62): the window's own settings, used at once: interface size, brightness, vsync, frame limit, colours.</summary>
    private void Screen(Ui ui)
    {
        var s = app.Settings; ui.Space();
        ui.Text("Interface size"); var near = 0; for (var i = 1; i < Sizes.Length; i++) if (MathF.Abs(Sizes[i] - s.UiSize) < MathF.Abs(Sizes[near] - s.UiSize)) near = i; if (ui.Tabs("ui size", ref near, SizeNames)) app.SetUiSize(Sizes[near]); ui.Space(); // steps, not a slider: the page grows under the mouse
        var bright = s.Brightness * 100; if (ui.Slider("brightness", "Brightness (%)", ref bright, PlaySettings.BrightLeast * 100, PlaySettings.BrightMost * 100, "0")) app.SetBrightness(bright / 100); ui.Space();
        var vsync = s.Vsync; if (ui.Toggle("Vsync", ref vsync)) app.SetVsync(vsync); ui.Space();
        ui.Text("Frame limit"); var limit = Math.Max(0, Array.IndexOf(PlaySettings.Limits, s.FrameLimit)); if (ui.Tabs("frame limit", ref limit, LimitNames)) app.SetFrameLimit(PlaySettings.Limits[limit]); ui.Space();
        ui.Text("Colours"); var colours = s.Colours == "redGreen" ? 1 : 0; if (ui.Tabs("colours", ref colours, "Usual", "Red-green safe")) app.SetColours(colours == 1 ? "redGreen" : "usual");
    }
}
