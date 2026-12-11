namespace Dirtside.Sim.Battle;

// v0.3.5 contract (wave 0) skeleton, E:/Dirtside-data/v035-prep/contract.md: owned by v035-bugs from now (C15 the big dead lie as walls; E:/Dirtside-data/v035-prep/plan-v035-bugs.md).
// Holds: StepCarcass, CarcassGone (hooks in Battle/BattleSim.V035.cs); IsCarcass below (Rot asks it); block keys WarState.Most * 130 + body slot.
// Keep the names and signatures the contract gave; fill the bodies. Nothing allocated per tick.
public sealed partial class BattleSim
{
    /// <summary>Rot: this body is a big dead bug lying as cover (it never rots while it holds iron). The contract's body: never. Any thread: reads only.</summary>
    private bool IsCarcass(int i) => false;
}
