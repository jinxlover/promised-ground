using System.Numerics;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim;

/// <summary>The promises of docs/design/PLANET.md, looked at on a finished planet by its fields alone, not by asking whoever made it. For tests and tools.</summary>
public static class PlanetChecks
{
    public static List<string> Faults(PlanetMap m, WarSetup war, BattleData data)
    {
        var d = data.Planet; var size = PlanetMap.SizeFor(d, m.Half); var s = size.Scale; var bad = new List<string>(); float Far(Vector2 a, in OreField f) => Vector2.Distance(a, new(f.X, f.Z)); if (war.Apart <= 0 && (m.Apart < size.Near || m.Apart > size.Far)) bad.Add($"{m.Apart:0} m apart"); var ways = m.Overview.Ways(m.Ship.X, m.Ship.Y); if (float.IsInfinity(ways[m.Overview.At(m.Hive.X, m.Hive.Y)])) bad.Add("the Hive can't be reached");
        Span<double> grows = [0, 0]; var reach9 = d.Fair.Reach * s; for (var side = 0; side < 2; side++)
        {
            var home = side == 0 ? m.Ship : m.Hive; var who = side == 0 ? "we" : "they"; if (MathF.Max(MathF.Abs(home.X), MathF.Abs(home.Y)) > m.Half - 1000) bad.Add($"{who} stand at the edge"); for (var o = 0; o < d.Ores.Length; o++)
            {
                var ore = d.Ores[o]; if (!ore.Used) { foreach (var f in m.Fields) if (f.Ore == o) bad.Add($"{ore.Name} isn't in this demo"); continue; } var pool = 0; var near = 1e9f; foreach (var f in m.Fields) { if (f.Ore != o) continue; var far = Far(home, f); if (f.Start && far <= 800) pool += f.Amount; if (!f.Start && !ore.FromUs && far < reach9) grows[side] += f.Amount; if (f.Start || ore.First > 0 && far < d.Fields.FirstTo * s * 1.01f) continue; near = MathF.Min(near, far); }
                if (ore.Pool > 0 && MathF.Abs(pool / (ore.Pool * war.Pool) - 1) > d.Fields.PoolLuck + 0.01f) bad.Add($"{who} begin with {pool} {ore.Name}"); if (ore.FromUs && side == 1) continue; if (near < ore.Clear * s) bad.Add($"wild {ore.Name} {near:0} m from where {who} land"); if (near > ore.Within * s) bad.Add($"{who} have {near:0} m to more {ore.Name}");
            }
            foreach (var f in m.Fields) if (f.Start && Far(home, f) > 800 && Far(side == 0 ? m.Hive : m.Ship, f) > 800) bad.Add("a starting field lies far out");
        }
        if (Math.Min(grows[0], grows[1]) < d.Fair.Least) bad.Add($"first growth {grows[0]:0} and {grows[1]:0}");
        for (var i = 0; i < m.Fields.Count; i++)
        {
            var f = m.Fields[i]; if (float.IsInfinity(ways[m.Overview.At(f.X, f.Z)])) bad.Add($"field {i} can't be reached"); for (var k = 0; k < 9; k++) { var a = k * 0.7854f; var p = k == 8 ? new Vector2(f.X, f.Z) : new Vector2(f.X, f.Z) + f.Radius * 0.8f * new Vector2(MathF.Cos(a), MathF.Sin(a)); if (m.Land.Lie(p.X, p.Y, out _) == GroundKind.Water) { bad.Add($"field {i} lies in water"); break; } }
            for (var j = 0; j < i; j++) if (Far(new(f.X, f.Z), m.Fields[j]) < f.Radius + m.Fields[j].Radius) bad.Add($"fields {i} and {j} lie in one another");
        }
        return bad;
    }
}
