namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hooks, filled by the defences track W3): barbed wire, tank traps, spotlights. The call sites were laid once (Move.cs, Fight.cs; the way maps' cost is WayMaps.Extra.cs).
// The work is in War/BattleSim.War.Wire.cs and War/BattleSim.War.Light.cs. Nothing allocated.
public sealed partial class BattleSim
{
    /// <summary>The share of his pace a body keeps on the ground it stands on now: wire and tank traps slow (war.json wire.slow, wire.menSlow, traps.slow); a small bug in wire bleeds;
    /// a big body's crossing is a deed on the piece. 1: nothing slows. Called from <see cref="Move"/> each tick for each moving body, from the movers' threads: writes only himself and deeds.</summary>
    private float GroundSlow(int i) => _def is null ? 1 : DefenceSlow(i);

    /// <summary>A resin burst (the Glue bug's splash) at x, z: spotlights within reach are blinded (war.json light.resin). Called from Fight.cs Splash, one thread.</summary>
    private void ResinBurst(float x, float z) { if (_w is not null) { BlindLights(x, z); SealGates(x, z); /* v0.3.4 (v034-walls): resin seals a gate shut */ } }
}
