namespace Dirtside.Sim;

// v0.3.6 contract (wave 0), E:/Dirtside-data/v036-prep/contract.md: the guest's side of the Deep Bore's two ground ops (docs/ONLINE.md section 14). Made by the contract with bodies that change
// nothing new (a deep crater is replayed as a plain one; a flood pours nothing); owned by v036-bore from here on, which gives them their real bodies beside its floored Crater and its water.
public sealed partial class Earth
{
    /// <summary>A Crater op with Flags bit 1 (deep): as <see cref="CraterAgain(float, float, float, float, bool)"/>, floored at <paramref name="floor"/> m instead of ground.maxDepth
    /// (0 &lt; floor &lt;= 30, checked by GroundOps). Until v036-bore: a plain crater.</summary>
    internal void CraterAgain(float x, float z, float r, float age, bool slumpWaited, float floor) => CraterAgain(x, z, r, age, slumpWaited);

    /// <summary>A Flood op: <paramref name="litres"/> of water (Liquid.Water) poured round x, z within <paramref name="r"/> m over <paramref name="seconds"/>, as the host's GroundFlood
    /// poured it (the guest's liquid follows ground ops only). Checked by GroundOps. Until v036-bore: nothing.</summary>
    internal void FloodAgain(float x, float z, float litres, float seconds, float r) { }
}
