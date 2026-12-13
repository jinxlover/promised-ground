using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-strip, issue 76; docs/v0310/20-aircraft-plan.md 4.1 to 4.4 and 4.6): the airstrip. (BattleSim.War.Strip.cs is another thing: Biters taking wrecks apart.)
// A strip is a line building of ours (Structure.Long, stretches of one piece each, BattleSim.War.Stretches.cs) with a StripSlot of the same Number beside it: one levelled plane, and a bit for each
// piece. Drawn by OrderKind.StripDraw only; what may lie where is BattleSim.War.AirstripPlace.cs. A piece is paid when work on it begins, then goes through three stages: its ground levelled (one
// Level operation), stone, iron planks. Engineers, labourers and the Construction Vehicle build it as any line, one team to a piece, from the home end outward.
// Holes, planks carried off, mending and the lane: BattleSim.War.AirstripHurt.cs. What an aircraft asks: BattleSim.War.AirstripAsk.cs. One thread, except the readers marked "any thread". Nothing is made while the war runs.
public sealed partial class BattleSim
{
    /// <summary>The most pieces of one strip: a bit each in a uint.</summary>
    private const int StripPieces = 32;
    /// <summary>By strip slot and piece (k * StripPieces + piece): the earth moved to level it (m3), worked out when it is drawn. Cleared in StripClears.</summary>
    private readonly float[] _stripEarth = new float[MostStrips * StripPieces];
    /// <summary>A bit for each strip whose crossing lamps are red this tick (StepStrips). Read by every body that walks.</summary>
    [Save.Made("worked out every tick")] private int _stripRed;
    [Save.Made("found again by its name")] private int _stripKind = -2;
    private int StripKind => _stripKind != -2 ? _stripKind : _stripKind = Array.FindIndex(_d.Buildings, b => b.Does == Purpose.Airstrip);

    private bool IsStrip(Structure s) => s.Long > 0 && KindOf(s).Does == Purpose.Airstrip;
    /// <summary>A strip of which something was ever laid: it is never cancelled as an outline, only taken down.</summary>
    private bool StripStarted(Structure s) => IsStrip(s) && StripAt(s.Number) is var k and >= 0 && _strips[k].Stood;
    /// <summary>How long a stretch of line s is: a piece of a strip, else builders.lineStep. Any thread.</summary>
    private float LineStepOf(Structure s) => IsStrip(s) && StripAt(s.Number) is var k and >= 0 && _strips[k].Piece > 0 ? _strips[k].Piece : _d.Builders.LineStep;
    /// <summary>Team-seconds for a metre of stretch p of line s. Any thread.</summary>
    private float LinePer(Structure s, int p) => MathF.Max(0.1f, IsStrip(s) ? StripWork(s, p) / MathF.Max(1, StretchLong(s, p)) : KindOf(s).Seconds);

    /// <summary>Team-seconds of piece p's three stages together, and (out) the shares of it after which its ground is levelled and its stone lies. One with a hole: of its mending, and the share after
    /// which the hole is filled. Any thread.</summary>
    private float StripWork(Structure s, int p, out float level, out float stone)
    {
        var a = _d.Airstrip; var k = StripAt(s.Number); if (k >= 0 && (uint)p < StripPieces && (StripHoles(_strips[k]) >> p & 1) != 0) { level = stone = MendFills; return MathF.Max(1, a.MendWork); } var first = EarthWork(k < 0 || (uint)p >= StripPieces ? 0 : _stripEarth[k * StripPieces + p]) + a.LevelWork; var second = first + a.StoneWork; var all = MathF.Max(second + 1, second + a.Work - a.LevelWork - a.StoneWork);
        level = first / all; stone = second / all; return all;
    }
    private float StripWork(Structure s, int p) => StripWork(s, p, out _, out _);
    private float EarthWork(float earth) => earth / MathF.Max(0.1f, _d.Airstrip.Earth);

    /// <summary>The metres of stretch p of a strip over which its men work now: each stage is gone over once, from the home side on. Any thread.</summary>
    private float StripSweep(Structure s, int p, float got, float len)
    {
        if (len <= 0) return 0; StripWork(s, p, out var level, out var stone); var g = got / len; return len * Math.Clamp(g < level ? g / level : g < stone ? (g - level) / (stone - level) : (g - stone) / MathF.Max(1e-3f, 1 - stone), 0, 1);
    }

    /// <summary>How far to the side of line s its n-th man works: spread over the plate on a strip, else side metres one way or the other. Any thread.</summary>
    private float WorkAside(Structure s, int n, bool helper, float side) => IsStrip(s) ? ((n * 3 + (helper ? 1 : 0)) % 8 - 3.5f) * _d.Airstrip.Wide / 8 : ((n & 1) == 0) != helper ? side : -side;

    /// <summary>What the man at x, z does on a strip: levels ground or rolls stone (a shovel), or pins planks down. Any other work: Work. Any thread.</summary>
    private Act StripAct(Structure? s, float x, float z)
    {
        if (s is not { Built: < 1, Doomed: false, Got: { } got } || !IsStrip(s) || StripAt(s.Number) is not (var k and >= 0)) return Act.Work; var p = StretchOfMetre(s, Metre(s, x, z)); ref readonly var t = ref _strips[k]; StripWork(s, p, out _, out var stone);
        return (uint)p < StripPieces && (StripHoles(t) >> p & 1) != 0 && (t.Broken & t.Laid) >> p << 31 == 0 /* a hole with no planks round it */ || got[p] < stone * StretchLong(s, p) ? Act.Dig : Act.PinPlank;
    }
    /// <summary>The building in that place is a strip being laid or mended (BodyJob.LayingStrip). Any thread.</summary>
    private bool StripJob(int slot) => _w is { } w && (uint)slot < (uint)w.Buildings.Count && w.Buildings[slot] is { Built: < 1, Doomed: false, Ruin: false } s && IsStrip(s);

    // ---- The order

    /// <summary>GiveWar, OrderKind.StripDraw: a new strip (What -1), or one of ours made longer.</summary>
    partial void StripDrawOrder(in Told o)
    {
        Span<float> earth = stackalloc float[StripPieces]; var g = StripLook(o, earth, sides: false, out var p); if (!_aideGives && o.What < 0) _lastPlaced = -1; if (!g.Can) return;
        var mid = new Vector2(g.X + g.ToX, g.Z + g.ToZ) / 2; Structure? s; int k;
        if (p.Slot < 0)
        {
            s = Place(StripKind, mid.X, mid.Y, MathF.Atan2(p.Dir.X, p.Dir.Y), 0); if (s is null) return; k = TakeStrip(s); if (k < 0) { Wreck(s, quiet: true); return; }
            s.Asked = !_aideGives; if (!_aideGives) _lastPlaced = s.Number; _strips[k].Piece = p.Piece;
        }
        else { k = p.Slot; s = Find(_strips[k].Number); if (s is null) return; if (p.AtHome) StripShift(k, s, p.N - p.Old); s.X = mid.X; s.Z = mid.Y; }
        Pieces(s); s.Long = g.Long; ref var t = ref _strips[k]; t.X = g.X; t.Z = g.Z; t.ToX = g.ToX; t.ToZ = g.ToZ; t.Height = g.Height; t.ToHeight = g.ToHeight;
        for (var n = 0; n < p.N; n++) if ((g.New >> n & 1) != 0) _stripEarth[k * StripPieces + n] = earth[n];
        t.Whole = false; StripSums(k, s); s.Version++; s.Why = "Waiting for Engineers"; StripCounted(k); StripOpens(k); StripShort(s, k);
        StripHands(s); SendFar(s); // labourers come by themselves, and the nearest idle Engineers
    }

    /// <summary>A strip made longer at its home end: what is kept by piece moves n places on, as piece 0 is always at the home end.</summary>
    private void StripShift(int k, Structure s, int n)
    {
        if (n <= 0 || n >= StripPieces) return; Pieces(s); ref var t = ref _strips[k]; t.Laid <<= n; t.Broken <<= n; t.Levelled <<= n; t.Stoned <<= n; t.Paid <<= n; t.Filled <<= n; t.MendPaid <<= n; t.Bare <<= n; t.Shut <<= n; t.Right <<= n; t.Left <<= n; t.RightHoles <<= n; t.LeftHoles <<= n;
        ref var e = ref t.Seen; e.Laid <<= n; e.Broken <<= n; e.Levelled <<= n; e.Stoned <<= n; e.Right <<= n; e.Left <<= n; e.RightHoles <<= n; e.LeftHoles <<= n; PlanksMoved(k, n);
        var by = n * t.Piece; if (t.Rolls != 0) { t.DueFrom += by; t.DueTo += by; } t.RedFrom += by; t.RedTo += by; s.Dug <<= n; s.FromEnd = 0; Array.Clear(s.Claims);
        Moved(s.Got!, 0, StripPieces, n); Moved(s.Put!, 0, StripPieces, n); Moved(s.Labour!, 0, StripPieces, n); Moved(s.Mach!, 0, StripPieces, n); Moved(_stripEarth, k * StripPieces, StripPieces, n);
        for (var g = 0; g < _stretchOf.Length; g++) if (_stretchSite[g] == s.Number && _stretchOf[g] >= 0) _stretchOf[g] += n;
        for (var u = 0; u < _handStretch.Length; u++) if (_handDigs[u] == s.Number && _handStretch[u] >= 0) _handStretch[u] += n;
        static void Moved(float[] a, int from, int many, int by) { Array.Copy(a, from, a, from + by, many - by); Array.Clear(a, from, by); }
    }

    // ---- Building it (from StepBuilding's line branch, once a second)

    private Cost StripPrice => new(_d.Airstrip.Iron, 0, 0, 0, Stone: _d.Airstrip.Stone);
    /// <summary>What was paid for a strip so far: its pieces that were begun (of those whose planks were carried off, the stone).</summary>
    private Cost StripPaidFor(Structure s) { var k = StripAt(s.Number); if (k < 0) return default; var n = BitOperations.PopCount(_strips[k].Paid); var bare = BitOperations.PopCount(_strips[k].Bare & ~_strips[k].Paid); var a = _d.Airstrip; return new Cost(a.Iron * n, 0, 0, 0, Stone: a.Stone * (n + bare)); }
    /// <summary>What the next piece to be worked on costs (StripNext): for what is owed and the words about it.</summary>
    private Cost StripNextCost(Structure s) { var k = StripAt(s.Number); if (k < 0) return StripPrice; Pieces(s); var p = StripNext(s, int.MaxValue); return p < 0 || StripPaid(k, p) ? default : StripCost(k, p); }

    /// <summary>Piece p may be worked on: it was paid for, or is now. False: the goods aren't there.</summary>
    private bool StripPays(Structure s, int p)
    {
        var k = StripAt(s.Number); if (k < 0 || (uint)p >= StripPieces) return false; var bit = 1u << p; if (StripPaid(k, p)) return true; if (!Pay(Side.Humans, StripCost(k, p))) return false;
        if ((StripHoles(_strips[k]) & bit) != 0) _strips[k].MendPaid |= bit; else _strips[k].Paid |= bit; s.Version++; return true;
    }

    /// <summary>Before a strip grows: labourers know of it, and work on a piece that can't be paid for, or that bugs stand in, counts for nothing.</summary>
    private void StripPay(Structure s)
    {
        var k = StripAt(s.Number); if (k < 0) return; Pieces(s); StripHands(s); StripShuts(k, s); var n = StretchCount(s);
        for (var p = 0; p < n; p++) if ((s.Labour![p] > 0 || s.Mach![p] > 0) && !StretchDone(s, p) && ((_strips[k].Shut >> p & 1) != 0 || !StripPays(s, p))) s.Labour[p] = s.Mach![p] = 0;
        StripShort(s, k); StripLeaves(k, s);
    }

    /// <summary>Piece p of strip k can be worked on now: no bugs stand in it, and it was paid for or can be. Any thread.</summary>
    private bool StripCan(int k, int p) { ref readonly var t = ref _strips[k]; return (t.Shut >> p & 1) == 0 && (StripPaid(k, p) || (t.Afford >> Costs(t, p) & 1) != 0); }
    /// <summary>The same the other way round, for any line: never true of one that is no strip. Any thread.</summary>
    private bool StripNotNow(Structure s, int p) => IsStrip(s) && StripAt(s.Number) is var k and >= 0 && (uint)p < StripPieces && !StripCan(k, p);

    /// <summary>Whoever holds a piece that can't be worked on now lets go of it: teams look for another or for other work, labourers go back to the share (they may be the ones who carry the stone).</summary>
    private void StripLeaves(int k, Structure s)
    {
        uint not = 0; var n = Math.Min(StretchCount(s), StripPieces); for (var p = 0; p < n; p++) if (!StretchDone(s, p) && !StripCan(k, p)) not |= 1u << p; if (not == 0) return;
        for (var g = 0; g < _stretchOf.Length; g++) if (_stretchSite[g] == s.Number && (uint)_stretchOf[g] < StripPieces && (not >> _stretchOf[g] & 1) != 0) _stretchOf[g] = -1;
        for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == s.Number && (uint)_handStretch[u] < StripPieces && (not >> _handStretch[u] & 1) != 0) { if (TiedTo(u, s.Number)) _handStretch[u] = -1; else LetGo(u); }
    }

    /// <summary>What it can pay for now (StripSlot.Afford). It waits for goods while no piece that is paid for is left to do and no other can be paid: teams then take other work, and it says what is short.</summary>
    private void StripShort(Structure s, int k)
    {
        ref var t = ref _strips[k]; var a = _d.Airstrip; t.Afford = (byte)((CanPay(Side.Humans, new Cost(a.MendIron, 0, 0, 0, Stone: a.MendStone)) ? 1 : 0) | (CanPay(Side.Humans, new Cost(a.Iron, 0, 0, 0)) ? 2 : 0) | (CanPay(Side.Humans, StripPrice) ? 4 : 0));
        var n = StretchCount(s); var open = false; for (var p = 0; p < n && !open; p++) open = !StretchDone(s, p) && StripCan(k, p); s.Waiting = false; s.Short = Good.None; s.ShortAll = 0; if (open || s.Built >= 1) return;
        var price = StripNextCost(s); for (var g = 1; g < WarState.Goods; g++) { var need = price[(Good)g]; if (need <= 0 || need <= Stored(Side.Humans, (Good)g)) continue; s.ShortAll |= 1 << g; if (s.Short == Good.None) s.Short = (Good)g; }
        s.Waiting = s.Short != Good.None;
    }

    /// <summary>A strip waits for goods: the labourers on it go back to the share (they may be the ones who carry the stone). Those sent there by hand stay.</summary>
    private void StripLetsGo(Structure s) { for (var u = 0; u < WorkerSlots; u++) if (_handDigs[u] == s.Number && !TiedTo(u, s.Number)) LetGo(u); }

    /// <summary>Lay, for a strip: each piece's stages as far as its work has come. The ground of a piece is levelled once, in one operation (a far player's ground drops a longer one).</summary>
    private void StripLay(Structure s)
    {
        var k = StripAt(s.Number); if (k < 0) return; Pieces(s); ref var t = ref _strips[k]; var n = Math.Min(StretchCount(s), StripPieces); var changed = false;
        for (var p = 0; p < n; p++)
        {
            var len = StretchLong(s, p); var bit = 1u << p; if ((StripHoles(t) & bit) != 0) { changed |= StripMends(s, ref t, p, len); continue; } if ((t.Laid & bit) != 0) continue;
            StripWork(s, p, out var level, out var stone); var g = s.Got![p] / MathF.Max(0.1f, len); var done = s.Got[p] >= len - 1e-3f;
            if ((t.Levelled & bit) == 0 && (done || g >= level)) { t.Levelled |= bit; StripLevel(t, p); LanesAlong(ref t, p); changed = true; }
            if ((t.Stoned & bit) == 0 && (done || g >= stone)) { t.Stoned |= bit; changed = true; }
            if (done) { t.Laid |= bit; t.Bare &= ~bit; t.Stood = changed = true; }
        }
        StripSums(k, s); if (changed) { s.Version++; StripCounted(k); }
    }

    /// <summary>The whole strip with this Number laid and whole at once, for nothing: for a scene that is set up (Spectate), never in play.</summary>
    private void StripWhole(int number)
    {
        if (Find(number) is not { Ruin: false } s || StripAt(number) is not (var k and >= 0)) return; Pieces(s); ref var t = ref _strips[k]; var n = Math.Min(StretchCount(s), StripPieces);
        for (var pass = 0; pass < 2; pass++) { for (var p = 0; p < n; p++) { t.Paid |= 1u << p; s.Got![p] = StretchLong(s, p); } StripLay(s); } /* twice: first the holes, then the rest */ s.Waiting = false; if (s.Built >= 1) Finish(s);
    }

    /// <summary>The ground of piece p made part of the strip's plane, its sides sloped over airstrip.bank.</summary>
    private void StripLevel(in StripSlot t, int p)
    {
        var a = _d.Airstrip; StripPlace(t, p * t.Piece, 0, out var x0, out var h0, out var z0); StripPlace(t, (p + 1) * t.Piece, 0, out var x1, out var h1, out var z1);
        GroundLevel(x0, z0, x1, z1, a.Level / 2, h0, h1, a.Bank, Side.Humans); StripWays(t, p, 0);
    }

    /// <summary>The way maps are told that piece p of strip t changed (side 0: its plate; 1, -1: the lane on that side): levelled, or the strip is gone. A road worn there before ends where it is strip now.</summary>
    private void StripWays(in StripSlot t, int p, int side)
    {
        var (mid, half) = side == 0 ? (0, _d.Airstrip.Level / 2) : HangarLane; StripPlace(t, (p + 0.5f) * t.Piece, side * mid, out var x, out _, out var z); var r = t.Piece / 2 + half + _d.Airstrip.Bank; _w!.Ways.Unworn(x, z, r); _w.Ways.Changed(x, z, r);
    }

    /// <summary>Its longest sound run and its state, worked out again: whenever a bit changed, and at no other time.</summary>
    private void StripCounted(int k)
    {
        ref var t = ref _strips[k]; var a = _d.Airstrip; StripRun(t, out var from, out var to); t.Longest = to - from;
        t.State = t.Longest >= a.Full - 0.5f ? StripState.Full : t.Longest >= a.Light - 0.5f ? StripState.Light : (StripHoles(t) & t.Laid | t.Bare) != 0 ? StripState.Broken : t.Levelled != 0 ? StripState.Laying : StripState.Levelling;
    }

    // ---- For the aircraft (craft, hangar, strike)

    /// <summary>A strip's longest sound run: every piece laid and whole, from metre from to metre to (both 0: none). The nearest to the home end of two as long. Any thread.</summary>
    private static void StripRun(in StripSlot t, out float from, out float to)
    {
        var sound = t.Laid & ~t.Broken; int best = 0, at = 0, run = 0; for (var p = 0; p < StripPieces; p++) { run = (sound >> p & 1) != 0 ? run + 1 : 0; if (run > best) { best = run; at = p + 1 - run; } } from = at * t.Piece; to = (at + best) * t.Piece;
    }

    /// <summary>The point of a strip's plane so many metres from its home end and so many to its right (looking from the home end); y metres above sea level. Any thread.</summary>
    private static void StripPlace(in StripSlot t, float metre, float aside, out float x, out float y, out float z)
    {
        float dx = t.ToX - t.X, dz = t.ToZ - t.Z; var l = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); dx /= l; dz /= l; x = t.X + dx * metre + dz * aside; z = t.Z + dz * metre - dx * aside; y = t.Height + (t.ToHeight - t.Height) * metre / l;
    }
    /// <summary>Where x, z lies on a strip: metres from its home end, and to its right. Any thread.</summary>
    private static void StripFrom(in StripSlot t, float x, float z, out float metre, out float aside, out float length)
    {
        float dx = t.ToX - t.X, dz = t.ToZ - t.Z; length = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); dx /= length; dz /= length; x -= t.X; z -= t.Z; metre = x * dx + z * dz; aside = x * dz - z * dx;
    }

    /// <summary>Who or what is on the plate of strip k between metres from and to: Bugs, else People, else Wreck, else Taken (an aircraft that stands there, not craft itself), else Fine. One that rolls
    /// is not looked at: the turns keep those apart. Asked only while a roll or a landing is due: it goes through all who are near.</summary>
    private StripSays PlateHolds(int k, int craft, float from, float to)
    {
        ref readonly var t = ref _strips[k]; if (t.Number == 0) return StripSays.NoStrip; var says = PlateStands(t, craft, from, to); var half = _g.Half; var wide = _d.Airstrip.Wide / 2; const float Step = 24; var reach = MathF.Sqrt(wide * wide + Step * Step / 4) + 1;
        for (var m = from + Step / 2; m < to + Step / 2; m += Step)
        {
            StripPlace(t, m, 0, out var x, out _, out var z); int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half), z0 = HashAxis(z - reach, half), z1 = HashAxis(z + reach, half);
            for (var cz = z0; cz <= z1; cz++) for (var cx = x0; cx <= x1;)
            {
                var a = Along(cz, ref cx, x1, out var b);
                for (var e = a; e < b; e++) { ref readonly var n = ref _hashAt[e]; if (n.Up || n.Inside) continue; StripFrom(t, n.X, n.Z, out var at, out var aside, out _); if (at < from || at > to || MathF.Abs(aside) > wide + n.R) continue; says = StripSays.People; if (n.Side == Side.Bugs) return StripSays.Bugs; }
            }
        }
        return says;
    }
    /// <summary>PlateHolds, for what doesn't walk: wrecks, and aircraft that stand.</summary>
    private StripSays PlateStands(in StripSlot t, int craft, float from, float to)
    {
        var wide = _d.Airstrip.Wide / 2; var list = _w!.Wrecks; if (_w.WreckCount > 0) for (var r = 0; r < list.Length; r++) if (list[r].Used && On(t, list[r].X, list[r].Z, MathF.Max(2, CarcassHalf(r)))) return StripSays.Wreck;
        for (var j = 0; j < _craft.Length; j++) { ref readonly var c = ref _craft[j]; if (c.Number != 0 && c.Number != craft && (c.Speed < 0.5f || c.Goes != CraftGoes.Nowhere /* v0310-hangar: or is on its way off it */) && !Aloft(c) && On(t, c.X, c.Z, CraftKindOf(c).Long / 2)) return StripSays.Taken; } return StripSays.Fine;
        bool On(in StripSlot t, float x, float z, float r) { StripFrom(t, x, z, out var at, out var aside, out _); return at > from - r && at < to + r && MathF.Abs(aside) < wide + r; }
    }

    /// <summary>Once a second: a wreck on the laid plate, or on either shoulder where an aircraft may have to stand clear of it (AsidePlace, BesidePlace), is marked to be cleared, so labourers take it off by themselves, as they mend a hole.
    /// A fallen building of ours only on the plate itself.</summary>
    private void StripWrecks(int k)
    {
        ref readonly var t = ref _strips[k]; if (t.Laid == 0 || _w!.WreckCount == 0) return; var list = _w.Wrecks; var wide = _d.Airstrip.Wide / 2; var most = 0f; foreach (var a in _d.Aircraft) most = MathF.Max(most, a.Long);
        for (var r = 0; r < list.Length; r++) { if (!list[r].Used || list[r].Doomed) continue; StripFrom(t, list[r].X, list[r].Z, out var at, out var aside, out var length); var half = MathF.Max(2, LiesHalf(r)); if (at > -half && at < length + half && MathF.Abs(aside) < wide + half + (list[r].Kind == WreckKind.Ruin ? 0 : most + 1)) list[r].Doomed = true; }
    }

    // ---- Crossing it, and the ways

    partial void StepStrips()
    {
        var red = 0; var now = _tick * Dt; var second = _tick % ISimView.TicksPerSecond == 17; var seen = second && BugsSeated;
        for (var k = 0; k < _strips.Length; k++)
        {
            ref var t = ref _strips[k]; if (t.Number == 0) continue; StripTurns(ref t, now); if (StripDue(t, now) || t.RedUntil > now) red |= 1 << k; if (second) StripWrecks(k); if (seen) StripSeenNow(k); if (_tick % 160 == 18 + k * 20) StripOpens(k); // each strip's ends every 8 s
        }
        _stripRed = red; if (seen) StripsGoneSeen();
    }
    /// <summary>The aircraft that has the strip begins its roll, or touches, within airstrip.lamp seconds. Any thread.</summary>
    private bool StripDue(in StripSlot t, float now) => t.Rolls != 0 && t.Until != 0 && t.DueAt - now <= _d.Airstrip.Lamp;
    /// <summary>A bit for each piece whose crossing lamp is red now. Any thread.</summary>
    private uint StripReds(in StripSlot t, float now)
    {
        var bits = 0u; if (StripDue(t, now)) bits |= Over(t, t.DueFrom, t.DueTo); if (t.RedUntil > now) bits |= Over(t, t.RedFrom, t.RedTo); return bits;
        static uint Over(in StripSlot t, float from, float to) { var piece = MathF.Max(1, t.Piece); var a = Math.Clamp((int)(from / piece + 1e-3f), 0, StripPieces - 1); var b = Math.Clamp((int)MathF.Ceiling(to / piece - 1e-3f) - 1, a, StripPieces - 1); return uint.MaxValue >> StripPieces - 1 - (b - a) << a; }
    }

    /// <summary>A person of ours at x, z going the way ux, uz waits at the edge of a strip whose lamps are red: he stands off the part an aircraft needs, and within ahead metres he would be on it.
    /// nose: how far before his middle he ends (a vehicle). Whoever is on it already goes on over. Any thread: reads only.</summary>
    private bool AtRedLamp(float x, float z, float ux, float uz, float nose, float ahead)
    {
        var wide = _d.Airstrip.Wide / 2; var now = _tick * Dt;
        for (var k = 0; k < _strips.Length; k++)
        {
            if ((_stripRed >> k & 1) == 0) continue; ref readonly var t = ref _strips[k]; if (t.Number == 0) continue; if (On(t, x, z) || On(t, x + ux * nose, z + uz * nose)) return false;
            for (var m = 1f; m < ahead + 2; m += 2) { var by = nose + MathF.Min(m, ahead); if (On(t, x + ux * by, z + uz * by)) return true; }
        }
        return false;
        bool On(in StripSlot t, float px, float pz) { StripFrom(t, px, pz, out var at, out var aside, out _); return MathF.Abs(aside) <= wide && (StripDue(t, now) && at >= t.DueFrom && at <= t.DueTo || t.RedUntil > now && at >= t.RedFrom && at <= t.RedTo); }
    }

    /// <summary>A man walking the way ux, uz waits at a red lamp. Not one under fire, nor the one the player drives. Any thread.</summary>
    private bool WaitsAtStrip(int i, in Body b, float ux, float uz)
    {
        if (b.Side != Side.Humans || b.InTrench || b.Press > (_d.SelfCare?.Crouch ?? 0.2f) || Steered(i) || (uint)b.Group < (uint)_squads.Length && _squads[b.Group].Near > 0) return false; return AtRedLamp(b.X, b.Z, ux, uz, 0, 1.5f);
    }

    /// <summary>x, z lies on levelled ground of a strip of ours, plate, shoulder, lane or hangar: no road is worn there, no rut pressed and no earth heaped. Any thread.</summary>
    internal bool OnStrip(float x, float z)
    {
        var half = _d.Airstrip.Level / 2; var lane = half + _d.Hangar.Lane; for (var k = 0; k < _strips.Length; k++)
        {
            ref readonly var t = ref _strips[k]; if (t.Levelled == 0 || t.Number == 0) continue; StripFrom(t, x, z, out var at, out var aside, out var length); var off = MathF.Abs(aside); if (at < 0 || at >= length) continue; if (off > lane) { if (off <= lane + _d.Hangar.Apron + _d.Hangar.Deep && (t.Right | t.Left) != 0) { LotsTouched(t.Number, x, z, 0, out var lots, out var others); if ((lots | others) != 0) return true; } continue; } /* v0310-hangar: aprons and floors too */
            if (((off <= half ? t.Levelled : aside > 0 ? t.Right : t.Left) >> Math.Clamp((int)(at / MathF.Max(1, t.Piece)), 0, StripPieces - 1) & 1) != 0) return true;
        }
        return false;
    }

    /// <summary>What an 8 m square on a strip costs the way maps more (airstrip.wayCost): people cross it, but nobody's way runs down it. Any thread.</summary>
    internal byte StripWayCost(float x, float z) => OnStrip(x, z) ? (byte)Math.Clamp(_d.Airstrip.WayCost, 0, 100) : (byte)0;

    // ---- Gone, and seen

    /// <summary>A strip is gone (taken down): its slot is free at once; its ground stays level, and people take the straight way over it again. The bugs remember what they saw (StripGone).</summary>
    partial void StripFell(Structure s, bool quiet)
    {
        var k = StripAt(s.Number); if (k < 0) return; var t = _strips[k]; StripGone(t); FreeStrip(k);
        for (var p = 0; p < StripPieces; p++) { if ((t.Levelled >> p & 1) != 0) StripWays(t, p, 0); if ((t.Right >> p & 1) != 0) StripWays(t, p, 1); if ((t.Left >> p & 1) != 0) StripWays(t, p, -1); }
    }

    partial void StripClears(KeptBy what, int at, int from) { if (what == KeptBy.Strip) { Array.Clear(_stripEarth, at * StripPieces, StripPieces); _stripStays[at] = 0; _stripRed &= ~(1 << at); PlanksMoved(at, 0); } }

    /// <summary>The bugs' eyes get what docs/ONLINE.md 16 says and no more: each piece as they last saw it (StripSeen), never its state, its work or who rolls.</summary>
    partial void StripsOut(Span<StripNow> into, ref int n)
    {
        var now = _tick * Dt;
        for (var k = 0; k < _strips.Length && n < into.Length; k++)
        {
            ref readonly var t = ref _strips[k]; if (t.Number == 0 || Find(t.Number) is not { } s || Unfound(s) && !ShowAllNow) continue; var yaw = MathF.Atan2(t.ToX - t.X, t.ToZ - t.Z);
            if (BugEyes) { if (StripAsSeen(t, ShowAllNow ? StripBits(t) : t.Seen, out var known)) into[n++] = known; continue; }
            into[n++] = new StripNow(t.Number, t.X, t.Z, t.ToX, t.ToZ, yaw, t.Height, t.ToHeight, t.Laid, t.Broken, t.Longest, t.State, t.Rolls != 0 ? t.Rolls : -1, t.KeepUp, t.Levelled, t.Stoned, t.Piece, (_stripRed >> k & 1) != 0,
                StripDone(s, t, 0), StripDone(s, t, 8), StripDone(s, t, 16), StripDone(s, t, 24), t.Right, t.Left, t.RightHoles, t.LeftHoles, now - t.SaysAt < 2 ? t.Says : StripSays.Fine, StripReds(t, now), StripHeld(s) /* v0310-hand */);
        }
        if (BugEyes && !ShowAllNow) for (var j = 0; j < _stripGone.Length && n < into.Length; j++) if (_stripGone[j].Number != 0 && StripAsSeen(_stripGone[j], _stripGone[j].Seen, out var gone)) into[n++] = gone;
    }

    /// <summary>How far eight pieces from first on are, a byte each (StripNow.Piece).</summary>
    private ulong StripDone(Structure s, in StripSlot t, int first)
    {
        if (s.Got is not { } got) return 0; var all = 0UL; var n = StretchCount(s);
        for (var p = first; p < first + 8 && p < n; p++)
        {
            if (((t.Laid & ~t.Broken) >> p & 1) != 0) { all |= 255UL << (p - first) * 8; continue; } var len = StretchLong(s, p); StripWork(s, p, out var level, out var stone); var g = got[p] / MathF.Max(0.1f, len);
            if ((StripHoles(t) >> p & 1) != 0) { all |= (ulong)(Math.Clamp(g, 0, 1) * 84) << (p - first) * 8; continue; } /* its mending, as a share of stage 0 */ var stage = (t.Stoned >> p & 1) != 0 ? 2 : (t.Levelled >> p & 1) != 0 ? 1 : 0;
            var done = stage switch { 0 => g / level, 1 => (g - level) / (stone - level), _ => (g - stone) / MathF.Max(1e-3f, 1 - stone) }; all |= (ulong)(stage * 85 + (int)(Math.Clamp(done, 0, 1) * 84)) << (p - first) * 8;
        }
        return all;
    }
}
