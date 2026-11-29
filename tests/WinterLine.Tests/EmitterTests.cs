using System.Numerics;
using WinterLine.Scene;

namespace WinterLine.Tests;

public class EmitterTests
{
    // Rolling ground: landing must follow it, not the origin's height.
    static float Ground(float x, float z) => 1.2f + 0.3f * MathF.Sin(x * 0.4f) + 0.2f * MathF.Cos(z * 0.3f);

    static readonly Vector3 Origin = new(3f, Ground(3f, -4f), -4f);

    [Fact]
    public void Same_seed_gives_equal_particles()
    {
        var a = Emitters.BlastDebris(Origin, 7);
        var b = Emitters.BlastDebris(Origin, 7);
        Assert.Equal(a.Length, b.Length);
        Assert.True(a.SequenceEqual(b));
    }

    [Fact]
    public void Different_seeds_give_different_particles()
    {
        Assert.False(Emitters.BlastDebris(Origin, 7).SequenceEqual(Emitters.BlastDebris(Origin, 8)));
    }

    [Fact]
    public void All_start_within_half_a_metre_of_the_origin_moving_upward()
    {
        var particles = Emitters.BlastDebris(Origin, 3);
        Assert.NotEmpty(particles);
        foreach (var p in particles)
        {
            Assert.True(Vector3.Distance(p.Start, Origin) <= 0.5f, $"{p.Kind} starts {Vector3.Distance(p.Start, Origin)} m away");
            Assert.True(p.Velocity.Y > 0f, $"{p.Kind} moves down ({p.Velocity})");
        }
    }

    [Fact]
    public void Position_at_age_zero_is_the_start()
    {
        foreach (var p in Emitters.BlastDebris(Origin, 5, Ground, 1.3f))
            Assert.Equal(p.Start, Emitters.PositionAt(p, 0f));
    }

    [Fact]
    public void Every_kind_the_reference_shows_is_emitted()
    {
        var kinds = Emitters.BlastDebris(Origin, 1).Select(p => p.Kind).ToHashSet();
        foreach (var kind in Enum.GetValues<ParticleKind>().Where(k => k != ParticleKind.Flake))
            Assert.Contains(kind, kinds);
    }

    [Fact]
    public void Closed_form_matches_stepping_drag_and_gravity()
    {
        // Small-step integration of dv/dt = g - k v from the same start: the closed form must agree.
        foreach (var p in Emitters.BlastDebris(Origin, 9).Where((_, i) => i % 17 == 0))
        {
            var x = p.Start;
            var v = p.Velocity;
            const float dt = 1e-4f;
            var end = MathF.Min(0.6f, p.LandTime * 0.9f);
            for (var t = 0f; t < end; t += dt)
            {
                v += (new Vector3(0f, -Emitters.Gravity, 0f) - p.Drag * v) * dt;
                x += v * dt;
            }
            var closed = Emitters.PositionAt(p, p.Delay + end);
            Assert.True(Vector3.Distance(x, closed) < 0.05f + 0.01f * Vector3.Distance(x, p.Start),
                $"{p.Kind}: stepped {x}, closed form {closed}");
        }
    }

    [Fact]
    public void Positions_are_repeatable_whatever_order_they_are_asked_in()
    {
        var p = Emitters.BlastDebris(Origin, 4)[10];
        var late = Emitters.PositionAt(p, 1.7f);
        _ = Emitters.PositionAt(p, 0.2f);
        Assert.Equal(late, Emitters.PositionAt(p, 1.7f));
    }

    [Fact]
    public void Clods_and_grains_land_on_the_ground_and_stay_there()
    {
        var landers = Emitters.BlastDebris(Origin, 2, Ground, 1f)
            .Where(p => p.Kind is ParticleKind.Clod or ParticleKind.Grain).ToArray();
        Assert.NotEmpty(landers);
        foreach (var p in landers)
        {
            Assert.True(p.LandTime is > 0f and < 8f, $"{p.Kind} never lands ({p.LandTime})");
            var rest = Emitters.PositionAt(p, p.Delay + p.LandTime + 0.01f);
            var surface = Ground(rest.X, rest.Z);
            Assert.InRange(rest.Y - surface, 0f, p.Size); // resting on the snow, not floating or buried
            Assert.Equal(rest, Emitters.PositionAt(p, 30f));
            // In flight it never goes far below the ground.
            for (var t = 0f; t < p.Delay + p.LandTime; t += 0.02f)
            {
                var q = Emitters.PositionAt(p, t);
                Assert.True(q.Y > Ground(q.X, q.Z) - 0.1f, $"{p.Kind} at {t:F2} s is {Ground(q.X, q.Z) - q.Y:F2} m under ground");
            }
        }
    }

    [Fact]
    public void About_half_the_clods_sink_into_the_snow_and_the_rest_lie_there_in_varied_sizes()
    {
        var clods = new[] { 1, 2, 7 }.SelectMany(s => Emitters.BlastDebris(Origin, s, Ground, 1f))
            .Where(p => p.Kind == ParticleKind.Clod).ToArray();
        var sink = clods.Count(Emitters.Crumbles);
        Assert.InRange(sink / (float)clods.Length, 0.4f, 0.7f);
        foreach (var p in clods)
        {
            var landed = p.Delay + p.LandTime;
            Assert.Equal(1f, Emitters.Visibility(p, landed - 0.01f));
            Assert.Equal(Emitters.Crumbles(p) ? 0f : 1f, Emitters.Visibility(p, landed + Emitters.CrumbleSeconds + 0.01f));
        }
        // Many small lumps and a few big ones, not one size.
        var sizes = clods.Select(p => p.Size).Order().ToArray();
        Assert.True(sizes[^1] > 3f * sizes[0], "clod sizes barely vary");
        Assert.True(sizes[sizes.Length / 2] < 0.5f * (sizes[0] + sizes[^1]), "clod sizes are not skewed toward small");
    }

    [Fact]
    public void Dirt_fingers_lean_to_one_side_not_a_perfect_star()
    {
        foreach (var seed in new[] { 1, 2, 7 })
        {
            var fingers = Emitters.BlastDebris(Origin, seed).Where(p => p.Kind == ParticleKind.Finger).ToArray();
            var flat = fingers.Select(p => Vector2.Normalize(new Vector2(p.Velocity.X, p.Velocity.Z))).ToArray();
            var mean = flat.Aggregate(Vector2.Zero, (a, d) => a + d) / flat.Length;
            Assert.True(mean.Length() > 0.3f, $"seed {seed}: fingers spread evenly all round (lean {mean.Length():F2})");
            // Still some all round: never a single jet.
            Assert.Contains(flat, d => Vector2.Dot(d, Vector2.Normalize(mean)) < -0.3f);
        }
    }

    [Fact]
    public void Sparks_fan_out_fast_and_upward()
    {
        var sparks = Emitters.BlastDebris(Origin, 6).Where(p => p.Kind == ParticleKind.Spark).ToArray();
        Assert.True(sparks.Length >= 40);
        Assert.All(sparks, s => Assert.True(s.Velocity.Length() > 15f));
        var mean = sparks.Aggregate(Vector3.Zero, (a, s) => a + Vector3.Normalize(s.Velocity)) / sparks.Length;
        Assert.True(mean.Y > 0.5f, "on average they go up");
        // Spread in every horizontal direction (a fan, not a jet).
        var quadrants = sparks.Select(s => (s.Velocity.X > 0 ? 1 : 0) + (s.Velocity.Z > 0 ? 2 : 0)).Distinct().Count();
        Assert.Equal(4, quadrants);
    }

    [Fact]
    public void Bigger_blasts_throw_bigger_debris_further()
    {
        var small = Emitters.BlastDebris(Origin, 3, null, 0.6f);
        var big = Emitters.BlastDebris(Origin, 3, null, 1.3f);
        Assert.True(big.Average(p => p.Size) > small.Average(p => p.Size));
        Assert.True(big.Average(p => p.Velocity.Length()) > small.Average(p => p.Velocity.Length()));
    }

    [Fact]
    public void Visibility_is_bounded_and_ends_for_short_lived_kinds()
    {
        foreach (var p in Emitters.BlastDebris(Origin, 8))
        {
            for (var t = 0f; t < 12f; t += 0.05f)
                Assert.InRange(Emitters.Visibility(p, t), 0f, 1f);
            if (p.Kind is ParticleKind.Spark or ParticleKind.Finger or ParticleKind.SnowSpike or ParticleKind.SnowPuff)
                Assert.Equal(0f, Emitters.Visibility(p, p.Delay + p.Life + 0.01f));
        }
    }

    [Fact]
    public void Spray_is_gone_before_its_streak_is_short_enough_to_draw_a_wedge()
    {
        foreach (var p in Emitters.BlastDebris(Origin, 11).Where(q => q.Kind is ParticleKind.Finger or ParticleKind.SnowSpike))
            for (var t = p.Delay; t < p.Delay + p.Life; t += 0.01f)
                if (Emitters.Visibility(p, t) > 0f)
                    Assert.True(Emitters.Stretch(p, t) > 1.5f, $"{p.Kind} at {t:F2} s: stretch {Emitters.Stretch(p, t):F2}");
    }

    [Fact]
    public void Flame_tongues_are_short_lived_and_stay_near_the_core()
    {
        var flames = Emitters.BlastDebris(Origin, 5).Where(p => p.Kind == ParticleKind.Flame).ToArray();
        Assert.NotEmpty(flames);
        foreach (var f in flames)
        {
            Assert.True(f.Life < 0.7f);
            Assert.True(Vector3.Distance(Emitters.PositionAt(f, f.Delay + f.Life), Origin) < 9f);
        }
    }

    [Fact]
    public void Trail_tail_starts_at_the_blast_and_never_runs_ahead_of_the_head()
    {
        var p = Emitters.BlastDebris(Origin, 2).First(q => q.Kind == ParticleKind.Finger);
        var (head, tail) = Emitters.Streak(p, p.Delay + 0.05f);
        Assert.Equal(p.Start, tail);
        Assert.True(Vector3.Distance(head, p.Start) > Vector3.Distance(tail, p.Start));
    }
}

public class ParticleLayoutTests
{
    static string Shader(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "WinterLine", "shaders", name);
            if (File.Exists(candidate)) return File.ReadAllText(candidate).Replace("\r\n", "\n");
        }
        throw new FileNotFoundException(name);
    }

    static string Block(string source, string header)
    {
        var start = source.IndexOf(header, StringComparison.Ordinal);
        Assert.True(start >= 0, $"no '{header}' in the shader");
        var open = source.IndexOf('{', start);
        return source[(open + 1)..source.IndexOf('}', open)];
    }

    static int Vec4Count(string block) =>
        string.Join(' ', block.Split('\n').Select(l => l.Split("//")[0])).Split(';').Sum(statement =>
            statement.TrimStart().StartsWith("vec4 ", StringComparison.Ordinal) ? statement.Count(c => c == ',') + 1 : 0);

    [Fact]
    public void Kind_constants_in_the_shaders_match_the_enum()
    {
        var common = Shader("particle_common.glsl");
        foreach (var kind in Enum.GetValues<WinterLine.Scene.ParticleKind>())
        {
            var name = kind == WinterLine.Scene.ParticleKind.SnowSpike ? "SNOWSPIKE"
                : kind == WinterLine.Scene.ParticleKind.SnowPuff ? "SNOWPUFF" : kind.ToString().ToUpperInvariant();
            Assert.Contains($"#define KIND_{name} {(int)kind}\n", common);
        }
    }

    [Fact]
    public void Gpu_records_match_the_shader_structs()
    {
        var common = Shader("particle_common.glsl");
        Assert.Equal(WinterLine.Render.ParticlePass.OutStride, 16 * Vec4Count(Block(common, "struct Lit")));
        Assert.Equal(WinterLine.Render.ParticlePass.PushSize, 16 * Vec4Count(Block(common, "uniform Push")));
        Assert.True(WinterLine.Render.ParticlePass.PushSize <= 128, "push constants must fit the guaranteed 128 bytes");
        var comp = Shader("particle.comp");
        Assert.Equal(System.Runtime.InteropServices.Marshal.SizeOf<WinterLine.Render.ParticlePass.DebrisGpu>(),
            16 * Vec4Count(Block(comp, "struct Debris")));
    }
}

public class BlastCraterTests
{
    [Fact]
    public void Ground_blasts_get_a_crater_and_smoke_does_not()
    {
        var terrain = LookTest.CreateTerrain();
        var plain = Terrain.Generate(LookTest.Seed);
        var centres = LookTestBlasts.CraterCentres.ToArray();
        var blasts = LookTestBlasts.Build(terrain.Height);
        Assert.True(centres.Length >= 4);
        Assert.Equal(plain.Craters.Count + centres.Length, terrain.Craters.Count);
        foreach (var c in centres)
        {
            var b = Assert.Single(blasts, b => Vector2.Distance(c, new Vector2(b.Position.X, b.Position.Z)) < 0.01f);
            Assert.Equal(LookTestBlasts.Blast, b.Asset);
            // The ground the blast stands on is the crater bowl that is drawn.
            Assert.True(terrain.Height(c.X, c.Y) < plain.Height(c.X, c.Y) - 0.15f); // shallow scoops (about 0.2 r)
        }
        Assert.All(blasts.Where(b => b.Asset == LookTestBlasts.Smoke), s =>
            Assert.DoesNotContain(centres, c => Vector2.Distance(c, new Vector2(s.Position.X, s.Position.Z)) < 3f));
    }

    [Fact]
    public void Blast_craters_stay_clear_of_the_trench()
    {
        var terrain = LookTest.CreateTerrain();
        foreach (var (centre, radius) in terrain.Craters)
            Assert.True(terrain.DistanceToTrench(centre.X, centre.Y) > radius * 2.2f + 1f);
    }
}
