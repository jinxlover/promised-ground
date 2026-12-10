using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 (v032-bugs, G08; E:/Dirtside-data/v032-prep/plan-v032-bugs.md 2): roaming patrols. Each standing colony keeps patrol.each small households of patrol.size bugs walking a set
// round all war: its own feeding ground, out along a wide loop towards the nearest other place's gardens (no point further than patrol.far from home), back by the other side, lingering
// patrol.linger s at each point as if grazing. Once the Hive has turned its own place keeps patrol.hive more. Built on the colonies' scouts (BattleSim.War.HiveOpen.cs ColonyScouts):
// the first ones free, the ones that replace the dead paid like scouts.
// When its eyes see our men (SeerOf's rule: hive.eyes, a ranged nest further at night) it summons (BattleSim.War.Summon.cs) if a Psybug of it may, fights when its fighters are
// patrol.odds a man or men are within patrol.close, and otherwise runs home with what it saw (handed over in the first circle it walks into, as any nest in the field: HandOver).
// Back to its round after patrol.calm s with nobody seen; down to patrol.flee of its start it runs home. A patrol home rests patrol.home s and goes out on its round again.
// The bug player: no automatic patrols (the computer's habit only); a nest given Patrol attack-moves to and fro (Shift: more points, up to six) until given another order.
// One thread (Patrols, once a second from Opening). Nothing here allocates while it runs but the thoughts of rare events.
public sealed partial class BattleSim
{
    private static readonly BattleData.PatrolData NoPatrol = new();
    private BattleData.PatrolData Ptd => _d.Hive.Patrol ?? NoPatrol;

    /// <summary>The patrols' and summons' arrays by nest and by body, sized when first needed (an old save lacks them).</summary>
    private void SizePatrols()
    {
        if (_upAt.Length != _b.Length) _upAt = new int[_b.Length];
        var m = _hive; var n = _houses.Length; if (m.PatrolN.Length == n && m.PatrolX.Length == n * HiveMind.PatrolPoints) return;
        Grow(ref m.PatrolN, n, 0); Grow(ref m.PatrolK, n, 0); Grow(ref m.PatrolAt, n, -100000); Grow(ref m.PatrolHere, n, -1); Grow(ref m.PatrolOrd, n, -100000); Grow(ref m.PatrolId, n, -1);
        Grow(ref m.SawAt, n, -100000); Grow(ref m.SawMen, n, 0); Grow(ref m.SummonedAt, n, -100000); Grow(ref m.SawX, n, 0f); Grow(ref m.SawZ, n, 0f); Grow(ref m.PatrolDo, n, (byte)0);
        Grow(ref m.PatrolX, n * HiveMind.PatrolPoints, 0f); Grow(ref m.PatrolZ, n * HiveMind.PatrolPoints, 0f);
        static void Grow<T>(ref T[] a, int size, T fill) { var old = a.Length; if (old == size) return; Array.Resize(ref a, size); for (var k = old; k < size; k++) a[k] = fill; }
    }

    /// <summary>A patrol: a round of points, and still the household that was made one (its slot not raised again).</summary>
    private bool PatrolHouse(Household h) { var m = _hive; return (uint)h.I < (uint)m.PatrolN.Length && m.PatrolN[h.I] > 0 && h.Used > 0 && _b[h.First].Id == m.PatrolId[h.I]; }

    // ---- Once a second (Opening, before anything else of it: all war, and in a war played as the bugs).

    private void Patrols()
    {
        var m = _hive; if (m.PlaceOf.Length == 0) return; SizePatrols(); var pd = Ptd;
        foreach (var h in _houses)
        {
            var i = h.I; if ((uint)i >= (uint)m.Doing.Length) continue;
            if (m.PatrolN[i] > 0 && !PatrolHouse(h)) { m.PatrolN[i] = 0; m.PatrolDo[i] = 0; } // died out, or its slot was raised again
            if (h.Used == 0 || h.Able == 0) continue;
            switch (m.Doing[i])
            {
                case HiveMind.Patrolling:
                    if (!PatrolHouse(h)) { SetDoing(i, HiveMind.Home); continue; } if (Wild(h)) { SetDoing(i, HiveMind.Home); m.PatrolDo[i] = 0; continue; } // wild: WildHive drives it
                    if (PersonBugs) { PersonPatrol(h); continue; } if (SwarmLeaves(h) || _stage is not null) continue; ComputerPatrol(h); continue;
                case HiveMind.Answering: if (!PersonBugs && !SwarmLeaves(h) && !Wild(h) && SummonOf(i) < 0) AnswerCalm(h); continue;
            }
        }
        if (HiveMinded || _stage is not null || _tick * Dt < pd.Start || pd.Size <= 0) return; // the computer's habit only; never in the Spectate battle (it is staged)
        var w = _w!; var every = SummonTicks(pd.Every); var rest = SummonTicks(pd.Home); var edge = _g.Half - 60;
        for (var k = 0; k < m.Places.Count; k++)
        {
            var p = m.Places[k]; if (p.State != HivePlace.Standing) continue; var want = k == 0 ? w.WokenAt >= 0 && !w.Hive.Ruin ? Math.Max(0, pd.Hive) : 0 : p.Den is { Stands: true } ? Math.Max(0, pd.Each) : 0; if (want == 0) continue;
            var out_ = 0; Household? again = null;
            foreach (var h in _houses)
            {
                if (!PatrolHouse(h) || m.PlaceOf[h.I] != k || h.Able == 0) continue;
                if (m.Doing[h.I] == HiveMind.Home && !Wild(h) && h.Plan != Plan.Attack && HomeSince(h) is var since and >= 0 && _tick - since >= rest) { if (h.Able * 2 < Math.Max(1, pd.Size)) { m.PatrolN[h.I] = 0; continue; } again ??= h; } // too few left: it is a small household at home now
                out_++;
            }
            if (again is not null) { StartRound(again, k); Think("A patrol rested at home goes out on its round again", p.X, p.Z); continue; }
            var free = p.Patrols < want; if (out_ >= want || !free && _tick - p.PatrolAt < every) continue;
            var nest = NestMake(); if (nest is null) continue; var f = pd.Size / (float)Math.Max(1, _d.Household.Size); var c = nest.Cost; var cost = new Cost((int)MathF.Ceiling(c.Iron * f), (int)MathF.Ceiling(c.Copper * f), (int)MathF.Ceiling(c.Coal * f), (int)MathF.Ceiling(c.Food * f));
            if (!free && !CanPay(Side.Bugs, cost)) continue; var at = FreeHouse(); if (at < 0) return; var spot = SpotFor(k, at); if (!free) Pay(Side.Bugs, cost);
            var got = RaiseHouse(pd.Size, SeamOf(_dice.Below(64)), Math.Clamp(spot.X, -edge, edge), Math.Clamp(spot.Y, -edge, edge), k == 0 ? -1 : p.Burrow); if (got < 0) { if (!free) PayBack(Side.Bugs, cost); continue; }
            m.Seat.Forget(got); m.PlaceOf[got] = k; m.Wild[got] = false; m.Cut[got] = -1; m.Holding[got] = false; m.NestNews[got] = 0; p.Patrols++; p.PatrolAt = _tick; if (!free) m.PaidNests++;
            StartRound(_houses[got], k); Think(k == 0 ? "The Hive sends a patrol on its round" : "A colony sends a patrol on its round", p.X, p.Z);
        }
    }

    /// <summary>A patrol sent home: the tick it got there (within patrol.homeAt of its spot; kept in PatrolHere, which its round no longer needs), or -1 while it is still on the way.
    /// Its rest counts from then, so a patrol running home with news is never turned back onto its round before it hands the news over.</summary>
    private int HomeSince(Household h)
    {
        var m = _hive; var i = h.I; if (!NearHome(h, MathF.Max(1, Ptd.HomeAt))) { m.PatrolHere[i] = -1; return -1; }
        if (m.PatrolHere[i] < m.Since[i]) m.PatrolHere[i] = _tick; return m.PatrolHere[i]; // a tick from before it was sent home is its last linger on the round
    }

    /// <summary>A household of place k becomes a patrol and sets out on its round.</summary>
    private void StartRound(Household h, int k)
    {
        var m = _hive; var i = h.I; PlanRound(h, k); m.PatrolId[i] = _b[h.First].Id; m.PatrolK[i] = 0; m.PatrolDo[i] = 0; m.SawAt[i] = -100000; SetDoing(i, HiveMind.Patrolling); m.Holding[i] = false;
        GoRound(h, false);
    }

    /// <summary>On to its point now (PatrolK): set out, and the walk decided (the Hive's seat, no messenger: the colony's own word). Next: first on to the next point.</summary>
    private void GoRound(Household h, bool next)
    {
        var m = _hive; var i = h.I; if (next) m.PatrolK[i] = (m.PatrolK[i] + 1) % Math.Max(1, m.PatrolN[i]); var at = i * HiveMind.PatrolPoints + m.PatrolK[i];
        m.PatrolAt[i] = _tick; m.PatrolHere[i] = -1; m.PatrolOrd[i] = _tick; DecideHere(h, new Told(OrderKind.Move, 0, m.PatrolX[at], m.PatrolZ[at]));
    }

    /// <summary>The round of a patrol of place k: its feeding ground; then, with another place within patrol.reach, out wide to one side, that place's gardens (no further than patrol.far
    /// from home), and back wide by the other side; with none, three points on a ring of patrol.ring. Every point on open ground inside the map.</summary>
    private void PlanRound(Household h, int k)
    {
        var m = _hive; var pd = Ptd; var p = m.Places[k]; var at = h.I * HiveMind.PatrolPoints; var n = 0; var (fx, fz) = Feeding(k);
        var near = -1; var bd = MathF.Max(0, pd.Reach); bd *= bd;
        for (var j = 0; j < m.Places.Count; j++) { if (j == k) continue; var q = m.Places[j]; if (q.State != HivePlace.Standing || j == 0 && _w!.Hive.Ruin) continue; var d = (q.X - p.X) * (q.X - p.X) + (q.Z - p.Z) * (q.Z - p.Z); if (d < bd) { bd = d; near = j; } }
        Put(fx, fz);
        if (near >= 0)
        {
            var (gx, gz) = Feeding(near); float dx = gx - p.X, dz = gz - p.Z, d = MathF.Sqrt(dx * dx + dz * dz); var far = MathF.Max(200, pd.Far); if (d > far) { gx = p.X + dx / d * far; gz = p.Z + dz / d * far; }
            float mx = (fx + gx) / 2, mz = (fz + gz) / 2, ox = -(gz - fz), oz = gx - fx, ol = MathF.Max(1, MathF.Sqrt(ox * ox + oz * oz)), wide = MathF.Max(0, pd.Wide); ox /= ol; oz /= ol;
            Put(mx + ox * wide, mz + oz * wide); Put(gx, gz); Put(mx - ox * wide, mz - oz * wide);
        }
        else { var r = MathF.Max(100, pd.Ring); var a0 = h.I * 2.39996f; for (var t = 0; t < 3; t++) Put(p.X + r * MathF.Sin(a0 + t * MathF.Tau / 3), p.Z + r * MathF.Cos(a0 + t * MathF.Tau / 3)); }
        m.PatrolN[h.I] = n;
        void Put(float x, float z) { if (n >= HiveMind.PatrolPoints) return; (x, z) = OpenGround(x, z); m.PatrolX[at + n] = x; m.PatrolZ[at + n] = z; n++; }
    }

    /// <summary>A place's feeding ground: its gardens standing, else its dig, else the place itself (the Hive's own).</summary>
    private (float, float) Feeding(int k)
    {
        var p = _hive.Places[k]; if (p.Garden is { Stands: true } g) return (g.X, g.Z); if (p.Garden2 is { Stands: true } g2) return (g2.X, g2.Z); if (p.Pit is { Stands: true } d) return (d.X, d.Z); return (p.X, p.Z);
    }

    /// <summary>A point inside the map, off water and stuck ground (six tries 40 m round it).</summary>
    private (float, float) OpenGround(float x, float z)
    {
        var edge = _g.Half - 60; x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge); if (!_g.Stuck(x, z) && _g.Water(x, z) <= 0.6f) return (x, z);
        for (var n = 0; n < 6; n++) { var a = n * MathF.Tau / 6; float px = Math.Clamp(x + 40 * MathF.Sin(a), -edge, edge), pz = Math.Clamp(z + 40 * MathF.Cos(a), -edge, edge); if (!_g.Stuck(px, pz) && _g.Water(px, pz) <= 0.6f) return (px, pz); }
        return (x, z);
    }

    /// <summary>What a household's eyes see of our men now (hive.eyes from the edge of its spread; a nest with ranged bugs further at night, as SeerOf): how many, their middle, and the nearest
    /// to (fx, fz) and how far. Remembered by nest (SawAt, SawMen, SawX, SawZ).</summary>
    private int Eyes(Household h, float fx, float fz, out float mx, out float mz, out float nx, out float nz, out float nearest)
    {
        var m = _hive; mx = mz = nx = nz = 0; nearest = float.MaxValue; var i = h.I; var spread = (uint)i < (uint)_eyeR.Length ? _eyeR[i] : 0; if (spread <= 0) return 0;
        var night = _dark > 0.001f && Nd.RangedSight > 1 && i < _eyeRanged.Length && _eyeRanged[i] ? 1 + (Nd.RangedSight - 1) * _dark : 1; var r = _d.Hive.Eyes * night + spread; r *= r; var men = 0; var nd = float.MaxValue;
        for (var j = 0; j < FirstBug; j++)
        {
            ref readonly var b = ref _b[j]; if (!b.Able) continue; float dx = b.X - h.X, dz = b.Z - h.Z; if (dx * dx + dz * dz > r) continue; men++; mx += b.X; mz += b.Z;
            var d = (b.X - fx) * (b.X - fx) + (b.Z - fz) * (b.Z - fz); if (d < nd) { nd = d; nx = b.X; nz = b.Z; }
        }
        if (men == 0) return 0; mx /= men; mz /= men; nearest = MathF.Sqrt(nd); m.SawAt[i] = _tick; m.SawMen[i] = men; m.SawX[i] = mx; m.SawZ[i] = mz; return men;
    }

    /// <summary>The computer's patrol, once a second: walking its round (0), summoning (1) or fighting (2); seeing men it summons, fights or runs home with the news.</summary>
    private void ComputerPatrol(Household h)
    {
        var m = _hive; var pd = Ptd; var i = h.I; var men = Eyes(h, h.X, h.Z, out var mx, out var mz, out var nx, out var nz, out var near);
        if (h.Start > 0 && h.Fighters < pd.Flee * h.Start) { m.PatrolDo[i] = 0; GoHome(h, true); Think(men > 0 ? "A patrol cut down: it runs home with what it saw" : "A patrol cut down: it goes home", h.X, h.Z); return; }
        var close = men > 0 && near <= pd.Close; var stung = _tick - h.StungAt < SummonTicks(pd.Stung);
        switch (m.PatrolDo[i])
        {
            case 1: // summoning: it holds round its Psybug; men too close and it fights to cover it
            {
                var by = SummonBy(i); if (by >= 0) { if (close || stung) Send(h, nx, nz, true); return; }
                var heard = false; foreach (ref readonly var s in m.Summons.AsSpan()) if (s.State >= Summon.Going && s.Nest == i) { heard = true; break; }
                if (heard) { m.PatrolDo[i] = 2; if (men > 0) Send(h, mx, mz, true); return; }
                m.PatrolDo[i] = 0; break; // the Psybug was killed, or nobody came: it chooses again (no summons for summon.again)
            }
            case 2: // fighting: on the men it sees; back to its round once it has seen none for patrol.calm
            {
                if (men > 0) { Send(h, mx, mz, true); return; } if ((_tick - m.SawAt[i]) * Dt < pd.Calm) return;
                m.PatrolDo[i] = 0; GoRound(h, false); Think("No more of them: the patrol goes back to its round", h.X, h.Z); return;
            }
        }
        if (men > 0 || stung)
        {
            if (men > 0 && CanSummon(h, out var psybug, out _) && Dist(_b[psybug].X, _b[psybug].Z, nx, nz) <= Smd.See && StartSummon(h, psybug, mx, mz, false))
            { m.PatrolDo[i] = 1; DecideHere(h, new Told(OrderKind.Move, 0, h.X, h.Z)); if (close) Send(h, nx, nz, true); Think("A patrol saw them: its Psybug stops to summon", h.X, h.Z); return; }
            if (stung || close || h.Fighters >= pd.Odds * men) { m.PatrolDo[i] = 2; m.SawAt[i] = _tick; if (men > 0) Send(h, mx, mz, true); Think("A patrol saw them and goes for them", h.X, h.Z); return; }
            m.PatrolDo[i] = 0; GoHome(h, true); Think("A patrol saw too many of them: it runs home with what it saw", h.X, h.Z); return; // the colony wakes by its own rules when it hears (HandOver, its messengers)
        }
        // Walking its round: at the point (within 60 m), it lingers; a point it can't reach in patrol.leg is given up.
        var at = i * HiveMind.PatrolPoints + m.PatrolK[i]; float tx = m.PatrolX[at], tz = m.PatrolZ[at];
        if (Dist(h.X, h.Z, tx, tz) < 60) { if (m.PatrolHere[i] < 0) m.PatrolHere[i] = _tick; else if ((_tick - m.PatrolHere[i]) * Dt >= pd.Linger) GoRound(h, true); return; }
        if ((_tick - m.PatrolAt[i]) * Dt > pd.Leg) { GoRound(h, true); return; }
        if (Dist(h.GoX, h.GoZ, tx, tz) > 30 && _tick - m.PatrolOrd[i] > DelayTicks + 3 * ISimView.TicksPerSecond) { m.PatrolOrd[i] = _tick; DecideHere(h, new Told(OrderKind.Move, 0, tx, tz)); } // its walk was taken by a sting answered or a fight
    }

    private static float Dist(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    /// <summary>A household that answered a summons, once it is all up: on the men it sees; none for summon.calm s and it walks home over the ground (carrying its dead by the old rules).</summary>
    private void AnswerCalm(Household h)
    {
        var m = _hive; var men = Eyes(h, h.X, h.Z, out var mx, out var mz, out _, out _, out _); if (men > 0) { Send(h, mx, mz, true); return; }
        if ((_tick - Math.Max(m.SawAt[h.I], m.Since[h.I])) * Dt < Smd.Calm) return; GoHome(h, true); Think("The answer has seen nobody for a while: it walks home", h.X, h.Z);
    }

    // ---- The bug player's patrol.

    /// <summary>The person's patrol, once a second: an attack-move round its points (to and fro with two). No summons, no running home: the person decides those.</summary>
    private void PersonPatrol(Household h)
    {
        var m = _hive; var i = h.I; var n = Math.Max(1, m.PatrolN[i]); var at = i * HiveMind.PatrolPoints + m.PatrolK[i] % n; float tx = m.PatrolX[at], tz = m.PatrolZ[at];
        if (Dist(h.X, h.Z, tx, tz) < 40) { m.PatrolK[i] = (m.PatrolK[i] + 1) % n; at = i * HiveMind.PatrolPoints + m.PatrolK[i]; m.PatrolOrd[i] = _tick; GiveNest(h, new Told(OrderKind.Attack, 0, m.PatrolX[at], m.PatrolZ[at])); return; }
        if (Dist(h.GoX, h.GoZ, tx, tz) > 30 && _tick - m.PatrolOrd[i] > 3 * ISimView.TicksPerSecond) { m.PatrolOrd[i] = _tick; GiveNest(h, new Told(OrderKind.Attack, 0, tx, tz)); }
    }

    /// <summary>The person's Patrol order (BugGive): to and fro between where the nest is and the click; with Shift, to a patrol already walking, the click is one more point (six at most).</summary>
    private void BugPatrol(Household h, in Told o)
    {
        SizePatrols(); var m = _hive; var i = h.I; var at = i * HiveMind.PatrolPoints; var edge = _g.Half - 20; float x = Math.Clamp(o.X, -edge, edge), z = Math.Clamp(o.Z, -edge, edge);
        if (o.Then && PatrolHouse(h) && m.Doing[i] == HiveMind.Patrolling) { if (m.PatrolN[i] < HiveMind.PatrolPoints) { m.PatrolX[at + m.PatrolN[i]] = x; m.PatrolZ[at + m.PatrolN[i]] = z; m.PatrolN[i]++; } return; }
        m.PatrolX[at] = h.X; m.PatrolZ[at] = h.Z; m.PatrolX[at + 1] = x; m.PatrolZ[at + 1] = z; m.PatrolN[i] = 2; m.PatrolK[i] = 1; m.PatrolId[i] = _b[h.First].Id; m.PatrolDo[i] = 0; m.PatrolAt[i] = m.PatrolOrd[i] = _tick; m.PatrolHere[i] = -1;
        SetDoing(i, HiveMind.Patrolling); GiveNest(h, new Told(OrderKind.Attack, 0, x, z));
    }

    /// <summary>The person's Summon order (BugGive): a Psybug of the nest summons where it stands, facing the nearest man its eyes see (else out from home).</summary>
    private void BugSummon(in Told o)
    {
        if (NestOf(o.Group) is not { } h) { _bugWhy = GoneWhy(o.Group); return; } if (h.Able == 0) { _bugWhy = "busy"; return; } if (Wild(h)) { _bugWhy = "wild"; return; }
        if (!CanSummon(h, out var psybug, out var why)) { _bugWhy = why; return; }
        ref readonly var b = ref _b[psybug]; float mx, mz; if (Eyes(h, b.X, b.Z, out _, out _, out var nx, out var nz, out _) > 0) { mx = nx; mz = nz; } else { mx = b.X + (b.X - h.HomeX) * 4; mz = b.Z + (b.Z - h.HomeZ) * 4; }
        Take(h); if (!StartSummon(h, psybug, mx, mz, true)) _bugWhy = "busy";
    }
}
