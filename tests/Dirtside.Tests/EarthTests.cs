using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>The ground the rules and the picture share (src/Dirtside.Sim/Earth).</summary>
public class EarthTests
{
    private static Earth New(ulong seed = 1) => new(new Land(seed));

    [Fact]
    public void Same_seed_and_changes_give_the_same_ground()
    {
        var a = New(); var b = New(); var d = new Dice(3); var e = new Dice(3);
        for (var i = 0; i < 60; i++) { a.Crater(d.Range(-40, 40), d.Range(-40, 40), d.Range(1, 4)); b.Crater(e.Range(-40, 40), e.Range(-40, 40), e.Range(1, 4)); }
        for (var i = 0; i < 500; i++) { var x = i * 0.37 % 80 - 40; var z = i * 0.91 % 80 - 40; Assert.Equal(a.Height(x, z), b.Height(x, z)); }
        Assert.NotEqual(New(1).Height(900, 400), New(2).Height(900, 400));
    }

    [Fact]
    public void The_kept_lattice_is_within_two_centimetres_of_the_land()
    {
        var earth = New(); var worst = 0f;
        for (var i = 0; i < 4000; i++) { var x = i * 7.317 % 3000 - 1500 + 4000; var z = i * 3.771 % 3000 - 1500; if (((Land)earth.Land).RoadDistance(x, z) > 8 && earth.Land.Sample(x, z, out var k) > -1e9 && k.Water < 0.2f) worst = Math.Max(worst, MathF.Abs(earth.Height(x, z) - earth.Land.Height(x, z))); }
        Assert.InRange(worst, 0, 0.02f);
    }

    [Fact]
    public void A_crater_is_a_hole_with_a_raised_lip_and_stays()
    {
        var earth = New(); var before = earth.Height(10, 10); earth.Crater(10, 10, 3); Assert.True(earth.Height(10, 10) < before - 0.8f);
        var lip = 0f; for (var a = 0; a < 16; a++) { var x = 10 + 3.3 * Math.Cos(a); var z = 10 + 3.3 * Math.Sin(a); lip += earth.Height(x, z) - earth.Base(x, z); } Assert.True(lip / 16 > 0.12f);
        Assert.True(earth.Soil(10, 10).X > 0.9f); Assert.Equal(earth.Base(40, 40), earth.Height(40, 40));
        for (var i = 0; i < 12; i++) earth.Crater(10, 10, 3); Assert.True(earth.Height(10, 10) > before - 4.5f);   // shelling one spot doesn't dig to the middle of the planet
    }

    [Fact]
    public void A_trench_has_a_flat_floor_straight_walls_and_joins_without_heaping_twice()
    {
        var one = New(); one.Dig(0, 0, 12, 5); var two = New(); two.Dig(0, 0, 6, 2.5); two.Dig(6, 2.5, 12, 5);
        Assert.Equal(one.Base(6, 2.5) - one.TrenchDepth, one.Height(6, 2.5), 0.02f);
        var n = new System.Numerics.Vector2(-5, 12) / 13f;
        for (var s = -4f; s <= 4; s += 0.25f) { double x = 6 + n.X * s, z = 2.5 + n.Y * s; Assert.Equal(one.Height(x, z), two.Height(x, z), 0.02f); }
        Assert.True(one.Height(6 + n.X * 0.95, 2.5 + n.Y * 0.95) > one.Base(6, 2.5) - 0.15f);                        // the lip is up, 9 cm past the wall
        one.Fill(6, 2.5, 3); Assert.True(one.Height(6, 2.5) > one.Base(6, 2.5) - 0.3f); Assert.True(one.Height(0.5, 0.2) < one.Base(0.5, 0.2) - one.TrenchDepth + 0.2f); // v0.1.4: as deep as the data digs (was 1.5 under a 1.7 m trench)
    }

    [Fact]
    public void Coarse_copies_follow_and_every_change_is_reported()
    {
        var earth = New(); earth.Crater(100, -50, 6); Assert.Single(earth.Changes); var c = earth.Changes[0]; Assert.True(c.X0 < 94 && c.X1 > 106 && c.Z0 < -56 && c.Z1 > -44);
        var page = earth.PageAt(3, (int)Math.Floor(100 / 128.0), (int)Math.Floor(-50 / 128.0))!; var cell = page.Shape[((int)Math.Floor(-50 / 2.0) & 63) * 64 + ((int)(100 / 2.0) & 63)]; Assert.True(Earth.Rise(cell) < -1);
    }

    [Fact]
    public void Feet_and_shells_for_ever_take_no_more_room_and_a_late_reader_misses_no_square()
    {
        var earth = New(); earth.Dig(0, 0, 10, 0); for (var i = 0; i < 200000; i++) earth.Trample(i % 97, i % 89, 0.5f, 0.4f); Assert.InRange(earth.Changes.Count, 2, 100);
        var seen = earth.Changes.Count; earth.Trample(200, 200, 0.5f, 0.4f); Assert.Equal(seen + 1, earth.Changes.Count); Assert.True(earth.Changes[seen].X0 < 200 && earth.Changes[seen].X1 > 200 && !earth.Changes[seen].Height);
        for (var i = 0; i < EarthChanges.Kept + 500; i++) earth.Scorch(300 + i % 50, 300, 1); Assert.Contains(earth.Changes, c => c.Trench && c.Height && c.X0 <= 5 && c.X1 >= 5 && c.Z0 <= 0 && c.Z1 >= 0);
    }

    [Fact]
    public void The_first_battle_stands_on_gentle_dry_land_and_the_river_is_near()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var land = new Land(seed); float low = 1e9f, high = -1e9f; for (var i = -8; i <= 8; i++) for (var j = -8; j <= 8; j++) { var h = land.Sample(i * 20, j * 20, out var k); low = Math.Min(low, h); high = Math.Max(high, h); Assert.True(k.Water < 0.4f); }
            Assert.InRange(high - low, 0, 22); var found = false; for (var a = 0; a < 360 && !found; a += 2) for (var r = 300; r < 3000 && !found; r += 12) { land.Sample(r * Math.Cos(a), r * Math.Sin(a), out var k); found = k.Water > 0.5f; } Assert.True(found, $"seed {seed}: no river within 3 km");
        }
    }
}
