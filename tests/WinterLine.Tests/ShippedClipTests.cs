using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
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

    /// <summary>The skin of soldier_skinned.glb read straight from the file (joint names, parents, inverse binds).</summary>
    internal static Skeleton SkinnedSkeleton(string file = "soldier_skinned.glb")
    {
        var bytes = File.ReadAllBytes(Path.Combine(AssetFolder.Find(), "models", file));
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
        var json = JsonNode.Parse(Encoding.UTF8.GetString(bytes, 20, jsonLength))!;
        var binStart = 20 + jsonLength + 8;
        var nodes = json["nodes"]!.AsArray();
        var skin = json["skins"]![0]!;
        var joints = skin["joints"]!.AsArray().Select(j => (int)j!).ToArray();
        var parentOf = new Dictionary<int, int>();
        for (var i = 0; i < nodes.Count; i++)
            foreach (var c in nodes[i]!["children"]?.AsArray() ?? [])
                parentOf[(int)c!] = i;
        var names = joints.Select(j => (string)nodes[j]!["name"]!).ToArray();
        var parents = joints.Select(j => parentOf.TryGetValue(j, out var p) ? Array.IndexOf(joints, p) : -1).ToArray();
        var acc = json["accessors"]![(int)skin["inverseBindMatrices"]!]!;
        var view = json["bufferViews"]![(int)acc["bufferView"]!]!;
        var at = binStart + ((int?)view["byteOffset"] ?? 0) + ((int?)acc["byteOffset"] ?? 0);
        var ibm = new Matrix4x4[joints.Length];
        for (var k = 0; k < joints.Length; k++)
        {
            // glTF stores column-major; read in order it fills System.Numerics' row-vector layout (translation in M41..M43).
            var f = new float[16];
            for (var e = 0; e < 16; e++)
                f[e] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(at + (k * 16 + e) * 4));
            ibm[k] = new Matrix4x4(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]);
        }
        return new Skeleton(names, parents, ibm);
    }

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
