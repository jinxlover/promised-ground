using System.Reflection;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.4 track storage (notes 9, 4, 7): shared storage, stuck carriers, free labourers. Does-it-crash-or-break checks only; how it plays is the owner's.
/// Each was seen failing once (docs/reports/v014-storage.md).</summary>
public class V014StorageTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object?[] args) => o.GetType().GetMethod(name, Any, args.Select(a => a!.GetType()).ToArray())!.Invoke(o, args);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static WarState War(BattleSim s) => Field<WarState>(s, "_w");
    private static Body[] Bodies(BattleSim s) => Field<Body[]>(s, "_b");
    private static Haulage Haul(BattleSim s) => Field<Haulage>(s, "_haul");
    private static int Kind(BattleSim s, string name) => s.Data.Buildings.ToList().FindIndex(k => k.Name == name);
    private static Structure Place(BattleSim s, string kind, float x, float z) => (Structure)Call(s, "Place", Kind(s, kind), x, z, 0f, 1f)!;
    private static bool Until(BattleSim s, Func<bool> done, int ticks) { for (var i = 0; i < ticks; i++) { if (done()) return true; s.Step(); } return done(); }
    private static int Stored(BattleSim s, Good g) => (int)Call(s, "Stored", Side.Humans, g)!;
    private static int Cap(BattleSim s, Good g) => (int)Call(s, "NetCap", g)!;
    private static BattleSim Quiet(params (string, float)[] more) { var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 0, Bugs: 0, Works: false), With([("war.start.engineers", 0), ("war.start.workers", 5), .. more])); s.Step(); return s; }
    /// <summary>A point d metres from the ship, towards the middle of the map (so it stays on it).</summary>
    private static (float X, float Z) Off(WarState w, float d) { var l = MathF.Max(1, MathF.Sqrt(w.Ship.X * w.Ship.X + w.Ship.Z * w.Ship.Z)); return (w.Ship.X - w.Ship.X / l * d, w.Ship.Z - w.Ship.Z / l * d); }

    /// <summary>Check 1 (note 9): the ship and a linked depot are one stock with each good's own room; a depot far off keeps its own; the linked depot destroyed loses nothing,
    /// only the room drops. Seen failing once for real: Wreck cleared a fallen depot's goods (before NetFell).</summary>
    [Fact]
    public void One_stock_own_rooms_and_a_lost_depot_loses_nothing()
    {
        using var s = Quiet(); var w = War(s); var room = s.Data.Storage;
        var (nx, nz) = Off(w, 120); var depot = Place(s, "depot", nx, nz); s.Step();
        for (var g = 1; g < WarState.Goods; g++) if (BattleSim.Pooled((Good)g)) { w.Ship.Has[g] = 0; depot.Has[g] = 0; }
        w.Ship.Has[(int)Good.Iron] = 100; depot.Has[(int)Good.Iron] = 50;
        Assert.Equal(150, Stored(s, Good.Iron)); Assert.Equal(room.Ship!.Iron + room.Depot!.Iron, Cap(s, Good.Iron));
        depot.Has[(int)Good.Copper] = Cap(s, Good.Copper); Assert.Equal(0, (int)Call(s, "RoomFor", depot, Good.Copper)!); Assert.True((int)Call(s, "RoomFor", depot, Good.Iron)! > 0, "copper filled the iron's room");
        var (fx, fz) = Off(w, 520); var far = Place(s, "depot", fx, fz); s.Step(); far.Has[(int)Good.Iron] = 30;
        Assert.Equal(150, Stored(s, Good.Iron)); Assert.True(Until(s, () => far.Why == BattleSim.NotConnected, 40), $"a depot far off says \"{far.Why}\""); Assert.Equal(room.Depot.Iron, (int)Call(s, "MostOf", far, Good.Iron)!);
        Call(s, "Wreck", depot, false); s.Step();
        Assert.Equal(150, Stored(s, Good.Iron)); Assert.Equal(room.Ship.Iron, Cap(s, Good.Iron)); Assert.True(w.Ship.Has[(int)Good.Copper] > 0, "the depot's copper was lost");
        for (var t = 0; t < 20 * 5; t++) s.Step();
    }

    /// <summary>Check 2 (note 9): a works in the network makes from the shared stock with nothing carried to it, and what it makes reaches the stock; one outside says it isn't
    /// connected. Broken once: the works' "Not connected" check gone.</summary>
    [Fact]
    public void A_works_draws_from_the_shared_stock_and_one_outside_is_not_connected()
    {
        using var s = Quiet(); var w = War(s); var (nx, nz) = Off(w, 70); var furnace = Place(s, "hand_furnace", nx, nz); s.Step();
        w.Ship.Has[(int)Good.IronOre] = 100; w.Ship.Has[(int)Good.Coal] = 100; var iron = Stored(s, Good.Iron);
        Assert.True(Until(s, () => Stored(s, Good.Iron) > iron, 20 * 120), $"the linked furnace made no iron into the stock (\"{furnace.Why}\", crew {furnace.Crew})");
        Assert.Equal(0, furnace.Has[(int)Good.Iron]); Assert.DoesNotContain(Haul(s).Hands, c => c.Stage != 0 && c.To == furnace.Number);
        var (fx, fz) = Off(w, 540); var lone = Place(s, "hand_furnace", fx, fz);
        Assert.True(Until(s, () => lone.Why == BattleSim.NotConnected, 20 * 5), $"a furnace outside says \"{lone.Why}\"");
    }

    /// <summary>Check 3 (notes 4, 7): a carrier who makes no headway shows "Stuck", gives the job up within carry.stuckAfter, the walk is shunned, and he is a free hand counted
    /// with the free labourers. Broken once: GiveUp never called.</summary>
    [Fact]
    public void A_stuck_carrier_gives_up_and_is_free()
    {
        using var s = Quiet(("war.carry.stuckAfter", 3)); var w = War(s); var b = Bodies(s); var h = Haul(s); var first = (int)typeof(BattleSim).GetProperty("FirstWorker", Any)!.GetValue(s)!;
        var (px, pz) = Off(w, 90); Call(s, "SetDown", px, pz, Good.Food, 200);
        var u = -1; Assert.True(Until(s, () => { for (var k = 0; k < h.Hands.Length; k++) if (h.Hands[k].Stage == 1 && h.Hands[k].Team <= 1) { u = k; return true; } return false; }, 20 * 10), "nobody set off");
        var c = h.Hands[u]; ref var man = ref b[first + u]; float x = man.X, z = man.Z; var stuck = false;
        for (var t = 0; t < 20 * 6 && h.Hands[u].Stage != 0; t++) { s.Step(); b[first + u].X = x; b[first + u].Z = z; stuck |= b[first + u].Job == BodyJob.Stuck; } // held where he stands
        Assert.Equal(0, h.Hands[u].Stage); Assert.True(stuck, "he never showed Stuck"); Assert.True((bool)Call(s, "Shunned", c.From, c.To)!, "the walk he gave up isn't shunned");
        Assert.True((bool)Call(s, "FreeHand", u)!, "he isn't free"); Assert.True(s.War.LabourersIdle > 0);
        for (var t = 0; t < 20 * 5; t++) s.Step();
    }
}
