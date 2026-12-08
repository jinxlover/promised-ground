using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// Looking inside: what the rules think, drawn on the ground.
public sealed partial class DevPart
{
    private static readonly Vector4 Blue = new(0.10f, 0.32f, 0.75f, 0.9f), Green = new(0.10f, 0.55f, 0.14f, 0.9f), Red = new(0.95f, 0.06f, 0.03f, 0.9f), Violet = new(0.45f, 0.10f, 0.65f, 0.9f), Pale = new(0.85f, 0.83f, 0.76f, 0.6f), Rust = new(0.85f, 0.28f, 0.10f, 0.9f);
    private static bool _groups, _going, _targets, _sight, _danger, _paths, _net, _circles, _links, _shells, _pick = true;
    private Vector2 _cursor; private readonly GroupInfo[] _g = new GroupInfo[1024]; private readonly Vector2[] _way = new Vector2[200]; private readonly BodyMind[] _minds = new BodyMind[600]; private readonly ShellView[] _falling = new ShellView[300];

    private void Inside(PlayContext c, IUi ui)
    {
        ui.Text("Shown on the ground", Bone, 15); ui.Toggle("What each group does, and why", ref _groups); ui.SameLine(); ui.Toggle("Where they are going", ref _going); ui.Toggle("Paths", ref _paths); ui.SameLine(); ui.Toggle("Targets and lines of fire", ref _targets); ui.SameLine(); ui.Toggle("Hit circles", ref _circles);
        ui.Toggle("What the chosen squads see", ref _sight); ui.SameLine(); ui.Toggle("Cover and danger for the bugs", ref _danger); ui.Toggle("Trench net", ref _net); ui.SameLine(); ui.Toggle("Psybugs and their bugs", ref _links); ui.SameLine(); ui.Toggle("Where shells will land", ref _shells);
        if (_sight) ui.Text(c.Chosen.Count == 0 && _body < 0 ? "Blue: select a squad, or click a soldier." : "Blue: what they see now. Ring: how far now; dashed: by day.", Dim, 13); if (_danger) ui.Text("Green: no lookout sees it. Redder: more do. Violet cross: many died there lately and they remember.", Dim, 13); if (_net) ui.Text("White: front line. Blue: second line. Grey: the rest.", Dim, 13);
        ui.Space(); ui.Toggle("Click a body to read about it", ref _pick); if (_body < 0) return; ui.SameLine(); ui.Toggle("Follow it", ref _follow); ui.SameLine(); if (ui.Button("Let go")) { _body = -1; _follow = false; return; }
        _sim!.Tell(_body, _tell); foreach (var l in _tell) ui.Text(l, null, 14); var n = 0; ui.Space(4); ui.Text("Its last choices", Dim, 14); for (var i = 0; i < _feed!.Kept && n < 5; i++) { ref readonly var e = ref _feed.Back(i); if (e.Event || e.D.Group || e.D.Who != _body) continue; ui.Text(FormattableString.Invariant($"{e.Tick / 20.0:0.0}  {_feed.Words(e)}"), null, 13); n++; } if (n == 0) ui.Text("None written down lately.", Dim, 13);
    }

    private void Ground(PlayContext c, IUi ui)
    {
        var s = _sim!; var f = new Vector2((float)(c.Camera.Focus.X + c.Live.OriginX), (float)(c.Camera.Focus.Z + c.Live.OriginZ)); var r = Math.Clamp(c.Camera.ViewWidthMetres * 0.6f, 12, 120); if (_danger) Danger(s, ui, f, MathF.Min(r, 70)); if (_sight) Sight(c, s, ui, f, r); if (_net) Net(s, ui, f, r);
        if (_targets || _circles || _links || _body >= 0 && _tab == 1)
        {
            var n = s.CopyMinds(f.X, f.Y, r, _minds); for (var i = 0; i < n; i++)
            {
                ref var m = ref _minds[i]; var at = new Vector2(m.X, m.Z); var ours = m.Side == Side.Humans; var it = m.Id == _body; if (_circles) ui.Ring(at, m.Radius, ours ? Blue : Rust, 1.5f); if (_targets && m.HasTarget) ui.Line(at, new(m.TargetX, m.TargetZ), (ours ? Blue : Rust) with { W = 0.5f }, 1.2f); if (_links && !ours && m.HasLeader) ui.Line(at, new(m.LeaderX, m.LeaderZ), Violet with { W = 0.5f }, 1.2f);
                if (!it) continue; ui.Ring(at, m.Radius + 0.5f, Orange, 3); if (m.HasTarget) { ui.Line(at, new(m.TargetX, m.TargetZ), Red, 2); ui.Ring(new(m.TargetX, m.TargetZ), 1, Red, 2); } if (m.HasLeader) ui.Line(at, new(m.LeaderX, m.LeaderZ), Violet, 1.5f); Path(ui, s.CopyWay(m.Id, _way), Orange);
            }
        }
        var told = _groups && _tab == 1; if (told || _going || _paths)
        {
            var n = ((ICommanded)s).CopyGroups(_g); for (var i = 0; i < n; i++)
            {
                ref var g = ref _g[i]; if (g.Able == 0) continue; var ink = g.Side == Side.Humans ? Pale with { W = 0.95f } : Rust with { W = 1 }; var at = new Vector2(g.X, g.Z); if (_paths) Path(ui, s.CopyGroupWay(g.Number, _way), ink with { W = 0.5f });
                if (_going && s.Wants(g.Number, out var from, out var to)) { ui.Line(from, to, ink with { W = 0.35f }, 1.5f); ui.Ring(to, 2.5f, ink, 2); c.Labels.Say(ui, _feed!.Name(g.Number) + " goes", to, 1, Labels.Debug, _feed.Name(g.Number), ink, 12); }
                if (!told || Vector2.Distance(at, f) > (c.Camera.ViewWidthMetres > 480 ? c.Camera.ViewWidthMetres * 0.6f : r * 2.2f)) continue; var pen = (Ui)ui; if (pen.Project is null || !pen.Project(at, 3, out var on)) continue; var key = Labels.Group(g.Number);
                // From far only numbers. Why they do it: only for those in hand and for whoever is under the cursor.
                if (c.Camera.ViewWidthMetres > 480) { if (c.War is not null || !c.Chosen.Contains(g.Number)) c.Labels.Say(key, on, Labels.Debug, [new LabelLine(_feed!.Name(g.Number), ink, 12)]); continue; } if (!c.Chosen.Contains(g.Number)) /* else his ordinary label says it */ c.Labels.Say(key, on, Labels.Debug, [new LabelLine($"{_feed!.Name(g.Number)}: {s.DoingOf(g.Number)} ({g.Able})", ink, 13)]);
                if ((c.Chosen.Contains(g.Number) || Vector2.Distance(on, _cursor) < 60) && _feed!.Last(g.Number, out var d)) c.Labels.Say(key, on, Labels.Debug, [new LabelLine(FormattableString.Invariant($"{(s.Tick - d.Tick) / 20:0} s ago: {BattleSim.Spaced(d.What.ToString())}{(d.Why == Why.None ? "" : ", because: " + BattleSim.Spaced(d.Why.ToString()))}"), ink with { W = 0.75f }, 12)]);
            }
        }
        if (_shells) { var n = s.CopyShells(_falling); for (var i = 0; i < n; i++) { ref var b = ref _falling[i]; var at = new Vector2(b.X, b.Z); ui.Ring(at, MathF.Max(0.6f, 2.3f * MathF.Cbrt(b.Kg)), Red, 2); if (b.Seconds > 0.3f) c.Labels.Say(ui, Labels.Building(i) + " falls", at, 1, Labels.Debug, FormattableString.Invariant($"{b.What} {b.Seconds:0.0}"), Red, 12); } }
    }

    private void Path(IUi ui, int n, Vector4 ink) { for (var i = 1; i < n; i++) ui.Line(_way[i - 1], _way[i], ink, 2); }

    private static void Danger(BattleSim s, IUi ui, Vector2 f, float r)
    {
        const float q = BattleSim.SquareSize; for (var z = MathF.Floor((f.Y - r) / q) * q + q / 2; z < f.Y + r; z += q) for (var x = MathF.Floor((f.X - r) / q) * q + q / 2; x < f.X + r; x += q)
        {
            if (MathF.Abs(x) > s.HalfSize - 2 || MathF.Abs(z) > s.HalfSize - 2) continue; var (eyes, died, closed) = s.Fear(x, z); var at = new Vector2(x, z); if (closed) { ui.Line(at - new Vector2(1, 0), at + new Vector2(1, 0), Pale, 4); continue; }
            ui.Line(at - new Vector2(0.9f, 0), at + new Vector2(0.9f, 0), eyes == 0 ? Green with { W = 0.75f } : new Vector4(0.9f, 0.35f * MathF.Max(0, 1 - eyes / 14f), 0.02f, 0.2f + MathF.Min(0.6f, eyes * 0.04f)), 5); if (died > 0.4f) { ui.Line(at + new Vector2(-1, -1), at + new Vector2(1, 1), Violet, 2); ui.Line(at + new Vector2(-1, 1), at + new Vector2(1, -1), Violet, 2); }
        }
    }

    /// <summary>What the chosen squads see now, square by square, over the whole of their day's reach (v0.1.3, playtest #47: the night's cut shows plainly), with a ring at how far
    /// each sees now and a dashed one at how far it sees by day.</summary>
    private void Sight(PlayContext c, BattleSim s, IUi ui, Vector2 f, float r)
    {
        var own = _body >= 0 ? s.GroupOf(_body) : -1; if (c.Chosen.Count == 0 && own < 0) return; const float q = BattleSim.SquareSize;
        // The squares round the squads' reach (at most 400 m across), else round the middle of the view.
        float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; var any = false;
        void Reach(int g)
        {
            if (!s.SightOf(g, out var gx, out var gz, out var now, out var day)) return; any = true; var reach = day + 8; x0 = MathF.Min(x0, gx - reach); z0 = MathF.Min(z0, gz - reach); x1 = MathF.Max(x1, gx + reach); z1 = MathF.Max(z1, gz + reach);
            var at = new Vector2(gx, gz); ui.Ring(at, now, Blue, 2.5f);
            if (now < day - 1) for (var k = 0; k < 48; k += 2) { float a = k * MathF.Tau / 48, b = (k + 1) * MathF.Tau / 48; ui.Line(at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * day, at + new Vector2(MathF.Cos(b), MathF.Sin(b)) * day, Pale, 1.5f); }
        }
        if (own >= 0) Reach(own); foreach (var g in c.Chosen) Reach(g);
        if (!any) { x0 = f.X - r; x1 = f.X + r; z0 = f.Y - r; z1 = f.Y + r; }
        var mx = (x0 + x1) / 2; var mz = (z0 + z1) / 2; x0 = MathF.Max(x0, mx - 200); x1 = MathF.Min(x1, mx + 200); z0 = MathF.Max(z0, mz - 200); z1 = MathF.Min(z1, mz + 200);
        for (var z = MathF.Floor(z0 / q) * q + q / 2; z < z1; z += q) for (var x = MathF.Floor(x0 / q) * q + q / 2; x < x1; x += q)
        {
            if (MathF.Abs(x) > s.HalfSize - 2 || MathF.Abs(z) > s.HalfSize - 2) continue; var sees = own >= 0 && s.Sees(own, x, z); if (!sees) foreach (var g in c.Chosen) if (s.Sees(g, x, z)) { sees = true; break; } if (sees) ui.Line(new(x, z - 0.9f), new(x, z + 0.9f), Blue with { W = 0.6f }, 4);
        }
    }

    private static void Net(BattleSim s, IUi ui, Vector2 f, float r)
    {
        for (var i = 0; i < s.TrenchPoints; i++) { var a = s.TrenchPoint(i); if (Vector2.Distance(a, f) > r) continue; var ink = s.TrenchLine(i) switch { 0 => Pale with { W = 0.9f }, 1 => Blue, _ => new Vector4(0.4f, 0.4f, 0.4f, 0.8f) }; for (var k = 0; k < 4; k++) if (s.TrenchLink(i, k) is var o && o > i) ui.Line(a, s.TrenchPoint(o), ink, 2); ui.Ring(a, 0.25f, ink, 1); }
    }
}
