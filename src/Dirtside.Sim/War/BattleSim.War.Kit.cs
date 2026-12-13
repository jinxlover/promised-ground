using System.Numerics;

namespace Dirtside.Sim.Battle;

// Squad kit and veterancy (plan K, the owner's item 23). TRACK "kit-vet" OWNS THIS FILE.
// Kit lives on the man: his Role (his weapon) and Body.Kit, a bit for each kit kind he carries. The squad's kit is what its living men carry (standing, down or in a ward):
// Build 5 (item 25): squads are never refilled, so a dead man's kit is gone with him and the hall may fit it again; a man keeps his kit through medics, Detach and joining, and bands (which never move men between squads) keep it all. Kit is fitted only at a fitting hall, one at a time, while the squad
// stands within the hall's reach; it is paid once, when the fitting starts. Each squad has war.json kit.slots slots; each kit once. Engineers take no kit.
// Veterancy is never bought: Body.Xp comes only from battle (BattleSim.War.Steady.cs Lives, and kills and wounds in BattleSim.Fight.cs). Nothing here raises it.
public sealed partial class BattleSim
{
    // ---- What the player sees

    public int CopyKits(Span<KitInfo> into)
    {
        if (_w is null) return 0; var n = Math.Min(_d.Kits.Length, into.Length); for (var k = 0; k < n; k++) { var d = _d.Kits[k]; into[k] = new KitInfo(k, d.Name, d.Shown, d.Means, d.Cost, d.Seconds, LockOf(d.Needs)); } return n;
    }

    /// <summary>"Squad 3 must come to the fitting hall", "for squad 3": made once for each squad.</summary>
    [Save.Made("words made from a number")] private string[]? _comeTo, _forSquad;
    private string ComeTo(int squad) { _comeTo ??= new string[Infantry]; return _comeTo[squad] ??= $"Squad {squad + 1} must come to the fitting hall"; }
    private string ForSquad(int squad) { if ((uint)squad >= (uint)Infantry) return ""; _forSquad ??= new string[Infantry]; return _forSquad[squad] ??= $"for squad {squad + 1}"; }

    /// <summary>A fitting hall's line for <see cref="IWar.CopyQueue"/>: Make is the kit, Why says which squad it is for, or why the first one waits.</summary>
    private int CopyKitQueue(Structure s, Span<QueueNow> into)
    {
        var n = 0; for (var k = 0; k < s.Queue.Count && n < into.Length; k++) { var f = k < s.For.Count ? s.For[k] : -1; into[n++] = new QueueNow(s.Queue[k], k == 0 ? s.Part : 0, k == 0 && s.Paid, k == 0 && s.Why != "" ? s.Why : ForSquad(f)); }
        return n;
    }

    // ---- Kit on the man

    /// <summary>The job a kit gives its riflemen (war.json kits swap), or Rifleman when it gives none.</summary>
    private Role KitRole(int kit) => (uint)kit < (uint)_d.Kits.Length && _d.Kits[kit].Swap is { } swap && Enum.TryParse<Role>(swap, true, out var r) ? r : Role.Rifleman;
    /// <summary>Every kit kind the squad's men carry, the dead among them (their places keep it for the next man).</summary>
    private ushort KitsOf(Squad q) { ushort m = 0; for (var i = q.First; i < q.First + Filled(q); i++) if (_b[i].Alive && !_b[i].Gone) m |= _b[i].Kit; return m; }
    /// <summary>Its places that have had a man since it was raised (a squad of a war is raised into a free one, and Engineers use only four), so an older squad's dead leave no kit in it.</summary>
    private static int Filled(Squad q) => q.Spare ? Math.Clamp(q.Used, 0, q.Count) : q.Count;
    /// <summary>How many men it has had, those who were moved out of it alive (split off, joined another squad) left out: what its losses are counted against.</summary>
    private static int HadMen(Squad q) => Math.Max(0, Filled(q) - q.MovedOut);
    /// <summary>Kit kinds waiting at any fitting hall for this squad.</summary>
    private ushort KitsWaiting(int squad) { ushort m = 0; foreach (var s in _w!.Buildings) if (s.Side == Side.Humans && s.Queue.Count > 0 && KindOf(s).Does == Purpose.Fitting) for (var k = 0; k < s.Queue.Count && k < s.For.Count; k++) if (s.For[k] == squad && (uint)s.Queue[k] < 16u) m |= (ushort)(1 << s.Queue[k]); return m; }

    /// <summary>Grenades this man may carry: the most any of his kits gives (baskets), else the usual.</summary>
    private int GrenadesMost(in Body b) { var most = _d.Grenade.Each; for (int m = b.Kit; m != 0; m &= m - 1) { var k = BitOperations.TrailingZeroCount(m); if (k < _d.Kits.Length) most = Math.Max(most, _d.Kits[k].Grenades); } return most; }
    /// <summary>Metres his kit adds to his throw.</summary>
    private float KitReach(in Body b) { var r = 0f; for (int m = b.Kit; m != 0; m &= m - 1) { var k = BitOperations.TrailingZeroCount(m); if (k < _d.Kits.Length) r += _d.Kits[k].Reach; } return r; }
    /// <summary>How quickly he treats: 1, plus the share his kit adds (the stretcher pair).</summary>
    private float TreatBy(in Body b) { var t = 1f; for (int m = b.Kit; m != 0; m &= m - 1) { var k = BitOperations.TrailingZeroCount(m); if (k < _d.Kits.Length) t += _d.Kits[k].Treat; } return t; }
    /// <summary>v0.1.2 (sergeant W5): smoke tins he carries (items.json item_smoke_tin); a man without a kit row (a battle's): his grenades if he has the smoke tin kit.</summary>
    private int Tins(int i, in Body b) => Kitted(i) ? Count(i, _itSmoke) : SmokeTins(b) ? b.Grenades : 0;
    /// <summary>One smoke tin thrown (his own row: any thread).</summary>
    private void UseTin(int i, ref Body b) { if (Kitted(i)) { TakeFrom(i, _itSmoke, 1); Restow(i); } else b.Grenades--; }
    /// <summary>The smoke tin kit fitted: one grenade of his becomes smoke tins (war.json kits smoke). One thread.</summary>
    private void SmokeKit(int i, int tins) { if (!Kitted(i) || _itSmoke <= 0) return; Fold(i); TakeFrom(i, _itGrenade, 1); AddTo(i, _itSmoke, tins); Restow(i); }
    /// <summary>He carries a smoke tin kit.</summary>
    private bool SmokeTins(in Body b) { for (int m = b.Kit; m != 0; m &= m - 1) { var k = BitOperations.TrailingZeroCount(m); if (k < _d.Kits.Length && _d.Kits[k].Smoke > 0) return true; } return false; }
    /// <summary>Armour of a man against a hit pushing him along Push: his kit's (shell plate) and his level's (the veteran's slabs), on his front and sides only (a hit from behind
    /// meets none; one with no side to it, as fire from above, meets it). A hit on him is divided by 1 + this.</summary>
    private float ArmourOf(in Body b, Vector3 push) { if (push.X * push.X + push.Z * push.Z > 1e-4f && MathF.Abs(Angle(b.Yaw, MathF.Atan2(-push.X, -push.Z))) > 2.2f) return 0; var a = Step(b.Level)?.Armour ?? 0; for (int m = b.Kit; m != 0; m &= m - 1) { var k = BitOperations.TrailingZeroCount(m); if (k < _d.Kits.Length) a += _d.Kits[k].Armour; } return MathF.Max(0, a); }

    // ---- Veterancy on the man (earned in Steady.cs Lives and Fight.cs; never bought)

    /// <summary>A level's numbers; null for level 0 (green: as always).</summary>
    private BattleData.LevelData? Step(int level) { var s = _d.Veterancy.Levels; return s is null || level <= 0 || level > s.Length ? null : s[level - 1]; }
    private int Levels => _d.Veterancy.Levels?.Length ?? 0;
    /// <summary>His level follows his Xp up; each step's walk is put on his pace once.</summary>
    private void Rise(ref Body b)
    {
        var s = _d.Veterancy.Levels; if (s is null) return; while (b.Level < s.Length && b.Xp >= s[b.Level].Xp) { var was = Step(b.Level)?.Walk ?? 1; b.Level++; b.Pace *= (Step(b.Level)?.Walk ?? 1) / MathF.Max(0.1f, was); }
    }
    /// <summary>A bug brought down by one of ours: he and his squad mates live through it. One thread (Carry).</summary>
    private void Earned(int by, int kind)
    {
        if (_w is null || (uint)by >= (uint)_b.Length || _b[by].Side != Side.Humans) return; var v = _d.Veterancy; _b[by].Xp += kind == Shoveller ? v.KillShield : kind == BierKind ? v.KillBier : kind == VergerKind ? v.KillVerger : v.Kill; if (_b[by].InTrench || DugIn(_b[by])) _hive.TrenchLost++; /* v0.3.3 (v033-hill): a bug shot down from a trench or hole teaches "hill" */
        var q = _squads[_b[by].Group]; for (var i = q.First; i < q.First + q.Count; i++) if (i != by && _b[i].Able) _b[i].Xp += v.Mate;
    }

    // ---- Kit in use (many threads: writes only his own body and deeds)

    /// <summary>What kit makes a man do by itself. A smoke tin: as his squad is ordered back (O), every third man throws one between them and the bugs (it is one of his grenades).
    /// Charges: the squad's engineer near a bug burrow sets one on it (war.json kits charges; he carries them in Mounds). True: that was his tick.</summary>
    private bool KitDeeds(int i, ref Body b, Squad q, bool think, FxList fx)
    {
        if (FlareKit(i, ref b, q, fx)) return true; // v0.3.2 (v032-field, G16): a flare over bugs heard in the dark (BattleSim.War.Flares.cs)
        if (q.Order == Order.FallBack && _tick - q.Since < 40 && b.Grenade <= 0 && b.Slot % 3 == 0 && Tins(i, b) > 0)
        {
            float ax = q.X - q.FleeX, az = q.Z - q.FleeZ, l = MathF.Sqrt(ax * ax + az * az); if (l < 1) return false; const float far = 12; float x = b.X + ax / l * far, z = b.Z + az / l * far;
            UseTin(i, ref b); b.Grenade = 10; b.Up = b.InTrench; b.Act = Act.Throw; b.ActTime = 0; b.Yaw = b.AimYaw = MathF.Atan2(ax, az); ref var f = ref fx.Add(FxKind.Throw, i); f.X = x; f.Z = z; f.P = 1; f.Q = _d.Mortar.SmokeWall; f.W = SmokeShell; fx.Decide(i, false, Choice.Grenade, Why.Ordered, x, z); return true;
        }
        if ((uint)q.I < (uint)_sgSmokeBy.Length && _sgSmokeBy[q.I] == i && b.Grenade <= 0 && Tins(i, b) > 0 && b.Act != Act.Throw && q.SeenN > 0) // v0.1.2 (sergeant W5): crossing open ground under fire, between them and the bugs
        {
            _sgSmokeBy[q.I] = -1; ref var t = ref _s[q.Seen[0]]; float ax = t.X - b.X, az = t.Z - b.Z, l = MathF.Sqrt(ax * ax + az * az); if (l < 4) return false; var far = MathF.Min(14, l * 0.5f); float x = b.X + ax / l * far, z = b.Z + az / l * far;
            UseTin(i, ref b); b.Grenade = 6; b.Up = b.InTrench; b.Act = Act.Throw; b.ActTime = 0; b.Yaw = b.AimYaw = MathF.Atan2(ax, az); ref var f = ref fx.Add(FxKind.Throw, i); f.X = x; f.Z = z; f.P = 1; f.Q = _d.Mortar.SmokeWall; f.W = SmokeShell; fx.Decide(i, false, Choice.Grenade, (uint)q.I < (uint)_sgPinnedSmoke.Length && _sgPinnedSmoke[q.I] >= 0 ? Why.Pinned : Why.InTheOpen, x, z); return true; /* v0.3.2 (v032-field): pinned */
        }
        if ((uint)q.I < (uint)_sgHoleBy.Length && _sgHoleBy[q.I] == i && b.Act != Act.Throw) // v0.3.1 (plan 05 M-n): the sergeant told him to put a grenade into a bug hole
        {
            _sgHoleBy[q.I] = -1; float ax = _sgHoleX[q.I] - b.X, az = _sgHoleZ[q.I] - b.Z, l = MathF.Sqrt(ax * ax + az * az); var g = _d.Grenade;
            if (b.Grenades <= 0 || b.Grenade > 0 || l < 4 || l > g.Reach + KitReach(b) || CountNear(_sgHoleX[q.I], _sgHoleZ[q.I], _d.Squads.GrenadeSafe, Side.Humans) > 0) return false;
            b.Grenades--; b.Grenade = b.Dice.Range(5, 10); b.Up = b.InTrench; b.Act = Act.Throw; b.ActTime = 0; b.Yaw = b.AimYaw = MathF.Atan2(ax, az); ref var f = ref fx.Add(FxKind.Throw, i); f.X = _sgHoleX[q.I]; f.Z = _sgHoleZ[q.I]; f.P = 0.5f + g.Fly * l / MathF.Max(1, g.Reach) + g.Fuse; f.W = Grenade; fx.Decide(i, false, Choice.Grenade, Why.Dangerous, f.X, f.Z); return true;
        }
        if (!think || b.Role != Role.Engineer || b.Mounds <= 0 || b.Act == Act.Throw) return false;
        var all = _w!.Buildings; for (var k = 0; k < all.Count; k++)
        {
            var s = all[k]; if (s.Side != Side.Bugs || s.Ruin || KindOf(s).Does is not (Purpose.Burrow or Purpose.BugHole) || KindOf(s).Does == Purpose.BugHole && !(KnownBugWork(s) && IsOpenHole(s))) continue; /* v0.3.1 (plan 05 M-n): a known open bug hole too */ float dx = s.X - b.X, dz = s.Z - b.Z; var r = MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep) + 6; if (dx * dx + dz * dz > r * r) continue;
            b.Mounds--; b.Act = Act.Throw; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.P = s.Slot; f.Q = KindOf(s).Health * 3; f.Y = 99; f.X = s.X; f.Z = s.Z; f.At = 0.5f; fx.Decide(i, false, Choice.Drop, Why.Dangerous, s.X, s.Z); return true;
        }
        return false;
    }

    // ---- Ordering kit at a fitting hall

    /// <summary>v0.3.2 (v032-orbit): KitWhyNot's tests with no words (a weapon drop asks every 5 ticks: KitWhyNot would make a sentence each time it refuses). Waiting at a hall counts as had.</summary>
    private bool KitMay(Squad q, int kit)
    {
        if ((uint)kit >= (uint)_d.Kits.Length || kit >= 16 || q.Able == 0 || q.Trade != Trade.Soldiers || q.Spare && q.Used == 0) return false;
        var has = KitsOf(q); var bit = (ushort)(1 << kit); var waiting = KitsWaiting(q.I); if (((has | waiting) & bit) != 0) return false;
        if (BitOperations.PopCount((uint)(has | waiting)) >= Math.Max(0, _d.Kit.Slots)) return false;
        var d = _d.Kits[kit]; if (d.Swap is not null) { var riflemen = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Act != Act.Dead && _b[i].Role == Role.Rifleman) riflemen++; if (riflemen < Math.Max(1, d.Many)) return false; }
        if (d.Charges > 0) { var engineer = false; for (var i = q.First; i < q.First + q.Count; i++) engineer |= _b[i].Act != Act.Dead && _b[i].Role == Role.Engineer; if (!engineer) return false; }
        return true;
    }

    /// <summary>Why this squad can't be given this kit, or "". The words are made only when an order is refused.</summary>
    private string KitWhyNot(Squad q, int kit)
    {
        if (q.Able == 0 || q.Trade != Trade.Soldiers || q.Spare && q.Used == 0) return $"Squad {q.I + 1}: soldiers only";
        var has = KitsOf(q); var bit = (ushort)(1 << kit); var waiting = KitsWaiting(q.I); if (((has | waiting) & bit) != 0) return $"Squad {q.I + 1} has {_d.Kits[kit].Shown.ToLowerInvariant()} already";
        var slots = Math.Max(0, _d.Kit.Slots); var used = BitOperations.PopCount((uint)(has | waiting)); if (used >= slots) return $"Squad {q.I + 1}: no free kit slot ({used} of {slots})";
        var d = _d.Kits[kit]; if (d.Swap is not null) { var riflemen = 0; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Act != Act.Dead && _b[i].Role == Role.Rifleman) riflemen++; if (riflemen < Math.Max(1, d.Many)) return $"Squad {q.I + 1} has too few riflemen ({riflemen})"; }
        if (d.Charges > 0) { var engineer = false; for (var i = q.First; i < q.First + q.Count; i++) engineer |= _b[i].Act != Act.Dead && _b[i].Role == Role.Engineer; if (!engineer) return $"Squad {q.I + 1} has no engineer"; }
        return "";
    }

    /// <summary>Make at a fitting hall: What = the kit, X = the squad's group number + 1 (a band: the first of its squads that can take it). Refused with a word in the alerts.</summary>
    private void OrderKit(Structure s, in Dirtside.Sim.Order o)
    {
        if (!s.Stands || (uint)o.What >= (uint)_d.Kits.Length || o.What >= 16 || s.Queue.Count >= 20 || !Unlocked(_d.Kits[o.What].Needs)) return; var group = (int)o.X - 1; if ((uint)group >= (uint)Infantry) return;
        Squad? pick = null; var why = ""; for (var k = 0; k < Infantry && pick is null; k++)
        {
            var q = _squads[k]; if (k != group && !(q.Band >= 0 && q.Band == group)) continue; var no = KitWhyNot(q, o.What); if (no == "") pick = q; else if (why == "") why = no;
        }
        if (pick is null) { if (why != "") Lost(); return; }
        s.Queue.Add(o.What); s.For.Add(pick.I);
    }

    /// <summary>Unmake at a fitting hall: the one waiting at What goes, paid back if it was paid.</summary>
    private void UnorderKit(Structure s, int at)
    {
        if ((uint)at >= (uint)s.Queue.Count) return; if (at == 0) { if (s.Paid && (uint)s.Queue[0] < (uint)_d.Kits.Length) PayBack(Side.Humans, _d.Kits[s.Queue[0]].Cost); s.Paid = false; s.Part = 0; s.Why = ""; }
        s.Queue.RemoveAt(at); if (at < s.For.Count) s.For.RemoveAt(at);
    }

    // ---- Fitting (one thread, every tick, from StepMaking)

    private void StepFitting() { var all = _w!.Buildings; for (var bi = 0; bi < all.Count; bi++) { var s = all[bi]; if (s.Side == Side.Humans && s.Queue.Count > 0 && KindOf(s).Does == Purpose.Fitting) Fitting(s); } } /* v0.3.6 (contract, D01): by index; a refund once the ship is off the net is a pile (UnorderKit > PayBack > Place) */

    /// <summary>The squad's middle is within the hall's reach of its walls.</summary>
    private bool AtHall(Structure s, Squad q) { var d = KindOf(s); var r = MathF.Max(d.HalfWide, d.HalfDeep) + MathF.Max(0, d.Reach); return (q.X - s.X) * (q.X - s.X) + (q.Z - s.Z) * (q.Z - s.Z) <= r * r; }

    private void Fitting(Structure s)
    {
        if (!s.Stands) return; var kit = s.Queue[0]; var k = s.For.Count > 0 ? s.For[0] : -1; var q = (uint)k < (uint)Infantry ? _squads[k] : null;
        if ((uint)kit >= (uint)_d.Kits.Length || q is null || q.Able == 0 || q.Trade != Trade.Soldiers || (KitsOf(q) & 1 << kit) != 0) { UnorderKit(s, 0); return; } // the squad is gone, or has it now: dropped, paid back
        if (!AtHall(s, q)) { s.Why = ComeTo(k); return; } // waits for it (a fitting begun stops while it is away)
        var d = _d.Kits[kit]; if (!s.Paid)
        {
            if (_tick % 10 != 0) return; if (!Pay(Side.Humans, d.Cost)) { s.Why = ""; for (var g = 1; g < WarState.Goods && s.Why == ""; g++) if (d.Cost[(Good)g] > Stored(Side.Humans, (Good)g)) s.Why = NotEnough[g]; return; } s.Paid = true; s.Part = 0;
        }
        s.Why = ""; s.Part += Dt / MathF.Max(0.1f, d.Seconds); if (s.Part < 1) return;
        s.Queue.RemoveAt(0); if (s.For.Count > 0) s.For.RemoveAt(0); s.Paid = false; s.Part = 0; Fit(q, kit);
    }

    /// <summary>Puts a kit on a squad's men. A swap: Many riflemen (the last places first) take its job and weapon. The rest: every place carries it (shell plate, baskets,
    /// smoke tins); charges go to the engineer; the stretcher pair also speeds the squad's medics. One thread.</summary>
    private void Fit(Squad q, int kit)
    {
        var d = _d.Kits[kit]; var bit = (ushort)(1 << kit);
        if (d.Swap is not null)
        {
            var role = KitRole(kit); var n = 0; for (var i = q.First + q.Count - 1; i >= q.First && n < Math.Max(1, d.Many); i--) { ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Role != Role.Rifleman) continue; Become(ref b, role); b.Kit |= bit; Carry(ref b, d); n++; }
            if (d.Treat > 0) for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Role == Role.Medic) _b[i].Kit |= bit; // the squad's own medic works with the pair
            return;
        }
        for (var i = q.First; i < q.First + Filled(q); i++)
        {
            ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone || d.Charges > 0 && b.Role != Role.Engineer) continue; b.Kit |= bit; Carry(ref b, d); if (d.Smoke > 0) SmokeKit(i, d.Smoke); // the living only: a dead man's place is never filled again
        }
    }

    /// <summary>What a kit puts in a living man's hands now: its grenades, its charges (an engineer has no rockets, so Mounds holds them), its weight.</summary>
    private void Carry(ref Body b, BattleData.KitData d)
    {
        if (d.Grenades > 0) b.Grenades = Math.Max(b.Grenades, d.Grenades); if (d.Charges > 0 && b.Role == Role.Engineer) b.Mounds = Math.Max(b.Mounds, d.Charges); if (d.Walk > 0) b.Pace *= d.Walk;
    }

    /// <summary>He takes a new job: its weapon, full, and a machine gunner's heavier body.</summary>
    private void Become(ref Body b, Role role)
    {
        b.Role = role; var w = WeaponOf(b); b.Rounds = w.Magazine; b.Mags = w.Magazines; b.Reload = 0; b.Burst = 0; b.Target = -1; if (role == Role.Launcher) b.Mounds = _d.Launcher.Magazines;
        var kind = role == Role.Gunner ? GunnerKind : Rifleman; if (b.Kind != kind) { var share = b.Hp / MathF.Max(1, b.Full); b.Kind = (byte)kind; b.Full = _d.Kinds[kind].Health; b.Hp = share * b.Full; }
    }
}
