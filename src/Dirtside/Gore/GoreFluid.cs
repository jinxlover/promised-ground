using System.Numerics;
using System.Runtime.InteropServices;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;
using Dirtside.Render;

namespace Dirtside.Gore;

/// <summary>A drop in the air (48 bytes). Its path is closed form (drag against speed), so the card needs only this.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Drop { public Vector3 From; public float Birth; public Vector3 Speed; public float Life; public float Radius, Drag, Chance, Human; }

/// <summary>A sheet or a string of fluid (96 bytes): a patch of points that each fly their own path, so it stretches and tears.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Web
{
    public Vector3 From; public float Birth;
    /// <summary>Speed of its middle line at the slow end; the fast end adds <see cref="Reach"/>, each side adds or takes <see cref="Side"/>.</summary>
    public Vector3 Speed; public float Life;
    public Vector3 Reach; public float Drag;
    public Vector3 Side; public float Width;
    public Vector3 Carry; public float Chance;
    public float Human, Tear, Spare0, Spare1;
}

/// <summary>A puff of fine mist (48 bytes).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Puff { public Vector3 From; public float Birth; public Vector3 Speed; public float Life; public float Radius, Dense, Chance, Human; }

/// <summary>Records in the order they were made. The live ones lie between the oldest not yet over and the newest.</summary>
public sealed unsafe class Ring<T>(GoreGpu g, int binding, int size) : IDisposable where T : unmanaged
{
    private readonly LiveBuffer<T> _b = Make(g, binding, size); private readonly float[] _end = new float[size]; private long _first, _next;
    private static LiveBuffer<T> Make(GoreGpu g, int binding, int size) { var b = new LiveBuffer<T>(g.Gpu, size); g.Buffer(binding, b); return b; }
    public int Live => (int)(_next - _first);
    public int Room => size - Live;
    public bool Add(in T item, float end)
    {
        if (Room == 0) return false;
        var i = (int)(_next % size); _b.Data[i] = item; _b.Flush(i, 1); _end[i] = end; _next++; return true;
    }
    public void Forget(double time) { while (_first < _next && _end[_first % size] < time) _first++; }
    /// <summary>v0.3.1 (v031-medbug): everything gone at once (the gore level set to none).</summary>
    public void Clear() => _first = _next;
    public void Draw(CommandBuffer c, int vertices)
    {
        if (Live == 0) return;
        var a = (int)(_first % size); var n = Math.Min(Live, size - a); c.Draw(vertices, n, 0, a); if (Live > n) c.Draw(vertices, Live - n, 0, 0);
    }
    public void Dispose() => _b.Dispose();
}

/// <summary>
/// Fluid in the air. Drops, strings and sheets are solid: they write depth, velocity and shadow like any other moving thing, so they
/// sort against bodies and each other and catch the sun. Only the mist blends.
/// </summary>
public sealed unsafe class GoreFluid : IMovingPass, IOpaquePass, IDisposable
{
    public const int MaxDrops = 32768, MaxStrings = 6144, MaxSheets = 1536, MaxPuffs = 1024; public const float Gravity = Dirtside.Sim.Planet.Gravity;
    private const int SheetW = 9, SheetL = 10, StringL = 22;
    private readonly GoreGpu _g; private readonly VkPipeline _dropColour, _dropVelocity, _dropShadow, _webColour, _webVelocity, _webShadow, _mist; private Vector3 _sun; private long _version; private bool _had;
    public readonly Ring<Drop> Drops; public readonly Ring<Web> Strings, Sheets; public readonly Ring<Puff> Puffs;

    public GoreFluid(GoreGpu g)
    {
        _g = g; Drops = new(g, 3, MaxDrops); Strings = new(g, 4, MaxStrings); Sheets = new(g, 5, MaxSheets); Puffs = new(g, 11, MaxPuffs);
        (VkPipeline, VkPipeline, VkPipeline) Three(string name) => (
            g.Pipeline($"{name}.vert", $"{name}.frag", SceneTargets.ColorFormat, SceneTargets.DepthFormat, GraphicsOptions.TestOnly),
            g.Pipeline($"{name}.vert", $"{name}_velocity.frag", SceneTargets.VelocityFormat, SceneTargets.DepthFormat, GraphicsOptions.Default),
            g.Pipeline($"{name}.vert", $"{name}_shadow.frag", VkFormat.Undefined, VkFormat.D32SFloat, ShadowPass.CasterOptions));
        (_dropColour, _dropVelocity, _dropShadow) = Three("gore_drop"); (_webColour, _webVelocity, _webShadow) = Three("gore_web");
        _mist = g.Pipeline("gore_mist.vert", "gore_mist.frag", SceneTargets.ColorFormat, SceneTargets.DepthFormat, GraphicsOptions.Particles);
    }

    // ------------------------------------------------------------------ paths (gore_common.glsl has the same)

    public static Vector3 At(Vector3 from, Vector3 speed, float drag, float t)
    {
        var e = (1f - MathF.Exp(-drag * t)) / drag; return new Vector3(from.X + speed.X * e, from.Y + (speed.Y + Gravity / drag) * e - Gravity / drag * t, from.Z + speed.Z * e);
    }
    public static Vector3 SpeedAt(Vector3 speed, float drag, float t) { var e = MathF.Exp(-drag * t); return new Vector3(speed.X * e, (speed.Y + Gravity / drag) * e - Gravity / drag, speed.Z * e); }

    /// <summary>When a path from here meets the ground (at most <paramref name="longest"/> seconds).</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    public static float Landing(GoreHeights h, Vector3 from, Vector3 speed, float drag, float longest = 3f)
    {
        float a = 0, step = 0.05f;
        for (var t = step; t < longest; t += step)
        {
            var p = At(from, speed, drag, t);
            if (p.Y <= h.At(p.X, p.Z))
            {
                float b = t; for (var i = 0; i < 4; i++) { var m = (a + b) * 0.5f; p = At(from, speed, drag, m); if (p.Y <= h.At(p.X, p.Z)) b = m; else a = m; }
                return b;
            }
            a = t; step = MathF.Min(0.14f, step * 1.15f);
        }
        return longest;
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>0 room for everything .. 1 full: new events then give less.</summary>
    public float Crowded => MathF.Max(Drops.Live / (float)MaxDrops, MathF.Max(Strings.Live / (float)MaxStrings, Sheets.Live / (float)MaxSheets));
    public bool HasContent => Drops.Live + Strings.Live + Sheets.Live > 0; // v0.3.1 (v031-medbug): at gore level none only the Medbug's salve is made (GorePart.SalveOnly), so whatever is here is drawn
    public long ShadowVersion => _version;

    public void Frame(Vector3 sun)
    {
        _sun = Vector3.Normalize(sun);
        if (HasContent || _had) _version++; _had = HasContent;
    }

    /// <summary>Frees what was over before this moment (frames are drawn up to a tick behind).</summary>
    public void Forget(double time) { Drops.Forget(time); Strings.Forget(time); Sheets.Forget(time); Puffs.Forget(time); }
    /// <summary>v0.3.1 (v031-medbug): all the fluid gone (the gore level set to none: the salve alone is made after).</summary>
    public void Clear() { Drops.Clear(); Strings.Clear(); Sheets.Clear(); Puffs.Clear(); }

    public void Prepare(in FrameInfo frame) { }

    private void Solid(CommandBuffer c, in GorePush push, VkPipeline drop, VkPipeline web)
    {
        _g.Bind(c);
        if (Sheets.Live > 0) { c.BindPipeline(VkPipelineBindPoint.Graphics, web); _g.Push(c, push with { Info = new Vector4(push.Info.X, SheetW, SheetL, push.Info.W) }); Sheets.Draw(c, SheetW * SheetL * 6); }
        if (Strings.Live > 0) { c.BindPipeline(VkPipelineBindPoint.Graphics, web); _g.Push(c, push with { Info = new Vector4(push.Info.X, 1, StringL, push.Info.W) }); Strings.Draw(c, StringL * 6); }
        if (Drops.Live > 0 && push.Info.W < 0.03f) { c.BindPipeline(VkPipelineBindPoint.Graphics, drop); _g.Push(c, push); Drops.Draw(c, 6); }
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        if (kind != DepthPassKind.Shadow || !HasContent) return;
        var texel = 2f / MathF.Max(new Vector3(viewProj.M11, viewProj.M21, viewProj.M31).Length(), 1e-6f) / 2048f; if (texel > 0.12f) return;
        Solid(commands, new GorePush { ViewProj = viewProj, Eye = new Vector4(_sun, 0), Info = new Vector4(1, 0, 0, texel) }, _dropShadow, _webShadow);
    }

    public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame) { if (HasContent) Solid(commands, new GorePush { ViewProj = frame.ViewProj, Eye = new Vector4(frame.CameraPosition, 1) }, _dropVelocity, _webVelocity); }

    public void Draw(CommandBuffer commands, in FrameInfo frame) => Solid(commands, new GorePush { ViewProj = frame.ViewProj, Eye = new Vector4(frame.CameraPosition, 1) }, _dropColour, _webColour);

    public void DrawMist(CommandBuffer c, in FrameInfo frame)
    {
        if (Puffs.Live == 0) return;
        c.BindPipeline(VkPipelineBindPoint.Graphics, _mist); _g.Bind(c); _g.Push(c, new GorePush { ViewProj = frame.ViewProj, Eye = new Vector4(frame.CameraPosition, 1) }); Puffs.Draw(c, 6);
    }

    public void Dispose() { Drops.Dispose(); Strings.Dispose(); Sheets.Dispose(); Puffs.Dispose(); }
}
