using System.Numerics;
using WinterLine.Anim;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>Ragdoll falls (Anim/Ragdoll.cs, Anim/RagdollBake.cs): baked once with Jolt, played back as poses.</summary>
public class RagdollTests
{
    static readonly Lazy<Skeleton> SharedSkeleton = new(() => ShippedClipTests.SkinnedSkeleton());
    static Skeleton Skel => SharedSkeleton.Value;

    const float Dt = SquadFalls.PreviousSeconds;

    // Flat ground under the model origin as the game places soldiers (origin = terrain - SoldierSink).
    static float Flat(float x, float z) => Grounding.SoldierSink;

    // A bank rising toward +X (one side of a trench-like step), so bodies land on a slope and an edge.
    static float Bank(float x, float z) => Grounding.SoldierSink + Math.Clamp((x - 1.2f) * 1.5f, 0f, 1.2f);

    static (Pose Start, Pose Previous) Poses(string clip, float at)
    {
        var c = ClipLibrary.Get(clip);
        var start = new Pose(Skel.Names.Length);
        var previous = new Pose(Skel.Names.Length);
        Pose.Sample(c, at, start);
        Pose.Sample(c, at - Dt, previous);
        return (start, previous);
    }

    static BakedFall Bake(string clip, float at, Vector3 impulse, Func<float, float, float> ground, int seed = 1)
    {
        var (s, p) = Poses(clip, at);
        return RagdollBake.Run(Skel, s, p, Dt, impulse, ground, seed);
    }

    // The four kinds of fall the squad uses, plus one onto a bank.
    static readonly Lazy<(string Name, BakedFall Fall, Func<float, float, float> Ground, Pose Start)[]> Cases = new(() =>
    [
        Case("shot running", "run", 0.3f, new Vector3(-1.5f, 0f, 0f), Flat),
        Case("shot kneeling", "kneel_fire", 0.8f, new Vector3(-1.5f, 0f, 0.3f), Flat),
        Case("thrown sideways", "run", 0.5f, new Vector3(0f, 4f, 6f), Flat),
        Case("thrown backwards", "run", 0.1f, new Vector3(-6f, 4f, 0f), Flat),
        Case("onto a bank", "run", 0.2f, new Vector3(0.5f, 0f, 0f), Bank),
    ]);

    static (string, BakedFall, Func<float, float, float>, Pose) Case(string name, string clip, float at, Vector3 impulse,
        Func<float, float, float> ground) => (name, Bake(clip, at, impulse, ground), ground, Poses(clip, at).Start);

    static IEnumerable<float> Ages(BakedFall fall)
    {
        for (var t = 0f; t <= fall.Length + 0.5f; t += 1f / 60f)
            yield return t;
    }

    static (Quaternion[] Q, Vector3[] P) Joints(Pose pose)
    {
        var q = new Quaternion[Skel.Names.Length];
        var p = new Vector3[Skel.Names.Length];
        Ragdoll.WorldJoints(Skel, pose, q, p);
        return (q, p);
    }

    static int Bone(string name) => Array.IndexOf(Skel.Names, name);

    [Fact]
    public void The_first_frame_is_the_start_pose()
    {
        foreach (var (name, fall, _, start) in Cases.Value)
        {
            var pose = new Pose(Skel.Names.Length);
            fall.Sample(0f, pose);
            var a = new Matrix4x4[Skel.Names.Length];
            var b = new Matrix4x4[Skel.Names.Length];
            Pose.ModelMatrices(Skel, start, a);
            Pose.ModelMatrices(Skel, pose, b);
            for (var i = 0; i < a.Length; i++)
                Assert.True(Vector3.Distance(a[i].Translation, b[i].Translation) < 1e-3f,
                    $"{name}: {Skel.Names[i]} is {Vector3.Distance(a[i].Translation, b[i].Translation):F4} m off the start pose");
        }
    }

    [Fact]
    public void No_joint_goes_more_than_3_cm_below_the_ground()
    {
        var pose = new Pose(Skel.Names.Length);
        foreach (var (name, fall, ground, _) in Cases.Value)
            foreach (var age in Ages(fall))
            {
                fall.Sample(age, pose);
                var (_, p) = Joints(pose);
                for (var i = 0; i < p.Length; i++)
                {
                    var below = ground(p[i].X, p[i].Z) - p[i].Y;
                    Assert.True(below <= 0.03f, $"{name}: {Skel.Names[i]} is {below:F3} m below the ground at {age:F2} s");
                }
            }
    }

    [Theory]
    [InlineData("LeftUpLeg", "LeftLeg", "LeftFoot", Ragdoll.JointKind.Knee)]
    [InlineData("RightUpLeg", "RightLeg", "RightFoot", Ragdoll.JointKind.Knee)]
    [InlineData("LeftArm", "LeftForeArm", "LeftHand", Ragdoll.JointKind.Elbow)]
    [InlineData("RightArm", "RightForeArm", "RightHand", Ragdoll.JointKind.Elbow)]
    public void Knees_and_elbows_never_bend_backwards_or_past_their_limit(string upper, string middle, string lower, Ragdoll.JointKind kind)
    {
        var pose = new Pose(Skel.Names.Length);
        int a = Bone(upper), b = Bone(middle), c = Bone(lower);
        foreach (var (name, fall, _, _) in Cases.Value)
            foreach (var age in Ages(fall))
            {
                fall.Sample(age, pose);
                var (q, p) = Joints(pose);
                var axis = RagdollBake.AnatomicalAxis(Skel, kind, a, b, q[a]);
                var flexion = RagdollBake.Flexion(Vector3.Normalize(p[b] - p[a]), Vector3.Normalize(p[c] - p[b]), axis) * 180f / MathF.PI;
                Assert.True(flexion > -8f && flexion < 160f, $"{name}: {middle} bends {flexion:F1} degrees at {age:F2} s");
            }
    }

    [Fact]
    public void The_body_is_still_after_4_seconds()
    {
        var a = new Pose(Skel.Names.Length);
        var b = new Pose(Skel.Names.Length);
        foreach (var (name, fall, _, _) in Cases.Value)
        {
            fall.Sample(4f, a);
            fall.Sample(10f, b);
            var (_, pa) = Joints(a);
            var (_, pb) = Joints(b);
            for (var i = 0; i < pa.Length; i++)
                Assert.True(Vector3.Distance(pa[i], pb[i]) < 0.01f,
                    $"{name}: {Skel.Names[i]} still moves {Vector3.Distance(pa[i], pb[i]):F3} m after 4 s");
        }
    }

    [Fact]
    public void The_same_inputs_give_the_same_frames()
    {
        var one = Bake("run", 0.5f, new Vector3(0f, 4f, 6f), Flat, seed: 7);
        var two = Bake("run", 0.5f, new Vector3(0f, 4f, 6f), Flat, seed: 7);
        Assert.Equal(one.FrameCount, two.FrameCount);
        var a = new Pose(Skel.Names.Length);
        var b = new Pose(Skel.Names.Length);
        foreach (var age in Ages(one))
        {
            one.Sample(age, a);
            two.Sample(age, b);
            Assert.Equal(a.Root, b.Root);
            Assert.Equal(a.Local, b.Local);
        }
    }

    [Fact]
    public void A_sideways_blast_moves_the_hips_away_from_it()
    {
        var pose = new Pose(Skel.Names.Length);
        var (_, fall, _, _) = Cases.Value.Single(c => c.Name == "thrown sideways");
        fall.Sample(0f, pose);
        var z0 = pose.Root.Z;
        fall.Sample(10f, pose);
        Assert.True(pose.Root.Z - z0 > 1.5f, $"the hips moved {pose.Root.Z - z0:F2} m along the blast");
        var back = Bake("run", 0.5f, new Vector3(0f, 4f, -6f), Flat);
        back.Sample(10f, pose);
        Assert.True(pose.Root.Z - z0 < -1.5f, $"the hips moved {pose.Root.Z - z0:F2} m along the opposite blast");
    }

    [Fact]
    public void The_rifle_falls_out_of_the_hand()
    {
        var pose = new Pose(Skel.Names.Length);
        foreach (var (name, fall, _, _) in Cases.Value)
        {
            fall.Sample(10f, pose);
            var (_, p) = Joints(pose);
            var muzzle = Vector3.Transform(new Vector3(0f, 0.69f, 0.042f), Matrix4x4.CreateFromQuaternion(Joints(pose).Q[Bone(Ragdoll.RifleBone)])) + p[Bone(Ragdoll.RifleBone)];
            var held = new Pose(Skel.Names.Length);
            fall.Sample(10f, held);
            held.Translation = null;
            held.Local[Bone(Ragdoll.RifleBone)] = Cases.Value.Single(c => c.Name == name).Start.Local[Bone(Ragdoll.RifleBone)];
            var (hq, hp) = Joints(held);
            var heldMuzzle = Vector3.Transform(new Vector3(0f, 0.69f, 0.042f), hq[Bone(Ragdoll.RifleBone)]) + hp[Bone(Ragdoll.RifleBone)];
            Assert.True(Vector3.Distance(muzzle, heldMuzzle) > 0.15f, $"{name}: the rifle stayed in the hand ({Vector3.Distance(muzzle, heldMuzzle):F2} m)");
        }
    }

    [Fact]
    public void Animation_poses_drop_a_ragdoll_rifle_offset()
    {
        var pose = new Pose(Skel.Names.Length);
        Cases.Value[0].Fall.Sample(3f, pose);
        Assert.NotNull(pose.Translation);
        Pose.Sample(ClipLibrary.Get("run"), 0f, pose);
        Assert.Null(pose.Translation);
    }

    [Fact]
    public void The_look_test_squad_bakes_four_falls_that_replay_from_the_animation()
    {
        var terrain = LookTest.CreateTerrain();
        var squad = Squad.LookTest(terrain, LookTestScene.Build(terrain, LookTest.Seed).WithoutSoldiers());
        var falls = SquadFalls.Bake(squad.Tracks, Skel, ClipLibrary.Get, terrain.Height);
        var falling = squad.Tracks.Where(t => t.Fall is not null).ToList();
        Assert.Equal(4, falling.Count);
        Assert.Equal(2, falling.Count(t => t.Fall!.Impulse.Y > 0f)); // the two thrown by the hero blast
        var pose = new Pose(Skel.Names.Length);
        var animated = new Pose(Skel.Names.Length);
        foreach (var track in falling)
        {
            var at = track.Fall!.Time;
            Assert.False(falls.TryPose(track, at - 0.01f, pose, out _)); // before it (and on a replay): the animation
            Assert.True(falls.TryPose(track, at, pose, out var model));
            var state = Locomotion.At(track, at, ClipLibrary.Get, terrain.Height);
            Locomotion.Pose(state, ClipLibrary.Get, animated, new Pose(Skel.Names.Length));
            Assert.Equal(Locomotion.Model(state), model);
            var a = new Matrix4x4[Skel.Names.Length];
            var b = new Matrix4x4[Skel.Names.Length];
            Pose.ModelMatrices(Skel, animated, a);
            Pose.ModelMatrices(Skel, pose, b);
            for (var i = 0; i < a.Length; i++)
                Assert.True(Vector3.Distance(a[i].Translation, b[i].Translation) < 1e-3f, $"soldier {track.Id}: {Skel.Names[i]} pops at the hand-over");
            // Lying still on the real ground afterwards, nothing under it.
            falls.TryPose(track, at + 6f, pose, out _);
            var (_, p) = Joints(pose);
            foreach (var joint in p)
            {
                var w = Vector3.Transform(joint, model);
                Assert.True(terrain.Height(w.X, w.Z) - w.Y <= 0.03f, $"soldier {track.Id} ends under the ground");
            }
        }
    }

    [Fact]
    public void A_thrown_body_is_culled_round_its_hips_not_where_the_fall_began()
    {
        var pose = new Pose(Skel.Names.Length);
        var (_, fall, _, _) = Cases.Value.Single(c => c.Name == "thrown sideways");
        fall.Sample(4f, pose);
        var model = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(10f, 1f, -5f);
        var hips = Vector3.Transform(pose.Root, model);
        var oldWay = new WinterLine.Render.SkinnedInstance(model, model, 0, 0, Vector4.One);
        Assert.True(Vector3.Distance(oldWay.CullPoint, hips) > WinterLine.Render.SkinnedMeshPass.CullRadius,
            "the body should have travelled out of the fall-start cull sphere (else this checks nothing)");
        var ragdoll = oldWay with { CullCentre = pose.Root };
        Assert.True(Vector3.Distance(ragdoll.CullPoint, hips) < 1e-3f);
        Assert.Equal(new Vector3(10f, 1f + WinterLine.Render.SkinnedMeshPass.CullHeight, -5f), oldWay.CullPoint);
    }
}
