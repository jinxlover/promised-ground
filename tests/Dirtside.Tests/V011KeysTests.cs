using System.Numerics;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>v0.1.1 keys (wave 1), crash and break checks only: the keys page draws with both layouts and after a reset, every key label is short, the panning speed loads clamped,
/// and every direct-control deed is on the page. Each check was seen failing once on purpose (docs/reports/v011-keys.md).</summary>
public class V011KeysTests
{
    /// <summary>Paper that notes what was drawn and pressed, and clicks the button with the words <see cref="Click"/> once.</summary>
    private sealed class Paper : IUi
    {
        public readonly List<string> Drawn = []; public readonly HashSet<string> Called = []; public string? Click;
        public Vector2 Size => new(1600, 900);
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true;
        public void EndPanel() { }
        public void Text(string text, Vector4? colour = null, float size = 15) => Drawn.Add(text);
        public void Call(string name) => Called.Add(name);
        public bool Button(string text, float width = 0) { Drawn.Add(text); if (Click != text) return false; Click = null; return true; }
        public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) { Drawn.Add(text); Assert.InRange(value, least, most); return false; }
        public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false;
        public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) => Drawn.Add(text);
        public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { } public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { }
        public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { }
        public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    private sealed class Host(KeyMap? map) : IKeysHost { public PlaySettings Settings { get; private set; } = new(); public void Remember(PlaySettings s) => Settings = s; public KeyMap? Map => map; }

    private static void Frame(Paper ui, IKeysHost host, string? click = null, string typed = "") { ui.Drawn.Clear(); ui.Called.Clear(); ui.Click = click; KeysPage.Draw(ui, host, [], typed); Assert.Null(ui.Click); }

    /// <summary>The page draws in a war (a live key map) and in the menu (none), with the arrows, after switching to W A S D, after a changed key and after "Reset to default keys".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_page_draws_with_both_layouts_and_after_a_reset(bool war)
    {
        var map = war ? new KeyMap(false) : null; var host = new Host(map); var ui = new Paper();
        Frame(ui, host); Assert.Contains("Camera control:", ui.Drawn); Assert.Contains("Panning speed (%)", ui.Drawn); Assert.Contains("Reset to default keys", ui.Drawn); Assert.Contains("A", ui.Drawn); // attack-move on A
        Frame(ui, host, KeysPage.Wasd); Assert.True(host.Settings.Wasd); if (map is not null) Assert.True(map.Wasd);
        Frame(ui, host); Assert.Contains("R", ui.Drawn); // attack-move on R with W A S D
        Frame(ui, host, "M"); Frame(ui, host, typed: "7"); Assert.Equal("7", host.Settings.Keys!["move"]); if (map is not null) Assert.Equal("7", map["move"]); // v0.1.2: every letter has a deed now (N is Kit)
        Frame(ui, host); Assert.Contains("7", ui.Drawn);
        Frame(ui, host, "Reset to default keys"); Assert.Empty(host.Settings.Keys!); Assert.True(host.Settings.Wasd); if (map is not null) { Assert.Equal("M", map["move"]); Assert.Equal("R", map["attack"]); }
        Frame(ui, host); Assert.DoesNotContain("7", ui.Drawn); Frame(ui, host, KeysPage.Arrows); Assert.False(host.Settings.Wasd); Frame(ui, host); Assert.Contains("A", ui.Drawn);
    }

    /// <summary>Every label on the page is a plain name of at most 4 words ("/" is not a word).</summary>
    [Fact]
    public void Every_key_label_is_at_most_four_words()
    {
        foreach (var (deed, says, _, _) in KeyMap.All.Concat(KeyMap.Direct))
        {
            var words = says.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(w => w.Any(char.IsLetterOrDigit));
            Assert.True(words is >= 1 and <= 4, $"{deed}: \"{says}\" is {words} words");
        }
    }

    /// <summary>PanSpeed 999 loads as 200, "NaN" and a file without it load the start value from interface.json, 3 loads as 25; the camera's numbers come from interface.json.</summary>
    [Fact]
    public void Panning_speed_loads_clamped()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dirtside-v011-pan-{Guid.NewGuid():N}.json"); var start = InterfaceData.Now.Camera.PanSpeedStart;
        try
        {
            Assert.InRange(start, PlaySettings.PanLeast, PlaySettings.PanMost); Assert.True(InterfaceData.Now.Camera.PanWidthsPerSecond > 0);
            File.WriteAllText(path, """{ "Volume": 0.3, "PanSpeed": 999 }"""); var s = PlaySettings.Load(path); Assert.Equal(PlaySettings.PanMost, s.PanSpeed); Assert.Equal(0.3f, s.Volume);
            File.WriteAllText(path, """{ "Volume": 0.3, "PanSpeed": "NaN" }"""); s = PlaySettings.Load(path); Assert.Equal(start, s.PanSpeed); Assert.Equal(0.3f, s.Volume);
            File.WriteAllText(path, """{ "Volume": 0.3 }"""); s = PlaySettings.Load(path); Assert.Equal(start, s.PanSpeed);
            File.WriteAllText(path, """{ "PanSpeed": 3 }"""); Assert.Equal(PlaySettings.PanLeast, PlaySettings.Load(path).PanSpeed);
            (s with { PanSpeed = 140 }).Save(path); Assert.Equal(140, PlaySettings.Load(path).PanSpeed);
        }
        finally { File.Delete(path); }
    }

    /// <summary>Every direct.* deed has its key button and its label on the page, and none may take Esc; in the W A S D layout W stays free for driving forward.</summary>
    [Fact]
    public void Every_direct_control_deed_is_on_the_page()
    {
        var map = new KeyMap(true); var host = new Host(map); var ui = new Paper(); Frame(ui, host);
        Assert.NotEmpty(KeyMap.Direct); Assert.Contains("Direct control", ui.Drawn);
        foreach (var (deed, says, _, _) in KeyMap.Direct) { Assert.Contains("key." + deed, ui.Called); Assert.Contains(says, ui.Drawn); Assert.NotNull(KeysPage.Refused(map, deed, "Escape")); }
        Assert.Null(KeysPage.Refused(map, "direct.forward", "W")); Assert.NotNull(KeysPage.Refused(map, "direct.grenade", map["direct"])); Assert.DoesNotContain("1", KeyMap.DirectKeys);
        // Review: keys that type nothing can be given back (Sprint on Shift, Vault on Space), the commander's deeds refuse the modifiers and the arrows.
        Assert.Equal("Shift", KeysPage.PressedKey(["Shift"])); Assert.Null(KeysPage.Refused(map, "direct.sprint", "Shift")); Assert.NotNull(KeysPage.Refused(map, "move", "Shift")); Assert.NotNull(KeysPage.Refused(map, "move", "Up"));
        host.Remember(host.Settings with { Wasd = true, Keys = new() { ["direct.sprint"] = "F1" } }); map.Use(true, host.Settings.Keys); Frame(ui, host, "F1"); // v0.1.2 (ui-build W4): F5 is a camera spot's, drawn first now KeysPage.Draw(ui, host, ["Shift"], ""); Assert.Equal("Shift", map["direct.sprint"]);
    }
}
