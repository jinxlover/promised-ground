using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>A bastion for battles that have no places of their own (the stand-in): behind the soldiers' line, X 8 to 34, facing west.
/// Everything in it does its job: ore from the drill rides the belt to the smelter, iron goes to the works, shells to the racks by the gate.</summary>
public static class TestBastion
{
    private const float W = -MathF.PI / 2, S = 0, N = MathF.PI, E = MathF.PI / 2;

    public static (string[] Kinds, string[] Items, PlaceView[] Places) Build()
    {
        var kinds = new List<string>(); var places = new List<PlaceView>(); string[] items = ["nothing", "iron ore", "coal", "shells", "fuel", "supplies"];
        void Put(string kind, double x, double z, float yaw, float busy = 0.6f, float full = 1, ushort item = 0, float built = 1, float health = 1)
        {
            var k = kinds.IndexOf(kind); if (k < 0) { k = kinds.Count; kinds.Add(kind); }
            places.Add(new PlaceView { Id = places.Count, Kind = (ushort)k, Side = Side.Humans, X = x, Z = z, Yaw = yaw, Built = built, Health = health, Busy = busy, Full = full, Holds = new Cargo(item, (ushort)(full * 100)) });
        }

        // The line: breastworks, sandbags, crates and shells, a gap for the road.
        for (var z = -43.75; z <= 44; z += 2.5) if (Math.Abs(z) > 4 && !(z > 8 && z < 24)) Put("trench_timber", 8 + 0.5 * Math.Sin(z * 0.21), z, W + 0.1f * (float)Math.Cos(z * 0.21));
        for (var i = 0; i < 3; i++) Put("trench_bags", 8.8, 10.3 + i * 5.4, W + 0.05f * (float)Math.Sin(i * 2.3)); Put("store_crates", 9.1, 12.9, W, 0, 1, 5); Put("store_shells", 9.1, 18.4, W, 0, 0.9f, 3); Put("store_crates", 9.2, 23.6, W, 0, 0.7f, 5); Put("store_drums", 12.4, 30.2, W + 0.5f, 0, 0.8f, 4); Put("store_crates", 13.6, -33, W - 0.3f, 0, 0.6f, 5);
        Put("trench_bags", 10.2, -5.2, S); Put("trench_bags", 10.2, 5.2, S); Put("bastion_lamp", 13.2, -4.4, W); Put("bastion_lamp", 13.2, 4.4, W); Put("bastion_lamp", 13.5, -24, W); Put("bastion_lamp", 13.5, 24, W);
        for (var z = -41; z <= 41; z += 5) if (Math.Abs(z) > 6) Put("trench_boards", 9.6, z, W);

        // The front, north to south: wall being built, corner, walls (one shot up), gun tower, walls, gate, wall, corner, furnace hall.
        Put("bastion_wall", 18, -40.6, W, built: 0.52f); Put("bastion_corner", 18, -35.5, W); Put("bastion_wall", 18, -30.6, W, health: 0.34f); Put("bastion_wall", 18, -25.6, W); Put("bastion_tower", 17.4, -19.3, W, 0.7f);
        Put("bastion_wall", 18, -12.75, W); Put("bastion_wall", 18, -7.75, W); Put("bastion_gate", 18, 0, W, 0.85f); Put("bastion_wall", 18, 7.75, W); Put("bastion_corner", 18, 12.2, W);
        for (var i = 0; i < 4; i++) Put("bastion_hall", 18, 17 + i * 5, W, 0.9f - 0.12f * i);
        Put("bastion_gable", 23.5, 35.6, S, 0.8f); Put("bastion_gable", 23.5, 13.4, N, 0.8f); Put("bastion_chimney", 32, 19, W, 0.9f); Put("bastion_chimney", 32, 29, W, 0.6f); Put("bastion_bell", 23.6, 7.6, W, 0.7f);
        for (var i = 0; i < 3; i++) Put("bastion_pipes", 30.4, 21.5 + i * 5, W);
        Put("store_heap", 35.5, 24, E, 0, 0.85f, 2);

        // The yard.
        Put("machine_drill", 27, -33, S, 0.9f, 1, 1); for (var i = 0; i < 4; i++) Put("machine_belt", 27, -28.7 + i * 2, S, 0.8f, 0.9f, 1);
        Put("machine_smelter", 27, -18.5, S, 0.95f, 1, 1); Put("store_heap", 33.2, -19, W, 0, 0.7f, 1); Put("machine_works", 27.5, -10, W, 0.8f, 0.7f, 3); Put("store_shells", 26.6, -5.2, W, 0, 0.9f, 3); Put("store_shells", 23.4, -5.2, W, 0, 0.6f, 3);
        Put("store_crates", 23.4, -8.6, S, 0, 1f, 5); Put("store_crates", 15.2, 8.2, 0.2f, 0, 0.75f, 5); Put("store_crates", 15.0, -8.6, -0.1f, 0, 0.5f, 5); Put("store_drums", 15.2, -12.8, 0.1f, 0, 0.9f, 4); Put("store_shells", 14.8, 15.4, W + 0.1f, 0, 1f, 3); Put("store_drums", 14.6, 34, 1.4f, 0, 0.6f, 4);
        foreach (var z in new[] { -38, -13, 12 }) { Put("machine_mast", 37, z, S); if (z < 12) Put("machine_wires", 37, z, S); }
        // For timing: the whole thing again and again behind itself.
        if (int.TryParse(Environment.GetEnvironmentVariable("DIRTSIDE_BASTIONS"), out var more)) { var one = places.Count; for (var n = 1; n < more; n++) for (var i = 0; i < one; i++) places.Add(places[i] with { Id = places.Count, X = places[i].X + 34 * (n % 8), Z = places[i].Z + 92 * (n / 8) - 92 * (more / 16) }); }
        return (kinds.ToArray(), items, places.ToArray());
    }
}
