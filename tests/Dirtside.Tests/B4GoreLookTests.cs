using System.Numerics;
using Dirtside.Anim;
using Dirtside.Crowd;
using Dirtside.Gore;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4, gore-look (item 6), crash checks only: a torn body is hidden only above Off and never while carried; every man has the one parts list, his
/// limb stand-ins and the baked thrown falls; the thrown-body arithmetic allocates nothing.</summary>
public class B4GoreLookTests
{
    [Fact]
    public void A_torn_body_is_hidden_only_above_Off_and_never_while_carried()
    {
        Assert.False(CrowdPart.HidesTorn(true, true, false, 0)); Assert.False(CrowdPart.HidesTorn(true, true, false, 1)); Assert.True(CrowdPart.HidesTorn(true, true, false, 2));
        Assert.False(CrowdPart.HidesTorn(true, true, true, 2)); Assert.False(CrowdPart.HidesTorn(false, true, false, 2)); Assert.False(CrowdPart.HidesTorn(true, false, false, 2));
        Assert.Equal(0, CrowdPart.Broken(0, true, 0b1111, 0b11, 0b100)); Assert.Equal(0b1111 | 0b100, CrowdPart.Broken(1, true, 0b1111, 0b11, 0b100));
        // Review: at Less a torn body keeps its plates (the gore throws only limbs and head there); at Full they go.
        Assert.Equal(0b0011 | 0b100, CrowdPart.Broken(1, true, 0b1111, 0b11, 0b100, 0b1100)); Assert.Equal(0b1111 | 0b100, CrowdPart.Broken(2, true, 0b1111, 0b11, 0b100, 0b1100));
    }

    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant"), InlineData("worker"), InlineData("colonist")]
    public void Every_man_has_the_parts_list_limbs_and_thrown_falls(string name)
    {
        var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));
        Assert.Equal(GorePart.ManParts, kind.PartNames); Assert.All(kind.PartJoint, j => Assert.True(j >= 0));
        var clips = ThrownClips.Names.Select(n => kind.Source.Extra.TryGetValue(n, out var c) ? c : -1).ToArray(); Assert.All(clips, c => Assert.True(c >= 0));
        for (var a = 0f; a < MathF.Tau; a += 0.3f) foreach (var speed in new[] { 1f, 5f, 9f }) Assert.Contains(CrowdPart.ThrownWay(clips, new Vector2(MathF.Sin(a), MathF.Cos(a)), 0.7f, speed, 0.2f), clips);
        // v0.1.2 (humans W5): his limbs are cut from his own body (<body>.gore.glb, NoStandInsTests), none is built in code
        var gore = Dirtside.Assets.GlbLoader.Load(Path.Combine(Dirtside.Assets.AssetFolder.Find(), "models", (CrowdKind.DrawnAs.TryGetValue(name, out var like) ? like : name) + ".gore.glb"));
        foreach (var s in new[] { "arm_l", "arm_r", "leg_l", "leg_r", "head", "halves" }) Assert.Contains(gore.Nodes, n => n.Name == s && n.Parts.Count > 0);
    }

    [Fact]
    public void Thrown_bodies_cost_no_garbage()
    {
        var info = new KindInfo("bug_hurrier", Side.Bugs, false, 0.6f, 1.3f, ["plain"], StandIn.BugParts); string[] parts = [.. StandIn.BugParts]; int[] clips = [3, 4, 5, 6, 7, 8];
        void Run(int n)
        {
            var at = new Vector3(1, 2, 3); var turn = Quaternion.Identity; var sum = 0;
            for (var i = 0; i < n; i++)
            {
                CrowdPart.Tumble(ref at, ref turn, new Vector3(0, 0.9f, 0), Vector3.UnitX, i * 0.01f); sum += CrowdPart.ThrownWay(clips, Vector2.UnitX, i * 0.1f, i % 10, 0.5f) + CrowdPart.ThrownLimb(i, 1, 0, parts);
                sum += CrowdPart.Broken(2, i % 2 == 0, CrowdPart.Shreds(i, parts.Length), 0, 0) + (CrowdPart.Sheds(i, i % parts.Length, info, 0.6f) ? 1 : 0) + (CrowdPart.HidesTorn(true, true, false, 2) ? 1 : 0);
            }
            Assert.True(sum != int.MinValue && float.IsFinite(at.X));
        }
        Run(100); var before = GC.GetAllocatedBytesForCurrentThread(); Run(20000); Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
