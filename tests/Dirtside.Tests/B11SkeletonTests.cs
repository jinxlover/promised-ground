using System.Numerics;
using System.Text.Json;
using Dirtside.Anim;
using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Sim;
using Xunit;
using Xunit.Abstractions;

namespace Dirtside.Tests;

/// <summary>
/// B11 step 1 (v0.1.2, Mixamo moves on a better skeleton): crash checks only. Every human model is on the one 39-joint skeleton laid out as Mixamo's
/// (tools/mixamo/skeleton.json), every human clip fits it, every man loads every clip and every extra (the loader skips a broken extra without a word),
/// moving acts have a speed, gore parts and the ragdoll know the new joints. Each was seen failing once (docs/reports/v012-mixamo.md).
/// </summary>
public class B11SkeletonTests(ITestOutputHelper output)
{
    private static readonly string[] Men = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "worker"];
    private static readonly string[] Models = [.. Men, "soldier_rifle.fp", "soldier_rifle.legs", "soldier_skinned", "soldier_skinned_b"];

    /// <summary>Mixamo's names and chains, in the order the files keep them.</summary>
    internal static readonly string[] Layout = Build();

    private static string[] Build()
    {
        string[] arm = ["Shoulder", "Arm", "ArmTwist", "ForeArm", "ForeArmTwist", "Hand", "HandThumb1", "HandThumb2", "HandIndex1", "HandIndex2", "HandMiddle1", "HandMiddle2"];
        return ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head", .. arm.Select(b => "Left" + b), "Rifle", .. arm.Select(b => "Right" + b),
            .. new[] { "Left", "Right" }.SelectMany(s => new[] { "UpLeg", "Leg", "Foot", "ToeBase" }.Select(b => s + b))];
    }

    private static string Models_(string name) => Path.Combine(AssetFolder.Find(), "models", name + ".glb");

    private static Skeleton Skin(string name) => GlbLoader.Load(Models_(name)).Skeleton ?? throw new InvalidOperationException($"{name} has no skin");

    [Fact]
    public void Every_human_model_is_on_the_one_39_joint_Mixamo_skeleton()
    {
        var reference = Skin("soldier_skinned");
        foreach (var name in Models)
        {
            var s = Skin(name); string Parent(string joint) => s.Names[s.Parents[Array.IndexOf(s.Names, joint)]];
            Assert.Equal(Layout, s.Names);
            Assert.InRange(s.Names.Length, 1, 48);   // the crowd draws up to 48 joints a man (docs/BODIES.md)
            foreach (var side in new[] { "Left", "Right" })
            {
                // twist joints are leaves under their own bone, so the arm chain, the ragdoll and the gore parts keep Mixamo's parents
                Assert.Equal(side + "Arm", Parent(side + "ArmTwist")); Assert.Equal(side + "ForeArm", Parent(side + "ForeArmTwist"));
                Assert.DoesNotContain(Array.IndexOf(s.Names, side + "ArmTwist"), s.Parents); Assert.DoesNotContain(Array.IndexOf(s.Names, side + "ForeArmTwist"), s.Parents);
                Assert.Equal(side + "Arm", Parent(side + "ForeArm")); Assert.Equal(side + "ForeArm", Parent(side + "Hand"));
            }
            Assert.Equal("LeftHand", Parent("Rifle"));
            Assert.Equal(reference.Parents, s.Parents);
            for (var j = 0; j < s.Names.Length; j++)
                Assert.True(Near(reference.InverseBind[j], s.InverseBind[j]), $"{name}: joint {s.Names[j]} is bound somewhere else than in soldier_skinned");
        }
    }

    private static bool Near(Matrix4x4 a, Matrix4x4 b)
    {
        for (var r = 0; r < 4; r++) for (var c = 0; c < 4; c++) if (MathF.Abs(a[r, c] - b[r, c]) > 1e-4f) return false;
        return true;
    }

    [Fact]
    public void Every_human_clip_on_disk_fits_the_skeleton()
    {
        var skin = Skin("soldier_rifle"); var n = 0;
        foreach (var path in Directory.GetFiles(Path.Combine(AssetFolder.Find(), "anim"), "*.wlanim").Where(p => !Path.GetFileName(p).StartsWith("bug_", StringComparison.Ordinal)))
        {
            var clip = AnimClip.Load(path); skin.Require(clip, path); n++;
            Assert.InRange(clip.FrameCount, 1, AnimClip.MaxFrames - 1);
        }
        Assert.True(n > 90, $"only {n} human clips found");
    }

    [Fact]
    public void Every_man_loads_every_clip_his_body_names_and_every_extra()
    {
        foreach (var name in Men)
        {
            var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s)); var src = kind.Source;
            var anim = Path.Combine(AssetFolder.Find(), "anim");
            foreach (var extra in IdleTable.ExtraClips.Concat(ThrownClips.Names))
            {
                // a file that is there must load (the loader skips a broken one without a word); a soldier must have every one (the worker never slides)
                var there = File.Exists(Path.Combine(anim, $"{name}_{extra}.wlanim")) || !IdleTable.OwnOnly.Contains(extra) && File.Exists(Path.Combine(anim, $"{extra}.wlanim"));   // step 2: some extras come only from his own files
                if (there || name.StartsWith("soldier_", StringComparison.Ordinal))
                    Assert.True(src.Extra.ContainsKey(extra), $"{name}: the extra clip '{extra}' did not load (the loader skips it without a word)");
            }
            Assert.InRange(src.Clips.Length + 1, 1, 255);   // clip numbers are bytes
            foreach (var (act, play) in src.Acts.Where(a => a.Key.TrimEnd('1', '2', '3', '4', '5', '6', '7', '8', '9') is "Walk" or "Run" or "Crawl" or "Carry"))
                Assert.True((play.Speed > 0 ? play.Speed : src.Clips[play.Clip].GroundSpeed) > 0.05f, $"{name}: {act} has no speed (an in-place clip with no speed in its body.json)");
            var frames = src.Clips.Sum(c => c.FrameCount);
            output.WriteLine($"{name}: {src.Clips.Length} clips, {frames} frames x {Layout.Length} joints x 48 bytes = {frames * Layout.Length * 48 / 1024} KB of bone rows");
        }
    }

    [Fact]
    public void Gore_parts_name_real_joints_and_each_arm_takes_its_new_joints_with_it()
    {
        foreach (var name in Models.Where(m => !m.StartsWith("soldier_skinned", StringComparison.Ordinal)))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "models", name + ".body.json")));
            var parts = doc.RootElement.GetProperty("parts"u8).EnumerateArray().ToDictionary(p => p.GetProperty("name"u8).GetString()!, p => p.GetProperty("joints"u8).EnumerateArray().Select(j => j.GetString()!).ToArray());
            foreach (var (part, joints) in parts)
                foreach (var j in joints) Assert.True(Layout.Contains(j), $"{name}: part {part} names '{j}', which the skeleton lacks");
            foreach (var (part, side) in new[] { ("arm_l", "Left"), ("arm_r", "Right") })
            {
                Assert.Equal(side + "Arm", parts[part][0]);   // the joint a lost arm is cut at
                foreach (var b in new[] { "ArmTwist", "ForeArmTwist", "HandThumb2", "HandMiddle1", "HandMiddle2" }) Assert.Contains(side + b, parts[part]);
            }
        }
    }

    [Fact]
    public void The_ragdoll_carries_every_new_joint_on_its_own_limb()
    {
        var s = Skin("soldier_rifle"); var owners = Ragdoll.Owners(s);
        string Body(string joint) => Ragdoll.Bodies[owners[Array.IndexOf(s.Names, joint)]].Bone;
        foreach (var side in new[] { "Left", "Right" })
        {
            Assert.Equal(side + "Arm", Body(side + "ArmTwist")); Assert.Equal(side + "ForeArm", Body(side + "ForeArmTwist"));
            foreach (var f in new[] { "HandThumb2", "HandMiddle1", "HandMiddle2" }) Assert.Equal(side + "ForeArm", Body(side + f));
        }
        var stand = AnimClip.Load(Path.Combine(AssetFolder.Find(), "anim", "soldier_rifle_idle.wlanim"));
        var fall = ThrownClips.Bake(s, stand, 0.4f, 0, 7); s.Require(fall, "thrown_back (baked here)");
        Assert.True(fall.FrameCount > 10);
    }
}
