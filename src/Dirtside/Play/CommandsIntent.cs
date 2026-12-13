using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// What a right click does where the mouse is, decided once a frame (Z-critic 7: one place decides). The badge by the pointer and RightDown read the same answer, so the badge never lies.
// Precedence: a bug: attack it; Engineers on a hurt vehicle of ours: repair it (the hammer); a door that takes them (bunker, truck): go in; our own squad in hand: face (drag); another
// group of ours: follow it; a building in hand and no squad: its meeting point; builders in hand (Engineers, a Plough) over work they can do (an outline, a ghost, a hurt building, a
// belt or inserter ghost or wreck): build or mend it (the hammer); vehicles in hand over our repair depot: "Repair here" (the wrench); the ground: go there, with a faint shield for the
// cover most of the men would find. Workers in hand: the hammer on a trench or bank line still to dig, "Clear" on a wreck. Build 3 items 17, 18, 8, 6, 15, 22; Build 5 C5, items 34, 11.
// A double right-click sends the same order forced (Order.Force).
// Every number from data/interface.json (InterfaceData). Nothing here makes garbage in a frame: buffers are made once, the selection is read over the groups, not through the SortedSet.
public sealed partial class Commands
{
    private enum Want : byte { None, Attack, Enter, Face, Follow, Rally, Mend, Move, Shells, Repair, Wrench, Clear,
        /// <summary>v0.3.2 (v032-workers, G02): labourers in hand are sent (a Labour order: _wantDir, _wantWhat).</summary>
        Labour,
        /// <summary>v0.3.5 (v035-orders, C10): Ctrl held, rifle squads in hand, the ground: they fire at that spot (OrderKind.FireAt).</summary>
        FireHere,
        /// <summary>v0.3.9 (v039-medics): a Medic team in hand, a wounded man of ours under the mouse: they go to him first (OrderKind.Tend).</summary>
        Tend,
        /// <summary>v0.3.10 (v0310-bugs-touched): a Rocket bug in hand, an aircraft under the mouse: that one first (CommandsSnuffer.cs).</summary>
        Craft,
        /// <summary>v0.3.10 (v0310-hand, CommandsCraft.cs): a Medic team in hand, a Lifter Mach 1 under the mouse that takes them; an aircraft in hand: its circle or its route goes here.</summary>
        Aboard, Fly }
    /// <summary>v0.3.5 (v035-orders, C10): Ctrl is held this frame (Update).</summary>
    private bool _ctrl;
    /// <summary>v0.3.2 (v032-workers): the Labour order a right click gives now and when the button went down (Dir, What), and whether the badge shows the hammer (build, dig, take down, clear).</summary>
    private byte _wantDir, _rDir; private int _wantWhat, _rWhat; private bool _wantHammer;
    /// <summary>Build 5 (C5): the vehicle a hammer repairs (its body), where a hammer, wrench or clear points, and the words under the badge.</summary>
    private int _wantBody = -1, _rBody = -1; private Vector2 _wantAt, _rWantAt; private Want _rWant; private string _wantWords = ""; private readonly WreckView[] _wrecks = new WreckView[256];
    private Want _want; private int _wantBug = -1, _wantUnder = -1, _wantHouse = -1, _rMend = -1, _able, _hoverSel = int.MinValue; private bool _rEnter;
    private EnterGuess _door; private CoverLevel _cover; private Vector2 _hoverAt = new(float.NaN); private float _hoverTime = -9;
    private readonly Order[] _hoverPlan = new Order[16]; private readonly PostGuess[] _hoverGhosts = new PostGuess[512], _going = new PostGuess[512]; private readonly List<int> _parted = new(128);
    private static InterfaceData Look => InterfaceData.Now;

    /// <summary>Build 5 (C0, critic C5; OWNER: the place-rules track, wave 3): the one cursor that shows what a click does. Hammer: build or repair at a site; Wrench: mend a vehicle at a
    /// repair depot; Enter: get in; Attack: a bug; Clear: a wreck or a ruin. Every tool asks CursorNow; until place-rules fills it in it follows today's badge.</summary>
    public enum IntentCursor : byte { None, Hammer, Wrench, Enter, Attack, Clear }
    /// <summary>The one cursor for the current answer: the hammer builds or mends (or repairs a vehicle), the wrench sends vehicles to be mended, clear marks a wreck.</summary>
    public IntentCursor CursorNow => _want switch { Want.Attack or Want.Craft /* v0.3.10 */ or Want.FireHere /* v0.3.5 (v035-orders) */ => IntentCursor.Attack, Want.Enter or Want.Aboard /* v0.3.10 (v0310-hand) */ => IntentCursor.Enter, Want.Mend or Want.Repair => IntentCursor.Hammer, Want.Wrench => IntentCursor.Wrench, Want.Clear => IntentCursor.Clear, Want.Labour => _wantHammer ? IntentCursor.Hammer : IntentCursor.None, _ => IntentCursor.None };
    /// <summary>For tests: the words under the badge now ("Build this", "Mend this", "Repair this", "Repair here", "Clear this wreck", "Dig this").</summary>
    public string IntentWords => _wantWords;

    /// <summary>For tests and scripts: what a right click here would do now (Attack, Enter, Face, Follow, Rally, Mend, Move, Shells, None).</summary>
    public string IntentNow => _want.ToString();
    /// <summary>For tests and scripts: the last order the hands gave, places of single men (Post) left out.</summary>
    public Order LastOrder { get; private set; }
    /// <summary>For tests: this group has a card on the strip.</summary>
    public bool OnStrip(int group) { Layout(); for (var k = 0; k < _cells; k++) if (_g[_cellOf[k]].Number == group) return true; return false; }

    /// <summary>Every order the hands give. To a group with single men in hand (v0.1.1, A3.1): those men take it alone and stay in their squad, side by side where it sends them
    /// (or along its line); the squad's own places (Post) aren't sent for them. Kinds a man can't take alone (build, join, the commander) go to the whole group.</summary>
    private void Give(PlayContext c, in Order o)
    {
        if (o.Man < 0 && Partial(o.Group)) { if (o.Kind == OrderKind.Post) return; if (ManOrder(o.Kind)) { GiveMen(c, o); return; } }
        EndRoute(o); /* v0.1.2 (rtsui, gap 18): a player's order ends a patrol loop */ c.Battle.Give(o); if (_me == Side.Bugs) BugRefused(c); /* v0.2.1: the bugs' words for a refused order */ if (o.Kind != OrderKind.Post) LastOrder = o; if (o.Man < 0 && o.Kind is not (OrderKind.Post or OrderKind.HoldFire)) DropQueuesOf(o.Group); // v0.1.1 (owed-window): the whole squad's order takes its men told alone back (CommandsQueue.cs)
    }
    /// <summary>v0.2.1: right after an order in a war played as the bugs: why the rules refused it (IBugWar.BugWhy, a key), in the bugs' words, on the bug screen's one refusal line
    /// (BugHands.Told; v0.2.1 join review: told there only, not a second time on the commands' line).</summary>
    private static void BugRefused(PlayContext c) => BugHands.Told(c);
    private static bool ManOrder(OrderKind k) => k is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol or OrderKind.Follow or OrderKind.Hold or OrderKind.Stop or OrderKind.Back or OrderKind.Face or OrderKind.HoldFire or OrderKind.Entrench; // v0.1.2: a man picked alone digs a foxhole

    /// <summary>One order a man in hand of that group, each to his own spot (<see cref="ManSpot"/>).</summary>
    private void GiveMen(PlayContext c, in Order o)
    {
        var all = MenOf(o.Group); var k = 0; var walks = o.Kind is OrderKind.Move or OrderKind.Attack or OrderKind.Patrol;
        for (var m = 0; m < _menN; m++)
        {
            if (_menGroup[m] != o.Group) continue; var one = o with { Man = _men[m] }; if (walks) { var (at, _) = ManSpot(o, k++, all); one = one with { X = at.X, Z = at.Y, ToX = at.X, ToZ = at.Y, What = o.What == 1 ? 0 : o.What }; }
            GiveOneMan(c, one); LastOrder = one; // v0.1.1 (owed-window): Shift queues for him as for a squad (CommandsQueue.cs)
        }
    }

    /// <summary>Where the k-th of so many single men of one group goes for this order, and the way he looks: along a drawn line, or side by side across the way they go
    /// (the squad's spacing). The ghosts show the very same places.</summary>
    private (Vector2 At, float Yaw) ManSpot(in Order o, int k, int all)
    {
        var to = new Vector2(o.X, o.Z); var from = Find(o.Group) is >= 0 and var i ? new Vector2(_g[i].X, _g[i].Z) : to; var way = to - from; var yaw = way.LengthSquared() > 1 ? MathF.Atan2(way.X, way.Y) : 0;
        if (o.What == 1) { var b = new Vector2(o.ToX, o.ToZ); var d = b - to; var look = new Vector2(-d.Y, d.X); return (all <= 1 ? (to + b) / 2 : Vector2.Lerp(to, b, (k + 0.5f) / all), look.LengthSquared() > 0.01f ? MathF.Atan2(look.X, look.Y) : yaw); } // the rules face left of the line as one looks along it
        var side = way.LengthSquared() < 64 ? new Vector2(0, 1) : Vector2.Normalize(new Vector2(-way.Y, way.X)); return (to + side * ((k - (all - 1) / 2f) * _spaceM), yaw);
    }

    /// <summary>Hints by the cursor (the badges): the player's option on the menu's keys page.</summary>

    /// <summary>What a right click at this place on the window would do now. The door and the shield ask the rules, at most 8 times a second and only when the mouse has moved a metre (force: ask now).</summary>
    public void Hover(PlayContext c, Vector2 mouse, bool force = false)
    {
        _want = Want.None; _wantBug = _wantHouse = _wantBody = -1; _wantUnder = Under(c, mouse, out _); var at = c.Ground(mouse);
        if (_workers) { if (at is { } h) HandsWant(c, h); return; } // Build 5: workers in hand: dig a line, clear a wreck
        if (_airHand != 0) { CraftWant(c, at); return; } // v0.3.10 (v0310-hand)
        if (_chosen.Count == 0) { if (at is { } r && c.ChosenBuilding >= 0 && SendsTroops(c, c.ChosenBuilding)) { _want = Want.Rally; _wantHouse = StripBook.NotStrip(c, House(c, r)); /* v0.3.10 (v0310-hand): on a finished strip the spot, not its middle */ _wantWords = RallyWords(c); } return; }
        if (WantCraft(c, mouse)) return; // v0.3.10 (v0310-bugs-touched)
        if (WantAboard(c, mouse, at)) return; // v0.3.10 (v0310-hand)
        var bug = BugAt(c, mouse); if (bug >= 0) { _want = Want.Attack; _wantBug = bug; return; }
        if (_ctrl && _me == Side.Humans && at is { } fire && RiflesInHand()) { _want = Want.FireHere; _wantAt = fire; _wantWords = FireHereWords; return; } // v0.3.5 (v035-orders, C10): Ctrl+right-click on the ground: Fire here
        if (InHand(GroupKind.Engineers) && HurtVehicle(c, mouse) is >= 0 and var v) { _want = Want.Repair; _wantBody = v; _wantWords = "Repair this"; if (at is { } va) _wantAt = va; return; } // Build 5 (C5): Engineers on a hurt vehicle
        if (InHand(GroupKind.Medics) && HurtMan(c, mouse) is >= 0 and var h1) { _want = Want.Tend; _wantBody = h1; _wantWords = "Help this man"; if (at is { } ha) _wantAt = ha; return; } // v0.3.9 (v039-medics)
        var walkers = Walkers(_hoverPlan.Length); if (walkers == 0) { _door = default; _hoverSel = int.MinValue; } else if (at is { } p) Ask(c, p, force);
        if (walkers > 0 && at is not null && _door.Can) { _want = Want.Enter; return; }
        if (_wantUnder >= 0 && _chosen.Contains(_wantUnder)) { _want = Want.Face; return; }
        if (_wantUnder >= 0 && Find(_wantUnder) is >= 0 and var i && _g[i].Kind is GroupKind.Squad or GroupKind.Vehicle or GroupKind.Engineers or GroupKind.Medics && _g[i].Side == _me) { _want = Want.Follow; return; }
        if (at is not { } q) return;
        if ((InHand(GroupKind.Engineers) || InHand(GroupKind.Plough)) && BuildWant(c, q)) return; // Build 5 (C5, item 34): the hammer
        if ((InHand(GroupKind.Vehicle) || InHand(GroupKind.Plough)) && RepairDepotAt(c, q) is >= 0 and var dep) { _want = Want.Wrench; _wantHouse = dep; _wantAt = q; _wantWords = "Repair here"; return; } // the wrench
        _want = walkers > 0 ? Want.Move : Want.Shells;
    }

    /// <summary>v0.3.5 (v035-orders, C10): a rifle squad of ours is in hand (the rules take Fire here from rifle squads only).</summary>
    private bool RiflesInHand() { for (var i = 0; i < _n; i++) if (_g[i].Kind == GroupKind.Squad && _g[i].Side == Side.Humans && _chosen.Contains(_g[i].Number)) return true; return false; }
    private const string FireHereWords = "Fire here";

    /// <summary>A group of this kind of ours is in hand.</summary>
    private bool InHand(GroupKind kind) { for (var i = 0; i < _n; i++) if (_g[i].Kind == kind && _g[i].Side == _me && _chosen.Contains(_g[i].Number)) return true; return false; }

    /// <summary>Builders in hand over work they can do: an outline or ghost of ours (Build this), a hurt building of ours (Mend this), a ghost of a belt or inserter, broken ones too
    /// (Engineers only). True: the hammer.</summary>
    private bool BuildWant(PlayContext c, Vector2 q)
    {
        if (Job(c, q, false) is { } b)
        {
            if (b.Built < 1) { _want = Want.Mend; _wantHouse = b.Number; _wantAt = q; _wantWords = StripBook.Mends(c, b.Number) /* v0.3.10 (v0310-hand) */ ? "Mend this" : "Build this"; return true; }
            if (b.HealthFull > 0 && b.Health < b.HealthFull * 0.98f) { _want = Want.Mend; _wantHouse = b.Number; _wantAt = q; _wantWords = "Mend this"; return true; }
        }
        return false;
    }

    /// <summary>v0.3.2 (v032-workers, G02): labourers in hand: what a right click here sends them to, in this order: ours marked to go (Take it down), an outline (Build this; a trench
    /// or bank line Dig this), v0.3.4: a hurt building (Mend this), a mine, farm, furnace or works (Work here), a store or repair depot (Carry here), a wreck within 4 m (Clear this wreck), any other building of ours
    /// (Go here), the ground (Go here).</summary>
    private void HandsWant(PlayContext c, Vector2 q)
    {
        _want = Want.Labour; _wantAt = q; _wantHammer = false; _wantDir = 3; _wantWhat = -1; _wantWords = GoHere;
        if (c.War is not { } w || c.Sight is not { } s) return; var b = HandHouse(c, q);
        if (b is { } x && x.Kind < s.Kinds.Count)
        {
            var k = s.Kinds[x.Kind]; _wantHouse = x.Number; _wantDir = 0; _wantWhat = x.Number;
            if (x.Doomed) { _wantHammer = true; _wantWords = "Take it down"; return; }
            if (x.Built < 1) { _wantHammer = true; _wantWords = k.Does.IsDug() ? "Dig this" : StripBook.Mends(c, x.Number) /* v0.3.10 (v0310-hand) */ ? "Mend this" : "Build this"; return; }
            if (!k.Does.IsLine() && x.HealthFull > 0 && x.Health < x.HealthFull * (c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Builders.Hurt : 0.98f)) { _wantHammer = true; _wantWords = "Mend this"; return; } // v0.3.4 (v034-stores, B28): labourers mend a hurt building (Labour Dir 0), under the rules' builders.hurt
            if (k.Does is Purpose.Mine or Purpose.Farm or Purpose.HandFurnace or Purpose.AdvancedFurnace or Purpose.Works) { _wantWords = "Work here"; return; }
            if (k.Does is Purpose.Headquarters or Purpose.Depot or Purpose.RepairDepot or Purpose.Magazine /* v0.3.4 (v034-stores) */) { _wantWords = "Carry here"; return; }
        }
        var n = w.CopyWrecks(_wrecks); var best = float.MaxValue; for (var j = 0; j < n; j++) { var d = Vector2.DistanceSquared(new(_wrecks[j].X, _wrecks[j].Z), q); if (d < best && d < MathF.Max(16f, _wrecks[j].Half * _wrecks[j].Half) /* v0.3.5 (v035-bugs review): 4 m, or anywhere on a carcass's block */) { best = d; _wantAt = new(_wrecks[j].X, _wrecks[j].Z); _wantDir = 1; _wantWhat = _wrecks[j].Number; _wantHammer = true; _wantWords = _wrecks[j].Kind == WreckKind.Ruin ? "Clear this ruin" : _wrecks[j].Kind == WreckKind.Carcass ? "Clear this carcass" /* v0.3.5 (v035-bugs, C15) */ : "Clear this wreck"; /* v0.3.4 (v034-hive, B15): a ruin's shadow */ } }
        if (_wantDir == 1) return; if (b is { } o && s.Kinds[o.Kind].Does != Purpose.Airstrip /* v0.3.10 (v0310-hand): a finished strip is ground: to the spot, not its middle */) { _wantDir = 0; _wantWhat = o.Number; } else { _wantHouse = -1; _wantDir = 3; _wantWhat = -1; } _wantWords = GoHere;
    }
    private const string GoHere = "Go here";

    /// <summary>v0.3.2 (v032-workers): our building under this ground point, marked to go or not (a building before a line through it), or null. Ruins, piles and the far side's: none.</summary>
    private static BuildingNow? HandHouse(PlayContext c, Vector2 at)
    {
        if (c.Sight is not { } s) return null; BuildingNow? line = null;
        foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != _me || b.Ruin || b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (k.Does == Purpose.Pile) continue; float dx = at.X - b.X, dz = at.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw);
            if (b.Long > 0) { var along = dx * sin + dz * cos; var across = MathF.Abs(dx * cos - dz * sin); if (line is null && MathF.Abs(along) <= b.Long / 2 + 1 && across <= MathF.Max(1.5f, k.HalfWide) + 0.5f) line = b; continue; }
            if (MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1.2f && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1.2f) return b;
        }
        return line;
    }

    /// <summary>Our building (not a ruin, not marked to go) under this ground point: a building before a line through it. Dug: only trench and bank lines.</summary>
    private static BuildingNow? Job(PlayContext c, Vector2 at, bool dug)
    {
        if (c.Sight is not { } s) return null; BuildingNow? line = null;
        foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != _me || b.Ruin || b.Doomed || b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (dug && !k.Does.IsDug()) continue; float dx = at.X - b.X, dz = at.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw);
            if (b.Long > 0) { var along = dx * sin + dz * cos; var across = MathF.Abs(dx * cos - dz * sin); if (line is null && MathF.Abs(along) <= b.Long / 2 + 1 && across <= MathF.Max(1.5f, k.HalfWide) + 0.5f) line = b; continue; }
            if (dug) continue; if (MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1.2f && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1.2f) return b;
        }
        return line;
    }

    /// <summary>A vehicle of ours under the mouse that is hurt (truck, Sower, Plough, tanks): its body, or -1.</summary>
    private static int HurtVehicle(PlayContext c, Vector2 mouse)
    {
        var body = c.Pick(mouse, 16); if (body < 0) return -1; var kinds = c.Battle.Kinds;
        foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) return b.Side == Side.Humans && b.Act != Act.Dead && b.Health > 0 && b.Health < 0.98f && b.Kind < kinds.Count && kinds[b.Kind].Name is "truck" or "plough" or "howitzer_tank" or "battle_tank" or "thatch" /* v0.3.4 (v034-thatch) */ ? body : -1;
        return -1;
    }

    /// <summary>v0.3.9 (v039-medics): the wounded man of ours under the mouse who can be helped, or -1.</summary>
    private static int HurtMan(PlayContext c, Vector2 mouse)
    {
        var body = c.Pick(mouse, 16); if (body < 0) return -1; foreach (ref readonly var b in c.Battle.Bodies) if (b.Id == body) return b.Side == Side.Humans && b.Within < 0 && b.Downed ? body : -1; return -1;
    }

    /// <summary>Our standing repair depot under this ground point, or -1.</summary>
    private static int RepairDepotAt(PlayContext c, Vector2 at)
    {
        var h = House(c, at); if (h < 0 || c.War is not { } w || !w.Building(h, out var b) || b.Built < 1 || b.Kind >= w.BuildingKinds.Count) return -1; return w.BuildingKinds[b.Kind].Does == Purpose.RepairDepot ? h : -1;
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

    /// <summary>v0.3.2 (v032-workers, G02): the ship's meeting point over a site of ours: new labourers go straight to work there (BattleSim.War.Build.cs Made.Labourers).</summary>
    private string RallyWords(PlayContext c)
    {
        if (_wantHouse < 0 || c.War is not { } w || !w.Building(c.ChosenBuilding, out var from) || from.Kind >= w.BuildingKinds.Count || w.BuildingKinds[from.Kind].Does != Purpose.Headquarters) return "";
        if (!w.Building(_wantHouse, out var on) || on.Kind >= w.BuildingKinds.Count) return ""; var does = w.BuildingKinds[on.Kind].Does;
        return on.Built < 1 ? NewBuild : does is Purpose.Mine or Purpose.Farm or Purpose.HandFurnace or Purpose.AdvancedFurnace or Purpose.Works ? NewWork : does is Purpose.Headquarters or Purpose.Depot or Purpose.RepairDepot or Purpose.Magazine && on.Number != from.Number ? NewCarry : "";
    }
    private const string NewWork = "New labourers work here", NewCarry = "New labourers carry here", NewBuild = "New labourers build it";

    /// <summary>The ship and the gun works send out who they make: they have a meeting point.</summary>
    public static bool SendsTroops(PlayContext c, int building)
    {
        if (c.War is not { } w || !w.Building(building, out var b) || b.Side != c.Me || b.Ruin || b.Kind >= w.BuildingKinds.Count) return false; var k = w.BuildingKinds[b.Kind]; if (k.Does == Purpose.Headquarters) return true; if (k.Does == Purpose.Hangar) return false; // v0.3.10 (v0310-hand): an aircraft lives where it is made
        if (b.Side == Side.Bugs && k.Does == Purpose.Burrow) return true; // v0.3.4 (v034-hand, B22): a colony's Burrow raises households for its place: its meeting point (the rules refuse a burrow that is no place's)
        for (var i = 0; i < w.Makes.Count; i++) if (w.Makes[i].Side == Side.Humans && WarPanels.MadeAtKind(w.Makes[i], k.Name)) return true; // v0.3.4 (v034-garrison, B10): a Muster hall, the Quarters
        for (var i = 0; i < w.Recipes.Count; i++) if (w.Recipes[i].Building == k.Name && w.Recipes[i].Makes == Good.None) return true; return false; // a recipe that makes no goods raises people (the gun truck)
    }

    /// <summary>Right click with a building in hand and no squad: its meeting point. On one of our buildings: they go to that building (What = its number + 1).</summary>
    private void Rally(PlayContext c)
    {
        if (_at is not { } p) return; var house = _wantHouse == c.ChosenBuilding ? -1 : _wantHouse; Give(c, new Order(OrderKind.Rally, c.ChosenBuilding, p.X, p.Y, What: house + 1)); c.Deeds.Did("rally");
        _sent = p; _sentAt = _now; _sentWar = false; Say(MeetSet(c));
    }

    /// <summary>What a right click setting a meeting point says: as the bugs, their words (v0.3.4, v034-hand).</summary>
    private static string MeetSet(PlayContext c) => BugUi.Playing(c) ? BugUi.Word("say.meet", "Meeting place set") : "Meeting point set";

    /// <summary>The door said yes: every walker in hand is told to go into what stands there (Move, What 2). The rules choose who fits; the rest take cover around it.</summary>
    private void GoIn(PlayContext c)
    {
        if (_rAt is not { } p) return; Walkers(int.MaxValue); foreach (var i in _walkers) { var k = _g[i].Number; _chase.Remove(k); Give(c, new Order(OrderKind.Move, k, p.X, p.Y, What: 2, Then: _then, Force: _force)); } // v0.3.9 (v039-orders): a double right-click on a building is forced too
        c.Deeds.Did("order enter"); _sent = p; _sentAt = _now; _sentWar = false; Say(_door.Truck ? "They get on the transport" : _door.Fit < _able ? "Not all fit" : "They go in");
    }

    /// <summary>The intent decided when the right button went down (Hover may change while it is held) is carried out when it is let go: the hammer (Mend: build, mend, dig; Repair:
    /// a vehicle), the wrench (vehicles go beside the repair depot), clear (the wreck is marked: workers clear it). A double right-click sends it forced.</summary>
    private void Intent(PlayContext c)
    {
        var n = 0; var p = _rWantAt;
        switch (_rWant)
        {
            case Want.Mend when _workers: if (c.War is { WorkersGroup: >= 0 and var hands }) { Give(c, new Order(OrderKind.Mend, hands, p.X, p.Y, What: _rMend, Force: _force)); n++; } break;
            case Want.Mend: for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Engineers or GroupKind.Plough && _chosen.Contains(_g[i].Number)) { Give(c, new Order(OrderKind.Mend, _g[i].Number, p.X, p.Y, What: _rMend, Force: _force, Then: _then)); n++; } break; // v0.1.2 (the Engineers bug): Shift: after what they do, in order
            case Want.Repair: for (var i = 0; i < _n; i++) if (_g[i].Kind == GroupKind.Engineers && _chosen.Contains(_g[i].Number)) { Give(c, new Order(OrderKind.Repair, _g[i].Number, p.X, p.Y, What: _rBody, Force: _force)); n++; } break;
            case Want.Tend: for (var i = 0; i < _n; i++) if (_g[i].Kind == GroupKind.Medics && _chosen.Contains(_g[i].Number)) { Give(c, new Order(OrderKind.Tend, _g[i].Number, p.X, p.Y, Man: _rBody, Force: _force)); n++; } break; // v0.3.9 (v039-medics)
            case Want.Craft: n += GiveCraft(c, p); break; // v0.3.10 (v0310-bugs-touched)
            case Want.Aboard: n += GoAboard(c, p); break; // v0.3.10 (v0310-hand)
            case Want.Wrench:
                if (c.War is not { } w || !w.Building(_rMend, out var dep)) break; var k = 0;
                for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Vehicle or GroupKind.Plough && _chosen.Contains(_g[i].Number)) { var a = k++ * 1.3f; Give(c, new Order(OrderKind.Move, _g[i].Number, dep.X + 14 * MathF.Cos(a), dep.Z + 14 * MathF.Sin(a), Force: _force)); n++; } break;
            case Want.Clear: Give(c, new Order(OrderKind.Deconstruct, -1, p.X, p.Y, p.X, p.Y)); n++; break;
            case Want.Labour: n += GiveLabour(c, _hands.AsSpan(0, _handsN), _rDir, _rWhat, p.X, p.Y); LastOrder = new Order(OrderKind.Labour, -1, p.X, p.Y, What: _rWhat, Dir: _rDir); break; // v0.3.2 (v032-workers, G02)
            case Want.FireHere: for (var i = 0; i < _n; i++) if (_g[i].Kind == GroupKind.Squad && _g[i].Side == Side.Humans && _chosen.Contains(_g[i].Number)) { Give(c, new Order(OrderKind.FireAt, _g[i].Number, p.X, p.Y, p.X, p.Y)); n++; } break; // v0.3.5 (v035-orders, C10): each rifle squad in hand
        }
        if (n == 0) return; c.Deeds.Did(_rWant switch { Want.FireHere => "order fire here", Want.Craft => "order aircraft", Want.Aboard => "order aboard", Want.Repair => "order repair", Want.Tend => "order tend", Want.Wrench => "order repair depot", Want.Clear => "order clear", Want.Labour => "order labour", _ => "order mend" }); _sent = p; _sentAt = _now; _sentWar = false;
        if (_rWant == Want.Craft) { _sentWar = true; return; } // v0.3.10: a refusal says itself
        if (_rWant == Want.FireHere) { _sentWar = true; Say("Firing here"); return; } // v0.3.5 (v035-orders, C10)
        Say(_rWant switch { Want.Aboard => "Medics go aboard", Want.Tend => "Medics go to him", Want.Repair => "Engineers repair it", Want.Wrench => "Off to the repair depot", Want.Clear => "Labourers clear the wreck", Want.Labour => "Labourers sent", _ when _workers => "Labourers dig it", _ => "They build it" });
    }

    // ---- J and K: bands (item 6). Any number of squads of one kind; the rules keep the band (BattleSim.Bands.cs).

    /// <summary>Null when J can join what is in hand; otherwise why not, for the greyed button and the message.</summary>
    private string? JoinWhy()
    {
        var n = 0; var kind = GroupKind.Squad; var mixed = false; for (var i = 0; i < _n; i++)
        {
            if (!_chosen.Contains(_g[i].Number)) continue; var k = _g[i].Kind; if (k is not (GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics) || _g[i].Side != Side.Humans) return "Only rifle squads, Engineers and Medics join";
            if (n++ == 0) kind = k; else if (k != kind) mixed = true;
        }
        if (n < 2) return "Select two or more squads of one kind"; if (mixed) return "Only squads of one kind join";
        Span<int> asked = stackalloc int[Math.Min(n, 64)]; var m = 0; for (var i = 0; i < _n && m < asked.Length; i++) if (_chosen.Contains(_g[i].Number)) asked[m++] = _g[i].Number; return _fc?.Battle.JoinRefused(asked[..m]); // v0.1.2 (squads W4): squads.most men at most
    }

    private void JoinChosen(PlayContext c)
    {
        if (JoinWhy() is { } why) { Say(why); return; } var head = int.MaxValue; var squads = 0; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number)) { head = Math.Min(head, _g[i].Number); squads += Math.Max(1, _g[i].Squads); }
        for (var i = 0; i < _n; i++) if (_g[i].Number != head && _chosen.Contains(_g[i].Number)) Give(c, new Order(OrderKind.Join, head, What: _g[i].Number));
        Span<int> made = stackalloc int[64]; var bands = c.Battle.CopyJoined(made); // v0.1.3 (orders, #41): past squads.most, as many full squads as they can and one with the rest
        _chosen.Clear(); if (bands == 0) _chosen.Add(head); else foreach (var k in made[..bands]) _chosen.Add(k); _seek = true; c.Deeds.Did("join"); Say(bands > 1 ? $"Merged into {bands} squads. {KeyMap.Shown(_map["part"])}: split" : $"{squads} squads merged. {KeyMap.Shown(_map["part"])}: split");
    }

    private string? PartWhy() { for (var i = 0; i < _n; i++) if (_g[i].Squads > 1 && _chosen.Contains(_g[i].Number)) return null; return "No merged squad selected"; }

    /// <summary>K: every joined squad in hand falls apart; all its squads stay in hand.</summary>
    private void PartChosen(PlayContext c)
    {
        if (PartWhy() is { } why) { Say(why); return; } _parted.Clear(); Span<int> band = stackalloc int[128];
        for (var i = 0; i < _n; i++) if (_g[i].Squads > 1 && _chosen.Contains(_g[i].Number)) { var m = c.Battle.CopyBand(_g[i].Number, band); Give(c, new Order(OrderKind.Part, _g[i].Number)); for (var k = 0; k < m; k++) _parted.Add(band[k]); }
        foreach (var k in _parted) _chosen.Add(k); c.Deeds.Did("part"); Say("Split");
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
        if (_hand != Hand.Free || _want is Want.None or Want.Attack or Want.Face or Want.Follow or Want.Shells || _at is null || c.Camera.ViewWidthMetres > 480) return;
        var b = Look.Badge; var s = b.Size / 16f; var at = _mouse + new Vector2(b.OffsetX, b.OffsetY);
        c.Labels.Keep(at - new Vector2(7, 3) * s, new Vector2(26, 22) * s); var said = _want == Want.Enter ? _door.Fit < _able ? _fitText : "" : _want == Want.Move ? _door.Can ? "" : _door.Why ?? "" : _wantWords; // v0.3.9: no label over the badge or its words
        if (said != "") c.Labels.Keep(at + new Vector2(-4, 21) * s, new Vector2(UnderWide(said), 17));
        switch (_want)
        {
            case Want.Enter: Door(ui, at, s, true); if (_door.Fit < _able) { if (_fitN != _door.Fit) { _fitN = _door.Fit; _fitText = $"{_door.Fit} go in"; } Under_(ui, at, s, _fitText, BoneInk); } return;
            case Want.Rally when BugUi.Playing(c): // v0.3.4 (v034-hand, B22): the bugs' meeting place: the ring of three pegs their placed mark wears (WarMarks), no flag
                { ui.Box(at - new Vector2(3, 3) * s, new Vector2(22, 22) * s, Backing, 3); var mid = at + new Vector2(8, 8) * s; var ink = BugCircles.LinkInk with { W = 0.95f }; for (var j = 0; j < 10; j++) { float a0 = j * MathF.Tau / 10, a1 = (j + 1) * MathF.Tau / 10; ui.Line2(mid + new Vector2(MathF.Sin(a0), -MathF.Cos(a0)) * 4.5f * s, mid + new Vector2(MathF.Sin(a1), -MathF.Cos(a1)) * 4.5f * s, ink, 1.6f * s); } for (var j = 0; j < 3; j++) { var a = j * MathF.Tau / 3; var o1 = new Vector2(MathF.Sin(a), -MathF.Cos(a)); ui.Line2(mid + o1 * 2.7f * s, mid + o1 * 7.5f * s, ink, 1.8f * s); } if (_wantWords != "") Under_(ui, at, s, _wantWords, BoneInk); return; }
            case Want.Rally: ui.Box(at - new Vector2(3, 3) * s, new Vector2(16, 22) * s, Backing, 3); ui.Line2(at + new Vector2(2, 0) * s, at + new Vector2(2, 16) * s, BoneInk with { W = 0.9f }, 1.6f * s); ui.Box(at + new Vector2(3, 0) * s, new Vector2(9, 6) * s, Orange, 1); if (_wantWords != "") Under_(ui, at, s, _wantWords, BoneInk); return; // v0.3.2 (v032-workers): over a site, what new labourers do there
            case Want.Mend or Want.Repair: Hammer(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return;
            case Want.Tend: Aid(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return; // v0.3.9 (v039-medics)
            case Want.Aboard: Aid(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return; case Want.Fly: Under_(ui, at, s, _wantWords, Amber); return; // v0.3.10 (v0310-hand)
            case Want.Wrench: Wrench(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return;
            case Want.Clear: ClearMark(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return;
            case Want.Labour: if (_wantHammer) Hammer(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return; // v0.3.2 (v032-workers): the hammer for work on a building, else the words alone
            case Want.Craft: case Want.FireHere: Sights(ui, at, s); Under_(ui, at, s, _wantWords, Amber); return; // v0.3.5 (v035-orders, C10)
            case Want.Move:
                if (!_door.Can && _door.Why is { Length: > 0 } why) { Door(ui, at, s, false); Under_(ui, at, s, why, Red); return; }
                Shield(ui, at, s, b); return;
        }
    }

    /// <summary>v0.3.9 (v039-medics): the medics' badge: their white square with an open hand in orange (GAME_BIBLE 8.3).</summary>
    private static void Aid(IUi ui, Vector2 at, float s)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; ui.Box(P(-3, -3), new Vector2(22, 22) * s, Backing, 3); ui.Box(P(0, 0), new Vector2(16, 16) * s, BoneInk, 1);
        ui.Box(P(5, 7.5f), new Vector2(6.5f, 6) * s, Orange, 2); for (var f = 0; f < 4; f++) ui.Line2(P(5.7f + f * 1.7f, 8), P(5.3f + f * 1.9f, f is 0 or 3 ? 3.6f : 2.4f), Orange, 1.2f * s); ui.Line2(P(5.4f, 11), P(2.6f, 8.2f), Orange, 1.3f * s);
    }

    /// <summary>STAND-IN hammer (Build 5, C5): a head across the top of a handle.</summary>
    private static void Hammer(IUi ui, Vector2 at, float s)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var ink = BoneInk with { W = 0.9f }; ui.Box(P(-3, -3), new Vector2(18, 22) * s, Backing, 3);
        ui.Box(P(0, 0), new Vector2(12, 5) * s, ink, 1); ui.Line2(P(6, 5), P(6, 17), ink, 2.2f * s);
    }
    /// <summary>v0.3.5 (v035-orders, C10): Fire here's badge: a ring with four ticks and an orange dot in the middle (where they fire).</summary>
    private static void Sights(IUi ui, Vector2 at, float s)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var ink = BoneInk with { W = 0.9f }; var w = 1.6f * s; ui.Box(P(-3, -3), new Vector2(18, 22) * s, Backing, 3); var mid = P(6, 8);
        for (var j = 0; j < 12; j++) { float a0 = j * MathF.Tau / 12, a1 = (j + 1) * MathF.Tau / 12; ui.Line2(mid + new Vector2(MathF.Sin(a0), -MathF.Cos(a0)) * 5.5f * s, mid + new Vector2(MathF.Sin(a1), -MathF.Cos(a1)) * 5.5f * s, ink, w); }
        ui.Line2(P(6, -1), P(6, 3), ink, w); ui.Line2(P(6, 13), P(6, 17), ink, w); ui.Line2(P(-3, 8), P(1, 8), ink, w); ui.Line2(P(11, 8), P(15, 8), ink, w); ui.Box(P(5, 7), new Vector2(2, 2) * s, Orange, 1);
    }
    /// <summary>STAND-IN wrench: an open jaw on a handle.</summary>
    private static void Wrench(IUi ui, Vector2 at, float s)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var ink = BoneInk with { W = 0.9f }; var w = 1.8f * s; ui.Box(P(-3, -3), new Vector2(18, 22) * s, Backing, 3);
        ui.Line2(P(2, 0), P(2, 5), ink, w); ui.Line2(P(10, 0), P(10, 5), ink, w); ui.Line2(P(2, 5), P(10, 5), ink, w); ui.Line2(P(6, 5), P(6, 17), ink, 2.2f * s);
    }
    /// <summary>STAND-IN clear mark: a cross in a box (the wreck goes).</summary>
    private static void ClearMark(IUi ui, Vector2 at, float s)
    {
        Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var w = 1.8f * s; ui.Box(P(-3, -3), new Vector2(18, 22) * s, Backing, 3); var ink = Low with { W = 0.95f };
        ui.Line2(P(0, 2), P(12, 14), ink, w); ui.Line2(P(0, 14), P(12, 2), ink, w); ui.Line2(P(0, 0), P(12, 0), BoneInk, w); ui.Line2(P(0, 16), P(12, 16), BoneInk, w);
    }

    private static float UnderWide(string text) => text.Length * 6.6f + 10;
    private static void Under_(IUi ui, Vector2 at, float s, string text, Vector4 ink) { var wide = UnderWide(text); ui.Box(at + new Vector2(-4, 21) * s, new Vector2(wide, 17), Backing, 3); ui.TextAt(at + new Vector2(0, 22) * s, text, ink, 12); }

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
