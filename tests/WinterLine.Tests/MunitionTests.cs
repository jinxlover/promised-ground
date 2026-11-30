using WinterLine.Scene;

namespace WinterLine.Tests;

public class MunitionTests
{
    static BlastLook Look(Munition m, Fuze f = Fuze.PointDetonating, Surface s = Surface.SnowOverSoil, float angle = 60f) =>
        BlastLook.For(m, f, s, angle, BlastSystem.Authored);

    [Theory]
    [InlineData(Fuze.PointDetonating)]
    [InlineData(Fuze.Delay)]
    [InlineData(Fuze.Airburst)]
    public void A_155_exceeds_an_81_in_every_measure(Fuze fuze)
    {
        var big = Look(Munitions.Howitzer155, fuze);
        var small = Look(Munitions.Mortar81, fuze);
        Assert.True(big.Radius > small.Radius * 1.7f, $"radius {big.Radius} vs {small.Radius}");
        Assert.True(big.Height > small.Height * 1.7f);
        Assert.True(big.CloudLife > small.CloudLife);
        Assert.True(big.LightGain * big.Scale * big.Scale > small.LightGain * small.Scale * small.Scale);
        Assert.True(big.DebrisReach > small.DebrisReach);
        Assert.True(big.Debris.Count > small.Debris.Count);
        Assert.True(big.RagdollReach > small.RagdollReach);
        if (fuze != Fuze.Airburst)
        {
            Assert.True(big.CraterRadius > small.CraterRadius);
            Assert.True(big.CraterDepth > small.CraterDepth);
        }
    }

    [Fact]
    public void Same_type_is_not_just_a_rescale_across_fuzes()
    {
        var pd = Look(Munitions.Howitzer155);
        var delay = Look(Munitions.Howitzer155, Fuze.Delay);
        var air = Look(Munitions.Howitzer155, Fuze.Airburst);
        Assert.NotEqual(pd.Asset, delay.Asset);
        Assert.NotEqual(pd.Asset, air.Asset);
    }

    [Fact]
    public void Airburst_makes_no_crater_and_bursts_above_the_ground()
    {
        foreach (var m in new[] { Munitions.Howitzer155, Munitions.Mortar81 })
        {
            var air = Look(m, Fuze.Airburst);
            Assert.Equal(0f, air.CraterRadius);
            Assert.True(air.Lift > 2f);
            Assert.True(air.Debris.Airburst);
        }
    }

    [Fact]
    public void Delay_is_taller_narrower_deeper_and_muffled()
    {
        var pd = Look(Munitions.Howitzer155);
        var delay = Look(Munitions.Howitzer155, Fuze.Delay);
        Assert.True(delay.Height > pd.Height);
        Assert.True(delay.Radius < pd.Radius);
        Assert.True(delay.CraterDepth > pd.CraterDepth);
        Assert.True(delay.Emission < pd.Emission);
        Assert.True(delay.Debris.MinElevationDeg > pd.Debris.MinElevationDeg);
    }

    [Fact]
    public void Flat_fire_throws_along_the_line_and_steep_fire_is_round()
    {
        var flat = BlastLook.For(Munitions.TankHe, Fuze.PointDetonating, Surface.SnowOverSoil, 6f, null, 1.2f);
        var steep = BlastLook.For(Munitions.Mortar81, Fuze.PointDetonating, Surface.SnowOverSoil, 80f, BlastSystem.Authored, 1.2f);
        Assert.Equal("blast_directional", flat.Asset);
        Assert.Equal(1.2f, flat.Debris.LobeAzimuth);
        Assert.Null(steep.Debris.LobeAzimuth);
        Assert.True(flat.Debris.LobeShare > steep.Debris.LobeShare);
    }

    [Fact]
    public void Mapping_is_deterministic_and_the_split_lives_in_the_table()
    {
        foreach (var m in Munitions.All)
            foreach (var f in Enum.GetValues<Fuze>())
                foreach (var s in Enum.GetValues<Surface>())
                    Assert.Equal(BlastLook.For(m, f, s, m.FallAngleDeg), BlastLook.For(m, f, s, m.FallAngleDeg));
        foreach (var small in new[] { Munitions.Grenade, Munitions.Autocannon30, Munitions.Rpg, Munitions.Mortar81 })
        {
            Assert.Equal(BlastSystem.Dynamic, small.System);
            Assert.StartsWith("dyn_", BlastLook.For(small, Fuze.PointDetonating, Surface.SnowOverSoil, small.FallAngleDeg).Asset);
            Assert.DoesNotContain("dyn_", BlastLook.For(small, Fuze.PointDetonating, Surface.SnowOverSoil, small.FallAngleDeg, BlastSystem.Authored).Asset);
        }
        foreach (var large in new[] { Munitions.Howitzer155, Munitions.TankHe, Munitions.Mine, Munitions.FuelFire, Munitions.AmmoCookoff })
            Assert.Equal(BlastSystem.Authored, large.System);
    }

    [Fact]
    public void Surface_changes_colour_and_crater()
    {
        var snow = Look(Munitions.Howitzer155);
        var deep = Look(Munitions.Howitzer155, s: Surface.DeepSnow);
        var hull = Look(Munitions.Howitzer155, s: Surface.VehicleHull);
        Assert.NotEqual(snow.Tint, deep.Tint);
        Assert.True(deep.CraterDepth < snow.CraterDepth);
        Assert.Equal(0f, hull.CraterRadius);
        Assert.True(deep.SnowLayer);
    }

    [Fact]
    public void Unknown_munition_is_named()
    {
        var e = Assert.Throws<ArgumentException>(() => Munitions.Get("nope"));
        Assert.Contains("nope", e.Message);
    }
}
