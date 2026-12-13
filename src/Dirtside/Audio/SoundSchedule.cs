using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Audio;

/// <summary>What a moving or changing sound does at a scene time: where it is, its level (linear) and its pitch.</summary>
public readonly record struct CueControl(Vector3 Position, float Gain, float Pitch);

/// <summary>
/// One sound in the scene's script: what (<see cref="Def"/>), when it leaves its source (scene time; the listener
/// hears it later by the speed of sound), where (world position), and a seed. Loops run until <see cref="Until"/>;
/// <see cref="Control"/> moves them or changes their level and pitch over time (live loops are moved by handle instead,
/// <see cref="Mixer.MoveLoop"/>). The live mixer copies a cue it is given into one of its own (<see cref="CopyFrom"/>),
/// so a caller may reuse one cue object for every sound it sends: nothing is allocated per sound.
/// </summary>
public sealed record Cue(SoundDef Def, float Time, Vector3 Position, int Seed, string Label)
{
    public SoundDef Def { get; set; } = Def;
    public float Time { get; set; } = Time;
    public Vector3 Position { get; set; } = Position;
    public int Seed { get; set; } = Seed;
    public string Label { get; set; } = Label;
    /// <summary>Extra level (dB) for this one (a bigger or smaller cook-off).</summary>
    public float GainDb { get; set; }
    public float Pitch { get; set; } = 1f;
    /// <summary>Loops: the scene time it fades out (<see cref="SoundDef.FadeOut"/>); one-shots ignore it.</summary>
    public float Until { get; set; } = float.PositiveInfinity;
    /// <summary>Loops: seconds it takes to come up from silence.</summary>
    public float FadeIn { get; set; } = 0.05f;
    public Func<float, CueControl>? Control { get; set; }
    /// <summary>False: heard the same everywhere (ambience), at <see cref="Pan"/>.</summary>
    public bool Positional { get; set; } = true;
    public float Pan { get; set; }
    /// <summary>Keeps playing through a loop wrap or a replay (the wind) instead of restarting.</summary>
    public bool Persistent { get; set; }
    /// <summary>A big blast near the ears: when it is heard the ducking bus pushes the small sounds and the music down.</summary>
    public bool Ducks { get; set; }

    /// <summary>v0.3.10: how fast it moves (m/s, scene time) and the scene time it was at <see cref="Position"/>: between two words from the game the mixer carries it on.
    /// Nothing of a live sound that stands still is worked out from these.</summary>
    public Vector3 Velocity { get; set; }
    public float At { get; set; }
    /// <summary>v0.3.10: a live loop that begins and ends as it happens (a rocket's burn): its beginning and its end take the time sound needs to the ears, as a
    /// one-shot does. An engine or a fire that only comes near enough to be kept starts at once.</summary>
    public bool Arrives { get; set; }
    /// <summary>v0.3.10: a one-shot that rides on something (<see cref="Mixer.Ride"/>): it is moved as it plays, and never joins another sound.</summary>
    public bool Rides { get; set; }

    /// <summary>Becomes a copy of <paramref name="c"/> (the mixer's pooled cues).</summary>
    public Cue CopyFrom(Cue c)
    {
        (Def, Time, Position, Seed, Label) = (c.Def, c.Time, c.Position, c.Seed, c.Label);
        (GainDb, Pitch, Until, FadeIn, Control, Positional, Pan, Persistent, Ducks) = (c.GainDb, c.Pitch, c.Until, c.FadeIn, c.Control, c.Positional, c.Pan, c.Persistent, c.Ducks);
        (Velocity, At, Arrives, Rides) = (c.Velocity, c.At, c.Arrives, c.Rides);
        return this;
    }

    /// <summary>Equality by reference: cues are things that happen, two alike are still two.</summary>
    public bool Equals(Cue? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
}

/// <summary>
/// The scene's timeline turned into sound cues, as a pure function of the same events that draw the picture, so
/// sound matches picture: every impact by munition, fuze and surface, every round fired, the tank's gun, rocket launches
/// and flights, the burning vehicle with its cook-off, smoke, the vehicles' engines and tracks, footsteps from the
/// footprints, and the wind.
/// </summary>
public static class SoundSchedule
{
    public const float FireGrowSeconds = 3.5f;

    public static IReadOnlyList<Cue> Build(Timeline timeline, Func<float, Func<float, float, float>> heightAt,
        IReadOnlyList<VehicleUnit>? vehicles = null, IEnumerable<GroundMark>? marks = null, bool gunStrikes = true)
    {
        var cues = new List<Cue>();
        Vector3 World(TimelineEvent e) => new(e.Position.X, heightAt(e.Time)(e.Position.X, e.Position.Z) + e.Position.Y, e.Position.Z);
        var trails = TrailEmitter.FromTimeline(timeline, heightAt);
        var shotsBy = new Dictionary<(string?, string), int>();
        var kills = new Dictionary<string, float>();

        foreach (var e in timeline.Events)
        {
            var at = World(e);
            switch (e.Kind)
            {
                case EventKind.ShellImpact when e.Munition is { } m:
                    if (SoundTable.BlastFor(m, e.Fuze, e.Surface) is { } blast)
                        cues.Add(new Cue(blast, e.Time, at, e.Seed, $"{m} {e.Fuze} {e.Surface}"));
                    if (DebrisFor(m, e.Fuze, e.Surface) is { } debris)
                        cues.Add(new Cue(debris.Def, e.Time + debris.After, at, e.Seed + 7, $"debris {m}") { GainDb = debris.Db });
                    break;
                case EventKind.SnowBurst:
                    cues.Add(new Cue(SoundTable.SnowBurst, e.Time, at, e.Seed, "snow burst"));
                    break;
                case EventKind.GunMuzzle when e.Weapon is { } w && SoundTable.Weapons.TryGetValue(w, out var gun):
                    cues.Add(new Cue(gun.Shot, e.Time, at, e.Seed, $"{w} shot"));
                    var key = (e.Name, w);
                    var n = shotsBy[key] = shotsBy.GetValueOrDefault(key) + 1;
                    if (gun.ClipPingEvery > 0 && n % gun.ClipPingEvery == 0)
                        cues.Add(new Cue(SoundTable.ClipPing, e.Time + 0.07f, at, e.Seed + 3, $"{w} clip"));
                    if (gunStrikes && Weapons.All.Any(x => x.Id == w))
                    {
                        var flight = Gunfire.Flight(e, heightAt(e.Time));
                        if (flight.Strikes && flight.StrikeAge < 3f)
                            cues.Add(new Cue(SoundTable.Strike, e.Time + flight.StrikeAge, flight.StrikePoint, e.Seed + 5, $"{w} strike"));
                    }
                    break;
                case EventKind.TankFire:
                    if (SoundTable.Launchers.GetValueOrDefault(e.Munition ?? "tank_125_he") is { } main)
                        cues.Add(new Cue(main, e.Time, at, e.Seed, "main gun"));
                    break;
                case EventKind.RocketLaunch:
                    if (SoundTable.Launchers.GetValueOrDefault(e.Munition ?? "rpg_pg7") is { } launch)
                        cues.Add(new Cue(launch, e.Time, at, e.Seed, "rocket launch"));
                    if (trails.FirstOrDefault(t => MathF.Abs(t.LaunchTime - e.Time) < 1e-4f && t.Seed == e.Seed) is { } trail)
                    {
                        var ignite = trail.Rocket.CoastSeconds;
                        cues.Add(new Cue(SoundTable.RocketFlight, e.Time + ignite, TrailEmitter.PositionAt(trail, ignite), e.Seed + 1, "rocket flight")
                        {
                            Until = e.Time + trail.FlightSeconds, FadeIn = 0.03f,
                            Control = t => new CueControl(TrailEmitter.PositionAt(trail, t - trail.LaunchTime),
                                TrailEmitter.Burning(trail, t) ? 1f : 0.55f, 1f),
                        });
                    }
                    break;
                case EventKind.VehicleKill:
                    if (e.Attach is { } name)
                        kills[name] = e.Time;
                    Burn(cues, e, at, timeline.LoopEnd);
                    break;
                case EventKind.SmokeGrenade:
                    cues.Add(new Cue(SoundTable.Munitions["smoke_grenade"], e.Time, at, e.Seed, "smoke pop"));
                    cues.Add(new Cue(SoundTable.SmokeHiss, e.Time + 0.3f, at, e.Seed, "smoke hiss")
                    { Until = e.Time + (e.Life ?? 10f), FadeIn = 0.4f });
                    break;
            }
        }

        foreach (var v in vehicles ?? [])
            if (SoundTable.VehicleFor(v.Name) is { } vs)
            {
                var until = kills.GetValueOrDefault(v.Name, float.PositiveInfinity);
                var script = v.Script;
                Func<float, Vector3> where = t =>
                {
                    var g = TankDrive.Ground(script, t).Position;
                    return new Vector3(g.X, heightAt(t)(g.X, g.Y) + 1.2f, g.Y);
                };
                float Speed01(float t) => Math.Clamp(MathF.Abs(TankDrive.Motion(script, t).Speed) / vs.TopSpeed, 0f, 1f);
                cues.Add(new Cue(vs.Engine, timeline.LoopStart, where(timeline.LoopStart), v.Name.GetHashCode(StringComparison.Ordinal) & 0xffff, $"{v.Name} engine")
                {
                    Until = until, FadeIn = 0.3f,
                    Control = t => { var s = Speed01(t); return new CueControl(where(t), 0.55f + 0.45f * s, 0.82f + 0.3f * s); },
                }.WithStableSeed(v.Name, 1));
                cues.Add(new Cue(vs.Gear, timeline.LoopStart, where(timeline.LoopStart), 0, $"{v.Name} running gear")
                {
                    Until = until, FadeIn = 0.3f,
                    Control = t => { var s = Speed01(t); return new CueControl(where(t), s * s * (3f - 2f * s), 0.7f + 0.5f * s); },
                }.WithStableSeed(v.Name, 2));
            }

        // Footsteps: one per footprint (soldiers' prints; vehicle ruts are the running-gear loops).
        foreach (var mk in marks ?? [])
        {
            if (mk.Kind != MarkKind.Track || mk.Time < timeline.LoopStart)
                continue;
            var def = MathF.Abs(mk.HalfLength - 0.16f) < 0.01f ? SoundTable.Step : MathF.Abs(mk.HalfLength - 0.35f) < 0.01f ? SoundTable.Crawl : null;
            if (def is null)
                continue;
            var p = new Vector3(mk.Centre.X, heightAt(mk.Time)(mk.Centre.X, mk.Centre.Y), mk.Centre.Y);
            cues.Add(new Cue(def, mk.Time, p, (int)(SeededRandom.Hash((int)(mk.Time * 1000f), (int)(mk.Centre.X * 100f), (int)(mk.Centre.Y * 100f)) & 0x7fffffff), "step"));
        }

        // Wind: two loops, left and right, through the whole loop and across replays.
        for (var side = 0; side < 2; side++)
            cues.Add(new Cue(SoundTable.Wind, timeline.LoopStart, Vector3.Zero, side, "wind")
            {
                Positional = false, Pan = side == 0 ? -0.7f : 0.7f, Persistent = true, FadeIn = 1.5f,
                Control = t => new CueControl(Vector3.Zero, 1f, 1f),
            });

        return cues.OrderBy(c => c.Time).ThenBy(c => c.Label, StringComparer.Ordinal).ThenBy(c => c.Seed).ToList();
    }

    /// <summary>Earth or metal falling back after a blast: when (seconds after) and how loud (dB).</summary>
    public static (SoundDef Def, float After, float Db)? DebrisFor(string munition, Fuze fuze, Surface surface)
    {
        if (fuze == Fuze.Airburst)
            return null;
        if (surface == Surface.VehicleHull)
            return (SoundTable.DebrisMetal, 0.25f, -2f);
        return munition switch
        {
            "howitzer_155_he" or "howitzer_105_he" or "mine_at" => (SoundTable.DebrisEarth, 0.75f, 0f),
            "tank_125_he" or "gun_75_he" or "gun_88_he" => (SoundTable.DebrisEarth, 0.6f, -3f),
            "mortar_81_he" or "mortar_60_he" => (SoundTable.DebrisEarth, 0.45f, -7f),
            _ => null,
        };
    }

    /// <summary>A burning vehicle: the fire growing over <see cref="FireGrowSeconds"/>, the ammunition popping at the
    /// cook-off times (<see cref="Impacts.Cookoffs"/>; the biggest is the secondary blast) and crackling in between.</summary>
    static void Burn(List<Cue> cues, TimelineEvent e, Vector3 at, float loopEnd)
    {
        cues.Add(new Cue(SoundTable.Fire, e.Time, at, e.Seed, "fire") { Until = float.PositiveInfinity, FadeIn = FireGrowSeconds });
        var biggest = Impacts.Cookoffs.Max(c => c.Size);
        for (var i = 0; i < Impacts.Cookoffs.Length; i++)
        {
            var (after, size) = Impacts.Cookoffs[i];
            var t = e.Time + after;
            if (t >= loopEnd)
                continue;
            cues.Add(size >= biggest
                ? new Cue(SoundTable.CookoffSecondary, t, at + new Vector3(0f, 0.8f, 0f), e.Seed + 100 + i, "cook-off secondary")
                : new Cue(SoundTable.CookoffPop, t, at + new Vector3(0f, 0.8f, 0f), e.Seed + 100 + i, "cook-off") { GainDb = 12f * MathF.Log10(size / biggest) + 4f });
        }
        // Rounds cooking off one by one between the bursts: irregular, in clusters, from when the fire has taken hold.
        var r = new SeededRandom((ulong)(e.Seed * 31 + 5));
        for (var t = e.Time + 1.2f; t < loopEnd; t += r.Next() < 0.3f ? r.Range(0.04f, 0.15f) : r.Range(0.3f, 1.4f))
        {
            var jitter = new Vector3(r.Signed() * 1.2f, 0.6f + r.Next(), r.Signed() * 0.8f);
            var pop = r.Next() < 0.35f;
            cues.Add(new Cue(pop ? SoundTable.CookoffPop : SoundTable.CookoffCrackle, t, at + jitter, (int)(r.NextULong() & 0x7fffffff), "round cooking off")
            { GainDb = pop ? r.Range(-12f, -5f) : r.Range(-4f, 0f) });
        }
    }

    static Cue WithStableSeed(this Cue c, string name, int part) =>
        c with { Seed = (int)(SeededRandom.Hash(name.Sum(ch => ch * 31), part) & 0x7fffffff) };
}
