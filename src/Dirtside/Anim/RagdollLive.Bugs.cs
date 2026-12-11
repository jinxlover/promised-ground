using System.Numerics;
using J = Brutal.JoltApi;
using JQuat = Brutal.Numerics.floatQuat;
using JVec = Brutal.Numerics.float3;

namespace Dirtside.Anim;

/// <summary>
/// v0.3.2 (v032-ragdoll, G17; plan E:/Dirtside-data/v032-prep/plan-v032-ragdoll.md section 3): dead bugs near the camera as live ragdolls, in the men's world (they meet the men, the
/// vehicles, the buildings and each other). The rules decide every outcome (who dies, how far a blast throws the body, where it lands, which limb the next shell tears off); this
/// only animates it with real physics, and nothing goes back into the rules or online.
/// - Each bug model has a pool of slots (RagdollRig, fitted to its mesh: BugRagdoll), made once with the world at ragdoll.bugSizeBands sizes spread over the drawn bugs' sizes, kept out
///   of the world until used. A slot has its own ground patch (ragdoll.bugPatch times the model's reach, never finer than ragdoll.patchSpacing).
/// - A start places the bodies on the bug's drawn pose, moving as its death and the rules' throw. Its thorax is pulled to where the rules have it, so it lands where they land it.
/// - The curl: every joint's motor pulls toward the pose its death clip holds (a dead insect's legs fold in under it), its strength a share of each joint's weight moment
///   (ragdoll.bugCurl, more for the burnt: ragdoll.bugCharCurl), as quickly as ragdoll.bugCurlHz. It holds until the bug is frozen.
/// - A limb or the head torn off (before or while it flies) takes its bodies out; the crowd hands the part to the gore where its ragdoll had it.
/// - Settled, the crowd freezes it into a still and its bodies rest in the world as still obstacles (<see cref="RestBug"/>), so the dead pile up, until the slot is taken again.
/// </summary>
public sealed partial class RagdollLive
{
    private sealed class BugSlot(RagdollRig rig, int pool, int band, float size, int bones)
    {
        public readonly RagdollRig Rig = rig; public readonly int Pool = pool, Band = band; public readonly float Size = size;
        public readonly uint[] Id = new uint[rig.Defs.Length]; public readonly J.TwoBodyConstraint?[] Joint = new J.TwoBodyConstraint?[rig.Defs.Length]; public readonly bool[] Gone = new bool[rig.Defs.Length];
        /// <summary>By body: the curl's torque at strength 1 (its joint's weight moment at this size, N m).</summary>
        public readonly float[] Torque = new float[rig.Defs.Length];
        public Patch Ground = null!; public bool Used, Resting, Spring = true; public float Age, Calm, TargetLift; public Vector3 Target;
        public readonly Quaternion[] StartLocal = new Quaternion[bones], Q = new Quaternion[bones]; public readonly Vector3[] P = new Vector3[bones];
        /// <summary>By body: its shapes in its own frame (this slot's band), to find its top as it lies.</summary>
        public (Vector3 A, Vector3 E, float R)[][] Caps = [];
        /// <summary>Resting: by body, where it lay and how it was turned when frozen, and the height of its top then; how far it has sunk with its still (0..1); the box its bodies'
        /// places lie in (min x, min z, max x, max z), for the ground's changes.</summary>
        public readonly Vector3[] RestAt = new Vector3[rig.Defs.Length]; public readonly Quaternion[] RestTurn = new Quaternion[rig.Defs.Length]; public readonly float[] RestTop = new float[rig.Defs.Length];
        public float Sank; public Vector4 RestBox;
        /// <summary>v0.3.7 (F24): where the pull wanted its thorax last frame and how fast that place moves (the rules' own speed). v0.3.7 (F25): resting, the ground under each body then.</summary>
        public Vector3 WantWas, WantSpeed; public bool WantSeen; public readonly float[] RestGround = new float[rig.Defs.Length];
    }

    private BugSlot[] _bugSlots = []; private (int First, int Count)[] _bugPools = [];

    /// <summary>Bug slots there are, all pools.</summary>
    public int BugMost => _bugSlots.Length;
    /// <summary>Bug slots falling now (not resting).</summary>
    public int BugInUse { get; private set; }
    /// <summary>The bug slots of pool <paramref name="pool"/> (in the order the pools were given).</summary>
    public (int First, int Count) BugPool(int pool) => (uint)pool < (uint)_bugPools.Length ? _bugPools[pool] : (0, 0);
    public int BugPools => _bugPools.Length;
    public bool BugUsed(int r) => (uint)r < (uint)_bugSlots.Length && _bugSlots[r].Used;
    /// <summary>Its frozen bug lies in the world as a still obstacle.</summary>
    public bool BugResting(int r) => (uint)r < (uint)_bugSlots.Length && _bugSlots[r].Resting;
    public float BugAge(int r) => (uint)r < (uint)_bugSlots.Length ? _bugSlots[r].Age : 0;
    /// <summary>The size its bodies were built at (its band).</summary>
    public float BugSize(int r) => (uint)r < (uint)_bugSlots.Length ? _bugSlots[r].Size : 1;
    public int BugBand(int r) => (uint)r < (uint)_bugSlots.Length ? _bugSlots[r].Band : 0;
    public RagdollRig? BugRig(int r) => (uint)r < (uint)_bugSlots.Length ? _bugSlots[r].Rig : null;
    /// <summary>Settled: every body slower than ragdoll.settle for ragdoll.settleFor, or live ragdoll.longest seconds.</summary>
    public bool BugSettled(int r) => (uint)r < (uint)_bugSlots.Length && _bugSlots[r].Used && (_bugSlots[r].Calm >= _n.SettleFor || _bugSlots[r].Age >= _n.Longest);

    /// <summary>The bugs' slots, after the men's: per pool, its slots spread over the rig's bands (slot j at band j mod bands). Collision groups after the men's slots'.</summary>
    private void MakeBugs(IReadOnlyList<(RagdollRig Rig, int Slots)> bugs, int menSlots)
    {
        var all = new List<BugSlot>(); var pools = new (int, int)[bugs.Count]; var hz = Math.Clamp(_n.BugCurlHz, 0.5f, 20f); var curl = MathF.Max(0, _n.BugCurl);
        for (var pool = 0; pool < bugs.Count; pool++)
        {
            var (rig, count) = bugs[pool]; count = Math.Max(0, count); pools[pool] = (all.Count, count); if (count == 0) continue;
            var defs = rig.Defs; var bodies = defs.Length; var bones = rig.Skeleton.Names.Length; var bands = rig.Bands.Length > 0 ? rig.Bands : [1f];
            var samples = rig.Big ? Math.Clamp(_n.BugPatchBig, 8, 128) & ~1 : _patchN; // v0.3.7 (F34): a big bug's ground is finer (ragdoll.bugPatchBig samples a side), so it lies in trenches and craters
            // The pairs that never touch: parent and child, and shapes that touch at rest (the same test as the men's).
            var filter = J.GroupFilterTable.Create((uint)bodies); _keep.Add(filter);
            for (var a = 0; a < bodies; a++) for (var b = a + 1; b < bodies; b++) if (defs[a].Parent == b || defs[b].Parent == a || Touching(rig.Shapes[a], rig.Shapes[b])) filter.DisableCollision((uint)a, (uint)b);
            // Each band's shapes and rest places (lengths times its size), and its ground's spacing.
            var shapes = new Ragdoll.Capsule[bands.Length][][]; var restP = new Vector3[bands.Length][]; var spacing = new float[bands.Length]; var caps = new (Vector3, Vector3, float)[bands.Length][][];
            for (var k = 0; k < bands.Length; k++)
            {
                var size = bands[k]; shapes[k] = [.. rig.Shapes.Select(list => list.Select(c => new Ragdoll.Capsule(c.A * size, c.B * size, c.Radius * size)).ToArray())]; restP[k] = [.. rig.RestP.Select(p => p * size)];
                // Each body's shapes in its own frame, as RagdollBake.BuildBody places them (the body's place is its bone's rest place, its turn the bone's).
                caps[k] = new (Vector3, Vector3, float)[bodies][];
                for (var b = 0; b < bodies; b++) { var bone = rig.BodyBone[b]; var inv = Quaternion.Conjugate(rig.RestQ[bone]); caps[k][b] = [.. shapes[k][b].Select(c => (Vector3.Transform(c.A - restP[k][bone], inv), Vector3.Transform(c.B - restP[k][bone], inv), c.Radius))]; }
                spacing[k] = Math.Clamp(MathF.Max(_spacing, Math.Clamp(_n.BugPatch, 1f, 4f) * 2 * rig.Reach * size / MathF.Max(1, samples - 1)), 0.05f, 1f);
            }
            for (var j = 0; j < count; j++)
            {
                var band = j % bands.Length; var size = bands[band]; var slot = new BugSlot(rig, pool, band, size, bones) { Caps = caps[band] }; var group = (uint)(menSlots + all.Count); var weight = size * size * size * size; // a weight moment goes as the size's fourth power
                var created = new J.Body[bodies];
                for (var b = 0; b < bodies; b++)
                {
                    var bone = rig.BodyBone[b]; var body = RagdollBake.BuildBody(_bodies, shapes[band][b], restP[band][bone], rig.RestQ[bone], filter, (uint)b, group, Vector3.Zero, Vector3.Zero, _keep, RagdollBake.MovingLayer, rig.Density[b]);
                    created[b] = body; slot.Id[b] = body.GetID(); _ids.Add(slot.Id[b]); slot.Gone[b] = true; slot.Torque[b] = rig.Moment[b] * weight;
                }
                for (var b = 0; b < bodies; b++)
                {
                    var def = defs[b]; if (def.Parent < 0) continue;
                    var motor = J.MotorSettings.Create(hz, 1f); motor.SetTorqueLimit(curl * slot.Torque[b]); // the curl's pull (set again at each start)
                    var made = def with { Friction = def.Friction * slot.Torque[b] }; // the table's friction is a share of the joint's weight moment
                    var c = RagdollBake.BuildJoint(made, rig.BodyBone[def.Parent], rig.BodyBone[b], restP[band], rig.RestQ, rig.RestQ, restP[band], rig.BodyBone[b], created[def.Parent], created[b], motor, _keep, out _,
                        rig.Twist[b], rig.Hinge[b].LengthSquared() > 0.5f ? rig.Hinge[b] : null);
                    c.SetEnabled(false); _system.AddConstraint(c); _constraints.Add(c); slot.Joint[b] = c;
                }
                slot.Ground = MakePatch(spacing[band], samples); all.Add(slot);
            }
        }
        _bugSlots = [.. all]; _bugPools = pools;
    }

    /// <summary>Starts bug slot <paramref name="r"/> on a dead bug drawn in pose <paramref name="start"/> (and <paramref name="previous"/>, <paramref name="dt"/> before), its model frame
    /// at <paramref name="at"/> turned <paramref name="turn"/> (the world's; drawn at the slot's size), moving as that motion plus <paramref name="push"/> (m/s). Its ground is filled
    /// before the next step. A resting slot's bodies leave first.</summary>
    public void StartBug(int r, Pose start, Pose previous, float dt, Vector3 at, Quaternion turn, Vector3 push)
    {
        if ((uint)r >= (uint)_bugSlots.Length || _disposed) return; var s = _bugSlots[r]; ReleaseBug(r); var rig = s.Rig; var size = s.Size; dt = MathF.Max(1e-3f, dt);
        Ragdoll.WorldJoints(rig.Skeleton, start, _q, _p); Ragdoll.WorldJoints(rig.Skeleton, previous, _qp, _pp); turn = Quaternion.Normalize(turn);
        Array.Copy(start.Local, s.StartLocal, Math.Min(start.Local.Length, s.StartLocal.Length));
        if (!float.IsFinite(push.X + push.Y + push.Z)) push = Vector3.Zero;
        for (var b = 0; b < s.Id.Length; b++)
        {
            var bone = rig.BodyBone[b]; var p = at + Vector3.Transform(_p[bone] * size, turn); var was = at + Vector3.Transform(_pp[bone] * size, turn); var q = Quaternion.Normalize(turn * _q[bone]);
            var v = (p - was) / dt + push; if (!float.IsFinite(v.X + v.Y + v.Z) || v.LengthSquared() > 900) v = push;
            _bodies.SetPositionAndRotation(s.Id[b], V(p), Q(q), J.Activation.DontActivate); s.Gone[b] = false;
            _bodies.AddBody(s.Id[b], J.Activation.Activate); _bodies.SetLinearVelocity(s.Id[b], V(v)); _bodies.SetAngularVelocity(s.Id[b], default);
        }
        for (var b = 0; b < s.Joint.Length; b++) s.Joint[b]?.SetEnabled(true);
        s.Used = true; s.Age = 0; s.Calm = 0; s.Spring = true; s.Target = at; s.TargetLift = 0; s.WantSeen = false; BugInUse++; Park(s.Ground);
    }

    /// <summary>The death curl: every joint's motor pulls toward the turn it has in <paramref name="target"/> (the pose its death clip holds), up to <paramref name="strength"/> times its
    /// weight moment, as quickly as ragdoll.bugCurlHz. Bodies are built in their bones' frames, so a body's turn is its bone's: the target is the parent bone's turn to the child's.</summary>
    public void CurlBug(int r, Pose target, float strength)
    {
        if ((uint)r >= (uint)_bugSlots.Length || !_bugSlots[r].Used) return; var s = _bugSlots[r]; var rig = s.Rig; var hz = Math.Clamp(_n.BugCurlHz, 0.5f, 20f); strength = MathF.Max(0, strength);
        Ragdoll.WorldJoints(rig.Skeleton, target, _q, _p);
        for (var b = 0; b < s.Joint.Length; b++)
        {
            if (s.Joint[b] is not { } c || s.Gone[b]) continue; var def = rig.Defs[b]; var to = Quaternion.Normalize(Quaternion.Conjugate(_q[rig.BodyBone[def.Parent]]) * _q[rig.BodyBone[b]]);
            if (!float.IsFinite(to.X + to.Y + to.Z + to.W)) continue; var torque = strength * s.Torque[b];
            if (def.Joint == Ragdoll.JointKind.SwingTwist)
            {
                var st = ((J.Constraint)c).AsSwingTwistConstraint(); Tune(st.GetSwingMotorSettings(), hz, torque); Tune(st.GetTwistMotorSettings(), hz, torque);
                var state = torque > 0 ? J.MotorState.Position : J.MotorState.Off; st.SetSwingMotorState(state); st.SetTwistMotorState(state); if (torque > 0) st.SetTargetOrientationBS(Q(to));
            }
            else if (def.Joint is Ragdoll.JointKind.Knee or Ragdoll.JointKind.Elbow)
            {
                var h = ((J.Constraint)c).AsHingeConstraint(); Tune(h.GetMotorSettings(), hz, torque); h.SetMotorState(torque > 0 ? J.MotorState.Position : J.MotorState.Off); if (torque > 0) h.SetTargetOrientationBS(Q(to));
            }
        }
    }

    private static void Tune(J.MotorSettings motor, float hz, float torque) { motor.SetTorqueLimit(torque); motor.GetSpringSettings().SetFrequency(hz); }

    /// <summary>Where the rules have the dead bug now (world: x, z and the ground's height there) and how high it is off it.</summary>
    public void FollowBug(int r, Vector3 rulesAt, float lift)
    {
        if ((uint)r >= (uint)_bugSlots.Length) return; var s = _bugSlots[r]; s.Target = rulesAt; s.TargetLift = lift;
    }

    /// <summary>A rules part the bug has lost (a leg, an arm, the head): the body it goes at and every body hanging from it leave the world. Plates have no body: nothing goes.</summary>
    public void DropBug(int r, int part)
    {
        if ((uint)r >= (uint)_bugSlots.Length || !_bugSlots[r].Used) return; var s = _bugSlots[r]; if ((uint)part >= (uint)s.Rig.PartBody.Length || s.Rig.PartBody[part] is not (>= 0 and var top)) return;
        Span<int> below = stackalloc int[s.Id.Length]; var n = RagdollRig.Below(s.Rig.Defs, top, below); for (var k = 0; k < n; k++) OutBug(s, below[k]);
    }

    /// <summary>The body a rules part goes at in bug slot <paramref name="r"/>'s rig, or -1.</summary>
    public int BugPartBody(int r, int part) => (uint)r < (uint)_bugSlots.Length && (uint)part < (uint)_bugSlots[r].Rig.PartBody.Length ? _bugSlots[r].Rig.PartBody[part] : -1;

    /// <summary>Whether that part's body is still in bug slot <paramref name="r"/>'s world.</summary>
    public bool BugHas(int r, int body) => (uint)r < (uint)_bugSlots.Length && (uint)body < (uint)_bugSlots[r].Gone.Length && _bugSlots[r].Used && !_bugSlots[r].Gone[body];

    private void OutBug(BugSlot s, int b)
    {
        if (s.Gone[b]) return; s.Gone[b] = true; if (_bodies.IsAdded(s.Id[b])) _bodies.RemoveBody(s.Id[b]);
        s.Joint[b]?.SetEnabled(false); for (var c = 0; c < s.Joint.Length; c++) if (s.Rig.Defs[c].Parent == b) s.Joint[c]?.SetEnabled(false);
    }

    /// <summary>How fast body <paramref name="body"/> of bug slot <paramref name="r"/> moves (world m/s).</summary>
    public Vector3 BugVelocity(int r, int body)
    {
        if ((uint)r >= (uint)_bugSlots.Length || (uint)body >= (uint)_bugSlots[r].Id.Length || !_bugSlots[r].Used || _bugSlots[r].Gone[body]) return default;
        var v = _bodies.GetLinearVelocity(_bugSlots[r].Id[body]); return new Vector3(v.X, v.Y, v.Z);
    }

    /// <summary>The bug's pose now (the world's frame: the root is its thorax's place in the world), as the men's: body bones take their bodies' turns, the bones riding them keep their
    /// start pose, translations stay the rest ones (nothing stretches). A body that left (a lost limb) keeps its start turn: the picture hides it. Safe on many threads at once (each
    /// slot has its own scratch).</summary>
    public Pose CurrentBug(int r, Pose into)
    {
        var s = _bugSlots[r]; var rig = s.Rig; var skeleton = rig.Skeleton; var n = skeleton.Names.Length; var bodies = s.Id.Length;
        Span<Quaternion> bq = stackalloc Quaternion[bodies]; Span<Vector3> bp = stackalloc Vector3[bodies];
        for (var b = 0; b < bodies; b++) { _bodies.GetPositionAndRotation(s.Id[b], out var p, out var q); bp[b] = new Vector3(p.X, p.Y, p.Z); bq[b] = Quaternion.Normalize(new Quaternion(q.X, q.Y, q.Z, q.W)); }
        into.Translation = null; var parents = skeleton.Parents; var rest = skeleton.RestLocalTranslation; var wq = s.Q; var wp = s.P;
        for (var k = 0; k < n; k++)
        {
            var b = rig.BodyOf[k]; var p = parents[k];
            if (p < 0) { into.Root = bp[0]; into.Local[k] = bq[0]; wq[k] = bq[0]; wp[k] = bp[0]; continue; }
            into.Local[k] = b < 0 || s.Gone[b] ? s.StartLocal[k] : Quaternion.Normalize(Quaternion.Conjugate(wq[p]) * bq[b]);
            wq[k] = Quaternion.Normalize(wq[p] * into.Local[k]); wp[k] = wp[p] + Vector3.Transform(rest[k], wq[p]);
        }
        return into;
    }

    /// <summary>The bug is frozen into a still: its bodies stay in the world where they lie, still (kinematic), so the next to fall lands on it; the slot is free for taking. Taking it,
    /// or <see cref="ReleaseBug"/>, lets them go.</summary>
    public void RestBug(int r)
    {
        if ((uint)r >= (uint)_bugSlots.Length || !_bugSlots[r].Used) return; var s = _bugSlots[r];
        Slack(s); for (var b = 0; b < s.Joint.Length; b++) s.Joint[b]?.SetEnabled(false); var box = NoBox;
        for (var b = 0; b < s.Id.Length; b++)
        {
            if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) continue; Still(s.Id[b]); _bodies.GetPositionAndRotation(s.Id[b], out var pj, out var qj); var at = new Vector3(pj.X, pj.Y, pj.Z); var turn = new Quaternion(qj.X, qj.Y, qj.Z, qj.W);
            var top = at.Y; foreach (var (a, e, radius) in s.Caps[b]) top = MathF.Max(top, MathF.Max(at.Y + Vector3.Transform(a, turn).Y, at.Y + Vector3.Transform(e, turn).Y) + radius);
            s.RestAt[b] = at; s.RestTurn[b] = turn; s.RestTop[b] = top; Grow(ref box, at.X, at.Z); var g = Ground?.Invoke(at.X, at.Z) ?? 0f; s.RestGround[b] = float.IsFinite(g) ? g : 0f; // v0.3.7 (F25)
        }
        s.RestBox = box; s.Sank = 0; Park(s.Ground); s.Used = false; s.Resting = true; BugInUse--;
    }

    /// <summary>A resting bug's still has sunk <paramref name="share"/> (0..1) toward <paramref name="low"/> (world height): crowdSunk in the shader brings every point of it above that height
    /// down by that share of its height over it. Each resting body comes down by the share of its top's height, so its top is where the drawn still's is, and what lands on the pile lands
    /// on what is drawn.</summary>
    public void SinkBug(int r, float share, float low)
    {
        if ((uint)r >= (uint)_bugSlots.Length || !_bugSlots[r].Resting || !float.IsFinite(share + low)) return; var s = _bugSlots[r]; share = Math.Clamp(share, 0, 1); if (MathF.Abs(share - s.Sank) < 0.5f / 255) return; s.Sank = share;
        for (var b = 0; b < s.Id.Length; b++)
        {
            if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) continue; var at = s.RestAt[b]; at.Y -= share * MathF.Max(0, s.RestTop[b] - low);
            _bodies.SetPositionAndRotation(s.Id[b], V(at), Q(s.RestTurn[b]), J.Activation.DontActivate);
        }
    }

    /// <summary>The slot is free again: its bodies leave the world (a resting one's too), its joints and motors are off, its ground is parked.</summary>
    public void ReleaseBug(int r)
    {
        if ((uint)r >= (uint)_bugSlots.Length) return; var s = _bugSlots[r];
        if (s.Resting)
        {
            s.Resting = false;
            for (var b = 0; b < s.Id.Length; b++) { if (_bodies.IsAdded(s.Id[b])) { _bodies.SetMotionType(s.Id[b], J.MotionType.Dynamic, J.Activation.DontActivate); _bodies.RemoveBody(s.Id[b]); } s.Gone[b] = true; }
            return;
        }
        if (!s.Used) return; Slack(s);
        for (var b = 0; b < s.Id.Length; b++) { s.Joint[b]?.SetEnabled(false); if (_bodies.IsAdded(s.Id[b])) _bodies.RemoveBody(s.Id[b]); s.Gone[b] = true; }
        Park(s.Ground); s.Used = false; BugInUse--;
    }

    /// <summary>Every joint's motor off.</summary>
    private static void Slack(BugSlot s)
    {
        for (var b = 0; b < s.Joint.Length; b++)
        {
            if (s.Joint[b] is not { } c) continue; var kind = s.Rig.Defs[b].Joint;
            if (kind == Ragdoll.JointKind.SwingTwist) { var st = ((J.Constraint)c).AsSwingTwistConstraint(); st.SetSwingMotorState(J.MotorState.Off); st.SetTwistMotorState(J.MotorState.Off); }
            else if (kind is Ragdoll.JointKind.Knee or Ragdoll.JointKind.Elbow) ((J.Constraint)c).AsHingeConstraint().SetMotorState(J.MotorState.Off);
        }
    }

    private void ReleaseBugs() { for (var r = 0; r < _bugSlots.Length; r++) ReleaseBug(r); }

    /// <summary>v0.3.7 (F24): once a frame, before the steps: where each falling bug's pull wants its thorax and how fast that place moves (the rules' own speed).</summary>
    private void WantBugs(float seconds)
    {
        foreach (var s in _bugSlots)
        {
            if (!s.Used) continue; var want = new Vector3(s.Target.X, s.Target.Y + s.TargetLift + s.Rig.RootUp * s.Size, s.Target.Z);
            s.WantSpeed = s.WantSeen && seconds > 0 ? (want - s.WantWas) / seconds : Vector3.Zero; if (!float.IsFinite(s.WantSpeed.X + s.WantSpeed.Y + s.WantSpeed.Z) || s.WantSpeed.LengthSquared() > 900) s.WantSpeed = Vector3.Zero;
            s.WantWas = want; s.WantSeen = true;
        }
    }

    /// <summary>In each step: each falling bug's thorax is pulled to the rules' place, as a man's middle is (v0.3.7, F24: damped against the rules' own speed, across the ground only while
    /// it flies or lies more than ragdoll.followFrom m off, up and down only while it flies).</summary>
    private void SpringBugs(float h)
    {
        var stiff = MathF.Max(0, _n.Follow); var damp = 2f * MathF.Sqrt(stiff) * MathF.Max(0, _n.FollowDamp); var reach = MathF.Max(0, _n.FollowFrom);
        foreach (var s in _bugSlots)
        {
            if (!s.Used) continue; s.Age += h; if (!s.Spring || s.Gone[0]) continue;
            var id = s.Id[0]; _bodies.GetPositionAndRotation(id, out var pj, out _); var pos = new Vector3(pj.X, pj.Y, pj.Z); var vj = _bodies.GetLinearVelocity(id); var v = new Vector3(vj.X, vj.Y, vj.Z);
            var aloft = s.TargetLift > 0.15f; var off = new Vector2(s.WantWas.X - pos.X, s.WantWas.Z - pos.Z); var pull = Vector3.Zero;
            if (aloft || off.LengthSquared() > reach * reach) { pull.X = off.X * stiff + (s.WantSpeed.X - v.X) * damp; pull.Z = off.Y * stiff + (s.WantSpeed.Z - v.Z) * damp; }
            if (aloft) pull.Y = (s.WantWas.Y - pos.Y) * stiff + (s.WantSpeed.Y - v.Y) * damp;
            if (pull == Vector3.Zero) continue; v += pull * h; if (float.IsFinite(v.X + v.Y + v.Z)) _bodies.SetLinearVelocity(id, V(v));
        }
    }

    /// <summary>After the steps: how long each falling bug has been calm.</summary>
    private void CalmBugs(float seconds)
    {
        var settle = _n.Settle * _n.Settle;
        foreach (var s in _bugSlots)
        {
            if (!s.Used) continue; var still = true;
            for (var b = 0; b < s.Id.Length && still; b++) { if (s.Gone[b]) continue; var vj = _bodies.GetLinearVelocity(s.Id[b]); if (vj.X * vj.X + vj.Y * vj.Y + vj.Z * vj.Z > settle) still = false; }
            s.Calm = still ? s.Calm + seconds : 0;
        }
    }

    /// <summary>Each falling bug's ground under its thorax: pass 0 new and changed ground, pass 1 ground it nears the edge of; from what is left of this frame's fills.</summary>
    private int BugGrounds(int pass, int budget, int fills)
    {
        var edgeShare = Math.Clamp(_n.PatchEdge, 0.1f, 0.9f);
        foreach (var s in _bugSlots)
        {
            if (!s.Used) continue; var p = s.Ground; if (s.Gone[0]) { Park(p); continue; }
            _bodies.GetPositionAndRotation(s.Id[0], out var at, out _); if (!float.IsFinite(at.X + at.Z)) continue; var edge = (p.N - 1) * p.Spacing * 0.5f * edgeShare;
            var need = pass == 0 ? !p.On || p.Dirty : MathF.Abs(at.X - p.At.X) > edge || MathF.Abs(at.Z - p.At.Y) > edge;
            if (need && fills < budget) { Fill(p, at.X, at.Z); fills += p.Cost; } // v0.3.7 (F34): a big bug's 128-sample patch counts four
        }
        return fills;
    }

    /// <summary>v0.3.7 (F45): each bug that has not stepped yet gets its ground first, under the new ragdolls' own cap (ragdoll.fillsNew).</summary>
    private int FreshBugGrounds(int fresh, int freshFills)
    {
        foreach (var s in _bugSlots)
        {
            if (freshFills >= fresh) break; if (!s.Used || s.Age > 0 || s.Gone[0] || s.Ground.On) continue;
            _bodies.GetPositionAndRotation(s.Id[0], out var at, out _); if (!float.IsFinite(at.X + at.Z)) continue; Fill(s.Ground, at.X, at.Z); freshFills += s.Ground.Cost;
        }
        return freshFills;
    }

    /// <summary>A falling bug's body off its ground (not filled yet) is kept on the drawn ground there until it is.</summary>
    private void BugsOnGround()
    {
        if (Ground is not { } ground) return;
        foreach (var s in _bugSlots)
        {
            if (!s.Used) continue; var p = s.Ground; var half = (p.N - 1) * p.Spacing * 0.5f;
            for (var b = 0; b < s.Id.Length; b++)
            {
                if (s.Gone[b]) continue; _bodies.GetPositionAndRotation(s.Id[b], out var pj, out var qj);
                if (p.On && MathF.Abs(pj.X - p.At.X) < half - p.Spacing && MathF.Abs(pj.Z - p.At.Y) < half - p.Spacing) continue;
                var g = ground(pj.X, pj.Z); if (!(pj.Y < g - 0.05f) || !float.IsFinite(g)) continue;
                _bodies.SetPositionAndRotation(s.Id[b], new JVec(pj.X, g + 0.1f, pj.Z), qj, J.Activation.Activate); var vj = _bodies.GetLinearVelocity(s.Id[b]); if (vj.Y < 0) _bodies.SetLinearVelocity(s.Id[b], new JVec(vj.X * 0.5f, 0, vj.Z * 0.5f));
            }
        }
    }

    /// <summary>Wake's share: falling bugs' bodies within <paramref name="half"/> m of (x, z), added to the list after <paramref name="n"/>; the new count.</summary>
    private int WakeBugs(float x, float z, float half, int n)
    {
        foreach (var s in _bugSlots)
        {
            if (!s.Used) continue;
            for (var b = 0; b < s.Id.Length && n < _wake.Length; b++)
            {
                if (s.Gone[b] || !_bodies.IsAdded(s.Id[b])) continue; _bodies.GetPositionAndRotation(s.Id[b], out var at, out _);
                if (MathF.Abs(at.X - x) <= half && MathF.Abs(at.Z - z) <= half) _wake[n++] = s.Id[b];
            }
        }
        return n;
    }

    /// <summary>The ground changed about (x, z): falling bugs' grounds there are filled again; a frozen bug there whose ground really changed (v0.3.7, F25) no longer lies on it, so it
    /// stops being an obstacle; the rest stay as they lie.</summary>
    private void ChangedBugs(float x, float z, float radius)
    {
        for (var r = 0; r < _bugSlots.Length; r++)
        {
            var s = _bugSlots[r]; if (s.Resting && Near(s.RestBox, x, z, MathF.Max(0, radius) + 1f)) { if (GroundMovedBug(s)) ReleaseBug(r); continue; }
            if (!s.Used) continue; var half = (s.Ground.N - 1) * s.Ground.Spacing * 0.5f + MathF.Max(0, radius); var p = s.Ground;
            if (p.On && MathF.Abs(p.At.X - x) < half && MathF.Abs(p.At.Y - z) < half) p.Dirty = true;
        }
    }

    /// <summary>The ground changed in more places than were noted: a resting bug's bodies leave only if the ground under them really changed (v0.3.7, F25), every falling one's ground is
    /// filled again.</summary>
    private void ChangedAllBugs() { for (var r = 0; r < _bugSlots.Length; r++) { var s = _bugSlots[r]; if (s.Resting) { if (GroundMovedBug(s)) ReleaseBug(r); continue; } if (s.Used && s.Ground.On) s.Ground.Dirty = true; } }

    /// <summary>v0.3.7 (F25): whether the drawn ground under any of a resting bug's bodies is no longer where it was when it came to rest.</summary>
    private bool GroundMovedBug(BugSlot s)
    {
        if (Ground is not { } ground) return false;
        for (var b = 0; b < s.Id.Length; b++) { if (s.Gone[b]) continue; var at = s.RestAt[b]; var g = ground(at.X, at.Z); if (float.IsFinite(g) && MathF.Abs(g - s.RestGround[b]) > GroundStill) return true; }
        return false;
    }
}
