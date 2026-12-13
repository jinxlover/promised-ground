using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.1.2 (bugs W1, B3 3; the owner: "A colony that spots us sends a psybug to the Hive. Psybugs carry orders to the other bugs and are the real targets the player should hunt.")
// Between circles nothing passes but a Psybug on foot. A messenger leaves its nest (which keeps at least hive.json messenger.keep Psybugs) and runs alone:
// - News, to the Hive: from a colony when its bugs first see something of ours and again whenever there is news and messenger.every seconds have passed; from a nest in the field or the
//   attack's party the same way; and from a colony that falls (its last Psybug runs). On arrival (within the Hive's circle) what it carried, seen before it left, goes into the Hive's copy.
// - Orders, from the Hive: every order to a nest out of the Hive's circle waits in the mailbox of the nest's place; one messenger a place takes every letter waiting when it leaves, and hands
//   each over where the nest is. Then it runs home. Killed on the way, nothing arrives.
// Listening Posts hear a running messenger as a dot of its own (BattleSim.War.Listen.cs). No news lines: the F12 thoughts say who sent what.
// One thread (the war's step, once a second); each messenger's own steps: Runs (any thread, writes only itself).
public sealed partial class BattleSim
{
    private static readonly BattleData.MessengerData NoMessenger = new();
    private BattleData.MessengerData Msd => _d.Hive.Messenger ?? NoMessenger;

    /// <summary>What a body of the Hive is doing on its own, away from its nest's thinking: 0 nothing, 1 a running messenger, 2 a Tunnel bug sent to dig, 3 out of a tunnel and waiting
    /// for the rest of its nest, 4 inside a tunnel, 5 walking into the hole of its nest's way through, 6 (v0.2.1) a new Psybug walking from where it was grown to join its nest,
    /// 7 (v0.3.1, v031-regroup) a bug of a weak household running to the household it has joined (BattleSim.War.Regroup.cs); v0.3.2 (contract, BattleSim.V032.cs): 8 a Biter fetching one of
    /// our mines (v032-field), 9 a Psybug summoning, 10 a body of the answer running into its burrow, 11 one underground on its way (v032-bugs); v0.3.3 (contract, BattleSim.V033.cs):
    /// 12 a Lych going to dig in, 13 a Lych under ground (travelling or waiting), 14 a spent Lych walking home (v033-pit).
    /// By body. Written in the war's one-thread step only; read by the body's own step.</summary>
    private byte[] _errand = [];
    private const byte ErrandNone = 0, ErrandRun = 1, ErrandDig = 2, ErrandWait = 3, ErrandInside = 4, ErrandIn = 5, ErrandJoin = 6, ErrandRegroup = 7;
    private byte Errand(int i) => (uint)i < (uint)_errand.Length ? _errand[i] : ErrandNone;

    /// <summary>The most places the Hive keeps in mind (hive.json places; B9 critic 4: its caps, clocks and mailboxes follow it).</summary>
    private int PlacesMost => Math.Clamp(_d.Hive.Places, 8, 4096);
    /// <summary>Places at the landing and founded later stop this many short of the most, so the founding always has room.</summary>
    private int PlacesOpen => PlacesMost - 4;

    /// <summary>The first tick of a war (BeginHive): everything the Hive keeps by square, nest, place and body, sized once.</summary>
    private void SizeMind()
    {
        var w = _w!; var m = _hive; var n = _houses.Length; var sq = w.Squares.Side * w.Squares.Side; var places = PlacesMost;
        m.Saw.Size(sq, true); m.Mind.Size(sq, false);
        m.NestNews = new int[n]; m.NestSent = new int[n]; m.NestDelivered = new int[n]; m.HandedTo = new int[n]; m.HandedAt = new int[n]; m.Holding = new bool[n]; Array.Fill(m.NestSent, -1); Array.Fill(m.NestDelivered, -1); Array.Fill(m.HandedTo, -1); Array.Fill(m.HandedAt, -1);
        m.HeardFrom = new int[places]; Array.Fill(m.HeardFrom, -1); m.Mail = new Letter[places * HiveMind.MailEach]; for (var k = 0; k < m.Mail.Length; k++) m.Mail[k].Nest = -1;
        m.Seat.Size(5 * places); /* v0.3.3 (contract): two more blocks, GrowClock (v033-ages) and FlightClock (v033-bomber) */ _placeUse = new int[places]; _placeMost = new int[places];
        m.Inside = Math.Clamp((int)MathF.Round(Td.Inside), 1, HiveMind.InsideMost); m.InBody = new int[HiveMind.TunnelsMost * m.Inside]; m.InDue = new int[m.InBody.Length]; m.InOut = new byte[m.InBody.Length];
        m.Route = new int[n * HiveMind.RouteMost]; m.RouteN = new int[n]; m.RouteK = new int[n]; m.RouteAt = new int[n]; m.RouteTo = new Told[n]; m.InTunnel = new int[n]; m.CameOut = new int[n]; Array.Fill(m.CameOut, -100000);
        _errand = new byte[_b.Length]; _joinWay = new int[_b.Length]; m.Held = new bool[n]; m.HeldOrder = new Told[n]; m.AnsweredAt = new int[n]; Array.Fill(m.AnsweredAt, -100000); /* v0.3.9 (contract; v039-hive) */ // v0.2.1 (playable bugs): a joining Psybug's way, the person's held nests
    }

    // ---- Who may go.

    /// <summary>The messengers out of a nest now.</summary>
    private int MessengersOf(int nest) { var n = 0; foreach (ref readonly var g in _hive.Messengers.AsSpan()) if (g.Kind != Messenger.None && g.Nest == nest) n++; return n; }
    /// <summary>The Psybugs a nest has with it (not those out running, v0.2.1: nor one still walking to join it; v0.3.10 (v0310-minds): those down a hole with it count): what links it (BattleSim.War.Hive.cs Linked) and who may run.</summary>
    private int HomeBeadles(Household h) { var n = 0; for (var i = h.First; i < h.First + h.Used; i++) { ref readonly var b = ref _b[i]; if (b.Role == Role.Beadle && (b.Able ? Errand(i) is not (ErrandRun or ErrandJoin) : Below(i))) n++; } return n; }
    private int MessengersOut() { var n = 0; foreach (ref readonly var g in _hive.Messengers.AsSpan()) if (g.Kind != Messenger.None) n++; return n; }

    /// <summary>A Psybug of the nest that may run (the nest keeps messenger.keep; <paramref name="last"/>: its last one may go, a colony that falls). -1: none.</summary>
    private int Runner(Household h, bool last = false)
    {
        if (h.Used == 0 || h.Able == 0 || Wild(h) || !last && HomeBeadles(h) <= Math.Max(0, Msd.Keep)) return -1;
        for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Role == Role.Beadle && b.Able && !b.Riding && Errand(i) == ErrandNone) return i; } return -1;
    }

    /// <summary>A messenger leaves: the body runs alone from now on (its nest's thinking leaves it be: BattleSim.War.HiveGrow.cs Employs).</summary>
    private bool Dispatch(int body, int nest, byte kind, int from, int place, float x, float z, bool falling = false)
    {
        var m = _hive; var slot = -1; for (var k = 0; k < HiveMind.MessengersMost; k++) if (m.Messengers[k].Kind == Messenger.None) { slot = k; break; } if (slot < 0) return false;
        ref var b = ref _b[body]; m.Messengers[slot] = new Messenger { Kind = kind, Body = body, Id = b.Id, Nest = nest, From = from, Place = place, Left = _tick, Since = _tick, ToX = x, ToZ = z, Falling = falling };
        _errand[body] = ErrandRun; _task[body] = new Task { Duty = Duty.Scout, X = x, Z = z, Node = -1, Other = -1 }; if (b.InTrench) { b.InTrench = false; b.Node = -1; } b.Threat = -1; if ((uint)nest < (uint)m.Deep.Length) m.Deep[nest] = false; return true;
    }

    /// <summary>The order a Psybug carries is done, or it died: the body is its nest's again.</summary>
    private void Release(ref Messenger g)
    {
        if ((uint)g.Body < (uint)_errand.Length && _errand[g.Body] == ErrandRun) { _errand[g.Body] = ErrandNone; ref var t = ref _task[g.Body]; t.Duty = Duty.Rest; t.Other = -1; } g = default;
    }

    // ---- Orders: the mailbox.

    /// <summary>Whether an order to this nest needs a messenger: it stands out of the Hive's own circle.</summary>
    private bool NeedsMail(Household h) => CircleAt(h.X, h.Z) != 0;

    /// <summary>An order of the Hive waits in the mailbox of the nest's place (a newer one for the same nest replaces it). Dig: a tunnel its Tunnel bug is to dig. False: it has no place.</summary>
    private bool Post(Household h, in Told o, int dig = -1)
    {
        var m = _hive; var k = (uint)h.I < (uint)m.PlaceOf.Length ? m.PlaceOf[h.I] : -1; if (k < 0 || (k + 1) * HiveMind.MailEach > m.Mail.Length) return false; var at = k * HiveMind.MailEach; var free = -1; var oldest = -1;
        for (var j = at; j < at + HiveMind.MailEach; j++)
        {
            ref var l = ref m.Mail[j]; if (l.Nest < 0) { if (free < 0) free = j; continue; } if (!l.Taken && l.Nest == h.I && l.Dig == dig) { l.Order = o; l.At = _tick; return true; } if (!l.Taken && (oldest < 0 || l.At < m.Mail[oldest].At)) oldest = j;
        }
        if (free < 0) free = oldest; if (free < 0) return false; m.Mail[free] = new Letter { Nest = h.I, Dig = dig, At = _tick, Order = o }; return true;
    }

    /// <summary>Letters of a place: waiting (untaken) or carried now.</summary>
    private int Letters(int place, bool taken) { var m = _hive; var n = 0; var at = place * HiveMind.MailEach; if (at < 0 || at + HiveMind.MailEach > m.Mail.Length) return 0; for (var j = at; j < at + HiveMind.MailEach; j++) if (m.Mail[j].Nest >= 0 && m.Mail[j].Taken == taken) n++; return n; }

    // ---- Once a second.

    private void StepMessengers()
    {
        var m = _hive; if (m.Mail.Length == 0) return; var w = _w!;
        for (var k = 0; k < HiveMind.MessengersMost; k++)
        {
            ref var g = ref m.Messengers[k]; if (g.Kind == Messenger.None) continue; ref var b = ref _b[g.Body];
            if (b.Id != g.Id || !b.Able) { if (g.Kind == Messenger.Orders) DropLetters(g.Place); Think(g.Kind == Messenger.News ? "A messenger with news was killed: nothing arrives" : g.Kind == Messenger.Orders ? "A messenger with orders was killed: nothing arrives" : "A messenger was killed on its way home", b.X, b.Z); Release(ref g); continue; }
            if ((_tick - g.Since) * Dt > 3600) { if (g.Kind == Messenger.Orders) DropLetters(g.Place); Release(ref g); continue; } // lost for an hour: it gives up
            switch (g.Kind)
            {
                case Messenger.News:
                {
                    if (w.Hive.Ruin) { Release(ref g); continue; } g.ToX = w.Hive.X; g.ToZ = w.Hive.Z; if (CircleAt(b.X, b.Z) != 0) break;
                    Arrived(ref g); g.Kind = Messenger.Home; g.Since = _tick; break;
                }
                case Messenger.Orders:
                {
                    var near = HandLetters(ref g, b.X, b.Z); if (near < 0) { g.Kind = Messenger.Home; g.Since = _tick; } break;
                }
            }
            if (g.Kind == Messenger.Home)
            {
                var h = (uint)g.Nest < (uint)_houses.Length ? _houses[g.Nest] : null; if (h is null || h.Used == 0) { Release(ref g); continue; }
                var alone = h.Able <= 1; float hx = h.X, hz = h.Z; if (alone || (hx - b.X) * (hx - b.X) + (hz - b.Z) * (hz - b.Z) < 60 * 60) { Release(ref g); continue; } // home, or nobody is left to go home to: it is the nest now
                g.ToX = hx; g.ToZ = hz;
            }
            g.Way = 1 + w.Ways.Ask(g.ToX, g.ToZ, _tick, b.X, b.Z);
        }
        SendMessengers();
    }

    /// <summary>News arrives: what it carried, seen before it left, goes into the Hive's copy; a colony's fall is heard.</summary>
    private void Arrived(ref Messenger g)
    {
        var m = _hive; Deliver(g.From, g.Left); var nest = NestOfStamp(g.From); if ((uint)nest < (uint)m.NestDelivered.Length) m.NestDelivered[nest] = Math.Max(m.NestDelivered[nest], g.Left);
        if ((uint)g.From < (uint)m.Places.Count) { m.HeardFrom[g.From] = Math.Max(m.HeardFrom[g.From], g.Left); var p = m.Places[g.From]; if ((g.Falling || p.State == HivePlace.Lost) && !p.LostHeard && g.From > 0) { p.LostHeard = true; m.ColoniesHeardLost++; } }
        if (g.From == HiveMind.Party && m.Now is { } a) foreach (var i in a.Nests) if ((uint)i < (uint)m.NestDelivered.Length) m.NestDelivered[i] = Math.Max(m.NestDelivered[i], g.Left);
        Think(g.Falling ? "A messenger comes: a colony is falling" : g.From == HiveMind.Party ? "A messenger from the attack comes with what it saw" : g.From > 0 ? "A messenger from a colony comes with news of them" : "A messenger from a nest in the field comes with news of them", _w!.Hive.X, _w.Hive.Z);
    }

    /// <summary>Letters carried now are handed over to every nest where the messenger stands (the same circle, or beside the nest); where it runs next: the nearest nest still owed a letter.
    /// -1: none left.</summary>
    private int HandLetters(ref Messenger g, float x, float z)
    {
        var m = _hive; var at = g.Place * HiveMind.MailEach; if (at < 0 || at + HiveMind.MailEach > m.Mail.Length) return -1; var here = CircleAt(x, z); var reach = MathF.Max(40, _d.Hive.LinkPsybug) + 60; var next = -1; var nd = float.MaxValue;
        for (var j = at; j < at + HiveMind.MailEach; j++)
        {
            ref var l = ref m.Mail[j]; if (l.Nest < 0 || !l.Taken) continue; var h = _houses[l.Nest]; if (h.Used == 0 || h.Able == 0 && InTunnel(h.I) == 0 || Wild(h) || m.PlaceOf[h.I] < 0) { l = default; l.Nest = -1; continue; }
            var d = (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z); var there = d < reach * reach || here > 0 && CircleAt(h.X, h.Z) == here;
            if (!there) { if (d < nd) { nd = d; next = j; } continue; }
            if (l.Dig >= 0) { if ((uint)l.Dig < (uint)m.Tunnels.Length && m.Tunnels[l.Dig].State == TunnelGoing) m.Tunnels[l.Dig].Ordered = true; } else GiveNest(h, l.Order);
            l = default; l.Nest = -1;
        }
        if (next >= 0) { var h = _houses[m.Mail[next].Nest]; g.ToX = h.X; g.ToZ = h.Z; } return next;
    }

    /// <summary>v0.3.10: no letter for this nest is worth anything any more, waiting or on its way: a later order was given it on the spot (tunnels: its Tunnel bug may dig all the same), or its place is another nest's now (tunnels too).</summary>
    private void DropMail(int nest, bool tunnels) { var mail = _hive.Mail; for (var j = 0; j < mail.Length; j++) { if (mail[j].Nest != nest || mail[j].Dig >= 0 && !tunnels) continue; mail[j] = default; mail[j].Nest = -1; } }
    /// <summary>v0.3.10: an order for this nest is decided, or waits in a mailbox, or is on its way with a messenger.</summary>
    private bool OrderOut(int nest)
    {
        var seat = _hive.Seat; for (var k = 0; k < seat.Count; k++) if (seat.Pending[(seat.Head + k) % Seat.Ring].Group == nest) return true; foreach (ref readonly var l in _hive.Mail.AsSpan()) if (l.Nest == nest && l.Dig < 0) return true; return false;
    }

    /// <summary>The messenger carrying a place's letters died: they are lost.</summary>
    private void DropLetters(int place) { var m = _hive; var at = place * HiveMind.MailEach; if (at < 0 || at + HiveMind.MailEach > m.Mail.Length) return; for (var j = at; j < at + HiveMind.MailEach; j++) if (m.Mail[j].Nest >= 0 && m.Mail[j].Taken) { m.Mail[j] = default; m.Mail[j].Nest = -1; } }

    /// <summary>New messengers, as many as may be out (messenger.most): orders waiting in a mailbox, news of colonies, of nests in the field and of the attack, and colonies that fall.</summary>
    private void SendMessengers()
    {
        if (PersonBugs) return; /* v0.2.1: in a war played as the bugs no Psybug runs with orders or news (it would leave its group); the person sees with the bugs' own eyes */ var m = _hive; var md = Msd; var most = Math.Min(Math.Max(0, md.Most), HiveMind.MessengersMost); var w = _w!; if (MessengersOut() >= most) return; var every = (int)(MathF.Max(0, md.Every) * ISimView.TicksPerSecond);
        // Orders: one messenger a place, from a nest at the Hive's own place.
        if (!w.Hive.Ruin && !HiveMinded) for (var k = 0; k < m.Places.Count && MessengersOut() < most; k++)
        {
            if (Letters(k, false) == 0 || OrdersOut(k)) continue; var sender = -1; var nest = -1; foreach (var h in _houses) { if (m.PlaceOf.Length <= h.I || m.PlaceOf[h.I] != 0 || CircleAt(h.X, h.Z) != 0) continue; var r = Runner(h); if (r >= 0) { sender = r; nest = h.I; break; } } if (sender < 0) break;
            var at = k * HiveMind.MailEach; float tx = w.Hive.X, tz = w.Hive.Z; for (var j = at; j < at + HiveMind.MailEach; j++) if (m.Mail[j].Nest >= 0 && !m.Mail[j].Taken) { m.Mail[j].Taken = true; var h = _houses[m.Mail[j].Nest]; tx = h.X; tz = h.Z; }
            if (Dispatch(sender, nest, Messenger.Orders, 0, k, tx, tz)) Think($"A messenger runs with the Hive's orders for {(k == 0 ? "its nests in the field" : "a colony")}", _b[sender].X, _b[sender].Z);
        }
        // News of a colony (and a colony that falls: its last Psybug runs).
        for (var k = 1; k < m.Places.Count && MessengersOut() < most; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var falling = !p.Falling && (p.AwakeAt >= 0 || w.WokenAt >= 0 && p.ThreatAt >= w.WokenAt) /* v0.3.5 (v035-bugs, C08; review): a colony first fought after the turn (ours near it, its works or nests hit) still sends word it falls; one never fought since the turn does not */ && p.Bugs > 0 && p.Bugs < p.Room * 0.25f; if (!falling && (p.News <= 0 || p.NewsSent >= 0 && _tick - p.NewsSent < every)) continue;
            var sender = -1; var nest = -1; foreach (var h in _houses) { if (m.PlaceOf.Length <= h.I || m.PlaceOf[h.I] != k || CircleAt(h.X, h.Z) != k) continue; var r = Runner(h, falling); if (r >= 0) { sender = r; nest = h.I; break; } } if (sender < 0) continue;
            if (!Dispatch(sender, nest, Messenger.News, k, k, w.Hive.X, w.Hive.Z, falling)) break; p.News = 0; p.NewsSent = _tick; if (falling) p.Falling = true; Think(falling ? "A colony falls: its last Psybug runs to the Hive" : "A colony saw them: a Psybug runs to the Hive", _b[sender].X, _b[sender].Z);
        }
        // News of the attack under way, and of nests in the field.
        if (m.Now is { } a && m.PartyNews > 0 && (m.PartySent < 0 || _tick - m.PartySent >= every) && MessengersOut() < most)
            foreach (var i in a.Nests) { var r = Runner(_houses[i]); if (r < 0) continue; if (Dispatch(r, i, Messenger.News, HiveMind.Party, -1, w.Hive.X, w.Hive.Z)) { m.PartyNews = 0; m.PartySent = _tick; Think("The attack sends a Psybug back with what it saw", _b[r].X, _b[r].Z); } break; }
        foreach (var h in _houses)
        {
            if (MessengersOut() >= most) break; var i = h.I; if (i >= m.NestNews.Length || m.NestNews[i] <= 0 || !m.Holding[i] || m.NestSent[i] >= 0 && _tick - m.NestSent[i] < every || CircleAt(h.X, h.Z) >= 0) continue; var r = Runner(h); if (r < 0) continue;
            if (Dispatch(r, i, Messenger.News, Carried(i), -1, w.Hive.X, w.Hive.Z)) { m.NestNews[i] = 0; m.NestSent[i] = _tick; Think("A nest in the field sends a Psybug back with what it saw", _b[r].X, _b[r].Z); }
        }
    }

    private bool OrdersOut(int place) { foreach (ref readonly var g in _hive.Messengers.AsSpan()) if (g.Kind == Messenger.Orders && g.Place == place) return true; return false; }

    // ---- One messenger, one tick (any thread: writes only itself).

    /// <summary>A body on an errand of its own (a messenger, a Tunnel bug sent to dig, one out of a tunnel waiting for its nest). True: that was its tick.</summary>
    private bool OnErrand(int i, ref Body b, BattleData.KindData k, float pace)
    {
        switch (Errand(i))
        {
            case ErrandRun:
            {
                foreach (ref readonly var g in _hive.Messengers.AsSpan()) { if (g.Kind == Messenger.None || g.Body != i) continue; RunTo(i, ref b, g.ToX, g.ToZ, g.Way, k.Run * pace, Act.Run); return true; }
                return false;
            }
            case ErrandDig: return Digger(i, ref b, k, pace);
            case ErrandWait: { if (b.Climb > 0) return false; Move(i, ref b, 0, 0, false); if (b.Act != Act.Idle) Do(ref b, Act.Idle); return true; }
            case ErrandIn: return IntoHole(i, ref b, k, pace);
            case ErrandJoin or ErrandRegroup: return Joins(i, ref b, k, pace); // v0.2.1: a new Psybug walking to its nest (War/BattleSim.War.BugHand.cs); v0.3.1 (v031-regroup): a weak household's bug running to the one it joined, just running
            case ErrandSalvage or ErrandSummon or ErrandDown or ErrandBelow or ErrandStrip: return OnErrandMore(i, ref b, k, pace, Errand(i)); // v0.3.2 (contract): v032-field, v032-bugs (BattleSim.V032.cs); v0.3.4 (v034-hive): a Biter stripping our iron
            case ErrandLychGo or ErrandLychBelow or ErrandLychSpent: { var took = false; LychErrand(i, ref b, k, pace, Errand(i), ref took); return took; } // v0.3.3 (contract; v033-pit, BattleSim.V033.cs)
            case ErrandCradle: return CradleErrand(i, ref b, k, pace); // v0.3.5 (v035-raid, C17): a Basket bug or Biter fetching a young home (BattleSim.War.Raid.cs)
            default: return false;
        }
    }

    /// <summary>Alone across the planet: down the way map (Way: 1 + its number; 0 none yet), round what stands in the way.</summary>
    private void RunTo(int i, ref Body b, float x, float z, int way, float speed, Act act)
    {
        float dx = x - b.X, dz = z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 3) { Move(i, ref b, 0, 0, false); if (b.Act != Act.Idle) Do(ref b, Act.Idle); return; }
        if (d > 60 && way > 0 && _w!.Ways.Next(way - 1, b.X, b.Z, out var nx, out var nz)) { dx = nx - b.X; dz = nz - b.Z; d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); }
        float ux = dx / MathF.Max(0.1f, d), uz = dz / MathF.Max(0.1f, d); if (b.Held > 1 && b.Over <= 0) b.Over = 3; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * speed, uz * speed, true); Do(ref b, act);
    }

    // ---- What our side may know of one bug (IWar.InspectBug; the rts-ui track draws it).

    /// <summary>BugInfo.Doing: 0 resting, 1 attacking, 2 falling back, 3 carrying, 4 running alone (a Psybug messenger), 5 burrowing (a Tunnel bug sent to dig), 6 building,
    /// 7 coming up out of the ground, 8 at work (digging, fetching), 9 fighting (v0.1.3, #6: at a man, striking, burning or spitting, or hit in the last moments; never "resting" then), 10 treating (v0.3.1: a Medbug with a patient).</summary>
    public const byte BugRests = 0, BugAttacks = 1, BugFallsBack = 2, BugCarries = 3, BugRuns = 4, BugBurrows = 5, BugBuilds = 6, BugRises = 7, BugWorks = 8, BugFights = 9, BugTreats = 10; // v0.3.1 (v031-medbug): 10 a Medbug tending its patient

    /// <summary>A bug (by its Id) as far as our side may know it: only while somebody of ours watches where it is (the window's "show all": always). Default: nothing to say.</summary>
    public BugInfo InspectBug(int body)
    {
        if (_w is null) return default; var i = SlotOf(body); if (i < 0) return default; ref readonly var b = ref _b[i]; if (b.Side != Side.Bugs || b.Act == Act.Dead || b.Gone || Viewer != Side.Bugs && !ShowAllNow && !_w.Sight.Watched(b.X, b.Z)) return default; /* v0.2.1: the bugs' own player knows every bug of theirs */
        var t = _task[i].Duty; var h = (uint)b.Group < (uint)_houses.Length ? _houses[b.Group] : null; var e = Errand(i);
        // v0.1.3 review: at a man or striking is fighting whatever its job; only hit (no man of ours at hand), a carrier still carries and one falling back still falls back.
        var fights = b.Threat >= 0 || b.Target >= 0 || b.Act is Act.Strike or Act.Fire or Act.Throw; var hit = b.Hurt > 0;
        var doing = b.Role == Role.Chrism && PatientOf(i) >= 0 ? BugTreats : e is ErrandRun or ErrandRegroup ? BugRuns : /* v0.3.1 (v031-regroup): running to the household it joined */ e == ErrandDig || b.Act == Act.Burrow ? BugBurrows : b.Act == Act.Emerge ? BugRises : fights ? BugFights : t == Duty.Build ? BugBuilds : t == Duty.Carry || b.Carries >= 0 ? BugCarries : t == Duty.Fetch ? BugWorks
            : t is Duty.Back or Duty.Leave || h is { Plan: Plan.Back } ? BugFallsBack : hit ? BugFights : t == Duty.Attack || h is { Plan: Plan.Attack } ? BugAttacks : BugRests;
        SalvageDoing(i, e, ref doing); SummonDoing(i, e, h, ref doing); // v0.3.2 (contract): v032-field, v032-bugs (BattleSim.V032.cs)
        LychDoing(i, e, ref doing); HillDoing(i, ref doing); FlyerDoing(i, ref doing); // v0.3.3 (contract): v033-pit, v033-hill, v033-bomber (BattleSim.V033.cs)
        if (_b[i].Role == Role.Snuffer) SnufferDoing(i, ref doing); // v0.3.10 (contract; v0310-rocket-bug)
        HiveDoing034(i, e, ref doing); // v0.3.4 (v034-hive): a Biter stripping our iron, a Mason mending (BattleSim.War.Strip.cs)
        return new BugInfo(b.Kind, Math.Clamp(b.Hp / MathF.Max(0.01f, b.Full), 0, 1), doing);
    }

    /// <summary>Messengers running now, for the Listening Posts and tests: their bodies (at most into's length).</summary>
    internal int RunningMessengers(Span<int> into) { var n = 0; foreach (ref readonly var g in _hive.Messengers.AsSpan()) if (g.Kind != Messenger.None && n < into.Length) into[n++] = g.Body; return n; }
}
