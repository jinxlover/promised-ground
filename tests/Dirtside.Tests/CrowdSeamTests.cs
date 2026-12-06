using Dirtside.Crowd;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5 (fp W1, item 5: the long dark streaks), crash checks only. After loading, every triangle of every man belongs wholly to one part, so a lost limb takes its seam
/// triangles with it instead of stretching them from the body to the point the shader throws lost corners to; and a seam goes with the limb, never the body.</summary>
public class CrowdSeamTests
{
    private static CrowdKind Load(string name) => CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));

    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant"), InlineData("worker")]
    public void Every_triangle_belongs_to_one_part(string name)
    {
        var kind = Load(name); var seams = 0;
        foreach (var (lod, d) in kind.Lods.Select((l, d) => (l, d)))
            for (var t = 0; t + 2 < lod.Indices.Length; t += 3)
            {
                uint a = lod.Points[lod.Indices[t]].Part, b = lod.Points[lod.Indices[t + 1]].Part, c = lod.Points[lod.Indices[t + 2]].Part;
                Assert.True(a == b && b == c, $"{name} level {d}: triangle {t / 3} has corners in parts {a}, {b}, {c}: a lost limb would stretch it into a streak");
                if (a != 255) seams++;
            }
        Assert.True(seams > 0, $"{name}: no triangle goes with a limb at all");
    }

    [Fact]
    public void A_seam_goes_with_the_limb()
    {
        Assert.Equal(3u, CrowdLod.SeamPart(255, 3, 255)); Assert.Equal(3u, CrowdLod.SeamPart(3, 255, 3)); Assert.Equal(2u, CrowdLod.SeamPart(2, 5, 255)); Assert.Equal(5u, CrowdLod.SeamPart(5, 2, 5));
    }
}
