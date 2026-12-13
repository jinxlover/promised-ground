using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.3 (orders track, playtest #9). After the night attack about 110 bugs that our side saw roamed the base for five minutes and were hardly shot at, while seven rifle squads
// stood idle 40 to 140 m away ("Holding", out of their opening range) and the labourers and Engineers were killed. Nothing sent a squad to bugs it could see in the base but not reach.
// Now, once a second: bugs inside our influence that any squad (or any eye of ours) sees, and bugs that struck one of our people a moment ago, are the base's intruders. A rifle squad of the player's standing
// idle (not told Hold, not forced, not holding fire, not in a bunker or a truck, not carrying a crate, not the AI commander's, not the squad of the man you drive) with an intruder within
// selfCare.defendReach goes for it: an attack-move to selfCare.defendNear short of it, and again while it is out of reach. Once no intruder has been near for selfCare.defendBack seconds
// it walks back to where it stood. Any order of the player's ends it (Obey). Men choose targets they can hurt (BattleSim.Men.cs Hurts).
public sealed partial class BattleSim
{
    private const int MostIntruders = 64, MostAlarms = 64;
    [Save.Made("worked out again every second")] private readonly Vector2[] _intruders = new Vector2[MostIntruders]; [Save.Made("worked out again every second")] private int _intrudersN;
    [Save.Made("bugs that struck our people in the last seconds: a moment's alarm, lost with a load")] private readonly Vector3[] _alarms = new Vector3[MostAlarms]; // X, Z, the tick
    [Save.Made("the next place in the alarm ring")] private int _alarmAt;
    /// <summary>v0.3.1 (plan 05 M-e): by intruder, the bugs seen there; by squad, the intruder it is sent to this second (-1 none) and the tick it last had bugs in front of it.</summary>
    [Save.Made("worked out again every second")] private readonly int[] _intruderN = new int[MostIntruders]; [Save.Made("worked out again every second")] private int[] _defendTo = [];
    /// <summary>v0.3.9 (v039-posts, Q6): by intruder, the one squad that goes for it: a bug outside the base that squad sees (-1: the base's, for whoever is nearest).</summary>
    [Save.Made("worked out again every second")] private readonly int[] _intruderOwn = new int[MostIntruders];
    [Save.Made("v0.3.1: a load forgets the front for a while, harmless")] private int[] _sqFrontAt = [];

    /// <summary>A bug struck one of our people here (Struck, one thread).</summary>
    private void Alarm(float x, float z) { if (_w is null) return; _alarms[_alarmAt] = new Vector3(x, z, _tick); _alarmAt = (_alarmAt + 1) % MostAlarms; }

    /// <summary>Once a second, one thread, in a war: the intruders, then each squad that may defend.</summary>
    private void DefendTick()
    {
        var sc = _d.SelfCare; if (_w is null || sc is null || sc.DefendReach <= 0) return; _intrudersN = 0;
        for (var k = 0; k < MostAlarms; k++) { var a = _alarms[k]; if (a.Z > 0 && _tick - a.Z <= sc.DefendAlarm * ISimView.TicksPerSecond) Intruder(a.X, a.Y); }
        for (var k = 0; k < Infantry && _intrudersN < MostIntruders; k++)
        {
            var q = _squads[k]; if (q.Able == 0 || q.SeenN == 0) continue;
            for (var n = 0; n < q.SeenN; n++) { var t = q.Seen[n]; if ((uint)t >= (uint)_b.Length) continue; ref var b = ref _b[t]; if (!b.Able || b.Side != Side.Bugs || !InInfluence(b.X, b.Z)) continue; Intruder(b.X, b.Z); }
        }
        foreach (ref readonly var h in _w.Sight.Bugs.AsSpan()) if (h.Able > 0 && h.Now && InInfluence(h.X, h.Z)) Intruder(h.X, h.Z); // v0.1.3 (orders review): bugs any eye of ours sees now (lights, posts), as the top bar counts them
        // v0.3.1 (plan 05 M-e): only the nearest free squads go, ceil(bugs there / selfCare.defendPer), at most selfCare.defendMost to each; never one in contact or dug in at a live front.
        if (_defendTo.Length != Infantry) _defendTo = new int[Infantry]; if (_sqFrontAt.Length != Infantry) { _sqFrontAt = new int[Infantry]; Array.Fill(_sqFrontAt, -100000); } Array.Fill(_defendTo, -1);
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Near + q.Crowd > 0) _sqFrontAt[k] = (int)_tick; }
        for (var k = 0; k < Infantry && _intrudersN < MostIntruders; k++) Sighted(_squads[k], sc); // v0.3.9 (v039-posts, Q6)
        for (var j = 0; j < _intrudersN; j++) // the base's come first in the list, so a squad the base needs goes there and not after its own bug
        {
            if (_intruderOwn[j] is var own && own >= 0) { if (_defendTo[own] < 0) _defendTo[own] = j; continue; }
            var need = Math.Clamp((int)MathF.Ceiling(_intruderN[j] / (float)Math.Max(1, sc.DefendPer)), 1, Math.Max(1, sc.DefendMost)); var p = _intruders[j];
            for (var n = 0; n < need; n++)
            {
                var best = -1; var bd = sc.DefendReach * sc.DefendReach;
                for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (_defendTo[k] >= 0 || !MayDefend(q) || !FreeToDefend(q, sc)) continue; var d = (q.X - p.X) * (q.X - p.X) + (q.Z - p.Y) * (q.Z - p.Y); if (d < bd) { bd = d; best = k; } }
                if (best < 0) break; _defendTo[best] = j;
            }
        }
        for (var k = 0; k < Infantry; k++) Defend(_squads[k], sc);
    }

    /// <summary>Plan 05 M-e: not in contact (bugs near or in its opening range), and not dug in at a front that had bugs within selfCare.defendQuiet seconds. A squad already defending the
    /// base stays free while it fights there, so it keeps after the intruders it was sent to (and doesn't walk home while they are still inside).</summary>
    private bool FreeToDefend(Squad q, BattleData.SelfCareData sc)
    {
        if (q.Defending) return true; if (q.Near + q.Crowd > 0) return false; var dug = 0; var men = 0; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able) continue; men++; if (b.InTrench || b.Where == 1) dug++; }
        return !(men > 0 && dug * 2 >= men && _tick - _sqFrontAt[q.I] < sc.DefendQuiet * ISimView.TicksPerSecond);
    }

    /// <summary>One more intruder's place, unless one already lies within 25 m.</summary>
    private void Intruder(float x, float z)
    {
        var p = new Vector2(x, z); for (var k = 0; k < _intrudersN; k++) if (Vector2.DistanceSquared(_intruders[k], p) < 25 * 25) { _intruderN[k]++; return; } if (_intrudersN < MostIntruders) { _intruderN[_intrudersN] = 1; _intruderOwn[_intrudersN] = -1; _intruders[_intrudersN++] = p; }
    }

    /// <summary>v0.3.9 (v039-posts, the owner's Q6: ignoring bugs they can see is a bug): an idle squad with nothing in its opening range goes for the nearest bug it sees outside the base. Not a flyer,
    /// not into a crowd (more than manning.seenPer bugs a man within manning.seenCrowd of it), and never further than manning.seenLeash from where it stood.</summary>
    private void Sighted(Squad q, BattleData.SelfCareData sc)
    {
        if (q.SeenN == 0 || q.Crowd > 0 || !MayDefend(q) || OnErrand(q.I) || !FreeToDefend(q, sc) || AnyAiming(q)) return; var m = _d.Manning; var at = new Vector2(q.X, q.Z); var best = -1; var bd = float.MaxValue;
        for (var n = 0; n < q.SeenN; n++) { var t = q.Seen[n]; ref readonly var s = ref _s[t]; if (!s.Alive || s.Aloft || s.Side != Side.Bugs) continue; var d = (s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z); if (d < bd && !InInfluence(s.X, s.Z)) { bd = d; best = t; } }
        if (best < 0) return; var to = new Vector2(_s[best].X, _s[best].Z); var crowd = 0; for (var n = 0; n < q.SeenN; n++) { ref readonly var s = ref _s[q.Seen[n]]; if (s.Alive && Vector2.DistanceSquared(new(s.X, s.Z), to) <= m.SeenCrowd * m.SeenCrowd) crowd++; }
        if (crowd > m.SeenPer * Standing(q)) return; var far = MathF.Sqrt(bd); var go = to - (to - at) / MathF.Max(1, far) * MathF.Min(far, DefendFrom(q, sc)); var from = q.Defending ? new Vector2(q.DefendX, q.DefendZ) : at;
        if (Vector2.Distance(go, from) > m.SeenLeash) return; _intruderN[_intrudersN] = 1; _intruderOwn[_intrudersN] = q.I; _intruders[_intrudersN++] = to;
    }

    /// <summary>How near to bugs it goes: selfCare.defendNear, or well inside its opening range.</summary>
    private float DefendFrom(Squad q, BattleData.SelfCareData sc) => MathF.Min(sc.DefendNear, OpensFrom(q) * 0.6f);

    /// <summary>Whether a squad may go to the base's defence by itself now.</summary>
    private bool MayDefend(Squad q) => !q.HoldFire /* v0.3.9 (contract): told Hold fire, even while it answers an attack */ && !q.Manning && q.ManPost < 0 /* v0.3.9 (v039-posts): it mans a defence */ && OwnWill(q);

    /// <summary>The person's own foot soldiers, not told Hold, not forced, not in or on their way to anything, with no orders waiting and nobody driving them: they may act by themselves.
    /// v0310-fix-lift: not while they wait for their Lift: they shoot from where it comes for them.</summary>
    private bool OwnWill(Squad q)
    {
        if (q.Able == 0 || q.Aide != 0 || q.Trade != Trade.Soldiers || q.Holds || q.Forced || q.Enter >= 0 || q.Carried || q.Band >= 0 && q.Band != q.I) return false;
        if (Steered(q)) return false;
        if (q.QueueN > 0 || q.Patrols || q.Follows >= 0 || LiftOfSquad(q.I) >= 0) return false; return !WaitsForLift(q);
    }

    private void Defend(Squad q, BattleData.SelfCareData sc)
    {
        if (!MayDefend(q)) { q.Defending = false; return; }
        var idle = q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack); var at = new Vector2(q.X, q.Z); var best = (uint)q.I < (uint)_defendTo.Length ? _defendTo[q.I] : -1; var bd = best >= 0 ? Vector2.DistanceSquared(_intruders[best], at) : 0; // M-e: the intruder it was given
        if (best < 0)
        {
            if (!q.Defending) return; if (q.Crowd > 0 || AnyAiming(q)) { q.DefendQuiet = 0; return; } /* v0.3.9 (v039-posts): it is fighting what it went for */ if (++q.DefendQuiet < sc.DefendBack || !idle || q.Near > 0) return; // quiet long enough: back to where they stood
            q.Defending = false; DefendOrder(q, new Told(OrderKind.Move, q.I, q.DefendX, q.DefendZ)); q.Because = Why.CalmAgain; return;
        }
        q.DefendQuiet = 0; if (!idle) return; var to = _intruders[best]; var far = MathF.Sqrt(bd); var near = DefendFrom(q, sc);
        if (far <= near + 10 || far <= OpensFrom(q) * 0.8f && AnyAiming(q)) return; // close enough, or shooting at it already
        if (!q.Defending) { q.DefendX = q.X; q.DefendZ = q.Z; }
        var dir = (to - at) / MathF.Max(1, far); var edge = _g.Half - 8; var go = Vector2.Clamp(to - dir * near, new Vector2(-edge), new Vector2(edge));
        DefendOrder(q, new Told(OrderKind.Attack, q.I, go.X, go.Y)); q.Defending = true; q.DefendQuiet = 0; q.Because = Why.BugsNear; // v039-think
        if (_tick - q.DefendSaid > 30 * ISimView.TicksPerSecond) { q.DefendSaid = _tick; Log(q.I, true, Side.Humans, Choice.CounterAttack, Why.OutOfReach, to.X, to.Y, -1); }
    }

    /// <summary>Some man of the squad has a bug in his sights.</summary>
    private bool AnyAiming(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (b.Able && b.Target >= 0) return true; } return false; }

    /// <summary>An order a squad gives itself, as the player's would be given: to the band when it heads one. v0310-fix-lift: not to those of the band who are in an aircraft, nor to those who still wait for their Lift when the head
    /// itself doesn't: what it sees is not where they are, and their lifter comes for them where they stand. So the shape is laid for those who go alone: the others are out of the band until the order is given.</summary>
    private void DefendOrder(Squad q, in Told o)
    {
        if (q.Band < 0) { GiveSquad(q, o); return; } var waits = WaitsForLift(q); Span<bool> stays = stackalloc bool[Infantry]; stays.Clear();
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m == q || m.Band != q.I || m.InCraft == 0 && (waits || !WaitsForLift(m))) continue; stays[k] = true; m.Band = -1; }
        try { GiveToBand(q, o); } finally { for (var k = 0; k < Infantry; k++) if (stays[k]) _squads[k].Band = q.I; }
    }
}
