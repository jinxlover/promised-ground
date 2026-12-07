using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1, track bugrules: does-it-break checks only (how it plays is the owner's to see). Each was seen failing once (docs/reports/v011-bugrules.md).</summary>
public class V011BugRulesTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 1200, Squads: 1, Bugs: 300);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static List<Structure> Buildings(BattleSim s) => ((WarState)Field(s, "_w")).Buildings;
    private static int Kind(BattleSim s, string name) => (int)Call(s, "BuildingKind", name)!;
    private static Structure Put(BattleSim s, string name, float x, float z, float built) => (Structure)Call(s, "Place", Kind(s, name), x, z, 0f, built)!;
    private static int Ours(BattleSim s) => Array.FindIndex((Body[])Field(s, "_b"), b => b.Side == Side.Humans && b.Able);
    /// <summary>How burnt the soil is, on average, on a ring round x, z (away from any shell's own crater in the middle).</summary>
    private static float Char(BattleSim s, float x, float z, float r) { var n = 0f; for (var k = 0; k < 24; k++) { var a = k * MathF.Tau / 24; n += s.Earth.Soil(x + r * MathF.Cos(a), z + r * MathF.Sin(a)).Z; } return n / 24; }
    /// <summary>A quiet open spot well away from the ship, the Hive and their works.</summary>
    private static (float X, float Z) Open(BattleSim s, float along)
    {
        var w = (WarState)Field(s, "_w"); float sx = w.Planet.ShipX, sz = w.Planet.ShipZ, hx = w.Planet.HiveX, hz = w.Planet.HiveZ; return (sx + (hx - sx) * along, sz + (hz - sz) * along + 40);
    }

    /// <summary>Our flame hurts a sap garden; one flame brings down is burnt and leaves char; one shells bring down leaves none.</summary>
    [Fact]
    public void FlameBurnsAGardenAndOnlyABurntOneLeavesChar()
    {
        using var s = BattleSim.NewWar(5, Small, With()); s.Step(); var by = Ours(s); var gardens = Buildings(s).Where(b => b.Kind == Kind(s, "hive_garden") && b.Stands).ToArray(); Assert.True(gardens.Length >= 2, "two gardens");
        var g = gardens[0]; var hp = g.Hp; var fx = new Fx { Kind = FxKind.Flame, A = by, B = -1, X = g.X, Z = g.Z, P = 1, W = 1, At = 0.3f };
        Call(s, "Torch", fx); Assert.True(g.Hp < hp, $"a gout on the garden left it at {g.Hp} of {hp}");
        var was = Char(s, g.X, g.Z, 6); g.Hp = 1; Call(s, "Torch", fx); Assert.True(g.Ruin && g.Burnt, "flame didn't bring it down burnt"); Assert.True(Char(s, g.X, g.Z, 6) > was + 0.2f, "a burnt garden left no char");
        var h = gardens[1]; was = Char(s, h.X, h.Z, 6); for (var n = 0; n < 20 && !h.Ruin; n++) Call(s, "Blast", h.X, h.Z, 0.1f, 0, by, -1, 0f, 0f); // howitzer shells
        Assert.True(h.Ruin && !h.Burnt, "shells didn't bring the second garden down"); Assert.True(Char(s, h.X, h.Z, 6) < was + 0.05f, "a garden shells brought down left char");
    }

    /// <summary>A bug hole outlives its raid and any wait; explosives close it (blown in), and so does a team of Engineers sent by Deconstruct (filled), and nothing else.</summary>
    [Fact]
    public void ABugHoleStaysOpenUntilBlownInOrFilled()
    {
        using var s = BattleSim.NewWar(5, Small, With(("hive.hive.hole.fillSeconds", 4))); s.Step(); var by = Ours(s);
        var (x, z) = Open(s, 0.3f); var a = Put(s, "bug_hole", x, z, 1); a.Known = true;
        var hive = (HiveMind)Field(s, "_hive"); hive.Tunnels[0] = new Tunnel { State = 4, Nest = -1, Second = -1, Hole = a.Number, Since = -100000, Sent = true, HoleX = x, HoleZ = z }; // its raid, spent and over
        for (var t = 0; t < 20 * 90; t++) s.Step(); Assert.Equal(0, hive.Tunnels[0].State); Assert.True(a.Stands, "the hole closed by itself, or with its raid");
        var ground = s.Earth.Height(x, z); Call(s, "Blast", x + 1, z, 0.1f, 0, by, -1, 0f, 0f); Assert.True(a.Ruin && !a.Shut, "a shell didn't blow the hole in"); Assert.True(s.Earth.Height(x, z) < ground - 0.3f, "no crater where it was blown in");
        var team = ((Squad[])Field(s, "_squads")).First(q => q.Trade == Trade.Engineers && q.Able > 0); var b = Put(s, "bug_hole", team.X + 25, team.Z, 1); b.Known = true; s.Earth.Crater(b.X, b.Z, 3.5f); var deep = s.Earth.Height(b.X, b.Z);
        s.Give(new Order(OrderKind.Deconstruct, -1, b.X - 2, b.Z - 2, b.X + 2, b.Z + 2)); s.Step(); Assert.True(b.Doomed, "Deconstruct over the hole didn't mark it");
        for (var t = 0; t < 20 * 120 && !b.Ruin; t++) s.Step(); Assert.True(b.Ruin && b.Shut, "Engineers didn't fill the marked hole"); Assert.True(s.Earth.Height(b.X, b.Z) > deep + 0.3f, "its crater wasn't filled");
    }

    /// <summary>A dig raised now cuts the ground at once (about hive.json digCut.depth), and its base stands as high when finished as while it grew; a garden's base doesn't move either.</summary>
    [Fact]
    public void ARaisedDigLowersTheGroundAndNoWorkJumpsWhenFinished()
    {
        using var s = BattleSim.NewWar(5, Small, With()); s.Step(); var e = s.Earth;
        foreach (var (name, along) in new[] { ("hive_pit", 0.4f), ("hive_garden", 0.5f) })
        {
            var (x, z) = Open(s, along); var before = e.Height(x, z); var w = Put(s, name, x, z, 0); var growing = e.Height(x, z);
            if (name == "hive_pit") Assert.True(growing < before - 0.7f * (s.Data.Hive.DigCut ?? new()).Depth, $"the dig cut the ground {before - growing:F2} m");
            w.Built = 0.5f; Call(s, "Finish", w); Assert.True(MathF.Abs(e.Height(x, z) - growing) < 0.01f, $"{name}: its base moved {e.Height(x, z) - growing:F2} m when it finished");
        }
    }
}
