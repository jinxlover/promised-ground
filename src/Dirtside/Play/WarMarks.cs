using System.Numerics;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Signs for what is too small to see: squads, Engineers, guns, trucks, households we know of, buildings, headquarters, fights. They come as the real things grow small, join
/// as the view gets wider, and can be clicked and boxed like what they stand for (<see cref="IMarks"/>; the selecting itself is the commands').
/// </summary>
public sealed partial class WarMarks : IPlayPart, IMarks
{
    private enum Sign : byte { Squad, Engineers, Guns, Truck, Bugs, Building, Base, Ship, Hive, Fight, Armed, Plough, Medics, /* v0.3.10 (v0310-picture, WarMarks.Craft.cs) */ Craft }
    private struct Mark { /* v0.3.10 (v0310-picture): an aircraft's: its place in the list of ours + 1, how high it flies (m), the way it flies on the window */ public int Craft, Aboard; public float High; public Vector2 Way; /* a bug player's household under a line (WarMarks.Aloft.cs) */ public bool Lined; /* v0.3.9: the number key it is on, + 1 (0 none) */ public byte Key; /* v0.3.9: the room it takes about its place (Room), worked out once a frame in Draw */ public Vector4 Space; /* v0.3.2 (v032-field, G15, G19): a depot's ammunition stock (0..1) and state (0 fed, 1 running short, 2 empty); our fall-back flag */ public bool Depot, Flag; public float Stock; public byte Supply; public bool Aide; public Sign Sign; public bool Ours, Now, Short, Chosen, Hurt, Work, Moving; public float X, Z, Share, Age; public int First, Count, Many, Building; public Vector2 At; public string Text; public Vector3 Colour; }
    private struct Thing { public int Craft, Aboard; /* the aircraft a squad of ours is in, its Number; 0: on the ground */ public float High; public bool Lined; /* v0.3.10 (v0310-picture) */ public bool Depot, Flag; public float Stock; public byte Supply; /* v0.3.2 (v032-field) */ public bool Aide; public Sign Sign; public bool Ours, Now, Short, Hurt, Work, Moving; public float X, Z, Share, Age; public int Group, Building, Many, Body; public string Text; public Vector3 Colour; } // Body: a transport's (v0.1.3, #3), else 0

    private static readonly Vector4 Dark = new(0.010f, 0.010f, 0.012f, 0.88f), Bone = new(0.85f, 0.83f, 0.76f, 1); private static Vector4 Red => Palette.Bad; private static Vector4 Amber => Palette.Warn; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private Thing[] _things = new Thing[1024]; private int _n, _marksN, _over = -1; private readonly Mark[] _marks = new Mark[512]; private int[] _groups = new int[1024], _next = new int[1024], _last = new int[512]; private float _width; /* v0.2.1: a war played as the bugs (the signs' words) */ private bool _bugsPlayed; private readonly List<int> _found = []; private Vector2 _mouse; private int _truck = -2; private Vector2 _size;

    public string Name => "Signs";
    public int Order => 50;

    public WarMarks(PlayContext c) { if (c.War is not null) c.Marks = this; }
    /// <summary>For the checks: signs with no window.</summary>
    internal WarMarks() { }

    // ---- Build 5 (item 13): a sign stands on what it stands for, at every zoom and speed. Every frame each squad's sign is worked out from its men as they are drawn (blended between
    // ticks as the crowd is), a truck's from the truck; a squad riding a truck is one sign, the squad's, on the truck. A sign moving faster than interface.json signs.joinBelow is never joined
    // with standing ones, and is never pushed aside; a joined sign stands on its member nearest the middle.
    private float[] _gx = new float[256], _gz = new float[256], _gvx = new float[256], _gvz = new float[256]; private int[] _gn = new int[256]; private readonly int[] _carried = new int[512]; private int _carriedN;

    /// <summary>Where a body is drawn this frame: the rules' place less what it has yet to go before the next tick (as the crowd and the command marks draw it).</summary>
    internal static Vector2 Drawn(in BodyView b, float blend) => new((float)b.X - b.Velocity.X * (1 - blend) / ISimView.TicksPerSecond, (float)b.Z - b.Velocity.Y * (1 - blend) / ISimView.TicksPerSecond);

    /// <summary>Each of our groups: where its men are drawn, on the mean of them, and how fast they go together; and which trucks carry men (their own sign is the riders').</summary>
    private void Men(PlayContext c) => MenOf(c.Battle, c.Live.Blend, c.Me);
    /// <summary>v0.2.1: Me: the side the person plays; its groups are "ours" (the bug player's nests in a war played as the bugs).</summary>
    internal void MenOf(ICommanded battle, float blend, Side me = Side.Humans)
    {
        Array.Clear(_gn); Array.Clear(_gx); Array.Clear(_gz); Array.Clear(_gvx); Array.Clear(_gvz); _carriedN = 0; // review: last frame's means must not be summed in again
        foreach (ref readonly var b in battle.Bodies)
        {
            if (b.Side != me || b.Act == Act.Dead) continue; var g = battle.GroupOf(b.Id); if (g < 0) continue; if (g >= _gn.Length) Grow(g);
            var at = Drawn(b, blend); _gx[g] += at.X; _gz[g] += at.Y; _gvx[g] += b.Velocity.X; _gvz[g] += b.Velocity.Y; _gn[g]++;
            if (b.Carrier >= 0 && b.Lift > 0.5f && _carriedN < _carried.Length && (_carriedN == 0 || _carried[_carriedN - 1] != b.Carrier)) _carried[_carriedN++] = b.Carrier;
        }
        for (var g = 0; g < _gn.Length; g++) if (_gn[g] > 0) { _gx[g] /= _gn[g]; _gz[g] /= _gn[g]; _gvx[g] /= _gn[g]; _gvz[g] /= _gn[g]; } else _gx[g] = _gz[g] = _gvx[g] = _gvz[g] = 0;
    }
    private void Grow(int g) { var n = Math.Max(g + 1, _gn.Length * 2); Array.Resize(ref _gx, n); Array.Resize(ref _gz, n); Array.Resize(ref _gvx, n); Array.Resize(ref _gvz, n); Array.Resize(ref _gn, n); }
    private bool Carried(int id) { for (var k = 0; k < _carriedN; k++) if (_carried[k] == id) return true; return false; }
    private static bool Moves(float vx, float vz) => vx * vx + vz * vz > InterfaceData.Now.Signs.JoinBelow * InterfaceData.Now.Signs.JoinBelow;

    /// <summary>0 where one sees the real thing, 1 where only the sign is left.</summary>
    private float Show(Sign s) { var (from, to) = s switch { Sign.Ship or Sign.Hive => (850f, 1150f), Sign.Building or Sign.Base => (780f, 1080f), Sign.Fight => (500f, 900f), Sign.Truck => (420f, 700f), Sign.Craft => CraftFrom, _ => (300f, 480f) }; return Math.Clamp((_width - from) / (to - from), 0, 1); }

    /// <summary>The real things, then joined: what of one kind lies within so many points of each other becomes one sign. In map metres and in steps of the zoom, so panning and turning never shuffle them.</summary>
    private void Gather(PlayContext c)
    {
        _n = _marksN = 0; _width = c.Camera.ViewWidthMetres; if (c.MapOpen || c.War is not { } war || c.Sight is not { } s || _width < 300) return; if (_truck == -2) { _truck = -1; for (var i = 0; i < war.Kinds.Count; i++) if (war.Kinds[i].Name == "truck") _truck = i; }
        Men(c); UnderLines(c, war); /* v0.3.10 (v0310-picture) */ var me = c.Me; _bugsPlayed = c.BugsPlayed;
        foreach (ref readonly var g in s.Groups)
            if (g.Side == me && g.Able > 0)
            {
                var kind = g.Kind switch { GroupKind.Engineers => Sign.Engineers, GroupKind.Howitzers or GroupKind.Mortars => Sign.Guns, GroupKind.Vehicle => Sign.Armed, GroupKind.Plough => Sign.Plough, GroupKind.Medics => Sign.Medics, _ => Sign.Squad }; var drawn = (uint)g.Number < (uint)_gn.Length && _gn[g.Number] > 0;
                Add(new Thing { Sign = kind, Ours = true, Now = true, X = drawn ? _gx[g.Number] : g.X, Z = drawn ? _gz[g.Number] : g.Z, Moving = drawn && Moves(_gvx[g.Number], _gvz[g.Number]), Group = g.Number, Building = -1, Many = g.Able, Share = g.Able / (float)Math.Max(1, g.Full), Short = g.Ammo < 0.25f && kind is not (Sign.Engineers or Sign.Plough), Hurt = g.Nerve < 0.5f, Text = g.Doing, Aide = g.Aide > 0, Lined = UnderLine(g.Number), Aboard = Math.Max(0, g.Craft) });
            }
        foreach (ref readonly var b in s.Bugs) Add(new Thing { Sign = Sign.Bugs, Now = b.Now, X = b.X, Z = b.Z, Group = b.Group, Building = -1, Many = b.Able, Share = 1, Age = b.Now ? 0 : (war.Tick - b.Tick) / (float)ISimView.TicksPerSecond, Text = "" });
        if (_truck >= 0 && Show(Sign.Truck) > 0) foreach (ref readonly var b in war.Bodies) if (b.Kind == _truck && b.Act != Act.Dead && !Carried(b.Id)) { var at = Drawn(b, c.Live.Blend); Add(new Thing { Sign = Sign.Truck, Ours = me == Side.Humans /* v0.2.1 */, Now = true, X = at.X, Z = at.Y, Moving = Moves(b.Velocity.X, b.Velocity.Y), Group = c.Battle.GroupOf(b.Id), Body = b.Id, Building = -1, Many = 1, Share = b.Health, Text = "", Colour = b.Load.Any ? WarLook.Of((Good)b.Load.Item) : default }); } // a truck with men on it: their sign
        if (Show(Sign.Ship) > 0 || Show(Sign.Building) > 0) foreach (ref readonly var b in s.Buildings)
        {
            if (b.Kind >= s.Kinds.Count || b.Ruin) continue; var k = s.Kinds[b.Kind]; if (k.Does.IsLine()) continue; var ours = b.Side == me; if (!b.Known) continue;
            Add(new Thing { Sign = k.Does == Purpose.Headquarters ? b.Side == Side.Humans ? Sign.Ship : Sign.Hive : Sign.Building, /* v0.2.1: ours is the player's side; the ship stays the ship */ Ours = ours, Now = true, X = b.X, Z = b.Z, Group = -1, Building = b.Number, Many = 1, Share = b.HealthFull > 0 ? b.Health / b.HealthFull : 1, Work = b.Built < 1, Short = b.Why != "" && b.Built >= 1, Text = WarLook.Letter(k), Colour = WarLook.Of(k.Name, k.Does, k.Side), Depot = ours && b.Stock >= 0, Stock = b.Stock, Supply = b.Supply, Flag = ours && b.FallBack /* v0.3.2 (v032-field) */ });
        }
        foreach (ref readonly var f in s.Fights) if (f.Heat > 8) Add(new Thing { Sign = Sign.Fight, Now = true, X = f.X, Z = f.Z, Group = -1, Building = -1, Many = (int)f.Heat, Share = 1, Text = "" });
        Aircraft(c, war); // v0.3.10 (v0310-picture)
        Join(MathF.Pow(1.25f, MathF.Round(MathF.Log(_width) / MathF.Log(1.25f))) / MathF.Max(1, c.Live.Aspect * 900), c.Chosen, c.ChosenBuilding);
    }
    private void Add(in Thing t) { if (_n == _things.Length) { Array.Resize(ref _things, _n * 2); Array.Resize(ref _groups, _n * 2); Array.Resize(ref _next, _n * 2); } _things[_n++] = t; }

    /// <summary>Step: metres a point, in steps of the zoom.</summary>
    private void Join(float step, IReadOnlyCollection<int> chosen, int chosenBuilding)
    {
        for (var i = 0; i < _n; i++)
        {
            ref var t = ref _things[i]; if (Show(t.Sign) <= 0) continue; var near = step * (t.Sign switch { Sign.Ship or Sign.Hive or Sign.Craft => 0, Sign.Fight => 60, Sign.Building => 27, Sign.Truck => 30, _ => 34 }); var best = -1; var least = near * near; var sign = t.Sign is Sign.Engineers or Sign.Medics && near > 400 || t.Sign == Sign.Guns && near > 900 ? Sign.Squad : t.Sign; if (t.Sign == Sign.Truck && near > 500) continue;
            if (near > 0) for (var m = 0; m < _marksN; m++) { ref var q = ref _marks[m]; if (q.Sign != sign && !(q.Sign == Sign.Base && sign == Sign.Building) || q.Ours != t.Ours || q.Now != t.Now || q.Aboard != t.Aboard /* v0.3.10: those inside an aircraft never share a sign with those on the ground: a click on it would take both */ || t.Aboard == 0 && q.Moving != t.Moving) continue; var d = (q.X - t.X) * (q.X - t.X) + (q.Z - t.Z) * (q.Z - t.Z); if (d < least) { least = d; best = m; } }
            if (best < 0)
            {
                if (_marksN == _marks.Length) continue; best = _marksN++; _marks[best] = new Mark { Craft = t.Craft, Aboard = t.Aboard, High = t.High, Lined = t.Lined, Depot = t.Depot, Stock = t.Stock, Supply = t.Supply, Flag = t.Flag, Aide = t.Aide, Sign = sign, Ours = t.Ours, Now = t.Now, Moving = t.Moving, X = t.X, Z = t.Z, First = i, Count = 1, Many = t.Many, Share = t.Share, Age = t.Age, Building = t.Building, Text = t.Text, Colour = t.Colour, Short = t.Short, Hurt = t.Hurt, Work = t.Work }; _last[best] = i; _next[i] = -1;
            }
            else
            {
                ref var q = ref _marks[best]; q.X += (t.X - q.X) / (q.Count + 1); q.Z += (t.Z - q.Z) / (q.Count + 1); q.Share = (q.Share * q.Count + t.Share) / (q.Count + 1); q.Count++; q.Many += t.Many; q.Age = MathF.Min(q.Age, t.Age); q.Short |= t.Short; if (t.Depot) { if (!q.Depot || t.Stock < q.Stock) q.Stock = t.Stock; q.Depot = true; q.Supply = Math.Max(q.Supply, t.Supply); } q.Flag |= t.Flag; /* v0.3.2 (v032-field): the lowest stock, the worst state */ q.Hurt |= t.Hurt; q.Lined |= t.Lined; q.Aide |= t.Aide; q.Work |= t.Work; if (q.Sign == Sign.Building) q.Sign = Sign.Base; if (t.Text != q.Text) q.Text = ""; if (q.Colour == default) q.Colour = t.Colour; _next[_last[best]] = i; _next[i] = -1; _last[best] = i;
            }
            if (t.Group >= 0 && Has(chosen, t.Group)) _marks[best].Chosen = true; if (t.Building >= 0 && t.Building == chosenBuilding) _marks[best].Chosen = true;
        }
        // A joined sign stands on the one of them nearest their middle, never on empty ground between them.
        for (var m = 0; m < _marksN; m++)
        {
            ref var q = ref _marks[m]; if (q.Count < 2) continue; float bx = q.X, bz = q.Z, bd = float.MaxValue; for (var i = q.First; i >= 0; i = _next[i]) { ref var t = ref _things[i]; var d = (t.X - q.X) * (t.X - q.X) + (t.Z - q.Z) * (t.Z - q.Z); if (d < bd) { bd = d; bx = t.X; bz = t.Z; } } q.X = bx; q.Z = bz;
        }
    }

    // For the checks (Build 5, item 13): put things in and join them as a frame does, and read where each sign stands.
    internal void Put(bool moving, float x, float z, int group, bool truck, int body = 0) => Add(new Thing { Sign = truck ? Sign.Truck : Sign.Squad, Ours = true, Now = true, Moving = moving, X = x, Z = z, Group = group, Body = body, Building = -1, Many = 1, Share = 1, Text = "" });
    internal void JoinNow(float width, float step) { _width = width; _marksN = 0; Join(step, Array.Empty<int>(), -1); }
    internal void Clear() => _n = _marksN = 0;
    internal int Signs => _marksN;
    internal Vector2 GroupAt(int g) => (uint)g < (uint)_gn.Length && _gn[g] > 0 ? new Vector2(_gx[g], _gz[g]) : new Vector2(float.NaN);
    internal Vector2 SignOf(int group) { for (var m = 0; m < _marksN; m++) for (var i = _marks[m].First; i >= 0; i = _next[i]) if (_things[i].Group == group) return new Vector2(_marks[m].X, _marks[m].Z); return new Vector2(float.NaN); }
    private static bool Has(IReadOnlyCollection<int> c, int g) => c is SortedSet<int> s ? s.Contains(g) : c.Contains(g);

    public void Update(PlayContext c, PlayInput input) { c.Camera.Steady = c.Armed || c.Planning >= 0 || CallAim.Of(c).InHand >= 0 || BugHands.ArmedNow != BugHands.Hand.None || c.Direct != DirectView.None || input.LeftDown || input.RightDown; /* v0.3.10 (v0310-picture): no bomb shakes the view under his hand: an order, a building or a call in it, a gun he aims himself, a line or a box he drags */ _mouse = input.OverPanel ? new Vector2(-999) : input.Mouse; }

    /// <summary>Signs lie over each other where the view is wide: the last drawn is on top, so it is found first.</summary>
    private int At(Vector2 p) { for (var m = _marksN - 1; m >= 0; m--) { ref var q = ref _marks[m]; if (q.Sign == Sign.Fight || Show(q.Sign) < 0.5f) continue; var d = p - q.At; var h = Half(q); if (MathF.Abs(d.X) <= h.X + 3 && MathF.Abs(d.Y) <= h.Y + 3) return m; } return -1; }

    public bool Under(Vector2 at, List<int> groups, out int building)
    {
        building = -1; if (At(at) is not (>= 0 and var m)) return false; ref var q = ref _marks[m]; if (q.Sign == Sign.Craft) return false; /* v0.3.10: the hand asks CraftUnder */ if (!q.Ours) return true; for (var i = q.First; i >= 0; i = _next[i]) if (_things[i].Group >= 0) groups.Add(_things[i].Group); if (q.Count == 1) building = q.Building; return true;
    }
    /// <summary>v0.1.3 (orders, playtest #3): the transports (body Ids) a truck sign under this place stands for, so a click on it takes them as a click on them would.</summary>
    public int TrucksUnder(Vector2 at, List<int> bodies)
    {
        if (At(at) is not (>= 0 and var m)) return 0; ref var q = ref _marks[m]; if (!q.Ours || q.Sign != Sign.Truck) return 0; var n = 0;
        for (var i = q.First; i >= 0; i = _next[i]) if (_things[i].Sign == Sign.Truck && _things[i].Group < 0) { bodies.Add(_things[i].Body); n++; }
        return n;
    }
    public void Within(Vector2 a, Vector2 b, List<int> groups)
    {
        var lo = Vector2.Min(a, b); var hi = Vector2.Max(a, b); for (var m = 0; m < _marksN; m++) { ref var q = ref _marks[m]; if (!q.Ours || q.Aboard != 0 /* v0.3.10: a box is for those on the ground; who sits in an aircraft is taken by his card, his number or his sign */ || Show(q.Sign) < 0.5f || q.At.X < lo.X || q.At.Y < lo.Y || q.At.X > hi.X || q.At.Y > hi.Y) continue; for (var i = q.First; i >= 0; i = _next[i]) if (_things[i].Group >= 0) groups.Add(_things[i].Group); }
    }

    private readonly List<Vector4> _panels = new(32);
    /// <summary>v0.1.8 (ui, item 12): the sign's box touches a panel drawn now (the top bar, the ship's panel, the corner map...).</summary>
    private bool UnderPanel(in Mark q) { var h = Half(q) + new Vector2(2); if (q.At.Y - h.Y < UiStyle.PanelsY) return true; /* v0.1.8 round 2 (item 11): the strip between the top bar and the panels under it too */ foreach (var p in _panels) if (q.At.X + h.X > p.X && q.At.X - h.X < p.Z && q.At.Y + h.Y > p.Y && q.At.Y - h.Y < p.W) return true; return false; }
    private static Vector2 Half(in Mark q) => q.Sign switch { Sign.Ship or Sign.Hive => new(24, 13), Sign.Truck => new(q.Count > 1 ? 15 : 9, 7), Sign.Building => new(10, 10), Sign.Base => new(15, 11), Sign.Bugs => new(13, 11), _ => new(q.Count > 1 ? 18 : 13, 11) };

    /// <summary>v0.3.9 (v039-fix-picture): all the room a sign takes round its middle, with what hangs on it (the number key, the commander's C, the "!", a flag, a depot's stock line): left, top, right,
    /// bottom. Signs stand apart by this, and the labels keep off it.</summary>
    private static Vector4 Room(in Mark q)
    {
        var h = Half(q) + new Vector2(2); var r = new Vector4(-h.X, -h.Y, h.X, h.Y); if (q.Sign == Sign.Craft) return r + new Vector4(-8, -8, 8, 8); /* v0.3.10: with its point, whichever way it goes */ if (q.Sign is Sign.Ship or Sign.Hive or Sign.Truck or Sign.Bugs or Sign.Fight) { if (q.Key > 0) { r.Y -= 3; r.Z += 8; } return r; }
        if (q.Aide && q.Ours) { r.X -= 11; r.Y -= 12; } if (q.Flag) { r.Y -= 1; r.Z += 12; } if (q.Depot && q.Sign is Sign.Building or Sign.Base) r.W += 5; if (q.Short) { r.Y -= 5; r.Z += 5; } if (q.Key > 0) { r.Y = MathF.Min(r.Y, -h.Y - 3); r.Z += 8; } if (q.Lined) r += new Vector4(-2, -2, 2, 2); /* v0.3.10 */ return r;
    }

    public void Draw(PlayContext c, IUi ui)
    {
        AideLines(c, ui); Rally(c, ui); Gather(c); _size = ui.Size; if (_marksN == 0) { Pointers(c, ui); return; } var now = c.Battle.Tick / (float)ISimView.TicksPerSecond; var project = (ui as Ui)?.Project; if (project is null) return;
        // Order on the window: fights, buildings, trucks, bugs, our people on top.
        for (var m = 0; m < _marksN; m++) { ref var q = ref _marks[m]; q.At = project(new Vector2(q.X, q.Z), q.Sign == Sign.Craft ? q.High : 1, out var at) ? at : new Vector2(-9999); if (q.Sign == Sign.Craft) Heads(ref q, project); q.Key = q.Ours && q.Count == 1 && c.KeyOf is { } keyOf && _things[q.First].Group >= 0 && keyOf(_things[q.First].Group) is >= 0 and var on ? (byte)(on + 1) : (byte)0; q.Space = Room(q); }
        Apart(); _panels.Clear(); (ui as Ui)?.Panels(_panels); // v0.1.8 (ui, item 12): a sign under a panel or the top bar is not drawn through it
        for (var layer = 0; layer < 4; layer++) for (var m = 0; m < _marksN; m++)
        {
            ref var q = ref _marks[m]; if (Layer(q.Sign) != layer || q.At.X < -40 || q.At.Y < -40 || q.At.X > _size.X + 40 || q.At.Y > _size.Y + 40 || UnderPanel(q)) continue; var a = Show(q.Sign); if (a <= 0) continue; One(ui, q, a, now); if (q.Sign != Sign.Fight) { var r = q.Space; c.Labels.Keep(q.At + new Vector2(r.X, r.Y), new Vector2(r.Z - r.X, r.W - r.Y)); } /* v0.1.2 (rtsui; issue 13): a sign keeps its place clear of labels */ if (q.Key > 0) { var h = Half(q); ui.TextAt(q.At + new Vector2(h.X + (q.Short && Layer(q.Sign) == 3 ? 8 : 2) /* v0.3.9: beside the "!", not on it */, -h.Y - 4), Numbers[q.Key - 1], Amber with { W = a }, 12); } // gap 32: the number key it is on
        }
        _over = At(_mouse); if (_over >= 0 && _marks[_over].Sign != Sign.Craft /* v0.3.10: the hand's own label says it */) Tell(c, ui, _marks[_over]);
        Pointers(c, ui); // v0.3.10 (v0310-picture, WarMarks.Aloft.cs): the bug player's arrows to aircraft outside the view
    }
    /// <summary>Signs of different things at one place lie side by side, not on top of each other. The headquarters stay where they are.</summary>
    private void Apart()
    {
        for (var pass = 0; pass < 8; pass++) for (var i = 0; i < _marksN; i++)
        {
            ref var a = ref _marks[i]; if (a.Sign == Sign.Fight || a.At.X < -60 || a.At.Y < -60 || a.At.X > _size.X + 60 || a.At.Y > _size.Y + 60) continue; var ra = a.Space; for (var j = i + 1; j < _marksN; j++)
            {
                ref var b = ref _marks[j]; if (b.Sign == Sign.Fight) continue; var rb = b.Space; var d = b.At + new Vector2(rb.X + rb.Z, rb.Y + rb.W) / 2 - a.At - new Vector2(ra.X + ra.Z, ra.Y + ra.W) / 2; var over = new Vector2(ra.Z - ra.X + rb.Z - rb.X, ra.W - ra.Y + rb.W - rb.Y) / 2 - Vector2.Abs(d); if (over.X <= 0 || over.Y <= 0) continue;
                bool fa = a.Sign is Sign.Ship or Sign.Hive || a.Moving, fb = b.Sign is Sign.Ship or Sign.Hive || b.Moving; if (a.Sign == Sign.Craft != (b.Sign == Sign.Craft)) { fa = b.Sign == Sign.Craft; fb = !fa; } /* v0.3.10: what flies by pushes nobody's sign: its own gives way */ if (fa && fb) { if (Layer(a.Sign) != 3 || Layer(b.Sign) != 3) continue; fa = fb = false; if (MathF.Abs(d.Y) < 6) d.Y = 1; } /* Build 5: a moving sign stays on its thing; the others make room. v0.3.9: two of our own that march side by side (a squad and its Medic team) share the way, the later one below when they are level, so they never swap to and fro */ var push = over.Y <= over.X ? new Vector2(0, d.Y > 0 || d.Y == 0 && (j & 1) == 0 ? over.Y : -over.Y) : new Vector2(d.X >= 0 ? over.X : -over.X, 0); if (fa) b.At += push; else if (fb) a.At -= push; else { a.At -= push / 2; b.At += push / 2; }
            }
        }
    }
    private static int Layer(Sign s) => s switch { Sign.Fight => 0, Sign.Building or Sign.Base or Sign.Ship or Sign.Hive => 1, Sign.Truck or Sign.Bugs => 2, _ => 3 };

    private void One(IUi ui, in Mark q, float a, float now)
    {
        var p = new Vector2(MathF.Round(q.At.X), MathF.Round(q.At.Y)); var h = Half(q); var ink = Bone with { W = a }; var team = new Vector4(q.Ours ? WarLook.Ours : WarLook.Theirs, a); var back = Dark with { W = Dark.W * a };
        switch (q.Sign)
        {
            case Sign.Fight:
                var r = 16 + 5 * MathF.Sin(now * 5); for (var k = 0; k < 12; k++) { var t = k * MathF.Tau / 12; var d = new Vector2(MathF.Cos(t), MathF.Sin(t)); ui.Line2(p + d * r, p + d * (r + (k % 2 == 0 ? 9 : 4)), Amber with { W = a * Math.Clamp(q.Many / 60f, 0.35f, 1) }, 3); } return;
            case Sign.Bugs:
                // A household: a dark triangle with how many of them, hollow where we only remember them.
                var old = q.Now ? 1 : Math.Clamp(1 - q.Age / 1200, 0.35f, 0.8f); var rim = q.Now ? new Vector4(0.80f, 0.035f, 0.02f, a) : new Vector4(0.45f, 0.10f, 0.08f, a * old); Vector2 x = p + new Vector2(0, -12), y = p + new Vector2(-14, 11), z = p + new Vector2(14, 11);
                if (q.Now) for (var k = 0; k < 11; k++) { var w = (k + 1) * 14f / 12; ui.Line2(p + new Vector2(-w, -10 + k * 1.9f), p + new Vector2(w, -10 + k * 1.9f), new Vector4(0.10f, 0.008f, 0.006f, a * 0.9f), 2.4f); } ui.Line2(x, y, rim, 2.4f); ui.Line2(y, z, rim, 2.4f); ui.Line2(z, x, rim, 2.4f); ui.TextAt(p + new Vector2(0, 3), q.Now ? q.Many < 1000 ? Num(q.Many) : $"{q.Many / 1000f:0.0}k" : "?", ink with { W = a * old }, 11, true); return;
            case Sign.Ship or Sign.Hive:
                ui.Box(p - h - new Vector2(2, 2), h * 2 + new Vector2(4, 4), q.Chosen ? Bone : team, 4); ui.Box(p - h, h * 2, back with { W = a }, 3); ui.TextAt(p + new Vector2(0, -1), q.Sign == Sign.Ship ? "SHIP" : "HIVE", ink, 14, true); Bar(ui, p + new Vector2(-h.X + 3, h.Y - 4), h.X * 2 - 6, q.Share, a); return;
            case Sign.Truck:
                ui.Box(p - h, h * 2, back, 2); ui.Box(p + new Vector2(h.X - 5, -h.Y + 2), new Vector2(4, h.Y * 2 - 5), ink, 1); if (q.Count > 1) ui.TextAt(p + new Vector2(-4, 0), Num(q.Count), ink, 12, true); else ui.Box(p + new Vector2(-h.X + 2, -3), new Vector2(h.X * 2 - 9, 6), q.Colour == default ? new Vector4(0.2f, 0.2f, 0.2f, a) : new Vector4(q.Colour * 1.4f, a), 1); return;
            case Sign.Building or Sign.Base:
                // A house: square with a roof line, in the building's own colour; several together are one with their number.
                ui.Box(p - h - new Vector2(1.5f, 1.5f), h * 2 + new Vector2(3, 3), q.Chosen ? Bone : q.Work ? Amber with { W = a } : q.Ours ? ink with { W = a * 0.55f } : team, 2); ui.Box(p - h, h * 2, q.Sign == Sign.Base ? back with { W = a } : new Vector4(q.Colour * 0.8f, a), 1); ui.Box(p + new Vector2(-h.X, -h.Y), new Vector2(h.X * 2, 3), team, 0); ui.TextAt(p + new Vector2(0, 2), q.Sign == Sign.Base ? Num(q.Count) : q.Text, ink, 13, true); break;
            case Sign.Craft: CraftSign(ui, q, p, h, a); return; // v0.3.10 (v0310-picture, WarMarks.Craft.cs)
            default:
                // Our people: a plate with a chevron, a wrench's E, or a barrel; how many squads, and under it how many of them still stand.
                if (q.Lined) ui.Box(p - h - new Vector2(3.5f, 3.5f), h * 2 + new Vector2(7, 7), LineInk with { W = a }, 4); /* v0.3.10 (v0310-picture) */ ui.Box(p - h - new Vector2(1.5f, 1.5f), h * 2 + new Vector2(3, 3), q.Chosen ? Bone : new Vector4(0.02f, 0.02f, 0.02f, a), 3); ui.Box(p - h, h * 2, q.Chosen ? new Vector4(0.42f, 0.09f, 0.008f, a) : new Vector4(0.16f, 0.036f, 0.005f, a), 2); var left = q.Count > 1 ? p - new Vector2(7, 1) : p - new Vector2(0, 1);
                if (q.Sign == Sign.Engineers) ui.TextAt(left, "E", ink, 14, true); else if (q.Sign == Sign.Medics) ui.TextAt(left, "M", ink, 14, true); else if (q.Sign == Sign.Plough) ui.TextAt(left, "CV", ink, 13, true); /* the Construction Vehicle (code name: plough) */ else if (q.Sign == Sign.Armed) ui.TextAt(left, "GT", ink, 13, true); else if (q.Sign == Sign.Guns) { ui.Line2(left + new Vector2(-6, 4), left + new Vector2(6, -5), ink, 2.6f); ui.Box(left + new Vector2(-6, 1), new Vector2(7, 7), ink, 4); } else { ui.Line2(left + new Vector2(-6, 4), left + new Vector2(0, -4), ink, 2.2f); ui.Line2(left + new Vector2(0, -4), left + new Vector2(6, 4), ink, 2.2f); }
                if (q.Count > 1) ui.TextAt(p + new Vector2(9, -1), Num(q.Count), ink, 14, true); Bar(ui, p + new Vector2(-h.X + 2, h.Y - 4), h.X * 2 - 4, q.Share, a); if (q.Hurt) ui.Box(p + new Vector2(-h.X - 3, -h.Y - 3), new Vector2(6, 6), Red with { W = a }, 3); break;
        }
        if (q.Aide && q.Ours) ui.TextAt(p + new Vector2(-h.X - 8, -h.Y - 6), "C", AideInk with { W = a }, 13, true); // the AI commander has them
        if (q.Depot && q.Sign is Sign.Building or Sign.Base) { var at = p + new Vector2(-h.X - 1.5f, h.Y + 3); var wide = h.X * 2 + 3; ui.Box(at, new Vector2(wide, 3), new Vector4(0.02f, 0.02f, 0.02f, a)); ui.Box(at, new Vector2(wide * Math.Clamp(q.Stock, 0.04f, 1), 3), (q.Supply == 2 ? Red : q.Supply == 1 ? Amber : Bone) with { W = a }); } // v0.3.2 (v032-field, G19): ammunition stock, amber running short, red empty; steady
        if (q.Flag) { var top = p + new Vector2(h.X + 4, -h.Y - 2); ui.Line2(top, top + new Vector2(0, 14), Bone with { W = a }, 1.6f); ui.Box(top, new Vector2(9, 6), FlagInk with { W = a }, 0); } // v0.3.2 (v032-field, G15): our fall-back flag stands here
        if (q.Share < 0.95f && q.Sign is Sign.Building or Sign.Base) Bar(ui, p + new Vector2(-h.X + 1, h.Y - 3), h.X * 2 - 2, q.Share, a); if (q.Short) { ui.Box(p + new Vector2(h.X - 3, -h.Y - 5), new Vector2(9, 12), Amber with { W = a }, 2); ui.TextAt(p + new Vector2(h.X + 1.5f, -h.Y), "!", new Vector4(0, 0, 0, a), 12, true); }
    }
    private static void Bar(IUi ui, Vector2 at, float wide, float part, float a) { ui.Box(at, new Vector2(wide, 3), new Vector4(0.02f, 0.02f, 0.02f, a)); ui.Box(at, new Vector2(wide * Math.Clamp(part, 0.04f, 1), 3), new Vector4(part > 0.6f ? new Vector3(0.22f, 0.50f, 0.12f) : part > 0.3f ? new Vector3(0.9f, 0.5f, 0.06f) : new Vector3(0.9f, 0.06f, 0.03f), a)); }
    private static readonly string[] Numbers = Enumerable.Range(0, 1000).Select(n => n.ToString()).ToArray(); private static string Num(int n) => (uint)n < 1000 ? Numbers[n] : n.ToString();

    // ---- The AI commander's lines on the ground (Build 3, item 21; track aide): dashed while planned or being dug, solid once dug, faint once left; named L0, L1...; an arrow the way it goes.
    private static readonly Vector4 AideInk = new(0.3f, 0.78f, 0.86f, 0.95f);
    private readonly AideLineNow[] _aide = new AideLineNow[128]; /* Build 5: Advance lines, then the base works (numbered 64 on) */ private int _aideN; private long _aideAt = -100;

    private void AideLines(PlayContext c, IUi ui)
    {
        if (BugUi.Playing(c)) { _aideN = 0; return; } // v0.3.5 (v035-hand, C05): the ship commander's planned lines are the humans' own; the bug player never sees them (as the big map, WarMap _aideN)
        if (c.MapOpen || c.War is not { } war) return; if (war.Tick - _aideAt >= 10) { _aideAt = war.Tick; _aideN = war.CopyAideLines(_aide); } if (_aideN == 0) return;
        var wide = c.Camera.ViewWidthMetres; var w = wide > 480 ? 3f : 2.2f; var lift = MathF.Max(2, wide / 80);
        for (var i = 0; i < _aideN; i++)
        {
            ref var l = ref _aide[i]; Vector2 a = new(l.AX, l.AZ), b = new(l.BX, l.BZ); var ink = l.State == 4 ? AideInk with { W = 0.3f } : AideInk;
            var lw = l.Part is AideLinePart.Support or AideLinePart.Communication ? w * 0.6f : w; // support and communication trenches thinner
            if (l.State >= 2) ui.Line(a, b, ink, l.State == 3 ? lw + 1 : lw); else { var n = Math.Max(1, (int)(Vector2.Distance(a, b) / 6)); for (var d = 0; d < n; d += 2) ui.Line(Vector2.Lerp(a, b, d / (float)n), Vector2.Lerp(a, b, (d + 1) / (float)n), ink, lw); }
            if (l.Number < 64) ui.Word((a + b) / 2, lift, WarMap.LineNames[Math.Min(l.Number, 63)], ink, 15); // the base line's works have no L number
        }
        var lastAt = -1; for (var i = 0; i < _aideN; i++) if (_aide[i].Number < 64) lastAt = i; if (lastAt < 0) return; ref var last = ref _aide[lastAt]; var along = new Vector2(last.BX - last.AX, last.BZ - last.AZ); if (along.LengthSquared() < 1) return; along = Vector2.Normalize(along); var face = new Vector2(-along.Y, along.X);
        var mid = new Vector2((last.AX + last.BX) / 2, (last.AZ + last.BZ) / 2); var arrow = MathF.Max(12, wide / 25); var tip = mid + face * arrow;
        ui.Line(mid, tip, AideInk, w + 1); ui.Line(tip, tip - face * arrow * 0.35f + along * arrow * 0.25f, AideInk, w + 1); ui.Line(tip, tip - face * arrow * 0.35f - along * arrow * 0.25f, AideInk, w + 1);
    }

    // ---- The meeting point of the building in hand (Build 3, item 8; track hands-ui): a thin line from it and a STAND-IN flag (a pole and a square) where new people go; to a building when it names one.
    private static readonly Vector4 FlagInk = new(1f, 0.36f, 0.05f, 0.95f);

    private static void Rally(PlayContext c, IUi ui)
    {
        if (c.MapOpen || c.War is not { } war || c.ChosenBuilding < 0 || !Commands.SendsTroops(c, c.ChosenBuilding) || !war.Building(c.ChosenBuilding, out var b)) return;
        var to = new Vector2(b.RallyX, b.RallyZ); if (b.RallyOn >= 0 && war.Building(b.RallyOn, out var on)) to = new Vector2(on.X, on.Z); var from = new Vector2(b.X, b.Z); if (Vector2.Distance(from, to) < 4) return;
        var wide = c.Camera.ViewWidthMetres;
        if (BugUi.Playing(c)) // v0.3.4 (v034-hand, B22): the bug player's meeting place: a ring of three short pegs in the link's colour, no flag
        {
            var ink = BugCircles.LinkInk with { W = 0.95f }; var r = MathF.Max(2.5f, wide / 180); ui.Line(from, to, BugCircles.LinkInk with { W = 0.35f }, 2); ui.Ring(to, r, ink, 2);
            for (var j = 0; j < 3; j++) { var a = j * MathF.Tau / 3; var out1 = new Vector2(MathF.Sin(a), MathF.Cos(a)); ui.Line(to + out1 * r * 0.6f, to + out1 * r * 1.5f, ink, 3); }
            if ((ui as Ui)?.Project is null) ui.Word(to, 3, BugUi.Word("mark.meet", "Meeting place"), ink, 14); return;
        }
        ui.Line(from, to, Bone with { W = 0.45f }, 2); ui.Ring(to, MathF.Max(1.5f, wide / 250), FlagInk, 2);
        if ((ui as Ui)?.Project is { } project && project(to, 1, out var p)) { ui.Line2(p, p - new Vector2(0, 26), Bone, 2); ui.Box(p - new Vector2(-1, 26), new Vector2(14, 9), FlagInk, 1); } else ui.Word(to, 3, "Meeting point", FlagInk, 14);
    }

    /// <summary>What a sign stands for, in words, under the mouse.</summary>
    private void Tell(PlayContext c, IUi ui, in Mark q)
    {
        var words = q.Sign switch
        {
            Sign.Medics => q.Count == 1 ? $"Medic team, {q.Many} people. {q.Text}" : $"{q.Count} Medic teams, {q.Many} people", // v0.3.9 (v039-medics)
            Sign.Ship => "The ship" /* v0.1.8 (ui, item 29): one name, as its building card */, Sign.Hive => "The Hive", Sign.Truck => q.Count == 1 ? "A transport" : "Transports", /* v0.1.4 (note 6): the bar shows the health, the sign the count */ Sign.Guns => $"Guns, {q.Many} people. {q.Text}", Sign.Plough => q.Count == 1 ? $"Construction Vehicle, {q.Many} crew. {q.Text}" : $"{q.Count} Construction Vehicles, {q.Many} crew", Sign.Armed => q.Count == 1 ? $"Vehicle, {q.Many} crew. {q.Text}" : $"{q.Count} vehicles, {q.Many} crew", Sign.Engineers => q.Count == 1 ? $"Engineers, {q.Many} people. {q.Text}" : $"{q.Count} teams of Engineers, {q.Many} people",
            Sign.Bugs when _bugsPlayed => q.Now ? (q.Count == 1 ? $"Men, {q.Many}" : $"{q.Count} groups of men, {q.Many}") : $"{q.Many} men were here {(q.Age < 90 ? $"{q.Age:0} s" : $"{q.Age / 60:0} min")} ago", // v0.2.1: seen by the bugs, the enemy is men
            _ when _bugsPlayed && q.Sign == Sign.Squad => q.Count == 1 ? $"{BugNames.Shown("sign.nest", "Nest")}, {q.Many} bugs" : $"{q.Count} {BugNames.Shown("sign.nests", "nests")}, {q.Many} bugs", // v0.2.1: the bug player's own nests
            Sign.Bugs => q.Now ? (q.Count == 1 ? "A household" : $"{q.Count} households") /* v0.1.4 (note 6): the sign shows how many bugs */ : $"{q.Many} bugs were here {(q.Age < 90 ? $"{q.Age:0} s" : $"{q.Age / 60:0} min")} ago", Sign.Building or Sign.Base => Houses(c, q), _ => q.Count == 1 ? $"Squad {_things[q.First].Group + 1}, {q.Many} people. {q.Text}" : $"{q.Count} squads, {q.Many} people",
        };
        if (q.Short) words += q.Sign is Sign.Building or Sign.Base ? "" : "  Low on ammo"; var w = words.Length * 7.2f + 18; var at = q.At + new Vector2(-w / 2, -44); at = new Vector2(Math.Clamp(at.X, 4, MathF.Max(4, _size.X - w - 4)), MathF.Max(36, at.Y)); c.Labels.Keep(at, new Vector2(w, 23)); ui.Box(at, new Vector2(w, 23), Dark with { W = 0.95f }, 3); ui.TextAt(at + new Vector2(9, 3), words, Bone, 14);
    }

    private string Houses(PlayContext c, in Mark q)
    {
        var s = c.Sight!; if (q.Count == 1) { if (!c.War!.Building(q.Building, out var b)) return ""; var k = s.Kinds[b.Kind]; var more = (q.Depot ? $". Ammunition {Math.Clamp(q.Stock, 0, 1) * 100:0}%{(q.Supply == 2 ? ", none left" : q.Supply == 1 ? ", running short" : "")}" : "") + (q.Flag ? ". Fall back here" : ""); /* v0.3.2 (v032-field) */ return b.Built < 1 ? $"{k.Shown}, being built: {WarBar.Done(b.Built)}%" : (b.Why != "" ? $"{k.Shown}. {b.Why}" : k.Shown) + more; }
        _found.Clear(); var words = ""; for (var i = q.First; i >= 0; i = _next[i]) if (c.War!.Building(_things[i].Building, out var b)) _found.Add(b.Kind); foreach (var g in _found.GroupBy(k => k).OrderByDescending(g => g.Count()).Take(5)) words += $"{(words == "" ? "" : ", ")}{g.Count()} x {s.Kinds[g.Key].Shown}"; return words;
    }

    public void Dispose() { }
}
