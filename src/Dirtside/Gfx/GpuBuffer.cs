using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Dirtside.Gfx;

/// <summary>A buffer in GPU memory, filled once through a staging copy (vertex and index data).</summary>
public sealed unsafe class GpuBuffer : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VmaAllocation _allocation;

    public VkBuffer Buffer { get; }
    public ByteSize Size { get; }

    private GpuBuffer(GpuContext gpu, VkBuffer buffer, VmaAllocation allocation, ByteSize size)
    {
        _gpu = gpu;
        Buffer = buffer;
        _allocation = allocation;
        Size = size;
    }

    /// <summary>
    /// Creates a device-local buffer holding <paramref name="data"/>. Vertex input and index reads submitted after this returns see it
    /// (v0.3.11: with a frame on the card the copy goes with the next submit, ahead of everything in it; <see cref="GpuContext.Soon"/>).
    /// </summary>
    public static GpuBuffer CreateStatic<T>(GpuContext gpu, ReadOnlySpan<T> data, VkBufferUsageFlags usage)
        where T : unmanaged
    {
        if (data.IsEmpty)
            throw new ArgumentException("A GPU buffer needs at least one element.", nameof(data));
        var size = ByteSize.Of(data);

        Check(gpu.Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = usage | VkBufferUsageFlags.TransferDstBit },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.AutoPreferDevice },
            out var buffer, out var allocation, out VmaAllocationInfo _), "buffer");

        try
        {
            Check(gpu.Allocator.CreateBuffer(
                new VkBufferCreateInfo { Size = size, Usage = VkBufferUsageFlags.TransferSrcBit },
                new VmaAllocationCreateInfo
                {
                    Usage = VmaMemoryUsage.Auto,
                    Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
                },
                out var staging, out var stagingAllocation, out var stagingInfo), "staging buffer");
            void Free() => gpu.Allocator.DestroyBuffer(staging, stagingAllocation);
            try
            {
                data.CopyTo(new Span<T>((void*)stagingInfo.PMappedData, data.Length));
                Check(gpu.Allocator.FlushAllocation(stagingAllocation, ByteSize.Zero, size), "staging flush");
            }
            catch { Free(); throw; }
            // v0.3.11 (card): in the middle of a war the copy goes with the next frame and nobody waits (GpuContext.Soon).
            gpu.Soon((long)size.Value, commands =>
            {
                commands.CopyBuffer(staging, buffer, size);
                commands.PipelineBarrier(
                    VkPipelineStageFlags.TransferBit, VkPipelineStageFlags.VertexInputBit, VkDependencyFlags.None,
                    [
                        new VkMemoryBarrier
                        {
                            SrcAccessMask = VkAccessFlags.TransferWriteBit,
                            DstAccessMask = VkAccessFlags.VertexAttributeReadBit | VkAccessFlags.IndexReadBit,
                        },
                    ],
                    [], []);
            }, Free);
        }
        catch
        {
            gpu.Allocator.DestroyBuffer(buffer, allocation);
            throw;
        }

        return new GpuBuffer(gpu, buffer, allocation, size);
    }

    private static void Check(VkResult result, string what)
    {
        if (result != VkResult.Success)
            throw new InvalidOperationException($"Could not create the {what}: {result}");
    }

    /// <summary>v0.2 (frames): a frame on the card may still use it. v0.3.11 (card): it goes once that frame has finished, and nobody waits for it meanwhile.</summary>
    public void Dispose()
    {
        _gpu.FinishSoon(); // its own copy may still be waiting
        var (gpu, buffer, allocation) = (_gpu, Buffer, _allocation); _gpu.Later(() => gpu.Allocator.DestroyBuffer(buffer, allocation));
    }
}
