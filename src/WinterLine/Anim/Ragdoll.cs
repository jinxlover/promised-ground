using System.Numerics;

namespace WinterLine.Anim;

/// <summary>
/// How a soldier's skeleton is cut into ragdoll bodies: one body per main bone (pelvis, belly, chest, head, upper and
/// lower arms and legs) plus the rifle on its own. Every other bone rides rigidly on the body of its nearest ancestor
/// (shoulders on the chest, hands and fingers on the forearms, feet and toes on the shins, Spine1 on the belly).
/// Shapes are capsules between the skeleton's own joints, so the rig fits whatever skeleton is given.
/// </summary>
public static class Ragdoll
{
    public enum JointKind { Root, SwingTwist, Elbow, Knee, Free }

    /// <summary>One body: the bone it follows, the body it hangs from (-1: none), how it is jointed there and, for a
    /// swing-twist joint, its cone half angle and twist range (degrees).</summary>
    public sealed record BodyDef(string Bone, int Parent, JointKind Joint, float Cone = 0f, float Twist = 0f, float Friction = 0f);

    /// <summary>A collision capsule between two world points (equal points: a sphere).</summary>
    public readonly record struct Capsule(Vector3 A, Vector3 B, float Radius);

    public const string RifleBone = "Rifle";

    public static readonly BodyDef[] Bodies =
    [
        new("Hips", -1, JointKind.Root),
        new("Spine", 0, JointKind.SwingTwist, 22f, 15f, 18f),
        new("Spine2", 1, JointKind.SwingTwist, 22f, 15f, 18f),
        new("Neck", 2, JointKind.SwingTwist, 38f, 35f, 4f),
        new("LeftArm", 2, JointKind.SwingTwist, 70f, 45f, 3f),
        new("LeftForeArm", 4, JointKind.Elbow, Friction: 1.5f),
        new("RightArm", 2, JointKind.SwingTwist, 70f, 45f, 3f),
        new("RightForeArm", 6, JointKind.Elbow, Friction: 1.5f),
        new("LeftUpLeg", 0, JointKind.SwingTwist, 50f, 20f, 8f),
        new("LeftLeg", 8, JointKind.Knee, Friction: 4f),
        new("RightUpLeg", 0, JointKind.SwingTwist, 50f, 20f, 8f),
        new("RightLeg", 10, JointKind.Knee, Friction: 4f),
        new(RifleBone, -1, JointKind.Free),
    ];

    /// <summary>The joint a body's bone points at (its twist axis, and the side of a hinge).</summary>
    public static readonly Dictionary<string, string> Tip = new()
    {
        ["Hips"] = "Spine", ["Spine"] = "Spine2", ["Spine2"] = "Neck", ["Neck"] = "Head",
        ["LeftArm"] = "LeftForeArm", ["LeftForeArm"] = "LeftHand", ["RightArm"] = "RightForeArm", ["RightForeArm"] = "RightHand",
        ["LeftUpLeg"] = "LeftLeg", ["LeftLeg"] = "LeftFoot", ["RightUpLeg"] = "RightLeg", ["RightLeg"] = "RightFoot",
    };

    // Rifle points in the Rifle joint's frame (task 2 report): stock end and muzzle.
    public static readonly Vector3 Stock = new(0f, -0.37f, 0.02f), Muzzle = new(0f, 0.69f, 0.042f);

    /// <summary>The collision capsules of each body (world points from the start pose's joint positions).
    /// <paramref name="weapon"/>: the held weapon's capsule in the Rifle joint frame (its data); null: the shipped
    /// rifle's (stock to muzzle, 3.5 cm).</summary>
    public static Capsule[] Shapes(string bone, Func<string, Matrix4x4> joint, Capsule? weapon = null)
    {
        Vector3 P(string name) => joint(name).Translation;
        Vector3 Past(string from, string to, float metres) => P(to) + Vector3.Normalize(P(to) - P(from)) * metres;
        static Capsule C((Vector3 A, Vector3 B) ends, float r) => new(ends.A, ends.B, r);
        return bone switch
        {
            "Hips" => [C(Inward(P("LeftUpLeg"), P("RightUpLeg"), 0.03f), 0.12f),
                C(((P("LeftUpLeg") + P("RightUpLeg")) / 2f, P("Spine")), 0.12f)],
            "Spine" => [C((P("Spine"), P("Spine2")), 0.12f)],
            "Spine2" => [C((P("Spine2"), P("Neck")), 0.14f), C(Inward(P("LeftArm"), P("RightArm"), 0.07f), 0.08f)],
            "Neck" => [C((P("Neck"), P("Head")), 0.05f), C((Past("Neck", "Head", 0.09f), Past("Neck", "Head", 0.09f)), 0.11f)],
            "LeftArm" or "RightArm" => [C((P(bone), P(Tip[bone])), 0.055f)],
            "LeftForeArm" or "RightForeArm" =>
            [
                C((P(bone), P(Tip[bone])), 0.045f),
                C((P(Tip[bone]), P(Side(bone) + "HandIndex2")), 0.035f),
            ],
            "LeftUpLeg" or "RightUpLeg" => [C((P(bone), P(Tip[bone])), 0.075f)],
            "LeftLeg" or "RightLeg" =>
            [
                C((P(bone), P(Tip[bone])), 0.055f),
                C((P(Side(bone) + "Foot"), Past(Side(bone) + "Foot", Side(bone) + "ToeBase", 0.05f)), 0.045f),
            ],
            RifleBone => weapon is { } w
                ? [new Capsule(Vector3.Transform(w.A, joint(RifleBone)), Vector3.Transform(w.B, joint(RifleBone)), w.Radius)]
                : [C((Vector3.Transform(Stock, joint(RifleBone)), Vector3.Transform(Muzzle, joint(RifleBone))), 0.035f)],
            _ => throw new ArgumentException($"no ragdoll shapes for bone {bone}", nameof(bone)),
        };
    }

    private static string Side(string bone) => bone.StartsWith("Left", StringComparison.Ordinal) ? "Left" : "Right";

    private static (Vector3, Vector3) Inward(Vector3 a, Vector3 b, float metres)
    {
        var d = Vector3.Normalize(b - a) * metres;
        return (a + d, b - d);
    }

    /// <summary>For each skeleton bone the ragdoll body it rides on (its nearest ancestor-or-self that is a body).</summary>
    public static int[] Owners(Skeleton skeleton)
    {
        var owners = new int[skeleton.Names.Length];
        for (var i = 0; i < owners.Length; i++)
        {
            var b = Array.FindIndex(Bodies, d => d.Bone == skeleton.Names[i]);
            owners[i] = b >= 0 ? b : skeleton.Parents[i] >= 0 ? owners[skeleton.Parents[i]]
                : throw new ArgumentException($"bone {skeleton.Names[i]} has no ragdoll body");
        }
        return owners;
    }

    /// <summary>Model-space rotation and position of every joint (the same as <see cref="Pose.ModelMatrices"/>, as quaternions).</summary>
    public static void WorldJoints(Skeleton skeleton, Pose pose, Span<Quaternion> rotation, Span<Vector3> position)
    {
        var rest = skeleton.RestLocalTranslation;
        for (var i = 0; i < skeleton.Names.Length; i++)
        {
            var p = skeleton.Parents[i];
            if (p < 0)
            {
                rotation[i] = pose.Local[i];
                position[i] = pose.Root;
                continue;
            }
            rotation[i] = Quaternion.Normalize(rotation[p] * pose.Local[i]);
            position[i] = position[p] + Vector3.Transform(pose.Translation?[i] ?? rest[i], rotation[p]);
        }
    }
}

/// <summary>
/// A baked ragdoll fall: every body's rotation (and the pelvis and rifle positions) at a fixed rate from the moment
/// it began. <see cref="Sample"/> turns it back into a <see cref="Pose"/> in the same frame as the start pose: body
/// bones take the simulated rotations, the bones riding on them keep their start-pose rotations, so limbs never
/// stretch; the rifle is placed where its own body lies.
/// </summary>
public sealed class BakedFall
{
    public float Rate { get; }
    public int FrameCount { get; }
    /// <summary>Seconds of simulation stored; the last frame holds after that.</summary>
    public float Length => (FrameCount - 1) / Rate;

    private readonly Skeleton _skeleton;
    private readonly Quaternion[] _startLocal;
    private readonly int[] _bodyBone;   // skeleton index of each body's bone
    private readonly Quaternion[] _rotation; // [frame * bodies + body]
    private readonly Vector3[] _position;    // [frame * bodies + body]
    private readonly int _bodies;
    private readonly Quaternion[] _q;
    private readonly Vector3[] _p;

    internal BakedFall(Skeleton skeleton, Pose start, int[] bodyBone, float rate, Quaternion[] rotation, Vector3[] position)
    {
        _skeleton = skeleton;
        _startLocal = (Quaternion[])start.Local.Clone();
        _bodyBone = bodyBone;
        _bodies = bodyBone.Length;
        Rate = rate;
        FrameCount = rotation.Length / _bodies;
        _rotation = rotation;
        _position = position;
        _q = new Quaternion[skeleton.Names.Length];
        _p = new Vector3[skeleton.Names.Length];
    }

    /// <summary>Body <paramref name="body"/>'s position at stored frame <paramref name="frame"/> (checks).</summary>
    public Vector3 BodyPosition(int frame, int body) => _position[frame * _bodies + body];

    /// <summary>The pose <paramref name="age"/> seconds into the fall (clamped to the bake; frame 0 is the start pose).</summary>
    public void Sample(float age, Pose into)
    {
        var n = _skeleton.Names.Length;
        if (into.Local.Length != n)
            throw new ArgumentException($"pose has {into.Local.Length} bones, skeleton {n}", nameof(into));
        var f = Math.Clamp(age * Rate, 0f, FrameCount - 1);
        var i = Math.Min((int)f, Math.Max(FrameCount - 2, 0));
        var t = FrameCount > 1 ? f - i : 0f;
        var j = Math.Min(i + 1, FrameCount - 1);
        Span<Quaternion> bodyRot = stackalloc Quaternion[_bodies];
        Span<Vector3> bodyPos = stackalloc Vector3[_bodies];
        for (var b = 0; b < _bodies; b++)
        {
            bodyRot[b] = Pose.Slerp(_rotation[i * _bodies + b], _rotation[j * _bodies + b], t);
            bodyPos[b] = Vector3.Lerp(_position[i * _bodies + b], _position[j * _bodies + b], t);
        }
        var rest = _skeleton.RestLocalTranslation;
        var translation = into.TranslationBuffer;
        for (var k = 0; k < n; k++)
            translation[k] = rest[k];
        into.Translation = translation;
        var parents = _skeleton.Parents;
        for (var k = 0; k < n; k++)
        {
            var b = Array.IndexOf(_bodyBone, k);
            var p = parents[k];
            if (p < 0)
            {
                into.Root = bodyPos[b];
                into.Local[k] = bodyRot[b];
                _q[k] = bodyRot[b];
                _p[k] = bodyPos[b];
                continue;
            }
            if (b < 0)
                into.Local[k] = _startLocal[k];
            else
            {
                into.Local[k] = Quaternion.Normalize(Quaternion.Conjugate(_q[p]) * bodyRot[b]);
                if (_skeleton.Names[k] == Ragdoll.RifleBone)
                    translation[k] = Vector3.Transform(bodyPos[b] - _p[p], Quaternion.Conjugate(_q[p]));
            }
            _q[k] = Quaternion.Normalize(_q[p] * into.Local[k]);
            _p[k] = _p[p] + Vector3.Transform(translation[k], _q[p]);
        }
    }
}

/// <summary>
/// The squad's ragdoll falls, baked once at load: each track with a <see cref="SoldierTrack.Fall"/> is simulated from
/// its pose at the fall time (and the pose <see cref="PreviousSeconds"/> before, so it keeps moving the way it was),
/// in the soldier's model frame at that moment, on the real terrain. Playback is a pure function of time, so a replay
/// (time back before the fall) shows the animation again.
/// </summary>
public sealed class SquadFalls
{
    /// <summary>How far back the velocity carried into a fall is measured (seconds).</summary>
    public const float PreviousSeconds = 1f / 30f;

    private readonly Dictionary<SoldierTrack, (BakedFall Fall, Matrix4x4 Model)> _falls;

    /// <summary>Wall-clock time the bake took (reported at start-up).</summary>
    public TimeSpan BakeTime { get; }
    public int Count => _falls.Count;

    private SquadFalls(Dictionary<SoldierTrack, (BakedFall, Matrix4x4)> falls, TimeSpan bakeTime)
    {
        _falls = falls;
        BakeTime = bakeTime;
    }

    public static SquadFalls None { get; } = new([], TimeSpan.Zero);

    /// <param name="obstacles">Makes the world's obstacles (vehicles; scene time to world pose), called once per fall
    /// so each bake has its own (a vehicle obstacle caches its last pose); null: none.</param>
    public static SquadFalls Bake(IEnumerable<SoldierTrack> tracks, Skeleton skeleton, Func<string, AnimClip> clips,
        Func<float, float, float> height, Func<IReadOnlyList<RagdollObstacle>>? obstacles = null) =>
        Bake(tracks, skeleton, clips, _ => height, obstacles);
    /// <param name="heightAt">The ground at a scene time (craters dug by then); each fall is baked against the ground
    /// just after it begins (<see cref="Scene.GroundMarks.GrowSeconds"/> later), so a shell that kills at its impact
    /// has its crater fully dug under the body; craters starting later are not picked up.</param>
    /// <param name="weapons">Each soldier's held weapon capsule (null, or null for him: the shipped rifle's).</param>
    public static SquadFalls Bake(IEnumerable<SoldierTrack> tracks, Skeleton skeleton, Func<string, AnimClip> clips,
        Func<float, Func<float, float, float>> heightAt, Func<IReadOnlyList<RagdollObstacle>>? obstacles = null,
        Func<SoldierTrack, Ragdoll.Capsule?>? weapons = null)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var falling = tracks.Where(t => t.Fall is not null).ToArray();
        _ = skeleton.RestLocalRotation; // derive the rest transforms once, before the threads read them
        var baked = new (BakedFall, Matrix4x4)[falling.Length];
        // Each fall is its own single-threaded simulation, so baking them side by side changes no frame.
        try
        {
            Parallel.For(0, falling.Length, i => baked[i] = BakeOne(falling[i], skeleton, clips, heightAt(falling[i].Fall!.Time + Scene.GroundMarks.GrowSeconds), obstacles?.Invoke(), weapons?.Invoke(falling[i])));
        }
        catch (AggregateException e) when (e.InnerExceptions.Count > 0)
        {
            // Show the bake's own error (a missing jolt.dll reads as a RagdollUnavailableException), not "one or more errors".
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerExceptions[0]).Throw();
        }
        var falls = new Dictionary<SoldierTrack, (BakedFall, Matrix4x4)>();
        for (var i = 0; i < falling.Length; i++)
            falls[falling[i]] = baked[i];
        return new SquadFalls(falls, watch.Elapsed);
    }

    private static (BakedFall, Matrix4x4) BakeOne(SoldierTrack track, Skeleton skeleton, Func<string, AnimClip> clips,
        Func<float, float, float> height, IReadOnlyList<RagdollObstacle>? world, Ragdoll.Capsule? weapon)
    {
        var fall = track.Fall!;
        var n = skeleton.Names.Length;
        var start = new Pose(n);
        var previous = new Pose(n);
        var scratch = new Pose(n);
        var now = Locomotion.At(track, fall.Time, clips, height);
        var before = Locomotion.At(track, fall.Time - PreviousSeconds, clips, height);
        var model = Locomotion.Model(now);
        Locomotion.Pose(now, clips, start, scratch);
        Locomotion.Pose(before, clips, previous, scratch);
        if (!Matrix4x4.Invert(model, out var toModel))
            throw new InvalidOperationException($"soldier {track.Id}: his model matrix cannot be inverted");
        // The earlier pose in the fall's frame (he moved and may have turned since).
        var root = Matrix4x4.CreateFromQuaternion(previous.Local[0]);
        root.Translation = previous.Root;
        root = root * Locomotion.Model(before) * toModel;
        Matrix4x4.Decompose(root, out _, out var rotation, out var translation);
        previous.Local[0] = Quaternion.Normalize(rotation);
        previous.Root = translation;
        var impulse = Vector3.TransformNormal(fall.Impulse, toModel);
        float Ground(float x, float z)
        {
            var w = Vector3.Transform(new Vector3(x, 0f, z), model);
            return height(w.X, w.Z) - model.M42;
        }
        // Obstacles in the fall's frame, by age (the fall's own clock).
        var obstacles = world?.Select(o => o with
        {
            Pose = age => o.Pose(fall.Time + age) * toModel,
            MovesUntil = o.MovesUntil - fall.Time,
        }).ToList();
        return (RagdollBake.Run(skeleton, start, previous, PreviousSeconds, impulse, Ground, track.Id, obstacles, weapon), model);
    }

    /// <summary>The ragdoll pose and model matrix of <paramref name="track"/> at <paramref name="time"/>; false when he
    /// is not falling then (play the animation).</summary>
    public bool TryPose(SoldierTrack track, float time, Pose into, out Matrix4x4 model)
    {
        model = default;
        if (Locomotion.FallAge(track, time) is not { } age || !_falls.TryGetValue(track, out var fall))
            return false;
        fall.Fall.Sample(age, into);
        model = fall.Model;
        return true;
    }

    /// <summary>The baked fall of <paramref name="track"/> (checks), or null.</summary>
    public BakedFall? For(SoldierTrack track) => _falls.TryGetValue(track, out var f) ? f.Fall : null;
}
