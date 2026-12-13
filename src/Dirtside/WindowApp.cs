using System.Diagnostics;
using System.Numerics;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Brutal.VulkanApi;
using Dirtside.Audio;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside;

/// <summary>
/// The live window: the look-test scene in real time with the player camera. v0.2: two frames in flight (the processor
/// prepares the next frame while the card draws; its buffers reach the card at the submit), vsync, the 1920x1080 render scaled into the window.
/// <para>--smoke-test runs the same loop in a window that is never shown, never focused and takes no real input: a
/// script drives keys, wheel, edge pan, resizes, a zero-size (minimised) phase and a lost focus, checks the results and
/// exits 0 when they are all as expected.</para>
/// </summary>
public static class WindowApp
{
    private const string Title = "Dirtside";
    private const string Controls = "WASD/arrows or screen edge: pan | Q/E: rotate | wheel: zoom | 1/2/3: views | Space: replay | P: pause | [ ]: speed | M: mute | -/=: volume | Esc: quit";

    public static int Run(LiveOptions options, Quality quality)
    {
        var smoke = options.Mode == LiveMode.SmokeTest;
        // Scenery and volumes are read before anything opens, so a bad file stops the run with its name.
        var assets = LookTestAssets.Load();
        // The sound bank and the scene's cues (from the same timeline as the picture), also checked before anything opens.
        var bank = SoundBank.Load().Whole();
        var cues = OfflineMix.CuesOf(assets);

        if (!Glfw.Init())
        {
            var code = Glfw.GetError(out var message);
            throw new InvalidOperationException($"Could not start the window system: {code} {message}");
        }
        // GLFW cannot find BRUTAL's Vulkan loader by itself; touching Vulkan first loads it (see DemoVulkan.cs).
        _ = Vulkan.GetInstanceProcAddr;
        try
        {
            return Loop(options, quality, assets, smoke, bank, cues);
        }
        finally
        {
            Glfw.Terminate();
        }
    }

    private sealed class InputState
    {
        public float Wheel;
        public bool CursorInside;
        public bool SizeChanged;
        public readonly Queue<GlfwKey> Pressed = new();
    }

    private static int Loop(LiveOptions options, Quality quality, LookTestAssets assets, bool smoke, SoundBank bank, IReadOnlyList<Cue> cues)
    {
        Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API);
        Glfw.WindowHint(GlfwWindowHint.Resizable, Glfw.Constants.GLFW_TRUE);
        // Created hidden: the window appears only once the scene is on the GPU (no blank "Not responding" window while
        // loading). The smoke test's window is never shown and never takes focus, so it cannot reach the user's desktop.
        Glfw.WindowHint(GlfwWindowHint.Visible, Glfw.Constants.GLFW_FALSE);
        Glfw.WindowHint(GlfwWindowHint.Focused, smoke ? Glfw.Constants.GLFW_FALSE : Glfw.Constants.GLFW_TRUE);
        Glfw.WindowHint(GlfwWindowHint.FocusOnShow, smoke ? Glfw.Constants.GLFW_FALSE : Glfw.Constants.GLFW_TRUE);

        using var window = Glfw.CreateWindow(new GlfwWindow.CreateInfo { Title = Title, Size = new int2(1600, 900) });
        var input = new InputState();
        window.OnKey += (_, key, _, action, _) =>
        {
            if (action == GlfwKeyAction.Press)
                input.Pressed.Enqueue(key);
        };
        window.OnScroll += (_, offset) => input.Wheel += (float)offset.Y;
        window.OnCursorEnter += (_, entered) => input.CursorInside = entered;
        window.OnFramebufferSize += (_, _) => input.SizeChanged = true;

        var gpu = GpuContext.CreateForWindow(window);
        var script = smoke ? new SmokeScript(window) : null;
        try
        {
            var (renderWidth, renderHeight) = quality.WindowRenderSize(options.Width, options.Height);
            using var world = new LookTestWorld(gpu, assets, renderWidth, renderHeight, quality, particles: true);
            using var swapchain = new Swapchain(gpu, window.FramebufferSize.X, window.FramebufferSize.Y);
            var camera = OrbitCamera.Preset("wide");
            camera.Ground = world.Terrain.CameraHeight;
            var clock = SceneClock.For(assets.Timeline);
            // Sound: the player's volume and mute (default 50%); automated runs are muted and go to a silent loopback
            // device, so nothing ever reaches the speakers from a test.
            // The saved setting stays apart from this run's launch options (--mute, --volume), which are never saved.
            var saved = smoke ? new AudioSettings(Muted: true) : AudioSettings.Load();
            var settings = saved;
            if (options.Volume is { } volume) settings = settings with { Volume = volume };
            if (options.Mute) settings = settings with { Muted = true };
            float Aspect() => window.Size.Y > 0 ? window.Size.X / (float)window.Size.Y : 16f / 9f;
            using var audio = LiveAudio.Start(bank, cues, Listener.From(camera, Aspect()), clock.Time, silent: smoke, settings.Volume, settings.Muted);
            script?.Attach(audio);
            if (!smoke)
                window.Visible = true;
            var frameIndex = 0;
            float? lastDrawnTime = null; // scene time of the last frame actually drawn (the soldiers' previous pose)
            var clockWatch = Stopwatch.StartNew();
            var last = clockWatch.Elapsed.TotalSeconds;
            var titleWatch = Stopwatch.StartNew();
            int titleFrames = 0;
            double titleGpuMs = 0;
            Console.WriteLine(smoke ? "Smoke test: hidden window, scripted input." : $"Window open. {Controls}");

            for (var iteration = 0; !window.ShouldClose; iteration++)
            {
                Glfw.PollEvents();
                var now = clockWatch.Elapsed.TotalSeconds;
                var dt = (float)(now - last);
                last = now;
                if (script is not null)
                {
                    if (script.Done(iteration))
                        break;
                    dt = 1f / 60f; // the script runs on a fixed step so its checks are exact
                    script.Before(iteration, input, swapchain);
                }

                // Keys pressed since the last frame: views, replay, pause, quit.
                while (input.Pressed.TryDequeue(out var key))
                {
                    switch (key)
                    {
                        case GlfwKey.Escape: window.ShouldClose = true; break;
                        case GlfwKey.Space: clock.Replay(); world.Renderer.ResetHistory(); break;
                        case GlfwKey.P: clock.Paused = !clock.Paused; break;
                        case GlfwKey.LeftBracket: clock.ChangeSpeed(-1); break;
                        case GlfwKey.RightBracket: clock.ChangeSpeed(1); break;
                        case GlfwKey.M:
                            audio.Muted = !audio.Muted;
                            saved = AudioSettings.AfterKey(saved, options.Mute, options.Volume is not null, muted: audio.Muted);
                            if (!smoke) saved.Save();
                            break;
                        case GlfwKey.Minus or GlfwKey.KpSubtract or GlfwKey.Equal or GlfwKey.KpAdd:
                            var up = key is GlfwKey.Equal or GlfwKey.KpAdd;
                            audio.Volume = MathF.Round((audio.Volume + (up ? 0.1f : -0.1f)) * 10f) / 10f;
                            saved = AudioSettings.AfterKey(saved, options.Mute, options.Volume is not null, volume: audio.Volume);
                            if (!smoke) saved.Save();
                            break;
                        case GlfwKey.Number1 or GlfwKey.Number2 or GlfwKey.Number3:
                        case GlfwKey.Kp1 or GlfwKey.Kp2 or GlfwKey.Kp3:
                            var number = key is GlfwKey.Number1 or GlfwKey.Kp1 ? 1 : key is GlfwKey.Number2 or GlfwKey.Kp2 ? 2 : 3;
                            camera = OrbitCamera.Preset(LiveViews.ForKey(number)!);
                            camera.Ground = world.Terrain.CameraHeight;
                            world.Renderer.ResetHistory();
                            break;
                    }
                }

                // Minimised or zero-sized: draw nothing, release the swapchain, wait for the window to come back.
                var size = script?.FramebufferOverride ?? window.FramebufferSize;
                if (size.X <= 0 || size.Y <= 0 || (script is null && window.IsIconified))
                {
                    if (swapchain.IsUsable)
                        swapchain.Rebuild(0, 0);
                    script?.SkippedWhileMinimised(iteration);
                    audio.Update(clock.Time, 0f, clock.Cuts, Listener.From(camera, Aspect())); // no picture: the sound holds still
                    if (script is null)
                        Glfw.WaitEventsTimeout(0.1);
                    last = clockWatch.Elapsed.TotalSeconds; // the scene does not jump forward after a long wait
                    continue;
                }
                if (input.SizeChanged || !swapchain.IsUsable || swapchain.Width != size.X || swapchain.Height != size.Y)
                {
                    input.SizeChanged = false;
                    if (!swapchain.Rebuild(size.X, size.Y))
                    {
                        audio.Update(clock.Time, 0f, clock.Cuts, Listener.From(camera, Aspect()));
                        if (script is null)
                            Glfw.WaitEventsTimeout(0.05); // the surface has no area yet: wait instead of spinning
                        continue;
                    }
                }

                var focused = script?.Focused ?? window.IsFocused;
                var cursor = script?.Cursor ?? (focused && input.CursorInside
                    ? new Vector2((float)window.CursorPos.X, (float)window.CursorPos.Y)
                    : (Vector2?)null);
                var controls = script?.Controls(cursor, new Vector2(window.Size.X, window.Size.Y), input.Wheel)
                    ?? new CameraControls(
                        Axis(window, GlfwKey.D, GlfwKey.Right) - Axis(window, GlfwKey.A, GlfwKey.Left),
                        Axis(window, GlfwKey.W, GlfwKey.Up) - Axis(window, GlfwKey.S, GlfwKey.Down),
                        Axis(window, GlfwKey.E, GlfwKey.E) - Axis(window, GlfwKey.Q, GlfwKey.Q),
                        input.Wheel, focused ? cursor : null, new Vector2(window.Size.X, window.Size.Y));
                input.Wheel = 0f;
                CameraInput.Apply(camera, controls, dt);
                if (clock.Advance(dt))
                    world.Renderer.ResetHistory(); // the loop wrapped: a cut back to the scene's start
                audio.Update(clock.Time, clock.Paused ? 0f : clock.Speed, clock.Cuts, Listener.From(camera, Aspect()));

                if (!swapchain.TryAcquire(out var imageIndex, out var suboptimal))
                {
                    input.SizeChanged = true; // out of date: rebuild next frame
                    continue;
                }
                var post = FrameRenderer.SettingsFor(camera, world.Aspect, world.Height, quality.DofTaps);
                world.Particles.SnowTime = clock.Unwrapped;
                // One clock for the whole scene (the timeline's loop); the soldiers' last-frame pose comes from the last drawn
                // frame's time (none after a replay or a wrap, which are cuts).
                float? previousTime = lastDrawnTime is { } drawn && clock.SoldierTime >= drawn ? drawn : null;
                lastDrawnTime = clock.SoldierTime;
                world.Render(camera, clock.Time, frameIndex++, post,
                    commands => swapchain.RecordBlit(commands, imageIndex, world.Renderer.Output), swapchain.SyncFor(imageIndex), previousTime,
                    clock.SoldierTime);
                if (!swapchain.Present(imageIndex) || suboptimal)
                    input.SizeChanged = true;
                script?.After(iteration, swapchain, camera, clock);

                titleFrames++;
                titleGpuMs += world.Renderer.LastTimings.Sum(t => t.Ms);
                if (titleWatch.Elapsed.TotalSeconds >= 0.5)
                {
                    var fps = titleFrames / titleWatch.Elapsed.TotalSeconds;
                    var paused = (clock.Paused ? " | PAUSED" : "") + (clock.Speed != 1f ? FormattableString.Invariant($" | speed {clock.Speed}x") : "")
                        + (audio.Muted ? " | sound off (M)" : FormattableString.Invariant($" | volume {audio.Volume * 100f:F0}%"));
                    window.Title = FormattableString.Invariant(
                        $"{Title} | {fps:F0} fps (GPU {titleGpuMs / titleFrames:F1} ms) | {quality.Name}{paused} | {Controls}");
                    titleWatch.Restart();
                    titleFrames = 0;
                    titleGpuMs = 0;
                }
            }

            if (script is not null)
                script.Report(frameIndex, swapchain, gpu);
        }
        finally
        {
            gpu.Dispose();
        }

        if (gpu.ValidationErrorCount > 0)
        {
            Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s).");
            return 1;
        }
        if (script is not null && script.Failures.Count > 0)
        {
            foreach (var f in script.Failures)
                Console.Error.WriteLine($"Smoke test failed: {f}");
            return 1;
        }
        if (script is not null)
            Console.WriteLine("Smoke test passed.");
        return 0;
    }

    private static float Axis(GlfwWindow window, GlfwKey a, GlfwKey b) =>
        window.GetKey(a) != GlfwKeyAction.Release || window.GetKey(b) != GlfwKeyAction.Release ? 1f : 0f;

    /// <summary>
    /// The smoke test's script, by loop iteration. It never shows, focuses or clicks the window: input is handed to the
    /// loop as numbers, resizes use the hidden window's size, and "minimised" is a zero framebuffer size.
    /// </summary>
    private sealed class SmokeScript(GlfwWindow window)
    {
        public readonly List<string> Failures = [];
        public int2? FramebufferOverride { get; private set; }
        public bool Focused { get; private set; } = true;
        public Vector2? Cursor { get; private set; }

        private float _panX, _rotate, _wheel;
        private int _drawnWhileMinimised, _skippedWhileMinimised, _drawn;
        private int _buildsBeforeMinimise;
        private Vector3 _focusBeforePan, _focusBeforeEdge;
        private float _yawBefore, _widthBefore, _pausedTime;
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "Dirtside-smoke");

        public bool Done(int i) => i >= 330;

        private LiveAudio? _audio;
        private int _seeksBeforeReplay, _audioChecks;
        public void Attach(LiveAudio audio) => _audio = audio;

        /// <summary>Sound after a cut, a pause or a speed change: every cue plays at most once (nothing doubled).</summary>
        private void CheckAudio(int i)
        {
            if (_audio is null)
                return;
            var playing = _audio.Playing();
            var doubled = playing.GroupBy(p => p.Cue).Where(g => g.Count() > 1).Select(g => g.First().Label).ToList();
            Check(doubled.Count == 0, $"frame {i}: sound playing twice: {string.Join(", ", doubled)}");
            _audioChecks++;
        }

        public void Before(int i, InputState input, Swapchain swapchain)
        {
            _panX = _rotate = _wheel = 0f;
            Cursor = null;
            switch (i)
            {
                case 40: _focusBeforePan = Vector3.NaN; break;
                case 70: input.Pressed.Enqueue(GlfwKey.Number2); break;
                case 80: input.Pressed.Enqueue(GlfwKey.Number3); break;
                case 90: input.Pressed.Enqueue(GlfwKey.Number1); break;
                case 100: input.Pressed.Enqueue(GlfwKey.P); break;
                case 120: input.Pressed.Enqueue(GlfwKey.P); break;
                case 125: input.Pressed.Enqueue(GlfwKey.P); break; // pause, then Space must replay and play
                case 130: _seeksBeforeReplay = _audio?.State().Seeks ?? 0; input.Pressed.Enqueue(GlfwKey.Space); break;
                case 136: input.Pressed.Enqueue(GlfwKey.RightBracket); break; // 2x speed
                case 140: window.Size = new int2(1280, 720); break;
                case 150: input.Pressed.Enqueue(GlfwKey.LeftBracket); break; // back to 1x
                case 152: input.Pressed.Enqueue(GlfwKey.M); break;           // mute off and on again (silent device)
                case 153: input.Pressed.Enqueue(GlfwKey.M); break;
                case 165: swapchain.RequestCapture(); break;
                case 170: window.Size = new int2(801, 333); break;
                case 195: swapchain.RequestCapture(); break;
                case 200: _buildsBeforeMinimise = swapchain.Builds; break;
                case 240: window.Size = new int2(1600, 900); break;
            }
            if (i is >= 41 and < 61) _panX = 1f;                      // D held for 20 frames
            if (i is >= 61 and < 66) { _rotate = 1f; }                // E held
            if (i == 66) _wheel = 2f;                                 // two wheel clicks toward the screen
            FramebufferOverride = i is >= 205 and < 235 ? new int2(0, 0) : null; // minimised for 30 frames
            Focused = !(i is >= 260 and < 280);                       // alt-tabbed away
            if (i is >= 260 and < 300) Cursor = new Vector2(1f, 450f); // cursor at the left edge: pans only when focused
        }

        public CameraControls Controls(Vector2? cursor, Vector2 windowSize, float wheel) =>
            new(_panX, 0f, _rotate, _wheel + wheel, Focused ? cursor : null, windowSize);

        public void SkippedWhileMinimised(int i) => _skippedWhileMinimised++;

        public void After(int i, Swapchain swapchain, OrbitCamera camera, SceneClock clock)
        {
            _drawn++;
            if (i is >= 205 and < 235)
                _drawnWhileMinimised++;
            switch (i)
            {
                case 40: _focusBeforePan = camera.Focus; _yawBefore = camera.YawDeg; _widthBefore = camera.ViewWidthMetres; break;
                case 66:
                    Check(camera.Focus.X > _focusBeforePan.X + 5f, $"D did not pan right (focus {camera.Focus}, was {_focusBeforePan})");
                    Check(Math.Abs(camera.YawDeg - _yawBefore) > 4f, $"E did not rotate (yaw {camera.YawDeg})");
                    Check(camera.ViewWidthMetres < _widthBefore - 1f, $"the wheel did not zoom in (width {camera.ViewWidthMetres})");
                    break;
                case 75: Check(camera.ViewWidthMetres == 40f, $"key 2 did not pick the medium view ({camera.ViewWidthMetres} m)"); break;
                case 85: Check(camera.ViewWidthMetres == 12f, $"key 3 did not pick the extreme view ({camera.ViewWidthMetres} m)"); break;
                case 95: Check(camera.ViewWidthMetres == 70f && camera.Focus == Vector3.Zero, "key 1 did not pick the wide view"); break;
                case 50 or 110 or 128 or 145 or 158 or 250 or 300: CheckAudio(i); break;
                case 137: Check(clock.Speed == 2f, $"] did not double the speed ({clock.Speed}x)"); break;
                case 151: Check(clock.Speed == 1f, $"[ did not bring the speed back ({clock.Speed}x)"); break;
                case 154: Check(_audio?.Muted == true, "M twice did not leave the sound muted"); break;
                case 101: _pausedTime = clock.Time; Check(clock.Paused, "P did not pause"); break;
                case 119: Check(clock.Time == _pausedTime, $"time moved while paused ({_pausedTime} -> {clock.Time})"); break;
                case 121: Check(!clock.Paused && clock.Time > _pausedTime, "P did not resume"); break;
                case 130: Check(!clock.Paused && Math.Abs(clock.Time - (clock.ReplayAt + 1f / 60f)) < 1e-4f, $"Space did not replay from {clock.ReplayAt} (t = {clock.Time})"); break;
                case 160: Check(swapchain.Width == 1280 && swapchain.Height == 720, $"no rebuild for 1280x720 (swapchain {swapchain.Width}x{swapchain.Height})"); break;
                case 165: CheckCapture(swapchain, "window_1280x720.png", expectBars: false); break;
                case 190: Check(swapchain.Width == 801 && swapchain.Height == 333, $"no rebuild for 801x333 (swapchain {swapchain.Width}x{swapchain.Height})"); break;
                case 195: CheckCapture(swapchain, "window_801x333.png", expectBars: true); break;
                case 236:
                    Check(swapchain.Builds > _buildsBeforeMinimise, "the swapchain was not rebuilt after the minimised phase");
                    break;
                case 259: _focusBeforeEdge = camera.Focus; break;
                case 279: Check(camera.Focus == _focusBeforeEdge, "the screen edge panned while the window was not focused"); break;
                case 299: Check(camera.Focus.X < _focusBeforeEdge.X - 2f, "the left screen edge did not pan left once focused again"); break;
                case 320: Check(swapchain.Width == 1600 && swapchain.Height == 900, $"no rebuild back to 1600x900 ({swapchain.Width}x{swapchain.Height})"); break;
            }
        }

        private void CheckCapture(Swapchain swapchain, string name, bool expectBars)
        {
            var (w, h, rgba) = swapchain.TakeCapture();
            Directory.CreateDirectory(_folder);
            var path = Path.Combine(_folder, name);
            PngWriter.Save(path, w, h, rgba);
            Console.WriteLine($"Window image {w}x{h}: {path}");
            float Luma(int x, int y)
            {
                var o = (y * w + x) * 4;
                return (rgba[o] + rgba[o + 1] + rgba[o + 2]) / 3f;
            }
            var centre = Luma(w / 2, h / 2);
            Check(centre > 40f, $"{name}: the window centre is dark ({centre:F0}): the scene did not reach the window");
            var edge = Luma(1, h / 2);
            if (expectBars)
                Check(edge < 2f, $"{name}: expected a black bar at the left edge, got {edge:F0}");
            else
                Check(edge > 20f, $"{name}: the picture does not reach the left edge ({edge:F0})");
        }

        private void Check(bool ok, string failure)
        {
            if (!ok)
                Failures.Add(failure);
        }

        public void Report(int frames, Swapchain swapchain, GpuContext gpu)
        {
            Check(_drawnWhileMinimised == 0, $"{_drawnWhileMinimised} frames were drawn while minimised");
            Check(_skippedWhileMinimised >= 30, $"only {_skippedWhileMinimised} loop turns were skipped while minimised");
            Check(_drawn >= 290, $"only {_drawn} frames drawn");
            if (_audio is { } audio)
            {
                var (sceneTime, seeks, voices, stats) = audio.State();
                Check(audio.Failure is null, $"sound failed: {audio.Failure}");
                Check(audio.BlocksRendered > 100, $"the sound thread rendered only {audio.BlocksRendered} blocks");
                Check(seeks > _seeksBeforeReplay, $"Space did not cut the sound (seeks {_seeksBeforeReplay} -> {seeks})");
                Check(_audioChecks >= 7, $"only {_audioChecks} sound checks ran");
                Console.WriteLine(FormattableString.Invariant(
                    $"Sound: {audio.Device}, muted {audio.Muted}, {audio.BlocksRendered} blocks rendered ({audio.RenderSeconds / Math.Max(audio.BlocksRendered, 1) * 1000:F3} ms each, {Mixer.Block / (double)Mixer.Rate * 1000:F2} ms of sound), ") +
                    FormattableString.Invariant($"{seeks} cuts, {stats.Started} voices started, {stats.Stolen} gave way, {stats.Dropped} dropped, at most {stats.PeakVoices}, {audio.Underruns} underruns, scene time {sceneTime:F2}"));
            }
            Console.WriteLine($"Smoke test: {frames} frames drawn, {_skippedWhileMinimised} turns skipped while minimised (0 drawn), " +
                $"swapchain built {swapchain.Builds} times ({swapchain.Format}, {swapchain.PresentMode}, {swapchain.ImageCount} images), window visible: {window.Visible}");
        }
    }
}
