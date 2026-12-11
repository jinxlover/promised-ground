using System.Numerics;

namespace Dirtside.Sim.Battle;

// v034-sky (B17): the Gun nest's gun. A heavy machine gun on a post in a ring of sacks, open to the sky; its crew are a post crew (BattleSim.War.Posts.cs).
// - Its gunner fires on his own (his own thread, writes only himself and his post's gun): at bugs his side sees inside the nest's arc (war.json gunNest.arc, centred on the way the
//   building faces), within the machine gun's reach (weapons.json gun), never higher than the gun can lift (steer.nest.pitch), with a clear line from the muzzle (gunNest.muzzle high,
//   gunNest.out ahead of the post). The bunker gunner's rule (PortTarget, ShootFrom), from the gun's muzzle: the same rounds, the same machine gun to the ear and the eye.
// - Belts: gunNest.magazine rounds each, given from the post's rounds one spare at a time (StepPosts); he changes them himself, the loader at his side.
// - By hand (T on one of its crew, SteerMode.Nest with a post): the gun turns only across its arc, held left fires, R changes the belt; the eye just behind the gun.
public sealed partial class BattleSim
{
    private const string NestPost = "Gun nest", NestNoBelts = "No belts";

    /// <summary>The nest's muzzle now: gunNest.out ahead of the post along the gun, gunNest.muzzle above the ground.</summary>
    private (float X, float Y, float Z) NestMuzzle(Post p)
    {
        var (s, c) = MathF.SinCos(PostYaw(p)); var nd = _d.GunNest; return (p.X + s * nd.Out, _g.Walk(p.X, p.Z) + nd.Muzzle, p.Z + c * nd.Out);
    }

    /// <summary>A yaw held to the nest's arc (gunNest.arc round the way the building faces).</summary>
    private float NestArcYaw(Post p, float yaw) { var half = Math.Clamp(_d.GunNest.Arc, 1, 360) * MathF.PI / 360; return p.Yaw + Math.Clamp(Angle(p.Yaw, float.IsFinite(yaw) ? yaw : p.Yaw), -half, half); }

    /// <summary>The gunner at his place behind the gun (from PostWork, his own thread): changes the belt, picks a bug in the arc now and then, turns the gun on it and fires as a bunker's gunner
    /// fires from his slit; at rest, hands on the gun while bugs are about.</summary>
    private void NestGunner(int i, ref Body b, Squad q, Post p, FxList fx)
    {
        var gun = _d.Gun; var nd = _d.GunNest; b.Job = BodyJob.Crew; b.Up = false; // (his Cool runs down in Man, before Served)
        if (b.Reload > 0) { b.Reload -= Dt; if (b.Reload <= 0) { b.Reload = 0; if (b.Mags > 0) { b.Mags--; b.Rounds = Math.Max(1, nd.Magazine); } } Do(ref b, Act.Work); b.Yaw = b.AimYaw = Turn(b.Yaw, PostYaw(p), 3 * Dt); p.Mount.Firing = false; return; }
        if (b.Rounds <= 0 && b.Mags > 0) { b.Reload = gun.Reload * b.Dice.Range(0.85f, 1.25f) / MathF.Max(0.2f, b.Skill); b.Burst = 0; fx.Decide(i, false, Choice.Reload, Why.Empty, b.X, b.Z); return; }
        var (ox, oy, oz) = NestMuzzle(p);
        if ((_tick + i) % 5 == 0 || b.Target >= 0 && !_s[b.Target].Alive) NestTarget(ref b, q, p, ox, oy, oz, gun);
        if (b.Target >= 0 && b.Rounds > 0)
        {
            ref readonly var t = ref _s[b.Target]; float dx = t.X - ox, dz = t.Z - oz, d = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)); var to = MathF.Atan2(dx, dz);
            p.Mount.Yaw = NestArcYaw(p, Turn(PostYaw(p), to, 4 * Dt)); p.Mount.Pitch = Math.Clamp(MathF.Atan2((t.Foot + t.Head) * 0.5f - oy, d), -NestPitch, NestPitch);
            var n0 = fx.N; ShootFrom(i, ref b, gun, fx, ox + MathF.Sin(to) * PortOut, oz + MathF.Cos(to) * PortOut, oy); MgFx(fx, n0, i); // the flash at the gun's muzzle; the machine gun's rounds
            if (b.Act is Act.Aim or Act.Fire) b.Act = Act.Lay; // his hands on the gun, his rifle slung
            p.Mount.Firing = b.Burst > 0; if (fx.N > n0) p.ShotAt = (int)_tick; return;
        }
        b.Burst = 0; p.Mount.Firing = false; b.Yaw = b.AimYaw = Turn(b.Yaw, PostYaw(p), 2 * Dt); Do(ref b, q.Near + q.Crowd + q.Heard > 0 ? Act.Lay : Act.AtPost);
    }

    /// <summary>The bug the nest's gun takes: one the crew sees (with the side's eyes) inside the arc and the gun's reach, no higher than the gun lifts, nearest first (a Psybug before the
    /// rest, the one laid on before kept a little), the first of the best two with a clear line from the muzzle. Writes only his target.</summary>
    private void NestTarget(ref Body b, Squad q, Post p, float ox, float oy, float oz, BattleData.Weapon gun)
    {
        if (b.Target >= 0 && !_s[b.Target].Alive) b.Target = -1; var half = Math.Clamp(_d.GunNest.Arc, 1, 360) * MathF.PI / 360; var up = NestPitch; int one = -1, two = -1; float s1 = float.MaxValue, s2 = float.MaxValue;
        for (var n = 0; n < q.SeenN; n++)
        {
            var t = q.Seen[n]; ref readonly var s = ref _s[t]; if (!s.Alive) continue; float dx = s.X - ox, dz = s.Z - oz, d = MathF.Sqrt(dx * dx + dz * dz); if (d > gun.Most || d < 0.5f) continue;
            if (MathF.Abs(Angle(p.Yaw, MathF.Atan2(dx, dz))) > half || MathF.Atan2((s.Foot + s.Head) * 0.5f - oy, d) > up) continue;
            var score = d - (t == b.Target ? 14 : 0) - (s.Kind == BeadleKind ? 35 : 0); if (score < s1) { s2 = s1; two = one; s1 = score; one = t; } else if (score < s2) { s2 = score; two = t; }
        }
        b.Target = -1;
        for (var k = 0; k < 2 && b.Target < 0; k++)
        {
            var t = k == 0 ? one : two; if (t < 0) continue; ref readonly var s = ref _s[t]; var mid = (s.Foot + s.Head) * 0.5f; if (_cloudN > 0 && Smoked(ox, oz, s.X, s.Z)) continue;
            if (_g.Clear(ox, oy, oz, s.X, mid, s.Z)) { b.AimAt = 0.5f; b.Target = t; }
        }
    }

    /// <summary>The deeds a nest's man just made with the gun (his Shot, its bolts and rounds) are the machine gun's (What 1: its sound, its bolt), not his rifle's.</summary>
    private static void MgFx(FxList fx, int from, int i) { for (var n = Math.Max(0, from); n < fx.N; n++) { ref var f = ref fx.A[n]; if (f.A == i && f.Kind is FxKind.Shot or FxKind.Bolt or FxKind.Round) f.W = 1; } }

    // ---- By hand (NestHands, NestNow, NestSteered in BattleSim.War.HandGuns.cs hand over here for a post)

    /// <summary>StepSteer, a Gun nest in hand: the gun follows the aim across its arc (and steer.nest.pitch up or down); held left fires at the gun's rate, each round kicking the aim; R changes
    /// the belt (empty and held left: he changes it himself). The gunner down: the next of the crew takes the gun; none, the post gone or its crew broken: the hand ends.</summary>
    private void PostNestHands()
    {
        var k = _steerPost; if ((uint)k >= (uint)_posts.Length) { LetGo(SteerNoGunner); return; } var p = _posts[k];
        if (p.Missing || p.Kind != PostNest || p.Broken || !PostStands(p)) { LetGo(SteerNoGunner); return; }
        PostCrewAble(p, out var gunner); if (gunner < 0) { LetGo(SteerNoGunner); return; } if (gunner != _steerI) { _steerI = gunner; _steerId = _b[gunner].Id; }
        ref var b = ref _b[_steerI]; var keys = _steerHeld; var pressed = _steerPressed; b.Broken = false; b.Target = -1; var w = _d.Gun; var mag = Math.Max(1, _d.GunNest.Magazine);
        var yaw = NestYaw(_steer.Yaw + _steerKickYaw); var pitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch); p.Mount.Yaw = yaw; p.Mount.Pitch = pitch; p.Mount.Firing = false;
        if (b.Reload <= 0 && b.Mags > 0 && ((pressed & SteerKeys.Reload) != 0 && b.Rounds < mag || b.Rounds == 0 && (keys & SteerKeys.Fire) != 0)) { b.Reload = _steerReloadOf = w.Reload / MathF.Max(0.2f, b.Skill); b.Burst = 0; return; }
        if ((keys & SteerKeys.Fire) == 0 || b.Reload > 0) { b.Fire = 1; return; } if (b.Cool > 0) return;
        b.Fire += w.Shots * Dt;
        while (b.Fire >= 1)
        {
            b.Fire -= 1; if (b.Rounds <= 0 || !PostNestShot(_steerI, ref b, p, w, yaw, pitch)) { b.Fire = 0; break; } Kick(ref b, 1); p.Mount.Firing = true; p.ShotAt = (int)_tick;
            yaw = NestYaw(_steer.Yaw + _steerKickYaw); pitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch); p.Mount.Yaw = yaw; p.Mount.Pitch = pitch;
        }
    }

    /// <summary>One round from the nest's gun along yaw and pitch, from its muzzle, as the machine gun's (the hands aim: it may strike one of ours, as every gun by hand). One thread.</summary>
    private bool PostNestShot(int i, ref Body b, Post p, BattleData.Weapon w, float yaw, float pitch)
    {
        var spread = NestSpread(i, w); yaw += Bell(ref b.Dice) * spread; pitch += Bell(ref b.Dice) * spread * 0.8f; var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        var (mx, my, mz) = NestMuzzle(p); float ox = mx + dir.X * PortOut, oz = mz + dir.Z * PortOut, y = my + dir.Y * PortOut; // Rounds puts the flash PortOut back along the line: at the muzzle
        var most = _g.Strike(ox, y, oz, dir, w.Most * 1.4f); var far = most; var hit = Meets(i, ox, y, oz, dir, most, ref far, -1, speed: BoltSpeed(w)); var n0 = _steerFx.N;
        if (hit < 0 && _w is not null) WallHit(i, ox + dir.X * most, oz + dir.Z * most, w.Damage, w.Pen, 0.5f, _steerFx);
        Rounds(i, ref b, w, 0.5f, _steerFx, ox, oz, y, dir, most, far, hit, false, true); MgFx(_steerFx, n0, i); b.Act = Act.Lay; return true;
    }

    /// <summary>The Gun nest in hand, for the sight and the panel: rounds in the belt and spare belts, the belt change, the spread, the arc, the eye just behind the gun, the word.</summary>
    private SteerNow PostNestNow()
    {
        var k = _steerPost; if ((uint)k >= (uint)_posts.Length || _steerI < 0) return new SteerNow(-1, false, SteerNoGunner); var p = _posts[k]; ref readonly var b = ref _b[_steerI]; var w = _d.Gun;
        var yaw = PostYaw(p); var (s, c) = MathF.SinCos(yaw); var e = new Vector3(p.X - s * 0.55f, _g.Walk(p.X, p.Z) + _d.GunNest.Muzzle + 0.28f, p.Z - c * 0.55f);
        var word = b.Reload > 0 ? NestReloading : b.Rounds <= 0 && b.Mags <= 0 ? NestNoBelts : NestPost;
        return new SteerNow(b.Id, true, "", b.Rounds, b.Mags, b.Reload > 0 ? Math.Clamp(1 - b.Reload / MathF.Max(0.01f, _steerReloadOf), 0, 1) : 0, NestSpread(_steerI, w), p.Yaw, yaw, p.Mount.Pitch, Word: word,
            KickPitch: _steerKickPitch, KickYaw: _steerKickYaw, Mode: 2, ArcMid: _steerArcMid, ArcHalf: _steerArcHalf, EyeX: e.X, EyeY: e.Y, EyeZ: e.Z);
    }

    /// <summary>The body thread, the nest's gunner in the player's hands: at his place behind the gun, looking along it, changing the belt (writes only himself).</summary>
    private void PostNestSteered(int i, ref Body b)
    {
        b.Broken = false; b.Cool -= Dt; b.Target = -1; b.Up = false; var k = _steerPost; if ((uint)k >= (uint)_posts.Length) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
        var p = _posts[k]; var (px, pz, _) = PostSpot(p, 0); b.Job = BodyJob.Crew;
        if (!GoTo(i, ref b, px, pz, -1, _d.Kinds[b.Kind].Walk * b.Pace, 0.3f)) { Do(ref b, Act.Walk); return; }
        b.VX = b.VZ = 0; b.Yaw = b.AimYaw = NestYaw(_steer.Yaw + _steerKickYaw); b.AimPitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch);
        if (b.Reload > 0) { b.Reload -= Dt; if (b.Reload <= 0) { b.Reload = 0; if (b.Mags > 0) { b.Mags--; b.Rounds = Math.Max(1, _d.GunNest.Magazine); } } Do(ref b, Act.Work); return; }
        if (b.Act == Act.Lay && b.ActTime < 0.3f) return; Do(ref b, Act.Lay);
    }
}
