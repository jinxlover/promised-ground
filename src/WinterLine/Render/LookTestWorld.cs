using WinterLine.Assets;
using WinterLine.Gfx;
using WinterLine.Scene;

namespace WinterLine.Render;

/// <summary>
/// Everything the look test reads from disk, loaded and checked before the GPU starts, so a missing or damaged model
/// or volume file stops the run straight away with its name (AssetException, exit 2).
/// </summary>
public sealed class LookTestAssets
{
    public required Terrain Terrain { get; init; }
    public required LookTestScene Scene { get; init; }
    public required Dictionary<string, Model> Models { get; init; }
    public required Model Dressing { get; init; }
    public required Model Wires { get; init; }
    public required List<(string Name, string Path, VolumeSequence Data)> Volumes { get; init; }
    public required IReadOnlyList<VolumeInstance> Blasts { get; init; }

    /// <param name="benchBlasts">Above 0: that many hero-sized blasts at once instead of the look-test set.</param>
    public static LookTestAssets Load(int benchBlasts = 0)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var terrain = LookTest.CreateTerrain();
        var scene = LookTestScene.Build(terrain, LookTest.Seed);
        Startup.Step("ground and scene layout", watch);
        var modelFolder = Path.Combine(AssetFolder.Find(), "models");
        var models = scene.ModelNames.Concat(LookTestScene.Revetments).Append("duckboard").Distinct()
            .ToDictionary(n => n, n => GlbLoader.Load(Path.Combine(modelFolder, n + ".glb")));
        var dressing = TrenchDressing.Build(terrain, LookTestScene.Revetments.Select(n => models[n]).ToList(), models["duckboard"], LookTest.Seed);
        var wires = LookTestScene.WireModel(scene.Wires);
        Startup.Step("models", watch);

        var volumeFolder = Path.Combine(AssetFolder.Find(), "volumes");
        var volumes = new List<(string, string, VolumeSequence)>();
        foreach (var name in new[] { LookTestBlasts.Blast, LookTestBlasts.Smoke })
        {
            var path = Path.Combine(volumeFolder, name + ".wlvol");
            volumes.Add((name, path, VolumeAsset.Read(path)));
        }
        Startup.Step("explosion volumes", watch);
        var blasts = benchBlasts > 0 ? LookTestBlasts.Bench(terrain.Height, benchBlasts) : LookTestBlasts.Build(terrain.Height);
        return new LookTestAssets
        {
            Terrain = terrain, Scene = scene, Models = models, Dressing = dressing, Wires = wires, Volumes = volumes, Blasts = blasts,
        };
    }
}

/// <summary>The look-test scene on the GPU: renderer, explosions, scenery and particles, drawn at a fixed size.</summary>
public sealed class LookTestWorld : IDisposable
{
    public FrameRenderer Renderer { get; }
    public VolumePass Volumes { get; }
    public MeshPass Meshes { get; }
    public ParticlePass Particles { get; }
    public bool ParticlesOn { get; }
    public Terrain Terrain { get; }
    public int Width => Renderer.Output.Width;
    public int Height => Renderer.Output.Height;
    public float Aspect => Width / (float)Height;

    public LookTestWorld(GpuContext gpu, LookTestAssets assets, int width, int height, Quality quality, bool particles)
    {
        Terrain = assets.Terrain;
        ParticlesOn = particles;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Renderer = new FrameRenderer(gpu, width, height, assets.Terrain, quality);
            Startup.Step("renderer, ground textures and shaders", watch);
            Volumes = new VolumePass(gpu, Renderer.Lighting, Renderer.Scene, assets.Volumes, quality.VolumeDivisor);
            Startup.Step("explosions on the GPU", watch);
            assets.Volumes.Clear(); // the voxel data now lives on the GPU
            Volumes.Instances.AddRange(assets.Blasts);
            Renderer.Volumes = Volumes;
            Meshes = new MeshPass(gpu, Renderer.Lighting) { LodPixels = quality.LodPixels };
            foreach (var group in assets.Scene.Placements.GroupBy(p => p.Model))
                Meshes.Draw(assets.Models[group.Key], group.Select(p => p.Transform).ToArray(), LookTestScene.FadesNearCamera(group.Key));
            Meshes.Draw(assets.Dressing, [System.Numerics.Matrix4x4.Identity]);
            Meshes.Draw(assets.Wires, [System.Numerics.Matrix4x4.Identity]);
            Startup.Step("scenery on the GPU", watch);
            Renderer.Opaque.Add(Meshes);
            Renderer.Casters.Add(Meshes);
            Particles = new ParticlePass(gpu, Renderer.Lighting, Renderer.Scene) { Aspect = Aspect };
            if (particles)
            {
                Particles.AddBlasts(Volumes, assets.Terrain.Height);
                Renderer.Particles = Particles;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Scene seconds of one volume instance's life.</summary>
    public float LifeOf(VolumeInstance instance) => Volumes.AssetFor(instance).Life;

    /// <summary>Draws one frame for <paramref name="camera"/> at scene <paramref name="time"/>.</summary>
    public void Render(OrbitCamera camera, float time, int frameIndex, PostSettings post,
        Action<Brutal.VulkanApi.CommandBuffer>? afterPost = null, PresentSync? sync = null)
    {
        Particles.Camera = camera;
        Renderer.Render(camera, time, frameIndex, post, afterPost, sync);
    }

    public void Dispose()
    {
        Particles?.Dispose();
        Meshes?.Dispose();
        Volumes?.Dispose();
        Renderer?.Dispose();
    }
}

/// <summary>Start-up progress lines ("Loading ... 1.2 s"), so a long load never looks like a hang.</summary>
public static class Startup
{
    public static void Step(string what, System.Diagnostics.Stopwatch watch)
    {
        Console.WriteLine(FormattableString.Invariant($"Loaded {what} ({watch.Elapsed.TotalSeconds:F1} s)"));
        watch.Restart();
    }
}
