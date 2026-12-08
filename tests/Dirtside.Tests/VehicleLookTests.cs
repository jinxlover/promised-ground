using System.Numerics;
using System.Reflection;
using System.Text.Json.Nodes;
using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (vehiclelook, plan B12 2.8 and B4 stand-in 1), crash checks only: the springs and the spin stay numbers at a standstill and at absurd speed (and a tank still
/// dips over a trench); a sidecar missing its springs or track strips is said once and loads; every vehicle model, damaged model and wreck loads with its working parts wired
/// the way the game uses them (the deaf drone) and inside its triangle budget; the crowd's vertex shader still compiles.</summary>
public class VehicleLookTests
{
    private static readonly Vector2[] Tank = [new(-2.3f, -1.3f), new(0, -1.3f), new(2.3f, -1.3f), new(-2.3f, 1.3f), new(0, 1.3f), new(2.3f, 1.3f)];

    [Fact]
    public void Springs_and_spin_stay_numbers_from_standstill_to_absurd_speed()
    {
        var spec = RideMaths.Spec.Plain; var hull = new RideMaths.Hull(); Span<float> ground = stackalloc float[6], before = stackalloc float[6], lift = stackalloc float[6];
        ground.Fill(2); ground.CopyTo(before);
        for (var t = 0; t < 200; t++) RideMaths.Step(ref hull, spec, Tank, ground, before, 0, 0, 0.05f, lift); // standing still on flat ground: it settles on it
        Assert.InRange(hull.H, 1.99f, 2.01f); Assert.InRange(hull.Pitch, -1e-3f, 1e-3f); Assert.InRange(hull.Roll, -1e-3f, 1e-3f);
        float spinWas = 0, spin = 0, runWas = 0, run = 0;
        for (var t = 0; t < 400; t++)
        {
            var huge = t % 2 == 0 ? 1e9f : -1e9f; ground[t % 6] = t % 3 == 0 ? -50 : 2; // absurd pull, absurd steps under the wheels
            RideMaths.Step(ref hull, spec, Tank, ground, before, huge, -huge, 0.05f, lift); ground.CopyTo(before);
            var (l, r) = RideMaths.Sides(1e9f, 1e9f, 1.3f, t % 2 == 0, 1e9f, 1e9f); RideMaths.Turn(ref spinWas, ref spin, l * 0.05f / 0.55f, MathF.Tau); RideMaths.Turn(ref runWas, ref run, r * 0.05f / 0.16f, 1);
            Assert.True(float.IsFinite(hull.H + hull.Pitch + hull.Roll + hull.VH + hull.VPitch + hull.VRoll), $"the hull went to {hull.H} at tick {t}");
            foreach (var x in lift) Assert.InRange(x, -spec.Travel, spec.Travel);
            Assert.True(float.IsFinite(spin + spinWas + run + runWas) && MathF.Abs(spinWas) <= MathF.Tau * 9 && MathF.Abs(runWas) <= 9, "a wheel's angle or a track's run ran away");
            Assert.InRange(hull.Pitch, -0.46f, 0.46f); Assert.InRange(hull.Roll, -0.46f, 0.46f);
        }
        var up = RideMaths.Up(float.NaN, 1e9f, float.PositiveInfinity); Assert.True(float.IsFinite(up.X + up.Y + up.Z) || up == default, "Up made NaN");
    }

    [Fact]
    public void A_tank_dips_over_a_trench_and_comes_back_up()
    {
        var spec = new RideMaths.Spec(0.15f, 1.5f, 0.55f, 0.02f, 0.014f, 0.05f); var hull = new RideMaths.Hull(); Span<float> ground = stackalloc float[6], before = stackalloc float[6], lift = stackalloc float[6];
        for (var t = 0; t < 100; t++) RideMaths.Step(ref hull, spec, Tank, ground, before, 0, 0, 0.05f, lift);
        ground[2] = ground[5] = -1.7f; var least = 0f; // the front road wheels over a trench
        for (var t = 0; t < 30; t++) { RideMaths.Step(ref hull, spec, Tank, ground, before, 0, 0, 0.05f, lift); ground.CopyTo(before); least = MathF.Min(least, hull.H + hull.Pitch * 2.3f); }
        Assert.True(least < -0.02f, $"the nose didn't dip over the trench ({least})"); Assert.True(lift[2] <= -0.149f, "the front wheels didn't drop to their travel");
        ground.Clear(); for (var t = 0; t < 100; t++) { RideMaths.Step(ref hull, spec, Tank, ground, before, 0, 0, 0.05f, lift); ground.CopyTo(before); }
        Assert.InRange(hull.H, -0.01f, 0.01f);
    }

    [Fact]
    public void A_sidecar_missing_its_springs_and_strips_is_said_once_and_loads()
    {
        var real = AssetFolder.Find(); var dir = Path.Combine(Path.GetTempPath(), "vehiclelook-" + Guid.NewGuid().ToString("N")); var models = Path.Combine(dir, "models");
        try
        {
            Directory.CreateDirectory(models);
            foreach (var f in Directory.GetFiles(Path.Combine(real, "models"), "howitzer_tank*")) File.Copy(f, Path.Combine(models, Path.GetFileName(f)));
            foreach (var d in Directory.GetDirectories(Path.Combine(real, "textures", "models"), "howitzer_tank*")) Copy(d, Path.Combine(dir, "textures", "models", Path.GetFileName(d)));
            var spec = JsonNode.Parse(File.ReadAllText(Path.Combine(models, "howitzer_tank.vehicle.json")))!.AsObject(); spec.Remove("springs"); spec.Remove("track_uv");
            File.WriteAllText(Path.Combine(models, "howitzer_tank.vehicle.json"), spec.ToJsonString());
            var said = new List<string>(); var kind = CrowdKind.Load(new KindInfo("howitzer_tank", Side.Humans, false, 2.6f, 3.8f, [], []), said.Add, dir);
            Assert.Single(said, s => s.Contains("no springs")); Assert.Single(said, s => s.Contains("no track_uv"));
            Assert.Equal(RideMaths.Spec.Plain, kind.Springs); Assert.Equal(0, kind.TrackPeriod); Assert.NotEmpty(kind.RidePoints); Assert.Equal(2, kind.Pieces.Length);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        static void Copy(string from, string to) { Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f))); foreach (var d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d))); }
    }

    [Fact]
    public void Every_vehicle_model_damaged_model_and_wreck_loads_with_its_working_parts()
    {
        var said = new List<string>(); void Say(string s) => said.Add(s);
        var truckInfo = new KindInfo("truck", Side.Humans, false, 3.75f, 3.05f, [], []);
        var truck = CrowdKind.Load(truckInfo, Say); var sower = CrowdKind.Sower(truckInfo, Say);
        var plough = CrowdKind.Load(new KindInfo("plough", Side.Humans, false, 2.8f, 3.4f, [], []), Say);
        var howitzer = CrowdKind.Load(new KindInfo("howitzer_tank", Side.Humans, false, 2.6f, 3.8f, [], []), Say);
        var ox = CrowdKind.Load(new KindInfo("battle_tank", Side.Humans, false, 2.8f, 2.7f, [], []), Say);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN") || s.Contains("has no"));
        // Wheels as pieces: six each, the front two steered, the damaged front right flat and lower, every hub on the model's own length.
        foreach (var k in new[] { truck, sower })
        {
            Assert.Equal(6, k.WheelPieces.Length); Assert.NotNull(k.WheelModel); Assert.NotNull(k.FlatWheelModel); Assert.False(k.Tracked);
            Assert.Equal(2, k.WheelPieces.Count(w => w.Steered)); Assert.All(k.WheelPieces.Where(w => w.Steered), w => Assert.True(w.At.X > 1, "a back wheel steers"));
            Assert.Equal(3, k.WheelPieces.Count(w => w.Right)); Assert.All(k.WheelPieces, w => Assert.InRange(w.At.X, -3.6f, 3.6f));
            Assert.NotNull(k.Damaged); Assert.Single(k.Damaged!.WheelPieces, w => w.Flat); Assert.True(k.Damaged.WheelPieces.Single(w => w.Flat) is { Right: true, Steered: true }, "the flat isn't the front right");
            Assert.NotNull(k.Wreck); Assert.Equal(6, k.RidePoints.Length); Assert.True(k.FlatRadius < k.WheelRadius);
        }
        // Tracks: running strips inside the texture, left before right, a link of a sane length; springs on each side's road wheels.
        foreach (var k in new[] { plough, howitzer, ox })
        {
            Assert.True(k.Tracked); Assert.True(k.TrackPeriod is > 0 and < 0.5f); Assert.InRange(k.TrackLink, 0.1f, 0.3f);
            var s = k.TrackStrips; Assert.True(s.X < s.Y && s.Y <= s.Z && s.Z < s.W && s.X >= 0 && s.W <= 1, $"strips {s}");
            var v = k.TrackStripsV; Assert.True(v.X >= 0 && v.X < v.Y && v.Y <= 1 && v.Z >= 0 && v.Z < v.W && v.W <= 1 && k.TrackPeriod * 2 <= v.Y - v.X + 1e-3f, $"strips along v {v}"); // only the strips slide, never the swatches beside them
            Assert.True(k.RidePoints.Length >= 10 && k.RidePoints.Any(p => p.Y < 0) && k.RidePoints.Any(p => p.Y > 0)); Assert.NotNull(k.Wreck);
        }
        // The howitzer tank: its own model (never the boxes), turret and gun pieces, the gun pitches up, its crew of four in the open turret, smoke, exhausts and lamps.
        Assert.EndsWith("howitzer_tank_hull.glb", howitzer.Source.Model.Path); Assert.Equal(2, howitzer.Pieces.Length);
        Assert.EndsWith("howitzer_tank_turret.glb", howitzer.Pieces[0].Source.Model.Path); Assert.EndsWith("howitzer_tank_gun.glb", howitzer.Pieces[1].Source.Model.Path);
        var (turretAt, _, gunAt, up) = CrowdPart.Lay(howitzer, Vector3.Zero, Quaternion.Identity, 0, 0.5f, 1); Assert.InRange(turretAt.Y, 1.2f, 1.5f); Assert.True(gunAt.X > turretAt.X && Vector3.Transform(Vector3.UnitX, up).Y > 0.4f);
        Assert.True(howitzer.SeatsOnTurret); Assert.Equal(4, howitzer.Seats.Length); Assert.All(howitzer.Seats, s => { Assert.InRange(s.At.X, -1.2f, 1.1f); Assert.InRange(s.At.Z, -1, 1); Assert.InRange(s.At.Y, -0.1f, 0.6f); });
        Assert.True(float.IsFinite(howitzer.SmokeAt.X)); Assert.Equal(2, howitzer.Exhausts.Length); Assert.Equal(2, howitzer.Lamps.Length); Assert.True(howitzer.Source.Coat is { Machine: true });
        Assert.NotNull(howitzer.Damaged); Assert.Equal(2, howitzer.Damaged!.Pieces.Length); Assert.True(howitzer.Damaged.SeatsOnTurret);
        // The Ox: its damaged hull keeps the turret, gun and the deck gun's lead; its wreck is one file.
        Assert.NotNull(ox.Damaged); Assert.Equal(2, ox.Damaged!.Pieces.Length); Assert.True(ox.Damaged.Belt.W > 0); Assert.EndsWith("ox_wreck.glb", ox.Wreck!.Source.Model.Path); Assert.Equal(2, ox.Lamps.Length);
        // Budgets: as the Ox (40k / 12k a whole vehicle), a wheel 1.4k.
        foreach (var k in new[] { howitzer, howitzer.Damaged, ox.Damaged, ox.Wreck!, howitzer.Wreck! }) { Assert.True(k.Lods[0].Triangles <= 40000, $"{k.Source.Model.Path}: {k.Lods[0].Triangles}"); Assert.True(k.Lods[^1].Triangles <= 12000); }
        Assert.True(howitzer.Lods[0].Triangles + howitzer.Pieces.Sum(p => p.Lods[0].Triangles) <= 40000);
        Assert.True(truck.WheelModel!.Lods[0].Triangles <= 1400 && truck.FlatWheelModel!.Lods[0].Triangles <= 1400);
    }

    [Fact]
    public void The_crowd_vertex_shader_compiles()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = ["crowd.vert", null];
        Assert.True(((byte[])spirv.Invoke(null, args)!).Length > 1000);
    }
}
