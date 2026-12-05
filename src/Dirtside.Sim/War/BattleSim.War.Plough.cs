namespace Dirtside.Sim.Battle;

// The Plough, the Engineers' digging machine (owner of this file: the builders track; plan J). The contracts step left the doors only.
public sealed partial class BattleSim
{
    /// <summary>Twice a second, one thread (from <see cref="StepRides"/>, for rides with Plough set): the Plough t and its crew q at work.</summary>
    private void Plough(int t, Squad q) { }

    /// <summary>A Plough is made at a headquarters (from StepLine, <see cref="Made.Plough"/>): raise it beside it.</summary>
    private void RaisePlough(Structure from) { }
}
