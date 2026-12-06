using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>The game's own land for a seed, written for Blender (item 32, plan AC 6: the look sheet is made from the land the game makes). The rules only: no picture, no window.
/// FILE.bin: a 64-byte head, then n x n heights (float32, metres, rows of x from the north-west corner), then six n x n byte layers: ground kind (GroundKind: 0 open, 1 wood, 2 steep,
/// 3 water, 4 ford, 5 pass), water, wet, bare, road, wood (0..255). FILE.json: the same head in words, and the dead trees standing on it (the game's woods: spire groves on the new look).</summary>
internal static class HeightsTool
{
    public const int Head = 64, LayerBytes = 6;
    /// <summary>Bytes a file of n x n points holds.</summary>
    public static long Size(int n) => Head + (long)n * n * (4 + LayerBytes);

    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool heights --seed N --out FILE [--size small|standard|vast] [--at ship|hive|front|wild|X,Z] [--across 1500] [--step 4]
              writes FILE.bin (heights and ground kinds) and FILE.json for tools/blender/build_looksheet.py
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i + 1 < args.Length; i += 2) o[args[i]] = args[i + 1];
        if (!o.ContainsKey("--seed") || !o.ContainsKey("--out")) { Console.Error.WriteLine(usage); return 1; }
        var d = BattleData.Load(); var size = d.Planet.Sizes.FirstOrDefault(s => s.Name == o.GetValueOrDefault("--size", "small")); if (size is null) { Console.Error.WriteLine(usage); return 1; }
        var map = PlanetMap.Make(ulong.Parse(o["--seed"]), new WarSetup(size.Across / 2, 0, Works: false), d);
        var across = float.Parse(o.GetValueOrDefault("--across", "1500")); var step = float.Parse(o.GetValueOrDefault("--step", "4")); if (across <= 0 || step <= 0 || across / step > 4096) { Console.Error.WriteLine("heights: across and step must be above 0, at most 4096 points a side"); return 1; }
        var at = Where(map, o.GetValueOrDefault("--at", "ship"));
        var n = Write(map, at, across, step, o["--out"]);
        Console.WriteLine($"heights: seed {map.Seed}, {size.Name}, centre {at.X:0},{at.Y:0}, {n} x {n} points every {step} m -> {o["--out"]}.bin ({Size(n)} bytes) and .json");
        return 0;
    }

    /// <summary>Where the square stands: a start, the front (600 m out from our ship toward the Hive), the wild (woods beside wet ground, far from both starts), or a point.</summary>
    public static Vector2 Where(PlanetMap m, string at)
    {
        switch (at)
        {
            case "ship": return m.Ship;
            case "hive": return m.Hive;
            case "front": return m.Ship + Vector2.Normalize(m.Hive - m.Ship) * 600;
            case "wild":
            {
                var best = m.Ship; var score = float.MinValue; var land = m.Land;
                for (var z = -m.Half * 0.8f; z <= m.Half * 0.8f; z += 400) for (var x = -m.Half * 0.8f; x <= m.Half * 0.8f; x += 400)
                {
                    var p = new Vector2(x, z); if (MathF.Min(Vector2.Distance(p, m.Ship), Vector2.Distance(p, m.Hive)) < 3000) continue;
                    float wood = 0, wet = 0, water = 0, open = 0; for (var j = -2; j <= 2; j++) for (var i = -2; i <= 2; i++) { var q = p + new Vector2(i, j) * 150; land.Sample(q.X, q.Y, out var k); wood += land.Wood(q.X, q.Y); wet += k.Wet; water += k.Water > 0.5f ? 1 : 0; open += k.Wet < 0.2f && land.Wood(q.X, q.Y) < 0.1f ? 1 : 0; }
                    // Half alive and half ash in one view: some wood, some wet, some open dry ground, a little water.
                    var s = MathF.Min(wood, 8) + MathF.Min(wet, 8) + MathF.Min(open, 8) + MathF.Min(water, 3) - MathF.Max(water - 6, 0) * 2;
                    if (s > score) { score = s; best = p; }
                }
                return best;
            }
            default:
            {
                var xz = at.Split(','); return new Vector2(float.Parse(xz[0]), float.Parse(xz[1]));
            }
        }
    }

    /// <summary>Writes the square; gives the points a side.</summary>
    public static int Write(PlanetMap m, Vector2 centre, float across, float step, string path)
    {
        var n = (int)MathF.Round(across / step) + 1; var half = (n - 1) * step / 2; var land = m.Land; var heights = new float[n * n]; var layers = new byte[LayerBytes * n * n];
        static byte B(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255f + 0.5f);
        Parallel.For(0, n, j =>
        {
            for (var i = 0; i < n; i++)
            {
                double x = centre.X - half + i * step, z = centre.Y - half + j * step; var at = j * n + i;
                heights[at] = land.Sample(x, z, out var k); var g = land.Lie(x, z, out _, MathF.Max(step, 2));
                layers[at] = (byte)g; layers[n * n + at] = B(k.Water); layers[2 * n * n + at] = B(k.Wet); layers[3 * n * n + at] = B(k.Bare); layers[4 * n * n + at] = B(k.Road); layers[5 * n * n + at] = B(land.Wood(x, z));
            }
        });
        var dir = Path.GetDirectoryName(Path.GetFullPath(path)); if (dir is not null) Directory.CreateDirectory(dir);
        using (var f = new BinaryWriter(File.Create(path + ".bin")))
        {
            f.Write(Encoding.ASCII.GetBytes("DSLAND1\0")); f.Write(n); f.Write(step); f.Write((double)centre.X); f.Write((double)centre.Y); f.Write(m.Seed); f.Write(m.Half);
            f.Write(m.Ship.X); f.Write(m.Ship.Y); f.Write(m.Hive.X); f.Write(m.Hive.Y); while (f.BaseStream.Position < Head) f.Write((byte)0);
            foreach (var h in heights) f.Write(h); f.Write(layers);
        }
        // The game's dead trees on the square (where the new look grows spires), in metres from the square's centre.
        var trees = new List<LandTree>(); var cells = new List<float[]>(); var c = ILand.TreeCell;
        for (var cz = (int)Math.Floor((centre.Y - half) / c); cz <= (int)Math.Floor((centre.Y + half) / c); cz++) for (var cx = (int)Math.Floor((centre.X - half) / c); cx <= (int)Math.Floor((centre.X + half) / c); cx++) { trees.Clear(); land.Trees(cx, cz, trees); foreach (var t in trees) if (Math.Abs(t.X - centre.X) <= half && Math.Abs(t.Z - centre.Y) <= half) cells.Add([(float)(t.X - centre.X), (float)(t.Z - centre.Y), t.Scale, t.Yaw, t.Kind]); }
        var json = new Dictionary<string, object>
        {
            ["_"] = "Dirtside.Tool heights: the game's own land for Blender (tools/blender/build_looksheet.py). Heights float32 then layers kind, water, wet, bare, road, wood (bytes), rows of x from the north-west corner.",
            ["n"] = n, ["step"] = step, ["centre"] = new[] { centre.X, centre.Y }, ["seed"] = m.Seed, ["half"] = m.Half, ["ship"] = new[] { m.Ship.X - centre.X, m.Ship.Y - centre.Y }, ["hive"] = new[] { m.Hive.X - centre.X, m.Hive.Y - centre.Y },
            ["kinds"] = Enum.GetNames<GroundKind>(), ["trees"] = cells,
        };
        File.WriteAllText(path + ".json", JsonSerializer.Serialize(json));
        return n;
    }
}
