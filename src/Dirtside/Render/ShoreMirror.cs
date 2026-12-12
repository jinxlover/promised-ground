using Brutal.VulkanApi;
using Dirtside.Gfx;

namespace Dirtside.Render;

/// <summary>
/// v0.3.8 (shore track, G19b): what water and pools need to mirror the world close up on a card with rays: last frame's finished picture (the TAA history PostPass
/// wrote last, <see cref="FrameLighting.ShoreHistoryBinding"/>) and last frame's half-size depth (the ambient pass's depth history, <see cref="FrameLighting.ShoreDepthBinding"/>),
/// pointed at in set 0 of the slot each frame records into. The two passes keep their own turns, so each frame's slot is checked against them before anything is recorded:
/// once both turn with the slots no set is written again (a write waits for the card, so it must stay rare). shaders/mirror.glsl reads them.
/// Owned by FrameRenderer; one a renderer.
/// </summary>
public sealed unsafe class ShoreMirror : IDisposable
{
    /// <summary>1 when this frame's set holds last frame's picture and depth and they belong to this view (no cut, no fresh TAA), else 0: then water mirrors the sky only.
    /// Read by LookSlots.Shore into frame.lookShore2.x; written by <see cref="Point"/>, before the look slots.</summary>
    public static float Ready { get; private set; }
    /// <summary>How far from the eye (m) the ground is drawn with the mirror (shaders/ground_near.frag, NEAR_MIRROR), 0: nowhere. LookSlots.Shore sets it each frame from
    /// look.shore.mirrorReach and the hero share; Ground/GroundPass.cs reads it.</summary>
    public static float NearReach { get; set; }

    private readonly GpuContext _gpu;
    private readonly VkSampler _linear, _nearest;
    private readonly GpuImage?[] _history = new GpuImage?[GpuContext.FramesInFlight], _depth = new GpuImage?[GpuContext.FramesInFlight];

    public ShoreMirror(GpuContext gpu)
    {
        _gpu = gpu;
        Ready = 0;
        if (!gpu.HasRays) return;
        _linear = Sync.CreateSampler(gpu, VkFilter.Linear);
        _nearest = Sync.CreateSampler(gpu, VkFilter.Nearest);
    }

    /// <summary>Once a frame, before the frame's constants are made and before anything is recorded (GpuContext.Slot is this frame's slot then).
    /// <paramref name="fresh"/>: a cut or a fresh TAA, so last frame's picture is of another view.</summary>
    public void Point(FrameLighting frame, PostPass post, Rt.RtAmbientPass? ambient, bool fresh)
    {
        Ready = 0;
        if (!_gpu.HasRays || ambient is null) return;
        var history = post.LastHistory;
        if (history is null) return; // TAA has not run yet: its pictures are not in General layout
        // Before this frame's Record, the depth the ambient pass wrote last is last frame's.
        var depth = ambient.DepthHistory(ambient.Turn);
        var slot = _gpu.Slot;
        if (!ReferenceEquals(_history[slot], history)) { frame.SetFrameImage(FrameLighting.ShoreHistoryBinding, slot, history.View, _linear); _history[slot] = history; }
        if (!ReferenceEquals(_depth[slot], depth)) { frame.SetFrameImage(FrameLighting.ShoreDepthBinding, slot, depth.View, _nearest); _depth[slot] = depth; }
        Ready = fresh ? 0 : 1;
    }

    public void Dispose()
    {
        Ready = 0; NearReach = 0;
        if (!_linear.IsNull()) _gpu.Device.DestroySampler(_linear, null);
        if (!_nearest.IsNull()) _gpu.Device.DestroySampler(_nearest, null);
    }
}
