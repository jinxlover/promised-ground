using System.Numerics;
using WinterLine.Anim;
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
    /// <summary>The skinned soldier (assets/models/soldier_skinned.glb) and the clips the squad plays, by name; null and
    /// empty with the animated squad off.</summary>
    public Model? SkinnedSoldier { get; init; }
    public Dictionary<string, AnimClip> Clips { get; init; } = [];
    public IReadOnlyList<AnimatedSoldier> Squad { get; init; } = [];

    /// <param name="benchBlasts">Above 0: that many hero-sized blasts at once instead of the look-test set.</param>
    /// <param name="animated">Load and place the animated squad (off: the stage 1 scene exactly).</param>
    public static LookTestAssets Load(int benchBlasts = 0, bool animated = true, bool reviewSquad = false)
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

        // The animated squad: the skinned soldier and every clip it plays, checked against its skeleton (a missing or
        // damaged file is an AssetException naming it).
        Model? soldier = null;
        var clips = new Dictionary<string, AnimClip>();
        IReadOnlyList<AnimatedSoldier> squad = [];
        if (animated)
        {
            soldier = GlbLoader.Load(Path.Combine(modelFolder, "soldier_skinned.glb"));
            if (soldier.Skeleton is null)
                throw new AssetException(soldier.Path, "the soldier has no skin (rebuild it with tools/blender/export_clips.py)");
            foreach (var part in soldier.Lods[0].Parts)
                MeshPass.MaterialFor(soldier, part.Material); // a material outside the library stops here, before the GPU
            squad = AnimatedSquad.LookTest(terrain, scene, reviewSquad);
            foreach (var name in squad.Select(s => s.Clip).Distinct())
            {
                var path = Path.Combine(AssetFolder.Find(), "anim", name + ".wlanim");
                var clip = AnimClip.Load(path);
                soldier.Skeleton.Require(clip, path);
                clips[name] = clip;
            }
            Startup.Step($"animated soldiers ({squad.Count}: {string.Join(", ", squad.Select(s => FormattableString.Invariant($"{s.Clip} at ({s.Start.X:F1}, {s.Start.Y:F1})")))})", watch);
        }
        return new LookTestAssets
        {
            Terrain = terrain, Scene = scene, Models = models, Dressing = dressing, Wires = wires, Volumes = volumes, Blasts = blasts,
            SkinnedSoldier = soldier, Clips = clips, Squad = squad,
        };
    }
}

/// <summary>The look-test scene on the GPU: renderer, explosions, scenery and particles, drawn at a fixed size.</summary>
public sealed class LookTestWorld : IDisposable
{
    public FrameRenderer Renderer { get; }
    public VolumePass Volumes { get; }
    public MeshPass Meshes { get; }
    /// <summary>The animated squad (empty when the assets were loaded without it).</summary>
    public SkinnedMeshPass Skinned { get; }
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
            Skinned = new SkinnedMeshPass(gpu, Renderer.Lighting, Meshes);
            Renderer.Opaque.Add(Skinned);
            Renderer.Casters.Add(Skinned);
            Renderer.Moving.Add(Skinned);
            _soldier = assets.SkinnedSoldier;
            _clips = assets.Clips;
            _squad = assets.Squad;
            if (_soldier is not null)
            {
                var joints = _soldier.Skeleton!.Names.Length;
                _poses = _squad.SelectMany(_ => new[] { new Pose(joints), new Pose(joints) }).ToArray();
                _palette = new Matrix4x4[_poses.Length * joints];
                _instances = new SkinnedInstance[_squad.Count];
            }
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

    /// <summary>Checks only: added to every soldier's last-frame model matrix translation (a known 1 m move).</summary>
    public Vector3 TestPreviousOffset { get; set; }
    /// <summary>Every soldier's model matrix in the last frame drawn (checks).</summary>
    public IReadOnlyList<SkinnedInstance> LastSoldiers => _instances;

    private readonly Model? _soldier;
    private readonly Dictionary<string, AnimClip> _clips = [];
    private readonly IReadOnlyList<AnimatedSoldier> _squad = [];
    private readonly Pose[] _poses = [];
    private Matrix4x4[] _palette = [];
    private SkinnedInstance[] _instances = [];

    /// <summary>
    /// Draws one frame for <paramref name="camera"/> at scene <paramref name="time"/>. <paramref name="previousTime"/>
    /// is the scene time of the frame TAA blends with (null: none, a cut or a still capture): the soldiers' last-frame
    /// poses for the velocity target are sampled at that time, never taken from what was drawn before, so a capture
    /// repeats exactly.
    /// </summary>
    public void Render(OrbitCamera camera, float time, int frameIndex, PostSettings post,
        Action<Brutal.VulkanApi.CommandBuffer>? afterPost = null, PresentSync? sync = null, float? previousTime = null)
    {
        Particles.Camera = camera;
        PoseSquad(time, previousTime);
        Renderer.Render(camera, time, frameIndex, post, afterPost, sync);
    }

    /// <summary>This frame's and last frame's pose of every animated soldier into the bone palette.</summary>
    private void PoseSquad(float time, float? previousTime)
    {
        if (_soldier is null || _squad.Count == 0)
            return;
        var skeleton = _soldier.Skeleton!;
        var joints = skeleton.Names.Length;
        for (var k = 0; k < _squad.Count; k++)
        {
            var soldier = _squad[k];
            var (now, before, _) = AnimatedSquad.NowAndPrevious(soldier, _clips[soldier.Clip], time, previousTime, Terrain.Height,
                _poses[2 * k], _poses[2 * k + 1]);
            Pose.SkinMatrices(skeleton, _poses[2 * k], _palette.AsSpan(2 * k * joints, joints));
            Pose.SkinMatrices(skeleton, _poses[2 * k + 1], _palette.AsSpan((2 * k + 1) * joints, joints));
            var variation = (k * 0.618034f) % 1f;
            var previousModel = before.Model;
            previousModel.Translation += TestPreviousOffset;
            _instances[k] = new SkinnedInstance(now.Model, previousModel, 2 * k, 2 * k + 1, new Vector4(variation, 0f, 1f, 0f));
        }
        Skinned.Draw(_soldier, _instances, _palette);
    }

    public void Dispose()
    {
        Particles?.Dispose();
        Skinned?.Dispose();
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
