using System.Numerics;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, item 22 (track supply): the research tree's Find box and its fit to the screen. Does-it-break checks only; each was seen failing once (docs/reports/b5-supply.md).</summary>
public class B5ResearchFindTests
{
    /// <summary>The game's own tree: "inserter" (what Automation opens) finds Automation, "rockets" finds Rocketry, a word nobody uses finds nothing, and clearing it lights nothing.</summary>
    [Fact]
    public void Find_matches_a_card_by_what_it_opens()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Works: false)); war.Step();
        var tree = new ResearchTree(); tree.Set(war.Makes, (s, size) => s.Length * size * 0.5f);
        Assert.True(tree.Search("INSERTER", war.Unlocks) > 0); Assert.Contains("automation", tree.Hits());
        Assert.True(tree.Search("rockets", war.Unlocks) > 0); Assert.Contains("rocketry", tree.Hits());
        Assert.True(tree.Search("repair dep", war.Unlocks) > 0); Assert.Contains("repair_depot", tree.Hits());
        Assert.Equal(0, tree.Search("zzqx", war.Unlocks)); Assert.Empty(tree.Hits());
        Assert.True(tree.ClearFind()); Assert.Empty(tree.Hits()); Assert.False(tree.ClearFind());
    }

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
