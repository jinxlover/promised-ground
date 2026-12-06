using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 5, item 15 (plan Y as check5-Y corrected it; the owner's answers): THE COMMANDER ENTRENCHES THE BASE. TRACK "commander" OWNS THIS FILE.
// When its troops are at the HQ in Defend it digs a base line all round the ship (TACTICS: all-round defence), in depth: the front sides, a support line behind the most threatened
// sides, communication trenches between them, a reserve trench beside the ship, and a screen ahead once it has six squads. The base line follows the influence edge: the convex hull
// of InfluenceEdge on 32 bearings, commander.innerClear outside it, cut into sides of about commander.sideLong; no building of ours stands in a side's field of fire (fieldClear) or
// within innerClear behind it; roads cross it through gaps (gateWide each way). It digs the whole base line even with few squads (owner), the most threatened side first, at most
// outlinesAhead outlines at a time. Free works only (trench lines, banks) and the bunkers already standing: it never spends.
// Threat is what our side knows: bugs seen now (CopyKnownBugs) in 16 compass bins that halve over threatHalfLife, and the Hive's side once it is Known (or orbit's guess). Never our own
// shots, never heave nobody saw. Sides are given to squads stickily: a squad changes side only when another side is threatened by more than sideMargin, at most every reassignEvery.
// A side breaks when bugs are on it, when its squads are below breakShare of the men they had when they manned it (no refills now), or when one of its squads falls back: its men go to
// the support line behind it (or the reserve trench); after counterWait s of bugs on it the reserve goes in; after retake s of quiet it is manned again. A flooded side is lost: a new one
// is dug a little further out on dry ground. A Deconstructed work is never laid again (AideState.Leave). On Advance a garrison (garrisonShare, at least garrisonMin) holds the base line.
// Its Sowers park behind the reserve, are never posted on a side, and fire only at seen bugs sowerBeyond past the base line, never near our men.
// Fixed arrays only: a think allocates nothing. The base line is planned again only when the influence grew by more than innerClear somewhere.
internal sealed partial class Commander
{
    private const int Samples = 32;
    private readonly int[] _baseSq = new int[AideState.Squads], _sowers = new int[AideState.Squads]; private int _bq, _wn;
    private BuildingNow _ship; private bool _hasShip, _baseMode, _baseAlarm, _atBase, _hiveKnown; private int _noFit = -1;
    private readonly float[] _sx = new float[Samples], _sz = new float[Samples], _want = new float[AideState.Sides + 1], _threatOf = new float[AideState.Sides];
    private readonly float[] _hx = new float[Samples * 2 + 2], _hz = new float[Samples * 2 + 2]; private int _hn; private readonly int[] _ord = new int[Samples];
    private readonly Vector2[] _roads = new Vector2[2048]; private int _roadN; private readonly WreckView[] _wrecks = new WreckView[256]; private int _wreckN;
    private readonly bool[] _live = new bool[AideState.Sides]; private readonly int[] _count = new int[AideState.Sides], _need = new int[6], _got = new int[6], _sup = new int[AideState.Works], _work = new int[AideState.Works], _teams = new int[AideState.Works];
    private readonly byte[] _cat = new byte[AideState.Squads];

    // ---- Where the ship is, and the ring of sides as numbers

    private Vector2 Ship => new(_ship.X, _ship.Z);
    private static Vector2 Bear(float b) => new(MathF.Sin(b), MathF.Cos(b));
    private static float BearingOf(Vector2 v) { var b = MathF.Atan2(v.X, v.Y); return b < 0 ? b + MathF.Tau : b; }
    private float CornerBearing(int k) => MathF.Tau * k / Math.Max(1, _s.SideN);
    private Vector2 Corner(int k) { var n = Math.Max(1, _s.SideN); k = (k % n + n) % n; return new Vector2(_s.ShipX, _s.ShipZ) + Bear(CornerBearing(k)) * _s.CornerR[k]; }
    private float SideBearing(int k) => MathF.Tau * (k + 0.5f) / Math.Max(1, _s.SideN);
    private static int CompassOf(float b) => (int)MathF.Round(b / MathF.Tau * 16) & 15;
    private static Vector2 Out(Vector2 along) => new(-along.Y, along.X); // left of A to B: outward on the base line
    private readonly float[] _size; private readonly Purpose[] _does;
    private float ShipHalf() => (uint)_ship.Kind < (uint)_size.Length ? _size[_ship.Kind] : 24;

    /// <summary>The base line's distance from the ship along a bearing (where the ray from the ship meets it); 0 with no base line.</summary>
    private float RingRadius(float bearing)
    {
        var n = _s.SideN; if (n < 3) return 0; var d = Bear(bearing); var o = new Vector2(_s.ShipX, _s.ShipZ); var best = float.MaxValue;
        for (var k = 0; k < n; k++) { var t = Hit(d, Corner(k) - o, Corner(k + 1) - o); if (t > 0 && t < best) best = t; }
        return best == float.MaxValue ? 0 : best;
    }

    /// <summary>How far along ray d (from 0) it meets the segment a..b; -1: it doesn't.</summary>
    private static float Hit(Vector2 d, Vector2 a, Vector2 b)
    {
        var e = b - a; var den = d.X * e.Y - d.Y * e.X; if (MathF.Abs(den) < 1e-6f) return -1; var t = (a.X * e.Y - a.Y * e.X) / den; var u = (a.X * d.Y - a.Y * d.X) / den;
        return u < -1e-4f || u > 1 + 1e-4f ? -1 : t;
    }

    // ---- What it sees at the base

    /// <summary>Threat in 16 bins round the ship: bugs our side sees now within commander.threatReach, faded by half every threatHalfLife; then each side's threat.</summary>
    private void Threat()
    {
        var s = _s; if (!_hasShip) return; if (s.ThreatAt < 0) s.ThreatAt = _tick; var dt = Since(s.ThreatAt);
        if (dt > 0) { var f = MathF.Pow(0.5f, dt / MathF.Max(1, _d.ThreatHalfLife)); for (var i = 0; i < AideState.Bins; i++) s.Threat[i] *= f; s.ThreatAt = _tick; }
        var reach = _d.ThreatReach * _d.ThreatReach; var o = Ship;
        for (var k = 0; k < _kn; k++) { ref var b = ref _bugs[k]; if (!b.Now || b.Able <= 0) continue; var v = new Vector2(b.X, b.Z) - o; if (v.LengthSquared() > reach) continue; s.Threat[(int)(BearingOf(v) / MathF.Tau * AideState.Bins) & (AideState.Bins - 1)] += b.Able; }
        var hive = -1f; if (_war.HiveFound && _eyes.Building(_war.Theirs, out var h) && h.Known) hive = BearingOf(new Vector2(h.X, h.Z) - o); _hiveKnown = hive >= 0; // the Hive only once Known (check-Y 14; review: orbit's guess no longer counts)
        for (var k = 0; k < s.SideN; k++)
        {
            var b = SideBearing(k); var t = s.Threat[(int)(b / MathF.Tau * AideState.Bins) & (AideState.Bins - 1)] + _d.QuietWeight;
            if (hive >= 0 && MathF.Abs(Angle(b, hive)) <= MathF.PI / 4) t += _d.HiveWeight; _threatOf[k] = t;
        }
    }
    private static float Angle(float a, float b) { var d = (b - a) % MathF.Tau; if (d > MathF.PI) d -= MathF.Tau; if (d < -MathF.PI) d += MathF.Tau; return d; }

    /// <summary>The side with the most threat among those that stand (-1: none).</summary>
    private int MostThreatened() { var best = -1; for (var k = 0; k < _s.SideN; k++) if (_live[k] && (best < 0 || _threatOf[k] > _threatOf[best])) best = k; return best; }
    private bool SeenThere(int k) => _s.Threat[(int)(SideBearing(k) / MathF.Tau * AideState.Bins) & (AideState.Bins - 1)] > 0.5f;

    /// <summary>The base's alarm: bugs our side sees within commander.alarm of the base line. On at once, off only after calmFor of quiet (item 30). Never our own shots.</summary>
    private void AlarmBase()
    {
        if (!_hasShip || _s.SideN == 0) { _baseAlarm = false; return; } var far = 0f; for (var k = 0; k < _s.SideN; k++) far = MathF.Max(far, _s.CornerR[k]);
        if (BugsNear(new Vector2(_s.ShipX, _s.ShipZ), far + _d.Alarm * 0.5f)) _s.BaseAlarmSeen = _tick; _baseAlarm = Since(_s.BaseAlarmSeen) < _d.CalmFor; // its own clock: the Advance's alarm is apart
    }

    // ---- The base line

    /// <summary>Plans the base line once, and again only when the influence grew past it by more than innerClear (checked when InfluenceVersion moved, at most every replanEvery).</summary>
    private void Ring()
    {
        var s = _s; var v = _eyes.InfluenceVersion; _noFit = -1; Live();
        if (s.SideN == 0) { if (Radii(out var k0)) PlanRing(k0, false); return; }
        if (v == s.RingVersion || Since(s.RingAt) < _d.ReplanEvery) return; s.RingVersion = v;
        if (!Radii(out var k)) return; var grown = false;
        for (var i = 0; i < k && !grown; i++) { var b = MathF.Tau * i / k; grown = _want[i] > RingRadius(b) + _d.InnerClear; }
        if (grown) PlanRing(k, true);
    }

    /// <summary>The wanted corners: 32 bearings to the influence edge plus innerClear (kept inside the map and within hqNear), their convex hull, its perimeter cut into sides of about
    /// sideLong (sidesLeast..sidesMost), each corner where its bearing meets the hull; then pushed out so no building of ours stands in a side's field of fire. False: no ship.</summary>
    private bool Radii(out int sides)
    {
        sides = 0; if (!_hasShip) return false; var o = Ship; var half = ShipHalf(); var least = half + _d.InnerClear * 2 + _d.SupportGap + 10; var most = MathF.Max(least, _d.HqNear);
        for (var i = 0; i < Samples; i++)
        {
            var b = MathF.Tau * i / Samples; var r = Math.Clamp(MathF.Max(0, _eyes.InfluenceEdge(b)) + _d.InnerClear, least, most); r = MathF.Min(r, ToEdge(o, Bear(b))); var p = Bear(b) * MathF.Max(1, r); _sx[i] = p.X; _sz[i] = p.Y;
        }
        Hull(); var per = 0f; for (var i = 0; i < _hn; i++) { var j = (i + 1) % _hn; per += MathF.Sqrt((_hx[j] - _hx[i]) * (_hx[j] - _hx[i]) + (_hz[j] - _hz[i]) * (_hz[j] - _hz[i])); }
        sides = Math.Clamp((int)MathF.Round(per / MathF.Max(10, _d.SideLong)), Math.Max(3, _d.SidesLeast), Math.Clamp(_d.SidesMost, 3, AideState.Sides));
        for (var k = 0; k < sides; k++)
        {
            var d = Bear(MathF.Tau * k / sides); var best = 0f; for (var i = 0; i < _hn; i++) { var j = (i + 1) % _hn; var t = Hit(d, new(_hx[i], _hz[i]), new(_hx[j], _hz[j])); if (t > best) best = t; }
            _want[k] = Math.Clamp(best, least, most);
        }
        Fields(sides, o, most); for (var k = 0; k < sides; k++) _want[k] = MathF.Min(_want[k], ToEdge(o, Bear(MathF.Tau * k / sides))); return true;
    }

    /// <summary>Metres from o along d to 15 m inside the map's edge.</summary>
    private float ToEdge(Vector2 o, Vector2 d)
    {
        var e = _half - 15; var t = float.MaxValue; if (d.X > 1e-4f) t = MathF.Min(t, (e - o.X) / d.X); else if (d.X < -1e-4f) t = MathF.Min(t, (-e - o.X) / d.X);
        if (d.Y > 1e-4f) t = MathF.Min(t, (e - o.Y) / d.Y); else if (d.Y < -1e-4f) t = MathF.Min(t, (-e - o.Y) / d.Y); return MathF.Max(1, t);
    }

    /// <summary>The convex hull of the 32 sample points (monotone chain), into _hx, _hz, _hn. Fixed arrays.</summary>
    private void Hull()
    {
        for (var i = 0; i < Samples; i++) _ord[i] = i;
        for (var i = 1; i < Samples; i++) { var v = _ord[i]; var j = i - 1; while (j >= 0 && (_sx[_ord[j]] > _sx[v] || _sx[_ord[j]] == _sx[v] && _sz[_ord[j]] > _sz[v])) { _ord[j + 1] = _ord[j]; j--; } _ord[j + 1] = v; }
        var n = 0;
        for (var i = 0; i < Samples; i++) { var p = _ord[i]; while (n >= 2 && Cross(n - 2, n - 1, p) <= 0) n--; _hx[n] = _sx[p]; _hz[n] = _sz[p]; n++; }
        var lower = n + 1; for (var i = Samples - 2; i >= 0; i--) { var p = _ord[i]; while (n >= lower && Cross(n - 2, n - 1, p) <= 0) n--; _hx[n] = _sx[p]; _hz[n] = _sz[p]; n++; }
        _hn = Math.Max(1, n - 1);
    }
    private float Cross(int a, int b, int p) => (_hx[b] - _hx[a]) * (_sz[p] - _hz[a]) - (_hz[b] - _hz[a]) * (_sx[p] - _hx[a]);

    /// <summary>Fields of fire: a building of ours standing in front of a side (within fieldClear) or within innerClear behind it pushes that side out past it, up to the most. One that
    /// can't be cleared is named once in what it says. Lines, bunkers, gun pits, the fence, poles and pipes are fighting works, not base. Ruins are ignored.</summary>
    private void Fields(int n, Vector2 o, float most)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            var moved = false;
            for (var b = 0; b < _bn; b++)
            {
                ref var x = ref _bld[b]; if (x.Side != Side.Humans || x.Ruin || x.Long > 0 || (uint)x.Kind >= (uint)_size.Length) continue;
                if (_does[x.Kind] is Purpose.Bunker or Purpose.Gun or Purpose.Fence or Purpose.PowerPole or Purpose.Pipe or Purpose.Trench or Purpose.Bank) continue; var size = _size[x.Kind]; var p = new Vector2(x.X, x.Z) - o;
                for (var k = 0; k < n; k++)
                {
                    var a = Bear(MathF.Tau * k / n) * _want[k]; var c = Bear(MathF.Tau * ((k + 1) % n) / n) * _want[(k + 1) % n]; var ab = c - a; var len = ab.Length(); if (len < 1) continue; var u = ab / len;
                    var t = Vector2.Dot(p - a, u); if (t < -size || t > len + size) continue; var d = Vector2.Dot(p - a, Out(u)); if (d <= -(_d.InnerClear + size) || d >= _d.FieldClear + size) continue;
                    var push = d + _d.InnerClear + size + 1; var k1 = (k + 1) % n;
                    if (_want[k] + push > most || _want[k1] + push > most) { if (_noFit < 0) _noFit = Code(WhyBaseField, CompassOf(MathF.Tau * (k + 0.5f) / n)); _want[k] = MathF.Max(_want[k], most); _want[k1] = MathF.Max(_want[k1], most); continue; }
                    _want[k] += push; _want[k1] += push; moved = true;
                }
            }
            if (!moved) break;
        }
    }

    /// <summary>Sets the new base line (sides of the wanted corners) and lays out its sides as works waiting their turn. Grown: the old base line is kept as depth, not dug again: the
    /// part behind the most threatened side becomes its support line, the rest is left standing as places to fall back to; old communication trenches are left.</summary>
    private void PlanRing(int sides, bool grown)
    {
        var s = _s; var worst = MostThreatened();
        if (grown)
            for (var j = 0; j < s.WorkN; j++)
            {
                if (s.WState[j] == (byte)AideLine.Left) continue; var part = (AideLinePart)s.WPart[j];
                if (part == AideLinePart.Main && worst >= 0 && s.WSide[j] == worst) { s.WPart[j] = (byte)AideLinePart.Support; s.WSide[j] = (byte)SideAt(BearingOf(WMid(j) - Ship), sides); }
                else if (part == AideLinePart.Support) s.WSide[j] = (byte)SideAt(BearingOf(WMid(j) - Ship), sides);
                else if (part is AideLinePart.Main or AideLinePart.Communication) { s.WState[j] = (byte)AideLine.Left; if (s.WPlannedAt[j] >= 0 && s.WBuilding[j] < 0) s.Seat.Forget(KeyBase + j); }
            }
        s.SideN = sides; s.ShipX = _ship.X; s.ShipZ = _ship.Z; for (var k = 0; k < sides; k++) s.CornerR[k] = _want[k]; s.RingAt = _tick; s.RingVersion = _eyes.InfluenceVersion;
        Array.Clear(s.SideLost); Array.Clear(s.SideMen); Array.Fill(s.SideQuiet, -1); Array.Clear(s.SideWho); Array.Fill(s.BaseSide, (byte)AideState.NoSide); s.CounterSide = -1; s.LinkTried = 0; s.SupportTried = 0;
        for (var j = 0; j < s.WorkN; j++) if (s.WPart[j] == (byte)AideLinePart.Support && s.WSide[j] < AideState.Sides) s.SupportTried |= 1 << s.WSide[j]; // a kept old line is that side's support already
        _roadN = _eyes.CopyRoads(_roads); _wreckN = _eyes.CopyWrecks(_wrecks);
        for (var k = 0; k < sides; k++) PlaceSide(k);
    }

    private static int SideAt(float bearing, int sides) => Math.Clamp((int)(bearing / MathF.Tau * sides), 0, sides - 1);
    private Vector2 WA(int j) => new(_s.WAX[j], _s.WAZ[j]);
    private Vector2 WB(int j) => new(_s.WBX[j], _s.WBZ[j]);
    private Vector2 WMid(int j) => (WA(j) + WB(j)) / 2;

    /// <summary>Side k as one or more works: split where one of our roads crosses it (a gap of gateWide each way, inside the side ends' fire) and into pieces no longer than lineMost.</summary>
    private void PlaceSide(int k)
    {
        Vector2 a = Corner(k), b = Corner(k + 1); var ab = b - a; var len = ab.Length(); if (len < 4) return; var u = ab / len; var cut = -1f;
        for (var r = 0; r < _roadN && cut < 0; r++) { var t = Vector2.Dot(_roads[r] - a, u); if (t > len * 0.1f && t < len * 0.9f && MathF.Abs(Vector2.Dot(_roads[r] - a, Out(u))) < 32) cut = t; }
        if (cut < 0) { Pieces(k, a, b, u); return; }
        var g = MathF.Max(1, _d.GateWide); Pieces(k, a, a + u * (cut - g), u); Pieces(k, a + u * (cut + g), b, u);
    }

    private void Pieces(int k, Vector2 a, Vector2 b, Vector2 u)
    {
        var len = Vector2.Distance(a, b); if (len < 6) return; var n = Math.Max(1, (int)MathF.Ceiling(len / MathF.Max(20, _longest)));
        for (var i = 0; i < n; i++) if (TryWork(a + u * (len * i / n), a + u * (len * (i + 1) / n), AideLinePart.Main, k, Out(u), 9, 10, 0) < 0) _noFit = Code(WhyBaseNoFit, CompassOf(SideBearing(k)));
    }

    /// <summary>A free trench (else a bank) from a to b, slid along shift (0, +step, -step, +2 step ...) after start until the ground takes it and no wreck lies on it. Kept as a work that
    /// waits its turn. Its place in the table, or -1: nowhere (or no room left).</summary>
    private int TryWork(Vector2 a, Vector2 b, AideLinePart part, int side, Vector2 shift, int tries, float step, float start)
    {
        if (_trench < 0 && _bank < 0) return -1;
        for (var t = 0; t < tries; t++)
        {
            var off = start + (t + 1) / 2 * step * (t % 2 == 0 ? -1 : 1); var a2 = a + shift * off; var b2 = b + shift * off; if (Wrecked(a2, b2)) continue; // a wreck makes it slide
            var kind = Kind(a2, b2); if (kind < 0) continue; var j = Alloc(); if (j < 0) return -1; var s = _s;
            s.WAX[j] = a2.X; s.WAZ[j] = a2.Y; s.WBX[j] = b2.X; s.WBZ[j] = b2.Y; s.WBuilding[j] = -1; s.WPlannedAt[j] = -1; s.WState[j] = (byte)AideLine.Planned; s.WPart[j] = (byte)part; s.WSide[j] = (byte)Math.Min(side, AideState.NoSide); return j;
        }
        return -1;
    }

    /// <summary>The kind that fits from a to b now: a trench line, else an earth bank; -1 neither.</summary>
    private int Kind(Vector2 a, Vector2 b)
    {
        if (_trench >= 0 && _eyes.CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: _trench)).Can) return _trench;
        if (_bank >= 0 && _eyes.CanBuild(new Told(OrderKind.Build, -1, a.X, a.Y, b.X, b.Y, What: _bank)).Can) return _bank; return -1;
    }

    private bool Wrecked(Vector2 a, Vector2 b)
    {
        var ab = b - a; var l2 = MathF.Max(1, ab.LengthSquared());
        for (var w = 0; w < _wreckN; w++) { var p = new Vector2(_wrecks[w].X, _wrecks[w].Z); var t = Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1); if (Vector2.DistanceSquared(p, a + ab * t) < 8 * 8) return true; }
        return false;
    }

    /// <summary>A place in the base table: a new one, else one of a work left whose building is gone (a side first), else any left one. -1: full.</summary>
    private int Alloc()
    {
        var s = _s; if (s.WorkN < AideState.Works) return s.WorkN++; var any = -1;
        for (var j = 0; j < s.WorkN; j++) { if (s.WState[j] != (byte)AideLine.Left) continue; if (s.WBuilding[j] < 0 && s.WPart[j] == (byte)AideLinePart.Main) { Free(j); return j; } if (any < 0) any = j; }
        if (any >= 0) Free(any); return any;
    }
    private void Free(int j) { _s.Seat.Forget(KeyBase + j); _s.WBuilding[j] = -1; _s.WPlannedAt[j] = -1; }

    /// <summary>Depth (TACTICS B1): a support line behind each of the supportSides most threatened sides, a communication trench from each support line to its side, a reserve trench
    /// beside the ship on the most threatened side, and one communication trench from it to the most threatened support line. Each is tried once (a Deconstructed one is never laid again).</summary>
    private void Depth()
    {
        var s = _s; if (s.SideN == 0) return; Live(); var worst = MostThreatened(); if (worst < 0) return;
        for (var k = 0; k < s.SideN; k++)
        {
            if (!_live[k] || (s.SupportTried & 1 << k) != 0 || ThreatRank(k) >= _d.SupportSides) continue; s.SupportTried |= 1 << k; Vector2 a = Corner(k), b = Corner(k + 1), m = (a + b) / 2; var u = Vector2.Normalize(b - a);
            TryWork(m + (a - m) * 0.7f - Out(u) * _d.SupportGap, m + (b - m) * 0.7f - Out(u) * _d.SupportGap, AideLinePart.Support, k, Out(u), 5, 8, 0);
        }
        for (var j = 0; j < s.WorkN; j++)
        {
            if (s.WPart[j] != (byte)AideLinePart.Support || s.WState[j] == (byte)AideLine.Left || s.WSide[j] >= AideState.Sides || (s.LinkTried & 1 << s.WSide[j]) != 0) continue; var k = s.WSide[j]; s.LinkTried |= 1 << k;
            var front = Vector2.Lerp(Corner(k), Corner(k + 1), 0.5f); var u = Vector2.Normalize(Corner(k + 1) - Corner(k)); var from = WMid(j) + Out(u) * 2; var to = front - Out(u) * 2;
            if (Vector2.Dot(to - from, Out(u)) > 4) TryWork(from, to, AideLinePart.Communication, k, u, 5, 10, 0);
        }
        if (!s.ReserveTried) { s.ReserveTried = true; var dir = Bear(SideBearing(worst)); var c = Ship + dir * (ShipHalf() + _d.InnerClear + 5); var along = new Vector2(dir.Y, -dir.X) * (_d.ReserveLong / 2); TryWork(c - along, c + along, AideLinePart.Reserve, AideState.NoSide, dir, 7, 8, 0); }
        if (!s.ReserveLinkTried)
        {
            var r = -1; var sup = -1; for (var j = 0; j < s.WorkN; j++) { if (s.WState[j] == (byte)AideLine.Left) continue; if (s.WPart[j] == (byte)AideLinePart.Reserve) r = j; else if (s.WPart[j] == (byte)AideLinePart.Support && (sup < 0 || Threatened(j) > Threatened(sup))) sup = j; }
            if (r >= 0 && sup >= 0) { s.ReserveLinkTried = true; var d = WMid(sup) - WMid(r); var l = d.Length(); if (l > 10 && l < _longest) { var u = d / l; TryWork(WMid(r) + u * 2, WMid(sup) - u * 2, AideLinePart.Communication, AideState.NoSide, Out(u), 5, 10, 0); } }
        }
    }
    private float Threatened(int j) => _s.WSide[j] < _s.SideN ? _threatOf[_s.WSide[j]] : 0;
    /// <summary>How many standing sides are more threatened than side k.</summary>
    private int ThreatRank(int k) { var n = 0; for (var i = 0; i < _s.SideN; i++) if (i != k && _live[i] && (_threatOf[i] > _threatOf[k] || _threatOf[i] == _threatOf[k] && i < k)) n++; return n; }

    /// <summary>Which sides have a work that isn't left (the men hold those).</summary>
    private void Live() { Array.Clear(_live); for (var j = 0; j < _s.WorkN; j++) if (_s.WPart[j] == (byte)AideLinePart.Main && _s.WState[j] != (byte)AideLine.Left && _s.WSide[j] < _s.SideN) _live[_s.WSide[j]] = true; }

    // ---- Digging it

    /// <summary>Its base works as they stand: an outline found for an order given (the very one: same place and length), dug, destroyed (laid again in its turn), flooded (a side: a new
    /// one a little further out; anything else: left), or left by the player's Deconstruct (never again).</summary>
    private void Works()
    {
        var s = _s;
        for (var j = 0; j < s.WorkN; j++)
        {
            var st = (AideLine)s.WState[j];
            if (st == AideLine.Left) { if (s.WBuilding[j] >= 0 && Find(s.WBuilding[j]) < 0) s.WBuilding[j] = -1; continue; }
            if (s.WBuilding[j] < 0)
            {
                if (s.WPlannedAt[j] < 0) continue; var mid = WMid(j); var len = Vector2.Distance(WA(j), WB(j));
                for (var b = 0; b < _bn; b++) { ref var x = ref _bld[b]; if (x.Side != Side.Humans || x.Ruin || x.Long <= 0 || x.Kind != _trench && x.Kind != _bank || MathF.Abs(x.Long - len) > 3 || Taken(x.Number)) continue; if (Vector2.DistanceSquared(new(x.X, x.Z), mid) < 25) { s.WBuilding[j] = x.Number; break; } }
                if (s.WBuilding[j] < 0 && _tick - s.WPlannedAt[j] > (int)((s.Seat.Delay + 20) * ISimView.TicksPerSecond)) { if (Kind(WA(j), WB(j)) < 0) Unfit(j); else Order(j); } // the order came to nothing: give it again (or slide it, if the ground no longer takes it)
                continue;
            }
            var at = Find(s.WBuilding[j]); if (at < 0 || _bld[at].Ruin) { s.WBuilding[j] = -1; s.WState[j] = (byte)AideLine.Planned; s.WPlannedAt[j] = -1; continue; } // destroyed: laid again in its turn
            if (_bld[at].Flooded) { Flooded(j); continue; }
            if (_bld[at].Built >= 1) { if (st < AideLine.Dug) s.WState[j] = (byte)AideLine.Dug; } else if (st == AideLine.Planned) s.WState[j] = (byte)AideLine.Digging;
        }
    }

    /// <summary>A flooded work is no cover (0.5 m of blood or juice): it is left. A side's: that side is lost (its men to the support line) and a new one is planned a little out.</summary>
    private void Flooded(int j)
    {
        var s = _s; s.WState[j] = (byte)AideLine.Left; if (s.WPart[j] != (byte)AideLinePart.Main || s.WSide[j] >= s.SideN) return; var k = s.WSide[j];
        if (s.SideLost[k] == 0) { s.SideLost[k] = 1; s.SideLostAt[k] = _tick; s.SideQuiet[k] = -1; }
        var u = Vector2.Normalize(WB(j) - WA(j)); TryWork(WA(j), WB(j), AideLinePart.Main, k, Out(u), 4, 8, _d.InnerClear); _noFit = Code(WhyBaseFlood, CompassOf(SideBearing(k)));
    }

    /// <summary>Review: the ground no longer takes work j (something was built on it since it was planned): it is left and a slid copy is planned beside it (a wreck or a building
    /// makes it slide), so it never holds an outline place for ever and the rest of the base line waits.</summary>
    private void Unfit(int j)
    {
        var s = _s; if (s.WPlannedAt[j] >= 0) s.Seat.Forget(KeyBase + j); s.WState[j] = (byte)AideLine.Left; s.WPlannedAt[j] = -1; var d = WB(j) - WA(j); if (d.LengthSquared() < 1) return;
        _wreckN = _eyes.CopyWrecks(_wrecks); var u = Vector2.Normalize(d); if (TryWork(WA(j), WB(j), (AideLinePart)s.WPart[j], s.WSide[j], Out(u), 9, 10, 0) < 0 && s.WPart[j] == (byte)AideLinePart.Main && s.WSide[j] < s.SideN) _noFit = Code(WhyBaseNoFit, CompassOf(SideBearing(s.WSide[j])));
    }

    /// <summary>The Build for base work j (a trench line, or a bank where a trench won't fit), keyed so it is given only once.</summary>
    private void Order(int j)
    {
        var s = _s; var kind = Kind(WA(j), WB(j)); if (kind < 0) kind = _trench >= 0 ? _trench : _bank; if (kind < 0) return;
        s.WPlannedAt[j] = _tick; _hand(KeyBase + j, new Told(OrderKind.Build, -1, s.WAX[j], s.WAZ[j], s.WBX[j], s.WBZ[j], What: kind));
    }

    /// <summary>Digging order: the sides, most threatened first; then support lines; then communication trenches; then the reserve trench. At most outlinesAhead stand unfinished at once.</summary>
    private void DigOrder()
    {
        var s = _s; var active = 0; for (var j = 0; j < s.WorkN; j++) if (s.WPlannedAt[j] >= 0 && s.WState[j] is (byte)AideLine.Planned or (byte)AideLine.Digging) active++;
        while (active < Math.Max(1, _d.OutlinesAhead))
        {
            var best = -1; for (var j = 0; j < s.WorkN; j++) if (s.WPlannedAt[j] < 0 && s.WState[j] == (byte)AideLine.Planned && (best < 0 || DigsBefore(j, best))) best = j;
            if (best < 0) return; if (Kind(WA(best), WB(best)) < 0) { Unfit(best); continue; } Order(best); active++;
        }
    }

    private static int Band(AideLinePart p) => p switch { AideLinePart.Main => 4, AideLinePart.Support => 3, AideLinePart.Communication => 2, AideLinePart.Reserve => 1, _ => 0 };
    /// <summary>Work a is dug before work b.</summary>
    private bool DigsBefore(int a, int b) { int x = Band((AideLinePart)_s.WPart[a]), y = Band((AideLinePart)_s.WPart[b]); if (x != y) return x > y; float ta = Threatened(a), tb = Threatened(b); return ta != tb ? ta > tb : a < b; }

    /// <summary>Engineers: each team a Mend on the most urgent unfinished outline, filled to its stretch count (builders.lineStep) before the next. Ploughs: the long, least threatened sides.
    /// With nothing to dig they park behind the ship, away from the threat (parked, they never repair: that costs iron).</summary>
    private void BaseWorkers()
    {
        var s = _s; var n = 0; for (var j = 0; j < s.WorkN; j++) if (s.WBuilding[j] >= 0 && s.WState[j] is (byte)AideLine.Planned or (byte)AideLine.Digging) _work[n++] = j;
        for (var i = 1; i < n; i++) { var v = _work[i]; var k = i - 1; while (k >= 0 && DigsBefore(v, _work[k])) { _work[k + 1] = _work[k]; k--; } _work[k + 1] = v; }
        Array.Clear(_teams, 0, AideState.Works); var worst = MostThreatened(); var away = worst >= 0 ? -Bear(SideBearing(worst)) : new Vector2(0, -1); var park = Ship + away * (ShipHalf() + _d.InnerClear + 10);
        for (var e = 0; e < _en; e++)
        {
            var w = -1; for (var i = 0; i < n && w < 0; i++) if (_teams[_work[i]] < Stretches(_work[i])) w = _work[i];
            if (w >= 0) _teams[w]++; BaseWorker(_engineers[e], w, park, e);
        }
        for (var p = 0; p < _pn; p++)
        {
            var w = -1; for (var i = n - 1; i >= 0 && w < 0; i--) if (s.WPart[_work[i]] == (byte)AideLinePart.Main && _teams[_work[i]] < Stretches(_work[i])) w = _work[i]; // the least threatened side first
            if (w < 0) for (var i = n - 1; i >= 0 && w < 0; i--) if (_teams[_work[i]] < Stretches(_work[i])) w = _work[i];
            if (w >= 0) _teams[w]++; BaseWorker(_ploughs[p], w, park, _en + p);
        }
    }
    private int Stretches(int j) => Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(WA(j), WB(j)) / MathF.Max(1, _lineStep) - 0.001f));

    private void BaseWorker(int gi, int j, Vector2 park, int slot)
    {
        ref var g = ref _groups[gi];
        if (j >= 0) { var told = Sum(AideRole.Work, 128 + j, 0, 1, 0) ^ s_building(_s.WBuilding[j]); if (!Due(g, told, new(g.X, g.Z))) return; _s.Role[g.Number] = (byte)AideRole.Work; _s.Told[g.Number] = told; _s.ToldAt[g.Number] = _tick; _hand(KeyWork + g.Number, new Told(OrderKind.Mend, g.Number, What: _s.WBuilding[j])); return; }
        var p = park + new Vector2(slot % 4 * 8 - 12, slot / 4 * 8); var t = Sum(AideRole.Park, 250, slot, 1, 0); if (!Due(g, t, p)) return; Tell(g.Number, AideRole.Park, t, new Told(OrderKind.Move, g.Number, p.X, p.Y));
    }

    // ---- Who holds what

    /// <summary>On Advance a garrison stays at the base (owner's answer 8): a quarter of its squads (commander.garrisonShare), at least garrisonMin, never all of them (one squad alone
    /// advances): those kept as garrison before, then those in a bunker near the ship, then the nearest to the ship. Taken out of the Advance's count.</summary>
    private void Garrison()
    {
        var s = _s; if (!_hasShip || _sn < 2) return; var want = Math.Min(_sn - 1, Math.Max(_d.GarrisonMin, (int)MathF.Round(_sn * _d.GarrisonShare))); if (want <= 0) return;
        var keep = Math.Min(_sn - 1, Math.Max(want, (int)MathF.Ceiling(_sn * _d.GarrisonShare - 0.001f))); // hysteresis (item 30): squads already the garrison stay it up to the quarter rounded up
        Array.Clear(_picked, 0, _sn); var got = 0; var o = Ship; var near = _d.HqNear * _d.HqNear;
        for (var k = 0; k < _sn && got < keep; k++) if (s.Role[_groups[_soldiers[k]].Number] == (byte)AideRole.Garrison) { _picked[k] = true; got++; }
        for (var k = 0; k < _sn && got < want; k++) { ref var g = ref _groups[_soldiers[k]]; if (!_picked[k] && g.Doing == "In the bunker" && Vector2.DistanceSquared(new(g.X, g.Z), o) < near) { _picked[k] = true; got++; } }
        while (got < want)
        {
            var best = -1; var bd = float.MaxValue; for (var k = 0; k < _sn; k++) { if (_picked[k]) continue; var d = Vector2.DistanceSquared(new(_groups[_soldiers[k]].X, _groups[_soldiers[k]].Z), o); if (d < bd) { bd = d; best = k; } }
            if (best < 0) break; _picked[best] = true; got++;
        }
        var n = 0; float x = 0, z = 0; for (var k = 0; k < _sn; k++) { if (_picked[k]) { _baseSq[_bq++] = _soldiers[k]; continue; } _soldiers[n++] = _soldiers[k]; x += _groups[_soldiers[k]].X; z += _groups[_soldiers[k]].Z; }
        _sn = n; if (n > 0) _mid = new Vector2(x / n, z / n);
    }

    /// <summary>Nobody at the base: their places there are forgotten (they are given again when they come back).</summary>
    private void ClearBase() { Array.Clear(_s.BaseCat); Array.Fill(_s.BaseSide, (byte)AideState.NoSide); }

    /// <summary>The squads at the base, placed (Y 2.5): lone squads into bunkers near the base line; then a reserve (1 in reserveEvery, at least 1 from 3 squads), a screen (from 6 squads,
    /// while there is no alarm), keepPerLine on each dug support line (if 5 are left), and the rest on the sides by threat / (1 + squads there), stickily. Thin and one-man squads last;
    /// a one-man squad never holds a side alone. Role: Ring in Defend, Garrison on Advance (so the garrison stays the garrison).</summary>
    private void AssignBase(AideRole as_)
    {
        var s = _s; if (s.SideN == 0 || _bq == 0) return; Live(); _baseMode = true; var n = _bq;
        for (var k = 0; k < n; k++) _rank[k] = _baseSq[k]; for (var k = 1; k < n; k++) { var v = _rank[k]; var j = k - 1; while (j >= 0 && BeforeBase(v, _rank[j])) { _rank[j + 1] = _rank[j]; j--; } _rank[j + 1] = v; }
        var inB = Bunkers(n); var m = n - inB; var garrison = as_ == AideRole.Garrison;
        for (var k = m; k < n; k++) { s.BaseCat[_groups[_rank[k]].Number] = (byte)BaseCat.Bunker; InBunker(_rank[k], _bunkerAt[k], garrison); }
        if (m == 0) { _baseMode = false; return; }
        // How many of each (stable: a squad keeps its place while there is room for it)
        var sn = 0; for (var j = 0; j < s.WorkN; j++) if (s.WPart[j] == (byte)AideLinePart.Support && s.WState[j] is (byte)AideLine.Dug or (byte)AideLine.Manned) _sup[sn++] = j;
        Array.Clear(_need); var reserve = m >= 3 ? Math.Max(1, m / Math.Max(2, _d.ReserveEvery)) : 0; var screen = m >= 6 && !_baseAlarm && _d.Screen > 0 ? 1 : 0;
        var support = m - reserve - screen >= 5 ? Math.Min(sn * Math.Max(0, _d.KeepPerLine), m - reserve - screen - 1) : 0;
        _need[(int)BaseCat.Front] = m - reserve - screen - support; _need[(int)BaseCat.Reserve] = reserve; _need[(int)BaseCat.Screen] = screen; _need[(int)BaseCat.Support] = support; Array.Clear(_got);
        for (var k = 0; k < m; k++) { _cat[k] = 0; var c = s.BaseCat[_groups[_rank[k]].Number]; if (c is >= 1 and <= 4 && _got[c] < _need[c]) { _cat[k] = c; _got[c]++; } }
        for (var k = 0; k < m; k++) { if (_cat[k] != 0) continue; foreach (var c in s_fillOrder) if (_got[(int)c] < _need[(int)c]) { _cat[k] = (byte)c; _got[(int)c]++; break; } }
        // Sides for the front squads
        Array.Clear(_count); var anyLive = false; for (var k = 0; k < s.SideN; k++) anyLive |= _live[k];
        for (var k = 0; k < m; k++) { var num = _groups[_rank[k]].Number; if (_cat[k] != (byte)BaseCat.Front || !anyLive) { s.BaseSide[num] = AideState.NoSide; if (_cat[k] == (byte)BaseCat.Front) _cat[k] = (byte)BaseCat.Reserve; continue; } var side = s.BaseSide[num]; if (side < s.SideN && _live[side]) _count[side]++; else s.BaseSide[num] = AideState.NoSide; }
        for (var k = 0; k < m; k++) { var num = _groups[_rank[k]].Number; if (_cat[k] != (byte)BaseCat.Front || s.BaseSide[num] != AideState.NoSide || OneMan(_rank[k])) continue; var best = BestSide(-1, false); if (best >= 0) { s.BaseSide[num] = (byte)best; _count[best]++; } }
        for (var k = 0; k < m; k++) // one-man squads: only beside others, never alone on a side; else the reserve
        {
            var num = _groups[_rank[k]].Number; if (_cat[k] != (byte)BaseCat.Front || !OneMan(_rank[k])) continue; var side = s.BaseSide[num];
            if (side < s.SideN && Others(side, k, m) > 0) continue; if (side < s.SideN) _count[side]--; var best = BestSide(-1, true); if (best >= 0 && Others(best, k, m) > 0) { s.BaseSide[num] = (byte)best; _count[best]++; } else { s.BaseSide[num] = AideState.NoSide; _cat[k] = (byte)BaseCat.Reserve; }
        }
        if (Since(s.AssignedAt) >= _d.ReassignEvery) { s.AssignedAt = _tick; Rebalance(m); }
        for (var k = 0; k < m; k++) s.BaseCat[_groups[_rank[k]].Number] = _cat[k];
        Breaks(m);
        // Posts
        var worst = MostThreatened(); var res = 0; var resN = 0; for (var k = 0; k < m; k++) if (_cat[k] == (byte)BaseCat.Reserve) resN++; var supAt = 0;
        for (var k = 0; k < m; k++)
        {
            var gi = _rank[k]; var num = _groups[gi].Number;
            switch ((BaseCat)_cat[k])
            {
                case BaseCat.Front: { var side = s.BaseSide[num]; var (j, many) = Slot(side, num, m); if (s.SideLost[side] != 0) FallBack(gi, side, j, many, garrison); else OnSide(gi, garrison ? AideRole.Garrison : AideRole.Ring, side, j, many); break; }
                case BaseCat.Support: { var w = _sup[Math.Min(supAt / Math.Max(1, _d.KeepPerLine), sn - 1)]; supAt++; OnWork(gi, garrison ? AideRole.Garrison : AideRole.Support, w, 0, 1); break; }
                case BaseCat.Screen: { if (worst < 0) break; var a = Corner(worst); var b = Corner(worst + 1); var p = (a + b) / 2 + Out(Vector2.Normalize(b - a)) * _d.ScreenAhead; Point(gi, garrison ? AideRole.Garrison : AideRole.Screen, p, 200 + worst, 0); break; }
                case BaseCat.Reserve: Reserve(gi, garrison, res++, resN); break;
            }
        }
        if (as_ == AideRole.Ring) _s.Why = _noFit >= 0 ? _noFit : BaseWhy(m);
        _baseMode = false;
    }
    private static readonly BaseCat[] s_fillOrder = [BaseCat.Front, BaseCat.Screen, BaseCat.Support, BaseCat.Reserve];

    private bool OneMan(int gi) => _groups[gi].Full <= 1 && _groups[gi].Squads <= 1;
    /// <summary>Full squads first, thin ones (under half) next, one-man squads last; then by number, so the plan doesn't shuffle.</summary>
    private bool BeforeBase(int a, int b) { bool oa = OneMan(a), ob = OneMan(b); return oa != ob ? !oa : Before(a, b); }
    /// <summary>Squads on side k other than one-man ones (k is the squad asking: left out).</summary>
    private int Others(int side, int self, int m) { var n = 0; for (var k = 0; k < m; k++) if (k != self && _cat[k] == (byte)BaseCat.Front && _s.BaseSide[_groups[_rank[k]].Number] == side && !OneMan(_rank[k])) n++; return n; }

    /// <summary>The standing side where one more squad does most: threat / (1 + squads there). Shared: only sides already held.</summary>
    private int BestSide(int except, bool shared)
    {
        var best = -1; var bs = -1f; for (var k = 0; k < _s.SideN; k++) { if (!_live[k] || k == except || shared && _count[k] == 0) continue; var v = _threatOf[k] / (1 + _count[k]); if (v > bs) { bs = v; best = k; } }
        return best;
    }

    /// <summary>At most one squad changes side, and only when the other side is threatened by more than sideMargin over what it holds now (hysteresis: posts don't flip-flop).</summary>
    private void Rebalance(int m)
    {
        var s = _s; int who = -1, to = -1; var gain = 0f;
        for (var k = 0; k < m; k++)
        {
            var num = _groups[_rank[k]].Number; if (_cat[k] != (byte)BaseCat.Front || OneMan(_rank[k])) continue; var from = s.BaseSide[num]; if (from >= s.SideN || s.SideLost[from] != 0 || _count[from] < 1) continue;
            var stay = _threatOf[from] / _count[from]; var b = BestSide(from, false); if (b < 0) continue; var go = _threatOf[b] / (1 + _count[b]);
            if (go > stay * (1 + _d.SideMargin) && go - stay > gain) { gain = go - stay; who = k; to = b; }
        }
        if (who < 0) return; var n2 = _groups[_rank[who]].Number; _count[s.BaseSide[n2]]--; s.BaseSide[n2] = (byte)to; _count[to]++;
    }

    /// <summary>The squad's place among those on its side (by number, so it doesn't shuffle) and how many hold it.</summary>
    private (int J, int Many) Slot(int side, int number, int m)
    {
        int j = 0, many = 0; for (var k = 0; k < m; k++) { if (_cat[k] != (byte)BaseCat.Front) continue; var num = _groups[_rank[k]].Number; if (_s.BaseSide[num] != side) continue; many++; if (num < number) j++; }
        return (j, Math.Max(1, many));
    }

    /// <summary>Breaks and retakes, side by side (Y 2.6 as check-Y corrected it).</summary>
    private void Breaks(int m)
    {
        var s = _s; var reserve = false; for (var k = 0; k < m; k++) reserve |= _cat[k] == (byte)BaseCat.Reserve;
        for (var side = 0; side < s.SideN; side++)
        {
            if (!_live[side]) { s.SideLost[side] = 0; continue; }
            int able = 0, who = 0; var falling = false; for (var k = 0; k < m; k++) { if (_cat[k] != (byte)BaseCat.Front) continue; ref var g = ref _groups[_rank[k]]; if (s.BaseSide[g.Number] != side) continue; able += g.Able; who = who * 31 + g.Number + 1; falling |= g.Doing == "Falling back"; }
            if (who != s.SideWho[side]) { s.SideWho[side] = who; s.SideMen[side] = 0; } var on = BugsOnSide(side);
            if (s.SideLost[side] == 0)
            {
                if (who == 0) continue; if (s.SideMen[side] == 0 && SideManned(side, m)) s.SideMen[side] = able; // its men when it was manned: a break is judged against them (no refills now)
                if (falling || s.SideMen[side] > 0 && (able < _d.BreakShare * s.SideMen[side] || on)) { s.SideLost[side] = 1; s.SideLostAt[side] = _tick; s.SideQuiet[side] = on ? -1 : _tick; }
                continue;
            }
            if (on) { s.SideQuiet[side] = -1; if (s.CounterSide < 0 && reserve && Since(s.SideLostAt[side]) >= _d.CounterWait) { s.CounterSide = side; s.CounterAt = _tick; } } // the reserve hits back
            else if (s.SideQuiet[side] < 0) s.SideQuiet[side] = _tick;
            if (s.SideQuiet[side] >= 0 && Since(s.SideQuiet[side]) >= _d.Retake && SideDug(side)) { s.SideLost[side] = 0; s.SideMen[side] = 0; if (s.CounterSide == side) s.CounterSide = -1; } // taken again: manned and counted afresh
        }
        if (s.CounterSide >= s.SideN || s.CounterSide >= 0 && s.SideLost[s.CounterSide] == 0) s.CounterSide = -1;
    }

    private bool BugsOnSide(int side)
    {
        for (var j = 0; j < _s.WorkN; j++)
        {
            if (_s.WPart[j] != (byte)AideLinePart.Main || _s.WSide[j] != side || _s.WState[j] == (byte)AideLine.Left) continue; var a = WA(j); var ab = WB(j) - a; var l2 = MathF.Max(1, ab.LengthSquared());
            for (var k = 0; k < _kn; k++) { if (!_bugs[k].Now) continue; var p = new Vector2(_bugs[k].X, _bugs[k].Z); var t = Math.Clamp(Vector2.Dot(p - a, ab) / l2, 0, 1); if (Vector2.DistanceSquared(p, a + ab * t) < 25 * 25) return true; }
        }
        return false;
    }
    private bool SideDug(int side) { var any = false; for (var j = 0; j < _s.WorkN; j++) { if (_s.WPart[j] != (byte)AideLinePart.Main || _s.WSide[j] != side || _s.WState[j] == (byte)AideLine.Left) continue; any = true; if (_s.WState[j] < (byte)AideLine.Dug) return false; } return any; }
    /// <summary>Most of the squads on a side stand within 30 m of it.</summary>
    private bool SideManned(int side, int m)
    {
        int on = 0, all = 0; for (var k = 0; k < m; k++) { if (_cat[k] != (byte)BaseCat.Front) continue; ref var g = ref _groups[_rank[k]]; if (_s.BaseSide[g.Number] != side) continue; all++; if (NearSide(side, new Vector2(g.X, g.Z), 30)) on++; }
        return all > 0 && on * 2 >= all;
    }
    private bool NearSide(int side, Vector2 p, float r)
    {
        for (var j = 0; j < _s.WorkN; j++) { if (_s.WPart[j] != (byte)AideLinePart.Main || _s.WSide[j] != side || _s.WState[j] == (byte)AideLine.Left) continue; if (SegDist2(p, WA(j), WB(j)) < r * r) return true; }
        return false;
    }
    private static float SegDist2(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; var t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(1, ab.LengthSquared()), 0, 1); return Vector2.DistanceSquared(p, a + ab * t); }

    /// <summary>Within commander.bunkerReach of a side or support line of the base line (bunkers the player built there get one lone squad each).</summary>
    private bool NearBase(Vector2 p)
    {
        var r = _d.BunkerReach * _d.BunkerReach; for (var j = 0; j < _s.WorkN; j++) if (_s.WState[j] != (byte)AideLine.Left && _s.WPart[j] is (byte)AideLinePart.Main or (byte)AideLinePart.Support && SegDist2(p, WA(j), WB(j)) <= r) return true; return false;
    }

    /// <summary>Squad on its share (j of many) of side k: the side's works end to end, its share's middle decides which work, clipped to it.</summary>
    private void OnSide(int gi, AideRole role, int side, int j, int many)
    {
        var s = _s; var total = 0f; var dug = 1; for (var w = 0; w < s.WorkN; w++) if (IsSide(w, side)) { total += Vector2.Distance(WA(w), WB(w)); if (s.WState[w] < (byte)AideLine.Dug) dug = 0; }
        if (total <= 0) return; float s0 = total * j / many, s1 = total * (j + 1) / many, at = 0, mid = (s0 + s1) / 2;
        for (var w = 0; w < s.WorkN; w++)
        {
            if (!IsSide(w, side)) continue; var len = Vector2.Distance(WA(w), WB(w)); if (mid > at + len && at + len < total - 0.01f) { at += len; continue; }
            float t0 = Math.Clamp((s0 - at) / MathF.Max(1, len), 0, 1), t1 = Math.Clamp((s1 - at) / MathF.Max(1, len), 0, 1); if (t1 - t0 < 0.05f) { t0 = MathF.Max(0, t1 - 0.2f); t1 = MathF.Min(1, t0 + 0.2f); }
            Vector2 p0 = Vector2.Lerp(WA(w), WB(w), t0), p1 = Vector2.Lerp(WA(w), WB(w), t1); ref var g = ref _groups[gi]; var told = Sticky(g.Number, Sum(role, 100 + side, j, many, dug)); if (!Due(g, told, (p0 + p1) / 2)) return;
            Tell(g.Number, role, told, new Told(OrderKind.Move, g.Number, p0.X, p0.Y, p1.X, p1.Y, What: 1)); return;
        }
    }
    private bool IsSide(int w, int side) => _s.WPart[w] == (byte)AideLinePart.Main && _s.WSide[w] == side && _s.WState[w] != (byte)AideLine.Left;

    /// <summary>Squad on its share of base work w (a support line, the reserve trench, a communication trench).</summary>
    private void OnWork(int gi, AideRole role, int w, int j, int many)
    {
        ref var g = ref _groups[gi]; var a = WA(w); var ab = WB(w) - a; Vector2 p0 = a + ab * (j / (float)many), p1 = a + ab * ((j + 1) / (float)many);
        var told = Sticky(g.Number, Sum(role, 128 + w, j, many, _s.WState[w] >= (byte)AideLine.Dug ? 1 : 0)); if (!Due(g, told, (p0 + p1) / 2)) return; Tell(g.Number, role, told, new Told(OrderKind.Move, g.Number, p0.X, p0.Y, p1.X, p1.Y, What: 1));
    }

    /// <summary>A broken side's squads: to the support line behind it if dug, else the reserve trench, else beside the ship.</summary>
    private void FallBack(int gi, int side, int j, int many, bool garrison)
    {
        var role = garrison ? AideRole.Garrison : AideRole.Support; var s = _s; var w = -1;
        for (var i = 0; i < s.WorkN; i++) if (s.WPart[i] == (byte)AideLinePart.Support && s.WSide[i] == side && s.WState[i] is (byte)AideLine.Dug or (byte)AideLine.Manned) w = i;
        if (w < 0) for (var i = 0; i < s.WorkN; i++) if (s.WPart[i] == (byte)AideLinePart.Reserve && s.WState[i] != (byte)AideLine.Left) w = i;
        if (w >= 0) { OnWork(gi, role, w, j, many); return; } Point(gi, role, Ship + Bear(SideBearing(side)) * (ShipHalf() + _d.InnerClear), 220 + side, j);
    }

    /// <summary>The reserve: onto a broken side when it hits back; else in the reserve trench (one in two in its communication trench once that is dug); else beside the ship.</summary>
    private void Reserve(int gi, bool garrison, int j, int many)
    {
        var s = _s; var role = garrison ? AideRole.Garrison : AideRole.BaseReserve;
        if (s.CounterSide >= 0 && s.CounterSide < s.SideN) { OnSide(gi, role, s.CounterSide, j, many); return; }
        int r = -1, link = -1; for (var i = 0; i < s.WorkN; i++) { if (s.WState[i] == (byte)AideLine.Left) continue; if (s.WPart[i] == (byte)AideLinePart.Reserve) r = i; else if (s.WPart[i] == (byte)AideLinePart.Communication && s.WSide[i] == AideState.NoSide && s.WState[i] >= (byte)AideLine.Dug) link = i; }
        if (link >= 0 && j % 2 == 1) { OnWork(gi, role, link, j / 2, Math.Max(1, many / 2)); return; }
        if (r >= 0) { OnWork(gi, role, r, link >= 0 ? j / 2 : j, link >= 0 ? (many + 1) / 2 : many); return; }
        var worst = MostThreatened(); Point(gi, role, Ship + (worst >= 0 ? Bear(SideBearing(worst)) : Vector2.UnitY) * (ShipHalf() + _d.InnerClear), 240, j);
    }

    /// <summary>The bunker's squad (base), told as its role at the base when it is the garrison.</summary>
    private void InBunker(int gi, int b, bool garrison)
    {
        if (!garrison) { InBunker(gi, b); return; } if (b < 0) return; ref var g = ref _groups[gi]; ref var x = ref _bld[b]; var told = BunkerSum(x.Number) ^ (int)AideRole.Garrison; if (!Due(g, told, new(x.X, x.Z))) return;
        Tell(g.Number, AideRole.Garrison, told, new Told(OrderKind.Move, g.Number, x.X, x.Z, What: 2));
    }

    /// <summary>What it says at the base.</summary>
    private int BaseWhy(int m)
    {
        var s = _s; var worst = MostThreatened(); var c = worst >= 0 ? CompassOf(SideBearing(worst)) : 0;
        if (s.CounterSide >= 0) return Code(WhyBaseCounter, CompassOf(SideBearing(s.CounterSide)));
        for (var k = 0; k < s.SideN; k++) if (_live[k] && s.SideLost[k] != 0) return Code(WhyBaseBroke, CompassOf(SideBearing(k)));
        if (_baseAlarm) return Code(WhyBaseAttack, c);
        var sides = false; var depth = false; for (var j = 0; j < s.WorkN; j++) { if (s.WState[j] is not ((byte)AideLine.Planned or (byte)AideLine.Digging)) continue; if (s.WPart[j] == (byte)AideLinePart.Main) sides = true; else depth = true; }
        if (sides) { var first = -1; for (var j = 0; j < s.WorkN; j++) if (s.WPart[j] == (byte)AideLinePart.Main && s.WState[j] is (byte)AideLine.Planned or (byte)AideLine.Digging && s.WSide[j] < s.SideN && (first < 0 || DigsBefore(j, first))) first = j; var f = first >= 0 ? s.WSide[first] : worst; return Code(f >= 0 && SeenThere(f) ? WhyBaseDig : _hiveKnown ? WhyBaseDigHive : WhyBaseDigFirst, f >= 0 ? CompassOf(SideBearing(f)) : c); }
        if (depth) return Code(WhyBaseDepth, c);
        for (var k = 0; k < s.SideN; k++) if (_live[k] && s.SideMen[k] == 0 && s.SideWho[k] != 0) return Code(WhyBaseMan, c);
        return Code(WhyBaseHold, c);
    }

    // ---- Its Sowers

    /// <summary>Its Sowers park behind the reserve (never on a side) and fire only at seen bugs commander.sowerBeyond past the line it holds (the base line at the base), with none of
    /// ours near where the oval falls; a crowd of at least rocketTruck.aiCrowd. One mission at a time, then they look again after a while.</summary>
    private void Sowers()
    {
        if (_wn == 0) return; var s = _s; Vector2 park, dir;
        if (s.SideN > 0 && _hasShip && _atBase) { var worst = MostThreatened(); dir = worst >= 0 ? Bear(SideBearing(worst)) : Vector2.UnitY; park = Ship - dir * (ShipHalf() + _d.InnerClear + 25); }
        else if (s.Front >= 0 && s.Front < s.LineN) { dir = Dir(Mid(s.Front)); park = Mid(s.Front) - dir * (_d.ReserveBack + 40); }
        else { dir = Dir(_mid); park = _mid - dir * 40; }
        var side = new Vector2(dir.Y, -dir.X);
        for (var k = 0; k < _wn; k++)
        {
            ref var g = ref _groups[_sowers[k]]; var at = park + side * ((k - (_wn - 1) / 2f) * 14);
            if (g.Doing == "Firing") continue;
            if (_war.Awake && g.Doing == "Holding" && g.Ammo > 0 && (s.SowerAt[g.Number] < 0 || Since(s.SowerAt[g.Number]) >= 15) && Target(g, out var tx, out var tz))
            {
                s.SowerAt[g.Number] = _tick; _hand(KeySower + g.Number, new Told(OrderKind.FireMission, g.Number, tx, tz, tx, tz)); continue;
            }
            if (g.Doing is not ("Holding" or "Driving" or "Out of rockets: no supply depot or repair depot with rockets near")) continue; // turning to fire, scooting, fetching or loading rockets: never called back to park mid-way (review)
            var told = Sum(AideRole.Park, 251, k, 1, 0); if (!Due(g, told, at)) continue; Tell(g.Number, AideRole.Park, told, new Told(OrderKind.Move, g.Number, at.X, at.Y));
        }
    }

    /// <summary>The biggest crowd of bugs seen now that lies sowerBeyond past the line it holds, within the Sower's reach, and with none of ours near the oval.</summary>
    private bool Target(in GroupInfo sower, out float x, out float z)
    {
        x = z = 0; var r = _rocket; var best = Math.Max(1, (int)r.AiCrowd) - 1; var o = new Vector2(sower.X, sower.Z); var found = false;
        for (var k = 0; k < _kn; k++)
        {
            ref var b = ref _bugs[k]; if (!b.Now || b.Able <= best) continue; var p = new Vector2(b.X, b.Z); var d = Vector2.Distance(p, o); if (d < r.Least || d > r.Reach) continue;
            if (!Beyond(p)) continue; var keep = r.DangerClose + r.SpreadLong * d; var near = false;
            for (var i = 0; i < _gn && !near; i++) { ref var g = ref _groups[i]; if (g.Side == Side.Humans && g.Able > 0 && Vector2.DistanceSquared(new(g.X, g.Z), p) < keep * keep) near = true; }
            if (near) continue; best = b.Able; x = b.X; z = b.Z; found = true;
        }
        return found;
    }

    /// <summary>Well beyond the line it holds: sowerBeyond past the base line (at the base), else past its front line.</summary>
    private bool Beyond(Vector2 p)
    {
        var s = _s;
        if (s.SideN > 0 && (_atBase || s.Front < 0)) { var o = new Vector2(s.ShipX, s.ShipZ); var v = p - o; return v.Length() >= RingRadius(BearingOf(v)) + _d.SowerBeyond; }
        if (s.Front < 0 || s.Front >= s.LineN) return false; var m = Mid(s.Front); return Vector2.Dot(p - m, Dir(m)) >= _d.SowerBeyond;
    }

    // ---- For the picture

    /// <summary>The base works after its Advance lines (numbered 64 on: no L name), with what each is for.</summary>
    internal static int CopyBase(AideState a, Span<AideLineNow> into, int from)
    {
        var n = from; for (var j = 0; j < a.WorkN && n < into.Length; j++) { if (a.WState[j] == (byte)AideLine.Left && a.WBuilding[j] < 0) continue; into[n++] = new AideLineNow(64 + j, a.WAX[j], a.WAZ[j], a.WBX[j], a.WBZ[j], a.WState[j], (AideLinePart)a.WPart[j]); }
        return n;
    }
}
