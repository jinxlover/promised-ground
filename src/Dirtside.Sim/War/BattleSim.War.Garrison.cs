using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Squads go into bunkers and board trucks by order (owner of this file: the bunkers track; items 7, 17 and 8's "go in and fill").
// A bunker holds one standard squad: a place for each man (war.json "ports": slits, two machine gun nests, two waiting places), a steel door at the back (-Z).
// Told in (Move or Attack, What 2), each man who fits is given a place at once (Structure.Men holds it for him), walks to the door and goes in, one every
// bunker.enterEach / 2 seconds; who doesn't fit takes cover behind it. Inside he stands at his place, out of the table of neighbours, so no blade or bite finds him:
// the bugs must break the bunker. He fires out through his port at bugs in its arc, the shot starting a little outside the wall. Any other order takes them out
// by the door (Stop and Hold keep them in); so do gas at a port (gas means retreat: they fall back) and the bunker falling (Evict: out at the door, stunned; sleepers stay asleep).
// A cargo truck is boarded the same way (Ride.Holds): the truck leaves its hauling, waits until they are in, drives them where they are told next and lets them
// off there; Stop or Hold lets them off where it stands. Who walks, boards or stands where is decided here on one thread (StepGarrison, every tick, from
// StepRides); the men themselves only walk to the door and shoot (Approach, Garrisoned: many threads, each writing only himself).
public sealed partial class BattleSim
{
    /// <summary>A place inside a bunker, in the field's metres. In: where he stands. Face: the slit in the wall. Out: where his shots start (beyond the wall, so it doesn't stop them). Kind: 0 waiting, 1 rifle slit, 2 machine gun nest,
    /// 3 a turning gun ring (v0.3.4, v034-garrison B09: the gun tower's; Out then depends on the target, <see cref="RingOut"/>). Up: the floor of the place above the building's foot (war.json ports' "y").
    /// Ring: for a ring, how far out from its middle the shots start (past the walls, whichever way it turns).</summary>
    private readonly record struct PortSpot(Vector2 In, Vector2 Face, Vector2 Out, float Yaw, float Half, byte Kind, float Up = 0, float Ring = 0);

    /// <summary>By building place, then (after <see cref="WarState.Most"/>) by truck: the tick before which nobody else goes in at its door.</summary>
    private readonly int[] _doorNext = new int[WarState.Most + TruckSlots];
    /// <summary>By truck: where its squad was told to go when it boarded (Squad.GoX, GoZ then). A new order is seen by the squad going somewhere else.</summary>
    private readonly float[] _rideGoX = new float[TruckSlots], _rideGoZ = new float[TruckSlots];
    /// <summary>By squad: the place in the war's list of the bunker it is told into (Squad.Enter), found again every tick before the men move.</summary>
    [Save.Made("found again from Squad.Enter every tick")] private int[] _enterSlot = [];

    [Save.Made("words made from a number")] private string? _fullWhy;
    [Save.Made("the number those words were made for")] private int _fullOf = -1;

    private const float PortBack = 0.7f, PortOut = 1.2f, AtDoor = 2.2f, DoorQuiet = 2.5f;

    // ---- The one finder, the question and the order

    /// <summary>Whether this group could go into what stands at X, Z if told now. Uses <see cref="EnterTarget"/>'s finder, as the order does. Asking changes nothing.</summary>
    public EnterGuess CanEnter(int group, float x, float z)
    {
        if (_w is null || (uint)group >= (uint)Infantry || !float.IsFinite(x) || !float.IsFinite(z)) return new(false, 0, ""); if (!EnterAt(x, z, out var s, out var truck)) return LifterGuess(_squads[group], x, z); // v0.3.10 (v0310-medics-lifter): or a Lifter Mach 1 (BattleSim.War.CraftMedics.cs)
        var q = _squads[group]; var isTruck = truck >= 0; if (!OnFoot(q)) return new(false, 0, "Men on foot only", isTruck);
        var able = 0; for (var k = 0; k < Infantry; k++) { var m = _squads[k]; if (m == q || q.Band >= 0 && m.Band == q.Band) able += Goers(m); } if (able == 0) return new(false, 0, "Nobody left to go in", isTruck);
        if (isTruck)
        {
            var t = truck - FirstTruck; ref readonly var r = ref _w.Rides[t]; if (r.Plough) return new(false, 0, "No seats", true); if (r.Armed || !Hauler(_b[truck])) return new(false, 0, "No seats", true);
            if (r.Lift != Lift.None && !(r.Holds >= 0 && (r.Holds == q.I || q.Band >= 0 && _squads[r.Holds].Band == q.Band))) return new(false, 0, "The transport is busy", true);
            return new(true, Math.Min(able, Seats), "", true); // v0.1.2 (drive W3): as many as it seats (war.json transport.seats); a squad too big splits off one that fits (BoardSplit)
        }
        if (s!.Ruin) return new(false, 0, "In ruins"); if (s.Built < 1) return new(false, 0, "Being built"); if (HasRooms(s)) return RoomGuess(q, s, able); // v0.1.2 (rooms W4): Warrens, the Hive and our buildings with rooms
        if (s.Side != Side.Humans) return new(false, 0, "Not ours");
        var d = KindOf(s); var places = s.Men is null ? 0 : PlacesIn(d, s.Men.Length); if (places == 0) return new(false, 0, "No room inside"); if (PortsGassed(s)) return new(false, 0, "Gas at its ports");
        var free = 0; for (var k = 0; k < places; k++) if (s.Men![k] < 0 || Ours(q, s.Men[k])) free++;
        if (free == 0) { if (_fullOf != places) { _fullOf = places; _fullWhy = $"Full: {places} of {places}"; } return new(false, 0, _fullWhy!); } return new(true, Math.Min(free, able), ""); // the cursor asks every frame: the words are made once
    }

    /// <summary>The one finder of what stands at X, Z to go into, for the cursor and the order alike: our finished bunker (its Number; whether there is room is for each group), or our cargo
    /// truck (its body). False: neither. v0.3.10: true with neither of them: one of our lifters stands there.</summary>
    private bool EnterTarget(float x, float z, out int building, out int truck)
    {
        building = truck = -1; if (!EnterAt(x, z, out var s, out var t)) return LifterAt(x, z, false) >= 0; /* v0.3.10 (v0310-medics-lifter): neither of the two, but nothing is laid out there */
        if (t >= 0) { if (Hauler(_b[t]) && !_w!.Rides[t - FirstTruck].Armed && !_w.Rides[t - FirstTruck].Plough) truck = t; return truck >= 0; }
        if (s is { Side: Side.Humans, Stands: true, Men: not null } || s is not null && HasRooms(s)) building = s.Number; return building >= 0;
    }

    /// <summary>What stands at X, Z that one might go into, whatever its state: a bunker whose walls (and a metre round them) hold the point, else the nearest truck within a metre or so of its side.</summary>
    private bool EnterAt(float x, float z, out Structure? bunker, out int truck)
    {
        bunker = null; truck = -1; var w = _w; if (w is null || !float.IsFinite(x) || !float.IsFinite(z)) return false;
        foreach (var s in w.Buildings)
        {
            var d = KindOf(s); var rooms = d.Does != Purpose.Bunker && !s.Ruin && s.Built >= 1 && HasRooms(s); if (d.Does != Purpose.Bunker && !rooms) continue; float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), dx = x - s.X, dz = z - s.Z; // v0.1.2 (rooms W4): and every building with rooms
            if (MathF.Abs(dx * c - dz * n) > d.HalfWide + 1 || MathF.Abs(dx * n + dz * c) > d.HalfDeep + 1) continue; if (bunker is null || bunker.Ruin && !s.Ruin || !bunker.Stands && s.Stands) bunker = s; // v0.3.4 (v034-garrison, B27): a standing one before the one being built over it (a Plated bunker)
        }
        if (bunker is not null) return true;
        var bd = float.MaxValue; for (var t = 0; t < TruckSlots; t++) { var i = FirstTruck + t; ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone || b.Role != Role.Driver) continue; float dx = b.X - x, dz = b.Z - z, e = dx * dx + dz * dz, r = _d.Kinds[b.Kind].Radius + 1.5f; if (e < r * r && e < bd) { bd = e; truck = i; } }
        return truck >= 0;
    }

    /// <summary>A Move or Attack with What = 2 (from <see cref="GiveHands"/>, the idle look for cover and the meeting point). False: there is nothing to go into (or it can't be), and it is taken as an ordinary move.</summary>
    private bool Enter(Squad q, in Told o)
    {
        if (_w is null || !OnFoot(q)) return false; if (!EnterAt(o.X, o.Z, out var s, out var truck)) return BoardsLifter(q, o); /* v0.3.10 (v0310-medics-lifter): before anybody reads a building that isn't there */ var order = o.Kind == OrderKind.Attack ? Order.Counter : Order.Reinforce;
        if (truck >= 0) return Board(q, truck, order); if (!_byHand && WaitsForLift(q) /* not by itself, while a lifter is to fetch it */ || GoesInLater(q, o) /* in the air: when they are out */) return false; // v0310-fix-lift
        if (HasRooms(s!)) { EnterRooms(q, s!, order, o); return q.Enter == s!.Number; } // v0.1.2 (rooms W4): clear it or hold it (BattleSim.War.Clear.cs)
        if (s!.Side != Side.Humans || !s.Stands || s.Men is null || PlacesIn(KindOf(s), s.Men.Length) == 0 || PortsGassed(s)) return false;
        EnterBunker(q, s, order); return true;
    }

    /// <summary>Into this bunker: a place for each man who fits (the gunner a nest, the sergeant the middle slit), the rest in cover behind it. Full: they all take cover behind it.</summary>
    private void EnterBunker(Squad q, Structure s, Order order)
    {
        if (q.Enter == s.Number && HasPlace(q, s)) return; /* told in, but nobody of it has a place: laid again */ if (q.Enter >= 0 && BunkerOf(q) is { } was) Leave(q, was); q.Enter = -1; if (q.Truck >= 0) OffTruck(q);
        Span<int> port = stackalloc int[q.Count]; var fit = Lay(q, s, port); var d = KindOf(s); var face = new Vector2(MathF.Sin(s.Yaw), MathF.Cos(s.Yaw)); var around = new Vector2(s.X, s.Z) - face * (d.HalfDeep + 3);
        _faceAs = face; try { Send(q, order, around.X, around.Y); } finally { _faceAs = default; }
        q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = false; /* v0.1.2 (the owner): Hold fire lasts through moves, into a bunker too */ Unpost(q); Log(q.I, true, Side.Humans, Choice.Reinforce, Why.Ordered, s.X, s.Z, -1); if (fit == 0) return;
        q.GoX = s.X; q.GoZ = s.Z; q.Enter = s.Number; if (q.I < _enterSlot.Length) _enterSlot[q.I] = s.Slot; var (dx, dz) = DoorOf(s);
        for (var m = 0; m < q.Count; m++)
        {
            var k = port[m]; if (k < 0) continue; var i = q.First + m; ref var b = ref _b[i]; s.Men![k] = i; b.Port = k; b.GoX = dx; b.GoZ = dz;
            var p = Spot(s, d, k); q.PostX[m] = p.In.X; q.PostZ[m] = p.In.Y; q.PostNode[m] = -1; q.PostYaw[m] = p.Yaw;
        }
    }

    /// <summary>One of the squad is in this bunker, or on his way to a place in it.</summary>
    private bool HasPlace(Squad q, Structure s) { if (s.Men is { } men) foreach (var v in men) if ((uint)v < (uint)_b.Length && _b[v].Group == q.I) return true; return false; }

    /// <summary>Which place each man of the squad would take (by his number in it; -1: he doesn't fit), the gunner a nest first, the sergeant the slit most to the front. How many fit. Changes nothing.</summary>
    private int Lay(Squad q, Structure s, Span<int> port)
    {
        port.Fill(-1); var men = s.Men; if (men is null) return 0; var d = KindOf(s); var places = PlacesIn(d, men.Length); Span<bool> free = stackalloc bool[places]; var left = 0;
        for (var k = 0; k < places; k++) { free[k] = men[k] < 0 || (uint)men[k] < (uint)_b.Length && _b[men[k]].Group == q.I; if (free[k]) left++; }
        var n = 0;
        for (var pass = 0; pass < 3 && left > 0; pass++)
            for (var m = 0; m < q.Count && left > 0; m++)
            {
                ref readonly var b = ref _b[q.First + m]; if (port[m] >= 0 || !Goes(b) || _aloneStay && IsAlone(q.First + m) /* v0310-fix-lift */ || pass == 0 && b.Role != Role.Gunner || pass == 1 && b.Role != Role.Leader) continue;
                var best = -1; var bs = float.MaxValue;
                for (var k = 0; k < places; k++)
                {
                    if (!free[k]) continue; var p = d.Ports![PortIndex(d, k)]; var kind = PortKind(p.Kind);
                    var score = pass == 0 ? (kind == 3 ? 0 : kind == 2 ? 5 : kind == 1 ? 10 : 20) /* v0.3.4 (v034-garrison, B09): the gunner the gun tower's ring first */ : pass == 1 ? (kind == 1 ? 0 : 20) - p.Z + MathF.Abs(p.X) * 0.5f : (kind == 0 ? 20 : 0); // the gunner a nest, the sergeant the middle front slit, the rest the ports first
                    score += k * 0.01f; if (score < bs) { bs = score; best = k; }
                }
                if (best < 0) break; port[m] = best; free[best] = false; left--; n++;
            }
        return n;
    }

    /// <summary>The ghosts of such an order: each man at the place inside he would take, the rest where they would take cover (from <see cref="CopyPosts(ReadOnlySpan{Told}, Span{PostGuess})"/>). False: as an ordinary move.</summary>
    private bool EnterPosts(in Told o, Span<PostGuess> into, out int n)
    {
        n = 0; if (_w is null || (uint)o.Group >= (uint)Infantry) return false; if (!EnterAt(o.X, o.Z, out var s, out var truck)) return LifterPosts(o, into, out n); /* v0.3.10 (v0310-medics-lifter) */ var q = _squads[o.Group]; if (!OnFoot(q)) return false;
        if (truck >= 0)
        {
            ref readonly var r = ref _w.Rides[truck - FirstTruck]; if (r.Armed || r.Plough || !Hauler(_b[truck]) || r.Lift != Lift.None && r.Holds != q.I) return false; ref readonly var t = ref _b[truck];
            float c = MathF.Cos(t.Yaw), sn = MathF.Sin(t.Yaw); for (var m = 0; m < q.Count && n < into.Length; m++) { ref readonly var b = ref _b[q.First + m]; if (!Goes(b)) continue; float f = (b.Slot / 2 - 3) * 0.75f, side = (b.Slot & 1) == 0 ? -0.65f : 0.65f; into[n++] = new PostGuess(b.Id, t.X + sn * f + c * side, t.Z + c * f - sn * side, t.Yaw, 0, Act.Ride, false); }
            return true;
        }
        if (HasRooms(s!)) return RoomPosts(q, s!, into, out n); // v0.1.2 (rooms W4)
        if (s!.Side != Side.Humans || !s.Stands || s.Men is null || PlacesIn(KindOf(s), s.Men.Length) == 0 || PortsGassed(s)) return false;
        var d = KindOf(s); var face = new Vector2(MathF.Sin(s.Yaw), MathF.Cos(s.Yaw)); var around = new Vector2(s.X, s.Z) - face * (d.HalfDeep + 3); Span<int> port = stackalloc int[q.Count];
        if (q.Enter == s.Number && HasPlace(q, s)) for (var m = 0; m < q.Count; m++) port[m] = _b[q.First + m].Port; else Lay(q, s, port);
        Keeping(q.Count); Keep(q, 0, 0);
        try
        {
            _faceAs = face; PostsFor(q, o.Kind == OrderKind.Attack ? Order.Counter : Order.Reinforce, around.X, around.Y, default); _faceAs = default;
            for (var m = 0; m < q.Count && n < into.Length; m++)
            {
                ref readonly var b = ref _b[q.First + m]; if (!b.Able) continue;
                if (port[m] >= 0) { var p = Spot(s, d, port[m]); into[n++] = new PostGuess(b.Id, p.In.X, p.In.Y, p.Yaw, 1, Act.Aim, false, CoverLevel.High); continue; }
                var yaw = float.IsNaN(q.PostYaw[m]) ? MathF.Atan2(q.PostX[m] - b.X, q.PostZ[m] - b.Z) : q.PostYaw[m]; into[n++] = GuessAt(b.Id, q.PostX[m], q.PostZ[m], yaw, q.PostNode[m] >= 0);
                if (_takenN < _taken.Length) _taken[_takenN++] = new Vector2(q.PostX[m], q.PostZ[m]);
            }
        }
        finally { _faceAs = default; PutBack(q, 0, 0); }
        return true;
    }

    /// <summary>A building falls (from <see cref="Wreck"/>): whoever is inside is put out at the door, stunned and shaken; sleepers stay asleep (a hospital's too). Those on their way in stay out.</summary>
    private void Evict(Structure s)
    {
        if (_w is null) return; EvictRooms(s); if (s.Men is not { } men) return; // v0.1.2 (rooms W4): everyone in its rooms first
        for (var k = 0; k < men.Length; k++)
        {
            var v = men[k]; men[k] = -1; if ((uint)v >= (uint)_b.Length) continue; ref var b = ref _b[v];
            if (b.Within == s.Number && b.Alive && !b.Gone) { OutAtDoor(ref b, s, k); if (!b.Asleep && !b.Down) { b.Climb = MathF.Max(b.Climb, 1); Do(ref b, Act.Idle); HurtPerson(v, b.Full * b.Dice.Range(0.05f, 0.3f), new Vector3(0, 2, 0), 0.1f, 0, _d.People.DownBlast, 0, LossCause.Collapse); } }
            else if (b.Within < 0 && b.Port == k) b.Port = -1;
        }
        s.Held = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Enter != s.Number) continue; q.Enter = -1; Unwalk(q); OutOfWalls(q, s); }
        _w.CoverVersion++;
    }

    // ---- Every tick, one thread

    /// <summary>Every tick, one thread, before the men move (from <see cref="StepRides"/>): orders that took a squad elsewhere, who goes in at each door, gas at the ports, men moving to busier ports,
    /// and who climbs onto a truck boarded by order.</summary>
    private void StepGarrison()
    {
        var w = _w!; if (_enterSlot.Length != Infantry) { _enterSlot = new int[Infantry]; Array.Fill(_enterSlot, -1); }
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Enter < 0) { _enterSlot[k] = -1; if (q.Order == Order.FallBack && _tick - q.Since <= 2) FallIn(q); continue; }
            var s = BunkerOf(q); if (s is not null && s.Stands && KindOf(s).Does != Purpose.Bunker && HasRooms(s)) { RoomSquad(q, s); continue; } // v0.1.2 (rooms W4): clearing and holding (BattleSim.War.Clear.cs)
            if (s is not null && s.Men is null && (uint)s.Slot < (uint)_rooms.Length && _rooms[s.Slot] is not null) { LeaveNow(q, s); continue; }
            if (s is null || !s.Stands || s.Men is null) { q.Enter = -1; _enterSlot[k] = -1; Unwalk(q); continue; }
            if (Standing(q) == 0) { Leave(q, s); continue; } if (q.GoX == s.X && q.GoZ == s.Z) continue;
            if (q.Order == Order.Hold) { StayIn(q, s); continue; } // Stop or Hold (H): they stay where they are, inside
            Leave(q, s); // a move anywhere else: out by the door
        }
        var second = _tick % ISimView.TicksPerSecond == 5; foreach (var s in w.Buildings) if (s.Men is not null && !s.Ruin && s.Built >= 1 && KindOf(s).Does == Purpose.Bunker) AtTheDoor(s, second);
        StepRooms(); // v0.1.2 (rooms W4): who is inside each building with rooms, climbers, residents (Battle/Rooms.cs)
        var each = Math.Max(1, (int)(_d.Board.Each * ISimView.TicksPerSecond)); var reach = _d.Board.Reach * _d.Board.Reach;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var r = ref w.Rides[t]; if (r.Holds < 0 || r.Lift != Lift.Boarding || (uint)r.Holds >= (uint)Infantry || _tick < _doorNext[WarState.Most + t]) continue; var truck = FirstTruck + t; ref readonly var c = ref _b[truck]; if (!c.Able) continue;
            var door = Tailgate(c); if (Aboard(truck) >= Seats) continue; var done = false; // v0.1.2 (drive W3): one a seat (war.json transport.seats); a band's squads board one transport, in the order they queue
            for (var k = 0; k < Infantry && !done; k++)
            {
                var q = _squads[k]; if (q.Truck != truck) continue;
                for (var i = q.First; i < q.First + q.Count; i++)
                {
                    ref var b = ref _b[i]; if (!b.Able || b.Riding || b.Broken || b.Asleep || (b.X - door.X) * (b.X - door.X) + (b.Z - door.Y) * (b.Z - door.Y) > reach) continue; // in over the tailgate
                    b.Riding = true; b.Carrier = truck; b.Act = Act.Board; b.ActTime = 0; b.Where = 4; b.Within = truck; _doorNext[WarState.Most + t] = _tick + each; done = true; break; // he climbs in (RidesAlong)
                }
            }
        }
    }

    /// <summary>v0.1.2 (drive W3): men aboard a transport now (of every squad on it).</summary>
    private int Aboard(int truck) { var n = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Truck != truck) continue; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Riding && _b[i].Carrier == truck) n++; } return n; }

    /// <summary>One bunker, every tick: places freed by those who died or went elsewhere, who comes in at the door (one every enterEach / 2 seconds), and once a second gas, mates tending the wounded and the quiet moving to busy ports.</summary>
    private void AtTheDoor(Structure s, bool second)
    {
        var men = s.Men!; var held = 0; var (dx, dz) = DoorOf(s); var d = KindOf(s); var places = PlacesIn(d, men.Length); var each = Math.Max(1, (int)(_d.Bunker.EnterEach * ISimView.TicksPerSecond / 2));
        for (var k = 0; k < men.Length; k++)
        {
            var v = men[k]; if (v < 0) continue; if ((uint)v >= (uint)_b.Length || k >= places) { men[k] = -1; continue; } ref var b = ref _b[v]; var q = (uint)b.Group < (uint)Infantry ? _squads[b.Group] : null;
            if (b.Within == s.Number)
            {
                if (!b.Alive || b.Gone) { men[k] = -1; continue; } // he died there: his place is free, he lies where he fell
                if (q is null || q.Enter != s.Number) { OutAtDoor(ref b, s, k); Do(ref b, Act.Idle); men[k] = -1; continue; }
                if (v == q.Fetcher && b.Load == 0 && !CanFetch(q)) q.Fetcher = -1; // no store with rounds in reach any more: no runner (picked again when there is one)
                if (v == q.Fetcher && b.Load == 0 && b.Able && !b.Broken && _tick >= _doorNext[s.Slot] && !Besieged(s)) { RunnerOut(ref b, s); _doorNext[s.Slot] = _tick + each; continue; } // the runner goes for a crate; his place stays his
                held++; continue;
            }
            if (q is null || !b.Able || b.Asleep || q.Enter != s.Number || b.Port != k) { if (b.Within < 0 && b.Port == k) b.Port = -1; men[k] = -1; continue; } // on his way, but no longer
            if (b.Riding || (b.X - dx) * (b.X - dx) + (b.Z - dz) * (b.Z - dz) > AtDoor * AtDoor || _tick < _doorNext[s.Slot]) continue;
            if (v == q.Fetcher && b.Load == 0 && CanFetch(q)) continue; // the runner, just out: not back in without his crate
            GoIn(ref b, s, d, k); held++; _doorNext[s.Slot] = _tick + each; DealOut(v); // back with a crate: it goes round inside (nothing if he carries none)
            if (v == q.Fetcher && b.Load == 0) q.Fetcher = -1; // back empty-handed (the store ran dry while he was out): he is no longer the runner, so he doesn't go in and out for ever
        }
        s.Held = held; if (!second || held == 0) return;
        if (PortsGassed(s)) { GasOut(s); return; }
        for (var k = 0; k < places; k++) { var v = men[k]; if (v < 0 || _b[v].Within != s.Number || !_b[v].Down || _b[v].Stable) continue; for (var j = 0; j < places; j++) { var o = men[j]; if (o >= 0 && o != v && _b[o].Within == s.Number && _b[o].Able && _b[o].Role == Role.Medic /* v0.3.9 (v039-medics) */) { ref var h = ref _b[v]; h.Stable = true; h.Work = 0; h.Hp = MathF.Max(h.Hp, 30); h.Marks |= BodyMarks.Bandaged; Tally.Bandaged++; break; } } } // a medic inside tends the wounded; the rest bind themselves
        Swap(s, d, places);
    }

    /// <summary>He goes in at the door: to his place, out of the open.</summary>
    private void GoIn(ref Body b, Structure s, BattleData.BuildingData d, int k)
    {
        var p = Spot(s, d, k); b.Within = s.Number; b.Where = 3; b.Port = k; b.X = b.LastX = p.In.X; b.Z = b.LastZ = p.In.Y; b.VX = b.VZ = 0; b.Yaw = b.AimYaw = p.Yaw; b.InTrench = false; b.Node = -1; b.Climb = 0; b.Up = false;
        b.Target = b.Threat = -1; b.SinceMoved = b.Held = b.Stuck = 0; b.WayAt = 0; b.Alert = 0; b.Act = p.Kind == 0 ? Act.Idle : Act.Aim; b.ActTime = 0;
    }

    /// <summary>The squad's runner leaves by the door for a crate (Build 4, item 13): out in the open, but his place inside (Structure.Men, Body.Port) stays his, so his port stands empty until he is back.</summary>
    private void RunnerOut(ref Body b, Structure s)
    {
        var (x, z) = DoorOf(s); b.Within = -1; b.Where = 0; LayAt(ref b, x, z); b.GoX = x; b.GoZ = z; b.Up = false; b.Reload = 0; Do(ref b, Act.Run);
    }

    /// <summary>Bugs are attacking this bunker itself (the owner, 5 December 2026): it was struck within bunker.runnerWait seconds, a bug near it is set on it or its door, or one stands at the door.
    /// Bugs merely near the walls don't count. One look over the bugs round it; changes nothing.</summary>
    private bool Besieged(Structure s)
    {
        if (_tick - s.HurtAt <= (int)(_d.Bunker.RunnerWait * ISimView.TicksPerSecond)) return true;
        var d = KindOf(s); var (dx, dz) = DoorOf(s); float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw), w = d.HalfWide + 1.5f, h = d.HalfDeep + 1.5f; var reach = MathF.Max(d.HalfWide, d.HalfDeep) + 10;
        var half = _g.Half; int x0 = HashAxis(s.X - reach, half), x1 = HashAxis(s.X + reach, half), z0 = HashAxis(s.Z - reach, half), z1 = HashAxis(s.Z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to);
                for (var e = from; e < to; e++)
                {
                    ref var o = ref _hashAt[e]; if (o.Side != Side.Bugs || o.Down) continue; if ((o.X - dx) * (o.X - dx) + (o.Z - dz) * (o.Z - dz) < 9) return true; // at the door
                    ref readonly var t = ref _task[o.I]; if (t.Duty != Duty.Attack) continue; float x = t.X - s.X, z = t.Z - s.Z;
                    if (MathF.Abs(x * c - z * n) <= w && MathF.Abs(x * n + z * c) <= h || (t.X - dx) * (t.X - dx) + (t.Z - dz) * (t.Z - dz) < 9) return true; // set on it or its door
                }
            }
        return false;
    }

    /// <summary>A squad in a bunker may send its runner: the bunker stands and is not being attacked (<see cref="Besieged"/>).</summary>
    private bool RunnerMayGo(Squad q) => BunkerOf(q) is { } s && s.Stands && (s.Men is not null || HasRooms(s) && RoomsHeld(q)) && !Besieged(s); // v0.1.2 (rooms W4, B17 3.3): and a squad holding a building with rooms

    /// <summary>Who of a squad in a bunker runs for ammunition, lowest first: a man outside without a place, then one at a waiting place, then a rifle slit, then a nest (the gunner and the sergeant never: Assign leaves them out).</summary>
    private int RunnerRank(Squad q, in Body b)
    {
        if (b.Port < 0) return 0; if (BunkerOf(q) is { Men: null } r && HasRooms(r)) return RoomRunnerRank(b, r); /* v0.1.2 (rooms W4) */ if (BunkerOf(q) is not { } s || s.Men is null || b.Within != s.Number) return 4; var kind = Spot(s, KindOf(s), b.Port).Kind; return kind == 0 ? 1 : kind == 1 ? 2 : 3;
    }

    /// <summary>Once a second: a free port is taken by a man from a waiting place, or by a man whose own arc has been empty for bunker.swapAfter seconds while bugs are in the free one's.</summary>
    private void Swap(Structure s, BattleData.BuildingData d, int places)
    {
        var men = s.Men!; var quiet = _d.Bunker.SwapAfter;
        for (var f = 0; f < places; f++)
        {
            if (men[f] >= 0) continue; var to = Spot(s, d, f); if (to.Kind == 0) continue; var from = -1; var busy = -1;
            for (var k = 0; k < places && from < 0; k++) { var v = men[k]; if (v < 0 || _b[v].Within != s.Number || !_b[v].Able) continue; var p = Spot(s, d, k); if (p.Kind == 0) from = k; else if (busy < 0 && _b[v].Alert < -quiet && _b[v].Target < 0) busy = k; }
            if (from < 0 && busy >= 0 && BugsIn(_squads[_b[men[busy]].Group], to) && !BugsIn(_squads[_b[men[busy]].Group], Spot(s, d, busy))) from = busy; if (from < 0) continue;
            var i = men[from]; men[from] = -1; men[f] = i; GoIn(ref _b[i], s, d, f);
        }
    }

    /// <summary>A bug the squad sees lies within this port's arc and its gun's reach.</summary>
    private bool BugsIn(Squad q, in PortSpot p)
    {
        var most = _d.Rifle.Most; for (var n = 0; n < q.SeenN; n++) { ref readonly var t = ref _s[q.Seen[n]]; if (!t.Alive) continue; var o = RingOut(p, t.X, t.Z); float dx = t.X - o.X, dz = t.Z - o.Y; if (dx * dx + dz * dz < most * most && MathF.Abs(Angle(p.Yaw, MathF.Atan2(dx, dz))) <= p.Half) return true; } return false;
    }

    /// <summary>Gas at a port: every squad inside leaves by the door and falls back (gas means retreat), never into a gassed bunker.</summary>
    private void GasOut(Structure s)
    {
        var men = s.Men!; for (var k = 0; k < men.Length; k++)
        {
            var v = men[k]; if (v < 0 || (uint)v >= (uint)_b.Length || (uint)_b[v].Group >= (uint)Infantry) continue; var q = _squads[_b[v].Group]; if (q.Enter != s.Number) continue; Leave(q, s);
            var to = Behind(q); Send(q, Order.FallBack, to.X, to.Y); FellBackAlone(q); /* v0.3.9 (contract; v039-orders) */ q.Suspended = false; Log(q.I, true, Side.Humans, Choice.FallBack, Why.UnderFire, to.X, to.Y, -1);
        }
    }

    /// <summary>The squad is no longer told into this bunker: those inside come out at the door (their places in there are given up), those on their way stop.</summary>
    private void Leave(Squad q, Structure s)
    {
        if (s.Men is null && (uint)s.Slot < (uint)_rooms.Length && _rooms[s.Slot] is not null) { LeaveNow(q, s); return; } // v0.1.2 (rooms W4)
        var men = s.Men; if (men is not null) for (var k = 0; k < men.Length; k++)
        {
            var v = men[k]; if (v < 0 || (uint)v >= (uint)_b.Length || _b[v].Group != q.I) continue; ref var b = ref _b[v]; men[k] = -1;
            if (b.Within == s.Number) { if (b.Alive && !b.Gone) { OutAtDoor(ref b, s, k); Do(ref b, Act.Idle); } } else if (b.Port == k) b.Port = -1;
        }
        q.Enter = -1; if (q.I < _enterSlot.Length) _enterSlot[q.I] = -1; Unwalk(q); OutOfWalls(q, s); s.Held = 0; if (men is not null) foreach (var v in men) if (v >= 0 && (uint)v < (uint)_b.Length && _b[v].Within == s.Number) s.Held++;
    }

    /// <summary>Told Stop or Hold while in or going in: they stay. The order's posts for those with a place inside are their places again, and the squad stays told into the bunker.</summary>
    private void StayIn(Squad q, Structure s)
    {
        q.GoX = s.X; q.GoZ = s.Z; var d = KindOf(s); OutOfWalls(q, s); // those without a place: not inside the walls
        for (var m = 0; m < q.Count; m++) { ref readonly var b = ref _b[q.First + m]; if (b.Port < 0 || b.Within >= 0 && b.Within != s.Number) continue; var p = Spot(s, d, b.Port); q.PostX[m] = p.In.X; q.PostZ[m] = p.In.Y; q.PostNode[m] = -1; q.PostYaw[m] = p.Yaw; }
    }

    /// <summary>Nobody of the squad is on his way to a place inside any more.</summary>
    private void Unwalk(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Within < 0) _b[i].Port = -1; }

    /// <summary>Posts that lie inside the bunker's walls (Stop, Hold: "where they stand") are moved out behind its door, so nobody walks into a wall.</summary>
    private void OutOfWalls(Squad q, Structure s)
    {
        var d = KindOf(s); float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw); var (dx, dz) = DoorOf(s);
        for (var m = 0; m < q.Count; m++)
        {
            float x = q.PostX[m] - s.X, z = q.PostZ[m] - s.Z; if (MathF.Abs(x * c - z * n) > d.HalfWide + 0.8f || MathF.Abs(x * n + z * c) > d.HalfDeep + 0.8f) continue;
            var a = m * 2.4f; var r = 1.2f + m % 4 * 0.8f; q.PostX[m] = dx + MathF.Cos(a) * r - n * DoorQuiet; q.PostZ[m] = dz + MathF.Sin(a) * r - c * DoorQuiet; q.PostNode[m] = -1;
        }
    }

    /// <summary>Fall back (O) was just given and leads to the very middle of a bunker of ours with room (<see cref="BackTo"/>): they go into it.</summary>
    private void FallIn(Squad q)
    {
        if (!OnFoot(q) || WaitsForLift(q)) return; foreach (var s in _w!.Buildings) if (s.X == q.GoX && s.Z == q.GoZ && RoomFor(q, s)) { if (!GoesInLater(q, new Told(OrderKind.Move, q.I, s.X, s.Z, What: 2))) EnterBunker(q, s, Order.FallBack); return; }
    }

    /// <summary>A bunker of ours that stands, with a place free for this squad, and no gas at its ports.</summary>
    private bool RoomFor(Squad q, Structure s)
    {
        if (s.Side != Side.Humans || !s.Stands || s.Men is null || KindOf(s).Does != Purpose.Bunker || PortsGassed(s)) return false; var places = PlacesIn(KindOf(s), s.Men.Length);
        for (var k = 0; k < places; k++) if (s.Men[k] < 0 || Ours(q, s.Men[k])) return true; return false;
    }

    /// <summary>The bunker this squad is told into, its place looked up once and kept.</summary>
    private Structure? BunkerOf(Squad q)
    {
        var w = _w!; var k = q.I < _enterSlot.Length ? _enterSlot[q.I] : -1; if ((uint)k < (uint)w.Buildings.Count && w.Buildings[k].Number == q.Enter) return w.Buildings[k];
        var s = q.Enter >= 0 ? Find(q.Enter) : null; if (q.I < _enterSlot.Length) _enterSlot[q.I] = s?.Slot ?? -1; return s;
    }

    // ---- The men (many threads, each writing only himself)

    /// <summary>On his way into a bunker: to its door, where he waits his turn (let in by <see cref="AtTheDoor"/>). Carry: the runner back with a crate.</summary>
    private void Approach(int i, ref Body b, bool carry = false)
    {
        b.Up = false; b.Target = -1; if (GoTo(i, ref b, b.GoX, b.GoZ, -1, _d.Kinds[b.Kind].Run * b.Pace * (carry ? 0.75f : 1), 1)) { Move(i, ref b, 0, 0, false); Do(ref b, carry ? Act.Carry : Act.Idle); } else Do(ref b, b.Climb > 0 ? Act.Emerge : carry ? Act.Carry : Act.Run); // the runner carries his crate back
    }

    /// <summary>A man inside a bunker: he stands at his place and fires out through his port at bugs in its arc; the wounded lie where they are (mates inside tend them).</summary>
    private void Garrisoned(int i, ref Body b, Squad q, FxList fx)
    {
        if (b.Where == WhereIs.Room) { RoomMan(i, ref b, q, fx); return; } // v0.1.2 (rooms W4): in a room (Battle/Rooms.cs)
        var w = _w!; var slot = (uint)q.I < (uint)_enterSlot.Length ? _enterSlot[q.I] : -1; b.VX = b.VZ = 0; b.Threat = -1; b.SinceMoved = b.Held = 0;
        if ((uint)slot >= (uint)w.Buildings.Count || w.Buildings[slot].Number != b.Within || w.Buildings[slot].Men is null) { Do(ref b, b.Down ? Act.Wounded : Act.Idle); return; }
        var s = w.Buildings[slot]; var p = Spot(s, KindOf(s), b.Port); b.X = b.LastX = p.In.X; b.Z = b.LastZ = p.In.Y;
        if (b.Down) { Lies(i, ref b, q, fx); return; } /* v0.3.9 (v039-medics): he binds himself if no medic is in here */
        if (i == _steerI && _steerMode == SteerMode.Nest) { NestInBunker(i, ref b); return; } // v0.3.2 (v032-guns, G06): the machine gunner in the player's hands (War/BattleSim.War.HandGuns.cs)
        b.Broken = false; b.Cool -= Dt; b.Up = false; var gun = WeaponOf(b);
        if (b.Reload > 0) { Do(ref b, Act.Reload); b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); return; }
        if (b.Mags > 0 && (b.Rounds == 0 || b.Rounds < gun.Magazine * 0.4f && b.Target < 0)) { b.Reload = gun.Reload * b.Dice.Range(0.85f, 1.25f) / b.Skill; fx.Decide(i, false, Choice.Reload, b.Rounds == 0 ? Why.Empty : Why.Quiet, b.X, b.Z); return; }
        if (p.Kind == 0) { b.Target = -1; b.Alert -= Dt; b.Yaw = b.AimYaw = Turn(b.Yaw, p.Yaw, 2 * Dt); Do(ref b, Act.Idle); return; } // a waiting place: he waits for a port
        b.Think -= Dt; if (b.Think <= 0) { b.Think = 0.2f + 0.1f * b.Dice.Unit(); PortTarget(ref b, q, p, gun); }
        if (b.Target >= 0 && !_s[b.Target].Alive) b.Target = -1; var has = b.Target >= 0 && b.Rounds > 0;
        b.Alert = has ? b.Dice.Range(1.2f, 2.4f) : b.Alert - Dt;
        if (has) { var o = RingOut(p, _s[b.Target].X, _s[b.Target].Z); ShootFrom(i, ref b, gun, fx, o.X, o.Y, _g.Walk(o.X, o.Y) + p.Up + 1.4f); return; } // v0.3.4 (v034-garrison, B09): from his floor's height; a ring's shot leaves on the target's side
        b.Burst = 0; b.Yaw = b.AimYaw = Turn(b.Yaw, p.Yaw, 2 * Dt); Do(ref b, b.Alert > -1 || q.Near + q.Crowd + q.Heard > 0 ? Act.Aim : Act.Idle);
    }

    /// <summary>The bug to shoot from this port: one the squad sees, in the port's arc and the gun's reach, that can be seen from the slit. Writes only his target.</summary>
    private void PortTarget(ref Body b, Squad q, in PortSpot p, BattleData.Weapon gun)
    {
        if (b.Target >= 0 && !_s[b.Target].Alive) b.Target = -1; int one = -1, two = -1; float s1 = float.MaxValue, s2 = float.MaxValue;
        for (var n = 0; n < q.SeenN; n++)
        {
            var t = q.Seen[n]; ref readonly var s = ref _s[t]; if (!s.Alive) continue; var o = RingOut(p, s.X, s.Z); float dx = s.X - o.X, dz = s.Z - o.Y, d = MathF.Sqrt(dx * dx + dz * dz); if (d > gun.Most || MathF.Abs(Angle(p.Yaw, MathF.Atan2(dx, dz))) > p.Half) continue;
            var score = d - (t == b.Target ? 14 : 0) - (s.Kind == BeadleKind ? 35 : 0); if (score < s1) { s2 = s1; two = one; s1 = score; one = t; } else if (score < s2) { s2 = score; two = t; }
        }
        b.Target = -1; for (var k = 0; k < 2 && b.Target < 0; k++) { var t = k == 0 ? one : two; if (t < 0) continue; ref readonly var s = ref _s[t]; var mid = (s.Foot + s.Head) * 0.5f; var o = RingOut(p, s.X, s.Z); var eye = _g.Walk(o.X, o.Y) + p.Up + 1.4f; /* v0.3.4 (v034-garrison, B09): from his floor's height */ if (_cloudN > 0 && Smoked(o.X, o.Y, s.X, s.Z)) continue; if (_g.Clear(o.X, eye, o.Y, s.X, mid, s.Z)) { b.AimAt = 0.5f; b.Target = t; } }
    }

    // ---- Trucks boarded by order

    /// <summary>Onto this truck: it leaves its hauling and waits; each man climbs in when near (one every board.each seconds). False: no seats for them (a gun truck, a Plough, or busy).</summary>
    private bool Board(Squad q, int truck, Order order)
    {
        var w = _w!; var t = truck - FirstTruck; ref var r = ref w.Rides[t]; if (r.Armed || r.Plough || !Hauler(_b[truck]) || !_b[truck].Able) return false; if (q.Truck == truck && r.Holds == q.I) return true;
        if (r.Lift == Lift.Boarding && r.Holds >= 0 && q.Band >= 0 && _squads[r.Holds].Band == q.Band && q.I != r.Holds) { if (q.Enter >= 0 && BunkerOf(q) is { } left) Leave(q, left); if (q.Truck >= 0 && q.Truck != truck) OffTruck(q); ref readonly var on = ref _b[truck]; Send(q, order, on.X, on.Z); q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = false; Unpost(q); q.Truck = truck; return true; } // v0.1.2 (drive W3): a band mate gets on the same transport
        if (r.Lift != Lift.None) return false;
        if (q.Enter >= 0 && BunkerOf(q) is { } was) Leave(q, was); if (q.Truck >= 0) OffTruck(q);
        ref readonly var c = ref _b[truck]; Send(q, order, c.X, c.Z); q.QueueN = 0; q.Patrols = false; q.Follows = -1; q.Suspended = false; Unpost(q); Log(q.I, true, Side.Humans, Choice.Reinforce, Why.Ordered, c.X, c.Z, -1);
        r = new Ride { Lift = Lift.Boarding, Squad = q.I, Since = _tick, Holds = q.I }; q.Truck = truck; _rideGoX[t] = q.GoX; _rideGoZ[t] = q.GoZ; _task[truck] = new Task { Duty = Duty.Go, X = c.X, Z = c.Z, Node = -1, Other = -1 };
        _truckHeld[t] = 0; FaceTo(truck, 2 * c.X - q.X, 2 * c.Z - q.Z, 1.2f); return true; // v0.1.2 (drive W3, B12 2.4): it turns its tailgate towards the squad that boards
    }

    /// <summary>A truck boarded by order, twice a second (from <see cref="StepRides"/>): it waits while they climb in, then drives them where they are told next and lets them off there; Stop or Hold lets them off where it stands.</summary>
    private void Ferry(int t, Squad q)
    {
        var w = _w!; ref var r = ref w.Rides[t]; var truck = FirstTruck + t; ref readonly var c = ref _b[truck]; var m = _d.March; var told = q.GoX != _rideGoX[t] || q.GoZ != _rideGoZ[t];
        if (q.Able == 0 || told && q.Order == Order.Hold) { Out(t); return; }
        if (r.Lift == Lift.Boarding)
        {
            int aboard = 0, fit = 0; for (var k = 0; k < Infantry; k++) { var o = _squads[k]; if (o.Truck != truck) continue; for (var i = o.First; i < o.First + o.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able || b.Broken || b.Asleep) continue; fit++; if (b.Riding && b.Carrier == truck) aboard++; } } fit = Math.Min(fit, Seats); // v0.1.2 (drive W3): every squad on it, no more than it seats
            if (aboard < fit && _tick - r.Since < (m.Boarding + 60) * ISimView.TicksPerSecond) return; if (aboard == 0) { Out(t); return; } r.Lift = Lift.Driving; r.Since = _tick;
        }
        if (!told) { if (TruckHeld(t)) return; _task[truck] = new Task { Duty = Duty.Go, X = c.X, Z = c.Z, Node = -1, Other = -1 }; return; } // aboard, waiting to be told where (v0.1.2, drive W3: or driven where the player sends the transport)
        _truckHeld[t] = 0;
        float dx = q.GoX - c.X, dz = q.GoZ - c.Z, left = MathF.Sqrt(dx * dx + dz * dz); if (left < m.GetOut || left < m.GetOut * 4 && c.Held > 3) { Out(t); return; }
        _task[truck] = new Task { Duty = Duty.Go, X = q.GoX, Z = q.GoZ, Node = -1, Other = -1, Way = left < 60 ? 0 : 1 + w.Ways.Ask(q.GoX, q.GoZ, _tick, c.X, c.Z) };
    }

    /// <summary>The squad's truck lets them off where it stands, and is free again.</summary>
    private void OffTruck(Squad q) { if (q.Truck >= FirstTruck && q.Truck < FirstTruck + TruckSlots) Out(q.Truck - FirstTruck); q.Truck = -1; }

    /// <summary>A truck boarded by order: a soldier of its squad waits beside it to be let in.</summary>
    private bool Ordered(Squad q) => q.Truck >= FirstTruck && q.Truck < FirstTruck + TruckSlots && _w!.Rides[q.Truck - FirstTruck].Holds == q.I;

    // ---- Blasts, fire and gas at the walls

    /// <summary>A burst near buildings with men inside: each takes bunker.blast of it, or bunker.portBlast if it bursts within bunker.portNear of his port (a hospital's sleepers: blast).</summary>
    private void BlastInside(in BurstAt u, float r)
    {
        BlastRooms(u, r); // v0.1.2 (rooms W4): men and bugs in rooms
        var bk = _d.Bunker; foreach (var s in _w!.Buildings)
        {
            if (s.Men is not { } men || s.Held <= 0) continue; var d = KindOf(s); var reach = r + MathF.Max(d.HalfWide, d.HalfDeep); if ((s.X - u.X) * (s.X - u.X) + (s.Z - u.Z) * (s.Z - u.Z) > reach * reach) continue; var bunker = d.Does == Purpose.Bunker;
            for (var k = 0; k < men.Length; k++)
            {
                var v = men[k]; if ((uint)v >= (uint)_b.Length || _b[v].Within != s.Number || !_b[v].Alive || _b[v].Gone) continue; var share = bk.Blast;
                if (bunker && k < PlacesIn(d, men.Length)) { var p = Spot(s, d, k); if (p.Kind is 1 or 2 && p.Up < bk.GasHigh && Vector2.Distance(p.Face, new Vector2(u.X, u.Z)) < bk.PortNear) share = bk.PortBlast; } // v0.3.4 (v034-garrison, B09): a gun tower's ring is under its roof and its slits are high over the ground's bursts
                BlastBody(v, u, share);
            }
        }
    }

    /// <summary>Fire lands at a port: the man there burns, as in a trench (flame.dugIn).</summary>
    private void BurnInside(float x, float z, float r, float hot, float at)
    {
        var fl = _d.Flame; foreach (var s in _w!.Buildings)
        {
            if (s.Men is not { } men || s.Held <= 0) continue; var d = KindOf(s); if (d.Does != Purpose.Bunker) continue; var reach = r + MathF.Max(d.HalfWide, d.HalfDeep); if ((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) > reach * reach) continue; var places = PlacesIn(d, men.Length);
            for (var k = 0; k < places; k++)
            {
                var v = men[k]; if (v < 0 || _b[v].Within != s.Number || !_b[v].Alive || _b[v].Gone) continue; var p = Spot(s, d, k); if (p.Kind == 0 || p.Up >= _d.Bunker.GasHigh) continue; /* v0.3.4 (v034-garrison, B09): fire on the ground doesn't reach a place this high */ var e = Vector2.Distance(p.Face, new Vector2(x, z)); if (e > r) continue;
                ref var b = ref _b[v]; var dmg = fl.Damage * hot * fl.DugIn * (1 - 0.4f * e / r) * b.Dice.Range(0.7f, 1.3f); b.Press = MathF.Min(1.3f, b.Press + fl.Press); b.Nerve -= fl.Nerve;
                _h.Add(new Happening(HappeningKind.Hit, at, b.Id, -1, 255, b.X, b.Z, 1, new Vector3(0, 1, 0), MathF.Min(1, dmg / b.Full))); HurtPerson(v, dmg, new Vector3(0, 1, 0), 0.1f, at, 0.6f, 0, LossCause.BugFire);
            }
        }
    }

    /// <summary>Gas lies at one of the bunker's ports (or its door).</summary>
    private bool PortsGassed(Structure s)
    {
        if (_cloudN == 0 || s.Men is null) return false; var d = KindOf(s); var places = PlacesIn(d, s.Men.Length); var (dx, dz) = DoorOf(s); if (InGas(dx, dz)) return true;
        for (var k = 0; k < places; k++) { var p = Spot(s, d, k); if (p.Kind != 0 && p.Up < _d.Bunker.GasHigh && InGas(p.Out.X, p.Out.Y)) return true; } return false; // v0.3.4 (v034-garrison, B09): gas lies low; a gun tower's platform is above it (its door is not)
    }

    // ---- Places

    /// <summary>Squads that go into things: soldiers and Engineers on foot.</summary>
    private bool OnFoot(Squad q) => q.I < Infantry && q.Trade is Trade.Soldiers or Trade.Engineers or Trade.Medics;
    /// <summary>A man who would go in: standing and awake.</summary>
    private static bool Goes(in Body b) => b.Able && !b.Asleep;
    private int Goers(Squad q) { var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (Goes(_b[i])) n++; return n; }
    /// <summary>The body holding a place is of this squad or its band (so asking again doesn't count their own places as taken).</summary>
    private bool Ours(Squad q, int body) { if ((uint)body >= (uint)_b.Length) return false; var g = _b[body].Group; return g == q.I || q.Band >= 0 && (uint)g < (uint)Infantry && _squads[g].Band == q.Band; }

    /// <summary>How many of a kind's places have a port (its room, as far as war.json gives places).</summary>
    private static int PlacesIn(BattleData.BuildingData d, int room) { if (d.Ports is null) return 0; var n = 0; foreach (var p in d.Ports) if (p.Kind != "door") n++; return Math.Min(n, room); }
    /// <summary>Place k: its port in war.json, skipping the door. -1: none.</summary>
    private static int PortIndex(BattleData.BuildingData d, int k) { if (d.Ports is null || k < 0) return -1; for (var p = 0; p < d.Ports.Length; p++) { if (d.Ports[p].Kind == "door") continue; if (k-- == 0) return p; } return -1; }
    private static byte PortKind(string kind) => kind switch { "ring" => 3, "mg" => 2, "rifle" => 1, _ => 0 }; // v0.3.4 (v034-garrison, B09): "ring", the gun tower's turning gun

    /// <summary>Place k of a bunker in the field: where its man stands, the slit, where his shots start, the way it looks and half its arc. A port looks outwards: its yaw turns it from the front,
    /// whichever way round war.json counts, towards the wall it stands at.</summary>
    private static PortSpot Spot(Structure s, BattleData.BuildingData d, int k)
    {
        var at = PortIndex(d, k); float c = MathF.Cos(s.Yaw), n = MathF.Sin(s.Yaw); Vector2 World(float x, float z) => new(s.X + x * c + z * n, s.Z - x * n + z * c);
        if (at < 0) { var mid = World(0, -d.HalfDeep * 0.4f); return new PortSpot(mid, mid, mid, s.Yaw, 0, 0); }
        var p = d.Ports![at]; var kind = PortKind(p.Kind); var up = MathF.Max(0, p.Y);
        if (kind == 3) { var r = World(p.X, p.Z); return new PortSpot(r, r, r, s.Yaw + p.Yaw, MathF.PI, 3, up, MathF.Max(d.HalfWide, d.HalfDeep) + RingClear); } // v0.3.4 (v034-garrison, B09): a ring turns all round; its shots leave just past the walls on the target's side (RingOut)
        if (kind == 0 || p.Arc <= 0) { var w = World(p.X, p.Z); return new PortSpot(w, w, w, s.Yaw, 0, 0, up); }
        float ax = -MathF.Sin(p.Yaw), az = MathF.Cos(p.Yaw); if (ax * p.X + az * p.Z < 0) ax = -ax;
        var t = MathF.Max(0, MathF.Min(MathF.Abs(ax) > 1e-4f ? ((ax > 0 ? d.HalfWide : -d.HalfWide) - p.X) / ax : 1e9f, MathF.Abs(az) > 1e-4f ? ((az > 0 ? d.HalfDeep : -d.HalfDeep) - p.Z) / az : 1e9f)); float fx = p.X + ax * t, fz = p.Z + az * t;
        float wx = ax * c + az * n, wz = -ax * n + az * c; return new PortSpot(World(p.X - ax * PortBack, p.Z - az * PortBack), World(fx, fz), World(fx + ax * PortOut, fz + az * PortOut), MathF.Atan2(wx, wz), p.Arc * MathF.PI / 360, kind, up);
    }

    /// <summary>v0.3.4 (v034-garrison, B09): where a shot from this place towards X, Z starts: a slit's Out; a ring's middle plus the way to the target times its Ring (past the walls).</summary>
    private static Vector2 RingOut(in PortSpot p, float toX, float toZ)
    {
        if (p.Kind != 3) return p.Out; float dx = toX - p.In.X, dz = toZ - p.In.Y, l = MathF.Sqrt(dx * dx + dz * dz); return l < 1e-3f ? p.Out : RingAlong(p, dx / l, dz / l);
    }
    /// <summary>v0.3.4 (v034-garrison, B09): the same along a bearing (the ring in the player's hands).</summary>
    private static Vector2 RingOutAt(in PortSpot p, float yaw) => p.Kind != 3 ? p.Out : RingAlong(p, MathF.Sin(yaw), MathF.Cos(yaw));
    /// <summary>Out of the tower's square (it stands in the sight's ground as a box a little wider than its walls) along the unit way (dx, dz): Ring metres along its sides, further across a corner.
    /// The ring's yaw is the building's (war.json gives the ring yaw 0).</summary>
    private static Vector2 RingAlong(in PortSpot p, float dx, float dz)
    {
        float c = MathF.Cos(p.Yaw), n = MathF.Sin(p.Yaw), lx = MathF.Abs(dx * c - dz * n), lz = MathF.Abs(dx * n + dz * c); return p.In + new Vector2(dx, dz) * (p.Ring / MathF.Max(0.5f, MathF.Max(lx, lz)));
    }
    /// <summary>How far past the walls a ring's shots start: the sight's box round a building (0.35 m, Footing) and a little more.</summary>
    private const float RingClear = 0.55f;
}
