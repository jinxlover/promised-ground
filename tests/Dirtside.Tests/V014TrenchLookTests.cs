using System.Numerics;
using Dirtside.Ground;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.4 note 8 (men float in trenches), crash checks only, no graphics card: the timber on a trench's walls and the boards on its floor stand on the floor of
/// the trench as deep as the data digs it and reach its lip; a line's ghost is only where the earth is not cut yet; a line being dug reads 99% until done.</summary>
public class V014TrenchLookTests
{
    private sealed class Flat : ILand
    {
        public ulong Seed => 1; public double HalfSize => 4000;
        public float Height(double x, double z) => 0;
        public float Sample(double x, double z, out LandKind kind) { kind = default; return 0; }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    private static Earth Dug(float depth) { var e = new Earth(new Flat()) { TrenchDepth = depth }; e.Dig(0, 0, 30, 0); return e; }

    [Theory]
    [InlineData(1.45f)]
    [InlineData(2.0f)]
    public void The_timber_stands_on_the_floor_and_meets_the_lip(float depth)
    {
        var e = Dug(depth); var walls = new[] { new List<Matrix4x4>(), new List<Matrix4x4>() }; var boards = new List<Matrix4x4>();
        new TrenchWorks(null!, e).Timber(walls, boards);
        Assert.True(walls.Sum(w => w.Count) > 10 && boards.Count > 5, $"{walls.Sum(w => w.Count)} wall pieces, {boards.Count} boards");
        foreach (var m in walls.SelectMany(w => w))
        {
            var x = m.M41; var floor = e.Base(x, 0) - depth; Assert.True(MathF.Abs(m.M42 - floor) < 0.02f, $"a wall piece's foot at {m.M42:0.00}, the floor at {floor:0.00}");
            var top = m.M42 + 1.7f * m.M22; var lip = e.Roofed(x, Earth.TopHalf); Assert.True(MathF.Abs(top - lip) < 0.08f, $"a wall piece's top at {top:0.00}, the lip at {lip:0.00}");
            var lean = 1.7f * new Vector2(m.M21, m.M23).Length(); Assert.True(MathF.Abs(lean - (Earth.TopHalf - Earth.FloorHalf) * (top - m.M42) / depth) < 0.03f, $"leans {lean:0.00} m");
        }
        foreach (var m in boards) { var floor = e.Height(m.M41 + 0.5f, m.M43); Assert.True(m.M42 <= floor && m.M42 > floor - 0.045f, $"a board at {m.M42:0.00}, the floor at {floor:0.00}"); }
    }

    /// <summary>The owner: men stood on ground painted as trench. The dark ghost is only where the earth is still whole: half dug, half ghost; all dug, none.</summary>
    [Fact]
    public void The_ghost_is_only_where_the_earth_is_not_cut()
    {
        var e = new Earth(new Flat()); Span<(float From, float To)> runs = stackalloc (float, float)[LineDraw.MostRuns];
        Assert.Equal(1, LineDraw.Uncut(e, Vector2.Zero, Vector2.UnitX, 0, 20, runs)); Assert.Equal(0, runs[0].From, 2); Assert.Equal(20, runs[0].To, 2);
        e.Dig(0, 0, 10, 0); var n = LineDraw.Uncut(e, Vector2.Zero, Vector2.UnitX, 0, 20, runs);
        Assert.Equal(1, n); Assert.True(runs[0].From >= 10 && runs[0].From < 11.5f && runs[0].To > 19.9f, $"ghost from {runs[0].From:0.0} to {runs[0].To:0.0}");
        e.Dig(10, 0, 20, 0); Assert.Equal(0, LineDraw.Uncut(e, Vector2.Zero, Vector2.UnitX, 0, 20, runs));
        var lot = new Places.BoxLot(); LineDraw.Ghost(Purpose.Trench, 0, 1, new Vector2(-10, 0), new Vector2(10, 0), new Vector2(0, -300), (_, _) => 0, new LineDraw.LineLook(), lot, 1.45f);
        Assert.Contains(lot.Boxes, b => MathF.Abs(b.At.Y + 1.45f) < 0.01f); // the cut's box goes down as deep as the trench is dug
    }

    [Fact]
    public void A_line_reads_99_until_it_is_done()
    {
        Assert.Equal(99, WarBar.Done(0.9999f)); Assert.Equal(99, WarBar.Done(0.995f)); Assert.Equal(100, WarBar.Done(1)); Assert.Equal(42, WarBar.Done(0.429f)); Assert.Equal(0, WarBar.Done(-1));
    }
}
