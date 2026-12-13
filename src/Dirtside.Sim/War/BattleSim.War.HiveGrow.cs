using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive grows (TRACK "hive"). Each place is a whole: a psy tower, a dig on a field, gardens, a burrow and its own nests. A place raises nests while it has room and the Hive can pay
// for them: nothing comes from nothing. When every place is full and food is left, a nest walks out to the richest field it can reach and raises the next place there.
// Workers dig, fill baskets and carry them to their burrow; carriers fetch the dead of both sides, and part of their price comes back. Every second, one thread; the workers' own steps: Toils, any thread.
public sealed partial class BattleSim
{
    private HivePlace? HomePlace(Household h) { var k = (uint)h.I < (uint)_hive.PlaceOf.Length ? _hive.PlaceOf[h.I] : -1; return (uint)k < (uint)_hive.Places.Count ? _hive.Places[k] : null; }

    /// <summary>A nest's own spot at its place, where it waits.</summary>
    private (float, float) HomeSpot(Household h)
    {
        var w = _w!; var k = (uint)h.I < (uint)_hive.PlaceOf.Length ? _hive.PlaceOf[h.I] : -1; var p = (uint)k < (uint)_hive.Places.Count ? _hive.Places[k] : null; float x = p?.X ?? w.Hive.X, z = p?.Z ?? w.Hive.Z;
        var a = h.I * 2.39996f; var r = k <= 0 ? 110 + h.I % 6 * 40 : 60 + h.I % 4 * 26; var edge = _g.Half - 40; var off = Calm() ? _d.Hive.Spare : 200; float px = 0, pz = 0;
        // Not beside our buildings it knows of (v0.1.2: what its place knows, never where they truly are): in the calm at the start not within hive.spare, later not within 200 m. Round the place until it fits, else the nearest ring.
        var who = k <= 0 ? TheHive : k; for (var n = 0; n < 12; n++) { var b = a + n * 0.524f; var rr = n < 6 ? r : 100; px = Math.Clamp(x + rr * MathF.Cos(b), -edge, edge); pz = Math.Clamp(z + rr * MathF.Sin(b), -edge, edge); if (!NearOurs(who, px, pz, off)) break; } return (px, pz);
    }

    /// <summary>Home to its own spot. Here (v0.1.2): the nest or its colony decides it, no messenger needed; otherwise the Hive's word, carried by a Psybug out of its circle.</summary>
    private void GoHome(Household h, bool here = false) { if (h.Able == 0 && !Hides(h.I)) return; var (x, z) = HomeSpot(h); DecideAs(h, new Told(OrderKind.Move, 0, x, z), here); SetDoing(h.I, HiveMind.Home); }
    private void SetDoing(int i, byte doing) { _hive.Doing[i] = doing; _hive.Since[i] = _tick; _houses[i].Because = WhyDoing(doing); /* v039-think */ }

    /// <summary>The first tick of a war: the Hive's own place with what stands round it, and every nest belongs to it.</summary>
    private void BeginHive()
    {
        var w = _w!; var m = _hive; var n = _houses.Length; m.PlaceOf = new int[n]; m.Cut = new int[n]; m.Since = new int[n]; m.Doing = new byte[n]; m.Wild = new bool[n]; m.Deep = new bool[n]; m.Leg = new int[n]; Array.Fill(m.PlaceOf, -1); Array.Fill(m.Cut, -1);
        SizeMind(); // v0.1.2 (bugs W1): what it knows (empty: it has seen nothing of us yet), messengers, mailboxes, tunnels, clocks (BattleSim.War.HiveMail.cs)
        var home = new HivePlace { X = w.Hive.X, Z = w.Hive.Z, Room = _d.Hive.Home, State = HivePlace.Standing, Founded = _tick, Field = -1, LastRaise = _tick }; m.Places.Add(home);
        foreach (var s in w.Buildings) { if (s.Side != Side.Bugs || s.Ruin || Vector2.Distance(new(s.X, s.Z), new(w.Hive.X, w.Hive.Z)) > 400) continue; var d = KindOf(s).Does; if (d == Purpose.Mine && home.Pit is null) { home.Pit = s; home.Field = s.Patch; } else if (d == Purpose.Farm) { if (home.Garden is null) home.Garden = s; else home.Garden2 ??= s; } }
        foreach (var h in _houses) if (h.Used > 0 && Vector2.Distance(new(h.X, h.Z), new(w.Hive.X, w.Hive.Z)) < _d.Hive.Link) { m.PlaceOf[h.I] = 0; /* those put down elsewhere by a cheat are not the Hive's */ for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Act != Act.Dead) m.Grown[_b[i].Shell]++; }
        m.LastSpread = _tick; m.NextScout = 0; Think($"Landed beside us: {CountBugs()} bugs at home, room for {_d.Hive.Home}", w.Hive.X, w.Hive.Z);
        if (PersonBugs) { w.WokenAt = 0; m.Known |= 1UL << (int)Lesson.Smoke; m.Learning = -1; Think("A person plays the Hive: the war is on from the landing", w.Hive.X, w.Hive.Z); } // v0.2.1: no sleeping Hive waiting to be stung (no Lost(): nothing of ours happened); smoke is known
    }

    private int CountBugs() { var n = 0; foreach (var h in _houses) if (h.Used > 0) n += h.Able; return n; }

    /// <summary>Once a second: how many each place feeds; nests without a place go to the nearest; a place whose tower, dig and nests are all gone is lost.</summary>
    private void CountHive()
    {
        var m = _hive; foreach (var p in m.Places) { p.Bugs = 0; p.Nests = 0; } if (_still.Length != _houses.Length) _still = new bool[_houses.Length]; // v0.3.7 (pace, S1): made once
        foreach (var h in _houses)
        {
            var i = h.I; m.Deep[i] = false; _still[i] = false; if (h.Able == 0 && h.Used > 0 && Held(i)) { if (m.PlaceOf[i] >= 0) { var hp = m.Places[m.PlaceOf[i]]; hp.Bugs += BelowIn(i); hp.Nests++; } continue; } // Build 4: underground in a tunnel, away, not dead
            if (h.Used == 0 || h.Able == 0) { if (m.PlaceOf[i] >= 0 && h.Used == 0 || h.Able == 0 && Empty(h.First, h.Count)) { LeaveAttack(i); m.PlaceOf[i] = -1; m.Doing[i] = HiveMind.Home; m.Wild[i] = false; m.Cut[i] = -1; if (i < m.Held.Length) m.Held[i] = false; if (i < m.RegroupTo.Length) m.RegroupTo[i] = -1; /* v0.3.1 (v031-regroup) */ } continue; }
            // A nest without a place was put down by a cheat: it isn't the Hive's to command. One whose place was lost goes to the nearest other.
            if (m.PlaceOf[i] >= 0 && m.Places[m.PlaceOf[i]].State == HivePlace.Lost) { m.PlaceOf[i] = NearestPlace(h.X, h.Z); if (m.Doing[i] == HiveMind.Home && m.PlaceOf[i] >= 0 && !SwarmLeaves(h)) GoHome(h, true); }
            if (m.PlaceOf[i] >= 0) { var p = m.Places[m.PlaceOf[i]]; p.Bugs += h.Able + BelowIn(i); /* v0.3.10 (v0310-minds): and those of it that are in a hole */ if (m.Doing[i] != HiveMind.Watching) p.Nests++; } // v0.1.1: its watchers out on the hills don't hold a place
            m.Deep[i] = !h.Awake && h.Plan == Plan.Mass && MessengersOf(i) == 0 && m.InTunnel[i] == 0 /* v0.1.2: one of it is out running, or in a tunnel */ && !m.Wild[i] && (_tick - h.Since) * Dt > 30 && _tick - h.StungAt > 600 && (h.X - h.MassX) * (h.X - h.MassX) + (h.Z - h.MassZ) * (h.Z - h.MassZ) < 40 * 40 && m.Doing[i] == HiveMind.Home && !OursWithin(h.X, h.Z, 3);
            if (m.Deep[i] && AllAsleep(h)) { _still[i] = true; for (var j = h.First; j < h.First + h.Count; j++) _hashCell[j] = -1; } // v0.3.7 (pace, S1): out of the table from now, as the snapshot would have put them
        }
        for (var k = 1; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; if (p.Nests == 0 && (p.Tower is null || p.Tower.Ruin) && (p.Pit is null || p.Pit.Ruin)) { p.State = HivePlace.Lost; _rec.PlacesLost++; /* v0.3.6 (v036-bughand, D24) */ Think("Lost a place: its tower, dig and nests are gone", p.X, p.Z); ColonyLost(p); /* v0.1.1: every place but the Hive's own is a colony */ }
        }
    }

    /// <summary>Somebody or something of ours in the 256 m squares this many round the place: three is at least 768 m, beyond the reach of every gun of ours.</summary>
    private bool OursWithin(float x, float z, int r)
    {
        var q = _w!.Squares; int cx = Math.Clamp((int)((x + _g.Half) / Squares.Size), 0, q.Side - 1), cz = Math.Clamp((int)((z + _g.Half) / Squares.Size), 0, q.Side - 1);
        for (var j = Math.Max(0, cz - r); j <= Math.Min(q.Side - 1, cz + r); j++) for (var k = Math.Max(0, cx - r); k <= Math.Min(q.Side - 1, cx + r); k++) if ((q.Who(j * q.Side + k) & Squares.Ours) != 0) return true; return false;
    }

    /// <summary>v0.3.7 (pace, S1; Songs of Syx's idea, our own code): by nest, deep asleep with every one of it asleep (none in a room, none at a duty or an errand, none coming up out
    /// of a hole, none in a burrow waiting to come out): the whole nest is left out of the snapshot, the table and the bodies' step as one block (<see cref="Skipped"/>), not visited
    /// body by body to learn it sleeps. Worked out once a second with Deep, and read only with Deep, so every wake (each clears Deep) ends it at once; where the Hive hands one of
    /// it work, <see cref="Stir"/> ends it too (a hand-out missed there waits at most the second until the next count). Shown as before (Show is not skipped).</summary>
    [Save.Made("worked out once a second")] private bool[] _still = [];
    /// <summary>v0.3.7 (pace, S1): the nest of slot h is skipped as one block now. Any thread (reads only).</summary>
    private bool Slept(int h) => (uint)h < (uint)_still.Length && _still[h] && _hive.Deep[h] && !Frozen(Side.Bugs);
    /// <summary>v0.3.7 (pace, S1): every slot of the nest would be passed over body by body anyway (the same tests the step, the snapshot and the table make). One thread, once a second.</summary>
    private bool AllAsleep(Household h)
    {
        if (h.Used == 0) return false;
        for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Gone) { if (b.Under > 0) return false; continue; } if (i >= h.First + h.Used || b.Where == WhereIs.Room || Rises(b) || !DeepAsleep(i, b)) return false; }
        return true;
    }
    /// <summary>v0.3.7 (pace, S1): one of a nest is handed work (a duty, an errand, a patient): its nest is stepped body by body again from now on.</summary>
    private void Stir(int i) { if ((uint)i < (uint)_b.Length && _b[i].Side == Side.Bugs && (uint)_b[i].Group < (uint)_still.Length) _still[_b[i].Group] = false; }

    /// <summary>A body of a nest deep asleep that isn't at work: nothing to step, copy or meet. Any thread (reads only).</summary>
    private bool DeepAsleep(int i, in Body b) => b.Side == Side.Bugs && (b.Where == WhereIs.Room ? Resting(i, b) : (uint)b.Group < (uint)_hive.Deep.Length && _hive.Deep[b.Group] && b.Hurt <= 0 && _task[i].Duty is not (Duty.Fetch or Duty.Carry or Duty.Build or Duty.Heal /* v0.3.5 (v035-bugs review): a Mason healing a crater works on in a sleeping nest */) && Errand(i) == ErrandNone && !(b.Role == Role.Chrism && ChrismBusy(i))); // v0.3.1 (v031-medbug): a Medbug tending or filling works on in a sleeping nest
    /// <summary>v0.1.2 (rooms W4, B17 critic): a resident inside a Warren (or a Hive guard) counts as deep asleep while none of ours has stirred its building: nothing to step, copy or meet
    /// (its nest waking pours it out, on the one thread). Any thread (reads only).</summary>
    private bool Resting(int i, in Body b) { var at = i < _rmAt.Length ? _rmAt[i] - 1 : -1; return (uint)at < (uint)_rooms.Length && _rooms[at] is { Stirred: false } && b.Hurt <= 0 && b.Act != Act.Dead; }

    private int NearestPlace(float x, float z, bool notHive = false) { var best = -1; var bd = float.MaxValue; for (var k = notHive ? 1 : 0; /* v0.3.9 (v039-households): place 0 is the Hive, left out when it has fallen */ k < _hive.Places.Count; k++) { var p = _hive.Places[k]; if (p.State != HivePlace.Standing) continue; var d = (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z); if (d < bd) { bd = d; best = k; } } return best; }

    private BattleData.MakeData? NestMake() { foreach (var m in _d.Makes) if (m.Made == Made.Nest) return m; return null; }

    /// <summary>Once a second: a party that has arrived raises its place; a place with room raises a nest, paid for; when all are full and food is left, a nest walks out to found the next.</summary>
    private void GrowHive()
    {
        var w = _w!; var m = _hive; if (w.Hive.Ruin) return; var hd = _d.Hive; var size = _d.Household.Size; var nest = NestMake(); if (nest is null) return;
        for (var k = 1; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.State == HivePlace.Going) Found(p, k); else if (p.State == HivePlace.Standing) Mend(p, k); }
        if (_tick % 12000 == 9 && !PersonBugs) Lean(); // v0.2.1: the person picks shells
        var total = 0; foreach (var p in m.Places) if (p.State == HivePlace.Standing) total += p.Bugs;
        if (PersonBugs) { RaiseQueued(total, size, nest); return; } // v0.2.1: only what the person asked for, at once (War/BattleSim.War.BugHand.cs); no spreading of its own
        { var raised = false; HillGrow(0, ref raised); if (raised || SnufferGrow() /* v0.3.10 (v0310-rocket-bug) */) { Spread(total, size); return; } } // v0.3.3 (contract; v033-hill): a Verger household at the Great Comb, before the ordinary raise
        // One nest a second at most, the places in turn; a new place only once its burrow stands. Each raise is a decision: it waits hive.delay once it could be made.
        var n = m.Places.Count; var from = (int)(_tick / 20 % n); for (var j = 0; j < n; j++)
        {
            var k = (from + j) % n; var p = m.Places[k]; var can = p.State == HivePlace.Standing && (k == 0 || p.Den is { Stands: true }) && p.Bugs + size <= p.Room && total + size <= hd.Most && (_tick - p.LastRaise) * Dt >= nest.Seconds && CanPay(Side.Bugs, nest.Cost) && !SnufferSaves(nest.Cost) /* v0.3.10 (v0310-minds): bombed, it saves for a Rocket bug a while */;
            if (!Noticed(RaiseClock + k, can)) continue;
            var at = FreeHouse(); if (at < 0) break; var spot = SpotFor(k, at); Pay(Side.Bugs, nest.Cost); var seam = SeamFor(); var got = RaiseNest(size, seam, spot.X, spot.Y, k == 0 ? -1 : p.Burrow); if (got < 0) { PayBack(Side.Bugs, nest.Cost); break; }
            var h = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = k; // an order decided for the dead nest that had this slot is not this one's
            SetDoing(got, HiveMind.Home); m.Wild[got] = false; m.Cut[got] = -1; if (PlaceAwake(got)) h.Awake = true; /* v0.1.1: born at a woken colony */ p.LastRaise = _tick; p.Bugs += h.Able; p.Nests++; m.Raised++; m.PaidNests++; for (var i = h.First; i < h.First + h.Used; i++) m.Grown[_b[i].Shell]++; break;
        }
        Spread(total, size);
    }

    /// <summary>Where a new nest of a place stands at first: its own spot.</summary>
    private Vector2 SpotFor(int place, int house) { var was = _hive.PlaceOf[house]; _hive.PlaceOf[house] = place; var (x, z) = HomeSpot(_houses[house]); _hive.PlaceOf[house] = was; return new(x, z); }

    private void Spread(int total, int size)
    {
        var w = _w!; var m = _hive; var hd = _d.Hive; if ((_tick - m.LastSpread) * Dt < hd.Spread || total + size > hd.Most || m.Places.Count >= PlacesOpen) return; // v0.1.2 (B9 critic 4): hive.json places
        var full = true; foreach (var p in m.Places) { if (p.State == HivePlace.Going) return; if (p.State == HivePlace.Standing && p.Bugs < p.Room * hd.Full) full = false; }
        if (!full && Starved() == Good.None) return; // not full, and nothing its nests need is lacking
        var price = PlaceCost(); if (Stored(Side.Bugs, Good.Food) < price.Food + (NestMake()?.Cost.Food ?? 0)) return;
        var field = ChooseField(out var parent); m.LastSpread = _tick; if (field < 0) { Think("Full, but no field it can reach is free", w.Hive.X, w.Hive.Z); return; }
        Household? party = null; foreach (var h in _houses) if (h.Used > 0 && h.Able > 20 && m.PlaceOf[h.I] == parent && m.Doing[h.I] == HiveMind.Home && !m.Wild[h.I] && h.Plan != Plan.Attack && !KeptOut(h) /* v0.3.3 (contract): a flight or a Verger household is never picked for this (KeptOut) */) { party = h; break; } if (party is null) return;
        var o = w.Planet.Patches[field]; var place = new HivePlace { Field = field, X = o.X, Z = o.Z, Room = NestsFor(o.Full) * size /* v0.1.1 (A6.2): its size follows its field */, State = HivePlace.Going, Party = party.I, Founded = _tick }; m.Places.Add(place); SetDoing(party.I, HiveMind.Founding); Decide(party, new Told(OrderKind.Move, 0, o.X, o.Z));
        var from = m.Places[parent]; Think($"Full and food left: a nest walks out to raise a new place on the {NameOf(o.Good).ToLowerInvariant()} field {Vector2.Distance(new(from.X, from.Z), new(o.X, o.Z)) / 1000:F1} km away", o.X, o.Z);
    }

    /// <summary>An ore its nests need that no place of it digs, while it has too little for three nests; None: there is none.</summary>
    private Good Starved()
    {
        if (NestMake() is not { } nest) return Good.None; foreach (var g in (ReadOnlySpan<Good>)[Good.Coal, Good.Copper, Good.Iron]) { if (nest.Cost[g] <= 0 || Stored(Side.Bugs, g) >= nest.Cost[g] * 3) continue; if (!Digs(g)) return g; } return Good.None;
    }
    private bool Digs(Good g) { foreach (var p in _hive.Places) if (p.State == HivePlace.Standing && p.Pit is { Ruin: false } pit && pit.Patch >= 0 && _w!.Planet.Patches[pit.Patch] is { Left: > 0 } o && o.Good == g) return true; return false; }

    private Cost PlaceCost() { var c = new Cost(); foreach (var name in (ReadOnlySpan<string>)["psy_tower", "hive_pit", "hive_garden", "hive_garden", "bug_burrow"]) { var k = BuildingKind(name); if (k >= 0) { var d = _d.Buildings[k].Cost; c = new Cost(c.Iron + d.Iron, c.Copper + d.Copper, c.Coal + d.Coal, c.Food + d.Food); } } return c; }

    /// <summary>The richest free field it knows of (<see cref="Patch.FoundBugs"/>) that its places can reach, weighed by what it is short of. Not one it knows we hold, and in the calm at the start, not near us at all. Parent: the place nearest to it.</summary>
    private int ChooseField(out int parent)
    {
        var w = _w!; var m = _hive; var hd = _d.Hive; parent = -1; var best = -1; var bs = 0f; var calm = _tick * Dt < hd.Grace * 60; var keepOff = calm ? hd.Spare : 400;
        float iron = Stored(Side.Bugs, Good.Iron), copper = Stored(Side.Bugs, Good.Copper), coal = Stored(Side.Bugs, Good.Coal); var lacks = Starved();
        for (var f = 0; f < w.Planet.Patches.Length; f++)
        {
            var o = w.Planet.Patches[f]; if (o.Left <= 0 || !o.FoundBugs || !o.Eaten /* v0.3.4 (contract; v034-stores): never stone */ || m.Refused.Contains(f)) continue; var taken = false; foreach (var p in m.Places) if (p.State != HivePlace.Lost && (p.Field == f || (p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z) < 600 * 600)) { taken = true; break; } if (taken) continue;
            if (NearOurs(TheHive, o.X, o.Z, keepOff)) continue; // v0.1.2: what it knows, calm or not
            var near = -1; var nd = float.MaxValue; for (var k = 0; k < m.Places.Count; k++) { var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var d = Vector2.Distance(new(p.X, p.Z), new(o.X, o.Z)); if (d < nd) { nd = d; near = k; } } if (near < 0 || nd > hd.Reach) continue;
            var short_ = o.Good switch { Good.Iron => 1 - iron / 400, Good.Copper => 1 - copper / 150, Good.Coal => 1 - coal / 150, _ => 0 }; var score = o.Left * (1 + 2 * MathF.Max(0, short_)) * (o.Good == lacks ? 10 : Digs(o.Good) ? 0.7f : 1.3f) / (1 + nd / 2000);
            if (score > bs) { bs = score; best = f; parent = near; }
        }
        return best;
    }

    /// <summary>A party has come to its field: burrow, dig, psy tower and gardens, as far as the Hive can pay. Then its nest lives there.</summary>
    private void Found(HivePlace p, int index)
    {
        var w = _w!; var m = _hive; var h = _houses[p.Party]; if (h.Able == 0 && h.Used > 0 && Held(h.I)) return; /* v0.3.10 (v0310-minds): underground, not lost */ if (h.Able == 0 || m.PlaceOf[h.I] < 0 || m.Wild[h.I]) { p.State = HivePlace.Lost; Think("The nest that went to raise a new place was lost on the way", p.X, p.Z); return; }
        // There, or as near as it gets: it stood still for two minutes within 400 m. Stuck further off (a river, a cliff), the field is given up.
        if ((h.X - p.PartyX) * (h.X - p.PartyX) + (h.Z - p.PartyZ) * (h.Z - p.PartyZ) > 30 * 30 || p.PartyAt == 0) { p.PartyX = h.X; p.PartyZ = h.Z; p.PartyAt = _tick; }
        var far = Vector2.Distance(new(h.X, h.Z), new(p.X, p.Z)); var still = (_tick - p.PartyAt) * Dt > 120;
        if (far > 90 && !(still && far < 400)) { Noticed(FoundClock + index, false); if (still && (_tick - p.PartyAt) * Dt > 600 || (_tick - p.Founded) * Dt > 3 * 3600) { p.State = HivePlace.Lost; _hive.Refused.Add(p.Field); GoHome(h, true); Think("The nest sent to a new field could not get there: it comes home", h.X, h.Z); } return; }
        int burrowKind = BuildingKind("bug_burrow"), pitKind = BuildingKind("hive_pit"); if (burrowKind < 0 || pitKind < 0) return; var bc = _d.Buildings[burrowKind].Cost; var pc = _d.Buildings[pitKind].Cost;
        if (PersonBugs) { var tk = BuildingKind("psy_tower"); var tc = tk >= 0 ? _d.Buildings[tk].Cost : default; if (!CanPay(Side.Bugs, new Cost(bc.Iron + tc.Iron, bc.Copper + tc.Copper, bc.Coal + tc.Coal, bc.Food + tc.Food))) return; } // v0.2.1: the person's founding: at once, its burrow and psy tower paid together; it waits while they can't be
        else if (!Noticed(FoundClock + index, CanPay(Side.Bugs, new Cost(bc.Iron + pc.Iron, bc.Copper + pc.Copper, bc.Coal + pc.Coal, bc.Food + pc.Food)))) return; // there and able to pay: it decides, after hive.delay
        var o = w.Planet.Patches[p.Field]; var parent = m.Places[NearestPlace(o.X, o.Z) is >= 0 and var q ? q : 0]; var back = MathF.Atan2(parent.X - o.X, parent.Z - o.Z);
        if (!Spot(burrowKind, o.X, o.Z, back, 45, 110, out var bx, out var bz) && !Spot(burrowKind, h.X, h.Z, back, 10, 80, out bx, out bz)) { p.State = HivePlace.Lost; _hive.Refused.Add(p.Field); GoHome(h, true); Think("No room to dig a burrow at the new field", o.X, o.Z); return; }
        Pay(Side.Bugs, bc); var yaw = MathF.Atan2(bx - o.X, bz - o.Z); var burrow = DigDen(bx, bz, yaw, out var den); if (burrow < 0) { PayBack(Side.Bugs, bc); return; } m.PaidPlaces++;
        p.Burrow = burrow; p.Den = den; p.X = bx; p.Z = bz; p.State = HivePlace.Standing; p.Founded = _tick; p.LastRaise = _tick; m.ColoniesMade++; _rec.PlacesGrown++; /* v0.3.6 (v036-bughand, D24) */ /* v0.1.1: a colony too */ Mend(p, index);
        if (PersonBugs) { p.Tower = Raise("psy_tower", p.X, p.Z, 25, 60) ?? p.Tower; if (h.I < m.Held.Length) m.Held[h.I] = false; } // v0.2.1: its link rises with it (pits and gardens are the person's); the party is the colony's now
        h.Burrow = burrow; h.HomeX = _burrows[burrow].MouthX; h.HomeZ = _burrows[burrow].MouthZ; m.PlaceOf[h.I] = index; GoHome(h, true);
        Think($"A new place on the {NameOf(o.Good).ToLowerInvariant()} field: its burrow, dig, psy tower and gardens rising. Nests once the burrow stands", bx, bz);
    }

    /// <summary>What a place lacks is raised again when the Hive can pay: the dig, the psy tower, the gardens. A decision: it waits hive.delay once something is lacking.</summary>
    private void Mend(HivePlace p, int k)
    {
        var w = _w!; var o = p.Field >= 0 ? w.Planet.Patches[p.Field] : null; var hive = p == _hive.Places[0];
        if (PersonBugs) { if (!hive && p.Warren is null && p.Den is { Stands: true }) p.Warren = RaiseWarren(p); return; } // v0.2.1: the person grows pits, gardens and towers; a colony's home grows by itself, once
        var lacks = (p.Pit is null || p.Pit.Ruin) && o is { Left: > 0 } || !hive && (p.Tower is null || p.Tower.Ruin) || p.Garden is null || p.Garden.Ruin || !hive && (p.Garden2 is null || p.Garden2.Ruin);
        if (!Noticed(MendClock + k, lacks)) return; if ((_tick / 20) % 10 != 0 && p.Pit is not null && p.Tower is not null) return;
        // v0.3.4 (v034-hive, B15): a fallen work that left a husk is grown again on it, for husk.share of its price, half grown (RaiseOn); else a new one as before
        if ((p.Pit is null || p.Pit.Ruin) && o is { Left: > 0 }) p.Pit = RaiseOn(p.Pit) ?? Raise("hive_pit", o.X, o.Z, 0, MathF.Min(o.Radius, 40)) ?? p.Pit;
        if (!hive && (p.Tower is null || p.Tower.Ruin)) p.Tower = RaiseOn(p.Tower) ?? Raise("psy_tower", p.X, p.Z, 25, 60) ?? p.Tower;
        if (p.Garden is null || p.Garden.Ruin) p.Garden = RaiseOn(p.Garden) ?? Raise("hive_garden", p.X, p.Z, 40, 110) ?? p.Garden;
        if (!hive && (p.Garden2 is null || p.Garden2.Ruin)) p.Garden2 = RaiseOn(p.Garden2) ?? Raise("hive_garden", p.X, p.Z, 40, 110) ?? p.Garden2;
        if (!hive && p.Warren is null && p.Den is { Stands: true }) p.Warren = RaiseWarren(p); // v0.1.2 (rooms W4, the owner): a new colony grows one Warren, once
        HiveRidges(p, k); // v0.3.4 (contract; v034-walls): a threatened place grows its ridges (the computer Hive only)
    }

    /// <summary>v0.1.2 (rooms W4): a low Warren as an outline beside a colony founded in the war; its Builder bugs grow it like any bug work. Null: no spot.</summary>
    private Structure? RaiseWarren(HivePlace p)
    {
        var kind = BuildingKind("warren_low"); if (kind < 0) return null; var ring = St.Ring is { Length: 2 } r ? r : [40f, 140f]; var placed = new List<Vector2>(); foreach (var s in _w!.Buildings) if (!s.Ruin && KindOf(s).Name.StartsWith("warren_", StringComparison.Ordinal)) placed.Add(new(s.X, s.Z));
        for (var n = 0; n < 24; n++) { var a = (_tick * 0.37f + n * 2.39996f) % MathF.Tau; var rr = ring[0] + (ring[1] - ring[0]) * (n % 6) / 5f; float x = p.X + MathF.Sin(a) * rr, z = p.Z + MathF.Cos(a) * rr; if (!WarrenFits(kind, x, z, a, placed)) continue; return Place(kind, x, z, a, 0); }
        return null;
    }

    /// <summary>A building of the Hive, paid for, as an outline that rises by itself. Null: no room or nothing to pay with.</summary>
    private Structure? Raise(string name, float x, float z, float near, float far)
    {
        var kind = BuildingKind(name); if (kind < 0) return null; var cost = _d.Buildings[kind].Cost; if (!CanPay(Side.Bugs, cost) || !Spot(kind, x, z, (_tick % 628) / 100f, near, far, out var px, out var pz)) return null;
        Pay(Side.Bugs, cost); var s = Place(kind, px, pz, MathF.Atan2(px - x, pz - z), 0); if (s is null) PayBack(Side.Bugs, cost); else _hive.PaidPlaces++; return s;
    }

    /// <summary>A free spot for a building between near and far metres from x, z, the first tries towards a.</summary>
    private bool Spot(int kind, float x, float z, float a, float near, float far, out float px, out float pz)
    {
        for (var r = near; r <= far; r += MathF.Max(8, (far - near) / 4)) for (var n = 0; n < 12; n++)
        {
            var b = a + (n % 2 == 0 ? 1 : -1) * (n + 1) / 2 * 0.52f; px = x + r * MathF.Sin(b); pz = z + r * MathF.Cos(b); if (CanBuild(new Told(OrderKind.Build, -1, px, pz, px + MathF.Sin(b), pz + MathF.Cos(b), What: kind), -1).Can) return true; // v0.2.1: the inner rules: the Hive's own growing never meets the person's
        }
        px = pz = 0; return false;
    }

    // ---- The arms race, the smallest: new nests lean towards the shell that has done best against what killed most of theirs (hive.change; 0: never).

    private int SeamFor() { var seam = SeamOf(_dice.Below(64)); if (_hive.Lean >= 0 && _d.Hive.Change > 0 && _dice.Chance(_d.Hive.Change)) seam = _hive.Lean; return seam; }

    private static readonly string[] Killers = ["rifles and machine guns", "shells and grenades", "blades, fire and anything else"];

    /// <summary>Every ten minutes: of what killed most of its own, which shell lost the least share of those who wore it.</summary>
    private void Lean()
    {
        var m = _hive; if (_d.Hive.Change <= 0) { m.Lean = -1; return; } var by = -1; long most = 0, all = 0; for (var c = 0; c < 3; c++) { long n = 0; for (var s = 0; s < 16; s++) n += m.Killed[c, s]; all += n; if (n > most) { most = n; by = c; } } if (all < 200 || by < 0) return;
        var best = -1; var rate = double.MaxValue; for (var n = 0; n < _d.Household.Seams.Length; n++) { var s = SeamOf(n); if (s <= 0 || s >= 16 || m.Grown[s] < 250) continue; var r = m.Killed[by, s] / (double)m.Grown[s]; if (r < rate) { rate = r; best = s; } }
        if (best < 0 || best == m.Lean) return; m.Lean = best; var w = _w!; Think($"New nests lean towards the {_d.Shells[best].Name} shell: {Killers[by]} killed most of ours, and of those who wore it they killed the fewest ({rate * 100:F0}%)", w.Hive.X, w.Hive.Z);
    }

    // ---- Work: digging, baskets, sap, and the dead.

    private bool Worker(in Body b) => b.Role == Role.Porter || b.Role == Role.Swarm && b.Slot * 37 % 100 < _d.Hive.Workers * 100;

    /// <summary>Once a second: every worker at home that has nothing to do is given something: the dead first, then a basket at the fullest dig or garden of its place.</summary>
    private void WorkHive()
    {
        var w = _w!; var m = _hive; if (w.Hive.Ruin) return; if ((_tick / 20) % 5 == 0) FindDead(); Prune();
        foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || m.Wild[h.I] || m.PlaceOf[h.I] < 0 || RegroupOf(h.I) >= 0) continue; /* v0.3.1 (v031-regroup): no new work while its bugs are joining another */ var p = m.Places[m.PlaceOf[h.I]]; if (p.State != HivePlace.Standing) continue; var home = m.Doing[h.I] == HiveMind.Home && h.Plan != Plan.Attack; var who = m.PlaceOf[h.I] == 0 ? TheHive : m.PlaceOf[h.I];
            for (var i = h.First; i < h.First + h.Used; i++)
            {
                ref var b = ref _b[i]; if (!b.Able || b.Riding || !Worker(b) || b.Role != Role.Porter && !home) continue; ref var t = ref _task[i];
                if (t.Duty == Duty.Carry && t.Other >= 0 && b.Carries < 0 && Fetchable(_b[t.Other]) && !MayCarry(t.Other)) { t.Duty = Duty.Rest; t.Other = -1; } // a fight came near: it waits
                if (t.Duty == Duty.Carry && t.Other >= 0 && Fetchable(_b[t.Other])) continue; if (t.Duty == Duty.Carry && b.Carries >= 0) continue;
                if (t.Duty == Duty.Fetch && (b.Load != 0 || (uint)t.Other < (uint)w.Buildings.Count && Ours(p, w.Buildings[t.Other]) && (w.Buildings[t.Other].Stands || IsSpill(w.Buildings[t.Other])) /* v0.3.4 (v034-hive, B16) */ && (b.Wait <= 0 || HasGoods(w.Buildings[t.Other])) && !(Calm() && NearOurs(who, w.Buildings[t.Other].X, w.Buildings[t.Other].Z, _d.Hive.Spare)))) continue;
                if (Errand(i) != ErrandNone) continue; var dead = FreeDead(h, i, who); if (dead >= 0) { t = new Task { Duty = Duty.Carry, Other = _hive.Dead[dead], X = _b[_hive.Dead[dead]].X, Z = _b[_hive.Dead[dead]].Z, Node = -1 }; _hive.DeadBy[dead] = i; Stir(i); continue; }
                var src = Fullest(p, i, who); if (src is null) { if (t.Duty is Duty.Fetch or Duty.Carry) { t.Duty = Duty.Rest; t.Other = -1; } continue; } t = new Task { Duty = Duty.Fetch, Other = src.Slot, X = src.X, Z = src.Z, Node = -1 }; Stir(i);
            }
        }
    }

    /// <summary>The calm at the start: its carriers and new places keep hive.spare metres from our buildings.</summary>
    private bool Calm() => _tick * Dt < _d.Hive.Grace * 60;
    /// <summary>v0.1.2 (bugs W1, the owner: no cheating): something of ours stands within so far, as the reader knows it (never where they truly are).</summary>
    private bool NearOurs(int who, float x, float z, float far) => NearKnown(who, x, z, far);

    /// <summary>A dig or garden of this place (a nest that moved to a new place leaves the old one's work).</summary>
    private static bool Ours(HivePlace p, Structure s) => s == p.Pit || s == p.Garden || s == p.Garden2 || s == p.Garden3 || s == p.Garden4 || s == p.Cistern && s.Ruin; // v0.3.4 (v034-hive): the third and fourth gardens; a fallen Cistern's husk holds its spill

    private static bool HasGoods(Structure s) { for (var g = 1; g < WarState.Goods; g++) if (s.Has[g] > 0) return true; return false; }
    /// <summary>v0.3.4 (v034-hive, B25): what a Basket bug carries: hive.json loads.basket once the lesson "loads" (Wide baskets) is known, else hive.basket.</summary>
    private int Basket() => Knows(Lesson.Loads) ? Math.Max(1, _d.Loads.Basket) : _d.Hive.Basket;
    private Good GoodAt(Structure s) => KindOf(s).Does == Purpose.Farm ? Good.Food : s.Patch >= 0 ? _w!.Planet.Patches[s.Patch].Good : Good.Iron;

    /// <summary>The dig or garden of the place with the most to carry; workers are spread over them by their number.</summary>
    private Structure? Fullest(HivePlace p, int i, int who)
    {
        Structure? best = null; var bn = 0; var turn = i % 6; for (var k = 0; k < 6; k++) { var s = ((k + turn) % 6) switch { 0 => p.Pit, 1 => p.Garden, 2 => p.Garden2, 3 => p.Garden3, 4 => p.Garden4, _ => null }; if (s is null || !s.Stands || Calm() && NearOurs(who, s.X, s.Z, _d.Hive.Spare)) continue; var n = s.Has[(int)GoodAt(s)] + 1; if (n > bn) { bn = n; best = s; } } // v0.3.4 (v034-hive): six turns, the gardens 3 and 4
        if (SpillOf(p) is { } spill && (best is null || bn <= 1)) best = spill; return best; // v0.3.4 (v034-hive, B16): a fallen Cistern's spill lies in its husk to be dug again (only when the digs and gardens have nothing better)
    }

    /// <summary>Every five seconds: our dead lying anywhere join the list of the dead (its own are put there when they fall).</summary>
    private void FindDead() { var d = _hive.Dead; for (var i = 0; i < FirstBug && d.Count < 500; i++) { ref var b = ref _b[i]; if (Fetchable(b) && b.Marked && b.Carrier < 0 && b.Within < 0 && b.Role is not (Role.Driver or Role.Hand) && !d.Contains(i)) { d.Add(i); _hive.DeadBy.Add(-1); } } }
    private void Prune() { var d = _hive.Dead; var by = _hive.DeadBy; for (var k = d.Count - 1; k >= 0; k--) { ref var b = ref _b[d[k]]; if (!Fetchable(b)) { d.RemoveAt(k); by.RemoveAt(k); } else if (by[k] >= 0 && (_task[by[k]].Duty != Duty.Carry || _task[by[k]].Other != d[k] || !_b[by[k]].Able)) by[k] = -1; } }

    /// <summary>A body lying near this nest's burrow that nobody fetches yet, where nothing has been fired lately. In the calm at the start, not near us.</summary>
    private int FreeDead(Household h, int bearer, int who)
    {
        var w = _w!; var reach = _d.Hive.Fetch; var calm = _tick * Dt < _d.Hive.Grace * 60; var best = -1; var bd = reach * reach; var d = _hive.Dead;
        for (var k = 0; k < d.Count; k++)
        {
            if (_hive.DeadBy[k] >= 0) continue; ref var v = ref _b[d[k]]; if (v.Carrier >= 0) continue; float dx = v.X - h.HomeX, dz = v.Z - h.HomeZ, e = dx * dx + dz * dz; if (e >= bd || !QuietAt(v.X, v.Z) || !MayCarry(d[k])) continue; // never during a fight (the owner's rule)
            if (calm && NearOurs(who, v.X, v.Z, _d.Hive.Spare)) continue;
            bd = e; best = k;
        }
        return best;
    }

    /// <summary>One of theirs has died: what killed it, for the arms race; and it lies where carriers may fetch it. One thread.</summary>
    private void Fallen(int body)
    {
        var m = _hive; var t = Tally; var c = t.ByRounds != m.ByRounds ? 0 : t.ByBlast != m.ByBlast ? 1 : 2; m.ByRounds = t.ByRounds; m.ByBlast = t.ByBlast; m.ByBlade = t.ByBlade; m.Killed[c, _b[body].Shell & 15]++;
        // What it learns from: its melee (Blade and Shield bugs) of a nest that was attacking, killed by rounds or blasts.
        var g = _b[body].Group; if (c < 2 && _b[body].Role is Role.Swarm or Role.Shield && (uint)g < (uint)m.Doing.Length && (m.Doing[g] == HiveMind.Attacking || _houses[g].Plan == Plan.Attack)) m.MeleeLost++;
        if ((uint)g < (uint)m.CameOut.Length && (_tick - m.CameOut[g]) * Dt < Td.Lasts) m.BreachLost++; // v0.1.2: killed soon after coming out of a tunnel: what teaches it "beneath"
        if (m.Dead.Count < 500 && m.PlaceOf.Length > 0 && _b[body].Kind != BierKind && _b[body].Kind != VergerKind /* v0.3.3 (v033-hill): too big to carry home */) { m.Dead.Add(body); m.DeadBy.Add(-1); }
    }

    /// <summary>A bearer has come home with a body, theirs or ours: part of its price comes back. One thread.</summary>
    private void BroughtHome(int bearer, int body)
    {
        var w = _w!; var m = _hive; ref var v = ref _b[body]; var r = _d.Hive.Returns; m.BodiesHome++; /* v0.3.3 (contract; v033-ages): every body carried home, theirs or ours, counts toward its growth */ if (v.Side == Side.Bugs) { if (NestMake() is { } nest) { var each = r / MathF.Max(1, _d.Household.Size); for (var g = 1; g < WarState.Goods; g++) m.Owed[g] += nest.Cost[(Good)g] * each; } }
        else { m.Owed[(int)Good.Food] += 2 * r; m.Owed[(int)Good.Iron] += r; Taken(ref v); }
        PayOwed(); // v0.3.4 (v034-hive, B12): what comes back goes in only while there is room; the rest stays owed (BattleSim.War.Housing.cs)
        m.Points += v.Side == Side.Bugs ? Math.Max(0, Bp.PointsBug) : Math.Max(0, Bp.PointsHuman); // v0.2.1: lesson points for the person who plays the bugs (only a count in any other war)
        ref var t = ref _task[bearer]; t.Duty = Duty.Rest; t.Other = -1;
    }

    /// <summary>What a worker of the Hive is asked to do (its household's thinking, any thread). True: it keeps the job the Hive gave it.</summary>
    private bool Employs(Household h, int i, ref Body b, ref Task k)
    {
        if (Errand(i) != ErrandNone) return true; /* v0.1.2 (bugs W1): a messenger, a Tunnel bug digging, one out of a tunnel: on its own errand */ if (_hive.Wild.Length <= h.I || _hive.Wild[h.I]) return false; if (b.Role == Role.Mason && k.Duty is Duty.Build or Duty.Heal) return Employable(h); /* v0.3.5 (v035-bugs review): a healer at its crater too (BattleSim.War.Heal.cs) */ /* v0.1.1: a builder at its work (BattleSim.War.HiveOpen.cs) */ if (k.Duty is not (Duty.Fetch or Duty.Carry)) return false;
        return b.Role == Role.Porter || h.Plan is not (Plan.Attack or Plan.Back) && _hive.Doing[h.I] == HiveMind.Home;
    }

    /// <summary>One worker bug for one tick: to the dig or garden, a while at the face, a basket, home to the burrow (writes only itself and its deeds). True: that was its tick.</summary>
    private bool Toils(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, FxList fx)
    {
        if (t.Duty != Duty.Fetch) return false; var w = _w!; float tx, tz, stop;
        if (b.Load == 0)
        {
            if ((uint)t.Other >= (uint)w.Buildings.Count || w.Buildings[t.Other] is not { } s || !s.Stands && !IsSpill(s) /* v0.3.4 (v034-hive, B16): a Cistern's husk with its spill */) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return true; }
            // Each to its own spot round the dig or garden, so they don't queue at one corner.
            var d0 = KindOf(s); var r = MathF.Sqrt(d0.HalfWide * d0.HalfWide + d0.HalfDeep * d0.HalfDeep) + 1.5f; var a = MathF.Atan2(b.X - s.X, b.Z - s.Z); tx = s.X + r * MathF.Sin(a); tz = s.Z + r * MathF.Cos(a); stop = 1.5f; // on its own side: never round the building
        }
        else { var (hx, hz) = DropAt(h, b.X, b.Z); var a = i * 2.39996f; tx = hx + 2.5f * MathF.Sin(a); tz = hz + 2.5f * MathF.Cos(a); stop = 2f; } // v0.3.4 (v034-hive, B16): the nearer of its burrow and its place's Cistern
        float dx = tx - b.X, dz = tz - b.Z, d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz));
        if (d > stop && !(d < stop + 12 && b.Held > 0.8f)) /* in a crowd, nearly there is there */ { if (b.Held > 1 && b.Over <= 0) b.Over = 4; /* shut in by sleepers: over them */ float ux = dx / d, uz = dz / d, v = k.Walk * pace * (b.Load != 0 ? 0.85f : 1); Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, b.Load != 0 ? Act.Carry : Act.Walk); return true; }
        Move(i, ref b, 0, 0, false);
        if (b.Load != 0) { fx.Add(FxKind.Toil, i, -1); Do(ref b, Act.Idle); b.Wait = 1; return true; }
        // At the face: it digs or picks a while, then fills its basket.
        if (b.Act != Act.Work) { b.Work = 0; Do(ref b, Act.Work); b.Yaw = b.AimYaw = MathF.Atan2(dx, dz); if (b.Wait <= 0) b.Wait = _d.Hive.Dig * b.Dice.Range(0.8f, 1.2f); return true; }
        if (b.Wait > 0) return true; fx.Add(FxKind.Toil, i, t.Other); b.Wait = 1; return true;
    }

    /// <summary>A <see cref="FxKind.Toil"/> is carried out: a basket is filled at a dig or garden (B its place in the list), or emptied into the Hive at the burrow (B = -1). One thread.</summary>
    private void Toiled(in Fx f)
    {
        var w = _w!; ref var b = ref _b[f.A]; if (!b.Able) return;
        if (f.B >= 0)
        {
            if (b.Load != 0 || (uint)f.B >= (uint)w.Buildings.Count) return; var s = w.Buildings[f.B]; if (s.Side != Side.Bugs) { b.Wait = 3; return; } if (s.Ruin) { SpillTaken(f.A, ref b, s); return; } /* v0.3.4 (v034-hive, B16): a Cistern's husk */ if (!s.Stands) { b.Wait = 3; return; }
            var g = (int)GoodAt(s); var n = Math.Min(Basket(), s.Has[g]); if (n <= 0) { b.Wait = 5; Do(ref b, Act.Idle); return; } // v0.3.4 (v034-hive, B25): wide baskets once "loads" is known
            s.Has[g] -= n; b.Load = (byte)g; b.Many = (ushort)n; b.Wait = 0; Do(ref b, Act.Carry); return;
        }
        if (f.B <= -2) { StripLift(f.A, ref b, -2 - f.B); return; } // v0.3.4 (v034-hive, B15): a Biter lifts a load of our iron off a wreck or ruin (BattleSim.War.Strip.cs)
        if (b.Load == 0) return; if (!w.Hive.Ruin && w.Hive.Has[b.Load] >= BugRoom((Good)b.Load)) { b.Wait = 5; if (b.Act != Act.Idle) Do(ref b, Act.Idle); return; } // v0.3.4 (v034-hive, B12): the Hive's room is real: a full store, the basket waits
        if (!w.Hive.Ruin) { w.Hive.Has[b.Load] += b.Many; _hive.Delivered += b.Many; } b.Load = 0; b.Many = 0; b.Wait = 0; Do(ref b, Act.Walk);
        SalvageDelivered(f.A); // v0.3.2 (v032-field, G10): one of our mines, carried home, is iron in the Hive now (BattleSim.War.Mines.cs)
        StripDelivered(f.A); // v0.3.4 (v034-hive, B15): our iron stripped off a wreck or ruin, carried home (BattleSim.War.Strip.cs)
    }
}
