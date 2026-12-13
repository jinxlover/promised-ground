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
using Dirtside.Sim.Save;

namespace Dirtside.Play;

/// <summary>
/// --play: the real battle in a window. Each frame: the rules, if they were stepping, are done; hands; parts and orders; as many ticks as the chosen speed asks for and the PC
/// can do; the picture between the last two ticks, with the interface over it. The next tick is worked out on other threads while the card draws: nothing reads the battle then.
/// </summary>
public sealed partial class PlayApp : IKeysHost
{
    public const string Usage = "usage: Dirtside --play [--war [--half METRES] [--apart METRES]] [--bugs N] [--men N] [--seed N] [--data FOLDER] [--quality low|normal|high] [--log] [--spectate]   (--log: the log says everything; --spectate: straight into the Spectate battle)\n       Dirtside --play --replay REPORT.zip [--check]   (plays a problem report back exactly; --check: without a window, only to see whether it comes out the same)\n       Dirtside --play-smoke FOLDER   (the same in a window that is never shown, by a script, without sound; pictures go to FOLDER; with --minutes N it only plays, at 1x, that long; --only dev|crash|lost|start|low|panels: that part; --script FILE: what the file says, see PlaySmoke.Script.cs; --pretend novulkan|old|feature|noray|norate|full|small: as on a PC like that)";
    private const double Tick = 1.0 / ISimView.TicksPerSecond; private static readonly float[] BattleSpeeds = [0.25f, 0.5f, 1, 2, 4], WarSpeeds = [0.25f, 0.5f, 1, 2, 4, 16, 64];
    /// <summary>A war has fast time too: 16x and 64x, which run through IWar.Run and stop by themselves when something happens.</summary>
    private float[] Speeds => _link is not null ? [] : _sim is IWar { AtWar: true } && Real is not { Spectated: true } ? WarSpeeds : BattleSpeeds; // v0.1.5: a spectate battle is a war, watched at the battle's speeds; v0.3: an online war has 1x only (no speed buttons)
    /// <summary>Why fast time stopped by itself, and until when it is said.</summary>
    public string Stopped { get; private set; } = ""; private double _stoppedUntil;
    /// <summary>From this speed on, the rules run many ticks at once while all is quiet.</summary>
    public const float Fast = 16;

    private readonly GlfwWindow _window; private readonly GpuContext _gpu; private readonly Swapchain _swapchain; private readonly UiPass _pass; private readonly Ui _ui; private readonly Hands _hands = new(); private readonly EdgeLock _edge = new(); /* v0.1.2 (rtsui) */ private readonly PlayMenu _menu; private readonly PlaySmoke? _script; private readonly Task<SoundBank> _bank; private readonly string _settingsFile;
    public PlaySettings Settings { get; private set; }
    public PlaySetup Setup { get; private set; }
    public PlayMenu Menu => _menu;
    public Ui Ui => _ui;
    public PlayContext? Context => _c;
    KeyMap? IKeysHost.Map => _c?.Map;
    public Hands Hands => _hands;
    public Swapchain Window => _swapchain;
    public PlaySound? Sound => _sound;
    public IReadOnlyList<IPlayPart> Parts => _parts;
    public int Battles { get; private set; }
    public float Fps { get; private set; }
    /// <summary>The breaking test only: room kept for this many soldiers and bugs put in later, in the next battle begun, without the usual squad size. Null: the game's own room.</summary>
    public (int Men, int Bugs)? Unbounded { get; set; }
    /// <summary>All the time the rules took, and in how many ticks, since the window opened.</summary>
    public double RulesMs { get; private set; }
    public long RulesTicks { get; private set; }

    // The battle now, and what shows it.
    /// <summary>v0.3 (mp-warwin): the war being stepped and drawn: a BattleSim (a war or battle of this PC, or the host's online war), or the guest's RemoteWar. Real: the BattleSim, null on the guest.</summary>
    private ISim? _sim; private BattleSim? Real => _sim as BattleSim; private Picture? _picture; private PlayContext? _c; private PlayCamera? _camera; private PlayView? _view; private List<IPlayPart> _parts = []; private PlaySound? _sound;
    /// <summary>Build 4, direct control (DirectPart.cs): it takes the real hands before every other part and places the camera after the rules have stepped.</summary>
    private DirectPart? _direct;
    private Task? _ahead; private long _told; private double _time, _drawn; private float _effective, _was = 1; private int _index; private readonly float[] _heat = new float[Side * Side]; private bool _endSeen, _keepMenu, _remake; private PlaySetup? _want; private Task<ISim>? _making;
    private const int Side = 40; private const float Cell = 16; // where shots, blasts and deaths were lately
    private readonly PlayWatch _watch = new(); private BattleTape? _tape; private readonly Action _step; private double _stepMs, _sinceSlow = 9; private bool _wantReport, _photo; private int _spareMen = 220, _spareBugs = 3000;
    private double _pace; private int _paceFrames; private readonly Action _whileWaiting; private float _dt = 1 / 60f;
    /// <summary>The top bar, and the interface hidden for pictures (F10).</summary>
    private readonly HudStrip _strip; private readonly Bare _bare = new(); private readonly HudStrip.Count[] _counts = new HudStrip.Count[6];

    /// <summary>The window has another shape or size than the picture was made for (it is stretched and cut to fit meanwhile).</summary>
    public bool PictureIsOld => _picture is { } p && (Math.Abs(p.Aspect - _swapchain.Width / (float)Math.Max(1, _swapchain.Height)) > 0.05f || Math.Abs(p.Height - RenderSize().H) > 60);

    // ---- Starting and stopping

    public static int Start(string[] args)
    {
        var smoke = args[0] == "--play-smoke"; var minutes = 0.0; string? folder = null, data = null, quality = null, replay = null, only = null, script = null; bool check = false, spectate = false; float? scale = null; WarSetup? war = null; ulong seed = 7; int? bugs = null, men = null;
        try
        {
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--play") continue; if (args[i] == "--check") { check = true; continue; } if (args[i] == "--spectate") { spectate = true; continue; } /* v0.3.11: straight into the Spectate battle */ if (args[i] == "--war") { war ??= WarSetup.Standard; continue; } if (args[i] == "--log") { GameLog.More = ~0; continue; } if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} needs a value."); var (flag, v) = (args[i], args[++i]); int N() => int.Parse(v, CultureInfo.InvariantCulture);
                switch (flag)
                {
                    case "--play-smoke": folder = Path.GetFullPath(v); break; case "--minutes": minutes = double.Parse(v, CultureInfo.InvariantCulture); break; case "--bugs": bugs = Math.Max(1, N()); break; case "--men": men = Math.Max(1, N()); break; case "--seed": seed = ulong.Parse(v, CultureInfo.InvariantCulture); break;
                    case "--scale": scale = float.Parse(v, CultureInfo.InvariantCulture); break; /* v0.2: smoke runs at a chosen picture size (their play.json is new each run) */ case "--half": war = (war ?? WarSetup.Standard) with { Half = float.Parse(v, CultureInfo.InvariantCulture) }; break; case "--apart": war = (war ?? WarSetup.Standard) with { Apart = float.Parse(v, CultureInfo.InvariantCulture) }; break; case "--data": data = v; break; case "--replay": replay = Path.GetFullPath(v); break; case "--only": only = v; break; case "--script": script = Path.GetFullPath(v); break; case "--pretend": GpuContext.Pretend = v; break; case "--quality": Quality.Parse(v); quality = v; break; default: throw new ArgumentException($"Unknown option {flag}.");
                }
            }
        }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException) { Console.Error.WriteLine($"{e.Message}\n{Usage}"); return 2; }
        if (check) { if (replay is null) { Console.Error.WriteLine($"--check needs --replay.\n{Usage}"); return 2; } return CheckReplay(replay); }
        if (!smoke) StartLog(args); Dirtside.Assets.AssetFiles.Ahead(); /* v0.3.11 (load) */ AppDomain.CurrentDomain.UnhandledException += (_, e) => Trouble(e.ExceptionObject as Exception, smoke); TaskScheduler.UnobservedTaskException += (_, e) => GameLog.Say(Area.Game, "WRONG: work on the side failed: " + e.Exception);
        try
        {
            if (war is not null && bugs is { } many) war = war with { Bugs = many }; if (war is not null && men is { } people) war = war with { Squads = people / 11 }; if (smoke) { SettingsState.Usual = Path.Combine(folder!, "balance"); SettingsClipboard.Copy = _ => true; if (Directory.Exists(SettingsState.Usual)) Directory.Delete(SettingsState.Usual, true); }
            if (smoke) { Directory.CreateDirectory(folder!); File.Delete(Path.Combine(folder!, "play.json")); GameLog.Start(Path.Combine(SettingsState.Usual, "logs"), Machine(args)); if (minutes > 0) { Console.SetOut(new GameLog.Printed(false)); Console.SetError(new GameLog.Printed(true)); } }
            if (replay is not null) { var r = ProblemReport.Open(replay); seed = r.Setup.Seed; bugs = r.Setup.Bugs; men = r.Setup.Men; data = r.Setup.Data; war = r.Setup.War; spectate = r.Setup.Spectate; GameLog.Say(Area.Game, $"Playing back {replay}: {r.Events.Count} things in {r.End / 20.0:0.0} s, recorded by version {r.Version}"); }
            var file = smoke ? Path.Combine(folder!, "play.json") : PlaySettings.Usual; var settings = PlaySettings.Load(file); _mark = Path.Combine(Path.GetDirectoryName(file)!, "starting.txt"); var note = Before(ref settings); if (quality is not null) settings = settings with { Quality = quality, First = false }; if (scale is { } sc) settings = settings with { RenderScale = sc, First = false };
            var last = SettingsState.LastUsed(new PlaySetup(seed, settings.Bugs, settings.Men)); settings = settings with { Bugs = last.Bugs, Men = last.Men };
            DisableProcessWindowsGhosting(); if (!Glfw.Init()) { var code = Glfw.GetError(out var message); throw new PlainTrouble("Windows could not open a window for the game.\n\n" + PlainTrouble.Driver, $"GLFW: {code} {message}"); }
            try { if (GpuContext.Pretend != "novulkan") _ = Vulkan.GetInstanceProcAddr; } catch (Exception e) { Glfw.Terminate(); throw new PlainTrouble("This PC has no Vulkan, which the game draws with.\n\n" + PlainTrouble.Driver, "Vulkan could not be loaded", e); } // loads Vulkan, which Glfw can't find by itself
            try { return new PlayApp(settings, file, spectate && replay is null ? new PlaySetup(0, 0, 0) { Spectate = true } : new PlaySetup(seed, bugs ?? settings.Bugs, men ?? settings.Men, replay is null ? data ?? last.Data : data) { Replay = replay, Spectate = spectate, War = war is null || bugs is null || replay is not null ? war : war with { Bugs = bugs.Value } }, smoke ? new PlaySmoke(folder!, minutes) { Only = only, Script = script } : null, note).Run(); } finally { Glfw.Terminate(); }
        }
        catch (NotNow) { GameLog.Say(Area.Game, "The player chose not to start."); return 0; } catch (Exception e) { Trouble(e, smoke); return 1; } finally { GameLog.End(); }
    }

    /// <summary>Everything the game has to say goes into its log, and the black console window a double-click opens goes away.</summary>
    private static void StartLog(string[] args)
    {
        Homes.BringOver(); var head = Machine(args); foreach (var folder in new[] { Path.Combine(SettingsState.Usual, "logs"), Path.Combine(Homes.Cache, "logs"), Path.Combine(Path.GetTempPath(), Homes.Name, "logs") })
            try { GameLog.Start(folder, head); break; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (GetConsoleProcessList(new uint[2], 2) <= 1) FreeConsole(); if (GameLog.Path == "") return; Console.SetOut(new GameLog.Printed(false)); Console.SetError(new GameLog.Printed(true));
    }

    /// <summary>The head of the log: the game, the PC, how it was started.</summary>
    private static string Machine(string[] args)
    {
        var chip = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"); try { if (OperatingSystem.IsWindows()) chip = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", chip) as string ?? chip; } catch (Exception e) when (e is IOException or System.Security.SecurityException) { }
        return string.Create(CultureInfo.InvariantCulture, $"{Homes.Name} {Dirtside.GameVersion.Shown} ({BattleTape.GameVersion})\n{DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{RuntimeInformation.OSDescription}, {chip?.Trim()}, {Environment.ProcessorCount} threads, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes >> 20} MB memory, {RuntimeInformation.FrameworkDescription}\nStarted with: {string.Join(' ', args)}");
    }

    private static void Trouble(Exception? e, bool smoke)
    {
        if (!GameLog.Crash(e, DevFeed.Current?.LastWords(300) ?? [])) return; if (PlainTrouble.IsCards(e)) Mark("card"); else Unmark(); /* v0.1.2 (app; 3-hour run issue 10): a model or data error is not the card's: the next start keeps the player's graphics */ var report = ProblemReport.SaveCrash(e);
        var words = PlainTrouble.For(e) is { } plain ? $"{Homes.Name} had to stop.\n\n{plain}" : $"{Homes.Name} had to stop because of a mistake in the game.\n\n{Homes.Hide(e?.GetBaseException().Message ?? "")}"; if (words.Length > 900) words = words[..900] + "...";
        words += (report != "" ? $"\n\nEverything about it is in this file on your PC:\n{Homes.Shown(report)}" : GameLog.Path != "" ? $"\n\nThe log is here:\n{Homes.Shown(GameLog.Path)}" : "") + "\n\nCopy a short description to send us?";
        var text = ProblemReport.Short(e); if (smoke) { Console.Error.WriteLine($"{e}\n---- The box would say:\n{words}\n---- and copy:\n{text}----"); return; } if (Box(words, 0x10 | YesNo) == Yes) SettingsClipboard.Copy(text);
    }

    private const uint YesNo = 4; private const int Yes = 6; private sealed class NotNow : Exception;
    /// <summary>In front of everything: the game's own window may still be there.</summary>
    private static int Box(string words, uint kind) => MessageBoxW(0, words, Homes.Name, kind | 0x10000 | 0x40000);

    // A start that never reached its first battle leaves a mark, whatever ended it (a driver can end a program without a word). The next one is careful.
    private static string _mark = "";
    private static void Mark(string why) { if (_mark != "") try { Directory.CreateDirectory(Path.GetDirectoryName(_mark)!); File.WriteAllText(_mark, why); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    private static void Unmark() { if (_mark != "") try { File.Delete(_mark); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    /// <summary>v0.1.2 (app; 3-hour run issue 10): graphics go down only after the graphics card failed: a "card" mark, or two starts in a row that ended without a word
    /// (a driver can end a program so). The player's own graphics are kept in <see cref="PlaySettings.Earlier"/> and put back once a start reaches its first war tick
    /// (<see cref="GoodStart"/>); a second card failure in a row keeps Low.</summary>
    public static string? Before(ref PlaySettings s, string? why)
    {
        var silent = why is not null && why.StartsWith("start", StringComparison.Ordinal) ? (int.TryParse(why.AsSpan(Math.Min(why.Length, 5)).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 1) : 0;
        Mark(silent > 0 ? string.Create(CultureInfo.InvariantCulture, $"start {silent + 1}") : "start"); if (why != "card" && silent < 2) { if (why is not null) GameLog.Say(Area.Game, $"The last start ended early ({why}), not by the graphics card: graphics kept"); return null; }
        var fails = s.CardFails + 1; var earlier = fails >= 2 ? null : s.Earlier ?? new GraphicsWas(s.Quality, s.RenderScale, s.Window != "windowed") { Window = s.Window };
        s = s with { Quality = "low", RenderScale = MathF.Min(s.RenderScale, 0.75f), Window = "windowed", First = false, Earlier = earlier, CardFails = fails };
        GameLog.Say(Area.Game, $"The last start ended early ({why}): low graphics now{(earlier is null ? ", and kept" : $", {earlier.Quality} again after the first war tick")}"); return earlier is null ? "Graphics kept on Low: the card failed twice" : "Graphics on Low: the card failed last time";
    }
    private static string? Before(ref PlaySettings s) { string? why = null; try { if (File.Exists(_mark)) why = File.ReadAllText(_mark).Trim(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return Before(ref s, why); }

    private bool _warTicked;
    /// <summary>v0.1.2 (app; issue 10): this start reached its first war tick: the graphics the card failure lowered are the player's again, now.</summary>
    private void GoodStart()
    {
        _warTicked = true; if (Settings.Earlier is { } e && Settings.CardFails < 2)
        {
            GameLog.Say(Area.Graphics, FormattableString.Invariant($"The war has begun: the player's graphics are back ({e.Quality} at {e.Scale:0.00}{(e.Mode != "windowed" ? $", {e.Mode}" : "")})")); Remember(Settings with { Quality = e.Quality, RenderScale = e.Scale, Window = e.Mode, FullKind = e.Mode == "windowed" ? Settings.FullKind : e.Mode, Earlier = null });
            _menu.Graphics(); _remake = true; if (_script is null) GoWindow(e.Mode); if (_menu.Trouble?.StartsWith("Graphics on Low", StringComparison.Ordinal) == true) _menu.Trouble = null; return;
        }
        if (Settings.Earlier is null && Settings.CardFails > 0 && Settings.Quality != "low") Remember(Settings with { CardFails = 0 }); // a good start at the player's own graphics
    }

    /// <summary>Plays a recording by the rules alone and says whether every number in it came out the same.</summary>
    private static int CheckReplay(string file)
    {
        try
        {
            var r = ProblemReport.Open(file); using var sim = Make(r.Setup, r.SpareMen, r.SpareBugs); var tape = new BattleTape(sim, r.Setup, r.SpareMen, r.SpareBugs, new SettingsState().Numbers, r); while (true) { tape.Feed(); if (!tape.Playing) break; sim.Step(); tape.Stepped(); }
            Console.WriteLine($"{file}\nrecorded by {r.Version}, played by {BattleTape.GameVersion}\n{r.Events.Count(e => e.What == "order")} orders, {r.Events.Count(e => e.What == "cheat")} cheats, {r.Events.Count(e => e.What == "numbers")} changes of numbers, {r.Events.Count(e => e.What == "check")} checks; tick {sim.Tick}, the battle's number {sim.Hash():X16}\n{(tape.FirstWrong < 0 ? $"The same battle: all {tape.Agreed} checks agree." : $"NOT the same battle: {tape.Agreed} checks agree, the first that doesn't is at tick {tape.FirstWrong}.")}"); return tape.FirstWrong < 0 ? 0 : 1;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException) { Console.Error.WriteLine(e.Message); return 2; }
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(nint window, string text, string title, uint kind);
    [DllImport("kernel32.dll")] private static extern uint GetConsoleProcessList(uint[] list, uint many);
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();
    /// <summary>Windows otherwise paints "Not responding" over a window that loads for five seconds.</summary>
    [DllImport("user32.dll")] private static extern void DisableProcessWindowsGhosting();

    private PlayApp(PlaySettings settings, string file, PlaySetup setup, PlaySmoke? script, string? note)
    {
        Settings = settings; Gore.GorePart.Level = settings.Gore; _settingsFile = file; Setup = setup; _script = script; _bank = Task.Run(async () => { await Dirtside.Assets.AssetFiles.Pictures; return SoundBank.Load(); }); /* v0.3.11 (load): beside the rest, after the pictures are read: it was the first thing, and 19 s of a cold start before there was a window */ _whileWaiting = StepAhead; _step = StepOnce; _fastStep = FastAhead; _pacedStep = PacedAhead; /* v0.3.3 (v033-perf 4a) */ _watch.AskReport = () => _wantReport = true; _watch.Sound = Heard; _watch.Parts = () => _picture?.Summaries() ?? []; _watch.Card = () => _picture?.Renderer.LastTimings ?? []; var shown = script is null ? Glfw.Constants.GLFW_TRUE : Glfw.Constants.GLFW_FALSE;
        Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API); Glfw.WindowHint(GlfwWindowHint.Resizable, Glfw.Constants.GLFW_TRUE); Glfw.WindowHint(GlfwWindowHint.Visible, Glfw.Constants.GLFW_FALSE); Glfw.WindowHint(GlfwWindowHint.Focused, shown); Glfw.WindowHint(GlfwWindowHint.FocusOnShow, shown);
        _window = Glfw.CreateWindow(new GlfwWindow.CreateInfo { Title = Homes.Name, Size = new int2(1600, 900) }); _gpu = GpuContext.CreateForWindow(_window); Fitted(script is not null); _swapchain = new Swapchain(_gpu, _window.FramebufferSize.X, _window.FramebufferSize.Y); Apply(Settings, first: true); _pass = new UiPass(_gpu, _swapchain.Format); _ui = new Ui(_pass); _strip = new HudStrip(_ui.Measure); _menu = new PlayMenu(this); if (setup.Replay is not null || setup.Spectate) _menu.Close(); _menu.Trouble = note;
        Console.WriteLine($"Letters: {_pass.Font.Name}"); _hands.Listen(_window); _window.SetAttribute(GlfwWindowAttribute.AutoIconify, Glfw.Constants.GLFW_FALSE); if (script is not null) return; _window.Maximize(); GoWindow(Settings.Window); _window.Visible = true;
    }

    /// <summary>The first start on this PC: graphics by the card. Any start with too little memory: the player is asked.</summary>
    private void Fitted(bool hidden)
    {
        var (held, allowed, has) = _gpu.Memory(); var free = (int)(allowed - held >> 20); if (GpuContext.Pretend == "small") (free, has) = (900, 2L << 30); var high = hidden ? 900 : Glfw.PrimaryMonitor.VideoMode.Height; var windows = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes >> 20;
        if (Settings.First) { var c = Fit.Choose(free, _gpu.Shared, high); Settings = Settings with { Quality = c.Quality, RenderScale = c.Scale, First = false }; GameLog.Say(Area.Graphics, FormattableString.Invariant($"First start: {c.Quality} graphics at {c.Scale:0.00}, because {c.Why}")); }
        CardWords = $"{_gpu.DeviceName}{(_gpu.Shared ? ", which shares the PC's memory" : $", {(has + (1 << 29)) >> 30} GB")}"; ProblemReport.About = FormattableString.Invariant($"{RuntimeInformation.OSDescription}, {windows} MB memory\r\n{_gpu.DeviceName}, {has >> 20} MB, {free} MB free at the start\r\nGraphics {Settings.Quality}, sharpness {Settings.RenderScale:0.00}");
        if (Fit.TooLittle(_gpu.DeviceName, has >> 20, free, _gpu.Shared, windows) is not { } words) return; GameLog.Say(Area.Graphics, "Too little memory: " + words.Replace("\n", " ")); if (hidden) { Console.WriteLine($"---- The box would ask:\n{words}\n----"); return; }
        if (Box(words, 0x30 | YesNo) != Yes) { Unmark(); _gpu.Dispose(); _window.Dispose(); throw new NotNow(); }
    }
    /// <summary>The card, for the graphics page.</summary>
    public string CardWords { get; private set; } = "";

    /// <summary>The picture as it was asked for. If the card has no room for it, on low.</summary>
    private Picture Paint(ISim sim, Earth earth, OrbitCamera camera, string words)
    {
        Dirtside.Assets.LoadTimes.Begin(); var (w, h) = RenderSize(); try { if (GpuContext.Pretend == "full" && Settings.Quality != "low") throw new InvalidOperationException("Pretended: ErrorOutOfDeviceMemory"); return new Picture(_gpu, sim, earth, camera, Quality.Parse(Settings.Quality), w, h, Step(words), _swapchain.Width, _swapchain.Height); }
        catch (Exception e) when (Settings.Quality != "low" && PlainTrouble.IsCards(e) && !e.ToString().Contains("DeviceLost") && PlainTrouble.For(e)!.Contains("memory"))
        {
            GameLog.Say(Area.Graphics, $"WRONG: no room on the card for {Settings.Quality}: {e.Message}. Low instead"); _gpu.Kept.Clear(); Remember(Settings with { Quality = "low", RenderScale = MathF.Min(Settings.RenderScale, 0.75f) }); _menu.Trouble = "Graphics on Low: the card ran out of room"; (w, h) = RenderSize(); return new Picture(_gpu, sim, earth, camera, Quality.Parse("low"), w, h, Step(words), _swapchain.Width, _swapchain.Height);
        }
        finally { _gpu.Kept.Clear(); Dirtside.Assets.PixelRoom.Clear(); Dirtside.Assets.AssetFiles.Stands(); GameLog.Say(Area.Game, Dirtside.Assets.LoadTimes.Line()); /* v0.3.11 (load) */ var m = _gpu.Memory(); GameLog.Say(Area.Graphics, FormattableString.Invariant($"The card's memory: {m.Held >> 20} MB ours, {m.Allowed >> 20} MB allowed, {m.Has >> 20} MB there; shaders compiled now: {ShaderLoader.Compiled}")); }
    }

    private int Run()
    {
        try
        {
            GameLog.Say(Area.Game, $"Settings: {System.Text.Json.JsonSerializer.Serialize(Settings)}"); GameLog.Say(Area.Game, $"Battle: {Setup}"); _want = Setup; _first = Setup with { Replay = null }; var watch = _clock; watch.Restart(); var last = 0.0; _script?.Attach(this, _window);
            while (!_window.ShouldClose)
            {
                Glfw.PollEvents(); var now = watch.Elapsed.TotalSeconds; var real = (float)(now - last); last = _frameBegan = now; if (_gaveAt > 0) { _tail += (Math.Clamp(now - _gaveAt - _aside, 0, 0.034) - _tail) * 0.1; _gaveAt = 0; } /* v0.3.11 (frame): up to this very reading, the window's messages with it */ var byClock = _script is null or { Long: true } or { RealTime: true }; _dt = byClock ? Even(Math.Clamp(real, 0, 0.1f)) : 1 / 60f; _realDt = byClock ? _dt + (float)Over(real) : Math.Clamp(real, 0, 0.5f); /* v0.3.11 (seams): online by the same even steps, or the step ahead is asked for by another than the frame takes */ _pace += real; if (++_paceFrames > 5 && _pace > 0.5) { Fps = _paceFrames / (float)_pace; _pace = _paceFrames = 0; }
                if (_script is not null) Wait(); // v0.1.3 (perf): a script reads the battle; never while fast time steps it beside the card
                if (_c is not null && _script is not null && !_script.Before()) break; var size = _script?.Size ?? _window.FramebufferSize;
                if (size.X <= 0 || size.Y <= 0 || _script is null && _window.IsIconified)
                {
                    // Nobody can see it: everything waits. v0.3: but an online war goes on (its keeper steps it meanwhile, PlayApp.Online.cs), and its link is heard.
                    lock (_warLock) { Wait(); FrameOnline(); if (_c is { } c) _sound?.Frame(_time, 0, true, c.Camera, 1.6f); } if (_swapchain.IsUsable) _swapchain.Rebuild(0, 0); _script?.Skipped(); if (_script is null) Glfw.WaitEventsTimeout(0.1); last = watch.Elapsed.TotalSeconds; (_usual, _owed) = _evenWas; _lastFrame = 0; /* v0.3.11 (seams): no frame was drawn, so it says nothing of how long one lasts */ continue;
                }
                if ((!_swapchain.IsUsable || _swapchain.Width != size.X || _swapchain.Height != size.Y) && !_swapchain.Rebuild(size.X, size.Y)) { Glfw.WaitEventsTimeout(0.05); continue; }
                lock (_warLock) { Work(); Worked(); } var idle = watch.Elapsed.TotalSeconds; if (_script is not null) { Wait(); _script.After(); } /* v0.3.6 (contract, D02): the script reads the war only after the step ahead is done */ if (_script is null) Limit(watch); _aside = watch.Elapsed.TotalSeconds - idle; /* v0.3.11 (frame): the limit's wait, or a script's for the rules */
            }
            lock (_warLock) { Wait(); LeaveWar(); } return _script?.Result(_gpu) ?? (_gpu.ValidationErrorCount > 0 ? 1 : 0);
        }
        finally { Settings.Save(_settingsFile); lock (_warLock) { Wait(quiet: true); TearDown(); } _edge.Dispose(); _sound?.Dispose(); _pass.Dispose(); _swapchain.Dispose(); _gpu.Dispose(); _window.Dispose(); }
    }

    public void Look(Vector2 at, float width, float yaw) => _camera?.GoTo(at, width, yaw, now: true);
    public void Quit() => _window.ShouldClose = true;
    public void Remember(PlaySettings s) { Settings = s; s.Save(_settingsFile); }
    public void Continue() { if (_menu.Front) Start(now: false); _menu.Close(); }
    /// <summary>To the ship in a war, to the line in a battle.</summary>
    /// <summary>v0.1.3 (look, playtest #22): in a war north is up the window (PlayCamera.NorthYaw), as on the New Game map and the minimap; the ship sits below the middle.</summary>
    private void Start(bool now)
    {
        if (Real is { } watched && watched.Watching(out var at, out var ahead, out var width, out var pitch)) { var yaw = MathF.Atan2(-ahead.X, -ahead.Y) * 180 / MathF.PI; if (_camera is { } c) c.StartYaw = yaw; _camera?.GoTo(at, width, yaw, now, pitch); return; } // v0.1.5: behind the line, the bugs up the window; v0.1.7b: pitched low over the trench at the waves (spectate.json look.pitch)
        var war = _sim is IWar { AtWar: true }; if (_camera is { } cam) cam.StartYaw = war ? PlayCamera.NorthYaw : PlayCamera.LineYaw;
        if (_sim is IWar { AtWar: true } w && w.Building(w.War.Ours, out var ship)) _camera?.GoTo(new Vector2(ship.X, ship.Z - 60), 220, PlayCamera.NorthYaw, now); else _camera?.GoTo(Line, now && _menu.Front ? 125 : LineWidth, war ? PlayCamera.NorthYaw : PlayCamera.LineYaw, now);
    }
    /// <summary>The trench in the lower half of the window, the ground the bugs come over above it.</summary>
    private static readonly Vector2 Line = new(-28, 0); private const float LineWidth = 115;
    /// <summary>v0.1.5: the menu's Spectate battle (data/spectate.json): nobody plays it.</summary>
    public void Spectate() { if (OnlineOn) return; Begin(new PlaySetup(0, 0, 0) { Spectate = true }); } // v0.3: never out of an online war (its menu has no Spectate; Leave the war first)
    /// <summary>v0.1.5: the parts a spectate battle has: those that only show (what is known of the land, the signs when the view is wide). None that commands or builds.
    /// v0.3.9 (v039-think): the developer panel too (F12), without its cheats and tools: a watcher changes nothing (DevPart).</summary>
    public static readonly Type[] Watching = [typeof(WarSight), typeof(WarMarks), typeof(CallMarks) /* v0.3.2 (v032-orbit): calls from orbit on the ground */, typeof(CommentPart) /* v0.3.10 (comments-talk): what our men say */, typeof(DevPart)];
    /// <summary>v0.3: the parts an online war doesn't have: the balance panel (F1, F2) and the developer panel (F12: cheats, show all). The rules must stay the same on both PCs.
    /// Ctrl+F12, the problem report, stays (PlayApp.Keys).</summary>
    public static readonly Type[] OfflineOnly = [typeof(SettingsPart), typeof(DevPart)];
    /// <summary>The parts a battle of this setup is made with, by type: all there are, or in a spectate battle only <see cref="Watching"/>; in an online war all but <see cref="OfflineOnly"/>.</summary>
    public static IEnumerable<Type> PartsFor(PlaySetup setup) => Assembly.GetExecutingAssembly().GetTypes().Where(t => !t.IsAbstract && typeof(IPlayPart).IsAssignableFrom(t) && t.GetConstructor([typeof(PlayContext)]) is not null && (!setup.Spectate || Watching.Contains(t)) && (setup.Online is null || !OfflineOnly.Contains(t))).OrderBy(t => t.FullName, StringComparer.Ordinal);
    /// <summary>The same setup again plays the same recording again; any other is a battle of the player's own.</summary>
    public void Begin(PlaySetup setup)
    {
        // v0.3 (review nit): an online war still on is left only by Leave (it counts as a loss), never by beginning another war over it
        if (setup.Online is null && _link is { Left: false, State: not (Dirtside.Net.MatchState.Over or Dirtside.Net.MatchState.Closed) } && !_toLobby) { Tell("Leave the online war first", true); return; }
        _want = setup == Setup ? setup : setup with { Replay = null };
    }
    /// <summary>Plays a problem report back.</summary>
    public void Replay(string file) { _want = ProblemReport.Open(file).Setup with { Replay = file }; _menu.Close(); }
    public void SetVolume(float v) => Settings = Settings with { Volume = v };
    /// <summary>The Music slider (0..1), apart from the effects' <see cref="SetVolume"/>.</summary>
    public void SetMusicVolume(float v) => Settings = Settings with { MusicVolume = Math.Clamp(v, 0, 1) };
    /// <summary>The soundtrack's battle signal: in a war, the war is not quiet (fighting, or the enemy near our people); in a battle, shots or blasts lately. A war that is over is calm.</summary>
    private bool Fighting() => _sim is { } s && _sound is { } sound && (s is IWar { AtWar: true } w ? !WarOver && !w.Quiet(out _) : sound.FoughtLately(_time));
    /// <summary>The gore level (0 Off, 1 Less, 2 Full): remembered and used at once.</summary>
    public void SetGore(int level) { Remember(Settings with { Gore = Math.Clamp(level, 0, 2) }); Gore.GorePart.Level = Settings.Gore; }
    public void SetGraphics(string quality, float scale) { Remember(Settings with { Quality = quality, RenderScale = scale }); _remake = true; }
    /// <summary>v0.2.1 (window): the window's mode, "windowed", "borderless" or "full": remembered and shown at once. A full-screen kind chosen is the one F11 goes to.</summary>
    public void SetWindow(string mode)
    {
        if (!PlaySettings.IsWindow(mode)) return; Remember(Settings with { Window = mode, FullKind = mode == "windowed" ? Settings.FullKind : mode }); if (_script is null) GoWindow(mode);
    }
    /// <summary>The mode the window is shown in now (it is made windowed).</summary>
    private string _shown = "windowed";
    /// <summary>Windowed: edges, 80% of the work area, then maximized. Borderless: no edges, the whole primary monitor (the taskbar too), not maximized. Full: full screen.</summary>
    private void GoWindow(string mode)
    {
        if (mode == _shown || !PlaySettings.IsWindow(mode)) return; _shown = mode; var m = Glfw.PrimaryMonitor;
        switch (mode)
        {
            case "full":
                _window.SetFullscreen(m, m.Size, m.VideoMode.RefreshRate); _window.SetAttribute(GlfwWindowAttribute.Decorated, Glfw.Constants.GLFW_TRUE); return; // kept while full, shown on leaving it
            case "borderless":
                _window.SetAttribute(GlfwWindowAttribute.Decorated, Glfw.Constants.GLFW_FALSE); if (_window.IsFullscreen) _window.SetWindowed(m.Position, m.Size);
                _window.Restore(); _window.SetWindowed(m.Position, m.Size); return; // a maximized window keeps its maximized size: restored first
            default:
                m.GetMonitorWorkArea(out var at, out var room); var place = new int2(at.X + room.X / 10, at.Y + room.Y / 10); var size = new int2(room.X * 8 / 10, room.Y * 8 / 10);
                _window.SetAttribute(GlfwWindowAttribute.Decorated, Glfw.Constants.GLFW_TRUE); if (_window.IsFullscreen) _window.SetWindowed(place, size);
                _window.Restore(); _window.SetWindowed(place, size); _window.Maximize(); return;
        }
    }

    // ---- A battle's beginning and end

    private (int W, int H) RenderSize() => (Math.Max(320, (int)(_swapchain.Width * Settings.RenderScale) & ~1), Math.Max(180, (int)(_swapchain.Height * Settings.RenderScale) & ~1));

    private static BattleSim Make(PlaySetup s, int spareMen, int spareBugs, bool noCaps = false)
    {
        if (s.Spectate) return SpectatePlan.Load().Make(); // v0.1.5: the one fixed battle
        if (s.Save is { } file) { var saved = WarSave.Load(file); WarSave.Prepare(saved); return saved; } if (s.War is { } war) { var begun = BattleSim.NewWar(s.Seed, war, s.Data is { } own ? BattleData.Load(own) : null); WarSave.Prepare(begun); return begun; }
        var earth = new Earth(new Land(s.Seed)); return new BattleSim(new BattleSetup(s.Seed, s.Bugs, s.Men, BattleField.Country(earth, s.Seed, s.Men)) { Gathered = true, SpareMen = spareMen, SpareBugs = spareBugs, NoCaps = noCaps, Data = s.Data is { } d ? BattleData.Load(d) : null });
    }

    private void TearDown()
    {
        if (_c is not null) Console.WriteLine(FormattableString.Invariant($"Frames in flight: the processor waited for the card outside a frame's turn {_gpu.MidFrameWaits} times so far (loading, buffers that grew; many during play would be a fault); {_gpu.UploadedBytes / Math.Max(1.0, _gpu.Frames) / 1048576:F2} MB a frame sent to the card"));
        _gpu.Settle(); // v0.2 (frames): nothing a frame on the card still uses is destroyed under it
        for (var i = _parts.Count - 1; i >= 0; i--) _parts[i].Dispose(); _parts = []; _c = null; _direct = null; _hands.Want(false); _edge.Free(); _picture?.Dispose(); _picture = null; StopOnline(); (_sim as IDisposable)?.Dispose(); _sim = null;
    }

    private void Show(ISim sim)
    {
        var watch = Stopwatch.StartNew(); _sim = sim; var from = Setup.Save; var made = Setup; Setup = Setup with { Save = null }; if (from is not null) Balance(from); _tape = sim is BattleSim real ? new BattleTape(real, made, _spareMen, _spareBugs, SettingsState.Known, _recording, GameLog.Path == "" ? null : Path.Combine(GameLog.Folder, $"{Path.GetFileNameWithoutExtension(GameLog.Path)} battle {Battles + 1}.txt")) : null; /* v0.3: the guest's war has no tape (it holds no rules) */ BattleTape.Current = _watch.Tape = _tape; _watch.Steps = 0; _told = 0; _time = _drawn = 0; Array.Clear(_heat); _endSeen = _over = false; _endWas = BattleEnd.None; _lead = 0; _index = 0; var earth = ((IEarthed)sim).Earth; var atWar = sim is IWar { AtWar: true };
        var land = atWar ? Math.Max(sim.HalfSize, earth.Land.HalfSize) : sim.HalfSize; var camera = new OrbitCamera { MaxWidth = MathF.Max(OrbitCamera.MaxViewWidth, (float)land * 4), Focus = Vector3.Zero, ViewWidthMetres = 100, YawDeg = atWar ? PlayCamera.NorthYaw : PlayCamera.LineYaw, Ground = (x, z) => earth.Roofed(x + (_camera?.OriginX ?? 0), z + (_camera?.OriginZ ?? 0)) }; _camera = null; var view = _view = new PlayView(camera, sim.Ground);
        var hand = _camera = new PlayCamera(camera, earth.Roofed, land) { Under = at => { view.Set(_ui.Size, _picture!.Aspect, _camera!.OriginX, _camera.OriginZ); return view.Under(at); } }; Start(now: true); _picture = Paint(sim, earth, camera, "Laying out the battle"); var (w, h) = (_picture.Width, _picture.Height); _picture.SetOrigin(hand.OriginX, hand.OriginZ);
        var c = new PlayContext
        {
            Live = _picture.Live, Battle = (ISim)sim is ICommanded commanded ? commanded : new StandInOrders(sim), Camera = camera, Setup = Setup, Begin = Begin, Quit = Quit, Watch = _watch, Map = new KeyMap(Settings.Wasd, Settings.Keys), Corners = (four, most) => view.Corners(four, most), Go = (at, wide) => _camera!.GoTo(at, wide > 0 ? wide : camera.ViewWidthMetres, camera.YawDeg), Jump = (at, wide) => _camera!.GoTo(at, wide > 0 ? wide : camera.ViewWidthMetres, camera.YawDeg, now: true),
            Ground = at => _ui.Busy || _menu.Open || at.X < 0 || at.Y < 0 || at.X > _ui.Size.X || at.Y > _ui.Size.Y ? null : view.Under(at), Pick = Pick,
        };
        view.Set(_ui.Size, _picture.Aspect, hand.OriginX, hand.OriginZ); _ui.Project = view.Project; _sound ??= new PlaySound(Sounds(), camera, _picture.Aspect, Settings.Volume, silent: _script is not null);
        foreach (var t in PartsFor(Setup)) _parts.Add((IPlayPart)t.GetConstructor([typeof(PlayContext)])!.Invoke([c]));
        _parts = _parts.OrderBy(p => p.Order).ToList(); _c = c; Battles++; Arrived(c, from); foreach (var p in _parts) if (p is DirectPart d) { _direct = d; d.Hand = hand; } else if (p is Commands k) { k.CameraHand = hand; Commands.Live = k; /* v0.3.1 (v031-regroup): a regroup hands the selection over (CommandsRegroup.cs) */ } c.Hand = hand; /* v0.1.2 (rtsui) */ // Build 5 (item 31): a double click follows
        ShowOnline(c); // v0.3: an online war's lines, chat and keeper (PlayApp.Online.cs); nothing outside one
        GC.Collect(2, GCCollectionMode.Aggressive, true, true); // what was read to make the picture, gigabytes of it, goes back to Windows now, not in the middle of the battle
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; // v0.1.3 (perf, playtest 11): from here on, no full blocking tidy-up while the battle runs
        _watch.Fresh(); _lastFrame = 0; _minuteDue = false; // v0.3.11 (frame): neither the loading nor the tidying-up just now counts as a frame's
        Console.WriteLine(FormattableString.Invariant($"Battle {Battles}: seed {Setup.Seed}, {Setup.Bugs} bugs, {Setup.Men} people, {w}x{h} {Settings.Quality}; picture made in {watch.Elapsed.TotalSeconds:F1} s; parts: {(_parts.Count == 0 ? "none yet" : string.Join(", ", _parts.Select(p => p.Name)))}"));
    }

    /// <summary>The same battle, drawn another way.</summary>
    private void Remake(PlayContext c)
    {
        var watch = Stopwatch.StartNew(); _gpu.Settle(); _picture!.Dispose(); _picture = null; _picture = Paint(_sim!, ((IEarthed)_sim!).Earth, c.Camera, "Making the picture again"); var (w, h) = (_picture.Width, _picture.Height); _picture.SetOrigin(_camera!.OriginX, _camera.OriginZ); c.Live = _picture.Live;
        _told = _sim!.Tick; c.Live.TickTime = Math.Max(0, _told - 1) * Tick; _time = Math.Max(_time, _told * Tick - 1e-4); if (_told > 0) _picture.Tick(); c.Sight?.Again(); _lastFrame = 0; // v0.3.11 (seams): no slow frame of the battle's
        Console.WriteLine(FormattableString.Invariant($"Picture made again: {w}x{h} {Settings.Quality} in {watch.Elapsed.TotalSeconds:F1} s"));
    }

    // ---- One frame

    /// <remarks>v0.3.7 (pace, F03): first it tells the rules the picture waits, so a batch stepped beside the card ends at the next tick once its time is up (BattleSim.StopAt).</remarks>
    private void Wait(bool quiet = false) { if (Real is { } r) r.PictureWaits = true; try { _ahead?.GetAwaiter().GetResult(); } catch when (quiet) { } _ahead = null; }
    private static long Need(double t) => (long)Math.Floor(t / Tick + 1e-9) + 1;
    /// <summary>v0.3.11 (frame): when this frame began, when the card got its work, what usually follows that until the next one begins (the window, seconds), and what of it was only waiting for the frame limit or a script.</summary>
    private double _frameBegan, _gaveAt, _tail, _aside;
    /// <summary>v0.3.11 (frame): how long this frame will have lasted when the next one begins: the time the next frame moves on by. Nearly all of it has passed by now, so it is known, not
    /// guessed. The length of the frame before was used, and after every long or short frame the tick was either not ready (the next frame stepped it itself, 5 ms in a frame that
    /// was late already) or ready too soon (<see cref="Ahead"/>).</summary>
    private double ThisFrame()
    {
        if (_script is not (null or { Long: true } or { RealTime: true })) return _dt; var now = _clock.Elapsed.TotalSeconds; _gaveAt = now; var all = now - _frameBegan + _tail;
        if (_script is null && Settings.FrameLimit > 0) all = Math.Max(all, _frameAt + 1.0 / Settings.FrameLimit - _frameBegan); return Step(Math.Clamp(all, 0, 0.1), out _, out _) + (_link is null ? 0 : Over(all));
    }
    /// <summary>v0.3.11 (evenness): what a frame usually lasts, and the time that has passed but the picture hasn't gone on by yet (seconds).</summary>
    private double _usual = 1 / 60.0, _owed; private (double Usual, double Owed) _evenWas = (1 / 60.0, 0);
    /// <summary>v0.3.11 (evenness): by how much the picture goes on this frame. The screen shows its pictures at even times, but the loop comes round unevenly (it waits for the card and the
    /// screen by turns: 12 ms, then 22, at a steady 60 pictures a second), and going on by the loop's own time moved everything too far in one picture and too little in the next. So it goes
    /// on by what a frame usually lasts, and a tenth of what is owed on top: no time is lost, and a long frame is made up over the next ones instead of in one jump.</summary>
    private float Even(double real) { _evenWas = (_usual, _owed); var step = Step(real, out var usual, out var owed); (_usual, _owed) = (usual, owed); return (float)step; }
    /// <summary>What <see cref="Even"/> would give for a frame that lasted so long; nothing is changed.</summary>
    /// <remarks>v0.3.11 (seams): at most 0.1 s is owed and 0.05 s given too early, and what would go past either goes into this very step: it was dropped, so the clock lost or won about a fifth
    /// of a second each time the frame rate changed much (60 to 10 a second and back, the end of loading), and 1.5 s in a thousand at 12 a second.</remarks>
    private double Step(double real, out double usual, out double owed)
    {
        usual = _usual + (real - _usual) * 0.04; var all = _owed + real; var step = Math.Clamp(usual + (all - usual) * 0.1, usual * 0.5, Math.Max(usual * 1.5, real * 0.5)); step = Math.Max(Math.Min(step, Math.Min(0.1, all + 0.05)), all - 0.1); owed = all - step; return step;
    }
    /// <summary>v0.3.11 (seams): what a frame lasted beyond the 0.1 s an even step knows. Only an online war makes it up (to 0.5 s), as its clock is the other player's too.</summary>
    private static double Over(double real) => Math.Clamp(real - 0.1, 0, 0.4);
    /// <summary>v0.3.11 (frame): the rules have stepped a tick the picture's clock hasn't quite reached (or a batch). It is shown now and the clock moved up to it. It waited for
    /// the next frame, and all that asks the rules each frame (signs, marks, labels, the hand's own camera) stood a tick ahead of the crowd for one frame. What the clock gained is given back over the next frames, a fifth of each at most.</summary>
    private void Ahead(ref double to, double least) { if (to >= least) return; _lead = Math.Min(Tick, _lead + least - to); to = least; }
    private double _lead;
    /// <summary>v0.3.11 (seams): how far the picture's clock goes on for a frame of dt seconds at the chosen speed, less what it gives back of <see cref="_lead"/>. The frame and the step ahead ask the same.</summary>
    private double On(double dt) => dt * _effective - Back(dt);
    private double Back(double dt) => _lead > 0 && _effective < 2 ? Math.Min(_lead, dt * _effective * 0.2) : 0;
    /// <summary>The card has its work and we would only wait: the next tick, if the next frame will want it. v0.1.3 (perf, playtest 10): in fast time, the next frame's
    /// whole batch of ticks, as many as fit beside the card's drawing (<see cref="AheadMs"/>); the next frame shows them to the picture, the sound and the parts once.</summary>
    private void StepAhead()
    {
        _mainMs = Stopwatch.GetElapsedTime(_workAt).TotalMilliseconds; if (_ahead is not null || _effective <= 0 || _sim!.Tick != _told) return; var dt = ThisFrame(); var need = (_link is not null ? Need(_due + Math.Min(dt, 0.5)) : Need(_time + On(Math.Min(dt, 0.1)))) - _told; if (need <= 0 || _host is { MayStep: false }) return; // v0.3: an online war follows its own clock (_due); the host's war only while it may step
        if (_effective >= Fast && _sim is IWar { AtWar: true } && _tape?.From is null) { _fastAsk = (int)Math.Min(need, 400); Steer(); _ahead = Task.Run(_fastStep); return; } // v0.3.7 (pace, F03): all the frame wants; the clock ends it
        if (Paced || need > 1 && _sim is IWar { AtWar: true } && _tape?.From is null && _link is null /* v0.3.11 (frame): a long frame at 1x needs two ticks or more: one batch, shown once, as at 2x. Shown one by one, every part of the picture did its tick twice and made the next frame long too */) { _pacedAsk = (int)Math.Min(need, 64); if (Paced) Steer(); else if (Real is { } r) { r.PictureWaits = false; r.StopAt = Stopwatch.GetTimestamp() + (long)(Budget * Stopwatch.Frequency / 1000); } /* what a frame may spend on the rules: past it the speed gives way, as below */ _ahead = Task.Run(_pacedStep); return; } // v0.3.3 (v033-perf 4a): 2x and 4x, the next frame's ticks in one go
        _ahead = Task.Run(_step);
    }

    /// <summary>v0.3.3 (v033-perf 4a): 2x and 4x in a war (played, watched or played as the bugs; not a replayed report, not online): the frame's ticks are stepped in one go beside
    /// the card, as fast time does, and the picture, the sound and the parts see them once. Below 2x one tick at a time, as before.</summary>
    private bool Paced => _effective >= 2 && _effective < Fast && _sim is IWar { AtWar: true } && _tape?.From is null && _link is null;
    private int _pacedAsk, _pacedDone; private readonly Action _pacedStep;
    /// <summary>v0.3.3 (v033-perf 4a): the 2x/4x batch stepped beside the card (IWar.Batch keeps every happening of it for the picture).</summary>
    private void PacedAhead()
    {
        var t = Stopwatch.GetTimestamp(); _tape?.Feed(); var n = ((IWar)_sim!).Batch(_pacedAsk); _tape?.Stepped(); var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        _stepMs += ms; RulesMs += ms; RulesTicks += n; if (n > 0) _stepWorst = Math.Max(_stepWorst, ms / n); _pacedDone = n; _fastMs = ms; Measure(_pacedAsk, n, ms);
    }

    /// <summary>v0.3.3 (v033-perf 4a): a 2x/4x frame. What was stepped beside the card is shown once (a fast batch left from a speed change as fast time shows it; the paced batch
    /// with its tick count as the picture tick's span); with nothing stepped ahead (the first frame at this speed) one tick here. Then the frame draws: if the batch fell short,
    /// the speed gives way, not the frame rate (the top bar's real speed says so).</summary>
    private void PacedFrame(PlayContext c, double to)
    {
        if (_fastDone > 0 && _sim!.Tick != _told) { TakeBatch(c, out _); _time = Math.Max(_time, _told * Tick - 1e-5); } // a fast batch left from a step down to 2x/4x: the clock comes up to it, so the battle doesn't stand still while time catches up
        else if (_sim!.Tick != _told) ShowPaced(c);
        else if (_told < Need(to))
        {
            StepOnce(); if (_sim.Tick != _told) { _told = _sim.Tick; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; c.Live.Span = 1; _watch.Lap("rules (the picture waits)"); _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); } }
        }
        _time = Math.Max(_time, Math.Min(to, _told * Tick - 1e-5)); Ticked(c);
    }
    /// <summary>v0.1.3 (perf, playtest 10): the fast-time batch stepped beside the card: asked, done, why it stopped, and how long it took.</summary>
    private void FastAhead()
    {
        var t = Stopwatch.GetTimestamp(); _tape?.Feed(); var n = ((IWar)_sim!).Run(_fastAsk, out var why); _tape?.Stepped(); var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        _stepMs += ms; _fastDone = n; _fastWhy = why; _fastMs = ms; Measure(_fastAsk, n, ms);
    }
    /// <summary>v0.3.7 (pace, F19): measuring only, nothing decides by these. The last batch's ticks asked and done, batches and their ticks since the start, and the ms a tick in
    /// a batch without its one Show (the guess fast time once steered by).</summary>
    private int _lastAsk, _lastDone; private long _batches, _batchTicks;
    private void Measure(int asked, int done, double ms)
    {
        _lastAsk = asked; _lastDone = done; _batches++; _batchTicks += done; if (done <= 0) return; var tick = Math.Max(0, ms - (Real?.ShowMs ?? 0)) / done; _msPerTick = _msPerTick <= 0 ? tick : _msPerTick * 0.7 + tick * 0.3;
    }
    /// <summary>v0.3.7 (pace, F19): fast time, the uploads and the card's waits in words, for the smoke script's state line. Made only when asked.</summary>
    public string Measures()
    {
        var stall = _gpu.LastStall; var r = Real;
        return FormattableString.Invariant($"fast time: {_effective}x asked, {RealSpeed:0.0}x real; last batch asked {_lastAsk}, did {_lastDone} ticks in {_fastMs:0.00} ms (Show {r?.ShowMs ?? 0:0.000} ms), {_msPerTick:0.00} ms a tick; since the start {_batches} batches, {_batchTicks} ticks ({(_batches > 0 ? _batchTicks / (double)_batches : 0):0.0} a batch), {r?.ClockStops ?? 0} ended by the clock; the main thread {_mainMs:0.0} ms a frame")
            + $"\n  uploads: {_gpu.UploadTop(5)}\n  " + FormattableString.Invariant($"waited for the card outside a frame's turn {_gpu.MidFrameWaits} times{(stall == "" ? "" : $", the last at {stall}")}")
            + FormattableString.Invariant($"\n  close-up share {Dirtside.Render.HeroShare.Last.X:0.00} (view {_c?.Camera.ViewWidthMetres ?? 0:0} m wide, {Dirtside.Render.HeroShare.Last.Y * 100:0.0} cm a pixel, eye {Dirtside.Render.HeroShare.Last.Z:0} m from the focus)"); // v0.3.8 (speed, G03)
    }
    private int _fastAsk, _fastDone; private string _fastWhy = ""; private double _fastMs, _mainMs; private long _workAt; private readonly Action _fastStep;
    /// <summary>The rules' share beside the card in fast time: what is left of one frame at app.fastFps after the frame's own work, at most the frame budget. v0.3.7 (pace, F03):
    /// no floor any more; a batch always steps one tick.</summary>
    private double AheadMs => Math.Clamp(1000.0 / Math.Clamp(_effective >= Fast ? InterfaceData.Now.App.FastFps : 60, 10, 240) - _mainMs - 1, 0, Budget); // v0.3.7 review: only 16x and 64x may dip; 2x and 4x keep 60 so their deaths stay live ragdolls (F18)
    /// <summary>v0.3.7 (pace, F03; the owner, 11 Dec: the frame rate may dip in fast time): a batch is steered by the clock, never by a guess of what a tick costs. The rules may end it
    /// once <see cref="AheadMs"/> from now has passed and the picture waits (waits: the main thread steps it itself, so it waits already; else Wait says so).</summary>
    private void Steer(bool waits = false) { if (Real is not { } r) return; r.PictureWaits = waits; r.StopAt = Stopwatch.GetTimestamp() + (long)(AheadMs * Stopwatch.Frequency / 1000); }
    /// <summary>One step of the rules, and everything that belongs to it, on whatever thread has time.</summary>
    private void StepOnce() { var t = Stopwatch.GetTimestamp(); if (!StepWar()) return; var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds; _stepMs += ms; RulesMs += ms; RulesTicks++; _stepWorst = Math.Max(_stepWorst, ms); }
    private double _stepWorst; // v0.3.11 (frame): the longest tick since the last frame looked
    private string Heard() { if (_sound is not { } s) return ""; var m = s.Audio.State(); return $"{m.Voices} voices now, {m.Stats.PeakVoices} at most; {s.Heard} sounds sent, {m.Stats.Started} played, {m.Stats.Stolen} gave way, {m.Stats.Merged} merged with the same sound, {m.Stats.Dropped} found no room, {s.Audio.Underruns} gaps{(s.Audio.Failure is { } f ? "; FAILED: " + f : "")}"; }

    private void Work()
    {
        _watch.Begin(); _gpu.BeginFrame(); _watch.Lap("the card"); /* v0.2 (frames): this frame's slot comes free (the frame two back is done) while the rules tick beside it */ Wait(); _watch.Lap("waiting for the rules"); _watch.Rules(RulesMs, RulesTicks, _stepWorst); _stepWorst = 0; /* v0.3.11 (frame): while nothing steps */ _workAt = Stopwatch.GetTimestamp(); var window = new Vector2(_swapchain.Width, _swapchain.Height); var scale = Ui.ScaleFor(window.X, window.Y); var input = _hands.Take(_dt, scale, out var typed); if (_hands.Caught) input.Mouse = window / scale / 2; // a caught cursor is the middle of the picture
        if (_want is { } want && _making is null) { LeaveWar(); TearDown(); Setup = want; _want = null; _recording = null; (_spareMen, _spareBugs) = Unbounded ?? (220, 3000); if (want.Replay is { } file) { _recording = ProblemReport.Open(file); (_spareMen, _spareBugs) = (_recording.SpareMen, _recording.SpareBugs); Setup = want = want with { Save = _recording.Setup.Save }; } var (men, bugs) = (_spareMen, _spareBugs); var free = Unbounded is not null && want.Replay is null; _making = Task.Run<ISim>(() => want.Online is { } online ? MakeOnline(online) : Make(want, men, bugs, free)); }
        FrameOnline(); SaveWork(); if (_c is not { } c) { Loading(input, window, typed); return; } if (LogoUp) { Blank(input, window, typed, ""); return; } if (GameLog.On(Area.Input)) Typed(input);
        if (_minuteDue) { _minuteDue = false; GameLog.Say(Area.Graphics, MinuteWords()); } // v0.3.11 (frame)
        if (_remake) { _remake = false; Remake(c); }
        var ui = _ui; ui.Begin(input, window, typed); ui.ViewWidth = c.Camera.ViewWidthMetres; Follow(); _view!.Set(ui.Size, _picture!.Aspect, _camera!.OriginX, _camera.OriginZ);
        // Hidden (F10): the parts get a blank hand, so no click reaches the game; the camera, pause and speed keep the real one.
        // Direct control first, with the real hands: its keys win over the hidden interface, the build bar, the commands and the menu (KeyMap.DirectKeys). It sends the hands to the rules
        // now, between steps, so they are latched before the next tick is stepped ahead.
        _watch.Lap("window"); if (_online is { } chat) chat.Keys(input, typed, c.Map, _menu.Open || _bare.On); /* v0.3: the online war's chat takes its key, and every key while it is open, before direct control */ if (!_menu.Open) { _direct?.Steer(c, input); _watch.Lap("Direct control"); } _hands.Want(_direct is { WantsCursor: true } && !_menu.Open);
        var hands = _bare.Step(input, _menu.Open, WarOver, c.Map["hide"]); if (!_menu.Open && !Setup.Spectate && Setup.Online is null) SaveKeys(input); /* v0.3: no saving or loading by hand in an online war */ if (!_menu.Open) foreach (var p in _parts) { if (ReferenceEquals(p, _direct)) continue; p.Update(c, hands); _watch.Lap(p.Name); } Keys(c, input);
        if (c.Direct != DirectView.None && c.Speed > 0) { c.Speed = 1; _was = 1; } // driving by hand: 1x, pause still works
        SlowDown(c); // v0.1.1 (A3 note 22): the tutorial asked for 1x
        OnlineSpeed(c); // v0.3: an online war: 1x, or 0 while the shared pause holds (the menu never pauses it)
        _camera!.Letters = c.Map.Wasd; _camera.PanSpeed = Settings.PanSpeed / 100; // W A S D move the view only in that layout (CONTROLS.md 2); the menu's panning speed
        _camera.Use(Settings, c.Map); c.Prefs = Settings; c.Remember ??= Remember; _edge.Keep(_script is null ? _window : null, EdgeLock.Wanted(c.War is not null && !WarOver, Settings.EdgePan, _hands.Focused, _menu.Open, _hands.Caught, _script is not null)); // v0.1.2 (rtsui): camera keys, look and zoom speed, edge panning kept in the window (B13 gaps 35, 38, 43)
        if (!_menu.Open) _camera!.Update(input, ui.Size, _hands.Focused && _hands.Inside && !input.OverPanel); else if (_menu.Front) c.Camera.YawDeg = (c.Camera.YawDeg + 0.8f * _dt) % 360;
        _effective = _link is not null ? OnlineEffective : !_menu.Open ? c.Speed : _menu.Front ? Behind : 0; _watch.Lap("window"); Advance(c); _direct?.Place(c, (float)Math.Clamp((_time - c.Live.TickTime) * ISimView.TicksPerSecond, 0, 1), _dt); if (_stepMs > 0) { _watch.Add(PlayWatch.Beside, _stepMs); _stepMs = 0; } if (_tape is { From: not null, Playing: false } && !_over) { _over = true; c.Speed = 0; } c.Time = _time; Follow(); _view.Set(ui.Size, _picture.Aspect, _camera.OriginX, _camera.OriginZ); ui.ViewMoved();
        _sound!.Volume = Settings.Volume * (_menu.Open ? AudioData.Current.MenuDuck : 1); var master = Master(); _sound.Audio.Levels(master, Settings.InterfaceVolume, Settings.AmbienceVolume, Settings.AircraftVolume); _sound.Music(Fighting(), _menu.Front, Settings.MusicVolume * master); /* v0.1.2 (app): master, interface, ambience, quiet behind */ _sound.Frame(_time, _dt, _effective == 0, c.Camera, _picture.Aspect, _camera.OriginX, _camera.OriginZ, c, _effective); /* v0.3.10 (issue 92): the radio line, whose eyes, how fast */ _watch.Lap("sound"); _picture.Ready(_time, _drawn, _index, _watch); _watch.Lap("land");
        if (_menu.Open) _menu.Draw(ui); else if (_bare.On) { c.Labels.Skip(); BareNote(ui); } else { ui.Deeds = c.Deeds; foreach (var p in _parts) { p.Draw(c, ui); _watch.Lap(p.Name); } KeepNotices(c, ui); /* v0.3.10 (comments-bubble) */ c.Labels.Draw(ui, input.Mouse); _watch.Lap("Labels"); _script?.Draw(ui); TopLine(c, ui); RealSpeedLine(c, ui); SlowedLine(c, ui); if (_online is not null) OnlineEnding(ui); else if (!Setup.Spectate) Ending(ui); } _online?.Draw(ui, Now, _menu.Open || _bare.On); /* v0.3: over the menu too: the war goes on behind it; with the interface hidden only the line of where the war stands */ SaveWords(ui); ui.End(); _watch.Lap("window");
        if (!_swapchain.TryAcquire(out var image, out var poor)) { _swapchain.Rebuild(_swapchain.Width, _swapchain.Height); return; }
        _watch.Lap("waiting for the screen"); if (_wantReport) { _wantReport = false; _photo = true; _swapchain.RequestCapture(); } AskShot(); var (wrote, waited) = (_gpu.RecordMs, _gpu.WaitMs); _picture.Renderer.Lap ??= _lap ??= _watch.Lap; /* v0.3.8 (speed, G01): choosing what to draw, timed by name */ _gpu.WhileWaiting = _whileWaiting; try { _picture.Draw(_index++, commands => _swapchain.RecordBlit(commands, image, _picture.Renderer.Output, Over, cover: true), _swapchain.SyncFor(image)); } finally { _gpu.WhileWaiting = null; } TookShot();
        _drawn = _time; _watch.Add("writing for the card", _gpu.RecordMs - wrote); _watch.Add("the card", _gpu.WaitMs - waited); _watch.Skip(); if (!_swapchain.Present(image) || poor) _swapchain.Rebuild(_swapchain.Width, _swapchain.Height); _watch.Lap("waiting for the screen"); if (_photo) Photographed(c); Measured();
    }

    /// <summary>The picture is drawn round the origin the camera has chosen.</summary>
    private void Follow() => _picture!.SetOrigin(_camera!.OriginX, _camera.OriginZ);

    /// <summary>The battle behind the first menu: it begins, then hardly moves, so that nobody who reads for some minutes has missed it.</summary>
    private float Behind => _time < 6 ? 1 : _time < 20 ? 0.06f : 0;

    private BattleTape.Recording? _recording; private BattleEnd _endWas; private bool _over;

    /// <summary>The picture for a problem report is here.</summary>
    private void Photographed(PlayContext c)
    {
        _photo = false; Wait(); (int, int, byte[])? picture = null; try { picture = _swapchain.TakeCapture(); } catch (InvalidOperationException e) { GameLog.Say(Area.Graphics, "WRONG: no picture for the report: " + e.Message); } _watch.Report = ProblemReport.Save(_watch.Report is { WordsIn: false } r ? r.Words : "", _tape, Settings, Real is { } real ? ProblemReport.State(real, c) : GuestState(), picture);
    }

    private double _lastFrame; private Action<string>? _lap;
    /// <summary>The frame is done: where its time went, and a line in the log if it was a slow one.</summary>
    private void Measured()
    {
        var now = Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; var ms = _lastFrame > 0 ? now - _lastFrame : 0; _lastFrame = now; if (_index == 5 && Battles == 1) Unmark(); if (ms <= 0 || ms > 5000) return; _watch.End(ms); _sinceSlow += ms / 1000;
        // v0.3.8 (speed, G01): script runs log their slow frames too, marked; never in a battle's first 60 frames (the ground fills without a budget in its first 20, Picture.cs).
        if (_index <= 60) return; if (ms > 50 && _sinceSlow > 2) { _sinceSlow = 0; GameLog.Say(Area.Graphics, FormattableString.Invariant($"A slow frame{Scripted}: {ms:0} ms: {_watch.Worst()}")); } // v0.3.11 (frame): its three longest parts, what each usually takes, and the tidying of memory
        if (_effective <= 0 || _menu.Open) return; var card = 0.0; foreach (var (_, part) in _picture!.Renderer.LastTimings) card += part; _minuteDue |= _watch.Minute(ms, _mainMs, card); // written at the next frame's start: the rules are stepping now, and nobody may look at the bodies
    }
    private bool _minuteDue; private string Scripted => _script is null ? "" : " (scripted)";
    /// <summary>v0.3.11 (frame): once a minute of battle, how it ran, in one line: to see what grows over a long battle, from anybody's log.</summary>
    private string MinuteWords()
    {
        int living = 0, lying = 0; foreach (ref readonly var b in _c!.Battle.Bodies) if (b.Act == Act.Dead) lying++; else living++; var p = _picture!;
        return FormattableString.Invariant($"The last minute{Scripted}: {_watch.MinuteLine()}; picture {p.Width} x {p.Height} ({Settings.RenderScale:0.00} of {_swapchain.Width} x {_swapchain.Height}, {Settings.Quality}), {_c.Camera.ViewWidthMetres:0} m wide, {_effective}x; {living} living, {lying} lying, {p.PiecesLying} pieces");
    }

    private static void Typed(PlayInput i)
    {
        foreach (var k in i.Pressed) GameLog.Say(Area.Input, $"Key {(i.Ctrl ? "Ctrl+" : "")}{(i.Shift ? "Shift+" : "")}{k}"); if (i.LeftPressed || i.RightPressed) GameLog.Say(Area.Input, FormattableString.Invariant($"{(i.LeftPressed ? "Left" : "Right")} button at {i.Mouse.X:0}, {i.Mouse.Y:0}")); if (i.LeftReleased) GameLog.Say(Area.Input, FormattableString.Invariant($"Left button up at {i.Mouse.X:0}, {i.Mouse.Y:0}")); if (i.Wheel != 0) GameLog.Say(Area.Input, FormattableString.Invariant($"Wheel {i.Wheel:0.#}"));
    }

    private void Over(Brutal.VulkanApi.CommandBuffer commands, VkImageView view) => _pass.Record(commands, view, _swapchain.Width, _swapchain.Height);

    /// <summary>v0.3.3 (v033-perf 4a): the ticks stepped ahead shown to the picture, the sound and the parts once, the picture tick spanning all of them.</summary>
    private void ShowPaced(PlayContext c)
    {
        var span = (int)Math.Max(1, _sim!.Tick - _told); var batch = _pacedDone; _pacedDone = 0; _told = _sim.Tick; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; c.Live.Span = span;
        _watch.Lap("rules (the picture waits)"); _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); }
    }

    /// <summary>On by this frame's time at the chosen speed. If the rules take too long for that, less: the battle slows down, it never jumps.</summary>
    private void Advance(PlayContext c)
    {
        if (_link is not null) { AdvanceOnline(c); return; } // v0.3: an online war has its own clock (PlayApp.Online.cs)
        var to = _time + On(_dt); _lead -= Back(_dt); /* v0.3.11 (frame) */ if (_effective == 0 && _watch.Steps > 0 && !_menu.Open) { _watch.Steps--; to = (_told + 1) * Tick - 1e-5; } var began = Stopwatch.GetTimestamp(); var stepped = false;
        if (_effective >= Fast && _sim is IWar { AtWar: true } war && _tape?.From is null) { Run(c, war, to); return; }
        if (Paced) { PacedFrame(c, to); return; } // v0.3.3 (v033-perf 4a)
        if (_fastDone > 0 && _sim!.Tick != _told) { TakeBatch(c, out _); _time = Math.Max(_time, _told * Tick - 1e-5); to = Math.Max(to, _time); }
        else if (_pacedDone > 0 && _sim!.Tick != _told) { ShowPaced(c); Ahead(ref to, (_told - 1) * Tick); /* its last tick goes on now */ if (_fastMs > Budget) to = Math.Min(to, _told * Tick - 1e-5); /* the rules have had their share: no more of them in this frame */ } // v0.3.3 (v033-perf 4a): a 2x/4x batch, then a slower speed or a pause, or (v0.3.11) a long frame's: shown once, not replayed tick by tick // a fast batch, and then a slower speed or a pause: shown now, not replayed tick by tick; the clock comes up to it, so the battle doesn't stand still while time catches up
        else if (_sim!.Tick != _told) Ahead(ref to, _told * Tick); // v0.3.11 (frame)
        while (_told < Need(to))
        {
            if (_sim!.Tick == _told) { if (stepped && Stopwatch.GetElapsedTime(began).TotalMilliseconds > Budget) break; StepOnce(); stepped = true; } // v0.1.2 (app): the frame's budget (data/interface.json app.frameBudgetMs)
            _told++; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; c.Live.Span = 1; _watch.Lap("rules (the picture waits)"); _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); _watch.Lap("sound");
            foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); }
        }
        _time = Math.Max(_time, Math.Min(to, _told * Tick - 1e-5)); Ticked(c);
    }

    /// <summary>Fast time: everything until the frame's time in one go, as long as nothing happens. The picture gets one tick that holds all that happened in them. When the rules stop by themselves, time goes on at 1x and says why.</summary>
    private void Run(PlayContext c, IWar war, double to)
    {
        // v0.1.3 (perf, playtest 10): what was stepped beside the card (one tick, or fast time's batch) is shown to the picture, the sound and the parts once, and then the frame
        // draws: no more rules on this thread, so the frame rate holds and the speed gives way instead (the top bar's real speed says so).
        if (_sim!.Tick != _told)
        {
            var batch = TakeBatch(c, out var whyAhead);
            if (batch > 0) { Ticked(c); if (whyAhead != "") { Stop(c, whyAhead); return; } _time = Math.Max(_time, Math.Min(to, _told * Tick - 1e-5)); return; } // v0.3.7 (pace, F03): fewer than asked with no reason is the clock, not a stop
        }
        var want = (int)Math.Min(Need(to) - _told, 400); if (want <= 0) { _time = Math.Max(_time, Math.Min(to, _told * Tick - 1e-5)); return; }
        // v0.3.7 (pace, F03): the first frame at this speed steps here, in one batch steered by the same clock as the batches beside the card (this thread waits for it, so the
        // picture waits from the start), then shows it once to the picture, the sound and the parts. Only a reason stops fast time, never a short batch.
        Steer(waits: true); var t = Stopwatch.GetTimestamp(); _tape?.Feed(); var n = war.Run(want, out var why); _tape?.Stepped(); var ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds; _stepMs += ms; Measure(want, n, ms);
        _told = _sim.Tick; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; c.Live.Span = 1;
        _watch.Lap("rules (the picture waits)"); _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); }
        Ticked(c);
        if (why != "") { Stop(c, why); return; }
        _time = Math.Max(_time, Math.Min(to, _told * Tick - 1e-5));
    }
    /// <summary>v0.1.3 (perf, playtest 10): the ticks stepped beside the card, all at once: the picture, the sound and the parts see them in one tick (the rules kept every
    /// happening of the batch for it). The answer: how many came as fast time's batch (0: one ordinary tick ahead), and why the rules stopped it.</summary>
    private int TakeBatch(PlayContext c, out string why)
    {
        var batch = _fastDone; why = _fastWhy; _fastDone = 0; _fastWhy = ""; _pacedDone = 0; _told = _sim!.Tick; GameLog.Tick = _told; c.Live.TickTime = (_told - 1) * Tick; c.Live.Span = 1; /* fast time keeps its picture (v0.3.3) */
        _watch.Lap("rules (the picture waits)"); _picture!.Tick(_watch); _sound!.Tick(c.Live); Warm(); foreach (var p in _parts) { p.OnTick(c); _watch.Lap(p.Name); }
        return batch;
    }
    /// <summary>The rules stopped fast time by themselves: 1x, and the reason on the screen a while.</summary>
    /// <summary>v0.3.2 (playtest, item 6): the speed the player had chosen before the rules slowed it to 1x by themselves, and why in two words for the speed buttons ("Slowed: fighting").
    /// Both go when the player picks a speed, pauses or presses + or -.</summary>
    private float _wanted; private string _slowWhy = "";
    private void Slowed(PlayContext c, string why)
    {
        if (_link is not null || why == "The war is over") { _wanted = 0; return; } if (c.Speed > 1) _wanted = c.Speed; if (_wanted <= 1) return; var bugs = BugUi.Playing(c);
        _slowWhy = why switch { "Bugs in sight" => "Slowed: bugs in sight", "Men nearby" => BugUi.Word("slowed.near", "Slowed: men near"), "There is fighting" => bugs ? BugUi.Word("slowed.fight", "Slowed: fighting") : "Slowed: fighting", "Losses" => bugs ? BugUi.Word("slowed.loss", "Slowed: losses") : "Slowed: losses", _ => "Slowed" };
    }
    private void Stop(PlayContext c, string why) { Slowed(c, why); c.Speed = 1; Stopped = why == "" ? "Fast time stopped" : "Fast time stopped: " + why; /* v0.1.2 (C0): no news; v0.3.2 (playtest, item 6): a loss says "Losses" */ _stoppedUntil = _time + 8; GameLog.Say(Area.Game, $"{Stopped} at tick {_told}"); _time = _told * Tick - 1e-5; }

    private void Keys(PlayContext c, PlayInput input)
    {
        if (input.Ctrl && input.Take("F12")) _wantReport = true; if (input.Take("F11")) SetWindow(Settings.Window == "windowed" ? Settings.FullKind : "windowed");
        if (input.Take("Escape")) { if (!_menu.Open) _menu.Show(); else if (_menu.Shown != PlayMenu.Page.None) _menu.Shown = PlayMenu.Page.None; else if (!_menu.Front) Continue(); }
        if (_menu.Open) return; if (input.Take("Pause") || c.Direct != DirectView.None && input.Take("P")) Pause(c); if (input.Take("Space")) Pause(c); if (input.Take("Equal") || input.Take("KpAdd")) Faster(c, 1); if (input.Take("Minus") || input.Take("KpSubtract")) Faster(c, -1); if ((_sim is not IWar { AtWar: true } || Setup.Spectate) && input.Take("Home")) GoHome(); /* v0.1.5: in a spectate battle, back behind the line */ // v0.1.3 (playtest #1): in a war Home is the Headquarters key only (CommandsCamera.cs), never the battle's look at the fighting
    }
    /// <summary>v0.1.1 (A3 note 22): the tutorial asked for 1x: above 1x the speed, and the speed a pause comes back to, become 1x.</summary>
    private void SlowDown(PlayContext c) { if (!c.SlowDown) return; c.SlowDown = false; if (c.Speed > 1) c.Speed = 1; if (_was > 1) _was = 1; }
    private void Pause(PlayContext c) { _wanted = 0; if (_link is { } l) { l.WishPause(l.PausedBy == Dirtside.Sim.Side.Nobody); return; } /* v0.3: shared and counted (IMatchLink) */ if (c.Speed > 0) { _was = c.Speed; c.Speed = 0; } else c.Speed = _was; }
    private void Faster(PlayContext c, int by) { _wanted = 0; if (_link is not null || Speeds.Length == 0) return; /* v0.3: 1x only online */ var s = c.Speed > 0 ? c.Speed : _was; var k = 0; for (var i = 0; i < Speeds.Length; i++) if (MathF.Abs(Speeds[i] - s) < MathF.Abs(Speeds[k] - s)) k = i; c.Speed = Speeds[Math.Clamp(k + by, 0, Speeds.Length - 1)]; }
    /// <summary>The line, or where most has happened in the last seconds.</summary>
    private void GoHome()
    {
        if (Setup.Spectate) { Start(now: false); return; }
        var k = 0; for (var i = 1; i < _heat.Length; i++) if (_heat[i] > _heat[k]) k = i; if (_heat[k] < 4) { _camera?.GoTo(Line, LineWidth, _camera.StartYaw); return; } var sum = Vector3.Zero;
        for (var z = -1; z <= 1; z++) for (var x = -1; x <= 1; x++) if (k % Side + x is >= 0 and < Side and var i && k / Side + z is >= 0 and < Side and var j) { var w = _heat[j * Side + i]; sum += new Vector3((i + 0.5f - Side / 2) * Cell, (j + 0.5f - Side / 2) * Cell, 1) * w; }
        _camera?.GoTo(new Vector2(sum.X, sum.Y) / sum.Z, 95, _camera.StartYaw);
    }
    private void Warm()
    {
        if (_picture!.Live.Due(_told, 10)) for (var i = 0; i < _heat.Length; i++) _heat[i] *= 0.9f; // half gone in three seconds; v0.3.11 (seams): a picture tick may cover several
        foreach (ref readonly var h in _sim!.Happenings) if (h.Kind is HappeningKind.Death or HappeningKind.Hit || h.Kind == HappeningKind.Shot && h.Size < 60) { int x = (int)(h.X / Cell + Side / 2), z = (int)(h.Z / Cell + Side / 2); if (x is >= 0 and < Side && z is >= 0 and < Side) _heat[z * Side + x]++; }
    }

    /// <summary>The body under the mouse: the one whose middle is nearest, within reach. v0.3.9: with none so near, a big body anywhere on it (a Shield bug is far wider than the reach close up).</summary>
    private int Pick(Vector2 at, float reach)
    {
        if (_ui.Busy || _menu.Open) return -1; var best = -1; var least = reach * reach; var big = -1; var bigLeast = 1f; var metre = _ui.Size.X / MathF.Max(1, _camera!.Camera.ViewWidthMetres); var under = _view!.Under(at); var far = 30 + reach * 8 * _camera!.Camera.ViewWidthMetres / _ui.Size.X; // most bodies are nowhere near: no need to ask for their ground
        foreach (ref readonly var b in _c!.Battle.Bodies)
        {
            if (b.Act == Act.Dead || under is { } u && Math.Abs(b.X - u.X) + Math.Abs(b.Z - u.Y) > far * 1.5 || !_view!.Project(_picture!.Live.Place(b.X, b.Z, b.Lift + _sim!.Kinds[b.Kind].Height * 0.5f), out var p)) continue; var d = Vector2.DistanceSquared(p, at); if (d < least) { least = d; best = b.Id; }
            var k = _sim.Kinds[b.Kind]; var half = MathF.Max(k.Radius, k.Height * 0.5f) * metre; if (half > reach && d < half * half * bigLeast) { bigLeast = d / (half * half); big = b.Id; }
        }
        return best >= 0 ? best : big;
    }

    // ---- What the window itself says

    private void TopLine(PlayContext c, Ui ui)
    {
        DevPart? dev = null; foreach (var p in _parts) if (p is DevPart d) dev = d; var speeds = Speeds; // fps only while the developer panel is open
        var watch = Setup.Spectate; // v0.1.5: a spectate battle's bar: the clock, ours and the bugs, the frame rate, pause, speeds and the menu; Restart under it
        var ask = _strip.Draw(ui, watch ? null : c.War, _time, c.Speed, speeds, _counts.AsSpan(0, watch ? Watched() : Counts(c)), dev is { Open: true } || watch ? Fps : -1, out var chosen, PauseOff, SlowedNow(c) ? _wanted : 0);
        if (watch) Restart(ui); else DayDial.Draw(ui, c.War); // v0.1.2 (C0 hook): the sun and moon dial on the top bar (night W1)
        switch (ask)
        {
            case HudStrip.Ask.Pause: Pause(c); break; case HudStrip.Ask.Menu: _menu.Show(); break;
            case HudStrip.Ask.Speed: _wanted = 0; c.Speed = speeds[chosen]; if (speeds[chosen] >= Fast) c.Deeds.Did("time fast"); break;
            case HudStrip.Ask.Supply: foreach (var p in _parts) if (p is WarPanels w) w.ShowSupply(c); break;
        }
        var notice = UiStyle.NoticeY + 12; // under the top bar
        if (_tape?.From is { } r) ui.TextAt(new Vector2(ui.Size.X / 2, notice + 48), _tape.Playing ? string.Create(CultureInfo.InvariantCulture, $"REPLAY  {_told / 20.0:0.0} of {r.End / 20.0:0.0} s{(_tape.FirstWrong >= 0 ? "   NOT THE SAME BATTLE ANY MORE" : "")}") : $"The recording ends here{(_tape.FirstWrong < 0 ? $", exactly as it was ({_tape.Agreed} checks)" : "; it was NOT the same battle")}. From here it is yours.", Ui.Glow, 18, middle: true); if (c.Speed == 0 && _link is null) ui.TextAt(new Vector2(ui.Size.X / 2, notice), PausedWords, Ui.Bone, 20, middle: true); else if (_time < _stoppedUntil && Stopped != "") ui.TextAt(new Vector2(ui.Size.X / 2, notice), Stopped, Ui.Glow, 18, middle: true);
        if (!PictureIsOld) return; const float fit = 400; if (ui.Panel("fit", "", new Vector2((ui.Size.X - fit) / 2, 140), new Vector2(fit, 0), movable: false)) { ui.Text("The picture is stretched to the new window.", Ui.Dim, 14); if (ui.Button("Make it fit (blood is lost)", fit - 24)) _remake = true; } ui.EndPanel();
    }

    /// <summary>While the interface is hidden: a faint line, for a few seconds, that says how to bring it back.</summary>
    private void BareNote(Ui ui) { if (_bare.Note > 0) ui.TextAt(new Vector2(ui.Size.X / 2, UiStyle.NoticeY), HideNote, Ui.Bone with { W = 0.45f * _bare.Note }, UiStyle.TextSmall, middle: true); }
    /// <summary>The hide deed's key as the player reads it (F10 unless changed on the keys page).</summary>
    private string HideKey => KeyMap.Shown(_c?.Map["hide"] ?? "F10");
    /// <summary>"F10: interface back", made again only when the key changes (no new words each frame).</summary>
    private string HideNote { get { var k = HideKey; if (!ReferenceEquals(k, _hideNoteKey)) { _hideNoteKey = k; _hideNote = k + ": interface back"; } return _hideNote; } }
    private string? _hideNoteKey; private string _hideNote = "F10: interface back";

    private int _knownBugs; private WarNow _warNow; private long _countsAt = -100;
    /// <summary>v0.3.3 (v033-ages): the colony's age (or the Hive's growth) for the top bar's last cell, asked with the rest; its words.</summary>
    private AgeNow _agesNow; private readonly AgesWords _agesWords = new();
    /// <summary>The counts at the right of the top bar. In a war: our people as the war counts them, and only the bugs our side knows of (as many as were last seen of each nest), asked every 10 ticks.</summary>
    private int Counts(PlayContext c)
    {
        if (c.War is not { } war) { if (Real is not { } real) return 0; var t = real.Tally; var n = 0; _counts[n++] = new("People", "Ppl", t.Men); if (t.Down > 0) _counts[n++] = new("Down", "Dn", t.Down); _counts[n++] = new("Bugs", "Bugs", t.Bugs, true); return n; }
        if (c.BugsPlayed) return BugCounts(c, war); // v0.2.1: a war played as the bugs counts the Hive (below)
        if (war.Tick - _countsAt >= 10 || war.Tick < _countsAt) { _countsAt = war.Tick; _warNow = war.War; _agesNow = war.Ages; /* v0.3.3 (v033-ages) */ _knownBugs = 0; if (c.Sight is { } s) foreach (ref readonly var b in s.Bugs) if (b.Now) _knownBugs += b.Able; } // v0.1.2 (defences W3; 3-hour run issue 3): only bugs seen now
        var w = _warNow; if (w.Population != _popUsed || w.PopulationCap != _popCap || w.Labourers != _popLab || w.Soldiers * 4096 + w.Engineers != _popSol)
        {
            _popUsed = w.Population; _popCap = w.PopulationCap; _popLab = w.Labourers; _popSol = w.Soldiers * 4096 + w.Engineers; // v0.1.2 (economy W1): words made again only when a number changes
            _popText = string.Create(CultureInfo.InvariantCulture, $"{w.Population} / {w.PopulationCap}"); _popTip = string.Create(CultureInfo.InvariantCulture, $"Population\nLabourers {w.Labourers}\nSoldiers {w.Soldiers}\nEngineers {w.Engineers}{(w.Population - w.Labourers - w.Soldiers - w.Engineers is > 0 and var drivers ? $"\nDrivers {drivers}" : "")}\nRoom {Math.Max(0, w.PopulationCap - w.Population)}"); // v0.1.8 (ui, item 24): each kind once, as the bar names them; the rest of the count are the vehicles' drivers
        }
        _counts[0] = new("Population", "Pop", w.Population, Text: _popText, Icon: "population", Tip: _popTip, Warn: w.Population >= w.PopulationCap); // v0.1.2 (economy W1): used / cap, the hover says who and how much room
        if (w.LabourersIdle != _labFree || w.Labourers != _labAll) { _labFree = w.LabourersIdle; _labAll = w.Labourers; _labText = string.Create(CultureInfo.InvariantCulture, $"{Math.Max(0, w.LabourersIdle)} / {w.Labourers}"); } // v0.1.4 (note 7): free / owned, made again only when a number changes
        _counts[1] = new("Soldiers", "Sol", w.Soldiers); _counts[2] = new("Engineers", "Eng", w.Engineers); _counts[3] = new("Labourers", "Lab", w.Labourers, Text: _labText, Tip: LabTip, Warn: w.LabourersIdle <= 0); _counts[4] = new("Bugs in sight", "Bugs", _knownBugs, true); /* v0.3.2 (playtest, item 7a): it counts those seen now; Records has the war's */
        _agesWords.Age(war, _agesNow); _counts[5] = new("", "", _agesNow.Age, Text: _agesWords.AgeText, Icon: _agesWords.AgeIcon, Tip: _agesWords.AgeTip); // v0.3.3 (v033-ages): the age, its icon; the hover says the next step
        return 6; // v0.1.4 (note 7, the owner): no idle-buildings count here; its key still shows the next idle building (WarPanels)
    }
    /// <summary>v0.2.1: the top bar in a war played as the bugs: nests, bugs, Psybugs (those still walking to their nest in the tip), lesson points, and the men the bugs see now
    /// (KnownBugs holds the squads they see then). Asked every 10 ticks; the words are the bugs' own (data/bug_names.json "count.*"); the tip made again only when its number changes.</summary>
    private int BugCounts(PlayContext c, IWar war)
    {
        if (war.Tick - _countsAt >= 10 || war.Tick < _countsAt) { _countsAt = war.Tick; _bugNow = c.Battle is IBugWar bw ? bw.BugSummary : default; _knownBugs = 0; if (c.Sight is { } s) foreach (ref readonly var b in s.Bugs) if (b.Now) _knownBugs += b.Able; }
        var n = _bugNow; if (n.Coming != _bugComing) { _bugComing = n.Coming; _bugComingTip = string.Create(CultureInfo.InvariantCulture, $"{BugNames.Shown("count.coming", "Coming")} {n.Coming}"); }
        _counts[0] = new(BugNames.Shown("count.nests", "Nests"), BugNames.Shown("count.nests.short", "Nests"), n.Nests); _counts[1] = new(BugNames.Shown("count.bugs", "Bugs"), BugNames.Shown("count.bugs.short", "Bugs"), n.Bugs);
        _counts[2] = new(BugNames.Shown("count.psybugs", "Psybugs"), BugNames.Shown("count.psybugs.short", "Psy"), n.Psybugs, Tip: _bugComingTip); _counts[3] = new(BugNames.Shown("count.points", "Points"), BugNames.Shown("count.points.short", "Pts"), n.Points);
        _counts[4] = new(BugNames.Shown("count.men", "Men seen"), BugNames.Shown("count.men.short", "Men"), _knownBugs, true);
        _agesWords.Growth(war, n, true); _counts[5] = new(BugNames.Shown("count.growth", "Growth"), BugNames.Shown("count.growth.short", "Grw"), 1 + n.Grown, Text: _agesWords.GrowText, Tip: _agesWords.GrowTip); return 6; // v0.3.3 (v033-ages): the Hive's growth
    }
    private BugNow _bugNow; private int _bugComing = -1; private string _bugComingTip = "";
    /// <summary>v0.1.5: a spectate battle's counts, everybody alive on each side as the rules count them (the battle's tally, not the bodies drawn): people standing, people down, bugs.</summary>
    private int Watched()
    {
        if (Real is not { } real) return 0; var t = real.Tally; var n = 0; _counts[n++] = new("People", "Ppl", t.Men); if (t.Down > 0) _counts[n++] = new("Down", "Dn", t.Down); _counts[n++] = new("Bugs", "Bugs", t.Bugs, true); return n;
    }
    /// <summary>v0.1.5: Restart, under the right of the top bar: the same spectate battle from its beginning.</summary>
    private void Restart(Ui ui)
    {
        const float wide = 120; var r = _strip.Right; if (ui.Panel("restart", "", new Vector2(MathF.Max(0, r.Z - wide - UiStyle.Pad), r.W + 4), new Vector2(wide, 0), movable: false) && ui.Button("Restart", wide - 24)) Begin(Setup);
        ui.EndPanel();
    }
    private const string LabTip = "Labourers free / owned"; private int _labFree = -1, _labAll = -1; private string _labText = "";
    private int _popUsed = -1, _popCap = -1, _popLab = -1, _popSol = -1; private string _popText = "", _popTip = "";

    private void Loading(PlayInput input, Vector2 window, string typed)
    {
        Blank(input, window, typed, Setup.Online is { } online ? MakingWords(online) : Setup.Spectate ? "Making the battle..." : $"Making the land and the battle: {Setup.Bugs} bugs, {Setup.Men} people..."); if (_making is not { IsCompleted: true } made) return; _making = null;
        try { var sim = made.GetAwaiter().GetResult(); if (Battles > 0 && !_keepMenu) _menu.Close(); _keepMenu = false; Show(sim); }
        catch (Exception e) when (Setup.Online is not null) { NoOnlineWar(e); } // v0.3: the online war could not be made: said, and back to the lobby
        catch (Exception e) when (Setup.Save is not null)
        {
            GameLog.Say(Area.Files, $"WRONG: the save could not be opened: {e} {(e as SaveTrouble)?.Detail}"); TearDown(); _menu.Show(); _menu.Trouble = e is SaveTrouble t ? t.Message : "The save could not be opened. " + e.GetBaseException().Message; _keepMenu = _menu.Front = true; _want = Setup with { Save = null, War = null, Data = null };
        }
        catch (Exception e) when (Setup.Data is not null)
        {
            // Changed numbers the battle can't use: say it, and play with the game's own.
            Console.Error.WriteLine(e); TearDown(); _menu.Show(); _menu.Trouble = $"The changed numbers could not be used, so this battle has the game's own. ({e.GetBaseException().Message})"; _keepMenu = true; _want = Setup with { Data = null };
        }
    }

    /// <summary>v0.3.11 (load): the sounds, read beside the picture. A hard disk may not be through with them yet: the window goes on meanwhile, and the log says how long it was.</summary>
    private SoundBank Sounds()
    {
        if (!_bank.IsCompleted)
        {
            var watch = Stopwatch.StartNew(); var step = Step("Loading the sounds"); while (Task.WaitAny([_bank], 500) < 0) step();
            GameLog.Say(Area.Game, FormattableString.Invariant($"Loading the sounds: {watch.Elapsed.TotalSeconds:0.0} s more, after the picture"));
        }
        return _bank.GetAwaiter().GetResult();
    }

    /// <summary>Between the pieces of something long: the window listens to Windows and shows that it goes on.</summary>
    private Action Step(string words)
    {
        var n = 0; var first = !ShaderLoader.AnyKept; void Now() { Glfw.PollEvents(); var size = _window.FramebufferSize; if (size.X <= 0 || size.Y <= 0 || !_swapchain.IsUsable) return; Blank(_hands.Take(0, 1, out _), new Vector2(_swapchain.Width, _swapchain.Height), "", words + new string('.', ++n) + (first ? "  (the first time takes longer)" : "")); }
        Now(); return Now;
    }

    /// <summary>The logo of what the game is built with stays this long from the first picture on, whatever else is loading. Nothing can be played before.</summary>
    private const double LogoSeconds = 2.5; private readonly Stopwatch _logo = new();
    public bool LogoUp => _pass.Logo is not null && (!_logo.IsRunning || _logo.Elapsed.TotalSeconds < LogoSeconds);
    private void DrawLogo(string words)
    {
        var l = _pass.Logo!; var ground = _pass.DarkLogo ? new Vector4(0.80f, 0.80f, 0.80f, 1) : new Vector4(0.003f, 0.003f, 0.003f, 1); _ui.Box(Vector2.Zero, _ui.Size, ground); var most = _ui.Size * new Vector2(0.6f, 0.5f); var by = MathF.Min(most.X / l.Width, most.Y / l.Height); var size = new Vector2(l.Width, l.Height) * by; _ui.Logo((_ui.Size - size) / 2, size);
        _ui.TextAt(new Vector2(_ui.Size.X / 2, _ui.Size.Y - 34), words, Ui.Dim, 14, middle: true); _logo.Start();
    }
    public double LogoShown => _logo.Elapsed.TotalSeconds < LogoSeconds ? 0 : LogoSeconds;

    /// <summary>A dark window with a line of words.</summary>
    private void Blank(PlayInput input, Vector2 window, string typed, string words)
    {
        _ui.Begin(input, window, typed); if (LogoUp) { DrawLogo(words); _ui.End(); } else { _ui.TextAt(_ui.Size / 2 - new Vector2(0, 60), Homes.Name.ToUpperInvariant(), Ui.Bone, 54, middle: true); _ui.Box(_ui.Size / 2 - new Vector2(32, 22), new Vector2(64, 4), Ui.Orange); _ui.TextAt(_ui.Size / 2 + new Vector2(0, 12), words, Ui.Dim, 16, middle: true); _ui.End(); }
        if (!_swapchain.TryAcquire(out var image, out _)) { _swapchain.Rebuild(_swapchain.Width, _swapchain.Height); return; }
        _gpu.SubmitAndWait(commands => _swapchain.RecordBlit(commands, image, null, Over), _swapchain.SyncFor(image)); _swapchain.Present(image);
    }
}
