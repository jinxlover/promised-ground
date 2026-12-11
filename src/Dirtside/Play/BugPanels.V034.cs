using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.4 contract (wave 0), E:/Dirtside-data/v034-prep/contract.md. Owned by the contract: the bug player's place panel's hook for v034-hive (v034-hand owns BugPanels.cs). v034-hive
// implements PlaceLines034 in Play/BugPanelsV034.cs. Until then the call is dropped by the compiler.
public sealed partial class BugPanels
{
    /// <summary>A place's own lines after its buildings (v034-hive): "Warrens 3, room +750", its Cistern and Listening floor.</summary>
    partial void PlaceLines034(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p);
}
