using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside.Crowd;

/// <summary>
/// The graphics-card half of the crowd. Every kind's meshes and baked clips are uploaded once into shared buffers; each frame holds one
/// <see cref="Body"/> per body and, for the camera and each shadow cascade, a list of who is seen at which level of detail.
/// <see cref="Place"/> is called from many threads, then <see cref="Finish"/> makes the lists; each pass is a handful of instanced draws.
/// </summary>
public sealed unsafe class CrowdPass : IOpaquePass, IMovingPass, Dirtside.Render.Rt.IRayCaster, IDisposable
{
    /// <summary>One body this frame (crowd_common.glsl's CrowdBody).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Body
    {
        public Vector4 Place; public Quaternion Turn; public Vector4 OldPlace; public Quaternion OldTurn;
        /// <summary>Frame, frame of the clip being left, how much of that one is left, mud.</summary>
        public Vector4 Pose;
        /// <summary>Last frame's, and blood.</summary>
        public Vector4 OldPose;
        public uint Lost, Look, Glow, Age;
    }

    /// <summary>v0.3.1 (v031-ragdoll): a torn piece's bit in <see cref="Body.Lost"/> (bits 0-15 its parts, 16-27 the burns, so 31 is free): the body shows only the parts set in bits 0-15 and
    /// no stump caps (crowd_common.glsl crowdLost, CrowdPart.LostPoint): a limb torn off a live ragdoll, drawn from his own pose.</summary>
    public const uint PieceBit = 1u << 31;

    [StructLayout(LayoutKind.Sequential)]
    private struct Push { public Matrix4x4 ViewProj; public Vector4 Material, Tint; public int FirstRow, Joints, Between, Mask; public Vector4 Glow; }
    [StructLayout(LayoutKind.Sequential)]
    private struct FrameData { public Matrix4x4 ViewProjNoJitter, PrevViewProj; public Vector4 Screen, BugGlow; }

    private sealed record Run(int First, int Count, int Set, bool DoubleSided, Vector4 Material, Vector4 Tint);
    private sealed record Level(int Vertex, int First, int SingleSided, int Count, int Triangles, Run[] Runs);

    private const int Views = 1 + ShadowPass.CascadeCount;
    /// <summary>Levels of detail a kind may have (v0.3.8, speed back P4: four, the in-between one included). A body's key in the lists is kind * MaxLods + level (RtCrowd reads it too).</summary>
    public const int MaxLods = 4;
    /// <summary>v0.2: views listed this frame: all of them when the cascades are drawn, the camera's alone with rays (FrameInfo.Cascaded).</summary>
    private int _views = Views;
    private readonly GpuContext _gpu; private readonly FrameLighting _frame; private readonly MeshPass _materials; private readonly CrowdKind[] _kinds; private readonly Level[][] _levels;
    private readonly GpuBuffer? _points, _skins, _indices, _rows, _looks, _paint; private readonly PaintMasks? _masks; private readonly int[] _maskOf; private readonly int[] _trackRow; private readonly UploadBuffer _bodies, _visible, _uniform; /* v0.2 (frames): written here, copied to the card at the submit */ private readonly UploadBuffer? _liveRows; /* v0.3.1 (v031-melee): the live ragdolls' and stills' poses (Anim/RagdollLive.cs LiveRows) */ private readonly DescriptorSets? _set;
    private readonly VkPipelineLayout _colourLayout, _depthLayout; private readonly VkPipeline _colour, _colourTwoSided, _shadow, _velocity, _velocityTwoSided;

    // This frame. _seen[i * Views + v] = key of body i in view v (kind * MaxLods + level), 0xFFFF unseen.
    private ushort[] _seen = []; private int _room, _count; private readonly int[,] _first, _many; private readonly Vector4[] _planes = new Vector4[6 * Views]; private Vector3 _eye; private float _pixelsPerRadian; private readonly float[] _texel = new float[ShadowPass.CascadeCount];
    private readonly float[] _cameraMost, _shadowMost; private readonly Action<int> _list; private CascadeSet? _cascades; private Matrix4x4 _viewProj;
    // Build 5 (fp W1): the held view. By kind: the runs of its best level that are only arms and rifle (null: none); this frame's held body, if any (Crowd/HeldView.cs).
    private readonly Run[]?[] _heldRuns; private int _heldKind = -1; private bool _heldWhole; private Matrix4x4 _heldViewProj; private float _heldDepth = 0.995f; private uint _heldAt;
    /// <summary>The material bit (crowd.frag, crowd_velocity.vert) of the held view: no ambient occlusion, and it moves with the camera.</summary>
    public const int HeldBit = 32;

    // RT: what rays can hit of the crowd. By body: what was placed (a copy on this side: the card's own memory is never read back) and its kind * MaxLods + the level the camera drew, or RtCrowd.None.
    private readonly Dirtside.Render.Rt.RtCrowd? _rt; private Body[] _rayBody = []; private ushort[] _rayKey = []; private float _rayNear, _raySeen; private Vector2 _rayFrom;
    /// <summary>RT: the scene the crowd is put into (its numbers say how far round the camera bodies still cast). Null: none of it is traced.</summary>
    public Dirtside.Render.Rt.RayScene? Rays { get; set; }
    /// <summary>RT: the crowd's ray meshes and last frame's counts (posed, rigid, skinned exactly, left out).</summary>
    public Dirtside.Render.Rt.RtCrowd? RayCrowd => _rt;
    /// <summary>RT: this frame's bodies into the scene, after <see cref="Finish"/> (FrameRenderer asks every caster).</summary>
    public void AddRays(Dirtside.Render.Rt.RayScene scene, in FrameInfo frame) { if (_rt is not null && Rays is not null) _rt.Emit(scene, _rayBody, _rayKey, Math.Min(_count, _rayKey.Length)); }

    /// <summary>v0.3.1 (v031-melee, plan 07 D.2): live frames <paramref name="first"/> .. + <paramref name="count"/> of LiveRows go to the card at this frame's submit.</summary>
    public void LiveUpload(int first, int count)
    {
        if (_liveRows is null || count <= 0 || first < 0) return; var stride = Dirtside.Anim.LiveRows.Stride; var data = Dirtside.Anim.LiveRows.Data; long from = (long)first * stride * 16, bytes = (long)count * stride * 16;
        if (from + bytes > _liveRows.Capacity || ((long)first + count) * stride > data.Length) return;
        fixed (Vector4* src = &data[first * stride]) Buffer.MemoryCopy(src, _liveRows.Data + from, _liveRows.Capacity - from, bytes); _liveRows.Flush(from, bytes);
    }

    public long ShadowVersion { get; set; }
    /// <summary>v0.1.2 bugart: the bugs' night glow dots this frame (crowd.frag): rgb the glow (planet.json look bugGlow x day.bugGlow x the night), w the seconds a dead
    /// bug's dots take to fade (day.bugFade). Zero: no dots. Set each frame by the crowd (Crowd/BugGlow.cs).</summary>
    public Vector4 BugGlow { get; set; }
    public bool HasContent { get; private set; }
    /// <summary>Called first thing in <see cref="Prepare"/>: the crowd places its bodies here, knowing where the camera is.</summary>
    public Action<FrameInfo>? Fill { get; set; }
    /// <summary>Triangles a level of detail must still have per square pixel the body covers (Across); twice this for soldiers, who are few and looked at.</summary>
    public float Detail { get; }
    /// <summary>Last frame, per view (0 camera, 1.. cascades): bodies and triangles.</summary>
    public readonly (int Bodies, long Triangles)[] Drawn = new (int, long)[Views];

    /// <param name="liveFrames">v0.3.1 (v031-melee, plan 07 D.2): frames of live ragdoll and still poses the card holds (LiveRows.Frames), binding 7.</param>
    public CrowdPass(GpuContext gpu, FrameLighting frame, MeshPass materials, CrowdKind[] kinds, Quality quality, Action<string> say, int liveFrames = 1)
    {
        _gpu = gpu; _frame = frame; _materials = materials; _kinds = kinds; Detail = quality.Name switch { "high" => 0.7f, "low" => 0.22f, _ => 0.30f };
        say($"{CrowdKind.TakeKeptHits()} of {kinds.Length} kinds kept from the last battle, not read again ({CrowdKind.KeptCount} kept in all)"); // v0.3.7 (F43)
        _bodies = new UploadBuffer(gpu, VkBufferUsageFlags.StorageBufferBit); _visible = new UploadBuffer(gpu, VkBufferUsageFlags.StorageBufferBit); _uniform = new UploadBuffer(gpu, VkBufferUsageFlags.UniformBufferBit);
        _first = new int[Views, kinds.Length * MaxLods]; _many = new int[Views, kinds.Length * MaxLods]; _cameraMost = new float[kinds.Length * MaxLods]; _shadowMost = new float[kinds.Length * MaxLods]; _list = List; _maskOf = new int[kinds.Length]; _trackRow = new int[kinds.Length]; _levels = new Level[kinds.Length][]; _heldRuns = new Run[]?[kinds.Length];
        try
        {
            // v0.3.11 (load): all the pictures the bodies wear at once, in the order the loop below asks for them.
            materials.LoadSets(kinds.SelectMany(k => k.Lods.SelectMany(l => l.Runs.Select(r => (k.Source.Model, r.Material))))); LoadTimes.Lap("bodies' pictures");
            _rt = gpu.HasRays ? new Dirtside.Render.Rt.RtCrowd(gpu, kinds, say) : null; // RT: before Room, which sizes its lists; none on a card without rays
            var points = new List<CrowdPoint>(); var skins = new List<CrowdSkin>(); var indices = new List<uint>(); var rows = new List<Vector4>(kinds.Select(k => k.Rows).Distinct().Sum(r => r.Length) + kinds.Length * 16 + 1024); var looks = new List<Vector4>();
            for (var k = 0; k < kinds.Length; k++)
            {
                // v0.3.11 (load): poses another kind has brought already (one array for both: CrowdKind.Same) are not sent again; only where the rows before them, a bug's parts, are empty for both.
                var kind = kinds[k]; var twin = -1; if (!kind.Grows) for (var o = 0; o < k && twin < 0; o++) if (!kinds[o].Grows && ReferenceEquals(kinds[o].Rows, kind.Rows)) twin = o;
                if (twin >= 0) kind.FirstRow = kinds[twin].FirstRow; else { for (var pb = 0; pb < 16; pb++) rows.Add(kind.Grows && pb < kind.PartJoint.Length && (uint)kind.PartJoint[pb] < (uint)kind.JointAt.Length ? new Vector4(kind.JointAt[kind.PartJoint[pb]], 1) : Vector4.Zero); /* v0.3.1 (v031-medbug): each part's root at rest, just before the kind's rows, for a part that grows back (crowd_common.glsl crowdGrow); w 1 only on a bug kind (CrowdKind.Grows) */ kind.FirstRow = rows.Count; rows.AddRange(kind.Rows); } kind.FirstLook = looks.Count / 2; foreach (var l in kind.Looks) { looks.Add(new Vector4(l.Shell, l.Rough)); looks.Add(new Vector4(l.Wear, l.Metal)); }
                _levels[k] = new Level[kind.Lods.Length];
                for (var d = 0; d < kind.Lods.Length; d++)
                {
                    var lod = kind.Lods[d]; var runs = lod.Runs.Select(r => Material(kind, r, indices.Count)).ToArray(); var one = runs.Where(r => !r.DoubleSided).Sum(r => r.Count);
                    _levels[k][d] = new Level(points.Count, indices.Count, one, lod.Indices.Length, lod.Triangles, runs); points.AddRange(lod.Points); skins.AddRange(lod.Skins); indices.AddRange(lod.Indices);
                    // Level d is enough for circles up to this many pixels across; the best one has no upper limit.
                    _cameraMost[k * MaxLods + d] = d == 0 ? float.MaxValue : MathF.Sqrt(lod.Triangles / (Detail * (kind.Source.Parts.Count == 0 ? 2 : 1))); _shadowMost[k * MaxLods + d] = d == 0 ? float.MaxValue : MathF.Sqrt(lod.Triangles / 0.07f);
                }
            }
            // Build 5 (fp W1): a man's arms and rifle alone, from his best level (every triangle belongs to one part: CrowdLod.Pack), for the held view.
            for (var k = 0; k < kinds.Length; k++) if (HeldParts(kinds[k]) is var parts && parts != 0)
            {
                var lod = kinds[k].Lods[0]; var runs = new List<Run>();
                foreach (var r in lod.Runs)
                {
                    var first = indices.Count; for (var t = r.First; t + 2 < r.First + r.Count; t += 3) { var part = lod.Points[lod.Indices[t]].Part; if (part < 16 && (parts >> (int)part & 1) != 0) { indices.Add(lod.Indices[t]); indices.Add(lod.Indices[t + 1]); indices.Add(lod.Indices[t + 2]); } }
                    if (indices.Count > first) { var m = Material(kinds[k], r, 0); runs.Add(m with { First = first, Count = indices.Count - first }); }
                }
                _heldRuns[k] = runs.Count > 0 ? [.. runs] : null;
            }
            for (var i = 0; i < 1024; i++) rows.Add(default); // the frame after the last one is read with weight 0
            _points = GpuBuffer.CreateStatic<CrowdPoint>(gpu, CollectionsMarshal.AsSpan(points), VkBufferUsageFlags.VertexBufferBit); _skins = GpuBuffer.CreateStatic<CrowdSkin>(gpu, CollectionsMarshal.AsSpan(skins), VkBufferUsageFlags.VertexBufferBit); _indices = GpuBuffer.CreateStatic<uint>(gpu, CollectionsMarshal.AsSpan(indices), VkBufferUsageFlags.IndexBufferBit);
            _rows = GpuBuffer.CreateStatic<Vector4>(gpu, CollectionsMarshal.AsSpan(rows), VkBufferUsageFlags.StorageBufferBit); _looks = GpuBuffer.CreateStatic<Vector4>(gpu, looks.ToArray(), VkBufferUsageFlags.StorageBufferBit);
            gpu.SubmitAndWait(c => c.PipelineBarrier(VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.VertexShaderBit | VkPipelineStageFlags.FragmentShaderBit, VkDependencyFlags.None, [new VkMemoryBarrier { SrcAccessMask = VkAccessFlags.TransferWriteBit, DstAccessMask = VkAccessFlags.ShaderReadBit }], [], []));
            say($"{kinds.Length} kinds in {((long)points.Count * (sizeof(CrowdPoint) + sizeof(CrowdSkin)) + indices.Count * 4L + rows.Count * 16L) / 1048576.0:F1} MB");

            // Paint: four rows for each painted kind (bare, rim, number), then the schemes.
            var painted = new List<CrowdCoat>(); for (var k = 0; k < kinds.Length; k++) if (kinds[k].Source.Coat is { } coat) { var at = painted.FindIndex(p => p.Masks == coat.Masks); if (at < 0) { at = painted.Count; painted.Add(coat); } _maskOf[k] = at; }
            // v0.1.2 (vehiclelook): three rows after the schemes for each kind whose tracks run (crowd.vert, pushed as glow.w): the left strip's u from, to and the right's; a link's length in v; the strips' v extents.
            var tracks = 0; for (var k = 0; k < kinds.Length; k++) if (kinds[k].TrackPeriod > 0) tracks++;
            PaintSchemes.CheckKinds(painted.Count); var table = new Vector4[PaintSchemes.MostKinds * 4 + PaintSchemes.Table.Length + tracks * 3]; PaintSchemes.Table.CopyTo(table, PaintSchemes.MostKinds * 4);
            var row = PaintSchemes.MostKinds * 4 + PaintSchemes.Table.Length; for (var k = 0; k < kinds.Length; k++) if (kinds[k].TrackPeriod > 0) { _trackRow[k] = row; table[row] = kinds[k].TrackStrips; table[row + 1] = new Vector4(kinds[k].TrackPeriod, 0, 0, 0); table[row + 2] = kinds[k].TrackStripsV; row += 3; }
            for (var k = 0; k < painted.Count; k++) { table[k * 4] = new Vector4(painted[k].Bare, painted[k].Machine ? 1 : 0); table[k * 4 + 1] = new Vector4(painted[k].Rim, 0); table[k * 4 + 2] = painted[k].Number; table[k * 4 + 3] = painted[k].Own; }
            for (var k = 0; k < kinds.Length; k++) if (kinds[k].Belt.W > 0 && _maskOf[k] >= 0) { var m = _maskOf[k]; table[m * 4 + 1].W = kinds[k].Belt.W; table[m * 4 + 3] = new Vector4(kinds[k].Belt.X, kinds[k].Belt.Y, 0, 0); } // Build 4: the Ox's belt (crowd.vert)
            _masks = new PaintMasks(gpu, [.. painted.Select(p => p.Masks)]); _paint = GpuBuffer.CreateStatic<Vector4>(gpu, table, VkBufferUsageFlags.StorageBufferBit);

            const VkShaderStageFlags both = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;
            _set = new DescriptorSets(gpu, [new(VkDescriptorType.StorageBuffer, 1, both), new(VkDescriptorType.StorageBuffer, 1, both), new(VkDescriptorType.StorageBuffer, 1, both), new(VkDescriptorType.StorageBuffer, 1, both), new(VkDescriptorType.UniformBuffer, 1, both), new(VkDescriptorType.StorageBuffer, 1, both), new(VkDescriptorType.CombinedImageSampler, 1, both), new(VkDescriptorType.StorageBuffer, 1, both)]); // v0.3.1 (v031-melee): 7, the live rows
            _set.WriteBuffer(0, 5, VkDescriptorType.StorageBuffer, _paint.Buffer, new ByteSize64((ulong)(table.Length * 16L))); _set.WriteSampled(0, 6, _masks.View, _masks.Sampler, Texture.Layout);
            _set.WriteBuffer(0, 2, VkDescriptorType.StorageBuffer, _rows.Buffer, new ByteSize64((ulong)(rows.Count * 16L))); _set.WriteBuffer(0, 3, VkDescriptorType.StorageBuffer, _looks.Buffer, new ByteSize64((ulong)(looks.Count * 16L)));
            _uniform.Ensure(sizeof(FrameData)); _set.WriteUniform(0, 4, _uniform.Buffer, new ByteSize64((ulong)sizeof(FrameData))); Room(4096);
            var liveBytes = (long)Math.Max(1, liveFrames) * Dirtside.Anim.LiveRows.Stride * 16; _liveRows = new UploadBuffer(gpu, liveBytes, VkBufferUsageFlags.StorageBufferBit); new Span<byte>(_liveRows.Data, (int)liveBytes).Clear(); _liveRows.Flush(liveBytes);
            _set.WriteBuffer(0, 7, VkDescriptorType.StorageBuffer, _liveRows.Buffer, new ByteSize64((ulong)liveBytes)); // v0.3.1 (v031-melee): live ragdolls (crowd_common.glsl binding 7)
            var push = new VkPushConstantRange { StageFlags = both, Offset = (ByteSize)0, Size = ByteSize.Of<Push>() }; var device = gpu.Device;
            _colourLayout = device.CreatePipelineLayout([frame.Layout, materials.MaterialSets.Layout, _set.Layout], [push], null); _depthLayout = device.CreatePipelineLayout([_set.Layout], [push], null);
            VkPipeline Colour(VkCullModeFlags cull) => Pipelines.CreateGraphics(gpu, _colourLayout, "crowd.vert", "crowd.frag", Input(false), SceneTargets.ColorFormat, SceneTargets.DepthFormat, cull, GraphicsOptions.TestOnly);
            VkPipeline Moving(VkCullModeFlags cull) => Pipelines.CreateGraphics(gpu, _depthLayout, "crowd_velocity.vert", "crowd_velocity.frag", Input(true), SceneTargets.VelocityFormat, SceneTargets.DepthFormat, cull);
            _colour = Colour(VkCullModeFlags.BackBit); _colourTwoSided = Colour(VkCullModeFlags.None); _velocity = Moving(VkCullModeFlags.BackBit); _velocityTwoSided = Moving(VkCullModeFlags.None);
            _shadow = Pipelines.CreateGraphics(gpu, _depthLayout, "crowd_depth.vert", "crowd_depth.frag", Input(true), VkFormat.Undefined, VkFormat.D32SFloat, VkCullModeFlags.None, ShadowPass.CasterOptions);
        }
        catch { Dispose(); throw; }
    }

    private static VertexInput Input(bool depthOnly)
    {
        var input = new VertexInput(depthOnly ? 1 : 2, depthOnly ? 4 : 9).AddBinding(0, ByteSize.Of<CrowdPoint>(), VkVertexInputRate.Vertex);
        if (!depthOnly) input = input.AddBinding(1, ByteSize.Of<CrowdSkin>(), VkVertexInputRate.Vertex);
        input = input.AddAttribute(0, 0, VkFormat.R32G32B32SFloat, (ByteSize)0).AddAttribute(1, 0, VkFormat.R8G8B8A8UInt, (ByteSize)12).AddAttribute(2, 0, VkFormat.R8G8B8A8UNorm, (ByteSize)16).AddAttribute(3, 0, VkFormat.R32UInt, (ByteSize)20);
        return depthOnly ? input : input.AddAttribute(4, 1, VkFormat.R8G8B8A8SNorm, (ByteSize)0).AddAttribute(5, 1, VkFormat.R8G8B8A8SNorm, (ByteSize)4).AddAttribute(6, 1, VkFormat.R32G32SFloat, (ByteSize)8).AddAttribute(7, 1, VkFormat.R8G8B8A8UNorm, (ByteSize)16)
            .AddAttribute(8, 1, VkFormat.R8G8B8A8UNorm, (ByteSize)20); // v0.1.2 bugart: the night glow dots (CrowdSkin.Glow)
    }

    private Run Material(CrowdKind kind, CrowdRun run, int indexBase)
    {
        var (set, push, twoSided) = _materials.Resolve(kind.Source.Model, run.Material); var name = kind.Source.Model.Materials[run.Material].Name; var tone = 0.2f;
        // v0.1.2 (humans W5): a man's first-person arms hold a laser in its own textures (own.<set>@<weapon>): only his body's own set takes the look and the army's paint.
        var body = !name.Contains('@'); var looks = kind.Source.Looks.Count > 0 && !kind.Source.Painted && body; if (looks && MeshPass.OwnSetName(name) is { } own) tone = TextureLoad.Tone(Path.Combine(MeshPass.OwnSetFolder(kind.Source.Model, own), "Diffuse.png"));
        var glows = name.StartsWith("paint.glow", StringComparison.Ordinal) || name.StartsWith("own.glow", StringComparison.Ordinal); // a laser's cartridge window and sleeve holes (crowd.frag flag 64)
        return new Run(indexBase + run.First, run.Count, set, twoSided, new Vector4((looks ? 1 : 0) + (kind.Source.Painted ? 2 : 0) + (twoSided ? 4 : 0) + (kind.Human ? 8 : 0) + (kind.Source.Coat is null || !body ? 0 : 16) + (glows ? 64 : 0), tone, push.Material.Z, push.Material.W), push.Tint);
    }

    /// <summary>Makes room for this many bodies (only between frames).</summary>
    public void Room(int bodies)
    {
        if (bodies <= _room) return;
        _room = (int)BitOperations.RoundUpToPowerOf2((uint)bodies); _bodies.Ensure((long)_room * sizeof(Body)); _visible.Ensure((long)_room * Views * 4); _seen = new ushort[_room * Views];
        if (_rt is not null) { _rayBody = new Body[_room]; _rayKey = new ushort[_room]; Array.Fill(_rayKey, Dirtside.Render.Rt.RtCrowd.None); _rt.Room(_room); } // RT: none on a card without rays
        _set!.WriteBuffer(0, 0, VkDescriptorType.StorageBuffer, _bodies.Buffer, new ByteSize64((ulong)_bodies.Capacity)); _set.WriteBuffer(0, 1, VkDescriptorType.StorageBuffer, _visible.Buffer, new ByteSize64((ulong)_visible.Capacity));
    }

    /// <summary>Puts body <paramref name="i"/> of a kind in this frame if any view sees it, or (with rays) the ray scene holds it (the answer).
    /// Safe from many threads for different i.</summary>
    public bool Place(int i, int kind, in Body body, bool airborne = false)
    {
        var k = _kinds[kind]; k.SphereFor(body.Pose, out var middle, out var reach); /* v0.3.7 (F42): the sphere of the clips he plays now, not of every clip */ var centre = Vector3.Transform(middle * body.Place.W, body.Turn) + new Vector3(body.Place.X, body.Place.Y, body.Place.Z); var radius = reach * body.Place.W; var any = false; var c = new Vector4(centre, 1); var last = k.Lods.Length - 1; var seen = i * Views;
        for (var v = 0; v < _views; v++)
        {
            _seen[seen + v] = ushort.MaxValue; var inside = true; ref var plane = ref _planes[v * 6];
            for (var p = 0; p < 6 && inside; p++) inside = Vector4.Dot(System.Runtime.CompilerServices.Unsafe.Add(ref plane, p), c) >= -radius;
            if (!inside) continue;
            // What a smaller cascade holds whole, with its shadow, no pixel looks up in this one (lighting.glsl takes the first that fits).
            if (v > 1 && !airborne && Covered(v - 2, centre, radius)) continue;
            float across; float[] most;
            if (v == 0) { across = k.Across * body.Place.W / MathF.Max(Vector3.Distance(_eye, centre), 0.1f) * _pixelsPerRadian; most = _cameraMost; }
            else { across = k.Across * body.Place.W / _texel[v - 1]; most = _shadowMost; if (across < 2) continue; }
            var lod = last; while (lod > 0 && across > most[kind * MaxLods + lod]) lod--;
            _seen[seen + v] = (ushort)(kind * MaxLods + lod); any = true;
        }
        if (any) ((Body*)_bodies.Data)[i] = body;
        // RT: in the scene when it is near where the camera looks, seen or not (what stands off screen still shades what is seen), or seen a little further out.
        // rt-prove: across the ground from that point, not from the eye, which stands 70-270 m back: from the eye a wide view put no body in at all.
        if (_rt is null) return any;
        var cameraLevel = _seen[seen]; var cast = _rayNear > 0 && Dirtside.Render.Rt.RtCrowd.InReach(centre, radius, new Vector3(_rayFrom.X, centre.Y, _rayFrom.Y), cameraLevel != ushort.MaxValue, _rayNear, _raySeen);
        _rayKey[i] = cast ? cameraLevel != ushort.MaxValue ? cameraLevel : (ushort)(kind * MaxLods + last) : Dirtside.Render.Rt.RtCrowd.None; if (cast) _rayBody[i] = body;
        // v0.2 (frames, review): with rays only the camera's view is listed, so a body in the ray scene but off screen counts as shown too:
        // his rifle and props then go into the ray scene with him (his shadow keeps them), as when the cascades still counted.
        return any || cast;
    }

    /// <summary>Whether cascade <paramref name="c"/> alone serves everything a body standing on the ground can shade: well inside its square (clear of
    /// the band where lighting.glsl hands over, and of its blocker search), and with room behind for the ground the shadow falls on.</summary>
    private bool Covered(int c, Vector3 centre, float radius)
    {
        var p = Vector3.Transform(centre, _cascades!.ViewProj[c]); var r = radius / _cascades.Radius[c]; const float edge = ShadowCascades.UsableEdge - 0.14f - 0.03f;
        return Math.Abs(p.X) + r < edge && Math.Abs(p.Y) + r < edge && p.Z - (radius * 5 + 4) / _cascades.DepthRange[c] > 0 && p.Z + radius / _cascades.DepthRange[c] < 1;
    }

    public void Skip(int i) { _seen.AsSpan(i * Views, Views).Fill(ushort.MaxValue); if (_rt is not null) _rayKey[i] = Dirtside.Render.Rt.RtCrowd.None; /* RT */ }

    public void Prepare(in FrameInfo frame)
    {
        _views = frame.Cascaded ? Views : 1; // v0.2: with rays the cascades are not drawn, so no body is checked or listed for them
        for (var v = 0; v < _views; v++)
        {
            var planes = _planes.AsSpan(v * 6, 6); MeshPass.FrustumPlanes(v == 0 ? frame.ViewProj : frame.Cascades.ViewProj[v - 1], planes);
            for (var p = 0; p < 6; p++) { var length = new Vector3(planes[p].X, planes[p].Y, planes[p].Z).Length(); planes[p] = length > 1e-9f ? planes[p] / length : new Vector4(0, 0, 0, 1e9f); } // the far plane at infinity has no direction: always inside
            if (v == 0) frame.ClampFar(planes); // a driven view draws only so far
            if (v > 0) _texel[v - 1] = frame.Cascades.TexelSize(v - 1);
        }
        _cascades = frame.Cascades; _viewProj = frame.ViewProj; _eye = frame.CameraPosition; _pixelsPerRadian = frame.PixelsPerRadian; _heldKind = -1;
        _rayNear = Rays?.Budget.CrowdRange ?? 0; _raySeen = Rays?.Budget.SunStillBeyond ?? 0; _rayFrom = Rays?.Focus ?? default; // RT; rt-prove: measured from where the camera looks (the traced ground set it this frame), as rt.glsl's rtNearFocus
        Fill?.Invoke(frame);
        *(FrameData*)_uniform.Data = new FrameData { ViewProjNoJitter = frame.ViewProjNoJitter, PrevViewProj = frame.PrevViewProj, Screen = new Vector4(frame.ScreenWidth, frame.ScreenHeight, 1f / frame.ScreenWidth, 1f / frame.ScreenHeight), BugGlow = BugGlow }; _uniform.Flush(sizeof(FrameData));
    }

    /// <summary>Sorts who is seen into one run per kind and level for each view. Bodies 0 .. count-1 have been placed or skipped.</summary>
    public void Finish(int count)
    {
        _count = count; if (_views == 1) List(0); else Parallel.For(0, _views, _list); for (var v = _views; v < Views; v++) Drawn[v] = default;
        _bodies.Flush((long)count * sizeof(Body)); for (var v = 0; v < _views; v++) if (Drawn[v].Bodies > 0) _visible.Flush((long)v * _room * 4, (long)Drawn[v].Bodies * 4); /* v0.3.7 (F41): each view's used part, not its whole room */ HasContent = Drawn.Any(d => d.Bodies > 0);
    }

    private void List(int v)
    {
        Span<int> many = stackalloc int[_kinds.Length * MaxLods]; Span<int> at = stackalloc int[many.Length]; many.Clear(); long triangles = 0;
        for (int i = 0, o = v; i < _count; i++, o += Views) if (_seen[o] != ushort.MaxValue) many[_seen[o]]++;
        var next = v * _room; for (var k = 0; k < many.Length; k++) { _first[v, k] = at[k] = next; _many[v, k] = many[k]; next += many[k]; if (many[k] > 0) triangles += (long)many[k] * _levels[k / MaxLods][k % MaxLods].Triangles; }
        var visible = (uint*)_visible.Data; for (int i = 0, o = v; i < _count; i++, o += Views) if (_seen[o] != ushort.MaxValue) visible[at[_seen[o]]++] = (uint)i;
        Drawn[v] = (next - v * _room, triangles);
    }

    // ---- Drawing ----------------------------------------------------------------------------------------------------------

    private const VkShaderStageFlags Stages = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit;

    private Push PushFor(int kind, int lod, Matrix4x4 viewProj, bool shadow) => new() { ViewProj = viewProj, FirstRow = _kinds[kind].FirstRow, Joints = _kinds[kind].Joints, Between = shadow ? (lod == 0 ? 1 : 0) : lod < _kinds[kind].BlendBelow ? 1 : 0, /* v0.3.8 (speed back, P4): the in-between level blends as the middle one does */ Glow = new Vector4(_kinds[kind].Source.Glow, _trackRow[kind]), Mask = _maskOf[kind] };

    public void DrawDepth(CommandBuffer commands, Matrix4x4 viewProj, DepthPassKind kind)
    {
        if (kind != DepthPassKind.Shadow || _cascades is null) return; // the camera's depth is DrawVelocityPrepass
        var v = Array.IndexOf(_cascades.ViewProj, viewProj) + 1; if (v < 1 || Drawn[v].Bodies == 0) return;
        Depth(commands, v, viewProj, _shadow, _shadow);
    }

    public void DrawVelocityPrepass(CommandBuffer commands, in FrameInfo frame)
    {
        if (Drawn[0].Bodies > 0) Depth(commands, 0, frame.ViewProj, _velocity, _velocityTwoSided);
        if (_heldKind < 0) return;
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _depthLayout, 0, [_set![0]], []); commands.BindVertexBuffers(0, [_points!.Buffer], [new ByteSize64(0)]); commands.BindIndexBuffer(_indices!.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        Squeeze(commands, frame); var level = _levels[_heldKind][0]; var push = PushFor(_heldKind, 0, _heldViewProj, false); push.Material = new Vector4(HeldBit, 0, 0, 0); var bound = 0;
        foreach (var run in HeldRunsNow())
        {
            var which = run.DoubleSided ? 2 : 1; if (bound != which) { commands.BindPipeline(VkPipelineBindPoint.Graphics, which == 1 ? _velocity : _velocityTwoSided); bound = which; }
            commands.PushConstants(_depthLayout, Stages, ByteSize.Zero, push); commands.DrawIndexed(run.Count, 1, run.First, level.Vertex, (int)_heldAt);
        }
        Unsqueeze(commands, frame);
    }

    // ---- Build 5 (fp W1): the held view ---------------------------------------------------------------------------------

    /// <summary>The breakable parts (bits) that are a man's arms and rifle, or 0 when the kind has none (not a man, or no arms).</summary>
    public static int HeldParts(CrowdKind kind)
    {
        if (!kind.Human || kind.Source.Parts.Count == 0) return 0; var bits = 0;
        for (var p = 0; p < Math.Min(16, kind.PartNames.Length); p++) if (kind.PartNames[p] is "arm_l" or "arm_r" or "rifle") bits |= 1 << p;
        return (bits & ~(1 << Math.Max(0, kind.RifleBit))) != 0 ? bits : 0;
    }

    /// <summary>Whether this kind can be held (its arms alone, or the whole of a first-person model).</summary>
    public bool CanHold(int kind, bool whole) => (uint)kind < (uint)_kinds.Length && (whole || _heldRuns[kind] is not null);

    /// <summary>Draws one body of <paramref name="kind"/> this frame in the held view, after <see cref="Finish"/>: through its own <paramref name="viewProj"/> (the held lens, jittered as the
    /// frame is), its depth squeezed into the nearest sliver from <paramref name="depthLeast"/> to 1 so nothing of the world cuts it. <paramref name="whole"/>: every triangle of its best level
    /// (a first-person model), else the arms and rifle alone. Not seen in the shadows; it moves with the camera.</summary>
    public bool Hold(int kind, bool whole, in Body body, Matrix4x4 viewProj, float depthLeast)
    {
        _heldKind = -1; if (!CanHold(kind, whole) || _count >= _room || _room < 2) return false;
        _heldAt = (uint)(_room - 1); ((Body*)_bodies.Data)[_count] = body; ((uint*)_visible.Data)[_heldAt] = (uint)_count; // view 0's list never reaches its last place: it holds at most count < room
        _bodies.Flush((long)(_count + 1) * sizeof(Body)); _visible.Flush((long)_room * _views * 4);
        _heldKind = kind; _heldWhole = whole; _heldViewProj = viewProj; _heldDepth = Math.Clamp(float.IsFinite(depthLeast) ? depthLeast : 0.995f, 0.5f, 0.9999f); return true;
    }

    /// <summary>The held body's colour (IHeldPass.Draw, inside the scene scope after every opaque pass).</summary>
    public void DrawHeld(CommandBuffer commands, in FrameInfo frame)
    {
        if (_heldKind < 0) return;
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 0, [_frame.Set], []); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 2, [_set![0]], []);
        commands.BindVertexBuffers(0, [_points!.Buffer, _skins!.Buffer], [new ByteSize64(0), new ByteSize64(0)]); commands.BindIndexBuffer(_indices!.Buffer, new ByteSize64(0), VkIndexType.UInt32);
        Squeeze(commands, frame); var level = _levels[_heldKind][0]; var push = PushFor(_heldKind, 0, _heldViewProj, false); var bound = 0;
        foreach (var run in HeldRunsNow())
        {
            var which = run.DoubleSided ? 2 : 1; if (bound != which) { commands.BindPipeline(VkPipelineBindPoint.Graphics, which == 1 ? _colour : _colourTwoSided); bound = which; }
            push.Material = run.Material with { X = run.Material.X + HeldBit }; push.Tint = run.Tint; commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 1, [_materials.MaterialSets[run.Set]], []); commands.PushConstants(_colourLayout, Stages, ByteSize.Zero, push);
            commands.DrawIndexed(run.Count, 1, run.First, level.Vertex, (int)_heldAt);
        }
        Unsqueeze(commands, frame);
    }

    private Run[] HeldRunsNow() => _heldWhole ? _levels[_heldKind][0].Runs : _heldRuns[_heldKind] ?? [];

    private void Squeeze(CommandBuffer commands, in FrameInfo frame) => commands.SetViewport(0, [new VkViewport { Width = frame.ScreenWidth, Height = frame.ScreenHeight, MinDepth = _heldDepth, MaxDepth = 1f }]);
    private static void Unsqueeze(CommandBuffer commands, in FrameInfo frame) => commands.SetViewport(0, [new VkViewport { Width = frame.ScreenWidth, Height = frame.ScreenHeight, MinDepth = 0f, MaxDepth = 1f }]);

    private void Depth(CommandBuffer commands, int v, Matrix4x4 viewProj, VkPipeline one, VkPipeline two)
    {
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _depthLayout, 0, [_set![0]], []); commands.BindVertexBuffers(0, [_points!.Buffer], [new ByteSize64(0)]); commands.BindIndexBuffer(_indices!.Buffer, new ByteSize64(0), VkIndexType.UInt32); var bound = 0;
        for (var key = 0; key < _kinds.Length * MaxLods; key++)
        {
            var many = _many[v, key]; if (many == 0) continue;
            var level = _levels[key / MaxLods][key % MaxLods]; commands.PushConstants(_depthLayout, Stages, ByteSize.Zero, PushFor(key / MaxLods, key % MaxLods, viewProj, v > 0));
            if (v > 0) { Bind(1); commands.DrawIndexed(level.Count, many, level.First, level.Vertex, _first[v, key]); continue; }
            if (level.SingleSided > 0) { Bind(1); commands.DrawIndexed(level.SingleSided, many, level.First, level.Vertex, _first[v, key]); }
            if (level.Count > level.SingleSided) { Bind(2); commands.DrawIndexed(level.Count - level.SingleSided, many, level.First + level.SingleSided, level.Vertex, _first[v, key]); }
        }
        void Bind(int which) { if (bound != which) commands.BindPipeline(VkPipelineBindPoint.Graphics, which == 1 ? one : two); bound = which; }
    }

    public void Draw(CommandBuffer commands, in FrameInfo frame)
    {
        if (Drawn[0].Bodies == 0) return;
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 0, [_frame.Set], []); commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 2, [_set![0]], []);
        commands.BindVertexBuffers(0, [_points!.Buffer, _skins!.Buffer], [new ByteSize64(0), new ByteSize64(0)]); commands.BindIndexBuffer(_indices!.Buffer, new ByteSize64(0), VkIndexType.UInt32); var bound = 0;
        for (var key = 0; key < _kinds.Length * MaxLods; key++)
        {
            var many = _many[0, key]; if (many == 0) continue;
            var level = _levels[key / MaxLods][key % MaxLods]; var push = PushFor(key / MaxLods, key % MaxLods, frame.ViewProj, false);
            foreach (var run in level.Runs)
            {
                var which = run.DoubleSided ? 2 : 1; if (bound != which) { commands.BindPipeline(VkPipelineBindPoint.Graphics, which == 1 ? _colour : _colourTwoSided); bound = which; }
                push.Material = run.Material; push.Tint = run.Tint; commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _colourLayout, 1, [_materials.MaterialSets[run.Set]], []); commands.PushConstants(_colourLayout, Stages, ByteSize.Zero, push);
                commands.DrawIndexed(run.Count, many, run.First, level.Vertex, _first[0, key]);
            }
        }
    }

    public void Dispose()
    {
        foreach (var p in new[] { _shadow, _velocityTwoSided, _velocity, _colourTwoSided, _colour }) if (!p.IsNull()) _gpu.Device.DestroyPipeline(p, null);
        if (!_depthLayout.IsNull()) _gpu.Device.DestroyPipelineLayout(_depthLayout, null);
        if (!_colourLayout.IsNull()) _gpu.Device.DestroyPipelineLayout(_colourLayout, null);
        _rt?.Dispose(); /* RT */ _set?.Dispose(); _liveRows?.Dispose(); _bodies.Dispose(); _visible.Dispose(); _uniform.Dispose(); foreach (var b in new[] { _points, _skins, _indices, _rows, _looks, _paint }) b?.Dispose(); _masks?.Dispose();
    }
}
