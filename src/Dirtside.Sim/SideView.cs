namespace Dirtside.Sim;

// v0.2.1 (playable bugs): what the window may ask about sides, and the bug player's view. The contract of E:/Dirtside-data/v021-prep/00-design.md, byte-identical in every
// v0.2.1 track. BattleSim implements both interfaces (War/BattleSim.War.Side.cs); the track named answers each member, and until it does the default answers.
// The rules never build player words here: refusals and reasons are keys and codes, worded by the window through data/bug_names.json (Play/BugNames.cs).

/// <summary>Which side the person plays, and whose eyes the view is told from (v021-side answers).</summary>
public interface ISideWar
{
    /// <summary>The side the person plays in this war: WarSetup.Player (Humans outside a war).</summary>
    Side PlayerSide => Side.Humans;
    /// <summary>The Hive's choices are the person's: a war played as the bugs, or the developer's "Command the bugs too".</summary>
    bool HivePlayed => false;
    /// <summary>The side whose eyes IWar's fog, known buildings and WarNow's Ours and Theirs are told from. Between steps (the window) it is always PlayerSide.</summary>
    Side Viewer => Side.Humans;
    /// <summary>v0.3 (online): a person plays this side (here, or on another PC and still connected); false: the computer does. On each PC PlayerSide is that PC's own side.</summary>
    bool PlayedByPerson(Side side) => side == PlayerSide;
}

/// <summary>The bug player's war at a glance (v021-bugsim answers). Nests: the Hive's living nests; Bugs: their able bugs; Psybugs: Psybugs with their nests; Coming: Psybugs walking to
/// their nest; Cut: nests cut off from every link, wavering; Wild: nests gone wild; Bare: nests outside every circle with no Psybug (the early warning); Places: the Hive and its standing
/// colonies; Towers: standing psy towers; Points: lesson points; Learning: the lesson being learnt (its place in hive.json "lessons"), -1 none; Part: how far, 0..1;
/// ShipKnown: the bugs have seen the ship; HiveFound: the humans have seen the Hive.
/// v0.3.1 (contract; v031-regroup, plan 02 2.7): Regroups counts the regroups so far (it rises only when bugs really moved; at most one a second); the last one went from nest group
/// RegroupFrom to RegroupTo (group numbers, as GroupInfo.Number), its bugs running towards RegroupX, RegroupZ. The window says the line when Regroups rises and hands the selection over.
/// v0.3.3 (contract; v033-ages): Grown: the Hive's works that have stood (its growth is 1 + Grown); GrowNext: the next work's building kind (-1: none left); DeadHome: bodies carried home this
/// war (both sides), DeadNeed: what the next work needs; Growing: the outline growing now (its building Number, -1 none), GrowPart: how far it stands (0..1).</summary>
public readonly record struct BugNow(int Nests, int Bugs, int Psybugs, int Coming, int Cut, int Wild, int Bare, int Places, int Towers, int Points, int Learning, float Part, bool ShipKnown, bool HiveFound,
    int Regroups = 0, int RegroupFrom = -1, int RegroupTo = -1, float RegroupX = 0, float RegroupZ = 0,
    int Grown = 0, int GrowNext = -1, int DeadHome = 0, int DeadNeed = 0, int Growing = -1, float GrowPart = 0,
    /* v0.3.4 (contract; v034-hive, B22): the share of a grown work's price Take back gives (hive.json bugPlayer.takeBack) */ float TakeBack = 0.5f);

/// <summary>One nest of the Hive. Group: its group number (as GroupInfo.Number). Psybugs: with it; Coming: walking to it. InRange: its middle is inside a circle. Cut: wavering. Wild.
/// Held: the player's last order stands (the swarm's own reflexes leave it be). Place: the building number of its place (the Hive, or a colony's burrow), -1 none. Doing: what it does for the
/// Hive (0 home, 1 attacking, 2 defending, 3 founding, 4 scouting, 5 watching, 6 looking; v0.3.1: 7 regrouping; v0.3.2 (contract; v032-bugs): 8 patrolling, 9 answering a summons). TunnelBugs: its free Tunnel bugs. Shell: its shell (a ShellPick.Number).
/// v0.3.1 (contract): Joining: bugs of a weak nest walking in to join it (v031-regroup); Chrisms: Medbugs with it; ChrismsComing: Medbugs walking to it (v031-medbug).
/// v0.3.3 (contract; v033-pit): Lychs: its Lychs (at home, out, or under ground); LychsBelow: of them, under ground now.
/// v0.3.10 (v0310-rocket-bug): Snuffers: its Rocket bugs; Darts: the darts standing on their backs; NextDart: seconds until the next one is grown (0: none is growing).</summary>
public readonly record struct NestNow(int Group, float X, float Z, int Able, int Psybugs, int Coming, bool InRange, bool Cut, bool Wild, bool Held, int Place, byte Doing, int TunnelBugs, int Shell,
    int Joining = 0, int Chrisms = 0, int ChrismsComing = 0, int Lychs = 0, int LychsBelow = 0, int Snuffers = 0, int Darts = 0, float NextDart = 0);

/// <summary>A place of the Hive. Building: the Hive's number, or the colony's burrow (-1 while its party walks there). State: 0 going, 1 standing, 2 lost. Bugs, Room, Nests.
/// Field: the ore field it digs (PatchNow.Number), -1 none. Pit, Tower, Garden, Garden2, Warren: its buildings' numbers, -1 none. Queued: nests waiting to be raised. Awake.
/// v0.3.4 (contract): Gardens, GardensMost (v034-hive fills, v034-hand reads): its standing or growing gardens and how many it may hold; Warrens, WarrenRoom (v034-hive, B06): its housing warrens
/// and the room they add; Feeler, Cistern (v034-hive, B16, B26): its Listening floor's and Cistern's numbers, -1 none.</summary>
public readonly record struct PlaceNow(int Building, float X, float Z, byte State, int Bugs, int Room, int Nests, int Field, int Pit, int Tower, int Garden, int Garden2, int Warren, int Queued, bool Awake,
    int Gardens = 0, int GardensMost = 2, int Warrens = 0, int WarrenRoom = 0, int Feeler = -1, int Cistern = -1);

/// <summary>v0.3.4 (contract; v034-thatch, B05): a sky gun's reach as the bug side knows it: a Sky gun it has seen (Felt false) or a place sky rounds came from (Felt true). X, Z, Reach (m).</summary>
public readonly record struct SkyRingNow(float X, float Z, float Reach, bool Felt);

/// <summary>One lesson (hive.json "lessons"; Index: its place there). Name: as in the data (the window words it: bug_names.json "lesson.Name", else Shown). Points: its price.
/// After: the lesson it needs first (-1 none). Known. Learning now, Part 0..1. Why: 0 it may be picked now, 1 known, 2 being learnt, 3 its After is not known yet,
/// 4 not enough points (Short: how many more), 5 another lesson is being learnt; v0.3.3 (contract; v033-ages): 6 the Hive has not grown enough for it (Short: the growth it needs, 2..4).</summary>
public readonly record struct LessonNow(int Index, string Name, string Shown, int Points, int After, bool Known, bool Learning, float Part, byte Why, int Short);

/// <summary>A shell a new nest may be raised in. Number: its place in bodies.json "shells" (what a raise order's X - 1 names). Name: as in the data (the window words it:
/// bug_names.json "shell.Name", else Shown). Shown: the data's name with a capital.</summary>
public readonly record struct ShellPick(int Number, string Name, string Shown);

/// <summary>The bug player's hand (v021-bugsim answers, v021-bugui draws). Read between steps, like IWar.</summary>
public interface IBugWar
{
    BugNow BugSummary => default;
    int CopyNests(Span<NestNow> into) => 0;
    int CopyPlaces(Span<PlaceNow> into) => 0;
    int CopyLessons(Span<LessonNow> into) => 0;
    int CopyNestShells(Span<ShellPick> into) => 0;
    /// <summary>v0.3.4 (contract; v034-thatch, B05): the sky rings the bug side knows (at most 32). Default: none.</summary>
    int CopySkyRings(Span<SkyRingNow> into) => 0;
    /// <summary>Inside a circle: within the Hive's link of the standing Hive, or within the reach of a standing psy tower. Where a nest with no Psybug takes orders.</summary>
    bool InNestRange(float x, float z) => true;
    /// <summary>Why the last bug order was refused, as a key ("": it was taken). Keys: reach, wild, room, pay, place, field, far, kind, flame, known, busy, full.
    /// The window words it through bug_names.json "why.key" (Play/BugNames.cs).</summary>
    string BugWhy => "";
    /// <summary>What one Psybug costs (hive.json bugPlayer.psybug).</summary>
    Cost PsybugCost => default;
    /// <summary>v0.3.1 (contract; v031-medbug): what one Medbug costs (hive.json bugPlayer.chrism).</summary>
    Cost ChrismCost => default;
    /// <summary>v0.3.3 (contract; v033-pit): what one Lych costs (hive.json bugPlayer.lych).</summary>
    Cost LychCost => default;
}
