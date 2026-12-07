using System.Numerics;
using System.Reflection;
using Dirtside.Assets;
using Dirtside.Crowd;
using Dirtside.Gfx;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.2 bugart (wave 1): does-it-break checks only, no graphics card. Every bug kind in bodies.json loads its own model, gore model, body file and every
/// clip it names (a missing file names itself), and none is drawn as a stand-in made in code; every bug kind carries its night glow dots and the three kill
/// sockets; the crowd shaders still compile with the glow; the night's glow is zero by day. Each was seen failing once (docs/reports/v012-bugart.md).</summary>
public class BugArtTests
{
    private static readonly BattleData Data = BattleData.Load();
    public static TheoryData<string> Bugs() { var t = new TheoryData<string>(); foreach (var k in Data.Kinds.Where(k => k.Side == "bugs")) t.Add(k.Name); return t; }

    private static CrowdKind Load(string name, List<string> said)
    {
        var k = Data.Kinds.First(k => k.Name == name);
        return CrowdKind.Load(new KindInfo(name, Side.Bugs, false, k.Radius, k.Height, StandIn.Shells, Data.BugParts), said.Add);
    }

    [Theory, MemberData(nameof(Bugs))]
    public void EveryBugKindLoadsItsOwnFiles(string name)
    {
        var assets = AssetFolder.Find(); var models = Path.Combine(assets, "models");
        foreach (var file in new[] { name + ".glb", name + ".gore.glb", name + ".body.json" }) Assert.True(File.Exists(Path.Combine(models, file)), $"missing: assets/models/{file}");
        var said = new List<string>(); var kind = Load(name, said);
        Assert.DoesNotContain(said, s => s.Contains("BROKEN", StringComparison.Ordinal) || s.Contains("knows no part", StringComparison.Ordinal) || s.Contains("is missing from", StringComparison.Ordinal));
        Assert.False(kind.Source.Model.Path.StartsWith("generated:", StringComparison.Ordinal), $"{name} is drawn as a stand-in made in code");
        Assert.False(kind.Source.Painted, $"{name} is painted in code (CrowdInsect)");
        Assert.True(kind.Source.Clips.Length >= 9, $"{name} has {kind.Source.Clips.Length} clips");
        foreach (var act in new[] { Act.Idle, Act.Walk, Act.Run, Act.Strike, Act.Flinch, Act.Emerge, Act.Dead }) Assert.True(kind.Acts[(int)act] is { Length: > 0 } p && p[0].Clip < kind.Clips.Length - 1, $"{name}: no clip of its own for {act}");
        var gore = GlbLoader.Load(Path.Combine(models, name + ".gore.glb")); Assert.True(gore.Nodes.Count >= 12, $"{name}.gore.glb has {gore.Nodes.Count} pieces");
    }

    [Theory, MemberData(nameof(Bugs))]
    public void EveryBugKindGlowsAtNightAndHasItsKillSockets(string name)
    {
        var kind = Load(name, []);
        foreach (var lod in kind.Lods) Assert.True(lod.Skins.Count(s => (s.Glow & 255) > 2) > lod.Skins.Length / 50, $"{name}: almost no glow dots in a level of {lod.Skins.Length} vertices");
        foreach (var socket in new[] { "grip_l", "grip_r", "jaw" })
        {
            Assert.True(kind.Source.Sockets.TryGetValue(socket, out var joint), $"{name}: no socket {socket}");
            Assert.Contains(joint, kind.Source.Model.Skeleton!.Names); Assert.True(kind.Source.Points.ContainsKey(socket), $"{name}: socket {socket} has no point");
        }
    }

    [Fact]
    public void TheCrowdShadersCompileWithTheGlow()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var shader in new[] { "crowd.vert", "crowd.frag" }) { object?[] args = [shader, null]; Assert.True(((byte[])spirv.Invoke(null, args)!).Length > 1000, shader); }
    }

    [Fact]
    public void BugsGlowOnlyAtNight()
    {
        var look = Data.Look; Assert.Equal(Vector3.Zero, new Vector3(BugGlow.Of(look, 0).X, BugGlow.Of(look, 0).Y, BugGlow.Of(look, 0).Z));
        var night = BugGlow.Of(look, 1); Assert.True(night.Y > 0 && night.Y > night.Z, "pale yellow-green at night"); Assert.Equal(look.Day!.BugFade, night.W);
        Assert.Equal(Vector4.Zero with { W = look.Day.BugFade }, BugGlow.Of(look, float.NaN));
    }
}
