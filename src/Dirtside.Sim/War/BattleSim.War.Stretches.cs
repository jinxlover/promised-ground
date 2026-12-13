using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>Build 5 (builders W2, item 6): how a line of length long is cut into stretches. Pure numbers, shared by the rules and the picture (WarBar, FenceDraw).
/// A line is cut every step metres (war.json builders.lineStep); a leftover shorter than least (builders.stretchLeast) joins the stretch before it; never more than
/// <see cref="Structure.Stretches"/> (a longer line has longer stretches). A line shorter than one step is one stretch.</summary>
public static class LineStretches
{
    public const int Most = 64;

    /// <summary>The length of each stretch but the last.</summary>
    public static float Step(float length, float step) { step = MathF.Max(1, step); return length / step > Most ? length / Most : step; }

    /// <summary>How many stretches a line of that length has (1 at least).</summary>
    public static int Count(float length, float step, float least)
    {
        if (length <= 0) return 0; var s = Step(length, step); var n = (int)(length / s + 1e-3f); var rest = length - n * s; if (n == 0) return 1; if (rest > 0.01f && rest >= least && n < Most) n++; return Math.Clamp(n, 1, Most);
    }

    /// <summary>Stretch k runs from metre a to metre b of the line (from its start).</summary>
    public static (float A, float B) Span(float length, float step, float least, int k)
    {
        var n = Count(length, step, least); var s = Step(length, step); k = Math.Clamp(k, 0, Math.Max(0, n - 1)); var a = k * s; var b = k == n - 1 ? length : MathF.Min(length, (k + 1) * s); return (a, b);
    }
}

// Build 5 (builders W2; V section 6 as corrected by check5-V, AE items 3/34, Z5-critic C7). Diggers stop mobbing one spot: every line (trench, bank, pipe, fence) is cut into
// stretches of builders.lineStep metres. One team takes one stretch (an Engineer team of any size, a Plough, a gang of builders.handsPerGang workers, a rifle squad round its engineer)
// and digs it from its nearer end, the men builders.manGap apart and builders.digSide to either side, so four teams on one line dig about four times as fast. Work counts where it
// is done: a man's labour carries his spot, and the stretch is found from it. Each 2 m piece is laid in the ground as its stretch passes it, in any order; Structure.Dug has a bit
// for each finished stretch (the picture reads it). Claims are made again each second from who is where, so a team or gang taken away frees its stretch by itself.
// One thread (the war's step), except the readers marked "any thread".
public sealed partial class BattleSim
{
    /// <summary>Team codes above every building's slot: a vehicle being repaired (RepairBase + its truck place) and a wreck being cleared (WreckBase + its place in WarState.Wrecks),
    /// in Squad.Site, Task.Other and the labour's B.</summary>
    internal const int RepairBase = 1 << 24, WreckBase = 1 << 25;

    /// <summary>By squad: the stretch it digs (-1: none) and of which line (its Number). Sized once for all squads.</summary>
    private int[] _stretchOf = [], _stretchSite = [];

    private float StretchStep(Structure s) => LineStretches.Step(s.Long, LineStepOf(s)); // v0310-strip: an airstrip has its own (BattleSim.War.Airstrip.cs)
    private int StretchCount(Structure s) => LineStretches.Count(s.Long, LineStepOf(s), _d.Builders.StretchLeast);
    private (float A, float B) StretchSpan(Structure s, int k) => LineStretches.Span(s.Long, LineStepOf(s), _d.Builders.StretchLeast, k);

    /// <summary>The line's stretch arrays: made once when it is ordered (or first worked, for a line from an older save), never each tick.</summary>
    private static void Pieces(Structure s) { if (s.Got is not null) return; s.Got = new float[Structure.Stretches]; s.Put = new float[Structure.Stretches]; s.Labour = new float[Structure.Stretches]; s.Mach = new float[Structure.Stretches]; }

    private void StretchArrays() { var n = _squads.Length; if (_stretchOf.Length >= n) return; _stretchOf = new int[n]; _stretchSite = new int[n]; Array.Fill(_stretchOf, -1); Array.Fill(_stretchSite, -1); }

    /// <summary>The stretch that metre t of the line lies in.</summary>
    private int StretchOfMetre(Structure s, float t) { var n = StretchCount(s); var k = (int)(Math.Clamp(t, 0, s.Long) / StretchStep(s)); return Math.Clamp(k, 0, Math.Max(0, n - 1)); }
    /// <summary>How far along the line (from its start) x, z lies, kept on it.</summary>
    private float Metre(Structure s, float x, float z) => Math.Clamp(Vector2.Dot(new Vector2(x, z) - LineStart(s), Along(s)), 0, s.Long);
    private float StretchLong(Structure s, int k) { var (a, b) = StretchSpan(s, k); return b - a; }
    /// <summary>Stretch k is dug to its end (a line finished as a whole counts every stretch). Any thread.</summary>
    private bool StretchDone(Structure s, int k) => s.Built >= 1 || s.Got is { } g && g[k] >= StretchLong(s, k) - 1e-3f;
    private bool FromEnd(Structure s, int k) => (s.FromEnd >> k & 1) != 0 && !IsStrip(s); // v0310-strip: a strip is built from its home end

    /// <summary>Where the digging of stretch k stands now (metres from the line's start), and the way it goes (+1 or -1).</summary>
    private float StretchFront(Structure s, int k, out float way)
    {
        var (a, b) = StretchSpan(s, k); var got = s.Got?[k] ?? 0; if (IsStrip(s)) got = StripSweep(s, k, got, b - a); /* v0310-strip: once over it for each stage */ if (FromEnd(s, k)) { way = -1; return b - got; } way = 1; return a + got;
    }

    /// <summary>The laid part of stretch k: from lo to hi metres. False: nothing laid yet. A line from before stretches (no arrays): laid from its start, as far as Laid. Any thread.</summary>
    private bool LaidSpan(Structure s, int k, out float lo, out float hi)
    {
        var (a, b) = StretchSpan(s, k); lo = hi = 0;
        if (s.Put is not { } put) { if (s.Laid <= a) return false; lo = a; hi = MathF.Min(b, s.Laid); return true; }
        var p = put[k]; if (p <= 0) return false; if (FromEnd(s, k)) { lo = b - p; hi = b; } else { lo = a; hi = a + p; } return true;
    }

    /// <summary>Metre t of the line is laid (dug or heaped) already. Any thread.</summary>
    private bool LaidAt(Structure s, float t) { if (s.Long <= 0 || t < -0.01f || t > s.Long + 0.01f) return false; var k = StretchOfMetre(s, t); return LaidSpan(s, k, out var lo, out var hi) && t >= lo - 0.05f && t <= hi + 0.05f; }

    /// <summary>The laid metre of the line nearest metre t (the dug parts may have gaps). False: nothing is laid. Any thread.</summary>
    private bool NearestLaid(Structure s, float t, out float at)
    {
        at = 0; var best = float.MaxValue; var n = StretchCount(s);
        for (var k = 0; k < n; k++) { if (!LaidSpan(s, k, out var lo, out var hi)) continue; var c = Math.Clamp(t, lo, hi); var d = MathF.Abs(c - t); if (d < best) { best = d; at = c; } }
        return best < float.MaxValue;
    }

    /// <summary>Who digs stretch k of s now: the teams on it (squads whose stretch it is), and workers (a gang counts as one). One thread.</summary>
    private int TeamsOn(Structure s, int k)
    {
        var n = 0; for (var g = 0; g < Infantry && g < _stretchOf.Length; g++) if (_stretchOf[g] == k && _stretchSite[g] == s.Number && _squads[g].Able > 0 && _squads[g].Site == s.Number) n++;
        if (s.Claims[k] < 0) n++; return n;
    }

    /// <summary>A stretch of s nobody digs yet (fewer than builders.teamsPerStretch on it), not done: the one nearest x, z. -1: none.</summary>
    private int FreeStretch(Structure s, float x, float z)
    {
        Pieces(s); var n = StretchCount(s); var per = Math.Max(1, _d.Builders.TeamsPerStretch); if (IsStrip(s)) return StripNext(s, per); /* v0310-strip: what opens the most strip first */ var best = -1; var bd = float.MaxValue; var p = new Vector2(x, z); var a0 = LineStart(s); var dir = Along(s);
        for (var k = 0; k < n; k++)
        {
            if (StretchDone(s, k) || (per == 1 ? s.Claims[k] != 0 : TeamsOn(s, k) >= per)) continue; var (a, b) = StretchSpan(s, k);
            var d = MathF.Min(Vector2.DistanceSquared(a0 + dir * a, p), Vector2.DistanceSquared(a0 + dir * b, p)); if (d < bd) { bd = d; best = k; }
        }
        return best;
    }

    /// <summary>Some stretch of s is still free (for Choose: a full line is skipped as a full building is).</summary>
    private bool HasFreeStretch(Structure s) => FreeStretch(s, s.X, s.Z) >= 0;

    /// <summary>The stretch team q digs on line s: the one it has, else the free one nearest it (claimed, and dug from its nearer end), else (help) the one with most left that has
    /// fewer than builders.helpersMost teams on it. Force (the commander's own, a rifle squad's men): the one with most left whatever is on it. -1: nothing for it here. One thread.</summary>
    private int TeamStretch(Squad q, Structure s, bool force)
    {
        StretchArrays(); Pieces(s); var n = StretchCount(s); var g = q.I; var k = _stretchSite[g] == s.Number ? _stretchOf[g] : -1;
        if (k >= 0 && k < n && !StretchDone(s, k)) { if (s.Claims[k] == 0) s.Claims[k] = g + 1; return k; }
        _stretchOf[g] = -1; _stretchSite[g] = s.Number;
        k = FreeStretch(s, q.X, q.Z);
        if (k >= 0)
        {
            if (s.Claims[k] == 0) s.Claims[k] = g + 1; var (a, b) = StretchSpan(s, k); var a0 = LineStart(s); var dir = Along(s); var p = new Vector2(q.X, q.Z);
            if (s.Got![k] <= 0) { if (Vector2.DistanceSquared(a0 + dir * b, p) < Vector2.DistanceSquared(a0 + dir * a, p)) s.FromEnd |= 1UL << k; else s.FromEnd &= ~(1UL << k); } // dug from the end nearer the team
            return _stretchOf[g] = k;
        }
        var most = Math.Max(1, _d.Builders.HelpersMost); var left = -1f;
        for (var j = 0; j < n; j++) { if (StretchDone(s, j) || StripNotNow(s, j) /* v0310-strip: bugs stand in it, or nothing to pay for it */ || !force && TeamsOn(s, j) >= most) continue; var l = StretchLong(s, j) - s.Got![j]; if (l > left) { left = l; k = j; } }
        return _stretchOf[g] = k;
    }

    /// <summary>Each second, before teams choose: every line's claims made again from who digs it now (squads, Ploughs, gangs of workers). A stretch whose team or gang went
    /// elsewhere is free again. One thread.</summary>
    private void RebuildClaims()
    {
        StretchArrays(); var w = _w!;
        foreach (var s in w.Buildings) if (s.Long > 0 && s.Side == Side.Humans) Array.Clear(s.Claims);
        for (var g = 0; g < Infantry; g++)
        {
            var q = _squads[g]; var k = _stretchOf[g]; if (k < 0 || q.Able == 0 || q.Site != _stretchSite[g] || Site(q) is not { Long: > 0, Ruin: false } s || s.Built >= 1) { if (q.Able == 0 || q.Site != _stretchSite[g]) _stretchOf[g] = -1; continue; }
            if (k < Structure.Stretches && !StretchDone(s, k) && s.Claims[k] == 0) s.Claims[k] = g + 1;
        }
        for (var u = 0; u < WorkerSlots; u++) { var k = _handStretch[u]; if (_handDigs[u] < 1000 || k < 0 || Find(_handDigs[u]) is not { } s || s.Ruin || s.Built >= 1) continue; if (s.Claims[k] == 0) s.Claims[k] = -1; } // workers: -1
    }

    /// <summary>Once a second: a line grows stretch by stretch, each by the teams on it (<see cref="Gain"/> for each stretch, so four teams on four stretches dig four times as fast),
    /// a Plough's work on top. Built is the share of the whole line dug; the pieces are laid as they are passed. The total gain, of the line's whole a second. One thread.</summary>
    private float GrowLine(Structure s, out float teams)
    {
        Pieces(s); var n = StretchCount(s); var got = 0f; var gain = 0f; teams = 0;
        for (var k = 0; k < n; k++)
        {
            var len = StretchLong(s, k); var per = LinePer(s, k); /* v0310-strip: a strip's pieces by their earth */ var t = s.Labour![k] / ISimView.TicksPerSecond / 4; var g = Gain(t) + s.Mach![k]; s.Labour[k] = 0; s.Mach[k] = 0; teams += t;
            if (g > 0 && s.Got![k] < len) { var add = MathF.Min(len - s.Got[k], ISimView.TicksPerSecond * Dt * g / per); s.Got[k] += add; gain += add; }
            got += s.Got![k];
        }
        s.Built = s.Long <= 0 ? 1 : got >= s.Long - 1e-3f ? 1 : MathF.Min(0.9999f, got / s.Long); return gain / MathF.Max(0.1f, s.Long);
    }

    /// <summary>A piece of trench or bank (from metre t0 to t1 of the line) goes into the ground. Pipes and the fence lie on it: nothing dug or heaped.</summary>
    private void LayPiece(Structure s, float t0, float t1)
    {
        var d = KindOf(s); var bd = _d.Builders; var a = LineStart(s); var dir = Along(s); var p = a + dir * MathF.Min(t0, t1); var q = a + dir * MathF.Max(t0, t1); _w!.CoverVersion++;
        if (!Dug(d)) { if (d.Does == Purpose.Wall) LayWall(s, t0, t1); /* v0.3.4 (v034-walls): its ditch and fire step (BattleSim.War.Walls.cs) */ return; } if (d.Does == Purpose.Trench) { GroundTrench(p.X, p.Y, q.X, q.Y, Side.Humans); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Trench, p.X, p.Y, 0, new Vector3(q.X - p.X, 0, q.Y - p.Y), 0.6f)); }
        else { var m = (p + q) / 2; GroundMound(m.X, m.Y, bd.BankRadius, bd.BankHeight, Side.Humans); _h.Add(new Happening(HappeningKind.Ground, 0, -1, -1, (ushort)GroundShape.Mound, m.X, m.Y, bd.BankHeight, default, bd.BankRadius)); }
    }

    /// <summary>The stretch k of team q's men: where the man with index i (of count) works, metres from the line's start. They stand builders.manGap apart from the dig front onwards;
    /// near the stretch's far end the whole group steps back, so they never bunch. Helper: a second team on the stretch stands half a gap further on, on the other sides. Any thread.</summary>
    private float ManMetre(Structure s, int k, int i, int count, bool helper)
    {
        var (a, b) = StretchSpan(s, k); var gap = MathF.Max(0.5f, _d.Builders.ManGap); var front = StretchFront(s, k, out var way); var far = way > 0 ? b : a;
        var first = front + way * gap * (helper ? 1 : 0.5f); var last = first + way * (count - 1) * gap; var over = (last - far) * way + gap * 0.5f; if (over > 0) first -= way * over; // half a gap from each end: the next stretch's men stay a gap away
        return Math.Clamp(first + way * i * gap, a + 0.2f, MathF.Max(a + 0.2f, b - 0.2f));
    }

    /// <summary>A point on line s at metre t, aside metres to its right (negative: left).</summary>
    private static Vector2 LinePoint(Structure s, float t, float aside) { var dir = Along(s); return LineStart(s) + dir * t + new Vector2(dir.Y, -dir.X) * aside; }

    /// <summary>Where a man of team q digs on line s (Engineers each on his own piece; a rifle squad two by two, one each side). Any thread.</summary>
    private Vector2 LineSpot(Structure s, Squad q, int slot)
    {
        var g = q.I; var k = (uint)g < (uint)_stretchOf.Length && _stretchSite[g] == s.Number ? _stretchOf[g] : -1; var side = MathF.Max(0.5f, _d.Builders.DigSide);
        var rank = 0; var able = 0; for (var m = 0; m < q.Count; m++) { if (!_b[q.First + m].Able) continue; if (m < slot) rank++; able++; } // his place among the men standing
        if (k < 0 && s.Built >= 1 && IsWallLine(s)) // v0.3.11 (v0311-spectate): at the hole in it, all of them behind it, each team in rows of its own: whoever stands in the hole keeps it open, and two teams on the same spots push each other into it
        {
            var row = 0; for (var o = 0; o < g; o++) if (_squads[o] is { Trade: Trade.Engineers, Able: > 0 } m && m.Site == s.Number) row++;
            return LinePoint(s, Math.Clamp(MendMetre(s) + (rank - (able - 1) * 0.5f) * MathF.Max(0.5f, _d.Builders.ManGap) * 0.6f, 0, s.Long), -s.Out * (side + 1 + (rank & 1) * 0.9f + Math.Min(row, 3) * 1.8f));
        }
        if (k < 0) k = StretchOfMetre(s, s.Long / 2);
        var pairs = q.Trade == Trade.Soldiers; var i = pairs ? rank >> 1 : rank; var count = pairs ? (able + 1) / 2 : able;
        var helper = s.Claims[k] != 0 && s.Claims[k] != g + 1; var t = ManMetre(s, k, i, Math.Max(1, count), helper); return LinePoint(s, t, WorkAside(s, rank, helper, side)); /* v0310-strip: spread over a strip */
    }

    /// <summary>v0.3.11 (v0311-spectate): the metre of a finished wall where it is mended: a breached crib with room to stand behind it, else a hurt one, else the place nearest its middle with nothing on it. It was always the middle: where a tower stands there nobody could get
    /// to it, and the wall was never mended. Any thread: reads the book and the ground.</summary>
    private float MendMetre(Structure s)
    {
        var side = -s.Out * MathF.Max(0.5f, _d.Builders.DigSide); bool Room(float t) { var p = LinePoint(s, t, side); return !_g.Stuck(p.X, p.Y); }
        if (_def is { } bk && bk.Owner[s.Slot] == s.Number)
        {
            var hurt = -1f; for (var p = bk.First[s.Slot]; p < bk.First[s.Slot] + bk.Count[s.Slot]; p++)
            {
                if (bk.State[p] is DefenceBook.Unlaid or DefenceBook.Gap or DefenceBook.Whole || !Room(bk.At[p])) continue; if (!Standing(bk, p)) return bk.At[p]; if (hurt < 0) hurt = bk.At[p];
            }
            if (hurt >= 0) return hurt;
        }
        for (var m = 0; m <= (int)(s.Long / 2); m++) { if (Room(s.Long / 2 + m)) return s.Long / 2 + m; if (Room(s.Long / 2 - m)) return s.Long / 2 - m; } return s.Long / 2;
    }

    /// <summary>Where a team gathers at line s for its stretch: beside its dig front. Any thread.</summary>
    private Vector2 TeamWorkAt(Structure s, Squad q)
    {
        var k = (uint)q.I < (uint)_stretchOf.Length && _stretchSite[q.I] == s.Number ? _stretchOf[q.I] : -1; if (k < 0) return WorkAt(s, q.X, q.Z);
        var front = StretchFront(s, k, out var way); return LinePoint(s, front + way * 2, 3);
    }

    /// <summary>The front of the stretch of s nearest x, z that is still to be dug (any, claimed or not), 3 m aside. A finished line: its middle; a wall where it is mended (MendMetre).</summary>
    private Vector2 LineWorkAt(Structure s, float x, float z)
    {
        var n = StretchCount(s); var best = -1f; var bd = float.MaxValue; var p = new Vector2(x, z);
        for (var k = 0; k < n; k++) { if (StretchDone(s, k)) continue; var f = StretchFront(s, k, out _); var d = Vector2.DistanceSquared(LinePoint(s, f, 0), p); if (d < bd) { bd = d; best = f; } }
        return LinePoint(s, best >= 0 ? best : s.Built >= 1 && IsWallLine(s) ? MendMetre(s) /* v0.3.11 (v0311-spectate) */ : s.Long / 2, 3);
    }

    /// <summary>A line is dug or heaped stretch by stretch, a piece of 2 m at a time from the end each was begun at, as far as each is dug; a finished line everywhere.
    /// A finished stretch sets its bit in Structure.Dug. Laid: the metres laid in all.</summary>
    private void Lay(Structure s)
    {
        if (IsStrip(s)) { StripLay(s); return; } // v0310-strip: three stages to a piece (BattleSim.War.Airstrip.cs)
        Pieces(s); var n = StretchCount(s); var all = s.Built >= 1; var laid = 0f; var bd = _d.Builders; var piece = MathF.Max(0.25f, MathF.Min(bd.Piece, s.Long / Math.Max(1, bd.PiecesLeast))); // v0.1.8 (item 7): a line is cut in as it is dug, not all at the end
        var hole = Hole(s); if (hole) piece = MathF.Max(piece, s.Long + 1); // v0.1.8 (round 2, item 2): a foxhole goes down, not along: scooped deeper as it is dug (Deepen), its cut and timber when it is done
        for (var k = 0; k < n; k++)
        {
            var (a, b) = StretchSpan(s, k); var len = b - a; if (all) s.Got![k] = len; var to = s.Got![k]; var end = FromEnd(s, k);
            while (s.Put![k] < len - 1e-4f && (s.Put[k] + piece <= to + 1e-4f || to >= len - 1e-3f))
            {
                var from = s.Put[k]; var upto = MathF.Min(len, from + piece); s.Put[k] = upto; if (end) LayPiece(s, b - from, b - upto); else LayPiece(s, a + from, a + upto);
            }
            if (s.Put[k] >= len - 1e-3f) s.Dug |= 1UL << k; laid += s.Put[k];
        }
        s.Laid = s.Improves >= 0 ? 0 : laid; if (hole) Deepen(s, laid >= s.Long - 1e-3f ? 0 : s.Built); // v0.3.5 (v035-siege, C14): a plating outline is never cover (its wall is)
        if (s.Improves >= 0 && s.Built >= 1) PlatingDone(s); // v0.3.5 (v035-siege, C14): plated to its end: the wall becomes a Plated wall and the outline goes, before Finish (BattleSim.War.Plating.cs)
    }

    /// <summary>v0.1.8 (round 2, item 2): a dug line no longer than digIn.foxhole (a foxhole): dug down, not along.</summary>
    private bool Hole(Structure s) => KindOf(s) is { Does: Purpose.Trench } d && Dug(d) && s.Long <= MathF.Max(0.5f, _d.DigIn.Foxhole) + 0.01f;

    /// <summary>v0.1.8 (round 2, item 2): a foxhole's scoop follows how far it is dug, a twentieth at a time (each step reshapes the ground, so not every tick); 0 once its cut is in.</summary>
    private void Deepen(Structure s, float built)
    {
        var want = built <= 0 ? 0 : Math.Clamp(MathF.Floor(built * 20) / 20, 0, 0.95f); if (MathF.Abs(want - s.Scoop) < 1e-4f) return;
        var was = ScoopCovers(s); var a = LineStart(s); var dir = Along(s); var q = a + dir * s.Long; var by = want - s.Scoop; s.Scoop = want; var now = ScoopCovers(s);
        GroundScoop(a.X, a.Y, q.X, q.Y, by, now, Side.Humans); if (now != was) _w!.CoverVersion++; // round 2 fix: idle squads look again when it becomes cover
    }

    /// <summary>v0.1.8 (round 2 fix): a foxhole being dug whose scoop is at least digIn.scoopCover of full depth: cover as a dug hole is, before its cut goes in (the player sees a
    /// hole that deep, so the men in it count as dug in; v0.1.7's first cut piece gave cover at about a quarter). Any thread.</summary>
    private bool ScoopCovers(Structure s) => s.Scoop > 0 && s.Scoop + 1e-4f >= _d.DigIn.ScoopCover;

    /// <summary>Line s gives cover somewhere: something of it is laid, or it is a foxhole scooped deep enough (<see cref="ScoopCovers"/>). Every cover check asks this. Any thread.</summary>
    private bool Covers(Structure s) => s.Laid > 0 || ScoopCovers(s);

    /// <summary>The metre of line s nearest t that gives cover: the nearest laid metre, else (a foxhole scooped deep enough, its whole length) t itself. False: none. Any thread.</summary>
    private bool NearestCover(Structure s, float t, out float at)
    {
        if (NearestLaid(s, t, out at)) return true; if (!ScoopCovers(s)) return false; at = Math.Clamp(t, 0, s.Long); return true;
    }

    /// <summary>Metre t of line s gives cover: laid, or on a foxhole scooped deep enough. Any thread.</summary>
    private bool CoversAt(Structure s, float t) => LaidAt(s, t) || ScoopCovers(s) && t >= -0.01f && t <= s.Long + 0.01f;
}
