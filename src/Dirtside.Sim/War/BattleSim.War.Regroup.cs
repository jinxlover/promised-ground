namespace Dirtside.Sim.Battle;

// v0.3.1, v031-regroup (E:/Dirtside-data/v031-prep/02-psybug-regroup.md): weak households regroup around their Beadle. Created empty by the contract (contract.md); the track fills it.
public sealed partial class BattleSim
{
    /// <summary>Once a second at the Hive's step (second 19). Plan 02 sections 2.1-2.5.</summary>
    partial void StepRegroup() { }

    /// <summary>The nest's label word while regrouping ("Regrouping", plan 02 2.7); null: nothing to say.</summary>
    partial void RegroupWord(Household h, ref string? word) { }

    /// <summary>The nest panel's "Joining N" (plan 02 2.7).</summary>
    partial void JoiningCount(Household h, ref int joining) { }
}
