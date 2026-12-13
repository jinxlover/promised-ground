using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Effects;

// v0.3.10 (v0310-bugs-seen, issue 112): a Rocket bug's darts in flight, and the hot clinker our aircraft throw out. Picture only.
// - A dart steers, so it is no fall between two ends. The rules send it as a short leg, new each tick under the same Serial (docs/ONLINE.md 16.3). Here it is the list of places those legs began at, each
//   with its moment, and it is drawn between two of them. It never looks at or moves the falls' _lastSerial.
// - Missing from the list: it ends where its Blast is, at the Blast's moment, or where it was if there is none (out of sight, or over the edge).
// - It burns steam: its trail is white and thin, one ribbon through the same places, gone after look.rounds.dartTrailSeconds (FxSmokeTrails).
// - The dart and each piece of its trail show only where somebody of the viewer's side watched as it passed.
// Nothing is made per frame, tick or dart.
public sealed partial class RoundsPart
{
    private const ushort DartBurst = 29; // the Shot's and the Blast's What (the rules' SnufferDart)
    private const int MostDarts = 32, Spots = 128;

    /// <summary>One place it passed (map metres, seconds of battle), and whether it was watched there.</summary>
    private struct Spot { public double X, Z, At; public float Y; public bool Seen; }
    /// <summary>A dart as the picture keeps it. Serial 0: a free slot. VX..VZ: metres a second on its last leg. Ends: the moment it is gone, once it is (Gone). N of its Spots are filled, the newest at Last.</summary>
    private struct Flown { public int Serial, N, Last; public bool Here, Gone; public double Ends; public float VX, VY, VZ; }

    private readonly Flown[] _darts = new Flown[MostDarts]; private readonly Spot[] _spots = new Spot[MostDarts * Spots]; private FxSmokeTrails? _steam;

    private ref Spot SpotAt(int dart, int back) => ref _spots[dart * Spots + (_darts[dart].Last - back + Spots) % Spots];

    private void PutSpot(int dart, double x, float y, double z, double at, bool seen)
    {
        ref var d = ref _darts[dart]; d.Last = (d.Last + 1) % Spots; if (d.N < Spots) d.N++; _spots[dart * Spots + d.Last] = new Spot { X = x, Y = y, Z = z, At = at, Seen = seen };
    }

    private static bool WatchedHere(LiveContext c, double x, double z) => c.Sim is not IWar war || war.WatchedAt((float)x, (float)z);

    /// <summary>A dart's newest leg.</summary>
    private void DartLeg(LiveContext c, in RoundView r)
    {
        var at = -1; var free = -1; for (var k = 0; k < MostDarts; k++)
        {
            ref readonly var o = ref _darts[k]; if (o.Serial == r.Serial && !o.Gone) { at = k; break; }
            if (o.Serial == 0) { if (free < 0 || _darts[free].Serial != 0) free = k; } else if (o.Gone && (free < 0 || _darts[free].Serial != 0 && o.Ends < _darts[free].Ends)) free = k; // an empty one, else the one gone longest
        }
        var span = MathF.Max(1e-3f, r.Lands - r.Left); float vx = (float)(r.ToX - r.FromX) / span, vy = (r.ToY - r.FromY) / span, vz = (float)(r.ToZ - r.FromZ) / span;
        if (at < 0)
        {
            if (free < 0) { Lost++; return; } at = free; _darts[at] = new Flown { Serial = r.Serial };
            // It starts where its stalk let it go: the Shot of the same tick says where and when. Flying into view from afar, it has none, and starts where it is first seen.
            const double tick = 1.0 / ISimView.TicksPerSecond; double lx = r.FromX - vx * tick, ly = r.FromY - vy * tick, lz = r.FromZ - vz * tick, best = 8 * 8; var shot = false; double sx = 0, sz = 0, when = 0; var sy = 0f;
            foreach (ref readonly var h in c.Sim.Happenings)
            {
                if (h.Kind != HappeningKind.Shot || h.What != DartBurst) continue; var hy = c.Sim.Ground(h.X, h.Z) + h.Lift; double dx = h.X - lx, dy = hy - ly, dz = h.Z - lz; var off = dx * dx + dy * dy + dz * dz;
                if (off >= best) continue; best = off; shot = true; (sx, sy, sz, when) = (h.X, hy, h.Z, c.TickTime + h.At * tick);
            }
            if (shot && when < r.Left) PutSpot(at, sx, sy, sz, when, WatchedHere(c, sx, sz));
        }
        ref var d = ref _darts[at]; d.Here = true; d.VX = vx; d.VY = vy; d.VZ = vz; PutSpot(at, r.FromX, r.FromY, r.FromZ, r.Left, WatchedHere(c, r.FromX, r.FromZ));
    }

    /// <summary>After the tick's list was read: whichever dart wasn't in it has burst.</summary>
    private void DartsGone(LiveContext c)
    {
        for (var k = 0; k < MostDarts; k++)
        {
            ref var d = ref _darts[k]; if (d.Serial == 0 || d.Gone) continue; if (d.Here) { d.Here = false; continue; }
            var last = SpotAt(k, 0); var ends = Math.Max(last.At, c.TickTime + 0.5 / ISimView.TicksPerSecond); var on = (float)(ends - last.At); double x = last.X + d.VX * on, z = last.Z + d.VZ * on; var y = last.Y + d.VY * on;
            var most = 12f + 0.5f * on * new Vector3(d.VX, d.VY, d.VZ).Length(); var best = most * most; var found = false; double bx = 0, bz = 0, when = 0; var by = 0f; foreach (ref readonly var h in c.Sim.Happenings)
            {
                if (h.Kind != HappeningKind.Blast || h.What != DartBurst || h.Body < 0) continue; var hy = c.Sim.Ground(h.X, h.Z) + h.Lift; double dx = h.X - x, dy = hy - y, dz = h.Z - z; var off = (float)(dx * dx + dy * dy + dz * dz);
                if (off >= best) continue; best = off; found = true; (bx, by, bz) = (h.X, hy, h.Z); when = c.TickTime + h.At / ISimView.TicksPerSecond;
            }
            d.Gone = true; if (found) (x, y, z, ends) = (bx, by, bz, Math.Max(last.At, when)); else if (!last.Seen) { x = last.X; y = last.Y; z = last.Z; } d.Ends = ends; PutSpot(k, x, y, z, ends, WatchedHere(c, x, z));
        }
    }

    /// <summary>Where a dart was at a moment, its way then, and whether it was watched. False: not in the air then.</summary>
    private bool DartAt(int k, double now, out double x, out float y, out double z, out Vector3 way, out bool seen, out int from)
    {
        ref readonly var d = ref _darts[k]; x = z = 0; y = 0; way = default; seen = false; from = 0; if (d.N == 0 || d.Gone && now > d.Ends) return false;
        ref readonly var newest = ref SpotAt(k, 0); if (now >= newest.At) { var on = (float)Math.Min(0.25, now - newest.At); way = new Vector3(d.VX, d.VY, d.VZ); x = newest.X + way.X * on; y = newest.Y + way.Y * on; z = newest.Z + way.Z * on; seen = newest.Seen; return true; }
        for (from = 1; from < d.N; from++)
        {
            ref readonly var a = ref SpotAt(k, from); if (a.At > now) continue; ref readonly var b = ref SpotAt(k, from - 1); var t = (now - a.At) / Math.Max(1e-6, b.At - a.At);
            x = a.X + (b.X - a.X) * t; y = a.Y + (b.Y - a.Y) * (float)t; z = a.Z + (b.Z - a.Z) * t; way = new Vector3((float)(b.X - a.X), b.Y - a.Y, (float)(b.Z - a.Z)); if (way.LengthSquared() < 1e-6f) way = new Vector3(d.VX, d.VY, d.VZ); seen = a.Seen && b.Seen; return true;
        }
        return false;
    }

    private void DrawDarts(LiveContext c, double now, double before, BattleData.RoundsLook look)
    {
        if (_steam is not { } steam) return; steam.Begin(look.DartTrailPixels); var lasts = MathF.Max(0.1f, look.DartTrailSeconds); var wind = WindNow.Low; var colour = new Vector4(0.86f, 0.87f, 0.88f, Math.Clamp(look.DartTrailThick, 0, 1)); var size = new Vector4(MathF.Max(0.01f, look.DartTrailWidth), MathF.Max(0.01f, look.DartTrailWide), lasts, 0);
        for (var k = 0; k < MostDarts; k++)
        {
            ref var d = ref _darts[k]; if (d.Serial == 0) continue; if (d.Gone && now - d.Ends > lasts) { d = default; continue; }
            var up = DartAt(k, now, out var x, out var y, out var z, out var way, out var seen, out var from); if (up && seen)
            {
                var at = new Vector3((float)(x - c.OriginX), y, (float)(z - c.OriginZ)); if (!DartAt(k, before, out var ox, out var oy, out var oz, out var wayWas, out _, out _)) { (ox, oy, oz) = (x, y, z); wayWas = way; } var was = new Vector3((float)(ox - c.OriginX), oy, (float)(oz - c.OriginZ));
                var nose = _pass.Nose(FxRounds.DartModel); var turn = Turn(way, 0); var turnWas = Turn(wayWas, 0); _pass.Add(FxRounds.DartModel, at - Vector3.Transform(new Vector3(0, 0, nose), turn), turn, was - Vector3.Transform(new Vector3(0, 0, nose), turnWas), turnWas, Vector4.Zero, Vector4.Zero);
            }
            // The ribbon: from where it is now (or ended) back through the places it passed, each carried off by the wind since.
            var tail = up ? _pass.Length(FxRounds.DartModel) / MathF.Max(1, way.Length()) : 0; var first = up ? from : 0; if (!up && now < SpotAt(k, 0).At) continue; var next = up ? Hung(c, x - way.X * tail, y - way.Y * tail, z - way.Z * tail, 0, wind) : Steamed(c, k, 0, now, wind); var nextSeen = up ? seen : SpotAt(k, 0).Seen; var ahead = next;
            for (var b = up ? first : 1; b < d.N; b++)
            {
                ref readonly var s = ref SpotAt(k, b); var old = (float)(now - s.At); if (old < 0) continue; var here = Steamed(c, k, b, now, wind); var behind = b + 1 < d.N ? Steamed(c, k, b + 1, now, wind) : here;
                if (s.Seen && nextSeen) steam.Add(ahead, next, here, behind, colour, size); ahead = next; next = here; nextSeen = s.Seen; if (old > lasts) break;
            }
        }
    }
    private Vector4 Steamed(LiveContext c, int k, int back, double now, Vector3 wind) { ref readonly var s = ref SpotAt(k, back); return Hung(c, s.X, s.Y, s.Z, (float)Math.Max(0, now - s.At), wind); }
    private static Vector4 Hung(LiveContext c, double x, double y, double z, float age, Vector3 wind) => new((float)(x - c.OriginX) + wind.X * age, (float)y + 0.15f * age, (float)(z - c.OriginZ) + wind.Z * age, age);

    /// <summary>A box of hot clinker falling: a handful of glowing lumps that part as they fall, each with the streak of its own light (v0310-picture: and its own model, tumbling).</summary>
    private void DrawClinker(in Kept k, Vector3 from, Vector3 to, float flight, float t, float tBefore, BattleData.RoundsLook look)
    {
        var light = new Vector4(Colour(look.ClinkerColour, new Vector3(1.0f, 0.30f, 0.07f)), look.ClinkerGlow); var lumps = Math.Clamp(look.ClinkerLumps, 1, 16);
        for (var j = 0; j < lumps; j++) { var turn = k.Seed + j * 2.3999632f; var off = look.ClinkerSpread * MathF.Sqrt((j + 0.5f) / lumps); var end = to + new Vector3(MathF.Cos(turn) * off, 0, MathF.Sin(turn) * off); _trails.Add(from, end, flight, t - 0.02f * j, light); Lump(from, end, flight, t - 0.02f * j, tBefore - 0.02f * j, turn, light); }
    }
}
