namespace WinterLine.Scene;

/// <summary>
/// Scene time for the live window. It starts just before the hero blast goes off, runs with real time (P pauses it),
/// and when every explosion has burnt out it wraps to before the first one starts, so the loop has no visible snap:
/// the field is empty at both ends. <see cref="Replay"/> (Space) jumps back to just before the hero blast; that is a
/// cut, so the caller restarts TAA.
/// </summary>
public sealed class SceneClock
{
    /// <summary>A frame longer than this (a stall, a resize, a minimised window) only moves the scene this far.</summary>
    public const float MaxStep = 0.1f;

    public float LoopStart { get; }
    public float LoopEnd { get; }
    public float ReplayAt { get; }
    public float Time { get; private set; }
    /// <summary>Scene seconds played since the start, never wrapped or replayed (for falling snow).</summary>
    public float Unwrapped { get; private set; }
    /// <summary>The soldiers' scene time: equal to <see cref="Time"/> until the loop first wraps, then it runs on (the
    /// squad finishes its script and holds, instead of jumping back with the explosions); <see cref="Replay"/> resets
    /// it with <see cref="Time"/> (a cut).</summary>
    public float SoldierTime { get; private set; }
    public bool Paused { get; set; }

    public SceneClock(float loopStart, float loopEnd, float replayAt)
    {
        if (!float.IsFinite(loopStart) || !float.IsFinite(loopEnd) || !float.IsFinite(replayAt) || loopEnd <= loopStart)
            throw new ArgumentException($"A scene loop needs finite times with end after start (got {loopStart} .. {loopEnd}).");
        if (replayAt < loopStart || replayAt >= loopEnd)
            throw new ArgumentException($"The replay time {replayAt} must lie inside the loop {loopStart} .. {loopEnd}.");
        (LoopStart, LoopEnd, ReplayAt) = (loopStart, loopEnd, replayAt);
        Time = replayAt;
        SoldierTime = replayAt;
    }

    /// <summary>
    /// The loop for a set of explosions: from just before the first starts to one quiet second after the last has
    /// faded out; replay lands <paramref name="leadIn"/> seconds before <paramref name="heroStart"/>.
    /// </summary>
    public static SceneClock For(IEnumerable<VolumeInstance> instances, Func<VolumeInstance, float> lifeSeconds, float heroStart,
        float leadIn = 0.3f)
    {
        var list = instances.ToList();
        if (list.Count == 0)
            return new SceneClock(heroStart - leadIn, heroStart - leadIn + 10f, heroStart - leadIn);
        var start = list.Min(v => v.StartTime) - 0.2f;
        var end = list.Max(v => v.StartTime + lifeSeconds(v) / v.Speed) + 1f;
        var replay = Math.Clamp(heroStart - leadIn, start, end - 0.01f);
        return new SceneClock(start, end, replay);
    }

    /// <summary>Moves time on by <paramref name="realSeconds"/> (capped at <see cref="MaxStep"/>) unless paused.</summary>
    public void Advance(float realSeconds)
    {
        if (Paused || !float.IsFinite(realSeconds) || realSeconds <= 0f)
            return;
        Time += MathF.Min(realSeconds, MaxStep);
        Unwrapped += MathF.Min(realSeconds, MaxStep);
        SoldierTime += MathF.Min(realSeconds, MaxStep);
        var length = LoopEnd - LoopStart;
        while (Time >= LoopEnd)
            Time -= length;
    }

    /// <summary>Jumps back to just before the hero blast and plays (a paused clock starts again).</summary>
    public void Replay()
    {
        Time = ReplayAt;
        SoldierTime = ReplayAt;
        Paused = false;
    }
}
