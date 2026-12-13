using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.10 (v0310-picture, issue 89; docs/v0310/20-aircraft-plan.md 6.7): what the person playing the bugs sees of our aircraft beside the aircraft themselves.
// - An arrow at the window's edge for each one his bugs see or feel that isn't in the view: its picture and a point toward it. Those that would lie on each other are one, with their number. It keeps clear of panels and
//   signs: it stands further in where something is in its way. Their points on both maps are in WarMap.Craft.cs.
// - A thin orange edge round the sign of a household with one of its own under a line that is being bombed, as soon as he is shown that line.
// He is told only what the rules give his side (IWar.CopyCraft, CopyCalls). Nothing is made in a frame.
public sealed partial class WarMarks
{
    private struct Pointer { public Vector2 At, Way; public CraftKind Kind; public float Off; public int Many; }
    private readonly Pointer[] _pointers = new Pointer[16]; private readonly CallNow[] _overhead = new CallNow[16]; private bool[] _under = new bool[256];
    private static readonly Vector4 LineInk = new(1f, 0.45f, 0.12f, 0.95f);
    /// <summary>Points: from its middle to the sides of its plate; how far from the window's edge its middle stands; how far apart two must stand.</summary>
    private const float PlateHalf = 13, FromEdge = 34, Between = 46;

    /// <summary>Which of his households have somebody under a line. After Men, which makes room for every group.</summary>
    private void UnderLines(PlayContext c, IWar war)
    {
        if (_under.Length < _gn.Length) _under = new bool[_gn.Length]; else Array.Clear(_under); if (c.Me != Side.Bugs) return; var n = war.CopyCalls(_overhead); var lines = 0;
        for (var i = 0; i < n; i++) { ref readonly var l = ref _overhead[i]; if (CallMarks.Line(l.Kind) && l.Stage != CallStage.Off && !(l.Stage == CallStage.Landing && l.Until <= 0)) _overhead[lines++] = l; } if (lines == 0) return;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Bugs || b.Act == Act.Dead || c.Battle.GroupOf(b.Id) is not (>= 0 and var g) || g >= _under.Length || _under[g]) continue; var p = new Vector2((float)b.X, (float)b.Z); for (var i = 0; i < lines && !_under[g]; i++) _under[g] = _overhead[i].Mark.Holds(p);
        }
    }
    private bool UnderLine(int group) => (uint)group < (uint)_under.Length && _under[group];

    /// <summary>The arrows. Last of all signs: they give way to every other.</summary>
    private void Pointers(PlayContext c, IUi ui)
    {
        if (c.Me != Side.Bugs || c.MapOpen || c.Direct != DirectView.None || c.War is not { } war || (ui as Ui)?.Project is not { } project) return; var n = 0; var t = c.Live.Blend; var half = ui.Size / 2 - new Vector2(FromEdge); if (half.X < 40 || half.Y < 40) return;
        var right = Vector2.Normalize(new Vector2(c.Camera.Right.X, c.Camera.Right.Z)); var ahead = new Vector2(right.Y, -right.X); var flat = MathF.Sin(c.Camera.PitchDeg * MathF.PI / 180); var asked = false;
        foreach (ref readonly var a in AirBook.Of(c).Craft(war))
        {
            if (a.Doing is CraftDoing.Parked or CraftDoing.Readying or CraftDoing.Taxiing or CraftDoing.Falling or CraftDoing.Burning) continue; float x = float.Lerp(a.X, a.ToX, t), z = float.Lerp(a.Z, a.ToZ, t);
            if (project(new Vector2(x, z), MathF.Max(1, float.Lerp(a.Y, a.ToY, t) - c.Battle.Ground(x, z)), out var on) && on.X > 0 && on.Y > UiStyle.PanelsY && on.X < ui.Size.X && on.Y < ui.Size.Y) continue; // he can see it
            var d = new Vector2(x, z) - c.At; var off = d.Length(); var way = new Vector2(Vector2.Dot(d, right), -Vector2.Dot(d, ahead) * flat); if (way.LengthSquared() < 1) continue; way = Vector2.Normalize(way);
            if (!asked) { asked = true; _panels.Clear(); (ui as Ui)?.Panels(_panels); } var reach = MathF.Min(half.X / MathF.Max(0.001f, MathF.Abs(way.X)), half.Y / MathF.Max(0.001f, MathF.Abs(way.Y))); var at = ui.Size / 2 + way * reach; for (var s = 0; s < 60 && Taken(at); s++) { reach -= 10; at = ui.Size / 2 + way * reach; } if (reach < 60) continue; // nowhere free that way
            var with = -1; for (var i = 0; i < n && with < 0; i++) if (Vector2.DistanceSquared(_pointers[i].At, at) < Between * Between) with = i;
            if (with < 0) { if (n < _pointers.Length) _pointers[n++] = new Pointer { At = at, Way = way, Kind = a.Kind, Off = off, Many = 1 }; continue; }
            ref var p = ref _pointers[with]; p.Many++; if (off < p.Off) { p.Off = off; p.Kind = a.Kind; p.Way = way; } // the nearest of them says what and which way
        }
        for (var i = 0; i < n; i++)
        {
            ref readonly var p = ref _pointers[i]; var at = new Vector2(MathF.Round(p.At.X), MathF.Round(p.At.Y)); var ink = Red with { W = 1 }; var box = new Vector2(PlateHalf); var side = new Vector2(-p.Way.Y, p.Way.X) * 7; var root = at + p.Way * (PlateHalf / MathF.Max(MathF.Abs(p.Way.X), MathF.Abs(p.Way.Y)) + 3); var tip = root + p.Way * 9;
            ui.Line2(root + side, tip, ink, 3); ui.Line2(root - side, tip, ink, 3); ui.Box(at - box - new Vector2(1.5f), box * 2 + new Vector2(3), ink, 3); ui.Box(at - box, box * 2, Dark with { W = 1 }, 2); ui.Icon(CraftIcons[Math.Min((int)p.Kind, CraftIcons.Length - 1)], at - new Vector2(10), 20, null); if (p.Many > 1) ui.TextAt(at + new Vector2(PlateHalf - 4, PlateHalf - 6), Num(p.Many), Bone, 12, true);
            c.Labels.Keep(at - box - new Vector2(12), box * 2 + new Vector2(24));
        }
    }

    /// <summary>A panel or another sign is where an arrow would stand, its point counted in.</summary>
    private bool Taken(Vector2 at)
    {
        const float r = PlateHalf + 12; if (at.Y - r < UiStyle.PanelsY) return true; foreach (var p in _panels) if (at.X + r > p.X && at.X - r < p.Z && at.Y + r > p.Y && at.Y - r < p.W) return true;
        for (var m = 0; m < _marksN; m++) { ref readonly var q = ref _marks[m]; if (q.Sign == Sign.Fight || Show(q.Sign) <= 0) continue; var s = q.Space; if (at.X + r > q.At.X + s.X && at.X - r < q.At.X + s.Z && at.Y + r > q.At.Y + s.Y && at.Y - r < q.At.Y + s.W) return true; } return false;
    }
}
