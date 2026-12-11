using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.1.4 (orders, note 11; the owner: several squads right-clicked onto a long dug trench must "fill the trench with their bodies"). One answer for where men stand in a dug trench,
// for one squad or many, a click or a drag along it, the ghosts and the orders alike (CopyPosts asks it, so the player's ghosts are the very posts):
//   - the whole connected trench: every line of ours joined to the one clicked (an end within commands.trenchNear of another's dug part), however many, measured along its bends;
//   - a place every commands.trenchSpace metres, nearest the click first (a drag: its stretch of trench first, from the middle), out both ways;
//   - the squads take runs of places side by side, sorted by where they stand, so their ways don't cross; each squad's men likewise;
//   - when the trench is full, the rest stand behind it in cover, each near his own spot.
// Nothing here allocates once its scratch has grown to the largest trench asked about. One thread.
public sealed partial class BattleSim
{
    /// <summary>The trench lines joined to one point, nearest along the trench first: each line's place in WarState.Buildings, how far along the trench from the point its nearest
    /// part is (Cost), the metre where that path enters it (Entry), which way from the point it lies (Sign: 0 the first line, else -1 or +1), and the side its men face (N).</summary>
    private sealed class TrenchNet
    {
        public int[] Line = new int[16]; public float[] Cost = new float[16], Entry = new float[16]; public int[] Sign = new int[16]; public Vector2[] N = new Vector2[16]; public bool[] Done = new bool[16]; public int Count;
        public void Room(int n) { if (Line.Length >= n) return; n = Math.Max(n, Line.Length * 2); Array.Resize(ref Line, n); Array.Resize(ref Cost, n); Array.Resize(ref Entry, n); Array.Resize(ref Sign, n); Array.Resize(ref N, n); Array.Resize(ref Done, n); }
        /// <summary>By place in WarState.Buildings: its place in this net, -1 none (set for every trench line before each search).</summary>
        public int[] Where = new int[64];
        public int IndexOf(int line) => (uint)line < (uint)Where.Length ? Where[line] : -1;
    }
    [Save.Made("scratch of FillTrench")] private readonly TrenchNet _netA = new(), _netB = new();
    /// <summary>v0.3.4 (v034-walls): the kind of line the net is made of (a net never mixes them): Trench, or Wall (men on its fire step, every one facing out).</summary>
    [Save.Made("Trench between questions")] private Purpose _netKind = Purpose.Trench;
    [Save.Made("scratch of FillTrench")] private int[] _trenchAll = new int[16]; [Save.Made("scratch of FillTrench")] private int _trenchAllN;
    /// <summary>The squads FillTrench lays (bands: every member), each once.</summary>
    [Save.Made("scratch of FillTrench")] private int[] _fillSet = new int[16]; [Save.Made("scratch of FillTrench")] private int _fillN;
    // The places: where, how far from the click along the trench (Key), where along the trench one way or the other (S), the side faced, which way S grows there; a squeezed half place.
    [Save.Made("scratch of FillTrench")] private Vector2[] _plP = new Vector2[64], _plFace = new Vector2[64], _plDir = new Vector2[64]; [Save.Made("scratch of FillTrench")] private float[] _plKey = new float[64], _plS = new float[64], _plSort = new float[64]; [Save.Made("scratch of FillTrench")] private bool[] _plHalf = new bool[64];
    [Save.Made("scratch of FillTrench")] private int[] _plIdx = new int[64], _plSel = new int[64]; [Save.Made("scratch of FillTrench")] private int _plN;

    private void PlacesRoom(int n)
    {
        if (_plP.Length >= n) return; n = Math.Max(n, _plP.Length * 2); Array.Resize(ref _plP, n); Array.Resize(ref _plFace, n); Array.Resize(ref _plDir, n); Array.Resize(ref _plKey, n); Array.Resize(ref _plS, n);
        Array.Resize(ref _plSort, n); Array.Resize(ref _plHalf, n); Array.Resize(ref _plIdx, n); Array.Resize(ref _plSel, n);
    }

    /// <summary>Starts the set of squads for <see cref="FillTrench"/>.</summary>
    private void FillClear() => _fillN = 0;
    /// <summary>Adds a squad to the set (a band's head: every member), each once.</summary>
    private void FillAdd(Squad q)
    {
        for (var k = q.Band < 0 ? q.I : 0; k < (q.Band < 0 ? q.I + 1 : Infantry); k++)
        {
            if (q.Band >= 0 && _squads[k].Band != q.Band) continue; var seen = false; for (var j = 0; j < _fillN; j++) seen |= _fillSet[j] == k; if (seen) continue;
            if (_fillN == _fillSet.Length) Array.Resize(ref _fillSet, _fillN * 2); _fillSet[_fillN++] = k;
        }
    }

    /// <summary>Our dug trench lines (foxholes too): their places in WarState.Buildings, into <see cref="_trenchAll"/>.</summary>
    private void TrenchLines()
    {
        var all = _w!.Buildings; _trenchAllN = 0;
        for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.Side != Side.Humans || s.Ruin || !Covers(s) || s.Long <= 0 || KindOf(s).Does != _netKind) continue; // v0.3.4 (v034-walls): or our walls
            if (_trenchAllN == _trenchAll.Length) Array.Resize(ref _trenchAll, _trenchAllN * 2); _trenchAll[_trenchAllN++] = k;
        }
    }

    /// <summary>How far p is from the dug part of line s, and the metre of it nearest p. MaxValue: nothing of it is dug.</summary>
    private float LineOff(Structure s, Vector2 p, out float t)
    {
        var a = LineStart(s); var dir = Along(s); if (!NearestCover(s, Math.Clamp(Vector2.Dot(p - a, dir), 0, s.Long), out t)) return float.MaxValue; return Vector2.Distance(a + dir * t, p);
    }

    /// <summary>The trench lines joined to the one nearest p (within reach), nearest along the trench first (a shortest-way search over the joins): into net. face: the side the
    /// men in the first line face; the others face the same side, turned with each bend. False: no dug trench there.</summary>
    private bool Net(TrenchNet net, Vector2 p, float reach, Vector2 face)
    {
        net.Count = 0; var all = _w!.Buildings; if (net.Where.Length < all.Count) Array.Resize(ref net.Where, Math.Max(all.Count, net.Where.Length * 2)); for (var j = 0; j < _trenchAllN; j++) net.Where[_trenchAll[j]] = -1;
        var root = TrenchNear(p.X, p.Y, reach, default, out var along, out _); if (root < 0) return false; var near = MathF.Max(0.5f, _d.Commands.TrenchNear);
        net.Room(_trenchAllN + 1); net.Where[root] = 0; net.Line[0] = root; net.Cost[0] = 0; net.Entry[0] = along; net.Sign[0] = 0; net.Done[0] = false; var d0 = Along(all[root]); var across = new Vector2(d0.Y, -d0.X); net.N[0] = _netKind == Purpose.Wall ? WallOut(all[root]) : Vector2.Dot(across, face) >= 0 ? across : -across; net.Count = 1; // v0.3.4 (v034-walls): on a wall every post faces out
        while (true)
        {
            var u = -1; var least = float.MaxValue; for (var k = 0; k < net.Count; k++) if (!net.Done[k] && net.Cost[k] < least) { least = net.Cost[k]; u = k; } if (u < 0) break; net.Done[u] = true;
            var su = all[net.Line[u]]; var au = LineStart(su); var eu = au + Along(su) * su.Long;
            for (var j = 0; j < _trenchAllN; j++)
            {
                var v = _trenchAll[j]; if (v == net.Line[u]) continue; var sv = all[v]; var at = net.IndexOf(v); if (at >= 0 && net.Done[at]) continue;
                var reachBoth = (su.Long + sv.Long) / 2 + near; if ((su.X - sv.X) * (su.X - sv.X) + (su.Z - sv.Z) * (su.Z - sv.Z) > reachBoth * reachBoth) continue; // too far apart to meet
                // Joined: an end of v near u's dug part, or an end of u near v's dug part. The way along: to that metre of u, across the gap.
                var best = float.MaxValue; var from = 0f; var entry = 0f; var av = LineStart(sv); var ev = av + Along(sv) * sv.Long;
                for (var e = 0; e < 4; e++)
                {
                    float pm, cm, gap;
                    if (e < 2) { var end = e == 0 ? av : ev; gap = LineOff(su, end, out pm); if (gap > near || !NearestCover(sv, e == 0 ? 0 : sv.Long, out cm)) continue; }
                    else { var end = e == 2 ? au : eu; gap = LineOff(sv, end, out cm); if (gap > near || !NearestCover(su, e == 2 ? 0 : su.Long, out pm)) continue; }
                    var cost = net.Cost[u] + MathF.Abs(pm - net.Entry[u]) + gap; if (cost < best) { best = cost; from = pm; entry = cm; }
                }
                if (best == float.MaxValue || at >= 0 && net.Cost[at] <= best) continue;
                if (at < 0) { at = net.Count++; net.Line[at] = v; net.Done[at] = false; net.Where[v] = at; }
                net.Cost[at] = best; net.Entry[at] = entry; net.Sign[at] = u == 0 ? (from >= net.Entry[0] ? 1 : -1) : net.Sign[u];
                var dv = Along(sv); var cv = new Vector2(dv.Y, -dv.X); var dot = Vector2.Dot(cv, net.N[u]); if (MathF.Abs(dot) < 0.3f) dot = Vector2.Dot(cv, face); net.N[at] = _netKind == Purpose.Wall ? WallOut(sv) : dot >= 0 ? cv : -cv; // the same side round a bend; square on: the side asked; v0.3.4 (v034-walls): a wall's out
            }
        }
        return true;
    }

    /// <summary>How far along net's trench from its point the metre t of its line k is.</summary>
    private static float NetDistance(TrenchNet net, int k, float t) => net.Cost[k] + MathF.Abs(t - net.Entry[k]);

    /// <summary>The way along the trench from a click (a == b) or along a drag (a to b, on or near a dug trench: <see cref="DragAlong"/>) for the squads of the set
    /// (<see cref="FillAdd"/>): every able man a place in it, commands.trenchSpace apart, nearest the click (the drag's stretch, from its middle) first, out both ways, along every line
    /// joined to it; squad after squad sorted by where they stand, so their ways don't cross; the rest behind it in cover. squeeze (one squad alone, v0.1.3 #34): before anyone stands
    /// behind, half places between. face: the side the men face (zero: towards the bugs, <see cref="TrenchFace"/>). Written into the squads' posts. False, posts as they were: no dug
    /// trench there (or the drag doesn't follow one). A full trench: everyone behind it, by its places nearest the click.</summary>
    private bool FillTrench(Vector2 a, Vector2 b, Vector2 face, bool squeeze)
    {
        var c = _d.Commands; if (_w is null || c.TrenchNear <= 0 || c.TrenchSpace <= 0 || _fillN == 0) return false; var men = 0;
        for (var j = 0; j < _fillN; j++) { var q = _squads[_fillSet[j]]; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) men++; } if (men == 0) return false;
        var first = _squads[_fillSet[0]]; if (face == Vector2.Zero) face = TrenchFace(first, a.X, a.Y); if (face == Vector2.Zero) face = new Vector2(0, 1);
        TrenchLines(); var drag = Vector2.DistanceSquared(a, b) > 0.01f; float span = 0;
        if (!drag) { if (!Net(_netA, a, c.TrenchNear, face)) return false; }
        else { if (!DragAlong(ref a, ref b, face, out span)) return false; }

        // Every place in the joined lines, with how far it is from the click along the trench.
        var all = _w.Buildings; var sp = c.TrenchSpace; _plN = 0;
        for (var k = 0; k < _netA.Count; k++)
        {
            var s = all[_netA.Line[k]]; var at = LineStart(s); var dir = Along(s); var many = TrenchPlaces(s.Long, sp, out var p0); var kb = drag ? _netB.IndexOf(_netA.Line[k]) : -1;
            for (var j = squeeze ? -1 : 0; j < many; j++)
            {
                for (var half = 0; half < (squeeze ? 2 : 1); half++)
                {
                    if (j < 0 && half == 0) continue; var t = p0 + (j + half * 0.5f) * sp; if (half == 1 && (t < 0.4f || t > s.Long - 0.4f)) continue; var p = _netKind == Purpose.Wall ? WallStep(s, t) : at + dir * t; /* v0.3.4 (v034-walls): up on the fire step, never in a gateway */ if (!CoversAt(s, t) || _netKind == Purpose.Wall && InGateway(s, t) || IsFlooded(p.X, p.Y) || InGas(p.X, p.Y) || InDanger(p.X, p.Y)) continue; // v0.3.1 (plan 05 H1 step 5): never into gas, fire or a landing shell
                    var da = NetDistance(_netA, k, t); float key, sAt; Vector2 grow;
                    if (drag && kb >= 0) { var db = NetDistance(_netB, kb, t); key = MathF.Max(da, db) - span / 2; sAt = MathF.Sign(da - db) * key; grow = da >= db ? (t >= _netA.Entry[k] ? dir : -dir) : -(t >= _netB.Entry[kb] ? dir : -dir); }
                    else { key = da; sAt = _netA.Sign[k] == 0 ? t - _netA.Entry[k] : _netA.Sign[k] * da; grow = _netA.Sign[k] == 0 ? dir : _netA.Sign[k] * (t >= _netA.Entry[k] ? dir : -dir); }
                    PlacesRoom(_plN + 1); _plP[_plN] = p; _plFace[_plN] = _netA.N[k]; _plKey[_plN] = MathF.Max(0, key) + (half == 1 ? 1e6f : 0); _plS[_plN] = sAt; _plDir[_plN] = grow; _plHalf[_plN] = half == 1; _plIdx[_plN] = _plN; _plN++;
                }
            }
        }
        if (_plN == 0) return false;
        for (var k = 0; k < _plN; k++) _plSort[k] = _plKey[k]; Array.Sort(_plSort, _plIdx, 0, _plN); // nearest first (half places after every whole one)

        // The squads' old posts are no answer now: cleared, so only other squads' men and places given before (_taken) hold a place.
        for (var j = 0; j < _fillN; j++) { var q = _squads[_fillSet[j]]; q.PostX.AsSpan(0, q.Count).Fill(float.NaN); q.PostYaw.AsSpan(0, q.Count).Fill(float.NaN); }
        var t0 = _takenN; var sel = 0; var q0 = first; _filling = true; var whole = TrenchGap; // v0.3.1 (plan 01 2B): a whole place's room is 0.75 x trenchSpace, so two places across a joint both count and a half place never
        try
        {
            for (var n = 0; n < _plN && sel < men; n++)
            {
                var k = _plIdx[n]; var room = _plHalf[k] ? 0.75f : whole; var p = _plP[k]; var held = false;
                for (var o = 0; o < sel && !held; o++) held = Vector2.DistanceSquared(_plP[_plSel[o]], p) < room * room; // two lines meeting: never two men on one spot
                if (held || Held(q0, p, 0, room)) continue; _plSel[sel++] = k;
            }
            var free = sel; // places men may take; when the trench is full, its places nearest the click only show where to stand behind it (review: before, a full trench sent every squad to the one click)
            if (free == 0) for (var n = 0; n < _plN && sel < men; n++) { var k = _plIdx[n]; if (!_plHalf[k]) _plSel[sel++] = k; }
            if (sel == 0) { for (var j = 0; j < _fillN; j++) PutPostsBack(_squads[_fillSet[j]]); return false; }
            for (var o = 0; o < sel; o++) _plSort[o] = _plS[_plSel[o]]; Array.Sort(_plSort, _plSel, 0, sel); // one way along the trench to the other

            // The squads in the order they stand along it, each taking the next run of places; its men likewise.
            Span<float> sk = stackalloc float[_fillN]; Span<int> order = stackalloc int[_fillN];
            for (var j = 0; j < _fillN; j++) { var q = _squads[_fillSet[j]]; order[j] = _fillSet[j]; sk[j] = AlongKey(new Vector2(q.X, q.Z), sel); }
            sk.Sort(order);
            // v0.3.1 (plan 01 D(2), the owner: "next trench within a large radius"): the men this trench can't hold go first to our other trench lines and foxholes within
            // commands.overflowReach of its end nearest them, nearest first, then behind it as before.
            var overN = Overflow(a, free, sel, men, order);
            var next = 0; var over = 0; var step = Math.Max(1, (int)MathF.Round(MathF.Max(c.Space, _d.Squads.PostGap) / sp)); var row = Math.Max(1, (sel + step - 1) / step);
            var widest = 1; for (var j = 0; j < _fillN; j++) widest = Math.Max(widest, _squads[_fillSet[j]].Count); Span<int> who = stackalloc int[widest]; Span<float> wk = stackalloc float[widest];
            foreach (var g in order)
            {
                var q = _squads[g]; var able = 0; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) able++; if (able == 0) continue;
                var w = 0; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { who[w] = i; wk[w++] = AlongKey(new Vector2(_b[q.First + i].X, _b[q.First + i].Z), sel); }
                var inTrench = Math.Max(0, Math.Min(able, free - next)); if (inTrench > 0) { var part = wk[..able]; part.Sort(who[..able]); } // the men in trench order; those over keep theirs
                var mid = Vector2.Zero; var midN = 0;
                for (var m = 0; m < able; m++)
                {
                    var i = who[m]; Vector2 p, nn;
                    if (m < inTrench) { var k = _plSel[next++]; p = _plP[k]; nn = _plFace[k]; if (midN++ == inTrench / 2) mid = nn; }
                    else if (overN > 0) { var k = _ovSel[--overN]; p = _plP[k]; nn = _plFace[k]; } // the next trench past its end (plan 01 D(2))
                    else
                    {
                        // Full: behind it, a row behind every other place from the far end of the squads' order, each near his own spot (as a formation's men: commands.formLeash of the gap).
                        var r = over / row; var j = sel - 1 - over % row * step; if (j < 0) j = 0; var k = _plSel[j]; nn = _plFace[k]; over++;
                        var spot = _plP[k] - nn * (Footing.LipOut + 1.5f + r * 2.5f); var leash = MathF.Max(0.8f, MathF.Max(0, c.FormLeash) * MathF.Min(2.5f, step * sp)); p = RestSpot(q, spot, nn, i, leash);
                    }
                    q.PostX[i] = p.X; q.PostZ[i] = p.Y; q.PostNode[i] = -1; q.PostYaw[i] = MathF.Atan2(nn.X, nn.Y); if (_takenN < _taken.Length) _taken[_takenN++] = p;
                }
                if (midN == 0) mid = _plFace[_plSel[Math.Clamp(next - 1, 0, sel - 1)]]; q.Anchor = -1; q.Face = MathF.Atan2(mid.X, mid.Y);
                var lx = a.X; var lz = a.Y; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) { lx = q.PostX[i]; lz = q.PostZ[i]; } else { q.PostX[i] = lx; q.PostZ[i] = lz; q.PostNode[i] = -1; q.PostYaw[i] = q.Face; } // the dead and hurt keep a place (LayRest)
            }
        }
        finally { _takenN = t0; _filling = false; }
        return true;
    }

    /// <summary>v0.3.1 (plan 01 D(2)): the places for the men the joined trench can't hold. Measured from the end of the trench's places nearest the squads that are left over (the click
    /// when no place was free), our other dug lines and foxholes within commands.overflowReach, nearest first; never one still being dug by a squad or a lone man (their places are
    /// the diggers'). Their places go after the trench's in the scratch (_plP beyond _plN), listed in <see cref="_ovSel"/> nearest last (taken from the end). How many.</summary>
    private int Overflow(Vector2 click, int free, int sel, int men, Span<int> order)
    {
        var c = _d.Commands; var reach = c.OverflowReach; var left = men - free; if (reach <= 0 || left <= 0) return 0; var all = _w!.Buildings; var sp = c.TrenchSpace;
        // Which end: the squads past the places, in the order they take runs, their middle.
        Vector2 mid = default; var midN = 0; var given = 0;
        foreach (var g in order) { var q = _squads[g]; var able = 0; for (var i = 0; i < q.Count; i++) if (_b[q.First + i].Able) able++; if (given + able > free && able > 0) { mid += new Vector2(q.X, q.Z); midN++; } given += able; }
        var end = click; if (free > 0 && sel > 0) { var e0 = _plP[_plSel[0]]; var e1 = _plP[_plSel[Math.Min(free, sel) - 1]]; var m = midN > 0 ? mid / midN : click; end = Vector2.DistanceSquared(e0, m) <= Vector2.DistanceSquared(e1, m) ? e0 : e1; }
        // The lines in reach, nearest first (at most 16 looked at).
        Span<int> line = stackalloc int[16]; Span<float> off = stackalloc float[16]; var n = 0;
        for (var j = 0; j < _trenchAllN; j++)
        {
            var v = _trenchAll[j]; if (_netA.IndexOf(v) >= 0) continue; var s = all[v]; if (s.Fox >= 0 || s.FoxMan >= 0) continue; var d = LineOff(s, end, out _); if (d > reach) continue;
            int at; if (n < line.Length) at = n++; else if (d < off[n - 1]) at = n - 1; else continue;
            while (at > 0 && off[at - 1] > d) { off[at] = off[at - 1]; line[at] = line[at - 1]; at--; } off[at] = d; line[at] = v;
        }
        var got = 0; var start = _plN; if (_ovSel.Length < left) _ovSel = new int[Math.Max(left, _ovSel.Length * 2)];
        for (var j = 0; j < n && got < left; j++)
        {
            var s = all[line[j]]; var a0 = LineStart(s); var dir = Along(s); var many = TrenchPlaces(s.Long, sp, out var p0); LineOff(s, end, out var entry);
            var across = new Vector2(dir.Y, -dir.X); var face = _netKind == Purpose.Wall ? WallOut(s) : sel > 0 && Vector2.Dot(across, _plFace[_plSel[0]]) < 0 ? -across : across; // the same side as the full trench's men (v0.3.4, v034-walls: a wall's out)
            // Its places outwards from the metre nearest the end.
            var j0 = Math.Clamp((int)MathF.Round((entry - p0) / sp), 0, many - 1);
            for (var step = 0; step < 2 * many && got < left; step++)
            {
                var jj = j0 + (step % 2 == 0 ? step / 2 : -(step + 1) / 2); if (jj < 0 || jj >= many) continue; var t = p0 + jj * sp; var p = _netKind == Purpose.Wall ? WallStep(s, t) : a0 + dir * t; if (!CoversAt(s, t) || _netKind == Purpose.Wall && InGateway(s, t) || IsFlooded(p.X, p.Y) || InGas(p.X, p.Y) || InDanger(p.X, p.Y)) continue;
                var held = false; for (var o = start; o < _plN && !held; o++) held = Vector2.DistanceSquared(_plP[o], p) < TrenchGap * TrenchGap; if (held || Held(_squads[order[0]], p, 0, TrenchGap)) continue;
                PlacesRoom(_plN + 1); _plP[_plN] = p; _plFace[_plN] = face; _plHalf[_plN] = false; _ovSel[got++] = _plN; _plN++;
            }
        }
        // Taken from the end of the list: the nearest go to the first men over.
        for (int x = 0, y = got - 1; x < y; x++, y--) (_ovSel[x], _ovSel[y]) = (_ovSel[y], _ovSel[x]);
        return got;
    }
    [Save.Made("scratch of FillTrench")] private int[] _ovSel = new int[16];

    /// <summary>Where p stands along the chosen places (their S, one way along the trench to the other): the nearest place's, moved by how far p is past it along the trench.</summary>
    private float AlongKey(Vector2 p, int sel)
    {
        var best = 0; var bd = float.MaxValue; for (var o = 0; o < sel; o++) { var d = Vector2.DistanceSquared(_plP[_plSel[o]], p); if (d < bd) { bd = d; best = o; } }
        var k = _plSel[best]; return _plS[k] + Vector2.Dot(p - _plP[k], _plDir[k]);
    }

    /// <summary>The posts of a squad FillTrench cleared and then gave up on, put back as the dead and hurt keep them: where it stands. Only when not one place was free.</summary>
    private void PutPostsBack(Squad q) { for (var i = 0; i < q.Count; i++) { ref var b = ref _b[q.First + i]; q.PostX[i] = b.X; q.PostZ[i] = b.Z; q.PostNode[i] = -1; } }

    /// <summary>A drag from a to b follows a dug trench (v0.1.4, note 11: bends too): either at least commands.trenchShare of the straight drag lies within 1.5 m of a trench (as before),
    /// or both ends are within half commands.trenchNear (at least 1.5 m) of one joined trench and the way along it between them is about as long as the drag (between trenchShare and 1 / trenchShare of it).
    /// a, b become the first and last points of the drag on the trench; span: the way along the trench between them. Fills <see cref="_netA"/> from a and <see cref="_netB"/> from b.</summary>
    private bool DragAlong(ref Vector2 a, ref Vector2 b, Vector2 face, out float span)
    {
        var c = _d.Commands; span = 0; var len = Vector2.Distance(a, b); var share = Math.Clamp(c.TrenchShare, 0.05f, 1); const int Looks = 16; Vector2 from = default, to = default; var on = 0;
        for (var k = 0; k < Looks; k++) { var p = Vector2.Lerp(a, b, k / (Looks - 1f)); if (TrenchNear(p.X, p.Y, 1.5f, default, out _, out _) < 0) continue; if (on == 0) from = p; to = p; on++; }
        var straight = c.TrenchShare > 0 && on >= c.TrenchShare * Looks;
        if (!straight)
        {
            var ends = MathF.Max(1.5f, c.TrenchNear / 2); // both ends on it (a line dragged a few metres in front of a trench stays in front of it)
            if (TrenchNear(a.X, a.Y, ends, default, out _, out _) < 0 || TrenchNear(b.X, b.Y, ends, default, out _, out _) < 0) return false; from = a; to = b;
        }
        if (!Net(_netA, from, c.TrenchNear, face)) return false; var kb = TrenchNear(to.X, to.Y, straight ? 1.5f : MathF.Max(1.5f, c.TrenchNear / 2), default, out var tb, out _); var ib = kb < 0 ? -1 : _netA.IndexOf(kb); if (ib < 0) return false;
        span = NetDistance(_netA, ib, tb); if (!straight && (span < share * len || span > len / share + 2 * c.TrenchNear)) return false; // across a trench, or round a far bend: not along it
        if (!Net(_netB, to, straight ? 1.5f : MathF.Max(1.5f, c.TrenchNear / 2), face)) return false; a = from; b = to; return true;
    }
}
