namespace Dirtside.Sim.Battle;

// Build 4 sonic fence (C0 contract). Owned by the fence track (wave 5): thump posts on the power net hold a band (WarState.Fence) bugs can't tunnel under.
// A closed ring stops tunnels completely.
public sealed partial class BattleSim
{
    /// <summary>Whether a working fence band lies across the straight way from (x0, z0) to (x1, z1). Tunnels route round it. Default: no fence, never blocked.</summary>
    private bool BandBlocks(float x0, float z0, float x1, float z1) => false;
}
