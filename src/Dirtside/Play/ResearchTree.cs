using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Build 4 (the owner: "research tree redone to look and work like Factorio's"): the research tree. Tech cards with their icons (assets/ui/tech, drawn by tools/icons/make_tech_icons.py),
/// lines to their prerequisites, green when known, amber when it can be researched now, red when something must be known first. Columns by prerequisite depth, rows packed.
/// Drag to move it, the wheel zooms where the mouse is. Click a card: its details beside the tree (cost, time, what it opens, what it needs), and the queue's buttons.
/// The queue runs along the top: the first is researched, with its progress bar. Everything is asked of <see cref="IWar"/>; every button gives an <see cref="OrderKind.Research"/> order.
/// Opened with I (the deed "research") and the Research buttons; owned and drawn by <see cref="WarPanels"/>.
/// </summary>
public sealed class ResearchTree
{
    private static readonly Vector4 Known = new(0.42f, 0.66f, 0.26f, 1), KnownFill = new(0.09f, 0.14f, 0.07f, 0.96f), Can = new(0.95f, 0.62f, 0.12f, 1), CanFill = new(0.16f, 0.11f, 0.05f, 0.96f),
        Locked = new(0.62f, 0.18f, 0.12f, 1), LockedFill = new(0.09f, 0.065f, 0.06f, 0.96f), Line = new(0.40f, 0.38f, 0.34f, 0.9f), Bar = new(0.95f, 0.52f, 0.07f, 1), Iron = new(0.62f, 0.64f, 0.66f, 1),
        Copper = new(0.85f, 0.48f, 0.24f, 1), Coal = new(0.20f, 0.20f, 0.22f, 1), Food = new(0.50f, 0.70f, 0.30f, 1), Time = new(0.62f, 0.59f, 0.52f, 1);
    private const float Details = 340, QueueTall = 70;

    /// <summary>The tree is open.</summary>
    public bool Open { get; set; }
    private MakeInfo[] _techs = []; private string[][] _names = []; private int[][] _needs = []; private (int Col, int Row)[] _at = []; private readonly Dictionary<int, int> _byMake = [];
    private readonly Dictionary<int, string> _unlocks = []; private readonly QueueNow[] _q = new QueueNow[64]; private readonly int[] _queue = new int[64]; private int _queueN;
    private Vector2 _pan = new(30, 30); private float _zoom = 0.75f, _dragged; private int _chosen = -1, _shipNumber = -1;

    /// <summary>The war's makes, asked again now and then by the panels: the cards are laid out once, their state (known, why not) is kept fresh.</summary>
    public void Set(IReadOnlyList<MakeInfo> makes, Func<string, float, float> measure)
    {
        var n = 0; foreach (var m in makes) if (m.Side == Side.Humans && m.Made == Made.Research) n++;
        if (n != _techs.Length) { _techs = new MakeInfo[n]; _byMake.Clear(); _unlocks.Clear(); _at = []; }
        var i = 0; foreach (var m in makes) if (m.Side == Side.Humans && m.Made == Made.Research) { _techs[i] = m; _byMake[m.Number] = i; i++; }
        if (_at.Length == n && n > 0) return; // the same tree: only its state changed
        _needs = new int[n][]; _names = new string[n][];
        for (var k = 0; k < n; k++)
        {
            var list = new List<int>(); foreach (var need in _techs[k].Needs) for (var j = 0; j < n; j++) if (_techs[j].Name == need) list.Add(j); _needs[k] = [.. list];
            _names[k] = Wrap(Plain(_techs[k].Shown), ResearchLayout.CardW - 12, 14, measure);
        }
        _at = ResearchLayout.Lay(_needs);
    }

    /// <summary>"Research: deeper mines" is "Deeper mines" on its card.</summary>
    public static string Plain(string shown) { var s = shown.StartsWith("Research: ", StringComparison.Ordinal) ? shown[10..] : shown; return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s; }

    private static string[] Wrap(string text, float width, float size, Func<string, float, float> measure)
    {
        var lines = new List<string>(); var now = ""; foreach (var word in text.Split(' ')) { var longer = now == "" ? word : now + " " + word; if (now != "" && measure(longer, size) > width) { lines.Add(now); now = word; } else now = longer; }
        if (now != "") lines.Add(now); return [.. lines.Take(3)];
    }

    private bool IsKnown(int t) => _techs[t].Done;
    private bool Ready(int t) { foreach (var p in _needs[t]) if (!IsKnown(p)) return false; return true; }
    private int Place(int t) { for (var i = 0; i < _queueN; i++) if (_queue[i] == _techs[t].Number) return i; return -1; }

    private static void Give(PlayContext c, int make, float how, string deed) { c.Battle.Give(new Order(OrderKind.Research, -1, how, What: make)); c.Deeds.Did(deed); }

    public void Draw(PlayContext c, IUi ui, IWar w)
    {
        if (!Open || _techs.Length == 0) return; var u = ui as Ui; float Measure(string s, float size) => u?.Measure(s, size) ?? s.Length * size * 0.5f;
        _shipNumber = w.War.Ours; _queueN = 0; var head = new QueueNow(-1, 0, false, ""); var qn = w.CopyQueue(_shipNumber, _q);
        for (var i = 0; i < qn && _queueN < _queue.Length; i++) if (_byMake.ContainsKey(_q[i].Make)) { if (_queueN == 0) head = _q[i]; _queue[_queueN++] = _q[i].Make; }
        var top = UiStyle.PanelsY; var wide = MathF.Max(400, ui.Size.X - 12 - 172); var tall = MathF.Max(300, ui.Size.Y - top - 130); var at = new Vector2(12, top);
        var treeWide = wide - Details - 8; Canvas(c, ui, u, at, new Vector2(treeWide, tall), head, Measure);
        Card(c, ui, u, at + new Vector2(treeWide + 8, 0), new Vector2(Details, tall), head);
    }

    // ---- The tree itself

    private void Canvas(PlayContext c, IUi ui, Ui? u, Vector2 at, Vector2 size, QueueNow head, Func<string, float, float> measure)
    {
        // the panel is as tall as asked: its rows are reserved by one space, and everything is drawn loose inside it (clipped to it)
        if (!ui.Panel("research tree", "Research  (I closes)", at, size, false)) { ui.EndPanel(); return; }
        ui.Space(size.Y - UiStyle.TitleBar - 2 * UiStyle.Pad + UiStyle.Gap - 1); // a point short, so it never scrolls
        var area = at + new Vector2(0, UiStyle.TitleBar + QueueTall); var areaSize = size - new Vector2(0, UiStyle.TitleBar + QueueTall);
        if (u is not null && u.Over("research tree") && u.Wheel != 0 && Inside(u.Mouse, area, areaSize))
        {
            var was = _zoom; _zoom = Math.Clamp(_zoom * MathF.Pow(1.15f, u.Wheel), 0.3f, 1.6f); var world = (u.Mouse - area - _pan) / was; _pan = u.Mouse - area - world * _zoom;
        }
        var origin = area + _pan; float cw = ResearchLayout.CardW * _zoom, ch = ResearchLayout.CardH * _zoom;
        Vector2 Corner(int t) => origin + ResearchLayout.Place(_at[t]) * _zoom;

        // lines first, under the cards: right side of the prerequisite to left side of the card, with an elbow halfway between the columns
        for (var t = 0; t < _techs.Length; t++) foreach (var p in _needs[t])
        {
            var lit = t == _chosen || p == _chosen; var ink = lit ? Bar : IsKnown(p) ? Known with { W = 0.8f } : Line; var width = (lit ? 3f : 2f) * MathF.Max(0.6f, _zoom);
            var a = Corner(p) + new Vector2(cw, ch / 2); var b = Corner(t) + new Vector2(0, ch / 2); var mx = b.X - (ResearchLayout.StepX - ResearchLayout.CardW) * _zoom / 2;
            ui.Line2(a, new Vector2(mx, a.Y), ink, width); ui.Line2(new Vector2(mx, a.Y), new Vector2(mx, b.Y), ink, width); ui.Line2(new Vector2(mx, b.Y), b, ink, width);
        }

        var pressedOn = -1; var anyHeld = false;
        for (var t = 0; t < _techs.Length; t++)
        {
            var p = Corner(t); if (p.X > area.X + areaSize.X || p.Y > area.Y + areaSize.Y || p.X + cw < area.X || p.Y + ch < area.Y) continue;
            // only the part of the card inside the tree takes the mouse: a card under the queue strip must not steal the strip's clicks
            var lo = Vector2.Max(p, area); var hi = Vector2.Min(p + new Vector2(cw, ch), area + areaSize); var (hover, held, clicked) = (false, false, false);
            if (u is not null && hi.X > lo.X && hi.Y > lo.Y) { u.Call("research." + _techs[t].Name); /* the tutorial and the panels script find a card by this name */ (hover, held, clicked) = u.Area("card." + _techs[t].Name, lo, hi - lo); }
            anyHeld |= held; if (clicked && _dragged < 6 && u is not null && Inside(u.Mouse, area, areaSize)) pressedOn = t;
            DrawCard(ui, u, t, p, cw, ch, hover, head);
        }
        if (u is not null)
        {
            var (_, held, _) = u.Area("canvas", area, areaSize); anyHeld |= held;
            if (anyHeld) { _pan += u.Moved; _dragged += u.Moved.Length(); } else _dragged = 0;
        }
        if (pressedOn >= 0) { _chosen = pressedOn; c.Deeds.Did("research card"); }

        // the queue along the top, over the tree
        var qa = at + new Vector2(0, UiStyle.TitleBar); ui.Box(qa, new Vector2(size.X, QueueTall), UiStyle.Glass with { W = 0.97f });
        ui.TextAt(qa + new Vector2(12, 8), _queueN == 0 ? "Nothing is being researched. Click a card, then Research." : "Queue", _queueN == 0 ? Ui.Dim : Ui.Bone, 14);
        for (var i = 0; i < _queueN; i++)
        {
            if (!_byMake.TryGetValue(_queue[i], out var t)) continue; var box = qa + new Vector2(70 + i * 56, 8); if (box.X + 48 > qa.X + size.X) break;
            var (hover, _, clicked) = u?.Area("queue." + i, box, new Vector2(48, 48)) ?? default; if (clicked) _chosen = t;
            ui.Box(box, new Vector2(48, 48), t == _chosen ? Bar : hover ? Ui.Bone with { W = 0.5f } : Line, 4); ui.Box(box + Vector2.One * 2, new Vector2(44, 44), CanFill, 3);
            if (u is null || !u.Icon(box + Vector2.One * 4, new Vector2(40, 40), _techs[t].Icon)) ui.TextAt(box + new Vector2(24, 24), Initials(_techs[t].Shown), Ui.Bone, 14, middle: true);
            ui.TextAt(box + new Vector2(3, 1), (i + 1).ToString(), Ui.Bone, 11);
            if (i == 0) { ui.Box(box + new Vector2(0, 51), new Vector2(48, 6), Line, 2); ui.Box(box + new Vector2(0, 51), new Vector2(48 * Math.Clamp(head.Part, 0, 1), 6), Bar, 2); }
        }
        if (head.Make >= 0 && head.Why != "") ui.TextAt(qa + new Vector2(70 + MathF.Min(_queueN, 12) * 56 + 8, 22), "Waiting: " + head.Why, Can, 13);
        ui.EndPanel();
    }

    private static bool Inside(Vector2 m, Vector2 at, Vector2 size) => m.X >= at.X && m.Y >= at.Y && m.X < at.X + size.X && m.Y < at.Y + size.Y;
    private static string Initials(string shown) { var s = Plain(shown); return s.Length >= 2 ? s[..2] : s; }

    private void DrawCard(IUi ui, Ui? u, int t, Vector2 p, float cw, float ch, bool hover, QueueNow head)
    {
        var known = IsKnown(t); var ready = Ready(t); var frame = known ? Known : ready ? Can : Locked; var fill = known ? KnownFill : ready ? CanFill : LockedFill; var z = _zoom;
        if (t == _chosen) ui.Box(p - Vector2.One * 3 * z, new Vector2(cw, ch) + Vector2.One * 6 * z, Ui.Glow, 7 * z);
        ui.Box(p, new Vector2(cw, ch), hover ? frame with { W = 1 } : frame with { W = 0.85f }, 5 * z); ui.Box(p + Vector2.One * 3 * z, new Vector2(cw, ch) - Vector2.One * 6 * z, fill, 4 * z);
        var icon = 84 * z; var ip = p + new Vector2((cw - icon) / 2, 8 * z); ui.Box(ip - Vector2.One * 2 * z, new Vector2(icon, icon) + Vector2.One * 4 * z, new Vector4(0, 0, 0, 0.35f), 4 * z);
        if (u is null || !u.Icon(ip, new Vector2(icon, icon), _techs[t].Icon, known || ready ? 0 : 0.8f, known || ready ? 1 : 0.7f)) ui.TextAt(ip + new Vector2(icon / 2, icon / 2), Initials(_techs[t].Shown), Ui.Bone, 26 * z, middle: true);
        var queued = Place(t); if (queued >= 0)
        {
            ui.Box(p + new Vector2(5, 5) * z, new Vector2(22, 20) * z, Bar, 4 * z); ui.TextAt(p + new Vector2(16, 15) * z, (queued + 1).ToString(), Ui.Black with { W = 1 }, 13 * z, middle: true);
            if (queued == 0) { var bar = new Vector2(icon, 6 * z); var bp = ip + new Vector2(0, icon - 6 * z); ui.Box(bp, bar, new Vector4(0, 0, 0, 0.7f), 2 * z); ui.Box(bp, bar with { X = bar.X * Math.Clamp(head.Part, 0, 1) }, Bar, 2 * z); }
        }
        if (z < 0.45f) return; // small: the icon alone says it
        var names = _names[t]; var y = ip.Y + icon + 4 * z; foreach (var line in names) { ui.TextAt(new Vector2(p.X + cw / 2, y + 8 * z), line, known ? Ui.Bone : ready ? Ui.Bone : Ui.Bone with { W = 0.6f }, 13 * z, middle: true); y += 15 * z; }
        if (z < 0.7f || known) return;
        // the price on the card: a dot of each good's colour and its number, then the time
        var cost = _techs[t].Cost; var x = p.X + 8 * z; var cy = p.Y + ch - 17 * z;
        foreach (var (good, ink) in (ReadOnlySpan<(Good, Vector4)>)[(Good.Iron, Iron), (Good.Copper, Copper), (Good.Coal, Coal), (Good.Food, Food)])
        {
            if (cost[good] <= 0) continue; ui.Box(new Vector2(x, cy + 3 * z), new Vector2(9, 9) * z, ink, 4.5f * z); var n = cost[good].ToString(); ui.TextAt(new Vector2(x + 11 * z, cy - 1 * z), n, Ui.Bone, 11 * z); x += (17 + n.Length * 7) * z;
        }
        ui.TextAt(new Vector2(MathF.Max(x, p.X + cw - 38 * z), cy - 1 * z), $"{_techs[t].Seconds:0}s", Time, 11 * z);
    }

    // ---- The chosen card's details and the queue's buttons

    private void Card(PlayContext c, IUi ui, Ui? u, Vector2 at, Vector2 size, QueueNow head)
    {
        if (!ui.Panel("research card", "Research", at, size, false)) { ui.EndPanel(); return; }
        if (_chosen < 0 || _chosen >= _techs.Length)
        {
            ui.Text("Click a card to see what it costs, what it needs and what it opens.", Ui.Dim, 14);
            ui.Text("Green: known. Amber: can be researched now. Red: something must be known first; researching it puts that first in the queue.", Ui.Dim, 13);
            ui.Text("Drag to move the tree; the wheel zooms.", Ui.Dim, 13);
        }
        else
        {
            var t = _chosen; var m = _techs[t]; var top = at + new Vector2(UiStyle.Pad, UiStyle.TitleBar + UiStyle.Pad);
            ui.Box(top, new Vector2(104, 104), IsKnown(t) ? KnownFill : Ready(t) ? CanFill : LockedFill, 6); if (u is null || !u.Icon(top + Vector2.One * 4, new Vector2(96, 96), m.Icon)) ui.TextAt(top + new Vector2(52, 52), Initials(m.Shown), Ui.Bone, 30, middle: true);
            ui.Space(112); ui.Text(Plain(m.Shown), Ui.Bone, 18);
            var queued = Place(t); var state = IsKnown(t) ? "Known." : queued == 0 ? $"Being researched: {head.Part * 100:0}%{(head.Why != "" ? ". Waiting: " + head.Why : "")}" : queued > 0 ? $"In the queue, number {queued + 1}." : Ready(t) ? "Can be researched now." : "Needs research first.";
            ui.Text(state, IsKnown(t) ? Known : Ready(t) || queued >= 0 ? Can : Locked, 14);
            ui.Text(m.Means, Ui.Bone, 14);
            if (!IsKnown(t)) ui.Text($"Costs {Price(c, m.Cost)}, and {m.Seconds / 60:0.#} minutes at the ship.", Ui.Bone, 14);
            var needs = ""; foreach (var p in _needs[t]) needs += (needs == "" ? "" : ", ") + Plain(_techs[p].Shown) + (IsKnown(p) ? " (known)" : ""); ui.Text(needs == "" ? "Needs nothing first." : "Needs: " + needs, needs == "" || Ready(t) ? Ui.Dim : Locked, 13);
            if (!_unlocks.TryGetValue(m.Number, out var opens)) _unlocks[m.Number] = opens = c.War?.Unlocks(m.Number) ?? ""; if (opens != "") ui.Text("Opens: " + opens, Ui.Bone, 13);
            var leads = ""; for (var k = 0; k < _techs.Length; k++) if (Array.IndexOf(_needs[k], t) >= 0) leads += (leads == "" ? "" : ", ") + Plain(_techs[k].Shown); if (leads != "") ui.Text("Leads to: " + leads, Ui.Dim, 13);
            ui.Space(6);
            if (!IsKnown(t))
            {
                ui.Call("research.add"); if (ui.Button(queued >= 0 ? "In the queue" : Ready(t) ? "Research" : "Research (and what it needs)", 300, queued >= 0 ? "Already waiting" : null)) Give(c, m.Number, 0, "research " + m.Name);
                ui.Call("research.first"); if (ui.Button("Research this first", 300, queued == 0 ? "It is first already" : null)) Give(c, m.Number, 1, "research first " + m.Name);
                if (queued >= 0) { ui.Call("research.remove"); if (ui.Button("Take it out of the queue", 300)) Give(c, m.Number, -1, "research remove"); }
                if (queued > 0 && head.Part > 0) ui.Text("Putting it first stops what is being researched now; its price is paid back, and it starts again later.", Ui.Dim, 12);
            }
        }
        ui.Space(10); ui.Text("Queue (the first is researched):", Ui.Bone, 14);
        for (var i = 0; i < _queueN; i++)
        {
            if (!_byMake.TryGetValue(_queue[i], out var t)) continue; var m = _techs[t]; ui.Call($"queue.research.{i}");
            var label = $"{i + 1}. {Plain(m.Shown)}{(i == 0 ? $"  {head.Part * 100:0}%" : "")}"; if (u is not null ? u.Button(label, 248, t == _chosen) : ui.Button(label, 248)) _chosen = t;
            ui.SameLine(); ui.Call($"queue.research.{i}.x"); if (ui.Button("x", 34)) Give(c, m.Number, -1, "research remove");
        }
        if (_queueN == 0) ui.Text("Nothing waits.", Ui.Dim, 13);
        ui.EndPanel();
    }

    private static string Price(PlayContext c, Cost cost)
    {
        var s = ""; foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Food]) if (cost[g] > 0) s += $"{(s == "" ? "" : ", ")}{cost[g]} {c.War!.NameOf(g).ToLowerInvariant()}"; return s == "" ? "nothing" : s;
    }
}

/// <summary>Where the research cards lie: the column is the prerequisite depth (nothing needed: 0), and in each column the cards are packed in rows, each near the middle of the
/// cards it needs, then each card that others need moved near the middle of those. Two cards never share a place, and a place is bigger than a card, so cards never overlap.</summary>
public static class ResearchLayout
{
    public const float CardW = 128, CardH = 152, StepX = 196, StepY = 172;

    /// <summary>The top left corner of a card at this place, at zoom 1.</summary>
    public static Vector2 Place((int Col, int Row) at) => new(at.Col * StepX, at.Row * StepY);

    /// <param name="needs">For each card, the cards it needs (their indices in the same list). Loops and wrong numbers are skipped.</param>
    public static (int Col, int Row)[] Lay(IReadOnlyList<int[]> needs)
    {
        var n = needs.Count; var depth = new int[n]; var state = new byte[n]; for (var i = 0; i < n; i++) Depth(i, needs, depth, state);
        var children = new List<int>[n]; for (var i = 0; i < n; i++) children[i] = []; for (var i = 0; i < n; i++) foreach (var p in needs[i]) if ((uint)p < (uint)n && p != i) children[p].Add(i);
        var cols = depth.Length == 0 ? 0 : depth.Max() + 1; var row = new float[n];
        var inCol = new List<int>[cols]; for (var c = 0; c < cols; c++) inCol[c] = []; for (var i = 0; i < n; i++) inCol[depth[i]].Add(i);
        // first, left to right: near the middle of what it needs (the first column keeps its order)
        for (var c = 0; c < cols; c++) Pack(inCol[c], row, i => c == 0 ? inCol[0].IndexOf(i) : Middle(needs[i], row, n, row[i]));
        // then, right to left: what others need moves near the middle of those
        for (var c = cols - 2; c >= 0; c--) Pack(inCol[c], row, i => children[i].Count == 0 ? row[i] : Middle([.. children[i]], row, n, row[i]));
        var at = new (int, int)[n]; for (var i = 0; i < n; i++) at[i] = (depth[i], (int)row[i]); return at;
    }

    private static int Depth(int i, IReadOnlyList<int[]> needs, int[] depth, byte[] state)
    {
        if (state[i] == 2) return depth[i]; if (state[i] == 1) return 0; state[i] = 1; var d = 0;
        foreach (var p in needs[i]) if ((uint)p < (uint)needs.Count && p != i) d = Math.Max(d, Depth(p, needs, depth, state) + 1);
        state[i] = 2; return depth[i] = d;
    }

    private static float Middle(int[] of, float[] row, int n, float otherwise) { float sum = 0; var k = 0; foreach (var p in of) if ((uint)p < (uint)n) { sum += row[p]; k++; } return k == 0 ? otherwise : sum / k; }

    /// <summary>Each card of a column at its wished row, in the order of those wishes, never on or above the one before it.</summary>
    private static void Pack(List<int> col, float[] row, Func<int, float> wish)
    {
        var wished = col.Select(i => (I: i, W: wish(i))).OrderBy(x => x.W).ThenBy(x => x.I).ToArray(); var last = -1f;
        foreach (var (i, w) in wished) { var r = MathF.Max(MathF.Round(MathF.Max(0, w)), last + 1); row[i] = r; last = r; }
    }
}
