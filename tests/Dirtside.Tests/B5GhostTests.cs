using System.Numerics;
using System.Reflection;
using Dirtside.Gfx;
using Dirtside.Places;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5, item 9 (track b5-ghosts): the ghosts and the influence edge. Does-it-break checks only, no graphics card: what the ghost pass is given each frame (zero, one and
/// 2,000 ghosts, and the shaping of buildings and lines into ghost boxes) makes nothing new; every kind of building has a ghost; the influence edge shows only for a point outside;
/// the ghost shaders compile. Each was seen failing once (docs/reports/b5-ghosts.md).</summary>
public class B5GhostTests
{
    private static BuildingInfo Kind(Purpose p) => new(0, p.ToString(), p.ToString(), "", Side.Humans, p, new Cost(1, 0, 0, 0), 10, 0, p is Purpose.Depot or Purpose.RepairDepot ? 25 : 0, 3, 2.5f, 3, true, "");

    [Fact]
    public void TheGhostBatchMakesNothingEachFrame()
    {
        var sim = new StandIn(1, 1, 1, (x, z) => (float)(0.01 * x)); var shaper = WarYard.Shaper(); var lot = new BoxLot(); var line = new BoxLot(); var batch = new GhostBatch(); var a = batch.AddModel(); var b = batch.AddModel();
        var depot = Kind(Purpose.Depot); Func<double, double, float> ground = sim.Ground; var tint = new Vector4(0.3f, 0.8f, 0.4f, 0.45f);
        void Frame(int ghosts)
        {
            batch.Clear();
            for (var i = 0; i < ghosts; i++)
            {
                if (i % 50 == 0) { shaper.Shape(sim, new PlaceView { Kind = 0, Side = Side.Humans, X = i, Z = 3, Yaw = 0.3f, Built = 1, Health = 1 }, depot, lot); batch.AddLot(lot, 0, 0, tint, 0, 0.5f); LineDraw.Ghost(Purpose.Trench, 0, 1, new Vector2(i, 0), new Vector2(i + 30, 5), new Vector2(0, -200), ground, new LineDraw.LineLook(), line, 1.45f); batch.AddLot(line, 0, 0, tint, 0.4f, 0.2f); }
                batch.Add(new GhostBox { At = new Vector4(i, 0, 0, 0), Half = Vector4.One, Tint = tint }); batch.Add(i % 2 == 0 ? a : b, new GhostModelItem { Place = new Vector4(i, 0, 0, 0), Tint = tint, Info = new Vector4(0, 5, 0.3f, 1) });
            }
        }
        Frame(2000); Frame(2000); // the first frames make room
        foreach (var n in (ReadOnlySpan<int>)[0, 1, 2000])
        {
            var before = GC.GetAllocatedBytesForCurrentThread(); for (var f = 0; f < 10; f++) Frame(n); var made = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.True(made == 0, $"{n} ghosts made {made} bytes over 10 frames"); Assert.Equal(n, batch.Count(a) + batch.Count(b)); if (n > 0) Assert.True(batch.Boxes > n);
        }
    }

    [Fact]
    public void EveryKindOfBuildingHasAGhost()
    {
        var sim = new StandIn(1, 1, 1, (_, _) => 0); var shaper = WarYard.Shaper(); var lot = new BoxLot();
        foreach (var p in Enum.GetValues<Purpose>())
        {
            var k = Kind(p);
            if (!p.IsLine() && WarYard.Modelled(k.Name)) continue; // v0.1.5: a kind with its own model (the mine since v0.1.4) has that model as its ghost (GhostPass.Add), no boxes
            if (p.IsLine()) LineDraw.Ghost(p, p == Purpose.Trench ? 0 : 3, 0.6f, new Vector2(0, 0), new Vector2(20, 0), new Vector2(0, -100), sim.Ground, new LineDraw.LineLook(), lot, 1.45f);
            else shaper.Shape(sim, new PlaceView { Kind = 0, Side = Side.Humans, X = 0, Z = 0, Built = 1, Health = 1 }, k, lot);
            var top = 0f; foreach (var box in lot.Boxes) top = MathF.Max(top, box.At.Y + box.Half.Y); // something stands above the ground, not only a foundation
            Assert.True(lot.Boxes.Count > 0 && top > 0.3f, $"{p} has no ghost ({lot.Boxes.Count} boxes, top {top:0.00} m)");
        }
    }

    [Fact]
    public void TheTrenchGhostHeapsItsSpoilTowardTheBase()
    {
        var lot = new BoxLot(); var look = new LineDraw.LineLook(); LineDraw.Ghost(Purpose.Trench, 0, 1, new Vector2(-10, 0), new Vector2(10, 0), new Vector2(0, -300), (_, _) => 0, look, lot, 1.45f);
        var heaps = 0; foreach (var b in lot.Boxes) if (b.At.Y >= 0) { heaps++; Assert.True(b.At.Z < 0, "the spoil lies on the side toward the base"); } // the base is at -z
        Assert.True(heaps > 0);
    }

    /// <summary>Two circles of influence: 100 m round the ship at 0, 0 and 60 m round a building at 130, 0.</summary>
    private static float Depth(float x, float z) => MathF.Max(100 - MathF.Sqrt(x * x + z * z), 60 - MathF.Sqrt((x - 130) * (x - 130) + z * z));

    [Fact]
    public void TheInfluenceEdgeShowsOnlyForAPointOutside()
    {
        var edge = new InfluenceLine(); var look = new InfluenceLook(); Func<float, float, float> depth = Depth; var inside = new Vector2(120, 10); var outside = new Vector2(150, 90);
        Assert.False(InfluenceLine.Outside(Depth(inside.X, inside.Y))); Assert.True(InfluenceLine.Outside(Depth(outside.X, outside.Y)));
        for (var i = 0; i < 20; i++) edge.Frame(0.05f, InfluenceLine.Outside(Depth(inside.X, inside.Y)), inside, depth, 1, look);
        Assert.False(edge.Visible); Assert.Equal(0, edge.Segments);
        edge.Frame(0.05f, InfluenceLine.Outside(Depth(outside.X, outside.Y)), outside, depth, 1, look); Assert.True(edge.Visible); Assert.True(edge.Segments > 20, $"{edge.Segments} pieces of edge");
        for (var i = 0; i < 40; i++) edge.Frame(0.05f, false, inside, depth, 1, look); Assert.False(edge.Visible); // back inside: it fades out
        edge.Flash(2); edge.Frame(0.05f, false, inside, depth, 1, look); Assert.True(edge.Visible); // a refused click flashes it
        for (var i = 0; i < 5; i++) edge.Frame(0.05f, true, outside, depth, 1, look); var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) edge.Frame(0.016f, true, outside + new Vector2(i * 0.01f, 0), depth, 1, look); Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        edge.Frame(0.05f, true, new Vector2(float.NaN, 0), (_, _) => float.NaN, 2, look); // odd input: no throw
    }

    [Fact]
    public void RowsAndTheGridSpaceBuildingsApart()
    {
        Span<Vector2> at = stackalloc Vector2[64]; var n = LineDraw.Row(new Vector2(0, 0), new Vector2(100, 0), 0, 5, 4, 1.5f, at); // a supply depot 10 x 8 facing +Z, dragged along x: 11.5 m apart
        Assert.Equal(9, n); for (var i = 1; i < n; i++) Assert.Equal(11.5f, at[i].X - at[i - 1].X, 3);
        Assert.Equal(1, LineDraw.Row(Vector2.Zero, new Vector2(float.NaN, 0), 0, 5, 4, 1.5f, at)); Assert.Equal(64, LineDraw.Row(Vector2.Zero, new Vector2(5000, 0), 0, 1, 1, 0, at));
        Assert.Equal(new Vector2(3, -2), LineDraw.OnGrid(new Vector2(2.6f, -2.4f), 1)); Assert.Equal(new Vector2(2.6f, -2.4f), LineDraw.OnGrid(new Vector2(2.6f, -2.4f), 0));
    }

    [Theory]
    [InlineData("ghost.vert")]
    [InlineData("ghost_box.vert")]
    [InlineData("ghost.frag")]
    public void TheGhostShadersCompile(string name)
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = [name, null]; Assert.True(((byte[])spirv.Invoke(null, args)!).Length > 200);
    }
}
