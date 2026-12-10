using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-orbit, G01): a weapon drop's panel: the kits still in the rack, a row each ("Machine gun 2"), or "Empty". Squads beside it are fitted by themselves.
public sealed partial class WarPanels
{
    private readonly KitLeftNow[] _kitsLeft = new KitLeftNow[16]; private readonly KitInfo[] _kitKinds = new KitInfo[32];
    private readonly Dictionary<int, string> _kitRows = [];
    private const string RackEmpty = "Empty";

    partial void KitRows(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (k.Does != Purpose.KitCrate || c.War is not { } war) return; var n = war.CopyCrateKits(b.Number, _kitsLeft);
        if (n == 0) { ui.Text(RackEmpty, Ui.Dim, 14); return; } var kinds = war.CopyKits(_kitKinds);
        for (var i = 0; i < n; i++)
        {
            var kit = _kitsLeft[i]; var key = kit.Kit * 1000 + Math.Clamp(kit.Left, 0, 999);
            if (!_kitRows.TryGetValue(key, out var row)) { var shown = "Kit"; for (var j = 0; j < kinds; j++) if (_kitKinds[j].Number == kit.Kit) shown = _kitKinds[j].Shown; _kitRows[key] = row = $"{shown} {kit.Left}"; }
            ui.Text(row, Ui.Bone, 14);
        }
    }
}
