namespace Dirtside.Sim.Battle;

// v0.1.2 (bugs W1, B3 3; the owner: "The Hive knows only what it has vision on. No cheating."). What the Hive's bodies see is stamped with who holds it:
// - a body inside a circle (the Hive's 2 km, a colony's psy tower) hands it to that place at once: place 0 is the Hive itself, so that goes straight into the Hive's own copy;
// - a body of the attack under way hands it to the party (HiveMind.Party): its Psybugs carry the plan, and what the party sees;
// - any other body out of every circle carries it itself (-2 - its nest) until it walks into a circle, or one of its Psybugs runs with it to the Hive.
// Between circles nothing passes but a Psybug on foot (BattleSim.War.HiveMail.cs). Every planner reads through the helpers here, by who reads:
// TheHive: the Hive's copy; a colony (k >= 1): what that colony holds; a party or a nest in the field (a stamp below -1): the Hive's copy and what it carries.
// One thread (the war's step). Nothing here allocates while the war runs.
public sealed partial class BattleSim
{
    /// <summary>Who reads: the Hive's own copy only.</summary>
    private const int TheHive = int.MinValue;
    /// <summary>The stamp a nest in the field carries what it saw under.</summary>
    private static int Carried(int nest) => -2 - nest;
    private static int NestOfStamp(int by) => by <= -2 && by != HiveMind.Party ? -2 - by : -1;

    /// <summary>The circle a place lies in: 0 within the Hive's link, a colony within its standing psy tower's reach; -1 none.</summary>
    private int CircleAt(float x, float z)
    {
        var w = _w!; var m = _hive; if (!w.Hive.Ruin) { float dx = x - w.Hive.X, dz = z - w.Hive.Z, l = _d.Hive.Link; if (dx * dx + dz * dz < l * l) return 0; }
        for (var k = 1; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing || p.Tower is not { } t || !t.Stands) continue; var r = KindOf(t).Reach; float dx = x - t.X, dz = z - t.Z; if (dx * dx + dz * dz < r * r) return k;
        }
        return -1;
    }

    /// <summary>Who holds what this nest sees: the circle it stands in, else the attack's party, else the nest itself.</summary>
    private int StampOf(Household h)
    {
        var c = CircleAt(h.X, h.Z); if (c >= 0) return c; if (_hive.Now is { } a && a.Nests.Contains(h.I)) return HiveMind.Party; return Carried(h.I);
    }

    /// <summary>A stamp gets news (counted, so a messenger runs when there is something to tell).</summary>
    private void NewsFor(int by)
    {
        var m = _hive; if (by == 0) { m.News++; return; } if (by > 0 && by < m.Places.Count) { m.Places[by].News++; return; } if (by == HiveMind.Party) { m.PartyNews++; return; } var n = NestOfStamp(by); if ((uint)n < (uint)m.NestNews.Length) { m.NestNews[n]++; m.Holding[n] = true; }
    }

    /// <summary>Somebody of ours seen there (or felt: a sting, a shot from there), by one who holds it as <paramref name="by"/>.</summary>
    private void Spotted(float x, float z, int men, bool wheels, int by)
    {
        var m = _hive; var e = m.Saw; if (e.At.Length == 0) return; var s = _w!.Squares.At(x, z); var fresh = e.At[s] == 0 || _tick - e.At[s] > Fresh || e.By[s] != by;
        var gap = e.At[s] == 0 ? int.MaxValue : _tick - e.At[s]; // v0.3.3 (v033-pit): how long the square went unseen, by anyone, before this sighting
        if (e.At[s] != _tick || e.By[s] != by) { e.At[s] = _tick; e.Men[s] = 0; e.Wheels[s] = false; e.X[s] = x; e.Z[s] = z; e.By[s] = by; } e.Men[s] = (ushort)Math.Min(60000, e.Men[s] + men); e.Wheels[s] |= wheels;
        // v0.3.3 (v033-pit): a separate time we were seen there (a used way, for its Lychs): only after Fresh unseen, whoever saw it; a gap longer than lych.seenWithin starts the count again.
        if (gap > Fresh && s < e.Uses.Length) e.Uses[s] = gap > LyTicks(Ly.SeenWithin) ? (ushort)1 : (ushort)Math.Min(65535, e.Uses[s] + 1);
        if (fresh) NewsFor(by); if (by == 0) ToMind(s);
    }

    /// <summary>A square of the stamped sightings goes into the Hive's own copy (if newer).</summary>
    private void ToMind(int s)
    {
        var e = _hive.Saw; var h = _hive.Mind; if (e.At[s] < h.At[s]) return; if (e.At[s] != h.At[s] && (h.At[s] == 0 || e.At[s] - h.At[s] > Fresh) && e.Men[s] > 0) _hive.News++;
        h.At[s] = e.At[s]; h.Men[s] = e.Men[s]; h.Wheels[s] = e.Wheels[s]; h.X[s] = e.X[s]; h.Z[s] = e.Z[s]; if (s < e.Uses.Length && s < h.Uses.Length) h.Uses[s] = e.Uses[s]; // v0.3.3 (v033-pit): the separate sightings reach the Hive with the rest (newer: a count started again too)
    }

    /// <summary>A building of ours seen (standing or fallen), by one who holds it as <paramref name="by"/>.</summary>
    private void Know(Structure s, int by)
    {
        var list = _hive.Saw.Buildings; for (var k = 0; k < list.Count; k++)
        {
            if (list[k].Number != s.Number) continue; if (list[k].Gone != s.Ruin || list[k].By != by) NewsFor(by); list[k] = list[k] with { Tick = _tick, Gone = s.Ruin, By = by }; if (by == 0) BuildingToMind(list[k]); return;
        }
        if (!s.Ruin && list.Count < 1024) { NewsFor(by); var k = new HiveKnows { Number = s.Number, Kind = s.Kind, X = s.X, Z = s.Z, Tick = _tick, By = by }; list.Add(k); if (by == 0) BuildingToMind(k); }
    }

    /// <summary>A building it knows goes into the Hive's own copy (if newer).</summary>
    private void BuildingToMind(in HiveKnows k)
    {
        var list = _hive.Mind.Buildings; for (var j = 0; j < list.Count; j++) { if (list[j].Number != k.Number) continue; if (list[j].Tick > k.Tick) return; if (list[j].Gone != k.Gone) _hive.News++; list[j] = k with { By = 0 }; return; }
        if (!k.Gone && list.Count < 1024) { _hive.News++; list.Add(k with { By = 0 }); }
    }

    /// <summary>What one holder holds, seen no later than <paramref name="upTo"/>, reaches the Hive's own copy (a messenger came, or the holder walked into the Hive's circle).</summary>
    private void Deliver(int by, int upTo)
    {
        var e = _hive.Saw; for (var s = 0; s < e.At.Length; s++) if (e.By[s] == by && e.At[s] > 0 && e.At[s] <= upTo) ToMind(s);
        foreach (var k in e.Buildings) if (k.By == by && k.Tick <= upTo) BuildingToMind(k);
    }

    /// <summary>What one holder holds is handed to another (a nest in the field walked into a circle; a party ends). Handed to place 0, it is in the Hive's copy at once.</summary>
    private void Restamp(int from, int to)
    {
        var e = _hive.Saw; for (var s = 0; s < e.At.Length; s++) if (e.By[s] == from) { e.By[s] = to; if (to == 0) ToMind(s); }
        var list = e.Buildings; for (var k = 0; k < list.Count; k++) if (list[k].By == from) { list[k] = list[k] with { By = to }; if (to == 0) BuildingToMind(list[k]); }
    }

    // ---- Reading. Every planner goes through these, by who reads.

    /// <summary>One square as one reader knows it: the Hive's copy (for TheHive and anybody in the field), what a colony or a carrier holds; the newer of the two. False: nothing.</summary>
    private bool SquareFor(int who, int s, out int at, out int men, out float x, out float z, out bool wheels)
    {
        var m = _hive; at = men = 0; x = z = 0; wheels = false; var mind = who == TheHive || who == 0 || who < -1; var own = who != TheHive && who != 0;
        if (mind && m.Mind.At[s] > 0) { at = m.Mind.At[s]; men = m.Mind.Men[s]; x = m.Mind.X[s]; z = m.Mind.Z[s]; wheels = m.Mind.Wheels[s]; }
        if (own && m.Saw.By[s] == who && m.Saw.At[s] > at) { at = m.Saw.At[s]; men = m.Saw.Men[s]; x = m.Saw.X[s]; z = m.Saw.Z[s]; wheels = m.Saw.Wheels[s]; }
        return at > 0;
    }

    /// <summary>Whether a reader holds this building as known (the Hive's copy for the Hive and anybody in the field; its own stamps for a colony or a carrier).</summary>
    private static bool Holds(int who, in HiveKnows k, bool mind) => mind ? who == TheHive || who == 0 || who < -1 : who != TheHive && who != 0 && k.By == who;

    /// <summary>Men a reader has seen lately within so far of a place, and where the nearest of them were.</summary>
    private int MenNear(int who, float x, float z, float far, int since, out float nx, out float nz)
    {
        var q = _w!.Squares; var men = 0; var nd = float.MaxValue; nx = x; nz = z; if (_hive.Mind.At.Length == 0) return 0; var r = (int)MathF.Ceiling(far / Squares.Size); int cx = Math.Clamp((int)((x + _g.Half) / Squares.Size), 0, q.Side - 1), cz = Math.Clamp((int)((z + _g.Half) / Squares.Size), 0, q.Side - 1);
        for (var j = Math.Max(0, cz - r); j <= Math.Min(q.Side - 1, cz + r); j++) for (var i = Math.Max(0, cx - r); i <= Math.Min(q.Side - 1, cx + r); i++)
        {
            if (!SquareFor(who, j * q.Side + i, out var at, out var n, out var sx, out var sz, out _) || _tick - at > since || n == 0) continue; float dx = sx - x, dz = sz - z, d = dx * dx + dz * dz; if (d > far * far) continue; men += n; if (d < nd) { nd = d; nx = sx; nz = sz; }
        }
        return men;
    }

    /// <summary>Something of ours a reader knows stands within so far (what it has seen, never where things truly are).</summary>
    private bool NearKnown(int who, float x, float z, float far)
    {
        foreach (var k in _hive.Mind.Buildings) if (!k.Gone && Holds(who, k, true) && (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < far * far) return true;
        foreach (var k in _hive.Saw.Buildings) if (!k.Gone && Holds(who, k, false) && (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < far * far) return true; return false;
    }

    /// <summary>The Hive's own copy: something of ours it knows stands within so far.</summary>
    private bool NearKnown(float x, float z, float far) => NearKnown(TheHive, x, z, far);

    /// <summary>Metres to the nearest of ours a reader knows of (buildings, men seen lately), and where that is. float.MaxValue: it knows of nothing.</summary>
    private float NearestKnown(int who, float x, float z, out float kx, out float kz)
    {
        kx = x; kz = z; var bd = float.MaxValue;
        foreach (var k in _hive.Mind.Buildings) { if (k.Gone || !Holds(who, k, true)) continue; var d = (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z); if (d < bd) { bd = d; kx = k.X; kz = k.Z; } }
        foreach (var k in _hive.Saw.Buildings) { if (k.Gone || !Holds(who, k, false)) continue; var d = (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z); if (d < bd) { bd = d; kx = k.X; kz = k.Z; } }
        var n = _hive.Mind.At.Length; for (var s = 0; s < n; s++) { if (!SquareFor(who, s, out var at, out var men, out var sx, out var sz, out _) || _tick - at > Stale || men == 0) continue; var d = (sx - x) * (sx - x) + (sz - z) * (sz - z); if (d < bd) { bd = d; kx = sx; kz = sz; } }
        return bd == float.MaxValue ? float.MaxValue : MathF.Sqrt(bd);
    }

    /// <summary>Whether a colony (or any reader) knows of anything of ours at all, seen within so long.</summary>
    private bool KnowsAny(int who, int since)
    {
        foreach (var k in _hive.Saw.Buildings) if (!k.Gone && Holds(who, k, false) && _tick - k.Tick <= since) return true;
        if (who == TheHive || who == 0 || who < -1) foreach (var k in _hive.Mind.Buildings) if (!k.Gone && _tick - k.Tick <= since) return true;
        var n = _hive.Mind.At.Length; for (var s = 0; s < n; s++) if (SquareFor(who, s, out var at, out var men, out _, out _, out _) && men > 0 && _tick - at <= since) return true; return false;
    }

    /// <summary>The reader a nest plans by: its place's (the Hive's copy at the Hive's own place, a colony's own), the party's in the attack, or what it carries in the field.</summary>
    private int ReaderOf(Household h)
    {
        var m = _hive; if (m.Now is { } a && a.Nests.Contains(h.I)) return HiveMind.Party; var k = (uint)h.I < (uint)m.PlaceOf.Length ? m.PlaceOf[h.I] : -1; if (k <= 0) return TheHive;
        return m.Doing[h.I] is HiveMind.Home or HiveMind.Defending ? k : Carried(h.I);
    }

    /// <summary>Squares the Hive's own copy holds men in now (for tools and tests).</summary>
    internal int MindSquares() { var n = 0; foreach (var x in _hive.Mind.Men) if (x > 0) n++; return n; }
    /// <summary>Buildings of ours in the Hive's own copy, standing (for tools and tests).</summary>
    internal int MindBuildings() { var n = 0; foreach (var k in _hive.Mind.Buildings) if (!k.Gone) n++; return n; }

    /// <summary>Every two seconds: nests in the field that hold what they saw and have come into a circle hand it over (to the Hive at once inside its own; the attack's party keeps its own).</summary>
    private void HandOver()
    {
        var m = _hive; if (m.Holding.Length != _houses.Length) return;
        foreach (var h in _houses)
        {
            var i = h.I; if (!m.Holding[i] || h.Used == 0 || h.Able == 0) continue; var c = CircleAt(h.X, h.Z); if (c < 0) continue;
            m.Holding[i] = false; Restamp(Carried(i), c); m.HandedTo[i] = c; m.HandedAt[i] = _tick; if (c == 0) m.NestDelivered[i] = _tick; else m.Places[c].News += Math.Max(1, m.NestNews[i]); m.NestNews[i] = 0;
        }
    }

    /// <summary>Whether a nest carries anything it saw.</summary>
    private bool Carries(int nest) { var by = Carried(nest); var e = _hive.Saw; foreach (var k in e.Buildings) if (k.By == by) return true; for (var s = 0; s < e.By.Length; s++) if (e.By[s] == by) return true; return false; }
}
