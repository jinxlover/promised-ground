using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Play;

// v0.2.1 contract (E:/Dirtside-data/v021-prep/00-design.md), byte-identical in v021-side and v021-bugui: the bugs' own words, on screen only in a war played as the bugs
// (docs/design/DOCTRINE.md 3c). data/bug_names.json is one flat object, key -> words, found by walking up the folders from the assets as InterfaceData does. A missing file,
// a broken file or a missing key gives the words the caller passes, so nothing breaks without it. Read once.
public static class BugNames
{
    private static Dictionary<string, string>? _words;

    /// <summary>The bugs' words for this key, or <paramref name="usual"/> when the file has none.</summary>
    public static string Shown(string key, string usual) { _words ??= Load(); return _words.TryGetValue(key, out var w) && w.Length > 0 ? w : usual; }

    private static Dictionary<string, string> Load()
    {
        try
        {
            var path = ""; for (var d = new DirectoryInfo(AssetFolder.Find()); d is not null && !File.Exists(path); d = d.Parent) path = Path.Combine(d.FullName, "data", "bug_names.json");
            if (!File.Exists(path)) return new Dictionary<string, string>();
            var all = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path)) ?? new Dictionary<string, JsonElement>(); var words = new Dictionary<string, string>();
            foreach (var (k, v) in all) if (k != "_" && v.ValueKind == JsonValueKind.String) words[k] = v.GetString() ?? ""; return words;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or AssetException) { return new Dictionary<string, string>(); }
    }
}
