using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5, b5-vehicle-models (art branch, joined only after the owner approves the renders): crash checks only. Every variant (repaired,
/// damaged, wreck) and every piece the truck, Sower and Plough sidecars list loads through the game's own loaders as a crowd kind from its
/// files (not a stand-in), and each sidecar reads as a vehicle. The hulls (sower_hull, plough_hull) also bring their riding pieces.</summary>
public class VehicleModelsTests
{
    [Theory, InlineData("truck"), InlineData("sower"), InlineData("plough")]
    public void Every_variant_and_piece_loads_from_its_files(string family)
    {
        var path = Path.Combine(AssetFolder.Find(), "models", family + ".vehicle.json");
        var spec = VehicleSpec.Load(path);
        Assert.True(spec.Contacts.Length >= 3);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var names = new SortedSet<string>();
        foreach (var v in doc.RootElement.GetProperty("variants"u8).EnumerateObject()) if (!v.Name.StartsWith('_')) names.Add(v.Value.GetString()!);
        if (doc.RootElement.TryGetProperty("pieces"u8, out var pieces)) foreach (var p in pieces.EnumerateObject()) names.Add(p.Value.GetString()!);
        Assert.True(names.Count >= 3);
        foreach (var name in names)
        {
            var said = new List<string>();
            var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 3.6f, 3.0f, [], []), said.Add);
            Assert.DoesNotContain(said, s => s.Contains("BROKEN"));
            Assert.EndsWith(name + ".glb", kind.Source.Model.Path);
            Assert.True(kind.Lods.Length >= 2 && kind.Lods[0].Triangles >= kind.Lods[^1].Triangles);
            if (name.EndsWith("_hull")) Assert.Equal(2, kind.Pieces.Length);
        }
    }
}
