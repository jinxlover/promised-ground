using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-strip, issue 76; docs/v0310/20-aircraft-plan.md 4.2 and 4.3): where an airstrip may lie. The order and the ghost ask the same question (StripLook), so the picture never says one
// thing while the rules do another. The strip is a straight plane, level across, sloped at most airstrip.slope along, laid through the ground as it is now so that little earth moves. A piece is
// good when its ground is within airstrip.cut of that plane and nothing is in its way. Only the home end must lie in our influence. Everything here only reads, and makes nothing.
public sealed partial class BattleSim
{
    private const string StripTooShort = "Too short", StripTooLong = "Too long", StripNoRoom = "No room for more", StripBlocked = "Block in the way", OnStripWords = "On the airstrip";
    /// <summary>Why a piece of ground won't do (<see cref="LieWhy"/>), in words. 0: it does.</summary>
    private static readonly string[] LieWords = ["", "Too steep", "In the water", "Ore here", "In the way", OnRidgeWords, LandingHere, "Too near the edge of the map", ClearRuinFirst];
    private const byte LieSteep = 1, LieWater = 2, LieOre = 3, LieTaken = 4, LieRidge = 5, LieLanding = 6, LieEdge = 7, LieRuin = 8;

    /// <summary>A strip as an order would leave it. A: its home end; Dir: along it; H, Rise: the plane's height at A and what it gains a metre; N: its pieces, Old of them there before (behind the
    /// new ones when it grows AtHome). Slot: the strip made longer, -1 a new one.</summary>
    private struct StripPlan { public Vector2 A, Dir; public float H, Rise, Piece; public int N, Old, Slot; public bool AtHome; public readonly Vector2 Right => new(Dir.Y, -Dir.X); public readonly float Long => N * Piece; }

    /// <summary>IWar.GuessStrip.</summary>
    public StripGuess GuessStrip(in Told draw) { Span<float> earth = stackalloc float[StripPieces]; return StripLook(draw, earth, sides: true, out _); }

    /// <summary>GuessStrip as the given side sees it (online): the ship's guest only, and only of its own strips.</summary>
    public StripGuess GuessStrip(Side side, in Told draw)
    {
        if (side != Side.Humans || draw.Kind != OrderKind.StripDraw || draw.What != -1 && !OwnBuilding(side, draw.What)) return default; var was = Through(side); try { return GuessStrip(draw); } finally { _viewAs = was; }
    }

    /// <summary>What a StripDraw order would lay. earth: by piece from the home end, the earth of the new ones (m3). sides: the hangar places too (the order doesn't need them).
    /// War.json's canBuild is not asked: it only keeps the strip off the build list. What costs little is asked first: no ground is read for a home end outside our influence, and no hangar places for a strip
    /// that can't be laid. While the far side asks, what its fog hides is left out (LieWhy, GroundSeen): the order is checked again when it is given.</summary>
    private StripGuess StripLook(in Told o, Span<float> earth, bool sides, out StripPlan p)
    {
        p = new StripPlan { Slot = -1 }; earth.Clear(); static StripGuess No(string why) => new(false, why, 0, 0, 0, 0, 0, false, false, 0, 0, 0, 0, 0, 0, 0, default, 0, false);
        if (_w is null || StripKind < 0 || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return No("Nothing like that"); if (!Unlocked(_d.Buildings[StripKind].Needs)) return No(NeedsResearch);
        var shape = o.What < 0 ? NewStrip(o, ref p) : LongerStrip(o, ref p); if (shape != "") return No(shape);

        var a = _d.Airstrip; var b = p.A + p.Dir * p.Long; var added = p.N - p.Old; var price = new Cost(a.Iron * added, 0, 0, 0, Stone: a.Stone * added);
        if ((p.Slot < 0 || p.AtHome) && !InInfluence(p.A.X, p.A.Y))
        {
            float h0 = p.Slot < 0 ? GroundSeen(p.A.X, p.A.Y) : p.H, h1 = p.Slot < 0 ? GroundSeen(b.X, b.Y) : p.H + p.Rise * p.Long;
            return new StripGuess(false, OutsideWords, p.N, uint.MaxValue >> StripPieces - added, 0, 0, 0, false, false, p.A.X, p.A.Y, b.X, b.Y, h0, h1, p.Long, price, 0, CanPay(Side.Humans, price), -1, true);
        }
        if (p.Slot < 0) StripPlane(ref p); var but = p.Slot >= 0 ? _strips[p.Slot].Number : -1; var first = p.AtHome ? 0 : p.Old; uint fresh = 0, good = 0; var bad = ""; var by = -1; var seconds = 0f;
        for (var n = 0; n < p.N; n++)
        {
            if (n < first || n >= first + added) { good |= 1u << n; continue; } fresh |= 1u << n; var why = LieWhy(p, n, 0, a.Level / 2, but, out earth[n], out var who); seconds += a.Work + EarthWork(earth[n]);
            if (why == 0) good |= 1u << n; else if (bad == "") { bad = LieWords[why]; by = who; }
            if (p.AtHome) LaneToo(p, n, but, ref earth[n], ref good, ref bad, ref by); // the lanes it has must reach the new home end
        }
        bool homeOpen = EndOpen(p.A, -p.Dir, out var byHome), farOpen = EndOpen(b, p.Dir, out var byFar); if (bad == "" && !homeOpen && !farOpen) { bad = StripBlocked; by = byFar >= 0 ? byFar : byHome; } // one open end is enough: it is used both ways
        if (bad == "" && Array.Find(_d.Aircraft, NeedsRun) is { } wings && !(farOpen && CanComeIn(wings, b, p.A)) && !(homeOpen && CanComeIn(wings, p.A, b))) bad = LieWords[LieEdge]; // the map must leave an aircraft room to line up before an open end
        return new StripGuess(bad == "", bad, p.N, fresh, good, sides && bad == "" ? HangarPlaces(p, 1, but) : 0, sides && bad == "" ? HangarPlaces(p, -1, but) : 0, homeOpen, farOpen, p.A.X, p.A.Y, b.X, b.Y, p.H, p.H + p.Rise * p.Long, p.Long, price, seconds, CanPay(Side.Humans, price), by);
    }

    /// <summary>StripLook, for a new piece n at the home end of a strip with lanes: the ground of each lane it has must do too.</summary>
    private void LaneToo(in StripPlan p, int n, int but, ref float earth, ref uint good, ref string bad, ref int by)
    {
        if (p.Slot < 0) return; var (mid, half) = HangarLane;
        for (var side = -1; side <= 1; side += 2)
        {
            if ((side > 0 ? _strips[p.Slot].Right : _strips[p.Slot].Left) == 0 && !HangarWaits(but, side) /* v0310-hangar */) continue; var why = LieWhy(p, n, side * mid, half, but, out var more, out var who); earth += more; if (why == 0) continue; good &= ~(1u << n); if (bad == "") { bad = LieWords[why]; by = who; }
        }
    }

    private int StripPiecesMost(float piece) => Math.Clamp((int)(_d.Airstrip.Longest / piece + 1e-3f), 1, StripPieces);

    /// <summary>A new strip from X, Z to ToX, ToZ, in whole pieces. "": there is room for one; else why not.</summary>
    private string NewStrip(in Told o, ref StripPlan p)
    {
        var a = _d.Airstrip; var have = 0; foreach (ref readonly var t in _strips.AsSpan()) if (t.Number != 0) have++; if (have >= Math.Min(a.Most, MostStrips) || !Room()) return StripNoRoom;
        p.A = new Vector2(o.X, o.Z); var to = new Vector2(o.ToX, o.ToZ) - p.A; var len = to.Length(); if (len < 1) { to = p.A - new Vector2(_w!.Ship.X, _w.Ship.Z); if (to.LengthSquared() < 1) to = Vector2.UnitY; } p.Dir = Vector2.Normalize(to); // a click: one piece, away from the ship
        p.Piece = MathF.Max(5, a.Piece); p.N = Math.Clamp((int)MathF.Round(len / p.Piece), 1, StripPiecesMost(p.Piece)); var b = p.A + p.Dir * p.Long; return Inland(p.A) && Inland(b) ? "" : LieWords[LieEdge];
    }

    /// <summary>The plane a new strip lies on.</summary>
    private void StripPlane(ref StripPlan p)
    {
        var a = _d.Airstrip; // the straight line through the ground that moves the least earth, no steeper than airstrip.slope; where that leaves a piece too deep, midway between the highest and lowest ground.
        const int Down = 4, Wide = 5; var many = p.N * Down * Wide; Span<float> h = stackalloc float[StripPieces * Down * Wide]; var sum = 0f; var mid = p.Long / 2;
        for (int n = 0, k = 0; n < p.N * Down; n++) for (var w = 0; w < Wide; w++, k++) { var at = p.A + p.Dir * Metre(n, p.Piece) + p.Right * (((w + 0.5f) / Wide - 0.5f) * a.Level); sum += h[k] = GroundSeen(at.X, at.Y); }
        sum /= many; float up = 0, over = 0; for (var k = 0; k < many; k++) { var t = Metre(k / Wide, p.Piece) - mid; up += t * (h[k] - sum); over += t * t; } p.Rise = Math.Clamp(up / MathF.Max(1, over), -a.Slope, a.Slope);
        float low = 1e9f, high = -1e9f; for (var k = 0; k < many; k++) { var off = h[k] - sum - (Metre(k / Wide, p.Piece) - mid) * p.Rise; low = MathF.Min(low, off); high = MathF.Max(high, off); }
        p.H = sum - mid * p.Rise; if (MathF.Max(high, -low) > a.Cut) p.H += (high + low) / 2;
        static float Metre(int n, float piece) => (n + 0.5f) / Down * piece;
    }

    /// <summary>The strip What made longer, straight on, to the foot of ToX, ToZ on its line: past its far end, or past its home end (which then moves).</summary>
    private string LongerStrip(in Told o, ref StripPlan p)
    {
        var k = StripAt(o.What); if (k < 0 || Find(o.What) is not { Ruin: false } s) return "Nothing like that"; if (s.Doomed) return "That is coming down"; p = StripPlanOf(k);
        var at = Vector2.Dot(new Vector2(o.ToX, o.ToZ) - p.A, p.Dir); var past = at < 0 ? -at : at - p.Long; var more = (int)MathF.Round(past / p.Piece); if (more <= 0) return StripTooShort; more = Math.Min(more, StripPiecesMost(p.Piece) - p.N); if (more <= 0) return StripTooLong;
        p.N += more; if (at < 0) { p.AtHome = true; p.A -= p.Dir * (more * p.Piece); p.H -= p.Rise * (more * p.Piece); } return Inland(p.A) && Inland(p.A + p.Dir * p.Long) ? "" : LieWords[LieEdge];
    }

    /// <summary>The strip in slot k as it lies now. Any thread.</summary>
    private StripPlan StripPlanOf(int k)
    {
        ref readonly var t = ref _strips[k]; var a = new Vector2(t.X, t.Z); var d = new Vector2(t.ToX, t.ToZ) - a; var l = MathF.Max(1, d.Length()); var piece = MathF.Max(1, t.Piece); var n = Math.Clamp((int)MathF.Round(l / piece), 1, StripPieces);
        return new StripPlan { A = a, Dir = d / l, H = t.Height, Rise = (t.ToHeight - t.Height) / l, Piece = piece, N = n, Old = n, Slot = k };
    }

    private bool Inland(Vector2 p) => MathF.Abs(p.X) < _g.Half && MathF.Abs(p.Y) < _g.Half;
    /// <summary>The ground as it is now (m above sea level), down into holes.</summary>
    private float GroundNow(float x, float z) => _field.Land is { } e ? e.Height(x, z) : _g.Walk(x, z);
    /// <summary>The same for a question: while the far side asks, ground it doesn't watch now counts as the untouched land, so no work of the bugs is found by it.</summary>
    private float GroundSeen(float x, float z) => FarAsking && _field.Land is { } e && !WatchedAt(x, z) ? e.Base(x, z) : GroundNow(x, z);

    /// <summary>How far a building must stay from a strip's box (m), beside usual, the least for anything. Earth that is dug or heaped in a line stays off its banks (airstrip.bank): levelling a piece, and
    /// again each time one is mended, closes trenches under its slope. hw: half the line's width, grown to what it digs or heaps.</summary>
    private float StripKeepsOff(BattleData.BuildingData d, float usual, ref float hw)
    {
        if (d.Does == Purpose.Wall) hw = MathF.Max(hw, MathF.Max(0, Wl.DitchAt) + 1); else if (d.Does == Purpose.Bank) hw = MathF.Max(hw, _d.Builders.BankRadius * 1.5f); else if (!Dug(d)) return usual; return MathF.Max(usual, _d.Airstrip.Bank);
    }
    /// <summary>A Ridge stands at x, z. hidden: it does, but the far side that asks hasn't found it.</summary>
    private bool RidgeThere(float x, float z, out bool hidden)
    {
        hidden = false; var bk = _def!; var p = PieceAt(bk, x, z, DefenceBook.RidgeKind); if (p < 0) return false; var place = bk.Line[p]; hidden = FarAsking && (uint)place < (uint)_w!.Buildings.Count && Unfound(_w.Buildings[place]); return true;
    }

    /// <summary>Whether the ground beside piece n of a strip will do: a box as long as the piece, half metres to each side of a line aside metres to the strip's right, all in the strip's plane.
    /// 0: yes, else why not (LieWords). earth: what must be moved (m3). by: the building in the way, -1 none. but: a building (the strip itself) that doesn't count.</summary>
    private byte LieWhy(in StripPlan p, int n, float aside, float half, int but, out float earth, out int by)
    {
        earth = 0; by = -1; var w = _w!; var a = _d.Airstrip; var deep = p.Piece / 2; var metre = (n + 0.5f) * p.Piece; var m = p.A + p.Dir * metre + p.Right * aside; var reach = MathF.Sqrt(half * half + deep * deep); if (MathF.Abs(m.X) + reach > _g.Half - 6 || MathF.Abs(m.Y) + reach > _g.Half - 6) return LieEdge;
        var yaw = MathF.Atan2(p.Dir.X, p.Dir.Y); const float Gap = 1.5f;
        for (var k = 0; k < w.Buildings.Count; k++)
        {
            var s = w.Buildings[k]; if (s.Number == but || s.Ruin && (!s.Lies || s.Side == Side.Bugs)) continue; var d = KindOf(s); if (d.Does == Purpose.Pile || FarAsking && Unfound(s)) continue; float hw = MathF.Max(1, d.HalfWide); var gap = s.Long > 0 ? StripKeepsOff(d, Gap, ref hw) : HangarOfStrip(s, but) ? -0.5f /* v0310-hangar: wall to wall, one to a piece */ : Gap; var hd = s.Long > 0 ? s.Long / 2 : MathF.Max(1, d.HalfDeep);
            var far = reach + gap + MathF.Sqrt(hw * hw + hd * hd); float dx = s.X - m.X, dz = s.Z - m.Y; if (dx * dx + dz * dz > far * far || !BoxesMeet(m.X, m.Y, yaw, half, deep, s.X, s.Z, s.Yaw, hw, hd, gap)) continue; by = s.Number; return s.Ruin ? LieRuin : LieTaken;
        }
        if (StripUnder(m.X, m.Y, yaw, half, deep, but) is var strip and >= 0) { by = strip; return LieTaken; } // another strip's lane (its plate is a building, above)
        var lot = MathF.Abs(aside) > HangarLane.Mid + 0.1f; var bare = lot ? m + p.Right * (MathF.Sign(aside) * _d.Hangar.Apron / 2) : m; // a hangar: its floor only. On its apron an aircraft may stand, as one does whose hangar fell here
        if ((lot || aside == 0) && CraftInBox(bare.X, bare.Y, yaw, lot ? half - _d.Hangar.Apron / 2 : MathF.Min(half, a.Wide / 2), deep)) return LieTaken; // an aircraft stands there: off such a floor it goes by itself (OnOldFloor). Beside a strip it may (one without a bay does), and it makes room when a lane is laid under it (GoesAside)
        if (w.AgeStage is 1 or 2 && (uint)w.AgeKind < (uint)_d.Buildings.Length && _d.Buildings[w.AgeKind] is var sec && BoxesMeet(w.AgeX, w.AgeZ, w.AgeYaw, sec.HalfWide, sec.HalfDeep, m.X, m.Y, yaw, half, deep, 1)) return LieLanding; // the spot kept for the ship's next section
        foreach (var o in w.Planet.Patches)
        {
            if (o.Left <= 0) continue; var to = new Vector2(o.X, o.Z) - m; float along = MathF.Max(0, MathF.Abs(Vector2.Dot(to, p.Dir)) - deep), across = MathF.Max(0, MathF.Abs(Vector2.Dot(to, p.Right)) - half); if (along * along + across * across <= o.Radius * o.Radius) return LieOre;
        }
        const float Look = 4; int nd = Math.Max(2, (int)MathF.Ceiling(2 * deep / Look)), nw = Math.Max(2, (int)MathF.Ceiling(2 * half / Look)); var worst = 0f; var ridges = _def is { Ready: true, N: > 0 };
        for (var i = 0; i < nd; i++) for (var j = 0; j < nw; j++)
        {
            var t = ((i + 0.5f) / nd * 2 - 1) * deep; var at = m + p.Dir * t + p.Right * (((j + 0.5f) / nw * 2 - 1) * half); if (_g.Water(at.X, at.Y) > 0) return LieWater; if (ridges && RidgeThere(at.X, at.Y, out var hidden)) { if (!hidden) return LieRidge; continue; }
            var off = MathF.Abs(GroundSeen(at.X, at.Y) - p.H - p.Rise * (metre + t)); earth += off; worst = MathF.Max(worst, off);
        }
        earth *= 4 * deep * half / (nd * nw); return worst > a.Cut ? LieSteep : (byte)0;
    }

    /// <summary>The air before an end of a strip is clear: nothing of ours stands taller than one part in airstrip.open of its distance, within openFar metres out and openWide to each side.
    /// by: what does (-1 nothing).</summary>
    private bool EndOpen(Vector2 end, Vector2 outward, out int by)
    {
        by = -1; var a = _d.Airstrip; var right = new Vector2(outward.Y, -outward.X); var all = _w!.Buildings;
        for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.Side != Side.Humans || s.Ruin) continue; var d = KindOf(s); if (d.Height <= 0 || d.Does == Purpose.Pile) continue; var mid = new Vector2(s.X, s.Z); var r = MathF.Max(d.HalfWide, d.HalfDeep); var lined = s.Long > 0; if (lined) r = MathF.Max(1, d.HalfWide);
            if (Vector2.Distance(mid, end) > a.OpenFar + a.OpenWide + r + s.Long / 2) continue; var steps = lined ? (int)(s.Long / 4) + 1 : 1; // a wall: looked at every 4 m
            for (var n = 0; n < steps; n++)
            {
                var q = (lined ? LinePoint(s, (n + 0.5f) / steps * s.Long, 0) : mid) - end; var out1 = Vector2.Dot(q, outward); if (out1 <= 0) continue; var near = MathF.Max(0, out1 - r); if (near > a.OpenFar || MathF.Abs(Vector2.Dot(q, right)) - r > a.OpenWide || d.Height <= near / MathF.Max(1, a.Open)) continue;
                by = s.Number; return false;
            }
        }
        return true;
    }

    // ---- Hangar places (v0310-hangar asks these too)

    /// <summary>The middle of the hangar lane beside a strip, from the strip's middle line (m), and half its width.</summary>
    private (float Mid, float Half) HangarLane => (_d.Airstrip.Level / 2 + _d.Hangar.Lane / 2, _d.Hangar.Lane / 2);
    /// <summary>The middle of apron and hangar together, from the strip's middle line (m), and half their depth.</summary>
    private (float Mid, float Half) HangarLot => (_d.Airstrip.Level / 2 + _d.Hangar.Lane + (_d.Hangar.Apron + _d.Hangar.Deep) / 2, (_d.Hangar.Apron + _d.Hangar.Deep) / 2);

    /// <summary>A bit for each piece beside which a hangar will fit on that side (1 right, -1 left). The lane runs from the home end without a gap: a piece whose lane doesn't fit ends that side.</summary>
    private uint HangarPlaces(in StripPlan p, int side, int but)
    {
        var places = 0u; var (lane, laneHalf) = HangarLane; var (lot, lotHalf) = HangarLot;
        for (var n = 0; n < p.N; n++) { if (!LaneThere(p, n, side) && LieWhy(p, n, side * lane, laneHalf, but, out _, out _) != 0) break; if (LieWhy(p, n, side * lot, lotHalf, but, out _, out _) == 0) places |= 1u << n; } return places;
    }

    /// <summary>The lane beside piece n of a strip as planned is laid already (v0310-hangar). Its pieces count from the new home end.</summary>
    private bool LaneThere(in StripPlan p, int n, int side) { if (p.Slot < 0) return false; if (p.AtHome) n -= p.N - p.Old; return (uint)n < StripPieces && ((side > 0 ? _strips[p.Slot].Right : _strips[p.Slot].Left) >> n & 1) != 0; }

    /// <summary>Why no hangar fits beside piece n of the strip in slot k, on that side (1 right, -1 left); "": one does. earth: what its apron and floor and the lane still missing up to it move (m3).</summary>
    private string HangarWhy(int k, int n, int side, out float earth, out int by)
    {
        earth = 0; by = -1; var p = StripPlanOf(k); if ((uint)n >= (uint)p.N) return StripTooShort; var but = _strips[k].Number; var (lane, laneHalf) = HangarLane; var (lot, lotHalf) = HangarLot; float of, more = 0;
        for (var j = 0; j <= n; j++) { if (LaneThere(p, j, side)) continue; var why = LieWhy(p, j, side * lane, laneHalf, but, out of, out by); if (why != 0) return LieWords[why]; more += of; } var last = LieWhy(p, n, side * lot, lotHalf, but, out earth, out by); earth += more; return LieWords[last];
    }

    /// <summary>Where that hangar stands: the middle of its floor, facing the strip. Any thread.</summary>
    private void HangarSpot(int k, int n, int side, out float x, out float z, out float yaw)
    {
        var p = StripPlanOf(k); var q = p.A + p.Dir * ((n + 0.5f) * p.Piece) + p.Right * (side * (_d.Airstrip.Level / 2 + _d.Hangar.Lane + _d.Hangar.Apron + _d.Hangar.Deep / 2)); x = q.X; z = q.Y; var to = p.Right * -side; yaw = MathF.Atan2(to.X, to.Y);
    }

    // ---- Nothing else is built on it

    /// <summary>A box at x, z turned to yaw meets a strip of ours or a lane beside one: that strip's Number, or -1. but: a strip that doesn't count; gap: how far it must stay off. Any thread.</summary>
    private int StripUnder(float x, float z, float yaw, float halfWide, float halfDeep, int but = -1, float gap = 0.5f)
    {
        for (var k = 0; k < _strips.Length; k++)
        {
            ref readonly var t = ref _strips[k]; if (t.Number == 0 || t.Number == but) continue; float dx = t.ToX - t.X, dz = t.ToZ - t.Z; var way = MathF.Atan2(dx, dz); if (BoxesMeet((t.X + t.ToX) / 2, (t.Z + t.ToZ) / 2, way, _d.Airstrip.Level / 2, MathF.Sqrt(dx * dx + dz * dz) / 2, x, z, yaw, halfWide, halfDeep, gap)) return t.Number;
            for (var side = -1; side <= 1; side += 2)
            {
                var lane = LaneToBe(t, side); /* v0310-hangar: and what a hangar drawn there still needs */ if (lane == 0) continue; var along = (StripPieces - BitOperations.LeadingZeroCount(lane)) * t.Piece / 2; var (mid, half) = HangarLane; StripPlace(t, along, side * mid, out var lx, out _, out var lz);
                if (BoxesMeet(lx, lz, way, half, along, x, z, yaw, halfWide, halfDeep, gap)) return t.Number;
            }
        }
        return ApronUnder(x, z, yaw, halfWide, halfDeep, but, gap); // v0310-hangar: nor on the apron before a hangar
    }

    /// <summary>CanBuild: the strip a building order would stand on, or -1.</summary>
    private int StripUnder(in Told o, BattleData.BuildingData d, bool line)
    {
        var hw = MathF.Max(0.6f, d.HalfWide); var gap = line ? StripKeepsOff(d, 0.5f, ref hw) : 0.5f; return line ? StripUnder((o.X + o.ToX) / 2, (o.Z + o.ToZ) / 2, LineYaw(o), hw, Vector2.Distance(new(o.X, o.Z), new(o.ToX, o.ToZ)) / 2, gap: gap) : StripUnder(o.X, o.Z, Faces(o), d.HalfWide, d.HalfDeep);
    }

    /// <summary>CanBuild for the strip's own row (a Build order of it is taken as a StripDraw): StripLook's answer in the words of every building.</summary>
    private BuildGuess StripBuildGuess(in Told o) { Span<float> earth = stackalloc float[StripPieces]; var g = StripLook(new Told(OrderKind.StripDraw, -1, o.X, o.Z, o.ToX, o.ToZ, What: -1), earth, sides: false, out _); return new BuildGuess(g.Can, g.Why, -1, g.Seconds, g.CanPay, Blocker: g.Blocker, Outside: g.Outside); }
}
