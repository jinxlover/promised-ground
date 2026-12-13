using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The Hive's eyes and its war (TRACK "hive"). It knows only what its own bodies have seen: our people and buildings in a 256 m square where its bugs are or beside it (Squares),
// who stung it, and who hurt a building of theirs within hive.hear. Awake, every hive.think seconds: it defends its places; it sends force where it pays (roads, lone depots, mines,
// then camps, then the ship when it is strong), gathers out of sight, comes by two ways, strikes, calls back what costs too much, and rests between great attacks. One thread.
public sealed partial class BattleSim
{
    private const int Fresh = 30 * ISimView.TicksPerSecond, Stale = 15 * 60 * ISimView.TicksPerSecond;

    /// <summary>Every two seconds: what its bodies see of us, what they no longer see, and who hurt its buildings. The squares are only the first sieve: what is seen is within hive.eyes of a nest
    /// (<see cref="SeerOf"/>). v0.1.2 (bugs W1, the owner: no cheating): each sighting is stamped with who holds it (BattleSim.War.HiveKnow.cs); a hurt work no longer learns where we are,
    /// it only marks the threat on its place, like a sting.</summary>
    private void HiveEyes()
    {
        var w = _w!; var m = _hive; var q = w.Squares; var e = m.Saw;
        // Squares its bodies look at and see empty now: only where a circle holds what they see (a nest in the field remembers what it last saw until it is home).
        for (var k = 0; k < q.UsedN; k++)
        {
            var s = q.UsedAt(k); if ((q.Who(s) & Squares.Bugs) == 0 || (q.Who(s) & Squares.Ours) != 0 || e.At[s] == _tick) continue; float x = (s % q.Side + 0.5f) * Squares.Size - _g.Half, z = (s / q.Side + 0.5f) * Squares.Size - _g.Half;
            var c = CircleAt(x, z); if (c < 0 || e.Men[s] == 0 && (c != 0 || m.Mind.Men[s] == 0)) continue; e.Men[s] = 0; e.At[s] = _tick; e.By[s] = c; if (c == 0) ToMind(s);
        }
        for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone || !q.BugsNear(q.At(b.X, b.Z)) || FlyingOver(b) /* v0.3.10 (v0310-minds): men in an aircraft over them don't walk there */) continue; var seer = SeerOf(b.X, b.Z); if (seer < 0) continue; Spotted(b.X, b.Z, 1, b.Role == Role.Driver, StampOf(_houses[seer])); }
        CraftSpotted(); foreach (var s in w.Buildings) { if (IsStrip(s) && StripAt(s.Number) is var strip and >= 0) { if (!s.Ruin) StripSpotted(s, strip); continue; } /* v0.3.10 (v0310-minds): aircraft on the ground, and a strip by its pieces (BattleSim.War.HiveAir.cs) */ if (s.Side != Side.Humans || KindOf(s).Does == Purpose.Mines /* v0.3.2 (v032-field, G10): the Hive never knows a belt */ || !q.BugsNear(q.At(s.X, s.Z))) continue; var seer = SeerOf(s.X, s.Z, MathF.Max(KindOf(s).HalfWide, KindOf(s).HalfDeep)); if (seer >= 0) Know(s, StampOf(_houses[seer])); }
        // A building of theirs hurt: the threat is marked on its place (where the nearest of ours is, within hive.hear), as a sting is. What its bugs then see, they learn.
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Bugs || _tick - s.HurtAt > 40 || s.Built < 1) continue; var hear = _d.Hive.Hear; var near = -1; var nd = hear * hear;
            for (var i = 0; i < FirstBug; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone) continue; float dx = b.X - s.X, dz = b.Z - s.Z, d = dx * dx + dz * dz; if (d < nd) { nd = d; near = i; } }
            var p = m.Places[Math.Max(0, NearestPlace(s.X, s.Z))]; if (near >= 0) { p.ThreatAt = _tick; p.ThreatX = _b[near].X; p.ThreatZ = _b[near].Z; }
        }
        HandOver();
    }

    /// <summary>Men the Hive's own copy holds lately within so far of a place, and where the nearest of them were.</summary>
    private int MenNear(float x, float z, float far, int since, out float nx, out float nz) => MenNear(TheHive, x, z, far, since, out nx, out nz);

    /// <summary>Each think: defend; know its sectors (every two seconds); its probes go on; run the attack under way or plan a new one; send probes while no offensive gathers; scouts.</summary>
    private void MakeWar()
    {
        Defend(); if (_tick % (2 * ISimView.TicksPerSecond) < Math.Max(1, (int)(_d.Hive.Think * ISimView.TicksPerSecond))) KnowSectors(FreeStrength()); StepProbes();
        if (_hive.Now is { } a) RunAttack(a); else if (_tick >= _hive.RestUntil && PlanNow()) NewAttack(); if (_hive.Now is null) SendProbes(); Scouts();
    }

    /// <summary>The fighters of its free nests: what it could send.</summary>
    private int FreeStrength() { var m = _hive; var n = 0; foreach (var h in _houses) if (Free(h) && m.PlaceOf[h.I] < PlacesMost) n += h.Fighters; return n; }

    /// <summary>The costly plan of a new attack: no oftener than every two seconds, and then only when something new was seen, or ten seconds have passed (its strength grows meanwhile). The same at every level.</summary>
    private bool PlanNow()
    {
        var m = _hive; var since = _tick - m.PlannedAt; if (since < 2 * ISimView.TicksPerSecond || m.News == m.PlannedNews && since < 10 * ISimView.TicksPerSecond) return false; m.PlannedAt = _tick; m.PlannedNews = m.News; return true;
    }

    private bool Free(Household h) => h.Used > 0 && h.Able > 20 && !_hive.Wild[h.I] && _hive.PlaceOf[h.I] >= 0 && _hive.Doing[h.I] == HiveMind.Home && !SwarmLeaves(h); // v0.3.9 (v039-hive, T18): never one under the bug player's order

    // ---- Defence: our people near a place, or one of its buildings hurt: its nests at home go out; at the Hive, others come to help. Called home when nobody has been there for a minute.

    /// <summary>AwakeOnly (v0.1.1, the opening): before the Hive turns only woken colonies defend, each alone.
    /// v0.3.9 (v039-hive, T18): in a war played as the bugs too, each place with its own nests alone, the Hive as well (the owner: the player "does not get free extra nests").</summary>
    private void Defend(bool awakeOnly = false)
    {
        var m = _hive; var hd = _d.Hive; for (var k = 0; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing || awakeOnly && (k == 0 || p.AwakeAt < 0)) continue; var men = MenNear(k == 0 ? TheHive : k, p.X, p.Z, hd.Guard, Fresh, out var tx, out var tz); /* v0.1.2: a colony by what it holds, the Hive by its copy */ var felt = _tick - p.ThreatAt < Fresh; if (felt && men == 0) { tx = p.ThreatX; tz = p.ThreatZ; men = 4; }
            if (men == 0 && !felt) { if (p.DefendSince >= 0 && _tick - Math.Max(p.ThreatAt, p.DefendSince) > 60 * ISimView.TicksPerSecond) { p.DefendSince = -1; foreach (var h in _houses) if (h.Used > 0 && m.PlaceOf[h.I] == k && m.Doing[h.I] == HiveMind.Defending) GoHome(h, k > 0); Think("Nobody of theirs near this place any more: the nests go home", p.X, p.Z); } continue; }
            var pd = Pd; var need = (pd.DefendBase + pd.DefendPerMan * men) * pd.DefendMargin; var have = 0; /* hive.json probe.defend* */ foreach (var h in _houses) if (h.Used > 0 && h.Able > 0 && m.Doing[h.I] == HiveMind.Defending && m.PlaceOf[h.I] == k) { have += h.Fighters; Send(h, tx, tz, k > 0); }
            for (var pass = 0; pass < (PersonBugs ? 1 : 2) && have < need; pass++) foreach (var h in _houses)
            {
                if (have >= need) break; if (!Free(h) || h.Plan == Plan.Attack) continue; var own = m.PlaceOf[h.I] == k; if (pass == 0 != own) continue; if (!own && (k != 0 || Vector2.Distance(new(h.X, h.Z), new(p.X, p.Z)) > 6000)) continue;
                SetDoing(h.I, HiveMind.Defending); var here = own && k > 0; m.PlaceOf[h.I] = k; have += h.Fighters; if (PersonBugs && !h.Awake) { h.Awake = true; h.AbleThen = h.Fighters; m.Deep[h.I] = false; } /* v0.3.9 (v039-hive): the bug player's nests sleep until used, and sleepers don't fight */ Send(h, tx, tz, here); // a colony's own nests by the colony; help for the Hive by the Hive
            }
            if (p.DefendSince < 0) { p.DefendSince = _tick; Think($"{(k == 0 ? "The Hive" : "A colony")} is threatened ({men} of theirs seen): {have} bugs go out to meet them", tx, tz); }
        }
    }

    /// <summary>An attack order, decided again only when the aim has moved. It lands after hive.delay (<see cref="Decide"/>).</summary>
    private void Send(Household h, float x, float z, bool here = false) { if (h.Leg != 0 && h.Plan == Plan.Attack) return; /* v0.3.1 (03 B.4): falling back to gather inside its attack: alive and away, not sent again until it comes round */ if (h.Plan == Plan.Attack && (h.GoX - x) * (h.GoX - x) + (h.GoZ - z) * (h.GoZ - z) < 40 * 40) return; DecideAs(h, new Told(OrderKind.Attack, 0, x, z), here); }

    // ---- Attacks.

    private float Worth(in HiveKnows k, int strength, out string what)
    {
        var d = _d.Buildings[k.Kind]; what = d.Shown.ToLowerInvariant(); var w = WorthOf(k, strength); if (d.Does == Purpose.Depot && w >= 6) what = "lone supply depot"; return w;
    }

    /// <summary>What a thing of ours is worth to it (no words: nothing allocated).</summary>
    private float WorthOf(in HiveKnows k, int strength)
    {
        var d = _d.Buildings[k.Kind]; switch (d.Does)
        {
            case Purpose.Depot or Purpose.Magazine /* v0.3.4 (contract; v034-stores): a Magazine as a depot */: { var lone = true; foreach (var o in _hive.Mind.Buildings) if (!o.Gone && o.Number != k.Number && (o.X - k.X) * (o.X - k.X) + (o.Z - k.Z) * (o.Z - k.Z) < 400 * 400) { lone = false; break; } return lone ? 6 : 3; }
            case Purpose.Mine: return 2.5f; case Purpose.Works: return 2; case Purpose.Farm: return 1.5f; case Purpose.Gun: return 2;
            case Purpose.GunNest or Purpose.Muster: return 2; // v0.3.4 (contract): v034-sky a Gun nest as a gun; v034-garrison where the soldiers come from
            case Purpose.SkyGun: { var worth = 2f; SkyWorth(k, ref worth); return worth; } // v0.3.4 (contract; v034-sky, v034-thatch fills SkyWorth)
            case Purpose.Headquarters: return strength >= _d.Hive.Strong ? 7 : 0;
            case Purpose.Crate: return 0.5f; // v0.1.1: an ammo crate is a small building of low worth
            case Purpose.Light: return _dark >= Ld.On ? Ld.Worth : 0.5f; // v0.1.2 (defences W3, B10 3): a spotlight is worth putting out at night (light.worth), little by day
            default: { var worth = 0f; HillWorth(k, ref worth); AirWorth(k, ref worth); /* v0.3.10 (v0310-minds): hangars and airstrips */ return worth; } // v0.3.3 (contract; v033-hill): a trench or bank line while a Verger household is free
        }
    }

    private int GunsNear(float x, float z, float far) { var n = 0; foreach (var k in _hive.Mind.Buildings) if (!k.Gone && IsGroundGun(_d.Buildings[k.Kind].Does) /* v0.3.4 (contract) */ && (k.X - x) * (k.X - x) + (k.Z - z) * (k.Z - z) < far * far) n++; return n; }

    [Save.Made("scratch of one choice, sized from hive.json places at the start")] private int[] _placeUse = new int[64], _placeMost = new int[64];

    private void NewAttack()
    {
        var m = _hive; var hd = _d.Hive; if (_placeUse.Length != PlacesMost) { _placeUse = new int[PlacesMost]; _placeMost = new int[PlacesMost]; } // a loaded war: the scratch is made anew at hive.json places
        Array.Clear(_placeUse); Array.Clear(_placeMost);
        for (var k = 0; k < m.Places.Count && k < _placeMost.Length; k++) _placeMost[k] = (int)MathF.Floor(m.Places[k].Nests * (1 - hd.Keep));
        var strength = FreeStrength();
        // What it knows of, and what it believes each needs (Build 4: hive.json probe; what its probes measured), and how sure it is (BattleSim.War.HiveProbe.cs).
        // It goes only where its strength beats what it believes is there times its doubt: probe.rMax unprobed, probe.rMin well probed. Of those: the most worth for what it needs.
        float bx = 0, bz = 0, bs = 0, bneed = 0, bwant = 0, bsure = 0; var bt = -1; var bwhat = ""; var bmen = 0; var bslow = false;
        float dx = 0, dz = 0, dworth = 0, dneed = 0, dwant = 0, dsure = 0; var dwhat = "";
        void Weigh(float x, float z, float worth, int target, string what)
        {
            if (worth <= 0) return; foreach (var p in m.Places) if (p.State == HivePlace.Standing && (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < hd.Guard * hd.Guard) return; /* beside a place of its own: that is defence */
            var need = Believed(x, z, out var men, out var guns, out var sector) * PastNeed(x, z); /* v0.3.1 (03 2.C): each attack there it called back lately makes it want more */ var sure = Confidence(sector); var want = need * Margin(sure);
            if (want > strength) { if (need <= strength && worth > dworth) { dworth = worth; dx = x; dz = z; dneed = need; dwant = want; dsure = sure; dwhat = what; } return; } // strong enough only if it were sure: it probes first
            var slow = SlowThere(sector); var nd = float.MaxValue; foreach (var h in _houses) if (Free(h)) nd = MathF.Min(nd, (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z));
            var score = worth * 100 / need / (1 + MathF.Sqrt(nd) / MathF.Max(1, hd.Far)) / (1 + hd.Unknown * guns) * (slow ? 1 + Pd.SlowReact : 1);
            if (score > bs) { bs = score; bx = x; bz = z; bt = target; bneed = need; bwant = want; bsure = sure; bwhat = what; bmen = men; bslow = slow; }
        }
        // v0.1.2 (bugs W1): only what reached the Hive (its own copy).
        var mind = m.Mind; foreach (var k in mind.Buildings) { if (k.Gone) continue; var v = Worth(k, strength, out var what); Weigh(k.X, k.Z, v * (1 / (1 + (_tick - k.Tick) / (3600f * ISimView.TicksPerSecond))), k.Number, what); }
        for (var s = 0; s < mind.At.Length; s++) { if (mind.At[s] == 0 || _tick - mind.At[s] > Stale || mind.Men[s] == 0) continue; if (mind.Wheels[s]) Weigh(mind.X[s], mind.Z[s], 2.2f, -1, "road"); else Weigh(mind.X[s], mind.Z[s], 1.2f, -1, "camp"); }
        if (bt == -1 && bs <= 0) { if (dworth > 0) Doubts(dwhat, dneed, dwant, dsure, strength, dx, dz); return; }
        // Who goes: the nearest free nests, never more than each place may give, until there are enough.
        var a = new HiveAttack { X = bx, Z = bz, Target = bt, Began = _tick, What = bwhat }; var sum = 0; float cx = 0, cz = 0;
        while (sum < bwant && a.Nests.Count < Math.Max(1, hd.Most1))
        {
            Household? pick = null; var pd = float.MaxValue; foreach (var h in _houses) { if (!Free(h) || h.Plan == Plan.Attack || KeptOut(h) /* v0.3.3 (contract): a flight or a Verger household is never picked for this (KeptOut) */) continue; var pl = m.PlaceOf[h.I]; if (pl >= _placeUse.Length || _placeUse[pl] >= _placeMost[pl] || a.Nests.Contains(h.I)) continue; var d = (h.X - bx) * (h.X - bx) + (h.Z - bz) * (h.Z - bz); if (d < pd) { pd = d; pick = h; } }
            if (pick is null) break; a.Nests.Add(pick.I); _placeUse[m.PlaceOf[pick.I]]++; sum += pick.Fighters; cx += pick.X * pick.Fighters; cz += pick.Z * pick.Fighters;
        }
        if (sum < bwant) { if (_tick % (600 * ISimView.TicksPerSecond) < hd.Think * ISimView.TicksPerSecond) Think($"Wants the {bwhat} here, but can't spare enough ({sum} of the {bwant:F0} it wants): waiting and growing", bx, bz); return; }
        // Where they gather: out of sight of what it knows, on the side they come from; by two ways when there are two or more nests.
        cx /= sum; cz /= sum; var from = MathF.Atan2(cx - bx, cz - bz); var back = GatherBearing(bx, bz, from, _d.Hive.Gather, out var cost, out var turned); a.Bearing = back; /* v0.3.1 (03 2.C): the bearing it gathers on, by where it bled before */ var two = a.Nests.Count >= 2; (a.GX, a.GZ) = Gather(bx, bz, back + (two ? 0.45f : 0)); (a.GX2, a.GZ2) = two ? Gather(bx, bz, back - 0.45f) : (a.GX, a.GZ);
        var dug = TunnelRaid(a) ? 1 : 0; // v0.1.2 (bugs W1): a Tunnel bug digs from where they gather towards the aim; the strike goes through its pair once it stands (BattleSim.War.HiveDig.cs)
        HillRaid(a); // v0.3.3 (contract; v033-hill): a Verger household goes first, at the longest trench line on the way (it may put itself first in a.Nests)
        for (var n = 0; n < a.Nests.Count; n++) { var h = _houses[a.Nests[n]]; SetDoing(h.I, HiveMind.Attacking); Decide(h, n % 2 == 0 ? new Told(OrderKind.Move, 0, a.GX, a.GZ) : new Told(OrderKind.Move, 0, a.GX2, a.GZ2)); }
        a.Most = sum; m.Now = a; m.Attacks++;
        Think($"Attack {m.Attacks}: it believes the {bwhat} needs {bneed:F0}; it has {strength} and is sure enough ({bsure * 100:F0}%, so it wants {bwant:F0}){(bslow ? ", and they answered slowly there" : "")}: attacking", bx, bz);
        if (turned) Think($"Attack {m.Attacks} comes from the {Compass(back)}: the {Compass(from)} ground cost {cost:F0} last time", bx, bz);
        Think($"Attack {m.Attacks}: {sum} bugs in {a.Nests.Count} nests gather {_d.Hive.Gather:F0} m from the {bwhat}{(two ? ", to come by two ways" : "")}{(dug > 0 ? "; a Tunnel bug digs ahead of them" : "")}. It pays: {(bmen == 0 ? "nobody seen there" : $"{bmen} of theirs seen there")}, {GunsNear(bx, bz, Pd.GunsWithin)} guns", bx, bz);
    }

    /// <summary>A place to gather, hive.gather metres from the aim in that direction, pushed further back while somebody of ours was seen near it.</summary>
    private (float, float) Gather(float x, float z, float a)
    {
        var r = _d.Hive.Gather; var edge = _g.Half - 60; float gx = x, gz = z; for (var n = 0; n < 4; n++, r += 300) { gx = Math.Clamp(x + r * MathF.Sin(a), -edge, edge); gz = Math.Clamp(z + r * MathF.Cos(a), -edge, edge); if (MenNear(gx, gz, 450, Stale, out _, out _) == 0) break; } UnderTrees(ref gx, ref gz); /* v0.3.10 (v0310-minds) */ return (gx, gz);
    }

    private int FightersOf(HiveAttack a) { var n = 0; foreach (var i in a.Nests) n += FightersIn(_houses[i]); return n; } // v0.3.10 (v0310-minds): with those in a hole or a tunnel

    /// <summary>v0.1.2 (bugs W1, B3 3): the party's Psybugs with it (not those out running). The plan is carried in their heads: with none left, the party keeps its last order.</summary>
    private int PartyBeadles(HiveAttack a) { var n = 0; foreach (var i in a.Nests) n += HomeBeadles(_houses[i]); return n; }
    /// <summary>Whether the plan still reaches the party: a Psybug of it lives, or a nest of it stands in a circle (the Hive's or a colony's), where it is heard without one.
    /// Without this a party with no Psybugs inside a circle never goes wild, and its attack never ends (no new attack could be planned).</summary>
    private bool PartyLinked(HiveAttack a) { if (PartyBeadles(a) > 0) return true; foreach (var i in a.Nests) { var h = _houses[i]; if ((h.Able > 0 || Held(i)) && CircleAt(h.X, h.Z) >= 0) return true; } return false; }

    private void RunAttack(HiveAttack a)
    {
        var hd = _d.Hive; var left = FightersOf(a); if (left == 0) { EndAttack(a, false, "every nest of it is dead"); return; }
        if (!PartyLinked(a)) { if (_tick % (60 * ISimView.TicksPerSecond) < Math.Max(1, (int)(hd.Think * ISimView.TicksPerSecond))) Think($"Attack {_hive.Attacks}: its Psybugs are dead; the party keeps its last order", a.X, a.Z); return; }
        if (a.Phase == HiveAttack.Gathering)
        {
            var there = 0; for (var n = 0; n < a.Nests.Count; n++) { var h = _houses[a.Nests[n]]; float gx = n % 2 == 0 ? a.GX : a.GX2, gz = n % 2 == 0 ? a.GZ : a.GZ2; if ((h.X - gx) * (h.X - gx) + (h.Z - gz) * (h.Z - gz) < 220 * 220) there += FightersIn(h); }
            if (there < left * 0.65f && (_tick - a.Began) * Dt < 1200) return; { var wait = false; HillLeads(a, ref wait); AirWaits(a, ref wait); /* v0.3.10 (v0310-minds): bombed lately, it waits for the dark */ if (wait) return; } /* v0.3.3 (contract; v033-hill): the rest waits behind the Verger */ if (a.Nests.Count >= 2) { Close(a); return; } /* v0.3.1 (03 B.5): two or more close from several sides first */ Strike(a, left); return;
        }
        if (a.Phase == HiveAttack.Closing)
        {
            // v0.3.1 (03 B.5): all go in at once when every nest stands at its own hold point, or after flank.wait seconds.
            var ready = true; for (var n = 0; n < a.Nests.Count && n < a.HoldX.Length; n++) { var h = _houses[a.Nests[n]]; if (h.Able == 0 && !Held(h.I)) continue; var kept = false; HillKeeps(a.Nests[n], ref kept); if (kept) continue; /* v0.3.3 (v033-hill): the Verger keeps its line */ if ((h.X - a.HoldX[n]) * (h.X - a.HoldX[n]) + (h.Z - a.HoldZ[n]) * (h.Z - a.HoldZ[n]) > 60 * 60) { ready = false; break; } }
            if (!ready && (_tick - a.ClosedAt) * Dt < _d.Flank.Wait) return; Strike(a, left); return;
        }
        HomeLosers(a); // v0.3.1 (03 B.4): a nest whose will has gone goes home; the rest go on
        // With a soak wave only the main body's losses count: spending the first wave is what it is for.
        var lost = a.Wave > 0 ? 1 - MainLeft(a) / (float)Math.Max(1, a.MainStart) : 1 - left / (float)Math.Max(1, a.Start); if (lost > hd.GiveUp * (0.6f + 0.8f * hd.Boldness)) { _hive.CalledBack++; EndAttack(a, true, $"lost {lost * 100:F0}%, it costs too much", true); return; }
        if ((_tick - a.StruckAt) * Dt > hd.Long) { _hive.CalledBack++; EndAttack(a, true, $"{hd.Long / 60:F0} minutes and the {a.What} still holds", true); return; }
        if (RunSoak(a)) return; // the main body still waits for its breach
        var arrived = false; foreach (var i in a.Nests) { var h = _houses[i]; if (h.Able > 0 && (h.X - a.X) * (h.X - a.X) + (h.Z - a.Z) * (h.Z - a.Z) < 120 * 120) { arrived = true; break; } } if (!arrived) return;
        var done = a.Target < 0 ? MenNear(HiveMind.Party, a.X, a.Z, 200, 4 * ISimView.TicksPerSecond, out _, out _) == 0 : !Standing(a.Target); HillDone(a, ref done); /* v0.3.3 (contract; v033-hill): a trench line is done when nothing of it is dug */ AirDone(a, ref done); /* v0.3.10 (v0310-minds): a strip never falls */ if (!done) return; // v0.1.2: by what the party sees
        // Done here: on to the next thing of ours it knows nearby, if it can.
        var best = -1; var bd = 1500f * 1500; for (var j = 0; j < _hive.Mind.Buildings.Count; j++) { var k = _hive.Mind.Buildings[j]; if (k.Gone || k.Number == a.Target || Worth(k, 0, out _) <= 0) continue; var d = (k.X - a.X) * (k.X - a.X) + (k.Z - a.Z) * (k.Z - a.Z); if (d < bd && Believed(k.X, k.Z, out _, out _, out _) < left) { bd = d; best = j; } } // what it believes is there (hive.json probe)
        if (best < 0) { EndAttack(a, false, $"the {a.What} is done for and nothing else is near", true); return; } // the party sees it done: its own word
        var next = _hive.Mind.Buildings[best]; Worth(next, 0, out var what); if (a.Wave > 0) a.Wave = 3; a.X = next.X; a.Z = next.Z; a.Target = next.Number; a.What = what; foreach (var i in a.Nests) { var keep = false; HillKeeps(i, ref keep); if (!keep) Send(_houses[i], a.X, a.Z, true); } /* v0.3.3 (contract; v033-hill): the Verger keeps its line */ Think($"Attack {_hive.Attacks}: on to the {what}", a.X, a.Z);
    }

    /// <summary>The strike: every nest (or the soak wave first) goes for the aim; after a Closing, each from its own side, to its own point beside the aim on its own bearing.</summary>
    private void Strike(HiveAttack a, int left)
    {
        a.Phase = HiveAttack.Striking; a.StruckAt = _tick; a.Start = left; var soak = SplitSoak(a, left);
        for (var n = 0; n < a.Nests.Count; n++) { var i = a.Nests[n]; if (soak && !a.Soak.Contains(i)) continue; var keep = false; HillKeeps(i, ref keep); if (keep) continue; /* v0.3.3 (contract; v033-hill) */ var (x, z) = AimOf(a, n); Send(_houses[i], x, z, true); }
        if (Knows(Lesson.Flame)) { var flame = 0; foreach (var i in a.Nests) flame += Count(_houses[i], Role.Taper); if (flame > 0) Used(Lesson.Flame, "Flame bugs come with the bugs' attack", a.X, a.Z); }
        Think(soak ? $"Attack {_hive.Attacks} strikes the {a.What}: {a.SoakStart} bugs of {a.Soak.Count} nests go first to soak up the fire; the main body of {a.MainStart} waits" : $"Attack {_hive.Attacks} strikes the {a.What}: {left} bugs{(a.ClosedAt >= 0 ? $", from {a.Nests.Count} sides at once" : "")}", a.X, a.Z);
    }

    /// <summary>v0.3.1 (03 B.5): where nest n of the attack goes at the strike: after a Closing, a point 6 m from the aim on its own side (its hold point's bearing); else the aim.</summary>
    private (float, float) AimOf(HiveAttack a, int n)
    {
        if (a.ClosedAt < 0 || n >= a.HoldX.Length) return (a.X, a.Z); float dx = a.HoldX[n] - a.X, dz = a.HoldZ[n] - a.Z, l = MathF.Sqrt(dx * dx + dz * dz); return l < 1 ? (a.X, a.Z) : (a.X + dx / l * 6, a.Z + dz / l * 6);
    }

    /// <summary>v0.3.1 (03 B.5): the Closing phase. Of hive flank.bearings bearings round the aim, the one where the Hive remembers least death on the way in (its far map along the
    /// approach, flank.hold metres out), nearest the nests and turned from those it failed by lately; the nests spread over flank.spread degrees round it, each to its own hold point
    /// flank.hold metres out (the least dangerous spot within 40 m). The party's own Psybugs decide it.</summary>
    private void Close(HiveAttack a)
    {
        var f = _d.Flank; var m = Math.Min(a.Nests.Count, a.HoldX.Length); float cx = 0, cz = 0; var w = 0; for (var n = 0; n < m; n++) { var h = _houses[a.Nests[n]]; if (h.Able == 0 && !Held(h.I) || HillKeptAt(a, n)) continue; cx += h.X; cz += h.Z; w++; } if (w == 0) { Strike(a, FightersOf(a)); return; } cx /= w; cz /= w;
        var from = MathF.Atan2(cx - a.X, cz - a.Z); var best = GatherBearing(a.X, a.Z, from, f.Hold, out var cost, out var turned); var spread = Math.Clamp(f.Spread, 0, 360) * (MathF.PI / 180);
        Span<float> rel = stackalloc float[24]; Span<int> order = stackalloc int[24]; var sides = 0; // v0.3.3 (v033-hill): the Verger's household keeps its line and takes no side
        for (var n = 0; n < m; n++) { var h = _houses[a.Nests[n]]; if (HillKeptAt(a, n)) { a.HoldX[n] = h.X; a.HoldZ[n] = h.Z; continue; } rel[sides] = Angle(best, MathF.Atan2(h.X - a.X, h.Z - a.Z)); order[sides++] = n; } rel[..sides].Sort(order[..sides]);
        var edge = _g.Half - 60;
        for (var j = 0; j < sides; j++)
        {
            var n = order[j]; var h = _houses[a.Nests[n]]; var bearing = best + (sides == 1 ? 0 : spread * (j / (float)(sides - 1) - 0.5f)); float hx = Math.Clamp(a.X + MathF.Sin(bearing) * f.Hold, -edge, edge), hz = Math.Clamp(a.Z + MathF.Cos(bearing) * f.Hold, -edge, edge);
            float bx = hx, bz = hz, bd = float.MaxValue; for (var k = 0; k < 5; k++) { float px = k == 0 ? hx : hx + MathF.Sin(k * MathF.PI / 2) * 40, pz = k == 0 ? hz : hz + MathF.Cos(k * MathF.PI / 2) * 40; if (_g.Stuck(px, pz) || MathF.Abs(px) > edge || MathF.Abs(pz) > edge) continue; var dd = FarDanger(px, pz) + NearDanger(px, pz) + k * 0.01f; if (dd < bd) { bd = dd; bx = px; bz = pz; } }
            a.HoldX[n] = bx; a.HoldZ[n] = bz; if (h.Able > 0 || Hides(h.I)) DecideAs(h, new Told(OrderKind.Move, 0, bx, bz), true);
        }
        a.Phase = HiveAttack.Closing; a.ClosedAt = _tick; a.Bearing = best;
        Think($"Attack {_hive.Attacks} closes on the {a.What} from {sides} sides round the {Compass(best)}{(turned ? $": the {Compass(from)} ground cost {cost:F0} last time" : "")}; they go in together", a.X, a.Z);
    }

    /// <summary>v0.3.3 (v033-hill): nest n of the attack is the Verger's household on its line (HillKeeps): no hold point, no side, no order but its own.</summary>
    private bool HillKeptAt(HiveAttack a, int n) { var keep = false; if ((uint)n < (uint)a.Nests.Count) HillKeeps(a.Nests[n], ref keep); return keep; }

    /// <summary>v0.3.1 (03 2.C, B.5): the best of flank.bearings bearings round an aim to come in by, r metres out: the far danger map summed along the way in, how far round from where the
    /// nests are (from), and never within memory.turn degrees of a bearing an attack on this place was called back by within memory.window seconds. Turned: it chose against the near way
    /// because of what it remembers; cost: what the near way cost.</summary>
    private float GatherBearing(float x, float z, float from, float r, out float cost, out bool turned)
    {
        var n = Math.Clamp(_d.Flank.Bearings, 1, 32); var best = from; var bs = float.MaxValue; cost = Approach(x, z, from, r); var fromFailed = Failed(x, z, from);
        for (var j = 0; j < n; j++) { var a = from + j * MathF.Tau / n; var c = Approach(x, z, a, r) + MathF.Abs(Angle(from, a)) * 2 + (Failed(x, z, a) ? 1000 : 0); if (c < bs) { bs = c; best = a; } }
        turned = MathF.Abs(Angle(from, best)) > 0.1f && (cost > 0.5f || fromFailed); return best;
    }
    /// <summary>The far danger along the way in from r metres out on bearing a.</summary>
    private float Approach(float x, float z, float a, float r) { var c = 0f; for (var k = 1; k <= 6; k++) c += FarDanger(x + MathF.Sin(a) * r * k / 6, z + MathF.Cos(a) * r * k / 6); return c; }
    /// <summary>v0.3.1 (03 2.C): an attack on this place (within 300 m) was called back lately by a bearing within memory.turn degrees of a.</summary>
    private bool Failed(float x, float z, float a)
    {
        var mm = _d.Memory; foreach (var p in _hive.Past) if (p.Called && (_tick - p.Began) * Dt < mm.Window && (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < 300 * 300 && MathF.Abs(Angle(p.Bearing, a)) < mm.Turn * (MathF.PI / 180)) return true; return false;
    }
    /// <summary>v0.3.1 (03 2.C): memory.needUp for each attack on this place (within 300 m) called back within memory.window seconds.</summary>
    private float PastNeed(float x, float z)
    {
        var mm = _d.Memory; var f = 1f; foreach (var p in _hive.Past) if (p.Called && (_tick - p.Began) * Dt < mm.Window && (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < 300 * 300) f *= MathF.Max(1, mm.NeedUp); return f;
    }
    /// <summary>A bearing in a word, for its thoughts.</summary>
    private static string Compass(float a) { var k = (int)MathF.Round(a / (MathF.PI / 4)); k = ((k % 8) + 8) % 8; return k switch { 0 => "north", 1 => "north-east", 2 => "east", 3 => "south-east", 4 => "south", 5 => "south-west", 6 => "west", _ => "north-west" }; }

    /// <summary>v0.3.1 (03 B.4): nests of the attack whose will band is Go home: the Hive takes them out of it and sends them home (called back, as EndAttack does). The rest go on.</summary>
    private void HomeLosers(HiveAttack a)
    {
        for (var n = a.Nests.Count - 1; n >= 0; n--)
        {
            var i = a.Nests[n]; var h = _houses[i]; if (h.Able == 0 || h.Band != (byte)WillBand.GoHome || _hive.Wild[i]) continue; DecideAs(h, new Told(OrderKind.Back, 0, h.X, h.Z), true); SetDoing(i, HiveMind.Home); h.Because = Why.CostTooMuch; LeaveAttack(i); a.Soak.Remove(i);
            Think($"Attack {_hive.Attacks}: a nest has bled too much to go on, fell back twice, and goes home with what it can carry", h.X, h.Z);
        }
    }

    /// <summary>Whether a building of ours still stands as far as the Hive and the party know (the party sees it fall).</summary>
    private bool Standing(int number) { foreach (var k in _hive.Saw.Buildings) if (k.Number == number && k.By == HiveMind.Party) return !k.Gone; foreach (var k in _hive.Mind.Buildings) if (k.Number == number) return !k.Gone; return false; }

    /// <summary>Here: the party's own Psybugs decide it (it costs too much, it took too long); otherwise the Hive does, and its orders go by messenger.</summary>
    private void EndAttack(HiveAttack a, bool called, string why, bool here = false)
    {
        var m = _hive; m.HillNest = m.HillLine = -1; /* v0.3.3 (contract; v033-hill): the hill raid ends with its attack. Join review: was a // comment that swallowed this foreach */ foreach (var i in a.Nests) { var h = _houses[i]; if (h.Able == 0 && !Held(i) || m.Wild[i] || m.Doing[i] != HiveMind.Attacking) continue; if (called) { DecideAs(h, new Told(OrderKind.Back, 0, h.X, h.Z), here); SetDoing(i, HiveMind.Home); } else GoHome(h, here); }
        // v0.1.2 (bugs W1): what the party saw and nobody carried home yet stays with the first of its nests still alive.
        var keeper = -1; foreach (var i in a.Nests) if (_houses[i].Able > 0 || Held(i)) { keeper = i; break; } if (keeper >= 0) { Restamp(HiveMind.Party, Carried(keeper)); if ((uint)keeper < (uint)m.Holding.Length) { m.Holding[keeper] = true; m.NestNews[keeper] += m.PartyNews; } } m.PartyNews = 0; m.PartySent = -1;
        a.Called = called; Bled(a); a.Phase = HiveAttack.Ended; m.Now = null; m.Past.Add(a); if (m.Past.Count > 60) m.Past.RemoveAt(0); var rest = _d.Hive.Between * (1.5f - _d.Hive.Boldness) * (called ? 1.3f : 1); m.RestUntil = _tick + (int)(rest * ISimView.TicksPerSecond);
        Think($"Attack {m.Attacks} {(called ? "called back" : "over")}: {why}. Resting {rest / 60:F0} minutes", a.X, a.Z);
    }

    /// <summary>A nest that goes wild or dies leaves the attack it was in. v0.3.1: its hold point goes with it (the others keep theirs).</summary>
    private void LeaveAttack(int i)
    {
        if (_hive.Now is not { } a) return; var n = a.Nests.IndexOf(i); if (n < 0) return; if (_hive.HillNest == i) _hive.HillNest = _hive.HillLine = -1; /* v0.3.3 (contract; v033-hill). Join review: was a // comment that swallowed the removal */ a.Nests.RemoveAt(n); for (var k = n; k + 1 < a.HoldX.Length; k++) { a.HoldX[k] = a.HoldX[k + 1]; a.HoldZ[k] = a.HoldZ[k + 1]; }
    }

    /// <summary>v0.3.1 (03 2.C): an attack's losses reach what the Hive believes of the place, as a probe's do: its bugs lost for each of ours it knows there, against what it expected.</summary>
    private void Bled(HiveAttack a)
    {
        var start = a.Start > 0 ? a.Start : a.Most; var lost = Math.Max(0, start - FightersOf(a)); if (lost == 0 || a.Phase != HiveAttack.Striking) return; Believed(a.X, a.Z, out var men, out _, out var sector);
        if ((uint)sector >= SectorBook.Slots || !_hive.Sectors.Sectors[sector].Used) return; var pd = Pd; ref var s = ref _hive.Sectors.Sectors[sector]; s.Lost += lost;
        var measured = Math.Clamp(lost / (float)Math.Max(1, men) / MathF.Max(0.01f, pd.ExpectLoss), pd.ScaleLeast, MathF.Max(pd.ScaleLeast, pd.ScaleMost)); s.ManScale = s.ManScale > 0 ? (s.ManScale + measured) / 2 : measured;
        Think($"Attack {_hive.Attacks} lost {lost} of {start} against the {a.What}: it now thinks each of theirs there worth {s.ManScale:F1} of what it thought", a.X, a.Z);
    }

    // ---- Scouts: when it knows of nothing worth attacking, a nest goes to look beyond the last place it saw us, or out from home.

    private void Scouts()
    {
        var m = _hive; var w = _w!; foreach (var h in _houses)
        {
            if (h.Used == 0 || h.Able == 0 || m.Doing[h.I] != HiveMind.Scouting) continue; if ((_tick - m.Since[h.I]) * Dt > 9000 || (h.X - h.GoX) * (h.X - h.GoX) + (h.Z - h.GoZ) * (h.Z - h.GoZ) < 150 * 150 && !OrderOut(h.I) && ((uint)h.I >= (uint)m.RouteN.Length || m.RouteN[h.I] == 0) /* v0.3.10: not while its order is still with a messenger (it stands at home), nor at the first hole of its way */) GoHome(h, true);
        }
        if (m.Now is not null || _tick < m.NextScout || _tick < m.RestUntil) return; m.NextScout = _tick + (int)(_d.Hive.Scout * ISimView.TicksPerSecond);
        // Beyond the newest sighting, away from home; or, knowing nothing, out in a new direction each time.
        var mind = m.Mind; var newest = -1; for (var s = 0; s < mind.At.Length; s++) if (mind.At[s] > 0 && (newest < 0 || mind.At[s] > mind.At[newest])) newest = s; float x, z; var edge = _g.Half - 300;
        // Each party goes further than the last, up to the edge of the planet, then begins near again: the way they came from first, a little to either side.
        // The newest sighting counts even when that square has since been seen empty (the stinger died): it is still the way they came from. Ten steps reach across the planet.
        var far = 3000 + Math.Max(1500f, (_g.Half * 1.6f - 3000) / 9) * (m.ScoutN % 10);
        // Short of an ore it digs nowhere: every other party looks in a new direction instead, for fields it doesn't know yet (it knows only fields its nests have been near).
        if (newest >= 0 && !(m.ScoutN % 2 == 1 && Starved() != Good.None)) { float dx = mind.X[newest] - w.Hive.X, dz = mind.Z[newest] - w.Hive.Z; var a = MathF.Atan2(dx, dz) + (m.ScoutN % 5 - 2) * 0.3f; x = w.Hive.X + far * MathF.Sin(a); z = w.Hive.Z + far * MathF.Cos(a); }
        else { var a = m.ScoutN * 2.39996f; x = w.Hive.X + far * MathF.Sin(a); z = w.Hive.Z + far * MathF.Cos(a); }
        if (FollowsHome(out var ax, out var az)) { x = ax; z = az; } /* v0.3.10 (v0310-minds): the way one of our aircraft flew off */ x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge); Household? pick = null; var pd = float.MaxValue;
        foreach (var h in _houses) { if (!Free(h) || h.Plan == Plan.Attack || KeptOut(h) /* v0.3.3 (contract): a flight or a Verger household is never picked for this (KeptOut) */) continue; var d = (h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z) + h.Able * 4000f; if (d < pd) { pd = d; pick = h; } }
        if (pick is null) return; m.ScoutN++; SetDoing(pick.I, HiveMind.Scouting); Decide(pick, new Told(OrderKind.Move, 0, x, z)); Think($"Knows of nothing worth attacking: a nest goes to look", x, z);
    }
}

/// <summary>The Hive at a glance, for tools and tests (it tells what our side can't know). Phase: -1 no attack, 0 gathering, 1 striking.</summary>
public readonly record struct HiveSummary(int Places, int Going, int Lost, int Burrows, int Nests, int Bugs, int Wild, int Attacks, int CalledBack, int Phase, int Raised, long Returned, int Iron, int Copper, int Coal, int Food, int Lean, int Carrying, int Defending, int Known = 0, int Squares = 0, long Delivered = 0,
    /* v0.1.1 (A6): colonies at the landing, that ever stood, lost; what turned the Hive to war (0 not yet, 1 the fortress, 2 the colonies, 3 the time) */ int Landed = 0, int Colonies = 0, int ColoniesLost = 0, int Turned = 0);

public sealed partial class BattleSim
{
    public HiveSummary Hive()
    {
        if (_w is not { } w || _hive.PlaceOf.Length == 0) return default; var m = _hive; int standing = 0, going = 0, lost = 0, nests = 0, bugs = 0, wild = 0, carrying = 0, defending = 0;
        foreach (var p in m.Places) { if (p.State == HivePlace.Standing) standing++; else if (p.State == HivePlace.Going) going++; else lost++; }
        foreach (var h in _houses) { var held = h.Used > 0 && Held(h.I); if (h.Used == 0 || h.Able == 0 && !held) continue; nests++; bugs += h.Able + (held ? BelowIn(h.I) : 0); /* a nest in a tunnel is away, not dead */ if (m.Wild[h.I]) wild++; if (m.Doing[h.I] == HiveMind.Defending) defending++; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Load != 0 && _b[i].Act != Act.Dead) carrying++; }
        var hv = w.Hive; return new HiveSummary(standing, going, lost, _burrows.Length, nests, bugs, wild, m.Attacks, m.CalledBack, m.Now?.Phase ?? -1, m.Raised, m.Returned, hv.Has[(int)Good.Iron], hv.Has[(int)Good.Copper], hv.Has[(int)Good.Coal], hv.Has[(int)Good.Food], m.Lean, carrying, defending, MindBuildings(), MindSquares(), m.Delivered, m.ColoniesLanded, m.ColoniesMade, m.ColoniesLost, m.Why);
    }
}

public sealed partial class BattleSim
{
    /// <summary>Each place of the Hive in a line, for tools: what stands there, what lies in its dig and gardens, how many work and sleep.</summary>
    public string HivePlaces()
    {
        if (_w is null || _hive.PlaceOf.Length == 0) return ""; var sb = new System.Text.StringBuilder(); for (var k = 0; k < _hive.Places.Count; k++)
        {
            var p = _hive.Places[k]; int workers = 0, deep = 0, nests = 0; foreach (var h in _houses) { if (h.Used == 0 || h.Able == 0 || _hive.PlaceOf[h.I] != k) continue; nests++; if (_hive.Deep[h.I]) deep++; for (var i = h.First; i < h.First + h.Used; i++) if (_b[i].Able && _task[i].Duty is Duty.Fetch or Duty.Carry) { if (workers++ == 0) sb.AppendLine($"    e.g. {_b[i].Act} at {_b[i].X:F0},{_b[i].Z:F0} load {_b[i].Load}x{_b[i].Many} wait {_b[i].Wait:F1} held {_b[i].Held:F1} v {_b[i].VX:F2},{_b[i].VZ:F2} task {_task[i].Duty} {_task[i].Other} to {_task[i].X:F0},{_task[i].Z:F0} home {h.HomeX:F0},{h.HomeZ:F0} deep {DeepAsleep(i, _b[i])}"); } }
            string S(Structure? s) => s is null ? "-" : s.Ruin ? "ruin" : s.Built < 1 ? $"{s.Built * 100:F0}%" : string.Join("/", Enumerable.Range(1, WarState.Goods - 1).Where(g => s.Has[g] > 0).Select(g => $"{NameOf((Good)g)} {s.Has[g]}"));
            sb.AppendLine($"  place {k} {(p.State == HivePlace.Standing ? "standing" : p.State == HivePlace.Going ? "going" : "lost")} at {p.X:F0},{p.Z:F0}: field {(p.Field >= 0 ? NameOf(_w.Planet.Patches[p.Field].Good) : "-")}, dig {S(p.Pit)}, tower {S(p.Tower)}, gardens {S(p.Garden)} {S(p.Garden2)}; {nests} nests ({deep} deep), {p.Bugs} of {p.Room} bugs, {workers} at work");
        }
        int all = 0, empty = 0, taken = 0, ours = 0, far = 0, refused = 0; foreach (var o in _w.Planet.Patches)
        {
            all++; if (o.Left <= 0) { empty++; continue; } var f = Array.IndexOf(_w.Planet.Patches, o); if (_hive.Refused.Contains(f)) { refused++; continue; } if (_hive.Places.Any(p => p.State != HivePlace.Lost && (p.Field == f || Vector2.Distance(new(p.X, p.Z), new(o.X, o.Z)) < 600))) { taken++; continue; }
            if (NearKnown(o.X, o.Z, 400)) { ours++; continue; } if (!_hive.Places.Any(p => p.State == HivePlace.Standing && Vector2.Distance(new(p.X, p.Z), new(o.X, o.Z)) <= _d.Hive.Reach)) far++;
        }
        sb.AppendLine($"  fields: {all}, empty {empty}, refused {refused}, taken {taken}, near us {ours}, beyond reach {far}, free {all - empty - refused - taken - ours - far}");
        return sb.ToString();
    }

    // ---- v0.1.2 (rooms W4, the owner: the Hive built to scale and enterable, its heart guarded inside by elite Hive guards)

    /// <summary>At the landing: stacks.hiveGuards Hive guards (bug_guard) in a nest of their own that the Hive never sends anywhere: they hold the throats (the slots at the gates' doorways)
    /// and rest in the guard rooms, asleep until our men come in, then each holds its room and the next one. The heart's health is set (stacks.heartHealth).</summary>
    private void HiveGuards()
    {
        var w = _w!; if (w.Hive is not { } hive || !HasRooms(hive) || RoomsOf(hive) is not { } rn || PlanOf(rn) is not { } p) return; var n = Math.Min(St.HiveGuards, p.Slots); var kind = GuardKind; if (n <= 0 || kind < 0) return;
        var got = RaiseHouse(n, 0, hive.X, hive.Z, guards: true); if (got < 0) return; var h = _houses[got]; if ((uint)got < (uint)_hive.PlaceOf.Length) _hive.PlaceOf[got] = -1; // not the Hive's to send: they keep the Hive
        if (_keeper.Length != _houses.Length) Array.Resize(ref _keeper, _houses.Length); _keeper[got] = true; var k = _d.Kinds[kind];
        // the throats first (door slots of the rooms with a gate), then the guard rooms, then the rooms round the heart
        uint gates = 0; foreach (var o in p.Outer) gates |= 1u << p.F.Doors[o].A; var placed = 0;
        for (var pass = 0; pass < 4 && placed < n; pass++)
            for (var g = 0; g < p.Slots && placed < n; g++)
            {
                if (rn.Occ[g] >= 0 || p.SpotKind[g] == RoomPlan.Egg) continue; var r = p.SpotRoom[g]; var bit = 1u << r;
                var fits = pass switch { 0 => (gates & bit) != 0 && p.SpotKind[g] == RoomPlan.Door, 1 => (p.Guards & bit) != 0, 2 => p.HeartRoom >= 0 && (p.Sees[p.HeartRoom] & bit) != 0, _ => true }; if (!fits) continue;
                var i = h.First + placed; ref var b = ref _b[i]; b.Kind = (byte)kind; b.Role = Role.Swarm; b.Full = k.Health * _d.Shells[b.Shell].Health; b.Hp = b.Full; if (!PutInRoom(i, hive, rn, g)) continue; b.Act = Act.Idle; placed++;
            }
        for (var i = h.First + placed; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead || b.Gone) continue; b.Act = Act.Dead; b.Gone = true; b.Hp = 0; } h.Able = h.Fighters = h.AbleThen = placed;
        Think($"{placed} guards keep the heart", hive.X, hive.Z);
    }
}
