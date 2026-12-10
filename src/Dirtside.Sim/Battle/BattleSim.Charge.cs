namespace Dirtside.Sim.Battle;

// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md A): big bugs charge, wheel round and maul. Created by the contract (contract.md) with today's rule; the track fills it.
public sealed partial class BattleSim
{
    /// <summary>Whether a body of this kind may charge (Bug() asks before Charges). Today: the Tunnel bug only. Plan 07 A.2: every kind with a kills.json charge.by entry.</summary>
    private bool Charger(byte kind) => kind == BierKind;
}
