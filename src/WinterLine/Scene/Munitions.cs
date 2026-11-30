using System.Numerics;

namespace WinterLine.Scene;

/// <summary>What fills a munition (decides fire, soot and smoke; the size comes from <see cref="Munition.FillKgTnt"/>).</summary>
public enum FillType { Tnt, CompB, Okfol, Smoke, Fuel, Ammunition, Kinetic }

/// <summary>When the fuze sets the charge off: on touching (surface burst), after burying itself, or above the ground.</summary>
public enum Fuze { PointDetonating, Delay, Airburst }

/// <summary>What a shell lands in (colour, debris and crater; buildings and water come later).</summary>
public enum Surface { SnowOverSoil, DeepSnow, FrozenGround, TrenchWall, VehicleHull }

/// <summary>Which system makes the volume: one baked in advance by procedural_volume.py, or one simulated at load (DynamicFx).</summary>
public enum BlastSystem { Authored, Dynamic }

/// <summary>
/// One kind of round or charge. <paramref name="FillKgTnt"/> is the explosive as TNT equivalent (kg); every size,
/// light, crater, debris and cloud life derives from it in <see cref="BlastLook.For"/>. Sources and uncertainty of the
/// numbers: task-6-report.md ("Research").
/// </summary>
public sealed record Munition(string Id, string Kind, float CalibreMm, float FillKgTnt, FillType Fill)
{
    /// <summary>Which volume system draws it unless forced (small blasts are dynamic: the user's 2026-11-30 test).</summary>
    public BlastSystem System { get; init; } = BlastSystem.Authored;
    /// <summary>Usual angle of fall below the horizontal (steep mortar, flat gun fire).</summary>
    public float FallAngleDeg { get; init; } = 60f;
    /// <summary>Fuze it normally carries.</summary>
    public Fuze DefaultFuze { get; init; } = Fuze.PointDetonating;
}

/// <summary>The munition table: one place for every effect, stage 3 weapons included.</summary>
public static class Munitions
{
    /// <summary>The reference charge: a 155 mm HE shell, the size the approved hero blast was made for.</summary>
    public const float ReferenceFillKg = 6.8f;

    public static readonly Munition Howitzer155 = new("howitzer_155_he", "howitzer", 155f, 6.8f, FillType.Tnt) { FallAngleDeg = 50f };
    public static readonly Munition Mortar81 = new("mortar_81_he", "mortar", 81f, 1.0f, FillType.CompB) { System = BlastSystem.Dynamic, FallAngleDeg = 75f };
    public static readonly Munition TankHe = new("tank_125_he", "tank_he", 125f, 4.0f, FillType.Tnt) { FallAngleDeg = 6f };
    public static readonly Munition TankAp = new("tank_125_apfsds", "tank_ap", 125f, 0f, FillType.Kinetic) { System = BlastSystem.Dynamic, FallAngleDeg = 3f };
    public static readonly Munition Autocannon30 = new("autocannon_30_he", "autocannon", 30f, 0.05f, FillType.CompB) { System = BlastSystem.Dynamic, FallAngleDeg = 10f };
    public static readonly Munition Rpg = new("rpg_pg7", "rpg", 93f, 1.0f, FillType.Okfol) { System = BlastSystem.Dynamic, FallAngleDeg = 4f };
    public static readonly Munition Grenade = new("grenade_m67", "grenade", 64f, 0.24f, FillType.CompB) { System = BlastSystem.Dynamic, FallAngleDeg = 90f };
    public static readonly Munition Mine = new("mine_at", "mine", 300f, 7.5f, FillType.Tnt) { FallAngleDeg = 90f, DefaultFuze = Fuze.Delay };
    public static readonly Munition Smoke81 = new("smoke_81", "smoke", 81f, 0.05f, FillType.Smoke) { FallAngleDeg = 75f };
    public static readonly Munition SmokeGrenade = new("smoke_grenade", "smoke_grenade", 60f, 0f, FillType.Smoke) { FallAngleDeg = 90f };
    public static readonly Munition FuelFire = new("fuel_fire", "fire", 0f, 0f, FillType.Fuel) { FallAngleDeg = 90f };
    public static readonly Munition AmmoCookoff = new("ammo_cookoff", "cookoff", 0f, 1.5f, FillType.Ammunition) { FallAngleDeg = 90f };

    public static readonly IReadOnlyList<Munition> All =
        [Howitzer155, Mortar81, TankHe, TankAp, Autocannon30, Rpg, Grenade, Mine, Smoke81, SmokeGrenade, FuelFire, AmmoCookoff];

    public static Munition Get(string id) => All.FirstOrDefault(m => m.Id == id)
        ?? throw new ArgumentException($"No munition '{id}' in the table (known: {string.Join(", ", All.Select(m => m.Id))}).", nameof(id));
}

/// <summary>How the debris of one blast is shaped (counts are multiples of the stage 1 blast's fixed counts).</summary>
public sealed record DebrisStyle(float Count, float Sparks, float Dirt, float Snow, float Flames, float MinElevationDeg,
    float LobeShare, float? LobeAzimuth, bool Airburst)
{
    public static readonly DebrisStyle Ground = new(1f, 1f, 1f, 1f, 1f, 0f, 0.6f, null, false);
}

/// <summary>
/// Everything a blast looks like, derived in one place from (munition, fuze, surface, impact angle). Sizes scale with
/// the cube root of the charge (Hopkinson-Cranz), so 155 mm (6.8 kg) is about 1.9x an 81 mm bomb (1 kg) in every
/// direction. <see cref="Asset"/> is the volume (for dynamic ones the prefix "dyn_" + munition kind; Impacts picks the seed).
/// </summary>
public sealed record BlastLook(
    string Asset, BlastSystem System, float Scale, float Lift, float Radius, float Height, float CloudLife,
    float Emission, Vector3 Tint, float LightGain, float LightRadius, float CraterRadius, float CraterDepth,
    float DebrisReach, DebrisStyle Debris, float SnowRing, float RagdollImpulse, float RagdollReach, bool SnowLayer)
{
    /// <summary>Linear size relative to the 155 mm reference (cube root of the charge).</summary>
    public static float SizeOf(float fillKg) => MathF.Cbrt(MathF.Max(fillKg, 0.005f) / Munitions.ReferenceFillKg);

    /// <summary>Box scale at which an authored HE preset shows the reference charge (the approved hero scale).</summary>
    public const float ReferenceScale = 1.25f;

    public static BlastLook For(Munition m, Fuze fuze, Surface surface, float angleDeg, BlastSystem? force = null,
        float azimuth = 0f)
    {
        var k = SizeOf(m.FillKgTnt);
        var system = force ?? m.System;
        var tint = surface switch
        {
            Surface.DeepSnow => new Vector3(2.3f, 2.35f, 2.5f),
            Surface.FrozenGround => new Vector3(1.25f, 1.2f, 1.15f),
            Surface.TrenchWall => new Vector3(0.85f, 0.8f, 0.75f),
            Surface.VehicleHull => new Vector3(0.5f, 0.5f, 0.55f),
            _ => Vector3.One,
        };
        var craterSoil = surface switch
        {
            Surface.DeepSnow => 0.8f, Surface.FrozenGround => 0.75f, Surface.VehicleHull => 0f, _ => 1f,
        };
        var snow = surface switch
        {
            Surface.DeepSnow => 2.0f, Surface.FrozenGround => 0.6f, Surface.VehicleHull => 0.1f, Surface.TrenchWall => 0.7f, _ => 1f,
        };
        var dirt = surface switch { Surface.DeepSnow => 0.6f, Surface.VehicleHull => 0.05f, Surface.FrozenGround => 1.2f, _ => 1f };

        // Non-explosive looks first: smoke, fire, cook-off, a kinetic hit.
        switch (m.Fill)
        {
            case FillType.Smoke when m.Kind == "smoke_grenade":
                return Plain("smoke_grenade", 1f, 0f, 2.5f, 5f, 12f, 0f);
            case FillType.Smoke:
                return Plain("smoke_white", 0.8f, 0f, 6f, 9f, 9f, 0f);
            case FillType.Fuel:
                return Plain("vehicle_fire", 1f, 0.3f, 3f, 6f, 30f, 1f) with { LightGain = 0.35f, LightRadius = 16f };
            case FillType.Ammunition:
                return Plain("cookoff_fireball", MathF.Max(0.6f, SizeOf(m.FillKgTnt) * ReferenceScale), 0.6f, 5f * k, 8f * k, 2.6f, 1.2f)
                    with { Debris = new DebrisStyle(0.6f, 3.5f, 0f, 0.2f, 1.5f, -20f, 0f, null, false), LightGain = 1.3f, LightRadius = 30f * k };
            case FillType.Kinetic:
            {
                // Anti-armour hit: a small sharp flash and a shower of sparks on the hull, no crater.
                var authored = system == BlastSystem.Authored;
                var look = Plain(authored ? "blast_directional" : "dyn_autocannon", authored ? 0.22f : 0.9f, 0.6f, 1.2f, 1.6f, 1.2f, 1.6f);
                return look with
                {
                    System = system, Tint = new Vector3(0.6f),
                    Debris = new DebrisStyle(0.35f, 2.5f, 0f, 0.2f, 0.3f, -10f, 0.8f, azimuth + MathF.PI, false),
                    LightGain = 0.6f, LightRadius = 10f,
                };
            }
        }

        // High explosive.
        var radius = 7f * k;
        var height = 11f * k;
        var life = 3f + 3f * MathF.Pow(k, 0.7f); // small clouds still hang for seconds (155: 6 s, 81 mm: 4.9 s)
        var emission = 1f;
        var crater = 2.0f * k;
        var depth = 0.7f * k;
        var lift = 0f;
        var minElevation = 0f;
        var lobeShare = 0.6f;
        float? lobe = null;
        var airburst = false;
        string asset;
        var buried = fuze == Fuze.Delay || m.Kind == "mine";
        if (fuze == Fuze.Airburst)
        {
            // Flash and a dark puff above the ground; fragments pepper the snow below; no crater.
            asset = "airburst";
            lift = (m.Kind == "howitzer" ? 4.5f : 3f) * k + 0.5f; // burst ~4 m above the box bottom: 155 ~10 m, 81 ~5 m up
            radius *= 0.55f;
            height *= 0.5f;
            life *= 0.85f;
            emission = 1.25f;
            crater = depth = 0f;
            airburst = true;
            dirt = 0f;
            snow *= 0.3f;
        }
        else if (buried)
        {
            // Bursts under the ground: a tall narrow earth column, muffled flash, deeper crater, little sideways spray.
            asset = "blast_column";
            radius *= 0.6f;
            height *= 1.45f;
            life *= 1.1f;
            emission = 0.35f;
            crater *= 0.85f;
            depth *= m.Kind == "mine" ? 1.9f : 1.6f;
            minElevation = 55f;
            lobeShare = 0.15f;
            dirt *= 1.4f;
        }
        else if (angleDeg < 35f)
        {
            // Flat fire: thrown along the line of flight, a brief smaller fireball.
            asset = "blast_directional";
            emission = 0.8f;
            lobe = azimuth;
            lobeShare = 0.85f;
            crater *= 0.85f;
        }
        else
        {
            asset = "blast_ground";
            // Steep fall: a near-round pattern; gentler: leans along the flight.
            lobe = angleDeg >= 70f ? null : azimuth;
            lobeShare = angleDeg >= 70f ? 0.2f : 0.6f;
        }
        if (surface == Surface.VehicleHull)
        {
            crater = depth = 0f;
            emission *= 1.3f; // a hull hit flashes brighter: nothing smothers it
        }
        crater *= craterSoil;
        depth *= craterSoil;

        var scale = ReferenceScale * k;
        // Dynamic only for kinds with a simulated pool, and not for airbursts or buried bursts (the tall narrow column
        // is authored); anything else falls back to its authored preset.
        if (system == BlastSystem.Dynamic && !airburst && !buried && DynamicBlasts.Pools.ContainsKey("dyn_" + m.Kind))
        {
            // Simulated at the munition's own size (DynamicFx), drawn at scale 1.
            asset = "dyn_" + m.Kind;
            scale = 1f;
        }
        else
            system = BlastSystem.Authored;
        var lightGain = (ReferenceScale * k / scale) * (ReferenceScale * k / scale) * emission;
        return new BlastLook(asset, system, scale, lift, radius, height, life, emission, tint, lightGain, 34f * ReferenceScale * k,
            crater, depth, ReferenceScale * k,
            new DebrisStyle(MathF.Max(0.12f, MathF.Pow(k, 1.2f)), surface == Surface.VehicleHull ? 2.5f : 1f, dirt, snow,
                emission, minElevation, lobeShare, lobe, airburst),
            radius * 1.3f, 6f * MathF.Sqrt(k), 10f * k, surface == Surface.DeepSnow && !airburst);

        BlastLook Plain(string name, float s, float em, float r, float h, float cloudLife, float lightGain) =>
            new(name, BlastSystem.Authored, s, 0f, r, h, cloudLife, em, Vector3.One, lightGain, 34f * s, 0f, 0f, s,
                new DebrisStyle(0f, 0f, 0f, 0f, 0f, 0f, 0f, null, false), 0f, 0f, 0f, false);
    }
}
