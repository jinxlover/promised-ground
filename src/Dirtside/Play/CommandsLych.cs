using System.Globalization;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.3, v033-pit (H06): the household panel's two Lych buttons (the cells are the contract's, in CommandPanel.cs; the hooks in CommandsV033.cs).
// "Grow a Lych" gives OrderKind.Lych (the contract's PressCell case). "Lie in wait" arms the bug player's hand (BugHands.Hand.Pit): the next left click on the ground sends the nearest
// free Lych of the first chosen household to lie under it. Under the buttons: the household's Lychs (those under ground with them) and what one more costs. No keys.
public sealed partial class Commands
{
    private readonly NestNow[] _lychNests = new NestNow[2048]; private int _lychNestsN; private float _lychAt = -9; private readonly CostCard.Stock _lychStock = new();
    private static readonly Dictionary<(int, int), string> _lychWords = [];

    partial void PitArm(PlayContext c) => BugHands.ArmPit(c, _chosen);

    partial void PitLit(string name, ref bool lit) { if (name == "order.pit" && BugHands.ArmedNow == BugHands.Hand.Pit) lit = true; }

    partial void LychLine(PlayContext c, IUi ui, IBugWar b, IWar w)
    {
        if (b.LychCost.Equals(default(Cost))) return; // no Lychs in this war's data
        if (_now - _lychAt > 0.5f || _now < _lychAt) { _lychAt = _now; _lychNestsN = b.CopyNests(_lychNests); } _lychStock.Refresh(w, Side.Bugs);
        int lychs = 0, below = 0; for (var i = 0; i < _lychNestsN; i++) if (_chosen.Contains(_lychNests[i].Group)) { lychs += _lychNests[i].Lychs; below += _lychNests[i].LychsBelow; }
        ui.Text(Lychs(lychs, below), lychs > 0 ? Ui.Bone : Ui.Dim, 14); ui.SameLine(); ui.Price(b.LychCost, 14, _lychStock.Have);
    }

    /// <summary>"Lychs 3, 1 below" (the bugs' words), made once for each pair.</summary>
    private static string Lychs(int with, int below)
    {
        lock (_lychWords)
        {
            if (_lychWords.TryGetValue((with, below), out var s)) return s; var word = BugUi.Word("count.lychs", "Lychs"); var n = with.ToString(CultureInfo.InvariantCulture);
            return _lychWords[(with, below)] = below > 0 ? $"{word} {n}, {below.ToString(CultureInfo.InvariantCulture)} {BugUi.Word("count.below", "below")}" : $"{word} {n}";
        }
    }
}
