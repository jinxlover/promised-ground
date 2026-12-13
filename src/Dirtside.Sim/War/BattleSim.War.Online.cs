using System.Numerics;
using System.Runtime.InteropServices;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3 (online war; E:/Dirtside-data/mp-prep/00-plan.md 2.4, 2.5; docs/ONLINE.md; track mp-sim). The host's war holds the far player's seat (Online, the window's NetHost):
// - Two seats (WarSetup.Player here, WarSetup.Far there). "Who plays a side" (PlayedByPerson) is apart from "whose eyes the view uses" (Viewer). Every switch that meant "a person plays
//   the bugs" or "the computer plays the ship" asks PlayedByPerson; a far person who left (PersonLeft) is the computer's until they come back (PersonBack).
// - The far side's own view of every tick (ShowFor, inside Step, into FarShown), through its own eyes, writing nothing the host's own view writes.
// - The far player's orders through GiveAs, every field checked first; their hands on a body through SteerAs (only the ship's bodies can be driven, so one hand is enough).
// - The questions asked while aiming, through the asker's eyes, never telling it what its fog hides.
// - Cheats, "show all" and changed numbers are refused while the war is online.
// Every member here is called between steps on the stepping thread (PlayApp's StepOnce, or the host's own clock loop), while the window waits for the step: the same rule as ViewAs.
// With Online null (every war but an online one) nothing here changes a war: every switch gives what it gave in v0.2.1.
public sealed partial class BattleSim
{
    [Save.Made("the window's; set again when an online war is opened")] private IOnlineSeat? _online;
    [Save.Made("made again when the war becomes online; one tick's view")] private SideShown? _farShown;
    [Save.Made("made again when the war becomes online; a rejoin sends the changed pages")] private GroundBook? _groundBook;

    /// <summary>The far person has left: the computer looks after their side (PersonLeft) until they are back (PersonBack). Saved: a war resumed later goes on as it was.</summary>
    private bool _farGone;
    /// <summary>By squad: under the AI commander when the far person who plays the ship left, so giving the side back takes back only what the computer handed over. Saved.</summary>
    private bool[] _farHadAide = [];
    /// <summary>The far side's own memory of the dead as it last saw them (the host's own is _deadX...). Saved: it is what that side remembers.</summary>
    private float[] _farDeadX = [], _farDeadZ = []; private bool[] _farDeadSeen = [];

    /// <summary>The far player's seat, or null: not an online war. Set once, between steps, before the first online step (NetHost does it); setting it makes the far side's view
    /// buffers and the ground record, turns every cheat off and lets the hand go unless the person here plays the ship. Null again ends it.</summary>
    public IOnlineSeat? Online
    {
        get => _online;
        set
        {
            _online = value; _farShown = value is null ? null : new SideShown(_b.Length, IWar.MostBuildings + 128); _groundBook = value is null ? null : new GroundBook(); ListenToGround(value is not null);
            if (value is not null) { _on = 0; LetGoUnless(Side.Humans); if (_farGone) PersonBack(value.Far); } // a war saved while the far person was away (a Resume): they are back, the side is theirs again
        }
    }

    /// <summary>The far side's own view of the last step (ShowFor), or null outside an online war.</summary>
    public SideShown? FarShown => _farShown;
    /// <summary>The ground record for the far side, or null outside an online war.</summary>
    public GroundBook? GroundBook => _groundBook;

    /// <summary>Whether a person plays this side: the person here (<see cref="PlayerSide"/>; the bugs only in a war), or the person far away (<see cref="WarSetup.Far"/>) unless they
    /// have left (<see cref="PersonLeft"/>: the computer looks after the side meanwhile). Every "a person plays the bugs / the computer plays the ship" switch asks this (plan 2.5).
    /// Outside an online war it is exactly v0.2.1's: side == PlayerSide (the bugs only in a war).</summary>
    public bool PlayedByPerson(Side side) => side != Side.Nobody && (side == PlayerSide ? side != Side.Bugs || _w is not null : _w is { } w && side == w.Setup.Far && !_farGone);

    /// <summary>A person plays the bugs now, here or far away (v0.2.1's BugWar where it meant that).</summary>
    private bool PersonBugs => PlayedByPerson(Side.Bugs);
    /// <summary>The Hive's choices are a person's: a person plays the bugs, or the developer's "Command the bugs too" (v0.2.1's HivePlayed where the rules asked it).</summary>
    private bool HiveMinded => PersonBugs || On(CheatKind.CommandBugs);
    /// <summary>A person has the bugs' seat in this war, here or far away, gone for now or not: the bugs' own eyes are kept, and their losses stop fast time.</summary>
    private bool BugsSeated => _w is { } w && w.Setup.Seat(Side.Bugs) != PlayedBy.Computer;
    /// <summary>The same for the ship.</summary>
    private bool HumansSeated => _w is { } w && w.Setup.Seat(Side.Humans) != PlayedBy.Computer;
    /// <summary>NetHost asks through the far side's eyes now (ViewFrom): lists hold only what is that side's own or seen by it.</summary>
    private bool FarAsking => _online is { } seat && _viewAs != Side.Nobody && _viewAs == seat.Far;

    // ---- The far player's orders

    /// <summary>An order from the person who plays this side (the far player's, from NetHost). Every field is checked first (kind in range, every index in range and that side's own,
    /// every number finite and inside the map, What and the lesson index in range); a failed check drops it. How often orders may come is NetHost's to limit.
    /// Returns whether it passed. The answers (BugWhy, FetchWhy, DetachWhy, CopyMade, CopyJoined) are read right after, before any other order.
    /// The side here (<see cref="PlayerSide"/>) is let through as the window's own Give; the far side only while its person is there (not <see cref="PersonLeft"/>).</summary>
    public bool GiveAs(Side side, in Told order)
    {
        if (_w is null || side is not (Side.Humans or Side.Bugs)) return false;
        if (side == PlayerSide) { if (!Fits(side, order)) return false; Give(order); return true; }
        if (_online is not { } seat || side != seat.Far || !PlayedByPerson(side) || !Fits(side, order)) return false;
        if (side == Side.Bugs) BugGive(order); else GiveByHand(order); return true;
    }

    /// <summary>The highest Dir an order of this kind may carry: the one place for it. Four ways to face (0 to 3), unless the kind uses Dir for more.</summary>
    private static int MostDir(OrderKind kind) => kind switch
    {
        OrderKind.Labour => 4, // v0.3.4 (v034-stores): 4, back to the ship
        OrderKind.Call or OrderKind.CraftDo or OrderKind.AskSend => (int)CraftLoad.Ship, // v0.3.10 (contract): a load, 0 to 8
        _ => 3
    };

    /// <summary>Every field of an order from a person of this side: what GiveAny and BugGive take on trust from the window.</summary>
    private bool Fits(Side side, in Told o)
    {
        var edge = (float)_g.Half + 64;
        if ((uint)o.Kind > (uint)OrderKind.AskSend /* v0.3.10 (contract): the last kind */ || (uint)o.Shape > (uint)Formation.Ring || o.Dir > MostDir(o.Kind)) return false;
        var struck = o.Kind == OrderKind.Waypoint && float.IsNaN(o.X) && float.IsNaN(o.Z); // a queued order struck out: X, Z NaN
        if (!struck && (!Near(o.X, edge) || !Near(o.Z, edge)) || !Near(o.ToX, edge) || !Near(o.ToZ, edge)) return false;
        if (o.What < -1 && o.Kind != OrderKind.Waypoint || o.What > 1 << 24) return false;
        if (side == Side.Bugs)
        {
            switch (o.Kind)
            {
                case OrderKind.Move or OrderKind.Attack or OrderKind.Hold or OrderKind.Stop or OrderKind.Back or OrderKind.Auto or OrderKind.Psybug or OrderKind.Found: return OwnGroup(side, o.Group) && o.Man == -1;
                case OrderKind.Dig: return (o.Group == -1 || OwnGroup(side, o.Group)) && o.Man == -1;
                case OrderKind.Build: return (uint)o.What < (uint)_d.Buildings.Length && _d.Buildings[o.What].Whose == Side.Bugs && o.Group >= -1 && o.Man == -1;
                case OrderKind.Remove or OrderKind.Make or OrderKind.Unmake or OrderKind.Rally /* v0.3.4 (v034-hand, B22): a place's meeting point */: return OwnBuilding(side, o.Group) && o.Man == -1 && (o.Kind != OrderKind.Make || (uint)o.What < (uint)_d.Makes.Length);
                case OrderKind.Learn: return (uint)o.What < (uint)(_d.Hive.Lessons?.Length ?? 0) && o.Man == -1;
                case OrderKind.Chrism: return OwnGroup(side, o.Group) && o.Man == -1 && o.What >= 0 && o.What <= _d.BugPlayer.ChrismsAtOnce; // v0.3.1 (contract): Add a Medbug
                case OrderKind.Patrol or OrderKind.Summon: return OwnGroup(side, o.Group) && o.Man == -1; // v0.3.2 (contract; v032-bugs): a nest's patrol round, a Psybug's summons
                case OrderKind.Lych: return OwnGroup(side, o.Group) && o.Man == -1 && o.What >= 0 && o.What <= Math.Max(1, _d.BugPlayer.LychsAtOnce); // v0.3.3 (contract; v033-pit): grow Lychs
                case OrderKind.Pit: return OwnGroup(side, o.Group) && o.Man == -1; // v0.3.3 (contract; v033-pit): a Lych lies in wait at X, Z (on the map: checked above)
                case OrderKind.Grow: return (uint)o.What < (uint)_d.Buildings.Length && _d.Buildings[o.What].Whose == Side.Bugs && _d.Buildings[o.What].Does == Purpose.Growth && o.Group == -1 && o.Man == -1; // v0.3.3 (contract; v033-ages)
                default: return false; // the ship's orders (squads, works, crates, guns, vehicles) are never the bugs'
            }
        }
        if (o.Kind is OrderKind.Psybug or OrderKind.Found or OrderKind.Dig or OrderKind.Learn or OrderKind.Chrism or OrderKind.Summon or OrderKind.Lych or OrderKind.Pit or OrderKind.Grow) return false; // the Hive's orders are never the ship's (v0.3.2: Summon; v0.3.3: Lych, Pit, Grow)
        if (o.Man != -1 && o.Kind is not (OrderKind.Give or OrderKind.Tow or OrderKind.Labour) && !OwnBody(side, o.Man)) return false; /* v0.3.2 (contract): Labour's Man is a mask of body slots */ // one man of the group takes it alone; Give: Man is the other side of the hand-over (KitPlace); Tow: a transport
        switch (o.Kind)
        {
            case OrderKind.Build: return (uint)o.What < (uint)_d.Buildings.Length && _d.Buildings[o.What].Whose == Side.Humans && _d.Buildings[o.What].Does != Purpose.Airstrip /* v0.3.10 (v0310-hand): a strip only by StripDraw, which is counted */ && (o.Group == -1 || OwnGroup(side, o.Group));
            case OrderKind.Remove or OrderKind.Unmake or OrderKind.Rally or OrderKind.Takes or OrderKind.Turn or OrderKind.Point or OrderKind.Sweep: return OwnBuilding(side, o.Group);
            case OrderKind.Make: return OwnBuilding(side, o.Group) && o.What >= 0 && o.What < Math.Max(_d.Makes.Length, _d.Kits.Length);
            case OrderKind.Switch: return OwnBuilding(side, o.Group) && o.What >= -1 && o.What < _d.Recipes.Length;
            case OrderKind.Research: return o.What >= 0 && o.What < _d.Makes.Length && o.Group >= -1;
            case OrderKind.Mend or OrderKind.Repair: return OwnGroup(side, o.Group);
            case OrderKind.Deconstruct: return o.Group == -1 || OwnBuilding(side, o.Group);
            case OrderKind.Unmark: return o.Group >= -1;
            case OrderKind.Detach: return o.Group == -1 || OwnBody(side, o.Group);
            case OrderKind.Give: return OwnBody(side, o.Group) && o.What >= 0;
            case OrderKind.Tow: return o.Group == -1 ? OwnBody(side, o.Man) : OwnGroup(side, o.Group) && (o.Man == -1 || OwnBody(side, o.Man));
            case OrderKind.Follow: return OwnGroup(side, o.Group) && (o.What == -1 || OwnGroup(side, o.What));
            case OrderKind.Join: return OwnGroup(side, o.Group) && OwnGroup(side, o.What);
            case OrderKind.Post: return OwnGroup(side, o.Group) && o.What >= 0 && o.What < 1024;
            // ---- v0.3.2 (contract, contract.md section 6)
            case OrderKind.Labour: return o.Group >= 0 && o.Group < 2048 && (o.Dir != 0 || o.What == -1 || OwnBuilding(side, o.What)); // v032-workers: a block of slots and its mask
            case OrderKind.Crew: return OwnBuilding(side, o.Group) && o.What >= 0 && o.What <= 64; // v032-workers
            case OrderKind.FallFlag: return OwnBuilding(side, o.Group) && o.What is 0 or 1; // v032-field
            case OrderKind.FireHold or OrderKind.FireWalk: return OwnGroup(side, o.Group) && o.What >= -1 && o.What <= 64; // v032-guns: a battery, a Sower's or a howitzer tank's squad
            case OrderKind.Shell: return OwnGroup(side, o.Group) && o.What is >= 0 and <= 3; // v032-guns: an Ox's shell kind
            case OrderKind.Call: return o.Man == -1 && (uint)o.What < (uint)_d.Calls.Length && (o.Group == -1 || CallTakesSquad(o.What) && o.Group < Infantry && OwnGroup(side, o.Group)); // v032-orbit: a call from orbit; v0.3.10 (contract): Cover and Lift, for a squad of ours
            // ---- v0.3.5 (contract, docs/ONLINE.md section 13). FireAt (v035-orders) passes by the default below: one of the side's own groups, X and Z on the map (checked above).
            case OrderKind.Recrew: return OwnBuilding(side, o.Group) && o.Man == -1; // v035-orders (C11): a post of ours
            case OrderKind.TakeAlive: return OwnGroup(side, o.Group) && o.Man == -1 && Find(o.What) is { Side: Side.Bugs }; // v035-raid (C17): a squad of ours, a bug building
            // ---- v0.3.10 (contract, docs/ONLINE.md section 16)
            case OrderKind.StripDraw: return o.Group == -1 && o.Man == -1 && (o.What == -1 || OwnBuilding(side, o.What)); // v0310-strip
            case OrderKind.CraftDo: return o.Man == -1 && o.What >= 0 && o.What <= (int)CraftJob.MedicsOut && CraftDoes(o); // v0310-craft: an aircraft or a strip, both only ever ours
            case OrderKind.AskSend: return o.Group > 0 && o.Man == -1; // v0310-asks: a request's Number; one that is over is answered by the track
            case OrderKind.Tend: return OwnGroup(side, o.Group) && o.Man != -1; // v0.3.9 (contract two; v039-medics): Man, a body of ours, was checked above
            case OrderKind.Move or OrderKind.Stop or OrderKind.Hold or OrderKind.Reverse or OrderKind.Face or OrderKind.Unload when o.Group == -1 && o.Man != -1: return true; // one vehicle by its body (TruckOrder, VehicleOrder): Man was checked above
            default: return OwnGroup(side, o.Group); // every squad, battery and vehicle order: Group is one of the side's groups
        }
    }
    private static bool Near(float v, float edge) => float.IsFinite(v) && v >= -edge && v <= edge;
    /// <summary>A group number of that side: the ship's squads and batteries, or the Hive's nests.</summary>
    private bool OwnGroup(Side side, int group)
    {
        var bugs = Infantry + _batteries.Length; return side == Side.Humans ? group >= 0 && group < bugs : side == Side.Bugs && group >= bugs && group < bugs + _houses.Length;
    }
    /// <summary>A building's number, of that side and standing in the war's list.</summary>
    private bool OwnBuilding(Side side, int number) => _w is not null && Find(number) is { } s && s.Side == side;
    /// <summary>A body's Id, of that side.</summary>
    private bool OwnBody(Side side, int id) { var i = SlotOf(id); return i >= 0 && _b[i].Side == side; }

    // ---- Hands on a body

    /// <summary>That side's person drives a body by hand. Only the ship's bodies can ever be driven (CanSteer), so the one hand of the war is the ship's player's, here or far away.</summary>
    public void SteerAs(Side side, in Steer steer)
    {
        if (side == PlayerSide) { Steer(steer); return; }
        if (side != Side.Humans || _online is not { } seat || seat.Far != Side.Humans || !PlayedByPerson(side)) return; SteerHands(steer);
    }
    /// <summary>What that side's driven body can do now: the ship's player's hand, or nobody (the bugs can't drive a body).</summary>
    public SteerNow SteeringOf(Side side) => side == Side.Humans && (side == PlayerSide || _online is { } seat && seat.Far == side) ? Steering() : SteerNow.Nobody;
    /// <summary>In an online war, the hand is let go unless the person here plays that side (the side whose bodies can be driven).</summary>
    private void LetGoUnless(Side side) { if ((_steerI >= 0 || _steerCraft != 0) && PlayerSide != side) LetGo(""); }

    // ---- Leaving and coming back

    /// <summary>The person who plays this side has gone: from the next step the computer looks after it (the Hive's own mind, or the ship's HumanMind and the AI commander), taking over
    /// in mid-war. Only the far seat; again while gone does nothing.</summary>
    public void PersonLeft(Side side)
    {
        if (_w is not { } w || side != w.Setup.Far || _farGone) return; _farGone = true;
        if (side == Side.Bugs)
        {
            // The Hive's mind takes the nests the person held: the swarm's own reflexes answer for them again, and nothing the person asked for still waits in the seat.
            var m = _hive; for (var k = 0; k < m.Held.Length; k++) m.Held[k] = false; m.Seat.Clear(); Think("The Hive minds itself", w.Hive.X, w.Hive.Z);
            return;
        }
        if (_farHadAide.Length != _squads.Length) _farHadAide = new bool[_squads.Length]; for (var k = 0; k < _squads.Length; k++) _farHadAide[k] = _squads[k].Aide > 0;
        if (_steerI >= 0 || _steerCraft != 0) LetGo(""); _humans.Seat.Clear(); // the ship's computer player starts with nothing waiting; it hands the squads to the AI commander as it thinks
    }

    /// <summary>They are back: the computer gives the side back to them. The Hive: every nest goes on with the swarm's last order until the person gives it one, and nothing the
    /// Hive's mind decided still waits. The ship: every squad the computer handed to the AI commander is the person's again; the computer's waiting decisions are dropped.</summary>
    public void PersonBack(Side side)
    {
        if (_w is not { } w || side != w.Setup.Far || !_farGone) return; _farGone = false;
        if (side == Side.Bugs) { _hive.Seat.Clear(); return; }
        _humans.Seat.Clear(); w.Aide.Seat.Clear();
        for (var k = 0; k < Infantry; k++) if (_squads[k].Aide > 0 && (k >= _farHadAide.Length || !_farHadAide[k])) TakeBack(k);
    }

    // ---- The far side's view

    /// <summary>The far side's own view of this tick into <paramref name="into"/>: bodies, places, the dead as that side last saw them, and the happenings it may see, through that
    /// side's eyes. Called inside Step, after Show, only in an online war; it writes nothing that Show writes (its own dead memory, its own buffers). Nothing is made.</summary>
    internal void ShowFor(Side side, SideShown into)
    {
        into.Begin(side, _tick); if (_w is null || side is not (Side.Humans or Side.Bugs)) return;
        var was = _viewAs; ViewAs(side);
        try
        {
            into.BodiesN = ShowBodies(into.Bodies, ref _farDeadX, ref _farDeadZ, ref _farDeadSeen, false, out _, out _, out _, out _);
            into.PlacesN = ShowWar(into.Places, false);
            int n = 0, dropped = 0; var list = into.Happenings; foreach (ref readonly var h in CollectionsMarshal.AsSpan(_h)) { if (Hides(h) || h.Kind == HappeningKind.Ground && !FarWatches((float)h.X, (float)h.Z)) continue; /* a change of the ground it doesn't watch comes with the ground record, once it does */ if (n < list.Length) list[n++] = h; else dropped++; }
            into.HappeningsN = n; into.Dropped = dropped;
        }
        finally { _viewAs = was; }
    }

    /// <summary>The ground an online guest draws, made from the seed alone (plan 2.7): the same as the host's at tick 0. The whole war is made on one thread (the threads change nothing but
    /// the time, and one is lightest for a war thrown away), and only its ground kept.</summary>
    public static Earth GroundOf(ulong seed, WarSetup war)
    {
        using var w = NewWar(seed, war, null, 1); return w.Earth;
    }

    // ---- The questions asked while aiming, through the asker's side (plan 2.4). The answer must not tell that side anything its fog hides: each is told through its eyes (ViewAs),
    // a question about a group, a building or a kind that isn't the asker's own gets the plain "no", and a refusal caused by an enemy building it hasn't found reads as if the place were free.

    /// <summary>Turns the view to a side's eyes for one question; returns whoever was looking before (put back in finally).</summary>
    private Side Through(Side side) { var was = _viewAs; ViewAs(side); return was; }

    public BuildGuess CanBuild(Side side, in Told build)
    {
        if (_w is null || (uint)build.What >= (uint)_d.Buildings.Length || _d.Buildings[build.What].Whose != side || _d.Buildings[build.What].Does == Purpose.Airstrip /* v0.3.10 (v0310-hand): asked by GuessStrip, which is counted */) return new BuildGuess(false, "Nothing like that", -1, 0, false);
        var was = Through(side);
        try
        {
            var g = build.Force ? CanImprove(build) : side == Side.Bugs && GrowKind(build.What) ? CanGrow(build) : side == Side.Bugs && GrowthKind(build.What) ? CanGrowWork(build) /* v0.3.3 (v033-ages) */ : CanBuild(build, -1);
            if (!g.Can && g.Blocker >= 0 && Find(g.Blocker) is { } s && s.Side != side && Unfound(s)) return g with { Can = true, Why = "", Blocker = -1 }; // its own fog: the order is checked again when given
            return g;
        }
        finally { _viewAs = was; }
    }
    public FireGuess Guess(Side side, in Told fire)
    {
        if (side != Side.Humans || !OwnGroup(side, fire.Group)) return new FireGuess(false, "Only guns can do that", 0, 0, 0, 0, 0, 0, false, 0, 0);
        var was = Through(side); try { return Guess(fire); } finally { _viewAs = was; }
    }
    public int CopyStakes(Side side, in Told fire, Span<Vector2> into, out FireNow block)
    {
        block = default; if (side != Side.Humans || !OwnGroup(side, fire.Group)) return 0; var was = Through(side); try { return CopyStakes(fire, into, out block); } finally { _viewAs = was; }
    }
    public int CopyPosts(Side side, ReadOnlySpan<Told> go, Span<PostGuess> into)
    {
        if (side != Side.Humans) return 0; foreach (var o in go) if (!OwnGroup(side, o.Group)) return 0; var was = Through(side); try { return CopyPosts(go, into); } finally { _viewAs = was; }
    }
    public EnterGuess CanEnter(Side side, int group, float x, float z)
    {
        if (side != Side.Humans || !OwnGroup(side, group)) return new EnterGuess(false, 0, ""); var was = Through(side); try { return CanEnter(group, x, z); } finally { _viewAs = was; }
    }
    public int LineUp(Side side, ReadOnlySpan<int> groups, in Told click, Span<Told> into)
    {
        foreach (var g in groups) if (!OwnGroup(side, g)) return 0; var was = Through(side); try { return LineUp(groups, click, into); } finally { _viewAs = was; }
    }
    public (bool Can, string Why) CanEntrench(Side side, in Told entrench)
    {
        if (side != Side.Humans || !OwnGroup(side, entrench.Group)) return (false, ""); var was = Through(side); try { return CanEntrench(entrench); } finally { _viewAs = was; }
    }
    public DeconstructGuess GuessDeconstruct(Side side, float x, float z, float toX, float toZ, Span<Vector2> at)
    {
        if (side != Side.Humans) return default; var was = Through(side); try { return GuessDeconstruct(x, z, toX, toZ, at); } finally { _viewAs = was; }
    }
    public bool CrateStands(Side side, int squad, float x, float z)
    {
        if (side != Side.Humans || !OwnGroup(side, squad)) return false; var was = Through(side); try { return CrateStands(squad, x, z); } finally { _viewAs = was; }
    }
    public int DepotFor(Side side, float x, float z) => side == Side.Humans ? DepotFor(x, z) : -1; // the ship's own stores only
    public string WhyShort(Side side, int group, out bool cut)
    {
        cut = false; if (side != Side.Humans || !OwnGroup(side, group)) return ""; var was = Through(side); try { return WhyShort(group, out cut); } finally { _viewAs = was; }
    }
    public string? JoinRefused(Side side, ReadOnlySpan<int> groups)
    {
        if (side != Side.Humans) return "Only squads can join"; foreach (var g in groups) if (!OwnGroup(side, g)) return "Only squads can join"; var was = Through(side); try { return JoinRefused(groups); } finally { _viewAs = was; }
    }
    public bool InNestRange(Side side, float x, float z) => side == Side.Bugs && InNestRange(x, z); // the Hive's own circles
    public bool InInfluence(Side side, float x, float z) => side == Side.Humans && InInfluence(x, z); // the ship's own circles
    public float EdgeDepth(Side side, float x, float z) => side == Side.Humans ? EdgeDepth(x, z) : -1e6f;

    /// <summary>IWar's lists, fog and words through that side's eyes, for NetHost's panel lists: between ViewFrom(side) and ViewFrom(Side.Nobody) every IWar answer is told as
    /// that side sees it, and the lists of groups and the buildings asked about by number hold only what that side may know. Only on the stepping thread right after a step, while the
    /// window waits for it, and always in try/finally (the same rule as ViewAs).</summary>
    public void ViewFrom(Side side) => ViewAs(side);

    /// <summary>The far side asks for its groups: only its own are kept, in their order. Returns how many.</summary>
    private int OwnGroupsOnly(Span<GroupInfo> into, int n) { var side = _viewAs; var k = 0; for (var i = 0; i < n; i++) if (into[i].Side == side) into[k++] = into[i]; return k; }
}
