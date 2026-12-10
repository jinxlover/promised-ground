using System.Globalization;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3 (v033-bomber, H08): the swarm panel's line for the bug player's flights: "Mourners 10" (the bugs' word; "Bomber bugs" behind it), when there are any. Its count is the able
// bodies of every household raised as a flight (GroupInfo.Flight), read from the groups the panel already copies for the war; the words are made once for each count.
public sealed partial class BugPanels
{
    private GroupInfo[] _flightGroups = [];
    private int _flightCount = -1; private string _flightLine = "";

    partial void FlightSwarm(PlayContext c, IUi ui, IWar w, in BugNow s)
    {
        if (_flightGroups.Length == 0) _flightGroups = new GroupInfo[2048];
        var n = w.CopyGroups(_flightGroups); var able = 0; for (var i = 0; i < n; i++) { ref readonly var g = ref _flightGroups[i]; if (g.Flight && g.Side == Side.Bugs && g.Kind == GroupKind.Household) able += g.Able; }
        if (able <= 0) return;
        if (able != _flightCount) { _flightCount = able; _flightLine = $"{BugUi.Word("count.mourners", "Mourners")} {able.ToString(CultureInfo.InvariantCulture)}"; }
        ui.Text(_flightLine, Ui.Bone, 14);
    }
}
