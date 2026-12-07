using System.Numerics;
using Dirtside.Audio;
using Dirtside.Scene;

namespace Dirtside.Tests;

public class AudioTests
{
    static readonly Func<float, Func<float, float, float>> Flat = _ => (_, _) => 0f;
    static readonly Listener Origin = new(Vector3.Zero, Vector3.UnitZ, 0f);

    /// <summary>A bank where every group the table names is a short click (sample 0 = 1, then silence) of the given
    /// length, so start times can be read exactly from the output.</summary>
    static SoundBank ClickBank(float seconds = 0.5f)
    {
        var s = new float[(int)(seconds * SoundBank.Rate)];
        s[0] = 1f;
        for (var i = 1; i < 64; i++)
            s[i] = 0.5f;
        return new SoundBank(SoundTable.Groups().ToDictionary(g => g, _ => new[] { s }));
    }

    static TimelineEvent Shell(float t, string munition, float x = 0f, float z = 0f, Fuze fuze = Fuze.PointDetonating,
        Surface surface = Surface.SnowOverSoil) =>
        new(t, EventKind.ShellImpact, new Vector3(x, 0f, z), Vector3.Zero, 1f, 7) { Munition = munition, Fuze = fuze, Surface = surface };

    static float[] Render(Mixer m, float seconds, Listener l, float rate = 1f)
    {
        var blocks = (int)MathF.Ceiling(seconds * Mixer.Rate / Mixer.Block);
        var o = new float[blocks * Mixer.Block * 2];
        for (var b = 0; b < blocks; b++)
            m.Render(o.AsSpan(b * Mixer.Block * 2, Mixer.Block * 2), rate, l);
        return o;
    }

    static int FirstSound(float[] stereo, float threshold = 1e-4f)
    {
        for (var i = 0; i < stereo.Length; i += 2)
            if (MathF.Abs(stereo[i]) > threshold || MathF.Abs(stereo[i + 1]) > threshold)
                return i / 2;
        return -1;
    }

    // ------------------------------------------------------------------------------------------------ schedule

    [Fact]
    public void Each_munition_fuze_and_surface_gets_its_own_blast_and_debris()
    {
        var timeline = new Timeline([
            Shell(1f, "howitzer_155_he"), Shell(2f, "mortar_81_he"), Shell(3f, "howitzer_155_he", fuze: Fuze.Airburst),
            Shell(4f, "howitzer_155_he", fuze: Fuze.Delay), Shell(5f, "rpg_pg7", surface: Surface.VehicleHull),
            Shell(6f, "grenade_m67"), Shell(7f, "mine_at", fuze: Fuze.Delay),
        ], 0f, 20f);
        var cues = SoundSchedule.Build(timeline, Flat);
        Cue At(float t) => cues.Single(c => c.Time == t);
        Assert.Equal("exp_155_near", At(1f).Def.Near);
        Assert.Equal("exp_155_far", At(1f).Def.Far);
        Assert.Equal("exp_81_near", At(2f).Def.Near);
        Assert.True(At(1f).Def.LevelDb >= At(2f).Def.LevelDb + 5f, "155 mm must be clearly louder than 81 mm");
        Assert.Equal(SoundTable.Airburst155, At(3f).Def);
        Assert.Equal(SoundTable.Delay155, At(4f).Def);
        Assert.Equal(SoundTable.RpgOnHull, At(5f).Def);
        Assert.Equal("exp_grenade_near", At(6f).Def.Near);
        Assert.Equal("exp_mine_near", cues.First(c => c.Time == 7f).Def.Near);
        // Debris falls after ground bursts, metal after the hull hit, nothing after an airburst.
        Assert.Contains(cues, c => c.Def == SoundTable.DebrisEarth && MathF.Abs(c.Time - 1.75f) < 1e-4f);
        Assert.Contains(cues, c => c.Def == SoundTable.DebrisMetal && MathF.Abs(c.Time - 5.25f) < 1e-4f);
        Assert.DoesNotContain(cues, c => c.Def.Category == SoundCategory.Debris && c.Time > 3f && c.Time < 3.9f);
    }

    [Fact]
    public void Shots_tank_gun_rockets_and_a_burning_vehicle_follow_the_timeline()
    {
        var shots = Enumerable.Range(0, 16).Select(i =>
            new TimelineEvent(1f + 0.3f * i, EventKind.GunMuzzle, new Vector3(0f, 1.2f, 0f), Vector3.UnitX, 1f, 100 + i)
            { Weapon = "m1_garand", Name = "rifleman" });
        var timeline = new Timeline(shots.Concat([
            new TimelineEvent(8f, EventKind.TankFire, new Vector3(5f, 1.9f, 0f), Vector3.UnitX, 1f, 1) { Munition = "tank_125_he" },
            new TimelineEvent(9f, EventKind.RocketLaunch, new Vector3(-5f, 0.9f, 0f), Vector3.UnitX, 1f, 2) { Munition = "rpg_pg7" },
            new TimelineEvent(10f, EventKind.VehicleKill, new Vector3(20f, 0.8f, 0f), Vector3.Zero, 1f, 3) { Munition = "fuel_fire" },
        ]), 0f, 30f);
        var cues = SoundSchedule.Build(timeline, Flat, gunStrikes: false);
        Assert.Equal(16, cues.Count(c => c.Label == "m1_garand shot"));
        Assert.Equal(2, cues.Count(c => c.Def == SoundTable.ClipPing)); // after rounds 8 and 16
        Assert.Contains(cues, c => c.Time == 8f && c.Def.Near == "gun_tank_near");
        Assert.Contains(cues, c => c.Time == 9f && c.Def.Near == "rocket_launch");
        var flight = Assert.Single(cues, c => c.Def == SoundTable.RocketFlight);
        Assert.True(flight.Time > 9f && flight.Until > flight.Time && flight.Control is not null);
        var fire = Assert.Single(cues, c => c.Def == SoundTable.Fire);
        Assert.Equal(10f, fire.Time);
        Assert.Equal(SoundSchedule.FireGrowSeconds, fire.FadeIn);
        // Every scripted cook-off burst is there at its time; the biggest is the secondary blast.
        foreach (var (after, size) in Impacts.Cookoffs)
            Assert.Contains(cues, c => MathF.Abs(c.Time - (10f + after)) < 1e-4f && c.Def.Category is SoundCategory.Fire or SoundCategory.Explosions);
        Assert.Single(cues, c => c.Def == SoundTable.CookoffSecondary);
        Assert.Contains(cues, c => c.Label == "round cooking off");
        // The schedule is a pure function of the timeline.
        Assert.Equal(cues.Select(c => (c.Time, c.Label, c.Seed)), SoundSchedule.Build(timeline, Flat, gunStrikes: false).Select(c => (c.Time, c.Label, c.Seed)));
    }

    [Fact]
    public void The_look_test_timeline_sounds_every_kind_of_event()
    {
        var timeline = Timeline.Default();
        var cues = SoundSchedule.Build(timeline, Flat);
        foreach (var e in timeline.Events.Where(e => e.Kind is EventKind.ShellImpact or EventKind.TankFire or EventKind.RocketLaunch or EventKind.VehicleKill or EventKind.SmokeGrenade))
            Assert.Contains(cues, c => c.Time == e.Time);
        Assert.Contains(cues, c => c.Time == 21.2f && c.Def.Near == "exp_155_near");
        Assert.Equal(2, cues.Count(c => c.Def == SoundTable.Wind && c.Persistent));
    }

    // ------------------------------------------------------------------------------------------------ space

    [Fact]
    public void Distance_gives_delay_falloff_low_pass_and_far_version()
    {
        Assert.Equal(1f, Spatial.Delay(343f), 3);
        Assert.Equal(0f, Spatial.Delay(0f));
        Assert.Equal(1f, Spatial.Falloff(5f, 10f));
        Assert.Equal(0.5f, Spatial.Falloff(20f, 10f), 4);
        Assert.Equal(0.1f, Spatial.Falloff(100f, 10f), 4);
        Assert.True(Spatial.CutoffHz(10f) >= 19000f);
        Assert.True(Spatial.CutoffHz(300f) < Spatial.CutoffHz(100f) && Spatial.CutoffHz(100f) < Spatial.CutoffHz(30f));
        Assert.Equal(0f, Spatial.FarWeight(Spatial.NearEnd));
        Assert.Equal(1f, Spatial.FarWeight(Spatial.FarFull));
        var (l, r) = Spatial.PanGains(Spatial.Pan(Origin, new Vector3(0f, 0f, 30f)));
        Assert.True(r > 0.9f && l < 0.45f, $"a source to the right pans right ({l}, {r})");
        var (l0, r0) = Spatial.PanGains(0f);
        Assert.Equal(1f, l0 * l0 + r0 * r0, 4); // constant power
    }

    [Fact]
    public void A_blast_is_heard_when_its_sound_arrives_and_quieter_further_away()
    {
        var bank = ClickBank();
        var near = new Cue(SoundTable.Munitions["howitzer_155_he"], 0.1f, new Vector3(17.15f, 0f, 0f), 1, "near");
        var far = near with { Position = new Vector3(171.5f, 0f, 0f) };
        var m1 = new Mixer(bank, [near]);
        m1.Seek(0f, Origin);
        var a = Render(m1, 1f, Origin);
        var m2 = new Mixer(bank, [far]);
        m2.Seek(0f, Origin);
        var b = Render(m2, 1f, Origin);
        // 0.1 s + 17.15 m / 343 m/s = 0.15 s; 0.1 s + 0.5 s = 0.6 s (plus the limiter's 2 ms look-ahead).
        Assert.InRange(FirstSound(a), (int)(0.15f * Mixer.Rate) + Limiter.Lookahead - 2, (int)(0.15f * Mixer.Rate) + Limiter.Lookahead + 2);
        Assert.InRange(FirstSound(b), (int)(0.6f * Mixer.Rate) + Limiter.Lookahead - 2, (int)(0.6f * Mixer.Rate) + Limiter.Lookahead + 2);
        Assert.True(a.Max(MathF.Abs) > 3f * b.Max(MathF.Abs), "ten times further must be much quieter");
    }

    // ------------------------------------------------------------------------------------------------ voices

    [Fact]
    public void The_voice_limit_holds_per_group_and_overall()
    {
        var bank = ClickBank(2f);
        var def = SoundTable.Weapons["rifle_a"].Shot;
        var cues = Enumerable.Range(0, 30).Select(i => new Cue(def, 0.01f, new Vector3(5f + i, 0f, 0f), i, $"shot {i}")).ToList();
        var m = new Mixer(bank, cues);
        m.Seek(0f, Origin);
        Render(m, 0.2f, Origin); // the furthest (34 m) arrives at 0.11 s
        Assert.Equal(def.MaxVoices, m.ActiveVoices);
        Assert.True(m.Stats.Stolen + m.Stats.Dropped == 30 - def.MaxVoices);
        // The nearest (loudest) shots are the ones left playing.
        Assert.All(m.Playing, p => Assert.True(int.Parse(p.Label.Split(' ')[1]) < 12, $"{p.Label} should have given way"));

        var many = Enumerable.Range(0, 200).Select(i =>
            new Cue(SoundTable.Munitions["mortar_81_he"] with { MaxVoices = 1000 }, 0.01f, new Vector3(5f, 0f, i), i, $"b {i}")).ToList();
        var m2 = new Mixer(bank, many);
        m2.Seek(0f, Origin);
        Render(m2, 0.2f, Origin);
        Assert.Equal(Mixer.MaxVoices, m2.ActiveVoices);
    }

    [Fact]
    public void A_cut_restarts_cleanly_with_nothing_doubled_and_pause_freezes()
    {
        var bank = ClickBank(3f);
        var cues = new List<Cue>
        {
            new(SoundTable.Munitions["howitzer_155_he"], 1f, new Vector3(10f, 0f, 0f), 1, "blast"),
            new(SoundTable.Fire, 0.5f, new Vector3(5f, 0f, 0f), 2, "fire") { Until = 20f },
            new(SoundTable.Wind, 0f, Vector3.Zero, 3, "wind") { Positional = false, Persistent = true },
        };
        var m = new Mixer(bank, cues);
        m.Seek(0f, Origin);
        Render(m, 2f, Origin);
        Assert.Equal(3, m.Playing.Count());
        // Replay: back to 0 three times; the fire and the blast stop, the wind carries on; never two of anything.
        for (var k = 0; k < 3; k++)
        {
            m.Seek(0f, Origin);
            Render(m, 0.02f, Origin);
            Assert.Equal(["wind"], m.Playing.Select(p => p.Label));
        }
        // A jump into the middle starts what sounds there part-way, once each.
        m.Seek(1.5f, Origin);
        Render(m, 0.02f, Origin);
        Assert.Equal(["blast", "fire", "wind"], m.Playing.Select(p => p.Label).Order());
        Assert.Equal(m.Playing.Count(), m.Playing.Select(p => p.Cue).Distinct().Count());
        // Pause: silent after one block, time frozen, the same voices still there when it resumes.
        var before = m.SceneTime;
        var paused = Render(m, 0.2f, Origin, rate: 0f);
        Assert.Equal(before, m.SceneTime);
        Assert.All(paused.Skip((Mixer.Block + Limiter.Lookahead) * 2), x => Assert.Equal(0f, x));
        Assert.Equal(3, m.Playing.Count());
        Render(m, 0.1f, Origin, rate: 2f); // double speed: scene time moves twice as fast
        Assert.InRange(m.SceneTime - before, 0.19f, 0.22f);
    }

    [Fact]
    public void A_stale_clock_freezes_the_sound_instead_of_restarting_it()
    {
        // The window stops posting (minimised, a title-bar drag, a hitch): the last post said "playing at 1x".
        var mixerTime = 5f + LiveAudio.Latency;
        var seeks = 0;
        const float block = Mixer.Block / (float)Mixer.Rate;
        for (var since = 0f; since < 3f; since += block)
        {
            var (seekTo, rate) = LiveAudio.Follow(mixerTime, 5f, 1f, newEpoch: false, since);
            if (seekTo is { } t) { seeks++; mixerTime = t; }
            mixerTime += rate * block;
        }
        Assert.Equal(0, seeks);
        Assert.InRange(mixerTime - (5f + LiveAudio.Latency), 0f, LiveAudio.StaleSeconds * 1.1f);
        Assert.Equal((null, 0f), LiveAudio.Follow(mixerTime, 5f, 1f, false, 1f));
        // The window comes back with the scene where it was: the sound carries on from there, no seek, no burst.
        var (again, resumed) = LiveAudio.Follow(mixerTime, 5f, 1f, false, 0f);
        Assert.Null(again);
        Assert.True(resumed > 0.9f);
        // A cut still seeks, a live clock that drifted far still re-seeks, and pause never seeks.
        Assert.NotNull(LiveAudio.Follow(mixerTime, 12f, 1f, true, 0.5f).SeekTo);
        Assert.NotNull(LiveAudio.Follow(mixerTime, 12f, 1f, false, 0f).SeekTo);
        Assert.Null(LiveAudio.Follow(mixerTime, 12f, 0f, false, 0f).SeekTo);
    }

    [Fact]
    public void Loops_are_never_stolen_and_a_silent_one_comes_back()
    {
        var bank = ClickBank(2f);
        var moving = 1f; // the vehicle stands still until 1 s
        var gear = new Cue(SoundTable.Vehicles["tank"].Gear, 0f, new Vector3(30f, 0f, 0f), 1, "tracks")
        {
            Control = t => new CueControl(new Vector3(30f, 0f, 0f), t < moving ? 0f : 1f, 1f),
        };
        var fires = Enumerable.Range(0, 30).Select(i => new Cue(SoundTable.Fire, 0f, new Vector3(40f + i, 0f, 0f), 10 + i, $"fire {i}")).ToList();
        var blasts = Enumerable.Range(0, 200).Select(i =>
            new Cue(SoundTable.Munitions["mortar_81_he"] with { MaxVoices = 1000 }, 0.2f + i * 0.002f, new Vector3(3f, 0f, i * 0.1f), 100 + i, $"b {i}"));
        var m = new Mixer(bank, fires.Append(gear).Concat(blasts));
        m.Seek(0f, Origin);
        Render(m, 1.5f, Origin);
        var playing = m.Playing.Select(p => p.Label).ToList();
        Assert.Contains("tracks", playing);
        Assert.Equal(30, playing.Count(l => l.StartsWith("fire", StringComparison.Ordinal)));
        Assert.Equal(Mixer.MaxVoices, playing.Count(l => l.StartsWith("b ", StringComparison.Ordinal)));
        // Only the tracks, now moving: it is heard.
        var solo = new Mixer(bank, [gear with { Control = t => new CueControl(new Vector3(30f, 0f, 0f), t < 0.5f ? 0f : 1f, 1f) }]);
        solo.Seek(0f, Origin);
        var quiet = Render(solo, 0.45f, Origin);
        var heard = Render(solo, 2f, Origin); // the click loop comes round again at 2 s
        Assert.True(quiet.Max(MathF.Abs) < 1e-6f && heard.Max(MathF.Abs) > 1e-3f);
    }

    [Fact]
    public void Launch_volume_and_mute_are_never_saved_by_the_keys()
    {
        var saved = new AudioSettings(0.5f, false);
        // Launched with --volume 100: the volume keys change this run only.
        Assert.Equal(0.5f, AudioSettings.AfterKey(saved, launchMute: false, launchVolume: true, volume: 0.9f).Volume);
        Assert.True(AudioSettings.AfterKey(saved, false, true, muted: true).Muted);
        // Launched with --mute: M does not save.
        Assert.False(AudioSettings.AfterKey(saved, true, false, muted: false).Muted);
        // A plain run saves what the player sets.
        Assert.Equal(0.6f, AudioSettings.AfterKey(saved, false, false, volume: 0.6f).Volume);
        var path = Path.Combine(Path.GetTempPath(), $"wl-audio-{Guid.NewGuid():N}.txt");
        try
        {
            new AudioSettings(0.3f, true).Save(path);
            Assert.Equal(new AudioSettings(0.3f, true), AudioSettings.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("--focus", "a,b,c")]
    [InlineData("--focus", "1,2")]
    [InlineData("--volume", "150")]
    [InlineData("--from", "soon")]
    public void Bad_mix_options_give_a_clear_message(string flag, string value) =>
        Assert.Throws<ArgumentException>(() => AudioRun.ParseMix(["--audio-mix", "x.wav", flag, value]));

    // ------------------------------------------------------------------------------------------------ master

    [Fact]
    public void The_limiter_keeps_stacked_blasts_under_the_ceiling()
    {
        var limiter = new Limiter(Mixer.CeilingDb);
        var s = new float[48000 * 2];
        var r = new SeededRandom(5);
        for (var i = 0; i < s.Length; i++)
            s[i] = (i / 2 % 4800 < 200 ? 4f : 0.05f) * r.Signed();
        limiter.Process(s);
        var ceiling = Db.ToGain(Mixer.CeilingDb);
        Assert.True(s.Max(MathF.Abs) <= ceiling * 1.001f, $"peak {s.Max(MathF.Abs)} over {ceiling}");
        Assert.True(limiter.MinGain < 0.2f);
    }

    [Fact]
    public void The_offline_mix_is_deterministic()
    {
        var bank = ClickBank(1f);
        var timeline = new Timeline([Shell(0.2f, "howitzer_155_he", 30f, 5f), Shell(0.4f, "mortar_81_he", -20f, 3f),
            new TimelineEvent(0.5f, EventKind.VehicleKill, new Vector3(10f, 0.8f, 0f), Vector3.Zero, 1f, 3) { Munition = "fuel_fire" }], 0f, 20f);
        var cues = SoundSchedule.Build(timeline, Flat);
        var a = OfflineMix.Render(bank, cues, _ => Origin, 0f, 3f).Sound.Samples;
        var b = OfflineMix.Render(bank, cues, _ => Origin, 0f, 3f).Sound.Samples;
        Assert.Equal(a, b);
        Assert.Equal(3 * Mixer.Rate * 2, a.Length);
        Assert.True(a.Max(MathF.Abs) > 0f);
        // A different range starts where it is asked (sample 0 = its start) and repeats too.
        var c = OfflineMix.Render(bank, cues, _ => Origin, 1f, 2f).Sound.Samples;
        Assert.Equal(c, OfflineMix.Render(bank, cues, _ => Origin, 1f, 2f).Sound.Samples);
    }

    [Fact]
    public void The_shipped_bank_has_every_sound_the_table_names()
    {
        var bank = SoundBank.Load();
        foreach (var g in SoundTable.Groups())
            Assert.True(bank.Variants(g) > 0, $"no sound for {g}");
        foreach (var g in bank.Groups)
            for (var v = 0; v < bank.Variants(g); v++)
            {
                // One-shots peak at -1 dBFS; loops sit at -18 dBFS RMS with the peak at most -1 dBFS.
                var s = bank.Get(g, v);
                var peak = SoundBuild.Peak(s);
                Assert.True(peak <= 0.892f && (MathF.Abs(peak - 0.891f) < 0.002f || MathF.Abs(SoundBuild.Rms(s) - 0.126f) < 0.01f),
                    $"{g} {v} is not normalised (peak {peak}, rms {SoundBuild.Rms(s)})");
            }
    }

    // ------------------------------------------------------------------------------------------------ Build 4: data, bags, loops, music

    static string AudioJson()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "data", "audio.json")))
                return Path.Combine(d.FullName, "data", "audio.json");
        throw new FileNotFoundException("data/audio.json");
    }

    [Fact]
    public void Audio_json_loads_and_a_bad_one_says_what_is_wrong_and_where()
    {
        var path = AudioJson();
        var d = AudioData.Load(path);
        Assert.Contains("rifle", d.Sounds.Keys);
        Assert.Equal(3, d.Music.Calm.Length);
        Assert.Equal(-1f, Assert.Single(d.Music.Battle).TrimDb);
        Assert.Equal(-14f, d.Music.MusicDb);
        Assert.Equal(d.Music.MusicDb, d.Categories[SoundCategory.Music].Db); // one number for the music's level
        Assert.Equal(5f, d.Music.FightingWithin);
        // Every fallback a live sound names is in the shipped bank (today's sound plays until real takes come).
        var bank = SoundBank.Load();
        foreach (var s in d.Sounds.Values)
            if (s.Fallback is { } f)
                Assert.True(bank.Has(f), $"{s.Name}: fallback {f} is not in the bank");
        var text = File.ReadAllText(path);
        var e1 = Assert.Throws<Dirtside.Assets.AssetException>(() => AudioData.Read("{ not json", "bad.json"));
        Assert.Contains("bad.json", e1.Message);
        Assert.Contains("not valid JSON", e1.Message);
        var e2 = Assert.Throws<Dirtside.Assets.AssetException>(() => AudioData.Read(text.Replace("\"musicDb\": -14", "\"musicDb\": \"loud\""), "mine.json"));
        Assert.Contains("music", e2.Message);
        Assert.Contains("musicDb", e2.Message);
        var e3 = Assert.Throws<Dirtside.Assets.AssetException>(() => AudioData.Read(text.Replace("\"cat\": \"weapons\"", "\"cat\": \"noise\""), "mine.json"));
        Assert.Contains("noise", e3.Message);
    }

    [Fact]
    public void The_shuffle_bag_never_repeats_the_last_two_over_ten_thousand_picks()
    {
        foreach (var takes in new[] { 2, 3, 4, 6 })
        {
            var bag = new ShuffleBag();
            var random = new Random(takes);
            int last1 = -1, last2 = -1;
            var seen = new int[takes];
            for (var i = 0; i < 10_000; i++)
            {
                var pick = bag.Next(takes, 2, random);
                Assert.InRange(pick, 0, takes - 1);
                Assert.NotEqual(last1, pick);
                if (takes > 2)
                    Assert.NotEqual(last2, pick);
                (last2, last1) = (last1, pick);
                seen[pick]++;
            }
            Assert.All(seen, n => Assert.True(n > 10_000 / takes / 3, $"{takes} takes: {string.Join(",", seen)}"));
        }
    }

    [Fact]
    public void The_ogg_reader_says_when_a_song_is_missing_or_damaged_and_never_crashes()
    {
        Assert.Null(OggSong.Open(Path.Combine(Path.GetTempPath(), "no such song.ogg"), out var missing));
        Assert.Contains("missing", missing);
        var junk = Path.Combine(Path.GetTempPath(), $"dirtside junk {Environment.ProcessId}.ogg");
        File.WriteAllBytes(junk, Enumerable.Range(0, 5000).Select(i => (byte)(i * 37)).ToArray());
        try
        {
            Assert.Null(OggSong.Open(junk, out var bad));
            Assert.Contains("could not be read", bad);
        }
        finally { File.Delete(junk); }
        // A real song streams a block at a time.
        var folder = Dirtside.Assets.AssetFolder.Find();
        using (var song = OggSong.Open(Path.Combine(folder, AudioData.Current.Music.Calm[0].File), out var why))
        {
            Assert.True(song is not null, why);
            Assert.Equal(2, song.Channels);
            Assert.True(song.Seconds > 60);
            var block = new float[Mixer.Block * 2];
            var loudest = 0f;
            for (var b = 0; b < 400; b++)
            {
                Assert.Equal(Mixer.Block, song.Read(block, Mixer.Block));
                loudest = MathF.Max(loudest, block.Max(MathF.Abs));
            }
            Assert.True(loudest > 1e-3f);
        }
        // A player whose songs are all missing plays silence and says so.
        using var player = new MusicPlayer(AudioData.Current.Music, Path.GetTempPath());
        var mix = new float[Mixer.Block * 2];
        for (var b = 0; b < 50; b++)
        {
            player.Render(mix, muted: false, duckDb: 0);
            player.Settle(); // v0.1.2 (app): songs open on another thread
        }
        Assert.True(mix.All(x => x == 0f));
        Assert.Equal(4, player.Problems.Count);
    }

    [Fact]
    public void The_playlist_goes_to_battle_on_the_quiet_signal_and_back_to_calm()
    {
        var songs = new[] { new Song("a", "a.ogg", 0), new Song("b", "b.ogg", 0), new Song("c", "c.ogg", 0) };
        var list = new Playlist(new MusicData(songs, [new Song("war", "w.ogg", -1)], Fade: 6, CalmAfter: 30, MusicDb: -14, MenuDb: -18, DuckDb: -3, SilenceBetween: 0));
        const float dt = 0.1f, length = 60;
        var left = 0f;
        var started = new List<(Playlist.Mood, int)>();
        void Run(float seconds, bool fighting, bool menu = false)
        {
            for (var t = 0f; t < seconds; t += dt)
            {
                left -= dt;
                if (list.Step(dt, fighting, menu, left) is { } c) { started.Add((c.Mood, c.Song)); left = length; }
            }
        }
        Run(10, false);
        Assert.Equal([(Playlist.Mood.Calm, 0)], started);
        Run(1, true); // fighting: the battle song at once
        Assert.Equal((Playlist.Mood.Battle, 0), started[^1]);
        Run(100, true); // a battle song that ends mid-fight cross-fades into its own start
        Assert.True(started.Count(s => s == (Playlist.Mood.Battle, 0)) >= 2);
        Assert.DoesNotContain(started.Skip(1), s => s.Item1 == Playlist.Mood.Calm);
        var n = started.Count;
        Run(25, false); // quiet, but not long enough
        Assert.Equal(Playlist.Mood.Battle, list.Now);
        Run(6, false); // 30 s of quiet: calm again, the next calm song in turn
        Assert.Equal((Playlist.Mood.Calm, 1), started.Skip(n).First(x => x.Item1 == Playlist.Mood.Calm));
        Assert.Equal(Playlist.Mood.Calm, list.Now);
        Run(130, false); // calm songs in turn, cross-fading
        Assert.Contains((Playlist.Mood.Calm, 2), started);
        Assert.Equal((Playlist.Mood.Calm, 0), started[^1]);
        Run(20, true, menu: true); // the main menu stays calm
        Assert.Equal(Playlist.Mood.Calm, list.Now);
        list.Bad(Playlist.Mood.Calm, 1); // a song that can't be played is skipped
        var afterBad = started.Count;
        Run(70, false);
        Assert.DoesNotContain((Playlist.Mood.Calm, 1), started.Skip(afterBad));
    }

    [Fact]
    public void Live_sounds_and_loops_by_handle_allocate_nothing_after_warm_up_and_a_big_blast_ducks()
    {
        var bank = ClickBank(0.3f);
        var m = new Mixer(bank, []) { Live = true };
        m.Seek(0f, Origin);
        var rifle = AudioData.Current.Sound("rifle");
        var blast = AudioData.Current.Sound("blast_155");
        var cue = new Cue(rifle, 0f, new Vector3(10f, 0f, 0f), 1, "shot");
        var engine = new Cue(SoundTable.Vehicles["truck"].Engine, 0f, new Vector3(20f, 0f, 0f), 2, "engine");
        var block = new float[Mixer.Block * 2];
        LoopHandle h = default;
        long before = 0;
        for (var tick = 0; tick < 400; tick++)
        {
            if (tick == 200)
                before = GC.GetAllocatedBytesForCurrentThread();
            if (tick % 100 == 0)
                h = m.StartLoop(engine);
            for (var k = 0; k < 9; k++)
            {
                cue.Def = k == 0 && tick % 50 == 0 ? blast : rifle;
                cue.Ducks = cue.Def == blast;
                cue.Time = m.SceneTime;
                cue.Position = new Vector3(5f + k, 0f, tick % 7);
                m.Add(cue);
            }
            m.MoveLoop(h, new Vector3(20f, 0f, tick * 0.1f), 0f, 1f + tick % 10 * 0.01f);
            if (tick % 100 == 90)
                m.StopLoop(h);
            for (var b = 0; b < 4; b++)
                m.Render(block, 1f, Origin);
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 1024, $"{allocated} bytes allocated in 200 ticks after warm-up");
        Assert.True(m.ActiveVoices <= Mixer.MaxVoices + 1);
        Assert.True(m.Sounding(h)); // stopped at tick 390: still fading
        for (var b = 0; b < 150; b++)
            m.Render(block, 1f, Origin);
        Assert.False(m.Sounding(h)); // stopped by handle, faded and gone
        Assert.True(m.Stats.Ducks > 0);
        m.DuckNow();
        m.Render(block, 1f, Origin);
        m.Render(block, 1f, Origin);
        Assert.True(m.DuckDb(0) < -1f && m.MusicDuckDb < -0.5f);
    }
}
