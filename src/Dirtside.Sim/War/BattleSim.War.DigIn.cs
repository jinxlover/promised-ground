using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (entrench W2, plan B6/B6b, the owner 6 Dec: "troops no longer dig trenches by themselves. With a squad selected, E = Entrench"). Rewritten: nobody digs in by himself any more.
// Told Entrench (OrderKind.Entrench), a squad digs ONE continuous trench where it stands, in the shape of its last formation (Squad.Frame*, written where its posts were laid:
// BattleSim.Hands.cs, Bands.cs, Orders.cs PostsInCover): a line a straight trench through the whole line (rows: one zigzag), a loose line one long trench, a column a trench
// down its length, a ring a closed ring of straight pieces (digIn.ringSide), a band's squads each their part of the band's shape. Every man has his place in it and faces the
// formation's way (a ring outward). Who may: a squad with a living engineer, or an Engineer team (board q22); a squad of one man digs a foxhole (board q23; a man picked alone:
// BattleSim.War.DigInLone.cs). The trench is sized by the living men, never by the squad's places.
// The shape is cut where the ground won't take it (water, buildings, outlines) and where our trench is dug already (it runs 0.3 m into it); an open end within digIn.joinNear of
// another of our trench lines bends onto it (at most digIn.joinTurn degrees) or gets a short joining piece, never across another line. Each piece is an ordinary trench_line
// (Structure.Fox = the squad until it is finished), so the picture, cover and posts know it already; it is dug from the squad's middle outward, digIn.manMetre seconds a metre for
// one man. Bugs near: they fight, then dig on. Told anything else they leave: what is laid stays as finished trench, the rest goes. A formation change on the spot digs again
// in the new shape (only what isn't dug). All dug: plain trench anyone may use. At most digIn.most pieces at once in the war. Ground bugs filled in is dug again like any other.
// One thread (from the war's step and the orders), except FoxDig, which a man's own thinking asks (any thread, writes only his task), and CanEntrench (the window asks; reads only).
public sealed partial class BattleSim
{
    /// <summary>Most pieces a squad's trench has (ring sides, rows, cuts, joining pieces), and most corners of a shape.</summary>
    private const int FoxMost = 20, PathMost = 56;
    /// <summary>By squad (FoxMost each): its trench's pieces (Number and Slot; -1 none); where its posts stood when it began; its state: 0 none, 1 digging, 2 to dig again in its
    /// new shape once it holds (a formation change on the spot).</summary>
    private int[] _foxN = [], _foxS = []; private float[] _foxMidX = [], _foxMidZ = []; private byte[] _digState = [];
    /// <summary>By man (squad * _foxSize + slot): the piece his place is on (index into his squad's pieces, -1 none) and how far along it (metres).</summary>
    private int[] _foxPiece = []; private float[] _foxAt = []; private int _foxSize;
    [Save.Made("found from the numbers when first asked")] private int _trenchKind = -2;

    private int TrenchKind() => _trenchKind == -2 ? _trenchKind = BuildingKind("trench_line") : _trenchKind;

    private void FoxArrays()
    {
        var size = 1; for (var k = 0; k < Infantry; k++) size = Math.Max(size, _squads[k].PostX.Length);
        if (_digState.Length >= Infantry && _foxSize >= size) return; var n = Infantry;
        _foxN = new int[n * FoxMost]; _foxS = new int[n * FoxMost]; _foxMidX = new float[n]; _foxMidZ = new float[n]; _digState = new byte[n]; _foxSize = size;
        _foxPiece = new int[n * size]; _foxAt = new float[n * size]; Array.Fill(_foxN, -1); Array.Fill(_foxS, -1); Array.Fill(_foxPiece, -1);
    }

    /// <summary>The building in that slot if it is still the one of that number. Any thread.</summary>
    private Structure? HeldBuilding(int number, int slot) { var all = _w!.Buildings; return number >= 0 && (uint)slot < (uint)all.Count && all[slot].Number == number && !all[slot].Ruin ? all[slot] : null; }
    private Structure? Hole(int g, int j) => HeldBuilding(_foxN[g * FoxMost + j], _foxS[g * FoxMost + j]);
    /// <summary>The squad is digging its trench now (the cover look leaves it alone).</summary>
    private bool HasFox(int g) => (uint)g < (uint)_digState.Length && _digState[g] != 0;

    /// <summary>How fast one man digs, in the labour's team units: digIn.manMetre seconds a metre of trench (a line's work is team-seconds: 4 men a team).</summary>
    private float FoxRate(Structure s) => KindOf(s).Seconds / MathF.Max(1, _d.DigIn.ManMetre) * 4;

    // ---- Who may, and the panel's question

    /// <summary>The living men of a squad (able, or down and not dead), not told alone: what the trench is sized by.</summary>
    private int Living(Squad q) { var n = 0; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Gone && b.Act != Act.Dead && b.Alive && !IsAlone(i)) n++; } return n; }

    private const string DigNoEngineer = "Needs the squad's engineer", DigNoWar = "Only in a war", DigTooMany = "Too many trenches", DigNowhere = "Can't dig here", DigDone = "Already dug in";

    /// <summary>IWar.CanEntrench: may this squad (or the man picked, Order.Man) dig in where it stands, and if not why (the panel's words). Reads only (the window asks).</summary>
    public (bool Can, string Why) CanEntrench(in Told o)
    {
        if (_w is null) return (false, DigNoWar); if ((uint)o.Group >= (uint)Infantry) return (false, "");
        var q = _squads[o.Group]; if (q.Trade is not (Trade.Soldiers or Trade.Engineers) || Standing(q) == 0) return (false, "");
        if (TrenchKind() < 0) return (false, DigNowhere);
        if (o.Man >= 0) { var i = SlotOf(o.Man); if (i < 0 || !_b[i].Able) return (false, ""); return LoneFits(i, out _, out _) ? (true, "") : (false, DigNowhere); }
        var men = Living(q); if (men >= 2 && q.Trade == Trade.Soldiers && EngineerOf(q) < 0) return (false, DigNoEngineer);
        if (CountFox() >= _d.DigIn.Most) return (false, DigTooMany);
        Span<Vector2> a = stackalloc Vector2[FoxMost], b = stackalloc Vector2[FoxMost]; var n = PlanTrench(q, men, a, b, out var why);
        return n > 0 ? (true, "") : (false, why);
    }

    /// <summary>Pieces of our dug-in trenches being dug now (squads' and lone men's).</summary>
    private int CountFox() { var n = 0; var all = _w!.Buildings; for (var k = 0; k < all.Count; k++) { var s = all[k]; if (s.Fox >= 0 && !s.Ruin) n++; } return n; }

    // ---- The order

    /// <summary>The squad digs in where it stands, in its formation's shape (Obey, one thread). A squad with nothing to dig, no engineer or no room: nothing (the panel said why).</summary>
    private void Entrench(Squad q)
    {
        if (_w is null || TrenchKind() < 0) return; FoxArrays(); var g = q.I; Forget(g); var men = Living(q); if (men == 0) return;
        if (men >= 2 && q.Trade == Trade.Soldiers && EngineerOf(q) < 0 || q.Trade is not (Trade.Soldiers or Trade.Engineers) || q.Truck >= 0 || q.Enter >= 0) return; // board q22
        var room = _d.DigIn.Most - CountFox(); if (room <= 0) return;
        var walking = q.Order != Order.Hold; if (walking) { Halt(q); q.Player = true; } // walking (or on the commander's watch): they stop and dig where they are
        FrameHere(q, walking);
        Span<Vector2> a = stackalloc Vector2[FoxMost], b = stackalloc Vector2[FoxMost]; var n = Math.Min(PlanTrench(q, men, a, b, out _), room); if (n == 0) return;
        var kind = TrenchKind(); var (mx, mz) = PostMiddle(q); var mid = new Vector2(mx, mz); var put = 0;
        for (var j = 0; j < n; j++)
        {
            if (!Room()) break; var len = Vector2.Distance(a[j], b[j]); if (len < 0.5f) continue; var dir = (b[j] - a[j]) / len; var c = (a[j] + b[j]) / 2;
            var s = Place(kind, c.X, c.Y, MathF.Atan2(dir.X, dir.Y), 0); if (s is null) break; s.Long = len; s.Fox = g; s.FoxMan = -1; s.Why = ""; s.Asked = false; Pieces(s);
            var k = StretchCount(s); for (var m = 0; m < k; m++) { var (t0, t1) = StretchSpan(s, m); if (Vector2.DistanceSquared(LinePoint(s, t1, 0), mid) < Vector2.DistanceSquared(LinePoint(s, t0, 0), mid)) s.FromEnd |= 1UL << m; } // dug from the squad's middle outward
            _foxN[g * FoxMost + put] = s.Number; _foxS[g * FoxMost + put] = s.Slot; put++;
        }
        if (put == 0) return;
        _foxMidX[g] = mx; _foxMidZ[g] = mz; _digState[g] = 1; GivePlaces(q, g, men);
        if (q.Trade == Trade.Engineers) { q.Hand = 2; q.Site = -1; } // B6b critic: an Engineer team stays on its trench until it is dug, never off to other jobs
        _w.CoverVersion++;
    }

    /// <summary>The formation's shape stands where the men are: told while walking (B6: they form up round their middle now), or when the shape kept is far from them.</summary>
    private void FrameHere(Squad q, bool walking)
    {
        if (q.FrameShape == 0) return; float sx = 0, sz = 0; var m = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !IsAlone(i)) { sx += _b[i].X; sz += _b[i].Z; m++; } if (m == 0) return;
        var here = new Vector2(sx / m, sz / m); var shape = (Formation)(q.FrameShape - 1); var on = new Vector2(q.AlongX, q.AlongZ);
        var mid = shape == Formation.Column ? new Vector2(q.FrameX, q.FrameZ) - on * (q.FrameLong / 2) : new Vector2(q.FrameX, q.FrameZ); // a column's frame is its head
        if (!walking && Vector2.Distance(mid, here) < 15 || q.Band >= 0 && !walking) return; var d = here - mid; q.FrameX += d.X; q.FrameZ += d.Y;
    }

    /// <summary>A squad digging in was told something else (Obey, before it is carried out). Hold keeps them at it; a move to where they stand (a formation change) digs again in
    /// the new shape once they hold; anything else: they leave.</summary>
    private void DigLeave(Squad q, in Told o)
    {
        var g = q.I; if (!HasFox(g) || o.Kind is OrderKind.Hold or OrderKind.Face or OrderKind.Entrench) return; var (mx, mz) = PostMiddle(q);
        var again = o.Kind is OrderKind.Move or OrderKind.Attack && o.What != 2 && !o.Force && (o.X - mx) * (o.X - mx) + (o.Z - mz) * (o.Z - mz) < 6 * 6 && _digState[g] == 1;
        Forget(g); if (again) _digState[g] = 2;
    }

    /// <summary>After Hold (H) while digging: everyone back to his place in the trench.</summary>
    private void DigPostsAgain(Squad q) { var g = q.I; if (!HasFox(g) || _digState[g] != 1) return; for (var i = 0; i < q.Count; i++) PostAtPlace(q, g, i); }

    // ---- The shape

    /// <summary>The trench's pieces for squad q with men living men (a, b: the ends of each), in the shape of its last formation, cut where the ground won't take it or our trench is dug
    /// already, its open ends joined to trench near. 0: nothing to dig, and why. Reads only.</summary>
    private int PlanTrench(Squad q, int men, Span<Vector2> a, Span<Vector2> b, out string why)
    {
        why = DigNowhere; var g = q.I; var di = _d.DigIn; var ts = MathF.Max(0.5f, _d.Commands.TrenchSpace);
        Span<Vector2> sa = stackalloc Vector2[PathMost], sb = stackalloc Vector2[PathMost]; Span<byte> joint = stackalloc byte[PathMost]; var segs = 0; var closed = false;
        if (men <= 1)
        {
            // A squad down to one man: his foxhole, across the way he faces, him in the middle (board q23).
            var i = FirstAble(q); if (i < 0) return 0; ref var m = ref _b[i]; var yaw = float.IsNaN(q.PostYaw[m.Slot]) ? m.Yaw : q.PostYaw[m.Slot];
            var across = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)); var half = MathF.Max(0.5f, di.Foxhole) / 2; sa[0] = new Vector2(m.X, m.Z) - across * half; sb[0] = new Vector2(m.X, m.Z) + across * half; joint[0] = 0; segs = 1;
        }
        else
        {
            Span<Vector2> v = stackalloc Vector2[PathMost]; var vn = PathOf(q, men, v, out closed, out var first, out var total, out _, out _); if (vn < 2) return 0;
            var len = PathLength(v[..vn], closed); var (t0, t1) = SquadRange(len, closed, first, Math.Min(men, total - first), total, ts);
            segs = Segments(v[..vn], closed, t0, t1, len, sa, sb, joint);
        }
        // Cut: where it is dug already, or the ground won't take it.
        var n = 0; var anyDug = false; var anyBlocked = false; var kind = TrenchKind();
        for (var s = 0; s < segs && n < a.Length - 2; s++)
        {
            var A = sa[s]; var B = sb[s]; var len = Vector2.Distance(A, B); if (len < 0.3f) continue; var dir = (B - A) / len; var cells = Math.Clamp((int)MathF.Ceiling(len), 1, 400); var step = len / cells;
            var runFrom = -1; byte before = 0; // the state of the cell before the run: 1 dug
            for (var c = 0; c <= cells; c++)
            {
                byte st = 2; // 0 ok, 1 dug, 2 blocked (past the end: blocked)
                if (c < cells)
                {
                    var p = A + dir * ((c + 0.5f) * step); var e0 = p - dir * (step / 2); var e1 = p + dir * (step / 2);
                    if (IsDug(p.X, p.Y)) st = 1; else if (!OnOutline(p, 0.6f, g) && CanBuild(new Told(OrderKind.Build, -1, e0.X, e0.Y, e1.X, e1.Y, What: kind)).Can) st = 0;
                    if (st == 1) anyDug = true; else if (st == 2) anyBlocked = true;
                }
                if (st == 0 && runFrom < 0) { runFrom = c; before = c == 0 ? (byte)0 : PrevState(A, dir, step, c - 1); continue; }
                if (st != 0 && runFrom >= 0)
                {
                    var from = runFrom * step; var to = c * step; if (before == 1) from -= 0.3f; else if (runFrom == 0 && (joint[s] & 1) != 0) from -= 0.4f; // into the dug trench; past a corner so the floors meet
                    if (c < cells && st == 1) to += 0.3f; else if (c == cells && (joint[s] & 2) != 0) to += 0.4f;
                    if (to - from >= 0.8f && n < a.Length - 2) { a[n] = A + dir * from; b[n] = A + dir * to; n++; } runFrom = -1;
                }
            }
        }
        if (n == 0) { why = anyDug && !anyBlocked ? DigDone : DigNowhere; return 0; }
        if (men > 1 && !closed) n = SplitMiddle(q, a, b, n); // dug from the middle outward: the piece under the middle is two, each begun there
        if (men > 1) n = LinkEnds(g, a, b, n, closed);
        why = ""; return n;
    }

    /// <summary>An outline still to dig lies within r of p (the commander's lines, or any other; never squad g's own pieces): no trench is laid over it. Reads only.</summary>
    private bool OnOutline(Vector2 p, float r, int g) { var all = _w!.Buildings; for (var k = 0; k < all.Count; k++) { var s = all[k]; if (s.Long > 0 && s.Built < 1 && !s.Ruin && s.Side == Side.Humans && s.Fox != g && JobDistance(s, p) < r) return true; } return false; }

    private byte PrevState(Vector2 a, Vector2 dir, float step, int c) { var p = a + dir * ((c + 0.5f) * step); return IsDug(p.X, p.Y) ? (byte)1 : (byte)2; }

    private int FirstAble(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && !IsAlone(i)) return i; return -1; }

    /// <summary>The corners of the squad's formation shape (Squad.Frame*), for men living men; a ring is closed. first, total: its places in the shape (a band's shape holds every
    /// member's); centre: a ring's middle or a line's; face: the way the men face (zero: a ring, outward). No frame (per-man posts): a line through where the men's posts are.</summary>
    private int PathOf(Squad q, int men, Span<Vector2> v, out bool closed, out int first, out int total, out Vector2 centre, out Vector2 face)
    {
        var c = _d.Commands; var st = _d.Steady; var ts = MathF.Max(0.5f, c.TrenchSpace); closed = false; first = 0; total = Math.Max(1, men);
        if (q.Band >= 0 && q.FrameMen > men) { total = q.FrameMen; first = Math.Clamp(q.FrameFirst, 0, Math.Max(0, total - 1)); }
        var shape = q.FrameShape == 0 ? Formation.Line : (Formation)(q.FrameShape - 1); centre = new Vector2(q.FrameX, q.FrameZ);
        var along = new Vector2(q.AlongX, q.AlongZ); along = along.LengthSquared() < 1e-4f ? new Vector2(1, 0) : Vector2.Normalize(along); face = new Vector2(MathF.Sin(q.FrameFace), MathF.Cos(q.FrameFace)); var ext = MathF.Max(0, q.FrameLong);
        if (q.FrameShape == 0 || !float.IsFinite(centre.X + centre.Y + ext))
        {
            // No frame: the best line through the men's posts.
            float sx = 0, sz = 0; var m = 0; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { sx += q.PostX[i]; sz += q.PostZ[i]; m++; } if (m == 0) return 0; centre = new Vector2(sx / m, sz / m);
            float xx = 0, xz = 0, zz = 0; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { float dx = q.PostX[i] - centre.X, dz = q.PostZ[i] - centre.Y; xx += dx * dx; xz += dx * dz; zz += dz * dz; }
            var ang = 0.5f * MathF.Atan2(2 * xz, xx - zz); along = new Vector2(MathF.Cos(ang), MathF.Sin(ang)); float lo = 0, hi = 0;
            for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { var t = Vector2.Dot(new Vector2(q.PostX[i], q.PostZ[i]) - centre, along); lo = MathF.Min(lo, t); hi = MathF.Max(hi, t); }
            centre += along * ((lo + hi) / 2); ext = hi - lo; shape = Formation.Line; var yaw = float.IsNaN(q.Face) ? q.Arc : q.Face; face = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
            if (MathF.Abs(Vector2.Dot(face, along)) > 0.9f) face = new Vector2(along.Y, -along.X);
        }
        switch (shape)
        {
            case Formation.Ring:
            {
                var r = MathF.Max(1, ext); var most = Math.Min(v.Length - 1, 48); var k = Math.Clamp((int)MathF.Ceiling(MathF.Tau * r / MathF.Max(1, _d.DigIn.RingSide)), 3, most); closed = true; face = Vector2.Zero;
                for (var j = 0; j < k; j++) { var t = j * MathF.Tau / k; v[j] = centre + new Vector2(MathF.Sin(t), MathF.Cos(t)) * r; } return k;
            }
            case Formation.Column:
            {
                var on = along; var len = MathF.Max(ext, (total - 1) * ts) + ts; v[0] = centre + on * (ts / 2); v[1] = centre - on * (len - ts / 2); face = on; return 2;
            }
            default:
            {
                var row = total; if (total > 1 && ext / (total - 1) < st.Tight - 1e-3f) row = Math.Max(1, (int)(ext / MathF.Max(0.1f, st.Tight)) + 1); var rows = (total + row - 1) / row;
                if (rows <= 1) { var l = MathF.Max(ext, (total - 1) * ts); v[0] = centre - along * (l / 2 + ts / 2); v[1] = centre + along * (l / 2 + ts / 2); return 2; }
                var gap = row > 1 ? ext / (row - 1) : 0; var back = MathF.Max(2.5f, gap * 0.8f); var n = 0;
                for (var r = 0; r < rows && n + 2 <= v.Length; r++)
                {
                    var inRow = r == rows - 1 ? total - r * row : row; var half = MathF.Max((inRow - 1) * gap, (inRow - 1) * ts) / 2 + ts / 2; var mid = centre - face * (r * back);
                    var l0 = mid - along * half; var r0 = mid + along * half; if ((r & 1) == 0) { v[n++] = l0; v[n++] = r0; } else { v[n++] = r0; v[n++] = l0; } // one zigzag: each row joined to the next at alternate ends
                }
                return n;
            }
        }
    }

    private static float PathLength(ReadOnlySpan<Vector2> v, bool closed) { var l = 0f; for (var j = 1; j < v.Length; j++) l += Vector2.Distance(v[j - 1], v[j]); if (closed && v.Length > 2) l += Vector2.Distance(v[^1], v[0]); return l; }

    /// <summary>The metre along a shape of length len where place k of total stands (a ring's start at its first corner).</summary>
    private static float PlaceMetre(float len, bool closed, int k, int total, float ts) => closed ? len * k / Math.Max(1, total) : total <= 1 ? len / 2 : MathF.Min(ts / 2, len / 2) + MathF.Max(0, len - ts) * k / (total - 1);

    /// <summary>The part of the shape that is this squad's: its places first .. first + n - 1, half a place beyond each end. Its whole length when it holds every place.</summary>
    private static (float, float) SquadRange(float len, bool closed, int first, int n, int total, float ts)
    {
        if (first == 0 && n >= total) return (0, len); var last = first + Math.Max(1, n) - 1; var half = closed ? len / Math.Max(1, total) / 2 : ts / 2;
        var a = PlaceMetre(len, closed, first, total, ts) - half; var b = PlaceMetre(len, closed, last, total, ts) + half; return closed ? (a, b) : (MathF.Max(0, a), MathF.Min(len, b));
    }

    /// <summary>A point on the shape at metre t (a ring wraps), and which way it runs there.</summary>
    private static Vector2 PathPoint(ReadOnlySpan<Vector2> v, bool closed, float t, out Vector2 dir)
    {
        var len = PathLength(v, closed); if (closed && len > 0) { t %= len; if (t < 0) t += len; }
        var edges = closed ? v.Length : v.Length - 1; dir = new Vector2(1, 0);
        for (var j = 0; j < edges; j++)
        {
            var p = v[j]; var q = v[(j + 1) % v.Length]; var l = Vector2.Distance(p, q); if (l < 1e-4f) continue; dir = (q - p) / l;
            if (t <= l || j == edges - 1) return p + dir * Math.Clamp(t, 0, l); t -= l;
        }
        return v[0];
    }

    /// <summary>The straight pieces of the shape from metre t0 to t1 (a ring may wrap past its start), long lines cut at builders.longest. joint: a bit 1 when a piece's start is a
    /// corner shared with the piece before, 2 when its end is one with the next. How many.</summary>
    private int Segments(ReadOnlySpan<Vector2> v, bool closed, float t0, float t1, float len, Span<Vector2> sa, Span<Vector2> sb, Span<byte> joint)
    {
        var whole = closed && t1 - t0 >= len - 1e-3f; var n = 0; var longest = MathF.Max(4, _d.Builders.Longest); var edges = closed ? v.Length : v.Length - 1;
        if (whole)
        {
            for (var j = 0; j < edges && n < sa.Length; j++) { sa[n] = v[j]; sb[n] = v[(j + 1) % v.Length]; joint[n] = 3; n++; }
            return SplitLong(sa, sb, joint, n, longest);
        }
        // Walk the edges (twice round a ring, for a range past its start), keeping the parts inside [t0, t1].
        var at = closed && t0 < 0 ? -len : 0f; var rounds = closed ? 3 : 1;
        for (var r = 0; r < rounds; r++)
            for (var j = 0; j < edges && n < sa.Length; j++)
            {
                var p = v[j]; var q = v[(j + 1) % v.Length]; var l = Vector2.Distance(p, q); var e0 = at; var e1 = at + l; at = e1; if (l < 1e-4f) continue;
                var lo = MathF.Max(e0, t0); var hi = MathF.Min(e1, t1); if (hi - lo < 0.05f) continue; var dir = (q - p) / l;
                sa[n] = p + dir * (lo - e0); sb[n] = p + dir * (hi - e0); joint[n] = (byte)((lo <= e0 + 1e-3f && lo > t0 + 1e-3f ? 1 : 0) | (hi >= e1 - 1e-3f && hi < t1 - 1e-3f ? 2 : 0)); n++;
            }
        return SplitLong(sa, sb, joint, n, longest);
    }

    private static int SplitLong(Span<Vector2> sa, Span<Vector2> sb, Span<byte> joint, int n, float longest)
    {
        for (var s = 0; s < n; s++)
        {
            var l = Vector2.Distance(sa[s], sb[s]); if (l <= longest || n >= sa.Length) continue; var m = (sa[s] + sb[s]) / 2;
            for (var k = n; k > s + 1; k--) { sa[k] = sa[k - 1]; sb[k] = sb[k - 1]; joint[k] = joint[k - 1]; }
            sa[s + 1] = m; sb[s + 1] = sb[s]; joint[s + 1] = (byte)(1 | joint[s] & 2); sb[s] = m; joint[s] = (byte)(joint[s] & 1 | 2); n++; s--;
        }
        return n;
    }

    /// <summary>The piece that runs under the squad's middle becomes two, meeting there, so each is dug from the middle outward (B6: the middle place first).</summary>
    private int SplitMiddle(Squad q, Span<Vector2> a, Span<Vector2> b, int n)
    {
        if (n >= a.Length - 2) return n; var (mx, mz) = PostMiddle(q); var mid = new Vector2(mx, mz); var best = -1; var bd = 3f; var bt = 0f;
        for (var j = 0; j < n; j++) { var l = Vector2.Distance(a[j], b[j]); if (l < 4) continue; var dir = (b[j] - a[j]) / l; var t = Math.Clamp(Vector2.Dot(mid - a[j], dir), 1.5f, l - 1.5f); var d = Vector2.Distance(a[j] + dir * t, mid); if (d < bd) { bd = d; best = j; bt = t; } }
        if (best < 0) { var bl = 4f; for (var j = 0; j < n; j++) { var l = Vector2.Distance(a[j], b[j]); if (l > bl) { bl = l; best = j; bt = l / 2; } } if (best < 0) return n; } // nothing under the middle: the longest, at its middle
        var d0 = Vector2.Normalize(b[best] - a[best]); var c = a[best] + d0 * bt; a[n] = c - d0 * 0.4f; b[n] = b[best]; b[best] = c + d0 * 0.4f; return n + 1;
    }

    /// <summary>B6 4 (the owner: "it links with nearby squads' trenches"): each open end of the new trench that comes within digIn.joinNear of another of our trench lines (dug, or
    /// another squad's being dug; not a lone man's foxhole, not an outline nobody started) reaches it: its last piece bends onto it if that turns it by at most digIn.joinTurn
    /// degrees, else a short joining piece is laid; never across another line. A ring: from its corner nearest such a line.</summary>
    private int LinkEnds(int g, Span<Vector2> a, Span<Vector2> b, int n, bool closed)
    {
        var di = _d.DigIn; if (di.JoinNear <= 0 || n == 0) return n;
        if (closed)
        {
            var best = di.JoinNear; var from = Vector2.Zero; var to = Vector2.Zero; Structure? at = null;
            for (var j = 0; j < n; j++) if (NearLine(a[j], g, best, out var p, out var s, out var d)) { best = d; from = a[j]; to = p; at = s; }
            if (at is not null && n < a.Length && Vector2.Distance(from, to) > 0.5f && !Crosses(from, to, at)) { var dir = Vector2.Normalize(to - from); a[n] = from - dir * 0.3f; b[n] = to + dir * 0.3f; if (JoinFits(a[n], b[n])) n++; }
            return n;
        }
        // The open ends: the end of a piece no other piece meets.
        var count = n;
        for (var j = 0; j < count; j++)
            for (var e = 0; e < 2; e++)
            {
                var end = e == 0 ? a[j] : b[j]; var inner = e == 0 ? b[j] : a[j]; var meets = false;
                for (var k = 0; k < count && !meets; k++) if (k != j && (Vector2.DistanceSquared(a[k], end) < 1 || Vector2.DistanceSquared(b[k], end) < 1)) meets = true;
                if (meets || !NearLine(end, g, di.JoinNear, out var p, out var s, out _) || Vector2.Distance(end, p) < 0.5f) continue;
                var was = Vector2.Normalize(end - inner); var now = p - inner; var nl = now.Length(); if (nl < 0.5f) continue; now /= nl;
                var turn = MathF.Acos(Math.Clamp(Vector2.Dot(was, now), -1, 1)) * 180 / MathF.PI;
                if (turn <= di.JoinTurn && !Crosses(inner, p, s)) { var moved = p + now * 0.3f; if (JoinFits(inner, moved)) { if (e == 0) a[j] = moved; else b[j] = moved; continue; } } // the end bends onto it
                if (n < a.Length && !Crosses(end, p, s)) { var dir = Vector2.Normalize(p - end); a[n] = end - dir * 0.3f; b[n] = p + dir * 0.3f; if (JoinFits(a[n], b[n])) n++; } // a short joining piece
            }
        return n;
    }

    /// <summary>The ground takes a piece from a to b, but for its last 0.6 m (that runs into the trench it joins, dug already).</summary>
    private bool JoinFits(Vector2 a, Vector2 b) { var l = Vector2.Distance(a, b); if (l < 1.2f) return true; var e = a + (b - a) * ((l - 0.6f) / l); return CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, e.X, e.Y, What: TrenchKind())).Can; }

    /// <summary>The nearest point within reach of p on another of our trench lines that a trench may join: dug (some of it laid), or another squad's trench being dug; never squad g's
    /// own, a lone man's foxhole, or an outline nobody has begun. Reads only.</summary>
    private bool NearLine(Vector2 p, int g, float reach, out Vector2 at, out Structure? line, out float dist)
    {
        at = default; line = null; dist = reach; var all = _w!.Buildings;
        for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.Side != Side.Humans || s.Ruin || s.Long <= 0 || s.FoxMan >= 0 || s.Fox == g || KindOf(s).Does != Purpose.Trench || s.Laid <= 0 && s.Fox < 0) continue;
            var t = Metre(s, p.X, p.Y); var c = LinePoint(s, t, 0); var d = Vector2.Distance(c, p); if (d < dist) { dist = d; at = c; line = s; }
        }
        return line is not null;
    }

    /// <summary>The piece from a to b would cross one of our trench lines other than but (a lone man's foxhole counts).</summary>
    private bool Crosses(Vector2 a, Vector2 b, Structure? but)
    {
        var all = _w!.Buildings;
        for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s == but || s.Side != Side.Humans || s.Ruin || s.Long <= 0 || KindOf(s).Does != Purpose.Trench) continue; var p = LineStart(s); var q = p + Along(s) * s.Long;
            if (SegmentsCross(a, b, p, q)) return true;
        }
        return false;
    }

    private static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
        var r = b - a; var s = d - c; var den = Cross(r, s); if (MathF.Abs(den) < 1e-6f) return false; var t = Cross(c - a, s) / den; var u = Cross(c - a, r) / den;
        return t > 0.05f && t < 0.95f && u > 0.02f && u < 0.98f;
    }

    // ---- Places

    /// <summary>Every living man of the squad takes his place in its new trench: his place in the formation's shape, on the nearest piece laid, facing the formation's way.</summary>
    private void GivePlaces(Squad q, int g, int men)
    {
        var ts = MathF.Max(0.5f, _d.Commands.TrenchSpace); Span<Vector2> v = stackalloc Vector2[PathMost]; var closed = false; var first = 0; var total = 1; var centre = Vector2.Zero; var face = Vector2.Zero; var vn = 0; var len = 0f;
        if (men > 1) { vn = PathOf(q, men, v, out closed, out first, out total, out centre, out face); len = vn >= 2 ? PathLength(v[..vn], closed) : 0; }
        var rank = 0;
        for (var i = 0; i < q.Count; i++)
        {
            var m = g * _foxSize + i; _foxPiece[m] = -1; ref var b = ref _b[q.First + i]; if (b.Gone || !b.Alive || IsAlone(q.First + i)) continue;
            Vector2 want; var look = face;
            if (vn >= 2) { want = PathPoint(v[..vn], closed, PlaceMetre(len, closed, first + rank, total, ts), out _); if (closed) { var o = want - centre; look = o.LengthSquared() > 1e-4f ? Vector2.Normalize(o) : new Vector2(0, 1); } }
            else { want = new Vector2(b.X, b.Z); var yaw = float.IsNaN(q.PostYaw[i]) ? b.Yaw : q.PostYaw[i]; look = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw)); }
            rank++;
            var best = -1; var bt = 0f; var bd = float.MaxValue;
            for (var j = 0; j < FoxMost; j++) { if (Hole(g, j) is not { } h) continue; var t = Metre(h, want.X, want.Y); var d = Vector2.DistanceSquared(LinePoint(h, t, 0), want); if (d < bd) { bd = d; best = j; bt = t; } }
            if (best < 0) continue; _foxPiece[m] = best; _foxAt[m] = bt; if (look != Vector2.Zero) q.PostYaw[i] = MathF.Atan2(look.X, look.Y); PostAtPlace(q, g, i);
        }
        if (face != Vector2.Zero && !closed) q.Face = MathF.Atan2(face.X, face.Y); q.Anchor = -1;
    }

    /// <summary>Man i's post is his place in the trench.</summary>
    private void PostAtPlace(Squad q, int g, int i)
    {
        var m = g * _foxSize + i; if ((uint)m >= (uint)_foxPiece.Length || _foxPiece[m] < 0 || Hole(g, _foxPiece[m]) is not { } h) return; var p = LinePoint(h, _foxAt[m], 0);
        q.PostX[i] = p.X; q.PostZ[i] = p.Y; q.PostNode[i] = -1;
    }

    /// <summary>A man of the squad without a place (back from the hospital, or no longer told alone) takes a free one along its trench: trenchSpace from everyone else's.</summary>
    private void LatePlaces(Squad q, int g)
    {
        var ts = MathF.Max(0.5f, _d.Commands.TrenchSpace);
        for (var i = 0; i < q.Count; i++)
        {
            var m = g * _foxSize + i; ref var b = ref _b[q.First + i]; if (_foxPiece[m] >= 0 || !b.Able || IsAlone(q.First + i)) continue; var best = -1; var bt = 0f; var bd = float.MaxValue; var me = new Vector2(b.X, b.Z);
            for (var j = 0; j < FoxMost; j++)
            {
                if (Hole(g, j) is not { } h) continue;
                for (var t = 0.5f; t <= h.Long - 0.5f; t += ts)
                {
                    var p = LinePoint(h, t, 0); var free = true;
                    for (var o = 0; o < q.Count && free; o++) { var mo = g * _foxSize + o; if (o == i || _foxPiece[mo] < 0 || !_b[q.First + o].Alive || Hole(g, _foxPiece[mo]) is not { } ho) continue; if (Vector2.DistanceSquared(LinePoint(ho, _foxAt[mo], 0), p) < ts * ts * 0.8f) free = false; }
                    var d = Vector2.DistanceSquared(p, me); if (free && d < bd) { bd = d; best = j; bt = t; }
                }
            }
            if (best < 0) continue; _foxPiece[m] = best; _foxAt[m] = bt; PostAtPlace(q, g, i);
        }
    }

    // ---- Digging

    /// <summary>A man of a squad digging in, at his place in its trench (his own thinking; any thread, writes only his task). While his place isn't dug he works at the dig front of its
    /// stretch, beside the others there; once it is, he digs on from his place until his piece is done. False: nothing to dig for him (he holds his post).</summary>
    private bool FoxDig(ref Body b, ref Task t, Squad q)
    {
        if (b.Job == BodyJob.Entrenching) b.Job = BodyJob.None; // the hover's word (rts-ui draws it): set again below while he digs
        var g = q.I; if ((uint)g >= (uint)_digState.Length || _digState[g] != 1 || q.Truck >= 0 || q.Near > 0 || q.Order != Order.Hold) return false;
        var m = g * _foxSize + b.Slot; if ((uint)m >= (uint)_foxPiece.Length) return false; var j = _foxPiece[m]; if (j < 0 || Hole(g, j) is not { } h || h.Built >= 1) return false;
        var at = _foxAt[m]; Vector2 spot;
        if (CoversAt(h, at)) spot = LinePoint(h, at, 0); // round 2 fix: in a foxhole scooped deep enough he digs on from his place in it, as from a laid piece
        else
        {
            var k = StretchOfMetre(h, at); var rank = 0; var count = 0;
            for (var o = 0; o < q.Count; o++) { var mo = g * _foxSize + o; if (_foxPiece[mo] != j || !_b[q.First + o].Able || StretchOfMetre(h, _foxAt[mo]) != k || CoversAt(h, _foxAt[mo])) continue; if (o < b.Slot) rank++; count++; }
            var side = MathF.Max(0.5f, _d.Builders.DigSide); spot = LinePoint(h, ManMetre(h, k, rank, Math.Max(1, count), false), (rank & 1) == 0 ? side : -side);
        }
        if (Vector2.DistanceSquared(spot, new Vector2(b.X, b.Z)) > 90 * 90) return false;
        t.Duty = Duty.Build; t.Other = h.Slot; t.X = spot.X; t.Z = spot.Y; t.Node = -1; t.Way = 0; b.Job = BodyJob.Entrenching; b.JobOf = 0; return true;
    }

    /// <summary>Once a second, one thread, from the war's step: squads that left drop what is unfinished; done trenches become plain trench; a squad that re-formed on the spot digs
    /// again in its new shape; lone men's foxholes (BattleSim.War.DigInLone.cs).</summary>
    internal void StepDigIn()
    {
        if (_w is null || TrenchKind() < 0) return; FoxArrays(); StepLone();
        for (var g = 0; g < Infantry; g++)
        {
            var state = _digState[g]; if (state == 0) continue; var q = _squads[g];
            if (q.Able == 0 || q.Truck >= 0 || q.Enter >= 0) { Forget(g); continue; }
            if (state == 2) { if (q.Order == Order.Hold) { _digState[g] = 0; Entrench(q); } continue; } // re-formed: dig in the new shape (what is dug stays, the rest is laid again)
            var (mx, mz) = PostMiddle(q); if ((mx - _foxMidX[g]) * (mx - _foxMidX[g]) + (mz - _foxMidZ[g]) * (mz - _foxMidZ[g]) > 6 * 6 || q.Order is Order.FallBack or Order.Counter) { Forget(g); continue; } // sent elsewhere
            var done = true; var any = false; for (var j = 0; j < FoxMost; j++) { if (Hole(g, j) is not { } h) continue; any = true; if (h.Built < 1) done = false; }
            if (!any) { Forget(g); continue; }
            if (done) { Done(g); continue; }
            LatePlaces(q, g);
        }
    }

    /// <summary>Everything is dug: plain trench from now on, anyone may use it. The men keep their places in it; an Engineer team is free again after a while (Hand 1).</summary>
    private void Done(int g)
    {
        for (var j = 0; j < FoxMost; j++) { var at = g * FoxMost + j; if (Hole(g, j) is { } h) h.Fox = -1; _foxN[at] = _foxS[at] = -1; }
        _foxPiece.AsSpan(g * _foxSize, _foxSize).Fill(-1); _digState[g] = 0; var q = _squads[g]; if (q.Trade == Trade.Engineers && q.Hand == 2) { q.Hand = 1; q.Since = _tick; } _w!.CoverVersion++;
    }

    /// <summary>The squad left (or is gone): what is laid of each unfinished piece stays as finished trench (its ground is cut already, so it is not cut again); the rest goes.
    /// Finished pieces stay as plain trench. It digs nothing more here.</summary>
    private void Forget(int g)
    {
        if ((uint)g >= (uint)_digState.Length) return; var any = false;
        for (var j = 0; j < FoxMost; j++) { var at = g * FoxMost + j; if (Hole(g, j) is { } h) { any = true; if (h.Built < 1) KeepLaid(h); else h.Fox = -1; } _foxN[at] = _foxS[at] = -1; }
        _foxPiece.AsSpan(g * _foxSize, _foxSize).Fill(-1); _digState[g] = 0; var q = _squads[g]; if (q.Trade == Trade.Engineers && q.Hand == 2) q.Hand = 1; if (any) _w!.CoverVersion++;
    }

    /// <summary>An unfinished dug-in piece is given up: each run of laid ground becomes its own finished trench line (laid already: the ground isn't cut twice); the piece goes quietly.</summary>
    private void KeepLaid(Structure h)
    {
        var kind = h.Kind; var n = StretchCount(h); var from = -1f; var to = -1f; var yaw = h.Yaw;
        for (var k = 0; k <= n; k++)
        {
            float lo = 0, hi = 0; var have = k < n && LaidSpan(h, k, out lo, out hi);
            if (have && from >= 0 && lo <= to + 0.05f) { to = hi; continue; } // goes on from the run before
            if (from >= 0 && to - from >= 0.8f) { var a = LinePoint(h, from, 0); var b = LinePoint(h, to, 0); var c = (a + b) / 2; if (Place(kind, c.X, c.Y, yaw, 0) is { } s) { s.Long = to - from; s.Why = ""; s.Asked = false; Laid(s); } }
            from = have ? lo : -1; to = have ? hi : -1;
        }
        Wreck(h, quiet: true);
    }

    /// <summary>A line whose ground is cut already: finished, every stretch counted laid, without cutting it again.</summary>
    private void Laid(Structure s)
    {
        Pieces(s); var n = StretchCount(s); for (var k = 0; k < n; k++) { var (a, b) = StretchSpan(s, k); s.Got![k] = s.Put![k] = b - a; s.Dug |= 1UL << k; } s.Laid = s.Long; s.Built = 1; s.Version++; s.Fox = -1; s.FoxMan = -1;
    }
}
