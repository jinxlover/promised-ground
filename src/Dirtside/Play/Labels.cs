using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>One line of a label. v0.1.1 (cards, A4): Price: a price drawn as icons after the words ([iron] x20 [clock] 20 s), Seconds the time in it (0: none); null: words only. Have: what is in store (a number red while there is less, A4.4); null: not asked. Icon: v0.3.9 (v039-signs): a picture of the sheet before the words, or alone.</summary>
public readonly record struct LabelLine(string Text, Vector4 Ink, float Size = 14, Cost? Price = null, float Seconds = 0, Func<Good, int>? Have = null, string? Icon = null)
{
    private float Pic(Func<string, bool>? has) => Icon is { } i && has?.Invoke(i) == true ? Size * 1.15f + (Text == "" ? 0 : 5) : 0;
    /// <summary>The line's width in points: the words, and the price row after them.</summary>
    public float Wide(Func<string, float, float> measure, Func<string, bool>? has)
    {
        var w = Pic(has) + (Text == "" ? 0 : measure(Text, Size)); if (Price is not { } p) return w; return w + (Text == "" ? 0 : Size * 0.5f) + CostCard.RowWide(p, Size, Seconds, 0, measure, has);
    }
    /// <summary>Draws the line with its top left there.</summary>
    public void Draw(IUi ui, Vector2 at, float fade, Func<string, float, float> measure, Func<string, bool>? has)
    {
        var ink = Ink with { W = Ink.W * fade }; if (Pic(has) is var pic and > 0) { ui.Icon(Icon!, at, Size * 1.15f, new Vector4(1, 1, 1, fade)); at.X += pic; } if (Text != "") ui.TextAt(at, Text, ink, Size); if (Price is not { } p) return;
        var x = at.X + (Text == "" ? 0 : measure(Text, Size) + Size * 0.5f); CostCard.Row(ui, new Vector2(x, at.Y), p, Size, Have, Seconds, 0, measure, has, ink);
    }
}

/// <summary>
/// The one place that decides where words stand on the battlefield. Parts say what they want written over what, each frame, in any order; nothing is drawn until all have spoken.
/// Then: one label for each thing (the same key twice gives one label with both's lines), a dark plate behind it, nothing over another label or under a panel. Who finds no room moves
/// aside; who still finds none goes, the least important first. v0.3.10: last of all, in what room is left, what the men say (Labels.Speech.cs).
/// </summary>
public sealed partial class Labels
{
    /// <summary>How important a label is. Within the same, the nearer to the cursor the more.
    /// Reading: the developer's Thoughts readout, over all.</summary>
    public const int Reading = 500, Chosen = 400, Trouble = 300, Mission = 200, Plain = 100, Debug = 50;
    private sealed class One { public string Key = ""; public Vector2 At; public int Weight, Frame = -9, Try; public float Bar, Fade, Wide, High; public bool Placed; public Vector4 Edge, Box; public readonly List<LabelLine> Lines = new(4); }
    private readonly Dictionary<string, One> _by = []; private readonly List<One> _now = new(256); private readonly List<Vector4> _taken = new(256), _shut = new(32); private int _frame;
    private static readonly Vector4 Plate = UiStyle.Glass with { W = UiStyle.Plate }, Hairline = Ui.Bone with { W = UiStyle.EdgeAlpha }; // the panels' glass, lighter, with their hairline

    /// <summary>How many were asked for and how many found room, for tests and the developer panel.</summary>
    public int Asked { get; private set; } public int Shown { get; private set; }
    /// <summary>What was drawn in the last frame: left, top, right, bottom.</summary>
    public ReadOnlySpan<Vector4> Drawn => CollectionsMarshal.AsSpan(_taken);

    private static readonly List<string> Groups = [], Buildings = []; private static string Of(List<string> kept, string what, int n) { while (kept.Count <= n) kept.Add(what + kept.Count); return kept[n]; }
    /// <summary>The key of a group's label, of a building's. Whoever writes over them uses these, so that there is one label and not two.</summary>
    public static string Group(int number) => Of(Groups, "group ", number); public static string Building(int number) => Of(Buildings, "building ", number);

    /// <param name="key">What it belongs to: "group 12", "building 1003". Build the text once and keep it, not every frame.</param>
    /// <param name="at">On the window, in points: the label stands above this.</param>
    /// <param name="edge">A coloured edge on the left, for whose it is. Nothing: none.</param>
    /// <param name="bar">0..1: a bar of health under the words. Below 0: none.</param>
    public void Say(string key, Vector2 at, int weight, ReadOnlySpan<LabelLine> lines, Vector4 edge = default, float bar = -1, float fade = 1)
    {
        if (!_by.TryGetValue(key, out var o)) _by[key] = o = new One { Key = key }; if (o.Frame != _frame) { o.Frame = _frame; o.Lines.Clear(); o.At = at; o.Weight = weight; o.Edge = edge; o.Bar = bar; o.Fade = fade; _now.Add(o); } else { o.Weight = Math.Max(o.Weight, weight); if (bar >= 0) o.Bar = bar; if (edge.W > 0) o.Edge = edge; o.Fade = MathF.Max(o.Fade, fade); } foreach (var l in lines) if (l.Text != "" || l.Price is not null || l.Icon is not null) o.Lines.Add(l);
    }
    /// <summary>One line over a place on the land, if it is on the window.</summary>
    public void Say(IUi paper, string key, Vector2 map, float lift, int weight, string text, Vector4 ink, float size = 14) { if (paper is not Ui ui) { paper.Word(map, lift, text, ink, size); return; } if (ui.Project is { } p && p(map, lift, out var at) && at.X > -50 && at.Y > -20 && at.X < ui.Size.X + 50 && at.Y < ui.Size.Y + 50) Say(key, at, weight, [new LabelLine(text, ink, size)]); }

    /// <summary>Nothing is written here in this frame: a strip, a map in the corner.</summary>
    public void Keep(Vector2 at, Vector2 size) => _shut.Add(new Vector4(at, at.X + size.X, at.Y + size.Y));

    /// <summary>v0.3.10 (comments-bubble): the same for loose words that are drawn there (<see cref="IUi.TextAt"/>; middle: as there).</summary>
    public void KeepWords(IUi paper, Vector2 at, string text, float size, bool middle = false)
    {
        if (paper is not Ui ui || text == "") return; var wide = ui.Measure(text, size); if (middle) at -= new Vector2(wide / 2, Ui.MiddleLift(size)); Keep(at - new Vector2(4, 2), new Vector2(wide + 8, size * 1.2f + 4));
    }

    // v0.1.2 (rtsui; 3-hour run issue 13): more places to try, further out, each a label's size plus interface.json rts.labelStep apart, so a blocked label moves clear of the
    // one in its way instead of a few points; a label moved off its place is tied to it by a clear leader line ending in a dot.
    private static readonly Vector2[] Ways = [new(0, 0), new(0, -1), new(0.55f, -0.5f), new(-0.55f, -0.5f), new(0, 1), new(1.05f, 0), new(-1.05f, 0), new(0, -2), new(0.55f, -1.5f), new(-0.55f, -1.5f),
        new(1.05f, -1), new(-1.05f, -1), new(0, -3), new(1.05f, 1), new(-1.05f, 1), new(1.6f, -2), new(-1.6f, -2), new(0, 2)];
    private static readonly Vector4 Leader = Ui.Bone with { W = 0.8f };

    /// <summary>Nothing is drawn in this frame (the interface is hidden, F10): what was asked is let go.</summary>
    public void Skip() { _now.Clear(); _shut.Clear(); Silence(); _frame++; }

    /// <summary>The window calls this once a frame, after all parts.</summary>
    public void Draw(Ui ui, Vector2 mouse)
    {
        ui.Panels(_shut); _shut.AddRange(ui.Worded); /* v0.3.9: words written straight on the land (an order's number, a fire's seconds) keep their place too */ _taken.Clear(); Asked = _now.Count; Shown = 0; foreach (var o in _now) { o.Wide = 0; o.High = o.Bar >= 0 ? 12 : 5; foreach (var l in o.Lines) { o.Wide = MathF.Max(o.Wide, l.Wide(ui.Measurer, ui.Holds)); o.High += l.Size * 1.2f; } o.Wide += 16; }
        _now.Sort((a, b) => a.Weight != b.Weight ? b.Weight - a.Weight : Vector2.DistanceSquared(a.At, mouse).CompareTo(Vector2.DistanceSquared(b.At, mouse)) is var d and not 0 ? d : string.CompareOrdinal(a.Key, b.Key));
        foreach (var o in _now)
        {
            o.Placed = false; if (o.Lines.Count == 0) continue; var size = new Vector2(o.Wide, o.High); Vector4 box = default; var found = false; for (var n = 0; n < Ways.Length && !found; n++)
            {
                // Where it stood in the last frame first, so that labels don't jump about.
                var k = n == 0 ? o.Try : n <= o.Try ? n - 1 : n; var at = o.At + new Vector2(-o.Wide / 2, -o.High) + Ways[k] * (size + new Vector2(Step)); if (at.X < 2 || at.Y < 2 || at.X + size.X > ui.Size.X - 2 || at.Y + size.Y > ui.Size.Y - 2) continue;
                box = new Vector4(at, at.X + size.X, at.Y + size.Y); if (Over(_shut, box) || Over(_taken, box) || TooFar(o, box)) continue; found = true; o.Try = k;
            }
            if (!found) { o.Try = 0; continue; } _taken.Add(box); Shown++; o.Placed = true; o.Box = box;
        }
        // v0.3.9: every leader line first, then the plates: a line never runs over another label's words.
        foreach (var o in _now)
        {
            if (!o.Placed || o.Try == 0) continue; var box = o.Box; var dot = InterfaceData.Now.Rts.LeaderDot; ui.Line2(o.At, new Vector2(Math.Clamp(o.At.X, box.X, box.Z), Math.Clamp(o.At.Y, box.Y, box.W)), Leader with { W = Leader.W * o.Fade }, 1.6f); ui.Box(o.At - new Vector2(dot / 2), new Vector2(dot), Leader with { W = Leader.W * o.Fade }, dot / 2);
        }
        foreach (var o in _now)
        {
            if (!o.Placed) continue; var corner = new Vector2(o.Box.X, o.Box.Y); var size = new Vector2(o.Wide, o.High);
            ui.Box(corner, size, Plate with { W = (o.Weight >= Reading ? UiStyle.Glass.W : Plate.W) * o.Fade }, UiStyle.Round); Edge(ui, corner, size, Hairline with { W = Hairline.W * o.Fade }); if (o.Edge.W > 0) ui.Box(corner, new Vector2(3, size.Y), o.Edge with { W = o.Edge.W * o.Fade }); var y = 2f; foreach (var l in o.Lines) { l.Draw(ui, corner + new Vector2(9, y), o.Fade, ui.Measurer, ui.Holds); y += l.Size * 1.2f; }
            if (o.Bar < 0) continue; var full = size.X - 18; ui.Box(corner + new Vector2(9, size.Y - 7), new Vector2(full, 4), new Vector4(0.12f, 0.11f, 0.10f, o.Fade)); ui.Box(corner + new Vector2(9, size.Y - 7), new Vector2(full * Math.Clamp(o.Bar, 0, 1), 4), Palette.Share(o.Bar) with { W = o.Fade } /* v0.1.2 (app): the colour set */);
        }
        Speak(ui, mouse); // v0.3.10 (comments-bubble): the men's words last, where there is room
        _now.Clear(); _shut.Clear(); if (++_frame % 600 == 0) foreach (var (k, o) in _by) if (_frame - o.Frame > 600) _by.Remove(k);
    }
    private static void Edge(Ui ui, Vector2 at, Vector2 size, Vector4 ink) { var e = UiStyle.Edge; ui.Box(at, new Vector2(size.X, e), ink); ui.Box(at + new Vector2(0, size.Y - e), new Vector2(size.X, e), ink); ui.Box(at, new Vector2(e, size.Y), ink); ui.Box(at + new Vector2(size.X - e, 0), new Vector2(e, size.Y), ink); }
    private static float Step => InterfaceData.Now.Rts.LabelStep;
    /// <summary>v0.1.3 (#20): a squad's tag stays by its men: moved aside no further than interface.json rts.labelReach points, or not drawn (the strip has every squad).</summary>
    private static bool TooFar(One o, in Vector4 box) => o.Key.StartsWith("group ", StringComparison.Ordinal) && Vector2.Distance(o.At, new Vector2(Math.Clamp(o.At.X, box.X, box.Z), Math.Clamp(o.At.Y, box.Y, box.W))) > InterfaceData.Now.Rts.LabelReach;
    private static bool Over(List<Vector4> l, in Vector4 b) { foreach (var o in l) if (b.X < o.Z && b.Z > o.X && b.Y < o.W && b.W > o.Y) return true; return false; }
}
