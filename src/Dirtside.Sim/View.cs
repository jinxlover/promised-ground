using System.Numerics;

namespace Dirtside.Sim;

// The one border between the rules (Dirtside.Sim) and the picture (Dirtside). The picture reads these and never writes them.
// Coordinates: metres, X east, Y up, Z south, origin at the map's middle. Positions are double so a 32 km map stays exact;
// the renderer subtracts the camera's origin before it makes floats.

public enum Side : byte { Nobody = 0, Humans = 1, Bugs = 2 }

/// <summary>What a body is doing, as the picture needs it. The clip for (kind, act) is the renderer's business.</summary>
public enum Act : byte
{
    Idle, Walk, Run, Crawl, TakeCover, Aim, Fire, Reload, Throw, Strike, Work, Lift, Carry, Feed, Fly, Emerge, Flinch, Wounded, Dead, Ride,
    /// <summary>Digging a trench or bank with a shovel in his hands (Build 4: workers, riflemen beside their engineer, Engineers).</summary>
    Dig,

    // ---- v0.1.2 (C0). Appended; each track named fills its own (the clips come from the humans track, W5). Until then the rules never set them.
    /// <summary>economy, crates: a load set down on the ground; a crate team lifting, carrying and lowering a crate; a team carrying anything heavy as one (a gun, a crate).</summary>
    SetDown, CrateLift, CrateCarry, CrateLower, TeamCarry,
    /// <summary>drive: climbing into a vehicle.</summary>
    Board,
    /// <summary>rooms: stacked at a door; going through it into a room; aiming out of a window; up or down a ramp between floors.</summary>
    Stack, EnterRoom, WindowAim, Ramp,
    /// <summary>sergeant: handing a thing to a mate (or taking one).</summary>
    Hand,
    /// <summary>artillery: crew dragging a gun.</summary>
    Drag,
    /// <summary>rooms: a small bug climbing a wall; bugs: the Tunnel bug burrowing; kills: the Tunnel bug's charge.</summary>
    Climb, Burrow, Charge,
    /// <summary>sergeant W5: kneeling at a dead man or a pile, taking his things (or laying them down).</summary>
    Loot,
    /// <summary>v0.1.6 (crews): a gun's crew at work, rifles slung. Lay: the layer at the sight and the hand wheels; Load: ramming a shell home (a mortar's loader holds the bomb at
    /// the muzzle); Ears: ducking from the blast; Pull: the layer's pull on the lanyard; Swab: the loader opening and swabbing the breech; Spot: the commander pointing out the target;
    /// AtPost: standing at his post, waiting.</summary>
    Lay, Load, Ears, Pull, Swab, Spot, AtPost,
    // ---- v0.3.1 (contract; v031-melee, plan 07 D.1). Appended. Chains for kinds with no clip: Brace > Idle; Skid > Run > Idle; Stumble > Flinch > Idle; Ready > Strike > Idle.
    /// <summary>A big bug braced for a charge (head down, feet dug in); skidding round after the run; stumbling, stopped hard; a small bug's weapon cocked before the blow.</summary>
    Brace, Skid, Stumble, Ready,
    // ---- v0.3.2 (contract, E:/Dirtside-data/v032-prep/contract.md). Appended; the rules never set them until the track named fills its part. Chains for kinds with no clip:
    // Flare > Throw > Idle; Summon > Idle.
    /// <summary>v032-field (G16): a man raising a signal tube and firing a flare up over the bugs. v032-bugs (G05): a Psybug summoning its colony: reared up, comb fanned,
    /// feelers raised and quivering.</summary>
    Flare, Summon,
    // ---- v0.3.3 (contract, E:/Dirtside-data/v033-prep/contract.md). Appended; the rules never set them until the track named fills its part. Chains for kinds with no clip:
    // Haul > Drag > Idle; Land > Fly > Idle; Fall > Flinch > Idle.
    /// <summary>v033-pit (H06): a man of ours at the rim of a Lych's pit hauling a caught mate out. v033-bomber (H08): a Mourner touching down from a glide, legs thrown forward;
    /// a Mourner falling out of the sky with a wing shot off.</summary>
    Haul, Land, Fall,
    // ---- v0.3.9 (contract two, docs/reports/v039-contract2.md). Appended; the rules never set them until the track named fills its part. Chains for kinds with no clip: CrowdKind.cs.
    /// <summary>v039-medics (N5): a man bandaging himself; a medic kneeling over a man, treating him; pressing on his chest.</summary>
    Bandage, Tend, Compress,
    /// <summary>v039-medics (N5): a medic walking backwards, both hands on a man's collar, and the man he drags; the front and the back bearer of a stretcher, and the man lying on it;
    /// a man down who raises an arm for a medic.</summary>
    DragMan, Dragged, BearFront, BearBack, OnStretcher, CallMedic,
    /// <summary>v039-motions (N6): down into a trench; over a low wall.</summary>
    DropIn, Vault,
    /// <summary>v039-signs (N7): a sergeant's hand signal; looking over his weapon; an idle fidget; up over low cover to look or fire; firing over the top blind; leaning out at a
    /// corner, to his left or right.</summary>
    Signal, CheckWeapon, Fidget, PopUp, BlindFire, LeanLeft, LeanRight,
    // ---- v0.3.10 (v0310-clips, docs/reports/v0310-clips.md). Appended; the rules never set them until the track named fills its part. Chains for kinds with no clip: CrowdKind.cs.
    /// <summary>craft: flying it; a gunner in his seat; a man standing bent at a door gun, watching and firing; the same down on one knee at a low one.</summary>
    Pilot, GunSeat, DoorGun, DoorGunFire, DoorGunLow, DoorGunLowFire,
    /// <summary>hangar: one of two men hanging a bomb under a wing; pushing a trolley; turning the winch's crank. strip: spiking a plank down.</summary>
    HangBomb, PushTrolley, TurnWinch, PinPlank,
    /// <summary>lift: out of the door onto the rope; down it; off it onto the ground.</summary>
    RopeOut, RopeSlide, RopeLand,
    /// <summary>lift, medics' lifter: standing with a stretcher; a man at each end, facing over it, putting it on the low or the high rack and taking it off; the man on it while it is moved.</summary>
    BearWait, StretcherOnLow, StretcherOnHigh, StretcherOffLow, StretcherOffHigh, StretcherHeld,
}

/// <summary>v0.1.2 (C0): what a body is doing, for the hover's job label (rts-ui W4 draws it; data/interface.json "jobs" holds the words). Every track sets
/// <see cref="BodyView.Job"/> in its own code paths; <see cref="BodyView.JobOf"/> names the good or building kind it is about (0 none).</summary>
public enum BodyJob : byte
{
    None, Idle, Walking, Running, Fighting, Crew, Carrying, Digging, Building, Mending, FetchingCrate, CarryingCrate, Runner, Rescuing, Treating, Entrenching, Boarding, Riding, Driving,
    Towing, Dragging, Clearing, HoldingWindow, CoveringLeft, CoveringRight, WatchingRear, Reloading, PullingBack, FellBack, TakingFromDead, GoingHome, Waiting, Stuck,
    // ---- v0.3.1, v031-melee (plan 07 B.3), appended: walking to a crate, depot or the ship for a new weapon after a Biter snapped his.
    ReArming,
    // ---- v0.3.2 (contract), appended. v032-field (G10): a Biter digging out one of our land mines and carrying it home in its jaws (data/interface.json jobs "salvaging").
    Salvaging,
    // ---- v0.3.3 (contract), appended. v033-bomber (H08): a Mourner on a raid with a stone in its cradle (data/interface.json jobs "bombing").
    Bombing,
    // ---- v0.3.9 (contract two), appended (data/interface.json jobs, by the name with a small first letter). v039-medics: the first four; v039-temper: going round a flank.
    Bandaging, CarryingStretcher, CrawlingToCover, CallingMedic, Flanking,
    // ---- v0.3.10, appended. v0310-strip: levelling, stoning and planking an airstrip, or mending it.
    LayingStrip,
    // v0310-hangar: loading, coaling and winching an aircraft in its hangar.
    LoadingAircraft,
    // v0310-lift: standing in an aircraft's door and going down its rope.
    Roping,
}

/// <summary>v0.3.9 (contract two): what can be seen on a man besides his act. v039-medics sets them all: a leg wound not yet healed; a bandage on; he calls for a medic; a medic drags him
/// (<see cref="BodyView.Helper"/>); two men carry him on a stretcher (Helper in front, Helper2 behind); he raises an arm.</summary>
[Flags]
public enum BodyMarks : ushort { None = 0, Limping = 1, Bandaged = 2, CallsMedic = 4, Dragged = 8, OnStretcher = 16, ArmUp = 32 }

/// <summary>Build 5 (item 2): the pose a man keeps out of cover until his next order. In cover the cover decides. Poses change how well he aims and how hard he is to hit (men track).</summary>
public enum BodyPose : byte { Stand, Crouch, Prone }

/// <summary>What a carried, piled or moved load looks like (an index into the item list of the game data).</summary>
public readonly record struct Cargo(ushort Item, ushort Amount) { public bool Any => Amount > 0; }

/// <summary>One living or dead thing: colonist, soldier, bug, vehicle, engine, wagon. Filled in place each tick.</summary>
public struct BodyView
{
    /// <summary>Never reused in one game. Bodies may move to another place in the list between ticks.</summary>
    public int Id;
    /// <summary>Index into <see cref="ISimView.Kinds"/>.</summary>
    public ushort Kind;
    public Side Side;
    public Act Act;
    public double X, Z;
    /// <summary>Height above the ground surface (0 for walkers; flyers, riders and tunnellers use it).</summary>
    public float Lift;
    /// <summary>Radians, 0 = facing +Z, growing towards +X. <see cref="AimYaw"/>: turret, or the soldier's rifle.</summary>
    public float Yaw, AimYaw;
    public Vector2 Velocity;
    /// <summary>Seconds in this act, so clips start when the act did.</summary>
    public float ActTime;
    /// <summary>0 dead .. 1 whole.</summary>
    public float Health;
    /// <summary>Bit per breakable part gone (limbs and plates, in the order the model names them).</summary>
    public ushort PartsLost;
    /// <summary>Shell material for bugs, paint or job for humans: index into the kind's looks.</summary>
    public byte Look;
    public Cargo Load;
    /// <summary>Body this one rides or is carried by, or -1.</summary>
    public int Carrier;
    /// <summary>What he is inside: the place Id of a bunker or hospital, or the body Id of a truck; -1 none.</summary>
    public int Within;
    /// <summary>Where he stands: 0 open, 1 trench, 2 bank or low cover, 3 bunker, 4 truck, 5 at a building, 6 in a room of a building (v0.1.2, rooms W4).</summary>
    public byte Where;
    /// <summary>The building kind number (<see cref="BuildingInfo.Number"/>) he idles at, or -1.</summary>
    public int By;
    /// <summary>Veterancy, 0..3.</summary>
    public byte Level;
    /// <summary>Lying asleep from gas, until a medic or the bugs carry him off.</summary>
    public bool Asleep;
    /// <summary>Slot: his place in his squad or household (0: the sergeant). Role: his job, as numbered in Battle/State.cs (0 rifleman, 1 sergeant, 2 medic, 3 machine gunner, 4 his mate, ...).</summary>
    public byte Slot, Role;
    /// <summary>Radians up (+) or down (-) of the gun or rifle against level; 0 when nobody is aiming by hand (Build 4, direct control).
    /// Build 5, a Plough: its arm, NaN stowed, else BattleSim.PloughArm (the fraction is the scoop's phase, the whole part the reach to the bite; CrowdPieces.cs reads it).</summary>
    public float AimPitch;
    /// <summary>Build 5 (C0; men W2 fills it): the pose he keeps out of cover (<see cref="BodyPose"/>). Stand until the men track picks one.</summary>
    public BodyPose Pose;
    /// <summary>Build 5 (C0): broken, running in panic: no selection circle under him, and he can't be selected, split off or ordered until he steadies.</summary>
    public bool Broken;
    /// <summary>Build 5 (the Sower; sower W3): on a Sower's truck (<see cref="Look"/> 1), the rockets in its rack and how far its legs are down (0 up .. 255 down, as they move).
    /// The rack's turn and elevation are <see cref="AimYaw"/> and <see cref="AimPitch"/>.
    /// v0.3.10, a Rocket bug (Role.Snuffer): Rockets is its missiles: the low three bits how many it has, the other five how far the next has grown (0: none is growing, else 1 to 31).
    /// Legs is the stem that fires (0 to 3), or, dead, 1 when it died with its stems up. 0 on every other body.</summary>
    public byte Rockets, Legs;

    // ---- v0.1.2 (C0). Defaults change nothing; the track named fills each.
    /// <summary>Every track (rts-ui W4 draws it): what he is doing, for the hover label (<see cref="BodyJob"/>, as a byte), and the good or building kind it is about (0 none).</summary>
    public byte Job; public ushort JobOf;
    /// <summary>kills W3: the kill move or knock he is in, its number + 1 (0 none); and the body that does it to him (-1 none).</summary>
    public byte Move; public int Killer;
    /// <summary>drive W3: a vehicle's front-wheel angle, or the difference of its tracks (radians or -1..1); and how much it slips (0..1).</summary>
    public float Steer, Slip;
    /// <summary>humans W5: he is his squad's officer (drawn in the officer's own body); and how full his weapon's cartridge is (0..255 of its magazine; the laser's window dims with it).
    /// v0.3.1 (v031-medbug): on a Medbug, how full its sac of salve is (0..255; its crop glows by it). <see cref="Carrier"/> may also be the bug a Medbug climbs onto or clings to.</summary>
    public bool Officer; public byte Charge;

    // ---- v0.3.1 (contract). Defaults change nothing; the track named fills each.
    /// <summary>v031-regroup (plan 02 step 0): the body's first Id, the same after it moves to another place (and so another Id). The picture hashes size, mud, torn pieces and the dead
    /// pose by Born, never by Id, so a moved body keeps its look. Always filled (Id when it never moved).</summary>
    public int Born;
    /// <summary>v031-melee (plan 07 A.8): a vehicle rolled about its wheels' edge, radians (+ over to its right); a right angle lies on its side, a half turn on its roof. 0 standing.</summary>
    public float Tip;
    /// <summary>v031-medbug (plan 06 round 2): the part a Medbug grows back (its PartsLost bit + 1, 0 none; the bit stays set until it has grown) and how far, 0..255: the picture scales it in.</summary>
    public byte GrowPart, Grow;

    // ---- v0.3.9 (contract two). Defaults change nothing; the track named fills each.
    /// <summary>v039-medics: what is seen on him (<see cref="BodyMarks"/>). Helper, Helper2: the bodies that drag or carry him, -1 none; they mean something only while Marks says Dragged or
    /// OnStretcher.</summary>
    public BodyMarks Marks; public int Helper, Helper2;
    /// <summary>v0.3.9 (v039-medics): a man who is down, whatever he does there (lying, crawling, calling, bandaging himself, dragged or carried).</summary>
    public readonly bool Downed => Act is Act.Wounded or Act.CallMedic or Act.Dragged or Act.OnStretcher || (Marks & (BodyMarks.CallsMedic | BodyMarks.Dragged | BodyMarks.OnStretcher)) != 0;
    /// <summary>v039-temper: the rank he has earned, 0 none (his veterancy is <see cref="Level"/>).</summary>
    public byte Rank;
}

/// <summary>A building, chamber, belt piece, track piece, trench piece, pile: things that stand still.</summary>
public struct PlaceView
{
    public int Id;
    public ushort Kind;
    public Side Side;
    public double X, Z;
    public float Yaw;
    /// <summary>0 planned .. 1 finished. Below 1 the picture shows it being built or grown.</summary>
    public float Built;
    public float Health;
    /// <summary>0 stopped .. 1 flat out. Drives smoke, wheels, glow, pulsing.</summary>
    public float Busy;
    /// <summary>How full it is, 0..1, and of what: piles, tanks, belts, cisterns show it.</summary>
    public float Full;
    public Cargo Holds;
    /// <summary>Changes whenever anything but Busy/Full changes, so the picture can keep what it built.</summary>
    public int Version;
    /// <summary>Men or sleepers inside (bunkers, hospitals).</summary>
    public byte Inside;
    /// <summary>Build 5 (C0; buildings-wire W4 fills it): a ruin fades over war.json ruins.fade seconds: 0 just fallen .. 1 gone. 0 for anything standing.</summary>
    public float RuinAge;
    /// <summary>Build 5 (C0; ghosts W3 fills it): an ordered ghost not yet paid, waiting for goods (Factorio's blueprint), and the first good it is short of (<see cref="Good.None"/>: not short).</summary>
    public bool Waiting; public Good Short;
    /// <summary>v0.1.1 (owed-rules): how a bug hole was closed, for its picture (the shovelled-shut model or the blown-in ruin). <see cref="HoleClosed.Open"/> while it stands, and for anything not a hole.</summary>
    public HoleClosed Closed;
    /// <summary>v0.3.4 (contract; v034-walls, B02): a gate's leaves, 0 shut .. 1 open (the picture swings them 100 degrees). 0 for anything else.</summary>
    public float Open;
    /// <summary>v0.3.5 (contract; v035-siege, C13): a ruin of ours that fell burning (drawn charred). False for anything standing and for the bugs' works.</summary>
    public bool Charred;
}

/// <summary>v0.1.1 (owed-rules): how a bug hole was closed. BlownIn: explosives brought it down; Filled: our Engineers shovelled it shut.</summary>
public enum HoleClosed : byte { Open, BlownIn, Filled }

public enum HappeningKind : byte
{
    /// <summary>A weapon went off at From towards To. Size = calibre in mm. What = the weapon (W in the rules' Fx); W = 2: a rocket left the
    /// tube, its path is <c>Battle/RocketPath</c> (Build 4).</summary>
    Shot,
    /// <summary>Something burst at To. What = munition index. Size = kg of explosive. Other = the body it struck, -1 none.</summary>
    Blast,
    /// <summary>Body was hit at To, from direction From. Size = damage share 0..1. What = part index, 255 none.</summary>
    Hit,
    /// <summary>Body lost part What at To, thrown along From.</summary>
    PartOff,
    /// <summary>Body died at To. From = direction and strength of what killed it. Size: 0 fell whole, 1 torn to pieces. What (v0.1.2, C0): the cause, 0 other, 1 a laser bolt.</summary>
    Death,
    /// <summary>The ground changed (crater, trench dug or filled, mound). Size = radius. What = GroundShape.</summary>
    Ground,
    Built, Wrecked, Fire, Smoke, Spray, Horn, Research, Loaded, Unloaded, Moulted, Call, // v0.1.2 (C0): Alarm gone (no alarms at all)
    /// <summary>A cloud of gas at To. Size = its radius.</summary>
    Gas,
    /// <summary>Build 4: a body thrown by a blast lands at To (it left from where it lay). Size = how hard, 0..1.</summary>
    Thrown,
    // v0.1.2 (C0): Thump went with the sonic fence
    /// <summary>Build 4: the ground heaves where bugs are about to break out of a tunnel at To. Size = the hole's radius.</summary>
    Heave,
    /// <summary>Build 4: a tank round left the gun at To along From (the battle tank or the howitzer tank). Size = calibre in mm.</summary>
    Cannon,
    /// <summary>Build 5 (the plough track): a Plough's arm. Body = the Plough. What 0: a scoop begins (the work goes on); 1: the bite at To (Other 1: on the surface, dust only; From the
    /// way the arm reaches; Size the dust's radius); 2: the dump at To, Lift up (Other 0: earth falls on the heap there, 1: dust only; Size the heap's radius).</summary>
    Plough,
    // ---- v0.1.2 (C0). Each sent by the track named; until then never.
    /// <summary>lasers W2: a laser bolt. What (low byte) = the weapon: 0 laser rifle, 1 laser machine gun, 12 marksman's laser, 13 laser short gun, 14 laser pistol (its colour by weapon is
    /// planet.json look.bolts; the rules never use it). In flight (What below 0x100): Body = the shooter, Other = the last body it strikes (-1 none), X, Z, Lift = where it leaves
    /// (Lift above the ground there, as a Shot's), From = the way it flies times the metres to the ground, Size = the metres to where it ends; it flies weapons.json bolt.speed from At.
    /// Landed (What has 0x100, BattleSim.BoltLanded): it struck Body at X, Z (Lift above its feet) from the shooter Other (-1: gone), From = the way it flew: the burn.</summary>
    Bolt,
    /// <summary>rooms W4: a wall breached at To by explosives (Size: the hole's radius); a building or Warren secured at To (Other: the squad).</summary>
    Breach, Secured,
    /// <summary>bugs W1: the Tunnel bug went under at To (What 0) or came up there (What 1).</summary>
    Burrowed,
    // ---- v0.3.1 (contract). Sent by the track named; until then never.
    /// <summary>v031-medbug (plan 06 A.3): a Medbug (Body) spits salve on Other at To (Lift: the height above the ground); Size = the health given. Other -1, Size the sac: a wild Medbug
    /// empties its sac on the ground.</summary>
    Salve,
    // ---- v0.3.2 (contract). Sent by the track named; until then never.
    /// <summary>v032-orbit (G01): orange marker smoke stands at To for What seconds, Size metres across: a call from orbit is coming there. Body and Other -1 (never hidden by fog).</summary>
    Marker,
    /// <summary>v032-orbit (G01): a dropped crate lands at To (Size: its width): a dust ring, no flash. Body and Other -1.</summary>
    Dropped,
}

/// <summary>What happened to the ground, in <see cref="Happening.What"/>. <see cref="Earth.Apply"/> does it. A game that keeps an
/// <see cref="Earth"/> calls that itself and shows it through <see cref="IEarthed"/>, so rules and picture stand on the same ground.</summary>
public enum GroundShape : byte
{
    /// <summary>Size = radius of the bowl.</summary>
    Crater,
    /// <summary>A straight piece from (X, Z) to (X + From.X, Z + From.Z). Pieces that touch become one trench.</summary>
    Trench,
    /// <summary>Size = radius levelled. v0.3.3 (contract; v033-hill): From.Y above 0: laid back as untouched ground (a Hill bug's blade or trail; the ground op's Flags bit 0),
    /// From.X, From.Z its way.</summary>
    Fill,
    /// <summary>Size = radius, From.Y = height (0: half the radius).</summary>
    Mound,
    /// <summary>Size = radius burnt.</summary>
    Scorch,
    /// <summary>One wheel or track from (X, Z) to (X + From.X, Z + From.Z). Size = half its width.</summary>
    Rut,
    /// <summary>Size = radius trodden bare by long use, From.Y = how much (0..1). No height.</summary>
    Wear,
}

/// <summary>Something that happened in one tick: what effects and sound are made from.</summary>
public readonly record struct Happening(HappeningKind Kind, float At, int Body, int Other, ushort What, double X, double Z, float Lift,
    Vector3 From, float Size)
{
    /// <summary>Other of a Smoke or Gas (v0310-cover): an aircraft's fans blew that cloud away. Nothing new has burst.</summary>
    public const int BlownAway = -2;
    /// <summary>Other of a Fire (v0.3.10): the fire on the ground there was put out (a Rocket bug's missile came down). It dies down in What seconds. Nothing new burns.</summary>
    public const int PutOut = -3;
}

/// <summary>What a kind of body or place is called and how big it is; models and clips are found by <see cref="Name"/>.</summary>
public sealed record KindInfo(string Name, Side Side, bool IsPlace, float Radius, float Height, IReadOnlyList<string> Looks, IReadOnlyList<string> Parts)
{
    /// <summary>Places only: half the width (across its facing) and half the depth (along it) of its box. 0: as wide as <see cref="Radius"/> says.</summary>
    public float HalfWide { get; init; }
    public float HalfDeep { get; init; }
}

/// <summary>The state after a tick. Spans are valid until the next call to Step.</summary>
public interface ISimView
{
    const int TicksPerSecond = 20;
    long Tick { get; }
    IReadOnlyList<KindInfo> Kinds { get; }
    IReadOnlyList<string> Items { get; }
    ReadOnlySpan<BodyView> Bodies { get; }
    ReadOnlySpan<PlaceView> Places { get; }
    /// <summary>Everything that happened during this tick, in order.</summary>
    ReadOnlySpan<Happening> Happenings { get; }
    /// <summary>Ground height in metres, with every crater and trench so far.</summary>
    float Ground(double x, double z);
    /// <summary>Half the width of the square map, in metres.</summary>
    double HalfSize { get; }
    ulong Seed { get; }
    /// <summary>v0.1.1 (A6.5): the red dots our Listening Posts hear now (<see cref="HeardDot"/>), for the small map. Default: none (opening W1 fills it, War/BattleSim.War.Listen.cs).</summary>
    int CopyHeard(Span<HeardDot> into) => 0;
    /// <summary>v0.1.6 (shells): the artillery rounds in the air now (<see cref="RoundView"/>), oldest first; returns how many. Default: none.</summary>
    int CopyRounds(Span<RoundView> into) => 0;
    /// <summary>v0.3.1 (contract; v031-regroup fills it): the bodies that moved to another place in the list during the last step (their Id changed from Was to Now), oldest first;
    /// returns how many. The picture moves its per-body state (clip time, slot, gore) from Was to Now before drawing. Default: none.</summary>
    int CopyMoved(Span<Moved> into) => 0;
}

/// <summary>v0.3.1 (contract): one body that moved to another place in the list in the last step: its old Id and its new one (<see cref="ISimView.CopyMoved"/>).</summary>
public readonly record struct Moved(int Was, int Now);

/// <summary>v0.1.6 (shells): what an artillery round in the air is, for its model: our howitzer's shell and the mortar's bomb (each also as smoke), and the Glue bug's grown pod
/// (smoke, gas, crude for a blast, resin thrown at a spotlight). None: not a round anyone sees in flight (a hand grenade, a bug bursting, a cheat).
/// v0.3.2 (contract; v032-orbit, G01), appended after the bugs' pods (Pod..PodResin are the bugs' and only those): OrbitShell, the ship's shell from orbit; FlightBomb, a bombing craft's
/// bomb; Marker, the orange marker canister; DropCrate and KitCrate, an ammunition drop and a weapon drop falling.</summary>
public enum RoundKind : byte { None, Shell, ShellSmoke, Bomb, BombSmoke, Pod, PodGas, PodCrude, PodResin, OrbitShell, FlightBomb, Marker, DropCrate, KitCrate, /* v0.3.3 (contract; v033-bomber): a Mourner's stone falling */ Stone, /* v0.3.4 (contract; v034-sky): a 30 mm sky round (a Sky gun's, a Thatch's): a tracer streak only, no model */ Sky, /* v0.3.5 (contract; v035-orders, C12): the Plug's bore charge falling from orbit */ Plug, /* v0.3.10 (contract): what our aircraft fire and drop (v0310-strike; a Sparrow's plain bombs are FlightBomb, its rockets the Sower's), a Rocket bug's dart (the bugs', as the pods and the stone are) and an aircraft's hot clinker (v0310-rocket-bug) */ CraftCannon, SmallBomb, FireCan, SmokeCan, BigBomb, Dart, Clinker }

/// <summary>v0.1.6 (shells): one artillery round in the air (<see cref="ISimView.CopyRounds"/>). It left the muzzle at From (Y: metres above sea level, as the ground) at Left
/// (seconds of battle: a happening's moment, tick - 1 plus its At, over 20) and bursts at To at Lands, the moment and place of its Blast, puff or splash. Between, it flies
/// <see cref="RoundPath"/>: a plain fall under the planet's gravity, the rules' own flight. Serial: never reused in one game. Side: whose it is (the bugs' only where watched).</summary>
public readonly record struct RoundView(int Serial, RoundKind Kind, Side Side, double FromX, float FromY, double FromZ, double ToX, float ToY, double ToZ, float Left, float Lands);

/// <summary>A game that can be stepped: the real one, and small stand-ins that the picture is built against.</summary>
public interface ISim : ISimView
{
    void Step();
}
