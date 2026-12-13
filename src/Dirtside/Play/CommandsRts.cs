using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.1.2 (rtsui W4): what every RTS has, on the window side (B13 gaps 16, 17, 18, 23, 25, 26, 29, 30, 31, 32; the owner's "Many squads, one click"):
// health bars of our groups (v0.1.4: only with Alt, only those in hand), the Alt overview, group numbers on labels, idle buttons with counts, all of a kind across the map, card narrowing, several buildings of one kind,
// orders on the small map, queued waypoints moved and struck out, patrols through several points, and many squads lined up from one click. Nothing here allocates per frame.
public sealed partial class Commands
{
    private bool _alt;
    private static RtsLook Rts => InterfaceData.Now.Rts;

    // ---- Gap 30, v0.1.4 (note 3, the owner: "Individual unit health bars dont need to be shown unless a special key is [pressed] and if they are only while you have them selected,
    // and if that is the case it should be underneath their white circles avoiding overlap if possible"; the key: Alt). Only while Alt is held, only for the groups in hand (no bars
    // from hurt, hover or being a vehicle); each under the lowest of its men's white rings (Chosen_ finds them), and bars that would touch are moved down until none do.

    private readonly bool[] _barWant = new bool[512]; private readonly float[] _barHp = new float[512];
    private readonly int[] _rideG = new int[128], _rideId = new int[128]; private int _rideN;
    private readonly Vector2[] _barAt = new Vector2[512]; private readonly float[] _barShare = new float[512]; private readonly int[] _barOrder = new int[512];

    private static bool Barred(in GroupInfo g) => g.Side == _me && g.Able > 0 && (g.Kind is GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics or GroupKind.Vehicle or GroupKind.Howitzers or GroupKind.Mortars or GroupKind.Plough || g.Kind == GroupKind.Household && _me == Side.Bugs); // v0.2.1: the bug player's nests too
    /// <summary>v0.1.4 (note 3): a group's health bar shows only while Alt is held and only when the group is in hand.</summary>
    public static bool BarShows(bool alt, bool inHand, in GroupInfo g) => alt && inHand && Barred(g);

    private void HealthBars(PlayContext c, IUi ui)
    {
        if (ui is not Ui || !_alt || _chosen.Count == 0 || c.Camera.ViewWidthMetres > 480 || c.MapOpen) return; var any = false;
        for (var i = 0; i < _n; i++) { ref var g = ref _g[i]; var k = g.Number; if ((uint)k >= (uint)_barWant.Length) continue; _barHp[k] = -1; _barWant[k] = BarShows(_alt, _chosen.Contains(k), g) && _footN[k] > 0; any |= _barWant[k]; }
        if (!any) return; _rideN = 0;
        foreach (ref readonly var b in c.Battle.Bodies) // a crew riding in a vehicle: the bar is the vehicle's health
        {
            if (b.Side != Side.Humans || b.Act == Act.Dead || b.Where != 4 || b.Within < 0) continue; var g = c.Battle.GroupOf(b.Id); if ((uint)g >= (uint)_barWant.Length || !_barWant[g]) continue;
            if (_rideN < _rideG.Length && Array.IndexOf(_rideG, g, 0, _rideN) < 0) { _rideG[_rideN] = g; _rideId[_rideN++] = b.Within; }
        }
        if (_rideN > 0) foreach (ref readonly var v in c.Battle.Bodies) { var r = Array.IndexOf(_rideId, v.Id, 0, _rideN); if (r >= 0) _barHp[_rideG[r]] = Math.Clamp(v.Health, 0, 1); }
        var size = Rts.Bar.Length >= 2 ? new Vector2(Rts.Bar[0], Rts.Bar[1]) : new Vector2(34, 4); var gap = Rts.BarGap; var m = 0;
        for (var i = 0; i < _n && m < _barAt.Length; i++)
        {
            ref var g = ref _g[i]; var k = g.Number; if ((uint)k >= (uint)_barWant.Length || !_barWant[k]) continue;
            _barShare[m] = _barHp[k] >= 0 ? _barHp[k] : g.Able / (float)Math.Max(1, g.Full); _barAt[m++] = new Vector2(_footX[k] / _footN[k] - size.X / 2, _footY[k] + gap);
        }
        SpreadBars(_barAt.AsSpan(0, m), _barOrder.AsSpan(0, m), size, gap);
        for (var i = 0; i < m; i++) { var at = _barAt[i]; var share = _barShare[i]; c.Labels.Keep(at - Vector2.One, size + new Vector2(2)); /* v0.3.9: the next squad's tag keeps off it */ ui.Box(at - Vector2.One, size + new Vector2(2), new Vector4(0.02f, 0.02f, 0.02f, 0.85f), 1); ui.Box(at, new Vector2(size.X * Math.Clamp(share, 0.03f, 1), size.Y), Palette.Share(share) with { W = 0.95f }, 1); }
    }

    /// <summary>v0.1.4 (note 3): bars (top-left corners, all of one size) moved down, the highest first, until no two lie closer than gap: one bar's height and the gap at a time.
    /// order: room for one index each. Nothing is made.</summary>
    public static void SpreadBars(Span<Vector2> at, Span<int> order, Vector2 size, float gap)
    {
        var n = Math.Min(at.Length, order.Length); for (var i = 0; i < n; i++) order[i] = i;
        for (var i = 1; i < n; i++) { var o = order[i]; var j = i - 1; while (j >= 0 && (at[order[j]].Y > at[o].Y || at[order[j]].Y == at[o].Y && at[order[j]].X > at[o].X)) { order[j + 1] = order[j]; j--; } order[j + 1] = o; }
        for (var i = 1; i < n; i++)
        {
            var me = order[i]; for (var tries = 0; tries <= i; tries++)
            {
                var moved = false; for (var j = 0; j < i; j++) { var q = at[order[j]]; if (MathF.Abs(at[me].X - q.X) < size.X + gap && MathF.Abs(at[me].Y - q.Y) < size.Y + gap) { at[me].Y = q.Y + size.Y + gap; moved = true; } }
                if (!moved) break;
            }
        }
    }

    // ---- Gap 32: the number key a group is on, before its label's words.

    private readonly (int Key, string? From, string Text)[] _keyed = new (int, string?, string)[512];
    private string Keyed(in GroupInfo g, string words)
    {
        var k = KeyOf(g.Number); if (k < 0 || (uint)g.Number >= (uint)_keyed.Length) return words; ref var e = ref _keyed[g.Number];
        if (e.Key != k || !ReferenceEquals(e.From, words)) e = (k, words, $"[{k}] {words}"); return e.Text;
    }

    /// <summary>v0.1.8 (round 2, item 3): the group whose hover tag is drawn (under the mouse or the strip's card, not in hand, the view not too wide), or -1.</summary>
    private int HoverTag(PlayContext c) { var over = _over >= 0 ? _over : _stripOver; return over < 0 || _chosen.Contains(over) || c.Camera.ViewWidthMetres > 480 ? -1 : over; }
    /// <summary>v0.1.8 (round 2, item 3): whether group g's tag is drawn this frame: in hand (whole), or its hover tag. HoverLabel asks, so a man of it says nothing twice.</summary>
    private bool Tagged(PlayContext c, int g) => g >= 0 && (_chosen.Contains(g) || g == HoverTag(c));

    /// <summary>The label of the group under the mouse or the strip's card when it isn't in hand: its number key and what it does.</summary>
    private void HoveredLabel(PlayContext c, IUi ui)
    {
        var over = HoverTag(c); if (over < 0 || Find(over) is not (>= 0 and var i)) return; ref var g = ref _g[i];
        c.Labels.Say(ui, Labels.Group(g.Number), new Vector2(g.X, g.Z), Guns(g) ? 4 : 3, Labels.Plain, Keyed(g, Short(i)), Quiet with { W = 0.9f }, 14);
    }

    // ---- Gap 23: while Alt is held, every group's path and what waits in its queue.

    private void AltOverview(PlayContext c, IUi ui)
    {
        if (!_alt || c.MapOpen) return;
        for (var i = 0; i < _n; i++)
        {
            ref var g = ref _g[i]; if (!Barred(g) || Guns(g) && g.Packed == 0 || _chosen.Contains(g.Number)) continue; var from = new Vector2(g.ToX, g.ToZ);
            if (Vector2.Distance(new(g.X, g.Z), from) > 5) { Lead(c, ui, new(g.X, g.Z), from, Quiet with { W = 0.45f }, 1.5f); ui.Ring(from, MathF.Max(1.2f, c.Camera.ViewWidthMetres / 300), Quiet, 1.5f); }
            if (g.Queued == 0) continue; var n = c.Battle.CopyQueue(g.Number, _queue);
            for (var q = 0; q < n; q++) { var o = _queue[q]; if (o.Kind is not (OrderKind.Move or OrderKind.Attack or OrderKind.Patrol or OrderKind.Build)) continue; var to = o.What == 1 && o.Kind != OrderKind.Build ? new Vector2(o.X + o.ToX, o.Z + o.ToZ) / 2 : new Vector2(o.X, o.Z); Lead(c, ui, from, to, (o.Kind == OrderKind.Attack ? Orange : Quiet) with { W = 0.4f }, 1.5f); /* v0.1.3 (#20) */ ui.Word(to, 2, Num(q + 2), Quiet, 13); from = to; }
        }
        foreach (var (g, pts) in _routes) if (!_chosen.Contains(g)) DrawRoute(ui, pts, Quiet with { W = 0.4f });
    }

    // ---- Gap 31: idle buttons by the small map: idle squads, idle Engineer teams, with counts. Click: the next; Ctrl+click or Ctrl+key: all of them. Grey at 0.
    // v0.3.2 (v032-workers, G03): a third for idle labourers (not for the bug player, who has none); each tip names its keys (from the key map, made again once a second).
    // v0.3.6 (v036-bughand, D23): the bug player has one, idle households (the idle squad key's), counted from GroupInfo.Idle, which the rules fill for every kind.

    private static readonly Vector2 IdleSize = new(66, 30); private static readonly string[] IdleIcons = ["idle.squad", "idle.engineers", "idle.labourers"], IdleTips = ["Idle squads", "Idle Engineers", "Idle labourers"], IdleKeys = ["idle.squad", "idle.engineers", "idle.labourers"];
    private readonly int[] _idleCount = new int[3], _idleWas = [-1, -1, -1]; private readonly string[] _idleText = ["0", "0", "0"], _idleTip = ["", "", ""]; private int _idleOver = -1; private float _idleTipsAt = -9;
    private Vector2 IdlePlace(int k) => new(10 + k * (IdleSize.X + 6), _ui.Y - IdleSize.Y - 8);
    /// <summary>For the checks: the idle counts shown, squads, Engineers and labourers.</summary>
    public (int Squads, int Engineers, int Labourers) IdleCounts => (_idleCount[0], _idleCount[1], _idleCount[2]);
    /// <summary>How many idle buttons stand: the bug player has no labourers.</summary>
    private static int IdleShown(PlayContext c) => c.BugsPlayed ? 1 : 3; // v0.3.6 (v036-bughand, D23): the bugs have no Engineers either
    /// <summary>v0.3.6 (v036-bughand, D23): the first button's icon: the bug player's households, else squads.</summary>
    private static string IdleIcon(PlayContext c, int k) => k == 0 && c.BugsPlayed ? "idle.households" : IdleIcons[k];
    /// <summary>v0.3.6 (v036-bughand, D23): what is said when there is none.</summary>
    private static string NoIdle(bool engineers) => engineers ? "No idle Engineers" : _me == Side.Bugs ? BugUi.Word("idle.none", "No idle household") : "No idle squad";
    private string _idleBugTip = ""; private bool _idleTipBugs;
    /// <summary>"Idle squads\nKey: ,  Ctrl+,: all": the tips with the keys as they are set now.</summary>
    private string IdleTip(PlayContext c, int k)
    {
        if (_now - _idleTipsAt > 1 || _now < _idleTipsAt || _idleTipBugs != c.BugsPlayed)
        {
            _idleTipsAt = _now; _idleTipBugs = c.BugsPlayed; for (var j = 0; j < IdleTips.Length; j++) { var key = KeyMap.Shown(c.Map[IdleKeys[j]]); _idleTip[j] = $"{IdleTips[j]}\nKey: {key}  Ctrl+{key}: all"; }
            if (c.BugsPlayed) { var key = KeyMap.Shown(c.Map[IdleKeys[0]]); _idleBugTip = $"{BugUi.Word("idle.households", "Idle households")}\nKey: {key}  Ctrl+{key}: all"; } // v0.3.6 (v036-bughand, D23)
        }
        return k == 0 && c.BugsPlayed ? _idleBugTip : _idleTip[k];
    }

    /// <summary>v0.3.6 (v036-bughand, D23): the rules' GroupInfo.Idle (squads, vehicles and Engineers Holding or Ready with nothing queued, as before; a household of the bug player's
    /// with nothing left to do). Engineers, or else squads and vehicles (the bug player: households).</summary>
    private static bool IsIdle(in GroupInfo g, bool engineers) => g.Side == _me && g.Able > 0 && g.Idle && (engineers ? g.Kind == GroupKind.Engineers : g.Kind is GroupKind.Squad or GroupKind.Vehicle or GroupKind.Household);
    private void CountIdle(PlayContext c) { _idleCount[0] = _idleCount[1] = 0; for (var i = 0; i < _n; i++) { if (IsIdle(_g[i], false)) _idleCount[0]++; else if (IsIdle(_g[i], true)) _idleCount[1]++; } _idleCount[2] = CountIdleHands(c); }

    private bool IdleClick(PlayContext c, PlayInput input)
    {
        _idleOver = -1; if (input.OverPanel || c.War is null || c.MapOpen) return false;
        for (var k = 0; k < IdleShown(c); k++)
        {
            if (!In(input.Mouse, IdlePlace(k), IdleSize)) continue; _idleOver = k;
            if (input.LeftPressed && k == 2) IdleHands(c, input.Ctrl); // v0.3.2 (v032-workers, G03): it says so when there is none
            else if (input.LeftPressed) { if (_idleCount[k] == 0) Say(NoIdle(k == 1)); else if (input.Ctrl) AllIdle(c, k == 1); else Idle(c, k == 1); }
            _at = null; Take(input); return true;
        }
        return false;
    }

    /// <summary>Every idle squad (or Engineer team) into the hand.</summary>
    private void AllIdle(PlayContext c, bool engineers)
    {
        ClearAll(); c.ChosenBuilding = -1; for (var i = 0; i < _n; i++) if (IsIdle(_g[i], engineers)) _chosen.Add(_g[i].Number);
        if (_chosen.Count == 0) { Say(NoIdle(engineers)); return; } _seek = true; c.Deeds.Did(engineers ? "idle engineers" : "idle squad");
    }

    private void DrawIdle(PlayContext c, IUi ui)
    {
        if (c.War is null || c.MapOpen) return; CountIdle(c); var real = ui as Ui;
        for (var k = 0; k < IdleShown(c); k++)
        {
            var at = IdlePlace(k); var n = _idleCount[k]; if (n != _idleWas[k]) { _idleWas[k] = n; _idleText[k] = Num(n); } var a = n > 0 ? 1f : 0.45f;
            var icon = IdleIcon(c, k); /* v0.3.6 (v036-bughand, D23) */ ui.Box(at, IdleSize, k == _idleOver ? new Vector4(0.06f, 0.06f, 0.06f, 0.9f) : Dark, 4); ui.Call(icon, at, IdleSize); c.Labels.Keep(at, IdleSize);
            if (real is not null && real.HasIcon(icon)) real.Icon(icon, at + new Vector2(4, 3), 24, n > 0 ? null : new Vector4(0.5f, 0.5f, 0.5f, 0.6f)); else ui.TextAt(at + new Vector2(6, 7), k == 0 ? c.BugsPlayed ? "H" : "Z" : k == 1 ? "E" : "L", White with { W = a }, 13);
            ui.TextAt(at + new Vector2(IdleSize.X - 8 - (real?.Measure(_idleText[k], 15) ?? 9), 6), _idleText[k], (n > 0 ? Amber : Grey) with { W = a }, 15);
            if (k == _idleOver) ui.Hint(at, IdleSize, IdleTip(c, k));
        }
    }

    // ---- Gap 26: Ctrl+click a strip card or a map sign: every group of that kind across the map.

    private void KindAcrossMap(PlayContext c, int group, bool add)
    {
        if (Find(group) is not (>= 0 and var at)) return; var kind = _g[at].Kind; var vehicle = kind == GroupKind.Vehicle ? VehicleOf(c, group) : (byte)0; if (!add) ClearAll(); c.ChosenBuilding = -1; var n = 0;
        for (var i = 0; i < _n; i++) if (Mine(_g[i]) && _g[i].Kind == kind && _g[i].Able > 0 && (kind != GroupKind.Vehicle || VehicleOf(c, _g[i].Number) == vehicle) && (_g[i].Craft <= 0 || _g[i].Number == group) /* v0.3.10: a squad inside an aircraft only when its own sign was clicked */) { Whole(_g[i].Number); n++; }
        _seek = true; Say(n == 1 ? "1 selected" : $"{n} selected"); c.Deeds.Did("select kind");
    }

    // ---- Gap 29: Ctrl+click a man's card keeps every man of his job; Ctrl+Shift+click drops them.

    private void Narrow(PlayContext c, int id, bool drop)
    {
        if (!c.Battle.CopyMan(id, out var him)) return; ToMen(c); var n = 0;
        for (var k = 0; k < _menN; k++) { var same = c.Battle.CopyMan(_men[k], out var m) && m.Role == him.Role && m.Officer == him.Officer; if (same == drop) continue; _men[n] = _men[k]; _menGroup[n] = _menGroup[k]; n++; }
        _menN = n; if (n == 0) { ClearAll(); } c.Deeds.Did("select card");
    }

    // ---- Gap 25 (selection): Ctrl+click one of our buildings: every one of that kind on the window (the panel applies recipe, Stop, meeting point and Deconstruct to all).

    private void SameBuildings(PlayContext c, int house)
    {
        c.ChosenBuildings.Clear(); c.ChosenBuilding = house; if (c.Sight is not { } s || c.War is not { } w || !w.Building(house, out var h)) return; c.ChosenBuildings.Add(house);
        foreach (ref readonly var b in s.Buildings) if (b.Number != house && b.Side == _me && b.Kind == h.Kind && !b.Ruin && Seen(c, b.X, b.Z, 2)) c.ChosenBuildings.Add(b.Number);
        if (c.ChosenBuildings.Count == 1) c.ChosenBuildings.Clear(); else Say($"{c.ChosenBuildings.Count} selected"); c.Deeds.Did("select buildings");
    }
    /// <summary>The several buildings stand only beside the chosen one: when the panel closes or another is chosen they go.</summary>
    private static void KeepBuildings(PlayContext c) { if (c.ChosenBuildings.Count > 0 && (c.ChosenBuilding < 0 || !c.ChosenBuildings.Contains(c.ChosenBuilding))) c.ChosenBuildings.Clear(); }

    // ---- Gap 16: orders on the small map go the ground's way: an armed order (Move, Attack-move, Patrol, Reverse) is given there, Shift queues it.

    /// <summary>The order a click on the small map gives, and whether it waits its turn. Pure, for the checks.</summary>
    public static (OrderKind Kind, bool Then) MapOrder(bool armed, OrderKind armedKind, bool shift, bool armedThen) =>
        armed && armedKind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol or OrderKind.Reverse ? (armedKind, shift || armedThen) : (OrderKind.Move, shift);

    private bool SendFromMap(PlayContext c, Vector2 to, PlayInput input)
    {
        if (_hand == Hand.Call) return CallFromMap(c, to, input); // v0.3.10 (v0310-hand, CommandsCalls.Air.cs)
        if (_airHand != 0 && _hand == Hand.Free) return input.RightPressed && CraftTo(c, to); // v0.3.10 (v0310-hand, CommandsCraft.cs); with the guns' aim open the click is the aim's
        var armed = _hand == Hand.Move; if (_truckN > 0) { TrucksTo(c, to, armed && _armedKind == OrderKind.Reverse ? OrderKind.Reverse : OrderKind.Move); if (!input.Shift) _hand = Hand.Free; return true; }
        // v0.3.2 (playtest, item 2): the guns' aim (G or the Fire button) fires where the map was clicked, as a click on the ground; the one-second hold for our own people inside can't be done on the map
        if (_hand == Hand.Aim || armed && _armedKind == OrderKind.FireMission) if (input.RightPressed) { _hand = Hand.Free; _fires.Clear(); return false; } // a right click puts the aim away, as on the ground
        if (_hand == Hand.Aim) { _from = null; Fire(c, to); if (_hand == Hand.Sure) { _hand = Hand.Aim; Say("Our own people are in there"); return false; } return _hand == Hand.Free; }
        if (armed && _armedKind == OrderKind.FireMission) { SendFireMission(c, to, to); _hand = Hand.Free; return true; } // the Sower's fire mission on a spot
        // v0.3.2 (playtest, item 2): nobody in hand and a building that sends troops chosen: a right click on the map sets its meeting point (and that of each one chosen with it)
        if (_chosen.Count == 0 && !armed && c.ChosenBuilding >= 0 && SendsTroops(c, c.ChosenBuilding)) { foreach (var n in c.ChosenBuildings) if (n != c.ChosenBuilding && SendsTroops(c, n)) Give(c, new Order(OrderKind.Rally, n, to.X, to.Y)); Give(c, new Order(OrderKind.Rally, c.ChosenBuilding, to.X, to.Y)); c.Deeds.Did("rally"); Say(MeetSet(c)); return true; }
        if (_chosen.Count == 0) { Say("Nobody selected"); return false; } if (!Loose(c)) return false; var (kind, then) = MapOrder(armed, _armedKind, input.Shift, _then);
        if (kind == OrderKind.Reverse) PointOrder(c, kind, to, then); else if (!HasWalkers()) { Say("Guns stay where they are"); return false; } else Go(c, kind, to, then: then);
        if (armed && !input.Shift) _hand = Hand.Free; c.Deeds.Did(kind == OrderKind.Attack ? "order attack" : kind == OrderKind.Patrol ? "order patrol" : "order move"); return true;
    }

    // ---- Gap 17: queued waypoints: a right click on one strikes it out, a right drag moves it; the Drop last waypoint key strikes out the last of each group in hand.

    private struct Waypoint { public int Group, Index, Man; public Vector2 At; }
    private readonly Waypoint[] _wps = new Waypoint[256]; private int _wpN; private Waypoint _wpHeld; private Vector2 _wpPress;
    private void NoteWaypoint(int group, int index, int man, Vector2 at) { if (_wpN < _wps.Length) _wps[_wpN++] = new Waypoint { Group = group, Index = index, Man = man, At = at }; }

    /// <summary>The waypoint drawn under the mouse last frame, or -1.</summary>
    private int WaypointAt(PlayContext c)
    {
        if (_wpN == 0 || _at is not { } m) return -1; var reach = MathF.Max(1.2f, c.Camera.ViewWidthMetres * 0.015f); var best = -1; var least = reach * reach;
        for (var i = 0; i < _wpN; i++) { var d = Vector2.DistanceSquared(_wps[i].At, m); if (d < least) { least = d; best = i; } } return best;
    }

    private void WaypointHeld(PlayContext c, PlayInput input)
    {
        if (input.LeftPressed) { _hand = Hand.Free; Take(input); return; } if (input.RightDown && !input.RightReleased) return; _hand = Hand.Free; Take(input);
        var drag = Vector2.Distance(_wpPress, input.Mouse) >= DragPixels; var w = _wpHeld; Vector2? to = drag ? _at : null; if (drag && to is null) return;
        if (w.Man >= 0) { EditManQueue(w.Man, w.Index, to); } else c.Battle.Give(new Order(OrderKind.Waypoint, w.Group, to?.X ?? float.NaN, to?.Y ?? float.NaN, What: w.Index));
        Say(drag ? "Waypoint moved" : "Waypoint dropped"); c.Deeds.Did("waypoint");
    }

    /// <summary>A man's own queue (CommandsQueue.cs): the order at index moved to a place, or struck out (null).</summary>
    private void EditManQueue(int man, int index, Vector2? to)
    {
        var k = QueueAt(man); if (k < 0 || _qLen[k] == 0) return; var at = index < 0 ? _qLen[k] - 1 : index; if (at >= _qLen[k]) return; ref var o = ref _qWait[k * QueueEach + at];
        if (to is { } p) { o = o with { X = p.X, Z = p.Y }; return; } Array.Copy(_qWait, k * QueueEach + at + 1, _qWait, k * QueueEach + at, _qLen[k] - at - 1); _qLen[k]--;
    }

    /// <summary>The Drop last waypoint key: every group (and man) in hand loses the last order it has waiting.</summary>
    private void DropLastWaypoint(PlayContext c)
    {
        var n = 0; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && !Partial(_g[i].Number) && _g[i].Queued > 0) { c.Battle.Give(new Order(OrderKind.Waypoint, _g[i].Number, float.NaN, float.NaN, What: -1)); n++; }
        for (var m = 0; m < _menN; m++) if (QueueAt(_men[m]) is >= 0 and var k && _qLen[k] > 0) { _qLen[k]--; n++; }
        foreach (var k in _chosen) if (_routes.TryGetValue(k, out var pts) && pts.Length > 4) { _routes[k] = pts[..^2]; if (_routeAt.TryGetValue(k, out var at) && at >= pts.Length / 2 - 1) _routeAt[k] = 0; n++; }
        Say(n > 0 ? "Last waypoint dropped" : "Nothing waiting"); c.Deeds.Did("waypoint");
    }

    // ---- Gap 18: patrol through several points. P then Shift+clicks add points; letting Shift go (or a plain click) sends them round the loop, from where they stand and back.
    // The loops are the hands', kept with the war; any other order to a group ends its loop.

    [Kept] private readonly Dictionary<int, float[]> _routes = []; [Kept] private readonly Dictionary<int, int> _routeAt = [];
    private readonly Vector2[] _draft = new Vector2[16]; private int _draftN; private bool _routing; private float _routeTickAt;
    /// <summary>For the checks: the points of a group's patrol loop (x, z pairs), or none.</summary>
    public ReadOnlySpan<float> RouteOf(int group) => _routes.TryGetValue(group, out var r) ? r : default;

    /// <summary>A patrol click (P armed): with Shift it adds a point and stays armed. True when it was taken.</summary>
    private bool PatrolPoint(PlayContext c, Vector2 at, bool shift)
    {
        if (_armedKind != OrderKind.Patrol || !shift && _draftN == 0) return false; if (_draftN < _draft.Length) _draft[_draftN++] = at;
        if (shift) { _hand = Hand.Move; Say(_draftN == 1 ? "Patrol: 1 point" : $"Patrol: {_draftN} points"); return true; } CommitRoute(c); _hand = Hand.Free; return true;
    }

    /// <summary>Every frame: Shift let go with points drawn sends the loop; the hand let go without them drops them.</summary>
    private void PatrolDraft(PlayContext c, PlayInput input)
    {
        if (_draftN == 0) return; if (_hand is not (Hand.Move or Hand.Armed) || _armedKind != OrderKind.Patrol) { _draftN = 0; return; }
        if (!input.Shift && _hand == Hand.Move) { CommitRoute(c); _hand = Hand.Free; }
    }

    private void CommitRoute(PlayContext c)
    {
        var n = _draftN; _draftN = 0; if (n == 0) return; if (n == 1) { Go(c, OrderKind.Patrol, _draft[0]); return; } if (Walkers(int.MaxValue) == 0) return;
        var mid = Vector2.Zero; foreach (var i in _walkers) mid += new Vector2(_g[i].X, _g[i].Z); mid /= _walkers.Count; var made = 0;
        foreach (var i in _walkers)
        {
            var g = _g[i].Number; var off = new Vector2(_g[i].X, _g[i].Z) - mid; if (off.Length() > 40) off = Vector2.Normalize(off) * 40; var pts = new float[2 * (n + 1)]; pts[0] = _g[i].X; pts[1] = _g[i].Z;
            for (var k = 0; k < n; k++) { pts[2 + 2 * k] = _draft[k].X + off.X; pts[3 + 2 * k] = _draft[k].Y + off.Y; }
            _chase.Remove(g); _next.RemoveAll(o => o.Group == g); Give(c, new Order(OrderKind.Stop, g)); _routes[g] = pts; _routeAt[g] = 1; Leg(c, i, pts, 1); made++;
        }
        Say($"Patrol: {n + 1} points"); c.Deeds.Did("order patrol");
    }

    /// <summary>The group's next leg of its loop: an attack-move there, or a plain move while it holds its fire (as the rules' own patrol).</summary>
    private void Leg(PlayContext c, int i, float[] pts, int at) { _routing = true; Give(c, new Order(_g[i].HoldFire ? OrderKind.Move : OrderKind.Attack, _g[i].Number, pts[2 * at], pts[2 * at + 1])); _routing = false; }

    /// <summary>Twice a second: a group that reached its point goes on to the next; a group gone loses its loop.</summary>
    private void RouteTick(PlayContext c)
    {
        if (_routes.Count == 0 || _now - _routeTickAt < 0.5f) return; _routeTickAt = _now; _drop.Clear();
        foreach (var (g, pts) in _routes)
        {
            if (Find(g) is not (>= 0 and var i) || _g[i].Able == 0 || pts.Length < 4) { _drop.Add(g); continue; } var at = _routeAt.GetValueOrDefault(g); var count = pts.Length / 2; if (at >= count) at = 0;
            var target = new Vector2(pts[2 * at], pts[2 * at + 1]); var here = new Vector2(_g[i].X, _g[i].Z); var d = Vector2.Distance(here, target);
            var still = _g[i].Doing is "Holding" or "Ready" or "On watch" && Vector2.Distance(new(_g[i].ToX, _g[i].ToZ), target) < 8 && d < 40;
            if (d > 12 && !still) continue; var next = (at + 1) % count; _routeAt[g] = next; Leg(c, i, pts, next);
        }
        foreach (var g in _drop) { _routes.Remove(g); _routeAt.Remove(g); }
    }
    /// <summary>A player's order to a group ends its loop (CommandsIntent.Give).</summary>
    private void EndRoute(in Order o) { if (_routing || o.Man >= 0 || o.Kind is OrderKind.Post or OrderKind.HoldFire or OrderKind.Stance or OrderKind.Waypoint) return; if (_routes.Remove(o.Group)) _routeAt.Remove(o.Group); }

    private void DrawRoute(IUi ui, float[] pts, Vector4 ink)
    {
        var count = pts.Length / 2; for (var k = 0; k < count; k++) { var a = new Vector2(pts[2 * k], pts[2 * k + 1]); var b = new Vector2(pts[2 * ((k + 1) % count)], pts[2 * ((k + 1) % count) + 1]); ui.Line(a, b, ink, 2); ui.Ring(a, 1.5f, ink, 2); }
    }
    private void DrawRoutes(PlayContext c, IUi ui)
    {
        foreach (var (g, pts) in _routes) if (_chosen.Contains(g)) DrawRoute(ui, pts, Orange with { W = 0.55f });
        if (_draftN == 0) return; var from = _at ?? _draft[_draftN - 1]; for (var k = 0; k < _draftN; k++) { ui.Ring(_draft[k], 2, Orange, 2.5f); ui.Word(_draft[k], 2, Num(k + 1), White, 15); if (k > 0) ui.Line(_draft[k - 1], _draft[k], Orange with { W = 0.7f }, 2); }
        ui.Line(_draft[_draftN - 1], from, Orange with { W = 0.35f }, 1.5f);
    }

}

/// <summary>
/// v0.1.2 (rtsui; the owner's "Many squads, one click"): several squads sent with one plain right click stand in one line across the way they go, each squad beside the next by
/// its own width and a gap (interface.json rts.lineGap), each facing the way they move. The rules' "line" order lays a squad on a drawn line facing left of it as one looks along
/// it (Orders.cs, Move What = 1), so each squad gets its own short line, drawn the way that faces them forward. A drag still sets the line by hand.
/// </summary>
public static class SquadLine
{
    /// <summary>One short line a squad (ends A and B), in order across the way: from the middle of the squads to the click. Widths: each squad's width (m). Pure, no garbage.</summary>
    public static int Lay(Vector2 from, Vector2 to, ReadOnlySpan<float> widths, float gap, Span<(Vector2 A, Vector2 B)> into)
    {
        var n = Math.Min(widths.Length, into.Length); if (n == 0) return 0; var way = to - from; var on = way.LengthSquared() < 1 ? new Vector2(0, 1) : Vector2.Normalize(way);
        var along = new Vector2(on.Y, -on.X); // the rules face left of a line: (-along.Y, along.X) is the way they go. Placed along -along, the order the commands sort them in (across, by (-way.Y, way.X))
        var total = 0f; for (var k = 0; k < n; k++) total += MathF.Max(2, widths[k]) + (k > 0 ? gap : 0); var x = -total / 2;
        for (var k = 0; k < n; k++) { var w = MathF.Max(2, widths[k]); var mid = to - along * (x + w / 2); into[k] = (mid - along * w / 2, mid + along * w / 2); x += w + gap; }
        return n;
    }
}
