using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>Ore in the ground of a war's map. Found: we know of it. FoundBugs: the Hive knows of it (its bodies have been near it, or it lay beside the Hive at the start).</summary>
internal sealed class Patch
{
    public Good Good; public float X, Z, Radius; public int Left, Full; public bool Found, FoundBugs;
    /// <summary>What our mines dig out of it (Build 4): an iron field gives iron ore, which a furnace smelts into iron; the rest come out as they are. The Hive's digs take <see cref="Good"/> itself.</summary>
    public Good Dug => Good == Good.Iron ? Good.IronOre : Good;
    /// <summary>v0.3.4 (contract; v034-stores): the bugs dig and found on it: every field but stone (they take nothing dead and grey).</summary>
    public bool Eaten => Good != Good.Stone;
}

/// <summary>A war's map as the rules keep it. A real planet comes from <see cref="PlanetMap"/>; the small proving ground is made here: the ship in the east, the Hive in the west, a little ore near each, the rich fields between them and on the sides. Nobody has been here before: no roads, no houses, no trenches.</summary>
internal sealed class Planet
{
    /// <summary>The real planet this is, or null on a proving ground.</summary>
    public PlanetMap? Map;
    public required float ShipX, ShipZ, HiveX, HiveZ; public required Patch[] Patches;
    /// <summary>v0.1.1 (A6.2): the patches where a minor bug colony stands at the landing (<see cref="PlanetMap.Colonies"/>; on the proving ground only when a test asks, WarSetup.Colonies).</summary>
    public int[] Colonies = [];

    /// <summary>A planet's ground for the rules. Nothing is worked out here that isn't asked for later; heights come from <see cref="Earth.Base"/>, and what stops or slows walkers from <see cref="PlanetLand.Lie"/>.</summary>
    internal static BattleField Field(PlanetMap m)
    {
        var earth = new Earth(m.Land, m.Overview); var patches = m.Fields.Select(f => new Patch { Good = f.Good, X = f.X, Z = f.Z, Radius = f.Radius, Left = f.Amount, Full = f.Amount, Found = f.Start && Vector2.Distance(new(f.X, f.Z), m.Ship) < Vector2.Distance(new(f.X, f.Z), m.Hive), FoundBugs = f.Start && Vector2.Distance(new(f.X, f.Z), m.Hive) <= Vector2.Distance(new(f.X, f.Z), m.Ship) }).ToArray();
        return new BattleField { HalfSize = m.Half, Surface = (x, z) => earth.Roofed(x, z), SectorHalf = 120, Items = Goods, Land = earth, TrenchHalf = Earth.FloorHalf, TrenchDepth = earth.TrenchDepth, Planet = new Planet { ShipX = m.Ship.X, ShipZ = m.Ship.Y, HiveX = m.Hive.X, HiveZ = m.Hive.Y, Patches = patches, Map = m, Colonies = [.. m.Colonies] } };
    }
    private static readonly string[] Goods = ["nothing", "ammunition", "shells", "iron", "copper ore", "coal", "food", "howitzer", "mortar", "iron ore", "rockets", "steel", "stone"]; // by Good: what a load is (v0.3.4, v034-stores: stone)

    /// <summary>The ground a war is fought on: a planet, or below <see cref="PlanetMap.Least"/> the small proving ground.</summary>
    public static BattleField Field(ulong seed, WarSetup w, BattleData d)
    {
        if (w.Half >= PlanetMap.Least) { return Field(PlanetMap.Make(seed, w, d)); }
        var half = Math.Clamp(w.Half, 500, 2000); var earth = new Earth(new Land(seed, riverAt: Land.RiverEvery / 2, roads: false)); var dice = new Dice(seed ^ 0x3A9); var apart = Math.Clamp(w.Apart, 400, 2 * half - 360);
        Vector2 Level(float x, float z) // the flattest place near by
        {
            var best = new Vector2(x, z); var bs = 1e9f; for (var k = 0; k < 60; k++) { float px = x + dice.Range(-90, 90), pz = z + dice.Range(-160, 160), lo = 1e9f, hi = -1e9f; for (var a = 0; a < 24; a++) { var r = a % 3 * 22 + 12; var h = earth.Base(px + r * MathF.Cos(a * 0.8f), pz + r * MathF.Sin(a * 0.8f)); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); } if (hi - lo < bs) { bs = hi - lo; best = new Vector2(px, pz); } }
            return best;
        }
        var ship = Level(apart / 2, 0); var hive = Level(-apart / 2, 0); var ore = new List<Patch>();
        void Add(Good g, float x, float z, float r, int much) { x = Math.Clamp(x, -half + 60, half - 60); z = Math.Clamp(z, -half + 60, half - 60); for (var t = 0; t < 30; t++) { var free = true; foreach (var o in ore) if (Vector2.Distance(new(o.X, o.Z), new(x, z)) < o.Radius + r + 25) free = false; if (free) break; x = Math.Clamp(x + dice.Range(-40, 40), -half + 60, half - 60); z = Math.Clamp(z + dice.Range(-40, 40), -half + 60, half - 60); } ore.Add(new Patch { Good = g, X = x, Z = z, Radius = r, Left = much, Full = much, Found = true, FoundBugs = true }); }
        // Each side has the same: iron and coal within reach of home, copper further out. The good fields lie where both want to go.
        foreach (var (home, way) in (ReadOnlySpan<(Vector2, float)>)[(ship, -1), (hive, 1)])
        {
            var s = dice.Chance(0.5f) ? 1 : -1; Add(Good.Iron, home.X + way * 60, home.Y + s * dice.Range(120, 160), 16, d.Start.PatchNear); Add(Good.Coal, home.X + way * 70, home.Y - s * dice.Range(130, 170), 14, d.Start.PatchNear); Add(Good.Copper, home.X + way * dice.Range(230, 300), home.Y + s * dice.Range(260, 380), 14, d.Start.PatchNear);
        }
        for (var k = 0; k < 6; k++) { var g = (k % 3) switch { 0 => Good.Iron, 1 => Good.Copper, _ => Good.Coal }; Add(g, dice.Range(-0.16f, 0.16f) * apart, ((k + 0.5f) / 6 - 0.5f) * 2 * (half - 180) + dice.Range(-60, 60), 24, d.Start.PatchFar); }
        var rich = ore.Count; // v0.1.4 (note 5): the small fields near the ship come after the rich ones, so the colonies' fields (6.. rich) are as they were
        // Behind the ship (away from the Hive, clear of the landing, which stands towards it), on the flattest of the spots tried, so its mine can stand.
        var nd = new Dice(seed ^ 0x4EA2C0FFEEUL); foreach (var o in d.Planet.Ores) if (o.Used && o.Near > 0 && o.Good != Good.None)
        {
            var best = ship; var bs = float.MaxValue;
            for (var t = 0; t < 32; t++)
            {
                var r = nd.Range(o.NearFrom, MathF.Max(o.NearFrom, o.NearTo)); var a = nd.Range(-1.1f, 1.1f); var at = ship + r * new Vector2(MathF.Cos(a), MathF.Sin(a)); var free = true; foreach (var q in ore) free &= Vector2.Distance(new(q.X, q.Z), at) >= q.Radius + 12 + 25; if (!free) continue;
                float lo = 1e9f, hi = -1e9f; for (var k = 0; k < 7; k++) { var e = k == 6 ? at : at + 12 * new Vector2(MathF.Cos(k * 1.0472f), MathF.Sin(k * 1.0472f)); var h = earth.Base(e.X, e.Y); lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); } if (hi - lo < bs) { bs = hi - lo; best = at; }
            }
            if (bs < float.MaxValue) Add(o.Good, best.X, best.Y, 12, o.Near); // no free spot tried: no field (never one under the ship); the kit then leaves its mine out
        }
        // v0.3.4 (v034-stores, B11): one stone field beside each home, out at the stone row's pool distance, away from the other side; after the near fields, with its own dice, so
        // every field before it (the colonies' among them) is where it was.
        var sd = new Dice(seed ^ 0x570E0F1E1DUL); foreach (var o in d.Planet.Ores) if (o.Used && o.Good == Good.Stone && o.Pool > 0)
            foreach (var (home, way) in (ReadOnlySpan<(Vector2, float)>)[(ship, 1), (hive, -1)]) { var r = sd.Range(o.PoolFrom, MathF.Max(o.PoolFrom, o.PoolTo)) * 0.5f; var a = sd.Range(-1.0f, 1.0f); Add(Good.Stone, home.X + way * r * MathF.Cos(a), home.Y + r * MathF.Sin(a), 14, d.Start.PatchNear); }
        foreach (var p in ore) { earth.Wear(p.X, p.Z, p.Radius, 0.8f); for (var i = 0; i < 5; i++) earth.Wear(p.X + dice.Range(-1, 1) * p.Radius, p.Z + dice.Range(-1, 1) * p.Radius, p.Radius * 0.4f, 0.6f); }
        // v0.1.1 (A6.2): colonies on the proving ground only when a test asks: on the rich fields between and beside the two, one each, the furthest from both first.
        var colonies = new List<int>(); if (w.Colonies > 0) foreach (var k in Enumerable.Range(6, Math.Max(0, rich - 6)).OrderByDescending(k => MathF.Min(Vector2.Distance(new(ore[k].X, ore[k].Z), ship), Vector2.Distance(new(ore[k].X, ore[k].Z), hive)))) if (colonies.Count < w.Colonies) colonies.Add(k);
        return new BattleField { HalfSize = half, Surface = (x, z) => earth.Roofed(x, z), SectorHalf = 120, Items = Goods, Land = earth, TrenchHalf = Earth.FloorHalf, TrenchDepth = earth.TrenchDepth, Planet = new Planet { ShipX = ship.X, ShipZ = ship.Y, HiveX = hive.X, HiveZ = hive.Y, Patches = ore.ToArray(), Colonies = [.. colonies] } };
    }
}
