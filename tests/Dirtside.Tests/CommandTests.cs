using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>The player's hands on a real battle, with a made-up window: one pixel is a quarter of a metre, seen from straight above.</summary>
public class CommandTests
{
    private sealed class Paper : IUi
    {
        public readonly List<string> Words = []; public int Lines, Strokes, Figures; public void Figure(Vector2 at, float yaw, float tall, Vector4 colour) => Figures++; public Vector2 Size => new(1920, 1080);
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Words.Add(text); public bool Button(string text, float width = 0) => false; public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false; public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Words.Add(text); public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { Assert.True(float.IsFinite(a.X + a.Y + b.X + b.Y)); Strokes++; }
        public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { Assert.True(float.IsFinite(a.X + a.Y + b.X + b.Y)); Lines++; } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { Assert.True(float.IsFinite(middle.X + middle.Y + radius + part)); } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) => Words.Add(text);
    }

    private sealed class Desk : IDisposable
    {
        public readonly BattleSim Sim; public readonly PlayContext C; public readonly Commands Hands; public readonly Paper Paper = new(); private readonly PlayInput _i = new() { Dt = 0.05f };
        public Desk(BattleSim? sim = null)
        {
            Sim = sim ?? new BattleSim(new BattleSetup(5, 300, 200, BattleField.Barrows(5), 6) { Gathered = true });
            var camera = new OrbitCamera { ViewWidthMetres = 600 }; C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(), Begin = _ => { }, Quit = () => { }, Ground = p => Map(p), Pick = (p, within) =>
                {
                    var m = Map(p); var best = -1; var bd = within * 0.25; foreach (ref readonly var b in Sim.Bodies) { var d = Math.Sqrt((b.X - m.X) * (b.X - m.X) + (b.Z - m.Y) * (b.Z - m.Y)); if (b.Act != Act.Dead && d < bd) { bd = d; best = b.Id; } } return best;
                },
            }; Hands = new Commands(C);
        }
        public static Vector2 Map(Vector2 p) => (p - new Vector2(960, 480)) * 0.25f; public static Vector2 Pixel(float x, float z) => new(x * 4 + 960, z * 4 + 480);
        public GroupInfo Group(int n) { var g = new GroupInfo[200]; Sim.CopyGroups(g.AsSpan()); return g[n]; }
        public GroupInfo First(GroupKind k) { var g = new GroupInfo[200]; Sim.CopyGroups(g.AsSpan()); return g.First(v => v.Kind == k); }
        public void Frame(Vector2 mouse, bool left = false, bool right = false, bool shift = false, bool ctrl = false, params string[] keys)
        {
            _i.Mouse = mouse; _i.Shift = shift; _i.Ctrl = ctrl; _i.LeftPressed = left && !_i.LeftDown; _i.LeftReleased = !left && _i.LeftDown; _i.LeftDown = left; _i.RightPressed = right && !_i.RightDown; _i.RightReleased = !right && _i.RightDown; _i.RightDown = right; _i.Pressed.Clear(); _i.Pressed.AddRange(keys);
            Hands.Update(C, _i); Sim.Step(); Paper.Words.Clear(); Paper.Strokes = Paper.Lines = Paper.Figures = 0; Hands.Draw(C, Paper);
        }
        public void Click(Vector2 at, bool shift = false) { Frame(at, true, shift: shift); Frame(at, shift: shift); for (var i = 0; i < 10; i++) Frame(at); }
        public void Right(Vector2 at) { Frame(at, right: true); Frame(at); }
        public void Dispose() => Sim.Dispose();
    }

    [Fact]
    public void Selecting_sending_and_giving_back()
    {
        using var d = new Desk(); var man = d.Sim.Bodies.ToArray().First(b => d.Sim.GroupOf(b.Id) == 2); var at = Desk.Pixel((float)man.X, (float)man.Z); d.Click(at); Assert.Equal([2], d.Hands.Chosen); Assert.True(d.Paper.Strokes >= 10, "no ring under anybody"); Assert.Contains(d.Paper.Words, w => w.StartsWith("Squad 3"));
        d.Right(Desk.Pixel(-40, 15)); var g = d.Group(2); Assert.True(g.Player); Assert.StartsWith("Moving", g.Doing); Assert.InRange(Vector2.Distance(new(g.ToX, g.ToZ), new(-40, 15)), 0, 8); // a right click always moves (CONTROLS.md)
        d.Frame(at, keys: "A"); d.Frame(at); d.Click(Desk.Pixel(-45, 15)); g = d.Group(2); Assert.StartsWith("Attacking", g.Doing); Assert.InRange(Vector2.Distance(new(g.ToX, g.ToZ), new(-45, 15)), 0, 8); // A tapped, then a click: attack-move
        d.Frame(at, ctrl: true, keys: "4"); d.Frame(at, keys: "H"); Assert.Equal("Holding", d.Group(2).Doing); d.Click(Desk.Pixel(100, -80)); Assert.Empty(d.Hands.Chosen); d.Frame(at, keys: "4"); Assert.Equal([2], d.Hands.Chosen);
        d.Frame(at, keys: "M"); d.Click(Desk.Pixel(-20, 0)); Assert.Equal("Moving", d.Group(2).Doing); d.Frame(at, ctrl: true, keys: "U"); Assert.False(d.Group(2).Player);
        d.Frame(at, true); d.Frame(at, false); d.Frame(at, true); d.Frame(at, false); Assert.True(d.Hands.Chosen.Count <= 1, "a double click selects one and follows it (Build 5, item 31)"); d.Frame(Desk.Pixel(-15, -60), true); d.Frame(Desk.Pixel(20, 60), true); d.Frame(Desk.Pixel(20, 60)); Assert.InRange(d.Hands.Chosen.Count, 2, 12);
    }

    [Fact]
    public void Drawing_artillery_needs_one_key_and_one_drag_and_a_held_button_on_our_own()
    {
        using var d = new Desk(); var n = d.First(GroupKind.Howitzers).Number; var z = Enumerable.Range(-10, 20).Select(k => k * 10f).First(v => d.Sim.Guess(new Order(OrderKind.Fire, n, -125, v - 15, -125, v + 15)) is { Can: true, Ours: 0 }); Vector2 a = Desk.Pixel(-125, z - 15), b = Desk.Pixel(-125, z + 15); d.Frame(a, keys: "G"); Assert.Contains(d.Paper.Words, w => w.EndsWith(" s", StringComparison.Ordinal) || w.EndsWith(" s, unseen", StringComparison.Ordinal)); /* v0.1.3 (#19): one short line */ d.Frame(a, true); d.Frame(b, true); Assert.True(d.Paper.Lines >= 16, $"{d.Paper.Lines} lines: {string.Join(" / ", d.Paper.Words.Where(w => w.Length > 4))}"); Assert.False(d.Sim.Firing(n).Busy); d.Frame(b); var f = d.Sim.Firing(n); Assert.True(f.Busy, string.Join(" / ", d.Paper.Words.Where(w => w.Length > 4))); Assert.InRange(f.Lands, 8, 16); Assert.Equal(2, f.Left);
        d.Click(Desk.Pixel((float)d.Sim.Places[2].X, (float)d.Sim.Places[2].Z)); Assert.Equal([n], d.Hands.Chosen); d.Frame(a, keys: "H"); Assert.False(d.Sim.Firing(n).Busy); // and stop
        a = Desk.Pixel(3, -15); b = Desk.Pixel(3, 15); d.Frame(a, keys: "G"); d.Frame(a, true); d.Frame(b, true); d.Frame(b); Assert.False(d.Sim.Firing(n).Busy); Assert.Contains(d.Paper.Words, w => w == "Ours inside"); d.Frame(b, true); d.Frame(b); Assert.False(d.Sim.Firing(n).Busy);
        for (var i = 0; i < 24; i++) d.Frame(b, true); Assert.True(d.Sim.Firing(n).Busy); d.Frame(b); d.Frame(a, keys: "G"); d.Frame(a, right: true); d.Frame(a); Assert.Contains(d.Paper.Words, w => w.StartsWith("Right click: a short fire mission")); // v0.1.1b (tutorial-run note 7): the hint names no keys; G is on the Fire button
        d.Frame(a, shift: true, keys: "G"); d.Frame(Desk.Pixel(-30, 0), true, shift: true); d.Frame(Desk.Pixel(-30, 40), true); d.Frame(Desk.Pixel(-30, 40)); Assert.True(d.Sim.Firing(n).Smoke);
    }

    [Fact]
    public void With_the_cheat_the_bugs_are_selected_and_sent_like_squads()
    {
        using var d = new Desk(); for (var i = 0; i < 15; i++) d.Frame(Desk.Pixel(0, 0)); var bug = d.Sim.Bodies.ToArray().First(b => b.Side == Side.Bugs && b.Carrier < 0); var at = Desk.Pixel((float)bug.X, (float)bug.Z); d.Click(at); Assert.Empty(d.Hands.Chosen);
        d.Sim.Do(new Cheat(CheatKind.CommandBugs, 1)); d.Click(at); var house = Assert.Single(d.Hands.Chosen); Assert.True(house >= d.Sim.FirstHousehold); d.Right(Desk.Pixel(-30, 10)); var g = new GroupInfo[200]; var n = d.Sim.CopyGroups(g.AsSpan()); var h = g[..n].First(v => v.Number == house); Assert.True(h.Player); Assert.Equal("Attacking", h.Doing); Assert.InRange(Vector2.Distance(new(h.ToX, h.ToZ), new(-30, 10)), 0, 2);
        d.Sim.Do(new Cheat(CheatKind.AllOff)); d.Frame(at); Assert.Empty(d.Hands.Chosen);
    }

    // ---- Build 3, track hands-ui (each seen failing once with its part broken on purpose)

    [Fact]
    public void A_dead_squad_has_no_card_on_the_strip()
    {
        using var d = new Desk(); d.Frame(Desk.Pixel(100, -80)); Assert.True(d.Hands.OnStrip(2)); d.Sim.Do(new Cheat(CheatKind.Bring, 2, X: 90, Z: 90)); d.Frame(Desk.Pixel(100, -80));
        d.Sim.Do(new Cheat(CheatKind.Kill, X: 90, Z: 90, Size: 25)); for (var i = 0; i < 5; i++) d.Frame(Desk.Pixel(100, -80)); Assert.Equal(0, d.Group(2).Able); Assert.False(d.Hands.OnStrip(2)); Assert.True(d.Hands.OnStrip(3));
    }

    [Fact]
    public void What_the_pointer_says_is_what_the_right_click_orders()
    {
        using var d = new Desk(); for (var i = 0; i < 15; i++) d.Frame(Desk.Pixel(100, -80)); var man = d.Sim.Bodies.ToArray().First(b => d.Sim.GroupOf(b.Id) == 2 && b.Act != Act.Dead); var at = Desk.Pixel((float)man.X, (float)man.Z); d.Click(at); Assert.Equal([2], d.Hands.Chosen);
        d.Frame(at); Assert.Equal("Face", d.Hands.IntentNow); d.Frame(at, right: true); d.Frame(at + new Vector2(60, 0), right: true); d.Frame(at + new Vector2(60, 0)); Assert.Equal(OrderKind.Face, d.Hands.LastOrder.Kind); Assert.Equal("order face", d.C.Deeds.Last); // our own squad: drag the way they look
        var ground = Desk.Pixel(-40, 15); d.Frame(ground); Assert.Equal("Move", d.Hands.IntentNow); d.Right(ground); Assert.Equal(OrderKind.Move, d.Hands.LastOrder.Kind); Assert.Equal("order move", d.C.Deeds.Last);
        var bug = d.Sim.Bodies.ToArray().First(b => b.Side == Side.Bugs && b.Act != Act.Dead && b.Carrier < 0); var there = Desk.Pixel((float)bug.X, (float)bug.Z); d.Frame(there); Assert.Equal("Attack", d.Hands.IntentNow); d.Right(there); Assert.Equal(OrderKind.Attack, d.Hands.LastOrder.Kind); Assert.Equal("order engage", d.C.Deeds.Last); /* v0.1.2 (sergeant): a right click on a bug engages */
        // A war: the ship in hand and no squad: the right click sets its meeting point.
        using var w = new Desk(BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0))); var all = new BuildingNow[64]; var n = w.Sim.CopyBuildings(all); var ship = all[..n].First(b => b.Side == Side.Humans && w.Sim.BuildingKinds[b.Kind].Does == Purpose.Headquarters);
        w.Frame(Desk.Pixel(30, 30)); w.C.ChosenBuilding = ship.Number; var spot = Desk.Pixel(ship.X + 40 > 230 ? ship.X - 40 : ship.X + 40, Math.Clamp(ship.Z, -110, 110)); w.Frame(spot); Assert.Equal("Rally", w.Hands.IntentNow); w.Right(spot);
        Assert.Equal(OrderKind.Rally, w.Hands.LastOrder.Kind); Assert.True(w.Sim.Building(ship.Number, out var now)); Assert.InRange(Vector2.Distance(new(now.RallyX, now.RallyZ), Desk.Map(spot)), 0, 1);
    }

    [Fact]
    public void Shift_shows_where_a_moving_squad_will_stand()
    {
        using var d = new Desk(); var man = d.Sim.Bodies.ToArray().First(b => d.Sim.GroupOf(b.Id) == 2); d.Click(Desk.Pixel((float)man.X, (float)man.Z)); d.Right(Desk.Pixel(-60, 40)); var off = Desk.Pixel(100, -80); d.C.Camera.ViewWidthMetres = 200; // near enough for figures, not dots
        d.Frame(off); Assert.Equal(0, d.Paper.Figures); d.Frame(off, shift: true); Assert.True(d.Paper.Figures >= 3, $"{d.Paper.Figures} ghosts with Shift held; {d.Hands.LastOrder}; {d.Group(2)}"); d.Frame(off); Assert.Equal(0, d.Paper.Figures);
    }

    [Fact]
    public void The_pointer_hints_make_no_garbage()
    {
        using var d = new Desk(); var man = d.Sim.Bodies.ToArray().First(b => d.Sim.GroupOf(b.Id) == 2); d.Click(Desk.Pixel((float)man.X, (float)man.Z));
        for (var i = 0; i < 30; i++) d.Hands.Hover(d.C, Desk.Pixel(80 + i, -80), force: true); Assert.Equal("Move", d.Hands.IntentNow);
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 100; i++) d.Hands.Hover(d.C, Desk.Pixel(80 + i * 0.4f, -80 + i % 7), force: true); var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(made == 0, $"{made} bytes for 100 hovers");
    }
}
