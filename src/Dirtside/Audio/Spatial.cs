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

    public static float Delay(float metres) => MathF.Max(metres, 0f) / SpeedOfSound;

    /// <summary>v0.3.10: where something moving was when it made the sound heard now: it is at <paramref name="at"/> now and that sound needed
    /// <paramref name="lag"/> seconds to the ears.</summary>
    public static Vector3 Heard(Vector3 at, Vector3 velocity, Vector3 ears, out float lag)
    {
        var c = SpeedOfSound;
        var most = 0.9f * c;
        if (velocity.LengthSquared() > most * most)
            velocity = Vector3.Normalize(velocity) * most;
        var r = at - ears;
        var rv = Vector3.Dot(r, velocity);
        var a = c * c - velocity.LengthSquared();
        lag = (-rv + MathF.Sqrt(rv * rv + a * r.LengthSquared())) / a;
        return at - velocity * lag;
    }

    /// <summary>v0.3.10: the pitch of something that passes (1 = as recorded): higher coming, lower going, by its speed away from the ears and within
    /// ears.pitchLeast and pitchMost. The camera's own movement never changes a pitch.</summary>
    public static float PassingPitch(Vector3 from, Vector3 velocity, Vector3 ears)
    {
        var e = AudioData.Current.Ears;
        var d = from - ears;
        var away = Vector3.Dot(d, velocity) / MathF.Max(d.Length(), e.PanNear);
        return Math.Clamp(SpeedOfSound / MathF.Max(1f, SpeedOfSound + away), e.PitchLeast, e.PitchMost);
    }

    /// <summary>Inverse-distance falloff (-6 dB per doubling) beyond the sound's reference distance; 1 inside it.</summary>
    public static float Falloff(float metres, float refMetres) => metres <= refMetres ? 1f : refMetres / metres;

    /// <summary>Low-pass cutoff for distance: air absorption and the ground soaking up the highs (Hz; 20 kHz close).</summary>
    public static float CutoffHz(float metres) => Math.Clamp(20000f * MathF.Exp(-MathF.Max(metres - 15f, 0f) / 260f), 700f, 20000f);

    /// <summary>Weight of the far version (0 = only near, 1 = only far). v0.3.10: each sound has its own distances (<see cref="SoundDef.NearEnd"/>,
    /// <see cref="SoundDef.FarFull"/>): one pair for all swapped a big shell for its far roll while it still burst in front of you.</summary>
    public static float FarWeight(SoundDef def, float metres)
    {
        var t = Math.Clamp((metres - def.NearEnd) / (def.FarFull - def.NearEnd), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Pan -1 (left) .. 1 (right) of a source seen from the listener: straight ahead, overhead or below is the middle. v0.3.10: the direction is taken
    /// through the air. It was the ground direction only, so a craft passing overhead jumped from one ear to the other. Within ears.panNear metres
    /// it goes evenly through the middle, so not even a sound through the ears themselves jumps.</summary>
    public static float Pan(Listener l, Vector3 source)
    {
        var e = AudioData.Current.Ears;
        var d = source - l.Position;
        return e.PanWide * Vector3.Dot(d, l.Right) / MathF.Max(d.Length(), e.PanNear);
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
