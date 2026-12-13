using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9, v039-orders: orders as intent, Hold fire that answers, back to the line. The contract made this file with the numbers only; the track fills its hooks (Battle/BattleSim.V039.cs) here.
public sealed partial class BattleData
{
    /// <summary>tactics.json "intent". A plain move fights bugs from Behind m behind its front and Lane m either side of its way, and runs on after ClearFor s clear. Hold fire answers an attack:
    /// Calm s of quiet before it goes quiet again; a bug within QuietRange m counts as an attack; so does one on a squad within Beside m. LostBugs bugs within LostReach m of a spot hold it;
    /// a squad waits WaitShort m short of a lost spot.</summary>
    public sealed record IntentData(float Behind = 5, float Lane = 20, float ClearFor = 3, float Calm = 10, float QuietRange = 12, int LostBugs = 3, float LostReach = 40, float WaitShort = 60, float Beside = 30);
    public IntentData Intent = new();
}

// Orders as intent (docs/v039/plan-v039-orders.md; the owner's Q4, Q12, Q13, H). A plain move fights what stands in its way and goes on. Hold fire answers an attack, on the squad or on one beside it,
// until it has been calm a while. A squad that fell back by itself remembers the player's last order and goes back to it once it is rallied and calm; its spot lost, it waits near by.
public sealed partial class BattleSim
{
    /// <summary>By squad. PushFor: the order (Squad.Since) whose way is barred, PushSeen: when it last was. Attacked: when it was last attacked itself; Provoked: when that, or an attack on a squad beside
    /// it, last freed its Hold fire. LineCalm: when it last wasn't calm after a fall back. PatrolA: the first end of the patrol it remembers.</summary>
    private int[] _pushFor = [], _pushSeen = [], _attackedAt = [], _provokedAt = [], _lineCalmAt = []; private float[] _patrolAX = [], _patrolAZ = [];

    private void IntentSize()
    {
        var n = Infantry; if (_pushFor.Length == n) return; _pushFor = Long(n); _pushSeen = Long(n); _attackedAt = Long(n); _provokedAt = Long(n); _lineCalmAt = Long(n); _patrolAX = new float[n]; _patrolAZ = new float[n];
        static int[] Long(int n) { var a = new int[n]; Array.Fill(a, -100000); return a; }
    }

    // ---- fighting through, and Hold fire's answer (the squad's own thread, every 5 ticks)

    /// <summary>It is on a plain move and bugs bar its way: it fights as it goes, until they have been gone intent.clearFor seconds.</summary>
    private bool Pushing(Squad q) => (uint)q.I < (uint)_pushFor.Length && _pushFor[q.I] == q.Since && _tick - _pushSeen[q.I] < _d.Intent.ClearFor * ISimView.TicksPerSecond;
    /// <summary>Attacked within the last intent.calm seconds: Hold fire is off for now.</summary>
    private bool Provoked(Squad q) => (uint)q.I < (uint)_provokedAt.Length && _tick - _provokedAt[q.I] < _d.Intent.Calm * ISimView.TicksPerSecond;
    /// <summary>For the card: told to hold fire, firing back now.</summary>
    private bool FiresBack(Squad q) => _w is not null && q.HoldFire && Provoked(q);

    partial void SquadIntent(Squad q)
    {
        if ((uint)q.I >= (uint)_pushFor.Length || q.Trade is not (Trade.Soldiers or Trade.Engineers)) return;
        if (q.Order == Order.Reinforce && !q.Forced && q.Enter < 0 && !q.Carried && q.Follows < 0 && !HoldsFire(q) && Barred(q)) { _pushFor[q.I] = (int)q.Since; _pushSeen[q.I] = (int)_tick; }
        var hit = _tick - q.HurtAt < ISimView.TicksPerSecond; for (var n = 0; n < q.SeenN && !hit; n++) hit = q.SeenAt[n] < _d.Intent.QuietRange && _s[q.Seen[n]].Alive; if (hit) _attackedAt[q.I] = (int)_tick;
        var quiet = q.HoldFire; if (hit) for (var i = q.First; i < q.First + q.Count && !quiet; i++) quiet = QuietOf(i) == 1; // one man told alone to hold fire answers too
        if (quiet && (hit || Provoked(q) && q.Near + q.Crowd > 0)) _provokedAt[q.I] = (int)_tick;
    }

    /// <summary>A bug it sees stands on its way (within intent.lane of the line to where it goes, from intent.behind behind it to its opening range ahead), or one of its men was just hurt by a bug.</summary>
    private bool Barred(Squad q)
    {
        var c = _d.Intent; if (_tick - q.HurtAt < c.ClearFor * ISimView.TicksPerSecond) return true; float ux = q.GoX - q.X, uz = q.GoZ - q.Z; var l = MathF.Sqrt(ux * ux + uz * uz); if (l < 1) return false; ux /= l; uz /= l; var far = MathF.Min(l, OpensFrom(q));
        for (var n = 0; n < q.SeenN; n++) { ref readonly var s = ref _s[q.Seen[n]]; if (!s.Alive || s.Aloft) continue; float dx = s.X - q.X, dz = s.Z - q.Z, on = dx * ux + dz * uz; if (on >= -c.Behind && on <= far && MathF.Abs(dx * uz - dz * ux) <= c.Lane) return true; }
        return false;
    }

    /// <summary>Once a second, one thread (the owner, H: "also neighbours"): a squad beside one under Hold fire is attacked itself: that one answers too. A squad roused only this way rouses no other.</summary>
    private void Neighbours()
    {
        var r = _d.Intent.Beside * _d.Intent.Beside; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (!q.HoldFire || q.Able == 0 || q.Trade is not (Trade.Soldiers or Trade.Engineers or Trade.Medics)) continue;
            for (var o = 0; o < Infantry; o++) { if (o == k || _tick - _attackedAt[o] >= ISimView.TicksPerSecond) continue; var m = _squads[o]; if (m.Able == 0 || (m.X - q.X) * (m.X - q.X) + (m.Z - q.Z) * (m.Z - q.Z) > r) continue; _provokedAt[k] = (int)_tick; break; }
        }
    }

    // ---- back to the line

    partial void IntentTold(Squad q, in Told o)
    {
        IntentSize(); if (o.Kind is OrderKind.Face or OrderKind.Stance or OrderKind.HoldFire or OrderKind.Post) return; q.LineState = 0; q.HasLast = false;
        var later = o.Then && OnTheMove(q); float x = later ? q.GoX : q.X, z = later ? q.GoZ : q.Z; // where it will be when this order's turn comes
        switch (o.Kind)
        {
            case OrderKind.Move or OrderKind.Attack when o.What == 2 && EnterTarget(o.X, o.Z, out _, out var truck) && truck >= 0: return; // onto a transport: that place means nothing later
            case OrderKind.Move or OrderKind.Attack or OrderKind.Follow: q.LastOrder = o with { Group = q.I, Then = false }; break;
            case OrderKind.Patrol: q.LastOrder = o with { Group = q.I, Then = false }; _patrolAX[q.I] = x; _patrolAZ[q.I] = z; break;
            case OrderKind.Entrench: q.LastOrder = o with { Group = q.I, X = x, Z = z, Then = false }; break;
            case OrderKind.Stop: q.LastOrder = new Told(OrderKind.Move, q.I, q.X, q.Z); break;
            default: return; // Hold never falls back by itself, Back is the player's own, and other work ends the memory
        }
        q.HasLast = true;
    }

    partial void FellBackAlone(Squad q)
    {
        IntentSize(); if (q.Aide != 0 || !q.HasLast) return; SetLine(q, 1); _lineCalmAt[q.I] = (int)_tick;
    }

    /// <summary>A team of Engineers has a job now (building, mending, a vehicle, a hole), given or taken: the order it remembered is over, so after falling back it goes back to its work, never to an
    /// old move. An order that waits behind the job (Shift) is the later one, and stays. A band led by Engineers forgets with it; <see cref="BackToLine"/> ends the state within the second.</summary>
    private void JobTaken(Squad q)
    {
        for (var n = 0; n < q.QueueN; n++) if (q.Queue[n].Kind != OrderKind.Face && Walks(q.Queue[n].Kind)) return;
        q.HasLast = false; if (q.Band >= 0 && _squads[q.Band].Trade == Trade.Engineers) _squads[q.Band].HasLast = false;
    }

    partial void MenMerged(Squad from, Squad into) { from.HasLast = false; from.LineState = 0; }

    /// <summary>The state of the squad, or of every member of its band (so it lasts when another becomes the head).</summary>
    private void SetLine(Squad q, byte state) { if (q.Band < 0) { LineOf(q, state); return; } for (var k = 0; k < Infantry; k++) if (_squads[k].Band == q.Band) LineOf(_squads[k], state); }
    private static void LineOf(Squad q, byte state) { q.LineState = state; if (state == 2) q.Because = Why.SpotLost; else if (state == 3) q.Because = Why.CalmAgain; } // v039-think: why
    private void TellLine(Squad q, in Told o) => DefendOrder(q, o); // v0310-fix-lift: its own order too: not for those of the band who wait for a Lift or fly

    partial void BackToLine()
    {
        IntentSize(); Neighbours();
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.HasLast && q.Carried) q.HasLast = false; /* carried off: its old place means nothing */ if (q.LineState == 0 || q.Band >= 0 && q.Band != k) continue;
            if (BandAble(q) == 0 || q.Aide != 0 || !q.HasLast) { SetLine(q, 0); continue; }
            if (q.LineState == 3) { if (q.Patrols || q.QueueN == 0 && !OnTheMove(q)) SetLine(q, 0); continue; }
            if (!Rallied(q)) continue; var o = q.LastOrder; if (o.Kind == OrderKind.Follow && (o.What < Infantry ? (uint)o.What >= (uint)Infantry || Standing(_squads[o.What]) == 0 : !Walking(o.What))) { q.HasLast = false; SetLine(q, 0); continue; } // nobody left to go with
            var spot = SpotOf(q, o); if (SpotLost(q, o, spot)) { WaitNear(q, spot); continue; }
            SetLine(q, 3); // first: a place it manned is manned again (posts' MountAt asks for this)
            if (o.Kind == OrderKind.Patrol) { TellLine(q, new Told(OrderKind.Move, k, spot.X, spot.Y, Shape: o.Shape)); TellLine(q, o with { Group = k, Then = true }); }
            else if (o.Kind == OrderKind.Entrench) { TellLine(q, new Told(OrderKind.Move, k, spot.X, spot.Y, Shape: q.Shape)); TellLine(q, o with { Group = k, Then = true }); }
            else TellLine(q, o with { Group = k });
        }
    }

    /// <summary>Where it has landed, nobody running, nerve back, no bugs for intent.calm seconds, rested, its runner home. A band: every member.</summary>
    private bool Rallied(Squad q)
    {
        var ready = true; for (var k = 0; k < Infantry; k++)
        {
            var m = _squads[k]; if (m != q && (q.Band < 0 || m.Band != q.Band) || Standing(m) == 0) continue;
            if (m.Near + m.Inside + m.Crowd > 0) { _lineCalmAt[q.I] = (int)_tick; return false; }
            if (m.RoutLeg != 0 || m.Routed && m.Forced || m.Manning || m.Order != Order.Hold && m.Order != Order.Reserve || m.Fetcher >= 0 || m.Able == 0 || m.Nerve < _d.People.Shaken) { ready = false; continue; }
            float fx = float.NaN, fz = float.NaN; FireHereAt(m, ref fx, ref fz); if (float.IsFinite(fx)) { ready = false; continue; }
            for (var i = m.First; i < m.First + m.Count && ready; i++) ready = !(_b[i].Able && _b[i].Broken);
        }
        return ready && _tick - _lineCalmAt[q.I] >= _d.Intent.Calm * ISimView.TicksPerSecond && _tick - _fellAt[q.I] >= (_d.SelfCare?.Rest ?? 0) * ISimView.TicksPerSecond;
    }

    /// <summary>The place an order is about: the middle of a drawn line, a patrol's first end, whoever it follows.</summary>
    private Vector2 SpotOf(Squad q, in Told o)
    {
        if (o.Kind == OrderKind.Patrol) return new(_patrolAX[q.I], _patrolAZ[q.I]); if (o.Kind == OrderKind.Follow) return o.What < Infantry ? new(_squads[o.What].X, _squads[o.What].Z) : new(q.X, q.Z);
        return o.What == 1 && o.Shape != Formation.Ring ? new((o.X + o.ToX) / 2, (o.Z + o.ToZ) / 2) : new(o.X, o.Z);
    }

    /// <summary>Bugs our side sees now hold the place (intent.lostBugs within intent.lostReach), or the building it was sent into can't be entered.</summary>
    private bool SpotLost(Squad q, in Told o, Vector2 at)
    {
        var c = _d.Intent; var n = 0; foreach (ref readonly var h in _w!.Sight.Bugs.AsSpan()) if (h.Able > 0 && h.Now && (h.X - at.X) * (h.X - at.X) + (h.Z - at.Y) * (h.Z - at.Y) <= c.LostReach * c.LostReach) n += h.Able; if (n >= c.LostBugs) return true;
        return o.What == 2 && o.Kind is OrderKind.Move or OrderKind.Attack && !CanEnter(q.I, o.X, o.Z).Can;
    }

    /// <summary>To intent.waitShort short of the lost place, on its own side of it; nearer already, it stays. It looks again each second.</summary>
    private void WaitNear(Squad q, Vector2 at)
    {
        if (q.LineState == 2) return; SetLine(q, 2); var off = new Vector2(q.X, q.Z) - at; var l = off.Length(); if (l <= _d.Intent.WaitShort + 1) return; var p = at + off / l * _d.Intent.WaitShort; TellLine(q, new Told(OrderKind.Move, q.I, p.X, p.Y, Shape: q.Shape));
    }

    partial void IntentWord(Squad q, ref string? word) { if (Pushing(q) && q.Order == Order.Reinforce) word = "Fighting through"; else if (q.LineState == 2) word = "Waiting near"; else if (q.LineState == 3) word = "Back to the line"; }
}
