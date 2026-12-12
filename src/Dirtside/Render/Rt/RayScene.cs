using System.Numerics;
using System.Runtime.InteropServices;
using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Dirtside.Gfx;

namespace Dirtside.Render.Rt;

/// <summary>
/// RT: the numbers that set what ray tracing costs (docs/rt/PLAN.md, "What scales down"). Numbers only: there is no
/// switch back to the old picture. The shaders read them as <c>rt.*</c> (shaders/rt.glsl, set 0 binding 9).
/// </summary>
public sealed record RayBudget
{
    /// <summary>Metres a sun shadow ray goes, and the distance across the ground from where the camera looks past which it tests only still things.</summary>
    public float SunDistance { get; init; } = 600f;
    public float SunStillBeyond { get; init; } = 150f;
    public float AoDistance { get; init; } = 2f;
    public float GiDistance { get; init; } = 40f;
    public int AoRays { get; init; } = 1;
    /// <summary>1 = a bounce ray for every half-res pixel, 2 = every other one (checkerboard).</summary>
    public int GiEvery { get; init; } = 1;
    /// <summary>Shadowed lights per pixel, and how far bolt lights still cast (m).</summary>
    public int LightShadows { get; init; } = 2;
    public float BoltShadowRange { get; init; } = 25f;
    /// <summary>A ray starts this far off its surface, plus so much per metre from the camera.</summary>
    public float Bias { get; init; } = 0.03f;
    public float BiasPerMetre { get; init; } = 0.0015f;
    /// <summary>How much of the ambient light is the traced bounce (the rest the old two-colour sky).</summary>
    public float BounceShare { get; init; } = 1f;
    /// <summary>v0.3.8 (air, G24): frames between a fog cell's sun rays (1 = every frame; 2 = every other frame, as a chessboard over the cells that swaps
    /// each frame, the frames between keeping the cell's last light). fog_inject.comp reads it as rt.biases.w. Read live, so the setting takes effect: the war's own
    /// look.air.fogEvery as the last frame used it (LookSlots.AirNow), the game's planet.json before the first frame.</summary>
    public int FogEvery => Math.Clamp(LookSlots.AirNow?.FogEvery ?? Dirtside.Sim.Battle.BattleData.GameLook.Air.FogEvery, 1, 8);
    /// <summary>Triangles of close-up bodies skinned and rebuilt each frame.</summary>
    public int HeroTriangles { get; init; } = 60_000;
    /// <summary>Metres across the ground from where the camera looks within which crowd bodies off screen still cast.</summary>
    public float CrowdRange { get; init; } = 120f;
    /// <summary>Metres from the camera within which still things (buildings, trees, rocks, boxes) are in the scene: as far as the traced ground reaches.</summary>
    public float StillRange { get; init; } = 1500f;
    /// <summary>Points of ground the processor may measure in a frame for the traced ground (six of the finest squares).</summary>
    public int GroundPoints { get; init; } = 6600;
}

/// <summary>RT: the block the shaders read (set 0 binding 9): 4 x vec4, 64 bytes. rt.glsl declares the same.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct RtUniforms
{
    /// <summary>x sun ray m, y AO ray m, z bounce ray m, w past this from the camera the sun ray tests still things only.</summary>
    public Vector4 Distances;
    /// <summary>x AO rays, y bounce every n-th pixel, z shadowed lights per pixel, w bolt light shadow range m.</summary>
    public Vector4 Counts;
    /// <summary>x ray start bias m, y more per metre from the camera, z share of the traced bounce in ambient, w frames between a fog cell's sun rays (look.air.fogEvery).</summary>
    public Vector4 Biases;
    /// <summary>x frame number, y instances in the scene this frame, zw where the camera looks on the ground (picture x, z): the traced ground is finest round it.</summary>
    public Vector4 Frame;

    /// <param name="wide">v0.3.8 (speed, G04): a wide view (RayScene.Wide): the bounce goes on every other pixel at least, whatever the budget says. Applied here, where the
    /// numbers go to the card, so the film's RayGovernor (which sets the budget after every frame) and the zoom never undo each other.</param>
    public static RtUniforms From(RayBudget b, int frame, int instances, Vector2 focus = default, bool wide = false) => new()
    {
        Distances = new Vector4(b.SunDistance, b.AoDistance, b.GiDistance, b.SunStillBeyond),
        Counts = new Vector4(b.AoRays, Math.Max(b.GiEvery, wide ? 2 : 1), b.LightShadows, b.BoltShadowRange),
        Biases = new Vector4(b.Bias, b.BiasPerMetre, b.BounceShare, b.FogEvery),
        Frame = new Vector4(frame, instances, focus.X, focus.Y),
    };
}

/// <summary>RT: one placed mesh, as Vulkan reads it (VkAccelerationStructureInstanceKHR, 64 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 64)]
public unsafe struct RtInstance
{
    /// <summary>Three rows of a column-vector matrix: the transpose of the Numerics layout.</summary>
    public fixed float Transform[12];
    /// <summary>Low 24 bits the custom index a hit reports, high 8 the mask.</summary>
    public uint CustomAndMask;
    /// <summary>Low 24 bits unused here, high 8 the flags.</summary>
    public uint OffsetAndFlags;
    public ulong Blas;

    private const uint FacingCullDisable = 1; // VK_GEOMETRY_INSTANCE_TRIANGLE_FACING_CULL_DISABLE_BIT_KHR

    /// <summary><paramref name="world"/> takes mesh space to picture space (System.Numerics: row vectors, translation in the fourth row).</summary>
    public static RtInstance Make(ulong blasAddress, in Matrix4x4 world, uint mask, int custom)
    {
        var i = new RtInstance { CustomAndMask = (uint)custom & 0xFFFFFF | (mask & 0xFF) << 24, OffsetAndFlags = FacingCullDisable << 24, Blas = blasAddress };
        i.Transform[0] = world.M11; i.Transform[1] = world.M21; i.Transform[2] = world.M31; i.Transform[3] = world.M41;
        i.Transform[4] = world.M12; i.Transform[5] = world.M22; i.Transform[6] = world.M32; i.Transform[7] = world.M42;
        i.Transform[8] = world.M13; i.Transform[9] = world.M23; i.Transform[10] = world.M33; i.Transform[11] = world.M43;
        return i;
    }

    /// <summary>The same for a mesh that is only sized along its own axes, turned about the upright one and put down: what places and boxes are
    /// (place_common.glsl yawMatrix, box_common.glsl turned). No matrix is multiplied.</summary>
    public static RtInstance MakeYaw(ulong blasAddress, Vector3 at, float yaw, Vector3 size, uint mask, int custom)
    {
        var (s, c) = MathF.SinCos(yaw);
        var i = new RtInstance { CustomAndMask = (uint)custom & 0xFFFFFF | (mask & 0xFF) << 24, OffsetAndFlags = FacingCullDisable << 24, Blas = blasAddress };
        i.Transform[0] = c * size.X; i.Transform[1] = 0; i.Transform[2] = s * size.Z; i.Transform[3] = at.X;
        i.Transform[4] = 0; i.Transform[5] = size.Y; i.Transform[6] = 0; i.Transform[7] = at.Y;
        i.Transform[8] = -s * size.X; i.Transform[9] = 0; i.Transform[10] = c * size.Z; i.Transform[11] = at.Z;
        return i;
    }

    /// <summary>Where this instance puts a point of its mesh (for the checks).</summary>
    public readonly Vector3 Place(Vector3 p) => new(
        Transform[0] * p.X + Transform[1] * p.Y + Transform[2] * p.Z + Transform[3],
        Transform[4] * p.X + Transform[5] * p.Y + Transform[6] * p.Z + Transform[7],
        Transform[8] * p.X + Transform[9] * p.Y + Transform[10] * p.Z + Transform[11]);

    public readonly int Custom => (int)(CustomAndMask & 0xFFFFFF);
    public readonly uint Mask => CustomAndMask >> 24;
}

/// <summary>RT: a pass that puts what it draws into the scene rays trace against. <see cref="FrameRenderer"/> asks every shadow caster that is one,
/// each frame, after the passes' Prepare (so a pass that casts no shadow, or is not on the casters' list, is not in the scene either).</summary>
public interface IRayCaster
{
    void AddRays(RayScene scene, in FrameInfo frame);
}

/// <summary>
/// RT: everything rays can hit this frame. Parts add their meshes between <see cref="Begin"/> and <see cref="Record"/>;
/// Record builds the queued meshes, then the scene tree, first thing in the frame's command buffer. The tree is set 0
/// binding 7 of the lighting set, so any shader that includes lighting.glsl can trace (shaders/rt.glsl).
/// Each instance has a flat colour and glow in a table by its custom index (binding 10), because a bounce hit knows nothing else.
/// Allocates nothing after it is made.
/// </summary>
public sealed unsafe class RayScene : IDisposable
{
    // Instance mask bits (rt.glsl has the same).
    public const uint Static = 1, Rigid = 2, Proxy = 4, Hero = 8, CutAway = 16;
    public const int Capacity = 32768;
    private const int MaxQueued = 2048; // every square of the traced ground may be fitted again in one frame (a cut)

    private readonly GpuContext _gpu;
    private readonly Tlas _tlas;
    private readonly RtBuffer _colours, _uniforms;
    private readonly GpuImage _noBounce;
    private readonly Blas[] _builds = new Blas[MaxQueued], _refits = new Blas[MaxQueued];
    private readonly (int Vertices, int Triangles)[] _buildSizes = new (int, int)[MaxQueued];
    private int _count, _buildCount, _refitCount, _frame, _dropped;

    public RayBudget Budget { get; set; } = new();
    /// <summary>v0.3.8 (speed, G04): the view is wider than planet.json look.frames.bounceWideFrom (set by FrameRenderer each frame): the bounce light on every other pixel.</summary>
    public bool Wide { get; set; }
    /// <summary>Where the camera looks on the ground (picture x, z); the traced ground sets it (RtGround) and the shaders read it as rt.frame.zw.</summary>
    public Vector2 Focus { get; set; }
    private RtShapes? _shapes;
    /// <summary>The plain shapes every pass shares (a box, a lump of rock). Made when first asked for.</summary>
    public RtShapes Shapes => _shapes ??= new RtShapes(_gpu);
    /// <summary>The camera this frame (picture place): what ranges are measured from.</summary>
    public Vector3 Origin { get; private set; }
    /// <summary>Instances in this frame's scene.</summary>
    public int Count => Math.Min(Volatile.Read(ref _count), Capacity);
    /// <summary>Instances that did not fit this frame (the scene is full at <see cref="Capacity"/>).</summary>
    public int Dropped => Volatile.Read(ref _dropped);
    public VkAccelerationStructureKHR Handle => _tlas.Handle;
    public VkBuffer UniformBuffer => _uniforms.Buffer;
    public VkBuffer ColourBuffer => _colours.Buffer;
    public static ulong UniformBytes => (ulong)sizeof(RtUniforms);
    public static ulong ColourBytes => (ulong)Capacity * 16;
    /// <summary>A black picture that stands where the traced bounce light will be (binding 8) until that pass exists.</summary>
    public GpuImage NoBounce => _noBounce;

    // ---- T5: what a bounce ray learns of the thing it finds: one flat colour and how strongly it burns (shaders/rt.glsl rtInstances, rt_ambient.comp ambBounce).

    /// <summary>The colour light bounces off the land with: the look's own ground bounce (planet.json look "bounce", what the old two-colour sky
    /// used for the light from below). <see cref="FrameRenderer"/> sets it each frame; the traced ground reads it.</summary>
    public Vector3 Ground { get; set; } = RtGround.Colour;
    /// <summary>What a place's fires (PlaceInstance.Light.Y, 0 to 1) give off as seen from afar, the whole building taken as one flat thing:
    /// place.frag lights its fire parts 7 times their colour, and they are about a tenth of a building.</summary>
    public const float PlaceFire = 0.7f;
    /// <summary>A box's own light as box.frag draws it: 9 times its colour for each unit of Box.Half.W.</summary>
    public const float BoxLight = 9f;

    /// <summary>A table entry: the thing's flat colour (0 to 1) and its glow (0 or more; what burns gives off the fire's colour times this).</summary>
    public static Vector4 Pack(Vector3 albedo, float glow = 0) =>
        new(Vector3.Clamp(albedo, Vector3.Zero, Vector3.One), float.IsFinite(glow) ? MathF.Max(glow, 0f) : 0f);

    /// <summary>The land's entry: its colour, and a glow below 0, which tells the shader that this faces up (the only thing a hit knows the lie of).</summary>
    public static Vector4 PackGround(Vector3 albedo) => new(Vector3.Clamp(albedo, Vector3.Zero, Vector3.One), -1f);

    /// <summary>A glowing box's entry: its light is drawn in its own colour, the bounce gives it off in the fire's, so the glow is as bright as the box's own.</summary>
    public static Vector4 PackBox(Vector3 colour, float light) =>
        Pack(colour, BoxLight * light * Vector3.Dot(Vector3.Clamp(colour, Vector3.Zero, Vector3.One), new Vector3(0.3f, 0.6f, 0.1f)));

    public RayScene(GpuContext gpu)
    {
        _gpu = gpu;
        _tlas = new Tlas(gpu, Capacity);
        _colours = RtBuffer.Create(gpu, ColourBytes, VkBufferUsageFlags.StorageBufferBit, mapped: true);
        _uniforms = RtBuffer.Create(gpu, UniformBytes, VkBufferUsageFlags.UniformBufferBit, mapped: true);
        _uniforms.As<RtUniforms>()[0] = RtUniforms.From(Budget, 0, 0); _uniforms.Flush(UniformBytes);
        _noBounce = new GpuImage(gpu, 1, 1, VkFormat.R16G16B16A16SFloat, VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit);
        var (tlas, black) = (_tlas, _noBounce);
        // An empty scene from the start, so the binding always holds a built tree.
        gpu.SubmitAndWait(commands =>
        {
            tlas.Record(commands, 0);
            black.Transition(commands, VkImageLayout.TransferDstOptimal, VkPipelineStageFlags.TopOfPipeBit, VkPipelineStageFlags.TransferBit,
                VkAccessFlags.None, VkAccessFlags.TransferWriteBit);
            var clear = new VkClearColorValue { Float32 = new Brutal.Numerics.float4(0f, 0f, 0f, 0f) };
            commands.ClearColorImage(black.Image, VkImageLayout.TransferDstOptimal, &clear,
                [new VkImageSubresourceRange { AspectMask = VkImageAspectFlags.ColorBit, LevelCount = 1, LayerCount = 1 }]);
            black.Transition(commands, VkImageLayout.ShaderReadOnlyOptimal, VkPipelineStageFlags.TransferBit,
                VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.ComputeShaderBit, VkAccessFlags.TransferWriteBit, VkAccessFlags.ShaderReadBit);
        });
    }

    /// <summary>Starts a frame's scene empty. Before any part adds to it.</summary>
    public void Begin(Vector3 origin)
    {
        Origin = origin; _count = 0; _dropped = 0; _buildCount = 0; _refitCount = 0;
    }

    /// <summary>Places one mesh. Returns its custom index (what a hit reports), or -1 when the scene is full or the mesh is not built.</summary>
    public int Add(Blas blas, in Matrix4x4 world, uint mask, Vector3 albedo, float glow = 0)
    {
        if (blas.TriangleCount == 0) return -1;
        var slot = Reserve(1, out var first);
        if (slot.IsEmpty) return -1;
        slot[0] = RtInstance.Make(blas.Address.Value, world, mask, first);
        Colours(first, 1)[0] = Pack(albedo, glow);
        return first;
    }

    /// <summary>Room for <paramref name="count"/> instances in a row, for a part that fills many (from several threads if it likes:
    /// each call gets its own stretch). Empty when they do not all fit. The custom index of slot i should be <paramref name="first"/> + i.</summary>
    public Span<RtInstance> Reserve(int count, out int first)
    {
        first = Interlocked.Add(ref _count, count) - count;
        if (count <= 0 || first + count > Capacity)
        {
            if (count > 0) { Interlocked.Add(ref _count, -count); Interlocked.Add(ref _dropped, count); }
            first = -1; return default;
        }
        return new Span<RtInstance>((RtInstance*)_tlas.Instances + first, count);
    }

    /// <summary>Colour (rgb) and glow (a) of the instances from custom index <paramref name="first"/>.</summary>
    public Span<Vector4> Colours(int first, int count) => _colours.As<Vector4>().Slice(first, count);

    /// <summary>A dynamic mesh whose points were written this frame: built before the scene's tree.</summary>
    public void QueueBuild(Blas blas, int vertexCount, int triangleCount)
    {
        if (_buildCount >= MaxQueued) throw new InvalidOperationException($"More than {MaxQueued} mesh builds in a frame.");
        _buildSizes[_buildCount] = (vertexCount, triangleCount); _builds[_buildCount++] = blas;
    }

    /// <summary>A refitted mesh whose points moved this frame.</summary>
    public void QueueRefit(Blas blas)
    {
        if (_refitCount >= MaxQueued) throw new InvalidOperationException($"More than {MaxQueued} mesh refits in a frame.");
        _refits[_refitCount++] = blas;
    }

    /// <summary>First thing in the frame's command buffer: the queued meshes, then the scene's tree.</summary>
    public void Record(CommandBuffer commands)
    {
        for (var i = 0; i < _buildCount; i++) { _builds[i].RecordRebuild(commands, _buildSizes[i].Vertices, _buildSizes[i].Triangles); _builds[i] = null!; }
        for (var i = 0; i < _refitCount; i++) { _refits[i].RecordRefit(commands); _refits[i] = null!; }
        _buildCount = 0; _refitCount = 0;
        var count = Count;
        _uniforms.As<RtUniforms>()[0] = RtUniforms.From(Budget, _frame++, count, Focus, Wide);
        _uniforms.Flush(UniformBytes); _colours.Flush((ulong)count * 16);
        _tlas.Record(commands, count);
    }

    /// <summary>Whether a thing of this radius at this picture place is near enough to be in the scene.</summary>
    public bool InRange(Vector3 at, float radius) => Vector3.DistanceSquared(at, Origin) < (Budget.StillRange + radius) * (Budget.StillRange + radius);

    public void Dispose()
    {
        _shapes?.Dispose(); _noBounce?.Dispose(); _uniforms?.Dispose(); _colours?.Dispose(); _tlas?.Dispose();
    }
}
