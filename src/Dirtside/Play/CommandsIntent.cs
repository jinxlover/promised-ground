using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// What a right click does where the mouse is, decided once a frame (Z-critic 7: one place decides). The badge by the pointer and RightDown read the same answer, so the badge never lies.
// Precedence: a bug: attack it; a door that takes them (bunker, truck): go in; our own squad in hand: face (drag); another group of ours: follow it; a building in hand and no squad:
// its meeting point; a Plough in hand over an unfinished outline: dig it (Mend); the ground: go there, with a faint shield for the cover most of the men would find. Build 3 items 17, 18, 8, 6, 15, 22.
// Every number from data/interface.json (InterfaceData). Nothing here makes garbage in a frame: buffers are made once, the selection is read over the groups, not through the SortedSet.
public sealed partial class Commands
{
    private enum Want : byte { None, Attack, Enter, Face, Follow, Rally, Mend, Move, Shells }
    private Want _want; private int _wantBug = -1, _wantUnder = -1, _wantHouse = -1, _rMend = -1, _able, _hoverSel = int.MinValue; private bool _rEnter;
    private EnterGuess _door; private CoverLevel _cover; private Vector2 _hoverAt = new(float.NaN); private float _hoverTime = -9;
    private readonly Order[] _hoverPlan = new Order[16]; private readonly PostGuess[] _hoverGhosts = new PostGuess[512], _going = new PostGuess[512]; private readonly List<int> _parted = new(128);
    private static InterfaceData Look => InterfaceData.Now;

    /// <summary>Build 5 (C0, critic C5; OWNER: the place-rules track, wave 3): the one cursor that shows what a click does. Hammer: build or repair at a site; Wrench: mend a vehicle at a
    /// repair depot; Enter: get in; Attack: a bug; Clear: a wreck or a ruin. Every tool asks CursorNow; until place-rules fills it in it follows today's badge.</summary>
    public enum IntentCursor : byte { None, Hammer, Wrench, Enter, Attack, Clear }
    /// <summary>The one cursor for the current answer. Stub: Attack, Enter and Mend (as the hammer) from today's right-click answer; the rest none.</summary>
    public IntentCursor CursorNow => _want switch { Want.Attack => IntentCursor.Attack, Want.Enter => IntentCursor.Enter, Want.Mend => IntentCursor.Hammer, _ => IntentCursor.None };

    /// <summary>For tests and scripts: what a right click here would do now (Attack, Enter, Face, Follow, Rally, Mend, Move, Shells, None).</summary>
    public string IntentNow => _want.ToString();
    /// <summary>For tests and scripts: the last order the hands gave, places of single men (Post) left out.</summary>
    public Order LastOrder { get; private set; }
    /// <summary>For tests: this group has a card on the strip.</summary>
    public bool OnStrip(int group) { Layout(); for (var k = 0; k < _cells; k++) if (_g[_cellOf[k]].Number == group) return true; return false; }

    private void Give(PlayContext c, in Order o) { c.Battle.Give(o); if (o.Kind != OrderKind.Post) LastOrder = o; }

    /// <summary>Hints by the cursor (the badges): the player's option on the menu's keys page.</summary>
    private static bool Hints(PlayContext c) => c.Map.Hints;

    /// <summary>What a right click at this place on the window would do now. The door and the shield ask the rules, at most 8 times a second and only when the mouse has moved a metre (force: ask now).</summary>
    public void Hover(PlayContext c, Vector2 mouse, bool force = false)
    {
        _want = Want.None; _wantBug = _wantHouse = -1; _wantUnder = Under(c, mouse, out _); var at = c.Ground(mouse);
        if (_chosen.Count == 0) { if (at is { } r && c.ChosenBuilding >= 0 && SendsTroops(c, c.ChosenBuilding)) { _want = Want.Rally; _wantHouse = House(c, r); } return; }
        var bug = BugAt(c, mouse); if (bug >= 0) { _want = Want.Attack; _wantBug = bug; return; }
        var walkers = Walkers(_hoverPlan.Length); if (walkers == 0) { _door = default; _hoverSel = int.MinValue; } else if (at is { } p) Ask(c, p, force);
        if (walkers > 0 && at is not null && _door.Can) { _want = Want.Enter; return; }
        if (_wantUnder >= 0 && _chosen.Contains(_wantUnder)) { _want = Want.Face; return; }
        if (_wantUnder >= 0 && Find(_wantUnder) is >= 0 and var i && _g[i].Kind is GroupKind.Squad or GroupKind.Vehicle or GroupKind.Engineers && _g[i].Side == Side.Humans) { _want = Want.Follow; return; }
        if (at is not { } q) return;
        if (Ploughs() && House(c, q) is >= 0 and var h && c.War is { } w && w.Building(h, out var b) && b.Built < 1) { _want = Want.Mend; _wantHouse = h; return; }
        _want = walkers > 0 ? Want.Move : Want.Shells;
    }

    /// <summary>The door and the shield for the walkers in hand at this ground point: the rules' own answers (CanEnter, and the very ghosts a click would make).</summary>
    private void Ask(PlayContext c, Vector2 p, bool force)
    {
        var moved = !(Vector2.DistanceSquared(p, _hoverAt) < 1); if (!force && _hoverSel == _chosenWas && (!moved || _now - _hoverTime < 0.125f)) return; _hoverAt = p; _hoverTime = _now; _hoverSel = _chosenWas;
        _door = default; _able = 0; foreach (var i in _walkers)
        {
            _able += _g[i].Able; var e = c.Battle.CanEnter(_g[i].Number, p.X, p.Y);
            if (e.Can) { if (!_door.Can || e.Fit > _door.Fit) _door = e; } else if (!_door.Can && _door.Why is not { Length: > 0 } && e.Why is { Length: > 0 }) _door = e;
        }
        var n = Spread(_hoverPlan, OrderKind.Move, p, false); var men = n == 0 ? 0 : c.Battle.CopyPosts(_hoverPlan.AsSpan(0, n), _hoverGhosts); int open = 0, low = 0, high = 0;
        for (var k = 0; k < men; k++) switch (_hoverGhosts[k].Trench ? CoverLevel.High : _hoverGhosts[k].Level) { case CoverLevel.High: high++; break; case CoverLevel.Low: low++; break; default: open++; break; }
        _cover = open >= low && open >= high ? CoverLevel.Open : low >= high ? CoverLevel.Low : CoverLevel.High; // what most men get; a tie says the lesser
    }

    private bool Ploughs() { for (var i = 0; i < _n; i++) if (_g[i].Kind == GroupKind.Plough && _chosen.Contains(_g[i].Number)) return true; return false; }

    /// <summary>The ship and the gun works send out who they make: they have a meeting point.</summary>
    public static bool SendsTroops(PlayContext c, int building)
    {
        if (c.War is not { } w || !w.Building(building, out var b) || b.Side != Side.Humans || b.Ruin || b.Kind >= w.BuildingKinds.Count) return false; var k = w.BuildingKinds[b.Kind]; if (k.Does == Purpose.Headquarters) return true;
        for (var i = 0; i < w.Recipes.Count; i++) if (w.Recipes[i].Building == k.Name && w.Recipes[i].Makes == Good.None) return true; return false; // a recipe that makes no goods raises people (the gun truck)
    }

    /// <summary>Right click with a building in hand and no squad: its meeting point. On one of our buildings: they go to that building (What = its number + 1).</summary>
    private void Rally(PlayContext c)
    {
        if (_at is not { } p) return; var house = _wantHouse == c.ChosenBuilding ? -1 : _wantHouse; Give(c, new Order(OrderKind.Rally, c.ChosenBuilding, p.X, p.Y, What: house + 1)); c.Deeds.Did("rally");
        _sent = p; _sentAt = _now; _sentWar = false; Say(house >= 0 ? "Meeting point: new people go to that building" : "Meeting point set: new people go there");
    }

    /// <summary>The door said yes: every walker in hand is told to go into what stands there (Move, What 2). The rules choose who fits; the rest take cover around it.</summary>
    private void GoIn(PlayContext c)
    {
        if (_rAt is not { } p) return; Walkers(int.MaxValue); foreach (var i in _walkers) { var k = _g[i].Number; _chase.Remove(k); Give(c, new Order(OrderKind.Move, k, p.X, p.Y, What: 2, Then: _then)); }
        c.Deeds.Did("order enter"); _sent = p; _sentAt = _now; _sentWar = false; Say(_door.Truck ? "They get on the truck" : _door.Fit < _able ? "Not all fit: the rest take cover around it" : "They go in");
    }

    /// <summary>A Plough in hand, an unfinished outline under the mouse: the Ploughs dig it.</summary>
    private void Mend(PlayContext c, int building)
    {
        var n = 0; for (var i = 0; i < _n; i++) if (_g[i].Kind == GroupKind.Plough && _chosen.Contains(_g[i].Number)) { Give(c, new Order(OrderKind.Mend, _g[i].Number, What: building)); n++; }
        if (n > 0) { c.Deeds.Did("order mend"); Say("The Plough digs this outline"); }
    }

    // ---- J and K: bands (item 6). Any number of squads of one kind; the rules keep the band (BattleSim.Bands.cs).

    /// <summary>Null when J can join what is in hand; otherwise why not, for the greyed button and the message.</summary>
    private string? JoinWhy()
    {
        var n = 0; var kind = GroupKind.Squad; var mixed = false; for (var i = 0; i < _n; i++)
        {
            if (!_chosen.Contains(_g[i].Number)) continue; var k = _g[i].Kind; if (k is not (GroupKind.Squad or GroupKind.Engineers) || _g[i].Side != Side.Humans) return "Only rifle squads and Engineers join; guns, gun trucks and Ploughs don't";
            if (n++ == 0) kind = k; else if (k != kind) mixed = true;
        }
        return n < 2 ? "Select two or more squads of one kind to join them" : mixed ? "Only squads of one kind join: rifles with rifles, Engineers with Engineers" : null;
    }

    private void JoinChosen(PlayContext c)
    {
        if (JoinWhy() is { } why) { Say(why); return; } var head = int.MaxValue; var squads = 0; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number)) { head = Math.Min(head, _g[i].Number); squads += Math.Max(1, _g[i].Squads); }
        for (var i = 0; i < _n; i++) if (_g[i].Number != head && _chosen.Contains(_g[i].Number)) Give(c, new Order(OrderKind.Join, head, What: _g[i].Number));
        _chosen.Clear(); _chosen.Add(head); _seek = true; c.Deeds.Did("join"); Say($"{squads} squads fight as one now. {KeyMap.Shown(_map["part"])}: split them again");
    }

    private string? PartWhy() { for (var i = 0; i < _n; i++) if (_g[i].Squads > 1 && _chosen.Contains(_g[i].Number)) return null; return "Nothing in hand is joined"; }

    /// <summary>K: every joined squad in hand falls apart; all its squads stay in hand.</summary>
    private void PartChosen(PlayContext c)
    {
        if (PartWhy() is { } why) { Say($"{why}. {KeyMap.Shown(_map["join"])} joins squads of one kind"); return; } _parted.Clear(); Span<int> band = stackalloc int[128];
        for (var i = 0; i < _n; i++) if (_g[i].Squads > 1 && _chosen.Contains(_g[i].Number)) { var m = c.Battle.CopyBand(_g[i].Number, band); Give(c, new Order(OrderKind.Part, _g[i].Number)); for (var k = 0; k < m; k++) _parted.Add(band[k]); }
        foreach (var k in _parted) _chosen.Add(k); c.Deeds.Did("part"); Say("Split: each squad stands on its own again");
    }

    // ---- What the hands show by the pointer and on the ground

    /// <summary>Shift held: where the squads in hand that are on their way will stand, each man facing the way he will face, fainter than the ghosts of a new order (item 15).</summary>
    private void Going(PlayContext c, IUi ui, bool far, int known)
    {
        var away = Look.Going.AwayMetres; var alpha = Look.Going.Alpha; for (var i = 0; i < _n; i++)
        {
            ref var g = ref _g[i]; if (Guns(g) || g.Kind == GroupKind.Vehicle || !_chosen.Contains(g.Number) || Vector2.Distance(new(g.X, g.Z), new(g.ToX, g.ToZ)) <= away) continue;
            var n = c.Battle.CopyGoing(g.Number, _going); for (var k = 0; k < n; k++) DrawGhost(c, ui, _going[k], alpha, far, known);
        }
    }

    private static readonly Vector4 Backing = new(0.012f, 0.012f, 0.014f, 0.6f), High = new(0.35f, 0.85f, 0.4f, 1), Low = new(0.95f, 0.06f, 0.03f, 1), BoneInk = new(0.85f, 0.83f, 0.76f, 1);
    private string _fitText = ""; private int _fitN = -1;

    /// <summary>One small badge beside the pointer: the open door, the shut door and why, the meeting-point flag, "Dig", or the faint cover shield. Hidden over panels, the strip and bugs, while dragging, from far, and with hints off.</summary>
    private void Badge(PlayContext c, IUi ui)
    {
        if (_hand != Hand.Free || _want is Want.None or Want.Attack or Want.Face or Want.Follow or Want.Shells || _at is null || c.Camera.ViewWidthMetres > 480 || !Hints(c)) return;
        var b = Look.Badge; var s = b.Size / 16f; var at = _mouse + new Vector2(b.OffsetX, b.OffsetY);
        switch (_want)
        {
            case Want.Enter: Door(ui, at, s, true); if (_door.Fit < _able) { if (_fitN != _door.Fit) { _fitN = _door.Fit; _fitText = $"{_door.Fit} go in"; } Under_(ui, at, s, _fitText, BoneInk); } return;
            case Want.Rally: ui.Box(at - new Vector2(3, 3) * s, new Vector2(16, 22) * s, Backing, 3); ui.Line2(at + new Vector2(2, 0) * s, at + new Vector2(2, 16) * s, BoneInk with { W = 0.9f }, 1.6f * s); ui.Box(at + new Vector2(3, 0) * s, new Vector2(9, 6) * s, Orange, 1); return;
            case Want.Mend: Under_(ui, at - new Vector2(0, 18) * s, s, "Dig this", Amber); return;
            case Want.Move:
                if (!_door.Can && _door.Why is { Length: > 0 } why) { Door(ui, at, s, false); Under_(ui, at, s, why, Red); return; }
                Shield(ui, at, s, b); return;
        }
    }

    private static void Under_(IUi ui, Vector2 at, float s, string text, Vector4 ink) { var wide = text.Length * 6.6f + 10; ui.Box(at + new Vector2(-4, 21) * s, new Vector2(wide, 17), Backing, 3); ui.TextAt(at + new Vector2(0, 22) * s, text, ink, 12); }

    /// <summary>STAND-IN door: a frame, its leaf swung out and an arrow going in; shut: the leaf closed and a red stroke across.</summary>
    private static void Door(IUi ui, Vector2 at, float s, bool open)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var ink = BoneInk with { W = 0.9f }; var w = 1.6f * s; ui.Box(P(-7, -2), new Vector2(26, 20) * s, Backing, 3);
        ui.Line2(P(0, 0), P(11, 0), ink, w); ui.Line2(P(11, 0), P(11, 16), ink, w); ui.Line2(P(0, 16), P(11, 16), ink, w); ui.Line2(P(0, 0), P(0, 16), ink, w);
        if (open) { ui.Line2(P(0, 0), P(-5, 3), ink, w); ui.Line2(P(-5, 3), P(-5, 18), ink, w); ui.Line2(P(-5, 18), P(0, 16), ink, w); ui.Line2(P(17, 8), P(6, 8), ink, w); ui.Line2(P(6, 8), P(9, 5), ink, w); ui.Line2(P(6, 8), P(9, 11), ink, w); return; }
        ui.Box(P(1.5f, 1.5f), new Vector2(8, 13) * s, BoneInk with { W = 0.45f }, 0); ui.Line2(P(-3, 18), P(14, -2), Low with { W = 0.95f }, 2.2f * s);
    }

    /// <summary>STAND-IN shield (a heater shield 10 by 12): green for high cover, red for low, a hollow outline in the open. Faint, as the owner asked.</summary>
    private void Shield(IUi ui, Vector2 at, float s, BadgeData b)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var tint = _cover == CoverLevel.High ? High : _cover == CoverLevel.Low ? Low : BoneInk;
        var line = tint with { W = _cover == CoverLevel.Open ? b.Open : b.Outline }; var w = 1.4f * s;
        if (_cover != CoverLevel.Open) { var fill = tint with { W = b.Fill }; ui.Box(P(0, 0), new Vector2(10, 6) * s, fill, 1); for (var k = 0; k < 6; k++) { var half = 5 * (1 - (k + 0.5f) / 6); ui.Line2(P(5 - half, 6.5f + k), P(5 + half, 6.5f + k), fill, 1.1f * s); } }
        ui.Line2(P(0, 0), P(10, 0), line, w); ui.Line2(P(10, 0), P(10, 6), line, w); ui.Line2(P(10, 6), P(5, 12), line, w); ui.Line2(P(5, 12), P(0, 6), line, w); ui.Line2(P(0, 6), P(0, 0), line, w);
    }
}
