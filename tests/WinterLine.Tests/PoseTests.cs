using System.Numerics;
using WinterLine.Anim;
using WinterLine.Assets;

namespace WinterLine.Tests;

public class PoseTests
{
    static float Angle(Quaternion a, Quaternion b) =>
        2f * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))), 0f, 1f));

    static AnimClip Clip(Vector3[] root, Quaternion[] local, bool loops) =>
        AnimClip.Load(WlanimFixture.Temp(WlanimFixture.Build(WlanimFixture.TwoBones, WlanimFixture.TwoParents, root, local, loops)));

    [Fact]
    public void Sampling_halfway_gives_the_halfway_rotation_and_root()
    {
        var (root, local) = WlanimFixture.TwoFrames();
        var clip = Clip(root, local, loops: false);
        var pose = new Pose(clip.Bones.Length);
        Pose.Sample(clip, 0.5f / clip.Fps, pose);
        Assert.True(Angle(pose.Local[0], Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4)) < 1e-4f);
        Assert.True(Angle(pose.Local[1], Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 6)) < 1e-4f);
        Assert.Equal(0.5f, pose.Root.X, 5);
        Assert.Equal(1f, pose.Root.Y, 5);
    }

    [Fact]
    public void Sampling_takes_the_shortest_arc_when_the_stored_quaternion_has_the_other_sign()
    {
        var (root, local) = WlanimFixture.TwoFrames();
        local[2] = Quaternion.Negate(local[2]);   // the same 90 degree turn, stored as -q
        local[3] = Quaternion.Negate(local[3]);
        var clip = Clip(root, local, loops: false);
        var pose = new Pose(2);
        Pose.Sample(clip, 0.5f / clip.Fps, pose);
        Assert.True(Angle(pose.Local[0], Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4)) < 1e-4f,
            $"expected 45 degrees, got {Angle(pose.Local[0], Quaternion.Identity) * 180 / MathF.PI:F1}");
        Assert.True(Angle(pose.Local[1], Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 6)) < 1e-4f);
    }

    static AnimClip LoopClip()
    {
        // 5 frames, the last one closes the cycle: the same rotations as frame 0, the root one cycle (0.8 m) further on.
        var root = new Vector3[5];
        var local = new Quaternion[10];
        for (var f = 0; f < 5; f++)
        {
            root[f] = new Vector3(0.2f * f, 0.9f + (f == 2 ? 0.05f : 0f), 0);
            var a = MathF.Sin(f / 4f * MathF.Tau) * 0.4f;
            local[f * 2] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, a);
            local[f * 2 + 1] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, a * 0.5f);
        }
        return Clip(root, local, loops: true);
    }

    [Fact]
    public void A_looping_clip_sampled_at_its_length_equals_time_zero_one_cycle_further_on()
    {
        var clip = LoopClip();
        Assert.Equal(4f / 30f, clip.Length, 6);
        var a = new Pose(2);
        var b = new Pose(2);
        Pose.Sample(clip, 0f, a);
        Pose.Sample(clip, clip.Length, b);
        for (var i = 0; i < 2; i++)
            Assert.True(Angle(a.Local[i], b.Local[i]) < 1e-5f, $"bone {i}");
        Assert.Equal(a.Root.Y, b.Root.Y, 5);
        Assert.Equal(a.Root.X + 0.8f, b.Root.X, 4);   // root motion keeps going: one cycle further on
        Assert.Equal(new Vector3(0.8f, 0, 0), clip.CycleOffset);
    }

    [Fact]
    public void A_looping_clip_wraps_its_rotations_and_carries_root_motion_on()
    {
        var clip = LoopClip();
        var a = new Pose(2);
        var b = new Pose(2);
        var t = 1.3f / 30f;
        Pose.Sample(clip, t, a);
        Pose.Sample(clip, t + 3 * clip.Length, b);
        for (var i = 0; i < 2; i++)
            Assert.True(Angle(a.Local[i], b.Local[i]) < 1e-4f);
        Assert.Equal(a.Root.X + 3 * 0.8f, b.Root.X, 3);
        Pose.Sample(clip, t - clip.Length, b);   // negative time wraps too
        Assert.Equal(a.Root.X - 0.8f, b.Root.X, 3);
    }

    [Fact]
    public void A_clip_that_does_not_loop_holds_its_ends()
    {
        var (root, local) = WlanimFixture.TwoFrames();
        var clip = Clip(root, local, loops: false);
        var pose = new Pose(2);
        Pose.Sample(clip, 5f, pose);
        Assert.Equal(root[1], pose.Root);
        Assert.True(Angle(pose.Local[0], local[2]) < 1e-5f);
        Pose.Sample(clip, -1f, pose);
        Assert.Equal(root[0], pose.Root);
    }

    [Fact]
    public void Blend_mixes_root_and_rotations_along_the_shortest_arc()
    {
        var a = new Pose(1) { Root = new Vector3(0, 1, 0) };
        var b = new Pose(1) { Root = new Vector3(2, 0, 0) };
        a.Local[0] = Quaternion.Identity;
        b.Local[0] = Quaternion.Negate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2));
        var into = new Pose(1);
        Pose.Blend(a, b, 0.25f, into);
        Assert.Equal(new Vector3(0.5f, 0.75f, 0), into.Root);
        Assert.True(Angle(into.Local[0], Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 8)) < 1e-4f);
        Pose.Blend(a, b, 0f, into);
        Assert.True(Angle(into.Local[0], Quaternion.Identity) < 1e-5f);
    }

    [Fact]
    public void Pose_size_mismatch_throws()
    {
        var clip = LoopClip();
        Assert.Throws<ArgumentException>(() => Pose.Sample(clip, 0f, new Pose(3)));
        Assert.Throws<ArgumentException>(() => Pose.Blend(new Pose(2), new Pose(3), 0.5f, new Pose(2)));
    }

    // Skeleton: Hips at (0, 1, 0) with its bind frame turned 90 degrees about Z, Spine 0.2 m up and 0.1 m along +X.
    static Skeleton TwoBoneSkeleton()
    {
        var hipsBind = Matrix4x4.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 1, 0);
        var spineBind = Matrix4x4.CreateTranslation(0.1f, 1.2f, 0);
        Matrix4x4.Invert(hipsBind, out var ih);
        Matrix4x4.Invert(spineBind, out var isp);
        return new Skeleton(["Hips", "Spine"], [-1, 0], [ih, isp]);
    }

    [Fact]
    public void The_rest_pose_gives_identity_skin_matrices()
    {
        var skel = TwoBoneSkeleton();
        var pose = skel.RestPose();
        Span<Matrix4x4> skin = stackalloc Matrix4x4[2];
        Pose.SkinMatrices(skel, pose, skin);
        for (var i = 0; i < 2; i++)
            for (var r = 0; r < 4; r++)
                for (var c = 0; c < 4; c++)
                    Assert.Equal(r == c ? 1f : 0f, skin[i][r, c], 5);
    }

    [Fact]
    public void Turning_the_root_moves_the_child_round_it()
    {
        var skel = TwoBoneSkeleton();
        var pose = skel.RestPose();
        // Turn the hips a further 90 degrees about world Y (applied on top of the rest local rotation).
        pose.Local[0] = Quaternion.Concatenate(pose.Local[0], Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));
        Span<Matrix4x4> model = stackalloc Matrix4x4[2];
        Pose.ModelMatrices(skel, pose, model);
        var spineHead = model[1].Translation;
        Assert.Equal(0f, spineHead.X, 5);
        Assert.Equal(1.2f, spineHead.Y, 5);
        Assert.Equal(-0.1f, spineHead.Z, 5);
    }

    [Fact]
    public void A_clip_for_another_skeleton_is_refused_with_the_clip_path()
    {
        var skel = new Skeleton(["Hips", "Chest"], [-1, 0], [Matrix4x4.Identity, Matrix4x4.Identity]);
        var (root, local) = WlanimFixture.TwoFrames();
        var path = WlanimFixture.Temp(WlanimFixture.Build(WlanimFixture.TwoBones, WlanimFixture.TwoParents, root, local, false));
        var clip = AnimClip.Load(path);
        var e = Assert.Throws<AssetException>(() => skel.Require(clip, path));
        Assert.Equal(path, e.Path);
        Assert.Contains("Spine", e.Reason);
    }
}
