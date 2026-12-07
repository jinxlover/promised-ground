using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tool;

/// <summary>Planets without a picture on the screen: are they fair, how long do they take, what do they look like.</summary>
internal static class MapTool
{
    public static int Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; const string usage = """
            Dirtside.Tool map --prove N [--common X] [--rich X]        N planets of each size: tries, distances, how even the two sides are, times
            Dirtside.Tool map --pictures FOLDER [--seeds 1,2,3,4] [--size small|standard|vast]
            Dirtside.Tool map --same                                   the same number asked in other orders and by many threads
            """;
        var o = new Dictionary<string, string>(); for (var i = 0; i < args.Length; i++) if (args[i] == "--same") o[args[i]] = ""; else if (i + 1 < args.Length) { o[args[i]] = args[i + 1]; i++; } if (o.Count == 0) { Console.Error.WriteLine(usage); return 1; }
        var d = BattleData.Load(); WarSetup Setup(BattleData.PlanetSize s) => new(s.Across / 2, 0) { Common = o.TryGetValue("--common", out var c) ? float.Parse(c) : 1, Rich = o.TryGetValue("--rich", out var r) ? float.Parse(r) : 1 };
        if (o.TryGetValue("--prove", out var many)) { foreach (var s in d.Planet.Sizes) Prove(s, int.Parse(many), Setup(s), d); return 0; }
        if (o.ContainsKey("--same")) return Same(d);
        var size = d.Planet.Sizes.First(s => s.Name == o.GetValueOrDefault("--size", "standard")); Directory.CreateDirectory(o["--pictures"]); foreach (var seed in o.GetValueOrDefault("--seeds", "1,2,3,4").Split(',').Select(ulong.Parse)) { var m = PlanetMap.Make(seed, Setup(size), d); var path = Path.Combine(o["--pictures"], $"{size.Name}_{seed}.png"); Save(m, d, path, 1000); Console.WriteLine($"{path}: {m.Apart / 1000:F1} km apart, {m.Walk / 1000:F1} km of walking, {m.Fields.Count} fields, {m.Land.Passes.Count} passes, {m.Land.Fords.Count} fords, {m.Land.Lakes.Count} lakes, {m.Tries} tries"); } return 0;
    }

    private static void Prove(BattleData.PlanetSize s, int many, WarSetup war, BattleData d)
    {
        var stats = new Dictionary<string, List<double>>(); void In(string k, double v) { if (!stats.TryGetValue(k, out var l)) stats[k] = l = []; l.Add(v); } var why = new Dictionary<string, int>(); var bad = 0; PlanetMap.Make(1, war, d);
        for (var seed = 1UL; seed <= (ulong)many; seed++)
        {
            var w = Stopwatch.StartNew(); var m = PlanetMap.Make(seed, war, d); In("seconds to make", w.Elapsed.TotalSeconds); In("layouts tried", m.Tries); foreach (var (k, v) in m.Refused) why[k] = why.GetValueOrDefault(k) + v; foreach (var f in PlanetChecks.Faults(m, war, d)) { bad++; Console.WriteLine($"  UNFAIR {s.Name} {seed}: {f}"); }
            In("km apart", m.Apart / 1000); In("km of walking", m.Walk / 1000); In("fields", m.Fields.Count); In("fields per 100 km2", m.Fields.Count / (s.Across * s.Across / 1e8)); In("bug colonies", m.Colonies.Count); In("lakes", m.Land.Lakes.Count); In("ranges and spurs", m.Land.Ridges.Count); In("passes", m.Land.Passes.Count); In("fords", m.Land.Fords.Count); var r = d.Planet.Fair.Reach * s.Scale; In("ours to theirs, first growth", m.Within(m.Ship, r) / m.Within(m.Hive, r)); In("ore in first growth", m.Within(m.Ship, r));
            for (var k = 0; k < d.Planet.Ores.Length; k++) if (d.Planet.Ores[k].Used) { In($"km to more {d.Planet.Ores[k].Name}", m.Nearest(m.Ship, k) / 1000); foreach (var f in m.Fields) if (f.Ore == k && !f.Start) In(MathF.Min(Vector2.Distance(new(f.X, f.Z), m.Ship), Vector2.Distance(new(f.X, f.Z), m.Hive)) < 6000 * s.Scale ? $"{d.Planet.Ores[k].Name} in a near field" : $"{d.Planet.Ores[k].Name} in a far field", f.Amount); }
            var ground = new int[6]; foreach (var g in m.Overview.Ground) ground[(int)g]++; foreach (var g in (GroundKind[])[GroundKind.Open, GroundKind.Wood, GroundKind.Steep, GroundKind.Water]) In($"% {g.ToString().ToLowerInvariant()}", 100.0 * ground[(int)g] / m.Overview.Ground.Length);
        }
        Console.WriteLine($"{s.Shown}: {many} planets, {bad} faults. Thrown away: {(why.Count == 0 ? "none" : string.Join(", ", why.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")))}"); foreach (var (k, l) in stats) { l.Sort(); Console.WriteLine($"  {k,-30} average {l.Average(),10:F2}  lowest {l[0],10:F2}  highest {l[^1],10:F2}"); }
    }

    /// <summary>Asking is all there is: whatever was asked before, and by whom, the answer is the same.</summary>
    private static int Same(BattleData d)
    {
        var wrong = 0; foreach (var size in d.Planet.Sizes)
        {
            var war = new WarSetup(size.Across / 2, 0); var a = PlanetMap.Make(7, war, d); PlanetMap.Make(8, war, d); var b = PlanetMap.Make(7, war, d); var places = new Vector2[40000]; var dice = new Dice(5); for (var i = 0; i < places.Length; i++) places[i] = new Vector2(dice.Range(-a.Half, a.Half), dice.Range(-a.Half, a.Half));
            uint One(PlanetMap m, Vector2 p) { var h = m.Land.Sample(p.X, p.Y, out var k); var g = m.Land.Lie(p.X, p.Y, out var c); return (uint)Dice.Mix(BitConverter.SingleToUInt32Bits(h) ^ (ulong)k.Pack() << 32 ^ (ulong)g << 60 ^ BitConverter.SingleToUInt32Bits(c)); }
            var first = new uint[places.Length]; for (var i = 0; i < places.Length; i++) first[i] = One(a, places[i]); var second = new uint[places.Length]; Parallel.For(0, places.Length, i => second[places.Length - 1 - i] = One(b, places[places.Length - 1 - i])); var earth = new Earth(b.Land); var ok = a.Number == b.Number && first.AsSpan().SequenceEqual(second); foreach (var p in places[..2000]) ok &= MathF.Abs(earth.Base(p.X, p.Y) - a.Land.Height(p.X, p.Y)) < 0.4f; var other = PlanetMap.Make(8, war, d).Number != a.Number; Console.WriteLine($"{size.Shown}: number {a.Number:X16}, {(ok ? "the same" : "DIFFERENT")}; planet 8 {(other ? "is another" : "IS THE SAME ONE")}"); if (!ok || !other) wrong++;
        }
        return wrong;
    }

    private static void Save(PlanetMap m, BattleData d, string path, int px)
    {
        var rgba = PlanetPicture.Draw(m.Overview, px); var rgb = new byte[px * px * 3]; for (var i = 0; i < px * px; i++) { rgb[i * 3] = rgba[i * 4]; rgb[i * 3 + 1] = rgba[i * 4 + 1]; rgb[i * 3 + 2] = rgba[i * 4 + 2]; }
        void Dot(Vector2 at, float r, (int R, int G, int B) c, float hole = 0) { var x = (at.X + m.Half) / (2 * m.Half) * px; var y = (at.Y + m.Half) / (2 * m.Half) * px; for (var j = (int)(y - r - 2); j <= y + r + 2; j++) for (var i = (int)(x - r - 2); i <= x + r + 2; i++) { if ((uint)i >= px || (uint)j >= px) continue; var q = MathF.Sqrt((i - x) * (i - x) + (j - y) * (j - y)); if (q > r + 1.3f || q < hole) continue; var k = (j * px + i) * 3; var dark = q > r; rgb[k] = (byte)(dark ? 20 : c.R); rgb[k + 1] = (byte)(dark ? 16 : c.G); rgb[k + 2] = (byte)(dark ? 12 : c.B); } }
        foreach (var f in m.Fields) { var c = Convert.ToInt32(d.Planet.Ores[f.Ore].Colour[1..], 16); Dot(new(f.X, f.Z), 2.5f + MathF.Sqrt(f.Amount) / 90, (c >> 16, c >> 8 & 255, c & 255)); } Dot(m.Ship, 15, (255, 255, 255), 11); Dot(m.Hive, 15, (190, 20, 160), 11); BattleMap.Png(path, px, px, rgb);
    }
}
