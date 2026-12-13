using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-hand, issue 90): F12, "Airstrip here": a whole airfield at once, for a quick look: the strip laid from the place that was clicked, two hangars beside it, and two Sparrows, a Billygoat and a Lifter Mach 1 ready in
// their bays, with the research they and their loads need. Everything comes to be by the rules' own ways (StripDraw, the hangar's own places, RaiseCraft, GiveBay, the hangar's work), so nothing here is an airfield of another
// kind; only nothing is paid and nobody waits. The strip still needs ground that will do and its home end in our influence. Between steps, one thread, offline only (Do).
public sealed partial class BattleSim
{
    private static readonly CraftKind[] AirfieldHas = [CraftKind.Sparrow, CraftKind.Sparrow, CraftKind.Billygoat, CraftKind.LifterMach1];

    private string AirfieldCheat(float x, float z)
    {
        if (_w is not { } w) return "Only in a war"; if (StripKind < 0 || Array.FindIndex(_d.Buildings, IsHangar) is not (var row and >= 0)) return "Nothing like that";
        Knows(_d.Buildings[StripKind].Needs); Knows(_d.Buildings[row].Needs); foreach (var m in _d.Makes) if (m.Made == Made.Craft) foreach (var need in m.Needs ?? []) Knows(need); foreach (var l in _d.CraftLoads) Knows(l.Needs);
        // the first way round from there that will do, away from the ship first; a full strip before a short one; with room for both hangars before without
        Span<float> earth = stackalloc float[StripPieces]; var away = MathF.Atan2(x - w.Ship.X, z - w.Ship.Z); Told best = default; var places = -1; var why = "";
        foreach (var length in (ReadOnlySpan<float>)[_d.Airstrip.Full, _d.Airstrip.Light])
        {
            for (var n = 0; n < 24 && places < 2; n++)
            {
                var yaw = away + (n + 1) / 2 * (MathF.Tau / 24) * (n % 2 == 0 ? 1 : -1); var o = new Told(OrderKind.StripDraw, -1, x, z, x + MathF.Sin(yaw) * length, z + MathF.Cos(yaw) * length, What: -1); var g = StripLook(o, earth, sides: true, out _);
                if (!g.Can) { if (why == "") why = g.Why; if (g.Outside) return "Put it nearer the base: " + g.Why; continue; } var room = Math.Min(2, BitOperations.PopCount(g.Right) + BitOperations.PopCount(g.Left)); if (room > places) { places = room; best = o; }
            }
            if (places >= 0) break;
        }
        if (places < 0) return "No airstrip fits here: " + why; _lastPlaced = -1; StripDrawOrder(best); var number = _lastPlaced; _lastPlaced = -1; var k = number < 0 ? -1 : StripAt(number); if (k < 0) return "No airstrip fits here"; StripWhole(number);
        var hangars = 0; var planes = 0; for (var n = 0; n < StripPieces && hangars < 2; n++) for (var side = 1; side >= -1 && hangars < 2; side -= 2)
        {
            if (n * _strips[k].Piece >= _strips[k].Longest || HangarWhy(k, n, side, out _, out _) != "") continue; HangarSpot(k, n, side, out var hx, out var hz, out var yaw); var o = new Told(OrderKind.Build, -1, hx, hz, hx + MathF.Sin(yaw) * 10, hz + MathF.Cos(yaw) * 10, What: row); var g = CanHangar(o, _d.Buildings[row]); if (!g.Can) continue;
            if (Place(row, g.SnapX, g.SnapZ, g.SnapYaw, 0) is not { } s) break; HangarPlaced(s, g); Finish(s); if (HangarAt(s.Number) is not (var h and >= 0)) continue; s.Why = ""; foreach (var good in HangarGoods) s.Has[(int)good] = Math.Max(s.Has[(int)good], HangarRoom(good));
            for (var b = 0; b < 2; b++) if (PlaneIn(h, b, AirfieldHas[hangars * 2 + b], s)) planes++; hangars++;
        }
        return $"Airstrip of {Dist(_strips[k].X, _strips[k].Z, _strips[k].ToX, _strips[k].ToZ):0} m, {hangars} hangars, {planes} aircraft";

        void Knows(string? research) { if (research is { Length: > 0 } && MakeNamed(research) is var m and >= 0 && _d.Makes[m].Made == Made.Research) w.Known.Add(research); }
    }

    /// <summary>An aircraft stands ready in bay b of hangar h: coaled, its clinker in its boxes, its guns filled, and what the ground crew would hang hung. What that takes is filled up again in the store.</summary>
    private bool PlaneIn(int h, int b, CraftKind kind, Structure s)
    {
        if (FreeBay(h) < 0 || _bays[h * 2 + b].Craft != 0) return false; ref readonly var g = ref _hangars[h]; var p = BayPoint(g, b, ParkAt(kind)); var k = RaiseCraft(kind, p.X, p.Y, g.Yaw, strip: g.Strip); if (k < 0) return false; GiveBay(k, h, b); ref var y = ref _bays[h * 2 + b]; ref var c = ref _craft[k];
        for (var n = 0; n < 64 && NextJob(k, y, s, out var hangs, out _) is var job && job != BayJob.None; n++) { y.Job = job; y.Hangs = hangs; if (job == BayJob.Mend) { c.Hp = CraftKindOf(c).Health; c.EnginesOut = 0; } else JobDone(ref y, ref c, s); y.Job = BayJob.None; } y.State = BayState.Ready; return true;
    }
}
