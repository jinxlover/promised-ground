using System.Numerics;
using System.Text.Json.Nodes;
using WinterLine.Anim;
using WinterLine.Assets;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>Task 2 (1944 plan): held weapons, the split soldier and still poses.</summary>
public class HeldWeaponTests
{
    static readonly Lazy<Model> Shipped = new(() => GlbLoader.Load(Path.Combine(AssetFolder.Find(), "models", "soldier_skinned.glb")));
    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "weapons", name);

    static Pose Idle(Skeleton s, float t = 0.4f)
    {
        var p = new Pose(s.Names.Length);
        Pose.Sample(ClipLibrary.Get("kneel_aim"), t, p);
        return p;
    }

    [Fact]
    public void Split_soldier_is_the_merged_one_cut_in_two_and_skinned_by_the_same_matrix()
    {
        var soldier = Shipped.Value;
        var s = soldier.Skeleton!;
        var rifle = Array.IndexOf(s.Names, Ragdoll.RifleBone);
        var (body, weapon) = HeldWeapon.Split(soldier, WeaponSpec.ShippedRifle("rifle_a"));
        Assert.Equal(soldier.Lods[0].TriangleCount, body.Lods[0].TriangleCount + weapon.Model.Lods[0].TriangleCount);
        Assert.InRange(weapon.Model.Lods[0].TriangleCount, 100, soldier.Lods[0].TriangleCount / 3);
        Assert.Same(s, body.Skeleton);
        Assert.Equal(soldier.Path, weapon.Model.Path); // its materials keep finding their textures
        foreach (var p in body.Lods[0].Parts)
            for (var t = 0; t < p.Indices.Length; t += 3)
                Assert.False(Enumerable.Range(0, 3).All(k => p.Skin![p.Indices[t + k]].Joint0 == rifle && p.Skin[p.Indices[t + k]].Weights.X > 0.999f));

        // The weapon's one matrix per pose is bit for bit the merged soldier's Rifle skinning matrix.
        var pose = Idle(s);
        var skin = new Matrix4x4[s.Names.Length];
        var joints = new Matrix4x4[s.Names.Length];
        Pose.SkinMatrices(s, pose, skin);
        Pose.ModelMatrices(s, pose, joints);
        Assert.Equal(skin[rifle], weapon.SkinMatrix(joints[rifle]));
        Assert.All(weapon.Model.Lods[0].Parts.SelectMany(p => p.Skin!), v => Assert.Equal((0, 1f), (v.Joint0, v.Weights.X)));
        Assert.Single(weapon.Model.Skeleton!.Names);
        Assert.NotEmpty(weapon.FarModel.Lods[0].Parts);
    }

    [Fact]
    public void Weapon_sidecar_in_the_builders_shape_loads_with_its_hold_offset_and_extras()
    {
        var spec = WeaponSpec.Load(Fixture("weapon_test.weapon.json"));
        Assert.Equal(("test", "weapon_test.glb", "launcher", "Rifle"), (spec.Id, spec.Model, spec.Kind, spec.Attach));
        // Hold: rotate 90 degrees about Z, then move 5.5 cm along +X.
        var p = Vector3.Transform(new Vector3(0f, 1f, 0f), spec.Hold);
        Assert.Equal(-1f + 0.055f, p.X, 4);
        Assert.Equal(0f, p.Y, 4);
        Assert.Equal(new Vector3(0f, 1.04f, 0.064f), spec.Muzzle);
        Assert.Equal(new Vector3(0f, -0.6f, 0.064f), spec.Stock); // the breech when there is no stock
        Assert.Equal(("pzs_launch", 1, "rocket_88", "every_round"), (spec.Sound, spec.Magazine, spec.Ballistics, spec.TracerLoading));
        Assert.Equal(new Vector3(1f, 0.5f, 0.2f), spec.TracerColour);
        // The capsule runs along the box's long side (y), radius from the other two, through the hold offset.
        var c = spec.Capsule;
        Assert.Equal(MathF.Sqrt(0.18f * 0.238f), c.Radius, 4);
        Assert.Equal(2f * (0.8358f - c.Radius), Vector3.Distance(c.A, c.B), 3);
        Assert.True(Vector3.Distance(Vector3.Transform(new Vector3(-0.065f, 0.2042f, 0.126f), spec.Hold), (c.A + c.B) / 2f) < 1e-5f);

        // The real sidecars written so far by build_weapons_1944.py (untracked builder work) load too.
        foreach (var file in Directory.GetFiles(Path.Combine(AssetFolder.Find(), "models"), "weapon_*.weapon.json"))
            WeaponSpec.Load(file);
    }

    [Theory]
    [InlineData("{\"model\": \"x.glb\", \"ragdoll_box\": {\"centre\": [0,0,0], \"half_extents\": [1,1,1]}}", "'id'")]
    [InlineData("{\"id\": \"x\", \"model\": \"x.glb\"}", "ragdoll_box")]
    [InlineData("{\"id\": \"x\", \"model\": \"x.glb\", \"ragdoll_box\": {\"centre\": [0,0,0], \"half_extents\": [1,0,1]}}", "above 0")]
    [InlineData("{\"id\": \"x\", \"model\": \"x.glb\", \"ragdoll_box\": {\"centre\": [0,0], \"half_extents\": [1,1,1]}}", "[x, y, z]")]
    [InlineData("{\"id\": \"x\", \"model\": \"x.glb\", \"ragdoll_box\": {\"centre\": [0,0,0], \"half_extents\": [1,1,1]}, \"tracer\": {\"loading\": \"some\"}}", "tracer.loading")]
    [InlineData("{\"id\": \"x\", \"model\": \"x.glb\", \"ragdoll_box\": {\"centre\": [0,0,0], \"half_extents\": [1,1,1]}, \"magazine\": 0}", "magazine")]
    [InlineData("{ not json", "JSON")]
    public void Bad_weapon_sidecar_is_an_asset_error_naming_the_file(string json, string says)
    {
        var path = Path.Combine(Path.GetTempPath(), $"wl-{Guid.NewGuid():N}.weapon.json");
        File.WriteAllText(path, json);
        try
        {
            var e = Assert.Throws<AssetException>(() => WeaponSpec.Load(path));
            Assert.Contains(path, e.Message);
            Assert.Contains(says, e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Rigid_weapon_rides_the_joint_through_its_hold_offset()
    {
        var spec = WeaponSpec.Load(Fixture("weapon_test.weapon.json"));
        var tri = new ModelPart(0,
        [
            new MeshVertex { Position = spec.Muzzle, Normal = Vector3.UnitZ },
            new MeshVertex { Position = Vector3.Zero, Normal = Vector3.UnitZ },
            new MeshVertex { Position = Vector3.UnitX, Normal = Vector3.UnitZ },
        ], [0, 1, 2]);
        var model = new Model { Path = "weapon_test.glb", Materials = [new ModelMaterial("metal", Vector4.One, 1f, 0f, false, 0.5f, false)], Lods = [new ModelLod("LOD0", [tri])] };
        var weapon = HeldWeapon.Rigid(model, spec);
        var joint = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(1f, 2f, 3f);
        var palette = new[] { weapon.SkinMatrix(joint) };
        var v = weapon.Model.Lods[0].Parts[0];
        var placed = Skinning.Position(v.Vertices[0].Position, v.Skin![0], palette);
        var expected = Vector3.Transform(spec.Muzzle, spec.Hold * joint);
        Assert.True(Vector3.Distance(expected, placed) < 1e-5f, $"{placed} vs {expected}");
        var skinned = new Model { Path = "w.glb", Materials = model.Materials, Lods = model.Lods, Skeleton = Shipped.Value.Skeleton };
        Assert.Throws<AssetException>(() => HeldWeapon.Rigid(skinned, spec));
    }

    [Fact]
    public void Shipped_rifle_keeps_the_ragdolls_rifle_and_muzzle_exactly()
    {
        var spec = WeaponSpec.ShippedRifle("rifle_a");
        Assert.Equal(new Ragdoll.Capsule(Ragdoll.Stock, Ragdoll.Muzzle, 0.035f), spec.Capsule);
        Assert.Equal(Ragdoll.Muzzle, spec.Muzzle);
        Assert.Equal(Ragdoll.Stock, spec.Stock);
        var joint = Matrix4x4.CreateRotationX(0.3f) * Matrix4x4.CreateTranslation(0.2f, 1f, 0f);
        Matrix4x4 J(string _) => joint;
        Assert.Equal(Ragdoll.Shapes(Ragdoll.RifleBone, J), Ragdoll.Shapes(Ragdoll.RifleBone, J, spec.Capsule));
        var other = WeaponSpec.Load(Fixture("weapon_test.weapon.json")).Capsule;
        Assert.NotEqual(Ragdoll.Shapes(Ragdoll.RifleBone, J), Ragdoll.Shapes(Ragdoll.RifleBone, J, other));
    }

    [Fact]
    public void Gunfire_from_the_split_rifle_is_the_gunfire_of_the_merged_one()
    {
        var terrain = WinterLine.LookTest.CreateTerrain();
        var scene = LookTestScene.Build(terrain, WinterLine.LookTest.Seed).WithoutSoldiers().WithoutTank();
        var vehicles = LookTestVehicles.Build(terrain, TankDriveTests.Rig("tank"), TankDriveTests.Rig("carrier"));
        var squad = Squad.LookTest(terrain, scene, vehicles);
        var skeleton = Shipped.Value.Skeleton!;
        Func<float, Func<float, float, float>> ground = _ => terrain.Height;
        var merged = Gunfire.RifleShots(squad.Tracks, skeleton, ClipLibrary.Get, ground, Timeline.SceneStart, Timeline.SceneEnd).ToList();
        var a = WeaponSpec.ShippedRifle("rifle_a");
        var split = Gunfire.RifleShots(squad.Tracks, skeleton, ClipLibrary.Get, ground, Timeline.SceneStart, Timeline.SceneEnd, _ => a).ToList();
        Assert.NotEmpty(merged);
        Assert.Equal(merged, split);
        // A held weapon's own muzzle and hold move the rounds.
        var test = WeaponSpec.Load(Fixture("weapon_test.weapon.json"));
        var moved = Gunfire.RifleShots(squad.Tracks, skeleton, ClipLibrary.Get, ground, Timeline.SceneStart, Timeline.SceneEnd, _ => test).ToList();
        Assert.Equal(merged.Count, moved.Count);
        Assert.NotEqual(merged[0].Position, moved[0].Position);
    }

    // ---- still poses ----

    static (AnimClip Clip, StaticPose.Seat? Seat) LoadPose(string name)
    {
        var clip = StaticPose.Load(Path.Combine(StaticPose.Folder, name + ".json"), Shipped.Value.Skeleton!, ClipLibrary.Get, out var seat);
        return (clip, seat);
    }

    [Theory]
    [InlineData("seated_driver")]
    [InlineData("seated_passenger")]
    public void Seated_pose_sits_on_its_seat_without_crossing_it(string name)
    {
        var soldier = Shipped.Value;
        var s = soldier.Skeleton!;
        var (clip, seat) = LoadPose(name);
        Assert.NotNull(seat);
        Assert.Equal((1, false), (clip.FrameCount, clip.Loops));
        s.Require(clip, name);
        Assert.Same(ClipLibrary.Get(name), ClipLibrary.Get(name)); // found by name like a clip, loaded once
        Assert.Equal(clip.Local, ClipLibrary.Get(name).Local);

        var pose = new Pose(s.Names.Length);
        Pose.Sample(clip, 0f, pose);
        var palette = new Matrix4x4[s.Names.Length];
        Pose.SkinMatrices(s, pose, palette);
        var (body, _) = HeldWeapon.Split(soldier, WeaponSpec.ShippedRifle("rifle_a"));
        float lowestOverSeat = float.MaxValue, deepest = 0f, lowest = float.MaxValue;
        foreach (var part in body.Lods[0].Parts)
            for (var i = 0; i < part.Vertices.Length; i++)
            {
                if (!part.Indices.Contains((uint)i))
                    continue;
                var v = Skinning.Position(part.Vertices[i].Position, part.Skin![i], palette);
                lowest = MathF.Min(lowest, v.Y);
                if (v.X > seat!.Back && v.X < seat.Front && MathF.Abs(v.Z) < seat.HalfWidth)
                {
                    lowestOverSeat = MathF.Min(lowestOverSeat, v.Y);
                    deepest = MathF.Max(deepest, seat.Height - v.Y);
                }
            }
        Assert.True(deepest <= 0.005f, $"{name}: {deepest * 100:F1} cm into the seat");               // does not cross it
        Assert.InRange(lowestOverSeat - seat!.Height, -0.005f, 0.02f);                                 // sits on it
        Assert.InRange(lowest, 0f, 0.04f);                                                            // feet on the floor
    }

    [Fact]
    public void Pose_turns_rotate_a_joint_and_what_hangs_from_it_about_a_model_axis()
    {
        // Two bones: a root at the origin and a child one metre up.
        var skeleton = new Skeleton(["Root", "Arm"], [-1, 0], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(0f, -1f, 0f)]);
        var json = JsonNode.Parse("""{ "base": "rest", "root": [0, 2, 0], "turns": [ { "joint": "Root", "axis": [0, 0, 1], "deg": 90 } ] }""")!;
        var clip = StaticPose.Build("t", json, skeleton, _ => throw new InvalidOperationException(), out var seat);
        Assert.Null(seat);
        var pose = new Pose(2);
        Pose.Sample(clip, 0f, pose);
        var m = new Matrix4x4[2];
        Pose.ModelMatrices(skeleton, pose, m);
        // +90 degrees about +Z turns "up" to -X (the clips' backward), so the child is one metre behind the root.
        Assert.True(Vector3.Distance(new Vector3(-1f, 2f, 0f), m[1].Translation) < 1e-5f, $"{m[1].Translation}");
        var bad = JsonNode.Parse("""{ "turns": [ { "joint": "Tail", "axis": [0, 0, 1], "deg": 9 } ] }""")!;
        Assert.Throws<FormatException>(() => StaticPose.Build("t", bad, skeleton, _ => throw new InvalidOperationException(), out _));
    }
}
