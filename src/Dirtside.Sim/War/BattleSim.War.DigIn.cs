using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5 (C0; item 33; made real by the builders track, wave 2). Units dig in by themselves, "to protect themselves without me having to micro manage that" (the owner).
// A rifle squad or Engineers team that reached an ordered spot (it holds there, war.json digIn.after seconds) with no cover where it stands and no trench within tactics selfCare.reach
// to step into scrapes foxholes: one for each digIn.perFoxhole men, digIn.foxhole metres of trench line each. Each deepens as they dig (digIn.deepen seconds to full depth).
// v0.1.1 (items 17, owner 6 Dec): the foxholes are laid END TO END in one row ACROSS THE SQUAD'S FRONT (the way it faces), each pit's long side along the row, so the dug ground is one
// continuous line from the start; the men are put in them in their order along the row and all face the squad's front. Before, each pit was laid at a pair of the men's posts, along
// "across the face": when the posts did not run across the face (a column, a ring, men snapped to cover) the pits lay across the row of men and the men looked along it; and a pit
// within 4 m of the one before was refused, so every other pit was missing. A row end within digIn.joinNear of another of our trench lines (another squad's foxholes, a trench)
// gets a short joining piece to it, dug by the men of the end pit. If the squad is still there digIn.joinAfter seconds after all are dug, the row becomes one trench line (no more
// digging: its ground is dug already) and the pits go; joining pieces stay as trenches.
// Never while moving, on a forced order (double right-click), inside cover, with bugs near, on flooded ground or on an outline already laid there (the commander's lines).
// Hold does not stop it: they dig where they stand. At most digIn.most foxholes in the war (the news says so once). A squad that leaves drops its unfinished foxholes
// (what was dug stays dug, as plain trench). Foxholes are trench lines (Structure.Fox: whose), so cover, posts and the picture know them already; only their own squad digs them.
// v0.1.1b (note 33): a squad that stops beside a full trench or another team's foxholes no longer stands round the rim: its men with no place take a free one along the lines
// near, else dig new pits end to end on from the line's nearer end, so the line gets as many places as they need (Lengthen).
// One thread (once a second, from the war's step), except FoxDig, which a man's own thinking asks (any thread, writes only his task).
public sealed partial class BattleSim
{
    /// <summary>Most pits and joining pieces a squad keeps at once, and most men to a pit.</summary>
    private const int FoxMost = 12, FoxMen = 6;
    /// <summary>By squad: its pits and joining pieces (Number and Slot, -1 none), and for each the men (by slot, FoxMen each, -1 none) who dig it; where its posts stood when they
    /// were laid; the tick they were all done (-1: not yet).</summary>
    private int[] _foxN = [], _foxS = [], _foxMen = [], _foxDone = []; private float[] _foxMidX = [], _foxMidZ = [];
    /// <summary>The news that the war has its most foxholes was given (until there is room again).</summary>
    private bool _foxFull;
    [Save.Made("found from the numbers when first asked")] private int _trenchKind = -2;

    private int TrenchKind() => _trenchKind == -2 ? _trenchKind = BuildingKind("trench_line") : _trenchKind;

    private void FoxArrays()
    {
        if (_foxDone.Length >= Infantry) return; var n = Infantry;
        _foxN = new int[n * FoxMost]; _foxS = new int[n * FoxMost]; _foxMen = new int[n * FoxMost * FoxMen]; _foxDone = new int[n]; _foxMidX = new float[n]; _foxMidZ = new float[n];
        Array.Fill(_foxN, -1); Array.Fill(_foxS, -1); Array.Fill(_foxMen, -1); Array.Fill(_foxDone, -1);
    }

    /// <summary>The building in that slot if it is still the one of that number. Any thread.</summary>
    private Structure? HeldBuilding(int number, int slot) { var all = _w!.Buildings; return number >= 0 && (uint)slot < (uint)all.Count && all[slot].Number == number && !all[slot].Ruin ? all[slot] : null; }
    private Structure? Hole(int g, int j) => HeldBuilding(_foxN[g * FoxMost + j], _foxS[g * FoxMost + j]);
    private bool HasFox(int g) { for (var j = 0; j < FoxMost; j++) if (_foxN[g * FoxMost + j] >= 0) return true; return false; }
    /// <summary>A pit of the row (not a joining piece): exactly a foxhole long.</summary>
    private bool IsPit(Structure h) => MathF.Abs(h.Long - MathF.Max(1, _d.DigIn.Foxhole)) < 0.01f;

    /// <summary>How fast one man digs a foxhole or a joining piece, in the labour's team units: a foxhole's metres for digIn.perFoxhole men in digIn.deepen seconds.</summary>
    private float FoxRate(Structure s) { var di = _d.DigIn; return KindOf(s).Seconds * MathF.Max(0.5f, di.Foxhole) / MathF.Max(1, di.Deepen) / Math.Max(1, di.PerFoxhole) * 4; }

    /// <summary>A man of a squad digging in, at his pit or then his joining piece (his own thinking; any thread, writes only his task). False: nothing of the kind for him.</summary>
    private bool FoxDig(ref Body b, ref Task t, Squad q)
    {
        var g = q.I; if ((uint)g >= (uint)_foxDone.Length || q.Truck >= 0 || q.Near > 0 || q.Order != Order.Hold || !HasFox(g)) return false;
        for (var j = 0; j < FoxMost; j++)
        {
            var m = (g * FoxMost + j) * FoxMen; var which = -1; var many = 0; for (var k = 0; k < FoxMen; k++) { if (_foxMen[m + k] < 0) continue; if (_foxMen[m + k] == b.Slot) which = many; many++; }
            if (which < 0 || Hole(g, j) is not { } h || h.Built >= 1) continue;
            var at = LinePoint(h, h.Long * (which + 0.5f) / Math.Max(1, many), 0); if (Vector2.DistanceSquared(at, new(b.X, b.Z)) > 90 * 90) return false;
            t.Duty = Duty.Build; t.Other = h.Slot; t.X = at.X; t.Z = at.Y; t.Node = -1; t.Way = 0; return true;
        }
        return false;
    }

    /// <summary>Once a second, one thread, from the war's step: squads that stopped in the open lay foxholes; those that stayed have them made one trench; those that left drop what is unfinished.</summary>
    internal void StepDigIn()
    {
        if (_w is null || TrenchKind() < 0) return; FoxArrays(); var di = _d.DigIn; var count = -1;
        for (var g = 0; g < Infantry; g++)
        {
            var q = _squads[g]; var have = HasFox(g); if (q.Able == 0) { if (have) Forget(g); continue; }
            var (mx, mz) = PostMiddle(q);
            if (have)
            {
                var gone = q.Order != Order.Hold || q.Truck >= 0 || q.Enter >= 0 || (mx - _foxMidX[g]) * (mx - _foxMidX[g]) + (mz - _foxMidZ[g]) * (mz - _foxMidZ[g]) > 4 * 4; // sent elsewhere
                if (gone) { Forget(g); continue; }
                if (_foxDone[g] < 0 && HolesDone(g)) _foxDone[g] = _tick;
                if (_foxDone[g] >= 0 && (_tick - _foxDone[g]) * Dt >= di.JoinAfter) Join(g);
                continue;
            }
            if (!Settled(q, out var able, out var covered)) continue;
            var open = covered * 2 < able && TrenchNear(q.X, q.Z, MathF.Max(1, _d.SelfCare.Reach), default, out _, out _) < 0; // a trench this near: self-care steps into it instead
            if (!open && !Beside(q)) continue; // v0.1.1b (note 33): men left beside a full trench or foxhole dig it longer
            if (count < 0) count = CountFox(); if (count >= di.Most) { if (!_foxFull) { _foxFull = true; Tell(NewsKind.Told, $"No more foxholes: {di.Most} at most", q.X, q.Z); } continue; }
            _foxFull = false; count += open ? LayHoles(q, g, di.Most - count, default) : Lengthen(q, g, di.Most - count);
        }
    }

    /// <summary>The squad has settled where it was sent, so it may dig: rifles or Engineers with nothing else to build, holding there digIn.after seconds, not forced, bugs not near, nobody
    /// on a truck, in a bunker or asleep, and its men at their posts. able: its men (not one told alone); covered: those in cover now (a trench, a bank, beside a building).</summary>
    private bool Settled(Squad q, out int able, out int covered)
    {
        able = covered = 0;
        if (q.Trade is not (Trade.Soldiers or Trade.Engineers) || q.Order != Order.Hold || q.Forced || q.Near > 0 || q.Truck >= 0 || q.Enter >= 0 || (_tick - q.Since) * Dt < _d.DigIn.After) return false;
        if (q.Trade == Trade.Engineers && (q.Site != -1 || q.Hand == 1)) return false; // Engineers at work, or on their way, build that instead
        if (q.Trade == Trade.Soldiers && OutlineNear(q.X, q.Z, 40)) return false; // a line to dig near: its engineer and riflemen dig that (Squadwork)
        var there = 0;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || IsAlone(i)) continue; /* v0.1.1 (select): a man told alone isn't waited for */ if (b.Riding || b.Within >= 0 || b.Asleep) return false; able++; float dx = q.PostX[b.Slot] - b.X, dz = q.PostZ[b.Slot] - b.Z; if (dx * dx + dz * dz < 9) there++;
            if (b.Where != 0 || IsDug(b.X, b.Z) && !IsFlooded(b.X, b.Z)) covered++;
        }
        return able > 0 && there * 5 >= able * 4;
    }

    /// <summary>v0.1.1b (note 33): a man of the squad has his post off a dry trench floor within selfCare.reach of one of our dug trench lines or foxholes: it was full, so he stands beside it.</summary>
    private bool Beside(Squad q)
    {
        var reach = MathF.Max(1, _d.SelfCare.Reach);
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || IsAlone(i)) continue; float x = q.PostX[b.Slot], z = q.PostZ[b.Slot]; if (IsDug(x, z) && !IsFlooded(x, z)) continue;
            if (TrenchNear(x, z, reach, default, out _, out _) >= 0) return true;
        }
        return false;
    }

    /// <summary>One of our dug outlines (not a foxhole) still to dig lies within r of x, z.</summary>
    private bool OutlineNear(float x, float z, float r) { var p = new Vector2(x, z); foreach (var s in _w!.Buildings) if (s.Long > 0 && s.Built < 1 && !s.Ruin && s.Fox < 0 && s.Side == Side.Humans && Dug(KindOf(s)) && !s.Doomed && JobDistance(s, p) < r) return true; return false; }

    /// <summary>Foxholes of ours in the war now (pits and joining pieces).</summary>
    private int CountFox() { var n = 0; foreach (var s in _w!.Buildings) if (s.Fox >= 0 && !s.Ruin) n++; return n; }

    /// <summary>An outline still to dig lies within r of p (the commander's lines, or any other; never squad g's own pits): no foxhole there.</summary>
    private bool OnOutline(Vector2 p, float r, int g, Structure? but = null) { foreach (var s in _w!.Buildings) if (s != but && s.Long > 0 && s.Built < 1 && !s.Ruin && s.Side == Side.Humans && s.Fox != g && JobDistance(s, p) < r) return true; return false; }

    /// <summary>The squad's pits are laid end to end in one row across its front, through the middle of its posts, each pit's long side along the row; its men go into them in their order
    /// along the row (digIn.perFoxhole to a pit) and all face its front. A row end near another of our trench lines is joined to it (<see cref="JoinNeighbour"/>). How many were laid.
    /// only (v0.1.1b, note 33): just these men (by slot), the row through their middle; the others keep their posts and facing.</summary>
    private int LayHoles(Squad q, int g, int room, ReadOnlySpan<int> only)
    {
        var di = _d.DigIn; var len = MathF.Max(1, di.Foxhole); var per = Math.Clamp(di.PerFoxhole, 1, FoxMen); var kind = TrenchKind(); var face = DigFront(q);
        var fwd = new Vector2(MathF.Sin(face), MathF.Cos(face)); var across = new Vector2(fwd.Y, -fwd.X); var yaw = MathF.Atan2(across.X, across.Y);
        Span<int> men = stackalloc int[64]; Span<float> key = stackalloc float[64]; var m = 0; var mid = Vector2.Zero;
        if (only.Length > 0) foreach (var s0 in only) { if (m >= men.Length) break; men[m++] = s0; mid += new Vector2(q.PostX[s0], q.PostZ[s0]); }
        else for (var i = q.First; i < q.First + q.Count && m < men.Length; i++) if (_b[i].Able) { var s0 = _b[i].Slot; men[m++] = s0; mid += new Vector2(q.PostX[s0], q.PostZ[s0]); }
        if (m == 0) return 0; mid /= m;
        for (var k = 0; k < m; k++) key[k] = Vector2.Dot(new Vector2(q.PostX[men[k]], q.PostZ[men[k]]) - mid, across);
        for (var k = 1; k < m; k++) { var mk = men[k]; var kk = key[k]; var j = k - 1; while (j >= 0 && key[j] > kk) { men[j + 1] = men[j]; key[j + 1] = key[j]; j--; } men[j + 1] = mk; key[j + 1] = kk; } // in their order along the row: nobody crosses
        var holes = Math.Min(Math.Min((m + per - 1) / per, FoxMost - 2 - HoleCount(g)), room); var laid = 0; int firstJ = -1, lastJ = -1;
        for (var j = 0; j < holes; j++)
        {
            var c = mid + across * ((j - (holes - 1) / 2f) * len); var a = c - across * (len / 2); var e = c + across * (len / 2);
            if (IsFlooded(c.X, c.Y) || IsDug(c.X, c.Y) || OnOutline(c, len / 2 + 0.5f, g) || !CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, e.X, e.Y, What: kind)).Can) continue; // a gap where the ground won't take it
            var free = FreeHole(g); if (free < 0) break; var s = Place(kind, c.X, c.Y, yaw, 0); if (s is null) break; s.Long = len; s.Fox = g; s.Why = ""; s.Asked = false; Pieces(s);
            var at = g * FoxMost + free; _foxN[at] = s.Number; _foxS[at] = s.Slot; var n = Math.Min(per, m - j * per);
            for (var k = 0; k < n; k++) { var slot = men[j * per + k]; _foxMen[at * FoxMen + k] = slot; var p = LinePoint(s, len * (k + 0.5f) / n, 0); q.PostX[slot] = p.X; q.PostZ[slot] = p.Y; q.PostNode[slot] = -1; } // into it
            if (firstJ < 0) firstJ = free; lastJ = free; laid++;
        }
        if (laid == 0) return 0;
        if (only.Length == 0) { q.Face = face; Array.Fill(q.PostYaw, face); } // every man faces the squad's front (only once a pit is laid: a squad that can't dig here keeps its facing)
        else for (var k = 0; k < m; k++) q.PostYaw[men[k]] = face;
        JoinNeighbour(q, g, firstJ, false); JoinNeighbour(q, g, lastJ, true);
        Settle(q, g);
        return laid;
    }

    /// <summary>The squad's pits are laid: where its posts stand now is kept (it has left when they move), the pits are not all dug yet, and cover changed.</summary>
    private void Settle(Squad q, int g) { var (mx, mz) = PostMiddle(q); _foxMidX[g] = mx; _foxMidZ[g] = mz; _foxDone[g] = -1; _w!.CoverVersion++; }

    /// <summary>The squad's first free place for a pit or joining piece; -1: none.</summary>
    private int FreeHole(int g) { for (var j = 0; j < FoxMost; j++) if (_foxN[g * FoxMost + j] < 0) return j; return -1; }
    private int HoleCount(int g) { var n = 0; for (var j = 0; j < FoxMost; j++) if (_foxN[g * FoxMost + j] >= 0) n++; return n; }

    /// <summary>v0.1.1b (note 33, the owner's item 18 seen again: "about six men stand around the rim of the Engineers' foxhole"). Men of a settled squad whose posts are off a dry trench
    /// floor but within selfCare.reach of one of our dug lines (a trench, or another team's foxholes, full with their own men) are given a place in it: first a free place along the dug
    /// lines near them (one left since), then new pits dug end to end on from the nearer end of that line (then the other end), the line's way, so it grows by as much as they need
    /// (digIn.perFoxhole men to a pit). Who still has none (both ends blocked or too far off) digs a row of his own across the front, joined to the line. They face across it, to the
    /// squad's front. Before, a squad within selfCare.reach of a trench never dug in, and those with no place in it stood beside it for good. How many pits were laid.</summary>
    private int Lengthen(Squad q, int g, int room)
    {
        var di = _d.DigIn; var reach = MathF.Max(1, _d.SelfCare.Reach); var len = MathF.Max(1, di.Foxhole); var per = Math.Clamp(di.PerFoxhole, 1, FoxMen); var kind = TrenchKind();
        Span<int> men = stackalloc int[64]; var m = 0; var mid = Vector2.Zero; var moved = false;
        for (var i = q.First; i < q.First + q.Count && m < men.Length; i++)
        {
            ref var b = ref _b[i]; if (!b.Able || IsAlone(i)) continue; var slot = b.Slot; var p = new Vector2(q.PostX[slot], q.PostZ[slot]); if (IsDug(p.X, p.Y) && !IsFlooded(p.X, p.Y)) continue;
            if (FreePlace(q, slot, p, reach, out var at)) { q.PostX[slot] = at.X; q.PostZ[slot] = at.Y; q.PostNode[slot] = -1; moved = true; continue; } // a place that is free again
            men[m++] = slot; mid += p;
        }
        if (moved) _w!.CoverVersion++;
        if (m == 0) return 0; mid /= m;
        var line = TrenchNear(mid.X, mid.Y, reach + Footing.LipOut, default, out _, out _); if (line < 0) return LayHoles(q, g, room, men[..m]);
        var s = _w!.Buildings[line]; var dir = Along(s); var start = LineStart(s); var end = start + dir * s.Long; var across = new Vector2(dir.Y, -dir.X);
        var front = DigFront(q); var n = Vector2.Dot(across, new Vector2(MathF.Sin(front), MathF.Cos(front))) >= 0 ? across : -across; var face = MathF.Atan2(n.X, n.Y);
        var laid = 0; var done = 0; var near = Vector2.DistanceSquared(start, mid) <= Vector2.DistanceSquared(end, mid);
        Span<float> key = stackalloc float[64];
        for (var side = 0; side < 2 && done < m; side++)
        {
            var atStart = near == (side == 0); var tip = atStart ? start : end; var outw = atStart ? -dir : dir; if (Vector2.Distance(tip, mid) > reach + MathF.Max(di.JoinNear, len)) continue; // that end is too far off
            // The men still without a place, nearest that end first: they take the pits nearest it.
            var left = m - done; for (var k = 0; k < left; k++) key[k] = Vector2.DistanceSquared(new Vector2(q.PostX[men[done + k]], q.PostZ[men[done + k]]), tip);
            for (var k = 1; k < left; k++) { var mk = men[done + k]; var kk = key[k]; var j = k - 1; while (j >= 0 && key[j] > kk) { men[done + j + 1] = men[done + j]; key[j + 1] = key[j]; j--; } men[done + j + 1] = mk; key[j + 1] = kk; }
            for (var j = 0; done < m && laid < room; j++)
            {
                var free = FreeHole(g); if (free < 0 || HoleCount(g) >= FoxMost - 2) break;
                var c = tip + outw * (len * (j + 0.5f)); var a = c - outw * (len / 2); var e = c + outw * (len / 2);
                if (IsFlooded(c.X, c.Y) || IsDug(c.X, c.Y) || OnOutline(c, len / 2 + 0.5f, g, s) || !CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, e.X, e.Y, What: kind)).Can) break; // the line can't go on this way
                var h = Place(kind, c.X, c.Y, MathF.Atan2(outw.X, outw.Y), 0); if (h is null) break; h.Long = len; h.Fox = g; h.Why = ""; h.Asked = false; Pieces(h);
                var at = g * FoxMost + free; _foxN[at] = h.Number; _foxS[at] = h.Slot; var many = Math.Min(per, m - done);
                for (var k = 0; k < many; k++) { var slot = men[done + k]; _foxMen[at * FoxMen + k] = slot; var p = LinePoint(h, len * (k + 0.5f) / many, 0); /* as FoxDig puts him: from the end at the line */ q.PostX[slot] = p.X; q.PostZ[slot] = p.Y; q.PostNode[slot] = -1; q.PostYaw[slot] = face; }
                done += many; laid++;
            }
        }
        if (laid > 0) Settle(q, g);
        if (done < m && laid < room) laid += LayHoles(q, g, room - laid, men[done..m]); // both ends blocked or too far: a row of their own, joined to the line
        return laid;
    }

    /// <summary>A free place for man slot of squad q in a dug, dry trench line or foxhole of ours within reach of p: the lines' own places (<see cref="TrenchPlaces"/>), not held by anyone
    /// else of any squad. The nearest to p.</summary>
    private bool FreePlace(Squad q, int slot, Vector2 p, float reach, out Vector2 at)
    {
        at = default; var best = reach; var found = false; var sp = _d.Commands.TrenchSpace; if (sp <= 0) return false;
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Long <= 0 || s.Laid <= 0 || KindOf(s).Does != Purpose.Trench || JobDistance(s, p) > reach) continue;
            var n = TrenchPlaces(s.Long, sp, out var p0);
            for (var j = 0; j < n; j++)
            {
                var t = p0 + j * sp; var c = LinePoint(s, t, 0); var d = Vector2.Distance(c, p); if (d >= best || !LaidAt(s, t) || !IsDug(c.X, c.Y) || IsFlooded(c.X, c.Y) || PlaceTaken(q, slot, c)) continue;
                best = d; at = c; found = true;
            }
        }
        return found;
    }

    /// <summary>Someone other than man slot of squad q stands or goes at p (within 1.2 m): a mate's post, or a man of another squad near.</summary>
    private bool PlaceTaken(Squad q, int slot, Vector2 p)
    {
        const float apart = 1.2f * 1.2f;
        for (var o = 0; o < q.Count; o++) if (o != slot && _b[q.First + o].Able && Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), p) < apart) return true;
        for (var k = 0; k < Infantry; k++)
        {
            var r = _squads[k]; if (r == q || r.Able == 0 || (r.X - p.X) * (r.X - p.X) + (r.Z - p.Y) * (r.Z - p.Y) > 120 * 120) continue;
            for (var o = 0; o < r.Count; o++) if (_b[r.First + o].Able && Vector2.DistanceSquared(new Vector2(r.PostX[o], r.PostZ[o]), p) < apart) return true;
        }
        return false;
    }

    /// <summary>The way a squad digging in faces (v0.1.1, item 17: "face the enemy / the way the squad faces"): towards the bugs it sees; else the way it faces, unless that is back
    /// towards where it would fall back to (the ship, or away from the bugs it knows of: a squad walked back home faced home), then away from there.</summary>
    private float DigFront(Squad q)
    {
        if (q.SeenN > 0) return q.Arc; var face = float.IsNaN(q.Face) ? q.Arc : q.Face; var away = new Vector2(q.X - q.FleeX, q.Z - q.FleeZ);
        if ((q.FleeX == 0 && q.FleeZ == 0) || away.LengthSquared() < 1) return face;
        return Vector2.Dot(away, new Vector2(MathF.Sin(face), MathF.Cos(face))) >= 0 ? face : MathF.Atan2(away.X, away.Y);
    }

    /// <summary>The end of the row at pit j (its far end when far): if another of our trench lines (dug or still an outline; another squad's foxholes too) comes within digIn.joinNear
    /// of it, a joining piece is laid from that end to the nearest point of it, a little into each, dug by the men of that pit after their pit (v0.1.1, item 17: "as trench pieces do").</summary>
    private void JoinNeighbour(Squad q, int g, int j, bool far)
    {
        var reach = _d.DigIn.JoinNear; if (reach <= 0 || Hole(g, j) is not { } h) return; var free = -1; for (var k = 0; k < FoxMost && free < 0; k++) if (_foxN[g * FoxMost + k] < 0) free = k; if (free < 0) return;
        var end = far ? LinePoint(h, h.Long, 0) : LinePoint(h, 0, 0); var best = reach; var to = Vector2.Zero; var found = false;
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Fox == g || s.Long <= 0 || KindOf(s).Does != Purpose.Trench) continue; var p = LinePoint(s, Metre(s, end.X, end.Y), 0); var d = Vector2.Distance(p, end);
            if (d < best) { best = d; to = p; found = true; }
        }
        if (!found || best < 0.5f) return; // none near, or they touch already
        var dir = Vector2.Normalize(to - end); var a = end - dir * 0.3f; var e = to + dir * 0.3f; var kind = TrenchKind();
        if (!CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, e.X, e.Y, What: kind)).Can) return;
        var c = (a + e) / 2; var s2 = Place(kind, c.X, c.Y, MathF.Atan2(dir.X, dir.Y), 0); if (s2 is null) return; s2.Long = Vector2.Distance(a, e); s2.Fox = g; s2.Why = ""; s2.Asked = false; Pieces(s2);
        var at = g * FoxMost + free; _foxN[at] = s2.Number; _foxS[at] = s2.Slot; Array.Copy(_foxMen, (g * FoxMost + j) * FoxMen, _foxMen, at * FoxMen, FoxMen); // the end pit's men dig it
    }

    private bool HolesDone(int g) { var any = false; for (var j = 0; j < FoxMost; j++) { if (_foxN[g * FoxMost + j] < 0) continue; if (Hole(g, j) is not { } h) continue; if (h.Built < 1) return false; any = true; } return any; }

    /// <summary>The squad stayed and everything is dug: a whole row of pits (end to end, no gap) becomes one finished trench line along it (its ground is dug already: no more digging) and
    /// the pits go; a row with a gap keeps its pits. Either way they and the joining pieces are plain trenches from now on, and the squad has no foxholes left to look after.</summary>
    private void Join(int g)
    {
        var di = _d.DigIn; var len = MathF.Max(1, di.Foxhole); Structure? first = null; var n = 0; Vector2 sum = default;
        for (var j = 0; j < FoxMost; j++) if (Hole(g, j) is { } h && IsPit(h)) { first ??= h; sum += new Vector2(h.X, h.Z); n++; }
        if (first is not null && n >= 2)
        {
            var axis = Along(first); var c = sum / n; float lo = float.MaxValue, hi = float.MinValue; var whole = true;
            for (var j = 0; j < FoxMost; j++) if (Hole(g, j) is { } h && IsPit(h)) { var t = Vector2.Dot(new Vector2(h.X, h.Z) - c, axis); lo = MathF.Min(lo, t); hi = MathF.Max(hi, t); }
            whole = hi - lo <= (n - 1) * len + 0.05f; // pits a pit apart: no gap
            for (var j = 0; j < FoxMost; j++) if (Hole(g, j) is { } h && IsPit(h)) { var o = new Vector2(h.X, h.Z) - c; var side = o.X * axis.Y - o.Y * axis.X; if (MathF.Abs(side) > 0.3f || MathF.Abs(MathF.Sin(h.Yaw - first.Yaw)) > 0.02f) whole = false; } // v0.1.1b: pits dug on from two ends, or a row beside a line, are no one row
            var a = c + axis * (lo - len / 2); var e = c + axis * (hi + len / 2); var full = Vector2.Distance(a, e);
            if (whole && full <= _d.Builders.Longest && Place(TrenchKind(), (a.X + e.X) / 2, (a.Y + e.Y) / 2, MathF.Atan2(axis.X, axis.Y), 0) is { } s)
            {
                s.Long = full; s.Why = ""; s.Asked = false; Pieces(s); s.Built = 1; Lay(s); s.Version++; // dug already: laid at once
                for (var j = 0; j < FoxMost; j++) if (Hole(g, j) is { } h && IsPit(h)) { Wreck(h, quiet: true); _foxN[g * FoxMost + j] = _foxS[g * FoxMost + j] = -1; }
            }
        }
        for (var j = 0; j < FoxMost; j++) { var at = g * FoxMost + j; if (Hole(g, j) is { } h) h.Fox = -1; _foxN[at] = _foxS[at] = -1; _foxMen.AsSpan(at * FoxMen, FoxMen).Fill(-1); }
        _foxDone[g] = -1; _w!.CoverVersion++;
    }

    /// <summary>The squad left (or is gone): unfinished pits and joining pieces are dropped; finished ones stay as plain trenches. It digs nothing more here.</summary>
    private void Forget(int g)
    {
        for (var j = 0; j < FoxMost; j++) { var at = g * FoxMost + j; if (Hole(g, j) is { } h) { if (h.Built < 1) Wreck(h, quiet: true); else h.Fox = -1; } _foxN[at] = _foxS[at] = -1; _foxMen.AsSpan(at * FoxMen, FoxMen).Fill(-1); }
        _foxDone[g] = -1; _w!.CoverVersion++;
    }
}
