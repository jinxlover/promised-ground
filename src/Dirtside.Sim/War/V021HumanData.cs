namespace Dirtside.Sim.Battle;

/// <summary>v0.2.1 (playable bugs; track v021-humanai): the ship when the computer plays it, in a war the person plays as the bugs (war.json "humanAi"; War/BattleSim.War.HumanMind.cs).</summary>
public sealed partial class BattleData
{
    public required HumanAiData HumanAi;

    /// <summary>Delay, Orders, OrdersPer: its seat, as the Hive's (seconds each decision waits; at most Orders orders in any OrdersPer seconds). Think: seconds between its thoughts.
    /// IdleLabourers: free labourers it keeps; PopSpare: room it keeps under the population cap; Engineers: Engineers teams it keeps; DepotFrom: metres from every store of ours beyond
    /// which a mine gets a supply depot beside it; FoodKeep: food kept back when it makes people; SquadsMost: rifle squads at most; AttackAt, HoldAt: able squads under the commander
    /// to attack with, and to fall back at; CrateFar: metres from every store with ammunition beyond which the front needs a crate; CrateBehind: metres behind the front it is set down;
    /// ScoutEvery: seconds between scouts while no bug building is known; RideFrom: metres beyond which a scout rides a transport; Spiral: spots tried round a place before it gives up.
    /// AimMoved: metres the attack's goal moves before it is aimed again. FetchWait, FetchMost: seconds a crate fetch waits once refused, and at most; CarryMost: seconds a crate is carried
    /// before it is set down where it is; SetDownMost: seconds setting it down. ScoutThere: metres from its goal a scout has arrived; ScoutMost: seconds a scout lasts at most; BoardWait:
    /// seconds it waits for a ride; AlightWait: seconds getting out. ScoutRing: metres between the rings of ground a scout may be sent to; ScoutReach: the rings go out to this many times
    /// the map's half-width; ScoutBearings: spots on each ring. FitMost: seconds a fitting lasts at most; FitWait: seconds after its seat's delay a fitting waits for the kit to be ordered;
    /// FitResend: seconds between sending the squad to the hall again. MakingAtOnce: people it makes at the ship at once. GunsOut: share of the way to the influence edge the gun pits go;
    /// DefenceOut, DefenceIn: metres outside the edge (defences that need no influence) or inside it (the rest); Spacing: metres between them sideways; WireHalf: metres a wire line runs
    /// each way at most; WireStep: metres between the spots tried for a line. HomeFrom, HomePer: metres from the ship buildings start, and more for each building; HomeStep: metres
    /// added to the building's width between the spots tried.
    /// The lists, each in order: Homes (the first it may build and pay for), Mines (ore and how many), Works (buildings and how many), Recipes (goods kept in store, or vehicles
    /// standing), Makes (people and vehicles made at the ship, how many standing), Guns, Defences (how many), Kits (squads fitted with each), Research (what it learns).</summary>
    public sealed partial record HumanAiData(float Delay = 2.5f, int Orders = 22, float OrdersPer = 5, float Think = 2, int IdleLabourers = 4, int PopSpare = 6, int Engineers = 3, float DepotFrom = 600,
        int FoodKeep = 60, int SquadsMost = 30, int AttackAt = 14, int HoldAt = 7, float CrateFar = 250, float CrateBehind = 120, float ScoutEvery = 300, float RideFrom = 800, int Spiral = 24,
        float AimMoved = 150, float FetchWait = 30, float FetchMost = 300, float CarryMost = 400, float SetDownMost = 60, float ScoutThere = 80, float ScoutMost = 900, float BoardWait = 90,
        float AlightWait = 60, float ScoutRing = 200, float ScoutReach = 3, int ScoutBearings = 24, float FitMost = 300, float FitWait = 20, float FitResend = 30, int MakingAtOnce = 2,
        float GunsOut = 0.45f, float DefenceOut = 20, float DefenceIn = 12, float Spacing = 45, float WireHalf = 20, float WireStep = 6, float HomeFrom = 40, float HomePer = 2.5f, float HomeStep = 6,
        HumanAiPick[]? Homes = null, HumanAiPick[]? Mines = null, HumanAiPick[]? Works = null, HumanAiPick[]? Recipes = null, HumanAiPick[]? Makes = null, HumanAiPick[]? Guns = null,
        HumanAiPick[]? Defences = null, HumanAiPick[]? Kits = null, string[]? Research = null, /* v0.3.1 (contract) */ float WireOut = 50,
        /* v032-orbit review: m behind a squad (towards the ship) it drops ammunition; m round a squad with no bug reported before it drops a weapon rack, and m beside the squad it lands */
        float CallBehind = 10, float CallClear = 60, float CallBeside = 8,
        /* v0.3.2 (contract): v032-guns: m outside the influence edge its mortars hold a line, and the mortar pits it needs first; v032-orbit: the reported crowd it calls orbital shelling and a
           bombing run on, and m from every fitting hall beyond which a squad gets a weapon drop; v032-field: m out its mine belts lie, s between looks at its fall-back flag */
        float HoldOut = 40, int HoldMortars = 2, int CallCrowd = 30, int CallBombCrowd = 12, float CallFitFar = 500, float MinesOut = 80, float FlagEvery = 30,
        /* v0.3.4 (contract): v034-stores Magazines it keeps, m from any home, Goods yards an age, Deep shafts and Ploughed farms at most (ShaftLeast, at the end: ore a mine has left before a Deep shaft goes over it); v034-walls m inside the edge and half length of its wall;
           v034-hive our ruins it clears at once; v034-thatch Sky guns it keeps, m between them, m a Thatch's spot moves before it is sent again, s a stone's spot counts */
        int Magazines = 1, float MagazineFromHomes = 40, int YardsPerAge = 1, int ShaftsMost = 3, int PloughedMost = 3, float WallIn = 10, float WallHalf = 50, int RuinsAtOnce = 2,
        int SkyGuns = 3, float SkyGunGap = 30, float ThatchMoved = 60, float StoneWithin = 600, int ShaftLeast = 20000,
        /* v0.3.5 (contract): v035-shipai a depot that won't fit steps back toward the ship by DepotBack m, DepotTries times; v035-siege walls it plates at once; v035-orders m from its buildings it plugs bug holes within */
        float DepotBack = 10, int DepotTries = 4, int PlatesMost = 2, float PlugNear = 250);

    /// <summary>One entry of a humanAi list: the thing's own name in war.json (a building, recipe, make or kit; for mines the ore's Good name), and how many.</summary>
    public sealed record HumanAiPick(string Name, int Many = 0);
}
