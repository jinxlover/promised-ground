using System.Numerics;

namespace Dirtside.Sim;

// What a war shows beyond a battle, and what the panels may ask. Like View.cs: read between steps, never written. Everything is changed through ICommanded.Give.
// Buildings are PlaceViews too (PlaceView.Id = BuildingNow.Number), so the picture draws them without reading this file.

/// <summary>What is dug, made, carried and used. The number is also the place in <see cref="ISimView.Items"/>, so it is what <see cref="Cargo.Item"/> means. Food: bread for us, sap for them.
/// IronOre (Build 4): dug iron that a furnace smelts into Iron; at the end, so the older numbers stay. Rockets (Build 5, item 20): the Sower's own good, made at the ammunition works after
/// Rocketry and carried like shells to supply depots and the repair depot; at the end too. Arrays with a place for each good are marked [Grows].
/// Steel (v0.1.1, A5): iron smelted again with a little coal at the advanced furnace; the Construction Vehicle and the tanks cost it. At the end.</summary>
public enum Good : byte { None, Rounds, Shells, Iron, Copper, Coal, Food, Howitzer, Mortar, IronOre, Rockets, Steel }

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

    // ---- Build 4 (the tracks that own each fill in what it does; until then it is a plain building)
    /// <summary>The sonic fence: thump posts along a drawn line, run on power; bugs can't tunnel under its band.</summary>
    Fence,
    /// <summary>A power pole (small, medium, big): placed one by one or dragged as a line. Poles live in the war's power net (<see cref="PowerView"/>), not as buildings.</summary>
    PowerPole,
    /// <summary>A pipe along a drawn line: water and steam between pump, boilers and engines.</summary>
    Pipe,
    /// <summary>The offshore pump: stands at water and gives water.</summary>
    Pump,
    /// <summary>Burns coal to turn water into steam.</summary>
    Boiler,
    /// <summary>Turns steam into power for the poles' grid.</summary>
    SteamEngine,
    /// <summary>A furnace workers feed by hand: iron ore and coal into iron.</summary>
    HandFurnace,
    /// <summary>A mine that digs by power, without workers.</summary>
    ElectricMine,
    /// <summary>A furnace that smelts by power.</summary>
    ElectricFurnace,
    /// <summary>The bugs' way up from a tunnel (bug name: [NAME SLOT]).</summary>
    BugHole,
    /// <summary>A belt (yards track): straight pieces of tiles on a yard's grid, built from X, Z to ToX, ToZ. Lives in the yard (<see cref="LaneStrip"/>), not as a building.</summary>
    Belt,
    /// <summary>An arm (inserter; yards track): one tile on a yard's grid, moving goods from the tile behind it to the tile ahead. Lives in the yard (<see cref="YardThing"/>), not as a building.</summary>
    Arm,

    // ---- Build 5
    /// <summary>The repair depot (C0; supply W2 and vehicles-wire W4 fill it): mends vehicles parked in its reach, two at once, for iron, no Engineers; stores rockets. Until then a plain building.</summary>
    RepairDepot,

    // ---- v0.1.1 (C0). Until the tracks named fill them in, each is a plain building.
    /// <summary>An ammo crate (supply W1): a small store near the front holding rounds, shells and rockets; a squad's runner refills it from a supply depot. May stand outside the border.</summary>
    Crate,
    /// <summary>The advanced furnace (steel W2): on power, smelts iron and a little coal into steel (works.json advancedFurnace).</summary>
    AdvancedFurnace,
}

/// <summary>What kinds of building are lines and which are dug, so tools and rules ask one place instead of naming Bank and Trench.</summary>
public static class Purposes
{
    /// <summary>Drawn along a line with the line tool: banks, trenches, the fence, pipes and pole lines.</summary>
    public static bool IsLine(this Purpose p) => p is Purpose.Bank or Purpose.Trench or Purpose.Fence or Purpose.Pipe or Purpose.PowerPole;
    /// <summary>Dug into the ground (cover, labour only): banks and trenches.</summary>
    public static bool IsDug(this Purpose p) => p is Purpose.Bank or Purpose.Trench;
}

/// <summary>What something costs. Only what is above 0 counts.</summary>
public readonly record struct Cost(int Iron, int Copper, int Coal, int Food, int Howitzer = 0, int Mortar = 0, int IronOre = 0, int Rockets = 0, int Steel = 0)
{
    public int this[Good g] => g switch { Good.Iron => Iron, Good.Copper => Copper, Good.Coal => Coal, Good.Food => Food, Good.Howitzer => Howitzer, Good.Mortar => Mortar, Good.IronOre => IronOre, Good.Rockets => Rockets, Good.Steel => Steel, _ => 0 };
}

/// <summary>One kind of building, for the build bar. Number: what an order calls it. Locked: "" or what must be researched first. The size is in <see cref="KindInfo"/>. Room: men it takes inside (bunkers, hospitals), 0 none.</summary>
public readonly record struct BuildingInfo(int Number, string Name, string Shown, string Means, Side Side, Purpose Does, Cost Cost, float Seconds, int Crew, float Reach, float HalfWide, float HalfDeep, float Height, bool CanBuild, string Locked, int Room = 0, string[]? BuiltBy = null)
{
    /// <summary>Build 5 (item 4, select W1): who may build it: "engineers", "plough", "workers", "squad" (a rifle squad's own engineer). war.json "builtBy"; none given: Engineers only.
    /// v0.1.1 (A5): the Construction Vehicle ("plough") builds everything Engineers may build, as well as the lines it already digs.</summary>
    public bool By(string builder) => builder == "plough" ? Listed("engineers") || Listed("plough") : Listed(builder);
    private bool Listed(string builder) => BuiltBy is null ? builder == "engineers" : Array.IndexOf(BuiltBy, builder) >= 0;
}

/// <summary>One thing a works can make. Number: what <see cref="OrderKind.Switch"/> calls it.</summary>
public readonly record struct RecipeInfo(int Number, string Shown, string Building, Good Makes, int Many, float Seconds, Cost From, string Locked)
{
    /// <summary>v0.1.1 (cards): its war.json name (the card picture "card.recipe.ox"), and the idle workers it takes as a crew when made (0: none).</summary>
    public string Name { get; init; } = ""; public int Crew { get; init; }
}

public enum Made : byte { Squad, Engineers, Worker, Truck, Research, Nest, Officer,
    /// <summary>A Plough, the Engineers' digging machine.</summary>
    Plough,
    /// <summary>Kit for one squad, made at a fitting hall (<see cref="KitInfo"/>).</summary>
    Kit,
    /// <summary>Build 4: mobile artillery, a howitzer on tracks, made at the gun works.</summary>
    HowitzerTank,
    /// <summary>Build 4: the battle tank (the Ox), made at the gun works.</summary>
    BattleTank,
    /// <summary>Build 5 (item 20): the Sower, the unguided rocket truck that replaces the gun truck (shown "Sower"; the sower track). It is made at the gun works behind Rocketry; its crew of 3 comes from idle workers.</summary>
    Sower }

/// <summary>One thing a headquarters can make: people, trucks, research. Number: what <see cref="OrderKind.Make"/> calls it. Why: "" or why it can't be ordered now.
/// Needs (Build 4): the names of what must be researched first, all of them (empty: nothing). Icon: the picture's name for the research tree's card ("" none yet).</summary>
public readonly record struct MakeInfo(int Number, string Name, string Shown, string Means, Side Side, Made Made, Cost Cost, float Seconds, bool Done, string Why)
{
    public IReadOnlyList<string> Needs { get; init; } = [];
    public string Icon { get; init; } = "";
    /// <summary>v0.1.1 (cards): the idle workers it takes as a crew (0: none), for its cost card.</summary>
    public int Crew { get; init; }
}

/// <summary>A building as it stands. Number: what orders call it, never used again in one war. Why: why it doesn't work, "" when it does. Crew: who is there, of how many. Known: our side has seen it; what isn't known is not to be shown or named.
/// Long: a bank or trench line, so many metres long; X, Z is its middle and Yaw its way. Built: the share of it dug from its start.
/// RallyOn: the building (Number) those made here go to, or -1: the ground at RallyX, RallyZ. Teams: Engineer teams working on it. Gain: how fast it grows now, of its whole a second. Inside: men in it, of Room.
/// Build 5 (C0): Flooded: a dug work whose floor is under war.json liquid.flooded of blood or juice (liquid-sim W2). LastSeen: a bug building as our side last saw it, not as it stands (fog W2).
/// Dug: a bit for each piece of a line (builders.lineStep metres; foxholes one piece each), set when that piece is dug, in any order (builders W2; 0: read Built as before). Waiting: an ordered
/// ghost not yet paid, waiting for goods (ghosts W3). Doomed: marked for Deconstruct, workers will take it down (place-rules W3).</summary>
public readonly record struct BuildingNow(int Number, int Kind, Side Side, float X, float Z, float Yaw, float Built, float Health, float HealthFull, float Busy, int Crew, int CrewFull, int Recipe, bool First, bool Ruin, float RallyX, float RallyZ, string Why, bool Known = true, float Long = 0,
    int RallyOn = -1, int Teams = 0, float Gain = 0, int Inside = 0, int Room = 0, bool Flooded = false, bool LastSeen = false, ulong Dug = 0, bool Waiting = false, bool Doomed = false, Good Short = Good.None, HoleClosed Closed = HoleClosed.Open); // Build 5 (gaps): Short: what a Waiting ghost is short of now (None: the goods are there; it waits for builders). Closed (owed-rules review): how a bug hole closed, as PlaceView.Closed

/// <summary>One kind of goods in one store. Coming: on its way there. Want: what the carriers try to keep there.</summary>
public readonly record struct StoreNow(Good Good, int Has, int Coming, int Most);

/// <summary>One kind of goods over a whole side. In, Out: each minute, over the last two. Ready: what can be used now; Most: room for it in all stores (0: not counted).</summary>
public readonly record struct StockNow(Good Good, int Has, float In, float Out, int Ready = 0, int Most = 0);

/// <summary>Something waiting to be made. Part: 0..1 done (only the first goes on). Paid: the price has been taken.</summary>
public readonly record struct QueueNow(int Make, float Part, bool Paid, string Why);

/// <summary>A circle in which the Hive's link reaches every bug: its own, a psy tower's. Only those our side knows of.</summary>
public readonly record struct LinkNow(int Building, float X, float Z, float Reach);

public enum LineState : byte { Quiet, Moving, Waiting, Cut }

/// <summary>The line of supply to a depot or a works. X, Z: where it was cut. Men (v0.1.1, A2): men carry it on foot; Trucks then counts the men on it.</summary>
public readonly record struct LineNow(int From, int To, LineState State, int Trucks, float X, float Z, string Why, bool Men = false);

/// <summary>Ore in the ground. Found: the player may know of it.</summary>
public readonly record struct PatchNow(int Number, Good Good, float X, float Z, float Radius, int Left, int Full, bool Found);

/// <summary>A nest of bugs as our side knows it: where it was last seen, how many, when (tick), and whether somebody sees it now.</summary>
public readonly record struct KnownBugs(int Group, int Able, float X, float Z, int Tick, bool Now);

/// <summary>Whether a building may be put there. Why: what is wrong, or "" ; Patch: the ore it would dig, or -1. Seconds: building time for one team, the way there not counted.
/// Build 5 (C0): Blocker: the building (Number) in the way, or -1. Outside: refused only because the place is outside our influence (place-rules W3; the edge is drawn then).</summary>
public readonly record struct BuildGuess(bool Can, string Why, int Patch, float Seconds, bool CanPay, int Blocker = -1, bool Outside = false);

public enum NewsKind : byte { Told, Good, Bad, Alarm }

/// <summary>Something the player should hear of. Plain words, no names of soldiers, no jokes.</summary>
public readonly record struct News(int Tick, NewsKind Kind, string Words, float X, float Z);

/// <summary>The whole war at a glance. Ours, Theirs: numbers of the two headquarters. Awake: the Hive has turned to war (v0.1.1: it was "the bugs fight"; colonies may fight before it). Left: how many more squads fit into this war.
/// GuessX, GuessZ, GuessR: the circle in which orbit saw the Hive at the landing (R 0: none). HiveFound: one of ours has seen the Hive itself.
/// AideMode, AideState, AideWhy: the AI commander: what it was told (0 nothing), what it is doing, and why, in a few words.</summary>
public readonly record struct WarNow(int Ours, float OursHealth, int Theirs, float TheirsHealth, bool Awake, int Soldiers, int Engineers, int Workers, int WorkersFree, int Trucks, int TrucksIdle, int Bugs, int SquadsLeft, float Link,
    float GuessX = 0, float GuessZ = 0, float GuessR = 0, bool HiveFound = false, int AideMode = 0, int AideState = 0, string AideWhy = "", int Heard = 0); // v0.1.1: Heard: red dots the Listening Posts hear now (CopyHeard)

/// <summary>v0.1.1 (A6.5, opening W1): one red dot on the small map that a standing Listening Post of ours hears: bugs (Kind 0, one per group) or a colony (Kind 1, larger). Nothing without a post.</summary>
public readonly record struct HeardDot(float X, float Z, byte Kind);

/// <summary>Build 5 (C0; commander W4): what a line of the commander's defence in depth is for.</summary>
public enum AideLinePart : byte { Main, Screen, Reserve, Support, Communication }

/// <summary>A line the AI commander holds or makes for, from A to B. State: what it is doing there. Part (Build 5): what the line is for in its defence (Main until the commander track says).</summary>
public readonly record struct AideLineNow(int Number, float AX, float AZ, float BX, float BZ, byte State, AideLinePart Part = AideLinePart.Main);

// ---- Build 4 views. Each is answered by the track that owns it; until then the Copy calls return nothing.

/// <summary>A yard: a square of the ground where belts, arms, boxes and electric machines stand on a grid. Riders: items on its belts now. Lanes: strips of belt drawn.</summary>
public readonly record struct YardView(int Number, float X, float Z, float Half, int Things, int Riders, int Lanes);
/// <summary>One thing on a yard's grid. Kind: its building kind (<see cref="BuildingInfo.Number"/>). Dir 0..3 as <see cref="Order.Dir"/>. Busy 0..1. Power: the share of its need it gets, 0..1.
/// Built: 0..1 while Engineers build it (yards track: a ghost until 1). Cells are counted from the yard's north-west corner, 0..cells-1, x east and z south; X, Z: its middle in metres.</summary>
public readonly record struct YardThing(int Yard, int Kind, int CellX, int CellZ, byte Dir, float Busy, float Power, float Built = 1, float X = 0, float Z = 0, Good Short = Good.None); // Build 5 (gaps): Short: a ghost not yet paid whose goods are short, of what (None: not waiting for goods)
/// <summary>A strip of belt in a yard, for the painted, arrowed tiles: from cell to cell, which way it runs, how fast its surface moves (m/s), and the riders on it from First, Count of them.</summary>
public readonly record struct LaneStrip(int Yard, int FromX, int FromZ, int ToX, int ToZ, byte Dir, float Speed, int First, int Count);
/// <summary>One item riding a belt: where it is and what it is (<see cref="Good"/>).</summary>
public readonly record struct Rider(float X, float Z, Good Good);

/// <summary>A power pole (<see cref="Purpose.PowerPole"/>): where, size 0 small 1 medium 2 big, its grid, and how many wires leave it (<see cref="PowerLink"/>). Built: 0..1 while it rises (power track).</summary>
public readonly record struct PowerPoleView(int Number, float X, float Z, byte Size, int Grid, int Links, float Built = 1);
/// <summary>A wire between two poles.</summary>
public readonly record struct PowerLink(int A, int B);
/// <summary>A grid of linked poles: what its engines give and its machines ask for (kW), and the share everything on it runs at now (0..1).</summary>
public readonly record struct PowerView(int Grid, float SupplyKw, float DemandKw, float Share, int Poles);
/// <summary>A piece of the steam chain: pump, boiler, engine or pipe (building number), and how hard it works now (0..1).</summary>
public readonly record struct SteamPiece(int Building, Purpose Does, float Busy);

/// <summary>Where the ground trembles over a tunnel the bugs dig, as far as our side can feel it. Strength 0..1.</summary>
public readonly record struct TremorView(float X, float Z, float Radius, float Strength);

/// <summary>A post of the sonic fence: where, whether it thumps now (it has power), and the band it holds (FromX, FromZ to ToX, ToZ, BandHalf metres either side). Broken: by enemy blasts (fence track).</summary>
public readonly record struct FenceView(int Building, float X, float Z, bool Working, float FromX, float FromZ, float ToX, float ToZ, float BandHalf, bool Broken = false);

// ---- Build 5 views (C0). Each is answered by the track that owns it; until then the Copy calls return nothing.

/// <summary>Item 36 (fog W2): the ground heaving over a big tunnel, or over bugs moving beneath it, as far as our side sees it: where, how big (m), which way it travels (radians, as
/// <see cref="BodyView.Yaw"/>) and how hard, 0..1. Look only: it never changes the ground or the liquid.</summary>
public readonly record struct HeaveView(float X, float Z, float Size, float Direction, float Strength = 1);

/// <summary>What a wreck was (C11).</summary>
public enum WreckKind : byte { Truck, Sower, Plough, Belt, Inserter }

/// <summary>A wreck that stays until it is cleared (Deconstruct or workers): where, its facing, what it was, and the iron clearing it gives back. Not cover; it blocks nobody; never mended.</summary>
public readonly record struct WreckView(int Number, float X, float Z, float Yaw, WreckKind Kind, int IronBack);

/// <summary>One kind of squad kit, made at a fitting hall. Number: what <see cref="OrderKind.Make"/> calls it there, and its bit in <see cref="GroupInfo.Kits"/>. Locked: "" or what must be researched first.</summary>
public readonly record struct KitInfo(int Number, string Name, string Shown, string Means, Cost Cost, float Seconds, string Locked);

/// <summary>A battle that is part of a war: headquarters, digging, making, carrying, building. Called between steps, from one thread. All Copy calls fill what fits and return how many.</summary>
public interface IWar : ICommanded
{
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
    int CopyThoughts(Span<News> into);
    int CopyPatches(Span<PatchNow> into);
    /// <summary>The planet as it was made: headquarters, every field (the hidden ones too), the ground and its coarse overview. Null: the war is on a small proving ground.</summary>
    PlanetMap? Map => null;
    // What our side knows of the planet. The rules keep it, so it is saved with the war.
    const int SeenSide = 256;
    /// <summary>The whole map in <see cref="SeenSide"/> squared squares, rows from the lowest z: 0 nobody has been near .. 255 seen. Version: grows when it changed.</summary>
    ReadOnlySpan<byte> Seen { get; } int SeenVersion { get; }
    /// <summary>Somebody has been near once; somebody of ours watches the place now. Bugs where nobody watches aren't in <see cref="ISimView.Bodies"/>.</summary>
    bool SeenAt(float x, float z); bool WatchedAt(float x, float z);
    int CopyKnownBugs(Span<KnownBugs> into);
    /// <summary>The last things worth hearing, newest first.</summary>
    int CopyNews(Span<News> into);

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

    // ---- Build 4 (answered by the yards, power, tunnels and fence tracks; empty until then)
    int CopyYards(Span<YardView> into) => 0;
    int CopyYardThings(int yard, Span<YardThing> into) => 0;
    int CopyLanes(int yard, Span<LaneStrip> into) => 0;
    /// <summary>The riders of a yard, as <see cref="LaneStrip.First"/> and Count index them.</summary>
    int CopyRiders(int yard, Span<Rider> into) => 0;
    /// <summary>The riders of a yard's belts inside a square of the ground (metres), runs outside it skipped whole: for the picture near the camera (yards track). Not indexed by strips.</summary>
    int CopyRidersIn(int yard, float x0, float z0, float x1, float z1, Span<Rider> into) => 0;
    int CopyPoles(Span<PowerPoleView> into) => 0;
    int CopyPowerLinks(Span<PowerLink> into) => 0;
    int CopyGrids(Span<PowerView> into) => 0;
    int CopySteam(Span<SteamPiece> into) => 0;
    /// <summary>The power grid a building is on (<see cref="PowerView.Grid"/>): a steam engine the grid it feeds, a powered building the one it draws from; -1 none (power track).</summary>
    int GridOf(int building) => -1;
    int CopyTremors(Span<TremorView> into) => 0;
    int CopyFence(Span<FenceView> into) => 0;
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
    /// <summary>C11: the wrecks of vehicles (and later belts and inserters) that wait to be cleared (War/BattleSim.War.Wrecks.cs).</summary>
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
    /// <summary>Item 11: everything of ours marked for Deconstruct (buildings, belts, inserters, poles, wrecks): X, Z and a size in metres, for the red marks.</summary>
    int CopyDoomed(Span<Vector3> into) => 0;
    /// <summary>Item 34 (the hammer): a ghost of a belt or inserter waits at x, z (a broken one too): Engineers can build it there.</summary>
    bool GhostHere(float x, float z) => false;
}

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
    /// <summary>The ordinary war: a planet of 32 km, the headquarters 15 to 22 km apart, the ship with its people, its crates and the starter kit (v0.1.1, item 14).</summary>
    public static WarSetup Standard => new(16000, 0);
}
