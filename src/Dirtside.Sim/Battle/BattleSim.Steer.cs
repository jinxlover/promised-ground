using System.Numerics;
using Told = Dirtside.Sim.Order;

namespace Dirtside.Sim.Battle;

// Build 4, direct control (items 1 and 2; L-direct-control.md 3.1, 3.3, 3.4; critic 2.1, 3.2, 3.13). Owned by the steer-rules track (wave 1), then blast-rules (rockets, wave 2) and ox (wave 3).
// The player drives one body by hand: ICommanded.Steer each frame (between steps, one thread; the last one before a step wins), ICommanded.Steering for the sight and the panel.
// It is held state, not an order: nothing of it is written to the recording or saved, and a loaded war starts with nobody driven.
// What can be driven: a soldier on foot (rifleman, sergeant, gunner, Engineer, medic, launcher, kit), a gun truck (drive the truck, aim the gunner), a howitzer tank (drive the hull,
// the turret follows the aim point, it fires only when stopped and settled), the Ox (driven the same way; its turret and gun follow the look: BattleSim.War.Tank.cs), the Construction
// Vehicle (its arm stowed) and (v0.1.1, item 10) a cargo truck: an errand it had waits, load aboard, until it is let go; a free one takes no work while driven. Men riding a truck: the truck is driven. Not: workers,
// gun crews, men inside a bunker, the down and the asleep.
// Taking a body takes its squad (and its whole band) back from the AI commander (critic 3.13); the commander never gets a driven squad. The others of the squad keep their own
// minds and follow the driven man: when he is further than steer.squadFollow from their posts, they are posted round him again (an ordinary Move, the band's way for a band).
// The driven man down or dead: the hand goes to the next able man of his squad (then of his band), and ends when there is none. A vehicle lost: it ends.
// Firing by hand goes through FireAlong, one dispatch per role, to the same rounds the AI fires: the same spread (skill, fear, pinned, the squad's steadiness), the same walls.
// Order of a tick: StepSteer (from Batteries, one thread, before anybody moves) takes the keys pressed since the last tick, fires, reloads, throws, re-posts the squad, swaps a
// fallen man; then the driven body moves in its own Man() on the body threads (Steered, Driven); StepGunTanks turns a howitzer tank's turret and loads it (BattleSim.War.GunTank.cs).
public sealed partial class BattleSim
{
    private enum SteerMode : byte { None, Man, Truck, GunTank, Tank, /* Build 5 (C4, vehicles-wire): the Plough, driven with its arm stowed */ Plough, /* v0.1.1 (item 10): a cargo truck */ Cargo, /* v0.3.2 (contract; v032-guns, G06): a gun pit taken by hand, a machine gun nest (a bunker's slit or a trench's lip); nothing sets them until v032-guns */ Pit, Nest, /* v0.3.4 (contract): v034-sky a Sky gun taken by hand (the sky sight, SteerNow.Mode 3); v034-thatch the Thatch driven and its mount aimed */ Sky, Thatch }

    private const string SteerNobody = "Nobody there", SteerBug = "Only our own can be driven", SteerDown = "He is down", SteerInside = "Inside: leave it first", SteerOnTruck = "Aboard: get off first",
        SteerPlough = "Construction Vehicles build by themselves", SteerPloughDriven = "Scoop stowed", SteerCargo = "It can't be driven", SteerWorker = "Labourers work by themselves", SteerCrew = "Gun crews serve their gun",
        SteerNoneLeft = "Nobody left to drive", SteerLost = "The vehicle is lost", SteerNoGunner = "Nobody at the gun",
        StanceStanding = "Standing", StanceCrouching = "Crouching", StanceProne = "Prone", StanceTrench = "In a trench", StanceSliding = "Sliding", StanceSprinting = "Sprinting"; // v0.1.8 (ui, items 18, 20): the tube is no stance (SteerNow.Tube says it); sprinting has its word

    [Save.Made("the player's hands: held state, not an order; a loaded war starts with nobody driven")] private Sim.Steer _steer;
    [Save.Made("the player's hands: held state")] private int _steerI = -1, _steerId = -1, _steerAsked = -1, _steerGroup = -1;
    [Save.Made("the player's hands: held state")] private SteerMode _steerMode;
    [Save.Made("the player's hands: held state")] private SteerKeys _steerHeld, _steerPressed;
    [Save.Made("the player's hands: held state")] private bool _steerTube, _steerVault;
    /// <summary>The player sent the driven man's squad somewhere (the middle button, steer-look): it stays there instead of following him, until he comes back within steer.squadFollow of it.</summary>
    [Save.Made("the player's hands: held state")] private bool _steerStay;
    [Save.Made("the player's hands: held state")] private float _steerReloadOf = 1;
    /// <summary>v0.1.7b (review): the way the driven man's room ahead faces (radians, as Body.Yaw); it follows his look at steer.roomTurn degrees a second, so a flick of the view
    /// doesn't throw the mates beside him at once. NaN: not yet set (the room is round until it is).</summary>
    [Save.Made("the player's hands: held state")] private float _steerRoomYaw = float.NaN;
    [Save.Made("the player's hands: held state")] private string _steerWhy = "", _steerWord = "";
    /// <summary>v031-melee: what the first-person view says while his weapon is snapped, and while he takes a new one at a store (plan 07 B.3, Q11).</summary>
    private const string SteerNoWeapon = "No weapon", SteerReArming = "Re-arming";
    /// <summary>v031-melee (review): seconds the driven man has stood at a store with his weapon snapped (wound.reArm takes him a new one); 0: not re-arming.</summary>
    [Save.Made("the player's hands: held state")] private float _steerReArm;
    [Save.Made("filled and emptied within one step")] private readonly FxList _steerFx = new();
    /// <summary>Build 5 (fp W1, the AAA feel): recoil moves the aim the rules fire along (radians up and to his left), and comes back to where the hands aim at held.recover a second.</summary>
    [Save.Made("the player's hands: held state")] private float _steerKickPitch, _steerKickYaw;
    /// <summary>Build 5 (fp W1): a slide (crouch pressed while sprinting): seconds left of held.slide, and the way he slides (world, unit).</summary>
    [Save.Made("the player's hands: held state")] private float _steerSlide, _steerSlideX, _steerSlideZ;
    private static readonly BattleData.HeldData HeldNone = new();
    private BattleData.HeldData HeldNumbers => _d.Steer.Held ?? HeldNone;
    /// <summary>The kick the hands' aim has now (radians), and the slide (0 none, else the share of it left): for the checks and the picture.</summary>
    public (float Pitch, float Yaw, float Slide) SteerKick => (_steerKickPitch, _steerKickYaw, _steerSlide > 0 ? _steerSlide / MathF.Max(0.01f, HeldNumbers.Slide) : 0);

    /// <summary>The player's hands on one body (<see cref="Sim.Steer"/>); Body -1 lets go. Between steps, one thread. A new Body is taken (or refused, and Steering says why);
    /// the same Body again only updates the hands. The picture may keep sending the old Id after the hand moved on to the next man: that changes nothing.</summary>
    public void Steer(in Sim.Steer steer)
    {
        if (_online is not null && PlayerSide != Side.Humans) return; // v0.3: online, only the person who plays the ship drives (War/BattleSim.War.Online.cs SteerAs)
        SteerHands(steer);
    }

    /// <summary>The hands themselves (Steer here, or SteerAs for the ship's far player).</summary>
    private void SteerHands(in Sim.Steer steer)
    {
        if (CraftHeld(steer)) return; // v0.3.10 (v0310-cover): an aircraft's gun (War/BattleSim.War.CraftCoverHand.cs)
        if (steer.Body < 0) { LetGo(""); _steerAsked = -1; return; }
        if (steer.Body != _steerAsked) { _steerAsked = steer.Body; Take(steer.Body); }
        if (_steerI < 0) return;
        var keys = steer.Keys; _steerPressed |= keys & ~_steerHeld; _steerHeld = keys;
        var was = _steer; var move = steer.Move; if (!float.IsFinite(move.X) || !float.IsFinite(move.Y)) move = Vector2.Zero; move = Vector2.Clamp(move, -Vector2.One, Vector2.One);
        _steer = steer with { Move = move, Yaw = float.IsFinite(steer.Yaw) ? steer.Yaw : was.Yaw, Pitch = float.IsFinite(steer.Pitch) ? Math.Clamp(steer.Pitch, -1.4f, 1.4f) : was.Pitch,
            AimX = float.IsFinite(steer.AimX) ? steer.AimX : was.AimX, AimZ = float.IsFinite(steer.AimZ) ? steer.AimZ : was.AimZ };
    }

    /// <summary>What the driven body can do now. Nobody: Body -1, and Why says why the hand stopped (or "" when it was let go).</summary>
    public SteerNow Steering()
    {
        if (_steerCraft != 0) return CraftGunNow(); // v0.3.10 (v0310-cover)
        if (_steerI < 0) return _steerWhy.Length == 0 ? SteerNow.Nobody : new SteerNow(-1, false, _steerWhy);
        ref var b = ref _b[_steerI];
        switch (_steerMode)
        {
            case SteerMode.Man:
            {
                var tube = Tube(b); var w = WeaponOf(b); var word = (b.PartsLost & 1) != 0 ? _steerReArm > 0 ? SteerReArming : SteerNoWeapon : _steerSlide > 0 ? StanceSliding : b.InTrench ? StanceTrench : (_steerHeld & SteerKeys.Prone) != 0 ? StanceProne : (_steerHeld & SteerKeys.Crouch) != 0 ? StanceCrouching : (_steerHeld & SteerKeys.Sprint) != 0 && b.Act == Act.Run ? StanceSprinting : StanceStanding;
                return new SteerNow(b.Id, true, "", tube ? b.Mounds : b.Rounds, tube ? 0 : b.Mags, (tube ? b.Wait : b.Reload) is var left && left > 0 ? Math.Clamp(1 - left / MathF.Max(0.01f, _steerReloadOf), 0, 1) : 0, HandSpread(_steerI, w), Word: word,
                    KickPitch: _steerKickPitch, KickYaw: _steerKickYaw, Slide: SteerKick.Slide, Tube: tube);
            }
            case SteerMode.Truck: return SowerNow(_steerI, _steerWord); // Build 5: every armed truck is a Sower now (BattleSim.War.Armed.cs)
            case SteerMode.GunTank: return GunTankNow(_steerI, _steerWord);
            case SteerMode.Tank: return OxNow(_steerI);
            case SteerMode.Pit: return PitNow(); // v0.3.2 (v032-guns, G06): a gun pit by hand (War/BattleSim.War.HandGuns.cs)
            case SteerMode.Nest: return NestNow(); // v0.3.2: a machine gun nest by hand
            case SteerMode.Sky: return SkyNow(); // v0.3.4 (contract; v034-sky): a Sky gun by hand (War/BattleSim.War.SkyGun.cs)
            case SteerMode.Thatch: return ThatchNow(_steerI); // v0.3.4 (contract; v034-thatch): the Thatch (War/BattleSim.War.Thatch.cs)
            default: return new SteerNow(b.Id, true, "", HullYaw: b.Yaw, TurretYaw: b.AimYaw, TurretPitch: b.AimPitch, Speed: MathF.Sqrt(b.VX * b.VX + b.VZ * b.VZ), Word: _steerWord);
        }
    }

    /// <summary>The body with this Id is taken, or refused with a reason.</summary>
    private void Take(int id)
    {
        var why = CanSteer(SlotOf(id), out var mode, out var at, out var group); if (why.Length > 0) { LetGo(why); return; }
        ReleaseGun(); /* v0.3.2 (v032-guns): a gun in hand before goes back to its crew */ _steerI = at; _steerId = _b[at].Id; _steerMode = mode; _steerGroup = group; _steerWhy = _steerWord = ""; _steerStay = false; _steerHeld = _steerPressed = SteerKeys.None; _steerTube = _steerVault = false; _steerKickPitch = _steerKickYaw = _steerSlide = 0; _steerRoomYaw = float.NaN; _steerReArm = 0;
        _steer = new Sim.Steer(_steerId, Vector2.Zero, _b[at].Yaw, 0, SteerKeys.None, _b[at].X, _b[at].Z, 1);
        if (mode == SteerMode.Man) { ref var b = ref _b[at]; b.Broken = false; b.Target = -1; b.Burst = 0; }
        if (mode is SteerMode.Pit or SteerMode.Nest or SteerMode.Sky /* v0.3.4 (contract; v034-sky) */) { HoldGun(at); ref var b = ref _b[at]; b.Broken = false; b.Target = -1; b.Burst = 0; } // v0.3.2 (v032-guns, G06)
        if (_w is not null && (uint)group < (uint)Infantry) { TakeBack(group); if (mode is SteerMode.GunTank or SteerMode.Truck && _squads[group].Truck >= 0) { ref var r = ref _w.Rides[_squads[group].Truck - FirstTruck]; if (r.Armed) { r.Mission = r.Rippling = r.Holding = false; r.Shells = 0; } } } // only the Sower: Shells is its own count there; a howitzer tank keeps its shells (gaps)
    }

    private void LetGo(string why) { ReleaseGun(); /* v0.3.2 (v032-guns): the gun goes back to its battery and crew */ _steerCraft = 0; /* v0.3.10 (v0310-cover) */ _steerI = _steerId = _steerGroup = -1; _steerMode = SteerMode.None; _steerWhy = why; _steerWord = ""; _steerHeld = _steerPressed = SteerKeys.None; _steerTube = _steerVault = false; _steerKickPitch = _steerKickYaw = _steerSlide = 0; _steerRoomYaw = float.NaN; _steerReArm = 0; }

    /// <summary>v0.1.7b (review): the room ahead turns toward the driven man's look at steer.roomTurn degrees a second (BattleSim.Move.cs RoomAt).</summary>
    private void RoomYaw()
    {
        var y = _b[_steerI].Yaw; if (!float.IsFinite(y)) return; if (!float.IsFinite(_steerRoomYaw)) { _steerRoomYaw = y; return; }
        var most = _d.Steer.RoomTurn * MathF.PI / 180 * Dt; _steerRoomYaw = MathF.IEEERemainder(_steerRoomYaw + Math.Clamp(MathF.IEEERemainder(y - _steerRoomYaw, MathF.Tau), -most, most), MathF.Tau);
    }

    /// <summary>"" and how body i would be driven (the body actually driven, and its squad), or why it can't be.</summary>
    private string CanSteer(int i, out SteerMode mode, out int at, out int group)
    {
        mode = SteerMode.None; at = -1; group = -1; if (i < 0) return SteerNobody; ref var b = ref _b[i];
        if (b.Side != Side.Humans) return SteerBug; if (!b.Able || b.Asleep) return SteerDown;
        if (b.Role == Role.Driver) return Vehicle(i, out mode, out at, out group);
        if (b.Role == Role.Hand) return SteerWorker; if (b.Role == Role.Crew && PostFor(i, out mode, out at, out group) is { } post) return post; /* v0.3.4 (contract; v034-sky): a Sky gun's or a Gun nest's crewman */ if (b.Role == Role.Crew && PitFor(i, out mode, out at, out group) is { } pit) return pit; /* v0.3.2 (v032-guns, G06): a gun pit's crewman: the pit by hand */ if (b.Role == Role.Crew) return SteerCrew;
        if (b.Riding) { if (b.Carrier >= 0 && _b[b.Carrier].Role == Role.Driver && Vehicle(b.Carrier, out mode, out at, out group) is { Length: 0 } ok) return ok; mode = SteerMode.None; at = group = -1; return SteerOnTruck; }
        if (b.Within >= 0 && NestFor(i, out mode, out at, out group) is { } nest) return nest; // v0.3.2 (v032-guns, G06): in a bunker: its machine gunner at the slit
        if (b.Within >= 0 || InBuilding(b) || b.Where == 4) return SteerInside; if (b.Group >= Infantry) return SteerCrew;
        if (LipFor(i)) { mode = SteerMode.Nest; at = i; group = b.Group; return ""; } // v0.3.2: a machine gunner in a trench sets his gun on the lip
        mode = SteerMode.Man; at = i; group = b.Group; return "";
    }

    /// <summary>A truck body: what kind of ride it is, and whether it can be driven by hand.</summary>
    private string Vehicle(int truck, out SteerMode mode, out int at, out int group)
    {
        mode = SteerMode.None; at = group = -1; if (_w is null || truck < FirstTruck || truck >= FirstTruck + TruckSlots) return SteerCargo; ref readonly var r = ref _w.Rides[truck - FirstTruck];
        if (r.Plough) { if (r.Lift == Lift.None) return SteerPlough; if (!_b[truck].Able) return SteerLost; mode = SteerMode.Plough; at = truck; group = r.Squad; return ""; } // Build 5 (C4): driven by hand, its arm stowed; it digs nothing while driven
        if (r.Armed || r.GunTank || r.BattleTank || r.Thatch /* v0.3.4 (contract; v034-thatch) */)
        {
            if (r.Lift == Lift.None || !_b[truck].Able) return SteerLost;
            mode = r.GunTank ? SteerMode.GunTank : r.BattleTank ? SteerMode.Tank : r.Thatch ? SteerMode.Thatch : SteerMode.Truck; at = truck; group = r.Squad; return "";
        }
        // v0.1.1 (item 10): a cargo truck, empty, hauling or carrying a squad. No squad of its own: the one riding it may get off without the hand letting go.
        if (!Hauler(_b[truck])) return SteerCargo; if (!_b[truck].Able) return SteerLost; mode = SteerMode.Cargo; at = truck; group = -1; return "";
    }

    /// <summary>The squad (by number) being driven, or -1. The AI commander never takes a driven squad.</summary>
    private int SteeredSquad => _steerI < 0 ? -1 : _steerGroup;
    /// <summary>Whether body i is the one driven by hand.</summary>
    private bool Steered(int i) => i == _steerI && _steerI >= 0;

    /// <summary>Every tick, one thread, before anybody moves (from Batteries): the hands' keys since the last tick. Fires, reloads, throws; the squad follows; a fallen man is swapped.</summary>
    private void StepSteer()
    {
        if (_steerI < 0) { _steerPressed = SteerKeys.None; return; }
        _steerFx.N = 0; ref var b = ref _b[_steerI]; Recover();
        if (_steerMode == SteerMode.Man)
        {
            if (b.Id != _steerId || !b.Able || b.Asleep || b.Riding || b.Within >= 0) { NextMan(); if (_steerI < 0) return; }
            ManHands(_steerI); RoomYaw(); if (_tick % 10 == 0) Follow(_steerI); if (_w is not null) SteerReArms(_steerI); // v031-melee (review): a snapped weapon is replaced at a store in first person too
        }
        else if (_steerMode is SteerMode.Pit or SteerMode.Nest) GunHands(); // v0.3.2 (v032-guns, G06): a gun pit or a machine gun nest by hand (War/BattleSim.War.HandGuns.cs)
        else if (_steerMode == SteerMode.Sky) SkyHands(); // v0.3.4 (contract; v034-sky): a Sky gun by hand
        else
        {
            if (b.Id != _steerId || !b.Able || _w is null || Vehicle(_steerI, out var mode, out _, out var group) is { Length: > 0 } || mode != _steerMode || group != _steerGroup) { LetGo(SteerLost); return; }
            VehicleHands(_steerI);
        }
        if (_steerFx.N > 0) Carry(_steerFx); _steerPressed = SteerKeys.None;
    }

    /// <summary>The driven man is down, gone or inside: the hand goes to the next able man of his squad, then of his band; with none, it ends.</summary>
    private void NextMan()
    {
        var q = _squads[_steerGroup]; var next = NextAble(q); if (next < 0 && q.Band >= 0) for (var k = 0; k < Infantry && next < 0; k++) if (k != q.I && _squads[k].Band == q.Band) next = NextAble(_squads[k]);
        if (next < 0) { LetGo(SteerNoneLeft); return; }
        _steerI = next; _steerId = _b[next].Id; _steerGroup = _b[next].Group; _steerWhy = ""; _steerTube = false; _steerReArm = 0; _steerKickPitch = _steerKickYaw = _steerSlide = 0; _steerRoomYaw = float.NaN; ref var b = ref _b[next]; b.Broken = false; b.Target = -1; b.Burst = 0;
        if (_w is not null) TakeBack(_steerGroup); // Build 5 (item 30): the hand passed to another squad of the band: that squad is the player's too, never the commander's while driven
    }
    private int NextAble(Squad q) { for (var i = q.First; i < q.First + q.Count; i++) { ref var m = ref _b[i]; if (m.Able && !m.Asleep && !m.Riding && m.Within < 0 && m.Role is not (Role.Crew or Role.Hand or Role.Driver)) return i; } return -1; }

    /// <summary>The others of the squad (and of its band) follow the driven man: further than steer.squadFollow from their posts, and they are posted round him again.</summary>
    private void Follow(int i)
    {
        ref var b = ref _b[i]; var q = _squads[b.Group]; if (GroupLifts(q)) { _steerStay = true; return; } /* v0310-fix-lift: they wait for their Lift, or fly: they stay where it brings them until he comes there */ float x = 0, z = 0; var n = 0;
        for (var m = 0; m < q.Count; m++) { var j = q.First + m; if (j == i || !_b[j].Able) continue; x += q.PostX[m]; z += q.PostZ[m]; n++; }
        if (n == 0) return; x /= n; z /= n; var from = _d.Steer.SquadFollow; var near = (x - b.X) * (x - b.X) + (z - b.Z) * (z - b.Z) < from * from;
        if (_steerStay) { if (near) _steerStay = false; return; } if (near) return; // sent away by the player: they stay until he rejoins them
        // v0.1.8 (fp, round 15: placed round him, half of them stood in front and walked single file down his line of fire): a line across his look, steer.squadBack metres behind him,
        // facing where he looks (a drawn line: they face left of it as one looks along it, BattleSim.Hands.cs FrameOf).
        var yaw = float.IsFinite(_steerRoomYaw) ? _steerRoomYaw : b.Yaw; float fx = MathF.Sin(yaw), fz = MathF.Cos(yaw), back = _d.Steer.SquadBack, half = MathF.Max(1, n - 1) * _d.Commands.Space / 2; // one man: still a line, a space long
        float cx = b.X - fx * back, cz = b.Z - fz * back; // along the line: (fz, -fx), so its left is his look
        var o = new Told(OrderKind.Move, q.I, cx - fz * half, cz + fx * half, cx + fz * half, cz - fx * half, What: 1); if (q.Band >= 0) GiveToBand(_squads[q.Band], o); else GiveSquad(q, o);
    }

    /// <summary>The driven man's hands: weapon swap (a launcher's tube), reload, grenade, fire. One thread.</summary>
    private void ManHands(int i)
    {
        ref var b = ref _b[i]; var keys = _steerHeld; var pressed = _steerPressed; b.Broken = false; b.Target = -1;
        if ((pressed & SteerKeys.Slide) != 0) StartSlide(ref b, keys);
        var aimYaw = _steer.Yaw + _steerKickYaw; var aimPitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -1.4f, 1.4f); // recoil moves the aim (Build 5)
        if ((pressed & SteerKeys.NextWeapon) != 0 && b.Role == Role.Launcher) _steerTube = !_steerTube; if ((pressed & SteerKeys.Vault) != 0) _steerVault = true;
        var tube = Tube(b); var w = WeaponOf(b);
        if (!tube && b.Reload <= 0 && b.Mags > 0 && ((pressed & SteerKeys.Reload) != 0 && b.Rounds < w.Magazine || b.Rounds == 0 && (keys & SteerKeys.Fire) != 0))
        { b.Reload = _steerReloadOf = w.Reload / MathF.Max(0.2f, b.Skill) * (Step(b.Level)?.Reload ?? 1); b.Burst = 0; return; }
        if ((pressed & SteerKeys.Grenade) != 0 && b.Reload <= 0) GrenadeAlong(i, aimYaw, aimPitch);
        if ((b.PartsLost & 1) != 0) { b.Fire = 1; return; } // v031-melee (plan 07 B.3, Q11): a Biter snapped his weapon: he can't fire until he re-arms at a crate, depot or the ship (SteerReArms)
        if ((keys & SteerKeys.Fire) == 0 || b.Reload > 0) { b.Fire = 1; return; }
        if (b.Cool > 0) return;
        if (tube || b.Role == Role.Flamer || w.Burst <= 1)
        {
            if ((pressed & SteerKeys.Fire) != 0 || b.Role == Role.Flamer) { if (FireAlong(i, aimYaw, aimPitch) && b.Role != Role.Flamer) { if (!tube) b.Cool = 1 / MathF.Max(0.5f, w.Shots); Kick(ref b, tube ? 3 : 1); } }
            return; // one round a pull; the flamer while held
        }
        b.Fire += w.Shots * Dt; while (b.Fire >= 1) { b.Fire -= 1; if (b.Rounds <= 0 || !FireAlong(i, _steer.Yaw + _steerKickYaw, Math.Clamp(_steer.Pitch + _steerKickPitch, -1.4f, 1.4f))) { b.Fire = 0; break; } Kick(ref b, 1); } // a machine gun: as long as it is held, each round kicking the aim on
    }

    /// <summary>A launcher with his tube up (NextWeapon) and rockets left; else his rifle.</summary>
    private bool Tube(in Body b) => _steerTube && b.Role == Role.Launcher && b.Mounds > 0;

    /// <summary>A driven vehicle's guns. One thread.</summary>
    private void VehicleHands(int i)
    {
        ref var b = ref _b[i]; var keys = _steerHeld; var pressed = _steerPressed; var fire = (keys & SteerKeys.Fire) != 0;
        switch (_steerMode)
        {
            case SteerMode.Truck: SowerHands(i); return; // Build 5: the Sower: aim, legs, held left ripples (BattleSim.War.Armed.cs)
            case SteerMode.Thatch: ThatchHands(i); return; // v0.3.4 (contract; v034-thatch): drive, the hood follows the look, held left fires
            case SteerMode.Plough: { ref var r = ref _w!.Rides[i - FirstTruck]; r.AimYaw = r.AimPitch = float.NaN; r.ArmPhase = 0; _steerWord = SteerPloughDriven; return; } // Build 5 (C4): no guns; the arm stays stowed while driven
            case SteerMode.Cargo: _steerWord = ""; return; // v0.1.1 (item 10): no guns. An errand it had waits (its load stays aboard) and goes on once let go; a free one is given no work while driven (Haul.cs Assign)
            case SteerMode.GunTank:
            {
                ref var r = ref _w!.Rides[i - FirstTruck]; r.Mission = false; r.AimX = _steer.AimX; r.AimZ = _steer.AimZ; _steerWord = GunTankWhy(i, r.AimX, r.AimZ);
                if (fire && _steerWord.Length == 0) CannonAlong(i, b.AimYaw, b.AimPitch);
                return;
            }
            default: { if ((pressed & SteerKeys.NextWeapon) != 0) OxNextShell(i); /* v0.3.2 (v032-guns, G21): Q or the wheel: the next shell kind */ _steerWord = OxWhy(i); if (fire && (pressed & SteerKeys.Fire) != 0) CannonAlong(i, b.AimYaw, b.AimPitch); return; } // the Ox: the turret and the gun follow the look at their rates (StepOxen); one round a pull
        }
    }

    /// <summary>The able gunner riding a gun truck's crew squad, or -1.</summary>
    private int GunnerOf(int group)
    {
        if ((uint)group >= (uint)Infantry) return -1; var q = _squads[group]; for (var i = q.First; i < q.First + q.Count; i++) if (_b[i].Able && _b[i].Role == Role.Gunner && _b[i].Riding && _b[i].Carrier == q.Truck) return i; return -1;
    }

    /// <summary>How loose a hand-fired round is now (radians): the AI's own spread (skill, being pinned, fear, a gunner standing in the open, the squad's steadiness), times the hip or the
    /// sights (Scope held), times moving (steer.moveSpread).</summary>
    private float HandSpread(int i, BattleData.Weapon w)
    {
        ref var b = ref _b[i]; var p = _d.People; var st = _d.Steer; var keys = i == _steerI || b.Riding ? _steerHeld : SteerKeys.None; var moving = !b.Riding && b.VX * b.VX + b.VZ * b.VZ > 0.25f;
        var s = w.Spread * 0.001f / MathF.Max(0.2f, b.Skill) * (1 + 1.3f * b.Press) * (b.Nerve < p.Shaken ? 1.8f : 1) * (b.Role == Role.Gunner && !b.InTrench && !b.Riding && (keys & SteerKeys.Prone) == 0 ? 2.5f : 1)
            * ((keys & SteerKeys.Scope) != 0 ? st.AdsSpread : st.HipSpread) * (moving ? st.MoveSpread : 1) * Wide(b, true); // v0.3.9 (v039-temper): his rank's aim
        if (_w is not null && b.Group < Infantry) s *= Aims(_squads[b.Group]); return s;
    }

    /// <summary>The driven man on the body threads: he walks, runs, crouches, lies, climbs in and out of trenches (Vault), and looks where the hands look. Fear grows his spread, but he
    /// never runs by himself. Writes only himself and deeds.</summary>
    private void Steered(int i, ref Body b, Squad q, FxList fx)
    {
        b.Broken = false; b.Cool -= Dt; b.Think -= Dt; if (b.Think <= 0) { b.Think = 0.25f; b.Threat = Closest(b.X, b.Z, 5, Side.Bugs, true); Feel(ref b, q, _d.People); }
        if (b.Threat >= 0 && !_s[b.Threat].Alive) b.Threat = -1; if (b.Carries >= 0) fx.Add(FxKind.Put, i);
        var keys = _steerHeld; var st = _d.Steer; var k = _d.Kinds[b.Kind]; b.Yaw = _steer.Yaw; b.AimYaw = _steer.Yaw + _steerKickYaw; b.AimPitch = Math.Clamp(_steer.Pitch + _steerKickPitch, -1.4f, 1.4f);
        if (_steerVault) { _steerVault = false; if (b.InTrench) Leave(ref b); else if (_g.NodeOn(b.X, b.Z) is var n && n != Footing.Nowhere) Enter(ref b, n); }
        if (b.Climb > 0) { b.Climb -= Dt; _steerSlide = 0; Move(i, ref b, 0, 0, false); Do(ref b, Act.Emerge); return; }
        if (_steerSlide > 0)
        {
            // Build 5 (fp W1): the slide. Fast at first (held.slideSpeed times his run), easing to a crouched walk over held.slide; the look stays free, the keys don't steer it.
            var h = HeldNumbers; var left = Math.Clamp(_steerSlide / MathF.Max(0.01f, h.Slide), 0, 1); var fast = k.Run * h.SlideSpeed * b.Pace; var slow = k.Walk * st.CrouchSpeed * b.Pace; var v = slow + (fast - slow) * left * left;
            _steerSlide = MathF.Max(0, _steerSlide - Dt); Move(i, ref b, _steerSlideX * v, _steerSlideZ * v, false); b.Up = false;
            if (b.Reload > 0) { b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); }
            if (!(b.Act == Act.Fire && b.ActTime < 0.3f)) Do(ref b, Act.TakeCover); return;
        }
        var prone = (keys & SteerKeys.Prone) != 0; var crouch = !prone && (keys & SteerKeys.Crouch) != 0; var sprint = (keys & SteerKeys.Sprint) != 0 && !prone && !crouch && b.Reload <= 0;
        var speed = (sprint ? k.Run : k.Walk * (prone ? st.ProneSpeed : crouch ? st.CrouchSpeed : 1)) * b.Pace * (b.Hp < 60 ? 0.75f : 1);
        var move = _steer.Move; if (move.LengthSquared() > 1) move = Vector2.Normalize(move); float s = MathF.Sin(_steer.Yaw), c = MathF.Cos(_steer.Yaw);
        float wx = (s * move.Y - c * move.X) * speed, wz = (c * move.Y + s * move.X) * speed; Move(i, ref b, wx, wz, false); // his right is (-cos, sin): a yaw that grows turns him left (steer-look)
        b.Up = b.InTrench && !crouch && !prone;
        if (b.Reload > 0) { b.Reload -= Dt; if (b.Reload <= 0) Loaded(ref b); }
        var moving = move.LengthSquared() > 0.01f;
        if (b.Act == Act.Throw && b.ActTime < 0.8f || b.Act == Act.Fire && b.ActTime < 0.3f) return;
        if (_steerReArm > 0 && !moving) { Do(ref b, Act.Hand); return; } // v031-melee (review): taking a new weapon at a store
        Do(ref b, b.Reload > 0 && !moving ? Act.Reload : moving ? prone ? Act.Crawl : sprint ? Act.Run : Act.Walk : prone || crouch && !b.InTrench ? Act.TakeCover : Act.Aim);
    }

    /// <summary>A driven vehicle's hull on the body threads. W / S: throttle and brake (reverse once stopped), A / D: steer. v0.1.2 (drive W3, B12 2.7): the drive model
    /// (War/BattleSim.War.Drive.cs DriveHand): wheels steer the front wheels and turn through an arc, tracks turn one track faster or pivot. Writes only itself.</summary>
    private void Driven(int i, ref Body b) { if (IsVehicle(i)) DriveHand(i, ref b); else if (_steerMode == SteerMode.Sky) SkySteered(i, ref b); /* v0.3.4 (v034-sky): the Sky gun's layer at the wheels (War/BattleSim.War.SkyGun.cs) */ else { Move(i, ref b, 0, 0, false); Do(ref b, Act.Idle); } }

    /// <summary>Body <paramref name="i"/> (a place in the body list) fires by hand along yaw and pitch (radians). Dispatches by role. Returns whether a shot left. One thread.</summary>
    private bool FireAlong(int i, float yaw, float pitch) => _b[i].Role switch
    {
        Role.Launcher when Tube(_b[i]) => RocketAlong(i, yaw, pitch),
        Role.Flamer => FlameAlong(i, yaw, pitch),
        Role.Crew or Role.Driver => CannonAlong(i, yaw, pitch),
        _ => ShotAlong(i, yaw, pitch), // rifleman, sergeant, gunner, Engineer, marksman, short gun, medic, a launcher with his rifle
    };

    /// <summary>A laser bolt (or the short gun's fan) along yaw and pitch: the AI's own (<see cref="Rounds"/>) with the hand's spread. It may strike a friend first: the player aims.</summary>
    /// <summary>v0.1.4 (note 8, review): over the untouched ground, where the driven man in a trench fires from: standing, over the lip; crouched or prone, from his own height
    /// over the trench's floor (under the lip: he is hidden, and his shot meets the wall), as he is drawn and as the rules count him (Up).</summary>
    private float InTrenchAt(SteerKeys keys, float up, float prone, float crouch) => (keys & SteerKeys.Prone) != 0 ? prone - _field.TrenchDepth : (keys & SteerKeys.Crouch) != 0 ? crouch - _field.TrenchDepth : up;

    private bool ShotAlong(int i, float yaw, float pitch)
    {
        ref var b = ref _b[i]; var w = WeaponOf(b); if (b.Rounds <= 0) return false; var fx = _steerFx; var keys = i == _steerI ? _steerHeld : SteerKeys.None; var ground = _g.Walk(b.X, b.Z);
        var y = b.InTrench ? ground + InTrenchAt(keys, TrenchMuzzle, 0.25f, 0.85f) : b.Riding ? ground + _d.Steady.Eye - 0.05f : ground + ((keys & SteerKeys.Prone) != 0 ? 0.25f : (keys & SteerKeys.Crouch) != 0 ? 0.85f : 1.35f);
        var spread = HandSpread(i, w); yaw += Bell(ref b.Dice) * spread; pitch += Bell(ref b.Dice) * spread * 0.8f;
        var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)); var most = _g.Strike(b.X, y, b.Z, dir, w.Most * 1.4f); var far = most; var hit = Meets(i, b.X, y, b.Z, dir, most, ref far, -1, speed: BoltSpeed(w)); // v0.1.2: a bolt meets a mover where it will be
        if (hit < 0 && _w is not null) WallHit(i, b.X + dir.X * most, b.Z + dir.Z * most, w.Damage, w.Pen, 0.5f, fx);
        Rounds(i, ref b, w, 0.5f, fx, b.X, b.Z, y, dir, most, far, hit, false, false); b.Act = Act.Fire; b.ActTime = 0; return true;
    }

    /// <summary>A rocket from the launcher's tube along yaw and pitch (the blast-rules track). Gravity pulls it down as it pulls the AI's (RocketPath); his sight raises the tube for
    /// the range of what it looks at. The AI's spread (HandSpread), the same back-blast (he can hurt his own men: BattleSim.Rockets.cs), one rocket at a time with launcher.reload between. Never from
    /// inside a bunker or a truck (he can't be driven there). One thread (StepSteer).</summary>
    private bool RocketAlong(int i, float yaw, float pitch)
    {
        ref var b = ref _b[i]; if (b.Role != Role.Launcher || b.Mounds <= 0 || b.Wait > 0 || b.Within >= 0 || b.Riding || !b.Able) return false; var w = _d.Launcher; var keys = i == _steerI ? _steerHeld : SteerKeys.None;
        var ground = _g.Walk(b.X, b.Z); var eye = b.InTrench ? ground + InTrenchAt(keys, TrenchEye, 0.3f, 0.9f) : ground + ((keys & SteerKeys.Prone) != 0 ? 0.3f : (keys & SteerKeys.Crouch) != 0 ? 0.9f : 1.35f);
        // His sight is a range-finder: the tube is raised for whatever the sight line meets first (the ground, a wall, a body; his reach at most), so the rocket comes down where he looks.
        var sight = RocketPath.Along(yaw, pitch); var far = _g.Strike(b.X, eye, b.Z, sight, w.Most); var met = far; if (Meets(i, b.X, eye, b.Z, sight, far, ref met, -1) >= 0) far = met; pitch += RocketPath.Raise(Motor, far);
        var spread = HandSpread(i, w); yaw += Bell(ref b.Dice) * spread; pitch += Bell(ref b.Dice) * spread * 0.6f; var dir = RocketPath.Along(yaw, pitch);
        b.Mounds--; b.Wait = _steerReloadOf = w.Reload; b.Act = Act.Fire; b.ActTime = 0; b.Cool = 0.5f; b.AimPitch = pitch; b.Up = b.InTrench;
        ref var f = ref _steerFx.Add(FxKind.Rocket, i, -1); f.X = b.X + dir.X * 0.6f; f.Z = b.Z + dir.Z * 0.6f; f.Y = eye + dir.Y * 0.6f; f.DX = dir.X; f.DY = dir.Y; f.DZ = dir.Z; f.P = w.Calibre;
        f.V = (ushort)((uint)b.Group < (uint)_squads.Length ? _squads[b.Group].Lookout : MostEyes); f.At = 0.3f; return true;
    }

    /// <summary>A gout of flame along yaw, as far as the flamer reaches or the ground stops it: the AI's own gout (Torch), from his magazine.</summary>
    private bool FlameAlong(int i, float yaw, float pitch)
    {
        ref var b = ref _b[i]; var w = WeaponOf(b); if (b.Rounds <= 0) return false; var eye = _g.Walk(b.X, b.Z) + (b.InTrench ? TrenchEye : 1.05f);
        var dir = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)); var far = MathF.Max(1, _g.Strike(b.X, eye, b.Z, dir, w.Most)); var fl = _d.Flame;
        b.Rounds = Math.Max(0, b.Rounds - Math.Max(1, w.Burst)); b.Cool = MathF.Max(0.2f, w.Pause) * b.Dice.Range(0.85f, 1.2f); b.Act = Act.Fire; b.ActTime = 0;
        ref var f = ref _steerFx.Add(FxKind.Flame, i, -1); f.X = b.X + dir.X * far + Bell(ref b.Dice) * fl.Spread; f.Z = b.Z + dir.Z * far + Bell(ref b.Dice) * fl.Spread; f.P = 1; f.W = 1; f.At = 0.3f; return true;
    }

    /// <summary>A grenade thrown along yaw (G while driving): looking up throws further, to its reach at 45 degrees; the same scatter and fuse as the AI's throw.</summary>
    private bool GrenadeAlong(int i, float yaw, float pitch)
    {
        ref var b = ref _b[i]; if (b.Grenades <= 0 || b.Grenade > 0) return false; var g = _d.Grenade; var reach = g.Reach + KitReach(b);
        var lift = Math.Clamp(pitch + 0.35f, 0.05f, MathF.PI / 4); var far = MathF.Max(3, reach * MathF.Sin(2 * lift)); var after = g.Fly * far / MathF.Max(1, g.Reach) + g.Fuse * b.Dice.Range(0.5f, 1); var err = 0.6f + far * 0.05f;
        float x = b.X + MathF.Sin(yaw) * far + Bell(ref b.Dice) * err, z = b.Z + MathF.Cos(yaw) * far + Bell(ref b.Dice) * err; var edge = _g.Half - 2; x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge);
        b.Grenades--; b.Grenade = 1.2f; b.Up = b.InTrench; b.Act = Act.Throw; b.ActTime = 0; ref var f = ref _steerFx.Add(FxKind.Throw, i); f.X = x; f.Z = z; f.P = 0.5f + after; f.W = Grenade; return true;
    }

    /// <summary>A tank round: the howitzer tank (its shell at the aim point, when <see cref="GunTankWhy"/> allows), or the battle tank, the Ox: a flat round along yaw and pitch from its
    /// muzzle that bursts (Blast) where it meets a body or the ground, and is heard (Cannon). The hands aim, so it fires even with one of ours in the way (BattleSim.War.Tank.cs).</summary>
    private bool CannonAlong(int i, float yaw, float pitch)
    {
        if (_w is null || i < FirstTruck || i >= FirstTruck + TruckSlots) return false; ref var r = ref _w.Rides[i - FirstTruck];
        if (r.GunTank) return GunTankWhy(i, r.AimX, r.AimZ).Length == 0 && FireGunTank(i, ref r, r.AimX, r.AimZ);
        if (r.BattleTank) return OxWhy(i).Length == 0 && FireOx(i, ref r, yaw, pitch, false);
        return false;
    }

    /// <summary>Build 5 (fp W1): crouch pressed while sprinting (Sprint held, or he was running last tick) starts a slide the way he is going, if he is on his feet in the open and not sliding already.</summary>
    private void StartSlide(ref Body b, SteerKeys keys)
    {
        if ((keys & SteerKeys.Sprint) == 0 && b.Act != Act.Run || b.InTrench || b.Climb > 0 || _steerSlide > 0 || _steer.Move.Y <= 0) return;
        var move = _steer.Move; if (move.LengthSquared() > 1) move = Vector2.Normalize(move); float s = MathF.Sin(_steer.Yaw), c = MathF.Cos(_steer.Yaw);
        float x = s * move.Y - c * move.X, z = c * move.Y + s * move.X, l = MathF.Sqrt(x * x + z * z); if (l < 0.01f) return;
        _steerSlideX = x / l; _steerSlideZ = z / l; _steerSlide = MathF.Max(0.05f, HeldNumbers.Slide);
    }

    /// <summary>Build 5 (fp W1): a shot kicks the aim up by held.kickPitch and aside by up to held.kickYaw (degrees; a rocket kicks <paramref name="times"/> as hard). Never past 20 degrees.</summary>
    private void Kick(ref Body b, float times)
    {
        var h = HeldNumbers; const float Most = 0.35f, Deg = MathF.PI / 180;
        _steerKickPitch = Math.Clamp(_steerKickPitch + h.KickPitch * Deg * times, -Most, Most); _steerKickYaw = Math.Clamp(_steerKickYaw + (b.Dice.Unit() * 2 - 1) * h.KickYaw * Deg * times, -Most, Most);
        if (!float.IsFinite(_steerKickPitch) || !float.IsFinite(_steerKickYaw)) _steerKickPitch = _steerKickYaw = 0;
    }

    /// <summary>Build 5 (fp W1): once a tick the kick comes back towards where the hands aim, held.recover degrees a second.</summary>
    private void Recover()
    {
        var back = MathF.Max(0, HeldNumbers.Recover) * MathF.PI / 180 * Dt; var l = MathF.Sqrt(_steerKickPitch * _steerKickPitch + _steerKickYaw * _steerKickYaw);
        if (!float.IsFinite(l) || l <= back) { _steerKickPitch = _steerKickYaw = 0; return; }
        var k = (l - back) / l; _steerKickPitch *= k; _steerKickYaw *= k;
    }
}
