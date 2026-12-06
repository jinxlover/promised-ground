using System.Runtime.CompilerServices;
using System.Text.Json;
using Works_ = Dirtside.Sim.Factory.Works;

namespace Dirtside.Sim.Factory;

[InlineArray(6)] public struct Six { private int _0; }
[InlineArray(4)] public struct Four { private int _0; }

public enum Does : byte { Belt, Splitter, BridgeIn, BridgeOut, Arm, Post, Pipe, Tank, Store, Extractor, Machine, Engine, House, Mess, Study, Armoury, Aid, Grave, Pod, Watch }

/// <summary>A thing humans can build. Amounts of liquid are counted in hundredths everywhere.</summary>
public sealed record Building(string Name, Does Does, int W, int H, float Height, bool Solid, (int Item, int Count)[] Cost, float Work, float Kw, float Burn, string Runs, int Reach, int Holds, int Beds, float Supply,
    int Cover)
{
    public int Kind { get; init; }
    /// <summary>Belts only: how far an item moves in a tick, 240 to the tile.</summary>
    public int Speed { get; init; }
}

public sealed record Recipe(int Index, string Name, string Machine, int Ticks, (int Item, int Count)[] In, (int Item, int Count)[] Out, bool Poor, int Stage);
public sealed record Raw(int Item, string Extractor, float PerMinute, bool Living);
public sealed record Study(string Name, (int Item, int Count)[] Cost, string[] Needs, string[] Unlocks);

/// <summary>All the numbers of the game's making side, read once from data/. Items, kinds and recipes get their places in their lists here.</summary>
public sealed class Catalog
{
    private readonly Dictionary<string, int> _item = new(), _kind = new(), _recipe = new(); private readonly Dictionary<string, Building> _building = new();
    public List<string> Items { get; } = ["nothing"];
    [Save.Made("a war yard's catalog has none; the colony's reads them from data/")] public List<KindInfo> Kinds { get; } = [];
    public List<Recipe> Recipes { get; } = [];
    public List<Building> Buildings { get; } = [];
    public Dictionary<int, Raw> Raws { get; } = [];
    public List<Study> Studies { get; } = [];
    public HashSet<string> StartRecipes { get; } = [];
    public bool[] Liquid { get; }
    public int[] FuelKj { get; }
    [Save.Made("read from data/ again; a war yard's catalog has none")] public JsonElement Works { get; }
    [Save.Made("read from data/ again; a war yard's catalog has none")] public JsonElement Bugs { get; }
    [Save.Made("read from data/ again; a war yard's catalog has none")] public JsonElement Plan { get; }
    [Save.Made("read from data/ again; a war yard's catalog has none")] public JsonElement Names { get; }
    public string Folder { get; }
    /// <summary>The works' own numbers (works.json in the colony; the war's data for a yard): ticks of an arm's swing, a post's reach and cover, a bridge's reach, a plain belt's speed.</summary>
    public int ArmTicks { get; }
    public int PostReach { get; }
    public int PostCover { get; }
    public int BridgeReach { get; }
    public int BeltSpeed { get; }
    /// <summary>Items that go bad.</summary>
    public List<int> Spoils { get; } = [];

    public int Item(string name) => _item.TryGetValue(name, out var i) ? i : throw new InvalidDataException($"No item called '{name}'.");
    public int Kind(string name) => _kind.TryGetValue(name, out var i) ? i : throw new InvalidDataException($"No kind called '{name}'.");
    public Building Building(string name) => _building.TryGetValue(name, out var b) ? b : throw new InvalidDataException($"No building called '{name}'.");
    /// <summary>A trailing ~ is the poorer way of making the same thing, as in the research list.</summary>
    public Recipe Recipe(string name) => _recipe.TryGetValue(name, out var r) ? Recipes[r] : throw new InvalidDataException($"No recipe called '{name}'.");
    public Building MachineFor(Recipe r) => Buildings.First(b => b.Does == Does.Machine && b.Runs == r.Machine);
    /// <summary>Also finds "Name~" when the plain name doesn't exist.</summary>
    public bool HasRecipe(string name) => _recipe.ContainsKey(name);

    public static string FindData()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "data", "recipes.json"))) return Path.Combine(d.FullName, "data");
        throw new DirectoryNotFoundException("data/recipes.json was not found above " + AppContext.BaseDirectory);
    }

    public Catalog(string? folder = null)
    {
        Folder = folder ?? FindData(); var r = Read("recipes.json"); Works = Read("factory/works.json"); Bugs = Read("factory/bug_industry.json"); Plan = Read("factory/human_plan.json"); Names = Read("factory/names.json");
        ArmTicks = Works.GetProperty("arm_ticks").GetInt32(); PostReach = Works.GetProperty("post_reach").GetInt32(); PostCover = Works.GetProperty("post_cover").GetInt32(); BridgeReach = Works.GetProperty("bridge_reach").GetInt32(); BeltSpeed = Works.GetProperty("belt_speed").GetInt32();
        foreach (var p in r.GetProperty("raw").EnumerateObject()) AddItem(p.Name);
        foreach (var x in r.GetProperty("recipes").EnumerateArray()) foreach (var o in x.GetProperty("outputs").EnumerateObject()) AddItem(o.Name);
        foreach (var x in Bugs.GetProperty("items").EnumerateArray()) AddItem(x.GetString()!);
        Liquid = new bool[Items.Count]; FuelKj = new int[Items.Count];
        foreach (var l in r.GetProperty("liquids").EnumerateArray()) Liquid[Item(l.GetString()!)] = true;
        foreach (var f in Works.GetProperty("fuels").EnumerateObject()) FuelKj[Item(f.Name)] = f.Value.GetInt32();
        foreach (var p in r.GetProperty("raw").EnumerateObject())
            Raws[Item(p.Name)] = new Raw(Item(p.Name), p.Value.GetProperty("extractor").GetString()!, p.Value.GetProperty("rate").GetSingle(), p.Value.GetProperty("kind").GetString() == "L");
        foreach (var x in r.GetProperty("recipes").EnumerateArray())
        {
            var poor = x.GetProperty("poor").GetBoolean(); var name = x.GetProperty("main").GetString()! + (poor ? "~" : "");
            var rec = new Recipe(Recipes.Count, name, x.GetProperty("machine").GetString()!, x.GetProperty("time").GetInt32() * World.Second, Scaled(x.GetProperty("inputs")), Scaled(x.GetProperty("outputs")), poor, x.GetProperty("stage").GetInt32());
            if (rec.In.Length > 6 || rec.Out.Length > 4) throw new InvalidDataException(name + ": too many kinds in or out.");
            Recipes.Add(rec); if (!_recipe.TryAdd(name, rec.Index)) { var n = 2; while (!_recipe.TryAdd(name + n, rec.Index)) n++; }   // a second way with the same name becomes "Name2"
        }
        foreach (var x in Works.GetProperty("buildings").EnumerateArray())
        {
            string S(string k) => x.TryGetProperty(k, out var v) ? v.GetString()! : ""; float F(string k, float d = 0) => x.TryGetProperty(k, out var v) ? v.GetSingle() : d; int I(string k, int d = 0) => (int)F(k, d);
            var does = Enum.Parse<Does>(S("does").Replace("_", ""), true); var name = S("name"); var solid = !x.TryGetProperty("solid", out var sv) || sv.GetBoolean(); if (does is Does.Belt or Does.BridgeIn or Does.BridgeOut or Does.Splitter) solid = false;
            var b = new Building(name, does, I("w"), I("h"), F("height"), solid, Amounts(x.GetProperty("cost")), F("work"), F("kw"), F("burn"), S("runs") + S("digs"), I("reach", does == Does.Arm ? 1 : 0), I("holds"), I("beds"), F("supply"), I("cover"))
            { Kind = AddKind(name, Side.Humans, true, MathF.Max(I("w"), I("h")) * Map.Tile * 0.5f, F("height"), ["plain"]), Speed = I("speed", Works.GetProperty("belt_speed").GetInt32()) };
            if (b.Cost.Length > 4) throw new InvalidDataException(name + ": costs more than four kinds."); Buildings.Add(b); _building.Add(name, b);
        }
        var jobs = Works.GetProperty("jobs").EnumerateArray().Select(j => j.GetString()!).ToArray();
        AddKind("colonist", Side.Humans, false, 0.35f, 1.75f, jobs); AddKind("soldier_rifle", Side.Humans, false, 0.4f, 1.8f, ["standard"]);
        foreach (var x in Bugs.GetProperty("trades").EnumerateArray()) AddKind(x.GetProperty("body").GetString()!, Side.Bugs, false, x.GetProperty("radius").GetSingle(), x.GetProperty("height").GetSingle(), Shells);
        foreach (var x in Bugs.GetProperty("chambers").EnumerateArray()) AddKind(x.GetProperty("name").GetString()!, Side.Bugs, true, x.GetProperty("radius").GetSingle(), x.GetProperty("height").GetSingle(), ["plain"]);
        foreach (var x in Bugs.GetProperty("small_places").EnumerateArray()) AddKind(x.GetProperty("name").GetString()!, Side.Bugs, true, x.GetProperty("radius").GetSingle(), x.GetProperty("height").GetSingle(), Shells);
        foreach (var n in new[] { "ore_patch", "trees", "stream" }) AddKind(n, Side.Nobody, true, 1.5f, 1, ["plain"]);
        foreach (var x in Works.GetProperty("spoil").EnumerateArray()) Spoils.Add(Item(x.GetString()!));
        var res = Read("research.json"); foreach (var s in res.GetProperty("start").EnumerateArray()) StartRecipes.Add(s.GetString()!);
        var packs = res.GetProperty("studies");
        foreach (var t in res.GetProperty("techs").EnumerateObject())
            Studies.Add(new Study(t.Name, t.Value.GetProperty("cost").EnumerateObject().Where(c => packs.TryGetProperty(c.Name, out _)).Select(c => (Item(packs.GetProperty(c.Name).GetString()!), c.Value.GetInt32())).ToArray(),
                t.Value.GetProperty("needs").EnumerateArray().Select(n => n.GetString()!).ToArray(), t.Value.GetProperty("unlocks").EnumerateArray().Select(n => n.GetString()!).ToArray()));
    }

    /// <summary>The names of a war yard's buildings (<see cref="ForWar"/>).</summary>
    public const string Belt = "belt", Arm = "arm", WarStore = "war store";

    /// <summary>A war yard's catalog (Build 4): its items are the war's goods (item i is goods i, so an arm can use a war building's own store), and it knows three things:
    /// a belt (one tile, a plain belt's speed: one tile a second), an arm (one tile, reach one), and a war building's store (its size is the building's own, its arrays the building's).
    /// Prices, build times and power are the war's (data/battle/works.json and war.json), not the catalog's.</summary>
    public static Catalog ForWar(IReadOnlyList<string> goods, int armTicks) => new(goods, armTicks);

    /// <summary>For loading a saved war's yard catalog: what was saved is filled in after.</summary>
    private Catalog() { Folder = ""; Liquid = []; FuelKj = []; }

    private Catalog(IReadOnlyList<string> goods, int armTicks)
    {
        Folder = ""; Items.Clear(); foreach (var g in goods) Items.Add(g); for (var i = 0; i < Items.Count; i++) _item.TryAdd(Items[i], i); Liquid = new bool[Items.Count]; FuelKj = new int[Items.Count];
        ArmTicks = Math.Max(2, armTicks); BridgeReach = 4; BeltSpeed = Works_.TileLong / World.Second; PostReach = 1; PostCover = 1;
        void Add(Building b) { Buildings.Add(b); _building.Add(b.Name, b); }
        Add(new Building(Belt, Does.Belt, 1, 1, 0.3f, false, [], 1, 0, 0, "", 0, 0, 0, 0, 0) { Speed = BeltSpeed });
        Add(new Building(Arm, Does.Arm, 1, 1, 1, true, [], 1, 0, 0, "", 1, 0, 0, 0, 0));
        Add(new Building(WarStore, Does.Store, 1, 1, 3, true, [], 0, 0, 0, "", 0, 0, 0, 0, 0));
    }

    public static readonly string[] Shells = StandIn.Shells;
    private JsonElement Read(string file) { using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, file))); return d.RootElement.Clone(); }
    private void AddItem(string n) { if (_item.TryAdd(n, Items.Count)) Items.Add(n); }
    private int AddKind(string n, Side s, bool place, float r, float h, string[] looks)
    { if (!_kind.TryAdd(n, Kinds.Count)) throw new InvalidDataException($"Two kinds called '{n}'."); Kinds.Add(new KindInfo(n, s, place, r, h, looks, !place && s == Side.Bugs ? StandIn.BugParts : [])); return Kinds.Count - 1; }
    public (int, int)[] Amounts(JsonElement e) => e.EnumerateObject().Select(p => (Item(p.Name), p.Value.GetInt32())).ToArray();
    private (int, int)[] Scaled(JsonElement e) => e.EnumerateObject().Select(p => (Item(p.Name), p.Value.GetInt32() * (Liquid[Item(p.Name)] ? 100 : 1))).ToArray();
}
