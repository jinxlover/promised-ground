using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, bunkers: squads go into bunkers and board trucks by order. Quick "does it work and not break" checks only; how it looks and plays is the owner's to judge in the game.</summary>
public class B3BunkerTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static float Apart(in Body a, float x, float z) => MathF.Sqrt((a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z));
    private static WarSetup Small => new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4);

    /// <summary>A war with one squad and a finished bunker of ours 30 m from it, its front away from the ship.</summary>
    private static (BattleSim S, Squad Q, object Bunker, int Number) War(WarSetup war, ulong seed = 5, bool built = true)
    {
        var s = BattleSim.NewWar(seed, war, With(("war.start.engineers", 0))); for (var t = 0; t < 40; t++) s.Step();
        var q = ((Squad[])Field(s, "_squads")).First(x => x.Able > 3 && x.Trade == Trade.Soldiers); var kinds = s.BuildingKinds; var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == "bunker");
        var bunker = Call(s, "Place", kind, q.X + 30, q.Z, 0f, built ? 1f : 0f)!; return (s, q, bunker, (int)Field(bunker, "Number"));
    }

    /// <summary>Everybody standing of the squad is inside, the gunner at a machine gun nest.</summary>
    private static (BattleSim S, Squad Q, object Bunker, int Number) Inside(WarSetup war, ulong seed = 5)
    {
        var (s, q, bunker, number) = War(war, seed); var b = Bodies(s); s.Give(new Order(OrderKind.Move, q.I, (float)Field(bunker, "X"), (float)Field(bunker, "Z"), What: 2));
        bool All() { for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able && b[i].Within != number) return false; return true; }
        for (var t = 0; t < 20 * 90 && !All(); t++) s.Step(); Assert.True(All(), $"not all went in: {(int)Field(bunker, "Held")} inside of {q.Able}"); return (s, q, bunker, number);
    }

    /// <summary>A squad goes in by the door, the gunner takes a nest, nobody stands in the open; a move brings them out at the door; told in again, the bunker's fall throws them out.</summary>
    [Fact]
    public void ASquadGoesInAndComesOutByTheDoor()
    {
        var (s, q, bunker, number) = Inside(Small); using var _s = s; var b = Bodies(s); var snaps = (Snap[])Field(s, "_s");
        var gunner = Enumerable.Range(q.First, q.Count).First(i => b[i].Role == Role.Gunner && b[i].Able); var kind = (int)Field(bunker, "Kind"); var ports = s.BuildingKinds[kind].Name == "bunker" ? ((BattleData)Field(s, "_d")).Buildings[kind].Ports! : [];
        Assert.Equal("mg", ports.Where(p => p.Kind != "door").ElementAt(b[gunner].Port).Kind); Assert.Equal(q.Able, (int)Field(bunker, "Held"));
        s.Step(); for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able) { Assert.Equal(3, b[i].Where); Assert.True(snaps[i].Inside, $"man {i} is still met in the open"); }
        var (dx, dz) = ((float, float))Call(s, "DoorOf", bunker)!; s.Give(new Order(OrderKind.Move, q.I, q.X - 60, q.Z)); s.Step();
        for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Able) { Assert.Equal(-1, b[i].Within); Assert.True(Apart(b[i], dx, dz) < 4, $"man {i} came out {Apart(b[i], dx, dz):0} m from the door"); }
        Assert.Equal(0, (int)Field(bunker, "Held"));
        s.Give(new Order(OrderKind.Move, q.I, (float)Field(bunker, "X"), (float)Field(bunker, "Z"), What: 2)); for (var t = 0; t < 20 * 60 && (int)Field(bunker, "Held") < 3; t++) s.Step(); Assert.True((int)Field(bunker, "Held") >= 3, "they didn't go in again");
        Call(s, "Wreck", bunker, false); s.Step(); for (var i = q.First; i < q.First + q.Count; i++) Assert.Equal(-1, b[i].Within); Assert.Equal(0, (int)Field(bunker, "Held")); Assert.Equal(-1, q.Enter);
    }

    /// <summary>Blade bugs at the walls (made unkillable, so they stay) never hurt a man inside: they are out of the table, and the bugs must break the bunker.</summary>
    [Fact]
    public void NoBladeReachesAManInABunker()
    {
        var (s, q, bunker, number) = Inside(new WarSetup(Half: 1500, Apart: 2400, Squads: 1, Bugs: 120)); using var _s = s; var b = Bodies(s);
        var hp = Enumerable.Range(q.First, q.Count).Where(i => b[i].Able).ToDictionary(i => i, i => b[i].Hp); var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs && s.Puttable[k].Kind == "bug_hurrier");
        float x = (float)Field(bunker, "X"), z = (float)Field(bunker, "Z"); var (dx, dz) = ((float, float))Call(s, "DoorOf", bunker)!;
        s.Do(new Cheat(CheatKind.Put, kind, 4, x, z + 5f)); s.Do(new Cheat(CheatKind.Put, kind, 4, dx, dz)); s.Do(new Cheat(CheatKind.Put, kind, 3, x - 6f, z)); s.Step();
        var put = 0; for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone && Apart(b[i], x, z) < 12) { b[i].Hp = 1e9f; b[i].Full = 1e9f; put++; } Assert.True(put > 4, "no bugs were put by the walls");
        for (var t = 0; t < 20 * 20; t++) { s.Step(); foreach (var (i, h) in hp) Assert.True(b[i].Within == number && b[i].Hp >= h && !b[i].Down, $"man {i} inside was hurt or pulled out (hp {b[i].Hp:0} of {h:0})"); }
    }

    /// <summary>A squad told onto a cargo truck walks to it and climbs in; told somewhere, the truck takes them; Stop lets them off where it stands.</summary>
    [Fact]
    public void ASquadBoardsATruckRidesAndGetsOffOnStop()
    {
        var (s, q, _, _) = War(Small); using var _s = s; var b = Bodies(s); var first = (int)Call(s, "get_FirstTruck")!;
        var truck = Enumerable.Range(first, 80).First(i => b[i].Able && b[i].Role == Role.Driver); var e = s.CanEnter(q.I, b[truck].X, b[truck].Z); Assert.True(e.Can && e.Truck, $"the truck says no: {e.Why}");
        s.Give(new Order(OrderKind.Move, q.I, b[truck].X, b[truck].Z, What: 2)); var men = Enumerable.Range(q.First, q.Count).Where(i => b[i].Able).ToArray();
        for (var t = 0; t < 20 * 90 && !men.All(i => b[i].Riding); t++) s.Step(); Assert.True(men.All(i => b[i].Riding && b[i].Carrier == truck && b[i].Where == 4), "not all climbed in");
        float x0 = b[truck].X, z0 = b[truck].Z; s.Give(new Order(OrderKind.Move, q.I, x0 + 250, z0)); for (var t = 0; t < 20 * 20; t++) s.Step();
        Assert.True(Apart(b[truck], x0, z0) > 20, $"the truck didn't drive them ({Apart(b[truck], x0, z0):0} m)"); Assert.True(men.All(i => b[i].Riding), "they got off before they were there");
        s.Give(new Order(OrderKind.Stop, q.I)); for (var t = 0; t < 20; t++) s.Step(); Assert.True(men.All(i => !b[i].Riding && b[i].Within == -1 && Apart(b[i], b[truck].X, b[truck].Z) < 6), "Stop didn't let them off by the truck");
    }

    /// <summary>The door's question: full, being built, not ours, a truck; and nonsense never throws.</summary>
    [Fact]
    public void CanEnterAnswersAndNeverThrows()
    {
        var (s, q, bunker, _) = War(Small); using var _s = s; float x = (float)Field(bunker, "X"), z = (float)Field(bunker, "Z"); var b = Bodies(s);
        var open = s.CanEnter(q.I, x + 1, z - 1); Assert.True(open.Can && !open.Truck && open.Fit == q.Able, $"an empty bunker says {open.Why}, fit {open.Fit}");
        var men = (int[])Field(bunker, "Men"); var other = ((Squad[])Field(s, "_squads"))[q.I + 1].First; Array.Fill(men, other);
        var full = s.CanEnter(q.I, x, z); Assert.False(full.Can); Assert.StartsWith("Full", full.Why); Array.Fill(men, -1);
        var kinds = s.BuildingKinds; var outline = Call(s, "Place", Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == "bunker"), x, z + 40, 0f, 0f)!; Assert.Equal("Being built", s.CanEnter(q.I, x, z + 40).Why);
        bunker.GetType().GetField("Side", Any)!.SetValue(bunker, Side.Bugs); Assert.Equal("Not ours", s.CanEnter(q.I, x, z).Why); bunker.GetType().GetField("Side", Any)!.SetValue(bunker, Side.Humans);
        var first = (int)Call(s, "get_FirstTruck")!; var truck = Enumerable.Range(first, 80).First(i => b[i].Able && b[i].Role == Role.Driver); var t = s.CanEnter(q.I, b[truck].X, b[truck].Z); Assert.True(t.Can && t.Truck && t.Fit > 0, $"the truck says {t.Why}");
        foreach (var (g, px, pz) in new[] { (-1, x, z), (99999, x, z), (q.I, float.NaN, z), (q.I, x, float.PositiveInfinity), (q.I, 1e9f, -1e9f), (q.I, -1f, -1f) })
        { var a = s.CanEnter(g, px, pz); Assert.False(a.Can && (g < 0 || g > 9999)); s.Give(new Order(OrderKind.Move, g, px, pz, What: 2)); }
        for (var k = 0; k < 5; k++) s.Step(); Assert.NotNull(outline);
    }
}
