using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track icons (A4 section 5, checks 1, 3, 4, 5, 7; check 2 is tools/test_icons.py): the one icon sheet holds everything the player can make, build, fit,
/// hold or order; it is sound at every mip level the game makes; prices, tiles and cards never throw and show every good; no sheet is no crash.</summary>
public class V011IconTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }
    private static string Sheet => Path.Combine(Root(), "assets", "ui", "icons");

    /// <summary>A stand-in window: keeps what was written and which pictures were asked for, and checks every number is finite.</summary>
    private sealed class Paper : IUi
    {
        public readonly List<string> Words = [], Pictures = [];
        public Vector2 Size => new(1920, 1080);
        private static void Fine(Vector2 v) => Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y), $"not a number: {v}");
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { }
        public void Text(string text, Vector4? colour = null, float size = 15) => Words.Add(text);
        public bool Button(string text, float width = 0) { Words.Add(text); return false; } public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { Fine(at); Assert.True(float.IsFinite(size) && size > 0); Words.Add(text); }
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { Fine(at); Fine(size); } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
        public bool Icon(string name, Vector2 at, float size, Vector4? tint = null) { Fine(at); Assert.True(float.IsFinite(size) && size > 0); Pictures.Add(name); return true; }
    }

    private static Dictionary<string, Vector4> Places() => UiPass.ReadIconPlaces(File.ReadAllText(Path.Combine(Sheet, "atlas.json")));

    /// <summary>What must be on the sheet: every good, the marks, every kit, research icon, humans building, make and vehicle recipe of war.json, and every command panel button.</summary>
    public static IEnumerable<string> Wanted()
    {
        foreach (var g in Enum.GetValues<Good>()) if (g != Good.None) { yield return CostCard.IconOf(g); yield return CostCard.SmallIconOf(g); }
        foreach (var m in (string[])[CostCard.Clock, CostCard.Crew, CostCard.Power, CostCard.FreeMark]) yield return m;
        using var war = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "data", "battle", "war.json"))); var r = war.RootElement;
        var humans = r.GetProperty("buildings"u8).EnumerateArray().Where(b => b.GetProperty("side"u8).GetString() == "humans").Select(b => b.GetProperty("name"u8).GetString()!).ToHashSet();
        foreach (var b in humans) yield return "card.building." + b;
        foreach (var m in r.GetProperty("makes"u8).EnumerateArray())
            if (m.GetProperty("made"u8).GetString() == "research") yield return m.GetProperty("icon"u8).GetString()!;
            else if (m.TryGetProperty("at"u8, out var at) && humans.Contains(at.GetString()!)) yield return "card.make." + m.GetProperty("name"u8).GetString();
        foreach (var x in r.GetProperty("recipes"u8).EnumerateArray()) { var makes = x.GetProperty("makes"u8).GetString(); yield return makes == "none" ? "card.recipe." + x.GetProperty("name"u8).GetString() : "good." + makes; }
        foreach (var k in r.GetProperty("kits"u8).EnumerateArray()) yield return "kit." + k.GetProperty("name"u8).GetString();
        foreach (Match o in Regex.Matches(File.ReadAllText(Path.Combine(Root(), "docs", "CONTRACTS.md")), @"`((?:order|formation)\.[a-z_]+)`")) yield return o.Groups[1].Value;
    }

    /// <summary>Check 1, the owner's rule: everything has its icon or picture on the sheet the game reads.</summary>
    [Fact]
    public void EveryThingHasItsIconOrPicture()
    {
        var places = Places(); var missing = Wanted().Distinct().Where(n => !places.ContainsKey(n)).ToList();
        Assert.True(missing.Count == 0, "no icon or picture on the sheet for: " + string.Join(", ", missing) + " (tools/icons/make_icons.py)");
    }

    /// <summary>Check 3: every place lies inside the sheet, none overlap, the picture is the size the json says (at most 4096 square), and the gap is still 2 px at the smallest level.</summary>
    [Fact]
    public void TheSheetIsSound()
    {
        var json = File.ReadAllText(Path.Combine(Sheet, "atlas.json")); var (places, gap, levels) = UiPass.ReadIconSheet(json); using var doc = JsonDocument.Parse(json);
        int w = doc.RootElement.GetProperty("width"u8).GetInt32(), h = doc.RootElement.GetProperty("height"u8).GetInt32();
        var png = File.ReadAllBytes(Path.Combine(Sheet, "atlas.png")); int pw = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], ph = png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23];
        Assert.Equal((w, h), (pw, ph)); Assert.True(w <= 4096 && h <= 4096, $"{w} x {h}"); Assert.InRange(levels, 1, 4);
        Assert.True(gap >> (levels - 1) >= 2, $"a gap of {gap} px is {gap / (float)(1 << (levels - 1))} px at the smallest of {levels} levels; it must stay 2");
        var boxes = places.Select(p => (p.Key, L: p.Value.X * w, T: p.Value.Y * h, R: p.Value.Z * w, B: p.Value.W * h)).ToList();
        foreach (var b in boxes) Assert.True(b.L >= 0 && b.T >= 0 && b.R <= w + 0.01f && b.B <= h + 0.01f && b.R > b.L && b.B > b.T, $"{b.Key} lies outside the sheet");
        for (var i = 0; i < boxes.Count; i++) for (var j = i + 1; j < boxes.Count; j++)
        {
            var (a, b) = (boxes[i], boxes[j]); var apart = MathF.Max(MathF.Max(a.L - b.R, b.L - a.R), MathF.Max(a.T - b.B, b.T - a.B));
            Assert.True(apart >= gap - 0.01f, $"{a.Key} and {b.Key} are {apart} px apart; the sheet says {gap}");
        }
    }

    /// <summary>Check 4: a price, a tile and a card never throw: nothing in it, every good at once, a name not on the sheet, an empty reason, a 60-letter name; with the sheet, without it, and through IUi's own words.</summary>
    [Fact]
    public void PricesTilesAndCardsNeverThrow()
    {
        var places = Places(); Func<string, bool>?[] sheets = [places.ContainsKey, null, _ => false]; var longName = new string('W', 60);
        Cost[] costs = [default, new(1, 2, 3, 4, 5, 6, 7, 8, 9), new(9999, 12000, 0, 0, Steel: -3)];
        foreach (var has in sheets) foreach (var cost in costs) foreach (var reason in (string?[])[null, "", "Needs 11 idle workers", longName])
        {
            var p = new Paper(); Func<Good, int> have = g => (int)g;
            var w = CostCard.Row(p, new Vector2(10, 10), cost, 16, have, 40, 11, null, has); Assert.True(float.IsFinite(w) && w > 0);
            CostCard.TileFace(p, new Vector2(0, 0), UiStyle.Tile, "card.make.squad", longName, reason, true, true, cost, have, null, has);
            CostCard.TileFace(p, new Vector2(0, 0), 0, "card.make.nothing", "", reason, false, false, null, null, null, has);
            var size = CostCard.CardFace(p, new Vector2(5, 5), "card.nothing.here", longName, longName + " " + longName, cost, 600, have, 11, reason, null, has); Assert.True(size.X > 0 && size.Y > 0 && float.IsFinite(size.Y));
            IUi plain = new Paper(); plain.Price(cost, 14, have); plain.Tile("card.make.squad", longName, 72, reason); plain.Card("x", longName, "", cost, 0, have);
        }
    }

    /// <summary>Check 5: every good in a price is shown; one of only iron ore, only rockets or only steel is not "Free" (the old bug), and the walk covers every good.</summary>
    [Fact]
    public void EveryGoodInAPriceIsShown()
    {
        Assert.Equal(Enum.GetValues<Good>().Length - 1, CostCard.Goods.Length);
        foreach (var (cost, good) in (ReadOnlySpan<(Cost, Good)>)[(new Cost(0, 0, 0, 0, IronOre: 3), Good.IronOre), (new Cost(0, 0, 0, 0, Rockets: 3), Good.Rockets), (new Cost(0, 0, 0, 0, Steel: 3), Good.Steel), (new Cost(0, 0, 0, 0, Howitzer: 3), Good.Howitzer)])
        {
            var p = new Paper(); CostCard.Row(p, Vector2.Zero, cost, 16, null, 0, 0, null, _ => true);
            Assert.DoesNotContain(CostCard.FreeWord, p.Words); Assert.Contains("x3", p.Words); Assert.Contains(CostCard.IconOf(good), p.Pictures);
            var words = new Paper(); CostCard.Row(words, Vector2.Zero, cost, 16); Assert.Contains("x3", words.Words); Assert.DoesNotContain(CostCard.FreeWord, words.Words); // no sheet: the good's word stands in
        }
        var free = new Paper(); CostCard.Row(free, Vector2.Zero, default, 16); Assert.Contains(CostCard.FreeWord, free.Words);
        var all = new Paper(); CostCard.Row(all, Vector2.Zero, new Cost(1, 1, 1, 1, 1, 1, 1, 1, 1), 16, null, 0, 0, null, _ => true);
        foreach (var g in CostCard.Goods) if (new Cost(1, 1, 1, 1, 1, 1, 1, 1, 1)[g] > 0) Assert.Contains(CostCard.IconOf(g), all.Pictures);
    }

    /// <summary>Review fix: the stores are asked of the war the first time (Tick - long.MinValue wrapped, so they never were, and every price was red).</summary>
    [Fact]
    public void TheStockAsksTheWarTheFirstTime()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0)); var rows = new StockNow[32]; var n = war.CopyStocks(Side.Humans, rows);
        var stock = new CostCard.Stock(); stock.Refresh(war); var any = false;
        for (var i = 0; i < n; i++) { Assert.Equal(Math.Max(0, rows[i].Ready), stock.Have(rows[i].Good)); any |= rows[i].Ready > 0; }
        Assert.True(any, "the war starts with nothing in store");
    }

    /// <summary>Check 7: no sheet, no crash. A folder without the sheet, or with its json broken, gives nothing (words are shown), never an exception.</summary>
    [Fact]
    public void NoSheetIsNoCrash()
    {
        var dir = Directory.CreateTempSubdirectory("dirtside-icons-"); try
        {
            Assert.Null(UiPass.ReadIconFiles(dir.FullName));
            File.WriteAllBytes(Path.Combine(dir.FullName, "atlas.png"), [137, 80, 78, 71]); File.WriteAllText(Path.Combine(dir.FullName, "atlas.json"), "{ \"icons\": { \"good.iron\": [0, 0, 1");
            Assert.Null(UiPass.ReadIconFiles(dir.FullName));
            File.WriteAllText(Path.Combine(dir.FullName, "atlas.json"), "{ \"icons\": { \"good.iron\": [0, 0, \"a\", 1] }, \"gap\": \"x\" }"); var odd = UiPass.ReadIconFiles(dir.FullName);
            Assert.True(odd is null || odd.Value.Levels >= 1);
        }
        finally { dir.Delete(true); }
        Assert.NotNull(UiPass.ReadIconFiles(Sheet));
    }
}
