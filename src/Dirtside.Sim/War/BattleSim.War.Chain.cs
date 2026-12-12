namespace Dirtside.Sim.Battle;

// v0.3.9, v039-chain: the chain of command, joining up and the rout. The contract made this file with the numbers only; the track fills its hooks (Battle/BattleSim.V039.cs) here.
public sealed partial class BattleData
{
    /// <summary>tactics.json "chain". MergeReach: m within which a squad with no sergeant joins one. RoutShare: no sergeant and this share of men or fewer left is a rout; RoutReach: m to a steady
    /// sergeant they run to. SteadyNerve: a steady squad keeps more than this share of its nerve. ActingSteady: how much a stand-in steadies the men (1: as a sergeant). Yard: m from the
    /// hospital at which routed men have reached it.</summary>
    public sealed record ChainData(float MergeReach = 150, float RoutShare = 0.3f, float RoutReach = 250, float SteadyNerve = 0.5f, float ActingSteady = 0.5f, float Yard = 30);
    public ChainData Chain = new();
}
