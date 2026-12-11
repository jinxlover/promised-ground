namespace Dirtside.Sim.Battle;

/// <summary>v0.1.1's numbers (written once by the contracts step, C0). Every number has a line in data/battle/settings.json; each track changes only its own values, and a track that
/// needs a new key adds one line and names it in its report. First numbers from the plans A1-A6 and the owner's answers (EXEC011). Balance is the owner's.
/// Read in BattleData.Load (war.json starterKit) and as parts of hive.json "hive" (<see cref="HiveData"/>); the game's own when a folder lacks them.</summary>
public sealed partial class BattleData
{
    public required StarterKitData StarterKit;

    /// <summary>Item 14 (opening W1, tutorial W3): what every war starts with, already built near the ship, placed by the seed like the ship. Kinds: building names; a mine on an ore as
    /// "mine:coal". Within: metres from the ship. Workers (owed-rules): people who land with the kit to work it, beside start.workers groups, so those stay idle for the first crews.
    /// WorksIron, WorksCoal, FurnaceCoal (v0.1.1b, tutorial-run note 27): what the kit's works and hand furnace land with, so ammunition is made in the first minutes.</summary>
    public sealed record StarterKitData(string[]? Kinds = null, float Within = 220, int Workers = 20, int WorksIron = 40, int WorksCoal = 40, int FurnaceCoal = 10, int Room = 6, string More = "bunkhouse"); // v0.1.2 (economy W1): Room: population room the landing keeps under the cap; More: the home added until it does

    /// <summary>A6 (opening W1): how a war opens. HiveNear: our people this near the Hive wake it (m); Near: this near a colony wakes that colony only (m); WakeLocal: seconds in which every
    /// nest of a woken colony is up (those nearest the trouble at once); ColonyShare: the Hive turns to war when this share of its colonies is lost; Patience: minutes after the landing when it turns to war anyway (A6.1: 2 hours);
    /// Watchers: groups of about WatchSize bugs sent from the nearest colony to watch our base from WatchAt m, a new look every WatchEvery s (A6.6).</summary>
    public sealed record OpeningData(float HiveNear = 600, float Near = 250, int WakeLocal = 20, float ColonyShare = 0.5f, float Patience = 120, int Watchers = 3, int WatchSize = 12, float WatchAt = 320, float WatchEvery = 120,
        int Scouts = 2, int ScoutSize = 6, float ScoutOut = 3000, float ScoutEvery = 240); // v0.1.2 (C0; bugs W1): scouts the Hive sends out early: how many, how big, how far, how often

    /// <summary>A6.2 (opening W1): colonies grow on ore fields with at least FieldLeast ore; a colony's size follows its field (BugsPerOre bugs a piece of ore, NestsLeast to NestsMost nests);
    /// at least FromShip m from our ship, FromHive m from the Hive, Apart m from each other. No count: as many as the planet's fields allow.</summary>
    public sealed record ColoniesData(int FieldLeast = 180000, float BugsPerOre = 0.002f, int NestsLeast = 1, int NestsMost = 6, float FromShip = 3500, float FromHive = 3000, float Apart = 4000,
        int Most = 100, float ApartLeast = 2500, int FieldLeastFloor = 90000); // v0.1.2 (C0; maps W2): Most: colonies at most (counted in IWar.MostBuildings); extra colonies go on poorer fields down to FieldLeastFloor, at least ApartLeast apart

    /// <summary>A6.7 (opening W1): the Builder bug (Mason). PerNest: builders a nest brings; Build: growth one builder adds each second, as a share of the work's own pace; Most: builders
    /// counted at one work; Reach: metres from the work.</summary>
    public sealed record MasonsData(int PerNest = 2, float Build = 1, int Most = 6, float Reach = 8, /* v0.3.4 (contract; v034-hive, B14): health a second a Mason mends; sap for each 100 health; Masons at one hurt work; share of health under which it is hurt */ float Mend = 4, float MendSap = 0.5f, int MendMost = 3, float MendBelow = 0.98f,
        /* v0.3.5 (contract; v035-bugs, C16): the healing a Mason adds a second; Mason-seconds to heal a crater (times its radius over 2, at least once); m from its place it heals within; s after which a crater is left; Masons at one crater */ float Heal = 1, float HealSeconds = 30, float HealReach = 150, float HealFresh = 1800, int HealMost = 2);

    /// <summary>A6.5 (opening W1): a Listening Post hears bugs and colonies within Hear m (red dots on the small map), asked again every Every seconds.</summary>
    public sealed record ListenData(float Hear = 6000, float Every = 5);

    /// <summary>A1.10 (bugrules W2): an open bug hole stays open until closed. FillSeconds: one Engineer team's seconds to fill it with shovels; Blast: explosive damage that closes it.</summary>
    public sealed record HoleData(float FillSeconds = 30, float Blast = 400);

    /// <summary>A1.7 (bugrules W2): a dig (hive_pit) is cut into the ground as it is raised: shelves on a spiral of Turns turns, Steps steps a turn, from its rim (Edge: share of its half
    /// width) down to Depth m at its middle; Under: m the shelves lie below its model (Earth.Spiral).</summary>
    public sealed record DigCutData(float Depth = 2, float Edge = 0.84f, float Turns = 2.2f, int Steps = 3, float Under = 0.15f);

    /// <summary>The heap round a burrow's mouth (was written in BattleSim.Muster.cs HeapBurrow). Ground worn Wear m round a point WearAhead m ahead, by Worn; mounds; a crater Mouth m
    /// at the mouth and one BehindCrater m, Behind m behind it.</summary>
    public sealed record BurrowHeapData(float WearAhead = 3, float Wear = 13, float Worn = 0.95f, float Mouth = 3.2f, float Behind = 1.2f, float BehindCrater = 2.2f, MoundData[]? Mounds = null)
    {
        /// <summary>The heap as it was before v0.1.1, for a folder of battle files without one.</summary>
        public static readonly BurrowHeapData Own = new(Mounds: [new("heap_back", -0.5f, 0, 6.2f, 2.3f), new("heap_left", 1.8f, -4.2f, 3.4f, 1.5f), new("heap_right", 1.8f, 4.2f, 3.4f, 1.6f), new("heap_spoil", -4, 2.5f, 3.6f, 0.9f), new("heap_spoil2", -3.2f, -3.2f, 3.2f, 0.8f)]);
    }
    /// <summary>One mound of a burrow's heap: metres ahead of and aside from the burrow, its radius and height.</summary>
    public sealed record MoundData(string Name, float Ahead, float Aside, float R, float Height);
}
