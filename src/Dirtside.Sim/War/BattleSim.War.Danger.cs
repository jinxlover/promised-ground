namespace Dirtside.Sim.Battle;

// v0.3.1, v031-bugmove (E:/Dirtside-data/v031-prep/03-bug-movement.md B.1): the Hive's danger maps. Where its bugs died, were hit and burned, so the living go round it.
// Near map: 16 m squares, a 90 s memory, kept in pages of 256 m only where there was fighting (a pool made once at war start, never saved: after a load the fight starts with fresh eyes).
// Far map: 64 m squares (the way maps' own squares) over the whole planet, a 30 minute memory, saved: the Hive's memory of killing grounds from one attack to the next.
// Each square keeps a value and the tick it was last written; it fades on read (half-lives in hive.json danger). Written only on one thread (the deed pass, Kill, the fires' second,
// the Porters' Home deed); bodies and households only read. Nothing here allocates after the maps are made.
public sealed partial class BattleSim
{
    private const int NearCell = 16, FarCell = 64, PageSide = 16, PageSquares = PageSide * PageSide;

    // ---- The far map (saved). Side: squares along one side of the planet (sized on first use, so an old save without it starts empty).
    private float[] _farV = []; private int[] _farT = []; private int _farSide;
    /// <summary>Writes into the far map so far: the bug way maps are made again when it changes (WayMaps.Turn).</summary>
    private int _farWrites;
    /// <summary>The far map's sweep: the row it zeroes next (one a second).</summary>
    private int _farSweep;

    // ---- The near map (made again after a load). By page: the 256 m square it holds (-1 free) and the tick of its last write; by 256 m square: its page (-1 none).
    [Save.Made("v0.3.1: the near danger map is 90 s of memory; a loaded war starts with fresh eyes")] private float[] _nearV = [];
    [Save.Made("v0.3.1: the near danger map")] private int[] _nearT = [], _pageSq = [], _pageAt = [], _pageOf = [];
    [Save.Made("v0.3.1: the near danger map")] private int _pageSweep, _nearSide;
    [Save.Made("v0.3.1: worked out from hive.json danger")] private float _nearK = -1, _farK = -1;

    /// <summary>v0.3.1 (03 B.3): big carcasses of its own (dead Tunnel and Shield bugs) the living take cover behind: body places, a ring.</summary>
    [Save.Made("v0.3.1: the dead are found again by the next deaths; cover only")] private readonly int[] _carcass = new int[64];
    [Save.Made("v0.3.1: the ring's next place")] private int _carcassN;

    private BattleData.DangerData Dgr => _d.Danger;

    // ---- v0.3.1 (03 A.3): the narrow map: 4 m squares within stride.narrow of an open tunnel mouth (a bug hole, a burrow's mouth) or a building's door, where bugs don't swerve.
    // Stamped again once a second on the war's thread; bodies only read it.
    private const float NarrowCell = 4;
    [Save.Made("v0.3.1: stamped again from the buildings within a second")] private byte[] _narrow = [];
    [Save.Made("v0.3.1: the narrow map")] private int _narrowSide;
    /// <summary>v0.3.1 (03 B.5): by body: a man the others lean on (a medic, an engineer, a launcher, a man carrying something), marked in SnapBodies so a bug's Prey reads no live body.</summary>
    [Save.Made("v0.3.1: marked again in every snapshot")] private bool[] _leanOn = [];

    /// <summary>Once a second, one thread: the narrow map, stamped afresh.</summary>
    private void StampNarrow()
    {
        var half = _g.Half; var side = Math.Max(1, (int)MathF.Ceiling(2 * half / NarrowCell)); if (_narrowSide != side || _narrow.Length != side * side) { _narrowSide = side; _narrow = new byte[side * side]; } else Array.Clear(_narrow);
        var r = Sd.Narrow; if (r <= 0 || _w is null) return;
        foreach (var s in _w.Buildings)
        {
            if (s.Ruin || s.Built < 1) continue; var d = KindOf(s);
            if (d.Name == "bug_hole") { Stamp(s.X, s.Z, r + MathF.Max(d.HalfWide, d.HalfDeep)); continue; }
            if (d.Ports is null) continue; float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw);
            foreach (var p in d.Ports) if (p.Kind == "door") Stamp(s.X + p.X * c + p.Z * n, s.Z - p.X * n + p.Z * c, r);
        }
        foreach (var m in _burrows) Stamp(m.MouthX, m.MouthZ, r);
    }

    private void Stamp(float x, float z, float r)
    {
        var half = _g.Half; var reach = r + NarrowCell * 0.71f; int x0 = Math.Max(0, (int)((x - reach + half) / NarrowCell)), x1 = Math.Min(_narrowSide - 1, (int)((x + reach + half) / NarrowCell));
        int z0 = Math.Max(0, (int)((z - reach + half) / NarrowCell)), z1 = Math.Min(_narrowSide - 1, (int)((z + reach + half) / NarrowCell));
        for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1; cx++) { float dx = (cx + 0.5f) * NarrowCell - half - x, dz = (cz + 0.5f) * NarrowCell - half - z; if (dx * dx + dz * dz <= reach * reach) _narrow[cz * _narrowSide + cx] = 1; }
    }

    /// <summary>Within stride.narrow of a tunnel mouth or a door (the narrow map). Any thread: reads only.</summary>
    private bool NarrowAt(float x, float z)
    {
        if (_narrowSide == 0) return false; var half = _g.Half; int cx = (int)((x + half) / NarrowCell), cz = (int)((z + half) / NarrowCell);
        return (uint)cx < (uint)_narrowSide && (uint)cz < (uint)_narrowSide && _narrow[cz * _narrowSide + cx] != 0;
    }

    /// <summary>Sizes the maps for this planet when they are first wanted (a new war, or a loaded one whose save lacked them). One thread.</summary>
    private void SizeDanger()
    {
        var half = _g.Half; var far = (int)MathF.Ceiling(2 * half / FarCell); if (_farSide != far || _farV.Length != far * far) { _farSide = far; _farV = new float[far * far]; _farT = new int[far * far]; }
        var side = (int)MathF.Ceiling(2 * half / (NearCell * PageSide)); var pages = Math.Clamp(Dgr.Pages, 16, 8192);
        if (_nearSide != side || _pageSq.Length != pages) { _nearSide = side; _pageOf = new int[side * side]; Array.Fill(_pageOf, -1); _pageSq = new int[pages]; Array.Fill(_pageSq, -1); _pageAt = new int[pages]; _nearV = new float[pages * PageSquares]; _nearT = new int[pages * PageSquares]; }
        _nearK = MathF.Log(2) / MathF.Max(1, Dgr.Near) * Dt; _farK = MathF.Log(2) / MathF.Max(1, Dgr.Far) * Dt;
    }

    private bool DangerReady => _w is not null && _farV.Length > 0 && _pageSq.Length > 0 && _nearK > 0;

    /// <summary>A value written at tick <paramref name="at"/>, faded to now; below danger.least it reads 0.</summary>
    private float Faded(float v, int at, float k) { if (v <= 0) return 0; var f = v * MathF.Exp(-(_tick - at) * k); return f < Dgr.Least ? 0 : f; }

    /// <summary>The far map's square of a place (the way maps' 64 m square), or -1 off the planet.</summary>
    private int FarAt(float x, float z) { if (_farSide == 0) return -1; var half = _g.Half; int cx = (int)((x + half) / FarCell), cz = (int)((z + half) / FarCell); return (uint)cx < (uint)_farSide && (uint)cz < (uint)_farSide ? cz * _farSide + cx : -1; }

    /// <summary>The near map's value at a place, faded (0 where no page is). Any thread: reads only.</summary>
    private float NearDanger(float x, float z)
    {
        if (!DangerReady) return 0; var half = _g.Half; int sx = (int)((x + half) / NearCell), sz = (int)((z + half) / NearCell), px = sx / PageSide, pz = sz / PageSide;
        if ((uint)px >= (uint)_nearSide || (uint)pz >= (uint)_nearSide) return 0; var page = _pageOf[pz * _nearSide + px]; if (page < 0) return 0; var at = page * PageSquares + (sz % PageSide) * PageSide + sx % PageSide; return Faded(_nearV[at], _nearT[at], _nearK);
    }

    /// <summary>The far map's value at a place, faded. Any thread: reads only.</summary>
    private float FarDanger(float x, float z) { if (!DangerReady) return 0; var c = FarAt(x, z); return c < 0 ? 0 : Faded(_farV[c], _farT[c], _farK); }

    /// <summary>For the bug way maps (WayMaps, the table-making phase: nothing writes then): what crossing far square c costs more, min(danger.wayMost, far × danger.wayWeight).</summary>
    internal int FarDangerStep(int c) { if (!DangerReady || (uint)c >= (uint)_farV.Length) return 0; var v = Faded(_farV[c], _farT[c], _farK); return v <= 0 ? 0 : (int)MathF.Min(Dgr.WayMost, v * Dgr.WayWeight); }
    /// <summary>For the bug way maps: one number that changes whenever the far map is written.</summary>
    internal ulong FarDangerPrint => (ulong)(uint)_farWrites;

    /// <summary>Adds to the near map at a 16 m square (sx, sz), taking a page for its 256 m square if it has none (the free one, else the one written longest ago). One thread.</summary>
    private void NearAdd(int sx, int sz, float v)
    {
        if (!DangerReady || v <= 0) return; int px = sx / PageSide, pz = sz / PageSide; if (sx < 0 || sz < 0 || (uint)px >= (uint)_nearSide || (uint)pz >= (uint)_nearSide) return; var sq = pz * _nearSide + px; var page = _pageOf[sq];
        if (page < 0)
        {
            var oldest = 0; for (var k = 0; k < _pageSq.Length; k++) { if (_pageSq[k] < 0) { oldest = k; break; } if (_pageAt[k] < _pageAt[oldest]) oldest = k; }
            page = oldest; if (_pageSq[page] >= 0) _pageOf[_pageSq[page]] = -1; _pageSq[page] = sq; _pageOf[sq] = page; Array.Clear(_nearV, page * PageSquares, PageSquares);
        }
        _pageAt[page] = _tick; var at = page * PageSquares + (sz % PageSide) * PageSide + sx % PageSide; _nearV[at] = MathF.Min(Dgr.NearMost, Faded(_nearV[at], _nearT[at], _nearK) + v); _nearT[at] = _tick;
    }

    private void NearAdd(float x, float z, float v, float ring = 0)
    {
        var half = _g.Half; int sx = (int)MathF.Floor((x + half) / NearCell), sz = (int)MathF.Floor((z + half) / NearCell); NearAdd(sx, sz, v); if (ring <= 0) return;
        for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) if ((ox | oz) != 0) NearAdd(sx + ox, sz + oz, ring);
    }

    private void FarAdd(int c, float v) { if (!DangerReady || (uint)c >= (uint)_farV.Length || v <= 0) return; _farV[c] = MathF.Min(Dgr.FarMost, Faded(_farV[c], _farT[c], _farK) + v); _farT[c] = _tick; _farWrites++; }

    /// <summary>Kill (one thread), after the body is dead: a bug's death writes the maps, and the far square where it fell is kept on the body (a carried-home body doubles it there).
    /// Its household counts the loss (the will, B.4). A dead Tunnel or Shield bug is cover for the living.</summary>
    partial void KilledDanger(int i, ref Body b)
    {
        if (b.Side != Side.Bugs || _w is null) return; if (!DangerReady) SizeDanger(); var d = Dgr; NearAdd(b.X, b.Z, d.Death, d.DeathRing); var c = FarAt(b.X, b.Z); FarAdd(c, d.DeathFar); b.DiedAt = c;
        if ((uint)b.Group < (uint)_houses.Length) { var h = _houses[b.Group]; var s = _tick / ISimView.TicksPerSecond; RollLost(h, s); h.Lost20[s % h.Lost20.Length]++; }
        if (b.Kind is BierKind or Shoveller || b.Kind == VergerKind /* v0.3.3 (v033-hill) */) { _carcass[_carcassN] = i; _carcassN = (_carcassN + 1) % _carcass.Length; }
    }

    /// <summary>A bug of the Hive was hit and lives (the deed pass): a little danger where it stands.</summary>
    private void HitDanger(in Body b) { if (_w is null || b.Side != Side.Bugs || b.Hp <= 0) return; if (!DangerReady) SizeDanger(); NearAdd(b.X, b.Z, Dgr.Hit); }

    /// <summary>Ground of ours burning, once a second while it burns (the fires' second, one thread): bugs go round fire.</summary>
    private void BurnDanger(float x, float z, float r)
    {
        if (_w is null) return; if (!DangerReady) SizeDanger(); var d = Dgr; NearAdd(x, z, d.Burn, r > NearCell * 0.6f ? d.Burn * 0.5f : 0); FarAdd(FarAt(x, z), d.BurnFar);
    }

    /// <summary>The Porters' Home deed (one thread): a body of the Hive carried home doubles the far memory where it fell (doctrine 3b: the dead teach the living).</summary>
    private void CarriedDanger(int body)
    {
        if (_w is null || (uint)body >= (uint)_b.Length) return; ref var v = ref _b[body]; if (v.Side != Side.Bugs || v.DiedAt < 0) return; if (!DangerReady) SizeDanger(); var c = v.DiedAt; v.DiedAt = -1;
        if ((uint)c >= (uint)_farV.Length) return; var now = Faded(_farV[c], _farT[c], _farK); FarAdd(c, now * MathF.Max(0, Dgr.Carried - 1));
    }

    /// <summary>Losses of the household in its ring of seconds: the slots of the seconds since the last roll are cleared. One thread at a time per household.</summary>
    private static void RollLost(Household h, int second)
    {
        var ring = h.Lost20; if (second <= h.LostSec) return; var gap = Math.Min(ring.Length, second - h.LostSec); for (var k = 1; k <= gap; k++) ring[(h.LostSec + k) % ring.Length] = 0; h.LostSec = second;
    }

    /// <summary>Every tick of the war (one thread): one page of the near map handed back if all its squares have faded, and once a second one row of the far map whose faded squares are zeroed
    /// (so a save carries only what is still remembered).</summary>
    private void StepDanger()
    {
        if (_leanOn.Length != _b.Length) _leanOn = new bool[_b.Length]; if (_tick % ISimView.TicksPerSecond == 11 || _narrowSide == 0) StampNarrow(); // v0.3.1 (03 A.3, B.5)
        if (!DangerReady) { if (_w is not null && _tick % ISimView.TicksPerSecond == 0) SizeDanger(); return; }
        if (_pageSq.Length > 0)
        {
            var p = _pageSweep = (_pageSweep + 1) % _pageSq.Length; if (_pageSq[p] >= 0)
            {
                var any = false; for (var k = p * PageSquares; k < (p + 1) * PageSquares && !any; k++) any = Faded(_nearV[k], _nearT[k], _nearK) > 0;
                if (!any) { _pageOf[_pageSq[p]] = -1; _pageSq[p] = -1; }
            }
        }
        if (_tick % ISimView.TicksPerSecond != 3 || _farSide == 0) return; var row = _farSweep = (_farSweep + 1) % _farSide;
        for (var c = row * _farSide; c < (row + 1) * _farSide; c++) if (_farV[c] > 0 && Faded(_farV[c], _farT[c], _farK) <= 0) _farV[c] = 0;
    }

    /// <summary>Whether this household hears the Hive (03 B.1): its link holds (a Psybug with it, or a circle round it) and it isn't wild. Outside the war: always.</summary>
    private bool HearsHive(Household h) => _w is null || !Wild(h) && ((uint)h.I >= (uint)_hive.Cut.Length || _hive.Cut[h.I] < 0);

    /// <summary>Danger at a place as this household knows it (03 B.1): a linked one reads the Hive's maps and its own known guns; one out of link only its own guns; a wild one nothing.
    /// Any thread: reads only.</summary>
    private float DangerAt(Household h, float x, float z)
    {
        if (_w is not null && Wild(h)) return 0; var guns = Exposed(h, _g.Seen(x, z)) * Dgr.GunWeight; if (!HearsHive(h)) return guns; return guns + NearDanger(x, z) + FarDanger(x, z);
    }
}
