using System.Numerics;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Render.Rt;

/// <summary>
/// RT: which squares of ground the traced scene holds, with no graphics card in it (so it can be checked). Three sizes of square round the point
/// the camera looks at: 16 m squares measured every 0.5 m out to about 100 m, 32 m squares every 2 m to about 400 m, 128 m squares every 8 m to
/// about 1.5 km. The finer rings are cut out of the coarser on whole squares, so nothing overlaps and nothing is left open. A square that is not
/// measured yet is stood in for by the coarser one under it.
/// </summary>
public sealed class RtGroundMap
{
    public const int Levels = 3;
    public static readonly float[] Size = [16, 32, 128];
    public static readonly float[] Step = [0.5f, 2, 8];
    /// <summary>Points along one side of a square (33 x 33, 17 x 17, 17 x 17).</summary>
    public static readonly int[] Side = [33, 17, 17];
    /// <summary>Squares along one side of each ring: 7 squares of 32 m, 7 of 128 m and 25 of 128 m, in squares of the ring's own size.</summary>
    public static readonly int[] Across = [14, 28, 25];
    /// <summary>From the point looked at, the finest ring reaches at least this far along x and z, and the middle ring this far (rt.glsl rtGroundBias has the same).</summary>
    public const float FineReach = 96, MiddleReach = 384;

    private const byte Free = 0, Wanted = 1, Ready = 2, Stale = 3;

    public readonly record struct Chunk(int Level, int Slot);

    private sealed class Ring(int across)
    {
        public readonly int N = across; public int X0 = int.MinValue, Z0;
        public readonly long[] Key = new long[across * across]; public readonly byte[] State = new byte[across * across];
        public readonly Dictionary<long, int> At = new(across * across); public readonly int[] Spare = new int[across * across]; public int SpareCount;
        public bool Holds(int x, int z) => (uint)(x - X0) < (uint)N && (uint)(z - Z0) < (uint)N;
    }

    private readonly Ring[] _rings = [new(Across[0]), new(Across[1]), new(Across[2])];
    private readonly bool[] _split1 = new bool[49], _split2 = new bool[49];

    public RtGroundMap() { foreach (var r in _rings) { r.SpareCount = r.Spare.Length; for (var i = 0; i < r.Spare.Length; i++) r.Spare[i] = r.Spare.Length - 1 - i; } }

    private static long KeyOf(int x, int z) => (long)x << 32 | (uint)z;
    /// <summary>Squares a ring of this level holds: every slot has a mesh of its own.</summary>
    public static int Slots(int level) => Across[level] * Across[level];
    public static int Points(int level) => Side[level] * Side[level];
    /// <summary>The square in this slot (its number along x and z, in squares of its level's size); false for a slot not in use.</summary>
    public bool Square(Chunk c, out int x, out int z)
    {
        var r = _rings[c.Level]; x = (int)(r.Key[c.Slot] >> 32); z = (int)r.Key[c.Slot]; return r.State[c.Slot] != Free;
    }

    /// <summary>The first square of a ring along one axis, for a point looked at.</summary>
    public static int First(int level, double focus) => level switch
    {
        0 => ((int)Math.Floor(focus / 32) - 3) * 2,
        1 => ((int)Math.Floor(focus / 128) - 3) * 4,
        _ => (int)Math.Floor(focus / 128) - 12,
    };

    /// <summary>The camera looks at this point of the map now. Squares that fell out of a ring give their slots to the ones that came in, which
    /// wait to be measured. True when anything changed.</summary>
    public bool Move(double focusX, double focusZ)
    {
        var any = false;
        for (var l = 0; l < Levels; l++)
        {
            var r = _rings[l]; int x0 = First(l, focusX), z0 = First(l, focusZ); if (x0 == r.X0 && z0 == r.Z0) continue;
            r.X0 = x0; r.Z0 = z0; any = true;
            for (var s = 0; s < r.State.Length; s++)
            {
                if (r.State[s] == Free) continue; int x = (int)(r.Key[s] >> 32), z = (int)r.Key[s];
                if (!r.Holds(x, z)) { r.At.Remove(r.Key[s]); r.State[s] = Free; r.Spare[r.SpareCount++] = s; }
            }
            for (var z = z0; z < z0 + r.N; z++) for (var x = x0; x < x0 + r.N; x++)
            {
                var key = KeyOf(x, z); if (r.At.ContainsKey(key)) continue;
                var s = r.Spare[--r.SpareCount]; r.At[key] = s; r.Key[s] = key; r.State[s] = Wanted;
            }
        }
        return any;
    }

    /// <summary>The ground changed inside this rectangle of the map (metres): every measured square of the two finer rings with a point in or beside it
    /// is measured again. The coarsest ring is the untouched land, which does not change. Returns how many were marked.</summary>
    public int Mark(double x0, double z0, double x1, double z1)
    {
        var marked = 0;
        for (var l = 0; l < 2; l++)
        {
            // A point's height reaches half a metre past the change (the ground blends between its 0.25 m cells); a square's edge points are its neighbour's too.
            var r = _rings[l]; double size = Size[l], reach = 0.5;
            int ax = Math.Max((int)Math.Ceiling((x0 - reach) / size) - 1, r.X0), bx = Math.Min((int)Math.Floor((x1 + reach) / size), r.X0 + r.N - 1);
            int az = Math.Max((int)Math.Ceiling((z0 - reach) / size) - 1, r.Z0), bz = Math.Min((int)Math.Floor((z1 + reach) / size), r.Z0 + r.N - 1);
            for (var z = az; z <= bz; z++) for (var x = ax; x <= bx; x++)
                if (r.At.TryGetValue(KeyOf(x, z), out var s) && r.State[s] == Ready) { r.State[s] = Stale; marked++; }
        }
        return marked;
    }

    /// <summary>Squares to measure now, most needed first: holes in the far ring, then in the middle one, then changed ground close by, new close squares,
    /// changed ground further off. Stops when <paramref name="points"/> are spent (always gives one), or never when <paramref name="all"/>. What it
    /// gives counts as measured from here on.</summary>
    public int Work(Span<Chunk> into, int points, bool all)
    {
        var n = 0; var left = points;
        Take(2, Wanted, into, ref n, ref left, all); Take(1, Wanted, into, ref n, ref left, all); Take(0, Stale, into, ref n, ref left, all);
        Take(0, Wanted, into, ref n, ref left, all); Take(1, Stale, into, ref n, ref left, all); Take(2, Stale, into, ref n, ref left, all);
        return n;
    }

    private void Take(int level, byte state, Span<Chunk> into, ref int n, ref int left, bool all)
    {
        var r = _rings[level]; var cost = Points(level);
        for (var s = 0; s < r.State.Length && n < into.Length; s++)
        {
            if (r.State[s] != state) continue;
            if (!all && left < cost && n > 0) return;
            r.State[s] = Ready; into[n++] = new Chunk(level, s); left -= cost;
        }
    }

    private bool IsReady(int level, int x, int z) => _rings[level].At.TryGetValue(KeyOf(x, z), out var s) && _rings[level].State[s] >= Ready;

    /// <summary>The squares that make up the ground this frame: every part of the far ring's area once and only once, by the finest square that is measured there.</summary>
    public int Visible(Span<Chunk> into)
    {
        Ring fine = _rings[0], middle = _rings[1], far = _rings[2]; var n = 0;
        // Which 128 m squares are wholly taken over by their sixteen 32 m squares, and which 32 m squares by their four of 16 m.
        int fx = middle.X0 >> 2, fz = middle.Z0 >> 2, mx = fine.X0 >> 1, mz = fine.Z0 >> 1;
        for (var j = 0; j < 7; j++) for (var i = 0; i < 7; i++)
        {
            var whole = true; for (var b = 0; b < 4 && whole; b++) for (var a = 0; a < 4 && whole; a++) whole = IsReady(1, (fx + i) * 4 + a, (fz + j) * 4 + b);
            _split2[j * 7 + i] = whole;
            _split1[j * 7 + i] = IsReady(0, (mx + i) * 2, (mz + j) * 2) && IsReady(0, (mx + i) * 2 + 1, (mz + j) * 2) && IsReady(0, (mx + i) * 2, (mz + j) * 2 + 1) && IsReady(0, (mx + i) * 2 + 1, (mz + j) * 2 + 1);
        }
        bool Split2(int x, int z) => (uint)(x - fx) < 7u && (uint)(z - fz) < 7u && _split2[(z - fz) * 7 + (x - fx)];
        bool Split1(int x, int z) => (uint)(x - mx) < 7u && (uint)(z - mz) < 7u && _split1[(z - mz) * 7 + (x - mx)];
        for (var s = 0; s < far.State.Length && n < into.Length; s++)
            if (far.State[s] >= Ready && !Split2((int)(far.Key[s] >> 32), (int)far.Key[s])) into[n++] = new Chunk(2, s);
        for (var s = 0; s < middle.State.Length && n < into.Length; s++)
        {
            if (middle.State[s] < Ready) continue; int x = (int)(middle.Key[s] >> 32), z = (int)middle.Key[s];
            if (Split2(x >> 2, z >> 2) && !Split1(x, z)) into[n++] = new Chunk(1, s);
        }
        for (var s = 0; s < fine.State.Length && n < into.Length; s++)
        {
            if (fine.State[s] < Ready) continue; int x = (int)(fine.Key[s] >> 32), z = (int)fine.Key[s];
            if (Split1(x >> 1, z >> 1) && Split2(x >> 3, z >> 3)) into[n++] = new Chunk(0, s);
        }
        return n;
    }
}

/// <summary>
/// RT: the land as meshes rays can hit. The drawn ground is made on the card from height pictures and has no triangles to give, so this measures
/// <see cref="Earth.Height"/> itself: shell holes and open trenches are in that one surface, so the trench meshes and the ground's cut-outs need
/// nothing of their own. Squares as <see cref="RtGroundMap"/> lays them out; each keeps its triangles for good and only its heights move, so a
/// change of the ground (or a square given to another place) is a refit, never a new build. Points are local to the square with y as on the map,
/// and the instance puts the square's corner in the picture: moving the picture's zero point costs nothing.
/// On the main thread (Earth is not safe from others); a frame measures at most <see cref="RayBudget.GroundPoints"/> points, except the first
/// frame and a frame whose time is the frame before's (a cut settling), which measure everything.
/// </summary>
public sealed class RtGround : IDisposable
{
    /// <summary>What a bounce off the ground looks like when no look has been given (<see cref="RayScene.Ground"/> is the look's own).</summary>
    public static readonly Vector3 Colour = new(0.19f, 0.17f, 0.14f);

    private readonly GpuContext _gpu; private readonly Earth _earth; private readonly RtGroundMap _map = new();
    private readonly Blas[][] _meshes = new Blas[RtGroundMap.Levels][];
    private readonly RtGroundMap.Chunk[] _work, _seen; private readonly Func<double, double, float> _now, _untouched;
    private int _changes; private float _time = float.NaN; private bool _made;

    /// <summary>Squares measured in the last frame, and squares in the scene.</summary>
    public int LastMeasured { get; private set; } public int LastPlaced { get; private set; }
    public int Triangles { get; private set; }

    public RtGround(GpuContext gpu, Earth earth)
    {
        _gpu = gpu; _earth = earth; _now = earth.Height; _untouched = earth.Land.Height;
        var slots = RtGroundMap.Slots(0) + RtGroundMap.Slots(1) + RtGroundMap.Slots(2); _work = new RtGroundMap.Chunk[slots]; _seen = new RtGroundMap.Chunk[slots];
    }

    /// <summary>The points of one square: <paramref name="side"/> x <paramref name="side"/> of them, <paramref name="step"/> apart, x and z from the square's
    /// corner (0 up), y the height of the map at that point. Row by row along x.</summary>
    public static void Fill(Span<float> positions, Func<double, double, float> height, double cornerX, double cornerZ, float step, int side)
    {
        var at = 0;
        for (var j = 0; j < side; j++) for (var i = 0; i < side; i++)
        {
            positions[at++] = i * step; positions[at++] = height(cornerX + (double)i * step, cornerZ + (double)j * step); positions[at++] = j * step;
        }
    }

    /// <summary>Two triangles a cell of a square with <paramref name="side"/> points a side, the same for every square of that size.</summary>
    public static uint[] Indices(int side)
    {
        var all = new uint[(side - 1) * (side - 1) * 6]; var at = 0;
        for (var j = 0; j < side - 1; j++) for (var i = 0; i < side - 1; i++)
        {
            uint a = (uint)(j * side + i), b = a + 1, c = a + (uint)side, d = c + 1;
            all[at++] = a; all[at++] = c; all[at++] = d; all[at++] = a; all[at++] = d; all[at++] = b;
        }
        return all;
    }

    /// <summary>Where on the map the finest ground should be: where the camera's middle ray meets the land, but no further off than 70 m, or three
    /// times the camera's height over the ground when that is more (a high camera looks far; a man on foot needs the ground at his feet).</summary>
    public static (double X, double Z) Focus(Vector3 eye, Vector3 forward, double originX, double originZ, Func<double, double, float> height)
    {
        var over = eye.Y - height(eye.X + originX, eye.Z + originZ); var most = MathF.Max(70, 3 * over);
        if (forward.LengthSquared() < 1e-6f) return (eye.X + originX, eye.Z + originZ);
        forward = Vector3.Normalize(forward); var d = 2f;
        for (; d < most; d *= 1.15f) { var p = eye + forward * d; if (p.Y < height(p.X + originX, p.Z + originZ)) break; }
        var hit = eye + forward * MathF.Min(d, most); return (hit.X + originX, hit.Z + originZ);
    }

    private Func<double, double, float> HeightOf(int level) => level == 2 ? _untouched : _now;

    /// <summary>Each frame, after the drawn ground has chosen its zero point: measures what is due and puts the ground into the scene.</summary>
    public void Update(RayScene scene, in FrameInfo frame, double originX, double originZ)
    {
        var (fx, fz) = Focus(frame.CameraPosition, frame.Forward, originX, originZ, _untouched);
        scene.Focus = new Vector2((float)(fx - originX), (float)(fz - originZ));
        var all = _earth.Changes;
        for (; _changes < all.Count; _changes++) { var c = all[_changes]; if (c.Height && _made) _map.Mark(c.X0, c.Z0, c.X1, c.Z1); }
        _map.Move(fx, fz);
        var settle = !_made || frame.Time == _time; _time = frame.Time;
        var n = _map.Work(_work, scene.Budget.GroundPoints, settle); LastMeasured = n;
        if (!_made) Make(n);
        else for (var i = 0; i < n; i++)
        {
            var c = _work[i]; _map.Square(c, out var x, out var z); var mesh = _meshes[c.Level][c.Slot]; double size = RtGroundMap.Size[c.Level];
            Fill(mesh.Positions, HeightOf(c.Level), x * size, z * size, RtGroundMap.Step[c.Level], RtGroundMap.Side[c.Level]);
            scene.QueueRefit(mesh);
        }

        var seen = _map.Visible(_seen); var slots = scene.Reserve(seen, out var first); LastPlaced = slots.IsEmpty ? 0 : seen; if (slots.IsEmpty) return;
        var colours = scene.Colours(first, seen); var tone = RayScene.PackGround(scene.Ground); // T5: the look's ground colour, marked as facing up
        for (var i = 0; i < seen; i++)
        {
            var c = _seen[i]; _map.Square(c, out var x, out var z); double size = RtGroundMap.Size[c.Level];
            slots[i] = RtInstance.MakeYaw(_meshes[c.Level][c.Slot].Address.Value, new Vector3((float)(x * size - originX), 0, (float)(z * size - originZ)), 0, Vector3.One, RayScene.Static, first + i);
            colours[i] = tone;
        }
    }

    /// <summary>The first frame: every square of every ring measured and built in one go (the first <paramref name="n"/> of the work list are all of them).</summary>
    private void Make(int n)
    {
        var total = 0; for (var i = 0; i < n; i++) total += RtGroundMap.Points(_work[i].Level) * 3;
        var points = new float[total]; var indices = new uint[RtGroundMap.Levels][]; var sources = new BlasSource[n]; var at = 0; Triangles = 0;
        for (var l = 0; l < RtGroundMap.Levels; l++) { indices[l] = Indices(RtGroundMap.Side[l]); _meshes[l] = new Blas[RtGroundMap.Slots(l)]; }
        for (var i = 0; i < n; i++)
        {
            var c = _work[i]; _map.Square(c, out var x, out var z); double size = RtGroundMap.Size[c.Level]; var count = RtGroundMap.Points(c.Level) * 3;
            Fill(points.AsSpan(at, count), HeightOf(c.Level), x * size, z * size, RtGroundMap.Step[c.Level], RtGroundMap.Side[c.Level]);
            sources[i] = new BlasSource(points.AsMemory(at, count), indices[c.Level], AllowUpdate: true); at += count; Triangles += indices[c.Level].Length / 3;
        }
        var made = Blas.BuildMany(_gpu, sources);
        for (var i = 0; i < n; i++) _meshes[_work[i].Level][_work[i].Slot] = made[i];
        _made = true;
    }

    public void Dispose()
    {
        foreach (var level in _meshes) if (level is not null) foreach (var m in level) m?.Dispose();
    }
}
