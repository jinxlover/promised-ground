using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.11 (v0311-spectate): more steps of the Spectate battle's script (data/spectate.json air.steps), beside the aircraft's (BattleSim.War.SpectateAir.cs): the calls to the ship in orbit (SceneOrbit: "shelling", "bombing", "supply", "weapons",
// "plug") and the bugs' special nests (SceneNestComes: "hill", "flight", "tunnel"). As there: a call is one order through the script's own door, asked first (GuessCall) and refused where a player would be; the bugs are the rules' own nests with
// the rules' own orders. What is put down is counted (SceneRoom), and no more of a kind than the step's most are there at once, so nothing heaps up however long one watches.
public sealed partial class BattleSim
{
    /// <summary>A nest of the waves with a Hill bug: Press leaves it to its work along the wall while the Hill bug lives.</summary>
    private const byte SceneHill = 5;

    // ---- The ship in orbit

    private static CallKind? SceneOrbitKind(string call) => call switch { "shelling" => CallKind.Shelling, "bombing" => CallKind.Bombing, "supply" => CallKind.Supply, "weapons" => CallKind.Weapons, "plug" => CallKind.Plug, _ => null };

    /// <summary>A call to the ship: shells and bombs over the thickest bugs ahead of the wall with none of ours near, a crate at the step's place or beside it, a plug on an open bug hole near the fortress. Done once the smoke stands; called off before that, it is tried again.</summary>
    private bool SceneOrbit(SpectateStage st, SceneAir a, SpectatePlan.AirStep t, int n)
    {
        if (a.Line[n] > 0)
        {
            for (var j = 0; j < _calls.Length; j++) if (_calls[j].On && _calls[j].Serial == a.Line[n]) { if (_calls[j].Stage == (byte)CallStage.Off) break; return _calls[j].Stage >= (byte)CallStage.Coming; }
            a.Line[n] = 0;
        }
        if (SceneOrbitKind(t.Call!) is not { } kind || SceneCall(kind) is not (var row and >= 0)) return false; var r = _d.Calls[row]; if (CallWhyNot(row, out _) != "") return false;
        switch (kind)
        {
            case CallKind.Shelling or CallKind.Bombing:
            {
                SceneCounts(st, a); a.Load = CraftLoad.Bombs; a.From = st.Mid; var many = SceneCrowds(st, a, t.From, t.To, t.Wide); var half = st.Across * (kind == CallKind.Bombing ? MathF.Max(10, r.Length) / 2 : 0); var soon = r.Delay + MathF.Max(0, Oh.Mark) + MathF.Max(0, Oh.MarkerFall);
                for (var k = 0; k < many; k++) { var at = SceneLeads(st, a.From, a.Spots[k], t.From, soon); if (Calls(new Told(OrderKind.Call, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: row))) break; } return false;
            }
            case CallKind.Supply or CallKind.Weapons:
            {
                var crate = kind == CallKind.Supply ? DropCrateKind(r.Building) : KitCrateKind(r.Building); var stand = 0; foreach (var s in _w!.Buildings) if (s.Kind == crate && !s.Ruin) stand++; if (stand >= t.Most) return true; // enough of them lie there
                for (var k = 0; k < 6; k++) { var turn = (a.Turn[n] * 5 + k) * 2.39996f; var at = FortAt(st, (a.Turn[n] % 2 == 0 ? 1 : -1) * t.Across, t.Ahead) + new Vector2(MathF.Sin(turn), MathF.Cos(turn)) * (4 + k * 2); if (Calls(new Told(OrderKind.Call, -1, at.X, at.Y, at.X, at.Y, What: row))) break; } return false;
            }
            default:
            {
                foreach (var s in _w!.Buildings) if (s.Side == Side.Bugs && KindOf(s).Does == Purpose.BugHole && IsOpenHole(s) && MathF.Abs(Vector2.Dot(new Vector2(s.X, s.Z) - st.Mid, st.Ahead)) < t.To && Calls(new Told(OrderKind.Call, -1, s.X, s.Z, s.X, s.Z, What: row))) break; return false;
            }
        }
        bool Calls(in Told o) { var g = SceneAsks(o); if (!g.Can || g.Ours > 0) return false; var was = _callSerial; if (!SceneCalls(o) || _callSerial == was) return false; a.Line[n] = _callSerial; return true; }
    }

    // ---- The bugs' special nests

    /// <summary>A step that puts a nest down, or sends a Tunnel bug to dig. True: it came.</summary>
    private bool SceneNestComes(SpectateStage st, SpectatePlan.AirStep t)
    {
        if (st.On.Ebb) return false; switch (t.Nest)
        {
            case "hill":
            {
                if (VergerKind < 0) return true; var there = 0; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && VergerOf(h) >= 0) there++; if (there >= t.Most) return false; var k = Raise(NestHill, t.Size); if (k < 0) return false;
                if (SceneJoins(st, k) is var n and >= 0) { SceneAtLine(st, n); st.Aim[n] = SceneHill; st.Ref[n] = (int)_tick; } return true;
            }
            case "flight":
            {
                if (MournerKind < 0) return true; var there = 0; foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && FlightHouse(h)) there++; if (there >= t.Most) return false; var k = Raise(NestFlight, Math.Max(1, Mo.FlightSize)); if (k < 0) return false;
                var f = _houses[k]; if ((uint)k < (uint)_hive.PlaceOf.Length) _hive.PlaceOf[k] = 0; /* its roost is at the Hive: there it takes new stones */ f.Awake = true; for (var i = f.First; i < f.First + f.Used; i++) { _b[i].Load = StoneLoad; _b[i].Many = 1; } // each has its first stone with it
                Structure? mark = null; var bd = float.MaxValue; foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && s.Stands && KindOf(s).Does is Purpose.Gun or Purpose.SkyGun && Dist(s.X, s.Z, f.X, f.Z) is var d && d < bd) { bd = d; mark = s; } var to = mark is null ? st.Mid : new Vector2(mark.X, mark.Z);
                GiveHouse(f, new Told(OrderKind.Attack, 0, to.X, to.Y)); f.Because = Why.PlanOrdered; return true;
            }
            case "tunnel": return SceneDigs(st, t);
            default: return true;
        }
        int Raise(byte kind, int size)
        {
            for (var n = 0; n < 7; n++) { var at = FortAt(st, t.Across + (n + 1) / 2 * (n % 2 == 0 ? 40 : -40), t.Ahead); if (!SceneOpen(at, 60)) continue; if (!SceneRoom(st, size)) return -1; var k = RaiseHouse(size, SeamOf(_dice.Below(64)), at.X, at.Y, -1, kind); if (k >= 0) SceneRaised(k); return k; } return -1;
        }
    }

    /// <summary>The Tunnel bug nearest to the fortress that is still in front of it digs to come up behind the wall.</summary>
    private bool SceneDigs(SpectateStage st, SpectatePlan.AirStep t)
    {
        var busy = 0; foreach (ref readonly var u in _hive.Tunnels.AsSpan()) if (u.State is not (TunnelFree or TunnelOpen)) busy++; if (busy >= t.Most) return false; var best = -1; var bd = float.MaxValue;
        for (var n = 0; n < st.Nests; n++) if (SceneNest(st, n) is { } h) for (var i = h.First; i < h.First + h.Used; i++)
        {
            ref readonly var b = ref _b[i]; if (b.Role != Role.Bier || !b.Able || b.Riding || Errand(i) != ErrandNone || BierBusy(i)) continue; var far = Vector2.Dot(new Vector2(b.X, b.Z) - st.Mid, st.Ahead); if (far < t.From || far > t.To || far >= bd) continue; bd = far; best = i;
        }
        if (best < 0) return false; var across = Math.Clamp(Vector2.Dot(new Vector2(_b[best].X, _b[best].Z) - st.Mid, st.Across), -st.Long * 0.4f, st.Long * 0.4f); var to = FortAt(st, across, -t.Back); if (!DigTunnel(best, _b[best].X, _b[best].Z, to.X, to.Y)) return false;
        foreach (ref var u in _hive.Tunnels.AsSpan()) if (u.State == TunnelGoing && u.Bier == best) { u.Under = true; u.Ordered = true; u.AimX = to.X; u.AimZ = to.Y; } return true; // beneath the wall: what its lesson lets it do, here always
    }

    /// <summary>Once a second: where a tunnel has opened, the nearest nest of the waves before the wall goes for what stands round its far end, and so through it (NestRoute). Once for each.</summary>
    private void SceneTunnels(SpectateStage st)
    {
        var all = _hive.Tunnels; if (st.Through.Length != all.Length) st.Through = new int[all.Length]; for (var k = 0; k < all.Length; k++)
        {
            ref readonly var u = ref all[k]; if (u.State != TunnelOpen) { st.Through[k] = 0; continue; } if (st.Through[k] == u.HoleA || HoleAt(u.SlotB, u.Hole) is not { } far || HoleAt(u.SlotA, u.HoleA) is not { } near) continue; st.Through[k] = u.HoleA;
            var best = -1; var bd = 250f; for (var n = 0; n < st.Nests; n++) if (SceneNest(st, n) is { Able: > 0 } h && st.Aim[n] is not (SceneOff or SceneHill) && Dist(h.X, h.Z, near.X, near.Z) is var d && d < bd) { bd = d; best = n; } if (best < 0) continue;
            st.Aim[best] = 0; st.Ref[best] = -1; var nest = _houses[st.Nest[best]]; GiveHouse(nest, new Told(OrderKind.Attack, 0, far.X, far.Z)); nest.Because = Why.PlanOrdered;
        }
    }
}
