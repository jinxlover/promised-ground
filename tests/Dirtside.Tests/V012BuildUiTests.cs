using System.Numerics;
using System.Reflection;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.2, track uibuild (wave 4): building and keys. Crash and break checks only, each seconds long, each seen failing once with its part broken on purpose
/// (docs/reports/v012-uibuild.md): a left drag places at the press point facing the drag; a key clash can't be kept while the other deed has no key; the building letters reach a
/// 13th building on page two; a paste orders only the green pieces; undo finds its pieces without a Number; repeat production waits for goods and starts again.</summary>
public class V012BuildUiTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private sealed class Paper : IUi
    {
        public readonly List<string> Drawn = []; public readonly HashSet<string> Called = []; public string? Press, Click; private string _call = ""; public Vector2 Size => new(1920, 1080);
        public void Call(string name) { _call = name; Called.Add(name); } public void Call(string name, Vector2 at, Vector2 size) => Called.Add(name);
        public bool Button(string text, float width = 0) { Drawn.Add(text); var hit = _call != "" && _call == Press || Click is not null && Click == text; if (hit) { Press = null; Click = null; } _call = ""; return hit; }
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y)); return true; } public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Drawn.Add(text);
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { Assert.True(float.IsFinite(at.X + at.Y)); Drawn.Add(text); } public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { }
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) => Assert.True(float.IsFinite(a.X + a.Y + b.X + b.Y)); public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    /// <summary>A small war in a play context whose mouse lies on the ground (as V011BuildBarTests): the window's middle is Origin, a point is 0.25 m.</summary>
    private sealed class Rig : IDisposable
    {
        public readonly BattleSim Sim; public readonly PlayContext C; public readonly WarBar Bar; public readonly Paper Paper = new(); public readonly PlayInput I = new() { Dt = 0.05f };
        public Vector2 Origin; public static readonly Vector2 Mid = new(900, 500); private bool _left;
        public Rig(float food = 160)
        {
            Sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.start.food"] = food }));
            for (var t = 0; t < 20; t++) Sim.Step(); Origin = Ship(Sim); var camera = new OrbitCamera { ViewWidthMetres = 300 };
            C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(),
                Begin = _ => { }, Quit = () => { }, Ground = m => Origin + (m - Mid) * 0.25f, Pick = (_, _) => -1,
            };
            Bar = new WarBar(C);
        }
        public void Frame(Vector2? mouse = null, bool left = false, bool shift = false, bool ctrl = false, string? press = null, params string[] keys)
        {
            I.Mouse = mouse ?? Mid; I.Shift = shift; I.Ctrl = ctrl; I.LeftPressed = left && !_left; I.LeftReleased = !left && _left; I.LeftDown = left; I.RightPressed = I.RightReleased = I.RightDown = false; _left = left;
            I.Pressed.Clear(); I.Pressed.AddRange(keys); I.OverPanel = false; Bar.Update(C, I); Paper.Called.Clear(); Paper.Press = press; Bar.Draw(C, Paper);
        }
        public void Dispose() => Sim.Dispose();
    }

    private static object War(BattleSim s) => typeof(BattleSim).GetField("_w", Any)!.GetValue(s)!;
    private static object ShipOf(BattleSim s) { var w = War(s); return w.GetType().GetField("Ship", Any)!.GetValue(w)!; }
    private static Vector2 Ship(BattleSim s) { var ship = ShipOf(s); float F(string n) => (float)ship.GetType().GetField(n, Any)!.GetValue(ship)!; return new Vector2(F("X"), F("Z")); }
    private static int Kind(BattleSim s, string name) => s.BuildingKinds.First(b => b.Name == name).Number;
    private static Order Put(BattleSim s, string kind, Vector2 at) => new(OrderKind.Build, -1, at.X, at.Y, at.X, at.Y + 10, Kind(s, kind));
    private static BuildingNow[] Ours(BattleSim s, string kind) { var all = new BuildingNow[IWar.MostBuildings + 64]; var n = s.CopyBuildings(all); var k = Kind(s, kind); return [.. all[..n].Where(b => b.Kind == k && b.Side == Side.Humans && !b.Ruin)]; }
    private static Vector2 Free(BattleSim s, Vector2 ship)
    {
        for (var r = 60f; r < 190; r += 10) for (var k = 0; k < 32; k++) { var d = new Vector2(MathF.Cos(k * MathF.Tau / 32), MathF.Sin(k * MathF.Tau / 32)); var p = ship + d * r; if (s.CanBuild(Put(s, "depot", p)).Can && s.CanBuild(Put(s, "depot", p + new Vector2(30, 0))).Can) return p; }
        throw new InvalidOperationException("no open ground for two supply depots");
    }
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }

    /// <summary>The owner's newest aim: the left button down where it goes, dragged east, let go: one depot, at the press point (not where the mouse let go), its front east. A quick click
    /// places one facing as last turned. The card by the pointer flips to the pointer's other side at the window's edge and stays on the window.</summary>
    [Fact]
    public void A_left_drag_places_at_the_press_point_facing_the_drag()
    {
        using var r = new Rig(); r.Origin = Free(r.Sim, Ship(r.Sim)); var spot = r.Origin; var before = Ours(r.Sim, "depot").Length;
        r.Frame(keys: "B"); r.Frame(press: "build.depot"); r.Frame(); Assert.Equal(Kind(r.Sim, "depot"), r.C.Planning);
        var east = Rig.Mid + new Vector2(80, 0); r.Frame(left: true); r.Frame(Rig.Mid + new Vector2(20, 0), left: true); r.Frame(east, left: true); Assert.Equal(before, Ours(r.Sim, "depot").Length);
        r.Frame(east); Steps(r.Sim, 2); var now = Ours(r.Sim, "depot"); Assert.Equal(before + 1, now.Length); var one = now.OrderBy(b => b.Number).Last();
        Assert.InRange(Vector2.Distance(new Vector2(one.X, one.Z), spot), 0, 1.1f); Assert.Equal(MathF.PI / 2, one.Yaw, 1); Assert.Equal(-1, r.C.Planning);
        Assert.Equal(new Vector2(122, 122), Ui.CardSpot(new Vector2(100, 100), new Vector2(260, 300), new Vector2(1920, 1080), new Vector2(22, 22)));
        var corner = Ui.CardSpot(new Vector2(1900, 1060), new Vector2(260, 300), new Vector2(1920, 1080), new Vector2(22, 22)); Assert.True(corner.X + 260 <= 1900 && corner.Y + 300 <= 1060, $"the card at {corner} covers the pointer");
    }

    /// <summary>Board q21 and the owner: a key another deed has can't be kept until that deed has a new key. Move takes A (Attack-move's): no Keep; A itself and G (Artillery's) are
    /// refused for Attack-move; M (Move's old key) is taken, then Keep swaps them. Back undoes both.</summary>
    [Fact]
    public void A_clash_cannot_be_kept_while_the_other_deed_has_no_key()
    {
        var map = new KeyMap(false); var c = new KeyClash("move", "A", "attack", map["move"]); Assert.False(c.CanKeep);
        c.Offer(map, "A"); Assert.False(c.CanKeep); c.Offer(map, "G"); Assert.False(c.CanKeep); Assert.Contains("Artillery", c.Why!); c.Offer(map, "Escape"); Assert.False(c.CanKeep);
        c.Offer(map, "M"); Assert.True(c.CanKeep); Assert.Equal("M", c.OtherKey);
        Assert.Equal("camera.right", KeyMap.SharedWith("entrench")); Assert.Null(map.HeldBesides("E", "entrench")); // E: shared on purpose, no clash
        // review: E is held by two deeds on purpose; a third taking it must give both a new key before Keep (and not the same one unless they share on purpose)
        var two = new KeyClash("move", "E", "entrench", map["move"], map.HeldBesides("E", "move", "entrench")); Assert.Equal("camera.right", two.Second);
        two.Offer(map, "M"); Assert.False(two.CanKeep); two.Offer(map, "G"); Assert.False(two.CanKeep); Assert.Contains("Artillery", two.Why!); two.Offer(map, "M"); Assert.True(two.CanKeep, two.Why); Assert.Equal(("M", "M"), (two.OtherKey, two.SecondKey));
        var host = new Host(map); var ui = new Paper();
        void Frame(string? click = null, string typed = "") { ui.Drawn.Clear(); ui.Click = click; KeysPage.Draw(ui, host, [], typed); } // letters come typed
        Frame(); Assert.Contains("Commander", ui.Drawn); Assert.Contains("Camera", ui.Drawn); Assert.Contains("Direct control", ui.Drawn); Assert.Contains("Also Turn right", ui.Drawn);
        Frame("M"); Frame(null, "a"); Frame(); Assert.Contains("A is used by Attack-move", ui.Drawn); Assert.DoesNotContain("Keep", ui.Drawn); Assert.Equal(("M", "A"), (map["move"], map["attack"]));
        Frame("Back"); Frame(); Assert.DoesNotContain("A is used by Attack-move", ui.Drawn); Assert.Equal(("M", "A"), (map["move"], map["attack"]));
        Frame("M"); Frame(null, "a"); Frame(null, "m"); Frame(); Assert.Contains("Keep", ui.Drawn); Frame("Keep"); Assert.Equal(("A", "M"), (map["move"], map["attack"]));
    }
    private sealed class Host(KeyMap map) : IKeysHost { public PlaySettings Settings { get; private set; } = new(); public void Remember(PlaySettings s) => Settings = s; public KeyMap? Map => map; }

    /// <summary>Board q50: letters by position, a second page past twelve: with every research done the menu holds more than twelve; Tab flips the page and R picks the 13th.</summary>
    [Fact]
    public void Building_letters_reach_a_thirteenth_building_on_page_two()
    {
        using var r = new Rig(); var known = (HashSet<string>)War(r.Sim).GetType().GetField("Known", Any)!.GetValue(War(r.Sim))!; foreach (var m in r.Sim.Makes) if (m.Made == Made.Research) known.Add(m.Name);
        Steps(r.Sim, 2); r.Frame(keys: "B"); r.Frame(); var names = r.Bar.ShownNames; Assert.True(names.Length > 12, $"only {names.Length} buildings in the menu"); Assert.Equal(2, r.Bar.Pages);
        r.Frame(keys: "Tab"); Assert.Equal(1, r.Bar.Page); Assert.Equal("", r.Bar.LetterOf(0)); Assert.Equal("R", r.Bar.LetterOf(12));
        r.Frame(keys: "R"); Assert.Equal(Kind(r.Sim, names[12]), r.C.Planning);
    }

    /// <summary>A copy of two pieces, one on open ground and one on the ship: the paste orders the green one only, and gives one undo step.</summary>
    [Fact]
    public void A_paste_orders_only_the_green_pieces()
    {
        using var r = new Rig(); var ship = Ship(r.Sim); var spot = Free(r.Sim, ship); var depot = Kind(r.Sim, "depot"); var before = Ours(r.Sim, "depot").Length; var undo = new UndoRing();
        var copy = new CopyTool(); copy.Take([new CopyTool.Piece(depot, 0, 0, 0, 0), new CopyTool.Piece(depot, ship.X - spot.X, ship.Y - spot.Y, 0, 0)]); Assert.True(copy.Holding);
        var n = copy.Paste(r.C, r.Sim, r.Sim.BuildingKinds, spot, -1, undo); Steps(r.Sim, 2);
        Assert.Equal(1, n); Assert.Equal(before + 1, Ours(r.Sim, "depot").Length); Assert.Equal(1, undo.Count); Assert.True(copy.Guesses[0].Can); Assert.False(copy.Guesses[1].Can);
    }

    /// <summary>Two depots placed as two steps (the window never learns their Numbers): Ctrl+Z takes back the second, found by kind and spot; the first stays; then the first goes too.</summary>
    [Fact]
    public void Undo_finds_its_pieces_without_a_number()
    {
        using var r = new Rig(); var spot = Free(r.Sim, Ship(r.Sim)); var depot = Kind(r.Sim, "depot"); var before = Ours(r.Sim, "depot").Length; var undo = new UndoRing(); var second = spot + new Vector2(30, 0);
        foreach (var p in (Vector2[])[spot, second]) { r.Sim.Give(Put(r.Sim, "depot", p)); undo.Placed([new UndoRing.Spot(depot, p.X, p.Y)]); }
        Steps(r.Sim, 2); Assert.Equal(before + 2, Ours(r.Sim, "depot").Length);
        Assert.Equal(1, undo.Undo(r.Sim, r.Sim)); Steps(r.Sim, 2); var left = Ours(r.Sim, "depot"); Assert.Equal(before + 1, left.Length); Assert.Contains(left, b => Vector2.Distance(new Vector2(b.X, b.Z), spot) < 0.5f);
        Assert.Equal(1, undo.Undo(r.Sim, r.Sim)); Steps(r.Sim, 2); Assert.Equal(before, Ours(r.Sim, "depot").Length); Assert.Equal(-1, undo.Undo(r.Sim, r.Sim));
    }

    /// <summary>B13 gap 45: Labourers set to repeat with no food wait at the head of the line (not dropped); once food is there they are made, and are queued again.</summary>
    [Fact]
    public void Repeat_production_waits_and_starts_again()
    {
        using var r = new Rig(food: 0); var shipNo = (int)ShipOf(r.Sim).GetType().GetField("Number", Any)!.GetValue(ShipOf(r.Sim))!; var lab = r.Sim.Makes.First(m => m.Name == "labourers").Number;
        var queue = new QueueNow[64]; var has = (int[])ShipOf(r.Sim).GetType().GetField("Has", Any)!.GetValue(ShipOf(r.Sim))!; for (var g = 0; g < has.Length; g++) if (g == (int)Good.Food) has[g] = 0;
        r.Sim.Give(new Order(OrderKind.Make, shipNo, What: lab, Force: true)); Steps(r.Sim, 300);
        var n = r.Sim.CopyQueue(shipNo, queue); Assert.Contains(queue[..n], q => q.Make == lab && q.Repeat && !q.Paid); var made = r.Sim.War.Labourers;
        has[(int)Good.Food] = 500; Steps(r.Sim, 600); Assert.True(r.Sim.War.Labourers > made, $"no labourers were made ({made} before, {r.Sim.War.Labourers} after)");
        n = r.Sim.CopyQueue(shipNo, queue); Assert.Contains(queue[..n], q => q.Make == lab && q.Repeat);
        r.Sim.Give(new Order(OrderKind.Make, shipNo, What: lab, Force: true)); Steps(r.Sim, 2); n = r.Sim.CopyQueue(shipNo, queue); Assert.DoesNotContain(queue[..n], q => q.Repeat); // off again
    }
}
