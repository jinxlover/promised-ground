using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, track bands (item 6): squads of one kind joined into one band, and parted again. Code checks only: nothing here is about balance.</summary>
public class B3BandTests : IDisposable
{
    private static readonly SaveInfo Info = new("test", "own", new DateTime(2026, 12, 5), 1, "", "test");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside band tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private static BattleSim War(int squads, int engineers = 0) => BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: squads, Bugs: 120),
        BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = engineers, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0 }));
    private static GroupInfo[] Groups(BattleSim s, GroupKind kind) { var g = new GroupInfo[512]; var n = s.CopyGroups(g); return g[..n].Where(v => v.Kind == kind && v.Side == Side.Humans && v.Able > 0).ToArray(); }
    private static void Steps(BattleSim s, int n) { for (var i = 0; i < n; i++) s.Step(); }

    /// <summary>Four rifle squads joined are one group: the men summed, Squads 4, every man's group the head. Part gives the four back.</summary>
    [Fact]
    public void JoinedSquadsAreOneGroupAndPartGivesThemBack()
    {
        using var s = War(4); Steps(s, 20); var four = Groups(s, GroupKind.Squad); Assert.Equal(4, four.Length); var head = four.Min(g => g.Number); var men = four.Sum(g => g.Able);
        foreach (var g in four) if (g.Number != head) s.Give(new Order(OrderKind.Join, head, What: g.Number));
        var one = Groups(s, GroupKind.Squad); Assert.Single(one); Assert.Equal(head, one[0].Number); Assert.Equal(men, one[0].Able); Assert.Equal(4, one[0].Squads);
        var band = new int[8]; Assert.Equal(4, s.CopyBand(four[^1].Number, band));
        foreach (ref readonly var b in s.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead && s.GroupOf(b.Id) is >= 0 and var g && four.Any(f => f.Number == g)) Assert.Equal(head, g);
        Steps(s, 40); Assert.Single(Groups(s, GroupKind.Squad)); // tidying keeps a sound band
        s.Give(new Order(OrderKind.Part, four[^1].Number)); var back = Groups(s, GroupKind.Squad); Assert.Equal(4, back.Length); Assert.All(back, g => Assert.Equal(1, g.Squads)); Assert.Equal(men, back.Sum(g => g.Able));
    }

    /// <summary>A head that stands stays head: squads from lower slots joined into a higher one keep the higher number as the band's card after tidying.</summary>
    [Fact]
    public void AStandingHeadKeepsItsNumber()
    {
        using var s = War(3); Steps(s, 20); var three = Groups(s, GroupKind.Squad); var head = three.Max(g => g.Number); foreach (var g in three) if (g.Number != head) s.Give(new Order(OrderKind.Join, head, What: g.Number));
        Steps(s, 45); var one = Groups(s, GroupKind.Squad); Assert.Single(one); Assert.Equal(head, one[0].Number); Assert.Equal(3, one[0].Squads);
    }

    /// <summary>Same trade only: Engineers can't join rifle squads, either way round.</summary>
    [Fact]
    public void EngineersCantJoinSoldiers()
    {
        using var s = War(1, engineers: 1); Steps(s, 20); var rifles = Groups(s, GroupKind.Squad)[0].Number; var engineers = Groups(s, GroupKind.Engineers)[0].Number;
        s.Give(new Order(OrderKind.Join, rifles, What: engineers)); s.Give(new Order(OrderKind.Join, engineers, What: rifles));
        var band = new int[8]; Assert.Equal(0, s.CopyBand(rifles, band)); Assert.Equal(0, s.CopyBand(engineers, band)); Assert.All(Groups(s, GroupKind.Squad).Concat(Groups(s, GroupKind.Engineers)), g => Assert.Equal(1, g.Squads));
    }

    /// <summary>A band's move: every man has a post, at least 1 m from every other, and the posts are the ghosts shown before the order. The band is still one after saving and loading.</summary>
    [Fact]
    public void ABandMovesAsOneShapeAndIsSaved()
    {
        using var s = War(3); Steps(s, 20); var three = Groups(s, GroupKind.Squad); var head = three.Min(g => g.Number); foreach (var g in three) if (g.Number != head) s.Give(new Order(OrderKind.Join, head, What: g.Number));
        var band = Groups(s, GroupKind.Squad).Single(); var to = new Vector2(band.X, band.Z) + new Vector2(40, 10); var go = new Order(OrderKind.Move, head, to.X, to.Y);
        var ghosts = new PostGuess[256]; var n = s.CopyPosts(go, ghosts); Assert.Equal(band.Able, n);
        s.Give(go); var going = new PostGuess[256]; Assert.Equal(n, s.CopyGoing(head, going));
        for (var i = 0; i < n; i++)
        {
            var g = ghosts[i]; var p = going.AsSpan(0, n).ToArray().Single(x => x.Body == g.Body); Assert.True(Vector2.Distance(new(g.X, g.Z), new(p.X, p.Z)) < 0.01f, $"man {g.Body}: ghost and post differ");
            for (var k = 0; k < i; k++) Assert.True(Vector2.Distance(new(g.X, g.Z), new(ghosts[k].X, ghosts[k].Z)) >= 1f, $"two men within 1 m: {g.Body} and {ghosts[k].Body}");
        }
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "band.war"); WarSave.Take(s, Info).Write(file);
        using var l = WarSave.Load(file); var again = Groups(l, GroupKind.Squad); Assert.Single(again); Assert.Equal(3, again[0].Squads); Assert.Equal(3, l.CopyBand(head, new int[8]));
    }
}
