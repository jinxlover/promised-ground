using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3 (v033-ages, H02): the Hive's growths in the bug player's panels. The Great Comb's panel: "Growth 2 / 4", then the next work and the dead home it needs (or how far the one
// growing stands). A grown work's panel: how far it stands while it grows; it is never taken back (BugPanels.Building). The swarm panel: the growth. Words from data/bug_names.json.
public sealed partial class BugPanels
{
    private readonly AgesWords _growWords = new();

    partial void GrowthLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p)
    {
        if (_placesN == 0 || p.Building != _places[0].Building || w is not IBugWar bw) return; // the Great Comb only
        var s = bw.BugSummary; _growWords.Growth(w, s, true);
        ui.Text($"{Line("growth", "Growth")} {_growWords.GrowText}", Ui.Bone, 14); ui.Text(_growWords.GrowTip, s.GrowNext >= 0 && s.Growing < 0 && s.DeadHome < s.DeadNeed ? Ui.Dim : Ui.Bone, 13);
    }

    partial void WorkLines(PlayContext c, IUi ui, IWar w, in BuildingNow b, in BuildingInfo k)
    {
        if (k.Does != Purpose.Growth || b.Ruin || b.Built < 1) return; var g = AgesWords.GrowthOf(w, k.Number);
        if (g > 0) ui.Text($"{Line("growth", "Growth")} {g}", Ui.Bone, 14); // it stands: the growth it brought (its place in hive.json growths.rows)
    }

    partial void GrowthSwarm(PlayContext c, IUi ui, IWar w, in BugNow s)
    {
        _growWords.Growth(w, s, true); ui.Text($"{Line("growth", "Growth")} {_growWords.GrowText}    {_growWords.GrowTip}", Ui.Bone, 14);
    }
}
