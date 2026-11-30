using System.Numerics;
using WinterLine.Anim;
using WinterLine.Assets;

namespace WinterLine.Tests;

/// <summary>The clips in assets/anim (tools/blender/export_clips.py) against the skinned soldier they were made for.</summary>
public class ShippedClipTests
{
    static readonly string[] Clips =
        ["idle_ready", "run", "crouch_walk", "kneel_aim", "kneel_fire", "prone_aim", "prone_crawl", "to_prone", "from_prone", "dive", "throw_grenade"];
    static readonly string[] Loops = ["idle_ready", "run", "crouch_walk", "kneel_aim", "prone_aim", "prone_crawl"];

    static string ClipPath(string name) => Path.Combine(AssetFolder.Find(), "anim", name + ".wlanim");

    /// <summary>The skin of soldier_skinned.glb as GlbLoader reads it (joint names, parents, inverse binds).</summary>
    internal static Skeleton SkinnedSkeleton(string file = "soldier_skinned.glb") =>
        GlbLoader.Load(Path.Combine(AssetFolder.Find(), "models", file)).Skeleton!;

    [Fact]
    public void Every_clip_loads_and_matches_the_skinned_soldier()
    {
        var skeleton = SkinnedSkeleton();
        var skeletonB = SkinnedSkeleton("soldier_skinned_b.glb");
        Assert.Equal(skeleton.Names, skeletonB.Names);
        Assert.Equal("Hips", skeleton.Names[0]);
        Assert.Contains("Rifle", skeleton.Names);
        Assert.Equal("LeftHand", skeleton.Names[skeleton.Parents[Array.IndexOf(skeleton.Names, "Rifle")]]);
        foreach (var name in Clips)
        {
            var path = ClipPath(name);
            var clip = AnimClip.Load(path);
            skeleton.Require(clip, path);
            Assert.Equal(30f, clip.Fps);
            Assert.Equal(Loops.Contains(name), clip.Loops);
            Assert.True(clip.FrameCount >= 20, $"{name}: {clip.FrameCount} frames");
        }
    }

    [Fact]
    public void Clips_start_over_the_origin_and_locomotion_moves_forward_at_a_believable_speed()
    {
        foreach (var name in Clips)
        {
            var clip = AnimClip.Load(ClipPath(name));
            Assert.True(MathF.Abs(clip.Root[0].X) < 0.01f && MathF.Abs(clip.Root[0].Z) < 0.01f, $"{name} starts at {clip.Root[0]}");
        }
        var run = AnimClip.Load(ClipPath("run"));
        var crouch = AnimClip.Load(ClipPath("crouch_walk"));
        Assert.InRange(run.GroundSpeed, 2.0f, 4.0f);
        Assert.InRange(crouch.GroundSpeed, 0.5f, 1.5f);
        // Forward is +X: the cycle offset points along +X.
        Assert.True(run.CycleOffset.X > 0.9f * run.CycleOffset.Length(), $"run travels {run.CycleOffset}");
        Assert.True(crouch.CycleOffset.X > 0.9f * crouch.CycleOffset.Length());
        foreach (var still in new[] { "idle_ready", "kneel_aim", "prone_aim" })
            Assert.True(AnimClip.Load(ClipPath(still)).GroundSpeed < 0.02f, still);
    }

    [Fact]
    public void Aim_clips_point_the_rifle_along_plus_x_and_level()
    {
        // Rifle joint local points (tools/blender/export_clips.py, rifle_points.json): bore along local +Y.
        var muzzle = new Vector3(0f, 0.69f, 0.042f);
        var stock = new Vector3(0f, -0.37f, 0.02f);
        var skeleton = SkinnedSkeleton();
        var rifle = Array.IndexOf(skeleton.Names, "Rifle");
        var model = new Matrix4x4[skeleton.Names.Length];
        foreach (var name in new[] { "kneel_aim", "kneel_fire", "prone_aim" })
        {
            var clip = AnimClip.Load(ClipPath(name));
            var pose = new Pose(clip.Bones.Length);
            for (var f = 0; f < clip.FrameCount; f += 5)
            {
                Pose.Sample(clip, f / clip.Fps, pose);
                Pose.ModelMatrices(skeleton, pose, model);
                var d = Vector3.Transform(muzzle, model[rifle]) - Vector3.Transform(stock, model[rifle]);
                var yaw = MathF.Atan2(d.Z, d.X) * 180f / MathF.PI;
                var pitch = MathF.Atan2(d.Y, MathF.Sqrt(d.X * d.X + d.Z * d.Z)) * 180f / MathF.PI;
                Assert.True(MathF.Abs(yaw) < 4f, $"{name} frame {f}: aims {yaw:F1} degrees off +X");
                Assert.True(MathF.Abs(pitch) < 8f, $"{name} frame {f}: muzzle {pitch:F1} degrees off level");
            }
        }
    }

    [Fact]
    public void A_sampled_pose_puts_the_hips_at_the_root_and_the_feet_near_the_ground()
    {
        var skeleton = SkinnedSkeleton();
        var model = new Matrix4x4[skeleton.Names.Length];
        var foot = Array.IndexOf(skeleton.Names, "LeftFoot");
        foreach (var name in new[] { "idle_ready", "run", "kneel_aim" })
        {
            var clip = AnimClip.Load(ClipPath(name));
            var pose = new Pose(clip.Bones.Length);
            Pose.Sample(clip, 0.37f, pose);
            Pose.ModelMatrices(skeleton, pose, model);
            Assert.Equal(pose.Root, model[0].Translation);
            Assert.InRange(model[foot].Translation.Y, 0.02f, 0.45f);   // the ankle joint, never under the ground
        }
    }
}
