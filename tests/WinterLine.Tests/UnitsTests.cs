using System.Numerics;
using System.Text.Json;
using WinterLine.Assets;
using WinterLine.Scene;

namespace WinterLine.Tests;

/// <summary>The tank and the soldiers: where they stand and that they rest on the ground (no GPU needed).</summary>
public class UnitsTests
{
    private static readonly Terrain Terrain = LookTest.CreateTerrain();
    private static readonly LookTestScene Scene = LookTestScene.Build(Terrain, LookTest.Seed);
    private static readonly SoldierContacts Contacts = SoldierContacts.Default;

    private static string ModelPath(string name) => Path.Combine(AssetFolder.Find(), "models", name + ".glb");

    private static IEnumerable<Placement> Soldiers => Scene.Placements.Where(p => p.Model.StartsWith("soldier_", StringComparison.Ordinal));

    private static string PoseOf(string model) =>
        LookTestUnits.Poses.First(pose => model == $"soldier_{pose}" || model == $"soldier_{pose}_b");

    // ------------------------------------------------------------------------------------------- Grounding.Place

    private static readonly Vector3[] Feet = [new(0.2f, 0f, 0.1f), new(-0.2f, 0.01f, -0.1f), new(0.05f, 0.02f, 0.15f)];

    [Fact]
    public void On_flat_ground_every_contact_sits_the_sink_depth_into_the_snow()
    {
        var m = Grounding.Place((x, z) => 1.5f, new Vector2(3f, -2f), 0.7f, Feet, followSlope: false, sink: 0.02f);
        var heights = Grounding.ContactHeights((x, z) => 1.5f, m, Feet);
        Assert.Equal(-0.02f, heights.Max(), 3);
        Assert.True(heights.Min() > -0.045f, $"deepest {heights.Min()}");
    }

    [Fact]
    public void On_a_slope_the_model_tilts_with_the_ground_and_no_contact_floats()
    {
        static float Slope(float x, float z) => 0.25f * x - 0.1f * z;
        var m = Grounding.Place(Slope, new Vector2(1f, 1f), 1.1f, Grounding.TankContacts, followSlope: true, sink: 0.05f);
        var heights = Grounding.ContactHeights(Slope, m, Grounding.TankContacts);
        Assert.All(heights, h => Assert.InRange(h, -0.051f, -0.049f));
        var up = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitY, m));
        var expected = Vector3.Normalize(new Vector3(-0.25f, 1f, 0.1f));
        Assert.True(Vector3.Dot(up, expected) > 0.9999f, $"up {up}");
    }

    [Fact]
    public void On_bumpy_ground_nothing_floats_and_the_deepest_contact_is_only_the_bump_height_down()
    {
        static float Bumps(float x, float z) => 0.04f * MathF.Sin(x * 9f) * MathF.Cos(z * 7f);
        foreach (var yaw in new[] { 0f, 1f, 2.5f })
        {
            var m = Grounding.Place(Bumps, new Vector2(0.3f, 0.6f), yaw, Feet, followSlope: true, sink: 0.02f);
            var heights = Grounding.ContactHeights(Bumps, m, Feet);
            Assert.True(heights.Max() <= -0.0199f, $"a contact floats: {heights.Max()}");
            Assert.True(heights.Min() > -0.02f - 0.08f - 0.001f, $"a contact sinks: {heights.Min()}");
        }
    }

    [Fact]
    public void Yaw_toward_turns_model_forward_to_the_direction()
    {
        foreach (var d in new[] { new Vector2(1f, 0f), new Vector2(0f, 1f), Vector2.Normalize(new Vector2(-0.6f, -0.8f)) })
        {
            var f = Vector3.TransformNormal(Vector3.UnitX, Matrix4x4.CreateRotationY(Grounding.YawToward(d)));
            Assert.True(Vector2.Distance(new Vector2(f.X, f.Z), d) < 1e-5f, $"{d} -> {f}");
        }
    }

    // ------------------------------------------------------------------------------------------- the soldiers

    [Fact]
    public void Contacts_file_has_every_pose_with_points_on_the_models_lowest_vertices()
    {
        foreach (var pose in LookTestUnits.Poses)
        {
            var points = Contacts.Poses[pose];
            Assert.NotEmpty(points);
            foreach (var faction in new[] { "", "_b" })
            {
                var verts = Vertices($"soldier_{pose}{faction}");
                Assert.InRange(verts.Min(v => v.Y), -0.012f, 0.002f);   // the pose stands on y = 0 (prone sinks 1 cm)
                Assert.Null(ContactMismatch(points, verts));
            }
        }
        // A pose that stands touches with both feet or more: several separate contact cells.
        Assert.All(LookTestUnits.Poses, pose => Assert.True(Contacts.Poses[pose].Length >= 4, $"{pose}: {Contacts.Poses[pose].Length}"));
    }

    private static readonly Dictionary<string, Vector3[]> VertexCache = [];

    private static Vector3[] Vertices(string model)
    {
        lock (VertexCache)
        {
            if (!VertexCache.TryGetValue(model, out var verts))
                VertexCache[model] = verts = GlbLoader.Load(ModelPath(model)).Lods[0].Parts.SelectMany(p => p.Vertices)
                    .Select(v => v.Position).ToArray();
            return verts;
        }
    }

    /// <summary>Null when every contact is a real low point of the mesh: a vertex within 1 cm of it on each axis,
    /// no more than 3 cm above the mesh's lowest vertex. Otherwise says which contact is off.</summary>
    private static string? ContactMismatch(IEnumerable<Vector3> contacts, Vector3[] verts)
    {
        var lowest = verts.Min(v => v.Y);
        foreach (var c in contacts)
        {
            var match = verts.Any(v => MathF.Abs(v.X - c.X) < 0.01f && MathF.Abs(v.Y - c.Y) < 0.01f && MathF.Abs(v.Z - c.Z) < 0.01f
                                       && v.Y < lowest + 0.03f);
            if (!match)
                return $"contact {c} matches no low vertex";
        }
        return null;
    }

    /// <summary>How far the placed model's lowest vertex is above the terrain under it (negative: below).</summary>
    private static float LowestClearance(Vector3[] verts, Matrix4x4 transform) =>
        verts.Min(v =>
        {
            var w = Vector3.Transform(v, transform);
            return w.Y - Terrain.Height(w.X, w.Z);
        });

    [Fact]
    public void Every_soldier_rests_on_the_terrain_without_floating_or_sinking()
    {
        foreach (var s in Soldiers)
        {
            var heights = Grounding.ContactHeights(Terrain.Height, s.Transform, Contacts.Poses[PoseOf(s.Model)]);
            Assert.True(heights.Max() <= 0.001f, $"{s.Model} at {s.Transform.Translation} floats {heights.Max():F3} m");
            Assert.True(heights.Min() >= -0.12f, $"{s.Model} at {s.Transform.Translation} sinks {heights.Min():F3} m");
            // Measured on the mesh itself, not only the contacts: something actually touches the snow.
            var clearance = LowestClearance(Vertices(s.Model), s.Transform);
            Assert.True(clearance <= 0.005f, $"{s.Model} at {s.Transform.Translation}: lowest vertex {clearance:F3} m above the ground");
        }
    }

    [Fact]
    public void Contacts_that_do_not_match_the_mesh_are_caught()
    {
        // Contacts 8 cm below the boots: the contact check rejects them, and a soldier placed with them floats.
        var verts = Vertices("soldier_run");
        var bad = Contacts.Poses["run"].Select(c => c - new Vector3(0f, 0.08f, 0f)).ToArray();
        Assert.NotNull(ContactMismatch(bad, verts));
        var placed = Grounding.Place(Terrain.Height, new Vector2(-12.5f, -4.5f), 0.3f, bad, followSlope: true, Grounding.SoldierSink);
        Assert.True(Grounding.ContactHeights(Terrain.Height, placed, bad).Max() <= 0.001f, "the bad contacts themselves look grounded");
        Assert.True(LowestClearance(verts, placed) > 0.005f, "but the mesh floats, and the resting check sees it");
        // A contact shifted sideways by 5 cm is caught too.
        Assert.NotNull(ContactMismatch(Contacts.Poses["run"].Select(c => c + new Vector3(0.05f, 0f, 0f)), verts));
    }

    [Fact]
    public void No_part_of_a_soldier_is_buried_in_the_ground()
    {
        var cache = new Dictionary<string, Vector3[]>();
        foreach (var s in Soldiers)
        {
            if (!cache.TryGetValue(s.Model, out var verts))
                cache[s.Model] = verts = GlbLoader.Load(ModelPath(s.Model)).Lods[0].Parts.SelectMany(p => p.Vertices)
                    .Select(v => v.Position).Where((_, i) => i % 7 == 0).ToArray();
            var worst = verts.Min(v =>
            {
                var w = Vector3.Transform(v, s.Transform);
                return w.Y - Terrain.Height(w.X, w.Z);
            });
            Assert.True(worst > -0.13f, $"{s.Model} at {s.Transform.Translation}: a vertex is {-worst:F3} m under the ground");
        }
    }

    [Fact]
    public void Squads_match_the_reference_layout()
    {
        var spots = LookTestUnits.Squads(Terrain, Contacts, (_, _) => true, LookTest.Seed);
        var attackers = spots.Where(s => s.Faction == "a").ToList();
        var defenders = spots.Where(s => s.Faction == "b").ToList();
        Assert.True(attackers.Count >= 12, "a spread squad on the open field");
        Assert.True(defenders.Count >= 3, "defenders at the trench");
        Assert.All(LookTestUnits.Poses, pose => Assert.Contains(attackers, s => s.Pose == pose));
        Assert.All(LookTestUnits.Poses, pose => Assert.Contains(defenders, s => s.Pose == pose));
        foreach (var s in attackers)
        {
            var trench = Terrain.TrenchCentreline.MinBy(c => MathF.Abs(c.Y - s.Position.Y));
            Assert.True(s.Position.X < trench.X - 5f, $"attacker at {s.Position} is not out on the field west of the trench");
            var forward = Vector3.TransformNormal(Vector3.UnitX, Matrix4x4.CreateRotationY(s.Yaw));
            Assert.True(forward.X > 0.3f, $"attacker at {s.Position} faces away from the trench ({forward})");
        }
        foreach (var s in defenders)
        {
            var forward = Vector3.TransformNormal(Vector3.UnitX, Matrix4x4.CreateRotationY(s.Yaw));
            Assert.True(forward.X < -0.3f, $"defender at {s.Position} does not face the field ({forward})");
        }
    }

    [Fact]
    public void Soldiers_stand_clear_of_trenches_craters_and_each_other()
    {
        var placed = Soldiers.Select(s => new Vector2(s.Transform.Translation.X, s.Transform.Translation.Z)).ToList();
        foreach (var p in placed)
        {
            Assert.True(Terrain.DistanceToTrench(p.X, p.Y) > Terrain.TrenchTopHalfWidth + 0.9f, $"soldier at {p} is at a trench lip");
            Assert.All(Terrain.Craters, c => Assert.True(Vector2.Distance(c.Centre, p) > c.Radius * 1.3f, $"soldier at {p} is in a crater"));
            Assert.True(placed.Count(q => Vector2.Distance(p, q) < 1.0f) == 1, $"soldier at {p} overlaps another");
        }
    }

    [Fact]
    public void The_extreme_and_soldier_views_have_soldiers_in_frame_and_the_wide_view_has_the_tank_upper_left()
    {
        int InFrame(string view, IEnumerable<Placement> what)
        {
            var camera = OrbitCamera.Preset(view);
            camera.Focus = camera.Focus with { Y = Terrain.Height(camera.Focus.X, camera.Focus.Z) };
            camera.Ground = Terrain.Height;
            var vp = camera.ViewProj(16f / 9f);
            return what.Count(p =>
            {
                var c = Vector4.Transform(new Vector4(p.Transform.Translation + Vector3.UnitY * 0.5f, 1f), vp);
                return c.W > 0 && MathF.Abs(c.X / c.W) < 0.92f && MathF.Abs(c.Y / c.W) < 0.92f;
            });
        }

        // The extreme view is aimed at soldiers by cover (the tank), like the extreme reference frame.
        Assert.True(InFrame("extreme", Soldiers) >= 2, "the extreme view shows soldiers to judge");
        Assert.Equal(1, InFrame("extreme", Scene.Placements.Where(p => p.Model == "tank")));
        Assert.True(InFrame("soldier", Soldiers) >= 2, "the soldier view shows soldiers up close");
        Assert.True(InFrame("wide", Soldiers) >= 14, "the wide view shows the squads");
        // Tank in the upper-left quarter of the wide view (NDC y points down in this projection).
        var tank = Scene.Placements.Single(p => p.Model == "tank");
        var wide = OrbitCamera.Preset("wide");
        wide.Ground = Terrain.Height;
        var t = Vector4.Transform(new Vector4(tank.Transform.Translation, 1f), wide.ViewProj(16f / 9f));
        Assert.InRange(t.X / t.W, -0.95f, -0.2f);
        Assert.InRange(t.Y / t.W, -0.95f, -0.2f);
    }

    [Fact]
    public void Soldier_view_is_closer_than_a_player_can_zoom_and_the_player_limit_still_holds()
    {
        Assert.True(OrbitCamera.Preset("soldier").ViewWidthMetres < OrbitCamera.MinViewWidth);
        var player = new OrbitCamera { ViewWidthMetres = 5f };
        Assert.Equal(OrbitCamera.MinViewWidth, player.ViewWidthMetres);
    }

    [Fact]
    public void Faction_colour_sets_read_apart()
    {
        static float Luma(Vector4 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;
        var a = GlbLoader.Load(ModelPath("soldier_run")).Materials.ToDictionary(m => m.Name, m => m.BaseColor);
        var b = GlbLoader.Load(ModelPath("soldier_run_b")).Materials.ToDictionary(m => m.Name, m => m.BaseColor);
        Assert.Equal(a.Keys.Order(), b.Keys.Order());
        // The jacket (most of a soldier seen from above) differs strongly in brightness, the vest in hue.
        Assert.True(Luma(b["cloth.jacket"]) > Luma(a["cloth.jacket"]) * 2.5f);
        Assert.True(b["cloth.vest"].X / b["cloth.vest"].Y > a["cloth.vest"].X / a["cloth.vest"].Y * 1.2f);
    }

    [Fact]
    public void A_missing_contacts_file_is_named_in_the_error()
    {
        var path = Path.Combine(Path.GetTempPath(), "no_such_contacts_" + Guid.NewGuid().ToString("N") + ".json");
        var e = Assert.Throws<AssetException>(() => SoldierContacts.Load(path));
        Assert.Contains(path, e.Message);
        var bad = Path.GetTempFileName();
        try
        {
            File.WriteAllText(bad, "{\"poses\": {\"run\": []}}");
            Assert.Throws<AssetException>(() => SoldierContacts.Load(bad));
            File.WriteAllText(bad, "not json");
            Assert.Throws<AssetException>(() => SoldierContacts.Load(bad));
        }
        finally
        {
            File.Delete(bad);
        }
    }

    // ------------------------------------------------------------------------------------------- the tank

    [Fact]
    public void Tank_stands_on_its_own_ruts_with_both_tracks_bedded_in_the_snow()
    {
        var tank = Scene.Placements.Single(p => p.Model == "tank");
        var heights = Grounding.ContactHeights(Terrain.Height, tank.Transform, Grounding.TankContacts);
        Assert.True(heights.Max() <= 0.001f, $"a track floats {heights.Max():F3} m");
        Assert.True(heights.Min() >= -0.2f, $"a track sinks {heights.Min():F3} m");
        // Each track's centre line runs in a rut (the terrain's rut mask), behind the tank the ruts carry on.
        foreach (var z in new[] { -1.3f, 1.3f })
        {
            var inRut = 0;
            for (var x = -2f; x <= 2f; x += 0.5f)
            {
                var w = Vector3.Transform(new Vector3(x, 0f, z), tank.Transform);
                if (Terrain.Masks(w.X, w.Z).Y > 0.5f)
                    inRut++;
            }
            Assert.True(inRut >= 7, $"track at z {z}: {inRut} of 9 points in a rut");
        }
        foreach (var z in new[] { -1.3f, 1.3f })
        {
            var behind = Vector3.Transform(new Vector3(-3.4f, 0f, z), tank.Transform);
            Assert.True(Terrain.Masks(behind.X, behind.Z).Y > 0.3f, "the ruts lead in from behind");
        }
        var ahead = Vector3.Transform(new Vector3(5f, 0f, 1.3f), tank.Transform);
        Assert.True(Terrain.Masks(ahead.X, ahead.Z).Y < 0.1f, "no ruts in front of the tank");
    }

    [Fact]
    public void Tank_file_has_the_named_movable_parts()
    {
        var bytes = File.ReadAllBytes(ModelPath("tank"));
        var jsonLength = BitConverter.ToInt32(bytes, 12);
        using var doc = JsonDocument.Parse(bytes.AsMemory(20, jsonLength));
        var nodes = doc.RootElement.GetProperty("nodes"u8).EnumerateArray().ToList();
        string Name(JsonElement n) => n.GetProperty("name"u8).GetString()!;
        var byName = nodes.Select((n, i) => (Name(n), i)).ToDictionary(t => t.Item1, t => t.i);
        foreach (var part in new[] { "LOD0", "Hull", "Turret", "Gun", "TrackL", "TrackR" })
            Assert.Contains(part, byName.Keys);
        int[] Children(string name) => nodes[byName[name]].TryGetProperty("children"u8, out var c) ? c.EnumerateArray().Select(e => e.GetInt32()).ToArray() : [];
        Assert.Contains(byName["Gun"], Children("Turret"));
        // Task 5: the turret rides on the hull (it rocks with it); tracks and wheels hang from LOD0 (they stay on the ground).
        Assert.Contains(byName["Turret"], Children("Hull"));
        Assert.All(new[] { "Hull", "TrackL", "TrackR", "Wheel_L1", "Wheel_R1" }, p => Assert.Contains(byName[p], Children("LOD0")));
        var model = GlbLoader.Load(ModelPath("tank"));
        Assert.InRange(model.Lods[0].TriangleCount, 20000, 80000);
        Assert.InRange(model.BoundsMax.X - model.BoundsMin.X, 6.2f, 9.8f);   // hull plus gun overhang (real counterpart 9.5-9.7 m)
        Assert.InRange(model.BoundsMin.Y, -0.01f, 0.01f);                     // tracks on the ground plane
    }
}
