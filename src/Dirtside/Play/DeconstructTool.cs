using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// Build 5 (item 11; place-rules W3): smart Deconstruct, as Factorio's deconstruction planner. The tool the build bar's Deconstruct button, the command panel's and U open.
// Drag a square and let go: WHERE THE DRAG STARTS DECIDES (the owner). Started on a wreck only wrecks go;
// on one of our buildings only that kind (on a trench, only trench lines); on empty ground everything of ours in the square, never the ship. A click marks the one thing under it.
// Started on something already marked, the square takes the marks off. The rules answer what would go (IWar.GuessDeconstruct): the same walk the order makes, so the red square,
// the red crosses and the words never say one thing while the rules do another. Workers then take it down. What is marked shows a red cross until it is gone, tool open or not.
// STAND-IN look: red lines on the ground. Nothing here makes garbage in a frame: buffers made once, words remade only when what they say changes.
public sealed class DeconstructTool
{
    private static readonly Vector4 Red = new(0.95f, 0.10f, 0.05f, 1), Keep = new(0.55f, 0.85f, 1f, 1), Doomed = new(0.95f, 0.12f, 0.06f, 0.85f);
    private const int Most = 512;
    private readonly Vector2[] _at = new Vector2[Most]; private readonly Vector3[] _doomed = new Vector3[4096];
    private Vector2? _from, _here; private DeconstructGuess _guess; private Vector4 _key = new(float.NaN); private float _askedAt = -9, _now;
    private string _words = Hint; private string? _no; private (int N, string What, bool Un) _said = (-1, "", false);
    private const string Hint = "Deconstruct"; // v0.1.1 (owner, tutorial note 23): the name is enough

    /// <summary>The drag is on now.</summary>
    public bool Dragging => _from is not null;
    /// <summary>v0.1.2 (ui-build W4): the box of the last marks given, for Ctrl+Z (the build bar takes it and clears it); null: none since.</summary>
    public (Vector2 From, Vector2 To)? Given { get; set; }
    /// <summary>For tests: what the last answer of the rules was.</summary>
    public DeconstructGuess Guess => _guess;

    /// <summary>One frame of the tool. False: it ends (right click or Esc with no square begun).</summary>
    public bool Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; if (c.War is not { } war || c.BugsPlayed) return false; // v0.2.1: the humans' tool
        if (input.Take("Escape") || input.RightPressed && !input.OverPanel) { input.RightPressed = false; if (_from is not null) { _from = null; return true; } _here = null; return false; }
        var at = input.OverPanel ? null : c.Ground(input.Mouse); _here = at ?? (_from is not null ? _here : null);
        if (input.LeftPressed && at is { } a) { input.LeftPressed = false; _from = a; }
        if (input.LeftGone) _from = null; // v0.3.10: taken away, not let go: nothing comes down
        if (_from is { } f && input.LeftReleased)
        {
            input.LeftReleased = false; _from = null; var to = _here ?? f; c.Battle.Give(new Order(OrderKind.Deconstruct, -1, f.X, f.Y, to.X, to.Y)); c.Deeds.Did("deconstruct"); if (!_guess.Unmark) Given = (f, to); _key = new(float.NaN); // let go over the bar: the square as last seen
        }
        if (input.LeftDown) input.LeftDown = false;
        if (_here is { } h) { Ask(war, _from ?? h, h); _no = _guess.Count == 0 ? StripBook.Refuses(c, _from ?? h) : null; } // v0.3.10 (v0310-hand): a strip with a hangar beside it
        return true;
    }

    /// <summary>Asks the rules what the square would do, when it moved half a metre, at most eight times a second.</summary>
    private void Ask(IWar war, Vector2 a, Vector2 b)
    {
        var key = new Vector4(MathF.Round(a.X * 2), MathF.Round(a.Y * 2), MathF.Round(b.X * 2), MathF.Round(b.Y * 2)); if (key == _key || _now - _askedAt < 0.125f) return; _key = key; _askedAt = _now;
        _guess = war.GuessDeconstruct(a.X, a.Y, b.X, b.Y, _at);
        if (_said.N == _guess.Count && _said.What == _guess.What && _said.Un == _guess.Unmark) return; _said = (_guess.Count, _guess.What ?? "", _guess.Unmark);
        _words = _guess.Count == 0 ? Hint : _guess.Unmark ? $"Keep {_guess.Count} {_guess.What}" : $"Deconstruct {_guess.Count} {_guess.What}"; // v0.1.1: no explaining (bug holes are filled by Engineers, not taken down by workers)
    }

    /// <summary>The square, a red cross on everything it would take, and the words.</summary>
    public void Draw(PlayContext c, IUi ui)
    {
        if (_here is not { } here) return; var a = _from ?? here; var ink = _guess.Unmark ? Keep : Red;
        if (_from is not null) { Vector2 lo = Vector2.Min(a, here), hi = Vector2.Max(a, here); ui.Line(lo, new(hi.X, lo.Y), ink, 2.5f); ui.Line(new(hi.X, lo.Y), hi, ink, 2.5f); ui.Line(hi, new(lo.X, hi.Y), ink, 2.5f); ui.Line(new(lo.X, hi.Y), lo, ink, 2.5f); }
        var n = Math.Min(_guess.Count, Most); for (var i = 0; i < n; i++) Cross(ui, _at[i], 1.2f, ink with { W = 0.8f }, 2);
        c.Labels.Say(ui, "plan", here, 1.5f, Labels.Chosen, _no ?? _words, ink with { Y = ink.Y * 0.5f + 0.2f, Z = ink.Z * 0.5f + 0.2f }, 15);
    }

    /// <summary>A red cross on everything marked for Deconstruct (STAND-IN for the picture's own doomed look), tool open or not. From far away: none.</summary>
    public void Marks(PlayContext c, IUi ui)
    {
        if (c.War is not { } war || c.BugsPlayed || c.Camera.ViewWidthMetres > 900) return; var n = war.CopyDoomed(_doomed);
        for (var i = 0; i < n; i++) { var d = _doomed[i]; Cross(ui, new Vector2(d.X, d.Y), Math.Clamp(d.Z, 0.8f, 10), Doomed, 2.5f); }
    }

    private static void Cross(IUi ui, Vector2 at, float r, Vector4 ink, float width) { ui.Line(at + new Vector2(-r, -r), at + new Vector2(r, r), ink, width); ui.Line(at + new Vector2(-r, r), at + new Vector2(r, -r), ink, width); }
}
