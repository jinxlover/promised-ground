using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.1, v031-melee (E:/Dirtside-data/v031-prep/07-bug-melee.md A.8): light vehicles shoved and rolled by a charging big bug, and put back on their wheels. Owned by the melee track.
// - The shove (DriveState.ShoveX/Z, from RamDeed) slides the vehicle on and wears off at its own sideways grip (drive.json grip, gripSoft x 8.83 m/s2); while it is over charge.shoveStill
//   its own driving is cut. Its box pushes men and bugs as any moving vehicle's does.
// - The roll (Tip, TipRate; + to its right) is about its far wheels' edge: arm R from the edge to its middle of mass (track / 2, cgHigh), balance angle atan(track / 2 / cgHigh), and
//   theta'' = -8.83 x R / (gyre^2 + R^2) x sin(balance - theta), from the tilt of the ground it stands on. Short of the balance it rocks back with a damped bounce (rockDamp) and drives
//   on. Past it: everyone riding it is thrown off (live ragdolls near the camera), a plain transport's squads are free (never Out on a gun truck or Sower: they keep their ride and crew),
//   a towed gun is unhitched. At a right angle it lands on its side (Lies 1): tipHarm x its health, its loads set down beside it, men under the falling side struck once (tipCrush) and
//   knocked flat. Still turning fast enough at landing to lift its middle over the roof's edge, it goes on to its roof (Lies 2).
// - On its side it can't drive, turn, fire or take riders; its box lies where the rolled hull lies (LyingBox), a wall to men, bugs, drivers and charges. Engineers (rightSeconds x
//   rightTeams team-seconds, from the roof x 1.5) or a Construction Vehicle (its scoops, x buildTeams) right it: in the last rightRoll seconds it turns back onto its wheels; then it is
//   an ordinary hurt vehicle. Righting comes before building and mending for a team in reach (the owner's N8, as recommended).
// One thread (StepTips from StepDrive, every tick before anybody moves); the shove is stepped by the vehicle's own DriveStep (writes only itself).
public sealed partial class BattleSim
{
    /// <summary>Vehicle body i is rolling, or lies on its side or roof.</summary>
    private bool Tipped(int i) { if (!IsVehicle(i)) return false; ref readonly var d = ref _drive[i - FirstTruck]; return d.Id == _b[i].Id && (d.Lies != 0 || d.Tip != 0 || d.TipRate != 0); }

    /// <summary>The far edge it rolls about, metres out from its middle (the wider of its wheels and its box, so the hull never sinks into the ground as it goes over).</summary>
    private static float Pivot(BattleData.DriveKind k) => MathF.Max(k.Track, k.Wide) * 0.5f;
    /// <summary>Its height lying on its side (drive.json onSide; its width when there is none).</summary>
    private static float SideHigh(BattleData.DriveKind k) => k.OnSide > 0 ? k.OnSide : k.Wide;

    /// <summary>Where a vehicle's box lies on its side (lies 1) or roof (2), rolled to side <paramref name="s"/> (+1 its right): metres across from where it stood, and half its new width.
    /// The picture turns the hull about the same edges (CrowdVehicle), so the two agree.</summary>
    private static (float Off, float HalfWide) LyingBox(BattleData.DriveKind k, byte lies, float s)
    {
        if (s == 0) s = 1; var p = Pivot(k); var h = SideHigh(k);
        return lies == 1 ? (s * (p + h * 0.5f), h * 0.5f) : (s * (p + h + k.Wide * 0.5f), k.Wide * 0.5f);
    }

    /// <summary>A charge's shove slides it: moved by the shove, worn off at its sideways grip. Writes only itself.</summary>
    private void Shoved(ref Body b, BattleData.DriveKind k, ref DriveState d, float dt)
    {
        var sv = MathF.Sqrt(d.ShoveX * d.ShoveX + d.ShoveZ * d.ShoveZ); if (sv <= 0) return; var edge = _g.Half - 6;
        float nx = Math.Clamp(b.X + d.ShoveX * dt, -edge, edge), nz = Math.Clamp(b.Z + d.ShoveZ * dt, -edge, edge); if (_g.Stuck(nx, nz)) { d.ShoveX = d.ShoveZ = 0; return; } // against a wall: it stops
        b.X = nx; b.Z = nz; b.VX += d.ShoveX; b.VZ += d.ShoveZ;
        var soft = Soft(ref d, b.X, b.Z); var grip = (k.Grip + (k.GripSoft - k.Grip) * soft) * Gravity; var left = sv - grip * dt;
        if (left <= 0.01f) { d.ShoveX = d.ShoveZ = 0; return; } d.ShoveX *= left / sv; d.ShoveZ *= left / sv;
    }

    /// <summary>Every tick, one thread: vehicles rolling go on rolling (and land or rock back); vehicles being righted come back onto their wheels.</summary>
    private void StepTips()
    {
        var first = FirstTruck;
        for (var t = 0; t < TruckSlots; t++)
        {
            ref var d = ref _drive[t]; if (d.Tip == 0 && d.TipRate == 0 && !d.Righting) continue; var i = first + t; ref var b = ref _b[i];
            if (b.Act == Act.Dead || b.Gone || d.Id != b.Id) continue; var k = DK(b.Kind);
            if (d.Righting) { RightingStep(ref d); continue; }
            if (d.Lies != 0 || k.CgHigh <= 0 || k.Track <= 0) { d.TipRate = 0; if (d.Lies == 0) d.Tip = 0; continue; }
            var (r, beta, inertia) = RollShape(k); var s = d.TipRate != 0 ? MathF.Sign(d.TipRate) : MathF.Sign(d.Tip); if (s == 0) s = 1;
            float th = s * d.Tip, w = s * d.TipRate, ground = -s * d.Roll; // in the roll's own frame: + toward the side it goes over
            w += -Gravity * r * MathF.Sin(beta - (ground + th)) / inertia * Dt; th += w * Dt;
            if (!d.TipOver && ground + th >= beta) { d.TipOver = true; WentOver(t, i, ref b, k, s, w); if (b.Act == Act.Dead) continue; }
            if (th >= MathF.PI / 2) { Landed(t, i, ref b, k, ref d, s, w, r); continue; }
            if (th <= 0 && w < 0) { w = -w * Math.Clamp(k.RockDamp, 0, 1); th = 0; if (w < 0.15f) { d.Tip = 0; d.TipRate = 0; d.TipOver = false; continue; } } // back on its wheels: a damped bounce, then it drives on
            d.Tip = s * th; d.TipRate = s * w;
        }
    }

    /// <summary>Past its balance: everyone riding it is thrown off to the low side, the shove plus the roll's speed at his seat; a plain transport's squads are free; a towed gun is let go.</summary>
    private void WentOver(int t, int truck, ref Body v, BattleData.DriveKind k, float s, float w)
    {
        var cd = _d.Kills.Charge; var w0 = _w!; ref var r = ref w0.Rides[t]; ref var d = ref _drive[t]; float n = MathF.Sin(v.Yaw), c = MathF.Cos(v.Yaw), rx = -c * s, rz = n * s; var seat = MathF.Max(0.5f, k.SeatHigh);
        var bug = d.TipBy - 1; var by = (uint)bug < (uint)_b.Length ? _b[bug] : v;
        for (var q = 0; q < Infantry; q++)
        {
            var sq = _squads[q]; if (sq.Truck != truck && r.Squad != q) continue;
            for (var j = sq.First; j < sq.First + sq.Count; j++)
            {
                ref var m = ref _b[j]; if (!m.Riding || m.Carrier != truck || m.Act == Act.Dead) continue; var place = Bench(m.Slot);
                m.Riding = false; m.Carrier = -1; if (m.Where == 4) { m.Where = 0; m.Within = -1; } // off by hand, as Down does, without placing him (Knock refuses riders)
                m.X = m.LastX = v.X + n * place.X - c * place.Y; m.Z = m.LastZ = v.Z + c * place.X + n * place.Y; m.Charged = d.TipStart;
                float ox = d.ShoveX + rx * w * seat, oz = d.ShoveZ + rz * w * seat; var speed = MathF.Max(cd?.TipThrowLeast ?? 1.5f, MathF.Sqrt(ox * ox + oz * oz)); if (speed < 1e-3f) { ox = rx; oz = rz; }
                _h.Add(new Happening(HappeningKind.Hit, 0.3f, m.Id, v.Id, 255, m.X, m.Z, seat, new Vector3(ox, 2, oz), MathF.Min(1, (cd?.TipHurt ?? 30) / MathF.Max(1, m.Full))));
                HurtPerson(j, (cd?.TipHurt ?? 30) * m.Dice.Range(0.6f, 1.3f), new Vector3(ox, 2, oz), 0.1f, 0.3f, _d.People.DownBlast, 0, LossCause.Vehicles);
                var up = cd?.TipThrowUp ?? 30; if (m.Act == Act.Dead) Fly(j, ox, oz, speed, up, seat); else Knock(j, by, speed, up, cd?.Lie ?? 3, ox, oz, -1, seat);
            }
        }
        if (!r.Armed && !r.Plough && !r.GunTank && !r.BattleTank && !r.Thatch /* v0.3.4 (v034-thatch) */) { for (var q = 0; q < Infantry; q++) if (_squads[q].Truck == truck) _squads[q].Truck = -1; r = new Ride(); } // a plain transport: free (a gun truck or Sower keeps its ride and its crew)
        DriveForget(ref d); d.V = 0;
        for (var g = 0; g < _gunMoves.Length; g++) if (_gunMoves[g].Stage is 4 or 6 && _gunMoves[g].By == truck) _gunMoves[g].Stage = 2; // a towed gun is unhitched and stands packed
    }

    /// <summary>It comes down on its side: harm, its loads set down, men under the falling side struck; with turn enough left, on over onto its roof.</summary>
    private void Landed(int t, int truck, ref Body v, BattleData.DriveKind k, ref DriveState d, float s, float w, float r)
    {
        var harm = Math.Clamp(k.TipHarm, 0, 1) * v.Full; d.Lies = 1; d.Tip = s * MathF.PI / 2; d.TipRate = 0; CrushBand(truck, v, k, s, d.TipStart); TipLoads(t, truck, v);
        // On over onto its roof? The roll's turn left after the landing (x rockDamp) against lifting its middle over the roof's edge.
        var hw = k.Wide * 0.5f; var arm = MathF.Sqrt(hw * hw + MathF.Pow(MathF.Max(0.1f, SideHigh(k) - k.CgHigh), 2)); var left = w * Math.Clamp(k.RockDamp, 0, 1); var inertia = k.Gyre * k.Gyre + arm * arm;
        if (0.5f * inertia * left * left > Gravity * MathF.Max(0, arm - hw)) { d.Lies = 2; d.Tip = s * MathF.PI; harm *= MathF.Max(0, _d.Kills.Charge?.RoofHarm ?? 2); }
        HurtVehicle(truck, harm, new Vector3(-MathF.Cos(v.Yaw) * s, -1, MathF.Sin(v.Yaw) * s));
    }

    /// <summary>A man standing where the hull's side comes down is struck once (charge.tipCrush) and knocked flat (N3). Marked struck by the charge, so once.</summary>
    private void CrushBand(int truck, in Body v, BattleData.DriveKind k, float s, int start)
    {
        if (_d.Kills.Charge is not { } cd) return; var p = Pivot(k); var h = SideHigh(k); var hl = k.Long * 0.5f; float fx = MathF.Sin(v.Yaw), fz = MathF.Cos(v.Yaw), rx = -fz * s, rz = fx * s;
        var reach = p + h + hl; var half = _g.Half; int x0 = HashAxis(v.X - reach, half), x1 = HashAxis(v.X + reach, half), z0 = HashAxis(v.Z - reach, half), z1 = HashAxis(v.Z + reach, half);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                ref var m = ref _hashAt[e]; if (m.Side != Side.Humans || m.InTrench || m.Inside || m.R >= 1 || m.I == truck) continue; ref var b = ref _b[m.I]; if (b.Riding || b.Act == Act.Dead || b.Charged >= start && start > 0) continue;
                float dx = b.X - v.X, dz = b.Z - v.Z, across = dx * rx + dz * rz, along = dx * fx + dz * fz; if (across < p - m.R || across > p + h + m.R || MathF.Abs(along) > hl + m.R) continue;
                b.Charged = start > 0 ? start : _tick; var push = new Vector3(rx, -1, rz); _h.Add(new Happening(HappeningKind.Hit, 0.5f, b.Id, v.Id, 255, b.X, b.Z, 0.8f, push * 4, MathF.Min(1, cd.TipCrush / MathF.Max(1, b.Full))));
                HurtPerson(m.I, cd.TipCrush * b.Dice.Range(0.6f, 1.3f), push * 4, 0.3f, 0.5f, _d.People.DownBlast, 0, LossCause.Vehicles); if (b.Act != Act.Dead) Knock(m.I, v, cd.CrushKnock, cd.CrushUp, cd.Lie, rx, rz, 4);
            } }
    }

    /// <summary>Its load is set down beside where it lands, as a pile (a runner's trip given up: DropRun); a crate its squad carries is set down (Drop).</summary>
    private void TipLoads(int t, int truck, in Body v)
    {
        var runs = _haul.Runs; for (var k = 0; k < runs.Length; k++) if (runs[k].Stage != 0 && runs[k].Man == truck) DropRun(k, false);
        for (var k = 0; k < _lifts.Length; k++) { ref readonly var l = ref _lifts[k]; if (l.Stage != LiftNone && (uint)l.Squad < (uint)_squads.Length && _squads[l.Squad].Truck == truck) Drop(k); }
    }

    /// <summary>The last rightRoll seconds of righting: it turns back onto its wheels at a steady rate; then it is an ordinary (maybe hurt) vehicle.</summary>
    private static void RightingStep(ref DriveState d)
    {
        var step = MathF.Abs(d.TipRate) * Dt; if (MathF.Abs(d.Tip) > step && step > 0) { d.Tip -= MathF.Sign(d.Tip) * step; return; }
        d.Tip = 0; d.TipRate = 0; d.Lies = 0; d.Righting = false; d.RightWork = 0; d.TipOver = false; d.TipBy = 0;
    }

    /// <summary>Team-seconds of righting on vehicle place t (Engineers at it, a Construction Vehicle's scoop). Enough (rightSeconds x rightTeams, from the roof x 1.5): it begins to come
    /// back over (rightRoll seconds). One thread.</summary>
    private void RightBy(int t, float team)
    {
        if ((uint)t >= TruckSlots) return; ref var d = ref _drive[t]; ref var b = ref _b[FirstTruck + t]; if (d.Id != b.Id || d.Lies == 0 || d.Righting) return; var k = DK(b.Kind);
        d.RightWork += team; var need = MathF.Max(1, k.RightSeconds) * MathF.Max(1, k.RightTeams) * (d.Lies == 2 ? 1.5f : 1);
        if (d.RightWork >= need) { d.Righting = true; d.TipRate = MathF.Abs(d.Tip) / MathF.Max(0.2f, k.RightRoll); }
    }

    /// <summary>Vehicle place t lies on its side or roof and isn't being turned back yet: work for Engineers or a Construction Vehicle.</summary>
    private bool Righted(int t) { if ((uint)t >= TruckSlots) return false; ref readonly var d = ref _drive[t]; ref readonly var b = ref _b[FirstTruck + t]; return b.Act != Act.Dead && !b.Gone && d.Id == b.Id && d.Lies != 0 && !d.Righting; }

    /// <summary>The nearest vehicle lying on its side or roof within team q's reach that no other team rights. -1: none.</summary>
    private int ChooseTipped(Squad q)
    {
        var best = -1; var bd = float.MaxValue; var here = new Vector2(q.X, q.Z);
        for (var t = 0; t < TruckSlots; t++)
        {
            if (!Righted(t)) continue; var at = VehicleAt(t); if (q.Aide == 0 && !InReach(q, at)) continue; var taken = false; for (var k = 0; k < Infantry && !taken; k++) taken = k != q.I && _squads[k].Site == RepairBase + t && _squads[k].Able > 0;
            if (taken) continue; var d = Vector2.DistanceSquared(at, here); if (d < bd) { bd = d; best = t; }
        }
        return best;
    }
}
