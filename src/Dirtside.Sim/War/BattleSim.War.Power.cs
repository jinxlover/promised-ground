namespace Dirtside.Sim.Battle;

// Build 4 power (C0 contract, EXEC4.md section 0). Owned by the power track (wave 3). Poles are war-level (WarState.Power, War/Build4State.cs), not buildings and not
// in yards. Two poles link when each is within the other's wire reach; linked poles form one grid, formed again only when a pole is added or lost. Every half second each
// grid shares supply against demand and everything on it runs at that share. Reuse the grid and share logic of Factory/Works.Power.cs. Works.FreePower stays a test helper.
// The sim reads power only through PowerShare / PowerShareAt. Until the power track lands they answer 1 (full power), so the game plays as before.
public sealed partial class BattleSim
{
    /// <summary>The share of its power a building gets now, 0..1 (0: unpowered). Default 1.</summary>
    private float PowerShare(Structure building) => 1;

    /// <summary>The share of power at a place (belt runs, arms, thump posts), 0..1. Default 1.</summary>
    private float PowerShareAt(float x, float z) => 1;

    /// <summary>Every half second from the supply step: the steam chain, grids formed again if a pole changed, supply shared against demand. Default: nothing.</summary>
    private void StepPower() { }
}
