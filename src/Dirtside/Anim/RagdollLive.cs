using System.Numerics;
using J = Brutal.JoltApi;
using JQuat = Brutal.Numerics.floatQuat;
using JVec = Brutal.Numerics.float3;

namespace Dirtside.Anim;

/// <summary>
/// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md D.2): the live ragdolls' pose rows, read by the crowd's shaders (crowd_common.glsl binding 7, a frame below 0), its props
/// (CrowdKind.Posed, TurnOf) and the ray tracer (RtCrowd): <see cref="Joints"/> joints of three rows a frame, as the clip rows are. Frames 0 .. 2 x most - 1 are the live slots (two a slot:
/// this frame's and the last, for the motion vectors); the rest are the stills, the frozen poses of the dead. Picture only. Made once when a war's picture starts.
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
/// v0.3.1, v031-melee (plan 07 D.2): live Jolt ragdolls for men near the camera. The rules decide every outcome (who is thrown, how fast, where he lands, what tears, when); this only
/// animates it with real physics, and nothing it does goes back into the rules or online.
/// - One physics world for the war's picture, made once: <see cref="Most"/> slots, each the bake's rig (Ragdoll.Bodies, the shared builder RagdollBake.BuildBody/BuildJoint) made in the
///   skeleton's rest pose (so its joint limits mean the same for every man), a ground under it, kept out of the world until used. Pooled obstacles: boxes for vehicles and buildings
///   near, and shapes for standing bodies near (the bow wave's men bounce off the flank). Each is given the true size of what it stands for: the shapes of every size the war has (a
///   box per vehicle and building kind, a capsule per body kind) are made once with the world, and a pooled obstacle takes the one it needs (BodyInterface.SetShape). Nothing is made
///   while the war runs.
/// - A start places the bodies on the man's drawn pose, moving as the drawn motion and the rules' throw. His pelvis is pulled to where the rules say he is (follow, followDamp), so he
///   lands where the rules land him; his limbs are free. A tear turns its joint off (never at gore Off). Gravity is the planet's 8.83 m/s2.
/// - The rifle is a body of its own only for the dead (it falls away); a living man's rides his hand.
/// One thread at a time (the crowd's frame); <see cref="Dispose"/> only once the frame in flight is done with it.
/// </summary>
public sealed class RagdollLive : IDisposable
{
    private const int Bodies = 13;
    private static readonly int RifleBody = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == Ragdoll.RifleBone);
    /// <summary>How a man's rules part (PartsLost bit) tears his ragdoll: the body whose joint to its parent goes (arms at the shoulder, legs at the hip, the head at the neck, halves at the spine).</summary>
    private static readonly string[] PartBone = ["", "LeftArm", "RightArm", "LeftUpLeg", "RightUpLeg", "Neck", "Spine"];

    private sealed class Slot
    {
        public readonly uint[] Id = new uint[Bodies]; public readonly J.Body[] Body = new J.Body[Bodies]; public readonly J.TwoBodyConstraint?[] Joint = new J.TwoBodyConstraint?[Bodies];
        public uint Ground; public bool Used, Dead, Spring = true, Motors; public float Age, Calm; public Vector3 Target; public float TargetLift; public readonly Quaternion[] StartLocal; public readonly bool[] Torn = new bool[Bodies];
        /// <summary>This slot's own scratch, so poses are read on many threads at once.</summary>
        public readonly Quaternion[] Q; public readonly Vector3[] P;
        public Slot(int bones) { StartLocal = new Quaternion[bones]; Q = new Quaternion[bones]; P = new Vector3[bones]; }
    }

    private readonly Skeleton _skeleton; private Sim.Battle.BattleData.RagdollData _n; private readonly int[] _bodyBone; private readonly Slot[] _slots;
    private readonly List<IDisposable> _keep = []; private readonly J.TempAllocatorImpl _temp; private readonly J.JobSystemThreadPool _jobs; private readonly J.BroadPhaseLayerInterfaceTable _layers;
    private readonly J.ObjectLayerPairFilterTable _pairs; private readonly J.ObjectVsBroadPhaseLayerFilterTable _layerFilter; private readonly J.PhysicsSystem _system; private readonly J.BodyInterface _bodies;
    private readonly List<J.Constraint> _constraints = []; private readonly List<uint> _ids = [];
    private readonly uint[] _boxes, _capsules; private readonly bool[] _boxOn, _capsuleOn; private readonly int[] _boxShape, _capsuleShape; private readonly J.Shape[] _boxShapes, _capsuleShapes; private readonly Quaternion[] _q, _qp; private readonly Vector3[] _p, _pp, _restP; private readonly Quaternion[] _restQ;
    private readonly Pose _work; private float _owed; private bool _disposed;

    /// <summary>Slots there are (planet.json ragdoll.most).</summary>
    public int Most => _slots.Length;
    /// <summary>Slots in use now.</summary>
    public int InUse { get; private set; }

    /// <param name="boxSizes">The half sizes of every box an obstacle may be (a vehicle's or a building's kind): Obstacles names them by place in this list.</param>
    /// <param name="capsuleSizes">Every body shape an obstacle may be: a capsule's radius (X) and the half length of its middle (Y), along its own up.</param>
    /// <exception cref="RagdollUnavailableException">Jolt can't be loaded.</exception>
    public RagdollLive(Skeleton skeleton, Sim.Battle.BattleData.RagdollData numbers, ReadOnlySpan<Vector3> boxSizes, ReadOnlySpan<Vector2> capsuleSizes)
    {
        JoltRuntime.Ensure(); _skeleton = skeleton; _n = numbers; var most = Math.Clamp(numbers.Most, 0, 256); var n = skeleton.Names.Length;
        int Bone(string name) => Array.IndexOf(skeleton.Names, name) is var i and >= 0 ? i : throw new ArgumentException($"the skeleton has no bone {name}");
        _bodyBone = [.. Ragdoll.Bodies.Select(d => Bone(d.Bone))]; _q = new Quaternion[n]; _qp = new Quaternion[n]; _p = new Vector3[n]; _pp = new Vector3[n]; _restQ = new Quaternion[n]; _restP = new Vector3[n]; _work = new Pose(n);
        Ragdoll.WorldJoints(skeleton, skeleton.RestPose(), _restQ, _restP);
        var boxes = Math.Clamp(numbers.Boxes, 0, 256); var others = Math.Clamp(numbers.Others, 0, 512); var maxBodies = (uint)(most * (Bodies + 1) + boxes + others + boxSizes.Length + capsuleSizes.Length + 18); // the slots and their grounds, the pooled obstacles, a holder for each shape size
        _temp = J.TempAllocatorImpl.Create(16 * 1024 * 1024); _keep.Add(_temp); _jobs = J.JobSystemThreadPool.Create(2048, 8, Math.Clamp(numbers.Threads, 1, 8)); _keep.Add(_jobs); // ragdoll.threads
        _layers = J.BroadPhaseLayerInterfaceTable.Create(3, 3); _keep.Add(_layers); _layers.MapObjectToBroadPhaseLayer(RagdollBake.StaticLayer, 0); _layers.MapObjectToBroadPhaseLayer(RagdollBake.MovingLayer, 1); _layers.MapObjectToBroadPhaseLayer(RagdollBake.ObstacleLayer, 2);
        _pairs = J.ObjectLayerPairFilterTable.Create(3); _keep.Add(_pairs); _pairs.EnableCollision(RagdollBake.StaticLayer, RagdollBake.MovingLayer); _pairs.EnableCollision(RagdollBake.MovingLayer, RagdollBake.MovingLayer); _pairs.EnableCollision(RagdollBake.ObstacleLayer, RagdollBake.MovingLayer);
        _layerFilter = J.ObjectVsBroadPhaseLayerFilterTable.Create(_layers, 3, _pairs, 3); _keep.Add(_layerFilter);
        _system = J.PhysicsSystem.Create(); _keep.Add(_system); _system.Init(maxBodies, 0, 8192, 8192, _layers, _layerFilter, _pairs); _system.SetGravity(new JVec(0f, -RagdollBake.Gravity, 0f)); _bodies = _system.GetBodyInterface();
        // The rig, in the rest pose: shapes, the pairs that never touch, and which bodies are jointed.
        Matrix4x4 Joint(string name) { var i = Bone(name); var m = Matrix4x4.CreateFromQuaternion(_restQ[i]); m.Translation = _restP[i]; return m; }
        var defs = Ragdoll.Bodies; var shapes = defs.Select(d => Ragdoll.Shapes(d.Bone, Joint)).ToArray(); var filter = J.GroupFilterTable.Create((uint)Bodies); _keep.Add(filter);
        for (var a = 0; a < Bodies; a++) for (var b = a + 1; b < Bodies; b++) if (defs[a].Parent == b || defs[b].Parent == a || defs[a].Bone == Ragdoll.RifleBone || defs[b].Bone == Ragdoll.RifleBone || Touching(shapes[a], shapes[b])) filter.DisableCollision((uint)a, (uint)b);
        _slots = new Slot[most];
        for (var s = 0; s < most; s++)
        {
            var slot = _slots[s] = new Slot(n);
            for (var b = 0; b < Bodies; b++) { var body = RagdollBake.BuildBody(_bodies, shapes[b], _restP[_bodyBone[b]], _restQ[_bodyBone[b]], filter, (uint)b, (uint)s, Vector3.Zero, Vector3.Zero, _keep); slot.Body[b] = body; slot.Id[b] = body.GetID(); _ids.Add(slot.Id[b]); }
            for (var b = 0; b < Bodies; b++)
            {
                var def = defs[b]; if (def.Parent < 0) continue;
                var motor = RagdollBake.Motor(def.Bone); motor.SetTorqueLimit(MotorTorque(def.Bone) * Math.Clamp(numbers.Living, 0, 1)); // ragdoll.living of the bake's effort: a stunned man's limbs, not a dead man's
                var c = RagdollBake.BuildJoint(def, _bodyBone[def.Parent], _bodyBone[b], _restP, _restQ, _restQ, _restP, Bone(Ragdoll.Tip[def.Bone]), slot.Body[def.Parent], slot.Body[b], motor, _keep, out _);
                c.SetEnabled(false); _system.AddConstraint(c); _constraints.Add(c); slot.Joint[b] = c;
            }
            var patch = Math.Clamp(numbers.GroundBox * 0.5f, 1, 20); slot.Ground = Kinematic(new Vector3(patch, 0.25f, patch), false); // under him (ragdoll.groundBox across): its top is the ground there, tilted to it
        }
        _boxShapes = new J.Shape[Math.Max(1, boxSizes.Length)]; _capsuleShapes = new J.Shape[Math.Max(1, capsuleSizes.Length)];
        for (var i = 0; i < _boxShapes.Length; i++) { var h = i < boxSizes.Length ? Vector3.Max(boxSizes[i], new Vector3(0.1f)) : Vector3.One; _boxShapes[i] = Holder(new Vector3(h.X, h.Y, h.Z), false); }
        for (var i = 0; i < _capsuleShapes.Length; i++) { var c = i < capsuleSizes.Length ? capsuleSizes[i] : new Vector2(0.4f, 0.5f); _capsuleShapes[i] = Holder(new Vector3(MathF.Max(0.1f, c.X), MathF.Max(0.05f, c.Y), 0), true); }
        _boxes = new uint[boxes]; _boxOn = new bool[boxes]; _boxShape = new int[boxes]; for (var i = 0; i < boxes; i++) _boxes[i] = Kinematic(_boxShapes[0]);
        _capsules = new uint[others]; _capsuleOn = new bool[others]; _capsuleShape = new int[others]; for (var i = 0; i < others; i++) _capsules[i] = Kinematic(_capsuleShapes[0]);
    }

    /// <summary>The numbers now (settings changed in the game reach the stepping at once; ragdoll.most, threads, stills, groundBox, boxes, others and living only at the next load).</summary>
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
    public bool Dead(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Dead;
    public float Age(int slot) => (uint)slot < (uint)_slots.Length ? _slots[slot].Age : 0;

    /// <summary>Starts slot <paramref name="slot"/> on a man drawn in pose <paramref name="start"/> (and <paramref name="previous"/>, <paramref name="dt"/> before), placed in the world by
    /// <paramref name="model"/> (his model frame to the world's, size included), moving as that motion plus <paramref name="push"/> (m/s). Dead: his rifle falls away.</summary>
    public void Start(int slot, Pose start, Pose previous, float dt, Matrix4x4 model, Vector3 push, bool dead)
    {
        if ((uint)slot >= (uint)_slots.Length || _disposed) return; var s = _slots[slot]; if (s.Used) Release(slot);
        Ragdoll.WorldJoints(_skeleton, start, _q, _p); Ragdoll.WorldJoints(_skeleton, previous, _qp, _pp); var turn = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(model)); dt = MathF.Max(1e-3f, dt);
        Array.Copy(start.Local, s.StartLocal, Math.Min(start.Local.Length, s.StartLocal.Length));
        for (var b = 0; b < Bodies; b++)
        {
            var bone = _bodyBone[b]; var at = Vector3.Transform(_p[bone], model); var was = Vector3.Transform(_pp[bone], model); var q = Quaternion.Normalize(turn * _q[bone]);
            var v = (at - was) / dt + push; if (!float.IsFinite(v.X + v.Y + v.Z) || v.LengthSquared() > 900) v = push;
            _bodies.SetPositionAndRotation(s.Id[b], V(at), Q(q), J.Activation.DontActivate); s.Torn[b] = false;
            if (b == RifleBody && !dead) continue; // a living man's rifle rides his hand
            _bodies.AddBody(s.Id[b], J.Activation.Activate); _bodies.SetLinearVelocity(s.Id[b], V(v)); _bodies.SetAngularVelocity(s.Id[b], default);
        }
        for (var b = 0; b < Bodies; b++) s.Joint[b]?.SetEnabled(true);
        s.Used = true; s.Dead = dead; s.Age = 0; s.Calm = 0; s.Spring = true; InUse++; Motors(s, true); // the living hold their limbs a little; the dead for ragdoll.effort seconds (a last effort)
    }

    /// <summary>Where the rules say he is now (world: x, z and the ground's height under him), how high he is off it, and whether the pelvis is pulled there (off while a bug's hold
    /// pins him, plan D.2).</summary>
    public void Follow(int slot, Vector3 rulesAt, float lift, bool spring)
    {
        if ((uint)slot >= (uint)_slots.Length) return; var s = _slots[slot]; s.Target = rulesAt; s.TargetLift = lift; s.Spring = spring;
    }

    /// <summary>The ground under slot <paramref name="slot"/>: its height at the pelvis and its up there.</summary>
    public void Ground(int slot, Vector3 at, Vector3 up)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return; if (!(up.LengthSquared() > 1e-6f) || !float.IsFinite(up.X + up.Y + up.Z)) up = Vector3.UnitY; up = Vector3.Normalize(up);
        var tilt = Quaternion.Normalize(new Quaternion(up.Z, 0, -up.X, 1 + up.Y)); var centre = at - up * 0.25f; _bodies.SetPositionAndRotation(_slots[slot].Ground, V(centre), Q(tilt), J.Activation.DontActivate);
    }

    /// <summary>A part torn off him (the rules' PartsLost bit 1..6): its joint goes and the limb is free (the picture hides it; the gore throws the piece).</summary>
    public void Tear(int slot, int part)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || part < 1 || part >= PartBone.Length) return; var s = _slots[slot];
        var b = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == PartBone[part]); if (b < 0 || s.Torn[b]) return; s.Torn[b] = true; s.Joint[b]?.SetEnabled(false);
    }

    /// <summary>The man is dead now (he died while live): his rifle falls away from here on.</summary>
    public void Died(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used || _slots[slot].Dead) return; var s = _slots[slot]; s.Dead = true; s.Age = MathF.Min(s.Age, 0); if (RifleBody < 0) return;
        Ragdoll.WorldJoints(_skeleton, Current(slot, _work), _q, _p); var bone = _bodyBone[RifleBody]; _bodies.SetPositionAndRotation(s.Id[RifleBody], V(_p[bone]), Q(_q[bone]), J.Activation.DontActivate);
        _bodies.AddBody(s.Id[RifleBody], J.Activation.Activate);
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

    /// <summary>The bake's motor torque for a bone (RagdollBake.Motor), N m.</summary>
    private static float MotorTorque(string bone) => bone switch { "Spine" or "Spine2" => 140f, "LeftUpLeg" or "RightUpLeg" or "LeftLeg" or "RightLeg" => 160f, "Neck" => 40f, _ => 70f };

    /// <summary>The pooled obstacles this step: boxes (vehicles and buildings near: centre, which box size, turn) and capsules (standing men and bugs near: middle, which capsule, turn).
    /// An obstacle that stands for something else than last step takes that one's shape, and is placed, not swept. The rest are parked.</summary>
    public void Obstacles(ReadOnlySpan<(Vector3 At, int Shape, Quaternion Turn)> boxes, ReadOnlySpan<(Vector3 At, int Shape, Quaternion Turn)> capsules, float seconds)
    {
        if (_disposed) return; var step = MathF.Max(1e-3f, seconds);
        Place(_boxes, _boxOn, _boxShape, _boxShapes, boxes, step, -2000f); Place(_capsules, _capsuleOn, _capsuleShape, _capsuleShapes, capsules, step, -3000f);
    }

    private void Place(uint[] ids, bool[] on, int[] shapeOf, J.Shape[] shapes, ReadOnlySpan<(Vector3 At, int Shape, Quaternion Turn)> want, float step, float park)
    {
        for (var i = 0; i < ids.Length; i++)
        {
            if (i < want.Length)
            {
                var (at, shape, turn) = want[i]; shape = Math.Clamp(shape, 0, shapes.Length - 1);
                if (shape != shapeOf[i]) { _bodies.SetShape(ids[i], shapes[shape], false, J.Activation.DontActivate); shapeOf[i] = shape; on[i] = false; } // a different thing: placed where it is, not swept from the last one
                if (!on[i]) { _bodies.SetPositionAndRotation(ids[i], V(at), Q(turn), J.Activation.Activate); on[i] = true; } else _bodies.MoveKinematic(ids[i], V(at), Q(turn), step);
            }
            else if (on[i]) { _bodies.SetPositionAndRotation(ids[i], new JVec(0, park - i, 0), JQuat.Identity, J.Activation.DontActivate); on[i] = false; }
        }
    }

    /// <summary>Steps the world by <paramref name="seconds"/> of picture time (at ragdoll.rate, at most four steps a frame), pulling each pelvis to the rules' place first.</summary>
    public void Step(float seconds)
    {
        if (_disposed || InUse == 0 || !(seconds > 0)) { _owed = 0; return; } var rate = Math.Clamp(_n.Rate, 15, 240); var h = 1f / rate; _owed = MathF.Min(_owed + seconds, 4 * h);
        var hips = Array.FindIndex(Ragdoll.Bodies, d => d.Bone == "Hips");
        while (_owed >= h)
        {
            _owed -= h;
            foreach (var s in _slots)
            {
                if (!s.Used) continue; s.Age += h; if (!s.Spring) continue; var id = s.Id[hips]; _bodies.GetPositionAndRotation(id, out var pj, out _); var p = new Vector3(pj.X, pj.Y, pj.Z); var vj = _bodies.GetLinearVelocity(id); var v = new Vector3(vj.X, vj.Y, vj.Z);
                var want = new Vector3(s.Target.X, p.Y, s.Target.Z); var aloft = s.TargetLift > 0.15f; if (aloft) want.Y = s.Target.Y + s.TargetLift + 0.5f;
                var pull = (want - p) * _n.Follow - v * (_n.FollowDamp * 0.1f); if (!aloft) pull.Y = 0; v += pull * h; if (float.IsFinite(v.X + v.Y + v.Z)) _bodies.SetLinearVelocity(id, V(v));
            }
            var error = _system.Update(h, 1, _temp, _jobs); if (error != default) { GameLogSay($"live ragdolls: Jolt reported {error}; they are let go"); ReleaseAll(); return; }
        }
        foreach (var s in _slots)
        {
            if (!s.Used) continue; var still = true;
            for (var b = 0; b < Bodies && still; b++) { if (b == RifleBody && !s.Dead) continue; var vj = _bodies.GetLinearVelocity(s.Id[b]); if (vj.X * vj.X + vj.Y * vj.Y + vj.Z * vj.Z > _n.Settle * _n.Settle) still = false; }
            s.Calm = still ? s.Calm + seconds : 0;
            if (s.Motors && s.Dead && s.Age > _n.Effort) Motors(s, false); // the dead go slack after their last effort
        }
    }

    /// <summary>Settled: every body slower than ragdoll.settle for ragdoll.settleFor, or live ragdoll.longest seconds.</summary>
    public bool Settled(int slot) => (uint)slot < (uint)_slots.Length && _slots[slot].Used && (_slots[slot].Calm >= _n.SettleFor || _slots[slot].Age >= _n.Longest);

    /// <summary>His pose now (the world's frame: the root is his hips' place in the world, turns are the world's), as BakedFall.Sample turns bodies into bones: bones riding a body keep
    /// their pose, so no limb stretches.</summary>
    public Pose Current(int slot, Pose into)
    {
        var s = _slots[slot]; var n = _skeleton.Names.Length; var rest = _skeleton.RestLocalTranslation; var translation = into.TranslationBuffer; for (var k = 0; k < n; k++) translation[k] = rest[k]; into.Translation = translation;
        Span<Quaternion> bq = stackalloc Quaternion[Bodies]; Span<Vector3> bp = stackalloc Vector3[Bodies];
        for (var b = 0; b < Bodies; b++) { _bodies.GetPositionAndRotation(s.Id[b], out var p, out var q); bp[b] = new Vector3(p.X, p.Y, p.Z); bq[b] = Quaternion.Normalize(new Quaternion(q.X, q.Y, q.Z, q.W)); }
        var parents = _skeleton.Parents; var wq = s.Q; var wp = s.P;
        for (var k = 0; k < n; k++)
        {
            var b = Array.IndexOf(_bodyBone, k); var p = parents[k]; if (b == RifleBody && !s.Dead) b = -1;
            if (p < 0) { into.Root = bp[Math.Max(0, b)]; into.Local[k] = bq[Math.Max(0, b)]; wq[k] = into.Local[k]; wp[k] = into.Root; continue; }
            if (b < 0) into.Local[k] = s.StartLocal[k];
            else { into.Local[k] = Quaternion.Normalize(Quaternion.Conjugate(wq[p]) * bq[b]); if (_skeleton.Names[k] == Ragdoll.RifleBone) translation[k] = Vector3.Transform(bp[b] - wp[p], Quaternion.Conjugate(wq[p])); }
            wq[k] = Quaternion.Normalize(wq[p] * into.Local[k]); wp[k] = wp[p] + Vector3.Transform(translation[k], wq[p]);
        }
        return into;
    }

    /// <summary>The slot is free again: its bodies leave the world, its joints are off.</summary>
    public void Release(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length || !_slots[slot].Used) return; var s = _slots[slot];
        for (var b = 0; b < Bodies; b++) { s.Joint[b]?.SetEnabled(false); if (_bodies.IsAdded(s.Id[b])) _bodies.RemoveBody(s.Id[b]); }
        _bodies.SetPositionAndRotation(s.Ground, new JVec(0, -4000f - slot, 0), JQuat.Identity, J.Activation.DontActivate); s.Used = false; InUse--;
    }

    public void ReleaseAll() { for (var s = 0; s < _slots.Length; s++) Release(s); }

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
