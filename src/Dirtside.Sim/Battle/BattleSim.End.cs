namespace Dirtside.Sim.Battle;

/// <summary>How a battle stands: going on, no people left who can fight, no bugs left, or every household has given up and goes home.</summary>
public enum BattleEnd { None, NoPeople, NoBugs, BugsGoHome }

public sealed partial class BattleSim
{
    /// <summary>Call between steps. Only tells; the battle goes on as long as it is stepped.</summary>
    public BattleEnd End
    {
        get
        {
            if (Tally.Men == 0) return BattleEnd.NoPeople; if (Tally.Bugs + Tally.Inside == 0) return BattleEnd.NoBugs;
            foreach (var h in _houses) if (h.Able > 0 && h.Plan != Plan.Leave) return BattleEnd.None; return _tick > 100 ? BattleEnd.BugsGoHome : BattleEnd.None;
        }
    }
}
