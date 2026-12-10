namespace Dirtside.Sim.Battle;

// v0.3.1, v031-medbug (E:/Dirtside-data/v031-prep/06-medic-bug-and-press.md part A): the Medbug, the bugs' Chrism. Created empty by the contract (contract.md); the track fills it.
public sealed partial class BattleSim
{
    /// <summary>Once a second beside StepMedics: patients picked, links freed, refills (plan 06 A.3).</summary>
    partial void StepChrisms() { }

    /// <summary>A Medbug's own tick, first in Bug() after the kill-move line (plan 06 A.3). took = true: its tick is done. Writes only itself and _tends[i].</summary>
    partial void Tends(int i, ref Body b, Household h, FxList fx, ref bool took) { }
}
