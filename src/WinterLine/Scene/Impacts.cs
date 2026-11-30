using System.Numerics;

namespace WinterLine.Scene;

/// <summary>What the timeline's events put in the scene: volume instances (each with its light from the volume pass)
/// and the debris of each burst.</summary>
public sealed record ImpactSet(IReadOnlyList<VolumeInstance> Volumes, IReadOnlyList<(VolumeInstance Instance, Particle[] Debris, float? Rate)> Debris)
{
    public IEnumerable<string> Assets => Volumes.Select(v => v.Asset).Distinct();
}

/// <summary>
/// Turns timeline events into volumes, lights and debris, all from the munition table (<see cref="BlastLook"/>), so
/// any time shows the same thing (instances carry their start times; nothing depends on frames drawn before).
/// </summary>
public static class Impacts
{
    /// <summary>Muzzle blast and launch backblast life (seconds).</summary>
    public const float MuzzleLife = 1.5f;
    /// <summary>When ammunition cooks off after a kill (seconds after it) and how big each burst is (x the table's size):
    /// uneven gaps, mostly rising (2026-11-30 plan; task 8b confirms the timings with footage).</summary>
    public static readonly (float After, float Size)[] Cookoffs = [(1.7f, 0.45f), (2.9f, 0.55f), (3.3f, 0.4f), (5.4f, 0.75f), (6.1f, 0.6f), (8.6f, 1.0f), (10.4f, 0.7f)];

    /// <summary>Seconds an event plays (the timeline ends it there; a kill burns to the loop end).</summary>
    public static float LifeOf(TimelineEvent e)
    {
        if (e.Life is { } life)
            return life;
        return e.Kind switch
        {
            EventKind.VehicleKill => float.PositiveInfinity,
            EventKind.TankFire or EventKind.RocketLaunch => MuzzleLife,
            EventKind.GunMuzzle => 0.3f,
            EventKind.SnowBurst => 3f,
            _ => e.Munition is null ? 1f : e.Look().CloudLife,
        };
    }

    static float Hash(int seed, int salt)
    {
        var h = (uint)seed * 2654435761u ^ (uint)salt * 40503u;
        h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
        return (h & 0xffffff) / 16777216f;
    }

    /// <summary>A well-mixed 0..1 hash (splitmix64 finaliser): neighbouring seeds give unrelated values.</summary>
    static float Mix(int seed, int salt)
    {
        var z = (ulong)(uint)seed * 0x9E3779B97F4A7C15ul + (ulong)(uint)salt * 0xD1B54A32D192ED03ul;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ul;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBul;
        z ^= z >> 31;
        return (z >> 40) / 16777216f;
    }

    /// <param name="assetLife">Seconds of a loaded volume asset's sequence (speeds are set so each plays its look's cloud life).</param>
    /// <param name="force">Forces every derived blast onto one volume system (comparisons); null = the table's split.</param>
    /// <param name="groundAt">The ground at a scene time (craters dug by then): debris lands on the ground just after its
    /// own blast dug its crater. Null: <paramref name="ground"/> for everything.</param>
    public static ImpactSet Build(Timeline timeline, Func<float, float, float> ground, Func<string, float> assetLife,
        BlastSystem? force = null, bool debris = true, Func<float, Func<float, float, float>>? groundAt = null)
    {
        var volumes = new List<VolumeInstance>();
        var bursts = new List<(VolumeInstance, Particle[], float?)>();
        for (var i = 0; i < timeline.Events.Count; i++)
        {
            var e = timeline.Events[i];
            var end = timeline.EndOf(i);
            var x = e.Position.X;
            var z = e.Position.Z;
            var g = ground(x, z);
            var landing = groundAt?.Invoke(e.Time + 0.1f) ?? ground;
            switch (e.Kind)
            {
                case EventKind.ShellImpact or EventKind.SnowBurst when e.Authored is { } a:
                {
                    // The approved stage 1 placements, exactly as before.
                    var v = new VolumeInstance(a.Asset, new Vector3(x, g - 0.15f * a.Scale, z), a.Yaw, a.Scale, e.Time, a.Speed, a.Mirror) { Seed = e.Seed };
                    volumes.Add(v);
                    if (debris && a.Asset == LookTestBlasts.Blast)
                        bursts.Add((v, Emitters.BlastDebris(new Vector3(x, g, z), e.Seed * 7919 + 13, ground, a.Scale), null)); // stage 1: as approved
                    break;
                }
                case EventKind.ShellImpact:
                {
                    var look = e.Look(force ?? e.System);
                    var asset = look.Asset.StartsWith("dyn_", StringComparison.Ordinal) ? DynamicBlasts.AssetFor(look.Asset, e.Seed) : look.Asset;
                    var directional = asset is "blast_directional" or "muzzle_large" || look.Debris.LobeAzimuth is not null && asset != "blast_ground";
                    var yaw = directional ? -e.Azimuth : Hash(e.Seed, 1) * MathF.Tau;
                    var mirror = !directional && Hash(e.Seed, 2) < 0.5f;
                    if (directional && DynamicBlasts.IsDynamic(asset))
                    {
                        // A simulated small blast has no line of flight of its own (only its debris leans along it), and
                        // its seed pool is small: each event gets its own turn (within 50 degrees of the flight, so the
                        // baked drift stays roughly downwind) and, half the time, a mirror across the flight line
                        // (mirrored X plus half a turn), so a burst of hits never repeats one picture.
                        yaw = -e.Azimuth + (Mix(e.Seed, 1) - 0.5f) * 1.75f;
                        mirror = Mix(e.Seed, 2) < 0.5f;
                        if (mirror)
                            yaw += MathF.PI;
                    }
                    var scale = look.Scale * e.Scale * (0.92f + 0.16f * Hash(e.Seed, 3));
                    var lift = look.Lift + e.Position.Y;
                    var v = new VolumeInstance(asset, new Vector3(x, g + lift - 0.15f * scale, z), yaw, scale, e.Time,
                        assetLife(asset) / look.CloudLife, mirror)
                    {
                        Seed = e.Seed, Tint = look.Tint, Glow = look.Emission, LightGain = look.LightGain,
                        LightRadius = look.LightRadius, EndTime = end,
                    };
                    volumes.Add(v);
                    if (debris && look.Debris.Count > 0f)
                        bursts.Add((v, Emitters.BlastDebris(new Vector3(x, g + lift, z), e.Seed * 7919 + 13, landing, look.DebrisReach * e.Scale, look.Debris), 1f)); // real-time debris: gravity looks right whatever the cloud's speed
                    if (look.SnowLayer)
                        volumes.Add(new VolumeInstance("snow_burst", new Vector3(x, g - 0.1f, z), yaw + 1.3f, look.Radius / 6f, e.Time,
                            assetLife("snow_burst") / (look.CloudLife * 0.8f), !mirror) { Seed = e.Seed + 1, EndTime = end, Kind = 1f });
                    break;
                }
                case EventKind.SnowBurst:
                    volumes.Add(new VolumeInstance("snow_burst", new Vector3(x, g - 0.1f, z), Hash(e.Seed, 1) * MathF.Tau, e.Scale, e.Time,
                        assetLife("snow_burst") / LifeOf(e), Hash(e.Seed, 2) < 0.5f) { Seed = e.Seed, Kind = 1f });
                    break;
                case EventKind.TankFire:
                {
                    // Muzzle blast: the preset throws its smoke along +X; turned to the barrel.
                    var v = new VolumeInstance("muzzle_large", new Vector3(x, g + e.Position.Y - 1.2f * e.Scale, z), -e.Azimuth, e.Scale,
                        e.Time, assetLife("muzzle_large") / MuzzleLife, false)
                    { Seed = e.Seed, LightGain = 1.2f, LightRadius = 24f, EndTime = end };
                    volumes.Add(v);
                    break;
                }
                case EventKind.SmokeGrenade:
                    volumes.Add(new VolumeInstance("smoke_grenade", new Vector3(x, g - 0.05f, z), Hash(e.Seed, 1) * MathF.Tau, e.Scale, e.Time,
                        1f, false) { Seed = e.Seed, Seamless = true, FadeIn = 2.5f, EndTime = end, Kind = 1f, LookAge = 1.6f });
                    break;
                case EventKind.VehicleKill:
                {
                    // The wreck burns: fuel fire growing from a small start, a black column above it, ammunition cooking off.
                    var fireAt = new Vector3(x, g + e.Position.Y - 0.3f, z);
                    var fire = BlastLook.For(Munitions.FuelFire, Fuze.PointDetonating, Surface.VehicleHull, 90f);
                    volumes.Add(new VolumeInstance("vehicle_fire", fireAt, Hash(e.Seed, 1) * MathF.Tau, e.Scale, e.Time, 1f, false)
                    {
                        Seed = e.Seed, Seamless = true, FadeIn = 3.5f, EndTime = end, LightGain = fire.LightGain, LightRadius = fire.LightRadius,
                        LookAge = 0.6f, Glow = 0.55f, Kind = VolumeInstance.FireKind, // a fuel fire reads orange in daylight; full glow bloomed it white
                    });
                    // Above the flames and leaning downwind (the scene's wind blows toward +X, as in the baked drift; yaw 0
                    // keeps it that way), so the flames are not buried under their own smoke.
                    volumes.Add(new VolumeInstance("black_smoke_column", new Vector3(x + 1.2f * e.Scale, g + 3.4f * e.Scale, z), 0f, e.Scale,
                        e.Time + 0.8f, 1f, false)
                    { Seed = e.Seed + 1, Seamless = true, FadeIn = 5f, EndTime = end, Kind = 0f, LookAge = 2.2f, Tint = new Vector3(0.55f), Glow = 0f });
                    var cook = Munitions.AmmoCookoff;
                    for (var c = 0; c < Cookoffs.Length; c++)
                    {
                        var (after, size) = Cookoffs[c];
                        var t = e.Time + after;
                        if (t >= end)
                            break;
                        var look = BlastLook.For(cook with { FillKgTnt = cook.FillKgTnt * size * size * size }, Fuze.PointDetonating, Surface.VehicleHull, 90f);
                        var off = new Vector3(Hash(e.Seed + c, 4) - 0.5f, 0f, Hash(e.Seed + c, 5) - 0.5f) * 1.6f;
                        var v = new VolumeInstance("cookoff_fireball", fireAt + off - new Vector3(0f, 0.2f, 0f), Hash(e.Seed + c, 6) * MathF.Tau,
                            look.Scale * e.Scale, t, assetLife("cookoff_fireball") / look.CloudLife, Hash(e.Seed + c, 7) < 0.5f)
                        { Seed = e.Seed + 10 + c, LightGain = look.LightGain, LightRadius = look.LightRadius, EndTime = end, Glow = 0.6f, Kind = VolumeInstance.FireKind };
                        volumes.Add(v);
                        if (debris)
                            bursts.Add((v, Emitters.BlastDebris(fireAt + off + new Vector3(0f, 0.6f, 0f), e.Seed * 31 + c, groundAt?.Invoke(t) ?? ground, look.DebrisReach * 0.7f, look.Debris), 1f));
                    }
                    break;
                }
                // GunMuzzle and RocketLaunch are data for task 8 (flashes, backblast, trails); no volume here.
            }
        }
        return new ImpactSet(volumes, bursts);
    }
}
