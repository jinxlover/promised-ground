using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Dirtside.Crowd;
using Dirtside.Gfx;

namespace Dirtside.Render.Rt;

/// <summary>RT: which baked frames of a kind are kept as meshes (<see cref="Frames"/>), and which of them stands for each baked frame
/// (<see cref="PoseOf"/>, by frame). <see cref="Every"/>: the step between kept frames inside a clip.</summary>
public sealed record PoseTable(int[] Frames, ushort[] PoseOf, int Every);

/// <summary>
/// RT: the crowd as meshes rays can hit, every frame (docs/rt/PLAN.md T3). Three ways, cheapest first:
/// a rigid kind (one joint: hulls, turrets, wheels, wrecks, goods) is one mesh, placed by its body and its clip's one matrix;
/// a skinned kind (men, bugs) is a cache of meshes posed at load from its baked clips, and each body takes the nearest one;
/// the few bodies nearest the camera ("heroes", for the zooms and the slow motion) are skinned here each frame exactly as crowd.vert draws
/// them, into one mesh that is rebuilt inside the frame.
/// Nothing is allocated per body or per frame: fixed arrays, mapped buffers. The numbers are in <see cref="RayBudget"/>.
/// </summary>
public sealed unsafe class RtCrowd : IDisposable
{
    /// <summary>Most posed meshes kept for one kind.</summary>
    public const int PosesPerKind = 200;
    /// <summary>Room of the heroes' mesh. <see cref="RayBudget.HeroTriangles"/> above this is cut to it.</summary>
    public const int MaxHeroTriangles = 60_000, MaxHeroPoints = 120_000, MaxHeroes = 256;
    /// <summary>Most crowd bodies in the scene (of <see cref="RayScene.Capacity"/>: the land, buildings and gore need the rest).</summary>
    public const int MaxBodies = 24_000;
    /// <summary>Only bodies this near the camera (m) are skinned exactly; a body that is one stays one until it is this much nearer the edge than its rival
    /// (so two bodies at the same distance do not swap every frame).</summary>
    public const float HeroRange = 45f, HeroKeep = 0.8f;
    /// <summary>A rigid thing smaller than this (m, radius) never enters the scene: rank bars, kit, cartridges.</summary>
    public const float SmallestRigid = 0.3f;
    /// <summary>A body dead this long (eighths of a second) lies still in its clip's last frame, which the cache holds exactly: no longer a hero.</summary>
    public const int HeroDeadEighths = 40;
    /// <summary>In the list the crowd hands over: this body is not in the scene.</summary>
    public const ushort None = ushort.MaxValue;
    private const int Lods = Dirtside.Crowd.CrowdPass.MaxLods, Chunk = 256; // v0.3.8 (speed back, P4): the crowd's own count (four with the in-between level)

    // ---- The numbers, without a card (tests/Dirtside.Tests/RtCrowdTests.cs) ------------------------------------------------

    /// <summary>Which baked frames to keep as meshes, <paramref name="most"/> at the most: in every clip its first frame, every n-th after it, and its
    /// last (what the dead lie in, kept exactly). Each baked frame is stood for by the nearest kept frame of its own clip.</summary>
    public static PoseTable PoseFrames(ReadOnlySpan<CrowdKind.Baked> clips, int most)
    {
        int total = 0, longest = 1; foreach (var c in clips) { total = Math.Max(total, c.First + c.Frames); longest = Math.Max(longest, c.Frames); }
        static int Count(ReadOnlySpan<CrowdKind.Baked> clips, int every) { var n = 0; foreach (var c in clips) n += c.Frames <= 1 ? 1 : (c.Frames - 2) / every + 2; return n; }
        var every = 1; while (every < longest && Count(clips, every) > most) every++;
        var ends = Count(clips, every) > most; // even the first and last frame of every clip are too many: the last alone
        var frames = new List<int>(); var poseOf = new ushort[total];
        foreach (var c in clips)
        {
            if (c.Frames <= 0) continue;
            var at = frames.Count;
            if (!ends) for (var f = 0; f < c.Frames - 1; f += every) frames.Add(c.First + f);
            frames.Add(c.First + c.Frames - 1);
            for (var f = 0; f < c.Frames; f++)
            {
                var frame = c.First + f; while (at + 1 < frames.Count && Math.Abs(frames[at + 1] - frame) <= Math.Abs(frames[at] - frame)) at++;
                poseOf[frame] = (ushort)at;
            }
        }
        return new PoseTable([.. frames], poseOf, every);
    }

    /// <summary>The baked frames crowd_common.glsl crowdPose reads for a body's pose (frame, frame of the clip being left, share of that one) and
    /// what each weighs. <paramref name="between"/>: as the two finer levels are drawn (two frames blended, and the old clip); else the nearest frame.
    /// Returns how many (1 to 3).</summary>
    public static int Frames(Vector3 pose, bool between, int lastFrame, Span<int> frame, Span<float> weight)
    {
        if (!between) { frame[0] = Math.Clamp((int)((pose.Z > 0.5f ? pose.Y : pose.X) + 0.5f), 0, lastFrame); weight[0] = 1; return 1; }
        var f = (int)pose.X; float t = pose.X - f, now = 1 - pose.Z; var n = 0;
        frame[n] = Math.Clamp(f, 0, lastFrame); weight[n++] = (1 - t) * now;
        if (t > 0) { frame[n] = Math.Clamp(f + 1, 0, lastFrame); weight[n++] = t * now; }
        if (pose.Z > 0) { frame[n] = Math.Clamp((int)(pose.Y + 0.5f), 0, lastFrame); weight[n++] = pose.Z; }
        return n;
    }

    /// <summary>Where crowd.vert puts a vertex in its body's own frame (before size, turn and place): crowdPose times the point.
    /// <paramref name="rows"/>: the kind's own baked rows (three a joint a frame). Joints and weights as <see cref="CrowdPoint"/> packs them.</summary>
    public static Vector3 SkinPoint(ReadOnlySpan<Vector4> rows, int joints, Vector3 pose, bool between, Vector3 position, uint jointBytes, uint weightBytes)
    {
        Span<int> frame = stackalloc int[3]; Span<float> weight = stackalloc float[3]; var n = Frames(pose, between, rows.Length / (joints * 3) - 1, frame, weight);
        Vector4 a = default, b = default, c = default;
        for (var k = 0; k < n; k++)
            for (var i = 0; i < 4; i++)
            {
                var w = (weightBytes >> i * 8 & 255) / 255f * weight[k]; if (w <= 0) break; // weights are sorted, largest first
                var o = (frame[k] * joints + (int)(jointBytes >> i * 8 & 255)) * 3; a += rows[o] * w; b += rows[o + 1] * w; c += rows[o + 2] * w;
            }
        var p = new Vector4(position, 1); return new Vector3(Vector4.Dot(p, a), Vector4.Dot(p, b), Vector4.Dot(p, c));
    }

    /// <summary>The same sum in two steps, for a whole body: every joint's rows for this pose once (<paramref name="palette"/>, three a joint)...</summary>
    public static void Palette(ReadOnlySpan<Vector4> rows, int joints, Vector3 pose, bool between, Span<Vector4> palette)
    {
        Span<int> frame = stackalloc int[3]; Span<float> weight = stackalloc float[3]; var n = Frames(pose, between, rows.Length / (joints * 3) - 1, frame, weight);
        var many = joints * 3; palette = palette[..many]; palette.Clear();
        for (var k = 0; k < n; k++)
        {
            var w = weight[k]; if (w <= 0) continue;
            var from = rows.Slice(frame[k] * many, many); for (var o = 0; o < many; o++) palette[o] += from[o] * w;
        }
    }

    /// <summary>... then each vertex from them. Equal to <see cref="SkinPoint"/> (to rounding).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 SkinWith(ReadOnlySpan<Vector4> palette, Vector3 position, uint jointBytes, uint weightBytes)
    {
        Vector4 a = default, b = default, c = default;
        for (var i = 0; i < 4; i++)
        {
            var w = (weightBytes >> i * 8 & 255) * (1f / 255f); if (w <= 0) break;
            var o = (int)(jointBytes >> i * 8 & 255) * 3; a += palette[o] * w; b += palette[o + 1] * w; c += palette[o + 2] * w;
        }
        var p = new Vector4(position, 1); return new Vector3(Vector4.Dot(p, a), Vector4.Dot(p, b), Vector4.Dot(p, c));
    }

    /// <summary>How far a dead body has sunk together (0..1) and where the ground is above its place (m): crowd_common.glsl crowdSunk's two numbers.</summary>
    public static void Sink(uint glowBits, out float sunk, out float low) { sunk = (glowBits >> 8 & 255) / 255f; low = (glowBits >> 16) * 0.001f - 1f; }

    /// <summary>crowd_common.glsl crowdWorld: where a posed point of a body is in the picture.</summary>
    public static Vector3 World(in CrowdPass.Body body, Vector3 posed)
    {
        var q = Vector3.Transform(posed * body.Place.W, body.Turn); Sink(body.Glow, out var sunk, out var low);
        if (sunk > 0 && q.Y > low) q.Y = low + (q.Y - low) * (1 - sunk);
        return q + new Vector3(body.Place.X, body.Place.Y, body.Place.Z);
    }

    /// <summary>The same as one matrix, for a mesh that is placed whole: size, turn, place, and a dead body's sinking as a squash of its height towards
    /// the ground (the drawn body squashes only what stands above the ground; a mesh can only be squashed whole).</summary>
    public static Matrix4x4 BodyMatrix(in CrowdPass.Body body)
    {
        var m = Matrix4x4.CreateScale(body.Place.W) * Matrix4x4.CreateFromQuaternion(body.Turn); Sink(body.Glow, out var sunk, out var low); var lift = 0f;
        if (sunk > 0) { var keep = 1 - sunk; m.M12 *= keep; m.M22 *= keep; m.M32 *= keep; lift = low * sunk; }
        m.M41 = body.Place.X; m.M42 = body.Place.Y + lift; m.M43 = body.Place.Z; return m;
    }

    /// <summary>A rigid kind's one joint at this pose, as a matrix that goes before <see cref="BodyMatrix"/>.</summary>
    public static Matrix4x4 RigidPose(ReadOnlySpan<Vector4> rows, Vector3 pose, bool between)
    {
        Span<Vector4> p = stackalloc Vector4[3]; Palette(rows, 1, pose, between, p);
        return new Matrix4x4(p[0].X, p[1].X, p[2].X, 0, p[0].Y, p[1].Y, p[2].Y, 0, p[0].Z, p[1].Z, p[2].Z, 0, p[0].W, p[1].W, p[2].W, 1);
    }

    /// <summary>Whether a body is in the scene: within <paramref name="near"/> metres of the camera whichever way it looks (what stands behind it
    /// still shades what it sees), or seen by it and within <paramref name="seenFar"/> (past that the sun's rays ask only still things).</summary>
    public static bool InReach(Vector3 centre, float radius, Vector3 eye, bool seen, float near, float seenFar)
    {
        var reach = (seen ? MathF.Max(near, seenFar) : near) + radius; return Vector3.DistanceSquared(centre, eye) < reach * reach;
    }

    /// <summary>Whether a skinned body may be skinned exactly at all: alive or dead under <see cref="HeroDeadEighths"/>, and within <see cref="HeroRange"/>
    /// (a body that was one last frame counts as nearer by <see cref="HeroKeep"/>). <paramref name="age"/> is the body's whole Age word: only its low
    /// eight bits are the eighths it has been dead; above them are its burns and its tracks' run (CrowdPart.Fill), which say nothing here.</summary>
    public static bool MayBeHero(uint age, float distance, bool was) => (age & 255) < HeroDeadEighths && (was ? distance * HeroKeep : distance) < HeroRange;

    /// <summary>What tells two skinned kinds' clips apart: where each starts and how long it is. Kinds share posed meshes only when this is the same too.</summary>
    public static string ClipsKey(ReadOnlySpan<CrowdKind.Baked> clips)
    {
        var s = new System.Text.StringBuilder(clips.Length * 8); foreach (var c in clips) s.Append(c.First).Append(':').Append(c.Frames).Append(',');
        return s.ToString();
    }

    /// <summary>The one flat colour of the heroes' shared mesh: their kinds' colours, each by its triangles.</summary>
    public static Vector4 MixTone(Vector4 sum, int triangles, Vector4 fallback) => triangles > 0 ? sum / triangles : fallback;

    /// <summary>Which bodies are skinned exactly this frame: the nearest first, until the next would go over the triangle budget (or the room for
    /// points). A body that was one last frame counts as nearer by <see cref="HeroKeep"/>, so the choice holds still at the edge.
    /// <paramref name="keys"/> and <paramref name="order"/> are working room as long as the candidates. Returns how many; <paramref name="picked"/>
    /// holds their places in the candidates' list.</summary>
    public static int PickHeroes(ReadOnlySpan<float> distance, ReadOnlySpan<int> triangles, ReadOnlySpan<int> points, ReadOnlySpan<bool> was, int budget, int pointRoom, float range,
        Span<float> keys, Span<int> order, Span<int> picked)
    {
        var n = 0;
        for (var i = 0; i < distance.Length; i++) { var key = was[i] ? distance[i] * HeroKeep : distance[i]; if (key < range) { keys[n] = key; order[n++] = i; } }
        keys[..n].Sort(order[..n]);
        int count = 0, sum = 0, room = 0;
        for (var j = 0; j < n && count < picked.Length; j++)
        {
            var i = order[j]; if (sum + triangles[i] > budget || room + points[i] > pointRoom) break;
            sum += triangles[i]; room += points[i]; picked[count++] = i;
        }
        return count;
    }

    /// <summary>When more bodies want in than there is <paramref name="room"/> for: keeps the nearest, in their order, and returns how many
    /// (<paramref name="list"/> and <paramref name="distance2"/> are closed up; <paramref name="scratch"/> is working room as long).</summary>
    public static int DropFarthest(Span<int> list, Span<float> distance2, Span<float> scratch, int room)
    {
        var n = list.Length; if (n <= room) return n; if (room <= 0) return 0;
        distance2[..n].CopyTo(scratch); scratch = scratch[..n]; scratch.Sort(); var cut = scratch[room - 1];
        var ties = room; for (var j = 0; j < room && scratch[j] < cut; j++) ties--; // as many at exactly the cut as still fit
        var kept = 0;
        for (var j = 0; j < n; j++)
        {
            var d = distance2[j]; if (d > cut || d == cut && ties-- <= 0) continue;
            list[kept] = list[j]; distance2[kept++] = d;
        }
        return kept;
    }

    /// <summary>How many crowd bodies may still enter a scene that holds <paramref name="inScene"/> instances already: never more than
    /// <see cref="MaxBodies"/>, never past <see cref="RayScene.Capacity"/>, and one place is kept for the heroes' mesh when there are heroes.</summary>
    public static int RoomFor(int inScene, bool heroes) => Math.Max(0, Math.Min(MaxBodies, RayScene.Capacity - inScene - (heroes ? 1 : 0)));

    /// <summary>The triangles of a level that are always there: a stump cap (part 16 and up) shows only on a body that lost that limb, so it is left out.</summary>
    public static uint[] SolidIndices(CrowdLod lod)
    {
        var kept = new List<uint>(lod.Indices.Length);
        for (var t = 0; t + 2 < lod.Indices.Length; t += 3) { if (lod.Points[lod.Indices[t]].Part is >= 16 and < 48) continue; /* v031-ragdoll: and the turned caps (torn pieces only) */ kept.Add(lod.Indices[t]); kept.Add(lod.Indices[t + 1]); kept.Add(lod.Indices[t + 2]); }
        return [.. kept];
    }

    /// <summary>What rays hit of a rigid kind: its second level (or its only one) as it rests. Null: nothing solid. (v0.3.8, speed back P4: the in-between level comes after
    /// the second, so this is the same mesh as before.)</summary>
    public static (float[] Positions, uint[] Indices)? RigidMesh(CrowdKind kind)
    {
        var lod = kind.Lods[Math.Min(1, kind.Lods.Length - 1)]; var indices = SolidIndices(lod); if (indices.Length < 3 || lod.Points.Length < 3) return null;
        var positions = new float[lod.Points.Length * 3]; for (var v = 0; v < lod.Points.Length; v++) { var p = lod.Points[v].Position; positions[v * 3] = p.X; positions[v * 3 + 1] = p.Y; positions[v * 3 + 2] = p.Z; }
        return (positions, indices);
    }

    /// <summary>A skinned kind's coarsest level posed at one baked frame, in the body's own frame.</summary>
    public static float[] PoseMesh(CrowdKind kind, int frame)
    {
        var lod = kind.Lods[^1]; var positions = new float[lod.Points.Length * 3]; var pose = new Vector3(frame, 0, 0);
        for (var v = 0; v < lod.Points.Length; v++) { ref readonly var p = ref lod.Points[v]; var q = SkinPoint(kind.Rows, kind.Joints, pose, false, p.Position, p.Joints, p.Weights); positions[v * 3] = q.X; positions[v * 3 + 1] = q.Y; positions[v * 3 + 2] = q.Z; }
        return positions;
    }

    // ---- On the card ------------------------------------------------------------------------------------------------------

    private readonly GpuContext _gpu; private readonly CrowdKind[] _kinds; private readonly Action<string> _say; private readonly List<Blas> _all = [];
    // By kind: its one mesh when rigid (0: none); its posed meshes and which stands for each baked frame when skinned (null: not made yet); its flat colour.
    private readonly ulong[] _rigid; private readonly ulong[]?[] _poses; private readonly ushort[]?[] _poseOf; private readonly Vector4[] _tone; private readonly bool[] _never, _queued;
    private readonly Dictionary<string, int> _sameBody = []; private readonly List<int> _due = new(64);
    private readonly Blas _hero; private readonly float* _heroPoints; private readonly uint* _heroIndices;
    // This frame.
    private int[] _list = [], _stamp = []; private float[] _d2 = [], _scratch = [];
    // Bodies that may be heroes: room for every body (made in Room), so the nearest are never missed however many stand close.
    private int[] _candidate = [], _candidateTriangles = [], _candidatePoints = [], _order = []; private readonly int[] _picked = new int[MaxHeroes];
    private float[] _candidateDistance = [], _keys = []; private bool[] _candidateWas = [];
    private readonly int[] _heroBody = new int[MaxHeroes], _heroPoint = new int[MaxHeroes], _heroIndex = new int[MaxHeroes];
    private CrowdPass.Body[]? _bodies; private ushort[]? _bodyKeys; private RtInstance* _slots; private Vector4* _colours; private int _first, _many, _frame = 1; private Vector3 _origin;
    private readonly Action<int> _fill, _skin;

    /// <summary>Last frame: bodies placed as a posed mesh, as a rigid mesh, skinned exactly (and their triangles), and left out because the scene was full.</summary>
    public int LastProxies { get; private set; }
    public int LastRigid { get; private set; }
    public int LastHeroes { get; private set; }
    public int LastHeroTriangles { get; private set; }
    public int LastDropped { get; private set; }
    /// <summary>Last frame: processor time of <see cref="Emit"/> (ms), the waits for new posed meshes included.</summary>
    public double LastMs { get; private set; }
    /// <summary>Posed meshes made so far, and their triangles (card memory is roughly 60 bytes a triangle).</summary>
    public int PoseMeshes { get; private set; }
    public long PoseTriangles { get; private set; }

    public RtCrowd(GpuContext gpu, CrowdKind[] kinds, Action<string> say)
    {
        _gpu = gpu; _kinds = kinds; _say = say; var n = kinds.Length; _rigid = new ulong[n]; _poses = new ulong[]?[n]; _poseOf = new ushort[]?[n]; _tone = new Vector4[n]; _never = new bool[n]; _queued = new bool[n]; _fill = Fill; _skin = Skin;
        var sources = new List<BlasSource>(); var of = new List<int>();
        for (var k = 0; k < n; k++)
        {
            var kind = kinds[k]; _tone[k] = new Vector4(Vector3.Clamp(kind.Looks.Length > 0 ? kind.Looks[0].Shell : new Vector3(0.2f), Vector3.Zero, Vector3.One), 0);
            if (kind.Joints != 1) continue;
            if (RigidMesh(kind) is { } mesh) { sources.Add(new BlasSource(mesh.Positions, mesh.Indices)); of.Add(k); } else _never[k] = true;
        }
        try
        {
            var made = Blas.BuildMany(gpu, sources); _all.AddRange(made); for (var i = 0; i < made.Length; i++) _rigid[of[i]] = made[i].Address.Value;
            _hero = Blas.CreateDynamic(gpu, MaxHeroPoints, MaxHeroTriangles); _all.Add(_hero);
            _heroPoints = (float*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(_hero.Positions)); _heroIndices = (uint*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(_hero.Indices));
        }
        catch { Dispose(); throw; }
        say($"rays: {of.Count} rigid kinds as one mesh each; {kinds.Count(k => k.Joints != 1)} skinned kinds get their posed meshes when first seen");
    }

    /// <summary>Makes the posed meshes of every skinned kind now (one wait), instead of when a body of it first comes near: for a run that must not stall later.</summary>
    public void BuildAll()
    {
        for (var k = 0; k < _kinds.Length; k++) if (_kinds[k].Joints != 1 && _poses[k] is null && !_never[k] && !_queued[k]) { _queued[k] = true; _due.Add(k); }
        BuildDue();
    }

    /// <summary>v0.3.3 (v033-perf 4c): makes the posed meshes of these kinds now, while the battle loads, so the first body of a kind seen mid-battle
    /// does not stall a frame (5-12 ms each) and make lists then. Kinds out of range, rigid or already made are passed over.</summary>
    public void BuildAll(ReadOnlySpan<int> kinds)
    {
        foreach (var k in kinds) if ((uint)k < (uint)_kinds.Length && _kinds[k].Joints != 1 && _poses[k] is null && !_never[k] && !_queued[k]) { _queued[k] = true; _due.Add(k); }
        BuildDue();
    }

    private void BuildDue()
    {
        if (_due.Count == 0) return;
        var sources = new List<BlasSource>(); var first = new List<(int Kind, int First, int Count)>(); var meshes = 0; var triangles = 0L;
        foreach (var k in _due)
        {
            _queued[k] = false; var kind = _kinds[k]; var lod = kind.Lods[^1];
            // Kinds that are one body under several names (a marksman is a rifleman) share their meshes.
            var same = Same(kind);
            if (_sameBody.TryGetValue(same, out var other)) { _poses[k] = _poses[other]; _poseOf[k] = _poseOf[other]; continue; } // made already, or a little further down
            var indices = SolidIndices(lod); if (indices.Length < 3 || lod.Points.Length < 3 || kind.Rows.Length < kind.Joints * 3) { _never[k] = true; continue; }
            var table = PoseFrames(kind.Clips, PosesPerKind); _poseOf[k] = table.PoseOf; _sameBody[same] = k; first.Add((k, sources.Count, table.Frames.Length));
            foreach (var frame in table.Frames) sources.Add(new BlasSource(PoseMesh(kind, frame), indices));
            meshes += table.Frames.Length; triangles += (long)table.Frames.Length * (indices.Length / 3);
            _say($"rays: {kind.Name}: {table.Frames.Length} posed meshes of {indices.Length / 3} triangles, every {table.Every} of {table.PoseOf.Length} frames");
        }
        Blas[] made;
        try { made = Blas.BuildMany(_gpu, sources); }
        catch
        {
            // Nothing was made: forget this round, so no kind is left pointing at meshes that are not there and the next frame asks again.
            foreach (var (k, _, _) in first) _sameBody.Remove(Same(_kinds[k]));
            foreach (var k in _due) if (_poses[k] is null) _poseOf[k] = null;
            _due.Clear(); throw;
        }
        _all.AddRange(made); PoseMeshes += meshes; PoseTriangles += triangles;
        foreach (var (k, at, count) in first) { var a = new ulong[count]; for (var i = 0; i < count; i++) a[i] = made[at + i].Address.Value; _poses[k] = a; }
        foreach (var k in _due) if (_poses[k] is null && !_never[k] && _sameBody.TryGetValue(Same(_kinds[k]), out var other)) { _poses[k] = _poses[other]; _poseOf[k] = _poseOf[other]; }
        _due.Clear();
        _say($"rays: {PoseMeshes} posed meshes, {PoseTriangles / 1000}k triangles, about {PoseTriangles * 60 / 1048576} MB on the card");
    }

    private static string Same(CrowdKind kind) { var lod = kind.Lods[^1]; return $"{kind.Source.Model.Path}|{kind.Rows.Length}|{kind.Joints}|{lod.Points.Length}|{lod.Indices.Length}|{kind.Radius:R}|{ClipsKey(kind.Clips)}"; }

    /// <summary>Makes room for this many bodies (only between frames, with the crowd's own buffers).</summary>
    public void Room(int bodies)
    {
        if (bodies <= _list.Length) return;
        _list = new int[bodies]; _d2 = new float[bodies]; _scratch = new float[bodies]; Array.Resize(ref _stamp, bodies);
        _candidate = new int[bodies]; _candidateTriangles = new int[bodies]; _candidatePoints = new int[bodies]; _order = new int[bodies]; _candidateDistance = new float[bodies]; _keys = new float[bodies]; _candidateWas = new bool[bodies];
    }

    /// <summary>
    /// Puts this frame's bodies into the scene. <paramref name="keys"/>[i]: body i's kind * CrowdPass.MaxLods + the level the camera drew it at, or <see cref="None"/>
    /// when it is not near enough (CrowdPass.Place decides); <paramref name="bodies"/>[i] is then what was placed.
    /// </summary>
    public void Emit(RayScene scene, CrowdPass.Body[] bodies, ushort[] keys, int count)
    {
        LastProxies = LastRigid = LastHeroes = LastHeroTriangles = LastDropped = 0; LastMs = 0; _frame++;
        count = Math.Min(count, Math.Min(keys.Length, bodies.Length)); if (count <= 0) return; Room(keys.Length); var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var eye = scene.Origin; var budget = Math.Clamp(scene.Budget.HeroTriangles, 0, MaxHeroTriangles); var candidates = 0;
        for (var i = 0; i < count; i++)
        {
            var key = keys[i]; if (key == None) continue; var k = key / Lods; if (_kinds[k].Joints == 1) continue;
            if (_poses[k] is null && !_never[k] && !_queued[k]) { _queued[k] = true; _due.Add(k); }
            ref readonly var b = ref bodies[i]; if (budget == 0) continue;
            var d = Vector3.Distance(new Vector3(b.Place.X, b.Place.Y, b.Place.Z), eye); var was = _stamp[i] == _frame - 1;
            if (!MayBeHero(b.Age, d, was)) continue;
            var lod = _kinds[k].Lods[Math.Min(key % Lods, _kinds[k].Lods.Length - 1)];
            _candidate[candidates] = i; _candidateDistance[candidates] = d; _candidateWas[candidates] = was; _candidateTriangles[candidates] = lod.Triangles; _candidatePoints[candidates++] = lod.Points.Length;
        }
        BuildDue();

        var heroes = candidates == 0 ? 0 : PickHeroes(_candidateDistance.AsSpan(0, candidates), _candidateTriangles, _candidatePoints, _candidateWas, budget, MaxHeroPoints, HeroRange, _keys, _order, _picked);
        int points = 0, triangles = 0; var tone = Vector4.Zero;
        for (var h = 0; h < heroes; h++)
        {
            var c = _picked[h]; var i = _candidate[c]; _stamp[i] = _frame; _heroBody[h] = i; _heroPoint[h] = points; _heroIndex[h] = triangles * 3;
            points += _candidatePoints[c]; triangles += _candidateTriangles[c]; tone += _tone[keys[i] / Lods] * _candidateTriangles[c];
        }

        var n = 0;
        for (var i = 0; i < count; i++)
        {
            var key = keys[i]; if (key == None || _stamp[i] == _frame) continue; var k = key / Lods;
            if ((bodies[i].Lost & Dirtside.Crowd.CrowdPass.PieceBit) != 0) continue; // v0.3.1 (v031-ragdoll): a torn piece has no posed mesh of its own (only a hero is skinned exactly, crowdLost and all)
            if (_kinds[k].Joints == 1) { if (_rigid[k] == 0 || _kinds[k].Radius * bodies[i].Place.W < SmallestRigid) continue; }
            else if (_poses[k] is null) continue;
            _list[n++] = i;
        }
        var room = RoomFor(scene.Count, heroes > 0);
        if (n > room)
        {
            for (var j = 0; j < n; j++) { ref readonly var b = ref bodies[_list[j]]; _d2[j] = Vector3.DistanceSquared(new Vector3(b.Place.X, b.Place.Y, b.Place.Z), eye); }
            var kept = DropFarthest(_list.AsSpan(0, n), _d2.AsSpan(0, n), _scratch, room); LastDropped = n - kept; n = kept;
        }
        _bodies = bodies; _bodyKeys = keys; _origin = eye;
        if (n > 0)
        {
            var slots = scene.Reserve(n, out var first);
            if (slots.IsEmpty) LastDropped += n;
            else
            {
                _slots = (RtInstance*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(slots)); _colours = (Vector4*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(scene.Colours(first, n))); _first = first; _many = n;
                Parallel.For(0, (n + Chunk - 1) / Chunk, _fill);
                for (var j = 0; j < n; j++) if (_kinds[keys[_list[j]] / Lods].Joints == 1) LastRigid++;
                LastProxies = n - LastRigid;
            }
        }
        if (heroes > 0)
        {
            var slot = scene.Reserve(1, out var at);
            if (!slot.IsEmpty)
            {
                Parallel.For(0, heroes, _skin); scene.QueueBuild(_hero, points, triangles);
                // The mesh is built this frame before the scene's tree, so it may be placed although it holds nothing yet (RayScene.Add would refuse it).
                slot[0] = RtInstance.Make(_hero.Address.Value, Matrix4x4.CreateTranslation(eye), RayScene.Hero, at); scene.Colours(at, 1)[0] = MixTone(tone, triangles, _tone[keys[_heroBody[0]] / Lods]); // one mesh, one colour: all its bodies' kinds mixed
                LastHeroes = heroes; LastHeroTriangles = triangles;
            }
        }
        _bodies = null; _bodyKeys = null; _slots = null; _colours = null; LastMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }

    private void Fill(int chunk)
    {
        var bodies = _bodies!; var keys = _bodyKeys!; var end = Math.Min(_many, (chunk + 1) * Chunk);
        for (var j = chunk * Chunk; j < end; j++)
        {
            var i = _list[j]; var key = keys[i]; var k = key / Lods; var kind = _kinds[k]; ref readonly var b = ref bodies[i]; var pose = new Vector3(b.Pose.X, b.Pose.Y, b.Pose.Z); var m = BodyMatrix(b);
            if (kind.Joints == 1) _slots[j] = RtInstance.Make(_rigid[k], RigidPose(kind.Rows, pose, key % Lods < kind.BlendBelow) * m, RayScene.Rigid, _first + j);
            else
            {
                // The nearest kept frame of the clip it is in (the one it is leaving while most of that is left, as the far level is drawn).
                var of = _poseOf[k]!; var at = pose.Z > 0.5f ? pose.Y : pose.X; if (at < -0.5f) at = pose.Z > 0.5f ? pose.X : pose.Y; // v0.3.1 (v031-melee): a live or still pose has no mesh: the clip frame it carries (CrowdLive.ClipFrame), or the clip it blends into
                var frame = Math.Clamp((int)(at + 0.5f), 0, of.Length - 1);
                _slots[j] = RtInstance.Make(_poses[k]![of[frame]], m, RayScene.Proxy, _first + j);
            }
            _colours[j] = _tone[k];
        }
    }

    /// <summary>One hero, as crowd.vert draws it at its level (crowdPose, crowdLost, crowdWorld), into the shared mesh. Points are kept from the
    /// camera (the instance puts them back), so they stay fine far from the map's middle.</summary>
    private void Skin(int h)
    {
        var i = _heroBody[h]; ref readonly var body = ref _bodies![i]; var key = _bodyKeys![i]; var kind = _kinds[key / Lods]; var level = Math.Min(key % Lods, kind.Lods.Length - 1); var lod = kind.Lods[level];
        Span<Vector4> palette = stackalloc Vector4[kind.Joints * 3]; LivePalette(kind, new Vector3(body.Pose.X, body.Pose.Y, body.Pose.Z), level < kind.BlendBelow, palette); // v0.3.8 (speed back, P4): blended as crowd.vert draws that level (CrowdPass.PushFor)
        var place = new Vector3(body.Place.X, body.Place.Y, body.Place.Z) - _origin; var size = body.Place.W; var turn = body.Turn; Sink(body.Glow, out var sunk, out var low); var lost = body.Lost;
        var to = _heroPoints + _heroPoint[h] * 3; var from = lod.Points;
        for (var v = 0; v < from.Length; v++, to += 3)
        {
            ref readonly var p = ref from[v]; var w = place; // a lost part's triangles close up into one point: nothing to hit
            if (!CrowdPart.LostPoint(p.Part, lost))
            {
                var q = Vector3.Transform(SkinWith(palette, p.Position, p.Joints, p.Weights) * size, turn);
                if (sunk > 0 && q.Y > low) q.Y = low + (q.Y - low) * (1 - sunk);
                w += q;
            }
            to[0] = w.X; to[1] = w.Y; to[2] = w.Z;
        }
        var index = _heroIndices + _heroIndex[h]; var offset = (uint)_heroPoint[h]; var indices = lod.Indices;
        for (var t = 0; t < indices.Length; t++) index[t] = indices[t] + offset;
    }

    /// <summary>v0.3.1 (v031-melee): a hero's palette as crowd_common.glsl crowdPose reads it, live rows included: a live ragdoll or a still (X below 0: its frame), or the blend out of
    /// one (Y below 0, Z its share: the live pose fading under the clip coming in). Else the clip rows (<see cref="Palette"/>).</summary>
    private static void LivePalette(CrowdKind kind, Vector3 pose, bool between, Span<Vector4> palette)
    {
        if (pose.X < -0.5f) { Dirtside.Anim.LiveRows.Copy(Dirtside.Anim.LiveRows.Decode(pose.X), kind.Joints, palette); return; }
        if (!(pose.Y < -0.5f && pose.Z > 0)) { Palette(kind.Rows, kind.Joints, pose, between, palette); return; }
        var many = kind.Joints * 3; Span<Vector4> live = stackalloc Vector4[many]; Dirtside.Anim.LiveRows.Copy(Dirtside.Anim.LiveRows.Decode(pose.Y), kind.Joints, live);
        Palette(kind.Rows, kind.Joints, new Vector3(pose.X, 0, 0), between, palette); var k = Math.Clamp(pose.Z, 0, 1);
        if (!between) { if (k > 0.5f) live[..many].CopyTo(palette); return; } // the far level draws the nearer of the two, as the shader does
        for (var o = 0; o < many; o++) palette[o] = palette[o] * (1 - k) + live[o] * k;
    }

    public void Dispose() { foreach (var b in _all) b?.Dispose(); _all.Clear(); }
}
