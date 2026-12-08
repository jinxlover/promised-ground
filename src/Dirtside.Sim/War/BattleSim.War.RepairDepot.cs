namespace Dirtside.Sim.Battle;

// Build 5 (the owner's Q4 and item 20). OWNER: the supply track (wave 2); vehicles-wire (wave 4) adds the parked-truck look.
// The repair depot (research repair_depot) mends vehicles parked within war.json repairDepot.reach of its walls, repairDepot.atOnce at a time, repairDepot.mend health a
// second each, paying one iron for every repairDepot.ironPer health from the ship and supply depots (as Engineers pay), with no Engineers. v0.1.2 (economy W1): nothing drives here
// by itself; the player parks a vehicle in reach. It stores rockets (repairDepot.rocketsRoom), which labourers bring on foot (.Haul.cs).
// Nobody else mends a vehicle by himself. Wrecks are dead bodies: never mended here, only cleared (BattleSim.War.Wrecks.cs).
public sealed partial class BattleSim
{
    private const string MendWaitsIron = "Waiting for iron";

    /// <summary>Once a second, one thread, from the war's step: each depot mends the nearest parked vehicles.</summary>
    internal void StepRepairDepots()
    {
        var w = _w!; var rd = _d.RepairDepot; // v0.1.2 (economy W1): no vehicle drives here by itself; one the player parks in reach is mended
        // Depots: the nearest parked damaged vehicles within reach, atOnce at a time, each mended by one depot only.
        Span<bool> taken = stackalloc bool[TruckSlots]; Span<int> pick = stackalloc int[Math.Clamp(rd.AtOnce, 0, 8)];
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.RepairDepot) continue; var k = KindOf(s); var reach = MathF.Max(k.HalfWide, k.HalfDeep) + MathF.Max(0, rd.Reach);
            var n = 0; for (var slot = 0; slot < pick.Length; slot++)
            {
                var near = -1; var nd = reach * reach; for (var t = 0; t < TruckSlots; t++)
                {
                    if (taken[t]) continue; ref var b = ref _b[FirstTruck + t]; if (!b.Able || b.Full <= 0 || b.Hp >= b.Full && !PartsHurt(t) || b.VX * b.VX + b.VZ * b.VZ > 0.25f) continue; // parked: (nearly) still; v0.1.2 (armour W4): or a part hurt
                    float dx = b.X - s.X, dz = b.Z - s.Z, d = dx * dx + dz * dz; if (d <= nd) { nd = d; near = t; }
                }
                if (near < 0) break; taken[near] = true; pick[n++] = near;
            }
            s.Busy = pick.Length == 0 ? 0 : n / (float)pick.Length; if (n == 0) { if (ReferenceEquals(s.Why, MendWaitsIron)) s.Why = ""; continue; }
            var paid = true; for (var j = 0; j < n; j++)
            {
                ref var b = ref _b[FirstTruck + pick[j]]; var much = MathF.Min(MathF.Max(0, rd.Mend), b.Full - b.Hp); var parts = DepotMend(pick[j]); /* v0.1.2 (armour W4): its worst part, the worst first; iron for each part mended */ if (much <= 0 && parts <= 0) continue; var owed = MathF.Max(0, much) / MathF.Max(1, rd.IronPer) + parts;
                s.Work += owed; // iron owed, paid a whole one at a time
                while (s.Work >= 1) { if (!Pay(Side.Humans, new Cost(1, 0, 0, 0))) { paid = false; break; } s.Work -= 1; }
                if (!paid) { s.Work = MathF.Max(0, s.Work - owed); break; } b.Hp = MathF.Min(b.Full, b.Hp + MathF.Max(0, much));
            }
            if (!paid) s.Why = MendWaitsIron; else if (ReferenceEquals(s.Why, MendWaitsIron)) s.Why = "";
        }
    }

    /// <summary>The nearest supply depot or repair depot of ours with rockets to give, whose walls are within <paramref name="reach"/> of x, z; null: none. The ship, works and cargo trucks
    /// never give the Sower rockets (the owner: "resupplied only at a supply depot or the repair depot, whichever has rockets stored"). Any thread; reads only.</summary>
    internal Structure? RocketsNear(float x, float z, float reach)
    {
        if (_w is null) return null; Structure? best = null; var bd = float.MaxValue; foreach (var s in _w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does is not (Purpose.Depot or Purpose.RepairDepot or Purpose.Crate) || s.Has[(int)Good.Rockets] - s.Going[(int)Good.Rockets] <= 0 || Lifted(s)) continue; // v0.1.1 (A2, EXEC011 q14): an ammo crate holds rockets too; v0.1.2 (crates W2): not one being carried
            var k = KindOf(s); float dx = s.X - x, dz = s.Z - z, d = MathF.Sqrt(dx * dx + dz * dz) - MathF.Max(k.HalfWide, k.HalfDeep); if (d <= reach && d < bd) { bd = d; best = s; }
        }
        return best;
    }

    /// <summary>The Sower at x, z takes up to n rockets from a supply depot or repair depot within repairDepot.reach of its walls that has them. How many it got (0: none there). One thread.</summary>
    internal int TakeRockets(float x, float z, int n)
    {
        if (_w is null || n <= 0 || RocketsNear(x, z, MathF.Max(0, _d.RepairDepot.Reach)) is not { } s) return 0; var r = (int)Good.Rockets;
        var k = Math.Clamp(s.Has[r] - s.Going[r], 0, n); s.Has[r] -= k; _w.Out[(int)Side.Humans, r] += k; return k;
    }
}
