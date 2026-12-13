using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-asks, issue 84; docs/v0310/20-aircraft-plan.md 5.2): what would help a sergeant who asks, laid as he would lay it, and the player's answer.
// - Bombs: a line across the way to the bugs, on the rows behind those upon him, never with ours inside its danger: tried farther and farther out. Nowhere for bombs: the cannon, whose danger is half as wide. The
//   crew's own choice of load, if nobody of ours is inside for that one too. On a Rocket bug: a click on its mark, as the player would give it, so that the line goes with it.
// - Smoke: a wall between his men, where they will be by then, and those behind them. A Billygoat: the circle round his place. A Lifter Mach 1: one flight to where the wounded lie, or to where he stands.
// - What is shown and what flies is one question: GuessCall with an order of kind AskSend (What: the request's Number; Dir: another load, 0 his own) answers for the aim, AskSendOrder asks the very same and then
//   gives it. Nothing is sent with ours inside ("Ours are there").
// - For wounded and for rounds it is ONE flight: a supply route that the rules end as soon as its lifter is in the air (TripSlot.Ends: it does what it set out for, comes home and stays there). It goes for wounded
//   only with a medic there who can bring them to its ramp, as every route does.
// One thread (StepWar), or a question between two steps. Nothing is made.
public sealed partial class BattleSim
{
    private const string AskGone = "Not needed now", AskOurs = "Ours are there", LiftersOut = "Every Lifter Mach 1 is out";

    /// <summary>By a trip's place: the Number of a trip that is one flight for a request (0 none). A Number is never used again, so the next trip in that place is never taken for it.</summary>
    private readonly int[] _onceTrip = new int[MostTrips];

    private int CallNumber(CallKind kind) { for (var n = 0; n < _d.Calls.Length; n++) if (_d.Calls[n].Kind == kind) return n; return -1; }

    // ---- What he would like

    /// <summary>Fills what he asks for and where (What, X, Z to ToX, ToZ, Load). first: he hasn't asked yet, so what comes there already is looked at too. False: nothing could help now.</summary>
    private bool LayAsk(Squad q, ref AskSlot a, float now, bool first)
    {
        var ok = false; a.Load = CraftLoad.Crew; Vector2 mid; float wide; switch (a.For)
        {
            case AskFor.Pressed:
            {
                if (first ? PressedTwice(q.X, q.Z, now) : _ask.What == AskWhat.Billygoat) { a.What = AskWhat.Billygoat; a.X = a.ToX = q.X; a.Z = a.ToZ = q.Z; if (!first) return true; if (CoverSoon(a) && HelpAt(a, true) == 0) return true; }
                a.What = AskWhat.Bombs; ok = Upon(q, out mid, out wide) > 0 && LayStrike(q, mid, wide, false, ref a); break;
            }
            case AskFor.Chased: a.What = AskWhat.Smoke; ok = LaySmoke(q, ref a); break;
            case AskFor.Hurt: a.What = AskWhat.Wounded; ok = HurtMiddle(q, out a.X, out a.Z) && LayLift(ref a); break;
            case AskFor.Hard:
            {
                a.What = AskWhat.Bombs; if (!HardBy(q, out var h)) return false; a.Of = h.Of; if (!h.Rocket) { ok = LayStrike(q, new(h.X, h.Z), 0, true, ref a); break; }
                a.X = a.ToX = h.X; a.Z = a.ToZ = h.Z; var g = GuessCall(AskOrder(a, 0)); a.Load = g.Load; ok = g.Can && g.Ours == 0 && LoadSoon(g.Load); break;
            }
            case AskFor.Crowd: a.What = AskWhat.Bombs; ok = CrowdBy(q, out mid, out wide) > 0 && LayStrike(q, mid, wide, false, ref a); break;
            case AskFor.Dry: a.What = AskWhat.Rounds; a.X = q.X; a.Z = q.Z; ok = LayLift(ref a); break;
        }
        if (!ok || !first) return ok; a.Covered = a.What == AskWhat.Bombs && Circled(a); return HelpAt(a, true) == 0;
    }

    /// <summary>The order his request stands for (strikes and circles). load: another one than his (0: his own).</summary>
    private Told AskOrder(in AskSlot a, byte load) => a.What == AskWhat.Billygoat ? new Told(OrderKind.Call, -1, a.X, a.Z, a.X, a.Z, What: CallNumber(CallKind.Cover))
        : new Told(OrderKind.Call, -1, a.X, a.Z, a.ToX, a.ToZ, What: CallNumber(CallKind.Strike), Dir: load != 0 ? load : (byte)a.Load);

    /// <summary>A line across the way to mid. one: it is for what stands there, so it lies over that and nowhere else. False: none would hit them and spare ours, or nobody could fly it in time.</summary>
    private bool LayStrike(Squad q, Vector2 mid, float wide, bool one, ref AskSlot a)
    {
        if (CallNumber(CallKind.Strike) is not (>= 0 and var row)) return false; var side = SideOf(q, mid, out var way); var each = MathF.Max(20, _d.Craft.Each); var most = Math.Min(Math.Clamp(_d.Craft.LineMost, 1, 8), Math.Max(1, ReadyWith(CraftLoad.Crew)));
        for (var many = Math.Clamp((int)MathF.Ceiling(wide / each), 1, most); ; many = 1)
        {
            for (var load = CraftLoad.Bombs; load >= CraftLoad.Cannon; load--)
            {
                var half = side * (each * many / 2); var best = 0; var at = mid; for (var t = 0; t < (one ? 1 : Math.Max(1, Ak.Tries)); t++)
                {
                    var p = mid + way * (t * MathF.Max(1, Ak.Step)); var mark = StrikeMark(load, p.X - half.X, p.Y - half.Y, p.X + half.X, p.Y + half.Y); if (Inside(mark, StrikeDanger(load), Side.Humans) > 0) continue;
                    var n = one ? 1 : Inside(mark, 0, Side.Bugs); if (n > best) { best = n; at = p; }
                }
                if (best == 0) continue; for (var pick = load == CraftLoad.Bombs ? 0 : 1; pick < 2; pick++) // the crew's own choice first, else this one
                {
                    var g = GuessCall(new Told(OrderKind.Call, -1, at.X - half.X, at.Y - half.Y, at.X + half.X, at.Y + half.Y, What: row, Dir: pick == 0 ? (byte)0 : (byte)load)); if (!g.Can || g.Ours > 0 || !one && g.Enemies == 0 || !LoadSoon(g.Load)) continue; AsMarked(ref a, g); return true;
                }
            }
            if (many == 1) return false;
        }
    }
    /// <summary>The line as it would truly be flown.</summary>
    private static void AsMarked(ref AskSlot a, in CallGuess g) { var half = g.Mark.Along * (g.Mark.Deep / 2); a.X = g.Mark.Mid.X - half.X; a.Z = g.Mark.Mid.Y - half.Y; a.ToX = g.Mark.Mid.X + half.X; a.ToZ = g.Mark.Mid.Y + half.Y; a.Load = g.Load; }

    /// <summary>A wall of smoke across their way back, asks.behind metres behind where they will be when it stands; if they are there by then, before that place.</summary>
    private bool LaySmoke(Squad q, ref AskSlot a)
    {
        if (CallNumber(CallKind.Strike) is not (>= 0 and var row)) return false; var here = new Vector2(q.X, q.Z); var way = new Vector2(q.GoX, q.GoZ) - here; var left = way.Length();
        if (left > 1) way /= left; else { if (Upon(q, out var mid, out _) == 0) return false; SideOf(q, mid, out way); way = -way; left = 0; } // nearly there: away from the bugs
        var half = new Vector2(-way.Y, way.X) * (MathF.Max(20, _d.Craft.Each) / 2); var g = Laid(here); if (!g.Can) return false; g = Laid(here + way * (MathF.Min(left, g.Seconds * _d.Kinds[Rifleman].Run) - Ak.Behind)); if (!g.Can || !LoadSoon(CraftLoad.Smoke)) return false; AsMarked(ref a, g); return true;
        CallGuess Laid(Vector2 p) => GuessCall(new Told(OrderKind.Call, -1, p.X - half.X, p.Y - half.Y, p.X + half.X, p.Y + half.Y, What: row, Dir: (byte)CraftLoad.Smoke));
    }

    /// <summary>A Sparrow with this load, or one that can be given it, is off the ground within asks.leaves seconds.</summary>
    private bool LoadSoon(CraftLoad load)
    {
        var best = float.MaxValue; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && CanFly(k, load)) best = MathF.Min(best, LeavesIn(k));
        if (best == float.MaxValue && HangsFor(load, false, out var who) is >= 0 and var hangs && who >= 0) best = hangs + LeavesIn(AsHung(who, load)); return best <= Ak.Leaves;
    }

    /// <summary>A Billygoat could take this circle and leave in time, and no known Rocket bug's ring lies there, which would drive it off.</summary>
    private bool CoverSoon(in AskSlot a)
    {
        if (CallNumber(CallKind.Cover) < 0 || RingAt(a.X, a.Z) >= 0 || !GuessCall(AskOrder(a, 0)).Can) return false; var k = CoverPick(a.X, a.Z, out _, out _); if (k < 0) return false; if (Aloft(_craft[k])) return CanTurnBack(k) || !_craft[k].Home;
        return (CoverFit(k) ? 0 : ReadyIn(k)) + LeavesIn(k) <= Ak.Leaves;
    }

    private bool HurtMiddle(Squad q, out float x, out float z)
    {
        var n = 0; x = z = 0; for (var i = 0; i < FirstBug; i++) if (LeftLying(i) && Dist(_b[i].X, _b[i].Z, q.X, q.Z) < _d.Lifting.RouteNear) { x += _b[i].X; z += _b[i].Z; n++; } if (n == 0) return false; x /= n; z /= n; return true;
    }
    private bool LayLift(ref AskSlot a) { a.ToX = a.X; a.ToZ = a.Z; return AskLift(a, false, out _, out var k) == "" && LeavesIn(k) + FillsFor(a) <= Ak.Leaves; }

    // ---- What comes there already

    /// <summary>Something of ours that answers this request: 0 nothing, 1 on its way, 2 it is there. first: he hasn't asked yet.</summary>
    private int HelpAt(in AskSlot a, bool first)
    {
        float r = Ak.Apart, x = (a.X + a.ToX) / 2, z = (a.Z + a.ToZ) / 2; var there = 0; var lift = a.What is AskWhat.Wounded or AskWhat.Rounds;
        foreach (ref readonly var c in _calls.AsSpan())
        {
            if (!c.On || c.Stage == (byte)CallStage.Off || CallRow(c.Number) is not { } row) continue; var helps = lift ? a.What == AskWhat.Rounds && row.Kind == CallKind.Supply : OurLine(c) || row.Kind is CallKind.Shelling or CallKind.Bombing;
            if (!helps || FromLine(c, x, z) >= r) continue; if (c.Stage != (byte)CallStage.Landing) return 1; there = 2;
        }
        if (a.What == AskWhat.Billygoat || a.What == AskWhat.Bombs && !first && !a.Covered) for (var k = 0; k < _cover.Length; k++) if (_cover[k].On && Dist(_cover[k].X, _cover[k].Z, x, z) < r) { if (!_cover[k].Near) return 1; there = 2; }
        if (!lift) return there; for (var t = 0; t < _trips.Length; t++)
        {
            ref readonly var p = ref _trips[t]; if (p.Number == 0 || Dist(p.X, p.Z, x, z) >= r && (p.Kind != TripKind.Fetch || p.Craft == 0 || Dist(p.FromX, p.FromZ, x, z) >= r)) continue; if (p.Stage < TripStage.Puts) return 1; there = 2;
        }
        for (var k = 0; k < _craft.Length; k++) { ref readonly var c = ref _craft[k]; if (c.Number != 0 && c.Task == CraftTask.Wounded && (Dist(c.TaskX, c.TaskZ, x, z) < r || Dist(c.TaskToX, c.TaskToZ, x, z) < r)) return 1; } return there; // one with medics aboard goes for them by itself
    }
    /// <summary>A Billygoat's circle lies there already.</summary>
    private bool Circled(in AskSlot a) { for (var k = 0; k < _cover.Length; k++) if (_cover[k].On && Dist(_cover[k].X, _cover[k].Z, (a.X + a.ToX) / 2, (a.Z + a.ToZ) / 2) < Ak.Apart) return true; return false; }

    /// <summary>Our own guns fire at that place: he has what he needs.</summary>
    private bool GunsThere()
    {
        if (_ask.What is not (AskWhat.Bombs or AskWhat.Billygoat)) return false; float dx = _ask.ToX - _ask.X, dz = _ask.ToZ - _ask.Z, len2 = dx * dx + dz * dz; foreach (var y in _batteries)
        {
            if (!y.Firing || y.Smoke) continue; var t = len2 < 1 ? 0 : Math.Clamp(((y.Plan.Mid.X - _ask.X) * dx + (y.Plan.Mid.Y - _ask.Z) * dz) / len2, 0, 1); if (Dist(y.Plan.Mid.X, y.Plan.Mid.Y, _ask.X + dx * t, _ask.Z + dz * t) < KindOf(y).Danger + y.Plan.Wide / 2) return true;
        }
        return false;
    }

    // ---- One flight of a Lifter Mach 1

    /// <summary>The lifter nearest to that place that stands in its bay whole and coaled, with nothing to do or with a supply route that waits: -1 none. One with medics aboard has work of its own.</summary>
    private int AskLifter(float x, float z)
    {
        var best = -1; var least = float.MaxValue; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (!IsLifter(c) || Aloft(c) || !c.Coal || !Whole(c) || c.Medics > 0 || HangarAt(c.Hangar) is not (var h and >= 0) || !InBay(c, _hangars[h]) || HangarOf(h) is not { Stands: true, Alight: <= 0 }) continue; var t = TripOfCraft(c.Number);
            if (t >= 0 ? _trips[t].Kind != TripKind.Route || _trips[t].Stage != TripStage.Waits || _onceTrip[t] == _trips[t].Number : c.Task != CraftTask.None) continue; var d = Dist(c.X, c.Z, x, z) + (t >= 0 ? _d.Lifting.RouteFar : 0); if (d < least) { least = d; best = k; }
        }
        return best;
    }
    /// <summary>The seconds its crates take to fill, if it brings any.</summary>
    private float FillsFor(in AskSlot a) => PlaceLacks(a.X, a.Z) ? Math.Max(0, _d.Lifting.Crates) * _d.Lifting.CrateTime : 0;

    /// <summary>Why no lifter could fly this request now ("": one can, the aircraft in place k), and what it would do (g). give: it is sent. It asks what the route will ask in its bay (AtHome), so it never waits there for
    /// something that could have been seen here.</summary>
    private string AskLift(in AskSlot a, bool give, out CallGuess g, out int k)
    {
        g = new CallGuess(false, CallUnknown, -1, 0, 0, 0); k = -1; var d = _d.Lifting; var row = CallNumber(CallKind.Lift); if (row < 0 || LifterRow is not { } craft) return CallUnknown; var why = CallWhyNot(row, out _); if (why != "") { g = g with { Why = why }; return why; }
        k = AskLifter(a.X, a.Z); if (k < 0) why = LiftersOut; var yaw = 0f; if (!TripPlace(a.X, a.Z, false, -1, TripReach(false), out var px, out var pz, ref yaw, out var no) && why == "") why = no;
        var bugs = Inside(new LandMark(new Vector2(px, pz), new Vector2(0, 1), d.BugsNear * 2, d.BugsNear * 2, 0, MarkShape.Disc), 0, Side.Bugs); if (why == "" && RingAt(a.X, a.Z) >= 0) why = CraftWord(CraftWhy.RocketBug); if (why == "" && bugs >= Math.Max(1, d.Bugs)) why = CraftWord(CraftWhy.BugsThere);
        if (why == "" && a.What == AskWhat.Wounded) why = WoundedThere(a.X, a.Z) < Math.Max(1, d.RouteWounded) ? LiftNobody : !MedicThere(a.X, a.Z) ? CraftWord(CraftWhy.NoMedics) : "";
        if (why == "" && a.What == AskWhat.Rounds) why = !PlaceLacks(a.X, a.Z) ? AskGone : Stored(Side.Humans, Good.Cartridges) <= 0 ? CraftWord(CraftWhy.NoGoods) : "";
        var mark = new LandMark(new Vector2(px, pz), new Vector2(0, 1), d.Square, d.Square, 0, MarkShape.Block); g = new CallGuess(why == "", why, -1, why == "" ? TripSeconds(craft, false, 0, 0, px, pz, false, 0) + FillsFor(a) : 0, bugs, 0, mark, Trips: why == "" ? 1 : 0); if (why != "" || !give) return why;
        var old = TripOfCraft(_craft[k].Number); var t = NewTrip(TripKind.Route, a.X, a.Z, false); if (t < 0) return LiftFull; if (old >= 0) RouteLetsGo(old); /* it gets a lifter again when this flight is over */ ref var c = ref _craft[k]; ref var p = ref _trips[t]; p.Craft = c.Number; p.FromX = c.X; p.FromZ = c.Z; TripTask(ref c, p); _onceTrip[t] = p.Number; return "";
    }

    /// <summary>Once a second: a flight for a request is over with that flight, and never flies again. One that can't get off in a while (bugs there, no place, nothing to bring) is given up and says why.</summary>
    private void OnceTrips()
    {
        var now = _tick * Dt; for (var t = 0; t < _onceTrip.Length; t++)
        {
            if (_onceTrip[t] == 0) continue; ref var p = ref _trips[t]; if (p.Number != _onceTrip[t] || p.Ends) { _onceTrip[t] = 0; continue; } var k = CraftAt(p.Craft); if (k >= 0 && Aloft(_craft[k])) { p.Ends = true; _onceTrip[t] = 0; continue; } // Ends: as if the player wanted no more of it: it does what it set out for, and is not sent again
            if (k >= 0 && (p.Stage != TripStage.Waits || now - p.Since <= _d.Lifting.Wait + Math.Max(0, _d.Lifting.Crates) * _d.Lifting.CrateTime)) continue; var why = k < 0 ? CraftWhy.None : _craft[k].Wait; _onceTrip[t] = 0; RouteStops(t); if (k >= 0) { _craft[k].Wait = CraftWhy.None; _craft[k].Why = why; }
        }
    }

    // ---- The player's answer

    /// <summary>GuessCall, for an order of kind AskSend: what Send would do now. The request's Number is in What (or in Group, as in the order itself); Dir: another load than his.</summary>
    private CallGuess GuessAsk(in Told o)
    {
        if (_w is null || BugEyes) return new CallGuess(false, _w is null ? CallOnlyWar : CallNotOurs, -1, 0, 0, 0); if (_ask.State != AskState.Asking || (o.Group > 0 ? o.Group : o.What) != _ask.Number) return new CallGuess(false, AskGone, -1, 0, 0, 0);
        if (_ask.What is AskWhat.Wounded or AskWhat.Rounds) { AskLift(_ask, false, out var lift, out _); return lift; } var g = GuessCall(AskOrder(_ask, o.Dir)); return _ask.What != AskWhat.Billygoat && g.Can && g.Ours > 0 ? g with { Can = false, Why = AskOurs } : g;
    }

    /// <summary>The click on Send. It flies the rules' own line (the order's places aren't read), and whether ours are inside is looked at again here.</summary>
    partial void AskSendOrder(in Told o)
    {
        if (_w is null) return; var was = Through(Side.Humans);
        try
        {
            var g = GuessAsk(o); _callWhy = g.Why; if (!g.Can) return; if (_ask.What is AskWhat.Wounded or AskWhat.Rounds) _callWhy = AskLift(_ask, true, out _, out _); else CallOrder(AskOrder(_ask, o.Dir)); if (_callWhy != "") return; _askIgnored = 0; AskEnds(AskState.Sent);
        }
        finally { _viewAs = was; }
    }
}
