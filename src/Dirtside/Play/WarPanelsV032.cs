using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 contract (wave 0), E:/Dirtside-data/v032-prep/contract.md section 7. Owned by the contract; each track fills its hook in its own file.
public sealed partial class WarPanels
{
    /// <summary>v032-workers (G02): a standing crewed building of ours: "Labourers 3 of 5" with − and + (the track also takes the crew off the Health line).</summary>
    partial void CrewRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
    /// <summary>v032-field (G15): a finished trench line or bunker of ours: the "Fall back here" switch.</summary>
    partial void FlagRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
    /// <summary>v032-orbit (G01): a weapon drop: its kits left ("Machine gun 2"), "Empty" when done.</summary>
    partial void KitRows(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
    /// <summary>v032-field (G15, G19): a standing supply depot or crate (Holder), before its store: "Running short" or "No ammunition", and for a depot the "Fall back here" switch.</summary>
    partial void DepotRows(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
}
