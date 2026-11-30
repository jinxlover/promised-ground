namespace WinterLine.Scene;

/// <summary>
/// Scene time for the live window: the timeline's loop. It runs with real time (P pauses it) and wraps from the loop
/// end to the loop start; soldiers, vehicles, falls and effects all read this one time, so the whole scene restarts
/// together (no soldier left lying from the last pass). A wrap and <see cref="Replay"/> (Space) are cuts: the caller
/// restarts TAA (<see cref="Advance"/> returns true on a wrap).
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
    /// <summary>The soldiers' and vehicles' time: the same as <see cref="Time"/> (the timeline owns the whole scene).</summary>
    public float SoldierTime => Time;
    public bool Paused { get; set; }

    public SceneClock(float loopStart, float loopEnd, float replayAt)
    {
        if (!float.IsFinite(loopStart) || !float.IsFinite(loopEnd) || !float.IsFinite(replayAt) || loopEnd <= loopStart)
            throw new ArgumentException($"A scene loop needs finite times with end after start (got {loopStart} .. {loopEnd}).");
        if (replayAt < loopStart || replayAt >= loopEnd)
            throw new ArgumentException($"The replay time {replayAt} must lie inside the loop {loopStart} .. {loopEnd}.");
        (LoopStart, LoopEnd, ReplayAt) = (loopStart, loopEnd, replayAt);
        Time = replayAt;
    }

    /// <summary>The clock of a timeline: its loop, starting at its replay time.</summary>
    public static SceneClock For(Timeline timeline) => new(timeline.LoopStart, timeline.LoopEnd, timeline.ReplayAt);

    /// <summary>Moves time on by <paramref name="realSeconds"/> (capped at <see cref="MaxStep"/>) unless paused; true when
    /// it wrapped to the loop start (a cut).</summary>
    public bool Advance(float realSeconds)
    {
        if (Paused || !float.IsFinite(realSeconds) || realSeconds <= 0f)
            return false;
        Time += MathF.Min(realSeconds, MaxStep);
        Unwrapped += MathF.Min(realSeconds, MaxStep);
        var length = LoopEnd - LoopStart;
        var wrapped = false;
        while (Time >= LoopEnd)
        {
            Time -= length;
            wrapped = true;
        }
        return wrapped;
    }

    /// <summary>Jumps back to the replay time (the scene's start) and plays (a paused clock starts again).</summary>
    public void Replay()
    {
        Time = ReplayAt;
        Paused = false;
    }
}
