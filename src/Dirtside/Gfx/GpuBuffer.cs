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
    /// Creates a device-local buffer holding <paramref name="data"/>. The copy has finished, and is visible to
    /// vertex input and index reads, when this returns.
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
            try
            {
                data.CopyTo(new Span<T>((void*)stagingInfo.PMappedData, data.Length));
                Check(gpu.Allocator.FlushAllocation(stagingAllocation, ByteSize.Zero, size), "staging flush");

                gpu.SubmitAndWait(commands =>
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
                });
            }
            finally
            {
                gpu.Allocator.DestroyBuffer(staging, stagingAllocation);
            }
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

    public void Dispose() { _gpu.Settle(); _gpu.Allocator.DestroyBuffer(Buffer, _allocation); } // v0.2 (frames): a frame on the card may still use it
}
