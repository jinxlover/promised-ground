using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Dirtside.Audio;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>
/// --play: the real battle in a window. Each frame: the rules, if they were stepping, are done; hands; parts and orders; as many ticks as the chosen speed asks for and the PC
/// can do; the picture between the last two ticks, with the interface over it. The next tick is worked out on other threads while the card draws: nothing reads the battle then.
/// </summary>
public sealed class PlayApp
{
    public const string Usage = "usage: Dirtside --play [--bugs N] [--men N] [--seed N] [--data FOLDER] [--quality low|normal|high]\n       Dirtside --play-smoke FOLDER   (the same in a window that is never shown, by a script, without sound; pictures go to FOLDER; with --minutes N it only plays, at 1x, that long)";
    private const double Tick = 1.0 / ISimView.TicksPerSecond; private static readonly float[] Speeds = [0.25f, 0.5f, 1, 2, 4];

    private readonly GlfwWindow _window; private readonly GpuContext _gpu; private readonly Swapchain _swapchain; private readonly UiPass _pass; private readonly Ui _ui; private readonly Hands _hands = new(); private readonly PlayMenu _menu; private readonly PlaySmoke? _script; private readonly SoundBank _bank; private readonly string _settingsFile;
    public PlaySettings Settings { get; private set; }
    public PlaySetup Setup { get; private set; }
    public PlayMenu Menu => _menu;
    public Ui Ui => _ui;
    public PlayContext? Context => _c;
    public Hands Hands => _hands;
    public Swapchain Window => _swapchain;
    public PlaySound? Sound => _sound;
    public IReadOnlyList<IPlayPart> Parts => _parts;
    public int Battles { get; private set; }
    public float Fps { get; private set; }

    // The battle now, and what shows it.
    private BattleSim? _sim; private Picture? _picture; private PlayContext? _c; private PlayCamera? _camera; private PlayView? _view; private List<IPlayPart> _parts = []; private PlaySound? _sound;
    private Task? _ahead; private long _told; private double _time, _drawn; private float _effective, _was = 1; private int _index; private readonly float[] _heat = new float[Side * Side]; private bool _endSeen, _keepMenu, _remake; private PlaySetup? _want; private Task<BattleSim>? _making;
    private const int Side = 40; private const float Cell = 16; // where shots, blasts and deaths were lately
    private double _pace; private int _paceFrames; private readonly Action _whileWaiting; private float _dt = 1 / 60f;

    /// <summary>The window has another shape or size than the picture was made for (it is stretched and cut to fit meanwhile).</summary>
    public bool PictureIsOld => _picture is { } p && (Math.Abs(p.Aspect - _swapchain.Width / (float)Math.Max(1, _swapchain.Height)) > 0.05f || Math.Abs(p.Height - RenderSize().H) > 60);

    // ---- Starting and stopping

    public static int Start(string[] args)
    {
        var smoke = args[0] == "--play-smoke"; var minutes = 0.0; string? folder = null, data = null, quality = null; ulong seed = 7; int? bugs = null, men = null;
        try
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--play") continue; if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} needs a value."); var (flag, v) = (args[i], args[++i]); int N() => int.Parse(v, CultureInfo.InvariantCulture);
                switch (flag)
                {
                    case "--play-smoke": folder = Path.GetFullPath(v); break; case "--minutes": minutes = double.Parse(v, CultureInfo.InvariantCulture); break; case "--bugs": bugs = Math.Max(1, N()); break; case "--men": men = Math.Max(1, N()); break; case "--seed": seed = ulong.Parse(v, CultureInfo.InvariantCulture); break;
                    case "--data": data = v; break; case "--quality": Quality.Parse(v); quality = v; break; default: throw new ArgumentException($"Unknown option {flag}.");
                }
            }
        }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException) { Console.Error.WriteLine($"{e.Message}\n{Usage}"); return 2; }
        var log = smoke && minutes == 0 ? "" : StartLog(smoke ? [folder!] : [AppContext.BaseDirectory, Path.GetDirectoryName(PlaySettings.Usual)!]); if (!smoke) AppDomain.CurrentDomain.UnhandledException += (_, e) => Trouble(e.ExceptionObject as Exception, log);
        try
        {
            if (smoke) { SettingsState.Usual = Path.Combine(folder!, "balance"); SettingsClipboard.Copy = _ => true; if (Directory.Exists(SettingsState.Usual)) Directory.Delete(SettingsState.Usual, true); }
            if (smoke) { Directory.CreateDirectory(folder!); File.Delete(Path.Combine(folder!, "play.json")); }
            var file = smoke ? Path.Combine(folder!, "play.json") : PlaySettings.Usual; var settings = PlaySettings.Load(file); if (quality is not null) settings = settings with { Quality = quality };
            var last = SettingsState.LastUsed(new PlaySetup(seed, settings.Bugs, settings.Men)); settings = settings with { Bugs = last.Bugs, Men = last.Men };
            DisableProcessWindowsGhosting(); if (!Glfw.Init()) { var code = Glfw.GetError(out var message); throw new InvalidOperationException($"Windows could not open a window for the game: {code} {message}"); }
            _ = Vulkan.GetInstanceProcAddr; // loads Vulkan, which Glfw can't find by itself
            try { return new PlayApp(settings, file, new PlaySetup(seed, bugs ?? settings.Bugs, men ?? settings.Men, data ?? last.Data), smoke ? new PlaySmoke(folder!, minutes) : null).Run(); } finally { Glfw.Terminate(); }
        }
        catch (Exception e) { if (smoke) { Console.Error.WriteLine(e); return 1; } Trouble(e, log); return 1; }
    }

    /// <summary>Everything the game has to say goes to a file beside it, and the black console window a double-click opens goes away.</summary>
    private static string StartLog(string[] folders)
    {
        foreach (var folder in folders)
            try
            {
                Directory.CreateDirectory(folder); var path = Path.Combine(folder, "dirtside-log.txt"); if (File.Exists(path)) File.Move(path, Path.Combine(folder, "dirtside-log-before.txt"), true); var w = TextWriter.Synchronized(new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true });
                w.WriteLine(FormattableString.Invariant($"Dirtside, {DateTime.Now:yyyy-MM-dd HH:mm:ss}")); if (GetConsoleProcessList(new uint[2], 2) <= 1) FreeConsole(); Console.SetOut(w); Console.SetError(w); return path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return "";
    }

    private static void Trouble(Exception? e, string log)
    {
        try { Console.Error.WriteLine(e); } catch (IOException) { }
        var words = e?.GetBaseException().Message ?? "Something went wrong."; if (words.Length > 900) words = words[..900] + "..."; MessageBoxW(0, $"Dirtside had to stop.\n\n{words}{(log == "" ? "" : $"\n\nThe whole story is in\n{log}")}", "Dirtside", 0x10);
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(nint window, string text, string title, uint kind);
    [DllImport("kernel32.dll")] private static extern uint GetConsoleProcessList(uint[] list, uint many);
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();
    /// <summary>Windows otherwise paints "Not responding" over a window that loads for five seconds.</summary>
    [DllImport("user32.dll")] private static extern void DisableProcessWindowsGhosting();

    private PlayApp(PlaySettings settings, string file, PlaySetup setup, PlaySmoke? script)
    {
        Settings = settings; _settingsFile = file; Setup = setup; _script = script; _bank = SoundBank.Load(); _whileWaiting = StepAhead; var shown = script is null ? Glfw.Constants.GLFW_TRUE : Glfw.Constants.GLFW_FALSE;
        Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API); Glfw.WindowHint(GlfwWindowHint.Resizable, Glfw.Constants.GLFW_TRUE); Glfw.WindowHint(GlfwWindowHint.Visible, Glfw.Constants.GLFW_FALSE); Glfw.WindowHint(GlfwWindowHint.Focused, shown); Glfw.WindowHint(GlfwWindowHint.FocusOnShow, shown);
        _window = Glfw.CreateWindow(new GlfwWindow.CreateInfo { Title = "Dirtside", Size = new int2(1600, 900) }); _gpu = GpuContext.CreateForWindow(_window); _swapchain = new Swapchain(_gpu, _window.FramebufferSize.X, _window.FramebufferSize.Y); _pass = new UiPass(_gpu, _swapchain.Format); _ui = new Ui(_pass); _menu = new PlayMenu(this);
        Console.WriteLine($"Letters: {_pass.Font.Name}"); _hands.Listen(_window); _window.SetAttribute(GlfwWindowAttribute.AutoIconify, Glfw.Constants.GLFW_FALSE); if (script is not null) return; _window.Maximize(); if (settings.FullScreen) GoFull(true); _window.Visible = true;
    }

    private int Run()
    {
        try
        {
            _want = Setup; var watch = Stopwatch.StartNew(); var last = 0.0; _script?.Attach(this, _window);
            while (!_window.ShouldClose)
            {
                Glfw.PollEvents(); var now = watch.Elapsed.TotalSeconds; var real = (float)(now - last); last = now; _dt = _script is null or { Long: true } ? Math.Clamp(real, 0, 0.1f) : 1 / 60f; _pace += real; if (++_paceFrames > 5 && _pace > 0.5) { Fps = _paceFrames / (float)_pace; _pace = _paceFrames = 0; }
                if (_c is not null && _script is not null && !_script.Before()) break; var size = _script?.Size ?? _window.FramebufferSize;
                if (size.X <= 0 || size.Y <= 0 || _script is null && _window.IsIconified)
                {
                    // Nobody can see it: everything waits.
                    Wait(); if (_c is { } c) _sound?.Frame(_time, 0, true, c.Camera, 1.6f); if (_swapchain.IsUsable) _swapchain.Rebuild(0, 0); _script?.Skipped(); if (_script is null) Glfw.WaitEventsTimeout(0.1); last = watch.Elapsed.TotalSeconds; continue;
                }
                if ((!_swapchain.IsUsable || _swapchain.Width != size.X || _swapchain.Height != size.Y) && !_swapchain.Rebuild(size.X, size.Y)) { Glfw.WaitEventsTimeout(0.05); continue; }
                Work(); _script?.After();
            }
            return _script?.Result(_gpu) ?? (_gpu.ValidationErrorCount > 0 ? 1 : 0);
        }
        finally { Settings.Save(_settingsFile); Wait(quiet: true); TearDown(); _sound?.Dispose(); _pass.Dispose(); _swapchain.Dispose(); _gpu.Dispose(); _window.Dispose(); }
    }

    public void Look(Vector2 at, float width, float yaw) => _camera?.GoTo(at, width, yaw, now: true);
    public void Quit() => _window.ShouldClose = true;
    public void Remember(PlaySettings s) { Settings = s; s.Save(_settingsFile); }
    public void Continue() { if (_menu.Front) GoHome(); _menu.Close(); }
    public void Begin(PlaySetup setup) => _want = setup;
    public void SetVolume(float v) => Settings = Settings with { Volume = v };
    public void SetGraphics(string quality, float scale) { Remember(Settings with { Quality = quality, RenderScale = scale }); _remake = true; }
    public void SetFullScreen(bool full) { Remember(Settings with { FullScreen = full }); if (_script is null) GoFull(full); }
    private void GoFull(bool full)
    {
        if (full == _window.IsFullscreen) return; var m = Glfw.PrimaryMonitor; if (full) { _window.SetFullscreen(m, m.Size, m.VideoMode.RefreshRate); return; }
        m.GetMonitorWorkArea(out var at, out var room); _window.SetWindowed(new int2(at.X + room.X / 10, at.Y + room.Y / 10), new int2(room.X * 8 / 10, room.Y * 8 / 10)); _window.Maximize();
    }

    /// <summary>The keys of the window itself, then of every part that says what it takes.</summary>
    public IEnumerable<(string Name, IReadOnlyList<(string, string)> Keys)> AllKeys()
    {
        yield return ("", [("W A S D, arrows", "move over the land (so does the edge of the screen; Shift is faster)"), ("Wheel", "nearer and further, towards the cursor"), ("Q, E", "turn"), ("Middle button", "drag the land along; with Alt, turn and tilt"), ("Home", "to where the fighting is"), ("Space", "pause and go on; you can look round while it stands still"), ("- and +", "slower and faster"), ("F11", "full screen"), ("Esc", "this menu; the battle waits")]);
        foreach (var p in _parts) if (p.Keys.Count > 0) yield return (p.Name, p.Keys);
    }

    // ---- A battle's beginning and end

    private (int W, int H) RenderSize() => (Math.Max(320, (int)(_swapchain.Width * Settings.RenderScale) & ~1), Math.Max(180, (int)(_swapchain.Height * Settings.RenderScale) & ~1));

    private static BattleSim Make(PlaySetup s)
    {
        var earth = new Earth(new Land(s.Seed)); return new BattleSim(new BattleSetup(s.Seed, s.Bugs, s.Men, BattleField.Country(earth, s.Seed, s.Men)) { Gathered = true, Data = s.Data is { } d ? BattleData.Load(d) : null });
    }

    private void TearDown()
    {
        for (var i = _parts.Count - 1; i >= 0; i--) _parts[i].Dispose(); _parts = []; _c = null; _picture?.Dispose(); _picture = null; _sim?.Dispose(); _sim = null;
    }

    private void Show(BattleSim sim)
    {
        var watch = Stopwatch.StartNew(); _sim = sim; _told = 0; _time = _drawn = 0; Array.Clear(_heat); _endSeen = false; _index = 0; var earth = sim.Earth;
        var camera = new OrbitCamera { Focus = Vector3.Zero, ViewWidthMetres = 100, YawDeg = 90, Ground = (x, z) => earth.Roofed(x, z) }; var view = _view = new PlayView(camera, sim.Ground);
        _camera = new PlayCamera(camera, (x, z) => earth.Roofed(x, z), (float)sim.HalfSize) { Under = at => { view.Set(_ui.Size, _picture!.Aspect); return view.Under(at); } }; _camera.GoTo(new Vector2(-10, 0), _menu.Front ? 125 : 95, 90, now: true); var (w, h) = RenderSize(); _picture = new Picture(_gpu, sim, earth, camera, Quality.Parse(Settings.Quality), w, h, Step("Laying out the battle"));
        var c = new PlayContext
        {
            Live = _picture.Live, Battle = (ISim)sim is ICommanded commanded ? commanded : new StandInOrders(sim), Camera = camera, Setup = Setup, Begin = Begin, Quit = Quit,
            Ground = at => _ui.Busy || _menu.Open || at.X < 0 || at.Y < 0 || at.X > _ui.Size.X || at.Y > _ui.Size.Y ? null : view.Under(at), Pick = Pick,
        };
        view.Set(_ui.Size, _picture.Aspect); _ui.Project = view.Project; _sound ??= new PlaySound(_bank, camera, _picture.Aspect, Settings.Volume, silent: _script is not null);
        foreach (var t in Assembly.GetExecutingAssembly().GetTypes().Where(t => !t.IsAbstract && typeof(IPlayPart).IsAssignableFrom(t) && t.GetConstructor([typeof(PlayContext)]) is not null).OrderBy(t => t.FullName, StringComparer.Ordinal)) _parts.Add((IPlayPart)t.GetConstructor([typeof(PlayContext)])!.Invoke([c]));
        _parts = _parts.OrderBy(p => p.Order).ToList(); _c = c; Battles++;
        GC.Collect(2, GCCollectionMode.Aggressive, true, true); // what was read to make the picture, gigabytes of it, goes back to Windows now, not in the middle of the battle
        Console.WriteLine(FormattableString.Invariant($"Battle {Battles}: seed {Setup.Seed}, {Setup.Bugs} bugs, {Setup.Men} people, {w}x{h} {Settings.Quality}; picture made in {watch.Elapsed.TotalSeconds:F1} s; parts: {(_parts.Count == 0 ? "none yet" : string.Join(", ", _parts.Select(p => p.Name)))}"));
    }

    /// <summary>The same battle, drawn another way.</summary>
    private void Remake(PlayContext c)
    {
        var watch = Stopwatch.StartNew(); _picture!.Dispose(); _picture = null; var (w, h) = RenderSize(); _picture = new Picture(_gpu, _sim!, _sim!.Earth, c.Camera, Quality.Parse(Settings.Quality), w, h, Step("Making the picture again")); c.Live = _picture.Live;
        _told = _sim.Tick; c.Live.TickTime = Math.Max(0, _told - 1) * Tick; _time = Math.Max(_time, _told * Tick - 1e-4); if (_told > 0) _picture.Tick();
        Console.WriteLine(FormattableString.Invariant($"Picture made again: {w}x{h} {Settings.Quality} in {watch.Elapsed.TotalSeconds:F1} s"));
    }

    // ---- One frame

    private void Wait(bool quiet = false) { try { _ahead?.GetAwaiter().GetResult(); } catch when (quiet) { } _ahead = null; }
    private static long Need(double t) => (long)Math.Floor(t / Tick + 1e-9) + 1;
    /// <summary>The card has its work and we would only wait: the next tick, if the next frame will want it.</summary>
    private void StepAhead() { if (_ahead is null && _effective > 0 && _sim!.Tick == _told && Need(_time + _dt * _effective) > _told) _ahead = Task.Run(_sim.Step); }

    private void Work()
    {
        Wait(); var window = new Vector2(_swapchain.Width, _swapchain.Height); var input = _hands.Take(_dt, Ui.ScaleFor(window.X, window.Y), out var typed);
        if (_want is { } want && _making is null) { TearDown(); Setup = want; _want = null; _making = Task.Run(() => Make(want)); }
        if (_c is not { } c) { Loading(input, window, typed); return; }
        if (_remake) { _remake = false; Remake(c); }
        var ui = _ui; ui.Begin(input, window, typed); ui.ViewWidth = c.Camera.ViewWidthMetres; _view!.Set(ui.Size, _picture!.Aspect);
        if (!_menu.Open) foreach (var p in _parts) p.Update(c, input); Keys(c, input);
        if (!_menu.Open) _camera!.Update(input, ui.Size, _hands.Focused && _hands.Inside && !input.OverPanel); else if (_menu.Front) c.Camera.YawDeg = (c.Camera.YawDeg + 0.8f * _dt) % 360;
        _effective = !_menu.Open ? c.Speed : _menu.Front ? 1 : 0; Advance(c); c.Time = _time; _view.Set(ui.Size, _picture.Aspect);
        _sound!.Volume = Settings.Volume * (_menu.Open ? 0.45f : 1); _sound.Frame(_time, _dt, _effective == 0, c.Camera, _picture.Aspect); _picture.Ready(_time, _drawn, _index);
        if (_menu.Open) _menu.Draw(ui); else { foreach (var p in _parts) p.Draw(c, ui); _script?.Draw(ui); TopLine(c, ui); Ending(ui); } ui.End();
        if (!_swapchain.TryAcquire(out var image, out var poor)) { _swapchain.Rebuild(_swapchain.Width, _swapchain.Height); return; }
        _gpu.WhileWaiting = _whileWaiting; try { _picture.Draw(_index++, commands => _swapchain.RecordBlit(commands, image, _picture.Renderer.Output, Over, cover: true), _swapchain.SyncFor(image)); } finally { _gpu.WhileWaiting = null; }
        _drawn = _time; if (!_swapchain.Present(image) || poor) _swapchain.Rebuild(_swapchain.Width, _swapchain.Height);
    }

    private void Over(Brutal.VulkanApi.CommandBuffer commands, VkImageView view) => _pass.Record(commands, view, _swapchain.Width, _swapchain.Height);

    /// <summary>On by this frame's time at the chosen speed. If the rules take too long for that, less: the battle slows down, it never jumps.</summary>
    private void Advance(PlayContext c)
    {
        var to = _time + _dt * _effective; var began = Stopwatch.GetTimestamp(); var stepped = false;
        while (_told < Need(to))
        {
            if (_sim!.Tick == _told) { if (stepped && Stopwatch.GetElapsedTime(began).TotalMilliseconds > 25) break; _sim.Step(); stepped = true; }
            _told++; c.Live.TickTime = (_told - 1) * Tick; _picture!.Tick(); _sound!.Tick(c.Live); Warm();
            foreach (var p in _parts) p.OnTick(c);
        }
        _time = Math.Max(_time, Math.Min(to, _told * Tick - 1e-5));
    }

    private void Keys(PlayContext c, PlayInput input)
    {
        if (input.Take("F11")) SetFullScreen(!Settings.FullScreen);
        if (input.Take("Escape")) { if (!_menu.Open) _menu.Show(); else if (_menu.Shown != PlayMenu.Page.None) _menu.Shown = PlayMenu.Page.None; else if (!_menu.Front) Continue(); }
        if (_menu.Open) return; if (input.Take("Space")) Pause(c); if (input.Take("Equal") || input.Take("KpAdd")) Faster(c, 1); if (input.Take("Minus") || input.Take("KpSubtract")) Faster(c, -1); if (input.Take("Home")) GoHome();
    }
    private void Pause(PlayContext c) { if (c.Speed > 0) { _was = c.Speed; c.Speed = 0; } else c.Speed = _was; }
    private void Faster(PlayContext c, int by) { var s = c.Speed > 0 ? c.Speed : _was; var k = 0; for (var i = 0; i < Speeds.Length; i++) if (MathF.Abs(Speeds[i] - s) < MathF.Abs(Speeds[k] - s)) k = i; c.Speed = Speeds[Math.Clamp(k + by, 0, Speeds.Length - 1)]; }
    /// <summary>The line, or where most has happened in the last seconds.</summary>
    private void GoHome()
    {
        var k = 0; for (var i = 1; i < _heat.Length; i++) if (_heat[i] > _heat[k]) k = i; if (_heat[k] < 4) { _camera?.GoTo(new Vector2(-10, 0), 95, 90); return; } var sum = Vector3.Zero;
        for (var z = -1; z <= 1; z++) for (var x = -1; x <= 1; x++) if (k % Side + x is >= 0 and < Side and var i && k / Side + z is >= 0 and < Side and var j) { var w = _heat[j * Side + i]; sum += new Vector3((i + 0.5f - Side / 2) * Cell, (j + 0.5f - Side / 2) * Cell, 1) * w; }
        _camera?.GoTo(new Vector2(sum.X, sum.Y) / sum.Z, 95, 90);
    }
    private void Warm()
    {
        if (_told % 10 == 0) for (var i = 0; i < _heat.Length; i++) _heat[i] *= 0.9f; // half gone in three seconds
        foreach (ref readonly var h in _sim!.Happenings) if (h.Kind is HappeningKind.Death or HappeningKind.Hit || h.Kind == HappeningKind.Shot && h.Size < 60) { int x = (int)(h.X / Cell + Side / 2), z = (int)(h.Z / Cell + Side / 2); if (x is >= 0 and < Side && z is >= 0 and < Side) _heat[z * Side + x]++; }
    }

    private int Pick(Vector2 at, float reach)
    {
        if (_ui.Busy || _menu.Open) return -1; var best = -1; var least = reach * reach;
        foreach (ref readonly var b in _sim!.Bodies)
        {
            if (b.Act == Act.Dead || !_view!.Project(_picture!.Live.Place(b.X, b.Z, b.Lift + _sim.Kinds[b.Kind].Height * 0.5f), out var p)) continue; var d = Vector2.DistanceSquared(p, at); if (d < least) { least = d; best = b.Id; }
        }
        return best;
    }

    // ---- What the window itself says

    private void TopLine(PlayContext c, Ui ui)
    {
        const float wide = 830; if (ui.Panel("top", "", new Vector2(MathF.Max(0, (ui.Size.X - wide) / 2), 4), new Vector2(wide, 0), movable: false))
        {
            ui.Cell(FormattableString.Invariant($"{(int)_time / 60:00}:{(int)_time % 60:00}"), 52); ui.SameLine(); if (ui.Button(c.Speed > 0 ? "Pause" : "Go on", 66)) Pause(c);
            for (var i = 0; i < Speeds.Length; i++) { ui.SameLine(); if (ui.Button(i == 0 ? "1/4" : i == 1 ? "1/2" : FormattableString.Invariant($"{Speeds[i]:0}x"), 42, c.Speed == Speeds[i])) c.Speed = Speeds[i]; }
            var t = _sim!.Tally; ui.SameLine(); ui.Cell($"  People {t.Men}{(t.Down > 0 ? $" (+{t.Down} down)" : "")}", 176); ui.SameLine(); ui.Cell($"Bugs {t.Bugs}", 96, Ui.Glow); ui.SameLine(); ui.Cell($"{Fps:0} fps", 56, Ui.Dim); ui.SameLine(); if (ui.Button("Menu", 56)) _menu.Show();
        }
        ui.EndPanel(); if (c.Speed == 0) ui.TextAt(new Vector2(ui.Size.X / 2, 76), "PAUSED", Ui.Bone, 20, middle: true);
    }

    private void Ending(Ui ui)
    {
        if (_endSeen) return; var end = _sim!.End; if (end == BattleEnd.None) return; const float wide = 460; var t = _sim.Tally;
        if (ui.Panel("end", "", new Vector2((ui.Size.X - wide) / 2, ui.Size.Y * 0.16f), new Vector2(wide, 0), movable: false))
        {
            ui.Text(end switch { BattleEnd.NoPeople => "The trench has fallen", BattleEnd.NoBugs => "Every bug is dead", _ => "The bugs are going home" }, null, 24);
            ui.Text($"{(end == BattleEnd.NoPeople ? "Nobody is left who can fight. " : end == BattleEnd.BugsGoHome ? "Every household has given up. " : "")}{(int)_time / 60} min {(int)_time % 60} s. {t.MenLost} people and {t.BugsLost} bugs died.");
            ui.Space(); if (ui.Button("Keep watching", 136)) _endSeen = true; ui.SameLine(); if (ui.Button("Again", 136)) Begin(Setup); ui.SameLine(); if (ui.Button("New battle", 136)) { _endSeen = true; _menu.Show(PlayMenu.Page.NewBattle); }
        }
        ui.EndPanel();
    }

    private void Loading(PlayInput input, Vector2 window, string typed)
    {
        Blank(input, window, typed, $"Making the land and the battle: {Setup.Bugs} bugs, {Setup.Men} people..."); if (_making is not { IsCompleted: true } made) return; _making = null;
        try { var sim = made.GetAwaiter().GetResult(); if (Battles > 0 && !_keepMenu) _menu.Close(); _keepMenu = false; Show(sim); }
        catch (Exception e) when (Setup.Data is not null)
        {
            // Changed numbers the battle can't use: say it, and play with the game's own.
            Console.Error.WriteLine(e); TearDown(); _menu.Show(); _menu.Trouble = $"The changed numbers could not be used, so this battle has the game's own. ({e.GetBaseException().Message})"; _keepMenu = true; _want = Setup with { Data = null };
        }
    }

    /// <summary>Between the pieces of something long: the window listens to Windows and shows that it goes on.</summary>
    private Action Step(string words)
    {
        var n = 0; var first = !ShaderLoader.AnyKept; void Now() { Glfw.PollEvents(); var size = _window.FramebufferSize; if (size.X <= 0 || size.Y <= 0 || !_swapchain.IsUsable) return; Blank(_hands.Take(0, 1, out _), new Vector2(_swapchain.Width, _swapchain.Height), "", words + new string('.', ++n) + (first ? "  (the first time takes about half a minute)" : "")); }
        Now(); return Now;
    }

    /// <summary>A dark window with a line of words.</summary>
    private void Blank(PlayInput input, Vector2 window, string typed, string words)
    {
        _ui.Begin(input, window, typed); _ui.TextAt(_ui.Size / 2 - new Vector2(0, 60), "DIRTSIDE", Ui.Bone, 54, middle: true); _ui.Box(_ui.Size / 2 - new Vector2(32, 22), new Vector2(64, 4), Ui.Orange); _ui.TextAt(_ui.Size / 2 + new Vector2(0, 12), words, Ui.Dim, 16, middle: true); _ui.End();
        if (!_swapchain.TryAcquire(out var image, out _)) { _swapchain.Rebuild(_swapchain.Width, _swapchain.Height); return; }
        _gpu.SubmitAndWait(commands => _swapchain.RecordBlit(commands, image, null, Over), _swapchain.SyncFor(image)); _swapchain.Present(image);
    }
}
