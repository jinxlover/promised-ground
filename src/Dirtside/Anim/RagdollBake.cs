using System.Numerics;
using J = Brutal.JoltApi;
using JQuat = Brutal.Numerics.floatQuat;
using JVec = Brutal.Numerics.float3;

namespace Dirtside.Anim;

/// <summary>A box of an obstacle, in the obstacle's own frame (centre, half sizes, rotation).</summary>
public readonly record struct ObstacleBox(Vector3 Centre, Vector3 Half, Quaternion Rotation);

/// <summary>
/// Something a ragdoll hits besides the ground (task 5): a vehicle part, later a building's walls, floors and roof.
/// <paramref name="Pose"/> gives the obstacle's frame (in the fall's frame) at each age of the fall (seconds since it
/// began); it is followed as a kinematic body, so a moving one shoves bodies and carries those lying on it. A
/// <paramref name="Static"/> obstacle (a building) is placed once at age 0 and never moves.
/// <paramref name="MovesUntil"/>: the age after which it no longer moves (the bake keeps going until then, so a body
/// that has come to rest is still shoved by a vehicle arriving later); infinity: up to RagdollBake.MaxSecondsMoving.
/// </summary>
public sealed record RagdollObstacle(string Name, IReadOnlyList<ObstacleBox> Boxes, Func<float, Matrix4x4> Pose,
    bool Static = false, float MovesUntil = float.PositiveInfinity);

/// <summary>v0.1.2 (kills W3, B7 2.5 B): a ragdoll body held to a moving point (a bug's grip or jaw socket, in the fall's frame at each age) from one age until another. Held where it
/// is when the grip closes, so it isn't snapped across: the point drags it from there.</summary>
public readonly record struct RagdollPin(string Bone, Func<float, Vector3> At, float From, float Until);

/// <summary>v0.1.2 (kills W3): a limb torn off at an age: its joint to its parent goes, and the rest of him reacts to losing it. <paramref name="Rigid"/>: in the baked frames the
/// torn limb is written held to its parent as it was at the tear (the gore throws the real piece; at gore Off the limb is drawn on and must not fly or snap). False: written as it flew.</summary>
public readonly record struct RagdollTear(string Bone, float At, bool Rigid = true);

/// <summary>v0.1.2 (kills W3): what a bug does to a man in a kill move: pins, tears, and his last effort (joint motors toward the pose he had when he was taken, for
/// <paramref name="Effort"/> seconds, then he goes slack). <paramref name="Seconds"/>: bake at least this long (the move's length).</summary>
public sealed record RagdollHold(IReadOnlyList<RagdollPin> Pins, IReadOnlyList<RagdollTear> Tears, float Effort = 0.35f, float Seconds = 0);

/// <summary>Jolt (the physics library under the ragdolls) could not be loaded; the message says what to do.</summary>
public sealed class RagdollUnavailableException(string message, Exception inner) : Exception(message, inner);

/// <summary>
/// Simulates one ragdoll fall with Jolt, once, at a fixed time step on one thread, so the same inputs always give the
/// same frames (any <c>--time</c> repeats exactly). The bodies start exactly on the start pose, moving as the
/// animation moved between <c>previous</c> and <c>start</c>, plus the push; the ground is a height field sampled from
/// the given height function around the soldier (trench walls and craters included at 8 cm spacing). Separate falls
/// share nothing, so they may bake on separate threads.
/// </summary>
public static class RagdollBake
{
    /// <summary>Physics step and stored frame rate (Hz).</summary>
    public const float Rate = 120f;
    /// <summary>Longest bake (seconds); a fall that has come to rest stops earlier and holds its last frame.</summary>
    public const float MaxSeconds = 5f;
    /// <summary>Ground samples per side and their spacing (metres): a 10.2 m square around where the fall heads.</summary>
    public const int GroundSamples = 128;
    public const float GroundSpacing = 0.08f;

    /// <summary>Longest bake when a moving obstacle (a driving vehicle) comes near the fall (seconds).</summary>
    public const float MaxSecondsMoving = 16f;
    /// <summary>Obstacles whose frame never comes this close to the fall's start (metres) are left out.</summary>
    public const float ObstacleReach = 14f;

    internal const ushort StaticLayer = 0, MovingLayer = 1, ObstacleLayer = 2, PinLayer = 3; // v0.1.2: pins (a bug's sockets) touch nothing

    /// <summary>Sign of Jolt's hinge angle relative to "flexion" (the elbow/knee bending the right way).</summary>
    internal const float HingeSign = 1f;

    /// <param name="start">The pose when the fall begins (model space: +Y up, front +X).</param>
    /// <param name="previous">The pose <paramref name="dt"/> seconds before, in the same frame (its motion carries on).</param>
    /// <param name="impulse">Extra velocity (m/s) the push gives, mostly to the pelvis and legs.</param>
    /// <param name="ground">Ground height at (x, z) in the same frame.</param>
    /// <param name="seed">Small per-soldier variation of the push.</param>
    /// <param name="obstacles">Vehicles (and later buildings) the body can hit, in the same frame.</param>
    /// <param name="weapon">The held weapon's ragdoll capsule in the Rifle joint frame (null: the shipped rifle's).</param>
    /// <param name="hold">v0.1.2 (kills W3): a bug's kill move on him (pins, tears, last effort); null: a plain fall.</param>
    /// <param name="fit">v0.3.7 (F15): his shapes fitted to his mesh (Ragdoll.Fit); null: the hand-made ones.</param>
    public static BakedFall Run(Skeleton skeleton, Pose start, Pose previous, float dt, Vector3 impulse,
        Func<float, float, float> ground, int seed, IReadOnlyList<RagdollObstacle>? obstacles = null, Ragdoll.Capsule? weapon = null, RagdollHold? hold = null, Ragdoll.Capsule[][]? fit = null)
    {
        JoltRuntime.Ensure();
        var n = skeleton.Names.Length;
        var q0 = new Quaternion[n];
        var p0 = new Vector3[n];
        var qp = new Quaternion[n];
        var pp = new Vector3[n];
        Ragdoll.WorldJoints(skeleton, start, q0, p0);
        Ragdoll.WorldJoints(skeleton, previous, qp, pp);
        int Bone(string name) => Array.IndexOf(skeleton.Names, name) is var i and >= 0 ? i
            : throw new ArgumentException($"the skeleton has no bone {name}");
        Matrix4x4 Joint(string name)
        {
            var i = Bone(name);
            var m = Matrix4x4.CreateFromQuaternion(q0[i]);
            m.Translation = p0[i];
            return m;
        }

        var defs = Ragdoll.Bodies;
        var count = defs.Length;
        var bodyBone = defs.Select(d => Bone(d.Bone)).ToArray();
        var shapes = defs.Select(d => Ragdoll.Shapes(d.Bone, Joint, weapon, fit)).ToArray();

        // Rest pose, for the anatomical hinge axes (knees bend back, elbows forward).
        var restQ = new Quaternion[n];
        var restP = new Vector3[n];
        Ragdoll.WorldJoints(skeleton, skeleton.RestPose(), restQ, restP);

        var rng = new Random(seed);
        var push = impulse * (0.9f + 0.2f * (float)rng.NextDouble());
        if (impulse.LengthSquared() > 1e-6f)
        {
            var side = Vector3.Cross(Vector3.UnitY, impulse);
            if (side.LengthSquared() > 1e-6f)
                push += Vector3.Normalize(side) * impulse.Length() * 0.08f * (2f * (float)rng.NextDouble() - 1f);
        }

        using var temp = J.TempAllocatorImpl.Create(8 * 1024 * 1024);
        using var jobs = J.JobSystemSingleThreaded.Create(1024);
        var layers = hold is null ? 3u : 4u;
        using var broadPhaseLayers = J.BroadPhaseLayerInterfaceTable.Create(layers, layers);
        broadPhaseLayers.MapObjectToBroadPhaseLayer(StaticLayer, 0);
        broadPhaseLayers.MapObjectToBroadPhaseLayer(MovingLayer, 1);
        broadPhaseLayers.MapObjectToBroadPhaseLayer(ObstacleLayer, 2);
        if (hold is not null) broadPhaseLayers.MapObjectToBroadPhaseLayer(PinLayer, 3);
        using var pairFilter = J.ObjectLayerPairFilterTable.Create(layers);
        pairFilter.EnableCollision(StaticLayer, MovingLayer);
        pairFilter.EnableCollision(MovingLayer, MovingLayer);
        pairFilter.EnableCollision(ObstacleLayer, MovingLayer); // obstacles hit bodies, never the ground or each other
        using var broadPhaseFilter = J.ObjectVsBroadPhaseLayerFilterTable.Create(broadPhaseLayers, layers, pairFilter, layers);
        using var system = J.PhysicsSystem.Create();
        system.Init(128, 0, 2048, 2048, broadPhaseLayers, broadPhaseFilter, pairFilter);
        system.SetGravity(new JVec(0f, -Gravity, 0f)); // v0.3.1 (v031-melee, plan 07 D.2): the planet's 8.83 m/s2 (CLAUDE.md), the bakes and the live ragdolls alike
        var bodies = system.GetBodyInterface();
        var keep = new List<IDisposable>();
        var ids = new List<uint>();
        var constraints = new List<J.Constraint>();
        try
        {
            // Ground: a height field centred where the fall will end up.
            var hips = p0[bodyBone[0]];
            var drift = (p0[bodyBone[0]] - pp[bodyBone[0]]) / dt * 0.4f + push * 0.55f;
            var extent = (GroundSamples - 1) * GroundSpacing;
            var corner = new Vector2(hips.X + drift.X - extent / 2f, hips.Z + drift.Z - extent / 2f);
            var heights = new float[GroundSamples * GroundSamples];
            for (var z = 0; z < GroundSamples; z++)
                for (var x = 0; x < GroundSamples; x++)
                    heights[z * GroundSamples + x] = ground(corner.X + x * GroundSpacing, corner.Y + z * GroundSpacing);
            var field = J.HeightFieldShapeSettings.Create();
            keep.Add(field);
            field.SetSampleCount(GroundSamples);
            field.SetHeightSamples(heights);
            field.SetOffset(new JVec(corner.X, 0f, corner.Y));
            field.SetScale(new JVec(GroundSpacing, 1f, GroundSpacing));
            field.SetBitsPerSample(field.CalculateBitsPerSampleForError(0.003f));
            using (var groundSettings = J.BodyCreationSettings.Create(field, default, JQuat.Identity, J.MotionType.Static, StaticLayer))
            {
                groundSettings.SetFriction(0.9f);
                ids.Add(bodies.CreateAndAddBody(groundSettings, J.Activation.DontActivate));
            }

            // Obstacles near the fall: kinematic bodies (static for buildings) made of their boxes.
            var hipsStart = p0[bodyBone[0]];
            var moving = new List<(uint Id, RagdollObstacle Obstacle)>();
            var holdUntil = 0f;
            foreach (var obstacle in obstacles ?? [])
            {
                var until = obstacle.Static ? 0f : MathF.Min(obstacle.MovesUntil, MaxSecondsMoving);
                var near = false;
                for (var age = 0f; age <= MathF.Max(until, 0f) + 0.01f && !near; age += 0.25f)
                    near = Vector3.Distance(obstacle.Pose(age).Translation, hipsStart) < ObstacleReach;
                if (!near || obstacle.Boxes.Count == 0)
                    continue;
                var shape = J.StaticCompoundShapeSettings.Create();
                keep.Add(shape);
                foreach (var box in obstacle.Boxes)
                {
                    var radius = MathF.Min(0.02f, 0.5f * MathF.Min(box.Half.X, MathF.Min(box.Half.Y, box.Half.Z)));
                    var b = J.BoxShapeSettings.Create(V(box.Half), radius, null!);
                    keep.Add(b);
                    shape.AddShape(V(box.Centre), Q(box.Rotation), b);
                }
                Matrix4x4.Decompose(obstacle.Pose(0f), out _, out var rotation0, out var position0);
                using var obstacleSettings = J.BodyCreationSettings.Create(shape, V(position0), Q(Quaternion.Normalize(rotation0)),
                    obstacle.Static ? J.MotionType.Static : J.MotionType.Kinematic, ObstacleLayer);
                obstacleSettings.SetFriction(0.8f);
                obstacleSettings.SetRestitution(0f);
                var id = bodies.CreateAndAddBody(obstacleSettings, obstacle.Static ? J.Activation.DontActivate : J.Activation.Activate);
                ids.Add(id);
                if (!obstacle.Static)
                {
                    moving.Add((id, obstacle));
                    holdUntil = MathF.Max(holdUntil, until);
                }
            }
            var firstBody = ids.Count;

            // Which body pairs may touch: never jointed neighbours, nor pairs already overlapping in the start pose
            // (arms tucked against the chest around the rifle), nor the rifle and its owner.
            var filter = J.GroupFilterTable.Create((uint)count);
            keep.Add(filter);
            for (var a = 0; a < count; a++)
                for (var b = a + 1; b < count; b++)
                {
                    var jointed = defs[a].Parent == b || defs[b].Parent == a;
                    var rifle = defs[a].Bone == Ragdoll.RifleBone || defs[b].Bone == Ragdoll.RifleBone;
                    if (jointed || rifle || Overlap(shapes[a], shapes[b], 0.02f))
                        filter.DisableCollision((uint)a, (uint)b);
                }

            var created = new J.Body[count];
            for (var b = 0; b < count; b++)
            {
                var bone = bodyBone[b];
                var velocity = (p0[bone] - pp[bone]) / dt + push * Weight(defs[b].Bone);
                var density = fit is null || defs[b].Bone == Ragdoll.RifleBone ? 0f : Ragdoll.Density(Ragdoll.Shapes(defs[b].Bone, Joint), shapes[b]); // v0.3.7 (F15): a man's weight in his fitted shapes
                var body = BuildBody(bodies, shapes[b], p0[bone], q0[bone], filter, (uint)b, 0, velocity, Angular(qp[bone], q0[bone], dt), keep, MovingLayer, density);
                created[b] = body;
                ids.Add(body.GetID());
                bodies.AddBody(body.GetID(), J.Activation.Activate);
            }

            var jointOf = new J.TwoBodyConstraint?[count]; var hingeStart = new float[count];
            for (var b = 0; b < count; b++)
            {
                var def = defs[b];
                if (def.Parent < 0)
                    continue;
                var constraint = BuildJoint(def, bodyBone[def.Parent], bodyBone[b], p0, q0, restQ, restP, Bone(Ragdoll.Tip[def.Bone]), created[def.Parent], created[b], hold is { Effort: > 0 } ? Motor(def.Bone) : null, keep, out hingeStart[b]);
                system.AddConstraint(constraint);
                constraints.Add(constraint);
                jointOf[b] = constraint;
            }
            var held = hold is null ? null : new Holding(hold, defs, bodies, system, created, jointOf, hingeStart, ids, keep, constraints);

            // Step and record. Stop once everything has gone to sleep (Jolt's rest test) and hold that frame.
            var maxFrames = (int)(MathF.Max(MathF.Max(MaxSeconds, (hold?.Seconds ?? 0) + 1.5f), MathF.Min(holdUntil + 3f, MaxSecondsMoving)) * Rate) + 1;
            var rotations = new List<Quaternion>(maxFrames * count);
            var positions = new List<Vector3>(maxFrames * count);
            var bodyIds = ids.Skip(firstBody).Take(count).ToArray(); // v0.3.7 (F02): his bodies only; a kill move's pins (Holding) come after them in ids and are never recorded
            for (var frame = 0; frame < maxFrames; frame++)
            {
                if (frame > 0)
                {
                    // Moving obstacles head for where they are at the end of this step.
                    foreach (var (id, obstacle) in moving)
                    {
                        Matrix4x4.Decompose(obstacle.Pose(frame / Rate), out _, out var r, out var p);
                        bodies.MoveKinematic(id, V(p), Q(Quaternion.Normalize(r)), 1f / Rate);
                    }
                    held?.Step(frame / Rate, (frame - 1) / Rate);
                    var error = system.Update(1f / Rate, 1, temp, jobs);
                    if (error != default)
                        throw new InvalidOperationException($"Jolt reported {error} while baking a ragdoll fall.");
                }
                foreach (var id in bodyIds)
                {
                    bodies.GetPositionAndRotation(id, out var position, out var rotation);
                    positions.Add(new Vector3(position.X, position.Y, position.Z));
                    rotations.Add(Quaternion.Normalize(new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W)));
                }
                held?.Record(frame, positions, rotations, count);
                if (frame > Rate && frame / Rate > holdUntil && frame / Rate > (hold?.Seconds ?? 0) && bodyIds.All(id => !bodies.IsActive(id)))
                    break;
            }
            held?.Rigid(positions, rotations, count);
            // Frame 0 is exactly the start pose (Jolt stores rotations as given, but keep the pose bit-exact).
            for (var b = 0; b < count; b++)
            {
                rotations[b] = q0[bodyBone[b]];
                positions[b] = p0[bodyBone[b]];
            }
            return new BakedFall(skeleton, start, bodyBone, Rate, rotations.ToArray(), positions.ToArray());
        }
        finally
        {
            // Each Create handed us a reference of our own: drop it once the system has let go.
            foreach (var c in constraints)
            {
                system.RemoveConstraint(c);
                c.Dispose();
            }
            foreach (var id in ids)
            {
                bodies.RemoveBody(id);
                bodies.DestroyBody(id);
            }
            for (var i = keep.Count - 1; i >= 0; i--)
                keep[i].Dispose();
        }
    }

    /// <summary>v0.3.1: the planet's gravity (m/s2), for the bakes and the live ragdolls (Sim.Planet.Gravity).</summary>
    public const float Gravity = 8.83f;

    /// <summary>v0.3.1 (v031-melee, plan 07 D.2): one ragdoll body, the bake's and the live ragdolls' alike: its capsules (world points of the pose it is made in) as a compound in its
    /// bone's frame, at <paramref name="origin"/> turned <paramref name="rotation"/>, in collision group <paramref name="group"/> (sub-group: its place in Ragdoll.Bodies), moving.</summary>
    /// v0.3.2 (v032-ragdoll): <paramref name="density"/> (kg/m3) of its shapes; 0 leaves Jolt's own (1000), as the men's and the bake's bodies have it.
    internal static J.Body BuildBody(J.BodyInterface bodies, Ragdoll.Capsule[] capsules, Vector3 origin, Quaternion rotation, J.GroupFilterTable filter, uint sub, uint group, Vector3 velocity, Vector3 spin, List<IDisposable> keep, ushort layer = MovingLayer, float density = 0)
    {
        var inverse = Quaternion.Conjugate(rotation);
        var compound = J.StaticCompoundShapeSettings.Create();
        keep.Add(compound);
        foreach (var c in capsules)
        {
            var a = Vector3.Transform(c.A - origin, inverse);
            var e = Vector3.Transform(c.B - origin, inverse);
            var length = Vector3.Distance(a, e);
            if (length < 1e-4f)
            {
                var sphere = J.SphereShapeSettings.Create(c.Radius);
                keep.Add(sphere); if (density > 0) sphere.SetDensity(density);
                compound.AddShape(V((a + e) / 2f), JQuat.Identity, sphere);
            }
            else
            {
                var capsule = J.CapsuleShapeSettings.Create(length / 2f, c.Radius);
                keep.Add(capsule); if (density > 0) capsule.SetDensity(density);
                compound.AddShape(V((a + e) / 2f), Q(FromTo(Vector3.UnitY, (e - a) / length)), capsule);
            }
        }
        using var settings = J.BodyCreationSettings.Create(compound, V(origin), Q(rotation), J.MotionType.Dynamic, layer);
        using var groupOf = J.CollisionGroup.Create(filter, group, sub);
        settings.SetCollisionGroup(groupOf);
        settings.SetMotionQuality(J.MotionQuality.LinearCast);
        settings.SetFriction(0.8f);
        settings.SetRestitution(0f);
        settings.SetLinearDamping(0.05f);
        settings.SetAngularDamping(0.6f);
        settings.SetLinearVelocity(V(velocity));
        settings.SetAngularVelocity(V(spin));
        var body = bodies.CreateBody(settings);
        if (body.IsNull())
            throw new InvalidOperationException("Jolt ran out of bodies while building a ragdoll.");
        return body;
    }

    /// <summary>v0.3.1 (v031-melee, plan 07 D.2): the joint of body <paramref name="def"/> to its parent, the bake's and the live ragdolls' alike, from the joints' world turns and places
    /// (<paramref name="q0"/>, <paramref name="p0"/>) of the pose it is made in; the hinges' anatomical axes from the rest pose. Not yet added to the system.</summary>
    /// v0.3.2 (v032-ragdoll): a bug's rig gives <paramref name="twistAxis"/> where a body has no tip joint (the abdomen's end), and <paramref name="hingeAxis"/>, the way its knee or elbow
    /// bends, so no man's number decides a bug's joint. Null for the men and the bake: as before.
    /// v0.3.7 (F16): <paramref name="frame"/>, a man's swing joint's anatomical frame in the live world (Ragdoll.Frames; built in the bind pose, model space +X ahead): the parent's
    /// twist axis is tilted to the middle of the joint's real range and the child's keeps its bone's way, so each body has its own axes, and the cone is an ellipse (Flex ahead and
    /// back, Side to the sides). Null (the bake, the bugs): one axis for both, a round cone, as before.
    internal static J.TwoBodyConstraint BuildJoint(Ragdoll.BodyDef def, int parentBone, int bone, Vector3[] p0, Quaternion[] q0, Quaternion[] restQ, Vector3[] restP, int tipBone, J.Body parent, J.Body child, J.MotorSettings? motor, List<IDisposable> keep, out float hingeStart, Vector3? twistAxis = null, Vector3? hingeAxis = null, Ragdoll.Anatomy? frame = null)
    {
        hingeStart = 0;
        var pivot = V(p0[bone]);
        var twist = twistAxis is { } given ? Vector3.Normalize(given) : Vector3.Normalize(p0[tipBone] - p0[bone]);
        if (motor is { } mk) keep.Add(mk);
        if (def.Joint == Ragdoll.JointKind.SwingTwist)
        {
            var plane = Perpendicular(twist);
            Vector3 twist1 = twist, plane1 = plane, plane2 = plane; float flex = def.Cone, side = def.Cone;
            if (frame is { } a)
            {
                // The flex axis: across the bone, so turning about it swings the bone forward (+X). The middle: the bone turned Ahead forward, then Out toward its own side.
                var across = Vector3.Cross(twist, Vector3.UnitX); across = across.LengthSquared() > 1e-6f ? Vector3.Normalize(across) : Perpendicular(twist);
                var middle = Vector3.Normalize(Vector3.Transform(twist, Quaternion.CreateFromAxisAngle(across, Rad(a.Ahead))));
                var outward = MathF.Sign(p0[bone].Z - p0[parentBone].Z);
                if (a.Out != 0 && outward != 0)
                {
                    var normal = Vector3.Normalize(Vector3.Cross(middle, across)); var turned = Vector3.Transform(middle, Quaternion.CreateFromAxisAngle(normal, Rad(a.Out)));
                    if ((turned.Z - middle.Z) * outward < 0) turned = Vector3.Transform(middle, Quaternion.CreateFromAxisAngle(normal, -Rad(a.Out)));
                    middle = Vector3.Normalize(turned);
                }
                // The parent's frame is the middle; the child's is his bone as it is now, carried back by the same turn, so at rest he sits that far from the middle with no twist.
                twist1 = middle; plane1 = Vector3.Normalize(across - middle * Vector3.Dot(across, middle)); plane2 = Vector3.Normalize(Vector3.Transform(plane1, Quaternion.Conjugate(FromTo(twist, middle))));
                flex = a.Flex; side = a.Side;
            }
            using var s = J.SwingTwistConstraintSettings.Create();
            s.SetSpace(J.ConstraintSpace.WorldSpace);
            s.SetPosition1(pivot);
            s.SetPosition2(pivot);
            s.SetTwistAxis1(V(twist1));
            s.SetTwistAxis2(V(twist));
            s.SetPlaneAxis1(V(plane1));
            s.SetPlaneAxis2(V(plane2));
            s.SetNormalHalfConeAngle(Rad(side)); // Jolt: the swing about the normal axis (twist x plane): to the sides
            s.SetPlaneHalfConeAngle(Rad(flex));  // the swing about the plane axis (the flex axis): ahead and back
            s.SetTwistMinAngle(-Rad(def.Twist));
            s.SetTwistMaxAngle(Rad(def.Twist));
            s.SetMaxFrictionTorque(def.Friction);
            if (motor is { } ms) { s.SetSwingMotorSettings(ms); s.SetTwistMotorSettings(ms); }
            return s.Create(parent, child);
        }
        var u = Vector3.Normalize(p0[bone] - p0[parentBone]);
        var anatomical = hingeAxis is { } bends ? Vector3.Normalize(bends) : HingeAxis(def.Joint, parentBone, bone, restQ, restP, q0[parentBone]);
        var flexion = Flexion(u, twist, anatomical);
        var axis = flexion > Rad(15f) ? Vector3.Normalize(Vector3.Cross(u, twist)) : Vector3.Normalize(anatomical - u * Vector3.Dot(anatomical, u));
        var n1 = Vector3.Normalize(u - axis * Vector3.Dot(u, axis));
        var n2 = Vector3.Normalize(twist - axis * Vector3.Dot(twist, axis));
        var start0 = MathF.Atan2(Vector3.Dot(Vector3.Cross(n1, n2), axis), Vector3.Dot(n1, n2));
        var low = MathF.Min(-Rad(2f), start0 - 0.01f);
        var high = MathF.Max(Rad(140f), start0 + 0.01f);
        using var h = J.HingeConstraintSettings.Create();
        h.SetSpace(J.ConstraintSpace.WorldSpace);
        h.SetPoint1(pivot);
        h.SetPoint2(pivot);
        h.SetHingeAxis1(V(axis * HingeSign));
        h.SetHingeAxis2(V(axis * HingeSign));
        h.SetNormalAxis1(V(n1));
        h.SetNormalAxis2(V(n2));
        h.SetLimitsMin(low);
        h.SetLimitsMax(high);
        h.SetMaxFrictionTorque(def.Friction);
        if (motor is { } mh) h.SetMotorSettings(mh);
        hingeStart = start0;
        return h.Create(parent, child);
    }

    /// <summary>v0.1.2 (kills W3): a joint motor for his last effort, stronger in the trunk and legs than the arms (N m).</summary>
    internal static J.MotorSettings Motor(string bone)
    {
        var ms = J.MotorSettings.Create(4f, 0.9f); var limit = bone switch { "Spine" or "Spine2" => 140f, "LeftUpLeg" or "RightUpLeg" or "LeftLeg" or "RightLeg" => 160f, "Neck" => 40f, _ => 70f };
        ms.SetTorqueLimit(limit); return ms;
    }

    /// <summary>v0.1.2 (kills W3, B7 2.5 B): a kill move carried out on the ragdoll while it bakes. Pins: a kinematic point that follows the bug's socket, joined to his body when the grip
    /// closes (where he is then, so he is dragged, not snapped) and let go when it opens. Tears: the joint to the parent goes at its age; the limb, if rigid, is written held to its parent
    /// as at the tear. His last effort: motors on every joint toward the pose he had when taken, until Effort, then slack.</summary>
    private sealed class Holding
    {
        private readonly RagdollHold _hold; private readonly Ragdoll.BodyDef[] _defs; private readonly J.BodyInterface _bodies; private readonly J.PhysicsSystem _system; private readonly J.Body[] _created;
        private readonly J.TwoBodyConstraint?[] _joint; private readonly float[] _hinge; private readonly List<J.Constraint> _constraints;
        private readonly uint[] _pinBody; private readonly J.TwoBodyConstraint?[] _pinJoint; private readonly bool[] _torn; private readonly int[] _tornFrame; private bool _slack;

        public Holding(RagdollHold hold, Ragdoll.BodyDef[] defs, J.BodyInterface bodies, J.PhysicsSystem system, J.Body[] created, J.TwoBodyConstraint?[] joint, float[] hinge, List<uint> ids, List<IDisposable> keep, List<J.Constraint> constraints)
        {
            _hold = hold; _defs = defs; _bodies = bodies; _system = system; _created = created; _joint = joint; _hinge = hinge; _constraints = constraints;
            _pinBody = new uint[hold.Pins.Count]; _pinJoint = new J.TwoBodyConstraint?[hold.Pins.Count]; _torn = new bool[hold.Tears.Count]; _tornFrame = new int[defs.Length]; Array.Fill(_tornFrame, -1);
            for (var i = 0; i < hold.Pins.Count; i++)
            {
                var sphere = J.SphereShapeSettings.Create(0.03f); keep.Add(sphere);
                using var settings = J.BodyCreationSettings.Create(sphere, V(hold.Pins[i].At(0)), JQuat.Identity, J.MotionType.Kinematic, PinLayer);
                var body = bodies.CreateBody(settings); if (body.IsNull()) throw new InvalidOperationException("Jolt ran out of bodies for a kill move's pin.");
                _pinBody[i] = body.GetID(); ids.Add(_pinBody[i]); bodies.AddBody(_pinBody[i], J.Activation.Activate); _pinBodies.Add(body);
            }
            if (hold.Effort > 0)
                for (var b = 0; b < defs.Length; b++)
                {
                    if (joint[b] is not { } c) continue;
                    if (defs[b].Joint == Ragdoll.JointKind.SwingTwist) { var st = ((J.Constraint)c).AsSwingTwistConstraint(); st.SetSwingMotorState(J.MotorState.Position); st.SetTwistMotorState(J.MotorState.Position); st.SetTargetOrientationCS(JQuat.Identity); }
                    else if (defs[b].Joint is Ragdoll.JointKind.Elbow or Ragdoll.JointKind.Knee) { var h = ((J.Constraint)c).AsHingeConstraint(); h.SetMotorState(J.MotorState.Position); h.SetTargetAngle(hinge[b]); }
                }
        }
        private readonly List<J.Body> _pinBodies = [];

        private int Body(string bone) { for (var b = 0; b < _defs.Length; b++) if (_defs[b].Bone == bone) return b; throw new ArgumentException($"no ragdoll body on the bone {bone}"); }

        /// <summary>Before the step that ends at <paramref name="age"/>: the pins move, grips close and open, joints tear, his effort ends.</summary>
        public void Step(float age, float was)
        {
            for (var i = 0; i < _pinBody.Length; i++)
            {
                var pin = _hold.Pins[i]; _bodies.MoveKinematic(_pinBody[i], V(pin.At(age)), JQuat.Identity, 1f / Rate);
                if (_pinJoint[i] is null && was >= pin.From && was < pin.Until)
                {
                    var b = Body(pin.Bone); _bodies.GetPositionAndRotation(_created[b].GetID(), out var at, out _);
                    using var s = J.PointConstraintSettings.Create(); s.SetSpace(J.ConstraintSpace.WorldSpace); s.SetPoint1(at); s.SetPoint2(at);
                    var c = s.Create(_pinBodies[i], _created[b]); _system.AddConstraint(c); _constraints.Add(c); _pinJoint[i] = c;
                }
                if (_pinJoint[i] is { } joined && was >= pin.Until) joined.SetEnabled(false);
            }
            for (var i = 0; i < _torn.Length; i++)
            {
                if (_torn[i] || was < _hold.Tears[i].At) continue; _torn[i] = true; var b = Body(_hold.Tears[i].Bone); _joint[b]?.SetEnabled(false);
                if (_hold.Tears[i].Rigid) Mark(b);
            }
            if (!_slack && was >= _hold.Effort && _hold.Effort > 0)
            {
                _slack = true;
                for (var b = 0; b < _defs.Length; b++)
                {
                    if (_joint[b] is not { } c) continue;
                    if (_defs[b].Joint == Ragdoll.JointKind.SwingTwist) { var st = ((J.Constraint)c).AsSwingTwistConstraint(); st.SetSwingMotorState(J.MotorState.Off); st.SetTwistMotorState(J.MotorState.Off); }
                    else if (_defs[b].Joint is Ragdoll.JointKind.Elbow or Ragdoll.JointKind.Knee) ((J.Constraint)c).AsHingeConstraint().SetMotorState(J.MotorState.Off);
                }
            }
        }

        private int _frame;
        /// <summary>A body and everything below it, torn at the coming frame (written rigid from there).</summary>
        private void Mark(int b) { if (_tornFrame[b] < 0) _tornFrame[b] = _frame + 1; for (var c = 0; c < _defs.Length; c++) if (_defs[c].Parent == b) Mark(c); }

        public void Record(int frame, List<Vector3> positions, List<Quaternion> rotations, int count) => _frame = frame;

        /// <summary>Each rigid torn limb, from its tear on, held to its parent as it was at the tear.</summary>
        public void Rigid(List<Vector3> positions, List<Quaternion> rotations, int count)
        {
            var frames = positions.Count / count;
            for (var b = 0; b < count; b++)
            {
                var t = _tornFrame[b]; var p = _defs[b].Parent; if (t < 0 || p < 0 || t >= frames) continue;
                // The parent it is held to: the first one above it that wasn't torn with it.
                while (p >= 0 && _tornFrame[p] >= 0 && _tornFrame[p] <= t) p = _defs[p].Parent; if (p < 0) continue;
                var inv = Quaternion.Conjugate(rotations[t * count + p]); var rel = Quaternion.Normalize(inv * rotations[t * count + b]); var off = Vector3.Transform(positions[t * count + b] - positions[t * count + p], inv);
                for (var f = t; f < frames; f++) { var pr = rotations[f * count + p]; rotations[f * count + b] = Quaternion.Normalize(pr * rel); positions[f * count + b] = positions[f * count + p] + Vector3.Transform(off, pr); }
            }
        }
    }

    /// <summary>How much of the push a body takes: a blast at ground level throws the legs and pelvis hardest.</summary>
    private static float Weight(string bone) => bone switch
    {
        "Hips" or "LeftUpLeg" or "RightUpLeg" or "LeftLeg" or "RightLeg" => 1f,
        "Spine" => 0.95f,
        "Spine2" => 0.9f,
        "Neck" => 0.85f,
        _ => 0.9f,
    };

    /// <summary>The way a hinge bends, from the rest pose (knees: shin toward the back, elbows: forearm toward the front),
    /// carried on the parent bone into the start pose.</summary>
    private static Vector3 HingeAxis(Ragdoll.JointKind kind, int parentBone, int bone, Quaternion[] restQ, Vector3[] restP, Quaternion parentNow)
    {
        var u = Vector3.Normalize(restP[bone] - restP[parentBone]);
        var bend = kind == Ragdoll.JointKind.Knee ? -Vector3.UnitX : Vector3.UnitX;
        var axis = Vector3.Cross(u, bend);
        axis = axis.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(axis);
        var local = Vector3.Transform(axis, Quaternion.Conjugate(restQ[parentBone]));
        return Vector3.Transform(local, parentNow);
    }

    /// <summary>Signed bend from <paramref name="upper"/> to <paramref name="lower"/> about <paramref name="axis"/> (radians; + = the right way).</summary>
    public static float Flexion(Vector3 upper, Vector3 lower, Vector3 axis) =>
        MathF.Atan2(Vector3.Dot(Vector3.Cross(upper, lower), axis), Vector3.Dot(upper, lower));

    /// <summary>The anatomical hinge axis of a knee or elbow in a pose (checks use it too).</summary>
    public static Vector3 AnatomicalAxis(Skeleton skeleton, Ragdoll.JointKind kind, int parentBone, int bone, Quaternion parentNow)
    {
        var restQ = new Quaternion[skeleton.Names.Length];
        var restP = new Vector3[skeleton.Names.Length];
        Ragdoll.WorldJoints(skeleton, skeleton.RestPose(), restQ, restP);
        return HingeAxis(kind, parentBone, bone, restQ, restP, parentNow);
    }

    private static Vector3 Angular(Quaternion from, Quaternion to, float dt)
    {
        var delta = Quaternion.Normalize(to * Quaternion.Conjugate(from));
        if (delta.W < 0f)
            delta = Quaternion.Negate(delta);
        var s = MathF.Sqrt(MathF.Max(0f, 1f - delta.W * delta.W));
        if (s < 1e-5f)
            return Vector3.Zero;
        var angle = 2f * MathF.Acos(Math.Clamp(delta.W, -1f, 1f));
        return new Vector3(delta.X, delta.Y, delta.Z) / s * (angle / dt);
    }

    private static bool Overlap(Ragdoll.Capsule[] a, Ragdoll.Capsule[] b, float margin)
    {
        foreach (var x in a)
            foreach (var y in b)
                if (SegmentDistance(x.A, x.B, y.A, y.B) < x.Radius + y.Radius + margin)
                    return true;
        return false;
    }

    /// <summary>Closest distance between segments p1-q1 and p2-q2.</summary>
    internal static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        var d1 = q1 - p1;
        var d2 = q2 - p2;
        var r = p1 - p2;
        var a = Vector3.Dot(d1, d1);
        var e = Vector3.Dot(d2, d2);
        var f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-8f && e <= 1e-8f)
            return r.Length();
        if (a <= 1e-8f)
        {
            s = 0f;
            t = Math.Clamp(f / e, 0f, 1f);
        }
        else
        {
            var c = Vector3.Dot(d1, r);
            if (e <= 1e-8f)
            {
                t = 0f;
                s = Math.Clamp(-c / a, 0f, 1f);
            }
            else
            {
                var b = Vector3.Dot(d1, d2);
                var denom = a * e - b * b;
                s = denom > 1e-8f ? Math.Clamp((b * f - c * e) / denom, 0f, 1f) : 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Math.Clamp(-c / a, 0f, 1f);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Math.Clamp((b - c) / a, 0f, 1f);
                }
            }
        }
        return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
    }

    private static Vector3 Perpendicular(Vector3 v)
    {
        var other = MathF.Abs(v.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
        return Vector3.Normalize(Vector3.Cross(v, other));
    }

    private static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        var dot = Vector3.Dot(from, to);
        if (dot < -0.99999f)
            return Quaternion.CreateFromAxisAngle(Perpendicular(from), MathF.PI);
        var axis = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(axis.X, axis.Y, axis.Z, 1f + dot));
    }

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
    private static JVec V(Vector3 v) => new(v.X, v.Y, v.Z);
    private static JQuat Q(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
}

/// <summary>Jolt's one-time start-up (allocator, factory, types), with a readable error when jolt.dll is missing.</summary>
internal static class JoltRuntime
{
    private static readonly Lock Gate = new();
    private static bool _ready;

    public static void Ensure()
    {
        lock (Gate)
        {
            if (_ready)
                return;
            try
            {
                J.Jolt.RegisterDefaultAllocator();
                J.Factory.Instance = J.Factory.Create();
                J.Jolt.RegisterTypes();
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException
                                          or TypeInitializationException)
            {
                throw new RagdollUnavailableException(
                    "Ragdolls need the Jolt physics library (jolt.dll from the Ahwoo.Brutal.Jolt.Native 2026.10.4 package) " +
                    $"next to Dirtside.exe, and it could not be loaded ({e.GetBaseException().Message}). Rebuild with " +
                    "'dotnet build' so the package is restored and copied.", e);
            }
            _ready = true; // never unregistered: the process keeps Jolt for its whole life
        }
    }
}

/// <summary>
/// Build 4 (item 6, plan O step 10): the "thrown" falls of a man flung by a blast, baked ONCE, offline, on the CPU, with <see cref="RagdollBake.Run"/>
/// (tools/thrownbake), and shipped as ordinary clips (assets/anim/thrown_&lt;way&gt;.wlanim). The game plays them like any death clip: no physics at run time,
/// no live ragdolls. The rules carry the body along its arc (BodyView.Lift), so the clips are taken in place: the hips never move sideways and never rise
/// above where they started; only the limbs flail and the body comes down. The crowd picks one by the way the body flies against the way it faced.
/// </summary>
public static class ThrownClips
{
    /// <summary>Stored rate of the clips (as every shipped clip) and the longest a clip runs (s); a fall that has come to rest ends sooner.</summary>
    public const float Fps = 30f, MostSeconds = 3f;

    /// <summary>The ways a man is thrown, in his own frame (+X ahead, +Y up, -Z his left), and the push the bake gives (m/s).</summary>
    public static readonly (string Name, Vector3 Push)[] Ways =
    [
        ("thrown_back", new(-5.5f, 1.6f, 0.4f)), ("thrown_forward", new(5.5f, 1.4f, -0.4f)), ("thrown_left", new(0.4f, 1.6f, -5.5f)),
        ("thrown_right", new(-0.4f, 1.6f, 5.5f)), ("thrown_spin", new(-3.5f, 3.8f, 3.5f)), ("thrown_skid", new(-6.5f, 0.3f, 0.8f)),
        // v0.3.1 (v031-melee, plan 07 D.3): a big bug's charge flings him aside (two speeds, rising 30-40 degrees), a man under its feet is stamped flat, a man thrown off a truck going
        // over comes off sideways and down (forward or back as he sat, two speeds). The fallback past the live ragdolls' budget.
        ("thrown_charge_left", new(1.2f, 3.6f, -5.0f)), ("thrown_charge_right", new(1.2f, 3.6f, 5.0f)), ("thrown_charge_left_hard", new(1.6f, 5.2f, -7.0f)), ("thrown_charge_right_hard", new(1.6f, 5.2f, 7.0f)),
        ("thrown_under", new(0.8f, -2.5f, 0.3f)), ("thrown_tip_forward", new(2.6f, -0.6f, 0.4f)), ("thrown_tip_back", new(-2.6f, -0.6f, -0.4f)), ("thrown_tip_forward_hard", new(4.8f, -0.4f, 0.6f)), ("thrown_tip_back_hard", new(-4.8f, -0.4f, -0.6f)),
    ];

    /// <summary>The clip names, in <see cref="Ways"/> order.</summary>
    public static readonly string[] Names = [.. Ways.Select(w => w.Name)];

    /// <summary>Bakes one way from <paramref name="stand"/> (a clip he stands in, sampled at <paramref name="at"/> s). The ground is flat under his lowest
    /// joint. Root sideways travel taken out, root never above its start.</summary>
    public static AnimClip Bake(Skeleton skeleton, AnimClip stand, float at, int way, int seed = 1)
    {
        var n = skeleton.Names.Length; const float dt = 1f / 30f;
        var start = new Pose(n); var previous = new Pose(n); Pose.Sample(stand, at, start); Pose.Sample(stand, at - dt, previous);
        var q = new Quaternion[n]; var p = new Vector3[n]; Ragdoll.WorldJoints(skeleton, start, q, p); var floor = float.MaxValue; foreach (var v in p) floor = MathF.Min(floor, v.Y); floor -= 0.04f;
        var fall = RagdollBake.Run(skeleton, start, previous, dt, Ways[way].Push, (_, _) => floor, seed);
        var frames = Math.Clamp((int)MathF.Ceiling(MathF.Min(fall.Length, MostSeconds) * Fps) + 1, 2, AnimClip.MaxFrames);
        var root = new Vector3[frames]; var local = new Quaternion[frames * n]; var pose = new Pose(n); var first = Vector3.Zero;
        for (var f = 0; f < frames; f++)
        {
            fall.Sample(f / Fps, pose); var r = pose.Root; if (f == 0) first = r;
            root[f] = new Vector3(first.X, MathF.Min(r.Y, first.Y), first.Z); for (var k = 0; k < n; k++) local[f * n + k] = Quaternion.Normalize(pose.Local[k]);
        }
        return new AnimClip(Ways[way].Name, Fps, false, frames, (string[])skeleton.Names.Clone(), root, local) { Parents = (int[])skeleton.Parents.Clone() };
    }

    /// <summary>Writes a clip as a .wlanim (the layout <see cref="AnimClip.Load"/> reads).</summary>
    public static void Write(AnimClip clip, string path)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write("WLAN"u8); w.Write(AnimClip.Version); w.Write((uint)clip.Bones.Length); w.Write((uint)clip.FrameCount); w.Write(clip.Fps); w.Write(clip.Loops ? 1u : 0u);
        for (var b = 0; b < clip.Bones.Length; b++) { var name = System.Text.Encoding.UTF8.GetBytes(clip.Bones[b]); w.Write((byte)name.Length); w.Write(name); w.Write(clip.Parents.Length > b ? clip.Parents[b] : b - 1); }
        for (var f = 0; f < clip.FrameCount; f++)
        {
            var r = clip.Root[f]; w.Write(r.X); w.Write(r.Y); w.Write(r.Z);
            for (var b = 0; b < clip.Bones.Length; b++) { var q = clip.Local[f * clip.Bones.Length + b]; w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W); }
        }
    }
}
