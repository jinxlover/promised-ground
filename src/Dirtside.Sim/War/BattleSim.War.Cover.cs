using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Cover in a war (owner of this file: the cover track). Build 3, items 16 and 9: a right-click on or near a dug trench puts the squad IN it, a line dragged along one snaps onto it,
// and idle squads go into new cover near them by themselves (not when told Hold). Also says where each man stands (Body.Where) and at which kind of building he idles (Body.By).
// Nothing here allocates: the places are written straight into the squad's posts, the pieces of trench looked at go on the stack.
public sealed partial class BattleSim
{
    /// <summary>When not zero: the way a squad must face, set while the idle look works out a move for it, so the posts face the bugs and not the way they walk.</summary>
    [Save.Made("scratch of the idle look for cover, zero between steps")] private Vector2 _faceAs;

    /// <summary>The nearest of our trench lines (foxholes too) whose dug part (Build 5: its dug stretches, in any order; never a flooded place) comes within reach of X, Z, leaving out those in skip: its place in the list, how far along it (metres from its start) X, Z meets it, and how far off. -1: none.</summary>
    private int TrenchNear(float x, float z, float reach, ReadOnlySpan<int> skip, out float along, out float off)
    {
        var all = _w!.Buildings; var best = -1; along = 0; off = reach; var p = new Vector2(x, z);
        for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.Side != Side.Humans || s.Ruin || s.Laid <= 0 || KindOf(s).Does != Purpose.Trench || skip.Contains(k)) continue; var mid = new Vector2(s.X, s.Z); if (Vector2.Distance(mid, p) > s.Long / 2 + reach) continue;
            var a = LineStart(s); var dir = Along(s); if (!NearestLaid(s, Math.Clamp(Vector2.Dot(p - a, dir), 0, s.Long), out var t)) continue; var d = Vector2.Distance(a + dir * t, p); // Build 5: the dug pieces, in any order
            if (d <= off && !IsFlooded(a.X + dir.X * t, a.Y + dir.Y * t)) { off = d; along = t; best = k; } // flooded: not cover
        }
        return best;
    }

    /// <summary>The squad's posts along the dug trench nearest X, Z (within commands.trenchNear): a place every commands.trenchSpace metres, from where X, Z meets it outwards, leaving out places
    /// other squads hold or were given. When one line is full they go on along the lines joined to it (one whose dug part comes within commands.trenchNear of an end of a line they took),
    /// then to any other dug line within commands.formSnap (v0.1.1, item 18). Who still has no place takes the nearest other cover behind it (<see cref="RestSpot"/>), never its lip.
    /// They face across it: the side of face (zero: towards the bugs, <see cref="TrenchFace"/>). False, and the posts as they were: no dug trench there, or not one free place in it.</summary>
    private bool TrenchPosts(Squad q, float x, float z, Vector2 face)
    {
        var c = _d.Commands; if (_w is null || c.TrenchNear <= 0 || c.TrenchSpace <= 0) return false; var men = Standing(q); if (men == 0) return false;
        Span<int> used = stackalloc int[8]; var pieces = 0; var put = 0; var i = 0; Vector2 n = default, first = default, firstDir = default; var sp = c.TrenchSpace;
        while (put < men && pieces < used.Length)
        {
            var slot = pieces == 0 ? TrenchNear(x, z, c.TrenchNear, used[..0], out var along, out _) : NextPiece(used[..pieces], first, out along); if (slot < 0) break;
            used[pieces++] = slot; var s = _w.Buildings[slot]; var a = LineStart(s); var dir = Along(s);
            if (pieces == 1)
            {
                var across = new Vector2(dir.Y, -dir.X); var want = face == Vector2.Zero ? TrenchFace(q, x, z) : face; n = Vector2.Dot(across, want) >= 0 ? across : -across; first = a + dir * along; firstDir = dir;
            }
            // Build 5: along the whole line, its undug or flooded places skipped. v0.1.1b (note 33): the places are the line's own, as many as fit a trenchSpace apart and centred
            // on it, taken nearest first from where X, Z meets it. Before, they were counted out from that point and those past an end were lost: a 3 m foxhole gave one place, not two.
            var many = TrenchPlaces(s.Long, sp, out var p0); var j0 = Math.Clamp((int)MathF.Round((along - p0) / sp), 0, many - 1);
            for (var k = 0; put < men && k < 2 * many; k++)
            {
                var j = j0 + ((k & 1) == 1 ? (k + 1) / 2 : -(k / 2)); if ((uint)j >= (uint)many) continue; var t = p0 + j * sp;
                var p = a + dir * t; if (!LaidAt(s, t) || IsFlooded(p.X, p.Y) || Held(q, p, i)) continue; while (!_b[q.First + i].Able) i++; q.PostX[i] = p.X; q.PostZ[i] = p.Y; q.PostNode[i] = -1; put++; i++;
            }
        }
        if (put == 0) return false;
        // v0.1.3 (orders, playtest #34; the owner: every man holding a trench stands in it): still men over, the same lines again, half a place along, closer together.
        for (var u = 0; u < pieces && put < men; u++)
        {
            var s = _w.Buildings[used[u]]; var a = LineStart(s); var dir = Along(s); var many = TrenchPlaces(s.Long, sp, out var p0);
            for (var j = -1; j < many && put < men; j++) { var t = p0 + (j + 0.5f) * sp; if (t < 0.4f || t > s.Long - 0.4f) continue; var p = a + dir * t; if (!LaidAt(s, t) || IsFlooded(p.X, p.Y) || Held(q, p, i, 0.75f)) continue; while (!_b[q.First + i].Able) i++; q.PostX[i] = p.X; q.PostZ[i] = p.Y; q.PostNode[i] = -1; put++; i++; }
        }
        for (var k = 0; put < men; k++, put++) // the rest: the nearest other cover behind it, never on its lip (item 18)
        {
            while (!_b[q.First + i].Able) i++; var rest = men - put; var p = first - n * (Footing.LipOut + 1.5f) + firstDir * ((k - (rest + k - 1) / 2f) * c.Space); p = RestSpot(q, p, n, i); q.PostX[i] = p.X; q.PostZ[i] = p.Y; q.PostNode[i] = -1; i++;
        }
        q.Anchor = -1; q.Face = MathF.Atan2(n.X, n.Y); Array.Fill(q.PostYaw, q.Face); LayRest(q, x, z); return true;
    }

    /// <summary>The places for men along a line long metres (v0.1.1b, note 33): as many as fit sp apart between 0.5 m from each end, centred on it (at least one). How many; first: the metre of the first.</summary>
    private static int TrenchPlaces(float len, float sp, out float first)
    {
        float lo = 0.5f, hi = len - 0.5f; if (hi < lo || sp <= 0) { first = len / 2; return 1; }
        var n = (int)MathF.Floor((hi - lo) / sp + 1e-3f) + 1; first = lo + (hi - lo - (n - 1) * sp) / 2; return n;
    }

    /// <summary>The next line for a squad whose lines so far are full (v0.1.1, item 18): first one joined to them (its dug part within commands.trenchNear of an end of one of them), else the nearest
    /// other dug line within commands.formSnap of where they met the first. Its place in the list and the metre where the search point meets it; -1: none.</summary>
    private int NextPiece(ReadOnlySpan<int> used, Vector2 first, out float along)
    {
        var c = _d.Commands; along = 0;
        foreach (var u in used)
        {
            var s = _w!.Buildings[u]; var a = LineStart(s); var e = a + Along(s) * s.Long;
            var k = TrenchNear(a.X, a.Y, c.TrenchNear, used, out along, out _); if (k >= 0) return k;
            k = TrenchNear(e.X, e.Y, c.TrenchNear, used, out along, out _); if (k >= 0) return k;
        }
        return TrenchNear(first.X, first.Y, MathF.Max(c.TrenchNear, c.FormSnap), used, out along, out _);
    }

    /// <summary>A place for a man with no room in the trench (v0.1.1, item 18): the nearest real cover (the cover score at least commands.lowCover) within commands.formSnap of p, rings out
    /// from p, the best on the first ring with one; never on a trench's lip, in a flooded place or where a mate or another squad stands or goes. None: the nearest free place off the lip.</summary>
    private Vector2 RestSpot(Squad q, Vector2 p, Vector2 face, int i)
    {
        var c = _d.Commands; var edge = _g.Half - 5; var low = c.LowCover * 1.1f; Vector2 near = p; var nearFound = false; var reach = MathF.Max(c.FormSnap, Footing.LipOut + 2);
        for (var ring = 0; ring * 1.6f <= reach; ring++)
        {
            var r = ring * 1.6f; var many = ring == 0 ? 1 : Math.Clamp((int)(r * MathF.Tau / 1.6f), 6, 40); var best = p; var bs = float.MinValue;
            for (var k = 0; k < many; k++)
            {
                var a = k * MathF.Tau / many + ring * 0.29f; var t = p + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; if (MathF.Abs(t.X) > edge || MathF.Abs(t.Y) > edge || _g.Stuck(t.X, t.Y) || _g.Lip(t.X, t.Y) || IsFlooded(t.X, t.Y) || Held(q, t, i)) continue;
                if (!nearFound) { near = t; nearFound = true; }
                var score = Score(t.X, t.Y, face); if (score >= low && score > bs) { bs = score; best = t; }
            }
            if (bs > float.MinValue) return best;
        }
        return near;
    }

    /// <summary>A place in a trench is held: one of this squad's men before man i has it, or another squad's man stands or goes there, or it was given in this same question (<see cref="_taken"/>).</summary>
    private bool Held(Squad q, Vector2 p, int i, float room = 1.2f)
    {
        var apart = room * room;
        for (var o = 0; o < i; o++) if (_b[q.First + o].Able && Vector2.DistanceSquared(new Vector2(q.PostX[o], q.PostZ[o]), p) < apart) return true;
        for (var o = 0; o < _takenN; o++) if (Vector2.DistanceSquared(_taken[o], p) < apart) return true;
        for (var k = 0; k < Infantry; k++)
        {
            var r = _squads[k]; if (r == q || r.Able == 0 || (r.X - p.X) * (r.X - p.X) + (r.Z - p.Y) * (r.Z - p.Y) > 120 * 120) continue;
            for (var m = 0; m < r.Count; m++) if (_b[r.First + m].Able && Vector2.DistanceSquared(new Vector2(r.PostX[m], r.PostZ[m]), p) < apart) return true;
        }
        return false;
    }

    /// <summary>Which way men in a trench face when nothing else says: towards the bugs they see; else away from where they would run (<see cref="Lives"/>); else the way they walked; else as they faced.</summary>
    private Vector2 TrenchFace(Squad q, float x, float z)
    {
        if (q.SeenN > 0) return new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc));
        var away = new Vector2(x - q.FleeX, z - q.FleeZ); if ((q.FleeX != 0 || q.FleeZ != 0) && away.LengthSquared() > 1) return Vector2.Normalize(away);
        var walk = new Vector2(x - q.X, z - q.Z); if (walk.LengthSquared() > 64) return Vector2.Normalize(walk);
        return float.IsNaN(q.Face) ? new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)) : new Vector2(MathF.Sin(q.Face), MathF.Cos(q.Face));
    }

    /// <summary>A line drawn with the mouse runs along a dug trench: at least commands.trenchShare of it lies within 1.5 m of one.</summary>
    private bool AlongTrench(Vector2 a, Vector2 b)
    {
        var c = _d.Commands; if (_w is null || c.TrenchShare <= 0) return false; const int Looks = 16; var on = 0;
        for (var k = 0; k < Looks; k++) { var p = Vector2.Lerp(a, b, k / (Looks - 1f)); if (TrenchNear(p.X, p.Y, 1.5f, default, out _, out _) >= 0) on++; }
        return on >= c.TrenchShare * Looks;
    }

    // ---- Idle squads look for cover

    /// <summary>Each tick, one thread (from <see cref="Queues"/>): each squad once a second says where its men stand, and an idle one looks for better cover near it.</summary>
    private void IdleCovers()
    {
        for (var k = _tick % ISimView.TicksPerSecond; k < Infantry; k += ISimView.TicksPerSecond) { var q = _squads[k]; if (q.Able == 0) continue; WhereMen(q); if (q.Band < 0) IdleCover(q); else if (q.Band == q.I) BandIdleCover(q); } // a band: only its head looks, for all of it (Build 4, item 13)
    }

    /// <summary>Standing idle, so it may look for cover: holding where it was sent, not told Hold (H), seeing and hearing no bugs, no orders waiting, not under the AI commander,
    /// not Engineers at work, nobody on a truck, in a bunker or asleep. A band looks only when every member is idle (<see cref="BandIdleCover"/>).</summary>
    private bool IdleNow(Squad q)
    {
        if (SergeantRuns(q)) return false; // v0.1.2 (sergeant W5): his squads settle into cover where they were sent (War/BattleSim.War.Sergeant.cs)
        if (q.Order != Order.Hold || q.Holds || q.Aide != 0 || q.Enter >= 0 || q.SeenN > 0 || q.Near + q.Inside > 0 || q.QueueN > 0 || q.Patrols || q.Follows >= 0 || q.Spare && q.Used == 0) return false;
        if (Site(q) is not null || q.Site >= RepairBase || HasFox(q.I) || (q.Trade == Trade.Engineers ? q.Hand == 2 : q.Trade != Trade.Soldiers)) return false; // at work on a site: Engineers, or a squad's own engineer helping dig field works near it (Squadwork)
        for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (b.Alive && (b.Riding || b.Within >= 0 || b.Asleep)) return false; }
        return true;
    }

    /// <summary>An idle squad looks for better cover within commands.idleCoverReach, after commands.idleWait seconds of quiet, whenever cover was made or lost (<see cref="WarState.CoverVersion"/>)
    /// and every commands.idleLook seconds. In order: a bunker of ours with room, then the trench lines, banks and buildings near (the one cover score). It goes only for a clear gain (commands.idleGain
    /// a man), never into gas. Reach 0: never.</summary>
    private void IdleCover(Squad q)
    {
        var c = _d.Commands; var w = _w!; if (c.IdleCoverReach <= 0) return; if (!IdleNow(q)) { q.IdleSince = _tick; return; }
        var tps = ISimView.TicksPerSecond; var since = _tick - q.IdleSince; var wait = (int)(c.IdleWait * tps); if (since < wait || _tick - q.Quiet < wait) return;
        var look = Math.Max(tps, (int)(c.IdleLook * tps)); if (q.CoverSeen == w.CoverVersion && (since - wait) % look >= tps) return; q.CoverSeen = w.CoverVersion;
        var face = IdleFace(q); var here = new Vector2(q.X, q.Z); var reach = c.IdleCoverReach;

        // 1. A bunker of ours with room: in, by the very order a player gives (BattleSim.War.Garrison.cs decides whether it can).
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Humans || !s.Stands || KindOf(s).Does != Purpose.Bunker || Vector2.Distance(new(s.X, s.Z), here) > reach || InGas(s.X, s.Z) || !CanEnter(q.I, s.X, s.Z).Can) continue;
            if (Enter(q, new Told(OrderKind.Move, q.I, s.X, s.Z, What: 2))) return;
        }

        // 2. Trench lines, banks and buildings near: where the squad would stand for each, scored as the men would be; the best if it is clearly better than here.
        var now = 0f; var able = 0; for (var i = 0; i < q.Count; i++) { if (!_b[q.First + i].Able) continue; now += Score(q.PostX[i], q.PostZ[i], face); able++; } if (able == 0) return; now /= able; // where they hold now (their posts)
        var bestGain = c.IdleGain; var to = Vector2.Zero; var found = false; Keeping(q.Count); Keep(q, 0, 0);
        try
        {
            foreach (var s in w.Buildings)
            {
                if (s.Side != Side.Humans || s.Ruin) continue; var d = KindOf(s); Vector2 p;
                if (s.Long > 0)
                {
                    if (s.Laid <= 0 || !d.Does.IsDug() || !NearestLaid(s, Math.Clamp(Vector2.Dot(here - LineStart(s), Along(s)), 0, s.Long), out var t)) continue; p = LinePoint(s, t, 0); if (IsFlooded(p.X, p.Y)) continue; // Build 5: dug stretches; flooded is no cover
                    if (d.Does == Purpose.Bank) p -= face * 1.5f; // behind the bank, as seen from the bugs
                }
                else { if (!s.Stands || d.Height < 1 || d.Does is Purpose.Headquarters) continue; p = new Vector2(s.X, s.Z) - face * (MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f); } // behind a building
                var off = Vector2.Distance(p, here); if (off > reach || off < 3 || InGas(p.X, p.Y)) continue;
                _faceAs = face; PostsFor(q, Order.Reinforce, p.X, p.Y, default); _faceAs = default;
                var then = 0f; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) then += Score(q.PostX[i], q.PostZ[i], face); then /= able; PutBack(q, 0, 0);
                if (then - now > bestGain) { bestGain = then - now; to = p; found = true; }
            }
        }
        finally { _faceAs = default; }
        if (!found) return;
        _faceAs = face; try { Send(q, Order.Reinforce, to.X, to.Y); } finally { _faceAs = default; } q.Quick = false; q.IdleSince = _tick;
    }

    /// <summary>A band looks for cover as one (Build 4, item 13): only when every member is idle (one under fire or told Hold keeps it all where it is), from the middle of its members, at the
    /// same trench lines, banks and buildings a squad weighs (never a bunker: going in would split it). The whole shape is shifted there, each man keeping his place in it and taking the best
    /// cover near his new spot, so the band keeps its shape and its face to the bugs. It goes only for a clear gain (commands.idleGain a man), as one order with the places as the player's ghosts.</summary>
    private void BandIdleCover(Squad head)
    {
        var c = _d.Commands; var w = _w!; if (c.IdleCoverReach <= 0) return; var quiet = int.MinValue; float mx = 0, mz = 0; int squads = 0, size = 0; var idle = true;
        for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I) continue; size += m.Count; if (Standing(m) == 0) continue; if (!IdleNow(m)) idle = false; quiet = Math.Max(quiet, m.Quiet); mx += m.X; mz += m.Z; squads++; }
        if (!idle || squads == 0) { head.IdleSince = _tick; return; }
        var tps = ISimView.TicksPerSecond; var since = _tick - head.IdleSince; var wait = (int)(c.IdleWait * tps); if (since < wait || _tick - quiet < wait) return;
        var look = Math.Max(tps, (int)(c.IdleLook * tps)); if (head.CoverSeen == w.CoverVersion && (since - wait) % look >= tps) return; head.CoverSeen = w.CoverVersion;
        var face = IdleFace(head); var here = new Vector2(mx / squads, mz / squads); var reach = c.IdleCoverReach;
        var now = 0f; var able = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I) continue; for (var i = 0; i < m.Count; i++) { if (!_b[m.First + i].Able) continue; now += Score(m.PostX[i], m.PostZ[i], face); able++; } }
        if (able == 0) return; now /= able; var bestGain = c.IdleGain; var to = Vector2.Zero; var found = false;
        Keeping(size); KeepBand(head, true);
        try
        {
            foreach (var s in w.Buildings)
            {
                if (s.Side != Side.Humans || s.Ruin) continue; var d = KindOf(s); Vector2 p;
                if (s.Long > 0)
                {
                    if (s.Laid <= 0 || !d.Does.IsDug() || !NearestLaid(s, Math.Clamp(Vector2.Dot(here - LineStart(s), Along(s)), 0, s.Long), out var t)) continue; p = LinePoint(s, t, 0); if (IsFlooded(p.X, p.Y)) continue; // Build 5: dug stretches; flooded is no cover
                    if (d.Does == Purpose.Bank) p -= face * 1.5f; // behind the bank, as seen from the bugs
                }
                else { if (!s.Stands || d.Height < 1 || d.Does is Purpose.Headquarters) continue; p = new Vector2(s.X, s.Z) - face * (MathF.Max(d.HalfWide, d.HalfDeep) + 1.5f); } // behind a building
                var off = Vector2.Distance(p, here); if (off > reach || off < 3 || InGas(p.X, p.Y)) continue;
                var then = ShiftBand(head, p - here, face) / able; KeepBand(head, false);
                if (then - now > bestGain) { bestGain = then - now; to = p - here; found = true; }
            }
            if (found) { ShiftBand(head, to, face); for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I) continue; for (var i = 0; i < m.Count; i++) { if (!_b[m.First + i].Able) continue; m.PendX[i] = m.PostX[i]; m.PendZ[i] = m.PostZ[i]; m.PendYaw[i] = m.PostYaw[i]; m.PendAt[i] = _tick; } } }
        }
        finally { KeepBand(head, false); }
        if (!found) return; // the places are the player's-ghost places (Pend, this tick): Send takes them. The band stays a band; nobody is marked as sent by hand.
        _faceAs = face; try { for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I || Standing(m) == 0) continue; Send(m, Order.Reinforce, m.X + to.X, m.Z + to.Y); m.Quick = false; m.IdleSince = _tick; } } finally { _faceAs = default; }
        head.IdleSince = _tick;
    }

    /// <summary>Every member's posts kept (keep) or put back (not keep), members lowest first, in the scratch made by <see cref="Keeping"/>.</summary>
    private void KeepBand(Squad head, bool keep) { var at = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m.Band != head.I) continue; if (keep) Keep(m, at, k); else PutBack(m, at, k); at += m.Count; } }

    /// <summary>The band's shape moved by d: each able man's post moved, then the best cover near it (kept clear of the members laid before, through <see cref="_taken"/>), facing face.
    /// Written into the posts; the sum of the men's cover there.</summary>
    private float ShiftBand(Squad head, Vector2 d, Vector2 face)
    {
        var sum = 0f; var t0 = _takenN; var yaw = MathF.Atan2(face.X, face.Y);
        try
        {
            for (var k = 0; k < Infantry; k++)
            {
                var m = _squads[k]; if (m.Band != head.I) continue; var last = Vector2.Zero;
                for (var i = 0; i < m.Count; i++)
                {
                    if (!_b[m.First + i].Able) continue; var best = Best(m, new Vector2(m.PostX[i], m.PostZ[i]) + d, face, i, true); var node = _g.NodeOn(best.X, best.Y); m.PostNode[i] = node == Footing.Nowhere ? -1 : node; if (node != Footing.Nowhere) best = _g.Node[node];
                    m.PostX[i] = best.X; m.PostZ[i] = best.Y; m.PostYaw[i] = yaw; m.Anchor = -1; sum += Score(best.X, best.Y, face); last = best;
                }
                LayRest(m, last.X, last.Y); for (var i = 0; i < m.Count; i++) if (_b[m.First + i].Able && _takenN < _taken.Length) _taken[_takenN++] = new Vector2(m.PostX[i], m.PostZ[i]);
            }
        }
        finally { _takenN = t0; }
        return sum;
    }

    /// <summary>The way an idle squad watches: towards the bugs it sees, else away from where it would run (the bugs it knows of), else as it faces.</summary>
    private Vector2 IdleFace(Squad q)
    {
        if (q.SeenN > 0) return new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)); var away = new Vector2(q.X - q.FleeX, q.Z - q.FleeZ);
        if ((q.FleeX != 0 || q.FleeZ != 0) && away.LengthSquared() > 1) return Vector2.Normalize(away);
        return float.IsNaN(q.Face) ? new Vector2(MathF.Sin(q.Arc), MathF.Cos(q.Arc)) : new Vector2(MathF.Sin(q.Face), MathF.Cos(q.Face));
    }

    /// <summary>Inside a cloud of gas now.</summary>
    private bool InGas(float x, float z)
    {
        var now = _tick * Dt; for (var k = 0; k < _cloudN; k++) { ref var c = ref _clouds[k]; if (c.Kind == 1 && c.Until > now && (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < c.R * c.R) return true; } return false;
    }

    /// <summary>Where each of the squad's men stands, for the picture's idles (<see cref="Body.Where"/>: 0 open, 1 trench, 2 bank or low cover, 5 at a building), and, while the squad holds, the kind of
    /// the nearest building of ours within commands.idleBuildingNear (<see cref="Body.By"/>, -1 none; then Where is 5 unless he is in a trench). Men in a bunker, a hospital or on a truck are left as their own code says.</summary>
    private void WhereMen(Squad q)
    {
        var c = _d.Commands; var w = _w!; var holds = q.Order == Order.Hold; var near = c.IdleBuildingNear; Span<int> close = stackalloc int[6]; var closeN = 0;
        if (holds && near > 0)
        {
            var spread = 30f; for (var k = 0; k < w.Buildings.Count; k++)
            {
                var s = w.Buildings[k]; if (s.Side != Side.Humans || !s.Stands || s.Long > 0) continue; var d = KindOf(s); var r = MathF.Max(d.HalfWide, d.HalfDeep);
                if ((s.X - q.X) * (s.X - q.X) + (s.Z - q.Z) * (s.Z - q.Z) > (near + r + spread) * (near + r + spread)) continue; if (closeN < close.Length) close[closeN++] = k;
            }
        }
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Alive || b.Riding || b.Within >= 0) continue;
            var by = -1; var bd = near; for (var k = 0; k < closeN; k++) { var s = w.Buildings[close[k]]; var d = KindOf(s); var e = MathF.Sqrt((s.X - b.X) * (s.X - b.X) + (s.Z - b.Z) * (s.Z - b.Z)) - MathF.Max(d.HalfWide, d.HalfDeep); if (e <= bd) { bd = e; by = s.Kind; } }
            b.By = by; b.Where = (byte)(IsDug(b.X, b.Z) && !IsFlooded(b.X, b.Z) ? 1 : by >= 0 ? 5 : CoverAt(b.X, b.Z, b.Yaw) >= c.LowCover ? 2 : 0); // a trench first, then at a building (its own idles), then a bank or low cover
        }
    }

    // ---- Build 5 (C0, C3; the builders track, wave 2). One query each, used by everyone. IsDug: whether a place is dug: a trench's or foxhole's floor. The pieces of a line are cut
    // into the ground as their stretches pass them, in any order (BattleSim.War.Stretches.cs Lay), so the ground's own dug mark is the per-piece answer. IsFlooded: dug and under
    // war.json liquid.flooded of blood or juice (Footing.Flooded, liquid-sim W2): not cover, posts skip it, nobody digs in there.
    /// <summary>A dug place of ours (trench or foxhole floor) at x, z. Any thread.</summary>
    private bool IsDug(float x, float z) => _g.Dug(x, z); // the floor whether flooded or not (Footing.DugIn already says "not flooded", so IsFlooded could never be true on it)
    /// <summary>A dug place flooded with blood or juice: not cover, posts skip it, no digging in (C3). Any thread.</summary>
    private bool IsFlooded(float x, float z) => IsDug(x, z) && _g.Flooded(x, z);

    /// <summary>The nearest cover of ours within reach of x, z, for a man looking for a place (formSnap, self-care; men W2): a laid, dry place in a trench or foxhole, or behind a bank
    /// (an earth bank or a Plough's spoil bank) on the side away from face. Ruins and wrecks are never cover. False: none. One thread.</summary>
    internal bool CoverNear(float x, float z, float reach, Vector2 face, out Vector2 at)
    {
        at = default; if (_w is null) return false; var best = reach; var p = new Vector2(x, z); var found = false;
        foreach (var s in _w.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Long <= 0 || s.Laid <= 0) continue; var d = KindOf(s); if (!d.Does.IsDug() || JobDistance(s, p) > reach + 2) continue;
            if (!NearestLaid(s, Metre(s, x, z), out var t)) continue; var c = LinePoint(s, t, 0); if (d.Does == Purpose.Bank) c -= face * 1.5f; else if (IsFlooded(c.X, c.Y)) continue;
            var e = Vector2.Distance(c, p); if (e <= best) { best = e; at = c; found = true; }
        }
        return found;
    }

    // ---- Build 5 (item 35; the plough track). A Plough's spoil bank: the earth its scoops dump at the back of a trench line, toward base, is a low bank that counts as cover (the
    // owner). It is a finished Earth bank as long as the line and parallel to it, plough.spoil[0] metres out on the base side, made at the first dump; only the pieces dumped on are
    // laid (its Put, as a line's stretches are), so cover and formSnap find it where the heaps are and nowhere else. The heaps themselves are the ground's (Earth.Mound, at each dump).
    // It is found again from the line's place each time (nothing more to save): same kind, length and bearing, its middle where the spoil side says. One thread.
    [Save.Made("found from the numbers when first asked")] private int _bankKind = -2;
    private int BankKind() => _bankKind == -2 ? _bankKind = BuildingKind("bank") : _bankKind;

    /// <summary>The spoil bank of trench line s, made when <paramref name="make"/> and missing. Null: none (or no room for it in this war).</summary>
    private Structure? SpoilBankOf(Structure s, bool make)
    {
        var kind = BankKind(); if (kind < 0 || s.Long <= 0) return null; var mid = LinePoint(s, s.Long / 2, SpoilSide(s) * SpoilOut());
        foreach (var b in _w!.Buildings) if (b.Kind == kind && !b.Ruin && b.Built >= 1 && MathF.Abs(b.Long - s.Long) < 0.05f && MathF.Abs(Angle(b.Yaw, s.Yaw)) < 1e-3f && Vector2.DistanceSquared(new(b.X, b.Z), mid) < 0.04f) return b;
        if (!make || !Room()) return null;
        var c = Place(kind, mid.X, mid.Y, s.Yaw, 0); if (c is null) return null; // never Finish: no "built" news, no worn ground; a bank is no wall
        c.Long = s.Long; c.Built = 1; c.Why = ""; c.Asked = false; c.Version++; Pieces(c); return c;
    }

    /// <summary>A heap dumped beside metre <paramref name="metre"/> of trench line s: that piece of its spoil bank is laid (as far as the stretch's dug end, from the end it is dug from).</summary>
    private void SpoilBank(Structure s, float metre)
    {
        if (SpoilBankOf(s, true) is not { } c) return; Pieces(c); var n = StretchCount(c); var k = StretchOfMetre(c, metre); var (a, e) = StretchSpan(c, k); var len = e - a; var bit = 1UL << k;
        c.FromEnd = c.FromEnd & ~bit | s.FromEnd & bit; var need = FromEnd(c, k) ? e - (metre - 1) : metre + 1 - a;
        c.Put![k] = c.Got![k] = Math.Clamp(MathF.Max(c.Put[k], need), 0, len); if (c.Put[k] >= len - 1e-3f) c.Dug |= bit;
        var laid = 0f; for (var j = 0; j < n; j++) laid += c.Put[j]; c.Laid = laid; c.Version++; _w!.CoverVersion++;
    }
}
