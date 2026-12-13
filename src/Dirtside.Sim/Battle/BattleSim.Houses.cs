using System.Numerics;

namespace Dirtside.Sim.Battle;

// Households. Nobody orders them: one proposes a place, the Beadles of neighbours hear it, each weighs it with what its own scouts found, and when enough agree they go.
public sealed partial class BattleSim
{
    private const int HeatSide = 64; private float HeatSize => 2 * _g.Half / HeatSide;
    private int HeatAt(float x, float z) => _w is not null ? ((int)MathF.Floor(z / 32) & HeatSide - 1) * HeatSide + ((int)MathF.Floor(x / 32) & HeatSide - 1) : Math.Clamp((int)((z + _g.Half) / HeatSize), 0, HeatSide - 1) * HeatSide + Math.Clamp((int)((x + _g.Half) / HeatSize), 0, HeatSide - 1);
    private const int Every = 10; private const float HouseDt = Every * Dt;

    private void ThinkHouse(Household h, FxList fx, int worker)
    {
        if ((_tick + h.I) % Every != 0 || _w is not null && Dozes(h)) return; var t = _d.Bugs; Muster(h); CountDead(h); if (h.Able == 0) { if (_w is not null && Held(h.I)) return; /* v0.3.10 (v0310-minds): all of it in a hole or a tunnel: it keeps its plan */ h.Plan = Plan.Leave; h.Ready = false; return; }
        Learn(h); if (h.Forced) ChargeEnds(h); /* v0.3.1 (v031-medbug, plan 06 B.4): a person's charge ends at its point (War/BattleSim.War.Chrism.cs) */ if (_w is not null) { WillStep(h); Ask(h, default); return; } /* v0.3.1 (03 B.4): the household's will */ if (h.Player) { if (h.Goal >= 0 && (h.FieldGoal != h.Goal || _tick - h.FieldAt > 160)) FindWays(h, _finders[worker]); Ask(h, _g.Lookout[0]); return; } var since = (_tick - h.Since) * Dt; var enemy = h.Target >= 0 ? _g.Lookout[h.Target] : _g.Lookout[0];
        // Too few to go on: home. But not while they hold part of the line and it costs them little.
        if (h.Plan is not (Plan.Leave or Plan.Rest) && h.Fighters < h.Start * t.Spent && (h.Plan != Plan.Attack || h.Reached == 0 || _tick - h.Reached > 200 || h.Fighters < h.Start * t.Spent * 0.4f)) { Set(h, Plan.Leave, fx, Choice.Leave, Why.CostTooMuch); h.GoX = h.HomeX; h.GoZ = h.HomeZ; NewGoal(h, _g.CellAt(h.HomeX, h.HomeZ)); }
        switch (h.Plan)
        {
            case Plan.Rest: if (since > h.Patience) { h.Target = NearLookout(h.X, h.Z, 0); Set(h, Plan.Scout, fx, Choice.Scout, Why.KnowTooLittle); SendScouts(h, fx); } break;
            case Plan.Scout: if (h.ScoutsOut == 0 || since > t.ScoutPatience) { var known = Known(h); if (h.ScoutsOut > 0) { h.Cost[h.Target] += 0.4f; } Set(h, Plan.Agree, fx, Choice.Propose, known > 1.5f ? Why.FoundGuns : h.ScoutsOut > 0 ? Why.ScoutsLost : Why.FoundGap); } break;
            case Plan.Agree: if (Agree(h, fx)) { ChooseMass(h); Set(h, Plan.Mass, fx, h.Flank == 0 ? Choice.Mass : Choice.Flank, Why.WeakPlace); } break;
            case Plan.Mass:
            {
                var ready = 0; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Role is Role.Porter or Role.Chrism) continue; float dx = b.X - h.MassX, dz = b.Z - h.MassZ; if (dx * dx + dz * dz < 30 * 30) ready++; } h.Ready = ready >= h.Fighters * t.ReadyShare;
                // Found by the guns: waiting here is dying here. From close they go at once, and the rest of the front with them; from further off they run forward to the next fold.
                if (h.Shelled >= t.ShelledMove && _tick - h.ShelledAt < 40 && since > 2) { h.Shelled = 0; h.Heat[HeatAt(h.MassX, h.MassZ)] += 2.5f; if (h.Driven || h.Front < t.SecondFrom * 1.25f) { Strike(h, fx, Why.Shelled); break; } h.Driven = true; ChooseMass(h, true); fx.House(h.I, Choice.MoveMass, Why.Shelled, h.MassX, h.MassZ); break; }
                if (h.Ready && h.Accord < 2) h.Accord += t.AccordRise * 2 * HouseDt * (1 + h.Boldness); var (with, waiting, went) = Others(h);
                // The near ones go, and those behind hear it and run after them. While nobody has gone, those lying far back move up.
                if (h.Ready && h.Front > t.SecondFrom && !h.MovedUp && went == 0 && h.Accord >= t.AccordForAttack) { h.MovedUp = true; if (!_gathered) h.Accord = MathF.Min(h.Accord, 0.35f); ChooseMass(h, true); Set(h, Plan.Mass, fx, Choice.Mass, Why.OutOfReach); break; }
                if (went > 0 && since > (h.Front > t.SecondFrom * 1.5f ? 2 : 1) && h.Ready || h.Ready && h.Accord >= t.AccordForAttack && waiting == 0 || since > t.ReadyPatience * (1.4f + h.Boldness))
                {
                    var known = Known(h); if (went == 0 && h.Probes == 0 && known < 2.5f && h.Boldness < t.ProbeFrom + 0.35f) { h.Probes++; h.AbleThen = h.Fighters; Set(h, Plan.Probe, fx, Choice.Probe, Why.KnowTooLittle); NewGoal(h, GoalCell(h)); break; }
                    Strike(h, fx, went > 0 ? Why.OthersGo : h.Ready ? with > 0 ? Why.OthersAgree : Why.Ready : Why.Waited);
                }
                break;
            }
            case Plan.Probe:
                if (Others(h).Item3 > 0) { Strike(h, fx, Why.OthersGo); break; }
                if (since > 26 || h.AbleThen - h.Fighters > h.AbleThen * t.ProbeShare * 0.75f) { var bad = Known(h) > 4 && h.Front > 24; if (bad) { h.Cost[h.Target] += 0.9f; h.Accord = t.AccordLost; Set(h, Plan.Agree, fx, Choice.PullBack, Why.FoundGuns); } else Strike(h, fx, Why.FoundGap); } break;
            case Plan.Attack: Attacking(h, fx, since); break;
            case Plan.Back: { float dx = h.X - h.GoX, dz = h.Z - h.GoZ; if (dx * dx + dz * dz < 24 * 24 || since > 45) Set(h, Plan.Regroup, fx, Choice.Regroup, Why.Quiet); break; }
            case Plan.Regroup: if (h.Shelled >= t.ShelledMove && _tick - h.ShelledAt < 40) { h.Shelled = 0; Retreat(h, 35); fx.House(h.I, Choice.MoveMass, Why.Shelled, h.GoX, h.GoZ); Set(h, Plan.Back, null, 0, 0); } else if (since > t.Regroup * (1.3f - h.Boldness * 0.5f)) { h.Accord = MathF.Max(h.Accord, t.AccordLost); Set(h, Plan.Agree, fx, Choice.Propose, Why.OthersAgree); } break;
        }
        if (h.Goal >= 0 && (h.FieldGoal != h.Goal || _tick - h.FieldAt > (h.Plan == Plan.Attack ? 70 : 160))) FindWays(h, _finders[worker]);
        Ask(h, enemy);
    }

    private void Set(Household h, Plan plan, FxList? fx, Choice what, Why why) { h.Plan = plan; h.Since = _tick; h.Ready = false; fx?.House(h.I, what, why, h.X, h.Z, h.Target); }
    private void NewGoal(Household h, int cell) { h.Goal = cell; }
    private int GoalCell(Household h) { var l = _g.Lookout[h.Target]; return _g.CellAt(l.X, l.Z); }
    private float Known(Household h) { var k = 0f; foreach (var g in h.Gun) k += g; return k; }

    private void Muster(Household h)
    {
        float x = 0, z = 0; var walk = 0; h.Able = h.Fighters = h.Beadles = h.Inside = 0; h.ScoutsOut = 0; h.March = 9; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (!b.Able) continue; h.Able++; if (!b.Riding && (b.PartsLost & 15) == 0 && b.Hp > b.Full * 0.35f && !(_w is not null && (b.Kind == BierKind || _d.Kinds[b.Kind].Run < (_d.Bugs.March?.Least ?? 3.5f)))) h.March = MathF.Min(h.March, _d.Kinds[b.Kind].Run * b.Pace); if (_w is not null && b.Role == Role.Verger) h.March = MathF.Min(h.March, _d.Kinds[b.Kind].Run * b.Pace); /* v0.3.3 (v033-hill): a Verger's household walks at its pace, in its lee */ /* v0.3.1 (03 A.1): the Tunnel bug and the slowest kinds come on behind at their own pace and close up at the gathering point */ if (b.Role is Role.Porter or Role.Chrism) continue; /* v0.3.1 (contract): Medbugs aren't fighters (plan 06 A.2) */ h.Fighters++; if (Errand(i) is ErrandJoin or ErrandRegroup) { walk++; continue; } /* v0.2.1: a new Psybug walking to join is not with the nest yet: it doesn't drag the middle (v0.3.1, v031-regroup: nor a weak household's bugs running in, and they are not counted in the middle) */ if (b.Role == Role.Beadle) h.Beadles++; if (b.InTrench) h.Inside++; if (_task[i].Duty == Duty.Scout) { h.ScoutsOut++; continue; } if (b.Where == WhereIs.Room) { x += h.X; z += h.Z; continue; } /* v0.1.2 (rooms W4): residents in a Warren don't move the nest's middle */ x += b.X; z += b.Z; }
        var n = h.Fighters - h.ScoutsOut - walk; if (n > 0) { h.X = x / n; h.Z = z / n; } else if (h.Able > walk && _w is not null) CarriersMiddle(h); /* v0.3.1 (v031-regroup): only walkers left: the middle stays where it was */ /* v0.1.2 (defences W3; 3-hour run issue 3): no fighters left: where its carriers are, never frozen */ h.Front = 999; if (h.Target < 0) return; var l = _g.Lookout[h.Target]; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Role is Role.Porter or Role.Beadle) continue; var d = MathF.Sqrt((b.X - l.X) * (b.X - l.X) + (b.Z - l.Z) * (b.Z - l.Z)); if (d < h.Front) h.Front = d; }
    }

    /// <summary>What members see, if a Beadle or enough others are near to pass it on; what scouts bring back; and forgetting.</summary>
    private void Learn(Household h)
    {
        var t = _d.Bugs; for (var k = 0; k < h.Gun.Length; k++) { h.Gun[k] = MathF.Max(0, h.Gun[k] - t.GunFade * HouseDt); h.Cost[k] = MathF.Max(0, h.Cost[k] - t.CostFade * HouseDt); }
        for (var k = 0; k < h.Heat.Length; k++) h.Heat[k] *= 0.994f; UInt128 saw = 0, guns = 0; var step = Math.Max(1, h.Count / 40); var off = _tick / Every % step;
        for (var i = h.First + off; i < h.First + h.Count; i += step) { ref var b = ref _b[i]; if (!b.Able || _task[i].Duty == Duty.Scout) continue; var m = _g.Seen(b.X, b.Z); guns |= m & _firedLast; saw |= b.Saw; }
        // A scout's news counts only when it reaches a Beadle.
        for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.State != 2) continue; saw |= b.Saw; guns |= b.SawGun; }
        h.Empty &= ~(saw | guns); for (var k = 0; k < _g.Lookout.Length; k++) { var bit = UInt128.One << k; if ((guns & bit) != 0) h.Gun[k] = MathF.Min(1, h.Gun[k] + 0.25f); else if ((saw & bit) != 0) h.Gun[k] = MathF.Max(h.Gun[k], 0.45f); }
    }

    private int NearLookout(float x, float z, int from) { var best = 0; var bd = 1e9f; for (var k = from; k < _frontLookouts; k++) { float dx = _g.Lookout[k].X - x, dz = _g.Lookout[k].Z - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = k; } } return best; }

    private void SendScouts(Household h, FxList fx)
    {
        var sent = 0; for (var i = h.First + h.Count / 3; i < h.First + h.Count && sent < _d.Household.Scouts; i += 3)
        {
            ref var b = ref _b[i]; if (!b.Able || b.Role != Role.Swarm || b.Riding) continue; var k = Math.Clamp(h.Target + (sent - _d.Household.Scouts / 2) * 4, 0, _frontLookouts - 1); var l = _g.Lookout[k]; var bit = 1UL << k; var best = -1; var bs = 1e9f;
            for (var c = 0; c < _g.SeenBy.Length; c++) { var m = _g.CellMiddle(c); float dx = m.X - l.X, dz = m.Y - l.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < _d.Bugs.ScoutNear * 0.7f || d > _d.Bugs.ScoutNear * 1.6f || m.X > l.X || (_g.SeenBy[c] & bit) == 0) continue; var score = BitOperations.PopCount(_g.SeenBy[c]) * 1.2f + MathF.Abs(d - _d.Bugs.ScoutNear) * 0.3f + ((uint)c * 2654435761u >> 28); if (score < bs) { bs = score; best = c; } }
            if (best < 0) continue; var p = _g.CellMiddle(best); _task[i] = new Task { Duty = Duty.Scout, X = p.X, Z = p.Y, Node = -1, Other = k }; sent++; fx.Decide(i, false, Choice.Scout, Why.KnowTooLittle, p.X, p.Y, k);
        }
        h.ScoutsOut = sent;
    }

    /// <summary>Weighs every place along the line by what is known, what neighbours want, and what it cost before. True when enough agree to gather.</summary>
    private bool Agree(Household h, FxList fx)
    {
        var t = _d.Bugs; var best = -1; var bs = -1e9f; for (var k = 0; k < _frontLookouts; k++)
        {
            var l = _g.Lookout[k]; var guns = 0f; for (var j = Math.Max(0, k - 4); j <= Math.Min(_frontLookouts - 1, k + 4); j++) guns += h.Gun[j] / (1 + MathF.Abs(j - k) * 0.5f); float dx = l.X - h.X, dz = l.Z - h.Z; var score = -guns * 0.8f - h.Cost[k] * 1.6f - MathF.Abs(dz) / 32 - MathF.Abs(dx) / 120 + ((Dice.Mix(Seed ^ (ulong)(h.I * 64 + k)) & 255) / 255f) * 0.9f + MathF.Min(2, _dead[k]) * 0.35f;
            var want = 0; foreach (var o in _houses) { if (o == h || o.Say.Able == 0 || o.Say.Plan is Plan.Rest or Plan.Leave or Plan.Scout || !Hears(h, o)) continue; if (o.Say.Breach >= 0 && Math.Abs(o.Say.Breach - k) <= 1) score += 1.5f; if (o.Say.Goal >= 0 && Math.Abs(o.Say.Target - k) <= 1 && WantsTo(o.Say.Plan)) { want++; score += want <= t.Partners - 1 ? 0.5f * (0.4f + o.Say.Accord) : -0.9f; } }
            if (k == h.Target) score += 0.25f; if (score > bs) { bs = score; best = k; }
        }
        if (best != h.Target) { h.Target = best; h.Accord *= 0.8f; fx.House(h.I, Choice.Propose, h.Cost[best] > 0 ? Why.OthersAgree : Why.WeakPlace, _g.Lookout[best].X, _g.Lookout[best].Z, best); }
        var (with, _, _) = Others(h); h.Accord += t.AccordRise * HouseDt * (h.Beadles > 0 ? 1 + 0.2f * Math.Min(5, h.Beadles) : 0.25f) * (1 + 0.35f * Math.Min(with, t.Partners)) * (0.7f + h.Boldness * 0.6f); if (h.Accord < 0.5f) return false;
        // Those who share a place share it out: the first goes straight, the next two round the sides.
        var rank = 0; foreach (var o in _houses) if (o.I < h.I && o.Say.Able > 0 && o.Say.Target == h.Target && Hears(h, o) && o.Say.Plan is Plan.Agree or Plan.Mass) rank++; h.Flank = rank == 0 ? 0 : (rank & 1) == 1 ? h.Z < _g.Lookout[h.Target].Z ? -1 : 1 : h.Z < _g.Lookout[h.Target].Z ? 1 : -1; if (rank % 3 == 0) h.Flank = 0; return true;
    }

    /// <summary>How many are attacking a place already: more than a few only get in each other's way.</summary>
    private int Bound(int k) { var n = 0; foreach (var o in _houses) if (o.Say.Plan == Plan.Attack && Math.Abs(o.Say.Target - k) <= 1) n++; return n; }
    private static bool WantsTo(Plan p) => p is Plan.Agree or Plan.Mass or Plan.Probe or Plan.Attack;
    /// <summary>How much dead ground lies close before a lookout: folds invite them.</summary>
    private float[] DeadGround()
    {
        var d = new float[MostEyes]; for (var j = 0; j < _g.Lookout.Length; j++) { var l = _g.Lookout[j]; for (var c = 0; c < _g.SeenBy.Length; c++) { var m = _g.CellMiddle(c); float dx = m.X - l.X, dz = m.Y - l.Z; if (dx < -20 && dx > -95 && MathF.Abs(dz) < 24 && BitOperations.PopCount(_g.SeenBy[c]) < 3) d[j] += 0.05f; } } return d;
    }
    private readonly float[] _dead;
    private bool Hears(Household h, Household o) { float dx = h.X - o.Say.X, dz = h.Z - o.Say.Z, r = _d.Bugs.Signal * o.Say.Signal; return h.Beadles > 0 && o.Say.Beadles > 0 && dx * dx + dz * dz < r * r; }

    /// <summary>Neighbours within hearing: how many want the same place, how many anywhere are still gathering, and how many have just gone. So a whole front goes together without anyone ordering it.</summary>
    private (int, int, int) Others(Household h)
    {
        int with = 0, waiting = 0, went = 0; foreach (var o in _houses)
        {
            if (o == h || o.Say.Able == 0 || !Hears(h, o)) continue; var same = Math.Abs(o.Say.Target - h.Target) <= 2;
            if (o.Say.Plan == Plan.Attack) { if (same) with++; if (_tick - o.Say.Since is > 10 and < 240) went++; } else if (o.Say.Plan is Plan.Mass or Plan.Agree or Plan.Probe) { if (same) with++; if (!o.Say.Ready && Math.Abs(o.Say.Target - h.Target) <= 4) waiting++; }
        }
        return (with, waiting, went);
    }

    /// <summary>The nearest place out of sight of every gun it knows, big enough to gather in, not under fire.</summary>
    private void ChooseMass(Household h, bool closer = false)
    {
        var t = _d.Bugs; var l = _g.Lookout[h.Target]; var side = h.Flank * t.FlankOffset; float gx = l.X, gz = Math.Clamp(l.Z + side, -_g.Half + 30, _g.Half - 30); var best = _g.CellAt(h.X, h.Z); var bs = 1e9f; var c0 = _g.C;
        for (var cz = 1; cz < c0 - 1; cz++) for (var cx = 1; cx < c0 - 1; cx++)
        {
            var c = cz * c0 + cx; var m = _g.CellMiddle(c); float dx = m.X - gx, dz = m.Y - gz, d = MathF.Sqrt(dx * dx + dz * dz); if (dx > -20 || d < t.MassLeast || d > t.MassMost + 70 || _g.Rough[c] == 255) continue;
            float seen = 0; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) seen += Exposed(h, c + oz * c0 + ox) + 0.04f * BitOperations.PopCount(_g.SeenBy[c + oz * c0 + ox]); var score = seen * (closer ? 7 : 14) + d * (closer ? 1.3f : 0.5f) + MathF.Max(0, d - t.MassMost) * 2 + h.Heat[HeatAt(m.X, m.Y)] * 40 + MathF.Max(0, MathF.Sqrt((m.X - h.GoX) * (m.X - h.GoX) + (m.Y - h.GoZ) * (m.Y - h.GoZ)) - 5) * 0.6f;
            score += Crowd(h, m); if (score < bs) { bs = score; best = c; }
        }
        var p = _g.CellMiddle(best); h.MassX = h.GoX = p.X; h.MassZ = h.GoZ = p.Y; NewGoal(h, best);
    }

    /// <summary>How far a place belongs to others already, whatever they do there. A household lies about 40 m wide and 16 deep.</summary>
    private float Crowd(Household h, Vector2 m)
    {
        var c = 0f; foreach (var o in _houses) { if (o == h || o.Say.Able == 0 || o.Say.Plan is Plan.Attack or Plan.Probe or Plan.Leave) continue; float dx = MathF.Abs(o.Say.GoX - m.X) / 24, dz = MathF.Abs(o.Say.GoZ - m.Y) / 42; if (dx < 1 && dz < 1) c += 70 * (1 - dx) * (1 - dz) + 12; } return c;
    }

    private float Exposed(Household h, int c) => Exposed(h, _g.SeenBy[c]);
    private static float Exposed(Household h, UInt128 m) { var e = 0f; while (m != 0) { var k = First(m); m &= m - 1; e += h.Gun[k]; } return e; }

    private void Strike(Household h, FxList fx, Why why)
    {
        h.AbleThen = h.Fighters; h.MovedUp = h.Driven = false; h.Attacks++; h.Reached = 0; h.Breach = -1; if (h.Flank != 0) { var z = _g.Lookout[h.Target].Z + h.Flank * _d.Bugs.FlankOffset * 0.6f; h.Target = NearLookout(_g.Lookout[h.Target].X, z, 0); }
        else { var rank = 0; foreach (var o in _houses) if (o != h && o.Say.Able > 0 && Math.Abs(o.Say.Target - h.Target) <= 1 && (o.Say.Plan == Plan.Attack || o.Say.Plan == Plan.Mass && o.I < h.I)) rank++; if (rank > 0) h.Target = Math.Clamp(h.Target + ((rank & 1) == 0 ? -1 : 1) * (rank + 1) / 2 * 2, 0, _frontLookouts - 1); }
        Set(h, Plan.Attack, fx, h.Flank == 0 ? Choice.Attack : Choice.Flank, why); NewGoal(h, GoalCell(h)); for (var i = h.First; i < h.First + h.Count; i++) _b[i].Rushed = false;
    }

    private void Attacking(Household h, FxList fx, float since)
    {
        var t = _d.Bugs; var lost = 1 - h.Fighters / (float)Math.Max(1, h.AbleThen); if (h.Inside >= 5 || h.Front < 5) { h.Breach = h.Target; h.Reached = _tick; } else if (_tick - h.Reached > 160) h.Breach = -1; var holding = h.Reached > 0 && _tick - h.Reached < 100; var nerve = h.Nerve + (holding ? 0.34f : h.Front < t.NoReturn ? 0.25f : 0) + (h.Beadles == 0 ? -0.12f : 0) + 0.05f * Math.Min(3, Others(h).Item1);
        if (lost > nerve || since > 100 && !holding && h.Front > 30) { h.Cost[h.Target] += holding ? 0.5f : 1.2f; h.Accord = t.AccordLost; Retreat(h, 0); Set(h, Plan.Back, fx, Choice.PullBack, lost > nerve ? Why.CostTooMuch : Why.Waited); return; }
        // Neighbours who broke in call others to the place; those still on their way turn to it.
        if (h.Breach < 0 && h.Front > 40) foreach (var o in _houses) if (o != h && o.Say.Breach >= 0 && o.Say.Breach != h.Target && (h.Empty & UInt128.One << o.Say.Breach) == 0 && Hears(h, o) && Bound(o.Say.Breach) < t.Partners) { var l = _g.Lookout[o.Say.Breach]; if ((l.X - h.X) * (l.X - h.X) + (l.Z - h.Z) * (l.Z - h.Z) < t.BreachCall * t.BreachCall) { h.Target = o.Say.Breach; NewGoal(h, GoalCell(h)); fx.House(h.I, Choice.Exploit, Why.Breach, l.X, l.Z, h.Target); break; } }
        if (!holding || h.Front > 12 || _tick - h.Turned < 120) return; { var l = _g.Lookout[h.Target]; if (Closest(l.X, l.Z, 16, Side.Humans, true) >= 0) return; }
        // Nobody left here: on to the next place where they know of somebody, then to what lies behind the line, until there is nobody left to look for.
        h.Empty |= UInt128.One << h.Target; h.Gun[h.Target] = 0; h.Turned = _tick; var best = -1; var bs = 1e9f; for (var k = 0; k < _g.Lookout.Length; k++)
        {
            if (k == h.Target || (h.Empty & UInt128.One << k) != 0 || h.Gun[k] < 0.2f && k < _frontLookouts && Math.Abs(k - h.Target) > 3) continue; var l = _g.Lookout[k]; float dx = l.X - h.X, dz = l.Z - h.Z, d = MathF.Sqrt(dx * dx + dz * dz) - h.Gun[k] * 35 + h.Cost[k] * 20 + Bound(k) * 14; if (d < bs) { bs = d; best = k; }
        }
        if (best >= 0) { h.Since = _tick; h.Target = best; NewGoal(h, GoalCell(h)); fx.House(h.I, Choice.Exploit, Why.NobodyHere, _g.Lookout[best].X, _g.Lookout[best].Z, best); return; }
        Set(h, Plan.Leave, fx, Choice.Leave, Why.BattleOver); h.GoX = h.HomeX; h.GoZ = h.HomeZ; NewGoal(h, _g.CellAt(h.HomeX, h.HomeZ));
    }

    private void Retreat(Household h, float further)
    {
        if (_w is not null) { RetreatWar(h); return; } var best = _g.CellAt(h.HomeX, h.HomeZ); var bs = 1e9f; for (var c = 0; c < _g.SeenBy.Length; c += 1) { var m = _g.CellMiddle(c); float dx = m.X - h.X, dz = m.Y - h.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (m.X > FrontOf(m.Y) - 95 - further || _g.Rough[c] > 60 || MathF.Abs(m.X) > _g.Half - 10) continue; var score = d + Exposed(h, c) * 30 + BitOperations.PopCount(_g.SeenBy[c]) * 2 + h.Heat[HeatAt(m.X, m.Y)] * 40 + Crowd(h, m); if (score < bs) { bs = score; best = c; } }
        var p = _g.CellMiddle(best); h.GoX = p.X; h.GoZ = p.Y; NewGoal(h, best);
    }
    private float FrontOf(float z) => _g.Lookout[NearLookout(_g.Lookout[0].X, z, 0)].X;

    /// <summary>The cheapest way from everywhere to the goal, where "dear" is steep, seen by guns it knows of, or where its own have died.</summary>
    private void FindWays(Household h, Finder f)
    {
        h.FieldAt = _tick; h.FieldGoal = h.Goal; var t = _d.Bugs; var c0 = _g.C; var n = c0 * c0; var expo = h.Plan is Plan.Attack ? t.ExposedCost : t.ExposedCost * 5f;
        for (var c = 0; c < n; c++) { if (_g.Rough[c] == 255) { f.Cost[c] = 255 * 4; continue; } var m = _g.CellMiddle(c); f.Cost[c] = 10 + _g.Rough[c] / 3 + (int)(MathF.Min(4, Exposed(h, c)) * 5 * expo) + (int)(h.Heat[HeatAt(m.X, m.Y)] * 12 * t.HeatCost); }
        var d = h.Field; Array.Fill(d, int.MaxValue / 2); Array.Fill(f.Head, -1); var used = 0; void Put(int c, int v) { if (used == f.EntryCell.Length) return; f.EntryCell[used] = c; f.EntryNext[used] = f.Head[v & (Finder.Ring - 1)]; f.Head[v & (Finder.Ring - 1)] = used++; }
        d[h.Goal] = 0; Put(h.Goal, 0); var empty = 0; for (var v = 0; empty < Finder.Ring; v++)
        {
            var e = f.Head[v & (Finder.Ring - 1)]; if (e < 0) { empty++; continue; } empty = 0; f.Head[v & (Finder.Ring - 1)] = -1;
            for (; e >= 0; e = f.EntryNext[e])
            {
                var c = f.EntryCell[e]; if (d[c] != v) continue; int cx = c % c0, cz = c / c0; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((ox | oz) == 0 || (uint)(cx + ox) >= c0 || (uint)(cz + oz) >= c0) continue; var o = c + oz * c0 + ox; var w = v + (ox != 0 && oz != 0 ? f.Cost[o] * 14 / 10 : f.Cost[o]); if (w < d[o]) { d[o] = w; Put(o, w); } }
            }
        }
    }

    /// <summary>Tells every member what is wanted of it now.</summary>
    private void Ask(Household h, Vector3 enemy)
    {
        var t = _d.Bugs; enemy = h.Player && h.Plan == Plan.Attack ? new Vector3(h.GoX, 0, h.GoZ) : _w is not null ? Facing(h) : h.Target >= 0 ? _g.Lookout[h.Target] : enemy; float ex = enemy.X - h.X, ez = enemy.Z - h.Z, el = MathF.Max(1, MathF.Sqrt(ex * ex + ez * ez)); ex /= el; ez /= el; float fl = MathF.Max(1, MathF.Sqrt((enemy.X - h.GoX) * (enemy.X - h.GoX) + (enemy.Z - h.GoZ) * (enemy.Z - h.GoZ))), fx = (enemy.X - h.GoX) / fl, fz = (enemy.Z - h.GoZ) / fl; var shield = h.First - 1; var row = 0; var probes = (int)(h.Fighters * t.ProbeShare); var swarm = 0;
        var legs = _w is not null && h.Plan == Plan.Attack && h.Leg != 0 && !h.Forced; float lx = 0, lz = 0, legX = h.Leg == 3 ? h.ViaX : h.RallyX, legZ = h.Leg == 3 ? h.ViaZ : h.RallyZ; if (legs) { lx = h.GoX - legX; lz = h.GoZ - legZ; var ll = MathF.Max(1, MathF.Sqrt(lx * lx + lz * lz)); lx /= ll; lz /= ll; }
        var front = _w is not null && h.Plan == Plan.Attack; var single = front && !(_hive.Now is { } at && at.Nests.Count >= 2 && at.Nests.Contains(h.I));
        for (var i = h.First; i < h.First + h.Count; i++)
        {
            ref var b = ref _b[i]; if (!b.Able) continue; ref var k = ref _task[i]; if (_w is not null && Employs(h, i, ref b, ref k)) continue;
            if (b.Role == Role.Porter || h.Plan is Plan.Leave or Plan.Regroup && b.Role == Role.Swarm && b.Slot % (h.Plan == Plan.Leave ? 2 : 5) == 0) { Burial(h, i, ref b, ref k); continue; } if (k.Duty == Duty.Scout && (h.Plan == Plan.Scout || b.State != 0)) continue;
            if (legs && b.Role is not (Role.Porter or Role.Chrism)) { k.Node = -1; k.Other = -1; k.Duty = h.Leg == 1 ? Duty.Back : Duty.Mass; k.X = legX + lx * b.Ahead - lz * b.Aside; k.Z = legZ + lz * b.Ahead + lx * b.Aside; continue; } // v0.3.1 (03 B.4): falling back to gather, and coming round from a new side
            float ax = fx * b.Ahead - fz * b.Aside, az = fz * b.Ahead + fx * b.Aside; k.Node = -1; k.Other = -1;
            switch (h.Plan)
            {
                case Plan.Rest or Plan.Scout or Plan.Agree or Plan.Regroup: { var still = h.Plan is Plan.Regroup or Plan.Agree && h.Attacks > 0 || h.Goal >= 0; k.Duty = Duty.Rest; k.X = (still ? h.GoX : h.HomeX) + ax; k.Z = (still ? h.GoZ : h.HomeZ) + az; break; }
                case Plan.Mass: k.Duty = Duty.Mass; k.X = h.MassX + ax; k.Z = h.MassZ + az; break;
                case Plan.Back: k.Duty = Duty.Back; k.X = h.GoX + ax; k.Z = h.GoZ + az; break;
                case Plan.Leave: k.Duty = Duty.Leave; k.X = h.HomeX; k.Z = h.HomeZ; break;
                default:
                    k.X = enemy.X; k.Z = enemy.Z; k.Duty = Duty.Attack; if (h.Plan == Plan.Probe) { if (b.Role == Role.Swarm && swarm < probes || b.Role == Role.Shield && b.Slot % 5 == 0) swarm++; else { k.Duty = Duty.Mass; k.X = h.MassX + ax; k.Z = h.MassZ + az; break; } }
                    if (b.Role == Role.Beadle) { var m = 24 + b.Slot % 3 * 9; k.Duty = Duty.Mass; k.X = h.X - ex * m - ez * (b.Slot % 3 - 1) * 16; k.Z = h.Z - ez * m + ex * (b.Slot % 3 - 1) * 16; break; }
                    if (b.Role != Role.Swarm) break; // Each Shoveller gets its share of Hurriers; the rest go from hole to hole by themselves.
                    if (k.Duty == Duty.Attack && !b.Rushed && b.Slot % 8 != 7) { for (var tries = 0; tries < h.Count && row >= 0; tries++) { if (shield >= h.First && shield < h.First + h.Count && _b[shield].Able && _b[shield].Role is Role.Shield or Role.Bier or Role.Verger && row < _d.Kinds[_b[shield].Kind].Shield) break; shield++; row = 0; if (shield >= h.First + h.Count || _b[shield].Role is not (Role.Bier or Role.Shield or Role.Verger)) { row = -1; break; } /* v0.3.3 (v033-hill): in a Verger's lee */ } if (row >= 0) { k.Other = shield; k.Node = row++; } }
                    break;
            }
            if (front && k.Duty == Duty.Attack && k.Other < 0 && b.Role is not (Role.Beadle or Role.Porter or Role.Chrism)) Front(h, in b, ref k, enemy.X, enemy.Z, single); // v0.3.1 (03 A.5, B.5): a ragged front, and a lone household's two horns
        }
    }

    /// <summary>v0.3.1 (03 A.5, B.5): where an attacker heads in the last stretch: not the one aim point but its own place on a front set across the way they came (CameBy), bugs.front.wide
    /// metres a bug by its slot, closing in to the aim over the last front.close metres. A household attacking alone (not one of several closing together, never in a charge) splits into
    /// two horns by slot, even and odd, flank.horns metres either side of the line, over the last front.hornStretch metres, and closes round the aim. One offset per slot; nothing per tick.</summary>
    private void Front(Household h, in Body b, ref Task k, float ex, float ez, bool single)
    {
        var f = _d.Bugs.Front ?? NoFront; float ax = MathF.Sin(h.CameBy), az = MathF.Cos(h.CameBy), px = az, pz = -ax; var along = (b.X - ex) * ax + (b.Z - ez) * az;
        var slot = ((b.Slot + 0.5f) - h.Count * 0.5f) * f.Wide; float off, ahead = 0;
        // In the horns each bug heads for a point front.close metres further in on its own horn, not the horn's end at the aim: near enough that it walks there itself, off the way map to the aim.
        if (single && !h.Forced && along > f.Close && along < f.HornStretch) { off = ((b.Slot & 1) == 0 ? 1 : -1) * _d.Flank.Horns + slot * f.HornSpread; ahead = along - f.Close; }
        else off = slot * Math.Clamp(along / MathF.Max(1, f.Close), 0, 1);
        k.X = ex + ax * ahead + px * off; k.Z = ez + az * ahead + pz * off;
    }

    /// <summary>v0.3.1 (03 B.4): once a second (on its think, any thread: writes only the household): the will. Losses each second take bugs.will.perLoss × the share lost; out of sight
    /// it comes back by will.back a second (more with a Psybug, will.psybug). The band is the will less will.danger × the danger at its middle, plus will.prize × what it came for.
    /// Press; Hold (bugs hold in cover, up to will.holdMost); Fall back (150 m back by the way out of danger, gather will.rally s, come again from will.turn degrees round); Go home
    /// (the Hive takes it out of the attack). A person's nest presses, holds and falls back inside the order but never goes home by itself (the owner, 03 Q4); a soak wave only holds;
    /// a charge (06) and a wild nest ignore it. A fresh order begins it again.</summary>
    private void WillStep(Household h)
    {
        var w = _d.Bugs.Will ?? NoWill; var bands = w.Bands is { Length: >= 3 } bb ? bb : [0.6f, 0.35f, 0.15f];
        if (h.Since != h.WillFor) { h.WillFor = h.Since; h.Tries = 0; h.Leg = 0; h.HoldSpent = false; h.Band = (byte)WillBand.Press; h.HoldSince = _tick; if (h.Plan == Plan.Attack) h.CameBy = MathF.Atan2(h.X - h.GoX, h.Z - h.GoZ); }
        LegStep(h, w); var sec = _tick / ISimView.TicksPerSecond; if (sec == h.WillSec) return; var steps = Math.Clamp(sec - h.WillSec, 1, 19); h.WillSec = sec; RollLost(h, sec);
        var ring = h.Lost20; var lost20 = 0; foreach (var n in ring) lost20 += n; var had = MathF.Max(1, h.Fighters + lost20); for (var j = sec - steps; j < sec; j++) h.Will -= w.PerLoss * ring[((j % ring.Length) + ring.Length) % ring.Length] / had;
        if (Exposed(h, _g.Seen(h.X, h.Z)) < 0.1f) h.Will += (w.Back + (h.Beadles > 0 ? w.Psybug : 0)) * steps; h.Will = Math.Clamp(h.Will, 0, 1);
        var eff = h.Will - w.Danger * DangerAt(h, h.X, h.Z) + w.Prize * AttackWorth(h); var band = eff > bands[0] ? WillBand.Press : eff > bands[1] ? WillBand.Hold : eff > bands[2] ? WillBand.FallBack : WillBand.GoHome;
        var person = HiveMinded || SwarmLeaves(h); var inAttack = !person && _hive.Now is { } a && a.Nests.Contains(h.I) && (uint)h.I < (uint)_hive.Doing.Length && _hive.Doing[h.I] == HiveMind.Attacking;
        if (h.Forced || h.Plan != Plan.Attack || !h.Awake || Wild(h)) band = WillBand.Press;
        else if (Soaking(h)) { if (band > WillBand.Hold) band = WillBand.Hold; }
        else if (person) { if (band == WillBand.GoHome) band = WillBand.FallBack; if (band == WillBand.FallBack && h.Tries >= w.Tries) band = WillBand.Hold; }
        else if (!inAttack) { if (band > WillBand.Hold) band = WillBand.Hold; }
        else if (band == WillBand.FallBack && h.Tries >= w.Tries) band = WillBand.GoHome;
        if (band == WillBand.Press) h.HoldSpent = false; else if (band == WillBand.Hold) { if (h.Band != (byte)WillBand.Hold) h.HoldSince = _tick; else if (!h.HoldSpent && (_tick - h.HoldSince) * Dt > w.HoldMost) h.HoldSpent = true; }
        if (band == WillBand.FallBack && h.Leg == 0) { h.Tries++; (h.RallyX, h.RallyZ) = RallySpot(h); h.Leg = 1; h.LegAt = _tick; }
        h.Band = (byte)band;
    }

    /// <summary>v0.3.1 (03 B.4): a household newly raised (in a place another had before): a whole will, no losses, no fall back. One thread.</summary>
    private static void NewWill(Household h) { h.Will = 1; h.Band = (byte)WillBand.Press; h.Tries = 0; h.Leg = 0; h.HoldSpent = false; h.WillFor = -1; Array.Clear(h.Lost20); }

    /// <summary>v0.3.1 (03 B.4): the legs of a fall back, on the household's think: to within will.rallyNear m of the rally point (or will.rallyWait s), gathering there will.rally s, then round to a
    /// point will.turn degrees from the way it came (the side the Hive remembers less death on), will.roundLeast..roundMost m out from the aim, and in again once within will.viaNear m of it
    /// (or after will.viaWait s). A new order, a charge or the end of the attack ends it.</summary>
    private void LegStep(Household h, BattleData.WillData w)
    {
        if (h.Leg == 0) return; if (h.Plan != Plan.Attack || h.Forced || Wild(h)) { h.Leg = 0; return; } var since = (_tick - h.LegAt) * Dt;
        if (h.Leg == 1) { if ((h.X - h.RallyX) * (h.X - h.RallyX) + (h.Z - h.RallyZ) * (h.Z - h.RallyZ) < w.RallyNear * w.RallyNear || since > w.RallyWait) { h.Leg = 2; h.LegAt = _tick; } return; }
        if (h.Leg == 2)
        {
            if (since < w.Rally) return; var turn = MathF.Max(w.Turn, 1) * (MathF.PI / 180); float r = Math.Clamp(MathF.Sqrt((h.GoX - h.RallyX) * (h.GoX - h.RallyX) + (h.GoZ - h.RallyZ) * (h.GoZ - h.RallyZ)), w.RoundLeast, MathF.Max(w.RoundLeast, w.RoundMost));
            float Cost(float a) { var c = 0f; for (var n = 1; n <= 4; n++) c += FarDanger(h.GoX + MathF.Sin(a) * r * n / 4, h.GoZ + MathF.Cos(a) * r * n / 4); return c; }
            var bearing = Cost(h.CameBy + turn) <= Cost(h.CameBy - turn) ? h.CameBy + turn : h.CameBy - turn; var edge = _g.Half - 30;
            h.ViaX = Math.Clamp(h.GoX + MathF.Sin(bearing) * r, -edge, edge); h.ViaZ = Math.Clamp(h.GoZ + MathF.Cos(bearing) * r, -edge, edge); h.CameBy = bearing; h.Leg = 3; h.LegAt = _tick; return;
        }
        if ((h.X - h.ViaX) * (h.X - h.ViaX) + (h.Z - h.ViaZ) * (h.Z - h.ViaZ) < w.ViaNear * w.ViaNear || since > w.ViaWait) h.Leg = 0;
    }

    /// <summary>v0.3.1 (03 B.4): what the household came for (the Hive's worth of the attack's target, as it planned it); 1 for anything else.</summary>
    private float AttackWorth(Household h)
    {
        if (_hive.Now is not { } a || !a.Nests.Contains(h.I) || a.Target < 0) return 1; foreach (var k in _hive.Mind.Buildings) if (k.Number == a.Target) return WorthOf(k, 0); return 1;
    }

    /// <summary>How many dead lie where bearers could fetch them now.</summary>
    private void CountDead(Household h) { if (h.Plan != Plan.Leave || (_tick + h.I) % 60 != 0) return; h.Fetch = 0; for (var i = h.First; i < h.First + h.Count; i++) { ref var b = ref _b[i]; if (b.Act == Act.Dead && !b.Gone && b.Carrier < 0 && b.Kind != BierKind && b.Kind != VergerKind /* v0.3.3 (v033-hill) */ && QuietAt(b.X, b.Z)) h.Fetch++; } }

    /// <summary>Fetching their dead, when nothing has been fired for a while from any place that sees the body.</summary>
    private void Burial(Household h, int i, ref Body b, ref Task k)
    {
        if (b.Carries >= 0) { k.Duty = Duty.Leave; k.X = h.HomeX; k.Z = h.HomeZ; k.Other = -1; return; } if (k.Duty == Duty.Carry && k.Other >= 0) { ref var v = ref _b[k.Other]; if (v.Act == Act.Dead && !v.Gone && v.Carrier < 0 && QuietAt(v.X, v.Z) && (_w is null || MayCarry(k.Other))) return; } // in a war: never during a fight, ours only once marked (BattleSim.War.HiveLearn.cs)
        k.Other = -1; var best = -1; var bd = 1e9f; if (h.Plan is not (Plan.Attack or Plan.Probe)) for (var v = h.First; v < h.First + h.Count; v++) { ref var w = ref _b[v]; if (w.Act != Act.Dead || w.Gone || w.Carrier >= 0 || w.Kind is BierKind || w.Kind == VergerKind /* v0.3.3 (v033-hill) */) continue; if (v % 7 != b.Slot % 7 && b.Role == Role.Porter && h.Count - h.Able > 20) continue; var d = (w.X - b.X) * (w.X - b.X) + (w.Z - b.Z) * (w.Z - b.Z); if (d >= bd || !QuietAt(w.X, w.Z) || _w is not null && !MayCarry(v)) continue; var taken = false; for (var o = h.First; o < h.First + h.Count; o++) if (o != i && _task[o].Duty == Duty.Carry && _task[o].Other == v && _b[o].Able) { taken = true; break; } if (taken) continue; bd = d; best = v; }
        // Their custom: every body, anyone's. When their own are home they come for ours.
        if (best < 0 && h.Plan == Plan.Leave) for (var v = b.Slot % 3; v < FirstBug; v += 3) { ref var w = ref _b[v]; if (v / 3 % Math.Max(1, _houseUsed) != h.I || w.Act != Act.Dead || w.Gone || w.Carrier >= 0 || !QuietAt(w.X, w.Z)) continue; var d = (w.X - b.X) * (w.X - b.X) + (w.Z - b.Z) * (w.Z - b.Z); if (d >= bd || _w is not null && !MayCarry(v)) continue; var taken = false; for (var o = h.First; o < h.First + h.Count; o++) if (o != i && _task[o].Duty == Duty.Carry && _task[o].Other == v && _b[o].Able) { taken = true; break; } if (taken) continue; bd = d; best = v; }
        if (best >= 0) { k.Duty = Duty.Carry; k.Other = best; k.X = _b[best].X; k.Z = _b[best].Z; return; }
        if (h.Plan == Plan.Leave || b.Role != Role.Porter && h.Plan != Plan.Regroup) { k.Duty = Duty.Leave; k.X = h.HomeX; k.Z = h.HomeZ; return; } k.Duty = Duty.Rest; var a = b.Slot * 2.4f; k.X = h.GoX - 12 + 5 * MathF.Cos(a); k.Z = h.GoZ + 7 * MathF.Sin(a);
    }

    private bool QuietAt(float x, float z) { var m = _g.Seen(x, z); var since = _tick - (int)(_d.Bugs.CarryQuiet * ISimView.TicksPerSecond); while (m != 0) { var k = First(m); m &= m - 1; if (_fired[k] > since) return false; } return true; }
}
