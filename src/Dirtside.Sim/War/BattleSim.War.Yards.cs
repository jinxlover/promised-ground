namespace Dirtside.Sim.Battle;

// Build 4 yards (C0 contract). Owned by the yards track (wave 4): belts, arms, yard boxes, electric mines and furnaces on a grid in each yard (WarState.Yards,
// War/Build4State.cs), reusing src/Dirtside.Sim/Factory. Belts move items the way Factorio does (gaps, not items, are stepped).
public sealed partial class BattleSim
{
    /// <summary>Once a tick, from the supply step. Default: nothing.</summary>
    private void StepYards() { }
}
