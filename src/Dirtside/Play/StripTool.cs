using System.Globalization;
using System.Numerics;
using Dirtside.Places;
using Dirtside.Sim;
using AirstripData = Dirtside.Sim.Battle.BattleData.AirstripData;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.3): the airstrip in hand. The build bar (WarBar.cs) holds it and hands it the mouse. Press at the home end, drag, let go; or click at the home end and click
// again. Pressed on an end of a strip of ours it makes that one longer, straight on. The rules answer where it may lie (IWar.GuessStrip), asked when the line, snapped to whole pieces and degrees, has changed; what they say
// is what is drawn: the planks on the finished ground (Places/StripGhost.cs), red where a piece won't do, green edges where a hangar fits, the air before each end, the length and what it carries, price, time and earth.
// It gives OrderKind.StripDraw and never Build. Online the answer may still be on its way when the button comes up: the line then waits for it.
// Marks: the outline of what is ordered and not begun, and every piece of the one in hand. Words are made only when what they say changes; nothing here makes garbage in a frame.
public sealed class StripTool
{
    public enum Step : byte { Open, Closed, Laid }
    private static readonly Vector4 Can = new(0.30f, 0.85f, 0.30f, 1), Cannot = new(0.95f, 0.10f, 0.05f, 1), Waits = new(0.95f, 0.70f, 0.20f, 1);
    private const float Patience = 2; // seconds a line waits for the host's answer before it is given unasked (the host looks again)

    private Vector2? _at, _from, _overAt; private int _over = -1, _longer = -1; // where the mouse is; where the line begins; the end of a strip under the mouse; the strip made longer
    private Vector2 _down; private bool _held, _dragged, _fresh, _due, _more; private float _now, _askedAt = -9, _dueAt;
    private Order _asked; private long _askedTick = -1000; private StripGuess _g; private bool _any;
    private string _say1 = "", _say2 = "", _say3 = ""; private Cost? _price; private float _seconds; private bool _red;

    /// <summary>Where the mouse points on the land, and the rules' last answer in the build bar's terms (the edge of our influence, what stands in the way).</summary>
    public Vector2? At => _at;
    public BuildGuess Guess => new(_g.Can, _g.Why ?? "", -1, _g.Seconds, _g.CanPay, _any ? _g.Blocker : -1, _any && _g.Outside);
    /// <summary>The line given last (Laid), and what the rules said of it.</summary>
    public Order Given { get; private set; } public StripGuess GivenGuess { get; private set; } public bool More => _more;
    /// <summary>One piece (m), for the price on the card.</summary>
    public float Piece { get; private set; } = 30;

    /// <summary>The tool is put away, or another thing is in hand.</summary>
    public void Close() { Forget(); _at = _overAt = null; _over = -1; }
    private void Forget() { _from = null; _longer = -1; _held = _dragged = _fresh = _due = false; _any = false; _askedTick = -1000; _say1 = _say2 = _say3 = ""; _price = null; }

    /// <summary>One frame. Closed: a right click or Esc with no line begun. Laid: the order was given.</summary>
    public Step Update(PlayContext c, PlayInput input, float dragPixels)
    {
        _now += input.Dt; var a = StripBook.Numbers(c); Piece = a.Piece; if (c.War is not { } war || c.BugsPlayed) { Close(); return Step.Closed; }
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = input.RightReleased = input.RightDown = false; if (_from is null) { Close(); return Step.Closed; } Forget(); return Step.Open; }
        if (_held && (c.MapOpen || c.ResearchOpen || c.Direct != DirectView.None || input.LeftGone)) { if (_fresh) Forget(); else _held = _dragged = false; } // the big map or the research tree opened, a man was taken in hand, or the button was taken away (F10, Alt, another program): nothing is ordered; a line begun by a click before stays
        input.RightReleased = input.RightDown = false; var up = input.LeftReleased; var at = input.OverPanel ? null : c.Ground(input.Mouse); _at = at ?? (_from is not null ? _at : null);
        if (_due) return Answer(c, war, input);
        if (_from is null) Ends(c, war, input);
        if (input.LeftPressed && !input.OverPanel)
        {
            input.LeftPressed = false; if (_at is { } p) { _fresh = _from is null; if (_fresh) { _from = _overAt ?? p; _longer = _overAt is null ? -1 : _over; _any = false; _askedTick = -1000; } _held = true; _dragged = false; _down = input.Mouse; }
        }
        if (_held && !_dragged && Vector2.Distance(_down, input.Mouse) > MathF.Max(2, dragPixels)) _dragged = true;
        var done = _held && up && (_dragged || !_fresh); if (_held && up) _held = false; input.LeftReleased = input.LeftDown = false;
        if (_at is not { } to) return Step.Open; if (_from is null && _over >= 0) { _any = false; return Step.Open; }
        if (done && _longer < 0 && _from is { } began && Vector2.Distance(began, to) < Piece / 2) done = false; // clicked twice on one spot: nothing is drawn yet
        var line = Line(c, war, a, _from ?? to, to); Ask(c, war, a, line, done); if (!done) return Step.Open;
        _more = input.Shift; _due = true; _dueAt = _now; return Answer(c, war, input);
    }

    /// <summary>The line was let go: given once the rules have answered for this very line. Refused: where it begins is kept, for another try.</summary>
    private Step Answer(PlayContext c, IWar war, PlayInput input)
    {
        input.LeftPressed = input.LeftReleased = input.LeftDown = false; if (_g.Waiting || !_any) { Ask(c, war, StripBook.Numbers(c), _asked, true); if (_g.Waiting && _now - _dueAt < Patience) return Step.Open; }
        _due = false; if (!_g.Can && !_g.Waiting) { _fresh = false; return Step.Open; }
        c.Battle.Give(_asked); c.Deeds.Did(_longer >= 0 ? "strip longer" : "place airstrip"); Given = _asked; GivenGuess = _g; StripBook.Of(c).Stale(); Forget(); return Step.Laid;
    }

    /// <summary>The end of a strip of ours near the mouse (interface.json airstrip.grab, or as far as the lines' snap reaches on the window).</summary>
    private void Ends(PlayContext c, IWar war, PlayInput input)
    {
        _over = -1; _overAt = null; if (_at is not { } p || input.OverPanel) return; var reach = InterfaceData.Now.Airstrip.Grab; if (c.Ground(input.Mouse + new Vector2(18, 0)) is { } side) reach = MathF.Max(reach, Vector2.Distance(side, p)); var best = reach;
        foreach (ref readonly var s in StripBook.Of(c).Strips(war)) for (var end = 0; end < 2; end++) { var e = end == 0 ? StripBook.Home(s) : StripBook.Far(s); var d = Vector2.Distance(e, p); if (d < best) { best = d; _over = s.Number; _overAt = e; } }
    }

    /// <summary>The order for a line from here to there: whole pieces, turned by whole steps. What the rules lay is theirs to say; this only keeps the question the same while the mouse trembles.</summary>
    private Order Line(PlayContext c, IWar war, AirstripData a, Vector2 from, Vector2 to)
    {
        var piece = MathF.Max(5, a.Piece);
        if (_longer >= 0)
        {
            if (StripBook.Of(c).Find(war, _longer, out var s)) { StripBook.From(s, to, out var metre, out _, out var length); piece = MathF.Max(5, s.PieceLong); var past = metre < 0 ? metre : MathF.Max(0, metre - length); past = MathF.Round(past / piece) * piece; metre = metre < 0 ? past : length + past; to = StripBook.Home(s) + (StripBook.Far(s) - StripBook.Home(s)) / length * metre; }
            return new Order(OrderKind.StripDraw, -1, from.X, from.Y, to.X, to.Y, What: _longer);
        }
        var d = to - from; var len = d.Length(); if (_from is null || len < 1) { from = new Vector2(MathF.Round(from.X), MathF.Round(from.Y)); return new Order(OrderKind.StripDraw, -1, from.X, from.Y, from.X, from.Y, What: -1); } // not drawn yet: the rules' own one piece
        var turn = MathF.Max(0.1f, InterfaceData.Now.Airstrip.Turn) * MathF.PI / 180; var way = MathF.Round(MathF.Atan2(d.X, d.Y) / turn) * turn; len = MathF.Round(Math.Clamp(len, piece, MathF.Max(piece, a.Longest)) / piece) * piece;
        return new Order(OrderKind.StripDraw, -1, from.X, from.Y, from.X + MathF.Sin(way) * len, from.Y + MathF.Cos(way) * len, What: -1);
    }

    /// <summary>Asks the rules: when the line changed (so many times a second at most), each second again, and each frame while an online guest's answer is on its way.</summary>
    private void Ask(PlayContext c, IWar war, AirstripData a, in Order line, bool now)
    {
        var same = line == _asked; var waits = _any && _g.Waiting; if (!now && !same && _now - _askedAt < 1 / MathF.Max(1, InterfaceData.Now.Airstrip.Asks)) { if (!waits) return; } else if (!same) { _asked = line; _askedAt = _now; waits = true; }
        if (!now && !waits && _any && war.Tick - _askedTick is >= 0 and < ISimView.TicksPerSecond) return; _askedTick = war.Tick; var g = war.GuessStrip(_asked); if (g.Why is null) g = g with { Why = "" }; if (_any && g == _g) return; _g = g; _any = true; Words(c, war, a);
    }

    private void Words(PlayContext c, IWar war, AirstripData a)
    {
        _say1 = _say2 = _say3 = ""; _price = null; _seconds = 0; _red = false; ref readonly var g = ref _g; if (g.Waiting && g.Pieces == 0) return; var drawn = _from is not null;
        if (!drawn) { if (BadSpot(g)) { _red = true; _say1 = g.Why; } else _say1 = "Airstrip"; return; }
        var length = g.Pieces > 0 ? $"{g.Long:0} m: {StripBook.Loads(a, g.Long)}" : "";
        if (!g.Can) { _red = true; _say1 = InTheWay(c, war, g.Why, g.Blocker); _say2 = length; return; }
        _say1 = length; _price = g.Price; _seconds = g.Seconds; var earth = (g.Seconds - BitOperations.PopCount(g.New) * a.Work) * a.Earth; if (earth >= 50) _say2 = $"Earth: {(MathF.Round(earth / 100) * 100).ToString("N0", CultureInfo.InvariantCulture)} m3"; if (!g.CanPay) _say3 = "Waiting for goods";
    }
    /// <summary>Before anything is drawn only the spot itself is judged: the way it will run, and so what stands before its ends, isn't known yet.</summary>
    private static bool BadSpot(in StripGuess g) => !g.Can && (g.Outside || g.Pieces == 0 || (g.New & ~g.Good) != 0);
    /// <summary>"Bunkhouse in the way": what the rules name by its number, by its name.</summary>
    internal static string InTheWay(PlayContext c, IWar war, string why, int blocker)
    {
        if (blocker < 0 || !why.EndsWith(Way, StringComparison.OrdinalIgnoreCase) || !war.Building(blocker, out var b)) return why; var kinds = c.Sight?.Kinds ?? war.BuildingKinds; return (uint)b.Kind < (uint)kinds.Count ? $"{kinds[b.Kind].Shown} {Way}" : why;
    }
    private const string Way = "in the way";

    // ---- Who builds it: the Engineers (or Construction Vehicle) in hand. The order has no room for a team, so they are sent to the strip once it stands in the list. Without them the nearest idle ones come anyway.

    private int _team = -1; private Vector2 _teamAt; private float _teamTill; private bool _teamThen;
    /// <summary>That team builds the strip just ordered; then: after what they do.</summary>
    public void Builds(int team, in Order laid, bool then) { _team = team; _teamAt = new Vector2(laid.X, laid.Z); _teamTill = _now + 3; _teamThen = then; _teamStrip = laid.What; }
    private int _teamStrip = -1;
    private void Send(PlayContext c, ReadOnlySpan<StripNow> all)
    {
        if (_team < 0) return; if (_now > _teamTill) { _team = -1; return; }
        foreach (ref readonly var s in all) { if (_teamStrip >= 0 ? s.Number != _teamStrip : Vector2.DistanceSquared(StripBook.Home(s), _teamAt) > 1) continue; var mid = (StripBook.Home(s) + StripBook.Far(s)) / 2; c.Battle.Give(new Order(OrderKind.Mend, _team, mid.X, mid.Y, What: s.Number, Then: _teamThen)); _team = -1; return; }
    }

    // ---- Drawn

    /// <summary>What is in hand: the ghost (Places/StripGhost.cs) and, on it, the edges of each piece, where a hangar fits, the air before both ends, and the words at the mouse.</summary>
    public void Draw(PlayContext c, IUi ui, Func<Good, int> have)
    {
        if (_at is not { } here) return; var look = InterfaceData.Now.Airstrip; var a = StripBook.Numbers(c); var wide = MathF.Max(1, look.Line);
        if (_from is null && _overAt is { } end) { Circle(ui, end, a.Wide / 2, Ui.Bone, wide + 1); c.Labels.Say(ui, "plan", end, 3, Labels.Chosen, "Longer", Ui.Bone, 15); return; }
        if (!_any) { Circle(ui, _from ?? here, 4, Ui.Bone, wide); return; }
        if (_from is null) { Circle(ui, here, a.Level / 2, _red ? Cannot : Can, wide); Say(c, ui, here, have); return; }
        Circle(ui, _from.Value, 4, Ui.Bone, wide); if (_g.Pieces == 0 || _g.Long <= 1) { Stroke(c, ui, _from.Value, OnLand, here, OnLand, _g.Waiting ? Ui.Bone with { W = 0.5f } : Cannot with { W = 0.5f }, wide); Say(c, ui, here, have); return; }
        ref readonly var g = ref _g; StripGhost.Set(g, a.Wide, a.Level); var home = new Vector2(g.X, g.Z); var d = (new Vector2(g.ToX, g.ToZ) - home) / g.Long; var right = new Vector2(d.Y, -d.X); var piece = g.Long / g.Pieces; float plate = a.Wide / 2, edge = a.Level / 2;
        var whole = !g.Can && (g.New & ~g.Good) == 0; var fine = whole ? Cannot : g.CanPay ? Can : Waits;
        for (var k = 0; k < g.Pieces; k++)
        {
            if ((g.New >> k & 1) == 0) continue; var ink = !g.Outside && (g.Good >> k & 1) != 0 ? fine : Cannot; float m0 = k * piece, m1 = m0 + piece; var bad = ink == Cannot;
            for (var s = -1; s <= 1; s += 2) OnPlane(c, ui, g, d, m0, m1, right * (s * plate), ink, bad ? wide + 1 : wide);
            Across(c, ui, g, d, m0, right, plate, ink with { W = 0.6f }, wide); if (k == g.Pieces - 1 || (g.New >> k + 1 & 1) == 0) Across(c, ui, g, d, m1, right, plate, ink with { W = 0.6f }, wide);
            if (bad && !whole && !g.Outside) { Slant(c, ui, g, d, m0, m1, right * plate, ink, wide); Slant(c, ui, g, d, m0, m1, right * -plate, ink, wide); } // a cross over the piece that won't do: it reads without its colour too
        }
        for (var k = 0; k < g.Pieces; k++) for (var s = -1; s <= 1; s += 2) if (((s > 0 ? g.Right : g.Left) >> k & 1) != 0) { OnPlane(c, ui, g, d, k * piece + 1.5f, (k + 1) * piece - 1.5f, right * (s * edge), Can, wide + 2); Beside(c, ui, g, d, (k + 0.5f) * piece, right * s, edge, Can, wide); }
        if (!g.Outside) { Air(c, ui, home, -d, right, a, g.HomeOpen, look.Ends, wide); Air(c, ui, new Vector2(g.ToX, g.ToZ), d, right, a, g.FarOpen, look.Ends, wide); }
        Say(c, ui, here, have);
    }

    /// <summary>The clear air wanted before an end: faint while it is clear, red while something tall stands in it.</summary>
    private static void Air(PlayContext c, IUi ui, Vector2 end, Vector2 outward, Vector2 right, AirstripData a, bool open, float alpha, float wide)
    {
        var ink = open ? Ui.Bone with { W = alpha } : Cannot with { W = MathF.Min(1, alpha * 2) }; var far = end + outward * a.OpenFar; var side = right * a.OpenWide; Stroke(c, ui, end - side, OnLand, far - side, OnLand, ink, wide); Stroke(c, ui, end + side, OnLand, far + side, OnLand, ink, wide); Stroke(c, ui, far - side, OnLand, far + side, OnLand, ink, wide);
    }

    private void Say(PlayContext c, IUi ui, Vector2 map, Func<Good, int> have)
    {
        if (_say1 == "") return; var ink = _red ? Cannot with { Y = 0.45f, Z = 0.3f } : Ui.Bone;
        if (ui is not Ui u) { ui.Word(map, 3, _say1, ink, 15); return; } if (u.Project is not { } project || !project(map, 3, out var at) || at.X < -50 || at.Y < -20 || at.X > ui.Size.X + 50 || at.Y > ui.Size.Y + 50) return;
        Span<LabelLine> lines = [new LabelLine(_say1, ink, 15, _price, _seconds, have), new LabelLine(_say2, Ui.Bone, 14), new LabelLine(_say3, Waits, 14)]; c.Labels.Say("plan", at, Labels.Chosen, lines);
    }

    // ---- Lines on the finished ground: the plane the rules would level, so they stand over a hollow and run through a rise.

    private static void OnPlane(PlayContext c, IUi ui, in StripGuess g, Vector2 d, float m0, float m1, Vector2 aside, Vector4 ink, float wide)
    { var a = new Vector2(g.X, g.Z); Stroke(c, ui, a + d * m0 + aside, Up(g, m0), a + d * m1 + aside, Up(g, m1), ink, wide); }
    private static void Across(PlayContext c, IUi ui, in StripGuess g, Vector2 d, float m, Vector2 right, float half, Vector4 ink, float wide)
    { var p = new Vector2(g.X, g.Z) + d * m; var y = Up(g, m); Stroke(c, ui, p - right * half, y, p + right * half, y, ink, wide); }
    private static void Slant(PlayContext c, IUi ui, in StripGuess g, Vector2 d, float m0, float m1, Vector2 aside, Vector4 ink, float wide)
    { var a = new Vector2(g.X, g.Z); Stroke(c, ui, a + d * m0 - aside, Up(g, m0), a + d * m1 + aside, Up(g, m1), ink, wide); }
    /// <summary>A short stroke out from the edge: a hangar fits here.</summary>
    private static void Beside(PlayContext c, IUi ui, in StripGuess g, Vector2 d, float m, Vector2 outward, float edge, Vector4 ink, float wide)
    { var p = new Vector2(g.X, g.Z) + d * m; var y = Up(g, m); Stroke(c, ui, p + outward * edge, y, p + outward * (edge + 6), y, ink, wide + 1); }
    private static float Up(in StripGuess g, float metre) => g.Height + (g.ToHeight - g.Height) * metre / MathF.Max(1, g.Long);

    private const float OnLand = float.NaN;
    private static void Circle(IUi ui, Vector2 at, float radius, Vector4 ink, float wide) => ui.DashedRing(at, radius, ink, wide, 28); // (a whole ring and IUi.Line make a little garbage each time)
    /// <summary>A straight line from a to b, at heights above sea level (OnLand: following the land). In short steps, so one that runs out of the window is cut there.</summary>
    internal static void Stroke(PlayContext c, IUi ui, Vector2 a, float ya, Vector2 b, float yb, Vector4 ink, float wide)
    {
        if (ui is not Ui { Project: { } project } u) { ui.Line(a, b, ink, wide); return; } const float Over = 0.2f; var n = Math.Clamp((int)(Vector2.Distance(a, b) / MathF.Max(2, c.Camera.ViewWidthMetres / 24)) + 1, 1, 120); var had = false; Vector2 p = default;
        for (var i = 0; i <= n; i++)
        {
            var t = i / (float)n; var m = Vector2.Lerp(a, b, t); var has = project(m, float.IsNaN(ya) ? Over : ya + (yb - ya) * t + Over - c.Battle.Ground(m.X, m.Y), out var q);
            if (had && has && Near(p, u.Size) && Near(q, u.Size)) { u.Line2(p, q, new Vector4(0, 0, 0, 0.35f * ink.W), wide + 2); u.Line2(p, q, ink, wide); } (p, had) = (q, has);
        }
        static bool Near(Vector2 v, Vector2 size) => v.X > -200 && v.Y > -200 && v.X < size.X + 200 && v.Y < size.Y + 200;
    }

    // ---- What stands on the land already

    private readonly HoverRest _hover = new(InterfaceData.Now.Hover); private int _toldOf = -1; private StripState _toldState; private int _toldDone = -1; private string _toldWhy = "", _told2 = "";

    /// <summary>Every frame, tool in hand or not: the outline of pieces ordered and not begun (faint); every piece of the strip in hand, coloured by how it stands; with the tool in hand, its ends; and, the mouse resting on
    /// a strip, one label.</summary>
    public void Marks(PlayContext c, IUi ui, Vector2 mouse, bool overPanel, float dt, bool inHand)
    {
        if (c.War is not { } war || c.BugsPlayed) return; if (!inHand) _now += dt; /* else Update counts it */ var book = StripBook.Of(c); var all = book.Strips(war); Send(c, all); if (all.Length == 0) { _hover.Clear(); return; } var look = InterfaceData.Now.Airstrip; var a = StripBook.Numbers(c); var wide = MathF.Max(1, look.Line);
        foreach (ref readonly var s in all)
        {
            var chosen = s.Number == c.ChosenBuilding; var n = StripBook.Pieces(s); var length = StripBook.Long(s); if (length < 1) continue; var lie = new StripGuess(true, "", n, 0, 0, 0, 0, true, true, s.X, s.Z, s.ToX, s.ToZ, s.Height, s.ToHeight, length, default, 0, true);
            var d = (StripBook.Far(s) - StripBook.Home(s)) / length; var right = new Vector2(d.Y, -d.X); float plate = a.Wide / 2, lane = a.Level / 2 + 1;
            if (inHand && _from is null) { if (s.Number != _over || _overAt != StripBook.Home(s)) Circle(ui, StripBook.Home(s), 6, Ui.Bone with { W = 0.6f }, wide); if (s.Number != _over || _overAt != StripBook.Far(s)) Circle(ui, StripBook.Far(s), 6, Ui.Bone with { W = 0.6f }, wide); }
            for (var k = 0; k < n; k++)
            {
                var ink = Ink(s, k, look, chosen); if (ink.W <= 0) continue; var m0 = k * s.PieceLong; var m1 = MathF.Min(length, m0 + s.PieceLong);
                for (var side = -1; side <= 1; side += 2) OnPlane(c, ui, lie, d, m0, m1, right * (side * plate), ink, wide);
                Across(c, ui, lie, d, m0, right, plate, ink with { W = ink.W * 0.6f }, wide); if (k == n - 1 || Ink(s, k + 1, look, chosen).W <= 0) Across(c, ui, lie, d, m1, right, plate, ink with { W = ink.W * 0.6f }, wide); if (!chosen) continue;
                if ((s.Broken >> k & 1) != 0) { Slant(c, ui, lie, d, m0, m1, right * plate, ink, wide); Slant(c, ui, lie, d, m0, m1, right * -plate, ink, wide); }
                for (var side = -1; side <= 1; side += 2) if (((side > 0 ? s.Right : s.Left) >> k & 1) != 0) OnPlane(c, ui, lie, d, m0, m1, right * (side * lane), ((side > 0 ? s.RightHoles : s.LeftHoles) >> k & 1) != 0 ? Cannot : Ui.Bone with { W = look.Planned }, wide);
            }
        }
        var ground = overPanel || c.Planning >= 0 || c.Camera.ViewWidthMetres > 1500 ? null : c.Ground(mouse); var shown = _hover.Step(ground is { } g0 ? book.Under(c, g0) : -1, dt); if (shown >= 0 && book.Find(war, shown, out var on) && ground is { } here && war.Building(shown, out var b)) Label(c, ui, on, b, here);
        WarPanels.StripSign(c, ui, war); // how many aircraft are ready, with the strip or a hangar of it in hand (WarPanels.Hangar.cs)
    }

    /// <summary>A piece's colour on the land. W 0: nothing is drawn (the picture shows it).</summary>
    private static Vector4 Ink(in StripNow s, int k, AirstripLook look, bool chosen)
    {
        var bit = 1u << k; if (!chosen) return (s.Levelled & bit) == 0 && s.Piece(k).Done <= 0 ? Can with { W = look.Planned } : default;
        return (s.Broken & bit) != 0 ? Cannot : (s.Laid & bit) != 0 ? Ui.Bone with { W = look.Chosen } : (s.Levelled & bit) != 0 || s.Piece(k).Done > 0 ? Waits with { W = look.Chosen } : Can with { W = look.Planned };
    }

    private void Label(PlayContext c, IUi ui, in StripNow s, in BuildingNow b, Vector2 at)
    {
        var done = WarBar.Done(b.Built); var why = b.Why != "" ? b.Why : StripBook.Says(s.Says); if (s.Number != _toldOf || s.State != _toldState || done != _toldDone || why != _toldWhy) { (_toldOf, _toldState, _toldDone, _toldWhy) = (s.Number, s.State, done, why); _told2 = done < 100 ? $"{StripBook.State(s)}, {done}%" : StripBook.State(s); }
        if (ui is not Ui { Project: { } project } || !project(at, 3, out var spot)) return; Span<LabelLine> lines = [new LabelLine("Airstrip", Ui.Bone, 15), new LabelLine(_told2, done < 100 ? Waits : Ui.Bone, 13), new LabelLine(_toldWhy, Waits, 13)]; c.Labels.Say(Labels.Building(s.Number), spot, Labels.Chosen, lines);
    }
}
