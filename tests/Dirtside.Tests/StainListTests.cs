using System.Numerics;
using Dirtside.Gore;
using Xunit;

namespace Dirtside.Tests;

/// <summary>The memory of the battle's blood must stay whole when cells come and go.</summary>
public class StainListTests
{
    private static Stamp At(float x, float z, float t, float r = 0.2f) => new() { X = x, Z = z, Birth = t, Radius = r, Amount = 1, Along = Vector2.UnitX };

    [Fact]
    public void KeepsFindsDigsAndEvictsWithoutLosingTrack()
    {
        var list = new StainList(); var got = new Stamp[4096]; var roll = new Roll(3);
        for (var i = 0; i < 400_000; i++) list.Keep(At(roll.Range(-800, 800), roll.Range(-800, 800), i * 0.01f));
        Assert.InRange(list.Count, StainList.Cells, StainList.Cells * StainList.PerCell);
        for (var i = 0; i < 40; i++) list.Keep(At(5 + i * 0.01f, -7, 9000 + i));
        var n = list.Gather(4, -8, 6, -6, 0, got); Assert.InRange(n, StainList.PerCell, StainList.PerCell * 3);
        for (var i = 1; i < n; i++) Assert.True(got[i - 1].Birth <= got[i].Birth);
        var before = list.Count; Assert.True(list.Dig(5.2f, -7, 1f) > 0); Assert.True(list.Count < before);
        Assert.Equal(0, list.Gather(5.1f, -7.1f, 5.3f, -6.9f, 0, got)); Assert.Equal(0, list.Dig(5.2f, -7, 0.5f));
        // Every stamp counted can be found again.
        var total = 0; var big = new Stamp[131072]; for (var x = -800; x < 800; x += 200) for (var z = -800; z < 800; z += 200) { var c = list.Gather(x, z, x + 200, z + 200, 0, big); for (var i = 0; i < c; i++) if (big[i].X >= x && big[i].X < x + 200 && big[i].Z >= z && big[i].Z < z + 200) total++; }
        Assert.Equal(list.Count, total);
    }
}
