using System.Numerics;
using System.Reflection;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5 (fp W1: first-person arms and legs, the Engineers' kit), crash checks only. The held view finds a rifle to hold and its clips; placing it and the legs view for many
/// frames of every move makes no garbage and nothing that is not a number, looking straight up or down too; down the sights the front sight is on the middle of the screen; every
/// piece of every man's kit stays below his head; the changed crowd shaders compile.</summary>
public class HeldViewTests
{
    private static CrowdKind Load(string name) => CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));
    private static readonly string[] Men = ["soldier_rifle", "soldier_gunner", "soldier_flame", "soldier_sergeant", "soldier_officer", "worker"];

    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_officer"), InlineData("soldier_launcher")]
    public void The_hands_have_a_rifle_and_clips(string name)
    {
        var kind = Load(name); var rig = HeldRig.Of(kind); Assert.True(rig.Ok, $"{name}: nothing to hold");
        Assert.NotEqual(0, Crowd.CrowdPass.HeldParts(kind));
        foreach (var p in new[] { rig.Aim, rig.Fire, rig.Reload, rig.Run }) Assert.InRange(p.Clip, 0, kind.Clips.Length - 1);
        Assert.InRange(rig.Muzzle, 0.2f, 1.5f); Assert.InRange(rig.Forward.Length(), 0.99f, 1.01f);
    }

    [Fact]
    public void Holding_and_the_legs_make_no_garbage_and_stay_numbers()
    {
        var kind = Load("soldier_rifle"); var rig = HeldRig.Of(kind); var h = new BattleData.HeldData(Hip: [0.18f, -0.2f, 0.35f], Sights: [0, -0.08f, 0.25f]); var feel = new HeldFeel();
        var head = Array.IndexOf(kind.Source.Model.Skeleton!.Names, "Head"); var eye = new Vector3(10, 1.65f, -4);
        HeldHands Hands(int f) => new()
        {
            On = true, Body = 1, EyeX = 10, EyeY = 1.65f, EyeZ = -4, Yaw = f * 0.05f, Pitch = f % 50 == 0 ? 1.5707f : f % 50 == 1 ? -1.5707f : MathF.Sin(f * 0.1f) * 1.4f,
            Ads = f / 25 % 2 == 1, Sprint = f / 40 % 3 == 2, Speed = f / 40 % 3 == 2 ? 4.6f : f / 10 % 2 == 0 ? 1.7f : 0, Slide = f % 70 > 60 ? (70 - f % 70) / 10f : 0, Reload = f % 90 > 70 ? (f % 90 - 70) / 20f : 0, Shots = f / 7,
        };
        void Frame(int f)
        {
            var hands = Hands(f); var fwd = HeldView.DirectForward(hands.Yaw, hands.Pitch);
            // Messages are made only on failure: the check itself must make no garbage.
            if (!HeldView.Pose(kind, rig, h, hands, ref feel, eye, fwd, 1 / 60f, out var body, out var sight)) Assert.Fail($"frame {f}: no pose");
            var v = body.Place + body.OldPlace + body.Pose + new Vector4(body.Turn.X, body.Turn.Y, body.Turn.Z, body.Turn.W) + new Vector4(sight, 0); if (!float.IsFinite(v.X + v.Y + v.Z + v.W)) Assert.Fail($"frame {f}: not a number");
            var (at, turn) = CrowdPart.LegsPlace(kind, head, kind.Clips[rig.Run.Clip].First, new Vector3(10, 0, -4), Vector3.UnitY, 1, hands, h, 0, 0);
            if (!float.IsFinite(at.X + at.Y + at.Z + turn.W)) Assert.Fail($"frame {f}: the legs are not a number");
            if (Vector3.Distance(at, eye) >= 3) Assert.Fail($"frame {f}: the body is {Vector3.Distance(at, eye):0.0} m from the eye");
        }
        for (var f = 0; f < 200; f++) Frame(f); // warm
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var f = 200; f < 500; f++) Frame(f); var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(made == 0, $"{made} bytes in 300 frames of the held view and the legs");
    }

    [Fact]
    public void Down_the_sights_the_front_sight_is_on_the_middle()
    {
        var kind = Load("soldier_rifle"); var rig = HeldRig.Of(kind); var h = new BattleData.HeldData(Hip: [0.18f, -0.2f, 0.35f], Sights: [0, -0.08f, 0.25f], Breath: 0, Lag: 0); var feel = new HeldFeel();
        var eye = new Vector3(3, 2, 5); var fwd = Vector3.Normalize(new Vector3(0.4f, -0.2f, 1)); var hands = new HeldHands { On = true, Ads = true, Yaw = MathF.Atan2(fwd.X, fwd.Z), Pitch = MathF.Asin(fwd.Y) };
        Vector3 sight = default; for (var f = 0; f < 60; f++) HeldView.Pose(kind, rig, h, hands, ref feel, eye, fwd, 1 / 60f, out _, out sight);
        var clip = Vector4.Transform(new Vector4(sight, 1), HeldView.Lens(eye, fwd, 16 / 9f, h)); var px = new Vector2(clip.X / clip.W * 960, clip.Y / clip.W * 540);
        Assert.True(clip.W > 0 && px.Length() <= 1, $"the front sight is {px.X:0.0}, {px.Y:0.0} pixels from the middle of 1920 x 1080");
    }

    [Fact]
    public void Every_piece_of_kit_stays_below_the_head()
    {
        var said = new List<string>(); var w = WorkLooks.Load(Path.Combine(Dirtside.Assets.AssetFolder.Find(), "anim", "work.json"), said.Add); Assert.Empty(said);
        Assert.Contains(w.Kit, p => p.Name.StartsWith("tool", StringComparison.Ordinal)); Assert.Contains(w.Kit, p => p.Name.StartsWith("pick", StringComparison.Ordinal)); Assert.Contains(w.Kit, p => p.Name == "sandbags"); Assert.Contains(w.Kit, p => p.Name == "cutters");
        foreach (var name in Men)
        {
            var kind = Load(name); var head = Array.IndexOf(kind.Source.Model.Skeleton!.Names, "Head"); Assert.True(head >= 0, $"{name} has no head"); var top = kind.JointAt[head].Y - 0.05f;
            foreach (var p in w.Kit) Assert.True(p.Top <= top, $"{name}: the {p.Name} reaches {p.Top:0.00} m, above {top:0.00} m (0.05 m under the head)");
        }
        Assert.InRange(w.HaftLong + w.BladeLong, 0.4f, 0.9f); // a short folding tool, not the long trench shovel
    }

    /// <summary>A man's first-person models (approved by the owner 6 Dec 2026: tools/blender/humans/build_fp.py) are there, load, play his clips and keep his parts; the arms can be held.
    /// A clip count that differs from his (an act added to his body.json and not to theirs) would make the game fall back to his own body, so it fails here.</summary>
    /// v0.1.2 (humans W5, B4 stand-in 12): every kind of soldier that can be driven has them; the riflemen with another weapon use the rifleman's legs. The held laser or tube is part of
    /// the arms (more than one material), and its own texture sets are there (own.&lt;set&gt;@&lt;model&gt;).
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant"), InlineData("soldier_officer"), InlineData("soldier_marksman"), InlineData("soldier_shortgun"), InlineData("soldier_launcher")]
    public void First_person_models_load_when_they_are_there(string name)
    {
        var man = Load(name);
        foreach (var ending in CrowdKind.SameBody.ContainsKey(name) ? new[] { ".fp" } : [".fp", ".legs"])
        {
            Assert.True(File.Exists(Path.Combine(Dirtside.Assets.AssetFolder.Find(), "models", name + ending + ".glb")), $"{name}{ending}.glb is missing: the approved first-person art is not in");
            var view = Load(name + ending); Assert.Equal(man.Clips.Length, view.Clips.Length); Assert.Equal(man.PartNames, view.PartNames); Assert.Equal(man.Joints, view.Joints);
            if (ending == ".fp") Assert.True(HeldRig.Of(view).Ok, "the first-person arms have no rifle to hold");
            else Assert.DoesNotContain(view.Lods[0].Points, p => p.Part == Array.IndexOf(view.PartNames, "head")); // no head
            if (ending == ".fp" && name != "soldier_flame") Assert.True(view.Source.Model.Materials.Count > 1, $"{name}.fp holds nothing (no laser or tube on the Rifle joint)");
            foreach (var m in view.Source.Model.Materials.Select(m => Dirtside.Render.MeshPass.OwnSetName(m.Name)).OfType<string>())
                Assert.True(File.Exists(Path.Combine(Dirtside.Render.MeshPass.OwnSetFolder(view.Source.Model, m), "Diffuse.png")), $"{name}{ending}: own set {m} has no textures");
        }
    }

    [Theory, InlineData("crowd.frag"), InlineData("crowd.vert"), InlineData("crowd_velocity.vert"), InlineData("crowd_depth.vert")]
    public void The_crowd_shaders_compile(string shader)
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = [shader, null];
        Assert.True(((byte[])spirv.Invoke(null, args)!).Length > 500);
    }
}
