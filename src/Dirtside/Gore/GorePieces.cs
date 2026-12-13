using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;

namespace Dirtside.Gore;

[StructLayout(LayoutKind.Sequential)]
public struct PieceGpu { public Vector3 At; public float Size; public Quaternion Turn; public Vector3 Before; public float Human; public Quaternion TurnBefore; public float Chance; public uint Shell; public float Wet, Birth; }

/// <summary>A piece in flight.</summary>
public struct Flying
{
    public Vector3 At, Speed, Was; public Quaternion Turn, TurnWas; public Vector3 Spin; public float Size, Age, Quiet, Bleed, NextDrip; public int Slot; public short Shape; public byte Human; public short Bounces;
}

/// <summary>
/// Broken-off parts. They fly as rigid bodies that touch the real ground with their outermost points, then lie still: the same record in
/// the same ring, no longer written. Every view (camera, each shadow cascade) picks what it sees by one pass over plain arrays.
/// v0.3.11 (gore): what merely lies there costs nothing: only records that changed since the last frame are sent to the card (<see cref="Send"/>; the gaps between them went too,
/// so the bytes grew with every piece lying), and a blast looks the ring over eight at a time.
/// </summary>
public sealed unsafe class GorePieces : IMovingPass, IOpaquePass, Dirtside.Render.Rt.IRayCaster, IDisposable
{
    public const int Max = 65536, MaxFlying = 4096; private const int MaxIndex = Max * 5; private const float Dt = 1f / 20f; private const int Steps = 3;
    private readonly GoreGpu _g; private readonly GoreHeights _ground; private readonly MeshPass _meshes; public readonly PieceShapes Shapes = new();
    private readonly LiveBuffer<PieceGpu> _gpu; private readonly LiveBuffer<uint> _visible; private GpuBuffer _vertices, _indices; private readonly VkPipeline _colour, _colourOwn, _velocity, _shadow;
    private readonly Flying[] _fly = new Flying[MaxFlying]; private int _flying;
    private readonly float[] _x = new float[Max + 16], _y = new float[Max + 16], _z = new float[Max + 16], _r = new float[Max + 16]; private readonly short[] _shape = new short[Max]; private readonly int[] _flyer = new int[Max]; private int _used, _next;
    // The records changed since they were last sent, a bit each.
    private readonly ulong[] _changed = new ulong[Max / 64];
    private readonly int[] _seen = new int[Max]; private readonly byte[] _level = new byte[Max]; private int[] _counts = []; private int _cursor; private long _version; private bool _moved; private Vector3 _eye;
    private Vector2 _origin; private (int First, int Count)[] _ranges = []; private Roll _roll = new(5);
    /// <summary>Called when a piece drips in flight (place, speed) and when it strikes the ground (place, speed, size, meat, human).</summary>
    public Action<Vector3, Vector3, bool>? Drip; public Action<Vector3, Vector3, float, bool, bool>? Struck;

    // RT: each piece's place, turn, size, birth and chance on this side (what the card holds in _gpu is never read back for rays), this frame's time, and the list for the scene.
    private struct RayPiece { public Vector3 At; public float Size; public Quaternion Turn; public float Birth, Chance; }
    private readonly RayPiece[] _ray = new RayPiece[Max]; private readonly int[] _rayList = new int[Dirtside.Render.Rt.RtGore.Most]; private float _now; private Dirtside.Render.Rt.RtGore? _rays;
    /// <summary>RT: the pieces' ray meshes and last frame's counts.</summary>
    public Dirtside.Render.Rt.RtGore? Rays => _rays;

    /// <summary>RT: the pieces in the air, and the bigger ones lying near the camera, into the scene as they are drawn this frame (gore_piece.vert).</summary>
    public void AddRays(Dirtside.Render.Rt.RayScene scene, in FrameInfo frame)
    {
        if (_rays is not { } rays) return; rays.Last = 0; rays.LastDropped = 0; if (!HasContent) return;
        // rt-prove: measured across the ground from where the camera looks (in map metres, as the pieces are kept), not from the eye, which stands
        // 70-270 m back: from the eye no piece was ever near enough. rt.glsl's rtNearFocus asks moving things from the same point.
        var from = scene.Focus + _origin;
        var lanes = Vector<float>.Count; var ex = new Vector<float>(from.X); var ez = new Vector<float>(from.Y); var far = new Vector<float>(Dirtside.Render.Rt.RtGore.Range * Dirtside.Render.Rt.RtGore.Range); var n = 0;
        for (var i = 0; i < _used; i += lanes)
        {
            var dx = new Vector<float>(_x, i) - ex; var dz = new Vector<float>(_z, i) - ez;
            var ok = Vector.GreaterThan(new Vector<float>(_r, i), Vector<float>.Zero) & Vector.LessThan(dx * dx + dz * dz, far);
            if (Vector.EqualsAll(ok, Vector<int>.Zero)) continue;
            for (var k = 0; k < lanes && i + k < _used; k++)
            {
                if (ok[k] == 0) continue; var s = i + k;
                if (_flyer[s] < 0 && _r[s] < Dirtside.Render.Rt.RtGore.SmallestLying || rays.Of(_shape[s]) == 0) continue;
                if (n == _rayList.Length) { rays.LastDropped++; continue; }
                _rayList[n++] = s;
            }
        }
        if (n == 0) return;
        var slots = scene.Reserve(n, out var first); if (slots.IsEmpty) { rays.LastDropped += n; return; }
        var colours = scene.Colours(first, n); var origin = new Vector3(_origin.X, 0, _origin.Y);
        for (var j = 0; j < n; j++)
        {
            var s = _rayList[j]; ref readonly var p = ref _ray[s]; var sunk = Dirtside.Render.Rt.RtGore.Sunk(_now - p.Birth, p.Chance); var ground = 0f;
            if (sunk > 0) { ground = _ground.At(p.At.X, p.At.Z); if (!(ground > -1e8f && p.At.Y < ground + 2.5f)) sunk = 0; }
            slots[j] = Dirtside.Render.Rt.RtInstance.Make(rays.Of(_shape[s]), Dirtside.Render.Rt.RtGore.PieceMatrix(p.At - origin, p.Turn, p.Size, sunk, ground), Dirtside.Render.Rt.RayScene.Rigid, first + j);
            colours[j] = Dirtside.Render.Rt.RtGore.Tone;
        }
        rays.Last = n;
    }

    public int Lying => _used - _flying; public int Aloft => _flying; public int LastDrawn { get; private set; } public long LastTriangles { get; private set; }

    public GorePieces(GoreGpu g, GoreHeights ground, MeshPass meshes)
    {
        _g = g; _ground = ground; _meshes = meshes; _gpu = new(g.Gpu, Max, mostRanges: MaxFlying + 1024); _visible = new(g.Gpu, MaxIndex); g.Buffer(1, _gpu); g.Buffer(2, _visible); Array.Fill(_flyer, -1); Array.Fill(_r, -1e9f);
        (_vertices, _indices) = Upload();
        var input = new VertexInput(1, 5).AddBinding(0, ByteSize.Of<MeshVertex>(), VkVertexInputRate.Vertex)
            .AddAttribute(0, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Position))).AddAttribute(1, 0, VkFormat.R32G32B32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Normal)))
            .AddAttribute(2, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Tangent))).AddAttribute(3, 0, VkFormat.R32G32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Uv)))
            .AddAttribute(4, 0, VkFormat.R32G32B32A32SFloat, ByteSize.OffsetOf<MeshVertex>(nameof(MeshVertex.Color)));
        _colour = g.Pipeline("gore_piece.vert", "gore_piece.frag", SceneTargets.ColorFormat, SceneTargets.DepthFormat, GraphicsOptions.TestOnly, input);
        _colourOwn = g.Pipeline("gore_piece.vert", "gore_piece_own.frag", SceneTargets.ColorFormat, SceneTargets.DepthFormat, GraphicsOptions.TestOnly, input);
        _velocity = g.Pipeline("gore_piece.vert", "gore_piece_velocity.frag", SceneTargets.VelocityFormat, SceneTargets.DepthFormat, GraphicsOptions.Default, input);
        _shadow = g.Pipeline("gore_piece.vert", "gore_none.frag", VkFormat.Undefined, VkFormat.D32SFloat, ShadowPass.CasterOptions, input);
    }

    private (GpuBuffer, GpuBuffer) Upload()
    {
        _counts = new int[Shapes.All.Count * 3]; _ranges = new (int, int)[_counts.Length];
        if (_g.Gpu.HasRays) (_rays ??= new Dirtside.Render.Rt.RtGore(_g.Gpu)).Build(Shapes); // RT: the new shapes' ray meshes, where their triangles are uploaded (none without rays)
        return (GpuBuffer.CreateStatic<MeshVertex>(_g.Gpu, CollectionsMarshal.AsSpan(Shapes.Vertices), VkBufferUsageFlags.VertexBufferBit), GpuBuffer.CreateStatic<uint>(_g.Gpu, CollectionsMarshal.AsSpan(Shapes.Indices), VkBufferUsageFlags.IndexBufferBit));
    }

    /// <summary>v0.3.11 (gore): the real pieces of every kind that can come apart in this battle, read and sent to the card in one go while the picture is made. A man's were read
    /// at the first limb torn off a man in that body: files, meshes for the rays and a wait for the card in the middle of the fight, 35 to 424 ms each time.</summary>
    public void LoadAll(IReadOnlyList<(string Kind, IReadOnlyList<string> Parts)> kinds)
    {
        Shapes.Read(kinds.Select(k => k.Kind)); var any = false; foreach (var (kind, parts) in kinds) { Shapes.For(kind, parts, _meshes, out var changed); any |= changed; }
        if (any) Again();
    }

    private void Again() { var (v, i) = (_vertices, _indices); (_vertices, _indices) = Upload(); v.Dispose(); i.Dispose(); }

    /// <summary>The real pieces of a kind (<see cref="LoadAll"/> has them; one it was not told of is read now, between frames, and the game stands still for it); null for stand-ins.</summary>
    public (int[] Parts, int[] Chunks)? For(string kind, IReadOnlyList<string> parts)
    {
        var found = Shapes.For(kind, parts, _meshes, out var changed);
        if (changed) { Again(); GameLog.Say(Area.Graphics, $"The pieces of {kind} were read mid-play, at its first wound"); }
        return found;
    }

    // ------------------------------------------------------------------ flying

    /// <summary>Throws a piece. Returns its place in the ring (with <see cref="Serial"/> it can be taken up again later: <see cref="Hide"/>), -1 when the air is full.</summary>
    public int Throw(int shape, Vector3 at, Quaternion turn, Vector3 speed, Vector3 spin, float size, uint shell, float wet, float bleed, bool human, float birth)
    {
        if (_flying == MaxFlying) return -1;
        var slot = _next; _serial[slot] = ++_serials; _next = (_next + 1) % Max; _used = Math.Min(Max, _used + 1);
        if (_flyer[slot] >= 0) Land(_flyer[slot]); // the ring went all the way round: that one stays where it is
        var s = Shapes.All[shape]; at.Y = MathF.Max(at.Y, _ground.At(at.X, at.Z) + 0.05f);
        _fly[_flying] = new Flying { At = at, Was = at, Turn = turn, TurnWas = turn, Speed = speed, Spin = spin, Size = size, Slot = slot, Shape = (short)shape, Human = human ? (byte)1 : (byte)0, Bleed = bleed, NextDrip = 0.02f }; _flyer[slot] = _flying++;
        _shape[slot] = (short)shape; _x[slot] = at.X; _y[slot] = at.Y; _z[slot] = at.Z; _r[slot] = s.Radius * size;
        var chance = _roll.Unit(); _ray[slot] = new RayPiece { At = at, Size = size, Turn = turn, Birth = birth, Chance = chance }; // RT
        _gpu.Data[slot] = new PieceGpu { At = at, Size = size, Turn = turn, Before = at, Human = human ? 1 : 0, TurnBefore = turn, Chance = chance, Shell = shell, Wet = wet, Birth = birth }; Mark(slot);
        return slot;
    }

    // Build 4 (item 6, gore-look): a corpse lifted by a carrier takes its remains with it, so its pieces are taken up.
    private readonly int[] _serial = new int[Max]; private int _serials;
    /// <summary>Which throw a place in the ring holds now (the ring overwrites the oldest).</summary>
    public int Serial(int slot) => (uint)slot < Max ? _serial[slot] : 0;

    /// <summary>Takes up one piece (it is no longer drawn), if the ring still holds that throw.</summary>
    public void Hide(int slot, int serial) { if ((uint)slot < Max && _serial[slot] == serial && serial != 0) { _r[slot] = -1e9f; _moved = true; } }

    /// <summary>Takes up the lying pieces within <paramref name="radius"/> metres of <paramref name="at"/> (flat distance). One pass over the ring.</summary>
    public int Take(Vector2 at, float radius)
    {
        var taken = 0; var r2 = radius * radius;
        for (var s = Near(0, at.X, at.Y, r2); s >= 0; s = Near(s + 1, at.X, at.Y, r2)) if (_flyer[s] < 0) { _r[s] = -1e9f; taken++; }
        if (taken > 0) _moved = true; return taken;
    }

    /// <summary>The next piece from <paramref name="from"/> on that is not taken up and lies or flies within the root of <paramref name="r2"/> metres (flat) of a place; -1: none. Eight at a time.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Near(int from, float x, float z, float r2)
    {
        var lanes = Vector<float>.Count; var ox = new Vector<float>(x); var oz = new Vector<float>(z); var most = new Vector<float>(r2);
        for (var i = from / lanes * lanes; i < _used; i += lanes)
        {
            var dx = new Vector<float>(_x, i) - ox; var dz = new Vector<float>(_z, i) - oz; var ok = Vector.LessThanOrEqual(dx * dx + dz * dz, most) & Vector.GreaterThanOrEqual(new Vector<float>(_r, i), Vector<float>.Zero);
            if (Vector.EqualsAll(ok, Vector<int>.Zero)) continue;
            for (var k = Math.Max(0, from - i); k < lanes && i + k < _used; k++) if (ok[k] != 0) return i + k;
        }
        return -1;
    }

    private void Land(int i)
    {
        ref var f = ref _fly[i]; var p = _gpu.Data + f.Slot; p->At = p->Before = f.At; p->Turn = p->TurnBefore = f.Turn; Mark(f.Slot); _x[f.Slot] = f.At.X; _y[f.Slot] = f.At.Y; _z[f.Slot] = f.At.Z; _flyer[f.Slot] = -1;
        _ray[f.Slot].At = f.At; _ray[f.Slot].Turn = f.Turn; // RT
        _flying--; if (i != _flying) { f = _fly[_flying]; _flyer[f.Slot] = i; }
    }

    /// <summary>A blast throws what lies there; ground that fell away lets it drop.</summary>
    public void Stir(Vector3 at, float radius, float strength)
    {
        var r2 = radius * radius;
        for (var s = Near(0, at.X, at.Z, r2); s >= 0 && _flying < MaxFlying; s = Near(s + 1, at.X, at.Z, r2))
        {
            var dx = _x[s] - at.X; var dz = _z[s] - at.Z; var d2 = dx * dx + dz * dz;
            if (_flyer[s] >= 0) { ref var g = ref _fly[_flyer[s]]; g.Speed += new Vector3(dx, 1, dz) * (strength * 0.3f / (1 + d2)); continue; }
            var p = _gpu.Data[s]; var near = 1 - MathF.Sqrt(d2) / radius; var v = Vector3.Normalize(new Vector3(dx, 0.6f + radius * 0.5f, dz) + _roll.Ball() * 0.4f) * strength * near * _roll.Range(0.5f, 1.1f) / MathF.Sqrt(MathF.Max(p.Size, 0.5f));
            _fly[_flying] = new Flying { At = p.At, Was = p.At, Turn = p.Turn, TurnWas = p.Turn, Speed = v, Spin = _roll.Ball() * 12f * near, Size = p.Size, Slot = s, Shape = _shape[s], Bleed = 0 }; _flyer[s] = _flying++;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Tick()
    {
        for (var i = _flying - 1; i >= 0; i--)
        {
            ref var f = ref _fly[i]; var s = Shapes.All[f.Shape]; f.Was = f.At; f.TurnWas = f.Turn; f.Age += Dt; var hit = 0f; var where = Vector3.Zero; var before = f.Speed;
            for (var k = 0; k < Steps; k++) hit = MathF.Max(hit, Step(ref f, s, Dt / Steps, ref where));
            if (f.Bleed > 0 && (f.NextDrip -= Dt) <= 0 && f.Age < 1.4f && f.Speed.LengthSquared() > 4f) { f.NextDrip = 0.05f / f.Bleed; Drip?.Invoke(f.At, f.Speed, f.Human != 0); }
            if (hit > 1.6f && f.Bounces < 4) { f.Bounces++; if (s.Meat || f.Bleed > 0.4f) Struck?.Invoke(where, before, f.Size * s.Radius, s.Meat, f.Human != 0); }
            var slow = f.Speed.LengthSquared() + f.Spin.LengthSquared() * s.Radius * s.Radius * f.Size * f.Size * 0.5f; f.Quiet = slow < 0.12f * f.Size ? f.Quiet + Dt : 0;
            _x[f.Slot] = f.At.X; _y[f.Slot] = f.At.Y; _z[f.Slot] = f.At.Z;
            if (f.Quiet > 0.25f && f.Age < 5f && Tipped(f, s, out var over)) { f.Quiet = 0; f.Spin += over * 4f; f.Speed.Y += 1f; }
            if (f.Quiet > 0.25f || f.Age > 7f) { _settled.Add(f.Slot); f.Was = f.At; f.TurnWas = f.Turn; Land(i); }
        }
    }
    private readonly List<int> _settled = new(MaxFlying * 2);

    private static Vector3 Thin(Vector3 half) => half.X <= half.Y && half.X <= half.Z ? Vector3.UnitX : half.Y <= half.Z ? Vector3.UnitY : Vector3.UnitZ;

    /// <summary>Came to rest on its end: which way to push it over.</summary>
    private bool Tipped(in Flying f, PieceShape s, out Vector3 over)
    {
        var fall = _ground.Fall(f.At.X, f.At.Z); var n = Vector3.Normalize(new Vector3(fall.X, 1, fall.Y)); var up = Vector3.Transform(Thin(s.Half), f.Turn); var d = Vector3.Dot(up, n); over = Vector3.Cross(up, d < 0 ? -n : n);
        if (MathF.Abs(d) > 0.65f) return false; over = Vector3.Normalize(over); return true;
    }

    /// <summary>One small step. Returns the hardest strike (m/s).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private float Step(ref Flying f, PieceShape s, float dt, ref Vector3 where)
    {
        f.Speed.Y -= GoreFluid.Gravity * dt; f.Speed *= 1f - 0.15f * dt; f.At += f.Speed * dt;
        var w = f.Spin.Length(); if (w > 30f) { f.Spin *= 30f / w; w = 30f; }
        if (w > 1e-3f) f.Turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(f.Spin / w, w * dt) * f.Turn);
        var low = _ground.At(f.At.X, f.At.Z); var reach = s.Radius * f.Size; if (f.At.Y - low > reach + 0.4f) return 0;
        var fall = _ground.Fall(f.At.X, f.At.Z); var n = Vector3.Normalize(new Vector3(fall.X, 1, fall.Y)); var half = s.Half * f.Size;
        // v0.3.11 (gore): the piece's own axes once a step, instead of two quaternion turns for every foot and every push (the same sums).
        var ax = Vector3.Transform(Vector3.UnitX, f.Turn); var ay = Vector3.Transform(Vector3.UnitY, f.Turn); var az = Vector3.Transform(Vector3.UnitZ, f.Turn);
        // Mass 1 spread over the box of the shape.
        var inertia = new Vector3(half.Y * half.Y + half.Z * half.Z, half.X * half.X + half.Z * half.Z, half.X * half.X + half.Y * half.Y) / 3f + new Vector3(reach * reach * 0.06f);
        var ix = ax / inertia.X; var iy = ay / inertia.Y; var iz = az / inertia.Z;
        Vector3 Solve(Vector3 v) => ix * Vector3.Dot(v, ax) + iy * Vector3.Dot(v, ay) + iz * Vector3.Dot(v, az);
        var hard = 0f; var deepest = 0f; var contacts = 0; var back = s.Meat ? 0.04f : 0.24f; var grip = s.Meat ? 0.95f : 0.65f;
        foreach (var foot in s.Feet)
        {
            var r = (ax * foot.X + ay * foot.Y + az * foot.Z) * f.Size; var p = f.At + r; var deep = _ground.At(p.X, p.Z) - p.Y; if (deep <= 0) continue;
            contacts++; deepest = MathF.Max(deepest, deep); var v = f.Speed + Vector3.Cross(f.Spin, r); var vn = Vector3.Dot(v, n); if (vn >= 0) continue;
            if (-vn > hard) { hard = -vn; where = p; }
            var rn = Vector3.Cross(r, n); var j = -(1f + (vn < -0.8f ? back : 0f)) * vn / (1f + Vector3.Dot(rn, Solve(rn))); f.Speed += n * j; f.Spin += Solve(rn * j);
            v = f.Speed + Vector3.Cross(f.Spin, r); var t = v - n * Vector3.Dot(v, n); var slide = t.Length(); if (slide < 1e-4f) continue; t /= slide;
            var rt = Vector3.Cross(r, t); var jt = -MathF.Min(slide / (1f + Vector3.Dot(rt, Solve(rt))), grip * j + 0.02f); f.Speed += t * jt; f.Spin += Solve(rt * jt);
        }
        if (contacts > 0)
        {
            // Long and flat things don't stay on end: their thinnest way turns up.
            var up = half.X <= half.Y && half.X <= half.Z ? ax : half.Y <= half.Z ? ay : az; f.Spin += Vector3.Cross(up, Vector3.Dot(up, n) < 0 ? -n : n) * (9f * dt / MathF.Sqrt(MathF.Max(reach, 0.1f)));
        }
        if (contacts > 0) { f.At.Y += MathF.Max(0, deepest - 0.008f) * 0.6f; f.Spin *= 1f - MathF.Min(0.9f, (s.Meat ? 4.5f : 3f) * dt); f.Speed *= 1f - 1.2f * dt; }
        return hard;
    }

    // ------------------------------------------------------------------ drawing

    public void Frame(double time, double before, double tickTime, float blend, Vector2 origin)
    {
        _now = (float)time; /* RT */ _origin = origin; _cursor = 0; LastDrawn = 0; LastTriangles = 0; foreach (var s in _settled) { _gpu.Data[s].Before = _gpu.Data[s].At; _gpu.Data[s].TurnBefore = _gpu.Data[s].Turn; Mark(s); } _settled.Clear();
        var dt = (float)(time - before); var ticks = dt * 20f;
        for (var i = 0; i < _flying; i++)
        {
            ref var f = ref _fly[i]; var p = _gpu.Data + f.Slot; var at = Vector3.Lerp(f.Was, f.At, blend); var turn = Quaternion.Slerp(f.TurnWas, f.Turn, blend); p->At = at; p->Turn = turn; _ray[f.Slot].At = at; _ray[f.Slot].Turn = turn; /* RT */
            p->Before = at - (f.At - f.Was) * ticks; p->TurnBefore = ticks > 0 ? Quaternion.Slerp(f.TurnWas, f.Turn, blend - ticks) : turn; Mark(f.Slot);
        }
        if (_flying > 0 || _moved) _version++; _moved = _flying > 0; Send();
    }

    private void Mark(int slot) => _changed[slot >> 6] |= 1UL << (slot & 63);

    /// <summary>v0.3.11 (gore): the changed records go to the card, in the order of the ring, those side by side (or with one or two between) in one copy.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Send()
    {
        int from = -1, to = -1;
        for (var w = 0; w < _changed.Length; w++)
        {
            var bits = _changed[w]; if (bits == 0) continue; _changed[w] = 0;
            for (; bits != 0; bits &= bits - 1)
            {
                var s = w * 64 + System.Numerics.BitOperations.TrailingZeroCount(bits); if (from >= 0 && s - to <= 3) { to = s; continue; }
                if (from >= 0) _gpu.Flush(from, to - from + 1); from = to = s;
            }
        }
        if (from >= 0) _gpu.Flush(from, to - from + 1);
    }

    public bool HasContent => _used > 0 && GorePart.Level > 0;
    public long ShadowVersion => _version;
    public void Prepare(in FrameInfo frame) => _eye = frame.CameraPosition;

    /// <summary>Lists what the view sees, grouped by shape and level, for the card to fetch by number.</summary>
    private void See(Matrix4x4 m, float texel)
    {
        Span<Vector4> planes = stackalloc Vector4[6]; MeshPass.FrustumPlanes(m, planes);
        for (var k = 0; k < 4; k++) { var p = planes[k]; var l = new Vector3(p.X, p.Y, p.Z).Length(); p /= l; p.W -= p.X * _origin.X + p.Z * _origin.Y; planes[k] = p; }
        var scale = _g.Params.Data->View.X; // read once: this memory belongs to the card, and reading it for every piece cost 7 ms a frame
        var n = 0; var lanes = Vector<float>.Count; var least = new Vector<float>(texel > 0.05f ? texel * 5f : texel * 2f); Array.Clear(_counts);
        for (var i = 0; i < _used; i += lanes)
        {
            var x = new Vector<float>(_x, i); var y = new Vector<float>(_y, i); var z = new Vector<float>(_z, i); var r = new Vector<float>(_r, i); var ok = Vector.GreaterThan(r, least);
            for (var k = 0; k < 4; k++) ok &= Vector.GreaterThan(x * planes[k].X + y * planes[k].Y + z * planes[k].Z + new Vector<float>(planes[k].W) + r, Vector<float>.Zero);
            if (Vector.EqualsAll(ok, Vector<int>.Zero)) continue;
            for (var k = 0; k < lanes && i + k < _used; k++)
            {
                if (ok[k] == 0) continue; var s = i + k; float pixels;
                if (texel > 0) pixels = _r[s] / texel * 0.3f;
                else { var d = new Vector3(_x[s] - _origin.X - _eye.X, _y[s] - _eye.Y, _z[s] - _origin.Y - _eye.Z).Length(); pixels = _r[s] / d * scale; if (pixels < 1.4f) continue; }
                var level = pixels > 64f ? 0 : pixels > 20f ? 1 : 2; if (texel > 0 && level == 0) level = 1; _seen[n] = s; _level[n++] = (byte)level; _counts[_shape[s] * 3 + level]++;
            }
        }
        if (_cursor + n > MaxIndex) { Array.Clear(_counts); Array.Clear(_ranges); return; }
        var at = _cursor; for (var b = 0; b < _counts.Length; b++) { _ranges[b] = (at, _counts[b]); at += _counts[b]; _counts[b] = _ranges[b].First; }
        for (var i = 0; i < n; i++) _visible.Data[_counts[_shape[_seen[i]] * 3 + _level[i]]++] = (uint)_seen[i];
        _visible.Flush(_cursor, at - _cursor); _cursor = at;
    }

    private void Put(CommandBuffer c, in GorePush push, VkPipeline plain, VkPipeline own, bool sets)
    {
        _g.Bind(c); _g.Push(c, push); c.BindVertexBuffers(0, [_vertices.Buffer], [new ByteSize64(0)]); c.BindIndexBuffer(_indices.Buffer, new ByteSize64(0), VkIndexType.UInt32); var bound = -2; var set = -1;
        for (var b = 0; b < _ranges.Length; b++)
        {
            var (first, count) = _ranges[b]; if (count == 0) continue; var mesh = Shapes.All[b / 3].Levels[b % 3]; var which = sets && mesh.Set >= 0 ? 1 : 0;
            if (which != bound) { c.BindPipeline(VkPipelineBindPoint.Graphics, which == 1 ? own : plain); bound = which; }
            if (which == 1 && set != mesh.Set) { set = mesh.Set; c.BindDescriptorSets(VkPipelineBindPoint.Graphics, _g.Layout, 2, [_meshes.MaterialSets[set]], []); }
            c.DrawIndexed(mesh.IndexCount, count, mesh.FirstIndex, mesh.VertexOffset, first); LastTriangles += (long)mesh.IndexCount / 3 * count; LastDrawn += count;
        }
    }

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        if (kind != DepthPassKind.Shadow || !HasContent) return;
        var texel = 2f / MathF.Max(new Vector3(viewProj.M11, viewProj.M21, viewProj.M31).Length(), 1e-6f) / 2048f; See(viewProj, texel);
        Put(commands, new GorePush { ViewProj = viewProj, Info = new Vector4(1, 0, 0, texel) }, _shadow, _shadow, false);
    }

    public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame)
    {
        if (!HasContent) return;
        See(frame.ViewProj, 0); Array.Copy(_ranges, _camera = _camera.Length == _ranges.Length ? _camera : new (int, int)[_ranges.Length], _ranges.Length);
        Put(commands, new GorePush { ViewProj = frame.ViewProj, Eye = new Vector4(frame.CameraPosition, 1) }, _velocity, _velocity, false);
    }
    private (int First, int Count)[] _camera = [];

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (_used == 0 || _camera.Length != _ranges.Length) return;
        (_ranges, _camera) = (_camera, _ranges); Put(commands, new GorePush { ViewProj = frame.ViewProj, Eye = new Vector4(frame.CameraPosition, 1) }, _colour, _colourOwn, true); (_ranges, _camera) = (_camera, _ranges);
    }

    public void Dispose() { _rays?.Dispose(); /* RT */ _gpu.Dispose(); _visible.Dispose(); _vertices.Dispose(); _indices.Dispose(); }
}
