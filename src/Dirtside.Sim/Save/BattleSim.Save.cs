using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

// Saving needs nothing here but the way the war began: src/Dirtside.Sim/Save finds the rest by itself. docs/SAVING.md.
public sealed partial class BattleSim
{
    /// <summary>What this war was made from; null: a battle.</summary>
    internal WarSetup? Started => _w?.Setup;
    /// <summary>The first places where two wars differ, in anything that is saved. For tests and for hunting.</summary>
    public List<string> DiffersFrom(BattleSim other, int most = 20) => SavedState.Differences(this, other, most);
}
