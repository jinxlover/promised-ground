using System.Numerics;

namespace Dirtside.Sim.Battle;

// One bug: what it does with what its household agreed on.
public sealed partial class BattleSim
{
    private void Bug(int i, ref Body b, FxList fx)
    {
        var h = _houses[b.Group]; var k = _d.Kinds[b.Kind]; ref var t = ref _task[i]; b.Hurt = MathF.Max(0, b.Hurt - Dt * 0.4f); b.Cool -= Dt; b.Wait -= Dt;
        if (b.Bleed > 0) { b.Hp -= b.Bleed * Dt; b.Bleed = MathF.Max(0, b.Bleed - b.Full * 0.0006f); if (b.Hp <= 0) { fx.Add(FxKind.Die, i).At = 0.5f; return; } }
        if (b.Move != 0) { HeldBug(i, ref b); return; } // v0.1.2 (kills W3): a bug in a kill move holds its place until the move lets it go (BattleSim.Kills.cs)
        if (b.Role == Role.Chrism) { var took = false; Tends(i, ref b, h, fx, ref took); if (took) return; } // v0.3.1 (contract; v031-medbug): a Medbug's own tick (BattleSim.War.Chrism.cs)
        if ((b.Where == WhereIs.Room || b.Act == Act.Climb) && _w is not null && RoomBug(i, ref b, fx)) return; // v0.1.2 (rooms W4): inside a building, or climbing its wall (Battle/Rooms.cs)
        if (_w is not null && OnErrand(i, ref b, k, b.Pace * (b.Hp < b.Full * 0.35f ? 0.8f : 1))) return; /* v0.1.2 (bugs W1): a messenger, a Tunnel bug sent to dig, a body going through a tunnel (BattleSim.War.HiveMail.cs) */ if (_w is not null && Still(i, ref b, h)) return; b.Think -= Dt; var think = b.Think <= 0; if (think) { b.Think = 0.25f + 0.15f * b.Dice.Unit(); Sense(i, ref b, h, ref t); }
        if (Charger(b.Kind) && Charges(i, ref b, k, think, fx)) return; // v0.1.2 (kills W3): the Tunnel bug's charge (BattleSim.Kills.cs)
        var legs = BitOperations.PopCount((uint)(b.PartsLost & 15)); var pace = b.Pace * (1 - 0.22f * legs) * (b.Hp < b.Full * 0.35f ? 0.8f : 1); if (pace < 0.15f) pace = 0.15f; if (_tick < h.Shock) pace *= 0.35f;
        if (b.Act == Act.Work && b.Work > 0) { b.Work -= Dt; Move(i, ref b, 0, 0, false); if (b.Work <= 0) { float s = MathF.Sin(b.Yaw), c = MathF.Cos(b.Yaw), r = _d.Bugs.MoundRadius; ref var f = ref fx.Add(FxKind.Bank, i); f.X = b.X + s * (k.Radius + r * 0.6f); f.Z = b.Z + c * (k.Radius + r * 0.6f); f.P = r; f.Q = _d.Bugs.Mound * b.Dice.Range(0.85f, 1.2f); } return; }
        if (b.Threat >= 0 && (!_s[b.Threat].Alive || b.Role == Role.Porter || b.Role == Role.Mason && t.Duty == Duty.Build)) b.Threat = -1; if (b.Threat >= 0 && Fights(i, ref b, k, pace, fx)) return; if (_w is not null && Toils(i, ref b, h, ref t, k, pace, fx)) return; if (_w is not null && Builds(i, ref b, ref t, k, pace)) return; /* v0.1.1: a builder at its work (BattleSim.War.HiveOpen.cs) */ if (_w is not null && Gnaws(i, ref b, h, ref t, k, fx)) return;
        switch (t.Duty)
        {
            case Duty.Scout: Scouts(i, ref b, h, ref t, k, pace, think, fx); break;
            case Duty.Carry: case Duty.Leave: Bearer(i, ref b, h, ref t, k, pace, fx); break;
            case Duty.Attack: Goes(i, ref b, h, ref t, k, pace, think, fx); break;
            default: Gathers(i, ref b, h, ref t, k, pace, think); break;
        }
    }

    /// <summary>Out of the burrow again, if there is still something to do. In a war (Build 4) it never waits again: a nest pours out steadily at home (v0.1.2: tunnels are pairs of holes
    /// now, BattleSim.War.HiveDig.cs); it steps out to the nearest free ground if the mouth is inside something solid. Any thread: reads only what isn't its own.</summary>
    private void ComesOut(ref Body b)
    {
        var h = _houses[b.Group]; if (_w is null && h.Plan == Plan.Leave && !b.Dice.Chance(h.Fetch / 8f)) { b.Under = 200 + b.Dice.Below(100); return; }
        float x = h.HomeX, z = h.HomeZ, yaw = (uint)h.Burrow < (uint)_burrows.Length ? _burrows[h.Burrow].Yaw : b.Yaw, spread = 1;
        if (spread > 0) { x += b.Dice.Range(-spread, spread); z += b.Dice.Range(-spread, spread); } if (_w is not null) (x, z) = FreeSpot(x, z);
        b.Gone = false; b.X = x; b.Z = z; b.VX = b.VZ = 0; b.Yaw = b.AimYaw = yaw; b.LastX = b.X; b.LastZ = b.Z; b.SinceMoved = b.Held = 0; b.Climb = _w is null ? 0.7f : MathF.Max(0, Td.Rise) + WalkOutTime(b); Do(ref b, Act.Emerge);
    }

    // ---- Build 5 (item 36, fog W2): a bug comes up out of the ground, never into being. In a war Climb counts down tunnel.rise and then the walk out: rising it stands below the mouth
    // (the picture's Lift is below the ground, BattleSim.Show), then it walks tunnel.walkOut metres the way the mouth faces, over the others, before it does anything else.

    /// <summary>Coming up out of a hole or burrow just now.</summary>
    private bool Rises(in Body b) => _w is not null && b.Side == Side.Bugs && b.Act == Act.Emerge && b.Climb > 0;
    /// <summary>Seconds of the walk out of the mouth at its running pace.</summary>
    private float WalkOutTime(in Body b) { var d = Td.WalkOut; return d <= 0 ? 0 : d / MathF.Max(0.5f, _d.Kinds[b.Kind].Run * b.Pace); }
    /// <summary>How far below the ground it is now (m, 0 once up).</summary>
    private float Below(in Body b) { var rise = MathF.Max(0, Td.Rise); if (rise <= 0) return 0; var walk = WalkOutTime(b); return _d.Kinds[b.Kind].Height * 1.1f * Math.Clamp((b.Climb - walk) / rise, 0, 1); }

    /// <summary>One tick of coming up. Any thread: writes only itself.</summary>
    private void Rising(int i, ref Body b)
    {
        b.ActTime += Dt; b.Climb -= Dt; var walk = WalkOutTime(b); if (b.Climb > walk) { b.VX = b.VZ = 0; return; }
        var v = Td.WalkOut / MathF.Max(walk, Dt); b.Over = MathF.Max(b.Over, Dt * 2); Move(i, ref b, MathF.Sin(b.Yaw) * v, MathF.Cos(b.Yaw) * v, false);
        if (b.Climb <= 0) { b.Climb = 0; Do(ref b, Act.Run); }
    }

    /// <summary>The nearest ground that isn't inside a building, in rings of two metres round the place (it stays put if there is none within 24 m). Reads only.</summary>
    private (float, float) FreeSpot(float x, float z)
    {
        var edge = _g.Half - 3; x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge); if (!_g.Stuck(x, z)) return (x, z);
        for (var r = 2f; r <= 24; r += 2) for (var n = 0; n < 12; n++) { var a = n * MathF.Tau / 12 + r; float px = Math.Clamp(x + r * MathF.Sin(a), -edge, edge), pz = Math.Clamp(z + r * MathF.Cos(a), -edge, edge); if (!_g.Stuck(px, pz)) return (px, pz); }
        return (x, z);
    }

    /// <summary>Feels and looks about: who is close enough to fight, and, for some, where people are.</summary>
    private void Sense(int i, ref Body b, Household h, ref Task t)
    {
        if (b.Role is Role.Porter or Role.Chrism || _w is not null && !h.Awake) return; /* v0.3.1 (contract): a Medbug never fights */ var reach = t.Duty == Duty.Attack ? b.Rushed || b.InTrench ? 15 : 9 : t.Duty == Duty.Back ? 1.2f : 3.5f; if (b.Role is Role.Beadle or Role.Censer or Role.Taper) reach = 3; else if (_tick - h.StungAt < 100 && t.Duty is not (Duty.Back or Duty.Leave or Duty.Carry or Duty.Scout)) reach = MathF.Max(reach, _d.Commands.Sting); b.Threat = Closest(b.X, b.Z, reach, Side.Humans, true); if (b.Threat >= 0 && _cloudN > 0 && Smoked(b.X, b.Z, _s[b.Threat].X, _s[b.Threat].Z)) b.Threat = -1; if (b.Threat < 0 && t.Duty == Duty.Attack && b.Slot % 4 == 0) b.Threat = Closest(b.X, b.Z, 3, Side.Humans, false); if (b.Threat < 0 && _w is not null && Wild(h)) b.Threat = Closest(b.X, b.Z, reach, Side.Bugs, true, notGroup: b.Group); // hive: a wild nest fights any bug of another nest it meets
        if (b.Slot % 6 != 0 && b.State != 1) return; var m = _g.Seen(b.X, b.Z); b.SawGun |= b.State == 1 ? m & _firedLast : 0; m &= ~b.Saw; while (m != 0) { var k = First(m); m &= m - 1; var l = _g.Lookout[k]; float dx = l.X - b.X, dz = l.Z - b.Z; if (dx * dx + dz * dz < 85 * 85 && Closest(l.X, l.Z, 8, Side.Humans, true) >= 0) b.Saw |= UInt128.One << k; } if (b.State == 0 && b.Dice.Chance(0.02f)) b.Saw = 0;
    }

    /// <summary>At somebody's throat, or on the way there: over the lip, down into the trench and along it.</summary>
    private bool Fights(int i, ref Body b, BattleData.KindData k, float pace, FxList fx)
    {
        // v0.1.7 (the owner: "fix the bite reach so they can bite the tanks outside"): at a vehicle the bug goes for the nearest point of its hull box, from any side, nose and tail
        // too, and reach is measured to that outside (BoxGap), not to the vehicle's middle; the box still keeps it out (BoxBeside), so it stands against the hull. Any other body is
        // reached at its edge (its radius, a man's 0.4 m at least), as Struck and Closest measure it: a wild nest's small bugs can bite a Truck bug (4 m) too.
        ref var s = ref _s[b.Threat]; var hull = HullPoint(b.Threat, b.X, b.Z, out var hx, out var hz, out var inside); float ax = hull ? hx : s.X, az = hull ? hz : s.Z;
        float dx = ax - b.X, dz = az - b.Z, d = inside ? 0.01f : MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)); var arm = k.Radius + (hull ? 0.4f : MathF.Max(0.4f, _d.Kinds[s.Kind].Radius)) + k.Reach; var to = MathF.Atan2(dx, dz); var level = b.InTrench == s.InTrench || d < arm * 0.9f || !s.InTrench; if (b.Climb > 0) { b.Climb -= Dt; Move(i, ref b, 0, 0, false); return true; }
        if (!hull && d < arm + _d.Kills.RingGap + 1 && level && Crowded(i, b, b.Threat, arm)) // v0.1.2 (kills W3, board q26): no piling onto a man: another holds him, or enough are at him already
        {
            var other = Closest(b.X, b.Z, 6, Side.Humans, true, not: b.Threat); if (other >= 0 && !Crowded(i, b, other, arm)) { b.Threat = other; return true; }
            if (d < arm + _d.Kills.RingGap) { Move(i, ref b, -dx / d * 0.6f, -dz / d * 0.6f, false); b.Yaw = b.AimYaw = Turn(b.Yaw, to, k.Turn * Dt); } else Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return true;
        }
        if (b.Cock > 0 || d < arm && level) // v031-melee (plan 07 B.2): a small bug cocks its weapon (Act.Ready, kills.json wound cock) and the blow goes when the cock ends; out of reach by then, it misses
        {
            Move(i, ref b, 0, 0, false); b.Yaw = b.AimYaw = Turn(b.Yaw, to, k.Turn * 1.4f * Dt);
            if (b.Cock > 0) { b.Cock -= Dt; if (b.Cock > 0) { Do(ref b, Act.Ready); return true; } b.Cock = 0; if (!(d < arm + 0.3f && level)) { Do(ref b, Act.Idle); return true; } }
            else
            {
                if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.6f) { if (b.Act is not (Act.Strike or Act.Ready) || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true; }
                b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); if (WoundOf(b.Kind) is { Cock: > 0 } wk) { b.Cock = wk.Cock; b.Act = Act.Ready; b.ActTime = 0; return true; }
            }
            b.Act = Act.Strike; b.ActTime = 0; var arms = BitOperations.PopCount((uint)(b.PartsLost & 0x30)); ref var f = ref fx.Add(FxKind.Strike, i, b.Threat); f.P = k.Strike * (1 - arms * 0.38f); f.Q = k.Reach; f.At = 0.4f; if (k.Leap && !b.InTrench && s.InTrench && b.Dice.Chance(0.5f)) DropIn(i, ref b, fx); return true;
        }
        var run = k.Run * pace; float tx = ax, tz = az;
        if (b.InTrench)
        {
            if (!s.InTrench) { if (d < 9) { Leave(ref b); fx.Decide(i, false, Choice.ClimbOut, Why.TargetNear, b.X, b.Z); } return true; } var way = _g.PathLength(b.Node, s.Node); if (way > 40) { if (d < 8) { Leave(ref b); return true; } b.Threat = -1; return false; } if (way > 2) (tx, tz) = AlongTrench(ref b, s.Node);
        }
        else if (k.Leap && s.InTrench && d < 5 && _g.NodeOn(b.X, b.Z) != Footing.Nowhere && DropIn(i, ref b, fx)) return true;
        dx = tx - b.X; dz = tz - b.Z; d = MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz)); float ux = dx / d, uz = dz / d; if (!b.InTrench) Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * run, uz * run, true); Do(ref b, Act.Run); return true;
    }

    private bool DropIn(int i, ref Body b, FxList fx) { var n = _g.NodeOn(b.X, b.Z); if (n == Footing.Nowhere || _g.TrenchDistance(b.X, b.Z, out _) > 1.3f) return false; b.InTrench = true; b.Node = n; b.Climb = 0.25f; if (_tick - b.LastDeed > 60) { b.LastDeed = _tick; fx.Decide(i, false, Choice.DropIn, Why.TargetNear, b.X, b.Z); } return true; }

    /// <summary>Down the household's way for a few squares ahead, each on its own line so they don't walk in file.</summary>
    private void Way(ref Body b, Household h, float tx, float tz, bool direct)
    {
        float dx = tx - b.X, dz = tz - b.Z, d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); if (_w is not null) { if (WayOut(ref b, h, tx, tz, d, out var ox, out var oz)) { dx = ox; dz = oz; d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); } }
        else if (!direct && d > 14 && h.FieldGoal >= 0)
        {
            var c = _g.CellAt(b.X, b.Z); var c0 = _g.C; for (var step = 0; step < 4; step++) { var best = c; int cx = c % c0, cz = c / c0; for (var oz = -1; oz <= 1; oz++) for (var ox = -1; ox <= 1; ox++) { if ((uint)(cx + ox) >= c0 || (uint)(cz + oz) >= c0) continue; var o = c + oz * c0 + ox; if (h.Field[o] < h.Field[best]) best = o; } if (best == c) break; c = best; }
            var m = _g.CellMiddle(c); float lane = (((uint)b.Id * 2654435761u >> 24) / 255f - 0.5f) * 9, fx = m.X - b.X, fz = m.Y - b.Z, fl = MathF.Max(0.1f, MathF.Sqrt(fx * fx + fz * fz)); if (fl > 2) { dx = fx - fz / fl * lane; dz = fz + fx / fl * lane; d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); }
        }
        b.WX = dx / d; b.WZ = dz / d;
    }

    private void Gathers(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, bool think)
    {
        if (b.InTrench) { if (b.Climb <= 0) Leave(ref b); } if (b.Climb > 0) { b.Climb -= Dt; Move(i, ref b, 0, 0, false); return; } b.State = b.State == 4 ? (byte)0 : b.State; float dx = t.X - b.X, dz = t.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz);
        // In a crowd nearly there is there.
        if (b.Held > 1.2f && d < 18) { b.State = 5; b.GoX = t.X; b.GoZ = t.Z; } if (b.State == 5 && (MathF.Abs(b.GoX - t.X) > 6 || MathF.Abs(b.GoZ - t.Z) > 6)) b.State = 0;
        if (d < 1.6f || d < 4 && b.Act == Act.Idle || b.State == 5) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } if (think) Way(ref b, h, t.X, t.Z, d < 22 || t.Duty == Duty.Rest && h.Plan is Plan.Rest or Plan.Scout);
        var hurry = t.Duty == Duty.Back || b.Hurt > 0 || d > 25 && t.Duty == Duty.Mass || d > 60 && _w is not null || _g.Seen(b.X, b.Z) != 0 && t.Duty == Duty.Mass && d > 12; var v = (hurry ? t.Duty == Duty.Back || b.Hurt > 0 ? k.Run : MathF.Min(k.Run, MathF.Max(k.Walk, k.Run * 0.68f)) : k.Walk) * pace; if (_w is not null && d > 100) { v = MathF.Min(k.Run * pace, h.March); if (_tick - b.FarAt > 200) { if (_tick - b.FarAt < 400 && MathF.Abs(b.Far - d) < 5 && CalmAt(b.X, b.Z, Side.Bugs)) b.Over = 12; /* shut in by sleepers: over them */ b.Far = d; b.FarAt = _tick; } } v = MathF.Min(v, d * 2); float ux = b.WX, uz = b.WZ; if (d < 8) { ux = dx / d; uz = dz / d; } Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, v > k.Walk * 1.3f ? Act.Run : Act.Walk);
    }

    private void Goes(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, bool think, FxList fx)
    {
        var g = _d.Bugs; if (b.Climb > 0) { b.Climb -= Dt; Move(i, ref b, 0, 0, false); return; } if (b.InTrench) { b.Wait = MathF.Min(b.Wait, 1.2f); if (b.Wait <= 0) { var far = Closest(b.X, b.Z, 24, Side.Humans, true); if (far >= 0 && _s[far].InTrench && _g.PathLength(b.Node, _s[far].Node) < 34) b.Threat = far; else { Leave(ref b); fx.Decide(i, false, Choice.ClimbOut, Why.NobodyHere, b.X, b.Z); } b.Wait = 1; } Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
        float dx = t.X - b.X, dz = t.Z - b.Z, d = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz)); var exposed = Exposed(h, _g.Seen(b.X, b.Z)) > 0.35f || b.Hurt > 0;
        if (b.Role == Role.Censer) { Censes(i, ref b, h, ref t, k, pace, think, d, fx); return; }
        if (b.Role == Role.Taper) { Tapers(i, ref b, h, ref t, k, pace, think, d, fx); return; }
        if (b.State == 5) b.State = 0;
        if (b.Role == Role.Swarm)
        {
            if (b.State == 4) { float ox = b.GoX - b.X, oz = b.GoZ - b.Z, o = MathF.Sqrt(ox * ox + oz * oz); if (b.Wait <= 0 || d < g.Rush * 0.6f) b.State = 0; else if (o > 1) { Move(i, ref b, ox / o * k.Run * pace, oz / o * k.Run * pace, true); Do(ref b, Act.Run); return; } else { Move(i, ref b, 0, 0, false); Do(ref b, Act.TakeCover); return; } }
            var rush = g.Rush * (0.65f + 0.6f * ((b.Id * 40503u & 255) / 255f)); if (!b.Rushed && d < rush) { b.Rushed = true; if (b.Slot % 12 == 0) fx.Decide(i, false, Choice.Rush, Why.NearEnough, b.X, b.Z); }
            if (!b.Rushed && t.Other >= 0)
            {
                ref var s = ref _s[t.Other]; float sx = s.X - t.X, sz = s.Z - t.Z, sl = MathF.Max(0.1f, MathF.Sqrt(sx * sx + sz * sz)); sx /= sl; sz /= sl; var r = _d.Kinds[s.Kind].Radius; var row = t.Node / 3; var col = t.Node % 3 - 1; float px = s.X + sx * (r + 1.1f + row * 1.35f) - sz * col * 1.25f, pz = s.Z + sz * (r + 1.1f + row * 1.35f) + sx * col * 1.25f; float ox = px - b.X, oz = pz - b.Z, o = MathF.Sqrt(ox * ox + oz * oz);
                if (o < 40) { if (think && exposed && b.Hurt > 0 && b.Slot % 10 == 0 && _tick - b.LastDeed > 200) { b.LastDeed = _tick; fx.Decide(i, false, Choice.GoBehind, Why.ShieldAhead, s.X, s.Z, t.Other); } if (o < 0.5f) { Move(i, ref b, s.VX, s.VZ, true); Do(ref b, MathF.Abs(s.VX) + MathF.Abs(s.VZ) > 0.3f ? Act.Walk : Act.Idle); return; } var v = MathF.Min(k.Run * pace, o * 1.8f); float ux = ox / o, uz = oz / o; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v + s.VX * 0.7f, uz * v + s.VZ * 0.7f, true); Do(ref b, v > 2.2f ? Act.Run : Act.Walk); return; }
            }
            if (think && exposed && !b.Rushed && b.Wait < -1.5f && b.Dice.Chance(b.Hurt > 0 ? 0.5f : 0.22f)) Hole(i, ref b, h, dx / d, dz / d, fx);
        }
        else if (b.Role == Role.Shield && think && b.Hurt > 0.4f && b.Mounds < g.MoundsEach && b.Wait <= 0 && d is > 24 and < 85 && exposed && (b.PartsLost & 0x30) != 0x30) { b.Wait = g.MoundPause * b.Dice.Range(0.8f, 1.3f); b.Mounds++; b.Work = 1.5f; b.Act = Act.Work; b.ActTime = 0; b.Yaw = b.AimYaw = MathF.Atan2(dx, dz); fx.Decide(i, false, Choice.RaiseBank, Why.UnderFire, b.X, b.Z); return; }
        // A bank of its own making is held for a moment, so those behind can close up.
        if (b.Role == Role.Shield && b.Mounds > 0 && b.Wait > g.MoundPause * 0.72f && b.Hurt > 0) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
        if (think) Way(ref b, h, t.X, t.Z, d < 16); var run = k.Run * pace; if (b.Role is Role.Shield or Role.Bier && !exposed && d > 60) run = MathF.Max(k.Walk, run * 0.8f); if (_w is not null && d > 150 && !exposed) run = MathF.Min(k.Run * pace, h.March); { float ux = b.WX, uz = b.WZ; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * run, uz * run, true); Do(ref b, run > k.Walk * 1.2f ? Act.Run : Act.Walk); }
    }

    /// <summary>Looks for a hole or fold a few steps ahead that the gun it fears can't see into.</summary>
    private void Hole(int i, ref Body b, Household h, float ux, float uz, FxList fx)
    {
        var m = _g.Seen(b.X, b.Z); var worst = -1; var w = 0.1f; while (m != 0) { var k = First(m); m &= m - 1; if (h.Gun[k] > w) { w = h.Gun[k]; worst = k; } } if (worst < 0) return; var l = _g.Lookout[worst];
        for (var n = 0; n < 7; n++)
        {
            var a = b.Dice.Range(-0.9f, 0.9f); var r = b.Dice.Range(3, 9.5f); float c = MathF.Cos(a), s = MathF.Sin(a), x = b.X + (ux * c - uz * s) * r, z = b.Z + (ux * s + uz * c) * r; if (MathF.Abs(x) > _g.Half - 4 || MathF.Abs(z) > _g.Half - 4 || _g.Clear(l.X, l.Y, l.Z, x, _g.Walk(x, z) + 0.55f, z, 0.5f)) continue;
            b.GoX = x; b.GoZ = z; b.State = 4; b.Wait = r / 5 + b.Dice.Range(0.8f, 2.6f); if (_tick - b.LastDeed > 160) { b.LastDeed = _tick; fx.Decide(i, false, Choice.Drop, Why.OutOfSight, x, z, worst); } return;
        }
        b.Wait = 0;
    }

    private void Censes(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, bool think, float d, FxList fx)
    {
        var s = _d.Spray; if (b.Cool <= 0 && think)
        {
            var best = -1; var bs = 0f; for (var n = 0; n < _g.Lookout.Length; n++) { if (h.Gun[n] < 0.2f) continue; var l = _g.Lookout[n]; float dx = l.X - b.X, dz = l.Z - b.Z, r = MathF.Sqrt(dx * dx + dz * dz); if (r > s.Reach || r < s.Least) continue; var score = h.Gun[n] + b.Dice.Unit() * 0.5f; if (score > bs) { bs = score; best = n; } }
            if (best >= 0) { var l = _g.Lookout[best]; b.Cool = s.Pause * b.Dice.Range(0.8f, 1.4f); b.Yaw = b.AimYaw = MathF.Atan2(l.X - b.X, l.Z - b.Z); b.Act = Act.Fire; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Spray, i); f.X = l.X + Bell(ref b.Dice) * s.Spread; f.Z = l.Z + Bell(ref b.Dice) * s.Spread * 2; f.At = 0.3f; f.W = GrenadeFor(l.X, l.Z); if (_tick - b.LastDeed > 120) { b.LastDeed = _tick; fx.Decide(i, false, Choice.SprayAt, Why.Dangerous, l.X, l.Z, best); } }
        }
        if (b.Act == Act.Fire && b.ActTime < 1.1f || d < s.Reach * 0.86f) { Move(i, ref b, 0, 0, false); if (b.Act != Act.Fire || b.ActTime > 1.1f) Do(ref b, Act.Idle); return; } if (think) Way(ref b, h, t.X, t.Z, false); var v = MathF.Min(k.Run * pace, 2.9f); float ux = b.WX, uz = b.WZ; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Walk);
    }

    /// <summary>Which grenade a Glue bug throws at a gun (0 smoke, 1 gas, 2 HE), by what the Hive has learnt (HiveMind.Known): gas into a trench or bunker our own melee is close to; HE at men in the open, or when gas isn't known; else smoke, to blind the guns while the melee crosses.</summary>
    private ushort GrenadeFor(float x, float z)
    {
        var known = _hive.Known; bool gas = (known & 1UL << (int)Lesson.Gas) != 0, he = (known & 1UL << (int)Lesson.He) != 0; if (!gas && !he) return 0;
        var man = Closest(x, z, 8, Side.Humans, true); var dug = man >= 0 && (_s[man].InTrench || _s[man].Inside || _w is not null && _g.DugIn(_s[man].X, _s[man].Z));
        var close = gas && dug && MeleeNear(x, z, _d.Spray.CloseAt);
        return gas && dug && close ? (ushort)1 : he && (!dug || !gas) ? (ushort)2 : (ushort)0;
    }

    /// <summary>Whether any of our melee (Blade, Shield or Truck bugs, standing) is within reach of a place. Not just the nearest bug: that is often a Glue bug, the thrower itself.</summary>
    private bool MeleeNear(float x, float z, float reach)
    {
        var half = _g.Half; int x0 = HashAxis(x - reach - 4, half), x1 = HashAxis(x + reach + 4, half), z0 = HashAxis(z - reach - 4, half), z1 = HashAxis(z + reach + 4, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var n = ref _hashAt[e]; if (n.Side != Side.Bugs || n.Down || _s[n.I].Kind is not (Hurrier or Shoveller or BierKind)) continue; float dx = n.X - x, dz = n.Z - z; if (MathF.Sqrt(dx * dx + dz * dz) - n.R < reach) return true;
            } }
        return false;
    }

    /// <summary>The Flame bug: behind the melee to flame.reach of the nearest man it sees (longer if it was fed something that burns hotter), stops, and burns every flame.pause.</summary>
    private void Tapers(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, bool think, float d, FxList fx)
    {
        var fl = _d.Flame; var hot = _d.Shells[b.Shell].Flame; var reach = fl.Reach * hot;
        if (think) { b.Target = Closest(b.X, b.Z, reach, Side.Humans, true); if (b.Target >= 0 && _cloudN > 0 && Smoked(b.X, b.Z, _s[b.Target].X, _s[b.Target].Z)) b.Target = -1; }
        if (b.Target >= 0 && !_s[b.Target].Alive) b.Target = -1;
        if (b.Target >= 0)
        {
            ref var s = ref _s[b.Target]; float dx = s.X - b.X, dz = s.Z - b.Z, r = MathF.Sqrt(dx * dx + dz * dz);
            if (r >= fl.Least && r <= reach * 1.1f)
            {
                Move(i, ref b, 0, 0, false); var to = MathF.Atan2(dx, dz); b.Yaw = b.AimYaw = Turn(b.Yaw, to, k.Turn * Dt);
                if (b.Cool <= 0 && MathF.Abs(Angle(b.Yaw, to)) < 0.4f) { b.Cool = fl.Pause * b.Dice.Range(0.85f, 1.25f); b.Act = Act.Fire; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Flame, i, b.Target); f.X = s.X + Bell(ref b.Dice) * fl.Spread; f.Z = s.Z + Bell(ref b.Dice) * fl.Spread; f.P = hot; f.At = 0.3f; if (_tick - b.LastDeed > 120) { b.LastDeed = _tick; fx.Decide(i, false, Choice.SprayAt, Why.Dangerous, s.X, s.Z, b.Target); } }
                else if (b.Act != Act.Fire || b.ActTime > 1.1f) Do(ref b, Act.Idle);
                return;
            }
        }
        if (think) Way(ref b, h, t.X, t.Z, d < 16); var v = MathF.Min(k.Run * pace, 2.9f); float ux = b.WX, uz = b.WZ; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Walk);
    }

    /// <summary>Goes by low ground to a place that sees the line, watches, and carries home what it saw. Dead scouts tell nothing.</summary>
    private void Scouts(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, bool think, FxList fx)
    {
        if (b.State == 0) { b.State = 1; b.Saw = b.SawGun = 0; b.Work = 0; b.Rushed = false; } if (b.State == 2) { b.Work -= Dt; Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); if (b.Work <= 0) { b.State = 0; t.Duty = Duty.Rest; t.X = h.HomeX; t.Z = h.HomeZ; } return; }
        float dx = t.X - b.X, dz = t.Z - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); var back = b.Rushed; if (!back && (Many(b.Saw) >= 7 || b.Work > 9 || b.Hp < b.Full * 0.6f)) { b.Rushed = back = true; fx.Decide(i, false, Choice.Report, b.Hp < b.Full * 0.6f ? Why.UnderFire : b.Saw != 0 ? Why.FoundGuns : Why.FoundGap, b.X, b.Z, Many(b.Saw)); }
        if (back) { dx = h.X - b.X; dz = h.Z - b.Z; d = MathF.Sqrt(dx * dx + dz * dz); if (d < _d.Bugs.ReportReach) { b.State = 2; b.Work = 0.8f; return; } }
        else if (d < 2.5f) { if (b.Work == 0) fx.Decide(i, false, Choice.Observe, Why.Reached, b.X, b.Z, t.Other); b.Work += Dt; Move(i, ref b, 0, 0, false); Do(ref b, Act.TakeCover); return; }
        if (think)
        {
            // Of seven headings the one that gains ground and keeps lowest.
            var bs = 1e9f; var to = MathF.Atan2(dx, dz); for (var n = -3; n <= 3; n++) { var a = to + n * 0.42f; float ux = MathF.Sin(a), uz = MathF.Cos(a), seen = 0; for (var r = 5f; r < 20; r += 5) seen += Many(_g.Seen(b.X + ux * r, b.Z + uz * r)); var score = MathF.Abs(n) * (d < 25 ? 9 : 3.2f) + seen * 0.35f + (MathF.Abs(Angle(a, b.Yaw)) * 1.5f); if (score < bs) { bs = score; b.WX = ux; b.WZ = uz; } }
        }
        var v = k.Run * pace * (b.Hurt > 0 || back ? 1 : 0.75f); { float ux = b.WX, uz = b.WZ; if (d < 8) { ux = dx / d; uz = dz / d; } Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Run); }
    }

    /// <summary>Carries the dead home, or goes home.</summary>
    private void Bearer(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, FxList fx)
    {
        if (b.InTrench && b.Climb <= 0) Leave(ref b); if (b.Climb > 0) { b.Climb -= Dt; Move(i, ref b, 0, 0, false); return; } if (t.Duty == Duty.Carry && b.Carries < 0 && t.Other >= 0)
        {
            if (_w is not null && !MayCarry(t.Other)) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; } // never during a fight, and ours only once marked (the owner's rule): it waits; the Hive gives it something else
            ref var v = ref _s[t.Other]; float ox = v.X - b.X, oz = v.Z - b.Z, o = MathF.Sqrt(ox * ox + oz * oz); if (o < k.Radius + 0.9f) { fx.Add(FxKind.Pick, i, t.Other); Do(ref b, Act.Lift); Move(i, ref b, 0, 0, false); if (_tick - b.LastDeed > 100) { b.LastDeed = _tick; fx.Decide(i, false, Choice.CarryDead, v.Side == Side.Bugs ? Why.OwnDead : Why.TheirDead, v.X, v.Z, t.Other); } return; }
            float ux = ox / o, uz = oz / o, s = k.Run * pace * 0.75f; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * s, uz * s, true); Do(ref b, Act.Run); return;
        }
        float dx = h.HomeX - b.X, dz = h.HomeZ - b.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < 2.4f + k.Radius * 0.6f || d < 9 && b.Held > 3)
        {
            // In at the mouth. Bearers come out again for the next one; the others have gone home.
            var again = b.Carries >= 0 || b.Role == Role.Porter || h.Plan != Plan.Leave || b.Role == Role.Swarm && b.Slot % 2 == 0; if (b.Carries >= 0) fx.Decide(i, false, Choice.BringHome, _s[b.Carries].Side == Side.Bugs ? Why.OwnDead : Why.TheirDead, b.X, b.Z);
            ref var f = ref fx.Add(FxKind.Home, i); f.W = 1; f.P = again ? 120 + b.Dice.Below(160) : -1; Move(i, ref b, 0, 0, false); Do(ref b, Act.Walk); return;
        }
        { float ux = dx / d, uz = dz / d, s = (b.Carries >= 0 ? k.Walk * 1.25f : k.Run * 0.6f) * pace; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * s, uz * s, true); Do(ref b, b.Carries >= 0 ? Act.Carry : s > k.Walk * 1.3f ? Act.Run : Act.Walk); }
    }
}
