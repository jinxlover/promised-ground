using System.Numerics;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Live;

/// <summary>
/// One share of the live picture (the crowd, the effects, the gore, the places...). Every non-abstract class with a public
/// constructor taking a <see cref="LiveContext"/> is found and made by itself: nobody edits a shared list.
/// It adds its passes to <see cref="LiveContext.Renderer"/> in its constructor.
/// </summary>
public interface ILivePart : IDisposable
{
    /// <summary>For --parts and the timings.</summary>
    string Name { get; }
    /// <summary>Lower goes first (default 100).</summary>
    int Order => 100;
    /// <summary>After each step of the simulation. <see cref="ISimView.Happenings"/> and the spans are valid here only:
    /// copy what the frames need. A happening's moment is <c>c.TickTime + happening.At / 20</c>.</summary>
    void OnTick(LiveContext c);
    /// <summary>Before each drawn frame. Draw bodies between the last two ticks by <see cref="LiveContext.Blend"/>.</summary>
    void Frame(LiveContext c);
    /// <summary>A line for the end-of-run summary, or null.</summary>
    string? Summary => null;
}

/// <summary>What the parts share.</summary>
public sealed class LiveContext
{
    public required GpuContext Gpu { get; init; }
    public required FrameRenderer Renderer { get; init; }
    /// <summary>The material library and still scenery.</summary>
    public required MeshPass Meshes { get; init; }
    public required ISim Sim { get; init; }
    public required OrbitCamera Camera { get; init; }
    public required Quality Quality { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    /// <summary>Called now and then by parts that load for long, so a window can show that something happens.</summary>
    public Action? Working { get; init; }
    /// <summary>The map point that is (0, 0, 0) in the picture. Subtract it in double, then use floats.</summary>
    public double OriginX { get; set; }
    public double OriginZ { get; set; }
    /// <summary>Seconds since this run began, for the frame being drawn (always one tick behind the simulation) and the one before it
    /// (equal after a cut or in a still, so nothing has velocity).</summary>
    public double Time { get; set; }
    public double PreviousTime { get; set; }
    /// <summary>When the last finished tick began and ended: the frame lies between, 0..1 = <see cref="Blend"/>.</summary>
    public double TickTime { get; set; }
    public float Blend { get; set; }
    /// <summary>v0.3.3 (v033-perf 4a): how many of the rules' ticks the last picture tick covered (1, or a 2x/4x frame's batch). A part whose OnTick does a fixed amount
    /// each call (a chance, a count) does it this many times over.</summary>
    public int Span { get; set; } = 1;
    /// <summary>v0.3.3 (v033-perf 4a): 0..1 from the picture tick before to the last one, for what is drawn between the two (positions, poses, turns): (Span - 1 + Blend) / Span.
    /// With Span 1 it is <see cref="Blend"/>. Blend itself stays the clock within the last tick.</summary>
    public float Between { get; set; }
    /// <summary>v0.3.3 (v033-perf 4a): how many of the ticks the last picture tick covered (<paramref name="tick"/> - Span + 1 .. <paramref name="tick"/>) fall on a multiple of
    /// <paramref name="every"/>: what something done "every n ticks" owes now, so a 2x/4x batch neither skips nor doubles it.</summary>
    public int Times(long tick, int every)
    {
        var span = Math.Max(1, Span); if (every <= 1) return span; var r = (int)((tick % every + every) % every); return r >= span ? 0 : 1 + (span - 1 - r) / every;
    }
    /// <summary>v0.3.3 (v033-perf 4a): whether one of the ticks the last picture tick covered falls on a multiple of <paramref name="every"/>.</summary>
    public bool Due(long tick, int every) => Times(tick, every) > 0;
    public int FrameIndex { get; set; }
    public float Aspect => Width / (float)Height;
    public Vector3 Place(double x, double z, float lift = 0) => new((float)(x - OriginX), Sim.Ground(x, z) + lift, (float)(z - OriginZ));
}
