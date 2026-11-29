using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using WinterLine.Gfx;

namespace WinterLine.Render;

/// <summary>
/// Turns the HDR scene colour into the final 8-bit image (soft exposure curve, sRGB encoding). A stand-in until
/// task 4's post chain (TAA, depth of field, bloom, grade) takes over the same job.
/// Draw it inside <see cref="OffscreenTarget.Render"/>, after <see cref="SceneTargets.End"/> was recorded.
/// </summary>
public sealed unsafe class PresentPass : IDisposable
{
    private readonly GpuContext _gpu;
    private readonly VkDescriptorSetLayout _setLayout;
    private readonly VkDescriptorPool _pool;
    private readonly VkDescriptorSet _set;
    private readonly VkSampler _sampler;
    private readonly VkPipelineLayout _layout;
    private readonly VkPipeline _pipeline;

    public PresentPass(GpuContext gpu, SceneTargets scene)
    {
        _gpu = gpu;
        var device = gpu.Device;

        var binding = new VkDescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorType = VkDescriptorType.CombinedImageSampler,
            DescriptorCount = 1,
            StageFlags = VkShaderStageFlags.FragmentBit,
        };
        _setLayout = device.CreateDescriptorSetLayout(
            new VkDescriptorSetLayoutCreateInfo { BindingCount = 1, Bindings = &binding }, null);

        var poolSize = new VkDescriptorPoolSize { Type = VkDescriptorType.CombinedImageSampler, DescriptorCount = 1 };
        _pool = device.CreateDescriptorPool(
            new VkDescriptorPoolCreateInfo { MaxSets = 1, PoolSizeCount = 1, PoolSizes = &poolSize }, null);

        var setLayout = _setLayout;
        var sets = new VkDescriptorSet[1];
        device.AllocateDescriptorSets(
            new VkDescriptorSetAllocateInfo { DescriptorPool = _pool, DescriptorSetCount = 1, SetLayouts = &setLayout },
            sets);
        _set = sets[0];

        // Nearest: the scene and the output have the same size, so this is a 1:1 copy.
        _sampler = device.CreateSampler(
            new VkSamplerCreateInfo
            {
                MagFilter = VkFilter.Nearest,
                MinFilter = VkFilter.Nearest,
                MipmapMode = VkSamplerMipmapMode.Nearest,
                AddressModeU = VkSamplerAddressMode.ClampToEdge,
                AddressModeV = VkSamplerAddressMode.ClampToEdge,
                AddressModeW = VkSamplerAddressMode.ClampToEdge,
                MaxLod = 0f,
            },
            null);

        var imageInfo = new VkDescriptorImageInfo
        {
            Sampler = _sampler,
            ImageView = scene.ColorView,
            ImageLayout = SceneTargets.ColorReadLayout,
        };
        device.UpdateDescriptorSets(
            [
                new VkWriteDescriptorSet
                {
                    DstSet = _set,
                    DstBinding = 0,
                    DescriptorCount = 1,
                    DescriptorType = VkDescriptorType.CombinedImageSampler,
                    ImageInfo = &imageInfo,
                },
            ],
            []);

        _layout = device.CreatePipelineLayout([_setLayout], [], null);
        _pipeline = Pipelines.CreateGraphics(gpu, _layout, "present.vert", "present.frag", null,
            OffscreenTarget.Format, VkFormat.Undefined, VkCullModeFlags.None);
    }

    public void Draw(CommandBuffer commands, VkExtent2D extent)
    {
        commands.BindPipeline(VkPipelineBindPoint.Graphics, _pipeline);
        commands.SetViewport(0, [new VkViewport { Width = extent.Width, Height = extent.Height, MaxDepth = 1f }]);
        commands.SetScissor(0, [new VkRect2D(extent)]);
        commands.BindDescriptorSets(VkPipelineBindPoint.Graphics, _layout, 0, [_set], []);
        commands.Draw(3, 1, 0, 0);
    }

    public void Dispose()
    {
        var device = _gpu.Device;
        device.DestroyPipeline(_pipeline, null);
        device.DestroyPipelineLayout(_layout, null);
        device.DestroySampler(_sampler, null);
        device.DestroyDescriptorPool(_pool, null);
        device.DestroyDescriptorSetLayout(_setLayout, null);
    }
}
