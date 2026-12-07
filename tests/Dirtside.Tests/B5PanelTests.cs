using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, track select (items 4 and 31): the command panel at the bottom right, the Build menu above it by builder, and the camera that follows a double click.
/// Crash and break checks only: each kind draws without throwing, the grid's buttons give what their keys give, every name the tutorial points at is still drawn.
/// Each was seen failing once with its part broken on purpose (docs/reports/b5-select.md).</summary>
public class B5PanelTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>A window on paper: it remembers every name called, which buttons could be pressed, and presses the one asked for once.</summary>
    internal sealed class Paper : IUi
    {
        public readonly HashSet<string> Called = [], Enabled = []; public string? Press; private string _call = ""; public Vector2 Size => new(1920, 1080);
        /// <summary>v0.1.1 (select): the words written over the land, the boxes drawn (left, top, right, bottom) and the places named with a size, this frame.</summary>
        public readonly List<string> Words = []; public readonly List<Vector4> Boxes = []; public readonly Dictionary<string, Vector4> Places = [];
        public void Call(string name) { _call = name; Called.Add(name); } public void Call(string name, Vector2 at, Vector2 size) { Called.Add(name); Places[name] = new Vector4(at, at.X + size.X, at.Y + size.Y); }
        public bool Button(string text, float width = 0) { var hit = _call != "" && _call == Press; Enabled.Add(_call); if (hit) Press = null; _call = ""; return hit; }
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y)); return true; } public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) { }
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Assert.True(float.IsFinite(at.X + at.Y)); public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y)); Boxes.Add(new Vector4(at, at.X + size.X, at.Y + size.Y)); }
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) => Words.Add(text);
    }

    /// <summary>A small war with three rifle squads, one Engineers team and a mortar; squad 2 is made a Plough's crew and squad 3 a gun truck's crew (by hand, for the panel only).</summary>
    internal sealed class Desk : IDisposable
    {
        public readonly BattleSim Sim; public readonly PlayContext C; public readonly Commands Hands; public readonly WarBar Bar; public readonly Paper Paper = new(); public readonly PlayInput I = new() { Dt = 0.05f }; public int Under = -1;
        public readonly GroupInfo Rifles, Engineers, Plough, Armed, Mortars;
        public Desk(int engineers = 1)
        {
            Sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 3, Bugs: 0, Stock: 10), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.mortars"] = 1, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
            for (var t = 0; t < 20; t++) Sim.Step(); var squads = Groups(GroupKind.Squad); Assert.True(squads.Length >= 3, "three rifle squads"); Rifles = squads[0];
            Trade(squads[1].Number, "Plough"); Trade(squads[2].Number, "Armed"); Sim.Step();
            Engineers = Groups(GroupKind.Engineers)[0]; Plough = Groups(GroupKind.Plough)[0]; Armed = Groups(GroupKind.Vehicle)[0]; Mortars = Groups(GroupKind.Mortars)[0];
            var camera = new OrbitCamera { ViewWidthMetres = 300 }; C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(),
                Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => Under,
            };
            Bar = new WarBar(C); Hands = new Commands(C) { CameraHand = new PlayCamera(camera, (_, _) => 0f, 2000) { Under = _ => null } };
        }
        private void Trade(int squad, string trade) { var q = ((Array)typeof(BattleSim).GetField("_squads", Any)!.GetValue(Sim)!).GetValue(squad)!; var f = q.GetType().GetField("Trade", Any)!; f.SetValue(q, Enum.Parse(f.FieldType, trade)); }
        public GroupInfo[] Groups(GroupKind kind) { var g = new GroupInfo[512]; var n = Sim.CopyGroups(g); return g[..n].Where(v => v.Kind == kind && v.Side == Side.Humans && v.Able > 0).ToArray(); }
        public BodyView Man(int group, Func<BodyView, bool>? also = null) => Sim.Bodies.ToArray().First(b => b.Act != Act.Dead && Sim.GroupOf(b.Id) == group && (also?.Invoke(b) ?? true));
        /// <summary>The picture's copy of the bodies: the gun truck's crew ride a truck (as the rules show a Sower), or stand on the ground.</summary>
        public void Riding(bool on, string kind = "truck")
        {
            var view = (BodyView[])typeof(BattleSim).GetField("_out", Any)!.GetValue(Sim)!; var at = Array.FindIndex(view, b => Sim.Kinds[b.Kind].Name == "truck"); var truck = view[at].Id;
            if (kind != "truck") { var k = Enumerable.Range(0, Sim.Kinds.Count).First(n => Sim.Kinds[n].Name == kind); view[at].Kind = (ushort)k; } // v0.1.1: the picture shows that truck as another vehicle (the howitzer tank's panel)
            for (var i = 0; i < Sim.Bodies.Length; i++) if (Sim.GroupOf(view[i].Id) == Armed.Number) { view[i].Where = (byte)(on ? 4 : 0); view[i].Within = on ? truck : -1; }
        }
        public void Frame(bool left = false, string? press = null, params string[] keys) => FrameAt(new Vector2(900, 500), left, press, keys);
        /// <summary>One frame with the mouse at a place of the window (v0.1.1: the strip at the bottom).</summary>
        public void FrameAt(Vector2 mouse, bool left = false, string? press = null, params string[] keys)
        {
            I.Mouse = mouse; Paper.Words.Clear(); Paper.Boxes.Clear(); Paper.Places.Clear(); I.LeftPressed = left && !I.LeftDown; I.LeftReleased = !left && I.LeftDown; I.LeftDown = left; I.RightPressed = I.RightReleased = I.RightDown = false; I.Pressed.Clear(); I.Pressed.AddRange(keys);
            Bar.Update(C, I); Hands.Update(C, I); Paper.Called.Clear(); Paper.Enabled.Clear(); Paper.Press = press; Bar.Draw(C, Paper); Hands.Draw(C, Paper);
        }
        public void Click(int body) { Under = body; Frame(true); Frame(); Under = -1; for (var k = 0; k < 8; k++) Frame(); }
        public void Dispose() => Sim.Dispose();
    }

    /// <summary>Every kind in hand draws its panel and its menu without throwing: Engineers their full menu, the Construction Vehicle the same list as the Engineers (v0.1.1, A5 2.2), the workers their lines (also Deconstruct), a rifle squad
    /// only Trench, the Sower a Fire mission and no Build, guns and other vehicles no Build; with nothing in hand the B key opens the Engineers' menu (v0.1.1: the Build (B) box is gone).</summary>
    [Fact]
    public void Each_kind_draws_its_panel_and_its_own_menu()
    {
        using var d = new Desk(); var p = d.Paper;
        d.Frame(); Assert.Equal(Commands.PanelKind.None, d.Hands.Panel); Assert.DoesNotContain("order.move", p.Called); d.Frame(keys: "B"); d.Frame(); Assert.True(d.Bar.Open); Assert.Contains("build.mine", p.Called); d.Frame(keys: "Escape"); // v0.1.1 (A3 note 12): the B key; the "Build (B)" box is gone

        d.Click(d.Man(d.Engineers.Number).Id); Assert.Equal(Commands.PanelKind.Engineers, d.Hands.Panel); Assert.Contains("order.build", p.Enabled); Assert.Contains("order.deconstruct", p.Enabled); Assert.Contains("order.move", p.Enabled);
        d.Frame(press: "order.build"); d.Frame(); d.Frame(); Assert.True(d.Bar.Open, "Build didn't open the Engineers' menu"); Assert.Contains("build.mine", p.Called); Assert.DoesNotContain("build.power", p.Called); d.Frame(keys: "Escape"); // v0.1.1 (item 19): one list, no tabs

        d.Click(d.Man(d.Plough.Number).Id); Assert.Equal(Commands.PanelKind.Plough, d.Hands.Panel); Assert.Empty(d.Hands.Men.ToArray()); d.Frame(press: "order.build"); d.Frame(); d.Frame();
        Assert.True(d.Bar.Open); Assert.Contains("build.trench_line", p.Called); Assert.Contains("build.bank", p.Called); Assert.Contains("build.mine", p.Called); d.Frame(keys: "Escape"); // v0.1.1 (A5 2.2): the Construction Vehicle builds every kind

        d.Click(d.Sim.Bodies.ToArray().First(b => b.Side == Side.Humans && b.Role == 14 && b.Act != Act.Dead).Id); Assert.Equal(Commands.PanelKind.Workers, d.Hands.Panel); Assert.True(d.Hands.Workers);
        Assert.DoesNotContain("order.move", p.Enabled); Assert.Contains("order.build", p.Enabled); d.Frame(press: "order.build"); d.Frame(); d.Frame();
        Assert.Contains("build.trench_line", p.Called); Assert.Contains("build.takeup", p.Called); Assert.DoesNotContain("build.mine", p.Called); d.Frame(keys: "Escape");

        d.Click(d.Man(d.Rifles.Number, b => b.Role == 0).Id); Assert.Equal(Commands.PanelKind.Squad, d.Hands.Panel); Assert.Single(d.Hands.Men.ToArray()); Assert.Contains("order.trench", p.Called); Assert.DoesNotContain("order.trench", p.Enabled);
        Assert.DoesNotContain("order.build", p.Enabled); Assert.Contains("profile.cards", p.Called); // v0.1.1 (A3.3): the rifle squad's Build is there, grey without its engineer
        d.Click(d.Man(d.Rifles.Number, b => b.Role == 13).Id); Assert.Contains("order.trench", p.Enabled); d.Frame(press: "order.trench"); d.Frame(); d.Frame();
        Assert.True(d.C.Planning >= 0 && d.Sim.BuildingKinds[d.C.Planning].Name == "trench_line", "Trench didn't put the trench line in hand"); d.Frame(keys: "Escape"); d.Frame(keys: "Escape");

        d.Click(d.Man(d.Mortars.Number).Id); Assert.Equal(Commands.PanelKind.Guns, d.Hands.Panel); Assert.Contains("order.fire", p.Enabled); Assert.DoesNotContain("order.move", p.Called); Assert.DoesNotContain("order.build", p.Called); // v0.1.1 (A3.3): Fire, Stop, Hold fire
        d.Click(d.Man(d.Armed.Number).Id); Assert.Equal(Commands.PanelKind.Tank, d.Hands.Panel); Assert.DoesNotContain("order.build", p.Called); Assert.DoesNotContain("order.firemission", p.Called);
        d.Riding(true); for (var k = 0; k < 12; k++) d.Frame(); Assert.Equal(Commands.PanelKind.Sower, d.Hands.Panel); Assert.Contains("order.firemission", p.Enabled); Assert.DoesNotContain("order.build", p.Called);
        d.Frame(press: "order.firemission"); d.Frame(); Assert.Equal("Move", d.Hands.HandNow); d.Riding(false);
    }

    /// <summary>Each grid button gives the order its key gives (the Plough, a group that stays whole).</summary>
    [Fact]
    public void Every_grid_button_gives_what_its_key_gives()
    {
        using var d = new Desk(); d.Click(d.Man(d.Plough.Number).Id); Assert.Equal(Commands.PanelKind.Plough, d.Hands.Panel);
        foreach (var (deed, name, kind) in new[] { ("hold", "order.hold", OrderKind.Hold), ("stop", "order.stop", OrderKind.Stop) }) // Build 5 (item 35): the Plough's panel is Move, Stop, Hold, Build
        {
            d.Frame(keys: d.C.Map[deed]); d.Frame(); d.Frame(); var byKey = d.Hands.LastOrder; Assert.Equal(kind, byKey.Kind); d.Hands.GetType().GetProperty("LastOrder")!.SetValue(d.Hands, default(Order));
            d.Frame(press: name); d.Frame(); Assert.Equal(byKey.Kind, d.Hands.LastOrder.Kind); Assert.Equal(byKey.Group, d.Hands.LastOrder.Group);
        }
        foreach (var (deed, name) in new[] { ("move", "order.move") })
        {
            d.Frame(keys: d.C.Map[deed]); d.Frame(); d.Frame(); Assert.Equal("Move", d.Hands.HandNow); d.Frame(keys: "Escape"); Assert.Equal("Free", d.Hands.HandNow);
            d.Frame(press: name); d.Frame(); Assert.Equal("Move", d.Hands.HandNow); d.Frame(keys: "Escape");
        }
        d.Frame(press: "order.attack"); d.Frame(); Assert.Equal("Free", d.Hands.HandNow); // Build 5 (item 35): the Plough can't fight, so its panel has no Attack move
    }

    /// <summary>Every name the tutorial points at in the hands and the build bar (orders, formations, the build bar, what the ship makes) is still drawn.</summary>
    [Fact]
    public void Every_name_the_tutorial_points_at_still_exists()
    {
        var text = File.ReadAllText(Path.Combine(B5ContractsTests.Repo(), "src", "Dirtside", "Play", "Tutorial.cs"));
        var names = Regex.Matches(text, "\"((?:order|formation|build|make)(?:\\.[a-z_]+)?)\"").Select(m => m.Groups[1].Value).Where(n => n is not ("order" or "build") && !n.StartsWith("make.", StringComparison.Ordinal)).ToHashSet(); // v0.1.1 (A3 note 13): "make.*" is the ship's own panel (WarPanels.cs; B5TutorialTests reads it), no longer the build menu; "build" alone is the B key's deed (K("build")), no button now // "recipe.*" is the works' own panel (WarPanels.cs), not drawn here Assert.Contains("order.attack", names); Assert.Contains("build.mine", names);
        using var d = new Desk(); var seen = new HashSet<string>(); d.Frame(); seen.UnionWith(d.Paper.Called); d.Frame(keys: "B"); d.Frame(); d.Frame(); seen.UnionWith(d.Paper.Called); d.Frame(keys: "Escape");
        d.Click(d.Man(d.Rifles.Number, b => b.Role == 0).Id); seen.UnionWith(d.Paper.Called);
        d.Click(d.Man(d.Engineers.Number).Id); seen.UnionWith(d.Paper.Called); d.Frame(press: "order.build"); d.Frame(); d.Frame(); seen.UnionWith(d.Paper.Called); d.Frame(keys: "Escape"); // Build 5 (tutorial): it points at the Engineers' panel and their menu
        foreach (var n in names) Assert.True(seen.Contains(n), $"the tutorial points at \"{n}\", which nothing draws now");
    }

    /// <summary>Item 31: the view follows what a double click chose, keeps it through zooming, and stops on a pan key, a jump, when it is gone, or on Esc.</summary>
    [Fact]
    public void The_camera_follows_and_stops_when_the_player_moves_it()
    {
        var camera = new OrbitCamera { ViewWidthMetres = 300 }; var hand = new PlayCamera(camera, (_, _) => 0f, 3000) { Under = _ => null }; var input = new PlayInput { Dt = 1 / 60f }; Vector2? there = new(100, 50);
        hand.Following = () => there; hand.Update(input, new Vector2(1920, 1080), false); Assert.Equal(100, hand.X, 1); there = new(130, 40); hand.Update(input, new Vector2(1920, 1080), false); Assert.Equal(130, hand.X, 1);
        input.Wheel = 1; hand.Update(input, new Vector2(1920, 1080), false); input.Wheel = 0; Assert.NotNull(hand.Following); // zooming keeps it
        input.Held.Add("Right"); hand.Update(input, new Vector2(1920, 1080), false); input.Held.Clear(); Assert.Null(hand.Following); // a pan key ends it
        hand.Following = () => there; hand.GoTo(new Vector2(0, 0), 300, 90); Assert.Null(hand.Following); // a jump ends it
        hand.Following = () => there; there = null; hand.Update(input, new Vector2(1920, 1080), false); Assert.Null(hand.Following); // gone

        using var d = new Desk(); var man = d.Man(d.Plough.Number).Id; d.Under = man; d.Frame(true); d.Frame(); d.Frame(true); d.Frame(); d.Under = -1; Assert.True(d.Hands.Following, "a double click didn't follow");
        d.Frame(keys: "Escape"); Assert.False(d.Hands.Following, "Esc didn't stop following");
    }

    /// <summary>Build 5 (gaps review; item 24): clicking one rifleman puts him in hand as a loose man, and the context names him for T (it was set once, before anyone was in hand);
    /// clicking a whole kind (the Plough) lets him go.</summary>
    [Fact]
    public void A_loose_man_in_hand_is_the_one_T_takes()
    {
        using var d = new Desk(); var man = d.Man(d.Rifles.Number, b => b.Role == 0).Id; d.Click(man);
        Assert.Single(d.Hands.Men.ToArray()); Assert.Equal(man, d.C.ChosenMan);
        d.Click(d.Man(d.Plough.Number).Id); Assert.Empty(d.Hands.Men.ToArray()); Assert.Equal(-1, d.C.ChosenMan);
    }
}
