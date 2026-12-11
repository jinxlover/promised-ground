using System.Numerics;

namespace Dirtside.Sim.Battle;

/// <summary>v0.3.4 (contract; v034-sky writes the rule, v034-thatch uses it): one sky mount, a Sky gun's or a Thatch's. Yaw, Pitch: where it is laid (radians, world); Cool: s to the next round;
/// Pause: s to the next burst; Burst: rounds left in this burst; Target: the flyer laid on (a body place, -1 none); Barrel: the next barrel to fire; Fired: rounds fired in all; Barrels; Firing: it fires now
/// (a round left within half a second). ShotAt (v034-sky): the tick its last round left.</summary>
internal struct SkyMount
{
    public float Yaw, Pitch, Cool, Pause; public int Burst; [Dirtside.Sim.Save.Starts(-1)] public int Target = -1; public int Barrel, Fired; public byte Barrels; public bool Firing;
    [Dirtside.Sim.Save.Starts(-100000)] public int ShotAt = -100000;
    public SkyMount() { }
}

// v034-sky (B03): the Sky gun's fire, SkyBurst, sky rounds, the sky by hand. Made by the v0.3.4 contract with empty bodies; owned by v034-sky from then on. The mount rule's two signatures are
// the contract's: v034-thatch calls them for the Thatch with its own numbers (thatch.mount) and barrels.
// - Picking (every mount.look s, one thread): only a living flyer (Flies) at least mount.lowest above the ground under it, within mount.reach in true 3D distance, between mount.least and
//   mount.most degrees above the mount, seen (within reach by day, by the night's rules, or the Mast's hearing) and not behind the ground. Nearest the way the guns point first. The pairs
//   carrying the dead home are flyers like any other.
// - Laying: mount.traverse and mount.elevate rad/s times the crew's share; the barrels never come below mount.least, so the ground is still the men's job.
// - Leading: the flyer's place after the round's flight (two passes), plus mount.aimError degrees (bell) and mount.fuzeError of the range. Firing once laid within mount.onBearing:
//   bursts of mount.burst at mount.rate, barrels in turn, mount.pause between bursts. Each round is a Shot (What SkyShot, 30 mm) and a round of RoundKind.Sky flying to its burst point:
//   along the barrels at the fuze range, never lower than mount.lowest above the ground.
// - SkyBurst: an air burst by true 3D distance. It reaches only flyers (BlastBody for those alone): no crater, no thrown dead, no walls, no man and no bug on the ground.
// Nothing here allocates once the war runs.
public sealed partial class BattleSim
{
    private const float SkyDeg = MathF.PI / 180;
    private const string SkyNoShells = "No shells", SkyFiring = "Firing", SkyLaying = "Laying", SkyReady = "Ready", SkyNothing = "Nothing in reach";
    /// <summary>The Sky gun in hand: the range (m) its next round bursts at, worked out in StepSteer for the sight.</summary>
    [Save.Made("the player's hands: held state")] private float _skyFuze;

    private static Vector3 SkyDir(float yaw, float pitch) => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));

    /// <summary>Picks a flyer and turns the mount toward it (one thread). Body: the vehicle carrying it (-1 a pit); Squad: whose eyes count (the post crew, the Thatch's crew); x, y, z: the
    /// mount's foot (world); Turn: share of the rates (crew able, moving). 0: nobody lays it (it keeps its target only while that is still fair).</summary>
    private void SkyAim(ref SkyMount m, int body, int squad, float x, float y, float z, BattleData.SkyMountData d, float turn)
    {
        var pivot = new Vector3(x, y + d.MuzzleUp, z); if (m.Target >= 0 && !SkyFair(m.Target, pivot, d)) m.Target = -1;
        var every = Math.Max(1, (int)MathF.Round(d.Look * ISimView.TicksPerSecond));
        if (turn > 0 && (m.Target < 0 || (_tick + squad + body) % every == 0)) m.Target = SkyPick(in m, pivot, d);
        if (turn <= 0 || m.Target < 0) { SkyTurn(ref m, float.NaN, float.NaN, d, turn); return; }
        SkyLead(m.Target, pivot, d.Speed, out var at, out _); var v = at - pivot; SkyTurn(ref m, MathF.Atan2(v.X, v.Z), MathF.Atan2(v.Y, MathF.Sqrt(v.X * v.X + v.Z * v.Z)), d, turn);
    }

    /// <summary>The mount turns toward wantYaw, wantPitch (NaN: stays) at its rates times turn, never below least nor above most; its clocks run down.</summary>
    private void SkyTurn(ref SkyMount m, float wantYaw, float wantPitch, BattleData.SkyMountData d, float turn)
    {
        m.Cool = MathF.Max(0, m.Cool - Dt); m.Pause = MathF.Max(0, m.Pause - Dt); float least = d.Least * SkyDeg, most = MathF.Max(least, d.Most * SkyDeg);
        if (!float.IsFinite(m.Yaw)) m.Yaw = 0; if (!float.IsFinite(m.Pitch)) m.Pitch = least;
        if (turn > 0 && float.IsFinite(wantYaw)) { var step = MathF.Max(0, d.Traverse) * turn * Dt; m.Yaw = MathF.IEEERemainder(m.Yaw + Math.Clamp(Angle(m.Yaw, wantYaw), -step, step), MathF.Tau); }
        if (turn > 0 && float.IsFinite(wantPitch)) { var step = MathF.Max(0, d.Elevate) * turn * Dt; m.Pitch += Math.Clamp(Math.Clamp(wantPitch, least, most) - m.Pitch, -step, step); }
        m.Pitch = Math.Clamp(m.Pitch, least, most); m.Firing = _tick - m.ShotAt < ISimView.TicksPerSecond / 2;
    }

    /// <summary>Flyer t is still one to fire at from pivot: flying, high enough, within reach (3D), between least and most above the mount.</summary>
    private bool SkyFair(int t, Vector3 pivot, BattleData.SkyMountData d)
    {
        if (!Flies(t) || (uint)t >= (uint)_s.Length) return false; ref readonly var s = ref _s[t]; if (!s.Alive) return false; var mid = (s.Foot + s.Head) * 0.5f;
        if (mid - _g.Walk(s.X, s.Z) < d.Lowest) return false; var v = new Vector3(s.X, mid, s.Z) - pivot; var full = v.Length(); if (full > d.Reach || full < 1) return false;
        var up = MathF.Asin(Math.Clamp(v.Y / full, -1, 1)); return up >= d.Least * SkyDeg && up <= MathF.Max(d.Least, d.Most) * SkyDeg;
    }

    /// <summary>The flyer to lay on from pivot: every fair one that is seen (by day within reach, else by the night's rules; the Mast's hearing) and not smoked off while low; the nearest to the
    /// way the guns point, then the nearest; the one laid on before is held a little. Then the first of the best two the ground doesn't hide. -1: none.</summary>
    private int SkyPick(in SkyMount m, Vector3 pivot, BattleData.SkyMountData d)
    {
        var aim = SkyDir(m.Yaw, m.Pitch); var aloft = Mo.Aloft; int one = -1, two = -1; float s1 = float.MaxValue, s2 = float.MaxValue;
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || !FlightHouse(h) || n < _box.Length && _box[n].Far(pivot.X, pivot.Z, d.Reach)) continue;
            for (var i = h.First; i < h.First + h.Count; i++)
            {
                if (!Flies(_b[i], aloft) || !SkyFair(i, pivot, d)) continue; ref readonly var s = ref _s[i]; var mid = (s.Foot + s.Head) * 0.5f; var v = new Vector3(s.X, mid, s.Z) - pivot; var full = v.Length();
                var seen = NightSees(full, d.Reach, s.X, s.Z); MastSpots(s.X, s.Z, ref seen); if (!seen) continue;
                if (_cloudN > 0 && mid - _g.Walk(s.X, s.Z) < Mo.OverSmoke && Smoked(pivot.X, pivot.Z, s.X, s.Z)) continue;
                var score = MathF.Acos(Math.Clamp(Vector3.Dot(aim, v / full), -1, 1)) * 120 + full * 0.25f - (i == m.Target ? 25 : 0);
                if (score < s1) { s2 = s1; two = one; s1 = score; one = i; } else if (score < s2) { s2 = score; two = i; }
            }
        }
        for (var k = 0; k < 2; k++) { var t = k == 0 ? one : two; if (t < 0) continue; ref readonly var s = ref _s[t]; if (_g.Clear(pivot.X, pivot.Y, pivot.Z, s.X, (s.Foot + s.Head) * 0.5f, s.Z)) return t; }
        return -1;
    }

    /// <summary>Where flyer t will be when a round from pivot meets it (its flight at speed, two passes), and the range to there.</summary>
    private void SkyLead(int t, Vector3 pivot, float speed, out Vector3 at, out float range)
    {
        ref readonly var s = ref _s[t]; var p = new Vector3(s.X, (s.Foot + s.Head) * 0.5f, s.Z); var v = new Vector3(s.VX, 0, s.VZ); var fast = MathF.Max(1, speed);
        at = p + v * (Vector3.Distance(p, pivot) / fast); at = p + v * (Vector3.Distance(at, pivot) / fast); range = Vector3.Distance(at, pivot);
    }

    /// <summary>By hand: the range of the flyer nearest the line from pivot along dir within mount.handCone degrees (any: one was found), else the whole reach.</summary>
    private float SkyHandFuze(Vector3 pivot, Vector3 dir, BattleData.SkyMountData d, out bool any)
    {
        any = false; var best = float.MaxValue; var range = d.Reach; var cone = MathF.Cos(MathF.Max(0.1f, d.HandCone) * SkyDeg); var aloft = Mo.Aloft;
        for (var n = 0; n < _houses.Length; n++)
        {
            var h = _houses[n]; if (h.Used == 0 || !FlightHouse(h) || n < _box.Length && _box[n].Far(pivot.X, pivot.Z, d.Reach)) continue;
            for (var i = h.First; i < h.First + h.Count; i++)
            {
                if (!Flies(_b[i], aloft) || (uint)i >= (uint)_s.Length) continue; ref readonly var s = ref _s[i]; if (!s.Alive) continue;
                SkyLead(i, pivot, d.Speed, out var at, out var r); if (r > d.Reach || r < 1) continue; var c = Vector3.Dot(dir, (at - pivot) / r); if (c < cone) continue;
                var off = 1 - c; if (off < best) { best = off; range = r; any = true; }
            }
        }
        return range;
    }

    /// <summary>Fires when laid and ready, rounds left (rounds is taken from); by: the body that fires (a crewman; a Thatch's truck). ByHand: each round bursts at the range of the flyer nearest
    /// the crosshair (along the barrels as they lie). True: a round left this call.</summary>
    private bool SkyShoot(ref SkyMount m, int by, float x, float y, float z, BattleData.SkyMountData d, bool byHand, ref int rounds)
    {
        if (rounds <= 0 || m.Cool > 0 || m.Pause > 0 || (uint)by >= (uint)_b.Length) return false;
        var pivot = new Vector3(x, y + d.MuzzleUp, z); var dir = SkyDir(m.Yaw, m.Pitch); float range;
        if (byHand) range = SkyHandFuze(pivot, dir, d, out _);
        else { if (m.Target < 0) return false; SkyLead(m.Target, pivot, d.Speed, out var at, out range); if (range < 1 || Vector3.Dot(dir, (at - pivot) / range) < MathF.Cos(MathF.Max(0.05f, d.OnBearing) * SkyDeg)) return false; }
        if (m.Burst <= 0) m.Burst = Math.Max(1, d.Burst); var barrels = Math.Max(1, m.Barrels > 0 ? (int)m.Barrels : d.Barrels); var b = m.Barrel % barrels; var side = b - (barrels - 1) * 0.5f;
        float least = d.Least * SkyDeg, most = MathF.Max(least, d.Most * SkyDeg); var yaw = m.Yaw + side * d.Fan * SkyDeg + Bell(ref _dice) * d.AimError * SkyDeg; var pitch = Math.Clamp(m.Pitch + Bell(ref _dice) * d.AimError * SkyDeg, least, most);
        var way = SkyDir(yaw, pitch); var left = new Vector3(MathF.Cos(m.Yaw), 0, -MathF.Sin(m.Yaw)); var muzzle = pivot + left * (side * d.Gap) + way * MathF.Max(0, d.MuzzleOut);
        range = Math.Clamp(range * (1 + Bell(ref _dice) * d.FuzeError), 5, MathF.Max(5, d.Reach)); var burst = muzzle + way * range; var floor = _g.Walk(burst.X, burst.Z) + MathF.Max(0, d.Lowest); if (burst.Y < floor) burst.Y = floor;
        var edge = _g.Half - 2; burst.X = Math.Clamp(burst.X, -edge, edge); burst.Z = Math.Clamp(burst.Z, -edge, edge); var ground = _g.Walk(muzzle.X, muzzle.Z);
        _h.Add(new Happening(HappeningKind.Shot, _dice.Unit() * 0.98f, _b[by].Id, -1, SkyShot, muzzle.X, muzzle.Z, muzzle.Y - ground, way, 30)); // the 30 mm's flash and sound (the picture keys on What)
        var n0 = _flyN; Launch(SkyShot, burst.X, burst.Z, MathF.Max(0.02f, Vector3.Distance(burst, muzzle) / MathF.Max(1, d.Speed)), by, 0, new RoundFrom(muzzle.X, _g.Drawn(muzzle.X, muzzle.Z) + (muzzle.Y - ground), muzzle.Z, _tick * Dt, RoundKind.Sky));
        if (_flyN > n0)
        {
            ref var f = ref _fly[_flyN - 1]; f.ToY = burst.Y; // it bursts in the air, where the fuze says (Flies set it on the ground)
            if (_h.Count > 0 && _h[^1] is { Kind: HappeningKind.Shot } shot && shot.What == SkyShot) _h[^1] = shot with { From = Vector3.Normalize(RoundPath.Way(new Vector3(f.FromX, f.FromY, f.FromZ), new Vector3(f.X, f.ToY, f.Z), MathF.Max(0.02f, f.Due - f.Left), 0)) };
        }
        rounds--; m.Fired++; m.ShotAt = _tick; m.Firing = true; m.Cool = 1 / MathF.Max(0.1f, d.Rate); m.Barrel = (b + 1) % barrels;
        if (--m.Burst <= 0) { m.Burst = 0; m.Pause = MathF.Max(0, d.Pause); }
        return true;
    }

    /// <summary>StepPosts for a Sky gun not in the player's hands: with two of its crew at the guns (not running) it picks, lays and fires.</summary>
    private void SkyPost(int k, Post p)
    {
        var d = _d.SkyGun.M; var ground = _g.Walk(p.X, p.Z); if (SteeredPost(k)) return; // SkyHands lays and fires it
        var near = MathF.Max(2, _d.SkyGun.Hood + 1); var able = 0; var layer = -1;
        for (var i = p.First; i < p.First + p.Count; i++) { ref readonly var b = ref _b[i]; if (!b.Able || b.Broken || b.Role != Role.Crew || (b.X - p.X) * (b.X - p.X) + (b.Z - p.Z) * (b.Z - p.Z) > near * near) continue; able++; if (layer < 0) layer = i; }
        var turn = !p.Broken && able >= 2 ? CrewTurn(1, able, Math.Max(2, PostCrewFull(p))) : 0;
        SkyAim(ref p.Mount, -1, FirstPostSquad + k, p.X, ground, p.Z, d, turn);
        if (turn > 0 && layer >= 0 && SkyShoot(ref p.Mount, layer, p.X, ground, p.Z, d, false, ref p.Rounds)) p.ShotAt = _tick;
    }
    /// <summary>The men a post's building wants (its row's crew).</summary>
    private int PostCrewFull(Post p) => PostBuilding(p) is { } s ? Math.Max(1, KindOf(s).Crew) : p.Count;

    // ---- The burst

    /// <summary>LandsMore: a sky round bursts in the air (SkyBurst), never on the ground.</summary>
    partial void SkyLands(in Flying f, float at, ref bool took) { if (f.What != SkyShot) return; took = true; SkyBurst(f.X, f.ToY, f.Z, f.By, at); }

    /// <summary>A sky round's air burst at x, y, z: war.json skyRound (kg as Blast's size, its near and far by weapons.json burst; damage; pen), by true 3D distance (FlyerReach), to flyers only.
    /// No crater, no thrown dead, no walls, nobody on the ground. Each flyer it reaches tells the Hive (SkyHurt, v034-thatch).</summary>
    private void SkyBurst(float x, float y, float z, int by, float at)
    {
        if ((uint)by >= (uint)_b.Length) return; var r = _d.SkyRound; var kg = MathF.Max(0.001f, r.Kg); var root = MathF.Cbrt(kg); var near = _d.Burst.Near * root; var far = MathF.Max(near + 0.1f, _d.Burst.Far * root);
        Tally.Blasts++; Fought(x, z); var ground = _g.Walk(x, z);
        _h.Add(new Happening(HappeningKind.Blast, at, _b[by].Id, -1, SkyShot, x, z, MathF.Max(0, y - ground), Vector3.UnitY, kg));
        var u = new BurstAt(x, z, y, near, far, r.Damage, r.Pen, root, at, -1, by, SkyShot, -1, false); var half = _g.Half; var reach = far + 4; int x0 = HashAxis(x - reach, half), x1 = HashAxis(x + reach, half);
        for (var cz = HashAxis(z - reach, half); cz <= HashAxis(z + reach, half); cz++)
            for (var cx = x0; cx <= x1;)
            {
                var from = Along(cz, ref cx, x1, out var to);
                for (var e = from; e < to; e++) { var i = _hashAt[e].I; if (!Flies(i)) continue; var hp = _b[i].Hp; BlastBody(i, u); var killed = !_b[i].Alive; if (killed || _b[i].Hp < hp) SkyHurt(i, by, killed); }
            }
    }

    /// <summary>MoreBlast for SkyShot (should anything burst one through Blast): war.json skyRound.</summary>
    partial void SkyBlastOf(int what, ref (float Kg, float Damage, float Pen) r) { if (what == SkyShot) r = (_d.SkyRound.Kg, _d.SkyRound.Damage, _d.SkyRound.Pen); }
    /// <summary>MoreVs for SkyShot: it hits no walls.</summary>
    partial void SkyVs(int what, ref float vs) { if (what == SkyShot) vs = 0; }

    // ---- By hand (SteerMode.Sky; Take and LetGo in BattleSim.Steer.cs, HoldGun in BattleSim.War.HandGuns.cs)

    /// <summary>StepSteer for SteerMode.Sky: the mouse lays (the mount follows at its crew's rate, never below least), held left fires along the barrels; each round bursts at the range of the
    /// flyer nearest the crosshair. The layer down: the next of the crew takes the wheels; under two, the post gone or its crew broken: the hand ends.</summary>
    private void SkyHands()
    {
        var k = _steerPost; if ((uint)k >= (uint)_posts.Length) { LetGo(SteerNoGunner); return; } var p = _posts[k];
        if (p.Missing || p.Kind != PostSky || p.Broken || !PostStands(p)) { LetGo(SteerNoGunner); return; }
        var able = PostCrewAble(p, out var layer); if (able < 2 || layer < 0) { LetGo(SteerNoGunner); return; }
        if (layer != _steerI) { _steerI = layer; _steerId = _b[layer].Id; } // the layer fell: the next of the crew takes the wheels
        var d = _d.SkyGun.M; var ground = _g.Walk(p.X, p.Z); var pivot = new Vector3(p.X, ground + d.MuzzleUp, p.Z); float least = d.Least * SkyDeg, most = MathF.Max(least, d.Most * SkyDeg);
        var pitch = Math.Clamp(float.IsFinite(_steer.Pitch) ? _steer.Pitch : least, least, most); var yaw = float.IsFinite(_steer.Yaw) ? _steer.Yaw : p.Mount.Yaw;
        p.Mount.Target = -1; SkyTurn(ref p.Mount, yaw, pitch, d, CrewTurn(1, able, Math.Max(2, PostCrewFull(p))));
        var dir = SkyDir(p.Mount.Yaw, p.Mount.Pitch); _skyFuze = SkyHandFuze(pivot, dir, d, out var any); var laid = Vector3.Dot(dir, SkyDir(yaw, pitch)) >= MathF.Cos(MathF.Max(0.05f, d.OnBearing) * SkyDeg);
        if ((_steerHeld & SteerKeys.Fire) != 0 && SkyShoot(ref p.Mount, layer, p.X, ground, p.Z, d, true, ref p.Rounds)) p.ShotAt = _tick;
        _steerWord = p.Rounds <= 0 ? SkyNoShells : p.Mount.Firing ? SkyFiring : !laid ? SkyLaying : any ? SkyReady : SkyNothing;
    }

    /// <summary>The Sky gun in hand (SteerNow Mode 3): rounds ready, the mount as laid, its least and reach, the fuze range, the word; the eye over the layer's shoulder behind the breech.</summary>
    private SteerNow SkyNow()
    {
        var k = _steerPost; if ((uint)k >= (uint)_posts.Length || _steerI < 0) return new SteerNow(-1, false, SteerNoGunner); var p = _posts[k]; ref readonly var b = ref _b[_steerI]; var d = _d.SkyGun.M; var m = p.Mount;
        var ground = _g.Walk(p.X, p.Z); var (s, c) = MathF.SinCos(m.Yaw); var e = new Vector3(p.X, ground + d.MuzzleUp + 0.35f, p.Z) - new Vector3(s, 0, c) * 0.9f - new Vector3(c, 0, -s) * 0.3f;
        return new SteerNow(b.Id, true, "", Rounds: p.Rounds, Reload: m.Pause > 0 && d.Pause > 0 ? Math.Clamp(1 - m.Pause / d.Pause, 0, 1) : 0, HullYaw: p.Yaw, TurretYaw: m.Yaw, TurretPitch: m.Pitch,
            Shells: p.Rounds, Settled: true, Least: d.Least * SkyDeg, Reach: d.Reach, OnBearing: !ReferenceEquals(_steerWord, SkyLaying), Word: _steerWord.Length == 0 ? SkyReady : _steerWord, Mode: 3,
            EyeX: e.X, EyeY: e.Y, EyeZ: e.Z, Fuze: _skyFuze);
    }

    /// <summary>The body thread, the layer in the player's hands: at his place at the wheels, laying (writes only himself).</summary>
    private void SkySteered(int i, ref Body b)
    {
        var k = _steerPost; b.Broken = false; b.Target = -1; if ((uint)k >= (uint)_posts.Length) { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); return; }
        var p = _posts[k]; var (px, pz, face) = PostSpot(p, 0); b.Job = BodyJob.Crew;
        if (!GoTo(i, ref b, px, pz, -1, _d.Kinds[b.Kind].Walk * b.Pace, 0.25f)) { Do(ref b, Act.Walk); return; }
        b.VX = b.VZ = 0; Do(ref b, Act.Lay); b.Yaw = b.AimYaw = Turn(b.Yaw, face, 6 * Dt); b.AimPitch = p.Mount.Pitch;
    }
}
