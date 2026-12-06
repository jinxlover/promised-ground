using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// The orders of docs/CONTROLS.md on their keys: move, attack-move, stop, hold, hold fire, patrol, fall back, face, follow, Shift for "next", formations, the idle keys and Tab.
// Ghosts: the rules answer where every man would stand (ICommanded.CopyPosts), the picture draws that, and the order sends exactly those places (OrderKind.Post for each man, then the order).
// The right button acts when it is let go. Before the war has begun an order that would begin it needs the button held for one second.
public sealed partial class Commands
{
    private readonly Order[] _plan = new Order[256]; private int _planN; private readonly PostGuess[] _ghosts = new PostGuess[4096]; private int _ghostN; private readonly Order[] _queue = new Order[8];
    /// <summary>The formation chosen with the buttons or Z X C V; null: Auto (the game picks; a line).</summary>
    private Formation? _shape; private Formation ShapeNow => _shape ?? Formation.Line;
    private bool _begun = true, _then, _points, _swallow, _faceMode; private OrderKind _armedKind; private Vector2 _rPress; private Vector2? _rAt, _holdAt; private float _rHeld, _pointYaw; private int _rBug = -1, _rFollow = -1;
    private string? _tapDeed, _tapKey; private float _tapAt; private const float Tap = 0.3f, GhostAfter = 0.2f, DragPixels = 8;
    private readonly List<int> _tabAll = []; private int _tabTurn, _idleTurn, _chosenWas = -1;

    /// <summary>For the hidden window's scripts: what the hands are doing, and how many ghosts are shown.</summary>
    public string HandNow => _hand.ToString(); public int GhostCount => _ghostN;
    /// <summary>The strip as last laid out: cells, columns, rows, one cell's size and where it begins.</summary>
    public (int Cells, int Cols, int Rows, Vector2 Cell, Vector2 At) StripShape => (_cells, _cols, _rows, _cell, _stripAt);

    /// <summary>Classic layout: A and S count only when tapped; held longer they do nothing (they move the view for those used to WASD).</summary>
    private static bool Tapped(KeyMap m, string deed) => !m.Wasd && m[deed] is "A" or "S";
    private void Taps(PlayContext c, PlayInput input)
    {
        if (_tapDeed is null || input.Held.Contains(_tapKey!)) { if (_tapDeed is not null && _now - _tapAt > Tap) _tapDeed = null; return; }
        var deed = _tapDeed; _tapDeed = null; if (_now - _tapAt <= Tap && !input.Ctrl && !input.Alt && !c.BarOpen) Do(c, deed, input.Shift);
    }

    /// <summary>An order key or button.</summary>
    private void Do(PlayContext c, string deed, bool then)
    {
        if (_chosen.Count == 0) { Say("Nobody is selected. Click a soldier or drag a box first"); return; } if (!Loose(c)) return; // loose men split off as a new squad first (item 24)
        switch (deed)
        {
            case "move" or "attack" or "patrol": if (!HasWalkers()) { Say("Guns stay where they are"); return; } _hand = Hand.Move; _armedKind = deed == "move" ? OrderKind.Move : deed == "attack" ? OrderKind.Attack : OrderKind.Patrol; _then = then; _saidUntil = 0; return;
            case "stop": All(c, OrderKind.Stop); _planN = _ghostN = 0; break;
            case "hold": All(c, OrderKind.Hold, then); break;
            case "back": if (!HasWalkers()) { Say("Guns stay where they are"); return; } All(c, OrderKind.Back, then); break;
            case "holdfire":
            {
                var all = true; foreach (var k in _chosen) if (Find(k) is >= 0 and var i && !Guns(_g[i]) && !_g[i].HoldsFire) all = false; // some hold and some don't: on for all. Only a second press turns it off
                foreach (var k in _chosen) if (Find(k) is >= 0 and var i && !Guns(_g[i])) Give(c, new Order(OrderKind.HoldFire, k, What: all ? 0 : 1)); Say(all ? "Hold fire: off. They shoot at any bug in range" : $"Hold fire: on. They shoot only when attacked. {KeyMap.Shown(c.Map["holdfire"])} again: off"); break;
            }
        }
        c.Deeds.Did("order " + deed);
    }

    /// <summary>Z X C V or a button: the formation for the next order. The lit one again: Auto. Troops standing in the open change at once.</summary>
    private void Form(PlayContext c, Formation? shape)
    {
        if (!Loose(c)) return; _shape = shape == _shape ? null : shape; c.Deeds.Did("formation " + (_shape is { } f ? f.ToString().ToLowerInvariant() : "auto")); Say(_shape is { } s ? $"Formation: {s.ToString().ToLowerInvariant()}" : "Formation: Auto");
        if (_hand is Hand.Right or Hand.Armed or Hand.Hold) return; _planN = 0;
        foreach (var k in _chosen) if (Find(k) is >= 0 and var i && _g[i].Kind is GroupKind.Squad or GroupKind.Engineers && _g[i].Doing is "Holding" or "Firing" && _planN < _plan.Length) _plan[_planN++] = new Order(OrderKind.Move, k, _g[i].X, _g[i].Z, Shape: ShapeNow);
        if (_planN > 0) { Ghosts(c); SendPlan(c, quiet: true); }
    }

    /// <summary>Comma and full stop: the next idle squad, or Engineers, selected and looked at.</summary>
    private void Idle(PlayContext c, bool engineers)
    {
        var found = -1; for (var t = 0; t < _n && found < 0; t++) { var i = (_idleTurn + 1 + t) % Math.Max(1, _n); ref var g = ref _g[i]; if (g.Side == Side.Humans && g.Able > 0 && (engineers ? g.Kind == GroupKind.Engineers : g.Kind is GroupKind.Squad or GroupKind.Vehicle) && g.Doing is "Holding" or "Ready" && g.Queued == 0) found = i; }
        if (found < 0) { Say(engineers ? "No Engineers are idle" : "No squad is idle"); return; } _idleTurn = found; _chosen.Clear(); _chosen.Add(_g[found].Number); _seek = true; c.ChosenBuilding = -1; GoSee(c); c.Deeds.Did(engineers ? "idle engineers" : "idle squad");
    }

    /// <summary>Tab: of a mixed selection, only the next kind; again: the kind after that.</summary>
    private void NextKind(PlayContext c)
    {
        if (_chosen.Count == 0) return; var same = _tabAll.Count > 0; foreach (var k in _chosen) same &= _tabAll.Contains(k); if (!same) { _tabAll.Clear(); _tabAll.AddRange(_chosen); _tabTurn = -1; }
        Span<bool> has = stackalloc bool[8]; var kinds = 0; foreach (var k in _tabAll) if (Find(k) is >= 0 and var i && !has[(int)_g[i].Kind]) { has[(int)_g[i].Kind] = true; kinds++; } if (kinds < 2) { Say("Only one kind is selected"); return; }
        for (var t = 1; t <= 8; t++) { var kind = (_tabTurn + t) % 8; if (!has[kind]) continue; _tabTurn = kind; _chosen.Clear(); foreach (var k in _tabAll) if (Find(k) is >= 0 and var i && (int)_g[i].Kind == kind) _chosen.Add(k); _seek = true; break; } // the squad bar slides to what the key picked (item 10)
        c.Deeds.Did("next kind");
    }

    /// <summary>Who is selected now, for the tutorial: "select squad", "select engineers", "select guns", "select vehicle".</summary>
    private void Selected(PlayContext c)
    {
        var h = _chosen.Count; foreach (var k in _chosen) h = h * 31 + k; if (h == _chosenWas) return; _chosenWas = h; if (_chosen.Count == 0) return; bool squad = false, eng = false, guns = false, car = false;
        foreach (var k in _chosen) if (Find(k) is >= 0 and var i) switch (_g[i].Kind) { case GroupKind.Squad: squad = true; break; case GroupKind.Engineers: eng = true; break; case GroupKind.Vehicle: car = true; break; case GroupKind.Howitzers or GroupKind.Mortars: guns = true; break; }
        if (squad) c.Deeds.Did("select squad"); if (eng) c.Deeds.Did("select engineers"); if (guns) c.Deeds.Did("select guns"); if (car) c.Deeds.Did("select vehicle");
    }

    // ---- M, A, P: then a click, or a drag for a line

    private void ArmedPress(PlayContext c, PlayInput input)
    {
        if (input.RightPressed) { _hand = Hand.Free; Take(input); return; } if (!input.LeftPressed || input.OverPanel) return;
        // A armed, a click on our own squad or building: that is selected and the aim dropped.
        if (_armedKind == OrderKind.Attack && Under(c, input.Mouse, out _) is >= 0 and var own && !_chosen.Contains(own)) { _hand = Hand.Free; _chosen.Clear(); _chosen.Add(own); Take(input); return; }
        _press = input.Mouse; _holdAt = _at; _held = 0; _swallow = false; _hand = Hand.Armed; input.LeftPressed = false; if (input.LeftReleased) ArmedHeld(c, input);
    }

    private void ArmedHeld(PlayContext c, PlayInput input)
    {
        if (_armedKind == OrderKind.FireMission) { if (input.LeftDown && !input.LeftReleased) return; Take(input); _hand = Hand.Free; if (_holdAt is { } f) SendFireMission(c, f, Vector2.Distance(_press, input.Mouse) >= DragPixels && _at is { } t ? t : f); return; } // the Sower: a spot, or a line to walk the salvo
        _held += input.Dt; var drag = Vector2.Distance(_press, input.Mouse) >= DragPixels && _armedKind != OrderKind.Patrol; var wait = NeedsHold(_armedKind);
        if (drag && _holdAt is { } a && _at is { } b) LinePlan(c, _armedKind, a, b, _press, input.Mouse, _then);
        else if (!drag && wait && !_swallow && _held >= HoldSeconds && _holdAt is { } p) { PointOrder(c, _armedKind, p, _then); _swallow = true; return; } // sent at once; the button's release is swallowed below
        if (input.LeftDown && !input.LeftReleased) return; Take(input); if (_swallow) { _swallow = false; _hand = Hand.Free; return; }
        if (drag) { if (wait && _planN > 0) { _hand = Hand.Hold; _held = 0; Say("Now hold the left button on the line for one second: this starts the war"); return; } SendPlan(c); _hand = Hand.Free; return; }
        if (wait) { _hand = Hand.Move; Say("Hold the button for one second: this order starts the war"); return; }
        if (_holdAt is { } at) PointOrder(c, _armedKind, at, _then); _hand = Hand.Free;
    }

    /// <summary>After a drag before the war: the left button held on the line for one second sends it.</summary>
    private void HoldOn(PlayContext c, PlayInput input)
    {
        if (input.RightPressed) { _hand = Hand.Free; _planN = _ghostN = 0; Take(input); return; } if (input.LeftPressed) { _held = 0; input.LeftPressed = false; }
        if (!input.LeftDown) { _held = 0; return; } _held += input.Dt; if (_held >= HoldSeconds) { SendPlan(c); _hand = Hand.Free; _swallow = false; Take(input); }
    }

    /// <summary>Before the war has begun (the rules say so), an order that would begin it waits for a hold of one second, unless that was switched off.</summary>
    private bool NeedsHold(OrderKind kind) => !_begun && _map.HoldToStart && kind == OrderKind.Attack;

    private void PointOrder(PlayContext c, OrderKind kind, Vector2 to, bool then)
    {
        var bug = kind == OrderKind.Attack ? BugAt(c, _press) : -1; if (bug >= 0) to = BodyAt(c, bug) ?? to; Go(c, kind, to, bug, then);
    }

    // ---- The right button: acts when let go

    private void RightDown(PlayContext c, PlayInput input)
    {
        // What the button does was decided once this frame (Hover, CommandsIntent.cs), so the badge by the pointer never says one thing while the click does another.
        var again = _now - _rightAt < ForceWindow(c); _rightAt = _now; if (!Loose(c)) return; _force = again; // item 24: loose men split off now; a double right-click forces the order, the new squad's if they were just split (0.35 s)
        if (_menN == 0 && _now - _splitAt < ForceWindow(c)) Hover(c, input.Mouse, true); // the new squad is in hand: what the click does is asked again
        _rPress = input.Mouse; _rAt = _at; _rHeld = 0; _then = input.Shift; _swallow = false; _planN = _ghostN = 0; _points = false;
        _rBug = _want == Want.Attack ? _wantBug : -1; _faceMode = _want == Want.Face; _rFollow = _want == Want.Follow ? _wantUnder : -1; _rEnter = _want == Want.Enter; _rWant = _want is Want.Mend or Want.Repair or Want.Wrench or Want.Clear ? _want : Want.None; _rMend = _wantHouse; _rBody = _wantBody; _rWantAt = _wantAt; /* Build 5 (C5): the intent, as decided now */
        if (_want != Want.None && (_rBug >= 0 || _faceMode || _rFollow >= 0 || _rAt is not null)) _hand = Hand.Right;
    }

    private void RightHeld(PlayContext c, PlayInput input)
    {
        _rHeld += input.Dt; var drag = Vector2.Distance(_rPress, input.Mouse) >= DragPixels;
        if (input.LeftPressed) { _hand = Hand.Free; _planN = _ghostN = 0; Take(input); Say("Never mind"); return; } // left click while holding: cancelled
        if (_rBug >= 0 && !drag) { if (NeedsHold(OrderKind.Attack) && _rHeld >= HoldSeconds && !_swallow) { AttackBug(c); _swallow = true; } }
        else if (!_faceMode && _rAt is { } a && (drag || _rHeld >= GhostAfter && !_rEnter && _rWant == Want.None)) { if (drag && _at is { } b) LinePlan(c, OrderKind.Move, a, b, _rPress, input.Mouse, _then); else { Go(c, OrderKind.Move, a, then: _then, send: false); Ghosts(c); } }
        if (input.RightDown && !input.RightReleased) return; _hand = Hand.Free; Take(input); if (_swallow) { _swallow = false; return; }
        if (_faceMode && drag && _at is { } look) { foreach (var k in _chosen) if (Find(k) is >= 0 and var i && !Guns(_g[i])) Give(c, new Order(OrderKind.Face, k, look.X, look.Y, Then: _then)); c.Deeds.Did("order face"); _planN = _ghostN = 0; return; }
        if (_rBug >= 0 && !drag) { if (!NeedsHold(OrderKind.Attack)) AttackBug(c); else Near(c); return; }
        if (_rEnter && !drag) { GoIn(c); return; }
        if (_rWant != Want.None && !drag) { Intent(c); return; } if (_rWant != Want.None && _workers) return; // Build 5 (C5): the hammer, the wrench, clear (CommandsIntent.cs)
        if (_rFollow >= 0 && !drag) { foreach (var k in _chosen) if (k != _rFollow && Find(k) is >= 0 and var i && !Guns(_g[i])) Give(c, new Order(OrderKind.Follow, k, What: _rFollow, Then: _then)); c.Deeds.Did("order follow"); Say($"They go with {NameOf(_g[Find(_rFollow)])}"); return; }
        if (!HasWalkers()) { if (_rAt is { } f) { _smoke = false; _size = FireSize.Short; _from = f; Fire(c, f); } return; }
        if (drag && _planN > 0) { SendPlan(c); c.Deeds.Did("ghosts"); return; }
        if (_rAt is { } to) Go(c, OrderKind.Move, to, then: _then);
    }

    private float _rightAt = -9; private bool _force, _forceSaid; private int _ringMen; private int _ringWas = -1; private string _ringWords = "";
    /// <summary>What a forced squad's card says (the rules' Doing).</summary>
    private const string Forced = "Running (forced)";

    /// <summary>Item 28: a Ring dragged from its middle: the radius the rules will lay (commands.ringLeast, at least 1.2 m a man round it, to commands.ringMost), its outline and "Ring 24 m".</summary>
    private void RingDrag(PlayContext c, IUi ui, Vector2 mid, Vector2 edge)
    {
        if (c.Battle is not Dirtside.Sim.Battle.IChanging { Data: { } d }) return; var least = MathF.Max(d.Commands.RingLeast, _ringMen * 1.2f / MathF.Tau); var r = Math.Clamp(Vector2.Distance(mid, edge), least, MathF.Max(least, d.Commands.RingMost));
        var colour = _force ? Orange : Ghost; ui.Ring(mid, r, colour with { W = 0.5f }, 2); var m = (int)MathF.Round(r); if (m != _ringWas) { _ringWas = m; _ringWords = $"Ring {m} m"; } ui.Word(mid + new Vector2(0, r), 2, _ringWords, White, 15);
    }
    /// <summary>Seconds a split, and a first right-click, are remembered for a forced order (weapons.json commands.forceWindow).</summary>
    private static float ForceWindow(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Commands.ForceWindow : 0.35f;

    private void AttackBug(PlayContext c) { if (BodyAt(c, _rBug) is { } at) Go(c, OrderKind.Attack, at, _rBug, _then); }

    /// <summary>A short right click on a bug before the war: they go near and stop where they won't open fire by themselves.</summary>
    private void Near(PlayContext c)
    {
        if (BodyAt(c, _rBug) is not { } bug) return; var mid = Vector2.Zero; var n = 0; var opens = 0f; foreach (var k in _chosen) if (Find(k) is >= 0 and var i && !Guns(_g[i])) { mid += new Vector2(_g[i].X, _g[i].Z); n++; opens = MathF.Max(opens, _g[i].Opens); } if (n == 0) return; mid /= n;
        var away = mid - bug; var l = away.Length(); var to = l < opens + 15 ? mid : bug + away / l * (opens + 15); Go(c, OrderKind.Move, to, then: _then); Say($"They stop {opens + 15:0} m short. Hold the right button on a bug for one second to attack: it starts the war");
    }

    /// <summary>A line drawn with the button: the ghosts of every selected squad on it, side by side in the order they stand. With one squad a short drag only points the way they look.</summary>
    private void LinePlan(PlayContext c, OrderKind kind, Vector2 a, Vector2 b, Vector2 p0, Vector2 p1, bool then)
    {
        var men = 0; if (Walkers(int.MaxValue) == 0) { _planN = _ghostN = 0; return; } foreach (var i in _walkers) men += _g[i].Able;
        var len = Vector2.Distance(a, b); var px = Vector2.Distance(p0, p1); _ringMen = men;
        _points = false; if (_walkers.Count == 1 && _map.DragPoints || px < 40) // item 29: a drag under 40 px only turns them, for any group size; longer, it is the shape
        {
            Go(c, kind, a, then: then, send: false); Ghosts(c); if (_walkers.Count > 1) return; _points = true; _pointYaw = MathF.Atan2(b.X - a.X, b.Y - a.Y); for (var i = 0; i < _ghostN; i++) _ghosts[i] = _ghosts[i] with { Yaw = _pointYaw }; return;
        }
        if (ShapeNow is not (Formation.Column or Formation.Ring) && c.Ground((p0 + p1) / 2 - new Vector2(0, 50)) is { } up && c.Ground((p0 + p1) / 2) is { } mid)
        {
            // Left to right on the screen: they look away from you; right to left: towards you. The rules face left of the line as one looks along it.
            var d = b - a; var face = new Vector2(-d.Y, d.X); var away = up - mid; if (Vector2.Dot(face, away) > 0 != p1.X >= p0.X) (a, b) = (b, a);
        }
        var along = Vector2.Normalize(b - a + new Vector2(1e-4f, 0)); _sortDir = along; _sortBack = false; System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_walkers).Sort(_byDir); // nobody crosses over
        _planN = 0; foreach (var i in _walkers) if (_planN < _plan.Length) _plan[_planN++] = new Order(kind, _g[i].Number, a.X, a.Y, b.X, b.Y, What: 1, Shape: ShapeNow, Then: then, Force: _force); Ghosts(c);
    }

    /// <summary>The rules' answer for the plan: where each man will stand.</summary>
    private void Ghosts(PlayContext c) { _ghostN = _planN == 0 ? 0 : c.Battle.CopyPosts(_plan.AsSpan(0, _planN), _ghosts); if (_points) for (var i = 0; i < _ghostN; i++) _ghosts[i] = _ghosts[i] with { Yaw = _pointYaw }; }

    /// <summary>The places the player saw, man by man, then each squad's order. A pointing drag also turns them once there.</summary>
    private void SendPlan(PlayContext c, bool quiet = false)
    {
        var at = 0; for (var p = 0; p < _planN; p++)
        {
            var o = _plan[p]; var men = 0; while (at < _ghostN && c.Battle.GroupOf(_ghosts[at].Body) == o.Group) { var g = _ghosts[at++]; Give(c, new Order(OrderKind.Post, o.Group, g.X, g.Z, g.X + MathF.Sin(g.Yaw) * 10, g.Z + MathF.Cos(g.Yaw) * 10, What: men++, Then: o.Then)); }
            Give(c, o); if (_points) Give(c, new Order(OrderKind.Face, o.Group, o.X + MathF.Sin(_pointYaw) * 30, o.Z + MathF.Cos(_pointYaw) * 30, Then: true));
        }
        if (_planN > 0 && _plan[0].Force && !_forceSaid) { _forceSaid = true; Say("Double right-click: they go regardless of danger"); quiet = true; } // the first forced order: once
        if (_planN > 0 && !quiet) { var k = _plan[0].Kind; c.Deeds.Did(k == OrderKind.Attack ? "order attack" : k == OrderKind.Patrol ? "order patrol" : "order move"); if (_plan[0].Then) Say("Next, after what they do now"); }
        if (_planN > 0) { var mid = _plan[0].What == 1 ? new Vector2(_plan[0].X + _plan[0].ToX, _plan[0].Z + _plan[0].ToZ) / 2 : new Vector2(_plan[0].X, _plan[0].Z); _sent = mid; _sentAt = _now; _sentWar = _plan[0].Kind == OrderKind.Attack; }
        _planN = _ghostN = 0; _points = false;
    }

    private static int BugAt(PlayContext c, Vector2 mouse) { var body = c.Pick(mouse, 16); if (body < 0) return -1; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) return b.Side == Side.Bugs && b.Act != Act.Dead ? body : -1; return -1; }
    private static Vector2? BodyAt(PlayContext c, int id) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == id) return new Vector2((float)b.X, (float)b.Z); return null; }

    // ---- What they show

    private static readonly Vector4 Yellow = new(0.95f, 0.82f, 0.1f, 0.95f), Ghost = new(0.85f, 0.9f, 1f, 0.55f), Covered = new(0.35f, 0.85f, 0.4f, 0.7f);
    private string[] _warnKeys = [];
    private readonly KnownBugs[] _known = new KnownBugs[512];

    private void DrawOrders(PlayContext c, IUi ui)
    {
        _begun = c.War is not { } w || w.War.Awake; var known = 0; if (!_begun && c.Sight is { } s) foreach (ref readonly var b in s.Bugs) if (known < _known.Length) _known[known++] = b;
        var far = c.Camera.ViewWidthMetres > 480; var red = false;
        // Ghosts: each man where he will stand, a see-through stand-in of him: tall standing in the open, kneeling in cover, low in a trench; green in cover, pale in the open, a nose the way he will look. From far: dots.
        for (var i = 0; i < _ghostN; i++) red |= DrawGhost(c, ui, _ghosts[i], 1, far, known);
        if (_shift && _hand is Hand.Free or Hand.Right) Going(c, ui, far, known); // Shift: where the squads in hand that are on their way will stand (item 15)
        for (var p = 0; p < _planN; p++) if (Find(_plan[p].Group) is >= 0 and var i && _g[i].Kind == GroupKind.Vehicle) { var to = _plan[p].What == 1 ? new Vector2(_plan[p].X + _plan[p].ToX, _plan[p].Z + _plan[p].ToZ) / 2 : new Vector2(_plan[p].X, _plan[p].Z); ui.Ring(to, 3, Ghost, 3); }
        if (_planN > 0 && _plan[0].What == 1) { Vector2 a = new(_plan[0].X, _plan[0].Z), b = new(_plan[0].ToX, _plan[0].ToZ); ui.Line(a, b, (_plan[0].Force ? Orange : Ghost) with { W = 0.35f }, 2); if (_plan[0].Shape == Formation.Ring) RingDrag(c, ui, a, b); if (ShapeNow is not (Formation.Column or Formation.Ring)) { var d = Vector2.Normalize(b - a + new Vector2(1e-4f, 0)); var f = new Vector2(-d.Y, d.X); var m = (a + b) / 2; var arrow = MathF.Max(4, c.Camera.ViewWidthMetres / 60); ui.Line(m, m + f * arrow, White, 3); ui.Line(m + f * arrow, m + f * arrow * 0.6f + d * arrow * 0.3f, White, 3); ui.Line(m + f * arrow, m + f * arrow * 0.6f - d * arrow * 0.3f, White, 3); } }
        if (_points && _ghostN > 0) { var m = new Vector2(_ghosts[0].X, _ghosts[0].Z); var arrow = MathF.Max(5, c.Camera.ViewWidthMetres / 50); ui.Line(m, m + new Vector2(MathF.Sin(_pointYaw), MathF.Cos(_pointYaw)) * arrow, White, 3); }
        // The squads in hand: what waits in their queue, numbered, and a red mark where an order brings them close enough to open fire before the war.
        foreach (var k in _chosen)
        {
            if (Find(k) is not (>= 0 and var i) || Guns(_g[i])) continue; ref var g = ref _g[i]; var from = new Vector2(g.ToX, g.ToZ); if (!_begun && Vector2.Distance(from, new(g.X, g.Z)) > 5 && Warned(from, g.Opens, known)) { ui.Ring(from, 3, Red, 3); red = true; }
            if (g.Queued == 0) continue; var n = c.Battle.CopyQueue(k, _queue); for (var q = 0; q < n; q++) { var o = _queue[q]; var to = o.What == 1 ? new Vector2(o.X + o.ToX, o.Z + o.ToZ) / 2 : new Vector2(o.X, o.Z); if (o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol) { ui.Line(from, to, (o.Kind == OrderKind.Attack ? Orange : White) with { W = 0.5f }, 2); ui.Word(to, 2, Num(q + 2), White, 16); if (!_begun && Warned(to, g.Opens, known)) { ui.Ring(to, 3, Red, 3); red = true; } from = to; } }
        }
        if (red && _at is { } here) ui.Word(here, 4, "Red: here they open fire by themselves, and the war begins", Red, 15);
        // Yellow: bugs walk up to a squad of ours; it is about to open fire.
        if (_begun || known == 0) return; if (_warnKeys.Length < 512) _warnKeys = Enumerable.Range(0, 512).Select(n => "warn " + n).ToArray();
        for (var i = 0; i < _n; i++)
        {
            ref var g = ref _g[i]; if (g.Side != Side.Humans || g.Able == 0 || g.Kind is not (GroupKind.Squad or GroupKind.Vehicle) || g.HoldsFire) continue; var at = new Vector2(g.X, g.Z); var near = false;
            for (var k = 0; k < known && !near; k++) if (_known[k].Now) { var d = Vector2.Distance(at, new(_known[k].X, _known[k].Z)); near = d < g.Opens * 1.25f + 30 && d > g.Opens * 0.5f; }
            if (!near) continue; ui.Ring(at, 6, Yellow, 3); c.Labels.Say(ui, _warnKeys[Math.Min(g.Number, 511)], at, 4, Labels.Trouble, WarnWords(c), Yellow, 14);
        }
    }
    /// <summary>One ghost: a see-through stand-in of the man where he will stand. True when he would open fire there before the war (red).</summary>
    private bool DrawGhost(PlayContext c, IUi ui, in PostGuess g, float alpha, bool far, int known)
    {
        var at = new Vector2(g.X, g.Z); var group = c.Battle.GroupOf(g.Body); var gi = Find(group); if (gi >= 0 && _g[gi].Kind == GroupKind.Vehicle) return false;
        var colour = _force && _planN > 0 ? Orange with { W = 0.6f } : g.Level != CoverLevel.Open || g.Trench ? Covered : Ghost; var warn = Warned(at, gi >= 0 ? _g[gi].Opens : 0, known); if (warn) colour = Red with { W = 0.8f }; colour.W *= alpha;
        if (far) { ui.Ring(at, MathF.Max(1.2f, c.Camera.ViewWidthMetres / 400), colour, 3); return warn; } ui.Ring(at, 0.45f, colour, 2); ui.Figure(at, g.Yaw, g.Trench ? 0.55f : g.Act == Act.TakeCover ? 1.1f : 1.75f, colour); // standing in the open, kneeling in cover, only his head and shoulders above a trench
        return warn;
    }

    private string _warnWords = "", _warnKey = "";
    private string WarnWords(PlayContext c) { var k = c.Map["holdfire"]; if (k != _warnKey) { _warnKey = k; _warnWords = $"About to open fire. {KeyMap.Shown(k)} holds them"; } return _warnWords; }

    /// <summary>A known nest of bugs is so close to this place that a squad there opens fire by itself.</summary>
    private bool Warned(Vector2 at, float opens, int known) { if (_begun) return false; for (var k = 0; k < known; k++) if (Vector2.Distance(at, new(_known[k].X, _known[k].Z)) < opens + 25) return true; return false; }

    // ---- The order buttons and the formations row moved to the command panel at the bottom right (CommandPanel.cs, Build 5 item 4).

    /// <summary>Every key of the hands, for the menu's keys page. Always in the layout in use.</summary>
    public static IReadOnlyList<(string Key, string What)> KeyList(KeyMap m)
    {
        string K(string d) => KeyMap.Shown(m[d]);
        return
        [
            ("Left click, or drag a box", "select single riflemen and Engineers (guns, trucks, workers, Ploughs and tanks whole). Shift adds. A squad's card or sign: the whole squad"), ("Ctrl+click / Shift+Ctrl+click", "every man of that job on screen / add them"), ("Double click", "select it and the camera follows it; moving the camera or Esc stops"), ("Ctrl+1 to 9 on loose men", "they become a new squad on that number; any order splits loose men off as a new squad"), ("Double right click", "the same order, forced: no stopping for cover until they arrive"), ("Right click", "go there (a faint shield by the pointer: green high cover, red low, hollow none). On a bug: attack it. On a squad of ours: go with it. A door by the pointer: they go in (bunker or truck). A building selected: its meeting point"),
            ("Right-drag", "ghosts show where each man will stand: draw the line they stand on, then let go. From a selected squad: they turn that way. One squad, a short drag: where they look"),
            ($"{K("move")}, then click", "move there"), ($"{K("attack")}, then click or drag", "attack-move: fight whatever they meet. On a bug: attack it"), (K("stop"), "stop: drop every order"), (K("hold"), "hold here, never give ground"),
            (K("holdfire"), "hold fire, on or off. An attack order lifts it until the attack is over"), ($"{K("patrol")}, then click", "patrol to and fro"), (K("back"), "fall back to cover, away from the bugs. Again: one further"),
            ("Shift with an order", "do this next, after what they do now (up to 8)"), ($"{K("line")} {K("loose")} {K("column")} {K("ring")}", "formation: line, loose, column, ring. The lit one again: Auto"),
            ($"{K("artillery")}, then drag", "shells along that line. Again: more of them. Shift+" + K("artillery") + ": smoke"), ("Ctrl+1 to 9 / 1 to 9 / Shift+1 to 9", "save a group / pick it, twice goes there / add the selection to it"),
            ("Ctrl+A", "the whole army, guns too, not Engineers"), ($"{K("idle.squad")}  {K("idle.engineers")}", "next idle squad / next idle Engineers"), (K("next"), "of a mixed selection: only the next kind"), (K("join"), "join the selected squads into one (one kind only: rifles with rifles, Engineers with Engineers)"), (K("part"), "split a joined squad again"), ("Hold Shift", "ghosts of where squads on their way will stand"), ("Ctrl+U", "in a war: hand them to the AI commander, Advance or Defend (any order takes a squad back). In a battle: back to the computer"),
            ("Before the war", "an order that would start it needs the button held for one second. Red: there they open fire. Yellow: about to"),
        ];
    }
}
