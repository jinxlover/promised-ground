using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5, items 7, 20 and 35 (the vehicles-wire track): does-it-crash-or-break checks for the picture's side of the vehicle models. The art is on its own branch until the owner
/// approves it, so these load small fixtures made in a temp folder from the Ox's gun files under the truck's, Sower's and Plough's names (and, when DIRTSIDE_ART_ASSETS names a folder
/// with the art branch's assets in it, the real files too). A sidecar with three variants loads and picks one for every health; a missing or broken file falls back without throwing.
/// The rules' side (wrecks, places, seats) is in Dirtside.Sim.Tests/TruckModelTests.cs.</summary>
public sealed class TruckModelTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dirtside-truck-" + Guid.NewGuid().ToString("N")[..8]);
    private string Assets => Path.Combine(_root, "assets");
    private static readonly KindInfo Truck = new("truck", Side.Humans, false, 2.0f, 3.05f, [], []);

    public TruckModelTests() { Directory.CreateDirectory(Path.Combine(Assets, "models")); Directory.CreateDirectory(Path.Combine(Assets, "textures", "models")); }
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    /// <summary>A model named <paramref name="name"/> in the fixture: the Ox's gun's files under that name.</summary>
    private void Model(string name)
    {
        var real = AssetFolder.Find(); File.Copy(Path.Combine(real, "models", "ox_gun.glb"), Path.Combine(Assets, "models", name + ".glb"), true); File.Copy(Path.Combine(real, "models", "ox_gun.body.json"), Path.Combine(Assets, "models", name + ".body.json"), true);
        var set = Path.Combine(Assets, "textures", "models", name, "body"); Directory.CreateDirectory(set); foreach (var f in Directory.GetFiles(Path.Combine(real, "textures", "models", "ox_gun", "body"))) File.Copy(f, Path.Combine(set, Path.GetFileName(f)), true);
    }

    private static string Seats => string.Join(", ", Enumerable.Range(0, 11).Select(k => FormattableString.Invariant($"{{ \"at\": [{-0.05f - k % 6 * 0.6f}, 1.85, {(k < 5 ? 0.95f : -0.95f)}], \"face\": [0, 0, {(k < 5 ? -1 : 1)}] }}")));
    private void TruckSidecar(string? extra = null) => File.WriteAllText(Path.Combine(Assets, "models", "truck.vehicle.json"),
        $"{{ \"kind\": \"wheeled\", \"variants\": {{ \"repaired\": \"truck\", \"damaged\": \"truck_damaged\", \"wreck\": \"truck_wreck\" }}, \"seats\": [{Seats}], \"bed\": {{ \"centre\": [-1.65, 1.4, 0], \"half\": [1.85, 0, 0.3] }}{extra} }}");

    [Fact]
    public void A_sidecar_with_three_variants_loads_and_picks_one_for_every_health()
    {
        foreach (var n in new[] { "truck", "truck_damaged", "truck_wreck" }) Model(n); TruckSidecar(); var said = new List<string>();
        var truck = CrowdKind.Load(Truck, said.Add, Assets);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN")); Assert.EndsWith("truck.glb", truck.Source.Model.Path);
        Assert.NotNull(truck.Damaged); Assert.NotNull(truck.Wreck); Assert.EndsWith("truck_damaged.glb", truck.Damaged!.Source.Model.Path); Assert.EndsWith("truck_wreck.glb", truck.Wreck!.Source.Model.Path);
        Assert.Equal(11, truck.Seats.Length); Assert.Equal(11, truck.Damaged.Seats.Length); Assert.True(truck.Bed && truck.HasBed); Assert.All(truck.Seats, s => Assert.Equal(1.4f, s.At.Y, 3));
        Assert.Equal(11, truck.Seats.Select(s => (s.At.X, s.At.Z)).Distinct().Count());
        for (var h = 0f; h <= 1.0001f; h += 0.05f) Assert.Same(h < 0.5f ? truck.Damaged : truck, truck.ByHealth(h, false, 0.5f));
        Assert.Same(truck.Wreck, truck.ByHealth(0, true, 0.5f)); Assert.Same(truck.Wreck, truck.ByHealth(1, true, 0.5f));
    }

    /// <summary>Build 5 (W 7.8, the gaps track): the smoke point is read from the sidecar; none given leaves NaN (the stand-in's point is used); a bad one is said, never thrown.</summary>
    [Fact]
    public void The_smoke_point_is_read_and_a_bad_one_falls_back()
    {
        foreach (var n in new[] { "truck", "truck_damaged", "truck_wreck" }) Model(n); var said = new List<string>();
        TruckSidecar(", \"smoke\": { \"at\": [2.9, 2.2, 0.4] }"); var truck = CrowdKind.Load(Truck, said.Add, Assets);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN")); Assert.Equal(new System.Numerics.Vector3(2.9f, 2.2f, 0.4f), truck.SmokeAt);
        TruckSidecar(); Assert.True(float.IsNaN(CrowdKind.Load(Truck, said.Add, Assets).SmokeAt.X));
        TruckSidecar(", \"smoke\": { \"at\": [2.9, \"high\", 0.4] }"); said.Clear(); truck = CrowdKind.Load(Truck, said.Add, Assets);
        Assert.True(float.IsNaN(truck.SmokeAt.X)); Assert.Contains(said, s => s.Contains("BROKEN FILE")); Assert.EndsWith("truck.glb", truck.Source.Model.Path);
    }

    [Fact]
    public void Missing_or_broken_files_fall_back_without_throwing()
    {
        // No files at all: the stand-in boxes.
        var said = new List<string>(); Assert.Equal("generated:truck", CrowdKind.Load(Truck, said.Add, Assets).Source.Model.Path);
        // The damaged model missing, the wreck's body broken: the repaired model stays, the wreck is drawn as boxes; each said once.
        Model("truck"); Model("truck_wreck"); File.WriteAllText(Path.Combine(Assets, "models", "truck_wreck.body.json"), "{ \"acts\": "); TruckSidecar(); said.Clear();
        var truck = CrowdKind.Load(Truck, said.Add, Assets); Assert.EndsWith("truck.glb", truck.Source.Model.Path); Assert.Null(truck.Damaged); Assert.Null(truck.Wreck);
        Assert.Single(said, s => s.Contains("BROKEN FILE for truck_damaged")); Assert.Single(said, s => s.Contains("BROKEN FILE for truck_wreck"));
        Assert.Same(truck, truck.ByHealth(0.1f, false, 0.5f)); Assert.Null(truck.ByHealth(0, true, 0.5f));
        foreach (var w in Enum.GetValues<WreckKind>()) Assert.True(CrowdKind.WreckStandIn(w, Truck, _ => { }).Lods[0].Triangles > 0);
        // A broken sidecar: the truck is drawn, said.
        File.WriteAllText(Path.Combine(Assets, "models", "truck.vehicle.json"), "{ \"variants\": { \"damaged\": 3 }, \"seats\": [ [1, 2] ] }"); said.Clear();
        Assert.EndsWith("truck.glb", CrowdKind.Load(Truck, said.Add, Assets).Source.Model.Path); Assert.Contains(said, s => s.Contains("BROKEN FILE"));
        // The Plough (its own loader, CrowdPlough.cs, with this reader's wreck): whole, its chain of five loads; one arm piece missing, it is drawn as boxes.
        foreach (var n in new[] { "plough_hull", "plough_cab", "plough_boom", "plough_stick", "plough_bucket", "plough_blade", "plough_wreck" }) Model(n);
        File.WriteAllText(Path.Combine(Assets, "models", "plough.vehicle.json"), """
            { "pieces": { "Hull": "plough_hull", "Turret": "plough_cab", "Gun": "plough_boom", "Stick": "plough_stick", "Bucket": "plough_bucket", "Blade": "plough_blade" }, "turret_at": [0, 1.15, 0], "gun_at": [0.75, 0.55, 0.25],
              "variants": { "repaired": "plough_hull", "wreck": "plough_wreck" },
              "chain": [ { "piece": "plough_cab", "parent": "plough_hull", "at": [0, 1.15, 0], "axis": [0, 1, 0], "min": -180, "max": 180 }, { "piece": "plough_boom", "parent": "plough_cab", "at": [0.75, 0.55, 0.25], "axis": [0, 0, 1], "min": -45, "max": 60 },
                         { "piece": "plough_stick", "parent": "plough_boom", "at": [5.8, 0, 0], "axis": [0, 0, 1], "min": -150, "max": -35 }, { "piece": "plough_bucket", "parent": "plough_stick", "at": [3, 0, 0], "axis": [0, 0, 1], "min": -100, "max": 60 },
                         { "piece": "plough_blade", "parent": "plough_hull", "at": [-1.95, 0.55, 0], "axis": [0, 0, 1], "min": 0, "max": 15 } ],
              "stowed": { "slew": 0, "boom": 0, "stick": -150, "bucket": 40, "blade": 12 }, "tip": [1.19, -1.26, 0],
              "dig_cycle": { "keys": [ { "phase": "reach", "reach": 9, "height": 0.6, "curl": -70 }, { "phase": "bite", "reach": 7, "height": 0.15, "curl": -15 }, { "phase": "scoop", "reach": 6, "height": 0.45, "curl": 50 },
                                       { "phase": "lift", "reach": 6, "height": 2, "curl": 70 }, { "phase": "dump", "reach": 6, "height": 2.2, "curl": -95 } ] } }
            """);
        var plough = new KindInfo("plough", Side.Humans, false, 2.4f, 3.4f, [], []); said.Clear(); var whole = CrowdKind.Load(plough, said.Add, Assets);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN")); Assert.EndsWith("plough_hull.glb", whole.Source.Model.Path); Assert.Equal(5, whole.Chain.Length); Assert.Equal(5, whole.Pieces.Length); Assert.NotNull(whole.Wreck);
        Assert.Equal(-1, whole.Chain[0].Parent); Assert.Equal(2, whole.Chain[3].Parent); Assert.Equal(-150 * MathF.PI / 180, whole.Arm!.Stowed[1], 3);
        File.Delete(Path.Combine(Assets, "models", "plough_stick.glb")); said.Clear();
        Assert.Equal("generated:plough", CrowdKind.Load(plough, said.Add, Assets).Source.Model.Path); Assert.Contains(said, s => s.Contains("BROKEN FILE for the Plough") && s.Contains("plough_stick"));
    }

    /// <summary>The approved art's own files (merged 6 Dec 2026; DIRTSIDE_ART_ASSETS may name another folder): the truck, the Sower and the Plough load whole, none falling back to boxes.</summary>
    [Fact]
    public void The_art_files_load_whole_when_given()
    {
        var art = Environment.GetEnvironmentVariable("DIRTSIDE_ART_ASSETS") is { Length: > 0 } given ? given : AssetFolder.Find(); var said = new List<string>();
        var truck = CrowdKind.Load(Truck, said.Add, art); Assert.NotNull(truck.Damaged); Assert.NotNull(truck.Wreck); Assert.Equal(11, truck.Seats.Length); Assert.True(truck.HasBed);
        var sower = CrowdKind.Sower(Truck, said.Add, art); Assert.EndsWith("sower_hull.glb", sower.Source.Model.Path); Assert.Equal(2, sower.Pieces.Length); Assert.Equal(16, sower.RocketSlots.Length); Assert.NotNull(sower.Rocket); Assert.NotNull(sower.Legs); Assert.NotNull(sower.Damaged); Assert.NotNull(sower.Wreck);
        var plough = CrowdKind.Load(new KindInfo("plough", Side.Humans, false, 2.4f, 3.4f, [], []), said.Add, art); Assert.Equal(5, plough.Chain.Length); Assert.NotNull(plough.Wreck); Assert.Null(plough.Damaged); Assert.True(plough.Arm!.Keys.Length >= 5);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN"));
    }
}
