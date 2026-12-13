using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-orbit, G01): the ship's computer player calls from orbit by simple rules, at its think (inside ViewAs(Side.Humans): it reads only what our side's eyes and reports say, our
// stores and our squads). At most one call a think, through HumanDecide, so it lands after the seat's delay as its other orders do. The AI commander (Ctrl+U) never calls (owner's ruling).
public sealed partial class BattleSim
{
    /// <summary>Its seat's key for a call: this plus the call's number (lists under 100 long; clear of KeyDefence's and KeySwitch's ranges).</summary>
    private const int KeyCall = 10600;

    partial void HumanCalls()
    {
        if (_w is not { } w || w.Ship.Ruin || _d.Calls.Length == 0) return; SizeCalls(); var ai = _d.HumanAi;
        for (var n = 0; n < _d.Calls.Length; n++)
        {
            var r = _d.Calls[n]; if (CallWhyNot(n, out _) != "") continue;
            var o = r.Kind switch
            {
                CallKind.Shelling => HumanMarkCall(n) /* v0310-minds: a known Rocket bug first */ ?? HumanCrowdCall(n, r, Math.Max(1, ai.CallCrowd)),
                CallKind.Bombing => HumanCrowdCall(n, r, Math.Max(1, ai.CallBombCrowd)),
                CallKind.Supply => HumanAmmoCall(n),
                CallKind.Plug => PlugCall(n), // v0.3.5 (contract; v035-orders, C12): HumanPlugCall (BattleSim.V035.cs)
                CallKind.Strike => CraftCall(n), // v0.3.10 (v0310-minds): HumanCraftCall (BattleSim.War.HumanAir.cs): its sergeant's line, a known Rocket bug, a crowd
                CallKind.Cover => CraftCall(n), // the squad in most trouble
                CallKind.Lift => CraftCall(n), // one supply route to the furthest outpost
                _ => HumanKitCall(n, r, ai.CallFitFar),
            };
            if (o is { } call) { HumanDecide(KeyCall + n, call); return; }
        }
    }

    private static Told CallAt(int n, float x, float z, float toX, float toZ) => new() { Kind = OrderKind.Call, Group = -1, Man = -1, What = n, X = x, Z = z, ToX = toX, ToZ = toZ };

    /// <summary>The largest crowd our squads report of at least <paramref name="least"/> bugs that the call can reach with none of ours inside: on it (a run: through it along its way).
    /// Only the few largest are asked about (each ask walks every body), largest first.</summary>
    private Told? HumanCrowdCall(int n, BattleData.CallData r, int least)
    {
        const int Most = 6; Span<int> bodies = stackalloc int[Most], squad = stackalloc int[Most], spot = stackalloc int[Most]; var found = 0;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; for (var t = 0; t < q.ToldN; t++)
            {
                var b = q.Told[t].Bodies; if (b < least || found == Most && b <= bodies[Most - 1]) continue; var at = Math.Min(found, Most - 1); while (at > 0 && bodies[at - 1] < b) { if (at < Most) { bodies[at] = bodies[at - 1]; squad[at] = squad[at - 1]; spot[at] = spot[at - 1]; } at--; }
                bodies[at] = b; squad[at] = k; spot[at] = t; if (found < Most) found++;
            }
        }
        for (var i = 0; i < found; i++)
        {
            var s = _squads[squad[i]].Told[spot[i]]; Told o;
            if (r.Kind == CallKind.Bombing)
            {
                var way = new Vector2(s.VX, s.VZ); if (way.LengthSquared() < 0.25f) way = new Vector2(s.X - _w!.Ship.X, s.Z - _w.Ship.Z); if (way.LengthSquared() < 0.01f) way = new Vector2(0, 1); way = Vector2.Normalize(way);
                var len = MathF.Max(10, r.Length); var start = new Vector2(s.X, s.Z) - way * (len * 0.5f); var end = start + way * len; o = CallAt(n, start.X, start.Y, end.X, end.Y);
            }
            else o = CallAt(n, s.X, s.Z, s.X, s.Z);
            var g = GuessCall(o); if (g.Can && g.Ours == 0) return o;
        }
        return null;
    }

    /// <summary>A squad of ours with no ammunition near (no crate, depot or ship within supply.fetch): a crate humanAi.callBehind m behind it, towards the ship.</summary>
    private Told? HumanAmmoCall(int n)
    {
        var ship = _w!.Ship;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Trade != Trade.Soldiers || q.Carried || q.Enter >= 0 || WhyShort(k, out var cut) != NoAmmoNear || !cut) continue;
            var back = new Vector2(ship.X - q.X, ship.Z - q.Z); back = back.LengthSquared() > 1 ? Vector2.Normalize(back) : new Vector2(0, -1); var at = new Vector2(q.X, q.Z) + back * MathF.Max(0, _d.HumanAi.CallBehind);
            var o = CallAt(n, at.X, at.Y, at.X, at.Y); if (GuessCall(o).Can) return o;
        }
        return null;
    }

    /// <summary>A soldier squad with a free kit slot, far from any fitting hall of ours, no bug reported within humanAi.callClear m of it, and a kit in the drop it may take: a rack humanAi.callBeside m
    /// beside it.</summary>
    private Told? HumanKitCall(int n, BattleData.CallData r, float far)
    {
        if (r.Kits is null) return null; var w = _w!; var slots = Math.Max(0, _d.Kit.Slots); var clear = MathF.Max(0, _d.HumanAi.CallClear); var beside = MathF.Max(0, _d.HumanAi.CallBeside);
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Trade != Trade.Soldiers || q.Able == 0 || q.Carried || q.Enter >= 0 || BitOperationsCount(KitsOf(q) | KitsWaiting(k)) >= slots) continue;
            var takes = false; foreach (var name in r.Kits) { var kit = KitNumber(name); if (kit >= 0 && Unlocked(_d.Kits[kit].Needs) && KitMay(q, kit)) { takes = true; break; } } if (!takes) continue;
            var hall = false; foreach (var s in w.Buildings) if (s.Side == Side.Humans && s.Stands && KindOf(s).Does == Purpose.Fitting && (s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z) < far * far) { hall = true; break; } if (hall) continue;
            var near = false; for (var t = 0; t < q.ToldN && !near; t++) { var s = q.Told[t]; near = (s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z) < clear * clear; } if (near) continue;
            var side = new Vector2(MathF.Cos(q.I * 1.3f), MathF.Sin(q.I * 1.3f)) * beside; var o = CallAt(n, q.X + side.X, q.Z + side.Y, q.X + side.X, q.Z + side.Y); if (GuessCall(o).Can) return o;
        }
        return null;
    }

    private static int BitOperationsCount(int m) => System.Numerics.BitOperations.PopCount((uint)m);
}
