using System.Numerics;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>Plays the window by script: hidden, without a speaker, without touching the real mouse. Each step does something or checks something, then waits some frames.</summary>
public sealed partial class PlaySmoke(string folder)
{
    /// <summary>What the window is said to measure, when the script pretends it was minimised.</summary>
    public int2? Size { get; private set; }
    private PlayApp _app = null!; private GlfwWindow _window = null!; private readonly Queue<(int Wait, Action Do)> _steps = new(); private int _wait, _frames, _skipped, _checks; private readonly List<string> _wrong = []; private string? _capture;

    public void Attach(PlayApp app, GlfwWindow window) { _app = app; _window = window; app.Hands.Inside = true; app.Ui.Seen = []; Write(); }

    private PlayContext C => _app.Context!;
    private Vector2 Map => new(C.Camera.Focus.X, C.Camera.Focus.Z);
    private void Do(int wait, Action what) => _steps.Enqueue((wait, what));
    private void Check(bool ok, string what) { _checks++; if (!ok) { _wrong.Add(what); Console.Error.WriteLine($"WRONG: {what}"); } }
    private void Picture(string name, int settle = 30) { Do(settle, () => { }); Do(2, () => { _capture = name; _app.Window.RequestCapture(); }); }
    private void Hold(string key, int frames) { Do(frames, () => _app.Hands.Key(key, true)); Do(2, () => _app.Hands.Key(key, false)); }
    private void Press(string key) => Hold(key, 2);
    private void Mouse(Func<Vector2> points, int wait = 2) => Do(wait, () => _app.Hands.Move(points() * _app.Ui.Scale));
    private void Button(int b, int wait = 2) { Do(wait, () => _app.Hands.Button(b, true)); Do(3, () => _app.Hands.Button(b, false)); }
    /// <summary>Clicks the button with these words, wherever the interface drew it.</summary>
    private void Click(string words) { Mouse(() => Where(words), 3); Button(0); }
    private Vector2 Where(string words) { var at = _app.Ui.Find(words); Check(at is not null, $"\"{words}\" is on no panel"); return at ?? new Vector2(5); }

    private void Write()
    {
        double t = 0; Vector2 f = default, g = default; float n = 0; Vector2 Part(float x, float y) => _app.Ui.Size * new Vector2(x, y);

        // The menu, over a battle that runs.
        Mouse(() => Part(0.6f, 0.5f)); Do(120, () => { Check(_app.Menu.Open && _app.Menu.Front, "the menu isn't there at the start"); t = C.Time; }); Do(1, () => Check(C.Time > t + 1, "the battle doesn't run behind the menu")); Picture("menu.png");
        Click("How to play"); Picture("keys.png", 10); Click("Graphics"); Picture("graphics.png", 10); Click("Sound"); Click("New battle"); Do(1, () => Check(_app.Menu.Shown == PlayMenu.Page.NewBattle, "the page for a new battle didn't open"));
        // A number typed into a slider's box, then begin.
        Mouse(() => Where("Bugs") + new Vector2(440, 0)); Button(0); Do(2, () => _app.Hands.Type("1500")); Press("Enter"); Picture("new.png", 10); Click("Begin"); Do(60, () => { });
        Do(1, () => { Check(_app.Battles == 2, $"no second battle ({_app.Battles})"); Check(_app.Setup.Bugs == 1500, $"1500 bugs were asked for, {_app.Setup.Bugs} came"); Check(!_app.Menu.Open, "the menu stayed open"); Check(PlaySettings.Load(Path.Combine(folder, "play.json")).Bugs == 1500, "the size wasn't remembered"); });

        // The camera.
        Mouse(() => Part(0.5f, 0.6f)); Do(1, () => f = Map); Hold("W", 30); Do(1, () => { Check(Map.X < f.X - 10, "W didn't go west"); f = Map; }); Hold("Right", 30); Do(1, () => { Check(Vector2.Distance(Map, f) > 10, "the arrow didn't move the view"); n = C.Camera.YawDeg; }); Hold("E", 30); Do(1, () => Check(MathF.Abs(C.Camera.YawDeg - n) > 20, "E didn't turn")); Hold("Q", 30);
        Mouse(() => Part(0.7f, 0.65f)); Do(1, () => { n = C.Camera.ViewWidthMetres; g = C.Ground(Part(0.7f, 0.65f)) ?? new Vector2(9999); }); Do(60, () => _app.Hands.Wheel(4));
        Do(1, () => { var now = C.Ground(Part(0.7f, 0.65f)); Check(C.Camera.ViewWidthMetres < n * 0.6f, "the wheel didn't go nearer"); Check(now is { } p && Vector2.Distance(p, g) < 4, $"the ground under the cursor moved while zooming ({g} to {now})"); });
        Do(60, () => _app.Hands.Wheel(60)); Do(1, () => { Check(MathF.Abs(C.Camera.ViewWidthMetres - 12) < 0.5f, $"nearest is {C.Camera.ViewWidthMetres}, not 12 m"); var e = C.Camera.Position(1.78f); Check(e.Y > C.Battle.Ground(e.X, e.Z) + 2, "the eye is in the ground"); });
        Do(60, () => _app.Hands.Wheel(-100)); Do(1, () => Check(C.Camera.ViewWidthMetres > 600, "the whole field can't be seen")); Picture("field.png"); Press("Home"); Do(70, () => { }); Do(1, () => { Check(C.Camera.ViewWidthMetres is > 80 and < 110, "Home didn't go to the battle"); f = Map; });
        Do(2, () => _app.Hands.Button(2, true)); Mouse(() => Part(0.5f, 0.5f), 4); Do(2, () => _app.Hands.Button(2, false)); Do(1, () => { Check(Vector2.Distance(Map, f) > 5, "the middle button didn't drag the land"); f = Map; });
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

        // Pause and speed, by key and by button.
        Press("Space"); Do(20, () => t = C.Time); Do(1, () => Check(C.Speed == 0 && C.Time == t, "Space didn't pause")); Press("Space"); Press("Equal"); Do(60, () => t = C.Time); Do(1, () => Check(C.Speed == 2 && C.Time - t is > 1 and < 2.1, $"at speed 2 a second of frames gave {C.Time - t:F2} s of battle"));
        Press("Minus"); Press("Minus"); Press("Minus"); Do(1, () => Check(C.Speed == 0.25f, $"three steps slower than 2x is {C.Speed}")); Click("4x"); Do(300, () => Check(C.Speed == 4, "the button 4x did nothing")); Click("1x"); Press("Home"); Picture("playing.png", 90);
        Do(1, () => { var s = _app.Sound!; Check(s.Heard > 50, $"only {s.Heard} sounds were made"); Check(s.Audio.Failure is null, $"sound failed: {s.Audio.Failure}"); }); Mouse(() => Part(0.5f, 0.5f)); Do(90, () => _app.Hands.Wheel(9)); Picture("near.png");

        Balance();

        // Esc waits. Other graphics in the middle of a battle.
        Press("Escape"); Do(20, () => { Check(_app.Menu.Open, "Esc didn't open the menu"); t = C.Time; }); Do(1, () => Check(C.Time == t, "the battle went on under the menu")); Click("Graphics"); Click("Low"); Click("Use these"); Do(30, () => { });
        Do(1, () => Check(_app.Settings.Quality == "low" && _app.Battles == 2 && C.Live.Quality.Name == "low", "the graphics weren't changed")); Press("Escape"); Press("Escape"); Do(30, () => Check(!_app.Menu.Open, "Esc didn't close the menu"));

        // Another shape of window, then none at all, then back.
        Do(20, () => _window.Size = new int2(1280, 800)); Do(1, () => Check(_app.Window.Width == 1280 && _app.Window.Height == 800, "the window's size wasn't followed")); Picture("small.png"); Do(20, () => Size = new int2(0, 0)); Do(20, () => Size = null); Do(20, () => _window.Size = new int2(1600, 900)); Do(1, () => Check(_app.Window.Width == 1600 && _skipped >= 15, "minimising and coming back went wrong"));
        Press("Escape"); Click("Quit"); Do(5, () => { });
    }

    /// <summary>Before each frame of a battle. False when the script is over.</summary>
    public bool Before()
    {
        if (++_frames > 6000) { Check(false, "the script took too long"); return false; } if (_wait-- > 0) return true; if (!_steps.TryDequeue(out var s)) { Check(false, "Quit didn't quit"); return false; } _wait = s.Wait - 1; s.Do(); return true;
    }
    public void Skipped() => _skipped++;
    public void After()
    {
        if (_capture is null || _app.Context is null) return; var (w, h, rgba) = _app.Window.TakeCapture(); var p = Path.Combine(folder, _capture); PngWriter.Save(p, w, h, rgba); Console.WriteLine($"Wrote {p} ({w}x{h})"); _capture = null;
    }

    public int Result(GpuContext gpu)
    {
        Check(_steps.Count <= 1, $"the script stopped early, {_steps.Count} steps left"); Check(!_window.Visible, "the window was shown"); Check(gpu.ValidationErrorCount == 0, $"{gpu.ValidationErrorCount} validation errors"); var s = _app.Sound!.Audio; var stats = s.State().Stats;
        Console.WriteLine($"{_frames} frames, {_checks} checks, {_wrong.Count} wrong. Sound: {s.Device}, {_app.Sound.Heard} sent, {stats.Started} played, {stats.Dropped} dropped, {stats.Stolen} gave way, at most {stats.PeakVoices} at once, {stats.Seeks} jumps."); return _wrong.Count == 0 ? 0 : 1;
    }
}
