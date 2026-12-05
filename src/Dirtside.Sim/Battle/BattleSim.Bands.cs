using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Bands: squads of one kind that fight as one (owner: any number of squads of the same type). Owned by the bands track; the contracts step left only the doors.
public sealed partial class BattleSim
{
    /// <summary>Join (Group = the band's head, What = the squad that joins it) and Part (Group = any member). Ignored for now.</summary>
    private void GiveBand(in Told o) { }
}
