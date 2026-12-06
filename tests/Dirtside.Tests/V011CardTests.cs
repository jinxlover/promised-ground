using System.Numerics;
using System.Text.RegularExpressions;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track cards (A4 section 5, checks 4, 6 and 8, and the owner's A4.2): the tutorial still finds every tile and button it points at, a label with a price never throws,
/// and every command panel button has its icon on the sheet. Crash and break checks only; each was seen failing once (docs/reports/v011-cards.md).</summary>
public class V011CardTests
{
    private static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null && !File.Exists(Path.Combine(d.FullName, "Dirtside.sln"))) d = d.Parent; return d!.FullName; }

    /// <summary>Every build., make., recipe. and order. name the tutorial points at is still called by the build bar, the ship's panel, the ammunition works' panel and a rifle squad's panel.</summary>
    [Fact]
    public void The_tutorials_targets_are_still_called()
    {
        var wanted = Regex.Matches(File.ReadAllText(Path.Combine(Root(), "src", "Dirtside", "Play", "Tutorial.cs")), "\"((?:build|make|recipe|order|kit)\\.[a-z_]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        Assert.Contains("make.squad", wanted); Assert.Contains("build.mine", wanted);
        using var d = new B5PanelTests.Desk(); var p = d.Paper; var called = new HashSet<string>(); var w = d.C.War!;
        d.Frame(keys: "B"); d.Frame(); Assert.True(d.Bar.Open); called.UnionWith(p.Called); d.Frame(keys: "Escape"); // the build bar's one list
        d.Click(d.Man(d.Rifles.Number).Id); called.UnionWith(p.Called); d.Click(d.Man(d.Engineers.Number).Id); called.UnionWith(p.Called); // a rifle squad's command panel, an Engineer team's
        var panels = new WarPanels(d.C); void Draw(int building) { d.C.ChosenBuilding = building; panels.Update(d.C, d.I); p.Called.Clear(); panels.Draw(d.C, p); called.UnionWith(p.Called); }
        Draw(w.War.Ours); Assert.Contains("make.squad", p.Called); // the ship's make tiles
        var all = new BuildingNow[1300]; var n = w.CopyBuildings(all); var kinds = w.BuildingKinds; var works = Array.FindIndex(all, 0, n, b => b.Side == Side.Humans && b.Built >= 1 && kinds[b.Kind].Name == "ammo_works");
        Assert.True(works >= 0, "the starter kit's ammunition works"); Draw(all[works].Number); Assert.Contains("recipe.rounds", p.Called);
        var lost = wanted.Where(x => !called.Contains(x)).ToList(); Assert.True(lost.Count == 0, "the tutorial points at names nothing calls now: " + string.Join(", ", lost));
    }

    /// <summary>A stand-in window that checks every number it is given is a number.</summary>
    private sealed class Paper : IUi
    {
        public readonly List<string> Words = [], Pictures = []; public Vector2 Size => new(1920, 1080);
        private static void Fine(Vector2 v) => Assert.True(float.IsFinite(v.X) && float.IsFinite(v.Y), $"not a number: {v}");
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Words.Add(text);
        public bool Button(string text, float width = 0) => false; public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false;
        public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false; public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { Fine(at); Assert.True(float.IsFinite(size) && size > 0); Words.Add(text); }
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { Fine(at); Fine(size); } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) => Words.Add(text);
        public bool Icon(string name, Vector2 at, float size, Vector4? tint = null) { Fine(at); Assert.True(float.IsFinite(size) && size > 0); Pictures.Add(name); return true; }
    }

    /// <summary>Check 8: a label line with a price, without one, with an all-zero price and with the sheet missing is measured and drawn without a throw; with the sheet the price is icons,
    /// without it words. The build bar's placing label in a window with no icons says its price in words.</summary>
    [Fact]
    public void A_label_with_a_price_never_throws()
    {
        static float Measure(string s, float size) => s.Length * size * 0.5f; var sheet = (Func<string, bool>)(_ => true); var ink = new Vector4(1);
        LabelLine[] lines = [new("Mine", ink, 15, new Cost(30, 0, 0, 0), 20), new("Mine", ink), new("Bank", ink, 15, new Cost(0, 0, 0, 0), 0), new("", ink, 14, new Cost(1, 2, 3, 4, 5, 6, 7, 8, 9), 600), new("Belt: 5 tiles, each", ink, 0.5f, new Cost(0, 0, 0, 0, Steel: 3)), new("Mine", ink, 15, new Cost(30, 5, 0, 0), 20, _ => 0)];
        foreach (var l in lines)
            foreach (var has in new[] { sheet, null, _ => false })
            {
                var paper = new Paper(); var wide = l.Wide(Measure, has); Assert.True(float.IsFinite(wide) && wide >= 0); l.Draw(paper, new Vector2(10, 10), 0.5f, Measure, has);
                if (l.Price is { } price && has == sheet) foreach (var g in CostCard.Goods) if (price[g] > 0) Assert.Contains(CostCard.IconOf(g), paper.Pictures);
                if (l.Price is not null && has != sheet) Assert.Empty(paper.Pictures);
                if (l.Price is null) Assert.True(wide == Measure(l.Text, l.Size));
            }
        var labels = new Labels(); labels.Say("plan", new Vector2(100, 100), Labels.Chosen, [new LabelLine("", ink, 14, new Cost(1, 0, 0, 0))]); // a price alone is kept
        using var d = new B5PanelTests.Desk(); const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; var bar = typeof(WarBar);
        void Plan(string words, Cost? price, float seconds) { bar.GetMethod("Say1", any)!.Invoke(d.Bar, [words, price, seconds]); d.Paper.Words.Clear(); bar.GetMethods(any).First(m => m.Name == "SayPlan" && m.GetParameters().Length == 4).Invoke(d.Bar, [d.C, d.Paper, Vector2.Zero, 2f]); }
        Plan("Mine", new Cost(30, 0, 0, 0), 20); Assert.Contains("Mine 30 iron, 20 s", d.Paper.Words); Plan("Bank", new Cost(0, 0, 0, 0), 0); Assert.Contains("Bank free", d.Paper.Words); Plan("Not on ore", null, 0); Assert.Contains("Not on ore", d.Paper.Words);
    }

    /// <summary>The owner (A4.2): every command panel button has its icon beside its word, so every button of every kind's panel, and the formation row, is on the sheet.</summary>
    [Fact]
    public void Every_panel_button_has_its_icon()
    {
        var places = UiPass.ReadIconPlaces(File.ReadAllText(Path.Combine(Root(), "assets", "ui", "icons", "atlas.json")));
        var names = Enum.GetValues<Commands.PanelKind>().SelectMany(Commands.ButtonsOf).Concat(Commands.FormationIcons).Distinct().ToList(); Assert.Contains("order.move", names);
        var missing = names.Where(n => !places.ContainsKey(n)).ToList(); Assert.True(missing.Count == 0, "no icon on the sheet for: " + string.Join(", ", missing) + " (tools/icons/make_icons.py)");
    }
}
