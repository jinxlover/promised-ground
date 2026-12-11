namespace Dirtside.Sim.Battle;

// v034-thatch (B04): the Thatch, the anti-air vehicle. Made by the v0.3.4 contract with the answers that change nothing; owned by v034-thatch from then on.
public sealed partial class BattleSim
{
    /// <summary>The driven Thatch's panel (SteerNow Mode 3, Fuze).</summary>
    private SteerNow ThatchNow(int truck) => SteerNow.Nobody;
    /// <summary>VehicleHands for SteerMode.Thatch: W A S D drive, the hood follows the look, held left fires.</summary>
    private void ThatchHands(int truck) { }
}
