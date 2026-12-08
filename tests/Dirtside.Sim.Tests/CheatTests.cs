using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Order = Dirtside.Sim.Order;

/// <summary>Cheats do what they say and are part of the battle.</summary>
public class CheatTests
{
    private static BattleSim Make(int threads = 6, int bugs = 900, int men = 200) => new(new BattleSetup(5, bugs, men, BattleField.Barrows(5), threads) { Gathered = true, SpareMen = 44, SpareBugs = 500 });
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[300]; return g[..s.CopyGroups(g.AsSpan())]; }
    private static void Play(BattleSim s, int ticks) { for (var i = 0; i < ticks; i++) s.Step(); }
    private static int Living(BattleSim s, Side side, float x, float z, float r) { var n = 0; foreach (ref readonly var b in s.Bodies) if (b.Side == side && b.Act != Act.Dead && (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < r * r) n++; return n; }

    [Fact]
    public void SameCheatsSameBattleWhateverTheThreads()
    {
        ulong Run(int threads, bool cheat)
        {
            using var s = Make(threads); var guns = Groups(s).First(g => g.Kind == GroupKind.Howitzers).Number; for (var i = 0; i < 900; i++)
            {
                if (cheat) switch (i)
                {
                    case 30: s.Do(new Cheat(CheatKind.Put, 6, 100, -60, 10)); s.Do(new Cheat(CheatKind.Put, 11, 33, -10, -20)); break; case 60: s.Do(new Cheat(CheatKind.ArtilleryNow, 1)); s.Give(new Order(OrderKind.Fire, guns, -70, -10, -70, 10, 1)); break;
                    case 120: s.Do(new Cheat(CheatKind.Burst, X: -50, Z: 5, Size: 50)); s.Do(new Cheat(CheatKind.Hurt, X: -40, Z: 0, Size: 30)); break; case 200: s.Do(new Cheat(CheatKind.NoReload, 1)); s.Do(new Cheat(CheatKind.NoPanic, 1)); s.Do(new Cheat(CheatKind.NoStun, 1)); s.Do(new Cheat(CheatKind.EndlessAmmo, 1)); break;
                    case 300: s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Give(new Order(OrderKind.Attack, s.FirstHousehold, 0, 20)); s.Give(new Order(OrderKind.Move, s.FirstHousehold + 1, -100, 20)); break; case 400: s.Do(new Cheat(CheatKind.Bring, 2, 0, -30, 0)); s.Do(new Cheat(CheatKind.Bring, guns, 0, 60, 0)); s.Do(new Cheat(CheatKind.Bring, s.FirstHousehold + 2, 0, -40, 40)); break;
                    case 500: s.Do(new Cheat(CheatKind.Heal, X: 0, Z: 0, Size: 100)); s.Do(new Cheat(CheatKind.ClearDead)); s.Do(new Cheat(CheatKind.OneHit, 1)); s.Do(new Cheat(CheatKind.TheirsLive, 1)); break; case 700: s.Do(new Cheat(CheatKind.AllOff)); break;
                }
                s.Step();
            }
            return s.Hash();
        }
        var one = Run(1, true); Assert.Equal(one, Run(10, true)); Assert.NotEqual(one, Run(10, false));
    }

    [Fact]
    public void PuttingInStopsWhenItIsFull()
    {
        using var s = Make(bugs: 60); Play(s, 3); var was = Living(s, Side.Bugs, 0, 0, 999); Assert.Equal(500, s.Room(Side.Bugs)); Assert.StartsWith("1 put", s.Do(new Cheat(CheatKind.Put, 0, 1, -50, 0))); Assert.StartsWith("10 put", s.Do(new Cheat(CheatKind.Put, 3, 10, -50, 0))); for (var k = 0; k < 4; k++) s.Do(new Cheat(CheatKind.Put, k, 100, -90, k * 20 - 40));
        Assert.StartsWith("Full: only", s.Do(new Cheat(CheatKind.Put, 0, 100, -50, 0))); Assert.StartsWith("Full", s.Do(new Cheat(CheatKind.Put, 0, 1, -50, 0))); Play(s, 1); Assert.Equal(was + 500, Living(s, Side.Bugs, 0, 0, 999)); Assert.Equal(44, s.Room(Side.Humans)); Assert.StartsWith("Full: only 44", s.Do(new Cheat(CheatKind.Put, 11, 100, -20, 0))); Play(s, 600); Assert.True(s.Tally.Shots > 0); Assert.Equal(0, s.DeedsLost);
        using var none = new BattleSim(new BattleSetup(5, 60, 60, BattleField.Barrows(5), 2)); Assert.StartsWith("Full", none.Do(new Cheat(CheatKind.Put, 0, 1)));
    }

    [Fact]
    public void SwitchesDoWhatTheySay()
    {
        using var s = Make(); s.Do(new Cheat(CheatKind.OursLive, 1)); s.Do(new Cheat(CheatKind.OneHit, 1)); Play(s, 900); Assert.Equal(0, s.Tally.MenLost); Assert.Equal(0, s.Tally.WentDown); Assert.True(s.Tally.BugsLost > 100); Assert.True(s.Tally.RoundsHit <= s.Tally.ByRounds + 60, $"{s.Tally.RoundsHit} hits, {s.Tally.ByRounds} killed");
        s.Do(new Cheat(CheatKind.TheirsLive, 1)); var lost = s.Tally.BugsLost; Play(s, 200); Assert.Equal(lost, s.Tally.BugsLost); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); Play(s, 1); var at = s.Bodies.ToArray(); var shots = s.Tally.Shots; Play(s, 40); Assert.Equal(shots, s.Tally.Shots); foreach (ref readonly var b in s.Bodies) { var id = b.Id; var w = at.First(v => v.Id == id); Assert.Equal((w.X, w.Z), (b.X, b.Z)); }
        s.Do(new Cheat(CheatKind.Win)); Assert.Equal(BattleEnd.SaidWon, s.End);
    }

    [Fact]
    public void ToolsAndTheBugsObey()
    {
        using var s = Make(); Play(s, 5); var g = Groups(s).First(v => v.Kind == GroupKind.Household); var house = g.Number; s.Give(new Order(OrderKind.Attack, house, -20, 0)); Assert.False(Groups(s).First(v => v.Number == house).Player); s.Do(new Cheat(CheatKind.CommandBugs, 1)); s.Give(new Order(OrderKind.Move, house, g.X - 10, g.Z + 50)); Play(s, 900); var now = Groups(s).First(v => v.Number == house); Assert.True(now.Player); Assert.True(Vector2.Distance(new(now.X, now.Z), new(g.X - 10, g.Z + 50)) < 15, $"{now}");
        s.Do(new Cheat(CheatKind.Bring, 1, 0, -30, 30)); Play(s, 1); var q = Groups(s)[1]; Assert.True(q.Able == 0 || Vector2.Distance(new(q.X, q.Z), new(-30, 30)) < 12, $"{q}"); Assert.True(Living(s, Side.Bugs, now.X, now.Z, 20) > 10, "few living"); s.Do(new Cheat(CheatKind.Kill, X: now.X, Z: now.Z, Size: 20)); Play(s, 1); Assert.Equal(0, Living(s, Side.Bugs, now.X, now.Z, 18));
        s.Do(new Cheat(CheatKind.ArtilleryNow, 1)); var guns = Groups(s).First(v => v.Kind == GroupKind.Howitzers).Number; var f = new Order(OrderKind.Fire, guns, 90, 0, 90, 20, 2); Assert.True(s.Guess(f).Can, s.Guess(f).Why); Assert.True(s.Guess(f).Seconds < 1, "slow"); s.Give(f); var blasts = 0; for (var i = 0; i < 200; i++) { s.Step(); foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Blast && h.What == 0) blasts++; } Assert.True(blasts > 40, $"{blasts} shells in ten seconds");
        var lines = new List<string>(); foreach (ref readonly var b in s.Bodies) { s.Tell(b.Id, lines); Assert.NotEmpty(lines); } var way = new Vector2[64]; foreach (var v in Groups(s)) s.CopyGroupWay(v.Number, way); var minds = new BodyMind[500]; Assert.True(s.CopyMinds(0, 0, 100, minds) > 20);
    }
}
