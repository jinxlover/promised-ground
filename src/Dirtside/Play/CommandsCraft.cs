using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 5.6, 5.7, docs/CONTROLS.md 1n): the hand on one aircraft. A click on it, or on its circle or the end of its route, takes it; a second click follows it. A right
// click on the ground or a map moves its circle, or the far end of its route (CraftDo). It can't be boxed, taken with others or put on a number. With a Medic team in hand a right click on a Lifter Mach 1 is "Medics aboard":
// a Move with What 2, sent only when the rules say they would go aboard that very aircraft (EnterGuess.Craft). Its panel is WarPanels.Craft.cs, its gun by hand DirectPart.Air.cs. No garbage in a frame.
public sealed partial class Commands
{
    private int _airHand, _followCraft, _airClicked; private float _airClickedAt = -9;
    private int _airToldN; private Vector2 _airTold; private float _airTill; private long _airToldAt; private const int AirTicks = 5; // where a circle or a route was told to go, until the rules have moved it (or not): so many seconds, and ticks, as nothing is seen to move in a pause
    private static readonly string[] FollowAir = ["Following: Sparrow (Esc)", "Following: Billygoat (Esc)", "Following: Lifter Mach 1 (Esc)"], AirKeys = ["craft hand", "craft over"];
    private static CraftHandLook Air => InterfaceData.Now.Craft;

    /// <summary>The aircraft in hand, 0 none (for scripts).</summary>
    public int AircraftInHand => _airHand;

    /// <summary>Each frame, before anything is chosen: one that is lost leaves the hand; which one is under the mouse; what a panel asked for; whether the rules moved what they were told to move.</summary>
    private void CraftTick(PlayContext c, PlayInput input)
    {
        var hand = CraftHand.Of(c); hand.Over = 0; if (c.War is not { } war || _me != Side.Humans) { _airHand = hand.Chosen = hand.Want = 0; return; }
        if (hand.Want != 0) { if (CraftHand.Find(c, war, hand.Want, out _)) TakeCraft(c, hand.Want); hand.Want = 0; } if (_airHand != 0 && (!CraftHand.Find(c, war, _airHand, out var a) || a.Doing is CraftDoing.Falling or CraftDoing.Burning)) _airHand = 0;
        if (_airToldN != 0) AirMoved(c, war); if (c.Direct == DirectView.None && !input.OverPanel && !c.MapOpen && c.Planning < 0) hand.Over = CraftUnder(c, war, input.Mouse);
    }

    /// <summary>The end of each frame's choosing (OneHand): taking anything else lets the aircraft go. Then everybody is told which one is in hand.</summary>
    private void CraftAlone(PlayContext c) { if (_airHand != 0 && (c.ChosenBuilding >= 0 || _chosen.Count > 0 || _menN > 0 || _truckN > 0 || _workers)) _airHand = 0; CraftHand.Of(c).Chosen = _airHand; }

    private void TakeCraft(PlayContext c, int number) { ClearAll(); if (_hand != Hand.Call) _hand = Hand.Free; c.ChosenBuilding = -1; c.ChosenBuildings.Clear(); _airHand = CraftHand.Of(c).Chosen = number; c.Deeds.Did("select aircraft"); }

    // ---- Which one is under the mouse

    /// <summary>A place on the window, Y above sea level. False: behind the eye.</summary>
    private bool InWindow(PlayContext c, Vector3 at, out Vector2 p)
    {
        p = default; var v = Vector4.Transform(c.Live.Place(at.X, at.Z, at.Y - c.Battle.Ground(at.X, at.Z)), _eye); if (v.W < 0.3f) return false; p = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui; return true;
    }
    private float PerMetre(PlayContext c) => _ui.X / MathF.Max(1, c.Camera.ViewWidthMetres);

    /// <summary>The aircraft whose hull the mouse is on, before anybody else (the men aboard are bodies too); else one near it, when nobody, no gun and no building of ours is under the mouse; else the one whose sign is there. Those under
    /// their hangar's roof: the hangar answers.</summary>
    private int CraftUnder(PlayContext c, IWar war, Vector2 mouse)
    {
        if (_eye == default) return 0; var all = AirBook.Of(c).Craft(war); if (all.Length == 0) return 0; var look = Air; var metre = PerMetre(c); int on = 0, near = 0; var onD = float.MaxValue; var nearD = look.Near * look.Near;
        foreach (ref readonly var a in all)
        {
            if (a.Doing is CraftDoing.Falling or CraftDoing.Burning) continue; var mid = CraftHand.Drawn(a, c.Live.Blend); if (!InWindow(c, mid, out var p) || p.X < -200 || p.Y < -200 || p.X > _ui.X + 200 || p.Y > _ui.Y + 200 || CraftHand.Roofed(c, war, a)) continue;
            var half = new Vector3(MathF.Sin(a.Yaw), 0, MathF.Cos(a.Yaw)) * CraftHand.Long(c, a.Kind) * 0.45f; var d = InWindow(c, mid + half, out var nose) && InWindow(c, mid - half, out var tail) ? OffLine(mouse, tail, nose) : Vector2.Distance(mouse, p);
            if (d <= MathF.Max(look.Grab, look.Hull * metre) && d < onD) { onD = d; on = a.Number; } var n = Vector2.DistanceSquared(mouse, p); if (n < nearD) { nearD = n; near = a.Number; }
        }
        if (on != 0) return on; if (near != 0 && Under(c, mouse, out var body) < 0 && body < 0 && (c.Ground(mouse) is not { } at || House(c, at) < 0)) return near; return c.Marks?.CraftUnder(mouse) ?? 0;
    }
    private static float OffLine(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; var l = d.LengthSquared(); return Vector2.Distance(p, l < 1e-4f ? a : a + d * Math.Clamp(Vector2.Dot(p - a, d) / l, 0, 1)); }

    /// <summary>A click on the land (Choose): the aircraft under it. Shift and Ctrl belong to squads: an aircraft is never added to anything.</summary>
    private bool CraftClick(PlayContext c, PlayInput input)
    {
        if (input.Shift || input.Ctrl || c.War is not { } war || _me != Side.Humans) return false; var n = CraftUnder(c, war, _press); if (n == 0) return false; Clicked(c, n); return true;
    }
    private void Clicked(PlayContext c, int number)
    {
        var twice = number == _airClicked && _now - _airClickedAt < DoubleClick; _airClicked = number; _airClickedAt = _now; _clicked = _clickedMan = -1; if (_airHand != number) TakeCraft(c, number); if (twice) FollowCraft(c, number);
    }

    /// <summary>A click where nobody and nothing else is: on the edge of a Billygoat's circle, or on the far end of a route or of a lift: the aircraft it belongs to.</summary>
    private bool CircleClick(PlayContext c, PlayInput input)
    {
        if (input.Shift || input.Ctrl || _me != Side.Humans || c.War is not { } war || _at is not { } at || House(c, at) >= 0 || Warren(c, at) >= 0) return false; var reach = MathF.Max(Air.Edge, 8 / PerMetre(c)); var best = 0; var least = reach;
        foreach (ref readonly var a in AirBook.Of(c).Craft(war))
        {
            var d = CraftHand.Circles(a) ? MathF.Abs(Vector2.Distance(at, new(a.TaskX, a.TaskZ)) - MathF.Max(5, a.TaskReach)) : a.Task is CraftTask.Route or CraftTask.Lift or CraftTask.Wounded ? Vector2.Distance(at, AirBook.End(a)) - CallAim.Lifting(c).Square / 2 : float.MaxValue; if (d < least) { least = d; best = a.Number; }
        }
        if (best == 0) return false; Clicked(c, best); return true;
    }

    // ---- Moving its circle, or the far end of its route

    /// <summary>What a right click on the ground does with the aircraft in hand, as words by the pointer: nothing for one that has neither.</summary>
    private void CraftWant(PlayContext c, Vector2? at)
    {
        if (at is not { } q || c.War is not { } war || !CraftHand.Find(c, war, _airHand, out var a)) return; var words = CraftHand.Circles(a) ? "Cover here" : a.Task == CraftTask.Route ? "Supply here" : ""; if (words == "") return; _want = Want.Fly; _wantAt = q; _wantWords = words;
    }

    /// <summary>The right click, on the ground or a map: one order to the aircraft. The circle keeps its size; a squad's circle stays at the place from now on. True: told.</summary>
    private bool CraftTo(PlayContext c, Vector2 to)
    {
        if (c.War is not { } war || !CraftHand.Find(c, war, _airHand, out var a)) return false; Order o;
        if (CraftHand.Circles(a)) o = new Order(OrderKind.CraftDo, a.Number, to.X, to.Y, to.X + (to.X > 0 ? -a.TaskReach : a.TaskReach), to.Y, What: (int)CraftJob.MoveCircle);
        else if (a.Task == CraftTask.Route) o = new Order(OrderKind.CraftDo, a.Number, a.TaskX, a.TaskZ, to.X, to.Y, What: (int)CraftJob.MoveRoute);
        else { Say(a.Kind switch { CraftKind.Sparrow => "Use Strike", CraftKind.Billygoat => "Use Cover", _ => "Use Lift" }); return false; }
        c.Battle.Give(o); AirBook.Of(c).Stale(); LastOrder = o; _sent = to; _sentAt = _now; _sentWar = false; _airToldN = a.Number; _airTold = to; _airTill = _now + Air.Answer; _airToldAt = war.Tick; c.Deeds.Did("order aircraft"); return true;
    }

    /// <summary>The rules say nothing when a place won't do: the circle or the route simply stays. So after a moment the player is told.</summary>
    private void AirMoved(PlayContext c, IWar war)
    {
        if (!CraftHand.Find(c, war, _airToldN, out var a) || !(CraftHand.Circles(a) || a.Task == CraftTask.Route)) { _airToldN = 0; return; }
        if (CraftHand.Circles(a) ? Vector2.Distance(new(a.TaskX, a.TaskZ), _airTold) < 5 : Vector2.Distance(AirBook.End(a), _airTold) < CallAim.Lifting(c).Reach + 12) { _airToldN = 0; return; } if (_now < _airTill || war.Tick - _airToldAt < AirTicks) return; _airToldN = 0; Say(a.Task == CraftTask.Route ? "No room there" : "Off the map");
    }

    // ---- Medics aboard (the rules: issue 83)

    private EnterGuess _aboard; private int _aboardOf, _aboardTeam = -1, _aboardSel; private float _aboardAt = -9;

    /// <summary>With men in hand and a Lifter Mach 1 under the mouse (itself, its sign, or the hangar it stands in): what the rules say of their going aboard, asked 8 times a second at most. Their answer has to name that aircraft;
    /// as long as it doesn't, nothing of this shows and the click does what it always did. They can't: the shut door with the rules' reason, as at a bunker.</summary>
    private bool WantAboard(PlayContext c, Vector2 mouse, Vector2? at)
    {
        if (_me != Side.Humans || c.War is not { } war) return false; var craft = Lifter(c, war, at); if (craft.Number == 0) return false; var team = Team(GroupKind.Medics); if (team < 0) team = Team(null); if (team < 0) return false;
        if (_aboardOf != craft.Number || _aboardTeam != team || _aboardSel != _chosenWas || !(_now - _aboardAt < 0.125f)) { _aboardOf = craft.Number; _aboardTeam = team; _aboardSel = _chosenWas; _aboardAt = _now; _aboard = c.Battle.CanEnter(team, craft.ToX, craft.ToZ); }
        if (_aboard.Craft != craft.Number) return false; _wantAt = new(craft.ToX, craft.ToZ); if (_aboard.Can) { _want = Want.Aboard; _wantWhat = team; _wantWords = "Medics aboard"; return true; }
        if (_aboard.Why is not { Length: > 0 }) return false; _door = _aboard; _hoverSel = int.MinValue; /* the ground is asked afresh afterwards */ _want = Want.Move; return true;
    }

    /// <summary>The Lifter Mach 1 under the mouse, or standing in the hangar under it (one without medics first). Number 0: none.</summary>
    private CraftView Lifter(PlayContext c, IWar war, Vector2? at)
    {
        if (CraftHand.Find(c, war, CraftHand.Of(c).Over, out var a)) return a.Kind == CraftKind.LifterMach1 ? a : default; if (at is not { } q || House(c, q) is not (>= 0 and var house) || !StripBook.Of(c).Hangar(war, house, out var h)) return default;
        CraftView best = default; for (var k = 0; k < 2; k++) { var y = k == 0 ? h.Left : h.Right; if (y.Craft > 0 && y.Kind == CraftKind.LifterMach1 && CraftHand.Find(c, war, y.Craft, out var one) && (best.Number == 0 || best.Medics >= 0 && one.Medics < 0)) best = one; } return best;
    }
    /// <summary>The first group in hand of this kind (null: any that walks), or -1.</summary>
    private int Team(GroupKind? kind) { for (var i = 0; i < _n; i++) if (_g[i].Side == Side.Humans && _g[i].Able > 0 && (kind is { } k ? _g[i].Kind == k : !Guns(_g[i])) && _chosen.Contains(_g[i].Number)) return _g[i].Number; return -1; }

    /// <summary>The right button let go on it (Intent): that one team is sent aboard. How many were told.</summary>
    private int GoAboard(PlayContext c, Vector2 at) { if (Find(_rWhat) < 0) return 0; _chase.Remove(_rWhat); Give(c, new Order(OrderKind.Move, _rWhat, at.X, at.Y, What: 2, Then: _then, Force: _force)); return 1; }

    // ---- The camera

    private Vector2? CraftSpot(PlayContext c, int number) => c.War is { } war && CraftHand.Find(c, war, number, out var a) && CraftHand.Drawn(a, c.Live.Blend) is var p ? new Vector2(p.X, p.Z) : null;
    private void FollowCraft(PlayContext c, int number)
    {
        if (c.War is not { } war || !CraftHand.Find(c, war, number, out var a)) return; _followBody = _followGroup = -1; _followCraft = number; StartFollow(c, FollowAir[Math.Min((int)a.Kind, FollowAir.Length - 1)]);
    }

    // ---- What is shown on the land

    /// <summary>The hint line with an aircraft in hand: what the right button does.</summary>
    private string CraftHelp() => _fc is { War: { } war } c && CraftHand.Find(c, war, _airHand, out var a) ? CraftHand.Circles(a) ? "Right click: move its circle" : a.Task == CraftTask.Route ? "Right click: move its route" : "" : "";

    /// <summary>A ring round the one in hand and the one under the mouse, at their height; its circle or route stronger than the others'; its name and what it does in one label.</summary>
    private void DrawCraft(PlayContext c, IUi ui)
    {
        if (c.War is not { } war || _me != Side.Humans) return; var over = CraftHand.Of(c).Over; if (_airHand == 0 && over == 0) return; CraftView a = default; var known = _airHand != 0 && CraftHand.Find(c, war, _airHand, out a);
        if (known)
        {
            Round(c, ui, a, White, 2); var ink = White with { W = 0.8f }; var end = AirBook.End(a);
            if (CraftHand.Circles(a)) ui.DashedRing(new(a.TaskX, a.TaskZ), MathF.Max(5, a.TaskReach), ink, 2.5f, 64); else if (a.Task is CraftTask.Route or CraftTask.Lift or CraftTask.Wounded) { CallMark(ui, CallMarks.LiftPlace(c, end, a.Ropes), ink, 2.5f, false); if (a.Task == CraftTask.Route && end != new Vector2(a.TaskX, a.TaskZ)) ui.Line(new(a.TaskX, a.TaskZ), end, ink with { W = 0.6f }, 2); }
            Sign(c, AirKeys[0], a, war);
        }
        if (over != 0 && over != _airHand && _hand == Hand.Free && !DevPart.Reading /* F12 says it all */ && CraftHand.Find(c, war, over, out var o)) { Round(c, ui, o, Quiet, 1.5f); Sign(c, AirKeys[1], o, war); }
    }

    /// <summary>A ring on the window round an aircraft, as large as it is, and never too small to see.</summary>
    private void Round(PlayContext c, IUi ui, in CraftView a, Vector4 ink, float width)
    {
        if (!InWindow(c, CraftHand.Drawn(a, c.Live.Blend), out var p)) return; var r = RingOf(c, a.Kind); if (p.X < -r || p.Y < -r || p.X > _ui.X + r || p.Y > _ui.Y + r) return; const int sides = 28; var last = p + new Vector2(r, 0);
        for (var k = 1; k <= sides; k++) { var t = k * MathF.Tau / sides; var q = p + new Vector2(MathF.Cos(t), MathF.Sin(t)) * r; ui.Line2(last, q, ink, width); last = q; } c.Labels.Hush(p - new Vector2(r), new Vector2(2 * r)); // no man's words over it
    }
    private float RingOf(PlayContext c, CraftKind kind) => MathF.Max(Air.Ring, 0.6f * CraftHand.Long(c, kind) * PerMetre(c));

    private void Sign(PlayContext c, string key, in CraftView a, IWar war)
    {
        if (!InWindow(c, CraftHand.Drawn(a, c.Live.Blend), out var p) || p.X < 0 || p.Y < 0 || p.X > _ui.X || p.Y > _ui.Y) return; var (words, ink) = WarPanels.CraftSays(c, war, a);
        Span<LabelLine> lines = [new LabelLine(CraftHand.Name(a.Kind), White, 15, Icon: a.Medics >= 0 && ReferenceEquals(key, AirKeys[0]) ? "craft.medics" : null), new LabelLine(words, ink, 14)]; c.Labels.Say(key, p - new Vector2(0, RingOf(c, a.Kind) + 4), ReferenceEquals(key, AirKeys[0]) ? Labels.Chosen : Labels.Plain, lines, bar: a.Health);
    }
}
