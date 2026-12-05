using System.Numerics;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 3, track hud: the slim top bar fits every window, and F10's hidden interface lets no click through (items 19, 20, 3).</summary>
public class B3HudUiTests
{
    /// <summary>A made-up window, after CommandTests' Paper: it keeps the edges of everything drawn, and counts what spills out of the panel it is drawn in (or the window).</summary>
    private sealed class Paper(float wide) : IUi
    {
        public float Rightmost, Leftmost = float.MaxValue; public int Drawn, Spilled; private readonly float _wide = wide; public Vector2 Size => new(_wide, _wide * 9 / 16); private float _from, _to = wide;
        private void Saw(float from, float to) { Assert.True(float.IsFinite(from) && float.IsFinite(to)); Leftmost = MathF.Min(Leftmost, from); Rightmost = MathF.Max(Rightmost, to); Drawn++; if (from < _from - 0.01f || to > _to + 0.01f) Spilled++; }
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Saw(at.X, at.X + size.X); (_from, _to) = (at.X, at.X + size.X); return true; } public void EndPanel() => (_from, _to) = (0, _wide);
        public void Text(string text, Vector4? colour = null, float size = 15) { } public bool Button(string text, float width = 0) => false; public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false; public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Saw(at.X, at.X + text.Length * size * 0.58f); // the strip's own guess, as it has no letters here
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) => Saw(at.X, at.X + size.X); public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    private static readonly float[] Speeds = [0.25f, 0.5f, 1, 2, 4, 16, 64];
    private static readonly HudStrip.Count[] Counts = [new("Soldiers", "Sol", 99), new("Engineers", "Eng", 48), new("Workers", "Wrk", 92), new("Trucks", "Trk", 13), new("Bugs seen", "Bugs", 4000, true)];

    /// <summary>With a war and without, at 1280, 1600, 1920 and 3840 points wide: it draws, and nothing passes either edge of the window or of its own part of the bar.</summary>
    [Fact]
    public void TheTopBarFitsEveryWindow()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0));
        foreach (var wide in (float[])[1280, 1600, 1920, 3840]) foreach (var w in (IWar?[])[war, null])
        {
            var paper = new Paper(wide); var strip = new HudStrip(); strip.Draw(paper, w, 754.3, 1, Speeds, Counts, 61, out _);
            Assert.True(paper.Drawn > 10, $"{wide}: only {paper.Drawn} things drawn"); Assert.True(paper.Spilled == 0 && paper.Leftmost >= 0 && paper.Rightmost <= wide + 0.01f, $"{wide} wide{(w is null ? ", no war" : "")}: drawn from {paper.Leftmost} to {paper.Rightmost}, {paper.Spilled} out of their panel (left out: level {strip.Narrow})");
        }
    }

    /// <summary>F10 hides, F10 or Esc brings back, the war ending brings back, the menu keeps F10 for itself; while hidden the parts' hand has nothing pressed.</summary>
    [Fact]
    public void F10HidesAndItsHandPressesNothing()
    {
        var bare = new Bare { Seconds = 2 }; var input = new PlayInput { Dt = 0.05f, Mouse = new Vector2(300, 200), LeftDown = true, LeftPressed = true, RightPressed = true, Wheel = 2, Shift = true }; input.Pressed.Add("F10"); input.Held.Add("W");
        var hand = bare.Step(input, menu: false, over: false); Assert.True(bare.On); Assert.True(bare.Note > 0); Assert.NotSame(input, hand);
        Assert.False(hand.LeftPressed || hand.LeftDown || hand.RightPressed || hand.Shift); Assert.Empty(hand.Pressed); Assert.Empty(hand.Held); Assert.Equal(0, hand.Wheel); Assert.True(hand.OverPanel); Assert.Equal(input.Mouse, hand.Mouse);
        Assert.Contains("W", input.Held); // the camera keeps the real hand
        input.Pressed.Add("Escape"); Assert.Same(input, bare.Step(input, false, false)); Assert.False(bare.On); Assert.Empty(input.Pressed); // Esc was taken: the menu doesn't open as well
        input.Pressed.Add("F10"); bare.Step(input, false, false); Assert.True(bare.On); input.Pressed.Add("F10"); bare.Step(input, false, false); Assert.False(bare.On);
        input.Pressed.Add("F10"); bare.Step(input, menu: true, over: false); Assert.False(bare.On);
        input.Pressed.Clear(); input.Pressed.Add("F10"); bare.Step(input, false, false); Assert.True(bare.On); bare.Step(input, false, over: true); Assert.False(bare.On);
    }
}
