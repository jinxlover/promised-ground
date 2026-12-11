using System.Numerics;

namespace Dirtside.Anim;

/// <summary>
/// v0.3.2 (v032-ragdoll, G17; plan E:/Dirtside-data/v032-prep/plan-v032-ragdoll.md section 2): how a bug's skeleton is cut into live ragdoll bodies. Every bug model shares one joint
/// layout (body, abd_a, abd_b, neck, head, five plates, four legs of four joints, two arms of three, jaws, palps, feelers; the Porter adds its basket), so one rig of 16 bodies fits
/// them all: the thorax, the two abdomen segments, the neck (the head rides it), each leg's femur and shin, each arm's upper and lower half. Every other joint rides the body of its
/// nearest ancestor (the coxae and the first plates on the thorax, jaws and feelers on the neck, the claw on the lower arm, the foot on the shin, the basket on the abdomen).
/// The shapes are fitted to each model's own mesh (<see cref="Fit"/>), so a new bug model needs no hand numbers. Picture only.
/// </summary>
public static class BugRagdoll
{
    /// <summary>The bodies. Friction here is a share of the joint's weight moment (RagdollRig.Moment), worked into N m per model and size; cones and twists in degrees.</summary>
    /// v0.3.7 (F35): the femurs swing 95 degrees (was 55): a dead bug's legs fold as far as its death clips fold them (73-92); its gaits stay well inside (a Biter's run 48-51).
    public static readonly Ragdoll.BodyDef[] Bodies =
    [
        new("body", -1, Ragdoll.JointKind.Root),
        new("abd_a", 0, Ragdoll.JointKind.SwingTwist, 18f, 8f, 0.6f),
        new("abd_b", 1, Ragdoll.JointKind.SwingTwist, 25f, 10f, 0.5f),
        new("neck", 0, Ragdoll.JointKind.SwingTwist, 35f, 25f, 0.3f),
        new("leg_l1_b", 0, Ragdoll.JointKind.SwingTwist, 95f, 20f, 0.25f),
        new("leg_r1_b", 0, Ragdoll.JointKind.SwingTwist, 95f, 20f, 0.25f),
        new("leg_l2_b", 0, Ragdoll.JointKind.SwingTwist, 95f, 20f, 0.25f),
        new("leg_r2_b", 0, Ragdoll.JointKind.SwingTwist, 95f, 20f, 0.25f),
        new("leg_l1_c", 4, Ragdoll.JointKind.Knee, Friction: 0.25f),
        new("leg_r1_c", 5, Ragdoll.JointKind.Knee, Friction: 0.25f),
        new("leg_l2_c", 6, Ragdoll.JointKind.Knee, Friction: 0.25f),
        new("leg_r2_c", 7, Ragdoll.JointKind.Knee, Friction: 0.25f),
        new("arm_l_a", 0, Ragdoll.JointKind.SwingTwist, 60f, 30f, 0.2f),
        new("arm_r_a", 0, Ragdoll.JointKind.SwingTwist, 60f, 30f, 0.2f),
        new("arm_l_b", 12, Ragdoll.JointKind.Elbow, Friction: 0.2f),
        new("arm_r_b", 13, Ragdoll.JointKind.Elbow, Friction: 0.2f),
    ];

    /// <summary>v0.3.3 (v033-bomber): a winged bug's (the Mourner's) four more bodies, after the sixteen: each wing's inner half at its shoulder on the thorax (swings and twists freely:
    /// a broken wing flops) and its outer half at the wrist (a hinge that bends up and down). Only for a skeleton with every wing joint (<see cref="HasWings"/>).</summary>
    public static readonly Ragdoll.BodyDef[] Wings =
    [
        new("wing_l_a", 0, Ragdoll.JointKind.SwingTwist, 70f, 30f, 0.15f),
        new("wing_r_a", 0, Ragdoll.JointKind.SwingTwist, 70f, 30f, 0.15f),
        new("wing_l_b", 16, Ragdoll.JointKind.Elbow, Friction: 0.15f),
        new("wing_r_b", 17, Ragdoll.JointKind.Elbow, Friction: 0.15f),
    ];
    /// <summary>The bodies of a winged bug: the sixteen, then the wings.</summary>
    public static readonly Ragdoll.BodyDef[] Winged = [.. Bodies, .. Wings];
    /// <summary>The most bodies any bug's rig has (the live world's pool is sized by it).</summary>
    public static int Most => Winged.Length;
    /// <summary>Where each wing body points: the shoulder half to the wrist, the outer half to its mid joint (its point is beyond: wing_l_c rides it).</summary>
    private static readonly Dictionary<string, string> WingTip = new() { ["wing_l_a"] = "wing_l_b", ["wing_r_a"] = "wing_r_b", ["wing_l_b"] = "wing_l_c", ["wing_r_b"] = "wing_r_c" };
    /// <summary>A skeleton with both wings' joints (wing_l_a, _b, _c and the right's).</summary>
    public static bool HasWings(Skeleton skeleton) { foreach (var d in Wings) if (Array.IndexOf(skeleton.Names, d.Bone) < 0) return false; foreach (var t in WingTip.Values) if (Array.IndexOf(skeleton.Names, t) < 0) return false; return true; }

    /// <summary>The joint each body points at (its twist axis, the far end of its shape). The thorax runs from the abdomen's joint to the neck; the abdomen's end has none (it goes on
    /// the way abd_a to abd_b points).</summary>
    private static readonly Dictionary<string, string> Tip = new()
    {
        ["abd_a"] = "abd_b", ["neck"] = "head",
        ["leg_l1_b"] = "leg_l1_c", ["leg_r1_b"] = "leg_r1_c", ["leg_l2_b"] = "leg_l2_c", ["leg_r2_b"] = "leg_r2_c",
        ["leg_l1_c"] = "leg_l1_d", ["leg_r1_c"] = "leg_r1_d", ["leg_l2_c"] = "leg_l2_d", ["leg_r2_c"] = "leg_r2_d",
        ["arm_l_a"] = "arm_l_b", ["arm_r_a"] = "arm_r_b", ["arm_l_b"] = "arm_l_c", ["arm_r_b"] = "arm_r_c",
    };

    /// <summary>Points a joint's own group needs before it is fitted on its own (fewer: the body's whole share is used), and before a rider gets a sphere of its own.</summary>
    private const int OwnLeast = 8, LumpLeast = 24;
    /// <summary>Jolt's own density (kg/m3): what the men's bodies have.</summary>
    private const float Water = 1000f;

    /// <summary>Whether a skeleton has every joint the rig needs, under one root called "body", and fits the live rows.</summary>
    public static bool Fits(Skeleton? skeleton)
    {
        if (skeleton is null || skeleton.Names.Length > LiveRows.Joints || skeleton.Names.Length == 0 || skeleton.Names[0] != "body" || skeleton.Parents[0] >= 0) return false;
        foreach (var d in Bodies) if (Array.IndexOf(skeleton.Names, d.Bone) < 0) return false;
        foreach (var t in Tip.Values) if (Array.IndexOf(skeleton.Names, t) < 0) return false;
        for (var i = 1; i < skeleton.Parents.Length; i++) if (skeleton.Parents[i] < 0) return false; // one root
        return true;
    }

    /// <summary>The rig of one bug model, fitted to its mesh: <paramref name="points"/> (its first level of detail, model space, bind pose) and the joint carrying each most
    /// (<paramref name="joint"/>). <paramref name="parts"/>: the kind's breakable parts by bit (body.json), <paramref name="leastMass"/>: ragdoll.bugLeastMass. At load only.</summary>
    public static RagdollRig Fit(string name, Skeleton skeleton, ReadOnlySpan<Vector3> points, ReadOnlySpan<byte> joint, IReadOnlyList<string> parts, float leastMass)
    {
        if (!Fits(skeleton)) throw new ArgumentException($"{name}: its skeleton is not a bug's", nameof(skeleton));
        var defs = HasWings(skeleton) ? Winged : Bodies; /* v0.3.3 (v033-bomber): the wings, when it has them */ var n = skeleton.Names.Length; var bodies = defs.Length; int Bone(string b) => Array.IndexOf(skeleton.Names, b);
        var restQ = new Quaternion[n]; var restP = new Vector3[n]; Ragdoll.WorldJoints(skeleton, skeleton.RestPose(), restQ, restP);
        var bodyBone = defs.Select(d => Bone(d.Bone)).ToArray(); var bodyOf = new int[n]; var owner = new int[n];
        for (var j = 0; j < n; j++) { bodyOf[j] = Array.IndexOf(bodyBone, j); owner[j] = bodyOf[j] >= 0 ? bodyOf[j] : owner[skeleton.Parents[j]]; } // parents come first
        // Each body's axis: from its joint toward its tip (the thorax: abdomen joint to neck).
        var from = new Vector3[bodies]; var way = new Vector3[bodies]; var tip = new int[bodies];
        for (var b = 0; b < bodies; b++)
        {
            var bone = defs[b].Bone; tip[b] = Tip.TryGetValue(bone, out var t) || WingTip.TryGetValue(bone, out t) ? Bone(t) : -1;
            if (b == 0) { from[b] = restP[Bone("abd_a")]; way[b] = restP[Bone("neck")] - from[b]; }
            else if (tip[b] >= 0) { from[b] = restP[bodyBone[b]]; way[b] = restP[tip[b]] - from[b]; }
            else { from[b] = restP[bodyBone[b]]; way[b] = restP[bodyBone[b]] - restP[bodyBone[defs[b].Parent]]; } // the abdomen's end goes on as it points
            way[b] = way[b].LengthSquared() > 1e-10f ? Vector3.Normalize(way[b]) : Vector3.UnitX;
        }
        // The points of each joint.
        var byJoint = new List<Vector3>[n]; for (var j = 0; j < n; j++) byJoint[j] = [];
        for (var i = 0; i < points.Length && i < joint.Length; i++) if (joint[i] < n && float.IsFinite(points[i].X + points[i].Y + points[i].Z)) byJoint[joint[i]].Add(points[i]);
        var shapes = new Ragdoll.Capsule[bodies][]; var volume = new float[bodies]; var middle = new Vector3[bodies];
        for (var b = 0; b < bodies; b++)
        {
            // Its main capsule: the body's own joint and its tip joint when that rides it (a shin's foot, a lower arm's claw, a neck's head); too few, every point riding it.
            var main = new List<Vector3>(byJoint[bodyBone[b]]); if (tip[b] >= 0 && owner[tip[b]] == b) main.AddRange(byJoint[tip[b]]);
            if (main.Count < OwnLeast) { main.Clear(); for (var j = 0; j < n; j++) if (owner[j] == b) main.AddRange(byJoint[j]); }
            var list = new List<Ragdoll.Capsule>(3); var capsule = Along(from[b], way[b], main, restP[bodyBone[b]], tip[b] >= 0 ? restP[tip[b]] : restP[bodyBone[b]] + way[b] * 0.1f); list.Add(capsule);
            // Lumps: a riding joint's own group well off the capsule (a head on a short neck, the Porter's basket), at most two a body, the largest first.
            var lumps = Enumerable.Range(0, n).Where(j => owner[j] == b && j != bodyBone[b] && j != tip[b] && byJoint[j].Count >= LumpLeast)
                .Select(j => (Points: byJoint[j], Mid: byJoint[j].Aggregate(Vector3.Zero, (a, p) => a + p) / byJoint[j].Count)).Where(l => Distance(l.Mid, capsule) > capsule.Radius * 1.25f);
            foreach (var (pts, mid) in lumps.OrderByDescending(l => l.Points.Count).Take(2))
            {
                var r = Percentile(pts.Select(p => Vector3.Distance(p, mid)), 0.75f); list.Add(new Ragdoll.Capsule(mid, mid, Math.Clamp(r, 0.012f, 2f)));
            }
            shapes[b] = [.. list];
            foreach (var c in shapes[b]) { var v = MathF.PI * c.Radius * c.Radius * (Vector3.Distance(c.A, c.B) + 4f / 3f * c.Radius); volume[b] += v; middle[b] += (c.A + c.B) * 0.5f * v; }
            middle[b] = volume[b] > 0 ? middle[b] / volume[b] : restP[bodyBone[b]];
        }
        // The mass floor: no body lighter than leastMass of the thorax.
        var density = new float[bodies]; var mass = new float[bodies]; var least = Math.Clamp(leastMass, 0.001f, 1f) * volume[0] * Water;
        for (var b = 0; b < bodies; b++) { density[b] = volume[b] > 0 ? MathF.Max(Water, least / volume[b]) : Water; mass[b] = volume[b] * density[b]; }
        // Each joint's weight moment: what hangs from it, times its reach to their middle, times the planet's gravity.
        var moment = new float[bodies]; Span<int> below = stackalloc int[bodies]; var twist = new Vector3[bodies]; var hinge = new Vector3[bodies];
        for (var b = 1; b < bodies; b++)
        {
            var count = RagdollRig.Below(defs, b, below); float m = 0; var at = Vector3.Zero; for (var k = 0; k < count; k++) { m += mass[below[k]]; at += middle[below[k]] * mass[below[k]]; }
            if (m > 0) moment[b] = m * RagdollBake.Gravity * Vector3.Distance(at / m, restP[bodyBone[b]]);
            twist[b] = way[b];
            if (defs[b].Joint is Ragdoll.JointKind.Knee or Ragdoll.JointKind.Elbow && defs[b].Bone.StartsWith("wing", StringComparison.Ordinal))
            {
                // v0.3.3 (v033-bomber): a wing's wrist is straight at rest (the spar): it bends up and down, about the level line across its span.
                var u = restP[bodyBone[b]] - restP[bodyBone[defs[b].Parent]]; var axis = Vector3.Cross(u, Vector3.UnitY); hinge[b] = axis.LengthSquared() > 1e-8f ? Vector3.Normalize(axis) : Vector3.UnitX;
            }
            else if (defs[b].Joint is Ragdoll.JointKind.Knee or Ragdoll.JointKind.Elbow)
            {
                // A bug's knee and elbow are bent at rest: the hinge turns in the plane of the two halves, the way they already bend (no man's number decides it).
                var u = restP[bodyBone[b]] - restP[bodyBone[defs[b].Parent]]; u = u.LengthSquared() > 1e-10f ? Vector3.Normalize(u) : Vector3.UnitX; var axis = Vector3.Cross(u, way[b]);
                if (axis.LengthSquared() < 1e-6f) axis = Vector3.Cross(u, -Vector3.UnitY); if (axis.LengthSquared() < 1e-6f) axis = Vector3.UnitZ; hinge[b] = Vector3.Normalize(axis);
            }
        }
        // Rules parts to bodies: a leg goes at its femur, an arm at its upper half, the head with the neck; plates have none.
        var partBody = new int[parts.Count];
        for (var p = 0; p < parts.Count; p++)
        {
            var part = parts[p]; var bone = part.StartsWith("leg", StringComparison.Ordinal) ? part + "_b" : part.StartsWith("arm", StringComparison.Ordinal) || part.StartsWith("wing", StringComparison.Ordinal) /* v0.3.3: a wing at its shoulder */ ? part + "_a" : part == "head" ? "neck" : "";
            partBody[p] = bone.Length == 0 ? -1 : Array.FindIndex(defs, d => d.Bone == bone);
        }
        float reach = 0; foreach (var list in byJoint) foreach (var p in list) reach = MathF.Max(reach, new Vector2(p.X - restP[0].X, p.Z - restP[0].Z).Length());
        float foot = float.MaxValue; foreach (var list in byJoint) foreach (var p in list) foot = MathF.Min(foot, p.Y); if (!float.IsFinite(foot)) foot = 0;
        return new RagdollRig
        {
            Name = name, Skeleton = skeleton, Defs = defs, BodyBone = bodyBone, BodyOf = bodyOf, Owner = owner, Twist = twist, Hinge = hinge, Shapes = shapes, RestQ = restQ, RestP = restP,
            Density = density, Moment = moment, PartBody = partBody, Reach = MathF.Max(0.3f, reach), RootUp = MathF.Max(0.05f, restP[0].Y - foot),
        };
    }

    /// <summary>A capsule along <paramref name="way"/> from <paramref name="from"/> fitted to <paramref name="pts"/>: moved across to their middle, spanning their 5th to 95th share
    /// along it, as thick as three quarters of them lie within (at least 1.2 cm, at most half its length and 5 cm more). Too few points: joint to tip, a tenth as thick.</summary>
    private static Ragdoll.Capsule Along(Vector3 from, Vector3 way, List<Vector3> pts, Vector3 joint, Vector3 tip)
    {
        if (pts.Count < 4) { var len = Vector3.Distance(joint, tip); var r0 = MathF.Max(0.012f, len * 0.1f); return new Ragdoll.Capsule(joint, tip, r0); }
        var across = Vector3.Zero; foreach (var p in pts) { var d = p - from; across += d - way * Vector3.Dot(d, way); } across /= pts.Count; var start = from + across;
        var along = pts.Select(p => Vector3.Dot(p - start, way)).ToList(); var t0 = Percentile(along, 0.05f); var t1 = Percentile(along, 0.95f);
        var r = Percentile(pts.Select(p => { var d = p - start; return (d - way * Vector3.Dot(d, way)).Length(); }), 0.75f); r = Math.Clamp(r, 0.012f, MathF.Max(0.012f, (t1 - t0) * 0.5f + 0.05f));
        if (t1 - t0 > 2 * r) return new Ragdoll.Capsule(start + way * (t0 + r), start + way * (t1 - r), r);
        var mid = start + way * ((t0 + t1) * 0.5f); return new Ragdoll.Capsule(mid, mid, r);
    }

    /// <summary>How far a point lies from a capsule's middle line.</summary>
    private static float Distance(Vector3 p, Ragdoll.Capsule c)
    {
        var ab = c.B - c.A; var l = ab.LengthSquared(); var t = l > 1e-10f ? Math.Clamp(Vector3.Dot(p - c.A, ab) / l, 0, 1) : 0; return Vector3.Distance(p, c.A + ab * t);
    }

    private static float Percentile(IEnumerable<float> values, float share)
    {
        var sorted = values.Where(float.IsFinite).OrderBy(v => v).ToArray(); if (sorted.Length == 0) return 0; return sorted[Math.Clamp((int)MathF.Round(share * (sorted.Length - 1)), 0, sorted.Length - 1)];
    }
}
