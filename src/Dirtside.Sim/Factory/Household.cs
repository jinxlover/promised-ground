using System.Runtime.InteropServices;

namespace Dirtside.Sim.Factory;

public enum At : byte { Seam, Haul, Hearth, Pour, Build, Garden, Nursery, Turning, Drum, Guard }
public sealed record Trade(int Index, string Name, int Kind, byte Look, (int Item, int Count)[] MadeOf, int Sap, float Days, float Speed, int Carry, float Food, bool Fights, At Works, float Every, float Share);
public sealed record ChamberKind(string Name, string Why, int Kind, float Radius, (int Item, int Count)[] Cost, float Work, int Posts, int Holds, bool Open, int Broods, float SapATend, (int Item, int Count)[] Keeps);

/// <summary>A place the household dug or raised. Its stores, what it wants carried in, who stands where.</summary>
public sealed class Chamber(int index, ChamberKind kind, double x, double z, string why, int items)
{
    public readonly int Index = index; public readonly ChamberKind Kind = kind; public readonly double X = x, Z = z; public readonly string Why = why; public int Place = -1; public bool Live; public float Work;
    public readonly int[] Has = new int[items], Promised = new int[items], Coming = new int[items], Want = new int[items], Laid = new int[items]; public int Total; public readonly int[] Post = new int[kind.Posts]; public int Standing;
    /// <summary>What a seam yields, and how much fell behind.</summary>
    public int Ore; public Patch? Patch; public int Cursor; public bool Spent; public long Since;
    /// <summary>How fully it has been used over about the last day, 0..1, and whether it stood still because its goods weren't cleared.</summary>
    public float Use, Choked;
    public float Light, Busy; public long Made; public int Marks;
    public readonly List<Cocoon> Cocoons = []; public readonly List<int> Orders = []; public readonly List<Brood> Broods = []; public readonly List<int> Dead = []; public readonly int[] Piles = [-1, -1, -1, -1];
    public float R => Kind.Radius;
    public bool Is(string name) => Kind.Name == name;
    public void Put(int item, int n) { Has[item] += n; Total += n; }
    public int Take(int item, int n) { n = Math.Min(n, Has[item]); Has[item] -= n; Total -= n; return n; }
}
public struct Cocoon { public int Trade, Place, Slot; public long Done, Start; }
public struct Brood { public float Left; public int Place; }

public enum Leg : byte { None, Out, Road, In }
public enum Task : byte { Idle, Eat, Rest, Cut, Fetch, Bring, Melt, Tend, Rear, Open, Build, Pave, Guard, Call, Lift }

public struct Bug
{
    public int Body, Trade, Chamber, Goal, Slot, Item, Amount, From, To, Corpse; public Task Task; public Leg Leg; public float Timer, Hunger, Tired, Along, Side, Tx, Tz, Idle, OnLeg; public long Born; public bool Dead, Back, Lying, OnDuty; public byte Melting; public Route? Road; public int Cell;
}
/// <summary>The way between two chambers as their feet have made it.</summary>
public sealed class Route { public float[] X = [], Z = [], D = []; public int A, B, Map; public long Made; public float Strength; public float Length => D.Length > 0 ? D[^1] : 0; }

/// <summary>
/// The bugs' factory. The workers are the machines: every trade has a body for its job, made of what the household dug. Things are carried along trails that
/// grow by being used. Shell, salt and everything dug only moves: ground, stores, bodies, walls, and back. See docs/BUG_INDUSTRY.md.
/// </summary>
public sealed partial class Household
{
    public readonly World World; public readonly Catalog Cat; public readonly Map Map; public readonly Ledger Ledger; public readonly Trade[] Trades; public readonly ChamberKind[] Kinds; public readonly List<Chamber> Chambers = [];
    private readonly List<Bug> _bugs = []; private Dice _d; public const float Cell = 3; private readonly int _n; private readonly float[] _wear, _pave, _dirX, _dirZ; private readonly byte[] _cost; private readonly bool[] _wall; private readonly int[] _trail; private readonly List<int> _worn = []; private readonly PathFinder _find; private readonly Dictionary<int, Route> _routes = [];
    private readonly int _shell, _salt, _sap, _young, _stone, _slag, _earth, _water, _coal; private readonly int _kindTrail, _kindPile, _kindCocoon, _kindBrood, _kindMark; private readonly (int Item, int Count)[][] _melts, _meltOut; private readonly int _earthIn, _shellOut, _saltOut; private readonly float _ageDays, _moultSpeed, _broodSeconds; private readonly int _broodSap;
    /// <summary>What is bound in living, growing and dead bodies, and in walls and roads.</summary>
    public readonly long[] InBodies, InWalls; public int Living { get; private set; } public int Fighters { get; private set; } public int DiedOfAge, DiedOfHunger, Killed; public readonly int[] Count, Raised; public readonly List<string> Log = [];
    public Span<Bug> Bugs => CollectionsMarshal.AsSpan(_bugs);
    /// <summary>Lessons learned from their own old: stores hold more, young come faster, gardens give more.</summary>
    public float StoreBonus = 1, RearBonus = 1, GardenBonus = 1; public int Elders;
    public int Day => (int)(World.Tick / (People.DaySeconds * World.Second)) + 1;

    public Household(World world, Catalog cat, Map map)
    {
        World = world; Cat = cat; Map = map; Ledger = new Ledger(cat.Items.Count); _d = world.DiceFor("household"); var j = cat.Bugs; InBodies = new long[cat.Items.Count]; InWalls = new long[cat.Items.Count]; int I(string n) => cat.Item(n);
        Trades = j.GetProperty("trades").EnumerateArray().Select((t, i) => new Trade(i, t.GetProperty("name").GetString()!, cat.Kind(t.GetProperty("body").GetString()!), (byte)Array.IndexOf(Catalog.Shells, t.GetProperty("look").GetString()), cat.Amounts(t.GetProperty("made_of")),
            t.GetProperty("sap").GetInt32(), t.GetProperty("days").GetSingle(), t.GetProperty("speed").GetSingle(), t.GetProperty("carry").GetInt32(), t.GetProperty("food").GetSingle(), t.TryGetProperty("fights", out var f) && f.GetBoolean(),
            t.GetProperty("works_at").GetString() switch { "seam" => At.Seam, "haul" => At.Haul, "hearth" => At.Hearth, "pour" => At.Pour, "build" => At.Build, "garden" => At.Garden, "nursery" => At.Nursery, "turning_place" => At.Turning, "drum" => At.Drum, _ => At.Guard },
            t.TryGetProperty("every", out var e) ? e.GetSingle() : 10, t.GetProperty("share").GetSingle())).ToArray();
        Kinds = j.GetProperty("chambers").EnumerateArray().Select(c => new ChamberKind(c.GetProperty("name").GetString()!, c.GetProperty("why").GetString()!, cat.Kind(c.GetProperty("name").GetString()!), c.GetProperty("radius").GetSingle(), cat.Amounts(c.GetProperty("cost")), c.GetProperty("work").GetSingle(), c.GetProperty("posts").GetInt32(),
            c.GetProperty("holds").GetInt32(), c.TryGetProperty("open", out var o) && o.GetBoolean(), c.TryGetProperty("broods", out var b) ? b.GetInt32() : 0, c.TryGetProperty("sap_a_tend", out var s) ? s.GetSingle() : 0, c.TryGetProperty("keeps", out var k) ? cat.Amounts(k) : [])).ToArray();
        Count = new int[Trades.Length]; Raised = new int[Trades.Length]; _idle = new float[Trades.Length]; _shell = I("Shell"); _salt = I("Barrow salt"); _sap = I("Sap"); _young = I("Pale young"); _stone = I("Stone"); _slag = I("Slag"); _earth = I("Barrow earth"); _water = I("Water"); _coal = I("Coal");
        _kindTrail = cat.Kind("bug_trail"); _kindPile = cat.Kind("bug_pile"); _kindCocoon = cat.Kind("bug_cocoon"); _kindBrood = cat.Kind("bug_brood"); _kindMark = cat.Kind("bug_mark");
        var w = j.GetProperty("works"); _melts = w.GetProperty("melt").EnumerateArray().Select(m => cat.Amounts(m.GetProperty("in"))).ToArray(); _meltOut = w.GetProperty("melt").EnumerateArray().Select(m => cat.Amounts(m.GetProperty("out"))).ToArray();
        var sieve = w.GetProperty("sieve"); _earthIn = sieve.GetProperty("in").GetProperty("Barrow earth").GetInt32(); _shellOut = sieve.GetProperty("out").GetProperty("Shell").GetInt32(); _saltOut = sieve.GetProperty("out").GetProperty("Barrow salt").GetInt32();
        _ageDays = j.GetProperty("age_days").GetSingle(); _moultSpeed = j.GetProperty("moult_speed").GetSingle(); _broodSeconds = j.GetProperty("young").GetProperty("seconds").GetSingle(); _broodSap = j.GetProperty("young").GetProperty("sap").GetInt32();
        _n = map.N / 2; var a = _n * _n; _wear = new float[a]; _pave = new float[a]; _dirX = new float[a]; _dirZ = new float[a]; _cost = new byte[a]; _wall = new bool[a]; _trail = new int[a]; Array.Fill(_trail, -1); Array.Fill(_cost, Ground); _find = new PathFinder(_n, _cost, Worn);
        for (var z = 0; z < _n; z++) for (var x = 0; x < _n; x++) if (map.Water[map.At(x * 2, z * 2)] || map.Water[map.At(x * 2 + 1, z * 2 + 1)]) _cost[z * _n + x] = 0;
    }
    public Trade TradeOf(string name) => Trades.First(t => t.Name == name);
    public ChamberKind KindOf(string name) => Kinds.First(k => k.Name == name);
    public IEnumerable<Chamber> All(string name) => Chambers.Where(c => c.Is(name));
    private void Say(string s) => Log.Add($"day {Day} {(int)(World.Time % People.DaySeconds) / 100:00}h {s}");

    // ---- chambers ----
    /// <summary>Marks out a chamber. It needs its stuff carried in and Masons' work before it lives.</summary>
    public Chamber Found(ChamberKind kind, double x, double z, string why, Patch? patch = null, bool finished = false)
    {
        var c = new Chamber(Chambers.Count, kind, x, z, why, Cat.Items.Count) { Patch = patch, Ore = patch?.Item ?? 0 }; Array.Fill(c.Post, -1); Chambers.Add(c); c.Place = World.Places.Add((ushort)kind.Kind, Side.Bugs, x, z, _d.Range(0, 6.28f), 0); _laid++;
        Shade(c); if (finished) Finish(c); else foreach (var (item, n) in kind.Cost) c.Want[item] = n;
        return c;
    }
    /// <summary>Roads go round other chambers, so inside one it is dear to walk.</summary>
    private void Shade(Chamber c)
    {
        var r = c.R + 1.5f; for (var z = C(c.Z - r); z <= C(c.Z + r); z++) for (var x = C(c.X - r); x <= C(c.X + r); x++) { double dx = (x + .5) * Cell - Map.HalfSize - c.X, dz = (z + .5) * Cell - Map.HalfSize - c.Z; var i = z * _n + x; if (dx * dx + dz * dz < r * r && _cost[i] != 0) { _cost[i] = Inside; if (dx * dx + dz * dz < (c.R - 0.5f) * (c.R - 0.5f)) _wall[i] = true; } }
    }
    private void Finish(Chamber c)
    {
        c.Live = true; c.Since = World.Tick; c.Total = 0; foreach (var (item, _) in c.Kind.Cost) c.Want[item] = 0; foreach (var (item, n) in c.Kind.Keeps) c.Want[item] = n; ref var p = ref World.Places.Of(c.Place); p.Built = 1; p.Version++; World.Say(HappeningKind.Built, c.X, c.Z, -1, c.Place, c.Kind.Kind, c.R); if (c.Kind.Name != "spring") Say($"{c.Kind.Name} finished: {c.Why}");
        switch (c.Kind.Name) { case "hearth": foreach (var m in _melts) foreach (var (item, _) in m) c.Want[item] = 36; break; case "turning_place": c.Want[_earth] = 60; break; case "garden": c.Want[_water] = 24; break; case "nursery": c.Want[_shell] = 14; c.Want[_salt] = 14; c.Want[_sap] = 26; break; }
        // Those who raised it have trodden a path from the larder and from the nearest neighbour, and these never grow over.
        Chamber? home = null, near = null; var nd = float.MaxValue; foreach (var l in Chambers) { if (!l.Live || l == c) continue; if (l.Is("larder") && home is null) home = l; var d = Far(l.Index, c.Index); if (d < nd) { nd = d; near = l; } }
        foreach (var o in (Chamber?[])[home, near == home ? null : near]) if (o is not null) { var r = Way(o.Index, c.Index); for (var i = 0; i < r.X.Length; i++) { var k = C(r.Z[i]) * _n + C(r.X[i]); if (_wear[k] == 0) _worn.Add(k); _pave[k] = Math.Max(_pave[k], 13); _wear[k] = Math.Max(_wear[k], 16); } }
        if (c.Is("seam")) c.Cursor = _d.Below(4000); Shapes(c);
    }
    /// <summary>What they do to the ground, told with the next tick. The picture digs it; so anybody who reads the game gets the same mounds, mouths and trails.</summary>
    private void Dig(GroundShape shape, double x, double z, float size, float much = 0) => _dug.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)shape, x, z, 0, new System.Numerics.Vector3(0, much, 0), size));
    private readonly List<Happening> _dug = new(64);

    /// <summary>The body of a chamber in earth: each kind can be told from the others, and each has its mouth where the trail comes in.</summary>
    private void Shapes(Chamber c)
    {
        float yaw = World.Places.Of(c.Place).Yaw, r = c.R; void Heap(float ahead, float aside, float size, float high) { float s = MathF.Sin(yaw), o = MathF.Cos(yaw); Dig(GroundShape.Mound, c.X + s * ahead + o * aside, c.Z + o * ahead - s * aside, size, high); } void Ring(int n, float at, float size, float high, float gap = 0) { for (var i = 0; i < n; i++) { var a = gap / 2 + i * (MathF.Tau - gap) / n; Heap(MathF.Cos(a) * at, MathF.Sin(a) * at, size * (0.85f + 0.3f * _d.Unit()), high * (0.8f + 0.4f * _d.Unit())); } }
        void Hole(float ahead, float aside, float size) { float s = MathF.Sin(yaw), o = MathF.Cos(yaw); Dig(GroundShape.Crater, c.X + s * ahead + o * aside, c.Z + o * ahead - s * aside, size); } void Mouth() { Hole(r * 0.86f, 0, Math.Clamp(r * 0.24f, 1.6f, 2.8f)); Heap(r * 0.8f, r * 0.34f, r * 0.2f, 1.1f); Heap(r * 0.8f, -r * 0.34f, r * 0.2f, 1.1f); }
        // The site is levelled first, so nothing that lay there shows through.
        World.Clears?.Invoke(c.X, c.Z, r + 4); if (!c.Is("seam") && !c.Is("spring")) Dig(GroundShape.Fill, c.X, c.Z, r); Dig(GroundShape.Wear, c.X, c.Z, r * 1.35f, c.Is("garden") ? 0.55f : 0.9f);
        switch (c.Kind.Name)
        {
            case "larder": Heap(-1, 0, r * 0.95f, 3.4f); Heap(-r * 0.2f, r * 0.62f, r * 0.4f, 1.6f); Heap(-r * 0.2f, -r * 0.62f, r * 0.4f, 1.6f); Mouth(); break;                                                                  // one great low dome
            case "hearth": Heap(-1, 0, r * 0.9f, 3.6f); Heap(-1, 0, r * 0.6f, 3.6f); Heap(-1, 0, r * 0.36f, 3f); Hole(-1, 0, 1.7f); Dig(GroundShape.Scorch, c.X, c.Z, r * 1.1f); Ring(5, r * 1.25f, 1.7f, 0.9f, 1.6f); Mouth(); break;          // a steep burnt cone with a chimney, slag round it
            case "nursery": Ring(6, r * 0.6f, r * 0.36f, 1.9f, 0.9f); Heap(-r * 0.1f, 0, r * 0.42f, 2.5f); Mouth(); break;                                                                                                          // a cluster of small domes
            case "moulting_hall": for (var k = -2; k <= 2; k++) { Heap(-r * 0.35f, k * r * 0.36f, r * 0.26f, 1.9f); Heap(r * 0.05f, k * r * 0.36f, r * 0.26f, 2.1f); Heap(r * 0.4f, k * r * 0.36f, r * 0.22f, 1.5f); } break;                        // long ribs side by side
            case "garden": Ring(18, r * 0.92f, 1.5f, 0.55f); Ring(11, r * 0.55f, 1.3f, 0.5f); Hole(0, 0, 1.3f); break;                                                                                                             // two low terraces round a pool
            case "turning_place": Ring(12, r * 0.85f, 1.9f, 1.2f, 1.1f); Dig(GroundShape.Wear, c.X, c.Z, r * 0.8f, 1); break;                                                                                                        // a quiet floor inside a bank
            case "cistern": Ring(14, r * 0.8f, 2.3f, 1.9f); Hole(0, 0, r * 0.42f); Hole(0, 0, r * 0.34f); break;                                                                                                                    // a deep bowl with a high rim
            case "drum": Heap(0, 0, r, 2.2f); Heap(0, 0, r * 0.55f, 1.6f); break;
            case "gate": Heap(0, r * 0.75f, r * 0.55f, 4); Heap(0, -r * 0.75f, r * 0.55f, 4); Heap(-r * 0.6f, r * 0.7f, r * 0.4f, 2); Heap(-r * 0.6f, -r * 0.7f, r * 0.4f, 2); Dig(GroundShape.Wear, c.X, c.Z, 4, 1); break;                               // two horns and the way between
            case "name_wall": for (var k = -3; k <= 3; k++) Heap(0, k * 1.2f, 1.3f, 1.5f); break;
            case "seam": Hole(0, 0, r * 0.8f); break; case "spring": Hole(0, 0, 3); break;
        }
    }
    private int C(double w) => Math.Clamp((int)((w + Map.HalfSize) / Cell), 0, _n - 1);

    // ---- trails ----
    private const byte Ground = 26, Worn = 7, Inside = 90;
    private void Tread(ref Bug b, in BodyView v, float weight)
    {
        var i = C(v.Z) * _n + C(v.X); if (i == b.Cell) return; b.Cell = i; if (_wall[i] || _cost[i] == 0) return; if (_wear[i] == 0) _worn.Add(i); _wear[i] += weight; _dirX[i] = _dirX[i] * 0.98f + Math.Abs(v.Velocity.X); _dirZ[i] = _dirZ[i] * 0.98f + Math.Abs(v.Velocity.Y);
    }
    /// <summary>How worn a way is: 0 grass .. 1 a great road.</summary>
    private static float Level(float wear) => 1 - 1 / (1 + wear * 0.01f);
    private void Fade()
    {
        for (var k = _worn.Count - 1; k >= 0; k--)
        {
            var i = _worn[k]; _wear[i] = Math.Max(_pave[i], _wear[i] * 0.985f); var l = Level(_wear[i]); if (_cost[i] != Inside && _cost[i] != 0) _cost[i] = (byte)(Ground - (Ground - Worn) * l);
            if (_wear[i] < 6 && _trail[i] >= 0) { World.Places.Remove(_trail[i]); _trail[i] = -1; }
            if (_wear[i] < 0.2f) { _wear[i] = 0; _worn.RemoveAt(k); if (_trail[i] >= 0) { World.Places.Remove(_trail[i]); _trail[i] = -1; } continue; }
            if (_wear[i] < 12 && _trail[i] < 0 || _wall[i]) { if (_trail[i] >= 0) { World.Places.Remove(_trail[i]); _trail[i] = -1; } continue; }
            if (_trail[i] < 0) { World.Clears?.Invoke((i % _n + .5) * Cell - Map.HalfSize, (i / _n + .5) * Cell - Map.HalfSize, 2); _trail[i] = World.Places.Add((ushort)_kindTrail, Side.Bugs, (i % _n + .5) * Cell - Map.HalfSize, (i / _n + .5) * Cell - Map.HalfSize, 0); }
            ref var p = ref World.Places.Of(_trail[i]); if ((int)(p.Full * 8) != (int)(l * 8)) { if (l > p.Full) Dig(GroundShape.Wear, p.X + _d.Range(-0.6f, 0.6f), p.Z + _d.Range(-0.6f, 0.6f), 1.8f + 1.9f * l, 0.5f + 0.5f * l); p.Version++; p.Yaw = MathF.Atan2(_dirX[i], _dirZ[i]); } p.Full = l; p.Busy = Math.Min(1, (_dirX[i] + _dirZ[i]) * 0.02f);
        }
    }
    private Route Way(int a, int b)
    {
        var key = Math.Min(a, b) * 1000 + Math.Max(a, b); if (_routes.TryGetValue(key, out var r) && (World.Tick < r.Made + 700 * World.Second && r.Map == _laid || _lastWay == World.Tick)) return r; _lastWay = World.Tick; a = Math.Min(a, b); b = key % 1000;
        Chamber p = Chambers[a], q = Chambers[b]; var n = _find.Find(C(p.X), C(p.Z), C(q.X), C(q.Z), _line, false); if (n == 0) { _line[0] = C(q.Z) * _n + C(q.X); n = 1; }
        var xs = new List<float>(n + 1) { (float)p.X }; var zs = new List<float>(n + 1) { (float)p.Z }; var sum = 0f; for (var i = 0; i < n - 1; i++) { xs.Add((float)((_line[i] % _n + .5) * Cell - Map.HalfSize)); zs.Add((float)((_line[i] / _n + .5) * Cell - Map.HalfSize)); sum += Level(_wear[_line[i]]); } xs.Add((float)q.X); zs.Add((float)q.Z);
        for (var pass = 0; pass < 4; pass++) { float lx = xs[0], lz = zs[0]; for (var i = 1; i < xs.Count - 1; i++) { float x = xs[i], z = zs[i]; xs[i] = (lx + 2 * x + xs[i + 1]) / 4; zs[i] = (lz + 2 * z + zs[i + 1]) / 4; lx = x; lz = z; } }
        // it begins and ends at the walls, not in the middle
        int first = 0, last = xs.Count - 1; bool Within(Chamber c, int i) { var dx = xs[i] - c.X; var dz = zs[i] - c.Z; return dx * dx + dz * dz < (c.R + 2) * (c.R + 2); } while (first < last - 1 && Within(p, first)) first++; while (last > first + 1 && Within(q, last)) last--;
        r = new Route { A = a, B = b, Made = World.Tick + _d.Below(4000), Map = _laid, Strength = sum / n, X = xs.GetRange(first, last - first + 1).ToArray(), Z = zs.GetRange(first, last - first + 1).ToArray() }; r.D = new float[r.X.Length]; for (var i = 1; i < r.X.Length; i++) { float dx = r.X[i] - r.X[i - 1], dz = r.Z[i] - r.Z[i - 1]; r.D[i] = r.D[i - 1] + MathF.Sqrt(dx * dx + dz * dz); }
        return _routes[key] = r;
    }
    private readonly int[] _line = new int[1200]; private int _laid; private long _lastWay;
    private float Far(int a, int b) => a == b ? 4 : Chambers[a] is var p && Chambers[b] is var q ? (float)Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z)) : 0;

    // ---- walking ----
    /// <summary>Where somebody stands at a chamber: on the floor of an open one, round the wall of a closed one.</summary>
    private static (float X, float Z) Stand(Chamber c, int slot, int of, float from, bool post)
    {
        if (c.Kind.Open && post) { var t = (slot + 0.6f) / of; var r = c.R * (0.25f + 0.65f * MathF.Sqrt(t)); var a = slot * 2.4f + c.Index; return ((float)c.X + MathF.Cos(a) * r, (float)c.Z + MathF.Sin(a) * r); }
        var angle = post ? slot * MathF.Tau / of + c.Index * 0.7f : from + ((slot * 7 % 11) - 5) * 0.17f; var ring = c.R + (post ? 2.2f : 1.6f + slot % 3 * 1.1f); return ((float)c.X + MathF.Cos(angle) * ring, (float)c.Z + MathF.Sin(angle) * ring);
    }
    private void GoTo(ref Bug b, int chamber, bool post, int slot = -1)
    {
        var v = World.Bodies.Of(b.Body); b.Goal = chamber; b.OnLeg = 0; var c = Chambers[chamber]; var here = b.Chamber; var from = MathF.Atan2((float)(v.Z - c.Z), (float)(v.X - c.X));
        if (here == chamber) { (b.Tx, b.Tz) = Stand(c, slot >= 0 ? slot : b.Body % 1000, slot >= 0 ? c.Kind.Posts : 1, from, post && slot >= 0); b.Leg = Leg.In; b.Road = null; return; }
        var r = Way(here, chamber); b.Road = r; b.Back = r.A != here; b.Along = 0; var end = b.Back ? 0 : r.X.Length - 1; from = MathF.Atan2(r.Z[end] - (float)c.Z, r.X[end] - (float)c.X); (b.Tx, b.Tz) = Stand(c, slot >= 0 ? slot : b.Body % 1000, slot >= 0 ? c.Kind.Posts : 1, from, post && slot >= 0);
        b.Side = (0.8f + b.Body % 4 * 0.45f) * (0.7f + r.Strength) + Cat.Kinds[Trades[b.Trade].Kind].Radius * 0.4f; b.Leg = Leg.Out;
    }
    /// <summary>Those with nothing to do lie in rings round the larder, out of everybody's way.</summary>
    private void LieDown(ref Bug b, int larder)
    {
        GoTo(ref b, larder, false); var c = Chambers[larder]; float a = b.Body * 2.399963f, r = c.R + 4.5f + b.Body % 5 * 1.7f; b.Tx = (float)c.X + MathF.Cos(a) * r; b.Tz = (float)c.Z + MathF.Sin(a) * r;
    }
    /// <summary>One step of the way. True when there.</summary>
    private bool Walk(ref Bug b, ref BodyView v, Trade t)
    {
        var speed = t.Speed * (v.Load.Any ? 0.8f : 1) * (b.Task == Task.Fetch || b.Task == Task.Bring ? 1 : 0.9f); var step = speed * World.Dt; float tx, tz;
        if (b.Leg == Leg.Road)
        {
            var r = b.Road!; b.Along += step; var s = b.Back ? r.Length - b.Along : b.Along; if (b.Along >= r.Length) { b.Leg = Leg.In; b.Chamber = b.Goal; return false; }
            int lo = 0, hi = r.D.Length - 1; while (hi - lo > 1) { var mid = (lo + hi) / 2; if (r.D[mid] <= s) lo = mid; else hi = mid; }
            var f = (s - r.D[lo]) / Math.Max(0.01f, r.D[hi] - r.D[lo]); float dx = r.X[hi] - r.X[lo], dz = r.Z[hi] - r.Z[lo], len = Math.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)); dx /= len; dz /= len; if (b.Back) { dx = -dx; dz = -dz; }
            var ease = Math.Min(1, Math.Min(b.Along, r.Length - b.Along) / 4); tx = r.X[lo] + (r.X[hi] - r.X[lo]) * f - dz * b.Side * ease; tz = r.Z[lo] + (r.Z[hi] - r.Z[lo]) * f + dx * b.Side * ease;   // traffic keeps right
            Turn(ref v, (tx - (float)v.X) / World.Dt, (tz - (float)v.Z) / World.Dt, speed); v.X = tx; v.Z = tz; Tread(ref b, v, 1 + (v.Load.Any ? 0.6f : 0) + Cat.Kinds[t.Kind].Radius * 0.3f); return false;
        }
        b.OnLeg += World.Dt; if (b.Leg == Leg.Out) { var r = b.Road!; var i = b.Back ? r.X.Length - 1 : 0; tx = r.X[i]; tz = r.Z[i]; } else { tx = b.Tx; tz = b.Tz; }
        var c = Chambers[b.Chamber]; float gx = tx - (float)v.X, gz = tz - (float)v.Z, d = MathF.Sqrt(gx * gx + gz * gz); if (d <= step * 1.5f) { v.X = tx; v.Z = tz; b.OnLeg = 0; if (b.Leg == Leg.Out) { b.Leg = Leg.Road; b.Along = 0; return false; } b.Leg = Leg.None; return true; }
        gx /= d; gz /= d;
        if (!c.Kind.Open && c.Live && b.OnLeg < 30) { float ox = (float)(v.X - c.X), oz = (float)(v.Z - c.Z), o = MathF.Sqrt(ox * ox + oz * oz); if (o < c.R + 1.2f && o > 0.1f && gx * ox + gz * oz < -0.2f * o) { ox /= o; oz /= o; var turn = gx * -oz + gz * ox >= 0 ? 1 : -1; gx = -oz * turn + ox * 0.15f; gz = ox * turn + oz * 0.15f; } }   // round the wall, not through it; but nobody goes round for ever
        v.X += gx * step; v.Z += gz * step; Turn(ref v, gx * speed, gz * speed, speed); return false;
    }
    private static void Turn(ref BodyView v, float vx, float vz, float speed)
    {
        v.Velocity = new(vx, vz); var m = v.Velocity.Length(); if (m > speed * 1.6f) v.Velocity *= speed * 1.6f / m; if (m > 0.05f) { var want = MathF.Atan2(vx, vz); v.Yaw += MathF.IEEERemainder(want - v.Yaw, MathF.Tau) * 0.22f; v.AimYaw = v.Yaw; }
        var act = v.Load.Any ? Act.Carry : speed > 2.6f ? Act.Run : Act.Walk; if (v.Act != act) { v.Act = act; v.ActTime = 0; }
    }
    private static void Do(ref BodyView v, Act a) { v.Velocity = default; if (v.Act != a) { v.Act = a; v.ActTime = 0; } }

    /// <summary>A new body out of a cocoon, or one of the first household. Its stuff is booked into bodies.</summary>
    public int Arrive(int trade, Chamber at, double x, double z, bool fresh)
    {
        var t = Trades[trade]; var id = World.Bodies.Add((ushort)t.Kind, Side.Bugs, x, z, t.Look); World.Bodies.Of(id).Yaw = _d.Range(-3, 3);
        _bugs.Add(new Bug { Body = id, Trade = trade, Chamber = at.Index, Goal = at.Index, Slot = -1, From = -1, To = -1, Corpse = -1, Cell = -1, Born = World.Tick - (fresh ? 0 : (long)(_d.Range(0.05f, 0.75f) * _ageDays * People.DaySeconds * World.Second)), Hunger = _d.Unit() * 0.5f, Tired = _d.Range(0, 900), Timer = _d.Range(0, 8) });
        Living++; if (t.Fights) Fighters++; Count[trade]++; if (!fresh) { foreach (var (item, n) in t.MadeOf) { InBodies[item] += n; Ledger.Brought[item] += n; Ledger.BuiltIn[item] += n; } foreach (var i in (int[])[_shell, _salt]) { InBodies[i]++; Ledger.Brought[i]++; Ledger.BuiltIn[i]++; } }
        return id;
    }

    public void Step()
    {
        // What stood at the start is told after the first second.
        if (World.Tick > World.Second) { foreach (var h in _dug) World.Say(h); _dug.Clear(); } if (World.Tick % 200 == 7) Fade(); if (World.Tick % 20 == 3) Chambering(); if (World.Tick % 1200 == 11) Ages();
        var bugs = Bugs;
        for (var i = 0; i < bugs.Length; i++)
        {
            ref var b = ref bugs[i]; if (b.Dead) continue; ref var v = ref World.Bodies.Of(b.Body); if (v.Act == Act.Dead) { Died(ref b, ref v); Killed++; continue; }
            if (World.Bodies.HandOf(b.Body) != World.Hand.Factory) continue; var t = Trades[b.Trade]; v.ActTime += World.Dt; b.Hunger += t.Food * World.Dt / People.DaySeconds; b.Tired += World.Dt;
            if (b.Leg != Leg.None) { if (Walk(ref b, ref v, t)) { Do(ref v, Act.Idle); b.Timer = 0; } continue; }
            b.Timer -= World.Dt; if (b.Timer <= 0) Think(ref b, ref v, t);
        }
        if (_bugs.Count > 64 && World.Tick % 6000 == 0) _bugs.RemoveAll(static b => b.Dead && !b.Lying);
    }

    private void Ages()
    {
        var bugs = Bugs; for (var i = 0; i < bugs.Length; i++)
        {
            ref var b = ref bugs[i]; if (b.Dead) continue; ref var v = ref World.Bodies.Of(b.Body); v.Health = b.Hunger > 1.5f ? Math.Max(0.2f, 1 - (b.Hunger - 1.5f) * 0.4f) : 1; var old = (World.Tick - b.Born) / (float)(_ageDays * People.DaySeconds * World.Second);
            if (b.Hunger > 3.5f) { World.Kill(b.Body); Died(ref b, ref v); DiedOfHunger++; } else if (old > 0.85f && _d.Chance((old - 0.85f) * 0.04f)) { World.Kill(b.Body); Died(ref b, ref v); DiedOfAge++; Elders++; }
        }
        foreach (var (kind, n, what) in _lessons) if (Elders >= n && _learned.Add(kind)) { what(this); Say($"the old have taught: {kind}"); }
    }
    private readonly HashSet<string> _learned = []; private static readonly (string, int, Action<Household>)[] _lessons = [("deep stores", 6, h => h.StoreBonus = 1.5f), ("warm nurseries", 10, h => h.RearBonus = 1.2f), ("seed keeping", 36, h => h.GardenBonus = 1.1f)];
    private void Died(ref Bug b, ref BodyView v)
    {
        Pour(ref b); LetGo(ref b); if (v.Load.Any) { Ledger.Lost[v.Load.Item] += v.Load.Amount; v.Load = default; } b.Dead = true; b.Lying = true; b.Leg = Leg.None; Living--; Count[b.Trade]--; if (Trades[b.Trade].Fights) Fighters--; Do(ref v, Act.Dead); v.Health = 0; var t = Nearest(v.X, v.Z); b.Chamber = t; _fallen.Add(b.Body);
    }
    private readonly List<int> _fallen = []; private int Nearest(double x, double z) { var best = 0; var bd = double.MaxValue; foreach (var c in Chambers) { var d = (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z); if (d < bd) { bd = d; best = c.Index; } } return best; }

    /// <summary>Counts what chambers, hands and bodies hold.</summary>
    public string? Audit()
    {
        var held = Ledger.Held; Array.Clear(held); foreach (var c in Chambers) for (var i = 0; i < held.Length; i++) held[i] += c.Has[i]; foreach (ref var b in Bugs) if (!b.Dead) { var l = World.Bodies.Of(b.Body).Load; if (l.Any) held[l.Item] += l.Amount; }
        var bad = Ledger.Check(); if (bad >= 0) return $"household: {Cat.Items[bad]}: {held[bad]} there, {Ledger.Should(bad)} in the books";
        Array.Clear(held); void Body(int trade, Span<long> h) { foreach (var (item, n) in Trades[trade].MadeOf) h[item] += n; h[_shell]++; h[_salt]++; } foreach (ref var b in Bugs) if (!b.Dead || b.Lying) Body(b.Trade, held); foreach (var c in Chambers) foreach (var q in c.Cocoons) Body(q.Trade, held);
        for (var i = 0; i < held.Length; i++) { if (held[i] != InBodies[i]) return $"household: {Cat.Items[i]} in bodies: {held[i]} there, {InBodies[i]} in the books"; if (InBodies[i] + InWalls[i] != Ledger.BuiltIn[i]) return $"household: {Cat.Items[i]} bound: {InBodies[i]} in bodies, {InWalls[i]} in walls, {Ledger.BuiltIn[i]} in the books"; }
        var (came, there) = Weight(); return came == there ? null : $"household: {came} dug and brought, {there} to be found";
    }
    /// <summary>Everything that isn't grown from light, by weight: dug and brought against loose, bound and lost. The two numbers must be the same.</summary>
    public (long Came, long There) Weight()
    {
        long came = 0, there = 0; for (var i = 1; i < Ledger.Dug.Length; i++) { if (i == _sap || i == _water) continue; var w = i == _young ? 2 : 1; came += (Ledger.Dug[i] + Ledger.Brought[i]) * w; there += (Ledger.Should(i) + Ledger.BuiltIn[i] + Ledger.Lost[i]) * w; }
        foreach (var c in Chambers) there += c.Broods.Count * 2; foreach (ref var b in Bugs) if (b.Melting > 0) foreach (var (_, n) in _melts[b.Melting - 1]) there += n; return (came, there);   // being reared, being melted
    }
}
