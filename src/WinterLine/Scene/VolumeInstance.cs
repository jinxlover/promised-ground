using System.Numerics;

namespace WinterLine.Scene;

/// <summary>
/// One placed copy of a baked volume sequence (assets/volumes/&lt;Asset&gt;.wlvol).
/// <paramref name="Position"/> is where the box's pivot (bottom-face centre) sits; <paramref name="YawRad"/> turns the
/// box about Y (System.Numerics convention: +90 deg sends the box's +X to world -Z); <paramref name="Scale"/> scales it
/// uniformly; <paramref name="MirrorX"/> flips the box's X axis. <paramref name="StartTime"/> is the scene time of
/// frame 0; <paramref name="Speed"/> is sequence seconds per scene second.
/// </summary>
public sealed record VolumeInstance(string Asset, Vector3 Position, float YawRad, float Scale, float StartTime, float Speed,
    bool MirrorX)
{
    /// <summary>Share of the sequence's life over which it fades out (the baked last frame still holds smoke).</summary>
    public const float FadeShare = 0.2f;

    /// <summary>Restart at frame 0 after each life instead of disappearing.</summary>
    public bool Loop { get; init; }

    /// <summary>Varies the detail noise and the light flicker between copies so they do not read as clones.</summary>
    public int Seed { get; init; }

    /// <summary>A loop made periodic in the asset (fires, smoke columns): no fade at the wrap, frame N-1 blends into
    /// frame 0. It fades in over <see cref="FadeIn"/> scene seconds and out over the second before <see cref="EndTime"/>.</summary>
    public bool Seamless { get; init; }
    public float FadeIn { get; init; }
    /// <summary>Scene time after which it is gone (infinity: never, within the loop).</summary>
    public float EndTime { get; init; } = float.PositiveInfinity;
    /// <summary>Seconds of fade before <see cref="EndTime"/>.</summary>
    public const float EndFade = 1.5f;

    /// <summary>Look from the munition table: albedo multiplier (surface colour), glow multiplier (muffled or bright
    /// flash), point light gain and radius (0 = 34 m times the scale).</summary>
    public Vector3 Tint { get; init; } = Vector3.One;
    public float Glow { get; init; } = 1f;
    public float LightGain { get; init; } = 1f;
    public float LightRadius { get; init; }
    /// <summary>Shading kind: null = by asset (burns: blast, else white smoke); 0 = blast/dark smoke, 1 = white smoke.</summary>
    public float? Kind { get; init; }
    /// <summary>Shading kind of fires and cook-offs: blast shading without the dirt-spray treatment of thin lumps.</summary>
    public const float FireKind = 0.25f;
    /// <summary>Age the shader shapes it as (erosion, colour); null = its real age. Loops hold one look age.</summary>
    public float? LookAge { get; init; }

    /// <summary>
    /// Which baked frames to show at scene <paramref name="time"/>: frames <paramref name="frameA"/> and
    /// <paramref name="frameB"/> mixed by <paramref name="blend"/> (0 = all A), times an overall
    /// <paramref name="fade"/> that falls from 1 to 0 over the last <see cref="FadeShare"/> of the life, so a looping
    /// instance is invisible when it restarts. False (and fade 0) before the start, or after the life of a one-shot.
    /// </summary>
    public bool TryFrame(float time, int frameCount, float fps, out int frameA, out int frameB, out float blend, out float fade)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frameCount, 1);
        if (!(fps > 0f) || !float.IsFinite(fps))
            throw new ArgumentOutOfRangeException(nameof(fps), fps, "fps must be a positive number.");
        if (!(Scale > 0f) || !float.IsFinite(Scale))
            throw new ArgumentOutOfRangeException(nameof(Scale), Scale, "A volume's scale must be positive.");
        if (!(Speed > 0f) || !float.IsFinite(Speed))
            throw new ArgumentOutOfRangeException(nameof(Speed), Speed, "A volume's speed must be positive.");

        frameA = frameB = 0;
        blend = fade = 0f;
        var life = frameCount / fps;
        var age = (time - StartTime) * Speed;
        if (!float.IsFinite(age) || age < 0f || time >= EndTime)
            return false;
        if (Seamless)
        {
            var g = age % life * fps;
            frameA = Math.Min((int)MathF.Floor(g), frameCount - 1);
            frameB = (frameA + 1) % frameCount;
            blend = Math.Clamp(g - frameA, 0f, 1f);
            var grow = FadeIn > 0f ? Math.Clamp((time - StartTime) / FadeIn, 0f, 1f) : 1f;
            var end = float.IsFinite(EndTime) ? Math.Clamp((EndTime - time) / EndFade, 0f, 1f) : 1f;
            fade = grow * end;
            return true;
        }
        if (age >= life)
        {
            if (!Loop)
                return false;
            age %= life;
        }

        var f = age * fps;
        frameA = Math.Min((int)MathF.Floor(f), frameCount - 1);
        frameB = Math.Min(frameA + 1, frameCount - 1);
        blend = frameB == frameA ? 0f : Math.Clamp(f - frameA, 0f, 1f);
        var share = age / life;
        fade = share <= 1f - FadeShare ? 1f : Math.Clamp((1f - share) / FadeShare, 0f, 1f);
        return true;
    }

    /// <summary>Seconds of sequence played at scene <paramref name="time"/> (wrapped for a loop); negative before the start.</summary>
    public float Age(float time, float life)
    {
        var age = (time - StartTime) * Speed;
        return (Loop || Seamless) && age >= life ? age % life : age;
    }

    /// <summary>
    /// World point (row-vector convention: <c>Vector3.Transform(p, m)</c>) to unit box coordinates: [0,1] on each
    /// axis across the box, Y = 0 at the bottom face, pivot at (0.5, 0, 0.5). <paramref name="boxMetres"/> is the
    /// unscaled box size (dims * voxel).
    /// </summary>
    public Matrix4x4 WorldToUnit(Vector3 boxMetres)
    {
        var size = boxMetres * Scale;
        var local = Matrix4x4.CreateTranslation(-Position) * Matrix4x4.CreateRotationY(-YawRad);
        var toUnit = Matrix4x4.CreateScale((MirrorX ? -1f : 1f) / size.X, 1f / size.Y, 1f / size.Z)
                     * Matrix4x4.CreateTranslation(0.5f, 0f, 0.5f);
        return local * toUnit;
    }

    /// <summary>Axis-aligned world bounds of the turned and scaled box.</summary>
    public (Vector3 Min, Vector3 Max) WorldBounds(Vector3 boxMetres)
    {
        Matrix4x4.Invert(WorldToUnit(boxMetres), out var toWorld);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (var i = 0; i < 8; i++)
        {
            var c = Vector3.Transform(new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1), toWorld);
            min = Vector3.Min(min, c);
            max = Vector3.Max(max, c);
        }
        return (min, max);
    }
}
