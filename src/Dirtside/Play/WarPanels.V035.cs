using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.5 contract (wave 0), E:/Dirtside-data/v035-prep/contract.md: the building panel's hooks for tracks other than the file's owner, so no two tracks edit WarPanels.cs. Each is filled once,
// in the track's own file: v035-siege Play/WarPanels.Burning.cs, v035-orders Play/WarPanels.Recrew.cs, v035-raid Play/WarPanels.Study.cs. Empty: the panel is v0.3.4's.
public sealed partial class WarPanels
{
    /// <summary>v035-siege (C13): any building's panel, after its words: "Burning" while b.Alight.</summary>
    partial void BurningLine(IUi ui, in BuildingNow b);
    /// <summary>v035-orders (C11): a standing building's panel, after CrewRow: a silent Sky gun's or Gun nest's "Crew it again" button (OrderKind.Recrew).</summary>
    partial void RecrewRow(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k);
    /// <summary>v035-raid (C17): the ship's panel, first: "Study 2:10" while b.Study is above 0.</summary>
    partial void StudyLine(IUi ui, in BuildingNow b);
}
