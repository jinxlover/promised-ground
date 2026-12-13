namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-picture, issue 89): how full the ammunition crates aboard a Lifter Mach 1 are, for the picture. Read only.
public sealed partial class BattleSim
{
    /// <summary>The share of a crate's room that each crate aboard has (CrateDown hands them out alike): cartridges in the low five bits, then shells, then rockets, 31 full. Never nought for a good that is there.</summary>
    private ushort CratesPacked(int craft)
    {
        var t = TripOfCraft(craft); if (t < 0 || _trips[t].Crates <= 0) return 0; ref readonly var p = ref _trips[t]; var each = p.Crates; return (ushort)(Share(Good.Cartridges, p.Cartridges) | Share(Good.Shells, p.Shells) << 5 | Share(Good.Rockets, p.Rockets) << 10);
        int Share(Good g, int all) => all <= 0 ? 0 : Math.Clamp((int)MathF.Round(31f * all / each / Math.Max(1, CrateRoom(g))), 1, 31);
    }
}
