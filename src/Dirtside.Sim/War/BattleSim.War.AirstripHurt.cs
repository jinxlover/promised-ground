using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-strip, issue 76; docs/v0310/20-aircraft-plan.md 4.6): an airstrip holed, robbed and mended, and the lane beside it (4.5).
// A hole (airstrip.crater m across or more, whoever made it) breaks the piece it is in, plate or lane. The piece is then work again, like a piece not yet laid: the same labourers and Engineers come by
// themselves, fill and level it, and go on from the stage it had reached. Biters lift the planks of a piece and carry the iron home (hive.json "strip", as with wrecks): its stone stays, and it
// wants new planks. What opens the most strip is done first (StripNext). Whatever changes a bit ends in StripUndone or StripLay, which work out the longest sound run and the state again.
// What the bugs know of it is kept by piece, as they last saw each (StripSeen). One thread, except where it says "any thread". Nothing is made while the war runs.
public sealed partial class BattleSim
{
    /// <summary>Where a holed piece's mending has filled and levelled it (a share of airstrip.mendWork); the rest lays its plate again.</summary>
    private const float MendFills = 0.5f;
    private const string StripShutWords = "Bugs in the way";

    /// <summary>A bit for each piece with a hole in it: in its plate and shoulders, or in a lane beside it. Any thread.</summary>
    private static uint StripHoles(in StripSlot t) => t.Broken | t.RightHoles | t.LeftHoles;

    // ---- Holes

    /// <summary>GroundCrater, before the hole is made, whoever made it; and what bugs heap, fill or cut (BattleSim.Ground.cs). Levelled ground of a strip under it breaks, plate or lane.</summary>
    partial void StripCratered(float x, float z, float r)
    {
        if (r * 2 < _d.Airstrip.Crater - 1e-3f || !float.IsFinite(x + z)) return;
        for (var k = 0; k < _strips.Length; k++) if (_strips[k].Number != 0 && StripTouched(k, x, z, r, out var plate, out var right, out var left)) StripBreak(k, plate, right, left);
    }

    /// <summary>The pieces of strip k whose levelled plate, right lane or left lane a circle touches, a bit each. False: none. Any thread.</summary>
    private bool StripTouched(int k, float x, float z, float r, out uint plate, out uint right, out uint left)
    {
        plate = right = left = 0; ref readonly var t = ref _strips[k]; var half = _d.Airstrip.Level / 2; var lane = half + _d.Hangar.Lane; StripFrom(t, x, z, out var at, out var aside, out var length); var off = MathF.Abs(aside);
        if (at <= -r || at >= length + r) return false; LotsTouched(t.Number, x, z, r, out right, out left); right &= t.Right; left &= t.Left; /* v0310-hangar: a hole on an apron or in a hangar's floor counts as one in the lane before it */ if (off >= lane + r) return (right | left) != 0; var piece = MathF.Max(1, t.Piece); var first = Math.Clamp((int)((at - r) / piece), 0, StripPieces - 1); var last = Math.Clamp((int)((at + r) / piece), 0, StripPieces - 1); var bits = 0u;
        for (var p = first; p <= last; p++) bits |= 1u << p;
        if (off < half + r) plate = bits & t.Levelled; if (aside > half - r) right |= bits & t.Right; if (-aside > half - r) left |= bits & t.Left; return (plate | right | left) != 0;
    }

    /// <summary>Those pieces of strip k have a hole in them now: they are work again from the start (a new hole undoes half a mending; its goods are still there).</summary>
    private void StripBreak(int k, uint plate, uint right, uint left)
    {
        ref var t = ref _strips[k]; if (Find(t.Number) is not { Ruin: false } s) return; Pieces(s); var all = plate | right | left; t.Broken |= plate; t.RightHoles |= right; t.LeftHoles |= left; t.Filled &= ~all;
        for (var p = 0; p < StripPieces; p++) if ((all >> p & 1) != 0) s.Got![p] = s.Labour![p] = s.Mach![p] = 0; StripUndone(k, s);
    }

    /// <summary>Something of a strip that stood is undone: all that follows from its bits is worked out again, and a strip that was whole gets its builders back.</summary>
    private void StripUndone(int k, Structure s)
    {
        var whole = s.Built >= 1; StripSums(k, s); StripCounted(k); StripShort(s, k); s.Version++; if (_tick - s.HurtAt > 600) Lost(); s.HurtAt = _tick; if (!whole || s.Doomed) return; StripHands(s); SendFar(s);
    }

    /// <summary>Labourers work on an unfinished strip by themselves.</summary>
    private void StripHands(Structure s) { if (!s.Doomed && !_handLines.Contains(s.Number) && _handLines.Count < WarState.Most) _handLines.Add(s.Number); }

    /// <summary>What is kept of a strip as of any line (metres done and laid, Dug, Built), from its bits: a piece is done when it is laid and has no hole.</summary>
    private void StripSums(int k, Structure s)
    {
        Pieces(s); ref readonly var t = ref _strips[k]; var sound = t.Laid & ~StripHoles(t); var n = Math.Min(StretchCount(s), StripPieces); float got = 0, laid = 0; var all = true;
        for (var p = 0; p < n; p++)
        {
            var len = StretchLong(s, p); if ((sound >> p & 1) != 0) { s.Got![p] = s.Put![p] = len; s.Dug |= 1UL << p; laid += len; } else { all = false; s.Put![p] = 0; s.Dug &= ~(1UL << p); s.Got![p] = MathF.Min(s.Got[p], len * 0.9999f); } got += s.Got[p];
        }
        s.Laid = laid; s.Built = all ? 1 : MathF.Min(0.9999f, got / MathF.Max(0.1f, s.Long));
    }

    // ---- Mending

    /// <summary>StripLay, for a holed piece: half way its hole is filled and levelled; at the end it is whole, and one that was never laid goes on from the stage it had reached. True: a bit changed.</summary>
    private bool StripMends(Structure s, ref StripSlot t, int p, float len)
    {
        var bit = 1u << p; var g = s.Got![p] / MathF.Max(0.1f, len); var changed = false;
        if ((t.Filled & bit) == 0 && g >= MendFills) { t.Filled |= bit; changed = true; if ((t.Broken & bit) != 0) StripLevel(t, p); if ((t.RightHoles & bit) != 0) LaneLevel(t, p, 1); if ((t.LeftHoles & bit) != 0) LaneLevel(t, p, -1); }
        if (s.Got[p] < len - 1e-3f) return changed; t.Broken &= ~bit; t.RightHoles &= ~bit; t.LeftHoles &= ~bit; t.Filled &= ~bit; t.MendPaid &= ~bit;
        if ((t.Laid & bit) != 0) return true; StripWork(s, p, out var level, out var stone); s.Got[p] = len * ((t.Stoned & bit) != 0 ? stone : (t.Levelled & bit) != 0 ? level : 0); return true;
    }

    /// <summary>Finish: a strip that was whole before at this length is only mended. It is no new building, so nothing is said and nothing counted. False: it is new.</summary>
    private bool StripMended(Structure s)
    {
        var k = StripAt(s.Number); if (k < 0) return false; ref var t = ref _strips[k]; if (!t.Whole) { t.Whole = true; StripOpens(k); return false; } s.Built = 1; s.Why = ""; s.Version++; return true;
    }

    /// <summary>What piece p of strip k costs before work on it may begin: a hole in laid plate airstrip.mendIron and mendStone (a lane or bare ground only work), planks that were carried off their
    /// iron, a new piece its price.</summary>
    private Cost StripCost(int k, int p)
    {
        ref readonly var t = ref _strips[k]; var a = _d.Airstrip; var bit = 1u << p; if ((StripHoles(t) & bit) != 0) return (t.Broken & t.Laid & bit) != 0 ? new Cost(a.MendIron, 0, 0, 0, Stone: a.MendStone) : default; return (t.Bare & bit) != 0 ? new Cost(a.Iron, 0, 0, 0) : StripPrice;
    }
    /// <summary>Piece p of strip k was paid for (or costs nothing now).</summary>
    private bool StripPaid(int k, int p) { ref readonly var t = ref _strips[k]; var bit = 1u << p; return (StripHoles(t) & bit) != 0 ? (t.Broken & t.Laid & bit) == 0 || (t.MendPaid & bit) != 0 : (t.Paid & bit) != 0; }

    /// <summary>Piece p of strip s can't be worked on: a bug hole or another work of theirs stands in it. Any thread.</summary>
    private bool StripShut(Structure s, int p) => IsStrip(s) && StripAt(s.Number) is var k and >= 0 && (uint)p < StripPieces && (_strips[k].Shut >> p & 1) != 0;
    /// <summary>WhyWaits: nothing of a strip is left to do but pieces the bugs stand in.</summary>
    private bool StripStuck(Structure s)
    {
        if (!IsStrip(s) || StripAt(s.Number) is not (var k and >= 0) || _strips[k].Shut == 0) return false; var n = StretchCount(s); for (var p = 0; p < n; p++) if (!StretchDone(s, p) && (_strips[k].Shut >> p & 1) == 0) return false; return true;
    }

    /// <summary>Once a second for an unfinished strip: in which pieces a work of the bugs stands (a hole that came up through the plate). It can't be filled there until that is closed, and
    /// whoever worked there is let go (StripLeaves).</summary>
    private void StripShuts(int k, Structure s)
    {
        ref var t = ref _strips[k]; t.Shut = 0; var half = _d.Airstrip.Level / 2; var all = _w!.Buildings; var piece = MathF.Max(1, t.Piece);
        for (var bi = 0; bi < all.Count; bi++)
        {
            var o = all[bi]; if (o.Side != Side.Bugs || o.Ruin) continue; var d = KindOf(o); var r = d.Does == Purpose.BugHole ? HoleRadius : MathF.Max(d.HalfWide, d.HalfDeep); var steps = o.Long > 0 ? (int)(o.Long / 8) + 1 : 1;
            for (var j = 0; j < steps; j++)
            {
                var q = o.Long > 0 ? LinePoint(o, (j + 0.5f) / steps * o.Long, 0) : new Vector2(o.X, o.Z); StripFrom(t, q.X, q.Y, out var at, out var aside, out var length); if (at <= -r || at >= length + r) continue;
                var first = Math.Clamp((int)((at - r) / piece), 0, StripPieces - 1); var last = Math.Clamp((int)((at + r) / piece), 0, StripPieces - 1);
                for (var p = first; p <= last; p++) { var wide = half + (((aside > 0 ? t.Right : t.Left) >> p & 1) != 0 ? _d.Hangar.Lane + (HangarOn(t.Number, p, aside > 0 ? 1 : -1) >= 0 ? _d.Hangar.Apron + _d.Hangar.Deep : 0) /* v0310-hangar */ : 0); if (MathF.Abs(aside) < wide + r) t.Shut |= 1u << p; }
            }
        }
    }

    /// <summary>The next piece of a strip for a team or gang: of those nobody has and that can be paid for, the one that opens the most strip once it is done (those being worked on counted as done);
    /// of two as good the nearer to the home end. So a new strip grows from its home end outward, and of two holes the one in the middle is filled first. per: how many teams a piece takes (int.MaxValue: whoever
    /// is on it doesn't count, and one that can't be paid for now is named too if there is no other: for its price). -1: none.</summary>
    private int StripNext(Structure s, int per)
    {
        var k = StripAt(s.Number); if (k < 0) return -1; ref readonly var t = ref _strips[k]; var n = Math.Min(StretchCount(s), StripPieces); var sound = t.Laid & ~t.Broken; uint free = 0;
        for (var p = 0; p < n; p++) { if (StretchDone(s, p) || (t.Shut >> p & 1) != 0 || per != int.MaxValue && !StripCan(k, p)) continue; if (per == 1 ? s.Claims[p] != 0 : per != int.MaxValue && TeamsOn(s, p) >= per) sound |= 1u << p; else free |= 1u << p; }
        var best = -1; var open = -1; for (var p = 0; p < n; p++) { if ((free >> p & 1) == 0) continue; var run = RunOf(sound | 1u << p) + (StripCan(k, p) ? 64 : 0); if (run > open) { open = run; best = p; } }
        return best;
    }
    /// <summary>How many bits in a row are set at most.</summary>
    private static int RunOf(uint bits) { var n = 0; while (bits != 0) { bits &= bits << 1; n++; } return n; }
    /// <summary>Which of a strip's three prices piece p has (StripSlot.Afford): 0 mending, 1 planks, 2 a new piece.</summary>
    private static int Costs(in StripSlot t, int p) => (StripHoles(t) >> p & 1) != 0 ? 0 : (t.Bare >> p & 1) != 0 ? 1 : 2;

    // ---- Planks carried off (hive.json "strip": the same Biters, the same numbers as for wrecks; BattleSim.War.Strip.cs)

    /// <summary>In _strip, above every place in the wreck list: a piece of an airstrip (its slot * 32 + the piece).</summary>
    private const int PlankBase = 1 << 20;
    /// <summary>By strip slot: a bit for each piece a Biter is on.</summary>
    [Save.Made("made again once a second")] private readonly uint[] _plankTaken = new uint[MostStrips];

    /// <summary>A piece of plate a Biter can strip, by its code: laid, and its planks worth something. Any thread.</summary>
    private bool PlankAt(int code, out float x, out float z)
    {
        x = z = 0; int k = code / StripPieces, p = code % StripPieces; if ((uint)code >= (uint)(_strips.Length * StripPieces) || _d.Airstrip.Iron <= 0) return false; ref readonly var t = ref _strips[k]; if (t.Number == 0 || (t.Laid >> p & 1) == 0) return false; StripPlace(t, (p + 0.5f) * t.Piece, 0, out x, out _, out z); return true;
    }

    /// <summary>StripErrands: the errand to a piece of plate goes on (and nobody else takes that piece). False: it was lifted, or our men are near.</summary>
    private bool PlankGoesOn(int code, float calm)
    {
        if (!PlankAt(code, out var x, out var z) || calm > 0 && CountNear(x, z, calm, Side.Humans) > 0) return false; _plankTaken[code / StripPieces] |= 1u << code % StripPieces; return true;
    }

    /// <summary>StripErrands, after the wrecks: pieces of laid plate with no man of ours near get the nearest free Biter. A few pieces of each strip are looked at each second, in turn.</summary>
    private void PlankErrands(float reach, float calm, int most, ref int busy)
    {
        const int Looks = 4; var second = _tick / ISimView.TicksPerSecond;
        for (var k = 0; k < _strips.Length && busy < most; k++)
        {
            ref readonly var t = ref _strips[k]; if (t.Number == 0 || t.Laid == 0) continue; var n = StripPieces - BitOperations.LeadingZeroCount(t.Laid);
            for (var j = 0; j < Looks && j < n && busy < most; j++)
            {
                var p = (second * Looks + j) % n; var code = k * StripPieces + p; if ((_plankTaken[k] >> p & 1) != 0 || !PlankAt(code, out var x, out var z)) continue; var best = FreeBiter(x, z, reach, planks: true /* v0310-minds */); if (best < 0 || calm > 0 && CountNear(x, z, calm, Side.Humans) > 0) continue;
                SendStripper(best, PlankBase + code, x, z); _plankTaken[k] |= 1u << p; busy++; Think("A Biter is sent to lift planks off their airstrip", x, z);
            }
        }
    }

    /// <summary>StripLift, for a piece of plate: the Biter takes the iron of its planks. The stone stays; the piece wants new planks (airstrip.iron) and a third of the work.</summary>
    private void PlankLift(int i, ref Body b, int code)
    {
        if (!PlankAt(code, out _, out _)) return; int k = code / StripPieces, p = code % StripPieces; ref var t = ref _strips[k]; if (Find(t.Number) is not { Ruin: false } s) return; var bit = 1u << p; Pieces(s);
        b.Load = (byte)Good.Iron; b.Many = (ushort)Math.Min(_d.Airstrip.Iron, ushort.MaxValue); b.Wait = 0; Do(ref b, Act.Carry);
        t.Laid &= ~bit; t.Paid &= ~bit; t.MendPaid &= ~bit; t.Bare |= bit; s.Labour![p] = s.Mach![p] = 0; if ((StripHoles(t) & bit) == 0) { StripWork(s, p, out _, out var stone); s.Got![p] = StretchLong(s, p) * stone; } StripUndone(k, s);
    }

    /// <summary>A strip's slot is free, or its pieces moved by places on (it grew at its home end): no Biter is left on its way to the wrong one.</summary>
    private void PlanksMoved(int k, int by)
    {
        for (var i = 0; i < _strip.Length; i++) { var code = _strip[i] - 1 - PlankBase; if (code < 0 || code / StripPieces != k) continue; _strip[i] = by > 0 && code % StripPieces + by < StripPieces ? _strip[i] + by : 0; } _plankTaken[k] = by > 0 ? _plankTaken[k] << by : 0;
    }

    // ---- The lane beside it (plan 4.5; the hangar's track asks for it)

    /// <summary>The lane beside piece p on that side (1 right, -1 left) levelled: part of the strip's own plane, one operation.</summary>
    private void LaneLevel(in StripSlot t, int p, int side)
    {
        var (mid, half) = HangarLane; StripPlace(t, p * t.Piece, side * mid, out var x0, out var h0, out var z0); StripPlace(t, (p + 1) * t.Piece, side * mid, out var x1, out var h1, out var z1);
        GroundLevel(x0, z0, x1, z1, half, h0, h1, _d.Airstrip.Bank, Side.Humans); StripWays(t, p, side); LotAgain(t, p, side); // v0310-hangar: and the hangar's ground behind it
    }

    /// <summary>The lane of the strip in slot k on that side is made one piece longer, from the home end on, until it reaches piece n (at most one piece a call: each changes much ground). True: it
    /// reaches n. Whether the ground will do was asked before (HangarWhy). Later holes in it are mended with the strip's.</summary>
    private bool LaneGrows(int k, int side, int n)
    {
        ref var t = ref _strips[k]; if (t.Number == 0 || (uint)n >= (uint)StripPlanOf(k).N) return false; ref var lane = ref side > 0 ? ref t.Right : ref t.Left; var p = BitOperations.TrailingZeroCount(~lane); if (p > n) return true;
        lane |= 1u << p; LaneLevel(t, p, side); if (Find(t.Number) is { } s) s.Version++; return BitOperations.TrailingZeroCount(~lane) > n;
    }

    /// <summary>An aircraft can roll along that lane between pieces a and b (its hangar's and the one it goes on the plate at): all of it is there and has no hole. Any thread.</summary>
    private bool LaneSound(int k, int side, int a, int b)
    {
        ref readonly var t = ref _strips[k]; if (a > b) (a, b) = (b, a); if (t.Number == 0 || a < 0 || b >= StripPieces) return false; var sound = side > 0 ? t.Right & ~t.RightHoles : t.Left & ~t.LeftHoles; var all = uint.MaxValue >> StripPieces - 1 - (b - a) << a; return (sound & all) == all;
    }
    /// <summary>The middle of that lane, so many metres from the home end; y metres above sea level. Any thread.</summary>
    private void LanePlace(int k, int side, float metre, out float x, out float y, out float z) => StripPlace(_strips[k], metre, side * HangarLane.Mid, out x, out y, out z);

    /// <summary>StripLay, when piece p's ground is levelled: a strip made longer at its home end takes the lanes it has along.</summary>
    private void LanesAlong(ref StripSlot t, int p)
    {
        var bit = 1u << p; if ((t.Right & bit) == 0 && t.Right >> p >> 1 != 0) { t.Right |= bit; LaneLevel(t, p, 1); } if ((t.Left & bit) == 0 && t.Left >> p >> 1 != 0) { t.Left |= bit; LaneLevel(t, p, -1); }
    }

    // ---- What the bugs know of it (read only where a person plays them)

    /// <summary>Once a second while a person plays the bugs: each piece they watch now is remembered as it is, and the strip is found.</summary>
    private void StripSeenNow(int k)
    {
        ref var t = ref _strips[k]; if (Find(t.Number) is not { Ruin: false } s) return; var n = StretchCount(s); uint now = 0; for (var p = 0; p < n && p < StripPieces; p++) { StripPlace(t, (p + 0.5f) * t.Piece, 0, out var x, out _, out var z); if (_w!.BugSight.Watched(x, z)) now |= 1u << p; }
        if (now == 0) return; ref var e = ref t.Seen; e.Laid = e.Laid & ~now | t.Laid & now; e.Broken = e.Broken & ~now | t.Broken & now; e.Levelled = e.Levelled & ~now | t.Levelled & now; e.Stoned = e.Stoned & ~now | t.Stoned & now;
        e.Right = e.Right & ~now | t.Right & now; e.Left = e.Left & ~now | t.Left & now; e.RightHoles = e.RightHoles & ~now | t.RightHoles & now; e.LeftHoles = e.LeftHoles & ~now | t.LeftHoles & now; if ((now & (t.Levelled | t.Right | t.Left)) == 0) return;
        BugSaw(s); s.BugSeenBuilt = StripAsSeen(t, e, out var known) ? SeenShare(known) : 0;
    }

    /// <summary>Strips that are gone, as the bugs last saw them: like any other building of ours, one that was taken down where no bug watched still stands for them. A whole slot each (Number 0: free),
    /// of which the place and Seen are read. StripsGoneSeen empties it once each piece they knew was looked at again; when all are taken the oldest goes.</summary>
    private readonly StripSlot[] _stripGone = new StripSlot[MostStrips];

    /// <summary>StripFell: what a person who plays the bugs knew of it is kept.</summary>
    private void StripGone(in StripSlot t)
    {
        if (!BugsSeated || (t.Seen.Levelled | t.Seen.Right | t.Seen.Left) == 0) return; var at = 0; for (var j = 0; j < _stripGone.Length; j++) { if (_stripGone[j].Number == 0) { at = j; break; } if (_stripGone[j].Number < _stripGone[at].Number) at = j; }
        StripForgot(at); _stripGone[at] = t with { Rolls = 0 };
    }
    /// <summary>The bugs know nothing of that strip any more, nor of its building.</summary>
    private void StripForgot(int at) { var number = _stripGone[at].Number; if (number == 0) return; if (Find(number) is { } s) { s.BugKnown = false; s.BugSeenAt = -1; } _stripGone[at] = default; }
    /// <summary>Once a second while a person plays the bugs: they see that a piece they knew is gone.</summary>
    private void StripsGoneSeen()
    {
        for (var j = 0; j < _stripGone.Length; j++)
        {
            ref var t = ref _stripGone[j]; if (t.Number == 0) continue; ref var e = ref t.Seen; uint left = 0; var all = e.Levelled | e.Right | e.Left; for (var p = 0; p < StripPieces; p++) { if ((all >> p & 1) == 0) continue; StripPlace(t, (p + 0.5f) * t.Piece, 0, out var x, out _, out var z); if (!_w!.BugSight.Watched(x, z)) left |= 1u << p; }
            if (left == 0) { StripForgot(j); continue; } e.Laid &= left; e.Broken &= left; e.Levelled &= left; e.Stoned &= left; e.Right &= left; e.Left &= left; e.RightHoles &= left; e.LeftHoles &= left;
        }
    }

    private static StripSeen StripBits(in StripSlot t) => new() { Laid = t.Laid, Broken = t.Broken, Levelled = t.Levelled, Stoned = t.Stoned, Right = t.Right, Left = t.Left, RightHoles = t.RightHoles, LeftHoles = t.LeftHoles };

    /// <summary>A strip as the bugs know it: from the first piece they have seen to the last, and not a word more. So they don't learn that it grew, where its ends are or what it can carry. False: they have seen
    /// nothing of it. It only reads.</summary>
    private static bool StripAsSeen(in StripSlot t, in StripSeen e, out StripNow now)
    {
        now = default; var all = e.Levelled | e.Right | e.Left; if (all == 0) return false; var a = BitOperations.TrailingZeroCount(all); var b = StripPieces - BitOperations.LeadingZeroCount(all); StripPlace(t, a * t.Piece, 0, out var x0, out var h0, out var z0); StripPlace(t, b * t.Piece, 0, out var x1, out var h1, out var z1);
        now = new StripNow(t.Number, x0, z0, x1, z1, MathF.Atan2(x1 - x0, z1 - z0), h0, h1, e.Laid >> a, e.Broken >> a, 0, StripState.Levelling, Levelled: e.Levelled >> a, Stoned: e.Stoned >> a, PieceLong: t.Piece, Right: e.Right >> a, Left: e.Left >> a, RightHoles: e.RightHoles >> a, LeftHoles: e.LeftHoles >> a); return true;
    }
    private static float StripLong(in StripNow s) => MathF.Sqrt((s.ToX - s.X) * (s.ToX - s.X) + (s.ToZ - s.Z) * (s.ToZ - s.Z));
    /// <summary>The share of the pieces they know that they last saw laid and whole.</summary>
    private static float SeenShare(in StripNow s) => Math.Clamp(BitOperations.PopCount(s.Laid & ~s.Broken) * s.PieceLong / MathF.Max(1, StripLong(s)), 0, 1);

    /// <summary>Now, for the building of a strip through the bugs' eyes: the same place and share as StripAsSeen; not known at all while they have seen nothing of it. It only reads.</summary>
    private BuildingNow StripSeenNow(Structure s, BattleData.BuildingData d)
    {
        var k = StripAt(s.Number); StripNow n = default; var known = k >= 0 && StripAsSeen(_strips[k], _strips[k].Seen, out n); for (var j = 0; j < _stripGone.Length && !known; j++) if (_stripGone[j].Number == s.Number) known = StripAsSeen(_stripGone[j], _stripGone[j].Seen, out n);
        float x = (n.X + n.ToX) / 2, z = (n.Z + n.ToZ) / 2; return new BuildingNow(s.Number, s.Kind, s.Side, x, z, n.Yaw, SeenShare(n), known ? d.Health : 0, d.Health, 0, 0, d.Crew, -1, !known, x, z, "", known, StripLong(n), -1, 0, 0, 0, d.Room, LastSeen: !ViewSight.Watched(x, z));
    }
}
