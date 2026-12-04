using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Order = Dirtside.Sim.Order;

/// <summary>The player's hand: orders do what they say, and are part of the battle.</summary>
public class OrderTests
{
    private static BattleSim Make(int threads, int bugs = 900, int men = 200) => new(new BattleSetup(5, bugs, men, BattleField.Barrows(5), threads) { Gathered = true });
    private static GroupInfo[] Groups(BattleSim s) { var g = new GroupInfo[200]; return g[..s.CopyGroups(g.AsSpan())]; }
    private static GroupInfo Guns(BattleSim s, GroupKind k) => Groups(s).First(g => g.Kind == k);
    private static void Play(BattleSim s, int ticks) { for (var i = 0; i < ticks; i++) s.Step(); }

    [Fact]
    public void SameOrdersSameBattleWhateverTheThreads()
    {
        ulong Run(int threads, bool orders)
        {
            using var s = Make(threads); var guns = Guns(s, GroupKind.Howitzers).Number;
            for (var i = 0; i < 1300; i++)
            {
                if (orders) switch (i)
                {
                    case 40: s.Give(new Order(OrderKind.Move, 1, -40, 20)); break; case 60: s.Give(new Order(OrderKind.Attack, 2, -60, -10)); break; case 100: s.Give(new Order(OrderKind.Fire, guns, -70, -30, -70, 30, (int)FireSize.Full)); break;
                    case 300: s.Give(new Order(OrderKind.Smoke, guns + 1, -30, -20, -30, 20)); break; case 700: s.Give(new Order(OrderKind.Back, 1)); break; case 800: s.Give(new Order(OrderKind.Hold, 2)); break; case 1000: s.Give(new Order(OrderKind.Auto, 2)); s.Give(new Order(OrderKind.Auto, guns)); break;
                }
                s.Step();
            }
            return s.Hash();
        }
        var one = Run(1, true); Assert.Equal(one, Run(10, true)); Assert.NotEqual(one, Run(10, false));
    }

    [Fact]
    public void ASquadGoesWhereItIsToldAndComesBack()
    {
        using var s = Make(6, bugs: 60); s.Give(new Order(OrderKind.Move, 1, -45, 10)); Assert.True(Groups(s)[1].Player); Play(s, 700); var g = Groups(s)[1]; Assert.True(Vector2.Distance(new(g.X, g.Z), new(-45, 10)) < 8, $"it is at {g.X:F0}, {g.Z:F0}, {g.Doing}"); Assert.Equal("Holding", g.Doing);
        s.Give(new Order(OrderKind.Back, 1)); Play(s, 700); g = Groups(s)[1]; Assert.True(g.X > -8, $"it is at {g.X:F0}, {g.Doing}"); Assert.Equal(1, s.GroupOf(s.Bodies.ToArray().First(b => s.GroupOf(b.Id) == 1).Id)); s.Give(new Order(OrderKind.Auto, 1)); Assert.False(Groups(s)[1].Player);
    }

    [Theory]
    [InlineData(GroupKind.Howitzers, 6)]
    [InlineData(GroupKind.Mortars, 4)]
    public void TheFirstSalvoLandsTogetherWhenTheGuessSaidItWould(GroupKind kind, int guns)
    {
        using var s = Make(6, bugs: 60); Play(s, 5); var n = Guns(s, kind).Number; var f = new Order(OrderKind.Fire, n, -110, -18, -110, 18, (int)FireSize.Full); var guess = s.Guess(f); Assert.True(guess.Can, guess.Why); Assert.Equal(guns * 6, guess.Shells); Assert.InRange(guess.Seconds, 10, 16); Span<Vector2> stakes = new Vector2[16]; Assert.Equal(guns, s.CopyStakes(f, stakes, out _));
        s.Give(f); var at = new List<float>(); var what = kind == GroupKind.Howitzers ? 0 : 1; for (var i = 0; i < 1600; i++) { s.Step(); foreach (ref readonly var h in s.Happenings) if (h.Kind == HappeningKind.Blast && h.What == what && (kind == GroupKind.Howitzers || h.X < -70)) at.Add((i + h.At) / 20f); } at.Sort();
        Assert.Equal(guess.Shells, at.Count); Assert.InRange(at[0], guess.Seconds - 1.2f, guess.Seconds + 0.5f); Assert.True(at[guns - 1] - at[0] < 0.45f, $"spread over {at[guns - 1] - at[0]:F2} s"); Assert.False(s.Firing(n).Busy); Assert.InRange(at[^1], 35, 75);
    }

    [Fact]
    public void SmokeHidesAndGunsRefuseWhatTheyCannotDo()
    {
        using var s = Make(6, bugs: 60); var n = Guns(s, GroupKind.Howitzers).Number; Play(s, 5); Assert.False(s.Guess(new Order(OrderKind.Fire, n, 120, 0, 120, 20)).Can); Assert.False(s.Guess(new Order(OrderKind.Fire, 0, -60, 0, -60, 20)).Can); Assert.True(s.Guess(new Order(OrderKind.Fire, n, 3, 0, 3, 20)).Ours > 0);
        var fire = new Order(OrderKind.Fire, n, -30, -10, -30, 10); Assert.True(s.Guess(fire).Seen); s.Give(new Order(OrderKind.Smoke, n, -30, -10, -30, 10)); Play(s, 520); Assert.False(s.Guess(fire).Seen); Play(s, 2600); Assert.True(s.Guess(fire).Seen);
    }
}
