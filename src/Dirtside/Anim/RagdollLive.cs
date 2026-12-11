using System.Numerics;
using J = Brutal.JoltApi;
using JQuat = Brutal.Numerics.floatQuat;
using JVec = Brutal.Numerics.float3;

namespace Dirtside.Anim;

/// <summary>
/// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md D.2): the live ragdolls' pose rows, read by the crowd's shaders (crowd_common.glsl binding 7, a frame below 0), its props
/// (CrowdKind.Posed, TurnOf) and the ray tracer (RtCrowd): <see cref="Joints"/> joints of three rows a frame, as the clip rows are. Frames 0 .. 2 x most - 1 are the live slots (two a slot:
/// this frame's and the last, for the motion vectors); the rest are the stills, the frozen poses of the dead. Picture only. Made once when a war's picture starts. v0.3.2 (v032-ragdoll):
/// the men's slots, then the dead bugs' slots (two frames each), then the men's stills, then the bugs' (Crowd/CrowdLive.Bugs.cs); every bug skeleton fits (40 or 41 joints).
/// </summary>
public static class LiveRows
{
    /// <summary>Joints a live frame holds (the men's skeleton has 39).</summary>
    public const int Joints = 64, Stride = Joints * 3;
    /// <summary>The processor's copy (the crowd uploads the frames it writes).</summary>
    public static Vector4[] Data { get; private set; } = [];
    /// <summary>Frames in <see cref="Data"/>.</summary>
    public static int Frames => Data.Length / Stride;

    /// <summary>Made (or made again, larger) for so many frames. One thread, before the picture's first frame.</summary>
    public static void Size(int frames) { if (Data.Length != frames * Stride) Data = new Vector4[Math.Max(1, frames) * Stride]; }

    /// <summary>The crowd's frame number for live frame <paramref name="frame"/> (below 0: -1 is live frame 0).</summary>
    public static float Encode(int frame) => -(frame + 1);
    /// <summary>The live frame of a crowd frame number below 0, or -1.</summary>
    public static int Decode(float frame) => frame < -0.5f ? (int)MathF.Round(-frame) - 1 : -1;

    /// <summary>Where a bind-pose point carried by a joint is at live frame <paramref name="frame"/>; the point itself when there is no such frame.</summary>
    public static Vector3 Posed(int frame, int joint, Vector3 p)
    {
        var o = frame * Stride + joint * 3; if (frame < 0 || joint < 0 || joint >= Joints || o + 2 >= Data.Length) return p;
        var v = new Vector4(p, 1); return new Vector3(Vector4.Dot(v, Data[o]), Vector4.Dot(v, Data[o + 1]), Vector4.Dot(v, Data[o + 2]));
    }

    /// <summary>How a joint has turned since the bind pose at a live frame.</summary>
    public static Quaternion TurnOf(int frame, int joint)
    {
        var o = frame * Stride + joint * 3; if (frame < 0 || joint < 0 || joint >= Joints || o + 2 >= Data.Length) return Quaternion.Identity;
        var (a, b, c) = (Data[o], Data[o + 1], Data[o + 2]); var q = Quaternion.CreateFromRotationMatrix(new Matrix4x4(a.X, b.X, c.X, 0, a.Y, b.Y, c.Y, 0, a.Z, b.Z, c.Z, 0, 0, 0, 0, 1));
        return float.IsFinite(q.X + q.Y + q.Z + q.W) && q.LengthSquared() > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity;
    }

    /// <summary>A live frame's palette (three rows a joint) into <paramref name="into"/>, for <paramref name="joints"/> joints.</summary>
    public static void Copy(int frame, int joints, Span<Vector4> into)
    {
        var many = Math.Min(joints, Joints) * 3; var o = frame * Stride; if (frame < 0 || o + many > Data.Length) { into.Clear(); return; }
        Data.AsSpan(o, many).CopyTo(into); if (into.Length > many) into[many..].Clear();
    }

    /// <summary>Writes a pose's skin matrices (Pose.SkinMatrices) as live frame <paramref name="frame"/>.</summary>
    public static void Write(int frame, ReadOnlySpan<Matrix4x4> palette)
    {
        var o = frame * Stride; if (frame < 0 || o + Stride > Data.Length) return; var n = Math.Min(palette.Length, Joints);
        for (var j = 0; j < n; j++) { ref readonly var m = ref palette[j]; Data[o + j * 3] = new(m.M11, m.M21, m.M31, m.M41); Data[o + j * 3 + 1] = new(m.M12, m.M22, m.M32, m.M42); Data[o + j * 3 + 2] = new(m.M13, m.M23, m.M33, m.M43); }
    }

    /// <summary>Copies one frame over another (a settled pose into a still).</summary>
    public static void CopyFrame(int from, int to)
    {
        if (from < 0 || to < 0 || (from + 1) * Stride > Data.Length || (to + 1) * Stride > Data.Length) return; Data.AsSpan(from * Stride, Stride).CopyTo(Data.AsSpan(to * Stride, Stride));
    }
}

/// <summary>
/// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md D.2), built in full by v031-ragdoll: live Jolt ragdolls for men near the camera. The rules decide every outcome (who
/// is thrown, how fast, where he lands, what tears, who holds him and when he is let go); this only animates it with real physics, and nothing it does goes back into the rules or online.
/// - One physics world for the war's picture, made once: <see cref="Most"/> slots, each the bake's rig (Ragdoll.Bodies, the shared builder RagdollBake.BuildBody/BuildJoint) made in the
///   skeleton's rest pose (so its joint limits mean the same for every man), kept out of the world until used. Pooled obstacles: boxes for vehicles, buildings and a bug's striking
///   limbs near, and shapes for standing bodies near (the bow wave's men bounce off the flank). Each is given the true size of what it stands for: the shapes of every size the war has
///   are made once with the world, and a pooled obstacle takes the one it needs (BodyInterface.SetShape). Nothing is made while the war runs.
/// - The ground: each slot has a height-field patch (planet.json ragdoll.patch samples a side, ragdoll.patchSpacing apart) under the man and one under each piece that can be torn off
///   him (an arm, a leg, the head, the legs and hips), each following its own piece wherever it flies. Filled from the drawn ground (<see cref="Ground"/>: trench cuts and craters
///   included) when it is first wanted, again when the ground there changes (<see cref="Changed"/>: a crater, a trench dug; what lies on it is woken, so it falls in), and again when its
///   body nears the edge (ragdoll.patchEdge), at most ragdoll.fills a frame (new and changed ground first). A height field keeps the range it was made with, so each is made with a
///   range of ragdoll.patchRange m about its middle.
/// - A bug's hold (v031-ragdoll): each slot has <see cref="KillPins.Most"/> pins, kinematic points that follow the bug's grip and jaw sockets (MoveKinematic, step by step), each able to
///   join any of his bodies (a point joint made for every pair at the start, turned on when the grip closes, where the body is then, the gap closing over ragdoll.pinClose). So he swings
///   and thrashes with the bite and the shake; a living man flails (ragdoll.thrash). Let go, the pins drop and he falls live, pushed as the rules throw him.
/// - A start places the bodies on the man's drawn pose, moving as the drawn motion and the rules' throw. His middle is pulled to where the rules say he is (follow, followDamp; never while
///   a bug holds him), so he lands where the rules land him; his limbs are free. Gravity is the planet's 8.83 m/s2.
/// - A tear (v031-ragdoll) turns its joint off (never at gore Off): the limb, the head or the legs and hips go on as their own small ragdoll, drawn from the same poses (the crowd's piece).
///   When the man stops being live (stands up, is carried, is frozen dead) his pieces stay in the world on their own until they come to rest (<see cref="Leave"/>).
/// - The rifle is a body of its own only for the dead (it falls away); a living man's rides his hand.
/// - v0.3.2 (v032-ragdoll): dead bugs have slots of their own in the same world (RagdollLive.Bugs.cs), so men, bugs, vehicles and buildings all meet. A dead man frozen into a still
///   leaves his bodies in the world as still obstacles (<see cref="Rest"/>) until his slot is taken again, so the dead pile up instead of falling through each other.
/// One thread at a time (the crowd's frame); <see cref="Dispose"/> only once the frame in flight is done with it.
/// </summary>
public sealed partial class RagdollLive : IDisposable
{
    private const int Bodies = 13, Pins = KillPins.Most;
    /// <summary>Ground patches a slot has: his own (0) and one for each rules part that tears off as a piece (1..6, the halves' at 6).</summary>
    private const int Patches = 7;
    private static readonly int RifleBody = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == Ragdoll.RifleBone), HipsBody = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == "Hips"), SpineBody = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == "Spine"), ChestBody = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == "Spine2");
    /// <summary>How a man's rules part (PartsLost bit) tears his ragdoll: the body whose joint to its parent goes (arms at the shoulder, legs at the hip, the head at the neck, halves at the spine).</summary>
    private static readonly string[] PartBone = ["", "LeftArm", "RightArm", "LeftUpLeg", "RightUpLeg", "Neck", "Spine"];
    private static readonly int[] PartBody = [.. PartBone.Select(b => b.Length == 0 ? -1 : Array.FindIndex(Ragdoll.Bodies, d => d.Bone == b))];

    /// <summary>A height field under a slot: its body (static), the shape it holds, where its middle is (world x, z), whether it is in use and must be filled again.</summary>
    private sealed class Patch { public uint Id; public J.HeightFieldShape Field; public Vector2 At; public bool On, Dirty; public float Spacing; /* v0.3.7 (F34): samples a side */ public int N;
        /// <summary>v0.3.7 (F45): what filling it costs against a frame's fills (a 64-sample patch is one; 128 is four).</summary>
        public int Cost => Math.Max(1, N * N / 4096); }

    private sealed class Slot
    {
        public readonly uint[] Id = new uint[Bodies]; public readonly J.Body[] Body = new J.Body[Bodies]; public readonly J.TwoBodyConstraint?[] Joint = new J.TwoBodyConstraint?[Bodies];
        /// <summary>His ground (0) and each piece's (by rules part 1..6).</summary>
        public readonly Patch[] Ground = new Patch[Patches];
        public bool Used, Dead, Spring = true, Motors, Held, Alone; public float Age, Calm, Thrash;
        /// <summary>v0.3.2 (v032-ragdoll): frozen dead, his bodies left in the world as still obstacles (kinematic) so the next to fall lands on him, until the slot is taken again or let go.</summary>
        public bool Resting; public Vector4 RestBox; public uint Seed; public Vector3 Target; public float TargetLift; public readonly Quaternion[] StartLocal;
        /// <summary>By body: its joint was torn here (it and what hangs from it fly as a piece); it is out of the world (lost before he was live, or gone with the man).</summary>
        public readonly bool[] Cut = new bool[Bodies], Gone = new bool[Bodies];
        /// <summary>The pins: their bodies, the joint of each to each of his bodies (pin * Bodies + body), the body each holds now (-1 none), where it is going this frame and was last, the
        /// gap it closes, how long it has held.</summary>
        public readonly uint[] Pin = new uint[Pins]; public readonly J.PointConstraint?[] PinJoint = new J.PointConstraint?[Pins * Bodies]; public readonly int[] PinOn = [-1, -1, -1];
        public readonly Vector3[] PinTo = new Vector3[Pins], PinWas = new Vector3[Pins], PinGap = new Vector3[Pins]; public readonly float[] PinAge = new float[Pins];
        /// <summary>This slot's own scratch, so poses are read on many threads at once.</summary>
        public readonly Quaternion[] Q; public readonly Vector3[] P;
        public Slot(int bones) { StartLocal = new Quaternion[bones]; Q = new Quaternion[bones]; P = new Vector3[bones]; }
        /// <summary>v0.3.7 (F15): whose shapes his bodies have now (a man kind's fitted set, RagdollLive's <c>men</c>).</summary>
        public int Shapes;
        /// <summary>v0.3.7 (F24): where the pull wanted his middle last frame and how fast that place moves (the rules' own speed), once it has been seen.</summary>
        public Vector3 WantWas, WantSpeed; public bool WantSeen;
        /// <summary>v0.3.7 (F25): resting, the ground's height under each body when he came to rest; the ground under him has really changed since (he is thrown again).</summary>
        public readonly float[] RestGround = new float[Bodies]; public bool Shaken;
    }

    private readonly Skeleton _skeleton; private Sim.Battle.BattleData.RagdollData _n; private readonly int[] _bodyBone, _bodyOf; private readonly Slot[] _slots;
    private readonly List<IDisposable> _keep = []; private readonly J.TempAllocatorImpl _temp; private readonly J.JobSystemThreadPool _jobs; private readonly J.BroadPhaseLayerInterfaceTable _layers;
    private readonly J.ObjectLayerPairFilterTable _pairs; private readonly J.ObjectVsBroadPhaseLayerFilterTable _layerFilter; private readonly J.PhysicsSystem _system; private readonly J.BodyInterface _bodies;
    private readonly List<J.Constraint> _constraints = []; private readonly List<uint> _ids = [];
    private readonly uint[] _boxes, _capsules; private readonly bool[] _boxOn, _capsuleOn; private readonly int[] _boxShape, _capsuleShape; private readonly Vector3[] _boxAt, _capsuleAt; private readonly J.Shape[] _boxShapes, _capsuleShapes; private readonly Quaternion[] _q, _qp; private readonly Vector3[] _p, _pp, _restP; private readonly Quaternion[] _restQ;
    private readonly int _patchN; private readonly float _spacing, _range; private readonly float[] _heights; private int _fills, _fillFrom; private readonly uint[] _wake;
    private readonly Pose _work; private float _owed; private bool _disposed;
    /// <summary>v0.3.7 (F15): by shape set and body, the shape a man of that set has and its middle (its centre of mass, in the body's frame).</summary>
    private readonly J.Shape[][] _manShapes; private readonly Vector3[][] _manMiddle;

    /// <summary>Slots there are (planet.json ragdoll.most).</summary>
    public int Most => _slots.Length;
    /// <summary>Slots in use now (a man's, or only his torn pieces').</summary>
    public int InUse { get; private set; }
    /// <summary>The drawn ground's height at a world point (the rules' ISimView.Ground: every crater and trench so far). Set once by the picture; null: flat at 0.</summary>
    public Func<double, double, float>? Ground { get; set; }

    /// <param name="boxSizes">The half sizes of every box an obstacle may be (a vehicle's or a building's kind, a bug's striking limb): Obstacles names them by place in this list.</param>
    /// <param name="capsuleSizes">Every body shape an obstacle may be: a capsule's radius (X) and the half length of its middle (Y), along its own up.</param>
    /// <exception cref="RagdollUnavailableException">Jolt can't be loaded.</exception>
    /// <param name="bugs">v0.3.2 (v032-ragdoll): each bug model's rig and how many slots it gets (RagdollLive.Bugs.cs); none: men only.</param>
    /// <param name="men">v0.3.7 (F15): the men's shapes, each man kind's fitted to its own mesh (Ragdoll.Fit); the slots are made with the first, a man of another takes its shapes as he
    /// starts (<see cref="Start"/>). None: the hand-made shapes.</param>
    public RagdollLive(Skeleton skeleton, Sim.Battle.BattleData.RagdollData numbers, ReadOnlySpan<Vector3> boxSizes, ReadOnlySpan<Vector2> capsuleSizes, IReadOnlyList<(RagdollRig Rig, int Slots)>? bugs = null, IReadOnlyList<Ragdoll.Capsule[][]>? men = null)
    {
        JoltRuntime.Ensure(); _skeleton = skeleton; _n = numbers; var most = Math.Clamp(numbers.Most, 0, 256); var n = skeleton.Names.Length; bugs ??= []; var bugSlots = 0; var bugBones = 0; foreach (var (rig, slots) in bugs) { bugSlots += Math.Max(0, slots); bugBones = Math.Max(bugBones, rig.Skeleton.Names.Length); }
        int Bone(string name) => Array.IndexOf(skeleton.Names, name) is var i and >= 0 ? i : throw new ArgumentException($"the skeleton has no bone {name}");
        _bodyBone = [.. Ragdoll.Bodies.Select(d => Bone(d.Bone))]; _bodyOf = new int[n]; for (var k = 0; k < n; k++) _bodyOf[k] = Array.IndexOf(_bodyBone, k); var wide = Math.Max(n, bugBones); _q = new Quaternion[wide]; _qp = new Quaternion[wide]; _p = new Vector3[wide]; _pp = new Vector3[wide]; _restQ = new Quaternion[n]; _restP = new Vector3[n]; _work = new Pose(n);
        Ragdoll.WorldJoints(skeleton, skeleton.RestPose(), _restQ, _restP);
        _patchN = Math.Clamp(numbers.Patch, 8, 128) & ~1; _spacing = Math.Clamp(numbers.PatchSpacing, 0.05f, 0.5f); _range = Math.Clamp(numbers.PatchRange, 2f, 200f); _heights = new float[128 * 128]; /* v0.3.7 (F34): room for a big bug's 128-sample patch */ _wake = new uint[Math.Max(1, most * Bodies + bugSlots * BugRagdoll.Most)]; /* v0.3.3 (v033-bomber): a winged bug's rig is the largest */
        var boxes = Math.Clamp(numbers.Boxes, 0, 256); var others = Math.Clamp(numbers.Others, 0, 512);
        IReadOnlyList<Ragdoll.Capsule[][]?> sets = men is { Count: > 0 } ? [.. men] : [null]; // v0.3.7 (F15)
        var maxBodies = (uint)(most * (Bodies + Patches + Pins) + bugSlots * (BugRagdoll.Most + 1) + boxes + others + boxSizes.Length + capsuleSizes.Length + 18 + (sets.Count - 1) * Bodies); // the slots, their grounds and pins, v0.3.2: the bugs' slots and grounds, the pooled obstacles, a holder for each shape size; v0.3.7: a holder for each body of each man kind's shapes after the first
        _temp = J.TempAllocatorImpl.Create(16 * 1024 * 1024); _keep.Add(_temp); _jobs = J.JobSystemThreadPool.Create(2048, 8, Math.Clamp(numbers.Threads, 1, 8)); _keep.Add(_jobs); // ragdoll.threads
        _layers = J.BroadPhaseLayerInterfaceTable.Create(4, 4); _keep.Add(_layers);
        _layers.MapObjectToBroadPhaseLayer(RagdollBake.StaticLayer, 0); _layers.MapObjectToBroadPhaseLayer(RagdollBake.MovingLayer, 1); _layers.MapObjectToBroadPhaseLayer(RagdollBake.ObstacleLayer, 2); _layers.MapObjectToBroadPhaseLayer(RagdollBake.PinLayer, 3);
        _pairs = J.ObjectLayerPairFilterTable.Create(4); _keep.Add(_pairs); _pairs.EnableCollision(RagdollBake.StaticLayer, RagdollBake.MovingLayer); _pairs.EnableCollision(RagdollBake.MovingLayer, RagdollBake.MovingLayer); _pairs.EnableCollision(RagdollBake.ObstacleLayer, RagdollBake.MovingLayer); // pins touch nothing
        _layerFilter = J.ObjectVsBroadPhaseLayerFilterTable.Create(_layers, 4, _pairs, 4); _keep.Add(_layerFilter);
        _system = J.PhysicsSystem.Create(); _keep.Add(_system); _system.Init(maxBodies, 0, 16384, 16384, _layers, _layerFilter, _pairs); /* v0.3.2 (v032-ragdoll): room for the bugs' contacts too (was 8192) */ _system.SetGravity(new JVec(0f, -RagdollBake.Gravity, 0f)); _bodies = _system.GetBodyInterface();
        // The rig, in the rest pose: shapes, the pairs that never touch, and which bodies are jointed.
        Matrix4x4 Joint(string name) { var i = Bone(name); var m = Matrix4x4.CreateFromQuaternion(_restQ[i]); m.Translation = _restP[i]; return m; }
        var defs = Ragdoll.Bodies; var shapesOf = sets.Select(fit => defs.Select(d => Ragdoll.Shapes(d.Bone, Joint, null, fit)).ToArray()).ToArray(); var shapes = shapesOf[0];
        var hand = defs.Select(d => Ragdoll.Shapes(d.Bone, Joint)).ToArray(); var densityOf = sets.Select((fit, k) => defs.Select((d, b) => fit is null || d.Bone == Ragdoll.RifleBone ? 0f : Ragdoll.Density(hand[b], shapesOf[k][b])).ToArray()).ToArray(); // v0.3.7 (F15): a man's weight in his fitted shapes
        var filter = J.GroupFilterTable.Create((uint)Bodies); _keep.Add(filter);
        for (var a = 0; a < Bodies; a++) for (var b = a + 1; b < Bodies; b++) if (defs[a].Parent == b || defs[b].Parent == a || defs[a].Bone == Ragdoll.RifleBone || defs[b].Bone == Ragdoll.RifleBone || shapesOf.Any(k => Touching(k[a], k[b]))) filter.DisableCollision((uint)a, (uint)b); // v0.3.7: touching at rest in any man kind's shapes
        var pinShape = J.SphereShapeSettings.Create(0.03f); _keep.Add(pinShape);
        _slots = new Slot[most];
        for (var s = 0; s < most; s++)
        {
            var slot = _slots[s] = new Slot(n);
            for (var b = 0; b < Bodies; b++) { var body = RagdollBake.BuildBody(_bodies, shapes[b], _restP[_bodyBone[b]], _restQ[_bodyBone[b]], filter, (uint)b, (uint)s, Vector3.Zero, Vector3.Zero, _keep, RagdollBake.MovingLayer, densityOf[0][b]); slot.Body[b] = body; slot.Id[b] = body.GetID(); _ids.Add(slot.Id[b]); }
            for (var b = 0; b < Bodies; b++)
            {
                var def = defs[b]; if (def.Parent < 0) continue;
                var motor = RagdollBake.Motor(def.Bone); motor.SetTorqueLimit(MotorTorque(def.Bone) * Math.Clamp(numbers.Living, 0, 1)); // ragdoll.living of the bake's effort: a stunned man's limbs, not a dead man's
                var c = RagdollBake.BuildJoint(def, _bodyBone[def.Parent], _bodyBone[b], _restP, _restQ, _restQ, _restP, Bone(Ragdoll.Tip[def.Bone]), slot.Body[def.Parent], slot.Body[b], motor, _keep, out _, frame: Ragdoll.Frames[b]); // v0.3.7 (F16): its anatomical frame
                c.SetEnabled(false); _system.AddConstraint(c); _constraints.Add(c); slot.Joint[b] = c;
            }
            for (var g = 0; g < Patches; g++) slot.Ground[g] = MakePatch(_spacing, _patchN);
            // The pins: a small kinematic point each, parked far below, and a point joint from it to each of his bodies (off until a grip closes on that body).
            for (var p = 0; p < Pins; p++)
            {
                var park = new Vector3(0, -5000f - _ids.Count, 0);
                J.Body pinBody; using (var settings = J.BodyCreationSettings.Create(pinShape, V(park), JQuat.Identity, J.MotionType.Kinematic, RagdollBake.PinLayer)) pinBody = _bodies.CreateBody(settings);
                if (pinBody.IsNull()) throw new InvalidOperationException("Jolt ran out of bodies for a live ragdoll's pins."); slot.Pin[p] = pinBody.GetID(); _ids.Add(slot.Pin[p]); _bodies.AddBody(slot.Pin[p], J.Activation.DontActivate);
                for (var b = 0; b < Bodies; b++)
                {
                    if (b == RifleBody) continue; using var ps = J.PointConstraintSettings.Create(); ps.SetSpace(J.ConstraintSpace.WorldSpace); ps.SetPoint1(V(park)); ps.SetPoint2(V(park));
                    var c = ps.Create(pinBody, slot.Body[b]); c.SetEnabled(false); _system.AddConstraint(c); _constraints.Add(c); slot.PinJoint[p * Bodies + b] = ((J.Constraint)c).AsPointConstraint();
                }
            }
            slot.Seed = (uint)(s * 2654435761u + 12345u) | 1u;
        }
        _boxShapes = new J.Shape[Math.Max(1, boxSizes.Length)]; _capsuleShapes = new J.Shape[Math.Max(1, capsuleSizes.Length)];
        for (var i = 0; i < _boxShapes.Length; i++) { var h = i < boxSizes.Length ? Vector3.Max(boxSizes[i], new Vector3(0.1f)) : Vector3.One; _boxShapes[i] = Holder(new Vector3(h.X, h.Y, h.Z), false); }
        for (var i = 0; i < _capsuleShapes.Length; i++) { var c = i < capsuleSizes.Length ? capsuleSizes[i] : new Vector2(0.4f, 0.5f); _capsuleShapes[i] = Holder(new Vector3(MathF.Max(0.1f, c.X), MathF.Max(0.05f, c.Y), 0), true); }
        _boxes = new uint[boxes]; _boxOn = new bool[boxes]; _boxShape = new int[boxes]; _boxAt = new Vector3[boxes]; for (var i = 0; i < boxes; i++) _boxes[i] = Kinematic(_boxShapes[0]);
        _capsules = new uint[others]; _capsuleOn = new bool[others]; _capsuleShape = new int[others]; _capsuleAt = new Vector3[others]; for (var i = 0; i < others; i++) _capsules[i] = Kinematic(_capsuleShapes[0]);
        // v0.3.7 (F15): each man kind's shapes: the first are the slots' own; each other set's are held by bodies of their own, made once and never added to the world.
        _manShapes = new J.Shape[sets.Count][]; _manMiddle = new Vector3[sets.Count][];
        for (var k = 0; k < sets.Count; k++)
        {
            _manShapes[k] = new J.Shape[Bodies]; _manMiddle[k] = new Vector3[Bodies]; if (most == 0) continue;
            for (var b = 0; b < Bodies; b++)
            {
                uint id; if (k == 0) id = _slots[0].Id[b]; else { var holder = RagdollBake.BuildBody(_bodies, shapesOf[k][b], _restP[_bodyBone[b]], _restQ[_bodyBone[b]], filter, (uint)b, 0, Vector3.Zero, Vector3.Zero, _keep, RagdollBake.MovingLayer, densityOf[k][b]); id = holder.GetID(); _ids.Add(id); }
                var shape = _bodies.GetShape(id); _keep.Add(shape); _manShapes[k][b] = shape; var middle = shape.GetCenterOfMass(); _manMiddle[k][b] = new Vector3(middle.X, middle.Y, middle.Z);
            }
        }
        MakeBugs(bugs, most); // v0.3.2 (v032-ragdoll): the bugs' slots (RagdollLive.Bugs.cs)
    }

    /// <summary>v0.3.7 (F15): the shape sets there are (one per man kind's fitted shapes; 1: the hand-made ones).</summary>
    public int ShapeSets => _manShapes.Length;

    /// <summary>v0.3.7 (F15): a slot's bodies take shape set <paramref name="set"/> (out of the world, before a start): Jolt keeps each body where it is and moves its middle, so every
    /// joint and pin on it is told how far that middle moved.</summary>
    private void Reshape(Slot s, int set)
    {
        if (set == s.Shapes || (uint)set >= (uint)_manShapes.Length) return; var was = s.Shapes; s.Shapes = set;
        for (var b = 0; b < Bodies; b++)
        {
            var shape = _manShapes[set][b]; var moved = _manMiddle[set][b] - _manMiddle[was][b]; _bodies.SetShape(s.Id[b], shape, true, J.Activation.DontActivate);
            if (moved.LengthSquared() < 1e-12f) continue; var d = V(moved);
            s.Joint[b]?.NotifyShapeChanged(s.Id[b], d); for (var c = 0; c < Bodies; c++) if (Ragdoll.Bodies[c].Parent == b) s.Joint[c]?.NotifyShapeChanged(s.Id[b], d);
            for (var p = 0; p < Pins; p++) s.PinJoint[p * Bodies + b]?.NotifyShapeChanged(s.Id[b], d);
        }
    }

    /// <summary>A height-field patch of the slot (static: Jolt's height fields never move by themselves), parked far below until used. Its own shape, so its heights are its own.</summary>
    private Patch MakePatch(float spacing, int n)
    {
        n = Math.Clamp(n, 8, 128) & ~1; var half = (n - 1) * spacing * 0.5f; Array.Clear(_heights);
        var field = J.HeightFieldShapeSettings.Create(); _keep.Add(field);
        field.SetSampleCount((uint)n); field.SetHeightSamples(_heights.AsSpan(0, n * n)); /* v0.3.7 review: n x n samples, as Jolt asks (the scratch is 128 x 128 since F34) */ field.SetOffset(new JVec(-half, 0f, -half)); field.SetScale(new JVec(spacing, 1f, spacing));
        field.SetMinHeightValue(-_range); field.SetMaxHeightValue(_range); field.SetBitsPerSample(8);
        var park = new Vector3(0, -7000f - _ids.Count * 40f, 0); uint id;
        using (var settings = J.BodyCreationSettings.Create(field, V(park), JQuat.Identity, J.MotionType.Static, RagdollBake.StaticLayer)) { settings.SetFriction(0.9f); settings.SetRestitution(0f); id = _bodies.CreateAndAddBody(settings, J.Activation.DontActivate); }
        if (id == uint.MaxValue) throw new InvalidOperationException("Jolt ran out of bodies for a live ragdoll's ground.");
        _ids.Add(id); var shape = _bodies.GetShape(id); _keep.Add(shape); var height = shape.AsHeightFieldShape(); if (height.IsNull()) throw new InvalidOperationException("a live ragdoll's ground is not a height field");
        return new Patch { Id = id, Field = height, At = new Vector2(park.X, park.Z), Spacing = spacing, N = n };
    }

    /// <summary>Fills patch <paramref name="p"/> from the drawn ground about (x, z) and puts it there. Never during a step. Filled again where the ground changed, what lies on it is woken
    /// (Jolt lets resting bodies sleep, and a sleeping body never notices the ground leave it).</summary>
    private unsafe void Fill(Patch p, float x, float z)
    {
        var n = p.N; var spacing = p.Spacing; var half = (n - 1) * spacing * 0.5f; var ground = Ground; var mid = ground?.Invoke(x, z) ?? 0f; if (!float.IsFinite(mid)) mid = 0; var changed = p.On && p.Dirty;
        for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                var h = (ground?.Invoke(x - half + i * spacing, z - half + j * spacing) ?? 0f) - mid; _heights[j * n + i] = float.IsFinite(h) ? Math.Clamp(h, -_range + 0.01f, _range - 0.01f) : 0f;
            }
        fixed (float* h = _heights) p.Field.SetHeights(0, 0, (uint)n, (uint)n, h, n, _temp, 0.996195f);
        _bodies.SetPositionAndRotation(p.Id, new JVec(x, mid, z), JQuat.Identity, J.Activation.DontActivate); _bodies.NotifyShapeChanged(p.Id, default, false, J.Activation.DontActivate);
        p.At = new Vector2(x, z); p.On = true; p.Dirty = false; _fills++;
        if (changed) Wake(x, z, half);
    }

    /// <summary>Wakes every ragdoll body in the world within <paramref name="half"/> m (x and z) of (x, z).</summary>
    private void Wake(float x, float z, float half)
    {
        var n = 0;
        foreach (var s in _slots)
        {
            if (!s.Used) continue;
            for (var b = 0; b < Bodies && n < _wake.Length; b++)
            {
                if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) continue; _bodies.GetPositionAndRotation(s.Id[b], out var at, out _);
                if (MathF.Abs(at.X - x) <= half && MathF.Abs(at.Z - z) <= half) _wake[n++] = s.Id[b];
            }
        }
        n = WakeBugs(x, z, half, n); // v0.3.2 (v032-ragdoll)
        if (n > 0) _bodies.ActivateBodies(_wake.AsSpan(0, n));
    }

    private void Park(Patch p) { if (!p.On) return; _bodies.SetPositionAndRotation(p.Id, new JVec(0, -7000f - p.Id % 4096 * 40f, 0), JQuat.Identity, J.Activation.DontActivate); p.On = false; p.Dirty = false; }

    /// <summary>The numbers now (settings changed in the game reach the stepping at once; ragdoll.most, threads, stills, patch, patchSpacing, patchRange, boxes, others, pieces and living
    /// only at the next load).</summary>
    public void Tune(Sim.Battle.BattleData.RagdollData numbers) => _n = numbers;

    /// <summary>A shape of the war's obstacle sizes, held by a body of its own parked for good far below the world (never met): Jolt counts a shape's users, so the shape lives as long as the
    /// world whichever pooled obstacles take it and let it go. A box of these half sizes, or a capsule of radius X and half length Y.</summary>
    private J.Shape Holder(Vector3 size, bool capsule)
    {
        var id = Kinematic(capsule ? new Vector3(size.X, size.Y, 0) : size, capsule); _bodies.SetPositionAndRotation(id, new JVec(0, -6000f - _ids.Count, 0), JQuat.Identity, J.Activation.DontActivate);
        return _bodies.GetShape(id);
    }

    /// <summary>A pooled kinematic obstacle of a shape made with the world, parked far below it until used.</summary>
    private uint Kinematic(J.Shape shape)
    {
        using var settings = J.BodyCreationSettings.Create(shape, new JVec(0, -2000f - _ids.Count, 0), JQuat.Identity, J.MotionType.Kinematic, RagdollBake.ObstacleLayer);
        settings.SetFriction(0.9f); settings.SetRestitution(0f); var id = _bodies.CreateAndAddBody(settings, J.Activation.DontActivate); _ids.Add(id); return id;
    }

    /// <summary>A pooled kinematic obstacle, parked far below the world until used (a box of these half sizes, or a capsule of half height Y and radius X).</summary>
    private uint Kinematic(Vector3 half, bool capsule)
    {
        J.BodyCreationSettings settings;
        if (capsule) { var c = J.CapsuleShapeSettings.Create(half.Y, half.X, null!); _keep.Add(c); settings = J.BodyCreationSettings.Create(c, new JVec(0, -2000f - _ids.Count, 0), JQuat.Identity, J.MotionType.Kinematic, RagdollBake.ObstacleLayer); }
        else { var b = J.BoxShapeSettings.Create(new JVec(half.X, half.Y, half.Z), 0.02f, null!); _keep.Add(b); settings = J.BodyCreationSettings.Create(b, new JVec(0, -2000f - _ids.Count, 0), JQuat.Identity, J.MotionType.Kinematic, RagdollBake.ObstacleLayer); }
        using (settings) { settings.SetFriction(0.9f); settings.SetRestitution(0f); var id = _bodies.CreateAndAddBody(settings, J.Activation.DontActivate); _ids.Add(id); return id; }
    }

    private static bool Touching(Ragdoll.Capsule[] a, Ragdoll.Capsule[] b)
    {
        foreach (var x in a) foreach (var y in b) { var d = Vector3.Distance((x.A + x.B) / 2, (y.A + y.B) / 2); if (d < x.Radius + y.Radius + 0.02f + Vector3.Distance(x.A, x.B) / 2 + Vector3.Distance(y.A, y.B) / 2 && d < x.Radius + y.Radius + 0.1f) return true; }
        return false;
    }

    /// <summary>A free slot, or -1.</summary>
    public int Take() { for (var s = 0; s < _slots.Length; s++) if (!_slots[s].Used) return s; return -1; }
    public bool Used(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Used;
    /// <summary>v0.3.2 (v032-ragdoll): the slot's frozen man lies in the world as a still obstacle (<see cref="Rest"/>).</summary>
    public bool Resting(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Resting;
    public bool Dead(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Dead;
    public float Age(int slot) => (uint)slot < (uint)_slots.Length ? _slots[slot].Age : 0;
    /// <summary>Only his torn pieces are left in the slot (he has gone back to his clips).</summary>
    public bool Alone(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Used && _slots[slot].Alone;

    /// <summary>The body a rules part tears at (a part's root body), or -1.</summary>
    public static int BodyOfPart(int part) => (uint)part < (uint)PartBody.Length ? PartBody[part] : -1;
    /// <summary>The body at the middle of the piece a rules part comes away as: the limb's or head's own, the hips for the halves (his legs and hips), or -1.</summary>
    public static int PieceBody(int part) => part == Sim.Battle.BattleSim.ManHalves ? HipsBody : BodyOfPart(part);
    /// <summary>The body a bone of the rig is (Ragdoll.Bodies), or -1.</summary>
    public static int BodyOfBone(string bone) { for (var b = 0; b < Bodies; b++) if (Ragdoll.Bodies[b].Bone == bone) return b; return -1; }

    /// <summary>The body whose part of him the rules keep (where the man is): his hips, or his chest's half once he is torn in two.</summary>
    private static int Core(Slot s) => SpineBody >= 0 && s.Cut[SpineBody] ? SpineBody : HipsBody;

    /// <summary>The body at the top of <paramref name="b"/>'s piece: up through his joints until one is torn (or the hips).</summary>
    private static int Top(Slot s, int b) { while (b >= 0 && !s.Cut[b] && Ragdoll.Bodies[b].Parent >= 0) b = Ragdoll.Bodies[b].Parent; return b; }

    /// <summary>Body <paramref name="b"/> is in a piece torn off him (not his own part, not the rifle): its piece's top is not his (torn in two, his legs and hips are a piece).</summary>
    private static bool InPiece(Slot s, int b) => b != RifleBody && !s.Gone[b] && Top(s, b) is var t and >= 0 && t != Top(s, Core(s));

    /// <summary>Starts slot <paramref name="slot"/> on a man drawn in pose <paramref name="start"/> (and <paramref name="previous"/>, <paramref name="dt"/> before), placed in the world by
    /// <paramref name="model"/> (his model frame to the world's, size included), moving as that motion plus <paramref name="push"/> (m/s). Dead: his rifle falls away. The ground under
    /// him is filled at once.</summary>
    /// v0.3.7 (F15): <paramref name="shapes"/>, his kind's shape set (fitted to his own mesh).
    public void Start(int slot, Pose start, Pose previous, float dt, Matrix4x4 model, Vector3 push, bool dead, int shapes = 0)
    {
        if ((uint)slot >= (uint)_slots.Length || _disposed) return; var s = _slots[slot]; if (s.Used) Release(slot); if (s.Resting) Unrest(s); // v0.3.2: a resting man's bodies leave first
        Reshape(s, shapes); // v0.3.7 (F15): his own kind's shapes
        Ragdoll.WorldJoints(_skeleton, start, _q, _p); Ragdoll.WorldJoints(_skeleton, previous, _qp, _pp); var turn = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(model)); dt = MathF.Max(1e-3f, dt);
        Array.Copy(start.Local, s.StartLocal, Math.Min(start.Local.Length, s.StartLocal.Length));
        for (var b = 0; b < Bodies; b++)
        {
            var bone = _bodyBone[b]; var at = Vector3.Transform(_p[bone], model); var was = Vector3.Transform(_pp[bone], model); var q = Quaternion.Normalize(turn * _q[bone]);
            var v = (at - was) / dt + push; if (!float.IsFinite(v.X + v.Y + v.Z) || v.LengthSquared() > 900) v = push;
            _bodies.SetPositionAndRotation(s.Id[b], V(at), Q(q), J.Activation.DontActivate); s.Cut[b] = false; s.Gone[b] = false;
            if (b == RifleBody && !dead) { s.Gone[b] = true; continue; } // a living man's rifle rides his hand
            _bodies.AddBody(s.Id[b], J.Activation.Activate); _bodies.SetLinearVelocity(s.Id[b], V(v)); _bodies.SetAngularVelocity(s.Id[b], default);
        }
        for (var b = 0; b < Bodies; b++) s.Joint[b]?.SetEnabled(true);
        for (var p = 0; p < Pins; p++) s.PinOn[p] = -1;
        s.Used = true; s.Dead = dead; s.Held = false; s.Alone = false; s.Age = 0; s.Calm = 0; s.Thrash = 0; s.Spring = true; s.WantSeen = false; InUse++; Motors(s, true); // the living hold their limbs a little; the dead for ragdoll.effort seconds (a last effort)
        foreach (var g in s.Ground) Park(g); // his ground is filled before the next step (Grounds: new ground first, ragdoll.fills a frame)
    }

    /// <summary>Where the rules say he is now (world: x, z and the ground's height under him), how high he is off it, and whether his middle is pulled there (off while a bug holds him).</summary>
    public void Follow(int slot, Vector3 rulesAt, float lift, bool spring)
    {
        if ((uint)slot >= (uint)_slots.Length) return; var s = _slots[slot]; s.Target = rulesAt; s.TargetLift = lift; s.Spring = spring && !s.Alone;
    }

    /// <summary>The ground changed about (x, z) within <paramref name="radius"/> m (a crater, a trench dug): every patch it touches is filled again before the next step.</summary>
    public void Changed(float x, float z, float radius)
    {
        var half = (_patchN - 1) * _spacing * 0.5f + MathF.Max(0, radius);
        foreach (var s in _slots) { if (s.Resting && !s.Shaken && Near(s.RestBox, x, z, MathF.Max(0, radius) + 1f) && GroundMoved(s)) s.Shaken = true; if (!s.Used) continue; foreach (var p in s.Ground) if (p.On && MathF.Abs(p.At.X - x) < half && MathF.Abs(p.At.Y - z) < half) p.Dirty = true; } // v0.3.7 (F25): a frozen man there is thrown again only if the ground under him really changed (Shaken; the crowd wakes him), else he lies as he is
        ChangedBugs(x, z, radius); // v0.3.2 (v032-ragdoll)
    }

    /// <summary>The ground changed in more places than were noted (a barrage): every patch in use is filled again, a few a frame; v0.3.7 (F25): a resting man whose ground really changed
    /// is thrown again (Shaken), the rest lie as they are (they left the world before, so new dead fell through the old piles).</summary>
    public void ChangedAll() { foreach (var s in _slots) { if (s.Resting && !s.Shaken && GroundMoved(s)) s.Shaken = true; if (!s.Used) continue; foreach (var p in s.Ground) if (p.On) p.Dirty = true; } ChangedAllBugs(); }

    /// <summary>v0.3.7 (F25): whether the drawn ground under any of a resting man's bodies is no longer where it was when he came to rest (moved more than ragdoll.groundStill m).</summary>
    private bool GroundMoved(Slot s)
    {
        if (Ground is not { } ground) return false;
        for (var b = 0; b < Bodies; b++)
        {
            if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) continue; _bodies.GetPositionAndRotation(s.Id[b], out var p, out _); var g = ground(p.X, p.Z);
            if (float.IsFinite(g) && MathF.Abs(g - s.RestGround[b]) > MathF.Max(0, _n.GroundStill)) return true;
        }
        return false;
    }

    /// <summary>v0.3.7 (F25): the ground under resting slot <paramref name="slot"/> really changed since it came to rest (once: the flag is cleared).</summary>
    public bool TakeShaken(int slot) { if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Resting || !_slots[slot].Shaken) return false; _slots[slot].Shaken = false; return true; }

    /// <summary>v0.3.7 (F25): a resting dead man is thrown again from where he lies, in his own slot (no other slot is taken): his bodies move again, his joints hold again, his ground
    /// is filled before the next step. False: not resting.</summary>
    public bool Wake(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Resting || _disposed) return false; var s = _slots[slot]; s.Resting = false; s.Shaken = false;
        for (var b = 0; b < Bodies; b++) { if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) { s.Gone[b] = true; continue; } _bodies.SetMotionType(s.Id[b], J.MotionType.Dynamic, J.Activation.Activate); }
        for (var b = 0; b < Bodies; b++) { var parent = Ragdoll.Bodies[b].Parent; if (parent >= 0 && !s.Gone[b] && !s.Gone[parent] && !s.Cut[b]) s.Joint[b]?.SetEnabled(true); }
        for (var p = 0; p < Pins; p++) s.PinOn[p] = -1;
        s.Used = true; s.Dead = true; s.Held = false; s.Alone = false; s.Age = 0; s.Calm = 0; s.Thrash = 0; s.Spring = true; s.WantSeen = false; InUse++; foreach (var g in s.Ground) Park(g); return true;
    }

    /// <summary>v0.3.7 (F26): how a live man lies: face down (his chest's front toward the ground) and the way his body points along the ground (hips to chest, world x and z).
    /// False: no such man.</summary>
    public bool Lying(int slot, out bool faceDown, out Vector2 along)
    {
        faceDown = false; along = default; if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || _slots[slot].Alone) return false; var s = _slots[slot]; var chest = ChestBody;
        if (chest < 0 || s.Gone[chest] || s.Gone[HipsBody]) return false;
        _bodies.GetPositionAndRotation(s.Id[chest], out var pc, out var qc); _bodies.GetPositionAndRotation(s.Id[HipsBody], out var ph, out _);
        var front = Vector3.Transform(Vector3.UnitX, Quaternion.Normalize(new Quaternion(qc.X, qc.Y, qc.Z, qc.W)) * Quaternion.Conjugate(_restQ[_bodyBone[chest]])); // the model's +X is ahead in the bind pose
        faceDown = front.Y < 0; along = new Vector2(pc.X - ph.X, pc.Z - ph.Z); return float.IsFinite(along.X + along.Y + front.Y) && along.LengthSquared() > 1e-6f;
    }

    /// <summary>v0.3.7 (F18): the most picture time one frame's steps can cover (four steps at ragdoll.rate); a frame of more falls behind the game's clock (slow motion).</summary>
    public float MostAFrame => 4f / Math.Clamp(_n.Rate, 15, 240);

    /// <summary>A part he lost before he was live (the gore threw it then): its bodies stay out of the world, and are never drawn (the picture hides the part).</summary>
    public void Drop(int slot, int part)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || BodyOfPart(part) is not (>= 0 and var top)) return; var s = _slots[slot];
        if (part == Sim.Battle.BattleSim.ManHalves) { s.Cut[top] = true; s.Joint[top]?.SetEnabled(false); for (var b = 0; b < Bodies; b++) if (b != RifleBody && Top(s, b) == HipsBody) Out(s, b); return; } // his legs and hips went: his chest's half is the man
        s.Cut[top] = true; s.Joint[top]?.SetEnabled(false); for (var b = 0; b < Bodies; b++) if (b != RifleBody && Top(s, b) == top) Out(s, b);
    }

    /// <summary>A body leaves the world: its joints to the rest are off, and pins on it let go.</summary>
    private void Out(Slot s, int b)
    {
        if (s.Gone[b]) return; s.Gone[b] = true; if (_bodies.IsAdded(s.Id[b])) _bodies.RemoveBody(s.Id[b]);
        s.Joint[b]?.SetEnabled(false); for (var c = 0; c < Bodies; c++) if (Ragdoll.Bodies[c].Parent == b) s.Joint[c]?.SetEnabled(false);
        for (var p = 0; p < Pins; p++) if (s.PinOn[p] == b) Unpin(s, p);
    }

    /// <summary>A part torn off him now (the rules' PartsLost bit 1..6): its joint goes and the limb (or the head, or the legs and hips) flies on as its own small ragdoll, pushed by the
    /// blow (<paramref name="push"/>, m/s). True: a piece was made (the picture draws it; the gore must not throw a second one).</summary>
    public bool Tear(int slot, int part, Vector3 push)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || _slots[slot].Alone || BodyOfPart(part) is not (>= 0 and var b)) return false; var s = _slots[slot];
        if (s.Cut[b] || s.Gone[b]) return false; s.Cut[b] = true; s.Joint[b]?.SetEnabled(false);
        if (push.LengthSquared() > 1e-4f && float.IsFinite(push.X + push.Y + push.Z)) for (var c = 0; c < Bodies; c++) if (InPiece(s, c)) _bodies.AddLinearVelocity(s.Id[c], V(push));
        s.Calm = 0; return true; // the piece's own ground is filled before the next step (Grounds)
    }

    /// <summary>The man is dead now (he died while live): his rifle falls away from here on.</summary>
    public void Died(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || _slots[slot].Dead || _slots[slot].Alone) return; var s = _slots[slot]; s.Dead = true; s.Age = MathF.Min(s.Age, 0); if (RifleBody < 0) return;
        Ragdoll.WorldJoints(_skeleton, Current(slot, _work), _q, _p); var bone = _bodyBone[RifleBody]; _bodies.SetPositionAndRotation(s.Id[RifleBody], V(_p[bone]), Q(_q[bone]), J.Activation.DontActivate);
        _bodies.AddBody(s.Id[RifleBody], J.Activation.Activate); s.Gone[RifleBody] = false;
    }

    // ---- A bug's hold (v031-ragdoll) -------------------------------------------------------------------------------------

    /// <summary>Pin <paramref name="pin"/> takes hold of body <paramref name="body"/> (Ragdoll.Bodies) at the bug's socket <paramref name="at"/> (world): where the body is now, so he is
    /// dragged, not snapped; the gap closes over ragdoll.pinClose.</summary>
    public void Pin(int slot, int pin, int body, Vector3 at)
    {
        if ((uint)slot >= (uint)_slots.Length || (uint)pin >= Pins || (uint)body >= Bodies || body == RifleBody) return; var s = _slots[slot];
        if (!s.Used || s.Alone || s.Gone[body] || s.PinOn[pin] == body || !float.IsFinite(at.X + at.Y + at.Z)) return; if (s.PinOn[pin] >= 0) Unpin(s, pin);
        _bodies.SetPositionAndRotation(s.Pin[pin], V(at), JQuat.Identity, J.Activation.DontActivate); _bodies.GetPositionAndRotation(s.Id[body], out var bj, out _); var on = new Vector3(bj.X, bj.Y, bj.Z);
        if (s.PinJoint[pin * Bodies + body] is not { } c) return;
        c.SetPoint1(J.ConstraintSpace.WorldSpace, V(on)); c.SetPoint2(J.ConstraintSpace.WorldSpace, V(on)); c.SetEnabled(true);
        s.PinOn[pin] = body; s.PinTo[pin] = s.PinWas[pin] = at; s.PinGap[pin] = on - at; s.PinAge[pin] = 0; _bodies.ActivateBody(s.Id[body]);
    }

    /// <summary>Where pin <paramref name="pin"/>'s socket is this frame (world): the pin is swept there over the frame's steps.</summary>
    public void PinTo(int slot, int pin, Vector3 at)
    {
        if ((uint)slot >= (uint)_slots.Length || (uint)pin >= Pins || _slots[slot].PinOn[pin] < 0 || !float.IsFinite(at.X + at.Y + at.Z)) return; _slots[slot].PinTo[pin] = at;
    }

    /// <summary>The body pin <paramref name="pin"/> holds now, or -1.</summary>
    public int Pinned(int slot, int pin) => (uint)slot < (uint)_slots.Length && (uint)pin < Pins ? _slots[slot].PinOn[pin] : -1;

    /// <summary>Pin <paramref name="pin"/> lets go.</summary>
    public void Unpin(int slot, int pin) { if ((uint)slot < (uint)_slots.Length && (uint)pin < Pins) Unpin(_slots[slot], pin); }

    private void Unpin(Slot s, int p)
    {
        var b = s.PinOn[p]; if (b < 0) return; s.PinJoint[p * Bodies + b]?.SetEnabled(false); s.PinOn[p] = -1;
        _bodies.SetPositionAndRotation(s.Pin[p], new JVec(0, -5000f - p, 0), JQuat.Identity, J.Activation.DontActivate);
    }

    /// <summary>A bug holds him (<paramref name="held"/>): a living man flails (ragdoll.thrash); his middle is not pulled to the rules' place meanwhile (Follow's spring).</summary>
    public void Held(int slot, bool held)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return; var s = _slots[slot]; if (s.Held == held) return; s.Held = held; s.Thrash = 0;
        if (!held && s.Motors) Motors(s, true); // back to holding his limbs still
    }

    /// <summary>Let go and thrown (m/s): every body of him is moving at least that fast that way (the bite's own swing is kept).</summary>
    public void Throw(int slot, Vector3 push)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || _slots[slot].Alone) return; var s = _slots[slot]; var speed = push.Length(); if (!(speed > 0.05f) || !float.IsFinite(speed)) return; var way = push / speed;
        for (var b = 0; b < Bodies; b++) { if (s.Gone[b] || InPiece(s, b)) continue; var vj = _bodies.GetLinearVelocity(s.Id[b]); var along = vj.X * way.X + vj.Y * way.Y + vj.Z * way.Z; if (along < speed) _bodies.AddLinearVelocity(s.Id[b], V(way * (speed - along))); }
    }

    /// <summary>The joints' motors: on (holding each joint still against the fall, up to its torque) or off (slack).</summary>
    private static void Motors(Slot s, bool on)
    {
        var state = on ? J.MotorState.Velocity : J.MotorState.Off;
        for (var b = 0; b < Bodies; b++)
        {
            if (s.Joint[b] is not { } c) continue; var def = Ragdoll.Bodies[b];
            if (def.Joint == Ragdoll.JointKind.SwingTwist) { var st = ((J.Constraint)c).AsSwingTwistConstraint(); st.SetSwingMotorState(state); st.SetTwistMotorState(state); if (on) st.SetTargetAngularVelocityCS(default); }
            else if (def.Joint is Ragdoll.JointKind.Elbow or Ragdoll.JointKind.Knee) { var h = ((J.Constraint)c).AsHingeConstraint(); h.SetMotorState(state); if (on) h.SetTargetAngularVelocity(0); }
        }
        s.Motors = on;
    }

    /// <summary>A living man held by a bug flails: each joint's motor turns it at a new speed every ragdoll.thrashEvery seconds (up to ragdoll.thrash rad/s), within the living's torque.</summary>
    private void Flail(Slot s)
    {
        var most = MathF.Max(0, _n.Thrash);
        for (var b = 0; b < Bodies; b++)
        {
            if (s.Joint[b] is not { } c || s.Cut[b] || s.Gone[b]) continue; var def = Ragdoll.Bodies[b]; var k = def.Bone is "Spine" or "Spine2" ? 0.35f : 1f;
            if (def.Joint == Ragdoll.JointKind.SwingTwist) ((J.Constraint)c).AsSwingTwistConstraint().SetTargetAngularVelocityCS(new JVec(Rand(s) * most * k * 0.4f, Rand(s) * most * k, Rand(s) * most * k));
            else if (def.Joint is Ragdoll.JointKind.Elbow or Ragdoll.JointKind.Knee) ((J.Constraint)c).AsHingeConstraint().SetTargetAngularVelocity(Rand(s) * most);
        }
    }

    /// <summary>-1..1 from the slot's own little generator (xorshift: the picture's flailing needn't come out the same twice).</summary>
    private static float Rand(Slot s) { var x = s.Seed; x ^= x << 13; x ^= x >> 17; x ^= x << 5; s.Seed = x; return (x >> 8) * (2f / 16777216f) - 1f; }

    /// <summary>The bake's motor torque for a bone (RagdollBake.Motor), N m.</summary>
    private static float MotorTorque(string bone) => bone switch { "Spine" or "Spine2" => 140f, "LeftUpLeg" or "RightUpLeg" or "LeftLeg" or "RightLeg" => 160f, "Neck" => 40f, _ => 70f };

    /// <summary>The pooled obstacles this step: boxes (vehicles, buildings and bugs' striking limbs near: centre, which box size, turn) and capsules (standing men and bugs near: middle,
    /// which capsule, turn). An obstacle that stands for something else than last step takes that one's shape, and is placed, not swept. The rest are parked.</summary>
    public void Obstacles(ReadOnlySpan<(Vector3 At, int Shape, Quaternion Turn)> boxes, ReadOnlySpan<(Vector3 At, int Shape, Quaternion Turn)> capsules, float seconds)
    {
        if (_disposed) return; var step = MathF.Max(1e-3f, seconds);
        Place(_boxes, _boxOn, _boxShape, _boxAt, _boxShapes, boxes, step, -2000f); Place(_capsules, _capsuleOn, _capsuleShape, _capsuleAt, _capsuleShapes, capsules, step, -3000f);
    }

    private void Place(uint[] ids, bool[] on, int[] shapeOf, Vector3[] was, J.Shape[] shapes, ReadOnlySpan<(Vector3 At, int Shape, Quaternion Turn)> want, float step, float park)
    {
        for (var i = 0; i < ids.Length; i++)
        {
            if (i < want.Length)
            {
                var (at, shape, turn) = want[i]; shape = Math.Clamp(shape, 0, shapes.Length - 1);
                if (shape != shapeOf[i]) { _bodies.SetShape(ids[i], shapes[shape], false, J.Activation.DontActivate); shapeOf[i] = shape; on[i] = false; } // a different thing: placed where it is, not swept from the last one
                if (on[i] && Vector3.DistanceSquared(was[i], at) > 4f) on[i] = false; // v031-ragdoll: more than 2 m in a frame is another thing of the same size (the list's order changed), not a sweep
                if (!on[i]) { _bodies.SetPositionAndRotation(ids[i], V(at), Q(turn), J.Activation.Activate); on[i] = true; } else _bodies.MoveKinematic(ids[i], V(at), Q(turn), step); was[i] = at;
            }
            else if (on[i]) { _bodies.SetPositionAndRotation(ids[i], new JVec(0, park - i, 0), JQuat.Identity, J.Activation.DontActivate); on[i] = false; }
        }
    }

    /// <summary>Before the step: each slot's grounds follow him and each of his pieces, filled again where the ground changed; a body off every patch (its ground not filled yet, past
    /// this frame's ragdoll.fills) is kept on the drawn ground until it is; the held flail. New and changed ground is filled first, then ground a body nears the edge of, at most
    /// ragdoll.fills patches a frame (each is ragdoll.patch squared heights), the slots taking turns.</summary>
    private void Grounds(float seconds)
    {
        var half = (_patchN - 1) * _spacing * 0.5f; var edge = half * Math.Clamp(_n.PatchEdge, 0.1f, 0.9f); var budget = Math.Max(1, _n.Fills); var fills = 0; var ground = Ground; var most = _slots.Length;
        if (most > 0) _fillFrom = (_fillFrom + 1) % most;
        // v0.3.7 (F45): a ragdoll that has not stepped yet has its own ground filled first, under a cap of its own (ragdoll.fillsNew), so it never starts off every patch (the hand
        // lift below, a hop); ragdoll.fills stays for the patches that only follow.
        var fresh = Math.Max(0, _n.FillsNew); var freshFills = 0;
        for (var k = 0; k < most && freshFills < fresh; k++)
        {
            var s = _slots[(_fillFrom + k) % most]; if (!s.Used || s.Age > 0 || s.Alone) continue; var p = s.Ground[0];
            if (!p.On && Wants(s, 0, out var at)) { Fill(p, at.X, at.Y); freshFills += p.Cost; }
        }
        freshFills = FreshBugGrounds(fresh, freshFills);
        for (var pass = 0; pass < 2; pass++)
        {
            for (var k = 0; k < most; k++)
            {
                var s = _slots[(_fillFrom + k) % most]; if (!s.Used) continue;
                for (var g = 0; g < Patches; g++)
                {
                    var p = s.Ground[g]; if (!Wants(s, g, out var at)) { Park(p); continue; }
                    var need = pass == 0 ? !p.On || p.Dirty : MathF.Abs(at.X - p.At.X) > edge || MathF.Abs(at.Y - p.At.Y) > edge;
                    if (need && fills < budget) { Fill(p, at.X, at.Y); fills += p.Cost; }
                }
            }
            fills = BugGrounds(pass, budget, fills); // v0.3.2 (v032-ragdoll): the bugs' grounds, new ones before any that only follow
        }
        BugsOnGround(); // v0.3.2 (v032-ragdoll)
        foreach (var s in _slots)
        {
            if (!s.Used) continue;
            // A body off every patch is never let fall through the world: it is kept on the drawn ground there until its own ground is filled.
            if (ground is not null)
                for (var b = 0; b < Bodies; b++)
                {
                    if (s.Gone[b]) continue; _bodies.GetPositionAndRotation(s.Id[b], out var pj, out var qj); var on = false;
                    foreach (var p in s.Ground) if (p.On && MathF.Abs(pj.X - p.At.X) < half - _spacing && MathF.Abs(pj.Z - p.At.Y) < half - _spacing) { on = true; break; }
                    if (on) continue; var g = ground(pj.X, pj.Z); if (!(pj.Y < g - 0.05f) || !float.IsFinite(g)) continue;
                    _bodies.SetPositionAndRotation(s.Id[b], new JVec(pj.X, g + 0.1f, pj.Z), qj, J.Activation.Activate); var vj = _bodies.GetLinearVelocity(s.Id[b]); if (vj.Y < 0) _bodies.SetLinearVelocity(s.Id[b], new JVec(vj.X * 0.5f, 0, vj.Z * 0.5f));
                }
            if (s.Held && !s.Dead && s.Motors) { s.Thrash -= seconds; if (s.Thrash <= 0) { s.Thrash = MathF.Max(0.05f, _n.ThrashEvery); Flail(s); } }
        }
    }

    /// <summary>Whether ground patch <paramref name="g"/> of a slot is wanted now, and where (x, z): his own (0) under his middle while he is in the slot; a piece's (rules part 1..6) under
    /// the top body of that piece while it flies or lies torn off him.</summary>
    private bool Wants(Slot s, int g, out Vector2 at)
    {
        at = default; int b;
        if (g == 0) { if (s.Alone) return false; b = Core(s); if (b < 0 || s.Gone[b]) return false; }
        else { b = PieceBody(g); if (b < 0 || s.Gone[b] || Top(s, b) != b || !InPiece(s, b)) return false; }
        _bodies.GetPositionAndRotation(s.Id[b], out var p, out _); if (!float.IsFinite(p.X + p.Z)) return false; at = new Vector2(p.X, p.Z); return true;
    }

    /// <summary>Steps the world by <paramref name="seconds"/> of picture time (at ragdoll.rate, at most four steps a frame): the grounds and the flailing first, then each step pulls each
    /// middle to the rules' place and sweeps the pins toward their sockets.</summary>
    public void Step(float seconds)
    {
        if (!StepPrepare(seconds)) return; StepRun(); if (TakeFailure() is { } why) { GameLogSay(why); ReleaseAll(); }
    }

    /// <summary>v0.3.3 (v033-perf C1): the first half of <see cref="Step"/>, on the thread that owns the picture while the rules stand still: what is owed, and the grounds (they read
    /// the rules' ground). False: nothing to step this frame.</summary>
    public bool StepPrepare(float seconds)
    {
        _runSteps = 0; if (_disposed || InUse + BugInUse == 0 || !(seconds > 0)) { _owed = 0; return false; } var rate = Math.Clamp(_n.Rate, 15, 240); var h = 1f / rate; _owed = MathF.Min(_owed + seconds, 4 * h);
        Grounds(seconds); _runH = h; _runSeconds = seconds; _runSteps = (int)(_owed / h); return true;
    }
    private float _runH, _runSeconds; private int _runSteps; private string? _failure;
    /// <summary>v0.3.3 (v033-perf C1): how long the last <see cref="StepRun"/> took (ms).</summary>
    public double LastStepMs { get; private set; }
    /// <summary>v0.3.3 (v033-perf C1): why the last step failed (Jolt's own word), once; the caller lets every ragdoll go on its own thread.</summary>
    public string? TakeFailure() { var f = _failure; _failure = null; return f; }

    /// <summary>
    /// v0.3.3 (v033-perf C1): the second half of <see cref="Step"/>: the world's steps, the pulls and pins, the calm. It touches only the physics world and the slots' own numbers,
    /// never the rules, so it may run on another thread while the card draws, as long as nothing else calls into this world until it is done (CrowdPart.LiveJoin).
    /// </summary>
    public void StepRun()
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp(); try { StepWorld(); } finally { LastStepMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds; }
    }

    private void StepWorld()
    {
        if (_disposed || _runSteps <= 0 && !(_runSeconds > 0)) return; var h = _runH; var steps = _runSteps; _runSteps = 0; _runSeconds = 0; var close = MathF.Max(1e-3f, _n.PinClose);
        // v0.3.7 (F24): where each pull wants its body this frame and how fast that place moves (the rules' own speed, which the pull damps against). The speed is per second of the
        // world's own time stepped this frame (steps x h): the pull acts for that long, so a body moving at it keeps to where the rules have him. Not the frame's game time (in fast time
        // or at a low frame rate the world steps less than that: at most four steps), nor the frame clamped to 0.1 s. A frame with no step keeps the last place, so the next step's
        // speed covers every frame since. At most 30 m/s (a jump in the rules' place is not a speed).
        if (steps > 0)
        {
            var ran = steps * h;
            foreach (var s in _slots)
            {
                if (!s.Used) continue; var want = new Vector3(s.Target.X, s.Target.Y + s.TargetLift + 0.5f, s.Target.Z);
                s.WantSpeed = s.WantSeen ? WantSpeedOf(want - s.WantWas, ran) : Vector3.Zero; s.WantWas = want; s.WantSeen = true;
            }
            WantBugs(ran); // v0.3.7 (F24)
        }
        var stiff = MathF.Max(0, _n.Follow); var damp = 2f * MathF.Sqrt(stiff) * MathF.Max(0, _n.FollowDamp); var reach = MathF.Max(0, _n.FollowFrom);
        for (var k = 0; k < steps; k++)
        {
            _owed -= h; var along = (k + 1f) / steps;
            foreach (var s in _slots)
            {
                if (!s.Used) continue; s.Age += h;
                for (var p = 0; p < Pins; p++)
                {
                    var b = s.PinOn[p]; if (b < 0) continue; s.PinAge[p] += h; _bodies.MoveKinematic(s.Pin[p], V(Vector3.Lerp(s.PinWas[p], s.PinTo[p], along)), JQuat.Identity, h);
                    var gap = s.PinGap[p] * MathF.Max(0, 1 - s.PinAge[p] / close); s.PinJoint[p * Bodies + b]?.SetPoint1(J.ConstraintSpace.LocalToBodyCOM, V(gap)); // the grip closes on him
                }
                if (!s.Spring || s.Held || s.Gone[Core(s)]) continue; var id = s.Id[Core(s)]; _bodies.GetPositionAndRotation(id, out var pj, out _); var pos = new Vector3(pj.X, pj.Y, pj.Z); var vj = _bodies.GetLinearVelocity(id); var v = new Vector3(vj.X, vj.Y, vj.Z);
                // v0.3.7 (F24): damped against the rules' own speed (ragdoll.followDamp of critical: 1 never bobs), across the ground only while he flies or, dead, lies more than
                // ragdoll.followFrom m from where the rules have him (a dead body at rest near it is left as it lies, never slid back), up and down only while he flies. The living are
                // pulled on across the ground: they get up where the rules have them, and a gap left here would be slid across as the get-up blends out of his last live pose.
                var aloft = s.TargetLift > 0.15f; var off = new Vector2(s.WantWas.X - pos.X, s.WantWas.Z - pos.Z); var pull = Vector3.Zero; var from = s.Dead ? reach : 0f;
                if (aloft || off.LengthSquared() > from * from) { pull.X = off.X * stiff + (s.WantSpeed.X - v.X) * damp; pull.Z = off.Y * stiff + (s.WantSpeed.Z - v.Z) * damp; }
                if (aloft) pull.Y = (s.WantWas.Y - pos.Y) * stiff + (s.WantSpeed.Y - v.Y) * damp;
                if (pull == Vector3.Zero) continue; v += pull * h; if (float.IsFinite(v.X + v.Y + v.Z)) _bodies.SetLinearVelocity(id, V(v));
            }
            SpringBugs(h); // v0.3.2 (v032-ragdoll)
            var error = _system.Update(h, 1, _temp, _jobs); if (error != default) { _failure = $"live ragdolls: Jolt reported {error}; they are let go"; return; } // v0.3.3: let go by the caller, on its own thread
        }
        foreach (var s in _slots)
        {
            if (!s.Used) continue; if (steps > 0) for (var p = 0; p < Pins; p++) s.PinWas[p] = s.PinTo[p]; var still = true; // the pins are where this frame's sockets are
            for (var b = 0; b < Bodies && still; b++) { if (s.Gone[b]) continue; var vj = _bodies.GetLinearVelocity(s.Id[b]); if (vj.X * vj.X + vj.Y * vj.Y + vj.Z * vj.Z > _n.Settle * _n.Settle) still = false; }
            s.Calm = still && !s.Held ? s.Calm + steps * h : 0; // v0.3.7 (F18): physics time, as Age (at 16x a frame's game time is far more than its steps)
            if (s.Motors && s.Dead && s.Age > _n.Effort) Motors(s, false); // the dead go slack after their last effort
        }
        CalmBugs(steps * h); // v0.3.2 (v032-ragdoll); v0.3.7 (F18): physics time
    }

    /// <summary>v0.3.7 (F24): how fast the rules' place moved: <paramref name="moved"/> over <paramref name="ran"/> seconds of the world's own time, at most 30 m/s (none if not a number).</summary>
    private static Vector3 WantSpeedOf(Vector3 moved, float ran)
    {
        if (!(ran > 0)) return Vector3.Zero; var v = moved / ran; if (!float.IsFinite(v.X + v.Y + v.Z)) return Vector3.Zero; var l = v.LengthSquared(); return l > 900 ? v * (30f / MathF.Sqrt(l)) : v;
    }

    /// <summary>Settled: every body in the world slower than ragdoll.settle for ragdoll.settleFor, or live ragdoll.longest seconds (never while a bug holds him).</summary>
    public bool Settled(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Used && !_slots[slot].Held && (_slots[slot].Calm >= _n.SettleFor || _slots[slot].Age >= _n.Longest);

    /// <summary>His pose now (the world's frame: the root is his hips' place in the world, turns are the world's), as BakedFall.Sample turns bodies into bones: bones riding a body keep
    /// their pose, so no limb stretches. <paramref name="pieces"/> false, his own pose: whatever was torn off him (or lost before) is kept on him as it was when he became live, so no
    /// seam of his reaches after a flying limb (the picture hides those parts); torn in two, his hips follow his chest's half. True, the pieces' pose: every body where it is, so a torn
    /// limb is drawn where it flies (the rifle is always where its body is, once it falls).</summary>
    public Pose Current(int slot, Pose into, bool pieces = false)
    {
        var s = _slots[slot]; var n = _skeleton.Names.Length; var rest = _skeleton.RestLocalTranslation; var translation = into.TranslationBuffer; for (var k = 0; k < n; k++) translation[k] = rest[k]; into.Translation = translation;
        Span<Quaternion> bq = stackalloc Quaternion[Bodies]; Span<Vector3> bp = stackalloc Vector3[Bodies];
        for (var b = 0; b < Bodies; b++) { _bodies.GetPositionAndRotation(s.Id[b], out var p, out var q); bp[b] = new Vector3(p.X, p.Y, p.Z); bq[b] = Quaternion.Normalize(new Quaternion(q.X, q.Y, q.Z, q.W)); }
        var parents = _skeleton.Parents; var wq = s.Q; var wp = s.P;
        bool Off(int b) => !pieces && b != RifleBody && (s.Gone[b] || InPiece(s, b));
        for (var k = 0; k < n; k++)
        {
            var b = _bodyOf[k]; var p = parents[k]; if (b == RifleBody && !s.Dead) b = -1;
            if (p < 0)
            {
                if (b >= 0 && Off(b) && Core(s) is var core and >= 0 && !Off(core)) { Hang(s, core, bq[core], bp[core], out var rq, out var rp); into.Root = rp; into.Local[k] = rq; } // torn in two: his hips hang from his chest's half
                else { into.Root = bp[Math.Max(0, b)]; into.Local[k] = bq[Math.Max(0, b)]; }
                wq[k] = into.Local[k]; wp[k] = into.Root; continue;
            }
            if (b < 0 || Off(b)) into.Local[k] = s.StartLocal[k];
            else { into.Local[k] = Quaternion.Normalize(Quaternion.Conjugate(wq[p]) * bq[b]); if (b == RifleBody || s.Cut[b]) translation[k] = Vector3.Transform(bp[b] - wp[p], Quaternion.Conjugate(wq[p])); }
            wq[k] = Quaternion.Normalize(wq[p] * into.Local[k]); wp[k] = wp[p] + Vector3.Transform(translation[k], wq[p]);
        }
        return into;
    }

    /// <summary>Where his root (the hips) is when it hangs from body <paramref name="core"/> (at <paramref name="at"/>, turned <paramref name="turn"/>) as in the pose he started live in.</summary>
    private void Hang(Slot s, int core, Quaternion turn, Vector3 at, out Quaternion rootTurn, out Vector3 rootAt)
    {
        var rest = _skeleton.RestLocalTranslation; var parents = _skeleton.Parents; Span<int> path = stackalloc int[32]; var m = 0;
        for (var j = _bodyBone[core]; j >= 0 && parents[j] >= 0 && m < path.Length; j = parents[j]) path[m++] = j; // the core's bone up to (not including) the root
        var qc = Quaternion.Identity; var pc = Vector3.Zero; for (var i = m - 1; i >= 0; i--) { var j = path[i]; pc += Vector3.Transform(rest[j], qc); qc = Quaternion.Normalize(qc * s.StartLocal[j]); }
        rootTurn = Quaternion.Normalize(turn * Quaternion.Conjugate(qc)); rootAt = at - Vector3.Transform(pc, rootTurn);
    }

    /// <summary>How fast body <paramref name="body"/> moves (world m/s), for a piece handed to the gore while it still flies.</summary>
    public Vector3 Velocity(int slot, int body)
    {
        if ((uint)slot >= (uint)_slots.Length || (uint)body >= Bodies || !_slots[slot].Used || _slots[slot].Gone[body]) return default; var v = _bodies.GetLinearVelocity(_slots[slot].Id[body]); return new Vector3(v.X, v.Y, v.Z);
    }

    /// <summary>He stops being live. If limbs torn off him are still in the slot they stay, alone, until they come to rest (true: the slot is still in use for them); else it is free.</summary>
    public bool Leave(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return false; var s = _slots[slot];
        var pieces = false; for (var b = 0; b < Bodies; b++) if (InPiece(s, b)) pieces = true; if (!pieces) { Release(slot); return false; }
        for (var p = 0; p < Pins; p++) Unpin(s, p);
        for (var b = 0; b < Bodies; b++) if (!s.Gone[b] && !InPiece(s, b)) Out(s, b);
        s.Alone = true; s.Held = false; s.Spring = false; s.Calm = 0; s.Age = MathF.Min(s.Age, 0); Park(s.Ground[0]); return true;
    }

    /// <summary>The slot is free again: its bodies leave the world, its joints and pins are off, its grounds are parked.</summary>
    public void Release(int slot)
    {
        if ((uint)slot < (uint)_slots.Length && _slots[slot].Resting) { Unrest(_slots[slot]); return; } // v0.3.2: a resting man's bodies leave the world
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return; var s = _slots[slot];
        for (var p = 0; p < Pins; p++) Unpin(s, p);
        for (var b = 0; b < Bodies; b++) { s.Joint[b]?.SetEnabled(false); if (_bodies.IsAdded(s.Id[b])) _bodies.RemoveBody(s.Id[b]); s.Gone[b] = true; }
        foreach (var g in s.Ground) Park(g); s.Used = false; s.Alone = false; s.Held = false; InUse--;
    }

    /// <summary>Gore Off: every piece torn off him leaves the world (he is drawn whole); only his pieces left in the slot, it is free.</summary>
    public void DropPieces(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return; var s = _slots[slot]; if (s.Alone) { Release(slot); return; }
        for (var b = 0; b < Bodies; b++) if (InPiece(s, b)) Out(s, b);
        for (var g = 1; g < Patches; g++) Park(s.Ground[g]);
    }

    public void ReleaseAll() { for (var s = 0; s < _slots.Length; s++) Release(s); ReleaseBugs(); }

    /// <summary>v0.3.2 (v032-ragdoll, plan 4e): a dead man settled and frozen into a still: his bodies stay in the world where they lie, kinematic and still, so the next body to fall lands
    /// on him instead of through him (the dead pile up). The slot is free for taking (<see cref="Used"/> false); taking it, or <see cref="Release"/>, lets the bodies go. Only a whole
    /// man (no torn piece of his in the slot); else it is let go as before.</summary>
    public void Rest(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return; var s = _slots[slot]; if (s.Alone) { Release(slot); return; }
        for (var b = 0; b < Bodies; b++) if (InPiece(s, b)) { Release(slot); return; }
        for (var p = 0; p < Pins; p++) Unpin(s, p);
        Motors(s, false); for (var b = 0; b < Bodies; b++) s.Joint[b]?.SetEnabled(false);
        var box = NoBox; for (var b = 0; b < Bodies; b++) { if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) continue; Still(s.Id[b]); _bodies.GetPositionAndRotation(s.Id[b], out var p, out _); Grow(ref box, p.X, p.Z); var g = Ground?.Invoke(p.X, p.Z) ?? 0f; s.RestGround[b] = float.IsFinite(g) ? g : 0f; } // v0.3.7 (F25): the ground he lies on
        s.RestBox = box; s.Shaken = false; foreach (var g in s.Ground) Park(g); s.Used = false; s.Alone = false; s.Held = false; s.Resting = true; InUse--;
    }

    /// <summary>A body stops where it is and moves no more until it is let go (no speed: a kinematic body moves at the speed it is given).</summary>
    private void Still(uint id)
    {
        _bodies.SetLinearVelocity(id, default); _bodies.SetAngularVelocity(id, default); _bodies.SetMotionType(id, J.MotionType.Kinematic, J.Activation.DontActivate);
    }

    /// <summary>A resting slot's bodies leave the world (dynamic again, for their next start).</summary>
    private void Unrest(Slot s)
    {
        if (!s.Resting) return; s.Resting = false; s.Shaken = false;
        for (var b = 0; b < Bodies; b++) { if (!_bodies.IsAdded(s.Id[b])) { s.Gone[b] = true; continue; } _bodies.SetMotionType(s.Id[b], J.MotionType.Dynamic, J.Activation.DontActivate); _bodies.RemoveBody(s.Id[b]); s.Gone[b] = true; }
    }

    /// <summary>A box no place is in (min x, min z, max x, max z).</summary>
    private static readonly Vector4 NoBox = new(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
    private static void Grow(ref Vector4 box, float x, float z) { box.X = MathF.Min(box.X, x); box.Y = MathF.Min(box.Y, z); box.Z = MathF.Max(box.Z, x); box.W = MathF.Max(box.W, z); }

    /// <summary>Whether a resting slot's box (its bodies' places when it came to rest; they don't move while it rests) comes within <paramref name="reach"/> m (x and z) of (x, z).</summary>
    private static bool Near(Vector4 box, float x, float z, float reach) => x >= box.X - reach && x <= box.Z + reach && z >= box.Y - reach && z <= box.W + reach;

    /// <summary>Patches filled so far (for the frame-time line).</summary>
    public int Fills => _fills;

    private static void GameLogSay(string line) => Console.WriteLine(line);

    public void Dispose()
    {
        if (_disposed) return; _disposed = true;
        foreach (var c in _constraints) { _system.RemoveConstraint(c); c.Dispose(); }
        foreach (var id in _ids) { if (_bodies.IsAdded(id)) _bodies.RemoveBody(id); _bodies.DestroyBody(id); }
        for (var i = _keep.Count - 1; i >= 0; i--) _keep[i].Dispose();
    }

    private static JVec V(Vector3 v) => new(v.X, v.Y, v.Z);
    private static JQuat Q(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
}
