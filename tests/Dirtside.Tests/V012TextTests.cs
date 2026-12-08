using System.Text.Json;
using System.Text.RegularExpressions;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>v0.1.2 text sweep (wave 6, textdocs), break checks only, seconds long. Every word a player reads: the screens' code, the rules' words, war.json, settings.json, the
/// labels over men (interface.json jobs), the kit's item names, the field book's cards, HOW TO PLAY.md and the download's read-me. None says "Rounds", names another game, or
/// uses a name v0.1.2 removed; no label (a button, a key, a job, an item, a building or make's name) is sentence-length. Each was seen failing once on purpose
/// (docs/reports/v012-textdocs.md).</summary>
public class V012TextTests
{
    /// <summary>The most words in a label: a key, a hover job, an item, a building, make, recipe or kit name.</summary>
    public const int LabelWords = 4;
    /// <summary>The most words on a button (the longest today: "Make it fit (blood is lost)").</summary>
    public const int ButtonWords = 6;

    private static readonly Regex Rounds = new(@"(?<![.{\w])Rounds\b", RegexOptions.IgnoreCase),
        Games = new(@"Company of Heroes|Call to Arms|Factorio|Helldivers|Warhammer|Defilade|Age of Empires|War Thunder|Starship Troopers|Tyranid|Astra Militarum|Mixamo|Men of War", RegexOptions.IgnoreCase),
        // Names v0.1.2 took out of the game (the menu's "New war" and "New battle", the cargo truck, the works' "Stand still", the scrapped food, belts and power, the tutorial).
        // The menu's names keep their capitals (a panel's id "page new war" is code); the rest in any case.
        Gone = new(@"\bNew war\b|\bNew battle\b|Play this battle|(?i:\bcargo trucks?\b|\bStands? still\b|\bmess hall\b|\brations\b|\bstarving\b|\binserters?\b|\bsplitters?\b|\bconveyor|\bbelts?\b|\bsteam engines?\b|\bsonic fence|\boffshore pump|\btutorial\b|\bbug block\b)"),
        Hole = new(@"\{[^{}]*\}"), Button = new("\\bButton\\w*\\([^\"()]*\"((?:[^\"\\\\]|\\\\.)*)\"");

    private static bool Players(string where) => !where.StartsWith("PlaySmoke", StringComparison.Ordinal) && !where.StartsWith("Dev", StringComparison.Ordinal) && !where.StartsWith("ProblemReport", StringComparison.Ordinal);

    /// <summary>Every player word: the shared list (war.json, settings.json, the screens' code, the rules' war words, HOW TO PLAY), the rules' battle words, and the v0.1.2 data
    /// a player reads (jobs over men, item names, the field book) and the download's read-me.</summary>
    internal static IEnumerable<(string Where, string Text)> Words()
    {
        var repo = B5ContractsTests.Repo();
        foreach (var w in V011TextTests.Words()) yield return w;
        var how = 0; foreach (var line in File.ReadLines(Path.Combine(repo, "HOW TO PLAY.md"))) { how++; yield return ($"HOW TO PLAY.md:{how}", line); }
        var read = 0; foreach (var line in File.ReadLines(Path.Combine(repo, "tools", "itch_readme.txt"))) { read++; yield return ($"itch_readme.txt:{read}", line); }
        foreach (var l in Labels(repo)) yield return (l.Where, l.Text);
        using var itf = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "interface.json")));
        foreach (var card in itf.RootElement.GetProperty("app").GetProperty("fieldBook").EnumerateObject())
            if (card.Value.TryGetProperty("does", out var d)) yield return ($"interface.json app.fieldBook.{card.Name}.does", d.GetString()!);
    }

    /// <summary>The labels: names shown on a card, tile, key or over a man. Sentence-length is a fault in these.</summary>
    internal static IEnumerable<(string Where, string Text, int Most)> Labels(string repo)
    {
        using (var itf = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "interface.json"))))
        {
            foreach (var j in itf.RootElement.GetProperty("jobs").EnumerateObject()) if (j.Name != "_") yield return ($"interface.json jobs.{j.Name}", j.Value.GetString()!, LabelWords);
            foreach (var card in itf.RootElement.GetProperty("app").GetProperty("fieldBook").EnumerateObject())
                if (card.Value.TryGetProperty("name", out var n)) yield return ($"interface.json app.fieldBook.{card.Name}.name", n.GetString()!, LabelWords);
            yield return ("interface.json app.fieldBookName", itf.RootElement.GetProperty("app").GetProperty("fieldBookName").GetString()!, LabelWords);
        }
        using (var items = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "battle", "items.json"))))
            foreach (var i in items.RootElement.GetProperty("items").GetProperty("list").EnumerateArray()) yield return ("items.json " + i.GetProperty("name").GetString(), i.GetProperty("shown").GetString()!, LabelWords);
        using (var war = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "data", "battle", "war.json"))))
            foreach (var list in new[] { "buildings", "makes", "recipes", "kits" })
                if (war.RootElement.TryGetProperty(list, out var rows)) foreach (var row in rows.EnumerateArray()) if (row.TryGetProperty("shown", out var s) && s.ValueKind == JsonValueKind.String) yield return ($"war.json {list}.shown", s.GetString()!, LabelWords);
        foreach (var k in KeyMap.All.Concat(KeyMap.Camera).Concat(KeyMap.Direct)) yield return ($"KeyMap {k.Deed}", k.Says, LabelWords);
        foreach (var file in Directory.GetFiles(Path.Combine(repo, "src", "Dirtside", "Play"), "*.cs"))
        {
            var name = Path.GetFileName(file); if (!Players(name)) continue; var n = 0;
            foreach (var line in File.ReadLines(file)) { n++; if (line.TrimStart().StartsWith("//")) continue; foreach (Match m in Button.Matches(line)) yield return ($"{name}:{n} button", m.Groups[1].Value, ButtonWords); }
        }
    }

    /// <summary>What is wrong with one player word, or null.</summary>
    internal static string? Fault(string text)
    {
        if (Rounds.IsMatch(text)) return "says Rounds (Ammo, or the good's name)";
        if (Games.IsMatch(text)) return "names another game";
        return Gone.Match(text) is { Success: true } g ? $"uses a name v0.1.2 removed (\"{g.Value}\")" : null;
    }

    /// <summary>What is wrong with one label, or null: too many words, or a sentence (a full stop at its end).</summary>
    internal static string? LabelFault(string text, int most)
    {
        var plain = Hole.Replace(text, "X").Trim(); var words = plain.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(w => w != "/" && w != "|");
        if (words > most) return $"{words} words, at most {most}";
        return plain.EndsWith('.') && !plain.EndsWith("...", StringComparison.Ordinal) ? "a sentence (ends in a full stop)" : null;
    }

    /// <summary>No player word says Rounds, names another game, or uses a removed name. Break: "Rounds" back as the Ammunition works' recipe, or "Factorio" in HOW TO PLAY.</summary>
    [Fact]
    public void Player_words_say_no_rounds_no_game_and_no_removed_name()
    {
        var words = Words().ToList(); Assert.True(words.Count > 3000, $"only {words.Count} words found: the search is broken");
        var bad = words.Select(w => Fault(w.Text) is { } why ? $"{w.Where}: {why}: {w.Text}" : null).OfType<string>().ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(40)));
        // The check itself can fail; plain English stays.
        Assert.NotNull(Fault("Rounds")); Assert.NotNull(Fault("Holding 3. Waiting for rounds")); Assert.NotNull(Fault("Like Age of Empires")); Assert.NotNull(Fault("Following: cargo truck"));
        Assert.NotNull(Fault("New war")); Assert.NotNull(Fault("Belts and inserters")); Assert.Null(Fault("page new war")); Assert.Null(Fault("{m.Rounds} shots")); Assert.Null(Fault("Felt in a new game.")); Assert.Null(Fault("Laser cartridges")); Assert.Null(Fault("Barbed wire"));
    }

    /// <summary>Every label is short and no sentence. Break: a job label "He is carrying goods to the nearest supply depot."</summary>
    [Fact]
    public void Labels_stay_short()
    {
        var labels = Labels(B5ContractsTests.Repo()).ToList(); Assert.True(labels.Count > 250, $"only {labels.Count} labels found: the search is broken");
        var bad = labels.Select(l => LabelFault(l.Text, l.Most) is { } why ? $"{l.Where}: {why}: {l.Text}" : null).OfType<string>().ToList();
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        Assert.NotNull(LabelFault("He is carrying goods to the nearest supply depot", LabelWords)); Assert.NotNull(LabelFault("Hauling iron.", LabelWords));
        Assert.Null(LabelFault("Hauling {good}", LabelWords)); Assert.Null(LabelFault("Save as...", ButtonWords));
    }
}
