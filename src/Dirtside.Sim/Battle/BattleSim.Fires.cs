using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// The player's guns: a block drawn on the ground, the whole first salvo at once, the next ones better if somebody watches. docs/design/ARTILLERY.md 2, 6 and 8, step A.
public sealed partial class BattleSim
{
    private const byte SmokeShell = 6, BugHe = 9; /* BugHe: the Glue bug's HE grenade, a blast of its own number so that counts can tell it */ private readonly Battery[] _batteries; private readonly Cloud[] _clouds = new Cloud[128]; private int _cloudN;
    /// <summary>Fires a Flame bug left, and (Build 5) the fires each of the Sower's rockets leaves: where, how far they reach, until when, and how hot (a second). Six Sowers
    /// rippling together leave 96 at once; past the end a new fire takes the place of the one that goes out first (counted in <see cref="FiresLost"/>).</summary>
    private readonly Blaze[] _fires = new Blaze[256]; private int _fireN;
    /// <summary>Fires that found the list full and took the place of the one nearest its end (for checks).</summary>
    public int FiresLost { get; private set; }
    /// <summary>Fires burning now (for checks).</summary>
    public int FiresBurning => _fireN;

    private Battery[] MakeBatteries()
    {
        var big = 0; foreach (var t in _tubes) if (!t.Mortar) big++; if (_tubes.Length == 0) return [];
        return [new Battery { First = 0, Count = big }, new Battery { Mortar = true, First = big, Count = _tubes.Length - big }];
    }

    private BattleData.Tube KindOf(Battery y) => y.Mortar ? _d.Mortar : _d.Howitzer;
    private int Crewed(Tube t, out int gunner) { var crew = 0; gunner = -1; for (var i = t.First; i < t.First + t.Count; i++) if (_b[i].Able && !_b[i].Broken) { crew++; if (gunner < 0) gunner = i; } return crew; } // v0.3.1 (plan 05 H3 step 6): a crewman who broke and ran works no gun, the player's fire missions too

    private void GiveGuns(Battery y, in Told o)
    {
        switch (o.Kind)
        {
            case OrderKind.Fire or OrderKind.Smoke:
            {
                var plan = Lay(y, o, y.Next); if (!plan.Can) return; if (!y.Player) Take(y); y.Kept = false; /* v0.3.9 (v039-upkeep): once this shoot is over the guns find their own targets again */ y.Plan = plan; y.Next.AsSpan(0, plan.Guns).CopyTo(y.Stake); y.Firing = true; y.Smoke = o.Kind == OrderKind.Smoke; y.Salvo = y.Watched = 0; y.Shot = false; y.Seen = Watched(plan.Mid.X, plan.Mid.Y);
                y.Salvos = Salvos(o.What); y.From = _tick * Dt; y.Down = 0; y.Land = y.From + plan.Wait + plan.Flight; Array.Clear(y.Fired); Log(_b[_tubes[y.First].First].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, plan.Mid.X, plan.Mid.Y, plan.Guns);
                y.Mode = 0; y.Accepted = o.Force; y.Waiting = false; break; // v0.3.2 (v032-guns, G04): a Field; a Hold laid before waits under it and comes back when it is over (FireEnded)
            }
            case OrderKind.FireHold: HoldOrder(y, o); break; // v0.3.2 (v032-guns, G04): BattleSim.War.Guns032.cs
            case OrderKind.FireWalk: WalkOrder(y, o); break;
            case OrderKind.Hold when _w is not null: if (!y.Player) Take(y); y.Kept = true; LiftHold(y); break; // in a war: this shoot is finished, then they start none by themselves (CONTROLS.md); v0.3.2: a Hold line is lifted too
            case OrderKind.Cease or OrderKind.Hold: if (!y.Player) Take(y); y.Kept = true; y.Firing = false; LiftHold(y); y.Mode = 0; break;
            case OrderKind.Stop: if (!y.Player) Take(y); y.Firing = false; LiftHold(y); y.Mode = 0; GunsFree(y); break; // v0.3.9 (v039-upkeep): they stop at once, then find their own targets again
            case OrderKind.Auto: y.Player = y.Firing = y.Kept = false; LiftHold(y); y.Mode = 0; for (var i = y.First; i < y.First + y.Count; i++) { _tubes[i].Busy = false; _tubes[i].Left = 0; _tubes[i].Error = -1; } break;
        }
    }

    /// <summary>v0.3.9 (v039-upkeep): the guns are their own again (Guns, BattleSim.Squads.cs): nothing laid, so each finds its range anew. Not the one in the player's hands.</summary>
    private void GunsFree(Battery y) { y.Player = y.Kept = false; for (var i = y.First; i < y.First + y.Count; i++) { if (SteeredTube(i)) continue; _tubes[i].Busy = false; _tubes[i].Left = 0; _tubes[i].Error = -1; } }
    private void Take(Battery y) { y.Player = true; for (var i = y.First; i < y.First + y.Count; i++) { _tubes[i].Busy = false; _tubes[i].Left = 0; } }
    private int Salvos(int size) => size switch { (int)FireSize.Short => Math.Max(1, _d.Fire.Short), (int)FireSize.Full => Math.Max(1, _d.Fire.Full), _ => int.MaxValue };

    /// <summary>Turns a drawn line into a block these guns can fill, drawn to a seen crowd close by, with a stake for each gun.</summary>
    private FirePlan Lay(Battery y, in Told o, Span<Vector2> stakes)
    {
        var d = KindOf(y); var f = _d.Fire; var p = new FirePlan { Why = "", Along = new Vector2(0, 1) }; var guns = new Vector2(); var loaded = false; var atOnce = On(CheatKind.ArtilleryNow); for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (Crewed(t, out _) < 2 || GunPacked(i) || SteeredTube(i)) continue; /* v0.1.2 (artillery W2): a gun packed up for the road doesn't fire; v0.3.2 (v032-guns, G06): nor one in the player's hands */ p.Guns++; guns += new Vector2(t.X, t.Z); loaded |= t.Rounds > 0 || atOnce; p.Wait = MathF.Max(p.Wait, t.Cool); }
        if (p.Guns == 0) { p.Why = "Nobody at the guns"; return p; } p.Guns = Math.Min(p.Guns, stakes.Length); guns /= p.Guns; p.Wait = atOnce ? 0 : MathF.Max(p.Wait, f.Lay); var smoke = o.Kind == OrderKind.Smoke;
        Vector2 a = new(o.X, o.Z), b = new(o.ToX, o.ToZ), line = b - a; var drag = line.Length(); p.Mid = (a + b) / 2; var far = p.Mid - guns; var out_ = far.Length(); var area = p.Guns * MathF.Max(1, d.FieldM2); var wall = p.Guns * MathF.Max(1, d.SmokeWall);
        if (drag < f.Click) { p.Along = out_ > 1 ? new Vector2(-far.Y, far.X) / out_ : p.Along; p.Wide = smoke ? wall : f.Shape * MathF.Sqrt(area); } else { p.Along = line / drag; p.Wide = smoke ? MathF.Min(drag, wall) : Math.Clamp(drag, MathF.Sqrt(area) / f.Shape, MathF.Max(MathF.Sqrt(area), area / MathF.Max(1, d.Thinnest))); }
        p.Click = drag < f.Click; p.Deep = smoke ? 0 : area / p.Wide; p.Rows = smoke ? 1 : Math.Clamp((int)MathF.Round(MathF.Sqrt(p.Guns * p.Deep / p.Wide)), 1, p.Guns); if (!smoke && o.Kind != OrderKind.FireHold) p.Mid = Snap(p, d, guns, GunMark(y, p, GunLoose(y, false, PatchSeen(p), 0))); /* v0.3.2 (v032-guns, G04): a Hold line stays where it was drawn */
        var edge = _g.Half - 2; p.Mid = Vector2.Clamp(p.Mid, new Vector2(-edge), new Vector2(edge)); out_ = Vector2.Distance(p.Mid, guns); p.Flight = atOnce ? 0.5f : d.Arc * MathF.Sqrt(out_ + p.Wide * 0.5f);
        if (!atOnce) for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; var crew = Crewed(t, out _); if (crew < 2 || GunPacked(i) || SteeredTube(i)) continue; p.Wait = MathF.Max(p.Wait, MathF.Abs(Angle(t.Yaw, MathF.Atan2(p.Mid.X - t.X, p.Mid.Y - t.Z))) / MathF.Max(0.01f, GunTurn(crew, t.Count))); } // v0.1.2 (B1 2.9): the guns turn first, slower short of crew
        if (out_ < d.Least && !atOnce) p.Why = "Too near the guns"; else if (_w is not null && out_ > d.Reach && !atOnce) p.Why = "Too far"; else if (!loaded) p.Why = "No shells"; Stakes(p, 0, stakes); return p;
    }

    /// <summary>One stake in the middle of each gun's share. Later salvos move all of them by a part of a share, to fill the gaps.</summary>
    private static void Stakes(in FirePlan p, int salvo, Span<Vector2> into)
    {
        var across = new Vector2(-p.Along.Y, p.Along.X); (float A, float D) by = (salvo % 5) switch { 1 => (-0.25f, -0.25f), 2 => (0.25f, 0.25f), 3 => (0.25f, -0.25f), 4 => (-0.25f, 0.25f), _ => (0, 0) }; var n = 0;
        for (var r = 0; r < p.Rows; r++) { var row = p.Guns * (r + 1) / p.Rows - p.Guns * r / p.Rows; for (var c = 0; c < row; c++) into[n++] = p.Mid + p.Along * (((c + 0.5f + by.A) / row - 0.5f) * p.Wide) + across * (((r + 0.5f + by.D) / p.Rows - 0.5f) * p.Deep); }
    }

    /// <summary>A crowd somebody reported pulls the block onto where it will be, unless that puts more of ours inside.</summary>
    private Vector2 Snap(in FirePlan p, BattleData.Tube d, Vector2 guns, in LandMark mark)
    {
        var f = _d.Fire; var best = 0f; var to = p.Mid; var t = p.Wait + d.Arc * MathF.Sqrt(Vector2.Distance(p.Mid, guns));
        for (var k = 0; k < Infantry; k++) { var q = _squads[k]; for (var n = 0; n < q.ToldN; n++) { var r = q.Told[n]; if (r.Bodies < d.SnapCrowd) continue; var v = new Vector2(r.VX, r.VZ) * t; var l = v.Length(); if (l > 34) v *= 34 / l; var at = new Vector2(r.X, r.Z) + v; var away = Vector2.Distance(at, p.Mid); if (away >= f.SnapNone) continue; var score = r.Bodies * (1.2f - away / MathF.Max(1, f.SnapNone)); if (score > best) { best = score; to = at; } } }
        if (best <= 0) return p.Mid; var off = Vector2.Distance(to, p.Mid); var pull = off <= f.SnapFull ? 1 : 1 - (off - f.SnapFull) / MathF.Max(0.1f, f.SnapNone - f.SnapFull); var moved = mark with { Mid = Vector2.Lerp(p.Mid, to, pull) }; /* v0.1.2 (B8): the mark rebuilt for the moved patch, so the counts never test a stale one */ return Inside(moved, d.Danger, Side.Humans) > Inside(mark, d.Danger, Side.Humans) ? p.Mid : moved.Mid;
    }

    /// <summary>v0.3.10 (v0310-lift, v0310-strike): he flies over it: nothing that lands there reaches him. Not one aboard an aircraft that stands on the ground or hangs over its ropes: he is in danger like anybody there.
    /// The same test for what the line shows (Inside) and for what the crew plan by (LooksAt, CrewWay).</summary>
    private bool FlyingOver(in Body b) => b.Where == WhereIs.Aircraft && CraftAt(b.Within) is var k and >= 0 && Aloft(_craft[k]) && _craft[k].Doing != CraftDoing.Ropes;

    /// <summary>How many of a side are in the landing patch or within extra metres of its edge (v0.1.2, B8: the mark's own <see cref="LandMark.Holds"/>, the test the picture's halos use too).
    /// Of the enemy, only those somebody sees.</summary>
    private int Inside(in LandMark m, float extra, Side side)
    {
        var n = 0; var bugs = side == Side.Bugs; for (var i = bugs ? FirstBug : 0; i < (bugs ? _b.Length : FirstBug); i++) { ref var b = ref _b[i]; if (!b.Alive || b.Gone) continue; if (FlyingOver(b)) continue; if (!m.Holds(new Vector2(b.X, b.Z), extra)) continue; if (!bugs || Watched(b.X, b.Z)) n++; }
        return n;
    }

    public FireGuess Guess(in Told fire)
    {
        if (GunTankOf(fire.Group) is >= 0 and var tank) return float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ) ? GunTankGuess(tank, fire) : new FireGuess(false, "Nowhere", 0, 0, 0, 0, 0, 0, false, 0, 0); // a howitzer tank (BattleSim.War.GunTank.cs)
        if (SowerOf(fire.Group) is >= 0 and var sower) return float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ) ? SowerGuess(sower, fire) : new FireGuess(false, "Nowhere", 0, 0, 0, 0, 0, 0, false, 0, 0); // the Sower (BattleSim.War.Armed.cs)
        if (ThatchOf(fire.Group) >= 0) return ThatchGuess(); // v0.3.4 (v034-thatch): it fires only at flyers (War/BattleSim.War.Thatch.cs)
        if (OxOf(fire.Group) is >= 0 and var ox) return float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ) ? OxGuess(ox, fire) : new FireGuess(false, "Nowhere", 0, 0, 0, 0, 0, 0, false, 0, 0); // v0.1.2 (armour W4): the Ox (BattleSim.War.Tank.cs)
        if (fire.Group < Infantry || fire.Group >= Infantry + _batteries.Length) return new FireGuess(false, "Only guns can do that", 0, 0, 0, 0, 0, 0, false, 0, 0); if (!float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ)) return new FireGuess(false, "Nowhere", 0, 0, 0, 0, 0, 0, false, 0, 0);
        if (fire.Kind == OrderKind.FireWalk) return WalkGuess(_batteries[fire.Group - Infantry], fire); // v0.3.2 (v032-guns, G04): BattleSim.War.Guns032.cs
        var y = _batteries[fire.Group - Infantry]; var d = KindOf(y); Span<Vector2> at = stackalloc Vector2[16]; var p = Lay(y, fire, at); var left = 0; var shells = 0; var salvos = fire.Kind == OrderKind.FireHold ? Math.Max(1, _d.Hold.Quick) : Salvos(fire.What); for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; left += t.Rounds; if (Crewed(t, out _) >= 2) shells += Math.Min(salvos, t.Rounds); }
        var seen = p.Guns > 0 && PatchSeen(p); var smoke = fire.Kind == OrderKind.Smoke; var loose = GunLoose(y, smoke, seen, 0); var mark = p.Guns == 0 ? default : GunMark(y, p, loose); var spread = Drift(loose, d.PerKm, p.Guns == 0 ? 0 : FarthestGun(y, p.Mid));
        return new FireGuess(p.Can, p.Why, p.Wait + p.Flight, spread, shells, left, p.Guns == 0 || !seen ? 0 : Inside(mark, 0, Side.Bugs) /* v0.1.3 (#19): seen there only where the place is seen */, smoke || p.Guns == 0 ? 0 : Inside(mark, d.Danger, Side.Humans), seen, p.Deep, p.Wide, mark, smoke ? 0 : d.Danger);
    }

    public int CopyStakes(in Told fire, Span<Vector2> into, out FireNow block)
    {
        block = default; if (SowerOf(fire.Group) is >= 0 and var sower && float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ) && into.Length > 0) { into[0] = new Vector2((fire.X + fire.ToX) / 2, (fire.Z + fire.ToZ) / 2); block = new FireNow(true, false, Watched(into[0].X, into[0].Y), fire.X, fire.Z, fire.ToX, fire.ToZ, 0, 0, 1, -1, SowerMark(sower, fire.X, fire.Z, fire.ToX, fire.ToZ)); if (fire.Kind == OrderKind.FireHold) block = SowerHoldBlock(sower, fire, block); return 1; } // the Sower: its spot or the line it walks; v0.3.2: a Hold's trip line
        if (GunTankOf(fire.Group) is >= 0 and var tank && float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ) && into.Length > 0) { var (x, z) = FireSpot(fire); into[0] = new Vector2(x, z); block = new FireNow(true, false, Watched(x, z), x, z, x, z, 0, 0, 1, Salvos(fire.What) == int.MaxValue ? -1 : Salvos(fire.What), GunTankMark(tank, x, z)); if (fire.Kind == OrderKind.FireHold) block = GunTankHoldBlock(tank, x, z, block); return 1; }
        if (fire.Group < Infantry || fire.Group >= Infantry + _batteries.Length || !float.IsFinite(fire.X + fire.Z + fire.ToX + fire.ToZ)) return 0; var y = _batteries[fire.Group - Infantry]; if (fire.Kind == OrderKind.FireWalk) return WalkStakes(y, fire, into, out block); /* v0.3.2 (v032-guns, G04) */ Span<Vector2> at = stackalloc Vector2[16]; var p = Lay(y, fire, at); if (p.Guns == 0) return 0; var n = Math.Min(p.Guns, into.Length); at[..n].CopyTo(into);
        var smoke = fire.Kind == OrderKind.Smoke; var seen = PatchSeen(p); block = Block(p, smoke, seen, p.Wait + p.Flight, p.Wait + p.Flight, Salvos(fire.What), GunMark(y, p, GunLoose(y, smoke, seen, 0))); if (fire.Kind == OrderKind.FireHold) block = HoldBlock(y, p, block); return n;
    }

    private static FireNow Block(in FirePlan p, bool smoke, bool seen, float lands, float of, int left, in LandMark mark) { var a = p.Mid - p.Along * (p.Wide / 2); var b = p.Mid + p.Along * (p.Wide / 2); return new FireNow(true, smoke, seen, a.X, a.Y, b.X, b.Y, p.Deep, MathF.Max(0, lands), MathF.Max(0.1f, of), left, mark); }

    public FireNow Firing(int group)
    {
        if (GunTankOf(group) is >= 0 and var tank) return GunTankFiring(tank);
        if (SowerOf(group) is >= 0 and var sower) return SowerFiring(sower);
        if (OxOf(group) is >= 0 and var ox) return OxFireNow(ox); // v0.1.2 (armour W4)
        if (group < Infantry || group >= Infantry + _batteries.Length) return default; if (!_batteries[group - Infantry].Firing) return _batteries[group - Infantry].Mode == 1 ? HoldLaidNow(_batteries[group - Infantry]) : default; /* v0.3.2 (v032-guns, G04): a laid Hold line is busy: its block and trip line show */ var y = _batteries[group - Infantry]; var now = _tick * Dt; var air = y.Down > now; var (land, from) = air ? (y.Down, y.DownFrom) : (y.Land, y.From);
        return FiringMore(y, Block(y.Plan, y.Smoke, y.Seen, land - now, land - from, y.Salvos == int.MaxValue || y.Mode == 1 ? -1 : y.Salvos - y.Salvo + (air ? 1 : 0), GunMark(y, y.Plan, FiringLoose(y, air))));
    }

    /// <summary>The player's guns: each fires so that its shell lands with the others. The next salvo is loaded while the last is in the air.</summary>
    private void Batteries()
    {
        StepSteer(); // Build 4: the player's hands, before anybody moves (BattleSim.Steer.cs)
        StepGunMoves(); // v0.1.2 (artillery W2): guns packed up, dragged, towed and set up (War/BattleSim.War.Tow.cs)
        var now = _tick * Dt; var f = _d.Fire; var atOnce = On(CheatKind.ArtilleryNow); var ready = atOnce ? 0 : _d.GunCrew.Ready; /* v0.1.6 (crews): the crew make ready before each shot */ foreach (var y in _batteries)
        {
            if (!y.Player) continue; var d = KindOf(y);
            if (y.Mode == 1 && !y.Firing) { HoldLaid(y, d, now, ready, atOnce); continue; } // v0.3.2 (v032-guns, G04): laid on a Hold line: no shell until a seen bug crosses the trip line (BattleSim.War.Guns032.cs)
            if (y.Mode != 0 && GunsWait(y, d, now, ready)) continue; // v0.3.2: a tripped Hold lays again when it is quiet; a Hold or a Walk waits while ours stand in its next salvo's edge
            var done = y.Firing && y.Salvo >= y.Salvos; if (done && now >= y.Down) { y.Firing = done = false; FireEnded(y); /* v0.3.2: a Hold laid before comes back */ if (!y.Kept && y.Mode == 0 && !y.HasHold) GunsFree(y); /* v0.3.9 (v039-upkeep): back to their own targets, unless told Hold */ } var waiting = false; var slot = 0; var rounds = 0;
            for (var n = 0; n < y.Count; n++)
            {
                if (SteeredTube(y.First + n)) continue; /* v0.3.2 (v032-guns, G06): a gun in the player's hands is his (BattleSim.War.HandGuns.cs) */ var t = _tubes[y.First + n]; ref var place = ref _places[y.First + n]; var held = t.Hold; t.Hold = 0; t.Cool = MathF.Max(0, t.Cool - Dt); if (f.Resupply > 0 && _w is null && t.Rounds < d.Rounds && (y.Supply[n] += Dt) >= f.Resupply) { y.Supply[n] = 0; t.Rounds++; place.Full = t.Rounds / (float)d.Rounds; }
                var crew = Crewed(t, out var gunner); t.Busy = y.Firing && crew >= 2 && !GunPacked(y.First + n); place.Busy = t.Busy ? 1 : 0; if (!t.Busy) continue; rounds += t.Rounds; if (done) continue; var stake = y.Stake[slot++ % y.Plan.Guns]; if (y.Fired[n]) continue;
                float dx = stake.X - t.X, dz = stake.Y - t.Z, far = MathF.Sqrt(dx * dx + dz * dz), flight = atOnce ? 0.5f : d.Arc * MathF.Sqrt(far); var bearing = MathF.Atan2(dx, dz); place.Yaw = t.Yaw = Turn(t.Yaw, bearing, GunTurn(crew, t.Count) * Dt); // v0.1.2 (B1 2.9): slower short of crew
                if (now + flight + ready < y.Land || t.Cool > 0.1f || !atOnce && MathF.Abs(Angle(t.Yaw, bearing)) > OnBearing) { waiting = true; continue; } // v0.1.2: it fires only once it is on the bearing
                if (t.Rounds > 0 && ready > 0 && (t.Hold = held + Dt) < ready) { waiting = true; continue; } t.Hold = 0; // v0.1.6 (crews): the crew make ready (the lanyard pulled, heads down), then it fires; begun that much sooner, so the shell still lands on time
                y.Fired[n] = true; if (t.Rounds <= 0) continue; if (!y.Shot) { y.Shot = true; y.Seen = PatchSeen(y.Plan); } var loose = GunLoose(y, y.Smoke, y.Seen, y.Watched); _salvoLoose[y.Mortar ? 1 : 0] = loose;
                // v0.1.2 (B8, the owner q29/q31): the miss grows with the range the shell flies (real drift), and never passes the mark's edge (fire.sure sigma of it).
                var sigma = Drift(loose, d.PerKm, far); var off = Scatter(ref _dice, sigma, ShellSure * sigma); var edge = _g.Half - 2; var x = Math.Clamp(stake.X + off.X, -edge, edge); var z = Math.Clamp(stake.Y + off.Y, -edge, edge);
                if (!GunMark(y, y.Plan, loose).Holds(new Vector2(x, z), 0.01f)) MarkMisses++; // for the checks: a shell outside the mark the player sees would be a lie
                t.Rounds--; t.Cool = MathF.Max(0, d.Reload - ready); /* v0.1.6 (crews): the making ready is part of the reload */ t.ShotAt = _tick; /* v0.1.6 (crews) */ place.Full = t.Rounds / (float)d.Rounds; var dir = Vector3.Normalize(new Vector3(dx, (y.Mortar ? 1.3f : 0.8f) * far, dz)); _h.Add(new Happening(HappeningKind.Shot, _dice.Unit(), _b[gunner].Id, -1, (ushort)(y.Mortar ? 4 : 3), t.X + dir.X, t.Z + dir.Z, 1.6f, dir, d.Calibre));
                Launch(y.Smoke ? SmokeShell : y.Mortar ? Mortar : Howitzer, x, z, MathF.Max(0.5f, MathF.Max(y.Land - now, flight * 0.9f) + _dice.Range(-0.5f, 0.5f) * f.Within), gunner, y.Smoke ? d.SmokeWall : 0, Muzzle(y.Smoke ? SmokeShell : y.Mortar ? Mortar : Howitzer));
            }
            if (!y.Firing || waiting || done) continue; if (slot == 0 || rounds == 0 && (f.Resupply <= 0 || _w is not null)) { y.Salvo = y.Salvos; if (!y.Shot) y.Down = now; else { y.Down = y.Land; y.DownFrom = y.From; _airLoose[y.Mortar ? 1 : 0] = _salvoLoose[y.Mortar ? 1 : 0]; } continue; }
            // Everybody has fired. The second salvo waits for what the lookout says of the first, if there is one; the others come as fast as the guns are loaded.
            if (!y.Shot) { y.Land = now + (atOnce ? 1 : d.Reload); Array.Clear(y.Fired); continue; } var told = y.Seen && !y.Smoke; if (told) y.Watched++; y.Salvo++; y.Down = y.Land; y.DownFrom = y.From; y.From = y.Land; _airLoose[y.Mortar ? 1 : 0] = _salvoLoose[y.Mortar ? 1 : 0];
            if (y.Mode == 1 && y.Salvo >= y.Salvos) y.Salvos++; // v0.3.2 (v032-guns, G04): a tripped Hold fires on while bugs cross; GunsWait lays it again when it is quiet
            if (y.Mode == 2 && y.Salvo < y.Salvos && y.Salvo % Math.Max(1, _d.Walk.Shells) == 0) { WalkStep(y, d, atOnce); continue; } // v0.3.2: a Walk's step is done: the line steps forward
            if (y.Salvo >= y.Salvos) continue;
            y.Land += atOnce ? 1 : y.Mode == 1 && y.Salvo >= Math.Max(1, _d.Hold.Quick) ? MathF.Max(d.Reload, _d.Hold.Every) : y.Smoke ? MathF.Max(_d.Smoke.Again, d.Reload) : told && y.Watched == 1 ? f.Answer + y.Plan.Flight : d.Reload; y.Shot = false; Array.Clear(y.Fired); Stakes(y.Plan, y.Smoke ? 0 : y.Salvo, y.Stake);
        }
    }

    /// <summary>A cloud where a smoke shell or a bug grenade landed (f.At: metres across). Kind 0 smoke, which blinds both sides; 1 gas, which doesn't blind but puts our men to sleep (<see cref="Gassing"/>).</summary>
    private void Puff(in Flying f, float at, float seconds, byte kind = 0)
    {
        var now = _tick * Dt; var wide = MathF.Max(0.5f, f.At); var last = (ushort)Math.Clamp(seconds, 1, 600);
        if (kind == 0) _h.Add(new Happening(HappeningKind.Smoke, at, -1, _b[f.By].Id, last, f.X, f.Z, 0.3f, default, wide)); else _h.Add(new Happening(HappeningKind.Gas, at, -1, _b[f.By].Id, last, f.X, f.Z, 0.1f, default, wide * 0.5f));
        Air(now); if (_cloudN < _clouds.Length) _clouds[_cloudN++] = new Cloud { X = f.X, Z = f.Z, R = kind == 0 ? wide * 0.6f : wide * 0.5f, From = now, Until = now + seconds, Kind = kind };
    }

    /// <summary>Spent clouds and burnt-out fires leave the lists.</summary>
    private void Air(float now)
    {
        var keep = 0; for (var i = 0; i < _cloudN; i++) if (_clouds[i].Until > now) _clouds[keep++] = _clouds[i]; _cloudN = keep;
        keep = 0; for (var i = 0; i < _fireN; i++) if (_fires[i].Until > now) _fires[keep++] = _fires[i]; _fireN = keep;
    }

    /// <summary>Once a second: gas on our men (bugs ignore it), and fires left by Flame bugs. Gas taken in fades outside; inside, nerve goes (gas means retreat) and after gas.dropAfter he falls asleep.</summary>
    private void Airs()
    {
        if (_tick % ISimView.TicksPerSecond != 0) return; var now = _tick * Dt; Air(now); var gas = false; for (var c = 0; c < _cloudN; c++) gas |= _clouds[c].Kind == 1;
        if (gas || _gassedAny) Gassing(); if (_fireN > 0) Burning();
        if (_w is not null) for (var c = 0; c < _fireN; c++) if (_fires[c].Until > now && (_fires[c].All || (uint)_fires[c].By < (uint)_b.Length && _b[_fires[c].By].Side == Side.Humans)) BurnDanger(_fires[c].X, _fires[c].Z, _fires[c].R); // v0.3.1 (03 B.1): our fire on the ground is danger to them; their own Flame bugs' isn't
    }
    private bool _gassedAny;

    private void Gassing()
    {
        var g = _d.Gas; var any = false; var end = FirstBug; for (var i = 0; i < end; i++) { ref var b = ref _b[i]; if (b.Gassed <= 0 || b.Asleep) continue; b.Gassed = MathF.Max(0, b.Gassed - g.Fade); any |= b.Gassed > 0; }
        var half = _g.Half; for (var c = 0; c < _cloudN; c++)
        {
            ref var k = ref _clouds[c]; if (k.Kind != 1) continue; var r = k.R; int x1 = HashAxis(k.X + r, half);
            for (var cz = HashAxis(k.Z - r, half); cz <= HashAxis(k.Z + r, half); cz++)
                for (var cx = HashAxis(k.X - r, half); cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
                {
                    var i = _hashAt[e].I; ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Alive || b.Gone || b.Riding || b.Asleep) continue; float dx = b.X - k.X, dz = b.Z - k.Z; if (dx * dx + dz * dz > r * r) continue;
                    b.Gassed += 1 + g.Fade; any = true; if (!b.Down) b.Nerve -= g.Nerve; if (b.Gassed >= g.DropAfter) Sleep(i, ref b);
                } }
        }
        _gassedAny = any;
    }

    /// <summary>Down, alive and still: no bleeding, and he never wakes by himself. A medic carries him to a hospital, or the bugs take him.</summary>
    private void Sleep(int i, ref Body b)
    {
        b.Asleep = b.Down = b.Stable = true; b.Bleed = 0; b.Broken = b.Up = false; b.VX = b.VZ = 0; b.Work = 0; b.Target = -1; if (b.Hp <= 0) b.Hp = 1; if (b.Carries >= 0) Put(i); b.Load = 0; Do(ref b, Act.Wounded);
    }

    /// <summary>Build 5: the fire one of the Sower's rockets leaves where it burst (weapons.json salvo fireR, fireSeconds, fireHot). It burns bugs and our men alike, and the dead bugs
    /// lying in it are ashed: nothing is left for the carriers (BattleSim.Flame.cs Ash). The picture's fire is the Fire happening. One thread.</summary>
    private void SalvoFire(float x, float z, int by, float at) { var sv = _d.Salvo; if (sv is not null) LeaveFire(x, z, by, at, sv.FireR, sv.FireSeconds, sv.FireHot); }

    /// <summary>v0.3.2 (v032-orbit): SalvoFire's fire with its numbers given (r m, seconds, how hot a second): the Sower's rockets and the shells and bombs from orbit. One thread.
    /// v0.3.10 (v0310-strike): ours: our side's though by is nobody (a line no man pointed out): it burns the bugs' works and wakes their nests, and tells them nobody's place.</summary>
    private void LeaveFire(float x, float z, int by, float at, float r, float seconds, float hot, bool ours = false)
    {
        if (r <= 0 || seconds <= 0) return; var now = _tick * Dt; Air(now);
        var fire = new Blaze { X = x, Z = z, R = r, Until = now + seconds, Hot = hot, All = true, By = by, Ours = ours };
        if (_fireN < _fires.Length) _fires[_fireN++] = fire; else { var soonest = 0; for (var i = 1; i < _fireN; i++) if (_fires[i].Until < _fires[soonest].Until) soonest = i; _fires[soonest] = fire; FiresLost++; }
        _h.Add(new Happening(HappeningKind.Fire, at, -1, (uint)by < (uint)_b.Length ? _b[by].Id : ours ? _b[0].Id /* ours: hidden where no bug watches (Hides) */ : -1, (ushort)Math.Clamp(seconds, 1, 600), x, z, 0, default, r * 2));
    }

    /// <summary>Men standing in a fire burn, and want out; so do our wounded lying in it. Build 5: a Sower's fire (All) burns bugs too, and ashes the dead bugs lying in it.</summary>
    private void Burning()
    {
        var f = _d.Flame; var half = _g.Half; var all = false; for (var c = 0; c < _fireN; c++) all |= _fires[c].All; if (all && _w is not null) Lying();
        for (var c = 0; c < _fireN; c++)
        {
            var k = _fires[c]; var r = k.R; int x1 = HashAxis(k.X + r, half); if (k.All) BurnBugs(k, x1, half);
            for (var cz = HashAxis(k.Z - r, half); cz <= HashAxis(k.Z + r, half); cz++)
                for (var cx = HashAxis(k.X - r, half); cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
                {
                    var i = _hashAt[e].I; ref var b = ref _b[i]; if (b.Side != Side.Humans || !b.Alive || b.Gone || b.Riding || InOwnFire(k, b) /* v0.3.5 (v035-siege, C13): a burning building's own fire spares the men inside it */) continue; float dx = b.X - k.X, dz = b.Z - k.Z; if (dx * dx + dz * dz > r * r) continue;
                    var hot = k.Hot * b.Dice.Range(0.7f, 1.3f); _h.Add(new Happening(HappeningKind.Hit, 0.5f, b.Id, -1, 255, b.X, b.Z, 1, new Vector3(0, 1, 0), MathF.Min(1, hot / b.Full))); b.Nerve -= f.Nerve * 0.5f; _burnKill = true; HurtPerson(i, hot, new Vector3(0, 1, 0), 0, 0.5f, 0.6f, 0, k.All ? LossCause.OwnFire : LossCause.BugFire); _burnKill = false; /* v0.3.2 (playtest): a Sower's fire is ours, the rest a Flame bug's */ /* v0.1.2 (kills W3): a death here is Burning */
                } }
        }
    }

    /// <summary>Build 5: the bugs in a Sower's fire burn (its heat, once a second), and those that die in it, or lie dead in it, are ashed. One thread.</summary>
    private void BurnBugs(in Blaze k, int x1, float half)
    {
        var r = k.R; var by = (uint)k.By < (uint)_b.Length && _b[k.By].Side == Side.Humans ? k.By : -1;
        for (var cz = HashAxis(k.Z - r, half); cz <= HashAxis(k.Z + r, half); cz++)
            for (var cx = HashAxis(k.X - r, half); cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                var i = _hashAt[e].I; ref var b = ref _b[i]; if (b.Side != Side.Bugs || !b.Alive || b.Gone || b.Riding || b.Air > Mo.FlameReach /* v0.3.3 (v033-bomber): a fire on the ground can't reach a flyer */) continue; float dx = b.X - k.X, dz = b.Z - k.Z, reach = r + _d.Kinds[b.Kind].Radius * 0.5f; if (dx * dx + dz * dz > reach * reach) continue;
                var hot = k.Hot * b.Dice.Range(0.7f, 1.3f); b.Hurt = 1; if (_w is not null && (by >= 0 || k.Ours)) Stung(_houses[b.Group], by);
                _h.Add(new Happening(HappeningKind.Hit, 0.5f, b.Id, by >= 0 ? _b[by].Id : -1, 255, b.X, b.Z, 0.5f, new Vector3(0, 1, 0), MathF.Min(1, hot / b.Full))); b.Hp -= Mighty(hot, b.Hp);
                if (b.Hp <= 0 && !Spared(ref b)) { Tally.ByBlast++; FireKill(false); /* v0.1.2 (app): records */ if (_w is not null && by >= 0) Earned(by, b.Kind); Kill(i, new Vector3(0, 1, 0), 0.3f, 0.5f); if (_w is not null && k.Ours) { _hive.FarLost++; AirStruck(b); } /* v0.3.10: burnt from the air is bombed from the air (FarKilled) */ Ash(i); }
            } }
        if (_w is null) return; _unpointed = by < 0 && k.Ours; /* v0.3.10 (v0310-strike): no man stands behind it: 0 is only a body of our side */ _fromCraft = k.Ours; /* an aircraft's: craft.vsHeart of it on a headquarters (OnHeart), and its load's own vsBuildings */ FlameWorks(k.X, k.Z, r, k.Hot * MathF.Max(0, k.Ours && LoadRow(CraftLoad.FireBombs) is { } can ? can.VsBuildings : _d.Flamer.VsBuildings), by < 0 && k.Ours ? 0 : by, 0.5f); _unpointed = _fromCraft = false; /* v0.1.1: the bug works in it burn, once a second (BattleSim.War.BugRules.cs) */ var m = HashSide - 1; int x0 = HashAxis(k.X - r, half), x2 = Math.Min(HashAxis(k.X + r, half), x0 + m), z0 = HashAxis(k.Z - r, half), z1 = Math.Min(HashAxis(k.Z + r, half), z0 + m);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x2; cx++)
                for (var j = _lieHead[(cz & m) * HashSide + (cx & m)]; j >= 0;)
                {
                    var next = _lieNext[j]; ref var b = ref _b[j]; if (b.Side == Side.Bugs && !b.Gone && b.Act == Act.Dead && b.Carrier < 0) { float dx = b.X - k.X, dz = b.Z - k.Z; if (dx * dx + dz * dz <= r * r) Ash(j); }
                    j = next;
                }
    }

    /// <summary>Whether too much smoke lies between two places.</summary>
    private bool Smoked(float ax, float az, float bx, float bz)
    {
        var now = _tick * Dt; var through = 0f; float dx = bx - ax, dz = bz - az, len = MathF.Sqrt(dx * dx + dz * dz); if (len < 0.5f) return false; dx /= len; dz /= len;
        for (var i = 0; i < _cloudN; i++)
        {
            ref var c = ref _clouds[i]; if (c.Until <= now || c.Kind != 0) continue; /* gas doesn't blind */ var r = c.R * Math.Clamp((now - c.From) / MathF.Max(0.1f, _d.Smoke.Thickens), 0.2f, 1); float ox = c.X - ax, oz = c.Z - az, along = ox * dx + oz * dz, off = ox * dz - oz * dx; if (MathF.Abs(off) >= r) continue;
            var half = MathF.Sqrt(r * r - off * off); through += MathF.Max(0, MathF.Min(len, along + half) - MathF.Max(0, along - half)); if (through > _d.Smoke.SeeThrough) return true;
        }
        return false;
    }

    // ---- v0.1.2 (artillery W2; B8 with the owner's q29-q31, B1 2.9 with q4). The miss grows with the range (real drift: shells aren't guided); every shell lands inside the mark
    // the player sees (a click's mark is the smallest circle round the oblong patch grown by fire.sure of the drift at the farthest gun; a drawn line keeps its long patch, rounded);
    // every crewed gun turns slower short of crew.

    /// <summary>Within this (radians) of its bearing a gun counts as laid.</summary>
    private const float OnBearing = 0.03f;
    /// <summary>The loose (one sigma) of the salvo now being fired and of the salvo in the air, by battery (0 howitzers, 1 mortars): the mark of what is in the air holds what was fired.</summary>
    private readonly float[] _salvoLoose = new float[2], _airLoose = new float[2];
    /// <summary>For the checks: shells that landed outside the mark the player was shown. Always 0.</summary>
    public int MarkMisses { get; private set; }

    /// <summary>How loose a shell is (one sigma, m) after flying so far: the base (today's first, blind, settled or error) plus perKm for each km (the owner, q29).</summary>
    internal static float Drift(float sigma, float perKm, float metres) => MathF.Max(0, sigma) + MathF.Max(0, perKm) * MathF.Max(0, metres) / 1000;
    /// <summary>The mark's edge stands at so many sigma of drift (weapons.json fire.sure; never below 1, so the draw below can't spin).</summary>
    private float ShellSure => MathF.Max(1, _d.Fire.Sure);

    /// <summary>Where one shell lands round its aim: a near-normal of sigma on each axis, drawn again while it falls further than most (at most 8 tries, then pulled in to the edge).
    /// The owner (q31): the mark's edge holds every shell. No allocation.</summary>
    internal static Vector2 Scatter(ref Dice dice, float sigma, float most)
    {
        if (!(sigma > 0) || !float.IsFinite(sigma)) return Vector2.Zero; most = MathF.Max(most, sigma); var v = Vector2.Zero;
        for (var k = 0; k < 8; k++) { v = new Vector2(Bell(ref dice), Bell(ref dice)) * sigma; if (v.LengthSquared() <= most * most) return v; }
        var l = v.Length(); return l > 1e-6f ? v * (most / l) : Vector2.Zero;
    }

    /// <summary>B1 2.9 (the owner, q4: every crewed gun): turning speed (rad/s) at rate with able of full crew able, never below guns.turnLeast of the rate.</summary>
    internal float CrewTurn(float rate, int able, int full) { var share = full <= 0 ? 1 : Math.Clamp(able / (float)full, 0, 1); return MathF.Max(0, rate) * MathF.Max(share, Math.Clamp(_d.Guns.TurnLeast, 0, 1)); }
    /// <summary>A gun pit's turning speed (rad/s): guns.turn by the share of its crew able.</summary>
    private float GunTurn(int able, int full) => CrewTurn(_d.Guns.Turn, able, full);

    /// <summary>v0.1.3 (#19): whether somebody of ours sees where a battery's shells fall, by the one test the enemy count uses too (<see cref="Watched(float, float)"/>): its middle
    /// is watched, or an enemy standing in the patch is (smoke laid on it hides both). The aim's words, its circle and the salvo all ask this, so the wide circle is only where nobody
    /// sees; and enemies are counted as seen there only where the place is seen (<see cref="Guess"/>), so the two never disagree.</summary>
    private bool PatchSeen(in FirePlan p)
    {
        if (p.Guns == 0 || !float.IsFinite(p.Mid.X + p.Mid.Y)) return false; if (Watched(p.Mid.X, p.Mid.Y)) return true;
        var a = p.Along.LengthSquared() > 1e-8f ? Vector2.Normalize(p.Along) : new Vector2(1, 0); var u = new Vector2(-a.Y, a.X); float hw = MathF.Max(1, p.Wide / 2), hd = MathF.Max(1, p.Deep / 2), r = MathF.Sqrt(hw * hw + hd * hd);
        for (var i = FirstBug; i < _b.Length; i++)
        {
            ref readonly var b = ref _b[i]; if (!b.Alive || b.Gone) continue; var d = new Vector2(b.X, b.Z) - p.Mid; var inside = p.Click ? d.LengthSquared() <= r * r : MathF.Abs(Vector2.Dot(d, a)) <= hw && MathF.Abs(Vector2.Dot(d, u)) <= hd;
            if (inside && Watched(b.X, b.Z)) return true;
        }
        return false;
    }

    /// <summary>The base loose (one sigma at the guns, m) of a battery's shells: smoke, nobody sees the spot, the first salvo seen, or settled once the lookout has answered.</summary>
    private float GunLoose(Battery y, bool smoke, bool seen, int watched) { var d = KindOf(y); return smoke ? d.Settled * 0.5f : !seen ? d.Blind : watched > 0 ? d.Settled : d.First; }
    /// <summary>The base loose of the salvo in the air (as it was fired), or of the next one.</summary>
    private float FiringLoose(Battery y, bool air)
    {
        var k = y.Mortar ? 1 : 0; if (air && _airLoose[k] > 0) return _airLoose[k]; if (y.Shot && _salvoLoose[k] > 0) return _salvoLoose[k];
        return GunLoose(y, y.Smoke, y.Shot ? y.Seen : PatchSeen(y.Plan), y.Watched);
    }
    /// <summary>The farthest crewed gun of the battery from a point (m).</summary>
    private float FarthestGun(Battery y, Vector2 at)
    {
        var far = 0f; for (var i = y.First; i < y.First + y.Count; i++) { var t = _tubes[i]; if (t.Missing || GunPacked(i) || SteeredTube(i) || Crewed(t, out _) < 2) continue; far = MathF.Max(far, Vector2.Distance(new Vector2(t.X, t.Z), at)); } return far;
    }
    /// <summary>The mark of a battery's patch at this base loose: a click, the smallest circle round the oblong patch grown by fire.sure of the drift at the farthest gun to its farthest
    /// corner; a drawn line or smoke, the patch itself (a rounded oblong, or a rounded line) grown by the same. Every shell's own drift is no more than that, so the edge holds every shell.</summary>
    private LandMark GunMark(Battery y, in FirePlan p, float loose)
    {
        var d = KindOf(y); var depth = new Vector2(-p.Along.Y, p.Along.X); float hw = MathF.Max(0, p.Wide) / 2, hd = MathF.Max(0, p.Deep) / 2, corner = MathF.Sqrt(hw * hw + hd * hd);
        var grow = ShellSure * Drift(loose, d.PerKm, FarthestGun(y, p.Mid) + corner);
        return p.Click && p.Deep > 0 ? new LandMark(p.Mid, depth, 2 * corner, 2 * corner, grow, MarkShape.Disc) : new LandMark(p.Mid, depth, p.Wide, p.Deep, grow, MarkShape.Block);
    }
}

/// <summary>A fire on the ground left by a Flame bug, or (Build 5) by one of the Sower's rockets: All, it burns bugs as well as men; By, the truck whose rocket lit it.
/// Ours (v0.3.10, v0310-strike): an aircraft's of our side, whoever By is (LeaveFire). Only a fire can's.</summary>
internal struct Blaze { public float X, Z, R, Until, Hot; public bool All; public int By; public bool Ours; }
