using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// v0.3.2 (track v032-guns; plan E:/Dirtside-data/v032-prep/plan-v032-guns.md, docs/design/ARTILLERY.md 2). G04: the Hold line and the Walk (creeping barrage) for the gun pits'
// batteries, the Sower's and the howitzer tank's Hold; G21: the Ox's three shell kinds (piercing, blast, smoke) and the piercing slug landing.
// Hold: the guns are laid on a drawn block and wait. A trip line lies further out (the fastest bug kind seen this war covers it in the shells' flight, the report and the crew's
// making ready, plus a margin); when a bug one of ours sees crosses it (or stands in the band between it and the block) the guns fire hold.quick salvos, then one every hold.every
// seconds while bugs go on crossing, and after hold.quiet seconds with none they are laid and waiting again. No shell is spent while laid. A Field or a Walk given to a holding
// battery runs over it; when it is over the guns go back onto the Hold. Walk: a line of shells along a drawn front, walk.shells salvos a step, stepping walk.step metres away from
// the guns every walk.seconds, at most walk.most steps (the reach ends it sooner). Ours inside the next salvo's edge: the crews wait, unless the order was given with the one-second
// hold (Force). Nothing here is made per tick: no lists, no closures; words are constants.
public sealed partial class BattleSim
{
    private const string HoldingLine = "Holding a line", WalkingFire = "Walking fire", OursInsideWord = "Ours inside", GunPitsOnly = "Gun pits only", NoWalkSteps = "Too far";
    private static readonly BattleData.OxPierceData OxPierce0 = new(); private static readonly BattleData.OxSmokeData OxSmoke0 = new();

    // ================================================================================================================================================================
    // The order hook (contract, BattleSim.V032.cs): FireHold, FireWalk and Shell come here from GiveWar.

    partial void GunsOrder(in Told o)
    {
        if (o.Group >= Infantry && o.Group < Infantry + _batteries.Length) { if (o.Kind is OrderKind.FireHold or OrderKind.FireWalk) GiveGuns(_batteries[o.Group - Infantry], o); return; } // a battery (Fires.cs)
        if ((uint)o.Group >= (uint)Infantry) return; var q = _squads[o.Group]; // bug groups and anything else: ignored
        switch (o.Kind)
        {
            case OrderKind.FireHold when q.Trade == Trade.Armed: SowerOrder(q, o); return; // the Sower: one whole salvo laid on a spot or a line (Armed.cs)
            case OrderKind.FireHold when q.Trade == Trade.GunTank: GunTankOrder(q, o); return; // the howitzer tank (GunTank.cs)
            case OrderKind.Shell when q.Trade == Trade.Tank: OxOrder(q, o); return; // the Ox's shell kind (Tank.cs)
        }
    }

    // ================================================================================================================================================================
    // The batteries' Hold (Battery.Mode 1). Called from GiveGuns and Batteries (BattleSim.Fires.cs).

    /// <summary>FireHold to a battery: lay its guns on the block and wait. What -1: the Hold is lifted and the guns go back to their own fire (the ship's computer player's way out, contract
    /// decision 4: Cease can't reach a battery through its seat).</summary>
    private void HoldOrder(Battery y, in Told o)
    {
        if (o.What == -1) { LiftHold(y); if (!y.Firing) GiveGuns(y, o with { Kind = OrderKind.Auto }); return; }
        var plan = Lay(y, o, y.Next); if (!plan.Can) return; if (!y.Player) Take(y); y.Kept = false; // v0.3.9 (v039-upkeep)
        y.HoldPlan = plan; y.Next.AsSpan(0, plan.Guns).CopyTo(y.HoldStake); TripLine(y, plan, out y.TripA, out y.TripB, out y.TripDepth); y.HasHold = true; y.HoldAccepted = o.Force;
        if (y.Mode == 1 || !y.Firing) { y.TripAt = -100000; EnterHold(y); } // a Field or a Walk under way goes on, its step times (TripAt) kept; the Hold waits under it
        Log(_b[_tubes[y.First].First].Id, false, Side.Humans, Choice.Hold, Why.Ordered, plan.Mid.X, plan.Mid.Y, plan.Guns);
    }

    /// <summary>The Hold is lifted: a laid or tripped Hold stops; a Field or Walk under way finishes.</summary>
    private static void LiftHold(Battery y) { y.HasHold = false; if (y.Mode == 1) { y.Mode = 0; y.Firing = false; } y.Waiting = false; }

    /// <summary>The guns go onto their Hold, laid and waiting: its block and stakes back in place, no shell in hand.</summary>
    private static void EnterHold(Battery y)
    {
        y.Mode = 1; y.Firing = false; y.Plan = y.HoldPlan; y.HoldStake.AsSpan(0, Math.Clamp(y.HoldPlan.Guns, 0, y.Stake.Length)).CopyTo(y.Stake); y.Smoke = false; y.Waiting = false; y.Salvo = y.Salvos = 0; y.Shot = false; Array.Clear(y.Fired);
    }

    /// <summary>A Field, a Walk or a tripped Hold is over (its last shells have landed): a Hold laid before comes back; else a plain Field battery as before.</summary>
    private static void FireEnded(Battery y) { if (y.HasHold) EnterHold(y); else { y.Mode = 0; y.Waiting = false; } }

    /// <summary>Where the crewed, set-up guns of a battery stand on average (not the one in the player's hands); any gun of it if none is crewed; else the fallback.</summary>
    private Vector2 GunsMid(Battery y, Vector2 fallback)
    {
        Vector2 sum = default, all = default; var n = 0; var m = 0;
        for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (t.Missing) continue; all += new Vector2(t.X, t.Z); m++; if (Crewed(t, out _) < 2 || GunPacked(i) || SteeredTube(i)) continue; sum += new Vector2(t.X, t.Z); n++; }
        return n > 0 ? sum / n : m > 0 ? all / m : fallback;
    }

    /// <summary>The fastest bug's run (m/s) among the kinds our side has seen this war (Records.cs KindSeen); none seen yet: the Blade bug's own (bodies.json bug_hurrier).</summary>
    private float FastestSeen()
    {
        var best = 0f; var kinds = _d.Kinds; for (var k = 0; k < kinds.Length && k < 64; k++) if (kinds[k].Side == "bugs" && KindSeen(k)) best = MathF.Max(best, kinds[k].Run);
        if (best <= 0 && (uint)Hurrier < (uint)kinds.Length) best = kinds[Hurrier].Run; return MathF.Max(0.5f, best);
    }

    /// <summary>A battery's trip line for a block: past the block's far edge (away from the guns) by what the fastest bug covers in the flight there, the report (hold.report) and the
    /// crew's making ready (gunCrew.ready), plus hold.margin; as long as the block is wide plus hold.side each side. Depth: the band from the line back to the block's near edge.
    /// A to B is laid so that (B - A) turned right is the way out (<see cref="OutOf"/>).</summary>
    private void TripLine(Battery y, in FirePlan p, out Vector2 a, out Vector2 b, out float depth)
    {
        var h = _d.Hold; var d = KindOf(y); var guns = GunsMid(y, p.Mid); var along = p.Along.LengthSquared() > 1e-6f ? Vector2.Normalize(p.Along) : new Vector2(1, 0); var out_ = new Vector2(-along.Y, along.X);
        if (Vector2.Dot(out_, p.Mid - guns) < 0) out_ = -out_; var deep = MathF.Max(p.Deep, p.Click ? MathF.Min(p.Wide, p.Deep) : 0); var far = p.Mid + out_ * (deep / 2);
        var flight = d.Arc * MathF.Sqrt(Vector2.Distance(guns, far)); var dist = FastestSeen() * (flight + MathF.Max(0, h.Report) + MathF.Max(0, _d.GunCrew.Ready)) + MathF.Max(0, h.Margin);
        TripAt(far, out_, dist, p.Wide / 2 + MathF.Max(0, h.Side), out a, out b); depth = dist + deep;
    }

    /// <summary>A trip line dist metres out from a far edge, half metres each side of it; A to B laid so that (B - A) turned right is the way out.</summary>
    private static void TripAt(Vector2 far, Vector2 out_, float dist, float half, out Vector2 a, out Vector2 b)
    {
        var c = far + out_ * dist; var side = new Vector2(-out_.Y, out_.X); a = c - side * half; b = c + side * half;
    }

    /// <summary>The way out of a trip line laid from A to B (unit): (B - A) turned right.</summary>
    internal static Vector2 OutOf(Vector2 a, Vector2 b) { var ab = b - a; var l = ab.Length(); return l < 1e-4f ? new Vector2(0, 1) : new Vector2(ab.Y, -ab.X) / l; }

    /// <summary>Whether a bug one of ours sees stands on the trip line or in the band behind it (from A, B back towards the guns by depth). The hash cells over the band are walked;
    /// it stops at the first. Shared by the pits, the Sower and the howitzer tank. One thread; nothing made.</summary>
    private bool HoldCrossed(Vector2 a, Vector2 b, float depth)
    {
        var ab = b - a; var len = ab.Length(); if (len < 0.5f || !(depth > 0) || !float.IsFinite(len + depth)) return false; var along = ab / len; var back = -OutOf(a, b);
        Vector2 c = b + back * depth, e = a + back * depth; float minX = MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, e.X)), maxX = MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, e.X)), minZ = MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, e.Y)), maxZ = MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, e.Y));
        var half = _g.Half; minX = MathF.Max(minX, -half); maxX = MathF.Min(maxX, half - 0.01f); minZ = MathF.Max(minZ, -half); maxZ = MathF.Min(maxZ, half - 0.01f); if (minX > maxX || minZ > maxZ) return false;
        var m = HashSide - 1; int x0 = HashAxis(minX, half), x1 = Math.Min(HashAxis(maxX, half), x0 + m), z0 = HashAxis(minZ, half), z1 = Math.Min(HashAxis(maxZ, half), z0 + m);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to);
                for (var k = from; k < to; k++)
                {
                    ref readonly var n = ref _hashAt[k]; if (n.Side != Side.Bugs || n.Down) continue; ref readonly var s = ref _b[n.I]; if (!s.Alive || s.Gone || s.Riding) continue;
                    var rel = new Vector2(n.X, n.Z) - a; var u = Vector2.Dot(rel, along); if (u < 0 || u > len) continue; var v = Vector2.Dot(rel, back); if (v < -n.R || v > depth) continue;
                    if (Watched(n.X, n.Z)) return true;
                }
            }
        return false;
    }

    /// <summary>Batteries, a battery laid on its Hold: each crewed gun turns onto its stake and its crew stand at their posts (Busy); no shell. Every five ticks the trip line is
    /// watched: crossed (and none of ours inside the block's edge, unless the Hold was given with ours inside) it fires hold.quick salvos.</summary>
    private void HoldLaid(Battery y, BattleData.Tube d, float now, float ready, bool atOnce)
    {
        var rounds = 0; var slot = 0; var turn = 0f;
        for (var n = 0; n < y.Count; n++)
        {
            if (SteeredTube(y.First + n)) continue; var t = _tubes[y.First + n]; ref var place = ref _places[y.First + n]; t.Hold = 0; t.Cool = MathF.Max(0, t.Cool - Dt);
            var crew = Crewed(t, out _); t.Busy = crew >= 2 && !GunPacked(y.First + n); place.Busy = t.Busy ? 1 : 0; if (!t.Busy) continue; rounds += t.Rounds;
            var stake = y.Stake[slot++ % Math.Max(1, y.Plan.Guns)]; var bearing = MathF.Atan2(stake.X - t.X, stake.Y - t.Z); place.Yaw = t.Yaw = Turn(t.Yaw, bearing, GunTurn(crew, t.Count) * Dt);
            turn = MathF.Max(turn, MathF.Abs(Angle(t.Yaw, bearing)) / MathF.Max(0.01f, GunTurn(crew, t.Count)));
        }
        if ((_tick + y.First) % 5 != 0 || slot == 0 || rounds == 0 && !atOnce) return;
        if (!HoldCrossed(y.TripA, y.TripB, y.TripDepth)) { y.Waiting = false; return; } y.TripAt = now;
        if (!y.HoldAccepted && Inside(GunMark(y, y.Plan, GunLoose(y, false, PatchSeen(y.Plan), 0)), d.Danger, Side.Humans) > 0) { y.Waiting = true; return; } // the crews wait: ours inside
        y.Waiting = false; y.Firing = true; y.Salvo = 0; y.Salvos = Math.Max(1, _d.Hold.Quick); y.Shot = false; y.Watched = 0; y.Seen = PatchSeen(y.Plan); y.From = now; y.Down = 0; Array.Clear(y.Fired);
        y.Land = now + turn + (atOnce ? 0.5f : ready + y.Plan.Flight); Stakes(y.Plan, 0, y.Stake); Log(_b[_tubes[y.First].First].Id, false, Side.Humans, Choice.FireForEffect, Why.Crowd, y.Plan.Mid.X, y.Plan.Mid.Y, y.Plan.Guns);
    }

    /// <summary>Batteries, a battery firing a Hold or a Walk, before its guns: a tripped Hold keeps watching its line, and lays again once quiet for hold.quiet seconds (after its quick
    /// salvos); before each new salvo the crews wait while ours stand in its edge, unless the order was accepted with ours inside. True: nothing more this tick.</summary>
    private bool GunsWait(Battery y, BattleData.Tube d, float now, float ready)
    {
        if (!y.Firing) return false; var h = _d.Hold;
        if (y.Mode == 1 && (_tick + y.First) % 5 == 0 && HoldCrossed(y.TripA, y.TripB, y.TripDepth)) y.TripAt = now;
        if (y.Shot || y.Salvo >= y.Salvos) return false; // a salvo under way, or the last shells in the air: they go on
        if (y.Mode == 1 && y.Salvo >= Math.Max(1, h.Quick) && now - y.TripAt >= MathF.Max(0, h.Quiet)) { EnterHold(y); return true; } // quiet: laid and waiting again
        var accepted = y.Mode == 1 ? y.HoldAccepted : y.Accepted;
        if (accepted) y.Waiting = false; else if ((_tick + y.First) % 5 == 0) y.Waiting = Inside(GunMark(y, y.Plan, FiringLoose(y, false)), d.Danger, Side.Humans) > 0;
        if (!y.Waiting) return false;
        var push = now + y.Plan.Flight + ready + 0.5f; if (y.Land < push) { y.Land = push; if (y.Mode == 2 && y.Salvo % Math.Max(1, _d.Walk.Shells) == 0) y.TripAt = push; } return true;
    }

    /// <summary>What a battery laid on its Hold shows: its block (no ring: no shell is coming), the trip line, and whether the crews wait for ours.</summary>
    private FireNow HoldLaidNow(Battery y)
    {
        var p = y.HoldPlan; var seen = Watched(p.Mid.X, p.Mid.Y); var b = Block(p, false, seen, 0, 1, -1, GunMark(y, p, GunLoose(y, false, seen, 0)));
        return b with { Mode = 1, Laid = true, Waiting = y.Waiting, TripX = y.TripA.X, TripZ = y.TripA.Y, TripToX = y.TripB.X, TripToZ = y.TripB.Y };
    }

    /// <summary>Firing: the Hold, Walk and trip line fields added to a battery's block.</summary>
    private FireNow FiringMore(Battery y, in FireNow b)
    {
        var r = b with { Mode = y.Mode, Waiting = y.Waiting };
        if (y.Mode == 2) { var end = y.Plan.Mid + y.WalkDir * (_d.Walk.Step * Math.Max(0, y.Steps - 1 - y.Step)); r = r with { Step = y.Step, Steps = y.Steps, EndX = end.X, EndZ = end.Y }; }
        if (y.HasHold) r = r with { TripX = y.TripA.X, TripZ = y.TripA.Y, TripToX = y.TripB.X, TripToZ = y.TripB.Y };
        return r;
    }

    /// <summary>CopyStakes for a FireHold: the block as Fire, with the trip line it would lay.</summary>
    private FireNow HoldBlock(Battery y, in FirePlan p, in FireNow b)
    {
        TripLine(y, p, out var a, out var c, out _); return b with { Mode = 1, Laid = true, Left = -1, TripX = a.X, TripZ = a.Y, TripToX = c.X, TripToZ = c.Y };
    }

    // ================================================================================================================================================================
    // The batteries' Walk (Battery.Mode 2).

    /// <summary>FireWalk to a battery: a line of shells along the front, stepping away from the guns.</summary>
    private void WalkOrder(Battery y, in Told o)
    {
        var plan = LayWalk(y, o, y.Next, out var dir); if (!plan.Can) return; var steps = WalkSteps(y, plan, dir, o.What); if (steps <= 0) return; if (!y.Player) Take(y); y.Kept = false; // v0.3.9 (v039-upkeep)
        var now = _tick * Dt; y.Plan = plan; y.Next.AsSpan(0, plan.Guns).CopyTo(y.Stake); y.WalkDir = dir; y.Mode = 2; y.Step = 0; y.Steps = steps; y.Firing = true; y.Smoke = false; y.Salvo = y.Watched = 0; y.Shot = false;
        y.Seen = PatchSeen(plan); y.Salvos = steps * Math.Max(1, _d.Walk.Shells); y.From = now; y.Down = 0; y.Land = now + plan.Wait + plan.Flight; y.TripAt = y.Land; Array.Clear(y.Fired); y.Accepted = o.Force; y.Waiting = false;
        Log(_b[_tubes[y.First].First].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, plan.Mid.X, plan.Mid.Y, steps);
    }

    /// <summary>A Walk's first step: as <see cref="Lay"/> (the same guns, crews, packed and turning), but the drawn front is the line (as wide as walkFront a gun at most; a click: that wide
    /// across the way to the guns), walkDeep deep, one row, never pulled to a crowd. <paramref name="dir"/>: the way it steps, away from the guns.</summary>
    private FirePlan LayWalk(Battery y, in Told o, Span<Vector2> stakes, out Vector2 dir)
    {
        var d = KindOf(y); var f = _d.Fire; var p = new FirePlan { Why = "", Along = new Vector2(0, 1) }; var guns = Vector2.Zero; var loaded = false; var atOnce = On(CheatKind.ArtilleryNow); dir = new Vector2(0, 1);
        for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (Crewed(t, out _) < 2 || GunPacked(i) || SteeredTube(i)) continue; p.Guns++; guns += new Vector2(t.X, t.Z); loaded |= t.Rounds > 0 || atOnce; p.Wait = MathF.Max(p.Wait, t.Cool); }
        if (p.Guns == 0) { p.Why = "Nobody at the guns"; return p; } p.Guns = Math.Min(p.Guns, stakes.Length); guns /= p.Guns; p.Wait = atOnce ? 0 : MathF.Max(p.Wait, f.Lay);
        Vector2 a = new(o.X, o.Z), b = new(o.ToX, o.ToZ), line = b - a; var drag = line.Length(); p.Mid = (a + b) / 2; var far = p.Mid - guns; var out_ = far.Length(); var front = p.Guns * MathF.Max(1, d.WalkFront);
        if (drag < f.Click) { p.Along = out_ > 1 ? new Vector2(-far.Y, far.X) / out_ : p.Along; p.Wide = front; } else { p.Along = line / drag; p.Wide = MathF.Min(drag, front); }
        p.Click = false; p.Deep = MathF.Max(1, d.WalkDeep); p.Rows = 1; dir = new Vector2(-p.Along.Y, p.Along.X); if (Vector2.Dot(dir, far) < 0) dir = -dir;
        var edge = _g.Half - 2; p.Mid = Vector2.Clamp(p.Mid, new Vector2(-edge), new Vector2(edge)); out_ = Vector2.Distance(p.Mid, guns); p.Flight = atOnce ? 0.5f : d.Arc * MathF.Sqrt(out_ + p.Wide * 0.5f);
        if (!atOnce) for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; var crew = Crewed(t, out _); if (crew < 2 || GunPacked(i) || SteeredTube(i)) continue; p.Wait = MathF.Max(p.Wait, MathF.Abs(Angle(t.Yaw, MathF.Atan2(p.Mid.X - t.X, p.Mid.Y - t.Z))) / MathF.Max(0.01f, GunTurn(crew, t.Count))); }
        if (out_ < d.Least && !atOnce) p.Why = "Too near the guns"; else if (_w is not null && out_ > d.Reach && !atOnce) p.Why = "Too far"; else if (!loaded) p.Why = "No shells"; Stakes(p, 0, stakes); return p;
    }

    /// <summary>How many of the wanted steps (1 .. walk.most) a Walk can really make: each step's far edge on the map and (in a war) within the guns' reach.</summary>
    private int WalkSteps(Battery y, in FirePlan p, Vector2 dir, int want)
    {
        var w = _d.Walk; var d = KindOf(y); var most = Math.Clamp(want, 1, Math.Max(1, w.Most)); var edge = _g.Half - 2; var n = 0;
        for (var k = 0; k < most; k++)
        {
            var mid = p.Mid + dir * (w.Step * k); if (MathF.Abs(mid.X) > edge || MathF.Abs(mid.Y) > edge) break;
            if (k > 0 && _w is not null && FarthestGun(y, mid + dir * (p.Deep / 2)) > d.Reach) break; n++;
        }
        return n;
    }

    /// <summary>Batteries: a Walk's step is done (walk.shells salvos): the line moves walk.step metres on and its next salvo lands walk.seconds after this step's first. Past the reach or
    /// the map's edge, the walk ends once the last shells land.</summary>
    private void WalkStep(Battery y, BattleData.Tube d, bool atOnce)
    {
        var w = _d.Walk; var mid = y.Plan.Mid + y.WalkDir * w.Step; var edge = _g.Half - 2;
        if (MathF.Abs(mid.X) > edge || MathF.Abs(mid.Y) > edge || _w is not null && FarthestGun(y, mid + y.WalkDir * (y.Plan.Deep / 2)) > d.Reach) { y.Salvos = y.Salvo; return; }
        y.Step++; y.Plan.Mid = mid; y.Plan.Flight = atOnce ? 0.5f : d.Arc * MathF.Sqrt(FarthestGun(y, mid) + y.Plan.Wide * 0.5f); Stakes(y.Plan, 0, y.Stake); y.Shot = false; Array.Clear(y.Fired); y.Seen = PatchSeen(y.Plan);
        y.Land = atOnce ? y.Land + 1 : MathF.Max(y.TripAt + MathF.Max(1, w.Seconds), y.Land + d.Reload); y.TripAt = y.Land;
    }

    /// <summary>What the player would get from a Walk now: the first step's mark, the steps it can really make and where the last lands; shells, bugs and ours in the first step.</summary>
    private FireGuess WalkGuess(Battery y, in Told fire)
    {
        var d = KindOf(y); Span<Vector2> at = stackalloc Vector2[16]; var p = LayWalk(y, fire, at, out var dir); var steps = p.Guns > 0 && p.Can ? WalkSteps(y, p, dir, fire.What) : 0; var per = steps * Math.Max(1, _d.Walk.Shells);
        var left = 0; var shells = 0; for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; left += t.Rounds; if (Crewed(t, out _) >= 2 && !SteeredTube(i)) shells += Math.Min(per, t.Rounds); }
        var seen = p.Guns > 0 && PatchSeen(p); var mark = p.Guns == 0 ? default : GunMark(y, p, GunLoose(y, false, seen, 0)); var spread = Drift(GunLoose(y, false, seen, 0), d.PerKm, p.Guns == 0 ? 0 : FarthestGun(y, p.Mid));
        var end = p.Mid + dir * (_d.Walk.Step * Math.Max(0, steps - 1)); var can = p.Can && steps > 0;
        return new FireGuess(can, can ? "" : p.Why.Length > 0 ? p.Why : NoWalkSteps, p.Wait + p.Flight, spread, shells, left, p.Guns == 0 || !seen ? 0 : Inside(mark, 0, Side.Bugs), p.Guns == 0 ? 0 : Inside(mark, d.Danger, Side.Humans), seen, p.Deep, p.Wide, mark, d.Danger,
            steps, end.X, end.Y);
    }

    /// <summary>CopyStakes for a Walk: the first step's stakes and its block, with the steps and where the last lands.</summary>
    private int WalkStakes(Battery y, in Told fire, Span<Vector2> into, out FireNow block)
    {
        block = default; Span<Vector2> at = stackalloc Vector2[16]; var p = LayWalk(y, fire, at, out var dir); if (p.Guns == 0) return 0; var n = Math.Min(p.Guns, into.Length); at[..n].CopyTo(into);
        var steps = p.Can ? WalkSteps(y, p, dir, fire.What) : 0; var seen = PatchSeen(p); var end = p.Mid + dir * (_d.Walk.Step * Math.Max(0, steps - 1));
        block = Block(p, false, seen, p.Wait + p.Flight, p.Wait + p.Flight, steps * Math.Max(1, _d.Walk.Shells), GunMark(y, p, GunLoose(y, false, seen, 0))) with { Mode = 2, Steps = steps, EndX = end.X, EndZ = end.Y }; return n;
    }

    /// <summary>How far behind a walking battery's line its followers stand: walk.follow, but never nearer than walk.clear past the next salvo's danger edge (the mark's half depth and
    /// growth plus the gun's danger), so the crews never wait on the very men who follow (GunsWait).</summary>
    private float WalkBack(Battery y)
    {
        var m = GunMark(y, y.Plan, FiringLoose(y, false)); var edge = m.Shape == MarkShape.Disc ? m.Wide / 2 : m.Deep / 2;
        return MathF.Max(MathF.Max(0, _d.Walk.Follow), edge + MathF.Max(0, m.Grow) + MathF.Max(0, KindOf(y).Danger) + MathF.Max(0, _d.Walk.Clear));
    }

    /// <summary>A squad following a walking battery (BattleSim.Hands.cs FollowOn): it goes <see cref="WalkBack"/> metres behind the line now falling, on its share of a line across it,
    /// fighting as it goes; sent again only once the line has stepped on (or its edge has grown or shrunk). The walk over: it stops following and holds where it is.</summary>
    private void FollowWalk(Squad q)
    {
        var k = q.Follows - Infantry; var y = (uint)k < (uint)_batteries.Length ? _batteries[k] : null; if (y is null || y.Mode != 2 || !y.Firing) { q.Follows = -1; return; } q.FollowAt = _tick;
        var n = 0; var me = 0; for (var j = 0; j < Infantry; j++) { var o = _squads[j]; if (o.Follows != q.Follows || o.Able == 0) continue; if (o.I < q.I) me++; n++; } n = Math.Max(1, n);
        var along = y.Plan.Along.LengthSquared() > 1e-6f ? Vector2.Normalize(y.Plan.Along) : new Vector2(1, 0); var mid = y.Plan.Mid - y.WalkDir * WalkBack(y); var half = MathF.Max(4, y.Plan.Wide / 2);
        var a = mid + along * (-half + 2 * half * me / n); var b = mid + along * (-half + 2 * half * (me + 1) / n); var at = (a + b) / 2; var edge = _g.Half - 6; at = Vector2.Clamp(at, new Vector2(-edge), new Vector2(edge));
        if (q.Order is Order.Counter && Vector2.Distance(at, new Vector2(q.GoX, q.GoZ)) < 6) return; // the line hasn't stepped on yet
        Send(q, Order.Counter, at.X, at.Y, new Told(OrderKind.Attack, q.I, a.X, a.Y, b.X, b.Y, What: 1)); q.Suspended = false;
    }

    /// <summary>Where a squad following a walking battery would go (the ghosts).</summary>
    private Vector2 WalkFollowAt(int battery)
    {
        var y = (uint)battery < (uint)_batteries.Length ? _batteries[battery] : null; return y is null || y.Mode != 2 ? Vector2.Zero : y.Plan.Mid - y.WalkDir * WalkBack(y);
    }

    /// <summary>A battery may be followed: it walks.</summary>
    private bool Walking(int group) => group >= Infantry && group < Infantry + _batteries.Length && _batteries[group - Infantry] is { Mode: 2, Firing: true };

    /// <summary>The batteries' words on the strip, before the older ones (BattleSim.Orders.cs Doing): Holding a line, Walking fire, Ours inside; null: the older words.</summary>
    private static string? HoldWords(Battery y) => y.Mode == 0 ? null : y.Waiting ? OursInsideWord : y.Mode == 1 && !y.Firing ? HoldingLine : y.Mode == 2 ? WalkingFire : null;

    // ================================================================================================================================================================
    // The Sower's Hold (Ride.Holding): its whole rack laid on a spot or a line, rippled once when the trip line is crossed. Its Walk is its fire mission's line.

    /// <summary>The Sower's trip line for a salvo laid from X, Z to ToX, ToZ (a spot: the same point), from its rack: past the oval's (or strip's) far edge by what the fastest bug covers in
    /// the rockets' flight, the report and the crew's making ready, plus hold.margin.</summary>
    private void SowerTripOf(int t, float x, float z, float toX, float toZ, out Vector2 a, out Vector2 b, out float depth)
    {
        ref var v = ref _b[FirstTruck + t]; var r = _d.RocketTruck; var h = _d.Hold; Vector2 p = new(x, z), q = float.IsFinite(toX + toZ) ? new Vector2(toX, toZ) : p; var mid = (p + q) / 2; var truck = new Vector2(v.X, v.Z);
        var out_ = mid - truck; var d = out_.Length(); out_ = d > 0.1f ? out_ / d : new Vector2(0, 1); var line = q - p; var len = line.Length();
        var deep = len > 2 ? MathF.Max(r.SpreadLong, r.SpreadWide) * d : r.SpreadLong * d; var wide = len > 2 ? len / 2 + MathF.Max(r.SpreadLong, r.SpreadWide) * d : r.SpreadWide * d;
        var flight = SalvoMotor.TimeTo(d * 1.05f); var dist = FastestSeen() * (flight + MathF.Max(0, h.Report) + MathF.Max(0, _d.GunCrew.Ready)) + MathF.Max(0, h.Margin);
        TripAt(mid + out_ * deep, out_, dist, wide + MathF.Max(0, h.Side), out a, out b); depth = dist + 2 * deep;
    }

    /// <summary>SowerOrder's FireHold: the rack is laid on the spot (or the line) and waits; What -1 lifts it.</summary>
    private void SowerHoldOrder(Squad q, ref Ride r, in Told o)
    {
        if (o.What == -1) { r.Holding = false; return; } if (!float.IsFinite(o.X + o.Z)) return; var line = float.IsFinite(o.ToX + o.ToZ) && (o.ToX - o.X) * (o.ToX - o.X) + (o.ToZ - o.Z) * (o.ToZ - o.Z) > 4;
        r.Mission = r.Rippling = false; r.Holding = true; r.HoldForce = o.Force; r.LastX = o.X; r.LastZ = o.Z; r.AimX = line ? o.ToX : o.X; r.AimZ = line ? o.ToZ : o.Z; r.Ranged = 0; r.Shells = 0; r.Left = 0; r.TripAt = -100000;
        SowerTripOf(q.Truck - FirstTruck, r.LastX, r.LastZ, r.AimX, r.AimZ, out var a, out var b, out r.TripDepth); r.TripAX = a.X; r.TripAZ = a.Y; r.TripBX = b.X; r.TripBZ = b.Y;
        Log(_b[q.Truck].Id, false, Side.Humans, Choice.Hold, Why.Ordered, (r.LastX + r.AimX) / 2, (r.LastZ + r.AimZ) / 2, 1);
    }

    /// <summary>Armed: a Sower holding a line, twice a second: it turns to face the spot, stands (its legs go down and the rack is laid in StepSowers), and when a seen bug crosses the
    /// trip line its whole rack goes (a fire mission); the Hold is spent. Ours in the oval: it waits, unless the Hold was given with ours inside.</summary>
    private void SowerHolds(int t, int truck, ref Ride r, ref Body b)
    {
        var a = _d.RocketTruck; var (x, z) = WalkPoint(r); var why = SowerWhy(truck, x, z);
        if (ReferenceEquals(why, SowerTooNear) || ReferenceEquals(why, SowerTooFar) || ReferenceEquals(why, SowerEmpty) || ReferenceEquals(why, SowerNoCrew) || ReferenceEquals(why, SowerGunOut)) { r.Holding = false; Stand(truck, ref b); return; } // it can't: the Hold is over
        if (ReferenceEquals(why, SowerTurn)) { if (r.Legs != 0) { Drive(t, ref r, ref b, b.X, b.Z); return; } Stand(truck, ref b); FaceTo(truck, x, z, a.TraverseMost * 0.5f); return; }
        Stand(truck, ref b); if (!HoldCrossed(new Vector2(r.TripAX, r.TripAZ), new Vector2(r.TripBX, r.TripBZ), r.TripDepth)) return; r.TripAt = _tick * Dt;
        if (!r.HoldForce && Inside(SowerMark(t, r.LastX, r.LastZ, r.AimX, r.AimZ), a.DangerClose, Side.Humans) > 0) return; // the crew wait: ours inside
        r.Holding = false; r.Mission = true; r.Ranged = 0; r.Left = Math.Max(1, a.Rockets); r.Shells = 0; Log(b.Id, false, Side.Humans, Choice.FireForEffect, Why.Crowd, x, z, 1);
    }

    /// <summary>CopyStakes for a Sower's FireHold: its block with the trip line it would lay.</summary>
    private FireNow SowerHoldBlock(int t, in Told fire, in FireNow b)
    {
        SowerTripOf(t, fire.X, fire.Z, fire.ToX, fire.ToZ, out var a, out var c, out _); return b with { Mode = 1, Laid = true, Left = 1, TripX = a.X, TripZ = a.Y, TripToX = c.X, TripToZ = c.Y };
    }

    /// <summary>What a Sower holding a line shows: its spot or line, laid, the trip line.</summary>
    private FireNow SowerHoldNow(int t)
    {
        ref readonly var r = ref _w!.Rides[t]; return new FireNow(true, false, Watched(r.AimX, r.AimZ), r.LastX, r.LastZ, r.AimX, r.AimZ, 0, 0, 1, 1, SowerMark(t, r.LastX, r.LastZ, r.AimX, r.AimZ), 1, true, false, r.TripAX, r.TripAZ, r.TripBX, r.TripBZ);
    }

    // ================================================================================================================================================================
    // The howitzer tank's Hold: laid on a spot; tripped, hold.quick shells, then one every hold.every seconds while bugs cross; laid until moved, Stop or Cease.

    /// <summary>The howitzer tank's trip line for a spot, from its hull: past the mark's edge by what the fastest bug covers in the flight, the report and the making ready, plus the margin.</summary>
    private void GunTankTripOf(int t, float x, float z, out Vector2 a, out Vector2 b, out float depth)
    {
        ref var v = ref _b[FirstTruck + t]; var h = _d.Hold; var spot = new Vector2(x, z); var out_ = spot - new Vector2(v.X, v.Z); var d = out_.Length(); out_ = d > 0.1f ? out_ / d : new Vector2(0, 1);
        var edge = MathF.Max(2, GunTankMark(t, x, z).Grow); var dist = FastestSeen() * (_d.Howitzer.Arc * MathF.Sqrt(d) + MathF.Max(0, h.Report) + MathF.Max(0, _d.GunCrew.Ready)) + MathF.Max(0, h.Margin);
        TripAt(spot + out_ * edge, out_, dist, edge + MathF.Max(0, h.Side), out a, out b); depth = dist + 2 * edge;
    }

    /// <summary>GunTankOrder's FireHold: the gun laid on the spot, waiting; What -1 lifts it.</summary>
    private void GunTankHoldOrder(Squad q, ref Ride r, in Told o)
    {
        if (o.What == -1) { r.Holding = false; return; } var (x, z) = FireSpot(o); r.Holding = true; r.HoldForce = o.Force; r.Mission = false; r.AimX = x; r.AimZ = z; r.Left = 0; r.TripAt = -100000;
        GunTankTripOf(q.Truck - FirstTruck, x, z, out var a, out var b, out r.TripDepth); r.TripAX = a.X; r.TripAZ = a.Y; r.TripBX = b.X; r.TripBZ = b.Y; Log(_b[q.Truck].Id, false, Side.Humans, Choice.Hold, Why.Ordered, x, z, 1);
    }

    /// <summary>GunTank, twice a second while it holds and stands: crossed fresh (after hold.quiet without), a mission of hold.quick shells; crossing goes on, one more every hold.every
    /// seconds. Ours near the spot: it waits, unless the Hold was given with ours inside. Shells come only from the mission, so none is spent while laid.</summary>
    private void GunTankHolds(int t, ref Ride r)
    {
        if (!HoldCrossed(new Vector2(r.TripAX, r.TripAZ), new Vector2(r.TripBX, r.TripBZ), r.TripDepth)) return; var h = _d.Hold; var now = _tick * Dt; var fresh = now - r.TripAt >= MathF.Max(0, h.Quiet); r.TripAt = now;
        if (r.Mission || r.Shells <= 0) return; if (!r.HoldForce && Inside(GunTankMark(t, r.AimX, r.AimZ), _d.Howitzer.Danger, Side.Humans) > 0) return; // the crew wait: ours inside
        if (fresh) { r.Mission = true; r.Left = Math.Max(1, h.Quick); } else if ((_tick - r.ShotAt) * Dt >= MathF.Max(0, h.Every)) { r.Mission = true; r.Left = 1; }
    }

    /// <summary>CopyStakes for a howitzer tank's FireHold: its spot with the trip line.</summary>
    private FireNow GunTankHoldBlock(int t, float x, float z, in FireNow b)
    {
        GunTankTripOf(t, x, z, out var a, out var c, out _); return b with { Mode = 1, Laid = true, Left = -1, TripX = a.X, TripZ = a.Y, TripToX = c.X, TripToZ = c.Y };
    }

    /// <summary>What a howitzer tank holding a line shows (laid or firing): its spot and the trip line.</summary>
    private FireNow GunTankHoldNow(int t, in FireNow firing)
    {
        ref readonly var r = ref _w!.Rides[t]; var b = firing.Busy ? firing : new FireNow(true, false, Watched(r.AimX, r.AimZ), r.AimX, r.AimZ, r.AimX, r.AimZ, 0, 0, 1, -1, GunTankMark(t, r.AimX, r.AimZ));
        return b with { Mode = 1, Laid = !r.Mission, TripX = r.TripAX, TripZ = r.TripAZ, TripToX = r.TripBX, TripToZ = r.TripBZ };
    }

    // ================================================================================================================================================================
    // G21: the Ox's shells. One store of shells aboard, three heads screwed on at the gun (ARTILLERY.md 3).

    private const string OxChanging = "Changing shells";
    /// <summary>The kind in the Ox's breech: 1 piercing, 2 blast, 3 smoke (0, from an older save, is blast).</summary>
    private static byte OxLoadedKind(in Ride r) => r.Loaded is 1 or 2 or 3 ? r.Loaded : (byte)2;

    /// <summary>The kind the Ox's crew want in the breech now: by hand, the kind chosen (none chosen: what is in); a fire order's own kind (Shift+G: smoke), else the chosen one, else blast;
    /// left alone, the chosen kind, else the crew's choice: piercing for the Shield bug and the Tunnel bug, blast for everything else. They never pick smoke by themselves.</summary>
    private byte OxWants(in Ride r, bool steered)
    {
        if (steered) return r.ShellWant is 1 or 2 or 3 ? r.ShellWant : OxLoadedKind(r);
        if (r.Mission) return r.MissionKind is 1 or 2 or 3 ? r.MissionKind : r.ShellWant is 1 or 2 or 3 ? r.ShellWant : (byte)2;
        if (r.ShellWant is 1 or 2 or 3) return r.ShellWant;
        return r.Target >= 0 && (uint)r.Target < (uint)_b.Length && _b[r.Target].Alive && (_b[r.Target].Kind is Shoveller or BierKind || _b[r.Target].Kind == VergerKind /* v0.3.3 (v033-hill) */) ? (byte)1 : (byte)2;
    }

    /// <summary>StepOxen, every tick: the round in the breech is changed to the kind wanted (half a reload, oxShells.swap, a hit breech slower; no shell spent). False: the crew hold their fire
    /// at their own targets (smoke chosen: the crew never fire smoke by themselves).</summary>
    private bool OxShellStep(int t, ref Ride r, bool steered)
    {
        var want = OxWants(r, steered); if (r.Cool <= 0) r.Swapping = false;
        if (want != OxLoadedKind(r) && r.Shells > 0) { r.Cool = MathF.Max(r.Cool, _d.BattleTank.Reload * MathF.Max(0, _d.OxShells.Swap) * ArmourReload(t)); r.Loaded = want; r.Swapping = r.Cool > 0; }
        return steered || r.Mission || want != 3;
    }

    /// <summary>The Ox driven by hand: Q or the wheel steps the kind: piercing, blast, smoke, piercing (by hand there is no crew's choice; the choice stays after he lets go).</summary>
    private void OxNextShell(int i)
    {
        if (_w is null || (uint)(i - FirstTruck) >= (uint)TruckSlots) return; ref var r = ref _w.Rides[i - FirstTruck]; if (!r.BattleTank) return;
        var now = r.ShellWant is 1 or 2 or 3 ? r.ShellWant : OxLoadedKind(r); r.ShellWant = (byte)(now % 3 + 1);
    }

    /// <summary>The Ox's round of the kind in its breech leaves (FireOx): smoke bursts into a cloud oxShells.smoke.wide across where it lands; the piercing slug carries the body it struck
    /// (Flying.Struck1) and its muzzle, and lands its own way (<see cref="PierceLands"/>); blast is the old round.</summary>
    private void OxRound(int i, byte kind, float x, float z, float after, int hit, float mx, float my, float mz)
    {
        if (kind == 3) { Launch(SmokeShell, x, z, after, i, MathF.Max(1, (_d.OxShells.Smoke ?? OxSmoke0).Wide)); return; }
        if (kind == 1) { var was = _flyN; Launch(OxPierce, x, z, after, i, 0); if (_flyN > was) { ref var f = ref _fly[_flyN - 1]; f.Struck1 = hit >= 0 ? hit + 1 : 0; f.FromX = mx; f.FromY = my; f.FromZ = mz; } return; }
        Launch(Howitzer, x, z, after, i, _d.BattleTank.RoundKg);
    }

    /// <summary>Land (contract LandsMore): the Ox's piercing slug. It strikes the body it met hard (oxShells.pierce damage and penetration through the plate, as a round does); if that body
    /// died and was no Shield or Tunnel bug, it goes on along its line to the next body within pierce.reach, keeping pierce.keep each time, up to pierce.through more; never on into a man of
    /// ours. It met nothing there (or that body is gone): a small burst on the ground (pierce.kg). One thread.</summary>
    partial void PierceLands(in Flying f, float at, ref bool took)
    {
        if (f.What != OxPierce) return; took = true; var p = _d.OxShells.Pierce ?? OxPierce0; var by = (uint)f.By < (uint)_b.Length ? f.By : -1; var hit = f.Struck1 - 1;
        var flat = new Vector2(f.X - f.FromX, f.Z - f.FromZ); var len = flat.Length(); var dir = len > 0.1f ? new Vector3(flat.X / len, 0, flat.Y / len) : new Vector3(0, 0, 1); // flat: a fast slug's line, at the struck body's middle height
        if (by < 0 || (uint)hit >= (uint)_b.Length || !_b[hit].Alive || _b[hit].Gone || Flies(hit) /* v0.3.3 (v033-bomber): a flyer is not where the slug lands */ || (_b[hit].X - f.X) * (_b[hit].X - f.X) + (_b[hit].Z - f.Z) * (_b[hit].Z - f.Z) > 9 + _d.Kinds[_b[hit].Kind].Radius * _d.Kinds[_b[hit].Kind].Radius)
        { Blast(f.X, f.Z, 0.1f, Howitzer, f.By, -1, at, MathF.Max(0.01f, p.Kg)); return; }
        float damage = p.Damage, pen = p.Pen; var through = Math.Max(0, p.Through);
        for (var k = 0; k <= through && hit >= 0; k++)
        {
            ref var s = ref _b[hit]; var mid = (_s[hit].Foot + _s[hit].Head) * 0.5f; var fx = new Fx { Kind = FxKind.Round, A = by, B = hit, X = s.X, Y = mid - _g.Walk(s.X, s.Z), Z = s.Z, DX = dir.X, DY = dir.Y, DZ = dir.Z, P = pen, Q = damage, At = at };
            var human = s.Side == Side.Humans; Round(fx); if (human || s.Alive || s.Kind is Shoveller or BierKind || s.Kind == VergerKind /* v0.3.3 (v033-hill) */ || k == through) break; // it stops in what lives, in a Shield or Tunnel bug, and in a man of ours
            damage *= Math.Clamp(p.Keep, 0, 1); pen *= Math.Clamp(p.Keep, 0, 1); var far = MathF.Max(0.5f, p.Reach); var next = -1; var passed = hit;
            for (var tries = 0; tries < 3 && next < 0; tries++) { var at2 = far; var m = Meets(by, s.X, mid, s.Z, dir, far, ref at2, passed); if (m < 0) break; if (_b[m].Alive && !_b[m].Gone) next = m; else { passed = m; } }
            if (next >= 0 && _b[next].Side == Side.Humans) break; hit = next;
        }
    }

    // ================================================================================================================================================================
    // The ship's computer player: its mortars hold a line in front of its base while it defends (war.json humanAi.holdOut, holdMortars). Howitzers stay on their own fire.

    private const int KeyHoldLine = 10910;
    /// <summary>The computer player's Hold: whether its mortars hold a line, and where it was laid.</summary>
    private bool _humanHolding; private Vector2 _humanHoldAt;

    /// <summary>HumanArmy, at its think: while it defends with humanAi.holdMortars mortar pits crewed and set up, one Hold across the way the bugs come, humanAi.holdOut metres out from
    /// our ground's edge; laid again only when that spot moves more than humanAi.aimMoved metres. Attacking, or short of mortars: the Hold is lifted (FireHold What -1). Nothing made.</summary>
    private void HumanHold()
    {
        if (_w is not { } w || _batteries.Length < 2) return; var m = _humans; var h = _d.HumanAi; var y = _batteries[1]; var group = Infantry + 1; var ready = 0;
        for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (!t.Missing && !GunPacked(i) && Crewed(t, out _) >= 2) ready++; }
        if (m.Attacking || ready < Math.Max(1, h.HoldMortars)) { if (_humanHolding) { HumanDecide(KeyHoldLine, new Told(OrderKind.FireHold, group, What: -1)); _humanHolding = false; } return; }
        var dir = HumanThreatDir(); var bearing = MathF.Atan2(dir.X, dir.Y);
        var edge = InfluenceEdge(bearing); if (edge <= 0) edge = 100; var at = new Vector2(w.Ship.X, w.Ship.Z) + dir * (edge + MathF.Max(0, h.HoldOut));
        if (_humanHolding && y.HasHold && Vector2.DistanceSquared(at, _humanHoldAt) <= h.AimMoved * h.AimMoved) return; var o = new Told(OrderKind.FireHold, group, at.X, at.Y, at.X, at.Y);
        if (!HumanOnMap(at, 30) || !Guess(o).Can) return; HumanDecide(KeyHoldLine, o); _humanHolding = true; _humanHoldAt = at;
    }
}
