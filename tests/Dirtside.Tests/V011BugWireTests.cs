using System.Numerics;
using System.Reflection;
using Dirtside.Gfx;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track bugwire (plan A1 W1-W5): does-it-break checks only, no graphics card. The place pass's bug-work drawing (growth eased, grown instances, mist and
/// night glow) over 0, 1 and 1,200 works makes nothing new and never runs ahead of the rules; no bug work reaches the ghost queue; the place and ghost shaders compile; with a hole
/// model, the hole draw makes no boxes (fixtures/bugwire/bug_hole.place). Each was seen failing once (docs/reports/v011-bugwire.md).</summary>
public class V011BugWireTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", "bugwire", name + ".place");
    private static PlaceModel Hole() => PlaceModel.Load(Fixture("bug_hole"), Enumerable.Repeat(1f, 25).ToArray());
    private static BuildingInfo Kind(Purpose p, Side side) => new(0, p.ToString(), p.ToString(), "", side, p, new Cost(1, 0, 0, 0), 10, 0, 0, 3, 2.5f, 3, side == Side.Humans, "");

    [Fact]
    public void ThePlacePassDrawsZeroOneAndTwelveHundredBugWorks()
    {
        var m = Hole(); Assert.True(m.Grown); Assert.Equal(0.2f, m.Idle); var look = GrownLook.Read(File.ReadAllText(Path.Combine(FindData(), "interface.json")));
        Assert.True(look.Mist > 0 && look.GlowStrength > 0 && look.LightAt > look.DarkAt, "data/interface.json bugWorks is read");
        float day = GrownLook.Night(GrownLook.HeightOf(new Vector3(0, MathF.Sin(24 * MathF.PI / 180), MathF.Cos(24 * MathF.PI / 180))), look), night = GrownLook.Night(GrownLook.HeightOf(new Vector3(0, -0.2f, 1)), look); // v0.1.2 (night W1): from the sun's height
        Assert.Equal(0, day); Assert.Equal(1, night);
        var places = new PlaceView[1200]; var growth = new GrownLook.Growth[1200]; var drawn = new List<PlaceInstance>(1200); var mist = new List<PlacesPart.SmokeAsk>(4096); var glow = new List<PlaceInstance>(4096);
        var eye = Vector3.Zero;
        void Frame(int n, int tick, float dark)
        {
            drawn.Clear(); mist.Clear(); glow.Clear();
            for (var i = 0; i < n; i++)
            {
                ref var v = ref places[i];
                if (i % 4 == 1 && tick % 60 == 0 && v.Built < 1) v.Built = MathF.Min(1, MathF.Round(v.Built * 20 + 1) / 20); // the rules' twentieths, a step every 3 s
                GrownLook.Step(ref growth[i], v.Built); var at = new Vector3((float)v.X, 0, (float)v.Z);
                if (v.Health <= 0.001f && v.Built >= 1) { drawn.Add(GrownLook.Fallen(at, v.Yaw, v.RuinAge, true, 0.3f, 1)); continue; }
                drawn.Add(GrownLook.Standing(at, v.Yaw, GrownLook.Drawn(growth[i]), v.Health, 0.3f, 1, m.Idle));
                if (v.Built >= 1 && v.Health > 0.02f) GrownLook.Vents(m, at, v.Yaw, 1, m.Idle, eye, dark, look, 0.3f, v.Id, mist, glow);
            }
        }
        look = look with { MistNear = 1e5f }; var shown = new float[1200];
        foreach (var n in (ReadOnlySpan<int>)[0, 1, 1200])
        {
            for (var i = 0; i < n; i++) { places[i] = new PlaceView { Id = i, Kind = 1, Side = Side.Bugs, X = i % 40 * 9, Z = i / 40 * 9, Yaw = i * 0.7f, Built = i % 4 == 1 ? 0 : 1, Health = i % 4 == 2 ? 0.4f : i % 4 == 3 ? 0 : 1, RuinAge = i % 4 == 3 ? 0.3f : 0 }; growth[i] = default; shown[i] = 0; }
            Frame(n, 0, 0); Frame(n, 1, 1); // the first frames make room
            var before = GC.GetAllocatedBytesForCurrentThread(); int wrongCount = 0, broken = -1, ahead = -1, shrank = -1, notGrown = -1, soot = 0, glowWrong = 0;
            for (var t = 2; t < 400; t++)
            {
                Frame(n, t, t > 200 ? 1 : 0); if (drawn.Count != n) wrongCount++;
                for (var i = 0; i < drawn.Count; i++)
                {
                    var d = drawn[i]; if (!(float.IsFinite(d.State.X) && float.IsFinite(d.State.Y) && float.IsFinite(d.Place.Y))) broken = i;
                    if (d.Light.W != GrownLook.Grown) notGrown = i; if (d.State.X > places[i].Built + 1e-6f) ahead = i; if (places[i].Health > 0 && d.State.X < shown[i] - 1e-6f) shrank = i; shown[i] = d.State.X;
                }
                foreach (var s in mist) if (s.Soot != 0) soot++; // pale mist, never soot
                if (t <= 200 ? glow.Count != 0 : glow.Count != mist.Count) glowWrong++; // a glow in each vent at night only
            }
            var made = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.True(made == 0, $"{n} bug works made {made} bytes"); Assert.Equal(0, wrongCount); Assert.Equal(-1, broken); Assert.Equal(-1, notGrown);
            Assert.True(ahead == -1, $"work {ahead} drawn grown past what the rules say"); Assert.True(shrank == -1, $"work {shrank} shrank while growing"); Assert.Equal(0, soot); Assert.Equal(0, glowWrong);
            if (n > 0) Assert.True(mist.Count > 0);
        }
        // Eased: across one step of the rules the drawn growth moves in many small steps, and it stops where the rules stop (builders gone).
        var g = default(GrownLook.Growth); GrownLook.Step(ref g, 0); var seen = new HashSet<float>();
        for (var t = 1; t <= 240; t++) { GrownLook.Step(ref g, t >= 60 && t < 180 ? MathF.Floor(t / 60f) * 0.05f : t >= 180 ? 0.1f : 0); seen.Add(GrownLook.Drawn(g)); }
        var moving = GrownLook.Standing(Vector3.Zero, 0, 1, 1, 0.3f, 1, m.Idle, 1.5f, 1.25f); Assert.True(moving.Move.X == 1.5f && moving.Move.Y == 1.25f, "a grown work's parts get their phase"); // review: they stood still
        Assert.True(seen.Count > 8, $"growth jumped ({seen.Count} drawn values)"); Assert.Equal(0.1f, GrownLook.Drawn(g), 3);
    }

    [Fact]
    public void NoBugWorkReachesTheGhostQueue()
    {
        foreach (var p in (ReadOnlySpan<Purpose>)[Purpose.Headquarters, Purpose.Mine, Purpose.Farm, Purpose.Burrow, Purpose.Tower, Purpose.BugHole])
        {
            var theirs = Kind(p, Side.Bugs);
            foreach (var (built, waiting) in (ReadOnlySpan<(float, bool)>)[(0, false), (0, true), (0.5f, false), (0.5f, true), (1, true)])
                Assert.False(PlacesPart.Ghosted(new PlaceView { Kind = 0, Side = Side.Bugs, Built = built, Health = 1, Waiting = waiting }, theirs), $"a bug {p} at {built} reached the ghost queue");
        }
        Assert.True(PlacesPart.Ghosted(new PlaceView { Kind = 0, Side = Side.Humans, Built = 0, Health = 1 }, Kind(Purpose.Depot, Side.Humans)), "ours ordered still get a ghost");
    }

    [Fact]
    public void ThePlaceAndGhostShadersCompile()
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var f in (ReadOnlySpan<string>)["place.vert", "place.frag", "place_depth.vert", "place_depth.frag", "place_velocity.frag", "ghost.vert", "ghost.frag"])
        {
            object?[] args = [f, null]; var bytes = (byte[])spirv.Invoke(null, args)!; Assert.True(bytes.Length > 500, f);
        }
    }

    [Fact]
    public void HoleDrawWithAHoleModelDrawsNoBoxes()
    {
        var m = Hole(); Assert.Equal(3, m.Levels.Count); Assert.Single(m.Smokes);
        var places = new PlaceView[] { new() { Id = 1, Kind = 3, Side = Side.Bugs, Built = 1, Health = 1 }, new() { Id = 2, Kind = 3, Side = Side.Bugs, Built = 1, Health = 0 }, new() { Id = 3, Kind = 2, Built = 1, Health = 1 } };
        var lots = new List<BoxLot>(); BoxLot Lot(double x, double z, float r) { var l = new BoxLot { X = x, Z = z, Radius = r }; lots.Add(l); return l; }
        bool exists(string name) => File.Exists(Fixture(name));
        var modelled = HoleDraw.Modelled(exists); Assert.True(modelled, "the test hole model is found");
        Assert.Equal(0, HoleDraw.Holes(places, 3, 3.5f, modelled, Lot)); Assert.Empty(lots);
        Assert.True(HoleDraw.Holes(places, 3, 3.5f, HoleDraw.Modelled(_ => false), Lot) > 0, "without a model the holes are boxes"); Assert.Equal(2, lots.Count);
    }

    private static string FindData()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "data", "interface.json"))) return Path.Combine(d.FullName, "data");
        throw new DirectoryNotFoundException("data/interface.json");
    }
}
