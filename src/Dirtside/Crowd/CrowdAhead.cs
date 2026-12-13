using System.Collections.Concurrent;
using Dirtside.Assets;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>v0.3.11 (load): the bodies a battle needs, read and baked on every thread while the main one makes the land: <see cref="CrowdPart"/> asked for them one after another, each soldier with his
/// own first-person arms and legs, and waited some 24 s for them. It asks as before, and finds them (or waits for the one it wants). What fails here fails again there, and is said there.</summary>
internal static class CrowdAhead
{
    public static void Begin(ISim sim, float between)
    {
        CrowdKind.BetweenShare = between; // before any kind loads, as CrowdPart does: what a kind is kept under depends on it
        var kinds = sim.Kinds.Where(k => !k.IsPlace).ToList(); var men = new List<KindInfo>(); static KindInfo Man(string name, Side side) => new(name, side, false, 0.4f, 1.85f, ["standard"], []);
        if (kinds.Exists(k => k.Name == "soldier_rifle")) { foreach (var name in CrowdPart.RoleNames) men.Add(Man(name, Side.Humans)); men.Add(Man("soldier_officer", Side.Humans)); }
        var folder = Path.Combine(AssetFolder.Find(), "models"); var views = new List<KindInfo>();
        foreach (var k in kinds.Concat(men)) if (k.Side == Side.Humans) foreach (var ending in new[] { ".fp", ".legs" }) if (File.Exists(Path.Combine(folder, k.Name + ending + ".glb"))) views.Add(k with { Name = k.Name + ending });
        if (sim is IWar { AtWar: true }) { men.Add(Man("worker_hangar", Side.Humans)); men.Add(Man("soldier_flyer", Side.Nobody)); } // CrowdCrews.cs
        var all = kinds.Concat(men).Concat(views).Where(CrowdKind.Missing).ToList(); if (all.Count == 0) return;
        _ = Task.Run(() => Parallel.ForEach(Partitioner.Create(all, EnumerablePartitionerOptions.NoBuffering), CrowdKind.Ahead));
    }
}
