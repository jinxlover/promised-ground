using System.Text.Json;
using System.Text.RegularExpressions;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>v0.1.1 contracts (C0), crash and break checks only: the version, the Construction Vehicle's name in every player word, no other game named in the game's strings,
/// and an old key file with the removed options. Each check was seen failing once on purpose (docs/reports/v011-contracts.md).</summary>
public class V011ContractsTests
{
    /// <summary>The assembly says 0.1.1 (Directory.Build.props), a player reads "v0.1.1".</summary>
    [Fact]
    public void The_version_is_0_1_1()
    {
        Assert.Equal("0.1.1", GameVersion.Number); Assert.StartsWith("0.1.1", GameVersion.Full); Assert.Equal("v0.1.1", GameVersion.Shown);
        Assert.Equal("v0.1.1", GameVersion.ShownOf("0.1.1")); Assert.Equal("v0.1", GameVersion.ShownOf("0.1.0+abc123"));
    }

    /// <summary>No "Plough" in war.json's shown names and means, settings.json's names and means, or the rules' and screens' words; the code name plough stays in keys.</summary>
    [Fact]
    public void Plough_is_the_Construction_Vehicle_in_every_word()
    {
        var bad = B5ContractsTests.PlayerWords(B5ContractsTests.Repo()).Where(w => !w.Where.StartsWith("HOW TO PLAY") && w.Text.Contains("Plough", StringComparison.Ordinal)).Select(w => $"{w.Where}: {w.Text}").ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    private static readonly Regex Literal = new(@"""((?:[^""\\]|\\.)*)"""), Games = new("Company of Heroes|Call to Arms|Factorio|Helldivers|Warhammer|Defilade", RegexOptions.IgnoreCase);

    /// <summary>No string in src/Dirtside names another game (comments may name an inspiration; strings may not).</summary>
    [Fact]
    public void No_string_names_another_game()
    {
        var bad = new List<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue; var n = 0;
            foreach (var line in File.ReadLines(file))
            {
                n++; var code = line.TrimStart(); if (code.StartsWith("//")) continue; var cut = code.IndexOf("//", StringComparison.Ordinal); var quote = code.IndexOf('"');
                if (cut >= 0 && (quote < 0 || cut < quote)) code = code[..cut];
                foreach (Match m in Literal.Matches(code)) if (Games.IsMatch(m.Groups[1].Value)) bad.Add($"{Path.GetFileName(file)}:{n}: {m.Value}");
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>A key file written by v0.1 with the three Keys-page options and the "Last alarm" key loads without them, and the keys it changed are kept.</summary>
    [Fact]
    public void An_old_key_file_loads_without_the_removed_options()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dirtside-v011-keys-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { Wasd = true, Keys = new Dictionary<string, string> { ["option.hold"] = "off", ["option.drag"] = "points", ["option.hints"] = "off", ["alarm"] = "End", ["move"] = "N" } }));
            var s = PlaySettings.Load(path); Assert.True(s.Wasd); Assert.NotNull(s.Keys);
            foreach (var gone in (string[])["option.hold", "option.drag", "option.hints", "alarm"]) Assert.False(s.Keys!.ContainsKey(gone), $"{gone} is still there");
            Assert.Equal("N", s.Keys!["move"]); var map = new KeyMap(s.Wasd, s.Keys); Assert.Equal("N", map["move"]); Assert.Equal("Home", map["ship"]); Assert.Equal("W", map["direct.forward"]);
        }
        finally { File.Delete(path); }
    }
}
