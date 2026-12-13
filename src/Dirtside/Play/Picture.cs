using System.Numerics;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Ground;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>The battle's picture for the window: the renderer and every <see cref="ILivePart"/>, as <see cref="LiveRun"/> puts them together. Can be thrown away and made again while the battle stands still.</summary>
public sealed class Picture : IDisposable
{
    private readonly FrameRenderer _renderer; private readonly MeshPass _meshes = null!; private readonly GroundDressing _dressing = null!; private readonly List<ILivePart> _parts; private int _frames;
    public LiveContext Live { get; } = null!;
    public FrameRenderer Renderer => _renderer;
    public int Width => Live.Width; public int Height => Live.Height;
    public float Aspect => Live.Aspect;

    /// <param name="outputWidth">The window's size (0: the render's): TAA rebuilds the picture at it from the smaller render.</param>
    public Picture(GpuContext gpu, ISim sim, Earth earth, OrbitCamera camera, Quality quality, int width, int height, Action? step = null, int outputWidth = 0, int outputHeight = 0)
    {
        _parts = []; FocusOn = null; /* v0.3.8 (light, G27): no squad of an earlier battle */ _renderer = new FrameRenderer(gpu, width, height, earth, quality, outputWidth, outputHeight); if (sim is Dirtside.Sim.Battle.IChanging { Data: { } data }) { _renderer.Look = data.Look; _renderer.Sun = SunLight.From(data.Look); _clear = OpenAir.From(data.Look); } try // Build 5: planet.json "look" (today's values)
        {
        LoadTimes.Lap("land and sky"); if (sim is Dirtside.Sim.Battle.IChanging { Data: { } now }) Crowd.CrowdAhead.Begin(sim, (now.Look.Frames ?? Effects.LiveVolumes.DefaultFrames).CrowdBetween); // v0.3.11 (load): the bodies are made beside all this
        step?.Invoke(); _meshes = new MeshPass(gpu, _renderer.Lighting) { LodPixels = quality.LodPixels }; _renderer.Opaque.Add(_meshes); _renderer.Casters.Add(_meshes); _renderer.Ground!.Tiles.SetOrigin(0, 0);
        Live = new LiveContext { Gpu = gpu, Renderer = _renderer, Meshes = _meshes, Sim = sim, Camera = camera, Quality = quality, Width = width, Height = height, Working = step };
        LoadTimes.Lap("materials"); step?.Invoke(); _dressing = new GroundDressing(_meshes, _renderer.Ground); LoadTimes.Lap("trees and stones"); LiveRun.Make(Live, null, step, _parts);
        }
        catch { Dispose(); throw; } // out of memory, perhaps: a smaller one may be tried next
    }

    /// <remarks>v0.3.11 (frame): the laps' names are made once (one was put together for every part, every tick).</remarks>
    public void Tick(PlayWatch? w = null) { if (_tickNames.Length != _parts.Count) _tickNames = [.. _parts.Select(p => p.Name + ", tick")]; for (var i = 0; i < _parts.Count; i++) { _parts[i].OnTick(Live); w?.Lap(_tickNames[i]); } }
    private string[] _tickNames = [];
    /// <summary>v0.3.11 (frame): torn pieces on the ground now, for the log's minute line.</summary>
    public int PiecesLying { get { var n = 0; foreach (var p in _parts) if (p is Gore.GorePart g) n += g.Lying; return n; } }
    /// <summary>The map point that is (0, 0) in the picture from now on: everything drawn moves the other way, so nothing seems to happen.</summary>
    public void SetOrigin(double x, double z)
    {
        if (x == Live.OriginX && z == Live.OriginZ) return; var by = new System.Numerics.Vector3((float)(Live.OriginX - x), 0, (float)(Live.OriginZ - z)); (Live.OriginX, Live.OriginZ) = (x, z); _renderer.Ground!.Tiles.SetOrigin(x, z); _renderer.Moved(by); _meshes.Moved(by);
    }
    public IEnumerable<(string Name, string Line)> Summaries() { foreach (var p in _parts) if (p.Summary is { } s) yield return (p.Name, s); }

    /// <summary>Before drawing, while the rules stand still: everything that reads the battle.</summary>
    public void Ready(double time, double previous, int index, PlayWatch? w = null)
    {
        var c = Live; c.Time = time; c.PreviousTime = previous; c.FrameIndex = index; c.Blend = (float)Math.Clamp((time - c.TickTime) * ISimView.TicksPerSecond, 0, 1); c.Between = c.Span <= 1 ? c.Blend : (c.Span - 1 + c.Blend) / c.Span; // v0.3.3 (v033-perf 4a)
        WindNow.Turn(Math.Max(0, c.Sim.Tick - 1 + c.Blend) / ISimView.TicksPerSecond, c.Sim.Seed); // v0.1.7 (item 6): the wind's way, from the war's clock, before anything reads it
        foreach (var p in _parts) { p.Frame(c); w?.Lap(p.Name); } _renderer.Ground!.Tiles.Budget = _frames++ > 20 ? 10 : int.MaxValue;
        Day(c); Air(c.Camera); _dressing.Burnt(c.Sim as IWar); /* v0.3.10 (v0310-bugs-seen) */ _dressing.Cleared(Dirtside.Ground.StripGround.Now); /* v0.3.10 (v0310-picture) */ _dressing.Frame(c.Camera.Focus, c.Camera.ViewWidthMetres * 1.2f / MathF.Sin(Math.Max(c.Camera.PitchDeg - 6, 6) * MathF.PI / 180), 1 - Math.Clamp(MathF.Log(c.Camera.ViewWidthMetres / 1700) / MathF.Log(2.3f), 0, 1), aside: _frames > 20);
    }

    /// <summary>The shadows of clouds and the haze belong to somebody standing under them: from far up they would only hide the land.</summary>
    private void Air(Scene.OrbitCamera camera)
    {
        var up = Math.Clamp(MathF.Log(camera.ViewWidthMetres / 900) / MathF.Log(6), 0, 1); up = up * up * (3 - 2 * up); var a = _clear; _renderer.Air = up == 0 ? _clear : a with { Clouds = a.Clouds * (1 - up), Haze = a.Haze * (1 - 0.65f * up) };
    }
    private OpenAir _clear = OpenAir.From(Dirtside.Sim.Battle.BattleData.GameLook);

    /// <summary>v0.1.2 (night W1): the day's light, from the rules' clock (DayClock: the tick and look.day, as IWar.DayAt). Only in a war: the battle behind the menu keeps
    /// the look's own noon. The war's speed is measured from the ticks themselves, so the light's steps grow with it above 4x.</summary>
    private void Day(LiveContext c)
    {
        if (c.Sim is not IWar { AtWar: true } || c.Sim is not Dirtside.Sim.Battle.IChanging { Data: { } data }) { if (_renderer.Day is not null) { _renderer.Day = null; _renderer.Sun = SunLight.From(_renderer.Look); _clear = OpenAir.From(_renderer.Look); } return; } // out of the war: the look's own noon again
        var tick = Math.Max(0, c.Sim.Tick - 1 + c.Blend);
        var now = System.Diagnostics.Stopwatch.GetElapsedTime(Started).TotalSeconds; // the war's own time runs with its speed: the speed is ticks against the wall clock
        if (now - _speedAt >= 0.5) { var ran = (tick - _speedTick) / (now - _speedAt) / ISimView.TicksPerSecond; if (_speedAt > 0) _speed = ran is >= 0 and <= 256 ? (float)ran : 1; _speedAt = now; _speedTick = tick; } // a load or a jump in the clock is not speed
        var day = DayClock.At(tick, data.Look, MathF.Max(1, _speed)); _renderer.Day = day; _renderer.Sun = day.Light; _clear = day.Air;
    }
    private double _speedAt, _speedTick; private float _speed = 1; private static readonly long Started = System.Diagnostics.Stopwatch.GetTimestamp();

    /// <summary>v0.1.2 (app; B13 gap 60): the player's brightness, times the grade's exposure (1: as the look and the hour say).</summary>
    public static float Brightness { get; set; } = 1;

    /// <summary>v0.3.8 (light, G27): where the film blur focuses: the middle of the selected squads (picture metres, set by the commands each frame), when it is on the
    /// screen; null or off it: the middle of the screen, as before. Never the cursor.</summary>
    public static Vector3? FocusOn { get; set; }
    private float _focus = -1; private long _focusAt;

    /// <summary>v0.3.8 (light, G27): the focus distance this frame: toward the selection's (or the screen middle's) over look.light.focusEase seconds.</summary>
    private float Focus(OrbitCamera camera, float aspect)
    {
        var eye = camera.Position(aspect); var want = Vector3.Distance(eye, camera.Focus);
        if (FocusOn is { } on && !camera.HasEye)
        {
            var clip = Vector4.Transform(new Vector4(on, 1), camera.ViewProj(aspect));
            if (clip.W > 0.1f && MathF.Abs(clip.X) < clip.W * 0.95f && MathF.Abs(clip.Y) < clip.W * 0.95f) want = clip.W; // the blur measures along the view axis
        }
        var now = System.Diagnostics.Stopwatch.GetTimestamp(); var dt = _focusAt == 0 ? 1f : (float)System.Diagnostics.Stopwatch.GetElapsedTime(_focusAt, now).TotalSeconds; _focusAt = now;
        var ease = _renderer.Look.Light.FocusEase;
        _focus = _focus < 0 || ease <= 0 ? want : _focus + (want - _focus) * (1 - MathF.Exp(-dt / ease * 3f)); // most of the way (95%) in focusEase seconds
        return _focus;
    }

    public void Draw(int index, Action<Brutal.VulkanApi.CommandBuffer> after, PresentSync sync)
    {
        var c = Live; var post = FrameRenderer.SettingsFor(c.Camera, c.Aspect, _renderer.Output.Height, c.Quality.DofTaps, Focus(c.Camera, c.Aspect)) with { ShadowCool = _renderer.Look.ShadowCool, Saturation = _renderer.Look.Saturation, Exposure = (_renderer.Day?.Exposure ?? _renderer.Look.Exposure) * Brightness, Contrast = _renderer.Look.Contrast, HighlightWarm = _renderer.Look.HighlightWarm }; post = post with { DofPixels = post.DofPixels * 0.4f };
        _renderer.Render(c.Camera, (float)c.Time, index, post, after, sync);
    }

    public void Dispose() { Live?.Gpu?.Settle(); /* v0.2 (frames) */ for (var i = _parts.Count - 1; i >= 0; i--) _parts[i].Dispose(); _meshes?.Dispose(); _renderer.Dispose(); }
}
