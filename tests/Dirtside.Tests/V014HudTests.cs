using System.Numerics;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.4, track hud (note 3): does-it-break checks only, each well under a second, each seen failing once with its part broken on purpose (docs/reports/v014-hud.md).
/// A health bar shows only with Alt held and only for a group in hand (never from hurt, hover or being a vehicle); bars that would touch are moved apart.</summary>
public class V014HudTests
{
    private static GroupInfo G(GroupKind kind, int able = 5, int full = 10) => new(1, Side.Humans, kind, 0, 0, 0, 0, able, full, 1, 1, true, "Holding");

    [Fact]
    public void A_bar_shows_only_with_Alt_held_and_only_for_a_group_in_hand()
    {
        foreach (var kind in (GroupKind[])[GroupKind.Squad, GroupKind.Engineers, GroupKind.Vehicle, GroupKind.Howitzers, GroupKind.Mortars, GroupKind.Plough])
        {
            Assert.False(Commands.BarShows(false, true, G(kind)), $"{kind}: a bar without Alt");
            Assert.False(Commands.BarShows(true, false, G(kind, 1)), $"{kind}: a bar for a hurt group not in hand");
            Assert.True(Commands.BarShows(true, true, G(kind)), $"{kind}: no bar with Alt held and the group in hand");
        }
        Assert.False(Commands.BarShows(true, true, G(GroupKind.Squad, 0)), "a bar for a group with nobody left");
    }

    [Fact]
    public void Bars_that_would_touch_are_moved_until_none_overlap()
    {
        var size = new Vector2(34, 4); const float gap = 3;
        Span<Vector2> at = [new(100, 200), new(100, 200), new(110, 202), new(90, 205), new(400, 200), new(120, 209)]; Span<int> order = stackalloc int[at.Length];
        var far = at[4]; Commands.SpreadBars(at, order, size, gap);
        for (var i = 0; i < at.Length; i++) for (var j = i + 1; j < at.Length; j++)
            Assert.False(MathF.Abs(at[i].X - at[j].X) < size.X + gap && MathF.Abs(at[i].Y - at[j].Y) < size.Y + gap, $"bars {i} and {j} overlap at {at[i]} and {at[j]}");
        Assert.Equal(far, at[4]); // one far from the rest stays where it was
        for (var i = 0; i < at.Length; i++) Assert.True(at[i].Y >= 200, "a bar moved up, over the rings");
    }
}
