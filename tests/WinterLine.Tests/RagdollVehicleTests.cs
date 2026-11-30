using System.Numerics;
using WinterLine.Anim;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>
/// Task 5 (user, 2026-11-30: "make sure they appropriately interact with vehicles and buildings"): ragdolls baked
/// against the tank's collision shapes as kinematic obstacles. The fall's frame is the world here (origin on flat
/// ground at y = 0), and the fall starts at scene time 0, so obstacle ages are scene times.
/// </summary>
public class RagdollVehicleTests
{
    static readonly Lazy<Skeleton> SharedSkeleton = new(() => ShippedClipTests.SkinnedSkeleton());
    static Skeleton Skel => SharedSkeleton.Value;
    static readonly Lazy<VehicleRig> Tank = new(() => TankDriveTests.Rig("tank"));
    const float Dt = SquadFalls.PreviousSeconds;

    static (Pose Start, Pose Previous) Poses(string clip, float at, Vector3 offset = default)
    {
        var c = ClipLibrary.Get(clip);
        var start = new Pose(Skel.Names.Length);
        var previous = new Pose(Skel.Names.Length);
        Pose.Sample(c, at, start);
        Pose.Sample(c, at - Dt, previous);
        start.Root = new Vector3(0f, start.Root.Y, 0f) + offset;
        previous.Root = new Vector3(0f, previous.Root.Y, 0f) + offset;
        return (start, previous);
    }

    /// <summary>The tank on flat ground at <paramref name="floor"/> (y of the ground under it), facing +X, centred at
    /// (x, z); optionally driving <paramref name="drive"/> metres along +X from <paramref name="driveAt"/>.</summary>
    static VehicleObstacleSource TankAt(float x, float z, float floor = 0f, float drive = 0f, float driveAt = 0f, float speed = 2f)
    {
        var spec = Tank.Value.Spec;
        var from = new Vector2(x, z);
        var script = drive > 0f
            ? new TankScript(spec, [new TankMove(driveAt, [from, from + new Vector2(drive, 0f)], speed, 1.5f)])
            : TankScript.Parked(spec, from, Vector2.UnitX);
        return new VehicleObstacleSource(Tank.Value, script, (_, _) => floor);
    }

    record Result(BakedFall Fall, VehicleObstacleSource Tank, Func<float, float, float> Ground);

    static Result Bake(string clip, float at, Vector3 impulse, VehicleObstacleSource tank, float ground = 0f, Vector3 offset = default)
    {
        var (s, p) = Poses(clip, at, offset);
        float G(float x, float z) => ground + Grounding.SoldierSink;
        return new Result(RagdollBake.Run(Skel, s, p, Dt, impulse, G, 3, tank.Obstacles()), tank, G);
    }

    static readonly string[] BodyBones = ["Hips", "Spine", "Spine2", "Neck", "Head", "LeftArm", "LeftForeArm", "RightArm", "RightForeArm",
        "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"];

    /// <summary>How deep (metres, + = inside) the deepest body joint is inside any collision box, over the whole fall.</summary>
    static (float Depth, string Where) DeepestInside(Result r)
    {
        var pose = new Pose(Skel.Names.Length);
        var q = new Quaternion[Skel.Names.Length];
        var p = new Vector3[Skel.Names.Length];
        var rig = r.Tank.Rig;
        var joints = new Matrix4x4[rig.JointCount];
        var worst = (float.NegativeInfinity, "");
        for (var age = 0f; age <= r.Fall.Length; age += 1f / 60f)
        {
            r.Fall.Sample(age, pose);
            Ragdoll.WorldJoints(Skel, pose, q, p);
            var state = TankDrive.At(r.Tank.Script, age, r.Tank.Height);
            rig.Pose(state, joints);
            foreach (var box in rig.Spec.Collision)
            {
                var frame = Matrix4x4.CreateFromQuaternion(box.Rotation) * Matrix4x4.CreateTranslation(box.Centre)
                    * joints[rig.JointIndex(box.Node)] * state.Chassis;
                Matrix4x4.Invert(frame, out var inv);
                foreach (var bone in BodyBones)
                {
                    var local = Vector3.Transform(p[Array.IndexOf(Skel.Names, bone)], inv);
                    var depth = MathF.Min(MathF.Min(box.Half.X - MathF.Abs(local.X), box.Half.Y - MathF.Abs(local.Y)), box.Half.Z - MathF.Abs(local.Z));
                    if (depth > worst.Item1)
                        worst = (depth, $"{bone} in {box.Node} at {age:F2} s");
                }
            }
        }
        return worst;
    }

    static Vector3 Hips(BakedFall fall, float age)
    {
        var pose = new Pose(Skel.Names.Length);
        fall.Sample(age, pose);
        return pose.Root;
    }

    [Fact]
    public void A_body_thrown_at_a_still_hull_stays_outside_it()
    {
        // The tank's left side (track skirts at about z = 1.6 from its centre) faces him 1.1 m away.
        var r = Bake("run", 0.3f, new Vector3(0f, 2.5f, 5f), TankAt(0.5f, 2.75f));
        var (depth, where) = DeepestInside(r);
        // Joints are the middle of the limbs: a body surface touching the hull leaves its joints outside.
        Assert.True(depth < 0.03f, $"{depth:F3} m inside: {where}");
        var end = Hips(r.Fall, r.Fall.Length);
        Assert.InRange(end.Z, 0.2f, 1.2f); // he hit the hull and dropped beside it
    }

    [Fact]
    public void A_body_falling_onto_the_deck_rests_on_it()
    {
        // Kneeling on the rear deck (deck top 1.80 above the ground the tank stands on, which is 1.80 below him).
        var r = Bake("kneel_fire", 0.8f, new Vector3(-0.8f, 0f, 0.2f), TankAt(1.6f, 0f, floor: -1.8f), ground: -1.8f);
        Assert.True(DeepestInside(r).Depth < 0.03f, DeepestInside(r).Where);
        var end = Hips(r.Fall, r.Fall.Length);
        Assert.InRange(end.Y, 0.05f, 0.45f);
    }

    [Fact]
    public void A_body_on_a_moving_vehicle_moves_with_it_or_slides_off()
    {
        var r = Bake("kneel_fire", 0.8f, new Vector3(-0.8f, 0f, 0.2f), TankAt(1.6f, 0f, floor: -1.8f, drive: 8f, driveAt: 2f), ground: -1.8f);
        Assert.True(DeepestInside(r).Depth < 0.03f, DeepestInside(r).Where);
        var lying = Hips(r.Fall, 1.9f);
        // Before the drive starts (2 s) he lies on the deck (deck top at y 0, the ground 1.8 m below), not beside the tank.
        Assert.InRange(lying.Y, 0.0f, 0.5f);
        Assert.InRange(lying.X, -2.0f, 4.5f);
        var end = Hips(r.Fall, r.Fall.Length);
        var rode = end.X - lying.X > 4f && end.Y > 0f;
        var slid = end.Y < -1.2f;
        Assert.True(rode || slid, $"hips from {lying} to {end}");
    }

    [Fact]
    public void A_driving_vehicle_pushes_a_lying_body_without_passing_through()
    {
        // Lying prone in the line of the tank's left track; it comes from 7 m behind and drives 12 m over the spot, so it
        // must shove him (a body between the tracks would pass under the hull, as under a real one).
        var r = Bake("prone_aim", 0.5f, Vector3.Zero, TankAt(-7f, 1.35f, drive: 12f, driveAt: 1f, speed: 1.5f));
        var (depth, where) = DeepestInside(r);
        Assert.True(depth < 0.03f, $"{depth:F3} m inside: {where}");
        var end = Hips(r.Fall, r.Fall.Length);
        Assert.True(Vector2.Distance(new Vector2(end.X, end.Z), Vector2.Zero) > 0.8f, $"not moved: {end}");
        Assert.True(r.Fall.Length > 8f, $"bake stopped at {r.Fall.Length} s, before the tank arrived");
    }

    [Fact]
    public void A_fall_starting_in_contact_is_not_launched()
    {
        // Kneeling with his side into the tank's track skirt; a small push. Falling bodies reach 4-5 m/s on their own,
        // so the check is against the same fall with no tank there: being pushed out of the hull may add little.
        static float Peak(BakedFall fall)
        {
            var peak = 0f;
            for (var f = 1; f < fall.FrameCount; f++)
                for (var b = 0; b < Ragdoll.Bodies.Length - 1; b++)
                    peak = MathF.Max(peak, Vector3.Distance(fall.BodyPosition(f, b), fall.BodyPosition(f - 1, b)) * fall.Rate);
            return peak;
        }
        var touching = Bake("kneel_fire", 0.8f, new Vector3(0f, 0f, 0.6f), TankAt(0f, 2.05f));
        var free = Bake("kneel_fire", 0.8f, new Vector3(0f, 0f, 0.6f), TankAt(0f, 40f));
        // The start pose really overlaps the hull: a joint within 8 cm of a box (limbs are thicker than that), so the
        // body's shapes start inside it.
        Assert.True(DeepestInsideAt(touching, 0f) - 0.15f > -0.08f, $"the start pose should overlap the hull ({DeepestInsideAt(touching, 0f) - 0.15f:F3} m)");
        // The hull changed the fall (a bake that ignored the tank would end exactly where the free one does).
        var apart = Vector3.Distance(Hips(touching.Fall, touching.Fall.Length), Hips(free.Fall, free.Fall.Length));
        Assert.True(apart > 0.1f, $"the fall against the hull ends only {apart:F3} m from the free fall: was the tank ignored?");
        Assert.True(Peak(touching.Fall) < Peak(free.Fall) + 1f, $"peak body speed {Peak(touching.Fall):F2} m/s against {Peak(free.Fall):F2} m/s with no tank");
    }

    /// <summary>Whether any body joint is within 15 cm of (or inside) a box at one age: depth + 0.15.</summary>
    static float DeepestInsideAt(Result r, float age)
    {
        var pose = new Pose(Skel.Names.Length);
        var q = new Quaternion[Skel.Names.Length];
        var p = new Vector3[Skel.Names.Length];
        var rig = r.Tank.Rig;
        var joints = new Matrix4x4[rig.JointCount];
        r.Fall.Sample(age, pose);
        Ragdoll.WorldJoints(Skel, pose, q, p);
        var state = TankDrive.At(r.Tank.Script, age, r.Tank.Height);
        rig.Pose(state, joints);
        var worst = float.NegativeInfinity;
        foreach (var box in rig.Spec.Collision)
        {
            var frame = Matrix4x4.CreateFromQuaternion(box.Rotation) * Matrix4x4.CreateTranslation(box.Centre)
                * joints[rig.JointIndex(box.Node)] * state.Chassis;
            Matrix4x4.Invert(frame, out var inv);
            foreach (var v in p)
            {
                var local = Vector3.Transform(v, inv);
                worst = MathF.Max(worst, MathF.Min(MathF.Min(box.Half.X - MathF.Abs(local.X), box.Half.Y - MathF.Abs(local.Y)), box.Half.Z - MathF.Abs(local.Z)) + 0.15f);
            }
        }
        return worst;
    }
}
