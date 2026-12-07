using System.Numerics;
using Dirtside.Scene;

namespace Dirtside.Render;

/// <summary>
/// Rocket trails, gunfire and their flashes, drawn and lit through the particle pass (task 8), as a pure function of
/// scene time: the rockets' smoke trails (<see cref="TrailEmitter"/>: soft lumpy puffs, lit by the sun, shadowed by the
/// smoke, hidden by the ground and dense smoke like any particle), the launch backblast, the sustainer flame; for every
/// round (<see cref="Gunfire"/>) its muzzle flash (side jets for a muzzle brake), a little gun smoke, the trace if the
/// round is a tracer in its weapon's loading, and the kick of snow where it strikes. Flashes, backblasts and burning
/// motors also light the snow (<see cref="IFrameLights"/>, at most <see cref="MaxLights"/> at a time).
/// </summary>
public sealed class TrailPass : IParticleSource, IFrameLights
{
    public const int MaxLights = 3;
    /// <summary>How long after a shot anything of it is still drawn (smoke and the snow it kicked up).</summary>
    public const float ShotTail = 3.6f;
    private static readonly Vector3 GunSmokeWind = new(0.35f, 0.3f, 0.15f);

    private readonly ShotFlight[] _shots;
    private readonly float[] _times;
    public IReadOnlyList<Trail> Trails { get; }
    public IReadOnlyList<ShotFlight> Shots => _shots;
    /// <summary>The ground and the direction toward the sun: each trail puff lays a faint soft shadow on the snow
    /// (particles cast none into the shadow maps; without it a pale trail all but vanishes over sunlit snow).</summary>
    public Func<float, float, float>? Ground { get; init; }
    public Vector3 Sun { get; init; } = SunLight.LookTest.Direction;

    public TrailPass(IReadOnlyList<Trail> trails, IEnumerable<ShotFlight> shots)
    {
        Trails = trails;
        _shots = shots.OrderBy(s => s.Time).ThenBy(s => s.Event.Seed).ToArray();
        _times = _shots.Select(s => s.Time).ToArray();
    }

    /// <summary>The rockets and rounds of <paramref name="timeline"/> on the battle's ground.</summary>
    public static TrailPass For(Timeline timeline, Func<float, Func<float, float, float>> heightAt, Func<float, float, float>? ground = null,
        Vector3? sun = null) =>
        new(TrailEmitter.FromTimeline(timeline, heightAt),
            timeline.Events.Where(e => e.Kind == EventKind.GunMuzzle && e.Weapon is not null).Select(e => Gunfire.Flight(e, heightAt(e.Time))))
        {
            Ground = ground, Sun = sun ?? SunLight.LookTest.Direction,
        };

    private static float Hash(int a, int b)
    {
        var h = (uint)a * 2654435761u ^ (uint)b * 40503u;
        h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
        return (h & 0xffffff) / 16777216f;
    }

    /// <summary>Seconds a weapon's muzzle flash lasts.</summary>
    public static float FlashLife(Weapon w) => w.Kind switch { "autocannon" => 0.075f, "hmg" => 0.055f, "mg" => 0.05f, _ => 0.045f };

    /// <summary>Shots fired in (time - span, time].</summary>
    private (int From, int To) Window(float time, float span)
    {
        var from = Array.BinarySearch(_times, time - span);
        from = from < 0 ? ~from : from;
        while (from > 0 && _times[from - 1] >= time - span)
            from--;
        var to = Array.BinarySearch(_times, time);
        to = to < 0 ? ~to : to + 1;
        while (to < _times.Length && _times[to] <= time)
            to++;
        return (from, Math.Min(to, _times.Length));
    }

    public void Emit(float time, List<ParticlePass.DebrisGpu> into)
    {
        foreach (var trail in Trails)
            EmitTrail(trail, time, into);
        var (from, to) = Window(time, ShotTail);
        for (var i = from; i < to; i++)
            EmitShot(_shots[i], time - _shots[i].Time, into);
    }

    // ------------------------------------------------------------------------------------------------ rockets

    private void EmitTrail(Trail trail, float time, List<ParticlePass.DebrisGpu> into)
    {
        var age = time - trail.LaunchTime;
        if (!(age >= 0f) || age > TrailEmitter.SmokeLife + trail.FlightSeconds)
            return;
        // Backblast: dust and snow thrown out behind the tube (the nearer half whiter: snow), a flash at both ends.
        foreach (var p in TrailEmitter.BackblastAt(trail, time))
        {
            var colour = Vector3.Lerp(new Vector3(0.24f, 0.22f, 0.2f), new Vector3(0.4f, 0.41f, 0.43f), p.Variation);
            into.Add(Puff(p.Position, p.Radius, colour, p.Opacity, p.Variation));
        }
        if (age < 0.07f)
        {
            Flash(into, trail.From - trail.Aim * 0.6f, -trail.Aim, age, 0.07f, 2.4f, trail.Seed);
            Flash(into, trail.From + trail.Aim * 0.5f, trail.Aim, age, 0.07f, 0.9f, trail.Seed + 1);
        }
        var points = TrailEmitter.PointsAt(trail, time);
        if (Ground is { } ground && Sun.Y > 0.05f)
            for (var i = 0; i < points.Length; i += 2)
            {
                var p = points[i];
                var h = p.Position.Y - ground(p.Position.X, p.Position.Z);
                if (h < 0.2f)
                    continue;
                var at = p.Position - Sun * (h / Sun.Y);
                // Drawn a little above the snow so the soft contact fade leaves it a soft dark patch, not nothing.
                at.Y = ground(at.X, at.Z) + 1.1f;
                into.Add(Puff(at, p.Radius * 1.5f, new Vector3(0.03f, 0.035f, 0.05f), p.Opacity * 0.45f, p.Variation));
            }
        foreach (var p in points)
        {
            // The puffs face the sun fully while the flat snow takes it at 18 degrees: a dull grey albedo lights to about
            // the snow's white on the sunny side and stays grey underneath (white albedo would vanish into the snow).
            var colour = new Vector3(0.24f, 0.24f, 0.255f) * (0.85f + 0.3f * p.Variation);
            into.Add(Puff(p.Position, p.Radius, colour, p.Opacity * 1.8f, p.Variation)); // a firm core, soft edge
        }
        if (TrailEmitter.InFlight(trail, time))
        {
            var head = TrailEmitter.PositionAt(trail, age);
            var back = TrailEmitter.PositionAt(trail, MathF.Max(age - 0.012f, 0f));
            if (TrailEmitter.Burning(trail, time))
            {
                // The sustainer's flame: a short hot tongue behind the rocket, and the motor glow at its tail.
                var dir = Vector3.Normalize(head - back + trail.Aim * 1e-3f);
                Flash(into, head - dir * 0.3f, -dir, 0.01f, 0.05f, 1.1f, trail.Seed + (int)(age * 60f));
                into.Add(Streak(head, back, 0.16f, 0.06f, new Vector3(1f, 0.72f, 0.4f), 30f));
            }
            else
                into.Add(Streak(head, back, 0.1f, 0.04f, new Vector3(1f, 0.5f, 0.2f), 6f));
        }
    }

    // ------------------------------------------------------------------------------------------------ rounds

    private static void EmitShot(ShotFlight shot, float age, List<ParticlePass.DebrisGpu> into)
    {
        var w = shot.Weapon;
        if (w.Laser) { EmitBolt(shot, age, into); return; } // v0.1.2 (lasers W2)
        var k = shot.Event.Seed;
        var flashLife = FlashLife(w);
        if (age < flashLife)
        {
            var length = w.FlashLength * (0.75f + 0.5f * Hash(k, 1));
            Flash(into, shot.Muzzle, shot.Direction, age, flashLife, length, k);
            if (w.Brake)
            {
                // A muzzle brake throws the gas out sideways: two short jets, leaning forward.
                var side = Vector3.Normalize(Vector3.Cross(shot.Direction, Vector3.UnitY) + new Vector3(0f, 1e-4f, 0f));
                Flash(into, shot.Muzzle, Vector3.Normalize(side + shot.Direction * 0.4f), age, flashLife, length * 0.55f, k + 1);
                Flash(into, shot.Muzzle, Vector3.Normalize(-side + shot.Direction * 0.4f), age, flashLife, length * 0.55f, k + 2);
            }
        }

        // Gun smoke: a small grey puff or two blown off the muzzle.
        var (puffs, life, size, alpha) = w.Kind switch
        {
            "autocannon" => (3, 2.2f, 0.3f, 0.7f),
            "hmg" => (2, 1.8f, 0.22f, 0.5f),
            "mg" => (1, 1.6f, 0.17f, 0.4f),
            _ => (1, 1.4f, 0.14f, 0.32f),
        };
        if (age < life)
            for (var i = 0; i < puffs; i++)
            {
                var v0 = shot.Direction * (3f + 3f * i) + new Vector3(Hash(k, 10 + i) - 0.5f, Hash(k, 20 + i) * 0.5f, Hash(k, 30 + i) - 0.5f);
                const float drag = 3.5f;
                var at = shot.Muzzle + v0 * ((1f - MathF.Exp(-drag * age)) / drag) + GunSmokeWind * age;
                var s = age / life;
                var radius = size * (1f + 0.4f * i) * (0.7f + 2.6f * (1f - MathF.Exp(-age * 1.6f)));
                var a = alpha * Math.Clamp(age / 0.03f, 0f, 1f) * MathF.Pow(1f - s, 1.6f);
                into.Add(Puff(at, radius, new Vector3(0.38f, 0.375f, 0.37f), a, Hash(k, 40 + i)));
            }

        // The trace: only tracer rounds streak, from where they light to where they burn out or strike.
        if (shot.Event.Tracer)
        {
            var (lit, gone) = shot.TraceAges;
            if (age >= lit && age <= gone)
            {
                var head = shot.PositionAt(age);
                var tail = shot.PositionAt(MathF.Max(lit, age - 0.012f));
                var width = w.Kind == "autocannon" ? 0.16f : w.Kind == "hmg" ? 0.11f : w.Kind == "mg" ? 0.1f : 0.08f;
                into.Add(Streak(head, tail, width, width * 0.4f, w.TracerColour, 16f));
            }
        }

        // Where it strikes: a kick of snow (and for a 30 mm high-explosive round a flash, sparks and dark smoke).
        if (shot.Strikes && age >= shot.StrikeAge)
        {
            var t = age - shot.StrikeAge;
            var at = shot.StrikePoint;
            var hit = w.HitSize;
            const float kickLife = 1.3f;
            if (t < kickLife)
                for (var i = 0; i < 3; i++)
                {
                    var up = new Vector3((Hash(k, 50 + i) - 0.5f) * 1.4f, 2.2f + 2.5f * Hash(k, 60 + i), (Hash(k, 70 + i) - 0.5f) * 1.4f) * MathF.Sqrt(hit);
                    const float drag = 3f;
                    var p = at + up * ((1f - MathF.Exp(-drag * t)) / drag) + new Vector3(0f, -0.6f * t * t, 0f);
                    var r = hit * (0.5f + 0.25f * i) * (0.6f + 1.4f * (1f - MathF.Exp(-t * 3f)));
                    var a = 0.75f * Math.Clamp(t / 0.02f, 0f, 1f) * MathF.Pow(1f - t / kickLife, 1.5f);
                    into.Add(Puff(p, r, new Vector3(0.83f, 0.84f, 0.86f), a, Hash(k, 80 + i)));
                }
            if (w.Kind == "autocannon")
            {
                if (t < 0.06f)
                    Flash(into, at + new Vector3(0f, 0.1f, 0f), Vector3.UnitY, t, 0.06f, 1.0f, k + 5);
                const float smokeLife = 2.4f;
                if (t < smokeLife)
                {
                    var p = at + new Vector3(0f, 0.5f + 1.2f * (1f - MathF.Exp(-t * 2f)), 0f) + GunSmokeWind * t;
                    var a = 0.8f * Math.Clamp(t / 0.04f, 0f, 1f) * MathF.Pow(1f - t / smokeLife, 1.4f);
                    into.Add(Puff(p, 0.45f + 0.9f * (1f - MathF.Exp(-t * 1.5f)), new Vector3(0.12f, 0.11f, 0.1f), a, Hash(k, 90)));
                }
                for (var i = 0; i < 6 && t < 0.35f; i++)
                {
                    var dir = Vector3.Normalize(new Vector3(Hash(k, 100 + i) - 0.5f, 0.4f + Hash(k, 110 + i), Hash(k, 120 + i) - 0.5f));
                    var v = 14f + 10f * Hash(k, 130 + i);
                    var head = at + dir * v * t + new Vector3(0f, -0.5f * Dirtside.Sim.Planet.Gravity * t * t, 0f);
                    var tail = at + dir * v * MathF.Max(t - 0.04f, 0f);
                    into.Add(Streak(head, tail, 0.05f, 0.02f, new Vector3(1f, 0.6f, 0.25f), 20f * (1f - t / 0.35f)));
                }
            }
        }
    }

    /// <summary>v0.1.2 (lasers W2, B16 3.6): a laser's shot, as the game draws it: the emitter's short coloured bloom (no smoke, no orange flash), the bolt, a bar of its
    /// weapon's colour its length long with a white-hot head, flying straight; where it strikes the ground, a spit of sparks in its colour and a wisp.</summary>
    private static void EmitBolt(ShotFlight shot, float age, List<ParticlePass.DebrisGpu> into)
    {
        var w = shot.Weapon; var k = shot.Event.Seed; var c = w.TracerColour;
        if (age < 0.05f) into.Add(Streak(shot.Muzzle + shot.Direction * (0.08f + 0.2f * (1 - age / 0.05f)), shot.Muzzle - shot.Direction * 0.02f, 0.06f, 0.03f, c, 40f * (1 - age / 0.05f)));
        var (lit, gone) = shot.TraceAges; var length = MathF.Max(0.5f, w.BoltLength);
        if (age >= lit && age <= gone + length / w.MuzzleSpeed)
        {
            var head = shot.PositionAt(MathF.Min(age, gone)); var tail = shot.PositionAt(Math.Clamp(age - length / w.MuzzleSpeed, lit, gone));
            var width = w.Kind is "hmg" or "mg" ? 0.07f : 0.05f;
            if (Vector3.DistanceSquared(head, tail) > 1e-4f) { into.Add(Streak(head, tail, width * 2.2f, width * 1.4f, c, 18f)); into.Add(Streak(head, tail, width * 0.7f, width * 0.4f, Vector3.Lerp(c, Vector3.One, 0.75f), 60f)); }
        }
        if (shot.Strikes && age >= shot.StrikeAge)
        {
            var t = age - shot.StrikeAge; var at = shot.StrikePoint;
            for (var i = 0; i < 4 && t < 0.3f; i++)
            {
                var dir = Vector3.Normalize(new Vector3(Hash(k, 100 + i) - 0.5f, 0.5f + Hash(k, 110 + i), Hash(k, 120 + i) - 0.5f) - shot.Direction * 0.4f);
                var v = 5f + 6f * Hash(k, 130 + i); var head = at + dir * v * t + new Vector3(0f, -0.5f * Dirtside.Sim.Planet.Gravity * t * t, 0f); var tail = at + dir * v * MathF.Max(t - 0.03f, 0f);
                into.Add(Streak(head, tail, 0.025f, 0.01f, Vector3.Lerp(c, Vector3.One, 0.3f), 22f * (1f - t / 0.3f)));
            }
            if (t < 1.0f) into.Add(Streak(at + new Vector3(0, 0.01f, 0), at - new Vector3(0, 0.01f, 0), 0.05f, 0.05f, Vector3.Lerp(c, new Vector3(1f, 0.3f, 0.05f), MathF.Min(1, t * 2.5f)), 12f * (1 - t) * (1 - t)));
            if (t < 0.9f) into.Add(Puff(at + new Vector3(0f, 0.15f + 0.4f * t, 0f) + GunSmokeWind * t, 0.12f + 0.25f * t, new Vector3(0.3f, 0.29f, 0.28f), 0.3f * (1 - t / 0.9f), Hash(k, 140)));
        }
    }

    // ------------------------------------------------------------------------------------------------ shapes

    /// <summary>A soft lit puff (the snow-puff shape: lumpy ball, sun and sky lit, shadowed by smoke).</summary>
    private static ParticlePass.DebrisGpu Puff(Vector3 at, float radius, Vector3 colour, float alpha, float tint) => new()
    {
        Head = new Vector4(at, 2.4f * radius),
        Tail = new Vector4(at, 0f),
        Colour = new Vector4(colour, alpha),
        Params = new Vector4((float)ParticleKind.SnowPuff, 0f, 0f, tint),
    };

    /// <summary>A glowing streak (spark shading: additive, brightest at the head).</summary>
    private static ParticlePass.DebrisGpu Streak(Vector3 head, Vector3 tail, float headWidth, float tailWidth, Vector3 colour, float emission) => new()
    {
        Head = new Vector4(head, headWidth),
        Tail = new Vector4(tail, tailWidth),
        Colour = new Vector4(colour, 1f),
        Params = new Vector4((float)ParticleKind.Spark, 0f, emission, 0.5f),
    };

    /// <summary>A flash tongue from <paramref name="at"/> along <paramref name="dir"/> (flame shading), fading over its life.</summary>
    private static void Flash(List<ParticlePass.DebrisGpu> into, Vector3 at, Vector3 dir, float age, float life, float length, int seed)
    {
        // Full at once (a muzzle flash has no build-up), gone over its life; flame shading (curling, hot root).
        var fade = Math.Clamp(1f - age / life, 0f, 1f);
        into.Add(new ParticlePass.DebrisGpu
        {
            Head = new Vector4(at + dir * length, length * 0.42f),
            Tail = new Vector4(at, length * 0.2f),
            Colour = new Vector4(1f, 1f, 1f, MathF.Sqrt(fade)),
            Params = new Vector4((float)ParticleKind.Flame, Hash(seed, 3) * MathF.Tau, 10f + 22f * fade, Hash(seed, 4)),
        });
    }

    // ------------------------------------------------------------------------------------------------ lights

    public void AddLights(float time, ref FrameConstants constants)
    {
        var lights = new List<(float Power, Vector3 At, float Radius, Vector3 Colour)>();
        var flash = new Vector3(1f, 0.62f, 0.32f);
        var (from, to) = Window(time, 0.12f);
        for (var i = from; i < to; i++)
        {
            var s = _shots[i];
            var age = time - s.Time;
            var life = FlashLife(s.Weapon) * 1.4f;
            if (age >= life)
                continue;
            var power = s.Weapon.Light * (1f - age / life);
            lights.Add((power, s.Muzzle + s.Direction * 0.3f, s.Weapon.LightRadius, (s.Weapon.Laser ? s.Weapon.TracerColour : flash) * power)); // v0.1.2: a laser lights in its colour
        }
        foreach (var trail in Trails)
        {
            var age = time - trail.LaunchTime;
            if (age >= 0f && age < 0.12f)
            {
                var power = 40f * (1f - age / 0.12f);
                lights.Add((power, trail.From - trail.Aim * 0.8f + new Vector3(0f, 0.3f, 0f), 12f, flash * power));
            }
            if (TrailEmitter.Burning(trail, time))
                lights.Add((8f, TrailEmitter.PositionAt(trail, age), 6f, new Vector3(1f, 0.7f, 0.4f) * 8f));
        }
        var slot = (int)constants.Jitter.W;
        foreach (var l in lights.OrderByDescending(l => l.Power).Take(MaxLights))
        {
            if (slot >= FrameLighting.MaxPointLights)
                break;
            constants.PointLights[slot * 2] = new Vector4(l.At, l.Radius);
            constants.PointLights[slot * 2 + 1] = new Vector4(l.Colour, 0f);
            slot++;
        }
        constants.Jitter.W = slot;
    }
}
