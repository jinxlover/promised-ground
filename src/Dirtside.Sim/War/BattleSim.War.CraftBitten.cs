namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-minds, issue 85): bugs at an aircraft that stands on the ground: a lifter with its ramp down, one that set down hit, one on an apron. It is nobody's body, so no bug would look for it: whoever is near one, with
// nobody of ours to fight, runs to its hull and bites. So landing among bugs costs something (plan 20, 5.5), and a raid on a strip can burn what stands there.
// The bug's own tick (many threads) reads the list of aircraft, which nobody changes meanwhile, and writes itself and a deed; the deed pass (one thread) hurts the aircraft. Nothing is made.
public sealed partial class BattleSim
{
    /// <summary>When our side was last told that bugs are at an aircraft (it stops fast time, as a building hurt does).</summary>
    private int _bittenAt = -100000;
    /// <summary>The aircraft that stand on the ground, by their places in the list, and how many: every bug asks this, so it is short. Worked out each tick (StepHiveAir); asked again before anything is done.</summary>
    [Save.Made("worked out every tick")] private readonly int[] _craftDown = new int[MostCraft]; [Save.Made("worked out every tick")] private int _craftDownN;

    private void FindCraftDown() { _craftDownN = 0; for (var k = 0; k < _craft.Length; k++) if (_craft[k].Number != 0 && _craft[k].Hp > 0 && !Aloft(_craft[k]) && !Downed(_craft[k].Doing)) _craftDown[_craftDownN++] = k; }

    /// <summary>After its fight and before its orders. True: that was its tick.</summary>
    private bool BitesCraft(int i, ref Body b, Household h, ref Task t, BattleData.KindData k, float pace, FxList fx)
    {
        if (_craftDownN == 0 || !h.Awake || h.Forced && t.Duty != Duty.Attack || b.InTrench || b.Climb > 0 || b.Role is not (Role.Swarm or Role.Shield or Role.Bier or Role.Biter) || t.Duty is not (Duty.Attack or Duty.Mass or Duty.Rest)) return false;
        const float Far = 12; /* half the longest aircraft, and more */ var best = -1; var bd = t.Duty == Duty.Attack ? Ha.BiteFar : Ha.BiteHome; float bx = 0, bz = 0; for (var j = 0; j < _craftDownN; j++)
        {
            var n = _craftDown[j]; ref readonly var c = ref _craft[n]; if (MathF.Abs(c.X - b.X) > bd + Far || MathF.Abs(c.Z - b.Z) > bd + Far || c.Number == 0 || c.Hp <= 0 || Aloft(c) || Downed(c.Doing)) continue; HullAt(c, b.X, b.Z, out var x, out var z); var d = Dist(b.X, b.Z, x, z); if (d < bd) { bd = d; best = n; bx = x; bz = z; }
        }
        if (best < 0) return false; float dx = bx - b.X, dz = bz - b.Z; var arm = k.Radius + k.Reach; var run = bd > arm;
        if (run) // straight at it; a wall in the way (its hangar's) is what Gnaws is for
        {
            float ux = dx / bd, uz = dz / bd, ahead = k.Radius + 0.7f; if (_g.OwnerAt(b.X + ux * ahead, b.Z + uz * ahead) != 0) return false; var v = k.Run * pace; Round2(ref b, ref ux, ref uz); Move(i, ref b, ux * v, uz * v, true); Do(ref b, Act.Run); return true;
        }
        Move(i, ref b, 0, 0, false); if (dx * dx + dz * dz > 0.01f) b.Yaw = b.AimYaw = Turn(b.Yaw, MathF.Atan2(dx, dz), k.Turn * Dt); if (b.Cool > 0) { if (b.Act != Act.Strike || b.ActTime > 0.8f) Do(ref b, Act.Idle); return true; }
        b.Cool = k.Pause * b.Dice.Range(0.8f, 1.3f); b.Act = Act.Strike; b.ActTime = 0; ref var f = ref fx.Add(FxKind.Wall, i); f.P = -1 - best; f.Q = k.Strike; f.X = bx; f.Z = bz; f.At = 0.4f; return true;
    }

    /// <summary>The point of an aircraft's hull nearest to x, z: along its length, half its height to each side. Any thread.</summary>
    private void HullAt(in CraftSlot c, float x, float z, out float hx, out float hz)
    {
        var a = CraftKindOf(c); float half = a.Tall / 2, along = MathF.Max(0, a.Long / 2 - half), s = MathF.Sin(c.Yaw), n = MathF.Cos(c.Yaw), m = Math.Clamp((x - c.X) * s + (z - c.Z) * n, -along, along), px = c.X + s * m, pz = c.Z + n * m, ox = x - px, oz = z - pz, d = MathF.Sqrt(ox * ox + oz * oz);
        if (d <= half) { hx = x; hz = z; return; } hx = px + ox / d * half; hz = pz + oz / d * half;
    }

    /// <summary>WallStruck, P below nought: a bite at the aircraft in place -1 - P of the list, if it still stands there. One thread.</summary>
    private void CraftStruck(in Fx f)
    {
        var k = -1 - (int)f.P; if ((uint)k >= (uint)_craft.Length) return; ref readonly var c = ref _craft[k]; if (c.Number == 0 || c.Hp <= 0 || Aloft(c) || Downed(c.Doing)) return; HurtCraft(k, f.Q * MathF.Max(0.01f, Ha.Bite));
        Fought(f.X, f.Z); _w!.Squares.Heat(f.X, f.Z, _tick + 200); if (_tick - _bittenAt > 30 * ISimView.TicksPerSecond) Lost(); _bittenAt = (int)_tick;
    }
}
