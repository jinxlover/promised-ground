using System.Numerics;

namespace Dirtside.Sim.Battle;

// Ways round things that stand. In a battle nothing that stands moves, so the outer corners of everything solid are found once, with the
// shortest way between any two of them; a way is then: straight to a corner that can be seen, round corners, straight on.
// In a war buildings rise and fall, anywhere on the planet: each district of 128 m has its own corners, found when somebody first needs them there.
internal sealed partial class Footing
{
    /// <summary>Corners, the shortest way between any two, and the first corner on it.</summary>
    private sealed class CornerSet(Vector2[] at, float[] between, ushort[] via) { public readonly Vector2[] At = at; public readonly float[] Between = between; public readonly ushort[] Via = via; public static readonly CornerSet None = new([], [], []); }
    private CornerSet _corners = CornerSet.None; private const float Link = 150;
    public int Corners => _corners.At.Length;

    private bool Stands(int x, int z) => (uint)x < (uint)N && (uint)z < (uint)N && Shuts(x, z);
    /// <summary>v0.3.11 (v0311-spectate): something stands there for good. A gate's leaves don't: near it as from afar (Shut, ShutWide) the way leads through a gate, shut or not, and it opens for ours who come up to it. Before, whoever came while it was shut found no way and stood at the wall
    /// beside it; and each swing threw the tables round it away.</summary>
    private bool Shuts(int x, int z) => SolidAt(x, z) && !InDoor(x, z);
    private bool InDoor(int x, int z)
    {
        foreach (var d in _doors) { float c = MathF.Cos(d.Yaw), s = MathF.Sin(d.Yaw), dx = x - Half - d.X, dz = z - Half - d.Z; if (MathF.Abs(dx * c - dz * s) <= d.HalfWide + 0.35f && MathF.Abs(dx * s + dz * c) <= d.HalfThick + 0.35f) return true; } return false;
    }
    [Save.Made("the gates near the corners that are being found; filled before each use, under the lock on _sets")] private readonly List<Block> _doors = [];

    /// <summary>All corners among these squares, which must come in order and once each.</summary>
    private CornerSet FindCorners(IEnumerable<long> cells, bool together)
    {
        var found = new List<Vector2>(); foreach (var i in cells)
        {
            int x = (int)(i % N), z = (int)(i / N); if (x < 2 || z < 2 || x >= N - 2 || z >= N - 2 || Shuts(x, z)) continue; var outer = false; for (var k = 0; k < 4 && !outer; k++) { int dx = (k & 1) * 2 - 1, dz = (k >> 1) * 2 - 1; outer = Stands(x + dx, z + dz) && !Stands(x + dx, z) && !Stands(x, z + dz); }
            if (outer) found.Add(new Vector2(x - Half, z - Half));
        }
        if (found.Count == 0) return CornerSet.None; if (_war && found.Count > 8) Thin(found);
        var corner = found.ToArray(); var n = corner.Length; var between = new float[n * n]; var via = new ushort[n * n]; Array.Fill(between, 1e9f);
        void Row(int a) { for (var b = 0; b < n; b++) { via[a * n + b] = (ushort)b; if (a == b) between[a * n + b] = 0; else if (Open(corner[a].X, corner[a].Y, corner[b].X, corner[b].Y)) between[a * n + b] = Vector2.Distance(corner[a], corner[b]); } }
        if (_war) SeeCorners(corner, between, via); else if (together) Parallel.For(0, n, Row); else for (var a = 0; a < n; a++) Row(a);
        for (var k = 0; k < n; k++) for (var a = 0; a < n; a++) { if (a == k) continue; var ak = between[a * n + k]; if (ak > 1e8f) continue; Shorter(between.AsSpan(a * n, n), between.AsSpan(k * n, n), ak, via.AsSpan(a * n, n), via[a * n + k]); }
        return new CornerSet(corner, between, via);
    }

    /// <summary>v0.3.11 (v0311-spectate): which corners of a war's district see each other, as Open says, but asked of a copy of its squares (a byte each, made once for all of them), and once for each two. Near a fortress there are up to 35,000 such lines, and
    /// Open asks the pages at each step of each. Under the lock on _sets.</summary>
    private void SeeCorners(Vector2[] corner, float[] between, ushort[] via)
    {
        var n = corner.Length; int x0 = N, z0 = N, x1 = 0, z1 = 0; foreach (var c in corner) { int x = Near(c.X), z = Near(c.Y); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z); } x0 = Math.Max(0, x0 - 1); z0 = Math.Max(0, z0 - 1); x1 = Math.Min(N - 1, x1 + 1); z1 = Math.Min(N - 1, z1 + 1);
        var wide = x1 - x0 + 1; var size = wide * (z1 - z0 + 1); if (_squares.Length < size) _squares = new bool[size]; var s = _squares; Array.Clear(s, 0, size);
        for (var pz = z0 >> 5; pz <= z1 >> 5; pz++) for (var px = x0 >> 5; px <= x1 >> 5; px++)
        {
            if (PageFor(px << 5, pz << 5).Walls is not { } w) continue; // nothing is solid there; a page with nothing built on it may hold deep water, which Open stops at too
            for (var z = Math.Max(z0, pz << 5); z <= Math.Min(z1, (pz << 5) + 31); z++) for (var x = Math.Max(x0, px << 5); x <= Math.Min(x1, (px << 5) + 31); x++) s[(z - z0) * wide + x - x0] = w.Solid[(z & 31) << 5 | x & 31];
        }
        foreach (var d in _doors) { var r = Round(d); for (var z = Math.Max(z0, Near(d.Z - r)); z <= Math.Min(z1, Near(d.Z + r)); z++) for (var x = Math.Max(x0, Near(d.X - r)); x <= Math.Min(x1, Near(d.X + r)); x++) if (InDoor(x, z)) s[(z - z0) * wide + x - x0] = false; } // a gate is a way through
        for (var a = 0; a < n; a++)
        {
            via[a * n + a] = (ushort)a; between[a * n + a] = 0; for (var b = a + 1; b < n; b++) { via[a * n + b] = (ushort)b; via[b * n + a] = (ushort)a; var far = Vector2.Distance(corner[a], corner[b]); if (far < Link && Sees(corner[a], corner[b], far)) between[a * n + b] = between[b * n + a] = far; }
        }
        bool Sees(Vector2 from, Vector2 to, float len)
        {
            if (len < 0.5f) return true; var steps = (int)(len / 0.45f) + 1; float dx = (to.X - from.X) / steps, dz = (to.Y - from.Y) / steps, x = from.X + 0.5f + _h - x0, z = from.Y + 0.5f + _h - z0; // all of it lies inside the copy, so cutting off is rounding down
            for (var i = 1; i <= steps; i++) if (s[(int)(z + dz * i) * wide + (int)(x + dx * i)]) return false; return true; // a corner itself is never inside anything
        }
    }
    [Save.Made("scratch, filled before each use, under the lock on _sets")] private bool[] _squares = [];

    /// <summary>v0.3.11 (v0311-spectate): one row of the table of ways: wherever going by that corner (ak to it, then on along its row) is shorter than what the row holds, that is the way. Eight at a time: near a long wall with towers and gates there are up to 190
    /// corners, and the table is made again each time a gate swings (14 ms each, on the tick that asks first). The same answers as one by one.</summary>
    private static void Shorter(Span<float> row, ReadOnlySpan<float> on, float ak, Span<ushort> via, ushort first)
    {
        var b = 0; var wide = Vector<float>.Count; if (Vector.IsHardwareAccelerated && row.Length >= wide)
        {
            var add = new Vector<float>(ak); var least = new Vector<float>(1e-3f);
            for (; b <= row.Length - wide; b += wide) { var now = new Vector<float>(row[b..]); var by = add + new Vector<float>(on[b..]); var better = Vector.LessThan(by, now - least); if (Vector.EqualsAll(better, Vector<int>.Zero)) continue; Vector.ConditionalSelect(better, by, now).CopyTo(row[b..]); for (var j = 0; j < wide; j++) if (better[j] != 0) via[b + j] = first; }
        }
        for (; b < row.Length; b++) if (ak + on[b] < row[b] - 1e-3f) { row[b] = ak + on[b]; via[b] = first; }
    }

    /// <summary>v0.3.4 (v034-walls): a long diagonal line of cribs is a staircase of squares, a corner at every step, and the table of ways between corners grows as their count cubed. A corner
    /// with a corner on both sides of it along one diagonal (within 3 m) beside a wall's crib is a step in the middle of a staircase: dropped, so a run keeps its two ends. Only corners by a
    /// crib (a block standing by a key of its own): every building keeps all of its corners. Made when corners are found (never each tick).</summary>
    private void Thin(List<Vector2> found)
    {
        var at = new HashSet<long>(found.Count); foreach (var c in found) at.Add(Key(c)); var keep = new List<Vector2>(found.Count);
        foreach (var c in found)
        {
            var middle = false;
            for (var dz = -3; dz <= 3 && !middle; dz++) for (var dx = 1; dx <= 3 && !middle; dx++) { if (dz == 0) continue; middle = at.Contains(Key(c + new Vector2(dx, dz))) && at.Contains(Key(c - new Vector2(dx, dz))); }
            if (!middle || !ByCrib(c)) keep.Add(c);
        }
        found.Clear(); found.AddRange(keep);
        static long Key(Vector2 v) => (long)MathF.Round(v.X) * 1_000_003L + (long)MathF.Round(v.Y);
    }
    /// <summary>A wall's crib (standing by a key that is not its owner's place) stands within a metre of corner c.</summary>
    private bool ByCrib(Vector2 c) { foreach (var (number, owner, b) in _standing) { if (number == owner) continue; var r = Round(b) + 1; if (MathF.Abs(b.X - c.X) <= r && MathF.Abs(b.Z - c.Y) <= r) return true; } return false; }

    private IEnumerable<long> Everywhere() { for (var i = 0L; i < (long)N * N; i++) yield return i; }

    // ---- A war's buildings

    private const int District = 128, Beyond = 48; [Save.Made("from what stands")] private CornerSet?[] _sets = []; private int _districts; private ulong _sum;
    /// <summary>What stands, by its number: the one list from which every page's walls are made, so the order in which pages are made doesn't matter.</summary>
    /// <summary>v0.3.4 (v034-walls): Number is the key it stands by (a building's place; a wall's crib: WarState.Most + place x 128 + its piece), Owner the building's place it belongs to
    /// (what <see cref="OwnerAt"/> answers, + 1).</summary>
    private readonly List<(int Number, int Owner, Block Block)> _standing = [];

    [Save.Made("scratch, filled before each use, under the lock on _sets")] private readonly List<long> _cells = [];

    private static float Round(in Block b) => b.HalfWide + b.HalfThick + 1;

    /// <summary>The corners round a place. Found by whoever asks first; the answer depends only on what stands.</summary>
    private CornerSet CornersAt(float x, float z)
    {
        if (!_war) return _corners; int dx = Math.Clamp((int)(x + Half) / District, 0, _districts - 1), dz = Math.Clamp((int)(z + Half) / District, 0, _districts - 1); ref var r = ref _sets[dz * _districts + dx]; return Volatile.Read(ref r) ?? MakeCorners(ref r, dx, dz);
    }

    private CornerSet MakeCorners(ref CornerSet? r, int dx, int dz)
    {
        lock (_sets)
        {
            if (r is { } there) return there; float x0 = dx * District - Half - Beyond, z0 = dz * District - Half - Beyond, size = District + 2 * Beyond; var cells = _cells; cells.Clear(); _doors.Clear(); /* v0.3.11 (v0311-spectate): one list kept, sorted once, for a tree of nodes made anew each time */
            foreach (var (_, _, b) in _standing) { var e = Round(b); if (b.X + e < x0 || b.X - e > x0 + size || b.Z + e < z0 || b.Z - e > z0 + size) continue; if (b.Door) _doors.Add(b); for (var z = (int)(b.Z - e + Half); z <= b.Z + e + Half; z++) for (var x = (int)(b.X - e + Half); x <= b.X + e + Half; x++) if ((uint)x < N && (uint)z < N) cells.Add((long)z * N + x); }
            cells.Sort(); var last = 0; for (var j = 0; j < cells.Count; j++) if (j == 0 || cells[j] != cells[last - 1]) cells[last++] = cells[j]; cells.RemoveRange(last, cells.Count - last);
            var made = cells.Count == 0 ? CornerSet.None : FindCorners(cells, false); Volatile.Write(ref r, made); return made;
        }
    }

    /// <summary>The squares under a block become solid (a battle, once, before it begins).</summary>
    private void Fill(in Block block)
    {
        float c = MathF.Cos(block.Yaw), s = MathF.Sin(block.Yaw); var b = block with { X = block.X + block.Ahead * s, Z = block.Z + block.Ahead * c }; var r = Round(b);
        for (var z = (int)(b.Z - r + Half); z <= b.Z + r + Half; z++) for (var x = (int)(b.X - r + Half); x <= b.X + r + Half; x++)
        {
            if ((uint)x >= N || (uint)z >= N) continue; float dx = x - Half - b.X, dz = z - Half - b.Z, u = dx * c - dz * s, v = dx * s + dz * c;
            if (MathF.Abs(u) > b.HalfWide + 0.35f || MathF.Abs(v) > b.HalfThick + 0.35f) continue; var i = z * N + x; _solid[i] = true; _top[i] = MathF.Max(_top[i], _base[i] + b.Height);
        }
    }

    private void Reach(in Block b, int by) { var r = Round(b); for (var z = Near(b.Z - r) >> 5; z <= Near(b.Z + r) >> 5; z++) for (var x = Near(b.X - r) >> 5; x <= Near(b.X + r) >> 5; x++) { ref var n = ref _built[z * _across + x]; n = (byte)Math.Clamp(n + by, 0, 250); } }

    /// <summary>A building of a war stands from now on, or no longer does. Between steps or where one thread works alone.</summary>
    public void Stand(in Block block, bool on, int number) => Stand(block, on, number, number);
    /// <summary>v0.3.4 (v034-walls): the same, standing by a key of its own (a wall's crib) and belonging to the building at place owner. Loops, no lambdas: nothing made but the list's room.</summary>
    public void Stand(in Block block, bool on, int number, int owner)
    {
        var at = -1; for (var k = 0; k < _standing.Count; k++) if (_standing[k].Number == number) { at = k; break; } var swings = block.Door && (at < 0 || _standing[at].Block.Door); if (at >= 0) { Reach(_standing[at].Block, -1); _standing.RemoveAt(at); } if (on) Reach(block, 1);
        if (on) { at = -1; for (var k = 0; k < _standing.Count; k++) if (_standing[k].Number > number) { at = k; break; } _standing.Insert(at < 0 ? _standing.Count : at, (number, owner, block)); }
        var r = Round(block); foreach (var p in PagesIn(block.X - r, block.Z - r, block.X + r, block.Z + r)) Wall(p); if (_f.Land is { } land) { land.Liquid.Built ??= Stuck; land.Liquid.Reground(block.X, block.Z, r + 1); } /* Build 5: blood soaks nowhere under a building, again where it is gone */ var e = r + Beyond; int x0 = Math.Max(0, (int)((block.X - e + Half) / District)), x1 = Math.Min(_districts - 1, (int)((block.X + e + Half) / District)), z0 = Math.Max(0, (int)((block.Z - e + Half) / District)), z1 = Math.Min(_districts - 1, (int)((block.Z + e + Half) / District));
        if (!swings) /* v0.3.11 (v0311-spectate): a gate that swings changes no corner (Shuts) */ for (var z = z0; z <= z1; z++) for (var x = x0; x <= x1; x++) _sets[z * _districts + x] = null; _sum = Dice.Mix(_sum ^ (ulong)(number + 1) << 1 ^ (on ? 1UL : 0));
    }

    /// <summary>For the way maps: squares of a grid from x0, z0 in which something stands become 250.</summary>
    public void Shut(float x0, float z0, int side, float cell, byte[] squares)
    {
        foreach (var (_, _, b) in _standing)
        {
            if (b.Door || b.Open) continue; /* v0.3.4 (v034-walls): a gate is open ground to every way map: bugs path to it, ours walk up to it and so open it */ var r = Round(b) + cell; if (b.X + r < x0 || b.X - r > x0 + side * cell || b.Z + r < z0 || b.Z - r > z0 + side * cell) continue; float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw);
            var e = MathF.Sqrt((b.HalfWide + 2.5f) * (b.HalfWide + 2.5f) + (b.HalfThick + 2.5f) * (b.HalfThick + 2.5f)) + cell; // v0.3.4 (v034-walls): only the squares round the block (a wall stands as hundreds of small blocks)
            int ax = Math.Max(0, (int)MathF.Floor((b.X - e - x0) / cell)), bx = Math.Min(side - 1, (int)MathF.Floor((b.X + e - x0) / cell) + 1), az = Math.Max(0, (int)MathF.Floor((b.Z - e - z0) / cell)), bz = Math.Min(side - 1, (int)MathF.Floor((b.Z + e - z0) / cell) + 1);
            for (var z = az; z <= bz; z++) for (var x = ax; x <= bx; x++) { float dx = x0 + (x + 0.5f) * cell - b.X, dz = z0 + (z + 0.5f) * cell - b.Z; if (MathF.Abs(dx * c - dz * s) < b.HalfWide + 2.5f && MathF.Abs(dx * s + dz * c) < b.HalfThick + 2.5f) squares[z * side + x] = 250; }
        }
    }

    /// <summary>v0.1.2 (drive W3, B12 2.4): for a vehicle's way: squares of a grid from x0, z0 (side x side squares of cell metres) that a vehicle <paramref name="clear"/> metres
    /// either side of its middle can't stand on, because something that stands is that near, become 1; the rest are left as they are. Any thread that owns the squares.</summary>
    public void ShutWide(float x0, float z0, int side, float cell, byte[] squares, float clear)
    {
        foreach (var (_, _, block) in _standing)
        {
            if (block.Door || block.Open) continue; /* v0.3.4 (v034-walls): our vehicles plan through a gate (it opens for them) */ float c = MathF.Cos(block.Yaw), s = MathF.Sin(block.Yaw); var b = block with { X = block.X + block.Ahead * s, Z = block.Z + block.Ahead * c }; var r = Round(b) + clear + cell;
            if (b.X + r < x0 || b.X - r > x0 + side * cell || b.Z + r < z0 || b.Z - r > z0 + side * cell) continue;
            int ax = Math.Max(0, (int)((b.X - r - x0) / cell)), bx = Math.Min(side - 1, (int)((b.X + r - x0) / cell)), az = Math.Max(0, (int)((b.Z - r - z0) / cell)), bz = Math.Min(side - 1, (int)((b.Z + r - z0) / cell));
            for (var z = az; z <= bz; z++) for (var x = ax; x <= bx; x++)
            {
                float dx = x0 + (x + 0.5f) * cell - b.X, dz = z0 + (z + 0.5f) * cell - b.Z, u = MathF.Abs(dx * c - dz * s) - b.HalfWide - 0.35f, v = MathF.Abs(dx * s + dz * c) - b.HalfThick - 0.35f;
                var out2 = MathF.Max(0, u) * MathF.Max(0, u) + MathF.Max(0, v) * MathF.Max(0, v); if (out2 < clear * clear) squares[z * side + x] = 1;
            }
        }
    }

    /// <summary>Whether a block would stand on free, fairly level ground. Why: what is wrong, in plain words. Wet: water under it is allowed and left out of the level (Build 4: the offshore pump stands over the shore).</summary>
    public bool Fits(in Block b, float steep, out string why, bool wet = false)
    {
        why = ""; var r = Round(b); if (MathF.Abs(b.X) + r > Half - 6 || MathF.Abs(b.Z) + r > Half - 6) { why = "Too near the edge of the map"; return false; }
        float c = MathF.Cos(b.Yaw), s = MathF.Sin(b.Yaw), lo = 1e9f, hi = -1e9f; for (var z = (int)(b.Z - r + Half); z <= b.Z + r + Half; z++) for (var x = (int)(b.X - r + Half); x <= b.X + r + Half; x++)
        {
            float dx = x - Half - b.X, dz = z - Half - b.Z, u = dx * c - dz * s, v = dx * s + dz * c; if (MathF.Abs(u) > b.HalfWide + 1.5f || MathF.Abs(v) > b.HalfThick + 1.5f) continue; var water = WaterAt(x, z) > 0; if (water && !wet) { why = "In the water"; return false; } if (SolidAt(x, z)) { why = "Something stands there"; return false; } if (water) continue; var h = WalkAt(x, z); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h);
        }
        if (hi - lo > steep * 2 * MathF.Max(b.HalfWide, b.HalfThick) + 0.6f) { why = "Too steep"; return false; } return true;
    }

    /// <summary>Whether a person can walk straight from one place to the other.</summary>
    public bool Open(float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 0.5f) return true; if (_war && !Walled(ax, az, bx, bz)) return true; var n = (int)(len / 0.45f) + 1; dx /= n; dz /= n; var inside = Stuck(ax, az);
        for (var i = 1; i <= n; i++) { if (!Stuck(ax + dx * i, az + dz * i)) { inside = false; continue; } if (!inside) return false; } return true;
    }

    /// <summary>The same, and no deep water between. For the long ways of a war, which keep near rivers.</summary>
    public bool Clear(float ax, float az, float bx, float bz)
    {
        if (!Open(ax, az, bx, bz)) return false; float dx = bx - ax, dz = bz - az; var n = (int)(MathF.Sqrt(dx * dx + dz * dz) / 3) + 1; for (var i = 1; i <= n; i++) if (WaterAt(Near(ax + dx * i / n), Near(az + dz * i / n)) == 255) return false; return true;
    }

    /// <summary>Metres to walk from a to b round everything that stands, and where to walk to first. 1e9 when there is no way.</summary>
    public float Way(float ax, float az, float bx, float bz, out float x, out float z)
    {
        x = bx; z = bz; float dx = bx - ax, dz = bz - az; if (Open(ax, az, bx, bz)) return MathF.Sqrt(dx * dx + dz * dz); var s = CornersAt(ax, az); var n = s.At.Length;
        // A goal inside something is reached beside it.
        if (Stuck(bx, bz)) { var found = false; for (var r = 1; r <= 8 && !found; r++) for (var k = 0; k < 8 * r && !found; k++) { var t = k * MathF.Tau / (8 * r); float px = bx + MathF.Cos(t) * r, pz = bz + MathF.Sin(t) * r; if (!Stuck(px, pz)) { bx = px; bz = pz; found = true; } } if (!found) return 1e9f; x = bx; z = bz; if (Open(ax, az, bx, bz)) return MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); }
        var link = _war ? Link : 1e9f; Span<int> last = stackalloc int[n]; var lasts = 0; for (var k = 0; k < n; k++) if (Vector2.DistanceSquared(s.At[k], new Vector2(bx, bz)) < link * link && Open(s.At[k].X, s.At[k].Y, bx, bz)) last[lasts++] = k; var to = new Vector2(bx, bz); var from = new Vector2(ax, az); var best = 1e9f;
        for (var k = 0; k < n; k++)
        {
            var d = Vector2.Distance(from, s.At[k]); if (d >= best || d > link) continue; var rest = 1e9f; var end = -1; for (var e = 0; e < lasts; e++) { var r = s.Between[k * n + last[e]] + Vector2.Distance(s.At[last[e]], to); if (r < rest) { rest = r; end = last[e]; } }
            if (end < 0 || d + rest >= best || !Open(ax, az, s.At[k].X, s.At[k].Y)) continue; best = d + rest; var at = s.At[k]; if (d < 0.8f) at = k == end ? to : s.At[s.Via[k * n + end]]; x = at.X; z = at.Y;
        }
        return best;
    }
}
