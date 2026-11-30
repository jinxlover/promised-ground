namespace WinterLine.Audio;

/// <summary>Mix categories: each has one level in <see cref="SoundTable.CategoryDb"/> and its zoom curve.</summary>
public enum SoundCategory { Weapons, Explosions, Vehicles, Fire, Debris, Footsteps, Ambience }

/// <summary>
/// One sound: the bank group heard near (and the one heard far, crossfaded by distance), its category, its level at
/// <see cref="RefMetres"/> or closer (dB, before the category and master levels), the seeded variation, and how many
/// copies may play at once (the oldest quiet one gives way).
/// </summary>
public sealed record SoundDef(string Near, string? Far, SoundCategory Category, float LevelDb, float RefMetres = 10f,
    float PitchJitter = 0.04f, float GainJitterDb = 1.5f, int MaxVoices = 8, bool Loop = false);

/// <summary>A weapon's report: one round's sound (single shots or the short-tailed automatic version) and, for the M1
/// rifle, the clip's ping after the last round of each clip.</summary>
public sealed record WeaponSound(SoundDef Shot, int ClipPingEvery = 0);

/// <summary>A vehicle's engine and running gear (tracks or tyres): pitch and level follow its speed.</summary>
public sealed record VehicleSound(SoundDef Engine, SoundDef Gear, float TopSpeed);

/// <summary>
/// Every sound of the game in one place, keyed by the same ids as the rest of the scene: weapon ids
/// (<see cref="Scene.Weapons"/>), munition ids (<see cref="Scene.Munitions"/>) and vehicle names. A new faction, weapon or
/// vehicle is a new row here (and bank files if it needs new ones). Rows for the 1944 kit are ready (the design's
/// period change): real recordings where the free library has the gun or its cartridge, made ones otherwise
/// (assets/CREDITS.md and task-8a-report.md say which).
/// <para>Levels are relative: every bank file is normalised (one-shots -1 dBFS peak, loops -18 dBFS RMS) and the
/// balance lives only here. The master is set so a busy battle measures about -23 LUFS at the default volume (50%).</para>
/// </summary>
public static class SoundTable
{
    /// <summary>Category levels (dB): the one balance table.</summary>
    public static readonly IReadOnlyDictionary<SoundCategory, float> CategoryDb = new Dictionary<SoundCategory, float>
    {
        [SoundCategory.Weapons] = 6f,
        [SoundCategory.Explosions] = -2f,
        [SoundCategory.Vehicles] = 5f,
        [SoundCategory.Fire] = 2f,
        [SoundCategory.Debris] = 0f,
        [SoundCategory.Footsteps] = 2f,
        [SoundCategory.Ambience] = -12f,
    };

    /// <summary>Extra dB per category with the camera zoomed all the way out (linear from 0 dB fully zoomed in): small
    /// details fade as the view widens, the wind comes up.</summary>
    public static readonly IReadOnlyDictionary<SoundCategory, float> WideZoomDb = new Dictionary<SoundCategory, float>
    {
        [SoundCategory.Weapons] = -4f,
        [SoundCategory.Explosions] = 0f,
        [SoundCategory.Vehicles] = -3f,
        [SoundCategory.Fire] = -3f,
        [SoundCategory.Debris] = -6f,
        [SoundCategory.Footsteps] = -12f,
        [SoundCategory.Ambience] = 4f,
    };

    /// <summary>The whole mix before the volume setting (calibrated: see the report's loudness numbers).</summary>
    public const float MasterDb = 5f;

    static SoundDef Gun(string group, float db, bool auto, int voices = 6) =>
        new(group + (auto ? "_auto" : "_near"), group + "_far", SoundCategory.Weapons, db, RefMetres: 8f, PitchJitter: 0.035f, MaxVoices: voices);

    /// <summary>Weapon id -> report.</summary>
    public static readonly IReadOnlyDictionary<string, WeaponSound> Weapons = new Dictionary<string, WeaponSound>
    {
        // The present-day scene (to be replaced by the 1944 kit).
        ["rifle_a"] = new(Gun("shot_556", -12f, false)),
        ["rifle_b"] = new(Gun("shot_762x39", -12f, false)),
        ["coax_762"] = new(Gun("shot_762r", -14f, true, 5)),
        ["hmg_127"] = new(Gun("shot_50", -11f, true, 5)),
        ["autocannon_30"] = new(Gun("shot_50", -7f, false, 4)),
        // 1944, United States. .30-06 guns use the Springfield 1917 recording (same cartridge).
        ["m1_garand"] = new(Gun("shot_3006", -11f, false), ClipPingEvery: 8),
        ["m1903_springfield"] = new(Gun("shot_3006", -11f, false)),
        ["m1918_bar"] = new(Gun("shot_3006", -12f, true)),
        ["m1919"] = new(Gun("shot_3006", -13f, true)),
        ["m2hb"] = new(Gun("shot_50", -10f, true)),
        ["m1_thompson"] = new(Gun("shot_45", -14f, true)),
        ["m1911"] = new(Gun("shot_45", -15f, false)),
        // 1944, Germany. 7.92 mm guns use the Mosin (7.62x54R, the nearest full-power rifle round recorded); the MP40
        // the 9 mm Carl Gustav M45 recording (same round, similar open-bolt gun).
        ["kar98k"] = new(Gun("shot_762r", -11f, false)),
        ["mg42"] = new(Gun("shot_762r", -13f, true, 8)),
        ["mg34"] = new(Gun("shot_762r", -13f, true, 6)),
        ["mp40"] = new(Gun("shot_9mm", -14f, true)),
    };

    /// <summary>Launchers and guns that are timeline events of their own (launch, main gun): id -> sound.</summary>
    public static readonly IReadOnlyDictionary<string, SoundDef> Launchers = new Dictionary<string, SoundDef>
    {
        ["rpg_pg7"] = new("rocket_launch", null, SoundCategory.Weapons, -9f, MaxVoices: 3),
        ["bazooka"] = new("rocket_launch", null, SoundCategory.Weapons, -10f, MaxVoices: 3),
        ["panzerschreck"] = new("rocket_launch", null, SoundCategory.Weapons, -9f, MaxVoices: 3),
        ["panzerfaust"] = new("rocket_launch", null, SoundCategory.Weapons, -9f, PitchJitter: 0.06f, MaxVoices: 3),
        ["tank_125_he"] = new("gun_tank_near", "gun_tank_far", SoundCategory.Weapons, -2f, RefMetres: 12f, MaxVoices: 3),
        ["gun_75"] = new("gun_tank_near", "gun_tank_far", SoundCategory.Weapons, -4f, RefMetres: 12f, MaxVoices: 3),
        ["gun_88"] = new("gun_tank_near", "gun_tank_far", SoundCategory.Weapons, -3f, RefMetres: 12f, MaxVoices: 3),
    };

    /// <summary>A rocket's motor in flight (moves along its path).</summary>
    public static readonly SoundDef RocketFlight = new("rocket_flight", null, SoundCategory.Weapons, -16f, PitchJitter: 0.05f, MaxVoices: 4, Loop: true);

    static SoundDef Blast(string near, string? far, float db, float refMetres = 15f, int voices = 6) =>
        new(near, far, SoundCategory.Explosions, db, refMetres, PitchJitter: 0.05f, GainJitterDb: 1f, MaxVoices: voices);

    /// <summary>Munition id -> its blast (surface burst; see <see cref="BlastFor"/> for fuzes and surfaces).</summary>
    public static readonly IReadOnlyDictionary<string, SoundDef> Munitions = new Dictionary<string, SoundDef>
    {
        ["howitzer_155_he"] = Blast("exp_155_near", "exp_155_far", 0f, 18f),
        ["mortar_81_he"] = Blast("exp_81_near", "exp_81_far", -7f),
        ["tank_125_he"] = Blast("exp_tankhe_near", "exp_155_far", -3f),
        ["tank_125_apfsds"] = Blast("exp_30mm_hit", "exp_81_far", -10f),
        ["autocannon_30_he"] = Blast("exp_30mm_hit", "exp_81_far", -15f, 10f, 4),
        ["rpg_pg7"] = Blast("exp_81_near", "exp_81_far", -8f),
        ["grenade_m67"] = Blast("exp_grenade_near", "exp_81_far", -10f, 10f),
        ["mine_at"] = Blast("exp_mine_near", "exp_155_far", -1f, 18f),
        ["smoke_81"] = Blast("smoke_pop", null, -20f),
        ["smoke_grenade"] = Blast("smoke_pop", null, -24f),
        ["ammo_cookoff"] = Blast("cookoff_secondary", "exp_81_far", -4f),
        // 1944 rows (same sounds by size until period recordings exist).
        ["howitzer_105_he"] = Blast("exp_155_near", "exp_155_far", -3f, 16f),
        ["mortar_60_he"] = Blast("exp_81_near", "exp_81_far", -10f),
        ["gun_75_he"] = Blast("exp_tankhe_near", "exp_155_far", -5f),
        ["gun_88_he"] = Blast("exp_tankhe_near", "exp_155_far", -4f),
        ["stielhandgranate"] = Blast("exp_grenade_near", "exp_81_far", -10f, 10f),
        ["grenade_mk2"] = Blast("exp_grenade_near", "exp_81_far", -10f, 10f),
    };

    public static readonly SoundDef Airburst155 = Blast("exp_airburst_near", "exp_airburst_far", -1f, 25f);
    public static readonly SoundDef Delay155 = Blast("exp_delay_near", "exp_155_far", -2f, 18f);
    public static readonly SoundDef RpgOnHull = Blast("exp_rpg_hull", "exp_81_far", -7f);
    public static readonly SoundDef SnowBurst = new("snow_whumpf", null, SoundCategory.Debris, -18f);
    public static readonly SoundDef DebrisEarth = new("debris_earth", null, SoundCategory.Debris, -16f, RefMetres: 8f, MaxVoices: 5);
    public static readonly SoundDef DebrisMetal = new("debris_metal", null, SoundCategory.Debris, -16f, RefMetres: 8f, MaxVoices: 4);
    public static readonly SoundDef Strike = new("strike_snow", null, SoundCategory.Debris, -26f, RefMetres: 4f, PitchJitter: 0.1f, MaxVoices: 4);
    public static readonly SoundDef ClipPing = new("clip_ping", null, SoundCategory.Weapons, -24f, RefMetres: 4f, MaxVoices: 2);

    // Fire and the burning vehicle's ammunition (task 8b retimes the cook-off from footage).
    public static readonly SoundDef Fire = new("fire", null, SoundCategory.Fire, -10f, RefMetres: 8f, PitchJitter: 0.03f, MaxVoices: 4, Loop: true);
    public static readonly SoundDef CookoffPop = new("cookoff_pop", null, SoundCategory.Fire, -12f, RefMetres: 10f, PitchJitter: 0.12f, GainJitterDb: 3f, MaxVoices: 4);
    public static readonly SoundDef CookoffCrackle = new("cookoff_crackle", null, SoundCategory.Fire, -20f, RefMetres: 8f, PitchJitter: 0.15f, GainJitterDb: 4f, MaxVoices: 4);
    public static readonly SoundDef CookoffSecondary = Blast("cookoff_secondary", "exp_81_far", -4f, 15f, 2);
    public static readonly SoundDef SmokeHiss = new("smoke_hiss", null, SoundCategory.Fire, -26f, RefMetres: 5f, MaxVoices: 2, Loop: true);

    /// <summary>Vehicle name (or kind before a dot / digit suffix) -> engine and running gear.</summary>
    public static readonly IReadOnlyDictionary<string, VehicleSound> Vehicles = new Dictionary<string, VehicleSound>
    {
        ["tank"] = new(new("engine_tank", null, SoundCategory.Vehicles, -12f, 12f, 0.01f, 0f, 4, Loop: true),
            new("tracks", null, SoundCategory.Vehicles, -12f, 10f, 0.02f, 0f, 4, Loop: true), TopSpeed: 6f),
        ["carrier"] = new(new("engine_truck", null, SoundCategory.Vehicles, -14f, 10f, 0.01f, 0f, 4, Loop: true),
            new("tyres_snow", null, SoundCategory.Vehicles, -18f, 8f, 0.02f, 0f, 4, Loop: true), TopSpeed: 8f),
        ["truck"] = new(new("engine_truck", null, SoundCategory.Vehicles, -14f, 10f, 0.01f, 0f, 4, Loop: true),
            new("tyres_snow", null, SoundCategory.Vehicles, -18f, 8f, 0.02f, 0f, 4, Loop: true), TopSpeed: 10f),
    };

    public static readonly SoundDef Wind = new("wind", null, SoundCategory.Ambience, -14f, PitchJitter: 0f, GainJitterDb: 0f, MaxVoices: 2, Loop: true);
    public static readonly SoundDef Step = new("step_snow", null, SoundCategory.Footsteps, -24f, RefMetres: 3f, PitchJitter: 0.08f, GainJitterDb: 2.5f, MaxVoices: 6);
    public static readonly SoundDef Crawl = new("crawl_snow", null, SoundCategory.Footsteps, -28f, RefMetres: 3f, PitchJitter: 0.08f, MaxVoices: 3);

    /// <summary>The blast of an impact: fuze and surface pick a variant of the munition's sound.</summary>
    public static SoundDef? BlastFor(string munition, Scene.Fuze fuze, Scene.Surface surface)
    {
        if (surface == Scene.Surface.VehicleHull && munition == "rpg_pg7")
            return RpgOnHull;
        if (munition is "howitzer_155_he" or "howitzer_105_he")
        {
            if (fuze == Scene.Fuze.Airburst) return Airburst155;
            if (fuze == Scene.Fuze.Delay) return Delay155;
        }
        return Munitions.GetValueOrDefault(munition);
    }

    public static VehicleSound? VehicleFor(string name)
    {
        if (Vehicles.TryGetValue(name, out var v))
            return v;
        var kind = name.Split('.', '_')[0].TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        return Vehicles.GetValueOrDefault(kind);
    }

    /// <summary>Every bank group the table refers to (the bank must have them all).</summary>
    public static IEnumerable<string> Groups()
    {
        IEnumerable<SoundDef> defs = Weapons.Values.Select(w => w.Shot).Concat(Launchers.Values).Concat(Munitions.Values)
            .Concat(Vehicles.Values.SelectMany(v => new[] { v.Engine, v.Gear }))
            .Concat([RocketFlight, Airburst155, Delay155, RpgOnHull, SnowBurst, DebrisEarth, DebrisMetal, Strike, ClipPing, Fire,
                CookoffPop, CookoffCrackle, CookoffSecondary, SmokeHiss, Wind, Step, Crawl]);
        return defs.SelectMany(d => d.Far is null ? [d.Near] : new[] { d.Near, d.Far }).Distinct();
    }
}
