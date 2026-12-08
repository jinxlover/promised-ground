using System.Numerics;
using System.Reflection;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.3, track hud: does-it-break checks only, each seconds long, each seen failing once with its part broken on purpose (docs/reports/v013-hud.md).
/// Home goes to the ship with the build list open (#1); every research lock reads "Needs Research" (#21); a tile's price stays inside its tile whatever it holds (#28, #31, #38);
/// the build list shows one page at a time, every tile on it with its letter (#45).</summary>
public class V013HudTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Records what is drawn: the words and their left and right edges, the building tiles asked for, and the letters written.</summary>
    private sealed class Paper : IUi
    {
        public readonly List<string> Drawn = []; public readonly HashSet<string> Called = []; public float Left = float.MaxValue, Right = float.MinValue; public Vector2 Size => new(1920, 1080);
        private void Saw(float from, float to) { Assert.True(float.IsFinite(from) && float.IsFinite(to)); Left = MathF.Min(Left, from); Right = MathF.Max(Right, to); }
        public void Call(string name) => Called.Add(name); public void Call(string name, Vector2 at, Vector2 size) => Called.Add(name);
        public bool Button(string text, float width = 0) => false;
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Drawn.Add(text);
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { Drawn.Add(text); Saw(at.X, at.X + CostCard.Guess(text, size)); }
        public bool Icon(string name, Vector2 at, float size, Vector4? tint = null) { Saw(at.X, at.X + size); return true; }
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
        public void Clear() { Drawn.Clear(); Called.Clear(); Left = float.MaxValue; Right = float.MinValue; }
    }

    private static BattleSim War() => BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10) { Colonies = 0 },
        BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));

    /// <summary>#1: the build list open (B, nothing in hand), Home: the view goes to the ship and the ship is chosen, never the old battle look at the fighting.</summary>
    [Fact]
    public void Home_goes_to_the_ship_with_the_build_list_open()
    {
        using var sim = War(); for (var t = 0; t < 20; t++) sim.Step();
        Assert.True(sim.Building(sim.War.Ours, out var ship)); var home = new Vector2(ship.X, ship.Z); var mid = new Vector2(900, 500); Vector2? went = null; var camera = new OrbitCamera { ViewWidthMetres = 300 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = sim, Camera = camera, Setup = new PlaySetup(),
            Begin = _ => { }, Quit = () => { }, Ground = m => home + new Vector2(200, 200) + (m - mid) * 0.25f, Pick = (_, _) => -1, Go = (at, _) => went = at,
        };
        var hand = new PlayCamera(camera, (_, _) => 0f, 2000) { Under = _ => null }; var input = new PlayInput { Dt = 0.05f }; var paper = new Paper();
        using var sight = new WarSight(c); using var bar = new WarBar(c); using var hands = new Commands(c) { CameraHand = hand };
        void Frame(params string[] keys) { input.Mouse = mid; input.Pressed.Clear(); input.Pressed.AddRange(keys); input.OverPanel = false; sight.Update(c, input); bar.Update(c, input); hands.Update(c, input); paper.Clear(); bar.Draw(c, paper); hands.Draw(c, paper); }
        Frame(); Frame(c.Map["build"]); Frame(); Assert.True(c.BarOpen, "the build list didn't open");
        went = null; Frame(c.Map["ship"]); Assert.True(went is { } h && Vector2.Distance(h, home) < 1, $"Home with the list open went to {went}; the ship stands at {home}"); Assert.Equal(ship.Number, c.ChosenBuilding);
    }

    /// <summary>#21: in a new war every locked building, recipe, kit and make reads just "Needs Research" (the Construction Vehicle and the Officer included), and so does the rules' refusal.</summary>
    [Fact]
    public void Every_research_lock_reads_Needs_Research()
    {
        using var sim = War(); sim.Step(); const string Words = "Needs Research";
        var locked = sim.BuildingKinds.Where(k => k.Locked != "").ToArray(); Assert.NotEmpty(locked); foreach (var k in locked) Assert.Equal("Research", k.Locked);
        var o = new Order(OrderKind.Build, -1, 50, 50, 50, 60, locked[0].Number); Assert.Equal(Words, sim.CanBuild(o).Why);
        foreach (var name in (string[])["plough", "officer"]) Assert.Equal(Words, sim.Makes.First(m => m.Name == name).Why);
        foreach (var m in sim.Makes) Assert.True(!m.Why.StartsWith("Needs ", StringComparison.Ordinal) || m.Why is Words or "Needs homes", $"{m.Name}: \"{m.Why}\"");
        foreach (var r in sim.Recipes) Assert.True(r.Locked is "" or "Research", $"{r.Shown}: \"{r.Locked}\"");
    }

    /// <summary>#28, #31, #38: a tile's price, from one good to every good, with icons and with words, on a tile as wide as the Make grid's and narrower: nothing passes the tile's edges.
    /// The Construction Vehicle's four goods take more than one line.</summary>
    [Fact]
    public void A_tiles_price_stays_inside_its_tile()
    {
        var goods = CostCard.Goods.Where(g => g is not Good.Cartridges and not Good.Shells).ToArray(); Func<Good, int> have = _ => 5;
        foreach (var width in (float[])[UiStyle.Tile, UiStyle.Tile * 1.2f, UiStyle.Tile * 0.85f]) foreach (var has in (Func<string, bool>?[])[_ => true, null])
            for (var n = 1; n <= goods.Length; n++)
            {
                var cost = default(Cost); for (var i = 0; i < n; i++) cost = With(cost, goods[i], 10 + 7 * i);
                var p = new Paper(); var at = new Vector2(500, 100); CostCard.TileFace(p, at, width, "card.make.squad", "Clearing squad", null, false, false, cost, have, null, has);
                if (has is not null) Assert.True(p.Left >= at.X - 0.01f && p.Right <= at.X + width + 0.01f, $"{n} goods on a tile {width:0} wide drawn from {p.Left - at.X:0.#} to {p.Right - at.X:0.#}");
                Assert.True(CostCard.TileTall(width, CostCard.PriceLines(cost, width, null, has), 0) >= CostCard.TileTall(width, 1, 0));
            }
        Assert.True(CostCard.PriceLines(new Cost(60, 20, 0, 6, Steel: 15), UiStyle.Tile, null, _ => true) > 1, "the Construction Vehicle's four goods fit one line on a tile");
    }
    private static Cost With(Cost c, Good g, int n) => g switch
    {
        Good.Iron => c with { Iron = n }, Good.Copper => c with { Copper = n }, Good.Coal => c with { Coal = n }, Good.Food => c with { Food = n }, Good.Howitzer => c with { Howitzer = n }, Good.Mortar => c with { Mortar = n },
        Good.IronOre => c with { IronOre = n }, Good.Rockets => c with { Rockets = n }, Good.Steel => c with { Steel = n }, _ => c,
    };

    /// <summary>#45: with every research done the list holds more than twelve; page one shows twelve tiles, each with its letter; Tab shows the rest, each with its letter again.</summary>
    [Fact]
    public void Every_tile_on_a_build_page_has_its_letter()
    {
        using var sim = War(); var w = typeof(BattleSim).GetField("_w", Any)!.GetValue(sim)!; var known = (HashSet<string>)w.GetType().GetField("Known", Any)!.GetValue(w)!; foreach (var m in sim.Makes) if (m.Made == Made.Research) known.Add(m.Name);
        for (var t = 0; t < 20; t++) sim.Step(); var camera = new OrbitCamera { ViewWidthMetres = 300 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = sim, Camera = camera, Setup = new PlaySetup(),
            Begin = _ => { }, Quit = () => { }, Ground = m => m, Pick = (_, _) => -1,
        };
        using var bar = new WarBar(c); var input = new PlayInput { Dt = 0.05f }; var paper = new Paper();
        void Frame(params string[] keys) { input.Pressed.Clear(); input.Pressed.AddRange(keys); input.OverPanel = true; bar.Update(c, input); paper.Clear(); bar.Draw(c, paper); }
        Frame(c.Map["build"]); Frame(); var names = bar.ShownNames; Assert.True(names.Length > WarBar.Letters.Length, $"only {names.Length} buildings in the list");
        int[] Tiles() => [.. Enumerable.Range(0, names.Length).Where(i => paper.Called.Contains("build." + names[i]))];
        for (var page = 0; page < bar.Pages; page++)
        {
            if (page > 0) { Frame("Tab"); Frame(); } var shown = Tiles(); Assert.NotEmpty(shown); Assert.True(shown.Length <= WarBar.Letters.Length, $"page {page + 1} shows {shown.Length} tiles");
            foreach (var i in shown) Assert.True(bar.LetterOf(i) != "", $"{names[i]} on page {page + 1} has no letter");
        }
    }
}
