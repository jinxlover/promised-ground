using System.Globalization;
using System.Numerics;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Scene;

namespace Dirtside;

/// <summary>What one <c>--inspect</c> run renders (see <see cref="Inspect"/>).</summary>
/// <param name="State">intact, damaged or burnt: which state parts of a split model (vehicles) are shown.</param>
/// <param name="View">close (four turns up close) or game (the default game camera).</param>
/// <param name="OutDir">Folder the PNGs are written to (created).</param>
/// <param name="Pose">The clip or still pose (assets/anim/poses) the inspected body or a weapon's holder takes (its first frame).</param>
public record InspectOptions(string ModelPath, string State = "intact", string View = "close", string OutDir = "",
    int Width = 1920, int Height = 1080, string Quality = "normal", string Pose = "idle_ready");

/// <summary>
/// The texture checker's tool: one model in the real renderer, on the look-test snow field under the look-test sun,
/// nothing else in the scene but a soldier for scale. Close: four turns of the model (0, 90, 180, 270 degrees) up
/// close, the sun over the camera's left shoulder, depth of field off. Game: the default game camera (the window's
/// "wide" framing: yaw 0, pitch 40, 70 m across) centred on the model. A skinned model (a soldier body) stands in
/// the first frame of idle_ready (or <c>--pose</c>, on its seat when the still pose declares one); a <c>weapon_*</c>
/// model is held as the game holds it (<see cref="HeldWeapon"/>, with its .weapon.json hold offset) by the shipped
/// soldier with his own rifle split off; anything else stands on the ground at its origin.
/// </summary>
public static class Inspect
{
    public static readonly string[] States = ["intact", "damaged", "burnt"];
    public static readonly int[] Turns = [0, 90, 180, 270];
    /// <summary>Close views look from here: the look-test sun is then in front of the model and to the camera's left.</summary>
    public const float CloseYawDeg = -106.5f, ClosePitchDeg = 28f;

    /// <summary>The default output folder: E:\Dirtside-data\out\inspect when that drive folder exists, else ./inspect.</summary>
    public static string DefaultOutDir() =>
        Directory.Exists(@"E:\Dirtside-data") ? @"E:\Dirtside-data\out\inspect" : Path.GetFullPath("inspect");

    /// <summary>
    /// Parses <c>--inspect &lt;glb&gt; [--state intact|damaged|burnt] [--view close|game] [--out FOLDER] [--width N]
    /// [--height N] [--quality NAME] [--pose NAME]</c>. Throws <see cref="ArgumentException"/> for anything else.
    /// </summary>
    public static InspectOptions Parse(string[] args)
    {
        string? model = null;
        var o = new InspectOptions("");
        for (var i = 0; i < args.Length; i += 2)
        {
            var flag = args[i];
            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"{flag} needs a value.");
            var value = args[i + 1];
            o = flag switch
            {
                "--inspect" => o with { ModelPath = model = value },
                "--state" => o with { State = States.Contains(value) ? value : throw new ArgumentException($"--state must be intact, damaged or burnt, not '{value}'.") },
                "--view" => o with { View = value is "close" or "game" ? value : throw new ArgumentException($"--view must be close or game, not '{value}'.") },
                "--out" => o with { OutDir = value },
                "--width" => o with { Width = Size(flag, value) },
                "--height" => o with { Height = Size(flag, value) },
                "--quality" => o with { Quality = value },
                "--pose" => o with { Pose = value },
                _ => throw new ArgumentException($"Unknown option {flag} for --inspect (use --state, --view, --out, --width, --height, --quality, --pose)."),
            };
        }
        if (model is null)
            throw new ArgumentException("--inspect needs a .glb file.");
        return o.OutDir.Length == 0 ? o with { OutDir = DefaultOutDir() } : o;

        static int Size(string flag, string value) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 16 && n <= 8192
                ? n : throw new ArgumentException($"{flag} must be a whole number from 16 to 8192, not '{value}'.");
    }

    /// <summary>
    /// The model as drawn in one state. A model split into named parts (vehicles) is put together from its nodes:
    /// a part <c>X_Damaged</c> / <c>X_Burnt</c> replaces <c>X</c> in that state (X is kept when the state has no copy of
    /// it), and state parts are left out of the others. Nodes under a LOD1+ node are left out. Other models are
    /// returned as they are; asking for damaged or burnt on a model without such parts is an <see cref="ArgumentException"/>.
    /// </summary>
    public static Model ForState(Model model, string state)
    {
        var suffix = state switch { "intact" => "", "damaged" => "_Damaged", "burnt" => "_Burnt", _ => throw new ArgumentException($"Unknown state '{state}'.") };
        var nodes = model.Nodes;
        var hasParts = nodes.Any(n => n.Parts.Count > 0);
        var hasState = suffix.Length > 0 && nodes.Any(n => n.Name.EndsWith(suffix, StringComparison.Ordinal));
        if (suffix.Length > 0 && !hasState)
            throw new ArgumentException($"{model.Name} has no {suffix} parts, so it has no {state} state.");
        if (!hasParts)
            return model;

        var world = new Matrix4x4[nodes.Count];
        var farLod = new bool[nodes.Count];
        for (var i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            world[i] = n.Parent < 0 ? n.Local : n.Local * world[n.Parent];
            farLod[i] = (n.Parent >= 0 && farLod[n.Parent]) || IsFarLod(n.Name);
        }
        var names = nodes.Select(n => n.Name).ToHashSet();
        var parts = new List<ModelPart>();
        for (var i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (farLod[i] || n.Parts.Count == 0)
                continue;
            var isState = n.Name.EndsWith("_Damaged", StringComparison.Ordinal) || n.Name.EndsWith("_Burnt", StringComparison.Ordinal);
            bool keep = suffix.Length == 0
                ? !isState
                : isState ? n.Name.EndsWith(suffix, StringComparison.Ordinal) : !names.Contains(n.Name + suffix);
            if (!keep)
                continue;
            Matrix4x4.Invert(world[i], out var inverse);
            var normalMatrix = Matrix4x4.Transpose(inverse);
            foreach (var p in n.Parts)
            {
                var vertices = p.Vertices.Select(v => v with
                {
                    Position = Vector3.Transform(v.Position, world[i]),
                    Normal = Vector3.Normalize(Vector3.TransformNormal(v.Normal, normalMatrix)),
                    Tangent = new Vector4(SafeNormalize(Vector3.TransformNormal(new Vector3(v.Tangent.X, v.Tangent.Y, v.Tangent.Z), world[i])), v.Tangent.W),
                }).ToArray();
                parts.Add(new ModelPart(p.Material, vertices, p.Indices));
            }
        }
        return WithPath(Model.FromParts(model.Name, model.Materials, parts), model.Path);

        static bool IsFarLod(string name) => name.StartsWith("LOD", StringComparison.Ordinal) && int.TryParse(name.AsSpan(3), out var l) && l > 0;
        static Vector3 SafeNormalize(Vector3 v) => v.LengthSquared() > 1e-12f ? Vector3.Normalize(v) : Vector3.UnitX;
    }

    /// <summary>The same model under another file path (own sets are found by the model's file name).</summary>
    public static Model WithPath(Model m, string path) => new()
    {
        Path = path, Materials = m.Materials, Lods = m.Lods, BoundsMin = m.BoundsMin, BoundsMax = m.BoundsMax, Radius = m.Radius,
        Skeleton = m.Skeleton, Nodes = m.Nodes,
    };

    /// <summary>The seat a still pose declares, as a plank box in the soldier's model frame (top at the seat height).</summary>
    public static Model SeatBox(StaticPose.Seat seat)
    {
        var min = new Vector3(seat.Back, 0f, -seat.HalfWidth);
        var max = new Vector3(seat.Front, seat.Height, seat.HalfWidth);
        var vertices = new List<MeshVertex>();
        var indices = new List<uint>();
        void Face(Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var at = (uint)vertices.Count;
            var t = Vector3.Normalize(b - a);
            foreach (var p in new[] { a, b, c, d })
                vertices.Add(new MeshVertex { Position = p, Normal = n, Tangent = new Vector4(t, 1f), Uv = new Vector2(Vector3.Dot(p, t), p.Y + p.Z), Color = new Vector4(0f, 0f, 1f, 1f) });
            // Wound counter-clockwise seen from outside (n).
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f)
                indices.AddRange([at, at + 1, at + 2, at, at + 2, at + 3]);
            else
                indices.AddRange([at, at + 2, at + 1, at, at + 3, at + 2]);
        }
        static Vector3 P(float x, float y, float z) => new(x, y, z);
        Face(Vector3.UnitY, P(min.X, max.Y, min.Z), P(max.X, max.Y, min.Z), P(max.X, max.Y, max.Z), P(min.X, max.Y, max.Z));
        Face(Vector3.UnitX, P(max.X, min.Y, min.Z), P(max.X, min.Y, max.Z), P(max.X, max.Y, max.Z), P(max.X, max.Y, min.Z));
        Face(-Vector3.UnitX, P(min.X, min.Y, max.Z), P(min.X, min.Y, min.Z), P(min.X, max.Y, min.Z), P(min.X, max.Y, max.Z));
        Face(Vector3.UnitZ, P(max.X, min.Y, max.Z), P(min.X, min.Y, max.Z), P(min.X, max.Y, max.Z), P(max.X, max.Y, max.Z));
        Face(-Vector3.UnitZ, P(min.X, min.Y, min.Z), P(max.X, min.Y, min.Z), P(max.X, max.Y, min.Z), P(min.X, max.Y, min.Z));
        return Model.FromParts("seat", [new ModelMaterial("planks", Vector4.One, 1f, 0f, false, 0.5f, false)],
            [new ModelPart(0, vertices.ToArray(), indices.ToArray())]);
    }

    /// <summary>The flattest open snow of the look-test terrain near the middle: 8 m (the most DistanceToTrench reports) from
    /// the trenches, 12 m from the pit,
    /// 8 m clear of the old craters and the tank's ruts.</summary>
    public static Vector2 Spot(Terrain terrain)
    {
        var best = Vector2.Zero;
        var bestScore = float.MaxValue;
        for (var x = -80f; x <= 80f; x += 2f)
        for (var z = -60f; z <= 60f; z += 2f)
        {
            var p = new Vector2(x, z);
            if (terrain.DistanceToTrench(x, z) < 8f || Vector2.Distance(p, terrain.PitCentre) < 12f
                || terrain.Craters.Any(c => Vector2.Distance(p, c.Centre) < c.Radius + 8f)
                || terrain.RutPath.Any(r => Vector2.Distance(p, r) < 8f))
                continue;
            var h = terrain.Height(x, z);
            var slope = 0f;
            foreach (var (dx, dz) in new[] { (3f, 0f), (-3f, 0f), (0f, 3f), (0f, -3f), (6f, 0f), (-6f, 0f), (0f, 6f), (0f, -6f) })
                slope = MathF.Max(slope, MathF.Abs(terrain.Height(x + dx, z + dz) - h));
            var score = slope + 0.002f * (x * x + z * z) / 100f;
            if (score < bestScore)
            {
                bestScore = score;
                best = new Vector2(x, z);
            }
        }
        return best;
    }

    public static int Run(InspectOptions o)
    {
        var quality = Render.Quality.Parse(o.Quality);
        var loadWatch = System.Diagnostics.Stopwatch.StartNew();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var path = Path.GetFullPath(o.ModelPath);
        var raw = GlbLoader.Load(path);
        var model = ForState(raw, o.State);
        foreach (var part in model.Lods[0].Parts)
            MeshPass.MaterialFor(model, part.Material); // bad material or missing own map stops here, before the GPU
        var isWeapon = model.Name.StartsWith("weapon_", StringComparison.Ordinal);
        var modelFolder = Path.Combine(AssetFolder.Find(), "models");
        var soldier = GlbLoader.Load(Path.Combine(modelFolder, "soldier_skinned.glb"));
        var skeleton = soldier.Skeleton ?? throw new AssetException(soldier.Path, "the soldier has no skin");
        var rifle = Array.IndexOf(skeleton.Names, Ragdoll.RifleBone);
        if (rifle < 0)
            throw new AssetException(soldier.Path, "the soldier has no Rifle joint");
        var idle = ClipLibrary.Get("idle_ready");
        skeleton.Require(idle, Path.Combine(AssetFolder.Find(), "anim", "idle_ready.wlanim"));
        // A weapon is held as the game holds it (HeldWeapon: its sidecar's hold offset, if it has one) by the shipped
        // soldier with his own rifle split off.
        HeldWeapon? weapon = null;
        var holder = soldier;
        if (isWeapon)
        {
            var sidecar = Path.ChangeExtension(path, ".weapon.json");
            var spec = File.Exists(sidecar) ? WeaponSpec.Load(sidecar)
                : WeaponSpec.ShippedRifle("rifle_a") with { Id = model.Name, Model = Path.GetFileName(path), ShippedCapsule = null };
            weapon = HeldWeapon.Rigid(model, spec);
            holder = HeldWeapon.Split(soldier, WeaponSpec.ShippedRifle("rifle_a")).Body;
            Console.WriteLine(File.Exists(sidecar) ? $"Weapon data: {sidecar}" : "Weapon data: none (no .weapon.json): held without a hold offset");
        }
        // The pose of the inspected body or the weapon's holder: a clip's or still pose's first frame (default idle_ready).
        var poseClip = ClipLibrary.Get(o.Pose);
        skeleton.Require(poseClip, o.Pose);
        var seat = File.Exists(Path.Combine(StaticPose.Folder, o.Pose + ".json")) ? StaticPose.SeatOf(o.Pose) : null;

        var terrain = Terrain.Generate(LookTest.Seed);
        var spot = Spot(terrain);
        var ground = terrain.Height(spot.X, spot.Y);
        Startup.Step($"{model.Name} ({o.State}, {model.Lods[0].TriangleCount} triangles), the soldier and the ground", watch);

        // Poses stand on the spot (the clip's own sideways root kept out): the scale soldier in idle_ready, the subject in o.Pose.
        static Matrix4x4[] Palette(Skeleton s, AnimClip clip, Matrix4x4[]? joints = null)
        {
            var pose = new Pose(s.Names.Length);
            Pose.Sample(clip, 0f, pose);
            pose.Root = new Vector3(0f, pose.Root.Y, 0f);
            if (joints is not null)
                Pose.ModelMatrices(s, pose, joints);
            var result = new Matrix4x4[s.Names.Length];
            Pose.SkinMatrices(s, pose, result);
            return result;
        }
        var palette = Palette(skeleton, idle);
        var joints = new Matrix4x4[skeleton.Names.Length];
        var holderPalette = Palette(skeleton, poseClip, joints);
        Matrix4x4[]? bodyPalette = null;
        if (model.Skeleton is { } bodySkeleton)
        {
            if (bodySkeleton.Names.Length != skeleton.Names.Length || !bodySkeleton.Names.SequenceEqual(skeleton.Names))
            {
                // Any other body (docs/BODIES.md) stands in its own clip: <kind>_idle, or <kind>_<pose>.
                var ownPath = Path.Combine(AssetFolder.Find(), "anim", $"{model.Name}_{(o.Pose == "idle_ready" ? "idle" : o.Pose)}.wlanim");
                var own = AnimClip.Load(ownPath);
                bodySkeleton.Require(own, ownPath);
                bodyPalette = Palette(bodySkeleton, own);
            }
            else
                bodyPalette = Palette(bodySkeleton, poseClip);
        }
        var seatModel = seat is null ? null : SeatBox(seat);

        // Where things stand. The subject's extent sets the close framing.
        var origin = new Vector3(spot.X, ground, spot.Y);
        var (centre, size) = weapon is not null ? Extent(weapon.Model, weapon.SkinMatrix(joints[rifle])) : Extent(model, Matrix4x4.Identity);
        // Wide and tall enough for the model's largest side with a margin, and the scale soldier beside it (a weapon:
        // as close as the camera goes, about its length across).
        var aspectRatio = o.Width / (float)o.Height;
        var closeWidth = isWeapon ? MathF.Max(2f, size * 1.3f) : MathF.Max(2f, MathF.Max(size * 1.3f * aspectRatio, size + 2.4f));
        var closeCamera = new OrbitCamera { MinWidth = 2f, YawDeg = CloseYawDeg, PitchDeg = ClosePitchDeg, ViewWidthMetres = closeWidth };
        // The scale soldier stands to the camera's right of the model (unless the model is held by him).
        var scaleOffset = closeCamera.Right * (size / 2f + 0.6f);

        Directory.CreateDirectory(o.OutDir);
        var gpu = GpuContext.CreateHeadless();
        var written = new List<string>();
        try
        {
            var renderer = new FrameRenderer(gpu, o.Width, o.Height, terrain, quality);
            MeshPass? meshes = null;
            SkinnedMeshPass? skinned = null;
            try
            {
                Startup.Step("renderer, ground textures and shaders", watch);
                meshes = new MeshPass(gpu, renderer.Lighting) { LodPixels = quality.LodPixels };
                skinned = new SkinnedMeshPass(gpu, renderer.Lighting, meshes);
                renderer.Opaque.Add(meshes);
                renderer.Casters.Add(meshes);
                renderer.Opaque.Add(skinned);
                renderer.Casters.Add(skinned);
                renderer.Moving.Add(skinned);
                var aspect = o.Width / (float)o.Height;
                var still = new Vector4(0.5f, 0f, 1f, 0f);

                void Place(float turnDeg)
                {
                    var turn = Matrix4x4.CreateRotationY(turnDeg * MathF.PI / 180f);
                    var at = Matrix4x4.CreateTranslation(origin);
                    var subject = Matrix4x4.CreateTranslation(-centre with { Y = 0f }) * turn * at;
                    if (seatModel is not null)
                        meshes.Draw(seatModel, [subject]);
                    if (weapon is not null)
                    {
                        // The soldier turns with the weapon he holds.
                        skinned.Draw(holder, [new SkinnedInstance(subject, subject, 0, 0, still)], holderPalette);
                        skinned.Draw(weapon.Model, [new SkinnedInstance(subject, subject, 0, 0, still)], [weapon.SkinMatrix(joints[rifle])]);
                        return;
                    }
                    if (bodyPalette is not null)
                        skinned.Draw(model, [new SkinnedInstance(subject, subject, 0, 0, still)], bodyPalette);
                    else
                        meshes.Draw(model, [subject]);
                    var scale = Matrix4x4.CreateTranslation(origin + scaleOffset with { Y = terrain.Height(origin.X + scaleOffset.X, origin.Z + scaleOffset.Z) - ground });
                    skinned.Draw(soldier, [new SkinnedInstance(scale, scale, 0, 0, still)], palette);
                }

                Place(0f);
                // A first frame uploads the models and their own sets, so the load time and VRAM below are complete.
                var focus = origin + new Vector3(0f, centre.Y, 0f);
                closeCamera.Focus = focus;
                renderer.Render(closeCamera, 0f, 0, new PostSettings());
                Startup.Step("models and texture sets on the GPU", watch);
                Console.WriteLine(FormattableString.Invariant($"Load time: {loadWatch.Elapsed.TotalSeconds:F1} s"));
                Console.WriteLine(meshes.TextureSummary);
                foreach (var m in model.Materials.Where(m => MeshPass.IsOwn(m.Name)).DistinctBy(m => m.Name))
                    Console.WriteLine($"  {m.Name}: {MeshPass.OwnSetFolder(model, MeshPass.OwnSetName(m.Name)!)}");

                var stem = Path.Combine(o.OutDir, model.Name + (o.State == "intact" ? "" : "_" + o.State));
                if (o.View == "close")
                {
                    var post = FrameRenderer.SettingsFor(closeCamera, aspect, o.Height, quality.DofTaps) with { DofPixels = 0f };
                    foreach (var turn in Turns)
                    {
                        Place(turn);
                        CaptureRun.Accumulate(renderer, closeCamera, 0f, post);
                        var file = FormattableString.Invariant($"{stem}_close_{turn:D3}.png");
                        PngWriter.Save(file, o.Width, o.Height, renderer.Output.ReadRgba8());
                        written.Add(file);
                    }
                    Console.WriteLine(FormattableString.Invariant(
                        $"Close: {closeCamera.ViewWidthMetres:F2} m across, yaw {CloseYawDeg} deg, pitch {ClosePitchDeg} deg, turns {string.Join("/", Turns)} deg; {o.Width / closeCamera.ViewWidthMetres:F0} screen px per metre at the focus"));
                }
                else
                {
                    var wide = OrbitCamera.Preset("wide");
                    var game = new OrbitCamera { Focus = focus, YawDeg = wide.YawDeg, PitchDeg = wide.PitchDeg, ViewWidthMetres = wide.ViewWidthMetres, Ground = terrain.Height };
                    var post = FrameRenderer.SettingsFor(game, aspect, o.Height, quality.DofTaps);
                    Place(0f);
                    CaptureRun.Accumulate(renderer, game, 0f, post);
                    var file = stem + "_game.png";
                    PngWriter.Save(file, o.Width, o.Height, renderer.Output.ReadRgba8());
                    written.Add(file);
                    Console.WriteLine(FormattableString.Invariant(
                        $"Game: the default camera (yaw {game.YawDeg} deg, pitch {game.PitchDeg} deg, {game.ViewWidthMetres} m across); {o.Width / game.ViewWidthMetres:F0} screen px per metre at the focus"));
                }
                Console.WriteLine(FormattableString.Invariant(
                    $"Model at ({origin.X:F1}, {origin.Y:F2}, {origin.Z:F1}), {size:F2} m across; {(isWeapon ? "held on the soldier's Rifle joint" : "soldier for scale beside it")}; quality {quality.Name}"));
            }
            finally
            {
                skinned?.Dispose();
                meshes?.Dispose();
                renderer.Dispose();
            }
        }
        finally
        {
            gpu.Dispose();
        }
        if (gpu.ValidationErrorCount > 0)
        {
            Console.Error.WriteLine($"{gpu.ValidationErrorCount} Vulkan validation error(s).");
            return 1;
        }
        foreach (var f in written)
            Console.WriteLine($"Wrote {f} ({o.Width}x{o.Height})");
        return 0;
    }

    /// <summary>Centre and largest side of the model's LOD0 box after <paramref name="transform"/>.</summary>
    private static (Vector3 Centre, float Size) Extent(Model model, Matrix4x4 transform)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var v in model.Lods[0].Parts.SelectMany(p => p.Vertices))
        {
            var p = Vector3.Transform(v.Position, transform);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        var extent = max - min;
        return ((min + max) / 2f, MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z)));
    }
}
