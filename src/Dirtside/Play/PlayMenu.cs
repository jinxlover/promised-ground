using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>The menu over the dimmed battle: new war, new battle, graphics, sound, the keys, and leaving. Outlives battles.</summary>
public sealed class PlayMenu(PlayApp app)
{
    public enum Page { None, NewWar, Load, Save, NewBattle, Graphics, Sound, Keys, Credits }
    private static readonly string[] Qualities = ["low", "normal", "high"];
    private float _bugs = app.Settings.Bugs, _men = app.Settings.Men, _scale = app.Settings.RenderScale; private string _seed = "7"; private int _quality = Array.IndexOf(Qualities, app.Settings.Quality);

    private readonly SavesPage _saves = new(app);
    public bool Open { get; set; } = true;
    /// <summary>Before anybody has begun to play: the battle behind goes on by itself.</summary>
    public bool Front { get; set; } = true;
    public Page Shown { get; set; }
    /// <summary>Something that went wrong, in plain words.</summary>
    public string? Trouble { get; set; }

    public NewWar War { get; } = new(app);

    /// <summary>A new war on the standard planet, with the tutorial.</summary>
    public void Learn() { app.Remember(app.Settings with { TutorialAsked = true }); app.Begin(app.Setup with { Seed = 1, War = WarSetup.Standard, Data = null, Save = null, Replay = null, Tutorial = true }); }

    public void Close() { Open = Front = false; Shown = Page.None; Trouble = null; }
    public void Show(Page page = Page.None) { Open = true; Shown = page; }

    public void Draw(Ui ui)
    {
        ui.Box(Vector2.Zero, ui.Size, new Vector4(0.002f, 0.002f, 0.0025f, Front ? 0.50f : 0.62f)); var left = MathF.Max(24, ui.Size.X * 0.045f); var top = MathF.Max(16, ui.Size.Y * 0.07f);
        ui.TextAt(new Vector2(left, top), Homes.Name.ToUpperInvariant(), Ui.Bone, 70); ui.Box(new Vector2(left + 3, top + 84), new Vector2(64, 4), Ui.Orange); ui.TextAt(new Vector2(left + 3, top + 92), Dirtside.GameVersion.Shown, Ui.Dim, 14); top += 112; // Build 5: "v0.1" small under the orange bar
        if (ui.Panel("menu", "", new Vector2(left, top), new Vector2(236, 0), movable: false))
        {
            const float w = 212; if (ui.Button(Front ? "Play this battle" : "Continue", w)) app.Continue(); if (ui.Button("New war", w)) Turn(Page.NewWar); ui.Call("menu.tutorial"); if (ui.Button("Tutorial", w)) Learn(); if (ui.Button("New battle", w)) Turn(Page.NewBattle); if (ui.Button("Load", w)) Turn(Page.Load); if (app.CanSave && ui.Button("Save", w)) Turn(Page.Save); ui.Space(6);
            if (ui.Button("Graphics", w)) Turn(Page.Graphics); if (ui.Button("Sound", w)) Turn(Page.Sound); if (ui.Button("Keys, how to play", w)) Turn(Page.Keys); if (ui.Button("Credits", w)) Turn(Page.Credits); ui.Space(6); if (ui.Button("Quit", w)) app.Quit();
        }
        ui.EndPanel();
        var offer = Front && Shown == Page.None && !KeysPage.Ask(ui, app, new Vector2(left + 252, top)) && !app.Settings.TutorialAsked; if (offer && ui.Panel("first start", "", new Vector2(left + 252, top), new Vector2(420, 0), false))
        {
            ui.Friendly = true; try { ui.Text("New to this game?", null, 24); ui.Text("The tutorial shows you everything, one step at a time. It needs no experience with games like this.", Ui.Bone, 17); ui.Space(); ui.Call("menu.learn"); if (ui.Button("Play the tutorial", 200)) Learn(); ui.SameLine(); if (ui.Button("No, thank you", 170)) app.Remember(app.Settings with { TutorialAsked = true }); }
            finally { ui.Friendly = false; }
        }
        if (offer) ui.EndPanel();
        if (Trouble is { } t) { if (ui.Panel("trouble", "", new Vector2(left, top + (app.CanSave ? 398 : 366)), new Vector2(236, 0), false)) ui.Text(t, Ui.Glow); ui.EndPanel(); }
        if (Shown == Page.None) return; var at = new Vector2(left + 252, top); if (Shown == Page.NewWar) { War.Draw(ui, at); return; } if (Shown is Page.Load or Page.Save) { if (Shown == Page.Save && !app.CanSave) Shown = Page.None; else _saves.Draw(ui, at, Shown == Page.Save); return; } var wide = MathF.Min(Shown is Page.Keys or Page.Credits ? 720 : 520, ui.Size.X - at.X - 16);
        if (ui.Panel("page " + Shown, "", at, new Vector2(wide, ui.Size.Y - at.Y - 16), false))
            switch (Shown)
            {
                case Page.NewBattle:
                    ui.Text("New battle", null, 22); ui.Space(); ui.Slider("bugs", "Bugs", ref _bugs, 500, 10000, "0"); ui.Slider("men", "People in the trench", ref _men, 100, 600, "0"); ui.Space();
                    ui.Text("Battle number"); ui.TextBox("seed", ref _seed, 180); ui.SameLine(); if (ui.Button("Surprise me")) _seed = Random.Shared.Next(1, 1000000).ToString(CultureInfo.InvariantCulture);
                    ui.Text("The same number gives the same land and the same battle.", Ui.Dim, 14); ui.Space(); if (_bugs > 6000) { ui.Text("This many bugs may run slower than real time.", Ui.Dim, 14); ui.Space(); }
                    if (ui.Button("Begin", 160)) Begin(); break;
                case Page.Graphics:
                    ui.Text("Graphics", null, 22); ui.Space(); ui.Text("Quality"); ui.Tabs("quality", ref _quality, "Low", "Normal", "High"); ui.Space(); var full = app.Settings.FullScreen; if (ui.Toggle("Full screen (F11)", ref full)) app.SetFullScreen(full); ui.Space();
                    ui.Text("Gore"); var gore = app.Settings.Gore; if (ui.Tabs("gore", ref gore, "Off", "Less", "Full")) app.SetGore(gore); ui.Space();
                    ui.Slider("scale", "Sharpness", ref _scale, 0.5f, 1, "0.00", "The share of the window's own resolution the battle is drawn at. Lower is faster and softer. Panels stay sharp."); ui.Space();
                    if (_quality == Array.IndexOf(Qualities, app.Settings.Quality) && _scale == app.Settings.RenderScale && !app.PictureIsOld) { ui.Text("In use now.", Ui.Dim, 14); ui.Text(app.CardWords, Ui.Dim, 14); break; }
                    if (ui.Button("Use these", 160)) app.SetGraphics(Qualities[_quality], _scale); ui.Text("The picture is made again, which takes a few seconds. Blood and scattered pieces on the ground are lost, the battle is not.", Ui.Dim, 14); break;
                case Page.Sound:
                    ui.Text("Sound", null, 22); ui.Space(); var v = app.Settings.Volume * 100; if (ui.Slider("volume", "Effects", ref v, 0, 100, "0")) app.SetVolume(v / 100); var mv = app.Settings.MusicVolume * 100; if (ui.Slider("music", "Music", ref mv, 0, 100, "0")) app.SetMusicVolume(mv / 100); ui.Space(); ui.Text("Effects: the battle, the bugs, the machines and the buttons. Music: the soundtrack.", Ui.Dim, 14); break;
                case Page.Credits:
                    ui.Text("Credits", null, 22); foreach (var l in Credits.Value) if (l == "") ui.Space(); else if (l.StartsWith("# ")) { ui.Space(); ui.Text(l[2..], Ui.Glow); } else ui.Text(l, null, 14); break;
                case Page.Keys: ui.Text("You command your people. The bugs leave you alone until your side shoots at them. Your squads shoot by themselves at any bug in range.", Ui.Dim, 14); ui.Space(); KeysPage.Draw(ui, app); break;
            }
        ui.EndPanel();
    }

    /// <summary>data/credits.txt, which also goes beside the licences in the public download.</summary>
    private static readonly Lazy<string[]> Credits = new(() => { try { return [.. File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Assets.AssetFolder.Find())!, "data", "credits.txt")).Select(l => l.TrimEnd())]; } catch (IOException) { return ["# BRUTAL", Brutal, "The list is missing: see the LICENSES folder."]; } });
    /// <summary>The licence wants these words on the credits (2.1).</summary>
    public const string Brutal = "BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.";

    private void Turn(Page page) => Shown = Shown == page ? Page.None : page;

    private void Begin()
    {
        // Words make a battle too: any text is a number.
        app.Remember(app.Settings with { Bugs = (int)_bugs, Men = (int)_men }); app.Begin(app.Setup with { Seed = NewWar.NumberOf(_seed), War = null, Bugs = (int)_bugs, Men = (int)_men });
    }
}
