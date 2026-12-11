using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.5 (v035-orders, C12; E:/Dirtside-data/v035-prep/plan-v035-orders.md section 3; GAME_BIBLE 8.51): Plug, a call from orbit. Pointed out as every call; after the marker and the row's
// delay one bore charge (munition OrbitPlug = 21, Battle/BattleSim.V035.cs; its model round_orbit_plug) falls on the spot, drives into the ground and goes off deep:
// - every bug hole of the Hive whose mouth lies within the row's radius is blown in (Wreck, as explosives do: BlownIn's crater; a pair through it is cut by the tunnels' own step, those
//   inside crushed by tunnel.crushed; a Tunnel bug heaving under it falls in with it);
// - a Tunnel bug digging under the circle is buried (tunnel.crushed: it dies there; else it turns back);
// - a Lych lying in wait or going under ground beneath the circle dies under (DiesUnder);
// - a small blast at the spot with the row's kg, damage, pen and its own crater, and the ground heaves; no fire, no burnt ground. Nothing else: it is not a shell.
// The ship's computer player calls it on a bug hole its side knows within humanAi.plugNear of one of its buildings, none of ours in the danger, nearest the ship first (HumanPlugCall).
// One thread (CallLands from the flying rounds' step; HumanCalls at its think). Nothing allocated per tick.
public sealed partial class BattleSim
{
    /// <summary>The bore charge lands (CallLands took it): the blast, then what lies under the circle falls in.</summary>
    private void PlugLands(in Flying f, float at)
    {
        if (_w is not { } w) return; var row = CallRowOf(CallKind.Plug); var r = MathF.Max(0.5f, row?.Radius ?? 8); var by = (uint)f.By < (uint)FirstBug ? f.By : 0;
        Blast(f.X, f.Z, 0.1f, OrbitPlug, by, -1, at, f.At);
        _h.Add(new Happening(HappeningKind.Heave, at, -1, -1, 0, f.X, f.Z, 0, Vector3.UnitY, r)); // the ground heaves over the deep burst
        var list = w.Buildings; var holes = 0;
        for (var k = 0; k < list.Count; k++) { var s = list[k]; if (s.Side != Side.Bugs || s.Ruin || KindOf(s).Does != Purpose.BugHole || FromHole(s, f.X, f.Z) > r) continue; Wreck(s); holes++; }
        var m = _hive; var td = Td;
        for (var k = 0; k < m.Tunnels.Length; k++)
        {
            ref var t = ref m.Tunnels[k]; if (t.State != TunnelDigging || (t.X - f.X) * (t.X - f.X) + (t.Z - f.Z) * (t.Z - f.Z) > r * r) continue;
            if (BierLives(t) && _dice.Chance(Math.Clamp(td.Crushed, 0, 1)))
            {
                ref var b = ref _b[t.Bier]; _errand[t.Bier] = ErrandNone; b.X = t.X; b.Z = t.Z; Tally.ByBlast++; Kill(t.Bier, default, 0, 0); b.Gone = true; Undead(t.Bier); m.BreachLost++;
                Think("A charge from the sky brought its tunnel down on the Tunnel bug", t.X, t.Z); t = default; continue;
            }
            BackUp(ref t, "a charge from the sky brought its tunnel down");
        }
        for (var k = 0; k < m.Lychs.Length; k++)
        {
            ref var e = ref m.Lychs[k]; if (e.State is not (Lych.Waiting or Lych.Under) || !LychLives(e)) continue;
            float lx = e.State == Lych.Waiting ? e.X : e.HeadX, lz = e.State == Lych.Waiting ? e.Z : e.HeadZ; if ((lx - f.X) * (lx - f.X) + (lz - f.Z) * (lz - f.Z) > r * r) continue;
            Tally.ByBlast++; DiesUnder(ref e, ref _b[e.Body], "A charge from the sky buried the Lych under it");
        }
        if (holes > 0) Log(_b[by].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, f.X, f.Z, holes);
    }

    /// <summary>HumanCalls' Plug: a bug hole our side knows (where it saw it) within humanAi.plugNear of one of our buildings, the call able to land there with none of ours in its danger;
    /// nearest the ship first (at most four asked: each ask walks every body).</summary>
    partial void HumanPlugCall(int n, ref Told? o)
    {
        if (_w is not { } w) return; var near = MathF.Max(0, _d.HumanAi.PlugNear); if (near <= 0) return; var ship = w.Ship; var list = w.Buildings;
        if (CallRow(n) is not { } row || !HumanAfford(CallPrice(row))) return; // v0.3.5 review: never the iron or coal its own outlines are owed (shipai's HumanAfford)
        Span<int> tried = stackalloc int[4]; var triedN = 0;
        while (triedN < tried.Length)
        {
            var best = -1; var bd = float.MaxValue;
            for (var k = 0; k < list.Count; k++)
            {
                var s = list[k]; if (!KnownBugWork(s) || KindOf(s).Does != Purpose.BugHole || tried[..triedN].Contains(k)) continue; var d = (s.SeenX - ship.X) * (s.SeenX - ship.X) + (s.SeenZ - ship.Z) * (s.SeenZ - ship.Z);
                if (d >= bd || !OursWithin(s.SeenX, s.SeenZ, near)) continue; bd = d; best = k;
            }
            if (best < 0) return; tried[triedN++] = best; var h = list[best]; var call = CallAt(n, h.SeenX, h.SeenZ, h.SeenX, h.SeenZ);
            var g = GuessCall(call); if (g.Can && g.Ours == 0) { o = call; return; }
        }
    }

    /// <summary>A building of ours (not a ruin) within reach of the spot.</summary>
    private bool OursWithin(float x, float z, float reach)
    {
        var r2 = reach * reach; foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && !s.Ruin && (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= r2) return true; return false;
    }
}
