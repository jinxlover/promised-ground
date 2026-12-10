namespace Dirtside.Sim.Battle;

// v0.3.1, v031-medbug (E:/Dirtside-data/v031-prep/06-medic-bug-and-press.md part A): the Medbug, the bugs' Chrism. Created empty by the contract (contract.md); the track fills it.
public sealed partial class BattleSim
{
    /// <summary>Once a second beside StepMedics: patients picked, links freed, refills (plan 06 A.3).</summary>
    partial void StepChrisms() { }

    /// <summary>A Medbug's own tick, first in Bug() after the kill-move line (plan 06 A.3). took = true: its tick is done. Writes only itself and _tends[i].</summary>
    partial void Tends(int i, ref Body b, Household h, FxList fx, ref bool took) { }

    /// <summary>The deed pass: FxKind.Salve (plan 06 A.3, "Spitting").</summary>
    partial void SalveDeed(in Fx f) { }
    /// <summary>In Kill: free the links of a dead Medbug or a dead patient; a Medbug killed on a back falls (plan 06 A.3).</summary>
    partial void KilledChrism(int i, ref Body b) { }
    /// <summary>In BlastBody: a clinging Medbug the blast reaches is knocked off (plan 06 A.3).</summary>
    partial void BlastedChrism(int i, ref Body b) { }

    /// <summary>The nest's label word while charging ("Charging", plan 06 B.3); null: nothing to say. (The charge's own file may hold it instead; one body only.)</summary>
    partial void ChargeWord(Household h, ref string? word) { }

    /// <summary>The nest panel's Medbug counts (plan 06 A.9).</summary>
    partial void ChrismCount(Household h, ref int with, ref int coming) { }
}
