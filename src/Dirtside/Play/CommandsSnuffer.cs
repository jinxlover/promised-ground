using System.Globalization;
using System.Numerics;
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
        // v0310-bugs-touched: the same as pictures, a missile for each one ready and a half-grown one for the next.
        if (ui is not Ui real || !real.HasIcon("mark.dart") || darts == 0 && now.Item3 == 0) return; var shown = Math.Min(darts, 12); var row = real.Reserve((shown + 1) * 18, 18); for (var i = 0; i < shown; i++) real.Icon("mark.dart", row.At + new Vector2(18 * i, 1), 16); if (now.Item3 > 0) real.Icon("mark.dart_grow", row.At + new Vector2(18 * shown, 1), 16);
    }

    // ---- v0310-bugs-touched (issue 112): the bug player's hand on his Rocket bugs.

    private readonly CraftView[] _craftSeen = new CraftView[64]; private Vector2 _craftAt;

    private bool SnufferInHand() { for (var i = 0; i < _nestNowN; i++) if (_nestNow[i].Snuffers > 0 && _chosen.Contains(_nestNow[i].Group)) return true; return false; }

    /// <summary>With a Rocket bug in hand, an aircraft under the mouse: a right click asks for that one first. Only those his bugs know of are in the list.</summary>
    private bool WantCraft(PlayContext c, Vector2 mouse)
    {
        if (_me != Side.Bugs || _eye == default || c.War is not { } w || !SnufferInHand()) return false; var n = w.CopyCraft(_craftSeen); var best = -1; var metre = _ui.X / MathF.Max(1, c.Camera.ViewWidthMetres); var reach = MathF.Max(20, 7 * metre); var least = reach * reach;
        for (var i = 0; i < n; i++)
        {
            ref readonly var a = ref _craftSeen[i]; if (a.Doing is CraftDoing.Falling or CraftDoing.Burning || !OnScreen(c, a, out var p)) continue; var d = Vector2.DistanceSquared(p, mouse); if (d < least) { least = d; best = i; _craftAt = p; }
        }
        if (best < 0) return false; _want = Want.Craft; _wantWhat = _craftSeen[best].Number; _wantAt = new(_craftSeen[best].X, _craftSeen[best].Z); _wantWords = BugUi.Word("hint.craft", "That one first"); return true;
    }

    private bool OnScreen(PlayContext c, in CraftView a, out Vector2 p)
    {
        p = default; var v = Vector4.Transform(c.Live.Place(a.X, a.Z, a.Y - c.Battle.Ground(a.X, a.Z)), _eye); if (v.W < 0.3f) return false; p = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui; return true;
    }

    /// <summary>The right click: every household in hand with a Rocket bug is told; nobody walks. How many were. Not through Give: that ends the household's patrol and drops
    /// its waiting orders. Online, c.Battle is the guest's RemoteWar, whose Give sends the order to the host.</summary>
    private int GiveCraft(PlayContext c, Vector2 at)
    {
        var n = 0; for (var i = 0; i < _nestNowN; i++) if (_nestNow[i].Snuffers > 0 && _chosen.Contains(_nestNow[i].Group)) { c.Battle.Give(new Order(OrderKind.Attack, _nestNow[i].Group, at.X, at.Y, What: _rWhat)); BugRefused(c); n++; } return n;
    }

    /// <summary>On the land: how far the missiles of each one in hand reach, and a ring round the aircraft under the mouse.</summary>
    private void SnufferRings(PlayContext c, IUi ui)
    {
        if (_me != Side.Bugs || _chosen.Count == 0 || !SnufferInHand()) return; var kind = SnufferPlay.Kind(c);
        if (kind >= 0 && SnufferPlay.Reach(c) is > 0 and var reach) foreach (ref readonly var b in c.Battle.Bodies) if (b.Kind == kind && b.Act != Act.Dead && _chosen.Contains(c.Battle.GroupOf(b.Id))) ui.DashedRing(Where(c, b), reach, BugCircles.LinkInk, 2, 96);
        if (_want != Want.Craft) return; const int sides = 24; var r = MathF.Max(20, 9 * _ui.X / MathF.Max(1, c.Camera.ViewWidthMetres)); for (var i = 0; i < sides; i++) { float a0 = i * MathF.Tau / sides, a1 = (i + 1) * MathF.Tau / sides; ui.Line2(_craftAt + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * r, _craftAt + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * r, Orange, 2); }
    }
}

/// <summary>v0.3.10 (v0310-bugs-touched): what the land, the maps and the hand ask about Rocket bugs.</summary>
internal static class SnufferPlay
{
    /// <summary>The Rocket bug's place in the battle's list of kinds, -1 none.</summary>
    public static int Kind(PlayContext c) { var kinds = c.Battle.Kinds; for (var k = 0; k < kinds.Count; k++) if (kinds[k].Name == "bug_snuffer") return k; return -1; }
    /// <summary>How far its missiles reach (tactics.json snuffer.reach), 0 not known.</summary>
    public static float Reach(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Snuffer.Reach : 0;
}
