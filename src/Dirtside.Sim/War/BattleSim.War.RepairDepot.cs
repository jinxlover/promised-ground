namespace Dirtside.Sim.Battle;

// Build 5 (C0; the owner's Q4 and item 20). OWNER: the supply track (wave 2); vehicles-wire (wave 4) adds the parked-truck behaviour.
// The repair depot (research repair_depot, after steam power) mends vehicles parked within war.json repairDepot.reach, repairDepot.atOnce at a time, for iron, with no Engineers; damaged
// idle trucks below repairDepot.driveBelow drive there by themselves. It stores rockets (repairDepot.rocketsRoom). Nobody else mends a vehicle by himself.
public sealed partial class BattleSim
{
    /// <summary>Once a second, one thread, from the war's step. Stub: nothing is mended yet.</summary>
    internal void StepRepairDepots() { }

    /// <summary>The Sower at x, z takes up to n rockets from a supply depot or repair depot in reach that has them. How many it got. Stub: none.</summary>
    internal int TakeRockets(float x, float z, int n) => 0;
}
