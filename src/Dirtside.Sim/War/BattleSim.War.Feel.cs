using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.4 (v034-hive, B26; plan section 8): the Listening floor (our soldiers' "Feeler pit"). Every feeling.every seconds each standing floor feels, within feeling.reach, three things of ours:
// wheels moving, men digging, men walking or running (crawling and standing still are not felt). Each kind felt gives one mark at its middle, moved by up to feeling.blur: news for the
// Hive as any sighting is, stamped by the floor's circle (it travels by Psybug as all news does), and for the bug player a rough ring shown feeling.lasts seconds (CopyTremors): the mirror
// of the rings we see over their tunnels. Never exact, no sound, nothing drawn for us. One thread, nothing made per tick.
public sealed partial class BattleSim
{
    private void Feel()
    {
        var w = _w!; var fd = _d.Feeling; var every = Math.Max(1, (int)(MathF.Max(1, fd.Every) * ISimView.TicksPerSecond)); if (_tick % every >= ISimView.TicksPerSecond) return; // once each feeling.every s (this second)
        var reach = MathF.Max(0, fd.Reach); if (reach <= 0) return; var r2 = reach * reach;
        foreach (var s in w.Buildings)
        {
            if (s.Side != Side.Bugs || !s.Stands || KindOf(s).Does != Purpose.Feeler) continue;
            float wx = 0, wz = 0, dx = 0, dz = 0, mx = 0, mz = 0; int wn = 0, dn = 0, mn = 0;
            for (var i = 0; i < FirstBug && i < _b.Length; i++)
            {
                ref readonly var b = ref _b[i]; if (!b.Able || b.Gone || b.Side != Side.Humans || b.Within >= 0) continue; var ex = b.X - s.X; var ez = b.Z - s.Z; if (ex * ex + ez * ez > r2) continue;
                if (IsVehicle(i)) { if (b.VX * b.VX + b.VZ * b.VZ > 1) { wx += b.X; wz += b.Z; wn++; } continue; }
                if (b.Riding) continue; if (b.Act == Act.Dig) { dx += b.X; dz += b.Z; dn++; } else if (b.Act is Act.Walk or Act.Run) { mx += b.X; mz += b.Z; mn++; }
            }
            var by = CircleAt(s.X, s.Z);
            if (wn > 0) Felt(wx / wn, wz / wn, wn, true, by, fd); if (dn > 0) Felt(dx / dn, dz / dn, dn, false, by, fd); if (mn > 0) Felt(mx / mn, mz / mn, mn, false, by, fd);
        }
    }

    /// <summary>One felt mark, moved by up to feeling.blur: news for the Hive (when the floor stands in a circle) and a rough ring for the bug player's eyes.</summary>
    private void Felt(float x, float z, int many, bool wheels, int by, BattleData.FeelingData fd)
    {
        var blur = MathF.Max(0, fd.Blur); float a = _dice.Range(0, MathF.Tau), r = blur * MathF.Sqrt(_dice.Unit()); x += r * MathF.Sin(a); z += r * MathF.Cos(a);
        var edge = _g.Half - 1; x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge);
        if (by >= 0) Spotted(x, z, many, wheels, by);
        var m = _hive; var k = (int)((uint)m.FeltN % (uint)m.FeltX.Length); m.FeltX[k] = x; m.FeltZ[k] = z; m.FeltR[k] = MathF.Max(8, blur); m.FeltAt[k] = _tick; m.FeltN = (k + 1) % m.FeltX.Length;
    }

    /// <summary>CopyTremors, after the Lychs': the bug player's felt rings, fading over feeling.lasts (its own eyes only).</summary>
    partial void FeltTremors(Span<TremorView> into, ref int n)
    {
        if (_w is null || !BugEyes) return; var m = _hive; var lasts = MathF.Max(1, _d.Feeling.Lasts);
        for (var k = 0; k < m.FeltAt.Length && n < into.Length; k++) { if (m.FeltAt[k] < 0) continue; var age = (_tick - m.FeltAt[k]) * Dt / lasts; if (age < 0 || age >= 1) continue; into[n++] = new TremorView(m.FeltX[k], m.FeltZ[k], m.FeltR[k], 0.9f * (1 - age) + 0.1f); }
    }
}
