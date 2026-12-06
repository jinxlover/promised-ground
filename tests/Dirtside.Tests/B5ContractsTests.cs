using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dirtside.Tests;

/// <summary>Build 5 contracts (C0), crash and break checks only. The words a player reads (items 10 and 16): never "arm"/"arms" (they are inserters) and never a bare "Depot"
/// (it is a supply depot). Each check was seen failing once on purpose (docs/reports/b5-contracts.md).</summary>
public class B5ContractsTests
{
    /// <summary>The repository folder: walked up to from the test's own folder.</summary>
    internal static string Repo()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) return d.FullName;
        throw new DirectoryNotFoundException("Dirtside.sln was not found above " + AppContext.BaseDirectory);
    }

    private static readonly Regex Arm = new(@"\barms?\b", RegexOptions.IgnoreCase), Depot = new(@"\bdepots?\b", RegexOptions.IgnoreCase), Hole = new(@"\{[^{}]*\}");

    /// <summary>What is wrong with one player-facing text, or null. "Call to Arms" (a game's name) and "small arms" are not inserters.</summary>
    internal static string? Fault(string text)
    {
        text = Hole.Replace(text, " "); // interpolation holes are code, not words
        foreach (Match m in Arm.Matches(text)) { var before = text[..m.Index].ToLowerInvariant(); if (!before.EndsWith("call to ") && !before.EndsWith("small ") && !before.EndsWith("small-")) return $"\"{m.Value}\" (say inserter)"; }
        foreach (Match m in Depot.Matches(text)) if (!text[..m.Index].EndsWith("supply ", StringComparison.OrdinalIgnoreCase) && !text[..m.Index].EndsWith("repair ", StringComparison.OrdinalIgnoreCase) && !text[..m.Index].EndsWith("supply or repair ", StringComparison.OrdinalIgnoreCase)) return $"\"{m.Value}\" without \"Supply\""; // the repair depot (Build 5) is its own building
        return null;
    }

    /// <summary>Every player-facing text: the shown names and means in war.json, the names and words of settings.json, the string literals with a space in the screens' code
    /// (src/Dirtside/Play) and the rules' own words (src/Dirtside.Sim/War), and HOW TO PLAY.md.</summary>
    internal static IEnumerable<(string Where, string Text)> PlayerWords(string repo)
    {
        using var war = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "battle", "war.json")));
        foreach (var list in new[] { "buildings", "makes", "recipes", "kits" })
            if (war.RootElement.TryGetProperty(list, out var rows)) foreach (var row in rows.EnumerateArray()) foreach (var field in new[] { "shown", "means" }) if (row.TryGetProperty(field, out var t) && t.ValueKind == JsonValueKind.String) yield return ($"war.json {list}.{field}", t.GetString()!);
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "battle", "settings.json")));
        foreach (var t in Strings(settings.RootElement, "")) yield return ("settings.json " + t.Path, t.Text);
        var code = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
        foreach (var folder in new[] { Path.Combine("src", "Dirtside", "Play"), Path.Combine("src", "Dirtside.Sim", "War") })
            foreach (var file in Directory.GetFiles(Path.Combine(repo, folder), "*.cs"))
            {
                var n = 0; foreach (var line in File.ReadLines(file))
                {
                    n++; if (line.TrimStart().StartsWith("//")) continue;
                    foreach (Match m in code.Matches(line)) if (m.Groups[1].Value.Contains(' ')) yield return ($"{Path.GetFileName(file)}:{n}", m.Groups[1].Value);
                }
            }
        var how = 0; foreach (var line in File.ReadLines(Path.Combine(repo, "HOW TO PLAY.md"))) { how++; yield return ($"HOW TO PLAY.md:{how}", line); }
    }

    /// <summary>The words of settings.json a player reads: who's names, and every name and means (not the "_" notes, keys or tab names that are code).</summary>
    private static IEnumerable<(string Path, string Text)> Strings(JsonElement e, string path)
    {
        if (e.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in e.EnumerateObject())
            {
                if (p.Name == "_") continue;
                if (p.Value.ValueKind == JsonValueKind.String && p.Name is "name" or "means" or "many" or "one" or "says" or "group") yield return (path + "." + p.Name, p.Value.GetString()!);
                else foreach (var t in Strings(p.Value, path + "." + p.Name)) yield return t;
            }
        }
        else if (e.ValueKind == JsonValueKind.Array) { var i = 0; foreach (var x in e.EnumerateArray()) foreach (var t in Strings(x, $"{path}[{i++}]")) yield return t; }
    }

    /// <summary>The version (critic C14): the assembly says 0.1.0 from Directory.Build.props, a player reads "v0.1", and a fix 0.1.1 would read "v0.1.1".</summary>
    [Fact]
    public void The_version_is_0_1_0_shown_v0_1()
    {
        Assert.StartsWith("0.1.0", GameVersion.Number); Assert.StartsWith("0.1.0", GameVersion.Full); Assert.Equal("v0.1", GameVersion.Shown);
        Assert.Equal("v0.1.1", GameVersion.ShownOf("0.1.1")); Assert.Equal("v0.1", GameVersion.ShownOf("0.1.0+abc123")); Assert.Equal("v0.2", GameVersion.ShownOf("0.2.0"));
        Assert.Contains("<Version>0.1.0</Version>", File.ReadAllText(Path.Combine(Repo(), "Directory.Build.props")));
    }

    /// <summary>The frame block every shader shares gained the planet's look (critic C10): every shader still compiles (no graphics card needed), and the look's defaults are today's.</summary>
    [Fact]
    public void Every_shader_compiles_with_the_look_block()
    {
        var to = Path.Combine(Path.GetTempPath(), "dirtside-b5-shaders-" + Environment.ProcessId); try { Assert.True(Dirtside.Gfx.ShaderLoader.CompileAll(to) > 50); } finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
        var look = Dirtside.Sim.Battle.BattleData.Load().Look; Assert.Equal(Dirtside.Scene.SunLight.Dirtside, Dirtside.Scene.SunLight.From(look)); Assert.Equal(Dirtside.Scene.OpenAir.Clear, Dirtside.Scene.OpenAir.From(look));
        Assert.Equal(0, System.Runtime.CompilerServices.Unsafe.SizeOf<Dirtside.Render.FrameConstants>() % 16);
    }

    [Fact]
    public void Players_read_inserter_and_supply_depot()
    {
        var bad = PlayerWords(Repo()).Select(w => (w.Where, w.Text, Fault: Fault(w.Text))).Where(w => w.Fault is not null).Select(w => $"{w.Where}: {w.Fault} in \"{w.Text}\"").ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)));
        // The check itself can fail: these are faults, those are not.
        Assert.NotNull(Fault("Take up belts and arms")); Assert.NotNull(Fault("Build a depot here")); Assert.NotNull(Fault("Depot")); Assert.NotNull(Fault("An Arm"));
        Assert.Null(Fault("Build a supply depot")); Assert.Null(Fault("Supply depots")); Assert.Null(Fault("Call to Arms style")); Assert.Null(Fault("Most inserters: {arms}")); Assert.Null(Fault("an inserter")); Assert.Null(Fault("Research: repair depot"));
    }
}
