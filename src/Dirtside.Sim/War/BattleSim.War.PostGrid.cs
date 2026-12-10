using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.1 (plan 01 section 2B, plan 05 M-k; v031-infantry). One shared record of where every man of ours stands or goes, for every squad, so no two men of any squad take one spot:
//   - the post grid: every able man's post and his self-care spot, made again each tick at the start of Queues (one thread) into fixed hashed buckets of 2 m (a stamp per bucket, nothing
//     cleared, nothing allocated). Each entry keeps its squad and man, so a squad never blocks itself and a squad being laid again (FillTrench's set) skips its own old places;
//   - squads whose posts were written this tick (orders, settling) are "fresh": their grid entries are old, so their posts are read live instead;
//   - trench places a man takes for himself in the body phase (many threads) are claimed by compare-and-swap on a fixed table keyed by (line, place), cleared with the grid;
//   - the gap: in a dug place 0.75 x commands.trenchSpace (a joint's two places about 1.0 m apart both count, a half place never), in the open squads.postGap, or squads.spacing while the
//     squad was shelled near its posts (05 M-k: selfCare.shelledFor seconds, a blast within 40 m).
// Readers: Taken (sergeant, self-care), Held (FillTrench, RestSpot), Snap and Best (formations). CopyPosts only asks; it never claims or adds.
public sealed partial class BattleSim
{
    private const float PgCell = 2f; private const int PgBuckets = 4096, PgCap = 16;
    [Save.Made("made again every tick from the posts")] private readonly float[] _pgX = new float[PgBuckets * PgCap], _pgZ = new float[PgBuckets * PgCap];
    [Save.Made("made again every tick from the posts")] private readonly int[] _pgSq = new int[PgBuckets * PgCap], _pgBody = new int[PgBuckets * PgCap], _pgN = new int[PgBuckets], _pgStamp = new int[PgBuckets];
    [Save.Made("made again every tick")] private int _pgGen;
    /// <summary>By squad: the tick its posts were last written (orders, settling). Fresh squads are read live, not from the grid. Any thread writes only its own squad's.</summary>
    [Save.Made("made again every tick")] private int[] _pgFresh = [];
    /// <summary>How many squads are fresh this tick (0: the live scan is skipped).</summary>
    [Save.Made("made again every tick")] private int _pgFreshN;
    /// <summary>Trench places claimed since the grid was made: key (generation, line number x 4096 + place), and who.</summary>
    [Save.Made("made again every tick")] private readonly long[] _pcKey = new long[4096]; [Save.Made("made again every tick")] private readonly int[] _pcBy = new int[4096];
    /// <summary>FillTrench is laying its set now: Held skips the set's own old places.</summary>
    [Save.Made("scratch of FillTrench")] private bool _filling;

    /// <summary>05 M-k: by squad, the last 8 blasts near its posts (x, z, tick), written once a quarter second on the one thread (from Dangers).</summary>
    [Save.Made("made again from the blasts that land; a load forgets them, harmless")] private float[] _shX = [], _shZ = []; [Save.Made("made again from the blasts that land")] private int[] _shAt = [];
    private const int ShellRing = 8;

    private static int PgHash(int cx, int cz) => (int)((uint)(cx * 73856093 ^ cz * 19349663) & (PgBuckets - 1));

    /// <summary>Each tick, one thread (the start of Queues): the grid made again from every able man's post and self-care spot.</summary>
    private void PostGrid()
    {
        if (_w is null) return; var n = Infantry; if (_pgFresh.Length != _squads.Length) _pgFresh = new int[_squads.Length];
        if (_shAt.Length != n * ShellRing) { _shX = new float[n * ShellRing]; _shZ = new float[n * ShellRing]; _shAt = new int[n * ShellRing]; Array.Fill(_shAt, -100000); }
        _pgFreshN = 0; for (var k = 0; k < _pgFresh.Length; k++) if (_pgFresh[k] == (int)_tick) _pgFreshN++;
        _pgGen++; if (_pgGen == int.MaxValue) { _pgGen = 1; Array.Clear(_pgStamp); Array.Clear(_pcKey); }
        for (var k = 0; k < n; k++)
        {
            var q = _squads[k]; if (q.Able == 0) continue;
            for (var m = 0; m < q.Count; m++)
            {
                var i = q.First + m; ref var b = ref _b[i]; if (!b.Able || b.Riding || b.Within >= 0) continue;
                if (float.IsFinite(q.PostX[m]) && float.IsFinite(q.PostZ[m])) PgAdd(q.PostX[m], q.PostZ[m], k, i);
                if ((uint)i < (uint)_careKind.Length && _careKind[i] != CareNone) PgAdd(_careX[i], _careZ[i], k, i);
            }
        }
    }

    private void PgAdd(float x, float z, int sq, int body)
    {
        var h = PgHash((int)MathF.Floor(x / PgCell), (int)MathF.Floor(z / PgCell)); if (_pgStamp[h] != _pgGen) { _pgStamp[h] = _pgGen; _pgN[h] = 0; }
        var c = _pgN[h]; if (c >= PgCap) return; var at = h * PgCap + c; _pgX[at] = x; _pgZ[at] = z; _pgSq[at] = sq; _pgBody[at] = body; _pgN[h] = c + 1; // a full bucket: the rare extra is left out (races and misses are allowed in the open)
    }

    /// <summary>The squad's posts were written now: read live until the grid is made again. Any thread (its own squad only).</summary>
    private void PostsFresh(Squad q) { if ((uint)q.I < (uint)_pgFresh.Length && _pgFresh[q.I] != (int)_tick) { _pgFresh[q.I] = (int)_tick; Interlocked.Increment(ref _pgFreshN); } }
    private bool IsFresh(int k) => (uint)k < (uint)_pgFresh.Length && _pgFresh[k] == (int)_tick;

    /// <summary>Anyone of ours, of any squad but exceptSq (and, while FillTrench lays, its set), stands or goes within gap of p, other than man exceptBody. Any thread, reads only.</summary>
    private bool PostNear(Vector2 p, float gap, int exceptSq, int exceptBody)
    {
        if (_w is null || gap <= 0) return false; var g2 = gap * gap; var reach = (int)MathF.Ceiling(gap / PgCell); var cx = (int)MathF.Floor(p.X / PgCell); var cz = (int)MathF.Floor(p.Y / PgCell);
        for (var dz = -reach; dz <= reach; dz++) for (var dx = -reach; dx <= reach; dx++)
        {
            var h = PgHash(cx + dx, cz + dz); if (_pgStamp[h] != _pgGen) continue; var c = _pgN[h];
            for (var j = 0; j < c; j++)
            {
                var at = h * PgCap + j; var sq = _pgSq[at]; if (sq == exceptSq || _pgBody[at] == exceptBody || IsFresh(sq) || _filling && InFill(sq)) continue;
                float ex = _pgX[at] - p.X, ez = _pgZ[at] - p.Y; if (ex * ex + ez * ez < g2) return true;
            }
        }
        // Squads laid or settled this tick: their posts as they are now.
        if (Volatile.Read(ref _pgFreshN) > 0) for (var k = 0; k < Infantry; k++)
        {
            if (k == exceptSq || !IsFresh(k) || _filling && InFill(k)) continue; var q = _squads[k]; if (q.Able == 0 || (q.X - p.X) * (q.X - p.X) + (q.Z - p.Y) * (q.Z - p.Y) > 150 * 150) continue;
            for (var m = 0; m < q.Count; m++)
            {
                var i = q.First + m; if (i == exceptBody || !_b[i].Able) continue; if (Vector2.DistanceSquared(new Vector2(q.PostX[m], q.PostZ[m]), p) < g2) return true;
                if ((uint)i < (uint)_careKind.Length && _careKind[i] != CareNone && Vector2.DistanceSquared(new Vector2(_careX[i], _careZ[i]), p) < g2) return true;
            }
        }
        return false;
    }
    private bool InFill(int k) { for (var j = 0; j < _fillN; j++) if (_fillSet[j] == k) return true; return false; }

    /// <summary>The least gap between two men at p: a dug, dry place 0.75 x commands.trenchSpace; the open squads.postGap, or squads.spacing while the squad was shelled (05 M-k).</summary>
    private float GapAt(Vector2 p, Squad? q) => _w is not null && IsDug(p.X, p.Y) && !IsFlooded(p.X, p.Y) ? TrenchGap : OpenGap(q);
    private float TrenchGap => 0.75f * MathF.Max(0.1f, _d.Commands.TrenchSpace);
    private float OpenGap(Squad? q) => q is not null && Shelled(q) ? MathF.Max(_d.Squads.PostGap, _d.Squads.Spacing) : _d.Squads.PostGap;

    // ---- trench places: where along a line a man stands, and the claim

    /// <summary>01 2C: a dug spot snapped to the nearest proper place of its trench line (commands.trenchSpace apart, as FillTrench lays them): dug, dry and free in the grid. The line's
    /// number and the place's index come back for the claim. False: no line there, or the place is not free (he keeps what he had). Pure arithmetic on the line; any thread.</summary>
    private bool TrenchSnap(Vector2 p, int exceptSq, int exceptBody, out Vector2 at, out int line, out int place)
    {
        at = p; line = -1; place = -1; if (_w is null) return false; var k = TrenchNear(p.X, p.Y, 1.6f, default, out var along, out _); if (k < 0) return false;
        var s = _w.Buildings[k]; var sp = MathF.Max(0.1f, _d.Commands.TrenchSpace); var many = TrenchPlaces(s.Long, sp, out var p0); var j0 = Math.Clamp((int)MathF.Round((along - p0) / sp), 0, many - 1);
        var a = LineStart(s); var dir = Along(s);
        for (var step = 0; step < 3; step++)
        {
            var j = j0 + (step == 0 ? 0 : step == 1 ? (along - p0 - j0 * sp >= 0 ? 1 : -1) : (along - p0 - j0 * sp >= 0 ? -1 : 1)); if (j < 0 || j >= many) continue;
            var t = p0 + j * sp; var c = a + dir * t; if (!CoversAt(s, t) || IsFlooded(c.X, c.Y) || PostNear(c, TrenchGap, exceptSq, exceptBody)) continue;
            at = c; line = s.Number; place = j; return true;
        }
        return false;
    }

    /// <summary>Takes trench place (line, place) for man body until the grid is made again: true when it was free or already his. Many threads (compare-and-swap).</summary>
    private bool ClaimPlace(int line, int place, int body)
    {
        if (line < 0 || place < 0) return true; var key = (uint)(line * 4096 + Math.Min(place, 4095)); var want = (long)_pgGen << 32 | key; var mask = _pcKey.Length - 1;
        for (int n = 0, h = (int)(key * 2654435761u & (uint)mask); n < 32; n++, h = h + 1 & mask)
        {
            var v = Interlocked.Read(ref _pcKey[h]);
            if (v >> 32 != _pgGen) { if (Interlocked.CompareExchange(ref _pcKey[h], want, v) == v) { Volatile.Write(ref _pcBy[h], body); return true; } v = Interlocked.Read(ref _pcKey[h]); if (v >> 32 != _pgGen) continue; }
            if (v == want) return Volatile.Read(ref _pcBy[h]) == body;
        }
        return true; // the table is crowded: let him (a rare double is allowed)
    }

    // ---- 05 M-k: the blasts near a squad's posts

    /// <summary>Once a quarter second, one thread (from Dangers): each blast about to land near a squad of ours goes into that squad's ring of the last 8 when it lands within selfCare.shelledNear of the squad.</summary>
    private void NoteBlast(float x, float z)
    {
        if (_shAt.Length == 0) return; var n = Math.Min(Infantry, _shAt.Length / ShellRing); var near = _d.SelfCare?.ShelledNear ?? 40;
        for (var k = 0; k < n; k++)
        {
            var q = _squads[k]; if (q.Able == 0 || (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z) > near * near) continue; var at = k * ShellRing; var old = at; var same = false;
            for (var j = 0; j < ShellRing; j++) { var e = at + j; if ((_shX[e] - x) * (_shX[e] - x) + (_shZ[e] - z) * (_shZ[e] - z) < 1 && _tick - _shAt[e] < 2 * ISimView.TicksPerSecond) same = true; if (_shAt[e] < _shAt[old]) old = e; }
            if (same) continue; _shX[old] = x; _shZ[old] = z; _shAt[old] = (int)_tick;
        }
    }

    /// <summary>05 M-k: a blast landed within selfCare.shelledNear of the squad less than selfCare.shelledFor seconds ago: the open gap widens to squads.spacing.</summary>
    private bool Shelled(Squad q)
    {
        if ((uint)(q.I * ShellRing + ShellRing - 1) >= (uint)_shAt.Length) return false; var for_ = (_d.SelfCare?.ShelledFor ?? 30) * ISimView.TicksPerSecond; var near = _d.SelfCare?.ShelledNear ?? 40;
        for (var j = 0; j < ShellRing; j++) { var e = q.I * ShellRing + j; if (_tick - _shAt[e] < for_ && (_shX[e] - q.X) * (_shX[e] - q.X) + (_shZ[e] - q.Z) * (_shZ[e] - q.Z) < near * near) return true; }
        return false;
    }

    /// <summary>05 M-k: p lies within selfCare.shelledR of two or more of the squad's blasts of the last selfCare.shelledFor seconds: the bugs keep hitting it.</summary>
    private bool ShelledSpot(Squad q, Vector2 p)
    {
        if ((uint)(q.I * ShellRing + ShellRing - 1) >= (uint)_shAt.Length) return false; var sc = _d.SelfCare; if (sc is null || sc.ShelledR <= 0) return false; var for_ = sc.ShelledFor * ISimView.TicksPerSecond; var r2 = sc.ShelledR * sc.ShelledR; var n = 0;
        for (var j = 0; j < ShellRing; j++) { var e = q.I * ShellRing + j; if (_tick - _shAt[e] < for_ && (_shX[e] - p.X) * (_shX[e] - p.X) + (_shZ[e] - p.Y) * (_shZ[e] - p.Y) < r2 && ++n >= 2) return true; }
        return false;
    }
}
