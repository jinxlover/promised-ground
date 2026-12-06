using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// The whole land as one small picture, for the minimap, the map and the ground itself seen from very far (where its own patterns would repeat and a river falls between the
/// grid points). Made from the land alone, beside the game, coarse at first.
/// </summary>
public sealed class LandMap
{
    public const int Side = 2048, Levels = 5, Length = Side * Side * 4 / 3;
    /// <summary>Colours as they are shown (sRGB), red lowest. Row 0 is the north edge. Behind the picture the same halved, and halved again, <see cref="Levels"/> in all.</summary>
    public uint[] Pixels { get; } = new uint[Length];
    public double Half { get; }
    /// <summary>Grows when the picture has become better.</summary>
    public int Version { get; private set; }
    private readonly CancellationTokenSource _stop = new(); private readonly Task _making;

    /// <param name="half">Half the width of the land shown.</param>
    public LandMap(ILand land, double half, int threads = 3)
    {
        Half = half; _making = Task.Run(() => { try { Make(land, 8, threads); Smaller(); Version++; Make(land, 1, threads); Smaller(); Version++; } catch (OperationCanceledException) { } });
    }
    /// <summary>Waits for the fine picture (captures).</summary>
    public void Wait() => _making.Wait();
    public void Stop() { _stop.Cancel(); _making.Wait(); _stop.Dispose(); }

    private void Smaller()
    {
        var all = Pixels; var at = 0; var side = Side; for (var m = 1; m < Levels; m++)
        {
            var to = at + side * side; var n = side / 2; for (var y = 0; y < n; y++) for (var x = 0; x < n; x++) { var p = at + y * 2 * side + x * 2; uint a = all[p], b = all[p + 1], c = all[p + side], d = all[p + side + 1]; uint One(int s) => ((a >> s & 255) + (b >> s & 255) + (c >> s & 255) + (d >> s & 255) + 2) / 4 << s; all[to + y * n + x] = One(0) | One(8) | One(16) | 255u << 24; } at = to; side = n;
        }
    }

    private void Make(ILand land, int step, int threads)
    {
        // The colours are the planet's look (planet.json "look", map*): damp valleys, dry ground, high stony ground, wet, bare, roads, water.
        var look = Dirtside.Sim.Battle.BattleData.GameLook; static Vector3 V(float[] a) => new(a[0], a[1], a[2]);
        Vector3 low = V(look.MapLow), highC = V(look.MapHigh), stone = V(look.MapStone), wet = V(look.MapWet), bare = V(look.MapBare), road = V(look.MapRoad), waterC = V(look.MapWater);
        var n = Side / step; var h = new float[(n + 2) * (n + 2)]; var kinds = new LandKind[(n + 2) * (n + 2)]; var metre = 2 * Half / n; var o = new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = _stop.Token };
        Parallel.For(0, n + 2, o, j => { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; try { for (var i = 0; i < n + 2; i++) h[j * (n + 2) + i] = land.Sample((i - 0.5) * metre - Half, (j - 0.5) * metre - Half, out kinds[j * (n + 2) + i]); } finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; } });
        Parallel.For(0, n, o, j =>
        {
            for (var i = 0; i < n; i++)
            {
                var at = (j + 1) * (n + 2) + i + 1; ref readonly var k = ref kinds[at]; float dx = (h[at + 1] - h[at - 1]) / (float)(2 * metre), dz = (h[at + n + 2] - h[at - n - 2]) / (float)(2 * metre);
                // Damp valleys dark olive, dry ground straw, high ground pale and stony. Light from the north-west, steeper than it is: from up here real slopes hardly show.
                var high = Math.Clamp((h[at] + 20) / 190, 0, 1); var c = Vector3.Lerp(low, highC, MathF.Sqrt(high)); c = Vector3.Lerp(c, stone, Smooth(0.55f, 1, high));
                c = Vector3.Lerp(c, wet, Math.Clamp(k.Wet, 0, 1) * 0.32f); c = Vector3.Lerp(c, bare, k.Bare * 0.35f); if (k.Road > 0.1f) c = Vector3.Lerp(c, road, 0.6f);
                var light = Math.Clamp(1 + (dx * 0.75f + dz * 0.95f) * 4.2f, 0.45f, 1.55f); c *= light;
                // A river is hardly wider than a point: it is drawn a point wider on both sides, and half a point from its middle the point still has it, so it never breaks.
                var water = 0f; for (var y = -1; y <= 1; y++) for (var x = -1; x <= 1; x++) water = MathF.Max(water, Wet(kinds[at + y * (n + 2) + x]) * (x == 0 && y == 0 ? 1 : 0.75f)); c = Vector3.Lerp(c, waterC, water);
                var p = B(c.X) | B(c.Y) << 8 | B(c.Z) << 16 | 255u << 24; for (var y = 0; y < step; y++) for (var x = 0; x < step; x++) Pixels[(j * step + y) * Side + i * step + x] = p;
            }
        });
        float Wet(in LandKind q) => Smooth(0.5f - (float)metre * 0.011f, 0.56f - (float)metre * 0.005f, q.Water);
        static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        static uint B(float v) => (uint)(Math.Clamp(v, 0, 1) * 255 + 0.5f);
    }
}
