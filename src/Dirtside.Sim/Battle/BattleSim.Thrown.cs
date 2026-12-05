namespace Dirtside.Sim.Battle;

// Build 4 hook (C0 contract, critic 3.1). Owned by the blast-rules track: a blast throws the corpses that already lie near it (the living are thrown inside Kill, from the push).
public sealed partial class BattleSim
{
    /// <summary>Called by <see cref="Blast"/> after the crater, before works and walls. <paramref name="reach"/>: metres round the burst that were searched for bodies. Empty until the blast-rules track fills it.</summary>
    private void ThrowNear(in BurstAt burst, float reach) { }
}
