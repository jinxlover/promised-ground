namespace Dirtside.Sim.Battle;

/// <summary>v0.3.6 (contract; v036-bore, D09-D14): one side's Deep Bore (WarState.Bores: 0 ours, 1 the Hive's). Stage: 0 none, 1 boring, 2 cut, 3 landed, 4 waiting, 5 going (theirs: the
/// household walks to where it goes under; shown as none). Serial: grows with each bore (never reused). Building: the rig's or the Deep mouth's Number (-1 none). House: the household that bores
/// (theirs; -1 none). Started: the tick it began boring; ReadyAt: the tick it may bore again; StageAt: the tick the stage began. From, Head, To: where it starts, where the charge is now, the
/// target. Paid: its price was paid. Saved with the war; filled by v036-bore only.</summary>
internal struct BoreState
{
    public byte Stage; public int Serial; [Save.Starts(-1)] public int Building; [Save.Starts(-1)] public int House; public int Started, ReadyAt, StageAt;
    public float FromX, FromZ, HeadX, HeadZ, ToX, ToZ; public bool Paid;
    /// <summary>A side with no bore yet.</summary>
    public static BoreState None => new() { Building = -1, House = -1 };
}
