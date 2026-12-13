using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Words, buttons, sliders and lines, asked for anew each frame (<see cref="IUi"/>). Between <see cref="Begin"/>, which looks at the hands and takes what belongs to
/// a panel, and <see cref="End"/>, which hands the pieces to the pass. Order on the window: ground lines and loose pieces, panels (the last touched on top), the tip.
/// </summary>
public sealed class Ui(UiPass pass) : IUi
{
    // Linear colours. Dark glass panels (UiStyle, from data/interface.json), bone-white words, one orange.
    public static readonly Vector4 Bone = new(0.78f, 0.735f, 0.64f, 1), Dim = new(0.36f, 0.34f, 0.30f, 1), Orange = new(0.80f, 0.17f, 0.012f, 1), Glow = new(0.90f, 0.28f, 0.05f, 1), Black = UiStyle.Glass;
    private static readonly float Pad = UiStyle.Pad, Gap = UiStyle.Gap, TitleBar = UiStyle.TitleBar; private static Vector4 Faint(float a) => Bone with { W = a };
    /// <summary>The panel being filled: its row height, its letter size (the code is written for 15, which is the body size), its padding above, and whether its words need a shadow (light glass).</summary>
    private float Row = UiStyle.Row, Ink = UiStyle.TextBody, _padY = UiStyle.Pad; private bool _shade; private readonly Dictionary<string, string> _titles = [];

    private sealed class Pane { public Vector2 At; public float W, H, Content = -1, Scroll; public bool Folded, Solid = true, Strip, /* v0.3 (mp-lobby): StickToEnd */ Stick, AtEnd = true; public int Z, Seen = -10; public readonly List<UiPiece> Pieces = []; }
    private readonly Dictionary<string, Pane> _panes = []; private readonly List<Pane> _order = []; private readonly List<UiPiece> _base = new(8192), _top = []; private readonly Dictionary<string, int> _names = []; private readonly Dictionary<string, (string, float, float, string[])> _wrapped = [];
    private Pane? _p, _hot; private string _pid = ""; private string? _active, _edit, _tip, _tipWait; private string _typed = "", _text = ""; private bool _fresh, _entered, _pressed, _released, _down, _world = true; private double _tipSince, _clock; private float _wheel; private int _z, _frame; private Vector2 _mouse, _moved, _grab;
    private float _left, _wide, _y, _rowTop, _right, _next; private bool _same; private Vector4 _clip; private static readonly Vector4 NoClip = new(-1e6f, -1e6f, 1e6f, 1e6f);

    /// <summary>Window pixels to a point.</summary>
    public float Scale { get; private set; } = 1;
    public Vector2 Size { get; private set; }
    /// <summary>The player is typing: no key means anything else.</summary>
    public bool Typing => _edit is not null;
    /// <summary>The mouse is over a panel, or holds something in one.</summary>
    public bool Busy => _hot is not null || _active is not null;
    /// <summary>Where a map point (and metres above it) is on the window, in points. False: behind the eye.</summary>
    public delegate bool Projection(Vector2 map, float lift, out Vector2 at);
    public Projection? Project { get; set; }
    /// <summary>Metres the picture is wide, to choose how finely lines follow the ground.</summary>
    public float ViewWidth { get; set; } = 100;
    /// <summary>v0.3.11 (frame): the camera has moved on since the last line was drawn (the hands moved it in the middle of the frame): no kept end of a line is used again.</summary>
    public void ViewMoved() => _lineFrame = -1;

    /// <summary>Scale 1 at the style's window size (1920x1080, interface.json): about 12% smaller than before (Build 3, item 20; this line alone can be undone).</summary>
    public static float ScaleFor(float width, float height) => Math.Clamp(MathF.Min(width / UiStyle.ScaleWidth, height / UiStyle.ScaleHeight), 0.8f, 4) * SizeShare;
    /// <summary>v0.1.2 (app; B13 gap 59): the player's interface size, 0.75..1.5 times the window's own scale (the Graphics page).</summary>
    public static float SizeShare { get => _sizeShare; set => _sizeShare = float.IsFinite(value) ? Math.Clamp(value, PlaySettings.UiLeast, PlaySettings.UiMost) : 1; }
    private static float _sizeShare = 1;

    /// <param name="typed">Letters typed since the last frame.</param>
    public void Begin(PlayInput input, Vector2 window, string typed)
    {
        pass.Begin(); Scale = ScaleFor(window.X, window.Y); Size = window / Scale; _frame++; _clock += input.Dt; _base.Clear(); _top.Clear(); _names.Clear(); _worded.Clear(); _clip = NoClip; _world = true; _tip = null; _hintWas = _hintNow; _hintNow = new(float.NaN); _typed = typed; _entered = _enterKey = false;
        _keysNow.Clear(); foreach (var k in input.Pressed) _keysNow.Add(k); // every key pressed this frame by name, before anything takes it: the keys page learns function keys (Build 4)
        _rightPressed = input.RightPressed; Shift = input.Shift; // v0.1.2 (ui-build W4): a right click on a tile (repeat, take one back) and Shift+click (five)
        _mouse = input.Mouse; _moved = input.MouseMoved; _pressed = input.LeftPressed; _released = input.LeftReleased; _down = input.LeftDown; _hot = null; foreach (var p in _panes.Values) if (p.Solid && p.Seen == _frame - 1 && Inside(_mouse, p.At, new Vector2(p.W, p.H)) && (_hot is null || p.Z > _hot.Z)) _hot = p;
        if (_edit is not null)
        {
            foreach (var k in input.Pressed) { if (k == "Backspace") { if (_fresh) _text = ""; else if (_text.Length > 0) _text = _text[..^1]; _fresh = false; } else if (k == "Enter" || k == "Tab") { _entered = true; _enterKey |= k == "Enter"; } else if (k == "Escape") _edit = null; }
            foreach (var ch in typed) if (!char.IsControl(ch)) { if (_fresh) _text = ""; _fresh = false; _text += ch; } input.Pressed.Clear(); input.Held.Clear();
        }
        // What happens in a panel happens nowhere else.
        // A drag that began on the ground goes on over a panel.
        if (input.LeftPressed) _leftMine = _hot is not null; if (input.RightPressed) _rightMine = _hot is not null; if (input.MiddleDown && !_middleWas) _middleMine = _hot is not null; _middleWas = input.MiddleDown;
        if (_hot is not null || _active is not null) { input.OverPanel = true; input.LeftPressed = input.RightPressed = false; } if (_leftMine) input.LeftDown = input.LeftReleased = false; if (_rightMine) input.RightDown = input.RightReleased = false; if (_middleMine) input.MiddleDown = false; if (_hot is { Strip: false }) { _wheel = input.Wheel; input.Wheel = 0; } else _wheel = 0; // v0.1.3 (playtest #4): the wheel over the top bar zooms the camera like anywhere else
    }

    public void End()
    {
        if (_released || !_down) _active = null; if (_pressed && _edit is not null && _editSeen != _frame) _edit = null;
        if (_tip is not null && _tip == _tipWait) { if (_clock - _tipSince > 0.35) Tip(_tip); } else { _tipWait = _tip; _tipSince = _clock; }
        pass.Add(CollectionsMarshal.AsSpan(_base)); _order.Clear(); foreach (var p in _panes.Values) if (p.Seen == _frame) _order.Add(p); _order.Sort((a, b) => a.Z - b.Z); foreach (var p in _order) pass.Add(CollectionsMarshal.AsSpan(p.Pieces)); pass.Add(CollectionsMarshal.AsSpan(_top));
    }
    private int _editSeen; private bool _enterKey, _leftMine, _rightMine, _middleMine, _middleWas;

    private static bool Inside(Vector2 m, Vector2 at, Vector2 size) => m.X >= at.X && m.Y >= at.Y && m.X < at.X + size.X && m.Y < at.Y + size.Y;

    // ---- Panels

    public bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true)
    {
        if (_p is not null) throw new InvalidOperationException($"Panel {id} was begun inside panel {_pid}."); var bar = title == "" ? 0 : TitleBar;
        // A strip: no title and lower than a row with its padding (the top bar). One row of its own height, its own letters, square corners, a hairline only along the bottom.
        var strip = title == "" && size.Y > 0 && size.Y < UiStyle.Row + 2 * Pad; Row = strip ? MathF.Min(UiStyle.StripRow, size.Y) : UiStyle.Row; Ink = strip ? UiStyle.TextStrip : UiStyle.TextBody; _padY = strip ? MathF.Max(0, (size.Y - Row) / 2) : Pad;
        if (!_panes.TryGetValue(id, out var p)) _panes[id] = p = new Pane { At = at, Z = ++_z }; if (!movable) p.At = at; _p = p; _pid = id; p.Pieces.Clear(); p.Seen = _frame; p.Solid = true; p.Strip = strip; p.W = size.X;
        var most = MathF.Min(size.Y > 0 ? size.Y : 1e6f, Size.Y - 8); p.H = strip ? MathF.Min(size.Y, Size.Y) : p.Folded && bar > 0 ? bar : p.Content < 0 ? most == 1e6f ? 100 : most : MathF.Min(most, bar + p.Content + 2 * Pad);
        if (movable) p.At = new Vector2(Math.Clamp(p.At.X, 0, MathF.Max(0, Size.X - p.W)), Math.Clamp(p.At.Y, 0, MathF.Max(0, Size.Y - MathF.Min(p.H, 60)))); if (_pressed && _hot == p) p.Z = ++_z;
        _clip = NoClip; var fill = strip ? UiStyle.GlassStrip : Black; _shade = fill.W < UiStyle.ShadowBelow; Rect(p.At, new Vector2(p.W, p.H), fill, strip ? 0 : UiStyle.Round);
        if (strip) Rect(p.At + new Vector2(0, p.H - UiStyle.Edge), new Vector2(p.W, UiStyle.Edge), Faint(UiStyle.EdgeAlpha), 0); else Edges(p.At, new Vector2(p.W, p.H));
        if (bar > 0)
        {
            var (hover, held, clicked) = Touch(id + "/title", p.At, new Vector2(p.W, bar)); if (held && _pressed) _grab = _mouse; if (held && movable) p.At += _moved; if (clicked && Vector2.Distance(_mouse, _grab) < 4) p.Folded = !p.Folded;
            if (hover) Rect(p.At, new Vector2(p.W, bar), Faint(UiStyle.HoverFrom), UiStyle.Round); Rect(p.At + new Vector2(0, bar - UiStyle.Edge), new Vector2(p.W, UiStyle.Edge), Faint(UiStyle.TitleHairline), 0); var m = p.At + new Vector2(13, bar / 2); var v = p.Folded ? new Vector2(-2.5f, 4) : new Vector2(4, 2.5f); var q = p.Folded ? new Vector2(-2.5f, -4) : new Vector2(-4, 2.5f); var tip = p.Folded ? new Vector2(3, 0) : new Vector2(0, -2.5f); if (!p.Folded) { v.Y = q.Y = -2.5f; tip.Y = 2.5f; }
            Stroke(m + q, m + tip, Orange, 2); Stroke(m + tip, m + v, Orange, 2); Letters(p.At + new Vector2(25, (bar - UiStyle.TextTitle * 1.2f) / 2), Stamped(title), Bone, UiStyle.TextTitle);
        }
        if (p.Folded && bar > 0) { EndPanel(); return false; }
        var view = p.H - bar; var over = strip ? 0 : MathF.Max(0, p.Content + 2 * Pad - view); if (p.Stick && p.AtEnd) p.Scroll = over; /* v0.3 (mp-lobby): at the end it stays there as lines come */ if (_hot == p && _wheel != 0) p.Scroll -= _wheel * 60; // v0.1.3 (playtest #4): a strip (the top bar) never scrolls
        if (over > 0)
        {
            var track = view - 8; var bit = MathF.Max(24, track * view / (p.Content + 2 * Pad)); var x = p.At.X + p.W - 9; var (hover, held, _) = Touch(id + "/scroll", new Vector2(x - 3, p.At.Y + bar), new Vector2(12, view)); if (held) p.Scroll = (_mouse.Y - p.At.Y - bar - 4 - bit / 2) / (track - bit) * over;
            p.Scroll = Math.Clamp(p.Scroll, 0, over); Rect(new Vector2(x, p.At.Y + bar + 4 + (track - bit) * p.Scroll / over), new Vector2(5, bit), held ? Orange : Faint(hover ? 0.5f : 0.25f), 2.5f);
        }
        else p.Scroll = 0;
        p.AtEnd = p.Scroll >= over - 2;
        _clip = new Vector4(p.At.X, p.At.Y + bar + 1, p.At.X + p.W, p.At.Y + p.H - 1) * Scale; _left = p.At.X + Pad; _wide = p.W - 2 * Pad - (over > 0 ? 8 : 0); _y = p.At.Y + bar + _padY - p.Scroll; _next = _y; _same = false; return true;
    }

    public void EndPanel()
    {
        if (_p is null) return; if (!_p.Folded) _p.Content = MathF.Max(0, _next - Gap - _y); _p = null; _pid = ""; _clip = NoClip; Row = UiStyle.Row; Ink = UiStyle.TextBody; _padY = Pad; _shade = false;
    }

    /// <summary>A hairline round a panel.</summary>
    private void Edges(Vector2 at, Vector2 size)
    {
        var e = UiStyle.Edge; var ink = Faint(UiStyle.EdgeAlpha); Rect(at, new Vector2(size.X, e), ink, 0); Rect(at + new Vector2(0, size.Y - e), new Vector2(size.X, e), ink, 0); Rect(at + new Vector2(0, e), new Vector2(e, size.Y - 2 * e), ink, 0); Rect(at + new Vector2(size.X - e, e), new Vector2(e, size.Y - 2 * e), ink, 0);
    }
    /// <summary>A title as a stamped tab: in capitals. Kept, so it isn't made anew each frame.</summary>
    private string Stamped(string title) { if (!_titles.TryGetValue(title, out var t)) { if (_titles.Count > 200) _titles.Clear(); _titles[title] = t = title.ToUpperInvariant(); } return t; }

    /// <summary>Where the next thing goes.</summary>
    private Vector2 Place(float w, float h)
    {
        if (_p is null) throw new InvalidOperationException("Words, buttons and sliders need a panel: call Panel first, or TextAt for loose words.");
        var at = _same ? new Vector2(_right + 7, _rowTop) : new Vector2(_left, _next); _same = false; _rowTop = at.Y; _right = at.X + w; _next = MathF.Max(_next, at.Y + h + Gap); return at;
    }
    private float Rest => _same ? MathF.Max(40, _left + _wide - _right - 7) : _wide;
    public void SameLine() => _same = true;
    /// <summary>v0.1.2 (app): the top of the row placed last in the open panel (the Records panel puts its graphs beside it).</summary>
    public float RowTop => _rowTop;
    public void Space(float points = 8) { _next += points; _same = false; }

    private string Name(string text) { var key = _pid + "/" + text; var n = _names[key] = _names.GetValueOrDefault(key) + 1; return n == 1 ? key : key + "#" + n; }

    /// <summary>Presses of anything in any panel since the game began (the interface click sound, Play/PlaySound.cs).</summary>
    public static long Clicks { get; private set; }

    private (bool Hover, bool Held, bool Clicked) Touch(string id, Vector2 at, Vector2 size)
    {
        var m = _mouse * Scale; var on = _hot == _p && _p is not null && Inside(_mouse, at, size) && m.X >= _clip.X && m.Y >= _clip.Y && m.X < _clip.Z && m.Y < _clip.W; if (on && _pressed && _active is null) _active = id; var held = _active == id;
        var clicked = held && _released && on; if (clicked) Clicks++; /* the sounds track: PlaySound clicks once per press */ if (_call != "") { _called[_call] = (new UiPlace(at, size), _frame); if (clicked) Deeds?.Did("press " + _call); _call = ""; } return (on && (_active is null || held), held, clicked);
    }

    // ---- Names, so that the tutorial can point at things and knows when they were pressed

    /// <summary>Who is told that something named was pressed.</summary>
    public Deeds? Deeds { get; set; }
    private string _call = ""; private readonly Dictionary<string, (UiPlace Where, int Frame)> _called = [];
    /// <summary>The next button, toggle, row of tabs, slider or line of words is called this ("build.mine"). Pressing it is the deed "press build.mine".</summary>
    public void Call(string name) => _call = name;
    /// <summary>Something that isn't a button is called this: a strip, a piece of the window.</summary>
    public void Call(string name, Vector2 at, Vector2 size) => _called[name] = (new UiPlace(at, size), _frame);
    /// <summary>Where a named thing stood in this or the last frame; a panel is "panel " and its id. False: it isn't on the window.</summary>
    public bool Where(string name, out UiPlace place)
    {
        if (name.StartsWith("panel ", StringComparison.Ordinal) && _panes.TryGetValue(name[6..], out var p) && p.Seen >= _frame - 1) { place = new UiPlace(p.At, new Vector2(p.W, p.H)); return true; } var there = _called.TryGetValue(name, out var c) && c.Frame >= _frame - 1; place = c.Where; return there;
    }
    /// <summary>Every panel on the window: left, top, right, bottom.</summary>
    public void Panels(List<Vector4> into) { foreach (var p in _panes.Values) if (p.Seen >= _frame - 1) into.Add(new Vector4(p.At, p.At.X + p.W, p.At.Y + p.H)); }
    /// <summary>v0.3.3 (v033-playtest, P1): how tall a panel drew in this or the last frame (it shrinks to what it holds); 0: not on the window.</summary>
    public float HeightOf(string id) => _panes.TryGetValue(id, out var p) && p.Seen >= _frame - 1 ? p.H : 0;

    // ---- Things in panels

    public void Text(string text, Vector4? colour = null, float size = 15)
    {
        size *= Ink / 15; var line = size * 1.35f; var room = Rest; var same = _same; var first = new Vector2(float.NaN); var lines = 0; foreach (var l in same ? [text] : Wrap(text, room, size)) { var at = Place(same ? Measure(l, size) : room, same ? Row : line); if (lines++ == 0) first = at; Letters(at + new Vector2(0, same ? (Row - size * 1.2f) / 2 : 0), l, colour ?? Bone, size); if (!same) _next -= Gap; } if (!same) _next += Gap;
        if (_call != "" && lines > 0) { _called[_call] = (new UiPlace(first, new Vector2(same ? Measure(text, size) : room, same ? Row : lines * line)), _frame); _call = ""; } // Build 5: words can be named too, so the tutorial can point at a line ("depot.minutes")
        if (!same && text.Length < 60) _right = _left + Measure(text, size);
    }

    /// <summary>Words in a place of their own width, so a line of them doesn't dance when a number changes.</summary>
    public void Cell(string text, float width, Vector4? colour = null) { var at = Place(width, Row); Letters(at + new Vector2(0, (Row - Ink * 1.2f) / 2), Fit(text, width, Ink), colour ?? Bone, Ink); }

    /// <summary>A key and what it does, in two columns.</summary>
    public void Pair(string left, string right, float column)
    {
        var line = Ink * 1.35f; var lines = Wrap(right, _wide - column, Ink); var at = Place(_wide, lines.Length * line); Letters(at, left, Glow, Ink); for (var i = 0; i < lines.Length; i++) Letters(at + new Vector2(column, i * line), lines[i], Bone, Ink);
    }

    private string[] Wrap(string text, float width, float size)
    {
        if (text.Length < 12 || Measure(text, size) <= width && !text.Contains('\n')) return [text]; var key = _pid + size + text; if (_wrapped.TryGetValue(key, out var w) && w.Item2 == width && w.Item3 == Scale) return w.Item4; if (_wrapped.Count > 500) _wrapped.Clear(); var lines = new List<string>();
        foreach (var part in text.Split('\n')) { var now = ""; foreach (var word in part.Split(' ')) { var longer = now == "" ? word : now + " " + word; if (now != "" && Measure(longer, size) > width) { lines.Add(now); now = word; } else now = longer; } lines.Add(now); } var a = lines.ToArray(); _wrapped[key] = (text, width, Scale, a); return a;
    }

    public bool Button(string text, float width = 0) => Button(text, width, false);
    /// <summary>A button that can't be pressed now: grey, and the reason shows when the mouse is on it. Its name is still known, so the tutorial can point at it.</summary>
    public bool Button(string text, float width, string? off)
    {
        if (off is null) return Button(text, width, false); var id = Name(text); var w = width > 0 ? width : Measure(text, Ink) + 24; var at = Place(w, Row); var (hover, _, _) = Touch(id, at, new Vector2(w, Row)); if (hover && off != "") _tip = off;
        Rect(at, new Vector2(w, Row), Faint(0.04f), UiStyle.Round); Letters(at + new Vector2(MathF.Max(4, (w - Measure(text, Ink)) / 2), (Row - Ink * 1.2f) / 2), Fit(text, w - 8, Ink), Dim, Ink); return false;
    }
    /// <summary>Lit: what is chosen now.</summary>
    public bool Button(string text, float width, bool lit)
    {
        var id = Name(text); var w = width > 0 ? width : Measure(text, Ink) + 24; var at = Place(w, Row); var (hover, held, clicked) = Touch(id, at, new Vector2(w, Row)); Rect(at, new Vector2(w, Row), held && hover ? Orange : Faint(hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round); if (lit) Rect(at + new Vector2(0, Row - UiStyle.Underline), new Vector2(w, UiStyle.Underline), Orange, 0);
        Letters(at + new Vector2(MathF.Max(4, (w - Measure(text, Ink)) / 2), (Row - Ink * 1.2f) / 2), text, held && hover ? Black with { W = 1 } : Bone, Ink); return clicked;
    }

    public bool Cheat(string text, ref bool on) => Toggle(text, ref on, on ? Glow : Bone);
    public bool Toggle(string text, ref bool on) => Toggle(text, ref on, Bone);
    private bool Toggle(string text, ref bool on, Vector4 ink)
    {
        var id = Name(text); var w = Measure(text, Ink) + 28; var at = Place(w, Row); var (hover, _, clicked) = Touch(id, at, new Vector2(w, Row)); if (clicked) on = !on; var b = at + new Vector2(1, (Row - 16) / 2); Rect(b, new Vector2(16, 16), Faint(hover ? 0.30f : 0.16f), 3); if (on) Rect(b + new Vector2(3, 3), new Vector2(10, 10), Orange, 2);
        Letters(at + new Vector2(25, (Row - Ink * 1.2f) / 2), text, ink, Ink); return clicked;
    }

    public bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null)
    {
        id = Name(id); var room = Rest; var at = Place(room, Row); const float number = 68; var label = MathF.Max(60, (room - number) * 0.52f); var track = MathF.Max(30, room - number - label - 14); var old = value; var mid = at.Y + Row / 2;
        Letters(at + new Vector2(0, (Row - 17) / 2), Fit(text, label - 6, 14), Bone, 14); if (tip is not null && Touch(id + "/label", at, new Vector2(label, Row)).Hover) _tip = tip;
        var tx = at.X + label; var (hover, held, _) = Touch(id, new Vector2(tx - 6, at.Y), new Vector2(track + 12, Row)); if (held) { value = least + (most - least) * Math.Clamp((_mouse.X - tx) / track, 0, 1); value = Round(value, format); }
        var part = most > least ? Math.Clamp((value - least) / (most - least), 0, 1) : 0; Rect(new Vector2(tx, mid - 1.5f), new Vector2(track, 3), Faint(0.2f), 1.5f); Rect(new Vector2(tx, mid - 1.5f), new Vector2(track * part, 3), Orange, 1.5f); Rect(new Vector2(tx + track * part - 5, mid - 7), new Vector2(10, 14), hover || held ? Bone : Faint(0.8f), 3);
        var n = new Vector2(at.X + room - number, at.Y + 2); if (Edit(id + "/n", n, new Vector2(number, Row - 4), value.ToString(format, CultureInfo.InvariantCulture), out var typed, whole: true) && float.TryParse(typed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && float.IsFinite(v)) value = Math.Clamp(v, least, most);
        return value != old;
    }

    /// <summary>The usual value stands in the middle whatever the ends are, and the slider moves finely near it: to the right with the square of the way.</summary>
    public bool SliderOwn(string id, string text, ref float value, float own, float least, float most, string format = "0.##", string? tip = null)
    {
        id = Name(id); var room = Rest; var at = Place(room, Row); const float number = 62, back = 24; var label = MathF.Max(60, (room - number - back) * 0.6f); var track = MathF.Max(30, room - number - label - back - 14); var old = value; var mid = at.Y + Row / 2;
        var usual = own <= least ? 0 : own >= most ? 1 : 0.5f; var tx = at.X + label; var (hover, held, _) = Touch(id, new Vector2(tx - 6, at.Y), new Vector2(track + 12, Row));
        if (held)
        {
            var t = Math.Clamp((_mouse.X - tx) / track, 0, 1); if (MathF.Abs(t - usual) < 0.02f) value = own; else if (t < usual) value = Round(least + (own - least) * t / usual, format); else { var u = (t - usual) / (1 - usual); value = Round(own + (most - own) * u * u, format); } value = Math.Clamp(value, least, most);
        }
        var changed = value != own; var v = Math.Clamp(value, least, most); var part = v < own ? usual * (v - least) / MathF.Max(1e-9f, own - least) : usual + (1 - usual) * MathF.Sqrt((v - own) / MathF.Max(1e-9f, most - own));
        Letters(at + new Vector2(0, (Row - 17) / 2), Fit(text, label - 6, 14), changed ? Glow : Bone, 14); if (tip is not null && Touch(id + "/label", at, new Vector2(label, Row)).Hover) _tip = tip;
        Rect(new Vector2(tx, mid - 1.5f), new Vector2(track, 3), Faint(0.2f), 1.5f); if (changed) Rect(new Vector2(tx + track * MathF.Min(part, usual), mid - 1.5f), new Vector2(track * MathF.Abs(part - usual), 3), Orange, 1.5f);
        Rect(new Vector2(tx + track * usual - 1, mid - 10), new Vector2(2, 20), Faint(0.55f), 0); Rect(new Vector2(tx + track * part - 5, mid - 7), new Vector2(10, 14), changed ? hover || held ? Glow : Orange : hover || held ? Bone : Faint(0.8f), 3);
        var n = new Vector2(at.X + room - number - back, at.Y + 2); if (Edit(id + "/n", n, new Vector2(number, Row - 4), value.ToString(format, CultureInfo.InvariantCulture), out var typed, whole: true) && float.TryParse(typed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var w) && float.IsFinite(w)) value = Math.Clamp(w, least, most);
        if (changed)
        {
            var b = new Vector2(at.X + room - back + 3, at.Y + 2); var (over, _, clicked) = Touch(id + "/back", b, new Vector2(back - 3, Row - 4)); if (clicked) value = own; if (over) _tip = $"Back to the game's own {own.ToString(format, CultureInfo.InvariantCulture)}"; var ink = over ? Bone : Orange; var m = b + new Vector2(10, (Row - 4) / 2);
            Stroke(m + new Vector2(6, 0), m + new Vector2(-5, 0), ink, 2); Stroke(m + new Vector2(-5, 0), m + new Vector2(0, -5), ink, 2); Stroke(m + new Vector2(-5, 0), m + new Vector2(0, 5), ink, 2);
        }
        return value != old;
    }

    /// <summary>As fine as the number is shown, so what is dragged is what is read.</summary>
    private static float Round(float v, string format) { var dot = format.IndexOf('.'); if (format.Contains('%')) return v; var n = dot < 0 ? 0 : format[(dot + 1)..].TakeWhile(c => c is '0' or '#').Count(); return format.Any(c => c is '0' or '#') ? MathF.Round(v, Math.Min(n, 6)) : v; }

    public bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names)
    {
        var was = chosen; id = Name(id); for (var i = 0; i < names.Length; i++)
        {
            var w = Measure(names[i], Ink) + 18; if (i > 0 && _right + 7 + w <= _left + _wide) _same = true; var at = Place(w, Row); var (hover, _, clicked) = Touch(id + i, at, new Vector2(w, Row)); if (clicked) chosen = i;
            Letters(at + new Vector2(9, (Row - Ink * 1.2f) / 2 - 1), names[i], chosen == i ? Bone : hover ? Faint(0.8f) : Dim, Ink); Rect(at + new Vector2(0, Row - 3), new Vector2(w, 2), chosen == i ? Orange : Faint(0.10f), 0);
        }
        return chosen != was;
    }

    public bool TextBox(string id, ref string text, float width = 0)
    {
        id = Name(id); var w = width > 0 ? width : Rest; var at = Place(w, Row); if (!Edit(id, at, new Vector2(w, Row), text, out var now, whole: false) || now == text) return false; text = now; return true;
    }

    /// <summary>v0.3 (mp-lobby; IUi): a chat box. True when Enter is pressed with words in it: <paramref name="text"/> then holds the line, the caller sends it and clears it, and the
    /// box stays open for the next. At most <paramref name="most"/> letters, only letters chat keeps (Net.Wire.ChatChar: an emoji or a control letter never gets in).</summary>
    public bool ChatBox(string id, ref string text, float width, int most)
    {
        id = Name(id); var w = width > 0 ? width : Rest; var at = Place(w, Row); var size = new Vector2(w, Row); var (hover, _, clicked) = Touch(id, at, size); var mine = _edit == id; var sent = false;
        if (mine)
        {
            _editSeen = _frame; if (text != _given) _text = text; /* the caller cleared or changed it */ _text = Kept(_text, most); text = _text;
            if (_enterKey && text.Trim().Length > 0) { sent = true; _text = ""; } /* Tab does nothing here */ if (_pressed && !hover) { _edit = null; mine = false; }
        }
        else if (clicked) { _edit = id; _text = Kept(text, most); _fresh = false; mine = true; _editSeen = _frame; }
        _given = _text;
        Rect(at, size, mine ? Faint(0.16f) : Faint(hover ? 0.12f : 0.06f), 3); var s = mine && !sent ? _text : text; var tw = Measure(s, 14);
        var clip = _clip; _clip = new Vector4(MathF.Max(clip.X, at.X * Scale), MathF.Max(clip.Y, at.Y * Scale), MathF.Min(clip.Z, (at.X + size.X) * Scale), MathF.Min(clip.W, (at.Y + size.Y) * Scale)); var from = at.X + 7 - MathF.Max(0, tw + 14 - size.X); Letters(new Vector2(from, at.Y + (size.Y - 17) / 2), s, Bone, 14); _clip = clip;
        if (mine && _clock % 1 < 0.6) Rect(new Vector2(from + tw + 1, at.Y + 5), new Vector2(1.5f, size.Y - 10), Orange, 0); return sent;
        static string Kept(string t, int most) { var b = new System.Text.StringBuilder(Math.Min(t.Length, most)); foreach (var ch in t) { if (b.Length == most) break; if (Net.Wire.ChatChar(ch)) b.Append(ch); } return b.ToString(); }
    }
    private string _given = "";

    /// <summary>v0.3 (mp-lobby; IUi): a button known by its own id, not by its words or its place among buttons of the same words, so a press held across frames stays on it when rows
    /// reorder (the lobby's players). Off: why it can't be pressed now, as <see cref="Button(string, float, string?)"/>.</summary>
    public bool IdButton(string id, string text, float width = 0, string? off = null)
    {
        var key = _pid + "/#" + id; var w = width > 0 ? width : Measure(text, Ink) + 24; var at = Place(w, Row); var (hover, held, clicked) = Touch(key, at, new Vector2(w, Row));
        if (off is not null) { if (hover && off != "") _tip = off; Rect(at, new Vector2(w, Row), Faint(0.04f), UiStyle.Round); Letters(at + new Vector2(MathF.Max(4, (w - Measure(text, Ink)) / 2), (Row - Ink * 1.2f) / 2), Fit(text, w - 8, Ink), Dim, Ink); return false; }
        Rect(at, new Vector2(w, Row), held && hover ? Orange : Faint(hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round);
        Letters(at + new Vector2(MathF.Max(4, (w - Measure(text, Ink)) / 2), (Row - Ink * 1.2f) / 2), Fit(text, w - 8, Ink), held && hover ? Black with { W = 1 } : Bone, Ink); return clicked;
    }

    /// <summary>v0.3 (mp-lobby; IUi): the panel now open keeps its scroll at the bottom while it was there, so new lines show, and a player who scrolled up to read stays put. Call right
    /// after Panel, every frame (it holds from the next frame on).</summary>
    public void StickToEnd() { if (_p is not null) _p.Stick = true; }

    /// <summary>A box one can type in. Whole: the answer comes when done (Enter, or a click elsewhere), otherwise with every letter.</summary>
    private bool Edit(string id, Vector2 at, Vector2 size, string shown, out string now, bool whole)
    {
        var (hover, _, clicked) = Touch(id, at, size); var mine = _edit == id; now = shown; var done = false;
        if (mine) { _editSeen = _frame; now = _text; done = !whole; if (_entered || _pressed && !hover) { _edit = null; done = true; mine = false; } } else if (clicked) { _edit = id; _text = shown; _fresh = whole; mine = true; _editSeen = _frame; }
        Rect(at, size, mine ? Faint(0.16f) : Faint(hover ? 0.12f : 0.06f), 3); var s = mine ? _text : shown; var w = Measure(s, 14); if (mine && _fresh && s != "") Rect(at + new Vector2(6, 4), new Vector2(w + 2, size.Y - 8), Orange with { W = 0.45f }, 1);
        var clip = _clip; _clip = new Vector4(MathF.Max(clip.X, at.X * Scale), MathF.Max(clip.Y, at.Y * Scale), MathF.Min(clip.Z, (at.X + size.X) * Scale), MathF.Min(clip.W, (at.Y + size.Y) * Scale)); var from = at.X + 7 - MathF.Max(0, w + 14 - size.X); Letters(new Vector2(from, at.Y + (size.Y - 17) / 2), s, Bone, 14); _clip = clip;
        if (mine && !_fresh && _clock % 1 < 0.6) Rect(new Vector2(from + w + 1, at.Y + 5), new Vector2(1.5f, size.Y - 10), Orange, 0); return done;
    }

    private void Tip(string text)
    {
        _clip = NoClip; _topNow = true; var lines = Wrap(text, 340, 14); var w = lines.Max(l => Measure(l, 14)) + 18; var h = lines.Length * 19f + 12; var at = _mouse + new Vector2(14, 20); at = new Vector2(Math.Clamp(at.X, 4, MathF.Max(4, Size.X - w - 4)), at.Y + h > Size.Y ? _mouse.Y - h - 8 : at.Y);
        Rect(at, new Vector2(w, h), Black with { W = UiStyle.Tip }, UiStyle.Round); Edges(at, new Vector2(w, h)); Rect(at, new Vector2(2, h), Orange, 0); for (var i = 0; i < lines.Length; i++) Letters(at + new Vector2(10, 6 + i * 19), lines[i], Bone, 14); _topNow = false;
    }
    private bool _topNow;
    /// <summary>A tip for something that isn't a button, with the usual delay, while the mouse rests on that box and nothing lies over it.</summary>
    /// <remarks>The same box as in the last frame with new words (the strip's numbers change every half second, every few hundredths at 64x) keeps its wait, so the tip still shows, with the new words.</remarks>
    public void Hint(Vector2 at, Vector2 size, string text)
    {
        if (text == "" || _active is not null || !(_hot is null || _hot == _p) || !Inside(_mouse, at, size)) return;
        var box = new Vector4(at, size.X, size.Y); if (box == _hintWas && _tipWait is not null) _tipWait = text; _hintNow = box; _tip = text;
    }
    private Vector4 _hintWas = new(float.NaN), _hintNow = new(float.NaN);
    /// <summary>What is drawn in here lies over every panel: for the tutorial's shade and arrow. Nothing in it can be clicked.</summary>
    public void Above(Action draw) { var (was, clip) = (_topNow, _clip); _topNow = true; _clip = NoClip; try { draw(); } finally { _topNow = was; _clip = clip; } }

    // ---- Loose on the window

    /// <summary>How far above the given point a line drawn with middle set starts (its glyphs run <paramref name="size"/> down from there).</summary>
    public static float MiddleLift(float size) => size * 0.6f;

    public void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false)
    {
        if (middle) at -= new Vector2(Measure(text, size) / 2, MiddleLift(size)); var o = MathF.Max(1, MathF.Round(Scale)) / Scale; var dark = new Vector4(0, 0, 0, 0.75f * colour.W); Glyphs(at + new Vector2(o, o), text, dark, size); Glyphs(at + new Vector2(-o, 0), text, dark with { W = dark.W * 0.5f }, size); Seen?[text] = at + new Vector2(4, size * 0.6f); Glyphs(at, text, colour, size);
    }
    public void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0) => Rect(at, size, colour, round);
    public void SetLand(Ground.LandMap? map, byte[]? seen) { pass.Map.Set(map); if (seen is not null) pass.Map.SetSeen(seen); }
    public void Land(Vector2 at, Vector2 size, Vector4 part, float unseen = 1) => Into.Add(new UiPiece { At = new Vector4(at * Scale, (at.X + size.X) * Scale, (at.Y + size.Y) * Scale), Uv = part, Colour = Vector4.One, Clip = _clip, Kind = new Vector4(3, unseen, 0, 0) });
    /// <summary>The pass's one picture (the logo), whole.</summary>
    public void Logo(Vector2 at, Vector2 size) => Into.Add(new UiPiece { At = new Vector4(at * Scale, (at.X + size.X) * Scale, (at.Y + size.Y) * Scale), Uv = new Vector4(0, 0, 1, 1), Colour = Vector4.One, Clip = NoClip, Kind = new Vector4(4, 0, 0, 0) });
    public void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2) => Stroke(a, b, colour, width);

    // ---- Build 4, the research tree (Play/ResearchTree.cs): pictures from the icons' sheet, and its own mouse inside a panel
    /// <summary>A research icon from assets/ui/icons (its name as in war.json's "icon"; v0.1.1: any name on the sheet), clipped like everything else in the panel. grey 0..1 takes its colour away, fade its alpha. False: no such icon (draw something else).</summary>
    public bool Icon(Vector2 at, Vector2 size, string name, float grey = 0, float fade = 1)
    {
        if (!pass.IconPlaces.TryGetValue(name, out var uv) || pass.Icons is null) return false;
        Into.Add(new UiPiece { At = new Vector4(at * Scale, (at.X + size.X) * Scale, (at.Y + size.Y) * Scale), Uv = uv, Colour = new Vector4(1, 1, 1, fade), Clip = _clip, Kind = new Vector4(5, grey, 0, 0) }); return true;
    }
    // ---- v0.1.1 (A4): icons, prices, tiles and cost cards from the one icon sheet (assets/ui/icons). Play/CostCard.cs lays them out; words stand in where the sheet or a name is missing.

    /// <summary>The sheet is there and holds this name.</summary>
    public bool HasIcon(string name) => pass.Icons is not null && pass.IconPlaces.ContainsKey(name);
    private Func<string, float, float>? _measureFn; private Func<string, bool>? _hasFn; private readonly Dictionary<string, string> _iconWords = [];
    private Func<string, float, float> MeasureFn => _measureFn ??= Measure; private Func<string, bool> HasFn => _hasFn ??= HasIcon;
    /// <summary>v0.1.1 (cards): how wide words are, and whether the sheet holds a name, made once (for labels and price rows drawn outside a panel).</summary>
    public Func<string, float, float> Measurer => MeasureFn; public Func<string, bool> Holds => HasFn;
    /// <summary>v0.1.1 (cards): the room left on this line of the open panel, in points (the whole width on a new line).</summary>
    public float Room => _p is null ? 0 : Rest;
    /// <summary>The last tile drawn is under the mouse (for its card), and where it stood.</summary>
    public bool LastHover { get; private set; }
    public UiPlace LastTile { get; private set; }

    public bool Icon(string name, Vector2 at, float size, Vector4? tint = null)
    {
        if (HasIcon(name)) { Into.Add(new UiPiece { At = new Vector4(at * Scale, (at.X + size) * Scale, (at.Y + size) * Scale), Uv = pass.IconPlaces[name], Colour = tint ?? Vector4.One, Clip = _clip, Kind = new Vector4(5, 0, 0, 0) }); return true; }
        if (!_iconWords.TryGetValue(name, out var word)) { if (_iconWords.Count > 500) _iconWords.Clear(); _iconWords[name] = word = Fallback.Word(name); }
        var s = MathF.Max(9, size * 0.6f); TextAt(at + new Vector2(0, (size - s * 1.2f) / 2), word, tint ?? Bone, s); return false;
    }

    public void Price(Cost cost, float size = 14, Func<Good, int>? have = null) => Price(cost, size, have, 0, 0);
    /// <summary>A price row in the open panel, with the time it takes and the workers it takes (0: left out).</summary>
    public void Price(Cost cost, float size, Func<Good, int>? have, float seconds, int crew)
    {
        var w = CostCard.RowWide(cost, size, seconds, crew, MeasureFn, HasFn); var at = Place(MathF.Max(w, 1), size + 4); CostCard.Row(this, at + new Vector2(0, 2), cost, size, have, seconds, crew, MeasureFn, HasFn);
    }

    public bool Tile(string picture, string label, float width, string? off = null) => Tile(picture, label, width, off, null, null);
    /// <summary>A tile with its price under the name. Off: why it can't be had now (grey, the reason short and red on the tile; the card says it whole). True when clicked and it can be had.</summary>
    public bool Tile(string picture, string label, float width, string? off, Cost? cost, Func<Good, int>? have)
    {
        if (width <= 0) width = UiStyle.Tile; var tall = CostCard.TileTall(width, cost is { } priced ? CostCard.PriceLines(priced, width, MeasureFn, HasFn) : 0, CostCard.TileReason(off, width, MeasureFn).Length); var at = Place(width, tall); var (hover, held, clicked) = Touch(Name("tile " + label), at, new Vector2(width, tall)); // v0.1.3 (playtest #28): a long price takes more lines
        LastHover = hover; LastTile = new UiPlace(at, new Vector2(width, tall));
        CostCard.TileFace(this, at, width, picture, label, off, hover, held, cost, have, MeasureFn, HasFn); return clicked && off is null;
    }

    public void Card(string picture, string title, string means, Cost cost, float seconds, Func<Good, int>? have = null) => Card(picture, title, means, cost, seconds, have, 0, null);
    /// <summary>A cost card, over everything and never clipped: beside the open panel at the last thing in it (a tile), or by the mouse outside a panel (what is in hand while placing).
    /// crew: workers it takes from the idle ones (0: none). reason: why it can't be had now, in red (null or "": nothing).</summary>
    public void Card(string picture, string title, string means, Cost cost, float seconds, Func<Good, int>? have, int crew, string? reason) => Card(picture, title, means, cost, seconds, have, crew, reason, null);
    /// <summary>v0.1.1 (cards): the same beside the open panel at this height (a tile drawn earlier: what is in hand while placing). null: the last line's.</summary>
    public void Card(string picture, string title, string means, Cost cost, float seconds, Func<Good, int>? have, int crew, string? reason, float? top) => Card(picture, title, means, cost, seconds, have, crew, reason, top, false);
    /// <summary>v0.1.1b (tutorial-run note 11): above: the card stands on top of the open panel, against its right edge (the build menu at the bottom right), so it never covers
    /// the middle of the screen; where there is no room above, beside the panel as usual.</summary>
    /// <remarks>v0.1.4 (note 6): pricePer, timePer: small beside the price and the time, what they are for ("/10 m", "/m"); "": nothing.</remarks>
    public void Card(string picture, string title, string means, Cost cost, float seconds, Func<Good, int>? have, int crew, string? reason, float? top, bool above, string pricePer = "", string timePer = "")
    {
        var size = CostCard.CardSize(picture, title, means, cost, seconds, crew, reason, MeasureFn, HasFn); Vector2 at;
        if (_p is { } q && above) at = q.At.Y - size.Y - 8 >= UiStyle.TopBar + 4 ? new Vector2(q.At.X + q.W - size.X, q.At.Y - size.Y - 8) : new Vector2(q.At.X - size.X - 8, q.At.Y + q.H - size.Y); // no room above: beside it, low
        else if (_p is { } p) { var x = p.At.X + p.W + 8; if (x + size.X > Size.X) x = p.At.X - size.X - 8; at = new Vector2(x, top ?? _rowTop); }
        else at = _mouse + new Vector2(22, 22);
        at = new Vector2(Math.Clamp(at.X, 0, MathF.Max(0, Size.X - size.X)), Math.Clamp(at.Y, 0, MathF.Max(0, Size.Y - size.Y)));
        var (was, clip) = (_topNow, _clip); _topNow = true; _clip = NoClip; try { CostCard.CardFace(this, at, picture, title, means, cost, seconds, have, crew, reason, MeasureFn, HasFn, 0, pricePer, timePer); } finally { _topNow = was; _clip = clip; }
    }

    /// <summary>Where a card of this size stands by the pointer in a window of this size: off by <paramref name="off"/>, to the right and below; flipped left or above where it would leave the
    /// window; only then pushed in. It never covers the pointer while there is room on either side.</summary>
    public static Vector2 CardSpot(Vector2 pointer, Vector2 size, Vector2 window, Vector2 off)
    {
        var x = pointer.X + off.X; if (x + size.X > window.X) x = pointer.X - off.X - size.X; var y = pointer.Y + off.Y; if (y + size.Y > window.Y) y = pointer.Y - off.Y - size.Y;
        return new Vector2(Math.Clamp(x, 0, MathF.Max(0, window.X - size.X)), Math.Clamp(y, 0, MathF.Max(0, window.Y - size.Y)));
    }

    /// <summary>v0.1.2 (ui-build W4): the right button went down over the last tile drawn this frame (in the panel the mouse is over).</summary>
    public bool RightOnLastTile => _rightPressed && LastTileSpot.Size.X > 0 && _hot == _p && Inside(_mouse, LastTileSpot.At, LastTileSpot.Size);
    /// <summary>v0.1.2 (ui-build W4): room of this size in the open panel, as a button would take it (a saved layout's small plan); its place on the window.</summary>
    public UiPlace Reserve(float width, float height) => new(Place(width, height), new Vector2(width, height));
    /// <summary>v0.1.2 (ui-build W4): Shift is held this frame.</summary>
    public bool Shift { get; private set; }
    private bool _rightPressed;
    private (Vector2 At, Vector2 Size) LastTileSpot => (LastTile.At, LastTile.Size);

    /// <summary>v0.1.1 (cards, A4.2, the owner: "icon beside the word; the word stays"): a button with its icon from the sheet left of its words. off: why it can't be pressed now
    /// (grey, the reason under the mouse; null: it can); lit: chosen now. No icon on the sheet: the words alone, as <see cref="Button(string, float, bool)"/>.</summary>
    public bool IconButton(string icon, string text, float width, string? off = null, bool lit = false)
    {
        var id = Name(text); var w = width > 0 ? width : Measure(text, Ink) + 24 + Row; var at = Place(w, Row); var (hover, held, clicked) = Touch(id, at, new Vector2(w, Row)); if (off is not null) { held = false; clicked = false; if (hover && off != "") _tip = off; }
        Rect(at, new Vector2(w, Row), off is not null ? Faint(0.04f) : held && hover ? Orange : Faint(hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round); if (lit) Rect(at + new Vector2(0, Row - UiStyle.Underline), new Vector2(w, UiStyle.Underline), Orange, 0);
        var pic = MathF.Round(Row * 0.72f); var left = 4f; if (HasIcon(icon)) { Into.Add(new UiPiece { At = new Vector4(new Vector2(at.X + 4, at.Y + (Row - pic) / 2) * Scale, (at.X + 4 + pic) * Scale, (at.Y + (Row + pic) / 2) * Scale), Uv = pass.IconPlaces[icon], Colour = off is not null ? new Vector4(0.55f, 0.55f, 0.55f, 0.6f) : Vector4.One, Clip = _clip, Kind = new Vector4(5, off is not null ? 1 : 0, 0, 0) }); left = pic + 7; }
        var room = w - left - 3; var size = Ink; var full = Measure(text, Ink); if (full > room) size = MathF.Max(11, Ink * room / MathF.Max(1, full)); var words = CostCard.Fit(text, room, size, MeasureFn); // a long word shrinks a little, then is cut
        Letters(at + new Vector2(left + MathF.Max(0, (w - left - 3 - Measure(words, size)) / 2), (Row - size * 1.2f) / 2), words, off is not null ? Dim : held && hover ? Black with { W = 1 } : Bone, size); return clicked;
    }

    // ---- v0.3.3 (v033-panel, H05, H10): the command panel's switch rows, the hairline over them, the Make bar's squares. Add-only.

    /// <summary>v0.3.3 (v033-panel, H05): a switch (a stance, a crate kind, an Ox's shell kind, a formation). As tall as a button and as easy to hit, but lighter, so it never reads as
    /// an order: no plate at rest (a faint one under the mouse, orange while held), a smaller icon (interface.json commandPanel.switchIcon), quieter words (bone while lit or under the
    /// mouse), the lit one underlined in orange. Off: why it can't be pressed now (grey, the reason under the mouse). True when clicked.</summary>
    public bool SwitchButton(string icon, string text, float width, bool lit, string? off = null)
    {
        var id = Name(text); var w = width > 0 ? width : Measure(text, Ink) + 24 + Row; var at = Place(w, Row); var (hover, held, clicked) = Touch(id, at, new Vector2(w, Row)); if (off is not null) { held = false; clicked = false; if (hover && off != "") _tip = off; }
        if (off is null && hover) Rect(at, new Vector2(w, Row), held ? Orange : Faint(UiStyle.HoverFrom), UiStyle.Round); if (lit) Rect(at + new Vector2(0, Row - UiStyle.Underline), new Vector2(w, UiStyle.Underline), Orange, 0);
        var pic = MathF.Round(Row * Math.Clamp(InterfaceData.Now.CommandPanel.SwitchIcon, 0.2f, 1)); var left = 4f;
        if (HasIcon(icon)) { Into.Add(new UiPiece { At = new Vector4(new Vector2(at.X + 4, at.Y + (Row - pic) / 2) * Scale, (at.X + 4 + pic) * Scale, (at.Y + (Row + pic) / 2) * Scale), Uv = pass.IconPlaces[icon], Colour = off is not null ? new Vector4(0.55f, 0.55f, 0.55f, 0.6f) : lit || hover ? Vector4.One : new Vector4(1, 1, 1, 0.7f), Clip = _clip, Kind = new Vector4(5, off is not null ? 1 : 0, 0, 0) }); left = pic + 7; }
        var room = w - left - 3; var size = Ink; var full = Measure(text, Ink); if (full > room) size = MathF.Max(11, Ink * room / MathF.Max(1, full)); var words = CostCard.Fit(text, room, size, MeasureFn);
        Letters(at + new Vector2(left + MathF.Max(0, (w - left - 3 - Measure(words, size)) / 2), (Row - size * 1.2f) / 2), words, off is not null ? Dim : held && hover ? Black with { W = 1 } : lit || hover ? Bone : Quiet, size); return clicked;
    }
    /// <summary>A switch's words at rest: lighter than a grey (can't-press) button's, darker than an order's.</summary>
    private static readonly Vector4 Quiet = new(0.60f, 0.57f, 0.50f, 1);

    /// <summary>v0.3.3 (v033-panel, H05): a hairline one point high across the open panel's room, at this alpha (between the command panel's grid and its switch rows).</summary>
    public void Rule(float alpha) { var at = Place(_wide, 1); Rect(at, new Vector2(_wide, 1), Faint(Math.Clamp(alpha, 0, 1)), 0); }

    /// <summary>v0.3.3 (v033-panel, H10): a square of this size at this place on the window, inside the open panel (the Make bar's tiles: the bar reserves their room and lays them out
    /// itself): a faint plate, lighter under the mouse, orange while held. The bar draws the picture over it. Sets <see cref="LastTile"/> and <see cref="LastHover"/>, so
    /// <see cref="RightOnLastTile"/> and <see cref="Shift"/> work as for tiles. True when clicked.</summary>
    public bool Square(string name, Vector2 at, float size)
    {
        var box = new Vector2(size); var (hover, held, clicked) = Touch(Name(name), at, box); LastHover = hover; LastTile = new UiPlace(at, box);
        Rect(at, box, held && hover ? Orange with { W = 0.6f } : Faint(hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round); return clicked;
    }

    /// <summary>v0.1.1 (cards, A2 and A4: the depot and crate panels): a good held as [icon] 120 / 200 on a line of the open panel. No icon: the good's word stands in. Nothing new is made each frame.</summary>
    public void Holding(Good good, int has, int most, Vector4 ink, float size = 14, string? name = null)
    {
        size *= Ink / 15; var icon = CostCard.IconOf(good); var at = Place(_wide, Row); var x = at.X; var y = at.Y + (Row - size * 1.2f) / 2; var pic = MathF.Round(Row * 0.8f);
        if (HasIcon(icon)) { Icon(icon, new Vector2(x, at.Y + (Row - pic) / 2), pic); x += pic + 6; } else if (name is null) { var word = Fallback.GoodWord(good); Letters(new Vector2(x, y), word, Dim, size); x += Measure(word, size) + 6; }
        if (name is not null) { Letters(new Vector2(x, y), name, Bone, size); x += Measure(name, size) + 10; } // v0.1.1b (tutorial-run note 21): the supply depot names each line
        var a = CostCard.Num(has); Letters(new Vector2(x, y), a, ink, size); x += Measure(a, size); Letters(new Vector2(x, y), " / ", Dim, size); x += Measure(" / ", size); Letters(new Vector2(x, y), CostCard.Num(most), ink, size);
    }

    /// <summary>v0.1.1 (keys W1): a picture of keys that is a button (<see cref="IUi.Keycaps"/>): two rows of caps, the bottom row full, the top row over its middle.</summary>
    public bool Keycaps(string name, string[] top, string[] bottom, bool lit)
    {
        const float cap = 26, gap = 3, pad = 7; var across = Math.Max(top.Length, bottom.Length); var size = new Vector2(across * cap + (across - 1) * gap + 2 * pad, 2 * cap + gap + 2 * pad);
        var id = Name(name); var at = Place(size.X, size.Y); var (hover, held, clicked) = Touch(id, at, size);
        Rect(at, size, held && hover ? Orange : Faint(lit || hover ? UiStyle.HoverTo : UiStyle.HoverFrom), UiStyle.Round); if (lit) Rect(at + new Vector2(0, size.Y - UiStyle.Underline), new Vector2(size.X, UiStyle.Underline), Orange, 0);
        var ink = lit || hover ? Bone : Dim; if (Seen is not null) Seen[name] = at + size / 2;
        Caps(top, at.Y + pad); Caps(bottom, at.Y + pad + cap + gap); return clicked;
        void Caps(string[] keys, float y)
        {
            var x = at.X + (size.X - (keys.Length * cap + (keys.Length - 1) * gap)) / 2;
            for (var i = 0; i < keys.Length; i++, x += cap + gap)
            {
                var c = new Vector2(x, y); Rect(c, new Vector2(cap), Faint(lit ? 0.30f : 0.14f), 3); var m = c + new Vector2(cap / 2); const float h = 5;
                switch (keys[i])
                {
                    case "Up": Stroke(m + new Vector2(-h, h / 2), m + new Vector2(0, -h / 2), ink, 2); Stroke(m + new Vector2(0, -h / 2), m + new Vector2(h, h / 2), ink, 2); break;
                    case "Down": Stroke(m + new Vector2(-h, -h / 2), m + new Vector2(0, h / 2), ink, 2); Stroke(m + new Vector2(0, h / 2), m + new Vector2(h, -h / 2), ink, 2); break;
                    case "Left": Stroke(m + new Vector2(h / 2, -h), m + new Vector2(-h / 2, 0), ink, 2); Stroke(m + new Vector2(-h / 2, 0), m + new Vector2(h / 2, h), ink, 2); break;
                    case "Right": Stroke(m + new Vector2(-h / 2, -h), m + new Vector2(h / 2, 0), ink, 2); Stroke(m + new Vector2(h / 2, 0), m + new Vector2(-h / 2, h), ink, 2); break;
                    default: Glyphs(m - new Vector2(Measure(keys[i], Ink) / 2, Ink * 0.6f), keys[i], ink, Ink); break;
                }
            }
        }
    }
    /// <summary>A box in the open panel that answers the mouse like a button does (hover, held, clicked), without drawing anything. Later boxes under an earlier held one don't take the press.</summary>
    public (bool Hover, bool Held, bool Clicked) Area(string id, Vector2 at, Vector2 size) => Touch(_pid + "/" + id, at, size);
    /// <summary>The mouse this frame, in points; how far it moved; the wheel's turn if it was over a panel (0 otherwise).</summary>
    public Vector2 Mouse => _mouse;
    public Vector2 Moved => _moved;
    public float Wheel => _wheel;
    /// <summary>The panel under the mouse is this one (by id).</summary>
    public bool Over(string id) => _hot is not null && _panes.TryGetValue(id, out var p) && ReferenceEquals(p, _hot);

    // ---- On the ground

    // v0.3.11 (frame): every point of a shape is put on the window once and kept in _run; the dark line and the coloured one over it are both stroked from there (each asked for the
    // ground and the matrix before), and a line that begins where the last one ended takes that end along. The same pieces, in the same order.
    private Vector2[] _run = new Vector2[1300]; private static readonly Vector2 Off = new(float.NaN); private Vector2 _lineEnd, _lineSpot; private int _lineFrame = -1;
    private Vector2 Spot(Vector2 map) => Project!(map, 0.12f, out var q) && OnWindow(q) ? q : Off;
    /// <summary>Strokes n pieces between the points kept from <paramref name="from"/> on.</summary>
    private void Strokes(int from, int n, Vector4 colour, float width) { for (var i = from + 1; i <= from + n; i++) { var p = _run[i - 1]; var q = _run[i]; if (!float.IsNaN(p.X) && !float.IsNaN(q.X)) Stroke(p, q, colour, width); } }
    private static Vector4 Under(Vector4 colour) => new(0, 0, 0, 0.35f * colour.W);

    public void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2)
    {
        if (Project is null) return; var n = Math.Clamp((int)(Vector2.Distance(a, b) / MathF.Max(0.4f, ViewWidth / 160)), 1, 300); Straight(a, b, n, 0); Strokes(0, n, Under(colour), width + 2); Strokes(0, n, colour, width);
    }
    public void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1)
    {
        if (Project is null || part <= 0 || radius <= 0) return; var n = Math.Clamp((int)(MathF.Tau * radius / MathF.Max(0.3f, ViewWidth / 200)), 20, 220); part = MathF.Min(part, 1);
        for (var i = 0; i <= n; i++) { var a = i / (float)n * MathF.Tau * part; _run[i] = Spot(middle + radius * new Vector2(MathF.Sin(a), -MathF.Cos(a))); } Strokes(0, n, Under(colour), width + 2); Strokes(0, n, colour, width);
    }
    /// <summary>v0.3.4 (v034-hand, B18): a dashed ring on the ground, drawn here with no garbage (the interface's default is made of Line pieces).</summary>
    public void DashedRing(Vector2 middle, float radius, Vector4 colour, float width = 2, int dashes = 48)
    {
        if (Project is null || radius <= 0 || dashes < 2) return; var per = Math.Clamp((int)(MathF.PI * radius / dashes / MathF.Max(0.3f, ViewWidth / 200)), 1, 12); var step = MathF.Tau / dashes; var each = per + 1; if (_run.Length < dashes * each) Array.Resize(ref _run, dashes * each);
        for (var d = 0; d < dashes; d++) Arc(middle, radius, d * step, d * step + step * 0.5f, per, d * each);
        for (var d = 0; d < dashes; d++) Strokes(d * each, per, Under(colour), width + 2); for (var d = 0; d < dashes; d++) Strokes(d * each, per, colour, width);
    }
    /// <summary>v0.3.4 (v034-hand, B18): a fan on the ground (two edges from the middle and the arc between, half radians either side of yaw), with no garbage.</summary>
    public void Fan(Vector2 middle, float yaw, float half, float radius, Vector4 colour, float width = 2)
    {
        if (Project is null || radius <= 0 || half <= 0) return; var per = Math.Clamp((int)(2 * half * radius / MathF.Max(0.3f, ViewWidth / 200)), 4, 220); var edge = Math.Clamp((int)(radius / MathF.Max(0.4f, ViewWidth / 160)), 1, 300);
        Arc(middle, radius, yaw - half, yaw + half, per, 0); for (var side = 0; side < 2; side++) { var a = yaw + (2 * side - 1) * half; Straight(middle, middle + radius * new Vector2(MathF.Sin(a), MathF.Cos(a)), edge, per + 1 + side * (edge + 1)); }
        for (var pass = 0; pass < 2; pass++) { var ink = pass == 0 ? Under(colour) : colour; var w = pass == 0 ? width + 2 : width; Strokes(0, per, ink, w); Strokes(per + 1, edge, ink, w); Strokes(per + edge + 2, edge, ink, w); }
    }
    /// <summary>The n + 1 points of an arc of a ground circle from angle a to b (radians, x = sin, z = cos), kept from <paramref name="at"/> on.</summary>
    private void Arc(Vector2 middle, float radius, float a, float b, int n, int at)
    {
        _run[at] = Spot(middle + radius * new Vector2(MathF.Sin(a), MathF.Cos(a))); for (var i = 1; i <= n; i++) { var t = a + (b - a) * i / n; _run[at + i] = Spot(middle + radius * new Vector2(MathF.Sin(t), MathF.Cos(t))); }
    }
    /// <summary>The n + 1 points of a straight ground line from a to e (following the land), kept from <paramref name="at"/> on. Where it ends is remembered for the next one this frame.</summary>
    private void Straight(Vector2 a, Vector2 e, int n, int at)
    {
        _run[at] = _lineFrame == _frame && a == _lineEnd ? _lineSpot : Spot(a); for (var i = 1; i <= n; i++) _run[at + i] = Spot(Vector2.Lerp(a, e, i / (float)n)); (_lineEnd, _lineSpot, _lineFrame) = (e, _run[at + n], _frame);
    }
    private bool OnWindow(Vector2 v) => v.X > -200 && v.Y > -200 && v.X < Size.X + 200 && v.Y < Size.Y + 200;
    public void Figure(Vector2 at, float yaw, float tall, Vector4 colour)
    {
        if (Project is null || !Project(at, 0.05f, out var foot) || !Project(at, tall, out var head)) return; var side = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)) * 0.24f; if (!Project(at + side, tall * 0.5f, out var s1) || !Project(at - side, tall * 0.5f, out var s2)) return;
        var wide = Math.Clamp(Vector2.Distance(s1, s2), 2, 60); var fill = colour with { W = colour.W * 0.45f }; Stroke(foot, head, new Vector4(0, 0, 0, 0.3f * colour.W), wide + 2); Stroke(foot, head, fill, wide); // the body, see-through
        var u = Vector2.Normalize(head - foot + new Vector2(0, -0.001f)); var n = new Vector2(-u.Y, u.X) * wide / 2; Stroke(foot + n, head + n, colour, 1.5f); Stroke(foot - n, head - n, colour, 1.5f); Stroke(head + n, head - n, colour, 1.5f);
        if (Project(at + new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)) * 0.45f, tall * 0.85f, out var nose) && Project(at, tall * 0.85f, out var face)) Stroke(face, nose, colour with { W = 1 }, MathF.Max(2, wide * 0.35f)); // the nose: his front
    }
    private readonly List<Vector4> _worded = new(64);
    /// <summary>v0.3.9 (v039-fix-picture): where this frame's <see cref="Word"/>s stand (left, top, right, bottom): the labels keep off them.</summary>
    public List<Vector4> Worded => _worded;
    public void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14) { if (Project is null || !Project(map, lift, out var at) || at.X < -300 || at.Y < -50 || at.X > Size.X + 300 || at.Y > Size.Y + 50) return; var w = Measure(text, size); _worded.Add(new Vector4(at.X - w / 2 - 6, at.Y - size * 0.6f - 3, at.X + w / 2 + 6, at.Y + size * 0.6f + 3)); Rect(at - new Vector2(w / 2 + 6, size * 0.6f + 3), new Vector2(w + 12, size * 1.2f + 6), new Vector4(0.003f, 0.003f, 0.0035f, 0.62f * colour.W), 3); TextAt(at, text, colour, size, middle: true); }

    // ---- Pieces

    private List<UiPiece> Into => _topNow ? _top : _p?.Pieces ?? _base;
    private void Rect(Vector2 at, Vector2 size, Vector4 colour, float round)
    {
        if (size.X <= 0 || size.Y <= 0) return; var a = at * Scale; var b = (at + size) * Scale; a = new Vector2(MathF.Round(a.X), MathF.Round(a.Y)); b = new Vector2(MathF.Max(a.X + 1, MathF.Round(b.X)), MathF.Max(a.Y + 1, MathF.Round(b.Y))); Into.Add(new UiPiece { At = new Vector4(a, b.X, b.Y), Colour = colour, Clip = _clip, Kind = new Vector4(0, round * Scale, 0, 0) });
    }
    private void Stroke(Vector2 a, Vector2 b, Vector4 colour, float width) => Into.Add(new UiPiece { At = new Vector4(a * Scale, b.X * Scale, b.Y * Scale), Colour = colour, Clip = _clip, Kind = new Vector4(2, MathF.Max(0.5f, width * Scale / 2), 0, 0) });

    private int Pixels(float size) => Math.Max(7, (int)MathF.Round(size * Scale * 1.04f));
    public float Measure(string text, float size) { var px = Pixels(size); var w = 0f; foreach (var c in text) w += pass.Get(c, px, Friendly).Wide; return w / Scale; }
    /// <summary>Words from now on are in the friendly letters (Comic Sans), until set back. Only the Keys page's first question sets it.</summary>
    public bool Friendly { get; set; }
    /// <summary>Letters typed since the last frame (for the keys page, which listens for one).</summary>
    public string Typed => _typed;
    /// <summary>The names of the keys pressed this frame ("F8", "A"...), as they came, before any part took them. Kept and reused: no garbage.</summary>
    public IReadOnlyList<string> KeysPressed => _keysNow;
    private readonly List<string> _keysNow = [];
    /// <summary>The name of the tutorial's letters, for the log and the tests.</summary>
    public string FriendlyName => pass.Friendly?.Name ?? pass.Font.Name;
    private string Fit(string text, float width, float size) { if (Measure(text, size) <= width) return text; while (text.Length > 1 && Measure(text + "…", size) > width) text = text[..^1]; return text + "…"; }

    /// <summary>For the smoke test: where words were last drawn.</summary>
    public Dictionary<string, Vector2>? Seen { get; set; }
    public Vector2? Find(string words) => Seen is { } s && s.TryGetValue(words, out var at) ? at : null;

    /// <summary>At: the top left of the line. On light glass the words get a shadow, so they can be read over snow and fire.</summary>
    private void Letters(Vector2 at, string text, Vector4 colour, float size)
    {
        if (Seen is not null) Seen[text] = at + new Vector2(4, size * 0.6f);
        if (_shade && _p is not null && !_topNow) Glyphs(at + new Vector2(UiStyle.ShadowOffset), text, new Vector4(0, 0, 0, UiStyle.ShadowAlpha * colour.W), size); Glyphs(at, text, colour, size);
    }
    private void Glyphs(Vector2 at, string text, Vector4 colour, float size)
    {
        var px = Pixels(size); var f = Friendly && pass.Friendly is { } fr ? fr : pass.Font; var x = MathF.Round(at.X * Scale); var y = MathF.Round(at.Y * Scale + (size * Scale * 1.2f - (f.Rise + f.Hang) * px / (float)f.Em) / 2 + f.Rise * px / (float)f.Em); var into = Into;
        foreach (var c in text) { var l = pass.Get(c, px, Friendly); if (l.W > 0) { var gx = MathF.Round(x) + l.X; var gy = y + l.Y; into.Add(new UiPiece { At = new Vector4(gx, gy, gx + l.W, gy + l.H), Uv = new Vector4(l.U, l.V, l.U + l.W, l.V + l.H), Colour = colour, Clip = _clip, Kind = new Vector4(1, 0, 0, 0) }); } x += l.Wide; }
    }
}
