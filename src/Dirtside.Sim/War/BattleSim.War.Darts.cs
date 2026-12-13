using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-rocket-bug, issue 80): a Rocket bug's darts in the air. Plan 20, section 6.1. A missile to our men, a dart here, a stalk to the bug player.
// - It feels heat and nothing else, and it chases: it turns toward where the heat is now, never ahead of it. Five times a second it chooses the hottest, nearest thing in front of it (Chooses): an engine, or a
//   fire, which is hotter. A hill or the warm ground hides an engine from it. With nothing to feel it flies straight on.
// - After its push it slows; after snuffer.reach metres it is spent and falls.
// - Each tick's way is swept, against the way each aircraft went in the same tick, and against the ground and the buildings (FlyDart).
// - It may outlive its aircraft (FreeCraft sets Target to 0) and the bug that sent it (From is an Id, looked up by SlotOf).
// One thread (StepWar). Nothing is made while the war runs.
public sealed partial class BattleSim
{
    partial void StepDarts()
    {
        if (SnufferKind < 0) return; if (_snuff.Length != _b.Length) Array.Resize(ref _snuff, _b.Length);
        var now = _tick % ISimView.TicksPerSecond; if (now == 13) { FindSnuffers(); PostSnuffers(); StepRocketMarks(); } if (now % 10 == 3) SeeCraft();
        for (var n = 0; n < _snufferN; n++) StepSnuffer(_snuffers[n]);
        StepScalds(); for (var k = 0; k < _darts.Length; k++) if (_darts[k].Number != 0) FlyDart(k);
    }

    /// <summary>How many darts this Rocket bug has in the air; all: everybody's.</summary>
    private int DartsUp(int from, out int all) { all = 0; var n = 0; for (var k = 0; k < _darts.Length; k++) if (_darts[k].Number != 0) { all++; if (_darts[k].From == from) n++; } return n; }

    /// <summary>A dart leaves its stalk, toward what it was raised for. Its aircraft gone by now: it stays where it is.</summary>
    private void LetGo(in Body b, ref SnuffState w)
    {
        var tip = StalkTip(b, w.Stem); var y = tip.Y; Vector3 at; var c = w.Mark != 0 ? CraftAt(w.Mark) : -1; if (c >= 0) at = new(_craft[c].X, _craft[c].Y, _craft[c].Z); else if (w.Fire) at = new(w.FireX, _g.Drawn(w.FireX, w.FireZ), w.FireZ); else return;
        var k = TakeDart(b.Id, c >= 0 ? w.Mark : 0); if (k < 0) return; ref var m = ref _darts[k]; m.X = tip.X; m.Y = y; m.Z = tip.Z; m.Serial = ++_roundsUp; if (c < 0) { m.Hot = true; m.HotX = at.X; m.HotY = at.Y; m.HotZ = at.Z; }
        var lean = MathF.Cos(Sn.Stalk); var dir = new Vector3(MathF.Sin(b.Yaw) * lean, MathF.Sin(Sn.Stalk), MathF.Cos(b.Yaw) * lean); // along its stalk; it bends over as fast as it turns
        m.VX = dir.X * Sn.Slow; m.VY = dir.Y * Sn.Slow; m.VZ = dir.Z * Sn.Slow; w.Darts--; w.Fired++; w.Wait = Sn.Gap; if (c < 0) { w.HomeWait = Sn.HomeEvery; w.Fire = false; }
        _h.Add(new Happening(HappeningKind.Shot, 0.5f, b.Id, -1, SnufferDart, tip.X, tip.Z, y - _g.Drawn(tip.X, tip.Z), dir, 30)); RocketSeen(b, c);
    }

    /// <summary>v0310-bugs-seen: where the nose of a missile on this stalk is (0 its far left, 3 its far right) when the stalk is up. Measured on the model's own launch clips; the bug faces (sin yaw, cos yaw).</summary>
    private Vector3 StalkTip(in Body b, int stem)
    {
        float s = MathF.Sin(b.Yaw), c = MathF.Cos(b.Yaw), off = (Math.Clamp(stem, 0, 3) - 1.5f) * Sn.TipApart; return new(b.X - s * Sn.TipBack - c * off, _g.Drawn(b.X, b.Z) + Sn.TipUp, b.Z - c * Sn.TipBack + s * off);
    }

    private void FlyDart(int k)
    {
        ref var m = ref _darts[k]; var d = Sn; m.Age += Dt; var v = new Vector3(m.VX, m.VY, m.VZ); var speed = MathF.Max(1, v.Length()); var dir = v / speed;
        if (m.Far < d.Reach)
        {
            speed = m.Age <= d.Push ? MathF.Min(d.Fast, speed + (d.Fast - d.Slow) / MathF.Max(Dt, d.Push) * Dt) : MathF.Max(d.Slow, speed - d.Slows * Dt);
            // It leaves almost straight up, so what it was raised for is not in front of it yet: it keeps to that until it has bent over far enough to feel it. From then on it chooses for itself.
            if (!m.Bent) { var t = m.Target != 0 ? CraftAt(m.Target) : -1; if (t < 0 && !m.Hot) m.Bent = true; else { var to0 = (t >= 0 ? new Vector3(_craft[t].X, _craft[t].Y, _craft[t].Z) : new Vector3(m.HotX, m.HotY, m.HotZ)) - new Vector3(m.X, m.Y, m.Z); m.Bent = Vector3.Dot(to0, dir) >= MathF.Cos(d.Cone) * to0.Length(); } }
            if (m.Bent && m.Age >= d.Blind && (_tick + k) % 4 == 0) Chooses(ref m, dir);
            var c = m.Target != 0 ? CraftAt(m.Target) : -1; if (c < 0) m.Target = 0; if (c >= 0 || m.Hot) dir = Toward(dir, (c >= 0 ? new Vector3(_craft[c].X, _craft[c].Y, _craft[c].Z) : new Vector3(m.HotX, m.HotY, m.HotZ)) - new Vector3(m.X, m.Y, m.Z), d.Turn * Dt); v = dir * speed;
        }
        else v.Y -= global::Dirtside.Sim.Planet.Gravity * Dt; // spent: it falls
        var from = new Vector3(m.X, m.Y, m.Z); var to = from + v * Dt; var part = 2f; var hit = -1;
        for (var c = 0; c < _craft.Length; c++)
        {
            ref readonly var a = ref _craft[c]; if (a.Number == 0 || !Aloft(a)) continue; var r0 = from - new Vector3(a.WasX, a.WasY, a.WasZ); var r1 = to - new Vector3(a.X, a.Y, a.Z); var way = r1 - r0; var l = way.LengthSquared();
            var t = l < 1e-6f ? 0 : Math.Clamp(-Vector3.Dot(r0, way) / l, 0, 1); if ((r0 + way * t).LengthSquared() > d.Hit * d.Hit || t >= part) continue; part = t; hit = c;
        }
        var ground = Lands(from, to, hit >= 0 ? part : 1, out var at); if (ground) { DartDown(k, at); return; } if (hit >= 0) { DartStrikes(k, hit, from + (to - from) * part, dir); return; }
        m.X = to.X; m.Y = to.Y; m.Z = to.Z; m.VX = v.X; m.VY = v.Y; m.VZ = v.Z; m.Far += speed * Dt; var edge = _g.Half - 2; if (MathF.Abs(m.X) > edge || MathF.Abs(m.Z) > edge) FreeDart(k);
    }

    private static Vector3 Toward(Vector3 dir, Vector3 to, float most)
    {
        var l = to.Length(); if (l < 0.01f) return dir; var want = to / l; var cos = Math.Clamp(Vector3.Dot(dir, want), -1, 1); if (MathF.Acos(cos) <= most) return want;
        var side = want - dir * cos; if (side.LengthSquared() < 1e-6f) side = Vector3.Cross(dir, MathF.Abs(dir.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX); return Vector3.Normalize(dir * MathF.Cos(most) + Vector3.Normalize(side) * MathF.Sin(most));
    }

    /// <summary>The hottest, nearest thing in front of it: an engine is 1, a fire snuffer.fireHeat, falling clinker clinker.heat, each less with the square of its distance.</summary>
    private void Chooses(ref DartSlot m, Vector3 dir)
    {
        var at = new Vector3(m.X, m.Y, m.Z); var cone = MathF.Cos(Sn.Cone); var best = 0f; var had = m.Clinker; m.Target = m.Clinker = 0; m.Hot = false;
        for (var k = 0; k < _craft.Length; k++)
        {
            ref readonly var c = ref _craft[k]; if (c.Number == 0 || !Aloft(c)) continue; var to = new Vector3(c.X, c.Y, c.Z) - at; var d = MathF.Max(1, to.Length()); var pull = 1 / (d * d);
            if (pull <= best || Vector3.Dot(to, dir) < cone * d || Hidden(c, d) || HillBetween(m.X, m.Y, m.Z, c.X, c.Y, c.Z)) continue; best = pull; m.Target = c.Number;
        }
        var now = _tick * Dt; for (var k = 0; k < _fireN; k++)
        {
            ref readonly var f = ref _fires[k]; if (f.Until <= now) continue; float dx = f.X - m.X, dz = f.Z - m.Z; var flat = dx * dx + dz * dz; if (Sn.FireHeat / MathF.Max(1, flat) <= best) continue;
            var y = _g.Drawn(f.X, f.Z) + 0.5f; var to = new Vector3(dx, y - m.Y, dz); var d = MathF.Max(1, to.Length()); var pull = Sn.FireHeat / (d * d); if (pull <= best || Vector3.Dot(to, dir) < cone * d || HillBetween(m.X, m.Y, m.Z, f.X, y, f.Z)) continue;
            best = pull; m.Target = 0; m.Hot = true; m.HotX = f.X; m.HotY = y; m.HotZ = f.Z;
        }
        ClinkerPulls(ref m, dir, cone, had, ref best); // BattleSim.War.CraftDodge.cs
    }

    /// <summary>The height of the tallest kind of building: a dart above it looks at none of them.</summary>
    private float Tallest { get { if (_tallest == 0) foreach (var d in _d.Buildings) _tallest = MathF.Max(_tallest, d.Height); return _tallest; } }
    [Save.Made("worked out from the data when first asked")] private float _tallest;

    /// <summary>Whether its way, up to part of it, goes into the ground or a building, and where.</summary>
    private bool Lands(Vector3 from, Vector3 to, float part, out Vector3 at)
    {
        var n = Math.Max(1, (int)(Vector3.Distance(from, to) / 3)); var list = _w!.Buildings; for (var j = 1; j <= n; j++)
        {
            var t = part * j / n; at = from + (to - from) * t; var floor = _g.Drawn(at.X, at.Z); if (at.Y <= floor) { at.Y = floor; return true; } if (at.Y - floor > Tallest) continue;
            for (var s = 0; s < list.Count; s++) { var o = list[s]; if (o.Ruin || o.Built <= 0) continue; var kind = KindOf(o); var r = MathF.Min(kind.HalfWide, kind.HalfDeep); if (MathF.Abs(o.X - at.X) < r && MathF.Abs(o.Z - at.Z) < r && at.Y < floor + kind.Height) return true; }
        }
        at = to; return false;
    }

    /// <summary>It comes down: wet salt, and the fires there go out. The picture and the sound are told, or they would burn on. A burning building's own is lit again within a second (KeepBlaze).</summary>
    private void DartDown(int k, Vector3 at)
    {
        var by = SlotOf(_darts[k].From); var up = MathF.Max(0.3f, at.Y - _g.Drawn(at.X, at.Z)); FreeDart(k); var now = _tick * Dt; for (var c = 0; c < _fireN; c++)
        {
            ref var f = ref _fires[c]; if (f.Until <= now || Dist(f.X, f.Z, at.X, at.Z) >= Sn.Wet + f.R) continue; f.Until = now; if (!OwnBlaze(f)) _h.Add(new Happening(HappeningKind.Fire, 0.5f, -1, Happening.PutOut, 3, f.X, f.Z, 0, default, f.R * 2));
        }
        _nobodys = by < 0; Blast(at.X, at.Z, up, SnufferDart, by: by < 0 ? FirstBug : by, struck: -1, at: 0.5f); _nobodys = false; // whoever sent it may be long dead
    }

    /// <summary>Into an engine: it goes out and cracks. The first one lets a Lifter Mach 1 carry on; with half its engines out an aircraft turns home, and by its health it sets down or is lost (CraftHurt, CraftLost).</summary>
    private void DartStrikes(int k, int craft, Vector3 at, Vector3 dir)
    {
        var from = _darts[k].From; FreeDart(k); ref var c = ref _craft[craft]; var number = c.Number; _h.Add(new Happening(HappeningKind.Blast, 0.5f, from, -1, SnufferDart, at.X, at.Z, MathF.Max(0, at.Y - _g.Drawn(at.X, at.Z)), dir, Sn.Kg));
        var engines = Math.Clamp(CraftKindOf(c).Engines, 1, 8); var was = BitOperations.PopCount((uint)c.EnginesOut); HurtCraft(craft, Sn.Damage); if (c.Number != number || c.Hp <= 0) return;
        if (BitOperations.PopCount((uint)c.EnginesOut) == was) for (var e = 0; e < engines; e++) if ((c.EnginesOut >> e & 1) == 0) { c.EnginesOut |= (byte)(1 << e); break; }
        if (BitOperations.PopCount((uint)c.EnginesOut) * 2 >= engines) HomeCraft(craft, CraftWhy.RocketBug);
    }

    partial void DartBlast(int what, float size, ref (float Kg, float Damage, float Pen) r) { if (what == SnufferDart) r = (Sn.Kg, Sn.Harm, 0); }
    partial void DartVs(int what, ref float vs) { if (what == SnufferDart) vs = 0; }

    /// <summary>CopyRounds: each dart as a short leg, new each tick under the same Serial: from where it is now to where it will be a quarter of a second on. Its burst is its Blast.</summary>
    private void DartsOut(Span<RoundView> into, ref int n)
    {
        var now = _tick * Dt; const float leg = 0.25f;
        for (var k = 0; k < _darts.Length && n < into.Length; k++) { ref readonly var m = ref _darts[k]; if (m.Number != 0) into[n++] = new RoundView(m.Serial, RoundKind.Dart, Side.Bugs, m.X, m.Y, m.Z, m.X + m.VX * leg, m.Y + m.VY * leg, m.Z + m.VZ * leg, now, now + leg); }
    }
}
