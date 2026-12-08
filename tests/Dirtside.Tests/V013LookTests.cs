using System.Numerics;
using System.Text.Json;
using Dirtside.Places;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Xunit;

namespace Dirtside.Tests;

/// <summary>v0.1.3 look track: crash and break checks only (no game run). Each was seen failing once (docs/reports/v013-look.md).</summary>
public sealed class V013LookTests
{
    private static string Repo() { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Dirtside.sln"))) d = Path.GetDirectoryName(d)!; return d; }

    /// <summary>#8/#32, #44, #25/#27: the new numbers load, are finite and above 0, each has its settings line, and the shaders use them.
    /// Break: drop the "lakeMoon" settings line.</summary>
    [Fact]
    public void The_night_lake_and_bolt_numbers_load_and_are_used()
    {
        var look = BattleData.Load().Look; var day = look.Day!; var bolts = look.Bolts!;
        foreach (var v in new[] { day.OursFill, day.OursRim, day.OursPlaces, day.LakeMoon, bolts.OnSurfaces, bolts.Soft }) Assert.True(float.IsFinite(v) && v > 0, $"a v0.1.3 look number is {v}");
        Assert.True(look.WaterMirror is > 0 and <= 1);
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo(), "data", "battle", "settings.json")));
        var text = settings.RootElement.GetRawText();
        foreach (var key in new[] { "\"oursFill\"", "\"oursRim\"", "\"oursPlaces\"", "\"lakeMoon\"", "\"onSurfaces\"", "\"soft\"" }) Assert.Contains(key, text);
        string Shader(string f) => File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside", "shaders", f));
        Assert.Contains("oursAtNight(", Shader("crowd.frag")); Assert.Contains("oursAtNight(", Shader("place.frag")); Assert.Contains("frame.nightSeen.w", Shader("ground.frag"));
        Assert.Contains("boltAir.z", Shader("lighting.glsl"));
    }

    /// <summary>#22: in a war the view starts north up, as the New Game map and the minimap draw it (map -Z up the window, +X to the right).
    /// Break: NorthYaw 90.</summary>
    [Fact]
    public void North_is_up_in_a_war_as_on_the_maps()
    {
        var camera = new OrbitCamera { YawDeg = PlayCamera.NorthYaw, PitchDeg = 50, ViewWidthMetres = 200 };
        var f = camera.Forward; var r = camera.Right;
        Assert.True(MathF.Abs(f.X) < 1e-4f && f.Z < -0.1f, $"looks along {f}, not map north (-Z)");
        Assert.True(r.X > 0.999f && MathF.Abs(r.Z) < 1e-4f, $"the window's right is {r}, not map east (+X)");
        Assert.NotEqual(PlayCamera.NorthYaw, PlayCamera.LineYaw); // the battle behind the menu keeps its line across the window
    }

    /// <summary>#7: a click on a known Warren chooses it (never one of ours, an unknown one, a ruin or a bug work with no floors), and a cut Warren tells its floor.
    /// Break: let Commands.Warren take an unknown Warren.</summary>
    [Fact]
    public void A_Warren_is_chosen_and_tells_its_floor()
    {
        BuildingInfo Kind(int n, Side side, Purpose does) => new(n, "k" + n, "K" + n, "", side, does, default, 0, 0, 0, 6, 6, 8, false, "");
        var kinds = new List<BuildingInfo> { Kind(0, Side.Humans, Purpose.Bunker), Kind(1, Side.Bugs, Purpose.Warren), Kind(2, Side.Bugs, Purpose.Warren) };
        BuildingNow B(int n, int kind, Side side, float x, float z, int floors, bool known = true, bool ruin = false) =>
            new(n, kind, side, x, z, 0.3f, 1, 500, 1000, 0, 0, 0, -1, ruin, 0, 0, "", Known: known, Floors: floors);
        var all = new[] { B(1, 0, Side.Humans, 0, 0, 2), B(2, 1, Side.Bugs, 100, 50, 3), B(3, 1, Side.Bugs, -100, 50, 3, known: false), B(4, 2, Side.Bugs, 0, 200, 0), B(5, 1, Side.Bugs, 200, 0, 3, ruin: true) };
        Assert.Equal(2, Commands.Warren(all, kinds, new Vector2(101, 51)));
        Assert.Equal(-1, Commands.Warren(all, kinds, new Vector2(0, 0)));
        Assert.Equal(-1, Commands.Warren(all, kinds, new Vector2(-100, 50)));
        Assert.Equal(-1, Commands.Warren(all, kinds, new Vector2(0, 200)));
        Assert.Equal(-1, Commands.Warren(all, kinds, new Vector2(200, 0)));
        Assert.Equal(-1, Commands.Warren(all, kinds, new Vector2(float.NaN, 3)));
        var was = CutAway.Table;
        try
        {
            var t = new CutTable(4); t.Add(new CutEntry { Id = 2, Side = Side.Bugs, Floors = [0, 3, 6], Top = 9, Cut = 4.8f, Size = 1 }); t.Add(new CutEntry { Id = 9, Floors = [0, 3], Top = 6, Cut = 6, Size = 1 }); CutAway.Table = t;
            Assert.True(CutAway.FloorShown(2, out var floor, out var floors)); Assert.Equal(1, floor); Assert.Equal(3, floors);
            Assert.False(CutAway.FloorShown(9, out _, out _)); Assert.False(CutAway.FloorShown(77, out _, out _));
        }
        finally { CutAway.Table = was; }
    }

    /// <summary>#24 and the changed shaders: every shader compiles (no graphics card), the ore lumps' among them. Break: a typo in ore_lump.frag.</summary>
    [Fact]
    public void The_ore_lumps_and_every_changed_shader_compile()
    {
        var to = Path.Combine(Path.GetTempPath(), "dirtside-v013-look-" + Environment.ProcessId);
        try
        {
            Assert.True(Dirtside.Gfx.ShaderLoader.CompileAll(to) > 50);
            foreach (var f in new[] { "ore_lump.vert", "ore_lump.frag", "ore_lump_depth.vert" }) Assert.True(File.Exists(Path.Combine(Dirtside.Gfx.ShaderLoader.Folder, f)), f);
        }
        finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
        Assert.True(Enum.IsDefined(BoxShape.Lump));
    }
}
