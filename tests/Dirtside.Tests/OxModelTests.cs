using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Render;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4, b4-tankmodel: crash checks only. The Ox's three pieces (tools/blender/build_ox.py) load through the game's own loaders
/// as crowd kinds from their files (not a stand-in), and its sidecar reads as a vehicle.</summary>
public class OxModelTests
{
    [Theory, InlineData("ox_hull", 7.0f, 7.4f), InlineData("ox_turret", 4.5f, 5.0f), InlineData("ox_gun", 4.5f, 5.2f)]
    public void The_ox_pieces_load_from_their_files(string name, float shortest, float longest)
    {
        var said = new List<string>();
        var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 3.6f, 2.7f, [], []), said.Add);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN"));
        Assert.EndsWith(name + ".glb", kind.Source.Model.Path);
        Assert.True(kind.Lods.Length >= 2 && kind.Lods[0].Triangles > kind.Lods[^1].Triangles);
        var model = kind.Source.Model; var length = model.BoundsMax.X - model.BoundsMin.X;
        Assert.InRange(length, shortest, longest);
        Assert.All(model.Materials, m => Assert.Equal("own.body", m.Name));
        Assert.True(File.Exists(Path.Combine(MeshPass.OwnSetFolder(model, "body"), "paint.png")));
    }

    [Fact]
    public void The_ox_sidecar_reads_as_a_vehicle()
    {
        var spec = VehicleSpec.Load(Path.Combine(AssetFolder.Find(), "models", "ox.vehicle.json"));
        Assert.Equal("tracked", spec.Kind);
        Assert.True(spec.Contacts.Length >= 3);
        Assert.True(spec.Muzzle.X > 3);
    }
}
