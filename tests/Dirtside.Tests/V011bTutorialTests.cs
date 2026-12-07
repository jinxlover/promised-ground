using System.Numerics;
using System.Reflection;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v011b, track tutorial (the tutorial-run notes): crash and break checks only, on the rules and a window on paper, never the game. Each was seen failing once
/// (docs/reports/v011b-tutorial.md).</summary>
public class V011bTutorialTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>A window on paper that writes down, in order, what is put in it: buttons with their widths and whether they stand on the line before, and lines of words.</summary>
    private sealed class Paper : IUi
    {
        public readonly List<(string What, string Text, float Width, bool Same)> Put = []; private bool _same; public Vector2 Size => new(1920, 1080);
        public void Call(string name) { } public void Call(string name, Vector2 at, Vector2 size) { }
        public bool Button(string text, float width = 0) { Put.Add(("button", text, width, _same)); _same = false; return false; }
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { }
        public void Text(string text, Vector4? colour = null, float size = 15) { Put.Add(("text", text, 0, _same)); _same = false; } public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() => _same = true; public void Space(float points = 8) => _same = false;
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { } public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { }
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    private static (PlayContext C, Tutorial T, List<Vector2> Went) Context(BattleSim war)
    {
        var camera = new OrbitCamera { ViewWidthMetres = 300, YawDeg = 90, PitchDeg = 50 }; var went = new List<Vector2>();
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = war, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = war, Camera = camera, Setup = new PlaySetup { Tutorial = true },
            Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => -1, Go = (at, _) => went.Add(at),
        };
        return (c, new Tutorial(c), went);
    }
    private static BattleSim War() { var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0) { Colonies = 0 }); for (var i = 0; i < 20; i++) war.Step(); return war; }
    private static int Group(BattleSim war, GroupKind kind)
    {
        var g = new GroupInfo[512]; var n = war.CopyGroups(g); for (var i = 0; i < n; i++) if (g[i].Side == Side.Humans && g[i].Kind == kind && g[i].Able > 0) return g[i].Number; return -1;
    }
    private static Vector2 Where(BattleSim war, int group) { var g = new GroupInfo[512]; var n = war.CopyGroups(g); var s = g.Take(n).First(x => x.Number == group); return new(s.X, s.Z); }
    /// <summary>The tutorial at a step by name; its first frame begins it (Enter).</summary>
    private static void To(Tutorial t, PlayContext c, WarSight sight, string id)
    {
        var steps = (System.Collections.IList)typeof(Tutorial).GetField("_steps", Any)!.GetValue(t)!; var i = 0; while ((string)steps[i]!.GetType().GetProperty("Id")!.GetValue(steps[i])! != id) i++;
        typeof(Tutorial).GetField("_step", Any)!.SetValue(t, i); var input = new PlayInput { Dt = 0.05f }; sight.Update(c, input); t.Update(c, input);
    }
    private static void Frames(Tutorial t, PlayContext c, WarSight sight, int n) { for (var f = 0; f < n; f++) { var input = new PlayInput { Dt = 0.05f }; sight.Update(c, input); t.Update(c, input); } }

    /// <summary>Notes 1 and 36: in the box the buttons come before every line that comes and goes (again, where, done, speed), so they stand in the same place with or without
    /// them; and no row of buttons is wider than the box, however narrow, so "End tutorial" is never cut off.</summary>
    [Fact]
    public void Box_buttons_stand_still_and_fit()
    {
        using var war = War(); var (c, t, _) = Context(war); using var held = t; using var sight = new WarSight(c); To(t, c, sight, "welcome");
        var step = ((System.Collections.IList)typeof(Tutorial).GetField("_steps", Any)!.GetValue(t)!)[0]!; var fill = typeof(Tutorial).GetMethod("Fill", Any)!;
        List<(string What, string Text, float Width, bool Same)> Fill(float room, bool again)
        {
            typeof(Tutorial).GetField("_wrong", Any)!.SetValue(t, again ? 1 : 0); typeof(Tutorial).GetField("_againAt", Any)!.SetValue(t, (float)typeof(Tutorial).GetField("_now", Any)!.GetValue(t)!);
            typeof(Tutorial).GetField("_slowed", Any)!.SetValue(t, again); typeof(Tutorial).GetField("_doneAt", Any)!.SetValue(t, again ? 0f : -1f);
            var paper = new Paper(); Assert.True((bool)fill.Invoke(t, [paper, step, "order.attack", room, (Func<string, float>)(s => s.Length * 9 + 24)])!); return paper.Put;
        }
        foreach (var room in (float[])[400, 300, 200, 130])
        {
            var plain = Fill(room, false); var told = Fill(room, true);
            Assert.True(told.Count > plain.Count, "the lines that come and go weren't said");
            var buttons = plain.Select((p, i) => (p, i)).Where(x => x.p.What == "button").ToList(); Assert.Equal(3, buttons.Count);
            foreach (var (p, i) in buttons) Assert.Equal(p, told[i]); // the same thing at the same place in the box
            var lastButton = told.FindLastIndex(p => p.What == "button"); foreach (var line in (string[])["Click Next in this box.", "Done.", "Speed back to 1x."]) Assert.True(told.FindIndex(p => p.Text == line) > lastButton, $"\"{line}\" stands above the buttons, or isn't said");
            var row = 0f; foreach (var p in plain.Where(p => p.What == "button")) { row = p.Same ? row + 7 + p.Width : p.Width; Assert.True(row <= room || !p.Same, $"a row of buttons is {row} wide in a box {room} wide"); }
            Assert.Contains(plain, p => p.Text == "End tutorial");
        }
    }

    /// <summary>Notes 15 and 26: a step already done when it begins (the supply depot already in hand) offers Next and waits, never passing unseen; the works' step waits for the
    /// player's own click on Rounds.</summary>
    [Fact]
    public void A_step_done_when_it_begins_waits_for_Next()
    {
        using var war = War(); var (c, t, _) = Context(war); using var held = t; using var sight = new WarSight(c);
        var kinds = war.BuildingKinds; var depot = kinds.First(k => k.Name == "depot").Number; var all = new BuildingNow[2000]; var n = war.CopyBuildings(all);
        c.ChosenBuilding = all.Take(n).First(b => b.Side == Side.Humans && b.Kind == depot && !b.Ruin).Number;
        To(t, c, sight, "read"); Frames(t, c, sight, 400); Assert.Equal("read", t.Now); Assert.True(t.OffersNext, "the step done at its start offers no Next");
        t.Skip(false); Assert.Equal("strip", t.Now);
        // The kit's works: whatever it makes when the step begins, the step waits for the player's own click on Rounds (no Next, no passing by itself).
        c.ChosenBuilding = -1; To(t, c, sight, "recipe"); Frames(t, c, sight, 400); Assert.True(t.Now == "recipe" && !t.OffersNext, "the works' step passed, or offered Next, without the player's click on Rounds");
        c.Deeds.Did("recipe rounds"); var works = war.BuildingKinds.First(k => k.Name == "ammo_works").Number; n = war.CopyBuildings(all); var w = all.Take(n).First(b => b.Side == Side.Humans && b.Kind == works && !b.Ruin);
        war.Give(new Order(OrderKind.Switch, w.Number, What: war.Recipes.First(r => r.Shown == "Rounds").Number)); for (var i = 0; i < 5; i++) war.Step(); Frames(t, c, sight, 80); Assert.Equal("deconstruct", t.Now);
    }

    /// <summary>Notes 24, 22, 31, 8, 19: the view goes to what a step is about when the step begins, before anything is asked, and not again once the player has begun: the crate
    /// step goes to the lit squad at once and stays when Ammo crate is picked; the ordered squad, the base and the depot are taken in at their steps' start.</summary>
    [Fact]
    public void The_view_goes_first_and_then_stays()
    {
        using var war = War(); var (c, t, went) = Context(war); using var held = t; using var sight = new WarSight(c); var squad = Group(war, GroupKind.Squad); var at = Where(war, squad);
        To(t, c, sight, "crate"); Assert.True(went.Count == 1, $"the crate step moved the view {went.Count} times when it began"); Assert.True(Vector2.Distance(went[0], at) < 25, $"the crate step's view is {Vector2.Distance(went[0], at):0} m from the squad");
        c.Chosen = [Group(war, GroupKind.Engineers)]; c.BarOpen = true; Frames(t, c, sight, 5); var input = new PlayInput { Dt = 0.05f, LeftPressed = true }; t.Update(c, input); // the player begins
        c.Planning = war.BuildingKinds.First(k => k.Name == "crate").Number; Frames(t, c, sight, 40); Assert.True(went.Count == 1, "the view jumped after the player picked Ammo crate");
        foreach (var id in (string[])["kit", "depot", "stop", "back", "queue", "men"]) { went.Clear(); c.Planning = -1; c.BarOpen = false; To(t, c, sight, id); Assert.True(went.Count == 1, $"step \"{id}\" didn't take in what it is about when it began"); }
    }

    /// <summary>Note 9: one Engineer clicked alone counts as the Engineers in hand. Note 14: the build zone's step goes to the zone's edge.</summary>
    [Fact]
    public void One_Engineer_counts_and_the_zone_is_shown()
    {
        using var war = War(); var (c, t, went) = Context(war); using var held = t; using var sight = new WarSight(c); var eng = Group(war, GroupKind.Engineers);
        To(t, c, sight, "engineers"); var man = -1; foreach (ref readonly var b in war.Bodies) if (b.Side == Side.Humans && war.GroupOf(b.Id) == eng) { man = b.Id; break; }
        Assert.True(man >= 0, "no Engineer"); c.Chosen = []; c.ChosenMan = man; Frames(t, c, sight, 80); Assert.Equal("bar", t.Now);
        went.Clear(); c.ChosenMan = -1; To(t, c, sight, "influence"); var edge = (Vector2)typeof(Tutorial).GetField("_zoneAt", Any)!.GetValue(t)!;
        Assert.True(float.IsFinite(edge.X) && war.EdgeDepth(edge.X, edge.Y) < 0 && went.Count == 1, "the build zone's step found no edge, or didn't go there");
    }

    /// <summary>Review (note 38): the "men" step passes on an order given while one man is in hand, not on a squad's order followed by a click on a man; the squad ordered
    /// about is followed only while it moves.</summary>
    [Fact]
    public void Men_step_needs_the_man_ordered()
    {
        using var war = War(); var (c, t, went) = Context(war); using var held = t; using var sight = new WarSight(c); var squad = Group(war, GroupKind.Squad);
        var man = -1; foreach (ref readonly var b in war.Bodies) if (b.Side == Side.Humans && war.GroupOf(b.Id) == squad) { man = b.Id; break; }
        c.Chosen = [squad]; To(t, c, sight, "men"); c.Deeds.Did("order move"); Frames(t, c, sight, 5); c.Chosen = []; c.ChosenMan = man; Frames(t, c, sight, 100);
        Assert.True(t.Now == "men", "the men step passed on the squad's order and a click on a man");
        c.Deeds.Did("order move"); Frames(t, c, sight, 100); Assert.Equal("split", t.Now);
        // The squad stands still: no glide however long the step is on (the test window projects nothing, so it is never "on the window").
        went.Clear(); Frames(t, c, sight, 200); Assert.True(went.Count == 0, $"the view was pulled to a squad standing still {went.Count} times");
    }
}
