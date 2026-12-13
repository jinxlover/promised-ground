using System.Numerics;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The minimap in the corner, and the whole map on L: the land, water, ore that was found, what is ours, the lines of supply and how they stand, bugs where they were last seen, and fights. v0.1.2 (C0): no alarm rings (no alarms at all).
/// Left click looks there, right click sends who is chosen there. North is up, always. What nobody has seen is dark.
/// </summary>
public sealed partial class WarMap : IPlayPart
{
    private const float Edge = 10, OverStrip = 92; private float Little = 264; /* v0.1.2 (rtsui, gap 41): interface.json smallMap.size times the size choice */ private static readonly Vector4 Bone = new(0.85f, 0.83f, 0.76f, 1), Dim = new(0.50f, 0.48f, 0.43f, 1), Blue = new(0.10f, 0.34f, 0.62f, 1); private static Vector4 Red => Palette.Bad; private static Vector4 Amber => Palette.Warn; private static Vector4 Green => Palette.Good; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private readonly LineNow[] _lines = new LineNow[128]; private readonly Vector2[] _way = new Vector2[256]; private readonly PatchNow[] _patches = new PatchNow[Sim.PlanetMap.MostFields]; private int _linesN, _patchesN; private long _asked = -1000; private readonly List<(Vector2[] Way, LineNow Line)> _ways = []; private readonly Vector2[] _corners = new Vector2[4];
    private readonly TremorView[] _tremors = new TremorView[64]; private int _tremorsN; private static readonly Vector4 Shake = new(0.80f, 0.55f, 0.30f, 1);
    /// <summary>v0.1.2 (bugs W1): the dot of a Psybug running alone, heard by a Listening Post (HeardDot kind 2).</summary>
    private static readonly Vector4 Runner = new(0.92f, 0.86f, 0.20f, 1);
    /// <summary>v0.1.1 (A6.5): the red dots our Listening Posts hear (bugs, colonies), copied with the rest.</summary>
    private readonly HeardDot[] _heard = new HeardDot[512]; private int _heardN;
    private readonly Vector2[] _roads = new Vector2[16384]; private readonly LinkNow[] _links = new LinkNow[256]; private int _roadsN, _linksN; private static readonly Vector4 Road = new(0.42f, 0.33f, 0.20f, 0.9f), Link = new(0.62f, 0.02f, 0.42f, 0.85f);
    /// <summary>Ore as planet.json colours it: the one source (<see cref="WarLook.Of(Good)"/>), the same on the ground, crates, trucks and labels.</summary>
    private static Vector4 OreInk(Good g) => new(WarLook.Of(g), 1);
    /// <summary>The frame and plates: the panels' glass (interface.json style), a little more solid so the map's words read.</summary>
    private static readonly Vector4 Frame = UiStyle.Glass with { W = MathF.Max(UiStyle.Glass.W, UiStyle.Tip) }, Hairline = Bone with { W = UiStyle.EdgeAlpha };
    private static readonly int[] Measures = [100, 200, 500, 1000, 2000, 5000, 10000]; private readonly Vector2[] _ends = new Vector2[4];
    private float _viewWide; /* v0.3.3 (v033-playtest, review): the camera's view width, so the small map never shows less than the view */ private float _across = -1; /* v0.3.3 (v033-playtest, P4): metres the small map shows across, round the view (interface.json smallMap.across when the war opens; the wheel halves or doubles it) */ private Vector2 _look; private bool _open, _looking, _pan; private float _now, _metres = 60; private Vector2 _mid, _mouse, _pressed; private Vector2 _at, _size; private float _scale; private Vector2 _window = new(1700, 950);

    public string Name => "Map";
    public int Order => 20;

    private readonly bool _war;
    public WarMap(PlayContext c) => _war = c.War is not null;
    /// <summary>v0.2.1 (v021-bugui): the side the person plays. In a war played as the bugs "ours" is the Hive's (households, places, the Great Comb), the other side's are what the
    /// bugs know of the men (their buildings as last seen, their squads as the bugs saw them), the fields are those the bugs found, and each household with a Beadle has its small circle.</summary>
    private Side _me = Side.Humans; private bool Bugs => _me == Side.Bugs;
    private readonly NestNow[] _nests = new NestNow[2048]; private int _nestsN; private float _psy = 80;

    private Vector2 LittleAt => new(Edge, _window.Y - Little - OverStrip);
    private static bool In(Vector2 p, Vector2 at, Vector2 size) => p.X >= at.X && p.Y >= at.Y && p.X < at.X + size.X && p.Y < at.Y + size.Y;
    private Vector2 OnMap(Vector2 p) => _mid + (p - _at - _size / 2) * _scale;
    private Vector2 OnWindow(Vector2 map) => _at + _size / 2 + (map - _mid) / _scale;

    public void Update(PlayContext c, PlayInput input)
    {
        if (c.Sight is not { } s) return; Little = MathF.Max(120, Look.Size * (c.Prefs?.SmallMapShare ?? 1)); _layers = c.Prefs?.MapLayers ?? MapLayer.All; _now += input.Dt; _mouse = input.Mouse; if (!input.Ctrl && !input.Alt && !c.BarOpen && input.Take(c.Map["map"])) Open(c, s, !_open); if (_open && input.Pressed.Contains("Escape")) { input.Take("Escape"); _open = false; }
        if (c.ResearchOpen && !_open) return; // v0.1.8 (ui, item 13): the small map is hidden under the open research tree
        _look = c.At; _viewWide = c.Camera.ViewWidthMetres; Lay(s);
        if (input.LeftPressed) { _leftHere = _open || In(input.Mouse, _at, _size); _pressed = default; } else if (!input.LeftDown && !input.LeftReleased) _leftHere = false; // v0.3.10 (v0310-hand): whose the left button is until it comes up
        if (AskClick(c, input)) return; /* v0.3.10 (v0310-hand, WarMap.Asks.cs) */ if (Rtsui(c, input)) return; if (!input.LeftDown) _looking = false; if (!input.MiddleDown) _pan = false; var over = !input.OverPanel && In(input.Mouse, _at, _size); if (input.LeftReleased && _open && over && _pressed.X > 0 && Vector2.Distance(_pressed, input.Mouse) < 7) { c.Go(OnMap(input.Mouse), MathF.Min(c.Camera.ViewWidthMetres, 900)); _open = false; _pressed = default; input.LeftReleased = false; input.LeftDown = false; input.OverPanel = true; return; }
        if (!over && !_looking && !_pan && !(_open && !input.OverPanel)) return;
        if (_open)
        {
            // The map's own hand: the wheel goes nearer towards the cursor, a drag moves it, a click closes it and goes there.
            if (input.Wheel != 0 && over) { var hold = OnMap(input.Mouse); _metres = Math.Clamp(_metres * MathF.Pow(1.25f, -input.Wheel), 1.2f, (float)s.Half * 2 / _size.Y); _scale = _metres; _mid += hold - OnMap(input.Mouse); }
            if (input.LeftPressed && over) _pressed = input.Mouse; if (input.LeftDown && _pressed.X > 0 && input.MouseMoved != default && (_pan || Vector2.Distance(_pressed, input.Mouse) >= 7)) { _mid -= input.MouseMoved * _scale; _pan = true; } if (!input.LeftDown) _pressed = default;
            var room = Math.Max(0, (float)s.Half - _size.Y * _scale / 2); var wide = Math.Max(0, (float)s.Half - _size.X * _scale / 2); _mid = new Vector2(Math.Clamp(_mid.X, -wide, wide), Math.Clamp(_mid.Y, -room, room));
        }
        else { if (input.Wheel != 0 && over) _across = Span(input.Wheel > 0 ? _across / 2 : Shown(s) * 2, s); /* v0.3.3 (v033-playtest, P4): wheel up closer (to smallMap.nearest), down wider (to the whole planet) */ if (input.LeftPressed) _looking = true; if (_looking) { var to = OnMap(input.Mouse); var h = (float)s.Half; to = Vector2.Clamp(to, new(-h), new(h)); c.Jump(to, 0); } } // v0.1.1 (note 17): at once, ending a glide or following
        if (input.RightPressed && over) { var to = OnMap(input.Mouse); if (c.Send is { } send && send(to, input)) { _sent = to; _sentAt = _now; } }
        // Nothing here is meant for the ground behind it.
        input.LeftPressed = input.RightPressed = false; input.RightReleased = false; input.Wheel = 0; input.OverPanel = true;
        if (_leftHere) input.LeftReleased = input.LeftDown = false; // v0.3.10 (v0310-hand): a drag that began on the ground goes on over the map, as over a panel (Ui.Begin); taken away, the hands thought it was let go, and a strike being drawn flew
    }
    private bool _leftHere; private Vector2 _sent; private float _sentAt = -9;

    // ---- v0.1.2 (rtsui): B13 gap 16 (an armed order given with a left click on the map), gap 39 (the compass: it turns with the view; a click resets it), gap 41 (layers on the big map).
    private int _layers = MapLayer.All; private static readonly (int Bit, string Says)[] Layers = [(MapLayer.Ore, "Ore"), (MapLayer.Lines, "Lines"), (MapLayer.Ours, "Ours"), (MapLayer.Bugs, "Bugs")];
    private static readonly Vector2 LayerSize = new(62, 24);
    private bool Shows(int bit) => (_layers & bit) != 0;
    private Vector2 LayerAt(int k) => new(_at.X + _size.X - (Layers.Length - k) * (LayerSize.X + 6) - 8, _at.Y + 10);
    /// <summary>v0.3.2 (playtest, item 1): above the frame's top-right corner, outside the map, so every spot of the map takes a click (12: room for the "N" over it).</summary>
    private Vector2 CompassMid => new(_at.X + _size.X - CompassR, _at.Y - 3 - CompassR - InterfaceData.Now.Rts.CompassGap - 12);
    private bool OnCompassNow(PlayContext c, Vector2 p) => !_open && c.Direct == DirectView.None && Vector2.Distance(p, CompassMid) <= CompassR + 3;
    private string _resetKey = "", _resetTip = "";
    /// <summary>v0.3.2 (playtest, item 9): the compass's tip, the key read from the player's key map, made again only when that key changes.</summary>
    private string ResetTip(PlayContext c) { var k = c.Map["camera.reset"]; if (!ReferenceEquals(k, _resetKey)) { _resetKey = k; _resetTip = "Reset view\nKey: " + KeyMap.Shown(k); } return _resetTip; }
    private static float CompassR => MathF.Max(8, InterfaceData.Now.Rts.Compass / 2);

    /// <summary>The map's own buttons and an armed order's click. True when the input was used up here.</summary>
    private bool Rtsui(PlayContext c, PlayInput input)
    {
        if (!input.OverPanel && OnCompassNow(c, input.Mouse)) { if (input.LeftPressed) { c.Hand?.ResetView(); Eat(input); return true; } input.OverPanel = true; return false; } // v0.3.2 (playtest, item 1): outside the frame now, so asked first; the ground under it takes nothing
        if (input.OverPanel || !In(input.Mouse, _at, _size)) return false;
        if (_open && input.LeftPressed) for (var k = 0; k < Layers.Length; k++) if (In(input.Mouse, LayerAt(k), LayerSize)) { _layers ^= Layers[k].Bit; if (c.Prefs is { } p) c.Remember?.Invoke(p with { MapLayers = _layers }); Eat(input); return true; }
        if (input.LeftPressed && c.MapPoint is { } give && give(OnMap(input.Mouse))) { _sent = OnMap(input.Mouse); _sentAt = _now; if (_open && !input.Shift) _open = false; Eat(input); return true; } // v0.3.2 (playtest, item 2): the building panel's Meeting point tool takes a map click
        if (c.Armed && input.LeftPressed) { var to = OnMap(input.Mouse); if (c.Send is { } send && send(to, input)) { _sent = to; _sentAt = _now; } if (_open && !input.Shift) _open = false; Eat(input); return true; }
        return false;
    }
    private static void Eat(PlayInput input) { input.LeftPressed = input.RightPressed = false; input.LeftReleased = input.RightReleased = false; input.Wheel = 0; input.OverPanel = true; input.LeftDown = false; }

    private void Compass(PlayContext c, IUi ui)
    {
        var mid = CompassMid; var r = CompassR; ui.Box(mid - new Vector2(r), new Vector2(2 * r), new Vector4(0, 0, 0, 0.6f), r); Circle(ui, mid, r, Bone with { W = 0.5f }, 1.2f);
        var b = c.Camera.Backward; var f = new Vector2(-b.X, -b.Z); if (f.LengthSquared() > 1e-6f) { f = Vector2.Normalize(f); var side = new Vector2(-f.Y, f.X); ui.Line2(mid - f * r * 0.5f, mid + f * (r - 2), Palette.Bad, 2.4f); ui.Line2(mid + f * (r - 2), mid + f * (r - 6) + side * 3.5f, Palette.Bad, 2); ui.Line2(mid + f * (r - 2), mid + f * (r - 6) - side * 3.5f, Palette.Bad, 2); }
        ui.TextAt(mid + new Vector2(0, -r - 1), "N", Bone with { W = 0.8f }, 11, true); ui.Call("map.compass", mid - new Vector2(r), new Vector2(2 * r));
        c.Labels.Keep(mid - new Vector2(r + 2, r + 14), new Vector2(2 * r + 4, 2 * r + 16)); ui.Hint(mid - new Vector2(r), new Vector2(2 * r), ResetTip(c)); // v0.3.2 (playtest, items 1, 9): no label sits on it; its key on hover
    }

    private void LayerButtons(IUi ui)
    {
        for (var k = 0; k < Layers.Length; k++)
        {
            var at = LayerAt(k); var on = Shows(Layers[k].Bit); var says = Bugs ? Layers[k].Bit == MapLayer.Bugs ? BugUi.Word("count.men", "Men") : Layers[k].Bit == MapLayer.Lines ? BugUi.Word("map.roads", "Roads") : Layers[k].Says : Layers[k].Says; ui.Box(at, LayerSize, on ? new Vector4(0.10f, 0.09f, 0.08f, 0.95f) : Frame, UiStyle.Round); Edges(ui, at, LayerSize);
            ui.Box(at + new Vector2(6, 8), new Vector2(8, 8), on ? Bone : Dim, 2); ui.TextAt(at + new Vector2(19, 4), says, on ? Bone : Dim, 13); ui.Call("map.layer." + Layers[k].Says.ToLowerInvariant(), at, LayerSize);
        }
    }

    private void Open(PlayContext c, WarSight s, bool open) { _open = open; if (!open) return; _mid = Vector2.Zero; _metres = 1e9f; }

    private void Lay(WarSight s)
    {
        if (!_open) { _at = LittleAt; _size = new Vector2(Little); if (_across < 0) _across = Look.Across; var span = Shown(s); _scale = span / Little; var room = (float)s.Half - span / 2; _mid = room <= 0 ? default : Vector2.Clamp(_looking ? _mid : _look, new(-room), new(room)); return; } // v0.3.3 (v033-playtest, P4): a few km round the view, not the whole planet (the base was a dot under the view box)
        _at = new Vector2(20, 44); _size = _window - new Vector2(40, 142); _metres = MathF.Min(_metres, (float)s.Half * 2 / _size.Y); _scale = _metres;
    }

    /// <summary>v0.3.3 (v033-playtest, P4): the small map's span kept between smallMap.nearest and the whole planet.</summary>
    private static float Span(float across, WarSight s) { var all = 2 * (float)s.Half; return MathF.Min(MathF.Max(across, MathF.Min(Look.Nearest, all)), all); }
    /// <summary>v0.3.3 (v033-playtest, review): what the small map shows: its wheel's span, but never less than the camera's view width times smallMap.viewShare, so the view box stays in it when zoomed far out.</summary>
    private float Shown(WarSight s) => Span(MathF.Max(_across, _viewWide * Look.ViewShare), s);
    private float _spanFor = -1; private string _spanWords = "";
    /// <summary>v0.3.3 (v033-playtest, P4): how much the small map shows, under its frame at the left ("4 km", "500 m"); made only when it changes.</summary>
    private string SpanWords(WarSight s) { var span = Shown(s); if (span != _spanFor) { _spanFor = span; _spanWords = span >= 1000 ? FormattableString.Invariant($"{span / 1000:0.#} km") : FormattableString.Invariant($"{span:0} m"); } return _spanWords; }

    public void Draw(PlayContext c, IUi ui)
    {
        if (c.Direct != DirectView.None) { c.MapOpen = false; return; } // Build 5 (owner): first person hides the commander's map and panels; T back brings them
        c.MapOpen = _open; _window = ui.Size; if (c.Sight is not { } s || c.War is not { } war || c.ResearchOpen && !_open) return; _me = BugUi.Me(c); _viewWide = c.Camera.ViewWidthMetres; if (c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } dd }) _psy = dd.Hive.LinkPsybug; if (war.Tick - _asked >= 20) { Ask(war); Worked(s); Living(c); } Lay(s);
        if (_open) ui.Box(Vector2.Zero, ui.Size, new Vector4(0.002f, 0.002f, 0.0025f, 0.75f)); ui.Box(_at - new Vector2(3, 3), _size + new Vector2(6, 6), Frame, UiStyle.Round); Edges(ui, _at - new Vector2(3, 3), _size + new Vector2(6, 6)); var half = (float)s.Half; var a = OnMap(_at); var b = OnMap(_at + _size); ui.Land(_at, _size, new Vector4(a.X / half + 1, a.Y / half + 1, b.X / half + 1, b.Y / half + 1) / 2, 1);
        c.Labels.Keep(_at, _size); ui.Call("map.small", _at, _size); Things(c, ui, war, s, _open);
        if (_open) { if (Bugs) BugLegend(ui, war, s); else Legend(c, ui, war, s); LayerButtons(ui); } else { Compass(c, ui); var hint = _at + new Vector2(Little - 40, Little + 6); ui.TextAt(hint, "L: map", Bone with { W = 0.6f }, 12); c.Labels.Keep(hint, new Vector2(40, 16)); var spanAt = _at + new Vector2(0, Little + 6); ui.TextAt(spanAt, SpanWords(s), Bone with { W = 0.6f }, 12); c.Labels.Keep(spanAt, new Vector2(56, 16)); /* v0.3.3 (v033-playtest, P4): how much it shows */ } // v0.1.3 (playtest #26, #40): the hint under the frame, where no mark on the map can sit on it // v0.1.2 (rtsui): the compass, the layers
    }

    private void Ask(IWar war)
    {
        _asked = war.Tick; _tremorsN = war.CopyTremors(_tremors); _aideN = Bugs ? 0 : war.CopyAideLines(_aide); /* v0.2.1: the men's commander lines and supply lines are theirs, never on the bug player's map */ _patchesN = war.CopyPatches(_patches); _roadsN = war.CopyRoads(_roads); _linksN = war.CopyLinks(_links); _heardN = war is ISimView heard ? heard.CopyHeard(_heard) : 0; _linesN = Bugs ? 0 : war.CopyLines(_lines); _nestsN = Bugs && war is IBugWar bw ? bw.CopyNests(_nests) : 0; _ways.Clear(); for (var i = 0; i < _linesN; i++) { var n = war.CopyLineWay(_lines[i], _way); if (n < 2 && war.Building(_lines[i].From, out var f) && war.Building(_lines[i].To, out var t)) { _way[0] = new(f.X, f.Z); _way[1] = new(t.X, t.Z); n = 2; } if (n >= 2) _ways.Add((_way[..n], _lines[i])); }
    }

    /// <summary>v0.3.2 (playtest, item 3): which found fields have a standing mine of ours inside their ring (the bug player: a Dig of theirs), every second with the rest; a fixed array.</summary>
    private readonly bool[] _worked = new bool[Sim.PlanetMap.MostFields];
    private void Worked(WarSight s)
    {
        Array.Clear(_worked); foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != _me || b.Ruin || b.Built < 1 || b.Kind >= s.Kinds.Count || s.Kinds[b.Kind].Does != Purpose.Mine) continue;
            for (var i = 0; i < _patchesN && i < _worked.Length; i++) { ref readonly var p = ref _patches[i]; if (p.Found && (b.X - p.X) * (b.X - p.X) + (b.Z - p.Z) * (b.Z - p.Z) <= p.Radius * p.Radius) _worked[i] = true; }
        }
    }
    /// <summary>v0.3.2 (playtest, item 3; review): which of our groups still have a living man (wounded and asleep count), every second with the rest, so a squad lying down
    /// keeps its mark where its last able man stood; a fixed array, no garbage. Numbers past its end are drawn as before (by able men).</summary>
    private readonly bool[] _living = new bool[2048];
    private void Living(PlayContext c)
    {
        Array.Clear(_living); foreach (ref readonly var b in c.Battle.Bodies) if (b.Side == _me && b.Act is not Act.Dead && c.Battle.GroupOf(b.Id) is >= 0 and var g && g < _living.Length) _living[g] = true;
    }
    private bool Lives(in GroupInfo g) => g.Able > 0 || g.Number >= 0 && g.Number < _living.Length && _living[g.Number];
    /// <summary>v0.3.2 (playtest, item 3): our people on the map: squads a bright blue, guns steel grey (bone is the selected), vehicles larger.</summary>
    private static readonly Vector4 SquadInk = new(0.40f, 0.70f, 1.0f, 1), GunInk = new(0.62f, 0.66f, 0.70f, 1), MedicInk = new(0.95f, 0.95f, 0.92f, 1);

    private static Vector4 Ink(LineState s) => s switch { LineState.Moving => Green with { X = 0.45f, Y = 0.75f }, LineState.Waiting => Amber, LineState.Cut => Red, _ => Dim };

    /// <summary>Everything on it, in this order: ore, lines, what one sees now (v0.3.3: under the marks), buildings, bugs, our people, fights, the ship.</summary>
    private void Things(PlayContext c, IUi ui, IWar war, WarSight s, bool big)
    {
        var k = big ? 1.6f : 1f; var chosen = c.Chosen;
        FindShip(s, big, k); for (var i = 0; i < _patchesN; i++) if (!OnShip(i, big)) DrawField(ui, war, i, big, k); // v0.3.5 (v035-hand, review): the fields under the Ship mark are drawn once, over it, by FieldsOnShip
        // Roads that wheels have worn, square by square, where somebody has seen them.
        var cell = MathF.Max(1.2f, 64 / _scale); for (var i = 0; i < (Shows(MapLayer.Lines) ? _roadsN : 0); i++) { var r = _roads[i]; if (!s.SeenAt(r.X, r.Y)) continue; var q = OnWindow(r); if (Inside(q, cell)) ui.Box(q - new Vector2(cell / 2), new Vector2(cell), Road, 0); }
        if (Shows(MapLayer.Lines)) foreach (var (way, line) in _ways)
        {
            var ink = Ink(line.State); for (var i = 1; i < way.Length; i++) Stroke(ui, OnWindow(way[i - 1]), OnWindow(way[i]), ink with { W = line.State == LineState.Quiet ? 0.6f : 0.95f }, big ? 2.4f : 1.5f);
            if (line.State == LineState.Cut) { var q = OnWindow(new(line.X, line.Z)); if (Inside(q, 6)) { ui.Line2(q - new Vector2(5 * k), q + new Vector2(5 * k), Red, 3); ui.Line2(q + new Vector2(-5 * k, 5 * k), q + new Vector2(5 * k, -5 * k), Red, 3); } }
        }
        StripLines(c, ui, war, big, k); // v0.3.10 (v0310-hand, WarMap.Strip.cs)
        // v0.3.3 (v033-playtest, P4): what the camera sees is drawn under the marks, so the view box never hides the base under it.
        c.Corners(_corners, (float)s.Half * 4); { var (at, size) = (_at, _size); var h = (float)s.Half; var lo = Vector2.Max(at, OnWindow(new(-h))); var hi = Vector2.Min(at + size, OnWindow(new(h))); var ends = _ends; for (var i = 0; i < 4; i++) ends[i] = OnWindow(_corners[i]); (_at, _size) = (lo, hi - lo); for (var i = 0; i < 4; i++) Stroke(ui, ends[i], ends[(i + 1) & 3], new Vector4(0, 0, 0, 0.8f), ViewWidth(0) + (big ? 0.6f : 0)); for (var i = 0; i < 4; i++) Stroke(ui, ends[i], ends[(i + 1) & 3], ViewInk, ViewWidth(1) + (big ? 0.6f : 0)); (_at, _size) = (at, size); } // v0.1.1b (tutorial-run note 2): what the camera sees, bright white on a dark edge
        if (c.Camera.ViewWidthMetres / _scale < 14) { var q = OnWindow(c.At); if (Inside(q, 0)) Brackets(ui, q, 8 * k); } // too small to read: four white corners round it
        // v0.3.5 (v035-hand, review): on the big map our Ship goes first (pass 0), then the fields it covers over it, then every other building (pass 1) so a mine stays over its field, then the names (pass 2) so no field hides one.
        for (var pass = big ? 0 : 1; pass < 2; pass++)
        {
            foreach (ref readonly var b in s.Buildings)
            {
                if (!Mark(b, s, big, k, out var q, out var r)) continue; var kind = s.Kinds[b.Kind]; var ours = b.Side == _me; var main = kind.Does == Purpose.Headquarters; var ship = main && ours; if (big && (pass == 0) != ship) continue; /* v0.3.2 (playtest, item 3): their known places larger, red-rimmed */ /* v0.1.1 (note 18): least sizes, interface.json smallMap */
                if (ship) { var rim = Look.ShipRim; var ri = rim.Length >= 4 ? new Vector4(rim[0], rim[1], rim[2], rim[3]) : Bone; ui.Box(q - new Vector2(r + 2.6f), new Vector2(2 * r + 5.2f), ri, 3); } // v0.1.1 (note 18): the ship stands out: larger, a white rim
                ui.Box(q - new Vector2(r + 1.2f), new Vector2(2 * r + 2.4f), b.Number == c.ChosenBuilding ? Bone : ours ? new Vector4(0, 0, 0, 0.9f) : Red, 1); ui.Box(q - new Vector2(r), new Vector2(2 * r), b.Built < 1 ? Amber : ours ? main ? new Vector4(0.95f, 0.24f, 0.02f, 1) : new Vector4(0.75f, 0.55f, 0.35f, 1) : new Vector4(WarLook.Theirs, 1), main ? 2 : 0);
                if (!big && main && !ours) ui.TextAt(q + new Vector2(r + 4, -7), Bugs ? BugUi.Word("map.ship", "Ship") : "Hive", Palette.Theirs, 12); /* v0.3.2 (playtest, item 3): theirs, once seen */ /* v0.1.1b: the small map's ship word is written by ShipOnTop, inside the frame */
            }
            if (pass == 0) FieldsOnShip(ui, war, big, k); // v0.3.5 (v035-hand, C06): the found fields the Ship mark covers drawn over it (the small map does it in ShipOnTop)
        }
        if (big) foreach (ref readonly var b in s.Buildings)
        {
            if (!Mark(b, s, big, k, out var q, out var r)) continue; var kind = s.Kinds[b.Kind]; var ours = b.Side == _me; var main = kind.Does == Purpose.Headquarters;
            if (main || _scale < 6) ui.TextAt(q + new Vector2(r + 4, -8), Bugs && ours ? BugUi.Building(kind.Name, kind.Shown) : kind.Shown, ours ? Bone : Palette.Theirs, main ? 15 : 12);
        }
        // Where orbit saw the Hive at the landing, until one of ours has seen it itself. The tutorial's last step points here.
        var now = war.War; if (now.GuessR > 0 && !now.HiveFound) { var q = OnWindow(new(now.GuessX, now.GuessZ)); var r = MathF.Max(6, now.GuessR / _scale); var ink = Red with { W = 0.65f + 0.3f * MathF.Sin(_now * 3) }; Circle(ui, q, r, ink, big ? 2.6f : 1.8f); ui.Call("map.hive", q - new Vector2(r), new Vector2(2 * r)); if (big) ui.TextAt(q + new Vector2(-70, -r - 22), Bugs ? BugUi.Word("map.guess", "The ship is in here") : "The Hive is in here", ink with { W = 1 }, 15); }
        // The Hive's link, where our side knows of a tower that carries it.
        for (var i = 0; i < _linksN; i++) { var q = OnWindow(new(_links[i].X, _links[i].Z)); var r = _links[i].Reach / _scale; if (r > 2) Circle(ui, q, r, Link, big ? 2 : 1.2f); }
        for (var i = 0; i < _nestsN; i++) { if (_nests[i].Psybugs <= 0) continue; var q = OnWindow(new(_nests[i].X, _nests[i].Z)); var r = _psy / _scale; if (r > 2 && Inside(q, r)) Circle(ui, q, r, Beadle, big ? 1.6f : 1); } // v0.2.1: a household's Beadle circle
        // v0.1.1 (A6.5): what our Listening Posts hear: a small dot a group of bugs, a larger one for a colony or the Hive.
        for (var i = 0; i < (Shows(MapLayer.Bugs) ? _heardN : 0); i++) { ref readonly var d = ref _heard[i]; var q = OnWindow(new(d.X, d.Z)); var r = (d.Kind == 1 ? 3.6f : d.Kind == 2 ? 2.2f : 1.6f) * k; if (!Inside(q, r)) continue; ui.Box(q - new Vector2(r + 0.8f), new Vector2(2 * r + 1.6f), new Vector4(0, 0, 0, 0.8f), r + 0.8f); ui.Box(q - new Vector2(r), new Vector2(2 * r), (d.Kind == 2 ? Runner : Red) with { W = 0.9f }, r); } // v0.1.2 (bugs W1): a running Psybug, its own colour
        if (Shows(MapLayer.Bugs)) foreach (ref readonly var b in s.Bugs)
        {
            var q = OnWindow(new(b.X, b.Z)); if (!Inside(q, 4)) continue; var old = (war.Tick - b.Tick) / (float)ISimView.TicksPerSecond; var r = (b.Able > 60 ? 3.2f : 2.2f) * k; ui.Box(q - new Vector2(r), new Vector2(2 * r), b.Now ? Red : new Vector4(0.60f, 0.12f, 0.10f, Math.Clamp(1 - old / 1800, 0.3f, 0.75f)), r); if (big && !b.Now && _scale < 12) ui.TextAt(q + new Vector2(r + 3, -7), old < 90 ? $"{old:0} s ago" : $"{old / 60:0} min ago", Dim, 11);
        }
        // Build 4 (tunnels): where the ground shakes over a tunnel the bugs dig, as roughly as our side feels it: a shaking ring as wide as the mark is rough.
        for (var i = 0; i < (Shows(MapLayer.Bugs) ? _tremorsN : 0); i++) { ref readonly var t = ref _tremors[i]; var q = OnWindow(new(t.X, t.Z)); if (!Inside(q, 6)) continue; var r = MathF.Max(big ? 6 : 4, t.Radius / _scale); Tremble(ui, q, r, Shake with { W = 0.55f + 0.4f * t.Strength }, big ? 2.2f : 1.5f); }
        AideLines(ui, k); // the AI commander's lines, under our people
        RocketRings(c, ui, war, big, k); // v0.3.10 (v0310-bugs-touched, WarMap.Rockets.cs)
        FireLines(c, ui, war, k); CallRings(c, ui, war, k); // v0.3.2 (contract; WarMapV032.cs): v032-guns' fire marks, v032-orbit's calls on their way
        foreach (ref readonly var g in s.Groups)
        {
            if (g.Side != _me || !Lives(g) || !Shows(MapLayer.Ours)) continue; var q = OnWindow(new(g.X, g.Z)); if (!Inside(q, 4)) continue; var mine = chosen.Contains(g.Number); if (mine && Vector2.Distance(new(g.X, g.Z), new(g.ToX, g.ToZ)) > 20) Stroke(ui, q, OnWindow(new(g.ToX, g.ToZ)), Bone with { W = 0.7f }, 1.2f); var machine = g.Kind is GroupKind.Vehicle or GroupKind.Plough; var r = (machine ? Look.Vehicle : Look.Unit) * k; ui.Box(q - new Vector2(r + 1.4f), new Vector2(2 * r + 2.8f), new Vector4(0, 0, 0, 0.9f), 0); ui.Box(q - new Vector2(r), new Vector2(2 * r), mine ? Bone : g.Kind == GroupKind.Engineers ? Amber : g.Kind == GroupKind.Medics ? MedicInk : g.Kind is GroupKind.Howitzers or GroupKind.Mortars ? GunInk : SquadInk, 0); /* v0.3.2 (playtest, item 3): larger, brighter, every group of ours always */
        }
        foreach (ref readonly var f in s.Fights) { if (f.Heat < 8) continue; var q = OnWindow(new(f.X, f.Z)); if (!Inside(q, 8)) continue; var r = (5 + 2 * MathF.Sin(_now * 6)) * k; for (var i = 0; i < 4; i++) { var t = i * MathF.PI / 4; var d = new Vector2(MathF.Cos(t), MathF.Sin(t)) * r; ui.Line2(q - d, q + d, Amber, 1.6f); } }
        if (_now - _sentAt < 1) { var q = OnWindow(_sent); Circle(ui, q, (3 + 10 * (_now - _sentAt)) * k, Bone with { W = 1 - (_now - _sentAt) }, 2); }
        ShipOnTop(c, ui, war, s, big, k); // v0.1.1b (note 2): the ship's mark over everything else, its word inside the frame
    }

    private static readonly Vector4 ViewInk = new(1, 1, 1, 0.95f);
    /// <summary>One found field on the map: its dot on a rim (pale for dark or grey ore, v0.3.5 v035-hand C06: grey stone on grey land), a cross once empty, a ring when our mine is on it, and its name close up.</summary>
    private void DrawField(IUi ui, IWar war, int i, bool big, float k)
    {
        ref var p = ref _patches[i]; if (!p.Found || !Shows(MapLayer.Ore)) return; var q = OnWindow(new(p.X, p.Z)); var r = MathF.Max(big ? 5 : Look.Ore, p.Radius / _scale); if (!Inside(q, r)) return; var ink = OreInk(p.Good); ui.Box(q - new Vector2(r + 1), new Vector2(2 * r + 2), ink.X + ink.Y + ink.Z < 0.1f || IsGrey(ink) ? Bone with { W = 0.55f } : new Vector4(0, 0, 0, 0.8f), r + 1); /* coal is near black: a pale rim */ ui.Box(q - new Vector2(r), new Vector2(2 * r), ink, r); if (p.Left <= 0) ui.Line2(q - new Vector2(r), q + new Vector2(r), Bone, 1.2f); if (i < _worked.Length && _worked[i]) Circle(ui, q, r + 2.6f * k, Bone, 1.6f * k); /* v0.3.2 (playtest, item 3): our mine on it */
        if (big && _scale < 34) ui.TextAt(q + new Vector2(r + 4, -8), $"{war.NameOf(p.Good)} {Short(p.Left)}", Bone with { W = 0.9f }, 13);
    }
    /// <summary>v0.3.5 (v035-hand, C06): grey ore (stone): the three near each other and not near white.</summary>
    private static bool IsGrey(Vector4 c) => MathF.Abs(c.X - c.Y) < 0.08f && MathF.Abs(c.Y - c.Z) < 0.08f && MathF.Abs(c.X - c.Z) < 0.08f && c.X + c.Y + c.Z < 1.6f;
    /// <summary>v0.3.5 (v035-hand, C06): where our Ship mark is on the map this frame (its half-width with the rim; 0 when it isn't drawn).</summary>
    private Vector2 _shipAt; private float _shipHalf;
    /// <summary>v0.3.5 (v035-hand, review): a building's place and half-size on the map, as the buildings are drawn; false when it isn't drawn (a line, a ruin, unknown, its layer off, off the frame).</summary>
    private bool Mark(in BuildingNow b, WarSight s, bool big, float k, out Vector2 q, out float r)
    {
        q = default; r = 0; if (b.Kind >= s.Kinds.Count || b.Ruin) return false; var kind = s.Kinds[b.Kind]; if (kind.Does.IsLine()) return false; var ours = b.Side == _me; var main = kind.Does == Purpose.Headquarters;
        if (!b.Known || ours && !Shows(MapLayer.Ours) && !main || !ours && !Shows(MapLayer.Bugs) && !main) return false; q = OnWindow(new(b.X, b.Z)); if (!Inside(q, 4)) return false;
        r = main && ours ? Look.Ship * k : main ? 6 * k : (ours ? MathF.Max(2.3f, Look.Building) : Look.Nest) * k; if (big) r = MathF.Max(r, MathF.Min(40, kind.HalfWide / _scale)); return true;
    }
    /// <summary>v0.3.5 (v035-hand, review): finds our Ship mark before the fields are drawn, where it will be drawn: on the big map as the buildings draw it, on the small map as ShipOnTop does.</summary>
    private void FindShip(WarSight s, bool big, float k)
    {
        _shipHalf = 0; foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != _me || b.Ruin || b.Kind >= s.Kinds.Count || s.Kinds[b.Kind].Does != Purpose.Headquarters) continue;
            if (big) { if (Mark(b, s, true, k, out var q, out var r)) { _shipAt = q; _shipHalf = r + 2.6f; } } else { var q = OnWindow(new(b.X, b.Z)); if (Inside(q, 2)) { _shipAt = q; _shipHalf = Look.Ship * k + 2.6f; } }
            return;
        }
    }
    /// <summary>v0.3.5 (v035-hand, review): whether found field i touches our Ship mark this frame.</summary>
    private bool OnShip(int i, bool big)
    {
        if (_shipHalf <= 0) return false; ref readonly var p = ref _patches[i]; var q = OnWindow(new(p.X, p.Z)); var reach = _shipHalf + MathF.Max(big ? 5 : Look.Ore, p.Radius / _scale) + 1; return MathF.Abs(q.X - _shipAt.X) < reach && MathF.Abs(q.Y - _shipAt.Y) < reach;
    }
    /// <summary>v0.3.5 (v035-hand, C06): the Ship mark is drawn larger than life (interface.json smallMap.ship) and covered the starting fields round it, so the found fields that touch it
    /// are drawn again over it. Only those: every other building keeps its place over the fields (a mine is smaller than its field and would be hidden).</summary>
    private void FieldsOnShip(IUi ui, IWar war, bool big, float k)
    {
        if (_shipHalf <= 0) return;
        for (var i = 0; i < _patchesN; i++) if (OnShip(i, big)) DrawField(ui, war, i, big, k);
    }
    private static Vector4 OreRimInk => Look.OreRim is { Length: >= 4 } o ? new Vector4(o[0], o[1], o[2], o[3]) : Bone;
    /// <summary>v0.3.2 (playtest, item 3): the view box's dark edge (0) and white line (1), interface.json smallMap.view.</summary>
    private static float ViewWidth(int k) { var v = Look.View; return v.Length > k ? v[k] : k == 0 ? 4.6f : 2.4f; }
    /// <summary>v0.1.1b (note 2): four white corners, on a dark edge, round where the camera looks when its view is too small on the map to read as a shape.</summary>
    private void Brackets(IUi ui, Vector2 q, float r)
    {
        var arm = r * 0.55f; for (var pass = 0; pass < 2; pass++)
        {
            var ink = pass == 0 ? new Vector4(0, 0, 0, 0.8f) : ViewInk; var w = pass == 0 ? 3.6f : 1.8f;
            for (var i = 0; i < 4; i++) { var sx = (i & 1) == 0 ? -1 : 1; var sy = i < 2 ? -1 : 1; var corner = q + new Vector2(sx * r, sy * r); Stroke(ui, corner, corner - new Vector2(sx * arm, 0), ink, w); Stroke(ui, corner, corner - new Vector2(0, sy * arm), ink, w); }
        }
    }
    /// <summary>v0.1.1b (note 2): our ship drawn again last, so squads, roads and rings never hide it, and "Ship" written on whichever side of it stays inside the frame.</summary>
    private void ShipOnTop(PlayContext c, IUi ui, IWar war, WarSight s, bool big, float k)
    {
        if (big) return; foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != _me || b.Ruin || b.Kind >= s.Kinds.Count || s.Kinds[b.Kind].Does != Purpose.Headquarters) continue; var q = OnWindow(new(b.X, b.Z)); if (!Inside(q, 2)) return; var r = Look.Ship * k;
            var rim = Look.ShipRim; var ri = rim.Length >= 4 ? new Vector4(rim[0], rim[1], rim[2], rim[3]) : Bone; ui.Box(q - new Vector2(r + 2.6f), new Vector2(2 * r + 5.2f), ri, 3);
            ui.Box(q - new Vector2(r + 1.2f), new Vector2(2 * r + 2.4f), b.Number == c.ChosenBuilding ? Bone : new Vector4(0, 0, 0, 0.9f), 1); ui.Box(q - new Vector2(r), new Vector2(2 * r), new Vector4(0.95f, 0.24f, 0.02f, 1), 2);
            FieldsOnShip(ui, war, big, k); // v0.3.5 (v035-hand, C06): the fields it covers drawn over it (found by FindShip; skipped by the first pass), its word still last
            var name = Bugs ? BugUi.Word("map.home", "Great Comb") : "Ship"; var wide = Bugs && ui is Ui mu ? mu.Measure(name, 12) : 28; // v0.2.1: the player's own headquarters
            var word = new Vector2(q.X + r + 5, q.Y - 7); if (word.X + wide + 2 > _at.X + _size.X) word.X = q.X - r - 5 - wide; if (word.Y < _at.Y + 2) word.Y = q.Y + r + 3;
            ui.TextAt(word, name, Bone, 12); return; // v0.3.2 (playtest, item 1): the compass is outside the frame now, so the word can't meet it
        }
    }
    private static SmallMapLook Look => InterfaceData.Now.SmallMap;
    private static string Short(int n) => n >= 10000 ? $"{n / 1000}k" : n >= 1000 ? $"{n / 1000f:0.0}k" : n.ToString();

    private void Legend(PlayContext c, IUi ui, IWar war, WarSight s)
    {
        var at = _at + new Vector2(12, 12); ui.Box(at, new Vector2(262, 510), Frame, UiStyle.Round); Edges(ui, at, new Vector2(262, 510)); /* v0.3.5 (v035-hand, C06): 470 to 490 for the stone line */ at += new Vector2(12, 8); ui.TextAt(at, "The map", Bone, 18); at.Y += 28; void Line(Vector4 ink, string words, bool line = false, float round = 0, float box = 10, bool ring = false, bool rim = false) { if (rim) ui.Box(at + new Vector2(7 - box / 2, 7 - box / 2), new Vector2(box + 2), OreRimInk, round + 1); /* v0.3.5 (v035-hand, C06): a pale rim, so the coal mark shows */ if (line) ui.Line2(at + new Vector2(0, 8), at + new Vector2(16, 8), ink, 3); else if (ring) Circle(ui, at + new Vector2(8, 8), 6, ink, 1.6f); else ui.Box(at + new Vector2(8 - box / 2, 8 - box / 2), new Vector2(box), ink, round); ui.TextAt(at + new Vector2(25, 0), words, Bone, 13); at.Y += 19; }
        foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Stone]) Line(OreInk(g), $"{war.NameOf(g)} in the ground", false, 5, rim: true); /* v0.3.5 (v035-hand, C06): stone named */ Line(Bone, "Our mine on it", ring: true); at.Y += 4; Line(Ink(LineState.Moving), "Supply on its way", true); Line(Ink(LineState.Waiting), "Supply held up", true); Line(Ink(LineState.Cut), "Cut", true); Line(Ink(LineState.Quiet), "Nothing to bring", true); Line(Road, "Road"); Line(Link, "Hive link reach", true); Line(Red, "The Hive is in this circle", true); at.Y += 4;
        Line(SquadInk, "Our squads"); Line(SquadInk, "Our vehicles", box: 13); Line(GunInk, "Our guns"); Line(Amber, "Engineers and building sites"); Line(MedicInk, "Medic teams"); Line(new Vector4(0.75f, 0.55f, 0.35f, 1), "Our buildings"); Line(Shake, "Bugs digging below", true); Line(new Vector4(WarLook.Theirs, 1), "Bug places, as last seen"); Line(Red, "Bugs in sight", false, 5); Line(new Vector4(0.60f, 0.12f, 0.10f, 0.7f), "Bugs, as last seen", false, 5); Line(Red with { W = 0.9f }, "Heard: bugs, a colony", false, 5); at.Y += 4; ui.TextAt(at, $"Dark: unexplored", Dim, 12);
        // A measure in round figures, and what lies under the cursor.
        var metres = 10000; foreach (var m0 in Measures) if (m0 / _scale > 90) { metres = m0; break; } var foot = _at + new Vector2(_size.X - metres / _scale - 24, _size.Y - 22); ui.Box(foot - new Vector2(10, 22), new Vector2(metres / _scale + 20, 36), Frame, UiStyle.Round); ui.Line2(foot, foot + new Vector2(metres / _scale, 0), Bone, 3); ui.TextAt(foot + new Vector2(0, -19), metres >= 1000 ? $"{metres / 1000} km" : $"{metres} m", Bone, 13);
        var help = Help(c); var wide = help.Length * 6.9f + 20; var h = new Vector2(_at.X + (_size.X - wide) / 2, _at.Y + _size.Y - 32); ui.Box(h, new Vector2(wide, 24), Frame, UiStyle.Round); ui.TextAt(h + new Vector2(10, 4), help, Dim, 13);
        if (!In(_mouse, _at, _size)) return; var m = OnMap(_mouse); var words = Under(war, s, m); if (words == "") return; var w = words.Length * 7.1f + 18; var p = _mouse + new Vector2(16, 14); if (p.X + w > _window.X) p.X -= w + 30; ui.Box(p, new Vector2(w, 24), Frame, UiStyle.Round); Edges(ui, p, new Vector2(w, 24)); ui.TextAt(p + new Vector2(9, 3), words, Bone, 14);
    }

    private string _helpKey = "", _help = "";
    /// <summary>v0.3.2 (playtest, item 2): the open map's help line with the player's own attack-move key (R with the W A S D camera), made again only when that key changes.</summary>
    private string Help(PlayContext c) { var k = c.Map["attack"]; if (!ReferenceEquals(k, _helpKey)) { _helpKey = k; _help = $"Click: go there    Right click: send selected    {KeyMap.Shown(k)} then click: attack-move    Shift: queue    Wheel, drag: move    L or Esc: close"; } return _help; }

    private static readonly Vector4 Beadle = new(0.86f, 0.70f, 0.30f, 0.8f);
    /// <summary>v0.2.1 (v021-bugui): the map's key in a war played as the bugs, in the bugs' words.</summary>
    private void BugLegend(IUi ui, IWar war, WarSight s)
    {
        var at = _at + new Vector2(12, 12); ui.Box(at, new Vector2(262, 330), Frame, UiStyle.Round); Edges(ui, at, new Vector2(262, 330)); at += new Vector2(12, 8); ui.TextAt(at, BugUi.Word("map.title", "The land"), Bone, 18); at.Y += 28;
        void Line(Vector4 ink, string words, bool line = false, float round = 0, bool rim = false) { if (rim) ui.Box(at + new Vector2(2, 2), new Vector2(12, 12), OreRimInk, round + 1); /* v0.3.5 (v035-hand, C06): a pale rim, so the coal mark shows */ if (line) ui.Line2(at + new Vector2(0, 8), at + new Vector2(16, 8), ink, 3); else ui.Box(at + new Vector2(3, 3), new Vector2(10, 10), ink, round); ui.TextAt(at + new Vector2(25, 0), words, Bone, 13); at.Y += 19; }
        foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Stone]) Line(OreInk(g), BugUi.Good(war, g), false, 5, rim: true); at.Y += 4; // v0.3.5 (v035-hand, C06): stone named
        Line(Link, BugUi.Word("map.link", "The link"), true); Line(Beadle, BugUi.Word("map.beadle", "A Beadle's circle"), true); Line(Red, BugUi.Word("map.guess", "The ship is in here"), true); at.Y += 4;
        Line(SquadInk, BugUi.Word("count.nests", "Households")); Line(new Vector4(0.75f, 0.55f, 0.35f, 1), BugUi.Word("map.places", "Our places")); Line(Shake, BugUi.Word("map.tunnel", "Our tunnel"), true);
        Line(Red, BugUi.Word("map.men", "Men in sight"), false, 5); Line(new Vector4(0.60f, 0.12f, 0.10f, 0.7f), BugUi.Word("map.menseen", "Men, as last seen"), false, 5); Line(new Vector4(WarLook.Theirs, 1), BugUi.Word("map.theirs", "What the men built"), false); at.Y += 4;
        ui.TextAt(at, BugUi.Word("map.dark", "Dark: unexplored"), Dim, 12);
        var help = "Click: go there    Right click: send selected    Wheel, drag: move    L or Esc: close"; var wide = help.Length * 6.9f + 20; var h = new Vector2(_at.X + (_size.X - wide) / 2, _at.Y + _size.Y - 32); ui.Box(h, new Vector2(wide, 24), Frame, UiStyle.Round); ui.TextAt(h + new Vector2(10, 4), help, Dim, 13);
        Foot(ui, war, s);
    }

    /// <summary>A measure in round figures, and what lies under the cursor (as the humans' key ends).</summary>
    private void Foot(IUi ui, IWar war, WarSight s)
    {
        var metres = 10000; foreach (var m0 in Measures) if (m0 / _scale > 90) { metres = m0; break; } var foot = _at + new Vector2(_size.X - metres / _scale - 24, _size.Y - 22); ui.Box(foot - new Vector2(10, 22), new Vector2(metres / _scale + 20, 36), Frame, UiStyle.Round); ui.Line2(foot, foot + new Vector2(metres / _scale, 0), Bone, 3); ui.TextAt(foot + new Vector2(0, -19), metres >= 1000 ? $"{metres / 1000} km" : $"{metres} m", Bone, 13);
        if (!In(_mouse, _at, _size)) return; var m = OnMap(_mouse); var words = Under(war, s, m); if (words == "") return; var w = words.Length * 7.1f + 18; var p = _mouse + new Vector2(16, 14); if (p.X + w > _window.X) p.X -= w + 30; ui.Box(p, new Vector2(w, 24), Frame, UiStyle.Round); Edges(ui, p, new Vector2(w, 24)); ui.TextAt(p + new Vector2(9, 3), words, Bone, 14);
    }

    // ---- The AI commander's lines (Build 3, item 21; track aide): L0, L1... dashed while planned or being dug, solid once dug, faint once left; an arrow the way it goes.
    private readonly AideLineNow[] _aide = new AideLineNow[128]; private int _aideN; /* Build 5: its 48 Advance lines, then up to 64 base works (numbered 64 on) */ private static readonly Vector4 AideInk = new(0.3f, 0.78f, 0.86f, 1);
    internal static readonly string[] LineNames = Enumerable.Range(0, 64).Select(n => "L" + n).ToArray();

    private void AideLines(IUi ui, float k)
    {
        for (var i = 0; i < _aideN; i++)
        {
            ref var l = ref _aide[i]; Vector2 a = OnWindow(new(l.AX, l.AZ)), b = OnWindow(new(l.BX, l.BZ)); var ink = l.State == 4 ? AideInk with { W = 0.35f } : AideInk; var width = (l.State == 3 ? 3 : 2) * k * (l.Part is AideLinePart.Support or AideLinePart.Communication ? 0.6f : 1); // the base line's support and communication trenches thinner
            if (l.State >= 2) Stroke(ui, a, b, ink, width); else { var n = Math.Max(1, (int)(Vector2.Distance(a, b) / 5)); for (var d = 0; d < n; d += 2) Stroke(ui, Vector2.Lerp(a, b, d / (float)n), Vector2.Lerp(a, b, (d + 1) / (float)n), ink, width); }
            var mid = (a + b) / 2; if (l.Number < 64 && Inside(mid, 8)) ui.TextAt(mid + new Vector2(5, -14), LineNames[Math.Min(l.Number, 63)], ink, 12); // base works have no L number
        }
        var lastAt = -1; for (var i = 0; i < _aideN; i++) if (_aide[i].Number < 64) lastAt = i; if (lastAt < 0) return; ref var last = ref _aide[lastAt]; /* the arrow: the way its Advance goes */ var along = new Vector2(last.BX - last.AX, last.BZ - last.AZ); if (along.LengthSquared() < 1) return; along = Vector2.Normalize(along);
        var face = new Vector2(-along.Y, along.X); var from = OnWindow(new((last.AX + last.BX) / 2, (last.AZ + last.BZ) / 2)); var tip = OnWindow(new Vector2((last.AX + last.BX) / 2, (last.AZ + last.BZ) / 2) + face * 1) - from; if (tip.LengthSquared() < 1e-6f) return; tip = Vector2.Normalize(tip) * 18 * k;
        Stroke(ui, from, from + tip, AideInk, 2.5f * k); var side = new Vector2(-tip.Y, tip.X) * 0.35f; Stroke(ui, from + tip, from + tip * 0.6f + side, AideInk, 2.5f * k); Stroke(ui, from + tip, from + tip * 0.6f - side, AideInk, 2.5f * k);
    }

    private string Under(IWar war, WarSight s, Vector2 m)
    {
        var reach = 9 * _scale; foreach (ref readonly var b in s.Buildings) if (Vector2.Distance(new(b.X, b.Z), m) < reach && b.Kind < s.Kinds.Count && !b.Ruin && b.Known && !s.Kinds[b.Kind].Does.IsLine()) return $"{(Bugs && b.Side == _me ? BugUi.Building(s.Kinds[b.Kind].Name, s.Kinds[b.Kind].Shown) : s.Kinds[b.Kind].Shown)}{(b.Built < 1 ? $", {(Bugs ? "growing" : "being built")}: {WarBar.Done(b.Built)}%" : b.Why != "" ? ". " + b.Why : "")}";
        if (StripWords(war, m) is { } strip) return strip; // v0.3.10 (v0310-hand)
        for (var i = 0; i < _tremorsN; i++) if (Vector2.Distance(new(_tremors[i].X, _tremors[i].Z), m) < MathF.Max(reach, _tremors[i].Radius)) return Bugs ? BugUi.Word("map.tunnel", "Our tunnel") : _tremors[i].Strength >= 1 ? "Digging heard underground" : "Bugs digging below";
        for (var i = 0; i < _heardN; i++) if (Vector2.Distance(new(_heard[i].X, _heard[i].Z), m) < reach) return _heard[i].Kind == 1 ? "Heard: a colony" : _heard[i].Kind == 2 ? "Heard: a Psybug" : "Heard: bugs";
        var now = war.War; if (now.GuessR > 0 && !now.HiveFound && Vector2.Distance(new(now.GuessX, now.GuessZ), m) < now.GuessR) return Bugs ? BugUi.Word("map.guessunder", "The ship is somewhere in this circle") : "The Hive is somewhere in this circle";
        for (var i = 0; i < _patchesN; i++) if (_patches[i].Found && Vector2.Distance(new(_patches[i].X, _patches[i].Z), m) < MathF.Max(reach, _patches[i].Radius)) return WarLabels.OreWords(war.NameOf(_patches[i].Good), _patches[i].Good, _patches[i].Left, _patches[i].Full);
        foreach (var (way, line) in _ways) if (line.Why != "") for (var i = 1; i < way.Length; i++) { var ab = way[i] - way[i - 1]; var t = Math.Clamp(Vector2.Dot(m - way[i - 1], ab) / MathF.Max(1, ab.LengthSquared()), 0, 1); if (Vector2.Distance(way[i - 1] + ab * t, m) < reach * 0.6f) return line.Why; } return "";
    }

    /// <summary>The panels' hairline round a plate.</summary>
    private static void Edges(IUi ui, Vector2 at, Vector2 size) { var e = UiStyle.Edge; ui.Box(at, new Vector2(size.X, e), Hairline); ui.Box(at + new Vector2(0, size.Y - e), new Vector2(size.X, e), Hairline); ui.Box(at, new Vector2(e, size.Y), Hairline); ui.Box(at + new Vector2(size.X - e, 0), new Vector2(e, size.Y), Hairline); }

    // ---- Nothing is drawn outside its frame.

    private bool Inside(Vector2 q, float r) => q.X > _at.X + r && q.Y > _at.Y + r && q.X < _at.X + _size.X - r && q.Y < _at.Y + _size.Y - r;
    /// <summary>A ring that shakes: its edge jitters in and out a little, faster than the eye follows, so it reads as trembling ground.</summary>
    private void Tremble(IUi ui, Vector2 q, float r, Vector4 ink, float width) { const int n = 20; for (var i = 0; i < n; i++) { float a = i * MathF.Tau / n, b = (i + 1) * MathF.Tau / n, ra = r * (1 + 0.18f * MathF.Sin(_now * 23 + i * 2.1f)), rb = r * (1 + 0.18f * MathF.Sin(_now * 23 + (i + 1) * 2.1f)); Stroke(ui, q + ra * new Vector2(MathF.Cos(a), MathF.Sin(a)), q + rb * new Vector2(MathF.Cos(b), MathF.Sin(b)), ink, width); } }
    private void Circle(IUi ui, Vector2 q, float r, Vector4 ink, float width) { const int n = 24; for (var i = 0; i < n; i++) { float a = i * MathF.Tau / n, b = (i + 1) * MathF.Tau / n; Stroke(ui, q + r * new Vector2(MathF.Cos(a), MathF.Sin(a)), q + r * new Vector2(MathF.Cos(b), MathF.Sin(b)), ink, width); } }
    private void Stroke(IUi ui, Vector2 a, Vector2 b, Vector4 ink, float width)
    {
        float from = 0, to = 1; var d = b - a; if (!Cut(-d.X, a.X - _at.X) || !Cut(d.X, _at.X + _size.X - a.X) || !Cut(-d.Y, a.Y - _at.Y) || !Cut(d.Y, _at.Y + _size.Y - a.Y)) return; ui.Line2(a + d * from, a + d * to, ink, width);
        bool Cut(float p, float q) { if (p == 0) return q >= 0; var t = q / p; if (p < 0) { if (t > to) return false; from = MathF.Max(from, t); } else { if (t < from) return false; to = MathF.Min(to, t); } return true; }
    }
    public void Dispose() { }
}
