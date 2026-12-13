using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// Floors and walls of every trench, as meshes cut along the exact lines where the floor and the lip lie, in squares of 16 m that are
/// remade when the ground changes there. Any bend, crossing, dead end or shell hole in the wall comes out of the distance field by itself.
/// Timber stands against the walls wherever there is still a wall to hold it.
/// </summary>
public sealed unsafe class TrenchWorks(GpuContext gpu, Earth earth) : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Vertex { public Vector3 Position, Normal; public Vector4 Along; }

    private sealed class Square { public UploadBuffer? Up; public VkBuffer Buffer; public nint At; public int Capacity, Count; public Vector3 Min, Max; } // v0.2 (frames): copied to the card at the submit

    private const float Step = 0.5f;
    private const int RemakesAFrame = 2;
    private readonly Dictionary<(int, int), Square> _squares = []; private readonly Queue<(int, int)> _due = new(); private readonly HashSet<(int, int)> _isDue = []; private readonly List<Vertex> _v = [];
    private double _ox, _oz; private int _seen; private bool _first = true;

    public long Version { get; private set; }
    /// <summary>Grows when a trench was dug, filled or hit: the timber should be laid again.</summary>
    public long TimberVersion { get; private set; }
    public int Triangles => _squares.Values.Sum(s => s.Count) / 3;

    public void Prepare(double originX, double originZ)
    {
        if (originX != _ox || originZ != _oz) { _ox = originX; _oz = originZ; foreach (var k in _squares.Keys) Due(k); }
        var all = earth.Changes;
        for (; _seen < all.Count; _seen++)
        {
            // A floor follows the ground worn down round it (Earth.TrenchBase, from the 16 m copies), so trenches up to a square and a half further off change too (a 16 m copy reaches 24 m past the change).
            var c = all[_seen]; if (!c.Height) continue; var any = false;
            for (var z = (int)Math.Floor((c.Z0 - 25) / 16); z <= (int)Math.Floor((c.Z1 + 25) / 16); z++) for (var x = (int)Math.Floor((c.X0 - 25) / 16); x <= (int)Math.Floor((c.X1 + 25) / 16); x++)
                if (earth.PageAt(0, x, z) is { Trench: true }) { Due((x, z)); any = true; }
            if (any) TimberVersion++;
        }
        for (var i = 0; _due.Count > 0 && (_first || i < RemakesAFrame); i++) { var k = _due.Dequeue(); _isDue.Remove(k); Make(k); Version++; }
        _first = false;
    }

    private void Due((int, int) k) { if (_isDue.Add(k)) _due.Enqueue(k); }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)] private void Make((int X, int Z) k)
    {
        _v.Clear(); const int n = (int)(16 / Step); var d = new float[(n + 1) * (n + 1)]; var any = false;
        for (var j = 0; j <= n; j++) for (var i = 0; i <= n; i++) { earth.Look(k.X * 16.0 + i * Step, k.Z * 16.0 + j * Step, out _, out var t); d[j * (n + 1) + i] = t; any |= t < Earth.TopHalf; }
        if (any) for (var j = 0; j < n; j++) for (var i = 0; i < n; i++)
        {
            var a = new Vector3(i * Step, j * Step, d[j * (n + 1) + i]); var b = new Vector3(i * Step, (j + 1) * Step, d[(j + 1) * (n + 1) + i]); var c = new Vector3((i + 1) * Step, (j + 1) * Step, d[(j + 1) * (n + 1) + i + 1]); var e = new Vector3((i + 1) * Step, j * Step, d[j * (n + 1) + i + 1]);
            Triangle(k, a, b, c); Triangle(k, a, c, e);
        }
        if (_v.Count == 0) { if (_squares.Remove(k, out var gone)) gone.Up?.Dispose(); return; }
        if (!_squares.TryGetValue(k, out var s)) _squares[k] = s = new Square();
        if (s.Capacity < _v.Count)
        {
            s.Up?.Dispose();                 // v0.2 (frames): goes once the frames that may draw it have finished
            s.Capacity = _v.Count * 5 / 4 + 64; s.Up = GroundTiles.HostBuffer(gpu, (long)s.Capacity * sizeof(Vertex), VkBufferUsageFlags.VertexBufferBit); (s.Buffer, s.At) = (s.Up.Buffer, (nint)s.Up.Data);
        }
        CollectionsMarshal.AsSpan(_v).CopyTo(new Span<Vertex>((void*)s.At, s.Capacity)); s.Up!.Flush((long)_v.Count * sizeof(Vertex));
        s.Count = _v.Count; s.Min = new Vector3(float.MaxValue); s.Max = new Vector3(float.MinValue); foreach (var v in _v) { s.Min = Vector3.Min(s.Min, v.Position); s.Max = Vector3.Max(s.Max, v.Position); }
    }

    /// <summary>The mesh reaches this far, the last of it tucked under the ground, so no light shows between them on a torn lip.</summary>
    private const float Lip = Earth.TopHalf + 0.22f;

    /// <summary>One triangle of the grid (x, z, distance to the trench line), cut at the lip and at the foot of the wall.</summary>
    private void Triangle((int X, int Z) k, Vector3 a, Vector3 b, Vector3 c)
    {
        if (a.Z >= Lip && b.Z >= Lip && c.Z >= Lip) return;
        Span<Vector3> tri = [a, b, c]; Span<Vector3> inside = stackalloc Vector3[8], part = stackalloc Vector3[10]; var n = Clip(tri, Lip, true, inside);
        var m = Clip(inside[..n], Earth.FloorHalf, true, part); if (m >= 3) Put(k, part[..m], false);
        m = Clip(inside[..n], Earth.FloorHalf, false, part); if (m < 3) return;
        Span<Vector3> wall = stackalloc Vector3[12]; n = Clip(part[..m], Earth.TopHalf, true, wall); if (n >= 3) Put(k, wall[..n], true);
        n = Clip(part[..m], Earth.TopHalf, false, wall); if (n >= 3) Put(k, wall[..n], true);
    }

    private static int Clip(ReadOnlySpan<Vector3> p, float at, bool below, Span<Vector3> o)
    {
        var n = 0;
        for (var i = 0; i < p.Length; i++)
        {
            var a = p[i]; var b = p[(i + 1) % p.Length]; var ia = a.Z <= at == below || a.Z == at; var ib = b.Z <= at == below || b.Z == at;
            if (ia) o[n++] = a;
            if (ia != ib) { var q = Vector3.Lerp(a, b, (at - a.Z) / (b.Z - a.Z)); q.Z = at; o[n++] = q; }
        }
        return n;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)] private void Put((int X, int Z) k, ReadOnlySpan<Vector3> p, bool wall)
    {
        // Which way the wall faces: down the slope of the distance.
        Vector2 down = default;
        if (wall) { var c = Vector3.Zero; foreach (var q in p) c += q; c /= p.Length; var x = k.X * 16.0 + c.X; var z = k.Z * 16.0 + c.Y; const double e = 0.3; earth.Look(x - e, z, out _, out var a); earth.Look(x + e, z, out _, out var b); earth.Look(x, z - e, out _, out var f); earth.Look(x, z + e, out _, out var g); down = new Vector2(a - b, f - g); down = down.LengthSquared() > 1e-8f ? Vector2.Normalize(down) : Vector2.UnitX; }
        var along = new Vector2(-down.Y, down.X); Span<Vertex> v = stackalloc Vertex[p.Length];
        for (var i = 0; i < p.Length; i++)
        {
            var x = k.X * 16.0 + p[i].X; var z = k.Z * 16.0 + p[i].Y; var low = earth.Base(x, z); var cut = earth.TrenchBase(x, z); earth.Look(x, z, out var rise, out _); var top = low + rise; var y = earth.TrenchHeight(cut, top, p[i].Z) - Math.Clamp((p[i].Z - Earth.TopHalf) * 0.5f, 0, 0.1f); var depth = Math.Max(0, top - Math.Min(top, cut - earth.TrenchDepth));
            v[i] = new Vertex { Position = new Vector3((float)(x - _ox), y, (float)(z - _oz)), Normal = Vector3.UnitY, Along = new Vector4(wall ? (float)(x * along.X % 512 + z * along.Y % 512) : 0, top - y, depth, wall ? 1 : 0) };
        }
        if (wall) { var lean = Vector3.Normalize(new Vector3(down.X, (Earth.TopHalf - Earth.FloorHalf) / earth.TrenchDepth, down.Y)); for (var i = 0; i < v.Length; i++) v[i].Normal = lean; }
        for (var i = 1; i + 1 < v.Length; i++) { _v.Add(v[0]); _v.Add(v[i]); _v.Add(v[i + 1]); }
    }

    public void Draw(CommandBuffer commands, ReadOnlySpan<Vector4> planes, VkPipeline pipeline)
    {
        var bound = false;
        foreach (var s in _squares.Values)
        {
            if (!GroundTiles.BoxVisible(planes, s.Min, s.Max)) continue;
            if (!bound) { commands.BindPipeline(VkPipelineBindPoint.Graphics, pipeline); bound = true; }
            commands.BindVertexBuffers(0, [s.Buffer], [new ByteSize64(0)]); commands.Draw(s.Count, 1, 0, 0);
        }
    }

    /// <summary>The revetment models' height from floor to lip (m), as modelled (tools/blender): squeezed to the trench's own depth when planted.</summary>
    private const float ModuleLip = 1.7f;

    /// <summary>Where timber stands now: one matrix for each metre of wall that is still whole, and for the boards on the floor.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)] public void Timber(List<Matrix4x4>[] walls, List<Matrix4x4> boards)
    {
        foreach (var w in walls) w.Clear(); boards.Clear();
        var all = earth.Trenches; var n = Runs(all);
        for (var i = 0; i < n; i++)
        {
            // v0.1.8 (items 7, 10): the pieces of one straight line, laid in any order (dug from either end, several men at once, mixed with other lines' pieces), are timbered as
            // one run wherever they touch, so a foxhole dug bit by bit gets whole planks, not squeezed ones.
            ref var run = ref _run[i]; double nx = -run.Uz, nz = run.Ux, x0 = run.Ux * run.S0 + nx * run.O, z0 = run.Uz * run.S0 + nz * run.O, x1 = run.Ux * run.S1 + nx * run.O, z1 = run.Uz * run.S1 + nz * run.O;
            var d = new Vector2((float)(x1 - x0), (float)(z1 - z0)); var length = d.Length(); if (length < 0.4f) continue; d /= length; var slots = Math.Max(1, (int)MathF.Round(length)); var each = length / slots;
            for (var s = 0; s < slots; s++)
            {
                var pick = Dice.Mix((ulong)BitConverter.DoubleToInt64Bits(x0 * 31 + z0) + (ulong)s * 7919); double mx = x0 + d.X * (s + 0.5) * each, mz = z0 + d.Y * (s + 0.5) * each;
                for (var side = -1; side <= 1; side += 2)
                {
                    if ((pick >> (side + 9) & 15) == 0) continue;                    // a gap here and there
                    Plank(walls, mx, mz, new Vector2(d.Y, -d.X) * side, each, pick);
                }
                if ((pick & 7) < 5) { earth.Look(mx, mz, out var r, out var q); if (q < 0.15f && r > -0.5f) { var y = earth.Height(mx, mz) - 0.01f - (pick >> 40 & 7) * 0.004f; boards.Add(new Matrix4x4(d.X, 0, d.Y, 0, 0, 1, 0, 0, -d.Y, 0, d.X, 0, (float)(mx - _ox) - d.X * 0.5f, y, (float)(mz - _oz) - d.Y * 0.5f, 1)); } }
            }
            // v0.1.8 (item 10): the rounded ends of the hole are timbered too, plank by plank round the half circle, so a foxhole's lining follows its oval (where the trench goes
            // on past an end, into another piece or line, there is no end wall: Plank's own test finds no whole wall there either).
            var seed = Dice.Mix((ulong)BitConverter.DoubleToInt64Bits(x1 * 17 + z1 * 3));
            End(walls, x0, z0, -d, seed); End(walls, x1, z1, d, seed >> 16 | seed << 48);
        }
    }

    /// <summary>A stretch of one straight line: its way (bucketed by angle and offset, so pieces of the same line share them), and metres S0 to S1 along it.</summary>
    private struct Run { public long KA, KO; public double Ux, Uz, O, S0, S1; }
    private struct RunOrder : IComparer<Run> { public readonly int Compare(Run a, Run b) => a.KA != b.KA ? a.KA.CompareTo(b.KA) : a.KO != b.KO ? a.KO.CompareTo(b.KO) : a.S0.CompareTo(b.S0); }
    /// <summary>Scratch of Timber (render thread only): the pieces, then the runs they join into.</summary>
    private Run[] _run = new Run[256];

    /// <summary>v0.1.8: the trench pieces joined into runs: pieces on the same line (angle within a hundredth of a radian, offset within 10 cm) that touch or overlap become one.
    /// The count of runs, in _run.</summary>
    private int Runs(IReadOnlyList<TrenchPiece> all)
    {
        if (_run.Length < all.Count) _run = new Run[Math.Max(all.Count, _run.Length * 2)]; var m = 0; const double Step = 0.01, Off = 0.1; var turn = (long)Math.Round(Math.PI / Step);
        for (var i = 0; i < all.Count; i++)
        {
            var t = all[i]; if (t.Bare) continue; /* v0.3.4 (v034-walls): a wall's ditch is a raw scar: no timber */ double dx = t.X1 - t.X0, dz = t.Z1 - t.Z0, l = Math.Sqrt(dx * dx + dz * dz); if (l < 1e-4) continue; dx /= l; dz /= l;
            var a = Math.Atan2(dz, dx); if (a < 0) { a += Math.PI; dx = -dx; dz = -dz; } var ka = (long)Math.Round(a / Step); if (ka >= turn) { ka = 0; dx = -dx; dz = -dz; } // half a turn round is the same line
            double o = -t.X0 * dz + t.Z0 * dx, s0 = t.X0 * dx + t.Z0 * dz, s1 = t.X1 * dx + t.Z1 * dz;
            _run[m++] = new Run { KA = ka, KO = (long)Math.Round(o / Off), Ux = dx, Uz = dz, O = o, S0 = Math.Min(s0, s1), S1 = Math.Max(s0, s1) };
        }
        _run.AsSpan(0, m).Sort(new RunOrder()); var n = 0;
        for (var i = 0; i < m; i++)
        {
            ref var r = ref _run[i];
            if (n > 0 && _run[n - 1].KA == r.KA && _run[n - 1].KO == r.KO && r.S0 <= _run[n - 1].S1 + 0.01) { _run[n - 1].S1 = Math.Max(_run[n - 1].S1, r.S1); continue; }
            _run[n++] = r;
        }
        return n;
    }

    /// <summary>One plank wall each wide, standing on the floor at the trench's middle line point mx, mz and leaning against the wall on its right (outwards), if the wall there is
    /// still whole (the lip lies where it should along the plank) and deep enough.</summary>
    private void Plank(List<Matrix4x4>[] walls, double mx, double mz, Vector2 right, float each, ulong pick)
    {
        var walk = new Vector2(-right.Y, right.X); double lx = mx + right.X * Earth.TopHalf, lz = mz + right.Y * Earth.TopHalf; var whole = true;
        for (var e = -1; e <= 1 && whole; e++) { earth.Look(lx + walk.X * e * each * 0.45, lz + walk.Y * e * each * 0.45, out _, out var q); whole = MathF.Abs(q - Earth.TopHalf) < 0.07f; }
        if (!whole) return;
        earth.Look(lx, lz, out var rise, out _); var floor = earth.TrenchBase(mx, mz) - earth.TrenchDepth; var high = earth.Base(lx, lz) + rise - floor; if (high < 0.9f) return;
        // Module: x along the wall, y up from the floor (the model's 1.7 = lip), z from the earth into the trench. v0.1.4 (note 8): squeezed to the trench's own depth, and
        // leaning as its wall does (TopHalf - FloorHalf out over the depth), so the boards stand on the floor and meet the lip at any depth.
        var scale = Math.Min(high, earth.TrenchDepth + 0.25f) / ModuleLip; var foot = new Vector3((float)(mx - _ox) + right.X * Earth.FloorHalf - walk.X * each / 2, floor, (float)(mz - _oz) + right.Y * Earth.FloorHalf - walk.Y * each / 2); var lean = (Earth.TopHalf - Earth.FloorHalf) / earth.TrenchDepth * scale;
        walls[(int)(pick >> 20 & 0xFFFF) % walls.Length].Add(new Matrix4x4(walk.X * each, 0, walk.Y * each, 0, right.X * lean, scale, right.Y * lean, 0, -right.X, 0, -right.Y, 0, foot.X - right.X * 0.006f, foot.Y, foot.Z - right.Y * 0.006f, 1));
    }

    /// <summary>Planks to cover a half circle at an end of the hole (six: flat boards against a round wall, so each is narrow enough to sit close to it).</summary>
    private const int EndPlanks = 6;

    /// <summary>v0.1.8 (item 10): the rounded end of a run at ex, ez (out: the way the run leaves there) lined plank by plank round its half circle, unless the trench goes on there.</summary>
    private void End(List<Matrix4x4>[] walls, double ex, double ez, Vector2 out1, ulong pick)
    {
        var past = Earth.TopHalf + 0.3f; earth.Look(ex + out1.X * past, ez + out1.Y * past, out _, out var beyond); if (beyond < Earth.TopHalf - 0.07f) return; // dug on past the end
        var step = MathF.PI / EndPlanks; var each = (Earth.FloorHalf + Earth.TopHalf) * MathF.Tan(step / 2); // a side of the many-sided ring halfway up the wall: neighbours meet there, overlap a little below and part a little above
        var side = new Vector2(out1.Y, -out1.X);
        for (var p = 0; p < EndPlanks; p++)
        {
            if ((pick >> (p * 4 + 24) & 15) == 0) continue; // a gap here and there, as along the sides
            var a = -MathF.PI / 2 + (p + 0.5f) * step; Plank(walls, ex, ez, out1 * MathF.Cos(a) + side * MathF.Sin(a), each, pick >> (p * 3));
        }
    }

    public void Dispose() { foreach (var s in _squares.Values) s.Up?.Dispose(); _squares.Clear(); }
}

/// <summary>The still things that belong to the land: trench timber and dead trees, through the ordinary mesh pass.</summary>
public sealed class GroundDressing
{
    private readonly MeshPass _meshes; private readonly GroundPass _ground; private readonly Model[] _walls, _trees; private readonly Model _board; private readonly List<Matrix4x4>[] _wallAt; private readonly List<Matrix4x4> _boardAt = [];
    private long _timber = -1; private (int, int, int) _wood = (int.MinValue, 0, 0);
    /// <summary>v0.3.10 (v0310-bugs-seen): how many of the models stand in a living wood; those after them are the dead trunks of a burnt one (none where the living wood is dead trees already).</summary>
    private readonly int _live; private readonly BurntWood[] _burntNow = new BurntWood[1024]; private HashSet<(int, int)> _burnt = []; private ulong _burntMark; private int _burntWait;
    /// <summary>The wood last planted, by the origin it was planted at; and the ground's height version it stands on.</summary>
    private (List<Matrix4x4>[] At, double X, double Z)? _planted; private long _stoodOn = -1; private int _sinceGround;

    public GroundDressing(MeshPass meshes, GroundPass ground)
    {
        _meshes = meshes; _ground = ground; var folder = Path.Combine(AssetFolder.Find(), "models"); Model Load(string n) => GlbLoader.Load(Path.Combine(folder, n + ".glb"));
        _walls = [Load("revet_a"), Load("revet_b"), Load("revet_c")]; _board = Load("duckboard"); var standing = TreeNames(folder); _live = standing.Length; var dead = standing == Spires ? DeadTrees.Where(n => File.Exists(Path.Combine(folder, n + ".glb"))).ToArray() : []; _trees = standing.Concat(dead).Select(Load).ToArray();
        _wallAt = _walls.Select(_ => new List<Matrix4x4>()).ToArray();
    }

    /// <summary>Build 5 (item 32): what stands in the land's woods. The bugs' tall organic spires and broken spire stumps (tools/blender/build_spires.py) where all of
    /// them are there (approved and in, 6 Dec 2026); else the old dead trees. Only files that exist.</summary>
    public static readonly string[] Spires = ["spire_a", "spire_b", "spire_c", "spire_stump"], DeadTrees = ["dead_tree_a", "dead_tree_b", "dead_tree_c", "dead_tree_d"];
    public static string[] TreeNames(string folder)
    {
        bool There(string n) => File.Exists(Path.Combine(folder, n + ".glb"));
        return Spires.All(There) ? Spires : DeadTrees.Where(There).ToArray();
    }

    /// <summary>Longest time a frame spent laying timber and trees since the count was reset.</summary>
    public double WorstMs { get; set; }
    private int _since;
    public int Trees { get; private set; }

    /// <summary>v0.3.10 (v0310-bugs-seen): dead trunks stand in the squares of wood that burned down (IWar.CopyBurntWoods, v0310-bugs). Looked at twice a second; when one is new the wood round the camera is planted
    /// again. The set is never changed, only replaced: the planting reads it on another thread.</summary>
    public void Burnt(IWar? war)
    {
        if (war is null || _live == _trees.Length || _burntWait-- > 0) return; _burntWait = 30; var n = war.CopyBurntWoods(_burntNow); var mark = (ulong)n; for (var i = 0; i < n; i++) mark = Dice.Mix(mark ^ (uint)_burntNow[i].CellX ^ (ulong)(uint)_burntNow[i].CellZ << 32);
        if (mark == _burntMark) return; _burntMark = mark; var set = new HashSet<(int, int)>(n); for (var i = 0; i < n; i++) set.Add((_burntNow[i].CellX, _burntNow[i].CellZ)); _burnt = set; _wood = (int.MinValue, 0, 0);
    }

    private StripGround? _bare;
    /// <summary>v0.3.10 (v0310-picture): no tree stands on an airstrip's ground, beside it or on a hangar's (StripGround, made by Places/StripDraw.cs; never changed, so the planting may read it on its own thread).
    /// When there is more or less of it the wood is planted again.</summary>
    public void Cleared(StripGround? now) { if ((now?.Trees ?? 0) == (_bare?.Trees ?? 0)) return; _bare = now; _wood = (int.MinValue, 0, 0); }

    /// <summary>Before each frame: lays timber again if a trench changed, and moves the wood along with the camera.</summary>
    /// <param name="reach">How far round the focus trees are wanted, in metres.</param>
    /// <param name="keep">0..1: how many of them. From far up trees are dots: they go one by one, not all at once.</param>
    /// <param name="aside">The wood is looked up on another thread and planted a few frames later. False: now (captures).</param>
    public void Frame(Vector3 focus, float reach, float keep = 1, bool aside = false)
    {
        var earth = _ground.Earth; var tiles = _ground.Tiles; var start = System.Diagnostics.Stopwatch.GetTimestamp(); _since++;
        // Broken timber disappears within half a second, not shell by shell: laying it all again costs more than a frame should.
        if (_timber != _ground.Trenches.TimberVersion && (_timber < 0 || _since > 24))
        {
            _since = 0; _timber = _ground.Trenches.TimberVersion; _ground.Trenches.Timber(_wallAt, _boardAt); for (var i = 0; i < _walls.Length; i++) _meshes.Draw(_walls[i], CollectionsMarshal.AsSpan(_wallAt[i]));
            _meshes.Draw(_board, CollectionsMarshal.AsSpan(_boardAt)); WorstMs = Math.Max(WorstMs, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        if (_trees.Length == 0) return;
        // Wood looked up aside stands on the untouched land (the Earth can't be read there): here it is put on the ground as it is now.
        if (_planting is { IsCompleted: true } done) { _planting = null; Plant(Stand(done.GetAwaiter().GetResult())); } if (_planting is not null) return;
        // Shelling lowered or heaped the ground: what stands is put on it again, at most every two seconds.
        _sinceGround++; if (_planted is { } was && tiles.HeightVersion != _stoodOn && _sinceGround > 120) { _sinceGround = 0; _stoodOn = tiles.HeightVersion; Plant(Stand(was)); }
        var eighths = (int)MathF.Ceiling(Math.Clamp(keep, 0, 1) * 8); var ring = eighths == 0 ? 0 : (int)MathF.Ceiling(Math.Clamp(reach, 200, 2600) / (float)ILand.TreeCell / 4) * 4; var at = ((int)Math.Floor((focus.X + tiles.OriginX) / ILand.TreeCell / 4) * 4, (int)Math.Floor((focus.Z + tiles.OriginZ) / ILand.TreeCell / 4) * 4, ring * 16 + eighths); if (ring == 0) at = (0, 0, 0); if (at == _wood) return;
        _wood = at; double ox = tiles.OriginX, oz = tiles.OriginZ; if (aside) _planting = Task.Run(() => Wood(at.Item1, at.Item2, ring, eighths, ox, oz, false)); else Plant(Wood(at.Item1, at.Item2, ring, eighths, ox, oz, true));
    }
    private Task<(List<Matrix4x4>[] At, double X, double Z)>? _planting;

    private void Plant((List<Matrix4x4>[] At, double X, double Z) wood)
    {
        // The origin may have moved on while they were looked up.
        var by = new Vector3((float)(wood.X - _ground.Tiles.OriginX), 0, (float)(wood.Z - _ground.Tiles.OriginZ)); for (var i = 0; i < _trees.Length; i++) { var l = CollectionsMarshal.AsSpan(wood.At[i]); if (by != default) foreach (ref var m in l) m.Translation += by; _meshes.Draw(_trees[i], l, fadeNearCamera: true); } Trees = wood.At.Sum(t => t.Count);
        _planted = (wood.At, _ground.Tiles.OriginX, _ground.Tiles.OriginZ);
    }

    /// <summary>Each tree's foot on the ground as it is now, where anything was done to the ground there. The main thread.</summary>
    private (List<Matrix4x4>[] At, double X, double Z) Stand((List<Matrix4x4>[] At, double X, double Z) wood)
    {
        var earth = _ground.Earth; if (earth.PageCount == 0) return wood;
        foreach (var list in wood.At) foreach (ref var m in CollectionsMarshal.AsSpan(list)) { double x = m.M41 + wood.X, z = m.M43 + wood.Z; if (earth.Look(x, z, out _, out _)) m.M42 = earth.Roofed(x, z) - 0.1f; }
        return wood;
    }

    /// <param name="now">The ground may be asked as it is now; otherwise, beside the rules, only the untouched land.</param>
    private (List<Matrix4x4>[] At, double X, double Z) Wood(int cellX, int cellZ, int ring, int eighths, double ox, double oz, bool now)
    {
        var burnt = _burnt; var bare = _bare; var earth = _ground.Earth; var all = _trees.Select(_ => new List<Matrix4x4>()).ToArray(); var found = new List<LandTree>(); if (ring > 0) for (var z = -ring; z < ring + 4; z++) for (var x = -ring; x < ring + 4; x++) earth.Land.Trees(cellX + x, cellZ + z, found);
        foreach (var t in found) if ((eighths == 8 || ((int)(t.X * 7.3 + t.Z * 13.7) & 7) < eighths) && bare?.Bare(t.X, t.Z) != true) all[burnt.Count > 0 && burnt.Contains(((int)Math.Floor(t.X / ILand.TreeCell), (int)Math.Floor(t.Z / ILand.TreeCell))) ? _live + t.Kind % (all.Length - _live) : t.Kind % _live].Add(Matrix4x4.CreateScale(t.Scale) * Matrix4x4.CreateRotationY(t.Yaw) * Matrix4x4.CreateTranslation((float)(t.X - ox), (now ? earth.Roofed(t.X, t.Z) : earth.Land.Height(t.X, t.Z)) - 0.1f, (float)(t.Z - oz)));
        return (all, ox, oz);
    }
}
