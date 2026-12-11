using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.5 (v035-siege, C13): the building panel's "Burning" line (the contract's hook, Play/WarPanels.V035.cs). Owned by v035-siege.
public sealed partial class WarPanels
{
    /// <summary>Any building's panel, after its words: "Burning", red, while it burns (BuildingNow.Alight). Engineers and labourers near it beat it out by themselves.</summary>
    partial void BurningLine(IUi ui, in BuildingNow b) { if (b.Alight && !b.Ruin) ui.Text("Burning", Red, 14); }
}
