using System.Text.Json;

namespace Dirtside.Sim.Factory;

/// <summary>
/// Draws the human town on the map: a belt road running east, works in columns on both sides, mines and fields led in from the west, houses to the south.
/// It only plans; people build. Every thing it plans carries the reason.
/// </summary>
public sealed class Blueprint
{
    private sealed class Column
    {
        public string Name = "", Why = "", Links = ""; public int Index, X, Built, Group; public bool North, Water, Spirit; public int W1 = -1, W2 = -1, E2In = -1; public string[] Slots = []; public bool Started; public int E1Item, E2Item; public bool HasE1, HasE2;
        public int WestTo, EastTo, PipeTo; public readonly List<int> Things = [];
    }
    private sealed class Mine { public required Building B; public required Patch P; public int Item, Built, LineX, LineZ, Step, Right, FirstLeft, Group; public bool Started, Vertical; public readonly List<int> Things = []; }

    private readonly Works _w; private readonly Catalog _c; private readonly Map _m; private readonly JsonElement _plan; public readonly int X0, Z0; private readonly (int L, int R)[] _lanes; private readonly List<Column> _columns = []; private readonly Dictionary<int, List<Mine>> _mines = [];
    private readonly int[] _beltFrom, _beltTo, _beltNeed, _join; private readonly HashSet<int> _taken = []; private readonly List<int> _postAt = []; private readonly bool[] _kept; private int _group = 1, _mainTo = -1; private bool _watered; private readonly int _zN, _zS; private int _townNext; public int RoadEnd { get; private set; }
    private readonly int[] _g, _from, _seen; private int _stamp; private readonly PriorityQueue<int, int> _open = new();
    public int TownX { get; private set; }
    public int TownZ { get; private set; }
    /// <summary>Things planned, in the order they should be built.</summary>
    public readonly List<int> Order = [];
    public readonly List<string> Log = [];
    /// <summary>Where in <see cref="Order"/> the next plans go, or -1 for the end.</summary>
    public int UrgentAt = -1;

    public Blueprint(Works w, int x0, int z0)
    {
        _w = w; _c = w.Cat; _m = w.Map; _plan = _c.Plan; X0 = x0; Z0 = z0; var b = _plan.GetProperty("belts"); _lanes = b.EnumerateArray().Select(l => (Id(l[0].GetString()!), Id(l[1].GetString()!))).ToArray();
        _beltFrom = new int[_lanes.Length]; _beltTo = new int[_lanes.Length]; _beltNeed = new int[_lanes.Length]; _join = new int[_c.Items.Count]; _zN = z0 - 2; _zS = Row(_lanes.Length - 1) + 2; _g = new int[_m.N * _m.N * 4]; _from = new int[_g.Length]; _seen = new int[_g.Length];
        _kept = new bool[_m.N * _m.N]; Arrange(); foreach (var c in _columns) for (var r = 1; r < 3 + 4 * c.Slots.Length; r++) for (var x = c.X; x < c.X + 10; x++) _kept[_m.At(x, RowZ(c, r))] = true; for (var z = Z0 - 1; z < _zS; z++) for (var x = X0 - 7; x < RoadEnd + 12; x++) _kept[_m.At(x, z)] = true;
        foreach (var p in _m.Patches) if (!p.Bugs) for (var x = p.X - p.Radius - 1; x <= p.X + p.Radius + 1; x++) _kept[_m.At(x, p.Z)] = true;
        TownX = x0 + 18; TownZ = _zS + 37;
        for (var z = _zN - 30; z <= _zS + 34; z++) for (var x = X0; x <= RoadEnd + 12; x++) if (_m.In(x, z)) _m.Keep[_m.At(x, z)] = true;
    }
    private int Id(string n) => n == "" ? 0 : _c.Item(n);
    private int Row(int belt) => Z0 + belt * 2;
    private int BeltOf(int item) { for (var i = 0; i < _lanes.Length; i++) if (_lanes[i].L == item || _lanes[i].R == item) return i; throw new InvalidDataException("No belt carries " + _c.Items[item]); }
    private int BeltOrNone(int item) { for (var i = 0; i < _lanes.Length; i++) if (_lanes[i].L == item || _lanes[i].R == item) return i; return -1; }
    private static string Clean(string slot) => slot.TrimEnd('!');
    private Recipe? Making(string slot) => slot == "engine" || slot.StartsWith("shed:", StringComparison.Ordinal) ? null : _c.Recipe(Clean(slot));
    private int RowZ(Column c, int r) => c.North ? _zN - r : _zS + r;

    // ---- where the columns go: decided once, so that the belts can be laid before the works exist ----
    private void Arrange()
    {
        int north = X0 + 3, south = X0 + 5;
        Array.Fill(_join, int.MaxValue); foreach (var item in _c.Raws.Keys) _join[item] = X0; Array.Fill(_beltFrom, int.MaxValue);
        foreach (var e in _plan.GetProperty("columns").EnumerateArray())
        {
            string S(string k) => e.TryGetProperty(k, out var v) ? v.GetString()! : ""; bool B(string k) => e.TryGetProperty(k, out var v) && v.GetBoolean(); int In(string k) => S(k) == "" ? -1 : BeltOf(_c.Item(S(k)));
            var c = new Column { Index = _columns.Count, Name = S("name"), Why = S("why"), Links = S("links"), North = S("side") == "N", Water = B("water"), Spirit = B("spirit"), W1 = In("w1"), W2 = In("w2"), E2In = In("e2"), Slots = e.GetProperty("slots").EnumerateArray().Select(s => s.GetString()!).ToArray() };
            Outputs(c); var x = c.North ? north : south;
            foreach (var slot in c.Slots) if (Making(slot) is { } r) foreach (var (item, _) in r.In) if (BeltOrNone(item) >= 0 && _join[item] != int.MaxValue) x = Math.Max(x, _join[item] + 2); else if (BeltOrNone(item) >= 0 && c.Slots.All(s => Making(s)?.Out.All(o => o.Item != item) ?? true)) throw new InvalidDataException($"{c.Name} comes before anything makes {_c.Items[item]}.");
            while (!Free(c, x)) x++;
            Take(c, x); c.X = x; if (c.North) north = x + 12; else south = x + 12; RoadEnd = Math.Max(RoadEnd, x + 10); _columns.Add(c);
            if (c.HasE1) Joined(c.E1Item, x + 7, c); if (c.HasE2) Joined(c.E2Item, x + 8, c);
        }
        void Joined(int item, int x, Column c)
        {
            var b = BeltOf(item); if (_lanes[b].L == item != c.North) throw new InvalidDataException($"{c.Name} makes {_c.Items[item]} on the wrong side of the road.");
            _join[item] = Math.Min(_join[item], x); _beltFrom[b] = Math.Min(_beltFrom[b], x - 1);
        }
        for (var b = 0; b < _lanes.Length; b++) { if (_c.Raws.ContainsKey(_lanes[b].L) || _c.Raws.ContainsKey(_lanes[b].R)) _beltFrom[b] = X0 - 1; _beltTo[b] = _beltFrom[b] - 1; }
    }
    /// <summary>Which things leave a column by belt: those that aren't handed to a neighbour, chested or thrown on a heap.</summary>
    private void Outputs(Column c)
    {
        for (var k = 0; k < c.Slots.Length; k++)
        {
            if (c.Slots[k].EndsWith('!') || Making(c.Slots[k]) is not { } r) continue;
            foreach (var (item, _) in r.Out)
            {
                if (_w.Spoil(item) || _c.Liquid[item] || Handed(c, k, item)) continue; if (c.HasE1 && c.E1Item == item || c.HasE2 && c.E2Item == item) continue;
                if (!c.HasE1) { c.HasE1 = true; c.E1Item = item; } else if (!c.HasE2 && c.E2In < 0) { c.HasE2 = true; c.E2Item = item; } else throw new InvalidDataException(c.Name + " has too many things to send away.");
            }
        }
    }
    private bool Handed(Column c, int k, int item)
    {
        if (k < c.Links.Length && c.Links[k] == '>' && Making(c.Slots[k + 1])!.In.Any(i => i.Item == item)) return true;
        return k > 0 && k - 1 < c.Links.Length && c.Links[k - 1] == '<' && Making(c.Slots[k - 1])!.In.Any(i => i.Item == item);
    }
    private IEnumerable<int> RoadTiles(Column c, int x)
    {
        foreach (var (b, dx) in new[] { (c.W1, 1), (c.W2, 0), (c.E2In, 8) }) if (b >= 0) { yield return _m.At(x + dx - 1, Row(b)); yield return _m.At(x + dx - 1, Row(b) + 1); yield return _m.At(x + dx, Row(b) + 1); }
        if (c.HasE1) yield return _m.At(x + 7, Row(BeltOf(c.E1Item)) + (c.North ? -1 : 1)); if (c.HasE2) yield return _m.At(x + 8, Row(BeltOf(c.E2Item)) + (c.North ? -1 : 1));
    }
    private bool Free(Column c, int x)
    {
        foreach (var t in RoadTiles(c, x)) if (_taken.Contains(t)) return false;
        // a belt must not be split where something is being put on it
        foreach (var (b, dx) in new[] { (c.W1, 1), (c.W2, 0), (c.E2In, 8) }) if (b >= 0 && _taken.Contains(-_m.At(x + dx - 1, Row(b)))) return false;
        if (c.HasE1 && _taken.Contains(_m.At(x + 7, Row(BeltOf(c.E1Item))))) return false; return !c.HasE2 || !_taken.Contains(_m.At(x + 8, Row(BeltOf(c.E2Item))));
    }
    private void Take(Column c, int x)
    {
        foreach (var t in RoadTiles(c, x)) _taken.Add(t);
        if (c.HasE1) _taken.Add(-_m.At(x + 7, Row(BeltOf(c.E1Item)))); if (c.HasE2) _taken.Add(-_m.At(x + 8, Row(BeltOf(c.E2Item))));
    }

    // ---- planning helpers ----
    private int Put(string kind, int x, int z, int dir, int param, string why, int group, List<int>? list = null) { var id = _w.Plan(_c.Building(kind), x, z, dir, param, group, why); Order.Add(id); list?.Add(id); return id; }
    private bool Open(string kind, int x, int z, int dir = 0) => _w.Fits(_c.Building(kind), x, z, dir);
    private void Post(int x, int z, int group, string why)
    {
        if (_m.In(x, z) && Open("post", x, z)) { Put("post", x, z, 0, -1, why, group); _postAt.Add(_m.At(x, z)); }
    }
    /// <summary>A row of posts from the nearest one that stands or is planned, ending near the spot.</summary>
    private void Wire(int x, int z, int group, string why)
    {
        int Side(int px, int pz) => px < X0 - 1 ? 0 : pz < Z0 ? -1 : pz > _zS - 2 ? 1 : 0;   // a line never crosses the road, it goes round its head
        if (Side(x, z) != 0 && _postAt.TrueForAll(p => Side(p % _m.N, p / _m.N) == -Side(x, z))) Wire(X0 - 9, Z0 + _lanes.Length, group, why);
        while (true)
        {
            var best = -1; var bd = long.MaxValue; foreach (var p in _postAt) { if (Side(p % _m.N, p / _m.N) * Side(x, z) < 0) continue; long dx = p % _m.N - x, dz = p / _m.N - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = p; } }
            if (best < 0 || bd <= 13 * 13) { if (best < 0 || bd > 16) Near(x, z, best); return; }
            int bx = best % _m.N, bz = best / _m.N; var len = Math.Sqrt(bd); var done = false;
            for (var step = 12; step >= 6 && !done; step -= 3) done = Near(bx + (int)Math.Round((x - bx) * step / len), bz + (int)Math.Round((z - bz) * step / len), best);
            if (!done) { Log.Add($"no room for posts to {x},{z}"); return; }
        }
        bool Near(int px, int pz, int last)
        {
            for (var r = 0; r < 6; r++) for (var j = -r; j <= r; j++) for (var i = -r; i <= r; i++)
            {
                int qx = px + i, qz = pz + j; if (Math.Max(Math.Abs(i), Math.Abs(j)) != r || !_m.In(qx, qz) || !Open("post", qx, qz) || _kept[_m.At(qx, qz)]) continue;
                if (last >= 0) { int dx = last % _m.N - qx, dz = last / _m.N - qz; if (dx * dx + dz * dz > 13 * 13) continue; int ox = last % _m.N - x, oz = last / _m.N - z; if ((qx - x) * (qx - x) + (qz - z) * (qz - z) >= ox * ox + oz * oz) continue; }
                Post(qx, qz, group, why); return true;
            }
            return false;
        }
    }

    // ---- the belt road ----
    private void Road(int belt, int to, int group)
    {
        for (var x = _beltTo[belt] + 1; x <= to; x++) if (_m.Top[_m.At(x, Row(belt))] == 0) Put("belt", x, Row(belt), 0, -1, $"the road's belt for {LaneNames(belt)}", group);
        _beltTo[belt] = Math.Max(_beltTo[belt], to);
    }
    private string LaneNames(int b) => string.Join(" and ", new[] { _lanes[b].L, _lanes[b].R }.Where(i => i > 0).Select(i => _c.Items[i]));
    private void Branch(Column c, int belt, int x, int group)
    {
        int z = Row(belt), o = c.North ? 3 : 1; Road(belt, x + 1, group); var why = $"leads {LaneNames(belt)} to the {c.Name}";
        Put("belt_splitter", x - 1, z, 0, 0, why, group, c.Things); var up = Put("belt_bridge_up", x, z + 1, o, -1, why, group, c.Things); var down = Put("belt_bridge_down", x, RowZ(c, 1), o, -1, why, group, c.Things); _w.Pair(up, down);
    }
    private void Return(Column c, int item, int x, int group)
    {
        int b = BeltOf(item), o = c.North ? 1 : 3; Road(b, x + 1, group); var why = $"brings {_c.Items[item]} from the {c.Name} to the road"; var up = Put("belt_bridge_up", x, RowZ(c, 1), o, -1, why, group, c.Things);
        var down = Put("belt_bridge_down", x, Row(b) + (c.North ? -1 : 1), o, -1, why, group, c.Things); _w.Pair(up, down);
    }

    // ---- columns ----
    public int Slots(string column) => Col(column).Slots.Length;
    public int SlotsBuilt(string column) => Col(column).Built;
    public bool Started(string column) => Col(column).Started;
    public IReadOnlyList<int> ThingsOf(string column) => Col(column).Things;
    public string[] SlotNames(string column) => Col(column).Slots;
    public IEnumerable<string> ColumnNames => _columns.Select(c => c.Name);
    private Column Col(string n) => _columns.First(c => c.Name == n);

    /// <summary>Plans the next places of a column until it has n.</summary>
    public void Extend(string name, int n)
    {
        var c = Col(name); n = Math.Min(n, c.Slots.Length); if (n <= c.Built) return; var g = _group++; int o = c.North ? 3 : 1, inward = c.North ? 1 : 3; Log.Add($"plan {c.Name} to {n}; belts so far {Order.Sum(i => _w.Of(i).Cost.Where(q => q.Item == _c.Item("Belt")).Sum(q => q.Count))}");
        if (!c.Started)
        {
            c.Started = true; c.Group = g; c.WestTo = 1; c.EastTo = 1; c.PipeTo = 0; if (c.W1 >= 0) Branch(c, c.W1, c.X + 1, g); if (c.W2 >= 0) Branch(c, c.W2, c.X, g);
            if (c.E2In >= 0) Branch(c, c.E2In, c.X + 8, g); if (c.HasE1) Return(c, c.E1Item, c.X + 7, g); if (c.HasE2) Return(c, c.E2Item, c.X + 8, g);
            var pz = RowZ(c, 2); if (_postAt.Count == 0) Post(c.X + 2, pz, g, $"carries power to the {c.Name}"); else { Wire(c.X + 2, pz, g, $"carries power to the {c.Name}"); if (Open("post", c.X + 2, pz)) Post(c.X + 2, pz, g, $"carries power to the {c.Name}"); }
        }
        if (c.Water) Main(c.North, c.X + 5, g);
        for (var k = c.Built; k < n; k++)
        {
            var slot = c.Slots[k]; var r = Making(slot); int r0 = 3 + 4 * k, mid = r0 + 1, r2 = r0 + 2, x = c.X, mz = c.North ? RowZ(c, r2) : RowZ(c, r0);
            if (c.W1 >= 0) for (var q = c.WestTo + 1; q <= mid; q++) Put("belt", x + 1, RowZ(c, q), o, -1, $"feeds the {c.Name}", g, c.Things);
            if (c.W2 >= 0) for (var q = c.WestTo + 1; q <= mid; q++) Put("belt", x, RowZ(c, q), o, -1, $"feeds the {c.Name}", g, c.Things);
            if (c.E2In >= 0) for (var q = c.WestTo + 1; q <= mid; q++) Put("belt", x + 8, RowZ(c, q), o, -1, $"feeds the {c.Name}", g, c.Things);
            c.WestTo = mid;
            if (k > 0 && k % 2 == 1) Post(x + 2, RowZ(c, r2 + 1), g, $"carries power along the {c.Name}");
            if (c.Water) for (var q = c.PipeTo + 1; q < r0; q++) { if (q > 2 && (q - 3) % 4 != 3) continue; Put("pipe", x + 5, RowZ(c, q), 0, -1, $"water for the {c.Name}", g, c.Things); c.PipeTo = q; }
            if (slot == "engine") { Put("steam_engine", x + 3, mz, 0, -1, c.Why, g, c.Things); Arm("arm", x + 2, mid, 0, -1, "stokes the engine"); continue; }
            if (r is null)
            {
                var keep = _c.Item(slot[5..]); Put("shed", x + 3, mz, 0, keep, $"keeps {_c.Items[keep]} for the builders", g, c.Things);
                if (BeltOf(keep) == c.W1) Arm("arm", x + 2, mid, 0, keep, $"stores {_c.Items[keep]}"); else if (BeltOf(keep) == c.W2) Arm("arm_long", x + 2, r0, 0, keep, $"stores {_c.Items[keep]}"); else Arm("arm_long", x + 6, r0, 2, keep, $"stores {_c.Items[keep]}");
                continue;
            }
            var b = _c.MachineFor(r); Put(b.Name, x + 3, mz, 0, r.Index, $"makes {_c.Items[r.Out[0].Item]}: {c.Why}", g, c.Things);
            bool Uses(int belt) => belt >= 0 && (r.In.Any(i => !_c.Liquid[i.Item] && BeltOrNone(i.Item) == belt) || b.Burn > 0 && (_c.FuelKj[_lanes[belt].L] > 0 || _c.FuelKj[_lanes[belt].R] > 0));
            if (Uses(c.W1)) Arm("arm", x + 2, mid, 0, -1, $"feeds the {Clean(slot)} {b.Name}"); if (Uses(c.W2) && !(b.Burn > 0 && c.W1 >= 0 && BurnsOnly(c.W2) && BurnsFrom(c.W1))) Arm("arm_long", x + 2, r0, 0, -1, $"feeds the {Clean(slot)} {b.Name}");
            if (Uses(c.E2In)) Arm("arm_long", x + 6, r0, 2, -1, $"feeds the {Clean(slot)} {b.Name}");
            bool BurnsFrom(int belt) => _c.FuelKj[_lanes[belt].L] > 0 || _c.FuelKj[_lanes[belt].R] > 0; bool BurnsOnly(int belt) => !r.In.Any(i => BeltOrNone(i.Item) == belt);
            foreach (var (item, _) in r.Out)
            {
                if (_c.Liquid[item]) { if (k + 1 < c.Slots.Length) Put("pipe", x + 3, RowZ(c, r2 + 1), 0, -1, $"{_c.Items[item]} for the next works", g, c.Things); continue; }
                if (Handed(c, k, item)) continue;
                if (_w.Spoil(item)) { var hz = c.North ? RowZ(c, r2 + 1) : RowZ(c, r2); Put("heap", x + 8, hz, 0, item, $"where the {c.Name} throws its {_c.Items[item].ToLowerInvariant()}", g, c.Things); Arm("arm_long", x + 6, r2, 0, item, $"throws out {_c.Items[item].ToLowerInvariant()}"); continue; }
                if (slot.EndsWith('!')) { Put("chest", x + 7, RowZ(c, mid), 0, item, $"{_c.Items[item]}, to be fetched by hand", g, c.Things); Arm("arm", x + 6, mid, 0, item, $"chests {_c.Items[item]}"); continue; }
                if (c.HasE1 && c.E1Item == item) { for (var q = c.EastTo + 1; q <= mid; q++) if (Open("belt", x + 7, RowZ(c, q))) Put("belt", x + 7, RowZ(c, q), inward, -1, $"takes {_c.Items[item]} to the road", g, c.Things); Arm("arm", x + 6, mid, 0, item, $"puts out {_c.Items[item]}"); }
                else { for (var q = 2; q <= mid; q++) if (Open("belt", x + 8, RowZ(c, q))) Put("belt", x + 8, RowZ(c, q), inward, -1, $"takes {_c.Items[item]} to the road", g, c.Things); Arm("arm_long", x + 6, r0, 0, item, $"puts out {_c.Items[item]}"); }
            }
            if (c.HasE1 && !slot.EndsWith('!') && r.Out.Any(q => q.Item == c.E1Item) && !Handed(c, k, c.E1Item)) c.EastTo = mid;
            if (k > 0 && k - 1 < c.Links.Length && c.Links[k - 1] == '>') Arm("arm", x + 4, r0 - 1, o, -1, $"hands {Clean(c.Slots[k - 1])} to the next machine");
            if (k > 0 && k - 1 < c.Links.Length && c.Links[k - 1] == '<') Arm("arm", x + 4, r0 - 1, inward, -1, $"hands {Clean(slot)} back");
        }
        c.Built = n;
        void Arm(string kind, int x, int r, int dir, int filter, string why) => Put(kind, x, RowZ(c, r), dir, filter, why, g, c.Things);
    }

    // ---- water: a pump at the stream, a main along each side of the road ----
    private void Main(bool north, int to, int group)
    {
        Water(group); var row = north ? _zN : _zS; ref var done = ref (north ? ref _mainTo : ref _mainToS); if (done < 0) done = X0 - 4;
        for (var x = done + 1; x <= to; x++) if (Open("pipe", x, row)) Put("pipe", x, row, 0, -1, "the water main", group);
        done = Math.Max(done, to);
    }
    private int _mainToS = -1;
    public void Water() => Water(_group++);
    private void Water(int g)
    {
        if (_watered) return; _watered = true; var b = _c.Building("pump"); var best = (Score: int.MaxValue, X: 0, Z: 0);
        for (var z = 2; z < _m.N - 4; z++) for (var x = 2; x < _m.N - 4; x++)
        {
            if (!_m.Clear(x, z, 2, 2) || _m.Keep[_m.At(x, z)]) continue; var wet = 0; for (var k = 0; k < 2; k++) { if (_m.Water[_m.At(x + k, z - 1)]) wet++; if (_m.Water[_m.At(x + k, z + 2)]) wet++; if (_m.Water[_m.At(x - 1, z + k)]) wet++; if (_m.Water[_m.At(x + 2, z + k)]) wet++; }
            if (wet < 2) continue; var s = Math.Abs(x - (X0 - 4)) + Math.Abs(z - _zN); if (s < best.Score) best = (s, x, z);
        }
        if (best.Score == int.MaxValue) throw new InvalidOperationException("No stream to pump from."); _mines[_c.Item("Water")] = []; Put("pump", best.X, best.Z, 0, _c.Item("Water"), "water for the engines, the washers and the bakery", g); Wire(best.X + 2, best.Z + 2, g, "carries power to the pump");
        int x0 = X0 - 4, px = best.X + (best.X < x0 ? 2 : -1), pz = best.Z; void P(int x, int z) { if (_m.PipeAt[_m.At(x, z)] == 0 && Open("pipe", x, z)) Put("pipe", x, z, 0, -1, "leads the stream to the road", g); }
        for (var x = px; x != x0; x += Math.Sign(x0 - x)) P(x, pz); for (var z = pz; z != _zS + 1; z += Math.Sign(_zS + 1 - z)) P(x0, z);
    }

    // ---- mines, fields and fellings ----
    public int MineCount(int item) => _mines.TryGetValue(item, out var l) ? l.Sum(m => m.Built) : 0;
    public IEnumerable<int> MineThings(int item) => _mines.TryGetValue(item, out var l) ? l.SelectMany(m => m.Things) : [];
    /// <summary>Plans one more drill, cutter or field, and the belt that leads what it digs to the road. False when there is no room.</summary>
    public bool AddMine(int item)
    {
        var raw = _c.Raws[item]; var b = _c.Buildings.First(q => q.Does == Does.Extractor && q.Runs == raw.Extractor); if (!_mines.TryGetValue(item, out var list)) _mines[item] = list = []; var g = _group++;
        foreach (var m in list) if (AddTo(m, g)) return true;
        foreach (var p in _m.Patches.Where(p => p.Item == item && !p.Bugs && list.All(q => q.P != p)).OrderBy(p => (p.X - X0) * (long)(p.X - X0) + (p.Z - Z0) * (long)(p.Z - Z0)))
        {
            var m = new Mine { B = b, P = p, Item = item, LineZ = p.Z, Step = b.W, Right = p.X + p.Radius }; m.FirstLeft = m.Right + 1; list.Add(m); if (AddTo(m, g)) return true; list.Remove(m);
        }
        return false;
    }
    private bool AddTo(Mine m, int g)
    {
        // Pairs stand on both sides of a belt that runs east through the patch; the pair nearest the road comes first.
        int w = m.B.W, pitch = w * 2 + 1, n = 0; var farm = m.B.Runs == "Field plot"; var kind = m.B.Name; var what = _c.Items[m.Item];
        for (var i = 0; i < 40; i++)
        {
            var x = m.Right - w + 1 - (i / 2) * w - i / 4; if (x < m.P.X - m.P.Radius) break; var north = i % 2 == 0; var z = north ? m.LineZ - w : m.LineZ + 1; if (!_m.Clear(x, z, w, w)) continue;
            if (!farm && _w.OreUnder(m.B, x, z, m.Item) < 4600) continue; n++;
            if (!m.Started) { for (var q = m.P.X - m.P.Radius; q <= m.Right; q++) for (var k = m.LineZ - w; k <= m.LineZ + w; k++) _m.Keep[_m.At(q, k)] = true; if (!Lead(m, g)) return false; m.Started = true; m.Group = g; }
            Put(kind, x, z, north ? 1 : 3, m.Item, farm ? $"grows {what.ToLowerInvariant()}" : $"digs {what.ToLowerInvariant()} for the road", g, m.Things); m.Built++;
            for (var q = m.FirstLeft - 1; q >= x + w / 2 - 1; q--) { if (_m.Top[_m.At(q, m.LineZ)] == 0 && !_m.Water[_m.At(q, m.LineZ)]) Put("belt", q, m.LineZ, 0, -1, $"carries {what} out of the {(farm ? "field" : "pit")}", g, m.Things); m.FirstLeft = Math.Min(m.FirstLeft, q); }
            if (m.B.Kw > 0) Wire(x - 1, z + (north ? w - 1 : 0), g, $"carries power to the {kind}s");
            return true;
        }
        return false;
    }
    /// <summary>The belt from a patch to its lane at the head of the road.</summary>
    private bool Lead(Mine m, int g)
    {
        var b = BeltOf(m.Item); var left = _lanes[b].L == m.Item; int ex = X0, ez = Row(b) + (left ? -1 : 1), ed = left ? 1 : 3; int sx = m.Right + 1, sz = m.LineZ; Road(b, X0 + 2, g);
        var path = Way(sx, sz, 0, ex, ez, ed); if (path is null) { Log.Add($"no way to lead {_c.Items[m.Item]} to the road"); return false; }
        var why = $"brings {_c.Items[m.Item]} to the road"; var ids = new List<int>();
        for (var i = 0; i < path.Count; i++)
        {
            var (x, z, d, far) = path[i]; if (!far) { Put("belt", x, z, d, -1, why, g, m.Things); continue; }
            var up = Put("belt_bridge_up", x, z, d, -1, why, g, m.Things); var (x2, z2, d2, _) = path[++i]; var down = Put("belt_bridge_down", x2, z2, d, -1, why, g, m.Things); _w.Pair(up, down);
        }
        return true;
    }

    private static readonly int[] Sx = [1, 0, -1, 0], Sz = [0, 1, 0, -1];
    /// <summary>The cheapest belt: straight if it can, over what is in the way by bridge. Starts at s going sd, its last tile is e and points ed.</summary>
    private List<(int X, int Z, int Dir, bool Bridge)>? Way(int sx, int sz, int sd, int ex, int ez, int ed)
    {
        // A state is a tile and the way the belt points on it. Bridges are found as jumps: up on this tile, down on a later one, same way.
        var n = _m.N; _stamp++; _open.Clear(); int S(int x, int z, int d) => (z * n + x) * 4 + d;
        bool Ok(int x, int z) => _m.In(x, z) && _m.Top[_m.At(x, z)] == 0 && !_m.Water[_m.At(x, z)] && (!_m.Keep[_m.At(x, z)] || x == ex && z == ez) && !(x >= X0 - 6 && x < X0 && z != ez && Head(z, x));
        for (var d = 0; d < 4; d++) if (d != ((sd + 2) & 3) && Ok(sx, sz)) { var s = S(sx, sz, d); _g[s] = d == sd ? 0 : 30; _from[s] = -1; _seen[s] = _stamp; _open.Enqueue(s, _g[s]); }
        var goal = S(ex, ez, ed); var found = false; var guard = 0;
        while (_open.TryDequeue(out var s, out _) && guard++ < 2000000)
        {
            if (s == goal) { found = true; break; }
            int d = s & 3, t = s >> 2, x = t % n, z = t / n, g = _g[s]; int ax = x + Sx[d], az = z + Sz[d];
            if (Ok(ax, az)) for (var e = 0; e < 4; e++) if (e != ((d + 2) & 3)) Try(S(ax, az, e), g + 10 + (e == d ? 0 : 25) + (_m.Ore[_m.At(ax, az)] != 0 ? 20 : 0), s);
            if (!Ok(ax, az) || Beside(ax, az)) for (var k = 2; k <= _w.BridgeReach; k++) { int bx = x + Sx[d] * k, bz = z + Sz[d] * k; if (!_m.In(bx, bz)) break; if (Ok(bx, bz)) { Try(S(bx, bz, d), g + 90 + 8 * k, s); if (k > 2 && !Beside(bx, bz)) break; } }
        }
        if (!found) return null; var back = new List<(int, int, int, bool)>(); for (var s = goal; s >= 0; s = _from[s]) { int t = s >> 2, p = _from[s]; back.Add((t % n, t / n, s & 3, false)); }
        back.Reverse(); for (var i = 0; i + 1 < back.Count; i++) if (Math.Abs(back[i].Item1 - back[i + 1].Item1) + Math.Abs(back[i].Item2 - back[i + 1].Item2) > 1) back[i] = (back[i].Item1, back[i].Item2, back[i].Item3, true);
        return back;
        // the last few tiles before the road are kept for the line that belongs there
        bool Head(int z, int x) { for (var b = 0; b < _lanes.Length; b++) { if (_c.Raws.ContainsKey(_lanes[b].L) && z == Row(b) - 1 || _c.Raws.ContainsKey(_lanes[b].R) && z == Row(b) + 1) return true; if (x == X0 - 1 && z == Row(b) && _beltFrom[b] < X0) return true; } return false; }
        void Try(int to, int cost, int from)
        {
            if (_seen[to] == _stamp && _g[to] <= cost) return; _seen[to] = _stamp; _g[to] = cost; _from[to] = from; int t = to >> 2; _open.Enqueue(to, cost + 10 * (Math.Abs(t % n - ex) + Math.Abs(t / n - ez)));
        }
        bool Beside(int x, int z) { for (var k = 0; k < 4; k++) { int a = x + Sx[k], b = z + Sz[k]; if (_m.In(a, b) && _m.Top[_m.At(a, b)] != 0) return true; } return false; }
    }

    // ---- the town ----
    /// <summary>Public houses round a square, homes in rows along two streets.</summary>
    public bool AddTown(string kind)
    {
        var b = _c.Building(kind); var g = _group++; var why = kind switch
        {
            "house" => "beds for six", "mess_hall" => "where the town eats, near the bakery", "study_house" => "where researchers use up study packs, deep in the town", "armoury" => "keeps the volunteers' arms, on the side the bugs come from", "aid_post" => "mends the hurt", _ => kind,
        };
        var (cx, cz) = kind switch { "mess_hall" => (TownX + 34, TownZ), "study_house" => (TownX + 47, TownZ), "armoury" => (TownX - 14, TownZ), "aid_post" => (TownX + 24, TownZ), _ => (0, 0) };
        if (kind != "house") { for (var k = 0; k < 40; k++) if (_m.Clear(cx + k, cz, b.W, b.H)) { Put(kind, cx + k, cz, 1, -1, why, g); return true; } return false; }
        for (; _townNext < 60; _townNext++)
        {
            int row = _townNext / 10, x = TownX + (_townNext % 10) * 7, z = TownZ + 10 + row * 7 + (row / 2) * 2; if (!_m.Clear(x, z, b.W, b.H)) continue; Put(kind, x, z, row % 2 == 0 ? 3 : 1, -1, why, g); _townNext++; return true;
        }
        return false;
    }
    public int Lander() { var id = _w.Plan(_c.Building("lander"), TownX, TownZ - 2, 0, -1, 0, "how we came; beds, stores and a little power until the town has its own"); _w.Finish(id); _postAt.Add(_m.At(TownX + 4, TownZ + 1)); return id; }
    public int Single(Building b, int x, int z, int dir, string why, int group) => _w.Fits(b, x, z, dir) ? Put(b.Name, x, z, dir, -1, why, group) : -1;
    public int Grave(int n) { int x = TownX + 78 + n % 12 * 2, z = TownZ + 10 + n / 12 * 4; if (!_m.Clear(x, z, 1, 2)) return -1; var id = Put("grave", x, z, 0, -1, "one of ours", _group++); return id; }
}
