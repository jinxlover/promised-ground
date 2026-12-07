using Dirtside.Assets;
using Dirtside.Places;
using Xunit;

namespace Dirtside.Tests;

/// <summary>The places' files and the test bastion (no graphics card).</summary>
public class PlaceTests
{
    /// <summary>One tile size per material layer, as many as assets/textures/places/layers.json names (v0.1.1: the bug works' layers added after the 18).</summary>
    private static readonly float[] Tiles = Enumerable.Repeat(1f, LayerCount()).ToArray();
    private static int LayerCount()
    {
        using var j = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "textures", "places", "layers.json"))); return j.RootElement.GetProperty("layers"u8).GetArrayLength();
    }
    private static string Folder => Path.Combine(AssetFolder.Find(), "places");

    [Fact]
    public void EveryPlaceLoadsWithThreeShrinkingLevels()
    {
        var files = Directory.GetFiles(Folder, "*.place"); Assert.True(files.Length >= 30);
        foreach (var f in files)
        {
            var m = PlaceModel.Load(f, Tiles); Assert.Equal(3, m.Levels.Count); Assert.Equal(Path.GetFileNameWithoutExtension(f), m.Name);
            for (var i = 0; i < 3; i++)
            {
                var l = m.Levels[i]; Assert.True(l.Indices.Length >= 6, f); Assert.True(i == 0 || l.Indices.Length <= m.Levels[i - 1].Indices.Length, f); Assert.InRange(l.StillIndices, 0, l.Indices.Length);
                Assert.All(l.Vertices, v => Assert.InRange(v.Part, 0, m.Parts.Count));
            }
            Assert.True(m.Levels[0].Indices.Length / 3 < 25000, f);
        }
    }

    [Fact]
    public void ABrokenFileSaysWhichOne()
    {
        var good = File.ReadAllBytes(Path.Combine(Folder, "machine_belt.place")); var p = Path.Combine(Path.GetTempPath(), $"broken_{Guid.NewGuid():N}.place");
        try { File.WriteAllBytes(p, good[..(good.Length / 2)]); Assert.Contains("broken_", Assert.Throws<AssetException>(() => PlaceModel.Load(p, Tiles)).Message); } finally { File.Delete(p); }
    }

    [Fact]
    public void TheTestBastionAndEveryStandInHaveModels()
    {
        Assert.All(TestBastion.Build().Kinds, k => Assert.True(PlaceModel.Exists(k), k));
        using var names = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "names.json")));
        Assert.All(names.RootElement.GetProperty("stands").EnumerateObject(), n => Assert.True(PlaceModel.Exists(n.Value[0].GetString()!), n.Name));
    }

    // ---- Build 5 (buildings-wire W4, item 8 and owner answer 7). Each was seen failing once (docs/reports/b5-buildings-wire.md). The models themselves are on art/b5-buildings
    // until the owner's yes, so these use small fixtures: real files of this folder copied under the new names into a temp folder outside the repo.
    private static string Fixture(params (string As, string From)[] files)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"places_{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        foreach (var (name, from) in files) File.Copy(Path.Combine(Folder, from + ".place"), Path.Combine(dir, name + ".place")); return dir;
    }
    private static Func<string, bool> In(string dir) => k => File.Exists(Path.Combine(dir, k + ".place"));

    /// <summary>A kind with its own file is drawn with it, even while names.json still has a stand-in line for it (the old Find put the line first); the line is used only without one.
    /// names.json no longer has the steam_engine and pump lines.</summary>
    [Fact]
    public void AKindsOwnFileBeatsItsNamesJsonLine()
    {
        var dir = Fixture(("steam_engine", "machine_tank"), ("machine_works", "machine_works"));
        try
        {
            var file = PlaceFiles.Choose("steam_engine", "machine_works", In(dir)); Assert.Equal("steam_engine", file); Assert.Equal(3, PlaceModel.Load(Path.Combine(dir, file + ".place"), Tiles).Levels.Count);
            File.Delete(Path.Combine(dir, "steam_engine.place")); Assert.Equal("machine_works", PlaceFiles.Choose("steam_engine", "machine_works", In(dir)));
            Assert.Null(PlaceFiles.Choose("nothing", null, In(dir))); Assert.Equal("machine_works", PlaceFiles.Choose("works", null, In(dir))); // the old prefixes still work
        }
        finally { Directory.Delete(dir, true); }
        using var names = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "names.json"))); var stands = names.RootElement.GetProperty("stands"u8);
        Assert.False(stands.TryGetProperty("steam_engine"u8, out _)); Assert.False(stands.TryGetProperty("pump"u8, out _));
    }

    /// <summary>A kind drawn with its own model finds its own ruin; the ruin loads, starts whole, crumbles (health falls to 0) and sinks until its top is under the ground, then is gone.</summary>
    [Fact]
    public void ARuinFileLoadsAndFadesToNothing()
    {
        var dir = Fixture(("depot", "store_shed"), ("depot_ruin", "bastion_rubble"));
        try
        {
            var file = PlaceFiles.Choose("depot", null, In(dir)); var ruin = PlaceFiles.RuinOf("depot", file, In(dir)); Assert.Equal("depot_ruin", ruin);
            var m = PlaceModel.Load(Path.Combine(dir, ruin + ".place"), Tiles); Assert.Equal(3, m.Levels.Count);
            var first = PlaceFiles.Ruin(0, true, m.Max.Y); Assert.False(first.Gone); Assert.True(first.Health >= 0.5f, "a fresh ruin is already crumbling"); Assert.Equal(0, first.Sink);
            var last = first; for (var age = 0.05f; age < 1; age += 0.05f) { var now = PlaceFiles.Ruin(age, true, m.Max.Y); Assert.False(now.Gone); Assert.True(now.Health < last.Health && now.Sink > last.Sink, $"at {age:0.00}"); last = now; }
            var end = PlaceFiles.Ruin(1, true, m.Max.Y); Assert.True(end.Gone); Assert.Equal(0, end.Health); Assert.True(end.Sink > m.Max.Y, "its top is still above the ground");
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Without a ruin file (or drawn with a stand-in), there is no ruin to load and none is asked for; the fallback (the building's own model broken by the shader) is broken
    /// from the start, still sinks to nothing, and a bad age never throws.</summary>
    [Fact]
    public void AMissingRuinFileFallsBackWithoutThrowing()
    {
        var dir = Fixture(("hospital", "house"), ("aid_post_ruin", "bastion_rubble"), ("bunker", "store_shed"), ("bunker_roof", "store_crates"));
        try
        {
            Assert.Null(PlaceFiles.RuinOf("hospital", PlaceFiles.Choose("hospital", null, In(dir)), In(dir)));
            Assert.Null(PlaceFiles.RuinOf("aid_post", PlaceFiles.Choose("aid_post", "hospital", In(dir)), In(dir))); // a stand-in's kind uses the shader's ruin, even beside a stray file
            Assert.Null(PlaceFiles.RuinOf("nothing", null, In(dir))); Assert.Equal("bunker_roof", PlaceFiles.RoofOf("bunker", "bunker", In(dir))); Assert.Null(PlaceFiles.RoofOf("hospital", "hospital", In(dir)));
            foreach (var age in (float[])[0, 0.5f, 1, -3, 7, float.NaN, float.PositiveInfinity]) { var l = PlaceFiles.Ruin(age, false, 6.8f); Assert.Equal(0, l.Health); Assert.True(float.IsFinite(l.Sink) && l.Sink >= 0); }
            Assert.True(PlaceFiles.Ruin(1, false, 6.8f) is { Gone: true, Sink: > 6.8f }); Assert.True(PlaceFiles.Ruin(float.NaN, false, 6.8f).Gone); Assert.False(PlaceFiles.Ruin(0.5f, false, -1).Gone);
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>v0.1.1 buildings with no model yet: the advanced furnace and the ammo crate are plain stand-ins (gameplay before looks).</summary>
    private static readonly string[] StandIns = ["advanced_furnace", "crate"];

    /// <summary>Plan X 8.7: every human war.json building but the lines drawn on the ground (bank, trench, belt, inserter) has its own model and its own ruin, both loadable, and the
    /// model is the file chosen for it. The art (art/b5-buildings) is approved and merged (6 Dec 2026), so this folder must hold them; DIRTSIDE_PLACES may name another folder.</summary>
    [Fact]
    public void EveryWarBuildingHasItsOwnModelAndRuin()
    {
        var dir = Environment.GetEnvironmentVariable("DIRTSIDE_PLACES") is { Length: > 0 } d ? d : Folder; var exists = In(dir);
        using var war = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(AssetFolder.Find())!, "data", "battle", "war.json")));
        var kinds = war.RootElement.GetProperty("buildings"u8).EnumerateArray().Where(b => b.GetProperty("side"u8).GetString() == "humans" && b.GetProperty("does"u8).GetString() is not ("bank" or "trench" or "belt" or "arm")).Select(b => b.GetProperty("name"u8).GetString()!).ToArray();
        Assert.True(kinds.Length >= 20); var have = kinds.Count(k => exists(k));
        Assert.True(have > 0, "no war building has its own model: the approved art (merged 6 Dec 2026) is not in");
        foreach (var k in kinds)
        {
            if (StandIns.Contains(k)) { _ = PlaceFiles.Choose(k, null, exists); continue; } // a stand-in: asking for its file must not throw
            var file = PlaceFiles.Choose(k, null, exists); Assert.Equal(k, file); var ruin = PlaceFiles.RuinOf(k, file, exists); Assert.Equal(k + "_ruin", ruin);
            Assert.Equal(3, PlaceModel.Load(Path.Combine(dir, file + ".place"), Tiles).Levels.Count); Assert.Equal(3, PlaceModel.Load(Path.Combine(dir, ruin + ".place"), Tiles).Levels.Count);
        }
    }

    /// <summary>v0.1.1 (track bugart): every bug kind (war.json side "bugs") has its own grown model and ruin, both load with three levels inside the
    /// layer table, each vertex's growth order is in its Spare byte (frame first, life last, so more than one order), and the burrow, which the plain
    /// battle mode draws too, is chosen there with no stand-in line. The art waits on art/v011-bugs for the owner's yes; DIRTSIDE_PLACES may name that folder.</summary>
    [Fact]
    public void EveryBugWorkHasItsOwnGrownModelAndRuin()
    {
        var dir = Environment.GetEnvironmentVariable("DIRTSIDE_PLACES") is { Length: > 0 } d ? d : Folder; var exists = In(dir);
        using var war = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(AssetFolder.Find())!, "data", "battle", "war.json")));
        var kinds = war.RootElement.GetProperty("buildings"u8).EnumerateArray().Where(b => b.GetProperty("side"u8).GetString() == "bugs").Select(b => b.GetProperty("name"u8).GetString()!).ToArray();
        Assert.Equal(6, kinds.Length); if (!kinds.Any(exists)) return; // the art is not merged into this folder yet
        foreach (var k in kinds)
        {
            var file = PlaceFiles.Choose(k, null, exists); Assert.Equal(k, file); var ruin = PlaceFiles.RuinOf(k, file, exists); Assert.Equal(k + "_ruin", ruin);
            foreach (var f in new[] { file!, ruin! })
            {
                var m = PlaceModel.Load(Path.Combine(dir, f + ".place"), Tiles); Assert.Equal(3, m.Levels.Count); Assert.Empty(m.Parts);
                Assert.True(m.Levels[0].Vertices.Select(v => v.Spare >> 3).Distinct().Count() > 1, $"{f}: every vertex has one growth order");
            }
        }
        using var names = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "names.json")));
        Assert.False(names.RootElement.GetProperty("stands"u8).TryGetProperty("bug_burrow"u8, out _)); Assert.Equal("bug_burrow", PlaceFiles.Choose("bug_burrow", null, exists));
    }
}
