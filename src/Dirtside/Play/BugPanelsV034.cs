using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.4 (v034-hive, B06, B16, B26): the bug player's place panel, after its counts: "Warrens 3, room +750" (its housing warrens and the room they add), and its Cistern and Listening
// floor when it has them. Words from data/bug_names.json; the numbers from PlaceNow (they ride the wire, so the guest needs no data).
public sealed partial class BugPanels
{
    private string _warrenText = ""; private int _warrenN = -1, _warrenRoom = -1; private string _hasText = ""; private int _hasCistern = -2, _hasFeeler = -2;

    partial void PlaceLines034(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p)
    {
        if (p.Warrens > 0 || p.WarrenRoom > 0)
        {
            if (p.Warrens != _warrenN || p.WarrenRoom != _warrenRoom) { _warrenN = p.Warrens; _warrenRoom = p.WarrenRoom; _warrenText = $"{Line("warrens", "Warrens")} {p.Warrens}, {BugUi.Word("count.room", "room")} +{p.WarrenRoom}"; }
            ui.Text(_warrenText, Ui.Bone, 13);
        }
        if (p.Cistern < 0 && p.Feeler < 0) return;
        if (p.Cistern != _hasCistern || p.Feeler != _hasFeeler)
        {
            _hasCistern = p.Cistern; _hasFeeler = p.Feeler; _hasText = "";
            if (p.Cistern >= 0) _hasText = BugUi.Word("place.cistern", "Cistern"); if (p.Feeler >= 0) _hasText += (_hasText == "" ? "" : ", ") + BugUi.Word("place.floor", "Listening floor");
        }
        ui.Text(_hasText, Ui.Dim, 13);
    }
}
