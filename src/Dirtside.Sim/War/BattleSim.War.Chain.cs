using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9, v039-chain: the chain of command, joining up and the rout. The contract made this file with the numbers only; the track fills its hooks (Battle/BattleSim.V039.cs) here.
public sealed partial class BattleData
{
    /// <summary>tactics.json "chain". MergeReach: m within which a squad with no sergeant joins one. RoutShare: no sergeant and this share of men or fewer left is a rout; RoutReach: m to a steady
    /// sergeant they run to. SteadyNerve: a steady squad keeps more than this share of its nerve. ActingSteady: how much a stand-in steadies the men (1: as a sergeant). Yard: m from the
    /// hospital at which routed men have reached it.</summary>
    public sealed record ChainData(float MergeReach = 150, float RoutShare = 0.3f, float RoutReach = 250, float SteadyNerve = 0.5f, float ActingSteady = 0.5f, float Yard = 30);
    public ChainData Chain = new();
}

// The chain (docs/v039/plan-v039-chain.md). The player, then the sergeant, then the men. A squad whose sergeant is dead joins a group that has one near by; none near, its most senior man stands in
// (Body.Acting) with a shakier hand, and it keeps looking. No sergeant and few men left: they rout, to a steady sergeant in reach, else to the hospital (else the ship), heal in its yard, and join
// the nearest sergeant or wait there as a reserve. All of it is decided here once a second on one thread; the squads' own threads only read what this wrote.
public sealed partial class BattleSim
{
    /// <summary>By group (a band's head, or the squad alone): able men, their nerve added up, real sergeants. By squad: its own real sergeant (-1 none), and whether the man who steadies it is a stand-in.</summary>
    private int[] _chMen = [], _chLedN = [], _chLead = []; private float[] _chNerve = []; private bool[] _chActs = [];
    private const int AideHeld = int.MaxValue;

    private void ChainSize() { var n = Infantry; if (_chMen.Length == n) return; _chMen = new int[n]; _chLedN = new int[n]; _chLead = new int[n]; Array.Fill(_chLead, -1); _chNerve = new float[n]; _chActs = new bool[n]; }

    private static int HeadOf(Squad q) => q.Band >= 0 ? q.Band : q.I;
    /// <summary>The squad's real sergeant, up and steady, or -1 (a stand-in isn't one). One thread only: it reads the squad's men.</summary>
    private int RealLead(Squad q) { var l = SquadLead(q); return l >= 0 && !_b[l].Acting ? l : -1; }
    /// <summary>The group this squad is in has a real sergeant (as of the last second). Any thread.</summary>
    private bool GroupLed(Squad q) => HeadOf(q) is var h && (uint)h < (uint)_chLedN.Length && _chLedN[h] > 0;
    /// <summary>Its own sergeant lives and is on his feet, though he may be running: nobody takes his place in another group for that.</summary>
    private bool SergeantLives(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Role == Role.Leader && !_b[i].Acting) return true; return false; }
    private bool SteeredGroup(Squad q) => _steerI >= 0 && (uint)_steerGroup < (uint)Infantry && HeadOf(_squads[_steerGroup]) == HeadOf(q);
    /// <summary>A squad of soldiers on foot that the chain may move: not riding, not inside, not the steered man's, not on the computer player's errand, not waiting for its Lift.</summary>
    private bool ChainMay(Squad q) => q.Trade == Trade.Soldiers && !q.Carried && !WaitsForLift(q) /* v0310-fix-lift */ && q.Enter < 0 && !(_steerI >= 0 && q.I == _steerGroup) && !OnErrand(q.I) && Standing(q) > 0;
    /// <summary>A squad others may join now.</summary>
    private bool ChainTakes(Squad q) => ChainMay(q) && !q.Forced && q.RoutLeg is not (1 or 2) && !SteeredGroup(q);
    private static bool OnTheMove(Squad q) => q.Order is Order.Reinforce or Order.Counter or Order.FallBack;
    /// <summary>The middle of its men on their feet, the running ones too (Squad.X leaves those out).</summary>
    private (float X, float Z) MidOf(Squad q) { float x = 0, z = 0; var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able) { x += _b[i].X; z += _b[i].Z; n++; } return n == 0 ? (q.X, q.Z) : (x / n, z / n); }
    /// <summary>The same of those who follow the squad's order: men told alone stay where the player sent them. Men: how many follow it (0: all were told alone).</summary>
    private (float X, float Z, int Men) MidOfGoing(Squad q) { float x = 0, z = 0; var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !IsAlone(i)) { x += _b[i].X; z += _b[i].Z; n++; } return n == 0 ? (q.X, q.Z, 0) : (x / n, z / n, n); }

    partial void StepChain()
    {
        ChainSize(); Array.Clear(_chMen); Array.Clear(_chLedN); Array.Clear(_chNerve); Array.Fill(_chLead, -1); Array.Clear(_chActs); var c = _d.Chain; var held = _w!.Aide.BackUntil;
        // Who leads, and what each group is worth.
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; var men = Standing(q);
            if ((uint)k < (uint)held.Length && held[k] == AideHeld && (men == 0 || !(q.Routed && (q.RoutLeg is 1 or 2 || q.Forced)))) held[k] = 0; // the rout is over (or they are): the commander may have it again
            if (men == 0) continue; if (q.Split && q.Band >= 0) q.Split = false; // the player joined it again (J)
            var l = SquadLead(q); if (l >= 0 && _b[l].Acting) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !_b[i].Broken && _b[i].Role == Role.Leader && !_b[i].Acting) { SetLead(q, i); l = i; break; } } // the sergeant is back: the stand-in steps down
            if (l >= 0 && _b[l].Acting) l = -1; _chLead[k] = l; var h = HeadOf(q); _chMen[h] += men; _chNerve[h] += q.Nerve * men; if (l >= 0) _chLedN[h]++;
        }
        for (var k = 0; k < Infantry; k++) ChiefFor(_squads[k]);
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (!ChainMay(q)) continue;
            if (_chLedN[HeadOf(q)] > 0) { if (q.Routed && !q.Forced) { q.Routed = false; q.RoutLeg = 0; } continue; } // led
            if (q.RoutLeg == 1) { RunHome(q, c); continue; }
            if (q.RoutLeg == 2) { HealInYard(q); continue; }
            if (q.RoutLeg == 3 && OnTheMove(q)) q.RoutLeg = 0; // sent somewhere: no reserve any more
            if (SergeantLives(q)) continue;
            if (!q.Routed && Standing(q) <= c.RoutShare * HadMen(q))
            {
                var (mx, mz) = MidOf(q); if (NearestLed(q, c.RoutReach, true, out var to, out var man)) { q.Routed = true; JoinUp(q, to, true, _b[man].X, _b[man].Z); } else if (!ToYard(q, null, true)) { q.Routed = true; continue; }
                Log(k, true, Side.Humans, Choice.Withdraw, Why.ManyDown, mx, mz, -1); continue;
            }
            if (q.Split || !NearestLed(q, c.MergeReach, false, out var head, out _)) continue; JoinGroup(q, head); Log(k, true, Side.Humans, Choice.Regroup, Why.LeaderDown, q.X, q.Z, head);
        }
    }

    /// <summary>Who steadies this squad: its own sergeant, else the nearest sergeant of its group, else its stand-in, else nobody. Crews, Engineers: whoever leads them, as before.</summary>
    private void ChiefFor(Squad q)
    {
        q.Chief = _chLead[q.I]; if (q.Chief >= 0 || Standing(q) == 0) return; var h = HeadOf(q);
        if (_chLedN[h] > 0) { var (x, z) = MidOf(q); var bd = float.MaxValue; for (var o = 0; o < Infantry; o++) { var l = _chLead[o]; if (l < 0 || HeadOf(_squads[o]) != h) continue; float dx = _b[l].X - x, dz = _b[l].Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; q.Chief = l; } } if (q.Chief >= 0) return; }
        q.Chief = SquadLead(q); if (q.Chief < 0 && q.Trade != Trade.Soldiers) q.Chief = q.Leader; _chActs[q.I] = q.Chief >= 0 && _b[q.Chief].Acting;
    }

    /// <summary>The nearest real sergeant within reach whose group takes this squad's whole group in: the same hand (the player's, or the same job under the commander), room up to squads.most.
    /// Steady: only a group that keeps more than chain.steadyNerve of its nerve.</summary>
    private bool NearestLed(Squad q, float reach, bool steady, out int head, out int man)
    {
        head = man = -1; var own = HeadOf(q); var men = _chMen[own]; var (x, z) = MidOf(q); var bd = reach * reach;
        for (var o = 0; o < Infantry; o++)
        {
            var l = _chLead[o]; if (l < 0) continue; float dx = _b[l].X - x, dz = _b[l].Z - z, d = dx * dx + dz * dz; if (d >= bd) continue;
            var r = _squads[o]; var h = HeadOf(r); if (h == own || _chMen[h] + men > MostInSquad) continue; var g = _squads[h]; if (r.Aide != q.Aide || g.Aide != q.Aide || !ChainTakes(r) || h != o && !ChainTakes(g)) continue;
            if (steady && _chNerve[h] <= _d.Chain.SteadyNerve * _d.People.Nerve * _chMen[h]) continue; bd = d; head = h; man = l;
        }
        return head >= 0;
    }

    /// <summary>They join, and walk to where that group fights.</summary>
    private void JoinGroup(Squad q, int head)
    {
        var g = _squads[head]; var area = (uint)head < (uint)_sgAreaX.Length && float.IsFinite(_sgAreaX[head]) && float.IsFinite(_sgAreaZ[head]); var (x, z) = area ? (_sgAreaX[head], _sgAreaZ[head]) : MidOf(g); JoinUp(q, head, false, x, z);
    }

    /// <summary>The squad's whole group joins another and goes to (x, z); forced: running, nothing stops them. Stand-ins step down, remembered orders are gone.</summary>
    private void JoinUp(Squad q, int head, bool forced, float x, float z)
    {
        var was = q.Band; var own = HeadOf(q); _chMen[head] += _chMen[own]; _chNerve[head] += _chNerve[own]; _chMen[own] = 0; _chNerve[own] = 0;
        for (var k = 0; k < Infantry; k++)
        {
            var m = _squads[k]; if (was >= 0 ? m.Band != was : m != q) continue;
            m.Band = head; if (m.Lead >= 0 && m.Lead < _b.Length && _b[m.Lead].Acting) m.Lead = -1; m.HasLast = false; m.LineState = 0; m.ToldBy = 0; m.Because = Why.LeaderDown; /* v039-think */ if (m.RoutLeg != 0) { m.RoutLeg = 0; m.Holds = false; } /* the yard's Hold is over */ if (ChainMay(m)) { if (forced && m == q) Rejoin(m, false); /* they all run, a man told alone too */ WalkTo(m, x, z, forced && m == q); }
        }
        _squads[head].Band = head; if (!forced) return; q.RallyX = x; q.RallyZ = z; q.RallyClear = false; if (q.Aide != 0) AideBack(q.I, AideHeld); // the men who run go to him too (Rallies leaves it)
    }

    /// <summary>To a place beside (x, z), on their own side of it, so two squads don't stand on one spot. Already there and not on the way elsewhere: they stay.</summary>
    private void WalkTo(Squad q, float x, float z, bool forced)
    {
        var (mx, mz) = MidOf(q); float dx = mx - x, dz = mz - z; var l = MathF.Sqrt(dx * dx + dz * dz); if (!forced && l < 20 && !OnTheMove(q)) return; if (l > 1) { var by = MathF.Min(12, l) / l; x += dx * by; z += dz * by; }
        Go(q, x, z, forced);
    }
    /// <summary>As the player's Move, without the player's door.</summary>
    private void Go(Squad q, float x, float z, bool forced) { var edge = _g.Half - 6; x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge); GiveHands(q, new Told(OrderKind.Move, q.I, x, z, Force: forced), x, z); }

    // ---- the rout

    /// <summary>The squad leaves its group for the yard of this hospital (null: the nearest standing one; none: the ship's meeting point). False: there is neither.</summary>
    private bool ToYard(Squad q, Structure? at, bool forced)
    {
        ChainSize(); var w = _w!; var (mx, mz) = MidOf(q); if (at is null) { var bd = float.MaxValue; for (var k = 0; k < w.Buildings.Count; k++) { var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Hospital) continue; float dx = s.X - mx, dz = s.Z - mz, d = dx * dx + dz * dz; if (d < bd) { bd = d; at = s; } } }
        float x, z; if (at is not null) { var (dx, dz) = DoorOf(at); float ux = -MathF.Sin(at.Yaw), uz = -MathF.Cos(at.Yaw), off = MathF.Max(0, _d.Chain.Yard / 2); while (off > 1 && _g.Stuck(dx + ux * off, dz + uz * off)) off /= 2; x = dx + ux * off; z = dz + uz * off; } else if (w.Ship is { } ship) { x = ship.RallyX; z = ship.RallyZ; } else return false;
        var edge = _g.Half - 6; x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge); if (q.Band >= 0) { var men = Standing(q); _chMen[q.Band] -= men; _chNerve[q.Band] -= q.Nerve * men; LeaveBand(q); } if (HeadOf(q) == q.I) { _chMen[q.I] = Standing(q); _chNerve[q.I] = q.Nerve * _chMen[q.I]; }
        q.Routed = true; q.HasLast = false; q.LineState = 0; q.RoutTo = at?.Number ?? -1; q.RoutX = x; q.RoutZ = z; q.X = mx; q.Z = mz; Rejoin(q, false); /* a man told alone goes with them */ Go(q, x, z, forced); q.RoutLeg = 1; q.ToldBy = 0; q.Because = Why.Routed; /* v039-think */ q.RallyX = x; q.RallyZ = z; q.RallyClear = false; if (q.Aide != 0) AideBack(q.I, AideHeld); return true;
    }

    /// <summary>Leg 1, running there. The hospital fell: another, or the ship. There: they hold and are seen to. Stopped short (no way on): sent again every ten seconds.
    /// Every man left told alone by the player: his word ends the run, as an order to the whole squad does (ChainTold). They do as told, and a sergeant near by takes them in.</summary>
    private void RunHome(Squad q, BattleData.ChainData c)
    {
        var (x, z, men) = MidOfGoing(q); if (men == 0) { q.RoutLeg = 0; q.Forced = false; q.RallyX = q.RallyZ = float.NaN; q.RallyClear = false; q.Because = Why.Ordered; return; }
        if (q.RoutTo >= 0 && Find(q.RoutTo) is not { Stands: true }) { ToYard(q, null, true); return; }
        float dx = q.RoutX - x, dz = q.RoutZ - z;
        if (dx * dx + dz * dz <= c.Yard * c.Yard) { q.X = x; q.Z = z; GiveHands(q, new Told(OrderKind.Hold, q.I, x, z), x, z); q.Forced = false; q.RoutLeg = 2; q.Because = Why.Healing; return; }
        if (!OnTheMove(q) && (_tick / ISimView.TicksPerSecond + q.I) % 10 == 0) Go(q, q.RoutX, q.RoutZ, true);
    }

    /// <summary>Leg 2, in the yard: no bed, but each man mends at a bed's pace. All whole: the nearest sergeant with room, wherever he is; none: a reserve that waits for orders.</summary>
    private void HealInYard(Squad q)
    {
        var whole = true; var heal = MathF.Max(1, _d.Medics.Heal); for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Hp >= b.Full) continue; b.Hp = MathF.Min(b.Full, b.Hp + b.Full / heal); whole &= b.Hp >= b.Full; }
        if (!whole) return; if (q.Split || !NearestLed(q, 1e6f, false, out var head, out _)) { q.RoutLeg = 3; q.Because = Why.NoSergeant; return; } JoinGroup(q, head); Log(q.I, true, Side.Humans, Choice.Regroup, Why.LeaderDown, q.X, q.Z, head);
    }

    /// <summary>The last soldier of his squad on his feet comes out of hospital: back to his group when a sergeant leads it, else he forms up in the yard (then the nearest sergeant, or a reserve).</summary>
    private void FormUp(Squad q, Structure s)
    {
        ChainSize(); if (q.Band >= 0 && GroupLed(q)) { var (x, z) = MidOf(_squads[q.Band] is var g && Standing(g) > 0 && g != q ? g : q); if (g != q) { WalkTo(q, x, z, false); return; } } ToYard(q, s.Stands && KindOf(s).Does == Purpose.Hospital ? s : null, false);
    }

    // ---- the hooks of an order and of the card

    partial void ChainTold(Squad q, in Told o)
    {
        if (!q.Routed && q.RoutLeg == 0 || o.Kind is OrderKind.HoldFire or OrderKind.Stance or OrderKind.Post) return; q.RoutLeg = 0; q.RallyX = q.RallyZ = float.NaN; q.RallyClear = false; if (GroupLed(q)) q.Routed = false; // the player's word ends the run; it doesn't rout again until it has had a sergeant
    }

    partial void ChainWord(Squad q, ref string? word)
    {
        if (q.RoutLeg == 2) word = "Healing"; else if (q.RoutLeg == 3) word = "In reserve"; else if (q.RoutLeg == 1 || q.Routed && q.Forced && q.Band >= 0) word = "Routed";
    }
}
