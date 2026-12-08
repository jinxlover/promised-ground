using System.Numerics;
using System.Reflection;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track buildbar (items 19, 12, A3.5, A3 notes 12, 13, 16): the build menu is one list of what is available, a right drag turns the ghost and orders nothing,
/// Shift+click orders another, a mine off its ore is refused (the bar and the rules), the menu makes nothing, and a building placed with Engineers in hand is theirs.
/// Crash and break checks only. Each was seen failing once with its part broken on purpose (docs/reports/v011-buildbar.md).</summary>
public class V011BuildBarTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>A window on paper: every name called, and the one asked for pressed once.</summary>
    private sealed class Paper : IUi
    {
        public readonly HashSet<string> Called = []; public string? Press; private string _call = ""; public Vector2 Size => new(1920, 1080);
        public void Call(string name) { _call = name; Called.Add(name); } public void Call(string name, Vector2 at, Vector2 size) => Called.Add(name);
        public bool Button(string text, float width = 0) { var hit = _call != "" && _call == Press; if (hit) Press = null; _call = ""; return hit; }
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y)); return true; } public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) { }
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Assert.True(float.IsFinite(at.X + at.Y)); public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { }
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) => Assert.True(float.IsFinite(a.X + a.Y + b.X + b.Y)); public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    /// <summary>A small war (the starter kit stands, two rifle squads, one team of Engineers) in a play context whose mouse lies on the ground: the window's middle is Origin, a pixel is 0.25 m.</summary>
    private sealed class Rig : IDisposable
    {
        public readonly BattleSim Sim; public readonly PlayContext C; public readonly Commands Hands; public readonly WarBar Bar; public readonly Paper Paper = new(); public readonly PlayInput I = new() { Dt = 0.05f };
        public int Under = -1; public Vector2 Origin; public static readonly Vector2 Mid = new(900, 500); private bool _left, _right; public readonly GroupInfo Engineers;
        public Rig()
        {
            Sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
            for (var t = 0; t < 20; t++) Sim.Step(); var g = new GroupInfo[512]; var n = Sim.CopyGroups(g); Engineers = g[..n].First(v => v.Kind == GroupKind.Engineers && v.Side == Side.Humans && v.Able > 0);
            Origin = Ship(Sim); var camera = new OrbitCamera { ViewWidthMetres = 300 };
            C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(),
                Begin = _ => { }, Quit = () => { }, Ground = m => Origin + (m - Mid) * 0.25f, Pick = (_, _) => Under,
            };
            Bar = new WarBar(C); Hands = new Commands(C) { CameraHand = new PlayCamera(camera, (_, _) => 0f, 2000) { Under = _ => null } };
        }
        /// <summary>One frame: the mouse at a window point, the left and right buttons as given (pressed and released worked out from the frame before), keys pressed.</summary>
        public void Frame(Vector2? mouse = null, bool left = false, bool right = false, bool shift = false, string? press = null, params string[] keys)
        {
            I.Mouse = mouse ?? Mid; I.Shift = shift; I.LeftPressed = left && !_left; I.LeftReleased = !left && _left; I.LeftDown = left; I.RightPressed = right && !_right; I.RightReleased = !right && _right; I.RightDown = right; _left = left; _right = right;
            I.Pressed.Clear(); I.Pressed.AddRange(keys); I.OverPanel = false; Bar.Update(C, I); Hands.Update(C, I); Paper.Called.Clear(); Paper.Press = press; Bar.Draw(C, Paper); Hands.Draw(C, Paper);
        }
        public void Click(int body) { Under = body; Frame(left: true); Frame(); Under = -1; for (var k = 0; k < 8; k++) Frame(); }
        public BodyView Man(int group) => Sim.Bodies.ToArray().First(b => b.Act != Act.Dead && Sim.GroupOf(b.Id) == group);
        public void Dispose() => Sim.Dispose();
    }

    private static object War(BattleSim s) => typeof(BattleSim).GetField("_w", Any)!.GetValue(s)!;
    private static Vector2 Ship(BattleSim s) { var w = War(s); var ship = w.GetType().GetField("Ship", Any)!.GetValue(w)!; float F(string n) => (float)ship.GetType().GetField(n, Any)!.GetValue(ship)!; return new Vector2(F("X"), F("Z")); }
    private static int Kind(BattleSim s, string name) => s.BuildingKinds.First(b => b.Name == name).Number;
    private static Order Put(BattleSim s, string kind, Vector2 at) => new(OrderKind.Build, -1, at.X, at.Y, at.X, at.Y + 10, Kind(s, kind));
    private static int Count(BattleSim s, string kind) { var all = new BuildingNow[1300]; var n = s.CopyBuildings(all); var k = Kind(s, kind); var c = 0; for (var i = 0; i < n; i++) if (all[i].Kind == k && all[i].Side == Side.Humans && !all[i].Ruin) c++; return c; }
    /// <summary>Open ground near the ship where a supply depot may go, and another 30 m on (for a second one).</summary>
    private static Vector2 Free(BattleSim s, Vector2 ship)
    {
        for (var r = 60f; r < 190; r += 10) for (var k = 0; k < 32; k++) { var d = new Vector2(MathF.Cos(k * MathF.Tau / 32), MathF.Sin(k * MathF.Tau / 32)); var p = ship + d * r; if (s.CanBuild(Put(s, "depot", p)).Can && s.CanBuild(Put(s, "depot", p + new Vector2(30, 0))).Can) return p; }
        throw new InvalidOperationException("no open ground for two supply depots");
    }

    /// <summary>Item 19: the menu (B) is one list with no tabs; nothing whose research isn't done is in it, nothing is made from it (A3 note 13); a kind researched a moment ago is in it at once.</summary>
    [Fact]
    public void The_menu_lists_only_what_is_available_and_makes_nothing()
    {
        using var r = new Rig(); var p = r.Paper; r.Frame(keys: "B"); r.Frame(); Assert.True(r.Bar.Open, "B didn't open the menu");
        Assert.Contains("build.mine", p.Called); foreach (var tab in (string[])["build.buildings", "build.power", "build.works"]) Assert.DoesNotContain(tab, p.Called);
        foreach (var k in r.Sim.BuildingKinds) if (k.Locked != "") Assert.DoesNotContain("build." + k.Name, p.Called);
        Assert.DoesNotContain("build.listening_post", p.Called); Assert.DoesNotContain(p.Called, n => n.StartsWith("make.", StringComparison.Ordinal) || n.StartsWith("recipe.", StringComparison.Ordinal));
        var known = (HashSet<string>)War(r.Sim).GetType().GetField("Known", Any)!.GetValue(War(r.Sim))!; known.Add("listening"); Assert.Equal("", r.Sim.BuildingKinds.First(k => k.Name == "listening_post").Locked);
        for (var t = 0; t < 10; t++) r.Sim.Step(); r.Frame(); Assert.Contains("build.listening_post", p.Called);
        r.Frame(keys: "Escape"); Assert.False(r.Bar.Open);
    }

    /// <summary>A3.5 and item 12 (v0.1.2: the left button aims now, ui-build W4): holding left and dragging turns the ghost's front towards the drag; let go with Shift, it is placed and another stays in hand; a quick right click puts it back.
    /// Shift+click orders one and keeps it in hand, a second Shift+click another; a plain click orders one and lets go. With the Engineers in hand (one of them clicked), each is theirs (A3 note 16).</summary>
    [Fact]
    public void Right_drag_turns_shift_click_orders_more_and_the_Engineers_get_the_site()
    {
        using var r = new Rig(); var ship = Ship(r.Sim); var spot = Free(r.Sim, ship); r.Origin = spot; var depot = Kind(r.Sim, "depot"); var before = Count(r.Sim, "depot");
        r.Click(r.Man(r.Engineers.Number).Id); Assert.Equal("engineers", r.C.Builder); r.Frame(keys: "B"); r.Frame(); Assert.True(r.Bar.Open); r.Frame(press: "build.depot"); r.Frame(); Assert.Equal(depot, r.C.Planning);
        var yaw = typeof(WarBar).GetField("_yaw", Any)!; var east = Rig.Mid + new Vector2(80, 0); // 20 m east of the spot
        // v0.1.2 (ui-build W4, the owner's newest aim): the LEFT button held and dragged turns the front; Shift as it comes up places one and keeps another in hand.
        r.Frame(left: true, shift: true); r.Frame(Rig.Mid + new Vector2(20, 0), left: true, shift: true); r.Frame(east, left: true, shift: true); Assert.InRange(MathF.Abs((float)yaw.GetValue(r.Bar)! - MathF.PI / 2), 0, 0.1f); // facing +X: the drag's way
        Assert.Equal(before, Count(r.Sim, "depot")); r.Frame(east, shift: true); r.Sim.Step(); r.Sim.Step(); Assert.Equal(before + 1, Count(r.Sim, "depot")); Assert.Equal(depot, r.C.Planning);
        var placed = new BuildingNow[1300]; var n = r.Sim.CopyBuildings(placed); var one = placed[..n].Last(b => b.Kind == depot); Assert.Equal(MathF.PI / 2, one.Yaw, 1);
        var groups = new GroupInfo[512]; var gn = r.Sim.CopyGroups(groups); var team = groups[..gn].First(g => g.Kind == GroupKind.Engineers && g.Side == Side.Humans && r.C.Chosen.Contains(g.Number)).Number; // the team in hand (today the man clicked is split off as one first, Commands.cs; select W2 keeps him in his squad)
        var squads = (Array)typeof(BattleSim).GetField("_squads", Any)!.GetValue(r.Sim)!; var q = squads.GetValue(team)!; Assert.Equal(one.Number, (int)q.GetType().GetField("Site", Any)!.GetValue(q)!);
        r.Frame(Rig.Mid + new Vector2(120, 0), left: true); r.Frame(Rig.Mid + new Vector2(120, 0)); r.Sim.Step(); r.Sim.Step(); Assert.Equal(before + 2, Count(r.Sim, "depot")); Assert.Equal(-1, r.C.Planning); // a plain click: put down, out of hand
        r.Frame(keys: "B"); r.Frame(); if (!r.Bar.Open) r.Frame(keys: "B"); r.Frame(press: "build.depot"); r.Frame(); Assert.Equal(depot, r.C.Planning); r.Frame(right: true); r.Frame(); Assert.Equal(-1, r.C.Planning); // a quick right click puts it back
        Assert.Equal(before + 2, Count(r.Sim, "depot"));
    }

    /// <summary>Item 12 (the owner's screenshot): a mine beside its ore field, not on it, is refused by the rules and red in the bar, and a click there orders nothing.</summary>
    [Fact]
    public void A_mine_off_its_ore_is_refused()
    {
        using var r = new Rig(); var mine = Kind(r.Sim, "mine"); var patches = new PatchNow[512]; var pn = r.Sim.CopyPatches(patches); Vector2? off = null;
        for (var i = 0; i < pn && off is null; i++)
        {
            ref var pa = ref patches[i]; if (pa.Left <= 0) continue;
            for (var k = 0; k < 24 && off is null; k++) for (var m = 6f; m <= 14 && off is null; m += 4) { var d = new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24)); var q = new Vector2(pa.X, pa.Z) + d * (pa.Radius + m); if (r.Sim.InInfluence(q.X, q.Y) && r.Sim.CanBuild(Put(r.Sim, "bunker", q)).Can && r.Sim.CanBuild(Put(r.Sim, "mine", q)).Why == "No ore here") off = q; }
        }
        Assert.True(off is not null, "no place beside an ore field where the rules refuse a mine for want of ore");
        var before = Count(r.Sim, "mine"); r.Origin = off!.Value; r.Frame(keys: "B"); r.Frame(); r.Frame(press: "build.mine"); r.Frame(); Assert.Equal(mine, r.C.Planning);
        r.Frame(); Assert.False(r.Bar.Guess.Can, "the ghost beside the ore is not red"); r.Frame(left: true); r.Frame(); r.Sim.Step(); r.Sim.Step(); Assert.Equal(before, Count(r.Sim, "mine"));
    }
}
