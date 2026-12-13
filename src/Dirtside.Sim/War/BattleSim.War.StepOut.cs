using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-fix-sites): nobody is walled in when a building's block stands up round him (BattleSim.War.cs Rise, as soon as work on an outline begins, and Finish). A body may always walk out of
// a block and never in (Move), so it is enough to move the places people keep: a squad's posts, a man's own cover spot (given up), a lone man's spot, an idle labourer's, a resting bug's, each straight out through the nearer wall.
// Everybody walks there on his own feet. A man who lies wounded inside can't walk: those who come for him may step in (LetIn), and so may Engineers who come to a vehicle that can't drive out, and the crew of a
// packed gun.
public sealed partial class BattleSim
{
    /// <summary>Metres out from the wall: a man's place (as the builders' ring, Spot), a labourer's (he stops 4 m short, IdleWait), a bug's (it stops 1.6 m short, Gathers).</summary>
    private const float OutMan = 1.5f, OutHand = 5.5f, OutBug = 2.2f;

    /// <summary>The block of s stands now: whoever keeps a place inside it gets one outside. One thread, when a block goes up, never each tick.</summary>
    private void StepOut(Structure s)
    {
        if (_tick == 0) return; // the war is being laid out: nobody stands anywhere yet
        var d = KindOf(s); var own = s.Slot + 1; var near = d.HalfWide + d.HalfDeep + 1; near *= near;
        bool In(float x, float z) => (x - s.X) * (x - s.X) + (z - s.Z) * (z - s.Z) < near && _g.OwnerAt(x, z) == own;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Spare && q.Used == 0 || q.Enter >= 0 || q.Truck >= 0) continue; var moved = false; // inside a building, or riding: their posts are not where they stand
            for (var m = 0; m < q.Count; m++)
            {
                var i = q.First + m; ref var t = ref _task[i]; var went = false;
                if (In(q.PostX[m], q.PostZ[m]) && OutBeside(s, q.PostX[m], q.PostZ[m], OutMan, OpenGap(q), q, i, out var to))
                {
                    q.PostX[m] = to.X; q.PostZ[m] = to.Y; q.PostNode[m] = -1; moved = true; if (!IsAlone(i)) { went = true; Moved(i, ref t, In(t.X, t.Z), to); }
                }
                // His own cover or dry spot (BattleSim.SelfCare.cs CareSpot) goes before his post and lasts until a new order: inside the block, or kept for a place that was moved, he gives it up and walks to his place.
                if ((uint)i < (uint)_careKind.Length && _careKind[i] != CareNone && (went || In(_careX[i], _careZ[i]))) { _careKind[i] = CareNone; moved = true; if ((uint)i < (uint)_walk.Length) _walk[i].Last = 0; }
                if (!IsAlone(i)) continue; ref var a = ref _alone[i];
                if (In(a.X, a.Z) && OutBeside(s, a.X, a.Z, OutMan, OpenGap(q), null, i, out to)) { a.X = to.X; a.Z = to.Y; a.Node = -1; Moved(i, ref t, In(t.X, t.Z), to); if ((uint)i < (uint)_careKind.Length) _careKind[i] = CareNone; }
                if (a.Patrol && In(a.FromX, a.FromZ) && OutBeside(s, a.FromX, a.FromZ, OutMan, OpenGap(q), null, i, out to)) { a.FromX = to.X; a.FromZ = to.Y; }
            }
            if (moved) PostsFresh(q);
        }
        var h = _haul; var hands = Math.Min(WorkerSlots, Math.Min(h.WorksAt.Length, h.TieHow.Length));
        for (var u = 0; u < hands; u++)
        {
            var i = FirstWorker + u; ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Hand || b.Within >= 0) continue;
            if (h.TieHow[u] == TieStand) { if (In(h.TieX[u], h.TieZ[u]) && OutBeside(s, h.TieX[u], h.TieZ[u], OutMan, 1, null, i, out var at)) { h.TieX[u] = at.X; h.TieZ[u] = at.Y; if (!HandFleeing(u)) Toward(i, at.X, at.Y); } continue; } // sent there by hand: beside it now
            if (_task[i].Duty is not (Duty.Rest or Duty.Hold) || h.WorksAt[u] >= 0 || HandCarries(u) || _handDigs[u] != -1 || !In(b.X, b.Z)) continue; // one with a job walks out to it
            if (OutBeside(s, b.X, b.Z, OutHand, 1, null, i, out var to)) _task[i] = new Task { Duty = Duty.Leave, X = to.X, Z = to.Y, Node = -1, Other = s.Number };
        }
        for (var i = FirstBug; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Gone || b.Within >= 0 || b.Riding || b.Where != 0 || Flies(i) || _task[i].Duty is not (Duty.Rest or Duty.Mass) || !In(_task[i].X, _task[i].Z) && !In(b.X, b.Z)) continue;
            // Its place in its nest's ranks is what its resting place is made from each time (BattleSim.Houses.cs Ask), so that moves by as much as the way out.
            ref var t = ref _task[i]; var lies = In(t.X, t.Z); if (!lies && (t.X - b.X) * (t.X - b.X) + (t.Z - b.Z) * (t.Z - b.Z) > 16) continue; /* it is on its way out already */ float x = lies ? t.X : b.X, z = lies ? t.Z : b.Z; if (!OutBeside(s, x, z, OutBug + _d.Kinds[b.Kind].Radius, 0, null, i, out var to)) continue;
            var o = _houses[b.Group]; var e = Facing(o); float fx = e.X - o.GoX, fz = e.Z - o.GoZ, l = MathF.Max(1, MathF.Sqrt(fx * fx + fz * fz)); fx /= l; fz /= l; float wx = to.X - t.X, wz = to.Y - t.Z;
            b.Ahead += fx * wx + fz * wz; b.Aside += fx * wz - fz * wx; t.X = to.X; t.Z = to.Y; t.Node = -1; if (b.Act == Act.Idle) Do(ref b, Act.Walk); Stir(i); // up, or it would lie on: idle within 4 m of its place counts as there
        }
    }

    /// <summary>His place was moved: he is sent there now if his task was the old one, and his walk is counted afresh (he may have given up on a way before).</summary>
    private void Moved(int i, ref Task t, bool inside, Vector2 to)
    {
        if (t.Duty == Duty.Hold && inside) { t.X = to.X; t.Z = to.Y; t.Node = -1; } if ((uint)i < (uint)_walk.Length) _walk[i].Last = 0;
    }

    /// <summary>The place straight out from x, z through the nearest wall of s, far metres beyond it: one a man may stand on, gap clear of everybody's, else a row further out, else the next wall.
    /// The nearest that is open at all when none is free. False: nothing open on any side, and the place stays.</summary>
    private bool OutBeside(Structure s, float x, float z, float far, float gap, Squad? q, int body, out Vector2 to)
    {
        var d = KindOf(s); var (sn, cs) = MathF.SinCos(s.Yaw); float dx = x - s.X, dz = z - s.Z, u = dx * cs - dz * sn, v = dx * sn + dz * cs; var edge = _g.Half - 5; to = default; var any = false; var tried = 0;
        for (var n = 0; n < 4; n++)
        {
            var wall = -1; var bd = float.MaxValue; for (var w = 0; w < 4; w++) { if ((tried >> w & 1) != 0) continue; var e = w switch { 0 => d.HalfWide - u, 1 => d.HalfWide + u, 2 => d.HalfDeep - v, _ => d.HalfDeep + v }; if (e < bd) { bd = e; wall = w; } } tried |= 1 << wall;
            for (var row = 0; row < 3; row++)
            {
                var off = far + row * MathF.Max(1, gap); float pu = wall switch { 0 => d.HalfWide + off, 1 => -d.HalfWide - off, _ => u }, pv = wall switch { 2 => d.HalfDeep + off, 3 => -d.HalfDeep - off, _ => v };
                var p = new Vector2(s.X + pu * cs + pv * sn, s.Z - pu * sn + pv * cs); if (MathF.Abs(p.X) > edge || MathF.Abs(p.Y) > edge || _g.Stuck(p.X, p.Y)) continue; if (!any) { to = p; any = true; }
                if (!Standable(p, edge) || PostNear(p, gap, q?.I ?? -1, body)) continue;
                if (q is not null) { var free = true; for (var m = 0; m < q.Count && free; m++) free = q.First + m == body || !_b[q.First + m].Able || Vector2.DistanceSquared(new(q.PostX[m], q.PostZ[m]), p) >= gap * gap; if (!free) continue; }
                to = p; return true;
            }
        }
        return any;
    }

    /// <summary>He goes for one who lies wounded inside a building's block, or (Engineers) for a vehicle to repair in there, or (a gun's crew) for their packed gun, which leaves only if
    /// they take it, and x, z is in that same block: he may step in. Any thread: reads only his own task, his gun and the tick's snapshot.</summary>
    private bool LetIn(int i, in Body b, float x, float z)
    {
        if (_w is null || b.Side != Side.Humans) return false;
        if (b.Role == Role.Crew) { var k = b.Group - Infantry; if ((uint)k >= (uint)_tubes.Length || !GunPacked(k)) return false; var at = _g.OwnerAt(x, z); return at != 0 && at == _g.OwnerAt(_tubes[k].X, _tubes[k].Z); }
        ref readonly var t = ref _task[i];
        var v = t.Duty == Duty.Help ? t.Other : t.Duty == Duty.Build && t.Other >= RepairBase && t.Other < WreckBase ? FirstTruck + t.Other - RepairBase : -1; if ((uint)v >= (uint)_s.Length) return false;
        ref readonly var s = ref _s[v]; if (s.Inside || s.Gone) return false; var o = _g.OwnerAt(x, z); return o != 0 && o == _g.OwnerAt(s.X, s.Z);
    }
}
