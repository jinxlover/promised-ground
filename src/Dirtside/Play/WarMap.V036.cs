using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.6 contract (wave 0), E:/Dirtside-data/v036-prep/contract.md: the map's hooks for v036-borelook and v036-legs, so neither edits WarMap.cs. Each fills its own in its own file
// (Play/WarMap.Bores.cs, Play/WarMap.Legs.cs). Empty: the map is v0.3.5's.
public sealed partial class WarMap
{
    /// <summary>v036-borelook (D19): each bore (IWar.CopyBores, no fog, both sides): its line, moving head, ring and time left; on the big map its key line too. Called after CallRings.</summary>
    partial void BoreLines(PlayContext c, IUi ui, IWar war, float k);
    /// <summary>v036-legs (D20, D22): the legs of the meeting point of the building in hand (IWar.CopyLegs), a line through each to the final point. Called after BoreLines.</summary>
    partial void LegLines(PlayContext c, IUi ui, IWar war, float k);
}
