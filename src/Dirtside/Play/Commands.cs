using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The player's hands: selecting squads and guns, sending them, and drawing artillery on the ground. It only reads the battle and gives
/// <see cref="Order"/>s; what it shows is in CommandsDraw.cs.
/// </summary>
public sealed partial class Commands : IPlayPart
{
    private enum Hand { Free, Box, Move, Aim, Draw, Sure,
        /// <summary>The right button is down on the ground: a click, or ghosts on a line (CommandsOrders.cs).</summary>
        Right,
        /// <summary>The left button is down after M, A or P.</summary>
        Armed,
        /// <summary>Before the war: the button held on the target for one second.</summary>
        Hold,
        /// <summary>Handing squads to the AI commander in Advance: one click for its goal (CommandsAide.cs).</summary>
        AideGoal }
    private const float ClickPixels = 7, DoubleClick = 0.35f, HoldSeconds = 1;

    private readonly GroupInfo[] _g = new GroupInfo[512]; private int _n; private readonly SortedSet<int> _chosen = []; [Kept] private readonly int[][] _saved = new int[10][]; private readonly Dictionary<int, (int Body, Vector2 At)> _chase = []; private readonly List<int> _drop = [], _walkers = [];
    private Hand _hand; private Vector2 _press, _mouse; private Vector2? _from, _at; private FireSize _size; private bool _smoke, _shift, _pressOnGround; private float _held, _now, _lastClick = -9, _lastNumber = -9, _saidUntil, _chaseAt; private int _clicked = -1, _number = -1, _over = -1; private string _said = "";
    private readonly List<Order> _fires = []; private readonly List<int> _lent = []; private readonly List<Order> _next = []; private readonly float[] _rank = new float[512];

    public string Name => "Commanding";
    public int Order => 60;
    /// <summary>For the page of keys in the menu.</summary>
    public IReadOnlyList<(string Key, string What)> Keys => KeyList(_map);
    private KeyMap _map = new();

    /// <summary>The numbers of the groups in hand.</summary>
    public IReadOnlyCollection<int> Chosen => _chosen;

    public Commands(PlayContext c)
    {
        _n = c.Battle.CopyGroups(_g); c.Chosen = _chosen; c.Send = (to, _) => { if (_chosen.Count == 0) { Say("Nobody is selected. Click a soldier or drag a box first"); return false; } if (!HasWalkers()) { Say("Guns stay where they are"); return false; } Go(c, OrderKind.Move, to); return true; }; Array.Fill(_rank, 1e6f); _map = c.Map; _inWar = c.Battle is IWar { AtWar: true };
        // The strip stands as the squads do when one looks at the bugs: the front from left to right, then who is out in front, then the reserve.
        for (var i = 0; i < _n; i++) if (_g[i].Kind is GroupKind.Squad or GroupKind.Vehicle) _rank[_g[i].Number] = c.War is not null ? _g[i].Number : (_g[i].X < -25 ? 2000 : _g[i].X > 35 ? 4000 : 0) - _g[i].Z; // in a war: by number, there is no "west"
    }

    /// <summary>The developer panel can give the player the bugs too.</summary>
    private static bool _bugs;
    private static bool Mine(in GroupInfo g) => g.Side == Side.Humans || _bugs;
    private static bool Guns(in GroupInfo g) => g.Kind is GroupKind.Howitzers or GroupKind.Mortars;
    private int Find(int number) { for (var i = 0; i < _n; i++) if (_g[i].Number == number) return i; return -1; }
    private void Say(string words) { _said = words; _saidUntil = _now + 3.5f; }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _bugs = c.Battle is ICheatable { } k2 && k2.On(CheatKind.CommandBugs); _n = c.Battle.CopyGroups(_g); _drop.Clear(); foreach (var k in _chosen) if (Find(k) is var i && (i < 0 || _g[i].Able == 0 || !Mine(_g[i]))) _drop.Add(k); foreach (var k in _drop) _chosen.Remove(k); Return(c);
        if (c.Direct != DirectView.None) { _hand = Hand.Free; _fires.Clear(); _ghostN = _planN = 0; _over = -1; _want = Want.None; return; } // driving a body by hand: the commander's hands stand down (DirectPart.cs)
        _mouse = input.Mouse; _shift = input.Shift; _at = input.OverPanel ? null : c.Ground(input.Mouse); _over = -1; Chase(c); StripTick(input);
        var strip = _hand is Hand.Free or Hand.Move && Strip(c, input); Press(c, input); _want = Want.None; if (strip) return;
        if (_hand == Hand.Free && !input.OverPanel) Hover(c, input.Mouse, input.RightPressed); // what a right click here does now: the badge and RightDown read the same answer
        switch (_hand)
        {
            case Hand.Aim or Hand.Draw or Hand.Sure: Artillery(c, input); break;
            case Hand.Move: ArmedPress(c, input); break;
            case Hand.Armed: ArmedHeld(c, input); break;
            case Hand.Right: RightHeld(c, input); break;
            case Hand.Hold: HoldOn(c, input); break;
            case Hand.AideGoal: AideGoal(c, input); break;
            case Hand.Box: if (!input.LeftDown || input.LeftReleased) { Choose(c, input); _hand = Hand.Free; Take(input); } break;
            default:
                if (!input.OverPanel) { _over = _wantUnder; if (input.LeftPressed) { _press = input.Mouse; _hand = Hand.Box; input.LeftPressed = false; if (input.LeftReleased) { Choose(c, input); _hand = Hand.Free; } } else if (input.RightPressed && _chosen.Count > 0) { RightDown(c, input); input.RightPressed = false; } else if (input.RightPressed && _want == Want.Rally) { Rally(c); input.RightPressed = false; } else if (input.RightPressed) Say(c.ChosenBuilding >= 0 ? "This building sends nobody out: only the ship and the gun works have a meeting point" : "Nobody is selected. Click a soldier or drag a box first"); } break;
        }
        Selected(c);
    }

    private static void Take(PlayInput i) => i.LeftPressed = i.LeftReleased = i.RightPressed = i.RightReleased = false;

    private void Press(PlayContext c, PlayInput input)
    {
        var m = c.Map; _map = m; Taps(c, input);
        if (input.Pressed.Contains(m["artillery"]) && !input.Ctrl && !input.Alt && !c.BarOpen)
        {
            input.Take(m["artillery"]); _saidUntil = 0; if (_hand is Hand.Aim or Hand.Draw or Hand.Sure && _smoke == input.Shift) { _size = (FireSize)(((int)_size + 1) % 3); if (_hand == Hand.Sure) _hand = Hand.Aim; }
            else if (!AnyGuns()) Say("There are no guns left to fire"); else { _smoke = input.Shift; if (_hand != Hand.Draw) { _hand = Hand.Aim; _from = null; } }
        }
        if (_hand == Hand.AideGoal && input.Pressed.Contains("Escape")) { input.Take("Escape"); AideAdvance(c, null); return; } // Esc: towards the default goal
        if (_hand != Hand.Free && input.Pressed.Contains("Escape")) { input.Take("Escape"); _hand = Hand.Free; _fires.Clear(); _ghostN = _planN = 0; return; }
        for (var k = 1; k <= 9; k++)
        {
            var name = NumberNames[k]; if (!input.Pressed.Contains(name)) continue; input.Take(name);
            if (input.Ctrl) { _saved[k] = [.. _chosen]; c.Deeds.Did("group save"); Say(_chosen.Count == 0 ? $"Number {k} is empty now" : $"{k} now brings these back"); continue; }
            if (input.Shift) { _saved[k] = [.. (_saved[k] ?? []).Union(_chosen)]; c.Deeds.Did("group add"); Say($"Added to {k}"); continue; } // Shift+number: the selection is added to the group (CONTROLS.md)
            if (_saved[k] is not { Length: > 0 } kept) { Say($"Nothing is on {k} yet. Select squads, then press Ctrl+{k}"); continue; } _chosen.Clear(); foreach (var s in kept) if (Find(s) is >= 0 and var i && _g[i].Able > 0) _chosen.Add(s); _seek = true; c.Deeds.Did("group pick"); if (_number == k && _now - _lastNumber < DoubleClick) GoSee(c); _number = k; _lastNumber = _now;
        }
        if (input.Ctrl && input.Take("A")) { _hand = Hand.Free; _chosen.Clear(); for (var i = 0; i < _n; i++) if (_g[i] is { Side: Side.Humans, Kind: GroupKind.Squad or GroupKind.Vehicle or GroupKind.Howitzers or GroupKind.Mortars, Able: > 0 }) _chosen.Add(_g[i].Number); _seek = true; c.Deeds.Did("select army"); }
        if (input.Ctrl && input.Take("U")) AideKey(c); // in a war: the AI commander's strip (CommandsAide.cs); in a battle: back to the computer
        if (input.Ctrl || input.Alt || c.BarOpen) return; // Ctrl or Alt held: plain letters do nothing; the build bar's letters are its own
        if (input.Take(m["idle.squad"])) Idle(c, false); if (input.Take(m["idle.engineers"])) Idle(c, true); if (input.Take(m["next"])) NextKind(c);
        if (input.Take(m["join"])) JoinChosen(c); if (input.Take(m["part"])) PartChosen(c); // J and K: squads of one kind fight as one, and apart again (CommandsIntent.cs)
        foreach (var (deed, shape) in Shapes) if (input.Take(m[deed])) Form(c, shape);
        foreach (var deed in OrderDeeds) { var key = m[deed]; if (!input.Pressed.Contains(key)) continue; if (Tapped(m, deed)) { input.Take(key); _tapDeed = deed; _tapKey = key; _tapAt = _now; continue; } input.Take(key); Do(c, deed, input.Shift); }
    }
    /// <summary>Order keys; the taps of Classic come through <see cref="Taps"/>.</summary>
    private static readonly string[] OrderDeeds = ["move", "attack", "stop", "hold", "holdfire", "patrol", "back"];
    private static readonly (string Deed, Sim.Formation? Shape)[] Shapes = [("line", Sim.Formation.Line), ("loose", Sim.Formation.Loose), ("column", Sim.Formation.Column), ("ring", Sim.Formation.Ring)];
    private static readonly string[] NumberNames = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];

    /// <summary>Somebody in hand walks (not guns). Read over the groups, not the set: going through a SortedSet makes garbage every frame.</summary>
    private bool HasWalkers() { if (_chosen.Count == 0) return false; for (var i = 0; i < _n; i++) if (!Guns(_g[i]) && _chosen.Contains(_g[i].Number)) return true; return false; }
    private bool AnyGuns() { for (var i = 0; i < _n; i++) if (Mine(_g[i]) && Guns(_g[i]) && _g[i].Able >= 2) return true; return false; }
    private void All(PlayContext c, OrderKind kind, bool then = false) { _hand = Hand.Free; foreach (var k in _chosen) { if (Find(k) is not (>= 0 and var i) || kind == OrderKind.Back && Guns(_g[i])) continue; _chase.Remove(k); _lent.Remove(k); _next.RemoveAll(o => o.Group == k); Give(c, new Order(kind, k, Then: then && !Guns(_g[i]))); } }

    // ---- choosing ----

    /// <summary>Our group under the mouse, or -1; and the body there, of any side.</summary>
    private int Under(PlayContext c, Vector2 mouse, out int body)
    {
        if (Ours(c, mouse) is >= 0 and var own) { body = own; return c.Battle.GroupOf(own); } body = c.Pick(mouse, 16); if (body >= 0 && c.Battle.GroupOf(body) is >= 0 and var g && Find(g) is >= 0 and var i && Mine(_g[i])) return g; if (c.Ground(mouse) is not { } at) return -1;
        // A gun is as good as its crew.
        foreach (ref readonly var p in c.Battle.Places) { if (p.Side != Side.Humans || (p.X - at.X) * (p.X - at.X) + (p.Z - at.Y) * (p.Z - at.Y) > 9) continue; var kind = GunKind(c, p); if (kind is { } k) for (var n = 0; n < _n; n++) if (_g[n].Kind == k && _g[n].Able > 0) return _g[n].Number; }
        return -1;
    }
    /// <summary>Our own body nearest the mouse: in a crush a bug is often nearer, and nobody clicks to select that.</summary>
    private int Ours(PlayContext c, Vector2 mouse)
    {
        if (_eye == default || _bugs) return -1; var best = -1; var least = 16f * 16; foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act is Act.Dead or Act.Wounded || c.Battle.GroupOf(b.Id) < 0) continue; var at = Where(c, b); var v = Vector4.Transform(c.Live.Place(at.X, at.Y, b.Lift + 0.9f), _eye); if (v.W < 0.3f) continue;
            var d = Vector2.DistanceSquared((new Vector2(v.X, v.Y) / v.W / _share + Vector2.One) / 2 * _ui, mouse); if (d < least) { least = d; best = b.Id; }
        }
        return best;
    }
    private static GroupKind? GunKind(PlayContext c, in PlaceView p) => c.Battle.Kinds[p.Kind].Name switch { "gun_howitzer" => GroupKind.Howitzers, "gun_mortar" => GroupKind.Mortars, _ => null };

    private void Choose(PlayContext c, PlayInput input)
    {
        if (Vector2.Distance(_press, input.Mouse) < ClickPixels) { if (!input.OverPanel && !Sign(c, input)) { var who = Under(c, input.Mouse, out _); Click(c, who, input.Shift, false); if (!input.Shift || who >= 0) c.ChosenBuilding = who < 0 && _at is { } at ? House(c, at) : -1; } return; }
        if (c.Marks is { } marks) { _marked.Clear(); marks.Within(_press, input.Mouse, _marked); }
        if (!input.Shift) _chosen.Clear(); c.ChosenBuilding = -1; foreach (var g in _marked) _chosen.Add(g); Span<Vector2> q = stackalloc Vector2[4]; if (!Corners(c, _press, input.Mouse, q)) return;
        foreach (ref readonly var b in c.Battle.Bodies) if ((b.Side == Side.Humans || _bugs) && b.Act is not (Act.Dead or Act.Wounded) && Within(q, new Vector2((float)b.X, (float)b.Z)) && c.Battle.GroupOf(b.Id) is >= 0 and var g) _chosen.Add(g);
    }

    private readonly List<int> _marked = [];
    /// <summary>A click on a sign takes all it stands for; a second one goes there.</summary>
    private bool Sign(PlayContext c, PlayInput input)
    {
        _marked.Clear(); if (c.Marks is null || !c.Marks.Under(input.Mouse, _marked, out var house)) return false; var id = _marked.Count > 0 ? _marked[0] : house >= 0 ? -2 - house : -1; var twice = id != -1 && id == _clicked && _now - _lastClick < DoubleClick; _clicked = id; _lastClick = _now;
        if (twice && _at is { } at) { c.Go(at, MathF.Min(c.Camera.ViewWidthMetres, 160)); return true; } if (_marked.Count == 0) { if (!input.Shift) { _chosen.Clear(); c.ChosenBuilding = house; } return true; }
        c.ChosenBuilding = -1; var all = true; foreach (var g in _marked) all &= _chosen.Contains(g); if (!input.Shift) _chosen.Clear(); foreach (var g in _marked) if (input.Shift && all) _chosen.Remove(g); else _chosen.Add(g); return true;
    }
    /// <summary>Our building on this spot, or -1.</summary>
    private static int House(PlayContext c, Vector2 at)
    {
        if (c.Sight is not { } s) return -1; foreach (ref readonly var b in s.Buildings)
        {
            if (b.Side != Side.Humans || b.Ruin || b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; float dx = at.X - b.X, dz = at.Y - b.Z; var (sin, cos) = MathF.SinCos(b.Yaw); if (MathF.Abs(dx * cos - dz * sin) < MathF.Max(1.5f, k.HalfWide) + 1.2f && MathF.Abs(dx * sin + dz * cos) < MathF.Max(1.5f, k.HalfDeep) + 1.2f) return b.Number;
        }
        return -1;
    }

    private void Click(PlayContext c, int group, bool add, bool see)
    {
        var twice = group >= 0 && group == _clicked && _now - _lastClick < DoubleClick; _clicked = group; _lastClick = _now; if (group < 0) { if (!add) _chosen.Clear(); return; }
        if (twice) { if (see) { GoSee(c, group); return; } var kind = _g[Find(group)].Kind; for (var i = 0; i < _n; i++) if (Mine(_g[i]) && _g[i].Kind == kind && _g[i].Able > 0) _chosen.Add(_g[i].Number); return; }
        if (!add) { _chosen.Clear(); _chosen.Add(group); } else if (!_chosen.Remove(group)) _chosen.Add(group);
    }

    /// <summary>The ground under the four corners of a rectangle on the window. Corners in the sky are drawn in until they meet ground.</summary>
    private static bool Corners(PlayContext c, Vector2 a, Vector2 b, Span<Vector2> into)
    {
        var mid = new Vector2((a.X + b.X) / 2, MathF.Max(a.Y, b.Y)); for (var k = 0; k < 4; k++)
        {
            var p = new Vector2(k is 0 or 3 ? a.X : b.X, k < 2 ? a.Y : b.Y); Vector2? at = null; for (var t = 0f; t < 1 && at is null; t += 0.1f) at = c.Ground(Vector2.Lerp(p, mid, t)); if (at is not { } g) return false; into[k] = g;
        }
        return true;
    }
    private static bool Within(ReadOnlySpan<Vector2> q, Vector2 p) { var inside = false; for (int i = 0, j = 3; i < 4; j = i++) if (q[i].Y > p.Y != q[j].Y > p.Y && p.X < (q[j].X - q[i].X) * (p.Y - q[i].Y) / (q[j].Y - q[i].Y) + q[i].X) inside = !inside; return inside; }

    private void GoSee(PlayContext c, int group = -1) { float x = 0, z = 0; var n = 0; foreach (var k in _chosen) if ((group < 0 || k == group) && Find(k) is >= 0 and var i) { x += _g[i].X; z += _g[i].Z; n++; } if (n == 0 && group >= 0) { x = _g[Find(group)].X; z = _g[Find(group)].Z; n = 1; } if (n > 0) c.Camera.Focus = c.Live.Place(x / n, z / n); }

    // ---- sending ----

    /// <summary>Squads side by side across the way they go, many of them in several rows so that they stay together. Guns stay.</summary>
    private void Go(PlayContext c, OrderKind kind, Vector2 to, int bug = -1, bool then = false, bool send = true)
    {
        if (Walkers(int.MaxValue) == 0) return; if (kind == OrderKind.Move && _g[_walkers[0]].Side == Side.Bugs) kind = OrderKind.Attack; // bugs in hand (a cheat): a nest only knows attacking
        _planN = Spread(_plan, kind, to, then); for (var p = 0; p < _planN; p++) { var k = _plan[p].Group; _chase.Remove(k); if (bug >= 0) _chase[k] = (bug, new Vector2(_plan[p].X, _plan[p].Z) - to); }
        if (!send) return; Ghosts(c); SendPlan(c); _sent = to; _sentAt = _now; _sentWar = kind == OrderKind.Attack;
    }

    /// <summary>The groups in hand that walk, at most so many, into <see cref="_walkers"/> (places in <see cref="_g"/>). Read over the groups: no garbage.</summary>
    private int Walkers(int most)
    {
        _walkers.Clear(); if (_chosen.Count == 0) return 0; for (var i = 0; i < _n && _walkers.Count < most; i++) if (!Guns(_g[i]) && _chosen.Contains(_g[i].Number)) _walkers.Add(i); return _walkers.Count;
    }

    /// <summary>One order for each of <see cref="_walkers"/>: side by side across the way they go, in rows when they are many. Changes nothing else and makes no garbage.</summary>
    private int Spread(Span<Order> into, OrderKind kind, Vector2 to, bool then)
    {
        var many = _walkers.Count; if (many == 0) return 0; var mid = Vector2.Zero; foreach (var i in _walkers) mid += new Vector2(_g[i].X, _g[i].Z); mid /= many;
        var way = to - mid; var side = way.Length() < 8 ? new Vector2(0, 1) : Vector2.Normalize(new Vector2(-way.Y, way.X)); var all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_walkers); _sortDir = side; _sortBack = false; all.Sort(_byDir);
        var on = way.Length() < 8 ? new Vector2(-1, 0) : Vector2.Normalize(way); var rows = many <= 4 ? 1 : (int)MathF.Ceiling(many / MathF.Ceiling(MathF.Sqrt(many * 1.25f))); var wide = (many + rows - 1) / rows;
        _sortDir = on; _sortBack = true; for (var n = 0; n < many; n += rows) all.Slice(n, Math.Min(rows, many - n)).Sort(_byDir);
        var made = 0; for (var n = 0; n < many && made < into.Length; n++) { var p = to + side * ((n / rows - (wide - 1) / 2f) * 20) + on * (((rows - 1) / 2f - n % rows) * 14); into[made++] = new Order(kind, _g[_walkers[n]].Number, p.X, p.Y, Shape: ShapeNow, Then: then); }
        return made;
    }
    /// <summary>The one way of sorting groups along a direction, made once (a lambda for each sort would be garbage every frame of a drag).</summary>
    private Vector2 _sortDir; private bool _sortBack; private Comparison<int>? _byDirMade; private Comparison<int> _byDir => _byDirMade ??= ByDir;
    private int ByDir(int a, int b) { var d = Vector2.Dot(new(_g[a].X, _g[a].Z), _sortDir).CompareTo(Vector2.Dot(new(_g[b].X, _g[b].Z), _sortDir)); return _sortBack ? -d : d; }
    private Vector2 _sent; private float _sentAt = -9; private bool _sentWar;

    /// <summary>Who was sent at one bug is sent on as it moves.</summary>
    private void Chase(PlayContext c)
    {
        if (_chase.Count == 0 || _now - _chaseAt < 1) return; _chaseAt = _now; _drop.Clear(); foreach (var (k, (body, off)) in _chase)
        {
            var found = false; foreach (ref readonly var b in c.Battle.Bodies)
            {
                if (b.Id != body) continue; found = b.Act != Act.Dead; var p = new Vector2((float)b.X, (float)b.Z) + off; if (found && Find(k) is >= 0 and var i && Vector2.Distance(p, new(_g[i].ToX, _g[i].ToZ)) > 12 && Vector2.Distance(p, new(_g[i].X, _g[i].Z)) > 35) Give(c, new Order(OrderKind.Attack, k, p.X, p.Y)); break;
            }
            if (!found) _drop.Add(k);
        }
        foreach (var k in _drop) _chase.Remove(k);
    }

    // ---- artillery ----

    private void Artillery(PlayContext c, PlayInput input)
    {
        if (input.RightPressed) { _hand = Hand.Free; _fires.Clear(); Take(input); return; }
        switch (_hand)
        {
            case Hand.Aim: if (input.LeftPressed && _at is { } a) { _from = a; _press = input.Mouse; _hand = Hand.Draw; Aim(c, a); if (input.LeftReleased) Fire(c, a); Take(input); } else if (_at is { } p) { _from = null; Aim(c, p); } else _fires.Clear(); break;
            case Hand.Draw: if (_at is { } b) Aim(c, b); if (input.LeftReleased || !input.LeftDown) { Fire(c, null); Take(input); } break;
            case Hand.Sure: // Our own are inside: only a hand that stays on it for a second fires.
                if (input.LeftPressed) { _pressOnGround = _at is not null; _press = input.Mouse; _held = 0; } if (!input.LeftDown) { _held = 0; _pressOnGround = false; } else if (_pressOnGround) { _held += input.Dt; if (Vector2.Distance(_press, input.Mouse) > 25 && c.Ground(_press) is { } n) { _from = n; _hand = Hand.Draw; } else if (_held >= HoldSeconds) Shoot(c); } Take(input); break;
        }
    }

    /// <summary>The orders as they would be given now: by the guns in hand, or the howitzers, or the mortars if those can't.</summary>
    private void Aim(PlayContext c, Vector2 to)
    {
        _fires.Clear(); var a = _from ?? to; foreach (var k in _chosen) if (Find(k) is >= 0 and var i && Guns(_g[i])) _fires.Add(FireOrder(k, a, to)); if (_fires.Count > 0) return;
        foreach (var kind in (ReadOnlySpan<GroupKind>)[GroupKind.Howitzers, GroupKind.Mortars]) for (var i = 0; i < _n; i++) if (Mine(_g[i]) && _g[i].Kind == kind && _g[i].Able >= 2) { var o = FireOrder(_g[i].Number, a, to); if (_fires.Count == 0) _fires.Add(o); else if (c.Battle.Guess(o).Can && (!c.Battle.Guess(_fires[0]).Can || Later(c, _fires[0]) && !Later(c, o))) _fires[0] = o; }
    }
    /// <summary>These guns still have shells to send where they were told before: this comes after it. A new order would otherwise undo the old one, and who clicks fast would never see a shell.</summary>
    private bool Later(PlayContext c, in Order o) { if (o.Kind != OrderKind.Fire || c.Battle.Firing(o.Group) is not { Busy: true, Smoke: false, Left: >= 0 }) return false; var n = 0; foreach (var w in _next) if (w.Group == o.Group) n++; return n < 4; }
    private Order FireOrder(int group, Vector2 a, Vector2 b) => new(_smoke ? OrderKind.Smoke : OrderKind.Fire, group, a.X, a.Y, b.X, b.Y, (int)_size);

    private void Fire(PlayContext c, Vector2? to)
    {
        if (to is { } t) Aim(c, t); var can = false; var ours = 0; var why = "No guns"; foreach (var o in _fires) { var g = c.Battle.Guess(o); if (g.Can) { can = true; ours += g.Ours; } else why = g.Why; }
        if (!can) { Say(why); _hand = Hand.Aim; _from = null; return; } if (ours > 0 && !_smoke) { _hand = Hand.Sure; _held = 0; _pressOnGround = false; return; } Shoot(c);
    }

    /// <summary>Guns nobody had selected go back to the computer when they have fired what was asked, so they don't stand idle for the rest of the battle.</summary>
    private void Return(PlayContext c)
    {
        for (var i = 0; i < _next.Count; i++) if (_next[i] is var o && !c.Battle.Firing(o.Group).Busy) { _next.RemoveAt(i); Give(c, o); return; }
        for (var i = _lent.Count - 1; i >= 0; i--) if (!c.Battle.Firing(_lent[i]).Busy) { Give(c, new Order(OrderKind.Auto, _lent[i])); _lent.RemoveAt(i); }
    }

    private void Shoot(PlayContext c)
    {
        foreach (var o in _fires)
        {
            var later = Later(c, o); if (later) _next.Add(o); else { _next.RemoveAll(w => w.Group == o.Group); Give(c, o); } var mine = _chosen.Contains(o.Group) || Find(o.Group) is >= 0 and var i && _g[i].Player && !_lent.Contains(o.Group); if (!mine && !_lent.Contains(o.Group)) _lent.Add(o.Group); if (later) Say("These guns do this next, after what is on its way"); else if (!mine && _size != FireSize.UntilTold) Say("On its way. After this the computer commands these guns again");
        }
        _hand = Hand.Free; _held = 0; _from = null; _fires.Clear();
    }

    public void Dispose() { }
}
