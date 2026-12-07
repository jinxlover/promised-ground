using System.Reflection;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4, workers-dig (items 11, 12), crash checks only: the worker loads from his own files and carries no gun, the colonist is drawn as a worker, every soldier and the worker
/// dig with their own clip, the rifle put away while digging is never a wound, work.json loads, and the crowd shader (the smock's own paint zone) still compiles.</summary>
public class B4WorkerLookTests
{
    private static CrowdKind Load(string name) => CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));

    [Theory, InlineData("worker"), InlineData("colonist")]
    public void The_worker_wears_his_own_files_and_no_gun(string name)
    {
        var kind = Load(name); Assert.EndsWith("worker.glb", kind.Source.Model.Path);
        Assert.True(kind.RifleBit >= 0, "the worker has no rifle part to put the shovel's joint in"); Assert.Equal(1 << kind.RifleBit, kind.StowedAlways);
        foreach (var lod in kind.Lods) Assert.DoesNotContain(lod.Points, p => p.Part == kind.RifleBit); // no vertex hangs on the Rifle joint: nothing in his hands
        Assert.Equal(new Vector4Check(0.62f, 0.60f, 0.55f, 1), new Vector4Check(kind.Source.Coat!.Own.X, kind.Source.Coat.Own.Y, kind.Source.Coat.Own.Z, kind.Source.Coat.Own.W)); // the smock's own zone, pale
    }

    private readonly record struct Vector4Check(float X, float Y, float Z, float W);

    [Theory, InlineData("worker"), InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant")]
    public void Digging_plays_his_own_dig_clip(string name)
    {
        var kind = Load(name); Assert.True(kind.Source.Acts.TryGetValue("Dig", out var dig), $"{name} has no Dig act");
        Assert.Equal(dig.Clip, kind.Acts[(int)Act.Dig][0].Clip); Assert.True(kind.Clips[dig.Clip].Loops); Assert.InRange(kind.Clips[dig.Clip].Length, 1.5f, 1.7f);
    }

    /// <summary>The rifle goes into Stowed while he digs, never into Lost; and even counted as lost it is no limb, so he would not sag.</summary>
    [Fact]
    public void A_stowed_rifle_is_never_a_wound()
    {
        var kind = Load("soldier_rifle"); Assert.Equal(1 << kind.RifleBit, CrowdPart.StowedFor(kind, Act.Dig)); Assert.Equal(0, CrowdPart.StowedFor(kind, Act.Idle)); Assert.Equal(0, CrowdPart.StowedFor(kind, Act.Aim)); Assert.Equal(1 << kind.RifleBit, CrowdPart.StowedFor(kind, Act.Work)); // v0.1.2 (B11): Work is a Mixamo move with both hands busy
        var sag = typeof(CrowdPart).GetMethod("Sag", BindingFlags.NonPublic | BindingFlags.Static)!; Assert.Equal(System.Numerics.Vector3.Zero, (System.Numerics.Vector3)sag.Invoke(null, [kind, (ushort)(1 << kind.RifleBit)])!);
    }

    [Fact]
    public void Work_json_loads()
    {
        var said = new List<string>(); var w = WorkLooks.Load(Path.Combine(Dirtside.Assets.AssetFolder.Find(), "anim", "work.json"), said.Add);
        Assert.Empty(said); Assert.Equal(160, w.ToolFar); Assert.True(w.Throw > w.Drive && w.Throw < w.Loop);
    }

    [Fact]
    public void The_crowd_shader_compiles()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = ["crowd.frag", null];
        var bytes = (byte[])spirv.Invoke(null, args)!; Assert.True(bytes.Length > 1000);
    }
}
