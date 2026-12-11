using System.Numerics;

namespace Dirtside.Sim.Battle;

// Our flamer (kit "Burner", plan K): a man with a bottle and a pipe. TRACK "kit-vet" OWNS THIS FILE.
// He throws a gout at what he aims at, within weapons.json flamer.most, burning fuel from his weapon's magazine (refilled from rounds crates like any magazine).
// Fire hurts the bugs where it lands (flame.wide), never our own men, and a bug it kills is burnt to nothing: no body is left to carry home (BroughtHome never sees it).
// v0.1.1 (track bugrules): it burns the bug works it lands on too (weapons.json flamer.vsBuildings); one that falls to it is burnt and leaves char.
public sealed partial class BattleSim
{
    /// <summary>Aims and throws one gout. Many threads: writes only his own body and deeds (FxKind.Flame with W = 1, ours).</summary>
    private void Flames(int i, ref Body b, BattleData.Weapon w, FxList fx)
    {
        ref var s = ref _s[b.Target]; var to = MathF.Atan2(s.X - b.X, s.Z - b.Z); b.AimYaw = b.Yaw = Turn(b.Yaw, to, 6 * Dt); if (b.Cool > 0 || MathF.Abs(Angle(b.Yaw, to)) > 0.15f) { if (b.Act != Act.Fire || b.ActTime > 0.35f) Do(ref b, Act.Aim); return; }
        float dx = s.X - b.X, dz = s.Z - b.Z; if (dx * dx + dz * dz > w.Most * w.Most) { Do(ref b, Act.Aim); return; }
        var fl = _d.Flame; b.Rounds = Math.Max(0, b.Rounds - Math.Max(1, w.Burst)); b.Cool = MathF.Max(0.2f, w.Pause) * b.Dice.Range(0.85f, 1.2f); b.Act = Act.Fire; b.ActTime = 0;
        ref var f = ref fx.Add(FxKind.Flame, i, b.Target); f.X = s.X + Bell(ref b.Dice) * fl.Spread; f.Z = s.Z + Bell(ref b.Dice) * fl.Spread; f.P = 1; f.W = 1; f.At = 0.3f;
        if (_tick - b.LastDeed > 120) { b.LastDeed = _tick; fx.Decide(i, false, Choice.Fire, Why.Dangerous, s.X, s.Z, b.Target); }
    }

    /// <summary>Our gout lands: a Shot from the pipe, fire on the ground, and every bug within flame.wide hurt by the flamer's damage. One thread (Carry).</summary>
    private void Torch(in Fx f)
    {
        ref var a = ref _b[f.A]; if (!a.Alive || a.Gone) return; float dx = f.X - a.X, dz = f.Z - a.Z, d = MathF.Max(0.5f, MathF.Sqrt(dx * dx + dz * dz)); var dir = Vector3.Normalize(new Vector3(dx / d, 0.15f, dz / d));
        _h.Add(new Happening(HappeningKind.Shot, f.At, a.Id, f.B < 0 ? -1 : _b[f.B].Id, 6, a.X + dir.X, a.Z + dir.Z, 1.0f, dir, 30)); Tally.Shots++; Fought(f.X, f.Z);
        var fl = _d.Flame; var w = _d.Flamer; var r = MathF.Max(0.5f, fl.Wide); _h.Add(new Happening(HappeningKind.Fire, f.At, -1, a.Id, (ushort)Math.Clamp(fl.Burn, 1, 600), f.X, f.Z, 0, default, r * 2));
        var half = _g.Half; int x1 = HashAxis(f.X + r, half);
        for (var cz = HashAxis(f.Z - r, half); cz <= HashAxis(f.Z + r, half); cz++)
            for (var cx = HashAxis(f.X - r, half); cx <= x1;) { var from = Along(cz, ref cx, x1, out var to); for (var e = from; e < to; e++)
            {
                var i = _hashAt[e].I; ref var b = ref _b[i]; if (b.Side != Side.Bugs || !b.Alive || b.Gone || b.Air > Mo.FlameReach /* v0.3.3 (v033-bomber): flame stays near the ground */) continue; float ex = b.X - f.X, ez = b.Z - f.Z, de = MathF.Sqrt(ex * ex + ez * ez); if (de > r + _d.Kinds[b.Kind].Radius) continue;
                var dmg = w.Damage * (1 - 0.4f * MathF.Min(1, de / r)) * b.Dice.Range(0.7f, 1.3f); b.Hurt = 1; if (_w is not null) Stung(_houses[b.Group], f.A);
                _h.Add(new Happening(HappeningKind.Hit, f.At, b.Id, a.Id, 255, b.X, b.Z, 0.5f, new Vector3(0, 1, 0), MathF.Min(1, dmg / b.Full))); b.Hp -= Mighty(dmg, b.Hp);
                if (b.Hp <= 0 && !Spared(ref b)) { Tally.ByRounds++; FireKill(true); /* v0.1.2 (app): records */ if (_w is not null) { _squads[a.Group].Kills++; Earned(f.A, b.Kind); } Kill(i, new Vector3(0, 1, 0), 0.3f, f.At); Ash(i); }
            } }
        FlameWorks(f.X, f.Z, r, w.Damage * MathF.Max(0, w.VsBuildings), f.A, f.At); if (_w is not null) CatchIn(f.X, f.Z, r); /* v0.3.5 (v035-siege, C13): our own gout lights our own buildings it lands on (BattleSim.War.Burning.cs) */ if (_w is not null) BurnDanger(f.X, f.Z, r); // v0.3.1 (03 B.1): where our flamer burns, the Hive remembers // v0.1.1: the bug works it lands on burn (BattleSim.War.BugRules.cs)
    }

    /// <summary>A bug burnt to death: nothing is left to carry home, and whoever carried it lets go.</summary>
    private void Ash(int i)
    {
        ref var b = ref _b[i]; if (b.Carrier >= 0 && b.Carrier < _b.Length && _b[b.Carrier].Carries == i) { _b[b.Carrier].Carries = -1; _b[b.Carrier].Load = 0; } b.Carrier = -1; b.Marked = false; b.Gone = true;
    }
}
