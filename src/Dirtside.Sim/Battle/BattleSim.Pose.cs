namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 2 and the owner's Q11). OWNER: the men track (wave 2).
// Poses change how well a man aims and how hard he is to hit: tactics.json poses.aim (spread times) and poses.hide (the chance a ranged hit lands: shots, spit, fragments).
// The hit rolls in Men.cs (Shot) and Fight.cs (Round, the spray, a blast's splinters) already ask these two. Called from many threads: they only read.
public sealed partial class BattleSim
{
    /// <summary>Times the shooter's spread for his pose. Stub: 1 (no change).</summary>
    internal float PoseAim(int shooter) => 1;

    /// <summary>The share of ranged hits that still land on this man for his pose. Stub: 1 (all of them).</summary>
    internal float PoseHide(int target) => 1;
}
