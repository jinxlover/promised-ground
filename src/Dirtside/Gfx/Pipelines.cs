using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace Dirtside.Gfx;

/// <summary>How a pipeline's colour output is combined with what is already in the target.</summary>
public enum BlendMode
{
    /// <summary>Overwrite.</summary>
    None,
    /// <summary>
    /// Premultiplied alpha "over": dst = src.rgb + dst.rgb * (1 - src.a). Output alpha 0 with colour makes it purely
    /// additive (sparks, glow), so one pipeline draws both lit debris and emissive streaks. Alpha is not written.
    /// </summary>
    Premultiplied,
    /// <summary>Gore stains (a layer, not the screen): rgb as <see cref="Premultiplied"/>, alpha adds up (fluid gathers).</summary>
    Gather,
}

/// <summary>How a graphics pipeline tests and writes depth, how it rasterises and how it blends.</summary>
/// <param name="DepthWrite">Write depth (only when there is a depth attachment).</param>
/// <param name="DepthCompare">Reversed Z: GreaterOrEqual passes nearer or equal fragments.</param>
/// <param name="DepthBiasConstant">Depth bias in depth-format units (0 = off). Negative pushes away from the viewer
/// in reversed Z (used by the shadow pass so surfaces do not shadow themselves).</param>
/// <param name="DepthBiasSlope">Slope-scaled depth bias (0 = off).</param>
/// <param name="RateImage">v0.3.3 (v033-perf 2d): shaded at the rate the scope's rate image gives (Gfx/SceneTargets.Begin with a rate image): only on a card with
/// <see cref="GpuContext.RateTexel"/>, and only such pipelines may be bound in that scope.</param>
public sealed record GraphicsOptions(
    bool DepthWrite = true,
    VkCompareOp DepthCompare = VkCompareOp.GreaterOrEqual,
    float DepthBiasConstant = 0f,
    float DepthBiasSlope = 0f,
    BlendMode Blend = BlendMode.None,
    bool RateImage = false)
{
    public static readonly GraphicsOptions Default = new();
    /// <summary>Main colour pass after the depth prepass: test against it, do not write.</summary>
    public static readonly GraphicsOptions TestOnly = new(DepthWrite: false);
    /// <summary>Particles: depth tested against the scene but never written, premultiplied-alpha blending.</summary>
    public static readonly GraphicsOptions Particles = new(DepthWrite: false, Blend: BlendMode.Premultiplied);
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
        // v0.3.3 (v033-perf 2d): the pipeline's own rate 1x1, kept; the rate image's replaces it.
        var rate = new VkPipelineFragmentShadingRateStateCreateInfoKHR { FragmentSize = new VkExtent2D { Width = 1, Height = 1 } };
        rate.CombinerOps[0] = VkFragmentShadingRateCombinerOpKHR.KeepKHR; rate.CombinerOps[1] = VkFragmentShadingRateCombinerOpKHR.ReplaceKHR;
        if (options.RateImage) rendering.Next = &rate;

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
            Flags = options.RateImage ? VkPipelineCreateFlags.RenderingFragmentShadingRateAttachmentBitKHR : default,
        };
        var premultiplied = new VkPipelineColorBlendAttachmentState
        {
            BlendEnable = true,
            SrcColorBlendFactor = VkBlendFactor.One,
            DstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
            ColorBlendOp = VkBlendOp.Add,
            SrcAlphaBlendFactor = VkBlendFactor.Zero,
            DstAlphaBlendFactor = VkBlendFactor.One,
            AlphaBlendOp = VkBlendOp.Add,
            ColorWriteMask = VkColorComponentFlags.RBit | VkColorComponentFlags.GBit | VkColorComponentFlags.BBit,
        };
        if (options.Blend == BlendMode.Gather)
            premultiplied = premultiplied with { SrcAlphaBlendFactor = VkBlendFactor.One, ColorWriteMask = premultiplied.ColorWriteMask | VkColorComponentFlags.ABit };
        var premultipliedState = new VkPipelineColorBlendStateCreateInfo { AttachmentCount = 1, Attachments = &premultiplied };
        if (!hasColor)
            info.ColorBlendState = &noBlend;
        else if (options.Blend != BlendMode.None)
            info.ColorBlendState = &premultipliedState;
        else
            info.ColorBlendState = Presets.BlendState.BlendNone;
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
