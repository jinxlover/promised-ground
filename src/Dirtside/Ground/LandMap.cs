using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// The whole land as one small picture, for the minimap, the map and the ground itself seen from very far (where its own patterns would repeat and a river falls between the
/// grid points). Made from the land alone, beside the game, coarse at first.
/// Build 5 (item 32, look-wire W4): dead ground (ash) takes the look's ash colour as the near ground does (<see cref="Living"/>). Where cracks glow
/// (<see cref="GlowField"/>; 0 nowhere) is kept up to date with our influence by <see cref="Keep"/>: v0.3.7 (F21) in its own small picture (<see cref="Glow"/>, 64 KB), no longer in
/// this picture's alpha, so a building finishing or falling no longer rewrites, shrinks and sends the whole 2048 map (22 MB) twice.
/// </summary>
public sealed class LandMap
{
    public const int Side = 2048, Levels = 5, Length = Side * Side * 4 / 3;
    /// <summary>Colours as they are shown (sRGB), red lowest. Row 0 is the north edge. Behind the picture the same halved, and halved again, <see cref="Levels"/> in all.</summary>
    public uint[] Pixels { get; } = new uint[Length];
    public double Half { get; }
    /// <summary>Grows when the picture has become better.</summary>
    public int Version { get; private set; }
    /// <summary>v0.3.7 (F21): grows when <see cref="Glow"/> changed.</summary>
    public int GlowVersion { get; private set; }
    /// <summary>v0.3.7 (F21): where cracks glow now, <see cref="GlowField.Side"/> squared, row 0 the north edge (0 nowhere, 255 most).</summary>
    public ReadOnlySpan<byte> Glow => _glow;
    private readonly CancellationTokenSource _stop = new(); private readonly Task _making; private readonly ILand _land;
    private readonly byte[] _glow = new byte[GlowField.Side * GlowField.Side], _glowNew = new byte[GlowField.Side * GlowField.Side]; private readonly Vector3[] _districts = new Vector3[GlowField.MostDistricts];
    private readonly GlowField.Start[] _starts = new GlowField.Start[2]; private int _districtsN = -1, _influence = int.MinValue; private bool _shipKnown;
    /// <summary>Squares of the map whose cracks glow now (for the developer's log).</summary>
    public int Glowing { get; private set; }
    /// <summary>The land map the war's picture keeps now (motes and vents ask it where cracks glow).</summary>
    public static LandMap? Current { get; private set; }
    /// <summary>The volcanic districts: x, z (world) and radius; their middles are the vents. Empty until the war has started.</summary>
    public ReadOnlySpan<Vector3> Districts => _districts.AsSpan(0, Math.Max(0, _districtsN));
    /// <summary>0..1: how strongly cracks glow at a world point now.</summary>
    public float GlowAt(double x, double z)
    {
        int i = (int)((x + Half) / (2 * Half) * GlowField.Side), j = (int)((z + Half) / (2 * Half) * GlowField.Side);
        return (uint)i < GlowField.Side && (uint)j < GlowField.Side ? _glow[j * GlowField.Side + i] / 255f : 0;
    }

    /// <param name="half">Half the width of the land shown.</param>
    public LandMap(ILand land, double half, int threads = 3)
    {
        Half = half; _land = land; _making = Task.Run(() => { try { Make(land, 8, threads); Smaller(); Version++; Make(land, 1, threads); Smaller(); Version++; } catch (OperationCanceledException) { } });
    }
    /// <summary>Waits for the fine picture (captures).</summary>
    public void Wait() => _making.Wait();
    public void Stop() { _stop.Cancel(); _making.Wait(); _stop.Dispose(); }

    private void Smaller()
    {
        var all = Pixels; var at = 0; var side = Side; for (var m = 1; m < Levels; m++)
        {
            var to = at + side * side; var n = side / 2; for (var y = 0; y < n; y++) for (var x = 0; x < n; x++) { var p = at + y * 2 * side + x * 2; uint a = all[p], b = all[p + 1], c = all[p + side], d = all[p + side + 1]; uint One(int s) => ((a >> s & 255) + (b >> s & 255) + (c >> s & 255) + (d >> s & 255) + 2) / 4 << s; all[to + y * n + x] = One(0) | One(8) | One(16) | One(24); } at = to; side = n;
        }
    }

    /// <summary>Each frame (the main thread): where cracks may glow, worked out again when our influence changed. The districts are picked once, from the land and the
    /// starts: our landing and the circle orbit saw the Hive in (the Hive itself only when orbit gave no circle). Nothing is made per frame.</summary>
    public void Keep(IWar war)
    {
        Current = this; if (!_making.IsCompleted || !war.AtWar) return; if (_shipKnown && _districtsN >= 0 && war.InfluenceVersion == _influence) return; /* v0.3.11 (frame): IWar.War counts every body there is: asked each frame, it was most of what "Finding" took */ var now = war.War;
        // v0.2.1: the glow starts at the ship's landing whoever plays: War.Ours is the player's headquarters (the Hive in a war played as the bugs), so the ship is the humans' one of the two.
        var bugView = war.Building(now.Ours, out var first) && first.Side == Dirtside.Sim.Side.Bugs; var shipNumber = bugView ? now.Theirs : now.Ours;
        if (!_shipKnown && bugView && now.GuessR > 0) { _starts[0] = new GlowField.Start(now.GuessX, now.GuessZ, now.GuessR); _shipKnown = true; } /* v0.2.1: seen by the bugs, the ship only as the circle they guess it in, as the Hive is to the humans */
        else if (!_shipKnown && war.Building(shipNumber, out var ship)) { _starts[0] = new GlowField.Start(ship.X, ship.Z, 0); _shipKnown = true; }
        if (!_shipKnown) return;
        var g = GroundNumbers.Of(Dirtside.Sim.Battle.BattleData.GameLook);
        if (_districtsN < 0)
        {
            if (bugView) _starts[1] = new GlowField.Start(first.X, first.Z, 0); /* v0.2.1: the guess circle is round the ship then; the Hive is known */ else if (now.GuessR > 0) _starts[1] = new GlowField.Start(now.GuessX, now.GuessZ, now.GuessR); else if (war.Building(now.Theirs, out var hive)) _starts[1] = new GlowField.Start(hive.X, hive.Z, 0); else _starts[1] = _starts[0];
            _districtsN = GlowField.Districts(_land, Half, g, _starts, _districts);
        }
        if (war.InfluenceVersion == _influence) return; _influence = war.InfluenceVersion;
        Glowing = GlowField.Make(_land, Half, g, _districts.AsSpan(0, _districtsN), _starts, war.EdgeDepth, _glowNew);
        if (_glowNew.AsSpan().SequenceEqual(_glow)) return; _glowNew.CopyTo(_glow, 0); GlowVersion++; /* v0.3.7 (F21): only the small glow picture changes */
    }

    private void Make(ILand land, int step, int threads)
    {
        // The colours are the planet's look (planet.json "look", map*): damp valleys, dry ground, high stony ground, wet, bare, roads, water.
        var look = Dirtside.Sim.Battle.BattleData.GameLook; static Vector3 V(float[] a) => new(a[0], a[1], a[2]); var share = GroundNumbers.Of(look).Alive;
        // v0.3.8 (G13, the owner's Q2): the map is only ever seen from far, so it takes look.soil.farCalm of the living/dead gap away, as the near ground does from
        // about 4 cm a pixel (ground.frag aliveSeen); without it the gap came back where the near ground hands over to this map (0.9-5 m a pixel).
        var calm = look.Soil.FarCalm;
        // Dead ground as the near ground draws it: the look's ash over its fungus (equal colours: no change), in the map's own shown (sRGB) values.
        var ash = V(look.WildAsh) / Vector3.Max(V(look.FungusMat), new Vector3(1e-4f)); ash = new Vector3(MathF.Pow(ash.X, 1 / 2.2f), MathF.Pow(ash.Y, 1 / 2.2f), MathF.Pow(ash.Z, 1 / 2.2f));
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
                c *= Vector3.Lerp(ash, Vector3.One, float.Lerp(Living.At((float)((i + 0.5) * metre - Half), (float)((j + 0.5) * metre - Half), h[at], k, share), 0.5f, calm));
                c = Vector3.Lerp(c, wet, Math.Clamp(k.Wet, 0, 1) * 0.32f); c = Vector3.Lerp(c, bare, k.Bare * 0.35f); if (k.Road > 0.1f) c = Vector3.Lerp(c, road, 0.6f);
                var light = Math.Clamp(1 + (dx * 0.75f + dz * 0.95f) * 4.2f, 0.45f, 1.55f); c *= light;
                // A river is hardly wider than a point: it is drawn a point wider on both sides, and half a point from its middle the point still has it, so it never breaks.
                var water = 0f; for (var y = -1; y <= 1; y++) for (var x = -1; x <= 1; x++) water = MathF.Max(water, Wet(kinds[at + y * (n + 2) + x]) * (x == 0 && y == 0 ? 1 : 0.75f)); c = Vector3.Lerp(c, waterC, water);
                var p = B(c.X) | B(c.Y) << 8 | B(c.Z) << 16 | 0xFF000000u; /* v0.3.7 (F21): the glow is its own picture now */ for (var y = 0; y < step; y++) for (var x = 0; x < step; x++) Pixels[(j * step + y) * Side + i * step + x] = p;
            }
        });
        float Wet(in LandKind q) => Smooth(0.5f - (float)metre * 0.011f, 0.56f - (float)metre * 0.005f, q.Water);
        static float Smooth(float a, float b, float v) { var t = Math.Clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        static uint B(float v) => (uint)(Math.Clamp(v, 0, 1) * 255 + 0.5f);
    }
}
