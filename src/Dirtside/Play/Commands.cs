using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The player's hands: selecting squads and guns, sending them, and drawing artillery on the ground. It only reads the battle and gives
/// <see cref="Order"/>s; what it shows is in CommandsDraw.cs.
/// </summary>
public sealed partial class Commands : IPlayPart
{
    private enum Hand { Free, Box, Move, Aim, Draw, Sure,
        /// <summary>The right button is down on the ground: a click, or ghosts on a line (CommandsOrders.cs).</summary>
        Right,
        /// <summary>The left button is down after M, A or P.</summary>
        Armed,
        /// <summary>Handing squads to the AI commander in Advance: one click for its goal (CommandsAide.cs).</summary>
        AideGoal,
        /// <summary>v0.1.2 (rtsui): the right button is down on a queued waypoint: let go strikes it out, a drag moves it (CommandsRts.cs).</summary>
        Waypoint,
        // ---- v0.3.2 (contract; CommandsV032.cs hooks). Each set only by the track named.
        /// <summary>v032-guns (G04): a Walk's front is drawn; the next click is where it ends.</summary>
        WalkEnd,
        /// <summary>v032-workers (G24): the Mend box is open: drag a square over hurt buildings.</summary>
        MendBox,
        /// <summary>v032-orbit (G01): a call from orbit in hand: a click (or a drag for a bombing run) calls it.</summary>
        Call }
    private const float ClickPixels = 7, DoubleClick = 0.35f, HoldSeconds = 1;

    private readonly GroupInfo[] _g = new GroupInfo[512]; private int _n; private readonly SortedSet<int> _chosen = []; [Kept] private readonly int[][] _saved = new int[10][]; private readonly Dictionary<int, (int Body, Vector2 At, bool Force)> _chase = []; /* v0.3.1 (v031-medbug, plan 06 B.5): Force: sent with a double right-click, so every re-send keeps the charge */ private readonly List<int> _drop = [], _walkers = [];
    private Hand _hand; private Vector2 _press, _mouse; private Vector2? _from, _at; private FireSize _size; private bool _smoke, _shift, _pressOnGround; private float _held, _now, _lastClick = -9, _lastNumber = -9, _saidUntil, _chaseAt; private int _clicked = -1, _number = -1, _over = -1; private string _said = "";
    private readonly List<Order> _fires = []; private readonly List<int> _lent = []; private readonly List<Order> _next = []; private readonly float[] _rank = new float[512];

    public string Name => "Commanding";
    public int Order => 60;
    private KeyMap _map = new();

    /// <summary>The numbers of the groups in hand.</summary>
    public IReadOnlyCollection<int> Chosen => _chosen;

    public Commands(PlayContext c)
    {
        _n = c.Battle.CopyGroups(_g); c.Chosen = _chosen; c.ChosenMan = -1; c.Send = (to, input) => SendFromMap(c, to, input); /* v0.1.2 (rtsui, gap 16): the small map's orders go the ground's way (CommandsRts.cs) */ Array.Fill(_rank, 1e6f); _map = c.Map; _inWar = c.Battle is IWar { AtWar: true }; c.KeyOf = KeyOf; /* v0.1.2 (rtsui, gap 32) */ c.Tagged = g => Tagged(c, g); /* v0.1.8 round 2 (item 3) */ c.TakeBuilding = n => { ClearAll(); _hand = Hand.Free; c.ChosenBuildings.Clear(); c.ChosenBuilding = n; c.Deeds.Did("make bar works"); }; /* v0.3.3 (v033-panel, H10): the Make bar's gun works tile */
        // The strip stands as the squads do when one looks at the bugs: the front from left to right, then who is out in front, then the reserve.
        for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Squad or GroupKind.Vehicle) _rank[_g[i].Number] = c.War is not null ? _g[i].Number : (_g[i].X < -25 ? 2000 : _g[i].X > 35 ? 4000 : 0) - _g[i].Z; // in a war: by number, there is no "west"
    }

    /// <summary>The developer panel can give the player the bugs too.</summary>
    private static bool _bugs;
    /// <summary>v0.2.1: the side the person plays (PlayContext.Me), read each frame: "mine" in every test here. The developer's cheat works only in a war played as the humans.</summary>
    private static Side _me = Side.Humans; private static int _firstNest; /* v0.2.1: the first nest's group number (a nest's card counts from it) */
    private static bool Mine(in GroupInfo g) => g.Side == _me || _bugs;
    /// <summary>v0.3.8 (light, G27): the middle of the groups in hand, a metre up, in picture metres (null: none in hand). The film blur focuses there when it is on the
    /// screen (Picture.Draw). Over the array, no garbage.</summary>
    private Vector3? ChosenMiddle(PlayContext c)
    {
        if (_chosen.Count == 0) return null; float x = 0, z = 0; var n = 0;
        for (var i = 0; i < _n; i++) if (_g[i].Able > 0 && _chosen.Contains(_g[i].Number)) { x += _g[i].X; z += _g[i].Z; n++; }
        return n == 0 ? null : c.Live.Place(x / n, z / n, 1f);
    }
    private static bool Guns(in GroupInfo g) => g.Kind is GroupKind.Howitzers or GroupKind.Mortars;
    private int Find(int number) { for (var i = 0; i < _n; i++) if (_g[i].Number == number) return i; return -1; }
    private void Say(string words) { _said = words; _saidUntil = _now + 3.5f; }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _me = c.Me; _firstNest = c.Battle is Dirtside.Sim.Battle.BattleSim bs ? bs.FirstHousehold : c.Battle is Net.RemoteWar online ? online.FirstHousehold : 0; /* v0.3: the online guest's war tells it too */ _bugs = _me == Side.Humans && c.Battle is ICheatable { } k2 && k2.On(CheatKind.CommandBugs); _n = c.Battle.CopyGroups(_g); Picture.FocusOn = ChosenMiddle(c); /* v0.3.8 (light, G27): the close-up focus */ if (!_landed) Landing(c); /* v0.3.3 (v033-playtest, P5): the landing's squads on 1, Engineers on 2 (CommandsLanding.cs) */ _drop.Clear(); foreach (var k in _chosen) if (Find(k) is var i && (i < 0 || _g[i].Able == 0 || !Mine(_g[i])) && !Partial(k)) _drop.Add(k); foreach (var k in _drop) _chosen.Remove(k); MenTick(c); TruckTick(c); ManQueueTick(c); c.ChosenMan = ChosenMan(); /* the man T takes: the one clicked (v0.1.1), kept up to date each frame */ Builder(c); _fc = c; Return(c); CraftTick(c, input); /* v0.3.10 (v0310-hand, CommandsCraft.cs) */
        if (c.Direct != DirectView.None) { StopFollow(); _hand = Hand.Free; _fires.Clear(); _ghostN = _planN = 0; _over = -1; _want = Want.None; return; } // driving a body by hand: the commander's hands stand down (DirectPart.cs)
        if (_hand != Hand.Right) _force = false; // only the right button's order, released this frame, is forced
        _mouse = input.Mouse; _shift = input.Shift; _alt = input.Alt; _ctrl = input.Ctrl; /* v0.3.5 (v035-orders, C10): Ctrl+right-click, Fire here (CommandsIntent.cs) */ _at = input.OverPanel ? null : c.Ground(input.Mouse); _over = -1; Chase(c); StripTick(input);
        if (_menN > 0 && c.Planning >= 0 && !Loose(c)) { for (var k = 0; k < _partialN; k++) _chosen.Remove(_partial[k]); _menN = _partialN = 0; } // a building picked up while loose men are in hand: they are an order's squad first (item 24); refused (in a bunker, say): they leave the hand, so the refusal isn't asked again every frame
        var strip = _hand is Hand.Free or Hand.Move && (Strip(c, input) || Cards(c, input) || IdleClick(c, input) || MachineClick(c, input)); /* v0.1.2 (rtsui): the idle buttons, the machine cards */ Press(c, input); _want = Want.None; if (strip) { OneHand(c); return; }
        if (_hand == Hand.Free && !input.OverPanel) Hover(c, input.Mouse, input.RightPressed); // what a right click here does now: the badge and RightDown read the same answer
        switch (_hand)
        {
            case Hand.Aim or Hand.Draw or Hand.Sure: Artillery(c, input); break;
            case Hand.Move: ArmedPress(c, input); break;
            case Hand.Armed: ArmedHeld(c, input); break;
            case Hand.Right: RightHeld(c, input); break;
            case Hand.AideGoal: AideGoal(c, input); break;
            case Hand.Waypoint: WaypointHeld(c, input); break; // v0.1.2 (rtsui, gap 17)
            case Hand.WalkEnd: WalkEndHand(c, input); break; // v0.3.2 (contract; v032-guns)
            case Hand.MendBox: MendBoxHand(c, input); break; // v0.3.2 (contract; v032-workers)
            case Hand.Call: CallHand(c, input); break; // v0.3.2 (contract; v032-orbit)
            case Hand.Box: if (!input.LeftDown || input.LeftReleased) { Choose(c, input); _hand = Hand.Free; Take(input); } break;
            default:
                if (!input.OverPanel) { _over = _wantUnder; if (input.LeftPressed && c.Planning >= 0) input.LeftPressed = false; /* v0.3.2 (playtest, item 5): a building in hand owns the left button: no box, no click, the hand kept */ else if (input.LeftPressed) { _press = input.Mouse; _hand = Hand.Box; input.LeftPressed = false; if (input.LeftReleased) { Choose(c, input); _hand = Hand.Free; } } else if (input.RightPressed && (_chosen.Count > 0 || _menN > 0) && WaypointAt(c) is >= 0 and var wp) { _wpHeld = _wps[wp]; _wpPress = input.Mouse; _hand = Hand.Waypoint; input.RightPressed = false; } /* v0.1.2 (rtsui, gap 17): a queued waypoint */ else if (input.RightPressed && _airHand != 0) { if (_at is { } air) CraftTo(c, air); input.RightPressed = false; } /* v0.3.10 (v0310-hand): an aircraft in hand: its circle or route */ else if (input.RightPressed && _truckN > 0) { if (_at is { } to) TrucksTo(c, to); input.RightPressed = false; } /* v0.1.1 (owed-window): cargo trucks in hand drive there */ else if (input.RightPressed && (_chosen.Count > 0 || _workers)) { RightDown(c, input); input.RightPressed = false; } else if (input.RightPressed && _want == Want.Rally) { Rally(c); input.RightPressed = false; } else if (input.RightPressed) Say(c.ChosenBuilding >= 0 ? "No meeting point here" : "Nobody selected"); } break;
        }
        PatrolDraft(c, input); RouteTick(c); KeepBuildings(c); c.Armed = _hand == Hand.Move && _armedKind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol or OrderKind.Reverse or OrderKind.FireMission || _hand == Hand.Aim || _hand == Hand.Call && CallAim.Of(c).Flies /* v0.3.10 (v0310-hand): Strike, Cover and Lift */; // v0.1.2 (rtsui, CommandsRts.cs); v0.3.2 (playtest, item 2): the guns' aim and the Sower's fire mission take a map click too
        Selected(c); c.ChosenMan = ChosenMan(); OneHand(c); // after this frame's choosing
    }

    /// <summary>v0.1.1b (tutorial-run note 25): men, a squad or trucks taken into the hand by any way (a card, a number key, the idle keys, Tab, a box) close the building's panel
    /// and its label: one thing is in hand at a time.</summary>
    private void OneHand(PlayContext c)
    {
        CraftAlone(c); // v0.3.10 (v0310-hand)
        var sign = _chosen.Count * 7919 + _menN * 31 + _truckN * 131 + _handsN * 977 + (_workers ? _hands[0] : 0); for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number)) sign = sign * 31 + _g[i].Number; // over the groups: no garbage
        if (sign != _handSign && (_chosen.Count > 0 || _menN > 0 || _truckN > 0 || _workers)) c.ChosenBuilding = -1; _handSign = sign;
    }
    private int _handSign;

    private static void Take(PlayInput i) => i.LeftPressed = i.LeftReleased = i.RightPressed = i.RightReleased = false;

    private void Press(PlayContext c, PlayInput input)
    {
        var m = c.Map; _map = m; Taps(c, input); CallBarOut(c, input); /* v0.3.3 (v033-panel, P2): the lit call bar goes out on Esc, a click, G */ if (CameraHand is { } hand) hand.Quiet ??= QuietKey; // v0.1.2 (entrench W2): with men in hand E entrenches and never turns the view
        if (input.Pressed.Contains(m["artillery"]) && !input.Ctrl && !input.Alt && !c.BarOpen)
        {
            input.Take(m["artillery"]); _saidUntil = 0; if (OnlySowers(c)) { FireMission(c); _missionSmoke = input.Shift; } /* Build 5: the Sower's fire mission; v0.3.2 (v032-guns, G21): Shift+G: the Ox's smoke rounds */ else if (_hand is Hand.Aim or Hand.Draw or Hand.Sure && _smoke == input.Shift) { _size = (FireSize)(((int)_size + 1) % 3); if (_hand == Hand.Sure) _hand = Hand.Aim; }
            else if (!AnyGuns()) Say("No guns left"); else { if (_hand is not (Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd) || input.Shift) _aimShape = AimShape.Field; /* v0.3.2 (v032-guns): a new aim starts as a Field; smoke is a Field only */ _smoke = input.Shift; if (_hand != Hand.Draw) { _hand = Hand.Aim; _from = null; } }
        }
        if (_hand == Hand.AideGoal && input.Pressed.Contains("Escape")) { input.Take("Escape"); AideAdvance(c, null); return; } // Esc: towards the default goal
        if (_hand != Hand.Free && input.Pressed.Contains("Escape")) { input.Take("Escape"); _hand = Hand.Free; _fires.Clear(); _ghostN = _planN = 0; return; }
        if (Following && input.Take("Escape")) { StopFollow(); Say("Stopped following"); } // item 31: Esc ends following
        if (input.Pressed.Contains("Escape") && (_chosen.Count > 0 || _menN > 0 || _truckN > 0 || _workers || _airHand != 0 /* v0.3.10 (v0310-hand) */ || c.ChosenBuilding >= 0)) { input.Take("Escape"); ClearAll(); c.ChosenBuilding = -1; _aideOpen = false; return; } // v0.1.1b (note 20): Esc first lets go of what is in hand and closes its panel; only then the menu
        CallKeys(c, input); // v0.3.2 (contract; v032-orbit): the call bar's key, and 1 to 9 while it is lit for one pick (before the group keys; v0.3.3, v033-panel)
        for (var n = 1; n <= 10; n++) { var k = n % 10; var name = NumberNames[k]; if (!input.Pressed.Contains(name)) continue; input.Take(name); NumberKey(c, input, k); } // v0.1.2 (rtsui): 0 too; buildings on numbers, Alt steals (CommandsCamera.cs)
        CameraDeeds(c, input, m); // v0.1.2 (rtsui): Look at selected, Follow, camera spots, Headquarters (CommandsCamera.cs)
        if (input.Ctrl && input.Take("A")) { _hand = Hand.Free; ClearAll(); for (var i = 0; i < _n; i++) if (_me == Side.Bugs ? _g[i] is { Side: Side.Bugs, Kind: GroupKind.Household, Able: > 0 } /* v0.2.1: own nests */ : _g[i] is { Side: Side.Humans, Kind: GroupKind.Squad or GroupKind.Vehicle or GroupKind.Howitzers or GroupKind.Mortars, Able: > 0 }) _chosen.Add(_g[i].Number); _seek = true; c.Deeds.Did("select army"); }
        if (input.Ctrl && input.Take("U") && Loose(c)) AideKey(c); // in a war: the AI commander's strip (CommandsAide.cs); in a battle: back to the computer
        if (input.Ctrl && !input.Alt && !c.BarOpen) { if (input.Take(m["idle.squad"])) AllIdle(c, false); if (input.Take(m["idle.engineers"])) AllIdle(c, true); if (input.Take(m["idle.labourers"])) IdleHands(c, true); } // v0.1.2 (rtsui, gap 31): Ctrl+idle key: all of them; v0.3.2 (v032-workers, G03): labourers too
        if (!input.Ctrl && !input.Alt && !c.BarOpen && input.Take(m["waypoint.drop"])) DropLastWaypoint(c); // v0.1.2 (rtsui, gap 17)
        if (input.Ctrl || input.Alt || c.BarOpen) return; // Ctrl or Alt held: plain letters do nothing; the build bar's letters are its own
        if (input.Take(m["packup"])) PackUpChosen(c); if (input.Take(m["tow"])) TowArm(c); // v0.1.2 (artillery W2, CommandsGuns.cs)
        if (input.Take(m["idle.squad"])) Idle(c, false); if (input.Take(m["idle.engineers"])) Idle(c, true); if (input.Take(m["idle.labourers"])) IdleHands(c, false); /* v0.3.2 (v032-workers, G03) */ if (input.Take(m["next"])) NextKind(c);
        if (input.Pressed.Contains(m["mend"]) && MendersInHand() && PartWhy() is not null) { input.Take(m["mend"]); MendArm(c); } // v0.3.4 (v034-hand, B29): K with Engineers or a Construction Vehicle and nothing merged: the Mend box (shares K with Split by design; anything merged in hand, squads or Engineers, splits)
        if (input.Take(m["join"]) && Loose(c)) JoinChosen(c); if (input.Take(m["part"]) && Loose(c)) PartChosen(c); // J and K: squads of one kind fight as one, and apart again (CommandsIntent.cs)
        AimShapeKeys(c, input); // v0.3.2 (contract; v032-guns): Z, C, V pick the aim's shape while aiming (before the formation keys, which share them)
        foreach (var (deed, shape) in Shapes) if (input.Take(m[deed])) Form(c, shape);
        foreach (var deed in OrderDeeds) { var key = m[deed]; if (!input.Pressed.Contains(key)) continue; if (Tapped(m, deed)) { input.Take(key); _tapDeed = deed; _tapKey = key; _tapAt = _now; continue; } input.Take(key); Do(c, deed, input.Shift); }
        DigDeeds(c, input, m); // v0.1.2 (entrench W2): Entrench and the stances (CommandsOrders.cs)
    }
    /// <summary>Order keys; the taps of Classic come through <see cref="Taps"/>.</summary>
    private static readonly string[] OrderDeeds = ["move", "attack", "stop", "hold", "holdfire", "patrol", "back", "getcrate", "unload", "reverse"]; // v0.1.2 (drive W3): Reverse // v0.1.2 (crates W2): Get crate and Unload keys
    private static readonly (string Deed, Sim.Formation? Shape)[] Shapes = [("line", Sim.Formation.Line), ("loose", Sim.Formation.Loose), ("column", Sim.Formation.Column), ("ring", Sim.Formation.Ring)];
    private static readonly string[] NumberNames = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];

    /// <summary>Somebody in hand walks (not guns). Read over the groups, not the set: going through a SortedSet makes garbage every frame.</summary>
    private bool HasWalkers() { if (_chosen.Count == 0) return false; for (var i = 0; i < _n; i++) if (!Guns(_g[i]) && _chosen.Contains(_g[i].Number)) return true; return false; }
    private bool AnyGuns() { for (var i = 0; i < _n; i++) if (Mine(_g[i]) && Guns(_g[i]) && _g[i].Able >= 2) return true; return false; }
    private void All(PlayContext c, OrderKind kind, bool then = false) { _hand = Hand.Free; foreach (var k in _chosen) { if (Find(k) is not (>= 0 and var i) || kind == OrderKind.Back && Guns(_g[i])) continue; _chase.Remove(k); _lent.Remove(k); _next.RemoveAll(o => o.Group == k); Give(c, new Order(kind, k, Then: then && !Guns(_g[i]))); } }

    // ---- choosing ----

    /// <summary>Our group under the mouse, or -1; and the body there, of any side.</summary>
    private int Under(PlayContext c, Vector2 mouse, out int body)
    {
        if (Ours(c, mouse) is >= 0 and var own) { body = own; return c.Battle.GroupOf(own); } body = c.Pick(mouse, 16); if (body >= 0 && Aloft(c, body)) body = -1; /* v0.3.10: the aircraft answers for those inside it */ if (body >= 0 && c.Battle.GroupOf(body) is >= 0 and var g && Find(g) is >= 0 and var i && Mine(_g[i])) return g; if (c.Ground(mouse) is not { } at) return -1;
        // A gun is as good as its crew.
        foreach (ref readonly var p in c.Battle.Places) { if (p.Side != _me || (p.X - at.X) * (p.X - at.X) + (p.Z - at.Y) * (p.Z - at.Y) > 9) continue; var kind = GunKind(c, p); if (kind is { } k) for (var n = 0; n < _n; n++) if (_g[n].Kind == k && _g[n].Able > 0) return _g[n].Number; }
        return -1;
    }
    /// <summary>Our own body nearest the mouse: in a crush a bug is often nearer, and nobody clicks to select that.</summary>
    private int Ours(PlayContext c, Vector2 mouse)
    {
        if (_eye == default || _bugs) return -1; var best = -1; var least = 16f * 16; foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != _me || (b.Act == Act.Dead || b.Downed) || InCraft(b) || c.Battle.GroupOf(b.Id) < 0) continue; var at = Where(c, b); var v = Vector4.Transform(c.Live.Place(at.X, at.Y, b.Lift + 0.9f), _eye); if (v.W < 0.3f) continue;
            var d = Vector2.DistanceSquared((new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui, mouse); if (d < least) { least = d; best = b.Id; }
        }
        return best;
    }
    /// <summary>v0.3.10: he sits in an aircraft (or is on its ramp or rope). A click or a box on the land never takes him: an order to one man in there does nothing, and an order to a whole Medic team takes it off its aircraft.
    /// Such a squad is taken by its card, its number or its own sign.</summary>
    private static bool InCraft(in BodyView b) => b.Where == WhereIs.Aircraft;
    private static bool Aloft(PlayContext c, int body) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) return InCraft(b); return false; }
    private static GroupKind? GunKind(PlayContext c, in PlaceView p) => c.Battle.Kinds[p.Kind].Name switch { "gun_howitzer" => GroupKind.Howitzers, "gun_mortar" => GroupKind.Mortars, _ => null };

    private void Choose(PlayContext c, PlayInput input)
    {
        if (Vector2.Distance(_press, input.Mouse) < ClickPixels)
        {
            if (input.OverPanel || Sign(c, input)) return; if (CraftClick(c, input)) return; /* v0.3.10 (v0310-hand): an aircraft, before the men aboard it */ var who = Under(c, input.Mouse, out var body);
            if (who < 0 && body >= 0 && IsCargo(c, body)) { ClickTruck(c, body, input); c.ChosenBuilding = -1; return; } // v0.1.1 (owed-window): a cargo truck, its own panel
            if (who < 0 && body >= 0 && IsWorker(c, body)) { PickHand(c, body, input); c.ChosenBuilding = -1; return; } // v0.3.2 (v032-workers, G02): a labourer: him only; Shift, Ctrl, twice as for men (CommandsLabour.cs)
            if (who >= 0 && body >= 0 && c.Battle.GroupOf(body) == who && ManKind(who)) { ClickBody(c, body, who, input); c.ChosenBuilding = -1; return; } // a man: him only (item 24)
            if (input.Ctrl && who >= 0) { KindOnScreen(c, who, input.Shift); c.ChosenBuilding = -1; return; } // a gun, crew, truck or Plough: every one of that kind on screen
            if (input.Ctrl && who < 0 && _at is { } there && House(c, there) is >= 0 and var house) { ClearAll(); SameBuildings(c, house); return; } // v0.1.2 (rtsui, gap 25): every building of that kind on the window
            if (who < 0 && body < 0 && CircleClick(c, input)) return; // v0.3.10 (v0310-hand): a Billygoat's circle, the end of a route
            Click(c, who, input.Shift, false); if (!input.Shift || who >= 0) c.ChosenBuilding = who < 0 && _at is { } at ? (House(c, at) is >= 0 and var ours ? ours : Warren(c, at)) : -1; // v0.1.3 (look, #7): a Warren is chosen too
            TwiceOnBuilding(c, who < 0 && !input.Shift ? c.ChosenBuilding : -1); return; // v0.3.4 (v034-hand, B29): a double click on one of our buildings: all of its kind on screen
        }
        if (c.Marks is { } marks) { _marked.Clear(); marks.Within(_press, input.Mouse, _marked); }
        if (!input.Shift) ClearAll(); c.ChosenBuilding = -1; foreach (var g in _marked) Whole(g); Span<Vector2> q = stackalloc Vector2[4]; if (!Corners(c, _press, input.Mouse, q)) return;
        // Item 24: a box over men takes those men; a squad whose every man is inside is taken whole. Guns, crews, trucks, workers, Ploughs and tanks are always whole.
        _boxN = _boxHandsN = 0; foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != _me && !_bugs || (b.Act == Act.Dead || b.Downed) || InCraft(b) || !Within(q, new Vector2((float)b.X, (float)b.Z))) continue;
            if (c.Battle.GroupOf(b.Id) is not (>= 0 and var g)) { if (Labourer(b) && !b.Broken && _boxHandsN < _boxHands.Length) _boxHands[_boxHandsN++] = b.Id; continue; } // v0.3.2 (v032-workers): labourers, taken below when no soldier is
            if (!ManKind(g)) { Whole(g); continue; } if (b.Broken) continue; if (_boxN < _box.Length) _box[_boxN++] = b.Id;
        }
        TakeMen(c, _box.AsSpan(0, _boxN)); if (_chosen.Count == 0 && _menN == 0 && _boxHandsN > 0) TakeHands(c); // v0.3.2 (v032-workers, G02): a box over soldiers and labourers takes the soldiers
        if (_chosen.Count == 0 && !_workers) BoxTrucks(c, q); // v0.1.1 (owed-window): a box over cargo trucks only takes them
    }
    private readonly int[] _box = new int[1024]; private int _boxN;
    /// <summary>v0.3.4 (v034-hand, B29): a second click on the same building of ours within DoubleClick takes every one of its kind on screen (as Ctrl+click: SameBuildings). Our side only;
    /// a building never moves, so "select and follow" means nothing for it. -1: no building clicked.</summary>
    private void TwiceOnBuilding(PlayContext c, int house)
    {
        var twice = house >= 0 && house == _houseClicked && _now - _houseAt < DoubleClick; _houseClicked = house; _houseAt = _now; if (!twice || _me != Side.Humans || c.War is not { } w || !w.Building(house, out var b) || b.Side != Side.Humans) return;
        ClearAll(); SameBuildings(c, house); _houseClicked = -1;
    }
    private int _houseClicked = -1; private float _houseAt = -100;
    /// <summary>v0.3.4 (v034-hand, B29): a squad of men is in hand (K splits it; the Mend box waits for none).</summary>

    private readonly List<int> _marked = [];
    /// <summary>A click on a sign takes all it stands for, whole: a sign is a squad icon (item 24). A second click selects and follows it (item 31).</summary>
    private bool Sign(PlayContext c, PlayInput input)
    {
        _marked.Clear(); if (c.Marks is null || !c.Marks.Under(input.Mouse, _marked, out var house)) return false; if (_marked.Count == 0 && house < 0 && TruckSign(c, c.Marks, input)) return true; var id = _marked.Count > 0 ? _marked[0] : house >= 0 ? -2 - house : -1; var twice = id != -1 && id == _clicked && _now - _lastClick < DoubleClick; _clicked = id; _lastClick = _now; _clickedMan = -1;
        if (twice && _marked.Count > 0) { ClearAll(); foreach (var g in _marked) Whole(g); FollowGroup(c, _marked[0]); return true; } if (twice && _at is { } at) { c.Go(at, MathF.Min(c.Camera.ViewWidthMetres, 160)); return true; }
        if (_marked.Count == 0) { if (!input.Shift) { ClearAll(); c.ChosenBuilding = house; } return true; }
        if (input.Ctrl && _marked.Count > 0) { KindAcrossMap(c, _marked[0], input.Shift); return true; } // v0.1.2 (rtsui, gap 26): a sign Ctrl+clicked: every group of its kind on the map
        c.ChosenBuilding = -1; var all = true; foreach (var g in _marked) all &= _chosen.Contains(g) && !Partial(g); if (!input.Shift) ClearAll(); foreach (var g in _marked) if (input.Shift && all) _chosen.Remove(g); else Whole(g); return true;
    }
    private readonly List<int> _signTrucks = [];
    /// <summary>v0.1.3 (orders, playtest #3): a transport's sign clicked takes the transport as a click on it would (twice: follows it); a sign of several takes them all. False: no transport there.</summary>
    private bool TruckSign(PlayContext c, IMarks marks, PlayInput input)
    {
        _signTrucks.Clear(); if (marks.TrucksUnder(input.Mouse, _signTrucks) == 0) return false; var n = 0; for (var k = 0; k < _signTrucks.Count; k++) if (IsCargo(c, _signTrucks[k])) _signTrucks[n++] = _signTrucks[k]; /* v0.1.3 final: a for, not a foreach (writing the list while a foreach walks it threw on every sign click) */ _signTrucks.RemoveRange(n, _signTrucks.Count - n); if (n == 0) return false;
        c.ChosenBuilding = -1; if (n == 1 || input.Ctrl) { ClickTruck(c, _signTrucks[0], input); return true; }
        var first = _signTrucks[0]; var twice = first == _clickedMan && _now - _lastClick < DoubleClick; _clickedMan = first; _clicked = -1; _lastClick = _now;
        if (!input.Shift || twice) ClearAll(); foreach (var id in _signTrucks) AddTruck(id); if (twice) { _followBody = first; _followGroup = -1; StartFollow(c, "Following: transport (Esc)"); }
        c.Deeds.Did("select truck"); return true;
    }

    /// <summary>Our building on this spot, or -1.</summary>
    private static int House(PlayContext c, Vector2 at)
    {
        if (c.Sight is not { } s) return -1; foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != _me || b.Ruin || b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (k.Does == Purpose.Airstrip) continue; /* v0.3.10 (v0310-hand): what stands or lies on a strip first, then the strip */ float dx = at.X - b.X, dz = at.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw); if (MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1.2f && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1.2f) return b.Number;
        }
        return _me == Side.Humans ? StripBook.Of(c).Under(c, at) : -1; // v0.3.10 (v0310-hand): an airstrip, anywhere along it
    }

    /// <summary>v0.1.3 (look, playtest #7): the Warren (or any bug work with floors: the Hive) on this spot that the player knows of, or -1. Chosen, it shows its panel and
    /// Floor up / Floor down step through its floors in the cutaway (Places/CutAway.cs). Never given orders as ours are: only our buildings take them.</summary>
    public static int Warren(PlayContext c, Vector2 at) => c.Sight is { } s ? Warren(s.Buildings, s.Kinds, at) : -1;
    /// <summary>The same from a list of buildings the player knows of and their kinds (the checks call it).</summary>
    public static int Warren(ReadOnlySpan<BuildingNow> buildings, IReadOnlyList<BuildingInfo> kinds, Vector2 at)
    {
        foreach (ref readonly var b in buildings)
        {
            if (b.Side == Side.Humans || b.Ruin || !b.Known || b.Floors <= 0 || b.Kind >= kinds.Count) continue; var k = kinds[b.Kind]; float dx = at.X - b.X, dz = at.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw);
            if (MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1.2f && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1.2f) return b.Number;
        }
        return -1;
    }

    /// <summary>A whole group: a squad's card, its sign, a gun, a crew, a truck or a Plough. Shift adds or takes away. Twice: it is selected and the camera follows it (item 31).</summary>
    private void Click(PlayContext c, int group, bool add, bool see)
    {
        var twice = group >= 0 && group == _clicked && _now - _lastClick < DoubleClick; _clicked = group; _lastClick = _now; _clickedMan = -1; if (group < 0) { if (!add) ClearAll(); return; }
        if (twice) { if (!add) ClearAll(); Whole(group); FollowGroup(c, group); return; }
        if (!add) { ClearAll(); Whole(group); } else if (_chosen.Contains(group) && !Partial(group)) _chosen.Remove(group); else Whole(group);
    }

    /// <summary>The ground under the four corners of a rectangle on the window. Corners in the sky are drawn in until they meet ground.</summary>
    private static bool Corners(PlayContext c, Vector2 a, Vector2 b, Span<Vector2> into)
    {
        var mid = new Vector2((a.X + b.X) / 2, MathF.Max(a.Y, b.Y)); for (var k = 0; k < 4; k++)
        {
            var p = new Vector2(k is 0 or 3 ? a.X : b.X, k < 2 ? a.Y : b.Y); Vector2? at = null; for (var t = 0f; t < 1 && at is null; t += 0.1f) at = c.Ground(Vector2.Lerp(p, mid, t)); if (at is not { } g) return false; into[k] = g;
        }
        return true;
    }
    private static bool Within(ReadOnlySpan<Vector2> q, Vector2 p) { var inside = false; for (int i = 0, j = 3; i < 4; j = i++) if (q[i].Y > p.Y != q[j].Y > p.Y && p.X < (q[j].X - q[i].X) * (p.Y - q[i].Y) / (q[j].Y - q[i].Y) + q[i].X) inside = !inside; return inside; }

    private void GoSee(PlayContext c, int group = -1) { StopFollow(); float x = 0, z = 0; var n = 0; foreach (var k in _chosen) if ((group < 0 || k == group) && Find(k) is >= 0 and var i) { x += _g[i].X; z += _g[i].Z; n++; } if (n == 0 && group >= 0) { x = _g[Find(group)].X; z = _g[Find(group)].Z; n = 1; } if (n > 0) { c.Camera.Focus = c.Live.Place(x / n, z / n); c.Jump(new Vector2(x / n, z / n), c.Camera.ViewWidthMetres); } } // item 4: a double tap of a number

    // ---- sending ----

    /// <summary>Squads in the chosen formation across the way they go (the rules' LineUp), each on its own side. Guns stay.</summary>
    private void Go(PlayContext c, OrderKind kind, Vector2 to, int bug = -1, bool then = false, bool send = true)
    {
        if (Walkers(int.MaxValue) == 0) return; if (kind == OrderKind.Move && _g[_walkers[0]].Side == Side.Bugs && _me != Side.Bugs) kind = OrderKind.Attack; // bugs in hand (a cheat): a nest only knows attacking; v0.2.1: the bug player's nests take Move
        if (c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d }) { _spaceM = d.Commands.Space; _looseM = d.Steady.Loose; _ringM = d.Steady.Ring; }
        _planN = Spread(_plan, kind, to, then); for (var p = 0; p < _planN; p++) { var k = _plan[p].Group; _chase.Remove(k); if (bug >= 0) _chase[k] = (bug, new Vector2(_plan[p].X, _plan[p].Z) - to, _force); }
        if (!send) return; Ghosts(c); SendPlan(c); _sent = to; _sentAt = _now; _sentWar = kind == OrderKind.Attack || _force; // v0.3.1: a forced Move's ring is orange too
    }

    /// <summary>The groups in hand that walk, at most so many, into <see cref="_walkers"/> (places in <see cref="_g"/>). Read over the groups: no garbage.</summary>
    private int Walkers(int most)
    {
        _walkers.Clear(); if (_chosen.Count == 0) return 0; for (var i = 0; i < _n && _walkers.Count < most; i++) if ((!Guns(_g[i]) || _g[i].Packed > 0) && _chosen.Contains(_g[i].Number)) _walkers.Add(i); return _walkers.Count; // v0.1.2 (artillery W2): a battery with packed guns: its crews drag them
    }

    /// <summary>One order for each of <see cref="_walkers"/>: side by side across the way they go, in one line. Changes nothing else and makes no garbage.</summary>
    private int Spread(Span<Order> into, OrderKind kind, Vector2 to, bool then)
    {
        var many = _walkers.Count; if (many == 0) return 0;
        if (many > 1 && many <= 128 && _fc?.Battle is { } rules) // v0.1.2 (squads W4): the rules lay several squads side by side, facing the way they go (BattleSim.Bands.cs LineUp)
        {
            Span<int> nums = stackalloc int[many]; var whole = true; for (var k = 0; k < many; k++) { nums[k] = _g[_walkers[k]].Number; whole &= !Partial(nums[k]) && _g[_walkers[k]].Side == Side.Humans; }
            if (whole && rules.LineUp(nums, new Order(kind, -1, to.X, to.Y, Shape: ShapeNow, Then: then, Force: _force), into) is > 0 and var laid) return laid;
        }
        var mid = Vector2.Zero; foreach (var i in _walkers) mid += new Vector2(_g[i].X, _g[i].Z); mid /= many;
        var way = to - mid; var side = way.Length() < 8 ? new Vector2(0, 1) : Vector2.Normalize(new Vector2(-way.Y, way.X)); var all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_walkers); _sortDir = side; _sortBack = false; all.Sort(_byDir);
        if (InLine(kind)) return LineUp(into, kind, mid, to, then); // v0.1.2 (rtsui; the owner's "Many squads, one click")
        var on = way.Length() < 8 ? new Vector2(-1, 0) : Vector2.Normalize(way); var rows = 1; var wide = many; // v0.1.3 (orders, #37): one line across the way, never a block of rows
        _sortDir = on; _sortBack = true; for (var n = 0; n < many; n += rows) all.Slice(n, Math.Min(rows, many - n)).Sort(_byDir);
        // Item 29: side by side by their real widths (as the rules lay each: men x the formation's spacing, a ring's span) plus a 6 m gap, not every 20 m, so big groups never overlap.
        Span<float> col = stackalloc float[Math.Min(wide, 256)]; for (var n = 0; n < many; n++) { var k = Math.Min(n / rows, col.Length - 1); col[k] = MathF.Max(col[k], Width(Partial(_g[_walkers[n]].Number) ? MenOf(_g[_walkers[n]].Number) : _g[_walkers[n]].Able)); }
        var total = 0f; for (var k = 0; k < col.Length; k++) total += col[k] + (k > 0 ? 6 : 0);
        var made = 0; var start = -total / 2; var cx = start; var lastCol = -1;
        for (var n = 0; n < many && made < into.Length; n++)
        {
            var k = Math.Min(n / rows, col.Length - 1); if (k != lastCol) { if (lastCol >= 0) cx += col[lastCol] + 6; lastCol = k; }
            var p = to + side * (cx + col[k] / 2) + on * (((rows - 1) / 2f - n % rows) * 14); into[made++] = new Order(kind, _g[_walkers[n]].Number, p.X, p.Y, Shape: ShapeNow, Then: then, Force: _force);
        }
        return made;
    }
    /// <summary>Several squads (riflemen or Engineers, whole) sent with one plain click in a line or loose order: they stand in one line across the way, each beside the next.</summary>
    private bool InLine(OrderKind kind)
    {
        if (_walkers.Count < 2 || kind is not (OrderKind.Move or OrderKind.Attack) || ShapeNow is Formation.Ring or Formation.Column) return false;
        foreach (var i in _walkers) if (_g[i].Kind is not (GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics) || Partial(_g[i].Number)) return false; return true;
    }
    private readonly (Vector2 A, Vector2 B)[] _line = new (Vector2, Vector2)[256];
    /// <summary>One short line a squad, side by side across the way, each facing the way they go (<see cref="SquadLine.Lay"/>). Walkers are sorted across the way already.</summary>
    private int LineUp(Span<Order> into, OrderKind kind, Vector2 mid, Vector2 to, bool then)
    {
        var many = Math.Min(Math.Min(_walkers.Count, into.Length), _line.Length); Span<float> widths = stackalloc float[many]; for (var n = 0; n < many; n++) widths[n] = MathF.Max(2 * _spaceM, Width(_g[_walkers[n]].Able));
        SquadLine.Lay(mid, to, widths, Rts.LineGap, _line); for (var n = 0; n < many; n++) { var (a, b) = _line[n]; into[n] = new Order(kind, _g[_walkers[n]].Number, a.X, a.Y, b.X, b.Y, What: 1, Shape: ShapeNow, Then: then, Force: _force); }
        return many;
    }
    private float _spaceM = 2.6f, _looseM = 7, _ringM = 4;
    /// <summary>How wide a group of so many men stands for a click in the formation now.</summary>
    private float Width(int men) { men = Math.Max(1, men); return ShapeNow switch { Formation.Ring => 2 * MathF.Max(_ringM, men * _spaceM / MathF.Tau), Formation.Column => 2 * _spaceM, Formation.Loose => (men - 1) * _looseM, _ => (men - 1) * _spaceM }; }
    /// <summary>The one way of sorting groups along a direction, made once (a lambda for each sort would be garbage every frame of a drag).</summary>
    private Vector2 _sortDir; private bool _sortBack; private Comparison<int>? _byDirMade; private Comparison<int> _byDir => _byDirMade ??= ByDir;
    private int ByDir(int a, int b) { var d = Vector2.Dot(new(_g[a].X, _g[a].Z), _sortDir).CompareTo(Vector2.Dot(new(_g[b].X, _g[b].Z), _sortDir)); return _sortBack ? -d : d; }
    private Vector2 _sent; private float _sentAt = -9; private bool _sentWar;

    /// <summary>Who was sent at one bug is sent on as it moves.</summary>
    private void Chase(PlayContext c)
    {
        if (_chase.Count == 0) return; Rechase(c); if (_now - _chaseAt < 1) return; _chaseAt = _now; _drop.Clear(); foreach (var (k, (body, off, force)) in _chase)
        {
            var found = false; foreach (ref readonly var b in c.Battle.Bodies)
            {
                if (b.Id != body) continue; found = b.Act != Act.Dead; var p = new Vector2((float)b.X, (float)b.Z) + off; if (found && Find(k) is >= 0 and var i && Vector2.Distance(p, new(_g[i].ToX, _g[i].ToZ)) > 12 && Vector2.Distance(p, new(_g[i].X, _g[i].Z)) > 35) Give(c, new Order(OrderKind.Attack, k, p.X, p.Y, Force: force)); break;
            }
            if (!found) _drop.Add(k);
        }
        foreach (var k in _drop) _chase.Remove(k);
    }

    /// <summary>v0.3.1 (v031-regroup): a chased bug that moved to another place in the list (its household joined another) has a new Id; the chase follows it (Crowd.MovedNow).</summary>
    private void Rechase(PlayContext c)
    {
        var moves = Crowd.MovedNow.Of(c.Live.Sim); if (moves.Length == 0) return; _drop.Clear(); foreach (var (k, (body, _, _)) in _chase) foreach (ref readonly var m in moves) if (m.Was == body) { _drop.Add(k); break; }
        foreach (var k in _drop) { var (body, off, force) = _chase[k]; foreach (ref readonly var m in moves) if (m.Was == body) body = m.Now; /* oldest first: a chain is followed */ _chase[k] = (body, off, force); }
    }

    // ---- artillery ----

    private void Artillery(PlayContext c, PlayInput input)
    {
        if (input.RightPressed) { _hand = Hand.Free; _fires.Clear(); Take(input); return; }
        switch (_hand)
        {
            case Hand.Aim: if (input.LeftPressed && _at is { } a) { _from = a; _press = input.Mouse; _hand = Hand.Draw; Aim(c, a); if (input.LeftReleased) DrawnFire(c, a); Take(input); } else if (_at is { } p) { _from = null; Aim(c, p); } else _fires.Clear(); break;
            case Hand.Draw: if (c.MapOpen || c.ResearchOpen || input.LeftGone /* v0.3.10: as a call being drawn: he never let go over the ground, so nothing fires */) { _hand = Hand.Aim; _from = null; break; } if (_at is { } b) Aim(c, b); if (input.LeftReleased) { DrawnFire(c, null); Take(input); } break; // v0.3.2 (v032-guns): a Walk's front drawn: next, where it ends (CommandsWalk.cs)
            case Hand.Sure: // Our own are inside: only a hand that stays on it for a second fires.
                if (input.LeftPressed) { _pressOnGround = _at is not null; _press = input.Mouse; _held = 0; } if (!input.LeftDown) { _held = 0; _pressOnGround = false; } else if (_pressOnGround) { _held += input.Dt; if (Vector2.Distance(_press, input.Mouse) > 25 && c.Ground(_press) is { } n) { _from = n; _hand = Hand.Draw; } else if (_held >= HoldSeconds) Shoot(c); } Take(input); break;
        }
    }

    /// <summary>The orders as they would be given now: by the guns in hand, or the howitzers, or the mortars if those can't.</summary>
    private void Aim(PlayContext c, Vector2 to)
    {
        _fires.Clear(); var a = _from ?? to; foreach (var k in _chosen) if (Find(k) is >= 0 and var i && Guns(_g[i])) _fires.Add(FireOrder(k, a, to)); if (_fires.Count > 0) return;
        foreach (var kind in (ReadOnlySpan<GroupKind>)[GroupKind.Howitzers, GroupKind.Mortars]) for (var i = 0; i < _n; i++) if (Mine(_g[i]) && _g[i].Kind == kind && _g[i].Able >= 2) { var o = FireOrder(_g[i].Number, a, to); if (_fires.Count == 0) _fires.Add(o); else if (c.Battle.Guess(o).Can && (!c.Battle.Guess(_fires[0]).Can || Later(c, _fires[0]) && !Later(c, o))) _fires[0] = o; }
    }
    /// <summary>These guns still have shells to send where they were told before: this comes after it. A new order would otherwise undo the old one, and who clicks fast would never see a shell.</summary>
    private bool Later(PlayContext c, in Order o) { if (o.Kind != OrderKind.Fire || c.Battle.Firing(o.Group) is not { Busy: true, Smoke: false, Left: >= 0 }) return false; var n = 0; foreach (var w in _next) if (w.Group == o.Group) n++; return n < 4; }
    private Order FireOrder(int group, Vector2 a, Vector2 b) => new(_smoke ? OrderKind.Smoke : _aimShape switch { AimShape.Walk => OrderKind.FireWalk, AimShape.Hold => OrderKind.FireHold, _ => OrderKind.Fire }, group, a.X, a.Y, b.X, b.Y, !_smoke && _aimShape == AimShape.Walk ? _walkSteps : (int)_size); // v0.3.2 (v032-guns, G04): the aim's shape (Z, C, V): a Walk's What is its steps

    private void Fire(PlayContext c, Vector2? to)
    {
        if (!_smoke && _aimShape == AimShape.Walk && _hand is not (Hand.WalkEnd or Hand.Sure)) { Say(WalkOnGround); return; } // v0.3.2 (v032-guns, contract decision 3): a Walk needs a front and an end: not from the small map
        if (to is { } t) Aim(c, t); var can = false; var ours = 0; var why = "No guns"; foreach (var o in _fires) { var g = c.Battle.Guess(o); if (g.Can) { can = true; ours += g.Ours; } else why = g.Why; }
        if (!can) { Say(why); _hand = Hand.Aim; _from = null; return; } if (ours > 0 && !_smoke) { _hand = Hand.Sure; _held = 0; _pressOnGround = false; return; } Shoot(c);
    }

    /// <summary>Guns nobody had selected go back to the computer when they have fired what was asked, so they don't stand idle for the rest of the battle.</summary>
    private void Return(PlayContext c)
    {
        for (var i = 0; i < _next.Count; i++) if (_next[i] is var o && c.Battle.Firing(o.Group) is var fn && (!fn.Busy || fn.Laid)) { _next.RemoveAt(i); Give(c, o); return; } // v0.3.2 (v032-guns): a Hold laid and waiting doesn't keep the next order back
        for (var i = _lent.Count - 1; i >= 0; i--) if (!c.Battle.Firing(_lent[i]).Busy) { Give(c, new Order(OrderKind.Auto, _lent[i])); _lent.RemoveAt(i); }
    }

    private void Shoot(PlayContext c)
    {
        var sure = _hand == Hand.Sure; var walkGuns = -1; // v0.3.2 (v032-guns, G04): given from the one-second hold, a Hold or a Walk fires with ours inside (Force)
        foreach (var f in _fires)
        {
            var o = sure && f.Kind is OrderKind.FireHold or OrderKind.FireWalk ? f with { Force = true } : f; if (o.Kind == OrderKind.FireWalk && walkGuns < 0) walkGuns = o.Group;
            var later = Later(c, o); if (later) _next.Add(o); else { _next.RemoveAll(w => w.Group == o.Group); Give(c, o); } var mine = _chosen.Contains(o.Group) || Find(o.Group) is >= 0 and var i && _g[i].Player && !_lent.Contains(o.Group); if (!mine && !_lent.Contains(o.Group)) _lent.Add(o.Group); if (later) Say("Queued"); else if (!mine && _size != FireSize.UntilTold) Say("On its way");
        }
        if (walkGuns >= 0) FollowWalk(c, walkGuns); else if (_fires.Count > 0 && _fires[0].Kind == OrderKind.FireHold) Say(HoldSaid); // v0.3.2 (v032-guns): the walkers in hand follow the walk (CommandsWalk.cs)
        _hand = Hand.Free; _held = 0; _from = null; _fires.Clear();
    }

    // ---- Single men (item 24; v0.1.1 A3.1, the owner). The hand holds whole groups (_chosen) or single men (_men, body Ids, sorted, at most 64; no garbage). A group with men in
    // hand is "partial": it stands in _chosen too, so that every panel sees who is meant. An order to it goes to those men alone (Order.Man, CommandsIntent.cs Give): they stay in their
    // squad. Only Ctrl+number splits men off as a new squad (Loose with a number). Squad icons (cards and map signs) always take the whole squad or band. Only riflemen and Engineers
    // are taken as men; guns, crews, trucks, workers, Construction Vehicles and tanks stay whole.

    private readonly int[] _men = new int[64], _menGroup = new int[64], _partial = new int[64], _partialNew = new int[64], _convert = new int[64], _made = new int[32]; private readonly bool[] _menSeen = new bool[64];
    private int _menN, _partialN, _clickedMan = -1; private float _splitAt = -9;
    /// <summary>Labourers are in hand (v0.3.2, v032-workers: picked one by one, CommandsLabour.cs; before, the whole pool at once).</summary>
    private bool _workers => _handsN > 0;
    /// <summary>Loose men in hand (body Ids), for the panel and the tests.</summary>
    public ReadOnlySpan<int> Men => _men.AsSpan(0, _menN);
    public bool Workers => _workers;
    private const int RoleHand = 14; // Battle/State.cs Role.Hand: a worker

    /// <summary>The man T takes: the one clicked last if he is in hand, else the first single man in hand; -1: none.</summary>
    private int ChosenMan() => _menN == 0 ? _truckN > 0 ? _trucks[0] : -1 /* v0.1.1 (owed-window): T drives the cargo truck in hand */ : _clickedMan >= 0 && ManAt(_clickedMan) >= 0 ? _clickedMan : _men[0];
    /// <summary>How many single men of this group are in hand.</summary>
    private int MenOf(int g) { var n = 0; for (var k = 0; k < _menN; k++) if (_menGroup[k] == g) n++; return n; }
    private bool Partial(int g) { for (var k = 0; k < _partialN; k++) if (_partial[k] == g) return true; return false; }
    private int ManAt(int id) => Array.BinarySearch(_men, 0, _menN, id);
    /// <summary>Riflemen and Engineers are taken man by man, in a war (a plain battle has no free squad slots to split them into).</summary>
    private bool ManKind(int g) => _inWar && Find(g) is >= 0 and var i && _g[i].Side == Side.Humans && _g[i].Kind is GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics;
    private static bool IsWorker(PlayContext c, int body) { foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) return b.Side == Side.Humans && _me == Side.Humans /* v0.2.1 */ && b.Role == RoleHand && b.Act != Act.Dead; return false; }

    private void ClearAll() { _chosen.Clear(); _menN = _partialN = 0; _handsN = 0; _truckN = 0; _airHand = 0; /* v0.3.10 (v0310-hand) */ }

    /// <summary>A whole group into the hand: any men of it in hand are now the whole of it.</summary>
    private void Whole(int g)
    {
        _handsN = 0; _truckN = 0; var n = 0; for (var k = 0; k < _menN; k++) if (_menGroup[k] != g) { _men[n] = _men[k]; _menGroup[n] = _menGroup[k]; n++; } _menN = n;
        n = 0; for (var k = 0; k < _partialN; k++) if (_partial[k] != g) _partial[n++] = _partial[k]; _partialN = n; _chosen.Add(g);
    }

    /// <summary>One man into the hand. False: the hand is full.</summary>
    private bool AddMan(int id, int g)
    {
        _handsN = 0; _truckN = 0; var at = ManAt(id); if (at >= 0) return true; if (_menN == _men.Length) return false; at = ~at;
        Array.Copy(_men, at, _men, at + 1, _menN - at); Array.Copy(_menGroup, at, _menGroup, at + 1, _menN - at); _men[at] = id; _menGroup[at] = g; _menN++;
        if (!Partial(g) && _partialN < _partial.Length) _partial[_partialN++] = g; _chosen.Add(g); return true;
    }
    private void RemoveManAt(int k) { Array.Copy(_men, k + 1, _men, k, _menN - k - 1); Array.Copy(_menGroup, k + 1, _menGroup, k, _menN - k - 1); _menN--; }

    /// <summary>A click on one of our riflemen or Engineers: him only. Shift adds him or takes him out; Ctrl every man of his job on screen; twice: him, and the camera follows him.</summary>
    private void ClickBody(PlayContext c, int body, int group, PlayInput input)
    {
        var broken = false; byte role = 0; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) { broken = b.Broken; role = b.Role; break; }
        if (broken) { Say("He is running"); return; } // broken men can't be selected (the owner, item 31 answers)
        if (input.Ctrl) { SameJob(c, role, input.Shift); _clickedMan = -1; return; }
        var twice = body == _clickedMan && _now - _lastClick < DoubleClick; _clickedMan = body; _clicked = -1; _lastClick = _now;
        if (twice) { ClearAll(); AddMan(body, group); FollowBody(c, body); return; }
        if (!input.Shift) { ClearAll(); AddMan(body, group); return; }
        var k = ManAt(body); if (k >= 0) { RemoveManAt(k); return; } ToMen(c); if (!AddMan(body, group)) Say($"{_men.Length} men at most");
    }

    /// <summary>Men are added while whole riflemen or Engineers squads are in hand: those squads turn into their men, also the men inside an aircraft: he took that squad on purpose, and one left out here would stay whole in the hand.</summary>
    private void ToMen(PlayContext c)
    {
        var n = 0; foreach (var g in _chosen) if (n < _convert.Length && ManKind(g) && !Partial(g)) _convert[n++] = g; if (n == 0) return;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || (b.Act == Act.Dead || b.Downed) || b.Broken) continue; var g = c.Battle.GroupOf(b.Id); if (Array.IndexOf(_convert, g, 0, n) < 0) continue; if (!AddMan(b.Id, g)) break;
        }
    }

    /// <summary>Men from a box: a riflemen or Engineers squad wholly inside is taken whole, the rest man by man.</summary>
    private void TakeMen(PlayContext c, ReadOnlySpan<int> ids)
    {
        if (ids.Length == 0) return; Span<int> groups = stackalloc int[64]; Span<int> inside = stackalloc int[64]; Span<int> all = stackalloc int[64]; var gn = 0;
        foreach (var id in ids) { var g = c.Battle.GroupOf(id); if (g < 0 || !ManKind(g)) continue; var at = groups[..gn].IndexOf(g); if (at < 0) { if (gn == groups.Length) continue; at = gn++; groups[at] = g; inside[at] = all[at] = 0; } inside[at]++; }
        foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != Side.Humans || (b.Act == Act.Dead || b.Downed) || b.Broken) continue; var at = groups[..gn].IndexOf(c.Battle.GroupOf(b.Id)); if (at >= 0) all[at]++; }
        var men = false; for (var k = 0; k < gn; k++) if (inside[k] < all[k]) men = true; if (men) ToMen(c); var full = false;
        for (var k = 0; k < gn; k++) if (inside[k] >= all[k] && !Partial(groups[k])) Whole(groups[k]);
        foreach (var id in ids) { var g = c.Battle.GroupOf(id); var at = groups[..gn].IndexOf(g); if (at < 0 || inside[at] >= all[at] && !Partial(g)) continue; if (!AddMan(id, g)) { full = true; break; } }
        if (full) Say($"{_men.Length} men at most");
    }

    /// <summary>Ctrl+click: every man of this job on screen (Shift: added).</summary>
    private void SameJob(PlayContext c, byte role, bool add)
    {
        if (!add) ClearAll(); else ToMen(c); var full = false;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Role != role || (b.Act == Act.Dead || b.Downed) || b.Broken || InCraft(b) || !Seen(c, (float)b.X, (float)b.Z, b.Lift + 0.9f)) continue; var g = c.Battle.GroupOf(b.Id); if (g < 0 || !ManKind(g)) continue;
            if (!AddMan(b.Id, g)) { full = true; break; }
        }
        if (full) Say($"{_men.Length} men at most"); c.Deeds.Did("select job");
    }

    /// <summary>Ctrl+click on a gun, crew, truck or Plough: every group of that kind on screen (Shift: added).</summary>
    private void KindOnScreen(PlayContext c, int group, bool add)
    {
        if (Find(group) is not (>= 0 and var at)) return; var kind = _g[at].Kind; if (!add) ClearAll();
        for (var i = 0; i < _n; i++) if (Mine(_g[i]) && _g[i].Kind == kind && _g[i].Able > 0 && Seen(c, _g[i].X, _g[i].Z, 1)) Whole(_g[i].Number);
    }

    /// <summary>A map point is on the window as last drawn.</summary>
    private bool Seen(PlayContext c, float x, float z, float lift)
    {
        if (_eye == default) return false; var v = Vector4.Transform(c.Live.Place(x, z, lift), _eye); if (v.W < 0.3f) return false; var p = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui; return p.X >= 0 && p.Y >= 0 && p.X <= _ui.X && p.Y <= _ui.Y;
    }

    /// <summary>Every frame: men who died, went down, ran or left the battle leave the hand; the groups with men in hand stand in _chosen. Changes the set only when something changed.</summary>
    private void MenTick(PlayContext c)
    {
        HandsTick(c); // v0.3.2 (v032-workers): the labourers in hand, and what they carry (CommandsLabour.cs)
        if (_menN > 0)
        {
            Array.Clear(_menSeen, 0, _menN); foreach (ref readonly var b in c.Battle.Bodies)
            {
                if (b.Side != Side.Humans && !_bugs) continue; var k = ManAt(b.Id); if (k < 0 || (b.Act == Act.Dead || b.Downed) || b.Broken) continue; var g = c.Battle.GroupOf(b.Id); if (g < 0) continue; _menSeen[k] = true; _menGroup[k] = g;
            }
            var n = 0; for (var k = 0; k < _menN; k++) if (_menSeen[k]) { _men[n] = _men[k]; _menGroup[n] = _menGroup[k]; n++; } _menN = n;
        }
        var pn = 0; for (var k = 0; k < _menN; k++) if (_partialNew.AsSpan(0, pn).IndexOf(_menGroup[k]) < 0) _partialNew[pn++] = _menGroup[k];
        for (var k = 0; k < _partialN; k++) if (_partialNew.AsSpan(0, pn).IndexOf(_partial[k]) < 0) _chosen.Remove(_partial[k]);
        for (var k = 0; k < pn; k++) if (!Partial(_partialNew[k])) _chosen.Add(_partialNew[k]);
        _partialNew.AsSpan(0, pn).CopyTo(_partial); _partialN = pn;
    }

    /// <summary>Ctrl+number on single men: they split off as new squads (Detach), which are then the hand, whole. Groups whose every man is in hand are simply taken whole.
    /// Without a number (any other order) nobody splits off: the men take orders alone and stay in their squads (v0.1.1, A3.1). False: nobody could be split off.</summary>
    private bool Loose(PlayContext c, int number = 0)
    {
        if (_menN == 0 || number == 0) return true; Span<int> all = stackalloc int[64]; Span<int> picked = stackalloc int[64]; all[.._partialN].Clear(); picked[.._partialN].Clear();
        foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != Side.Humans || (b.Act == Act.Dead || b.Downed) || b.Broken) continue; var at = _partial.AsSpan(0, _partialN).IndexOf(c.Battle.GroupOf(b.Id)); if (at >= 0) all[at]++; }
        for (var k = 0; k < _menN; k++) { var at = _partial.AsSpan(0, _partialN).IndexOf(_menGroup[k]); if (at >= 0) picked[at]++; }
        var sent = 0; for (var k = 0; k < _menN; k++) { var at = _partial.AsSpan(0, _partialN).IndexOf(_menGroup[k]); if (at < 0 || picked[at] >= all[at]) continue; c.Battle.Give(new Order(OrderKind.Detach, _men[k], What: number)); sent++; }
        if (sent == 0) { _menN = _partialN = 0; return true; } // every man of their squads: those squads, whole
        c.Battle.Give(new Order(OrderKind.Detach, -1, What: number)); var made = c.Battle.CopyMade(_made); var why = c.Battle.DetachWhy;
        if (made == 0) { Say(why == "" ? "Nobody could be split off" : why); return false; }
        for (var k = 0; k < _partialN; k++) if (picked[k] < all[k]) _chosen.Remove(_partial[k]); _menN = _partialN = 0; _handsN = 0;
        for (var k = 0; k < made; k++) _chosen.Add(_made[k]); _n = c.Battle.CopyGroups(_g); _splitAt = _now; _seek = true; _lastSplit = sent;
        Say(why != "" ? why : $"{Names(made)} made, on key {number % 10}: {sent} {(sent == 1 ? "man" : "men")}"); return true; // v011b note 38: the key it is on, as its name is its own number
    }
    private int _lastSplit;
    private string Names(int made) { var s = ""; for (var k = 0; k < made; k++) if (Find(_made[k]) is >= 0 and var i) s += (s == "" ? "" : k == made - 1 ? " and " : ", ") + NameOf(_g[i]); return s == "" ? "a new squad" : s; }

    /// <summary>Ctrl+number with loose men in hand: they become a new squad (or squads: more than a squad's places make a band, riflemen and Engineers two), saved as that number
    /// together with the whole groups in hand.</summary>
    private void MakeSquad(PlayContext c, int k)
    {
        if (!Loose(c, k)) return; _saved[k] = [.. _chosen]; c.Deeds.Did("group save"); c.Deeds.Did("make squad");
    }

    // ---- Item 31: a double click selects and the camera follows (PlayCamera.Following). Moving the camera yourself, a jump, or Esc ends it; zooming and turning don't.

    /// <summary>The player's hand on the camera (PlayApp gives it); without it a double click only looks once.</summary>
    public PlayCamera? CameraHand { get; set; }
    private int _followBody = -1, _followGroup = -1; private PlayContext? _fc; private Func<Vector2?>? _followAt; private string _followWords = "";
    /// <summary>The camera follows what a double click chose.</summary>
    public bool Following => CameraHand is { } h && _followAt is not null && ReferenceEquals(h.Following, _followAt);

    private void FollowBody(PlayContext c, int body) { _followBody = body; _followGroup = -1; StartFollow(c, $"Following: {(Find(c.Battle.GroupOf(body)) is >= 0 and var i ? "a man of " + NameOf(_g[i]) : "him")} (Esc)"); }
    private void FollowGroup(PlayContext c, int group) { _followGroup = group; _followBody = -1; StartFollow(c, $"Following: {(Find(group) is >= 0 and var i ? NameOf(_g[i]) : "them")} (Esc)"); }
    private void StartFollow(PlayContext c, string words)
    {
        _fc = c; _followWords = words; c.Deeds.Did("follow"); if (CameraHand is not { } h) { if (FollowAt() is { } at) c.Camera.Focus = c.Live.Place(at.X, at.Y); return; } _followAt ??= FollowAt; h.Following = _followAt;
    }
    private void StopFollow() { if (Following) CameraHand!.Following = null; }

    /// <summary>Where what is followed is drawn now; null when it is gone (the camera then stops following).</summary>
    private Vector2? FollowAt()
    {
        if (_fc is not { } c) return null; if (_followBody < 0 && _followGroup < 0) return CraftSpot(c, _followCraft); /* v0.3.10 (v0310-hand) */ var sum = Vector2.Zero; var n = 0;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (_followBody >= 0) { if (b.Id != _followBody) continue; return b.Act == Act.Dead ? null : Where(c, b); }
            if (b.Act == Act.Dead || b.Side != _me && !_bugs || c.Battle.GroupOf(b.Id) != _followGroup) continue; sum += Where(c, b); n++;
        }
        return n > 0 ? sum / n : null;
    }

    public void Dispose() { }
}
