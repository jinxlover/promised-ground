namespace Dirtside.Sim.Battle;

// What the Hive remembers: its places, what each nest is doing for it, what its bodies have seen of us, the attack it is making, what killed its own, and its thoughts.
// One thread only (StepHive, Toiled, Fallen, BroughtHome). Saved with the war like everything else. TRACK "hive".

/// <summary>A place of the Hive: a psy tower, a dig on a field, gardens, a burrow and its own nests. Place 0 is the Hive itself.</summary>
internal sealed class HivePlace
{
    public int Burrow = -1, Field = -1, Room, Founded, Party = -1, LastRaise = -100000, ThreatAt = -100000, DefendSince = -1;
    /// <summary>Its buildings (a fallen one stays a ruin). The Hive's own place has no tower: the Hive is its link.</summary>
    public Structure? Tower, Pit, Garden, Garden2;
    /// <summary>Its burrow as a building: it rises over its own time like every bug building, and the place raises nests only once it stands (Build 3, item 4). Null at the Hive's own place.</summary>
    public Structure? Den;
    /// <summary>v0.1.2 (rooms W4): its living Warren (the first at the landing; a colony founded later grows one, once). Null: none.</summary>
    public Structure? Warren;
    /// <summary>Going: the party walks there. Standing: it feeds nests. Lost: its tower and dig are gone.</summary>
    public byte State; public const byte Going = 0, Standing = 1, Lost = 2;
    public float X, Z, ThreatX, ThreatZ;
    /// <summary>Where its party was when it last moved on, and when.</summary>
    public float PartyX, PartyZ; public int PartyAt;
    /// <summary>Bugs of its nests alive now (counted each second).</summary>
    public int Bugs, Nests;
    /// <summary>v0.1.1 (A6, opening W1): every place but the Hive's own is a colony. AwakeAt: the tick one of ours woke it (a sting, a work hurt, our men near); -1: it rests.
    /// Each colony wakes alone; the Hive's own place wakes only when the Hive turns to war.</summary>
    public int AwakeAt = -1;
    /// <summary>v0.1.2 (bugs W1, B3 3): news its bugs saw since its last messenger left, and when that one left (-1: none yet). LostHeard: the Hive has heard it is lost.
    /// Falling: its last Psybug ran with the word that it falls. Scouts: scout groups it has raised (the first opening.scouts are free); ScoutAt: when it last sent one.</summary>
    public int News, NewsSent = -1, Scouts, ScoutAt = -100000; public bool LostHeard, Falling;
    /// <summary>v0.2.1 (playable bugs): nests the person asked this place to raise, first first: each the shell's number + 1 (0: mixed), plus 1000 for a fire nest. At most
    /// hive.json bugPlayer.queueMost (never more than the 16 places here).</summary>
    public readonly int[] Queue = new int[16]; public int QueueN;
    /// <summary>v0.3.2 (v032-bugs, G08, G05): patrols it has raised so far (the first patrol.each are free), when it last sent one out, and when it last answered a summons.</summary>
    public int Patrols, PatrolAt = -100000, AnsweredAt = -100000;
    /// <summary>v0.3.6 (contract; v036-bughand, D25): the raises it repeats, a bit each (bughand maps each raise it can queue to a bit). 0: none. Saved.</summary>
    public ulong Repeats;
    /// <summary>v0.3.4 (contract; v034-hive, B06, B16, B26). BaseRoom: its room without housing warrens (-1: not set yet, read Room); WarrenRoom: what its housing warrens add (counted each second);
    /// Feeler, Cistern: its Listening floor and Cistern (null none; a fallen one stays a ruin, as Tower and Pit).</summary>
    [Save.Starts(-1)] public int BaseRoom = -1; [Save.Made("counted each second from the standing housing warrens (v034-hive)")] public int WarrenRoom; public Structure? Feeler, Cistern;
    /// <summary>v0.3.4 (v034-hive, B22): its third and fourth gardens (hive.json bugPlayer.gardensMost; the bug player grows them, the computer Hive keeps two).</summary>
    public Structure? Garden3, Garden4;
    /// <summary>v0.3.4 (v034-hive, B06): its standing housing warrens (counted each second with WarrenRoom).</summary>
    [Save.Made("counted each second from the standing housing warrens (v034-hive)")] public int Warrens;
}

/// <summary>v0.1.2 (bugs W1, B3 3): what bodies of the Hive have seen of us, square by square (256 m) and building by building. Two of these: what any of its bodies saw, each sighting
/// stamped with who holds it (<see cref="By"/>), and the Hive's own copy, which fills only with what reached it (its own circle, or a Psybug messenger). Planners read the Hive's copy through
/// the helpers in BattleSim.War.HiveKnow.cs. All arrays are sized once at the war's start.</summary>
internal sealed class Knowledge
{
    /// <summary>By square: when somebody of ours was last seen there (0: never), how many, whether wheels, and where.</summary>
    public int[] At = []; public ushort[] Men = []; public bool[] Wheels = []; public float[] X = [], Z = [];
    /// <summary>By square (the stamped sightings only): who holds what was seen there: a place (0 the Hive, a colony), <see cref="HiveMind.Party"/>, or -2 - a nest that carries it.</summary>
    public int[] By = [];
    public readonly List<HiveKnows> Buildings = new(256);
    /// <summary>v0.3.3 (contract; v033-pit): by square, how many separate times our men or wheels were seen there (a fresh sighting each; at most 65535). Sized here for a new war; an old save
    /// lacks it: read through a length check, sized by the track at first use.</summary>
    public ushort[] Uses = [];
    public void Size(int squares, bool stamped) { At = new int[squares]; Men = new ushort[squares]; Wheels = new bool[squares]; X = new float[squares]; Z = new float[squares]; Uses = new ushort[squares]; if (stamped) { By = new int[squares]; Array.Fill(By, int.MinValue); } }
}

/// <summary>v0.1.2 (bugs W1, B3 3): a Psybug running alone. Body, Id: who (the Id tells a body put in its place later). Nest: its own nest. Kind: News (to the Hive, carrying what <see cref="From"/>
/// holds, seen up to <see cref="Left"/>), Orders (from the Hive to the nests of place <see cref="Place"/>, every letter taken when it left), Home (back to its nest). Way: 1 + the way map it runs by.
/// Falling: the news that its colony falls. ToX, ToZ: where it runs now.</summary>
internal struct Messenger
{
    public const byte None = 0, News = 1, Orders = 2, Home = 3;
    public byte Kind; public int Body, Id, Nest, From, Place, Left, Way, Since; public float ToX, ToZ; public bool Falling;
}

/// <summary>v0.3.2 (v032-bugs, G05): a Psybug's summons and the household that answers it (BattleSim.War.Summon.cs). Caller, CallerId: the Psybug (the Id tells a body put in its place later);
/// Nest: its household. Answer, AnswerId: the household that answers (AnswerId: its first body's Id, to tell a household raised again in that slot); Place: the answer's place. Since: when this
/// stage began; Due: when the next stage is due. FirstUnder: when the first of the answer went under (-1 none yet); Travel: ticks underground from its burrow to the spot. Hole, HoleSlot: the
/// bug hole that heaves (its Number and place in the war's buildings; -1 none). Paid: food paid. NextOut: the tick the next body may come up. X, Z: where the ground opens; MenX, MenZ: the men
/// it saw; FromX, FromZ: the answer's burrow mouth; CallerX, CallerZ: where the Psybug stood. Player: the person's (no seat). Under: it comes up beneath a man (the lesson beneath).
/// HeardAt: when the summons was heard. Ordered: the answer has had its word (the first of it is up).</summary>
internal struct Summon
{
    public const byte None = 0, Waiting = 1, Calling = 2, Going = 3, Heaving = 4, Pouring = 5, Returning = 6;
    public byte State; public bool Player, Under, Ordered;
    public int Caller, CallerId, Nest, Answer, AnswerId, Place, Since, Due, FirstUnder, Travel, Hole, HoleSlot, Paid, NextOut, HeardAt;
    public float X, Z, MenX, MenZ, FromX, FromZ, CallerX, CallerZ;
}

/// <summary>v0.3.3 (contract; v033-pit, H06): one Lych of the Hive with a job (BattleSim.War.Lych.cs). State: <see cref="Free"/> .. <see cref="Spent"/>. Player: sent by the person.
/// Felt, Post: its digging is felt by a squad, heard by a listening post (the tremor mark stands); Seen: our side has seen its ring. Body, BodyId: who (the Id tells a body put in its place
/// later); Nest: its household; Since: when this state began; Due: when the next step is due; MarkAt: when its mark was last stamped; Struck: when it struck (-1 not yet).
/// X, Z: its spot; FromX, FromZ: where it went under; HeadX, HeadZ: where it is under ground now; MarkX, MarkZ, MarkR: the felt mark (blurred).</summary>
internal struct Lych
{
    public const byte Free = 0, Going = 1, Digging = 2, Under = 3, Waiting = 4, Striking = 5, Spent = 6;
    public byte State; public bool Player, Felt, Post, Seen;
    public int Body, BodyId, Nest, Since, Due, MarkAt, Struck;
    public float X, Z, FromX, FromZ, HeadX, HeadZ, MarkX, MarkZ, MarkR;
}

/// <summary>v0.1.2 (bugs W1, B3 3): an order of the Hive waiting in a place's mailbox for a messenger. Nest: for which nest (-1: empty). Dig: a tunnel the Tunnel bug of that nest is to dig
/// (-1: an order). Taken: a messenger carries it now. At: when it was written.</summary>
internal struct Letter { public int Nest, Dig, At; public bool Taken; public Dirtside.Sim.Order Order; }

/// <summary>Something of ours the Hive's bodies have seen. Gone: seen fallen, or looked for and not found.</summary>
internal struct HiveKnows { public int Number, Kind, Tick; public float X, Z; public bool Gone; /* v0.1.2 (bugs W1): who holds it, as Knowledge.By */ public int By; }

/// <summary>One attack: where it goes, which nests, where they gather, and how it is going.</summary>
internal sealed class HiveAttack
{
    public float X, Z, GX, GZ, GX2, GZ2; public int Target = -1, Began, StruckAt = -1, Start, Most; public byte Phase; public string What = "";
    public const byte Gathering = 0, Striking = 1, Ended = 2;
    public readonly List<int> Nests = new(16);
    /// <summary>Soak waves (Build 3, item 2): the nests sent first to soak up fire and open a breach (a part of Nests). Wave: 0 one wave, 1 the main body waits, 2 it goes for the gap, 3 it is on the aim.
    /// SoakStart, MainStart: fighters of each at the strike. Gap: where a soak bug came nearest the aim (GapD its distance, -1 none yet). Released: when the main body went.</summary>
    public readonly List<int> Soak = new(16); public byte Wave; public int SoakStart, MainStart, Released = -1; public float GapX, GapZ, GapD = -1;
    /// <summary>v0.3.1 (contract; v031-bugmove, plan 03 B.5 and 2.C): Closing: the phase between Gathering and Striking (households at their own hold points). Called: the attack was called back;
    /// Bearing: the bearing it came in by (radians). HoldX, HoldZ: each household's hold point, by its place in Nests (at most hive.most1).</summary>
    public const byte Closing = 3; public bool Called; public float Bearing; public readonly float[] HoldX = new float[24], HoldZ = new float[24];
    /// <summary>v031-bugmove (plan 03 B.5, appended by the track): the tick its households were sent to their hold points (the Closing phase began).</summary>
    public int ClosedAt = -1;
}

internal sealed class HiveMind
{
    public readonly List<HivePlace> Places = new(64);
    /// <summary>Fields a party could not reach or build on: never chosen again.</summary>
    public readonly List<int> Refused = new(32);
    /// <summary>By nest: its place (-1 none), what it is doing for the Hive (<see cref="Home"/>...), and since when it is cut off from every link (-1: it isn't).</summary>
    public int[] PlaceOf = [], Cut = [], Since = []; public byte[] Doing = []; public bool[] Wild = [];
    /// <summary>By nest: deep asleep at home, far from us: its bodies (but its workers) are not stepped, copied or in the table of neighbours until it stirs. Worked out every second.</summary>
    public bool[] Deep = [];
    public const byte Home = 0, Attacking = 1, Defending = 2, Founding = 3, Scouting = 4, /* v0.1.1 (A6.6, opening W1): a group sent from the nearest colony to watch our base from afar */ Watching = 5,
        /* v0.1.2 (bugs W1, B3 3): a colony's scouts, walking a ring outward until they see something of ours, then home with it */ Looking = 6,
        /* v0.3.1 (contract; v031-regroup, plan 02 2.5): a weak household going home to join the first one with room */ Regrouping = 7,
        /* v0.3.2 (contract; v032-bugs): a colony's patrol walking its round; a household answering a summons (field reads them: no salvage from them) */ Patrolling = 8, Answering = 9;
    public int LastSpread, Raised, NextScout, RestUntil, Attacks, CalledBack, ThinkAt, AwakeAll = -1;
    /// <summary>v0.1.1 (A6, opening W1). ColoniesMade: colonies that ever stood (those of the landing and those founded later); ColoniesLost: of them, lost. The Hive turns to war when
    /// hive.json opening.colonyShare of them are lost. Watchers: watching groups raised so far (the first ones are free, those that replace the dead are paid). NextWatch: when the watchers
    /// next look for a new spot. Why: what turned it (0 not yet, 1 the fortress, 2 the colonies, 3 the time).</summary>
    public int ColoniesMade, ColoniesLost, Watchers, NextWatch, Why, ColoniesLanded;
    /// <summary>v0.1.2 (bugs W1): colonies the Hive has heard are lost (a Psybug brought the word): what turns it to war. Leg: by nest, the leg a colony's scout walks.</summary>
    public int ColoniesHeardLost; public int[] Leg = [];
    /// <summary>v0.1.1 (A6.6): by nest, where a watching group looks at (what of ours it watches). ColoniesLanded: colonies that stood at the landing.</summary>
    public float[] WatchX = [], WatchZ = [];
    /// <summary>v0.1.2 (bugs W1, B3 3, the owner: no cheating): what its bodies have seen of us, each sighting stamped with who holds it (Saw), and the Hive's own copy (Mind): what reached it.
    /// Party: the stamp of the attack under way (its Psybugs carry the plan and what the party sees). PartyNews: news the party saw since its last messenger.</summary>
    public readonly Knowledge Saw = new(), Mind = new(); public const int Party = -1000; public int PartyNews, PartySent = -1;
    /// <summary>By nest: news it carries since its last messenger, when that left, and when what it carried last reached the Hive (-1 never); the place it last handed what it saw to, and when.</summary>
    public int[] NestNews = [], NestSent = [], NestDelivered = [], HandedTo = [], HandedAt = []; public bool[] Holding = [];
    /// <summary>By place: when the newest news from it that reached the Hive had left there (-1 none).</summary>
    public int[] HeardFrom = [];
    /// <summary>Psybug messengers out now (hive.json messenger.most at once, at most <see cref="MessengersMost"/>), and each place's mailbox (<see cref="MailEach"/> letters a place).</summary>
    public const int MessengersMost = 64, MailEach = 16;
    public readonly Messenger[] Messengers = new Messenger[MessengersMost]; public Letter[] Mail = []; public int Delivering;
    /// <summary>v0.3.2 (v032-bugs, G05): summons under way (hive.json summon.most at once, at most <see cref="SummonsMost"/>).</summary>
    public const int SummonsMost = 8; public readonly Summon[] Summons = new Summon[SummonsMost];
    /// <summary>v0.3.2 (v032-bugs, G05): the holes summons opened (their Numbers, a ring of <see cref="SummonHolesMost"/>) and the place whose household came up there: a hole hurt wakes that
    /// colony, as a work of its own would, rather than turning the whole Hive (WorkHurt). SummonHoleN: holes so far.</summary>
    public const int SummonHolesMost = 32; public readonly int[] SummonHole = new int[SummonHolesMost], SummonHolePlace = new int[SummonHolesMost]; public int SummonHoleN;
    public HiveAttack? Now; public readonly List<HiveAttack> Past = new(64);
    /// <summary>The arms race: of its dead, by what killed them (0 rounds, 1 blasts, 2 anything else) and by shell; bugs raised by shell; the shell new nests lean towards (-1: none yet).</summary>
    public readonly long[,] Killed = new long[3, 16]; public readonly long[] Grown = new long[16]; public int Lean = -1, ByRounds, ByBlast, ByBlade;
    /// <summary>Its dead and ours lying where carriers could fetch them: body places, and when that was seen.</summary>
    public readonly List<int> Dead = new(512), DeadBy = new(512);
    /// <summary>Parts of goods owed from the dead carried home, until they make a whole piece.</summary>
    public readonly float[] Owed = new float[WarState.Goods]; public bool FallSaid; public int ScoutN;
    public readonly Thought[] Thoughts = new Thought[64]; public int ThoughtN;
    /// <summary>What came back from the dead carried home, and what was paid for nests and places.</summary>
    public long Returned, PaidNests, PaidPlaces, Delivered;
    /// <summary>The lessons it has learnt, a bit for each <see cref="Lesson"/> (smoke is known from the start). MeleeLost, MeleeWon: bugs lost and men killed at close quarters. HumansHome: our men it has carried home.</summary>
    public ulong Known = 1; public int MeleeLost, MeleeWon, HumansHome;
    /// <summary>Build 4: its bugs killed between a tunnel's hole and its aim (the tunnels track counts them): the need of the lesson "beneath".</summary>
    public int BreachLost;
    /// <summary>Build 4 (tunnels): for every 256 m square, the longest range its bugs were hurt from there (0: none yet). Where a tunnel comes up keeps out of it (BattleSim.War.HiveDig.cs).</summary>
    public float[] ReachAt = [];
    /// <summary>By lesson: the tick its need was first met (it is learnt hive "settle" seconds later), -1 not met. Used: a bit for each lesson the player has been told of.
    /// v0.3.3 (contract): 16 slots (v0.3.2 had 8): the lessons pits, hill and sky are 6, 7, 8. An old save's 8 can't be filled into 16: it does not open (a clean SaveTrouble).</summary>
    public readonly int[] LearnAt = [-1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1]; public ulong Used = 1;
    /// <summary>Where bugs fought lately (a bug hurt, or at somebody's throat), merged within 25 m, and when: carriers keep away from these (hive "carry"). A ring; Fights: the next to reuse.</summary>
    public readonly float[] FightX = new float[256], FightZ = new float[256]; public readonly int[] FightAt = new int[256]; public int Fights, FightLast;
    /// <summary>Its seat at the table (Build 3, item 4): every order it gives waits hive.delay seconds and passes the hand limit. Clocks: see <see cref="BattleSim"/> HiveHand.</summary>
    public readonly Seat Seat = new();
    /// <summary>Something new seen (a square not seen lately, a building of ours found or seen fallen): counted, so a new attack is planned only when there is news, or every ten seconds.</summary>
    public int News, PlannedNews = -1, PlannedAt = -100000;
    /// <summary>Build 4: its tunnels (hive.json tunnel.most; 24 places), each with up to six turning points, and its sectors (what probes found). War/Build4State.cs.
    /// v0.1.2 (bugs W1): a tunnel is dug by a Tunnel bug and stays as a pair of holes; each pair has its ring of bodies inside (InsideMost places, sized from tunnel.inside at the start):
    /// the body, the tick it comes out, and the end it comes out of (0 the first hole, 1 the second).</summary>
    public const int TunnelsMost = 24, TunnelWays = 6, InsideMost = 512;
    public readonly Tunnel[] Tunnels = new Tunnel[TunnelsMost]; public readonly float[] TunnelWayX = new float[TunnelsMost * TunnelWays], TunnelWayZ = new float[TunnelsMost * TunnelWays];
    public int Inside; public int[] InBody = [], InDue = []; public byte[] InOut = []; public readonly int[] InN = new int[TunnelsMost];
    /// <summary>By pair and end (tunnel * 2 + end): the tick the last body is due out there, so they come up one after another (tunnel.pour a second).</summary>
    public readonly int[] InLast = new int[TunnelsMost * 2];
    /// <summary>v0.1.2 (bugs W1): by nest, its way through tunnels to an order (NestRoute): legs (the hole it goes in by, tunnel * 2 + end, <see cref="RouteMost"/> a nest), how many, the one it
    /// is on, since when, the order at the end; how many of its bodies are inside a tunnel now; when they last came out of one.</summary>
    public const int RouteMost = 6;
    public int[] Route = [], RouteN = [], RouteK = [], RouteAt = [], InTunnel = [], CameOut = []; public Dirtside.Sim.Order[] RouteTo = [];
    public readonly SectorBook Sectors = new();
    /// <summary>v0.2.1 (playable bugs): by nest, the person's last order stands (the swarm's own reflexes leave it be; the link and going wild do not). Sized in SizeMind.
    /// Points: lesson points (bodies carried home). Learning: the lesson being learnt (its place in hive.json "lessons"), -1 none.</summary>
    public bool[] Held = []; public int Points, Learning = -1;
    /// <summary>v0.3.1 (contract; v031-regroup, plan 02). By nest: the household its bugs are joining (-1 none) and the tick it began. Sized lazily at the top of StepRegroup (an old save
    /// lacks them). Regroups: regroups so far (rises only when bugs moved); the last went from RegroupFrom to RegroupTo1 (nest numbers), its bugs running to RegroupX, RegroupZ.</summary>
    public int[] RegroupTo = [], RegroupAt = []; public int Regroups, RegroupFrom = -1, RegroupTo1 = -1; public float RegroupX, RegroupZ;
    /// <summary>v0.3.2 (v032-bugs, G08). By nest, sized lazily (an old save lacks them): a patrol's round of points (PatrolN: how many, 0 not a patrol; PatrolX, PatrolZ: <see cref="PatrolPoints"/>
    /// a nest), the point it walks to (PatrolK), when it set out for it and when it got there (-1 not yet), when it last decided its walk, its first body's Id when it became a patrol
    /// (a slot raised again is not a patrol), what it does (PatrolDo: 0 walking, 1 summoning, 2 fighting). SawAt: when its eyes last saw men (a patrol, or a household answering a summons),
    /// SawMen and SawX, SawZ: how many and their middle. SummonedAt: when one of its Psybugs last began a summons.</summary>
    public const int PatrolPoints = 6;
    public int[] PatrolN = [], PatrolK = [], PatrolAt = [], PatrolHere = [], PatrolOrd = [], PatrolId = [], SawAt = [], SawMen = [], SummonedAt = []; public float[] PatrolX = [], PatrolZ = [], SawX = [], SawZ = []; public byte[] PatrolDo = [];

    // ---- v0.3.3 (contract, E:/Dirtside-data/v033-prep/contract.md). Each owned by the track named; until it fills them they stay as set here and change nothing. Saved with the war.
    /// <summary>v033-pit (H06): the Lychs with a job (<see cref="LychsMost"/>), and the stops of our vehicles felt in the ground: a ring of <see cref="StoodMost"/> 8 m cells (StoodKey: the
    /// cell, -1 empty; StoodN: separate stops there; StoodAt: the last), and by truck slot (BattleSim.TruckSlots) the cell it stands on now and since when (-1: moving).</summary>
    public const int LychsMost = 64, StoodMost = 256; public readonly Lych[] Lychs = new Lych[LychsMost];
    public readonly int[] StoodKey = NewFilled(StoodMost), StoodN = new int[StoodMost], StoodAt = new int[StoodMost], StoodCell = NewFilled(BattleSim.TruckSlots), StoodSince = NewFilled(BattleSim.TruckSlots); public readonly bool[] StoodCounted = new bool[BattleSim.TruckSlots];
    /// <summary>v033-hill (H01): its bugs killed by men of ours firing from a trench or dug in (the need of the lesson "hill"); when it last grew a Verger household; the hill raid's household
    /// (nest number, -1 none), the trench or bank line it goes for (its building Number, -1 none) and when that raid began.</summary>
    public int TrenchLost; [Save.Starts(-100000)] public int LastVerger = -100000; [Save.Starts(-1)] public int HillNest = -1; [Save.Starts(-1)] public int HillLine = -1; [Save.Starts(-1)] public int HillAt = -1;
    /// <summary>v033-bomber (H08): its bugs killed by bursts fired from further than mourner.farFrom (the need of the lesson "sky"); the far stings it remembers (a ring of 16: where the mark is,
    /// the way the shot came, when; SkyLeadN: the next to reuse); by nest, raised as a flight of Mourners (sized lazily: an old save lacks it).</summary>
    public int FarLost; public readonly float[] SkyLeadX = new float[16], SkyLeadZ = new float[16], SkyLeadYaw = new float[16]; public readonly int[] SkyLeadAt = new int[16]; public int SkyLeadN; public bool[] Flight = [];
    /// <summary>v033-ages (H02): the Hive's works that have stood (WorksGrown, 0..3: its growth is 1 + WorksGrown; Grown above is the bugs raised by shell), the bodies carried home this war (either side), the outline growing now (its building
    /// Number, -1 none), when a growing one was last brought down, and by row the Number of the work that stood (-1 none; an old save: read through a length check).</summary>
    public int WorksGrown, BodiesHome; [Save.Starts(-1)] public int Growing = -1; [Save.Starts(-100000)] public int GrowLostAt = -100000; public int[] GrowthWork = [-1, -1, -1];
    // ---- v0.3.4 (contract, E:/Dirtside-data/v034-prep/contract.md). Each owned by the track named. Saved.
    /// <summary>v034-hive (B26): what its Listening floors felt for the bug player's rough rings: where, how wide (m), when (tick); FeltN the next to reuse (a ring of 32).</summary>
    public readonly float[] FeltX = new float[32], FeltZ = new float[32], FeltR = new float[32]; public readonly int[] FeltAt = NewFilled(32); public int FeltN;
    /// <summary>v034-hive (B06, B16, B26): when the computer Hive last grew a housing warren, a Cistern, a Listening floor (tick).</summary>
    [Save.Starts(-100000)] public int HousingAt = -100000; [Save.Starts(-100000)] public int CisternAt = -100000; [Save.Starts(-100000)] public int FeelerAt = -100000;
    /// <summary>v034-thatch (B05): Mourners lost to sky rounds (lesson "round" counts them); SkyFeltX/Z/At: where sky rounds that hurt a linked flight came from, and when (a ring of 16; SkyFeltN next).</summary>
    public int RoundLost; public readonly float[] SkyFeltX = new float[16], SkyFeltZ = new float[16]; public readonly int[] SkyFeltAt = NewFilled(16); public int SkyFeltN;
    // ---- v0.3.6 (contract, E:/Dirtside-data/v036-prep/contract.md). Owned by v036-legs (D21, D22). Saved.
    /// <summary>v036-legs: by household, the person's Shift-queued orders: household h's k-th waits at [h * hive.json bugPlayer.houseOrders + k] (QueueX, QueueZ: where; QueueKind: its
    /// OrderKind as a byte), QueueN[h] of them. Sized at the start of a war (SizeHouseQueues, Battle/BattleSim.V036.cs); an old save lacks them: read through a length check.</summary>
    public float[] QueueX = [], QueueZ = []; public byte[] QueueKind = []; public byte[] QueueN = [];

    private static int[] NewFilled(int n) { var a = new int[n]; Array.Fill(a, -1); return a; }
}

/// <summary>What the Hive can learn, in order: smoke, soaking up fire, flame, gas, blasts (hive.json "lessons").</summary>
internal enum Lesson : byte { Smoke, Soak, Flame, Gas, He,
    /// <summary>Build 4: coming up from a tunnel beneath our troops (hive.json lesson "beneath").</summary>
    Beneath,
    /// <summary>v0.3.3 (contract): v033-pit the Lych under worn ground (hive.json lesson "pits"); v033-hill the Verger that fills trench lines ("hill"); v033-bomber the Mourners' stones
    /// ("sky"). <see cref="HiveMind.LearnAt"/> has 16 slots.</summary>
    Pits, Hill, Sky,
    /// <summary>v0.3.4 (contract): v034-thatch flying round known sky guns (hive.json lesson "round"); v034-hive Basket bugs carry wide baskets (lesson "loads", shown "Wide baskets"). 11 of 16 slots.</summary>
    Round, Loads,
    /// <summary>v0.3.6 (contract; v036-bore, D10): the Deep Bore for the Hive (hive.json lesson "sinking"). 12 of 16 slots.</summary>
    Sinking }
