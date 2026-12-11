namespace Dirtside.Sim.Battle;

// v034-garrison (B10, B23, B27): the Muster hall's line, the sections' jobs, Plating. Made by the v0.3.4 contract with the answers that change nothing (only a headquarters has a line, the
// make's own "at" is where it is made, Plating raises nothing); owned by v034-garrison from then on.
public sealed partial class BattleSim
{
    /// <summary>A building of this kind has a line of its own (the ship; v034-garrison: the Muster hall, the Quarters).</summary>
    private bool HasLine(BattleData.BuildingData d) => d.Does == Purpose.Headquarters;
    /// <summary>The make may be made at a building of this kind: its "at", or one of its "also".</summary>
    private static bool MakesAt(BattleData.MakeData m, BattleData.BuildingData d) => m.At == d.Name || m.Also is { } also && Array.IndexOf(also, d.Name) >= 0;
    /// <summary>Plating's share of health for every building of ours (1 until v034-garrison caches Raised(RaisesHealth)).</summary>
    private float Plated() => 1f;
}
