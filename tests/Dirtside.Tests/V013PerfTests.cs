using System.Numerics;
using System.Text.RegularExpressions;
using Dirtside.Audio;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Tests;

/// <summary>v0.1.3 perf track (playtests 10-13, 36, 46): quick does-it-break checks of the new pieces. No graphics card, no game run.</summary>
public class V013PerfTests
{
    private static readonly Listener Origin = new(Vector3.Zero, Vector3.UnitZ, 0f);

    private static SoundBank ClickBank(float seconds = 1f)
    {
        var s = new float[(int)(seconds * SoundBank.Rate)]; s[0] = 1f; for (var i = 1; i < 64; i++) s[i] = 0.5f;
        return new SoundBank(SoundTable.Groups().ToDictionary(g => g, _ => new[] { s }));
    }

    private static void Render(Mixer m, float seconds)
    {
        var block = new float[Mixer.Block * 2]; for (var i = 0; i < (int)MathF.Ceiling(seconds * Mixer.Rate / Mixer.Block); i++) m.Render(block, 1f, Origin);
    }

    /// <summary>Point lights binned by ground square: no light that reaches a point is ever missing from its square's bits, lights out of view are dropped, and the
    /// C# frame block still matches the shader's (the grid sits right after the lights, the tile count is the same).</summary>
    [Fact]
    public void Point_light_squares_never_miss_a_light_and_match_the_shader()
    {
        var c = new FrameConstants(); var rng = new Random(13); const int n = 32;
        for (var i = 0; i < n; i++) { c.PointLights[i * 2] = new Vector4(rng.NextSingle() * 300 - 150, rng.NextSingle() * 6, rng.NextSingle() * 300 - 150, 3 + rng.NextSingle() * 40); c.PointLights[i * 2 + 1] = new Vector4(1, 1, 1, 0); }
        PointLightTiles.Tiles(ref c, n);
        for (var k = 0; k < 20000; k++)
        {
            var p = new Vector3(rng.NextSingle() * 400 - 200, rng.NextSingle() * 10, rng.NextSingle() * 400 - 200); var bits = PointLightTiles.At(c, p);
            for (var i = 0; i < n; i++) { var l = c.PointLights[i * 2]; if (Vector3.DistanceSquared(new Vector3(l.X, l.Y, l.Z), p) < l.W * l.W) Assert.True((bits >> i & 1) != 0, $"light {i} reaches {p} but its square leaves it out"); }
        }
        // In view and out of view: the camera looks at the middle; a light 5 km behind it lights nothing seen.
        var camera = new OrbitCamera { ViewWidthMetres = 300 }; var view = camera.ViewProj(16 / 9f); var eye = camera.Position(16 / 9f);
        var d = new FrameConstants { Jitter = new Vector4(0, 0, 0, 2) }; d.PointLights[0] = new Vector4(camera.Focus, 20); d.PointLights[1] = new Vector4(1, 0, 0, 0);
        var behind = eye + Vector3.Normalize(eye - camera.Focus) * 5000; d.PointLights[2] = new Vector4(behind, 20); d.PointLights[3] = new Vector4(0, 1, 0, 0);
        PointLightTiles.Bin(ref d, view); Assert.Equal(1f, d.Jitter.W); Assert.Equal(new Vector4(1, 0, 0, 0), d.PointLights[1]); Assert.NotEqual(0u, PointLightTiles.At(d, camera.Focus));
        // The frame block: a whole number of vec4s, under the 64 KB a uniform block may hold, the grid after the lights, the tiles after the grid.
        var size = System.Runtime.CompilerServices.Unsafe.SizeOf<FrameConstants>(); Assert.Equal(0, size % 16); Assert.True(size < 65536, $"frame block {size} bytes");
        int Off(string f) => (int)System.Runtime.InteropServices.Marshal.OffsetOf<FrameConstants>(f);
        Assert.Equal(Off(nameof(FrameConstants.PointLights)) + FrameLighting.MaxPointLights * 2 * 16, Off(nameof(FrameConstants.PointGrid)));
        Assert.Equal(Off(nameof(FrameConstants.PointGrid)) + 16, Off(nameof(FrameConstants.PointTiles)));
        Assert.Equal(Off(nameof(FrameConstants.PointTiles)) + FrameLighting.PointTiles * FrameLighting.PointTiles * 4, Off(nameof(FrameConstants.SunTiles)));
        var glsl = File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside", "shaders", "lighting.glsl"));
        Assert.Equal(FrameLighting.PointTiles, int.Parse(Regex.Match(glsl, @"#define POINT_TILES (\d+)").Groups[1].Value));
        Assert.Matches(@"pointLights\[MAX_POINT_LIGHTS \* 2\];[^\n]*\n(\s*//[^\n]*\n)*\s*vec4 pointGrid;[^\n]*\n\s*uvec4 pointTiles\[POINT_TILES \* POINT_TILES / 4\];[^\n]*\n(\s*//[^\n]*\n)*\s*uvec4 sunTiles", glsl);
    }

    /// <summary>A squad's volley, one sound in one spot: the copies join the first (louder), take no voices, and nothing has to give way.</summary>
    [Fact]
    public void A_volley_in_one_spot_merges_into_one_voice()
    {
        var def = SoundTable.Weapons["rifle_a"].Shot; var m = new Mixer(ClickBank(), []) { Live = true }; m.Seek(0f, Origin);
        for (var i = 0; i < 40; i++) Assert.True(m.Add(new Cue(def, 0f, new Vector3(20f + i % 5 * 0.4f, 0f, i / 5 * 0.4f), i, $"shot {i}")));
        Render(m, 0.3f);
        Assert.True(m.Stats.Merged >= 30, $"{m.Stats.Merged} merged"); Assert.Equal(0, m.Stats.Dropped + m.Stats.Stolen); Assert.True(m.ActiveVoices <= def.MaxVoices);
        Render(m, 2f); Assert.Equal(0, m.ActiveVoices); // and it ends
    }

    /// <summary>The mixer full of one common sound far apart (nothing to merge): one rare sound, the quietest of all, still gets a voice; the cap holds.</summary>
    [Fact]
    public void A_rare_sound_wins_a_voice_over_many_copies_of_a_common_one()
    {
        var common = SoundTable.Munitions["mortar_81_he"] with { MaxVoices = 1000, Class = 2, Layers = null }; var rare = SoundTable.Munitions["howitzer_155_he"] with { MaxVoices = 1000, Class = 2, Layers = null, LevelDb = common.LevelDb, RefMetres = common.RefMetres, Category = common.Category }; // as loud as one of them, but farther
        var m = new Mixer(ClickBank(40f), []) { Live = true }; m.Seek(0f, Origin);
        for (var i = 0; i < Mixer.MaxVoices; i++) { var (sin, cos) = MathF.SinCos(MathF.Tau * i / Mixer.MaxVoices); m.Add(new Cue(common, 0f, new Vector3(sin, 0f, cos) * 1000f, i, $"common {i}")); } // round the ears, too far apart to merge
        Render(m, 4f); Assert.Equal(Mixer.MaxVoices, m.ActiveVoices); Assert.Equal(0, m.Stats.Merged); // all of them have arrived and play
        m.Add(new Cue(rare, m.SceneTime, new Vector3(0f, 0f, 1500f), 999, "rare")); Render(m, 6f);
        Assert.Contains(m.Playing, p => p.Label == "rare"); Assert.True(m.ActiveVoices <= Mixer.MaxVoices);
    }

    /// <summary>The kept shadows' key, now kept in the same arrays: the same key keeps, any change or a forgetting redraws.</summary>
    [Fact]
    public void The_shadow_key_keeps_and_redraws_as_before()
    {
        var cache = new ShadowCache(); Matrix4x4[] m = [Matrix4x4.Identity, Matrix4x4.CreateScale(2)]; List<long> v = [1, 2];
        Assert.True(cache.NeedsRedraw(m, v)); Assert.False(cache.NeedsRedraw(m, v));
        v[1] = 3; Assert.True(cache.NeedsRedraw(m, v)); Assert.False(cache.NeedsRedraw(m, v));
        v.Add(4); Assert.True(cache.NeedsRedraw(m, v)); m[0] = Matrix4x4.CreateScale(3); Assert.True(cache.NeedsRedraw(m, v)); Assert.False(cache.NeedsRedraw(m, v));
        cache.Invalidate(); Assert.True(cache.NeedsRedraw(m, v));
    }

    private static string Repo() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }
}
