using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-spectate, issue 93): the Spectate battle goes on for as long as somebody watches (data/spectate.json goesOn). Before, its last wave came after eight and a half minutes, the stores ran dry, and once the line was
// lost nobody came back. Once a second, at the start of a step (Staged):
// - After the last wave another comes every so often, as large as our line is strong, and not while too many of the last ones live. So nothing heaps up, and the house list never fills.
// - Too few of our riflemen are left: the bugs draw off, squads come out of the ship until the line is held again, then the same nests come back. Nothing waits for ever: the lull has a longest time.
// - The stores, the ship, labourers, Engineers, lost tanks and gun pits are kept up, and our ruins behind the line are marked to be cleared, as nothing is built on one. Squads, guns and builders are the rules' own; only the goods come from nowhere, as the tanks' shells did before.
public sealed partial class BattleSim
{
    /// <summary>What goes on is kept by. Late: seconds the waves of the plan are put off by the lulls so far. Next: the second of the next wave after them (0: not set). Ebb: the bugs have drawn off, since EbbAt; Held: not again before this second.</summary>
    private sealed class SceneOn { public float Late, Next, EbbAt, Held, NextRelief, NextStores, NextTanks, NextPits; public bool Ebb; public int Pit, Living; public long Counted; }

    /// <summary>A nest of the waves has drawn off: Press leaves it alone.</summary>
    private const byte SceneOff = 4;

    private void SceneGoesOn(SpectateStage st, float now)
    {
        var g = st.Plan.GoesOn; var on = st.On; var men = 0; for (var k = 0; k < Infantry; k++) if (_squads[k].Used > 0 && _squads[k].Trade == Trade.Soldiers) men += _squads[k].Able; var bugs = 0; for (var n = 0; n < st.Nests; n++) if (st.Nest[n] >= 0) bugs += _houses[st.Nest[n]].Able;
        if (!on.Ebb) { if (now >= g.From && now >= on.Held && men < g.MenLeast) { on.Ebb = true; on.EbbAt = now; SceneDrawsOff(st); } }
        else if (now - on.EbbAt >= g.Shortest && men >= g.MenBack || now - on.EbbAt >= g.Lull) { on.Ebb = false; on.Held = now + g.Fights; for (var n = 0; n < st.Nests; n++) if (st.Aim[n] == SceneOff && SceneNest(st, n) is not null) SceneAtLine(st, n); }
        if (on.Ebb) { on.Late++; if (on.Next > 0) on.Next++; if (now >= on.NextRelief) { on.NextRelief = now + g.Relief; SceneRelief(st); } }
        else if (st.Wave >= st.Plan.Waves.Length)
        {
            if (on.Next <= 0) on.Next = now + g.Every; else if (now >= on.Next && (bugs <= g.BugsMost || now - on.Next > g.WaitMost && bugs <= g.BugsTop))
            {
                on.Next = now + g.Every; var nests = Math.Clamp((int)(men / g.MenPerNest), Math.Min(g.Least, g.Nests), g.Nests); if (nests > 0) PutWave(new SpectatePlan.WavePart { At = now, Nests = nests, Size = g.Size, Fire = Math.Min(g.Fire, nests), Out = g.Out, Wide = g.Wide });
            }
        }
        if (now >= on.NextStores) { on.NextStores = now + g.Stores; SceneStores(st); } if (now >= on.NextTanks) { on.NextTanks = now + g.Tanks; if (now >= g.From) SceneTanks(st); } if (now >= on.NextPits) { on.NextPits = now + g.Pits; if (now >= g.From) ScenePits(st); }
    }

    /// <summary>v0.3.11 (v0311-spectate): so many more may live: all the living of both sides together stay under goesOn.livingMost, whatever the script puts down. Counted once a second, what was put down since added. At the start the plan's own.</summary>
    private bool SceneRoom(SpectateStage st, int more)
    {
        var on = st.On; if (_tick >= on.Counted) { on.Counted = _tick + ISimView.TicksPerSecond; var n = 0; for (var i = 0; i < _b.Length; i++) if (_b[i] is { Alive: true, Gone: false }) n++; on.Living = n; } if (on.Living + more > st.Plan.GoesOn.LivingMost) return false; on.Living += more; return true; /* more 0: only counts */
    }

    // ---- The lull

    /// <summary>Every nest of the waves goes back to where it came from, side by side before the line.</summary>
    private void SceneDrawsOff(SpectateStage st)
    {
        var edge = _g.Half - 40; for (var n = 0; n < st.Nests; n++)
        {
            if (SceneNest(st, n) is not { } h) continue; st.Aim[n] = SceneOff; st.Ref[n] = -1; var at = st.Mid + st.Ahead * (st.Plan.GoesOn.Draw + n % 3 * st.Plan.GoesOn.DrawRow) + st.Across * ((n * 0.382f % 1 - 0.5f) * st.Plan.GoesOn.Wide); at = Vector2.Clamp(at, new Vector2(-edge), new Vector2(edge));
            GiveHouse(h, new Told(OrderKind.Move, 0, at.X, at.Y)); h.Because = Why.PlanOrdered;
        }
    }
    /// <summary>A nest of the script's was raised in this place: what the Hive kept of the last one there is gone. CountHive clears it too, but only once a second: raised in that very second it would be the Hive's own, or wild, and the script would
    /// let go of it at once.</summary>
    private void SceneRaised(int k)
    {
        var m = _hive; if ((uint)k >= (uint)m.PlaceOf.Length) return; LeaveAttack(k); m.Seat.Forget(k); m.PlaceOf[k] = m.Cut[k] = -1; m.Doing[k] = HiveMind.Home; m.Wild[k] = false; if (k < m.RegroupTo.Length) m.RegroupTo[k] = -1;
    }
    /// <summary>The nest of entry n; null, and the entry is free, when it is dead or its place is a nest of the Hive's own now. One that hides in a hole from our aircraft (HideNests) counts nobody (Able) and is alive all the same: it is kept, and an order
    /// brings it up (HideEnds). Let go here, it would stand where it comes out for the rest of the battle.</summary>
    private Household? SceneNest(SpectateStage st, int n)
    {
        var k = st.Nest[n]; if (k < 0) return null; if (_houses[k] is { Used: > 0 } h && (h.Able > 0 || Held(k)) && !((uint)k < (uint)_hive.PlaceOf.Length && _hive.PlaceOf[k] >= 0)) return h; st.Nest[n] = -1; return null;
    }
    /// <summary>A nest is sent at the part of the line before it.</summary>
    private void SceneAtLine(SpectateStage st, int n)
    {
        var h = _houses[st.Nest[n]]; var side = Math.Clamp(Vector2.Dot(new Vector2(h.X, h.Z) - st.Mid, st.Across), -st.Long / 2, st.Long / 2); var to = st.Mid + st.Across * side; st.Aim[n] = 0; st.Ref[n] = -1; GiveHouse(h, new Told(OrderKind.Attack, 0, to.X, to.Y)); h.Because = Why.PlanOrdered;
    }
    /// <summary>This nest is one of the waves' from now on: pressed on, drawn off and counted with them.</summary>
    /// <returns>Its place among them, -1: there is no room.</returns>
    private static int SceneJoins(SpectateStage st, int house)
    {
        var free = -1; for (var o = 0; o < st.Nests; o++) { if (st.Nest[o] == house) st.Nest[o] = -1; if (st.Nest[o] < 0 && free < 0) free = o; } if (free < 0) { if (st.Nests >= st.Nest.Length) return -1; free = st.Nests++; } st.Nest[free] = house; st.Aim[free] = 0; st.Ref[free] = -1; return free; // an entry of one that is dead is used again
    }

    /// <summary>A squad comes out of the ship for a post that nobody holds, as one that was made there does; Replace sends it on.</summary>
    private void SceneRelief(SpectateStage st)
    {
        var ship = _w!.Ship; if (ship.Ruin || !PopRoom(_d.Squads.Size)) return; ship = SceneHall(); /* v0.3.11 (v0311-spectate) */ var empty = 0; for (var p = 0; p < st.Posts; p++) if (st.PostSquad[p] < 0) empty++; for (var k = 0; k < Infantry && empty > 0; k++) if (FreeRifle(st, k, st.Plan.Economy.Replace.Least)) empty--; if (empty <= 0) return;
        if (RaiseSquad(Trade.Soldiers, _d.Squads.Size, ship.X + MathF.Sin(ship.Yaw) * (ship == _w.Ship ? 30 : 10), ship.Z + MathF.Cos(ship.Yaw) * (ship == _w.Ship ? 30 : 10)) is var q and >= 0) Muster(_squads[q], ship);
    }

    // ---- Kept up

    /// <summary>Goods for the ship and the hangars, the ship's own walls, and labourers and Engineers from the ship's line when too few are left.</summary>
    private void SceneStores(SpectateStage st)
    {
        var g = st.Plan.GoesOn; var ship = _w!.Ship; if (ship.Ruin) return; Stored(Side.Humans, Good.Iron); for (var good = Good.Cartridges; good <= Good.Stone; good++) if (RoomFor(ship, good) is var n and > 0) { ship.Has[(int)good] += n; ship.Version++; }
        ship.Hp = MathF.Max(ship.Hp, FullHp(ship) * g.ShipLeast); for (var h = 0; h < _hangars.Length; h++) if (HangarOf(h) is { Stands: true, Doomed: false, Alight: <= 0 } s) SceneFills(s, MathF.Max(0.01f, g.HangarLow) * 0.999f); FortFills(st, st.Plan.Fort.Fill); /* v0.3.11 (v0311-spectate) */
        var hands = 0; for (var u = 0; u < WorkerSlots; u++) if (_b[FirstWorker + u] is { Able: true, Role: Role.Hand }) hands++; if (hands < g.Hands) SceneMakes(Made.Labourers); var teams = 0; for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Engineers, Used: > 0, Able: > 0 }) teams++; if (teams < g.Teams) SceneMakes(Made.Engineers); var medics = 0; for (var k = 0; k < Infantry; k++) if (_squads[k] is { Trade: Trade.Medics, Used: > 0, Able: > 0 } q && !LivesAboard(q)) medics++; if (medics < st.Plan.Fort.Teams.Medics) SceneMakes(Made.MedicTeam); /* v0.3.11 (v0311-spectate) */
    }

    /// <summary>The ship is told to make one of these, unless one waits in its line already. True: one is on its way.</summary>
    private bool SceneMakes(Made made)
    {
        var ship = _w!.Ship; if (ship.Ruin) return false; var name = KindOf(ship).Name; var make = -1; for (var m = 0; m < _d.Makes.Length && make < 0; m++) if (_d.Makes[m].Made == made && _d.Makes[m].At == name) make = m; if (make < 0) return false; if (SceneHall() is var hall && MakesAt(_d.Makes[make], KindOf(hall))) ship = hall; /* v0.3.11 (v0311-spectate): the muster hall, for whom it makes */ if (ship.Queue.Contains(make)) return true;
        var was = ship.Queue.Count; Say(new Told(OrderKind.Make, ship.Number, What: make)); return ship.Queue.Count > was;
    }

    /// <summary>The script's tanks as they are now: a lost one's squad may have been given to somebody else.</summary>
    private void SceneTankList(SpectateStage st) { st.Ox.Clear(); st.Howitzers.Clear(); foreach (ref readonly var r in _w!.Rides.AsSpan()) if (r.Lift != Lift.None && (uint)r.Squad < (uint)Infantry) { if (r.BattleTank) st.Ox.Add(r.Squad); else if (r.GunTank) st.Howitzers.Add(r.Squad); } }

    /// <summary>One lost tank is replaced: it comes from our gun works, or from the ship while there is none, and drives to its row.</summary>
    private void SceneTanks(SpectateStage st)
    {
        SceneTankList(st); var p = st.Plan.Tanks; if (!(st.Ox.Count < p.Ox && SceneTank(st, "ox", p.Ox, p.OxBack, st.Ox)) && st.Howitzers.Count < p.HowitzerTanks) SceneTank(st, "howitzer_tank", p.HowitzerTanks, p.HowitzerTanksBack, st.Howitzers); SceneTankList(st);
    }
    private bool SceneTank(SpectateStage st, string raises, int many, float back, List<int> there)
    {
        var recipe = -1; for (var r = 0; r < _d.Recipes.Length && recipe < 0; r++) if (_d.Recipes[r].Raises == raises) recipe = r; var works = BuildingKind("gun_works"); if (recipe < 0 || works < 0 || !PopRoom(_d.Squads.Size)) return false; var ship = _w!.Ship; if (ship.Ruin) return false;
        // the place in its row that is furthest from any of them
        var best = 0; var far = -1f; for (var i = 0; i < many; i++) { var q = Spot(i); var near = float.MaxValue; foreach (var k in there) near = MathF.Min(near, Dist(_squads[k].X, _squads[k].Z, q.X, q.Y)); if (near > far) { far = near; best = i; } } var to = Spot(best); Vector2 Spot(int i) => raises == "ox" ? OxPlace(st, i, st.Advanced) : st.Mid - st.Ahead * back + st.Across * ((i - (many - 1) / 2f) * st.Plan.Tanks.Gap); // v0.3.11 (v0311-spectate): an Ox where its sally is
        Structure? from = null; foreach (var s in _w.Buildings) if (s.Kind == works && s.Side == Side.Humans && s.Stands && !s.Doomed) { from = s; break; } var off = _d.Buildings[works].HalfDeep + 10; float x, z, yaw; if (from is not null) { x = from.X; z = from.Z; yaw = from.Yaw; }
        else { if (!OpenSpot(ship.X + st.Ahead.X * st.Plan.GoesOn.TankOut, ship.Z + st.Ahead.Y * st.Plan.GoesOn.TankOut, 10, out var open)) return false; x = open.X - st.Ahead.X * off; z = open.Y - st.Ahead.Y * off; yaw = MathF.Atan2(st.Ahead.X, st.Ahead.Y); }
        var made = new Structure { Slot = -1, Number = -1, Kind = works, Side = Side.Humans, X = x, Z = z, Yaw = yaw, Built = 1, Recipe = recipe, RallyX = to.X, RallyZ = to.Y }; RaiseVehicle(made); return made.Why == ""; // as Vehicles does; one that doesn't fit now is tried again later
    }

    /// <summary>Each of our ruins that lies far enough behind the line is marked once for labourers to clear, as a player's Deconstruct does: fallen pits, hangars, works.</summary>
    private void SceneClears(SpectateStage st)
    {
        var all = _w!.Buildings; for (var n = 0; n < all.Count; n++) { var s = all[n]; if (s.Side == Side.Humans && s.Ruin && s.Lies && Vector2.Dot(new Vector2(s.X, s.Z) - st.Mid, st.Ahead) < -st.Plan.GoesOn.ClearBack && ShadowOf(s) is var k and >= 0 && !_w.Wrecks[k].Doomed) Say(new Told(OrderKind.Deconstruct, s.Number, s.X, s.Z, s.X, s.Z)); }
    }

    /// <summary>One gun pit is ordered where a row of them stood, when fewer than goesOn says are left; where ruins still lie in all of it, in a new row right behind it.</summary>
    private void ScenePits(SpectateStage st)
    {
        SceneClears(st);
        var g = st.Plan.GoesOn; var p = st.Plan.Guns; if (!Pits("howitzer_pit", g.Howitzers, p.Howitzers, p.HowitzersBack)) Pits("mortar_pit", g.Mortars, p.Mortars, p.MortarsBack);
        bool Pits(string name, int keep, int row, float back)
        {
            var kind = BuildingKind(name); if (kind < 0 || row < 1) return false; var have = 0; foreach (var s in _w!.Buildings) if (s.Kind == kind && s.Side == Side.Humans && !s.Ruin) have++; if (have >= keep) return false;
            for (var n = 0; n < row * g.PitRows; n++) { var at = st.Mid - st.Ahead * (back + n / row * p.Gap) + st.Across * ((st.On.Pit++ % row - (row - 1) / 2f) * p.Gap); var o = new Told(OrderKind.Build, -1, at.X, at.Y, at.X + st.Ahead.X * 10, at.Y + st.Ahead.Y * 10, What: kind); if (!CanBuild(o).Can) continue; Say(o); return true; } return false;
        }
    }
}
