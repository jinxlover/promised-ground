using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, track hud: the resource strip's numbers (item 19). The depot's slider went in v0.1.1, and its check with it.</summary>
public class B3HudTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 2, Bugs: 0);
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Structure(BattleSim s, int number) => s.GetType().GetMethod("Find", Any)!.Invoke(s, [number])!;
    private static void Set(object o, string name, object v) => o.GetType().GetField(name, Any)!.SetValue(o, v);
    private static int[] Ints(object o, string name) => (int[])o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static int Depot(BattleSim s) { var kind = s.BuildingKinds.First(k => k.Name == "depot").Number; var all = new BuildingNow[256]; var n = s.CopyBuildings(all); return all[..n].First(b => b.Kind == kind && b.Side == Side.Humans).Number; }
    private static StoreNow Store(BattleSim s, int building, Good g) { var into = new StoreNow[16]; var n = s.CopyStore(building, into); for (var i = 0; i < n; i++) if (into[i].Good == g) return into[i]; throw new InvalidOperationException($"no {g} in {building}"); }
    private static StockNow Stock(BattleSim s, Good g) { var into = new StockNow[16]; var n = s.CopyStocks(Side.Humans, into); for (var i = 0; i < n; i++) if (into[i].Good == g) return into[i]; throw new InvalidOperationException($"no {g}"); }

    /// <summary>Ready is what may be spent (promised goods aren't), and a standing depot adds room for 200 rounds, half of its 400.</summary>
    [Fact]
    public void ReadyAndRoomFollowTheStores()
    {
        using var s = BattleSim.NewWar(5, Small); var d = Depot(s); var depot = Structure(s, d); Set(depot, "Built", 1f); var ship = Structure(s, s.War.Ours);
        Array.Clear(Ints(depot, "Has")); Array.Clear(Ints(depot, "Going")); var has = Ints(ship, "Has"); var going = Ints(ship, "Going"); has[(int)Good.Iron] = 900; going[(int)Good.Iron] = 30;
        var iron = Stock(s, Good.Iron); Assert.Equal(870, iron.Ready); Assert.True(iron.Has >= 900, $"Has {iron.Has}");
        Set(depot, "Ruin", true); var without = Stock(s, Good.Cartridges).Most; Set(depot, "Ruin", false); var with = Stock(s, Good.Cartridges).Most;
        Assert.Equal(20000, without); Assert.Equal(without + 200, with);
    }
}
