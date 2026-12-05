using System.Numerics;
using System.Text.Json;
using Dirtside.Places;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 3, track labels-ore: labels wait for the mouse to rest (item 5), line pieces snap and turn in steps (item 14), and ore has one colour each, from planet.json (item 13).</summary>
public class B3LabelsOreTests
{
    /// <summary>Not before 0.4 s of rest; hides 0.15 s after the mouse leaves; another building straight after shows at once; much later it waits again.</summary>
    [Fact]
    public void ALabelWaitsForTheMouseToRest()
    {
        var h = new HoverRest { Delay = 0.4f, Linger = 0.15f, Reshow = 0.5f };
        for (var i = 0; i < 3; i++) Assert.Equal(-1, h.Step(5, 0.1f)); // 0.3 s
        Assert.Equal(5, h.Step(5, 0.15f)); // 0.45 s
        Assert.Equal(5, h.Step(-1, 0.1f)); Assert.Equal(-1, h.Step(-1, 0.1f)); // gone 0.2 s after leaving
        Assert.Equal(7, h.Step(7, 0.05f)); // the next building at once
        Assert.Equal(9, h.Step(9, 0.02f)); // sweeping straight across: at once
        for (var i = 0; i < 10; i++) h.Step(-1, 0.1f); Assert.Equal(-1, h.Step(3, 0.1f)); // a second later: waits again
        Assert.Equal(-1, h.Step(3, float.NaN)); Assert.Equal(3, h.Step(3, 0.35f)); // a bad frame time changes nothing
    }

    /// <summary>An end 5 m off snaps on, 7 m off doesn't; ends beat middles; a middle snaps within its own reach. Shift: 80 degrees off the piece before gives 75, the length kept.</summary>
    [Fact]
    public void LinePiecesSnapAndGoStraight()
    {
        (Vector2, Vector2)[] lines = [(new(0, 0), new(0, 40))];
        Assert.Equal(SnapTo.End, LineDraw.Snap(new(3, 44), lines, 6, 3, out var at)); Assert.Equal(new Vector2(0, 40), at);
        Assert.Equal(SnapTo.None, LineDraw.Snap(new(0, 47), lines, 6, 3, out at)); Assert.Equal(new Vector2(0, 47), at);
        Assert.Equal(SnapTo.Middle, LineDraw.Snap(new(2, 20), lines, 6, 3, out at)); Assert.Equal(new Vector2(0, 20), at);
        Assert.Equal(SnapTo.None, LineDraw.Snap(new(float.NaN, 0), lines, 6, 3, out _));
        var before = new Vector2(0, 1); var a = 80 * MathF.PI / 180; var to = LineDraw.Straight(Vector2.Zero, new Vector2(MathF.Sin(a), MathF.Cos(a)) * 20, before, 15);
        var turned = MathF.Atan2(to.X, to.Y) * 180 / MathF.PI; Assert.InRange(MathF.Abs(turned), 74.9f, 75.1f); Assert.InRange(to.Length(), 19.99f, 20.01f);
        var (ja, jb) = LineDraw.Joined(new(0, 0), new(0, 10), true, false, 0.62f); Assert.Equal(new Vector2(0, -0.62f), ja); Assert.Equal(new Vector2(0, 10), jb);
    }

    /// <summary>Every used ore in planet.json has a colour, far from every other (0.25 in linear colour), and the crates, the map and the ground (WarLook) use exactly those.</summary>
    [Fact]
    public void EachOreHasItsOwnColourFromPlanetJson()
    {
        string? path = null; for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null && path is null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "data", "battle", "planet.json"))) path = Path.Combine(d.FullName, "data", "battle", "planet.json");
        Assert.NotNull(path); using var doc = JsonDocument.Parse(File.ReadAllText(path!), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var ores = new List<(Good Good, Vector3 Colour)>(); foreach (var o in doc.RootElement.GetProperty("planet"u8).GetProperty("ores"u8).EnumerateArray())
        {
            if (!o.GetProperty("used"u8).GetBoolean()) continue; var good = Enum.Parse<Good>(o.GetProperty("good"u8).GetString()!, true); if (good == Good.None) continue;
            var c = WarLook.Hex(o.GetProperty("colour"u8).GetString()); Assert.True(c.HasValue, $"{good} has no colour"); if (ores.Exists(x => x.Good == good)) continue; ores.Add((good, c!.Value));
        }
        Assert.Contains(ores, x => x.Good == Good.Iron); Assert.Contains(ores, x => x.Good == Good.Coal);
        for (var i = 0; i < ores.Count; i++)
        {
            Assert.Equal(ores[i].Colour, WarLook.Of(ores[i].Good)); Assert.True(WarLook.IsOre(ores[i].Good));
            for (var j = i + 1; j < ores.Count; j++) Assert.True(Vector3.Distance(ores[i].Colour, ores[j].Colour) >= 0.25f, $"{ores[i].Good} and {ores[j].Good} look alike");
        }
        Assert.Equal(0, OreYard.Lumps(27, 30000, 30000, false, new())); var full = OreYard.Lumps(27, 30000, 30000, true, new()); Assert.True(full > 6); Assert.Equal(6, OreYard.Lumps(27, 0, 30000, true, new()));
        var was = full; for (var left = 30000; left >= 0; left -= 1000) { var n = OreYard.Lumps(27, left, 30000, true, new()); Assert.True(n <= was, $"lumps rose from {was} to {n} as the field was dug"); was = n; }
    }
}
