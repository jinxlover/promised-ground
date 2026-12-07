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
}

/// <summary>Something of ours the Hive's bodies have seen. Gone: seen fallen, or looked for and not found.</summary>
internal struct HiveKnows { public int Number, Kind, Tick; public float X, Z; public bool Gone; }

/// <summary>One attack: where it goes, which nests, where they gather, and how it is going.</summary>
internal sealed class HiveAttack
{
    public float X, Z, GX, GZ, GX2, GZ2; public int Target = -1, Began, StruckAt = -1, Start, Most; public byte Phase; public string What = "";
    public const byte Gathering = 0, Striking = 1, Ended = 2;
    public readonly List<int> Nests = new(16);
    /// <summary>Soak waves (Build 3, item 2): the nests sent first to soak up fire and open a breach (a part of Nests). Wave: 0 one wave, 1 the main body waits, 2 it goes for the gap, 3 it is on the aim.
    /// SoakStart, MainStart: fighters of each at the strike. Gap: where a soak bug came nearest the aim (GapD its distance, -1 none yet). Released: when the main body went.</summary>
    public readonly List<int> Soak = new(16); public byte Wave; public int SoakStart, MainStart, Released = -1; public float GapX, GapZ, GapD = -1;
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
    public const byte Home = 0, Attacking = 1, Defending = 2, Founding = 3, Scouting = 4, /* v0.1.1 (A6.6, opening W1): a group sent from the nearest colony to watch our base from afar */ Watching = 5;
    public int LastSpread, Raised, NextScout, RestUntil, Attacks, CalledBack, ThinkAt, AwakeAll = -1;
    /// <summary>v0.1.1 (A6, opening W1). ColoniesMade: colonies that ever stood (those of the landing and those founded later); ColoniesLost: of them, lost. The Hive turns to war when
    /// hive.json opening.colonyShare of them are lost. Watchers: watching groups raised so far (the first ones are free, those that replace the dead are paid). NextWatch: when the watchers
    /// next look for a new spot. Why: what turned it (0 not yet, 1 the fortress, 2 the colonies, 3 the time).</summary>
    public int ColoniesMade, ColoniesLost, Watchers, NextWatch, Why, ColoniesLanded;
    /// <summary>v0.1.1 (A6.6): by nest, where a watching group looks at (what of ours it watches). ColoniesLanded: colonies that stood at the landing.</summary>
    public float[] WatchX = [], WatchZ = [];
    /// <summary>What its bodies have seen of us: for every 256 m square the last tick somebody of ours was seen there (0: never), how many, and whether trucks.</summary>
    public int[] SeenAt = []; public ushort[] SeenMen = []; public bool[] SeenWheels = []; public float[] SeenX = [], SeenZ = [];
    public readonly List<HiveKnows> Buildings = new(256);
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
    /// <summary>By lesson: the tick its need was first met (it is learnt hive "settle" seconds later), -1 not met. Used: a bit for each lesson the player has been told of.</summary>
    public readonly int[] LearnAt = [-1, -1, -1, -1, -1, -1, -1, -1]; public ulong Used = 1;
    /// <summary>Where bugs fought lately (a bug hurt, or at somebody's throat), merged within 25 m, and when: carriers keep away from these (hive "carry"). A ring; Fights: the next to reuse.</summary>
    public readonly float[] FightX = new float[256], FightZ = new float[256]; public readonly int[] FightAt = new int[256]; public int Fights, FightLast;
    /// <summary>Its seat at the table (Build 3, item 4): every order it gives waits hive.delay seconds and passes the hand limit. Clocks: see <see cref="BattleSim"/> HiveHand.</summary>
    public readonly Seat Seat = new();
    /// <summary>Something new seen (a square not seen lately, a building of ours found or seen fallen): counted, so a new attack is planned only when there is news, or every ten seconds.</summary>
    public int News, PlannedNews = -1, PlannedAt = -100000;
    /// <summary>Build 4: its tunnels (hive.json tunnel.most; 24 places), each with up to six turning points, and its sectors (what probes found). War/Build4State.cs.</summary>
    public const int TunnelsMost = 24, TunnelWays = 6;
    public readonly Tunnel[] Tunnels = new Tunnel[TunnelsMost]; public readonly float[] TunnelWayX = new float[TunnelsMost * TunnelWays], TunnelWayZ = new float[TunnelsMost * TunnelWays];
    public readonly SectorBook Sectors = new();
}

/// <summary>What the Hive can learn, in order: smoke, soaking up fire, flame, gas, blasts (hive.json "lessons").</summary>
internal enum Lesson : byte { Smoke, Soak, Flame, Gas, He,
    /// <summary>Build 4: coming up from a tunnel beneath our troops (hive.json lesson "beneath").</summary>
    Beneath }
