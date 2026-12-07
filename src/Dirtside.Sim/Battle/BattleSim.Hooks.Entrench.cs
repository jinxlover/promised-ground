namespace Dirtside.Sim.Battle;

// v0.1.2 (C0 hook). OWNER: the entrench track (W2): stances. The call site is laid once in Move.cs; the entrench track fills the body here. Today it changes nothing.
public sealed partial class BattleSim
{
    /// <summary>The share of his pace a man keeps in the stance his squad was set to (Squad.Stance: crouched or prone, on a one-click move; otherwise he stands up and runs).
    /// 1: as today. Called from <see cref="Move"/> each tick for each moving body, from the movers' threads: reads only.</summary>
    private float StancePace(int i) => 1;
}
