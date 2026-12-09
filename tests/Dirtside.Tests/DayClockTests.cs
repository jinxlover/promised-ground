using System.Numerics;
using System.Text.RegularExpressions;
using Dirtside.Ground;
using Dirtside.Places;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Xunit;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (night W1): crash checks for day and night in the picture. No picture is drawn and no graphics card is used (the shader check only compiles).
/// Each was seen failing once on purpose (docs/reports/v012-night.md says how).</summary>
public sealed class DayClockTests
{
    private static string Repo() { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Dirtside.sln"))) d = Path.GetDirectoryName(d)!; return d; }
    private static double TicksADay(BattleData.PlanetLook look) => look.Day!.Length * (double)ISimView.TicksPerSecond;
    private static double TickAt(BattleData.PlanetLook look, double share) => ((share - look.Day!.Start) % 1 + 1) % 1 * TicksADay(look);

    /// <summary>Across two whole days, past midnight, at large ticks, at 1x, 16x and 64x, and with odd data: the light is a finite unit direction, colours are finite and
    /// not below 0, Night is 0..1, the exposure is finite and above 0. While lit, the light never jumps: its direction moves at most a step's worth between two ticks.
    /// Break: let the moon's light come up before the night is half fallen (the change-over then happens while lit).</summary>
    [Fact]
    public void The_day_clock_is_finite_and_never_jumps_while_lit()
    {
        var shipped = BattleData.Load().Look; Assert.NotNull(shipped.Day); Assert.NotNull(shipped.Day!.Keys);
        var looks = new[]
        {
            shipped, shipped with { Day = shipped.Day with { Length = 0 } }, shipped with { Day = shipped.Day with { Length = -3, Step = float.NaN } }, shipped with { Day = null },
            shipped with { Day = shipped.Day with { Keys = null, Moon = null, Step = 0 } }, shipped with { Day = shipped.Day with { Keys = [shipped.Day.Keys![0]], Night = 1.4f, NoonHeight = float.NaN } },
            shipped with { Day = shipped.Day with { Length = 30, Start = float.NaN } },
        };
        foreach (var look in looks)
            foreach (var speed in look == shipped ? (float[])[1, 64] : [1, 16, 64, float.NaN])
            {
                // v0.1.5: every tick of two days only for the shipped look (it took 22 s); the odd looks are checked only for crashes, so a few hundred ticks of theirs are enough.
                var length = look.Day is { Length: > 0 } d ? d.Length * (double)ISimView.TicksPerSecond : 2000; SunLight? last = null; var ordinary = look == shipped && look.Day is { Night: < 0.9f };
                var every = look == shipped ? 1d : Math.Max(1d, Math.Floor(length / 200));
                for (var t = 0d; t < 2 * length; t += every)
                {
                    var day = DayClock.At(t, look, speed); Check(day, t);
                    if (last is { } l && ordinary && Lum(l.Colour) > 0.05f && Lum(day.Light.Colour) > 0.05f) // (a night of nearly the whole day makes the sun leap up and down: odd data is checked only for crashes)
                    {
                        var turn = MathF.Acos(Math.Clamp(Vector3.Dot(l.Direction, day.Light.Direction), -1, 1)) * 180 / MathF.PI;
                        Assert.True(turn < 3 * MathF.Max(1, (float.IsFinite(speed) ? speed : 1) / 4), $"the light jumped {turn:0.00} degrees at tick {t} (speed {speed})");
                    }
                    last = day.Light;
                }
                foreach (var far in (double[])[1e9, 1e13, -5, double.NaN, double.PositiveInfinity]) Check(DayClock.At(far, look, speed), far);
            }

        static void Check(in DayLight d, double t)
        {
            var dir = d.Light.Direction; Assert.True(float.IsFinite(dir.X + dir.Y + dir.Z) && MathF.Abs(dir.Length() - 1) < 1e-3f, $"direction {dir} at {t}");
            Assert.True(dir.Y > 0.04f, $"the light comes from under the horizon at {t}");
            foreach (var c in (Vector3[])[d.Light.Colour, d.Light.SkyColour, d.Air.Horizon, d.Air.Zenith, d.HazeTint, d.SkyGlow]) Assert.True(float.IsFinite(c.X + c.Y + c.Z) && c.X >= 0 && c.Y >= 0 && c.Z >= 0, $"colour {c} at {t}");
            Assert.True(d.Night is >= 0 and <= 1 && d.Stars is >= 0 and <= 1 && d.MoonShown is >= 0 and <= 1, $"night {d.Night} at {t}");
            Assert.True(float.IsFinite(d.Exposure) && d.Exposure > 0, $"exposure {d.Exposure} at {t}"); Assert.True(float.IsFinite(d.Hour) && d.Hour is >= 0 and <= 24, $"hour {d.Hour}");
            Assert.True(float.IsFinite(d.Moon.X + d.Moon.Y + d.Moon.Z) && float.IsFinite(d.SunHeight), $"moon or sun height at {t}");
        }
        static float Lum(Vector3 c) => (c.X + c.Y + c.Z) * 10;
    }

    /// <summary>B4 critic 1: at midnight the moon is high and is the light, the sun is under the horizon, and the vents read full night from the SUN's height. The old
    /// reading (from the light's direction) would say day. Break: hand the vents the light's height (DayClock.At's SunHeight from the light) and this fails.</summary>
    [Fact]
    public void At_midnight_the_moon_is_up_and_the_vents_read_night()
    {
        var look = BattleData.Load().Look; var day = DayClock.At(TickAt(look, 0), look); var vents = GrownLook.Read(File.ReadAllText(Path.Combine(Repo(), "data", "interface.json")));
        Assert.True(day.MoonIsLight, "the moon is the light at midnight"); Assert.True(day.Light.Direction.Y > MathF.Sin(15 * MathF.PI / 180), "the moon is high");
        Assert.True(day.SunHeight < -5, $"the sun is down ({day.SunHeight})"); Assert.True(day.Night > 0.99f, $"night {day.Night}");
        Assert.Equal(1, GrownLook.Night(day.SunHeight, vents), 3);
        var noon = DayClock.At(TickAt(look, 0.5), look); Assert.False(noon.MoonIsLight); Assert.Equal(0, GrownLook.Night(noon.SunHeight, vents), 3); Assert.Equal(0, noon.Night, 3);
        Assert.Equal(DayTime.Night(TickAt(look, 0), look.Day!), day.Night, 3); // the picture's night is the rules' night
    }

    /// <summary>B4 R11: the point lights' count is the same in C# and GLSL (a mismatch moves every field after them), the night block (v0.1.3: then nightSeen) closes the frame block on both sides,
    /// and the shipped lampSlots fits. Break: set MAX_POINT_LIGHTS to 16 in lighting.glsl.</summary>
    [Fact]
    public void The_light_counts_and_the_night_block_match_the_shaders()
    {
        var glsl = File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside", "shaders", "lighting.glsl"));
        Assert.Equal(Dirtside.Render.FrameLighting.MaxPointLights, int.Parse(Regex.Match(glsl, @"#define MAX_POINT_LIGHTS (\d+)").Groups[1].Value));
        Assert.Equal(32, Dirtside.Render.FrameLighting.MaxPointLights);
        Assert.Matches(@"vec4 night;[^\n]*\n\s*vec4 moonDirection;[^\n]*\n\s*vec4 moonColour;[^\n]*\n\s*vec4 starsColour;[^\n]*\n\s*vec4 plantGlow;[^\n]*\n\s*vec4 bugGlow;[^\n]*\n\s*vec4 nightSeen;[^\n]*\n[^\n]*\n\s*vec4 outputSize;[^\n]*\n\s*vec4 fog;[^\n]*\n\} frame;", glsl); // track/render-perf: two vec4 after the night block
        var size = System.Runtime.CompilerServices.Unsafe.SizeOf<Dirtside.Render.FrameConstants>(); Assert.Equal(0, size % 16);
        Assert.Equal(size - 9 * 16, (int)System.Runtime.InteropServices.Marshal.OffsetOf<Dirtside.Render.FrameConstants>(nameof(Dirtside.Render.FrameConstants.Night)));
        var slots = BattleData.Load().Look.Day!.LampSlots; Assert.InRange(slots, 0, Dirtside.Render.FrameLighting.MaxPointLights);
    }

    /// <summary>Every shader compiles with the night block, the plants' and the sky's included (no graphics card). Break: a typo in ground_plants.frag.</summary>
    [Fact]
    public void Every_shader_compiles_with_the_night()
    {
        var to = Path.Combine(Path.GetTempPath(), "dirtside-night-shaders-" + Environment.ProcessId);
        try { Assert.True(Dirtside.Gfx.ShaderLoader.CompileAll(to) > 50); } finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
    }

    /// <summary>B4 3: the plants' placement twin (GlowPlants.Grows, the same sum as ground_plants.vert) never gives NaN or more than 1, gives none on burnt, thrown, dug
    /// or trodden ground, in a trench, in water or on a road, and some on clean living ground; the shader's cut is the same; the models load at every level.
    /// Break: let the twin ignore the burnt channel.</summary>
    [Fact]
    public void The_plants_never_stand_where_we_burnt_threw_dug_or_trod()
    {
        var rng = new Random(7); float R() => (float)rng.NextDouble();
        for (var n = 0; n < 20000; n++)
        {
            var soil = new Vector4(R(), R(), R(), R()) * (R() < 0.5f ? 0.1f : 1); var sp = n % 4; float alive = R(), wet = R(), shore = R() * 40 - 30, road = R() * 8, trench = R() * 6, clump = R();
            var g = GlowPlants.Grows(sp, alive, wet, shore, road, soil, trench, clump, R() * 3); Assert.True(float.IsFinite(g) && g is >= 0 and <= 1, $"{g}");
            for (var c = 0; c < 4; c++) { var dead = soil; dead[c] = MathF.Max(dead[c], GlowPlants.DeadSoil + 0.01f + R()); Assert.Equal(0, GlowPlants.Grows(sp, alive, wet, shore, road, dead, trench, clump, 0.6f)); }
        }
        var clean = Vector4.Zero; Assert.True(GlowPlants.Grows(0, 1, 0.5f, -20, 8, clean, 50, 1, 0.6f) > 0.3f, "living clean ground grows plants");
        Assert.True(GlowPlants.Grows(3, 1, 0.9f, -2, 8, clean, 50, 1, 0.6f) > 0.3f, "pool rims grow on banks");
        Assert.Equal(0, GlowPlants.Grows(0, 1, 0.5f, -20, 8, clean, 0.5f, 1, 0.6f)); Assert.Equal(0, GlowPlants.Grows(0, 1, 0.5f, 2, 8, clean, 50, 1, 0.6f)); Assert.Equal(0, GlowPlants.Grows(0, 1, 0.5f, -20, 0.2f, clean, 50, 1, 0.6f));
        Assert.Equal(0, GlowPlants.Grows(0, 0, 0.5f, -20, 8, clean, 50, 1, 0.6f)); Assert.Equal(0, GlowPlants.Grows(0, float.NaN, 0.5f, -20, 8, clean, 50, 1, 0.6f)); Assert.Equal(0, GlowPlants.Grows(0, 1, 0.5f, -20, 8, new Vector4(float.NaN), 50, 1, 0.6f));
        var vert = File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside", "shaders", "ground_plants.vert"));
        Assert.Equal(GlowPlants.DeadSoil, float.Parse(Regex.Match(vert, @"#define DEAD_SOIL ([0-9.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), 4);
        var models = Path.Combine(Repo(), "assets", "models");
        foreach (var s in GlowPlants.Species)
        {
            var near = Dirtside.Assets.GlbLoader.Load(Path.Combine(models, $"glowplant_{s}.glb")); var far = Dirtside.Assets.GlbLoader.Load(Path.Combine(models, $"glowplant_{s}_far.glb"));
            Assert.True(near.Lods.Count >= 2 && far.Lods.Count >= 1, s); Assert.Contains(near.Lods[0].Parts.SelectMany(p => p.Vertices), v => v.Color.W > 0.5f); // a glow mask
        }
        Assert.Subset(File.ReadAllLines(Path.Combine(Repo(), "tools", "release_needs.txt")).Select(l => l.Trim()).ToHashSet(), GlowPlants.Files().Select(f => "assets/models/" + f).ToHashSet()); // v0.1.2 textdocs: night.txt folded into the one list
    }
}
