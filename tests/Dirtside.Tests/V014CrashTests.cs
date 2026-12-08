using System.Numerics;
using Dirtside.Ground;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.4, final pass, the window side (the rules' side is Dirtside.Sim.Tests.V014CrashTests): Alt bars for a big hand of groups, many stacked on one spot, moved apart
/// with nothing at NaN (note 3); the trench's picture (walls, boards, the dig ghost) at the depth the data gives (note 8). Crash checks only; no graphics card.</summary>
public class V014CrashTests
{
    private sealed class Flat : ILand
    {
        public ulong Seed => 1; public double HalfSize => 4000;
        public float Height(double x, double z) => 0;
        public float Sample(double x, double z, out LandKind kind) { kind = default; return 0; }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    [Fact]
    public void Alt_bars_for_a_big_hand_spread_with_nothing_lost()
    {
        const int n = 96; var at = new Vector2[n]; var order = new int[n]; var shown = 0;
        for (var i = 0; i < n; i++)
        {
            var g = new GroupInfo(i, Side.Humans, (GroupKind)(i % 6), 0, 0, 0, 0, i % 7, 10, 1, 1, true, "Holding");
            if (Commands.BarShows(true, true, g)) at[shown++] = new Vector2(500 + i % 3 * 5, 300 + i % 4 * 2); // many on top of each other, as a packed hand is
            Assert.False(Commands.BarShows(false, true, g), "a bar without Alt");
        }
        Assert.True(shown > n / 2, $"only {shown} bars"); Commands.SpreadBars(at.AsSpan(0, shown), order.AsSpan(0, shown), new Vector2(34, 4), 3);
        for (var i = 0; i < shown; i++) { Assert.True(float.IsFinite(at[i].X + at[i].Y), "a bar at NaN"); for (var j = i + 1; j < shown; j++) Assert.False(MathF.Abs(at[i].X - at[j].X) < 37 && MathF.Abs(at[i].Y - at[j].Y) < 7, $"bars {i} and {j} overlap"); }
        Commands.SpreadBars(Span<Vector2>.Empty, Span<int>.Empty, new Vector2(34, 4), 3); // nobody in hand
    }

    [Fact]
    public void The_trench_is_drawn_at_the_datas_depth()
    {
        var depth = BattleData.Load().DigIn.Depth; var e = new Earth(new Flat()) { TrenchDepth = depth }; e.Dig(0, 0, 40, 0); e.Dig(40, 0, 60, 20);
        Assert.Equal(-depth, e.Height(20, 0), 0.03f);
        var walls = new[] { new List<Matrix4x4>(), new List<Matrix4x4>() }; var boards = new List<Matrix4x4>(); new TrenchWorks(null!, e).Timber(walls, boards);
        Assert.NotEmpty(walls[0]); Assert.NotEmpty(boards);
        foreach (var m in walls.SelectMany(w => w).Concat(boards)) Assert.True(float.IsFinite(m.M41 + m.M42 + m.M43 + m.M22) && m.M42 >= -depth - 0.05f, $"a piece at {m.M42:0.00}, under the floor {-depth:0.00}");
        var lot = new Places.BoxLot(); LineDraw.Ghost(Purpose.Trench, 0, 1, new Vector2(30, 0), new Vector2(80, 0), new Vector2(0, -300), (_, _) => 0, new LineDraw.LineLook(), lot, depth);
        Assert.Contains(lot.Boxes, b => MathF.Abs(b.At.Y + depth) < 0.01f);
    }
}
