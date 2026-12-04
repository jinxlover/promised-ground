using System.Numerics;

namespace Dirtside.Scene;

/// <summary>What a debris particle is; it decides its motion, its life and how it is drawn.</summary>
public enum ParticleKind
{
    /// <summary>Burning fragment: very fast, short-lived, a bright white-yellow to orange streak (HDR, blooms).</summary>
    Spark,
    /// <summary>Thick spray of earth flung up and out: a long tapered spike from the blast, thick dark tip.</summary>
    Finger,
    /// <summary>Fine earth: small, lands and lies on the snow as a dark speck.</summary>
    Grain,
    /// <summary>Clod of frozen earth: tumbling lump, lit like a solid, lands and stays.</summary>
    Clod,
    /// <summary>White spike of snow thrown up with the earth.</summary>
    SnowSpike,
    /// <summary>Soft white burst of powder snow low around the blast, growing and fading.</summary>
    SnowPuff,
    /// <summary>Falling snow flake (made on the GPU by particle.comp, never by an emitter).</summary>
    Flake,
    /// <summary>Short-lived curling tongue of flame round a fresh blast's core (emissive, additive).</summary>
    Flame,
}

/// <summary>
/// One debris particle, all it needs for a closed-form position at any age (so a capture at any time is repeatable).
/// Motion is linear drag plus gravity from <see cref="Start"/> with <see cref="Velocity"/>, after <see cref="Delay"/>
/// seconds. A lander (grain, clod) stops at <see cref="LandTime"/> seconds after its delay and lies at <see cref="Rest"/>.
/// </summary>
/// <param name="Size">Diameter in metres (for streaks: the width of the thick end).</param>
/// <param name="Life">Seconds after the delay it is visible (landers: until they land; they then stay).</param>
/// <param name="Spin">Tumble rate in radians per second (clods); <paramref name="Phase"/> is the angle at age 0.</param>
/// <param name="Tint">0..1 colour variation.</param>
public readonly record struct Particle(
    ParticleKind Kind, Vector3 Start, Vector3 Velocity, float Drag, float Delay, float Life, float Size,
    float Spin, float Phase, float Tint, float LandTime, Vector3 Rest);

/// <summary>
/// Debris emitters. Everything is a pure function of (origin, seed, scale, ground) and of age, so captures are
/// repeatable and loops follow the blast's own age.
/// </summary>
public static class Emitters
{
    public const float Gravity = Dirtside.Sim.Planet.Gravity;
    /// <summary>Longest a lander is followed; one that has not come down by then stops where it is.</summary>
    public const float MaxFlight = 8f;

    /// <summary>Debris for a blast on flat ground at the origin's height.</summary>
    public static Particle[] BlastDebris(Vector3 origin, int seed) => BlastDebris(origin, seed, null, 1f);

    /// <summary>
    /// Debris for one ground blast of size <paramref name="scale"/> (1 = the baked blast's own size). Landers come down
    /// on <paramref name="ground"/> (world x, z to height; null = flat at the origin's height).
    /// </summary>
    public static Particle[] BlastDebris(Vector3 origin, int seed, Func<float, float, float>? ground, float scale) =>
        BlastDebris(origin, seed, ground, scale, DebrisStyle.Ground);

    /// <summary>
    /// Debris shaped by <paramref name="style"/> (from the munition table): counts per kind, the lean along the line of
    /// flight, a steep column for buried bursts, fragments raining down from an airburst. <see cref="DebrisStyle.Ground"/>
    /// gives exactly the stage 1 blast.
    /// </summary>
    public static Particle[] BlastDebris(Vector3 origin, int seed, Func<float, float, float>? ground, float scale, DebrisStyle style)
    {
        if (!(scale > 0f) || !float.IsFinite(scale))
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "A blast's scale must be positive.");
        ground ??= (_, _) => origin.Y;
        var rng = new Rng((uint)seed * 2654435761u + 0x9E3779B9u);
        var speed = MathF.Sqrt(scale);
        var list = new List<Particle>(620);
        // A shell comes in from one side, so most of the spray leans one way: a lobe about this azimuth.
        var lobe = rng.Range(0f, MathF.Tau);
        if (style.LobeAzimuth is { } az)
            lobe = az;
        var airburst = style.Airburst;

        Vector3 StartPoint()
        {
            // A small ball, upper half (debris leaves the ground, never from under it).
            Vector3 o;
            do o = new Vector3(rng.Range(-1f, 1f), rng.Range(0f, 1f), rng.Range(-1f, 1f));
            while (o.LengthSquared() > 1f);
            return origin + o * (airburst ? 0.8f : 0.42f) - (airburst ? new Vector3(0f, 0.4f, 0f) : Vector3.Zero);
        }

        Vector3 Direction(float minElevationDeg, float maxElevationDeg, float bias, float lobeShare)
        {
            // Elevation biased toward the top of the range by `bias` (>1 = steeper). Azimuth: lobeShare of them within
            // about 75 degrees of the lobe (a triangular spread), the rest all round, so it is never a perfect star.
            if (style.MinElevationDeg > minElevationDeg && !airburst)
                minElevationDeg = MathF.Min(style.MinElevationDeg, maxElevationDeg - 2f);
            var e = minElevationDeg + (maxElevationDeg - minElevationDeg) * MathF.Pow(rng.Next(), 1f / bias);
            var a = rng.Next() < lobeShare ? lobe + (rng.Next() + rng.Next() - 1f) * 1.3f : rng.Range(0f, MathF.Tau);
            var el = e * MathF.PI / 180f;
            return new Vector3(MathF.Cos(el) * MathF.Cos(a), MathF.Sin(el), MathF.Cos(el) * MathF.Sin(a));
        }

        void Add(ParticleKind kind, int count, float elMin, float elMax, float bias, float vMin, float vMax,
            float kMin, float kMax, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float delayMax, float lobeShare = 0f)
        {
            count = (int)MathF.Round(count * style.Count * kind switch
            {
                ParticleKind.Spark => style.Sparks,
                ParticleKind.Finger or ParticleKind.Grain or ParticleKind.Clod => style.Dirt,
                ParticleKind.SnowSpike or ParticleKind.SnowPuff => style.Snow,
                ParticleKind.Flame => style.Flames,
                _ => 1f,
            });
            if (style.LobeShare != DebrisStyle.Ground.LobeShare) // exact stage 1 numbers for the ground style
                lobeShare = MathF.Min(1f, lobeShare * style.LobeShare / DebrisStyle.Ground.LobeShare);
            if (airburst && kind != ParticleKind.Spark)
                (elMin, elMax, bias) = (-85f, -5f, 1f); // fragments and grit driven down onto the snow
            for (var i = 0; i < count; i++)
            {
                var start = StartPoint();
                var dir = Direction(elMin, elMax, bias, lobeShare);
                var v = dir * rng.Range(vMin, vMax) * speed;
                var drag = rng.Range(kMin, kMax);
                var delay = rng.Range(0f, delayMax);
                var life = rng.Range(lifeMin, lifeMax);
                var size = rng.Range(sizeMin, sizeMax) * scale;
                var spin = rng.Range(4f, 16f) * (rng.Next() < 0.5f ? -1f : 1f);
                var phase = rng.Range(0f, MathF.Tau);
                var tint = rng.Next();
                var p = new Particle(kind, start, v, drag, delay, life, size, spin, phase, tint, float.PositiveInfinity, start);
                if (kind is ParticleKind.Grain or ParticleKind.Clod)
                    p = Land(p, ground);
                list.Add(p);
            }
        }

        // Counts are fixed per blast (scale changes sizes and speeds), so every copy costs the same.
        // Fewer fingers and sparks than a full starburst, with a wide spread of speeds (random lengths), leaning one way.
        Add(ParticleKind.Spark, 70, 22f, 86f, 1.6f, 20f, 60f, 1.6f, 3.0f, 0.35f, 1.15f, 0.07f, 0.15f, 0.06f, 0.6f);
        Add(ParticleKind.Finger, 60, 15f, 86f, 1.25f, 16f, 58f, 2.4f, 3.6f, 0.9f, 1.9f, 0.24f, 0.58f, 0.05f, 0.6f);
        Add(ParticleKind.SnowSpike, 44, 12f, 58f, 1.2f, 22f, 40f, 2.8f, 4.0f, 0.45f, 0.9f, 0.2f, 0.45f, 0.04f);
        Add(ParticleKind.SnowPuff, 24, 4f, 40f, 1f, 8f, 18f, 2.4f, 3.6f, 1.6f, 3.2f, 0.8f, 1.6f, 0.12f);
        Add(ParticleKind.Flame, 36, 6f, 75f, 1.1f, 15f, 27f, 3.0f, 4.2f, 0.25f, 0.6f, 0.6f, 1.3f, 0.08f);
        Add(ParticleKind.Grain, 300, 18f, 86f, 1.3f, 5f, 27f, 0.5f, 1.6f, 0f, 0f, 0.035f, 0.09f, 0.1f);
        // More of the earth as clumps that arc up and fall back under gravity. Added last, so the extra draws below
        // change no other particle. Sizes are skewed: many small lumps, a few big ones.
        var firstClod = list.Count;
        Add(ParticleKind.Clod, 96, 28f, 82f, 1.2f, 4f, 19f, 0.12f, 0.4f, 0f, 0f, 0.07f, 0.36f, 0.06f, 0.5f);
        for (var i = firstClod; i < list.Count; i++)
        {
            var p = list[i];
            var size = (0.07f + 0.29f * MathF.Pow(rng.Next(), 1.7f)) * scale;
            list[i] = Land(p with { Size = size, LandTime = float.PositiveInfinity, Rest = p.Start }, ground);
        }
        return list.ToArray();
    }

    /// <summary>Seconds a clod that breaks up on landing takes to sink into the snow.</summary>
    public const float CrumbleSeconds = 0.35f;

    /// <summary>About half the clods break up and sink into the snow as they land, so the ground is not dotted with
    /// identical lumps; the rest stay where they fell.</summary>
    public static bool Crumbles(Particle p) => p.Kind == ParticleKind.Clod && Hash01(p.Phase * 13.37f) < 0.55f;

    /// <summary>A second 0..1 variation per particle (tone family of a clod), independent of <see cref="Particle.Tint"/>.</summary>
    public static float Variation(Particle p) => Hash01(p.Phase * 5.731f + 0.5f);

    private static float Hash01(float x)
    {
        var s = MathF.Sin(x * 12.9898f) * 43758.5453f;
        return s - MathF.Floor(s);
    }

    /// <summary>World position at <paramref name="age"/> seconds after the blast (closed form).</summary>
    public static Vector3 PositionAt(Particle p, float age)
    {
        var t = age - p.Delay;
        if (!(t > 0f))
            return p.Start;
        if (t >= p.LandTime)
            return p.Rest;
        return Flight(p, t);
    }

    /// <summary>Head (now) and tail (a moment earlier) of the particle's streak; the tail never goes back past the start.</summary>
    public static (Vector3 Head, Vector3 Tail) Streak(Particle p, float age)
    {
        var trail = p.Kind switch
        {
            ParticleKind.Spark => 0.06f,
            ParticleKind.Finger => 0.2f,
            ParticleKind.SnowSpike => 0.17f,
            ParticleKind.Flame => 0.12f,
            _ => 0f,
        };
        return (PositionAt(p, age), PositionAt(p, MathF.Max(p.Delay, age - trail)));
    }

    /// <summary>0..1: how visible the particle is at <paramref name="age"/> (0 before its delay and after its life).</summary>
    public static float Visibility(Particle p, float age)
    {
        var t = age - p.Delay;
        if (!(t >= 0f))
            return 0f;
        if (p.Kind is ParticleKind.Grain or ParticleKind.Clod)
            return Crumbles(p) ? 1f - SmoothStep(p.LandTime, p.LandTime + CrumbleSeconds, t) : 1f;
        if (t >= p.Life)
            return 0f;
        var s = t / p.Life;
        return p.Kind switch
        {
            ParticleKind.Spark => MathF.Pow(1f - s, 0.7f),
            ParticleKind.SnowPuff => SmoothStep(0f, 0.06f, t) * MathF.Pow(1f - s, 1.6f),
            ParticleKind.SnowSpike => (1f - SmoothStep(0.2f, 1f, s)) * StretchFade(p, age),
            ParticleKind.Flame => SmoothStep(0f, 0.04f, t) * MathF.Pow(1f - s, 1.3f),
            _ => (1f - SmoothStep(0.4f, 1f, s)) * StretchFade(p, age),
        };
    }

    /// <summary>Streak length over its head width at <paramref name="age"/>.</summary>
    public static float Stretch(Particle p, float age)
    {
        var (head, tail) = Streak(p, age);
        return Vector3.Distance(head, tail) / MathF.Max(Widths(p, age).Head, 1e-4f);
    }

    // Spray that has slowed until its streak is barely longer than it is wide would draw as a short wedge: it fades
    // out over stretch 3 -> 1.5 (it has thinned into the grains and smoke by then).
    private static float StretchFade(Particle p, float age) => SmoothStep(1.5f, 3f, Stretch(p, age));

    /// <summary>Widths (diameters, metres) of the streak's head and tail at <paramref name="age"/>.</summary>
    public static (float Head, float Tail) Widths(Particle p, float age)
    {
        var t = MathF.Max(age - p.Delay, 0f);
        return p.Kind switch
        {
            // A spark is thickest where it burns now.
            ParticleKind.Spark => (p.Size, p.Size * 0.35f),
            // Spray spreads as it flies: a thin root at the blast, a fat ragged tip.
            ParticleKind.Finger or ParticleKind.SnowSpike =>
                (p.Size * (0.5f + 0.6f * SmoothStep(0f, 0.5f, t)), p.Size * (0.1f + 0.2f * SmoothStep(0.15f, 0.8f, t))),
            ParticleKind.SnowPuff => (p.Size * (0.6f + 2.2f * (1f - MathF.Exp(-t * 1.4f))), 0f),
            ParticleKind.Flame => (p.Size * (0.7f + 0.5f * SmoothStep(0f, 0.3f, t)), p.Size * 0.45f),
            _ => (p.Size, p.Size),
        };
    }

    private static Vector3 Flight(Particle p, float t)
    {
        var g = new Vector3(0f, -Gravity, 0f);
        var k = p.Drag;
        if (k < 1e-4f)
            return p.Start + p.Velocity * t + 0.5f * g * t * t;
        var terminal = g / k;
        return p.Start + terminal * t + (p.Velocity - terminal) * ((1f - MathF.Exp(-k * t)) / k);
    }

    private static Vector3 Velocity(Particle p, float t)
    {
        var g = new Vector3(0f, -Gravity, 0f);
        if (p.Drag < 1e-4f)
            return p.Velocity + g * t;
        var terminal = g / p.Drag;
        return terminal + (p.Velocity - terminal) * MathF.Exp(-p.Drag * t);
    }

    /// <summary>Finds when a lander first reaches the ground (steps of 10 ms, then bisection) and where it lies.</summary>
    private static Particle Land(Particle p, Func<float, float, float> ground)
    {
        float Above(float t)
        {
            var q = Flight(p, t);
            return q.Y - (ground(q.X, q.Z) + RestLift(p));
        }

        var previous = 0.02f;
        for (var t = 0.03f; t <= MaxFlight; t += 0.01f)
        {
            // Only on the way down: debris starting at or just under an uneven surface is not "landed" at once.
            if (Above(t) > 0f || Velocity(p, t).Y > 0f)
            {
                previous = t;
                continue;
            }
            float lo = previous, hi = t;
            for (var i = 0; i < 24; i++)
            {
                var mid = 0.5f * (lo + hi);
                if (Above(mid) > 0f) lo = mid; else hi = mid;
            }
            var hit = Flight(p, hi);
            return p with { LandTime = hi, Life = hi, Rest = new Vector3(hit.X, ground(hit.X, hit.Z) + RestLift(p), hit.Z) };
        }
        var stop = Flight(p, MaxFlight);
        return p with { LandTime = MaxFlight, Life = MaxFlight, Rest = stop };
    }

    /// <summary>A lump lies partly sunk in the snow: its centre sits a fifth of its size above the surface.</summary>
    public static float RestLift(Particle p) => p.Size * 0.2f;

    private static float SmoothStep(float a, float b, float x)
    {
        var t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Small deterministic generator (xorshift32), the same on every machine and runtime.</summary>
    private struct Rng(uint state)
    {
        private uint _s = state == 0 ? 0x6D2B79F5u : state;

        public float Next()
        {
            _s ^= _s << 13;
            _s ^= _s >> 17;
            _s ^= _s << 5;
            return (_s >> 8) * (1f / 16777216f);
        }

        public float Range(float a, float b) => a + (b - a) * Next();
    }
}
