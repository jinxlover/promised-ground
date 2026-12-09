using System.Numerics;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>Plays the window by script: hidden, without a speaker, without touching the real mouse. Each step does something or checks something, then waits some frames.</summary>
public sealed partial class PlaySmoke(string folder, double minutes = 0)
{
    /// <summary>What the window is said to measure, when the script pretends it was minimised.</summary>
    public int2? Size { get; private set; }
    private PlayApp _app = null!; private GlfwWindow _window = null!; private readonly Queue<(int Wait, Action Do)> _steps = new(); private int _wait, _frames, _skipped, _checks; private readonly List<string> _wrong = []; private string? _capture;

    public void Attach(PlayApp app, GlfwWindow window) { _app = app; _window = window; app.Hands.Inside = true; app.Ui.Seen = []; if (Script is { } file) Read(file); else if (Only == "panels") Panels(); else if (Only == "dev") { Developer(); ToMenu(); Click("Quit"); Do(5, () => { }); } else if (Only == "crash") { Do(400, () => { }); Do(1, () => throw new InvalidOperationException("Broken on purpose, to see what the player is told.")); } else if (Only == "lost") { Do(200, () => { }); Do(1, () => throw new InvalidOperationException("The GPU did not finish the submitted work: ErrorDeviceLost (pretended)")); } else if (Only == "start") { Do(150, () => { }); Begun(); Click("Quit"); Do(5, () => { }); } else if (Only == "low") { Press("Escape"); Do(120, () => _app.Menu.Close()); Picture("only.png", 200); Press("Escape"); Click("Quit"); Do(5, () => { }); } else if (!Long) Write(); }
    /// <summary>What was true when the first battle stood there: the logo had its time, the credits are there, the mark of an unfinished start is gone.</summary>
    private void Begun() { Do(1, () => { Check(!_app.LogoUp, "the logo is still up"); Check(!File.Exists(Path.Combine(folder, "starting.txt")), "the start left its mark behind"); Console.WriteLine($"Logo {(_app.LogoShown > 0 ? $"shown for {_app.LogoShown:F1} s" : "NOT there")}; graphics {_app.Settings.Quality} at {_app.Settings.RenderScale}; {_app.Menu.Trouble ?? "nothing to tell"}"); }); Click("Credits"); Do(3, () => Check(_app.Ui.Find(PlayMenu.Brutal) is not null, "the copyright notice of BRUTAL isn't on the credits")); Picture("credits.png", 10); Click("Credits"); }
    /// <summary>"dev": only the developer panel's part. "crash": an error nobody catches.</summary>
    public string? Only { get; init; }

    private PlayContext C => _app.Context!;
    private Vector2 Map => new((float)(C.Camera.Focus.X + C.Live.OriginX), (float)(C.Camera.Focus.Z + C.Live.OriginZ));
    private void Do(int wait, Action what) => _steps.Enqueue((wait, what));
    private void Check(bool ok, string what) { _checks++; if (!ok) { _wrong.Add(what); Console.Error.WriteLine($"WRONG: {what}"); } }
    private void Picture(string name, int settle = 30) { Do(settle, () => { }); Do(2, () => { _capture = name; _app.Window.RequestCapture(); }); }
    private void Hold(string key, int frames) { Do(frames, () => _app.Hands.Key(key, true)); Do(2, () => _app.Hands.Key(key, false)); }
    private void Press(string key) => Hold(key, 2);
    /// <summary>v0.1.1b (tutorial-run note 20): Esc first lets go of what is in hand and closes panels, so the menu may take up to three presses. Presses Esc until it is open.</summary>
    private void ToMenu() { for (var i = 0; i < 3; i++) { Do(2, () => { if (!_app.Menu.Open) _app.Hands.Key("Escape", true); }); Do(2, () => _app.Hands.Key("Escape", false)); } }
    private void Mouse(Func<Vector2> points, int wait = 2) => Do(wait, () => _app.Hands.Move(points() * _app.Ui.Scale));
    private void Button(int b, int wait = 2) { Do(wait, () => _app.Hands.Button(b, true)); Do(3, () => _app.Hands.Button(b, false)); }
    /// <summary>Clicks the button with these words, wherever the interface drew it.</summary>
    private void Click(string words) { Mouse(() => Where(words), 3); Button(0); }
    private Vector2 Where(string words) { var at = _app.Ui.Find(words); Check(at is not null, $"\"{words}\" is on no panel"); return at ?? new Vector2(5); }

    /// <summary>Waits for something, at most so many frames.</summary>
    private void Until(int most, Func<bool> so, string what) { Do(0, () => { _until = so; _left = most; _what = what; }); Do(1, () => { }); }
    private Func<bool>? _until; private int _left; private string _what = "";

    // A panel and lines on the ground, as the other parts make them: what IUi promises.
    private bool _panel; private int _tab; private bool _on = true; private string _words = "hello"; private readonly float[] _numbers = [.. Enumerable.Range(0, 24).Select(i => i * 4f)]; private Vector2 _ring;
    public void Draw(Ui ui)
    {
        // The script's own mark where its mouse is (the real cursor is never in a capture). v0.1.8 (fp, round 15): not while direct control has caught the cursor; the game hides
        // it then, and the mark beside the crosshair read as a second cursor in every first-person picture.
        if (Script is not null && !_app.Hands.Caught) { var m = _app.Hands.At / ui.Scale; ui.Line2(m - new Vector2(9, 0), m + new Vector2(9, 0), new Vector4(0, 1, 1, 1), 2); ui.Line2(m - new Vector2(0, 9), m + new Vector2(0, 9), new Vector4(0, 1, 1, 1), 2); }
        if (!_panel) return; ui.Ring(_ring, 14, Ui.Glow, 3); ui.Ring(_ring, 11, Ui.Bone, 3, 0.4f); ui.Line(_ring + new Vector2(-25, -30), _ring + new Vector2(-25, 30), Ui.Glow, 3); ui.Word(_ring, 3, "a word over the ground", Ui.Bone); ui.Line2(new Vector2(300, 700), new Vector2(420, 760), Ui.Bone, 1.5f);
        if (ui.Panel("test", "Numbers", new Vector2(1180, 120), new Vector2(430, 420)))
        {
            ui.Tabs("t", ref _tab, "Weapons", "Bodies", "Bugs", "Squads"); ui.Text("Longer words are broken into lines by themselves where the panel ends, so nobody has to count letters."); ui.Toggle("A switch", ref _on); ui.SameLine(); ui.Button("Put back"); ui.TextBox("w", ref _words);
            for (var i = 0; i < _numbers.Length; i++) ui.Slider("n" + i, "Number " + i, ref _numbers[i], 0, 100, "0.0", "What number " + i + " does, in plain words.");
        }
        ui.EndPanel();
    }

    private void Write()
    {
        double t = 0; Vector2 f = default, g = default; float n = 0; Vector2 Part(float x, float y) => _app.Ui.Size * new Vector2(x, y);

        // The menu, over a battle that runs.
        Mouse(() => Part(0.6f, 0.5f)); Do(120, () => { Check(_app.Menu.Open && _app.Menu.Front, "the menu isn't there at the start"); t = C.Time; }); Do(1, () => Check(C.Time > t + 1, "the battle doesn't run behind the menu")); Picture("menu.png");
        Begun(); Click(KeysPage.Wasd); Click("Keys"); Picture("keys.png", 10); Click("Graphics"); Picture("graphics.png", 10); Click("Sound"); Click("New Game"); Do(1, () => Check(_app.Menu.Shown == PlayMenu.Page.NewWar, "the page for a new game didn't open"));
        // v0.1.2 (C0): "New battle" and "Play this battle" are gone; the smoke begins a new game.
        Picture("new.png", 10); Click("Begin"); Do(60, () => { });
        Do(1, () => { Check(_app.Battles == 2, $"no second battle ({_app.Battles})"); Check(!_app.Menu.Open, "the menu stayed open"); });

        // The camera.
        Mouse(() => Part(0.5f, 0.6f)); Do(1, () => f = Map); Hold("W", 30); Do(1, () => { Check(Map.X < f.X - 10, "W didn't go west"); f = Map; }); Hold("Right", 30); Do(1, () => { Check(Vector2.Distance(Map, f) > 10, "the arrow didn't move the view"); n = C.Camera.YawDeg; }); Hold("E", 30); Do(1, () => Check(MathF.Abs(C.Camera.YawDeg - n) > 20, "E didn't turn")); Hold("Q", 30);
        Mouse(() => Part(0.7f, 0.65f)); Do(1, () => { n = C.Camera.ViewWidthMetres; g = C.Ground(Part(0.7f, 0.65f)) ?? new Vector2(9999); }); Do(60, () => _app.Hands.Wheel(4));
        Do(1, () => { var now = C.Ground(Part(0.7f, 0.65f)); Check(C.Camera.ViewWidthMetres < n * 0.6f, "the wheel didn't go nearer"); Check(now is { } p && Vector2.Distance(p, g) < 4, $"the ground under the cursor moved while zooming ({g} to {now})"); });
        Do(60, () => _app.Hands.Wheel(60)); Do(1, () => { Check(MathF.Abs(C.Camera.ViewWidthMetres - 12) < 0.5f, $"nearest is {C.Camera.ViewWidthMetres}, not 12 m"); var e = C.Camera.Position(1.78f); Check(e.Y > C.Battle.Ground(e.X, e.Z) + 2, "the eye is in the ground"); });
        Do(60, () => _app.Hands.Wheel(-100)); Do(1, () => Check(C.Camera.ViewWidthMetres > 600, "the whole field can't be seen")); Picture("field.png"); Press("Home"); Do(70, () => { }); Do(1, () => { Check(C.Camera.ViewWidthMetres is > 150 and < 300, "Home didn't go to the ship"); /* v0.1.2: a war, so Home is the ship */ f = Map; });
        Do(2, () => { n = C.Camera.YawDeg; _app.Hands.Button(2, true); }); Mouse(() => Part(0.5f, 0.5f), 4); Do(2, () => _app.Hands.Button(2, false)); Do(1, () => { Check(MathF.Abs(MathF.IEEERemainder(C.Camera.YawDeg - n, 360)) > 5 && Vector2.Distance(Map, f) < 1, "the middle button didn't turn the view, or moved it"); f = Map; });
        Mouse(() => Part(0.7f, 0.6f)); Do(2, () => { _app.Hands.Key("Alt", true); _app.Hands.Button(2, true); }); Mouse(() => Part(0.5f, 0.5f), 4); Do(2, () => { _app.Hands.Button(2, false); _app.Hands.Key("Alt", false); }); Do(1, () => { Check(Vector2.Distance(Map, f) > 5, "Alt and the middle button didn't drag the land"); f = Map; });
        Mouse(() => new Vector2(0, _app.Ui.Size.Y / 2), 20); Mouse(() => Part(0.5f, 0.5f)); Do(1, () => Check(Vector2.Distance(Map, f) > 8, "the edge of the screen didn't move the view")); Press("Home"); Do(70, () => { });

        // Pointing at somebody finds him, and the ground he stands on.
        Do(1, () =>
        {
            foreach (ref readonly var b in C.Battle.Bodies)
            {
                if (b.Side != Side.Humans || b.Act == Act.Dead || b.Carrier >= 0) continue; var at = new Vector2((float)b.X, (float)b.Z); if (!_app.Ui.Project!(at, b.Lift + 0.9f, out var q) || q.X < 300 || q.Y < 200 || q.X > _app.Ui.Size.X - 300 || q.Y > _app.Ui.Size.Y - 200) continue;
                var found = C.Pick(q, 12); Check(found >= 0, "nobody was found under the cursor"); var ground = C.Ground(q); Check(ground is { } p && Vector2.Distance(p, at) < 6, $"the ground under the cursor is {ground}, the soldier stands at {at}"); return;
            }
            Check(false, "no soldier in the picture");
        });

        Commanding();

        // Pause and speed, by key and by button.
        Press("Space"); Do(20, () => t = C.Time); Do(1, () => Check(C.Speed == 0 && C.Time == t, "Space didn't pause")); Press("Space"); Press("Equal"); Do(60, () => t = C.Time); Do(1, () => Check(C.Speed == 2 && C.Time - t is > 1 and < 2.1, $"at speed 2 a second of frames gave {C.Time - t:F2} s of battle"));
        Press("Minus"); Press("Minus"); Press("Minus"); Do(1, () => Check(C.Speed == 0.25f, $"three steps slower than 2x is {C.Speed}")); Click("4x"); Do(300, () => Check(C.Speed == 4, "the button 4x did nothing")); Click("1x"); Press("Home"); Picture("playing.png", 90);
        Do(1, () => { var s = _app.Sound!; Check(s.Heard > 50, $"only {s.Heard} sounds were made"); Check(s.Audio.Failure is null, $"sound failed: {s.Audio.Failure}"); }); Mouse(() => Part(0.5f, 0.5f)); Do(90, () => _app.Hands.Wheel(9)); Picture("near.png");

        // The panel: tip, typing, scrolling, dragging, folding; what happens in it doesn't reach the ground.
        Do(1, () => { _ring = Map; _panel = true; }); Mouse(() => Where("Number 3"), 60); Picture("panel.png", 1); Do(1, () => { n = C.Camera.ViewWidthMetres; Check(C.Ground(Where("Number 3")) is null, "the ground answers through a panel"); g = Where("Number 5"); }); Do(20, () => _app.Hands.Wheel(-2)); Do(1, () => Check(Where("Number 5").Y < g.Y - 60 && C.Camera.ViewWidthMetres == n, "the wheel didn't scroll the panel, or went through it"));
        Mouse(() => Where("Number 5") + new Vector2(375, 0)); Button(0); Do(2, () => _app.Hands.Type("77.5x")); Press("Backspace"); Press("W"); Press("Enter"); Do(1, () => Check(_numbers[5] == 77.5f, $"77.5 was typed, the number is {_numbers[5]}"));
        Do(1, () => g = Where("Numbers")); Mouse(() => g); Do(2, () => _app.Hands.Button(0, true)); Mouse(() => g + new Vector2(-300, 80), 3); Do(3, () => _app.Hands.Button(0, false)); Do(1, () => Check(Vector2.Distance(Where("Numbers"), g + new Vector2(-300, 80)) < 3, $"the panel was dragged from {g} to {Where("Numbers")}")); Button(0); Do(1, () => { _app.Ui.Seen!.Remove("Number 5"); }); Do(1, () => { }); Do(1, () => { Check(_app.Ui.Find("Number 5") is null, "a click on the title didn't fold the panel"); _panel = false; });

        Balance();

        // Esc waits. Other graphics in the middle of a battle.
        ToMenu(); Do(20, () => { Check(_app.Menu.Open, "Esc didn't open the menu"); t = C.Time; }); Do(1, () => Check(C.Time == t, "the battle went on under the menu")); Click("Graphics"); Click("Low"); Click("Use these"); Do(30, () => { });
        Do(1, () => Check(_app.Settings.Quality == "low" && _app.Battles == 3 && C.Live.Quality.Name == "low", "the graphics weren't changed")); Press("Escape"); Press("Escape"); Do(30, () => Check(!_app.Menu.Open, "Esc didn't close the menu"));

        // Another shape of window, then none at all, then back.
        Do(20, () => _window.Size = new int2(1280, 800)); Do(1, () => Check(_app.Window.Width == 1280 && _app.Window.Height == 800, "the window's size wasn't followed")); Picture("small.png"); Do(20, () => Size = new int2(0, 0)); Do(20, () => Size = null); Do(20, () => _window.Size = new int2(1600, 900)); Do(1, () => Check(_app.Window.Width == 1600 && _skipped >= 15, "minimising and coming back went wrong"));

        // A small battle to its end, and again.
        Do(2, () => C.Begin(new PlaySetup(3, 60, 120))); Do(5, () => { Check(_app.Battles == 4, "a part couldn't begin a battle"); C.Speed = 4; }); Until(4000, () => _app.Ui.Find("Keep watching") is not null, "the end wasn't told"); Picture("end.png", 5); Click("Again"); Do(5, () => { }); Do(1, () => Check(_app.Battles == 5 && C.Setup.Bugs == 60, "Again didn't begin the same battle"));
        Do(10, () => _window.Maximize()); Do(1, () => Check(_app.Window.Width == _window.FramebufferSize.X && !_window.Visible, "the largest window went wrong"));
        Developer(); ToMenu(); Click("Quit"); Do(5, () => { });
    }

    /// <summary>Before each frame of a battle. False when the script is over.</summary>
    public bool Before()
    {
        Note(); if (++_frames > (Script is null ? 22000 : 70000) && !Long && !RealTime) { Check(false, "the script took too long"); return false; } if (_until is { } u) { if (u()) _until = null; else if (--_left < 0) { Check(false, _what); _until = null; } else return true; } if (_wait-- > 0) return true; if (Long && _steps.Count == 0) PlayOn(); if (!_steps.TryDequeue(out var s)) { Check(false, "Quit didn't quit"); return false; } _wait = s.Wait - 1; s.Do(); return true;
    }
    public void Skipped() => _skipped++;
    public void After()
    {
        if (_capture is not null && _app.Context is not null) { var (w, h, rgba) = _app.Window.TakeCapture(); var p = Path.Combine(folder, _capture); _saving.Add(Task.Run(() => PngWriter.Save(p, w, h, rgba))); Console.WriteLine($"Wrote {p} ({w}x{h})"); _capture = null; } // v0.1.3 (perf, playtest 11): the picture is written off the game's thread, so its 300 ms is not booked as a slow frame
        Watch();
    }

    private readonly List<Task> _saving = [];

    public int Result(GpuContext gpu)
    {
        try { Task.WaitAll([.. _saving]); } catch (AggregateException e) { Check(false, "a picture was not written: " + e.InnerException?.Message); }
        Check(_steps.Count <= 1, $"the script stopped early, {_steps.Count} steps left"); Check(!_window.Visible, "the window was shown"); Check(gpu.ValidationErrorCount == 0, $"{gpu.ValidationErrorCount} validation errors"); var s = _app.Sound!.Audio; var stats = s.State().Stats;
        Console.WriteLine($"{_frames} frames, {_checks} checks, {_wrong.Count} wrong. Sound: {s.Device}, {_app.Sound.Heard} sent, {stats.Started} played, {stats.Dropped} dropped, {stats.Stolen} gave way, at most {stats.PeakVoices} at once, {stats.Seeks} jumps, {stats.Merged} merged."); return _wrong.Count == 0 ? 0 : 1;
    }
}
