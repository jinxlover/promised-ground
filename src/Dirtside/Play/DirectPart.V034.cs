using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.4 contract (wave 0): the sky mounts' views by hand. Declared here (owned by the contract); v034-sky implements SkyView in Play/DirectPart.Sky.cs, v034-thatch ThatchView in
// Play/DirectPart.Thatch.cs, each the way NestView and PitView set the camera (Hold, Ease, the lens). Until then no rules hand over a Mode 3, so neither ride is reached.
public sealed partial class DirectPart
{
    /// <summary>A Sky gun by hand (v034-sky): the layer's sight along the barrels; pitch between SteerNow.Least and 85 degrees.</summary>
    partial void SkyView(PlayContext c, PlayCamera hand, BattleData.SteerData st, float dt, Vector3 fwd, bool scope);
    /// <summary>The Thatch's first view (v034-thatch): from the spotter's slot along the barrels.</summary>
    partial void ThatchView(PlayContext c, PlayCamera hand, BattleData.SteerData st, float dt, Vector3 fwd, bool scope);
}
