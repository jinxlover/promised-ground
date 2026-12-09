using System.Numerics;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, item 22 (track supply): the research tree's Find box and its fit to the screen. Does-it-break checks only; each was seen failing once (docs/reports/b5-supply.md).</summary>
public class B5ResearchFindTests
{
    /// <summary>Opening fits the whole tree in the window when it can, never below the least zoom; the cards never overlap at the new, closer steps (B4ResearchTreeTests checks that).</summary>
    [Fact]
    public void The_tree_fits_the_screen_when_it_opens()
    {
        (int, int)[] at = [(0, 0), (1, 0), (1, 1), (2, 3), (5, 2)];
        var (zoom, pan) = ResearchTree.Fit(at, new Vector2(1200, 700)); Assert.InRange(zoom, 0.45f, 1f); Assert.True(pan.X >= 12 && pan.Y >= 12);
        var whole = ResearchLayout.Place((5, 3)) + new Vector2(ResearchLayout.CardW, ResearchLayout.CardH); Assert.True(pan.X + whole.X * zoom <= 1200 - 11 && pan.Y + whole.Y * zoom <= 700 - 11, "the tree runs off the screen");
        var (narrow, edge) = ResearchTree.Fit(at, new Vector2(900, 2000)); Assert.True(edge.X >= 12 - 0.01f && edge.X + whole.X * narrow <= 900 - 12 + 0.01f, "no margin round a tree that fills the width");
        var (tiny, _) = ResearchTree.Fit(at, new Vector2(100, 100)); Assert.Equal(0.45f, tiny); var (none, _) = ResearchTree.Fit([], new Vector2(800, 600)); Assert.True(float.IsFinite(none));
    }
}
