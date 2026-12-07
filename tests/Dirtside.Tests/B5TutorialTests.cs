using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, track tutorial (items 17 and 25): crash and break checks only. Every name a tutorial step points at is one the window really names (ui.Call), every
/// "land:" thing is one the tutorial can find, and every step's pointer and test run without throwing. Each was seen failing once (docs/reports/b5-tutorial.md).</summary>
public class B5TutorialTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly string[] Families = ["order", "formation", "build", "make", "recipe", "depot", "supply", "strip", "squads", "time", "map", "panel", "tutorial", "research", "queue"];

    /// <summary>A window on paper that only remembers the names called.</summary>
    private sealed class Paper : IUi
    {
        public readonly HashSet<string> Called = []; public Vector2 Size => new(1920, 1080);
        public void Call(string name) => Called.Add(name); public void Call(string name, Vector2 at, Vector2 size) => Called.Add(name);
        public bool Button(string text, float width = 0) => false; public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) => true; public void EndPanel() { }
        public void Text(string text, Vector4? colour = null, float size = 15) { } public bool Toggle(string text, ref bool on) => false;
        public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { } public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { }
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    private static string Src(params string[] path) => Path.Combine([B5ContractsTests.Repo(), "src", "Dirtside", .. path]);
    private static BattleSim War() => BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0));

    /// <summary>Every name the window can have: literal ui.Call names in the game's code, the command panel's cells and formation rows, and the names made from the war's own
    /// data (a building to build, a recipe, a thing to make), plus what the top strip really draws (its goods and speeds).</summary>
    private static HashSet<string> WindowNames(BattleSim war)
    {
        var names = new HashSet<string>(); var all = string.Join("\n", Directory.GetFiles(Src(), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        foreach (Match m in Regex.Matches(all, "\\.Call\\(\"([^\"]+)\"\\s*[,)]")) names.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Src("Play", "CommandPanel.cs")), "new\\(\"(order\\.[a-z]+)\"")) names.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Src("Play", "CommandPanel.cs")), "\\(\"([a-z]+)\", \"[A-Z][a-z]+\", (?:null|Formation\\.[A-Za-z]+), \"")) names.Add("formation." + m.Groups[1].Value);
        Assert.True(names.Contains("formation.line") && names.Contains("order.build"), "the reading of the code's names is broken");
        if (all.Contains("Call(\"build.\" + k.Name)")) foreach (var k in war.BuildingKinds) if (k.Side == Side.Humans && k.CanBuild) names.Add("build." + k.Name);
        if (all.Contains("Call(\"recipe.\" + WarBar.Key(r.Shown)")) foreach (var r in war.Recipes) names.Add("recipe." + WarBar.Key(r.Shown));
        if (all.Contains("Call(\"make.\" + m.Name)")) foreach (var m in war.Makes) if (m.Side == Side.Humans) names.Add("make." + m.Name);
        var paper = new Paper(); new HudStrip().Draw(paper, war, 754.3, 1, [0.25f, 0.5f, 1, 2, 4, 16, 64], [new("Soldiers", "Sol", 99)], 61, out _); names.UnionWith(paper.Called);
        Assert.Contains(names, n => n.StartsWith("strip.", StringComparison.Ordinal));
        return names;
    }

    /// <summary>A war in a play context with the tutorial on, as the Build 5 panel tests make one (no window, no graphics card).</summary>
    private static (PlayContext C, Tutorial T) Context(BattleSim war)
    {
        var camera = new OrbitCamera { ViewWidthMetres = 300 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = war, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = war, Camera = camera, Setup = new PlaySetup { Tutorial = true },
            Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => -1,
        };
        return (c, new Tutorial(c));
    }

    /// <summary>Every step's pointer (a name on the window, or "land:" and a thing) and its test, at every step, without throwing; and the names the pointers give, with the ones
    /// written in Tutorial.cs, are all named somewhere by the window.</summary>
    [Fact]
    public void Every_tutorial_pointer_resolves_to_a_real_name()
    {
        using var war = War(); for (var t = 0; t < 20; t++) war.Step(); var window = WindowNames(war); var (c, tut) = Context(war); using var held = tut;
        Assert.True(tut.On && tut.Count > 30, $"the tutorial didn't start, or has only {tut.Count} steps");
        var text = File.ReadAllText(Src("Play", "Tutorial.cs")); var pointed = new HashSet<string>(); var land = new HashSet<string>();
        var family = string.Join("|", Families);
        foreach (Match m in Regex.Matches(text, $"\"((?:{family})(?:\\.[a-z0-9_]+)+)\"")) pointed.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(text, "Put\\(c, \"([a-z_]+)\"\\)")) pointed.Add("build." + m.Groups[1].Value);
        foreach (Match m in Regex.Matches(text, "\"land:([a-z_ ]+)\"")) land.Add(m.Groups[1].Value);
        Assert.Contains("build.crate", pointed); Assert.Contains("make.worker", pointed); Assert.Contains("land:depot".Split(':')[1], land); // v0.1.1: the crate step, note 25's Workers

        // Walk the steps: each pointer and test is asked, as each frame asks them, and what each pointer gives is kept.
        var steps = (System.Collections.IList)typeof(Tutorial).GetField("_steps", Any)!.GetValue(tut)!; var at = typeof(Tutorial).GetField("_step", Any)!; var input = new PlayInput { Dt = 0.05f };
        for (var i = 0; i < steps.Count; i++)
        {
            at.SetValue(tut, i); var s = steps[i]!; var id = (string)s.GetType().GetProperty("Id")!.GetValue(s)!;
            var point = (Func<PlayContext, string>)s.GetType().GetProperty("Point")!.GetValue(s)!; var done = (Func<PlayContext, bool>)s.GetType().GetProperty("Done")!.GetValue(s)!;
            var e = Record.Exception(() => { tut.Update(c, input); at.SetValue(tut, i); var p = point(c); _ = done(c); if (p.StartsWith("land:", StringComparison.Ordinal)) land.Add(p[5..]); else if (p != "") pointed.Add(p); });
            Assert.True(e is null, $"step {i + 1} \"{id}\" threw: {e}");
        }
        tut.Skip(true); Assert.False(tut.On);

        foreach (var n in pointed) Assert.True(window.Contains(n), $"the tutorial points at \"{n}\", which nothing on the window is called");
        var known = new HashSet<string> { "ship", "squad", "engineers", "iron", "coal", "base" }; foreach (var k in war.BuildingKinds) if (k.Side == Side.Humans) known.Add(k.Name);
        foreach (var l in land) Assert.True(known.Contains(l), $"the tutorial points at \"land:{l}\", which it can't find on the land");
    }
}
