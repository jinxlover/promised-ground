namespace Dirtside.Sim.Battle;

/// <summary>v0.1.1 (A6.5): the Listening Post's red dots. Each standing post of ours hears bugs within hive.json listen.hear metres (one dot a group) and colonies (a larger dot),
/// asked again every listen.every seconds. Nothing is heard without a post. C0 made this stub; the opening track (W1) fills it in.</summary>
public sealed partial class BattleSim
{
    /// <summary>The red dots heard now, for the small map (<see cref="ISimView.CopyHeard"/>). Stub: none yet.</summary>
    public int CopyHeard(Span<HeardDot> into) => 0;
}
