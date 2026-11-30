using System.Numerics;
using WinterLine.Assets;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>Task 5: vehicles driving scripted paths (TankDrive) and their rigs (VehicleRig) on the shipped models.</summary>
public class TankDriveTests
{
    internal static VehicleRig Rig(string name)
    {
        var folder = Path.Combine(AssetFolder.Find(), "models");
        return new VehicleRig(GlbLoader.Load(Path.Combine(folder, name + ".glb")), VehicleSpec.Load(Path.Combine(folder, name + ".vehicle.json")));
    }

    static readonly Lazy<VehicleRig> Tank = new(() => Rig("tank"));
    static readonly Lazy<VehicleRig> Carrier = new(() => Rig("carrier"));

    static TankState Still(float turret = 0f, float gun = 0f, float left = 0f, float right = 0f) =>
        new(Matrix4x4.Identity, turret, gun, left, right, 0f);

    static Matrix4x4 Joint(VehicleRig rig, TankState state, string name)
    {
        var joints = new Matrix4x4[rig.JointCount];
        rig.Pose(state, joints);
        return joints[rig.JointIndex(name)];
    }

    [Fact]
    public void Glb_keeps_named_nodes_with_their_parents_and_pivots()
    {
        var model = Tank.Value.Source;
        foreach (var name in new[] { "Hull", "Turret", "Gun", "TrackL", "TrackR", "Wheel_L1", "Wheel_R6", "Link_L0" })
            Assert.True(model.NodeIndex(name) >= 0, name);
        var turret = model.Nodes[model.NodeIndex("Turret")];
        Assert.Equal("Hull", model.Nodes[turret.Parent].Name);
        Assert.Equal("Turret", model.Nodes[model.Nodes[model.NodeIndex("Gun")].Parent].Name);
        Assert.True(Vector3.Distance(turret.Local.Translation, new Vector3(0.15f, 1.50f, 0f)) < 1e-4f);
        Assert.NotEmpty(turret.Parts);
    }

    [Fact]
    public void Turret_turns_about_its_pivot()
    {
        var rig = Tank.Value;
        var pivot = new Vector3(0.15f, 1.50f, 0f);
        var turned = Joint(rig, Still(turret: 1.1f), "Turret");
        var rest = rig.Bind[rig.JointIndex("Turret")];
        Assert.True(Vector3.Distance(Vector3.Transform(Vector3.Zero, turned), pivot) < 1e-4f);
        // A point on the turret 1 m ahead of the pivot swings round it by the yaw (+ = to the left, -Z).
        Matrix4x4.Invert(rest, out var toTurret);
        var ahead = Vector3.Transform(Vector3.Transform(pivot + Vector3.UnitX, toTurret), turned);
        Assert.True(Vector3.Distance(ahead, pivot + new Vector3(MathF.Cos(1.1f), 0f, -MathF.Sin(1.1f))) < 1e-4f);
    }

    [Fact]
    public void Gun_pitch_is_limited_to_minus_8_plus_20_degrees()
    {
        float Deg(float r) => r * 180f / MathF.PI;
        var spec = Tank.Value.Spec;
        var p = new[] { Vector2.Zero, new Vector2(10f, 0f) };
        var up = new TankScript(spec, [new TankMove(100f, p, 3f)], [new TankAim(0f, 0.3f, 1.2f)]);
        var down = new TankScript(spec, [new TankMove(100f, p, 3f)], [new TankAim(0f, -0.3f, -1.2f)]);
        Assert.Equal(20f, Deg(TankDrive.At(up, 30f, (_, _) => 0f).GunPitch), 3);
        Assert.Equal(-8f, Deg(TankDrive.At(down, 30f, (_, _) => 0f).GunPitch), 3);
        Assert.InRange(Deg(TankDrive.At(up, 0.5f, (_, _) => 0f).GunPitch), 0.01f, 19.9f); // still slewing
    }

    /// <summary>Metres a point fixed to the vehicle (model frame) travels over the ground between two times.</summary>
    static float Travel(TankScript script, Vector3 point, float from, float to)
    {
        var total = 0f;
        var last = Vector3.Transform(point, TankDrive.At(script, from, (_, _) => 0f).Chassis);
        for (var t = from + 0.01f; t <= to; t += 0.01f)
        {
            var p = Vector3.Transform(point, TankDrive.At(script, t, (_, _) => 0f).Chassis);
            total += Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(last.X, last.Z));
            last = p;
        }
        return total;
    }

    [Fact]
    public void Track_offset_is_the_distance_each_side_travels_and_they_differ_in_a_turn()
    {
        var spec = Tank.Value.Spec;
        // A left turn of a quarter circle, radius 12 m.
        var arc = Enumerable.Range(0, 13).Select(i => 12f * new Vector2(MathF.Sin(i * MathF.PI / 24f), -(1f - MathF.Cos(i * MathF.PI / 24f)))).ToArray();
        var script = new TankScript(spec, [new TankMove(0f, arc, 3f)]);
        var end = TankDrive.At(script, 40f, (_, _) => 0f);
        var g = spec.Gauge;
        var left = Travel(script, new Vector3(0f, 0f, -g / 2f), 0f, 40f);
        var right = Travel(script, new Vector3(0f, 0f, g / 2f), 0f, 40f);
        Assert.Equal(left, end.TrackOffsetL, left * 0.02f);
        Assert.Equal(right, end.TrackOffsetR, right * 0.02f);
        Assert.True(end.TrackOffsetR - end.TrackOffsetL > g * MathF.PI / 2f * 0.9f, $"L {end.TrackOffsetL} R {end.TrackOffsetR}");
    }

    [Fact]
    public void Hull_pitch_follows_a_slope_within_2_degrees()
    {
        var spec = Tank.Value.Spec;
        float Slope(float x, float z) => 0.25f * x;
        var script = new TankScript(spec, [new TankMove(0f, [new Vector2(-10f, 3f), new Vector2(10f, 3f)], 3f)]);
        var s = TankDrive.At(script, 30f, Slope); // stopped and settled at the far end
        var forward = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitX, s.Hull));
        var pitch = MathF.Asin(forward.Y) * 180f / MathF.PI;
        Assert.Equal(MathF.Atan(0.25f) * 180f / MathF.PI, pitch, 2f);
        // Nothing of the running gear floats: every contact within the sink of the ground.
        foreach (var h in Grounding.ContactHeights(Slope, s.Chassis, spec.Contacts))
            Assert.InRange(h, -spec.Sink - 0.02f, 0.01f);
    }

    [Fact]
    public void Wheel_spin_is_distance_over_radius()
    {
        foreach (var rig in new[] { Tank.Value, Carrier.Value })
        {
            var name = "Wheel_L1";
            var r = rig.Spec.Wheels[name];
            var distance = 1.7f;
            var spun = Joint(rig, Still(left: distance, right: 0.3f), name);
            var rest = rig.Bind[rig.JointIndex(name)];
            Matrix4x4.Invert(rest, out var toWheel);
            var rim = Vector3.Transform(new Vector3(0f, -r, 0f), rest); // bottom of the wheel at rest
            var moved = Vector3.Transform(Vector3.Transform(rim, toWheel), spun) - rest.Translation;
            var angle = MathF.Atan2(moved.Y, moved.X) - MathF.Atan2(-r, 0f);
            var expected = -distance / r;
            var diff = MathF.IEEERemainder(angle - expected, MathF.Tau);
            Assert.True(MathF.Abs(diff) < 1e-3f, $"{rig.Source.Name}: turned {angle}, expected {expected}");
        }
    }

    [Fact]
    public void Track_links_run_round_the_loop_backwards_as_the_tank_moves_forward()
    {
        var rig = Tank.Value;
        var loop = rig.Spec.Tracks.Single(t => t.Side == "L");
        var link = rig.JointIndex("Link_L5");
        var next = rig.Bind[rig.JointIndex("Link_L4")].Translation;
        var joints = new Matrix4x4[rig.JointCount];
        rig.Pose(Still(left: loop.Pitch), joints);
        Assert.True(Vector3.Distance(joints[link].Translation, next) < 0.01f);
        Assert.True(next.X < rig.Bind[link].Translation.X); // the bottom run moves back under the moving tank
    }

    [Fact]
    public void Same_time_gives_the_same_state_and_a_parked_vehicle_stays_put()
    {
        var spec = Carrier.Value.Spec;
        var script = new TankScript(spec, [new TankMove(2f, [Vector2.Zero, new Vector2(8f, 0f), new Vector2(14f, 4f)], 3f)],
            [new TankAim(1f, 0.6f, 0.1f)], [3f, 3.2f]);
        Assert.Equal(TankDrive.At(script, 4.3f, (_, _) => 0f), TankDrive.At(script, 4.3f, (_, _) => 0f));
        var parked = TankScript.Parked(spec, new Vector2(3f, 4f), Vector2.UnitX);
        Assert.Equal(TankDrive.At(parked, -50f, (_, _) => 0f).Chassis, TankDrive.At(parked, 50f, (_, _) => 0f).Chassis);
        Assert.True(TankDrive.At(script, 3.03f, (_, _) => 0f).Recoil > 0.08f);
    }

    [Fact]
    public void Vehicle_sidecars_name_real_nodes()
    {
        foreach (var rig in new[] { Tank.Value, Carrier.Value })
        {
            Assert.NotEmpty(rig.Spec.Collision);
            foreach (var box in rig.Spec.Collision)
                Assert.True(rig.JointIndex(box.Node) >= 0, box.Node);
        }
        var carrier = Carrier.Value;
        foreach (var name in new[] { "Ramp", "Hatch_1", "Hatch_2", "Seat_1", "Seat_8", "Seat_Driver", "Exit_Rear" })
            Assert.True(carrier.JointIndex(name) >= 0, name);
    }

    [Fact]
    public void Tank_coaxial_gun_fires_beside_the_main_gun_and_only_the_main_gun_recoils()
    {
        // Real-counterpart pass: the tank's bursts come from its coaxial machine gun (right of the main gun, parallel
        // to it), the main gun's round alone recoils the gun and rocks the hull.
        var rig = Tank.Value;
        Assert.NotNull(rig.Spec.Coax);
        var state = Still();
        var gun = rig.JointWorld(state, rig.Spec.Gun);
        var main = rig.MuzzleWorld(state);
        var coax = rig.CoaxWorld(state);
        Assert.InRange(main.X - coax.X, 4f, 4.8f);          // the coax muzzle sits at the gun shield, the main muzzle 4.6 m on
        Assert.InRange(coax.Z, 0.25f, 0.45f);                // to the right (game +Z = the vehicle's right)
        Assert.InRange(MathF.Abs(coax.Y - gun.Translation.Y), 0f, 0.1f);
        Assert.InRange(main.X, 5.95f, 6.3f);                 // 9.5-9.8 m long with the gun forward (hull rear at -3.36)
        var terrain = WinterLine.LookTest.CreateTerrain();
        var script = LookTestVehicles.TankScript(rig.Spec, terrain);
        Assert.True(script.Coax);
        Assert.Equal(Weapons.Coax762.Id, script.Weapon);
        Func<float, float, float> h = terrain.Height;
        var burst = LookTestVehicles.Bursts[0];
        Assert.Equal(0f, TankDrive.At(script, burst + 0.03f, h).Recoil);
        var fired = TankDrive.At(script, LookTestEvents.TankMainGunAt + 0.03f, h);
        Assert.InRange(fired.Recoil, 0.2f, 0.32f);
        var before = TankDrive.At(script, LookTestEvents.TankMainGunAt - 0.05f, h);
        Assert.NotEqual(before.Hull, TankDrive.At(script, LookTestEvents.TankMainGunAt + 0.3f, h).Hull);
        Assert.True(TankDrive.StillAfter(script) >= LookTestEvents.TankMainGunAt + 3f);
    }
}
