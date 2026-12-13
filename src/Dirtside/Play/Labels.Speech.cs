using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// v0.3.10 (comments-bubble; docs/v0310/21-comments-plan.md 3): a man's words in a small dark pill over his head. Placed after every label, in what room is left: nothing ever moves for a
// comment, and with no room he says nothing. Who speaks, what, and how often is not decided here (the talk track).
//
// Each frame that comments can show, in a part's Draw: Listen once; Tell for each man already speaking (where his head is now; not told: his words go at once); Mate for heads near a man
// about to speak; Offer, the most important first. The first offered who finds room speaks; Spoke says who, in the next frame. A frame without Listen: no bubbles, and nothing is kept.
public sealed partial class Labels
{
    /// <summary>Who speaks when nobody does. A man is named by his Born, never his Id; what is not a man by a number below 0.</summary>
    public const int Nobody = int.MinValue;
    /// <summary>A label at least this important is about what the mouse rests on (the hover's words over a man, the Thoughts).</summary>
    private const int Pointed = Chosen + 10;
    private const int Places = 3;
    /// <summary>The hover's words start a little higher than his head (HoverLabel: 2.3 m, where the last step put him): so much further off they are still his.</summary>
    private const float HoverMetres = 0.5f;

    /// <summary>Place: over him, up and left, up and right; chosen once. Age: seconds shown, of Life. Leaves: it lost its place and fades, Left from 1 to 0. Dim: less under the mouse.</summary>
    private struct Bubble { public int Who, Told, Place; public Vector2 Head; public string Text; public float Life, Age, Left, Dim; public bool Leaves; public Vector4 Box; }
    private readonly record struct Wish(int Who, Vector2 Head, string Text, float Seconds, int Instead);

    private readonly Bubble[] _bubbles = new Bubble[16]; private int _bubblesN; private readonly Wish[] _wishes = new Wish[32]; private int _wishesN;
    private readonly List<Vector4> _hush = new(256), _mates = new(64);
    private BattleData.CommentsLook? _look; private int _heard = -9; private float _share, _dt; private bool _held;

    /// <summary>Comments can show now: only then are the places kept that nothing but a comment looks at.</summary>
    public bool Hearing => _heard >= _frame - 1;
    /// <summary>Who of those offered in the last frame found room; Nobody: nobody did.</summary>
    public int Spoke { get; private set; } = Nobody;
    /// <summary>How many speak now, without those that lost their place and fade.</summary>
    public int Speaking { get { var n = 0; for (var i = 0; i < _bubblesN; i++) if (!_bubbles[i].Leaves) n++; return n; } }

    /// <summary>First, once a frame. share: how much the zoom shows (look.Share), 0: none. dt: seconds by the clock on the wall. held: the battle is paused, so what shows stays.</summary>
    public void Listen(BattleData.CommentsLook look, float share, float dt, bool held)
    {
        if (!(share > 0)) return; _look = look; _share = MathF.Min(share, 1); _dt = Math.Clamp(dt, 0, 0.1f); _held = held; _heard = _frame;
    }

    /// <summary>He still speaks, and his head is here now (on the window, in points; where he is drawn). False: his words are over or fading.</summary>
    public bool Tell(int who, Vector2 head)
    {
        for (var i = 0; i < _bubblesN; i++) { ref var b = ref _bubbles[i]; if (b.Who != who) continue; b.Head = head; b.Told = _frame; return !b.Leaves; }
        return false;
    }

    /// <summary>He would say this. The first offered who finds room does; the rest are forgotten. seconds: how long it shows (look.Shows). instead: whose words give way to it, if it finds room.</summary>
    public void Offer(int who, Vector2 head, string text, float seconds, int instead = Nobody)
    {
        if (_heard == _frame && _wishesN < _wishes.Length && text != "" && seconds > 0) _wishes[_wishesN++] = new(who, head, text, seconds, instead);
    }

    /// <summary>No comment here in this frame: a ring at a man's feet, a man who is down, a medic at work. Labels don't look at it.</summary>
    public void Hush(Vector2 at, Vector2 size) { if (Hearing) _hush.Add(new Vector4(at, at.X + size.X, at.Y + size.Y)); }
    /// <summary>No comment round the sight of a man or a gun driven by hand.</summary>
    public void Sight(Vector2 mid) { if (Hearing && InterfaceData.Now.Speech.Sight is { Length: >= 2 } s) Hush(mid - new Vector2(s[0], s[1]) / 2, new Vector2(s[0], s[1])); }
    /// <summary>The head of a man near one who is offered: a new comment looks for a place clear of it first.</summary>
    public void Mate(Vector2 at, Vector2 size) { if (Hearing) _mates.Add(new Vector4(at, at.X + size.X, at.Y + size.Y)); }

    private void Silence() { Array.Clear(_bubbles, 0, _bubblesN); _bubblesN = 0; Forget(); Spoke = Nobody; }
    private void Forget() { Array.Clear(_wishes, 0, _wishesN); _wishesN = 0; _hush.Clear(); _mates.Clear(); }

    /// <summary>Once a frame, after the labels are placed and drawn (<see cref="Draw"/>).</summary>
    private void Speak(Ui ui, Vector2 mouse)
    {
        if (_heard != _frame || _look is not { } look) { Silence(); return; }
        var s = InterfaceData.Now.Speech; var reach = look.Reach + HoverMetres * ui.Size.X / MathF.Max(1, ui.ViewWidth); Spoke = Nobody; var pointed = new Vector2(float.NaN); foreach (var o in _now) if (o.Placed && o.Weight >= Pointed) { pointed = o.At; break; }
        // The man under the mouse: the hover says more than he does.
        var under = -1; var least = reach * reach; for (var i = 0; i < _bubblesN; i++) if (_bubbles[i].Told == _frame && Vector2.DistanceSquared(_bubbles[i].Head, pointed) is var d && d < least) { least = d; under = i; }

        // Those who speak already, the oldest first: each stays by his man, or fades when something stands where it is.
        var n = 0;
        for (var i = 0; i < _bubblesN; i++)
        {
            var b = _bubbles[i]; if (b.Told != _frame || i == under || !On(ui, b.Head)) continue; if (!_held) b.Age += _dt; if (b.Age >= b.Life) continue;
            b.Box = BoxOf(ui, b.Text, b.Head, b.Place, look, s); var tail = TailOf(b.Box, b.Head, s); if (!b.Leaves && (Off(ui, b.Box) || Full(b.Box) || Full(tail))) { b.Leaves = true; b.Left = 1; }
            if (b.Leaves) { b.Left -= _dt / MathF.Max(0.01f, look.FadeOut / 2); if (b.Left <= 0) continue; } else { _taken.Add(b.Box); _taken.Add(tail); }
            var want = Holds(b.Box, mouse) ? s.Under : 1; var step = _dt / MathF.Max(0.01f, look.FadeIn); b.Dim += Math.Clamp(want - b.Dim, -step, step); _bubbles[n++] = b;
        }
        Array.Clear(_bubbles, n, _bubblesN - n); _bubblesN = n;

        for (var i = 0; i < _wishesN && Spoke == Nobody && !_held && _bubblesN < _bubbles.Length; i++)
        {
            ref readonly var w = ref _wishes[i]; if (Speaks(w.Who) || !On(ui, w.Head) || Vector2.DistanceSquared(w.Head, pointed) < reach * reach) continue;
            // Clear of heads first; if there is no such place, a mate's head may be hidden for these seconds.
            for (var t = 0; t < (_mates.Count > 0 ? 2 : 1) * Places; t++)
            {
                var box = BoxOf(ui, w.Text, w.Head, t % Places, look, s); var room = new Vector4(box.X - s.Clear, box.Y - s.Clear, box.Z + s.Clear, box.W + s.Clear);
                var tail = TailOf(box, w.Head, s); if (Off(ui, box) || Full(room) || Full(tail) || Fading(room) || t < Places && Over(_mates, box)) continue;
                for (var k = 0; k < _bubblesN; k++) if (_bubbles[k].Who == w.Instead && !_bubbles[k].Leaves) { _bubbles[k].Leaves = true; _bubbles[k].Left = 1; }
                _bubbles[_bubblesN++] = new Bubble { Who = w.Who, Told = _frame, Place = t % Places, Head = w.Head, Text = w.Text, Life = w.Seconds, Left = 1, Dim = Holds(box, mouse) ? s.Under : 1, Box = box }; _taken.Add(box); _taken.Add(tail); Spoke = w.Who; break;
            }
        }
        for (var i = 0; i < _bubblesN; i++) Pill(ui, _bubbles[i], look, s); Forget();
    }

    private void Pill(Ui ui, in Bubble b, BattleData.CommentsLook look, SpeechLook s)
    {
        var a = _share * b.Left * b.Dim * (look.FadeIn > 0 ? MathF.Min(1, b.Age / look.FadeIn) : 1) * (look.FadeOut > 0 ? MathF.Min(1, (b.Life - b.Age) / look.FadeOut) : 1); if (a <= 0) return;
        var corner = new Vector2(b.Box.X, b.Box.Y); var size = new Vector2(b.Box.Z - b.Box.X, b.Box.W - b.Box.Y); var glass = Plate with { W = Plate.W * a }; ui.Box(corner, size, glass, size.Y / 2);
        var root = RootOf(b.Box, b.Head); ui.Line2(new Vector2(root - s.TailWide / 2, b.Box.W), b.Head, glass, s.TailLine); ui.Line2(new Vector2(root + s.TailWide / 2, b.Box.W), b.Head, glass, s.TailLine); // the tail: two short strokes to his head
        ui.TextAt(corner + new Vector2((size.X - ui.Measure(b.Text, look.Size)) / 2, (size.Y - look.Size * 1.2f) / 2), b.Text, new Vector4(0.92f, 0.92f, 0.9f, a), look.Size);
    }

    /// <summary>Where his words stand, never further from his head than look.reach. place 0: over him, 1: up and left, 2: up and right.</summary>
    private static Vector4 BoxOf(Ui ui, string text, Vector2 head, int place, BattleData.CommentsLook look, SpeechLook s)
    {
        var wide = MathF.Max(s.Least, ui.Measure(text, look.Size) + 2 * s.Pad); var high = look.Size * s.Tall; var aside = look.Reach * Math.Clamp(s.Aside, 0, 0.7f);
        var at = place switch { 1 => head + new Vector2(-aside - wide, -aside - high), 2 => head + new Vector2(aside, -aside - high), _ => head + new Vector2(-wide / 2, -look.Reach * Math.Clamp(s.Tail, 0, 1) - high) }; return new Vector4(at, at.X + wide, at.Y + high);
    }

    /// <summary>Where along the pill's lower edge the tail begins: over his head, or as near as the round end allows.</summary>
    private static float RootOf(in Vector4 box, Vector2 head) { var end = (box.W - box.Y) / 2; return Math.Clamp(head.X, box.X + end, MathF.Max(box.X + end, box.Z - end)); }
    private static Vector4 TailOf(in Vector4 box, Vector2 head, SpeechLook s) { var root = RootOf(box, head); return new(MathF.Min(root - s.TailWide / 2, head.X), box.W, MathF.Max(root + s.TailWide / 2, head.X), head.Y); }

    private bool Speaks(int who) { for (var i = 0; i < _bubblesN; i++) if (_bubbles[i].Who == who) return true; return false; }
    /// <summary>A panel, words, a label, a ring, a man who may not be covered, or another comment stands there.</summary>
    private bool Full(in Vector4 box) => Over(_shut, box) || Over(_taken, box) || Over(_hush, box);
    private bool Fading(in Vector4 b) { for (var i = 0; i < _bubblesN; i++) { ref readonly var o = ref _bubbles[i]; if (o.Leaves && b.X < o.Box.Z && b.Z > o.Box.X && b.Y < o.Box.W && b.W > o.Box.Y) return true; } return false; }
    private static bool On(Ui ui, Vector2 at) => at.X >= 0 && at.Y >= 0 && at.X <= ui.Size.X && at.Y <= ui.Size.Y;
    private static bool Off(Ui ui, in Vector4 b) => !(b.X >= 2 && b.Y >= 2 && b.Z <= ui.Size.X - 2 && b.W <= ui.Size.Y - 2);
    private static bool Holds(in Vector4 b, Vector2 at) => at.X >= b.X && at.Y >= b.Y && at.X <= b.Z && at.Y <= b.W;
}
