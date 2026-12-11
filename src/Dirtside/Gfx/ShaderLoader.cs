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
    /// v0.1.5: in the variant the card can run: with rays (<see cref="GpuContext.HasRays"/>) or plain, as v0.1.4 compiled it.
    public static VkShaderModule Load(GpuContext gpu, string fileName) => Module(gpu, Variant(fileName, gpu.HasRays, out _), fileName);

    /// <summary>v0.1.5: shaders that only a card with rays runs (they trace and nothing else); the plain variant has none of them.</summary>
    public static readonly string[] RaysOnly = ["rt_ambient.comp"];

    /// <summary>Every shader there is, compiled into a folder by the names <see cref="Kept"/> looks for. Needs no graphics card (tools/publish_itch.py).
    /// v0.1.5: both variants (null), or only the one with rays (true) or the plain one (false). The answer is how many were compiled.
    /// <paramref name="fresh"/>: compiled now, neither taken from nor added to the kept ones (the checks: a kept file proves nothing about today's source).</summary>
    public static int CompileAll(string to, bool? rays = null, bool fresh = false)
    {
        Directory.CreateDirectory(to);
        var files = Directory.EnumerateFiles(Folder).Where(f => Path.GetExtension(f) is ".vert" or ".frag" or ".comp").Select(f => Path.GetFileName(f)!).ToList();
        var all = new List<(string File, bool Rays)>();
        foreach (var variant in rays is { } only ? [only] : new[] { true, false })
            all.AddRange(files.Where(f => variant || !RaysOnly.Contains(f)).Select(f => (f, variant)));
        Parallel.ForEach(all, f => { var bytes = Variant(f.File, f.Rays, out var key, fresh); File.WriteAllBytes(Path.Combine(to, key + ".spv"), bytes); });
        return all.Count;
    }

    /// <summary>The checks' way in (by reflection, in many test files): the variant with rays, after the plain one has compiled too (when there is one).</summary>
    private static byte[] Spirv(string fileName, out string key)
    {
        if (!RaysOnly.Contains(fileName)) Variant(fileName, false, out _);
        return Variant(fileName, true, out key);
    }

    private static byte[] Variant(string fileName, bool rays, out string key, bool fresh = false)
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

        var source = Preprocess(path, stageDefine, rays);
        key = Key(kind.ToString(), source, rays ? Target : "");
        if (!fresh && Kept(key) is { } ready)
            return ready;
        // Compiling takes far longer than the rest of loading, so what was compiled is kept, by what it was compiled from.

        using var compiler = ShaderC.CreateCompiler();
        using var options = ShaderC.CreateCompilerOptions();
        options.SetOptimizationLevel(OptimizationLevel.Performance);
        // RT: ray queries need Vulkan 1.2 or newer as the target; the game asks for 1.3 anyway. The plain variant keeps v0.1.4's target (the compiler's own).
        if (rays)
        {
            options.SetTargetEnv(TargetEnv.Vulkan, (uint)EnvVersion.Vulkan_1_3);
            options.SetTargetSpirv(SpirvVersion._1_6);
        }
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
            if (!fresh) Keep(key, bytes);
            return bytes;
        }
    }

    /// <summary>RT: what the shaders with rays are compiled for. Part of their key, because the folder of kept shaders also holds the plain variant (key as v0.1.4 made it).</summary>
    public const string Target = "vk1.3 spv1.6 rt";

    /// <summary>The name a compiled shader is kept under: by what it was compiled from, with what, for what. Public for the checks.</summary>
    public static string Key(string kind, string source, string target = Target) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(target.Length == 0
            ? $"{typeof(ShaderC).Assembly.FullName} {kind} {source}" : $"{typeof(ShaderC).Assembly.FullName} {target} {kind} {source}")))[..40];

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

    /// <summary>Expands includes and adds the stage define and the planet's GRAVITY after the #version line. Public for tests.
    /// v0.1.5: with <paramref name="rays"/> also RT (rt.glsl traces; the files' #ifdef RT lines are the ray-traced ones); without, the source is as v0.1.4 made it.</summary>
    public static string Preprocess(string path, string stageDefine, bool rays = true)
    {
        var included = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var body = Expand(path, included, 0);
        var lines = body.Split('\n').ToList();
        var versionLine = lines.FindIndex(l => l.TrimStart().StartsWith("#version", StringComparison.Ordinal));
        // RT: every shader may trace (lighting.glsl includes rt.glsl), so every one is GLSL 4.60 with the ray query extension. No file's own line is edited.
        if (versionLine < 0) throw new InvalidOperationException($"Shader {path} has no #version line.");
        if (rays) { lines[versionLine] = "#version 460"; lines.Insert(++versionLine, "#extension GL_EXT_ray_query : require"); lines.Insert(++versionLine, "#define RT 1"); }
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
            // v0.3.8 (shore, G19b): a shader may include another whole stage file under its own defines (ground_mirror.frag: ground.frag with the traced mirror);
            // the included file's own #version line goes, the first file's stays. No other include has one.
            if (depth > 0 && line.TrimStart().StartsWith("#version", StringComparison.Ordinal))
                builder.Append("// (#version of the included file)");
            else if (match.Success)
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
