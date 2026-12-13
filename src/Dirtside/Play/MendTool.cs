using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.2 (v032-workers, G24): the Mend box, on Deconstruct's pattern (DeconstructTool.cs). With Engineers or a Construction Vehicle in hand the panel's Mend button opens it: drag a
// square on the ground and let go (a click: the square round the pointer, rts.mendClick), and every hurt building of ours whose middle is in it is mended by the teams in hand, nearest first, one after another (Shift held at let go: after
// what they do). Right click or Esc closes it. While open, an amber hammer on each building it would take and "Mend 5" (or "Nothing to mend") by the pointer. The guess is the
// client's own, from the buildings our side sees (the same test the rules make in MendBox), so nothing is asked of the host. Nothing here makes garbage in a frame.
public sealed class MendTool
{
    public enum Step : byte { Open, Closed, Given }
    private static readonly Vector4 Ink = new(0.95f, 0.66f, 0.18f, 0.95f);
    private const int Most = 512;
    private readonly Vector2[] _at = new Vector2[Most]; private readonly float[] _size = new float[Most]; private int _n;
    private Vector2? _from, _here; private int _said = -1; private string _words = Hint;
    private const string Hint = "Mend", Nothing = "Nothing to mend";

    /// <summary>The hurt buildings the square takes now (for the words after the let go).</summary>
    public int Count => _n;
    public void Open() { _from = null; _here = null; _n = 0; _said = -1; _words = Hint; }
    public void Close() { _from = null; _here = null; _n = 0; }

    /// <summary>One frame: Given when a square was let go (its corners, and Shift); Closed on right click or Esc with no square begun.</summary>
    public Step Update(PlayContext c, PlayInput input, out Vector2 from, out Vector2 to, out bool then)
    {
        from = to = default; then = false; if (c.War is null || c.BugsPlayed) { Close(); return Step.Closed; }
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (_from is not null) { _from = null; return Step.Open; } Close(); return Step.Closed; }
        var at = input.OverPanel ? null : c.Ground(input.Mouse); _here = at ?? (_from is not null ? _here : null);
        if (input.LeftPressed && at is { } a) { input.LeftPressed = false; _from = a; }
        if (_here is { } h) Guess(c, _from ?? h, h);
        if (input.LeftGone) _from = null; // v0.3.10: taken away, not let go
        if (_from is { } f && input.LeftReleased)
        {
            input.LeftReleased = false; (from, to) = Square(f, _here ?? f); then = input.Shift; _from = null; if (input.LeftDown) input.LeftDown = false; return Step.Given;
        }
        if (input.LeftDown) input.LeftDown = false; return Step.Open;
    }

    /// <summary>The square given from a press at a to the pointer at b: as dragged, or, dragged smaller than a click's square both ways, the click's square round a (rts.mendClick each way).</summary>
    private static (Vector2 Lo, Vector2 Hi) Square(Vector2 a, Vector2 b)
    {
        Vector2 lo = Vector2.Min(a, b), hi = Vector2.Max(a, b); var r = MathF.Max(0.5f, InterfaceData.Now.Rts.MendClick); var d = hi - lo;
        return d.X < 2 * r && d.Y < 2 * r ? (a - new Vector2(r, r), a + new Vector2(r, r)) : (lo, hi);
    }

    /// <summary>The rules' builders.hurt (a building under that share of its health is hurt), from the war's data; 0.98 when the data can't be read.</summary>
    private static float Hurt(PlayContext c) => c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Builders.Hurt : 0.98f;

    /// <summary>The buildings the square takes (Square): ours, standing, not a line, not marked to go, hurt (builders.hurt), the middle inside, the same test the rules make.</summary>
    private void Guess(PlayContext c, Vector2 a, Vector2 b)
    {
        _n = 0; if (c.Sight is not { } s) return; var (lo, hi) = Square(a, b); var square = _from is not null; var hurt = Hurt(c);
        foreach (ref readonly var x in s.Buildings)
        {
            if (_n == Most) break; if (x.Side != c.Me || x.Ruin || x.Doomed || x.Built < 1 || x.Long > 0 || x.HealthFull <= 0 || x.Health >= x.HealthFull * hurt || x.Kind >= s.Kinds.Count) continue;
            if (x.X < lo.X || x.X > hi.X || x.Z < lo.Y || x.Z > hi.Y) continue; var k = s.Kinds[x.Kind]; _at[_n] = new(x.X, x.Z); _size[_n++] = MathF.Max(1.5f, MathF.Min(MathF.Max(k.HalfWide, k.HalfDeep), 8));
        }
        var key = _n * 2 + (square ? 1 : 0); if (_said == key) return; _said = key; _words = _n > 0 ? "Mend " + _n.ToString(System.Globalization.CultureInfo.InvariantCulture) : square ? Nothing : Hint;
    }

    /// <summary>The square, an amber hammer on each building it takes, and the words.</summary>
    public void Draw(PlayContext c, IUi ui)
    {
        if (_here is not { } here) return; var a = _from ?? here;
        if (_from is not null) { var (lo, hi) = Square(a, here); ui.Line(lo, new(hi.X, lo.Y), Ink, 2.5f); ui.Line(new(hi.X, lo.Y), hi, Ink, 2.5f); ui.Line(hi, new(lo.X, hi.Y), Ink, 2.5f); ui.Line(new(lo.X, hi.Y), lo, Ink, 2.5f); }
        for (var i = 0; i < _n; i++) Hammer(ui, _at[i], _size[i]);
        c.Labels.Say(ui, "plan", here, 1.5f, Labels.Chosen, _words, Ink, 15);
    }

    /// <summary>A hammer laid on the ground over a building: a head across the top of a handle, as the badge's, its size from the building's.</summary>
    private static void Hammer(IUi ui, Vector2 at, float r)
    {
        var s = r * 0.6f; Vector2 P(float x, float y) => at + new Vector2(x, y) * s; var w = 2.5f;
        ui.Line(P(-0.55f, -0.7f), P(0.55f, -0.7f), Ink, w); ui.Line(P(-0.55f, -0.4f), P(0.55f, -0.4f), Ink, w); ui.Line(P(-0.55f, -0.7f), P(-0.55f, -0.4f), Ink, w); ui.Line(P(0.55f, -0.7f), P(0.55f, -0.4f), Ink, w);
        ui.Line(P(0, -0.4f), P(0, 0.8f), Ink, w); ui.Ring(at, r, Ink with { W = 0.5f }, 1.5f);
    }
}
