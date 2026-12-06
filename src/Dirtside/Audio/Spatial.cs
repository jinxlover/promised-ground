using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Audio;

/// <summary>Where the ears are: a point, the direction that is "right", and how far the camera is zoomed out (0 =
/// fully in, 1 = fully out) for the zoom-dependent mix.</summary>
public readonly record struct Listener(Vector3 Position, Vector3 Right, float Zoom)
{
    /// <summary>Share of the way from the ground under the view centre to the camera the ears sit: an RTS camera is far
    /// above the action, so ears at the camera would hear everything as distant.</summary>
    public const float TowardCamera = 0.25f;

    public static Listener From(OrbitCamera camera, float aspect)
    {
        var focus = camera.Focus + new Vector3(0f, 1.7f, 0f);
        var position = Vector3.Lerp(focus, camera.Position(aspect), TowardCamera);
        var zoom = Math.Clamp((camera.ViewWidthMetres - OrbitCamera.MinViewWidth) / (OrbitCamera.MaxViewWidth - OrbitCamera.MinViewWidth), 0f, 1f);
        return new Listener(position, Vector3.Normalize(camera.Right), zoom);
    }
}

/// <summary>
/// The sound of a point source at a distance, as pure functions (tested): speed-of-sound delay, inverse-distance
/// falloff, air and ground low-pass, near/far crossfade, stereo pan, and the level a sound will have when it plays.
/// </summary>
public static class Spatial
{
    public static float SpeedOfSound => AudioData.Current.SpeedOfSound;
    /// <summary>The far version starts to replace the near one here and has fully replaced it there (metres).</summary>
    public const float NearEnd = 35f, FarFull = 140f;

    public static float Delay(float metres) => MathF.Max(metres, 0f) / SpeedOfSound;

    /// <summary>Inverse-distance falloff (-6 dB per doubling) beyond the sound's reference distance; 1 inside it.</summary>
    public static float Falloff(float metres, float refMetres) => metres <= refMetres ? 1f : refMetres / metres;

    /// <summary>Low-pass cutoff for distance: air absorption and the ground soaking up the highs (Hz; 20 kHz close).</summary>
    public static float CutoffHz(float metres) => Math.Clamp(20000f * MathF.Exp(-MathF.Max(metres - 15f, 0f) / 260f), 700f, 20000f);

    /// <summary>Weight of the far version (0 = only near, 1 = only far).</summary>
    public static float FarWeight(float metres)
    {
        var t = Math.Clamp((metres - NearEnd) / (FarFull - NearEnd), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Pan -1 (left) .. 1 (right) of a source seen from the listener (straight ahead or on top: 0).</summary>
    public static float Pan(Listener l, Vector3 source)
    {
        var d = source - l.Position;
        d.Y = 0f;
        return d.LengthSquared() < 1e-6f ? 0f : 0.85f * Vector3.Dot(Vector3.Normalize(d), l.Right);
    }

    /// <summary>Constant-power gains for a pan.</summary>
    public static (float L, float R) PanGains(float pan)
    {
        var a = (Math.Clamp(pan, -1f, 1f) + 1f) * MathF.PI / 4f;
        return (MathF.Cos(a), MathF.Sin(a));
    }

    /// <summary>The category's level at this zoom (dB): its table level plus its zoom curve.</summary>
    public static float CategoryDb(SoundCategory c, float zoom) =>
        SoundTable.CategoryDb(c) + SoundTable.WideZoomDb(c) * Math.Clamp(zoom, 0f, 1f);

    /// <summary>Linear gain of a sound at a distance (before the master and the volume setting).</summary>
    public static float Gain(SoundDef def, float extraDb, float metres, float zoom, bool positional = true) =>
        Db.ToGain(def.LevelDb + extraDb + CategoryDb(def.Category, zoom)) * (positional && SoundTable.Positional(def.Category) ? Falloff(metres, def.RefMetres) : 1f);
}
