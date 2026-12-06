namespace Dirtside.Sim.Battle;

// Build 5 (C0, critic C1; item 24). OWNER: the select track (wave 1).
// Ctrl+number on loose men: one Detach order a man (Group: his body Id, What: the number), then one with Group -1 to end it. The men split off as a new squad (more than 11: several,
// joined as a band; riflemen and Engineers apart). CopyMade then lists the new squads; DetachWhy says why men were left out. Until select fills it in, every Detach is refused.
public sealed partial class BattleSim
{
    [Save.Made("the answer to the last Detach, read by the hands in the same frame")] private string _detachWhy = "";

    /// <summary>One Detach order (Battle/BattleSim.Orders.cs passes it here before anything else, in battles and wars alike).</summary>
    private void DetachOrder(in Dirtside.Sim.Order o) { if (o.Group < 0) _detachWhy = Detach([], o.What); }

    /// <summary>Splits these men (body Ids) off as a new squad under the Ctrl number. Why it was refused, or "" when it was done. Stub: refused.</summary>
    internal string Detach(ReadOnlySpan<int> men, int number) => "Not built yet";

    public string DetachWhy => _detachWhy;
    public int CopyMade(Span<int> into) => 0;
}
