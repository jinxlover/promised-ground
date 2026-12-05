using System.Numerics;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Scene;

namespace Dirtside.Render;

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
    /// <summary>The scene's script: it owns time for soldiers, vehicles and effects.</summary>
    public required Timeline Timeline { get; init; }
    /// <summary>Debris of each burst (null: the bench, whose blasts take the stage 1 debris).</summary>
    public IReadOnlyList<(VolumeInstance Instance, Particle[] Debris, float? Rate)>? Debris { get; init; }
    /// <summary>The skinned soldier of each faction ("a", "b": soldier_skinned[_b].glb) as its kit variants, and the
    /// clips the squad plays, by name; empty with the animated squad off.</summary>
    public Dictionary<string, IReadOnlyList<Model>> Soldiers { get; init; } = [];
    public Dictionary<string, AnimClip> Clips { get; init; } = [];
    public Squad? Squad { get; init; }
    /// <summary>Each faction's held weapon when the soldiers are drawn as body plus weapon (task 2: the shipped rifle
    /// split off soldier_skinned[_b]); empty: the merged soldiers.</summary>
    public Dictionary<string, HeldWeapon> HeldWeapons { get; init; } = [];
    /// <summary>The squad's ragdoll falls, baked at load (none without the squad).</summary>
    public SquadFalls Falls { get; init; } = SquadFalls.None;
    /// <summary>The driving tank and the troop carrier (task 5; none with the animated squad off).</summary>
    public IReadOnlyList<VehicleUnit> Vehicles { get; init; } = [];

    /// <param name="benchBlasts">Above 0: that many hero-sized blasts at once instead of the look-test set.</param>
    /// <param name="animated">Load and place the animated squad (off: the stage 1 scene exactly, with its statues).</param>
    /// <param name="crowd">Above 0: that many soldiers (<see cref="Squad.Crowd"/>) instead of the look-test squad;
    /// <see cref="Cli.LineupSoldiers"/>: the kit variants in a row.</param>
    /// <param name="events">Named timeline (<see cref="Showcase"/>): "look" (the look-test scene) or a comparison scene.</param>
    /// <param name="fx">Forces every derived blast onto one volume system (comparisons); null = the munition table's split.</param>
    /// <param name="splitWeapons">Draw each soldier as body plus held weapon (the rifle split off the shipped soldier and
    /// attached to his Rifle joint); false: the merged soldier as before (comparisons).</param>
    public static LookTestAssets Load(int benchBlasts = 0, bool animated = true, int crowd = 0, string? events = null, BlastSystem? fx = null,
        bool splitWeapons = true)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var terrain = LookTest.CreateTerrain();
        var scene = LookTestScene.Build(terrain, LookTest.Seed);
        if (animated)
            scene = scene.WithoutSoldiers().WithoutTank(); // the animated squad and the driving tank take the statues' place
        Startup.Step("ground and scene layout", watch);
        var modelFolder = Path.Combine(AssetFolder.Find(), "models");
        var models = scene.ModelNames.Concat(LookTestScene.Revetments).Append("duckboard").Distinct()
            .ToDictionary(n => n, n => GlbLoader.Load(Path.Combine(modelFolder, n + ".glb")));
        var dressing = TrenchDressing.Build(terrain, LookTestScene.Revetments.Select(n => models[n]).ToList(), models["duckboard"], LookTest.Seed);
        var wires = LookTestScene.WireModel(scene.Wires);
        Startup.Step("models", watch);

        // The animated squad: the skinned soldier and every clip it plays, checked against its skeleton (a missing or
        // damaged file is an AssetException naming it).
        var soldiers = new Dictionary<string, IReadOnlyList<Model>>();
        var held = new Dictionary<string, HeldWeapon>();
        var clips = new Dictionary<string, AnimClip>();
        Squad? squad = null;
        var falls = SquadFalls.None;
        IReadOnlyList<VehicleUnit> vehicles = [];
        if (animated)
        {
            VehicleRig Rig(string name) => new(GlbLoader.Load(Path.Combine(modelFolder, name + ".glb")),
                VehicleSpec.Load(Path.Combine(modelFolder, name + ".vehicle.json")));
            var tank = Rig("tank");
            var carrier = Rig("carrier");
            foreach (var rig in new[] { tank, carrier })
                foreach (var part in rig.Skinned.Lods[0].Parts)
                    MeshPass.MaterialFor(rig.Skinned, part.Material); // a material outside the library stops here
            vehicles = LookTestVehicles.Build(terrain, tank, carrier);
            Startup.Step("vehicles (tank, troop carrier)", watch);
            foreach (var (faction, file) in new[] { ("a", "soldier_skinned.glb"), ("b", "soldier_skinned_b.glb") })
            {
                var soldier = GlbLoader.Load(Path.Combine(modelFolder, file));
                if (soldier.Skeleton is null)
                    throw new AssetException(soldier.Path, "the soldier has no skin (rebuild it with tools/blender/export_clips.py)");
                foreach (var part in soldier.Lods[0].Parts)
                    MeshPass.MaterialFor(soldier, part.Material); // a material outside the library stops here, before the GPU
                if (splitWeapons)
                {
                    var (body, weapon) = HeldWeapon.Split(soldier, WeaponSpec.ShippedRifle(faction == "b" ? Weapons.RifleB.Id : Weapons.RifleA.Id));
                    soldier = body;
                    held[faction] = weapon;
                }
                soldiers[faction] = SoldierKit.Variants(soldier);
            }
            // Every clip the squad can play, checked against the skeleton (a missing or damaged file names itself).
            foreach (var name in new[] { "idle_ready", "run", "crouch_walk", "kneel_aim", "kneel_fire", "prone_aim", "prone_crawl",
                         "to_prone", "from_prone", "dive", "throw_grenade" })
            {
                var clip = ClipLibrary.Get(name);
                soldiers["a"][0].Skeleton!.Require(clip, Path.Combine(AssetFolder.Find(), "anim", name + ".wlanim"));
                clips[name] = clip;
            }
            squad = crowd == Cli.LineupSoldiers ? Squad.Lineup() : crowd > 0 ? Squad.Crowd(terrain, scene, crowd, vehicles)
                : Squad.LookTest(terrain, scene, vehicles);
            Startup.Step($"animated soldiers ({squad.Tracks.Count}, {soldiers["a"].Count} kit variants per faction)", watch);
        }
        // The timeline: the look-test script (or a named showcase), its vehicle-attached events placed where the vehicles
        // are at that time; then the volumes, lights and debris its events need, from the munition table.
        var timeline = Showcase.Timeline(events ?? "look");
        var units2 = vehicles;
        timeline = units2.Count > 0
            ? timeline.Bind((name, t) => VehicleAt(units2, name, t, terrain.Height), terrain.Height)
            : timeline.With(timeline.Events.Where(e => e.Attach is null));
        // The marks the battle leaves (craters at their impacts, ruts, footprints, the burning wreck): the ground is a
        // function of time from here on, for drawing, grounding, falls and debris alike.
        terrain.Marks = GroundMarks.Build(terrain, timeline, squad?.Tracks ?? [], ClipLibrary.Get, vehicles, GroundMarks.Anchors(scene));
        Startup.Step($"ground marks ({terrain.Marks.Marks.Count(m => m.Kind == MarkKind.Crater)} craters, {terrain.Marks.Marks.Count} marks)", watch);
        // Gunfire (task 8): every rifle round from the firing clip's recoil frames, every vehicle round from its script,
        // as timeline events (muzzle, barrel, weapon, tracer or not), so flashes, tracers and later sound read one script.
        if (squad is not null && soldiers.Count > 0)
        {
            var shots = Gunfire.RifleShots(squad.Tracks, soldiers["a"][0].Skeleton!, ClipLibrary.Get, terrain.HeightFunc, timeline.LoopStart, timeline.LoopEnd,
                    t => held.GetValueOrDefault(t.Faction)?.Spec)
                .Concat(Gunfire.VehicleShots(vehicles, terrain.HeightFunc, timeline.LoopStart, timeline.LoopEnd)).ToList();
            timeline = timeline.With(timeline.Events.Concat(shots));
            Startup.Step($"gunfire ({string.Join(", ", Gunfire.Count(shots).Select(c => $"{c.Weapon} {c.Rounds} rounds / {c.Tracers} tracers"))})", watch);
        }
        if (squad is not null && soldiers.Count > 0)
        {
            var units = vehicles;
            falls = SquadFalls.Bake(squad.Tracks, soldiers["a"][0].Skeleton!, ClipLibrary.Get, terrain.HeightFunc,
                () => units.SelectMany(v => new VehicleObstacleSource(v.Rig, v.Script, terrain.Height).Obstacles()).ToList(),
                t => held.GetValueOrDefault(t.Faction)?.Spec.Capsule);
            if (falls.Count > 0)
                Startup.Step($"ragdoll falls ({falls.Count} baked in {falls.BakeTime.TotalMilliseconds:F0} ms)", watch);
        }
        var volumeFolder = Path.Combine(AssetFolder.Find(), "volumes");
        var volumes = new List<(string, string, VolumeSequence)>();
        IReadOnlyList<VolumeInstance> blasts;
        IReadOnlyList<(VolumeInstance, Particle[], float?)>? debris = null;
        if (benchBlasts > 0)
        {
            var path = Path.Combine(volumeFolder, LookTestBlasts.Blast + ".wlvol");
            volumes.Add((LookTestBlasts.Blast, path, VolumeAsset.Read(path)));
            blasts = LookTestBlasts.Bench(terrain.Height, benchBlasts);
        }
        else
        {
            var needed = Impacts.Build(timeline, terrain.Height, _ => 1f, fx, debris: false).Assets.ToList();
            var lives = new Dictionary<string, float>();
            var dynamicWatch = System.Diagnostics.Stopwatch.StartNew();
            var dynamicCount = 0;
            foreach (var name in needed.Where(n => !DynamicBlasts.IsDynamic(n)))
            {
                var path = Path.Combine(volumeFolder, name + ".wlvol");
                var seq = VolumeAsset.Read(path);
                volumes.Add((name, path, seq));
                lives[name] = seq.FrameCount / seq.Fps;
            }
            Startup.Step($"explosion volumes ({volumes.Count} made in advance)", watch);
            foreach (var name in needed.Where(DynamicBlasts.IsDynamic))
            {
                var (seq, cached) = DynamicFx.Load(name);
                volumes.Add((name, DynamicFx.CachePath(name), seq));
                lives[name] = seq.FrameCount / seq.Fps;
                dynamicCount += cached ? 0 : 1;
            }
            if (needed.Any(DynamicBlasts.IsDynamic))
            {
                DynamicLoadSeconds = dynamicWatch.Elapsed.TotalSeconds;
                Startup.Step($"dynamic small blasts ({needed.Count(DynamicBlasts.IsDynamic)}, {dynamicCount} simulated, the rest from the cache)", watch);
            }
            var set = Impacts.Build(timeline, terrain.Height, n => lives[n], fx, groundAt: terrain.HeightFunc);
            blasts = set.Volumes;
            debris = set.Debris;
        }
        return new LookTestAssets
        {
            Terrain = terrain, Scene = scene, Models = models, Dressing = dressing, Wires = wires, Volumes = volumes, Blasts = blasts,
            Soldiers = soldiers, HeldWeapons = held, Clips = clips, Squad = squad, Falls = falls, Vehicles = vehicles, Timeline = timeline, Debris = debris,
        };
    }

    /// <summary>Seconds the last load spent on dynamic blasts (simulating or reading the cache).</summary>
    public static double DynamicLoadSeconds { get; private set; }

    /// <summary>Where a vehicle (or its muzzle, "tank.muzzle") is at a time, and which way it points.</summary>
    private static (System.Numerics.Vector3, System.Numerics.Vector3)? VehicleAt(IReadOnlyList<VehicleUnit> units, string name, float time,
        Func<float, float, float> ground)
    {
        var parts = name.Split('.');
        var unit = units.FirstOrDefault(u => u.Name == parts[0]);
        if (unit is null)
            return null;
        var state = TankDrive.At(unit.Script, time, ground);
        if (parts.Length > 1 && parts[1] == "muzzle")
        {
            var gun = unit.Rig.JointWorld(state, unit.Rig.Spec.Gun);
            return (unit.Rig.MuzzleWorld(state), System.Numerics.Vector3.Normalize(System.Numerics.Vector3.TransformNormal(System.Numerics.Vector3.UnitX, gun)));
        }
        return (state.Chassis.Translation, System.Numerics.Vector3.Zero);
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
    /// <summary>Rocket trails and gunfire (null with particles off).</summary>
    public TrailPass? Trails { get; }
    public bool ParticlesOn { get; }
    public Terrain Terrain { get; }
    public Timeline Timeline { get; }
    public int Width => Renderer.Output.Width;
    public int Height => Renderer.Output.Height;
    public float Aspect => Width / (float)Height;

    public LookTestWorld(GpuContext gpu, LookTestAssets assets, int width, int height, Quality quality, bool particles)
    {
        Terrain = assets.Terrain;
        Timeline = assets.Timeline;
        ParticlesOn = particles;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Renderer = new FrameRenderer(gpu, width, height, assets.Terrain, quality);
            Startup.Step("renderer, ground textures and shaders", watch);
            Volumes = new VolumePass(gpu, Renderer.Lighting, Renderer.Scene, assets.Volumes.ConvertAll(v => (v.Item1, v.Item2, (Func<VolumeSequence>)(() => v.Item3))), quality.VolumeDivisor);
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
            Console.WriteLine(Meshes.TextureSummary);
            Renderer.Opaque.Add(Meshes);
            Renderer.Casters.Add(Meshes);
            Skinned = new SkinnedMeshPass(gpu, Renderer.Lighting, Meshes);
            Renderer.Opaque.Add(Skinned);
            Renderer.Casters.Add(Skinned);
            Renderer.Moving.Add(Skinned);
            _clips = assets.Clips;
            _falls = assets.Falls;
            if (assets.Squad is { } squad && assets.Soldiers.Count > 0)
            {
                _tracks = squad.Tracks;
                // Each kit variant and its distance LOD is a model of its own: [faction a variants, a LODs, b variants, b LODs].
                foreach (var faction in new[] { "a", "b" })
                {
                    var variants = assets.Soldiers[faction];
                    _models.AddRange(variants);
                    _models.AddRange(variants.Select(v => SoldierKit.DistanceLod(v)));
                }
                _variantCount = assets.Soldiers["a"].Count;
                _skeleton = _models[0].Skeleton!;
                var joints = _skeleton.Names.Length;
                // Held weapons (task 2): [faction a near, a far, b near, b far], each with its own one-matrix-per-pose palette.
                if (assets.HeldWeapons.Count > 0)
                {
                    _weapons = new HeldWeapon[2];
                    for (var f = 0; f < 2; f++)
                    {
                        var w = assets.HeldWeapons[f == 0 ? "a" : "b"];
                        _weapons[f] = w;
                        _weaponModels.Add(w.Model);
                        _weaponModels.Add(w.FarModel);
                    }
                    _weaponPalettes = _weaponModels.Select(_ => new List<Matrix4x4>()).ToArray();
                    _weaponGroups = _weaponModels.Select(_ => new List<SkinnedInstance>()).ToArray();
                    _attach = Array.IndexOf(_skeleton.Names, _weapons[0].Spec.Attach);
                }
                _poses = _tracks.Select(_ => new Pose(joints)).ToArray();
                _previousPoses = _tracks.Select(_ => new Pose(joints)).ToArray();
                _scratch = new Pose(joints);
                _palettes = _models.Select(_ => new List<Matrix4x4>()).ToArray();
                _groups = _models.Select(_ => new List<SkinnedInstance>()).ToArray();
                _instances = new SkinnedInstance[_tracks.Count];
                _matrices = new Matrix4x4[joints];
            }
            _vehicles = assets.Vehicles;
            _vehicleJoints = _vehicles.Select(v => new Matrix4x4[v.Rig.JointCount]).ToArray();
            _vehiclePalettes = _vehicles.Select(v => new Matrix4x4[2 * v.Rig.JointCount]).ToArray();
            Particles = new ParticlePass(gpu, Renderer.Lighting, Renderer.Scene) { Aspect = Aspect };
            if (particles)
            {
                foreach (var v in _vehicles)
                    Particles.Sources.Add(new VehicleParticles(v, assets.Terrain.Height));
                // Rocket trails, backblast, muzzle flashes, tracers and strikes (task 8), and the flashes' lights.
                Trails = TrailPass.For(assets.Timeline, assets.Terrain.HeightFunc, assets.Terrain.Height, Vector3.Normalize(Renderer.Sun.Direction));
                Particles.Sources.Add(Trails);
                Renderer.Lights.Add(Trails);
                if (assets.Debris is { } debris)
                    foreach (var (instance, parts, rate) in debris)
                        Particles.Blasts.Add(new ParticleBlast(instance, Volumes.AssetFor(instance).Life, parts, rate));
                else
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
    /// <summary>Every soldier's instance in the last frame drawn (checks), in track order.</summary>
    public IReadOnlyList<SkinnedInstance> LastSoldiers => _instances;
    /// <summary>Soldiers drawn with the distance LOD in the last frame.</summary>
    public int LastFarSoldiers { get; private set; }

    /// <summary>A soldier shorter than this on screen (pixels) is drawn with the distance LOD.</summary>
    public const float FarLodPixels = 60f;
    /// <summary>Standing height used for that test (metres).</summary>
    private const float SoldierHeight = 1.8f;

    private readonly Dictionary<string, AnimClip> _clips = [];
    private readonly SquadFalls _falls = SquadFalls.None;
    private readonly IReadOnlyList<SoldierTrack> _tracks = [];
    private readonly List<Model> _models = [];
    private readonly int _variantCount;
    private readonly Anim.Skeleton? _skeleton;
    private readonly Pose[] _poses = [], _previousPoses = [];
    private readonly Pose? _scratch;
    private readonly List<Matrix4x4>[] _palettes = [];
    private readonly List<SkinnedInstance>[] _groups = [];
    private readonly SkinnedInstance[] _instances = [];
    private readonly Matrix4x4[] _matrices = [];
    private readonly Matrix4x4[] _jointMatrices = new Matrix4x4[Anim.AnimClip.MaxBones];
    private readonly HeldWeapon[]? _weapons;
    private readonly List<Model> _weaponModels = [];
    private readonly List<Matrix4x4>[] _weaponPalettes = [];
    private readonly List<SkinnedInstance>[] _weaponGroups = [];
    private readonly int _attach = -1;

    private readonly IReadOnlyList<VehicleUnit> _vehicles = [];
    private readonly Matrix4x4[][] _vehicleJoints = [], _vehiclePalettes = [];

    /// <summary>The vehicles' states in the last frame drawn (checks).</summary>
    public IReadOnlyList<TankState> LastVehicles => _lastVehicles;
    private readonly List<TankState> _lastVehicles = [];

    private AnimClip ClipNamed(string name) => _clips[name];

    /// <summary>Each vehicle at this frame's time and last frame's (velocity), drawn through the skinned pass.</summary>
    private void PoseVehicles(float time, float? previousTime)
    {
        _lastVehicles.Clear();
        for (var i = 0; i < _vehicles.Count; i++)
        {
            var v = _vehicles[i];
            var n = v.Rig.JointCount;
            var now = TankDrive.At(v.Script, time, Terrain.HeightFunc(time));
            var before = previousTime is { } pt ? TankDrive.At(v.Script, pt, Terrain.HeightFunc(pt)) : now;
            _lastVehicles.Add(now);
            var palette = _vehiclePalettes[i];
            v.Rig.SkinMatrices(now, _vehicleJoints[i], palette.AsSpan(0, n));
            v.Rig.SkinMatrices(before, _vehicleJoints[i], palette.AsSpan(n, n));
            var previous = before.Chassis;
            previous.Translation += TestPreviousOffset;
            var instance = new SkinnedInstance(now.Chassis, previous, 0, 1, new Vector4(0.5f, 0f, 1f, 0.35f), v.Rig.CullCentre, v.Rig.CullRadius);
            Skinned.Draw(v.Rig.Skinned, [instance], palette);
        }
    }

    /// <summary>
    /// Draws one frame for <paramref name="camera"/> at scene <paramref name="time"/>. The soldiers play at
    /// <paramref name="soldierTime"/> (default: the same time; the window gives them a clock that does not wrap with
    /// the explosion loop). <paramref name="previousTime"/> is the soldiers' time in the frame TAA blends with (null:
    /// none, a cut or a still capture): their last-frame poses for the velocity target are sampled at that time, never
    /// taken from what was drawn before, so a capture repeats exactly.
    /// </summary>
    public void Render(OrbitCamera camera, float time, int frameIndex, PostSettings post,
        Action<Brutal.VulkanApi.CommandBuffer>? afterPost = null, PresentSync? sync = null, float? previousTime = null,
        float? soldierTime = null)
    {
        // One time for everything, wrapped into the timeline's loop (a wrap between frames is a cut: no previous pose).
        var w = Timeline.Wrap(time);
        if (previousTime is { } p)
            previousTime = Timeline.Wrap(p) is var pw && pw <= w && w - pw < 1f ? pw : null;
        soldierTime = soldierTime is { } st ? Timeline.Wrap(st) : w;
        time = w;
        Particles.Camera = camera;
        Particles.SourceTime = soldierTime ?? time;
        PoseSquad(camera, soldierTime ?? time, previousTime);
        PoseVehicles(soldierTime ?? time, previousTime);
        Renderer.Render(camera, time, frameIndex, post, afterPost, sync);
    }

    /// <summary>This frame's and last frame's pose of every soldier, grouped by the model (kit variant, near or far) he is
    /// drawn with; each model gets its own bone palette.</summary>
    private void PoseSquad(OrbitCamera camera, float time, float? previousTime)
    {
        if (_tracks.Count == 0)
            return;
        var skeleton = _skeleton!;
        var joints = skeleton.Names.Length;
        var eye = camera.Position(Aspect);
        var pixelsPerRadian = Height / 2f / MathF.Tan(OrbitCamera.VerticalFovDeg * MathF.PI / 360f);
        foreach (var g in _groups)
            g.Clear();
        foreach (var p in _palettes)
            p.Clear();
        foreach (var g in _weaponGroups)
            g.Clear();
        foreach (var p in _weaponPalettes)
            p.Clear();
        var far = 0;
        var ground = Terrain.HeightFunc(time);
        for (var k = 0; k < _tracks.Count; k++)
        {
            var track = _tracks[k];
            // Killed or thrown soldiers play their baked ragdoll fall (in the frame he had when it began).
            var now = Locomotion.At(track, time, ClipNamed, ground);
            var before = previousTime is { } t ? Locomotion.At(track, t, ClipNamed, Terrain.HeightFunc(t)) : now;
            var falling = _falls.TryPose(track, time, _poses[k], out var model);
            if (!falling)
            {
                model = Locomotion.Model(now);
                Locomotion.Pose(now, ClipNamed, _poses[k], _scratch!);
            }
            var previousModel = model;
            if (previousTime is { } pt && !_falls.TryPose(track, pt, _previousPoses[k], out previousModel))
            {
                previousModel = Locomotion.Model(before);
                Locomotion.Pose(before, ClipNamed, _previousPoses[k], _scratch!);
            }
            previousModel.Translation += TestPreviousOffset;
            var centre = falling ? Vector3.Transform(_poses[k].Root, model) : now.Position + new Vector3(0f, 0.9f, 0f);
            var distance = Vector3.Distance(eye, centre);
            var isFar = SoldierHeight * pixelsPerRadian / MathF.Max(distance, 0.1f) < FarLodPixels;
            far += isFar ? 1 : 0;
            var index = (track.Faction == "b" ? 2 : 0) * _variantCount + (isFar ? _variantCount : 0) + track.Variant % _variantCount;
            var palette = _palettes[index];
            var poseIndex = palette.Count / joints;
            var weaponIndex = (track.Faction == "b" ? 2 : 0) + (isFar ? 1 : 0);
            var weaponPalette = _weapons is null ? null : _weaponPalettes[weaponIndex];
            var weaponPose = weaponPalette?.Count ?? 0;
            AddPose(palette, skeleton, _poses[k], weaponPalette, track.Faction == "b" ? 1 : 0);
            if (previousTime is not null)
                AddPose(palette, skeleton, _previousPoses[k], weaponPalette, track.Faction == "b" ? 1 : 0);
            var previousIndex = previousTime is null ? poseIndex : poseIndex + 1;
            _instances[k] = new SkinnedInstance(model, previousModel, poseIndex, previousIndex, SoldierKit.InstanceParams(track.Id),
                falling ? _poses[k].Root : null);
            _groups[index].Add(_instances[k]);
            if (weaponPalette is not null)
                _weaponGroups[weaponIndex].Add(_instances[k] with { PoseIndex = weaponPose, PrevPoseIndex = previousTime is null ? weaponPose : weaponPose + 1 });
        }
        LastFarSoldiers = far;
        for (var m = 0; m < _models.Count; m++)
            Skinned.Draw(_models[m], System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_groups[m]),
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_palettes[m]));
        for (var m = 0; m < _weaponModels.Count; m++)
            Skinned.Draw(_weaponModels[m], System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_weaponGroups[m]),
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_weaponPalettes[m]));
    }

    /// <summary>One pose's skinning matrices into the body's palette and, with a held weapon, its matrix (from the
    /// attach joint, the same model-space joint matrix the merged soldier was skinned with) into the weapon's.</summary>
    private void AddPose(List<Matrix4x4> palette, Anim.Skeleton skeleton, Pose pose, List<Matrix4x4>? weaponPalette = null, int faction = 0)
    {
        Pose.SkinMatrices(skeleton, pose, _matrices);
        palette.AddRange(_matrices);
        if (weaponPalette is null)
            return;
        var joints = _jointMatrices.AsSpan(0, skeleton.Names.Length);
        Pose.ModelMatrices(skeleton, pose, joints);
        weaponPalette.Add(_weapons![faction].SkinMatrix(joints[_attach]));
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
