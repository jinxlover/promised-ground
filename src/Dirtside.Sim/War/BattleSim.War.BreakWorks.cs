namespace Dirtside.Sim.Battle;

// Build 4 hook (C0 contract, critic 3.1). Owned by the belt-bugs track (Q section 8): a blast breaks belt tiles, arms and yard boxes near it.
public sealed partial class BattleSim
{
    /// <summary>Called by <see cref="Blast"/> in a war, after bodies are thrown and before walls are hit. Empty until the belt-bugs track fills it.</summary>
    private void BreakWorks(float x, float z, float near, float far, float at) { }
}
