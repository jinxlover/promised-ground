namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-minds, issue 85): the numbers of the Hive's answers to aircraft (hive.json "hiveAir") and of the computer's humans with theirs (war.json humanAi "air"). Every one has its line in settings.json.
public sealed partial class BattleData
{
    /// <summary>The Hive's answers to our aircraft (BattleSim.War.HiveAir.cs).</summary>
    public HiveAirData HiveAir = new();

    /// <summary>What it remembers. Remember: seconds a bombing counts; Within: metres in which two are one place.
    /// Rocket bugs: Saves: seconds in which its ordinary nests leave the price of one in the store, once for each it may grow: from a bombing, or from when the next may be grown if that is later.
    /// Where it goes: StripWorth, HangarWorth: what they are worth to its attacks; BombedWorth: more while a bombing counts; Again: seconds after it has been at a strip before that is worth anything again; Stay: seconds an
    /// attack holds a strip before it goes on; AimNear: metres of it round the aim; RaidPull: a hangar or a strip counts as so much nearer to a flight of Bomber bugs (share of the distance, squared).
    /// Parked: how many of ours an aircraft on the ground counts for when it is seen.
    /// Planks: PlankEvery: seconds between two nests sent for planks; PlankFar: metres from the strip they wait; PlankStay: seconds they do; PlankWalk: seconds on their way at most, or half as long again as the way takes, if that is longer; PlankOrder: seconds until a messenger has brought them the order at most; PlankBiters: Biters such a nest has at least;
    /// PlankClear: no man of ours known this near the planks (m).
    /// A push that was bombed: Near: metres round its aim and its gathering place; WaitDark: seconds it waits for the night at most; Dark: how dark it must be (share); Woods: metres round a gathering place in which it looks for
    /// trees by day.
    /// Follow them home: Trail: seconds the way an aircraft left counts; Follow: metres on along it the scouts go; TrailFast: metres a second it must have flown.
    /// On the ground: Bite: times a bug's blow that counts on an aircraft; BiteFar: metres from which one in an attack goes for it; BiteHome: any other.
    /// Under a line or a Billygoat: HoleNear: metres to an open hole; HoleStay: seconds they stay down after it has passed, and before they may go down again when an order brought them up; LineNear: metres beside a marked line that count as under it; SmokeEvery: seconds between two throws of one Glue
    /// bug over its own.</summary>
    public sealed record HiveAirData(float Remember = 900, float Within = 200, float Saves = 300, float StripWorth = 5, float HangarWorth = 6, float BombedWorth = 2, float Again = 1200, float Stay = 90, float AimNear = 60, float RaidPull = 0.5f,
        int Parked = 2, float PlankEvery = 600, float PlankFar = 220, float PlankStay = 240, float PlankWalk = 900, int PlankBiters = 3, float PlankClear = 150, float Near = 900, float WaitDark = 480, float Dark = 0.6f, float Woods = 300,
        float Trail = 600, float Follow = 1500, float TrailFast = 10, float Bite = 1, float BiteFar = 25, float BiteHome = 10, float HoleNear = 40, float HoleStay = 4, float LineNear = 20, float SmokeEvery = 15, float PlankOrder = 1800);

    /// <summary>The computer's humans and their aircraft (BattleSim.War.HumanAir.cs). Keep...: what stays in the stores before anything is spent on aircraft. SquadsFirst: rifle squads that stand before that.
    /// The strip: Places: spots looked at each thought; Out, OutStep: metres from the ship its home end may lie, and between the rings; HiveSide: how much worse a place is that points at the bugs (share); LookAgain: seconds before it
    /// looks again when nothing would do.
    /// Hangars: how many; HangarsMost: with HangarPeople living in the colony. Craft: which aircraft and how many, the one it has fewest of first, then in their order; MakeEvery: seconds between two; AfterLoss: seconds after one was lost; GiveUp: seconds one waits in the line
    /// for goods before it is taken out.
    /// Calls: CallLook: seconds between two looks when there was nothing; StrikeEvery: seconds between two strikes; StrikeLines: lines under way at once; StrikeCrowd: bugs a squad reports; StrikeLeast: bugs under the line now;
    /// StrikeSoon: seconds until the first bomb at most; StrikeApart: metres from a line under way. CoverCrowd: bugs near a squad, CoverNear: metres; CoverCalm: seconds without any before the Billygoat is called home.
    /// RouteFrom: metres from the ship an outpost must lie for a supply route; RouteTo: metres beside it; RouteAgain: seconds before another is tried.
    /// KeepUpCoal: coal in the stores for one Sparrow kept up (0 of them under half of that); KeepUpLook: seconds between two looks. MedicEvery, MedicTries, MedicRests: seconds between two orders to the Medic team to go aboard, how many, and the
    /// seconds before it is tried again.</summary>
    public sealed record HumanAirData(int KeepIron = 120, int KeepCopper = 40, int KeepCoal = 60, int KeepSteel = 15, int KeepStone = 60, int KeepFood = 60, int SquadsFirst = 5, int Places = 2, float Out = 80, float OutStep = 40, float HiveSide = 0.5f,
        float LookAgain = 300, int Hangars = 2, int HangarsMost = 3, int HangarPeople = 160, HumanAiPick[]? Craft = null, float MakeEvery = 60, float AfterLoss = 300, float GiveUp = 120, float CallLook = 6, float StrikeEvery = 45, int StrikeLines = 2,
        int StrikeCrowd = 20, int StrikeLeast = 12, float StrikeSoon = 180, float StrikeApart = 150, int CoverCrowd = 15, float CoverNear = 120, float CoverCalm = 60, float RouteFrom = 600, float RouteTo = 30, float RouteAgain = 120,
        int KeepUpCoal = 400, float KeepUpLook = 60, float MedicEvery = 90, int MedicTries = 3, float MedicRests = 900);

    public sealed partial record HumanAiData
    {
        /// <summary>v0310-minds: what it does with aircraft.</summary>
        public HumanAirData Air { get; init; } = new();
    }
}
