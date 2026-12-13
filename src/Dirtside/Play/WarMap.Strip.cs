using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-hand, issue 90; docs/v0310/20-aircraft-plan.md 4.7): the airstrips on both maps: the plate as a pale line on a dark rim, at its true width once that is more than the line's own; a piece with a hole red; what is
// ordered or worked on amber, thinner. The home end has a short bar across. The one in hand has a bone rim. On the big map its name, close up, and under the mouse what it can carry. Ours go with the layer Ours; the bug player
// sees the part his bugs saw, as they saw it, with the layer of the men.
public sealed partial class WarMap
{
    private StripBook? _book; private static readonly Vector4 Plate = new(0.80f, 0.78f, 0.70f, 1);

    private void StripLines(PlayContext c, IUi ui, IWar war, bool big, float k)
    {
        _book = StripBook.Of(c); if (!Shows(Bugs ? MapLayer.Bugs : MapLayer.Ours)) return; var look = InterfaceData.Now.Airstrip; var plate = StripBook.Numbers(c).Wide / _scale;
        foreach (ref readonly var s in _book.Strips(war))
        {
            Vector2 a = OnWindow(StripBook.Home(s)), b = OnWindow(StripBook.Far(s)); var n = StripBook.Pieces(s); var wide = MathF.Max(big ? look.BigMap : look.Map, plate); var chosen = s.Number == c.ChosenBuilding;
            Stroke(ui, a, b, chosen ? Bone : new Vector4(0, 0, 0, 0.85f), wide + (chosen ? 3.4f : 2.4f)); var from = 0; var was = Standing(s, 0);
            for (var p = 1; p <= n; p++)
            {
                var now = p < n ? Standing(s, p) : -1; if (now == was) continue; var ink = was == 2 ? Red : was == 1 ? Bugs ? Palette.Theirs : Plate : Amber; // runs of pieces that stand alike, in one stroke
                Stroke(ui, Vector2.Lerp(a, b, from / (float)n), Vector2.Lerp(a, b, p / (float)n), ink, was == 0 ? MathF.Max(1.2f, wide * 0.5f) : wide); (from, was) = (p, now);
            }
            var d = b - a; if (d.LengthSquared() < 1) continue; d = Vector2.Normalize(d); var side = new Vector2(-d.Y, d.X) * (wide / 2 + 2.5f * k); if (!Bugs) Stroke(ui, a - side, a + side, Plate, 1.6f * k); // which end is home is the men's own affair
            if (big && _scale < 6 && Inside(b, 40)) ui.TextAt(b + new Vector2(6, -8), StripName, Bugs ? Palette.Theirs : Bone, 12);
        }
    }
    private const string StripName = "Airstrip";

    /// <summary>How a piece stands: 2 a hole in it, 1 laid, 0 not yet.</summary>
    private static int Standing(in StripNow s, int piece) => (s.Broken >> piece & 1) != 0 ? 2 : (s.Laid >> piece & 1) != 0 ? 1 : 0;

    /// <summary>The words under the mouse on the big map, or null: no strip there.</summary>
    private string? StripWords(IWar war, Vector2 at)
    {
        if (_book is null || !Shows(Bugs ? MapLayer.Bugs : MapLayer.Ours)) return null; var reach = MathF.Max(18, 6 * _scale);
        foreach (ref readonly var s in _book.Strips(war)) { StripBook.From(s, at, out var metre, out var aside, out var length); if (metre < -reach || metre > length + reach || MathF.Abs(aside) > reach) continue; if (Bugs) return StripName; return s.State switch { StripState.Levelling => "Airstrip: levelling", StripState.Laying => "Airstrip: laying planks", StripState.Light => "Airstrip: light loads", StripState.Full => "Airstrip: full loads", _ => "Airstrip: cut" }; }
        return null;
    }
}
