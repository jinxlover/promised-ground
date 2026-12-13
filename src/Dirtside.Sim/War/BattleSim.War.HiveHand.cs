using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive plays fair (Build 3, item 4; docs B-ai-fair.md). It sits in a Seat: every order it decides waits hive.delay seconds (Recruit 10, Easy 5, Normal 2.5, Hard 0.7, Expert 0)
// and passes the hand limit (hive.orders in any hive.ordersPer seconds, the same at every level). Decisions that give no order (raise a nest, mend, found) wait the same delay
// through the seat's clocks. Reflexes (a bug striking what is beside it, wild nests) never wait. It sees what its bodies see, within hive.eyes. One thread.
// Build 4 adds two senses (BattleSim.War.HiveDig.cs): a tunnel's head feels footsteps within tunnel.feel (40 m), and a working thump post is heard within tunnel.heard (1500 m).
public sealed partial class BattleSim
{
    /// <summary>The seat's clocks: raising a nest at place k, mending place k, founding place k. v0.1.2 (bugs W1, B9 critic 4): a block of hive.json places each, so they never meet.</summary>
    private int RaiseClock => 0; private int MendClock => PlacesMost; private int FoundClock => 2 * PlacesMost;
    /// <summary>v0.3.3 (contract): GrowClock (one clock: the computer Hive putting down its next work, v033-ages); FlightClock + k (raising a flight at place k, v033-bomber). The seat has
    /// 5 x places clocks (SizeMind); an old save's 3 x places: Noticed answers "holds" for a clock past the end (Seat.Noticed), so a loaded war decides those at once.</summary>
    private int GrowClock => 3 * PlacesMost; private int FlightClock => 4 * PlacesMost;
    /// <summary>v0.3.4 (contract; v034-hive): one clock each, in GrowClock's free block (PlacesMost is at least 8): the computer Hive growing a housing warren, a Cistern, a Listening floor.</summary>
    private int HousingClock => 3 * PlacesMost + 1; private int CisternClock => 3 * PlacesMost + 2; private int FeelerClock => 3 * PlacesMost + 3;

    /// <summary>The Hive decides an order for one nest. It lands hive.delay seconds from now (at once on Expert), when the hand allows. v0.1.2 (bugs W1): out of the Hive's own circle it then waits
    /// in the mailbox of the nest's place until a Psybug brings it (BattleSim.War.HiveMail.cs).</summary>
    private void Decide(Household h, in Told o) => DecideAs(h, o, false);

    /// <summary>v0.1.2 (bugs W1): an order decided where the nest is: by itself (a sting, its link cut, going home), by its colony for its own nests, or by its party's Psybugs. It passes the seat
    /// like every order, but needs no messenger.</summary>
    private void DecideHere(Household h, in Told o) => DecideAs(h, o, true);

    private void DecideAs(Household h, in Told o, bool here)
    {
        var seat = _hive.Seat; SeatFromData(seat); if (!seat.Decide(h.I, o, _tick, here)) return; if (seat.Delay <= 0) FlushHand();
    }

    private void SeatFromData(Seat seat) { var hd = _d.Hive; seat.Delay = hd.Delay; seat.Hand = hd.Orders; seat.Per = hd.OrdersPer; }

    /// <summary>Every tick: the orders that are due land, as many as the hand allows. Each is checked again: the nest still lives, is still the Hive's, and hasn't gone wild. F12 (the player commands the bugs) forgets them all.</summary>
    private void FlushHand()
    {
        var seat = _hive.Seat; if (seat.Count == 0) return; if (On(CheatKind.CommandBugs) && !PersonBugs) { seat.Clear(); return; } SeatFromData(seat); // v0.2.1: in a war played as the bugs the swarm's own reflexes still land, each straight (no messenger)
        while (seat.Next(_tick, out var p))
        {
            if ((uint)p.Group >= (uint)_houses.Length) continue; var h = _houses[p.Group]; if (h.Used == 0 || h.Able == 0 && !Hides(h.I) /* v0.3.10 (v0310-minds) */ || Wild(h) || _hive.PlaceOf.Length <= h.I || _hive.PlaceOf[h.I] < 0) continue;
            if (!PersonBugs && !p.Here && _hive.Mail.Length > 0 && NeedsMail(h)) { Post(h, p.Order); continue; } if (!PersonBugs) DropMail(h.I, false); /* v0.3.10: what was sent it before this is out of date: it would undo this order minutes later */ GiveNest(h, p.Order); // v0.1.2 (bugs W1): out of its circle the Hive's order waits for a Psybug
        }
    }

    /// <summary>A decision that gives no order: true once its condition has held for hive.delay seconds.</summary>
    private bool Noticed(int clock, bool holds) { var seat = _hive.Seat; SeatFromData(seat); return seat.Noticed(clock, holds, _tick); }

    // ---- Its eyes: hive.eyes metres from its nests, the same as our sight of bugs (sight.bugs). Nests, not bodies, so it stays cheap: each nest's centre and how far its bodies spread.

    [Save.Made("worked out every two seconds")] private float[] _eyeR = [];
    /// <summary>v0.1.2 (defences W3): by nest, whether it has a ranged bug (Glue, Flame) among its eyes now (worked out with the spread).</summary>
    [Save.Made("worked out every two seconds")] private bool[] _eyeRanged = [];

    /// <summary>Every two seconds: how far each nest of the Hive spreads round its centre (0: no eyes: empty, wild, or not the Hive's).</summary>
    private void NestSpread()
    {
        if (_eyeR.Length != _houses.Length) { _eyeR = new float[_houses.Length]; _eyeRanged = new bool[_houses.Length]; } var m = _hive;
        foreach (var h in _houses)
        {
            var r = 0f; var ranged = false; if (h.Used > 0 && h.Able > 0 && !m.Wild[h.I] && m.PlaceOf[h.I] >= 0) { r = 1; for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able || Errand(i) is ErrandRun or ErrandDig or ErrandJoin or ErrandRegroup) continue; /* v0.1.2: a messenger or a Tunnel bug away is not the nest's eyes (v0.2.1: nor a Psybug walking to join it; v0.3.1: nor a bug of a weak household running in) */ ranged |= b.Role is Role.Censer or Role.Taper; var d = (b.X - h.X) * (b.X - h.X) + (b.Z - h.Z) * (b.Z - h.Z); if (d > r * r) r = MathF.Sqrt(d); } }
            _eyeR[h.I] = r; _eyeRanged[h.I] = ranged;
        }
    }

    /// <summary>Which nest of the Hive sees this place: within hive.eyes of the edge of its spread (plus so much more: the size of what is seen). v0.1.2 (bugs W1): the nest, so what it saw
    /// is stamped with who holds it (BattleSim.War.HiveKnow.cs). -1: none.</summary>
    private int SeerOf(float x, float z, float more = 0)
    {
        var night = _dark > 0.001f && Nd.RangedSight > 1 ? 1 + (Nd.RangedSight - 1) * _dark : 1; // v0.1.2 (defences W3): a nest with ranged bugs (Glue, Flame) sees night.rangedSight times as far at night
        for (var k = 0; k < _eyeR.Length; k++) { if (_eyeR[k] <= 0) continue; var h = _houses[k]; var eyes = _d.Hive.Eyes * (k < _eyeRanged.Length && _eyeRanged[k] ? night : 1) + more; float dx = h.X - x, dz = h.Z - z, r = eyes + _eyeR[k]; if (dx * dx + dz * dz < r * r) return k; } return -1;
    }

    /// <summary>Every two seconds: ore fields its nests have been near become known to it (the same reach as ours, planet.fields.finds).</summary>
    private void HiveFinds()
    {
        var reach = _d.Planet.Fields.Finds; var ps = _w!.Planet.Patches; foreach (var h in _houses)
        {
            if (h.I >= _eyeR.Length || _eyeR[h.I] <= 0) continue; foreach (var p in ps) { if (p.FoundBugs) continue; float dx = p.X - h.X, dz = p.Z - h.Z, r = reach + p.Radius + _eyeR[h.I]; if (dx * dx + dz * dz <= r * r) { p.FoundBugs = true; _hive.News++; Think($"Found a field of {NameOf(p.Good).ToLowerInvariant()}", p.X, p.Z); } }
        }
    }

}
