using Dirtside.Assets;
using Dirtside.Places;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Xunit;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (warart; the owner: "no placeholders", replace every stand-in): no war building kind is drawn as WarYard's boxes or with a names.json stand-in. Each is drawn
/// with its own model and its own ruin, both loading with three levels; barbed wire and tank traps, drawn piece by piece, have every piece. Banks and trench lines are drawn by
/// the land. Kinds made by other tracks of v0.1.2 (homes and piles: economy; warrens: warrenart) are held to the same rule once their models are joined.
/// No graphics card, no game: the files and the rules for choosing them only. Seen failing once (docs/reports/v012-warart.md).</summary>
public class NoStandInPlacesTests
{
    private static readonly float[] Tiles = Enumerable.Repeat(1f, LayerCount()).ToArray();
    private static int LayerCount()
    {
        using var j = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "textures", "places", "layers.json"))); return j.RootElement.GetProperty("layers"u8).GetArrayLength();
    }
    private static string Folder => Environment.GetEnvironmentVariable("DIRTSIDE_PLACES") is { Length: > 0 } d ? d : Path.Combine(AssetFolder.Find(), "places");
    private static Func<string, bool> In(string dir) => k => File.Exists(Path.Combine(dir, k + ".place"));

    private static string? StandIn(string kind)
    {
        using var names = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetFolder.Find(), "places", "names.json")));
        return names.RootElement.GetProperty("stands"u8).TryGetProperty(kind, out var s) ? s[0].GetString() : null;
    }

    private static BuildingInfo Info(int i, BattleData.BuildingData b) => new(i, b.Name, b.Shown, b.Means, b.Whose, b.Does, b.Cost, b.Seconds, b.Crew, b.Reach, b.HalfWide, b.HalfDeep, b.Height, b.CanBuild, "");

    /// <summary>What is wrong with how these kinds are drawn from the place files in dir: empty when every one has its own model (or all its pieces), and its own ruin.</summary>
    private static List<string> Problems(string dir, IEnumerable<(int Number, BattleData.BuildingData Kind)> kinds)
    {
        var bad = new List<string>(); var exists = In(dir);
        bool Loads(string file) { try { return PlaceModel.Load(Path.Combine(dir, file + ".place"), Tiles).Levels.Count == 3; } catch (AssetException) { return false; } }
        foreach (var (_, k) in kinds)
        {
            if (WarYard.PiecesOf(k.Does) is { } pieces) { foreach (var p in pieces) if (!exists(p) || !Loads(p)) bad.Add($"{k.Name}: piece {p} is missing or broken"); continue; } // wire and traps (lines too): by their pieces
            if (k.Does.IsLine()) continue; // banks and trench lines: the land itself
            var file = PlaceFiles.Choose(k.Name, StandIn(k.Name), exists);
            if (file != k.Name) { bad.Add(file is null ? $"{k.Name}: no model, drawn as boxes" : $"{k.Name}: drawn with the stand-in {file}"); continue; }
            if (!Loads(file)) { bad.Add($"{k.Name}: its model does not load with three levels"); continue; }
            if (k.Name.EndsWith("_ruin", StringComparison.Ordinal) || k.Does == Purpose.Pile) continue; // a ruin kind of its own (the warrens' fallen stacks); a pile leaves no ruin (emptied or blown apart it is gone)
            var ruin = PlaceFiles.RuinOf(k.Name, file, exists); if (ruin is null || !Loads(ruin)) bad.Add($"{k.Name}: no ruin of its own");
        }
        return bad;
    }

    private static (int, BattleData.BuildingData)[] Kinds(Side side) => BattleData.Load().Buildings.Select((b, i) => (i, b)).Where(x => x.b.Whose == side).ToArray();

    [Fact]
    public void NoKindOfOursIsDrawnAsBoxesOrAStandIn()
    {
        var ours = Kinds(Side.Humans); Assert.True(ours.Length >= 25);
        Assert.Equal([], Problems(Folder, ours));
        if (Folder == Path.Combine(AssetFolder.Find(), "places")) foreach (var (i, k) in ours) Assert.False(WarYard.DrawsBoxes(Info(i, k)), $"{k.Name}: WarYard draws boxes for it");
    }

    [Fact]
    public void NoBugKindIsDrawnAsBoxesOrAStandIn()
    {
        var theirs = Kinds(Side.Bugs); Assert.NotEmpty(theirs);
        Assert.Equal([], Problems(Folder, theirs));
    }

    /// <summary>The check itself: a kind whose model is taken away is named, and so is one with no ruin or a piece missing; with the files there, nothing is.</summary>
    [Fact]
    public void TheCheckNamesAKindWhoseModelIsGone()
    {
        var all = BattleData.Load().Buildings.Select((b, i) => (i, b)).ToArray(); var furnace = all.Where(x => x.b.Name == "advanced_furnace").ToArray(); var wire = all.Where(x => x.b.Does == Purpose.Wire).ToArray();
        Assert.Single(furnace); Assert.Single(wire);
        var dir = Path.Combine(Path.GetTempPath(), $"nostandin_{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        try
        {
            string[] files = ["advanced_furnace", "advanced_furnace_ruin", .. WarYard.WirePieces];
            foreach (var f in files) File.Copy(Path.Combine(AssetFolder.Find(), "places", f + ".place"), Path.Combine(dir, f + ".place"));
            Assert.Equal([], Problems(dir, [.. furnace, .. wire]));
            File.Delete(Path.Combine(dir, "advanced_furnace_ruin.place")); Assert.Contains("advanced_furnace: no ruin of its own", Problems(dir, furnace));
            File.Delete(Path.Combine(dir, "advanced_furnace.place")); Assert.Contains("advanced_furnace: no model, drawn as boxes", Problems(dir, furnace));
            File.Delete(Path.Combine(dir, "barbed_wire_cut.place")); Assert.Contains(Problems(dir, wire), p => p.Contains("barbed_wire_cut"));
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>The new places load with their ruins and pieces: the crate's three bays are STACK parts (a bay empties from the top), each bay and the empty box load on their own,
    /// the spotlight's yoke, lamp and shutters load, and the advanced furnace's steel shows what it holds.</summary>
    [Fact]
    public void TheNewPlacesLoadWithTheirRuinsAndPieces()
    {
        var dir = Path.Combine(AssetFolder.Find(), "places"); PlaceModel Load(string n) => PlaceModel.Load(Path.Combine(dir, n + ".place"), Tiles);
        foreach (var n in new[] { "advanced_furnace", "crate", "spotlight" }) { Assert.Equal(3, Load(n).Levels.Count); Assert.Equal(3, Load(n + "_ruin").Levels.Count); }
        Assert.Equal(3, Load("crate").Parts.Count(p => p.Type == PartMotion.Stack));
        foreach (var n in new[] { "crate_cartridges", "crate_shells", "crate_rockets" }) Assert.Single(Load(n).Parts, p => p.Type == PartMotion.Stack);
        string[] pieces = ["crate_box", "spotlight_yoke", "spotlight_lamp", "spotlight_shutters", .. WarYard.WirePieces, .. WarYard.TrapPieces];
        foreach (var n in pieces) Assert.Equal(3, Load(n).Levels.Count);
        Assert.Contains(Load("advanced_furnace").Parts, p => p.Type == PartMotion.Stack);
    }
}
