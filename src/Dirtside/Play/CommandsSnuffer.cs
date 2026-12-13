using System.Globalization;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10, v0310-rocket-bug: the household panel's line for its Rocket bugs: how many, the darts ready on their backs, and the seconds until the next one is grown.
public sealed partial class Commands
{
    private (int, int, int) _snufferSaidFor = (-1, 0, 0); private string _snufferSaid = "";

    private void SnufferLine(IUi ui)
    {
        int many = 0, darts = 0; var next = 0f; for (var i = 0; i < _nestNowN; i++) { ref readonly var n = ref _nestNow[i]; if (n.Snuffers == 0 || !_chosen.Contains(n.Group)) continue; many += n.Snuffers; darts += n.Darts; if (n.NextDart > 0 && (next <= 0 || n.NextDart < next)) next = n.NextDart; }
        if (many == 0) return; var now = (many, darts, (int)MathF.Ceiling(next)); if (now != _snufferSaidFor)
        {
            _snufferSaidFor = now; var said = CultureInfo.InvariantCulture; _snufferSaid = $"{BugUi.Word("count.snuffers", "Snuffers")} {many.ToString(said)}, {BugUi.Word("count.stalks", "Stalks")} {darts.ToString(said)}{(now.Item3 > 0 ? $" ({now.Item3.ToString(said)} s)" : "")}"; // made once for each set
        }
        ui.Text(_snufferSaid, darts > 0 ? Ui.Bone : Ui.Dim, 14);
    }
}
