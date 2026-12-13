using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-lift, issue 82; docs/v0310/20-aircraft-plan.md 2.3): the machine gun at each side door of a Lifter Mach 1. They fire only while it stands with its doors open or hangs over its ropes, each at the nearest bug on its
// own side that comes within lifting.gunReach; never on its way, so a lifter is no gunship. The two who fire them fly the aircraft: they are no bodies, so nobody earns anything, as with a mine, and what they fire names the aircraft's Number below nought (as
// strike's and cover's do; BattleSim.War.Sight.cs, Hides, keeps that from bugs who don't watch the place). A round is the men's own machine
// gun's (weapons.json gun). One thread. Nothing is made.
public sealed partial class BattleSim
{
    /// <summary>The gun swung out into its doorway (lifter.vehicle.json): its pivot so far forward and up, its muzzle so far out. How far it turns from straight out, as metres along for each metre aside: sixty degrees toward the
    /// nose; toward the tail twenty-five, as its gunner is then in the wall, and ten with men on the ropes, who hang beside it (gun_limits).
    /// GunClear: nothing nearer to its muzzle than this is fired at (m). GunPast: a miss is drawn so many times as far as the bug.</summary>
    private const float GunF = 0.56f, GunU = 1.66f, GunOut = 2.6f, GunAhead = 1.73f, GunBack = 0.46f, GunRopes = 0.17f, GunClear = 0.5f, GunPast = 1.6f;

    private void DoorGuns(int k, float now)
    {
        ref var c = ref _craft[k]; var open = !Aloft(c) && c.Doors >= 1 || c.Doing == CraftDoing.Ropes; if (!open) { if (c.GunLeft != 0 || c.GunRight != 0 || c.Firing) { c.GunLeft = c.GunRight = 0; c.Firing = false; c.GunYaw = c.GunPitch = 0; } return; }
        if ((_tick + k) % LandLook == 0) { c.GunLeft = GunSees(c, -1); c.GunRight = GunSees(c, 1); c.Firing = c.GunLeft != 0 || c.GunRight != 0; } if (now < c.GunAt) return; c.GunAt = now + 1 / MathF.Max(0.5f, _d.Lifting.GunRate); GunFires(ref c, -1, c.GunLeft); GunFires(ref c, 1, c.GunRight);
    }

    /// <summary>The nearest bug that gun could hit, its Id + 1; 0 none.</summary>
    private int GunSees(in CraftSlot c, int side)
    {
        var reach = MathF.Max(5, _d.Lifting.GunReach); var from = OnField(c, GunF, side * GunOut); var high = HullHigh(c, GunF, side * GunOut, GunU); var half = _g.Half; var back = c.Doing == CraftDoing.Ropes ? GunRopes : GunBack; var best = -1; var bd = reach * reach; int x1 = HashAxis(c.X + reach, half);
        for (var cz = HashAxis(c.Z - reach, half); cz <= HashAxis(c.Z + reach, half); cz++)
            for (var cx = HashAxis(c.X - reach, half); cx <= x1;)
            {
                var a = Along(cz, ref cx, x1, out var to); for (var e = a; e < to; e++)
                {
                    ref readonly var n = ref _hashAt[e]; if (n.Side != Side.Bugs || n.Inside) continue; float dx = n.X - from.X, dz = n.Z - from.Y, d = dx * dx + dz * dz; if (d >= bd) continue; InFrame(c, n.X, n.Z, out var f, out var r); r = r * side - GunOut; f -= GunF; if (r < GunClear || f > r * GunAhead || f < -r * back) continue;
                    ref readonly var s = ref _s[n.I]; if (!s.Alive || !_g.Clear(from.X, high, from.Y, n.X, (s.Foot + s.Head) / 2, n.Z)) continue; bd = d; best = n.I;
                }
            }
        return best < 0 ? 0 : _b[best].Id + 1;
    }

    private void GunFires(ref CraftSlot c, int side, int at)
    {
        if (at == 0 || SlotOf(at - 1) is not (var t and >= 0) || !_b[t].Able) return; ref readonly var s = ref _s[t]; var from = OnField(c, GunF, side * GunOut); var high = HullHigh(c, GunF, side * GunOut, GunU); var w = _d.Gun; float y = (s.Foot + s.Head) / 2, dx = s.X - from.X, dz = s.Z - from.Y; var far = MathF.Sqrt(dx * dx + dz * dz + (y - high) * (y - high)); if (far < GunClear) return;
        var l = _d.Lifting; var hits = _dice.Chance(Math.Clamp(l.GunHit - far / MathF.Max(10, l.GunReach), l.GunLeast, MathF.Max(l.GunLeast, l.GunMost))); var dir = new Vector3(dx, y - high, dz) / far; if (!hits) dir = Vector3.Normalize(dir + new Vector3(_dice.Range(-l.GunLoose, l.GunLoose), _dice.Range(-l.GunLoose, l.GunLoose / 3) /* more of them low than high */, _dice.Range(-l.GunLoose, l.GunLoose))); var lift = high - _g.Drawn(from.X, from.Y); var moment = _dice.Unit() * 0.9f; var what = WeaponWhat(Role.Gunner);
        var ends = hits ? far : dir.Y < -0.01f ? MathF.Min(far * GunPast, (high - _g.Drawn(s.X, s.Z)) / -dir.Y) : far * GunPast; _h.Add(new Happening(HappeningKind.Shot, moment, -c.Number, hits ? _b[t].Id : -1, what, from.X, from.Y, lift, dir, w.Calibre)); _h.Add(new Happening(HappeningKind.Bolt, moment, -c.Number, hits ? _b[t].Id : -1, what, from.X, from.Y, lift, dir * ends, ends)); Tally.Shots++; Fought(from.X, from.Y);
        c.GunYaw = Angle(c.Yaw, MathF.Atan2(dir.X, dir.Z)); c.GunPitch = MathF.Asin(Math.Clamp(dir.Y, -1, 1)); if (!hits) return; Stung(_houses[_b[t].Group], -1); /* as a Billygoat's: it wakes the nest and points at nobody */ var f = default(Fx); f.Kind = FxKind.Round; f.A = 0; f.B = t; f.X = s.X; f.Z = s.Z; f.Y = MathF.Max(0.2f, y - _g.Drawn(s.X, s.Z)); f.DX = dir.X; f.DY = dir.Y; f.DZ = dir.Z; f.P = w.Pen; f.Q = w.Damage; f.At = moment; Round(f, what, false);
    }
}
