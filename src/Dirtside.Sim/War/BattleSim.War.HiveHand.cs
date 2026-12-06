using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive plays fair (Build 3, item 4; docs B-ai-fair.md). It sits in a Seat: every order it decides waits hive.delay seconds (Recruit 10, Easy 5, Normal 2.5, Hard 0.7, Expert 0)
// and passes the hand limit (hive.orders in any hive.ordersPer seconds, the same at every level). Decisions that give no order (raise a nest, mend, found) wait the same delay
// through the seat's clocks. Reflexes (a bug striking what is beside it, wild nests) never wait. It sees what its bodies see, within hive.eyes. One thread.
// Build 4 adds two senses (BattleSim.War.HiveDig.cs): a tunnel's head feels footsteps within tunnel.feel (40 m), and a working thump post is heard within tunnel.heard (1500 m).
public sealed partial class BattleSim
{
    /// <summary>The seat's clocks: raising a nest at place k, mending place k, founding place k.</summary>
    private const int RaiseClock = 0, MendClock = 64, FoundClock = 128;

    /// <summary>The Hive decides an order for one nest. It lands hive.delay seconds from now (at once on Expert), when the hand allows.</summary>
    private void Decide(Household h, in Told o)
    {
        var seat = _hive.Seat; SeatFromData(seat); if (!seat.Decide(h.I, o, _tick)) return; if (seat.Delay <= 0) FlushHand();
    }

    private void SeatFromData(Seat seat) { var hd = _d.Hive; seat.Delay = hd.Delay; seat.Hand = hd.Orders; seat.Per = hd.OrdersPer; }

    /// <summary>Every tick: the orders that are due land, as many as the hand allows. Each is checked again: the nest still lives, is still the Hive's, and hasn't gone wild. F12 (the player commands the bugs) forgets them all.</summary>
    private void FlushHand()
    {
        var seat = _hive.Seat; if (seat.Count == 0) return; if (On(CheatKind.CommandBugs)) { seat.Clear(); return; } SeatFromData(seat);
        while (seat.Next(_tick, out var p))
        {
            if ((uint)p.Group >= (uint)_houses.Length) continue; var h = _houses[p.Group]; if (h.Used == 0 || h.Able == 0 || Wild(h) || _hive.PlaceOf.Length <= h.I || _hive.PlaceOf[h.I] < 0) continue; GiveHouse(h, p.Order);
        }
    }

    /// <summary>A decision that gives no order: true once its condition has held for hive.delay seconds.</summary>
    private bool Noticed(int clock, bool holds) { var seat = _hive.Seat; SeatFromData(seat); return seat.Noticed(clock, holds, _tick); }

    // ---- Its eyes: hive.eyes metres from its nests, the same as our sight of bugs (sight.bugs). Nests, not bodies, so it stays cheap: each nest's centre and how far its bodies spread.

    [Save.Made("worked out every two seconds")] private float[] _eyeR = [];

    /// <summary>Every two seconds: how far each nest of the Hive spreads round its centre (0: no eyes: empty, wild, or not the Hive's).</summary>
    private void NestSpread()
    {
        if (_eyeR.Length != _houses.Length) _eyeR = new float[_houses.Length]; var m = _hive;
        foreach (var h in _houses)
        {
            var r = 0f; if (h.Used > 0 && h.Able > 0 && !m.Wild[h.I] && m.PlaceOf[h.I] >= 0) { r = 1; for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able) continue; var d = (b.X - h.X) * (b.X - h.X) + (b.Z - h.Z) * (b.Z - h.Z); if (d > r * r) r = MathF.Sqrt(d); } }
            _eyeR[h.I] = r;
        }
    }

    /// <summary>Whether some nest of the Hive sees this place: within hive.eyes of the edge of its spread (plus so much more: the size of what is seen).</summary>
    private bool HiveSees(float x, float z, float more = 0)
    {
        var eyes = _d.Hive.Eyes + more; for (var k = 0; k < _eyeR.Length; k++) { if (_eyeR[k] <= 0) continue; var h = _houses[k]; float dx = h.X - x, dz = h.Z - z, r = eyes + _eyeR[k]; if (dx * dx + dz * dz < r * r) return true; } return false;
    }

    /// <summary>Every two seconds: ore fields its nests have been near become known to it (the same reach as ours, planet.fields.finds).</summary>
    private void HiveFinds()
    {
        var reach = _d.Planet.Fields.Finds; var ps = _w!.Planet.Patches; foreach (var h in _houses)
        {
            if (h.I >= _eyeR.Length || _eyeR[h.I] <= 0) continue; foreach (var p in ps) { if (p.FoundBugs) continue; float dx = p.X - h.X, dz = p.Z - h.Z, r = reach + p.Radius + _eyeR[h.I]; if (dx * dx + dz * dz <= r * r) { p.FoundBugs = true; _hive.News++; Think($"Found a field of {NameOf(p.Good).ToLowerInvariant()}", p.X, p.Z); } }
        }
    }

    /// <summary>Something of ours the Hive knows stands within so far (what it has seen, not where things truly are).</summary>
    private bool NearKnown(float x, float z, float far) { foreach (var k in _hive.Buildings) if (!k.Gone && (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < far * far) return true; return false; }
}
