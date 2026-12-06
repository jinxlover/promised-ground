using System.Text.RegularExpressions;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>v0.1.1 text sweep (items 8, 13, 16, note 29), break checks only: no player word names another game, nothing says "waits for", every waiting message is
/// "Waiting for X", and news lines and key labels stay short. Player words are B5ContractsTests.PlayerWords (war.json, settings.json, src/Dirtside/Play, src/Dirtside.Sim/War)
/// plus the rules' battle words (src/Dirtside.Sim/Battle); the developer's pages and smoke scripts are not the player's. Each check was seen failing once (docs/reports/v011-textsweep.md).</summary>
public class V011TextTests
{
    /// <summary>The longest news line or line by the pointer (Tell and Say), in characters, an interpolation hole counting as one.</summary>
    public const int LongestLine = 60;
    /// <summary>The most words in a key's label on the keys page (C0's rule for item 8).</summary>
    public const int LabelWords = 4;

    private static readonly Regex Games = new("Company of Heroes|Call to Arms|Factorio|Helldivers|Warhammer|Defilade", RegexOptions.IgnoreCase),
        WaitsFor = new(@"\bwaits for\b", RegexOptions.IgnoreCase), Waiting = new(@"^(Holding \S+\. )?Waiting for \S"), Hole = new(@"\{[^{}]*\}"),
        Literal = new("\"((?:[^\"\\\\]|\\\\.)*)\""), Line = new("\\b(?:Tell\\(NewsKind\\.\\w+,\\s*|Say\\()\\$?\"((?:[^\"\\\\]|\\\\.)*)\"");

    private static bool Players(string where) => !where.StartsWith("HOW TO PLAY", StringComparison.Ordinal) && !where.StartsWith("PlaySmoke", StringComparison.Ordinal) && !where.StartsWith("Dev", StringComparison.Ordinal);

    /// <summary>Every player word: the shared list, and the rules' battle words.</summary>
    internal static IEnumerable<(string Where, string Text)> Words()
    {
        var repo = B5ContractsTests.Repo();
        foreach (var w in B5ContractsTests.PlayerWords(repo)) if (Players(w.Where)) yield return w;
        foreach (var file in Directory.GetFiles(Path.Combine(repo, "src", "Dirtside.Sim", "Battle"), "*.cs"))
        {
            var n = 0; foreach (var line in File.ReadLines(file))
            {
                n++; if (line.TrimStart().StartsWith("//")) continue;
                foreach (Match m in Literal.Matches(line)) if (m.Groups[1].Value.Contains(' ')) yield return ($"{Path.GetFileName(file)}:{n}", m.Groups[1].Value);
            }
        }
    }

    /// <summary>What is wrong with one player word, or null.</summary>
    internal static string? Fault(string text)
    {
        if (Games.IsMatch(text)) return "names another game";
        if (WaitsFor.IsMatch(text)) return "says \"waits for\"";
        var plain = Hole.Replace(text, "X"); var at = plain.IndexOf("Waiting for", StringComparison.Ordinal); if (at < 0) return null;
        if (plain.TrimEnd().EndsWith("Waiting for", StringComparison.Ordinal)) plain = plain.TrimEnd() + " X"; // a beginning the code finishes ("Waiting for " + names)
        return Waiting.IsMatch(plain) ? null : "a waiting message that isn't \"Waiting for X\"";
    }

    /// <summary>No player word names another game, says "waits for", or waits in other words than "Waiting for X".</summary>
    [Fact]
    public void Player_words_name_no_game_and_wait_plainly()
    {
        var bad = Words().Select(w => Fault(w.Text) is { } why ? $"{w.Where}: {why}: {w.Text}" : null).OfType<string>().ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        Assert.NotNull(Fault("Mine waits for goods")); Assert.NotNull(Fault("Short of iron. Waiting for iron")); Assert.Null(Fault("Holding {0}. Waiting for rounds"));
    }

    /// <summary>Every news line and every line by the pointer is at most <see cref="LongestLine"/> characters; every key label at most <see cref="LabelWords"/> words.</summary>
    [Fact]
    public void News_lines_and_key_labels_stay_short()
    {
        var repo = B5ContractsTests.Repo(); var bad = new List<string>(); var lines = 0;
        foreach (var folder in new[] { Path.Combine("src", "Dirtside", "Play"), Path.Combine("src", "Dirtside.Sim", "War"), Path.Combine("src", "Dirtside.Sim", "Battle") })
            foreach (var file in Directory.GetFiles(Path.Combine(repo, folder), "*.cs"))
            {
                var name = Path.GetFileName(file); if (!Players(name)) continue; var n = 0;
                foreach (var line in File.ReadLines(file))
                {
                    n++; if (line.TrimStart().StartsWith("//")) continue;
                    foreach (Match m in Line.Matches(line)) { lines++; var t = Hole.Replace(m.Groups[1].Value, "X"); if (t.Length > LongestLine) bad.Add($"{name}:{n}: {t.Length} letters: {t}"); }
                }
            }
        Assert.True(lines > 50, $"only {lines} news lines found: the search is broken");
        foreach (var k in KeyMap.All) if (k.Says.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(w => w != "/") > LabelWords) bad.Add($"KeyMap {k.Deed}: {k.Says}");
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
