using System.Text.Json;

namespace WinterLine.Audio;

/// <summary>
/// Builds the game's sound bank (assets/audio): real recordings sliced out of the staged downloads (firearms, snow
/// footsteps, fireworks bangs, a distant explosion) and everything else synthesised here from seeded noise and
/// oscillators (explosions by munition, guns, rockets, engines, tracks, fire, cook-off, wind, debris). Every file is
/// normalised: one-shots to -1 dBFS peak, loops to -18 dBFS RMS (peak at most -1 dBFS). The same command always writes
/// the same files.
/// <para>Staging (tools/audio/stage_sources.sh) converts the chosen raw downloads to mono 48 kHz float WAV in a folder
/// on E:; the raw packs are never read here directly. Sources and licences: assets/CREDITS.md.</para>
/// </summary>
public static class SoundBuild
{
    public const int Rate = 48000;
    const float OneShotPeakDb = -1f, LoopRmsDb = -18f;

    /// <summary>One bank file: the group it belongs to, where it came from, and whether it is a real recording.</summary>
    public sealed record Entry(string Group, string File, string Source, bool Recorded, bool Loop, float Seconds);

    public static int Run(string stage, string outDir)
    {
        Directory.CreateDirectory(outDir);
        foreach (var old in Directory.GetFiles(outDir, "*.wav"))
            File.Delete(old);
        var entries = new List<Entry>();
        var b = new Builder(stage, outDir, entries);
        b.All();
        var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(outDir, "bank.json"), json);
        var bytes = Directory.GetFiles(outDir, "*.wav").Sum(f => new FileInfo(f).Length);
        Console.WriteLine($"Sound bank: {entries.Count} files in {entries.Select(e => e.Group).Distinct().Count()} groups, " +
            $"{bytes / 1048576.0:F1} MB, {entries.Count(e => e.Recorded)} from recordings, {entries.Count(e => !e.Recorded)} made here -> {outDir}");
        return 0;
    }

    private sealed class Builder(string stage, string outDir, List<Entry> entries)
    {
        float[] Staged(string name) => Wav.Read(Path.Combine(stage, name + ".wav")).Samples;

        void Save(string group, float[] s, string source, bool recorded, bool loop = false)
        {
            if (loop) NormaliseLoop(s); else NormalisePeak(s);
            var n = entries.Count(e => e.Group == group);
            var file = $"{group}__{n}.wav";
            Wav.Write(Path.Combine(outDir, file), new PcmSound(Rate, 1, s));
            entries.Add(new Entry(group, file, source, recorded, loop, s.Length / (float)Rate));
        }

        public void All()
        {
            Guns();
            Explosions();
            Rockets();
            Vehicles();
            FireAndCookoff();
            Ambience();
        }

        // ------------------------------------------------------------------------------------------ guns (recorded)

        void Guns()
        {
            // name, near file, mid-distance file, source label
            (string Group, string Near, string Mid, string Label)[] guns =
            [
                ("shot_556", "ar15_near", "ar15_mid", "Free Firearm Sound Library: AR-15 (5.56x45)"),
                ("shot_762x39", "ak_near", "ak_mid", "Free Firearm Sound Library: AK-47 (7.62x39)"),
                ("shot_3006", "m1917_near", "m1917_mid", "Free Firearm Sound Library: Springfield 1917 (.30-06)"),
                ("shot_762r", "mosin_near", "mosin_mid", "Free Firearm Sound Library: Mosin Nagant (7.62x54R)"),
                ("shot_9mm", "cg45_near", "cg45_mid", "Free Firearm Sound Library: Carl Gustav M45 (9 mm)"),
                ("shot_45", "m1911_near", "m1911_mid", "Free Firearm Sound Library: Colt 1911 (.45)"),
            ];
            foreach (var (group, near, mid, label) in guns)
            {
                var nearShots = Slice(Staged(near), 0.85f).Take(4).ToList();
                var midShots = Slice(Staged(mid), 1.3f).Take(3).ToList();
                foreach (var s in nearShots)
                    Save(group + "_near", HighPass(s, 40f), label + ", near", true);
                // Automatic fire: the same shots with the tail cut short, so a burst does not smear into a wall of echoes.
                foreach (var s in nearShots)
                    Save(group + "_auto", FadeOut(HighPass(s, 40f), 0.24f, 0.08f), label + ", near, tail shortened", true);
                foreach (var s in midShots)
                    Save(group + "_far", Far(HighPass(s, 60f), 2600f, 0.5f), label + ", mid distance, low-passed with added echo", true);
            }
            // Heavy machine gun (12.7 mm class): the .30-06 shot slowed to 0.78 (lower, longer) with a synthesised chest thump.
            var heavy = Slice(Staged("m1917_near"), 0.9f).Take(3).ToList();
            var r = new SeededRandom(127);
            foreach (var s in heavy)
            {
                var slow = Resample(s, 0.78f);
                Mix(slow, Thump(0.25f, 95f, 55f, 0.05f, ref r), 0, Db.ToGain(-8f));
                Save("shot_50_near", slow, "made from the .30-06 recording (slowed) + synthesised thump", true);
                Save("shot_50_auto", FadeOut(slow.ToArray(), 0.3f, 0.08f), "made from the .30-06 recording (slowed), tail shortened", true);
            }
            foreach (var s in Slice(Staged("m1917_mid"), 1.3f).Take(2))
                Save("shot_50_far", Far(Resample(HighPass(s, 60f), 0.78f), 2000f, 0.6f), "made from the .30-06 mid-distance recording (slowed)", true);
            // The M1 rifle's empty-clip ping (made: three bright damped partials).
            for (var v = 0; v < 2; v++)
            {
                var s = new float[(int)(0.5f * Rate)];
                var rr = new SeededRandom((ulong)(900 + v));
                foreach (var (f, a, d) in new[] { (2850f, 1f, 0.22f), (4120f, 0.6f, 0.15f), (6330f, 0.35f, 0.09f) })
                {
                    var ff = f * rr.Range(0.97f, 1.03f);
                    for (var i = 0; i < s.Length; i++)
                    {
                        var t = i / (float)Rate;
                        s[i] += a * MathF.Sin(2f * MathF.PI * ff * t) * MathF.Exp(-t / d);
                    }
                }
                Save("clip_ping", s, "synthesised", false);
            }
            // Bullet strikes in snow (made): a short dull thup with a tiny crack.
            for (var v = 0; v < 4; v++)
            {
                var rr = new SeededRandom((ulong)(300 + v));
                var s = Noise((int)(0.12f * Rate), ref rr);
                Envelope(s, 0.001f, 0.025f);
                s = LowPass(s, rr.Range(500f, 900f));
                var crack = Noise((int)(0.01f * Rate), ref rr);
                Envelope(crack, 0.0002f, 0.0015f);
                Mix(s, HighPass(crack, 2000f), 0, 0.5f);
                Save("strike_snow", s, "synthesised", false);
            }
        }

        // ------------------------------------------------------------------------------------------ explosions (made)

        void Explosions()
        {
            var cannon = new[] { "b_cannon_01", "b_cannon_02", "b_cannon_03", "b_cannon_04", "b_cannon_05" }.Select(Staged).ToArray();
            // 155 mm HE (6.8 kg): deep, long. The fireworks cannon (a real recording) slowed down gives the first crack a real grain.
            for (var v = 0; v < 3; v++)
                Save("exp_155_near", Boom(Big155, 1550 + v, Layer(cannon[v], 0.55f, -6f)), "synthesised + fireworks-cannon recording (slowed) as a layer", false);
            for (var v = 0; v < 2; v++)
            {
                var s = Boom(Big155 with { Far = true, Seconds = 6.5f }, 1560 + v, null);
                if (v == 0) Mix(s, Gain(LowPass(Staged("muffled_far"), 900f), 0.5f), (int)(0.01f * Rate), 1f);
                Save("exp_155_far", s, v == 0 ? "synthesised + 'Muffled Distant Explosion' recording as a layer" : "synthesised", false);
            }
            // 81 mm mortar (about 1 kg): about a third as long, higher thump, much less sub.
            for (var v = 0; v < 3; v++)
                Save("exp_81_near", Boom(Mortar81, 810 + v, Layer(cannon[(v + 3) % 5], 0.85f, -5f)), "synthesised + fireworks-cannon recording as a layer", false);
            for (var v = 0; v < 2; v++)
                Save("exp_81_far", Boom(Mortar81 with { Far = true, Seconds = 3.5f }, 820 + v, null), "synthesised", false);
            // 125 mm tank HE (about 4 kg): between the two.
            for (var v = 0; v < 2; v++)
                Save("exp_tankhe_near", Boom(TankHe, 1250 + v, Layer(cannon[(v + 1) % 5], 0.7f, -6f)), "synthesised + fireworks-cannon recording as a layer", false);
            // Hand grenade (0.24 kg): sharp, short, almost no sub.
            for (var v = 0; v < 3; v++)
                Save("exp_grenade_near", Boom(Grenade, 640 + v, Layer(Staged($"b_bang_0{v + 1}"), 1f, -4f)), "synthesised + fireworks bang recording as a layer", false);
            // AT mine (7.5 kg, buried): a heavy muffled heave with a lot of earth.
            for (var v = 0; v < 2; v++)
                Save("exp_mine_near", Boom(Mine, 3000 + v, null), "synthesised", false);
            // Delay fuze (155 mm buried before it goes off): muffled thump, earth.
            for (var v = 0; v < 2; v++)
                Save("exp_delay_near", Boom(Big155 with { Muffle = 700f, CrackDb = -40f, DebrisDb = -4f, Seconds = 4.5f }, 1570 + v, null), "synthesised", false);
            // Airburst: a hard crack overhead, no ground thump, long echo, fragments whizzing down.
            for (var v = 0; v < 2; v++)
            {
                var s = Boom(Airburst, 1580 + v, Layer(cannon[v + 2], 0.8f, -4f));
                var rr = new SeededRandom((ulong)(1590 + v));
                for (var k = 0; k < 14; k++)
                {
                    var whiz = Whiz(rr.Range(0.15f, 0.4f), rr.Range(1800f, 4200f), ref rr);
                    Mix(s, whiz, (int)(rr.Range(0.15f, 1.1f) * Rate), Db.ToGain(rr.Range(-30f, -20f)));
                }
                Save("exp_airburst_near", s, "synthesised + fireworks-cannon recording as a layer", false);
            }
            Save("exp_airburst_far", Boom(Airburst with { Far = true, Seconds = 4.5f }, 1585, null), "synthesised", false);
            // 30 mm HE hits: small sharp pops.
            for (var v = 0; v < 3; v++)
                Save("exp_30mm_hit", Boom(Small30, 300 + v, Layer(Staged($"b_bang_0{v + 4}"), 1.1f, -6f)), "synthesised + fireworks bang recording as a layer", false);
            // RPG on a hull: shaped-charge crack plus a metallic hit.
            var metal = Enumerable.Range(0, 5).Select(i => Staged($"k_impactMetal_heavy_00{i}")).ToArray();
            for (var v = 0; v < 2; v++)
            {
                var s = Boom(RpgHit, 930 + v, Layer(metal[v], 0.8f, -4f));
                Save("exp_rpg_hull", s, "synthesised + Kenney metal impact (CC0) as a layer", false);
            }
            // Debris falling back: earth clods and grit (made, with Kenney soft impacts as clods), metal bits off a vehicle.
            var soft = Enumerable.Range(0, 5).Select(i => Staged($"k_impactSoft_medium_00{i}")).ToArray();
            for (var v = 0; v < 3; v++)
                Save("debris_earth", DebrisFall(2.8f, 4000 + v, soft, 26, -16f), "synthesised grit + Kenney soft impacts (CC0)", false);
            var light = Enumerable.Range(0, 5).Select(i => Staged($"k_impactMetal_light_00{i}")).ToArray();
            for (var v = 0; v < 3; v++)
                Save("debris_metal", DebrisFall(2.2f, 4100 + v, light, 12, -10f), "Kenney metal impacts (CC0) scattered + synthesised grit", false);
            // A snow burst: a soft whumpf.
            for (var v = 0; v < 2; v++)
            {
                var rr = new SeededRandom((ulong)(5000 + v));
                var s = LowPass(Noise((int)(0.7f * Rate), ref rr), 380f);
                Envelope(s, 0.01f, 0.16f);
                Save("snow_whumpf", s, "synthesised", false);
            }
        }

        // ------------------------------------------------------------------------------------------ guns, rockets (made)

        void Rockets()
        {
            var cannon = new[] { "b_cannon_01", "b_cannon_03", "b_cannon_05" }.Select(Staged).ToArray();
            // Tank main gun (125 mm; 75/88 mm guns use it slowed less): an enormous crack, a low boom, the valley echo.
            for (var v = 0; v < 2; v++)
                Save("gun_tank_near", Boom(TankGun, 1100 + v, Layer(cannon[v], 0.6f, -2f)), "synthesised + fireworks-cannon recording (slowed) as a layer", false);
            Save("gun_tank_far", Boom(TankGun with { Far = true, Seconds = 5f }, 1110, null), "synthesised", false);
            // Rocket launcher: the launch charge's pop, then the motor lighting a few metres out.
            for (var v = 0; v < 2; v++)
            {
                var rr = new SeededRandom((ulong)(700 + v));
                var s = Boom(Launch, 700 + v, null);
                var whoosh = BandNoise(1.1f, 1400f, 0.7f, ref rr);
                for (var i = 0; i < whoosh.Length; i++)
                {
                    var t = i / (float)Rate;
                    whoosh[i] *= Smooth(t / 0.06f) * MathF.Exp(-MathF.Max(0f, t - 0.35f) / 0.25f) * (0.75f + 0.25f * MathF.Sin(2f * MathF.PI * 37f * t));
                }
                Mix(s, whoosh, (int)(0.095f * Rate), Db.ToGain(-6f));
                Save("rocket_launch", s, "synthesised", false);
            }
            // The motor in flight (loop): a hissing roar with flutter; moved along the flight path by the mixer.
            {
                var rr = new SeededRandom(710);
                var n = (int)(2.5f * Rate);
                var a = BandNoise(n / (float)Rate + 0.3f, 1300f, 0.8f, ref rr);
                var roar = LowPass(Noise(a.Length, ref rr), 420f);
                for (var i = 0; i < a.Length; i++)
                {
                    var t = i / (float)Rate;
                    a[i] = a[i] * (0.8f + 0.2f * MathF.Sin(2f * MathF.PI * 43f * t)) + 0.7f * roar[i];
                }
                Save("rocket_flight", MakeLoop(a, n), "synthesised", false, loop: true);
            }
        }

        // ------------------------------------------------------------------------------------------ vehicles (made)

        void Vehicles()
        {
            // Diesel V-12 (tank): firing pulses at ~110 Hz (1100 rpm), lumpy, heavy low resonance. Played faster when it
            // drives (the mixer scales pitch with speed).
            Save("engine_tank", Engine(4f, 110f, 0.05f, 180f, 320f, 2100), "synthesised", false, loop: true);
            // Inline-6 diesel (wheeled carrier, supply truck): higher, rattlier.
            Save("engine_truck", Engine(4f, 72f, 0.04f, 420f, 700f, 2200), "synthesised", false, loop: true);
            // Track clatter: metal link hits ~12 a second with ring and squeal, over ground rumble.
            {
                var rr = new SeededRandom(2300);
                var n = 3 * Rate;
                var s = LowPass(Noise(n + Rate / 4, ref rr), 90f);
                Gain(s, 0.6f);
                var metal = Enumerable.Range(0, 5).Select(i => Staged($"k_impactMetal_medium_00{i}")).ToArray();
                for (var t = 0f; t < 3.2f; t += 1f / 12f * rr.Range(0.85f, 1.15f))
                {
                    var hit = Resample(metal[rr.Below(5)], rr.Range(0.55f, 0.8f));
                    Mix(s, FadeOut(hit, 0.06f, 0.03f), (int)(t * Rate), Db.ToGain(rr.Range(-14f, -8f)));
                }
                for (var k = 0; k < 4; k++)
                {
                    var sq = BandNoise(rr.Range(0.2f, 0.45f), rr.Range(2200f, 3200f), 12f, ref rr);
                    Envelope(sq, 0.05f, 0.12f);
                    Mix(s, sq, (int)(rr.Range(0f, 2.8f) * Rate), Db.ToGain(-18f));
                }
                Save("tracks", MakeLoop(s, n), "synthesised + Kenney metal impacts (CC0) slowed", false, loop: true);
            }
            // Tyres on packed snow: crunch grains over a soft roll.
            {
                var rr = new SeededRandom(2400);
                var n = 3 * Rate;
                var s = LowPass(Noise(n + Rate / 4, ref rr), 500f);
                Gain(s, 0.5f);
                for (var k = 0; k < 140; k++)
                {
                    var g = BandNoise(rr.Range(0.01f, 0.04f), rr.Range(1500f, 4500f), 1.5f, ref rr);
                    Envelope(g, 0.002f, 0.008f);
                    Mix(s, g, rr.Below(n), Db.ToGain(rr.Range(-24f, -12f)));
                }
                Save("tyres_snow", MakeLoop(s, n), "synthesised", false, loop: true);
            }
        }

        // ------------------------------------------------------------------------------------------ fire, cook-off (made + recorded)

        void FireAndCookoff()
        {
            // Fire: roar with slow swells, crackle in clusters, a little hiss.
            {
                var rr = new SeededRandom(6000);
                var n = 6 * Rate;
                var len = n + Rate / 2;
                var roar = LowPass(Noise(len, ref rr), 260f);
                var swell = SlowRandom(len, 0.8f, ref rr);
                for (var i = 0; i < len; i++)
                    roar[i] *= 0.6f + 0.4f * swell[i];
                var hiss = HighPass(Noise(len, ref rr), 4000f);
                Mix(roar, hiss, 0, 0.05f);
                for (var t = 0f; t < len / (float)Rate; t += rr.Range(0.005f, 0.09f))
                {
                    var pop = BandNoise(rr.Range(0.003f, 0.012f), rr.Range(1500f, 6000f), 1.2f, ref rr);
                    Envelope(pop, 0.0003f, 0.002f);
                    Mix(roar, pop, (int)(t * Rate), Db.ToGain(rr.Range(-14f, -2f)));
                }
                Save("fire", MakeLoop(roar, n), "synthesised", false, loop: true);
            }
            // Ammunition popping: fireworks bangs (real recordings) and small made pops at random pitch.
            for (var v = 1; v <= 10; v++)
                Save("cookoff_pop", HighPass(Staged($"b_bang_{v:D2}"), 60f), $"25 CC0 bang/firework SFX: bang_{v:D2} (recording)", true);
            for (var v = 0; v < 6; v++)
            {
                var rr = new SeededRandom((ulong)(6100 + v));
                var s = Noise((int)(0.25f * Rate), ref rr);
                Envelope(s, 0.0005f, 0.012f);
                s = Mix(HighPass(LowPass(s, rr.Range(2500f, 5000f)), 300f), Thump(0.12f, rr.Range(150f, 220f), 90f, 0.025f, ref rr), 0, 0.5f);
                Save("cookoff_crackle", s, "synthesised", false);
            }
            // Secondary blast: a big explosion with a fireball whoosh and metal thrown about.
            var heavy = Enumerable.Range(0, 5).Select(i => Staged($"k_impactMetal_heavy_00{i}")).ToArray();
            for (var v = 0; v < 2; v++)
            {
                var rr = new SeededRandom((ulong)(6200 + v));
                var s = Boom(TankHe with { Seconds = 6f, RumbleDecay = 2.2f }, 6200 + v, null);
                var ball = BandNoise(2.2f, 500f, 0.6f, ref rr);
                for (var i = 0; i < ball.Length; i++)
                {
                    var t = i / (float)Rate;
                    ball[i] *= Smooth(t / 0.35f) * MathF.Exp(-MathF.Max(0f, t - 0.4f) / 0.6f);
                }
                Mix(s, ball, (int)(0.02f * Rate), Db.ToGain(-8f));
                for (var k = 0; k < 7; k++)
                    Mix(s, Resample(heavy[rr.Below(5)], rr.Range(0.7f, 1.1f)), (int)(rr.Range(0.4f, 2.8f) * Rate), Db.ToGain(rr.Range(-22f, -14f)));
                Save("cookoff_secondary", s, "synthesised + Kenney metal impacts (CC0)", false);
            }
            // Smoke grenade: a pop, then the hiss of the candle (loop).
            {
                var rr = new SeededRandom(6300);
                var pop = Noise((int)(0.2f * Rate), ref rr);
                Envelope(pop, 0.0005f, 0.02f);
                Save("smoke_pop", LowPass(pop, 2200f), "synthesised", false);
                var n = 3 * Rate;
                var hiss = HighPass(Noise(n + Rate / 4, ref rr), 1800f);
                var mod = SlowRandom(hiss.Length, 3f, ref rr);
                for (var i = 0; i < hiss.Length; i++)
                    hiss[i] *= 0.7f + 0.3f * mod[i];
                Save("smoke_hiss", MakeLoop(hiss, n), "synthesised", false, loop: true);
            }
        }

        // ------------------------------------------------------------------------------------------ ambience, people

        void Ambience()
        {
            // Wind over snow: two decorrelated 12 s loops (left and right), gusts and a faint whistle.
            for (var v = 0; v < 2; v++)
            {
                var rr = new SeededRandom((ulong)(7000 + v));
                var n = 12 * Rate;
                var len = n + Rate;
                var s = LowPass(Noise(len, ref rr), 380f);
                var gust = SlowRandom(len, 0.18f, ref rr);
                var whistle = BandNoise(len / (float)Rate, 760f + 90f * v, 9f, ref rr);
                for (var i = 0; i < len; i++)
                    s[i] = s[i] * (0.45f + 0.55f * gust[i]) + 0.08f * whistle[i] * gust[i] * gust[i];
                Save("wind", MakeLoop(s, n), "synthesised", false, loop: true);
            }
            for (var v = 0; v < 5; v++)
                Save("step_snow", HighPass(Staged($"k_footstep_snow_00{v}"), 50f), $"Kenney Impact Sounds: footstep_snow_00{v} (recording)", true);
            for (var v = 0; v < 3; v++)
            {
                var rr = new SeededRandom((ulong)(7100 + v));
                var s = LowPass(Noise((int)(0.45f * Rate), ref rr), rr.Range(1200f, 1800f));
                for (var i = 0; i < s.Length; i++)
                {
                    var t = i / (float)Rate;
                    s[i] *= MathF.Sin(MathF.PI * MathF.Min(t / 0.45f, 1f));
                }
                Save("crawl_snow", s, "synthesised", false);
            }
        }

        // ------------------------------------------------------------------------------------------ the explosion model

        static readonly BoomSpec Big155 = new(Seconds: 5.5f, ThumpHz0: 58f, ThumpHz1: 26f, ThumpDecay: 0.32f, ThumpDb: 0f,
            CrackDb: -3f, CrackMs: 4f, BodyHz: 1500f, BodyDecay: 0.45f, BodyDb: -2f, RumbleDecay: 1.6f, RumbleDb: -3f, DebrisDb: -10f,
            DebrisSeconds: 1.2f, EchoDb: -12f);
        static readonly BoomSpec Mortar81 = new(Seconds: 2.6f, ThumpHz0: 95f, ThumpHz1: 48f, ThumpDecay: 0.12f, ThumpDb: -4f,
            CrackDb: -2f, CrackMs: 3f, BodyHz: 2300f, BodyDecay: 0.2f, BodyDb: -1f, RumbleDecay: 0.55f, RumbleDb: -9f, DebrisDb: -12f,
            DebrisSeconds: 0.6f, EchoDb: -15f);
        static readonly BoomSpec TankHe = new(Seconds: 4f, ThumpHz0: 72f, ThumpHz1: 34f, ThumpDecay: 0.22f, ThumpDb: -2f,
            CrackDb: -3f, CrackMs: 3.5f, BodyHz: 1800f, BodyDecay: 0.32f, BodyDb: -2f, RumbleDecay: 1.1f, RumbleDb: -5f, DebrisDb: -11f,
            DebrisSeconds: 0.9f, EchoDb: -13f);
        static readonly BoomSpec Grenade = new(Seconds: 1.6f, ThumpHz0: 140f, ThumpHz1: 70f, ThumpDecay: 0.05f, ThumpDb: -10f,
            CrackDb: 0f, CrackMs: 2f, BodyHz: 2600f, BodyDecay: 0.09f, BodyDb: -2f, RumbleDecay: 0.3f, RumbleDb: -16f, DebrisDb: -16f,
            DebrisSeconds: 0.35f, EchoDb: -17f);
        static readonly BoomSpec Mine = new(Seconds: 5.5f, ThumpHz0: 48f, ThumpHz1: 24f, ThumpDecay: 0.4f, ThumpDb: 0f,
            CrackDb: -12f, CrackMs: 5f, BodyHz: 1000f, BodyDecay: 0.6f, BodyDb: -3f, RumbleDecay: 1.8f, RumbleDb: -2f, DebrisDb: -4f,
            DebrisSeconds: 2f, EchoDb: -12f);
        static readonly BoomSpec Airburst = new(Seconds: 4.5f, ThumpHz0: 80f, ThumpHz1: 45f, ThumpDecay: 0.08f, ThumpDb: -14f,
            CrackDb: 0f, CrackMs: 2.5f, BodyHz: 2200f, BodyDecay: 0.25f, BodyDb: -4f, RumbleDecay: 1.4f, RumbleDb: -8f, DebrisDb: -60f,
            DebrisSeconds: 0f, EchoDb: -8f);
        static readonly BoomSpec Small30 = new(Seconds: 1.1f, ThumpHz0: 160f, ThumpHz1: 90f, ThumpDecay: 0.03f, ThumpDb: -14f,
            CrackDb: 0f, CrackMs: 1.5f, BodyHz: 3200f, BodyDecay: 0.05f, BodyDb: -4f, RumbleDecay: 0.2f, RumbleDb: -20f, DebrisDb: -18f,
            DebrisSeconds: 0.25f, EchoDb: -19f);
        static readonly BoomSpec RpgHit = new(Seconds: 2.2f, ThumpHz0: 110f, ThumpHz1: 60f, ThumpDecay: 0.08f, ThumpDb: -8f,
            CrackDb: 0f, CrackMs: 2f, BodyHz: 2400f, BodyDecay: 0.14f, BodyDb: -3f, RumbleDecay: 0.5f, RumbleDb: -12f, DebrisDb: -60f,
            DebrisSeconds: 0f, EchoDb: -15f);
        static readonly BoomSpec TankGun = new(Seconds: 4.5f, ThumpHz0: 75f, ThumpHz1: 38f, ThumpDecay: 0.14f, ThumpDb: -2f,
            CrackDb: 0f, CrackMs: 2.5f, BodyHz: 2000f, BodyDecay: 0.12f, BodyDb: -3f, RumbleDecay: 1.0f, RumbleDb: -9f, DebrisDb: -60f,
            DebrisSeconds: 0f, EchoDb: -9f);
        static readonly BoomSpec Launch = new(Seconds: 1.6f, ThumpHz0: 130f, ThumpHz1: 70f, ThumpDecay: 0.05f, ThumpDb: -6f,
            CrackDb: -3f, CrackMs: 2f, BodyHz: 1600f, BodyDecay: 0.07f, BodyDb: -2f, RumbleDecay: 0.3f, RumbleDb: -18f, DebrisDb: -60f,
            DebrisSeconds: 0f, EchoDb: -16f);

        float[] Boom(BoomSpec p, int seed, (float[] Samples, float Rate, float Db)? layer)
        {
            var rr = new SeededRandom((ulong)seed * 7919UL);
            var n = (int)(p.Seconds * Rate);
            var s = new float[n];
            // The low thump: a falling sine, softly saturated.
            Mix(s, Thump(MathF.Min(p.Seconds, p.ThumpDecay * 8f), p.ThumpHz0 * rr.Range(0.95f, 1.05f), p.ThumpHz1, p.ThumpDecay, ref rr), 0, Db.ToGain(p.ThumpDb));
            // The crack of the shock front.
            if (p.CrackDb > -39f && !p.Far)
            {
                var crack = HighPass(Noise((int)(0.05f * Rate), ref rr), 700f);
                Envelope(crack, 0.0002f, p.CrackMs / 1000f);
                Mix(s, crack, 0, Db.ToGain(p.CrackDb));
            }
            // The body: low-passed noise burst.
            var body = LowPass(LowPass(Noise(n, ref rr), p.BodyHz * rr.Range(0.9f, 1.1f)), p.BodyHz * 1.3f);
            Envelope(body, 0.002f, p.BodyDecay);
            Mix(s, body, 0, Db.ToGain(p.BodyDb) * 2.2f);
            // The rumble: very low noise, rolling.
            var rumble = LowPass(LowPass(Noise(n, ref rr), 130f), 160f);
            var roll = SlowRandom(n, 5f, ref rr);
            for (var i = 0; i < n; i++)
            {
                var t = i / (float)Rate;
                rumble[i] *= (1f - MathF.Exp(-t / 0.04f)) * MathF.Exp(-t / p.RumbleDecay) * (0.6f + 0.4f * roll[i]);
            }
            Mix(s, rumble, 0, Db.ToGain(p.RumbleDb) * 2.5f);
            // Earth and grit rattling down.
            if (p.DebrisSeconds > 0f)
                for (var t = 0.04f; t < p.DebrisSeconds; t += rr.Range(0.002f, 0.03f) * (1f + 3f * t / p.DebrisSeconds))
                {
                    var g = BandNoise(rr.Range(0.004f, 0.03f), rr.Range(400f, 3000f), 1.1f, ref rr);
                    Envelope(g, 0.0005f, 0.006f);
                    Mix(s, g, (int)(t * Rate), Db.ToGain(p.DebrisDb + rr.Range(-10f, 0f)));
                }
            if (layer is { } l)
                Mix(s, HighPass(Resample(l.Samples, l.Rate), 40f), 0, Db.ToGain(l.Db) * Peak(s) / MathF.Max(Peak(l.Samples), 1e-6f));
            if (p.Muffle > 0f)
                s = LowPass(LowPass(s, p.Muffle), p.Muffle * 1.4f);
            if (p.Far)
            {
                // Far: the high end gone, a softer front, and the ground's echoes rolling on.
                s = LowPass(LowPass(s, 700f), 900f);
                Envelope(s, 0.02f, float.PositiveInfinity);
            }
            // Echoes off the ground and the tree line.
            var dry = s.ToArray();
            var echoes = p.Far ? new[] { (0.35f, 0f), (0.8f, -3f), (1.5f, -6f), (2.4f, -10f) } : new[] { (0.28f, 0f), (0.65f, -4f), (1.3f, -8f) };
            foreach (var (delay, db) in echoes)
                Mix(s, LowPass(dry, 900f), (int)(delay * rr.Range(0.9f, 1.1f) * Rate), Db.ToGain(p.EchoDb + db + (p.Far ? 4f : 0f)));
            return FadeOut(HighPass(HighPass(s, 30f), 30f), p.Seconds, 0.4f);
        }

        float[] DebrisFall(float seconds, int seed, float[][] clods, int count, float clodDb)
        {
            var rr = new SeededRandom((ulong)seed);
            var n = (int)(seconds * Rate);
            var s = new float[n];
            for (var t = 0.02f; t < seconds * 0.85f; t += rr.Range(0.004f, 0.05f) * (0.6f + 2f * t / seconds))
            {
                var g = BandNoise(rr.Range(0.004f, 0.02f), rr.Range(600f, 3500f), 1.2f, ref rr);
                Envelope(g, 0.0005f, 0.005f);
                Mix(s, g, (int)(t * Rate), Db.ToGain(rr.Range(-26f, -12f)));
            }
            for (var k = 0; k < count; k++)
            {
                var c = Resample(clods[rr.Below(clods.Length)], rr.Range(0.75f, 1.3f));
                var at = MathF.Pow(rr.Next(), 1.6f) * seconds * 0.8f;
                Mix(s, c, (int)(at * Rate), Db.ToGain(clodDb + rr.Range(-8f, 0f)) * 3f);
            }
            Envelope(s, 0.05f, float.PositiveInfinity);
            return FadeOut(s, seconds, 0.4f);
        }

        float[] Engine(float seconds, float firingHz, float jitter, float resonance, float bodyHz, int seed)
        {
            var rr = new SeededRandom((ulong)seed);
            var n = (int)(seconds * Rate);
            var len = n + Rate / 2;
            var s = new float[len];
            var pulse = new float[(int)(0.02f * Rate)];
            for (var t = 0f; t < len / (float)Rate; t += 1f / firingHz * (1f + jitter * rr.Signed()))
            {
                var a = rr.Range(0.6f, 1f);
                var o = (int)(t * Rate);
                for (var i = 0; i < pulse.Length && o + i < len; i++)
                {
                    var tt = i / (float)Rate;
                    s[o + i] += a * (rr.Signed() * 0.6f + MathF.Sin(2f * MathF.PI * resonance * tt)) * MathF.Exp(-tt / 0.004f);
                }
            }
            var res = Biquad.Peak(resonance, Rate, 2.5f, 9f);
            Biquad.Apply(s, res);
            s = LowPass(LowPass(s, bodyHz), bodyHz * 1.5f);
            var exhaust = LowPass(Noise(len, ref rr), 250f);
            Mix(s, exhaust, 0, 0.6f * Peak(s) / MathF.Max(Peak(exhaust), 1e-6f));
            return MakeLoop(s, n);
        }

        static (float[] Samples, float Rate, float Db) Layer(float[] s, float rate, float db) => (s, rate, db);
    }

    /// <summary>Parameters of one made explosion or gun blast (see <see cref="Builder"/>).</summary>
    private sealed record BoomSpec(float Seconds, float ThumpHz0, float ThumpHz1, float ThumpDecay, float ThumpDb, float CrackDb,
        float CrackMs, float BodyHz, float BodyDecay, float BodyDb, float RumbleDecay, float RumbleDb, float DebrisDb,
        float DebrisSeconds, float EchoDb)
    {
        public bool Far { get; init; }
        public float Muffle { get; init; }
    }

    // ---------------------------------------------------------------------------------------------- building blocks

    /// <summary>Single shots out of a recording of several: each from just before its onset, <paramref name="seconds"/> long.</summary>
    public static IEnumerable<float[]> Slice(float[] s, float seconds)
    {
        var peak = Peak(s);
        var len = (int)(seconds * Rate);
        var i = 0;
        while (i < s.Length)
        {
            if (MathF.Abs(s[i]) >= 0.25f * peak)
            {
                var start = Math.Max(0, i - Rate / 500);
                var end = Math.Min(s.Length, start + len);
                // The next shot must not start inside this slice.
                for (var k = i + Rate / 10; k < end; k++)
                    if (MathF.Abs(s[k]) >= 0.25f * peak) { end = Math.Max(k - Rate / 200, start + Rate / 10); break; }
                var cut = s[start..end];
                yield return FadeOut(cut, cut.Length / (float)Rate, MathF.Min(0.2f, cut.Length / (float)Rate * 0.3f));
                i = end + Rate / 20;
            }
            else
                i++;
        }
    }

    public static float Peak(float[] s)
    {
        var p = 0f;
        foreach (var x in s)
            p = MathF.Max(p, MathF.Abs(x));
        return p;
    }

    public static float Rms(float[] s)
    {
        double sum = 0;
        foreach (var x in s)
            sum += x * x;
        return (float)Math.Sqrt(sum / Math.Max(s.Length, 1));
    }

    static void NormalisePeak(float[] s) => Gain(s, Db.ToGain(OneShotPeakDb) / MathF.Max(Peak(s), 1e-9f));

    static void NormaliseLoop(float[] s)
    {
        Gain(s, Db.ToGain(LoopRmsDb) / MathF.Max(Rms(s), 1e-9f));
        var p = Peak(s);
        if (p > Db.ToGain(OneShotPeakDb))
            Gain(s, Db.ToGain(OneShotPeakDb) / p);
    }

    static float[] Gain(float[] s, float g)
    {
        for (var i = 0; i < s.Length; i++)
            s[i] *= g;
        return s;
    }

    /// <summary>Adds a sound into another; the added sound's last 60 ms (at most a quarter of it) fade out so a layer
    /// that ends early leaves no step.</summary>
    static float[] Mix(float[] into, float[] add, int at, float gain)
    {
        var fade = Math.Min(Rate * 6 / 100, add.Length / 4);
        for (var i = 0; i < add.Length && at + i < into.Length; i++)
            if (at + i >= 0)
            {
                var left = add.Length - 1 - i;
                into[at + i] += add[i] * gain * (left < fade ? left / (float)fade : 1f);
            }
        return into;
    }

    static float[] Noise(int n, ref SeededRandom r)
    {
        var s = new float[n];
        for (var i = 0; i < n; i++)
            s[i] = r.Signed();
        return s;
    }

    static float[] BandNoise(float seconds, float hz, float q, ref SeededRandom r)
    {
        var s = Noise(Math.Max(1, (int)(seconds * Rate)), ref r);
        Biquad.Apply(s, Biquad.BandPass(hz, Rate, q));
        Biquad.Apply(s, Biquad.BandPass(hz, Rate, q));
        return Gain(s, 3f);
    }

    static float[] LowPass(float[] s, float hz)
    {
        var o = s.ToArray();
        Biquad.Apply(o, Biquad.LowPass(hz, Rate));
        return o;
    }

    static float[] HighPass(float[] s, float hz)
    {
        var o = s.ToArray();
        Biquad.Apply(o, Biquad.HighPass(hz, Rate));
        return o;
    }

    /// <summary>Linear attack then exponential decay (decay = infinity: attack only).</summary>
    static void Envelope(float[] s, float attack, float decay)
    {
        for (var i = 0; i < s.Length; i++)
        {
            var t = i / (float)Rate;
            var a = attack > 0f ? MathF.Min(t / attack, 1f) : 1f;
            s[i] *= a * (float.IsPositiveInfinity(decay) ? 1f : MathF.Exp(-MathF.Max(0f, t - attack) / decay));
        }
    }

    static float[] FadeOut(float[] s, float length, float fade)
    {
        var n = Math.Min(s.Length, (int)(length * Rate));
        var o = s[..n];
        var f = Math.Max(1, (int)(fade * Rate));
        for (var i = 0; i < Math.Min(f, n); i++)
            o[n - 1 - i] *= i / (float)f;
        return o;
    }

    static float[] Thump(float seconds, float f0, float f1, float decay, ref SeededRandom r)
    {
        var n = (int)(seconds * Rate);
        var s = new float[n];
        var phase = r.Next() * 0.2f;
        for (var i = 0; i < n; i++)
        {
            var t = i / (float)Rate;
            var f = f1 + (f0 - f1) * MathF.Exp(-t / (decay * 1.5f));
            phase += f / Rate;
            var env = MathF.Min(t / 0.003f, 1f) * MathF.Exp(-t / decay);
            s[i] = MathF.Tanh(1.6f * MathF.Sin(2f * MathF.PI * phase)) / MathF.Tanh(1.6f) * env;
        }
        return s;
    }

    static float[] Whiz(float seconds, float hz, ref SeededRandom r)
    {
        var s = BandNoise(seconds, hz, 6f, ref r);
        for (var i = 0; i < s.Length; i++)
        {
            var t = i / (float)s.Length;
            s[i] *= MathF.Sin(MathF.PI * t) * MathF.Sin(MathF.PI * t);
        }
        return s;
    }

    /// <summary>Smoothed random 0..1 changing about <paramref name="hz"/> times a second.</summary>
    static float[] SlowRandom(int n, float hz, ref SeededRandom r)
    {
        var s = new float[n];
        var step = Math.Max(1, (int)(Rate / hz));
        float a = r.Next(), b = r.Next();
        for (var i = 0; i < n; i++)
        {
            if (i % step == 0) { a = b; b = r.Next(); }
            var t = (i % step) / (float)step;
            s[i] = a + (b - a) * Smooth(t);
        }
        return s;
    }

    static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Plays the sound at <paramref name="rate"/> (below 1: slower and lower), linear interpolation.</summary>
    public static float[] Resample(float[] s, float rate)
    {
        var n = (int)(s.Length / rate);
        var o = new float[n];
        for (var i = 0; i < n; i++)
        {
            var p = i * rate;
            var k = (int)p;
            var f = p - k;
            var a = s[Math.Min(k, s.Length - 1)];
            var b = s[Math.Min(k + 1, s.Length - 1)];
            o[i] = a + (b - a) * f;
        }
        return o;
    }

    /// <summary>A recording as heard far off: duller, with the ground's echoes after it.</summary>
    static float[] Far(float[] s, float hz, float echoSeconds)
    {
        var dull = LowPass(LowPass(s, hz), hz * 1.3f);
        var o = new float[dull.Length + (int)(echoSeconds * 2.2f * Rate)];
        Mix(o, dull, 0, 1f);
        var wet = LowPass(dull, hz * 0.4f);
        Mix(o, wet, (int)(echoSeconds * Rate), 0.3f);
        Mix(o, wet, (int)(echoSeconds * 1.9f * Rate), 0.15f);
        return FadeOut(o, o.Length / (float)Rate, 0.3f);
    }

    /// <summary>A seamless loop of <paramref name="n"/> samples: the extra tail is crossfaded (equal power) onto the head.</summary>
    public static float[] MakeLoop(float[] s, int n)
    {
        var xf = Math.Min(s.Length - n, n / 2);
        if (xf <= 0)
            throw new ArgumentException("a loop needs extra samples after its length to crossfade");
        var o = s[..n];
        for (var i = 0; i < xf; i++)
        {
            var t = i / (float)xf;
            o[i] = s[i] * MathF.Sin(0.5f * MathF.PI * t) + s[n + i] * MathF.Cos(0.5f * MathF.PI * t);
        }
        return o;
    }
}
