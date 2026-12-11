namespace Dirtside.Sim.Battle;

/// <summary>v0.3.4 (contract; v034-sky writes the rule, v034-thatch uses it): one sky mount, a Sky gun's or a Thatch's. Yaw, Pitch: where it is laid (radians, world); Cool: s to the next round;
/// Pause: s to the next burst; Burst: rounds left in this burst; Target: the flyer laid on (a body place, -1 none); Barrel: the next barrel to fire; Fired: rounds fired in all; Barrels; Firing: it fires now.</summary>
internal struct SkyMount
{
    public float Yaw, Pitch, Cool, Pause; public int Burst; [Dirtside.Sim.Save.Starts(-1)] public int Target = -1; public int Barrel, Fired; public byte Barrels; public bool Firing;
    public SkyMount() { }
}

// v034-sky (B03): the Sky gun's fire, SkyBurst, sky rounds, the sky by hand. Made by the v0.3.4 contract with empty bodies; owned by v034-sky from then on. The mount rule's two signatures are
// the contract's: v034-thatch calls them for the Thatch with its own numbers (thatch.mount) and barrels.
public sealed partial class BattleSim
{
    /// <summary>Picks a flyer and turns the mount toward it (one thread). Body: the vehicle carrying it (-1 a pit); Squad: whose eyes count (the post crew, the Thatch's crew); x, y, z: the
    /// mount's foot (world); Turn: share of the rates (crew able, moving).</summary>
    private void SkyAim(ref SkyMount m, int body, int squad, float x, float y, float z, BattleData.SkyMountData d, float turn) { }
    /// <summary>Fires when laid and ready, rounds left (rounds is taken from); by: the body that fires (a crewman; a Thatch's truck). ByHand: each round bursts at the range of the flyer nearest
    /// the crosshair. True: a round left this call.</summary>
    private bool SkyShoot(ref SkyMount m, int by, float x, float y, float z, BattleData.SkyMountData d, bool byHand, ref int rounds) => false;
    /// <summary>The Sky gun in hand (SteerNow Mode 3).</summary>
    private SteerNow SkyNow() => SteerNow.Nobody;
    /// <summary>StepSteer for SteerMode.Sky: the mouse lays, held left fires.</summary>
    private void SkyHands() { }
}
