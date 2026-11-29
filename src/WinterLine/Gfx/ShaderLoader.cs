using Brutal.ShaderCApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace WinterLine.Gfx;

/// <summary>Compiles the GLSL files shipped in the app's <c>shaders</c> folder to Vulkan shader modules.</summary>
public static unsafe class ShaderLoader
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "shaders");

    /// <summary>Compiles <c>shaders/<paramref name="fileName"/></c>; the stage comes from the extension (.vert, .frag, .comp).</summary>
    public static VkShaderModule Load(GpuContext gpu, string fileName)
    {
        var path = Path.Combine(Folder, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Shader file is missing: {path}", path);

        var kind = Path.GetExtension(fileName) switch
        {
            ".vert" => ShaderKind.VertexShader,
            ".frag" => ShaderKind.FragmentShader,
            ".comp" => ShaderKind.ComputeShader,
            var other => throw new ArgumentException($"Unknown shader stage for '{fileName}' ({other}).", nameof(fileName)),
        };

        using var compiler = ShaderC.CreateCompiler();
        using var options = ShaderC.CreateCompilerOptions();
        options.SetOptimizationLevel(OptimizationLevel.Performance);
        CompilationResult spirv;
        try
        {
            spirv = compiler.Compile(File.ReadAllBytes(path), kind, "shader"u8, "main"u8, options);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Shader {path} did not compile: {e.Message}", e);
        }

        using (spirv)
            return ShaderModuleExtensions.FromSpirv(
                gpu.Device,
                new ReadOnlySpan<byte>(spirv.GetBytes(), (int)spirv.GetLength()),
                null);
    }
}
