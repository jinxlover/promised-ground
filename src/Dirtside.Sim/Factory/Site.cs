namespace Dirtside.Sim.Factory;

/// <summary>One flat piece of country from a seed: the humans' starting pool in the east, the household's in the west, a stream, and one copper patch each must reach for.</summary>
public static class Site
{
    public const int Tiles = 512, RoadX = 292, RoadZ = 246, HeartX = 98, HeartZ = 256;

    public static Map Make(World world, Catalog c, Land? land = null)
    {
        var d = world.DiceFor("site"); var m = new Map(Tiles); double p = d.Range(0, 6), q = d.Range(0, 6);
        for (var x = 0; x < Tiles; x++) { var mid = RoadZ - 84 + 5 * Math.Sin(x * 0.021 + p) + 3 * Math.Sin(x * 0.053 + q); for (var z = (int)mid - 3; z <= (int)mid + 3; z++) { var t = m.At(x, z); m.Water[t] = true; m.Cost[t] = 0; } }
        if (land is not null) { var mids = new float[(int)(Tiles * Map.Tile / 8) + 9]; for (var i = 0; i < mids.Length; i++) { var x = (i * 8 - 32) / Map.Tile; mids[i] = (float)m.Wx(RoadZ - 84 + 5 * Math.Sin(x * 0.021 + p) + 3 * Math.Sin(x * 0.053 + q) + 0.5); } land.Brook((float)m.Wx(0) - 32, 8, mids, 3.5f * Map.Tile - 0.3f); }
        int J(int a) => d.Below(a * 2 + 1) - a; long About(long n) => (long)(n * d.Range(0.9f, 1.1f)); int I(string n) => c.Item(n);
        // The order from north to south is the order of the lanes at the head of the road, so the lines in needn't cross much.
        m.AddPatch(I("Iron ore"), RoadX - 26 + J(7), RoadZ - 52 + J(4), 14, About(90000), ref d); m.AddPatch(I("Coal"), RoadX - 64 + J(6), RoadZ - 34 + J(6), 11, About(50000), ref d); m.AddPatch(I("Timber"), RoadX - 78 + J(6), RoadZ + 4 + J(5), 16, About(48000), ref d);
        m.AddPatch(I("Stone"), RoadX - 66 + J(6), RoadZ + 46 + J(5), 11, About(50000), ref d); m.AddPatch(I("Copper ore"), RoadX - 70 + J(8), RoadZ + 92 + J(5), 12, About(50000), ref d);
        m.Patches.Add(new Patch(I("Flax"), RoadX - 34 + J(4), RoadZ + 20 + J(2), 20, 0)); m.Patches.Add(new Patch(I("Grain"), RoadX - 30 + J(4), RoadZ + 62 + J(5), 22, 0));
        // The household's own pool lies round the place where it will live, every seam its own walk away.
        var turn = d.Range(0, 6.28f); (string Item, float R, int Size, long N)[] seams = [("Iron ore", 62, 10, 90000), ("Barrow earth", 46, 12, 45000), ("Coal", 60, 8, 40000), ("Stone", 50, 9, 50000), ("Copper ore", 78, 9, 50000)];
        for (var k = 0; k < seams.Length; k++) { var a = turn + k * MathF.Tau / seams.Length + d.Range(-0.25f, 0.25f); var r = seams[k].R + J(5); m.AddPatch(I(seams[k].Item), (int)(HeartX + MathF.Cos(a) * r), (int)(HeartZ + MathF.Sin(a) * r), seams[k].Size, About(seams[k].N), ref d, true); }
        // Woods stand where timber is felled; nothing else grows on ore, fields or water.
        if (land is not null) foreach (var patch in m.Patches) { var r = patch.Radius * Map.Tile; if (patch.Item == I("Timber")) land.Wood(m.Wx(patch.X), m.Wx(patch.Z), r); else land.Clear(m.Wx(patch.X), m.Wx(patch.Z), r + 2); }
        return m;
    }
}
