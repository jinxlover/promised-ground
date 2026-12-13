namespace Dirtside.Sim.Battle;

// v0.1.2 (drive W3; B12 2.4, the owner: "pathfinding advanced and intelligent"). OWNER: the drive track. A computer driver's way: the vehicle layer for each running gear.
// A grid of drive.json plan.cell squares, plan.side across, laid over the vehicle and the way ahead (the war's long way, WayMaps, gives the far point when the goal is further).
// A square is shut to a vehicle where something that stands is nearer than half its width (Footing.ShutWide), where a parked vehicle stands, where it is a wall or deep water, where
// the ground is steeper than it climbs, a hole deeper than a wheeled one goes into, or bog it would sink in (computer drivers go round it: board q54). Men of ours make a square
// dearer (it plans round them). A trench is crossed only straight over and only where it is no wider along that line than its kind's trenchGap (board q53: trucks the narrow ones).
// A* over the squares, at most plan.most looked at; then the way is pulled straight between corners it can drive past, and the corner points (at most wayPoints) are its way.
// v0.3.9: one that stands in a building's block (parked on an outline when work began) plans out of it: that block's squares, and those beside it, may be crossed, dearly.
// No way at all: the plan fails, which counts towards its tries ("Can't get there", never a loop). One thread (StepDrive); nothing is allocated after the planner is made.
public sealed partial class BattleSim
{
    [Save.Made("scratch of the one thread that plans")] private float[] _pG = [];
    [Save.Made("the same")] private int[] _pFrom = [], _pHeap = [], _pPath = [];
    [Save.Made("the same")] private float[] _pHeapF = [], _pWet = [];
    [Save.Made("the same")] private ushort[] _pSeen = [], _pDone = [], _pCostAt = [], _pWetAt = [];
    [Save.Made("the same")] private byte[] _pShut = [], _pCost = [], _pMen = [], _pJump = [];
    [Save.Made("the same")] private int _pSide, _pHeapN, _pWetSide; [Save.Made("the same")] private ushort _pStamp; [Save.Made("the same")] private float _pCell, _pX0, _pZ0;
    [Save.Made("the same")] private int _pRelaxS, _pRelaxG, _pRelax;
    /// <summary>v0.3.9: the building whose block the vehicle stands in as this plan is made (its place in the list + 1; 0 none): it is let out of that one.</summary>
    [Save.Made("the same")] private int _pOut;
    private const byte WayShut = 1, WayTrench = 255, WayLeave = 254, WayFlat = 10;

    /// <summary>Makes the planner's grids once (sized from drive.json plan).</summary>
    private void EnsurePlanner()
    {
        var p = PlanNumbers; var side = Math.Clamp(p.Side, 32, 256); var cell = Math.Clamp(p.Cell, 0.5f, 8); if (_pSide == side && _pCell == cell) return; _pSide = side; _pCell = cell; var n = side * side;
        _pG = new float[n]; _pFrom = new int[n]; _pHeap = new int[n * 2]; _pHeapF = new float[n * 2]; _pPath = new int[n]; _pSeen = new ushort[n]; _pDone = new ushort[n]; _pCostAt = new ushort[n];
        _pShut = new byte[n]; _pCost = new byte[n]; _pMen = new byte[n]; _pJump = new byte[n]; _pWetSide = (int)MathF.Ceiling(side * cell / MathF.Max(1, p.WetCell)) + 2; _pWet = new float[_pWetSide * _pWetSide]; _pWetAt = new ushort[_pWetSide * _pWetSide]; _pStamp = 0;
    }

    private void NextStamp()
    {
        if (++_pStamp != 0) return; Array.Clear(_pSeen); Array.Clear(_pDone); Array.Clear(_pCostAt); Array.Clear(_pWetAt); _pStamp = 1;
    }

    /// <summary>Plans slot t's way to its goal (or as far towards it as the grid reaches).</summary>
    private void PlanWay(int t)
    {
        var i = FirstTruck + t; ref var b = ref _b[i]; ref var d = ref _drive[t]; var k = DK(b.Kind); _planKind = k; var p = PlanNumbers; int side = _pSide; var c = _pCell; d.PlannedAt = _tick;
        float gx = d.GoalX, gz = d.GoalZ, dx = gx - b.X, dz = gz - b.Z, far = MathF.Sqrt(dx * dx + dz * dz), reach = side * c * 0.42f; var partial = false;
        if (far > reach)
        {
            partial = true; // the long way (WayMaps) gives a point further on; else straight towards it
            if (_task[i].Way > 0 && _w!.Ways.Next(_task[i].Way - 1, b.X, b.Z, out var nx, out var nz, 12, true) && (nx - b.X) * (nx - b.X) + (nz - b.Z) * (nz - b.Z) < reach * reach) { gx = nx; gz = nz; }
            else { gx = b.X + dx / far * reach; gz = b.Z + dz / far * reach; }
        }
        _pX0 = (b.X + gx) * 0.5f - side * c * 0.5f; _pZ0 = (b.Z + gz) * 0.5f - side * c * 0.5f; NextStamp(); _pOut = _g.Stuck(b.X, b.Z) ? _g.OwnerAt(b.X, b.Z) : 0; // deep water is nobody's: 0
        // What it can't stand beside: buildings (room for its width), parked vehicles; and where our men stand.
        Array.Clear(_pShut); _g.ShutWide(_pX0, _pZ0, side, c, _pShut, k.Wide * 0.5f + 0.4f); if (b.Side == Side.Humans) ShutRidges(_pX0, _pZ0, side, c, _pShut, k.Wide * 0.5f); /* v0.3.4 (v034-walls): our wheels never cross their Ridge */ ShutParked(t, k); MarkMen(i);
        var s0 = CellOf(b.X, b.Z); var g0 = CellOf(gx, gz); _pRelax = (int)MathF.Ceiling((k.Long * 0.5f + k.Wide * 0.5f + 1) / c); _pRelaxS = s0; _pRelaxG = g0;
        if (s0 < 0 || g0 < 0) { d.Plan = 3; return; }
        if (Cost(g0 % side, g0 / side) is 0 or WayTrench or WayLeave) { g0 = Nearest(g0); _pRelaxG = g0; if (g0 < 0) { d.Plan = 3; return; } }
        var end = Search(s0, g0, k, Math.Max(100, p.Most)); if (end != g0) partial = true;
        if (end < 0 || end == s0) { d.Plan = 3; d.WayN = 0; return; }
        // The squares from the start to the end, then pulled straight: corners only.
        var n = 0; for (var at = end; at >= 0 && n < _pPath.Length; at = _pFrom[at]) _pPath[n++] = at; Array.Reverse(_pPath, 0, n);
        var o = t * DriveWayMost * 3; var most = Math.Clamp(k.WayPoints, 2, DriveWayMost); var w = 0; var a = 0;
        void Put(int cell, bool jump) { if (w >= most) { partial = true; return; } _driveWay[o + w * 3] = _pX0 + (cell % side + 0.5f) * c; _driveWay[o + w * 3 + 1] = _pZ0 + (cell / side + 0.5f) * c; _driveWay[o + w * 3 + 2] = jump ? 1 : 0; w++; }
        for (var j = 1; j < n && w < most; j++)
        {
            if (_pJump[_pPath[j]] != 0)
            {
                // A trench crossed: first a point a vehicle's length before it on the line of the crossing (so it comes at the trench square on), then the edge, then over.
                int from = _pPath[j - 1], to = _pPath[j]; float ux = to % side - from % side, uz = to / side - from / side, ul = MathF.Sqrt(ux * ux + uz * uz); ux /= ul; uz /= ul; var back = (k.Long * 0.6f + 2) / c;
                var lead = CellOf(_pX0 + (from % side + 0.5f - ux * back) * c, _pZ0 + (from / side + 0.5f - uz * back) * c); if (lead >= 0 && lead != _pPath[a] && Open(lead) is not (0 or WayTrench) && Straight(_pPath[a], lead) && Straight(lead, from)) Put(lead, false);
                if (j - 1 != a) Put(from, false); Put(to, true); a = j; continue;
            }
            if (Straight(_pPath[a], _pPath[j])) continue; if (j - 1 == a) { Put(_pPath[j], false); a = j; } else { Put(_pPath[j - 1], false); a = j - 1; }
        }
        if (w < most && a != n - 1) Put(_pPath[n - 1], false);
        if (!partial && w > 0 && _driveWay[o + (w - 1) * 3 + 2] == 0) { _driveWay[o + (w - 1) * 3] = d.GoalX; _driveWay[o + (w - 1) * 3 + 1] = d.GoalZ; } // the very spot it was sent to
        if (partial && w > 0 && (_driveWay[o + (w - 1) * 3] - b.X) * (_driveWay[o + (w - 1) * 3] - b.X) + (_driveWay[o + (w - 1) * 3 + 1] - b.Z) * (_driveWay[o + (w - 1) * 3 + 1] - b.Z) < 16) { d.Plan = 3; d.WayN = 0; return; } // no nearer than where it stands: a failed try
        d.WayN = w; d.WayAt = 0; d.Plan = 2; d.Partial = partial;
    }

    private int CellOf(float x, float z) { int ix = (int)MathF.Floor((x - _pX0) / _pCell), iz = (int)MathF.Floor((z - _pZ0) / _pCell); return (uint)ix < (uint)_pSide && (uint)iz < (uint)_pSide ? iz * _pSide + ix : -1; }

    /// <summary>Squares under other vehicles standing still (with room for this one's width) are shut.</summary>
    private void ShutParked(int t, BattleData.DriveKind k)
    {
        var side = _pSide; var c = _pCell; var clear = k.Wide * 0.5f + 0.4f;
        for (var o = 0; o < TruckSlots; o++)
        {
            if (o == t) continue; ref readonly var v = ref _vbox[o]; if (!v.Live || v.VX * v.VX + v.VZ * v.VZ > 0.25f) continue; var r = v.HL + v.HW + clear + c;
            int ax = Math.Max(0, (int)((v.X - r - _pX0) / c)), bx = Math.Min(side - 1, (int)((v.X + r - _pX0) / c)), az = Math.Max(0, (int)((v.Z - r - _pZ0) / c)), bz = Math.Min(side - 1, (int)((v.Z + r - _pZ0) / c));
            for (var z = az; z <= bz; z++) for (var x = ax; x <= bx; x++)
            {
                float dx = _pX0 + (x + 0.5f) * c - v.X, dz = _pZ0 + (z + 0.5f) * c - v.Z, u = MathF.Abs(dx * -v.C + dz * v.S) - v.HW, w = MathF.Abs(dx * v.S + dz * v.C) - v.HL;
                if (MathF.Max(0, u) * MathF.Max(0, u) + MathF.Max(0, w) * MathF.Max(0, w) < clear * clear) _pShut[z * side + x] = WayShut;
            }
        }
    }

    /// <summary>How many of our men on foot stand in each square (they make it dearer).</summary>
    private void MarkMen(int self)
    {
        Array.Clear(_pMen); var end = Math.Min(_b.Length, FirstBug);
        for (var j = 0; j < end; j++)
        {
            ref readonly var m = ref _b[j]; if (j == self || m.Act == Act.Dead || m.Gone || m.Riding || m.InTrench || m.Role == Role.Driver || m.Within >= 0) continue; var at = CellOf(m.X, m.Z); if (at >= 0 && _pMen[at] < 250) _pMen[at]++;
        }
    }

    /// <summary>The nearest open square to a shut one (within ten), or -1.</summary>
    private int Nearest(int cell)
    {
        var side = _pSide; int cx = cell % side, cz = cell / side;
        for (var r = 1; r <= 10; r++) for (var oz = -r; oz <= r; oz++) for (var ox = -r; ox <= r; ox++)
        {
            if (Math.Max(Math.Abs(ox), Math.Abs(oz)) != r) continue; int x = cx + ox, z = cz + oz; if ((uint)x >= (uint)side || (uint)z >= (uint)side) continue; if (Cost(x, z) is not (0 or WayTrench or WayShut or WayLeave)) return z * side + x;
        }
        return -1;
    }

    /// <summary>What crossing a square costs (flat ground 10), 0 shut for good, WayShut too near something (passable only near the start and the goal), WayTrench a trench, WayLeave the block
    /// it stands in and must get out of (very dear, so it leaves by the nearest side).
    /// Worked out once a plan.</summary>
    private byte Cost(int x, int z)
    {
        var side = _pSide; var idx = z * side + x; if (_pCostAt[idx] == _pStamp) return _pCost[idx]; _pCostAt[idx] = _pStamp; return _pCost[idx] = CostNow(x, z, idx);
    }

    private byte CostNow(int x, int z, int idx)
    {
        var side = _pSide; var c = _pCell; if (x <= 0 || z <= 0 || x >= side - 1 || z >= side - 1) return 0; float px = _pX0 + (x + 0.5f) * c, pz = _pZ0 + (z + 0.5f) * c; var edge = _g.Half - 8;
        if (MathF.Abs(px) > edge || MathF.Abs(pz) > edge) return 0; if (_g.Stuck(px, pz)) return _pOut != 0 && _g.OwnerAt(px, pz) == _pOut && OutThrough(idx) ? WayLeave : (byte)0; if (_g.Water(px, pz) > 0.6f) return 0;
        var k = _planKind!; var hc = _g.Walk(px, pz); float h0 = _g.Walk(px - c * 0.5f, pz), h1 = _g.Walk(px + c * 0.5f, pz), h2 = _g.Walk(px, pz - c * 0.5f), h3 = _g.Walk(px, pz + c * 0.5f);
        float gx = (h1 - h0) / c, gz = (h3 - h2) / c; var grade = MathF.Sqrt(gx * gx + gz * gz); if (!float.IsFinite(grade) || grade > MathF.Max(k.ClimbMost, k.SideMost)) return 0;
        if (k.Wheels && k.CraterDeep > 0) { var r = MathF.Max(2.5f, c * 1.5f); var ring = (_g.Walk(px - r, pz) + _g.Walk(px + r, pz) + _g.Walk(px, pz - r) + _g.Walk(px, pz + r)) * 0.25f; if (ring - hc > k.CraterDeep) return 0; }
        if (_g.Dug(px, pz)) return WayTrench;
        var soft = SoftAt(WetCached(px, pz), px, pz); if (soft >= k.BogAt) return 0;
        if (_pShut[idx] != 0) return WayShut;
        var cost = WayFlat + grade * 40 / MathF.Max(0.1f, MathF.Min(k.ClimbMost, k.SideMost)) * 0.5f + soft * 30 + _pMen[idx] * 25; return (byte)Math.Clamp(cost, WayFlat, 250);
    }
    [Save.Made("the kind being planned for")] private BattleData.DriveKind? _planKind;

    /// <summary>The land's wetness, read in plan.wetCell squares and kept for the plan.</summary>
    private float WetCached(float x, float z)
    {
        var cell = MathF.Max(1, PlanNumbers.WetCell); int ix = Math.Clamp((int)((x - _pX0) / cell), 0, _pWetSide - 1), iz = Math.Clamp((int)((z - _pZ0) / cell), 0, _pWetSide - 1); var at = iz * _pWetSide + ix;
        if (_pWetAt[at] != _pStamp) { _pWetAt[at] = _pStamp; _pWet[at] = WetAt(_pX0 + (ix + 0.5f) * cell, _pZ0 + (iz + 0.5f) * cell); } return _pWet[at];
    }

    /// <summary>Whether a square near the start or the goal (where a vehicle parked by a wall must be let out) may be crossed though shut.</summary>
    private bool Relaxed(int cell)
    {
        var side = _pSide; int x = cell % side, z = cell / side;
        return Math.Max(Math.Abs(x - _pRelaxS % side), Math.Abs(z - _pRelaxS / side)) <= _pRelax || Math.Max(Math.Abs(x - _pRelaxG % side), Math.Abs(z - _pRelaxG / side)) <= _pRelax;
    }
    private byte Open(int cell) { var v = Cost(cell % _pSide, cell / _pSide); return v == WayShut ? Relaxed(cell) || BesideOut(cell) ? (byte)30 : (byte)0 : v; }
    /// <summary>v0.3.9: a square of the block it stands in may be crossed: anywhere in a building; of a wall (one owner for its whole length) only the piece it stands on.</summary>
    private bool OutThrough(int cell)
    {
        if ((uint)(_pOut - 1) >= (uint)_w!.Buildings.Count) return false; if (_w.Buildings[_pOut - 1].Long <= 0) return true;
        return Math.Max(Math.Abs(cell % _pSide - _pRelaxS % _pSide), Math.Abs(cell / _pSide - _pRelaxS / _pSide)) <= _pRelax;
    }
    /// <summary>v0.3.9: a square too near the walls of the building it must get out of: it may be crossed too, or it would be let into the open nowhere.</summary>
    private bool BesideOut(int cell)
    {
        if (_pOut == 0 || (uint)(_pOut - 1) >= (uint)_w!.Buildings.Count) return false; var s = _w.Buildings[_pOut - 1]; if (s.Long > 0) return false; var d = KindOf(s); var clear = _planKind!.Wide * 0.5f + 0.75f + _pCell; // as ShutWide: the block's margin and the vehicle's room
        var (sn, cs) = MathF.SinCos(s.Yaw); float dx = _pX0 + (cell % _pSide + 0.5f) * _pCell - s.X, dz = _pZ0 + (cell / _pSide + 0.5f) * _pCell - s.Z;
        return MathF.Abs(dx * cs - dz * sn) <= d.HalfWide + clear && MathF.Abs(dx * sn + dz * cs) <= d.HalfDeep + clear;
    }

    /// <summary>A* from s to g. The square reached (g, or the nearest to it found within <paramref name="most"/> squares looked at), or -1.</summary>
    private int Search(int s, int g, BattleData.DriveKind k, int most)
    {
        _planKind = k; var side = _pSide; var c = _pCell; var stamp = _pStamp; _pHeapN = 0; int gx = g % side, gz = g / side;
        float H(int cell) { int ax = Math.Abs(cell % side - gx), az = Math.Abs(cell / side - gz); return (Math.Max(ax, az) + 0.4142f * Math.Min(ax, az)) * c * WayFlat; }
        _pG[s] = 0; _pFrom[s] = -1; _pJump[s] = 0; _pSeen[s] = stamp; Push(s, H(s)); var best = s; var bestH = H(s); var looked = 0;
        while (_pHeapN > 0)
        {
            var cur = Pop(); if (_pDone[cur] == stamp) continue; _pDone[cur] = stamp; if (cur == g) return g; if (++looked > most) break; var hc = H(cur); if (hc < bestH) { bestH = hc; best = cur; }
            int cx = cur % side, cz = cur / side; var here = cur == s ? (byte)WayFlat : Open(cur);
            for (var dir = 0; dir < 8; dir++)
            {
                int ox = dir switch { 0 => 1, 1 => -1, 2 or 3 => 0, 4 or 6 => 1, _ => -1 }, oz = dir switch { 0 or 1 => 0, 2 => 1, 3 => -1, 4 or 5 => 1, _ => -1 }; int nx = cx + ox, nz = cz + oz;
                if ((uint)nx >= (uint)side || (uint)nz >= (uint)side) continue; var nb = nz * side + nx; if (_pDone[nb] == stamp) continue; var cost = Open(nb); if (cost == 0) continue;
                if (ox != 0 && oz != 0 && (Open(cz * side + nx) is 0 or WayTrench || Open(nz * side + cx) is 0 or WayTrench)) continue; // no cutting corners
                var len = ox != 0 && oz != 0 ? 1.4142f * c : c;
                if (cost == WayTrench)
                {
                    // Straight over the trench, if it is no wider than the kind crosses along this line, to the first open square past it.
                    var ux = ox / MathF.Sqrt(ox * ox + oz * oz); var uz = oz / MathF.Sqrt(ox * ox + oz * oz); float px = _pX0 + (cx + 0.5f) * c, pz = _pZ0 + (cz + 0.5f) * c;
                    var on = 0f; while (on < c * 4 && !_g.Dug(px + ux * on, pz + uz * on)) on += 0.25f; if (on >= c * 4 || TooWide(px + ux * on, pz + uz * on, ux, uz, k.TrenchGap)) continue;
                    int lx = nx, lz = nz, land = -1; for (var step = 0; step < 4; step++) { lx += ox; lz += oz; if ((uint)lx >= (uint)side || (uint)lz >= (uint)side) break; var v = Open(lz * side + lx); if (v == 0) break; if (v != WayTrench) { land = lz * side + lx; break; } }
                    if (land < 0 || _pDone[land] == stamp) continue; var across = (step2(lx - cx, lz - cz)) * c; Relax(land, cur, _pG[cur] + across * WayFlat * 3 + 40, true, H(land)); continue;
                }
                Relax(nb, cur, _pG[cur] + len * (here + cost) * 0.5f, false, H(nb));
            }
        }
        return best == s || bestH > H(s) - c * WayFlat ? -1 : best;
        static float step2(int x, int z) => MathF.Sqrt(x * x + z * z);
    }

    private void Relax(int cell, int from, float g, bool jump, float h)
    {
        if (_pSeen[cell] == _pStamp && g >= _pG[cell]) return; _pSeen[cell] = _pStamp; _pG[cell] = g; _pFrom[cell] = from; _pJump[cell] = (byte)(jump ? 1 : 0); Push(cell, g + h);
    }

    private void Push(int cell, float f)
    {
        if (_pHeapN >= _pHeap.Length) return; var at = _pHeapN++; while (at > 0) { var up = (at - 1) >> 1; if (_pHeapF[up] <= f) break; _pHeap[at] = _pHeap[up]; _pHeapF[at] = _pHeapF[up]; at = up; } _pHeap[at] = cell; _pHeapF[at] = f;
    }

    private int Pop()
    {
        var top = _pHeap[0]; var n = --_pHeapN; if (n == 0) return top; var cell = _pHeap[n]; var f = _pHeapF[n]; var at = 0;
        while (true) { var l = at * 2 + 1; if (l >= n) break; var r = l + 1; var m = r < n && _pHeapF[r] < _pHeapF[l] ? r : l; if (_pHeapF[m] >= f) break; _pHeap[at] = _pHeap[m]; _pHeapF[at] = _pHeapF[m]; at = m; }
        _pHeap[at] = cell; _pHeapF[at] = f; return top;
    }

    /// <summary>A vehicle can drive straight from one square to the other: every square on the line open and no trench.</summary>
    private bool Straight(int a, int b)
    {
        var side = _pSide; float ax = a % side + 0.5f, az = a / side + 0.5f, bx = b % side + 0.5f, bz = b / side + 0.5f, dx = bx - ax, dz = bz - az; var n = (int)(MathF.Max(MathF.Abs(dx), MathF.Abs(dz)) * 2) + 1;
        for (var s = 1; s < n; s++) { int x = (int)(ax + dx * s / n), z = (int)(az + dz * s / n); var v = Open(z * side + x); if (v is 0 or WayTrench) return false; }
        return true;
    }
}
