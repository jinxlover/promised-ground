using System.Text.Json;
using System.Text.Json.Nodes;
using Dirtside.Ground;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Xunit;

namespace Dirtside.Tests;

/// <summary>Item 32 (look-wire W4): the ground pass builds with the look block (every "ground" key read, a missing one fails by name, the ground shaders compile), a missing
/// new texture or spire falls back to today's, and no crack glows inside our influence or near a start. Crash checks: no picture, no graphics card.</summary>
public sealed class LookWireTests
{
    private static string Repo() { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Dirtside.sln"))) d = Path.GetDirectoryName(d)!; return d; }

    private sealed class Flat : ILand
    {
        public ulong Seed => 7; public double HalfSize => 8000;
        public float Height(double x, double z) => 0;
        public float Sample(double x, double z, out LandKind kind) { kind = default; return 0; }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    [Fact]
    public void The_ground_pass_builds_with_the_look_block_and_falls_back_without_new_textures()
    {
        // Every "ground" key is read; a missing one stops the picture with its name.
        var look = BattleData.Load().Look; var g = GroundNumbers.From(look); Assert.InRange(g.Alive, 0, 1); Assert.True(g.CrackEvery >= 1);
        var planet = JsonNode.Parse(File.ReadAllText(Path.Combine(Repo(), "data", "battle", "planet.json")))!;
        foreach (var key in new[] { "ashTufts", "startClear", "spores" })
        {
            var cut = planet.DeepClone(); Assert.True(cut["look"]!["ground"]!.AsObject().Remove(key));
            var e = Assert.Throws<InvalidDataException>(() => GroundNumbers.From(BattleData.ReadLook(JsonSerializer.Deserialize<JsonElement>(cut.ToJsonString()))));
            Assert.Contains(key, e.Message);
        }
        // The ground shaders compile with the look block (every shader, as the game does at start).
        var to = Path.Combine(Path.GetTempPath(), "dirtside-lookwire-shaders-" + Environment.ProcessId); try { Assert.True(Dirtside.Gfx.ShaderLoader.CompileAll(to) > 50); } finally { if (Directory.Exists(to)) Directory.Delete(to, true); }
        // Textures and spires: the new planet's where a whole set is there, today's otherwise.
        var folder = Path.Combine(Path.GetTempPath(), "dirtside-lookwire-files-" + Environment.ProcessId); Directory.CreateDirectory(folder);
        try
        {
            void Touch(string n) => File.WriteAllBytes(Path.Combine(folder, n), []);
            Assert.All(GroundPass.TextureFiles(folder).Zip(GroundPass.Materials), p => Assert.EndsWith(p.Second + "_a.png", p.First.Colour));
            Touch("fungus_a.png"); Assert.EndsWith("grass_n.png", GroundPass.TextureFiles(folder)[0].Normal); // half a pair: today's
            Touch("fungus_n.png"); Assert.EndsWith("fungus_a.png", GroundPass.TextureFiles(folder)[0].Colour); Assert.EndsWith("clods_a.png", GroundPass.TextureFiles(folder)[1].Colour);
            foreach (var n in GroundDressing.DeadTrees) Touch(n + ".glb"); Touch("spire_a.glb");
            Assert.Equal(GroundDressing.DeadTrees, GroundDressing.TreeNames(folder)); // one spire is not a grove
            foreach (var n in GroundDressing.Spires) Touch(n + ".glb"); Assert.Equal(GroundDressing.Spires, GroundDressing.TreeNames(folder));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void Every_spire_loads_under_its_budget()
    {
        // The spires are approved and merged (6 Dec 2026): all four must be there. DIRTSIDE_SPIRES may name another folder holding them; else the game's own models.
        var folder = Environment.GetEnvironmentVariable("DIRTSIDE_SPIRES") is { Length: > 0 } f ? f : Path.Combine(Repo(), "assets", "models");
        Assert.All(GroundDressing.Spires, n => Assert.True(File.Exists(Path.Combine(folder, n + ".glb")), $"{n}.glb is missing: the dead trees would stand in for the spires"));
        foreach (var n in GroundDressing.Spires)
        {
            var m = Dirtside.Assets.GlbLoader.Load(Path.Combine(folder, n + ".glb")); Assert.Equal(2, m.Lods.Count);
            Assert.InRange(m.Lods[0].TriangleCount, 12, 4500); Assert.InRange(m.Lods[1].TriangleCount, 12, 600);
            Assert.All(m.Materials, x => Assert.Contains(x.Name.Split('.')[0], Dirtside.Render.MeshPass.MaterialLibrary));
        }
    }

    [Fact]
    public void No_crack_glows_inside_our_influence_or_near_a_start()
    {
        var land = new Flat(); var g = GroundNumbers.From(BattleData.Load().Look) with { Alive = 0, Districts = 4 }; // all dead ground, so districts are found
        GlowField.Start[] starts = [new(-5000, -5000, 0), new(5000, 5000, 600)];
        var districts = new System.Numerics.Vector3[GlowField.MostDistricts]; var n = GlowField.Districts(land, land.HalfSize, g, starts, districts); Assert.True(n > 0, "no volcanic district on dead ground");
        // Our influence: a circle over the first district's middle.
        var d0 = districts[0]; const float R = 400; float Edge(float x, float z) => R - MathF.Sqrt((x - d0.X) * (x - d0.X) + (z - d0.Y) * (z - d0.Y));
        var cells = new byte[GlowField.Side * GlowField.Side]; var lit = GlowField.Make(land, land.HalfSize, g, districts.AsSpan(0, n), starts, Edge, cells);
        Assert.True(lit > 0, "nothing glows at all: the check would prove nothing");
        var size = (float)(2 * land.HalfSize / GlowField.Side);
        for (var j = 0; j < GlowField.Side; j++) for (var i = 0; i < GlowField.Side; i++)
        {
            if (cells[j * GlowField.Side + i] == 0) continue; float x0 = (float)(i * size - land.HalfSize), z0 = (float)(j * size - land.HalfSize);
            foreach (var (x, z) in new[] { (x0, z0), (x0 + size, z0), (x0, z0 + size), (x0 + size, z0 + size), (x0 + size / 2, z0 + size / 2) })
            {
                Assert.True(Edge(x, z) < 0, $"a glowing square at {x:0}, {z:0} lies inside our influence");
                foreach (var s in starts) Assert.True(MathF.Sqrt((x - s.X) * (x - s.X) + (z - s.Z) * (z - s.Z)) - s.R >= g.StartClear, $"a glowing square at {x:0}, {z:0} lies within {g.StartClear} m of a start");
            }
        }
        // The influence really covered glowing ground: without it the same district glows there.
        var free = new byte[cells.Length]; GlowField.Make(land, land.HalfSize, g, districts.AsSpan(0, n), starts, null, free); Assert.True(free.Count(b => b > 0) > lit);
    }
}
