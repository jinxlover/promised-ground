using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.5): a hangar in hand. The rules move it to the nearest piece and side of a strip and answer with the spot (BuildGuess.Snap...), also when they say no;
// the ghost stands there (WarBar.FreeGhost). Here: its words (the seconds an aircraft rolls from it to the home end; what is in the way, by name), and the outline of its apron and of the lane to the home end.
public sealed partial class WarBar
{
    /// <summary>After Words: the first line names what is in the way; the second, when it can stand there, how far the home end is.</summary>
    private void HangarWords(PlayContext c, in BuildingInfo k)
    {
        if (!_guess.Can) { Say1(StripTool.InTheWay(c, _war!, _guess.Why ?? "", _guess.Blocker)); return; }
        if (_guess.Snapped && StripBook.Of(c).Beside(c, _war!, new Vector2(_guess.SnapX, _guess.SnapZ), out _, out var metre, out _)) { _say3 = _say2; _say2 = StripBook.HomeWords(metre / StripBook.Taxi(c)); }
    }

    /// <summary>Its apron, and the lane from the home end to it, on the finished ground: what will be levelled with it.</summary>
    private void HangarLot(PlayContext c, IUi ui, Vector4 ink)
    {
        if (!_guess.Snapped || !StripBook.Of(c).Beside(c, _war!, new Vector2(_guess.SnapX, _guess.SnapZ), out var s, out var metre, out var side)) return; var length = StripBook.Long(s); if (length < 1) return; ink = ink with { W = InterfaceData.Now.Hangar.Lot }; var wide = MathF.Max(1, InterfaceData.Now.Airstrip.Line);
        var d = StripBook.HangarNumbers(c); var home = StripBook.Home(s); var dir = (StripBook.Far(s) - home) / length; var right = new Vector2(dir.Y, -dir.X) * side; var piece = MathF.Max(1, s.PieceLong); var m0 = MathF.Floor(metre / piece) * piece; var m1 = MathF.Min(length, m0 + piece); var edge = StripBook.Numbers(c).Level / 2; var lane = edge + d.Lane; var apron = lane + d.Apron; var (low, rise) = (s.Height, (s.ToHeight - s.Height) / length);
        Side(0, edge, 0, lane); Side(0, lane, m0, lane); Side(m0, lane, m0, apron); Side(m1, edge, m1, apron); Side(0, edge, m1, edge);
        void Side(float ma, float oa, float mb, float ob) => StripTool.Stroke(c, ui, home + dir * ma + right * oa, low + rise * ma, home + dir * mb + right * ob, low + rise * mb, ink, wide);
    }
}
