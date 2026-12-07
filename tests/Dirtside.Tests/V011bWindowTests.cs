using System.Numerics;
using System.Reflection;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Desk = Dirtside.Tests.B5PanelTests.Desk;

namespace Dirtside.Tests;

/// <summary>v0.1.1b, track window (the tutorial run's notes 3-7, 10, 11, 17, 20, 23, 25): crash and break checks only, in the B5PanelTests Desk rig. How it looks is the owner's to judge.
/// Each was seen failing once with its part broken on purpose (docs/reports/v011b-window.md).</summary>
public class V011bWindowTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>A window of any size on paper: it remembers each panel's place and the places named with a size.</summary>
    private sealed class Sized(Vector2 size) : IUi
    {
        public Vector2 Size { get; } = size; public readonly Dictionary<string, Vector4> Panels = [], Places = []; public readonly List<string> Words = [];
        public void Call(string name) { } public void Call(string name, Vector2 at, Vector2 size) => Places[name] = new Vector4(at, at.X + size.X, at.Y + size.Y);
        public bool Button(string text, float width = 0) => false;
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y)); Panels[id] = new Vector4(at, at.X + size.X, at.Y + size.Y); return true; }
        public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Words.Add(text);
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { Assert.True(float.IsFinite(at.X + at.Y)); Words.Add(text); } public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) => Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y));
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) => Words.Add(text);
    }

    /// <summary>A whole group in hand, as a click on its card does.</summary>
    private static void Pick(Desk d, int group) { typeof(Commands).GetMethod("Click", Any)!.Invoke(d.Hands, [d.C, group, false, true]); d.Frame(); }
    private static void Clear(Desk d) { typeof(Commands).GetMethod("ClearAll", Any)!.Invoke(d.Hands, null); d.Frame(); }

    /// <summary>Note 10: the command panel and the men's cards above it stay inside the window, from a small window to a large one, for every kind in hand and for one man alone.</summary>
    [Fact]
    public void The_command_panel_fits_inside_the_window_at_every_size()
    {
        using var d = new Desk();
        foreach (var group in new[] { d.Rifles.Number, d.Engineers.Number, d.Plough.Number, d.Armed.Number, d.Mortars.Number, -1 })
        {
            if (group >= 0) Pick(d, group); else { Clear(d); d.Click(d.Man(d.Engineers.Number).Id); } // -1: one Engineer alone (the foxhole click of note 9)
            Assert.NotEqual(Commands.PanelKind.None, d.Hands.Panel);
            foreach (var size in new[] { new Vector2(1000, 640), new Vector2(1280, 720), new Vector2(1600, 900), new Vector2(1920, 1080), new Vector2(3200, 1800) })
            {
                var ui = new Sized(size); d.Hands.Draw(d.C, ui); Assert.True(ui.Panels.TryGetValue("orders", out var p), "no panel"); Assert.True(ui.Places.TryGetValue("orders.block", out var b), "no block");
                foreach (var (name, r) in new[] { ("the panel", p), ("the block", b) })
                    Assert.True(r.X >= 0 && r.Y >= 0 && r.Z <= size.X + 0.01f && r.W <= size.Y + 0.01f, $"{d.Hands.Panel}: {name} {r} is outside a {size.X} x {size.Y} window");
            }
        }
    }

    /// <summary>Note 5: every button's words fit whole at 11 points or more (the smallest the panel shrinks them to), with the widest letters guessed.</summary>
    [Fact]
    public void Every_panel_button_and_tile_name_is_whole()
    {
        foreach (var kind in Enum.GetValues<Commands.PanelKind>()) foreach (var words in Commands.WordsOf(kind))
            Assert.True(CostCard.Guess(words, 11) <= Commands.ButtonRoom, $"\"{words}\" ({kind}) is cut: {CostCard.Guess(words, 11):0} points in {Commands.ButtonRoom:0}");
        // Notes 11 and 17: a tile's name takes two lines and is never cut: every building, everything made at the ship.
        using var d = new Desk(); var names = d.Sim.BuildingKinds.Where(k => k.Side == Side.Humans).Select(k => k.Shown).Concat(d.Sim.Makes.Where(m => m.Made != Made.Research).Select(m => m.Shown)).Concat(d.Sim.Recipes.Select(r => r.Shown)).Append("Construction Vehicle").Append("Ammunition works");
        foreach (var name in names)
        {
            var (lines, size) = CostCard.TileName(name, UiStyle.Tile - 6, 11, CostCard.Guess);
            Assert.True(lines.Length is > 0 and <= CostCard.NameLines, $"\"{name}\" took {lines.Length} lines"); Assert.DoesNotContain(lines, l => l.EndsWith('…')); Assert.True(size >= 8, $"\"{name}\" shrank to {size}");
        }
    }

    /// <summary>Note 23: the build menu keeps one order, war.json's, however many of each kind stand.</summary>
    [Fact]
    public void The_build_menu_keeps_one_order()
    {
        using var d = new Desk(); d.Frame(keys: "B"); d.Frame(); Assert.True(d.Bar.Open); var first = d.Bar.ShownNames; Assert.True(first.Length > 4, "a short menu");
        var order = d.Sim.BuildingKinds.Where(k => first.Contains(k.Name)).Select(k => k.Name).ToArray(); Assert.Equal(order, first);
        foreach (var k in d.Sim.BuildingKinds.Where(k => k.Name is "farm" or "hospital" or "depot")) for (var i = 0; i < 3; i++) d.Sim.Give(new Order(OrderKind.Build, -1, 40 + i * 30, 300 + k.Number * 20, 40 + i * 30, 310 + k.Number * 20, k.Number));
        for (var t = 0; t < 40; t++) d.Sim.Step(); d.Frame(keys: "Escape"); d.Frame(); d.Frame(keys: "B"); d.Frame(); Assert.True(d.Bar.Open); Assert.Equal(first, d.Bar.ShownNames);
    }

    /// <summary>Notes 20 and 25: Esc lets go of what is in hand (and closes a building's panel) before the menu; a squad taken into the hand closes a building's panel.</summary>
    [Fact]
    public void Esc_and_a_new_selection_close_what_was_open()
    {
        using var d = new Desk(); Pick(d, d.Rifles.Number); Assert.NotEmpty(d.Hands.Chosen);
        d.I.Pressed.Clear(); d.I.Pressed.Add("Escape"); d.Hands.Update(d.C, d.I); Assert.Empty(d.Hands.Chosen); Assert.DoesNotContain("Escape", d.I.Pressed); // taken: the menu doesn't open
        d.C.ChosenBuilding = d.Sim.War.Ours; d.I.Pressed.Clear(); d.I.Pressed.Add("Escape"); d.Hands.Update(d.C, d.I); Assert.Equal(-1, d.C.ChosenBuilding); Assert.DoesNotContain("Escape", d.I.Pressed);
        d.I.Pressed.Clear(); d.I.Pressed.Add("Escape"); d.Hands.Update(d.C, d.I); Assert.Contains("Escape", d.I.Pressed); // nothing in hand: Esc is the menu's
        d.C.ChosenBuilding = d.Sim.War.Ours; d.Frame(); Assert.Equal(d.Sim.War.Ours, d.C.ChosenBuilding); Pick(d, d.Engineers.Number); Assert.Equal(-1, d.C.ChosenBuilding); // the ship's panel closes
    }

    /// <summary>Notes 6, 7 and 37: the hint line names no keys; a squad's label is short and says nothing of hold fire.</summary>
    [Fact]
    public void The_hint_line_has_no_keys_and_the_label_is_short()
    {
        using var d = new Desk(); Pick(d, d.Rifles.Number); d.Sim.Give(new Order(OrderKind.HoldFire, d.Rifles.Number, What: 1)); for (var t = 0; t < 4; t++) d.Sim.Step(); d.Frame();
        var ui = new Sized(new Vector2(1920, 1080)); d.Hands.Draw(d.C, ui);
        var keys = new System.Text.RegularExpressions.Regex(@"(^|\s)(Shift|Ctrl\+\S+|[A-Z]): [a-z]");
        Assert.DoesNotContain(ui.Words, w => keys.IsMatch(w) || w.Contains("attack-move") || w.Contains("Ctrl+1"));
        var g = new GroupInfo[512]; var n = d.Sim.CopyGroups(g); var i = Array.FindIndex(g, 0, n, x => x.Number == d.Rifles.Number); Assert.True(g[i].HoldsFire, "hold fire wasn't given");
        typeof(Commands).GetField("_n", Any)!.SetValue(d.Hands, n); Array.Copy(g, (GroupInfo[])typeof(Commands).GetField("_g", Any)!.GetValue(d.Hands)!, n);
        var label = (string)typeof(Commands).GetMethod("Label", Any)!.Invoke(d.Hands, [i])!; Assert.StartsWith("Squad", label); Assert.DoesNotContain("hold fire", label, StringComparison.OrdinalIgnoreCase); Assert.True(label.Length < 48, $"long: {label}");
    }
}
