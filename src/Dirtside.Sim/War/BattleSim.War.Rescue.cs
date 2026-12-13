using System.Numerics;
using Dirtside.Sim.Save;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.9 (v039-medics, plan N5; the owner: "too many people are trying to take jobs that are taken. If a job is available it should call for someone to take it once every so often").
// In a war only medics treat, drag and carry, and every wounded man is one job on one list, for all squads and teams together:
// - Bleeding: one medic. He goes out, pulls him into cover when he lies in the open, and binds him.
// - Bandaged with a heavy wound, or asleep from gas: two medics and a stretcher to the nearest hospital with a bed, else to the ship. One alone drags him; a second who comes takes the other end.
// A job taken is kept for its taker until it is done, he drops it, or he is down. An open job calls every medics.ask seconds for the nearest free medic, never for everybody. All of it is
// decided once a second on one thread (StepMedics, tick 7); between those the men only walk (MedicDuty, and Helps in BattleSim.Men.cs for the one who binds).
// A man who is down crawls to cover near by, raises an arm, and binds himself if nobody comes in time (Lies). A leg wound limps until it is bound, and for a while after.
public sealed partial class BattleSim
{
    private const byte MedFree = 0, MedBind = 1, MedBear = 2, MedBack = 3;
    /// <summary>Medic's place to carry to: the ship's own bay, not a hospital's slot (_medicWard).</summary>
    private const int ShipBay = -2;

    /// <summary>By medic: what he does for the man in _medicFor (binds him, has him by the collar or the stretcher's front, has its back end), and that man's Id (men change places in the list).</summary>
    private byte[] _medicJob = []; private int[] _medicMan = [];
    /// <summary>By wounded man: the tick from which his open job may call again. By man: he lies in the ship's bay.</summary>
    private int[] _careAsk = []; private bool[] _inBay = [];
    /// <summary>By squad: the Id + 1 of the man a Medic team was sent to (OrderKind.Tend), 0 none.</summary>
    private int[] _tendTo = [];
    /// <summary>By wounded man: who has his job (the binder or the front bearer) and who has the stretcher's back end; -1 nobody.</summary>
    [Save.Made("made again each second from _medicFor")] private int[] _carer = [], _bearer = [];
    /// <summary>Every medic on his feet this second, by place in the list, so an open job looks through them and not through all our men.</summary>
    [Save.Made("made again each second in StepCare")] private int[] _medics = []; [Save.Made("made again each second in StepCare")] private int _medicsN;

    private void CareSize(int n)
    {
        if (_medicJob.Length != n) { _medicJob = new byte[n]; _medicMan = new int[n]; _careAsk = new int[n]; _inBay = new bool[n]; }
        if (_carer.Length != n) { _carer = new int[n]; _bearer = new int[n]; _medics = new int[n]; } if (_tendTo.Length != _squads.Length) _tendTo = new int[_squads.Length];
    }

    /// <summary>After a load, before the first tick: who has whose job and who has the stretcher's other end, from the medics' own books, which are saved. StepCare works them out once a second, but a stretcher may come off a
    /// lifter (RackStep), or its team be called in (CallsIn), in the ticks before that.</summary>
    private void CareAgain()
    {
        var n = FirstBug; if (_carer.Length == n || _medicFor.Length != n || _medicJob.Length != n) return; CareSize(n); Array.Fill(_carer, -1); Array.Fill(_bearer, -1); _medicsN = 0;
        for (var i = 0; i < n; i++) { var v = _medicFor[i]; if (_medicJob[i] == MedFree || (uint)v >= (uint)n || _b[v].Id != _medicMan[i]) continue; if (_medicJob[i] == MedBack) _bearer[v] = i; else _carer[v] = i; }
    }

    private static bool BleedsOut(in Body b) => b.Down && !b.Stable && !b.Asleep && b.Alive && !b.Gone && b.Within < 0 && !b.Riding && b.Killer == 0;
    private bool InBay(int i) => (uint)i < (uint)_inBay.Length && _inBay[i];
    /// <summary>Somebody has his job and is on his way or at him.</summary>
    private bool Spoken(int i) => (uint)i < (uint)_carer.Length && _carer[i] >= 0;
    private static bool Hurried(Squad q) => q.Forced && q.Order is Order.Reinforce or Order.Counter or Order.FallBack;

    // ---- once a second, one thread

    /// <summary>Each medic's job: is it still good, is he there, does he lift, is he at the door. Then the open jobs call. beds: free beds not yet promised to anybody.</summary>
    private void StepCare(int n, int beds)
    {
        var m = _d.Medics; Array.Fill(_carer, -1); Array.Fill(_bearer, -1); _medicsN = 0;
        for (var i = 0; i < n; i++)
        {
            ref var b = ref _b[i]; if (b.Side != Side.Humans) continue; if (b.Carrier < 0) b.Helper = b.Helper2 = 0;
            if (b.Act == Act.Dead) { if (b.Marks != 0) b.Marks &= BodyMarks.Bandaged; if (_medicFor[i] is >= 0 and var of && _medicJob[i] == MedBind && of < _rescueBan.Length) _rescueBan[of] = (int)_tick; if (_medicFor[i] >= 0 || _medicJob[i] != MedFree) DropCare(i); continue; } // a dead medic's job is open again
            if (b.Role == Role.Medic && b.Able) _medics[_medicsN++] = i;
            if (b.Role == Role.Medic && b.Able) _medicCalm[i] = Closest(b.X, b.Z, m.Danger, Side.Bugs, true) >= 0 ? 0 : _medicCalm[i] + 1; else _medicCalm[i] = 0;
            if (!Keeps(i, ref b)) DropCare(i);
        }
        for (var v = 0; v < n; v++) if (_bearer[v] >= 0 && _carer[v] < 0) { var i = _bearer[v]; _bearer[v] = -1; _carer[v] = i; _medicJob[i] = MedBear; _medicWard[i] = -1; _b[v].Helper2 = 0; } // the front man is gone: the other has him now, and drags
        for (var i = 0; i < n; i++) if (_medicJob[i] == MedBear && _medicWard[i] >= 0) beds--;
        for (var i = 0; i < n; i++) if (_medicJob[i] == MedBear && !Bears(i, ref _b[i], m)) DropCare(i);
        var from = (int)(_tick / ISimView.TicksPerSecond % Math.Max(1, n)); // another first each second
        for (var pass = 0; pass < 2; pass++)
            for (var k = 0; k < n; k++)
            {
                var v = (from + k) % n; ref var s = ref _b[v]; if (s.Side != Side.Humans || s.Carrier >= 0 && _carer[v] < 0 || _inBay[v] || _tick < _careAsk[v]) continue;
                if (pass == 0) { if (!BleedsOut(s) || _carer[v] >= 0) continue; CallBinder(v, ref s, m); } else { if (!WaitsForMedic(s) || _bearer[v] >= 0) continue; CallBearer(v, ref s, m, ref beds); }
                _careAsk[v] = (int)_tick + (int)(MathF.Max(1, m.Ask) * ISimView.TicksPerSecond);
            }
        for (var k = 0; k < Infantry; k++) if (_tendTo[k] != 0 && (_squads[k].Trade != Trade.Medics || Standing(_squads[k]) == 0 /* the next team raised in this place wasn't told */ || SlotOf(_tendTo[k] - 1) is var v && (v < 0 || !BleedsOut(_b[v]) && !WaitsForMedic(_b[v]) || _inBay[v]))) _tendTo[k] = 0;
    }

    /// <summary>Whether this medic keeps the job he has (and is written down for it). One with none: whether his hands are free of a man.</summary>
    private bool Keeps(int i, ref Body b)
    {
        var v = _medicFor[i]; if (v < 0) return _medicJob[i] == MedFree && !((uint)b.Carries < (uint)FirstBug && _b[b.Carries].Side == Side.Humans && _b[b.Carries].Alive);
        if (_medicJob[i] == MedFree || (uint)v >= (uint)_carer.Length || _b[v].Id != _medicMan[i] || v == i) return false; ref var s = ref _b[v]; var has = b.Carries == v; var q = _squads[b.Group];
        if (!b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Role != Role.Medic || Hurried(q) || i == _steerI) { if (!b.Able && _medicJob[i] == MedBind && (uint)v < (uint)_rescueBan.Length) _rescueBan[v] = (int)_tick; return false; } // M-g: his rescuer went down there
        if (_medicJob[i] == MedBind)
        {
            if (_task[i].Duty != Duty.Help || _task[i].Other != v || !BleedsOut(s) || s.Carrier >= 0 && s.Carrier != i || _carer[v] >= 0 || !has && (CountNear(s.X, s.Z, 7, Side.Bugs) > 0 || InDanger(s.X, s.Z))) return false; _carer[v] = i; return true;
        }
        if (!WaitsForMedic(s) || _inBay[v]) return false; var bugs = _medicCalm[i] <= 0 && !TeamStays(i) /* v0310-medics-lifter */; // bugs came near before they had him up: they stay with their squad
        if (_medicJob[i] == MedBack) { if (_bearer[v] >= 0 || bugs && s.Helper2 != i + 1) return false; _bearer[v] = i; return true; }
        if (_carer[v] >= 0 || s.Carrier >= 0 && !has || !has && bugs) return false; _carer[v] = i; return true;
    }

    /// <summary>He lets the job go: whoever he has hold of is laid down, and it is open again.</summary>
    private void DropCare(int i)
    {
        var v = _medicFor[i]; var job = _medicJob[i]; ref var b = ref _b[i]; if ((uint)b.Carries < (uint)FirstBug && _b[b.Carries].Side == Side.Humans) Put(i);
        if ((uint)v < (uint)_carer.Length && _b[v].Id == _medicMan[i]) { ref var s = ref _b[v]; if (job == MedBack) { if (s.Helper2 == i + 1) s.Helper2 = 0; } else if (s.Carrier < 0) s.Helper = s.Helper2 = 0; if (_carer[v] == i) _carer[v] = -1; if (_bearer[v] == i) _bearer[v] = -1; }
        _medicFor[i] = _medicWard[i] = -1; _medicJob[i] = MedFree; _medicMan[i] = 0; if (_task[i].Duty == Duty.Help) { _task[i].Duty = Duty.Hold; _task[i].Other = -1; }
    }

    /// <summary>A man is about to move to another place in the list (Detach.cs; before he is copied): the job he has is let go, so it calls again, and nothing the new place's last man had is left there.
    /// One thread, between steps.</summary>
    private void CareMoves(int src, int dst)
    {
        var n = _medicJob.Length; if ((uint)src >= (uint)n || (uint)dst >= (uint)n || _medicFor.Length != n) return; if (_medicFor[src] >= 0 || _medicJob[src] != MedFree) DropCare(src);
        _medicFor[dst] = _medicWard[dst] = -1; _medicJob[dst] = MedFree; _medicMan[dst] = 0; _medicCalm[dst] = _medicCalm[src]; _careAsk[dst] = 0; _inBay[dst] = false; if (_carer.Length == n) _carer[dst] = _bearer[dst] = -1;
        if (_sgSelf.Length == n) { _sgSelf[dst] = _sgSelf[src]; _sgSelf[src] = 0; } if (_rescueBan.Length == n) { _rescueBan[dst] = _rescueBan[src]; _rescueBan[src] = -100000; }
    }

    /// <summary>The front bearer, once a second: where to, lift, take or lose the second man, in at the door. False: there is nowhere to take him.</summary>
    private bool Bears(int i, ref Body b, BattleData.MedicsData m)
    {
        var v = _medicFor[i]; if (v < 0) return false; ref var s = ref _b[v]; var to = CareToOf(v, _medicWard[i], _squads[b.Group].Trade == Trade.Medics, s.X, s.Z, true); /* v0310-medics-lifter: up its ramp, if it has come for him */ if (to == -1) return false; _medicWard[i] = to; var j = _bearer[v]; var gap = MathF.Max(1, m.Gap);
        if (b.Carries != v)
        {
            if (!Within2(b, s.X, s.Z, 1.8f) || s.Carrier >= 0) return true; var near = j >= 0 && Within2(_b[j], s.X, s.Z, 2.5f); if (j >= 0 && !near && (b.Work += 1) < m.WaitFor) return true; // the other is on his way
            s.Carrier = i; b.Carries = v; s.InTrench = false; s.Helper = i + 1; s.Helper2 = near ? j + 1 : 0; return true;
        }
        s.Helper = i + 1; if (j < 0) s.Helper2 = 0; else if (s.Helper2 != j + 1) { if (Within2(_b[j], s.X, s.Z, 2.5f)) s.Helper2 = j + 1; else s.Helper2 = 0; } else if (!Within2(_b[j], b.X, b.Z, gap + 2.5f)) s.Helper2 = 0; // he fell behind, or a bug has him
        var (x, z) = CareDoor(to); if (!Within2(b, x, z, 3.5f)) return true;
        if (to <= LifterRamp) { if (!WoundedIn(i, LifterRamp - to)) return true; } /* v0310-lift: up a lifter's ramp; not open yet: he waits by it */ else if (to == ShipBay) { Put(i); LayInBay(v, ref s); } else if (Admit(_w!.Buildings[to], v)) { b.Carries = -1; b.Load = 0; } // no bed after all: laid down at the door, fetched again
        if (j >= 0) DropCare(j); DropCare(i); return true;
    }
    private static bool Within2(in Body b, float x, float z, float r) => (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < r * r;

    /// <summary>Where a man lying at x, z is carried: the hospital already chosen or the nearest with a bed free (its slot), else the ship (ShipBay; a squad's own medic only within
    /// medics.shipReach of it, so no squad loses him for long). -1: nowhere.</summary>
    private int CareTo(int now, bool team, float x, float z, bool beds)
    {
        if (RampFor(now, x, z) is var ramp && ramp != 0) return ramp; /* v0310-lift: a lifter that takes wounded here is the nearest way to a bed */ if (beds && WardFor(now, x, z) is { } ward) return ward.Slot; var ship = _w!.Ship; if (ship.Ruin) return -1; var (sx, sz) = CareDoor(ShipBay);
        return now == ShipBay || team || (sx - x) * (sx - x) + (sz - z) * (sz - z) < _d.Medics.ShipReach * _d.Medics.ShipReach ? ShipBay : -1;
    }
    private (float X, float Z) CareDoor(int to) { var w = _w!; if (to <= LifterRamp) { var r = RampDoor(LifterRamp - to); return (r.X, r.Y); } /* v0310-lift */ if (to >= 0 && to < w.Buildings.Count) return DoorOf(w.Buildings[to]); return BaySpot(0, 0); }

    /// <summary>A spot in the ship's bay: medics.bayOut m out from the ship towards its meeting point and medics.bayAside m to one side, so clear of the squads that gather there; then so many
    /// metres along the row and rows further out. Only the way to the meeting point counts, not how far it is: the player may set it anywhere. Kept inside the map.</summary>
    private (float X, float Z) BaySpot(float along, float outward)
    {
        var s = _w!.Ship; var m = _d.Medics; float ux = s.RallyX - s.X, uz = s.RallyZ - s.Z, l = MathF.Sqrt(ux * ux + uz * uz); if (!(l > 1)) { ux = 0; uz = 1; } else { ux /= l; uz /= l; } // NaN or on the ship: straight out
        var edge = _g.Half - 6; float o = m.BayOut + outward, a = m.BayAside + along; return (Math.Clamp(s.X + ux * o - uz * a, -edge, edge), Math.Clamp(s.Z + uz * o + ux * a, -edge, edge));
    }

    // ---- the calls

    /// <summary>Free to take a job: on his feet, steady, with his squad, nothing in his hands. bind: one who has only set out for a man to carry turns round for one who bleeds.</summary>
    private bool FreeMedic(int i, in Body b, bool bind)
    {
        if (b.Role != Role.Medic || b.Side != Side.Humans || !b.Able || b.Broken || b.Riding || b.Within >= 0 || b.Carries >= 0 || b.Load != 0 || b.Press > 0.5f || b.KnockUntil > _tick || b.Killer != 0 || (uint)b.Group >= (uint)Infantry || IsAlone(i) || i == _steerI) return false;
        if (_medicFor[i] >= 0 && !(bind && _medicJob[i] >= MedBear && (_medicJob[i] != MedBack || _b[_medicFor[i]].Helper2 != i + 1)) || _task[i].Duty is Duty.Fetch or Duty.Build or Duty.Carry) return false;
        var q = _squads[b.Group]; return !Hurried(q) && (LivesAboard(q) ? TeamWorks(i) /* v0310-medics-lifter: its team, on the ground */ : !q.Carried) && q.Enter < 0 && q.Inside <= 2 && !(q.Near > 0 && OnTheMove(q));
    }

    /// <summary>How far this medic is from the man if he may go to him, else a very large number. A Medic team works round the place it was sent to, its own order first; a squad's medic stays near.</summary>
    private float CareWay(in Body b, int v, in Body s, float reach)
    {
        var q = _squads[b.Group]; var d = MathF.Sqrt((b.X - s.X) * (b.X - s.X) + (b.Z - s.Z) * (b.Z - s.Z)); if (q.Trade != Trade.Medics) return d < reach ? d : float.MaxValue;
        if (_tendTo[q.I] == s.Id + 1) return d * 0.01f; float px = q.PostX[0] - s.X, pz = q.PostZ[0] - s.Z, r = _d.Medics.TeamReach; return px * px + pz * pz < r * r || d < reach ? d : float.MaxValue;
    }

    private void CallBinder(int v, ref Body s, BattleData.MedicsData m)
    {
        if (CountNear(s.X, s.Z, _d.SelfCare?.RescueSafe ?? 10, Side.Bugs) > 0 || InDanger(s.X, s.Z)) return; var banned = (uint)v < (uint)_rescueBan.Length && _tick - _rescueBan[v] < _d.People.RescueRetry * ISimView.TicksPerSecond;
        var best = -1; var bd = float.MaxValue;
        for (var k = 0; k < _medicsN; k++)
        {
            var i = _medics[k]; ref readonly var b = ref _b[i]; if (i == v || !FreeMedic(i, b, true)) continue; var d = CareWay(b, v, s, m.CallReach); if (d >= bd) continue; var q = _squads[b.Group];
            if (!s.InTrench && q.Near > q.Able || banned && !(_cloudN > 0 && Smoked(b.X, b.Z, s.X, s.Z)) || SprayCovers(q, new Vector2((b.X + s.X) / 2, (b.Z + s.Z) / 2))) continue; bd = d; best = i; // M-g: a rescuer fell there lately (unless smoke is down); a Glue or Flame bug reaches the way
        }
        if (best < 0) return; Take(best, v, MedBind, -1); ref var t = ref _task[best]; t = new Task { Duty = Duty.Help, Other = v, Why = Why.Bleeding, X = s.X, Z = s.Z, Node = s.InTrench ? s.Node : -1 };
        var own = _squads[(uint)s.Group < (uint)_squads.Length ? s.Group : _b[best].Group]; if (!s.InTrench && CoverAt(s.X, s.Z, own.Arc) < _d.Commands.LowCover) { var to = DragSpot(own, v); t.X = to.X; t.Z = to.Y; } // he lies in the open: pulled into cover first
        Log(_b[best].Id, false, Side.Humans, Choice.Help, Why.Bleeding, s.X, s.Z, s.Id);
    }

    private void CallBearer(int v, ref Body s, BattleData.MedicsData m, ref int beds)
    {
        if (InDanger(s.X, s.Z)) return; var first = _carer[v] < 0; var best = -1; var bd = float.MaxValue; var to = -1;
        for (var k = 0; k < _medicsN; k++)
        {
            var i = _medics[k]; ref readonly var b = ref _b[i]; if (i == v || _medicCalm[i] < m.Calm && !TeamStays(i) || !FreeMedic(i, b, false) || !TeamCarries(i, v, first) /* v0310-medics-lifter: whose man he is */) continue; var d = CareWay(b, v, s, m.Reach); if (d >= bd) continue;
            if (first) { var at = CareToOf(v, -1, _squads[b.Group].Trade == Trade.Medics, s.X, s.Z, beds > 0); if (at == -1) continue; to = at; } bd = d; best = i;
        }
        if (best < 0) return; if (first && to >= 0) beds--; Take(best, v, first ? MedBear : MedBack, first ? to : -1); _task[best] = new Task { Duty = Duty.Help, Other = v, Why = Why.Bleeding, X = s.X, Z = s.Z, Node = -1 };
        Log(_b[best].Id, false, Side.Humans, Choice.Help, s.Asleep ? Why.Asleep : Why.Healing, s.X, s.Z, s.Id);
    }

    private void Take(int i, int v, byte job, int ward)
    {
        if (_medicFor[i] >= 0) DropCare(i); _medicFor[i] = v; _medicJob[i] = job; _medicMan[i] = _b[v].Id; _medicWard[i] = ward; _b[i].Work = 0; if (job == MedBack) _bearer[v] = i; else _carer[v] = i;
    }

    // ---- the ship's bay (no hospital with a bed: "the nearest hospital, else the ship")

    private void LayInBay(int v, ref Body s)
    {
        var m = _d.Medics; var wide = Math.Max(1, m.BayWide); var (x, z) = BaySpot((v % wide - (wide - 1) * 0.5f) * m.BayGap, (1 + v / wide % wide) * m.BayRow); if (_g.Stuck(x, z)) (x, z) = BaySpot(0, 0); // a building stands there: by the bay's edge
        _inBay[v] = true; LayAt(ref s, x, z); s.Work = 0; s.Helper = s.Helper2 = 0; // counted as rescued by Put already
    }

    /// <summary>Once a second: those in the bay wake or heal, slower than in a hospital. The ship lost: they lie outside again.</summary>
    private void BaySecond(int n, BattleData.MedicsData m)
    {
        for (var v = 0; v < n; v++)
        {
            if (!_inBay[v]) continue; ref var b = ref _b[v]; if (!b.Alive || b.Gone || !b.Down && !b.Asleep || b.Carrier >= 0 || _w!.Ship.Ruin) { _inBay[v] = false; continue; }
            b.Work += 1; if (b.Asleep && b.Work >= m.Wake && (b.Down && b.Heavy || (b.PartsLost & LimbBits) != 0)) { b.Asleep = false; b.Gassed = 0; b.Down = true; b.Stable = true; b.Work = 0; continue; }
            if (b.Work < (b.Asleep ? m.Wake : m.ShipHeal)) continue; _inBay[v] = false; Mended(v, ref b); Rejoins(b, _w.Ship);
        }
    }

    // ---- a medic in every squad

    /// <summary>Once a second: a rifle squad of two or more with no medic left (dead, or away in a bed) has its nearest able man take the kit. Back from hospital, the medic has it again.</summary>
    private void SquadMedics()
    {
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Trade != Trade.Soldiers || q.Used == 0) continue; var able = 0; var medic = -1; var acts = -1; var dead = -1; var away = false; float x = q.X, z = q.Z;
            for (var i = q.First; i < q.First + q.Count; i++)
            {
                ref readonly var b = ref _b[i]; if (b.Able) able++; if (b.Role != Role.Medic || b.Gone) continue; if (!b.Alive) { if (!b.ActsMedic || dead < 0) { dead = i; x = b.X; z = b.Z; } continue; }
                if (b.Within >= 0 && InWard(b) || InBay(i)) { away |= !b.ActsMedic; continue; } if (b.ActsMedic) acts = i; else if (medic < 0 || b.Able) medic = i;
            }
            if (medic >= 0) { if (acts >= 0 && _b[medic].Able && _b[acts].Able && _medicFor[acts] < 0) { ref var a = ref _b[acts]; a.ActsMedic = false; if (a.RoleWas == Role.Rifleman) a.Role = Role.Rifleman; else Become(ref a, a.RoleWas); } continue; }
            if (acts >= 0 || able < 2) continue; var best = -1; var rank = 9; var bd = float.MaxValue;
            for (var i = q.First; i < q.First + q.Count; i++)
            {
                ref readonly var b = ref _b[i]; if (!b.Able || b.Broken || b.Riding || i == _steerI || i == q.Officer || b.Carries >= 0 || b.Load != 0 || IsAlone(i)) continue;
                var r = b.Role switch { Role.Rifleman => 0, Role.Assistant => 1, Role.Shortgun or Role.Marksman or Role.Engineer => 2, Role.Launcher or Role.Flamer or Role.Gunner => 3, _ => 9 }; if (r == 9 || r > rank) continue;
                var d = (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z); if (r == rank && d >= bd) continue; rank = r; bd = d; best = i;
            }
            if (best < 0) continue; ref var n = ref _b[best]; n.RoleWas = n.Role; n.ActsMedic = away; if (n.Role == Role.Rifleman) n.Role = Role.Medic; else Become(ref n, Role.Medic);
            if (dead >= 0) { if (_itMed > 0 && Count(dead, _itMed) > 0) Shift(dead, best, _itMed, 1 << 16, n.X, n.Z); n.Kit |= (ushort)(_b[dead].Kit & StretcherKit()); } // for good, unless the medic himself is only away in a bed
            Log(n.Id, false, Side.Humans, Choice.TakePost, Why.NeedsHelp, n.X, n.Z, -1);
        }
    }
    private int StretcherKit() { var bits = 0; for (var k = 0; k < _d.Kits.Length && k < 16; k++) if (_d.Kits[k].Treat > 0) bits |= 1 << k; return bits; }

    // ---- the order

    partial void TendOrder(in Told o)
    {
        if ((uint)o.Group >= (uint)Infantry || _squads[o.Group] is not { Trade: Trade.Medics, Able: > 0 } q || (uint)o.Group >= (uint)_tendTo.Length) return; var v = SlotOf(o.Man); if (v < 0 || v >= FirstBug) return;
        ref readonly var s = ref _b[v]; if (s.Side != Side.Humans || !BleedsOut(s) && !WaitsForMedic(s) || InBay(v)) return; _tendTo[q.I] = s.Id + 1; q.HasLast = false; q.LineState = 0; /* sent to a man: an older move is over, so after falling back they don't walk off to it */ if ((uint)v < (uint)_careAsk.Length) _careAsk[v] = 0; IntoOver(q, o); if (TeamTends(q)) return; /* v0310-medics-lifter: they fly there */
        var edge = _g.Half - 6; float x = Math.Clamp(s.X, -edge, edge), z = Math.Clamp(s.Z, -edge, edge); GiveHands(q, new Told(OrderKind.Move, q.I, x, z), x, z);
    }

    // ---- between the seconds: any thread, each writes only himself

    /// <summary>A bearer, before his ordinary duty (from Man). False: he does as ordinary (a binder goes on with Helps).</summary>
    private bool MedicDuty(int i, ref Body b, Squad q)
    {
        if ((uint)i >= (uint)_medicJob.Length) return false; var v = _medicFor[i]; var job = _medicJob[i]; if (v < 0 || job < MedBear || b.Carries >= 0 && b.Carries != v) return false;
        if (b.Threat >= 0 && Distance(ref b, b.Threat) < 2.4f) return false; // a bug on him: he fights (and drops whoever he carries), as anybody would
        ref var s = ref _s[v]; var run = _d.Kinds[b.Kind].Run * b.Pace; var m = _d.Medics; b.Up = false; var two = _b[v].Helper2; /* written on one thread only */
        if (job == MedBack && two == i + 1 && _b[v].Helper - 1 is >= 0 and var f)
        {
            // The back end: he keeps the stretcher's length behind the front man, on the line it already lies on, as a trailer does.
            ref var a = ref _s[f]; float ox = b.X - a.X, oz = b.Z - a.Z, l = MathF.Max(0.1f, MathF.Sqrt(ox * ox + oz * oz)); float wx = a.VX + (a.X + ox / l * m.Gap - b.X) * 3, wz = a.VZ + (a.Z + oz / l * m.Gap - b.Z) * 3, w = MathF.Sqrt(wx * wx + wz * wz);
            if (w > run) { wx *= run / w; wz *= run / w; } if (w < 0.1f) wx = wz = 0; if (b.InTrench && !a.InTrench) Leave(ref b); Move(i, ref b, wx, wz, false); b.Yaw = Turn(b.Yaw, MathF.Atan2(-ox, -oz), 6 * Dt); Do(ref b, b.Climb > 0 ? Act.Emerge : Act.BearBack); b.Job = BodyJob.CarryingStretcher; return true;
        }
        if (b.Carries == v)
        {
            var slot = _medicWard[i]; if (slot == -1 || slot >= _w!.Buildings.Count) { Move(i, ref b, 0, 0, false); Do(ref b, two > 0 ? Act.BearFront : Act.DragMan); return true; } // StepMedics finds him a bed within the second
            var (dx, dz) = CareDoor(slot); RoundHull(b, ref dx, ref dz); /* v0310-medics-lifter */ var yaw = b.Yaw; GoTo(i, ref b, dx, dz, -1, two > 0 ? run * m.Carry : _d.People.Drag, 1.5f); b.Job = two > 0 ? BodyJob.CarryingStretcher : BodyJob.PullingBack;
            if (two > 0) Do(ref b, b.Climb > 0 ? Act.Emerge : Act.BearFront); else DragsOn(ref b, yaw); return true;
        }
        if (s.Inside) return false; b.Job = BodyJob.Rescuing; float gx = s.X, gz = s.Z; RoundHull(b, ref gx, ref gz); /* v0310-medics-lifter */ if (GoTo(i, ref b, gx, gz, s.InTrench ? s.Node : -1, run, job == MedBack ? 1.6f : 1.2f)) { b.Yaw = Turn(b.Yaw, MathF.Atan2(s.X - b.X, s.Z - b.Z), 5 * Dt); Do(ref b, Act.Tend); } else Do(ref b, b.Climb > 0 ? Act.Emerge : Act.Run); return true; // beside him: lifted within the second
    }

    /// <summary>He drags: walking backwards, his face to the man he has by the collar. yaw: how he faced before this step.</summary>
    private static void DragsOn(ref Body b, float yaw)
    {
        b.Yaw = b.VX * b.VX + b.VZ * b.VZ > 0.04f ? Turn(yaw, MathF.Atan2(-b.VX, -b.VZ), 6 * Dt) : yaw; b.AimYaw = b.Yaw; Do(ref b, b.Climb > 0 ? Act.Emerge : Act.DragMan);
    }

    /// <summary>A man of ours who is down, in a war: carried, in a bed, bleeding, crawling to cover, calling, binding himself, or getting up.</summary>
    private void Lies(int i, ref Body b, Squad q, FxList fx)
    {
        const BodyMarks stays = BodyMarks.Limping | BodyMarks.Bandaged; var m = _d.Medics; b.Up = false; b.VX = b.VZ = 0; b.Marks &= stays; b.Job = BodyJob.None;
        if (b.Carrier >= 0)
        {
            ref var c = ref _s[b.Carrier]; if (!c.Alive || c.Down) b.Carrier = -1;
            else if (c.Side != Side.Humans) { b.X = c.X - MathF.Sin(c.Yaw) * 0.9f; b.Z = c.Z - MathF.Cos(c.Yaw) * 0.9f; b.Yaw = c.Yaw; b.InTrench = c.InTrench; b.Node = c.Node; }
            else if (b.Helper2 > 0 && b.Helper2 <= FirstBug && _s[b.Helper2 - 1] is { Alive: true, Down: false } k) { b.X = (c.X + k.X) / 2; b.Z = (c.Z + k.Z) / 2; b.Yaw = MathF.Atan2(c.X - k.X, c.Z - k.Z); b.InTrench = false; b.Marks |= BodyMarks.OnStretcher; Do(ref b, Act.OnStretcher); }
            else { b.X = c.X + MathF.Sin(c.Yaw) * m.DragGap; b.Z = c.Z + MathF.Cos(c.Yaw) * m.DragGap; b.Yaw = c.Yaw; b.InTrench = c.InTrench; b.Node = c.Node; b.Marks |= BodyMarks.Dragged; Do(ref b, Act.Dragged); } // his back to the man who has his collar
        }
        var held = b.Carrier >= 0; // Helper and Helper2 are read by his bearers on other threads: only StepCare, Pick and Put write them
        if (InBay(i) || b.Stable && b.Within >= 0 && InWard(b)) { Do(ref b, Act.Wounded); return; } // the ward or the ship heals him (BattleSim.War.Medics.cs)
        if (b.Asleep) { if (!held) Do(ref b, Act.Wounded); return; } // gassed: sleeps until a medic or the bugs carry him; never wakes by himself
        if (b.Stable && b.Heavy && b.Within < 0 /* inside a bunker no stretcher reaches him: he mends there, as before */)
        {
            // Build 5 (item 25): a heavy wound, bandaged, never gets up at the front; he bleeds out over medics.heavyBleed unless medics carry him in
            if (held) return; b.Work += Dt; if (b.Work > m.HeavyBleed) { fx.Add(FxKind.Die, i).At = 0.5f; return; } Calls(ref b, b.Work > m.HeavyBleed - m.Weak); return;
        }
        if (b.Stable)
        {
            b.Work += Dt * (q.Near == 0 ? 1 : 0.5f); if (b.Work <= _d.People.Back || held || (b.PartsLost & LimbBits) != 0 /* v0.3.1 (v031-melee, plan 07 B.6): never stands on a lost limb */) { if (!held) Do(ref b, Act.Wounded); return; }
            b.Down = false; b.Hp = b.Full * _d.People.BackHealth; b.Nerve = MathF.Max(b.Nerve, 55); SavedOne(); /* v0.1.2 (app): records */ if (b.Leg != 0) { b.Leg = 2; b.LimpUntil = (int)(_tick + m.LimpFor * ISimView.TicksPerSecond); } Do(ref b, Act.Idle); fx.Decide(i, false, Choice.GetUp, Why.Calm, b.X, b.Z); return;
        }
        b.Bleed -= Dt; if (b.Bleed <= 0) { fx.Add(FxKind.Die, i).At = 0.5f; return; } if (held || b.Killer != 0) { if (!held) Do(ref b, Act.Wounded); return; }
        if (SelfBandage(i, ref b, fx)) return; if (Spoken(i) && Near2(b, _s[_carer[i]].X, _s[_carer[i]].Z) < 9) { Do(ref b, Act.Wounded); return; } // a medic is at him: he lies still
        if (b.Crawl < 2 && CrawlsToCover(i, ref b, q)) return; Calls(ref b, b.Bleed < m.Weak);
    }

    /// <summary>He calls for a medic, an arm up while he has the strength. Inside walls nobody would see it.</summary>
    private static void Calls(ref Body b, bool weak)
    {
        b.Marks |= BodyMarks.CallsMedic; b.Job = BodyJob.CallingMedic; if (weak || b.Within >= 0) { Do(ref b, Act.Wounded); return; } b.Marks |= BodyMarks.ArmUp; Do(ref b, Act.CallMedic);
    }

    /// <summary>The owner: a downed man crawls to the nearest cover, and it is no safe state: while he crawls the bugs see him as they see any man (Prey). Chosen once each time he goes down,
    /// within medics.crawl metres; too weak, in a trench or behind cover already: he stays. True: he crawled this tick.</summary>
    private bool CrawlsToCover(int i, ref Body b, Squad q)
    {
        if (b.Crawl == 0)
        {
            b.Crawl = 2; if (b.InTrench || b.Within >= 0 || b.Bleed < _d.Medics.Weak || _d.Medics.Crawl <= 0 || (b.PartsLost & 0x18) == 0x18 && (b.PartsLost & 0x6) != 0) return false;
            if (NearCover(q, i, new Vector2(b.X, b.Z), _d.Medics.Crawl, new Vector2(b.X, b.Z)) is not { } to) return false; b.CoverX = to.X; b.CoverZ = to.Y; b.Crawl = 1;
        }
        float dx = b.CoverX - b.X, dz = b.CoverZ - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 0.5f || b.Bleed < _d.Medics.Weak) { b.Crawl = 2; return false; }
        var pace = _d.Medics.CrawlPace; Do(ref b, Act.Crawl); b.Job = BodyJob.CrawlingToCover; b.Marks |= BodyMarks.CallsMedic; Move(i, ref b, dx / d * pace, dz / d * pace, true); if (_g.NodeOn(b.X, b.Z) is var n && n != Footing.Nowhere) { Enter(ref b, n); b.Crawl = 2; } return true;
    }

    /// <summary>Any man, for himself alone: nobody came within medics.selfAfter seconds and no bug is within selfCare.rescueSafe: he binds his own wound (people.treat seconds; with a med kit,
    /// used up, at a medic's speed). The seconds run on while a medic is on his way, but he begins only when none is.</summary>
    private bool SelfBandage(int i, ref Body b, FxList fx)
    {
        if ((uint)i >= (uint)_sgSelf.Length) return false; var after = MathF.Max(0, _d.Medics.SelfAfter); if (b.Within < 0 /* inside walls the bugs outside don't stop him */ && CountNear(b.X, b.Z, _d.SelfCare?.RescueSafe ?? 15, Side.Bugs) > 0) { _sgSelf[i] = MathF.Min(_sgSelf[i], after); return false; }
        if (_sgSelf[i] < after || Spoken(i)) { _sgSelf[i] = MathF.Min(_sgSelf[i] + Dt, after); return false; }
        var kit = _itMed > 0 && Count(i, _itMed) > 0; b.Crawl = 2; b.Marks |= BodyMarks.CallsMedic; b.Job = BodyJob.Bandaging; Do(ref b, Act.Bandage); _sgSelf[i] += Dt; if (_sgSelf[i] < after + (kit ? _d.People.TreatMedic : _d.People.Treat)) return true;
        _sgSelf[i] = 0; if (kit) { TakeFrom(i, _itMed, 1); Restow(i); } fx.Add(FxKind.Heal, i, i); return true;
    }

    /// <summary>On his feet with a leg wound not yet bound, and quiet: he kneels and binds it himself. True: he is at it.</summary>
    private bool BindsLeg(int i, ref Body b, Squad q)
    {
        if (b.Leg != 1 || q.Near + q.Crowd + q.Heard > 0 || b.Threat >= 0 || (uint)i >= (uint)_sgSelf.Length) return false; b.Up = false; b.Job = BodyJob.Bandaging; Do(ref b, Act.Bandage); _sgSelf[i] += Dt; if (_sgSelf[i] < _d.People.Treat) return true;
        _sgSelf[i] = 0; b.Job = BodyJob.None; b.Leg = 2; b.Marks |= BodyMarks.Bandaged; b.LimpUntil = (int)(_tick + _d.Medics.LimpFor * ISimView.TicksPerSecond); return true;
    }

    /// <summary>A man on his feet, each tick: the marks of lying down are off him, and a bound leg stops limping in time.</summary>
    private void OnHisFeet(ref Body b)
    {
        if (b.Leg == 2 && _tick >= b.LimpUntil) b.Leg = 0; b.Marks = b.Marks & BodyMarks.Bandaged | (b.Leg != 0 ? BodyMarks.Limping : BodyMarks.None); b.Crawl = 0;
        if (b.Job is BodyJob.CrawlingToCover or BodyJob.CallingMedic || b.Job == BodyJob.Bandaging && b.Act != Act.Bandage) b.Job = BodyJob.None;
    }

    // ---- the picture

    /// <summary>How high the bed is: between the bearers' feet, so it stays level over a dip. BedLift: the same, above the drawn ground under the man on it (an open trench too, so he doesn't dip into it).</summary>
    private float BedOf(in Body a, in Body k) => (_g.Drawn(a.X, a.Z) + _g.Drawn(k.X, k.Z)) / 2 + _d.Medics.Bed;
    private float BedLift(in Body b) => (uint)b.Carrier < (uint)FirstBug && b.Helper2 - 1 is >= 0 and var k && k < FirstBug ? MathF.Max(0, BedOf(_b[b.Carrier], _b[k]) - _g.Drawn(b.X, b.Z)) : _d.Medics.Bed;

    partial void StretchersOut(Span<StretcherView> into, ref int n)
    {
        TripStretchers(into, ref n); // v0310-lift: those in a lifter's racks
        for (var i = 0; i < _medicJob.Length && n < into.Length; i++)
        {
            if (_medicJob[i] != MedBear) continue; var v = _b[i].Carries; if (v < 0 || v != _medicFor[i]) continue; ref readonly var s = ref _b[v]; var j = s.Helper2 - 1; if (j < 0 || s.Act != Act.OnStretcher) continue;
            ref readonly var a = ref _b[i]; ref readonly var k = ref _b[j]; float x = (a.X + k.X) / 2, z = (a.Z + k.Z) / 2; if (BugEyes && !WatchedAt(x, z)) continue; /* seen by the bugs, only where they watch, as the men who carry it */ into[n++] = new StretcherView(x, BedOf(a, k), z, MathF.Atan2(a.X - k.X, a.Z - k.Z), 1, a.Id, k.Id, s.Id);
        }
    }
}
