using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-workers; plan E:/Dirtside-data/v032-prep/plan-v032-workers.md). G02: labourers sent by hand, as a base builder's workers are. The player picks labourers and points at the
// work: a mine, farm, furnace or works (its crew), a store (carry to it), an outline (build it), something marked to go or a wreck (take it down, clear it), any other building or the
// ground (wait there). A labourer given a job by hand is "tied": the automatic share (crews, carrying, lines) never takes him; he leaves it only when sent elsewhere, given Back to work,
// crowded out by a crew number set lower, or when his job is gone. He still runs from bugs and goes back after. The crew number of a site (Structure.CrewOff) is the player's too.
// G24: the Mend box: every hurt building of ours in a square, mended by the teams in hand one after another. Everything here runs on the one thread that steps; nothing is made.
public sealed partial class BattleSim
{
    /// <summary>Haulage.TieHow: none, a site's crew, carrying to a store, labour (build, dig, take down, clear; v0.3.4: mend), standing where sent; v0.3.4 (v034-stores, B28): back to the ship.</summary>
    private const byte TieNone = 0, TieWork = 1, TieCarry = 2, TieLabour = 3, TieStand = 4, TieSleep = 5;
    /// <summary>The last outline (its Number) the ship's side placed: Labour Dir 2 sends the labourers in hand to it. -1: none.</summary>
    private int _lastPlaced = -1;
    private const string CrewSetNone = "Crew set to 0";

    /// <summary>How many labourers a crewed site of ours wants: its kind's crew less what the player took off it.</summary>
    private int Want(Structure s) { var d = KindOf(s); return Math.Clamp(d.Crew - s.CrewOff, 0, d.Crew); }
    /// <summary>A crewed site's words while its crew is short of what it wants ("Crew 2 of 4", "No crew (0 of 4)"), or "Crew set to 0"; "" when it has them all.</summary>
    private string CrewWhy(Structure s) { var want = Want(s); return want == 0 ? CrewSetNone : s.Crew < want ? NoCrew(s.Crew, want) : ""; }

    /// <summary>Labourer place u has a job given by hand.</summary>
    private bool Tied(int u) => (uint)u < (uint)_haul.TieHow.Length && _haul.TieHow[u] != TieNone;
    /// <summary>Labourer place u was sent by hand to labour at this job (a building's Number, or a wreck's code -2 - its Number).</summary>
    private bool TiedTo(int u, int job) => (uint)u < (uint)_haul.TieHow.Length && _haul.TieHow[u] == TieLabour && _haul.Tie[u] == job;
    /// <summary>The tie is gone, nothing else changes (a new man in that place, a dead one).</summary>
    private void NoTie(int u) { var h = _haul; if ((uint)u >= (uint)h.Tie.Length) return; h.Tie[u] = -1; h.TieHow[u] = TieNone; }

    /// <summary>Labourers tied to building s this way, alive (for the crew number, the + limit and the view).</summary>
    internal int TiedAt(Structure s, byte how)
    {
        var h = _haul; var n = 0; var most = Math.Min(WorkerSlots, h.TieHow.Length); for (var u = 0; u < most; u++) if (h.TieHow[u] == how && h.Tie[u] == s.Number && _b[FirstWorker + u].Able) n++; return n;
    }

    // ---- Orders

    /// <summary>OrderKind.Labour: each labourer of ours in the block's mask is given the job (Dir 0 a building, -1 back to the share; 1 a wreck; 2 the last outline placed; 3 the ground;
    /// v0.3.4 (v034-stores, B28): 4 back to the ship, to sleep).</summary>
    partial void LabourOrder(in Told o)
    {
        if (_w is null || o.Group < 0 || o.Group >= 2048) return; var first = o.Group << 5; var sent = 0;
        for (var bit = 0; bit < 32; bit++)
        {
            if ((o.Man >> bit & 1) == 0) continue; var i = first + bit; var u = i - FirstWorker; if ((uint)u >= WorkerSlots || (uint)i >= (uint)_b.Length) continue;
            ref var b = ref _b[i]; if (b.Role != Role.Hand || !b.Able || b.Side != Side.Humans) continue;
            switch (o.Dir)
            {
                case 0: if (o.What < 0) Untie(u); else TieTo(u, Find(o.What), false); break;
                case 1: TieWreck(u, o.What); break;
                case 2: TieTo(u, _lastPlaced >= 0 && Find(_lastPlaced) is { Built: < 1 } placed ? placed : null, false); break; // only while it is still an outline
                case 3: TieStandAt(u, o.X, o.Z, Math.Clamp(o.What, 0, WorkerSlots) + sent++); break; // What: how many of those sent came before this block
                case 4: TieAboard(u); break; // v0.3.4 (v034-stores, B28): back to the ship (BattleSim.War.Stores.cs)
            }
        }
    }

    /// <summary>OrderKind.Crew: how many labourers our site wants (0 up to its kind's crew). Those over it go back to the share at the next count, hand-set ones last.</summary>
    partial void CrewOrder(in Told o)
    {
        if (_w is null || Find(o.Group) is not { Side: Side.Humans, Ruin: false } s) return; var d = KindOf(s); if (!Crewed(d.Does) || d.Crew <= 0) return;
        s.CrewOff = d.Crew - Math.Clamp(o.What, 0, d.Crew);
    }

    // ---- Tying

    /// <summary>The one decision of where a labourer sent to building s goes (Labour Dir 0 and 2, and the ship's meeting point; rally: only work, carrying and building, nothing else):
    /// marked to go or an outline: labour on it; a standing crewed site with room for him: its crew (its number raised to take him); a store or repair depot: carry to it;
    /// anything else of ours: wait round it. A full site: he keeps what he did. v0.3.4 (v034-stores, B28): a standing building of ours the Mend box would take (hurt): he mends it.</summary>
    private void TieTo(int u, Structure? s, bool rally)
    {
        var h = _haul; if (s is null || s.Side != Side.Humans || s.Ruin || (uint)u >= (uint)Math.Min(WorkerSlots, h.Tie.Length)) return; var d = KindOf(s); byte how;
        if (s.Fox >= 0) { if (rally) return; how = TieStand; } // a squad's own foxhole is its own men's to dig
        else if (s.Doomed || s.Built < 1) how = TieLabour;
        else if (!rally && BoxMends(s)) how = TieLabour; // v0.3.4 (v034-stores, B28): sent by hand to a hurt building, he mends it (slowly, for iron: MendBy)
        else if (Crewed(d.Does))
        {
            if (d.Crew <= 0) return; var tied = TiedAt(s, TieWork) - (h.TieHow[u] == TieWork && h.Tie[u] == s.Number && _b[FirstWorker + u].Able ? 1 : 0); if (tied >= d.Crew) return;
            how = TieWork; s.CrewOff = Math.Clamp(Math.Min(s.CrewOff, d.Crew - tied - 1), 0, d.Crew); // the site wants at least everyone sent to it by hand
        }
        else if (Storage(s) || d.Does is Purpose.RepairDepot or Purpose.Magazine /* v0.3.4 (v034-stores, B13) */) how = TieCarry;
        else if (rally) return;
        else how = TieStand;
        if (h.TieHow[u] == how && h.Tie[u] == s.Number) return; // already his
        FreeFor(u, how == TieWork ? s.Number : -1); h.Tie[u] = s.Number; h.TieHow[u] = how;
        if (how == TieLabour)
        {
            _handDigs[u] = s.Number; _handStretch[u] = -1;
            if (!s.Doomed && s.Long > 0 && !_handLines.Contains(s.Number) && _handLines.Count < WarState.Most) { _handLines.Add(s.Number); s.Why = WaitingDiggers; } // a line: dug in gangs as lines given to labourers are
        }
        else if (how == TieStand) { var (x, z) = WaitSpot(s, u, 0); h.TieX[u] = x; h.TieZ[u] = z; Toward(FirstWorker + u, x, z); }
    }

    /// <summary>Labour Dir 1: the wreck is marked and he clears it.</summary>
    private void TieWreck(int u, int number)
    {
        var h = _haul; if ((uint)u >= (uint)Math.Min(WorkerSlots, h.Tie.Length) || !DoomWreck(number)) return; var code = -2 - number; if (h.TieHow[u] == TieLabour && h.Tie[u] == code) return;
        FreeFor(u, -1); h.Tie[u] = code; h.TieHow[u] = TieLabour; _handDigs[u] = code; _handStretch[u] = -1;
    }

    /// <summary>Labour Dir 3: the k-th man of those sent walks to the k-th spot of a sunflower round x, z and waits there: each the golden angle on from the one before, and the
    /// rings spaced so each man has a disc works.idleGap across (the first stands about half a gap from the point).</summary>
    private void TieStandAt(int u, float x, float z, int k)
    {
        var h = _haul; if ((uint)u >= (uint)Math.Min(WorkerSlots, h.Tie.Length) || !float.IsFinite(x + z)) return; var r = MathF.Max(1, _d.Works.IdleGap) * MathF.Sqrt((k + 0.5f) / MathF.PI);
        var a = k * 2.3999632f /* the golden angle */; var half = _g.Half - 2; x = Math.Clamp(x + r * MathF.Sin(a), -half, half); z = Math.Clamp(z + r * MathF.Cos(a), -half, half);
        FreeFor(u, -1); h.Tie[u] = -1; h.TieHow[u] = TieStand; h.TieX[u] = x; h.TieZ[u] = z; Toward(FirstWorker + u, x, z);
    }

    /// <summary>Before a new job: his load is set down where he stands (the pile rule), a dig or line let go, a crew left (unless it is the site he is tied to now).</summary>
    private void FreeFor(int u, int keepWork)
    {
        var h = _haul; if (HandCarries(u)) DropCarry(u); if (_handDigs[u] != -1) LetGo(u); if (h.WorksAt[u] >= 0 && h.WorksAt[u] != keepWork) Unwork(u);
        if ((uint)u < (uint)h.Idle.Length) { h.Idle[u] = 0; h.WaitAt[u] = -1; h.WaitTry[u] = 0; }
    }

    /// <summary>Back to the automatic share (Back to work, or his job is gone). A crewman keeps his place until the share's count frees him; a carrier finishes the load in his arms.</summary>
    private void Untie(int u)
    {
        var h = _haul; if ((uint)u >= (uint)h.Tie.Length) return; var how = h.TieHow[u]; NoTie(u); var i = FirstWorker + u; ref var t = ref _task[i]; ref var b = ref _b[i];
        if (how == TieLabour && _handDigs[u] != -1) LetGo(u);
        else if (how is TieStand or TieCarry or TieSleep && t.Duty is Duty.Go or Duty.Leave && h.WorksAt[u] < 0) t = new Task { Duty = Duty.Rest, X = b.X, Z = b.Z, Node = -1, Other = -1 };
    }

    // ---- Once a second

    /// <summary>Supplies, just before Workers(): the dead and the taken off lose their ties; one sent to stand somewhere who was moved (he ran from bugs) walks back.</summary>
    partial void StepTies()
    {
        var h = _haul; if (_w is null || h.TieHow.Length < WorkerSlots) return;
        for (var u = 0; u < WorkerSlots; u++)
        {
            if (h.TieHow[u] == TieNone) continue; var i = FirstWorker + u; ref var b = ref _b[i];
            if (!b.Able || b.Role != Role.Hand) { NoTie(u); continue; }
            if (h.TieHow[u] == TieStand && !HandFleeing(u) && _task[i].Duty != Duty.Go) Toward(i, h.TieX[u], h.TieZ[u]);
            if (h.TieHow[u] == TieSleep) GoesAboard(u); // v0.3.4 (v034-stores, B28): at the ship he is gone, his bed free (BattleSim.War.Stores.cs)
        }
    }

    /// <summary>From Workers(), before the share: every labourer set to a site by hand is counted in its crew first and walks to his place there. No stall frees him (he was told).
    /// The site gone, or its crew lowered below him (later ones in labourer order first): he goes back to the share.</summary>
    private void TiedCrews()
    {
        var h = _haul; if (h.TieHow.Length < WorkerSlots) return;
        for (var u = 0; u < WorkerSlots; u++)
        {
            if (h.TieHow[u] != TieWork) continue; var i = FirstWorker + u; ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Hand || HandFleeing(u)) continue;
            var s = Store(h.Tie[u], h.WorksAt[u] == h.Tie[u] ? h.WorksSlot[u] : -1);
            if (s is null || s.Side != Side.Humans || !Crewed(KindOf(s).Does)) { Untie(u); if (h.WorksAt[u] >= 0) Unwork(u); continue; }
            if (h.Crew[s.Slot] >= Want(s)) { Untie(u); Unwork(u); continue; }
            if (h.WorksAt[u] != s.Number)
            {
                if (HandCarries(u)) DropCarry(u); if (_handDigs[u] != -1) LetGo(u); var d = KindOf(s); var at = h.Crew[s.Slot]++; h.WorksAt[u] = s.Number; h.WorksSlot[u] = s.Slot;
                var a = at * MathF.Tau / MathF.Max(1, d.Crew) + s.Yaw; var r = MathF.Max(d.HalfWide, d.HalfDeep) + 2.5f; if (IsHangar(d)) { var stand = HangarStand(s, at); Toward(i, stand.X, stand.Y); continue; } /* v0310-hangar */ Toward(i, s.X + r * MathF.Sin(a), s.Z + r * MathF.Cos(a)); continue;
            }
            h.WorksSlot[u] = s.Slot; h.Crew[s.Slot]++; ref var t = ref _task[i]; float dx = t.X - b.X, dz = t.Z - b.Z; if (dx * dx + dz * dz < 4 * 4 || InYard(s, b.X, b.Z) /* v0310-hangar */) s.Crew++; else if ((_tick / 20 + u) % 5 == 0) Toward(i, t.X, t.Z); // the way, asked again every 5 s
        }
    }

    // ---- Labour: building, digging, taking down, clearing (from HandsDig, once a second)

    /// <summary>A labourer sent by hand to labour has that job as his dig (again after running from bugs).</summary>
    private void TieDig(int u)
    {
        var h = _haul; if ((uint)u >= (uint)h.TieHow.Length || h.TieHow[u] != TieLabour || HandFleeing(u) || _handDigs[u] == h.Tie[u]) return; _handDigs[u] = h.Tie[u]; _handStretch[u] = -1;
    }

    /// <summary>His job sent by hand is done or gone: a finished outline sends him on to the next outline placed by hand near him (builders.handNext); else back to the share.</summary>
    private void TieDone(int u, int job)
    {
        var s = job >= 0 ? Find(job) : null; LetGo(u); NoTie(u); if (s is { Ruin: false, Side: Side.Humans, Doomed: false } && s.Built >= 1 && NextOutline(u)) return; Untie(u);
    }

    /// <summary>The nearest outline of ours placed by hand within builders.handNext of him, not marked to go; he is sent to it. False: none.</summary>
    private bool NextOutline(int u)
    {
        ref var b = ref _b[FirstWorker + u]; var reach = MathF.Max(0, _d.Builders.HandNext); var bd = reach * reach; Structure? best = null;
        foreach (var s in _w!.Buildings)
        {
            if (s.Side != Side.Humans || s.Ruin || s.Doomed || s.Built >= 1 || !s.Asked || s.Fox >= 0) continue; var p = s.Long > 0 ? LineWorkAt(s, b.X, b.Z) : new Vector2(s.X, s.Z);
            var d = Vector2.DistanceSquared(p, new Vector2(b.X, b.Z)); if (d < bd) { bd = d; best = s; }
        }
        if (best is null) return false; TieTo(u, best, false); return TiedTo(u, best.Number);
    }

    /// <summary>A stretch of line s for a man sent there by hand: a gang still short of hands, else a free stretch (claimed by the labourers, dug from its nearer end), else the
    /// stretch with work left nearest him. -1: the line is dug.</summary>
    private int TiedStretch(Structure s, int u, int gang)
    {
        var n = StretchCount(s); for (var j = 0; j < n; j++) if (!StretchDone(s, j) && s.Claims[j] == -1 && HandsOnStretch(s.Number, j) < gang) return j;
        ref var b = ref _b[FirstWorker + u]; var k = FreeStretch(s, b.X, b.Z);
        if (k >= 0) { s.Claims[k] = -1; var (a, e) = StretchSpan(s, k); if (s.Got![k] <= 0) { if (Vector2.DistanceSquared(LinePoint(s, e, 0), new(b.X, b.Z)) < Vector2.DistanceSquared(LinePoint(s, a, 0), new(b.X, b.Z))) s.FromEnd |= 1UL << k; else s.FromEnd &= ~(1UL << k); } return k; }
        var best = -1; var bd = float.MaxValue; for (var j = 0; j < n; j++) { if (StretchDone(s, j) || StripNotNow(s, j) /* v0310-strip */) continue; var d = Vector2.DistanceSquared(LinePoint(s, StretchFront(s, j, out _), 0), new(b.X, b.Z)); if (d < bd) { bd = d; best = j; } }
        return best;
    }

    /// <summary>Labourers sent by hand to a building's outline (not a line, not a crate given to the labourers) stand round it and build (builders.handBuild each). v0.3.4 (v034-stores, B28):
    /// sent to a hurt building, they stand round it and mend it at the same pace.</summary>
    private void TiedOutlines()
    {
        var h = _haul; if (h.TieHow.Length < WorkerSlots) return; var m = 0;
        for (var u = 0; u < WorkerSlots; u++)
        {
            if (h.TieHow[u] != TieLabour || _handDigs[u] < 0 || _handDigs[u] != h.Tie[u] || !_b[FirstWorker + u].Able || h.WorksAt[u] >= 0) continue;
            if (Find(_handDigs[u]) is { Ruin: false, Doomed: false, Long: <= 0 } s && (s.Built < 1 || s.Hp < FullHp(s)) /* v0.3.4 (v034-stores, B28): or built and hurt: he mends it */ && !_handLines.Contains(s.Number)) HandTo(u, Spot(s, m++ + u, null), s.Slot);
        }
    }

    // ---- Carrying to one store (How 2), from PlanCarries, once a second

    /// <summary>Each labourer sent by hand to carry to a store, with empty hands: one load to it from the nearest source that has something it takes (piles, a works' ammunition
    /// for a supply depot, what a mine or farm dug, ammunition from another store for a supply depot under its room, rockets for a repair depot). One man a load; guns stay with
    /// the share (they need a team). Nothing to carry: he waits by the store.</summary>
    private void PlanTiedCarries()
    {
        var h = _haul; if (_w is null || h.TieHow.Length < WorkerSlots || h.Hands.Length < WorkerSlots) return; _carryListed = false;
        for (var u = 0; u < WorkerSlots; u++)
        {
            if (h.TieHow[u] != TieCarry) continue; var i = FirstWorker + u; ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Role != Role.Hand || HandCarries(u) || HandFleeing(u)) continue;
            var to = Store(h.Tie[u], -1); if (to is null || to.Doomed || to.Side != Side.Humans || !(Storage(to) || KindOf(to).Does is Purpose.RepairDepot or Purpose.Magazine /* v0.3.4 (v034-stores) */)) { Untie(u); continue; }
            if (TiedCarry(u, to)) continue;
            var (x, z) = WaitSpot(to, u, 0); ref var t = ref _task[i]; if (t.Duty == Duty.Leave && MathF.Abs(t.X - x) < 0.5f && MathF.Abs(t.Z - z) < 0.5f) continue;
            float dx = x - b.X, dz = z - b.Z; t = new Task { Duty = Duty.Leave, X = x, Z = z, Node = -1, Other = to.Number, Way = dx * dx + dz * dz < 80 * 80 ? 0 : 1 + WayAsk(x, z, _tick, b.X, b.Z) }; // waiting by it
        }
    }

    /// <summary>One load for labourer u to store "to", from the first kind of source that has one, the nearest to it. False: nothing to carry now.</summary>
    private bool TiedCarry(int u, Structure to)
    {
        var does = KindOf(to).Does; Structure? from = null; var good = Good.None; var bd = float.MaxValue; CarryLists();
        // 1. piles on the ground with a good it takes
        for (var q = 0; q < _carryPilesN; q++)
        {
            var p = _carryPiles[q]; if (!IsPile(p) || !p.Stands || Shunned(p.Number, to.Number)) continue; var d = Apart(p, to); if (d >= bd) continue;
            for (var g = 1; g < WarState.Goods; g++) if (TeamOf((Good)g) == 1 && Spare(p, (Good)g) > 0 && RoomFor(to, (Good)g) > 0) { bd = d; from = p; good = (Good)g; break; }
        }
        // 2. ammunition a works made, for a supply depot
        if (from is null && AmmoStore(does)) // v0.3.4 (v034-stores, B13): or a Magazine
            for (var q = 0; q < _carryMakersN; q++)
            {
                var s = _carryMakers[q]; if (s.Side != Side.Humans || !s.Stands || !Maker(s) || Shunned(s.Number, to.Number)) continue; var g = MadeBy(s); if (!Ammo(g) || Spare(s, g) < 1 || RoomFor(to, g) <= 0) continue;
                var d = Apart(s, to); if (d < bd) { bd = d; from = s; good = g; }
            }
        // 3. what a mine or farm dug: from inside the network only to a linked store; from outside also a depot's own room (HomeFor's rule, to this store)
        if (from is null)
        {
            var linked = NetOn(to);
            for (var q = 0; q < _carryDugN; q++)
            {
                var s = _carryDug[q]; var k = KindOf(s); if (s.Side != Side.Humans || !s.Stands || k.Does is not (Purpose.Mine or Purpose.Farm) || Shunned(s.Number, to.Number)) continue; var g = k.Does == Purpose.Farm || s.Patch < 0 ? Good.Food : DugAt(s);
                if (s.Has[(int)g] - s.Going[(int)g] <= 0 || NetOn(s) && !linked || RoomFor(to, g) <= 0) continue; var d = Apart(s, to); if (d < bd) { bd = d; from = s; good = g; }
            }
        }
        // 4. a supply depot under its ammunition room: ammunition from the nearest other store of ours (stocking a forward depot)
        if (from is null && AmmoStore(does)) // v0.3.4 (v034-stores, B13): or a Magazine
            foreach (var g in AmmoGoods)
            {
                if (RoomFor(to, g) <= 0) continue;
                for (var q = 0; q < _carryStoresN; q++) { var s = _carryStores[q]; if (s == to || s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Magazine) || Spare(s, g) <= 0 || Shunned(s.Number, to.Number)) continue; var d = Apart(s, to); if (d < bd) { bd = d; from = s; good = g; } }
            }
        // 5. a repair depot: rockets from the nearest supply depot or the ship
        if (from is null && does == Purpose.RepairDepot && RoomFor(to, Good.Rockets) > 0)
            for (var q = 0; q < _carryStoresN; q++) { var s = _carryStores[q]; if (s.Side != Side.Humans || !s.Stands || s.Doomed || KindOf(s).Does is not (Purpose.Depot or Purpose.Headquarters or Purpose.Magazine) || Spare(s, Good.Rockets) <= 0 || Shunned(s.Number, to.Number)) continue; var d = Apart(s, to); if (d < bd) { bd = d; from = s; good = Good.Rockets; } }
        if (from is null) return false; var many = Math.Min(Math.Min(Spare(from, good), LoadOf(good)), Math.Max(1, RoomFor(to, good))); if (many <= 0) return false;
        GiveCarry(u, from, to, good, many); return true;
    }

    /// <summary>
    /// v0.3.3 (v033-perf C3): the buildings TiedCarry can take from, listed once per PlanTiedCarries (on its first carry), in building order: piles with a spare good of one
    /// man's carrying, works with spare ammunition they made, mines and farms with stock not yet going, and our standing stores. TiedCarry keeps every test of its own and reads
    /// only these. A carry given in the same pass only lowers what is spare (GiveCarry raises Going), so no building outside a list can become a source before the next pass:
    /// the same choices, in the same order, as walking every building up to six times for each labourer.
    /// </summary>
    private void CarryLists()
    {
        if (_carryListed) return; _carryListed = true; var all = _w!.Buildings; var n = all.Count;
        if (_carryPiles.Length < n) { var room = Math.Max(n, WarState.Most); _carryPiles = new Structure[room]; _carryMakers = new Structure[room]; _carryDug = new Structure[room]; _carryStores = new Structure[room]; }
        _carryPilesN = _carryMakersN = _carryDugN = _carryStoresN = 0;
        foreach (var s in all)
        {
            if (!s.Stands) continue; var does = KindOf(s).Does;
            if (does == Purpose.Pile) { for (var g = 1; g < WarState.Goods; g++) if (TeamOf((Good)g) == 1 && Spare(s, (Good)g) > 0) { _carryPiles[_carryPilesN++] = s; break; } continue; }
            if (s.Side != Side.Humans) continue;
            if (Maker(s) && Ammo(MadeBy(s)) && Spare(s, MadeBy(s)) >= 1) _carryMakers[_carryMakersN++] = s;
            if (does is Purpose.Mine or Purpose.Farm) { var g = does == Purpose.Farm || s.Patch < 0 ? Good.Food : DugAt(s); if (s.Has[(int)g] - s.Going[(int)g] > 0) _carryDug[_carryDugN++] = s; }
            if (!s.Doomed && does is Purpose.Depot or Purpose.Headquarters or Purpose.Magazine /* v0.3.4 (v034-stores, B13) */) _carryStores[_carryStoresN++] = s;
        }
        for (var q = _carryPilesN; q < _carryPiles.Length && _carryPiles[q] is not null; q++) _carryPiles[q] = null!; // let go of buildings gone since an older, longer list
        for (var q = _carryMakersN; q < _carryMakers.Length && _carryMakers[q] is not null; q++) _carryMakers[q] = null!;
        for (var q = _carryDugN; q < _carryDug.Length && _carryDug[q] is not null; q++) _carryDug[q] = null!;
        for (var q = _carryStoresN; q < _carryStores.Length && _carryStores[q] is not null; q++) _carryStores[q] = null!;
    }
    [Save.Made("scratch of one PlanTiedCarries")] private Structure[] _carryPiles = [], _carryMakers = [], _carryDug = [], _carryStores = [];
    [Save.Made("scratch of one PlanTiedCarries")] private int _carryPilesN, _carryMakersN, _carryDugN, _carryStoresN;
    [Save.Made("scratch of one PlanTiedCarries")] private bool _carryListed;

    // ---- The view

    /// <summary>War.View Now(): our crewed site's view says the crew the player set (CrewFull), its kind's crew (CrewMost, the + limit) and those there by hand.</summary>
    partial void CrewNow(Structure s, BattleData.BuildingData d, ref BuildingNow v)
    {
        if (s.Side != Side.Humans || !Crewed(d.Does)) return; v = v with { CrewFull = Want(s), CrewMost = d.Crew, CrewHand = TiedAt(s, TieWork) };
    }

    // ---- G24: the Mend box (Mend with Dir 1). Scratch made once.

    [Save.Made("scratch of one order")] private readonly int[] _mendAll = new int[WarState.Most], _mendMine = new int[WarState.Most];

    /// <summary>A building the Mend box takes: ours, standing, not a line, not marked to go, not a squad's foxhole, hurt (under builders.hurt of its health, as Engineers mend).</summary>
    private bool BoxMends(Structure s) { var d = KindOf(s); return s.Side == Side.Humans && !s.Ruin && !s.Doomed && s.Built >= 1 && s.Long <= 0 && s.Fox < 0 && d.Health > 0 && s.Hp < FullHp(s) * _d.Builders.Hurt; } // v0.3.4 (contract; v034-garrison): FullHp

    /// <summary>Mend Dir 1: every hurt building of ours whose middle lies in the box X, Z to ToX, ToZ, shared among the teams of the order (What = this team's place k among n as
    /// k + 1000 * n): one order nearest-next from where the box began, item j to the team with j % n == k; each team's share nearest-next from where it stands. The first is its job now
    /// (Shift: after what it does), the rest wait in its queue (at most QueueMost).</summary>
    private void MendBox(in Told o)
    {
        if (_w is null || TeamOf(o.Group) is not { } q || !float.IsFinite(o.X + o.Z + o.ToX + o.ToZ)) return; var n = Math.Clamp(o.What / 1000, 1, 64); var k = Math.Clamp(o.What % 1000, 0, n - 1);
        float lx = MathF.Min(o.X, o.ToX), hx = MathF.Max(o.X, o.ToX), lz = MathF.Min(o.Z, o.ToZ), hz = MathF.Max(o.Z, o.ToZ); var all = 0;
        foreach (var s in _w.Buildings) if (all < _mendAll.Length && BoxMends(s) && s.X >= lx && s.X <= hx && s.Z >= lz && s.Z <= hz) _mendAll[all++] = s.Slot;
        if (all == 0) return; NearestNext(_mendAll, all, o.X, o.Z);
        var mine = 0; for (var j = k; j < all; j += n) _mendMine[mine++] = _mendAll[j]; if (mine == 0) return; NearestNext(_mendMine, mine, q.X, q.Z);
        var most = Math.Min(mine, 1 + QueueMost);
        for (var j = 0; j < most; j++)
        {
            var s = _w.Buildings[_mendMine[j]];
            if (j == 0 && !(o.Then && QueueSite(q, s))) { if (!o.Then) q.QueueN = 0; q.Site = s.Number; q.SiteAt = s.Slot; q.Hand = 0; SetAnchor(q, s.X, s.Z); JobTaken(q); continue; }
            if (j > 0) QueueSite(q, s);
        }
    }

    /// <summary>The places (building slots) in nearest-next order from x, z: each the nearest to the one before. In place.</summary>
    private void NearestNext(int[] slots, int n, float x, float z)
    {
        var all = _w!.Buildings; var at = new Vector2(x, z);
        for (var a = 0; a < n; a++)
        {
            var best = a; var bd = float.MaxValue; for (var c = a; c < n; c++) { var s = all[slots[c]]; var d = Vector2.DistanceSquared(at, new Vector2(s.X, s.Z)); if (d < bd) { bd = d; best = c; } }
            (slots[a], slots[best]) = (slots[best], slots[a]); var p = all[slots[a]]; at = new Vector2(p.X, p.Z);
        }
    }
}
