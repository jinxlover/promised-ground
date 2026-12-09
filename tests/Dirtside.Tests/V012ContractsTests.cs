using System.Text.RegularExpressions;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.2 contracts (C0), the window's side: crash and break checks only, each seconds long (docs/reports/v012-contracts.md). The version reads 0.1.2; no word a player
/// reads says "Rounds" and no button says First (the code's strings, war.json, settings.json; HOW TO PLAY is the docs track's, W6); the new deeds have keys with no clash.
/// Each was seen failing once on purpose.</summary>
public class V012ContractsTests
{
    /// <summary>Check 5: the version is 0.1.5 (was 0.1.4; v0.1.5 is ray tracing, spectate battle and first person), shown "v0.1.5". Break: the props back at 0.1.4.</summary>
    [Fact]
    public void The_version_reads_0_1_5()
    {
        Assert.Equal("0.1.5", GameVersion.Number); Assert.Equal("v0.1.5", GameVersion.Shown);
    }

    /// <summary>Check 3 (the window's side): no player word in the screens' code, the rules' words, war.json or settings.json says "Rounds", and no button or label says "First"
    /// (plain English "first" in a sentence stays); OrderKind has no First. Break: "Research this first" back on the research card.</summary>
    [Fact]
    public void No_rounds_and_no_first_button()
    {
        // A code name (m.Rounds) is not a word; "Select squads first" is plain English; the smoke run's console is not a player's.
        var rounds = new Regex(@"(?<![.{\w])Rounds\b", RegexOptions.IgnoreCase); var first = new Regex(@"^First\b(?! start)|\bFirst:|[Tt]his first|First already");
        var bad = B5ContractsTests.PlayerWords(B5ContractsTests.Repo()).Where(w => !w.Where.StartsWith("HOW TO PLAY", StringComparison.Ordinal) && !w.Where.StartsWith("PlaySmoke", StringComparison.Ordinal)
            && (rounds.IsMatch(w.Text) || first.IsMatch(w.Text.Trim())))
            .Select(w => $"{w.Where}: {w.Text}").ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad)); Assert.False(Enum.IsDefined(typeof(OrderKind), "First"));
    }

    /// <summary>The new deeds (v0.1.2) have keys, in both layouts; no two commander deeds share one; no camera deed takes a commander deed's key but the pair shared by design
    /// (E: entrench with a squad selected, turn right with nothing selected); none is reserved. Break: give "unload" the key of "move".</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void New_deeds_have_keys_with_no_clash(bool wasd)
    {
        var map = new KeyMap(wasd); var seen = new Dictionary<string, string>();
        foreach (var (deed, _, _, _) in KeyMap.All) { var key = map[deed]; Assert.False(seen.TryGetValue(key, out var other), $"{deed} and {other} both use {key}"); seen[key] = deed; Assert.DoesNotContain(key, KeyMap.Reserved(wasd)); }
        foreach (var deed in (string[])["entrench", "stance.stand", "stance.crouch", "stance.prone", "getcrate", "unload", "reverse", "pipette", "floorup", "floordown", "packup", "tow", "inventory", "idle.labourers"])
            Assert.False(string.IsNullOrEmpty(map[deed]), deed);
        Assert.DoesNotContain(KeyMap.All, a => a.Deed == "work");
        var camera = new HashSet<string>();
        foreach (var (deed, _, _, _) in KeyMap.Camera)
        {
            var key = map[deed]; Assert.True(camera.Add(key), $"{deed}: {key} twice among the camera's deeds"); Assert.DoesNotContain(key, KeyMap.Reserved(wasd));
            if (seen.TryGetValue(key, out var other)) Assert.Contains(KeyMap.SharedByDesign, p => p.A == other && p.B == deed || p.A == deed && p.B == other);
        }
    }
}
