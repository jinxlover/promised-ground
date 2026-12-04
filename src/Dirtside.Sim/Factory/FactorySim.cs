namespace Dirtside.Sim.Factory;

/// <summary>The making side of the game on its own: one human colony and one household on a seeded site, each run by its computer player.</summary>
public sealed class FactorySim : ISim
{
    public readonly World World; public readonly Catalog Catalog; public readonly Map Map; public readonly FactoryRules Rules;
    public FactorySim(ulong seed, Func<double, double, float>? ground = null, bool humans = true, bool bugs = true, string? data = null, Land? land = null)
    {
        // The land gets the site's brook and woods and loses its trees where somebody builds, so the rules and the picture have the same ones.
        // Heights from a shared Earth come with the land under it.
        land ??= (ground?.Target as Earth)?.Land as Land ?? new Land(seed); Catalog = new Catalog(data); World = new World(seed, Site.Tiles * Map.Tile / 2.0, ground ?? land.Height) { Clears = land.Clear }; Map = Site.Make(World, Catalog, land); Rules = new FactoryRules(World, Catalog, Map, humans, bugs);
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
    private readonly World _world; private readonly Nature _nature;

    public FactoryRules(World world, Catalog cat, Map map, bool humans, bool bugs)
    {
        _world = world; _nature = new Nature(world, cat, map); if (humans) { Works = new Works(world, cat, map); People = new People(world, Works); Steward = new Steward(world, Works, People, new Blueprint(Works, Site.RoadX, Site.RoadZ)); Steward.Land(); }
        if (bugs) { Household = new Household(world, cat, map); Elders = new Elders(world, Household); Elders.Settle(); }
    }
    public void Step() { Steward?.Think(); Works?.Step(); People?.Step(); Elders?.Think(); Household?.Step(); _nature.Step(); }

    /// <summary>The household in one line.</summary>
    public string? Line() => Elders?.Line();

    /// <summary>Counts everything there is against the books. Null when it all adds up, else what doesn't.</summary>
    public string? Audit()
    {
        if (Household?.Audit() is { } bad) return bad; if (Works is null) return null; Array.Clear(Works.Ledger.Held); Works.Tally(Works.Ledger.Held); People!.Tally(Works.Ledger.Held); var i = Works.Ledger.Check();
        return i < 0 ? null : $"humans: {Works.Cat.Items[i]}: {Works.Ledger.Held[i]} there, {Works.Ledger.Should(i)} in the books";
    }
}

/// <summary>Ore, trees and water as places for the picture: one for every few tiles, thinner as they are dug.</summary>
internal sealed class Nature
{
    private readonly World _world; private readonly Map _map; private readonly List<(int Place, int Tile, int Start)> _all = []; private int _at;
    public Nature(World world, Catalog cat, Map map)
    {
        _world = world; _map = map; int timber = cat.Item("Timber"), trees = cat.Kind("trees"), ore = cat.Kind("ore_patch"), stream = cat.Kind("stream"); var d = world.DiceFor("nature");
        for (var z = 0; z < map.N; z++) for (var x = 0; x < map.N; x++)
        {
            var t = map.At(x, z); if (map.Water[t]) { if (x % 4 == 0 && !map.Water[map.At(x, Math.Max(0, z - 1))]) _world.Places.Add((ushort)stream, Side.Nobody, map.Wx(x + 2), map.Wx(z + 3.5), MathF.PI / 2); continue; }
            if (map.Ore[t] == 0) continue; var wood = map.Ore[t] == timber; if (wood ? (x + z) % 2 != 0 : x % 3 != 0 || z % 3 != 0) continue; var id = _world.Places.Add((ushort)(wood ? trees : ore), Side.Nobody, map.Wx(x + d.Unit()), map.Wx(z + d.Unit()), d.Range(0, 6.28f)); ref var p = ref _world.Places.Of(id);
            p.Holds = new Cargo(map.Ore[t], (ushort)Math.Min(9999, map.OreLeft[t])); p.Full = 1; _all.Add((id, t, map.OreLeft[t]));
        }
    }
    public void Step()
    {
        for (var k = 0; k < 4 && _all.Count > 0; k++)
        {
            _at = (_at + 1) % _all.Count; var (id, t, start) = _all[_at]; var top = _map.Top[t] != 0; if (_map.OreLeft[t] == 0 || top) { _world.Clears?.Invoke(_map.Wx(t % _map.N + 0.5), _map.Wx(t / _map.N + 0.5), 1); _world.Places.Remove(id); _all[_at] = _all[^1]; _all.RemoveAt(_all.Count - 1); continue; }
            _world.Places.Of(id).Full = _map.OreLeft[t] / (float)Math.Max(1, start);
        }
    }
}
