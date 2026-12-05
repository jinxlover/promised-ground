using System.Text;
using System.Text.RegularExpressions;
using Brutal.ShaderCApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;

namespace Dirtside.Gfx;

/// <summary>Compiles the GLSL files shipped in the app's <c>shaders</c> folder to Vulkan shader modules.</summary>
public static unsafe partial class ShaderLoader
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "shaders");

    /// <summary>
    /// Compiles <c>shaders/<paramref name="fileName"/></c>; the stage comes from the extension (.vert, .frag, .comp).
    /// <c>#include "file.glsl"</c> lines are replaced by that file (once per file), and <c>STAGE_VERTEX</c>,
    /// <c>STAGE_FRAGMENT</c> or <c>STAGE_COMPUTE</c> is defined, so shared code such as lighting.glsl can tell
    /// which stage it is compiled into.
    /// </summary>
    public static VkShaderModule Load(GpuContext gpu, string fileName) => Module(gpu, Spirv(fileName, out _), fileName);

    /// <summary>Every shader there is, compiled into a folder by the names <see cref="Kept"/> looks for. Needs no graphics card (tools/publish_itch.py).</summary>
    public static int CompileAll(string to)
    {
        Directory.CreateDirectory(to);
        var all = Directory.EnumerateFiles(Folder).Where(f => Path.GetExtension(f) is ".vert" or ".frag" or ".comp").Select(f => Path.GetFileName(f)!).ToList();
        Parallel.ForEach(all, f => { var bytes = Spirv(f, out var key); File.WriteAllBytes(Path.Combine(to, key + ".spv"), bytes); });
        return all.Count;
    }

    private static byte[] Spirv(string fileName, out string key)
    {
        var path = Path.Combine(Folder, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Shader file is missing: {path}", path);

        var (kind, stageDefine) = Path.GetExtension(fileName) switch
        {
            ".vert" => (ShaderKind.VertexShader, "STAGE_VERTEX"),
            ".frag" => (ShaderKind.FragmentShader, "STAGE_FRAGMENT"),
            ".comp" => (ShaderKind.ComputeShader, "STAGE_COMPUTE"),
            var other => throw new ArgumentException($"Unknown shader stage for '{fileName}' ({other}).", nameof(fileName)),
        };

        var source = Preprocess(path, stageDefine);

        // Compiling takes far longer than the rest of loading, so what was compiled is kept, by what it was compiled from.
        key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes($"{typeof(ShaderC).Assembly.FullName} {kind} {source}")))[..40];
        if (Kept(key) is { } ready)
            return ready;

        using var compiler = ShaderC.CreateCompiler();
        using var options = ShaderC.CreateCompilerOptions();
        options.SetOptimizationLevel(OptimizationLevel.Performance);
        CompilationResult spirv;
        try
        {
            spirv = compiler.Compile(Encoding.UTF8.GetBytes(source), kind, "shader"u8, "main"u8, options);
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Shader {path} did not compile: {e.Message}", e);
        }

        using (spirv)
        {
            var bytes = new ReadOnlySpan<byte>(spirv.GetBytes(), (int)spirv.GetLength()).ToArray();
            Keep(key, bytes);
            return bytes;
        }
    }

    private static VkShaderModule Module(GpuContext gpu, byte[] spirv, string fileName)
    {
        var errors = gpu.ValidationErrorCount;
        var module = ShaderModuleExtensions.FromSpirv(gpu.Device, spirv, null);
        if (gpu.ValidationErrorCount != errors)
            Console.Error.WriteLine($"That error is about {fileName}.");
        return module;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Memory = new();
    private static string KeptFolder => Path.Combine(Homes.Cache, "shaders");

    /// <summary>Something has been compiled on this PC before.</summary>
    public static bool AnyKept => new[] { ShippedFolder, KeptFolder }.Any(f => Directory.Exists(f) && Directory.EnumerateFiles(f, "*.spv").Any());

    /// <summary>The public download brings its shaders compiled (tools/publish_itch.py).</summary>
    private static string ShippedFolder => Path.Combine(Folder, "compiled");
    /// <summary>Shaders that had to be compiled since the start.</summary>
    public static int Compiled { get; private set; }

    private static byte[]? Kept(string key)
    {
        if (Memory.TryGetValue(key, out var bytes))
            return bytes;
        foreach (var folder in new[] { ShippedFolder, KeptFolder })
        {
            try
            {
                var path = Path.Combine(folder, key + ".spv");
                if (!File.Exists(path))
                    continue;
                bytes = File.ReadAllBytes(path);
                // Whole: the first word says it is SPIR-V.
                if (bytes.Length > 20 && bytes.Length % 4 == 0 && BitConverter.ToUInt32(bytes) == 0x07230203)
                    return Memory[key] = bytes;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Compiled again, then.
            }
        }
        return null;
    }

    private static void Keep(string key, byte[] bytes)
    {
        Memory[key] = bytes; Compiled++;
        try
        {
            Directory.CreateDirectory(KeptFolder);
            var part = Path.Combine(KeptFolder, $"{key}.{Environment.ProcessId}.part");
            File.WriteAllBytes(part, bytes);
            File.Move(part, Path.Combine(KeptFolder, key + ".spv"), overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Only slower next time.
        }
    }

    /// <summary>Expands includes and adds the stage define and the planet's GRAVITY after the #version line. Public for tests.</summary>
    public static string Preprocess(string path, string stageDefine)
    {
        var included = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var body = Expand(path, included, 0);
        var lines = body.Split('\n').ToList();
        var versionLine = lines.FindIndex(l => l.TrimStart().StartsWith("#version", StringComparison.Ordinal));
        lines.Insert(versionLine + 1, $"#define {stageDefine} 1"); lines.Insert(versionLine + 2, FormattableString.Invariant($"#define GRAVITY {Dirtside.Sim.Planet.Gravity:0.0###}"));
        return string.Join('\n', lines);
    }

    private static string Expand(string path, HashSet<string> included, int depth)
    {
        if (depth > 8)
            throw new InvalidOperationException($"Shader includes nest too deep at {path}.");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Shader include is missing: {path}", path);
        if (!included.Add(Path.GetFullPath(path)))
            return "";

        var builder = new StringBuilder();
        foreach (var line in File.ReadAllText(path).Replace("\r\n", "\n").Split('\n'))
        {
            var match = IncludeLine().Match(line);
            if (match.Success)
                builder.Append(Expand(Path.Combine(Path.GetDirectoryName(path)!, match.Groups[1].Value), included, depth + 1));
            else
                builder.Append(line);
            builder.Append('\n');
        }
        return builder.ToString();
    }

    [GeneratedRegex("^\\s*#include\\s+\"([^\"]+)\"\\s*$")]
    private static partial Regex IncludeLine();
}
