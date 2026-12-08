using System.Numerics;
using System.Text.Json;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.4, track hud (note 3): does-it-break checks only, each well under a second, each seen failing once with its part broken on purpose (docs/reports/v014-hud.md).
/// A health bar shows only with Alt held and only for a group in hand (never from hurt, hover or being a vehicle); bars that would touch are moved apart (note 3).
/// A line's card says what it does and nothing of its price or time; "/10 m" and "/m" stand beside their icons (note 6).</summary>
public class V014HudTests
{
    private sealed class Paper : IUi
    {
        public readonly List<string> Drawn = []; public Vector2 Size => new(1920, 1080);
        public void Call(string name) { } public void Call(string name, Vector2 at, Vector2 size) { }
        public bool Button(string text, float width = 0) => false;
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Drawn.Add(text);
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { Assert.True(float.IsFinite(at.X + at.Y + size)); Drawn.Add(text); }
        public bool Icon(string name, Vector2 at, float size, Vector4? tint = null) => true;
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    [Fact]
    public void A_line_card_says_what_it_does_and_marks_its_price_and_time_beside_the_icons()
    {
        var dir = AppContext.BaseDirectory; while (dir is not null && !File.Exists(Path.Combine(dir, "Dirtside.sln"))) dir = Path.GetDirectoryName(dir);
        using var war = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir!, "data", "battle", "war.json")));
        var means = war.RootElement.GetProperty("buildings"u8).EnumerateArray().ToDictionary(b => b.GetProperty("name"u8).GetString()!, b => b.GetProperty("means"u8).GetString()!);
        Assert.Equal("Slows what crosses it.", means["barbed_wire"]); Assert.Equal("Stops big bugs and vehicles.", means["tank_traps"]);
        var paper = new Paper(); CostCard.CardFace(paper, Vector2.Zero, "card.building.barbed_wire", "Barbed wire", means["barbed_wire"], new Cost(2, 0, 0, 0), 0.6f, null, 0, null, null, _ => true, 0, CostCard.PerStep(10), CostCard.PerMetre);
        Assert.Contains("/10 m", paper.Drawn); Assert.Contains("/m", paper.Drawn);
        paper.Drawn.Clear(); CostCard.CardFace(paper, Vector2.Zero, "card.building.farm", "Farm", "Grows food.", new Cost(12, 0, 0, 0), 35, null, 0, null, null, _ => true);
        Assert.DoesNotContain("/10 m", paper.Drawn); Assert.DoesNotContain("/m", paper.Drawn); // a building, not a line: nothing beside its icons
    }

    private static GroupInfo G(GroupKind kind, int able = 5, int full = 10) => new(1, Side.Humans, kind, 0, 0, 0, 0, able, full, 1, 1, true, "Holding");

    [Fact]
    public void A_bar_shows_only_with_Alt_held_and_only_for_a_group_in_hand()
    {
        foreach (var kind in (GroupKind[])[GroupKind.Squad, GroupKind.Engineers, GroupKind.Vehicle, GroupKind.Howitzers, GroupKind.Mortars, GroupKind.Plough])
        {
            Assert.False(Commands.BarShows(false, true, G(kind)), $"{kind}: a bar without Alt");
            Assert.False(Commands.BarShows(true, false, G(kind, 1)), $"{kind}: a bar for a hurt group not in hand");
            Assert.True(Commands.BarShows(true, true, G(kind)), $"{kind}: no bar with Alt held and the group in hand");
        }
        Assert.False(Commands.BarShows(true, true, G(GroupKind.Squad, 0)), "a bar for a group with nobody left");
    }

    [Fact]
    public void Bars_that_would_touch_are_moved_until_none_overlap()
    {
        var size = new Vector2(34, 4); const float gap = 3;
        Span<Vector2> at = [new(100, 200), new(100, 200), new(110, 202), new(90, 205), new(400, 200), new(120, 209)]; Span<int> order = stackalloc int[at.Length];
        var far = at[4]; Commands.SpreadBars(at, order, size, gap);
        for (var i = 0; i < at.Length; i++) for (var j = i + 1; j < at.Length; j++)
            Assert.False(MathF.Abs(at[i].X - at[j].X) < size.X + gap && MathF.Abs(at[i].Y - at[j].Y) < size.Y + gap, $"bars {i} and {j} overlap at {at[i]} and {at[j]}");
        Assert.Equal(far, at[4]); // one far from the rest stays where it was
        for (var i = 0; i < at.Length; i++) Assert.True(at[i].Y >= 200, "a bar moved up, over the rings");
    }
}
