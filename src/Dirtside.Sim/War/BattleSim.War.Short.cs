namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-field, G19; plan-v032-field.md 4). A supply depot running short: once a second each supply depot of ours works out its ammunition stock, the mean over the ammunition it can
// hold (cartridges, shells, rockets) of held over room (bulk goods are pooled across linked stores and say nothing of the front). Running short: under supply.shortShare with no ammunition
// set down there for supply.shortAfter s. Empty: none at all. Its map sign gets a thin stock bar (amber running short, red empty) and its panel says so. No pulse, no sound (no alarms).
// Our side only; the bugs never get it.
public sealed partial class BattleSim
{
    /// <summary>By building place: when ammunition was last set down there (tick), and the building (Number) that was for, so a new depot starts fed.</summary>
    private readonly int[] _fedAt = new int[WarState.Most], _fedFor = new int[WarState.Most];
    /// <summary>By building place: its ammunition stock (0..1, -1 none held there) and its state (0 fed, 1 running short, 2 empty). Worked out once a second.</summary>
    [Save.Made("worked out once a second")] private readonly float[] _ammoStock = new float[WarState.Most]; [Save.Made("worked out once a second")] private readonly byte[] _short = new byte[WarState.Most];
    private const byte AmmoFed = 0, AmmoShort = 1, AmmoEmpty = 2;

    /// <summary>Once a second (Supplies, after PlanCarries; one thread): each depot's stock and state; and the fall-back flag comes down with its building.</summary>
    partial void StepShort()
    {
        var w = _w!; FlagBuilding(); var su = _d.Supply; var all = w.Buildings;
        for (var k = 0; k < all.Count && k < WarState.Most; k++)
        {
            var s = all[k]; _ammoStock[k] = -1; _short[k] = AmmoFed; if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Depot) continue;
            if (_fedFor[k] != s.Number) { _fedFor[k] = s.Number; _fedAt[k] = (int)_tick; }
            float sum = 0; var kinds = 0; var held = 0; foreach (var g in AmmoGoods) { var most = MostOf(s, g); if (most <= 0) continue; sum += Math.Clamp(s.Has[(int)g] / (float)most, 0, 1); kinds++; held += s.Has[(int)g]; }
            if (kinds == 0) continue; var stock = sum / kinds; _ammoStock[k] = stock;
            _short[k] = held <= 0 ? AmmoEmpty : stock < su.ShortShare && _tick - _fedAt[k] > su.ShortAfter * ISimView.TicksPerSecond ? AmmoShort : AmmoFed;
        }
    }

    /// <summary>Deliver: ammunition set down in a depot of ours feeds it. One thread.</summary>
    partial void Delivered(Structure to, Good good, int many)
    {
        if (many <= 0 || to.Side != Side.Humans || good is not (Good.Cartridges or Good.Shells or Good.Rockets) || (uint)to.Slot >= (uint)_fedAt.Length || KindOf(to).Does != Purpose.Depot) return;
        _fedAt[to.Slot] = (int)_tick; _fedFor[to.Slot] = to.Number;
    }

    /// <summary>War.View Now(): our building's view gains the flag, and a depot its stock and state. Never for the bugs' eyes.</summary>
    partial void FieldNow(Structure s, BattleData.BuildingData d, ref BuildingNow v)
    {
        if (s.Side != Side.Humans || Viewer == Side.Bugs) return; var flag = _w!.FallFlag == s.Number && s.Stands; var depot = d.Does == Purpose.Depot && (uint)s.Slot < (uint)_ammoStock.Length;
        if (!flag && !depot) return; v = v with { FallBack = flag, Stock = depot ? _ammoStock[s.Slot] : -1, Supply = depot ? _short[s.Slot] : (byte)0 };
    }
}
