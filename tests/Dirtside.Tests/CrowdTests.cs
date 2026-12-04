using System.Numerics;
using Dirtside.Crowd;
using Dirtside.Sim;

namespace Dirtside.Tests;

public class CrowdTests
{
    private static CrowdKind Kind(string name, float radius, float height) =>
        CrowdKind.Bake(new KindInfo(name, Side.Bugs, false, radius, height, StandIn.Shells, StandIn.BugParts), CrowdInsect.Make(name, height), _ => { });

    /// <summary>A foot that is down moves back exactly as fast as the body moves on (the act's speed), so it doesn't slide.</summary>
    [Theory]
    [InlineData("bug_hurrier", 0.6f, 1.3f, Act.Run)]
    [InlineData("bug_shoveller", 1.6f, 2.4f, Act.Walk)]
    [InlineData("bug_bier", 4.5f, 6f, Act.Walk)]
    public void Planted_feet_do_not_slide(string name, float radius, float height, Act act)
    {
        var kind = Kind(name, radius, height); var play = kind.Acts[(int)act][0]; var clip = kind.Clips[play.Clip]; var worst = 0f; var planted = 0;
        foreach (var leg in new[] { "leg_l1", "leg_r1", "leg_l2", "leg_r2" })
        {
            var joint = Array.IndexOf(CrowdInsect.Joints, leg + "_c"); var rest = kind.JointAt[joint].Y;
            for (var f = 0; f + 1 < clip.Frames; f++)
            {
                var a = kind.At(clip.First + f, joint, kind.JointAt[joint]); var b = kind.At(clip.First + f + 1, joint, kind.JointAt[joint]); if (a.Y > rest + 0.0004f * height || b.Y > rest + 0.0004f * height) continue;
                planted++; worst = MathF.Max(worst, MathF.Abs((b.X - a.X) * clip.Fps + play.Speed) / play.Speed);
            }
        }
        Assert.True(planted >= clip.Frames, $"only {planted} planted frames"); Assert.True(worst < 0.04f, $"a planted foot slides by {worst:P0} of the speed");
    }

    /// <summary>docs/BODIES.md: a part takes whole triangles with it, and no vertex of it hangs on another part's joint.</summary>
    [Fact]
    public void A_part_comes_off_whole()
    {
        foreach (var lod in Kind("bug_hurrier", 0.6f, 1.3f).Lods)
        {
            Assert.Equal(12, lod.Points.Select(p => p.Part).Where(p => p != 255).Distinct().Count());
            for (var i = 0; i < lod.Indices.Length; i += 3) Assert.True(lod.Points[lod.Indices[i]].Part == lod.Points[lod.Indices[i + 1]].Part && lod.Points[lod.Indices[i]].Part == lod.Points[lod.Indices[i + 2]].Part);
            foreach (var p in lod.Points) Assert.Equal(255u, (p.Weights & 255) + (p.Weights >> 8 & 255) + (p.Weights >> 16 & 255) + (p.Weights >> 24));
        }
    }

    [Fact]
    public void Reordering_keeps_every_triangle()
    {
        uint[] grid = [.. Enumerable.Range(0, 400).SelectMany(q => { var a = (uint)(q / 20 * 21 + q % 20); return new[] { a, a + 1, a + 22, a, a + 22, a + 21 }; })];
        static string Key(uint[] i, int t) => string.Join(",", i.Skip(t).Take(3).Order()); static string[] All(uint[] i) => [.. Enumerable.Range(0, i.Length / 3).Select(t => Key(i, t * 3)).Order(StringComparer.Ordinal)];
        Assert.Equal(All(grid), All(CrowdLod.Reorder(grid, 441)));
    }
}
