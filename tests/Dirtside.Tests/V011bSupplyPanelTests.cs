using System.Numerics;
using System.Reflection;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.1b, track supply (tutorial-run notes 21 and 30): the supply depot's panel and hover label, and the Supply panel. Crash and break checks only; each was seen failing
/// once (docs/reports/v011b-supply.md).</summary>
public class V011bSupplyPanelTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>A window on paper that keeps every line of text written this frame.</summary>
    private sealed class Paper : IUi
    {
        public readonly List<string> Texts = []; public Vector2 Size => new(1920, 1080);
        public void Call(string name) { } public void Call(string name, Vector2 at, Vector2 size) { }
        public bool Button(string text, float width = 0) => false;
        public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true) { Assert.True(float.IsFinite(at.X + at.Y + size.X + size.Y)); return true; } public void EndPanel() { } public void Text(string text, Vector4? colour = null, float size = 15) => Texts.Add(text);
        public bool Toggle(string text, ref bool on) => false; public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null) => false; public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names) => false;
        public bool TextBox(string id, ref string text, float width = 0) => false; public void SameLine() { } public void Space(float points = 8) { }
        public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false) { } public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) { }
        public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2) { } public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1) { } public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { }
    }

    [Fact]
    public void TheSupplyDepotNamesWhatItHoldsAndTheSupplyPanelIsShort()
    {
        using var d = new B5PanelTests.Desk(); var sim = d.Sim; var w = typeof(BattleSim).GetField("_w", Any)!.GetValue(sim)!; var ship = w.GetType().GetField("Ship", Any)!.GetValue(w)!;
        T F<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
        var kind = sim.BuildingKinds.First(k => k.Name == "depot").Number; var depot = typeof(BattleSim).GetMethod("Place", Any)!.Invoke(sim, [kind, F<float>(ship, "X") + 60, F<float>(ship, "Z") + 60, 0f, 1f])!;
        var number = F<int>(depot, "Number"); F<int[]>(depot, "Has")[(int)Good.Shells] = 12; F<int[]>(depot, "Has")[(int)Good.Coal] = 5; F<int[]>(depot, "Coming")[(int)Good.Cartridges] = 3; for (var t = 0; t < 25; t++) sim.Step();

        // The depot's panel (note 21): each line says what it is, with its most; nothing else but its name and health.
        var panels = new WarPanels(d.C); var p = new Paper(); d.C.ChosenBuilding = number; panels.Update(d.C, d.I); panels.Draw(d.C, p);
        Assert.Contains("Ammunition 0 / 200", p.Texts); Assert.Contains("Shells 12 / 200", p.Texts); Assert.Contains(p.Texts, x => x.StartsWith("Coal 5 / "));
        Assert.DoesNotContain(p.Texts, x => x.Contains("Iron") || x.Contains("Food") || x.Contains("Steel"));

        // Its hover label (note 21): only what it holds, no "Open", no "+3" on the way.
        using var sight = new WarSight(d.C); typeof(WarSight).GetMethod("Look", Any)!.Invoke(sight, null); var labels = new WarLabels(d.C);
        var words = Activator.CreateInstance(typeof(WarLabels).GetNestedType("Words", Any)!)!; var all = new BuildingNow[1300]; var n = sim.CopyBuildings(all); var b = all[..n].First(x => x.Number == number);
        typeof(WarLabels).GetMethod("Say", Any)!.Invoke(labels, [sim, sight, words, b, sim.BuildingKinds[kind]]); string Of(string f) => (string)words.GetType().GetField(f)!.GetValue(words)!;
        Assert.Equal("Shells 12   Coal 5", Of("Store")); Assert.DoesNotContain("Open", Of("Doing"));

        // The Supply panel (note 30): a few lines, never one a line for every good.
        p.Texts.Clear(); d.C.ChosenBuilding = -1; panels.ShowSupply(d.C); panels.Update(d.C, d.I); panels.Draw(d.C, p);
        Assert.True(p.Texts.Count is > 0 and <= 4, "the Supply panel: " + string.Join(" | ", p.Texts)); Assert.DoesNotContain(p.Texts, x => x.Contains("ready of") || x.Contains("a minute"));
    }
}
