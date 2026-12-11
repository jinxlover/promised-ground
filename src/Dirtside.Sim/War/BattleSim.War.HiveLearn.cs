namespace Dirtside.Sim.Battle;

// The Hive learns (Build 3, item 2; TRACK "hive-learns"). Lessons come only from this war's losses (hive.json "lessons"): its melee dead (MeleeLost), our men its bites took (MeleeWon),
// and our men carried home (HumansHome). Smoke is known from the start; soak waves, Flame bugs, gas and HE come later, each settle seconds after its need is met.
// And the owner's rule on bodies: bugs never carry during a fight. Bugs near a fight mark bodies (either side's dead, and our men asleep from gas); carriers take marked bodies only
// once no fight has been within carry.quietReach for carry.calm seconds. Our sleepers carried home are eaten for what they teach. One thread (StepHive). Nothing here allocates.
public sealed partial class BattleSim
{
    /// <summary>Whether the Hive has learnt this.</summary>
    private bool Knows(Lesson l) => (_hive.Known & 1UL << (int)l) != 0;

    [Save.Made("worked out from the data when first asked")] private int[] _lessonOf = [];

    /// <summary>Which <see cref="Lesson"/> each entry of hive.json "lessons" is (-1: none of them).</summary>
    private ReadOnlySpan<int> LessonOf()
    {
        var all = _d.Hive.Lessons ?? []; if (_lessonOf.Length == all.Length) return _lessonOf; _lessonOf = new int[all.Length];
        for (var k = 0; k < all.Length; k++) _lessonOf[k] = all[k].CanLearn && Enum.TryParse<Lesson>(all[k].Name, true, out var l) ? (int)l : -1; /* v0.3.6 (contract): a row with canLearn false is none of them (not offered, never learnt) */ return _lessonOf;
    }

    private int LessonIndex(Lesson l) { var of = LessonOf(); for (var k = 0; k < of.Length; k++) if (of[k] == (int)l) return k; return -1; }

    /// <summary>Its melee dead for each of ours its bites took.</summary>
    private float Bill() => _hive.MeleeLost / (float)Math.Max(1, _hive.MeleeWon);

    /// <summary>Whether a lesson's need is met now: its melee part (MeleeLost and the bill, where given) or its part of our men carried home. One with no need is always met.</summary>
    private bool Met(BattleData.LessonData d)
    {
        var m = _hive; bool melee = d.MeleeLost > 0 || d.Bill > 0, home = d.HumansHome > 0, breach = d.BreachLost > 0, trench = d.TrenchLost > 0, far = d.FarLost > 0; /* v0.3.3 (contract): v033-hill, v033-bomber */ bool sky = d.SkyLost > 0, bodies = d.BodiesHome > 0; /* v0.3.4 (contract): v034-thatch "round", v034-hive "loads" */ if (!melee && !home && !breach && !trench && !far && !sky && !bodies) return true;
        return melee && m.MeleeLost >= d.MeleeLost && Bill() >= d.Bill || home && m.HumansHome >= d.HumansHome || breach && m.BreachLost >= d.BreachLost || trench && m.TrenchLost >= d.TrenchLost || far && m.FarLost >= d.FarLost || sky && m.RoundLost >= d.SkyLost || bodies && m.BodiesHome >= d.BodiesHome;
    }

    /// <summary>Every five seconds: what it has learnt from its losses. A need met starts the clock; it is learnt settle seconds later if it still holds.</summary>
    private void Lessons()
    {
        var m = _hive; var all = _d.Hive.Lessons; if (all is null) return; var of = LessonOf();
        if (PersonBugs) { LearnPicked(all, of); return; } // v0.2.1: a war played as the bugs learns only what the person picked, with points (War/BattleSim.War.BugHand.cs)
        for (var k = 0; k < all.Length; k++)
        {
            var l = of[k]; if (l < 0 || l >= m.LearnAt.Length || (m.Known & 1UL << l) != 0) continue; var d = all[k];
            if (d.After is { Length: > 0 } after && (Enum.TryParse<Lesson>(after, true, out var a) ? !Knows(a) : true)) continue;
            if (d.Growth > GrowthNow) { m.LearnAt[l] = -1; continue; } // v0.3.3 (contract; v033-ages): the Hive has not grown enough for it yet (growth 0 and 1: from the start)
            if (!Met(d)) { m.LearnAt[l] = -1; continue; }
            if (m.LearnAt[l] < 0) { m.LearnAt[l] = _tick; Think($"Learning {d.Shown.ToLowerInvariant()}: {m.MeleeLost} of its melee dead, {m.MeleeWon} of ours bitten down (bill {Bill():F0}), {m.HumansHome} of ours carried home. It knows in {d.Settle:F0} s", _w!.Hive.X, _w.Hive.Z); }
            if ((_tick - m.LearnAt[l]) * Dt < d.Settle) continue;
            Learnt((Lesson)l, d.Shown);
        }
    }

    private void Learnt(Lesson l, string shown)
    {
        var m = _hive; m.Known |= 1UL << (int)l; if (m.LearnAt[(int)l] < 0) m.LearnAt[(int)l] = _tick; Think($"Has learnt: {shown}", _w!.Hive.X, _w.Hive.Z);
        if ((uint)m.Learning < (uint)LessonOf().Length && LessonOf()[m.Learning] == (int)l) m.Learning = -1; // v0.2.1: the lesson the person picked is known now (or was taught)
        // Gas and HE are first used by its Glue bugs, wherever they are: the player is told now (soak waves and Flame bugs are told when they are first seen).
        if (l is Lesson.Gas or Lesson.He) Used(l, l == Lesson.Gas ? "The Glue bugs have something new to throw: gas" : "The Glue bugs have something new to throw: blasts", _w.Hive.X, _w.Hive.Z);
    }

    /// <summary>The first time a lesson shows, the player hears of it (once).</summary>
    private void Used(Lesson l, string words, float x, float z) { var bit = 1UL << (int)l; if ((_hive.Used & bit) != 0) return; _hive.Used |= bit; Lost(); }

    /// <summary>The F12 cheat "Teach the hive": the lesson, and those it needs first, are known at once.</summary>
    private string Teach(int what)
    {
        if (_w is null) return "Only in a war"; var all = _d.Hive.Lessons ?? []; if ((uint)what >= (uint)all.Length) return "Nothing like that to learn"; var of = LessonOf();
        for (var guard = 0; guard < 8 && what >= 0; guard++)
        {
            var l = of[what]; if (l >= 0) Learnt((Lesson)l, all[what].Shown); var after = all[what].After; what = after is { Length: > 0 } && Enum.TryParse<Lesson>(after, true, out var a) ? LessonIndex(a) : -1;
        }
        return "The Hive knows it now";
    }

    /// <summary>For the developer panel (F12): what the Hive can be taught, in the data's order.</summary>
    public IReadOnlyList<string> Teachable => _teachable ??= (_d.Hive.Lessons ?? []).Select(l => l.Shown).ToArray();
    [Save.Made("worked out from the data when first asked")] private string[]? _teachable;

    // ---- Fire nests (Flame bugs): once flame is known, a new nest is a fire nest with chance hive.fireNests; it holds tactics.json "fireHousehold".

    /// <summary>A new nest of the Hive, a fire nest or not (asked: the person's choice; null: by chance once flame is known). Its number, or -1: no room.
    /// v0.3.3 (contract): asked is a nest kind (<see cref="NestMixed"/> .. <see cref="NestFlight"/>).</summary>
    private int RaiseNest(int size, int seam, float x, float z, int burrow, byte? asked = null)
    {
        var kind = asked ?? (Knows(Lesson.Flame) && _d.Hive.FireNests > 0 && _dice.Chance(_d.Hive.FireNests) ? NestFire : NestMixed); /* v0.2.1: the person asks for a fire nest or not */ var fire = kind == NestFire; var at = RaiseHouse(size, seam, x, z, burrow, kind); if (at < 0 || !fire) return at;
        Think($"A fire nest: {Count(_houses[at], Role.Taper)} Flame bugs among {_houses[at].Used}", x, z); return at;
    }

    private int Count(Household h, Role role) { var n = 0; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Role == role && _b[i].Able) n++; return n; }

    // ---- Where bugs fight. A bug hurt lately or at somebody's throat is a fight there. Spots within 25 m are one; the oldest is reused.

    private void Fight(float x, float z)
    {
        var m = _hive; var now = Math.Max(1, _tick); var k = m.FightLast; if (m.FightAt[k] > 0 && (m.FightX[k] - x) * (m.FightX[k] - x) + (m.FightZ[k] - z) * (m.FightZ[k] - z) < 25 * 25) { m.FightAt[k] = now; return; }
        for (k = 0; k < m.FightAt.Length; k++) if (m.FightAt[k] > 0 && (m.FightX[k] - x) * (m.FightX[k] - x) + (m.FightZ[k] - z) * (m.FightZ[k] - z) < 25 * 25) { m.FightAt[k] = now; m.FightLast = k; return; }
        k = m.Fights; m.Fights = (m.Fights + 1) % m.FightAt.Length; var old = k; for (var n = 0; n < m.FightAt.Length; n++) { var j = (old + n) % m.FightAt.Length; if (m.FightAt[j] < m.FightAt[k]) k = j; if (m.FightAt[j] == 0) { k = j; break; } }
        m.FightX[k] = x; m.FightZ[k] = z; m.FightAt[k] = now; m.FightLast = k;
    }

    /// <summary>A fight within so far of here since that tick.</summary>
    private bool FightNear(float x, float z, float far, int since)
    {
        var m = _hive; for (var k = 0; k < m.FightAt.Length; k++) if (m.FightAt[k] > since && m.FightAt[k] > 0 && (m.FightX[k] - x) * (m.FightX[k] - x) + (m.FightZ[k] - z) * (m.FightZ[k] - z) < far * far) return true; return false;
    }

    private static readonly BattleData.CarryData NoCarry = new();
    private BattleData.CarryData Carrying => _d.Hive.Carry ?? NoCarry;

    /// <summary>Whether carriers may come for this body now: no fight within carry.quietReach for carry.calm seconds; ours only once marked, never one a medic holds or one inside a building.</summary>
    private bool MayCarry(int body)
    {
        ref var v = ref _b[body]; var c = Carrying; if (v.Gone || v.Carrier >= 0 || v.Within >= 0) return false;
        if (v.Side == Side.Humans && (!v.Marked || !(v.Act == Act.Dead || (v.Asleep || v.Heavy && v.Stable) && v.Down))) return false; /* Build 5 (men): a bandaged heavy wound too: our medics race their carriers */
        return !FightNear(v.X, v.Z, c.QuietReach, _tick - (int)(c.Calm * ISimView.TicksPerSecond));
    }

    /// <summary>A body carriers may want: either side's dead, or one of ours asleep from gas; never one still flying or sliding from a blast (Build 4: carriers carry what lies where
    /// it is drawn, BattleSim.Thrown.cs).</summary>
    private static bool Fetchable(in Body b) => !b.Gone && OnTheGround(b) && (b.Act == Act.Dead || b.Side == Side.Humans && (b.Asleep || b.Heavy && b.Stable) && b.Down);

    /// <summary>Once a second: where bugs fight, and the bodies near those fights are marked to be carried off once it is over. A man of ours who wakes is not marked any more.</summary>
    private void MarkBodies()
    {
        var m = _hive; foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || (uint)h.I < (uint)m.Deep.Length && m.Deep[h.I]) continue;
            for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if ((i + _tick / 20 & 3) == 0 && b.Able && !b.Riding && (b.Hurt > 0 || b.Threat >= 0)) Fight(b.X, b.Z); } // a quarter of them each second: a fight has many bugs in it
        }
        var reach = (Carrying).MarkReach; var since = _tick - 2 * ISimView.TicksPerSecond;
        for (var i = 0; i < FirstBug; i++)
        {
            ref var b = ref _b[i]; if (b.Gone) continue; var lies = Fetchable(b); if (!lies) { if (b.Marked && OnTheGround(b)) b.Marked = false; continue; } // one in the air keeps its mark
            if (!b.Marked && b.Carrier < 0 && FightNear(b.X, b.Z, reach, since)) b.Marked = true;
        }
        foreach (var d in m.Dead) { ref var b = ref _b[d]; if (b.Side == Side.Bugs && !b.Marked && b.Act == Act.Dead && FightNear(b.X, b.Z, reach, since)) b.Marked = true; }
    }

    /// <summary>One of ours carried home: what he teaches. A sleeper is eaten (he dies there). One thread.</summary>
    private void Taken(ref Body v)
    {
        _hive.HumansHome++; if (v.Act == Act.Dead) return;
        v.Act = Act.Dead; v.ActTime = 0; v.Hp = 0; v.Asleep = v.Down = v.Stable = false; v.Bleed = 0; v.Carrier = -1; Tally.MenLost++; _rec.LostBy[(int)LossCause.CarriedOff]++; /* v0.3.2 (playtest, item 7) */ Lost();
    }

    // ---- Soak waves: the nests with the fewest Flame and Glue bugs go first, about hive.soakShare of the attack; the main body waits at its gathering point.

    /// <summary>At the strike: which nests soak. False: it can't split (one nest, or not learnt).</summary>
    private bool SplitSoak(HiveAttack a, int left)
    {
        a.Soak.Clear(); a.Wave = 0; a.GapD = -1; a.Released = -1; if (!Knows(Lesson.Soak) || a.Nests.Count < 2) return false;
        var want = left * Math.Clamp(_d.Hive.SoakShare, 0, 1); var got = 0;
        while (got < want && a.Soak.Count < a.Nests.Count - 1)
        {
            var pick = -1; var least = float.MaxValue; foreach (var i in a.Nests) { if (a.Soak.Contains(i)) continue; var h = _houses[i]; if (h.Able == 0) continue; var kept = false; HillKeeps(i, ref kept); if (kept) continue; /* v0.3.3 (v033-hill): the Verger keeps its line */ var share = (Count(h, Role.Taper) + Count(h, Role.Censer)) / (float)Math.Max(1, h.Able); if (share < least) { least = share; pick = i; } }
            if (pick < 0) break; a.Soak.Add(pick); got += _houses[pick].Fighters;
        }
        if (a.Soak.Count == 0) return false; a.SoakStart = got; a.MainStart = Math.Max(1, left - got); a.Wave = 1; return true;
    }

    private int SoakLeft(HiveAttack a) { var n = 0; foreach (var i in a.Soak) n += _houses[i].Able > 0 ? _houses[i].Fighters : 0; return n; }
    private int MainLeft(HiveAttack a) { var n = 0; foreach (var i in a.Nests) if (!a.Soak.Contains(i)) n += _houses[i].Able > 0 ? _houses[i].Fighters : 0; return n; }

    /// <summary>While the main body waits: where a soak bug came nearest the aim. One distance check per soak bug, each think.</summary>
    private void FindGap(HiveAttack a)
    {
        foreach (var k in a.Soak)
        {
            var h = _houses[k]; if (h.Able == 0) continue; for (var i = h.First; i < h.First + h.Used; i++) { ref var b = ref _b[i]; if (!b.Able) continue; float dx = b.X - a.X, dz = b.Z - a.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (a.GapD < 0 || d < a.GapD) { a.GapD = d; a.GapX = b.X; a.GapZ = b.Z; } }
        }
    }

    /// <summary>The soak wave and the main body, each think while it strikes. True: the main body is still waiting (nothing more to do now).</summary>
    private bool RunSoak(HiveAttack a)
    {
        var hd = _d.Hive; if (a.Wave == 0 || a.Wave == 3) return false;
        if (a.Wave == 1)
        {
            FindGap(a); var spent = 1 - SoakLeft(a) / (float)Math.Max(1, a.SoakStart); var waited = (_tick - a.StruckAt) * Dt;
            if (!(a.GapD >= 0 && a.GapD < hd.BreachAt || spent >= hd.SoakSpent || waited >= hd.MainWait)) return true;
            a.Wave = 2; a.Released = _tick; var gap = a.GapD >= 0; foreach (var i in a.Nests) { var kept = false; HillKeeps(i, ref kept); /* v0.3.3 (v033-hill) */ if (!a.Soak.Contains(i) && !kept) Send(_houses[i], gap ? a.GapX : a.X, gap ? a.GapZ : a.Z); }
            if (!gap) a.Wave = 3; Used(Lesson.Soak, "The bugs held back their second wave", a.X, a.Z);
            Think($"Attack {_hive.Attacks}: the main body goes {(gap ? $"for the gap {a.GapD:F0} m from the {a.What}" : "straight in")} ({(a.GapD >= 0 && a.GapD < hd.BreachAt ? "a breach" : spent >= hd.SoakSpent ? $"the first wave lost {spent * 100:F0}%" : "waited long enough")})", gap ? a.GapX : a.X, gap ? a.GapZ : a.Z);
            return false;
        }
        // Through the gap, then on to the aim: each nest once it is near the gap, all of them a minute after.
        var late = (_tick - a.Released) * Dt > 60; var all = true;
        foreach (var i in a.Nests) { if (a.Soak.Contains(i)) continue; var h = _houses[i]; if (h.Able == 0) continue; var kept = false; HillKeeps(i, ref kept); if (kept) continue; /* v0.3.3 (v033-hill) */ if (late || (h.X - a.GapX) * (h.X - a.GapX) + (h.Z - a.GapZ) * (h.Z - a.GapZ) < 80 * 80) Send(h, a.X, a.Z); else all = false; }
        if (all) a.Wave = 3; return false;
    }
}
