namespace Dirtside.Audio;

/// <summary>Mix categories: each has one level and its zoom curve in data/audio.json "categories".</summary>
public enum SoundCategory { Weapons, Explosions, Vehicles, Fire, Debris, Footsteps, Ambience, Bugs, Ui, Music, Aircraft }

/// <summary>v0.3.10: which of the mixer's limiters a sound goes through: the bursts (and the big guns' own blasts), the guns and aircraft, or all the rest.</summary>
public enum LimitGroup { Bursts, Guns, Rest }

/// <summary>
/// One sound: the bank group heard near (and the one heard far, crossfaded by distance), its category, its level at
/// <see cref="RefMetres"/> or closer (dB, before the category and master levels), its random pitch (+- semitones) and level
/// (+- dB), and how many copies may play at once. Read from data/audio.json (<see cref="AudioData"/>).
/// </summary>
public sealed record SoundDef(string Near, string? Far, SoundCategory Category, float LevelDb, float RefMetres = 10f,
    float PitchSemis = 0.68f, float GainJitterDb = 1.5f, int MaxVoices = 8, bool Loop = false)
{
    /// <summary>Its row name in audio.json.</summary>
    public string Name { get; init; } = Near;
    /// <summary>The bank group it plays: <see cref="Near"/>, or its <see cref="Fallback"/> until Near has takes (set by the bank, <see cref="SoundBank"/>).</summary>
    public string Group { get; set; } = Near;
    /// <summary>The far group it plays (<see cref="Far"/> or <see cref="FarFallback"/>), or null.</summary>
    public string? FarGroup { get; set; } = Far;
    /// <summary>True while it plays its fallback: its layers wait for its own takes too.</summary>
    public bool Standing { get; set; }
    /// <summary>Layers heard with <see cref="Near"/> (each take picked on its own): a blast's crack, body and falling dirt.</summary>
    public string[]? Layers { get; init; }
    /// <summary>v0.3.10: metres from the ears where the far take starts to replace the near one, and where it has fully (its own, else its category's, else "ears").</summary>
    public float NearEnd { get; init; } = 35f;
    public float FarFull { get; init; } = 140f;
    /// <summary>v0.3.10: the limiter it goes through (its own "limit", else its category's).</summary>
    public LimitGroup Limit { get; init; } = LimitGroup.Rest;
    /// <summary>v0.3.10: a recording of something going past, whole: it is started so that its loudest moment meets the moment the craft's nearest point is heard
    /// (<see cref="Mixer.Ride"/>). Its own rise, fall and change of pitch are in the recording, so it is only placed left and right, at the level of the nearest point.</summary>
    public bool Pass { get; init; }
    /// <summary>v0.3.10: an interface sound that must be heard over the battle (a call on the radio): everything but the bursts steps back a moment (data/audio.json "radio").</summary>
    public bool StepBack { get; init; }
    /// <summary>Priority: 0 never gives way (alarms, the interface), 1 big guns and blasts, 2 small arms, 3 bugs, 4 debris and foley (first to go).</summary>
    public int Class { get; init; } = 2;
    /// <summary>The bank group played until <see cref="Near"/> has real takes (today's sounds): automatic, per group.</summary>
    public string? Fallback { get; init; }
    public string? FarFallback { get; init; }
    /// <summary>Seconds before the event the sound starts (a shell's flight before it lands).</summary>
    public float Before { get; init; }
    /// <summary>Seconds after the event (the dirt falling after a blast).</summary>
    public float After { get; init; }
    /// <summary>Loops: semitones of pitch rise at full speed.</summary>
    public float PitchBySpeed { get; init; }
    /// <summary>Loops: seconds to fade away when stopped.</summary>
    public float FadeOut { get; init; } = 0.5f;
    /// <summary>v0.3.1 (plan 04, the owner: bug sounds too recurrent): the least seconds before this sound plays again near the same place (the merge reach,
    /// <see cref="AudioData.MergeMetres"/> or its share of the distance to the ears). 0: it never waits.</summary>
    public float Cooldown { get; init; }
    /// <summary>v0.3.1 (plan 04): seconds a take rests after it played before its group may pick it again. 0: only the shuffle bag's no-repeat.</summary>
    public float TakeCooldown { get; init; }
    /// <summary>v0.3.1 (plan 04): when every take still rests, play the one that has rested longest (true: deaths, the charge's warning) or nothing (false: chitter, hits).</summary>
    public bool MustPlay { get; init; }
}

/// <summary>A weapon's report: one round's sound (single shots or the short-tailed automatic version) and, for the M1
/// rifle, the clip's ping after the last round of each clip.</summary>
public sealed record WeaponSound(SoundDef Shot, int ClipPingEvery = 0);

/// <summary>A vehicle's engine and running gear (tracks or tyres): pitch and level follow its speed.</summary>
public sealed record VehicleSound(SoundDef Engine, SoundDef Gear, float TopSpeed);

/// <summary>
/// The film viewer's sounds and the mix's levels, keyed by the same ids as the rest of the scene: weapon ids
/// (<see cref="Scene.Weapons"/>), munition ids (<see cref="Scene.Munitions"/>) and vehicle names. Every number lives in
/// data/audio.json ("scene", "categories", "master"); this class only hands them out.
/// <para>Levels are relative: every bank file is normalised (one-shots -1 dBFS peak, loops -18 dBFS RMS) and the
/// balance lives only in the data. The master is set so a busy battle measures about -23 LUFS at the default volume (50%).</para>
/// </summary>
public static class SoundTable
{
    private static AudioData D => AudioData.Current;
    private static SceneSounds S => D.Scene;

    /// <summary>The whole mix before the volume setting.</summary>
    public static float MasterDb => D.MasterDb;
    public static float CategoryDb(SoundCategory c) => D.Categories[c].Db;
    public static float WideZoomDb(SoundCategory c) => D.Categories[c].WideZoomDb;
    public static bool Positional(SoundCategory c) => D.Categories[c].Positional;

    public static IReadOnlyDictionary<string, WeaponSound> Weapons => S.Weapons;
    public static IReadOnlyDictionary<string, SoundDef> Launchers => S.Launchers;
    public static SoundDef RocketFlight => S.RocketFlight;
    public static IReadOnlyDictionary<string, SoundDef> Munitions => S.Munitions;
    public static SoundDef Airburst155 => S.Airburst155;
    public static SoundDef Delay155 => S.Delay155;
    public static SoundDef RpgOnHull => S.RpgOnHull;
    public static SoundDef SnowBurst => S.SnowBurst;
    public static SoundDef DebrisEarth => S.DebrisEarth;
    public static SoundDef DebrisMetal => S.DebrisMetal;
    public static SoundDef Strike => S.Strike;
    public static SoundDef ClipPing => S.ClipPing;
    public static SoundDef Fire => S.Fire;
    public static SoundDef CookoffPop => S.CookoffPop;
    public static SoundDef CookoffCrackle => S.CookoffCrackle;
    public static SoundDef CookoffSecondary => S.CookoffSecondary;
    public static SoundDef SmokeHiss => S.SmokeHiss;
    public static IReadOnlyDictionary<string, VehicleSound> Vehicles => S.Vehicles;
    public static SoundDef Wind => S.Wind;
    public static SoundDef Step => S.Step;
    public static SoundDef Crawl => S.Crawl;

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

    /// <summary>Every scene sound.</summary>
    public static IEnumerable<SoundDef> SceneDefs() =>
        Weapons.Values.Select(w => w.Shot).Concat(Launchers.Values).Concat(Munitions.Values)
            .Concat(Vehicles.Values.SelectMany(v => new[] { v.Engine, v.Gear }))
            .Concat([RocketFlight, Airburst155, Delay155, RpgOnHull, SnowBurst, DebrisEarth, DebrisMetal, Strike, ClipPing, Fire,
                CookoffPop, CookoffCrackle, CookoffSecondary, SmokeHiss, Wind, Step, Crawl]);

    /// <summary>Every bank group the bank must have: the scene's groups, the live game's own takes (Build 4: every live sound has real
    /// takes, so a missing one is a broken bank; Build 5: except the sounds "waiting" for the owner's yes) and any fallback still named.</summary>
    public static IEnumerable<string> Groups()
    {
        var scene = SceneDefs().SelectMany(d => d.Far is null ? [d.Near] : new[] { d.Near, d.Far });
        var live = AudioData.Current.Sounds.Values.Where(d => !AudioData.Current.Waiting.Contains(d.Name)).SelectMany(d => new[] { d.Near, d.Far, d.Fallback, d.FarFallback }.Concat(d.Layers ?? [])).OfType<string>();
        return scene.Concat(live).Distinct();
    }
}
