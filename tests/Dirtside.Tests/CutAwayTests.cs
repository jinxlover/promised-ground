using System.Reflection;
using System.Text.RegularExpressions;
using Dirtside.Gfx;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.2 (cutaway W3): crash and break checks for seeing inside buildings (Places/CutAway.cs). No graphics card, no game run.</summary>
public class CutAwayTests
{
    private static readonly float[] Floors = [0.35f, 4.55f, 8.75f];

    [Fact]
    public void TheCutHeightEasesAndClamps()
    {
        const float top = 12f; var now = top; var want = CutAway.HeightOf(Floors, 0, 2.2f, top); Assert.Equal(2.55f, want, 3);
        for (var i = 0; i < 60; i++) { now = CutAway.Ease(now, want, 1 / 60f, 0.3f, top); Assert.InRange(now, 0, top); }
        Assert.Equal(want, now, 2); // 0.3 s eases all the way
        Assert.True(CutAway.Ease(top, want, 1 / 60f, 0.3f, top) > want); // one frame does not jump
        Assert.Equal(top, CutAway.HeightOf(Floors, 3, 2.2f, top)); // above the top floor: the whole building
        Assert.Equal(4.55f - 0.25f, CutAway.HeightOf(Floors, 0, 9f, top), 3); // never into the floor above
        Assert.Equal(top, CutAway.HeightOf(Floors, 2, 50f, top)); // never over the top
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, -5f, 99f })
        {
            Assert.InRange(CutAway.Ease(bad, want, 1 / 60f, 0.3f, top), 0, top); Assert.InRange(CutAway.Ease(now, bad, 1 / 60f, 0.3f, top), 0, top); Assert.InRange(CutAway.Ease(now, want, bad, bad, top), 0, top);
            Assert.InRange(CutAway.HeightOf(Floors, 1, bad, top), 0, top);
        }
        Assert.Equal(3, CutAway.LevelFor(1, 9, 3)); Assert.Equal(0, CutAway.LevelFor(1, -9, 3)); Assert.Equal(2, CutAway.ClampSteps(9, 1, 3)); Assert.Equal(-1, CutAway.ClampSteps(-9, 1, 3));
        Assert.Equal(1, CutAway.LevelOf(Floors, 4.55f)); Assert.Equal(0, CutAway.LevelOf(Floors, float.NaN));
        Assert.Equal(default, CutAway.Instance(top, top, 0.15f)); Assert.Equal(1f, CutAway.Instance(3f, top, 0.15f).Z);
    }

    [Fact]
    public void ABuildingInFogNeverCuts()
    {
        foreach (var ours in new[] { false, true })
            foreach (var picked in new[] { false, true })
                foreach (var metres in new[] { 0f, 10f, 139f, 500f, float.NaN })
                    Assert.False(CutAway.Shows(metres, 140, watched: false, ours, picked, open: false));
        Assert.True(CutAway.Shows(60, 140, true, true, false, false)); Assert.True(CutAway.Shows(60, 140, true, false, true, false));
        // review: the fog, flag and eggs are copied from the rules at once after the table is made, then every 5 ticks (it wrapped on long.MinValue and never copied)
        Assert.True(CutAway.CopyDue(0, long.MinValue)); Assert.True(CutAway.CopyDue(123_456, long.MinValue)); Assert.False(CutAway.CopyDue(102, 100)); Assert.True(CutAway.CopyDue(105, 100)); Assert.True(CutAway.CopyDue(50, 100));
        Assert.False(CutAway.Shows(60, 140, true, false, false, false)); Assert.False(CutAway.Shows(200, 140, true, true, true, false)); Assert.False(CutAway.Shows(60, 140, true, true, true, open: true));
    }

    [Fact]
    public void ThePlaceInstanceMatchesItsShaderTwinAndTheShadersCompile()
    {
        var root = AppContext.BaseDirectory; var dir = Path.Combine(root, "shaders"); Assert.True(Directory.Exists(dir), dir);
        var common = File.ReadAllText(Path.Combine(dir, "place_common.glsl"));
        var at = Regex.Matches(common, @"layout\(location = (\d+)\) in vec4 i[A-Z]\w*;").Select(m => int.Parse(m.Groups[1].Value)).ToArray();
        Assert.Equal(PlacePass.InstanceVectors, at.Length); Assert.Equal(Enumerable.Range(6, at.Length), at); // one vec4 a field, in order from location 6
        Assert.Equal(PlacePass.InstanceVectors * 16, System.Runtime.CompilerServices.Unsafe.SizeOf<PlaceInstance>());
        Assert.Equal(PlacePass.InstanceVectors, typeof(PlaceInstance).GetFields().Length);
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var name in new[] { "place.vert", "place.frag", "place_depth.vert", "place_depth.frag", "place_velocity.frag" }) Assert.True(((byte[])spirv.Invoke(null, [name, null])!).Length > 500, name);
    }

    [Fact]
    public void AskingForABodyInARoomAllocatesNothing()
    {
        var table = new CutTable(800);
        for (var i = 0; i < 800; i++) Assert.True(table.Add(new CutEntry { Id = i * 7 + 3, Floors = Floors, Top = 12, Size = 1, Cut = i % 2 == 0 ? 2.55f : 12, Foot = 4, Radius = 9, OursLevel = -1 }));
        Assert.False(table.Add(new CutEntry { Id = 3, Floors = Floors })); Assert.Equal(-1, table.Find(4));
        var was = CutAway.Table; CutAway.Table = table;
        try
        {
            var hidden = 0; void Run(int n) { for (var b = 0; b < n; b++) { if (CutAway.Room(b % 6000, (b % 3) * 4.2f, out var y, out var above) && above) hidden++; _ = CutAway.Ease(5, 2, 0.016f, 0.3f, 12); _ = CutAway.Instance(2, 12, 0.15f, 0.35f); } }
            Run(1000); var before = GC.GetAllocatedBytesForCurrentThread(); Run(200_000); Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
            Assert.True(hidden > 0); Assert.True(CutAway.Room(3, 0, out var foot, out var low) && foot == 4 && !low); Assert.True(CutAway.Room(3, 8.75f, out _, out var high) && high);
            Assert.False(CutAway.Room(4, 8.75f, out _, out _)); Assert.True(CutAway.At(0.5f, 0.5f) >= 0); Assert.Equal(-1, CutAway.At(500, 500));
        }
        finally { CutAway.Table = was; }
    }
}
