using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace WinterLine.Gfx;

/// <summary>How a graphics pipeline tests and writes depth, and how it rasterises.</summary>
/// <param name="DepthWrite">Write depth (only when there is a depth attachment).</param>
/// <param name="DepthCompare">Reversed Z: GreaterOrEqual passes nearer or equal fragments.</param>
/// <param name="DepthBiasConstant">Depth bias in depth-format units (0 = off). Negative pushes away from the viewer
/// in reversed Z (used by the shadow pass so surfaces do not shadow themselves).</param>
/// <param name="DepthBiasSlope">Slope-scaled depth bias (0 = off).</param>
public sealed record GraphicsOptions(
    bool DepthWrite = true,
    VkCompareOp DepthCompare = VkCompareOp.GreaterOrEqual,
    float DepthBiasConstant = 0f,
    float DepthBiasSlope = 0f)
{
    public static readonly GraphicsOptions Default = new();
    /// <summary>Main colour pass after the depth prepass: test against it, do not write.</summary>
    public static readonly GraphicsOptions TestOnly = new(DepthWrite: false);
}

/// <summary>Graphics and compute pipelines for dynamic rendering with viewport and scissor set at draw time.</summary>
public static unsafe class Pipelines
{
    /// <param name="colorFormat"><see cref="VkFormat.Undefined"/> for a depth-only pass (no colour attachment).</param>
    /// <param name="depthFormat"><see cref="VkFormat.Undefined"/> for a pass without depth.</param>
    public static VkPipeline CreateGraphics(
        GpuContext gpu,
        VkPipelineLayout layout,
        string vertexShader,
        string fragmentShader,
        VertexInput? vertexInput,
        VkFormat colorFormat,
        VkFormat depthFormat,
        VkCullModeFlags cull,
        GraphicsOptions? options = null)
    {
        options ??= GraphicsOptions.Default;
        // Load both modules before handing them to ShaderStages (which then owns them); if the fragment shader is
        // missing or does not compile, the vertex module would otherwise outlive the device.
        var vertexModule = ShaderLoader.Load(gpu, vertexShader);
        VkShaderModule fragmentModule;
        try
        {
            fragmentModule = ShaderLoader.Load(gpu, fragmentShader);
        }
        catch
        {
            gpu.Device.DestroyShaderModule(vertexModule, null);
            throw;
        }
        using var stages = new ShaderStages(
            gpu.Device,
            [
                Presets.ShaderStage.Vertex(vertexModule),
                Presets.ShaderStage.Fragment(fragmentModule),
            ],
            null);

        var hasDepth = depthFormat != VkFormat.Undefined;
        var hasColor = colorFormat != VkFormat.Undefined;
        var emptyInput = new VkPipelineVertexInputStateCreateInfo();
        var viewportState = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
        var dynamicStates = stackalloc VkDynamicState[] { VkDynamicState.Viewport, VkDynamicState.Scissor };
        var dynamic = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, DynamicStates = dynamicStates };
        var bias = options.DepthBiasConstant != 0f || options.DepthBiasSlope != 0f;
        var rasterization = new VkPipelineRasterizationStateCreateInfo
        {
            PolygonMode = VkPolygonMode.Fill,
            CullMode = cull,
            FrontFace = VkFrontFace.CounterClockwise,
            LineWidth = 1f,
            DepthBiasEnable = bias,
            DepthBiasConstantFactor = options.DepthBiasConstant,
            DepthBiasSlopeFactor = options.DepthBiasSlope,
        };
        var depth = new VkPipelineDepthStencilStateCreateInfo
        {
            DepthTestEnable = hasDepth,
            DepthWriteEnable = hasDepth && options.DepthWrite,
            DepthCompareOp = options.DepthCompare,
        };
        var rendering = new VkPipelineRenderingCreateInfo
        {
            ColorAttachmentCount = hasColor ? 1 : 0,
            ColorAttachmentFormats = hasColor ? &colorFormat : null,
            DepthAttachmentFormat = depthFormat,
        };
        var noBlend = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 0 };

        var info = new VkGraphicsPipelineCreateInfo
        {
            Next = &rendering,
            StageCount = stages.Count,
            Stages = stages,
            InputAssemblyState = Presets.InputAssembly.TriangleList,
            ViewportState = &viewportState,
            RasterizationState = &rasterization,
            MultisampleState = Presets.Multisample.None,
            DepthStencilState = &depth,
            DynamicState = &dynamic,
            Layout = layout,
        };
        info.ColorBlendState = hasColor ? Presets.BlendState.BlendNone : &noBlend;
        if (vertexInput is null)
            info.VertexInputState = &emptyInput;
        else
            info.VertexInputState = vertexInput;

        return gpu.Device.CreateGraphicsPipeline(VkPipelineCache.NullHandle, info, null);
    }

    public static VkPipeline CreateCompute(GpuContext gpu, VkPipelineLayout layout, string computeShader)
    {
        var module = ShaderLoader.Load(gpu, computeShader);
        try
        {
            return gpu.Device.CreateComputePipeline(
                VkPipelineCache.NullHandle,
                new VkComputePipelineCreateInfo { Stage = Presets.ShaderStage.Compute(module), Layout = layout },
                null);
        }
        finally
        {
            gpu.Device.DestroyShaderModule(module, null);
        }
    }
}
