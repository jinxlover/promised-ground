using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using WinterLine.Assets;

namespace WinterLine.Scene;

/// <summary>What happens at one moment of the scripted scene.</summary>
public enum EventKind { ShellImpact, SnowBurst, GunMuzzle, TankFire, RocketLaunch, VehicleKill, SmokeGrenade }

/// <summary>An exact authored placement (the stage 1 blasts, the approved hero): asset, turn, size and speed as
/// approved, instead of the look derived from the munition.</summary>
public sealed record AuthoredPlacement(string Asset, float Yaw, float Scale, float Speed, bool Mirror, bool Crater = true);

/// <summary>
/// One event. <paramref name="Position"/> is on the ground (x, z); its Y is the height ABOVE the ground there.
/// <paramref name="Direction"/> is the line of flight (impacts), the barrel (muzzles) or the rocket's flight
/// (launches); zero = none. <paramref name="Scale"/> multiplies the derived size (1 = as the munition table says).
/// Later tasks read the rest: craters and scorch (task 7: <see cref="Munition"/>, <see cref="Fuze"/>,
/// <see cref="Surface"/>, position, time), trails and tracers (task 8: launches and muzzles with their direction),
/// sound (8a: all of them), the truck (8b: <see cref="Attach"/>).
/// </summary>
public sealed record TimelineEvent(float Time, EventKind Kind, Vector3 Position, Vector3 Direction, float Scale, int Seed)
{
    /// <summary>Munition id in <see cref="Munitions"/> (impacts, kills, smoke).</summary>
    public string? Munition { get; init; }
    public Fuze Fuze { get; init; } = Fuze.PointDetonating;
    public Surface Surface { get; init; } = Surface.SnowOverSoil;
    /// <summary>A named case (e.g. "hero"): reports and checks refer to it.</summary>
    public string? Name { get; init; }
    /// <summary>Seconds it lasts; null = from the munition's look (<see cref="Impacts.LifeOf"/>).</summary>
    public float? Life { get; init; }
    /// <summary>An exact authored placement that overrides the derived look.</summary>
    public AuthoredPlacement? Authored { get; init; }
    /// <summary>Forces a volume system for this event (comparisons); null = the munition table's split.</summary>
    public BlastSystem? System { get; init; }
    /// <summary>A vehicle this event happens at ("carrier", "tank", "tank.muzzle"): <see cref="Timeline.Bind"/> fills in
    /// the position (and direction) from where the vehicle is at <see cref="Time"/>.</summary>
    public string? Attach { get; init; }
    /// <summary>Gun shots (<see cref="EventKind.GunMuzzle"/>): the weapon id in <see cref="Weapons"/>, and whether this
    /// round is a tracer in that weapon's loading (<see cref="Gunfire"/>).</summary>
    public string? Weapon { get; init; }
    public bool Tracer { get; init; }

    /// <summary>Angle of fall below the horizontal (degrees), from the direction; the munition's usual one without.</summary>
    public float AngleDeg => Direction.LengthSquared() > 1e-8f
        ? MathF.Asin(Math.Clamp(-Vector3.Normalize(Direction).Y, -1f, 1f)) * 180f / MathF.PI
        : (Munition is { } id ? Scene.Munitions.Get(id).FallAngleDeg : 90f);

    /// <summary>Compass of the flight (radians, atan2(z, x)); 0 without a direction.</summary>
    public float Azimuth => new Vector2(Direction.X, Direction.Z).LengthSquared() > 1e-8f ? MathF.Atan2(Direction.Z, Direction.X) : 0f;

    public BlastLook Look(BlastSystem? force = null)
    {
        var m = Scene.Munitions.Get(Munition ?? throw new InvalidOperationException($"Event at {Time} s ({Kind}) has no munition."));
        return BlastLook.For(m, Fuze, Surface, AngleDeg, force ?? System, Azimuth);
    }
}

/// <summary>An event playing at a time: its index in the timeline and its age (seconds since it began).</summary>
public readonly record struct ActiveEvent(int Index, TimelineEvent Event, float Age);

/// <summary>
/// The scene's script: every event in one loop from <see cref="LoopStart"/> to <see cref="LoopEnd"/>. It owns time for
/// the whole scene (soldiers, vehicles, falls and effects all read the same wrapped time), so the loop and a replay
/// reset everything together. Pure: <see cref="ActiveAt"/> depends only on the time asked.
/// </summary>
public sealed class Timeline
{
    public float LoopStart { get; }
    public float LoopEnd { get; }
    public float ReplayAt { get; }
    public float Length => LoopEnd - LoopStart;
    /// <summary>Events ordered by time (ties keep their given order).</summary>
    public IReadOnlyList<TimelineEvent> Events { get; }
    private readonly float[] _ends;

    public Timeline(IEnumerable<TimelineEvent> events, float loopStart, float loopEnd, float? replayAt = null)
    {
        if (!float.IsFinite(loopStart) || !float.IsFinite(loopEnd) || loopEnd <= loopStart)
            throw new ArgumentException($"A timeline loop needs finite times with end after start (got {loopStart} .. {loopEnd}).");
        LoopStart = loopStart;
        LoopEnd = loopEnd;
        ReplayAt = replayAt ?? loopStart;
        if (ReplayAt < loopStart || ReplayAt >= loopEnd)
            throw new ArgumentException($"The replay time {ReplayAt} must lie inside the loop {loopStart} .. {loopEnd}.");
        Events = events.Select((e, i) => (e, i)).OrderBy(p => p.e.Time).ThenBy(p => p.i).Select(p => p.e).ToList();
        foreach (var e in Events)
            if (!float.IsFinite(e.Time) || e.Time >= loopEnd)
                throw new ArgumentException($"Event {e.Kind} at {e.Time} s lies outside the loop {loopStart} .. {loopEnd}.");
        _ends = Events.Select(e => MathF.Min(e.Time + Impacts.LifeOf(e), loopEnd)).ToArray();
    }

    /// <summary>The time inside the loop that <paramref name="time"/> stands for.</summary>
    public float Wrap(float time)
    {
        var t = (time - LoopStart) % Length;
        if (t < 0f) t += Length;
        return LoopStart + t;
    }

    /// <summary>Scene time at which event <paramref name="index"/> is over (never past the loop end: nothing carries over).</summary>
    public float EndOf(int index) => _ends[index];

    /// <summary>Every event playing at <paramref name="time"/> (wrapped into the loop), in timeline order.</summary>
    public IEnumerable<ActiveEvent> ActiveAt(float time)
    {
        var t = Wrap(time);
        for (var i = 0; i < Events.Count; i++)
        {
            var e = Events[i];
            if (e.Time > t)
                yield break;
            if (t < _ends[i])
                yield return new ActiveEvent(i, e, t - e.Time);
        }
    }

    /// <summary>Fills in events attached to vehicles (position on the ground below, height above it, direction) from
    /// where each vehicle is at the event's time.</summary>
    public Timeline Bind(Func<string, float, (Vector3 Position, Vector3 Direction)?> where, Func<float, float, float> ground)
    {
        var bound = Events.Select(e =>
        {
            if (e.Attach is null || where(e.Attach, e.Time) is not { } at)
                return e;
            var lift = at.Position.Y - ground(at.Position.X, at.Position.Z) + e.Position.Y;
            return e with
            {
                Position = new Vector3(at.Position.X, lift, at.Position.Z),
                Direction = at.Direction.LengthSquared() > 0f ? at.Direction : e.Direction,
            };
        });
        return new Timeline(bound, LoopStart, LoopEnd, ReplayAt);
    }

    /// <summary>Same loop, other events (named showcase scenes).</summary>
    public Timeline With(IEnumerable<TimelineEvent> events) => new(events, LoopStart, LoopEnd, ReplayAt);

    // ------------------------------------------------------------------------------------------------ files

    private sealed record FileForm(float LoopStart, float LoopEnd, float? ReplayAt, List<TimelineEvent> Events);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true, IncludeFields = true,
        Converters = { new JsonStringEnumConverter(), new Vector3Json() },
    };

    /// <summary>Reads a timeline file (JSON). A missing or broken file is an <see cref="AssetException"/> naming it.</summary>
    public static Timeline Load(string path)
    {
        try
        {
            var form = JsonSerializer.Deserialize<FileForm>(File.ReadAllText(path), Json)
                ?? throw new AssetException(path, "the timeline file is empty");
            return new Timeline(form.Events, form.LoopStart, form.LoopEnd, form.ReplayAt);
        }
        catch (Exception e) when (e is IOException or JsonException or ArgumentException or UnauthorizedAccessException)
        {
            throw new AssetException(path, $"the timeline could not be read: {e.Message}");
        }
    }

    public void Save(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(new FileForm(LoopStart, LoopEnd, ReplayAt, Events.ToList()), Json));

    private sealed class Vector3Json : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var a = JsonSerializer.Deserialize<float[]>(ref reader) ?? [];
            return a.Length == 3 ? new Vector3(a[0], a[1], a[2]) : throw new JsonException("a vector is [x, y, z]");
        }

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, new[] { value.X, value.Y, value.Z });
    }

    // ------------------------------------------------------------------------------------------------ the scene

    /// <summary>Loop of the look-test scene: from just before the squad's script to a few seconds after it ends.</summary>
    public const float SceneStart = -3.2f, SceneEnd = 26f;

    /// <summary>The look-test scene's script (vehicle-attached events still need <see cref="Bind"/>).</summary>
    public static Timeline Default() => new(LookTestEvents.All(), SceneStart, SceneEnd);
}
