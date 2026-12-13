using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-temper, issue 42, N8, the owner's G17): a squad in a firefight sends half round the side.
// Only a rifle squad that stands where it was sent and shoots at a few bugs that keep their distance; never one told Hold, holding its fire, dug in, in a building, on a truck or manning a
// defence, and never further than flanking.leash from where it stands or out of the area it was sent to. Thought of once every flanking.every seconds by the squad itself: two sides, two
// distances, the better cover wins. The team without the sergeant goes (never the machine gunner, his mate or the medic); the rest keep shooting. They come back when a bug gets close, when
// the order changes, when the fight is over, or after flanking.stay seconds. Numbers: tactics.json "flanking". The squad's own thread; writes only the squad and its men. Nothing is made.
public sealed partial class BattleSim
{
    /// <summary>The squad may have men out on its side now.</summary>
    private bool MayFlank(Squad q) => q.Trade == Trade.Soldiers && q.Order == Order.Hold && !q.Holds && !q.Routed && !q.Manning && q.ManPost < 0 && q.Follows < 0 && q.QueueN == 0 && !HoldsFire(q) && !FireHereOn(q) && SergeantRuns(q);

    /// <summary>From the squad's thinking, before its men are told what to do.</summary>
    private void FlankThink(Squad q, FxList fx)
    {
        var f = _d.Flanking; var every = Math.Max(1, (int)(f.Every * ISimView.TicksPerSecond)); var closest = float.MaxValue; for (var n = 0; n < q.SeenN; n++) closest = MathF.Min(closest, q.SeenAt[n]);
        if (q.FlankUntil != 0)
        {
            if (MayFlank(q) && q.Since == q.FlankSince && _tick < q.FlankUntil && q.SeenN > 0 && closest >= f.Near * 0.6f) return;
            q.FlankUntil = 0; q.FlankNext = (int)_tick + every; return;
        }
        if (_tick < q.FlankNext || f.Stay <= 0 || q.Crowd == 0 || q.SeenN == 0) return; q.FlankNext = (int)_tick + every;
        if (!MayFlank(q) || q.Able < f.Men || q.SeenN > f.Per * q.Able || closest < f.Near || q.Nerve < f.Nerve * _d.People.Nerve) return;
        var lead = SquadLead(q); if (lead < 0) return; var dug = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Where is 1 or 3) dug++; if (dug * 2 >= q.Able) return;
        var team = (byte)(TeamOf(q, _b[lead].Slot) ^ 1); var go = 0; for (var i = q.First; i < q.First + q.Count; i++) if (Flanker(q, i, team)) go++; if (go < f.Least) return;
        float bx = 0, bz = 0; var seen = 0; for (var n = 0; n < q.SeenN; n++) { ref var s = ref _s[q.Seen[n]]; if (!s.Alive || s.Aloft) continue; bx += s.X; bz += s.Z; seen++; } if (seen == 0) return;
        var here = new Vector2(q.X, q.Z); var bugs = new Vector2(bx, bz) / seen; var way = bugs - here; var far = way.Length(); if (far < f.Near || far > f.Far) return; way /= far; var across = new Vector2(way.Y, -way.X);
        var edge = _g.Half - 6; var area = IdleArea(q, out var ar); var leash = MathF.Max(0, f.Leash); var best = default(Vector2); var bs = float.MinValue;
        for (var side = -1; side <= 1; side += 2) for (var k = 0; k < 2; k++)
        {
            var off = across * (side * f.Out * (k == 0 ? 1 : 0.65f)) + way * MathF.Min(f.Ahead, far * 0.4f); var l = off.Length(); if (l > leash) off *= leash / MathF.Max(0.1f, l); var p = here + off;
            if (!Standable(p, edge) || !InArea(area, ar, p) || !WayClear(q, here, p)) continue;
            if (!_g.Clear(p.X, _g.Walk(p.X, p.Y) + 1.4f, p.Y, bugs.X, _g.Walk(bugs.X, bugs.Y) + 1, bugs.Y)) continue; // no use where they can't see them
            var score = Score(p.X, p.Y, Vector2.Normalize(bugs - p)) + (k == 0 ? 0.2f : 0); if (score > bs) { bs = score; best = p; }
        }
        if (bs == float.MinValue) return;
        q.FlankTeam = team; q.FlankX = best.X; q.FlankZ = best.Y; q.FlankSince = q.Since; q.FlankUntil = (int)_tick + Math.Max(1, (int)(f.Stay * ISimView.TicksPerSecond)); fx.Decide(q.I, true, Choice.Flank, Why.OpenSide, best.X, best.Y);
    }

    /// <summary>One who goes round with this team.</summary>
    private bool Flanker(Squad q, int i, int team)
    {
        ref var b = ref _b[i]; return b.Able && !b.Broken && TeamOf(q, b.Slot) == team && b.Role is not (Role.Leader or Role.Medic or Role.Gunner or Role.Assistant) && !b.Acting && i != q.Fetcher && i != _steerI && b.Leg == 0 && b.Carries < 0 && !IsAlone(i);
    }

    /// <summary>From Assign, for each man: he is out on the side, so that is his place now (true). His place there is chosen once: near the spot, beside the others, in the best cover round it.</summary>
    private bool OnFlank(Squad q, int i, ref Body b, ref Task t, FxList fx)
    {
        if (q.FlankUntil == 0 || !Flanker(q, i, q.FlankTeam)) { if (b.Job == BodyJob.Flanking) b.Job = BodyJob.None; return false; }
        if (_rushFor[i] != -q.FlankUntil)
        {
            _rushFor[i] = -q.FlankUntil; var n = 0; for (var o = q.First; o < i; o++) if (Flanker(q, o, q.FlankTeam)) n++; var spot = new Vector2(q.FlankX, q.FlankZ); var way = spot - new Vector2(q.X, q.Z); var l = way.Length(); way = l > 0.1f ? way / l : new Vector2(0, 1);
            var p = spot - way * (n * MathF.Max(1, _d.Flanking.Gap)); if (!Standable(p, _g.Half - 5)) p = spot; p = NearCover(q, i, p, _d.Squads.BoundCover, p) ?? p; _rushX[i] = p.X; _rushZ[i] = p.Y; fx.Decide(i, false, Choice.Flank, Why.OpenSide, p.X, p.Y);
        }
        t.X = _rushX[i]; t.Z = _rushZ[i]; t.Node = -1; t.Way = 0; t.Why = Why.OpenSide; float dx = t.X - b.X, dz = t.Z - b.Z; t.Duty = dx * dx + dz * dz > 4 ? Duty.Fast : Duty.Hold; if (b.Job == BodyJob.None) b.Job = BodyJob.Flanking; return true;
    }
}
