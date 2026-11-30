using System.Numerics;
using WinterLine.Anim;
using WinterLine.Scene;
using Xunit.Abstractions;

namespace WinterLine.Tests;

/// <summary>Task 8: rocket trails (TrailEmitter), gunfire with tracer loadings (Gunfire), the small blasts' variety.</summary>
public class TrailTests(ITestOutputHelper output)
{
    static readonly Trail Shot = new(2f, new Vector3(-10f, 1f, 4f), Vector3.Normalize(new Vector3(1f, 0f, -0.3f)), 60f, true, 7, Rocket.Pg7);

    [Fact]
    public void Nothing_exists_before_the_launch_and_no_smoke_in_the_first_metres()
    {
        Assert.Empty(TrailEmitter.PointsAt(Shot, Shot.LaunchTime - 0.01f));
        Assert.Empty(TrailEmitter.PointsAt(Shot, Shot.LaunchTime));
        Assert.Empty(TrailEmitter.BackblastAt(Shot, Shot.LaunchTime - 0.01f));
        Assert.False(TrailEmitter.InFlight(Shot, Shot.LaunchTime - 0.01f));
        // Coasting out of the tube (the first 11 m) leaves no trail yet.
        Assert.Empty(TrailEmitter.PointsAt(Shot, Shot.LaunchTime + Rocket.Pg7.CoastSeconds * 0.9f));
        Assert.NotEmpty(TrailEmitter.PointsAt(Shot, Shot.LaunchTime + Rocket.Pg7.CoastSeconds + 0.05f));
        foreach (var p in TrailEmitter.PointsAt(Shot, Shot.LaunchTime + 0.2f))
            Assert.True(Vector3.Dot(p.Position - Shot.From, Shot.Aim) > Rocket.Pg7.CoastMetres - 0.5f);
    }

    [Fact]
    public void Repeatable_at_any_time_whatever_was_asked_before()
    {
        var times = new[] { 2.3f, 9.1f, 2.05f, 5.5f, 2.3f, 13.7f };
        var first = times.Select(t => TrailEmitter.PointsAt(Shot, t)).ToList();
        foreach (var t in times.Reverse())
            Assert.Equal(first[Array.IndexOf(times, t)], TrailEmitter.PointsAt(Shot, t));
        Assert.Equal(TrailEmitter.BackblastAt(Shot, 2.4f), TrailEmitter.BackblastAt(Shot, 2.4f));
    }

    [Fact]
    public void The_head_follows_the_arc_and_the_real_speed_profile()
    {
        var total = Shot.FlightSeconds;
        Assert.Equal(Shot.From, TrailEmitter.PositionAt(Shot, 0f));
        Assert.True(Vector3.Distance(Shot.End, TrailEmitter.PositionAt(Shot, total)) < 0.01f);
        // Aimed above the line: at the middle of the flight it is g T^2 / 8 above it, then gravity brings it down.
        var mid = TrailEmitter.PositionAt(Shot, total / 2f);
        var onLine = Shot.From + Shot.Aim * Rocket.Pg7.DistanceAt(total / 2f);
        Assert.Equal(Emitters.Gravity * total * total / 8f, mid.Y - onLine.Y, 3);
        // Boost speed out of the tube, sustainer speed after the burn (PG-7V class: 115 and about 295 m/s).
        var early = Vector3.Distance(TrailEmitter.PositionAt(Shot, 0.01f), TrailEmitter.PositionAt(Shot, 0.03f)) / 0.02f;
        Assert.InRange(early, 110f, 120f);
        var r = Rocket.Pg7;
        Assert.Equal(295f, r.SpeedAt(r.CoastSeconds + r.BurnSeconds + 0.1f), 2);
        Assert.Equal(60f, r.DistanceAt(r.TimeTo(60f)), 3);
        Assert.Equal(200f, r.DistanceAt(r.TimeTo(200f)), 3);
    }

    [Fact]
    public void Puffs_drift_widen_and_thin_with_age_and_are_gone_after_the_trail_life()
    {
        var t1 = Shot.LaunchTime + 0.5f;
        var t2 = Shot.LaunchTime + 5f;
        var a = TrailEmitter.PointsAt(Shot, t1);
        var b = TrailEmitter.PointsAt(Shot, t2);
        Assert.Equal(a.Length, b.Length); // the same puffs (the motor burnt out before t1 on this 60 m flight)
        for (var i = 0; i < a.Length; i++)
        {
            Assert.True(b[i].Radius > a[i].Radius * 1.3f);
            Assert.True(b[i].Opacity < a[i].Opacity);
        }
        // Downwind (+X) on the whole; each puff also curls with the eddies.
        Assert.True(b.Average(p => p.Position.X) > a.Average(p => p.Position.X) + 2.5f);
        Assert.True(Enumerable.Range(0, a.Length).Average(i => Vector3.Distance(a[i].Position, b[i].Position)) > 2.5f);
        Assert.Empty(TrailEmitter.PointsAt(Shot, Shot.LaunchTime + Shot.FlightSeconds + TrailEmitter.SmokeLife + 0.01f));
        Assert.Empty(TrailEmitter.BackblastAt(Shot, Shot.LaunchTime + TrailEmitter.BackblastLife));
        // The backblast goes out of the back of the tube.
        var cloud = TrailEmitter.BackblastAt(Shot, Shot.LaunchTime + 0.4f);
        var centre = cloud.Aggregate(Vector3.Zero, (s, p) => s + p.Position) / cloud.Length;
        Assert.True(Vector3.Dot(centre - Shot.From, Shot.Aim) < -2f);
    }

    static Timeline BoundLookTest() => Timeline.Default().Bind(
        (name, _) => name.StartsWith("carrier", StringComparison.Ordinal) ? (new Vector3(LookTestEvents.CarrierHit.X, 0f, LookTestEvents.CarrierHit.Z), Vector3.Zero)
            : (new Vector3(-14f, 2.2f, -13.9f), Vector3.UnitX), (_, _) => 0f);

    [Fact]
    public void The_look_test_rpg_strikes_the_carrier_at_its_hit_time_and_the_others_fly_on()
    {
        var trails = TrailEmitter.FromTimeline(BoundLookTest(), _ => (_, _) => 0f);
        Assert.Equal(1 + LookTestEvents.MissedRockets.Length, trails.Count);
        var hit = Assert.Single(trails, t => t.Hits);
        Assert.Equal(LookTestEvents.RpgLaunchAt, hit.LaunchTime);
        Assert.Equal(LookTestEvents.RpgHitAt, hit.LaunchTime + hit.FlightSeconds, 2);
        Assert.InRange(hit.FlightSeconds, 0.12f, 0.3f); // ~22 m: boost, coast and a moment of sustainer
        foreach (var miss in trails.Where(t => !t.Hits))
            Assert.True(miss.Range > 500f);
    }

    [Fact]
    public void The_pass_draws_each_trail_after_its_launch()
    {
        var pass = WinterLine.Render.TrailPass.For(BoundLookTest(), _ => (_, _) => 0f);
        foreach (var trail in pass.Trails)
        {
            var before = new List<WinterLine.Render.ParticlePass.DebrisGpu>();
            pass.Emit(trail.LaunchTime - 0.2f, before);
            var after = new List<WinterLine.Render.ParticlePass.DebrisGpu>();
            pass.Emit(trail.LaunchTime + 0.5f, after);
            output.WriteLine($"trail at {trail.LaunchTime:F2} from {trail.From}: {before.Count} -> {after.Count}");
            Assert.True(after.Count > before.Count + 30);
        }
    }

    [Fact]
    public void Look_test_trails_fly_clear_of_the_ground()
    {
        // A launcher put in the trench once flew its whole trail under the snow.
        var terrain = WinterLine.LookTest.CreateTerrain();
        foreach (var t in TrailEmitter.FromTimeline(Timeline.Default(), _ => terrain.Height))
            foreach (var age in new[] { 0.1f, 0.4f, 3f })
                foreach (var p in TrailEmitter.PointsAt(t, t.LaunchTime + age))
                    Assert.True(p.Position.Y - terrain.Height(p.Position.X, p.Position.Z) > 0.4f, $"trail at {t.LaunchTime}: {p.Position}");
    }

    [Fact]
    public void Tracers_follow_the_loading()
    {
        var belt = Enumerable.Range(0, 100).Where(r => Loading.FourToOne.IsTracer(r, 100)).ToList();
        Assert.Equal(20, belt.Count);
        Assert.All(belt, r => Assert.Equal(4, r % 5)); // every fifth round
        var mags = Enumerable.Range(0, 90).Where(r => Loading.Indicator.IsTracer(r, 30)).ToList();
        Assert.Equal([27, 28, 57, 58, 87, 88], mags); // two and three rounds from the bottom of each magazine
        Assert.True(Enumerable.Range(0, 40).All(r => Loading.EveryRound.IsTracer(r, 340)));
        Assert.Equal(6 + 18, Enumerable.Range(0, 90).Count(r => Loading.Leader.IsTracer(r, 30)));
    }

    [Fact]
    public void A_round_strikes_flat_ground_where_its_line_meets_it_and_traces_only_after_lighting()
    {
        var down = Vector3.Normalize(new Vector3(1f, -0.1f, 0f));
        var e = new TimelineEvent(1f, EventKind.GunMuzzle, new Vector3(0f, 2f, 0f), down, 1f, 3) { Weapon = Weapons.Hmg127.Id, Tracer = true };
        var f = Gunfire.Flight(e, (_, _) => 0f);
        Assert.True(f.Strikes);
        Assert.InRange(f.StrikePoint.X, 19f, 20.1f); // 2 m down at a 1:10 slope, a little sooner with gravity
        Assert.Equal(0f, f.StrikePoint.Y, 1);
        var (lit, gone) = f.TraceAges;
        Assert.Equal(Weapons.Hmg127.TracerIgnition / Weapons.Hmg127.MuzzleSpeed, lit, 5);
        Assert.True(gone >= f.StrikeAge);
        var up = Gunfire.Flight(e with { Direction = Vector3.Normalize(new Vector3(1f, 0.05f, 0f)) }, (_, _) => 0f);
        Assert.False(up.Strikes);
        Assert.Equal(Gunfire.Flight(e, (_, _) => 0f).Legs, f.Legs);
    }

    [Fact]
    public void Flat_fire_small_dynamic_blasts_each_get_their_own_turn_and_mirror()
    {
        var set = Impacts.Build(BoundLookTest(), (_, _) => 0f, _ => 1f, debris: false);
        var hits = set.Volumes.Where(v => v.Asset.StartsWith("dyn_autocannon", StringComparison.Ordinal)).ToList();
        Assert.Equal(4, hits.Count);
        Assert.Equal(4, hits.Select(v => (MathF.Round(v.YawRad, 2), v.MirrorX)).Distinct().Count());
        Assert.Contains(hits, v => v.MirrorX);
        Assert.Contains(hits, v => !v.MirrorX);
        Assert.Equal(set.Volumes, Impacts.Build(BoundLookTest(), (_, _) => 0f, _ => 1f, debris: false).Volumes);
    }

    [Fact]
    public void Look_test_gunfire_fires_only_while_firing_and_counts_rounds_and_tracers()
    {
        var terrain = WinterLine.LookTest.CreateTerrain();
        var scene = LookTestScene.Build(terrain, WinterLine.LookTest.Seed).WithoutSoldiers().WithoutTank();
        var vehicles = LookTestVehicles.Build(terrain, TankDriveTests.Rig("tank"), TankDriveTests.Rig("carrier"));
        var squad = Squad.LookTest(terrain, scene, vehicles);
        var skeleton = ShippedClipTests.SkinnedSkeleton();
        Func<float, Func<float, float, float>> ground = _ => terrain.Height;
        var shots = Gunfire.RifleShots(squad.Tracks, skeleton, ClipLibrary.Get, ground, Timeline.SceneStart, Timeline.SceneEnd)
            .Concat(Gunfire.VehicleShots(vehicles, ground, Timeline.SceneStart, Timeline.SceneEnd)).ToList();
        var again = Gunfire.RifleShots(squad.Tracks, skeleton, ClipLibrary.Get, ground, Timeline.SceneStart, Timeline.SceneEnd).ToList();
        Assert.Equal(again, shots.Take(again.Count));
        foreach (var s in shots.Where(s => s.Name!.StartsWith("soldier", StringComparison.Ordinal)))
        {
            var track = squad.Tracks.Single(t => $"soldier {t.Id}" == s.Name);
            Assert.Equal("kneel_fire", Locomotion.At(track, s.Time, terrain).Clip);
            Assert.True(track.Fall is null || s.Time < track.Fall.Time);
            Assert.InRange(s.Position.Y, 0.3f, 3.4f); // a muzzle at kneeling height (the roof rider kneels on a 2 m roof)
        }
        var counts = Gunfire.Count(shots);
        foreach (var (weapon, rounds, tracers) in counts)
            output.WriteLine($"{weapon}: {rounds} rounds, {tracers} tracers ({100f * tracers / rounds:F0}%)");
        // Neither absent nor overdone: belts 1 in 5 (the carrier's HMG and the tank's coaxial MG), riflemen a few.
        var hmg = counts.Single(c => c.Weapon == Weapons.Hmg127.Id);
        Assert.Equal(LookTestVehicles.CarrierBursts.Sum(b => b.Rounds), hmg.Rounds);
        Assert.Equal(Enumerable.Range(0, hmg.Rounds).Count(r => r % 5 == 4), hmg.Tracers);
        var coax = counts.Single(c => c.Weapon == Weapons.Coax762.Id);
        Assert.Equal(LookTestVehicles.Bursts.Length * LookTestVehicles.BurstRounds, coax.Rounds);
        Assert.Equal(Enumerable.Range(0, coax.Rounds).Count(r => r % 5 == 4), coax.Tracers);
        Assert.Equal(3 * LookTestVehicles.Bursts.Length, coax.Tracers); // three tracers a burst, as the old 3-round bursts
        Assert.DoesNotContain(counts, c => c.Weapon == Weapons.Autocannon30.Id); // the tank carries no autocannon
        var rifles = counts.Where(c => c.Weapon.StartsWith("rifle", StringComparison.Ordinal)).ToList();
        Assert.True(rifles.Sum(c => c.Rounds) > 50);
        Assert.InRange(rifles.Sum(c => c.Tracers), 1, rifles.Sum(c => c.Rounds) / 4);
        // Most rounds of the vehicles' guns, laid on the trench, strike the ground inside the field.
        var vehicleHits = shots.Where(s => s.Name is "tank" or "carrier").Select(s => Gunfire.Flight(s, terrain.Height)).ToList();
        foreach (var f in vehicleHits.Take(40).Where((_, i) => i % 4 == 0))
            output.WriteLine($"{f.Event.Name} {f.Time:F2}: strikes {f.Strikes} at {f.StrikePoint}");
        Assert.True(vehicleHits.Count(f => f.Strikes && MathF.Abs(f.StrikePoint.X) < Terrain.PatchHalfX) > vehicleHits.Count / 2);
    }
}
