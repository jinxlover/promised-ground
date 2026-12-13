using System.Numerics;
using Dirtside.Sim;

// v0.3.10 (v0310-picture, issue 89): the one place where the crews' seats (AirPart.Crew.cs) meet the flyers' bodies (Crowd/CrowdCrews.cs, v0310-art-crew). Dirtside.csproj leaves this file out as long as that one isn't there;
// with both, the crews are drawn and the panes are left out near. Without the flyers' model the panes stay in.
namespace Dirtside.Crowd
{
    public sealed partial class CrowdPart
    {
        /// <summary>The flyers' model is loaded: Aboard draws somebody.</summary>
        public bool HasFlyers => _flyerKind >= 0;
    }
}

namespace Dirtside.Flight
{
    public sealed partial class AirPart
    {
        static partial void Flyers(ref bool there) => there = Crowd.CrowdPart.Current is { HasFlyers: true };
        partial void Man(Act act, Vector3 at, Quaternion turn, Vector3 was, Quaternion turnWas, int who) => Crowd.CrowdPart.Current?.Aboard(act, at, turn, was, turnWas, who);
    }
}
