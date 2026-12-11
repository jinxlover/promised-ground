using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.6 contract (wave 0), E:/Dirtside-data/v036-prep/contract.md: the building panel's hook for v036-borelook, so no two tracks edit WarPanels.cs for it. Filled once, in
// Play/WarPanels.Bore.cs (v036-borelook). Empty: the panel is v0.3.5's.
public sealed partial class WarPanels
{
    /// <summary>v036-borelook (D19): a standing building's panel, after Crew it again: a Bore rig of ours: the Bore button and its lines ("Boring 2:31", "Cut", "Ready in 8:10", "Ready").</summary>
    partial void BoreRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
}
