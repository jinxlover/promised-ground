namespace Dirtside.Sim.Battle;

// v0.3.1, v031-bugmove (E:/Dirtside-data/v031-prep/03-bug-movement.md A.3-A.4): the stride clock (dash, stop, swerve). Created empty by the contract (contract.md); the track fills it.
public sealed partial class BattleSim
{
    /// <summary>In SnapBodies: the snapshot's LegLeft, StopLeft, NextVX, NextVZ from the stride clock. Parallel pieces: write only s.</summary>
    partial void StrideSnap(int i, ref Body b, ref Snap s) { }

    /// <summary>In Kill: the danger maps and Body.DiedAt (plan 03 B.1). The track may move this to War/BattleSim.War.Danger.cs.</summary>
    partial void KilledDanger(int i, ref Body b) { }

    /// <summary>The nest's mood word (plan 03 Q8: "Attacking" for Press, "Holding", "Falling back"); null: nothing to say.</summary>
    partial void MoodWord(Household h, ref string? word) { }
}
