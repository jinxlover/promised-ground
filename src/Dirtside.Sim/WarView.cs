using System.Numerics;

namespace Dirtside.Sim;

// What a war shows beyond a battle, and what the panels may ask. Like View.cs: read between steps, never written. Everything is changed through ICommanded.Give.
// Buildings are PlaceViews too (PlaceView.Id = BuildingNow.Number), so the picture draws them without reading this file.

/// <summary>What is dug, made, carried and used. The number is also the place in <see cref="ISimView.Items"/>, so it is what <see cref="Cargo.Item"/> means. Food: bread for us, sap for them.
/// IronOre (Build 4): dug iron that a furnace smelts into Iron; at the end, so the older numbers stay. Rockets (Build 5, item 20): the Sower's own good, made at the ammunition works after
/// Rocketry and carried like shells to supply depots and the repair depot; at the end too. Arrays with a place for each good are marked [Grows].
/// Steel (v0.1.1, A5): iron smelted again with a little coal at the advanced furnace; the Construction Vehicle and the tanks cost it. At the end.
/// v0.3.4 (contract; v034-stores, B11): Stone, quarried rock for concrete and crib fill (walls, gates, towers, the Magazine pay in it); bugs never take it. At the end.</summary>
public enum Good : byte { None, Cartridges, Shells, Iron, Copper, Coal, Food, Howitzer, Mortar, IronOre, Rockets, Steel, Stone }

/// <summary>What a kind of building is for. The rules ask this, never the name.</summary>
public enum Purpose : byte
{
    /// <summary>The landed ship, or the Hive. When it falls the war is over.</summary>
    Headquarters,
    /// <summary>Digs the ore it stands on.</summary>
    Mine,
    /// <summary>Food, anywhere.</summary>
    Farm,
    /// <summary>Makes goods from goods (<see cref="RecipeInfo"/>).</summary>
    Works,
    /// <summary>Keeps goods; squads and guns in its reach draw from it.</summary>
    Depot,
    /// <summary>A gun and its crew. Built from a finished gun.</summary>
    Gun,
    /// <summary>Banks of earth along a drawn line. Stops nothing but bullets and eyes.</summary>
    Bank,
    /// <summary>A nest's way into the ground.</summary>
    Burrow,
    /// <summary>Carries the Hive's link.</summary>
    Tower,
    /// <summary>A trench along a drawn line, dug a piece at a time.</summary>
    Trench,
    /// <summary>A buried concrete box for one squad: slits and two machine gun nests in front, a steel door at the back.</summary>
    Bunker,
    /// <summary>A listening post: sees land and bugs as far as its reach.</summary>
    Post,
    /// <summary>Where medics bring gassed men to sleep it off.</summary>
    Hospital,
    /// <summary>Fits squads with kit (<see cref="KitInfo"/>).</summary>
    Fitting,

    // ---- Build 4 (v0.1.2, C0: the sonic fence, poles, pipe, pump, boiler and steam engine went with power)
    /// <summary>A furnace labourers feed by hand: iron ore and coal into iron.</summary>
    HandFurnace,
    /// <summary>The bugs' way up from a tunnel (bug name: [NAME SLOT]).</summary>
    BugHole,
    // (v0.1.2, C0: Belt and Arm went with the belts)

    // ---- Build 5
    /// <summary>The repair depot (C0; supply W2 and vehicles-wire W4 fill it): mends vehicles parked in its reach, two at once, for iron, no Engineers; stores rockets. Until then a plain building.</summary>
    RepairDepot,

    // ---- v0.1.1 (C0). Until the tracks named fill them in, each is a plain building.
    /// <summary>An ammo crate (supply W1): a small store near the front holding rounds, shells and rockets; a squad's runner refills it from a supply depot. May stand outside the border.</summary>
    Crate,
    /// <summary>The advanced furnace (steel W2; v0.1.2 coal-fired, crewed by labourers): smelts iron and a little coal into steel (works.json advancedFurnace).</summary>
    AdvancedFurnace,

    // ---- v0.1.2 (C0). Until the tracks named fill them in, each is a plain building.
    /// <summary>economy W1: goods set down on the ground (a dropped load, a crate that couldn't stand); never built by hand. Labourers carry it away.</summary>
    Pile,
    /// <summary>economy W1: a home; its row says how many it beds (Home, Bunkhouse and Block are rows of it). Beds raise the population cap.</summary>
    Home,
    /// <summary>defences W3: a spotlight. It shines by itself from dusk to dawn.</summary>
    Light,
    /// <summary>defences W3: barbed wire along a drawn line; tank traps along a drawn line.</summary>
    Wire, Traps,
    /// <summary>rooms W4: the bugs' storeyed Warren (living and ruin kinds are rows of it).</summary>
    Warren,

    // ---- v0.3.2 (contract). Until the track named fills it, no building of that purpose exists.
    /// <summary>v032-field (G10): a belt of land mines along a drawn line (a line of pieces, as wire). Hidden from the bugs' eyes.</summary>
    Mines,
    /// <summary>v032-orbit (G01): a weapon drop from orbit: kits strapped round a post; squads beside it are fitted by the fitting hall's rules; empty, it stays as an iron frame.</summary>
    KitCrate,
    // ---- v0.3.3 (contract, E:/Dirtside-data/v033-prep/contract.md). Until the track named fills it, no building of that purpose exists.
    /// <summary>v033-ages (H02): one of the Hive's grown works (the Turning place, the Hearth, the Moulting hall; our soldiers' Meat pile, Smoke hole, Cocoon shed): raised by Masons as an
    /// outline beside the Great Comb, it counts as a growth once it stands. Not a home, no rooms, never taken back.</summary>
    Growth,
    // ---- v0.3.4 (contract, E:/Dirtside-data/v034-prep/contract.md). Until the track named fills it, no building of that purpose can be built (its war.json row has canBuild false).
    /// <summary>v034-walls (B01): an iron-crib wall along a drawn line (a line of pieces, as wire): a bare ditch outside, a fire step inside; men stand on its step.</summary>
    Wall,
    /// <summary>v034-walls (B02): a gate set across a wall: opens for ours, shuts when bugs come near (PlaceView.Open).</summary>
    Gate,
    /// <summary>v034-sky (B17): a sack ring with one heavy machine gun and its own crew of two (the post-crew list).</summary>
    GunNest,
    /// <summary>v034-sky (B03): a crewed pit with a twin 30 mm mount under a turning hood; fires only at flyers.</summary>
    SkyGun,
    /// <summary>v034-garrison (B10): the Muster hall, a drill hall with its own line for soldiers, as the ship's.</summary>
    Muster,
    /// <summary>v034-stores (B13): holds ammunition only; goes up when it falls more than a share full.</summary>
    Magazine,
    /// <summary>v034-walls (B07): the bugs' grown bank of spoil and paste along a drawn line (a line of pieces). Wheels can't cross; men climb it slowly.</summary>
    Ridge,
    /// <summary>v034-hive (B26): the Listening floor (our soldiers' "Feeler pit"): a bug work that feels our wheels, digging and marching within its reach.</summary>
    Feeler,
    /// <summary>v034-hive (B16): the Cistern (our soldiers' "Cask pit"): a bug store and drop-off for Basket bugs.</summary>
    Cistern,
    /// <summary>v0.3.5 (contract; v035-raid, C17): a young of the Hive taken alive, in a cradle our men carry (as a crate, never a store of goods). Never built: made by the take.</summary>
    Cradle,
    // ---- v0.3.10
    /// <summary>v0310-strip: an airstrip, drawn by OrderKind.StripDraw (never Build): a line of 30 m pieces on one levelled plane (<see cref="StripNow"/>, <see cref="StripGuess"/>).</summary>
    Airstrip,
    /// <summary>v0310-hangar: a shed for two aircraft. Placed with Build: it snaps to the long side of an airstrip, one to a piece (<see cref="BuildGuess.Snapped"/>), and its line makes the aircraft (<see cref="HangarNow"/>).</summary>
    Hangar,
}

/// <summary>What kinds of building are lines and which are dug, so tools and rules ask one place instead of naming Bank and Trench.</summary>
public static class Purposes
{
    /// <summary>Drawn along a line with the line tool: banks and trenches; v0.1.2 (defences W3): barbed wire and tank traps.</summary>
    public static bool IsLine(this Purpose p) => p is Purpose.Bank or Purpose.Trench or Purpose.Wire or Purpose.Traps or Purpose.Mines or Purpose.Wall or Purpose.Ridge or Purpose.Airstrip; // v0.3.2 (contract; v032-field): land mines. v0.3.4 (contract; v034-walls): walls and ridges. v0310-strip: the airstrip
    /// <summary>Dug into the ground (cover, labour only): banks and trenches.</summary>
    public static bool IsDug(this Purpose p) => p is Purpose.Bank or Purpose.Trench;
    /// <summary>v0.3.4 (contract; v034-walls): a line whose standing pieces are blocks in the ground grid (the wall's cribs). The Ridge is raised earth, not a block (LineBlocks covers its wheels).</summary>
    public static bool IsSolidLine(this Purpose p) => p is Purpose.Wall;
}

/// <summary>What something costs. Only what is above 0 counts. v0.3.2 (contract; v032-orbit, G01): Cartridges and Shells, for the calls from orbit (paid from the colony's stock).</summary>
public readonly record struct Cost(int Iron, int Copper, int Coal, int Food, int Howitzer = 0, int Mortar = 0, int IronOre = 0, int Rockets = 0, int Steel = 0, int Cartridges = 0, int Shells = 0, int Stone = 0) // v0.3.4 (contract; v034-stores): Stone
{
    public int this[Good g] => g switch { Good.Iron => Iron, Good.Copper => Copper, Good.Coal => Coal, Good.Food => Food, Good.Howitzer => Howitzer, Good.Mortar => Mortar, Good.IronOre => IronOre, Good.Rockets => Rockets, Good.Steel => Steel, Good.Cartridges => Cartridges, Good.Shells => Shells, Good.Stone => Stone, _ => 0 };
}

/// <summary>One kind of building, for the build bar. Number: what an order calls it. Locked: "" or what must be researched first. The size is in <see cref="KindInfo"/>. Room: men it takes inside (bunkers, hospitals), 0 none.</summary>
public readonly record struct BuildingInfo(int Number, string Name, string Shown, string Means, Side Side, Purpose Does, Cost Cost, float Seconds, int Crew, float Reach, float HalfWide, float HalfDeep, float Height, bool CanBuild, string Locked, int Room = 0, string[]? BuiltBy = null, string Improves = "", // v0.1.2 (ui-build W4): Improves, the kind this one is built over in place (war.json "improves"; "": none)
    float Eye = 0, byte Page = 0, byte Slot = 0, float SkyReach = 0, float Fire = 0, float FireLeast = 0, float Arc = 0, byte OnWall = 0, Good[]? Digs = null, bool Fixed = false) // v0.3.4 (contract): see the remarks
{
    // v0.3.4 (contract, E:/Dirtside-data/v034-prep/contract.md; filled in BuildingKinds, BattleSim.War.View.cs, from the war.json row): Eye (v034-garrison): the squad's lookout height inside, m above
    // its foot (0: the old rule). Page, Slot (v034-hand, B19): its fixed square on the build list (page 1.., slot 1..12; 0: none, the hand packs it after the fixed ones). SkyReach (v034-sky): how far its
    // sky gun reaches (m; 0 none). Fire, FireLeast (v034-hand, B18): how far its gun reaches and its least range (m; from weapons.json by the row's "fires"); Arc: degrees either side of its
    // front its gun turns (0: all round). OnWall (v034-hand, B21; v034-walls): 2 must stand on a wall (the gate), 1 may (the gun tower), 0 no. Digs (v034-stores): the goods a mine row digs
    // (null: every good but stone). Fixed (v034-garrison): the ship and its sections (never rebuilt, never taken down).
    /// <summary>Build 5 (item 4, select W1): who may build it: "engineers", "plough", "workers", "squad" (a rifle squad's own engineer). war.json "builtBy"; none given: Engineers only.
    /// v0.1.1 (A5): the Construction Vehicle ("plough") builds everything Engineers may build, as well as the lines it already digs.
    /// v0.3.2 (v032-workers, G02): labourers sent by hand build everything Engineers may build, as well as the lines given to them ("workers").</summary>
    public bool By(string builder) => builder == "plough" ? Listed("engineers") || Listed("plough") : builder == "workers" ? Listed("engineers") || Listed("workers") : Listed(builder);
    private bool Listed(string builder) => BuiltBy is null ? builder == "engineers" : Array.IndexOf(BuiltBy, builder) >= 0;
}

/// <summary>One thing a works can make. Number: what <see cref="OrderKind.Switch"/> calls it.</summary>
public readonly record struct RecipeInfo(int Number, string Shown, string Building, Good Makes, int Many, float Seconds, Cost From, string Locked)
{
    /// <summary>v0.1.1 (cards): its war.json name (the card picture "card.recipe.ox"), and the idle workers it takes as a crew when made (0: none).</summary>
    public string Name { get; init; } = ""; public int Crew { get; init; }
}

public enum Made : byte { Squad, Engineers, Labourers, Transport, Research, Nest, Officer,
    /// <summary>A Plough, the Engineers' digging machine.</summary>
    Plough,
    /// <summary>Kit for one squad, made at a fitting hall (<see cref="KitInfo"/>).</summary>
    Kit,
    /// <summary>Build 4: mobile artillery, a howitzer on tracks, made at the gun works.</summary>
    HowitzerTank,
    /// <summary>Build 4: the battle tank (the Ox), made at the gun works.</summary>
    BattleTank,
    /// <summary>Build 5 (item 20): the Sower, the unguided rocket truck that replaces the gun truck (shown "Sower"; the sower track). It is made at the gun works behind Rocketry; its crew of 3 comes from idle workers.</summary>
    Sower,
    /// <summary>v0.1.2 (C0; economy makes it, rooms uses it): the Clearing squad of eight (a sergeant, five short guns, two riflemen with grenade baskets).</summary>
    ClearingSquad,
    /// <summary>v0.3.9 (contract two; v039-medics, N5): a Medic team. No row of war.json makes it until that track adds one.</summary>
    MedicTeam,
    /// <summary>v0310-hangar: an aircraft, put together in an empty bay of a hangar. Its row in war.json makes has the name of its row in craft.json.</summary>
    Craft }

/// <summary>One thing a headquarters can make: people, trucks, research. Number: what <see cref="OrderKind.Make"/> calls it. Why: "" or why it can't be ordered now.
/// Needs (Build 4): the names of what must be researched first, all of them (empty: nothing). Icon: the picture's name for the research tree's card ("" none yet).</summary>
public readonly record struct MakeInfo(int Number, string Name, string Shown, string Means, Side Side, Made Made, Cost Cost, float Seconds, bool Done, string Why)
{
    public IReadOnlyList<string> Needs { get; init; } = [];
    public string Icon { get; init; } = "";
    /// <summary>v0.1.1 (cards): the idle workers it takes as a crew (0: none), for its cost card.</summary>
    public int Crew { get; init; }
    /// <summary>v0.3.3 (contract; v033-ages): the age a research belongs to (war.json makes "age"; 0 for anything else, read as 1 on the research tree).</summary>
    public int Age { get; init; }
    /// <summary>v0.3.4 (contract; v034-garrison, B10): the building kinds (war.json names) where it may be made: its "at" and its "also" (the Muster hall, the Quarters).</summary>
    public IReadOnlyList<string> Where { get; init; } = [];
}

/// <summary>A building as it stands. Number: what orders call it, never used again in one war. Why: why it doesn't work, "" when it does. Crew: who is there, of how many. Known: our side has seen it; what isn't known is not to be shown or named.
/// Long: a bank or trench line, so many metres long; X, Z is its middle and Yaw its way. Built: the share of it dug from its start.
/// RallyOn: the building (Number) those made here go to, or -1: the ground at RallyX, RallyZ. Teams: Engineer teams working on it. Gain: how fast it grows now, of its whole a second. Inside: men in it, of Room.
/// Build 5 (C0): Flooded: a dug work whose floor is under war.json liquid.flooded of blood or juice (liquid-sim W2). LastSeen: a bug building as our side last saw it, not as it stands (fog W2).
/// Dug: a bit for each piece of a line (builders.lineStep metres; foxholes one piece each), set when that piece is dug, in any order (builders W2; 0: read Built as before). Waiting: an ordered
/// ghost not yet paid, waiting for goods (ghosts W3). Doomed: marked for Deconstruct, workers will take it down (place-rules W3).
/// v0.1.2 (C0), each filled by the track named: Takes: the kinds of ammo a crate takes in, a bit each (crates W2). Pair: a bug hole's other end, by Number, -1 none (bugs W1). Beds: what a home
/// adds to the population cap (economy W1). Enough: a works stood down, holding enough (economy W1). Secured: the squad that secured it, -1 none; RoomsCleared, RoomsAll, Floors: a Warren's or
/// building's rooms cleared, its rooms and floors; EggsGone: a bit for each egg chamber destroyed; Flag: a flag hangs from it (rooms W4). Cut: drawn cut away now (cutaway W3).
/// v0.3.2 (contract), each filled by the track named for our own buildings only (the far side's keep the defaults): CrewMost, CrewHand: a crewed site's kind's crew (the + limit) and the
/// labourers there by hand (v032-workers; CrewFull is then the number the player set). FallBack: our side's fall-back flag stands on it (v032-field, G15). Stock: a supply depot's
/// ammunition, 0..1 of its room (-1: not a depot); Supply: 0 fed, 1 running short, 2 none (v032-field, G19).</summary>
public readonly record struct BuildingNow(int Number, int Kind, Side Side, float X, float Z, float Yaw, float Built, float Health, float HealthFull, float Busy, int Crew, int CrewFull, int Recipe, bool Ruin, float RallyX, float RallyZ, string Why, bool Known = true, float Long = 0,
    int RallyOn = -1, int Teams = 0, float Gain = 0, int Inside = 0, int Room = 0, bool Flooded = false, bool LastSeen = false, ulong Dug = 0, bool Waiting = false, bool Doomed = false, Good Short = Good.None, HoleClosed Closed = HoleClosed.Open,
    byte Takes = 7, int Pair = -1, int Beds = 0, bool Enough = false, int Secured = -1, int RoomsCleared = 0, int RoomsAll = 0, int Floors = 0, bool Cut = false, uint EggsGone = 0, bool Flag = false,
    int CrewMost = 0, int CrewHand = 0, bool FallBack = false, float Stock = -1, byte Supply = 0, /* v0.3.4 (contract; v034-hive, B06): a warren the bugs grew as housing (adds room to its place) */ bool Housing = false,
    /* v0.3.5 (contract): v035-siege (C13) Alight, it burns now; Burnt, it fell to flame; v035-raid (C17) Study, seconds left of a young's study here (0: none) */ bool Alight = false, bool Burnt = false, float Study = 0); /* v0.1.2 (C0): see BuildingNow's summary */ // Build 5 (gaps): Short: what a Waiting ghost is short of now (None: the goods are there; it waits for builders). Closed (owed-rules review): how a bug hole closed, as PlaceView.Closed

/// <summary>One kind of goods in one store. Coming: on its way there. Want: what the carriers try to keep there.
/// Shared (v0.1.8 ui, item 23): Has and Most are every linked store's together (the ship and linked depots pool goods), not this building's own.</summary>
public readonly record struct StoreNow(Good Good, int Has, int Coming, int Most, bool Shared = false);

/// <summary>One kind of goods over a whole side. In, Out: each minute, over the last two. Ready: what can be used now; Most: room for it in all stores (0: not counted).</summary>
public readonly record struct StockNow(Good Good, int Has, float In, float Out, int Ready = 0, int Most = 0);

/// <summary>Something waiting to be made. Part: 0..1 done (only the first goes on). Paid: the price has been taken.</summary>
public readonly record struct QueueNow(int Make, float Part, bool Paid, string Why, bool Repeat = false, byte Nest = 0); /* v0.3.3 (contract): Nest: at a place of the Hive, the household asked for: 0 mixed, 1 fire, 2 a Verger household (v033-hill), 3 a flight of Mourners (v033-bomber); Make is then that make's number */ // v0.1.2 (ui-build W4): Repeat: this make goes round again when made (the loop mark)

/// <summary>A circle in which the Hive's link reaches every bug: its own, a psy tower's. Only those our side knows of.</summary>
public readonly record struct LinkNow(int Building, float X, float Z, float Reach);

public enum LineState : byte { Quiet, Moving, Waiting, Cut }

/// <summary>The line of supply to a depot or a works. X, Z: where it was cut. Men (v0.1.1, A2): men carry it on foot; Trucks then counts the men on it.</summary>
public readonly record struct LineNow(int From, int To, LineState State, int Trucks, float X, float Z, string Why, bool Men = false);

/// <summary>Ore in the ground. Found: the player may know of it (v0.2.1: found by the viewer's side; the bugs' finds in a war played as the bugs).</summary>
public readonly record struct PatchNow(int Number, Good Good, float X, float Z, float Radius, int Left, int Full, bool Found);

/// <summary>A nest of bugs as our side knows it: where it was last seen, how many, when (tick), and whether somebody sees it now. Group: the known enemy group's GroupInfo.Number.
/// v0.2.1: told from the viewer's side: in a war played as the bugs it is a squad of men as the bugs know it (Group: the squad's number; Able: men seen). Never index households with it.</summary>
public readonly record struct KnownBugs(int Group, int Able, float X, float Z, int Tick, bool Now);

/// <summary>Whether a building may be put there. Why: what is wrong, or "" ; Patch: the ore it would dig, or -1. Seconds: building time for one team, the way there not counted.
/// Build 5 (C0): Blocker: the building (Number) in the way, or -1. Outside: refused only because the place is outside our influence (place-rules W3; the edge is drawn then).
/// v0.3.4 (contract): Place, Key (v034-hive fills, v034-hand reads, B22): the bug place (the Hive or a colony's burrow, by Number; -1 none) a growing would join, and the refusal's bug-words key
/// ("noplace", "taken", ...; "" none). Share, Snapped, SnapX, SnapZ, SnapYaw (v034-hive, B15): grown on an unburnt husk of its kind: the share of the price paid, and the husk's spot and facing.</summary>
public readonly record struct BuildGuess(bool Can, string Why, int Patch, float Seconds, bool CanPay, int Blocker = -1, bool Outside = false, int Place = -1, string Key = "", float Share = 1, bool Snapped = false, float SnapX = 0, float SnapZ = 0, float SnapYaw = 0);

/// <summary>v0.1.2 (C0; was News, which is gone from the game): one thing the Hive thinks, for the developer panel only (<see cref="IWar.CopyThoughts"/>). Plain words with a place.</summary>
public readonly record struct Thought(int Tick, string Words, float X, float Z);

/// <summary>The whole war at a glance. Ours, Theirs: numbers of the two headquarters. Awake: the Hive has turned to war (v0.1.1: it was "the bugs fight"; colonies may fight before it). Left: how many more squads fit into this war.
/// GuessX, GuessZ, GuessR: the circle in which orbit saw the Hive at the landing (R 0: none). HiveFound: one of ours has seen the Hive itself.
/// AideMode, AideState, AideWhy: the AI commander: what it was told (0 nothing), what it is doing, and why, in a few words.
/// v0.1.2 (C0; economy W1 fills them): Labourers, LabourersIdle: our labourers and those with nothing to do (was Workers, WorkersFree; Trucks and TrucksIdle are gone).
/// Population: everything of ours that lives and counts against the cap; PopulationCap: the cap from the ship's bunks and our homes (0: not counted yet). Carrying: labourers carrying goods now.</summary>
public readonly record struct WarNow(int Ours, float OursHealth, int Theirs, float TheirsHealth, bool Awake, int Soldiers, int Engineers, int Labourers, int LabourersIdle, int Bugs, int SquadsLeft, float Link,
    float GuessX = 0, float GuessZ = 0, float GuessR = 0, bool HiveFound = false, int AideMode = 0, int AideState = 0, string AideWhy = "", int Heard = 0, // v0.1.1: Heard: red dots the Listening Posts hear now (CopyHeard)
    int Population = 0, int PopulationCap = 0, int Carrying = 0); // v0.1.2 (C0): economy W1

/// <summary>v0.1.1 (A6.5, opening W1): one red dot on the small map that a standing Listening Post of ours hears: bugs (Kind 0, one per group) or a colony (Kind 1, larger). Nothing without a post.
/// v0.1.2 (C0; bugs W1): Kind 2, a running Psybug messenger.</summary>
public readonly record struct HeardDot(float X, float Z, byte Kind);

/// <summary>Build 5 (C0; commander W4): what a line of the commander's defence in depth is for.</summary>
public enum AideLinePart : byte { Main, Screen, Reserve, Support, Communication }

/// <summary>A line the AI commander holds or makes for, from A to B. State: what it is doing there. Part (Build 5): what the line is for in its defence (Main until the commander track says).</summary>
public readonly record struct AideLineNow(int Number, float AX, float AZ, float BX, float BZ, byte State, AideLinePart Part = AideLinePart.Main);

// ---- Build 4 views. Each is answered by the track that owns it; until then the Copy calls return nothing. (v0.1.2, C0: yards, belts, power and the fence are gone.)

/// <summary>Where the ground trembles over a tunnel the bugs dig, as far as our side can feel it. Strength 0..1.</summary>
public readonly record struct TremorView(float X, float Z, float Radius, float Strength);

// ---- Build 5 views (C0). Each is answered by the track that owns it; until then the Copy calls return nothing.

/// <summary>Item 36 (fog W2): the ground heaving over a big tunnel, or over bugs moving beneath it, as far as our side sees it: where, how big (m), which way it travels (radians, as
/// <see cref="BodyView.Yaw"/>) and how hard, 0..1. Look only: it never changes the ground or the liquid.</summary>
public readonly record struct HeaveView(float X, float Z, float Size, float Direction, float Strength = 1);

/// <summary>What a wreck was (C11).</summary>
public enum WreckKind : byte { Truck, Sower, Plough, Ox, HowitzerTank, /* v0.3.4 (contract): v034-thatch's Thatch; v034-hive's Ruin, the shadow of one of our fallen buildings (never drawn as a wreck) */ Thatch, Ruin, /* v0.3.5 (contract; v035-bugs, C15): the shadow of a big dead bug lying as cover (never drawn as a wreck: the body is) */ Carcass, /* v0.3.10 (contract; v0310-down): our aircraft, in the order of CraftKind */ Sparrow, Billygoat, LifterMach1 } // v0.1.2 (C0): Belt and Inserter went with the belts; armour W4: the Ox and the howitzer tank leave wrecks

/// <summary>A wreck that stays until it is cleared (Deconstruct or workers): where, its facing, what it was, and the iron clearing it gives back. Not cover; it blocks nobody; never mended.
/// v0.3.1 (contract; v031-melee, plan 07 A.8): Lies: how the vehicle lay when it was wrecked (0 on its wheels, 1 on its side, 2 on its roof), so the wreck is drawn lying so.</summary>
/// <remarks>v0.3.5 (v035-bugs review): Half, a carcass's block half size (m; 0 for every other wreck), so a click anywhere on it finds it. v0.3.10: Fell, the tick it was made (0 not known: long ago): the bug player may first see a wreck long after that, and it must not throw its pieces or smoke as a new one then.</remarks>
public readonly record struct WreckView(int Number, float X, float Z, float Yaw, WreckKind Kind, int IronBack, byte Lies = 0, float Half = 0, long Fell = 0)
{
    /// <summary>Seconds since it fell. Under a second counts as now: the lists come a few times a second.</summary>
    public double Age(long tick) { if (Fell <= 0) return double.PositiveInfinity; var s = (tick - Fell) / (double)ISimView.TicksPerSecond; return s < 1 ? 0 : s; }
}

/// <summary>One kind of squad kit, made at a fitting hall. Number: what <see cref="OrderKind.Make"/> calls it there, and its bit in <see cref="GroupInfo.Kits"/>. Locked: "" or what must be researched first.</summary>
public readonly record struct KitInfo(int Number, string Name, string Shown, string Means, Cost Cost, float Seconds, string Locked);

/// <summary>A battle that is part of a war: headquarters, digging, making, carrying, building. Called between steps, from one thread. All Copy calls fill what fits and return how many.</summary>
public interface IWar : ICommanded
{
    /// <summary>v0.1.2 (C0; B9 critic): the most buildings a war holds, both sides, ruins included: 1200 + 4 x hive.json colonies.most (100) + stacks.json most (768). Every array of
    /// buildings, in the rules and the picture, is sized from it (with a little room over). A data file asking for more colonies or stacks than this allows is clamped by its track.</summary>
    const int MostBuildings = 1200 + 4 * 100 + 768;

    /// <summary>False: a plain battle. Then everything here is empty.</summary>
    bool AtWar { get; }
    WarNow War { get; }
    /// <summary>Build 4 (workers-dig): the group a Build order of a bank or trench line goes to so free workers dig it (the build bar's "Dug by: workers"); -1: none.</summary>
    int WorkersGroup => -1;

    // What there is in this game. Changes only when something is researched or a number is changed: ask now and then, not each frame.
    IReadOnlyList<BuildingInfo> BuildingKinds { get; }
    IReadOnlyList<RecipeInfo> Recipes { get; }
    IReadOnlyList<MakeInfo> Makes { get; }
    string NameOf(Good good);

    int CopyBuildings(Span<BuildingNow> into);
    bool Building(int number, out BuildingNow now);
    int CopyStore(int building, Span<StoreNow> into);
    int CopyQueue(int building, Span<QueueNow> into);
    /// <summary>Everything a side has in finished stores.</summary>
    int CopyStocks(Side side, Span<StockNow> into);
    int CopyLines(Span<LineNow> into);
    /// <summary>The way of a line, as the trucks drive it.</summary>
    int CopyLineWay(in LineNow line, Span<Vector2> into);
    /// <summary>The roads wheels have worn: the middle of every 64 m square through which one runs.</summary>
    int CopyRoads(Span<Vector2> into);
    int CopyLinks(Span<LinkNow> into);
    /// <summary>For the developer panel only: what the Hive is about, in plain words with places, newest first. It tells what our side can't know.</summary>
    int CopyThoughts(Span<Thought> into);
    int CopyPatches(Span<PatchNow> into);
    /// <summary>The planet as it was made: headquarters, every field (the hidden ones too), the ground and its coarse overview. Null: the war is on a small proving ground.</summary>
    PlanetMap? Map => null;
    // What our side knows of the planet. The rules keep it, so it is saved with the war. v0.2.1: "our side" is the viewer's (ISideWar.Viewer), the bugs' in a war played as the bugs.
    const int SeenSide = 256;
    /// <summary>The whole map in <see cref="SeenSide"/> squared squares, rows from the lowest z: 0 nobody has been near .. 255 seen. Version: grows when it changed.</summary>
    ReadOnlySpan<byte> Seen { get; } int SeenVersion { get; }
    /// <summary>Somebody has been near once; somebody of ours watches the place now. Bugs where nobody watches aren't in <see cref="ISimView.Bodies"/>.
    /// v0.2.1: "ours" is the viewer's side (ISideWar.Viewer): in a war played as the bugs, the bugs' own eyes, and the men they don't watch are hidden.</summary>
    bool SeenAt(float x, float z); bool WatchedAt(float x, float z);
    int CopyKnownBugs(Span<KnownBugs> into);

    BuildGuess CanBuild(in Order build);
    /// <summary>Why a group is short of ammunition, in one sentence. "": it isn't. Cut: nothing can come.</summary>
    string WhyShort(int group, out bool cut);
    /// <summary>The building whose store serves this place, or -1.</summary>
    int DepotFor(float x, float z);
    /// <summary>v0.1.1 (A2): boxes of rounds in our standing stores (the ship, supply depots, ammo crates) within reach of X, Z. It replaced FightLeft (the AI commander waits on it).</summary>
    int RoundsNear(float x, float z, float reach) => 0;

    /// <summary>Whether time may run fast now: nothing fights, no awake bugs near our people or buildings, nothing was lost in the last tick. Why: what forbids it, in plain words.</summary>
    bool Quiet(out string why);
    /// <summary>Steps up to this many ticks at once, as long as it is <see cref="Quiet"/>; at least one, and always one when it isn't. Returns how many. Stops by itself in the very tick in which a fight
    /// begins or something of ours is lost or attacked, and says why. The same war as with as many single steps. <see cref="ISimView.Happenings"/> then holds those of all these ticks.</summary>
    int Run(int ticks, out string why);
    /// <summary>The lines the AI commander holds now.</summary>
    int CopyAideLines(Span<AideLineNow> into) => 0;
    /// <summary>The kinds of squad kit.</summary>
    int CopyKits(Span<KitInfo> into) => 0;

    // ---- Build 4 (answered by the tunnels track)
    int CopyTremors(Span<TremorView> into) => 0;
    /// <summary>The research queue: make numbers (<see cref="MakeInfo.Number"/>) in order, the first being researched.</summary>
    int CopyResearch(Span<int> into) => 0;
    /// <summary>What knowing this research (a make number) opens, in words ("": nothing named). For the research tree's card; asked by the panel, not each tick.</summary>
    string Unlocks(int make) => "";

    // ---- Build 5 (C0). Defaults change nothing; the tracks named answer them.
    /// <summary>Item 36 (fog W2): the heaves our side sees now.</summary>
    int CopyHeaves(Span<HeaveView> into) => 0;
    /// <summary>Item 14 (fog W2): true when our side may not see or hear this happening: made by or to a bug, at a place nobody of ours watches. Effects, gore, sounds and fight signs skip it.</summary>
    bool Hides(in Happening h) => false;
    /// <summary>Item 14 (fog W2; liquid-look W3 reads it): the squares of <see cref="WatchedSquare"/> metres watched now (1) or not (0), <see cref="WatchedSide"/> to a row, rows from the lowest z.
    /// Live liquid flow shows only where watched; stains and pools only where <see cref="Seen"/>. Version: grows each time it is worked out again (twice a second).</summary>
    ReadOnlySpan<byte> Watched => default; int WatchedSide => 0; float WatchedSquare => 64; int WatchedVersion => 0;
    /// <summary>C11: the wrecks of vehicles that wait to be cleared (War/BattleSim.War.Wrecks.cs).</summary>
    int CopyWrecks(Span<WreckView> into) => 0;
    /// <summary>Item 19 (place-rules W3): whether a building of ours may stand at x, z by our influence. Until then: everywhere.</summary>
    bool InInfluence(float x, float z) => true;
    /// <summary>Item 19: metres from x, z to the influence edge (above 0 inside, below 0 outside). Until then: very far inside.</summary>
    float EdgeDepth(float x, float z) => 1e6f;
    /// <summary>Item 19: metres from the ship to the influence edge along a bearing (radians, as <see cref="BodyView.Yaw"/>): the commander's base line follows it. Until then: far.</summary>
    float InfluenceEdge(float bearing) => 1e5f;
    /// <summary>Item 19: grows whenever the influence changes, so the picture and the commander look again.</summary>
    int InfluenceVersion => 0;
    // ---- Build 5 (place-rules W3; report lines). Defaults change nothing.
    /// <summary>Item 19: the influence circles (middle, radius) for the influence line (ghosts W3). How many were written.</summary>
    int CopyInfluence(Span<(float X, float Z, float R)> into) => 0;
    /// <summary>Item 11: what a Deconstruct drag from x, z to toX, toZ would do now (where it starts decides), and where each thing it marks stands (as many as fit).</summary>
    DeconstructGuess GuessDeconstruct(float x, float z, float toX, float toZ, Span<Vector2> at) => default;
    /// <summary>Item 11: everything of ours marked for Deconstruct (buildings, bug holes, wrecks): X, Z and a size in metres, for the red marks.</summary>
    int CopyDoomed(Span<Vector3> into) => 0;

    // ---- v0.1.2 (C0). Defaults change nothing; the track named answers each (report lines in docs/reports/v012-contracts.md).
    /// <summary>night W1: how dark it is this tick, 0 day .. 1 full night (<see cref="Battle.DayTime"/>). 0 outside a war or with no night.</summary>
    float Night => 0;
    /// <summary>night W1: the hour (0..24) and the sun's height (degrees, below 0 under the horizon) at a tick, for the dial on the top bar.</summary>
    (float Hour, float SunHeight) DayAt(double tick) => (12, 90);
    /// <summary>entrench W2: whether the group of an Entrench order could dig in where it stands now, and why not (the same kind of question as <see cref="CanBuild"/>).</summary>
    (bool Can, string Why) CanEntrench(in Order entrench) => (false, "");
    /// <summary>crates W2: crates being carried now (to draw them in the men's hands).</summary>
    int CopyLifts(Span<LiftNow> into) => 0;
    /// <summary>v0.3.9 (contract two; v039-medics): the stretchers out now, to draw them between their bearers.</summary>
    int CopyStretchers(Span<StretcherView> into) => 0;
    // ---- v0.3.10 (contract), each filled by the track named; nothing until then.
    /// <summary>v0310-craft: our aircraft (the bugs' eyes: only those they see).</summary>
    int CopyCraft(Span<CraftView> into) => 0;
    /// <summary>v0310-strip: the airstrips (the bugs' eyes: only those they know).</summary>
    int CopyStrips(Span<StripNow> into) => 0;
    /// <summary>v0310-strip: what a StripDraw order would do if given now: the strip as it would lie, which pieces, hangar places and ends are good, and why not. Asking changes nothing. It looks
    /// at much ground: ask when the line has moved by a piece, not each frame.</summary>
    StripGuess GuessStrip(in Order draw) => default;
    /// <summary>v0310-hangar: the hangars' bays (our own eyes only).</summary>
    int CopyHangars(Span<HangarNow> into) => 0;
    /// <summary>v0310-asks: the request there is, or none (our own eyes only).</summary>
    int CopyAsks(Span<AskNow> into) => 0;
    /// <summary>v0310-bugs: the squares of wood that burned down (both sides see it: no fog).</summary>
    int CopyBurntWoods(Span<BurntWood> into) => 0;
    /// <summary>v0310-rocket-bug: the Rocket bugs our side knows of, for the maps' marks and rings (our own eyes only).</summary>
    int CopyRocketMarks(Span<RocketMarkNow> into) => 0;
    /// <summary>crates W2: the crate a squad (or band) carries could be set down at x, z (Unload's aim is red where not). True when it carries none.</summary>
    bool CrateStands(int squad, float x, float z) => true;
    /// <summary>v0.1.3 (orders, playtest #15): why the last Get crate (OrderKind.Fetch) was refused ("Depot empty"), or "" when a team went for it.</summary>
    string FetchWhy => "";
    /// <summary>defences W3: our spotlights and their pools of light.</summary>
    int CopyLights(Span<LightView> into) => 0;
    /// <summary>v0.3.4 (contract): the turning gun mounts of ours standing now (v034-sky: Sky guns and Gun nests; v034-garrison: the gun tower's ring). Default: none.</summary>
    int CopyMounts(Span<MountView> into) => 0;
    /// <summary>defences, rooms: pieces that belong to a building (wire, traps, a Warren's floors and doors) with their own state.</summary>
    int CopyPieces(Span<PieceView> into) => 0;
    /// <summary>sergeant W5: things lying on the ground that men can pick up.</summary>
    int CopyGround(Span<GroundView> into) => 0;
    /// <summary>sergeant W5: one man's kit (body Id); and what a container holds (a crate, a depot, a dead man: its Number or body Id).</summary>
    int CopyKit(int body, Span<KitSlot> into) => 0;
    int CopyKitOf(int container, Span<KitSlot> into) => 0;
    /// <summary>armour W4, drive W3: our vehicles' parts and crews.</summary>
    int CopyVehicles(Span<VehicleNow> into) => 0;
    /// <summary>armour W4: the parts of a vehicle layout (<see cref="VehicleNow.Layout"/>), in the order of VehicleNow's bits: each part's name and what it is (an icon module.&lt;Does&gt;).</summary>
    int CopyModules(int layout, Span<ModuleInfo> into) => 0;
    /// <summary>bugs W1 (rts-ui draws it): a bug under the mouse, as far as our side may know it.</summary>
    BugInfo InspectBug(int body) => default;
    /// <summary>bugs W1: how far each of our finished Listening Posts hears now (m; listen.hear times the number of finished posts; 0 with none), for the post's label.</summary>
    float PostHears => 0;

    // ---- v0.3.2 (contract, E:/Dirtside-data/v032-prep/contract.md). Defaults change nothing; the track named answers each (report lines in docs/reports/v032-contract.md).
    /// <summary>v032-orbit (G01): the calls from orbit (war.json "calls"), each with its price, cooldown and why it can't be called now. Empty through the bugs' eyes.</summary>
    int CopyCallInfos(Span<CallInfo> into) => 0;
    /// <summary>v032-orbit: the calls on their way. Through the bugs' eyes only those whose smoke stands (Coming or later), Marker -1.</summary>
    int CopyCalls(Span<CallNow> into) => 0;
    /// <summary>v032-orbit: what a Call order would do if given now (the aim's guess). Asking changes nothing.</summary>
    CallGuess GuessCall(in Order call) => default;
    /// <summary>v032-orbit: why the last Call was refused, in a few words ("": it wasn't).</summary>
    string CallWhy => "";
    /// <summary>v032-orbit: the kits left in a weapon drop of ours (its Number), for its panel.</summary>
    int CopyCrateKits(int building, Span<KitLeftNow> into) => 0;
    /// <summary>v032-field (G16): the flares in the sky now (everyone sees a flare: no fog).</summary>
    int CopyFlares(Span<FlareView> into) => 0;

    // ---- v0.3.3 (contract, E:/Dirtside-data/v033-prep/contract.md). Each answered by the track named, as a public member on BattleSim; until then the default.
    /// <summary>v033-pit (H06): the cracked rings over settled Lychs that the viewer's eyes see now (in the world only, never on the map): X, Z, Radius = lych.crack, Strength = lych.crackFaint.
    /// Its own side's (the bugs' eyes, "show all") always.</summary>
    int CopyCracks(Span<TremorView> into) => 0;
    /// <summary>v033-ages (H02): the colony's age and the section coming down (<see cref="AgeNow"/>). Through the bugs' eyes: Age 0, Next -1, and only a section already falling.</summary>
    AgeNow Ages => default;
    /// <summary>v033-perf (H04, 4a): steps this many ticks; every happening of them stays in the list for the picture (as <see cref="Run"/> keeps them), and it never stops early.
    /// Returns how many. Same war as single steps.</summary>
    int Batch(int ticks) => Run(1, out _);
}

// ---- v0.3.3 views (contract). Each is answered by the track named.

/// <summary>v033-ages (H02): the colony's age now (1..4; 0 through the bugs' eyes) and the next step's make number (-1: none left, or the bugs' eyes). Stage: 0 nothing coming, 1 a step is being
/// researched and its landing spot is kept (an amber ghost; nothing may be built there), 2 its section falls. Kind: the section's building kind (-1 none); X, Z, Yaw: where it stands;
/// Lands: seconds until it touches down (stage 2); Fall, Height, Slant: war.json ages.fall, .height, .slant (the guest has no data), for drawing the fall.</summary>
public readonly record struct AgeNow(byte Age, int Next, byte Stage, int Kind, float X, float Z, float Yaw, float Lands, float Fall, float Height, float Slant);

// ---- v0.3.2 views (contract). Each is answered by the track named; until then the Copy calls return nothing.

/// <summary>v032-orbit (G01): what a call from orbit is: heavy shells on a circle, a bombing run along a line, an ammunition crate, a weapon drop.</summary>
public enum CallKind : byte { Shelling, Bombing, Supply, Weapons, /* v0.3.5 (contract; v035-orders, C12): a bore charge that shuts the bug holes and tunnels under its circle */ Plug, /* v0.3.10 (contract): our own aircraft: a Sparrow along a line (v0310-strike; the order's Dir: the load), a Billygoat over a place or the squad in Group (v0310-cover), a Lifter Mach 1 for the squad in Group (v0310-lift; Dir 0 land, 1 ropes) */ Strike, Cover, Lift }
/// <summary>v032-orbit: where a call is in its life: a man points it out (Marking), the marker canister falls (Falling), the smoke stands (Coming), it lands (Landing); Off: called off
/// (the man who pointed was lost and nobody else sees the spot), shown "Called off" a short while.</summary>
public enum CallStage : byte { Marking, Falling, Coming, Landing, Off }
/// <summary>v032-orbit: one call from orbit as the ship's player sees it: its number (OrderKind.Call's What), war.json name, the shown name and its words, kind, price, cooldown (s), seconds
/// until it is ready again (0: ready), why it can't be called now ("": it can), and the seconds of smoke before it lands.</summary>
public readonly record struct CallInfo(int Number, string Name, string Shown, string Means, CallKind Kind, Cost Cost, float Cooldown, float Left, string Why, float Delay,
    ulong Ready = 0, // v0.3.10 (contract; v0310-strike): how many Sparrows are ready with each load, a byte each
    ulong Hanging = 0) // v0.3.10 (v0310-hand, for v0310-strike to fill): seconds until a Sparrow has each load hung, a byte each: 0 not told, 255 none can
{
    /// <summary>v0.3.10: how many Sparrows hang this load and are ready (Crew: any load).</summary>
    public int ReadyWith(CraftLoad load) => load <= CraftLoad.BigBomb ? (int)(Ready >> (int)load * 8 & 255) : 0;
    /// <summary>v0.3.10: the seconds until the next Sparrow has this load hung: 0 not told, 255 none can have it (its research, no Sparrow at home, no goods).</summary>
    public int HangsIn(CraftLoad load) => load <= CraftLoad.BigBomb ? (int)(Hanging >> (int)load * 8 & 255) : 0;
}
/// <summary>v032-orbit: one call on its way. Serial: never reused in one war. X, Z to ToX, ToZ: its stroke. Lands: seconds to the first landing, out of Of (the smoke's delay); Until: seconds
/// to the last. Marker: the body Id of the man who points it out, or -1. Over: the battle second the lead craft is over the run's start (bombing); Speed: the craft's (m/s); Height: the one level on the map they all bomb from (m, as Ground), Fall: how
/// long their bombs fall (s; v0.3.10): both 0 until the smoke stands.
/// Mark: where it lands.</summary>
public readonly record struct CallNow(int Serial, int Number, CallKind Kind, CallStage Stage, float X, float Z, float ToX, float ToZ, float Lands, float Of, float Until, int Marker, double Over, float Speed, float Height, LandMark Mark,
    CraftLoad Load = CraftLoad.Crew, int Craft = -1, float Fall = 0); // v0.3.10 (contract): what it drops, and the Number of the aircraft that flies it (-1: the ship's own, or none yet)
/// <summary>v0.3.10 (v0310-art-ship): a bombing run of the ship's, what the rules (BattleSim.War.Overhead.cs RunLevel) and the picture (Flight/AirPart.Ship.cs) must hold alike.</summary>
public static class BombRun
{
    /// <summary>The craft are at their level this many metres before the first bomb can leave, and keep it as far past the line's end.</summary>
    public const float Ease = 40;
}
/// <summary>v032-orbit: what a Call would do if given now: whether it can, why not, the man who would point it out (body Id, -1 none), the seconds until it lands, bugs seen and ours inside,
/// where it lands and the danger reach round it (m). v0.3.10 (v0310-hand; strike and lift fill them): Load, what would be dropped (the crew's choice told); Sparrows, how many come; Trips, how often a Lifter Mach 1 flies (0 not told).</summary>
public readonly record struct CallGuess(bool Can, string Why, int Marker, float Seconds, int Enemies, int Ours, LandMark Mark = default, float Danger = 0, CraftLoad Load = CraftLoad.Crew, int Sparrows = 0, int Trips = 0);
/// <summary>v032-orbit: one kind of kit left in a weapon drop: the kit's number (<see cref="KitInfo.Number"/>) and how many sets.</summary>
public readonly record struct KitLeftNow(int Kit, int Left);
/// <summary>v032-field (G16): one flare in the sky: where (Y metres above the ground), the share of its burning left (1 new .. 0 out), and whether it is still rising.</summary>
public readonly record struct FlareView(float X, float Z, float Y, float Burn, bool Rising);

// ---- v0.1.2 views (C0). Each is answered by the track that owns it; until then the Copy calls return nothing.

/// <summary>crates W2: a crate carried by a team: where it is (X, Y up, Z), its facing, how far it is lifted (0 on the ground .. 1 carried), and the four men's body Ids (-1 none).
/// Crate: the crate's building Number; Cartridges, Shells, Rockets: how full each of its bays is, 0..1 of the most a crate holds of that kind.</summary>
public readonly record struct LiftNow(float X, float Y, float Z, float Yaw, float Up, int Man0 = -1, int Man1 = -1, int Man2 = -1, int Man3 = -1)
{
    public int Crate { get; init; } = -1; public float Cartridges { get; init; } public float Shells { get; init; } public float Rockets { get; init; }
}
/// <summary>v0.3.9 (contract two; v039-medics, G5): a stretcher: the middle of its bed (X, Y up, Z), its facing (the front bearer's way), how far it is lifted (0 on the ground .. 1 carried), and
/// the body Ids of the front and the back bearer and of the man on it (-1 none).</summary>
public readonly record struct StretcherView(float X, float Y, float Z, float Yaw, float Up, int Front = -1, int Back = -1, int Man = -1);
/// <summary>defences W3: a spotlight: its number, where it stands, how high its lamp is, the middle and radius of its pool on the ground, whether it shines, whether resin blinded it, and its shutters (0..1 shut).</summary>
public readonly record struct LightView(int Number, float X, float Z, float Height, float PoolX, float PoolZ, float Radius, bool On, bool Blinded, float Shutters);

/// <summary>v0.3.4 (contract): one turning gun mount on a building of ours. Building: its Number; Kind: 1 a Sky gun's hood and barrels (v034-sky), 2 a Gun nest's gun (v034-sky), 3 a gun tower's ring
/// (v034-garrison); Yaw: the mount's facing (radians, as PlaceView.Yaw, world); Pitch: the barrels' raise (radians, 0 level); Firing: it fires now. The picture draws "&lt;kind name&gt;_mount.place" turned by Yaw at
/// the place head's "mountAt", and "&lt;kind name&gt;_barrels.place" pitched at "barrelsAt" when that file exists (Places/MountDraw.cs, v034-sky).</summary>
public readonly record struct MountView(int Building, byte Kind, float Yaw, float Pitch, bool Firing);
/// <summary>defences W3, rooms W4: one piece of a building (a length of wire, a trap, a floor, a door): the building's Number, what kind of piece, where, its facing, and its state (0 whole .. 255 gone).</summary>
public readonly record struct PieceView(int Building, byte Kind, float X, float Z, float Yaw, byte State, /* v0.3.5 (contract; v035-siege, C14): a plated crib of a wall */ bool Plated = false);
/// <summary>sergeant W5: one slot of a kit: what item (data/battle/items.json, by number; 0 empty) and how many.</summary>
public readonly record struct KitSlot(ushort Item, ushort Count);
/// <summary>sergeant W5: things lying on the ground: where, what item, how many.</summary>
public readonly record struct GroundView(float X, float Z, ushort Item, ushort Count);
/// <summary>armour W4, drive W3: one vehicle of ours: its body Id, a bit for each module that works (data/battle/armour.json; a seat: someone sits in it), its crew able and full, and whether
/// it is backing up. armour W4 added: Damaged (a bit for each part damaged but working; a seat: its man hurt), Burning (the part on fire), Layout (for <see cref="IWar.CopyModules"/>),
/// its health and full health, Shells aboard and the most (rockets for the Sower; -1: it carries none), Smoke uses left and a load's, and Word: what holds it back ("Tracks broken",
/// "On fire", "No driver"...; "" nothing). v0.3.2 (contract; v032-guns, G21): the Ox's shell kind wanted (0 the crew's choice, 1 piercing, 2 blast, 3 smoke) and the kind in its breech (1 to 3; 0 while the round in it is being changed, or not an Ox).</summary>
public readonly record struct VehicleNow(int Body, uint Modules, int CrewAble, int CrewFull, bool Reversing, uint Damaged = 0, uint Burning = 0, int Layout = -1, float Health = 0, float Full = 0,
    int Shells = -1, int ShellsMost = 0, int Smoke = 0, int SmokeMost = 0, string Word = "", byte ShellWant = 0, byte Loaded = 0);
/// <summary>armour W4: one part of a vehicle layout: its name ("left track") and what it is (engine, transmission, tracks, wheels, turret, breech, barrel, optics, rack, arm, driver, gunner,
/// loader, commander).</summary>
public readonly record struct ModuleInfo(string Name, string Does);
/// <summary>bugs W1: what our side may know of one bug: its body kind, its health share (0..1), and what it is doing (a code the hover turns into words).
/// v0.3.2 (contract): Doing 11 summoning, 12 patrolling (v032-bugs); a Biter taking a mine reads 8 at work, then 3 carrying (v032-field).</summary>
public readonly record struct BugInfo(int Kind, float Health, byte Doing);

/// <summary>Build 5 (item 11): what a Deconstruct drag would do. Count: how many things; What: what they are, as a player reads it ("belts", "things", a building's name);
/// Unmark: the drag started on something already marked, so it takes the marks off instead.</summary>
public readonly record struct DeconstructGuess(int Count, string What, bool Unmark);

/// <summary>How a war begins. Everything else is in data/battle/war.json, hive.json and planet.json and on the F1 panel.</summary>
/// <param name="Half">Half the width of the map. 8000, 16000, 24000: a small, standard or vast planet (<see cref="PlanetMap"/>). Below <see cref="PlanetMap.Least"/>: a proving ground for tests.</param>
/// <param name="Apart">Metres between the two headquarters. On a planet 0 = as the planet's size has it.</param>
/// <param name="Squads">Rifle squads that land with the ship.</param>
/// <param name="Bugs">Bugs of the Hive's fighting nests at the start.</param>
/// <param name="Stock">Times the ordinary starting stock.</param>
/// <param name="Works">v0.1.1 (item 14): the starter kit (war.json starterKit) stands finished beside the ship, as in every war a player begins. False (tests only): only the ship and its crates.</param>
public sealed record WarSetup(float Half = 1200, float Apart = 1600, int Squads = 10, int Bugs = 4000, float Stock = 1, bool Works = true)
{
    /// <summary>Times the ordinary number of wild fields; times what is in each; times what lies beside each headquarters at the start.</summary>
    public float Common { get; init; } = 1; public float Rich { get; init; } = 1; public float Pool { get; init; } = 1;
    /// <summary>v0.1.1 (A6.2, opening W1; tests only): bug colonies at the landing. -1: as the map's rules give them; 0: none; more: at most that many (on the small proving ground: on its far fields).</summary>
    public int Colonies { get; init; } = -1;
    /// <summary>v0.2.1: the side the person plays; the other side is played by the computer. Saved with the war; never part of the planet (the seed only makes the map).</summary>
    public Side Player { get; init; } = Side.Humans;
    /// <summary>v0.3 (online): the side a person on another PC plays; Side.Nobody (every war but an online one): the side that isn't <see cref="Player"/>'s is the computer's.
    /// On the host Player is the host's own side and Far the guest's. Saved with the war.</summary>
    public Side Far { get; init; } = Side.Nobody;
    /// <summary>v0.3: who plays a side by this setup (a person who left an online war is still Far here; the rules know they left).</summary>
    public PlayedBy Seat(Side side) => side == Player ? PlayedBy.Here : side != Side.Nobody && side == Far ? PlayedBy.Far : PlayedBy.Computer;
    /// <summary>The ordinary war: a planet of 32 km, the headquarters 15 to 22 km apart, the ship with its people, its crates and the starter kit (v0.1.1, item 14).</summary>
    public static WarSetup Standard => new(16000, 0);
}

// ---- v0.3.10 views (contract). Append to these, never renumber: they travel online and stand in saves.

/// <summary>Our aircraft, in the order of craft.json aircraft.</summary>
public enum CraftKind : byte { Sparrow, Billygoat, LifterMach1 }
/// <summary>What a Sparrow hangs: 1 to 7 in the order of craft.json craftLoads. Crew: nothing fixed, the crew choose. Ship: no Sparrow, the ship's own Bombing run. An order carries it in Dir.</summary>
public enum CraftLoad : byte { Crew, Cannon, Bombs, SmallBombs, FireBombs, Smoke, Rockets, BigBomb, Ship }
/// <summary>What an aircraft does now. Ropes: it hangs over the spot with the ropes out. Falling: shot down and coming down; Burning: it lies and burns.</summary>
public enum CraftDoing : byte { Parked, Readying, Taxiing, Rolling, Climbing, Flying, Circling, Attacking, Hovering, Ropes, Landing, Landed, Falling, Burning }
/// <summary>v0.3.10 (issue 102): what an aircraft was told to do (None: nothing, or it is on its way home). CircleAt: over a place; CircleOver: over a squad (TaskGroup); Wounded: to fetch them;
/// KeptUp: a Sparrow that circles until it is called. Goes into saves and over the wire: append only.
/// Wounded (v0310-medics-lifter): TaskX, TaskZ where they lie; TaskToX, TaskToZ where it is going now, there or to the beds; TaskReach how many are still to be brought in, 0 once it has left; CraftView.Wounded how many are aboard.</summary>
public enum CraftTask : byte { None, Strike, CircleAt, CircleOver, Lift, Route, Wounded, KeptUp }
/// <summary>Why an aircraft goes home, or waits before it lands (BattleSim.CraftWord has the words). Goes into saves and over the wire: append only.</summary>
public enum CraftWhy : byte { None, Told, Spent, Hit, Unseen, BugsGone, OursThere, RocketBug, StripCut, StripBusy, NoStrip, NoWayIn, SetDown,
    StripShort, StripShut, StripBugs, StripTaken, NoHands, NoShells, NoCoal, NoRockets, NoIron, OnFire, NoLoad, NoLine /* v0310-strike */,
    /* v0310-cover: a Billygoat goes home to be filled, and comes back */ Reload, /* v0310-cover: nobody is left of the squad it covered */ SquadGone,
    /* v0310-lift */ BugsThere, NoRoom, NobodyCame, NoGoods, NoMedics,
    /* v0310-medics-lifter: why a medics' lifter leaves wounded men alone for now */ TooFar, BugsNearThem, RocketNearThem, OurFireThere,
    /* people of ours who don't leave an airstrip when its lamps are red */ StripPeople }
public enum StripState : byte { Levelling, Laying, Light, Full, Broken }
/// <summary>v0310-strip: what a strip last answered an aircraft. Fine: it may. NoStrip: there is none. Short: not enough of it is laid ("Strip too short"); Cut: holes or lost planks ("Strip cut"). Blocked:
/// something tall before both ends ("Block in the way"). Bugs, People: on the plate ("Bugs on the strip"). Taken: another aircraft has it. Wreck: one lies on the plate ("Wreck on the strip"); labourers clear it by themselves.</summary>
public enum StripSays : byte { Fine, NoStrip, Short, Cut, Blocked, Bugs, People, Taken, Wreck }
public enum BayState : byte { Empty, Building, Ready, Out, Loading, Mending, Waiting }
/// <summary>v0310-hangar: what is done to an aircraft in its bay: mended, coal tipped in, a box of clinker filled, the cannon's belts for one pass, one pass of its load hung, one taken off, a Billygoat's gun and pods filled.</summary>
public enum BayJob : byte { None, Mend, Coal, Box, Belts, Hang, TakeOff, Rounds }
public enum AskWhat : byte { Bombs, Smoke, Billygoat, Wounded, Rounds }
public enum AskState : byte { None, Asking, Sent, Answered, Over }

/// <summary>v0310-craft: one aircraft. X, Y, Z to ToX, ToY, ToZ: its middle at the start and the end of this tick, Y metres above sea level. Yaw: its facing (as PlaceView.Yaw); Nose: raised (radians);
/// Roll: to its right (radians); Speed m/s; Health 0..1; EnginesOut: a bit for each engine that is out; Wheels, Doors: 0 in or shut, 1 out or open; Boxes: boxes left. Medics: the Medic team
/// aboard (its group, -1 none); Wounded: how many lie or sit aboard. Task: what it was told to do, at TaskX, TaskZ (to TaskToX, TaskToZ: a line's or a route's other end), TaskReach m round it, over
/// TaskGroup (-1 none). Call: the Serial of the CallNow it flies (0 none): up to four Sparrows share one. Ropes: they hang out. GunYaw, GunPitch: where its gun points (radians, from its own nose).
/// Why: why it waits to land, else why it went home. Ropes: its men go down by rope; they hang out while Doing is Ropes. The bugs' side is shown none of Load, Boxes, Medics, Wounded, Task to Ropes, and Why.</summary>
public readonly record struct CraftView(int Number, CraftKind Kind, float X, float Y, float Z, float ToX, float ToY, float ToZ, float Speed, float Yaw, float Nose, float Roll, CraftDoing Doing, float Health,
    byte EnginesOut = 0, float Wheels = 1, float Doors = 0, bool Firing = false, CraftLoad Load = CraftLoad.Crew, int Boxes = 0, int Medics = -1, int Wounded = 0,
    CraftTask Task = CraftTask.None, float TaskX = 0, float TaskZ = 0, float TaskToX = 0, float TaskToZ = 0, float TaskReach = 0, int TaskGroup = -1, int Call = 0, bool Ropes = false, float GunYaw = 0, float GunPitch = 0,
    CraftWhy Why = CraftWhy.None, ushort Packed = 0, // v0310-picture: Packed: how full the crates aboard are, five bits each (0 to 31): cartridges, shells, rockets. Not for the bugs
    float DoorYaw = 0, float DoorPitch = 0, // v0310-cover: where a Billygoat's manned door gun points, as GunYaw and GunPitch: to the left the left one, to the right the right one, 0 neither. Not for the bugs
    byte Crates = 0, float Hook = 0, // v0310-lift: ammunition crates aboard a Lifter Mach 1; how far down its hook is (m), the next crate on it. Neither is shown to the bugs' side
    ushort Rounds = 0, byte Rockets = 0, byte Passes = 0, byte Belts = 0); // v0310-hand: what a Billygoat's gun and pods hold; for how many passes a Sparrow has its Load, and shells for its cannon. Not for the bugs' side

/// <summary>v0310-strip: one strip. Number: its building's. X, Z (the home end) to ToX, ToZ, facing Yaw; Height, ToHeight: the levelled ground at the two ends (metres above sea level). Laid, Broken: a
/// bit for each piece from the home end; Longest: its longest sound run (m). Rolls: the Number of the aircraft that has it now (-1 none); KeepUp: how many Sparrows are kept circling.
/// Levelled, Stoned: a bit for each piece whose ground is levelled, whose stone lies. PieceLong: one piece (m). Red: the crossing lamps are red. Work0 to Work3: how far each piece is, a byte
/// each (<see cref="Piece"/>). The trees on a levelled piece, and 12 m beside it, are gone. Right, Left: a bit for each piece with a lane beside it on that side (looking from the home end);
/// RightHoles, LeftHoles: with a hole in it. Says: why no aircraft can use it now (Fine: none asked, or it can). RedPieces: a bit for each piece whose
/// crossing lamp is red. Through the bugs' eyes X, Z to ToX, ToZ is only the part they have seen, its first piece bit 0, and nothing about state, work, lamps or who rolls.</summary>
public readonly record struct StripNow(int Number, float X, float Z, float ToX, float ToZ, float Yaw, float Height, float ToHeight, uint Laid, uint Broken, float Longest, StripState State, int Rolls = -1, byte KeepUp = 0,
    uint Levelled = 0, uint Stoned = 0, float PieceLong = 30, bool Red = false, ulong Work0 = 0, ulong Work1 = 0, ulong Work2 = 0, ulong Work3 = 0,
    uint Right = 0, uint Left = 0, uint RightHoles = 0, uint LeftHoles = 0, StripSays Says = StripSays.Fine, uint RedPieces = 0, /* v0310-hand: it can't be taken down now: a hangar stands beside it, or an aircraft stands at it or comes home to it */ bool Held = false)
{
    /// <summary>Piece k from the home end: the stage it is at (0 levelling, 1 stone, 2 planks, 3 laid) and how far that stage is (0..1). With its Broken bit set: stage 0, how far its mending is.</summary>
    public (int Stage, float Done) Piece(int k)
    {
        if ((uint)k >= 32) return (0, 0); var b = (int)((k >> 3) switch { 0 => Work0, 1 => Work1, 2 => Work2, _ => Work3 } >> (k & 7) * 8 & 255); return b == 255 ? (3, 1) : (b / 85, b % 85 / 84f);
    }
}

/// <summary>v0310-strip: what a StripDraw order would lay. Why: what is wrong with the first bad piece (or with the whole), "" when it Can. The strip as a whole, made longer or new: X, Z (the home
/// end) to ToX, ToZ, its plane's height at both (metres above sea level), Long metres in so many Pieces; a bit for each piece from the home end: New, what this order adds; Good, its ground
/// will do; Right, Left, a hangar will fit beside it on that side (looking from the home end). HomeOpen, FarOpen: the air before that end is clear; Blocker: the building in the way (-1 none).
/// Price and Seconds (of one team): the new pieces. Outside: refused because the home end is outside our influence: then nothing else was looked at (Good, the
/// sides and the ends stay empty). Right and Left are worked out only when it Can. Waiting (online): the host's answer to this very line is still on its way; what is here is the last one, or nothing. Ask again next frame.</summary>
public readonly record struct StripGuess(bool Can, string Why, int Pieces, uint New, uint Good, uint Right, uint Left, bool HomeOpen, bool FarOpen, float X, float Z, float ToX, float ToZ, float Height, float ToHeight, float Long,
    Cost Price, float Seconds, bool CanPay, int Blocker = -1, bool Outside = false, bool Waiting = false);

/// <summary>v0310-hangar: one bay: which kind lives in it and its Number (-1 none), its load, the seconds until it is ready, and why it waits ("": it doesn't).
/// Fixed: the load the player fixed for it (Crew: the crew choose). While one is built there Kind says which, and Craft is -1. Job: what is done to it now, and Part, how far that is (0..1).</summary>
public readonly record struct BayNow(BayState State, CraftKind Kind = CraftKind.Sparrow, int Craft = -1, CraftLoad Load = CraftLoad.Crew, float Seconds = 0, string Why = "",
    CraftLoad Fixed = CraftLoad.Crew, BayJob Job = BayJob.None, float Part = 0, /* v0310-hand: the load Hang hangs and TakeOff takes off (Crew: no such work) */ CraftLoad Hangs = CraftLoad.Crew);
/// <summary>v0310-hangar: a hangar (its building's Number), the strip it stands at (-1 none) and its two bays (Left: the one with one bar on its roof, at -X of its model).
/// Held (v0310-hand): it can't be taken down now: an aircraft is in it, on its way in or out, or being made there.</summary>
public readonly record struct HangarNow(int Number, int Strip, BayNow Left, BayNow Right, bool Held = false);

/// <summary>v0310-asks: what a sergeant asks for. Squad: his group (the first of those joined with it); Who: the sergeant's first number (BodyView.Born, or his Id when that is 0). X, Z to ToX, ToZ: the line as he would lay it;
/// both the same: a place (a Billygoat's circle, where the wounded lie, where he stands) or a click on a known Rocket bug. It moves with the bugs while he asks. Since, Until: battle seconds; Until is the end of the radio line,
/// the mark stands until Since + craft.asks.marked. What Send would do now, with its line, seconds and why not: GuessCall with an order of kind AskSend, Group: Number, the very order that sends it (Dir: another load, 0 his own). Goes over the wire: append only.</summary>
public readonly record struct AskNow(int Number, int Squad, int Who, AskWhat What, float X, float Z, float ToX, float ToZ, float Since, float Until, AskState State,
    /* v0310-asks: what he would have dropped there, the cannon with ours close (Crew: it is no Sparrow he asks for). It may change while he asks */ CraftLoad Load = CraftLoad.Crew);

/// <summary>v0310-bugs: one square of wood that burned down: its place in the grid of ILand.TreeCell (64 m): x / 64 and z / 64, rounded down.</summary>
public readonly record struct BurntWood(int CellX, int CellZ);

/// <summary>v0.3.10 (issue 80): a Rocket bug our side knows of. Ring: how far its missiles reach (m). Seen: the battle second it was last seen or heard there; Lasts: the mark is gone so many seconds later (the picture
/// dims it till then). Rough: only heard, so it stands somewhere near. Goes over the wire: append only.</summary>
public readonly record struct RocketMarkNow(float X, float Z, float Ring, float Seen, float Lasts, bool Rough = false);
