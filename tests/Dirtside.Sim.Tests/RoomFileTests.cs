using System.Text.Json.Nodes;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 (warrenart): the rooms files built beside the models (assets/places/rooms, tools/blender/rooms.py) load and can be used by the rules. Crash and break
/// checks only, each seconds long; each seen failing once on purpose (docs/reports/v012-warrenart.md).</summary>
public class RoomFileTests
{
    private static readonly string[] Ours = ["block", "ammo_works", "gun_works", "fitting_hall", "repair_depot"];

    /// <summary>Every rooms file loads; at most 32 rooms, every room with slots, all reachable from an outer doorway; the next-hop table agrees with a plain walk.
    /// Every Warren kind (both of each size, living and fallen), the Hive and our five buildings have theirs.</summary>
    [Fact]
    public void Every_rooms_file_loads_and_every_room_is_reachable()
    {
        var kinds = BattleData.Load().Buildings.Where(b => b.Does == Purpose.Warren).Select(b => b.Name).ToArray(); Assert.Equal(6, kinds.Length);
        string[] want = [.. kinds.SelectMany(k => new[] { RoomFile.FileOf(k, 0), RoomFile.FileOf(k, 1) }), "hive", .. Ours];
        foreach (var name in want) Assert.Contains(name, RoomFile.Names);
        foreach (var name in RoomFile.Names)
        {
            var f = RoomFile.Of(name)!; Assert.Equal(name, f.Kind);
            Assert.Equal([], f.Problems()); Assert.InRange(f.Rooms.Length, 1, RoomFile.MostRooms); Assert.All(f.Rooms, r => Assert.NotEmpty(r.Slots));
            var next = f.NextHop(); var n = f.Rooms.Length;
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                {
                    var at = a; for (var step = 0; at != b && step < n; step++) { var h = next[at * RoomFile.MostRooms + b]; Assert.NotEqual(255, h); Assert.Contains((Math.Min(at, h), Math.Max(at, h)), f.Links().Select(l => (Math.Min(l.A, l.B), Math.Max(l.A, l.B)))); at = h; }
                    Assert.Equal(b, at);
                }
        }
        Assert.NotNull(RoomFile.Of("hive")!.Heart); Assert.NotEmpty(RoomFile.Of("warren_tall")!.Eggs); Assert.NotEmpty(RoomFile.Of("warren_mid")!.Flags);
        Assert.Equal("warren_low_2_ruin", RoomFile.FileOf("warren_low_ruin", 7)); Assert.Equal("gun_works", RoomFile.FileOf("gun_works", 7)); Assert.Null(RoomFile.Of("bunker"));
    }

    /// <summary>The check itself: a file with its way in taken out, a room cut off, a room with no slots or too many rooms is named; the real one is not.</summary>
    [Fact]
    public void The_check_names_a_broken_rooms_file()
    {
        using var s = typeof(RoomFile).Assembly.GetManifestResourceStream("rooms.warren_mid.rooms.json")!; var text = new StreamReader(s).ReadToEnd(); Assert.Equal([], RoomFile.Parse(text).Problems());
        string Broken(Action<JsonNode> how) { var j = JsonNode.Parse(text)!; how(j); return j.ToJsonString(); }
        var noWayIn = RoomFile.Parse(Broken(j => { var d = j["doors"]!.AsArray(); foreach (var x in d.Where(x => (int)x!["b"]! < 0).ToArray()) d.Remove(x); }));
        Assert.Contains(noWayIn.Problems(), p => p.Contains("no doorway to the outside"));
        var cutOff = RoomFile.Parse(Broken(j => { var d = j["doors"]!.AsArray(); var outer = d.Where(x => (int)x!["b"]! < 0).Select(x => (int)x!["a"]!).ToHashSet(); d.Remove(d.First(x => (int)x!["b"]! >= 0 && !outer.Contains((int)x!["a"]!))); }));
        Assert.Contains(cutOff.Problems(), p => p.Contains("can't be reached"));
        var noSlots = RoomFile.Parse(Broken(j => j["rooms"]![1]!["slots"]!.AsArray().Clear()));
        Assert.Contains(noSlots.Problems(), p => p.Contains("has no slots"));
        var many = RoomFile.Parse(Broken(j => { var r = j["rooms"]!.AsArray(); while (r.Count <= RoomFile.MostRooms) r.Add(r[1]!.DeepClone()); }));
        Assert.Contains(many.Problems(), p => p.Contains($"{RoomFile.MostRooms + 1} rooms"));
    }
}
