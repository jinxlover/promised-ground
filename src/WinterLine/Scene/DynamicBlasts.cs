namespace WinterLine.Scene;

/// <summary>
/// The small blasts simulated at load (Render.DynamicFx): one settings row per munition kind, derived from the
/// munition table, and a fixed pool of vetted seeds per kind (each event picks one and gets its own turn and mirror).
/// Asset names are "dyn_&lt;kind&gt;#&lt;seed&gt;".
/// </summary>
public static class DynamicBlasts
{
    /// <param name="BoxWidth">Box width in metres (height is 1.4x); the grid is fixed, so the voxel scales with it.</param>
    /// <param name="Life">Seconds simulated (the look's cloud life).</param>
    /// <param name="Fire">Fireball heat and size (1 = HE on soil).</param>
    /// <param name="Dirt">Earth jets and dirt weight (0 = a hit on a hull).</param>
    public sealed record Spec(string Kind, float BoxWidth, float Life, float Fire, float Dirt);

    /// <summary>Seeds that passed the straight-edge check (WinterLine --dynamic-fx-vet 10: under 20% of the smoke in
    /// the side band at the end; seeds 2, 7 and 8 are the worst at 38-48%) and a look; the rest are left out. Seeds 1-10
    /// were checked; the pool is kept small so all small blasts fit the volume pass's 16 assets.</summary>
    public static readonly IReadOnlyDictionary<string, int[]> Pools = new Dictionary<string, int[]>
    {
        ["dyn_mortar"] = [10, 4],
        ["dyn_grenade"] = [10],
        ["dyn_rpg"] = [10],
        ["dyn_autocannon"] = [10],
    };

    public static Spec SpecFor(string kind)
    {
        Munition m = kind switch
        {
            "dyn_mortar" => Munitions.Mortar81,
            "dyn_grenade" => Munitions.Grenade,
            "dyn_rpg" => Munitions.Rpg,
            "dyn_autocannon" => Munitions.Autocannon30,
            _ => throw new ArgumentException($"No dynamic blast kind '{kind}'.", nameof(kind)),
        };
        var surface = kind == "dyn_rpg" ? Surface.VehicleHull : Surface.SnowOverSoil;
        var look = BlastLook.For(m, Fuze.PointDetonating, surface, m.FallAngleDeg, BlastSystem.Dynamic);
        var (fire, dirt) = kind switch
        {
            "dyn_rpg" => (1.35f, 0.15f),
            "dyn_autocannon" => (0.8f, 0.6f),
            "dyn_grenade" => (0.75f, 0.9f),
            _ => (1f, 1f),
        };
        return new Spec(kind, MathF.Max(5.6f, 4.0f * look.Radius), look.CloudLife, fire, dirt);
    }

    public static string AssetFor(string kind, int eventSeed)
    {
        var pool = Pools.TryGetValue(kind, out var p) ? p : throw new ArgumentException($"No dynamic blast kind '{kind}'.", nameof(kind));
        return $"{kind}#{pool[(int)((uint)eventSeed % (uint)pool.Length)]}";
    }

    public static bool IsDynamic(string asset) => asset.StartsWith("dyn_", StringComparison.Ordinal);

    public static (string Kind, int Seed) Parse(string asset)
    {
        var i = asset.IndexOf('#');
        return i > 0 && int.TryParse(asset.AsSpan(i + 1), out var seed)
            ? (asset[..i], seed)
            : throw new ArgumentException($"'{asset}' is not a dynamic blast asset (dyn_<kind>#<seed>).", nameof(asset));
    }
}
