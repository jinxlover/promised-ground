using Dirtside.Assets;
using Dirtside.Places;
using Xunit;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track owed-rules (window side): does-it-break checks only. Seen failing once (docs/reports/v011-owed-rules.md).</summary>
public class V011OwedTests
{
    private static string Folder => Path.Combine(AssetFolder.Find(), "places");
    private static Func<string, bool> In(string dir) => k => File.Exists(Path.Combine(dir, k + ".place"));
    private static float[] Tiles() { using var j = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "textures", "places", "layers.json"))); return Enumerable.Repeat(1f, j.RootElement.GetProperty("layers"u8).GetArrayLength()).ToArray(); }

    /// <summary>Item 5: a bug hole our Engineers filled is drawn with the art's shovelled-shut model (bug_hole_filled.place), which loads; other kinds have none.
    /// Broken once: the "_filled" name misspelt.</summary>
    [Fact]
    public void AFilledBugHoleHasItsShovelledShutModel()
    {
        var exists = In(Folder); var file = PlaceFiles.Choose("bug_hole", null, exists); Assert.Equal("bug_hole", file);
        var filled = PlaceFiles.FilledOf("bug_hole", file, exists); Assert.Equal("bug_hole_filled", filled);
        var m = PlaceModel.Load(Path.Combine(Folder, filled + ".place"), Tiles()); Assert.NotEmpty(m.Levels); Assert.True(m.Max.Y > m.Min.Y);
        Assert.Null(PlaceFiles.FilledOf("depot", PlaceFiles.Choose("depot", null, exists), exists)); Assert.Null(PlaceFiles.FilledOf("bug_hole", null, exists));
    }
}
