using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Our soldiers keep the paint contract of docs/BODIES.md, nobody else's soldier stands in, and there is one gravity.</summary>
public class SoldierTests
{
    [Theory, InlineData("soldier_rifle"), InlineData("soldier_gunner"), InlineData("soldier_flame"), InlineData("soldier_sergeant")]
    public void Paint_masks_keep_the_contract(string name)
    {
        var kind = CrowdKind.Load(new KindInfo(name, Side.Humans, false, 0.4f, 1.85f, ["standard"], []), s => Assert.DoesNotContain("BROKEN", s));
        Assert.NotNull(kind.Source.Coat); Assert.True(kind.Joints <= 48); int[] most = [8000, 1800, 250]; for (var d = 0; d < 3; d++) Assert.InRange(kind.Lods[d].Triangles, 50, most[d]);
        var folder = Path.GetDirectoryName(kind.Source.Coat!.Masks)!; var paint = TextureLoad.Decode(kind.Source.Coat.Masks); var diffuse = TextureLoad.Decode(Path.Combine(folder, "Diffuse.png")); Assert.Equal(diffuse.Width, paint.Width * 2);
        var sum = new double[5]; var many = new int[5]; static double Linear(byte b) => Math.Pow((b / 255.0 + 0.055) / 1.055, 2.4);
        for (var y = 0; y < paint.Height; y++) for (var x = 0; x < paint.Width; x++)
        {
            var o = (y * paint.Width + x) * 4; var p = ((y * 2 + 1) * diffuse.Width + x * 2 + 1) * 4; if (diffuse.Rgba[p + 3] < 128) continue;
            var zone = 0; for (var c = 0; c < 4; c++) if (paint.Rgba[o + c] > 127) { Assert.Equal(0, zone); zone = c + 1; } sum[zone] += Linear(diffuse.Rgba[p + 1]); many[zone]++;
        }
        for (var z = 0; z < 5; z++) { Assert.True(many[z] > 500, $"{name}: zone {z} has {many[z]} texels"); Assert.InRange(sum[z] / many[z], 0.195, 0.237); }
        // The orange can be on either shoulder, and the far soldier still wears all five zones.
        var model = kind.Source.Model; int Zone(MeshVertex v) { var o = (Math.Clamp((int)(v.Uv.Y * paint.Height), 0, paint.Height - 1) * paint.Width + Math.Clamp((int)(v.Uv.X * paint.Width), 0, paint.Width - 1)) * 4; for (var c = 0; c < 4; c++) if (paint.Rgba[o + c] > 127) return c + 1; return 0; }
        foreach (var lod in model.Lods) { var v = lod.Parts.SelectMany(p => p.Vertices).ToArray(); for (var z = 1; z < 5; z++) Assert.Contains(v, q => Zone(q) == z); Assert.Contains(v, q => Zone(q) == 3 && q.Position.Z < -0.1f); Assert.Contains(v, q => Zone(q) == 3 && q.Position.Z > 0.1f); }
    }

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
