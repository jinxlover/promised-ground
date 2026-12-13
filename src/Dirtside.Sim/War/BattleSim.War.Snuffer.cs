using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

/// <summary>What a Rocket bug is doing (v0310-rocket-bug). Walks: it does as any bug of its household. Kept in saves: append only.</summary>
internal enum SnuffPhase : byte { Walks, DigsIn, Listens, Rises, Aims, Fires, Packs }

/// <summary>One Rocket bug, kept by its body's place. Id 0: nothing here. For: seconds in this phase. Quiet: seconds it has stood still (walking), or felt nothing (its stalks up). Darts: how many stand on
/// its back. Grow: seconds until the next one is grown (0: none is growing). Wait: seconds until it may let another go. HomeWait: until it may put out another fire. Fired: let go since it dug in. Left: the dart
/// of this launch is gone. Stem: which stalk fires (0 to 3). Mark: the aircraft it has chosen, Asked: the one the bug player wants first (Numbers, 0 none). Fire: it has chosen a fire, at FireX, FireZ.
/// Own: it stands at a place of its own (OwnX, OwnZ), chosen round Anchor for the household's order given at OwnFor. PostAt: the tick + 1 the Hive last sent it somewhere (0 never). Boils: its bladders were hit.
/// Died: it died with its stalks up.</summary>
internal struct SnuffState
{
    public int Id; public SnuffPhase Phase; public float For, Quiet, Grow, Wait, HomeWait; public int Darts, Fired, Mark, Asked, OwnFor, PostAt; public byte Stem;
    public bool Left, Feels, Fire, Own, Boils, Died; public float FireX, FireZ, OwnX, OwnZ, AnchorX, AnchorZ;
}

/// <summary>Bladders that boil over this tick or the next. On false: nothing here.</summary>
internal struct ScaldSpot { public bool On; public float X, Z; }

// v0.3.10 (v0310-rocket-bug, issue 80): the Rocket bug, the bugs' Snuffer. Plan 20, section 6. It puts out fires; the hottest thing in its sky is our engine. Its darts in the air: BattleSim.War.Darts.cs.
// - It is grown at the Great Comb with an ordinary household, while a Hearth stands (SnufferGrow, RaiseHouse kind NestSnuffer), and stands behind the front.
// - Standing still it digs in and listens. It feels an engine, raises its stalks, lets one or two go, packs up and walks on a little: StepSnuffer, one thread, writes _snuff.
// - SnufferTick (many threads) only does what _snuff says: it reads its own state and writes only its own body and task.
// Numbers: tactics.json snuffer. Nothing is made while the war runs: _snuff is sized once to the bodies.
public sealed partial class BattleSim
{
    private SnuffState[] _snuff = [];
    private readonly ScaldSpot[] _scald = new ScaldSpot[8];
    /// <summary>The living Rocket bugs' bodies: found again once a second (StepDarts) and when one is raised (RaiseHouse).</summary>
    private readonly int[] _snuffers = new int[32]; private int _snufferN;
    /// <summary>By aircraft: the tick + 1 at which the bugs last saw or felt it in the air (0: never).</summary>
    private readonly int[] _craftSeen = new int[MostCraft];
    /// <summary>What the Hive knows of our sky: where it has seen aircraft, the later the heavier; when it first did, and when it last grew a Rocket bug (ticks + 1, 0 never).</summary>
    private bool _airSeen; private float _airX, _airZ; private int _airSince, _snufferRaised;

    private BattleData.SnufferData Sn => _d.Snuffer;

    partial void SnufferClears(KeptBy what, int at, int from)
    {
        if (what == KeptBy.Body && (uint)at < (uint)_snuff.Length) _snuff[at] = (uint)from < (uint)_snuff.Length ? _snuff[from] : default;
        if (what != KeptBy.Craft) return; if ((uint)at < (uint)_craftSeen.Length) _craftSeen[at] = 0;
    }

    // ---- Who

    /// <summary>The household's living Rocket bug (its body), or -1. One thread.</summary>
    private int SnufferOf(Household h) { for (var n = 0; n < _snufferN; n++) { var i = _snuffers[n]; if (_b[i].Group == h.I && SnufferLives(i)) return i; } return -1; }
    private bool SnufferLives(int i) => (uint)i < (uint)_b.Length && _b[i].Role == Role.Snuffer && _b[i].Alive && !_b[i].Gone;
    private bool StalksUp(in SnuffState w) => w.Phase is SnuffPhase.Rises or SnuffPhase.Aims or SnuffPhase.Fires;

    private void FindSnuffers()
    {
        _snufferN = 0; foreach (var h in _houses) for (var i = h.First; i < h.First + h.Used && _snufferN < _snuffers.Length; i++) if (SnufferLives(i)) _snuffers[_snufferN++] = i;
    }

    /// <summary>Rocket bugs alive now, with those waiting in every place's queue.</summary>
    private int SnuffersAlive()
    {
        var n = 0; for (var k = 0; k < _snufferN; k++) if (SnufferLives(_snuffers[k])) n++; foreach (var p in _hive.Places) for (var q = 0; q < p.QueueN && q < p.Queue.Length; q++) if (p.Queue[q] / 1000 == NestSnuffer) n++; return n;
    }

    // ---- Growing one

    /// <summary>A Hearth stands: without one there are no new Rocket bugs, and no new darts.</summary>
    private bool HearthStands() { var kind = BuildingKind("hearth"); if (kind < 0) return false; foreach (var s in _w!.Buildings) if (s.Kind == kind && s.Stands && s.Side == Side.Bugs) return true; return false; }

    /// <summary>Why the bug player may not grow one here ("": he may).</summary>
    private string SnufferMakeWhy(int place) => SnufferKind < 0 ? "kind" : place != 0 ? "place" : !HearthStands() ? "hearth" : SnuffersAlive() >= Sn.Most ? "room" : "";

    /// <summary>The computer Hive: its first once its bugs have seen an aircraft of ours, the next not before snuffer.every seconds.</summary>
    private bool SnufferGrow()
    {
        if (!SnufferMay(out var make) || !CanPay(Side.Bugs, make.Cost)) return false; var m = _hive; var p = m.Places[0]; var size = _d.Household.Size;
        var at = FreeHouse(); if (at < 0) return false; var spot = SpotFor(0, at); Pay(Side.Bugs, make.Cost); var got = RaiseNest(size, SeamFor(), spot.X, spot.Y, -1, NestSnuffer); if (got < 0) { PayBack(Side.Bugs, make.Cost); return false; }
        var h = _houses[got]; m.Seat.Forget(got); m.PlaceOf[got] = 0; SetDoing(got, HiveMind.Home); m.Wild[got] = false; m.Cut[got] = -1; if (PlaceAwake(got)) h.Awake = true;
        p.LastRaise = _tick; p.Bugs += h.Able; p.Nests++; m.Raised++; m.PaidNests++; for (var i = h.First; i < h.First + h.Used; i++) m.Grown[_b[i].Shell]++;
        _snufferRaised = (int)_tick + 1; Think("A Rocket bug is grown", spot.X, spot.Y); return true;
    }

    /// <summary>It would grow one now if it had the goods: SnufferGrow, and whether it is worth saving for one (SnufferSaves).</summary>
    private bool SnufferMay(out BattleData.MakeData make)
    {
        make = null!; var m = _hive; if (!_airSeen || SnufferKind < 0 || m.Places.Count == 0 || _snufferRaised > 0 && (_tick + 1 - _snufferRaised) * Dt < Sn.Every || NestMakeOf(NestSnuffer) is not { } row) return false;
        make = row; var p = m.Places[0]; var size = _d.Household.Size; if (p.State != HivePlace.Standing || _w!.Hive.Ruin || (_tick + 1 - _airSince) * Dt < row.Seconds /* its first is grown from when an aircraft was first seen: the ordinary households start the place's own clock (LastRaise) again long before this */ || p.Bugs + size > p.Room) return false;
        var total = 0; foreach (var q in m.Places) if (q.State == HivePlace.Standing) total += q.Bugs; return total + size <= _d.Hive.Most && SnufferMakeWhy(0).Length == 0;
    }

    /// <summary>The computer Hive sends one to stand behind its front, where our aircraft have passed most. None of ours known, or the front at its door: it stays at home.</summary>
    private void PostSnuffers()
    {
        if (!_airSeen || PersonBugs || On(CheatKind.CommandBugs)) return; var m = _hive; var back = (Sn.Behind + Sn.BehindMost) / 2;
        for (var n = 0; n < _snufferN; n++)
        {
            var i = _snuffers[n]; ref var w = ref _snuff[i]; var h = _houses[_b[i].Group]; if (w.Id != _b[i].Id || w.PostAt > 0 && (_tick + 1 - w.PostAt) * Dt < Sn.Posts || !Free(h) || h.Plan == Plan.Attack) continue;
            var k = NearestPlace(_airX, _airZ); if (k < 0) continue; var p = m.Places[k]; if (NearestKnown(k == 0 ? TheHive : k, p.X, p.Z, out var fx, out var fz) is var far && (far >= float.MaxValue || far <= back)) continue;
            float x = fx + (p.X - fx) / far * back, z = fz + (p.Z - fz) / far * back; for (var t = 0; t < 10 && !InNestRange(x, z); t++) { x += (p.X - x) * 0.2f; z += (p.Z - z) * 0.2f; } // never out of the Hive's reach
            w.PostAt = (int)_tick + 1; if (Dist(x, z, h.GoX, h.GoZ) < Sn.Moves) continue; WakeSnuffers(h); DecideAs(h, new Told(OrderKind.Move, 0, x, z), true);
        }
    }
    private void WakeSnuffers(Household h) { if (!h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; } if ((uint)h.I < (uint)_hive.Deep.Length) _hive.Deep[h.I] = false; }

    // ---- What the bugs see of our sky

    /// <summary>Twice a second: which of our aircraft in the air some linked bug sees (bugPlayer.seesCraft; less at night unless light falls on it), or a Rocket bug feels.</summary>
    private void SeeCraft()
    {
        var m = _hive; for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c)) continue; var reach = Bp.SeesCraft * (LitAt(c.X, c.Z) ? 1 : 1 + (Math.Clamp(Bp.SeesCraftNight, 0, 1) - 1) * _dark); var seen = false;
            for (var n = 0; n < _snufferN && !seen; n++) { var i = _snuffers[n]; seen = SnufferLives(i) && Linked(_houses[_b[i].Group]) && Feels(_b[i].X, _b[i].Z, c); }
            foreach (var h in _houses) { if (seen) break; if (h.Used == 0 || h.Able == 0 || !Linked(h) || Dist(h.X, h.Z, c.X, c.Z) > reach) continue; seen = !HillBetween(h.X, _g.Drawn(h.X, h.Z) + 2, h.Z, c.X, c.Y, c.Z); }
            if (!seen) continue; _craftSeen[k] = (int)_tick + 1; if (!_airSeen) { _airSeen = true; _airSince = (int)_tick + 1; _airX = c.X; _airZ = c.Z; } else { _airX += (c.X - _airX) * 0.02f; _airZ += (c.Z - _airZ) * 0.02f; }
        }
    }
    private bool Linked(Household h) => (uint)h.I < (uint)_hive.Cut.Length && _hive.Cut[h.I] < 0 && !_hive.Wild[h.I];
    /// <summary>The bugs know where this aircraft is now. Any thread: reads only.</summary>
    private bool CraftKnown(int k) => _craftSeen[k] > 0 && _tick + 1 - _craftSeen[k] <= ISimView.TicksPerSecond;

    /// <summary>A Rocket bug at x, z feels this engine: near enough (further at night, when all else is cold), not hidden by the warm ground, no hill between.</summary>
    private bool Feels(float x, float z, in CraftSlot c)
    {
        var d = Dist(x, z, c.X, c.Z); if (d > Sn.Feels + (Sn.FeelsNight - Sn.Feels) * _dark || Hidden(c, d)) return false; return !HillBetween(x, _g.Drawn(x, z) + Sn.Top, z, c.X, c.Y, c.Z);
    }
    /// <summary>Too near the warm earth to be felt from d metres off.</summary>
    private bool Hidden(in CraftSlot c, float d) => d > Sn.LowFrom && c.Y - _g.Drawn(c.X, c.Z) < Sn.Low;
    /// <summary>The ground stands between two points (metres above sea level). It makes no ground pages.</summary>
    private bool HillBetween(float ax, float ay, float az, float bx, float by, float bz)
    {
        var n = Math.Clamp((int)(Dist(ax, az, bx, bz) / 30), 1, 40); for (var j = 1; j < n; j++) { var t = j / (float)n; if (ay + (by - ay) * t < _g.Drawn(ax + (bx - ax) * t, az + (bz - az) * t)) return true; } return false;
    }

    // ---- Its step (StepDarts, one thread)

    private void StepSnuffer(int i)
    {
        if (!SnufferLives(i)) return; ref var b = ref _b[i]; ref var w = ref _snuff[i]; var d = Sn; var h = _houses[b.Group]; if (w.Id != b.Id) w = new SnuffState { Id = b.Id, Darts = d.Darts };
        w.For += Dt; w.Wait = MathF.Max(0, w.Wait - Dt); w.HomeWait = MathF.Max(0, w.HomeWait - Dt); GrowDart(ref w);
        if (!b.Able || b.Where != 0 || b.Move != 0 || Rises(b) || Errand(i) != ErrandNone) { Into(ref w, SnuffPhase.Walks); return; }
        var look = (_tick + i) % 4 == 0; var settled = w.Phase is not (SnuffPhase.Walks or SnuffPhase.Packs);
        if (look && settled && Closest(b.X, b.Z, d.Near, Side.Humans, true) >= 0) { Into(ref w, SnuffPhase.Walks); return; } // a man in its face: it fights him as any bug would
        if (look && settled && w.Phase != SnuffPhase.Fires) { w.Mark = MarkFor(i, b, ref w); if (w.Feels) WakeSnuffers(h); else if (w.Mark == 0) FireFor(b, h, ref w); }
        ref readonly var t = ref _task[i]; var leaves = Dist(b.X, b.Z, t.X, t.Z) > d.Leaves; switch (w.Phase)
        {
            case SnuffPhase.Walks:
                w.Quiet = b.Threat < 0 && b.VX * b.VX + b.VZ * b.VZ < 0.04f ? w.Quiet + Dt : 0; if (w.Quiet >= d.Settle && !leaves && look && Closest(b.X, b.Z, d.Near, Side.Humans, true) < 0) Into(ref w, SnuffPhase.DigsIn); break;
            case SnuffPhase.DigsIn: if (w.For >= d.SetUp) Into(ref w, SnuffPhase.Listens); break;
            case SnuffPhase.Listens: if (leaves) Into(ref w, SnuffPhase.Packs); else if (w.Darts > 0 && (w.Feels || w.Fire)) Into(ref w, SnuffPhase.Rises); break;
            case SnuffPhase.Rises: if (w.For >= d.Rise) Into(ref w, SnuffPhase.Aims); break;
            case SnuffPhase.Aims:
                w.Quiet = w.Feels || w.Fire ? 0 : w.Quiet + Dt; if (leaves) { Into(ref w, SnuffPhase.Packs); break; }
                if (w.Darts <= 0 || w.Fired >= d.AtOnce || w.Fired > 0 && w.Quiet >= d.Gap) { WalksOn(b, h, t, ref w); Into(ref w, SnuffPhase.Packs); break; } // it has shown where it stands
                if (w.Quiet >= d.Calm) { Into(ref w, SnuffPhase.Packs); break; }
                if ((w.Mark != 0 || w.Fire) && w.Wait <= 0 && DartsUp(b.Id, out var all) < d.AtOnce && all < d.InAir) { Into(ref w, SnuffPhase.Fires); w.Stem = (byte)Math.Clamp(w.Darts - 1, 0, 3); w.Left = false; } break;
            case SnuffPhase.Fires:
                if (!w.Left && w.For >= d.LetGo) { w.Left = true; LetGo(b, ref w); } if (w.For >= d.Launch) Into(ref w, SnuffPhase.Aims); break;
            case SnuffPhase.Packs: if (w.For >= d.PackUp) { w.Fired = 0; Into(ref w, SnuffPhase.Walks); } break;
        }
    }
    private static void Into(ref SnuffState w, SnuffPhase to) { if (w.Phase == to) return; w.Phase = to; w.For = w.Quiet = 0; if (to is SnuffPhase.Walks or SnuffPhase.Packs) { w.Mark = 0; w.Feels = w.Fire = false; } }

    /// <summary>One dart at a time: paid for when it starts, and only while a Hearth stands (looked at once a second).</summary>
    private void GrowDart(ref SnuffState w)
    {
        if (w.Darts >= Sn.Darts) { w.Grow = 0; return; } if (w.Grow > 0 && w.Grow - Dt > 0) { if (_tick % ISimView.TicksPerSecond == 0 && !HearthStands()) w.Grow += 1; w.Grow -= Dt; return; }
        if (w.Grow > 0) { w.Grow = 0; w.Darts++; return; } if (_tick % ISimView.TicksPerSecond != 0) return;
        var cost = new Cost(0, 0, Sn.Coal, Sn.Food); if (!CanPay(Side.Bugs, cost) || !HearthStands()) return; Pay(Side.Bugs, cost); w.Grow = MathF.Max(Dt, Sn.Regrow);
    }

    /// <summary>The aircraft it would fire at now: in the air, within its darts' reach and not too near; the one asked for first, else the nearest. Linked ones leave an aircraft that another has chosen.</summary>
    private int MarkFor(int i, in Body b, ref SnuffState w)
    {
        w.Feels = false; var best = 0; var bd = float.MaxValue; if (w.Asked != 0 && CraftAt(w.Asked) < 0) w.Asked = 0;
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c) || c.Doing == CraftDoing.Falling) continue; if (!Feels(b.X, b.Z, c)) continue; w.Feels = true;
            var d = Dist(b.X, b.Z, c.X, c.Z); if (d < Sn.Least || d > Sn.Reach) continue; if (c.Number == w.Asked) return c.Number; if (d >= bd || Taken(i, b, c.Number)) continue; bd = d; best = c.Number;
        }
        return best;
    }
    private bool Taken(int i, in Body b, int craft)
    {
        if (!Linked(_houses[b.Group])) return false; for (var k = 0; k < _darts.Length; k++) if (_darts[k].Number != 0 && _darts[k].Target == craft && _darts[k].From != b.Id) return true;
        for (var n = 0; n < _snufferN; n++) { var j = _snuffers[n]; if (j != i && _snuff[j].Phase == SnuffPhase.Fires && _snuff[j].Mark == craft && Linked(_houses[_b[j].Group])) return true; } return false;
    }

    /// <summary>At home, when the sky is quiet, it does its work: a fire near it gets a dart now and then.</summary>
    private void FireFor(in Body b, Household h, ref SnuffState w)
    {
        w.Fire = false; if (w.HomeWait > 0 || w.Darts < Sn.Darts || (uint)h.I >= (uint)_hive.Doing.Length || _hive.Doing[h.I] != HiveMind.Home || h.Plan == Plan.Attack) return; var now = _tick * Dt; var bd = Sn.Home;
        for (var c = 0; c < _fireN; c++) { ref readonly var f = ref _fires[c]; var d = Dist(b.X, b.Z, f.X, f.Z); if (f.Until <= now || d < Sn.HomeLeast /* nearer, a missile that leaves upright flies over it */ || d >= bd) continue; bd = d; w.Fire = true; w.FireX = f.X; w.FireZ = f.Z; }
    }

    /// <summary>It has fired: it goes moves metres on round the place its household gave it, and settles again.</summary>
    private void WalksOn(in Body b, Household h, in Task t, ref SnuffState w)
    {
        if (!w.Own || w.OwnFor != h.Since) { w.AnchorX = t.X; w.AnchorZ = t.Z; w.OwnFor = h.Since; w.Own = false; } var edge = _g.Half - 20; var from = _dice.Range(0, MathF.Tau);
        for (var n = 0; n < 8; n++)
        {
            var a = from + n * MathF.Tau / 8; float x = w.AnchorX + MathF.Sin(a) * Sn.Moves, z = w.AnchorZ + MathF.Cos(a) * Sn.Moves;
            if (MathF.Abs(x) > edge || MathF.Abs(z) > edge || Dist(x, z, b.X, b.Z) < Sn.Moves * 0.7f || _g.Stuck(x, z) || Closest(x, z, Sn.Moves, Side.Humans, true) >= 0) continue; w.OwnX = x; w.OwnZ = z; w.Own = true; return;
        }
    }

    // ---- Its own tick (many threads: its own body and task only)

    partial void SnufferTick(int i, ref Body b, Household h, ref Task t, FxList fx, ref bool took)
    {
        if ((uint)i >= (uint)_snuff.Length) return; ref readonly var w = ref _snuff[i]; if (w.Id != b.Id) return;
        if (w.Own && w.OwnFor == h.Since) { t.Duty = Duty.Mass; t.X = w.OwnX; t.Z = w.OwnZ; t.Node = t.Other = -1; }
        else if (t.Duty == Duty.Attack)
        {
            float dx = b.X - h.GoX, dz = b.Z - h.GoZ, d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)), back = (Sn.Behind + Sn.BehindMost) / 2; // it never goes in with them: it stands behind
            t.Duty = Duty.Mass; t.Node = t.Other = -1; t.X = d > back ? h.GoX + dx / d * back : b.X; t.Z = d > back ? h.GoZ + dz / d * back : b.Z;
        }
        if (w.Phase == SnuffPhase.Walks || b.Move != 0 || b.Where != 0 || Errand(i) != ErrandNone || b.Climb > 0) return;
        took = true; Move(i, ref b, 0, 0, false); b.Threat = -1;
        Do(ref b, w.Phase switch { SnuffPhase.DigsIn => Act.Burrow, SnuffPhase.Rises => Act.Lift, SnuffPhase.Aims => Act.Aim, SnuffPhase.Fires => Act.Fire, SnuffPhase.Packs => Act.SetDown, _ => w.Grow > 0 ? Act.Reload : Act.Burrow });
    }

    partial void SnufferDoing(int i, ref byte doing)
    {
        if ((uint)i >= (uint)_snuff.Length) return; ref readonly var w = ref _snuff[i]; if (w.Id != _b[i].Id) return;
        if (w.Phase == SnuffPhase.DigsIn) doing = BugDigsIn; else if (StalksUp(w)) doing = BugFeels; else if (w.Phase == SnuffPhase.Listens) doing = w.Grow > 0 ? BugGrows : BugFeels;
    }

    /// <summary>For the view: the darts on its back (the low three bits of Rockets; the other five how far the next has grown, 0 none growing, else 1 to 31), and which stalk fires (dead: 1 when it died with them up).</summary>
    private void SnufferView(int i, ref BodyView v)
    {
        if ((uint)i >= (uint)_snuff.Length) return; ref readonly var w = ref _snuff[i]; if (w.Id != _b[i].Id) return; v.Rockets = (byte)(Math.Clamp(w.Darts, 0, 4) | (w.Grow > 0 ? 1 + (int)(30 * Math.Clamp(1 - w.Grow / MathF.Max(Dt, Sn.Regrow), 0, 1)) : 0) << 3); v.Legs = _b[i].Act == Act.Dead ? (byte)(w.Died ? 1 : 0) : w.Stem;
    }

    /// <summary>For the bug player's panel: the Rocket bugs with a household, their darts, and the seconds until the next one is grown (0: none is growing).</summary>
    private void SnufferCount(Household h, out int many, out int darts, out float next)
    {
        many = darts = 0; next = 0; for (var n = 0; n < _snufferN; n++)
        {
            var i = _snuffers[n]; if (_b[i].Group != h.I || !SnufferLives(i) || (uint)i >= (uint)_snuff.Length || _snuff[i].Id != _b[i].Id) continue;
            many++; darts += _snuff[i].Darts; var g = _snuff[i].Grow; if (g > 0 && (next <= 0 || g < next)) next = g;
        }
    }

    /// <summary>The bug player's right click on an aircraft: that one first, if his bugs know where it is. The household stays where it is.</summary>
    private void SnufferAsked(in Told o)
    {
        if (NestOf(o.Group) is not { } h || SnufferOf(h) is not (>= 0 and var i) || (uint)i >= (uint)_snuff.Length || _snuff[i].Id != _b[i].Id) { _bugWhy = "kind"; return; }
        if (!Linked(h)) { _bugWhy = "reach"; return; } var k = CraftAt(o.What); if (k < 0 || !CraftKnown(k) && !WatchedByBugs(_craft[k].X, _craft[k].Z)) { _bugWhy = "reach"; return; } WakeSnuffers(h); _snuff[i].Asked = o.What;
    }
    /// <summary>The bugs' own eyes, whoever is reading now: an online bug player's orders are carried out while the host's side looks (v0.3.10).</summary>
    private bool WatchedByBugs(float x, float z) => BugsSeated && _w!.BugSight.Watched(x, z);

    // ---- Its weak side

    /// <summary>A hit that came from its tail's side while the darts stand: it goes into the bladders at their roots. from: where the hit came from (radians).</summary>
    private void Bladders(int i, in Body b, float from, ref float times)
    {
        if ((uint)i >= (uint)_snuff.Length) return; ref var w = ref _snuff[i]; if (w.Id != b.Id || w.Darts <= 0 || !StalksUp(w) || MathF.Abs(Angle(b.Yaw, from)) < MathF.PI - Sn.RearArc * MathF.PI / 180) { w.Boils = false; return; }
        times *= MathF.Max(1, Sn.Bladder); w.Boils = true;
    }

    partial void KilledSnuffer(int i, ref Body b)
    {
        if ((uint)i >= (uint)_snuff.Length) return; ref var w = ref _snuff[i]; if (w.Id != b.Id) return; RocketDied(b); w.Died = StalksUp(w); w.Phase = SnuffPhase.Walks; w.Mark = w.Asked = 0; w.Grow = 0;
        if (w.Boils) for (var n = 0; n < _scald.Length; n++) if (!_scald[n].On) { _scald[n] = new ScaldSpot { On = true, X = b.X, Z = b.Z }; break; } w.Boils = false;
    }

    /// <summary>The bladders that boiled over: whoever stands near is scalded, theirs too.</summary>
    private void StepScalds()
    {
        for (var n = 0; n < _scald.Length; n++)
        {
            if (!_scald[n].On) continue; float x = _scald[n].X, z = _scald[n].Z, r = Sn.Scald, half = _g.Half; _scald[n] = default; _h.Add(new Happening(HappeningKind.Blast, 0, -1, -1, SnufferDart, x, z, 1, Vector3.UnitY, Sn.Kg)); var x1 = HashAxis(x + r, half);
            for (var cz = HashAxis(z - r, half); cz <= HashAxis(z + r, half); cz++) for (var cx = HashAxis(x - r, half); cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
                {
                    var i = _hashAt[e].I; ref var b = ref _b[i]; if (!b.Alive || b.Gone || b.Riding || InBuilding(b) || b.Air > 0 || b.Side == Side.Humans && IsVehicle(i)) continue; var d = Dist(b.X, b.Z, x, z); if (d > r) continue; var harm = Sn.ScaldHarm * (1 - 0.5f * d / r);
                    if (b.Side == Side.Humans) HurtPerson(i, harm, Vector3.UnitY, 0, 0, _d.People.Down, 0, LossCause.BugSpit); else { b.Hurt = 1; b.Hp -= harm; if (b.Hp <= 0) Kill(i, Vector3.UnitY, 0, 0); }
                }
            }
        }
    }
}
