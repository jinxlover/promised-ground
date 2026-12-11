namespace Dirtside.Sim.Battle;

// v0.1.4 (note 9, the owner's decision of 8 Dec 2026): shared storage. TRACK "storage" OWNS THIS FILE.
// Bulk goods (iron ore, iron, copper, coal, food, steel) and guns are one stock across the network: the ship plus every supply depot linked to it, a depot being linked when its
// influence circle touches the circle of the ship or of a linked depot (chained). Goods still lie in the buildings they were set down in (Has), but every count, price and room reads the
// network's sum. Each good has its own room: the ship's (storage.ship) plus storage.depot for each linked depot, so one good can never fill the base. A linked depot that falls or is cut
// off loses nothing: what it held goes into the ship and only the room drops (stock over it stays until spent; nothing more is set down). A depot not linked keeps its own stock in its
// own room (storage.depot) and joins again when it is linked. Works and furnaces linked to the network take their bulk inputs straight from it and put what they make into it; one not
// linked stands with "Not connected". Ammunition stays as it was: in each building, carried. The links are formed again only when InfluenceVersion moved, into fixed arrays.
// The Hive keeps its own economy: nothing here is the bugs'.
public sealed partial class BattleSim
{
    internal const string NotConnected = "Not connected";

    /// <summary>The goods the network shares: bulk goods and guns. Ammunition is not one of them.</summary>
    internal static bool Pooled(Good g) => g is Good.Iron or Good.Copper or Good.Coal or Good.Food or Good.IronOre or Good.Steel or Good.Howitzer or Good.Mortar or Good.Stone; // v0.3.4 (v034-stores, B11): stone is a bulk good

    [Save.Made("formed again from the buildings when InfluenceVersion moved, and after a load")] private readonly bool[] _netOn = new bool[WarState.Most], _netWas = new bool[WarState.Most];
    [Save.Made("formed again from the buildings when InfluenceVersion moved, and after a load")] private int _formedNet = -1, _netDepots;
    /// <summary>v0.3.4 (v034-stores, B13): by good, the room the linked depots give together (each its own row's "stores", a Goods yard more, or storage.depot).</summary>
    [Save.Made("formed again from the buildings when InfluenceVersion moved, and after a load")] private readonly int[] _netRoom = new int[WarState.Goods];

    private static readonly BattleData.StoreRoomData NoRoom = new();
    private BattleData.StoreRoomData ShipRoom => _d.Storage.Ship ?? NoRoom;
    private BattleData.StoreRoomData DepotRoom => _d.Storage.Depot ?? NoRoom;
    /// <summary>v0.3.4 (v034-stores, B13): a depot's own room for a good: its row's "stores" (the Goods yard), else storage.depot.</summary>
    private int RoomOf(Structure s, Good g) => KindOf(s).Stores is { } own ? own.Of(g) : DepotRoom.Of(g);

    /// <summary>The ship or a supply depot of ours (the Hive is not).</summary>
    private bool Storage(Structure s) => s.Side == Side.Humans && KindOf(s).Does is Purpose.Headquarters or Purpose.Depot;

    /// <summary>s is part of the network now (as last formed): a linked store, or a building whose circle touches a linked store's.</summary>
    private bool NetOn(Structure s) => (uint)s.Slot < (uint)_netOn.Length && _netOn[s.Slot] && s.Stands;

    /// <summary>A linked store standing now.</summary>
    private bool NetStore(Structure s) => Storage(s) && NetOn(s);

    /// <summary>A building's influence circle as FormInfluence makes it.</summary>
    private float NetR(Structure s, float grow) => KindOf(s).Influence * (s.Edge ? MathF.Max(1, _d.Influence.EdgeBonus) : 1) + grow;

    /// <summary>The links, formed again if a building of ours finished or fell since (one thread: the war's step, Pay and the first count). No allocation.</summary>
    private void FormNet()
    {
        if (_w is not { } w || _formedNet == _influenceVersion) return; var n = Math.Min(w.Buildings.Count, _netOn.Length);
        Array.Copy(_netOn, _netWas, _netOn.Length); Array.Clear(_netOn); var f = _d.Influence; var gives = 0; for (var k = 0; k < n; k++) if (Gives(w.Buildings[k])) gives++;
        var grow = MathF.Max(0, f.PerBuilding) * Math.Min(gives, Math.Max(0, f.CountMost));
        if (w.Ship is { } ship && ship.Stands && (uint)ship.Slot < (uint)n) _netOn[ship.Slot] = true;
        for (var changed = true; changed;)
        {
            changed = false; for (var k = 0; k < n; k++)
            {
                var s = w.Buildings[k]; if (_netOn[k] || !s.Stands || s.Side != Side.Humans || KindOf(s).Does != Purpose.Depot) continue; var r = NetR(s, grow);
                for (var o = 0; o < n; o++) { if (!_netOn[o]) continue; var x = w.Buildings[o]; if (!Storage(x)) continue; if (Apart(s, x) <= r + NetR(x, grow)) { _netOn[k] = changed = true; break; } }
            }
        }
        _netDepots = 0; Array.Clear(_netRoom); for (var k = 0; k < n; k++) { var s = w.Buildings[k]; if (!_netOn[k] || KindOf(s).Does != Purpose.Depot) continue; _netDepots++; for (var g = 1; g < WarState.Goods; g++) _netRoom[g] += RoomOf(s, (Good)g); } // v0.3.4 (v034-stores, B13): each depot its own room
        for (var k = 0; k < n; k++) // everything else of ours: in the network when its circle touches a linked store's
        {
            var s = w.Buildings[k]; if (_netOn[k] || Storage(s) || !Gives(s)) continue; var r = NetR(s, grow);
            for (var o = 0; o < n; o++) { var x = w.Buildings[o]; if (!_netOn[o] || !Storage(x)) continue; if (Apart(s, x) <= r + NetR(x, grow)) { _netOn[k] = true; break; } }
        }
        // A store that was linked and fell or was cut off: nothing is lost, its pooled goods go into the ship.
        var into = w.Ship is { } sh && sh.Stands ? sh : null; for (var k = 0; k < n; k++)
        {
            var s = w.Buildings[k]; if (!_netWas[k] || _netOn[k] || !Storage(s) || into is null || s == into) continue;
            for (var g = 1; g < WarState.Goods; g++) { var spare = s.Has[g] - s.Going[g]; if (Pooled((Good)g) && spare > 0) { into.Has[g] += spare; s.Has[g] -= spare; } } s.Version++; into.Version++; // what a carrier was promised stays for him
        }
        _formedNet = _influenceVersion;
    }

    /// <summary>A linked store is about to fall (Wreck clears what it held): its pooled goods go into the ship first, so the network loses nothing; only the room drops. One thread.</summary>
    private void NetFell(Structure s)
    {
        if (_w is not { } w || !NetStore(s) || s == w.Ship || !w.Ship.Stands) return; for (var g = 1; g < WarState.Goods; g++) if (Pooled((Good)g) && s.Has[g] > 0) { w.Ship.Has[g] += s.Has[g]; s.Has[g] = 0; } w.Ship.Version++;
    }

    /// <summary>What the network holds of a good, less what is promised out (Has - Going over the linked stores). Any thread.</summary>
    private int NetStock(Good g)
    {
        if (_w is not { } w) return 0; var n = 0; foreach (var s in w.Buildings) if (NetStore(s)) n += s.Has[(int)g] - s.Going[(int)g]; return n;
    }

    /// <summary>The network's room for a good: the ship's plus each linked depot's.</summary>
    private int NetCap(Good g) { if (_w is not { } w || !Pooled(g)) return 0; return (NetOn(w.Ship) ? ShipRoom.Of(g) : 0) + _netRoom[(int)g]; } // v0.3.4 (v034-stores, B13): the linked depots' own rooms

    /// <summary>Room left in the network for a good, counting what is on its way (never below 0: a store over its room takes nothing more).</summary>
    private int NetRoom(Good g)
    {
        if (_w is not { } w) return 0; var held = 0; foreach (var s in w.Buildings) if (NetStore(s)) held += s.Has[(int)g] + s.Coming[(int)g]; return Math.Max(0, NetCap(g) - held);
    }

    /// <summary>A supply depot not linked: its own room for a pooled good.</summary>
    private int OwnRoom(Structure s, Good g) => Math.Max(0, RoomOf(s, g) - s.Has[(int)g] - s.Coming[(int)g]); // v0.3.4 (v034-stores, B13): its row's room

    /// <summary>Takes n of a pooled good out of the linked stores, the ship first (Out is the caller's). False, and nothing is taken: there isn't enough.</summary>
    private bool TakeNet(Good g, int n)
    {
        if (n <= 0) return true; if (NetStock(g) < n) return false; var w = _w!;
        for (var pass = 0; pass < 2 && n > 0; pass++) foreach (var s in w.Buildings)
        {
            if (!NetStore(s) || (KindOf(s).Does == Purpose.Headquarters) != (pass == 0)) continue; var take = Math.Clamp(s.Has[(int)g] - s.Going[(int)g], 0, n); if (take <= 0) continue; s.Has[(int)g] -= take; s.Version++; n -= take; if (n == 0) break;
        }
        return true;
    }

    /// <summary>What a works or furnace made goes into the network: set in the linked store nearest it (In is the caller's).</summary>
    private void PutNet(Structure from, Good g, int n)
    {
        if (n <= 0 || _w is not { } w) return; Structure? best = null; var bd = float.MaxValue;
        foreach (var s in w.Buildings) { if (!NetStore(s) || s.Doomed) continue; var d = Apart(s, from); if (d < bd) { bd = d; best = s; } }
        best ??= w.Ship; best.Has[(int)g] += n; best.Version++;
    }

    /// <summary>A maker of ours has n of a pooled good to use: what it holds itself (a works landed stocked, a vehicle given back) and, linked, the network's.</summary>
    private int MakerHas(Structure s, Good g) => s.Has[(int)g] - s.Going[(int)g] + (s.Side == Side.Humans && Pooled(g) && NetOn(s) ? Math.Max(0, NetStock(g)) : 0);

    /// <summary>A maker uses n of a good: its own first, the rest from the network. One thread.</summary>
    private void MakerUses(Structure s, Good g, int n)
    {
        var own = Math.Clamp(s.Has[(int)g] - s.Going[(int)g], 0, n); s.Has[(int)g] -= own; n -= own; if (n > 0 && s.Side == Side.Humans && Pooled(g)) TakeNet(g, n);
    }

    /// <summary>Room for n more of a good a maker makes: pooled goods need room in the network; the rest room in the maker (ammunition waits there for carriers).</summary>
    private bool MakerRoom(Structure s, Good g, int n) => s.Side == Side.Humans && Pooled(g) ? NetRoom(g) >= n : s.Has[(int)g] + n <= KindOf(s).Holds;

    /// <summary>What a maker made: pooled goods into the network, the rest into its own store. One thread.</summary>
    private void MakerMade(Structure s, Good g, int n) { if (s.Side == Side.Humans && Pooled(g)) PutNet(s, g, n); else s.Has[(int)g] += n; }

    /// <summary>A linked maker keeps no pooled goods it doesn't use: what lies in it (a vehicle's price given back aside, which it uses first) goes into the network. One thread.</summary>
    private void Sweep(Structure s)
    {
        if (s.Side != Side.Humans || !NetOn(s)) return; for (var g = 1; g < WarState.Goods; g++) { var n = s.Has[g] - s.Going[g]; if (n <= 0 || !Pooled((Good)g) || InEach(s, (Good)g) > 0) continue; s.Has[g] -= n; s.Version++; PutNet(s, (Good)g, n); }
    }

    /// <summary>The words a full maker says: a pooled good with no room in the network waits for a supply depot; else carriers.</summary>
    private string MakerFull(Structure s, Good g) => s.Side == Side.Humans && Pooled(g) ? WaitingDepot : FullWhy(s, g);
}
