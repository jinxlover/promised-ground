using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Battle;

/// <summary>What somebody chose. Written to the log as a word.</summary>
public enum Choice : ushort
{
    Nothing, Fire, Reload, TakeCover, GetUp, Grenade, Rocket, Bayonet, Run, Rally, Help, Drag, Treat, FetchAmmunition, HandOut, TakeLead, Hold, FallBack, Bound, CoverBound, Reinforce, CounterAttack, TakePost, OpenFire,
    Reserve, Withdraw, Range, FireForEffect, Shift, CheckFire, Scout, Observe, Report, Propose, Agree, Mass, MoveMass, Probe, Attack, Flank, Exploit, PullBack, Regroup, Leave, RaiseBank, GoBehind, Drop, Rush, DropIn, ClimbOut,
    OpenDoors, SprayAt, Hesitate, CarryDead, BringHome,
    /// <summary>v0.3.2 (contract): a flare fired over bugs heard in the dark (v032-field, G16); a Biter took one of our mines home (v032-field, G10).</summary>
    Flare, Salvage,
}

/// <summary>Why they chose it.</summary>
public enum Why : ushort
{
    None, Nearest, Leader, Dangerous, OpenSide, InMyArc, Empty, Quiet, Pinned, Afraid, Calm, Crowd, BehindCover, TooClose, MateDown, Bleeding, OutOfReach, LowAmmunition, LeaderDown, Ordered, Crowded, Losses, LineBent, LineBroken, LineThin, FriendsMoving,
    MyTurn, TargetNear, NewTarget, OnTarget, FriendsTooNear, OutOfSight, KnowTooLittle, FoundGuns, FoundGap, ScoutsLost, WeakPlace, OthersAgree, Ready, OthersGo, Waited, Shelled, CostTooMuch, Breach, UnderFire, NearEnough, InTheOpen,
    ShieldAhead, Unseen, BeadleDead, OwnDead, TheirDead, NobodyHere, BattleOver, ManyDown, Reached, HeardThem,
    // v0.3.9 (v039-think): why a squad or a nest does what it does now (Squad.Because, Household.Because) and why somebody stands idle. Appended; the words are in DevThink.cs.
    CommanderOrdered, PlanOrdered, SpotLost, CalmAgain, BugsNear, DefenceEmpty, Routed, Healing, NoSergeant, NoOrders, Waiting, HoldingFire, NoWork, NeedsHelp,
    NothingToDo, Asleep, InAttack, HomeThreatened, Founding, Watching, Looking, TooFewLeft, OnPatrol, Summoned, Stung, LinkCut, GoneWild, /* v0.3.10 (v0310-minds) */ ForPlanks,
}

/// <summary>One choice: who (a body's id, or a group's number when Group is true), what, why, and where it was aimed.</summary>
public readonly record struct Decision(int Tick, int Who, bool Group, Side Side, Choice What, Why Why, float X, float Z, int Other);

internal enum Role : byte { Rifleman, Leader, Medic, Gunner, Assistant, Launcher, Crew, Swarm, Shield, Bier, Beadle, Censer, Porter,
    /// <summary>A squad's own engineer, or one of an Engineer team: a rifleman who can build.</summary>
    Engineer,
    /// <summary>Who doesn't fight: a worker, and a truck with its driver. BattleSim.War.Hands.cs moves them.</summary>
    Hand, Driver,
    /// <summary>The Flame bug: burns what is in trenches and bunkers.</summary>
    Taper,
    /// <summary>Kit (plan K): a soldier with a flamer, a short gun, a marksman's rifle.</summary>
    Flamer, Shortgun, Marksman,
    /// <summary>v0.1.1 (A6.7, opening W1): the Builder bug (code name Mason): bug works raised in the war grow only while builders work at them.</summary>
    Mason,
    /// <summary>v0.1.2 (defences W3, B10 6, q34): the Biter, the wire-cutter: it bites through barbed wire (its Work act plays the 'cut' clip).</summary>
    Biter,
    /// <summary>v0.3.1 (contract; v031-medbug fills it): the Medbug (the bugs' Chrism, kind bug_chrism): rides a hurt bug of its household and spits salve. Never fights.</summary>
    Chrism,
    /// <summary>v0.3.3 (contract, E:/Dirtside-data/v033-prep/contract.md; each filled by the track named): v033-pit the Lych (our men's Pit bug, kind bug_lych): lies under worn ground
    /// and takes one man or a vehicle's tracks; v033-hill the Verger (our men's Hill bug, kind bug_verger): fills our trench lines; v033-bomber the Mourner (our men's Bomber bug,
    /// kind bug_mourner): flies, drops a stone, carries the dead home in pairs. None of them fights as a fighter of its household.</summary>
    Lych, Verger, Mourner,
    /// <summary>v0.3.10 (contract; v0310-rocket-bug fills it): the Snuffer (our men's Rocket bug, kind bug_snuffer): feels aircraft and fires darts that follow their heat.</summary>
    Snuffer }
internal enum Duty : byte { Hold, Go, Fast, Help, Fetch, Rest, Scout, Mass, Probe, Attack, Back, Carry, Leave, Build, /* v0.3.5 (contract; v035-bugs, C16): a Mason healing a crater (Task.Other: the crater's slot in WarState) */ Heal }

/// <summary>What the group asks of one member. Written only by the group, read by the body.</summary>
/// <remarks>Way: 1 + the number of the war's way map that leads to X, Z; 0: none, straight there.</remarks>
internal struct Task { public Duty Duty; public float X, Z; public int Node, Other, Way; public Why Why; }

internal struct Body
{
    public int Id, Group, Slot, Target, Carrier, Carries; public byte Kind, Shell; public Role Role; public Side Side; public Act Act; public bool InTrench, Up, Down, Stable, Gone, Riding, Broken, Rushed, Claimed;
    /// <summary>v0.3.9 (contract; v039-chain): he leads as a stand-in. Copied with him when he changes squad.</summary>
    public bool Acting;
    // ---- v0.3.9 (contract two). Each owned by the track named; saved; until it fills them they change nothing.
    /// <summary>v039-medics: what is seen on him (copied to BodyView), and who drags or carries him (Helper in front, Helper2 behind): their places in the list + 1, 0 nobody.</summary>
    public BodyMarks Marks; public int Helper, Helper2;
    /// <summary>v039-temper: the rank he has earned and his temper, 0 none given yet. v039-think: why he made his last choice.</summary>
    public byte Rank, Temper; public Why Because; /* v039-think: what that choice was, and its tick */ public Choice Did; public int DidAt;
    /// <summary>v039-medics. Leg: 0 sound, 1 wounded and not bound, 2 bound and limping until LimpUntil (a tick). Crawl: since he went down 0 not looked for cover yet, 1 crawling to CoverX, CoverZ,
    /// 2 there or none. ActsMedic: he has the kit only while the squad's medic is away in a bed; RoleWas: his job before.</summary>
    public byte Leg, Crawl; public int LimpUntil; public float CoverX, CoverZ; public bool ActsMedic; public Role RoleWas;
    /// <summary>v039-motions: the move over or into something he is in (Act.DropIn, Act.Vault), and its seconds left; 0: none.</summary>
    public Act Hop; public float HopFor;
    /// <summary>v0.3.9 (v039-signs): he leans out at a corner to shoot (0 no, 1 to his left, 2 to his right); he fires over the top without looking.</summary>
    public byte LeanSide; public bool Blind;
    /// <summary>v0.3.9 (v039-temper, War/BattleSim.War.Temper.cs): fights he has lived through; the fight he is in: its ticks in contact, and the last of them.</summary>
    public ushort Fights; public int FightFor, FightAt;
    public int Node; public float X, Z, VX, VZ, Yaw, AimYaw, ActTime, Hp, Full, Pace, Skill, WX, WZ; public ushort PartsLost; public Dice Dice;
    /// <summary>Build 4, thrown by a blast: speed upwards (m/s) and height above the ground (m); 0 when on the ground (the blast-rules track). AimPitch: the gun's or rifle's elevation while driven by hand.</summary>
    public float VY, Air, AimPitch;
    public float Cool, Fire, Press, Nerve, Bleed, Work, Think, Stuck, Side2, Climb, Chip, Hurt, Wait, GoX, GoZ, Grenade; public int Rounds, Mags, Burst, Grenades, Downs, Mounds, LastDeed, OwedMags, OwedGrenades, OwedRockets; public UInt128 Saw, SawGun; public float LastX, LastZ, SinceMoved, Held, Alert, Reload, AimAt, Ahead, Aside, Over, Far; public int FarAt; /* Far, FarAt: how far it had to go ten seconds ago. Over: for so long it climbs over others */ public byte Load, State; public int Threat;
    /// <summary>The way over the open as last worked out: when, for which goal, how long, and where to first.</summary>
    public int WayAt; public float WayGX, WayGZ, WayLong, WayX, WayZ;
    /// <summary>v0.3.10: that way was found by the near finder (Footing.Way), and it gets there. He keeps to it until his goal changes or it no longer gets there (LongWay). Means nothing while WayAt is 0.</summary>
    public bool WayFine;
    /// <summary>How much of the load (Load is what). 0 counts as one.</summary>
    public ushort Many;
    /// <summary>Ticks until it comes out of the burrow again; below 0: gone in for good.</summary>
    public int Under;
    // ---- Build 3. Gassed: gas taken in, 0..; Asleep: lies gassed until carried. Marked: a bug has marked the body to be carried off once the fight is over. Xp: what he has lived through (veterancy), Level: 0..3.
    // Within: the building he is inside (its Number), or when Where is 4 the truck's body index; -1 none. Port: his place in that building (a slit, a nest, a bed), -1. By: the building kind he idles at, -1.
    // Where: 0 open, 1 trench, 2 bank or low cover, 3 bunker, 4 truck, 5 at a building, 6 a room (Within: the building), 7 aboard an aircraft (Within: its Number, WhereIs.Aircraft) (as BodyView.Where). Kit: a bit for each kit kind he carries (bit k: KitInfo.Number k; kit-vet, BattleSim.War.Kit.cs).
    public float Gassed, Xp; public bool Asleep, Marked; [Starts(-1)] public int Within; [Starts(-1)] public int Port; [Starts(-1)] public int By; public byte Where, Level; public ushort Kit;
    // ---- Build 5 (C0). Heavy: when he went down, the wound roll made it heavy (war.json medics.light is the share of light ones): he needs a medic to carry him to the hospital and
    // bleeds out over medics.heavyBleed if nobody comes (men W2 builds the consequences). Pose: the pose he keeps out of cover; PoseAt: the tick of the order it was picked for (men W2).
    public bool Heavy; public BodyPose Pose; public int PoseAt;
    // ---- v0.1.2 (C0). Each owned by the track named; saved; until it fills them they change nothing.
    /// <summary>every track: what he is doing for the hover label (<see cref="BodyJob"/>) and the good or building kind it is about (0 none); copied to BodyView.</summary>
    public BodyJob Job; public ushort JobOf;
    /// <summary>kills W3: the kill move or knock he is in (its number + 1, 0 none), the body doing it (its place in the list + 1, 0 none: a body starts at nought), the tick it
    /// began, and the tick until which he is knocked down.</summary>
    public byte Move; public int Killer, MoveAt, KnockUntil;
    /// <summary>rooms W4: the room he is in (its number + 1, 0 none) and his spot on its floor (metres, in the building's frame).</summary>
    public int Room; public float FloorX, FloorZ;
    /// <summary>sergeant W5: where his kit starts in the war's kit table, + 1 (0: none given yet).</summary>
    public int InvAt;
    // ---- v0.3.1 (contract, E:/Dirtside-data/v031-prep/contract.md). Each owned by the track named; saved; until it fills them they change nothing.
    /// <summary>v031-regroup (plan 02 step 0): the body's first Id, kept when it moves to another place in the list (the picture hashes size, mud and dead pose by it). 0: use Id.</summary>
    public int Born;
    /// <summary>v031-bugmove (plan 03 A.4): the end of the dash after this one, promised to the hit rule (GoX, GoZ is this dash's end).</summary>
    public float NextX, NextZ;
    /// <summary>v031-bugmove (plan 03 B.1): the far danger square where it fell (-1 none), so a carried-home body doubles the memory there.</summary>
    [Starts(-1)] public int DiedAt;
    /// <summary>v031-melee (plan 07 A.4): the tick he was last struck by a charge (each man once per charge: struck only if Charged &lt; the charge's Start).</summary>
    public int Charged;
    /// <summary>v031-melee (plan 07 B.2): seconds left of a small bug's cocked strike (Act.Ready); the blow is sent when it runs out. 0: not cocked.</summary>
    public float Cock;
    /// <summary>v031-medbug (plan 06 A.3): a Medbug's salve left in its sac (health it can still give, 0 .. chrism.sac).</summary>
    public float Sac;
    /// <summary>v031-medbug (plan 06 round 2): the part a Medbug is growing back (its PartsLost bit + 1, 0 none) and how far it has grown (0 .. 1). The picture scales the part in by Grow.</summary>
    public byte GrowPart; public float Grow;
    // ---- v031-bugmove (plan 03 A.3, appended by the track: the contract had no place for these). Saved.
    /// <summary>v031-bugmove: the stride clock's flags (BattleSim.Stride.cs: on the clock, promised dashes, cover at each dash end, the side of the lean), the beat it last began
    /// (its number's low byte), why it holds where it stands (0 none, see BattleSim.Stride.cs), and the lean of this dash (radians, signed).</summary>
    public byte Stride, Beat, HoldWhy; public float Lean;
    public readonly bool Alive => Act != Act.Dead; public readonly bool Able => Act != Act.Dead && !Down && !Gone;
}

/// <summary>What others may read about a body while everybody moves at once.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Snap { public float X, Z, VX, VZ, Yaw, Foot, Head, Hp; public int Group, Node; public byte Kind; public Side Side; public bool Alive, Down, InTrench, Gone, Riding; public Act Act; public byte State;
    /// <summary>Inside a bunker or a truck: not to be met in the open.</summary>
    public bool Inside;
    /// <summary>v0.3.1 (contract). v031-bugmove (plan 03 A.4): seconds of this dash left, the stop after it, and the velocity promised for the next dash (Meets.Test places a bug by them).
    /// 0 for bodies off the stride clock. Filled in SnapBodies through StrideSnap.</summary>
    public float LegLeft, StopLeft, NextVX, NextVZ;
    /// <summary>v0.3.1 (contract; plan 06 A.3 review 2): the body's kill move (Body.Move), whether it is off the ground (Air or VY), and its charge phase (<see cref="BattleSim.ChargePhase"/>),
    /// so other bodies' ticks never read _b or _killState of another body. Filled in SnapBodies.</summary>
    public byte Move, Phase; public bool Aloft;
    /// <summary>v039-motions: down, unbound, and within medics.weak seconds of bleeding out.</summary>
    public bool Weak; }

/// <summary>A body in the table of neighbours. v0.3.1 (contract; v031-medbug, plan 06 A.10): OnBack: a Medbug clinging to a back: no pushing either way, not counted at a man,
/// not a wall climber, not crushed by vehicles, not in the lane count.
/// v0.3.3 (contract; v033-bomber): Up: a Mourner in the air (<see cref="BattleSim.Flies(int)"/>): no pushing either way, not counted at a man, no bayonet threat, never crushed, no lane.</summary>
internal struct Near { public float X, Z, VX, VZ, R, Mass; public int I; public Side Side; public bool InTrench, Down, Inside, OnBack, Up; }

internal enum FxKind : byte { Shot, Round, Strike, Throw, Burst, Spray, Pick, Put, Heal, Bank, Decide, Home, Box, Deal, Die, Sound,
    /// <summary>A building is hurt: P = its place in the list, Q = damage before armour, Y = what goes through armour.</summary>
    Wall,
    /// <summary>A hand loads or unloads (B = the building's place in the list, W = the goods, P = how much, below 0: takes it), an engineer works (B = the building, P = seconds), a bug of the Hive works.</summary>
    Goods, Labour, Toil,
    /// <summary>A gout of fire from A towards X, Z.</summary>
    Flame,
    /// <summary>Build 4: a rocket left A's tube towards X, Z (Battle/RocketPath; the blast-rules track).</summary>
    Rocket,
    /// <summary>v0.1.2 (lasers W2): a laser bolt leaves A's muzzle at X, Z (Y its height above the ground there) along DX, DY, DZ; B the last body it strikes; P metres to where it ends,
    /// Q metres to the ground; W the weapon (BattleSim.WeaponWhat); V its speed (m/s, 0: it lands at once). Its Round deeds follow it (BattleSim.Bolts.cs).</summary>
    Bolt,
    // ---- v0.3.1 (contract). Appended; the track named sends and carries out each. Until then never sent.
    /// <summary>v031-medbug (plan 06 A.3): Medbug A spits salve on its patient B (P: the health it gives).</summary>
    Salve,
    /// <summary>v031-melee (plan 07 A.3): big bug A braces for a charge along its lane (X, Z: the lane's end): the deed pass throws the men who dive clear.</summary>
    Brace,
    /// <summary>v031-melee (plan 07 A.7): big bug A seizes the lying man B for a maul move.</summary>
    Seize,
    /// <summary>v031-melee (plan 07 A.8): charging big bug A meets vehicle B at closing speed P: the vehicle is shoved and maybe rolled, the ram blow lands, the bug's next phase is set.</summary>
    Ram,
    // ---- v0.3.2 (contract). Appended; the track named sends and carries out each. Until then never sent.
    /// <summary>v032-field (G16): man A fires a flare towards X, Z (At: when). The deed pass launches it (BattleSim.V032.cs FlareDeed).</summary>
    Flare,
    // ---- v0.3.3 (contract). Appended; the track named sends and carries out it. Until then never sent.
    /// <summary>v033-bomber (H08): Mourner A lets its stone go: X, Z where it will land, P the fall's seconds, Y its height above the ground, DX, DZ its velocity
    /// (BattleSim.V033.cs DropDeed).</summary>
    Drop }
internal struct Fx { public FxKind Kind; public int A, B; public float X, Y, Z, DX, DY, DZ, P, Q, At; public ushort W, V; }

/// <summary>What one piece of work wants done once everybody has moved. Carried out in order, so threads make no difference.</summary>
internal sealed class FxList
{
    public readonly Fx[] A = new Fx[768]; public int N; public long Lost;
    public ref Fx Add(FxKind k, int a, int b = -1) { if (N == A.Length) { Lost++; N--; } ref var f = ref A[N++]; f = default; f.Kind = k; f.A = a; f.B = b; return ref f; }
    public void House(int house, Choice what, Why why, float x, float z, int other = -1) { Decide(house, true, what, why, x, z, other); A[N - 1].Q = 1; }
    public void Decide(int who, bool group, Choice what, Why why, float x = 0, float z = 0, int other = -1) { ref var f = ref Add(FxKind.Decide, who, other); f.P = group ? 1 : 0; f.W = (ushort)what; f.V = (ushort)why; f.X = x; f.Z = z; }
}

internal enum Order : byte { Hold, Outpost, Reserve, FallBack, Counter, Reinforce, Guns }

internal sealed class Squad
{
    public int I, First, Count, Leader, Able, Fit, Near, Inside, Heard, Crowd, Anchor = -1, Lookout = -1, Fetcher = -1, OldLeader = -1; public Order Order, Before; public float X, Z, Ammo, Arc, RearX, RearZ, Nerve; public int Since, Quiet, Turn, TurnAt, Opened = -1000;
    /// <summary>Under the player's orders. Away: further from every lookout than it can share its eyes, so it looks for itself (Own: which 4 m squares it sees).</summary>
    public bool Player, Away, Quick; public float GoX, GoZ;
    /// <summary>v0.3.10 (contract; v0310-lift): the Number of the aircraft it is in (0: none). Truck stays -1: an aircraft is no vehicle's place.</summary>
    public int InCraft;
    /// <summary>v0.3.10 (v0310-craft): on a truck or in an aircraft (or on the way into one): whatever gives squads on foot something to do leaves it alone.</summary>
    public bool Carried => Truck >= 0 || InCraft != 0;
    /// <summary>Kept free for people put in later. Used: how many of its places are taken.</summary>
    public bool Spare; public int Used;
    public bool[]? Own; public int OwnAt = -1;
    // ---- In a war. Trade: what they are. Way: 1 + the map to where they go. Site: the building they work at, or -1. HoldFire, Shape: as told. Kills: what they have lived through together.
    public Trade Trade; public int Way, Site = -1, Kills, Truck = -1; /* Truck: the one that fetches or carries them, or -1 */ public bool HoldFire; public Formation Shape;
    // ---- hands (BattleSim.War.Steady.cs). Officer: the man who leads them as officer, or -1; OfficerId: his Id, so a man raised later in his place isn't one. Sure: 0 green .. 1 seasoned. Led: an officer is with them or near. FleeX, FleeZ: where broken men run.
    public int Officer = -1, OfficerId; public float Sure, FleeX, FleeZ; public bool Led;
    // ---- build (BattleSim.War.Build.cs). Hand: Engineers under the player's hand (1: sent, free again once they have stood a while; 2: told to hold). Heaped: banks the squad's engineer heaped where it stands
    // (HeapX, HeapZ), HeapWork: his work on the next, in men's ticks. JoinWay: 1 + the way for new men walking to it, or 0. Wall: an enemy building in reach of an attack, by its place, or -1.
    public int Hand, Heaped, JoinWay, Wall = -1, SiteAt = -1; /* SiteAt: the place of Site in the list, checked against its number */ public float HeapWork, HeapX, HeapZ;
    public readonly int[] Seen = new int[64]; public readonly float[] SeenAt = new float[64]; public int SeenN; public readonly float[] PostX, PostZ; public readonly int[] PostNode; public readonly Spot[] Report = new Spot[24], Told = new Spot[24]; public int ReportN, ToldN, ReportAt;
    // ---- hands (BattleSim.Hands.cs), the squad's order queue. Queue: what they do next, QueueN of them, oldest first; QX, QZ, QYaw: the places sent with each (Post), QHas: which men have one.
    // PostYaw: where each man looks once there (NaN: towards what the squad sees). Pend*: places sent this tick for the order that follows (PendAt: that tick).
    // Suspended: hold fire is off while an attack order lasts. Patrols: to and fro between A and B. Follows: the group they go with, or -1. Face: the way they look, NaN: none told.
    public readonly Dirtside.Sim.Order[] Queue = new Dirtside.Sim.Order[BattleSim.QueueMost]; public int QueueN; public readonly float[] QX, QZ, QYaw; public readonly ulong[] QHas = new ulong[BattleSim.QueueMost];
    public readonly float[] PostYaw, PendX, PendZ, PendYaw; public readonly int[] PendAt; public bool Suspended, Patrols; public float PatrolAX, PatrolAZ, PatrolBX, PatrolBZ, Face = float.NaN; public int Follows = -1, FollowAt;
    // ---- Build 3. Band: the head of the band it fights in, or -1. Enter: the building (Number) it was told to go into, or -1 (a truck it boarded names it in Ride.Holds).
    // CoverSeen: the war's CoverVersion when it last looked for cover nearby; IdleSince: the tick since which it has stood idle. Aide: 0 the player's own, 1 Defend, 2 Advance under the AI commander.
    public int Band = -1, Enter = -1, CoverSeen, IdleSince; public byte Aide;
    /// <summary>Told Hold (H) by the player: they stay where they are and never go looking for cover by themselves (the cover track, BattleSim.War.Cover.cs).</summary>
    public bool Holds;
    /// <summary>v0.1.3 (orders, #9): gone by itself to bugs in the base (BattleSim.War.Defend.cs); DefendX, DefendZ: where it stood, to walk back to; DefendQuiet: seconds with no intruder near;
    /// DefendSaid: the tick its last move was logged.</summary>
    public bool Defending; public float DefendX, DefendZ; public int DefendQuiet, DefendSaid = -100000;
    /// <summary>Build 5 (C0). Forced: the order they carry out was a double right-click (<see cref="Dirtside.Sim.Order.Force"/>): no seeking cover, no breaking off, no going to ground until
    /// they arrive (men W2). AnchorX, AnchorZ: a builder team's last Move or Hold spot, round which it takes its own jobs within war.json builders.reach (builders W2); NaN: none yet.
    /// (Squad.Anchor, an older field, is the man the squad's posts hang on; this is not that.)</summary>
    public bool Forced; public float AnchorX = float.NaN, AnchorZ = float.NaN;
    /// <summary>v0.1.1 (owed-rules): an Engineers team's number in this war ("Engineer team 3"), given once when it is raised and saved with the war; 0: not a team.</summary>
    public int Team;
    // ---- v0.1.2 (C0). Each owned by the track named; saved; until it fills them they change nothing.
    /// <summary>entrench W2 (B6 3): the frame of its last formation order, for Entrench. FrameShape: 0 none, else 1 + the <see cref="Formation"/>; FrameX, FrameZ: the middle;
    /// AlongX, AlongZ: the line's way (unit); FrameFace: the way they face (radians); FrameLong: the line's length or the ring's radius (m); FrameFirst: the first place in a band; FrameMen: men laid.</summary>
    public byte FrameShape; public float FrameX, FrameZ, AlongX, AlongZ, FrameFace, FrameLong; public int FrameFirst, FrameMen;
    /// <summary>entrench W2: the stance the squad was set to (0 stand, 1 crouch, 2 prone); a one-click move keeps it, otherwise they stand up and run. Hold fire (<see cref="HoldFire"/>) already
    /// lasts as a field; entrench W2 makes it outlast moves (the owner: Hold fire lasts, Hold is a one-off).</summary>
    public byte Stance;
    /// <summary>sergeant W5: the plan is settled (posts given); by man (slot), the sector he watches (0 front, 1 left, 2 right, 3 rear) and the target he was given (body Id, -1 none). Sized once.</summary>
    public bool PlanSettled; public readonly byte[] PlanSector; public readonly int[] PlanTarget;
    // ---- v0.3.1 (contract; all v031-infantry, plans 01 and 05). Saved unless marked Made.
    /// <summary>05 M-c: the man who leads (his place in the list, -1: whoever is Role.Leader). 05 M-f: where broken men run (worked out once a second while any is broken); RallyClear: it passed
    /// selfCare.backClear. 05 M-m: the tick the covering pair (gunner, leader) stop covering a fall back. 05 H8: the tick the bounding teams last changed over.</summary>
    public int Lead = -1; public float RallyX = float.NaN, RallyZ = float.NaN; public bool RallyClear; public int CoverUntil, TeamsAt;
    /// <summary>05 H5 step 4: Hopeless set this mark on a squad the commander runs; Commander.Decide reads it and sends just that squad a line back.</summary>
    public bool WantsBack;
    /// <summary>v0.3.9 (v039-temper, War/BattleSim.War.Flanks.cs): half the squad is out on its side until FlankUntil (a tick; 0: nobody is): which team, where, and the order they went under
    /// (Since). FlankNext: the tick it may think of it again.</summary>
    public int FlankUntil, FlankNext, FlankSince; public byte FlankTeam; public float FlankX, FlankZ;
    /// <summary>01 2B: the sergeant wants to settle on the one thread (SergeantTick); 01 3.4: it had seen bugs last look. 05 H8 step 9: the move goes toward the enemy (0 not decided, 1 toward,
    /// 2 away). 05 M-q: the followed vehicle's place at the last send. Made again after a load (harmless).</summary>
    [Made("v0.3.1: decided again after a load")] public bool WantsSettle, HadSeen; [Made("v0.3.1: decided again after a load")] public byte Toward;
    [Made("v0.3.1: the escort is simply sent again after a load")] public float EscortX = float.NaN, EscortZ = float.NaN;
    // ---- v0.3.2 (contract). Each owned by the track named.
    /// <summary>v032-playtest (item 7): the tick a man of this squad was last struck by a bug ("Hand to hand" for two seconds). Saved.</summary>
    public int StruckAt = -100000;
    /// <summary>v032-field (G16): the middle of the bugs the squad heard at its last look (where a flare goes). Worked out at each look.</summary>
    [Made("v0.3.2: worked out at each look")] public float HeardX, HeardZ;
    // ---- v0.3.9 (contract). Each owned by the track named; saved unless marked Made; until it fills them they change nothing. Set back by Fresh039 (BattleSim.V039.cs).
    /// <summary>v039-chain. Split: the player split it off (K, Ctrl+number): it joins no group by itself until J. Routed: it routed and has had no sergeant since. RoutLeg: 0 none, 1 running to the
    /// yard, 2 healing, 3 reserve. RoutTo: the hospital's Number, -1 the ship. RoutX, RoutZ: the yard. Chief: the body whose presence steadies the men (own sergeant, else the group's nearest), -1 none.</summary>
    public bool Split, Routed; public byte RoutLeg; public int RoutTo = -1; public float RoutX, RoutZ; [Made("v0.3.9: worked out each second")] public int Chief = -1;
    /// <summary>v0.3.9 (fix-men): men moved out of it alive since it was raised (NewSquad, MergeInto), whose places are empty still: they are no losses (HadMen).</summary>
    public int MovedOut;
    /// <summary>v039-orders. HurtAt: the tick a man of it was last hurt by a bug. LineState: 0 none, 1 fell back by itself, 2 waiting near a lost spot, 3 going back. HasLast, LastOrder: the
    /// person's last order, which it carries out.</summary>
    public int HurtAt = -100000; public byte LineState; public bool HasLast; public Dirtside.Sim.Order LastOrder;
    /// <summary>v039-posts. Manning: it went to man a defence by itself; ManX, ManZ: where it stood; ManPost: the Gun nest post it works, -1 none.</summary>
    public bool Manning; public float ManX, ManZ; public int ManPost = -1;
    /// <summary>v0.3.9 (contract two; v039-think): why it does what it does now.</summary>
    public Why Because;
    /// <summary>v039-think: its last logged choice; who gave the order it has (0 nobody, 1 a person, 2 the AI commander, 3 a spectate battle's plan) and which.</summary>
    public Choice Did; public byte ToldBy; public OrderKind ToldWhat;
    public Squad(int size) { PlanSector = new byte[size]; PlanTarget = new int[size]; Array.Fill(PlanTarget, -1); PostX = new float[size]; PostZ = new float[size]; PostNode = new int[size]; PostYaw = new float[size]; Array.Fill(PostYaw, float.NaN); PendX = new float[size]; PendZ = new float[size]; PendYaw = new float[size]; PendAt = new int[size]; Array.Fill(PendAt, -1); QX = new float[size * BattleSim.QueueMost]; QZ = new float[size * BattleSim.QueueMost]; QYaw = new float[size * BattleSim.QueueMost]; }
}

/// <summary>A crowd of enemies in one 16 m square, as reported.</summary>
internal struct Spot { public int Cell, Count, Bodies; public float X, Z, VX, VZ; }

internal enum Plan : byte { Rest, Scout, Agree, Mass, Probe, Attack, Back, Regroup, Leave }

/// <summary>What a household's Beadles let others know.</summary>
internal struct Say { public Plan Plan; public int Target, Goal, Able, Beadles, Breach; public float Accord, X, Z, Signal, MassX, MassZ, GoX, GoZ; public bool Ready; public int Since; }

/// <summary>A hole in the ground, out of sight of the line, that households come out of and go back into.</summary>
internal struct Burrow { public float X, Z, Yaw, MouthX, MouthZ; public int Users; }

internal enum Trade : byte { Soldiers, Engineers, Crew, Trucks, Workers,
    /// <summary>The crew of a gun truck: they ride it and its gunner fires from it (BattleSim.War.Armed.cs).</summary>
    Armed,
    /// <summary>The crew of a Plough, the Engineers' digging machine (BattleSim.War.Plough.cs).</summary>
    Plough,
    /// <summary>Build 4: the crew of a howitzer tank: they ride it for good, and it fires howitzer shells only when stopped and settled (BattleSim.War.GunTank.cs).</summary>
    GunTank,
    /// <summary>Build 4: the crew of the battle tank, the Ox: they ride it, its gunner works the rail gun, and it fires its own gun at bugs in reach (BattleSim.War.Tank.cs).</summary>
    Tank,
    /// <summary>v0.3.4 (contract; v034-thatch, B04): the crew of the Thatch, the anti-air vehicle: they ride it; its mount fires only at flyers, its back gun at the ground (BattleSim.War.Thatch.cs).
    /// Never handed to the AI commander (HumanArmy's Fights leaves it out).</summary>
    Thatch,
    /// <summary>v0.3.9 (contract two; v039-medics, N5): a Medic team. Nothing raises one until that track does.</summary>
    Medics }

internal sealed class Household
{
    public int I, First, Count, Start, Able, Fighters, Beadles, Inside, Target = -1, Goal = -1, Flank, Since, AbleThen, Shelled, ShelledAt, LastBlast, Shock, FieldAt = -10000, FieldGoal = -1, Breach = -1, Reached, Turned, Probes, ScoutsOut, Attacks, Fetch; public Plan Plan; public byte Seam;
    /// <summary>Its way in: HomeX, HomeZ is the mouth.</summary>
    public int Burrow; public float X, Z, HomeX, HomeZ, MassX, MassZ, GoX, GoZ, Accord, Boldness, Nerve, Patience, Front, Signal = 1; public bool Ready, MovedUp, Driven; public UInt128 Empty; public Say Say; public readonly float[] Gun = new float[BattleSim.MostEyes], Cost = new float[BattleSim.MostEyes]; public float[] Heat = [];
    /// <summary>Under the player's orders (a cheat). Spare: kept free for bugs put in later; Used: how many places are taken.</summary>
    public bool Player, Spare; public int Used;
    /// <summary>When a squad that came to them last hit one of them.</summary>
    public int StungAt = -100000;
    /// <summary>v0.3.9 (contract two; v039-think): why it does what it does now.</summary>
    public Why Because; public Choice Did; /* v039-think: its last logged choice */
    /// <summary>In a war: it fights. Until then it rests, guards nobody and walks past people. Way: 1 + the map to where it goes.</summary>
    public bool Awake; public int Way; /* March: far from where they go, all walk as fast as the slowest sound one, or a nest would lie strung out over miles. */ public float March = 9;
    /// <summary>For every 4 m square, the cost of the way from there to the goal by what this household knows.</summary>
    public int[] Field = [];
    // ---- v0.3.1 (contract, E:/Dirtside-data/v031-prep/contract.md). Each owned by the track named; saved; until it fills them they change nothing.
    /// <summary>v031-medbug (plan 06 B.2): a person's double right-click: the Move or Attack it carries out is a charge ("Charging"). Set only in GiveHouse from Order.Force; every
    /// order the rules make for themselves clears it there; RaiseHouse and the end of the charge clear it by hand.</summary>
    public bool Forced;
    /// <summary>v031-bugmove (plan 03 B.4): the household's will (starts at 1; the bands press, hold, fall back, go home in tactics.json bugs.will.bands), its band now (<see cref="BattleSim.WillBand"/>),
    /// when it began holding (tick), how often it fell back in this attack, the rally point and the bearing it came in by (radians), and its losses in each of the last 20 seconds (a ring by second).</summary>
    public float Will = 1; public byte Band; public int HoldSince, Tries; public float RallyX, RallyZ, CameBy; public readonly int[] Lost20 = new int[20];
    // ---- v031-bugmove (plan 03 B.4, appended by the track). Saved.
    /// <summary>v031-bugmove: the order (its Since) the will counts for; the second Lost20 was last rolled to and the last second the will was stepped; the leg of a fall back
    /// (0 none, 1 going back to the rally point, 2 gathering there, 3 coming round to ViaX, ViaZ) and the tick that leg began; the hold has run out (it doesn't hold again until it presses).</summary>
    public int WillFor = -1, LostSec, WillSec, LegAt; public byte Leg; public float ViaX, ViaZ; public bool HoldSpent;
}

/// <summary>Something on its way: a shell, a grenade, a gob of resin.</summary>
/// <summary>Something thrown or fired that bursts at X, Z at Due. v0.1.6 (shells): an artillery round also keeps its muzzle (FromX, FromY above sea level, FromZ), the moment it
/// left (Left), the height it bursts at (ToY), what it looks like (Round; None: not drawn in flight) and its Serial; it flies RoundPath between them (BattleSim.Rounds.cs).</summary>
internal struct Flying { public float Due, X, Z; public byte What; public int By; public float At; public RoundKind Round; public int Serial; public float FromX, FromY, FromZ, Left, ToY;
    /// <summary>v0.3.2 (contract; v032-guns, G21): the Ox's piercing slug: the body it struck, its place in the list + 1 (0: none). Check it is still alive there before use.</summary>
    public int Struck1;
    /// <summary>v0.3.10 (contract; v0310-strike): the Number of the aircraft it came from (0: none). By stays a body's place: the man who pointed, else 0.</summary>
    public int Craft; }

/// <summary>A gun or mortar with its crew.</summary>
internal sealed class Tube
{
    public bool Mortar; public float X, Z, Yaw, Cool; public int Rounds, Owed, First, Count; public float Error = -1; /* not there (yet): a place for a gun built later */ public bool Missing; public float SpotX, SpotZ, AimX, AimZ, OffX, OffZ; public int Left, Ranged; public bool Busy;
    /// <summary>v0.1.6 (crews): the tick of its last shot (the crew's work runs from it: BattleSim.GunCrew.cs).</summary>
    public int ShotAt = -100000;
    /// <summary>v0.1.6 (crews): seconds the crew have been making ready for the next shot (the layer's pull on the lanyard, all duck); the round leaves at gunCrew.ready. 0: not now.</summary>
    public float Hold;
    /// <summary>v0.3.1 (contract; v031-infantry, plan 05 H3): the crew broke and ran from bugs (they don't rally by nerve until quiet); the tick a seen bug was last within gunCrew.breakAt;
    /// where the crew run to (worked out in the crew pass while any is broken).</summary>
    public bool Broken; public int BugAt = -100000; public float RallyX, RallyZ;
    /// <summary>v0.3.2 (contract; v032-guns, G06): a gun taken by hand: where its shells last fell, and how many shells it has ranged on that spot (as the howitzer tank's Ranged).</summary>
    public float HandX, HandZ; public int HandRanged;
}

/// <summary>All the howitzers, or all the mortars: what the player gives fire orders to.</summary>
internal sealed class Battery
{
    public bool Mortar, Player, Firing, Smoke, Seen, Shot; public int First, Count, Salvo, Salvos, Watched; public float Land, From, Down, DownFrom; public FirePlan Plan; public readonly Vector2[] Stake = new Vector2[16], Next = new Vector2[16];
    public readonly bool[] Fired = new bool[16]; public readonly float[] Supply = new float[16];
    // ---- v0.3.2 (contract; v032-guns, G04). Defaults are a plain Field, so a battery nobody gives Hold or Walk fires exactly as before. Saved.
    /// <summary>Mode: 0 Field, 1 Hold, 2 Walk. Accepted: the order now running was given with ours inside. HasHold: a Hold is laid, even while a Field or Walk runs; HoldPlan, HoldStake: its block
    /// and stakes (put back when the other fire ends). TripA, TripB: the trip line; TripDepth: the band from it back to the block. HoldAccepted: the Hold was given with ours inside. TripAt: when a
    /// seen bug last crossed. Quick: quick salvos left. WalkDir: the way a Walk steps (unit, away from the guns); Step of Steps. Waiting: held back by ours inside.</summary>
    public byte Mode; public bool Accepted, HasHold, HoldAccepted, Waiting; public FirePlan HoldPlan; public readonly Vector2[] HoldStake = new Vector2[16]; public Vector2 TripA, TripB, WalkDir;
    public float TripDepth, TripAt; public int Quick, Step, Steps;
    /// <summary>v0.3.9 (contract; v039-upkeep): the player told it Hold or Hold fire: it starts nothing by itself. Saved.</summary>
    public bool Kept;
}

/// <summary>A block of shells on the ground: the middle, its width along Along and its depth across it, and how many guns share it.</summary>
internal struct FirePlan { public Vector2 Mid, Along; public float Wide, Deep, Wait, Flight; public int Guns, Rows; public string Why; public readonly bool Can => Why.Length == 0; /* v0.1.2 (artillery W2, B8): a click, not a drawn line: the mark is a circle */ public bool Click; }

/// <summary>A cloud of smoke nobody sees through. Kind: 0 smoke, 1 gas.</summary>
internal struct Cloud { public float X, Z, R, From, Until; public byte Kind; }

/// <summary>Scratch of one thread for finding ways.</summary>
internal sealed class Finder(int cells)
{
    public const int Ring = 2048; public readonly int[] Head = new int[Ring], EntryCell = new int[cells * 8], EntryNext = new int[cells * 8], Cost = new int[cells];
}
