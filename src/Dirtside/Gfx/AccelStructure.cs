using System.Runtime.InteropServices;
using Brutal;
using Brutal.Pointers;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

// RT: what ray queries trace against. Ported from SkyRun Gfx/AccelStructure.cs (the sequence proven on this PC's RTX 3060).
// BRUTAL traps kept in mind: Vk structs are made with `new T { }` (that sets sType), scratch addresses are rounded up to
// the device's alignment, and range and geometry structs that a recorded command points at live in native memory.
// New here and NOT yet proven on this PC (no card run in T1): many builds in one submit, rebuild and refit inside the
// frame's command buffer, a TLAS built with fewer instances than it was sized for.

/// <summary>A plain buffer on the card for ray tracing data: written by the processor every frame, or filled on the card.
/// v0.2 (frames): a processor-written one is an UploadBuffer (its own copy in the PC's memory, the changes copied at the submit), so the
/// frame still on the card never reads what the processor writes for the next.</summary>
public sealed unsafe class RtBuffer : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VmaAllocation _allocation;
    private readonly UploadBuffer? _up;

    public VkBuffer Buffer { get; }
    public ulong Size { get; }
    /// <summary>Where the processor writes, or 0 for a buffer that lives on the card only.</summary>
    public nint Mapped { get; }
    /// <summary>Where the card finds it (asked once).</summary>
    public VkDeviceAddress Address { get; }

    private RtBuffer(GpuContext gpu, VkBuffer buffer, VmaAllocation allocation, ulong size, nint mapped, bool addressed, UploadBuffer? up = null)
    {
        _gpu = gpu; Buffer = buffer; _allocation = allocation; Size = size; Mapped = mapped; _up = up;
        if (addressed) Address = gpu.Device.GetBufferDeviceAddress(new VkBufferDeviceAddressInfo { Buffer = buffer });
    }

    public static RtBuffer Create(GpuContext gpu, ulong size, VkBufferUsageFlags usage, bool mapped)
    {
        size = Math.Max(size, 16);
        if (mapped)
        {
            var up = new UploadBuffer(gpu, (long)size, usage);
            return new RtBuffer(gpu, up.Buffer, default, size, (nint)up.Data, (usage & VkBufferUsageFlags.ShaderDeviceAddressBit) != 0, up);
        }
        var how = new VmaAllocationCreateInfo
        {
            Usage = mapped ? VmaMemoryUsage.Auto : VmaMemoryUsage.AutoPreferDevice,
            Flags = mapped ? VmaAllocationCreateFlags.HostAccessRandomBit | VmaAllocationCreateFlags.MappedBit : 0,
        };
        var result = gpu.Allocator.CreateBuffer(new VkBufferCreateInfo { Size = new ByteSize64(size), Usage = usage }, how,
            out VkBuffer buffer, out VmaAllocation allocation, out VmaAllocationInfo info);
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create a {size}-byte ray tracing buffer: {result}");
        return new RtBuffer(gpu, buffer, allocation, size, mapped ? (nint)info.PMappedData : 0, (usage & VkBufferUsageFlags.ShaderDeviceAddressBit) != 0);
    }

    public Span<T> As<T>() where T : unmanaged =>
        Mapped != 0 ? new Span<T>((void*)Mapped, (int)(Size / (ulong)sizeof(T))) : throw new InvalidOperationException("This buffer is not mapped.");

    /// <summary>What the processor wrote in the first <paramref name="bytes"/> reaches the card at the next submit (a processor-written buffer).</summary>
    public void Flush(ulong bytes)
    {
        if (_up is null) throw new InvalidOperationException("This buffer is not written by the processor.");
        _up.Flush((long)Math.Min(bytes, Size));
    }

    /// <summary>v0.2 (frames): goes once the frames that may still use it have finished.</summary>
    public void Dispose()
    {
        if (_up is not null) { _up.Dispose(); return; }
        var (gpu, buffer, allocation) = (_gpu, Buffer, _allocation); _gpu.Later(() => gpu.Allocator.DestroyBuffer(buffer, allocation));
    }
}

/// <summary>One triangle mesh to build a <see cref="Blas"/> from: x, y, z per vertex and three indices per triangle.</summary>
public readonly record struct BlasSource(ReadOnlyMemory<float> Positions, ReadOnlyMemory<uint> Indices, bool AllowUpdate = false);

/// <summary>What Blas and Tlas share: sizing, storage, scratch space and the build command.</summary>
internal static unsafe class AccelBuild
{
    public const VkBufferUsageFlags InputUsage =
        VkBufferUsageFlags.ShaderDeviceAddressBit | VkBufferUsageFlags.AccelerationStructureBuildInputReadOnlyBitKHR;
    public const VkBufferUsageFlags ScratchUsage = VkBufferUsageFlags.StorageBufferBit | VkBufferUsageFlags.ShaderDeviceAddressBit;

    public static VkAccelerationStructureBuildGeometryInfoKHR Info(VkAccelerationStructureTypeKHR type,
        VkBuildAccelerationStructureFlagsKHR flags, VkAccelerationStructureGeometryKHR* geometry) => new()
    {
        Type = type, Flags = flags, Mode = VkBuildAccelerationStructureModeKHR.BuildKHR, GeometryCount = 1, Geometries = geometry,
    };

    public static VkAccelerationStructureBuildSizesInfoKHR Sizes(GpuContext gpu, in VkAccelerationStructureBuildGeometryInfoKHR info, int primitives)
    {
        var sizes = new VkAccelerationStructureBuildSizesInfoKHR();
        gpu.Device.GetAccelerationStructureBuildSizesKHR(VkAccelerationStructureBuildTypeKHR.DeviceKHR, info, [primitives], sizes);
        return sizes;
    }

    public static (VkAccelerationStructureKHR Handle, RtBuffer Storage) Create(GpuContext gpu, VkAccelerationStructureTypeKHR type, ulong size)
    {
        var storage = RtBuffer.Create(gpu, size,
            VkBufferUsageFlags.AccelerationStructureStorageBitKHR | VkBufferUsageFlags.ShaderDeviceAddressBit, mapped: false);
        var handle = gpu.Device.CreateAccelerationStructureKHR(
            new VkAccelerationStructureCreateInfoKHR { Buffer = storage.Buffer, Size = new ByteSize64(size), Type = type }, null);
        return (handle, storage);
    }

    /// <summary>Scratch space of <paramref name="size"/> bytes, with room to round its start up to what the device asks for.</summary>
    public static RtBuffer Scratch(GpuContext gpu, ulong size) => RtBuffer.Create(gpu, size + gpu.ScratchAlignment, ScratchUsage, mapped: false);

    public static ulong Up(ulong value, ulong align) => (value + align - 1) / align * align;

    public static VkDeviceOrHostAddressKHR ScratchAddress(GpuContext gpu, RtBuffer scratch, ulong offset = 0) =>
        new() { DeviceAddress = new VkDeviceAddress(Up(scratch.Address.Value + offset, gpu.ScratchAlignment)) };

    /// <summary>Records one build, then the barrier that lets the next build, and every shader that traces, read the result.</summary>
    public static void Record(CommandBuffer commands, VkAccelerationStructureBuildGeometryInfoKHR info,
        VkAccelerationStructureBuildRangeInfoKHR* range)
    {
        commands.BuildAccelerationStructuresKHR([info], [new Ptr<VkAccelerationStructureBuildRangeInfoKHR>(range)]);
        Barrier(commands);
    }

    public static void Barrier(CommandBuffer commands) =>
        commands.PipelineBarrier(VkPipelineStageFlags.AccelerationStructureBuildBitKHR,
            VkPipelineStageFlags.AccelerationStructureBuildBitKHR | VkPipelineStageFlags.ComputeShaderBit
                | VkPipelineStageFlags.FragmentShaderBit | VkPipelineStageFlags.VertexShaderBit,
            VkDependencyFlags.None,
            [
                new VkMemoryBarrier
                {
                    SrcAccessMask = VkAccessFlags.AccelerationStructureWriteBitKHR,
                    DstAccessMask = VkAccessFlags.AccelerationStructureReadBitKHR | VkAccessFlags.AccelerationStructureWriteBitKHR,
                },
            ], [], []);

    public static T* New<T>() where T : unmanaged => (T*)NativeMemory.AllocZeroed((nuint)sizeof(T));

    public static VkAccelerationStructureGeometryKHR Triangles(VkDeviceAddress vertices, int vertexCount, VkDeviceAddress indices)
    {
        var geometry = new VkAccelerationStructureGeometryKHR { GeometryType = VkGeometryTypeKHR.TrianglesKHR, Flags = VkGeometryFlagsKHR.OpaqueBitKHR };
        geometry.Geometry.Triangles = new VkAccelerationStructureGeometryTrianglesDataKHR
        {
            VertexFormat = VkFormat.R32G32B32SFloat,
            VertexData = new VkDeviceOrHostAddressConstKHR { DeviceAddress = vertices },
            VertexStride = new ByteSize64(12),
            MaxVertex = Math.Max(vertexCount - 1, 0),
            IndexType = VkIndexType.UInt32,
            IndexData = new VkDeviceOrHostAddressConstKHR { DeviceAddress = indices },
        };
        return geometry;
    }

    /// <summary>A mesh that can be built: whole triangles, every index a vertex. Throws with the numbers otherwise. No card needed.</summary>
    public static void Check(ReadOnlySpan<float> positions, ReadOnlySpan<uint> indices)
    {
        if (positions.Length < 9 || positions.Length % 3 != 0 || indices.Length < 3 || indices.Length % 3 != 0)
            throw new ArgumentException($"Not a triangle mesh: {positions.Length} position floats, {indices.Length} indices.");
        var vertexCount = (uint)(positions.Length / 3);
        foreach (var index in indices)
            if (index >= vertexCount)
                throw new ArgumentException($"Triangle index {index} is past the last vertex ({vertexCount - 1}).");
    }
}

/// <summary>
/// A bottom-level structure: one triangle mesh in its own space. Three kinds: built once (<see cref="Build"/>,
/// <see cref="BuildMany"/>); built once and refitted when its points move but its triangles stay
/// (<c>allowUpdate</c>, <see cref="Positions"/>, <see cref="RecordRefit"/>: dug ground); and rebuilt from scratch inside
/// the frame from points the processor writes (<see cref="CreateDynamic"/>, <see cref="RecordRebuild"/>: close-up bodies).
/// </summary>
public sealed unsafe class Blas : IDisposable
{
    private const VkBuildAccelerationStructureFlagsKHR Still = VkBuildAccelerationStructureFlagsKHR.PreferFastTraceBitKHR;
    private const VkBuildAccelerationStructureFlagsKHR Refitted = VkBuildAccelerationStructureFlagsKHR.PreferFastTraceBitKHR | VkBuildAccelerationStructureFlagsKHR.AllowUpdateBitKHR;
    private const VkBuildAccelerationStructureFlagsKHR Rebuilt = VkBuildAccelerationStructureFlagsKHR.PreferFastBuildBitKHR;

    private readonly GpuContext _gpu;
    private readonly RtBuffer _storage;
    // Kept only by the kinds that build again: their points and triangles, scratch space, and the structs a recorded build points at.
    private RtBuffer? _vertices, _indices, _scratch;
    private VkAccelerationStructureGeometryKHR* _geometry;
    private VkAccelerationStructureBuildRangeInfoKHR* _range;
    private readonly VkBuildAccelerationStructureFlagsKHR _flags;
    private readonly int _maxVertices, _maxTriangles;

    public VkAccelerationStructureKHR Handle { get; }
    /// <summary>What a TLAS instance refers to.</summary>
    public VkDeviceAddress Address { get; }
    /// <summary>Triangles in it now (0 for a dynamic one that has not been built yet: it must not be placed in a scene).</summary>
    public int TriangleCount { get; private set; }
    public int VertexCount { get; private set; }
    public bool CanRefit => (_flags & VkBuildAccelerationStructureFlagsKHR.AllowUpdateBitKHR) != 0;
    public bool CanRebuild => _flags == Rebuilt;

    /// <summary>The points of a refitted or dynamic mesh (x, y, z each), for the processor to write before <see cref="RecordRefit"/> or <see cref="RecordRebuild"/>.</summary>
    public Span<float> Positions => _vertices is { } v ? v.As<float>()[..(_maxVertices * 3)] : throw new InvalidOperationException("This mesh was built once; its points are gone.");
    /// <summary>The triangles of a dynamic mesh.</summary>
    public Span<uint> Indices => _indices is { } i && CanRebuild ? i.As<uint>()[..(_maxTriangles * 3)] : throw new InvalidOperationException("Only a dynamic mesh has triangles to write.");

    private Blas(GpuContext gpu, VkAccelerationStructureKHR handle, RtBuffer storage, VkBuildAccelerationStructureFlagsKHR flags, int vertices, int triangles)
    {
        _gpu = gpu; Handle = handle; _storage = storage; _flags = flags; _maxVertices = VertexCount = vertices; _maxTriangles = TriangleCount = triangles;
        Address = gpu.Device.GetAccelerationStructureDeviceAddressKHR(new VkAccelerationStructureDeviceAddressInfoKHR { AccelerationStructure = handle });
    }

    /// <summary>Builds one mesh and waits for the card. For many meshes use <see cref="BuildMany"/>.</summary>
    public static Blas Build(GpuContext gpu, ReadOnlySpan<float> positions, ReadOnlySpan<uint> indices, bool allowUpdate = false) =>
        BuildMany(gpu, [new BlasSource(positions.ToArray(), indices.ToArray(), allowUpdate)])[0];

    /// <summary>Builds every mesh in ONE submit (load time) and waits for the card. The result is in the order given.</summary>
    public static Blas[] BuildMany(GpuContext gpu, IReadOnlyList<BlasSource> sources)
    {
        var made = new Blas[sources.Count];
        if (made.Length == 0) return made;
        ulong vertexBytes = 0, indexBytes = 0;
        foreach (var s in sources)
        {
            AccelBuild.Check(s.Positions.Span, s.Indices.Span);
            if (!s.AllowUpdate) { vertexBytes += (ulong)s.Positions.Length * 4; indexBytes += (ulong)s.Indices.Length * 4; }
        }
        // Meshes built once share two mapped buffers that go when the build is done; a refitted mesh keeps its own.
        RtBuffer? sharedV = vertexBytes > 0 ? RtBuffer.Create(gpu, vertexBytes, AccelBuild.InputUsage, mapped: true) : null;
        RtBuffer? sharedI = indexBytes > 0 ? RtBuffer.Create(gpu, indexBytes, AccelBuild.InputUsage, mapped: true) : null;
        var geometries = (VkAccelerationStructureGeometryKHR*)NativeMemory.AllocZeroed((nuint)made.Length, (nuint)sizeof(VkAccelerationStructureGeometryKHR));
        var ranges = (VkAccelerationStructureBuildRangeInfoKHR*)NativeMemory.AllocZeroed((nuint)made.Length, (nuint)sizeof(VkAccelerationStructureBuildRangeInfoKHR));
        var infos = new VkAccelerationStructureBuildGeometryInfoKHR[made.Length];
        var scratchSizes = new ulong[made.Length];
        RtBuffer? scratch = null; var handed = false;
        void Free() { NativeMemory.Free(geometries); NativeMemory.Free(ranges); scratch?.Dispose(); sharedV?.Dispose(); sharedI?.Dispose(); }
        try
        {
            ulong atV = 0, atI = 0, most = 0, all = 0;
            for (var n = 0; n < made.Length; n++)
            {
                var s = sources[n]; int vertices = s.Positions.Length / 3, triangles = s.Indices.Length / 3;
                var flags = s.AllowUpdate ? Refitted : Still;
                RtBuffer? ownV = null, ownI = null; VkDeviceAddress addressV, addressI;
                if (s.AllowUpdate)
                {
                    ownV = RtBuffer.Create(gpu, (ulong)s.Positions.Length * 4, AccelBuild.InputUsage, mapped: true); s.Positions.Span.CopyTo(ownV.As<float>()); ownV.Flush(ownV.Size);
                    ownI = RtBuffer.Create(gpu, (ulong)s.Indices.Length * 4, AccelBuild.InputUsage, mapped: true); s.Indices.Span.CopyTo(ownI.As<uint>()); ownI.Flush(ownI.Size);
                    (addressV, addressI) = (ownV.Address, ownI.Address);
                }
                else
                {
                    s.Positions.Span.CopyTo(sharedV!.As<float>()[(int)(atV / 4)..]); s.Indices.Span.CopyTo(sharedI!.As<uint>()[(int)(atI / 4)..]);
                    addressV = new VkDeviceAddress(sharedV.Address.Value + atV); addressI = new VkDeviceAddress(sharedI.Address.Value + atI);
                    atV += (ulong)s.Positions.Length * 4; atI += (ulong)s.Indices.Length * 4;
                }
                geometries[n] = AccelBuild.Triangles(addressV, vertices, addressI);
                ranges[n].PrimitiveCount = triangles;
                var info = AccelBuild.Info(VkAccelerationStructureTypeKHR.BottomLevelKHR, flags, &geometries[n]);
                var sizes = AccelBuild.Sizes(gpu, info, triangles);
                var (handle, storage) = AccelBuild.Create(gpu, VkAccelerationStructureTypeKHR.BottomLevelKHR, sizes.AccelerationStructureSize.Value);
                info.DstAccelerationStructure = handle; infos[n] = info;
                scratchSizes[n] = AccelBuild.Up(sizes.BuildScratchSize.Value, gpu.ScratchAlignment); most = Math.Max(most, scratchSizes[n]); all += scratchSizes[n];
                var blas = made[n] = new Blas(gpu, handle, storage, flags, vertices, triangles);
                if (s.AllowUpdate)
                {
                    // A refit reads the old tree and the moved points; its scratch need is its own number.
                    blas._vertices = ownV; blas._indices = ownI; blas._scratch = AccelBuild.Scratch(gpu, Math.Max(sizes.UpdateScratchSize.Value, 16));
                    blas._geometry = AccelBuild.New<VkAccelerationStructureGeometryKHR>(); *blas._geometry = geometries[n];
                    blas._range = AccelBuild.New<VkAccelerationStructureBuildRangeInfoKHR>(); blas._range->PrimitiveCount = triangles;
                }
            }

            sharedV?.Flush(sharedV.Size); sharedI?.Flush(sharedI.Size);
            // Builds in one command may run side by side, so each needs scratch of its own. One block of at most ScratchBlock bytes
            // is shared by as many as fit; the barrier between commands lets the next lot use it again.
            // v0.3.11 (card): no more than they need together: one small mesh first seen in a war took 32 MB of the card's memory and gave it back.
            var block = Math.Max(most, Math.Min(all, ScratchBlock)); scratch = AccelBuild.Scratch(gpu, block);
            var (keptScratch, keptInfos) = (scratch, infos);
            handed = true; // from here on Free is called for us, whatever happens
            // v0.3.11 (card): in the middle of a war the build goes with the next frame, before anything traces (GpuContext.Soon); loading waits, as before.
            gpu.Soon((long)(vertexBytes + indexBytes + block), commands =>
            {
                var first = 0;
                while (first < keptInfos.Length)
                {
                    ulong used = 0; var count = 0;
                    while (first + count < keptInfos.Length && used + scratchSizes[first + count] <= block)
                    {
                        keptInfos[first + count].ScratchData = AccelBuild.ScratchAddress(gpu, keptScratch, used);
                        used += scratchSizes[first + count]; count++;
                    }
                    var pointers = new Ptr<VkAccelerationStructureBuildRangeInfoKHR>[count];
                    for (var k = 0; k < count; k++) pointers[k] = new Ptr<VkAccelerationStructureBuildRangeInfoKHR>(ranges + first + k);
                    commands.BuildAccelerationStructuresKHR(keptInfos.AsSpan(first, count), pointers);
                    AccelBuild.Barrier(commands);
                    first += count;
                }
            }, Free);
            return made;
        }
        catch
        {
            foreach (var b in made) b?.Dispose();
            throw;
        }
        finally
        {
            if (!handed) Free();
        }
    }

    /// <summary>Scratch space shared by the builds of one command in <see cref="BuildMany"/> (bytes).</summary>
    public const ulong ScratchBlock = 32UL << 20;

    /// <summary>
    /// An empty mesh with room for <paramref name="maxVertices"/> points and <paramref name="maxTriangles"/> triangles, which
    /// the processor writes (<see cref="Positions"/>, <see cref="Indices"/>) and <see cref="RecordRebuild"/> builds inside the frame.
    /// Allocates here, once; nothing per frame.
    /// </summary>
    public static Blas CreateDynamic(GpuContext gpu, int maxVertices, int maxTriangles)
    {
        if (maxVertices < 3 || maxTriangles < 1) throw new ArgumentException($"A dynamic mesh needs room: {maxVertices} points, {maxTriangles} triangles.");
        var vertices = RtBuffer.Create(gpu, (ulong)maxVertices * 12, AccelBuild.InputUsage, mapped: true);
        var indices = RtBuffer.Create(gpu, (ulong)maxTriangles * 12, AccelBuild.InputUsage, mapped: true);
        var geometry = AccelBuild.New<VkAccelerationStructureGeometryKHR>(); *geometry = AccelBuild.Triangles(vertices.Address, maxVertices, indices.Address);
        var sizes = AccelBuild.Sizes(gpu, AccelBuild.Info(VkAccelerationStructureTypeKHR.BottomLevelKHR, Rebuilt, geometry), maxTriangles);
        var (handle, storage) = AccelBuild.Create(gpu, VkAccelerationStructureTypeKHR.BottomLevelKHR, sizes.AccelerationStructureSize.Value);
        var blas = new Blas(gpu, handle, storage, Rebuilt, maxVertices, maxTriangles) { TriangleCount = 0, VertexCount = 0 };
        blas._vertices = vertices; blas._indices = indices; blas._geometry = geometry;
        blas._scratch = AccelBuild.Scratch(gpu, sizes.BuildScratchSize.Value);
        blas._range = AccelBuild.New<VkAccelerationStructureBuildRangeInfoKHR>();
        return blas;
    }

    /// <summary>Builds a dynamic mesh afresh from the first <paramref name="vertexCount"/> points and <paramref name="triangleCount"/>
    /// triangles written. Inside the frame's command buffer, before the scene's own build. Allocates nothing.</summary>
    public void RecordRebuild(CommandBuffer commands, int vertexCount, int triangleCount)
    {
        if (!CanRebuild) throw new InvalidOperationException("Only a dynamic mesh is rebuilt.");
        if (vertexCount < 3 || vertexCount > _maxVertices || triangleCount < 1 || triangleCount > _maxTriangles)
            throw new ArgumentException($"A rebuild of {vertexCount} points and {triangleCount} triangles does not fit {_maxVertices} and {_maxTriangles}.");
        _geometry->Geometry.Triangles.MaxVertex = vertexCount - 1; _range->PrimitiveCount = triangleCount;
        _vertices!.Flush((ulong)vertexCount * 12); _indices!.Flush((ulong)triangleCount * 12);
        var info = AccelBuild.Info(VkAccelerationStructureTypeKHR.BottomLevelKHR, _flags, _geometry);
        info.DstAccelerationStructure = Handle; info.ScratchData = AccelBuild.ScratchAddress(_gpu, _scratch!);
        AccelBuild.Record(commands, info, _range);
        (VertexCount, TriangleCount) = (vertexCount, triangleCount);
    }

    /// <summary>Fits the tree to points that moved (same triangles). Inside the frame's command buffer. Allocates nothing.</summary>
    public void RecordRefit(CommandBuffer commands)
    {
        if (!CanRefit) throw new InvalidOperationException("This mesh was not built to be refitted.");
        var info = AccelBuild.Info(VkAccelerationStructureTypeKHR.BottomLevelKHR, _flags, _geometry);
        info.Mode = VkBuildAccelerationStructureModeKHR.UpdateKHR; _vertices!.Flush(_vertices.Size);
        info.SrcAccelerationStructure = Handle; info.DstAccelerationStructure = Handle; info.ScratchData = AccelBuild.ScratchAddress(_gpu, _scratch!);
        AccelBuild.Record(commands, info, _range);
    }

    public void Dispose()
    {
        _gpu.FinishSoon(); // v0.3.11 (card): its own build may still be waiting
        var (gpu, handle) = (_gpu, Handle); _gpu.Later(() => gpu.Device.DestroyAccelerationStructureKHR(handle, null)); // v0.2 (frames): a frame on the card may still trace it
        if (_geometry != null) NativeMemory.Free(_geometry);
        if (_range != null) NativeMemory.Free(_range);
        _geometry = null; _range = null;
        _vertices?.Dispose(); _indices?.Dispose(); _scratch?.Dispose();
        _storage.Dispose();
    }
}

/// <summary>A top-level structure: placed copies of bottom-level meshes, rebuilt every frame from the instances the
/// processor wrote. Sized once for <see cref="Capacity"/>; nothing is allocated after that.</summary>
public sealed unsafe class Tlas : IDisposable
{
    private const VkBuildAccelerationStructureFlagsKHR Flags = VkBuildAccelerationStructureFlagsKHR.PreferFastBuildBitKHR; // rebuilt every frame

    private readonly GpuContext _gpu;
    private readonly RtBuffer _storage, _scratch, _instances;
    private readonly VkAccelerationStructureGeometryKHR* _geometry;
    private readonly VkAccelerationStructureBuildRangeInfoKHR* _range;

    public VkAccelerationStructureKHR Handle { get; }
    /// <summary>The most instances a frame may hold.</summary>
    public int Capacity { get; }
    /// <summary>Where the processor writes this frame's instances (64 bytes each, <see cref="Capacity"/> of them).</summary>
    public VkAccelerationStructureInstanceKHR* Instances => (VkAccelerationStructureInstanceKHR*)_instances.Mapped;

    public Tlas(GpuContext gpu, int capacity = 32768)
    {
        if (sizeof(VkAccelerationStructureInstanceKHR) != 64) throw new InvalidOperationException($"An instance is {sizeof(VkAccelerationStructureInstanceKHR)} bytes, not 64.");
        _gpu = gpu; Capacity = capacity;
        _instances = RtBuffer.Create(gpu, (ulong)capacity * 64, AccelBuild.InputUsage, mapped: true);
        _geometry = AccelBuild.New<VkAccelerationStructureGeometryKHR>();
        *_geometry = new VkAccelerationStructureGeometryKHR { GeometryType = VkGeometryTypeKHR.InstancesKHR, Flags = VkGeometryFlagsKHR.OpaqueBitKHR };
        _geometry->Geometry.Instances = new VkAccelerationStructureGeometryInstancesDataKHR { Data = new VkDeviceOrHostAddressConstKHR { DeviceAddress = _instances.Address } };
        var sizes = AccelBuild.Sizes(gpu, AccelBuild.Info(VkAccelerationStructureTypeKHR.TopLevelKHR, Flags, _geometry), capacity);
        (Handle, _storage) = AccelBuild.Create(gpu, VkAccelerationStructureTypeKHR.TopLevelKHR, sizes.AccelerationStructureSize.Value);
        _scratch = AccelBuild.Scratch(gpu, sizes.BuildScratchSize.Value);
        _range = AccelBuild.New<VkAccelerationStructureBuildRangeInfoKHR>();
    }

    /// <summary>Records the build from the first <paramref name="liveCount"/> instances written (none is allowed: every ray then misses).
    /// Before any pass that traces. v0.2 (frames): the instances are the processor's copy, sent at the submit (UploadBuffer), so the next frame may
    /// write them while this one is on the card; the submit's first barrier keeps this build from starting before the last frame's traces are done.</summary>
    public void Record(CommandBuffer commands, int liveCount)
    {
        _range->PrimitiveCount = Math.Clamp(liveCount, 0, Capacity); _instances.Flush((ulong)_range->PrimitiveCount * 64);
        var info = AccelBuild.Info(VkAccelerationStructureTypeKHR.TopLevelKHR, Flags, _geometry);
        info.DstAccelerationStructure = Handle; info.ScratchData = AccelBuild.ScratchAddress(_gpu, _scratch);
        AccelBuild.Record(commands, info, _range);
    }

    public void Dispose()
    {
        var (gpu, handle) = (_gpu, Handle); _gpu.Later(() => gpu.Device.DestroyAccelerationStructureKHR(handle, null)); // v0.2 (frames)
        NativeMemory.Free(_geometry); NativeMemory.Free(_range);
        _instances.Dispose(); _scratch.Dispose(); _storage.Dispose();
    }
}
