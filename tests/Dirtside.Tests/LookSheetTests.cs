using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dirtside.Sim.Battle;
using Xunit;

namespace Dirtside.Tests;

/// <summary>Item 32 (look-sheet W1): the planet's look comes from planet.json only, a missing key stops the load by name, the shaders' colour slots match the data,
/// and Dirtside.Tool heights writes the game's land for Blender. Crash checks: no picture, no graphics card.</summary>
public sealed class LookSheetTests
{
    private static string Repo() { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Dirtside.sln"))) d = Path.GetDirectoryName(d)!; return d; }

    [Fact]
    public void The_look_loads_and_a_missing_key_fails_by_name()
    {
        var look = BattleData.Load().Look; Assert.Equal(BattleData.PlanetLook.ColourNames.Length, look.Colours.Length);
        var planet = JsonNode.Parse(File.ReadAllText(Path.Combine(Repo(), "data", "battle", "planet.json")))!;
        foreach (var key in new[] { "sun", "haze", "grassDamp", "stoneChalk", "mapWater" })
        {
            var cut = planet.DeepClone(); Assert.True(cut["look"]!.AsObject().Remove(key));
            var e = Assert.ThrowsAny<Exception>(() => BattleData.ReadLook(JsonSerializer.Deserialize<JsonElement>(cut.ToJsonString())));
            Assert.Contains(key, e.Message, StringComparison.OrdinalIgnoreCase);
        }
        var shortColour = planet.DeepClone(); shortColour["look"]!["ash"] = new JsonArray(0.1, 0.1);
        Assert.Contains("ash", Assert.ThrowsAny<Exception>(() => BattleData.ReadLook(JsonSerializer.Deserialize<JsonElement>(shortColour.ToJsonString()))).Message);
    }

    [Fact]
    public void The_shaders_colour_slots_match_the_data()
    {
        var glsl = File.ReadAllText(Path.Combine(Repo(), "src", "Dirtside", "shaders", "lighting.glsl"));
        Assert.Equal(BattleData.PlanetLook.Slots, int.Parse(Regex.Match(glsl, @"#define LOOK_SLOTS (\d+)").Groups[1].Value));
        var defines = Regex.Matches(glsl, @"#define LOOK_([A-Z_]+) (\d+)").Where(m => m.Groups[1].Value != "SLOTS").ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));
        var names = BattleData.PlanetLook.ColourNames; Assert.Equal(names.Length, defines.Count);
        for (var i = 0; i < names.Length; i++) Assert.Equal(i, defines[Regex.Replace(names[i], "([A-Z])", "_$1").ToUpperInvariant()]);
        Assert.Equal(0, System.Runtime.CompilerServices.Unsafe.SizeOf<Dirtside.Render.FrameConstants>() % 16);
    }

    [Fact]
    public void Heights_writes_a_file_of_the_right_size_for_a_small_seed()
    {
        var tool = Directory.GetFiles(Path.Combine(Repo(), "src", "Dirtside.Tool", "bin"), "Dirtside.Tool.dll", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        Assert.True(tool is not null, "build src/Dirtside.Tool first");
        var to = Path.Combine(Path.GetTempPath(), "dirtside-heights-" + Environment.ProcessId);
        try
        {
            var run = Process.Start(new ProcessStartInfo("dotnet", $"\"{tool}\" heights --seed 3 --size small --at front --across 120 --step 4 --out \"{to}\"") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
            var said = run.StandardOutput.ReadToEnd() + run.StandardError.ReadToEnd(); Assert.True(run.WaitForExit(120_000)); Assert.True(run.ExitCode == 0, said);
            const int n = 31; Assert.Equal(64 + n * n * 10, new FileInfo(to + ".bin").Length);
            using var head = File.OpenRead(to + ".bin"); var magic = new byte[8]; head.ReadExactly(magic); Assert.Equal("DSLAND1\0", System.Text.Encoding.ASCII.GetString(magic));
            var json = JsonDocument.Parse(File.ReadAllText(to + ".json")).RootElement; Assert.Equal(n, json.GetProperty("n"u8).GetInt32());
        }
        finally { foreach (var f in new[] { to + ".bin", to + ".json" }) if (File.Exists(f)) File.Delete(f); }
    }
}
