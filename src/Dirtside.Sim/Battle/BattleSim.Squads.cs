using System.Numerics;

namespace Dirtside.Sim.Battle;

// Squads, the one who commands them, and the guns. Squads know what their lookout can see and what is near enough to hear; the commander knows what they tell.
public sealed partial class BattleSim
{
    private int FirstBug => _houses.Length == 0 ? _b.Length : _houses[0].First; private bool _secondLine; private int _calmSince, _movedAt; private bool _fought; private float _front0 = -1;

    private void SetPost(int i) { ref var b = ref _b[i]; var q = _squads[b.Group]; _task[i] = new Task { Duty = Duty.Hold, X = q.PostX[b.Slot], Z = q.PostZ[b.Slot], Node = q.PostNode[b.Slot], Other = -1 }; }

    private void ThinkSquad(Squad q, FxList fx)
    {
        if ((_tick + q.I) % 5 != 0) return; Count(q, fx); if (q.Able == 0) return; if (q.Order == Order.Guns) { if (SeesWithSide(q)) { See(q, Eyes()); CrewRescue(q); } return; } // v0.3.1 (plan 05 H3, H4): gun crews and labour gangs see bugs with the side's eyes (War/BattleSim.War.FootCrews.cs)
        See(q); if (_tick - q.ReportAt >= _d.Squads.ReportDelay * ISimView.TicksPerSecond) Tell(q);
        var s = _d.Squads; if (q.Near > 0 || q.Crowd >= 14 && !HoldsFire(q)) { if (_tick - q.Opened > 600) fx.Decide(q.I, true, Choice.OpenFire, q.Near > 0 ? Why.NearEnough : Why.Crowd, q.X, q.Z); q.Opened = _tick; }
        if (q.Near + q.Inside > 0) q.Quiet = _tick; Lives(q); // hands: experience (Steady.cs)
        if (q.Forced && q.Order is not (Order.Reinforce or Order.Counter or Order.FallBack) && (q.Enter < 0 || AllIn(q))) q.Forced = false; // a forced order is over once they are there (Build 5): self-care again
        switch (q.Order)
        {
            case Order.Outpost when !q.Player: if (q.Near >= s.OutpostCrowd || q.Able < q.Count * 0.7f || q.Ammo < 0.12f) { fx.Decide(q.I, true, Choice.FallBack, q.Near >= s.OutpostCrowd ? Why.Crowded : Why.Losses, q.X, q.Z); Give(q, Order.FallBack, NodeNear(0, 0, q.Z)); } break;
            case Order.Hold when !q.Player: if (_secondLine is false && HasSecondLine && q.Inside >= s.Breach && q.Able < q.Count * s.FallShare) { fx.Decide(q.I, true, Choice.FallBack, Why.Losses, q.X, q.Z); Give(q, Order.FallBack, NodeNear(1, 60, q.Z)); } break;
            case Order.FallBack or Order.Counter or Order.Reinforce: Bounds(q, fx); break;
        }
        Assign(q, fx); if (_w is not null) Sergeant(q, fx); // v0.1.2 (sergeant W5): he runs the fight where they were sent (War/BattleSim.War.Sergeant.cs)
    }

    /// <summary>Every able man of a squad that was told into a building is inside it.</summary>
    private bool AllIn(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Within != q.Enter) return false; return true; }

    private void Give(Squad q, Order order, int node) { PostsFresh(q); /* v0.3.1 (plan 01 2B): its posts are read live until the post grid is made again */ q.Before = q.Order; q.Order = order; q.Since = _tick; q.TurnAt = _tick; q.Turn = 0; if (node >= 0) PostsInTrench(q, node, 1); }

    private void Count(Squad q, FxList fx)
    {
        float x = 0, z = 0, ammo = 0, nerve = 0; var n = 0; var lead = -1; q.Fit = 0; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken) continue; n++; x += b.X; z += b.Z; nerve += b.Nerve; var w = WeaponOf(b); ammo += (b.Mags + b.Rounds / (float)w.Magazine) / (w.Magazines + 1); if (lead < 0) lead = i; if (b.Press < _d.People.Pinned) q.Fit++; }
        q.Able = n; if (n == 0) return; q.X = x / n; q.Z = z / n; q.Ammo = ammo / n; q.Nerve = nerve / n; if (lead != q.Leader) { q.Leader = lead; fx.Decide(q.I, true, Choice.TakeLead, Why.LeaderDown, _b[lead].X, _b[lead].Z, _b[lead].Id); }
        if (_w is not null) { q.Lookout = q.I < _g.Lookout.Length ? q.I : -1; return; } // in a war every squad is its own lookout; gun crews and gangs past them have none (EyeBit)
        var best = 1e9f; for (var k = 0; k < _g.Lookout.Length; k++) { float dx = _g.Lookout[k].X - q.X, dz = _g.Lookout[k].Z - q.Z, d = dx * dx + dz * dz; if (d < best) { best = d; q.Lookout = k; } } q.Away = q.Player && best > _d.Commands.Away * _d.Commands.Away;
    }

    private void See(Squad q) => See(q, 0);
    private void See(Squad q, UInt128 eyes)
    {
        var s = _d.Squads; var bit = eyes != 0 ? eyes : EyeBit(q); q.SeenN = 0; q.Near = q.Inside = q.Heard = q.Crowd = 0; var worst = -1; var sight = _d.Kinds[Rifleman].Sight; float ax = 0, az = 0, aw = 0; var full = q.Seen.Length; var own = OwnEyes(q); var from = _w is null ? s.FireFrom : OpensFrom(q);
        for (var n0 = 0; n0 < _houses.Length; n0++) if (!_box[n0].Far(q.X, q.Z, sight)) for (int i = _houses[n0].First, last = i + _houses[n0].Count; i < last; i++)
        {
            ref var t = ref _s[i]; if (!t.Alive || t.Riding || t.Inside && !RoomSeen(i)) continue; /* v0.1.2 (rooms W4): a bug in a room only when one of ours sees the room */ float dx = t.X - q.X, dz = t.Z - q.Z, d2 = dx * dx + dz * dz; if (d2 > sight * sight) continue; var d = MathF.Sqrt(d2); var moving = t.VX * t.VX + t.VZ * t.VZ > 0.3f;
            bool seen; if (t.InTrench) { seen = d < 20; if (d < 24) q.Inside++; } else { seen = d < 14 || (own is null ? (_g.Seen(t.X, t.Z) & bit) != 0 : own[_g.CellAt(t.X, t.Z)]) && (moving || d < 85 || t.Kind is Shoveller or BierKind) && NightSees(d, sight, t.X, t.Z); if (seen && _cloudN > 0 && Smoked(q.X, q.Z, t.X, t.Z)) seen = false; } // v0.1.2 (defences W3): at night only within the night's reach, or in light (BattleSim.War.Night.cs)
            if (!seen) { if (d < s.Hear && moving) q.Heard++; continue; } if (d < 8 && !t.InTrench) q.Inside++; if (d < s.OutpostLeave) q.Near++; if (d < from) q.Crowd++; var wgt = 1 / (d + 5); wgt *= wgt; ax += dx * wgt; az += dz * wgt; aw += wgt;
            // The nearest ones are kept for the men to choose from.
            if (q.SeenN < full) { q.Seen[q.SeenN] = i; q.SeenAt[q.SeenN++] = d; worst = -1; continue; }
            if (worst < 0) { worst = 0; for (var n = 1; n < full; n++) if (q.SeenAt[n] > q.SeenAt[worst]) worst = n; } if (d >= q.SeenAt[worst]) continue; q.Seen[worst] = i; q.SeenAt[worst] = d; worst = -1;
        }
        var want = aw > 0 ? MathF.Atan2(ax, az) : _w is null ? -MathF.PI / 2 : float.IsNaN(q.Face) ? q.Arc : q.Face; q.Arc = Turn(q.Arc == 0 && _w is null ? -MathF.PI / 2 : q.Arc, want, 0.35f); // in a war: the way they were told to face, never "west"
    }

    /// <summary>What was seen goes up the line; it arrives one report later.</summary>
    private void Tell(Squad q)
    {
        Array.Copy(q.Report, q.Told, q.ReportN); q.ToldN = q.ReportN; q.ReportN = 0; q.ReportAt = _tick; var bit = EyeBit(q); var sight = _d.Kinds[Rifleman].Sight; var own = OwnEyes(q);
        for (var n0 = 0; n0 < _houses.Length; n0++) if (!_box[n0].Far(q.X, q.Z, sight)) for (int i = _houses[n0].First, last = i + _houses[n0].Count; i < last; i++)
        {
            ref var t = ref _s[i]; if (!t.Alive || t.InTrench || t.Riding) continue; float dx = t.X - q.X, dz = t.Z - q.Z; if (dx * dx + dz * dz > sight * sight || (own is null ? (_g.Seen(t.X, t.Z) & bit) == 0 : !own[_g.CellAt(t.X, t.Z)]) || !NightSees(MathF.Sqrt(dx * dx + dz * dz), sight, t.X, t.Z) || _cloudN > 0 && Smoked(q.X, q.Z, t.X, t.Z)) continue; /* v0.1.2 (defences W3): the night cut */ var cell = HeatAt(t.X, t.Z); var n = 0; while (n < q.ReportN && q.Report[n].Cell != cell) n++;
            if (n == q.ReportN) { if (n == q.Report.Length) continue; q.Report[q.ReportN++] = new Spot { Cell = cell }; } ref var r = ref q.Report[n]; r.Count += t.Kind is Shoveller ? 3 : t.Kind == BierKind ? 10 : 1; r.X += t.X; r.Z += t.Z; r.VX += t.VX; r.VZ += t.VZ; r.Bodies++;
        }
        for (var n = 0; n < q.ReportN; n++) { ref var r = ref q.Report[n]; var m = 1f / r.Bodies; r.X *= m; r.Z *= m; r.VX *= m; r.VZ *= m; }
    }

    private void Bounds(Squad q, FxList fx)
    {
        // Half the squad runs while the other half shoots; then they change over. With nobody near, all go.
        var there = 0; var going = 0; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || IsAlone(i)) continue; going++; float dx = q.PostX[b.Slot] - b.X, dz = q.PostZ[b.Slot] - b.Z; if (dx * dx + dz * dz < 9) there++; } // v0.1.1: men told alone don't count
        if (there >= going * 0.8f) { fx.Decide(q.I, true, Choice.TakePost, Why.Reached, q.X, q.Z); HoldWhereFell(q); q.Order = Order.Hold; q.Since = _tick; q.Forced = false; return; } // arrived: a forced order is over
        if (_tick - q.TurnAt > 64) { q.TurnAt = _tick; q.Turn ^= 1; if (q.Crowd > 0) fx.Decide(q.I, true, Choice.Bound, Why.MyTurn, q.X, q.Z, q.Turn); }
    }

    private void Assign(Squad q, FxList fx)
    {
        var moving = q.Order is Order.FallBack or Order.Counter or Order.Reinforce; var forced = moving && q.Forced; var s = _d.Squads; var helpers = 0; var most = q.Near > 6 ? 1 : Math.Max(1, q.Able / 4); var safe = _d.SelfCare?.RescueSafe ?? 10;
        for (var i = q.First; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; ref var t = ref _task[i]; if (!b.Able || b.Broken) { t.Duty = Duty.Hold; t.Other = -1; continue; }
            if (AloneTask(i, ref b, ref t, q)) continue; // v0.1.1 (A3.1): told alone, his own order (BattleSim.Orders.cs)
            if (t.Duty == Duty.Help && !forced) { ref var v = ref _b[t.Other]; if (v.Down && !v.Stable && v.Act != Act.Dead && (b.Carries == t.Other || CountNear(v.X, v.Z, 7, Side.Bugs) == 0) && helpers < most) { helpers++; continue; } if (b.Carries >= 0) continue; }
            t.X = q.PostX[b.Slot]; t.Z = q.PostZ[b.Slot]; t.Node = q.PostNode[b.Slot]; t.Other = -1; t.Why = Why.Ordered; t.Duty = Duty.Hold; t.Way = moving ? q.Way : 0; if (i == q.Fetcher) { t.Duty = Duty.Fetch; if (_w is not null) t.Way = RunWay(q.I, i, t.Way); /* v0.1.1 (A2): out to fill the ammo crate, down the war's maps */ continue; } if (_w is not null && Builds(i, ref b, ref t, q)) continue; if (!moving) continue;
            if (forced) { t.Duty = Duty.Fast; continue; } // forced: all run at once, nobody stops to cover the others
            var mine = (b.Slot & 1) == q.Turn; var retreat = q.Order == Order.FallBack; float dx = t.X - b.X, dz = t.Z - b.Z; if (dx * dx + dz * dz < 4) continue;
            if (q.Crowd == 0 || mine || q.Player && q.Quick && q.Inside == 0 && q.Fit * 3 >= q.Able * 2 || retreat && q.Near > 0 && CountNear(b.X, b.Z, 12, Side.Bugs) > 2 && CountNear(b.X, b.Z, 12, Side.Humans) < 5) t.Duty = retreat || q.Order == Order.Reinforce ? Duty.Fast : Duty.Go; else { t.Duty = Duty.Hold; t.X = b.X; t.Z = b.Z; t.Node = b.InTrench ? b.Node : -1; }
        }
        if (q.Fetcher >= 0 && (!_b[q.Fetcher].Able || _b[q.Fetcher].Broken)) q.Fetcher = -1;
        var walled = q.Enter >= 0 && _w is not null; // in a bunker (Build 4, item 13): bugs near the walls don't stop the runner, only bugs attacking the bunker itself (BattleSim.War.Garrison.cs)
        if (q.Fetcher < 0 && !moving && (_w is null ? _dump > 0 : CanFetch(q)) && q.Ammo < s.LowAmmo && q.Able > 2 && (walled ? RunnerMayGo(q) : _w is null ? q.Inside == 0 : !InMelee(q))) { var best = -1; var rank = int.MaxValue; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (!b.Able || b.Broken || b.Role is Role.Gunner or Role.Leader || _task[i].Duty == Duty.Help || b.Carries >= 0 || IsAlone(i)) continue; if (walled) { var r = RunnerRank(q, b); if (r < rank) { rank = r; best = i; } continue; } if (best < 0 || b.Role == Role.Assistant) best = i; } if (best >= 0) { q.Fetcher = best; _task[best].Duty = Duty.Fetch; fx.Decide(best, false, Choice.FetchAmmunition, Why.LowAmmunition, _dumpX, _dumpZ); } }
        if (moving && q.Near > 0 || forced || q.Inside > 2 || helpers >= most) return; var reach = _d.People.RescueReach;
        for (var v = 0; v < FirstBug && helpers < most; v++)
        {
            // Their own first of all, and others near by whose squad has nobody left to go.
            ref var w = ref _b[v]; if (w.Group != q.I && (_squads[w.Group].Able > 1 || (w.X - q.X) * (w.X - q.X) + (w.Z - q.Z) * (w.Z - q.Z) > 30 * 30)) continue; if (!w.Down || w.Stable || w.Act == Act.Dead || w.Carrier >= 0) continue; if (CountNear(w.X, w.Z, safe, Side.Bugs) > 0 || InDanger(w.X, w.Z) || !w.InTrench && q.Near > q.Able) continue; /* Build 5 self-care: only when it is safe (selfCare.rescueSafe, no danger on him) */ var best = -1; var bd = reach; var taken = false;
            for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (_task[i].Duty == Duty.Help && _task[i].Other == v) { taken = true; break; } if (!b.Able || b.Broken || b.Press > 0.5f || _task[i].Duty is Duty.Help or Duty.Fetch || IsAlone(i)) continue; float dx = b.X - w.X, dz = b.Z - w.Z, d = MathF.Sqrt(dx * dx + dz * dz) + (b.Role == Role.Medic ? -15 : b.Role is Role.Gunner or Role.Leader ? 14 : 0); if (d < bd) { bd = d; best = i; } }
            if (taken || best < 0) continue; helpers++; ref var t = ref _task[best]; t.Duty = Duty.Help; t.Other = v; t.Why = Why.Bleeding; if (w.InTrench) { t.X = w.X; t.Z = w.Z; t.Node = w.Node; } else { var near = best - q.First; t.X = q.PostX[near]; t.Z = q.PostZ[near]; t.Node = q.PostNode[near]; } fx.Decide(best, false, Choice.Help, Why.Bleeding, w.X, w.Z, v);
        }
    }

    /// <summary>v0.1.1 (A2, the owner): the squad is in melee with the enemy: a bug among them, or at arm's length of one of them. Its runner doesn't go then; otherwise he goes. Any thread; reads only.</summary>
    private bool InMelee(Squad q)
    {
        if (q.Inside > 0) return true; for (var i = q.First; i < q.First + q.Count; i++) { ref var b = ref _b[i]; if (b.Able && b.Threat >= 0 && _s[b.Threat].Alive && Distance(ref b, b.Threat) < 2.4f) return true; } return false;
    }

    /// <summary>Squads come first, then the gun crews, then (in a war) the trucks and workers.</summary>
    private int Infantry => _squads.Length - _tubes.Length - _gangs;

    /// <summary>The commander, once a second, from what squads tell: closes gaps, sends reserves where the line bends, orders the line back, and takes it again when it is quiet.</summary>
    private void Command()
    {
        var s = _d.Squads; var able = 0; var inside = 0; var near = 0; var second = HasSecondLine; var held = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; able += q.Able; inside += q.Inside; near += q.Near; if (q.Order == Order.Hold && q.X < FrontAt(q.Z) + 12) held += q.Able; }
        if (_front0 < 0) _front0 = Math.Max(1, held); if (near + inside > 0) { _calmSince = _tick; _fought = true; } var calm = (_tick - _calmSince) / (float)ISimView.TicksPerSecond;
        if (!_secondLine && second && held < _front0 * 0.42f && inside >= 12)
        {
            _secondLine = true; Log(0, true, Side.Humans, Choice.Withdraw, Why.LineBroken, 0, 0, held); var n = 0; for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Able > 0 && !q.Player && q.X < FrontAt(q.Z) + 25) { Give(q, Order.FallBack, NodeNear(1, 60, q.Z)); n++; } }
            return;
        }
        if (calm > s.Retake && able > 0 && _fought) { _fought = false; Spread(able); return; }
        if (_tick - _movedAt < 60) return; Squad? worst = null; var ws = s.Pressed;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q.Order != Order.Hold || q.Anchor < 0) continue; var weak = (q.Inside * 2.2f + q.Near * 0.22f + 2) / (q.Able + 1.5f) + (q.Able == 0 ? 3 : 0); float nx = _g.Node[q.Anchor].X, nz = _g.Node[q.Anchor].Y; for (var o = 0; o < Infantry; o++) { var r = _squads[o]; if (r == q || r.Able == 0 || r.Anchor < 0) continue; if (r.Order is Order.Counter or Order.Reinforce && Vector2.Distance(_g.Node[r.Anchor], new Vector2(nx, nz)) < 32) weak -= 4; else if (r.Order == Order.Hold && Vector2.Distance(_g.Node[r.Anchor], new Vector2(nx, nz)) < 9) weak -= r.Able * 0.2f; }
            if (weak > ws) { ws = weak; worst = q; }
        }
        if (worst is null) return; var node = worst.Anchor; float x = _g.Node[node].X, z = _g.Node[node].Y; Squad? help = null; var hd = 1e9f;
        for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; if (q == worst || q.Player || q.Able < 4) continue; float dx = q.X - x, dz = q.Z - z, d = MathF.Sqrt(dx * dx + dz * dz); if (q.Order != Order.Reserve) { if (q.Order != Order.Hold || q.Near > 0 || _tick - q.Quiet < 200 || q.Crowd > 4 || _tick - q.Since < 200) continue; d = d * 1.3f + 60; } if (d < hd && d < 260) { hd = d; help = q; }
        }
        if (help is null) return; _movedAt = _tick; var storm = worst.Inside >= s.Breach || worst.Able == 0; Log(help.I, true, Side.Humans, storm ? Choice.CounterAttack : Choice.Reinforce, worst.Able == 0 ? Why.LineBroken : storm ? Why.LineBent : Why.LineThin, x, z, worst.I); Give(help, storm ? Order.Counter : Order.Reinforce, node);
    }

    private float FrontAt(float z) { var n = NodeNear(0, 0, z); return n < 0 ? 0 : _g.Node[n].X; }

    /// <summary>In a lull everyone left is spread along the front line again, with one squad in five kept back.</summary>
    private void Spread(int able)
    {
        _movedAt = _tick; _secondLine = false; var live = 0; for (var k = 0; k < Infantry; k++) if (_squads[k].Able >= 2 && !_squads[k].Player) live++; if (live == 0) return; var back = live >= 6 ? Math.Max(1, live / 5) : 0; var front = live - back; var n = 0; var half = _field.SectorHalf * Math.Clamp(able / (_front0 * 1.1f), 0.45f, 1); _front0 = Math.Max(1, able * (front / (float)live)); UInt128 done = 0;
        for (; n < live; n++)
        {
            Squad? q = null; for (var k = 0; k < Infantry; k++) if ((done & UInt128.One << k) == 0 && _squads[k].Able >= 2 && !_squads[k].Player && (q is null || _squads[k].Z < q.Z)) q = _squads[k]; if (q is null) break; done |= UInt128.One << q.I;
            var isBack = back > 0 && n % Math.Max(2, live / back) == live / back / 2; var z = -half + (n + 0.5f) * 2 * half / live; if (isBack && HasSecondLine) { Give(q, Order.Reinforce, NodeNear(1, 60, z)); q.Before = Order.Reserve; Log(q.I, true, Side.Humans, Choice.Reserve, Why.Quiet, q.X, q.Z, -1); continue; }
            Give(q, q.X > FrontAt(q.Z) + 20 ? Order.Counter : Order.Reinforce, NodeNear(0, 0, z)); Log(q.I, true, Side.Humans, Choice.TakePost, Why.Quiet, FrontAt(z), z, -1);
        }
    }

    /// <summary>Guns and mortars: a target from the squads' reports, a round to find the range, then shell after shell; never near our own.</summary>
    private void Guns()
    {
        for (var k = 0; k < _tubes.Length; k++)
        {
            var t = _tubes[k]; var held = t.Hold; t.Hold = 0; /* v0.1.6 (crews): kept only while the crew go on making ready */ if (_batteries[t.Mortar ? 1 : 0].Player || GunPacked(k)) continue; /* v0.1.2 (artillery W2): a gun packed for the road doesn't fire */ var crew = 0; var gunner = -1; for (var i = t.First; i < t.First + t.Count; i++) if (_b[i].Able && !_b[i].Broken) { crew++; if (gunner < 0) gunner = i; } /* v0.3.1 (plan 05 H3): a crewman who ran is no gunner */
            // v0.1.2 (B1 2.9, the owner q4): the rules' own guns no longer snap round: laid on a target, they turn at the crew's rate and fire once on the bearing.
            if (t.Busy && crew >= 2 && t.Left > 0) { var want = MathF.Atan2(t.AimX + t.OffX - t.X, t.AimZ + t.OffZ - t.Z); t.Yaw = Turn(t.Yaw, want, GunTurn(crew, t.Count) * Dt); _places[k].Yaw = t.Yaw; }
            t.Cool -= Dt; if (t.Cool > 0 || t.Rounds <= 0) { if (t.Rounds <= 0) t.Busy = false; continue; } if (crew < 2) { t.Busy = false; continue; }
            var d = t.Mortar ? _d.Mortar : _d.Howitzer; if (!t.Busy || t.Left <= 0) { t.Busy = false; if ((_tick + k * 7) % 30 != 0) continue; if (!Aim(t, d, gunner)) continue; }
            if (!Safe(t.AimX, t.AimZ, d.Clear * (t.Left > 0 && t.Ranged >= 2 ? 0.85f : 1) + MathF.Abs(t.OffX) * 0.4f)) { Log(_b[gunner].Id, false, Side.Humans, Choice.CheckFire, Why.FriendsTooNear, t.AimX, t.AimZ, -1); t.Busy = false; t.Cool = 2; continue; }
            if (MathF.Abs(Angle(t.Yaw, MathF.Atan2(t.AimX + t.OffX - t.X, t.AimZ + t.OffZ - t.Z))) > OnBearing) { t.Cool = 0; continue; } // still turning onto it
            var ready = _d.GunCrew.Ready; if (ready > 0 && (t.Hold = held + Dt) < ready) continue; t.Hold = 0; // v0.1.6 (crews): the crew make ready (the lanyard pulled, heads down), then it fires
            // v0.1.2 (B8, the owner q29/q31): settled plus the drift of the range, never past fire.sure of it.
            float ax = t.AimX + t.OffX, az = t.AimZ + t.OffZ, sigma = Drift(d.Settled, d.PerKm, MathF.Sqrt((ax - t.X) * (ax - t.X) + (az - t.Z) * (az - t.Z))); var off = Scatter(ref _dice, sigma, ShellSure * sigma);
            var x = ax + off.X; var z = az + off.Y; t.Rounds--; t.Left--; t.ShotAt = _tick; /* v0.1.6 (crews) */ _places[k].Busy = 1; _places[k].Full = t.Rounds / (float)d.Rounds; var up = t.Mortar ? 1.3f : 0.8f; var dir = Vector3.Normalize(new Vector3(x - t.X, up * MathF.Sqrt((x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z)), z - t.Z));
            _h.Add(new Happening(HappeningKind.Shot, 0.5f, _b[gunner].Id, -1, (ushort)(t.Mortar ? 4 : 3), t.X + dir.X, t.Z + dir.Z, 1.6f, dir, d.Calibre)); Launch(t.Mortar ? Mortar : Howitzer, x, z, d.Fly * _dice.Range(0.95f, 1.05f), gunner, 0, Muzzle(t.Mortar ? Mortar : Howitzer));
            if (t.Ranged < 2) { t.Ranged++; t.Cool = d.Reload * 1.2f; if ((_g.Seen(x, z) & Eyes()) != 0) { t.OffX *= 0.35f; t.OffZ *= 0.35f; if (t.Ranged == 2) { t.SpotX = t.AimX; t.SpotZ = t.AimZ; t.Error = d.Settled; Log(_b[gunner].Id, false, Side.Humans, Choice.FireForEffect, Why.OnTarget, t.AimX, t.AimZ, t.Left); } } } else t.Cool = d.Reload * _dice.Range(0.85f, 1.2f);
            t.Cool = MathF.Max(0, t.Cool - ready); // v0.1.6 (crews): the making ready is part of the reload
        }
        Tally.ShellsLeft = 0; foreach (var t in _tubes) Tally.ShellsLeft += t.Rounds;
    }

    /// <summary>A squad's bit in what every square says of who sees it; none for one without a lookout (-1), as a shift past 127 would wrap round onto another squad's.</summary>
    private static UInt128 EyeBit(Squad q) => (uint)q.Lookout < MostEyes ? UInt128.One << q.Lookout : 0;
    private UInt128 Eyes() { UInt128 m = 0; for (var k = 0; k < Infantry; k++) if (_squads[k].Able > 0 && !_squads[k].Away) m |= EyeBit(_squads[k]); return m; }
    private bool Safe(float x, float z, float clear) { for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (q.Able == 0) continue; float dx = q.X - x, dz = q.Z - z; if (dx * dx + dz * dz < clear * clear) return false; } return true; }

    private bool Aim(Tube t, BattleData.Tube d, int gunner)
    {
        var best = 0f; Spot spot = default; for (var k = 0; k < Infantry; k++)
        {
            var q = _squads[k]; for (var n = 0; n < q.ToldN; n++)
            {
                var r = q.Told[n]; if (r.Count < (t.Mortar ? 5 : 8)) continue; float dx = r.X - t.X, dz = r.Z - t.Z; if (dx * dx + dz * dz < d.Least * d.Least || _w is not null && dx * dx + dz * dz > d.Reach * d.Reach) continue; var score = (float)r.Count; var (ax, az) = Ahead(r, d); if (!Safe(ax, az, d.Clear)) continue;
                var shift = MathF.Sqrt((ax - t.SpotX) * (ax - t.SpotX) + (az - t.SpotZ) * (az - t.SpotZ)); score *= t.Error >= 0 && shift < 45 ? 1.3f : 1; score = Shared(score, ax, az, t, null, -1); /* v0.1.6 (item 4): shared out with our other guns */ if (score > best) { best = score; spot = r; }
            }
        }
        if (best <= 0) return false; var (x, z) = Ahead(spot, d); var from = MathF.Sqrt((x - t.SpotX) * (x - t.SpotX) + (z - t.SpotZ) * (z - t.SpotZ)); var known = t.Error >= 0 && from < 70; var error = known ? d.Settled * 0.6f + from * 0.14f : Drift(d.Error, d.PerKm, MathF.Sqrt((x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z))); /* v0.1.2 (B8, q29): the computer's guns drift with range too */ t.AimX = x; t.AimZ = z; t.OffX = Bell(ref _dice) * error; t.OffZ = Bell(ref _dice) * error; t.Ranged = known ? 2 : 0; t.Left = t.Mortar ? 6 : 4; t.Busy = true;
        Log(_b[gunner].Id, false, Side.Humans, known ? Choice.Shift : Choice.Range, known ? Why.OnTarget : Why.NewTarget, x, z, (int)best); return true;
    }

    /// <summary>Build 5 (item 4, select W1): a trench line given to a rifle squad by its Trench button. Its own engineer digs it with his mates beside him (BattleSim.War.Build.cs,
    /// MateDigs); the squad (or each rifle squad of its band that has an engineer) walks to the line's middle and holds there. False: no rifle squad with an engineer was given it.</summary>
    private bool SquadDigs(int group, Structure s)
    {
        if (_w is null || (uint)group >= (uint)Infantry) return false; var head = _squads[group].Band; var any = false;
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; if (k != group && (head < 0 || q.Band != head) || q.Trade != Trade.Soldiers || q.Truck >= 0 || EngineerOf(q) < 0) continue; q.Site = s.Number; q.SiteAt = s.Slot; any = true; }
        if (!any) return false; s.Why = "Waiting for the squad's engineer"; GiveAny(new Dirtside.Sim.Order(OrderKind.Move, group, s.X, s.Z)); return true;
    }

    /// <summary>v0.1.6 (item 4, the owner: "It should intelligently distribute targets among other artillery guns within range of it this way on average shots are spread more"):
    /// what a crowd is worth to a gun that chooses its own target, once our guns already shelling near it are counted: its worth over (1 + fire.shareWeight x those guns within
    /// fire.shareNear metres). So each gun prefers a crowd the others are not on, and a big crowd still draws a second gun before a small one gets the first. A gun the player
    /// gave a target keeps it (it never chooses); its shells still count here. Self: the gun asking (a pit, a battery, or a vehicle's ride), never counted.</summary>
    private float Shared(float worth, float x, float z, Tube? self, Battery? selfBattery, int selfRide) => worth / (1 + MathF.Max(0, _d.Fire.ShareWeight) * Shelling(x, z, self, selfBattery, selfRide));

    /// <summary>v0.1.6 (item 4): our guns shelling within fire.shareNear metres of x, z now: pits laid on a target of their own, a player's battery block (each of its guns), and howitzer
    /// tanks and Sowers on a fire mission. Reads only; nothing allocated.</summary>
    private float Shelling(float x, float z, Tube? self, Battery? selfBattery, int selfRide)
    {
        var near = _d.Fire.ShareNear; if (near <= 0) return 0; var r2 = near * near; var n = 0f;
        foreach (var o in _tubes) if (o != self && !o.Missing && o.Busy && o.Left > 0 && (o.AimX - x) * (o.AimX - x) + (o.AimZ - z) * (o.AimZ - z) < r2) n++;
        foreach (var y in _batteries) if (y != selfBattery && y.Player && y.Firing && (y.Plan.Mid.X - x) * (y.Plan.Mid.X - x) + (y.Plan.Mid.Y - z) * (y.Plan.Mid.Y - z) < r2) n += y.Plan.Guns;
        if (_w is not { } w) return n;
        for (var k = 0; k < w.Rides.Length; k++) { ref readonly var r = ref w.Rides[k]; if (k == selfRide || r.Lift == Lift.None || !r.Mission || !(r.GunTank || r.Armed) || !float.IsFinite(r.AimX + r.AimZ)) continue; if ((r.AimX - x) * (r.AimX - x) + (r.AimZ - z) * (r.AimZ - z) < r2) n++; }
        return n;
    }

    /// <summary>Where a reported crowd will be when the shell arrives.</summary>
    private static (float, float) Ahead(in Spot r, BattleData.Tube d) { var t = d.Fly + 3.5f; float x = r.VX * t, z = r.VZ * t, l = MathF.Sqrt(x * x + z * z); if (l > 34) { x *= 34 / l; z *= 34 / l; } return (r.X + x, r.Z + z); }
}
