using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace WinterLine.Gfx;

/// <summary>Graphics pipelines for dynamic rendering with viewport and scissor set at draw time.</summary>
public static unsafe class Pipelines
{
    /// <param name="depthFormat"><see cref="VkFormat.Undefined"/> for a pass without depth.</param>
    /// <param name="depthTest">With depth: reversed-Z test (GreaterOrEqual) and write.</param>
    public static VkPipeline CreateGraphics(
        GpuContext gpu,
        VkPipelineLayout layout,
        string vertexShader,
        string fragmentShader,
        VertexInput? vertexInput,
        VkFormat colorFormat,
        VkFormat depthFormat,
        VkCullModeFlags cull)
    {
        using var stages = new ShaderStages(
            gpu.Device,
            [
                Presets.ShaderStage.Vertex(ShaderLoader.Load(gpu, vertexShader)),
                Presets.ShaderStage.Fragment(ShaderLoader.Load(gpu, fragmentShader)),
            ],
            null);

        var emptyInput = new VkPipelineVertexInputStateCreateInfo();
        var viewportState = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
        var dynamicStates = stackalloc VkDynamicState[] { VkDynamicState.Viewport, VkDynamicState.Scissor };
        var dynamic = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, DynamicStates = dynamicStates };
        var rasterization = new VkPipelineRasterizationStateCreateInfo
        {
            PolygonMode = VkPolygonMode.Fill,
            CullMode = cull,
            FrontFace = VkFrontFace.CounterClockwise,
            LineWidth = 1f,
        };
        var depth = new VkPipelineDepthStencilStateCreateInfo
        {
            DepthTestEnable = depthFormat != VkFormat.Undefined,
            DepthWriteEnable = depthFormat != VkFormat.Undefined,
            DepthCompareOp = VkCompareOp.GreaterOrEqual,
        };
        var rendering = new VkPipelineRenderingCreateInfo
        {
            ColorAttachmentCount = 1,
            ColorAttachmentFormats = &colorFormat,
            DepthAttachmentFormat = depthFormat,
        };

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
            ColorBlendState = Presets.BlendState.BlendNone,
            DynamicState = &dynamic,
            Layout = layout,
        };
        if (vertexInput is null)
            info.VertexInputState = &emptyInput;
        else
            info.VertexInputState = vertexInput;

        return gpu.Device.CreateGraphicsPipeline(VkPipelineCache.NullHandle, info, null);
    }
}
