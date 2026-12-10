using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Build 4 (the owner: "research tree redone to look and work like Factorio's"): the research tree. Tech cards with their icons (assets/ui/icons, drawn by tools/icons/make_icons.py),
/// lines to their prerequisites, green when known, amber when it can be researched now, red when something must be known first. Columns by prerequisite depth, rows packed.
/// Drag to move it, the wheel zooms where the mouse is. Click a card: its details beside the tree (cost, time, what it opens, what it needs), and the queue's buttons.
/// The queue runs along the top: the first is researched, with its progress bar. Everything is asked of <see cref="IWar"/>; every button gives an <see cref="OrderKind.Research"/> order.
/// Opened with I (the deed "research") and the Research buttons; owned and drawn by <see cref="WarPanels"/>.
/// Build 5 (item 22, the owner: "less empty space and a search bar"): cards closer, less padding, the whole tree zoomed to fit when it opens; a Find box at the top of the details
/// column matches a card by its name and by what it opens (buildings, recipes, makes, kits), ignoring case, like Factorio's: matching cards keep an amber edge, the rest dim.
/// Enter (or Next) centres the next match. While the box has the keys, game keys don't fire (Ui takes them). Esc clears the search first, then closes (WarPanels).
/// </summary>
public sealed class ResearchTree
{
    // v0.1.2 (app review; B13 gap 62): known, ready and locked follow the colour set the player chose (AppLook.cs); the usual set keeps the tree's own colours.
    private static Vector4 Known => Palette.Good; private static Vector4 Can => Palette.Name == "usual" ? CanUsual : Palette.Warn; private static Vector4 Locked => Palette.Name == "usual" ? LockedUsual : Palette.Bad * new Vector4(0.7f, 0.7f, 0.7f, 1);
    private static readonly Vector4 KnownFill = new(0.09f, 0.14f, 0.07f, 0.96f), CanUsual = new(0.95f, 0.62f, 0.12f, 1), CanFill = new(0.16f, 0.11f, 0.05f, 0.96f),
        LockedUsual = new(0.62f, 0.18f, 0.12f, 1), LockedFill = new(0.09f, 0.065f, 0.06f, 0.96f), Line = new(0.40f, 0.38f, 0.34f, 0.9f), Bar = new(0.95f, 0.52f, 0.07f, 1),
        Time = new(0.62f, 0.59f, 0.52f, 1);
    private const float Details = 300, QueueTall = 70, Margin = 12, FitLeast = 0.45f, FitMost = 1f;
    private static readonly Vector4 Dimmed = new(0.02f, 0.02f, 0.02f, 0.72f);

    /// <summary>The tree is open. Opening it zooms the whole tree to fit (once; the player's own zoom then stands).</summary>
    public bool Open { get => _open; set { if (value && !_open) _fitted = false; _open = value; } }
    private bool _open, _fitted;
    /// <summary>What is typed in the Find box ("" nothing: no card is dimmed).</summary>
    public string Find => _find;
    private string _find = "", _found = "\0"; private string?[] _hay = []; private bool[] _hit = []; private int _hits, _nextHit; private Vector2 _areaSize = new(800, 600);
    /// <summary>v0.1.1 (A4): what is in store, for the red numbers; the window's letters and sheet for the price rows.</summary>
    private readonly CostCard.Stock _stock = new(); private Ui? _ui; private Func<string, float, float>? _measure; private Func<string, bool>? _has;
    private MakeInfo[] _techs = []; private string[][] _names = []; private int[][] _needs = []; private (int Col, int Row)[] _at = []; private readonly Dictionary<int, int> _byMake = [];
    private readonly Dictionary<int, string> _unlocks = []; private readonly QueueNow[] _q = new QueueNow[64]; private readonly int[] _queue = new int[64]; private int _queueN;
    /// <summary>v0.3.2 (v032-workers, G20): beside _queue, how far each queued research is (0..1): one moved behind another keeps its progress.</summary>
    private readonly float[] _queuePart = new float[64];
    /// <summary>v0.3.3 (v033-ages): each card's age (1..4; 0 counts as 1), whether it is its age's step (the card the rest of its age needs), and each age's first column (its heading).</summary>
    private int[] _ages = []; private bool[] _step = []; private (int Age, int Col)[] _heads = [];
    private Vector2 _pan = new(Margin, Margin); private float _zoom = 0.75f, _dragged; private int _chosen = -1, _shipNumber = -1, _hoverCard = -1; /* v0.1.8 round 2 (item 5): the card under the mouse last frame, whose links are lit */

    /// <summary>The war's makes, asked again now and then by the panels: the cards are laid out once, their state (known, why not) is kept fresh.</summary>
    public void Set(IReadOnlyList<MakeInfo> makes, Func<string, float, float> measure)
    {
        var n = 0; foreach (var m in makes) if (m.Side == Side.Humans && m.Made == Made.Research) n++;
        if (n != _techs.Length) { _techs = new MakeInfo[n]; _byMake.Clear(); _unlocks.Clear(); _at = []; _hay = new string?[n]; _hit = new bool[n]; _found = "\0"; }
        var i = 0; foreach (var m in makes) if (m.Side == Side.Humans && m.Made == Made.Research) { _techs[i] = m; _byMake[m.Number] = i; i++; }
        if (_at.Length == n && n > 0) return; // the same tree: only its state changed
        _needs = new int[n][]; _names = new string[n][];
        for (var k = 0; k < n; k++)
        {
            var list = new List<int>(); foreach (var need in _techs[k].Needs) for (var j = 0; j < n; j++) if (_techs[j].Name == need) list.Add(j); _needs[k] = [.. list];
            _names[k] = Wrap(Plain(_techs[k].Shown), ResearchLayout.CardW - 12, 14, measure);
        }
        // v0.3.3 (v033-ages): laid out by age first, a heading over each; a step is an age's card that needs nothing of its own age
        _ages = new int[n]; _step = new bool[n]; for (var k = 0; k < n; k++) _ages[k] = Math.Max(1, _techs[k].Age);
        for (var k = 0; k < n; k++) { var own = false; foreach (var p in _needs[k]) own |= _ages[p] == _ages[k]; _step[k] = _ages[k] >= 2 && !own; }
        ResearchLayout.HeadTall = InterfaceData.Now.Ages.HeadingTall; _at = ResearchLayout.Lay(_needs, _ages); Heads();
    }

    /// <summary>v0.3.3 (v033-ages): each age's first column, for its heading.</summary>
    private void Heads()
    {
        var list = new List<(int Age, int Col)>(); for (var k = 0; k < _at.Length && k < _ages.Length; k++) { var i = list.FindIndex(h => h.Age == _ages[k]); if (i < 0) list.Add((_ages[k], _at[k].Col)); else if (_at[k].Col < list[i].Col) list[i] = (_ages[k], _at[k].Col); }
        _heads = [.. list];
    }

    /// <summary>"Research: deeper mines" is "Deeper mines" on its card.</summary>
    public static string Plain(string shown) { var s = shown.StartsWith("Research: ", StringComparison.Ordinal) ? shown[10..] : shown; return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s; }

    private static string[] Wrap(string text, float width, float size, Func<string, float, float> measure)
    {
        var lines = new List<string>(); var now = ""; foreach (var word in text.Split(' ')) { var longer = now == "" ? word : now + " " + word; if (now != "" && measure(longer, size) > width) { lines.Add(now); now = word; } else now = longer; }
        if (now != "") lines.Add(now); return [.. lines.Take(3)];
    }

    // ---- Find (item 22)

    /// <summary>Sets the search and works out which cards match; <paramref name="unlocks"/> says what a make opens (IWar.Unlocks), asked once per card. How many match.</summary>
    public int Search(string find, Func<int, string>? unlocks)
    {
        _find = find ?? ""; if (_found == _find && _hay.Length == _techs.Length) return _hits; _found = _find; _hits = 0; _nextHit = 0; var key = _find.Trim();
        if (_hay.Length != _techs.Length) { _hay = new string?[_techs.Length]; _hit = new bool[_techs.Length]; }
        for (var t = 0; t < _techs.Length; t++)
        {
            if (key == "") { _hit[t] = false; continue; }
            _hay[t] ??= Plain(_techs[t].Shown) + " | " + (unlocks?.Invoke(_techs[t].Number) ?? ""); _hit[t] = Matches(_hay[t]!, key); if (_hit[t]) _hits++;
        }
        return _hits;
    }

    /// <summary>Every word typed (split by spaces) is somewhere in the card's words, ignoring case: "inserter" finds Automation, "repair dep" the repair depot.</summary>
    public static bool Matches(string hay, string find)
    {
        var any = false; foreach (var word in find.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { any = true; if (hay.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false; } return any;
    }

    /// <summary>The names of the cards the search matches now (for the tests and the tutorial).</summary>
    public IEnumerable<string> Hits() { for (var t = 0; t < _techs.Length && t < _hit.Length; t++) if (_hit[t]) yield return _techs[t].Name; }

    /// <summary>Esc: clears the search. False: there was none (so Esc closes the tree).</summary>
    public bool ClearFind() { if (_find == "") return false; Search("", null); return true; }

    /// <summary>The next matching card is chosen and centred in the tree.</summary>
    private void NextHit()
    {
        if (_hits == 0 || _hit.Length != _techs.Length || _at.Length != _techs.Length) return;
        for (var k = 0; k < _techs.Length; k++) { var t = (_nextHit + k) % _techs.Length; if (!_hit[t]) continue; _nextHit = t + 1; _chosen = t; _pan = _areaSize / 2 - (ResearchLayout.Place(_at[t]) + new Vector2(ResearchLayout.CardW, ResearchLayout.CardH) / 2) * _zoom; return; }
    }

    /// <summary>The zoom and pan at which the whole tree fits an area of this size with the margin round it (clamped, so a big tree stays readable and a small one isn't blown up).</summary>
    public static (float Zoom, Vector2 Pan) Fit((int Col, int Row)[] at, Vector2 area)
    {
        if (at.Length == 0) return (FitMost, new Vector2(Margin)); int cols = 0, rows = 0; foreach (var (c, r) in at) { cols = Math.Max(cols, c); rows = Math.Max(rows, r); }
        var whole = ResearchLayout.Place((cols, rows)) + new Vector2(ResearchLayout.CardW, ResearchLayout.CardH); var room = Vector2.Max(area - new Vector2(2 * Margin), Vector2.One);
        var zoom = Math.Clamp(MathF.Min(room.X / whole.X, room.Y / whole.Y), FitLeast, FitMost); var left = MathF.Max(0, (room.X - whole.X * zoom) / 2); var top = MathF.Max(0, (room.Y - whole.Y * zoom) / 2);
        return (zoom, new Vector2(Margin + left, Margin + top));
    }

    private bool IsKnown(int t) => _techs[t].Done;
    private bool Ready(int t) { foreach (var p in _needs[t]) if (!IsKnown(p)) return false; return true; }
    private int Place(int t) { for (var i = 0; i < _queueN; i++) if (_queue[i] == _techs[t].Number) return i; return -1; }

    private static void Give(PlayContext c, int make, float how, string deed) { c.Battle.Give(new Order(OrderKind.Research, -1, how, What: make)); c.Deeds.Did(deed); }

    public void Draw(PlayContext c, IUi ui, IWar w)
    {
        if (!Open || _techs.Length == 0) return; var u = ui as Ui; float Measure(string s, float size) => u?.Measure(s, size) ?? s.Length * size * 0.5f;
        _stock.Refresh(w); if (!ReferenceEquals(_ui, u)) { _ui = u; _measure = u is null ? null : u.Measure; _has = u is null ? null : u.HasIcon; } // made once per window, not each frame
        _shipNumber = w.War.Ours; _queueN = 0; var head = new QueueNow(-1, 0, false, ""); var qn = w.CopyQueue(_shipNumber, _q);
        for (var i = 0; i < qn && _queueN < _queue.Length; i++) if (_byMake.ContainsKey(_q[i].Make)) { if (_queueN == 0) head = _q[i]; _queuePart[_queueN] = _q[i].Part; _queue[_queueN++] = _q[i].Make; }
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
        var area = at + new Vector2(0, UiStyle.TitleBar + QueueTall); var areaSize = size - new Vector2(0, UiStyle.TitleBar + QueueTall); _areaSize = areaSize;
        if (!_fitted && _at.Length > 0) { _at = ResearchLayout.LayToFit(_needs, _ages, areaSize - new Vector2(2 * Margin)); Heads(); (_zoom, _pan) = Fit(_at, areaSize); _fitted = true; } // item 22: the whole tree on screen when it opens. v0.1.8 (ui, item 13): a tall column folds into several, so the cards stay big enough to read
        if (u is not null && u.Over("research tree") && u.Wheel != 0 && Inside(u.Mouse, area, areaSize))
        {
            var was = _zoom; _zoom = Math.Clamp(_zoom * MathF.Pow(1.15f, u.Wheel), 0.3f, 1.6f); var world = (u.Mouse - area - _pan) / was; _pan = u.Mouse - area - world * _zoom;
        }
        var origin = area + _pan; float cw = ResearchLayout.CardW * _zoom, ch = ResearchLayout.CardH * _zoom;
        Vector2 Corner(int t) => origin + ResearchLayout.Place(_at[t]) * _zoom;

        // lines first, under the cards: from the right side of the prerequisite to the left side of the card. v0.1.8 (round 2, item 5): at right angles, in the gaps between the
        // cards (out into the gap after the prerequisite, along the gap above the card's row, down the gap before it), never behind a card nor crossing in an X; the links of the
        // card under the mouse (or chosen) lit, the rest dimmed while one is under the mouse. Lit ones last, so they lie on top.
        var gapX = (ResearchLayout.StepX - ResearchLayout.CardW) * _zoom; var gapY = (ResearchLayout.StepY - ResearchLayout.CardH) * _zoom; var focus = _hoverCard >= 0 ? _hoverCard : _chosen;
        for (var pass = 0; pass < 2; pass++) for (var t = 0; t < _techs.Length; t++) foreach (var p in _needs[t])
        {
            var lit = t == focus || p == focus; if (lit != (pass == 1)) continue; var ink = lit ? Bar : IsKnown(p) ? Known with { W = 0.8f } : Line; if (!lit && _hoverCard >= 0) ink.W *= 0.3f;
            var width = (lit ? 3f : 2f) * MathF.Max(0.6f, _zoom); Vector2 a = Corner(p) + new Vector2(cw, ch / 2), f = Corner(t) + new Vector2(0, ch / 2), b = a + new Vector2(gapX / 2, 0), e = f - new Vector2(gapX / 2, 0);
            ui.Line2(a, b, ink, width); ui.Line2(e, f, ink, width);
            if (MathF.Abs(e.X - b.X) < 1) { ui.Line2(b, e, ink, width); continue; } // the next column: one step down the gap between them
            var row = Corner(t).Y - gapY / 2; Vector2 c1 = new(b.X, row), d1 = new(e.X, row); ui.Line2(b, c1, ink, width); ui.Line2(c1, d1, ink, width); ui.Line2(d1, e, ink, width);
        }
        _hoverCard = -1;

        // v0.3.3 (v033-ages): a heading over each age's first column
        { var names = InterfaceData.Now.Ages.Names; foreach (var (age, col) in _heads) { var hp = origin + new Vector2(col * ResearchLayout.StepX, 0) * _zoom; if (hp.X > area.X + areaSize.X || hp.X + ResearchLayout.CardW * _zoom < area.X || hp.Y + ResearchLayout.HeadTall * _zoom < area.Y || hp.Y > area.Y + areaSize.Y) continue; ui.TextAt(hp + new Vector2(2, ResearchLayout.HeadTall * 0.5f - 9) * _zoom, (uint)(age - 1) < (uint)names.Length ? names[age - 1] : $"Age {age}", Ui.Bone, 18 * _zoom); } }

        var pressedOn = -1; var anyHeld = false;
        for (var t = 0; t < _techs.Length; t++)
        {
            var p = Corner(t); if (p.X > area.X + areaSize.X || p.Y > area.Y + areaSize.Y || p.X + cw < area.X || p.Y + ch < area.Y) continue;
            // only the part of the card inside the tree takes the mouse: a card under the queue strip must not steal the strip's clicks
            var lo = Vector2.Max(p, area); var hi = Vector2.Min(p + new Vector2(cw, ch), area + areaSize); var (hover, held, clicked) = (false, false, false);
            if (u is not null && hi.X > lo.X && hi.Y > lo.Y) { u.Call("research." + _techs[t].Name); /* the tutorial and the panels script find a card by this name */ (hover, held, clicked) = u.Area("card." + _techs[t].Name, lo, hi - lo); }
            if (hover) _hoverCard = t; anyHeld |= held; if (clicked && _dragged < 6 && u is not null && Inside(u.Mouse, area, areaSize)) pressedOn = t;
            var hit = _find.Trim() != "" && t < _hit.Length && _hit[t]; if (hit) ui.Box(p - Vector2.One * 5 * _zoom, new Vector2(cw, ch) + Vector2.One * 10 * _zoom, Can, 8 * _zoom); // a match: an amber edge
            DrawCard(ui, u, t, p, cw, ch, hover, head);
            if (_find.Trim() != "" && !hit && t != _chosen) ui.Box(p, new Vector2(cw, ch), Dimmed, 5 * _zoom); // not a match: dimmed
        }
        if (u is not null)
        {
            var (_, held, _) = u.Area("canvas", area, areaSize); anyHeld |= held;
            if (anyHeld) { _pan += u.Moved; _dragged += u.Moved.Length(); } else _dragged = 0;
        }
        if (pressedOn >= 0) { _chosen = pressedOn; c.Deeds.Did("research card"); }

        // the queue along the top, over the tree
        var qa = at + new Vector2(0, UiStyle.TitleBar); ui.Box(qa, new Vector2(size.X, QueueTall), UiStyle.Glass with { W = 0.97f });
        ui.TextAt(qa + new Vector2(12, 8), _queueN == 0 ? "Nothing being researched" : "Queue", _queueN == 0 ? Ui.Dim : Ui.Bone, 14);
        for (var i = 0; i < _queueN; i++)
        {
            if (!_byMake.TryGetValue(_queue[i], out var t)) continue; var box = qa + new Vector2(70 + i * 56, 8); if (box.X + 48 > qa.X + size.X) break;
            var (hover, _, clicked) = u?.Area("queue." + i, box, new Vector2(48, 48)) ?? default; if (clicked) _chosen = t;
            ui.Box(box, new Vector2(48, 48), t == _chosen ? Bar : hover ? Ui.Bone with { W = 0.5f } : Line, 4); ui.Box(box + Vector2.One * 2, new Vector2(44, 44), CanFill, 3);
            if (u is null || !u.Icon(box + Vector2.One * 4, new Vector2(40, 40), _techs[t].Icon)) ui.TextAt(box + new Vector2(24, 24), Initials(_techs[t].Shown), Ui.Bone, 14, middle: true);
            ui.TextAt(box + new Vector2(3, 1), (i + 1).ToString(), Ui.Bone, 11);
            if (i == 0 || _queuePart[i] > 0) { ui.Box(box + new Vector2(0, 51), new Vector2(48, 6), Line, 2); ui.Box(box + new Vector2(0, 51), new Vector2(48 * Math.Clamp(_queuePart[i], 0, 1), 6), Bar, 2); } // v0.3.2 (G20): a waiting research shows what it kept
        }
        if (head.Make >= 0 && head.Why != "") ui.TextAt(qa + new Vector2(70 + MathF.Min(_queueN, 12) * 56 + 8, 22), head.Why, Can, 13);
        ui.EndPanel();
    }

    private static bool Inside(Vector2 m, Vector2 at, Vector2 size) => m.X >= at.X && m.Y >= at.Y && m.X < at.X + size.X && m.Y < at.Y + size.Y;
    private static string Initials(string shown) { var s = Plain(shown); return s.Length >= 2 ? s[..2] : s; }

    private void DrawCard(IUi ui, Ui? u, int t, Vector2 p, float cw, float ch, bool hover, QueueNow head)
    {
        var known = IsKnown(t); var ready = Ready(t); var frame = known ? Known : ready ? Can : Locked; var fill = known ? KnownFill : ready ? CanFill : LockedFill; var z = _zoom;
        if (t == _chosen) ui.Box(p - Vector2.One * 3 * z, new Vector2(cw, ch) + Vector2.One * 6 * z, Ui.Glow, 7 * z);
        var step = t < _step.Length && _step[t]; if (step) { var b = InterfaceData.Now.Ages.StepBorder * 2 * z; ui.Box(p - Vector2.One * b, new Vector2(cw, ch) + Vector2.One * 2 * b, Ui.Bone, 6 * z); } // v0.3.3 (v033-ages): an age step's heavier frame
        ui.Box(p, new Vector2(cw, ch), hover ? frame with { W = 1 } : frame with { W = 0.85f }, 5 * z); ui.Box(p + Vector2.One * 3 * z, new Vector2(cw, ch) - Vector2.One * 6 * z, fill, 4 * z);
        var icon = (!known && z >= 0.7f && CostCard.RowWide(_techs[t].Cost, 13 * z, 0, 0, _measure, _has) > cw - 16 * z ? 60 : 76) * z; var ip = p + new Vector2((cw - icon) / 2, 8 * z); ui.Box(ip - Vector2.One * 2 * z, new Vector2(icon, icon) + Vector2.One * 4 * z, new Vector4(0, 0, 0, 0.35f), 4 * z);
        if (u is null || !u.Icon(ip, new Vector2(icon, icon), _techs[t].Icon, known || ready ? 0 : 0.8f, known || ready ? 1 : 0.7f)) ui.TextAt(ip + new Vector2(icon / 2, icon / 2), Initials(_techs[t].Shown), Ui.Bone, 26 * z, middle: true);
        if (step) ui.TextAt(p + new Vector2(cw - 14 * z, 15 * z), _ages[t].ToString(), Ui.Bone, 14 * z, middle: true); // v0.3.3 (v033-ages): its age's number
        var queued = Place(t); if (queued >= 0)
        {
            ui.Box(p + new Vector2(5, 5) * z, new Vector2(22, 20) * z, Bar, 4 * z); ui.TextAt(p + new Vector2(16, 15) * z, (queued + 1).ToString(), Ui.Black with { W = 1 }, 13 * z, middle: true);
            if (queued == 0 || _queuePart[queued] > 0) { var bar = new Vector2(icon, 6 * z); var bp = ip + new Vector2(0, icon - 6 * z); ui.Box(bp, bar, new Vector4(0, 0, 0, 0.7f), 2 * z); ui.Box(bp, bar with { X = bar.X * Math.Clamp(_queuePart[queued], 0, 1) }, Bar, 2 * z); } // v0.3.2 (G20)
        }
        if (z < 0.45f) return; // small: the icon alone says it
        var names = _names[t]; var y = ip.Y + icon + 4 * z; foreach (var line in names) { ui.TextAt(new Vector2(p.X + cw / 2, y + 8 * z), line, known ? Ui.Bone : ready ? Ui.Bone : Ui.Bone with { W = 0.6f }, 13 * z, middle: true); y += 15 * z; }
        if (z < 0.7f || known) return;
        // the price on the card (v0.1.1, A4): an icon and a number for every good in it, then the time; red where the stores hold less
        // v0.1.8 (round 2, item 4): never shrunk to fit (four goods and the clock came to 5 points). Too wide with the clock: without it (the details card has the time);
        // still too wide: the goods in two lines, the card's picture smaller to make room for them.
        var cost = _techs[t].Cost; var rs = 13 * z; var room = cw - 16 * z; var secs = _techs[t].Seconds;
        if (CostCard.RowWide(cost, rs, secs, 0, _measure, _has) > room) secs = 0;
        if (CostCard.RowWide(cost, rs, 0, 0, _measure, _has) <= room) { CostCard.Row(ui, new Vector2(p.X + 8 * z, p.Y + ch - 17 * z), cost, rs, _stock.Have, secs, 0, _measure, _has); return; }
        var (first, rest) = CostCard.Halves(cost); CostCard.Row(ui, new Vector2(p.X + 8 * z, p.Y + ch - 33 * z), first, rs, _stock.Have, 0, 0, _measure, _has); CostCard.Row(ui, new Vector2(p.X + 8 * z, p.Y + ch - 17 * z), rest, rs, _stock.Have, 0, 0, _measure, _has);
    }

    // ---- The chosen card's details and the queue's buttons

    private void Card(PlayContext c, IUi ui, Ui? u, Vector2 at, Vector2 size, QueueNow head)
    {
        if (!ui.Panel("research card", "Research", at, size, false)) { ui.EndPanel(); return; }
        // Find (item 22): a card by its name or by what it opens. Enter or Next: the next match, centred.
        var typing = u?.Typing == true; var find = _find; ui.Call("research.find"); ui.TextBox("research find", ref find, 170); Search(find, c.War is { } war ? war.Unlocks : null);
        if (typing && u is not null && u.KeysPressed.Contains("Enter")) NextHit();
        ui.SameLine(); ui.Call("research.next"); if (ui.Button("Next", 50, _hits == 0 ? "No card matches" : null)) NextHit();
        ui.SameLine(); ui.Text(_find.Trim() == "" ? "Find" : _hits == 1 ? "1 card" : $"{_hits} cards", _find.Trim() != "" && _hits == 0 ? Locked : Ui.Dim, 13);
        var findTall = UiStyle.Row + UiStyle.Gap;
        if (_chosen < 0 || _chosen >= _techs.Length)
        {
            ui.Text("Click a card for details", Ui.Dim, 14);
            ui.Text(Palette.Name == "usual" ? "Green: known. Amber: ready. Red: Needs Research." : "Blue: known. Yellow: ready. Orange: Needs Research.", Ui.Dim, 13); // v0.1.2 (app review): the words follow the colour set
            ui.Text("Drag: move. Wheel: zoom.", Ui.Dim, 13);
            ui.Text("Find: type a name. Enter: next. Esc: clear.", Ui.Dim, 13);
        }
        else
        {
            var t = _chosen; var m = _techs[t]; var top = at + new Vector2(UiStyle.Pad, UiStyle.TitleBar + UiStyle.Pad + findTall);
            ui.Box(top, new Vector2(104, 104), IsKnown(t) ? KnownFill : Ready(t) ? CanFill : LockedFill, 6); if (u is null || !u.Icon(top + Vector2.One * 4, new Vector2(96, 96), m.Icon)) ui.TextAt(top + new Vector2(52, 52), Initials(m.Shown), Ui.Bone, 30, middle: true);
            ui.Space(112); ui.Text(Plain(m.Shown), Ui.Bone, 18);
            var queued = Place(t); var state = IsKnown(t) ? "Known" : queued == 0 ? $"Being researched: {head.Part * 100:0}%{(head.Why != "" ? ". " + head.Why : "")}" : queued > 0 ? _queuePart[queued] > 0 ? $"In the queue, number {queued + 1}, {_queuePart[queued] * 100:0}% done" : $"In the queue, number {queued + 1}." : Ready(t) ? "Ready" : "Needs Research"; // v0.1.3 (playtest #21)
            ui.Text(state, IsKnown(t) ? Known : Ready(t) || queued >= 0 ? Can : Locked, 14);
            if (m.Means != "") ui.Text(m.Means, Ui.Bone, 14); // v0.1.4 (note 6): a research whose card would only repeat its "Opens:" line says nothing more
            if (!IsKnown(t)) { if (u is not null) u.Price(m.Cost, 16, _stock.Have, m.Seconds, 0); else ui.Price(m.Cost, 16, _stock.Have); }
            var needs = ""; foreach (var p in _needs[t]) needs += (needs == "" ? "" : ", ") + Plain(_techs[p].Shown) + (IsKnown(p) ? " (known)" : ""); ui.Text(needs == "" ? "Needs nothing" : "Needs: " + needs, needs == "" || Ready(t) ? Ui.Dim : Locked, 13);
            if (!_unlocks.TryGetValue(m.Number, out var opens)) _unlocks[m.Number] = opens = c.War?.Unlocks(m.Number) ?? ""; if (opens != "") ui.Text("Opens: " + opens, Ui.Bone, 13);
            var leads = ""; for (var k = 0; k < _techs.Length; k++) if (Array.IndexOf(_needs[k], t) >= 0) leads += (leads == "" ? "" : ", ") + Plain(_techs[k].Shown); if (leads != "") ui.Text("Leads to: " + leads, Ui.Dim, 13);
            ui.Space(6);
            if (!IsKnown(t))
            {
                ui.Call("research.add"); if (ui.Button(queued >= 0 ? "In the queue" : Ready(t) ? "Research" : "Research (and what it needs)", 300, queued >= 0 ? "Queued" : null)) Give(c, m.Number, 0, "research " + m.Name);
                ui.Call("research.next"); if (ui.Button("Research next", 300, queued == 0 ? "Next already" : null)) Give(c, m.Number, 1, "research next " + m.Name);
                if (queued >= 0) { ui.Call("research.remove"); if (ui.Button("Remove from queue", 300)) Give(c, m.Number, -1, "research remove"); }
                if (queued > 0 && head.Part > 0) ui.Text("The current research waits; its progress stays", Ui.Dim, 12); // v0.3.2 (v032-workers, G20)
            }
        }
        ui.Space(10); ui.Text("Queue:", Ui.Bone, 14);
        for (var i = 0; i < _queueN; i++)
        {
            if (!_byMake.TryGetValue(_queue[i], out var t)) continue; var m = _techs[t]; ui.Call($"queue.research.{i}");
            var label = $"{i + 1}. {Plain(m.Shown)}{(i == 0 || _queuePart[i] > 0 ? $"  {_queuePart[i] * 100:0}%" : "")}"; /* v0.3.2 (G20): each its own progress */ if (u is not null ? u.Button(label, 248, t == _chosen) : ui.Button(label, 248)) _chosen = t;
            ui.SameLine(); ui.Call($"queue.research.{i}.x"); if (ui.Button("x", 34)) Give(c, m.Number, -1, "research remove");
        }
        if (_queueN == 0) ui.Text("Nothing queued", Ui.Dim, 13);
        ui.EndPanel();
    }

}

/// <summary>Where the research cards lie: the column is the prerequisite depth (nothing needed: 0), and in each column the cards are packed in rows, each near the middle of the
/// cards it needs, then each card that others need moved near the middle of those. Two cards never share a place, and a place is bigger than a card, so cards never overlap.</summary>
public static class ResearchLayout
{
    public const float CardW = 128, CardH = 140, StepX = 150, StepY = 160; // Build 5 (item 22): closer (was 152 tall on steps of 196 x 172)
    /// <summary>v0.3.3 (v033-ages): the band above row 0 that holds the ages' headings (interface.json ages.headingTall; the tree sets it).</summary>
    public static float HeadTall = 30;

    /// <summary>v0.3.3 (v033-ages): by age first: each age's cards laid out alone (only needs of the same age set their depth, so an age's step is its first column), the ages left to
    /// right in order, one empty column between them. ages: each card's age (1..); null or all one age: the plain layout.</summary>
    public static (int Col, int Row)[] Lay(IReadOnlyList<int[]> needs, int[]? ages, int mostRows = int.MaxValue)
    {
        var n = needs.Count; if (ages is null || ages.Length != n || n == 0 || ages.Distinct().Count() < 2) return Lay(needs, mostRows); var at = new (int, int)[n]; var first = 0;
        foreach (var g in ages.Distinct().Order())
        {
            var idx = Enumerable.Range(0, n).Where(i => ages[i] == g).ToArray(); var map = new Dictionary<int, int>(); for (var k = 0; k < idx.Length; k++) map[idx[k]] = k;
            var local = idx.Select(i => needs[i].Where(map.ContainsKey).Select(p => map[p]).ToArray()).ToArray(); var la = Lay(local, mostRows); var cols = 0;
            for (var k = 0; k < idx.Length; k++) { at[idx[k]] = (first + la[k].Col, la[k].Row); cols = Math.Max(cols, la[k].Col + 1); }
            first += cols + 1;
        }
        return at;
    }

    /// <summary>v0.3.3 (v033-ages): the fitting layout, by age first.</summary>
    public static (int Col, int Row)[] LayToFit(IReadOnlyList<int[]> needs, int[]? ages, Vector2 room)
    {
        var best = Lay(needs, ages); var bestZoom = Zoom(best, room); for (var most = needs.Count; most >= 1; most--) { var at = Lay(needs, ages, most); var z = Zoom(at, room); if (z > bestZoom + 0.001f) { best = at; bestZoom = z; } }
        return best;
    }

    /// <summary>v0.1.8 (ui, item 13): the layout that shows the cards biggest in an area of this size: <see cref="Lay"/> with each depth's column folded at the best number of rows.</summary>
    public static (int Col, int Row)[] LayToFit(IReadOnlyList<int[]> needs, Vector2 room)
    {
        var best = Lay(needs); var bestZoom = Zoom(best, room); for (var most = needs.Count; most >= 1; most--) { var at = Lay(needs, most); var z = Zoom(at, room); if (z > bestZoom + 0.001f) { best = at; bestZoom = z; } }
        return best;
    }
    private static float Zoom((int Col, int Row)[] at, Vector2 room)
    {
        if (at.Length == 0) return 1; int cols = 0, rows = 0; foreach (var (c, r) in at) { cols = Math.Max(cols, c); rows = Math.Max(rows, r); }
        var whole = Place((cols, rows)) + new Vector2(CardW, CardH); return MathF.Min(1, MathF.Min(room.X / whole.X, room.Y / whole.Y));
    }

    /// <summary>The top left corner of a card at this place, at zoom 1.</summary>
    public static Vector2 Place((int Col, int Row) at) => new(at.Col * StepX, HeadTall + at.Row * StepY); // v0.3.3 (v033-ages): below the headings' band

    /// <param name="needs">For each card, the cards it needs (their indices in the same list). Loops and wrong numbers are skipped.</param>
    public static (int Col, int Row)[] Lay(IReadOnlyList<int[]> needs, int mostRows = int.MaxValue)
    {
        var n = needs.Count; var depth = new int[n]; var state = new byte[n]; for (var i = 0; i < n; i++) Depth(i, needs, depth, state);
        var children = new List<int>[n]; for (var i = 0; i < n; i++) children[i] = []; for (var i = 0; i < n; i++) foreach (var p in needs[i]) if ((uint)p < (uint)n && p != i) children[p].Add(i);
        var cols = depth.Length == 0 ? 0 : depth.Max() + 1; var row = new float[n];
        var inCol = new List<int>[cols]; for (var c = 0; c < cols; c++) inCol[c] = []; for (var i = 0; i < n; i++) inCol[depth[i]].Add(i);
        // first, left to right: near the middle of what it needs (the first column keeps its order)
        for (var c = 0; c < cols; c++) Pack(inCol[c], row, i => c == 0 ? inCol[0].IndexOf(i) : Middle(needs[i], row, n, row[i]));
        // then, right to left: what others need moves near the middle of those
        for (var c = cols - 2; c >= 0; c--) Pack(inCol[c], row, i => children[i].Count == 0 ? row[i] : Middle([.. children[i]], row, n, row[i]));
        var at = new (int, int)[n]; var tallest = 0f; for (var i = 0; i < n; i++) tallest = MathF.Max(tallest, row[i] + 1);
        if (tallest <= mostRows) { for (var i = 0; i < n; i++) at[i] = (depth[i], (int)row[i]); return at; }
        // v0.1.8 (ui, item 13): too tall: each depth's cards, in their order, fill columns of mostRows from the top; the next depth starts right of them
        var first = 0; for (var c = 0; c < cols; c++) { var order = inCol[c].OrderBy(i => row[i]).ThenBy(i => i).ToArray(); for (var k = 0; k < order.Length; k++) at[order[k]] = (first + k / mostRows, k % mostRows); first += Math.Max(1, (order.Length + mostRows - 1) / mostRows); }
        return at;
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
