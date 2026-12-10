using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dirtside.Sim.Battle;

/// <summary>When a changed number is felt: at once, when somebody next loads, or only in a new battle.</summary>
public enum Acts : byte { Now, Next, New }

/// <summary>One number of the battle files, described for a player. Key: file.part.number. Least, Most, Step and Own are as in the files; show them times <see cref="Shown"/>.</summary>
public sealed record BattleNumber(string Key, string Name, string Means, string Tab, string Group, float Own, float Least, float Most, float Step, bool Whole, bool Percent, Acts Acts, bool More)
{
    public float Shown => Percent ? 100 : 1;
    /// <summary>The nearest value the slider can stand on; the game's own value always is one.</summary>
    public float Round(float v)
    {
        v = Math.Clamp(v, Least, Most); if (MathF.Abs(v - Own) < Step * 0.5f) return Own; var r = (float)Math.Round(Math.Round(v / (double)Step) * Step, 4); return Math.Clamp(Whole ? MathF.Round(r) : r, Least, Most);
    }
    public string Text(float v) => (v * Shown).ToString("0.####", CultureInfo.InvariantCulture) + (Percent ? " %" : "");
}

/// <summary>A handle that moves many numbers together: each becomes its value times the handle to the power beside it.</summary>
public sealed record BattleHandle(string Id, string Name, string Means, float Least, float Most, (BattleNumber Number, float Power)[] Moves);

/// <summary>Every number of the battle files with its description (settings.json), and battle numbers made from changed ones.</summary>
public sealed class BattleNumbers
{
    public IReadOnlyList<string> Tabs { get; } public IReadOnlyList<BattleNumber> All { get; } public IReadOnlyList<BattleHandle> Handles { get; }
    /// <summary>What is wrong between the files and their descriptions. Empty, or a test fails.</summary>
    public IReadOnlyList<string> Faults { get; }
    private readonly Dictionary<string, BattleNumber> _byKey = []; private readonly Dictionary<string, JsonNode> _files = [];

    /// <summary>The game's own, as built in. Bugs, men: the size of an ordinary battle.</summary>
    public static BattleNumbers Own(int bugs, int men) => new(FileNames().ToDictionary(n => n, n => BattleData.Read(n + ".json")), BattleData.Read("settings.json"), bugs, men);

    /// <summary>All battle files that hold numbers for the rules.</summary>
    private static IEnumerable<string> FileNames() => Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith("battle.") && n.EndsWith(".json")).Select(n => n[7..^5]).Where(n => n is not ("settings" or "bastion")).Order();

    public BattleNumbers(IReadOnlyDictionary<string, JsonElement> files, JsonElement settings, int bugs, int men)
    {
        var faults = new List<string>(); var found = new Dictionary<string, (float Own, bool Whole)>(); Faults = faults;
        foreach (var (name, file) in files) { _files[name] = JsonNode.Parse(file.GetRawText())!; Collect(name, file, typeof(BattleData), found, faults); }
        found["battle.bugs"] = (bugs, true); found["battle.men"] = (men, true); Tabs = settings.GetProperty("tabs").EnumerateArray().Select(t => t.GetString()!).ToArray(); var who = settings.GetProperty("who"); foreach (var w in who.EnumerateObject()) _called[w.Name] = Word(w.Value, "many"); var all = new List<BattleNumber>();
        var unused = new HashSet<string>(); foreach (var p in settings.GetProperty("unused").EnumerateArray()) { var fits = Fit(p.GetString()!, found.Keys); if (fits.Length == 0) faults.Add($"settings.json calls {p} unused, but no file has such a number"); unused.UnionWith(fits); }
        foreach (var g in settings.GetProperty("groups").EnumerateArray())
        {
            var lines = g.GetProperty("numbers").EnumerateObject().Select(l => (Key: g.GetProperty("at").GetString() + "." + l.Name, l.Value)).ToArray(); if (!Tabs.Contains(g.GetProperty("tab").GetString()!)) faults.Add($"no tab is called {g.GetProperty("tab")}"); var here = new List<BattleNumber>();
            foreach (var (pattern, line) in lines)
            {
                var fits = Fit(pattern, found.Keys); if (fits.Length == 0) { faults.Add($"settings.json describes {pattern}, but no file has such a number"); continue; }
                foreach (var key in fits) if (!_byKey.ContainsKey(key) && !unused.Contains(key)) { var n = Describe(key, found[key], g, line, who, faults); _byKey[key] = n; here.Add(n); }
            }
            // A group made of several kinds is shown kind by kind.
            all.AddRange(here.GroupBy(n => n.Group).SelectMany(x => x));
        }
        foreach (var p in settings.GetProperty("internal").EnumerateArray())
        {
            var fits = Fit(p.GetString()!, found.Keys); if (fits.Length == 0) faults.Add($"settings.json calls {p} internal, but no file has such a number");
            foreach (var key in fits) if (!_byKey.ContainsKey(key) && !unused.Contains(key)) { var (own, whole) = found[key]; var least = whole ? MathF.Floor(own / 4) : own / 4; var most = own == 0 ? 10 : own * 4; var n = new BattleNumber(key, key, "An inner number. Changing it may look odd.", TabOf(key, who), "Inner numbers", own, least, most, StepFor(most, whole), whole, false, Acts.New, true); _byKey[key] = n; all.Add(n); }
        }
        foreach (var key in found.Keys) if (!_byKey.ContainsKey(key) && !unused.Contains(key)) faults.Add($"{key} is in the files, but settings.json neither describes it nor calls it internal or unused");
        All = all; Handles = settings.GetProperty("handles").EnumerateArray().Select(h =>
        {
            var moves = new List<(BattleNumber, float)>(); foreach (var m in h.GetProperty("moves").EnumerateObject()) { var fits = Fit(m.Name, found.Keys); if (fits.Length == 0) faults.Add($"the handle {h.GetProperty("name")} moves {m.Name}, but no file has such a number"); foreach (var k in fits) if (_byKey.TryGetValue(k, out var n)) moves.Add((n, m.Value.GetSingle())); }
            var r = h.GetProperty("range"); return new BattleHandle(h.GetProperty("id").GetString()!, h.GetProperty("name").GetString()!, Word(h, "means"), r[0].GetSingle(), r[1].GetSingle(), moves.ToArray());
        }).ToArray();
    }

    private readonly Dictionary<string, string> _called = [];
    /// <summary>What people call a kind of body or shell, many of them ("Blade bugs"); "" when nobody said.</summary>
    public string Called(string kind) => _called.GetValueOrDefault(kind, "");

    public BattleNumber? Find(string key) => _byKey.GetValueOrDefault(key);

    /// <summary>The battle's numbers with some of them changed. Keys that no longer exist are passed over. Not for every tick: it reads the files anew.</summary>
    public BattleData Make(IReadOnlyDictionary<string, float> changed) { var made = Files(changed); var d = BattleData.Load(n => made[n[..^5]].Deserialize<JsonElement>()); d.Changed = new Dictionary<string, float>(changed); return d; }

    /// <summary>The same as whole files in a folder, for a battle that starts with them.</summary>
    public void Write(string folder, IReadOnlyDictionary<string, float> changed)
    {
        Directory.CreateDirectory(folder); foreach (var (name, file) in Files(changed)) File.WriteAllText(Path.Combine(folder, name + ".json"), file.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>What a folder of battle files has changed.</summary>
    public Dictionary<string, float> Read(string folder)
    {
        var changed = new Dictionary<string, float>(); var found = new Dictionary<string, (float Own, bool)>(); foreach (var name in _files.Keys) if (File.Exists(Path.Combine(folder, name + ".json"))) Collect(name, BattleData.Read(name + ".json", folder), typeof(BattleData), found, []);
        foreach (var (key, (v, _)) in found) if (_byKey.TryGetValue(key, out var n) && n.Own != v) changed[key] = v; return changed;
    }

    private Dictionary<string, JsonNode> Files(IReadOnlyDictionary<string, float> changed)
    {
        var made = _files.ToDictionary(f => f.Key, f => f.Value.DeepClone());
        foreach (var (key, v) in changed)
        {
            if (!_byKey.TryGetValue(key, out var n) || key.StartsWith("battle.")) continue; var at = key.Split('.'); JsonNode node = made[at[0]];
            for (var i = 1; i < at.Length - 1; i++) node = node is JsonArray a ? a.First(x => (string?)x!["name"] == at[i])! : node[at[i]]!;
            node[at[^1]] = n.Whole ? JsonValue.Create((int)MathF.Round(v)) : JsonValue.Create(v);
        }
        return made;
    }

    /// <summary>Walks a file beside the records it is read into: what no record takes is a fault, and whole numbers are known by their type.</summary>
    private static void Collect(string key, JsonElement e, Type type, Dictionary<string, (float, bool)> found, List<string> faults)
    {
        if (e.ValueKind == JsonValueKind.Number) { found[key] = (e.GetSingle(), type == typeof(int)); return; }
        if (e.ValueKind == JsonValueKind.Array) { var of = type.GetElementType() ?? typeof(object); foreach (var x in e.EnumerateArray()) if (x.ValueKind == JsonValueKind.Object && x.TryGetProperty("name", out var name)) Collect(key + "." + name.GetString(), x, of, found, faults); return; } // v0.3.1: a list of nameless pieces (kills.json bites) has no keys of its own
        if (e.ValueKind != JsonValueKind.Object) return;
        foreach (var p in e.EnumerateObject())
        {
            if (p.Name is "_" or "looks") continue; const BindingFlags any = BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase; var t = type.GetField(p.Name, any)?.FieldType ?? type.GetProperty(p.Name, any)?.PropertyType;
            if (t is null) { faults.Add($"{key}.{p.Name} is in the files, but the rules never read it"); continue; } Collect(key + "." + p.Name, p.Value, t, found, faults);
        }
    }

    private static BattleNumber Describe(string key, (float Own, bool Whole) v, JsonElement group, JsonElement line, JsonElement who, List<string> faults)
    {
        var part = key.Split('.')[^2]; var known = who.TryGetProperty(part, out var w); string Fill(string s) { if (!s.Contains('{')) return s; if (!known) { faults.Add($"settings.json has no 'who' for {part}"); return s; } var many = w.GetProperty("many").GetString()!; return Upper(s.Replace("{many}", many).Replace("{Many}", Upper(many)).Replace("{one}", w.GetProperty("one").GetString())); }
        float least, most; if (line.TryGetProperty("range", out var r)) (least, most) = (r[0].GetSingle(), r[1].GetSingle()); else if (line.TryGetProperty("times", out var t)) (least, most) = (Nice(v.Own * t[0].GetSingle()), Nice(v.Own * t[1].GetSingle())); else (least, most) = (Nice(v.Own / 4), Nice(v.Own * 4));
        if (v.Whole) { least = MathF.Floor(least); most = MathF.Max(least + 1, MathF.Ceiling(most)); } if (v.Own < least || v.Own > most) faults.Add($"{key}: the game's own {v.Own} is outside its range {least} to {most}"); var acts = Word(line, "acts") switch { "" or "now" => Acts.Now, "next" => Acts.Next, "new" => Acts.New, var o => throw new InvalidDataException($"settings.json, {key}: acts can't be {o}") };
        return new BattleNumber(key, Fill(Word(line, "name")), Fill(Word(line, "means")), known && !(group.TryGetProperty("oneTab", out var one) && one.GetBoolean()) ? Word(w, "tab") : group.GetProperty("tab").GetString()!, Fill(group.GetProperty("group").GetString()!), v.Own, least, most, line.TryGetProperty("step", out var s) ? s.GetSingle() : Word(line, "unit") == "%" && most - least >= 0.5f ? 0.01f : StepFor(most - least, v.Whole), v.Whole, Word(line, "unit") == "%", acts, line.TryGetProperty("more", out var m) && m.GetBoolean());
    }

    private static string TabOf(string key, JsonElement who) => who.TryGetProperty(key.Split('.')[^2], out var w) ? Word(w, "tab") : key.StartsWith("planet.") ? "Planet" : key.StartsWith("weapons.howitzer") || key.StartsWith("weapons.mortar") ? "Artillery" : "Weapons";
    private static string Word(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.GetString() ?? "" : "";
    private static string Upper(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static string[] Fit(string pattern, IEnumerable<string> keys) { if (!pattern.Contains('*')) return keys.Contains(pattern) ? [pattern] : []; var r = new Regex("^" + Regex.Escape(pattern).Replace("\\*", "[^.]*") + "$"); return keys.Where(k => r.IsMatch(k)).ToArray(); }
    /// <summary>About four hundred steps from end to end: 1, 2 or 5 and noughts.</summary>
    private static float StepFor(float wide, bool whole) { var s = Nice(wide / 400); return whole ? MathF.Max(1, MathF.Round(s)) : s; }
    private static float Nice(float v) { if (v <= 0) return 0; var p = Math.Pow(10, Math.Floor(Math.Log10(v))); var m = v / p; return (float)((m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * p); }
}
