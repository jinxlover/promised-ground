using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// What the hands show: who is chosen, where they go, where the shells will fall, and the strip along the bottom.
public sealed partial class Commands
{
    private static readonly Vector4 White = new(0.85f, 0.83f, 0.76f, 0.9f), Quiet = new(0.85f, 0.83f, 0.76f, 0.42f), Orange = new(1f, 0.36f, 0.05f, 0.95f), Grey = new(0.4f, 0.4f, 0.4f, 0.6f), Dark = new(0.012f, 0.012f, 0.014f, 0.72f); private static Vector4 Red => Palette.Bad with { W = 0.95f }; private static Vector4 Green => Palette.Good with { W = 0.9f }; private static Vector4 Amber => Palette.Warn with { W = 0.9f }; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private readonly Vector2[] _stakes = new Vector2[16]; private readonly (GroupInfo Was, string Text)[] _labels = new (GroupInfo, string)[512]; private Vector2 _ui = new(1920, 1080), _cell, _stripAt; private int _cells, _cols = 1, _rows = 1, _stripOver = -1; private readonly int[] _cellOf = new int[512];

    public void Draw(PlayContext c, IUi ui)
    {
        if (c.Direct != DirectView.None) return; // driving a body by hand: the commander's marks, strip and buttons are away (DirectHud.cs draws instead)
        _ui = ui.Size; var shape = _ui.X / MathF.Max(1, _ui.Y); var picture = c.Live.Aspect; _eye = c.Camera.ViewProj(picture); _share = shape > picture ? new Vector2(1, picture / shape) : new Vector2(shape / picture, 1); _n = c.Battle.CopyGroups(_g); if (c.MapOpen) { DrawStrip(c, ui); return; } Chosen_(c, ui); Fires(c, ui);
        if (_now - _sentAt < 0.8f) ui.Ring(_sent, 1.5f + 5 * (_now - _sentAt), (_sentWar ? Orange : White) with { W = 1.2f - 1.4f * (_now - _sentAt) }, 4);
        if (_hand is Hand.Aim or Hand.Draw or Hand.Sure or Hand.WalkEnd) Aiming(c, ui); else if (_hand is Hand.Move or Hand.Armed && _armedKind == OrderKind.FireMission) MissionMarks(c, ui); else if (_hand == Hand.Move && _at is { } m) ui.Ring(m, 2, _armedKind == OrderKind.Attack ? Orange : _armedKind == OrderKind.Unload && !CrateStandsAt(c, m) ? Red : White, 2); // v0.1.2 (crates W2): Unload's aim red where the crate can't stand
        _wpN = 0; HealthBars(c, ui); HoveredLabel(c, ui); AltOverview(c, ui); DrawRoutes(c, ui); if (_hand == Hand.Waypoint && _at is { } wpTo && Vector2.Distance(_wpPress, _mouse) >= DragPixels) { ui.Line(_wpHeld.At, wpTo, White with { W = 0.6f }, 2); ui.Ring(wpTo, 2, White, 2.5f); } // v0.1.2 (rtsui)
        DrawOrders(c, ui); DrawManQueues(c, ui); DrawTrucks(c, ui); DrawCraft(c, ui); /* v0.3.10 (v0310-hand) */ SnufferRings(c, ui); /* v0.3.10 */ Badge(c, ui); GunPosts(c, ui);
        if (_hand == Hand.Box && Vector2.Distance(_press, _mouse) >= ClickPixels) { Vector2 a = _press, b = _mouse; ui.Line2(a, new(b.X, a.Y), White, 1.5f); ui.Line2(new(b.X, a.Y), b, White, 1.5f); ui.Line2(b, new(a.X, b.Y), White, 1.5f); ui.Line2(new(a.X, b.Y), a, White, 1.5f); }
        DrawStrip(c, ui); DrawPanel(c, ui); DrawAide(c, ui); DrawFollow(c, ui); DrawIdle(c, ui); // v0.1.2 (rtsui, gap 31)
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


    /// <summary>Where a body is in the picture, which is drawn between the last two steps.</summary>
    private static Vector2 Where(PlayContext c, in BodyView b) => new((float)b.X - b.Velocity.X * (1 - c.Live.Blend) / ISimView.TicksPerSecond, (float)b.Z - b.Velocity.Y * (1 - c.Live.Blend) / ISimView.TicksPerSecond);

    /// <summary>A flat ring at somebody's feet, on the step of a trench too, where a ring on the ground would lie at the bottom. v0.1.4 (note 3): returns the ring's middle across and its
    /// lowest point on the window (Y: NaN when it isn't drawn), so a health bar can stand under the rings.</summary>
    private Vector2 Halo(PlayContext c, IUi ui, in BodyView b, float radius, Vector4 colour, float width)
    {
        var at = Where(c, b); var foot = c.Live.Place(at.X, at.Y, b.Lift + 0.08f); Vector2 last = default;
        // v0.1.8 (item 8): a man down in a trench or foxhole has his ring at the lip round him, not on the floor: drawn over everything, a ring at his hidden feet showed on the
        // near rim beside the hole, empty, as if he stood somewhere else.
        if (b.Where != 6 && c.Live.Sim is IEarthed { Earth: var earth } && earth.Roofed(at.X, at.Y) is var lip && lip > foot.Y + 0.3f) foot.Y = lip + 0.08f; const int sides = 10; float sx = 0, low = float.MinValue, high = float.MaxValue, left = float.MaxValue, right = float.MinValue;
        for (var k = 0; k <= sides; k++) { var a = k * MathF.Tau / sides; var v = Vector4.Transform(foot + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * radius, _eye); if (v.W < 0.3f) return new(0, float.NaN); var p = (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui; if (k > 0) { ui.Line2(last, p, colour, width); sx += p.X; low = MathF.Max(low, p.Y); high = MathF.Min(high, p.Y); left = MathF.Min(left, p.X); right = MathF.Max(right, p.X); } else if (p.X < -20 || p.Y < -20 || p.X > _ui.X + 20 || p.Y > _ui.Y + 20) return new(0, float.NaN); last = p; }
        c.Labels.Hush(new Vector2(left - width, high - width), new Vector2(right - left + 2 * width, low - high + 2 * width)); return new(sx / sides, low); // v0.3.10 (comments-bubble): no man's words over a ring
    }
    private Matrix4x4 _eye; private Vector2 _share = Vector2.One;

    private void Chosen_(PlayContext c, IUi ui)
    {
        _atWar = c.War is not null;
        var signs = c.Marks is not null && c.Camera.ViewWidthMetres > 480; // then the signs say who and how many
        for (var i = 0; i < _n; i++) if ((uint)_g[i].Number < (uint)_headN.Length) { var k = _g[i].Number; _headN[k] = 0; _headX[k] = 0; _headY[k] = float.MaxValue; _footN[k] = 0; _footX[k] = 0; _footY[k] = float.MinValue; } // over the groups, not the set: a SortedSet's walk makes garbage
        if (_hand == Hand.MendBox) _mendTool.Draw(c, ui); // v0.3.2 (v032-workers, G24): the Mend box (MendTool.cs)
        if (!signs && (_chosen.Count > 0 || _over >= 0 || _stripOver >= 0 || _handsN > 0)) foreach (ref readonly var b in c.Battle.Bodies)
        {
            // Item 24: a whole group's men, or only the men in hand; broken men have no circle (they can't be ordered until they steady).
            if (b.Side != _me && !_bugs || b.Act == Act.Dead || b.Broken) continue; if (_handsN > 0 && b.Role == RoleHand) { if (HandAt(b.Id) >= 0) Halo(c, ui, b, 0.55f, White, 2.2f); continue; } /* v0.3.2 (v032-workers): the labourers in hand */ var g = c.Battle.GroupOf(b.Id); var mine = _chosen.Contains(g) && (!Partial(g) || ManAt(b.Id) >= 0); if (!mine && g != _over && g != _stripOver) continue; var ring = Halo(c, ui, b, 0.55f, b.Downed ? Red with { W = 0.6f } : mine ? White : Quiet, mine ? 1.6f : 1.2f /* v0.3.9 (v039-signs): thin */);
            if (mine && (uint)g < (uint)_footN.Length && float.IsFinite(ring.Y)) { _footN[g]++; _footX[g] += ring.X; _footY[g] = MathF.Max(_footY[g], ring.Y); } // v0.1.4 (note 3): the health bar stands under the rings
            if (mine && (uint)g < (uint)_headN.Length && Head(c, b) is { } head) { _headN[g]++; _headX[g] += head.X; _headY[g] = MathF.Min(_headY[g], head.Y); } // v0.1.1b (note 37): the label stands over the heads
        }
        for (var i = 0; i < _n; i++)
        {
            ref var g = ref _g[i]; if (!_chosen.Contains(g.Number) || Partial(g.Number)) continue; Vector2 at = new(g.X, g.Z), to = new(g.ToX, g.ToZ); var guns = Guns(g);
            if (float.IsFinite(g.FireX + g.FireZ)) { var fire = new Vector2(g.FireX, g.FireZ); var r = MathF.Max(1.2f, c.Camera.ViewWidthMetres / 300); var ink = Orange with { W = 0.8f }; ui.Line(fire - new Vector2(r, r), fire + new Vector2(r, r), ink, 2); ui.Line(fire - new Vector2(r, -r), fire + new Vector2(r, -r), ink, 2); } // v0.3.5 (v035-orders, C10): where it fires here, a small orange cross
            if (!guns && Vector2.Distance(at, to) > 5) { var forced = g.Doing is Forced or "Charging"; /* v0.3.1: a nest's charge (plan 06 B.3) */ var war = forced || g.Doing.StartsWith("Attack", StringComparison.Ordinal); Lead(c, ui, at, to, (war ? Orange : White) with { W = forced ? 0.95f : 0.7f }, forced ? 3 : 2); ui.Ring(to, MathF.Max(1.6f, c.Camera.ViewWidthMetres / 250), war ? Orange : White, 2.5f); } // forced (Build 5): a solid orange line to where they go
            if (signs) continue; var words = Keyed(g, _chosen.Count <= 2 ? Label(i) : Short(i)); // v0.1.2 (rtsui, gap 32): its number key first
            var (word, icon) = g.Side == _me ? SignWords.Of(g.Status) : ("", ""); // v0.3.9 (v039-signs, G1): how it fares, in its own plate, only while it is in hand
            if (ui is Ui && (uint)g.Number < (uint)_headN.Length && _headN[g.Number] > 0) c.Labels.Say(Labels.Group(g.Number), new Vector2(_headX[g.Number] / _headN[g.Number], _headY[g.Number] - 12) /* v0.1.2 (rtsui): over the heads (v0.1.4: the health bar is under the rings) */, Labels.Chosen, word == "" ? [new LabelLine(words, White, 15)] : [new LabelLine(words, White, 15), new LabelLine(word, Orange, 14, Icon: icon)]);
            else c.Labels.Say(ui, Labels.Group(g.Number), at, guns ? 4 : 3, Labels.Chosen, words, White, 15);
        }
    }
    /// <summary>v0.1.3 (#20): an order's line, ending at its target and at most interface.json rts.leadReach of the view's width long, fading toward the squad; so close in it never
    /// streaks across the whole window, and from far it still reaches them.</summary>
    private static void Lead(PlayContext c, IUi ui, Vector2 at, Vector2 to, Vector4 colour, float width)
    {
        var d = Vector2.Distance(at, to); var reach = MathF.Max(4, c.Camera.ViewWidthMetres * Look.Rts.LeadReach); if (!(d > reach)) { if (float.IsFinite(d)) ui.Line(at, to, colour, width); return; }
        var back = (at - to) / d * reach; ui.Line(to + back * 0.5f, to, colour, width); ui.Line(to + back * 0.8f, to + back * 0.5f, colour with { W = colour.W * 0.55f }, width); ui.Line(to + back, to + back * 0.8f, colour with { W = colour.W * 0.2f }, width);
    }
    /// <summary>v0.1.1b (tutorial-run note 37): the label of a group in hand stands just over its highest man's head, in the middle of them, not on top of them.</summary>
    private readonly int[] _headN = new int[512]; private readonly float[] _headX = new float[512], _headY = new float[512];
    /// <summary>v0.1.4 (note 3): the rings of a group's men in hand on the window: how many, their middles across (summed) and the lowest point of any.</summary>
    private readonly int[] _footN = new int[512]; private readonly float[] _footX = new float[512], _footY = new float[512];
    /// <summary>Where a man's head is on the window, or null when he is behind the eye.</summary>
    private Vector2? Head(PlayContext c, in BodyView b) { var at = Where(c, b); var v = Vector4.Transform(c.Live.Place(at.X, at.Y, b.Lift + 2.1f), _eye); if (v.W < 0.3f) return null; return (new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui; }

    private string Label(int i)
    {
        ref var g = ref _g[i]; ref var l = ref _labels[i]; if (l.Text is not null && l.Was.Number == g.Number && l.Was.Kind == g.Kind && l.Was.Able == g.Able && l.Was.Full == g.Full && l.Was.Doing == g.Doing && l.Was.Player == g.Player && (int)(l.Was.Skill * 3) == (int)(g.Skill * 3) && l.Was.Officer == g.Officer && l.Was.HoldsFire == g.HoldsFire && l.Was.Suspended == g.Suspended && l.Was.Queued == g.Queued && l.Was.Aide == g.Aide && l.Was.Squads == g.Squads && l.Was.Level == g.Level && l.Was.Team == g.Team) return l.Text;
        l.Was = g; l.Text = g.Kind == GroupKind.Household ? $"{NameOf(g)}: {g.Doing}{(g.Player ? "" : " (computer)")}" : $"{NameOf(g)}{Grade(g)}: {g.Doing}{(g.Queued > 0 ? $", then {g.Queued} more" : "")}{(g.Squads > 1 ? $", {g.Squads} squads" : "")}{(g.Aide == 2 ? " (commander: Advance)" : g.Aide == 1 ? " (commander: Defend)" : g.Player ? "" : " (computer)")}"; return l.Text;
    }
    /// <summary>Experience and officer, as the rules tell them (Steady.cs). Only for soldiers in a war (the old battle has none of it); guns and bugs say nothing.</summary>
    private bool _atWar;
    private string Grade(in GroupInfo g) => !_atWar || g.Kind is not (GroupKind.Squad or GroupKind.Engineers or GroupKind.Medics or GroupKind.Vehicle) || g.Side != Side.Humans ? "" : (g.Skill >= 0.67f ? ", veterans" : g.Skill >= 0.34f ? ", seasoned" : ", green") + (g.Officer ? ", officer" : "");
    /// <summary>With many in hand the labels would lie over each other: only the number and what they do. The strip has the rest.</summary>
    /// v0.1.3 (#18, #39; the owner: no text for what the player sees at a glance): no count of men in any tag; the men are there to see, the card's bar says how many still stand.
    private string Short(int i) { ref var g = ref _g[i]; ref var l = ref _shorts[i]; if (l.Text is null || l.Doing != g.Doing || l.Number != g.Number) l = (g.Doing, g.Number, $"{NameOf(g)}: {g.Doing}"); /* v0.1.8 (ui, item 2): "Squad 1: Firing", not a bare "1:" */ return l.Text; }
    private readonly (string Doing, int Number, string Text)[] _shorts = new (string, int, string)[512];
    internal static string NameOf(in GroupInfo g) /* v0.3.10 (v0310-hand): the aircraft's panel names who is aboard */ => g.Kind switch { GroupKind.Howitzers => "Howitzers", GroupKind.Mortars => "Mortars", GroupKind.Household => "Nest", GroupKind.Vehicle => Pick(VehicleNames, g.Number), GroupKind.Plough => Pick(PloughNames, g.Number), GroupKind.Engineers => g.Team is > 0 and var t ? Pick(TeamNames, t - 1) : "Engineer team", GroupKind.Medics => g.Team is > 0 and var mt ? Pick(MedicNames, mt - 1) : "Medic team", _ => SquadNames[Math.Min(g.Number, SquadNames.Length - 1)] };

    // ---- Note 10 (v0.1.1): "Engineer team N". N is the rules' own (GroupInfo.Team, given once when the team is raised, saved with the war): if team 2 falls, team 3 stays team 3,
    // and after a load every team keeps its number (owed-rules). 0: not a team.
    private static readonly string[] TeamNames = Enumerable.Range(1, 512).Select(n => $"Engineer team {n}").ToArray(), TeamShort = Enumerable.Range(1, 512).Select(n => $"E{n}").ToArray(), MedicNames = Enumerable.Range(1, 512).Select(n => $"Medic team {n}").ToArray(), MedicShort = Enumerable.Range(1, 512).Select(n => $"M{n}").ToArray(); // v0.3.9 (v039-medics)
    private static readonly string[] SquadNames = Enumerable.Range(1, 256).Select(n => $"Squad {n}").ToArray(), Numbers = Enumerable.Range(0, 1000).Select(n => n.ToString()).ToArray();
    private static string Num(int n) => (uint)n < 1000 ? Numbers[n] : n.ToString();

    /// <summary>What is on its way: the mark, and a ring that fills until it lands. v0.1.2 (B8): the howitzer tank's and the Sower's too (the map showed them nothing).</summary>
    private void Fires(PlayContext c, IUi ui)
    {
        for (var i = 0; i < _n; i++)
        {
            if (!Mine(_g[i]) || !Guns(_g[i]) && !(_g[i].Kind == GroupKind.Vehicle && VehicleOf(c, _g[i].Number) is 1 or 2 or 3)) continue; var f = c.Battle.Firing(_g[i].Number); if (!f.Busy) continue;
            if (HasTrip(f)) Trip(ui, f, Amber with { W = f.Laid ? 0.85f : 0.45f }, f.Laid ? 2 : 1.5f); // v0.3.2 (v032-guns, G04): a Hold's trip line (CommandsWalk.cs)
            if (f.Laid) { Mark(ui, f.Mark, Amber with { W = 0.8f }, 2, true); ui.Word(MidOf(f), 1, f.Waiting ? OursInside : HoldWord, f.Waiting ? Red : Amber, 20); continue; } // laid and waiting: no ring, no shell is coming
            var colour = f.Smoke ? White : Orange; Mark(ui, f.Mark, colour with { W = 0.9f }, 2.5f, !f.Seen); var mid = MidOf(f); var part = Math.Clamp(1 - f.Lands / f.Of, 0, 1);
            if (f.Mode == 2) WalkAhead(ui, f.Mark, f.Steps - 1 - f.Step, new Vector2(f.EndX, f.EndZ), colour); // v0.3.2: a Walk's later steps
            var r = MathF.Max(3.5f, c.Camera.ViewWidthMetres / 40); ui.Ring(mid, r, colour with { W = 0.35f }, 3); ui.Ring(mid, r, colour, 5, part); ui.Word(mid, 1, f.Waiting ? OursInside : Num((int)MathF.Ceiling(f.Lands)), f.Waiting ? Red : colour, f.Waiting ? 20 : 26);
        }
        foreach (var o in _next) { c.Battle.CopyStakes(o, _stakes, out var f); Mark(ui, f.Mark, Orange with { W = 0.6f }, 2, true); ui.Word(MidOf(f), 1, "next", Orange, 16); }
    }
    private static Vector2 MidOf(in FireNow f) => f.Mark.Wide + f.Mark.Deep + f.Mark.Grow > 0 ? f.Mark.Mid : new Vector2(f.X + f.ToX, f.Z + f.ToZ) / 2;

    // ---- v0.1.2 (artillery W2; B8 with the owner's q29-q31): the mark is where every shell lands. A click's is a circle round the patch; a drawn line keeps its long patch, rounded;
    // the howitzer tank's is a circle; the Sower's is its oval, or the strip its salvo walks. The tag says how far from the middle they fall. Halos: the rules' own Holds.

    // v0.1.3 (#19, the owner: "make it simple"): one short line on the mark. When the shells land (or "Next" behind another order), and "unseen" when nobody of ours sees the
    // place (the rules' one test, BattleSim.PatchSeen: the same that counts the enemy, and the reason the circle is wider); or, red, "Ours inside". The circle shows the rest.
    private static readonly string[] AimSeen = Enumerable.Range(0, 1000).Select(n => $"{n} s").ToArray(), AimBlind = Enumerable.Range(0, 1000).Select(n => $"{n} s, unseen").ToArray();
    private const string OursInside = "Ours inside", AimNext = "Next", AimNextBlind = "Next, unseen";
    /// <summary>The mark's one line (made once: no garbage each frame). seconds below 0: it waits behind another order.</summary>
    public static string AimWords(float seconds, bool seen, bool ours) => ours ? OursInside : seconds < 0 ? seen ? AimNext : AimNextBlind : (seen ? AimSeen : AimBlind)[Math.Clamp(float.IsFinite(seconds) ? (int)MathF.Round(seconds) : 0, 0, AimSeen.Length - 1)];

    /// <summary>A landing patch's edge on the ground: a circle, a rounded oblong, an oval or a rounded strip; dashed when nobody sees the place. No garbage.</summary>
    private static void Mark(IUi ui, in LandMark m, Vector4 colour, float width, bool dashed)
    {
        if (!(m.Wide + m.Deep + m.Grow > 0) || !float.IsFinite(m.Mid.X + m.Mid.Y + m.Wide + m.Deep + m.Grow)) return; var a = m.Along.LengthSquared() > 1e-8f ? Vector2.Normalize(m.Along) : new Vector2(0, 1); var u = new Vector2(-a.Y, a.X);
        Span<Vector2> p = stackalloc Vector2[72]; var n = 0; float hw = MathF.Max(0, m.Wide / 2), hd = MathF.Max(0, m.Deep / 2), g = MathF.Max(0, m.Grow);
        switch (m.Shape)
        {
            case MarkShape.Disc: { var r = MathF.Max(0.8f, hw + g); for (var k = 0; k < 64; k++) { var t = k * MathF.Tau / 64; p[n++] = m.Mid + u * (MathF.Cos(t) * r) + a * (MathF.Sin(t) * r); } break; }
            case MarkShape.Oval: for (var k = 0; k < 64; k++) { var t = k * MathF.Tau / 64; p[n++] = m.Mid + u * (MathF.Cos(t) * MathF.Max(1, hw)) + a * (MathF.Sin(t) * MathF.Max(1, hd)); } break;
            default: // a rounded oblong: Block, or Walk (a strip as wide as Wide round a line Deep long)
            {
                if (m.Shape == MarkShape.Walk) { g += hw; hw = 0; } g = MathF.Max(g, 0.8f);
                for (var c = 0; c < 4; c++) { float sx = c is 0 or 3 ? 1 : -1, sy = c < 2 ? 1 : -1; var at = m.Mid + u * (sx * hw) + a * (sy * hd); for (var k = 0; k <= 16; k++) { var t = (c * 90 + k * 90 / 16f) * MathF.PI / 180; p[n++] = at + u * (MathF.Cos(t) * g) + a * (MathF.Sin(t) * g); } }
                break;
            }
        }
        for (var k = 0; k < n; k++) { if (dashed && (k & 1) == 1) continue; ui.Line(p[k], p[(k + 1) % n], colour, width); }
    }

    private void Aiming(PlayContext c, IUi ui)
    {
        var up = MathF.Max(1, c.Camera.ViewWidthMetres / 75); // the lines of the tag stay apart from far away
        foreach (var o in _fires)
        {
            var g = c.Battle.Guess(o); var n = c.Battle.CopyStakes(o, _stakes, out var f); var bad = !g.Can; var colour = bad ? Grey : _smoke ? White : Orange; Mark(ui, g.Mark, colour, 2.5f, !g.Seen); var mid = MidOf(f);
            if (HasTrip(f)) Trip(ui, f, bad ? Grey : Amber, 2); if (o.Kind == OrderKind.FireWalk && g.Steps > 1) WalkAhead(ui, g.Mark, g.Steps - 1, new Vector2(g.EndX, g.EndZ), _walkPast ? Grey : colour); // v0.3.2 (v032-guns, G04): the trip line; the walk's steps
            if (o.Kind == OrderKind.FireWalk && _hand == Hand.WalkEnd && !bad) ui.Word(new Vector2(g.EndX, g.EndZ), 3 * up, StepsWords(c, Math.Max(1, g.Steps)), _walkPast ? Grey : White, 16); else if (o.Kind == OrderKind.FireHold && !bad) ui.Word(mid, 9 * up, HoldShapeSaid, Amber, 16);
            for (var k = 0; k < n; k++) { ui.Line(_stakes[k] - new Vector2(0.7f, 0), _stakes[k] + new Vector2(0.7f, 0), colour, 2); ui.Line(_stakes[k] - new Vector2(0, 0.7f), _stakes[k] + new Vector2(0, 0.7f), colour, 2); } // where each gun aims; the mark says where they fall
            if (bad) { ui.Word(mid, 3 * up, g.Why, Red, 16); continue; }
            var ours = g.Ours > 0 && !_smoke; ui.Word(mid, 5 * up, AimWords(Later(c, o) ? -1 : g.Seconds, g.Seen || _smoke, ours), ours ? Red : White, 16);
            if (!ours) continue; Ours(c, ui, g);
            if (_hand == Hand.Sure) { ui.Ring(mid, 6, Red with { W = 0.25f }, 3); ui.Ring(mid, 6, Red, 4, Math.Clamp(_held / HoldSeconds, 0, 1)); }
        }
        if (_hand is Hand.Aim or Hand.Draw or Hand.WalkEnd) ShapePictures(ui); // v0.3.2 (v032-guns): the three shapes by the cursor
    }

    /// <summary>A red halo at the feet of each of ours the mark (grown by the burst's reach) holds: the rules' own count, so the two never disagree.</summary>
    private void Ours(PlayContext c, IUi ui, in FireGuess g) { foreach (ref readonly var b in c.Battle.Bodies) { if (b.Side != _me || b.Act == Act.Dead) continue; if (g.Mark.Holds(new Vector2((float)b.X, (float)b.Z), g.Danger)) Halo(c, ui, b, 0.7f, Red, 2); } }

    /// <summary>The Fire mission hand (howitzer tanks and Sowers in hand): each one's mark at the cursor, or along the line being drawn, with its tag; red halos on ours inside.</summary>
    private void MissionMarks(PlayContext c, IUi ui)
    {
        if (_at is not { } to) return; var from = _hand == Hand.Armed && _holdAt is { } h && Vector2.Distance(_press, _mouse) >= DragPixels ? h : to; var up = MathF.Max(1, c.Camera.ViewWidthMetres / 75); var any = false;
        for (var i = 0; i < _n; i++)
        {
            if (!_chosen.Contains(_g[i].Number) || _g[i].Kind != GroupKind.Vehicle) continue; var kind = VehicleOf(c, _g[i].Number); if (kind is not (1 or 2 or 3)) continue; any = true; // v0.1.2 (armour W4): the Ox
            var o = _holdArmed && kind is 1 or 2 ? new Order(OrderKind.FireHold, _g[i].Number, from.X, from.Y, to.X, to.Y) /* v0.3.2 (v032-guns): a Hold line */ : kind is 2 or 3 ? new Order(_missionSmoke && kind == 3 ? OrderKind.Smoke : OrderKind.Fire, _g[i].Number, from.X, from.Y, to.X, to.Y, (int)FireSize.Full) : new Order(OrderKind.FireMission, _g[i].Number, from.X, from.Y, to.X, to.Y);
            var g = c.Battle.Guess(o); var colour = g.Can ? Orange : Grey; Mark(ui, g.Mark, colour, 2.5f, !g.Seen); var mid = g.Mark.Wide + g.Mark.Deep + g.Mark.Grow > 0 ? g.Mark.Mid : (from + to) / 2;
            if (o.Kind == OrderKind.FireHold) { c.Battle.CopyStakes(o, _stakes, out var hf); if (HasTrip(hf)) Trip(ui, hf, g.Can ? Amber : Grey, 2); }
            if (!g.Can) { ui.Word(mid, 3 * up, g.Why, Red, 16); continue; } ui.Word(mid, 5 * up, AimWords(g.Seconds, g.Seen, g.Ours > 0), g.Ours > 0 ? Red : White, 16); // v0.1.3 (#19): the same one line
            if (g.Ours > 0) Ours(c, ui, g);
        }
        if (!any) ui.Ring(to, 2, White, 2);
    }

    // ---- the strip ---- (points, like the mouse). Build 3, item 10: the living only, one row of small cards, hidden until the mouse nears the bottom (a faint tab says how many),
    // an arrow at each end that slides it, the wheel slides it too, and a squad picked by a key is slid into view. The help line above it always stays. Numbers: interface.json "strip".

    private int _first, _fit, _arrowHeld, _tabN = -1; private bool _seek, _stripOpen; private float _shown, _stripLeft, _arrowNext; private string _tabText = ""; private const float ArrowWide = 22;
    private static readonly Vector2 TabSize = new(116, 18);
    private Vector2 TabAt => new(_ui.X / 2 - TabSize.X / 2, _ui.Y - TabSize.Y - 2);
    /// <summary>Where the row of cards stands now: home when shown, below the window's edge when hidden.</summary>
    private float StripY => _stripAt.Y + (1 - _shown) * (_cell.Y + 14);

    private void Layout()
    {
        _cells = 0; for (var i = 0; i < _n && _cells < _cellOf.Length; i++) if (_g[i].Side == _me && _g[i].Able > 0) { var at = _cells++; /* v0.2.1: the player's own: the bug player's nests */ for (; at > 0 && Rank(_cellOf[at - 1]) > Rank(i); at--) _cellOf[at] = _cellOf[at - 1]; _cellOf[at] = i; } // the dead have no card
        var st = Look.Strip; _cell = new Vector2(st.CellWide, st.CellHigh); var right = _panelShown ? _blockAt.X - 12 : _ui.X - 20; var room = MathF.Max(_cell.X, 2 * (right - _ui.X / 2) - 2 * (ArrowWide + 4)); _fit = Math.Max(1, (int)(room / _cell.X)); _cols = Math.Max(1, Math.Min(_cells, _fit)); _rows = 1; // clear of the command panel at the bottom right
        if (_seek && _chosen.Count > 0) { _seek = false; for (var k = 0; k < _cells; k++) if (_chosen.Contains(_g[_cellOf[k]].Number)) { if (k < _first) _first = k; else if (k >= _first + _fit) _first = k - _fit + 1; break; } }
        _first = Math.Clamp(_first, 0, Math.Max(0, _cells - _fit)); _stripAt = new Vector2((_ui.X - _cell.X * _cols) / 2, _ui.Y - _cell.Y - 8);
    }

    private float Rank(int i) => _g[i].Kind switch { GroupKind.Howitzers => 2e6f, GroupKind.Mortars => 3e6f, _ => _inWar ? _g[i].Number : _rank[_g[i].Number] };
    private bool _inWar;

    /// <summary>Every frame: the mouse near the bottom (or on the bar, its arrows or the line of help) shows the strip; it hides a moment after the mouse leaves.</summary>
    private void StripTick(PlayInput input)
    {
        Layout(); var st = Look.Strip; var m = input.Mouse; var left = MathF.Min(_stripAt.X - ArrowWide - 8, TabAt.X); var right = MathF.Max(_stripAt.X + _cell.X * _cols + ArrowWide + 8, TabAt.X + TabSize.X);
        var near = !input.OverPanel && m.X >= left && m.X <= right && (m.Y >= _ui.Y - st.RevealPoints || _shown > 0.5f && m.Y >= StripY - 30);
        if (near || HoldStrip) { _stripOpen = true; _stripLeft = 0; } /* the tutorial holds it up while a step points at it (note 6) */ else if (_stripOpen && (_stripLeft += input.Dt) >= st.HideAfter) _stripOpen = false;
        var step = input.Dt / MathF.Max(0.01f, st.SlideSeconds); _shown = Math.Clamp(_shown + (_stripOpen ? step : -step), 0, 1);
    }

    private static bool In(Vector2 p, Vector2 at, Vector2 size) => p.X >= at.X && p.Y >= at.Y && p.X < at.X + size.X && p.Y < at.Y + size.Y;
    private void Slide(int by) => _first = Math.Clamp(_first + by, 0, Math.Max(0, _cells - _fit));
    private void WheelSlides(PlayInput input) { if (input.Wheel == 0) return; Slide(input.Wheel > 0 ? -1 : 1); input.Wheel = 0; }

    /// <summary>The mouse on the strip, its arrows or its tab. True when it was used up there.</summary>
    private bool Strip(PlayContext c, PlayInput input)
    {
        _stripOver = -1; if (input.OverPanel) { _arrowHeld = 0; return false; } var m = input.Mouse;
        if (_shown < 0.5f) { if (!In(m, TabAt, TabSize)) return false; if (input.LeftPressed) _stripOpen = true; _at = null; Take(input); return true; }
        var y = StripY; var arrow = new Vector2(ArrowWide, _cell.Y); var dir = In(m, new Vector2(_stripAt.X - ArrowWide - 4, y), arrow) ? -1 : In(m, new Vector2(_stripAt.X + _cell.X * _cols + 4, y), arrow) ? 1 : 0;
        if (dir != 0)
        {
            if (input.LeftPressed) { Slide(dir); _arrowHeld = dir; _arrowNext = _now + 0.35f; } else if (input.LeftDown && _arrowHeld == dir && _now >= _arrowNext) { Slide(dir); _arrowNext = _now + Look.Strip.ArrowRepeat; } // held: again and again
            if (!input.LeftDown) _arrowHeld = 0; WheelSlides(input); _at = null; Take(input); return true;
        }
        _arrowHeld = 0; var p = m - new Vector2(_stripAt.X, y); if (p.X < 0 || p.Y < 0 || p.Y >= _cell.Y || p.X >= _cell.X * _cols) return false; var cell = _first + (int)(p.X / _cell.X); if (cell >= _cells) return false;
        ref var g = ref _g[_cellOf[cell]]; _stripOver = g.Number; if (input.LeftPressed) { if (input.Ctrl) KindAcrossMap(c, g.Number, input.Shift); else Click(c, g.Number, input.Shift, true); } /* v0.1.2 (rtsui, gap 26) */ WheelSlides(input); _at = null; Take(input); return true;
    }

    private void DrawStrip(PlayContext c, IUi ui)
    {
        Layout(); var y = StripY; const float pad = 2; ui.Call("squads.strip", new Vector2(_stripAt.X, y), new Vector2(_cell.X * _cols, _cell.Y)); // where it is drawn now, slid away or up (note 6)
        if (_shown < 1)
        {
            var a = 1 - _shown; if (_tabN != _cells) { _tabN = _cells; _tabText = $"Squads {_cells}"; } c.Labels.Keep(TabAt, TabSize); ui.Box(TabAt, TabSize, Dark with { W = Dark.W * 0.6f * a }, 4); ui.TextAt(TabAt + new Vector2(TabSize.X / 2, 1), _tabText, Quiet with { W = Quiet.W * a }, 12, true);
        }
        if (_shown > 0)
        {
            var arrow = new Vector2(ArrowWide, _cell.Y); Vector2 l = new(_stripAt.X - ArrowWide - 4, y), r = new(_stripAt.X + _cell.X * _cols + 4, y); bool canL = _first > 0, canR = _first + _cols < _cells;
            ui.Box(l, arrow, Dark, 3); ui.TextAt(l + new Vector2(ArrowWide / 2, _cell.Y / 2 - 9), "<", canL ? White : Grey, 15, true); ui.Box(r, arrow, Dark, 3); ui.TextAt(r + new Vector2(ArrowWide / 2, _cell.Y / 2 - 9), ">", canR ? White : Grey, 15, true);
            var named = false; for (var k = _first; k < Math.Min(_cells, _first + _cols); k++)
            {
                Card(ui, _g[_cellOf[k]], CardPlace(k, y, pad), new Vector2(_cell.X - 2 * pad, _cell.Y), KindPicture(c, _g[_cellOf[k]])); // item 11: at the strip's own height (they were drawn a whole window lower, off the screen)
                if (!named && _g[_cellOf[k]] is { Kind: GroupKind.Engineers, Side: Side.Humans }) { named = true; ui.Call("squads.engineers", CardPlace(k, y, pad), new Vector2(_cell.X - 2 * pad, _cell.Y)); } // v011b note 9: the tutorial points at the Engineers' card
            }
            c.Labels.Keep(l, new Vector2(r.X + ArrowWide - l.X, _cell.Y));
        }
        var line = new Vector2(_ui.X / 2, MathF.Min(y, TabAt.Y) - 26); var words = _now < _saidUntil ? _said : Help(); if (words == "") return; var wide = words.Length * 7.4f + 24; ui.Box(line - new Vector2(wide / 2, 3), new Vector2(wide, 24), Dark, 4); c.Labels.Keep(line - new Vector2(wide / 2, 3), new Vector2(wide, 24)); ui.TextAt(line, words, _now < _saidUntil ? Orange : White, 15, true);
    }

    /// <summary>Where the k-th card of the strip is drawn when the strip stands at y (window points).</summary>
    private Vector2 CardPlace(int k, float y, float pad = 2) => new(_stripAt.X + (k - _first) * _cell.X + pad, y);
    /// <summary>Item 11's check: the place of the first card shown, when the strip is up; null when it is hidden.</summary>
    public Vector2? FirstCard => _shown > 0 && _cells > 0 ? CardPlace(_first, StripY) : null;
    /// <summary>Note 6 (v0.1.1): the tutorial keeps the strip of cards up while a step points at it.</summary>
    public static bool HoldStrip { get; set; } // static: the tutorial, another part, sets it (v0.1.1 tutorial W3)

    /// <summary>One card: the colour of what they do, a small picture of what they are (v0.1.1b, tutorial-run note 3: a rifleman for a rifle squad, the Engineers, the Construction
    /// Vehicle, the Sower, the Ox, the howitzer tank, a gun), the number (GT for a gun truck, CV for a Construction Vehicle), how many stand, "x3" for three squads joined, up to 3 bars
    /// of veterancy, C for the commander, the Hold fire icon while they hold their fire (it was a red dot nobody could read), and bars of ammunition and nerve.</summary>
    private void Card(IUi ui, in GroupInfo g, Vector2 at, Vector2 size, string picture = "")
    {
        var mine = _chosen.Contains(g.Number); if (mine) ui.Box(at - new Vector2(2, 2), size + new Vector2(4, 4), Partial(g.Number) ? Quiet : White, 4); /* men of it in hand: a faint frame */ ui.Box(at, size, mine ? new Vector4(0.03f, 0.028f, 0.025f, 1) : g.Number == _stripOver ? new Vector4(0.06f, 0.06f, 0.06f, 0.85f) : Dark, 3);
        ui.Box(at, new Vector2(size.X, 3), State(g)); var name = Guns(g) ? g.Kind == GroupKind.Howitzers ? "Guns" : "Mort" : g.Kind == GroupKind.Vehicle ? Pick(GtNames, g.Number) : g.Kind == GroupKind.Plough ? Pick(PlNames, g.Number) : g.Kind == GroupKind.Engineers && g.Team > 0 ? Pick(TeamShort, g.Team - 1) : g.Kind == GroupKind.Medics && g.Team > 0 ? Pick(MedicShort, g.Team - 1) : g.Kind == GroupKind.Household ? Num(g.Number - _firstNest + 1) /* v0.2.1: a nest's own count from 1 */ : Num(g.Number + 1);
        var real = ui as Ui; var x = 4f; if (real is not null && picture != "" && real.HasIcon(picture)) { real.Icon(picture, at + new Vector2(2, 3), 16); x = 20; }
        ui.TextAt(at + new Vector2(x, 4), name, g.Player && _me == Side.Humans ? Orange : White, 13); /* v0.2.1: every nest of a war is the cheat's "Player"; the bug player's are simply theirs */ var count = Num(g.Able); var countAt = size.X - 4 - (real?.Measure(count, 13) ?? count.Length * 7.5f); ui.TextAt(at + new Vector2(countAt, 4), count, White, 13);
        // v011b note 38: the number key it is on (Ctrl+1 makes "Squad 14", on key 1), in amber between its name and its count, where it fits.
        if (KeyOf(g.Number) is >= 0 and var key) { var keyAt = countAt - 4 - (real?.Measure(KeyNames[key], 11) ?? 7); if (keyAt > x + (real?.Measure(name, 13) ?? name.Length * 7.5f) + 2) ui.TextAt(at + new Vector2(keyAt, 6), KeyNames[key], Amber, 11); }
        for (var k = 0; k < Math.Clamp(g.Level, 0, 3); k++) ui.Box(at + new Vector2(size.X - 9 - k * 6, 21), new Vector2(4, 2.5f), Amber, 0); // veterancy: earned in battle, never bought
        if (g.Squads > 1) ui.TextAt(at + new Vector2(4, 15), Pick(Times, g.Squads), White with { W = 0.75f }, 11); if (g.Aide > 0) ui.TextAt(at + new Vector2(size.X / 2 + 4, 16), "C", Teal, 11, true); /* the AI commander has them */
        if (g.HoldsFire) { var held = new Vector2(at.X + 22, at.Y + 15); if (real is not null && real.HasIcon("order.holdfire")) real.Icon("order.holdfire", held, 10, g.Suspended ? new Vector4(0.6f, 0.6f, 0.6f, 0.6f) : null); else ui.Box(held + new Vector2(3, 3), new Vector2(4, 4), g.Suspended ? Grey : Red, 1); }
        Bar(26, g.Ammo, g.Ammo < 0.25f ? Red : White with { W = 0.55f }); if (g.Able < g.Full) ui.Box(at + new Vector2(4, size.Y - 1), new Vector2((size.X - 8) * g.Able / Math.Max(1, g.Full), 1.5f), Palette.Share(g.Able / (float)Math.Max(1, g.Full))); /* v0.1.2 (rtsui, gap 30): how many still stand */ Bar(30, g.Nerve, g.Nerve < 0.5f ? Red : Amber with { W = 0.6f });
        void Bar(float y, float part, Vector4 colour) { ui.Box(at + new Vector2(4, y), new Vector2(size.X - 8, 3), new Vector4(0.1f, 0.1f, 0.1f, 0.8f)); ui.Box(at + new Vector2(4, y), new Vector2((size.X - 8) * Math.Clamp(part, 0.02f, 1), 3), colour); }
    }
    /// <summary>v011b note 38: the first number key (1 to 9, then 0) the group is saved on; -1 when none. No allocation: it walks the saved arrays.</summary>
    private int KeyOf(int group) { for (var n = 1; n <= 10; n++) { var k = n % 10; if (_saved[k] is { } kept && Array.IndexOf(kept, group) >= 0) return k; } return -1; }
    private static readonly string[] KeyNames = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
    /// <summary>v0.1.1b (note 3): a group's picture on the icon sheet: the rifleman for a rifle squad (the owner: one rifleman), the Engineers, the Construction Vehicle, each vehicle its own, a gun.</summary>
    private string KindPicture(PlayContext c, in GroupInfo g) => g.Kind switch
    {
        GroupKind.Squad => "card.make.squad", GroupKind.Household => "card.bug.hurrier" /* v0.2.1: the bug player's nests */, GroupKind.Engineers => "card.make.engineers", GroupKind.Medics => "card.make.medics", GroupKind.Plough => "card.make.plough", GroupKind.Howitzers => "good.howitzer", GroupKind.Mortars => "good.mortar",
        GroupKind.Vehicle => VehicleOf(c, g.Number) switch { 1 => "card.recipe.gun_truck", 2 => "card.recipe.gun_tank", 3 => "card.recipe.ox", 4 => "card.recipe.thatch" /* v0.3.4 (v034-thatch) */, _ => "card.make.transport" }, _ => "",
    };
    private static readonly string[] GtNames = Enumerable.Range(1, 256).Select(n => $"GT{n}").ToArray(), PlNames = Enumerable.Range(1, 256).Select(n => $"CV{n}").ToArray(), Times = Enumerable.Range(0, 129).Select(n => $"x{n}").ToArray(), PloughNames = Enumerable.Range(1, 256).Select(n => $"Construction Vehicle {n}").ToArray(), VehicleNames = Enumerable.Range(1, 256).Select(n => $"Vehicle {n}").ToArray() /* v0.3.10 (v0310-hand): ready made, for a panel that asks each frame */;
    private static string Pick(string[] names, int n) => names[Math.Clamp(n, 0, names.Length - 1)];

    private static Vector4 State(in GroupInfo g) => g.Doing switch { "Pinned down" or "Hand to hand" /* v0.3.2 (playtest, item 7) */ or "Running" or "Routed" /* v0.3.9 (v039-chain) */ or "No shells" => Red, "Holding" or "On watch" or "In reserve" or "Ready" or "Looking for a target" => Green, "Moving" or "Falling back" or "Attacking" or "Charging" or "Laying" => White, _ => Amber };

    /// <summary>Item 31: the line at the top while the camera follows something.</summary>
    private void DrawFollow(PlayContext c, IUi ui) { if (!Following) return; var wide = _followWords.Length * 7.4f + 24; var at = new Vector2(_ui.X / 2 - wide / 2, 58); c.Labels.Keep(at, new Vector2(wide, 24)); ui.Box(at, new Vector2(wide, 24), Dark, 4); ui.TextAt(at + new Vector2(wide / 2, 4), _followWords, White, 15, true); }

    private const string HelpWalk = "Right click: go there.  Right-drag: line them up", HelpGuns = "Right click: a short fire mission there"; private string _menHelp = ""; private int _menHelpN = -1;
    private bool Waiting() { foreach (var k in _chosen) if (Find(k) is >= 0 and var i && _g[i].Player && _g[i].Doing == "Ready") return true; return false; }

    /// <summary>One line that says what the hands will do now.</summary>
    private string Help()
    {
        if (_hand == Hand.AideGoal) return "Click where the commander advances to.  Right click or Esc: toward the Hive";
        switch (_hand)
        {
            case Hand.WalkEnd: return WalkEndHelp; // v0.3.2 (v032-guns)
            case Hand.Call: return CallHelp(_callAim); // v0.3.10 (v0310-hand)
            case Hand.Aim: if (!_smoke && _aimShape != AimShape.Field) return ShapeHelp(); return _smoke ? "Drag a line for the smoke.  Esc or right click: cancel" : _size switch { FireSize.Short => "Drag a line where the shells fall.  Now: short (G: longer)  Esc or right click: cancel", FireSize.Full => "Drag a line where the shells fall.  Now: long (G: until stopped)  Esc or right click: cancel", _ => "Drag a line where the shells fall.  Now: until stopped (G: short)  Esc or right click: cancel" };
            case Hand.Draw: return !_smoke && _aimShape == AimShape.Walk ? WalkDrawHelp : "Wider is thinner. Let go to fire.  Right click: cancel"; case Hand.Sure: return "Our own people are in there. Hold one second to fire anyway.  Right click: cancel"; case Hand.Move: return _armedKind switch { OrderKind.FireMission => _holdArmed ? "Hold line: click where they fire, or drag a line.  Esc: cancel" : "Click where they fire, or drag a line.  Esc: cancel", OrderKind.Attack => "Click or drag where they attack.  Esc: cancel", OrderKind.Patrol => "Click the other end of the patrol.  Esc: cancel", OrderKind.Fetch => "Click a supply depot.  Esc: cancel", OrderKind.TakeAlive => "Click a bug warren.  Esc: cancel", /* v0.3.5 (v035-raid) */ OrderKind.Unload => "Click where it goes.  Esc: cancel", _ => "Click where they go, or drag a line.  Esc: cancel" }; case Hand.Box: return "Let go to select everybody inside";
        }
        if (_hand == Hand.Right && _rEnter) return "Let go: they go in.  Drag: the line they stand on.  Left click: cancel"; if (_hand == Hand.Right && _rWant != Want.None) return "Let go: they do it.  Left click: cancel";
        if (_hand == Hand.Right) return _faceMode ? "Drag the way they face, then let go" : "Drag: the line they stand on. Let go: they go. Left click: cancel";
        if (_hand == Hand.Armed) return "Drag a line, or let go";
        if (_hand == Hand.MendBox) return "Drag over hurt buildings.  Esc: cancel"; // v0.3.2 (v032-workers, G24)
        if (_stripOver >= 0 && Find(_stripOver) is >= 0 and var i) return Label(i); if (_workers) return "Labourers.  Right click: send them"; // v0.3.2 (v032-workers, G02)
        if (_airHand != 0) return CraftHelp(); /* v0.3.10 (v0310-hand) */ if (_chosen.Count == 0 && _menN == 0 && _truckN == 0) return ""; // v0.1.8 (ui, item 2): the hover over the man says what he is doing; the hint line no longer says it a second time
        // v0.1.1b (tutorial-run note 7, the owner: keys belong on the Keys page and the buttons, not in a hint line): only what the mouse does.
        if (_menN > 0) { if (_menHelpN != _menN) { _menHelpN = _menN; _menHelp = _menN == 1 ? "One man.  Right click: go there" : $"{_menN} men.  Right click: go there"; } return _menHelp; }
        if (!HasWalkers() && Waiting()) return "Guns ready.  Right click: a short fire mission there"; return HasWalkers() ? HelpWalk : HelpGuns;
    }
}
