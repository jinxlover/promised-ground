using System.Numerics;
using System.Reflection;
using Dirtside.Gfx;
using Dirtside.Places;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 4, item 8 (track yards-look): the belts' picture. Does-it-break checks only, no graphics card: 50,000 items cost nothing new each frame, far away the stretches switch to
/// one plate each, the belt drag's L, and the belt shaders compile. Each was seen failing once (docs/reports/b4-yards-look.md).</summary>
public class B4YardsLookTests
{
    private const int Belt = 5, Arm = 6, Rows = 200, Long = 32, First = 20;

    /// <summary>One yard round 0, 0 with 200 rows of 32 belt tiles running east, each tile full (4 a lane), an arm at each row's end; the camera over it.</summary>
    private static (BeltLook Look, Rider[] Riders, OrbitCamera Camera) Yard()
    {
        var look = new BeltLook((_, _) => 0, Belt, Arm); var yard = new YardView(0, 0, 0, 384, Rows * (Long + 1), Rows * Long * 8, Rows); const float x0 = -384, z0 = -384, c = BeltLook.Cell;
        var things = new List<YardThing>(); var strips = new List<LaneStrip>(); var riders = new List<Rider>();
        for (var r = 0; r < Rows; r++)
        {
            var z = First + r * 2; var at = riders.Count; for (var x = First; x < First + Long; x++) { things.Add(new YardThing(0, Belt, x, z, 1, 1, 1, 1, x0 + (x + 0.5f) * c, z0 + (z + 0.5f) * c)); for (var k = 0; k < 8; k++) riders.Add(new Rider(x0 + (x + (k % 4 + 0.5f) / 4) * c, z0 + (z + 0.5f) * c + (k < 4 ? 0.36f : -0.36f), Good.IronOre)); }
            things.Add(new YardThing(0, Arm, First + Long, z, 1, 1, 1, 1, x0 + (First + Long + 0.5f) * c, z0 + (z + 0.5f) * c)); strips.Add(new LaneStrip(0, First, z, First + Long - 1, z, 1, 1.5f, at, riders.Count - at));
        }
        var all = riders.ToArray(); look.TakeThings([yard], [.. things], [0, things.Count]); look.BeginStrips(); look.TakeStrips(0, [.. strips], all); look.EndStrips(); look.BeginNear(); look.TakeNear(0, all);
        var mid = new Vector3(x0 + (First + Long / 2) * c, 0, z0 + (First + Rows) * c); return (look, all, new OrbitCamera { Focus = mid, ViewWidthMetres = 1400, PitchDeg = 70, YawDeg = 90 });
    }

    private static void Frame(BeltLook look, OrbitCamera cam, float farLod, float dt = 1 / 60f) => look.Frame(cam.ViewProj(16 / 9f), cam.Position(16 / 9f), 0, 0, 2 * MathF.Tan(cam.FovDeg * MathF.PI / 360) * 16 / 9f, farLod, 1.2f, 0.02f, dt);

    /// <summary>The owner: "so we can remain performant". 51,200 items near the camera: every frame (and every tick's asking) places them all and allocates nothing.</summary>
    [Fact]
    public void FiftyThousandItemsAllocateNothingAFrame()
    {
        var (look, riders, cam) = Yard(); Frame(look, cam, 1e6f); Assert.True(look.RidersDrawn >= 50_000, $"only {look.RidersDrawn} items drawn"); Assert.Equal(Rows * Long, look.NearTiles);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) { if (i % 3 == 0) { look.BeginNear(); look.TakeNear(0, riders); } Frame(look, cam, 1e6f); }
        var made = GC.GetAllocatedBytesForCurrentThread() - before; Assert.True(made == 0, $"100 frames with {look.RidersDrawn} items allocated {made} bytes");
    }

    /// <summary>Far away a stretch is one plate and its items are left out; near, every tile and item is drawn; looking away, nothing is.</summary>
    [Fact]
    public void FarAwayTheStretchesBecomeOnePlate()
    {
        var (look, _, cam) = Yard();
        Frame(look, cam, 1e6f); Assert.Equal((Rows * Long, 0), (look.NearTiles, look.FarStrips)); Assert.True(look.RidersDrawn > 0);
        Frame(look, cam, 1f); Assert.Equal((0, Rows), (look.NearTiles, look.FarStrips)); Assert.Equal(0, look.RidersDrawn); Assert.Equal(Rows, look.TilesCount);
        Assert.True(look.NearBox.X0 > look.NearBox.X1, "nothing near, yet riders would be asked for");
        cam.Focus += new Vector3(5000, 0, 5000); Frame(look, cam, 1e6f); Assert.Equal(0, look.TilesCount); Assert.Equal(0, look.RidersDrawn); // the yard out of view: runs skipped whole
    }

    /// <summary>The belt drag is an L: first the way the mouse first went, the corner tile turned to run the second way; a click is one tile the way R turned it.</summary>
    [Fact]
    public void TheBeltDragIsAnL()
    {
        Span<(int AX, int AZ, int BX, int BZ, byte Dir)> p = stackalloc (int, int, int, int, byte)[2];
        Assert.Equal(1, LineDraw.BeltPath((3, 3), (3, 3), true, 2, p)); Assert.Equal((3, 3, 3, 3, (byte)2), p[0]);
        Assert.Equal(1, LineDraw.BeltPath((3, 3), (9, 3), false, 0, p)); Assert.Equal((3, 3, 9, 3, (byte)1), p[0]);
        Assert.Equal(2, LineDraw.BeltPath((3, 3), (9, 7), true, 0, p)); Assert.Equal((3, 3, 8, 3, (byte)1), p[0]); Assert.Equal((9, 3, 9, 7, (byte)0), p[1]);
        Assert.Equal(2, LineDraw.BeltPath((3, 3), (0, 0), false, 0, p)); Assert.Equal((3, 3, 3, 1, (byte)2), p[0]); Assert.Equal((3, 0, 0, 0, (byte)3), p[1]);
    }

    [Theory, InlineData("belt.vert"), InlineData("belt.frag"), InlineData("belt_depth.frag")]
    public void TheBeltShadersCompile(string name)
    {
        var spirv = typeof(ShaderLoader).GetMethod("Spirv", BindingFlags.NonPublic | BindingFlags.Static)!; object?[] args = [name, null]; Assert.True(((byte[])spirv.Invoke(null, args)!).Length > 200);
    }
}
