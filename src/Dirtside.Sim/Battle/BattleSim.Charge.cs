namespace Dirtside.Sim.Battle;

// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md A): big bugs charge, wheel round and maul. Created by the contract (contract.md) with today's rule; the track fills it.
public sealed partial class BattleSim
{
    /// <summary>Whether a body of this kind may charge (Bug() asks before Charges). Today: the Tunnel bug only. Plan 07 A.2: every kind with a kills.json charge.by entry.</summary>
    private bool Charger(byte kind) => kind == BierKind;

    /// <summary>In SnapBodies, for a body in a charge phase: what it has promised the hit rule (plan 07 C).</summary>
    partial void ChargeSnap(int i, ref Body b, ref Snap s) { }
    /// <summary>The deed pass (plan 07 A.3, A.7, A.8).</summary>
    partial void BraceDeed(in Fx f) { }
    partial void SeizeDeed(in Fx f) { }
    partial void RamDeed(in Fx f) { }
    /// <summary>In Kill: the charge ends with the bug; a man's holds end with him.</summary>
    partial void KilledCharge(int i, ref Body b) { }
}
