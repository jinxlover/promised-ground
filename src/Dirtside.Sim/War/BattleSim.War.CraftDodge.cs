using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-rocket-bug, issue 80, its second part): what our aircraft do about Rocket bugs, by themselves. No button. Plan 20, section 6.4.
// - Around: on its way anywhere it goes round the rings of the known ones, if there is a way round. Where it is sent, and where it circles, is for whoever sends it (RingAt says if a place lies in a ring).
// - LookOut: its crew see a dart coming for it. They throw out a box of glowing clinker, hotter than the engine for clinker.burns seconds, and break: a Sparrow across the dart's way, the others
//   toward our side, all down to clinker.low, where the warm ground hides an engine.
// - Shaken off: no box left, it goes home ("Rocket bug"). With one left it goes on with what it was told (CraftShookOff: a Sparrow with its load still on comes round once more).
// - Clinker is an ordinary fall (Launch, HotClinker) that a dart can choose (Chooses). Where it lands it burns whoever stands there.
// One thread (StepWar). Nothing is made while the war runs. CraftSlot.Breaks is the only thing kept.
public sealed partial class BattleSim
{
    private BattleData.ClinkerData Ck => _d.Clinker;
    /// <summary>v0310-strike: it has shaken off the last dart and has clinker left, and is not on its way home. With its load not yet let go it goes round once more, from another side.</summary>
    partial void CraftShookOff(int k);

    /// <summary>Five times a second, in the air: is a dart coming for it that its crew can see?</summary>
    private void LookOut(int k)
    {
        ref var c = ref _craft[k]; if ((_tick + k) % 4 != 0 || !Aloft(c)) return; var near = float.MaxValue; var dart = -1;
        for (var j = 0; j < _darts.Length; j++)
        {
            ref readonly var m = ref _darts[j]; if (m.Number == 0 || m.Target != c.Number) continue; var d = Vector3.Distance(new(m.X, m.Y, m.Z), new(c.X, c.Y, c.Z)); if (d >= near || HillBetween(m.X, m.Y, m.Z, c.X, c.Y, c.Z)) continue; near = d; dart = j;
        }
        if (dart < 0)
        {
            if (c.Breaks == 0 || _tick < c.Breaks) return; c.Breaks = 0; if (c.Boxes <= 0) HomeCraft(k, CraftWhy.RocketBug); else if (!c.Home) CraftShookOff(k); return;
        }
        if (c.Boxes > 0 && near > Ck.Late && near <= Ck.Throws && !ClinkerOut(c.Number)) ThrowClinker(ref c);
        if (!CanBreak(c) || SceneHolds(c.Number) /* v0310-spectate */) return; if (c.Breaks == 0) c.BreakYaw = BreakWay(c, _darts[dart]); c.Breaks = (int)_tick + Math.Max(1, (int)(Ck.Breaks * ISimView.TicksPerSecond));
    }

    /// <summary>It can leave what it is doing: not while it climbs away or lands, and not with men on its ropes.</summary>
    private static bool CanBreak(in CraftSlot c) => c.Doing is CraftDoing.Flying or CraftDoing.Circling or CraftDoing.Attacking or CraftDoing.Hovering;

    private float BreakWay(in CraftSlot c, in DartSlot m)
    {
        var ship = _w!.Ship; if (!NeedsRun(CraftKindOf(c))) return Dist(c.X, c.Z, ship.X, ship.Z) < 100 ? c.Yaw : MathF.Atan2(ship.X - c.X, ship.Z - c.Z);
        var way = MathF.Atan2(m.VX, m.VZ); float a = way + MathF.PI / 2, b = way - MathF.PI / 2; if (MathF.Abs(Angle(c.Yaw, b)) < MathF.Abs(Angle(c.Yaw, a))) (a, b) = (b, a); return OnMap(c, a, 300) || !OnMap(c, b, 300) ? a : b;
    }
    private bool OnMap(in CraftSlot c, float yaw, float far) { var edge = _g.Half - 30; return MathF.Abs(c.X + MathF.Sin(yaw) * far) < edge && MathF.Abs(c.Z + MathF.Cos(yaw) * far) < edge; }

    /// <summary>A tick of breaking away, in place of what it was told (FlyCraft). False: it isn't.</summary>
    private bool BreaksAway(int k, ref CraftSlot c, BattleData.AircraftData a)
    {
        if (c.Breaks == 0 || !CanBreak(c)) return false; c.Doing = CraftDoing.Flying; c.Firing = false; LookAheadOf(k, ref c); c.Wheels = MathF.Max(0, c.Wheels - Dt / 4); float gx = c.X + MathF.Sin(c.BreakYaw) * 300, gz = c.Z + MathF.Cos(c.BreakYaw) * 300; var speed = WithEngines(c, a.Speed);
        if (NeedsRun(a)) OnWings(ref c, a, gx, gz, speed); else OnFans(ref c, a, gx, gz, speed);
        var want = Math.Clamp((MathF.Max(_g.Drawn(c.X, c.Z), c.Top) + Ck.Low - c.Y) * 0.8f, -Ck.Dive, _d.Craft.Climb); c.Rise += Math.Clamp(want - c.Rise, -20 * Dt, 20 * Dt); c.Y += c.Rise * Dt; NotUnder(ref c, 4); return true;
    }

    // ---- Clinker

    /// <summary>Seconds since this fall left its aircraft. Left is when it did.</summary>
    private float ClinkerAge(in Flying f) => _tick * Dt - f.Left;
    /// <summary>A box of this aircraft's is still hot in the air.</summary>
    private bool ClinkerOut(int craft) { for (var n = 0; n < _flyN; n++) if (_fly[n].What == HotClinker && _fly[n].Craft == craft && ClinkerAge(_fly[n]) < Ck.Burns) return true; return false; }

    private void ThrowClinker(ref CraftSlot c)
    {
        var edge = _g.Half - 5; var after = MathF.Max(0.2f, MathF.Sqrt(2 * MathF.Max(0.1f, c.Y - _g.Drawn(c.X, c.Z)) / global::Dirtside.Sim.Planet.Gravity)); var on = c.Speed * 0.4f * after; // the air stops it soon: it falls well behind. By its own speed: WasX is X until it has flown this tick
        float x = Math.Clamp(c.X + MathF.Sin(c.Yaw) * on, -edge, edge), z = Math.Clamp(c.Z + MathF.Cos(c.Yaw) * on, -edge, edge);
        var was = _flyN; Launch(HotClinker, x, z, after, 0, 0, new RoundFrom(c.X, c.Y, c.Z, _tick * Dt, RoundKind.Clinker)); if (_flyN == was) return; _fly[was].Craft = c.Number; c.Boxes--;
    }

    /// <summary>Chooses: the clinker falling now that is still hot, if one pulls more than best. A dart nearer than clinker.late to it is not fooled any more, unless it goes for it already (had: its Serial).</summary>
    private void ClinkerPulls(ref DartSlot m, Vector3 dir, float cone, int had, ref float best)
    {
        var now = _tick * Dt; var at = new Vector3(m.X, m.Y, m.Z); for (var n = 0; n < _flyN; n++)
        {
            ref readonly var f = ref _fly[n]; if (f.What != HotClinker || now - f.Left >= Ck.Burns) continue; var p = RoundPath.At(new(f.FromX, f.FromY, f.FromZ), new(f.X, f.ToY, f.Z), f.Due - f.Left, now - f.Left); var to = p - at; var d = MathF.Max(1, to.Length());
            var pull = Ck.Heat / (d * d); if (pull <= best || d < Ck.Late && f.Serial != had || Vector3.Dot(to, dir) < cone * d || HillBetween(m.X, m.Y, m.Z, p.X, p.Y, p.Z)) continue; best = pull; m.Target = 0; m.Hot = true; m.Clinker = f.Serial; m.HotX = p.X; m.HotY = p.Y; m.HotZ = p.Z;
        }
    }

    /// <summary>Clinker comes down: a small fire of nobody's, on grass, on a wood, on our own men.</summary>
    partial void DartLands(in Flying f, float at, ref bool took) { if (f.What != HotClinker) return; took = true; LeaveFire(f.X, f.Z, -1, at, Ck.Wide, Ck.Fire, _d.Flame.Hot); }

    // ---- Round the rings

    /// <summary>It is on its way to gx, gz: where it must steer now to keep out of the known Rocket bugs' rings. Left as it is when the way is free, when the goal itself or the aircraft lies in the ring, and when
    /// there is no way round on the map.</summary>
    private void Around(in CraftSlot c, ref float gx, ref float gz)
    {
        var any = false; for (var k = 0; k < _rocketMarks.Length && !any; k++) any = MarkFresh(_rocketMarks[k]); if (!any) return; var left = Dist(c.X, c.Z, gx, gz); if (left < 1) return;
        var goal = MathF.Atan2(gx - c.X, gz - c.Z); var best = float.MaxValue; var go = goal; for (var side = -1; side <= 1; side += 2)
        {
            var off = 0f; var free = false; for (var n = 0; n < 12 && off < 2.6f; n++)
            {
                if (!RingAhead(c, goal + side * off, left, gx, gz, out var past, side)) { free = true; break; }
                var next = side * Angle(goal, past); off = next > off + 0.01f ? next : off + 0.1f; // always further round, so it ends
            }
            if (!free || off > 0 && !OnMap(c, goal + side * off, MathF.Min(left, 300))) continue; var cost = off + 0.15f * MathF.Abs(Angle(c.Yaw, goal + side * off)); if (cost < best) { best = cost; go = goal + side * off; }
        }
        if (go == goal) return; var far = MathF.Max(left, 300); gx = c.X + MathF.Sin(go) * far; gz = c.Z + MathF.Cos(go) * far;
    }

    /// <summary>A known ring lies across the way along yaw, within left metres. past: the way that just clears it on this side.</summary>
    private bool RingAhead(in CraftSlot c, float yaw, float left, float gx, float gz, out float past, int side)
    {
        past = yaw; float sx = MathF.Sin(yaw), sz = MathF.Cos(yaw), r = Sn.Reach + Ck.Margin; for (var k = 0; k < _rocketMarks.Length; k++)
        {
            ref readonly var m = ref _rocketMarks[k]; if (!MarkFresh(m)) continue; float dx = m.X - c.X, dz = m.Z - c.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < Sn.Reach * 0.9f || Dist(gx, gz, m.X, m.Z) < r) continue;
            var along = dx * sx + dz * sz; var across = MathF.Abs(dx * sz - dz * sx); if (along <= 0 || across >= r * 0.995f || along - MathF.Sqrt(r * r - across * across) > left) continue;
            past = MathF.Atan2(dx, dz) + side * (MathF.Asin(MathF.Min(1, r / d)) + 0.02f); return true;
        }
        return false;
    }
}
