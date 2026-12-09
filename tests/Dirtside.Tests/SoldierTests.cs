using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Our soldiers keep the paint contract of docs/BODIES.md, nobody else's soldier stands in, and there is one gravity.</summary>
public class SoldierTests
{
    [Fact]
    public void One_gravity_for_rules_effects_gore_and_shaders()
    {
        Assert.Equal(8.83f, Planet.Gravity); Assert.Equal(Planet.Gravity, Gore.GoreFluid.Gravity); Assert.Equal(Planet.Gravity, Scene.Emitters.Gravity);
        Assert.Contains("#define GRAVITY 8.83", ShaderLoader.Preprocess(Path.Combine(ShaderLoader.Folder, "fx.comp"), "STAGE_COMPUTE"));
        foreach (var f in Directory.GetFiles(ShaderLoader.Folder)) Assert.DoesNotContain("9.81", File.ReadAllText(f));
    }

    [Fact]
    public void Nothing_rejected_is_left_to_place()
    {
        Assert.Empty(Directory.GetFiles(Path.Combine(AssetFolder.Find(), "places"), "coffin*")); Assert.DoesNotContain(Places.TestBastion.Build().Kinds, k => k.Contains("coffin", StringComparison.Ordinal));
        var land = new Earth(new Land(7)); foreach (var b in Sim.Battle.BattleField.Country(land, 7, 300).Blocks.Concat(Sim.Battle.BattleField.Barrows(7).Blocks)) Assert.True(File.Exists(Path.Combine(AssetFolder.Find(), "places", b.Kind + ".place")), b.Kind);
        var person = CrowdKind.Load(new KindInfo("colonist", Side.Humans, false, 0.35f, 1.75f, ["worker"], []), _ => { }); Assert.EndsWith("worker.glb", person.Source.Model.Path); // the colonist wears the worker's own body since Build 4 (B4WorkerLookTests)
    }
}
