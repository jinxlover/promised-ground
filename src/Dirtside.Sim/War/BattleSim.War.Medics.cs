namespace Dirtside.Sim.Battle;

// Medics carry gassed sleepers to a hospital (owner of this file: the medics track; owner's answer, 5 Dec 2026). The contracts step left the doors only.
public sealed partial class BattleSim
{
    /// <summary>A medic in a war, before his ordinary duty (from Man). Writes only himself. False: he does as ordinary.</summary>
    private bool MedicDuty(int i, ref Body b, Squad q) => false;

    /// <summary>Once a second, one thread (from <see cref="StepWar"/>): sleepers in hospitals, and which medic goes for whom.</summary>
    private void StepMedics() { }
}
