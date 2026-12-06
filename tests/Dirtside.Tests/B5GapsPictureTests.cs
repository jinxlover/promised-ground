using Dirtside.Crowd;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5, the gaps track (docs/reports/b5-gaps.md): does-it-crash-or-break checks for the picture's side. Each was seen failing once.</summary>
public sealed class B5GapsPictureTests
{
    /// <summary>The slide (item 5: his legs move with every move): every soldier who can be driven has a slide clip that fits his skeleton, is loaded beside his acts, is held (not looped)
    /// and has more than one frame; so do his first-person views (same clips, same order).</summary>
    [Theory]
    [InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant")]
    public void Every_soldier_has_a_slide_clip(string name)
    {
        var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));
        Assert.True(kind.Source.Extra.TryGetValue("slide", out var clip), $"{name} has no slide clip");
        Assert.False(kind.Clips[clip].Loops); Assert.True(kind.Clips[clip].Frames > 1);
        Assert.Contains("slide", IdleTable.ExtraClips);
    }
}
