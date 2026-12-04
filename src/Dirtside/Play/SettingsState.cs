using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

/// <summary>What the player has changed: numbers set by hand, and the big handles that move many at once. Everything else is the game's own.</summary>
public sealed class SettingsState
{
    private static readonly Lazy<BattleNumbers> Shared = new(() => { var s = new PlaySetup(); return BattleNumbers.Own(s.Bugs, s.Men); });
    private static readonly JsonSerializerOptions Plain = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static BattleNumbers Known => Shared.Value;
    public BattleNumbers Numbers { get; } = Shared.Value;

    /// <summary>Where presets, what was used last, and the battle files made from it are kept. Tests and the window's script point it elsewhere.</summary>
    public static string Usual { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dirtside");
    public string Home { get; }
    public string Presets => Path.Combine(Home, "presets");
    private string Last => Path.Combine(Home, "last.json");

    // By hand: the value before the handles multiply it. Kept: put back to the game's own although a handle moves it.
    private readonly Dictionary<string, float> _hand = [], _handles = [], _now = []; private readonly HashSet<string> _kept = []; private readonly Dictionary<string, (BattleHandle Handle, float Power)[]> _movedBy;

    /// <summary>Grows with every change.</summary>
    public int Version { get; private set; }
    /// <summary>The numbers that differ from the game's own, as the rules take them.</summary>
    public Dictionary<string, float> Changed { get; private set; } = [];

    public SettingsState(string? home = null)
    {
        Home = home ?? Usual; _movedBy = Numbers.Handles.SelectMany(h => h.Moves.Select(m => (m.Number.Key, h, m.Power))).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Select(x => (x.h, x.Power)).ToArray()); Work();
    }

    public float this[BattleNumber n] => _now[n.Key];
    public float this[BattleHandle h] => _handles.GetValueOrDefault(h.Id, 1);
    private float Factor(BattleNumber n) { var f = 1f; if (_movedBy.TryGetValue(n.Key, out var by)) foreach (var (h, p) in by) f *= MathF.Pow(this[h], p); return f; }

    public void Set(BattleNumber n, float v)
    {
        v = n.Round(v); _hand.Remove(n.Key); _kept.Remove(n.Key); var f = Factor(n); if (v == n.Own) { if (f != 1) _kept.Add(n.Key); } else _hand[n.Key] = v / f; Work();
    }

    public void Set(BattleHandle h, float v)
    {
        v = Math.Clamp(MathF.Round(v, 2), h.Least, h.Most); if (MathF.Abs(v - 1) < 0.005f) { _handles.Remove(h.Id); foreach (var (n, _) in h.Moves) _kept.Remove(n.Key); } else _handles[h.Id] = v; Work();
    }

    public void Reset() { _hand.Clear(); _handles.Clear(); _kept.Clear(); Work(); }
    /// <summary>One tab back to the game's own, whatever the handles say.</summary>
    public void Reset(string tab) { foreach (var n in Numbers.All) if (n.Tab == tab) { _hand.Remove(n.Key); _kept.Remove(n.Key); if (Factor(n) != 1) _kept.Add(n.Key); } Work(); }

    private void Work()
    {
        var changed = new Dictionary<string, float>(); foreach (var n in Numbers.All)
        {
            var v = n.Own; if (!_kept.Contains(n.Key)) { var f = Factor(n); if (f != 1 || _hand.ContainsKey(n.Key)) v = n.Round(_hand.GetValueOrDefault(n.Key, n.Own) * f); }
            _now[n.Key] = v; if (v != n.Own) changed[n.Key] = v;
        }
        Changed = changed; Version++;
    }

    // ---- Files

    public JsonObject ToJson(string note = "")
    {
        static JsonObject Table(Dictionary<string, float> d) { var o = new JsonObject(); foreach (var (k, v) in d.OrderBy(x => x.Key, StringComparer.Ordinal)) o[k] = v; return o; }
        static JsonArray Words(IEnumerable<string> l) { var a = new JsonArray(); foreach (var w in l) a.Add((JsonNode)w); return a; }
        return new JsonObject { ["date"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), ["note"] = note, ["handles"] = Table(_handles), ["numbers"] = Table(_hand), ["kept"] = Words(_kept.Order(StringComparer.Ordinal)), ["in words"] = Words(Lines()) };
    }

    /// <summary>Takes what it knows; numbers that a newer game no longer has are passed over, wild ones are brought within their ends.</summary>
    public void FromJson(JsonNode? j)
    {
        static bool Number(JsonNode? n, out float v) { v = 0; return n is JsonValue x && x.TryGetValue(out v) && float.IsFinite(v); }
        _hand.Clear(); _handles.Clear(); _kept.Clear(); if (j is JsonObject)
        {
            if (j["handles"] is JsonObject hs) foreach (var (k, n) in hs) if (Numbers.Handles.FirstOrDefault(h => h.Id == k) is { } h && Number(n, out var v)) _handles[k] = Math.Clamp(v, h.Least, h.Most);
            if (j["numbers"] is JsonObject ns) foreach (var (k, n) in ns) if (Numbers.Find(k) is not null && Number(n, out var v)) _hand[k] = v;
            if (j["kept"] is JsonArray ks) foreach (var n in ks) if (n is JsonValue x && x.TryGetValue(out string? k) && Numbers.Find(k!) is not null) _kept.Add(k!);
        }
        Work();
    }

    /// <summary>Null, or what went wrong.</summary>
    public string? Save(string name, string note)
    {
        var bad = Path.GetInvalidFileNameChars(); var file = string.Concat(name.Trim().Select(ch => bad.Contains(ch) ? '-' : ch)).TrimEnd('.', ' '); if (file == "") return "Give it a name first."; return Put(Path.Combine(Presets, file + ".json"), ToJson(note));
    }

    public string? Load(string path)
    {
        try { FromJson(JsonNode.Parse(File.ReadAllText(path))); return null; } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return "That file can't be read: " + e.Message; }
    }

    /// <summary>What can be loaded, newest first.</summary>
    public List<(string Path, string Name, string Date, string Note)> List()
    {
        var l = new List<(string, string, string, string)>(); if (!Directory.Exists(Presets)) return l; foreach (var f in new DirectoryInfo(Presets).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc))
            try { var j = JsonNode.Parse(File.ReadAllText(f.FullName)) as JsonObject; l.Add((f.FullName, Path.GetFileNameWithoutExtension(f.Name), j?["date"]?.ToString() ?? "", j?["note"]?.ToString() ?? "")); } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return l;
    }

    public string? SaveLast() => Put(Last, ToJson());
    public void LoadLast() { if (File.Exists(Last)) Load(Last); }

    private static string? Put(string path, JsonObject j)
    {
        // Written beside it first: whatever happens meanwhile, the old one or the new one is whole.
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path + ".new", j.ToJsonString(Plain)); File.Move(path + ".new", path, overwrite: true); return null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "It could not be saved: " + e.Message; }
    }

    /// <summary>The folder of battle files a new battle starts from, written now; null when the game's own will do.</summary>
    public string? MakeBattleFiles() { if (!Changed.Keys.Any(k => !k.StartsWith("battle."))) return null; var folder = Path.Combine(Home, "battle"); Numbers.Write(folder, Changed); return folder; }

    /// <summary>For the first battle after the game is started: the size and the numbers the player used last time, or the setup as it is.</summary>
    public static PlaySetup LastUsed(PlaySetup setup)
    {
        try { var s = new SettingsState(); if (!File.Exists(s.Last)) return setup; s.LoadLast(); return setup with { Bugs = (int)s[s.Numbers.Find("battle.bugs")!], Men = (int)s[s.Numbers.Find("battle.men")!], Data = s.MakeBattleFiles() }; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return setup; }
    }

    // ---- In words

    /// <summary>"Rifle damage: 27 -> 40".</summary>
    public IEnumerable<string> Lines() { foreach (var n in Numbers.All) if (this[n] != n.Own) yield return $"{n.Name}: {n.Text(n.Own)} -> {n.Text(this[n])}"; }

    /// <summary>For the clipboard: what was changed, by tab, with the names the files use behind it.</summary>
    public string Readable()
    {
        var b = new StringBuilder("My Dirtside changes\r\n"); foreach (var h in Numbers.Handles) if (this[h] != 1) b.Append(CultureInfo.InvariantCulture, $"{h.Name}: {this[h] * 100:0} %\r\n");
        foreach (var tab in Numbers.Tabs) { var first = true; foreach (var n in Numbers.All) if (n.Tab == tab && this[n] != n.Own) { if (first) b.Append($"\r\n{tab}\r\n"); first = false; b.Append($"  {n.Name}: {n.Text(n.Own)} -> {n.Text(this[n])}   ({n.Key})\r\n"); } }
        if (Changed.Count == 0) b.Append("Nothing: everything is the game's own.\r\n"); return b.ToString();
    }
}
