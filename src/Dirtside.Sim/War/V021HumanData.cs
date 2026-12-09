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
    /// The lists, each in order: Homes (the first it may build and pay for), Mines (ore and how many), Works (buildings and how many), Recipes (goods kept in store, or vehicles
    /// standing), Makes (people and vehicles made at the ship, how many standing), Guns, Defences (how many), Kits (squads fitted with each), Research (what it learns).</summary>
    public sealed record HumanAiData(float Delay = 2.5f, int Orders = 22, float OrdersPer = 5, float Think = 2, int IdleLabourers = 4, int PopSpare = 6, int Engineers = 3, float DepotFrom = 600,
        int FoodKeep = 60, int SquadsMost = 30, int AttackAt = 14, int HoldAt = 7, float CrateFar = 250, float CrateBehind = 120, float ScoutEvery = 300, float RideFrom = 800, int Spiral = 24,
        HumanAiPick[]? Homes = null, HumanAiPick[]? Mines = null, HumanAiPick[]? Works = null, HumanAiPick[]? Recipes = null, HumanAiPick[]? Makes = null, HumanAiPick[]? Guns = null,
        HumanAiPick[]? Defences = null, HumanAiPick[]? Kits = null, string[]? Research = null);

    /// <summary>One entry of a humanAi list: the thing's own name in war.json (a building, recipe, make or kit; for mines the ore's Good name), and how many.</summary>
    public sealed record HumanAiPick(string Name, int Many = 0);
}
