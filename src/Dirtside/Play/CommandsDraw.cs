using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// What the hands show: who is chosen, where they go, where the shells will fall, and the strip along the bottom.
public sealed partial class Commands
{
    private static readonly Vector4 White = new(0.85f, 0.83f, 0.76f, 0.9f), Quiet = new(0.85f, 0.83f, 0.76f, 0.42f), Orange = new(1f, 0.36f, 0.05f, 0.95f), Red = new(0.95f, 0.06f, 0.03f, 0.95f), Grey = new(0.4f, 0.4f, 0.4f, 0.6f), Dark = new(0.012f, 0.012f, 0.014f, 0.72f), Green = new(0.16f, 0.5f, 0.16f, 0.9f), Amber = new(0.9f, 0.5f, 0.06f, 0.9f);
    private readonly Vector2[] _stakes = new Vector2[16]; private readonly (GroupInfo Was, string Text)[] _labels = new (GroupInfo, string)[512]; private Vector2 _ui = new(1920, 1080), _cell, _stripAt; private int _cells, _cols = 1, _rows = 1, _stripOver = -1; private readonly int[] _cellOf = new int[512];

    public void Draw(PlayContext c, IUi ui)
    {
        _ui = ui.Size; var shape = _ui.X / MathF.Max(1, _ui.Y); var picture = c.Live.Aspect; _eye = c.Camera.ViewProj(picture); _share = shape > picture ? new Vector2(1, picture / shape) : new Vector2(shape / picture, 1); _n = c.Battle.CopyGroups(_g); if (c.MapOpen) { DrawStrip(c, ui); return; } Chosen_(c, ui); Fires(c, ui);
        if (_now - _sentAt < 0.8f) ui.Ring(_sent, 1.5f + 5 * (_now - _sentAt), (_sentWar ? Orange : White) with { W = 1.2f - 1.4f * (_now - _sentAt) }, 4);
        if (_hand is Hand.Aim or Hand.Draw or Hand.Sure) Aiming(c, ui); else if (_hand == Hand.Move && _at is { } m) ui.Ring(m, 2, _armedKind == OrderKind.Attack ? Orange : White, 2);
        DrawOrders(c, ui); Holding(ui); GunPosts(c, ui);
        if (_hand == Hand.Box && Vector2.Distance(_press, _mouse) >= ClickPixels) { Vector2 a = _press, b = _mouse; ui.Line2(a, new(b.X, a.Y), White, 1.5f); ui.Line2(new(b.X, a.Y), b, White, 1.5f); ui.Line2(b, new(a.X, b.Y), White, 1.5f); ui.Line2(new(a.X, b.Y), a, White, 1.5f); }
        DrawStrip(c, ui); DrawButtons(c, ui); DrawAide(c, ui);
    }

    /// <summary>STAND-IN (the owner's rule: front, back, what it is, whose, what it does): over each gun truck, a gun post in our colour whose barrel turns the way its gunner aims.
    /// The truck under it is the supply truck's box shape, cab in front; its strip box says GT.</summary>
    private void GunPosts(PlayContext c, IUi ui)
    {
        if (!_atWar || c.Camera.ViewWidthMetres > 480) return; var any = false; for (var i = 0; i < _n && !any; i++) any = _g[i].Kind == GroupKind.Vehicle && _g[i].Able > 0; if (!any) return; _aim.Clear();
        // Its crew ride on it (the truck itself is one of the trucks' bodies): the post stands where the first of them sits, the barrel the way the one who fires aims.
        foreach (ref readonly var b in c.Battle.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead && b.Lift > 0.8f && c.Battle.GroupOf(b.Id) is var g && Find(g) is >= 0 and var k && _g[k].Kind == GroupKind.Vehicle) { var at = Where(c, b); if (!_aim.TryGetValue(g, out var was)) _aim[g] = (at, b.AimYaw); else if (b.Act is Act.Fire or Act.Aim) _aim[g] = (was.At, b.AimYaw); }
        foreach (var (at, yaw) in _aim.Values) ui.Figure(at, yaw, 3.3f, Orange with { W = 0.9f });
    }
    private readonly Dictionary<int, (Vector2 At, float Yaw)> _aim = [];

    /// <summary>Before the war: the red ring that fills while the button is held on the target.</summary>
    private void Holding(IUi ui)
    {
        float part; Vector2? at; if (_hand == Hand.Right && _rBug >= 0 && NeedsHold(OrderKind.Attack) && Vector2.Distance(_rPress, _mouse) < DragPixels) { part = _rHeld; at = _rAt; } else if (_hand == Hand.Armed && NeedsHold(_armedKind) && Vector2.Distance(_press, _mouse) < DragPixels) { part = _held; at = _holdAt; } else if (_hand == Hand.Hold) { part = _held; at = _at; } else return;
        if (at is not { } p) return; ui.Ring(p, 5, Red with { W = 0.25f }, 3); ui.Ring(p, 5, Red, 4, Math.Clamp(part / HoldSeconds, 0, 1));
    }

    /// <summary>Where a body is in the picture, which is drawn between the last two steps.</summary>
    private static Vector2 Where(PlayContext c, in BodyView b) => new((float)b.X - b.Velocity.X * (1 - c.Live.Blend) / ISimView.TicksPerSecond, (float)b.Z - b.Velocity.Y * (1 - c.Live.Blend) / ISimView.TicksPerSecond);

    /// <summary>A flat ring at somebody's feet, on the step of a trench too, where a ring on the ground would lie at the bottom.</summary>
    private void Halo(PlayContext c, IUi ui, in BodyView b, float radius, Vector4 colour, float width)
    {
        var at = Where(c, b); var foot = c.Live.Place(at.X, at.Y, b.Lift + 0.08f); Vector2 last = default; const int sides = 10;
        for (var k = 0; k <= sides; k++) { var a = k * MathF.Tau / sides; var v = Vector4.Transform(foot + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * radius, _eye); if (v.W < 0.3f) return; var p = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui; if (k > 0) ui.Line2(last, p, colour, width); else if (p.X < -20 || p.Y < -20 || p.X > _ui.X + 20 || p.Y > _ui.Y + 20) return; last = p; }
    }
    private Matrix4x4 _eye; private Vector2 _share = Vector2.One;

    private void Chosen_(PlayContext c, IUi ui)
    {
        _atWar = c.War is not null;
        var signs = c.Marks is not null && c.Camera.ViewWidthMetres > 480; // then the signs say who and how many
        if (!signs && (_chosen.Count > 0 || _over >= 0 || _stripOver >= 0)) foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans && !_bugs || b.Act == Act.Dead) continue; var g = c.Battle.GroupOf(b.Id); var mine = _chosen.Contains(g); if (!mine && g != _over && g != _stripOver) continue; Halo(c, ui, b, 0.55f, b.Act == Act.Wounded ? Red with { W = 0.6f } : mine ? White : Quiet, mine ? 2.2f : 1.5f);
        }
        for (var i = 0; i < _n; i++)
        {
            ref var g = ref _g[i]; if (!_chosen.Contains(g.Number)) continue; Vector2 at = new(g.X, g.Z), to = new(g.ToX, g.ToZ); var guns = Guns(g);
            if (!guns && Vector2.Distance(at, to) > 5) { var war = g.Doing.StartsWith("Attack", StringComparison.Ordinal); ui.Line(at, to, (war ? Orange : White) with { W = 0.7f }, 2); ui.Ring(to, MathF.Max(1.6f, c.Camera.ViewWidthMetres / 250), war ? Orange : White, 2.5f); }
            if (!signs) c.Labels.Say(ui, Labels.Group(g.Number), at, guns ? 4 : 3, Labels.Chosen, _chosen.Count <= 2 ? Label(i) : Short(i), White, 15);
        }
    }

    private string Label(int i)
    {
        ref var g = ref _g[i]; ref var l = ref _labels[i]; if (l.Text is not null && l.Was.Able == g.Able && l.Was.Doing == g.Doing && (int)(l.Was.Ammo * 20) == (int)(g.Ammo * 20) && (int)(l.Was.Nerve * 10) == (int)(g.Nerve * 10) && l.Was.Player == g.Player && (int)(l.Was.Skill * 3) == (int)(g.Skill * 3) && l.Was.Officer == g.Officer && l.Was.HoldsFire == g.HoldsFire && l.Was.Suspended == g.Suspended && l.Was.Queued == g.Queued && l.Was.Aide == g.Aide) return l.Text;
        l.Was = g; l.Text = g.Kind == GroupKind.Household ? $"{NameOf(g)}: {g.Able} of {g.Full}. {g.Doing}{(g.Player ? "" : " (computer)")}" : $"{NameOf(g)}: {g.Able} of {g.Full}, {(Guns(g) ? "shells" : "ammunition")} {(int)(g.Ammo * 20) * 5}%, {(g.Nerve > 0.8f ? "steady" : g.Nerve > 0.6f ? "uneasy" : g.Nerve > 0.35f ? "shaken" : "breaking")}{Grade(g)}{(g.HoldsFire ? g.Suspended ? ", hold fire (lifted while they attack)" : ", hold fire" : "")}. {g.Doing}{(g.Queued > 0 ? $", then {g.Queued} more" : "")}{(g.Aide == 2 ? " (commander: Advance)" : g.Aide == 1 ? " (commander: Defend)" : g.Player ? "" : " (computer)")}"; return l.Text;
    }
    /// <summary>Experience and officer, as the rules tell them (Steady.cs). Only for soldiers in a war (the old battle has none of it); guns and bugs say nothing.</summary>
    private bool _atWar;
    private string Grade(in GroupInfo g) => !_atWar || g.Kind is not (GroupKind.Squad or GroupKind.Engineers or GroupKind.Vehicle) || g.Side != Side.Humans ? "" : (g.Skill >= 0.67f ? ", veterans" : g.Skill >= 0.34f ? ", seasoned" : ", green") + (g.Officer ? ", officer" : "");
    /// <summary>With many in hand the labels would lie over each other: only the number and what they do. The strip has the rest.</summary>
    private string Short(int i) { ref var g = ref _g[i]; ref var l = ref _shorts[i]; if (l.Text is null || l.Doing != g.Doing || l.Able != g.Able) l = (g.Doing, g.Able, Guns(g) || g.Kind == GroupKind.Household ? $"{NameOf(g)}: {g.Doing}" : $"{g.Number + 1}: {g.Doing}, {g.Able} left"); return l.Text; }
    private readonly (string Doing, int Able, string Text)[] _shorts = new (string, int, string)[512];
    private static string NameOf(in GroupInfo g) => g.Kind switch { GroupKind.Howitzers => "Howitzers", GroupKind.Mortars => "Mortars", GroupKind.Household => "Nest", GroupKind.Vehicle => $"Gun truck {g.Number + 1}", _ => SquadNames[Math.Min(g.Number, SquadNames.Length - 1)] };
    private static readonly string[] SquadNames = Enumerable.Range(1, 256).Select(n => $"Squad {n}").ToArray(), Numbers = Enumerable.Range(0, 1000).Select(n => n.ToString()).ToArray();
    private static string Num(int n) => (uint)n < 1000 ? Numbers[n] : n.ToString();

    /// <summary>What is on its way: the block, and a ring that fills until it lands.</summary>
    private void Fires(PlayContext c, IUi ui)
    {
        for (var i = 0; i < _n; i++)
        {
            if (!Mine(_g[i]) || !Guns(_g[i])) continue; var f = c.Battle.Firing(_g[i].Number); if (!f.Busy) continue; var colour = f.Smoke ? White : Orange; Block(ui, f, colour with { W = 0.9f }, 2.5f, !f.Seen); var mid = new Vector2(f.X + f.ToX, f.Z + f.ToZ) / 2; var part = Math.Clamp(1 - f.Lands / f.Of, 0, 1);
            var r = MathF.Max(3.5f, c.Camera.ViewWidthMetres / 40); ui.Ring(mid, r, colour with { W = 0.35f }, 3); ui.Ring(mid, r, colour, 5, part); ui.Word(mid, 1, Num((int)MathF.Ceiling(f.Lands)), colour, 26);
        }
        foreach (var o in _next) { c.Battle.CopyStakes(o, _stakes, out var f); Block(ui, f, Orange with { W = 0.6f }, 2, true); ui.Word(new Vector2(f.X + f.ToX, f.Z + f.ToZ) / 2, 1, "next", Orange, 16); }
    }

    private static void Block(IUi ui, in FireNow f, Vector4 colour, float width, bool dashed)
    {
        Vector2 a = new(f.X, f.Z), b = new(f.ToX, f.ToZ), along = b - a; var l = along.Length(); if (l < 0.1f) return; along /= l; var deep = new Vector2(-along.Y, along.X) * MathF.Max(1.5f, f.Deep / 2);
        Side(a - deep, b - deep); Side(b - deep, b + deep); Side(b + deep, a + deep); Side(a + deep, a - deep);
        void Side(Vector2 p, Vector2 q) { if (!dashed) { ui.Line(p, q, colour, width); return; } var n = Math.Max(1, (int)(Vector2.Distance(p, q) / 4)); for (var k = 0; k < n; k++) ui.Line(Vector2.Lerp(p, q, k / (float)n), Vector2.Lerp(p, q, (k + 0.55f) / n), colour, width); }
    }

    private void Aiming(PlayContext c, IUi ui)
    {
        var up = MathF.Max(1, c.Camera.ViewWidthMetres / 75); // the lines of the tag stay apart from far away
        foreach (var o in _fires)
        {
            var g = c.Battle.Guess(o); var n = c.Battle.CopyStakes(o, _stakes, out var f); var bad = !g.Can; var colour = bad ? Grey : _smoke ? White : Orange; Block(ui, f, colour, 2.5f, !g.Seen); var mid = new Vector2(f.X + f.ToX, f.Z + f.ToZ) / 2;
            for (var k = 0; k < n; k++) { ui.Ring(_stakes[k], MathF.Max(0.8f, g.Spread * 0.25f), colour with { W = 0.35f }, 1.2f); ui.Line(_stakes[k] - new Vector2(0.7f, 0), _stakes[k] + new Vector2(0.7f, 0), colour, 2); ui.Line(_stakes[k] - new Vector2(0, 0.7f), _stakes[k] + new Vector2(0, 0.7f), colour, 2); }
            if (bad) { ui.Word(mid, 3 * up, g.Why, Red, 16); continue; }
            ui.Word(mid, 5 * up, _smoke ? $"{g.Seconds:0} s | {g.Shells} smoke shells of {g.Left}" : $"{(Later(c, o) ? "next" : $"{g.Seconds:0} s")} | {g.Shells} shells of {g.Left} | {g.Enemies} enemies seen there", White, 16); if (!g.Seen && !_smoke) ui.Word(mid, 2.5f, "Nobody can see it: the shells will fall wide", White, 15);
            if (g.Ours <= 0 || _smoke) continue; ui.Word(mid, 8 * up, $"OURS INSIDE: {g.Ours}", Red, 17); var reach = g.Spread + (_g[Find(o.Group)].Kind == GroupKind.Mortars ? 8 : 14); var along = Vector2.Normalize(new Vector2(f.ToX - f.X, f.ToZ - f.Z) + new Vector2(0, 1e-4f));
            foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != Side.Humans || b.Act == Act.Dead) continue; var v = new Vector2((float)b.X, (float)b.Z) - mid; if (MathF.Abs(Vector2.Dot(v, along)) < g.Wide / 2 + reach && MathF.Abs(v.X * along.Y - v.Y * along.X) < g.Deep / 2 + reach) Halo(c, ui, b, 0.7f, Red, 2); }
            if (_hand == Hand.Sure) { ui.Ring(mid, 6, Red with { W = 0.25f }, 3); ui.Ring(mid, 6, Red, 4, Math.Clamp(_held / HoldSeconds, 0, 1)); }
        }
    }

    // ---- the strip ---- (points, like the mouse)

    private void Layout()
    {
        _cells = 0; for (var i = 0; i < _n && _cells < _cellOf.Length; i++) if (_g[i].Side == Side.Humans) { var at = _cells++; for (; at > 0 && Rank(_cellOf[at - 1]) > Rank(i); at--) _cellOf[at] = _cellOf[at - 1]; _cellOf[at] = i; }
        // Many squads: rows of cells no narrower than a number and its count can be read in, four rows at most.
        const float least = 38; var room = _ui.X - 40; _cols = Math.Max(1, _cells); _rows = 1; if (room / _cols < least) { var fit = Math.Max(1, (int)(room / least)); _rows = Math.Min(4, (_cells + fit - 1) / fit); _cols = (_cells + _rows - 1) / _rows; }
        _cell = new Vector2(Math.Clamp(room / _cols, 24, 84), _rows == 1 ? 44 : 32); _stripAt = new Vector2((_ui.X - _cell.X * _cols) / 2, _ui.Y - _cell.Y * _rows - 8);
    }

    private float Rank(int i) => _g[i].Kind switch { GroupKind.Howitzers => 2e6f, GroupKind.Mortars => 3e6f, _ => _inWar ? _g[i].Number : _rank[_g[i].Number] };
    private bool _inWar;

    /// <summary>The mouse on the strip. True when it was used up there.</summary>
    private bool Strip(PlayContext c, PlayInput input)
    {
        Layout(); _stripOver = -1; if (input.OverPanel) return false; var p = input.Mouse - _stripAt; if (p.X < 0 || p.Y < 0 || p.Y >= _cell.Y * _rows || p.X >= _cell.X * _cols) return false; var cell = (int)(p.Y / _cell.Y) * _cols + (int)(p.X / _cell.X); if (cell >= _cells) return false;
        ref var g = ref _g[_cellOf[cell]]; if (g.Able > 0) { _stripOver = g.Number; if (input.LeftPressed) Click(c, g.Number, input.Shift, true); } _at = null; Take(input); return true;
    }

    private void DrawStrip(PlayContext c, IUi ui)
    {
        Layout(); const float pad = 2; for (var k = 0; k < _cells; k++)
        {
            ref var g = ref _g[_cellOf[k]]; var at = _stripAt + new Vector2(k % _cols * _cell.X + pad, k / _cols * _cell.Y); var low = _rows > 1; var size = new Vector2(_cell.X - 2 * pad, _cell.Y); var mine = _chosen.Contains(g.Number); var gone = g.Able == 0; if (mine) ui.Box(at - new Vector2(2, 2), size + new Vector2(4, 4), White, 4); ui.Box(at, size - new Vector2(0, low ? 2 : 0), mine ? new Vector4(0.03f, 0.028f, 0.025f, 1) : g.Number == _stripOver ? new Vector4(0.06f, 0.06f, 0.06f, 0.85f) : Dark, 3);
            ui.Box(at, new Vector2(size.X, 3), gone ? Grey with { W = 0.3f } : State(g));
            ui.TextAt(at + new Vector2(4, low ? 4 : 6), Guns(g) ? g.Kind == GroupKind.Howitzers ? "Guns" : "Mort" : g.Kind == GroupKind.Vehicle ? "GT" + Num(g.Number + 1) : Num(g.Number + 1), gone ? Grey : g.Player ? Orange : White, 13); if (g.Aide > 0 && !gone) ui.TextAt(at + new Vector2(size.X / 2, low ? 3 : 5), "C", Teal, low ? 11 : 13, true); /* the AI commander has them */ if ((!Guns(g) || _cell.X > 60) && (!low || _cell.X >= 44)) ui.TextAt(at + new Vector2(size.X - (g.Able > 9 ? 21 : 13), low ? 3 : 5), Num(g.Able), gone ? Grey : White, low ? 13 : 15); if (gone) continue;
            Bar(low ? 21 : 27, g.Ammo, g.Ammo < 0.25f ? Red : White with { W = 0.55f }); Bar(low ? 26 : 34, g.Nerve, g.Nerve < 0.5f ? Red : Amber with { W = 0.6f }); if (g.HoldsFire) ui.Box(at + new Vector2(size.X - 7, low ? 15 : 20), new Vector2(4, 4), g.Suspended ? Grey : Red, 1);
            void Bar(float y, float part, Vector4 colour) { ui.Box(at + new Vector2(5, y), new Vector2(size.X - 10, 3.5f), new Vector4(0.1f, 0.1f, 0.1f, 0.8f)); ui.Box(at + new Vector2(5, y), new Vector2((size.X - 10) * Math.Clamp(part, 0.02f, 1), 3.5f), colour); }
        }
        var line = new Vector2(_ui.X / 2, _stripAt.Y - 24); c.Labels.Keep(_stripAt, new Vector2(_cell.X * _cols, _cell.Y * _rows)); ui.Call("squads.strip", _stripAt, new Vector2(_cell.X * _cols, _cell.Y * _rows)); var words = _now < _saidUntil ? _said : Help(); var wide = words.Length * 7.4f + 24; ui.Box(line - new Vector2(wide / 2, 3), new Vector2(wide, 24), Dark, 4); c.Labels.Keep(line - new Vector2(wide / 2, 3), new Vector2(wide, 24)); ui.TextAt(line, words, _now < _saidUntil ? Orange : White, 15, true);
    }

    private static Vector4 State(in GroupInfo g) => g.Doing switch { "Pinned down" or "Running" or "No shells" => Red, "Holding" or "On watch" or "In reserve" or "Ready" or "Looking for a target" => Green, "Moving" or "Falling back" or "Attacking" or "Laying" => White, _ => Amber };

    private string _helpKey = "", _helpWalk = "", _helpGuns = "";
    private bool Waiting() { foreach (var k in _chosen) if (Find(k) is >= 0 and var i && _g[i].Player && _g[i].Doing == "Ready") return true; return false; }

    /// <summary>One line that says what the hands will do now.</summary>
    private string Help()
    {
        if (_hand == Hand.AideGoal) return "Click where the commander advances towards.  Right click or Esc: towards the Hive, or where orbit saw it";
        switch (_hand)
        {
            case Hand.Aim: return _smoke ? "Press and drag a line for the smoke, then let go.  Esc or right click: never mind" : _size switch { FireSize.Short => "Press and drag a line where the shells should fall, then let go.  Now: short (G: longer)  Esc or right click: never mind", FireSize.Full => "Press and drag a line where the shells should fall, then let go.  Now: long (G: until you say stop)  Esc or right click: never mind", _ => "Press and drag a line where the shells should fall, then let go.  They fire until you select them and press H (G: short)  Esc or right click: never mind" };
            case Hand.Draw: return "Wider is thinner. Let go to fire.  Right click: never mind"; case Hand.Sure: return "Our own people are in there. Press and hold for one second to fire anyway.  Right click: never mind"; case Hand.Move: return _armedKind switch { OrderKind.Attack => "Click or drag where they attack. On a bug: that one.  Esc: never mind", OrderKind.Patrol => "Click the other end of the patrol.  Esc: never mind", _ => "Click where they should go, or drag a line.  Esc: never mind" }; case Hand.Box: return "Let go to select everybody inside";
        }
        if (_hand == Hand.Right) return _faceMode ? "Drag the way they should look, then let go" : _rBug >= 0 && NeedsHold(OrderKind.Attack) ? "Hold on the bug for one second to attack it: this starts the war. Let go sooner: they only go near" : "Drag: the line they stand on. Let go: they go. Left click: never mind";
        if (_hand == Hand.Armed) return NeedsHold(_armedKind) ? "Hold the button for one second: this starts the war" : "Drag a line, or let go"; if (_hand == Hand.Hold) return "Hold the left button for one second to send them: this starts the war.  Right click: never mind";
        if (_stripOver >= 0 && Find(_stripOver) is >= 0 and var i) return Label(i); if (_chosen.Count == 0) return _over >= 0 ? "Click to select them.  Double click: all of that kind" : $"Click a soldier or drag a box to take command.  {KeyMap.Shown(_map["artillery"])}: draw artillery on the ground";
        if (_helpKey != _map["attack"] + _map["stop"]) { _helpKey = _map["attack"] + _map["stop"]; string K(string d) => KeyMap.Shown(_map[d]); _helpWalk = $"Right click: go there.  Right-drag: line them up.  {K("attack")}: attack-move  {K("stop")}: stop  {K("hold")}: hold  {K("holdfire")}: hold fire  {K("back")}: fall back  Shift: next"; _helpGuns = $"{K("artillery")}: draw where the shells fall.  Shift+{K("artillery")}: smoke  Right click: a short one there  {K("stop")}: stop firing  Ctrl+U: back to the computer"; }
        if (!HasWalkers() && Waiting()) return "These guns wait for you.  Draw where the shells fall, or right click for a short one"; return HasWalkers() ? _helpWalk : _helpGuns;
    }
}
