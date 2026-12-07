namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hooks). OWNER: the defences track (W3): barbed wire, tank traps, spotlights. The call sites are laid once (Move.cs, Fight.cs; the way maps' cost is WayMaps.Extra.cs)
// so no other track edits them for this; the defences track fills the bodies here. Today each changes nothing. Nothing allocated.
public sealed partial class BattleSim
{
    /// <summary>The share of his pace a body keeps on the ground it stands on now: wire and tank traps slow (war.json wire.slow, wire.menSlow, traps.slow). 1: nothing slows.
    /// Called from <see cref="Move"/> each tick for each moving body, from the movers' threads: reads only.</summary>
    private float GroundSlow(int i) => 1;

    /// <summary>A resin burst (the Glue bug's splash) at x, z: spotlights within reach are blinded (war.json light.resin). Called from Fight.cs Splash, one thread.</summary>
    private void ResinBurst(float x, float z) { }
}
