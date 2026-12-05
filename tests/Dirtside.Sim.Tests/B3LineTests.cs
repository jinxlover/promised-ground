using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, track labels-ore (item 14): the line tool chains trench pieces end to end, so the rules must let a piece start on the end of a dug one.</summary>
public class B3LineTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4);

    /// <summary>Dig a 12 m trench line; a next piece from its end (lengthened past the joint, as the tool does) is allowed straight on, at 45 and at 90 degrees, and a short piece across its middle too.</summary>
    [Fact]
    public void ATrenchPieceMayStartOnTheEndOfADugOne()
    {
        using var s = BattleSim.NewWar(9, Small); s.Building(s.War.Ours, out var ship); var kind = WarTests.Kind(s, "trench_line"); var all = new BuildingNow[2048];
        // The first piece: the nearest place the rules allow, searched outwards from beside the ship.
        Order? first = null; for (var r = 0f; r < 400 && first is null; r += 6) for (var a = 0; a < 24 && first is null; a++)
        {
            var p = new Vector2(ship.X + 40, ship.Z - 50) + r * new Vector2(MathF.Cos(a * MathF.Tau / 24), MathF.Sin(a * MathF.Tau / 24)); var o = new Order(OrderKind.Build, -1, p.X, p.Y, p.X, p.Y + 12, What: kind); var g = s.CanBuild(o); if (g.Can && g.CanPay) first = o;
        }
        Assert.NotNull(first); s.Give(first!.Value); s.Step(); var n = s.CopyBuildings(all); var line = all[..n].Where(b => b.Kind == kind).Max(b => b.Number);
        for (var i = 0; i < 20 * 900; i++) { s.Step(); if (i % 20 == 0 && s.Building(line, out var now) && now.Built >= 1) break; }
        s.Building(line, out var dug); Assert.True(dug.Built >= 1, $"the trench line wasn't dug: {dug.Why}");
        var end = new Vector2(first.Value.ToX, first.Value.ToZ); var way = Vector2.Normalize(end - new Vector2(first.Value.X, first.Value.Z));
        foreach (var degrees in (ReadOnlySpan<float>)[0, 45, 90])
        {
            var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180); var d = new Vector2(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos); var from = end - d * Earth.FloorHalf; var to = end + d * 10;
            var g = s.CanBuild(new Order(OrderKind.Build, -1, from.X, from.Y, to.X, to.Y, What: kind)); Assert.True(g.Can, $"a piece at {degrees} degrees from the end was refused: {g.Why}");
        }
        var mid = (end + new Vector2(first.Value.X, first.Value.Z)) / 2; var across = new Vector2(way.Y, -way.X);
        var t = s.CanBuild(new Order(OrderKind.Build, -1, mid.X - across.X, mid.Y - across.Y, mid.X + across.X, mid.Y + across.Y, What: kind)); Assert.True(t.Can, $"a 2 m piece across the middle was refused: {t.Why}");
    }
}
