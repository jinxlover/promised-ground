using Brutal;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace Dirtside.Gfx;

/// <summary>One descriptor binding: its type, array size and the stages that read it.</summary>
public readonly record struct Binding(VkDescriptorType Type, int Count = 1,
    VkShaderStageFlags Stages = VkShaderStageFlags.All);

/// <summary>A descriptor set layout plus a pool holding <c>setCount</c> sets of it, with simple write helpers.</summary>
public sealed unsafe class DescriptorSets : IDisposable
{
    private readonly GpuContext _gpu;

    public VkDescriptorSetLayout Layout { get; }
    public VkDescriptorPool Pool { get; }
    public VkDescriptorSet[] Sets { get; }
    public VkDescriptorSet this[int i] => Sets[i];

    public DescriptorSets(GpuContext gpu, Binding[] bindings, int setCount = 1)
    {
        _gpu = gpu;
        var device = gpu.Device;
        var layoutBindings = stackalloc VkDescriptorSetLayoutBinding[bindings.Length];
        for (var i = 0; i < bindings.Length; i++)
            layoutBindings[i] = new VkDescriptorSetLayoutBinding
            {
                Binding = i,
                DescriptorType = bindings[i].Type,
                DescriptorCount = bindings[i].Count,
                StageFlags = bindings[i].Stages,
            };
        Layout = device.CreateDescriptorSetLayout(
            new VkDescriptorSetLayoutCreateInfo { BindingCount = bindings.Length, Bindings = layoutBindings }, null);

        var types = bindings.GroupBy(b => b.Type).Select(g => (g.Key, g.Sum(b => b.Count) * setCount)).ToArray();
        var sizes = stackalloc VkDescriptorPoolSize[types.Length];
        for (var i = 0; i < types.Length; i++)
            sizes[i] = new VkDescriptorPoolSize { Type = types[i].Key, DescriptorCount = types[i].Item2 };
        Pool = device.CreateDescriptorPool(
            new VkDescriptorPoolCreateInfo { MaxSets = setCount, PoolSizeCount = types.Length, PoolSizes = sizes }, null);

        var layouts = stackalloc VkDescriptorSetLayout[setCount];
        for (var i = 0; i < setCount; i++)
            layouts[i] = Layout;
        Sets = new VkDescriptorSet[setCount];
        device.AllocateDescriptorSets(
            new VkDescriptorSetAllocateInfo { DescriptorPool = Pool, DescriptorSetCount = setCount, SetLayouts = layouts },
            Sets);
    }

    public void WriteImage(int set, int binding, VkDescriptorType type, VkImageView view, VkImageLayout layout,
        VkSampler sampler = default, int arrayElement = 0)
    {
        var info = new VkDescriptorImageInfo { Sampler = sampler, ImageView = view, ImageLayout = layout };
        _gpu.Settle(); // v0.2 (frames): never re-point a set a frame on the card may still use
        _gpu.Device.UpdateDescriptorSets(
        [
            new VkWriteDescriptorSet
            {
                DstSet = Sets[set], DstBinding = binding, DstArrayElement = arrayElement, DescriptorCount = 1,
                DescriptorType = type, ImageInfo = &info,
            },
        ], []);
    }

    public void WriteSampled(int set, int binding, VkImageView view, VkSampler sampler, VkImageLayout layout) =>
        WriteImage(set, binding, VkDescriptorType.CombinedImageSampler, view, layout, sampler);

    public void WriteStorage(int set, int binding, VkImageView view) =>
        WriteImage(set, binding, VkDescriptorType.StorageImage, view, VkImageLayout.General);

    public void WriteUniform(int set, int binding, VkBuffer buffer, ByteSize64 size) =>
        WriteBuffer(set, binding, VkDescriptorType.UniformBuffer, buffer, size);

    /// <summary>RT: binds a top-level acceleration structure (for ray queries).</summary>
    public void WriteAccelerationStructure(int set, int binding, VkAccelerationStructureKHR accel)
    {
        var info = new VkWriteDescriptorSetAccelerationStructureKHR { AccelerationStructureCount = 1, AccelerationStructures = &accel };
        _gpu.Settle(); // v0.2 (frames): never re-point a set a frame on the card may still use
        _gpu.Device.UpdateDescriptorSets(
        [
            new VkWriteDescriptorSet
            {
                Next = &info, DstSet = Sets[set], DstBinding = binding, DescriptorCount = 1,
                DescriptorType = VkDescriptorType.AccelerationStructureKHR,
            },
        ], []);
    }

    public void WriteBuffer(int set, int binding, VkDescriptorType type, VkBuffer buffer, ByteSize64 size)
    {
        var info = new VkDescriptorBufferInfo { Buffer = buffer, Offset = new ByteSize64(0), Range = size };
        _gpu.Settle(); // v0.2 (frames): never re-point a set a frame on the card may still use
        _gpu.Device.UpdateDescriptorSets(
        [
            new VkWriteDescriptorSet
            {
                DstSet = Sets[set], DstBinding = binding, DescriptorCount = 1,
                DescriptorType = type, BufferInfo = &info,
            },
        ], []);
    }

    public void Dispose()
    {
        _gpu.Settle(); // v0.2 (frames): a frame on the card may still use the sets
        _gpu.Device.DestroyDescriptorPool(Pool, null);
        _gpu.Device.DestroyDescriptorSetLayout(Layout, null);
    }
}
