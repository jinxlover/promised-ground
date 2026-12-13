using System.Numerics;

namespace Dirtside.Sim.Battle;

// v0.3.2 (track v032-guns, G06; plan E:/Dirtside-data/v032-prep/plan-v032-guns.md 2). A gun by hand: T on a howitzer or mortar pit gives its layer's place at the howitzer tank's
// top-down aim view (SteerMode.Pit): the gun turns to the aim point at the crew's rate, a press fires one shell once it is laid and loaded (the crew make ready first, as the
// battery's do), Q switches plain and smoke shells; the rest of the crew go on carrying, loading and swabbing round it (GunCrew.cs reads Tube.Busy, Hold, ShotAt). The battery and the
// guns' own fire leave that gun alone while it is in hand (SteeredTube). When the layer falls the hand goes to the next of the crew; under two able, it ends.
// T on a bunker's man, or one of its men, gives the machine gunner at a nest's slit (SteerMode.Nest, Port >= 0): his eye in the slit, the gun turning only across the port's arc,
// held left fires out of the slit (the same rounds his own fire sends: Rounds from the port's outside), R reloads. T on a squad's machine gunner standing in a trench sets his gun on
// the lip (Nest, Port -1): steadier (steer.nest.spread), turning across steer.nest.arc round where he faced; any move key or Space lifts it off and he is plain first person.
// Held state like the rest of the hands (not saved: a loaded war starts with nobody driven). Firing happens here, in StepSteer (one thread); the body threads only turn and pose him.
public sealed partial class BattleSim
{
    private const string PitLaying = "Laying", PitTurning = "Turning", PitLoading = "Loading", PitNoShells = "No shells", PitTooNear = "Too near", PitTooFar = "Too far", PitPacked = "Packed up",
        NestNone = "No machine gun manned", NestSlit = "Through the slit", NestLip = "On the lip", NestReloading = "Reloading";

    [Save.Made("the player's hands: held state")] private int _steerPit = -1, _steerPort = -1, _steerBunker = -1;
    [Save.Made("the player's hands: held state")] private float _steerArcMid, _steerArcHalf;
    [Save.Made("the player's hands: held state")] private bool _steerSmoke, _steerLaying;
    private static readonly BattleData.NestData NestNone0 = new();
    private BattleData.NestData NestNumbers => _d.Steer.Nest ?? NestNone0;
    /// <summary>How far a nest's gun dips or rises (radians; steer.nest.pitch).</summary>
    private float NestPitch => Math.Clamp(NestNumbers.Pitch, 1, 89) * MathF.PI / 180;

    /// <summary>Gun pit k is in the player's hands: the battery and the guns' own fire leave it alone.</summary>
    private bool SteeredTube(int k) => _steerI >= 0 && _steerMode == SteerMode.Pit && _steerPit == k;

    // ---- Taking (CanSteer, Take, LetGo in BattleSim.Steer.cs)

    /// <summary>CanSteer: body i is one of a gun pit's crew: the pit by hand, its layer (the first able man) at the sight; or why not. Null: not a pit's crewman.</summary>
    private string? PitFor(int i, out SteerMode mode, out int at, out int group)
    {
        mode = SteerMode.None; at = group = -1; ref var b = ref _b[i]; var k = b.Group - Infantry; if ((uint)k >= (uint)_tubes.Length || !IsTubeCrew(_squads[b.Group])) return null;
        var t = _tubes[k]; if (t.Missing || t.Broken) return SteerNoGunner; if (GunPacked(k)) return PitPacked; if (Crewed(t, out var layer) < 2 || layer < 0) return SteerNoGunner;
        mode = SteerMode.Pit; at = layer; group = b.Group; return "";
    }

    /// <summary>CanSteer: body i is inside a bunker of ours: the man at its machine gun nest (he himself if he is at one); or why not. Null: not in a bunker.</summary>
    private string? NestFor(int i, out SteerMode mode, out int at, out int group)
    {
        mode = SteerMode.None; at = group = -1; ref var b = ref _b[i]; if (_w is not { } w || b.Within < 0 || b.Where == WhereIs.Room || (uint)b.Group >= (uint)Infantry) return null;
        var slot = BunkerSlot(b.Within); if (slot < 0) return null; var s = w.Buildings[slot]; var d = KindOf(s); if (s.Men is not { } men || d.Ports is null) return null;
        var gunner = AtNest(i, s, d) ? i : -1; for (var k = 0; k < men.Length && gunner < 0; k++) if ((uint)men[k] < (uint)_b.Length && AtNest(men[k], s, d)) gunner = men[k];
        if (gunner < 0) return NestNone; mode = SteerMode.Nest; at = gunner; group = _b[gunner].Group; return "";
    }

    /// <summary>The place in the war's building list of our standing building with this Number, or -1.</summary>
    private int BunkerSlot(int number) { var list = _w!.Buildings; for (var k = 0; k < list.Count; k++) if (list[k].Number == number) return k; return -1; }

    /// <summary>Body m stands, able, at a machine gun port ("mg") of this bunker, in its own place there.</summary>
    private bool AtNest(int m, Structure s, BattleData.BuildingData d)
    {
        ref readonly var b = ref _b[m]; if (!b.Able || b.Down || b.Within != s.Number || b.Where == WhereIs.Room || s.Men is not { } men || (uint)b.Port >= (uint)men.Length || men[b.Port] != m) return false;
        var p = PortIndex(d, b.Port); return p >= 0 && PortKind(d.Ports![p].Kind) is 2 or 3; // v0.3.4 (v034-garrison, B09): and a gun tower's ring
    }

    /// <summary>CanSteer: a squad's machine gunner on his feet in a trench: his gun set on the lip.</summary>
    private bool LipFor(int i) { ref readonly var b = ref _b[i]; return b.Role == Role.Gunner && !b.Riding && b.Within < 0 && (b.InTrench || DugIn(b)) && (b.PartsLost & 1) == 0; }

    /// <summary>Take: the gun's held state for a Pit or a Nest just taken (body at).</summary>
    private void HoldGun(int at)
    {
        ref var b = ref _b[at]; _steerLaying = false; if (PostHold(at)) return; // v0.3.4 (v034-sky): a Sky gun's or a Gun nest's crewman (BattleSim.War.Posts.cs)
        if (_steerMode == SteerMode.Pit)
        {
            _steerPit = b.Group - Infantry; var t = _tubes[_steerPit]; var d = t.Mortar ? _d.Mortar : _d.Howitzer; var far = MathF.Max(d.Least * 1.5f, MathF.Min(d.Reach * 0.5f, MathF.Max(1, NestNumbers.PitAim)));
            _steer = _steer with { AimX = t.X + MathF.Sin(t.Yaw) * far, AimZ = t.Z + MathF.Cos(t.Yaw) * far }; t.Busy = true; t.Left = 0; return;
        }
        if (b.Within >= 0 && _w is not null)
        {
            _steerBunker = BunkerSlot(b.Within); _steerPort = b.Port; if (_steerBunker < 0) return; var s = _w.Buildings[_steerBunker]; var p = Spot(s, KindOf(s), _steerPort);
            _steerArcMid = p.Yaw; _steerArcHalf = p.Half; _steer = _steer with { Yaw = p.Yaw, Pitch = 0 }; return;
        }
        _steerPort = -1; _steerBunker = -1; _steerArcMid = b.Yaw; _steerArcHalf = MathF.Max(0.05f, NestNumbers.Arc * MathF.PI / 360); _steer = _steer with { Yaw = b.Yaw, Pitch = 0 };
    }

    /// <summary>LetGo and Take: a gun in hand goes back to its battery and crew (Busy off, nothing owed), the held state is cleared.</summary>
    private void ReleaseGun()
    {
        if (_steerMode == SteerMode.Pit && (uint)_steerPit < (uint)_tubes.Length) { var t = _tubes[_steerPit]; t.Busy = false; t.Left = 0; t.Hold = 0; if ((uint)_steerPit < (uint)_places.Length) _places[_steerPit].Busy = 0; }
        _steerPit = _steerPort = _steerBunker = -1; _steerLaying = false; _steerPost = -1; // v0.3.4 (v034-sky): a post goes back to its crew (its own fire takes over in StepPosts)
    }

    // ---- The hands (StepSteer, one thread)

    /// <summary>StepSteer for a Pit or a Nest.</summary>
    private void GunHands() { if (_steerMode == SteerMode.Pit) PitHands(); else NestHands(); }

    /// <summary>"" when gun pit k can fire at X, Z now (dist metres off), else a word.</summary>
    private string PitWhy(Tube t, BattleData.Tube d, float x, float z, float dist)
    {
        if (t.Rounds <= 0 && !On(CheatKind.ArtilleryNow)) return PitNoShells; if (dist < d.Least) return PitTooNear; if (dist > d.Reach + 0.5f) return PitTooFar;
        if (MathF.Abs(Angle(t.Yaw, MathF.Atan2(x - t.X, z - t.Z))) > OnBearing) return PitTurning; return t.Cool > 0 ? PitLoading : "";
    }

    /// <summary>The pit's aim point now: the hands' point held to the reach (and off the map's edge).</summary>
    private (float X, float Z, float D) PitAim(Tube t, BattleData.Tube d)
    {
        float x = _steer.AimX, z = _steer.AimZ; if (!float.IsFinite(x + z)) { x = t.X + MathF.Sin(t.Yaw) * d.Least * 2; z = t.Z + MathF.Cos(t.Yaw) * d.Least * 2; }
        float dx = x - t.X, dz = z - t.Z, dist = MathF.Sqrt(dx * dx + dz * dz); if (dist > d.Reach && dist > 0.1f) { x = t.X + dx / dist * d.Reach; z = t.Z + dz / dist * d.Reach; dist = d.Reach; }
        var edge = _g.Half - 2; return (Math.Clamp(x, -edge, edge), Math.Clamp(z, -edge, edge), dist);
    }

    /// <summary>How loose the pit's shell at X, Z is (one sigma, m): smoke half the settled; nobody sees the spot: blind; ranged there (a seen shell of this gun within 30 m): settled;
    /// else first. Plus the drift of the range (perKm).</summary>
    private float PitLoose(Tube t, BattleData.Tube d, float x, float z, float metres, bool smoke)
    {
        if (smoke) return Drift(d.Settled * 0.5f, d.PerKm, metres); if (!Watched(x, z)) return Drift(d.Blind, d.PerKm, metres);
        var same = (x - t.HandX) * (x - t.HandX) + (z - t.HandZ) * (z - t.HandZ) < 30 * 30; return Drift(same && t.HandRanged > 0 ? d.Settled : d.First, d.PerKm, metres);
    }

    /// <summary>The pit in hand: the gun turns to the aim at the crew's rate; a press (laid, loaded, in reach) starts the crew making ready, then the shell leaves; Q: plain or smoke.
    /// The layer down: the next of the crew takes the sight; under two able, the gun packed or gone: the hand ends.</summary>
    private void PitHands()
    {
        var k = _steerPit; if ((uint)k >= (uint)_tubes.Length) { LetGo(SteerNoGunner); return; } var t = _tubes[k]; var d = t.Mortar ? _d.Mortar : _d.Howitzer;
        if (t.Missing || t.Broken || GunPacked(k)) { LetGo(SteerNoGunner); return; } var crew = Crewed(t, out var layer); if (crew < 2 || layer < 0) { LetGo(SteerNoGunner); return; }
        if (layer != _steerI) { _steerI = layer; _steerId = _b[layer].Id; } // the layer fell: the next of the crew takes the sight
        if ((_steerPressed & SteerKeys.NextWeapon) != 0) _steerSmoke = !_steerSmoke;
        var (x, z, dist) = PitAim(t, d); ref var place = ref _places[k]; var atOnce = On(CheatKind.ArtilleryNow); var ready = atOnce ? 0 : _d.GunCrew.Ready;
        place.Yaw = t.Yaw = Turn(t.Yaw, MathF.Atan2(x - t.X, z - t.Z), GunTurn(crew, t.Count) * Dt); t.Busy = true; place.Busy = 1; t.Left = 0; t.Cool = MathF.Max(0, t.Cool - Dt);
        var why = PitWhy(t, d, x, z, dist); var held = t.Hold; t.Hold = 0;
        if (_steerLaying)
        {
            if (why.Length > 0) { _steerLaying = false; _steerWord = why; return; } // turned off it, or out of reach: the shot is called off
            t.Hold = held + Dt; _steerWord = PitLaying; if (t.Hold < ready) return; t.Hold = 0; _steerLaying = false; PitFire(k, t, d, x, z, dist, layer, ready); _steerWord = PitWhy(t, d, x, z, dist); return;
        }
        _steerWord = why; if ((_steerPressed & SteerKeys.Fire) == 0 || why.Length > 0) return;
        if (ready <= 0) { PitFire(k, t, d, x, z, dist, layer, ready); return; } _steerLaying = true; t.Hold = Dt; _steerWord = PitLaying; // the crew make ready (the layer pulls the lanyard, a mortar's loader lets the bomb go)
    }

    /// <summary>One shell from gun pit k at X, Z: the battery's shell (plain, or smoke as wide as one gun's smoke wall), scattered within the mark's edge, the Shot at the muzzle. One thread.</summary>
    private void PitFire(int k, Tube t, BattleData.Tube d, float x, float z, float dist, int layer, float ready)
    {
        ref var place = ref _places[k]; var smoke = _steerSmoke; var loose = PitLoose(t, d, x, z, dist, smoke); var off = Scatter(ref _dice, loose, ShellSure * loose); var edge = _g.Half - 2;
        float lx = Math.Clamp(x + off.X, -edge, edge), lz = Math.Clamp(z + off.Y, -edge, edge), dx = x - t.X, dz = z - t.Z; var atOnce = On(CheatKind.ArtilleryNow);
        if (!atOnce) t.Rounds = Math.Max(0, t.Rounds - 1); t.Cool = MathF.Max(0, d.Reload - ready); t.ShotAt = _tick; place.Full = t.Rounds / (float)Math.Max(1, d.Rounds);
        var dir = Vector3.Normalize(new Vector3(dx, (t.Mortar ? 1.3f : 0.8f) * MathF.Max(1, dist), dz)); _h.Add(new Happening(HappeningKind.Shot, _dice.Unit(), _b[layer].Id, -1, (ushort)(t.Mortar ? 4 : 3), t.X + dir.X, t.Z + dir.Z, 1.6f, dir, d.Calibre));
        var what = smoke ? SmokeShell : t.Mortar ? Mortar : Howitzer; Launch(what, lx, lz, atOnce ? 0.5f : MathF.Max(0.5f, d.Arc * MathF.Sqrt(dist)), layer, smoke ? d.SmokeWall : 0, Muzzle(what));
        var seen = Watched(x, z); var same = (x - t.HandX) * (x - t.HandX) + (z - t.HandZ) * (z - t.HandZ) < 30 * 30; t.HandRanged = seen ? same ? t.HandRanged + 1 : 1 : same ? t.HandRanged : 0; t.HandX = x; t.HandZ = z;
        Log(_b[layer].Id, false, Side.Humans, Choice.FireForEffect, Why.Ordered, x, z, 1);
    }

    /// <summary>The pit in hand, for the aim view: the rings (least, reach), where the shell would land (held to the reach), its flight, the mark's edge, shells, loading and the word;
    /// Eye: the gun itself (the aim view's middle).</summary>
    private SteerNow PitNow()
    {
        var k = _steerPit; if ((uint)k >= (uint)_tubes.Length) return new SteerNow(-1, false, SteerNoGunner); var t = _tubes[k]; var d = t.Mortar ? _d.Mortar : _d.Howitzer; ref var b = ref _b[_steerI];
        var (x, z, dist) = PitAim(t, d); var on = MathF.Abs(Angle(t.Yaw, MathF.Atan2(x - t.X, z - t.Z))) <= OnBearing; var flight = d.Arc * MathF.Sqrt(dist);
        return new SteerNow(b.Id, true, "", Reload: t.Cool > 0 ? Math.Clamp(1 - t.Cool / MathF.Max(0.1f, d.Reload), 0, 1) : 0, Spread: ShellSure * PitLoose(t, d, x, z, dist, _steerSmoke), HullYaw: t.Yaw, TurretYaw: t.Yaw,
            TurretPitch: LaunchPitch(t.X, t.Z, x, z, d.Arc), Shells: t.Rounds, Settled: true, Least: d.Least, Reach: d.Reach, LandX: x, LandZ: z, Flight: flight, OnBearing: on, Word: _steerWord.Length == 0 ? "Ready" : _steerWord,
            Mode: 1, Smoke: _steerSmoke, EyeX: t.X, EyeY: _g.Walk(t.X, t.Z), EyeZ: t.Z);
    }

    /// <summary>The nest's arc: the bunker port's (its Yaw and Half), or the lip's (round where he faced when he set the gun down).</summary>
    private float NestYaw(float yaw) => _steerArcMid + Math.Clamp(Angle(_steerArcMid, float.IsFinite(yaw) ? yaw : _steerArcMid), -_steerArcHalf, _steerArcHalf);

    /// <summary>The bunker port the gunner in hand fires through, if he still stands at it.</summary>
    private bool NestPort(out PortSpot p)
    {
        p = default; if (_steerPort < 0 || _w is null || (uint)_steerBunker >= (uint)_w.Buildings.Count) return false; var s = _w.Buildings[_steerBunker]; ref readonly var b = ref _b[_steerI];
        if (s.Number != b.Within || b.Port != _steerPort || !AtNest(_steerI, s, KindOf(s))) return false; p = Spot(s, KindOf(s), _steerPort); return true;
    }

    /// <summary>How loose the gunner's round is by hand at the nest: his own spread at the hands (skill, fear, the squad's steadiness, the sights), never the open-ground gunner's
    /// worse, times steer.nest.spread (the gun rests on the slit or the lip).</summary>
    private float NestSpread(int i, BattleData.Weapon w)
    {
        ref var b = ref _b[i]; var p = _d.People; var st = _d.Steer; var s = w.Spread * 0.001f / MathF.Max(0.2f, b.Skill) * (1 + 1.3f * b.Press) * (b.Nerve < p.Shaken ? 1.8f : 1) * ((_steerHeld & SteerKeys.Scope) != 0 ? st.AdsSpread : st.HipSpread) * Wide(b, true);
        if (_w is not null && (uint)b.Group < (uint)Infantry) s *= Aims(_squads[b.Group]); return s * MathF.Max(0.05f, NestNumbers.Spread);
    }

    /// <summary>The gunner in hand: the aim held to the nest's arc (and 20 degrees up or down); held left fires at the gun's rate out of the slit or over the lip, each round kicking the aim;
    /// R reloads (empty and held left: he reloads by himself). On the lip, a move key or Space lifts the gun off: plain first person. The bunker's gunner gone from his slit: the hand ends.</summary>
    private void NestHands()
    {
        if (_steerPost >= 0) { PostNestHands(); return; } // v0.3.4 (v034-sky): a Gun nest (BattleSim.War.Nest.cs)
        ref var b = ref _b[_steerI]; if (b.Id != _steerId || !b.Able || b.Asleep || b.Down) { LetGo(SteerNoneLeft); return; } var keys = _steerHeld; var pressed = _steerPressed; b.Broken = false; b.Target = -1;
        var port = _steerPort >= 0; PortSpot p = default;
        if (port && !NestPort(out p)) { LetGo(NestNone); return; }
        if (!port && (_steer.Move.LengthSquared() > 0.01f || (pressed & SteerKeys.Vault) != 0 || !LipFor(_steerI))) { _steerMode = SteerMode.Man; if ((pressed & SteerKeys.Vault) != 0) _steerVault = true; _steerArcHalf = 0; return; } // off the lip: he is himself again
        var w = WeaponOf(b); var yaw = NestYaw(_steer.Yaw + _steerKickYaw); var pitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch);
        if (b.Reload <= 0 && b.Mags > 0 && ((pressed & SteerKeys.Reload) != 0 && b.Rounds < w.Magazine || b.Rounds == 0 && (keys & SteerKeys.Fire) != 0)) { b.Reload = _steerReloadOf = w.Reload / MathF.Max(0.2f, b.Skill) * (Step(b.Level)?.Reload ?? 1); b.Burst = 0; return; }
        if ((b.PartsLost & 1) != 0 || (keys & SteerKeys.Fire) == 0 || b.Reload > 0) { b.Fire = 1; return; } if (b.Cool > 0) return;
        b.Fire += w.Shots * Dt; while (b.Fire >= 1) { b.Fire -= 1; if (b.Rounds <= 0 || !NestShot(_steerI, ref b, w, yaw, pitch, port, p)) { b.Fire = 0; break; } Kick(ref b, 1); yaw = NestYaw(_steer.Yaw + _steerKickYaw); pitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch); }
    }

    /// <summary>One round from the nest along yaw and pitch: out of the slit (from the port's outside, as his own fire: a port's flash at the wall) or over the lip (his muzzle on it).
    /// The hands aim, so it may strike one of ours: the player aims (as every gun by hand). One thread (the hands' deeds).</summary>
    private bool NestShot(int i, ref Body b, BattleData.Weapon w, float yaw, float pitch, bool port, in PortSpot p)
    {
        var spread = NestSpread(i, w); yaw += Bell(ref b.Dice) * spread; pitch += Bell(ref b.Dice) * spread * 0.8f; var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        float ox, oz, y; if (port) { var o = RingOutAt(p, yaw); ox = o.X; oz = o.Y; y = _g.Walk(ox, oz) + p.Up + 1.4f; /* v0.3.4 (v034-garrison, B09): his floor's height; a ring's round leaves on the side it points */ } else { ox = b.X + dir.X * 0.3f; oz = b.Z + dir.Z * 0.3f; y = _g.Walk(b.X, b.Z) + (b.InTrench ? TrenchMuzzle : _d.Steer.Eye - 0.05f) + MathF.Max(0, NestNumbers.LipUp); }
        var most = _g.Strike(ox, y, oz, dir, w.Most * 1.4f); var far = most; var hit = Meets(i, ox, y, oz, dir, most, ref far, -1, speed: BoltSpeed(w));
        if (hit < 0 && _w is not null) WallHit(i, ox + dir.X * most, oz + dir.Z * most, w.Damage, w.Pen, 0.5f, _steerFx);
        Rounds(i, ref b, w, 0.5f, _steerFx, ox, oz, y, dir, most, far, hit, false, port); b.Act = Act.Fire; b.ActTime = 0; return true;
    }

    /// <summary>The nest in hand, for the sight and the panel: rounds, magazines, the reload, the spread; the arc (ArcMid, ArcHalf) and the eye (the slit, or over the lip); the word.</summary>
    private SteerNow NestNow()
    {
        if (_steerPost >= 0) return PostNestNow(); // v0.3.4 (v034-sky): a Gun nest (BattleSim.War.Nest.cs)
        ref var b = ref _b[_steerI]; var w = WeaponOf(b); float ex, ey, ez; string word;
        if (_steerPort >= 0 && NestPort(out var p) && p.Kind == 3) { ex = p.In.X; ez = p.In.Y; ey = _g.Walk(p.In.X, p.In.Y) + p.Up + 1.5f; word = NestRing; } /* v0.3.4 (v034-garrison, B09): over the ring's sights, on the tower's platform */
        else if (_steerPort >= 0 && NestPort(out p)) { var o = p.Out - p.Face; var l = o.Length(); o = l > 0.01f ? o / l : new Vector2(MathF.Sin(p.Yaw), MathF.Cos(p.Yaw)); var e = p.In + o * (PortBack - 0.3f); ex = e.X; ez = e.Y; ey = _g.Walk(p.Out.X, p.Out.Y) + p.Up + 1.35f; word = NestSlit; } // in the slit's reveal, just inside the wall (bunker.place: the slit is 1.15 to 1.5 m up, revealed through the wall)
        else { ex = b.X; ez = b.Z; ey = _g.Walk(b.X, b.Z) + (b.InTrench ? TrenchEye : _d.Steer.Eye) + MathF.Max(0, NestNumbers.LipUp); word = NestLip; }
        if (b.Reload > 0) word = NestReloading; else if ((b.PartsLost & 1) != 0) word = SteerNoWeapon;
        return new SteerNow(b.Id, true, "", b.Rounds, b.Mags, b.Reload > 0 ? Math.Clamp(1 - b.Reload / MathF.Max(0.01f, _steerReloadOf), 0, 1) : 0, NestSpread(_steerI, w), b.Yaw, NestYaw(_steer.Yaw), b.AimPitch, Word: word,
            KickPitch: _steerKickPitch, KickYaw: _steerKickYaw, Mode: 2, ArcMid: _steerArcMid, ArcHalf: _steerArcHalf, EyeX: ex, EyeY: ey, EyeZ: ez);
    }

    // ---- The body threads (Man, Garrisoned): he only turns and is posed; he never walks. Writes only himself.

    /// <summary>Man, the gunner in hand on a trench's lip: stands up to the lip, looks along the gun, reloads; no step taken.</summary>
    private void NestSteered(int i, ref Body b)
    {
        if (_steerPost >= 0) { PostNestSteered(i, ref b); return; } // v0.3.4 (v034-sky): a Gun nest's gunner (BattleSim.War.Nest.cs)
        b.Broken = false; b.Cool -= Dt; Move(i, ref b, 0, 0, false); b.Up = b.InTrench; var yaw = NestYaw(_steer.Yaw + _steerKickYaw); b.Yaw = b.AimYaw = yaw; b.AimPitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch);
        if (b.Reload > 0) { b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); Do(ref b, Act.Reload); return; } if (b.Act == Act.Fire && b.ActTime < 0.3f) return; Do(ref b, Act.Aim);
    }

    /// <summary>Garrisoned, the gunner in hand at his slit: at his place, looking along the gun within the port's arc, reloading; the bunker's own aiming and firing are the hands'.</summary>
    private void NestInBunker(int i, ref Body b)
    {
        b.Broken = false; b.Cool -= Dt; b.Up = false; var yaw = NestYaw(_steer.Yaw + _steerKickYaw); b.Yaw = b.AimYaw = yaw; b.AimPitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -NestPitch, NestPitch); b.Target = -1;
        if (b.Reload > 0) { b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); Do(ref b, Act.Reload); return; } if (b.Act == Act.Fire && b.ActTime < 0.3f) return; Do(ref b, Act.Aim);
    }
}
