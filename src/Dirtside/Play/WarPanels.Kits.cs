using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-orbit, G01): a weapon drop's panel: the kits still in the rack, a row each (its picture, "Machine gun 2"), or "Empty". Squads beside it are fitted by themselves.
public sealed partial class WarPanels
{
    private readonly KitLeftNow[] _kitsLeft = new KitLeftNow[16]; private readonly KitInfo[] _kitKinds = new KitInfo[32];
    private readonly Dictionary<int, string> _kitRows = [], _kitPictures = [];
    private const float KitPic = 22;
    private const string RackEmpty = "Empty";

    partial void KitRows(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (k.Does != Purpose.KitCrate || c.War is not { } war) return; var n = war.CopyCrateKits(b.Number, _kitsLeft);
        if (n == 0) { ui.Text(RackEmpty, Ui.Dim, 14); return; } var kinds = war.CopyKits(_kitKinds);
        for (var i = 0; i < n; i++)
        {
            var kit = _kitsLeft[i]; var key = kit.Kit * 1000 + Math.Clamp(kit.Left, 0, 999);
            if (!_kitRows.TryGetValue(key, out var row)) { var shown = ""; for (var j = 0; j < kinds; j++) if (_kitKinds[j].Number == kit.Kit) shown = _kitKinds[j].Shown; row = $"{(shown == "" ? "Kit" : shown)} {kit.Left}"; if (shown != "") _kitRows[key] = row; }
            if (!_kitPictures.TryGetValue(kit.Kit, out var picture)) { picture = ""; for (var j = 0; j < kinds; j++) if (_kitKinds[j].Number == kit.Kit) picture = CostCard.KitPicture(_kitKinds[j].Name); if (picture != "") _kitPictures[kit.Kit] = picture; } // kept once known (an online guest's kit list may come a moment later)
            if (ui is Ui u && picture != "" && u.HasIcon(picture)) { var spot = u.Reserve(KitPic, KitPic); u.Icon(picture, spot.At, KitPic); ui.SameLine(); } // the kit's picture, then its name and the sets left
            ui.Text(row, Ui.Bone, 14);
        }
    }
}
