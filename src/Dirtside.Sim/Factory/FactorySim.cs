namespace Dirtside.Sim.Factory;

/// <summary>The making side of the game on its own: one human colony and one household on a flat seeded site, each run by its computer player.</summary>
public sealed class FactorySim : ISim
{
    public readonly World World; public readonly Catalog Catalog; public readonly Map Map; public readonly FactoryRules Rules;
    public FactorySim(ulong seed, Func<double, double, float>? ground = null, bool humans = true, bool bugs = true, string? data = null)
    {
        Catalog = new Catalog(data); World = new World(seed, Site.Tiles * Map.Tile / 2.0, ground); Map = Site.Make(World, Catalog); Rules = new FactoryRules(World, Catalog, Map, humans, bugs);
    }
    public void Step() { World.Begin(); Rules.Step(); }
    public long Tick => World.Tick;
    public ulong Seed => World.Seed;
    public double HalfSize => World.HalfSize;
    public IReadOnlyList<KindInfo> Kinds => Catalog.Kinds;
    public IReadOnlyList<string> Items => Catalog.Items;
    public ReadOnlySpan<BodyView> Bodies => World.Bodies.View;
    public ReadOnlySpan<PlaceView> Places => World.Places.View;
    public ReadOnlySpan<Happening> Happenings => World.Happenings;
    public float Ground(double x, double z) => World.Ground(x, z);
}

/// <summary>All factory rules on a shared <see cref="World"/>. Whoever owns the world calls <see cref="World.Begin"/>, then this and the battle rules, once a tick.</summary>
public sealed class FactoryRules
{
    public readonly Works? Works; public readonly People? People; public readonly Steward? Steward; public readonly Household? Household; public readonly Elders? Elders;
    private readonly World _world;

    public FactoryRules(World world, Catalog cat, Map map, bool humans, bool bugs)
    {
        _world = world; if (humans) { Works = new Works(world, cat, map); People = new People(world, Works); Steward = new Steward(world, Works, People, new Blueprint(Works, Site.RoadX, Site.RoadZ)); Steward.Land(); }
        if (bugs) { Household = new Household(world, cat, map); Elders = new Elders(world, Household); Elders.Settle(); }
    }
    public void Step() { Steward?.Think(); Works?.Step(); People?.Step(); Elders?.Think(); Household?.Step(); }

    /// <summary>The household in one line.</summary>
    public string? Line() => Elders?.Line();

    /// <summary>Counts everything there is against the books. Null when it all adds up, else what doesn't.</summary>
    public string? Audit()
    {
        if (Household?.Audit() is { } bad) return bad; if (Works is null) return null; Array.Clear(Works.Ledger.Held); Works.Tally(Works.Ledger.Held); People!.Tally(Works.Ledger.Held); var i = Works.Ledger.Check();
        return i < 0 ? null : $"humans: {Works.Cat.Items[i]}: {Works.Ledger.Held[i]} there, {Works.Ledger.Should(i)} in the books";
    }
}
