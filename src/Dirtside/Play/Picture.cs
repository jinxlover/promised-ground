using System.Numerics;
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

    public Picture(GpuContext gpu, ISim sim, Earth earth, OrbitCamera camera, Quality quality, int width, int height, Action? step = null)
    {
        _parts = []; _renderer = new FrameRenderer(gpu, width, height, earth, quality); try
        {
        step?.Invoke(); _meshes = new MeshPass(gpu, _renderer.Lighting) { LodPixels = quality.LodPixels }; _renderer.Opaque.Add(_meshes); _renderer.Casters.Add(_meshes); _renderer.Ground!.Tiles.SetOrigin(0, 0);
        Live = new LiveContext { Gpu = gpu, Renderer = _renderer, Meshes = _meshes, Sim = sim, Camera = camera, Quality = quality, Width = width, Height = height, Working = step };
        step?.Invoke(); _dressing = new GroundDressing(_meshes, _renderer.Ground); LiveRun.Make(Live, null, step, _parts);
        }
        catch { Dispose(); throw; } // out of memory, perhaps: a smaller one may be tried next
    }

    public void Tick(PlayWatch? w = null) { foreach (var p in _parts) { p.OnTick(Live); w?.Lap(p.Name + ", tick"); } }
    public IEnumerable<(string Name, string Line)> Summaries() { foreach (var p in _parts) if (p.Summary is { } s) yield return (p.Name, s); }

    /// <summary>Before drawing, while the rules stand still: everything that reads the battle.</summary>
    public void Ready(double time, double previous, int index, PlayWatch? w = null)
    {
        var c = Live; c.Time = time; c.PreviousTime = previous; c.FrameIndex = index; c.Blend = (float)Math.Clamp((time - c.TickTime) * ISimView.TicksPerSecond, 0, 1); foreach (var p in _parts) { p.Frame(c); w?.Lap(p.Name); } _renderer.Ground!.Tiles.Budget = _frames++ > 20 ? 10 : int.MaxValue;
        _dressing.Frame(c.Camera.Focus, c.Camera.ViewWidthMetres * 1.2f / MathF.Sin(Math.Max(c.Camera.PitchDeg - 6, 6) * MathF.PI / 180));
    }

    public void Draw(int index, Action<Brutal.VulkanApi.CommandBuffer> after, PresentSync sync)
    {
        var c = Live; var post = FrameRenderer.SettingsFor(c.Camera, c.Aspect, c.Height, c.Quality.DofTaps) with { ShadowCool = 0.45f, Saturation = 0.92f, Exposure = 0.68f, Contrast = 0.42f }; post = post with { DofPixels = post.DofPixels * 0.4f };
        _renderer.Render(c.Camera, (float)c.Time, index, post, after, sync);
    }

    public void Dispose() { for (var i = _parts.Count - 1; i >= 0; i--) _parts[i].Dispose(); _meshes?.Dispose(); _renderer.Dispose(); }
}
